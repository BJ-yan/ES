using System;
using System.Collections.Generic;
using MingCounty.Core.Agriculture;
using MingCounty.Core.Finance;
using MingCounty.Core.Grid;
using MingCounty.Core.Population;
using MingCounty.Core.Simulation;
using MingCounty.Data.Assets;
using MingCounty.Data.Configs;
using MingCounty.Gameplay.CameraControl;
using UnityEngine;

namespace MingCounty.Gameplay.SceneLoader
{
    public sealed class SandboxLoadedSession
    {
        public SceneConfigData SceneConfig { get; set; }
        public CountySimulationWorld World { get; set; }
        public AssetManifestRegistry AssetRegistry { get; set; }
        public FallbackWhiteboxFactory WhiteboxFactory { get; set; }
        public SandboxSceneViewSync ViewSync { get; set; }
        public GameObject EnvironmentRoot { get; set; }
        public GameObject HousesRoot { get; set; }
        public GameObject FarmlandsRoot { get; set; }
        public GameObject UnitsRoot { get; set; }
    }

    /// <summary>
    /// R1 数据驱动场景加载器（实现 r1_scene_config_and_assets.md 6 步加载管线）：
    /// 读取 scene_*.json + asset_manifest_r1.json + 规则 JSON -> 重建 Core 世界 -> 实例化 3D 对象（含白盒 Fallback 与 M×N 农田）-> 绑定双向同步与镜头配置。
    /// </summary>
    public sealed class SandboxSceneLoader
    {
        public const string DefaultSceneAssetPath = "Assets/_Project/Configs/Json/scene_system_test_default.json";
        public const string ResidentRulesAssetPath = "Assets/_Project/Configs/Json/CFG_ResidentRules.json";
        public const string AgricultureRulesAssetPath = "Assets/_Project/Configs/Json/CFG_AgricultureV01Rules.json";
        public const string FinanceRulesAssetPath = "Assets/_Project/Configs/Json/CFG_FinanceV01Rules.json";
        public const string CameraRulesAssetPath = "Assets/_Project/Configs/Json/CFG_CameraControlRules.json";

        private SandboxLoadedSession _currentSession;

        public SandboxLoadedSession CurrentSession => _currentSession;

        public SandboxLoadedSession LoadFromAssetPaths(
            string sceneJsonAssetPath,
            Transform worldContainerRoot,
            IsometricCameraController cameraController = null,
            string manifestAssetPath = AssetManifestRegistry.DefaultManifestAssetPath,
            AssetCatalogSO catalogOverride = null)
        {
            var sceneConfig = JsonConfigLoader.LoadFromAssetPathOrDefault<SceneConfigData>(sceneJsonAssetPath, out _);
            var residentRulesDto = JsonConfigLoader.LoadFromAssetPathOrDefault<ResidentRulesDto>(ResidentRulesAssetPath, out _);
            var agriRulesDto = JsonConfigLoader.LoadFromAssetPathOrDefault<AgricultureRulesDto>(AgricultureRulesAssetPath, out _);
            var financeRulesDto = JsonConfigLoader.LoadFromAssetPathOrDefault<FinanceRulesDto>(FinanceRulesAssetPath, out _);
            var cameraRulesDto = JsonConfigLoader.LoadFromAssetPathOrDefault<CameraControlRulesDto>(CameraRulesAssetPath, out _);
            var registry = AssetManifestRegistry.LoadFromAssetPath(manifestAssetPath, catalogOverride);

            return LoadScene(
                sceneConfig,
                registry,
                worldContainerRoot,
                cameraController,
                residentRulesDto.ToCoreConfig(),
                agriRulesDto.ToCoreConfig(),
                financeRulesDto.ToCoreConfig(),
                cameraRulesDto);
        }

