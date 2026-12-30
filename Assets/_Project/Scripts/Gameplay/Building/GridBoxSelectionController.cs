using System;
using MingCounty.Core.Agriculture;
using MingCounty.Core.Grid;
using MingCounty.Core.Simulation;
using MingCounty.Gameplay.CameraControl;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MingCounty.Gameplay.Building
{
    /// <summary>
    /// 3D 沙盘网格框选建造控制器（D-09b 通用单位建造前置组件）：
    /// 左键按下锚定起点格 + 拖拽拉出 M×N 矩形，实时渲染方向 C 石绿/陈朱砂红预览框并展示建造校验信息；
    /// 松开左键若合法则扣费落田；Esc 或右键短按（<6px，不与镜头右键拖拽平移冲突）取消框选/退出建造态。
    /// </summary>
    public sealed class GridBoxSelectionController : MonoBehaviour
    {
        private static readonly Color ValidColor = new Color(0.400f, 0.490f, 0.322f, 0.56f);    // #667D52 丹青汁绿/石绿
        private static readonly Color InvalidColor = new Color(0.659f, 0.259f, 0.196f, 0.64f);  // #A84232 陈朱砂红

        private CountySimulationWorld _world;
        private UnityEngine.Camera _camera;
        private bool _isBuildModeActive;
        private bool _isDragging;
        private GridCoord _dragStartCell;
        private GridCoord _currentHoverCell;
        private bool _hasValidHover;
        private FarmlandBuildValidation _currentValidation;

        private bool _rightButtonTracking;
        private Vector3 _rightButtonDownPos;

        private GameObject _previewRoot;
        private MeshRenderer _previewRenderer;
        private Material _previewMaterial;

        public Func<bool> PointerOverUiOverride { get; set; }

        public bool IsBuildModeActive => _isBuildModeActive;
        public bool IsDragging => _isDragging;
        public FarmlandBuildValidation CurrentValidation => _currentValidation;

        public event Action<bool> OnBuildModeChanged;
        public event Action<FarmlandBuildValidation, bool> OnPreviewUpdated;
        public event Action<FarmlandPlotState> OnFarmlandBuiltBySelection;
        public event Action<string> OnSelectionFeedback;

        public void Bind(CountySimulationWorld world, UnityEngine.Camera targetCamera)
        {
            _world = world;
            _camera = targetCamera != null ? targetCamera : UnityEngine.Camera.main;
            ExitBuildMode();
        }

        public void EnterFarmlandBuildMode()
        {
            if (_world == null) return;
            _isBuildModeActive = true;
            _isDragging = false;
            _hasValidHover = false;
            EnsurePreviewVisual();
            OnBuildModeChanged?.Invoke(true);
            OnSelectionFeedback?.Invoke("已进入农田框选建造模式：左键拖拽划定 M×N 农田，右键短按或 Esc 退出");
        }

        public void ExitBuildMode()
        {
            _isBuildModeActive = false;
            _isDragging = false;
            _hasValidHover = false;
            SetPreviewVisible(false);
            OnBuildModeChanged?.Invoke(false);
            OnPreviewUpdated?.Invoke(default, false);
        }

        public void ToggleFarmlandBuildMode()
        {
            if (_isBuildModeActive) ExitBuildMode();
            else EnterFarmlandBuildMode();
        }

        private void Update()
        {
            if (!_isBuildModeActive || _world == null || _camera == null)
            {
                return;
            }

            if (!_world.Flags.AgricultureEnabled)
            {
                ExitBuildMode();
                return;
            }

            // Esc 优先取消当前拖拽，再次按 Esc 退出建造态
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_isDragging)
                {
                    _isDragging = false;
                    OnSelectionFeedback?.Invoke("已取消本次框选");
                }
                else
                {
                    ExitBuildMode();
                }
                return;
            }

            // 右键短按 (<6px) 取消/退出建造态，与镜头右键拖拽平移 (>=6px) 零冲突
            if (Input.GetMouseButtonDown(1) && !IsPointerOverUi())
            {
                _rightButtonTracking = true;
                _rightButtonDownPos = Input.mousePosition;
            }
            else if (_rightButtonTracking && Input.GetMouseButtonUp(1))
            {
                _rightButtonTracking = false;
                float movePx = (Input.mousePosition - _rightButtonDownPos).magnitude;
                if (movePx < IsometricCameraController.RightDragStartThresholdPixels)
                {
                    if (_isDragging)
                    {
                        _isDragging = false;
                        OnSelectionFeedback?.Invoke("已取消本次框选");
                    }
                    else
                    {
                        ExitBuildMode();
                    }
                    return;
                }
            }

            bool overUi = IsPointerOverUi();
            if (!TryRaycastGroundCell(Input.mousePosition, out GridCoord hitCell))
            {
                _hasValidHover = false;
                if (!_isDragging)
                {
                    SetPreviewVisible(false);
                    OnPreviewUpdated?.Invoke(default, false);
                }
                return;
            }

            _currentHoverCell = hitCell;
            _hasValidHover = true;

            // 左键按下确定起点格（UI 悬停时严格屏蔽）
            if (!overUi && Input.GetMouseButtonDown(0))
            {
                _isDragging = true;
                _dragStartCell = hitCell;
            }

            GridFootprint activeFootprint = _isDragging
                ? GridFootprint.FromDragCorners(_dragStartCell.X, _dragStartCell.Z, _currentHoverCell.X, _currentHoverCell.Z)
                : new GridFootprint(_currentHoverCell.X, _currentHoverCell.Z, 1, 1);

            _currentValidation = _world.Agriculture.ValidateBuildFarmland(activeFootprint, checkFinance: _world.Flags.FinanceEnabled);
            UpdatePreviewVisual(activeFootprint, _currentValidation.IsValid);
            OnPreviewUpdated?.Invoke(_currentValidation, true);

            // 左键松开落田
            if (_isDragging && Input.GetMouseButtonUp(0))
            {
                _isDragging = false;
                if (_currentValidation.IsValid)
                {
                    var built = _world.Agriculture.TryBuildFarmland(
                        activeFootprint.WidthCells,
                        activeFootprint.HeightCells,
                        explicitFootprint: activeFootprint,
                        currentDay: _world.Clock.CurrentDayNumber,
                        chargeFinance: _world.Flags.FinanceEnabled);

                    if (built != null)
                    {
                        _world.LogManualEvent("农业",
                            $"框选开垦农田#{built.PlotId}（{built.WidthCells}x{built.HeightCells}格，耗银 {built.BuildCostPaid:F0}，容农工 {built.MaxWorkers}）");
                        OnFarmlandBuiltBySelection?.Invoke(built);
                        OnSelectionFeedback?.Invoke($"已开垦农田#{built.PlotId}（{built.WidthCells}x{built.HeightCells}格）");
                    }
                }
                else
                {
                    OnSelectionFeedback?.Invoke($"落田被拒：{_currentValidation.Message}");
                }
            }
        }

        private bool TryRaycastGroundCell(Vector3 screenPosition, out GridCoord cell)
        {
            Ray ray = _camera.ScreenPointToRay(screenPosition);
            var groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter) && enter > 0f)
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                cell = _world.Grid.WorldToGridCoord(hitPoint.x, hitPoint.z);
                return true;
            }

            cell = default;
            return false;
        }

        private void EnsurePreviewVisual()
        {
            if (_previewRoot != null) return;

            _previewRoot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _previewRoot.name = "GridBoxSelectionPreview";
            _previewRoot.transform.SetParent(transform, false);

            var col = _previewRoot.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            _previewMaterial = new Material(shader);
            // 开启 URP Unlit 透明混合
            if (_previewMaterial.HasProperty("_Surface"))
            {
                _previewMaterial.SetFloat("_Surface", 1f);
                _previewMaterial.SetFloat("_Blend", 0f);
                _previewMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _previewMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _previewMaterial.SetFloat("_ZWrite", 0f);
                _previewMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                _previewMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            _previewRenderer = _previewRoot.GetComponent<MeshRenderer>();
            if (_previewRenderer != null)
            {
                _previewRenderer.sharedMaterial = _previewMaterial;
                _previewRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _previewRenderer.receiveShadows = false;
            }

            _previewRoot.SetActive(false);
        }

        private void UpdatePreviewVisual(GridFootprint footprint, bool isValid)
        {
            EnsurePreviewVisual();
            if (_previewRoot == null || _world == null) return;

            float cellSize = _world.Grid.CellSizeMeters;
            footprint.GetWorldCenter(cellSize, out float wx, out float wz);

            _previewRoot.SetActive(_hasValidHover || _isDragging);
            _previewRoot.transform.position = new Vector3(wx, 0.16f, wz);
            _previewRoot.transform.localScale = new Vector3(
                footprint.WidthCells * cellSize - 0.1f,
                0.28f,
                footprint.HeightCells * cellSize - 0.1f);

            if (_previewMaterial != null)
            {
                Color c = isValid ? ValidColor : InvalidColor;
                if (_previewMaterial.HasProperty("_BaseColor")) _previewMaterial.SetColor("_BaseColor", c);
                else if (_previewMaterial.HasProperty("_Color")) _previewMaterial.SetColor("_Color", c);
            }
        }

        private void SetPreviewVisible(bool visible)
        {
            if (_previewRoot != null && _previewRoot.activeSelf != visible)
            {
                _previewRoot.SetActive(visible);
            }
        }

        private bool IsPointerOverUi()
        {
            if (PointerOverUiOverride != null) return PointerOverUiOverride();
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private void OnDestroy()
        {
            if (_previewMaterial != null)
            {
                if (Application.isPlaying) Destroy(_previewMaterial);
                else DestroyImmediate(_previewMaterial);
            }
        }
    }
}
