using System;
using System.IO;
using MingCounty.Core.Agriculture;
using MingCounty.Core.Finance;
using MingCounty.Core.Population;
using UnityEngine;

namespace MingCounty.Data.Configs
{
    [Serializable]
    public sealed class ResidentRulesDto
    {
        public int daysPerMonth = 30;
        public int monthsPerYear = 12;
        public float secondsPerGameDayAt1x = 2.0f;
        public int adultAgeYears = 15;
        public int elderAgeYears = 60;
        public int naturalDeathMinAgeYears = 60;
        public int maxLifespanYears = 80;
        public float elderDailyDeathChance = 0.0005f;
        public int starvationGraceDays = 7;
        public int subsequentStarvationLossDays = 3;
        public int birthMinParentAgeYears = 18;
        public int birthMaxParentAgeYears = 45;
        public int birthMinAdultCount = 2;
        public float birthMinFoodReserve = 15.0f;
        public int birthCooldownDays = 360;
        public float birthDailyChance = 0.004f;
        public float minorDailyFood = 0.5f;
        public float adultDailyFood = 1.0f;
        public float elderDailyFood = 0.8f;
        public int defaultHouseResidentCapacity = 6;
        public float defaultHouseFoodStorageCapacity = 60.0f;

        public ResidentRulesConfig ToCoreConfig()
        {
            return new ResidentRulesConfig
            {
                DaysPerMonth = daysPerMonth > 0 ? daysPerMonth : 30,
                MonthsPerYear = monthsPerYear > 0 ? monthsPerYear : 12,
                SecondsPerGameDayAt1x = secondsPerGameDayAt1x > 0f ? secondsPerGameDayAt1x : 2.0f,
                AdultAgeYears = adultAgeYears > 0 ? adultAgeYears : 15,
                ElderAgeYears = elderAgeYears > 0 ? elderAgeYears : 60,
                NaturalDeathMinAgeYears = naturalDeathMinAgeYears > 0 ? naturalDeathMinAgeYears : 60,
                MaxLifespanYears = maxLifespanYears > 0 ? maxLifespanYears : 80,
                ElderDailyDeathChance = Mathf.Max(0f, elderDailyDeathChance),
                StarvationGraceDays = Mathf.Max(0, starvationGraceDays),
                SubsequentStarvationLossDays = Mathf.Max(1, subsequentStarvationLossDays),
                BirthMinParentAgeYears = Mathf.Max(1, birthMinParentAgeYears),
                BirthMaxParentAgeYears = Mathf.Max(birthMinParentAgeYears, birthMaxParentAgeYears),
                BirthMinAdultCount = Mathf.Max(1, birthMinAdultCount),
                BirthMinFoodReserve = Mathf.Max(0f, birthMinFoodReserve),
                BirthCooldownDays = Mathf.Max(1, birthCooldownDays),
                BirthDailyChance = Mathf.Max(0f, birthDailyChance),
                MinorDailyFood = minorDailyFood > 0f ? minorDailyFood : 0.5f,
                AdultDailyFood = adultDailyFood > 0f ? adultDailyFood : 1.0f,
                ElderDailyFood = elderDailyFood > 0f ? elderDailyFood : 0.8f,
                DefaultHouseResidentCapacity = defaultHouseResidentCapacity > 0 ? defaultHouseResidentCapacity : 6,
                DefaultHouseFoodStorageCapacity = defaultHouseFoodStorageCapacity >= 0f ? defaultHouseFoodStorageCapacity : 60.0f
            };
        }
    }

    [Serializable]
    public sealed class AgricultureRulesDto
    {
        public float cellSizeMeters = 4.0f;
        public int minWidthCells = 1;
        public int maxWidthCells = 6;
        public int minHeightCells = 1;
        public int maxHeightCells = 6;
        public float costPerCellCoin = 20.0f;
        public int maxWorkersPerCell = 1;
        public int harvestCycleDays = 30;
        public float grainPerWorkerPerHarvest = 60.0f;
        public float grainPerCellBonusPerHarvest = 0.0f;
        public float adultEfficiency = 1.0f;
        public float elderEfficiency = 0.5f;
        public float defaultFarmRentRate = 0.30f;
        public float minFarmRentRate = 0.0f;
        public float maxFarmRentRate = 0.90f;
        public float rentGrainToCoinRate = 1.0f;

