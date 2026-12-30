using System;
using UnityEngine;

namespace MingCounty.Data.Configs
{
    [Serializable]
    public struct Vec3Dto
    {
        public float x;
        public float y;
        public float z;

        public Vector3 ToVector3() => new Vector3(x, y, z);
    }

    [Serializable]
    public struct Vec2Dto
    {
        public float x;
        public float z;

        public Vector2 ToVector2() => new Vector2(x, z);
    }

    [Serializable]
    public sealed class EnabledSystemsDto
    {
        public bool resident = true;
        public bool agriculture = true;
        public bool finance = true;
    }

    [Serializable]
    public sealed class TimeSettingsDto
    {
        public int startYear = 1;
        public int startMonth = 1;
        public int startDay = 1;
        public int daysPerMonth = 30;
        public int monthsPerYear = 12;
        public float secondsPerGameDayAt1x = 2.0f;
        public float defaultTimeScale = 0.0f;
    }

    [Serializable]
    public sealed class CameraConfigDto
    {
        public float fov = 35.0f;
        public float pitchAngle = 45.0f;
        public float yawAngle = 0.0f;
        public float defaultDistance = 40.0f;
        public float minDistance = 15.0f;
        public float maxDistance = 80.0f;
        public Vec3Dto initialFocus;
        public Vec2Dto boundsMin = new Vec2Dto { x = -50f, z = -50f };
        public Vec2Dto boundsMax = new Vec2Dto { x = 50f, z = 50f };
    }

    [Serializable]
    public sealed class StaticPropDto
    {
        public string objectId;
        public string prefabKey;
        public int gridX;
        public int gridZ;
        public int widthCells;
        public int heightCells;
        public bool occupiesGrid = true;
        public Vec3Dto position;
        public float rotationY;
        public Vec3Dto scale = new Vec3Dto { x = 1f, y = 1f, z = 1f };
    }

    [Serializable]
    public sealed class TerrainConfigDto
    {
        public string groundPrefabKey = "env_ground_jiangnan_flat";
        public float cellSizeMeters = 4.0f;
        public int minGridX = -12;
        public int maxGridX = 12;
        public int minGridZ = -12;
        public int maxGridZ = 12;
        public float sizeX = 100.0f;
        public float sizeZ = 100.0f;
        public float gridCellSize = 4.0f;
        public StaticPropDto[] staticProps = Array.Empty<StaticPropDto>();

        public float ResolveCellSize() => cellSizeMeters > 0.1f ? cellSizeMeters : (gridCellSize > 0.1f ? gridCellSize : 4.0f);
    }

    [Serializable]
    public sealed class FinanceInitDto
    {
        public float initialCountyCoin = 500.0f;
        public bool allowCountyDebt = false;
    }

    [Serializable]
    public sealed class HouseConfigDto
    {
        public int houseId;
        public string prefabKey = "bld_house_thatch_lv1";
        public Vec3Dto position;
        public float rotationY;
        public int residentCapacity = 6;
        public float foodStorageCapacity = 60.0f;
        public int gridX;
        public int gridZ;
        public int widthCells;
        public int heightCells;
    }

    [Serializable]
    public sealed class PlotConfigDto
    {
        public int plotId;
        public string tilePrefabKey = "bld_rice_paddy_lv1";
        public string prefabKey;
        public Vec3Dto position;
        public float rotationY;
        public int maxWorkers;
        public int[] assignedResidentIds = Array.Empty<int>();
        public int gridX;
        public int gridZ;
        public int widthCells = 1;
        public int heightCells = 1;

        public string ResolvePrefabKey()
        {
            if (!string.IsNullOrEmpty(tilePrefabKey)) return tilePrefabKey;
            if (!string.IsNullOrEmpty(prefabKey)) return prefabKey;
            return "bld_rice_paddy_lv1";
        }
    }

    [Serializable]
    public sealed class AgricultureInitDto
    {
        public float farmRentRate = 0.30f;
        public PlotConfigDto[] plots = Array.Empty<PlotConfigDto>();
    }

    [Serializable]
    public sealed class MemberConfigDto
    {
        public int residentId;
        public string name;
        public int ageYears;
        public string profession;
        public string prefabKey;
    }

    [Serializable]
    public sealed class HouseholdConfigDto
    {
        public int householdId;
        public string name;
        public int houseId = -1;
        public float foodStored;
        public float initialCoin;
        public Vec3Dto spawnPosition;
        public MemberConfigDto[] members = Array.Empty<MemberConfigDto>();
    }

    /// <summary>
    /// R1 数据驱动场景配置 DTO（原生兼容 JsonUtility，对应 scene_system_test_default.json 及各预设 JSON）。
    /// 业务 ID 统一从 1 起编，<= 0（约定 -1）表示空引用。
    /// </summary>
    [Serializable]
    public sealed class SceneConfigData
    {
        public string schemaVersion = "1.0";
        public string sceneId = "preset_a_poor_hamlet";
        public string displayName = "荒废贫困寨子";
        public string description = string.Empty;
        public int randomSeed = 13680101;
        public EnabledSystemsDto enabledSystems = new EnabledSystemsDto();
        public TimeSettingsDto timeSettings = new TimeSettingsDto();
        public CameraConfigDto camera = new CameraConfigDto();
        public TerrainConfigDto terrain = new TerrainConfigDto();
        public FinanceInitDto finance = new FinanceInitDto();
        public HouseConfigDto[] houses = Array.Empty<HouseConfigDto>();
        public AgricultureInitDto agriculture = new AgricultureInitDto();
        public HouseholdConfigDto[] households = Array.Empty<HouseholdConfigDto>();
    }
}
