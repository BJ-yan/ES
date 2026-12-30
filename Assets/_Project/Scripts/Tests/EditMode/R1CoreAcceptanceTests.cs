using System.Linq;
using MingCounty.Core.Agriculture;
using MingCounty.Core.Finance;
using MingCounty.Core.Grid;
using MingCounty.Core.Population;
using MingCounty.Core.Simulation;
using NUnit.Framework;

namespace MingCounty.Tests.EditMode
{
    /// <summary>
    /// R1 纯 C# 核心逻辑验收测试（覆盖 AC-01 ~ AC-09、D-09/D-09b 单位格 M×N 建造、确定性复现与系统模块开关）。
    /// </summary>
    public class R1CoreAcceptanceTests
    {
        [Test]
        public void AC01_MinorAgesUpAt15_BecomesAdultAndUnassigned()
        {
            var world = new CountySimulationWorld(seed: 13680101UL);
            var house = world.Population.RegisterHouse(6, 60f);
            var household = world.Population.CreateInitialHousehold(
                "王氏",
                new[] { new ResidentMemberSpec("王小宝", ageYears: 14, initialProfession: ProfessionType.None, explicitResidentId: 103) },
                optionalHouseId: house.HouseId,
                initialFoodStored: 60f);

            bool agedUpFired = false;
            world.Population.OnResidentAgedUpToAdult += evt =>
            {
                if (evt.ResidentId == 103) agedUpFired = true;
            };

            // 持续供粮 1 年（360 天），验证满 15 岁当日自动成年转无业
            for (int day = 0; day < 360; day++)
            {
                world.Population.DeliverFoodToHousehold(household.HouseholdId, 2f);
                world.AdvanceDays(1);
            }

            Assert.That(world.Population.TryGetResident(103, out var resident), Is.True);
            Assert.That(resident.IsAlive, Is.True);
            Assert.That(resident.GetAgeYears(360), Is.EqualTo(15));
            Assert.That(resident.AgeStage, Is.EqualTo(AgeStage.Adult));
            Assert.That(resident.Profession, Is.EqualTo(ProfessionType.Unassigned));
            Assert.That(agedUpFired, Is.True);
        }

        [Test]
        public void AC02_HousedHousehold_StoresFoodAndConsumesDaily()
        {
            var world = new CountySimulationWorld(seed: 13680101UL);
            var house = world.Population.RegisterHouse(6, 60f);
            var household = world.Population.CreateInitialHousehold(
                "陈氏",
                new[]
                {
                    new ResidentMemberSpec("陈甲", 30, ProfessionType.Unassigned),
                    new ResidentMemberSpec("陈乙", 28, ProfessionType.Unassigned)
                },
                optionalHouseId: house.HouseId,
                initialFoodStored: 0f);

            world.Population.DeliverFoodToHousehold(household.HouseholdId, 30f);
            world.AdvanceDays(1);

            Assert.That(household.FoodStored, Is.EqualTo(28f).Within(0.01f));
            Assert.That(household.StarvationDays, Is.EqualTo(0));

            world.AdvanceDays(4);
            Assert.That(household.FoodStored, Is.EqualTo(20f).Within(0.01f));
            Assert.That(household.StarvationDays, Is.EqualTo(0));
        }

