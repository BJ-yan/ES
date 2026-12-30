using System;
using System.Collections.Generic;
using MingCounty.Core.Agriculture;
using MingCounty.Core.Grid;
using MingCounty.Core.Population;
using MingCounty.Core.Simulation;
using UnityEngine;

namespace MingCounty.Gameplay.SceneLoader
{
    /// <summary>
    /// 运行时实体 ↔ 3D 场景对象双向同步器：
    /// 订阅 Core 世界事件，自动完成房屋、M×N 农田、居民的动态生成、改职/成年换模、预警标记刷新与销毁回收。
    /// </summary>
    public sealed class SandboxSceneViewSync
    {
        public const string DefaultHouseAssetKey = "bld_house_thatch_lv1";
        public const string DefaultFarmlandAssetKey = "bld_rice_paddy_lv1";

        private readonly CountySimulationWorld _world;
        private readonly FallbackWhiteboxFactory _factory;
        private readonly Transform _housesRoot;
        private readonly Transform _farmlandsRoot;
        private readonly Transform _unitsRoot;

        private readonly Dictionary<int, GameObject> _houseObjects = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _plotObjects = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _residentObjects = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, Vector3> _householdSpawnAnchors = new Dictionary<int, Vector3>();

        private bool _isSubscribed;

        public IReadOnlyDictionary<int, GameObject> HouseObjects => _houseObjects;
        public IReadOnlyDictionary<int, GameObject> PlotObjects => _plotObjects;
        public IReadOnlyDictionary<int, GameObject> ResidentObjects => _residentObjects;

        public SandboxSceneViewSync(
            CountySimulationWorld world,
            FallbackWhiteboxFactory factory,
            Transform housesRoot,
            Transform farmlandsRoot,
            Transform unitsRoot)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _housesRoot = housesRoot;
            _farmlandsRoot = farmlandsRoot;
            _unitsRoot = unitsRoot;
        }

        public void RegisterInitialHouseObject(int houseId, GameObject go)
        {
            if (go != null) _houseObjects[houseId] = go;
        }

        public void RegisterInitialPlotObject(int plotId, GameObject go)
        {
            if (go != null) _plotObjects[plotId] = go;
        }

        public void RegisterInitialResidentObject(int residentId, GameObject go)
        {
            if (go != null) _residentObjects[residentId] = go;
        }

        public void RegisterHouseholdAnchor(int householdId, Vector3 anchor)
        {
            _householdSpawnAnchors[householdId] = anchor;
        }

        public void Subscribe()
        {
            if (_isSubscribed) return;
            _isSubscribed = true;

            _world.Population.OnHouseRegistered += HandleHouseRegistered;
            _world.Population.OnHouseRemoved += HandleHouseRemoved;
            _world.Population.OnHouseholdCreated += HandleHouseholdCreated;
            _world.Population.OnHouseholdHouseChanged += HandleHouseholdHouseChanged;
            _world.Population.OnHouseholdStarvationChanged += HandleHouseholdStarvationChanged;
            _world.Population.OnResidentBorn += HandleResidentBorn;
            _world.Population.OnResidentAgedUpToAdult += HandleResidentAgedUp;
            _world.Population.OnResidentAgedUpToElder += HandleResidentAgedUp;
            _world.Population.OnProfessionChanged += HandleProfessionChanged;
            _world.Population.OnResidentLost += HandleResidentLost;

            _world.Agriculture.OnFarmlandBuilt += HandleFarmlandBuilt;
            _world.Agriculture.OnFarmlandRemoved += HandleFarmlandRemoved;
            _world.OnDayCompleted += HandleDayCompleted;

            RefreshAllStatusMarkers();
            RefreshAllFarmlandGrowthStages();
        }

        public void Unsubscribe()
        {
            if (!_isSubscribed) return;
            _isSubscribed = false;

            _world.Population.OnHouseRegistered -= HandleHouseRegistered;
            _world.Population.OnHouseRemoved -= HandleHouseRemoved;
            _world.Population.OnHouseholdCreated -= HandleHouseholdCreated;
            _world.Population.OnHouseholdHouseChanged -= HandleHouseholdHouseChanged;
            _world.Population.OnHouseholdStarvationChanged -= HandleHouseholdStarvationChanged;
            _world.Population.OnResidentBorn -= HandleResidentBorn;
            _world.Population.OnResidentAgedUpToAdult -= HandleResidentAgedUp;
            _world.Population.OnResidentAgedUpToElder -= HandleResidentAgedUp;
            _world.Population.OnProfessionChanged -= HandleProfessionChanged;
            _world.Population.OnResidentLost -= HandleResidentLost;

            _world.Agriculture.OnFarmlandBuilt -= HandleFarmlandBuilt;
            _world.Agriculture.OnFarmlandRemoved -= HandleFarmlandRemoved;
            _world.OnDayCompleted -= HandleDayCompleted;
        }

