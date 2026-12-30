using MingCounty.Data.Assets;
using MingCounty.Gameplay.Building;
using MingCounty.Gameplay.CameraControl;
using MingCounty.Gameplay.SceneLoader;
using MingCounty.UI.SystemTest;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MingCounty.Bootstrap
{
    /// <summary>
    /// Sandbox_SystemTest 场景启动装配器（驻留 MingCounty.Bootstrap）：
    /// 统一装配 SandboxSceneLoader、IsometricCameraController、GridBoxSelectionController 与 SystemTestWorkbenchController，
    /// 保持 Gameplay 与 UI 零直接依赖。
    /// </summary>
    public sealed class SandboxSystemTestBootstrapper : MonoBehaviour
    {
        [Header("Scene Wiring")]
        [SerializeField] private Transform worldRoot;
        [SerializeField] private IsometricCameraController cameraController;
        [SerializeField] private GridBoxSelectionController gridBoxSelection;
        [SerializeField] private UnitGridOverlayView unitGridOverlay;
        [SerializeField] private SystemTestWorkbenchController workbenchUi;
        [SerializeField] private Canvas workbenchCanvas;
        [SerializeField] private AssetCatalogSO optionalAssetCatalog;

        [Header("Default Config Paths")]
        [SerializeField] private string defaultSceneJsonPath = SandboxSceneLoader.DefaultSceneAssetPath;
        [SerializeField] private string manifestJsonPath = AssetManifestRegistry.DefaultManifestAssetPath;

        private readonly SandboxSceneLoader _sceneLoader = new SandboxSceneLoader();
        private string _currentSceneJsonPath;
        private int _currentPresetIndex;
        private bool _isInitialized;

        private static readonly ScenePresetOption[] BuiltinPresets =
        {
            new ScenePresetOption("preset_a", "荒废寨子", "Assets/_Project/Configs/Json/scene_system_test_default.json"),
            new ScenePresetOption("preset_b", "繁衍测试", "Assets/_Project/Configs/Json/scene_preset_b_birth_test.json"),
            new ScenePresetOption("preset_c", "空世界", "Assets/_Project/Configs/Json/scene_preset_c_empty_world.json"),
            new ScenePresetOption("preset_d", "农金联调", "Assets/_Project/Configs/Json/scene_preset_d_agri_finance.json")
        };

        public SandboxLoadedSession CurrentSession => _sceneLoader.CurrentSession;
        public IsometricCameraController CameraController => cameraController;
        public GridBoxSelectionController GridBoxSelection => gridBoxSelection;
        public UnitGridOverlayView UnitGridOverlay => unitGridOverlay;
        public SystemTestWorkbenchController WorkbenchUi => workbenchUi;

        private void Start()
        {
            InitializeAndLoadDefault();
        }

        public void InitializeAndLoadDefault()
        {
            if (!_isInitialized)
            {
                EnsureComponents();
                WireEvents();
                _isInitialized = true;
            }

            string targetPath = string.IsNullOrEmpty(defaultSceneJsonPath)
                ? SandboxSceneLoader.DefaultSceneAssetPath
                : defaultSceneJsonPath;

            LoadPresetByPath(targetPath);
        }

        public void LoadPresetByPath(string sceneJsonAssetPath)
        {
            if (!_isInitialized)
            {
                EnsureComponents();
                WireEvents();
                _isInitialized = true;
            }

            _currentSceneJsonPath = string.IsNullOrEmpty(sceneJsonAssetPath)
                ? SandboxSceneLoader.DefaultSceneAssetPath
                : sceneJsonAssetPath;

            _currentPresetIndex = ResolvePresetIndex(_currentSceneJsonPath);

            var session = _sceneLoader.LoadFromAssetPaths(
                _currentSceneJsonPath,
                worldRoot,
                cameraController,
                manifestJsonPath,
                optionalAssetCatalog);

            var cam = cameraController != null ? cameraController.GetComponent<UnityEngine.Camera>() : UnityEngine.Camera.main;
            gridBoxSelection.Bind(session.World, cam);
            unitGridOverlay.ConfigureForGrid(session.World.Grid);
            unitGridOverlay.SetBuildModeActive(false);

            workbenchUi.BindWorld(session.World, _currentPresetIndex);
            workbenchUi.SetFarmlandBoxBuildState(false);
            workbenchUi.ShowFeedback($"已加载：{session.SceneConfig.displayName}（Seed: {session.World.Seed}）");
        }

        public void ResetCurrentWorld()
        {
            LoadPresetByPath(_currentSceneJsonPath);
            workbenchUi?.ShowFeedback("已按固定随机种子重置当前世界");
        }

        private void Update()
        {
            var session = _sceneLoader.CurrentSession;
            if (session == null || session.World == null) return;

            int steppedDays = session.World.TickRealTime(UnityEngine.Time.deltaTime);
            if (steppedDays > 0 && workbenchUi != null)
            {
                workbenchUi.RefreshAll();
            }

            HandleViewportEntityPicking(session);
        }

        private void HandleViewportEntityPicking(SandboxLoadedSession session)
        {
            if (gridBoxSelection != null && gridBoxSelection.IsBuildModeActive)
            {
                return;
            }

            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            UnityEngine.Camera cam = cameraController != null
                ? cameraController.GetComponent<UnityEngine.Camera>()
                : UnityEngine.Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                return;
            }

            var tag = hit.collider.GetComponentInParent<SceneEntityTag>();
            if (tag == null || workbenchUi == null) return;

            switch (tag.Kind)
            {
                case SceneEntityKind.Resident:
                    workbenchUi.SelectResident(tag.EntityId);
                    workbenchUi.ShowFeedback($"已在 3D 视口选中居民 #{tag.EntityId}");
                    break;
                case SceneEntityKind.Farmland:
                    workbenchUi.SelectPlot(tag.EntityId);
                    workbenchUi.ShowFeedback($"已在 3D 视口选中农田 #{tag.EntityId}");
                    break;
                case SceneEntityKind.House:
                    if (session.World.Population.TryGetHouse(tag.EntityId, out var house) &&
                        house.OccupiedByHouseholdId.HasValue)
                    {
                        workbenchUi.SelectHousehold(house.OccupiedByHouseholdId.Value);
                        workbenchUi.ShowFeedback($"已在 3D 视口选中茅屋#{tag.EntityId}入住户");
                    }
                    else
                    {
                        workbenchUi.ShowFeedback($"茅屋#{tag.EntityId} 当前空闲");
                    }
                    break;
            }
        }

        private void EnsureComponents()
        {
            if (worldRoot == null)
            {
                var rootGo = GameObject.Find("--- WorldRoot ---");
                if (rootGo == null) rootGo = new GameObject("--- WorldRoot ---");
                worldRoot = rootGo.transform;
            }

            if (cameraController == null)
            {
                cameraController = FindObjectOfType<IsometricCameraController>();
                if (cameraController == null && UnityEngine.Camera.main != null)
                {
                    cameraController = UnityEngine.Camera.main.gameObject.AddComponent<IsometricCameraController>();
                }
            }

            if (gridBoxSelection == null)
            {
                gridBoxSelection = GetComponent<GridBoxSelectionController>();
                if (gridBoxSelection == null)
                {
                    gridBoxSelection = gameObject.AddComponent<GridBoxSelectionController>();
                }
            }

            if (unitGridOverlay == null)
            {
                unitGridOverlay = GetComponent<UnitGridOverlayView>();
                if (unitGridOverlay == null)
                {
                    unitGridOverlay = gameObject.AddComponent<UnitGridOverlayView>();
                }
            }

            if (workbenchCanvas == null)
            {
                var existingCanvas = FindObjectOfType<Canvas>();
                if (existingCanvas != null)
                {
                    workbenchCanvas = existingCanvas;
                }
                else
                {
                    var canvasGo = new GameObject("WorkbenchCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    workbenchCanvas = canvasGo.GetComponent<Canvas>();
                    workbenchCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    var scaler = canvasGo.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 0.5f;
                }
            }

            if (FindObjectOfType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            if (workbenchUi == null)
            {
                workbenchUi = GetComponent<SystemTestWorkbenchController>();
                if (workbenchUi == null)
                {
                    workbenchUi = gameObject.AddComponent<SystemTestWorkbenchController>();
                }
            }

            workbenchUi.Initialize(workbenchCanvas, BuiltinPresets);
        }

        private void WireEvents()
        {
            workbenchUi.OnLoadPresetRequested += LoadPresetByPath;
            workbenchUi.OnResetWorldRequested += ResetCurrentWorld;
            workbenchUi.OnCameraResetRequested += () =>
            {
                cameraController?.ResetCamera();
                workbenchUi.ShowFeedback("镜头已复位至默认 45° 俯视角");
            };
            workbenchUi.OnToggleFarmlandBoxBuildRequested += () =>
            {
                gridBoxSelection?.ToggleFarmlandBuildMode();
            };
            workbenchUi.OnDebugGridToggled += enabled =>
            {
                unitGridOverlay?.SetDebugGridEnabled(enabled);
            };

            gridBoxSelection.OnBuildModeChanged += active =>
            {
                unitGridOverlay?.SetBuildModeActive(active);
                workbenchUi.SetFarmlandBoxBuildState(active);
            };
            gridBoxSelection.OnPreviewUpdated += (validation, visible) =>
            {
                workbenchUi.UpdateBuildPreviewBanner(validation, visible);
            };
            gridBoxSelection.OnFarmlandBuiltBySelection += plot =>
            {
                if (plot != null)
                {
                    workbenchUi.SelectPlot(plot.PlotId);
                }
                workbenchUi.RefreshAll();
            };
            gridBoxSelection.OnSelectionFeedback += msg =>
            {
                workbenchUi.ShowFeedback(msg);
            };
        }

        private static int ResolvePresetIndex(string path)
        {
            for (int i = 0; i < BuiltinPresets.Length; i++)
            {
                if (string.Equals(BuiltinPresets[i].AssetPath, path, System.StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