        [Test]
        public void AC03_HomelessHousehold_CannotStoreFoodOvernight_AndRemoveHouseClearsFood()
        {
            var world = new CountySimulationWorld(seed: 13680101UL);
            var homeless = world.Population.AdmitRefugeeHousehold(
                new[]
                {
                    new ResidentMemberSpec("周甲", 35),
                    new ResidentMemberSpec("周乙", 30)
                },
                optionalHouseId: null,
                householdName: "周氏流民");

            // 当日投粮 30，吃饱但余粮不可过夜
            world.Population.DeliverFoodToHousehold(homeless.HouseholdId, 30f);
            world.AdvanceDays(1);
            Assert.That(homeless.StarvationDays, Is.EqualTo(0));
            Assert.That(homeless.FoodStored, Is.EqualTo(0f).Within(0.001f));

            // 次日不投粮立即断粮
            world.AdvanceDays(1);
            Assert.That(homeless.StarvationDays, Is.EqualTo(1));

            // 验证有房储粮后一旦撤房，储粮立即清零
            var house = world.Population.RegisterHouse(6, 60f);
            Assert.That(world.Population.AssignHouse(homeless.HouseholdId, house.HouseId), Is.True);
            world.Population.DeliverFoodToHousehold(homeless.HouseholdId, 20f);
            world.AdvanceDays(1);
            Assert.That(homeless.FoodStored, Is.GreaterThan(10f));

            Assert.That(world.Population.RemoveHouse(house.HouseId), Is.True);
            Assert.That(homeless.HasHouse, Is.False);
            Assert.That(homeless.FoodStored, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void AC04_StarvationOver7Days_GradualLossPriority_AndRecoveryOnFoodDelivery()
        {
            var rules = new ResidentRulesConfig { ElderDailyDeathChance = 0f }; // 隔离高龄随机寿终，专测断粮减员顺序
            var world = new CountySimulationWorld(seed: 13680101UL, residentRules: rules);
            var house = world.Population.RegisterHouse(6, 60f);
            var household = world.Population.CreateInitialHousehold(
                "李氏",
                new[]
                {
                    new ResidentMemberSpec("李老汉", 64, ProfessionType.Unassigned, explicitResidentId: 201),
                    new ResidentMemberSpec("李二柱", 26, ProfessionType.Unassigned, explicitResidentId: 202),
                    new ResidentMemberSpec("李小丫", 6, ProfessionType.None, explicitResidentId: 203)
                },
                optionalHouseId: house.HouseId,
                initialFoodStored: 0f);

            // 第 1~7 天仅预警，不减员
            world.AdvanceDays(7);
            Assert.That(household.StarvationDays, Is.EqualTo(7));
            Assert.That(world.Population.GetAliveMemberCount(household), Is.EqualTo(3));

            // 第 8 天减 1 人：优先 Elder（李老汉 #201）
            world.AdvanceDays(1);
            Assert.That(household.StarvationDays, Is.EqualTo(8));
            Assert.That(world.Population.GetAliveMemberCount(household), Is.EqualTo(2));
            Assert.That(world.Population.Residents[201].IsAlive, Is.False);

            // 第 9~10 天不减员
            world.AdvanceDays(2);
            Assert.That(household.StarvationDays, Is.EqualTo(10));
            Assert.That(world.Population.GetAliveMemberCount(household), Is.EqualTo(2));

            // 第 11 天再减 1 人：其次 Minor（李小丫 #203）
            world.AdvanceDays(1);
            Assert.That(household.StarvationDays, Is.EqualTo(11));
            Assert.That(world.Population.GetAliveMemberCount(household), Is.EqualTo(1));
            Assert.That(world.Population.Residents[203].IsAlive, Is.False);
            Assert.That(world.Population.Residents[202].IsAlive, Is.True);

            // 中途投粮 +30 并步进 1 天：吃饱后 StarvationDays 归零，停止减员
            world.Population.DeliverFoodToHousehold(household.HouseholdId, 30f);
            world.AdvanceDays(1);
            Assert.That(household.StarvationDays, Is.EqualTo(0));
            Assert.That(world.Population.GetAliveMemberCount(household), Is.EqualTo(1));
        }

        [Test]
        public void AC05_ProfessionLockedOnceAssigned_ForceAssignOnly_AndRejectsMinor()
        {
            var world = new CountySimulationWorld(seed: 13680101UL);
            var house = world.Population.RegisterHouse(6, 60f);
            var household = world.Population.CreateInitialHousehold(
                "赵氏",
                new[]
                {
                    new ResidentMemberSpec("赵壮丁", 25, ProfessionType.Unassigned, explicitResidentId: 10),
                    new ResidentMemberSpec("赵童", 10, ProfessionType.None, explicitResidentId: 11)
                },
                optionalHouseId: house.HouseId,
                initialFoodStored: 60f);

            // 拒绝未成年强派
            var minorResult = world.Population.ForceAssignProfession(11, ProfessionType.Farmer);
            Assert.That(minorResult.IsSuccess, Is.False);
            Assert.That(minorResult.Status, Is.EqualTo(ProfessionAssignmentStatus.MinorCannotHoldProfession));

            // 强制指派无业成人为农民
            var farmerResult = world.Population.ForceAssignProfession(10, ProfessionType.Farmer);
            Assert.That(farmerResult.IsSuccess, Is.True);
            Assert.That(world.Population.Residents[10].Profession, Is.EqualTo(ProfessionType.Farmer));

            // 步进 +5 年（1800 天）验证绝不自发改职
            for (int day = 0; day < 1800; day++)
            {
                world.Population.DeliverFoodToHousehold(household.HouseholdId, 5f);
                world.AdvanceDays(1);
            }

            Assert.That(world.Population.Residents[10].Profession, Is.EqualTo(ProfessionType.Farmer));

            // 再次强制指派为工匠成功
            var artisanResult = world.Population.ForceAssignProfession(10, ProfessionType.Artisan);
            Assert.That(artisanResult.IsSuccess, Is.True);
            Assert.That(world.Population.Residents[10].Profession, Is.EqualTo(ProfessionType.Artisan));
        }

        [Test]
        public void AC06_LocalBirthLoop_NewbornBornAsMinor_AndTurnsUnassignedAdultAt15()
        {
            var world = new CountySimulationWorld(seed: 13680202UL);
            var h1 = world.Population.RegisterHouse(6, 60f);
            var h2 = world.Population.RegisterHouse(6, 60f);

            var hh1 = world.Population.CreateInitialHousehold(
                "沈氏",
                new[]
                {
                    new ResidentMemberSpec("沈长青", 24, ProfessionType.Unassigned),
                    new ResidentMemberSpec("沈林氏", 22, ProfessionType.Unassigned)
                },
                optionalHouseId: h1.HouseId,
                initialFoodStored: 60f);

            var hh2 = world.Population.CreateInitialHousehold(
                "顾氏",
                new[]
                {
                    new ResidentMemberSpec("顾文远", 26, ProfessionType.Unassigned),
                    new ResidentMemberSpec("顾许氏", 24, ProfessionType.Unassigned)
                },
                optionalHouseId: h2.HouseId,
                initialFoodStored: 60f);

            int firstBornId = -1;
            world.Population.OnResidentBorn += evt =>
            {
                if (firstBornId < 0) firstBornId = evt.ResidentId;
            };

            // 持续供粮推进最多 5 年，验证新生儿诞生
            for (int day = 0; day < 360 * 5 && firstBornId < 0; day++)
            {
                world.Population.DeliverFoodToHousehold(hh1.HouseholdId, 10f);
                world.Population.DeliverFoodToHousehold(hh2.HouseholdId, 10f);
                world.AdvanceDays(1);
            }

            Assert.That(firstBornId, Is.GreaterThan(0), "应于 5 年内触发本地繁衍诞生新生儿");
            var newborn = world.Population.Residents[firstBornId];
            Assert.That(newborn.AgeStage, Is.EqualTo(AgeStage.Minor));
            Assert.That(newborn.Profession, Is.EqualTo(ProfessionType.None));

            // 继续供粮推进 15 年（5400 天），验证新生儿成年转无业
            for (int day = 0; day < 360 * 15; day++)
            {
                world.Population.DeliverFoodToHousehold(hh1.HouseholdId, 15f);
                world.Population.DeliverFoodToHousehold(hh2.HouseholdId, 15f);
                world.AdvanceDays(1);
            }

            Assert.That(newborn.IsAlive, Is.True);
            Assert.That(newborn.AgeStage, Is.EqualTo(AgeStage.Adult));
            Assert.That(newborn.Profession, Is.EqualTo(ProfessionType.Unassigned));
        }

        [Test]
        public void AC07_RefugeeAdmission_HomelessStarvesAtDay8_HousedSurvivesAndAssignable()
        {
            var world = new CountySimulationWorld(seed: 13680303UL);
            var house = world.Population.RegisterHouse(6, 60f);

            // A 户无房流民
            var refugeeA = world.Population.AdmitRefugeeHousehold(
                new[]
                {
                    new ResidentMemberSpec("流民甲", 30),
                    new ResidentMemberSpec("流民乙", 28)
                },
                optionalHouseId: null,
                householdName: "流民A户");

            // B 户配房供粮流民
            var refugeeB = world.Population.AdmitRefugeeHousehold(
                new[]
                {
                    new ResidentMemberSpec("流民丙", 29),
                    new ResidentMemberSpec("流民丁", 27)
                },
                optionalHouseId: house.HouseId,
                householdName: "流民B户");

            foreach (int id in refugeeA.MemberIds.Concat(refugeeB.MemberIds))
            {
                Assert.That(world.Population.Residents[id].Profession, Is.EqualTo(ProfessionType.Unassigned));
            }

            world.Population.DeliverFoodToHousehold(refugeeB.HouseholdId, 40f);
            world.AdvanceDays(8);

            // A 户第 8 天断粮减员 1 人
            Assert.That(world.Population.GetAliveMemberCount(refugeeA), Is.EqualTo(1));

            // B 户稳定存活并可强制指派职业
            Assert.That(world.Population.GetAliveMemberCount(refugeeB), Is.EqualTo(2));
            var assignRes = world.Population.ForceAssignProfession(refugeeB.MemberIds[0], ProfessionType.Farmer);
            Assert.That(assignRes.IsSuccess, Is.True);
        }

        [Test]
        public void AC08_CustomMxNFarmlandBuild_CostWorkersValidationHarvestAndRelease()
        {
            // 1. 验证余额不足、非法尺寸（7×1）拦截
            var poorWorld = new CountySimulationWorld(
                seed: 13680101UL,
                financeRules: new FinanceRulesConfig { InitialCountyCoin = 15f });
            Assert.That(poorWorld.Agriculture.TryBuildFarmland(1, 1, currentDay: 1, chargeFinance: true), Is.Null);
            Assert.That(poorWorld.Finance.CountyBalance, Is.EqualTo(15f).Within(0.01f));

            // 2. 正常三系统闭环：开垦 3×2 农田（6 格 × 20 银钱 = 120 银钱，容工上限 6）
            var world = new CountySimulationWorld(seed: 13680101UL);
            var house = world.Population.RegisterHouse(6, 60f);
            var household = world.Population.CreateInitialHousehold(
                "农家",
                new[] { new ResidentMemberSpec("大农", 30, ProfessionType.Farmer, explicitResidentId: 101) },
                optionalHouseId: house.HouseId,
                initialFoodStored: 35f);

            // 拦截超限尺寸 7×1
            var badSize = world.Agriculture.ValidateBuildFarmland(new GridFootprint(0, 0, 7, 1), checkFinance: true);
            Assert.That(badSize.IsValid, Is.False);
            Assert.That(badSize.FailureReason, Is.EqualTo(FarmlandBuildFailureReason.InvalidDimensions));

            // 合法 3×2 落田
            var fp = new GridFootprint(0, 0, 3, 2);
            var plot = world.Agriculture.TryBuildFarmland(3, 2, explicitFootprint: fp, currentDay: 1, chargeFinance: true);
            Assert.That(plot, Is.Not.Null);
            Assert.That(plot.AreaCells, Is.EqualTo(6));
            Assert.That(plot.MaxWorkers, Is.EqualTo(6));
            Assert.That(world.Finance.CountyBalance, Is.EqualTo(380f).Within(0.01f)); // 500 - 120 = 380

            // 拦截重叠占格
            var overlap = world.Agriculture.ValidateBuildFarmland(new GridFootprint(1, 1, 2, 2), checkFinance: true);
            Assert.That(overlap.IsValid, Is.False);
            Assert.That(overlap.FailureReason, Is.EqualTo(FarmlandBuildFailureReason.OverlapsExisting));

            // 派 1 名有房 Farmer、收租率 30%，步进 +30 天 -> 总产 60，农户自留 42（扣当日口粮后留存），县库入账 18
            Assert.That(world.Agriculture.AssignFarmerToPlot(101, plot.PlotId), Is.True);

            HarvestCompletedEvent? lastHarvest = null;
            world.Agriculture.OnHarvestCompleted += evt => lastHarvest = evt;

            world.AdvanceDays(30);

            Assert.That(lastHarvest.HasValue, Is.True);
            Assert.That(lastHarvest.Value.GrossGrain, Is.EqualTo(60f).Within(0.01f));
            Assert.That(lastHarvest.Value.KeepGrain, Is.EqualTo(42f).Within(0.01f));
            Assert.That(lastHarvest.Value.RentCoin, Is.EqualTo(18f).Within(0.01f));

            // 35 初始粮 - 30 天消耗(30) + 第 30 天自留(42) = 47
            Assert.That(household.FoodStored, Is.EqualTo(47f).Within(0.01f));
            Assert.That(world.Finance.CountyBalance, Is.EqualTo(398f).Within(0.01f));
            Assert.That(world.Finance.Ledger.Count, Is.EqualTo(2));

            // 拆除后释放全部 6 格占用
            Assert.That(world.Agriculture.RemoveFarmland(plot.PlotId), Is.True);
            Assert.That(world.Grid.CanPlace(fp), Is.True);
        }

        [Test]
        public void AC09_RentRateLeverage_HighRentStarvesAndFreesSlots_LowRentBreedsWithLowerTreasury()
        {
            CountySimulationWorld CreatePresetDWorld(float rentRate)
            {
                var world = new CountySimulationWorld(seed: 13680404UL);
                var h1 = world.Population.RegisterHouse(6, 60f);
                var h2 = world.Population.RegisterHouse(6, 60f);

                world.Population.CreateInitialHousehold(
                    "陆氏农户",
                    new[]
                    {
                        new ResidentMemberSpec("陆阿农", 27, ProfessionType.Farmer, 101),
                        new ResidentMemberSpec("陆吴氏", 25, ProfessionType.Farmer, 102)
                    },
                    optionalHouseId: h1.HouseId,
                    initialFoodStored: 30f);

                world.Population.CreateInitialHousehold(
                    "钱氏农户",
                    new[]
                    {
                        new ResidentMemberSpec("钱耕夫", 28, ProfessionType.Farmer, 201),
                        new ResidentMemberSpec("钱赵氏", 26, ProfessionType.Farmer, 202)
                    },
                    optionalHouseId: h2.HouseId,
                    initialFoodStored: 30f);

                world.Agriculture.RegisterInitialPlot(1, 4, new[] { 101, 102, 201, 202 }, new GridFootprint(-1, -3, 2, 2));
                world.Agriculture.SetFarmRentRate(rentRate);
                return world;
            }

            // 场景 1：80% 高收租率推进 90 天 -> 断粮减员并自动释放农田工位
            var highRentWorld = CreatePresetDWorld(0.80f);
            highRentWorld.AdvanceDays(90);
            Assert.That(highRentWorld.Population.GetSummary().TotalPopulation, Is.LessThan(4), "80% 高租应导致断粮减员");
            Assert.That(highRentWorld.Agriculture.GetTotalAssignedWorkers(), Is.LessThan(4), "减员后应自动释放农田工位");

            // 场景 2：10% 低收租率推进 1 年 vs 30% 中等收租率对比财政收入
            var lowRentWorld = CreatePresetDWorld(0.10f);
            lowRentWorld.AdvanceDays(360);

            var midRentWorld = CreatePresetDWorld(0.30f);
            midRentWorld.AdvanceDays(360);

            Assert.That(lowRentWorld.Population.GetSummary().TotalPopulation, Is.GreaterThan(4), "10% 低租应余粮充裕并实现繁衍");
            Assert.That(lowRentWorld.Finance.CountyBalance, Is.LessThan(midRentWorld.Finance.CountyBalance), "低收租率下县库收入应显著低于 30% 基准");
        }

        [Test]
        public void AC12_DragBoxSelectionMath_GridCoordsCenterFormulaBoundsAndCostScaling()
        {
            var world = new CountySimulationWorld(seed: 13680101UL);

            // 验证 v1.3.1 锁定坐标公式：2×2 起点 (-3,-3) 中心为 (-10, -10)；1×1 起点 (-2,0) 中心为 (-8, 0)
            new GridFootprint(-3, -3, 2, 2).GetWorldCenter(4.0f, out float cx, out float cz);
            Assert.That(cx, Is.EqualTo(-10.0f).Within(0.001f));
            Assert.That(cz, Is.EqualTo(-10.0f).Within(0.001f));
            new GridFootprint(-2, 0, 1, 1).GetWorldCenter(4.0f, out float hx, out float hz);
            Assert.That(hx, Is.EqualTo(-8.0f).Within(0.001f));
            Assert.That(hz, Is.EqualTo(0.0f).Within(0.001f));

            // 四象限框选对角均能得到规范 M×N 占位
            var ne = GridFootprint.FromDragCorners(0, 0, 2, 1);
            var sw = GridFootprint.FromDragCorners(2, 1, 0, 0);
            var nw = GridFootprint.FromDragCorners(2, 0, 0, 1);
            var se = GridFootprint.FromDragCorners(0, 1, 2, 0);
            Assert.That(ne, Is.EqualTo(new GridFootprint(0, 0, 3, 2)));
            Assert.That(sw, Is.EqualTo(ne));
            Assert.That(nw, Is.EqualTo(ne));
            Assert.That(se, Is.EqualTo(ne));

            // 3×2 = 6 格 × 20 银钱 = 120 银钱，容工上限 6
            var validCheck = world.Agriculture.ValidateBuildFarmland(ne, checkFinance: true);
            Assert.That(validCheck.IsValid, Is.True);
            Assert.That(validCheck.BuildCostCoin, Is.EqualTo(120f).Within(0.01f));
            Assert.That(validCheck.MaxWorkers, Is.EqualTo(6));

            var plot = world.Agriculture.TryBuildFarmland(3, 2, explicitFootprint: ne, currentDay: 1, chargeFinance: true);
            Assert.That(plot, Is.Not.Null);
            Assert.That(world.Finance.CountyBalance, Is.EqualTo(380f).Within(0.01f));

            // 超出地图边界 [-12, 12] 必须拦截
            var oobCheck = world.Agriculture.ValidateBuildFarmland(new GridFootprint(11, 11, 3, 3), checkFinance: true);
            Assert.That(oobCheck.IsValid, Is.False);
            Assert.That(oobCheck.FailureReason, Is.EqualTo(FarmlandBuildFailureReason.OutOfBounds));

            // 余额不足（将余额降至 50，尝试 3×2 需 120）必须拦截
            world.Finance.TrySpendCounty(330f, "测试扣款", 1);
            var poorCheck = world.Agriculture.ValidateBuildFarmland(new GridFootprint(-5, -5, 3, 2), checkFinance: true);
            Assert.That(poorCheck.IsValid, Is.False);
            Assert.That(poorCheck.FailureReason, Is.EqualTo(FarmlandBuildFailureReason.InsufficientFunds));

            // 拆除后网格释放，可原位重建
            Assert.That(world.Agriculture.RemoveFarmland(plot.PlotId), Is.True);
            Assert.That(world.Grid.CanPlace(ne), Is.True);
        }

        [Test]
        public void Determinism_SameSeedProducesIdenticalStateAfter5Years()
        {
            CountySimulationWorld RunFiveYears(ulong seed)
            {
                var world = new CountySimulationWorld(seed: seed);
                var h1 = world.Population.RegisterHouse(6, 60f);
                world.Population.CreateInitialHousehold(
                    "确定性户",
                    new[]
                    {
                        new ResidentMemberSpec("甲", 24, ProfessionType.Farmer, 101),
                        new ResidentMemberSpec("乙", 22, ProfessionType.Farmer, 102)
                    },
                    optionalHouseId: h1.HouseId,
                    initialFoodStored: 40f);
                world.Agriculture.RegisterInitialPlot(1, 2, new[] { 101, 102 }, new GridFootprint(0, 0, 1, 1));
                world.AdvanceDays(360 * 5);
                return world;
            }

            var worldA = RunFiveYears(13680999UL);
            var worldB = RunFiveYears(13680999UL);

            var snapA = worldA.GetCurrentSnapshot();
            var snapB = worldB.GetCurrentSnapshot();

            Assert.That(snapA.TotalPopulation, Is.EqualTo(snapB.TotalPopulation));
            Assert.That(snapA.TotalFoodStored, Is.EqualTo(snapB.TotalFoodStored).Within(0.0001f));
            Assert.That(snapA.CountyBalance, Is.EqualTo(snapB.CountyBalance).Within(0.0001f));
            Assert.That(worldA.EventLog.Count, Is.EqualTo(worldB.EventLog.Count));
        }
    }
}