        public SandboxLoadedSession LoadScene(
            SceneConfigData sceneConfig,
            AssetManifestRegistry assetRegistry,
            Transform worldContainerRoot,
            IsometricCameraController cameraController = null,
            ResidentRulesConfig residentRules = null,
            AgricultureRulesConfig agricultureRules = null,
            FinanceRulesConfig financeRules = null,
            CameraControlRulesDto cameraRules = null)
        {
            if (sceneConfig == null) throw new ArgumentNullException(nameof(sceneConfig));
            if (assetRegistry == null) throw new ArgumentNullException(nameof(assetRegistry));
            if (worldContainerRoot == null) throw new ArgumentNullException(nameof(worldContainerRoot));

            // 1. 清理旧场景对象与事件订阅
            ClearCurrentSession(worldContainerRoot);

            // 2. 准备规则配置与随机种子，构建纯 C# CountySimulationWorld
            var resolvedResidentRules = residentRules != null ? residentRules.Clone() : new ResidentRulesConfig();
            if (sceneConfig.timeSettings != null)
            {
                if (sceneConfig.timeSettings.daysPerMonth > 0) resolvedResidentRules.DaysPerMonth = sceneConfig.timeSettings.daysPerMonth;
                if (sceneConfig.timeSettings.monthsPerYear > 0) resolvedResidentRules.MonthsPerYear = sceneConfig.timeSettings.monthsPerYear;
                if (sceneConfig.timeSettings.secondsPerGameDayAt1x > 0f) resolvedResidentRules.SecondsPerGameDayAt1x = sceneConfig.timeSettings.secondsPerGameDayAt1x;
            }

            var resolvedAgriRules = agricultureRules != null ? agricultureRules.Clone() : new AgricultureRulesConfig();
            if (sceneConfig.agriculture != null)
            {
                resolvedAgriRules.DefaultFarmRentRate = sceneConfig.agriculture.farmRentRate;
            }

            var resolvedFinanceRules = financeRules != null ? financeRules.Clone() : new FinanceRulesConfig();
            if (sceneConfig.finance != null)
            {
                resolvedFinanceRules.InitialCountyCoin = sceneConfig.finance.initialCountyCoin;
                resolvedFinanceRules.AllowCountyDebt = sceneConfig.finance.allowCountyDebt;
            }

            var flags = new SystemFeatureFlags
            {
                ResidentEnabled = sceneConfig.enabledSystems == null || sceneConfig.enabledSystems.resident,
                AgricultureEnabled = sceneConfig.enabledSystems == null || sceneConfig.enabledSystems.agriculture,
                FinanceEnabled = sceneConfig.enabledSystems == null || sceneConfig.enabledSystems.finance
            };

            float cellSize = sceneConfig.terrain != null ? sceneConfig.terrain.ResolveCellSize() : 4.0f;
            int minGridX = sceneConfig.terrain != null ? sceneConfig.terrain.minGridX : -12;
            int maxGridX = sceneConfig.terrain != null ? sceneConfig.terrain.maxGridX : 12;
            int minGridZ = sceneConfig.terrain != null ? sceneConfig.terrain.minGridZ : -12;
            int maxGridZ = sceneConfig.terrain != null ? sceneConfig.terrain.maxGridZ : 12;

            ulong seed = sceneConfig.randomSeed > 0 ? (ulong)sceneConfig.randomSeed : 13680101UL;
            var world = new CountySimulationWorld(
                seed: seed,
                residentRules: resolvedResidentRules,
                agricultureRules: resolvedAgriRules,
                financeRules: resolvedFinanceRules,
                featureFlags: flags,
                startYear: sceneConfig.timeSettings != null ? sceneConfig.timeSettings.startYear : 1,
                startMonth: sceneConfig.timeSettings != null ? sceneConfig.timeSettings.startMonth : 1,
                startDay: sceneConfig.timeSettings != null ? sceneConfig.timeSettings.startDay : 1,
                defaultTimeScale: sceneConfig.timeSettings != null ? sceneConfig.timeSettings.defaultTimeScale : 0f,
                gridCellSizeMeters: cellSize,
                minGridX: minGridX,
                maxGridX: maxGridX,
                minGridZ: minGridZ,
                maxGridZ: maxGridZ);

            // 3. 创建场景层级节点与白盒 Fallback 工厂
            var envRoot = CreateChildGroup(worldContainerRoot, "Environment");
            var housesRoot = CreateChildGroup(worldContainerRoot, "Houses");
            var farmlandsRoot = CreateChildGroup(worldContainerRoot, "Farmlands");
            var unitsRoot = CreateChildGroup(worldContainerRoot, "Units");

            var factory = new FallbackWhiteboxFactory(assetRegistry);
            var viewSync = new SandboxSceneViewSync(world, factory, housesRoot.transform, farmlandsRoot.transform, unitsRoot.transform);

            // 4. 加载地形与静态环境（并向 UnitGridMap 登记建筑地标占位防重叠）
            SpawnTerrainAndStaticProps(sceneConfig, world, assetRegistry, factory, envRoot.transform, cellSize);

            // 5. 初始化 Core 房屋 + 实例化房屋 3D 对象
            if (sceneConfig.houses != null)
            {
                for (int i = 0; i < sceneConfig.houses.Length; i++)
                {
                    var hDto = sceneConfig.houses[i];
                    if (hDto == null) continue;

                    int? explicitId = hDto.houseId > 0 ? hDto.houseId : (int?)null;
                    var house = world.Population.RegisterHouse(hDto.residentCapacity, hDto.foodStorageCapacity, explicitId);

                    int wCells = hDto.widthCells > 0 ? hDto.widthCells : 1;
                    int hCells = hDto.heightCells > 0 ? hDto.heightCells : 1;
                    var fp = (hDto.widthCells > 0 && hDto.heightCells > 0)
                        ? new GridFootprint(hDto.gridX, hDto.gridZ, wCells, hCells)
                        : GridFootprint.FromWorldCenter(hDto.position.x, hDto.position.z, wCells, hCells, cellSize);
                    world.Grid.TryOccupy(GridOccupantType.House, house.HouseId, $"茅屋#{house.HouseId}", fp);

                    string key = !string.IsNullOrEmpty(hDto.prefabKey) ? hDto.prefabKey : SandboxSceneViewSync.DefaultHouseAssetKey;
                    var houseGo = factory.InstantiateAsset(
                        key,
                        $"House_{house.HouseId}",
                        hDto.position.ToVector3(),
                        hDto.rotationY,
                        Vector3.one,
                        housesRoot.transform,
                        SceneEntityKind.House,
                        house.HouseId);
                    viewSync.RegisterInitialHouseObject(house.HouseId, houseGo);
                }
            }

            // 6. 初始化 Core 户与居民 + 实例化居民 3D 对象
            if (sceneConfig.households != null)
            {
                for (int i = 0; i < sceneConfig.households.Length; i++)
                {
                    var hhDto = sceneConfig.households[i];
                    if (hhDto == null || hhDto.members == null || hhDto.members.Length == 0) continue;

                    var memberSpecs = new List<ResidentMemberSpec>(hhDto.members.Length);
                    var memberPrefabOverride = new Dictionary<int, string>();
                    for (int m = 0; m < hhDto.members.Length; m++)
                    {
                        var mDto = hhDto.members[m];
                        if (mDto == null) continue;
                        ProfessionType? parsedProf = ParseProfession(mDto.profession);
                        int? explicitResId = mDto.residentId > 0 ? mDto.residentId : (int?)null;
                        memberSpecs.Add(new ResidentMemberSpec(mDto.name, mDto.ageYears, parsedProf, explicitResId));
                        if (explicitResId.HasValue && !string.IsNullOrEmpty(mDto.prefabKey))
                        {
                            memberPrefabOverride[explicitResId.Value] = mDto.prefabKey;
                        }
                    }

                    int? houseRef = hhDto.houseId > 0 ? hhDto.houseId : (int?)null;
                    int? explicitHhId = hhDto.householdId > 0 ? hhDto.householdId : (int?)null;

                    var household = world.Population.CreateInitialHousehold(
                        hhDto.name,
                        memberSpecs,
                        optionalHouseId: houseRef,
                        explicitHouseholdId: explicitHhId,
                        initialFoodStored: hhDto.foodStored);

                    if (hhDto.initialCoin > 0f)
                    {
                        world.Finance.AddHouseholdCoin(household.HouseholdId, hhDto.initialCoin, "开局户内银钱", 1);
                    }

                    Vector3 anchor = hhDto.spawnPosition.ToVector3();
                    viewSync.RegisterHouseholdAnchor(household.HouseholdId, anchor);

                    for (int m = 0; m < household.MemberIds.Count; m++)
                    {
                        int resId = household.MemberIds[m];
                        if (!world.Population.TryGetResident(resId, out var resident)) continue;
                        string prefabKey = memberPrefabOverride.TryGetValue(resId, out var ov)
                            ? ov
                            : SandboxSceneViewSync.ResolveResidentAssetKey(resident);

                        Vector3 pos = SandboxSceneViewSync.ComputeMemberOffsetPosition(anchor, m);
                        var resGo = factory.InstantiateAsset(
                            prefabKey,
                            $"Resident_{resident.ResidentId}_{resident.Name}",
                            pos,
                            0f,
                            Vector3.one,
                            unitsRoot.transform,
                            SceneEntityKind.Resident,
                            resident.ResidentId);
                        viewSync.RegisterInitialResidentObject(resident.ResidentId, resGo);
                    }
                }
            }

            // 7. 初始化 Core 农田（支持自定义 M×N）+ 按 1×1 单元模块化生成 3D 农田
            if (sceneConfig.agriculture != null && sceneConfig.agriculture.plots != null)
            {
                world.Agriculture.SetFarmRentRate(sceneConfig.agriculture.farmRentRate);

                for (int i = 0; i < sceneConfig.agriculture.plots.Length; i++)
                {
                    var pDto = sceneConfig.agriculture.plots[i];
                    if (pDto == null) continue;

                    int wCells = pDto.widthCells > 0 ? pDto.widthCells : 1;
                    int hCells = pDto.heightCells > 0 ? pDto.heightCells : 1;
                    var fp = (pDto.widthCells > 0 && pDto.heightCells > 0)
                        ? new GridFootprint(pDto.gridX, pDto.gridZ, wCells, hCells)
                        : GridFootprint.FromWorldCenter(pDto.position.x, pDto.position.z, wCells, hCells, cellSize);

                    int? explicitPlotId = pDto.plotId > 0 ? pDto.plotId : (int?)null;
                    var plot = world.Agriculture.RegisterInitialPlot(
                        explicitPlotId,
                        pDto.maxWorkers,
                        pDto.assignedResidentIds,
                        fp);

                    string key = pDto.ResolvePrefabKey();
                    fp.GetWorldCenter(cellSize, out float plotCenterX, out float plotCenterZ);
                    Vector3 plotPos = new Vector3(plotCenterX, 0f, plotCenterZ);
                    var plotGo = factory.InstantiateTiledFarmland(
                        key,
                        $"Farmland_{plot.PlotId}_{plot.WidthCells}x{plot.HeightCells}",
                        plotPos,
                        pDto.rotationY,
                        plot.WidthCells,
                        plot.HeightCells,
                        cellSize,
                        farmlandsRoot.transform,
                        plot.PlotId);
                    viewSync.RegisterInitialPlotObject(plot.PlotId, plotGo);
                }
            }

            // 8. 绑定后续动态事件同步与开局 Day 0 快照
            viewSync.Subscribe();
            world.CaptureBaselineSnapshot();

            // 9. 应用镜头配置（先加载规则基线，再覆写场景镜头参数）
            if (cameraController != null)
            {
                if (cameraRules != null)
                {
                    cameraController.ApplyRules(cameraRules);
                }
                if (sceneConfig.camera != null)
                {
                    cameraController.ApplySceneCameraConfig(sceneConfig.camera, snapImmediately: true);
                }
            }

            _currentSession = new SandboxLoadedSession
            {
                SceneConfig = sceneConfig,
                World = world,
                AssetRegistry = assetRegistry,
                WhiteboxFactory = factory,
                ViewSync = viewSync,
                EnvironmentRoot = envRoot,
                HousesRoot = housesRoot,
                FarmlandsRoot = farmlandsRoot,
                UnitsRoot = unitsRoot
            };

            return _currentSession;
        }

