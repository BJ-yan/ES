using System.Collections.Generic;

namespace MingCounty.Core.Population
{
    /// <summary>
    /// R1 抽象房屋槽位状态（后续由独立房屋/建造系统接管扩展）。
    /// </summary>
    public sealed class HouseSlotState
    {
        public int HouseId { get; }
        public int ResidentCapacity { get; set; }
        public float FoodStorageCapacity { get; set; }
        public int? OccupiedByHouseholdId { get; set; }

        public bool IsOccupied => OccupiedByHouseholdId.HasValue;

        public HouseSlotState(int houseId, int residentCapacity, float foodStorageCapacity)
        {
            HouseId = houseId;
            ResidentCapacity = residentCapacity;
            FoodStorageCapacity = foodStorageCapacity;
        }
    }

    /// <summary>
    /// 家庭（户）核心状态：承载房屋绑定、储粮、断粮天数、生育冷却与成员 ID。
    /// </summary>
    public sealed class HouseholdState
    {
        public int HouseholdId { get; }
        public string Name { get; set; }
        public int? HouseId { get; set; }
        public float FoodStored { get; set; }
        public float TodayIncomingFood { get; set; }
        public int StarvationDays { get; set; }
        public int DaysSinceLastBirth { get; set; }
        public ProfessionType FamilyOriginProfession { get; set; }
        public bool IsActive { get; set; } = true;
        public List<int> MemberIds { get; } = new List<int>();

        public bool HasHouse => HouseId.HasValue;

        public HouseholdState(int householdId, string name, int initialDaysSinceLastBirth)
        {
            HouseholdId = householdId;
            Name = string.IsNullOrEmpty(name) ? $"第{householdId}户" : name;
            DaysSinceLastBirth = initialDaysSinceLastBirth;
        }
    }

    /// <summary>
    /// 居民个体核心状态：承载年龄（天）、年龄段、职业与存活标志。
    /// </summary>
    public sealed class ResidentState
    {
        public int ResidentId { get; }
        public int HouseholdId { get; }
        public string Name { get; set; }
        public int AgeDays { get; set; }
        public AgeStage AgeStage { get; set; }
        public ProfessionType Profession { get; set; }
        public bool IsAlive { get; set; } = true;

        public ResidentState(
            int residentId,
            int householdId,
            string name,
            int ageDays,
            AgeStage ageStage,
            ProfessionType profession)
        {
            ResidentId = residentId;
            HouseholdId = householdId;
            Name = string.IsNullOrEmpty(name) ? $"居民#{residentId}" : name;
            AgeDays = ageDays;
            AgeStage = ageStage;
            Profession = profession;
        }

        public int GetAgeYears(int daysPerYear)
        {
            return daysPerYear > 0 ? AgeDays / daysPerYear : 0;
        }
    }

    /// <summary>
    /// 接纳流民或初始化场景成员规格。
    /// </summary>
    public readonly struct ResidentMemberSpec
    {
        public int? ExplicitResidentId { get; }
        public string Name { get; }
        public int AgeYears { get; }
        public ProfessionType? InitialProfession { get; }

        public ResidentMemberSpec(
            string name,
            int ageYears,
            ProfessionType? initialProfession = null,
            int? explicitResidentId = null)
        {
            Name = name;
            AgeYears = ageYears;
            InitialProfession = initialProfession;
            ExplicitResidentId = explicitResidentId;
        }
    }

    /// <summary>
    /// 人口与户籍统计快照。
    /// </summary>
    public readonly struct PopulationSummary
    {
        public int TotalPopulation { get; }
        public int MinorCount { get; }
        public int AdultCount { get; }
        public int ElderCount { get; }
        public int UnassignedCount { get; }
        public int AssignedWorkerCount { get; }
        public int FarmerCount { get; }
        public int ArtisanCount { get; }
        public int BailiffCount { get; }
        public int ActiveHouseholds { get; }
        public int HomelessHouseholds { get; }
        public int StarvingHouseholds { get; }
        public int TotalHouses { get; }
        public int OccupiedHouses { get; }
        public float TotalFoodStored { get; }

        public PopulationSummary(
            int totalPopulation,
            int minorCount,
            int adultCount,
            int elderCount,
            int unassignedCount,
            int assignedWorkerCount,
            int farmerCount,
            int artisanCount,
            int bailiffCount,
            int activeHouseholds,
            int homelessHouseholds,
            int starvingHouseholds,
            int totalHouses,
            int occupiedHouses,
            float totalFoodStored)
        {
            TotalPopulation = totalPopulation;
            MinorCount = minorCount;
            AdultCount = adultCount;
            ElderCount = elderCount;
            UnassignedCount = unassignedCount;
            AssignedWorkerCount = assignedWorkerCount;
            FarmerCount = farmerCount;
            ArtisanCount = artisanCount;
            BailiffCount = bailiffCount;
            ActiveHouseholds = activeHouseholds;
            HomelessHouseholds = homelessHouseholds;
            StarvingHouseholds = starvingHouseholds;
            TotalHouses = totalHouses;
            OccupiedHouses = occupiedHouses;
            TotalFoodStored = totalFoodStored;
        }
    }
}