        public static string ResolveResidentAssetKey(ResidentState resident)
        {
            if (resident == null) return "unit_resident_unassigned";
            if (resident.AgeStage == AgeStage.Minor) return "unit_resident_minor";
            if (resident.AgeStage == AgeStage.Elder) return "unit_resident_elder";

            switch (resident.Profession)
            {
                case ProfessionType.Farmer: return "unit_resident_farmer";
                case ProfessionType.Artisan: return "unit_resident_artisan";
                case ProfessionType.Bailiff: return "unit_resident_bailiff";
                default: return "unit_resident_unassigned";
            }
        }

        public void RefreshAllStatusMarkers()
        {
            foreach (var housePair in _houseObjects)
            {
                bool showWarning = false;
                if (_world.Population.TryGetHouse(housePair.Key, out var house) &&
                    house.OccupiedByHouseholdId.HasValue &&
                    _world.Population.TryGetHousehold(house.OccupiedByHouseholdId.Value, out var hh) &&
                    hh.IsActive)
                {
                    showWarning = hh.StarvationDays > 0;
                }
                FallbackWhiteboxFactory.SetStatusMarkerVisible(housePair.Value, showWarning);
            }

            foreach (var resPair in _residentObjects)
            {
                bool showWarning = false;
                if (_world.Population.TryGetResident(resPair.Key, out var res) &&
                    res.IsAlive &&
                    _world.Population.TryGetHousehold(res.HouseholdId, out var hh) &&
                    hh.IsActive)
                {
                    showWarning = !hh.HasHouse || hh.StarvationDays > 0;
                }
                FallbackWhiteboxFactory.SetStatusMarkerVisible(resPair.Value, showWarning);
            }
        }

        public void RefreshAllFarmlandGrowthStages()
        {
            foreach (var plotPair in _plotObjects)
            {
                if (_world.Agriculture.TryGetPlot(plotPair.Key, out var plot))
                {
                    int stage = _world.Agriculture.Rules.EvaluateGrowthStage(plot);
                    FallbackWhiteboxFactory.ApplyFarmlandGrowthStage(plotPair.Value, stage);
                }
            }
        }

        private void HandleDayCompleted(DailySnapshot snapshot)
        {
            RefreshAllFarmlandGrowthStages();
        }

        private void HandleHouseRegistered(HouseSlotState house)
        {
            if (_houseObjects.ContainsKey(house.HouseId))
            {
                return;
            }

            if (!_world.Grid.TryGetEntityFootprint(GridOccupantType.House, house.HouseId, out var fp))
            {
                if (!_world.Grid.TryFindFreeFootprint(1, 1, -3, 1, out fp))
                {
                    fp = new GridFootprint(-3 + house.HouseId, 1, 1, 1);
                }
                else
                {
                    _world.Grid.TryOccupy(GridOccupantType.House, house.HouseId, $"茅屋#{house.HouseId}", fp);
                }
            }

            fp.GetWorldCenter(_world.Grid.CellSizeMeters, out float wx, out float wz);
            var go = _factory.InstantiateAsset(
                DefaultHouseAssetKey,
                $"House_{house.HouseId}",
                new Vector3(wx, 0f, wz),
                0f,
                Vector3.one,
                _housesRoot,
                SceneEntityKind.House,
                house.HouseId);

            _houseObjects[house.HouseId] = go;
        }

        private void HandleHouseRemoved(int houseId)
        {
            if (_houseObjects.TryGetValue(houseId, out var go))
            {
                _houseObjects.Remove(houseId);
                SafeDestroy(go);
            }

            RefreshAllStatusMarkers();
        }

        private void HandleHouseholdCreated(HouseholdLifecycleEvent evt)
        {
            if (!_world.Population.TryGetHousehold(evt.HouseholdId, out var household))
            {
                return;
            }

            Vector3 anchor = ResolveHouseholdAnchor(household);
            _householdSpawnAnchors[household.HouseholdId] = anchor;

            for (int i = 0; i < household.MemberIds.Count; i++)
            {
                int resId = household.MemberIds[i];
                if (_residentObjects.ContainsKey(resId)) continue;
                if (_world.Population.TryGetResident(resId, out var resident) && resident.IsAlive)
                {
                    SpawnResidentObject(resident, anchor, i);
                }
            }

            RefreshAllStatusMarkers();
        }

        private void HandleHouseholdHouseChanged(int householdId, int? newHouseId)
        {
            if (_world.Population.TryGetHousehold(householdId, out var household))
            {
                Vector3 newAnchor = ResolveHouseholdAnchor(household);
                _householdSpawnAnchors[householdId] = newAnchor;
                for (int i = 0; i < household.MemberIds.Count; i++)
                {
                    int resId = household.MemberIds[i];
                    if (_residentObjects.TryGetValue(resId, out var go) && go != null)
                    {
                        go.transform.position = ComputeMemberOffsetPosition(newAnchor, i);
                    }
                }
            }

            RefreshAllStatusMarkers();
        }

        private void HandleHouseholdStarvationChanged(HouseholdStarvationEvent evt)
        {
            RefreshAllStatusMarkers();
        }

