using System;

namespace MingCounty.Core.Population
{
    /// <summary>
    /// 居民系统 v1 全局规则配置（对应 CFG_ResidentRules + CFG_AgeStageTable + CFG_ProfessionTable）。
    /// </summary>
    public sealed class ResidentRulesConfig
    {
        public int DaysPerMonth { get; set; } = 30;
        public int MonthsPerYear { get; set; } = 12;
        public float SecondsPerGameDayAt1x { get; set; } = 2.0f;

        public int AdultAgeYears { get; set; } = 15;
        public int ElderAgeYears { get; set; } = 60;
        public int NaturalDeathMinAgeYears { get; set; } = 60;
        public int MaxLifespanYears { get; set; } = 80;
        public float ElderDailyDeathChance { get; set; } = 0.0005f;

        public int StarvationGraceDays { get; set; } = 7;
        public int SubsequentStarvationLossDays { get; set; } = 3;

        public int BirthMinParentAgeYears { get; set; } = 18;
        public int BirthMaxParentAgeYears { get; set; } = 45;
        public int BirthMinAdultCount { get; set; } = 2;
        public float BirthMinFoodReserve { get; set; } = 15.0f;
        public int BirthCooldownDays { get; set; } = 360;
        public float BirthDailyChance { get; set; } = 0.004f;

        public float MinorDailyFood { get; set; } = 0.5f;
        public float AdultDailyFood { get; set; } = 1.0f;
        public float ElderDailyFood { get; set; } = 0.8f;

        public int DefaultHouseResidentCapacity { get; set; } = 6;
        public float DefaultHouseFoodStorageCapacity { get; set; } = 60.0f;

        public int DaysPerYear => Math.Max(1, DaysPerMonth) * Math.Max(1, MonthsPerYear);

        public AgeStage EvaluateAgeStage(int ageYears)
        {
            if (ageYears >= ElderAgeYears) return AgeStage.Elder;
            if (ageYears >= AdultAgeYears) return AgeStage.Adult;
            return AgeStage.Minor;
        }

        public float GetDailyFoodNeed(AgeStage stage)
        {
            switch (stage)
            {
                case AgeStage.Minor: return MinorDailyFood;
                case AgeStage.Elder: return ElderDailyFood;
                default: return AdultDailyFood;
            }
        }

        public bool CanHoldProfession(AgeStage stage)
        {
            return stage != AgeStage.Minor;
        }

        public static bool IsLockedProfession(ProfessionType profession)
        {
            return profession == ProfessionType.Farmer
                || profession == ProfessionType.Artisan
                || profession == ProfessionType.Bailiff;
        }

        public static bool AllowForceAssign(ProfessionType targetProfession)
        {
            return IsLockedProfession(targetProfession);
        }

        public static string GetAgeStageDisplayName(AgeStage stage)
        {
            switch (stage)
            {
                case AgeStage.Minor: return "未成年";
                case AgeStage.Adult: return "青壮年";
                case AgeStage.Elder: return "老年";
                default: return stage.ToString();
            }
        }

        public static string GetProfessionDisplayName(ProfessionType profession)
        {
            switch (profession)
            {
                case ProfessionType.None: return "未成年";
                case ProfessionType.Unassigned: return "无业";
                case ProfessionType.Farmer: return "农民";
                case ProfessionType.Artisan: return "工匠";
                case ProfessionType.Bailiff: return "差役";
                default: return profession.ToString();
            }
        }

        public ResidentRulesConfig Clone()
        {
            return (ResidentRulesConfig)MemberwiseClone();
        }
    }
}
