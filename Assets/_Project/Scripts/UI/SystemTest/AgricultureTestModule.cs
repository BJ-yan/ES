using MingCounty.Core.Population;
using MingCounty.Core.Simulation;
using UnityEngine;

namespace MingCounty.UI.SystemTest
{
    /// <summary>
    /// 农业系统 v0.1.1 测试模块面板：
    /// 主入口「框选开垦农田」（D-09b / AC-12），辅以折叠区「快速填 M×N 自动寻空位」、劳力绑定、拆除与收租率实时调节。
    /// </summary>
    public sealed class AgricultureTestModule : ISystemTestModule
    {
        public string ModuleId => "agriculture_v0_1";
        public string DisplayName => "农业";
        public string VersionLabel => "v0.1.1";
        public bool IsOptional => true;

        private UnityEngine.UI.Toggle _enableModuleToggle;
        private UnityEngine.UI.Button _boxBuildButton;
        private UnityEngine.UI.Text _boxBuildButtonLabel;
        private UnityEngine.UI.Image _boxBuildButtonImage;
        private UnityEngine.UI.Text _summaryText;
        private UnityEngine.UI.Text _rentLabel;
        private UnityEngine.UI.Slider _rentSlider;
        private UnityEngine.UI.Text _quickDimText;
        private GameObject _quickBuildBody;

        private int _quickWidth = 2;
        private int _quickHeight = 2;
        private bool _quickExpanded;
        private bool _suppressSliderCallback;

        public bool GetEnabled(CountySimulationWorld world) => world == null || world.Flags.AgricultureEnabled;

        public void SetEnabled(CountySimulationWorld world, bool enabled)
        {
            if (world != null) world.Flags.AgricultureEnabled = enabled;
        }

        public GameObject BuildPanel(Transform parent, SystemTestWorkbenchContext context)
        {
            var root = new GameObject("AgricultureModuleRoot", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            root.transform.SetParent(parent, false);
            var vlg = root.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 状态概览 + 本模块启用开关
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "农业系统（4m格 · 20钱/格 · 1农/格）", out var sumSec);
            _enableModuleToggle = WorkbenchUiBuilder.CreateCheckbox(sumSec, "ToggleAgriEnabled", "启用农业日结与收获", true, val =>
            {
                if (context.World == null) return;
                SetEnabled(context.World, val);
                context.NotifyMutated(val ? "已启用农业系统" : "已暂停农业系统（可单测居民）");
            }, preferredWidth: 260f);
            _summaryText = WorkbenchUiBuilder.CreateText(sumSec, "AgriSummary", string.Empty, WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary);
            var sumLe = _summaryText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            sumLe.minHeight = 36f;

            // 1. D-09b 主建造入口：3D 沙盘鼠标左键框选开垦
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "自定义 M×N 农田开垦与拆除", out var buildSec);
            _boxBuildButton = WorkbenchUiBuilder.CreateButton(buildSec, "BtnBoxBuild", "框选开垦农田（3D沙盘左键拖拽 M×N）", WorkbenchTheme.ButtonPrimaryBg, () =>
            {
                context.RequestToggleFarmlandBoxBuild?.Invoke();
            }, preferredHeight: 34f);
            _boxBuildButtonImage = _boxBuildButton.GetComponent<UnityEngine.UI.Image>();
            _boxBuildButtonLabel = _boxBuildButton.GetComponentInChildren<UnityEngine.UI.Text>();

            WorkbenchUiBuilder.CreateButton(buildSec, "BtnRemovePlot", "拆除选中农田（释放 M×N 占格）", WorkbenchTheme.ButtonDangerBg, () =>
            {
                if (context.World == null || context.SelectedPlotId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先在右侧「农田列表」选中一块农田");
                    return;
                }
                int id = context.SelectedPlotId;
                bool ok = context.World.Agriculture.RemoveFarmland(id);
                if (ok) context.SelectedPlotId = -1;
                context.NotifyMutated(ok ? $"已拆除农田#{id}并释放占格" : "拆除失败");
            });

            // 辅助折叠区：快速填 M×N 自动寻空位（供自动化/快捷压测）
            WorkbenchUiBuilder.CreateButton(buildSec, "BtnToggleQuick", "展开 / 收起：快速填 M×N 自动寻空位开垦", WorkbenchTheme.ButtonBg, () =>
            {
                _quickExpanded = !_quickExpanded;
                if (_quickBuildBody != null) _quickBuildBody.SetActive(_quickExpanded);
            }, preferredHeight: 26f, fontSize: WorkbenchTheme.FontCaption);