        public void ClearCurrentSession(Transform worldContainerRoot)
        {
            if (_currentSession != null && _currentSession.ViewSync != null)
            {
                _currentSession.ViewSync.Unsubscribe();
            }

            _currentSession = null;

            if (worldContainerRoot == null) return;
            for (int i = worldContainerRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = worldContainerRoot.GetChild(i).gameObject;
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }

        private static void SpawnTerrainAndStaticProps(
            SceneConfigData sceneConfig,
            CountySimulationWorld world,
            AssetManifestRegistry registry,
            FallbackWhiteboxFactory factory,
            Transform envRoot,
            float cellSize)
        {
            var terrain = sceneConfig.terrain;
            if (terrain == null) return;

            string groundKey = !string.IsNullOrEmpty(terrain.groundPrefabKey)
                ? terrain.groundPrefabKey
                : "env_ground_jiangnan_flat";

            factory.InstantiateAsset(
                groundKey,
                "Ground_Jiangnan",
                Vector3.zero,
                0f,
                Vector3.one,
                envRoot,
                SceneEntityKind.StaticProp,
                0,
                terrain.sizeX > 1f ? terrain.sizeX : 100f,
                terrain.sizeZ > 1f ? terrain.sizeZ : 100f,
                cellSize);

            if (terrain.staticProps == null) return;

            for (int i = 0; i < terrain.staticProps.Length; i++)
            {
                var prop = terrain.staticProps[i];
                if (prop == null || string.IsNullOrEmpty(prop.prefabKey)) continue;

                int propEntityId = i + 1;
                factory.InstantiateAsset(
                    prop.prefabKey,
                    string.IsNullOrEmpty(prop.objectId) ? prop.prefabKey : prop.objectId,
                    prop.position.ToVector3(),
                    prop.rotationY,
                    prop.scale.ToVector3(),
                    envRoot,
                    SceneEntityKind.StaticProp,
                    propEntityId);

                // 将静态地标/水渠登记入 UnitGridMap 占位，避免框选农田与寨署/水渠重叠
                if (prop.occupiesGrid)
                {
                    int wCells = prop.widthCells;
                    int hCells = prop.heightCells;
                    if ((wCells <= 0 || hCells <= 0) && registry.TryGetEntry(prop.prefabKey, out var entry))
                    {
                        wCells = entry.gridFootprint.widthCells > 0
                            ? entry.gridFootprint.widthCells
                            : Mathf.Max(1, Mathf.CeilToInt(entry.footprintMeters.x / cellSize));
                        hCells = entry.gridFootprint.heightCells > 0
                            ? entry.gridFootprint.heightCells
                            : Mathf.Max(1, Mathf.CeilToInt(entry.footprintMeters.z / cellSize));
                    }

                    if (wCells > 0 && hCells > 0)
                    {
                        var fp = (prop.widthCells > 0 && prop.heightCells > 0)
                            ? new GridFootprint(prop.gridX, prop.gridZ, wCells, hCells)
                            : GridFootprint.FromWorldCenter(prop.position.x, prop.position.z, wCells, hCells, cellSize);
                        world.Grid.TryOccupy(GridOccupantType.StaticLandmark, propEntityId, prop.objectId ?? prop.prefabKey, fp);
                    }
                }
            }
        }

        private static ProfessionType? ParseProfession(string professionName)
        {
            if (string.IsNullOrEmpty(professionName)) return null;
            if (Enum.TryParse(professionName, ignoreCase: true, out ProfessionType parsed))
            {
                return parsed;
            }
            return null;
        }

        private static GameObject CreateChildGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
