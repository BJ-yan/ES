using System;
using System.Collections.Generic;
using System.Linq;

namespace MingCounty.Core.Population
{
    /// <summary>
    /// 居民系统 v1 核心纯 C# 模拟器：
    /// 管理户/人双层状态、年龄流转、本地繁衍/接纳流民、职业锁定与强制指派、房屋储粮与断粮超 7 天逐人递减。
    /// </summary>
    public sealed class PopulationSystem
    {
        private const float FoodEpsilon = 0.0001f;

        private readonly Dictionary<int, HouseSlotState> _houses = new Dictionary<int, HouseSlotState>();
        private readonly Dictionary<int, HouseholdState> _households = new Dictionary<int, HouseholdState>();
        private readonly Dictionary<int, ResidentState> _residents = new Dictionary<int, ResidentState>();

        private IProfessionDecisionPolicy _professionPolicy;
        private int _nextHouseId = 1;
        private int _nextHouseholdId = 1;
        private int _nextResidentId = 1;
        private int _currentDay = 1;

        public ResidentRulesConfig Rules { get; }

        public IReadOnlyDictionary<int, HouseSlotState> Houses => _houses;
        public IReadOnlyDictionary<int, HouseholdState> Households => _households;
        public IReadOnlyDictionary<int, ResidentState> Residents => _residents;

        public event Action<HouseSlotState> OnHouseRegistered;
        public event Action<int> OnHouseRemoved;
        public event Action<int, int?> OnHouseholdHouseChanged;
        public event Action<HouseholdLifecycleEvent> OnHouseholdCreated;
        public event Action<HouseholdLifecycleEvent> OnHouseholdDissolved;
        public event Action<ResidentAgedUpEvent> OnResidentAgedUpToAdult;
        public event Action<ResidentAgedUpEvent> OnResidentAgedUpToElder;
        public event Action<ResidentBornEvent> OnResidentBorn;
        public event Action<ResidentLostEvent> OnResidentLost;
        public event Action<HouseholdStarvationEvent> OnHouseholdStarvationChanged;
        public event Action<ProfessionChangedEvent> OnProfessionChanged;

        public PopulationSystem(ResidentRulesConfig rules = null, IProfessionDecisionPolicy professionPolicy = null)
        {
            Rules = rules != null ? rules.Clone() : new ResidentRulesConfig();
            _professionPolicy = professionPolicy ?? NoOpProfessionDecisionPolicy.Instance;
        }

        public void SetProfessionDecisionPolicy(IProfessionDecisionPolicy policy)
        {
            _professionPolicy = policy ?? NoOpProfessionDecisionPolicy.Instance;
        }

        public void SetCurrentDay(int day)
        {
            _currentDay = Math.Max(1, day);
        }

        public HouseSlotState RegisterHouse(
            int? residentCapacity = null,
            float? foodStorageCapacity = null,
            int? explicitHouseId = null)
        {
            int id = AllocateId(explicitHouseId, ref _nextHouseId, _houses.ContainsKey);
            int cap = Math.Max(1, residentCapacity ?? Rules.DefaultHouseResidentCapacity);
            float foodCap = Math.Max(0f, foodStorageCapacity ?? Rules.DefaultHouseFoodStorageCapacity);

            var house = new HouseSlotState(id, cap, foodCap);
            _houses[id] = house;
            OnHouseRegistered?.Invoke(house);
            return house;
        }

        /// <summary>
        /// 撤除房屋槽位；若正有户入住，立即变为无房并清空该户储粮。
        /// </summary>
        public bool RemoveHouse(int houseId)
        {
            if (!_houses.TryGetValue(houseId, out var house))
            {
                return false;
            }

            if (house.OccupiedByHouseholdId.HasValue &&
                _households.TryGetValue(house.OccupiedByHouseholdId.Value, out var occupant))
            {
                occupant.HouseId = null;
                occupant.FoodStored = 0f;
                OnHouseholdHouseChanged?.Invoke(occupant.HouseholdId, null);
            }

            _houses.Remove(houseId);
            OnHouseRemoved?.Invoke(houseId);
            return true;
        }