            _quickBuildBody = new GameObject("QuickBuildBody", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            _quickBuildBody.transform.SetParent(buildSec, false);
            var qVlg = _quickBuildBody.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            qVlg.spacing = 4f;
            qVlg.childControlWidth = true;
            qVlg.childControlHeight = true;
            qVlg.childForceExpandWidth = true;
            qVlg.childForceExpandHeight = false;

            _quickDimText = WorkbenchUiBuilder.CreateText(_quickBuildBody.transform, "QuickDimText", string.Empty, WorkbenchTheme.FontCaption, WorkbenchTheme.TextHighlight);
            var qdLe = _quickDimText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            qdLe.minHeight = 20f;

            var dimRow = WorkbenchUiBuilder.CreateHorizontalRow(_quickBuildBody.transform, "DimRow", 4f, 26f);
            WorkbenchUiBuilder.CreateButton(dimRow.transform, "BtnWMinus", "宽M-1", WorkbenchTheme.ButtonBg, () => AdjustQuickSize(context, -1, 0), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(dimRow.transform, "BtnWPlus", "宽M+1", WorkbenchTheme.ButtonBg, () => AdjustQuickSize(context, 1, 0), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(dimRow.transform, "BtnHMinus", "高N-1", WorkbenchTheme.ButtonBg, () => AdjustQuickSize(context, 0, -1), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(dimRow.transform, "BtnHPlus", "高N+1", WorkbenchTheme.ButtonBg, () => AdjustQuickSize(context, 0, 1), 24f, fontSize: WorkbenchTheme.FontCaption);

            WorkbenchUiBuilder.CreateButton(_quickBuildBody.transform, "BtnQuickBuild", "自动寻空位开垦该 M×N 农田", WorkbenchTheme.ButtonAccentBg, () =>
            {
                if (context.World == null) return;
                var plot = context.World.Agriculture.TryBuildFarmland(
                    _quickWidth,
                    _quickHeight,
                    explicitFootprint: null,
                    currentDay: context.World.Clock.CurrentDayNumber,
                    chargeFinance: context.World.Flags.FinanceEnabled);

                if (plot != null)
                {
                    context.SelectedPlotId = plot.PlotId;
                    context.World.LogManualEvent("农业", $"快速开垦农田#{plot.PlotId}（{plot.WidthCells}x{plot.HeightCells}格，耗银 {plot.BuildCostPaid:F0}）");
                    context.NotifyMutated($"已开垦农田#{plot.PlotId}（{plot.WidthCells}x{plot.HeightCells}格）");
                }
                else
                {
                    float cost = context.World.Agriculture.Rules.CalculateBuildCost(_quickWidth, _quickHeight);
                    context.ShowFeedback?.Invoke($"开垦失败：请检查县库余额（需 {cost:F0} 银钱）或空余网格空间");
                }
            }, preferredHeight: 28f);
            _quickBuildBody.SetActive(_quickExpanded);

            // 2. 农民劳力绑定
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "农民劳力绑定", out var workerSec);
            WorkbenchUiBuilder.CreateButton(workerSec, "BtnAutoAssign", "一键分配全部空闲农民入田", WorkbenchTheme.ButtonPrimaryBg, () =>
            {
                if (context.World == null) return;
                int count = context.World.Agriculture.AutoAssignIdleFarmers();
                context.NotifyMutated($"已自动分配 {count} 名空闲农民入田");
            });

            var wRow = WorkbenchUiBuilder.CreateHorizontalRow(workerSec, "WorkerRow");
            WorkbenchUiBuilder.CreateButton(wRow.transform, "BtnBindFarmer", "绑定选中农民→选中田", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null || context.SelectedResidentId <= 0 || context.SelectedPlotId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先选中 1 名农民与 1 块农田");
                    return;
                }
                bool ok = context.World.Agriculture.AssignFarmerToPlot(context.SelectedResidentId, context.SelectedPlotId);
                context.NotifyMutated(ok ? $"已绑定农民#{context.SelectedResidentId}到农田#{context.SelectedPlotId}" : "绑定失败（需存活 Farmer 且农田未满编）");
            });
            WorkbenchUiBuilder.CreateButton(wRow.transform, "BtnUnbindFarmer", "解绑选中农民", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null || context.SelectedResidentId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先选中 1 名农民");
                    return;
                }
                bool ok = context.World.Agriculture.UnassignFarmer(context.SelectedResidentId);
                context.NotifyMutated(ok ? $"已解绑农民#{context.SelectedResidentId}" : "该居民当前未绑定农田");
            });