        public AgricultureRulesConfig ToCoreConfig()
        {
            int minW = Mathf.Max(1, minWidthCells);
            int maxW = Mathf.Max(minW, maxWidthCells > 0 ? maxWidthCells : 6);
            int minH = Mathf.Max(1, minHeightCells);
            int maxH = Mathf.Max(minH, maxHeightCells > 0 ? maxHeightCells : 6);

            return new AgricultureRulesConfig
            {
                CellSizeMeters = cellSizeMeters > 0.1f ? cellSizeMeters : 4.0f,
                PlotBuildCostBaseCoin = 0f,
                PlotBuildCostPerCellCoin = costPerCellCoin >= 0f ? costPerCellCoin : 20.0f,
                MinPlotWidthCells = minW,
                MaxPlotWidthCells = maxW,
                MinPlotHeightCells = minH,
                MaxPlotHeightCells = maxH,
                DefaultPlotWidthCells = 1,
                DefaultPlotHeightCells = 1,
                MaxWorkersBase = 0f,
                MaxWorkersPerCell = maxWorkersPerCell > 0 ? maxWorkersPerCell : 1,
                MinWorkersPerPlot = 1,
                HarvestCycleDays = harvestCycleDays > 0 ? harvestCycleDays : 30,
                GrainPerWorkerPerHarvest = grainPerWorkerPerHarvest > 0f ? grainPerWorkerPerHarvest : 60.0f,
                GrainPerCellBonusPerHarvest = Mathf.Max(0f, grainPerCellBonusPerHarvest),
                AdultEfficiency = adultEfficiency > 0f ? adultEfficiency : 1.0f,
                ElderEfficiency = elderEfficiency > 0f ? elderEfficiency : 0.5f,
                DefaultFarmRentRate = Mathf.Clamp(defaultFarmRentRate, 0f, 1f),
                MinFarmRentRate = Mathf.Clamp(minFarmRentRate, 0f, 1f),
                MaxFarmRentRate = Mathf.Clamp(maxFarmRentRate, 0f, 1f),
                RentGrainToCoinRate = rentGrainToCoinRate > 0f ? rentGrainToCoinRate : 1.0f
            };
        }
    }

    [Serializable]
    public sealed class FinanceRulesDto
    {
        public string currencyDisplayName = "银钱";
        public float initialCountyCoin = 500.0f;
        public float initialHouseholdCoin = 0.0f;
        public bool allowCountyDebt = false;
        public int maxLedgerEntries = 2000;

        public FinanceRulesConfig ToCoreConfig()
        {
            return new FinanceRulesConfig
            {
                CurrencyDisplayName = string.IsNullOrEmpty(currencyDisplayName) ? "银钱" : currencyDisplayName,
                InitialCountyCoin = Mathf.Max(0f, initialCountyCoin),
                InitialHouseholdCoin = Mathf.Max(0f, initialHouseholdCoin),
                AllowCountyDebt = allowCountyDebt,
                MaxLedgerEntries = maxLedgerEntries > 10 ? maxLedgerEntries : 2000
            };
        }
    }

    [Serializable]
    public sealed class CameraControlRulesDto
    {
        public float fov = 35.0f;
        public float defaultPitchAngle = 45.0f;
        public float minPitchAngle = 38.0f;
        public float maxPitchAngle = 54.0f;
        public float defaultYawAngle = 0.0f;
        public bool allowYawRotation = false;
        public float defaultDistance = 40.0f;
        public float minDistance = 15.0f;
        public float maxDistance = 80.0f;
        public float panSpeed = 28.0f;
        public float dragPanSensitivity = 0.06f;
        public float zoomSpeed = 6.0f;
        public float keyRotateSpeed = 90.0f;
        public float dragRotateSensitivity = 0.25f;
        public float moveDamping = 12.0f;
        public float zoomDamping = 12.0f;
        public float rotateDamping = 14.0f;
        public float boundsMinX = -50.0f;
        public float boundsMinZ = -50.0f;
        public float boundsMaxX = 50.0f;
        public float boundsMaxZ = 50.0f;
    }

    /// <summary>
    /// 通用 JSON 配置加载工具：支持相对项目路径（Assets/_Project/Configs/Json/...）与绝对路径，缺失时安全回退默认对象。
    /// </summary>
    public static class JsonConfigLoader
    {
        public const string DefaultJsonFolderAssetPath = "Assets/_Project/Configs/Json";

        public static string ResolveFullPath(string assetOrAbsolutePath)
        {
            if (string.IsNullOrEmpty(assetOrAbsolutePath))
            {
                return string.Empty;
            }

            if (Path.IsPathRooted(assetOrAbsolutePath))
            {
                return assetOrAbsolutePath;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.Combine(projectRoot, assetOrAbsolutePath);
        }

        public static T LoadFromAssetPathOrDefault<T>(string assetPath, out bool loadedFromDisk) where T : new()
        {
            loadedFromDisk = false;
            string fullPath = ResolveFullPath(assetPath);
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
            {
                Debug.LogWarning($"[JsonConfigLoader] Config file not found at '{assetPath}', using default {typeof(T).Name}.");
                return new T();
            }

            try
            {
                string json = File.ReadAllText(fullPath);
                T parsed = JsonUtility.FromJson<T>(json);
                if (parsed == null)
                {
                    Debug.LogWarning($"[JsonConfigLoader] Failed to parse '{assetPath}' as {typeof(T).Name}, using defaults.");
                    return new T();
                }

                loadedFromDisk = true;
                return parsed;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[JsonConfigLoader] Exception reading '{assetPath}': {ex.Message}. Using defaults.");
                return new T();
            }
        }

        public static T LoadFromJsonOrDefault<T>(string json) where T : new()
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new T();
            }

            T parsed = JsonUtility.FromJson<T>(json);
            return parsed != null ? parsed : new T();
        }
    }
}