        private void HandleResidentBorn(ResidentBornEvent evt)
        {
            if (_residentObjects.ContainsKey(evt.ResidentId)) return;
            if (!_world.Population.TryGetResident(evt.ResidentId, out var resident)) return;

            Vector3 anchor = _householdSpawnAnchors.TryGetValue(evt.HouseholdId, out var cached)
                ? cached
                : (_world.Population.TryGetHousehold(evt.HouseholdId, out var hh) ? ResolveHouseholdAnchor(hh) : Vector3.zero);

            int index = _world.Population.TryGetHousehold(evt.HouseholdId, out var household)
                ? Math.Max(0, household.MemberIds.Count - 1)
                : 0;

            SpawnResidentObject(resident, anchor, index);
            RefreshAllStatusMarkers();
        }

        private void HandleResidentAgedUp(ResidentAgedUpEvent evt)
        {
            SwapResidentVisual(evt.ResidentId);
        }

        private void HandleProfessionChanged(ProfessionChangedEvent evt)
        {
            SwapResidentVisual(evt.ResidentId);
        }

        private void HandleResidentLost(ResidentLostEvent evt)
        {
            if (_residentObjects.TryGetValue(evt.ResidentId, out var go))
            {
                _residentObjects.Remove(evt.ResidentId);
                SafeDestroy(go);
            }

            RefreshAllStatusMarkers();
        }

        private void HandleFarmlandBuilt(FarmlandPlotState plot)
        {
            if (_plotObjects.ContainsKey(plot.PlotId))
            {
                return;
            }

            plot.Footprint.GetWorldCenter(_world.Grid.CellSizeMeters, out float wx, out float wz);
            var go = _factory.InstantiateTiledFarmland(
                DefaultFarmlandAssetKey,
                $"Farmland_{plot.PlotId}_{plot.WidthCells}x{plot.HeightCells}",
                new Vector3(wx, 0f, wz),
                0f,
                plot.WidthCells,
                plot.HeightCells,
                _world.Grid.CellSizeMeters,
                _farmlandsRoot,
                plot.PlotId);

            _plotObjects[plot.PlotId] = go;
        }

        private void HandleFarmlandRemoved(int plotId)
        {
            if (_plotObjects.TryGetValue(plotId, out var go))
            {
                _plotObjects.Remove(plotId);
                SafeDestroy(go);
            }
        }

        private void SpawnResidentObject(ResidentState resident, Vector3 householdAnchor, int memberIndex)
        {
            string assetKey = ResolveResidentAssetKey(resident);
            Vector3 pos = ComputeMemberOffsetPosition(householdAnchor, memberIndex);
            var go = _factory.InstantiateAsset(
                assetKey,
                $"Resident_{resident.ResidentId}_{resident.Name}",
                pos,
                0f,
                Vector3.one,
                _unitsRoot,
                SceneEntityKind.Resident,
                resident.ResidentId);

            _residentObjects[resident.ResidentId] = go;
        }

        private void SwapResidentVisual(int residentId)
        {
            if (!_world.Population.TryGetResident(residentId, out var resident) || !resident.IsAlive)
            {
                return;
            }

            string targetKey = ResolveResidentAssetKey(resident);
            Vector3 pos = Vector3.zero;
            float rotY = 0f;

            if (_residentObjects.TryGetValue(residentId, out var oldGo) && oldGo != null)
            {
                var oldTag = oldGo.GetComponent<SceneEntityTag>();
                if (oldTag != null && string.Equals(oldTag.AssetKey, targetKey, StringComparison.Ordinal))
                {
                    return;
                }

                pos = oldGo.transform.position;
                rotY = oldGo.transform.eulerAngles.y;
                SafeDestroy(oldGo);
            }

            var newGo = _factory.InstantiateAsset(
                targetKey,
                $"Resident_{resident.ResidentId}_{resident.Name}",
                pos,
                rotY,
                Vector3.one,
                _unitsRoot,
                SceneEntityKind.Resident,
                resident.ResidentId);

            _residentObjects[residentId] = newGo;
            RefreshAllStatusMarkers();
        }

        private Vector3 ResolveHouseholdAnchor(HouseholdState household)
        {
            if (household.HouseId.HasValue &&
                _houseObjects.TryGetValue(household.HouseId.Value, out var houseGo) &&
                houseGo != null)
            {
                return houseGo.transform.position + new Vector3(0f, 0f, -2.6f);
            }

            int idx = Math.Max(0, household.HouseholdId - 1);
            return new Vector3((idx % 5) * 3.5f - 7f, 0f, -6.5f - (idx / 5) * 2.5f);
        }

        public static Vector3 ComputeMemberOffsetPosition(Vector3 anchor, int memberIndex)
        {
            int col = memberIndex % 3;
            int row = memberIndex / 3;
            float offsetX = (col - 1) * 1.15f;
            float offsetZ = -row * 1.15f;
            return new Vector3(anchor.x + offsetX, 0f, anchor.z + offsetZ);
        }

        private static void SafeDestroy(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