            // 3. 农业收租率滑条（0% ~ 90%）
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "农业收租率杠杆（每 30 天收获结算）", out var rentSec);
            _rentLabel = WorkbenchUiBuilder.CreateText(rentSec, "RentLabel", "当前收租率: 30%", WorkbenchTheme.FontBody, WorkbenchTheme.TextPrimary);
            var rlLe = _rentLabel.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            rlLe.minHeight = 20f;

            _rentSlider = WorkbenchUiBuilder.CreateSlider(rentSec, "RentSlider", 0f, 90f, 30f, true, val =>
            {
                if (_suppressSliderCallback || context.World == null) return;
                context.World.Agriculture.SetFarmRentRate(val / 100f);
                context.NotifyMutated($"农业收租率调整为 {val:F0}%");
            });

            var rentQuickRow = WorkbenchUiBuilder.CreateHorizontalRow(rentSec, "RentQuickRow", 6f, 26f);
            WorkbenchUiBuilder.CreateButton(rentQuickRow.transform, "BtnRent10", "轻租 10%", WorkbenchTheme.ButtonBg, () => SetRent(context, 0.10f), 26f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(rentQuickRow.transform, "BtnRent30", "基准 30%", WorkbenchTheme.ButtonBg, () => SetRent(context, 0.30f), 26f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(rentQuickRow.transform, "BtnRent80", "重租 80%", WorkbenchTheme.ButtonDangerBg, () => SetRent(context, 0.80f), 26f, fontSize: WorkbenchTheme.FontCaption);

            return root;
        }

        public void Refresh(SystemTestWorkbenchContext context)
        {
            if (context.World == null) return;
            var agri = context.World.Agriculture;
            if (_enableModuleToggle != null)
            {
                _enableModuleToggle.SetIsOnWithoutNotify(GetEnabled(context.World));
            }

            if (_boxBuildButtonImage != null && _boxBuildButtonLabel != null)
            {
                _boxBuildButtonImage.color = context.IsFarmlandBoxBuildActive
                    ? WorkbenchTheme.ButtonAccentBg
                    : WorkbenchTheme.ButtonPrimaryBg;
                _boxBuildButtonLabel.text = context.IsFarmlandBoxBuildActive
                    ? "退出框选建造态（左键拖拽中 · Esc/右键取消）"
                    : "框选开垦农田（3D沙盘左键拖拽 M×N）";
            }

            if (_summaryText != null)
            {
                int plotCount = agri.Plots.Count;
                int totalCells = agri.GetTotalFarmlandCells();
                int workers = agri.GetTotalAssignedWorkers();
                int totalFarmers = context.World.Population.GetSummary().FarmerCount;
                string selPlot = context.SelectedPlotId > 0 && agri.TryGetPlot(context.SelectedPlotId, out var p)
                    ? $"选中田#{p.PlotId} ({p.WidthCells}x{p.HeightCells}格 · {p.AssignedResidentIds.Count}/{p.MaxWorkers}农 · 进度 {p.DaysSinceLastHarvest}/{agri.Rules.HarvestCycleDays}天)"
                    : "未选中农田";
                _summaryText.text = $"农田: {plotCount} 块（共 {totalCells} 格） | 在岗/总农民: {workers}/{totalFarmers}\n{selPlot}";
            }

            if (_rentLabel != null && _rentSlider != null)
            {
                float pct = Mathf.Round(agri.FarmRentRate * 100f);
                _rentLabel.text = $"当前收租率: {pct:F0}%（农户留 {100f - pct:F0}% 粮 / 县库收 {pct:F0}% 折银）";
                _suppressSliderCallback = true;
                _rentSlider.value = pct;
                _suppressSliderCallback = false;
            }

            if (_quickDimText != null)
            {
                float cost = agri.Rules.CalculateBuildCost(_quickWidth, _quickHeight);
                int maxW = agri.Rules.CalculateMaxWorkers(_quickWidth, _quickHeight);
                _quickDimText.text = $"快速尺寸: {_quickWidth}×{_quickHeight}（{_quickWidth * _quickHeight}格）| 费 {cost:F0} 钱 | 容 {maxW} 农";
            }
        }

        private void AdjustQuickSize(SystemTestWorkbenchContext context, int dw, int dh)
        {
            int minW = context.World != null ? context.World.Agriculture.Rules.MinPlotWidthCells : 1;
            int maxW = context.World != null ? context.World.Agriculture.Rules.MaxPlotWidthCells : 6;
            int minH = context.World != null ? context.World.Agriculture.Rules.MinPlotHeightCells : 1;
            int maxH = context.World != null ? context.World.Agriculture.Rules.MaxPlotHeightCells : 6;
            _quickWidth = Mathf.Clamp(_quickWidth + dw, minW, maxW);
            _quickHeight = Mathf.Clamp(_quickHeight + dh, minH, maxH);
            context.RequestFullRefresh?.Invoke();
        }

        private static void SetRent(SystemTestWorkbenchContext context, float rate)
        {
            if (context.World == null) return;
            context.World.Agriculture.SetFarmRentRate(rate);
            context.NotifyMutated($"农业收租率设为 {rate * 100f:F0}%");
        }
    }
}