        /// <summary>
        /// 为指定户分配房屋；目标房必须空闲且能容纳当前存活人数。
        /// </summary>
        public bool AssignHouse(int householdId, int houseId)
        {
            if (!_households.TryGetValue(householdId, out var household) || !household.IsActive)
            {
                return false;
            }

            if (!_houses.TryGetValue(houseId, out var targetHouse))
            {
                return false;
            }

            if (targetHouse.OccupiedByHouseholdId.HasValue && targetHouse.OccupiedByHouseholdId.Value != householdId)
            {
                return false;
            }

            if (GetAliveMemberCount(household) > targetHouse.ResidentCapacity)
            {
                return false;
            }

            if (household.HouseId.HasValue &&
                household.HouseId.Value != houseId &&
                _houses.TryGetValue(household.HouseId.Value, out var oldHouse))
            {
                oldHouse.OccupiedByHouseholdId = null;
            }

            household.HouseId = houseId;
            targetHouse.OccupiedByHouseholdId = householdId;
            household.FoodStored = Math.Min(household.FoodStored, targetHouse.FoodStorageCapacity);
            OnHouseholdHouseChanged?.Invoke(householdId, houseId);
            return true;
        }

        /// <summary>
        /// 撤除指定户的房屋绑定，立即清空该户储粮（无房储粮上限恒为 0）。
        /// </summary>
        public bool UnassignHouse(int householdId)
        {
            if (!_households.TryGetValue(householdId, out var household) || !household.IsActive)
            {
                return false;
            }

            if (!household.HouseId.HasValue)
            {
                household.FoodStored = 0f;
                return false;
            }

            if (_houses.TryGetValue(household.HouseId.Value, out var oldHouse))
            {
                oldHouse.OccupiedByHouseholdId = null;
            }

            household.HouseId = null;
            household.FoodStored = 0f;
            OnHouseholdHouseChanged?.Invoke(householdId, null);
            return true;
        }

        public HouseSlotState FindFirstEmptyHouse(int requiredCapacity = 1)
        {
            return _houses.Values
                .Where(h => !h.IsOccupied && h.ResidentCapacity >= requiredCapacity)
                .OrderBy(h => h.HouseId)
                .FirstOrDefault();
        }

        /// <summary>
        /// 接纳流民户：成年流民强制初始职业为 Unassigned，未成年为 None；默认无房（可传空房 ID）。
        /// </summary>
        public HouseholdState AdmitRefugeeHousehold(
            IReadOnlyList<ResidentMemberSpec> memberSpecs,
            int? optionalHouseId = null,
            string householdName = null)
        {
            if (memberSpecs == null || memberSpecs.Count == 0)
            {
                throw new ArgumentException("Refugee household must contain at least one member.", nameof(memberSpecs));
            }

            var sanitizedSpecs = new List<ResidentMemberSpec>(memberSpecs.Count);
            for (int i = 0; i < memberSpecs.Count; i++)
            {
                var spec = memberSpecs[i];
                int ageYears = Math.Max(0, spec.AgeYears);
                AgeStage stage = Rules.EvaluateAgeStage(ageYears);
                ProfessionType enforcedProfession = stage == AgeStage.Minor
                    ? ProfessionType.None
                    : ProfessionType.Unassigned;

                sanitizedSpecs.Add(new ResidentMemberSpec(
                    spec.Name,
                    ageYears,
                    enforcedProfession,
                    spec.ExplicitResidentId));
            }

            return CreateHouseholdInternal(
                householdName,
                sanitizedSpecs,
                optionalHouseId,
                explicitHouseholdId: null,
                initialFoodStored: 0f,
                isRefugee: true);
        }

        /// <summary>
        /// 场景初始化/预设加载用建户接口：允许保留预设指定的合法职业与显式业务 ID（仍强制校验未成年不可持职与无房不可储粮）。
        /// </summary>
        public HouseholdState CreateInitialHousehold(
            string householdName,
            IReadOnlyList<ResidentMemberSpec> memberSpecs,
            int? optionalHouseId = null,
            int? explicitHouseholdId = null,
            float initialFoodStored = 0f)
        {
            if (memberSpecs == null || memberSpecs.Count == 0)
            {
                throw new ArgumentException("Household must contain at least one member.", nameof(memberSpecs));
            }

            return CreateHouseholdInternal(
                householdName,
                memberSpecs,
                optionalHouseId,
                explicitHouseholdId,
                initialFoodStored,
                isRefugee: false);
        }

