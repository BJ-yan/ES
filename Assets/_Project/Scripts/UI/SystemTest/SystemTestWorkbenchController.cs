using System;
using System.Collections.Generic;
using System.Text;
using MingCounty.Core.Agriculture;
using MingCounty.Core.Finance;
using MingCounty.Core.Population;
using MingCounty.Core.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace MingCounty.UI.SystemTest
{
    public readonly struct ScenePresetOption
    {
        public string PresetId { get; }
        public string ShortLabel { get; }
        public string AssetPath { get; }

        public ScenePresetOption(string presetId, string shortLabel, string assetPath)
        {
            PresetId = presetId;
            ShortLabel = shortLabel;
            AssetPath = assetPath;
        }
    }

    /// <summary>
    /// R1 极简系统测试工作台 UI 控制器（uGUI，纯面向 Core/Data，与 Gameplay 彻底解耦）：
    /// 单行 44px 顶部工具栏（左：系统页签 | 中：日期与时间控制 | 右：预设选单/重置/收起面板），
    /// 左右侧栏可一键收起，历史回看滑条归位至右侧「日统计」页签内，底部中央仅按需展示建造浮标或简短提示。
    /// </summary>
    public sealed class SystemTestWorkbenchController : MonoBehaviour
    {
        private enum RightTab
        {
            Households = 0,
            Farmlands = 1,
            EventLog = 2,
            Ledger = 3,
            History = 4
        }

        private readonly List<ISystemTestModule> _modules = new List<ISystemTestModule>();
        private readonly List<GameObject> _modulePanelRoots = new List<GameObject>();
        private readonly List<UnityEngine.UI.Button> _moduleTabButtons = new List<UnityEngine.UI.Button>();
        private readonly List<UnityEngine.UI.Button> _speedButtons = new List<UnityEngine.UI.Button>();
        private readonly List<UnityEngine.UI.Button> _presetButtons = new List<UnityEngine.UI.Button>();
        private readonly List<UnityEngine.UI.Button> _rightTabButtons = new List<UnityEngine.UI.Button>();
        private readonly float[] _speedValues = { 0f, 1f, 4f, 20f };

        private readonly SystemTestWorkbenchContext _context = new SystemTestWorkbenchContext();
        private ScenePresetOption[] _presets = Array.Empty<ScenePresetOption>();

        private Canvas _canvas;
        private RectTransform _topBarRt;
        private RectTransform _leftPanelRt;
        private RectTransform _rightPanelRt;
        private RectTransform _presetMenuRt;
        private RectTransform _buildBannerRt;
        private UnityEngine.UI.Image _buildBannerBg;
        private UnityEngine.UI.Text _buildBannerText;
        private GameObject _toastRoot;
        private UnityEngine.UI.Text _toastText;

        private UnityEngine.UI.Text _dateText;
        private UnityEngine.UI.Text _presetDropdownLabel;
        private UnityEngine.UI.Text _panelsToggleLabel;
        private UnityEngine.UI.Text _debugGridMenuLabel;
        private UnityEngine.UI.Text _kpiText;
        private RectTransform _leftModuleContent;
        private RectTransform _rightListContent;

        private int _activeModuleIndex;
        private int _activePresetIndex;
        private RightTab _activeRightTab = RightTab.Households;
        private bool _leftCollapsed;
        private bool _rightCollapsed;
        private bool _debugGridEnabled;
        private bool _presetMenuOpen;
        private int _inspectedHistoryDay = -1; // -1 表示跟随当前最新日
        private bool _isBuilt;

        public event Action<string> OnLoadPresetRequested;
        public event Action OnResetWorldRequested;
        public event Action OnCameraResetRequested;
        public event Action OnToggleFarmlandBoxBuildRequested;
        public event Action<bool> OnDebugGridToggled;

        public Canvas RootCanvas => _canvas;
        public RectTransform TopBarRect => _topBarRt;
        public RectTransform LeftPanelRect => _leftPanelRt;
        public RectTransform RightPanelRect => _rightPanelRt;
        public SystemTestWorkbenchContext Context => _context;

        public void Initialize(Canvas targetCanvas, ScenePresetOption[] presets)
        {
            _canvas = targetCanvas;
            _presets = presets ?? Array.Empty<ScenePresetOption>();

            _context.RequestFullRefresh = RefreshAll;
            _context.ShowFeedback = ShowFeedback;
            _context.RequestToggleFarmlandBoxBuild = () => OnToggleFarmlandBoxBuildRequested?.Invoke();

            if (_modules.Count == 0)
            {
                _modules.Add(new ResidentTestModule());
                _modules.Add(new AgricultureTestModule());
                _modules.Add(new FinanceTestModule());
            }

            if (!_isBuilt)
            {
                BuildHierarchy();
                _isBuilt = true;
            }
        }

        public void BindWorld(CountySimulationWorld world, int presetIndex = -1)
        {
            _context.World = world;
            _inspectedHistoryDay = -1;
            SetPresetMenuOpen(false);

            if (presetIndex >= 0 && presetIndex < _presets.Length)
            {
                _activePresetIndex = presetIndex;
            }

            _context.SelectedHouseholdId = -1;
            _context.SelectedResidentId = -1;
            _context.SelectedPlotId = -1;

            if (world != null)
            {
                var hhs = world.Population.GetSortedActiveHouseholds();
                if (hhs.Count > 0)
                {
                    _context.SelectedHouseholdId = hhs[0].HouseholdId;
                    if (hhs[0].MemberIds.Count > 0)
                    {
                        _context.SelectedResidentId = hhs[0].MemberIds[0];
                    }
                }

                var plots = world.Agriculture.GetSortedPlots();
                if (plots.Count > 0)
                {
                    _context.SelectedPlotId = plots[0].PlotId;
                }
            }

            RefreshAll();
        }

        public void SetFarmlandBoxBuildState(bool active)
        {
            _context.IsFarmlandBoxBuildActive = active;
            if (!active && _buildBannerRt != null)
            {
                _buildBannerRt.gameObject.SetActive(false);
            }
            RefreshAll();
        }

        public void UpdateBuildPreviewBanner(FarmlandBuildValidation validation, bool visible)
        {
            if (_buildBannerRt == null) return;
            bool shouldShow = _context.IsFarmlandBoxBuildActive;
            _buildBannerRt.gameObject.SetActive(shouldShow);
            if (_toastRoot != null && shouldShow)
            {
                _toastRoot.SetActive(false);
            }
            if (!shouldShow) return;

            if (!visible)
            {
                _buildBannerBg.color = new Color(0.15f, 0.20f, 0.22f, 0.94f);
                _buildBannerText.text = "框选建田：在地面左键拖拽划定 M×N 农田 · 右键短按或 Esc 退出 · 右键长拖平移镜头";
                return;
            }

            _buildBannerBg.color = validation.IsValid
                ? new Color(0.24f, 0.34f, 0.22f, 0.95f)
                : new Color(0.45f, 0.17f, 0.14f, 0.95f);

            string statusTag = validation.IsValid ? "[可落田]" : "[禁止]";
            _buildBannerText.text =
                $"{statusTag} {validation.Footprint.WidthCells}×{validation.Footprint.HeightCells} 格" +
                $"（共 {validation.Footprint.AreaCells} 格） | 费用 {validation.BuildCostCoin:F0} 银钱 | 容工 {validation.MaxWorkers} 农 | {validation.Message}";
        }

        public void SelectHousehold(int householdId)
        {
            _context.SelectedHouseholdId = householdId;
            if (_context.World != null &&
                _context.World.Population.TryGetHousehold(householdId, out var hh) &&
                hh.MemberIds.Count > 0)
            {
                _context.SelectedResidentId = hh.MemberIds[0];
            }
            RefreshAll();
        }

        public void SelectResident(int residentId)
        {
            _context.SelectedResidentId = residentId;
            if (_context.World != null && _context.World.Population.TryGetResident(residentId, out var r))
            {
                _context.SelectedHouseholdId = r.HouseholdId;
            }
            RefreshAll();
        }

        public void SelectPlot(int plotId)
        {
            _context.SelectedPlotId = plotId;
            RefreshAll();
        }

        public void SetLeftPanelCollapsed(bool collapsed)
        {
            _leftCollapsed = collapsed;
            if (_leftPanelRt != null) _leftPanelRt.gameObject.SetActive(!_leftCollapsed);
            UpdatePanelsToggleLabel();
        }

        public void SetRightPanelCollapsed(bool collapsed)
        {
            _rightCollapsed = collapsed;
            if (_rightPanelRt != null) _rightPanelRt.gameObject.SetActive(!_rightCollapsed);
            UpdatePanelsToggleLabel();
        }

        public void SetDebugGridEnabled(bool enabled)
        {
            _debugGridEnabled = enabled;
            if (_debugGridMenuLabel != null)
            {
                _debugGridMenuLabel.text = _debugGridEnabled ? "✓ 调试格网（已开启）" : "显示调试格网（4m单位格）";
            }
            OnDebugGridToggled?.Invoke(_debugGridEnabled);
            ShowFeedback(_debugGridEnabled ? "已开启逻辑层 4m 调试格网" : "已关闭调试格网（仅建造态自动显示）");
        }

        public void ShowFeedback(string message)
        {
            if (_toastText == null || _toastRoot == null) return;
            if (string.IsNullOrEmpty(message) || _context.IsFarmlandBoxBuildActive)
            {
                _toastRoot.SetActive(false);
                return;
            }

            _toastText.text = message;
            _toastRoot.SetActive(true);
        }

        public void RefreshAll()
        {
            if (!_isBuilt || _context.World == null) return;

            var world = _context.World;
            if (_dateText != null)
            {
                var d = world.Clock.CurrentDate;
                _dateText.text = $"第{d.Year}年 {d.Month}月{d.Day}日";
            }

            if (_presetDropdownLabel != null && _activePresetIndex >= 0 && _activePresetIndex < _presets.Length)
            {
                _presetDropdownLabel.text = $"{_presets[_activePresetIndex].ShortLabel} ▾";
            }

            UpdateSpeedButtonHighlights();
            UpdatePresetButtonHighlights();
            UpdateKpiHeader();

            for (int i = 0; i < _modules.Count; i++)
            {
                _modules[i].Refresh(_context);
            }

            RebuildRightListContent();
        }

        private void BuildHierarchy()
        {
            Transform canvasTf = _canvas.transform;
            WorkbenchUiBuilder.ClearChildren(canvasTf);

            // 1. 单行极简顶部栏（44px：左 3 系统页签 | 中 日期与时间步进 | 右 预设菜单/重置/收起面板）
            var topBarGo = WorkbenchUiBuilder.CreatePanel(canvasTf, "TopBar", WorkbenchTheme.PanelHeaderBg, raycastTarget: true);
            _topBarRt = topBarGo.GetComponent<RectTransform>();
            _topBarRt.anchorMin = new Vector2(0f, 1f);
            _topBarRt.anchorMax = new Vector2(1f, 1f);
            _topBarRt.pivot = new Vector2(0.5f, 1f);
            _topBarRt.anchoredPosition = Vector2.zero;
            _topBarRt.sizeDelta = new Vector2(0f, 44f);

            var topHlg = topBarGo.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            topHlg.spacing = 6f;
            topHlg.padding = new RectOffset(10, 10, 7, 7);
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childControlWidth = false;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = true;

            // 左区：3 个清晰系统页签
            for (int i = 0; i < _modules.Count; i++)
            {
                int idx = i;
                var mod = _modules[i];
                var tabBtn = WorkbenchUiBuilder.CreateButton(
                    topBarGo.transform,
                    $"Tab_{mod.ModuleId}",
                    mod.DisplayName,
                    WorkbenchTheme.ButtonBg,
                    () => SelectModuleTab(idx),
                    preferredHeight: 30f,
                    preferredWidth: 64f,
                    fontSize: WorkbenchTheme.FontBody);
                _moduleTabButtons.Add(tabBtn);
            }

            CreateVerticalDivider(topBarGo.transform);

            // 中区：日期 + 播放流速 + 快捷步进
            _dateText = WorkbenchUiBuilder.CreateText(topBarGo.transform, "DateText", "第1年 1月1日", WorkbenchTheme.FontLabel, WorkbenchTheme.TextHighlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            var dtLe = _dateText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            dtLe.minWidth = 116f;
            dtLe.preferredWidth = 116f;

            string[] speedLabels = { "暂停", "1x", "4x", "20x" };
            float[] speedWidths = { 46f, 36f, 36f, 42f };
            for (int i = 0; i < _speedValues.Length; i++)
            {
                float speedVal = _speedValues[i];
                var sBtn = WorkbenchUiBuilder.CreateButton(topBarGo.transform, $"Speed_{speedLabels[i]}", speedLabels[i], WorkbenchTheme.ButtonBg, () =>
                {
                    if (_context.World == null) return;
                    _context.World.Clock.SetTimeScale(speedVal);
                    RefreshAll();
                }, 28f, speedWidths[i], WorkbenchTheme.FontCaption);
                _speedButtons.Add(sBtn);
            }

            CreateVerticalDivider(topBarGo.transform);

            CreateStepButton(topBarGo.transform, "+1天", 1, 48f);
            CreateStepButton(topBarGo.transform, "+7天", 7, 48f);
            CreateStepButton(topBarGo.transform, "+30天", 30, 52f);
            CreateStepButton(topBarGo.transform, "+1年", 360, 48f);
            CreateStepButton(topBarGo.transform, "+5年", 1800, 48f);

            // 弹性间距推向右区
            var spacer = new GameObject("Spacer", typeof(RectTransform), typeof(UnityEngine.UI.LayoutElement));
            spacer.transform.SetParent(topBarGo.transform, false);
            spacer.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;

            // 右区：仅 3 个清晰按钮（预设与设置下拉 / 重置 / 收起面板）
            var presetDropBtn = WorkbenchUiBuilder.CreateButton(topBarGo.transform, "BtnPresetMenu", "场景预设 ▾", WorkbenchTheme.ButtonBg,
                () => SetPresetMenuOpen(!_presetMenuOpen), 28f, 112f, WorkbenchTheme.FontCaption);
            _presetDropdownLabel = presetDropBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            WorkbenchUiBuilder.CreateButton(topBarGo.transform, "BtnResetWorld", "重置", WorkbenchTheme.ButtonAccentBg,
                () => OnResetWorldRequested?.Invoke(), 28f, 52f, WorkbenchTheme.FontCaption);

            var panelsBtn = WorkbenchUiBuilder.CreateButton(topBarGo.transform, "BtnTogglePanels", "收起面板", WorkbenchTheme.ButtonBg, () =>
            {
                bool nextHide = !(_leftCollapsed && _rightCollapsed);
                SetLeftPanelCollapsed(nextHide);
                SetRightPanelCollapsed(nextHide);
            }, 28f, 74f, WorkbenchTheme.FontCaption);
            _panelsToggleLabel = panelsBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            // 2. 左侧系统操控面板（紧贴 44px 顶栏下方，324px 宽）
            var leftGo = WorkbenchUiBuilder.CreatePanel(canvasTf, "LeftSystemPanel", WorkbenchTheme.PanelBg, raycastTarget: true);
            _leftPanelRt = leftGo.GetComponent<RectTransform>();
            _leftPanelRt.anchorMin = new Vector2(0f, 0f);
            _leftPanelRt.anchorMax = new Vector2(0f, 1f);
            _leftPanelRt.pivot = new Vector2(0f, 0.5f);
            _leftPanelRt.offsetMin = new Vector2(8f, 8f);
            _leftPanelRt.offsetMax = new Vector2(332f, -52f);

            var leftVlg = leftGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            leftVlg.padding = new RectOffset(4, 4, 4, 4);
            leftVlg.childControlWidth = true;
            leftVlg.childControlHeight = true;
            leftVlg.childForceExpandWidth = true;
            leftVlg.childForceExpandHeight = true;

            _leftModuleContent = WorkbenchUiBuilder.CreateVerticalScrollView(leftGo.transform, "LeftScroll", out _, spacing: 8f, padding: 6);
            for (int i = 0; i < _modules.Count; i++)
            {
                var panel = _modules[i].BuildPanel(_leftModuleContent, _context);
                panel.SetActive(i == _activeModuleIndex);
                _modulePanelRoots.Add(panel);
            }

            // 3. 右侧状态总览与日志面板（紧贴 44px 顶栏下方，400px 宽）
            var rightGo = WorkbenchUiBuilder.CreatePanel(canvasTf, "RightInspectorPanel", WorkbenchTheme.PanelBg, raycastTarget: true);
            _rightPanelRt = rightGo.GetComponent<RectTransform>();
            _rightPanelRt.anchorMin = new Vector2(1f, 0f);
            _rightPanelRt.anchorMax = new Vector2(1f, 1f);
            _rightPanelRt.pivot = new Vector2(1f, 0.5f);
            _rightPanelRt.offsetMin = new Vector2(-408f, 8f);
            _rightPanelRt.offsetMax = new Vector2(-8f, -52f);

            var rightVlg = rightGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            rightVlg.spacing = 6f;
            rightVlg.padding = new RectOffset(8, 8, 8, 8);
            rightVlg.childControlWidth = true;
            rightVlg.childControlHeight = true;
            rightVlg.childForceExpandWidth = true;
            rightVlg.childForceExpandHeight = false;

            var kpiCard = WorkbenchUiBuilder.CreatePanel(rightGo.transform, "KpiCard", WorkbenchTheme.CardBg, raycastTarget: true);
            var kpiLe = kpiCard.AddComponent<UnityEngine.UI.LayoutElement>();
            kpiLe.minHeight = 60f;
            kpiLe.preferredHeight = 60f;
            _kpiText = WorkbenchUiBuilder.CreateText(kpiCard.transform, "KpiText", string.Empty, WorkbenchTheme.FontCaption, WorkbenchTheme.TextPrimary, TextAnchor.MiddleLeft);
            WorkbenchUiBuilder.StretchFill(_kpiText.rectTransform, 8f, 4f, 8f, 4f);

            var rTabsRow = WorkbenchUiBuilder.CreateHorizontalRow(rightGo.transform, "RightTabsRow", 4f, 28f);
            string[] rTabLabels = { "户/居民", "农田", "事件", "流水", "日统计" };
            for (int i = 0; i < rTabLabels.Length; i++)
            {
                RightTab tab = (RightTab)i;
                var btn = WorkbenchUiBuilder.CreateButton(rTabsRow.transform, $"RTab_{tab}", rTabLabels[i], WorkbenchTheme.ButtonBg, () =>
                {
                    _activeRightTab = tab;
                    UpdateRightTabHighlights();
                    RebuildRightListContent();
                }, 26f, fontSize: WorkbenchTheme.FontCaption);
                _rightTabButtons.Add(btn);
            }

            _rightListContent = WorkbenchUiBuilder.CreateVerticalScrollView(rightGo.transform, "RightScroll", out _, spacing: 5f, padding: 4);

            // 4. 右上角「场景预设与视图工具」下拉浮层（默认收起，避免占满顶部栏）
            BuildPresetPopover(canvasTf);

            // 5. 底部中央：建造浮标条 & 简短操作提示条
            var bannerGo = WorkbenchUiBuilder.CreatePanel(canvasTf, "GridBuildBanner", new Color(0.24f, 0.34f, 0.22f, 0.94f), raycastTarget: false);
            _buildBannerRt = bannerGo.GetComponent<RectTransform>();
            _buildBannerRt.anchorMin = new Vector2(0.5f, 0f);
            _buildBannerRt.anchorMax = new Vector2(0.5f, 0f);
            _buildBannerRt.pivot = new Vector2(0.5f, 0f);
            _buildBannerRt.anchoredPosition = new Vector2(0f, 16f);
            _buildBannerRt.sizeDelta = new Vector2(720f, 36f);
            _buildBannerBg = bannerGo.GetComponent<UnityEngine.UI.Image>();
            _buildBannerText = WorkbenchUiBuilder.CreateText(bannerGo.transform, "BannerText", string.Empty, WorkbenchTheme.FontBody, WorkbenchTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            WorkbenchUiBuilder.StretchFill(_buildBannerText.rectTransform, 12f, 4f, 12f, 4f);
            bannerGo.SetActive(false);

            _toastRoot = WorkbenchUiBuilder.CreatePanel(canvasTf, "FeedbackToast", new Color(0.11f, 0.13f, 0.15f, 0.86f), raycastTarget: false);
            var toastRt = _toastRoot.GetComponent<RectTransform>();
            toastRt.anchorMin = new Vector2(0.5f, 0f);
            toastRt.anchorMax = new Vector2(0.5f, 0f);
            toastRt.pivot = new Vector2(0.5f, 0f);
            toastRt.anchoredPosition = new Vector2(0f, 14f);
            toastRt.sizeDelta = new Vector2(560f, 28f);
            _toastText = WorkbenchUiBuilder.CreateText(_toastRoot.transform, "ToastText", string.Empty, WorkbenchTheme.FontCaption, WorkbenchTheme.TextSuccess, TextAnchor.MiddleCenter);
            WorkbenchUiBuilder.StretchFill(_toastText.rectTransform, 10f, 2f, 10f, 2f);
            _toastRoot.SetActive(false);

            SelectModuleTab(0);
            UpdateRightTabHighlights();
            UpdatePanelsToggleLabel();
        }

        private void BuildPresetPopover(Transform canvasTf)
        {
            var menuGo = WorkbenchUiBuilder.CreatePanel(canvasTf, "PresetPopoverMenu", WorkbenchTheme.PanelHeaderBg, raycastTarget: true);
            _presetMenuRt = menuGo.GetComponent<RectTransform>();
            _presetMenuRt.anchorMin = new Vector2(1f, 1f);
            _presetMenuRt.anchorMax = new Vector2(1f, 1f);
            _presetMenuRt.pivot = new Vector2(1f, 1f);
            _presetMenuRt.anchoredPosition = new Vector2(-138f, -48f);
            _presetMenuRt.sizeDelta = new Vector2(210f, 10f);

            var vlg = menuGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = menuGo.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            var title = WorkbenchUiBuilder.CreateText(menuGo.transform, "PresetTitle", "切换测试场景预设", WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary);
            title.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 18f;

            for (int i = 0; i < _presets.Length; i++)
            {
                int idx = i;
                var preset = _presets[i];
                var pBtn = WorkbenchUiBuilder.CreateButton(
                    menuGo.transform,
                    $"Preset_{preset.PresetId}",
                    preset.ShortLabel,
                    WorkbenchTheme.ButtonBg,
                    () =>
                    {
                        _activePresetIndex = idx;
                        SetPresetMenuOpen(false);
                        OnLoadPresetRequested?.Invoke(preset.AssetPath);
                    },
                    preferredHeight: 28f,
                    fontSize: WorkbenchTheme.FontCaption);
                _presetButtons.Add(pBtn);
            }

            var toolTitle = WorkbenchUiBuilder.CreateText(menuGo.transform, "ToolTitle", "视图与调试", WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary);
            toolTitle.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 20f;

            WorkbenchUiBuilder.CreateButton(menuGo.transform, "BtnMenuResetCam", "镜头复位 (R)", WorkbenchTheme.ButtonBg, () =>
            {
                SetPresetMenuOpen(false);
                OnCameraResetRequested?.Invoke();
            }, 26f, fontSize: WorkbenchTheme.FontCaption);

            var gridBtn = WorkbenchUiBuilder.CreateButton(menuGo.transform, "BtnMenuDebugGrid", "显示调试格网（4m单位格）", WorkbenchTheme.ButtonBg, () =>
            {
                SetDebugGridEnabled(!_debugGridEnabled);
            }, 26f, fontSize: WorkbenchTheme.FontCaption);
            _debugGridMenuLabel = gridBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            menuGo.SetActive(false);
        }

        private void SetPresetMenuOpen(bool open)
        {
            _presetMenuOpen = open;
            if (_presetMenuRt != null)
            {
                _presetMenuRt.gameObject.SetActive(_presetMenuOpen);
                if (_presetMenuOpen) _presetMenuRt.SetAsLastSibling();
            }
        }

        private static void CreateVerticalDivider(Transform parent)
        {
            var div = WorkbenchUiBuilder.CreatePanel(parent, "Divider", WorkbenchTheme.DividerColor, raycastTarget: false);
            var le = div.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minWidth = 1f;
            le.preferredWidth = 1f;
            le.minHeight = 20f;
        }

        private void CreateStepButton(Transform parent, string label, int days, float width)
        {
            WorkbenchUiBuilder.CreateButton(parent, $"Step_{days}", label, WorkbenchTheme.ButtonPrimaryBg, () =>
            {
                if (_context.World == null) return;
                _context.World.AdvanceDays(days);
                _inspectedHistoryDay = -1;
                ShowFeedback($"已推进 +{days} 天（{_context.World.Clock.CurrentDate.ToChineseString()}）");
                RefreshAll();
            }, 28f, width, WorkbenchTheme.FontCaption);
        }

        private void SelectModuleTab(int index)
        {
            if (index < 0 || index >= _modules.Count) return;
            _activeModuleIndex = index;

            if (_leftCollapsed)
            {
                SetLeftPanelCollapsed(false);
            }

            for (int i = 0; i < _modulePanelRoots.Count; i++)
            {
                _modulePanelRoots[i].SetActive(i == _activeModuleIndex);
                if (i < _moduleTabButtons.Count)
                {
                    _moduleTabButtons[i].GetComponent<UnityEngine.UI.Image>().color =
                        i == _activeModuleIndex ? WorkbenchTheme.ButtonActiveBg : WorkbenchTheme.ButtonBg;
                }
            }

            RefreshAll();
        }

        private void UpdatePanelsToggleLabel()
        {
            if (_panelsToggleLabel == null) return;
            bool bothHidden = _leftCollapsed && _rightCollapsed;
            _panelsToggleLabel.text = bothHidden ? "展开面板" : "收起面板";
        }

        private void UpdateSpeedButtonHighlights()
        {
            if (_context.World == null) return;
            float curScale = _context.World.Clock.TimeScale;
            for (int i = 0; i < _speedButtons.Count && i < _speedValues.Length; i++)
            {
                bool active = Mathf.Approximately(curScale, _speedValues[i]);
                _speedButtons[i].GetComponent<UnityEngine.UI.Image>().color =
                    active ? WorkbenchTheme.ButtonActiveBg : WorkbenchTheme.ButtonBg;
            }
        }

        private void UpdatePresetButtonHighlights()
        {
            for (int i = 0; i < _presetButtons.Count; i++)
            {
                _presetButtons[i].GetComponent<UnityEngine.UI.Image>().color =
                    i == _activePresetIndex ? WorkbenchTheme.ButtonAccentBg : WorkbenchTheme.ButtonBg;
            }
        }

        private void UpdateRightTabHighlights()
        {
            for (int i = 0; i < _rightTabButtons.Count; i++)
            {
                _rightTabButtons[i].GetComponent<UnityEngine.UI.Image>().color =
                    i == (int)_activeRightTab ? WorkbenchTheme.ButtonActiveBg : WorkbenchTheme.ButtonBg;
            }
        }

        private void UpdateKpiHeader()
        {
            if (_kpiText == null || _context.World == null) return;
            var pop = _context.World.Population.GetSummary();
            var agri = _context.World.Agriculture;
            var fin = _context.World.Finance;

            _kpiText.text =
                $"人口 {pop.TotalPopulation}（幼{pop.MinorCount}/壮{pop.AdultCount}/老{pop.ElderCount}） | 无业 {pop.UnassignedCount} / 农{pop.FarmerCount} 工{pop.ArtisanCount} 差{pop.BailiffCount}\n" +
                $"户数 {pop.ActiveHouseholds}（无房 {pop.HomelessHouseholds} / 断粮 {pop.StarvingHouseholds}） | 房屋 {pop.OccupiedHouses}/{pop.TotalHouses} | 总储粮 {pop.TotalFoodStored:F1}\n" +
                $"农田 {agri.Plots.Count} 块（{agri.GetTotalFarmlandCells()}格 · 在岗{agri.GetTotalAssignedWorkers()}） | 收租 {agri.FarmRentRate * 100f:F0}% | 县库 {fin.CountyBalance:F1} {fin.Rules.CurrencyDisplayName}";
        }

        private void RebuildRightListContent()
        {
            if (_rightListContent == null || _context.World == null) return;
            WorkbenchUiBuilder.ClearChildren(_rightListContent);

            switch (_activeRightTab)
            {
                case RightTab.Households:
                    BuildHouseholdsList();
                    break;
                case RightTab.Farmlands:
                    BuildFarmlandsList();
                    break;
                case RightTab.EventLog:
                    BuildEventLogList();
                    break;
                case RightTab.Ledger:
                    BuildLedgerList();
                    break;
                case RightTab.History:
                    BuildHistoryList();
                    break;
            }
        }

        private void BuildHouseholdsList()
        {
            var world = _context.World;
            var households = world.Population.GetSortedActiveHouseholds();
            if (households.Count == 0)
            {
                AddEmptyHint("当前无活跃居民户（可在左侧点击「接纳流民户」或切换场景预设）");
                return;
            }

            int daysPerYear = world.Population.Rules.DaysPerYear;
            for (int i = 0; i < households.Count; i++)
            {
                var hh = households[i];
                bool hhSelected = hh.HouseholdId == _context.SelectedHouseholdId;
                Color cardColor = hhSelected ? WorkbenchTheme.CardSelectedBg : WorkbenchTheme.CardBg;

                var card = WorkbenchUiBuilder.CreatePanel(_rightListContent, $"HH_{hh.HouseholdId}", cardColor, raycastTarget: true);
                var vlg = card.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
                vlg.spacing = 3f;
                vlg.padding = new RectOffset(6, 6, 5, 5);
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                string houseStr = hh.HasHouse ? $"茅屋#{hh.HouseId.Value}" : "无房";
                string starvStr = hh.StarvationDays > 0 ? $" [断粮{hh.StarvationDays}天]" : string.Empty;
                float hhCoin = world.Finance.GetHouseholdBalance(hh.HouseholdId);
                string headerLabel = $"「{hh.Name}」#{hh.HouseholdId} | {houseStr} | 粮:{hh.FoodStored:F1}(+{hh.TodayIncomingFood:F1}) | 钱:{hhCoin:F0}{starvStr}";

                int capturedHhId = hh.HouseholdId;
                WorkbenchUiBuilder.CreateButton(card.transform, "SelectHH", headerLabel,
                    hh.StarvationDays > 0 ? WorkbenchTheme.ButtonDangerBg : (hhSelected ? WorkbenchTheme.ButtonPrimaryBg : WorkbenchTheme.ButtonBg),
                    () => SelectHousehold(capturedHhId), preferredHeight: 26f, fontSize: WorkbenchTheme.FontCaption);

                for (int m = 0; m < hh.MemberIds.Count; m++)
                {
                    if (!world.Population.TryGetResident(hh.MemberIds[m], out var r) || !r.IsAlive) continue;
                    bool resSelected = r.ResidentId == _context.SelectedResidentId;
                    int? plotId = world.Agriculture.FindAssignedPlotId(r.ResidentId);
                    string plotTag = plotId.HasValue ? $" [田#{plotId.Value}]" : string.Empty;
                    string rLabel = $"  · {r.Name} (#{r.ResidentId}) | {r.GetAgeYears(daysPerYear)}岁 {ResidentRulesConfig.GetAgeStageDisplayName(r.AgeStage)} | {ResidentRulesConfig.GetProfessionDisplayName(r.Profession)}{plotTag}";
                    int capturedResId = r.ResidentId;
                    WorkbenchUiBuilder.CreateButton(card.transform, $"Res_{r.ResidentId}", rLabel,
                        resSelected ? WorkbenchTheme.ButtonAccentBg : new Color(0.16f, 0.19f, 0.21f, 0.9f),
                        () => SelectResident(capturedResId), preferredHeight: 24f, fontSize: WorkbenchTheme.FontCaption);
                }
            }
        }

        private void BuildFarmlandsList()
        {
            var plots = _context.World.Agriculture.GetSortedPlots();
            if (plots.Count == 0)
            {
                AddEmptyHint("当前无农田（可在左侧「农业」点击「框选开垦农田」在 3D 沙盘拉出 M×N 农田）");
                return;
            }

            int cycle = _context.World.Agriculture.Rules.HarvestCycleDays;
            for (int i = 0; i < plots.Count; i++)
            {
                var p = plots[i];
                bool selected = p.PlotId == _context.SelectedPlotId;
                int stage = _context.World.Agriculture.Rules.EvaluateGrowthStage(p);
                string stageName = stage == 0 ? "插秧" : (stage == 1 ? "拔节" : "待收");
                string workersStr = p.AssignedResidentIds.Count > 0 ? string.Join(",", p.AssignedResidentIds) : "空置";
                string label = $"农田#{p.PlotId} [{p.WidthCells}×{p.HeightCells}={p.AreaCells}格 @({p.Footprint.GridX},{p.Footprint.GridZ})] | 农工 {p.AssignedResidentIds.Count}/{p.MaxWorkers} ({workersStr}) | {stageName} {p.DaysSinceLastHarvest}/{cycle}天 | 累产 {p.TotalGrainProduced:F0}";
                int capturedId = p.PlotId;
                WorkbenchUiBuilder.CreateButton(_rightListContent, $"Plot_{p.PlotId}", label,
                    selected ? WorkbenchTheme.ButtonActiveBg : WorkbenchTheme.CardBg,
                    () => SelectPlot(capturedId), preferredHeight: 38f, fontSize: WorkbenchTheme.FontCaption);
            }
        }

        private void BuildEventLogList()
        {
            var log = _context.World.EventLog;
            if (log.Count == 0)
            {
                AddEmptyHint("尚无事件日志，推进时间或操作左侧功能后将按日记录");
                return;
            }

            int start = Mathf.Max(0, log.Count - 80);
            for (int i = log.Count - 1; i >= start; i--)
            {
                var evt = log[i];
                Color color = evt.Severity == WorldEventSeverity.Major
                    ? WorkbenchTheme.TextHighlight
                    : (evt.Severity == WorldEventSeverity.Warning ? WorkbenchTheme.TextWarning : WorkbenchTheme.TextSecondary);
                var txt = WorkbenchUiBuilder.CreateText(_rightListContent, $"Evt_{i}", $"[Day {evt.Day} · {evt.Category}] {evt.Message}", WorkbenchTheme.FontCaption, color);
                txt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 20f;
            }
        }

        private void BuildLedgerList()
        {
            var ledger = _context.World.Finance.Ledger;
            if (ledger.Count == 0)
            {
                AddEmptyHint("尚无财务收支流水");
                return;
            }

            int start = Mathf.Max(0, ledger.Count - 80);
            for (int i = ledger.Count - 1; i >= start; i--)
            {
                var e = ledger[i];
                string acct = e.AccountType == LedgerAccountType.CountyTreasury ? "县库" : $"户#{e.AccountOwnerId}";
                Color color = e.Delta >= 0f ? WorkbenchTheme.TextSuccess : WorkbenchTheme.TextWarning;
                var txt = WorkbenchUiBuilder.CreateText(_rightListContent, $"Led_{i}",
                    $"[Day {e.Day}] {acct} {e.Delta:+0.0;-0.0} -> 余额 {e.BalanceAfter:F1} ({e.Reason})",
                    WorkbenchTheme.FontCaption, color);
                txt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 20f;
            }
        }

        private void BuildHistoryList()
        {
            var history = _context.World.DailyHistory;
            if (history.Count == 0)
            {
                AddEmptyHint("尚无日历史记录");
                return;
            }

            int maxIdx = history.Count - 1;
            int focusIdx = _inspectedHistoryDay < 0 ? maxIdx : Mathf.Clamp(_inspectedHistoryDay, 0, maxIdx);

            // 方案 A：历史回看滑条收纳在「日统计」页签顶部（只读不倒带，不污染顶部工具栏）
            WorkbenchUiBuilder.CreateSectionCard(_rightListContent, "历史日统计回看（只读，拖动滑条查看任意历史日）", out var scrubberSec);
            WorkbenchUiBuilder.CreateSlider(scrubberSec, "HistoryScrubber", 0f, maxIdx, focusIdx, true, val =>
            {
                int idx = Mathf.RoundToInt(val);
                _inspectedHistoryDay = idx >= maxIdx ? -1 : idx;
                RebuildRightListContent();
            }, 22f);

            var scRow = WorkbenchUiBuilder.CreateHorizontalRow(scrubberSec, "ScrubberRow", 6f, 24f);
            WorkbenchUiBuilder.CreateButton(scRow.transform, "BtnPrevDay", "前一日", WorkbenchTheme.ButtonBg, () =>
            {
                _inspectedHistoryDay = Mathf.Max(0, focusIdx - 1);
                RebuildRightListContent();
            }, 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(scRow.transform, "BtnNextDay", "后一日", WorkbenchTheme.ButtonBg, () =>
            {
                int next = focusIdx + 1;
                _inspectedHistoryDay = next >= maxIdx ? -1 : next;
                RebuildRightListContent();
            }, 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(scRow.transform, "BtnLatestDay", "回到当前日", WorkbenchTheme.ButtonPrimaryBg, () =>
            {
                _inspectedHistoryDay = -1;
                RebuildRightListContent();
            }, 24f, fontSize: WorkbenchTheme.FontCaption);

            DailySnapshot focusSnap = history[focusIdx];
            var dayEvents = _context.World.GetEventsForDay(focusSnap.Day);

            var sb = new StringBuilder();
            sb.AppendLine($"【Day {focusSnap.Day} · {focusSnap.Date.ToChineseString()}】");
            sb.AppendLine($"人口 {focusSnap.TotalPopulation} | 户 {focusSnap.TotalHouseholds}（无房 {focusSnap.HomelessHouseholds} / 断粮 {focusSnap.StarvingHouseholds}）");
            sb.AppendLine($"储粮 {focusSnap.TotalFoodStored:F1} | 农田 {focusSnap.FarmlandCount} 块（在岗 {focusSnap.AssignedFarmers}） | 县库 {focusSnap.CountyBalance:F1}（净变 {focusSnap.CountyNetDeltaToday:+0.0;-0.0;0.0}）");
            if (dayEvents.Count > 0)
            {
                sb.AppendLine("当日事件:");
                for (int e = 0; e < dayEvents.Count && e < 8; e++)
                {
                    sb.AppendLine($"  - [{dayEvents[e].Category}] {dayEvents[e].Message}");
                }
            }

            var detailCard = WorkbenchUiBuilder.CreatePanel(_rightListContent, "HistoryDetailCard", WorkbenchTheme.CardSelectedBg, raycastTarget: true);
            var detailTxt = WorkbenchUiBuilder.CreateText(detailCard.transform, "DetailText", sb.ToString().TrimEnd(), WorkbenchTheme.FontCaption, WorkbenchTheme.TextPrimary);
            var dVlg = detailCard.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            dVlg.padding = new RectOffset(8, 8, 6, 6);
            dVlg.childControlWidth = true;
            dVlg.childControlHeight = true;
            detailTxt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 68f;

            int start = Mathf.Max(0, history.Count - 45);
            for (int i = history.Count - 1; i >= start; i--)
            {
                var s = history[i];
                string star = s.HasMajorEvent ? " ★" : string.Empty;
                var rowTxt = WorkbenchUiBuilder.CreateText(_rightListContent, $"Hist_{s.Day}",
                    $"Day {s.Day,4} | 人:{s.TotalPopulation,2} 户:{s.TotalHouseholds,2} 断:{s.StarvingHouseholds} 粮:{s.TotalFoodStored,5:F1} 田:{s.FarmlandCount} 钱:{s.CountyBalance,6:F1}{star}",
                    WorkbenchTheme.FontCaption,
                    s.HasMajorEvent ? WorkbenchTheme.TextHighlight : WorkbenchTheme.TextSecondary);
                rowTxt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 18f;
            }
        }

        private void AddEmptyHint(string text)
        {
            var hint = WorkbenchUiBuilder.CreateText(_rightListContent, "EmptyHint", text, WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary, TextAnchor.MiddleCenter);
            hint.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().minHeight = 40f;
        }
    }
}