        private HouseholdState CreateHouseholdInternal(
            string householdName,
            IReadOnlyList<ResidentMemberSpec> memberSpecs,
            int? optionalHouseId,
            int? explicitHouseholdId,
            float initialFoodStored,
            bool isRefugee)
        {
            int householdId = AllocateId(explicitHouseholdId, ref _nextHouseholdId, _households.ContainsKey);
            string resolvedName = string.IsNullOrEmpty(householdName)
                ? (isRefugee ? $"流民第{householdId}户" : $"第{householdId}户")
                : householdName;

            var household = new HouseholdState(householdId, resolvedName, Rules.BirthCooldownDays);
            _households[householdId] = household;

            for (int i = 0; i < memberSpecs.Count; i++)
            {
                var spec = memberSpecs[i];
                int residentId = AllocateId(spec.ExplicitResidentId, ref _nextResidentId, _residents.ContainsKey);
                int ageYears = Math.Max(0, spec.AgeYears);
                int ageDays = ageYears * Rules.DaysPerYear;
                AgeStage stage = Rules.EvaluateAgeStage(ageYears);

                ProfessionType profession;
                if (stage == AgeStage.Minor)
                {
                    profession = ProfessionType.None;
                }
                else
                {
                    profession = spec.InitialProfession ?? ProfessionType.Unassigned;
                    if (profession == ProfessionType.None)
                    {
                        profession = ProfessionType.Unassigned;
                    }
                }

                string memberName = string.IsNullOrEmpty(spec.Name) ? $"{resolvedName}丁{i + 1}" : spec.Name;
                var resident = new ResidentState(residentId, householdId, memberName, ageDays, stage, profession);
                _residents[residentId] = resident;
                household.MemberIds.Add(residentId);
            }

            if (optionalHouseId.HasValue && optionalHouseId.Value > 0)
            {
                AssignHouse(householdId, optionalHouseId.Value);
            }

            float storageCap = GetHouseholdStorageCapacity(household);
            household.FoodStored = storageCap > 0f
                ? Math.Min(Math.Max(0f, initialFoodStored), storageCap)
                : 0f;

            OnHouseholdCreated?.Invoke(new HouseholdLifecycleEvent(
                _currentDay, householdId, household.Name, household.HouseId, isRefugee));

            return household;
        }

        /// <summary>
        /// 向指定户投放当日食物（纳入 TodayIncomingFood 缓冲，日结先扣口粮再按房屋储粮上限入仓）。
        /// </summary>
        public bool DeliverFoodToHousehold(int householdId, float amount)
        {
            if (amount <= 0f || !_households.TryGetValue(householdId, out var household) || !household.IsActive)
            {
                return false;
            }

            household.TodayIncomingFood += amount;
            return true;
        }

        public int DeliverFoodToAllHouseholds(float amountPerHousehold)
        {
            if (amountPerHousehold <= 0f)
            {
                return 0;
            }

            int count = 0;
            foreach (var household in _households.Values)
            {
                if (!household.IsActive) continue;
                household.TodayIncomingFood += amountPerHousehold;
                count++;
            }

            return count;
        }

        public bool ClearHouseholdFood(int householdId)
        {
            if (!_households.TryGetValue(householdId, out var household) || !household.IsActive)
            {
                return false;
            }

            household.FoodStored = 0f;
            household.TodayIncomingFood = 0f;
            return true;
        }

        /// <summary>
        /// 玩家强制指派居民职业（定职居民唯一改职途径；严格拒绝未成年及非法目标职业）。
        /// </summary>
        public ProfessionAssignmentResult ForceAssignProfession(int residentId, ProfessionType targetProfession)
        {
            if (!_residents.TryGetValue(residentId, out var resident))
            {
                return new ProfessionAssignmentResult(
                    ProfessionAssignmentStatus.ResidentNotFound,
                    residentId,
                    ProfessionType.None,
                    targetProfession,
                    $"未找到居民 #{residentId}");
            }

            if (!resident.IsAlive)
            {
                return new ProfessionAssignmentResult(
                    ProfessionAssignmentStatus.ResidentDead,
                    residentId,
                    resident.Profession,
                    targetProfession,
                    $"{resident.Name} 已离世，不可指派职业");
            }

            if (!Rules.CanHoldProfession(resident.AgeStage))
            {
                return new ProfessionAssignmentResult(
                    ProfessionAssignmentStatus.MinorCannotHoldProfession,
                    residentId,
                    resident.Profession,
                    targetProfession,
                    $"{resident.Name} 尚未成年，不可指派职业");
            }

            if (!ResidentRulesConfig.AllowForceAssign(targetProfession))
            {
                return new ProfessionAssignmentResult(
                    ProfessionAssignmentStatus.InvalidTargetProfession,
                    residentId,
                    resident.Profession,
                    targetProfession,
                    $"目标职业 {targetProfession} 不允许强制指派");
            }

            ProfessionType oldProfession = resident.Profession;
            resident.Profession = targetProfession;

            if (oldProfession != targetProfession)
            {
                OnProfessionChanged?.Invoke(new ProfessionChangedEvent(
                    _currentDay,
                    resident.ResidentId,
                    resident.HouseholdId,
                    resident.Name,
                    oldProfession,
                    targetProfession,
                    isForced: true));
            }

            return new ProfessionAssignmentResult(
                ProfessionAssignmentStatus.Success,
                residentId,
                oldProfession,
                targetProfession,
                $"{resident.Name} 已指派为 {ResidentRulesConfig.GetProfessionDisplayName(targetProfession)}");
        }

        /// <summary>
        /// 执行居民系统每日确定性结算（严格按 6 步顺序：增龄 -> 食物/储粮 -> 断粮减员 -> 高龄寿终 -> 本地繁衍 -> 择业钩子）。
        /// </summary>
        public void StepDaily(int currentDay, DeterministicRng rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            _currentDay = currentDay;

            // 1. 全员增龄（满 15 岁成年转 Unassigned，满 60 岁转 Elder）
            StepAgeUp(currentDay);

            // 2. 食物与储粮日结（无房不可储粮；扣口粮并更新 StarvationDays）
            StepFoodAndStorage(currentDay);

            // 3. 断粮超 7 天逐人递减与空户回收
            StepStarvationLosses(currentDay);

            // 4. 高龄寿终与空户回收
            StepNaturalDeaths(currentDay, rng);

            // 5. 本地繁衍
            StepLocalBirths(currentDay, rng);

            // 6. 无业成年人择业策略钩子（已定职居民绝不自发变动）
            StepProfessionPolicyHook(currentDay);
        }

        private void StepAgeUp(int currentDay)
        {
            int daysPerYear = Rules.DaysPerYear;
            var aliveResidents = GetSortedAliveResidents();

            for (int i = 0; i < aliveResidents.Count; i++)
            {
                var resident = aliveResidents[i];
                resident.AgeDays += 1;
                int ageYears = resident.GetAgeYears(daysPerYear);
                AgeStage newStage = Rules.EvaluateAgeStage(ageYears);

                if (newStage == resident.AgeStage)
                {
                    continue;
                }

                AgeStage oldStage = resident.AgeStage;
                resident.AgeStage = newStage;

                if (oldStage == AgeStage.Minor && newStage == AgeStage.Adult)
                {
                    ProfessionType oldProf = resident.Profession;
                    resident.Profession = ProfessionType.Unassigned;

                    OnResidentAgedUpToAdult?.Invoke(new ResidentAgedUpEvent(
                        currentDay, resident.ResidentId, resident.HouseholdId, resident.Name, oldStage, newStage));

                    if (oldProf != ProfessionType.Unassigned)
                    {
                        OnProfessionChanged?.Invoke(new ProfessionChangedEvent(
                            currentDay, resident.ResidentId, resident.HouseholdId, resident.Name, oldProf, ProfessionType.Unassigned, isForced: false));
                    }
                }
                else if (newStage == AgeStage.Elder)
                {
                    OnResidentAgedUpToElder?.Invoke(new ResidentAgedUpEvent(
                        currentDay, resident.ResidentId, resident.HouseholdId, resident.Name, oldStage, newStage));
                }
            }
        }

        private void StepFoodAndStorage(int currentDay)
        {
            var activeHouseholds = GetSortedActiveHouseholds();

            for (int i = 0; i < activeHouseholds.Count; i++)
            {
                var household = activeHouseholds[i];
                float storageCap = GetHouseholdStorageCapacity(household);
                if (!household.HasHouse)
                {
                    household.FoodStored = 0f;
                }

                float dailyNeed = CalculateHouseholdDailyFoodNeed(household);
                float available = household.FoodStored + household.TodayIncomingFood;
                household.TodayIncomingFood = 0f;

                int previousStarvation = household.StarvationDays;
                if (available + FoodEpsilon >= dailyNeed)
                {
                    float remaining = Math.Max(0f, available - dailyNeed);
                    household.FoodStored = storageCap > 0f ? Math.Min(remaining, storageCap) : 0f;
                    household.StarvationDays = 0;
                }
                else
                {
                    household.FoodStored = 0f;
                    household.StarvationDays += 1;
                }

                if (household.StarvationDays != previousStarvation)
                {
                    OnHouseholdStarvationChanged?.Invoke(new HouseholdStarvationEvent(
                        currentDay, household.HouseholdId, household.Name, previousStarvation, household.StarvationDays));
                }
            }
        }

        private void StepStarvationLosses(int currentDay)
        {
            int graceDays = Math.Max(0, Rules.StarvationGraceDays);
            int intervalDays = Math.Max(1, Rules.SubsequentStarvationLossDays);
            var activeHouseholds = GetSortedActiveHouseholds();

            for (int i = 0; i < activeHouseholds.Count; i++)
            {
                var household = activeHouseholds[i];
                if (!household.IsActive || household.StarvationDays <= graceDays)
                {
                    continue;
                }

                int daysPastFirstLoss = household.StarvationDays - (graceDays + 1);
                if (daysPastFirstLoss % intervalDays != 0)
                {
                    continue;
                }

                var victim = SelectStarvationVictim(household);
                if (victim != null)
                {
                    KillResident(victim, household, ResidentLossReason.Starvation, currentDay);
                }
            }
        }

        private void StepNaturalDeaths(int currentDay, DeterministicRng rng)
        {
            int daysPerYear = Rules.DaysPerYear;
            var aliveResidents = GetSortedAliveResidents();

            for (int i = 0; i < aliveResidents.Count; i++)
            {
                var resident = aliveResidents[i];
                if (!resident.IsAlive)
                {
                    continue;
                }

                int ageYears = resident.GetAgeYears(daysPerYear);
                if (ageYears < Rules.NaturalDeathMinAgeYears)
                {
                    continue;
                }

                bool diesToday = ageYears >= Rules.MaxLifespanYears
                    || rng.NextDouble() < Rules.ElderDailyDeathChance;

                if (diesToday && _households.TryGetValue(resident.HouseholdId, out var household))
                {
                    KillResident(resident, household, ResidentLossReason.OldAge, currentDay);
                }
            }
        }

        private void StepLocalBirths(int currentDay, DeterministicRng rng)
        {
            int daysPerYear = Rules.DaysPerYear;
            var activeHouseholds = GetSortedActiveHouseholds();

            for (int i = 0; i < activeHouseholds.Count; i++)
            {
                var household = activeHouseholds[i];
                if (!household.IsActive)
                {
                    continue;
                }

                household.DaysSinceLastBirth += 1;

                if (!household.HouseId.HasValue || !_houses.TryGetValue(household.HouseId.Value, out var house))
                {
                    continue;
                }

                int aliveCount = GetAliveMemberCount(household);
                if (aliveCount >= house.ResidentCapacity)
                {
                    continue;
                }

                if (household.StarvationDays > 0 || household.FoodStored + FoodEpsilon < Rules.BirthMinFoodReserve)
                {
                    continue;
                }

                if (household.DaysSinceLastBirth < Rules.BirthCooldownDays)
                {
                    continue;
                }

                int fertileAdults = 0;
                for (int m = 0; m < household.MemberIds.Count; m++)
                {
                    if (!_residents.TryGetValue(household.MemberIds[m], out var member) || !member.IsAlive)
                    {
                        continue;
                    }

                    if (member.AgeStage != AgeStage.Adult)
                    {
                        continue;
                    }

                    int ageYears = member.GetAgeYears(daysPerYear);
                    if (ageYears >= Rules.BirthMinParentAgeYears && ageYears <= Rules.BirthMaxParentAgeYears)
                    {
                        fertileAdults++;
                    }
                }

                if (fertileAdults < Rules.BirthMinAdultCount)
                {
                    continue;
                }

                if (rng.NextDouble() < Rules.BirthDailyChance)
                {
                    int childId = AllocateId(null, ref _nextResidentId, _residents.ContainsKey);
                    string childName = $"{household.Name}新生儿#{childId}";
                    var newborn = new ResidentState(
                        childId,
                        household.HouseholdId,
                        childName,
                        ageDays: 0,
                        AgeStage.Minor,
                        ProfessionType.None);

                    _residents[childId] = newborn;
                    household.MemberIds.Add(childId);
                    household.DaysSinceLastBirth = 0;

                    OnResidentBorn?.Invoke(new ResidentBornEvent(currentDay, childId, household.HouseholdId, childName));
                }
            }
        }

        private void StepProfessionPolicyHook(int currentDay)
        {
            if (_professionPolicy == null || ReferenceEquals(_professionPolicy, NoOpProfessionDecisionPolicy.Instance))
            {
                return;
            }

            var context = new ProfessionDecisionContext(currentDay, GetSummary());
            var aliveResidents = GetSortedAliveResidents();

            for (int i = 0; i < aliveResidents.Count; i++)
            {
                var resident = aliveResidents[i];
                if (!resident.IsAlive || resident.AgeStage != AgeStage.Adult || resident.Profession != ProfessionType.Unassigned)
                {
                    continue;
                }

                if (!_households.TryGetValue(resident.HouseholdId, out var household) || !household.IsActive)
                {
                    continue;
                }

                ProfessionType? chosen = _professionPolicy.SelectProfession(resident, household, context);
                if (!chosen.HasValue || !ResidentRulesConfig.IsLockedProfession(chosen.Value))
                {
                    continue;
                }

                ProfessionType oldProf = resident.Profession;
                resident.Profession = chosen.Value;
                OnProfessionChanged?.Invoke(new ProfessionChangedEvent(
                    currentDay, resident.ResidentId, resident.HouseholdId, resident.Name, oldProf, chosen.Value, isForced: false));
            }
        }

        /// <summary>
        /// 确定性断粮减员优先级：Elder(最年长) -> Minor(最年幼) -> Adult(最年长)，同条件按 ResidentId 升序。
        /// </summary>
        private ResidentState SelectStarvationVictim(HouseholdState household)
        {
            ResidentState best = null;
            for (int i = 0; i < household.MemberIds.Count; i++)
            {
                if (!_residents.TryGetValue(household.MemberIds[i], out var candidate) || !candidate.IsAlive)
                {
                    continue;
                }

                if (best == null || CompareStarvationPriority(candidate, best) < 0)
                {
                    best = candidate;
                }
            }

            return best;
        }

        private static int CompareStarvationPriority(ResidentState a, ResidentState b)
        {
            int rankA = GetStarvationStageRank(a.AgeStage);
            int rankB = GetStarvationStageRank(b.AgeStage);
            if (rankA != rankB)
            {
                return rankA.CompareTo(rankB);
            }

            if (a.AgeStage == AgeStage.Minor)
            {
                int ageCmp = a.AgeDays.CompareTo(b.AgeDays); // 最年幼优先
                if (ageCmp != 0) return ageCmp;
            }
            else
            {
                int ageCmp = b.AgeDays.CompareTo(a.AgeDays); // 最年长优先
                if (ageCmp != 0) return ageCmp;
            }

            return a.ResidentId.CompareTo(b.ResidentId);
        }

        private static int GetStarvationStageRank(AgeStage stage)
        {
            switch (stage)
            {
                case AgeStage.Elder: return 0;
                case AgeStage.Minor: return 1;
                default: return 2;
            }
        }

        private void KillResident(ResidentState resident, HouseholdState household, ResidentLossReason reason, int currentDay)
        {
            resident.IsAlive = false;
            household.MemberIds.Remove(resident.ResidentId);

            OnResidentLost?.Invoke(new ResidentLostEvent(
                currentDay,
                resident.ResidentId,
                resident.HouseholdId,
                resident.Name,
                resident.AgeStage,
                resident.Profession,
                reason));

            if (GetAliveMemberCount(household) == 0 && household.IsActive)
            {
                int? releasedHouseId = household.HouseId;
                if (releasedHouseId.HasValue && _houses.TryGetValue(releasedHouseId.Value, out var house))
                {
                    house.OccupiedByHouseholdId = null;
                }

                household.HouseId = null;
                household.FoodStored = 0f;
                household.TodayIncomingFood = 0f;
                household.IsActive = false;

                OnHouseholdDissolved?.Invoke(new HouseholdLifecycleEvent(
                    currentDay, household.HouseholdId, household.Name, releasedHouseId, isRefugee: false));
            }
        }

        public float GetHouseholdStorageCapacity(HouseholdState household)
        {
            if (household == null || !household.HouseId.HasValue)
            {
                return 0f;
            }

            return _houses.TryGetValue(household.HouseId.Value, out var house)
                ? house.FoodStorageCapacity
                : 0f;
        }

        public float CalculateHouseholdDailyFoodNeed(HouseholdState household)
        {
            if (household == null || !household.IsActive)
            {
                return 0f;
            }

            float sum = 0f;
            for (int i = 0; i < household.MemberIds.Count; i++)
            {
                if (_residents.TryGetValue(household.MemberIds[i], out var member) && member.IsAlive)
                {
                    sum += Rules.GetDailyFoodNeed(member.AgeStage);
                }
            }

            return sum;
        }

        public int GetAliveMemberCount(HouseholdState household)
        {
            if (household == null) return 0;
            int count = 0;
            for (int i = 0; i < household.MemberIds.Count; i++)
            {
                if (_residents.TryGetValue(household.MemberIds[i], out var member) && member.IsAlive)
                {
                    count++;
                }
            }

            return count;
        }

        public List<ResidentState> GetSortedAliveResidents()
        {
            return _residents.Values
                .Where(r => r.IsAlive)
                .OrderBy(r => r.ResidentId)
                .ToList();
        }

        public List<HouseholdState> GetSortedActiveHouseholds()
        {
            return _households.Values
                .Where(h => h.IsActive)
                .OrderBy(h => h.HouseholdId)
                .ToList();
        }

        public List<HouseSlotState> GetSortedHouses()
        {
            return _houses.Values
                .OrderBy(h => h.HouseId)
                .ToList();
        }

        public bool TryGetResident(int residentId, out ResidentState resident)
        {
            return _residents.TryGetValue(residentId, out resident);
        }

        public bool TryGetHousehold(int householdId, out HouseholdState household)
        {
            return _households.TryGetValue(householdId, out household);
        }

        public bool TryGetHouse(int houseId, out HouseSlotState house)
        {
            return _houses.TryGetValue(houseId, out house);
        }

        public PopulationSummary GetSummary()
        {
            int totalPop = 0, minor = 0, adult = 0, elder = 0;
            int unassigned = 0, assigned = 0, farmer = 0, artisan = 0, bailiff = 0;

            foreach (var r in _residents.Values)
            {
                if (!r.IsAlive) continue;
                totalPop++;
                switch (r.AgeStage)
                {
                    case AgeStage.Minor: minor++; break;
                    case AgeStage.Adult: adult++; break;
                    case AgeStage.Elder: elder++; break;
                }

                switch (r.Profession)
                {
                    case ProfessionType.Unassigned: unassigned++; break;
                    case ProfessionType.Farmer: assigned++; farmer++; break;
                    case ProfessionType.Artisan: assigned++; artisan++; break;
                    case ProfessionType.Bailiff: assigned++; bailiff++; break;
                }
            }

            int activeHouseholds = 0, homeless = 0, starving = 0;
            float totalFood = 0f;
            foreach (var h in _households.Values)
            {
                if (!h.IsActive) continue;
                activeHouseholds++;
                if (!h.HasHouse) homeless++;
                if (h.StarvationDays > 0) starving++;
                totalFood += h.FoodStored;
            }

            int occupiedHouses = 0;
            foreach (var house in _houses.Values)
            {
                if (house.IsOccupied) occupiedHouses++;
            }

            return new PopulationSummary(
                totalPop,
                minor,
                adult,
                elder,
                unassigned,
                assigned,
                farmer,
                artisan,
                bailiff,
                activeHouseholds,
                homeless,
                starving,
                _houses.Count,
                occupiedHouses,
                totalFood);
        }

        private static int AllocateId(int? explicitId, ref int nextId, Func<int, bool> exists)
        {
            if (explicitId.HasValue && explicitId.Value > 0)
            {
                if (exists(explicitId.Value))
                {
                    throw new InvalidOperationException($"Duplicate entity ID: {explicitId.Value}");
                }

                if (explicitId.Value >= nextId)
                {
                    nextId = explicitId.Value + 1;
                }

                return explicitId.Value;
            }

            while (exists(nextId))
            {
                nextId++;
            }

            return nextId++;
        }
    }
}
