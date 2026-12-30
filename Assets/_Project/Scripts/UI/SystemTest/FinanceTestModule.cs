using MingCounty.Core.Simulation;
using UnityEngine;

namespace MingCounty.UI.SystemTest
{
    /// <summary>
    /// 金融系统 v0.1 测试模块面板：县库调节、选中户内银钱调节与收支汇总。
    /// </summary>
    public sealed class FinanceTestModule : ISystemTestModule
    {
        public string ModuleId => "finance_v0_1";
        public string DisplayName => "金融";
        public string VersionLabel => "v0.1";
        public bool IsOptional => true;

        private UnityEngine.UI.Toggle _enableModuleToggle;
        private UnityEngine.UI.Text _summaryText;
        private UnityEngine.UI.Text _householdCoinText;

        public bool GetEnabled(CountySimulationWorld world) => world == null || world.Flags.FinanceEnabled;

        public void SetEnabled(CountySimulationWorld world, bool enabled)
        {
            if (world != null) world.Flags.FinanceEnabled = enabled;
        }

        public GameObject BuildPanel(Transform parent, SystemTestWorkbenchContext context)
        {
            var root = new GameObject("FinanceModuleRoot", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            root.transform.SetParent(parent, false);
            var vlg = root.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            WorkbenchUiBuilder.CreateSectionCard(root.transform, "县库财政总览", out var sumSec);
            _enableModuleToggle = WorkbenchUiBuilder.CreateCheckbox(sumSec, "ToggleFinanceEnabled", "启用金融扣费与入账", true, val =>
            {
                if (context.World == null) return;
                SetEnabled(context.World, val);
                context.NotifyMutated(val ? "已启用金融系统" : "已暂停金融扣费/入账");
            }, preferredWidth: 260f);
            _summaryText = WorkbenchUiBuilder.CreateText(sumSec, "FinanceSummary", string.Empty, WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary);
            var sumLe = _summaryText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            sumLe.minHeight = 48f;

            WorkbenchUiBuilder.CreateSectionCard(root.transform, "县库资金调节（测试边界）", out var countySec);
            var cRow = WorkbenchUiBuilder.CreateHorizontalRow(countySec, "CountyCoinRow");
            WorkbenchUiBuilder.CreateButton(cRow.transform, "BtnAdd100", "县库 +100", WorkbenchTheme.ButtonPrimaryBg, () =>
            {
                if (context.World == null) return;
                context.World.Finance.AddCountyIncome(100f, "测试拨款", context.World.Clock.CurrentDayNumber);
                context.NotifyMutated("县库入账 +100 银钱");
            });
            WorkbenchUiBuilder.CreateButton(cRow.transform, "BtnSpend100", "县库 -100", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null) return;
                bool ok = context.World.Finance.TrySpendCounty(100f, "测试支出", context.World.Clock.CurrentDayNumber);
                context.NotifyMutated(ok ? "县库支出 -100 银钱" : "县库余额不足 100，禁止透支");
            });
            WorkbenchUiBuilder.CreateButton(cRow.transform, "BtnClearCoin", "县库清零", WorkbenchTheme.ButtonDangerBg, () =>
            {
                if (context.World == null) return;
                context.World.Finance.ClearCountyBalance("测试清零", context.World.Clock.CurrentDayNumber);
                context.NotifyMutated("县库资金已清零（用于验证余额不足拦截）");
            });

            WorkbenchUiBuilder.CreateSectionCard(root.transform, "户内银钱账本（预留入市通道）", out var hhSec);
            _householdCoinText = WorkbenchUiBuilder.CreateText(hhSec, "HhCoinText", "未选中户", WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary);
            var hcLe = _householdCoinText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            hcLe.minHeight = 22f;

            var hRow = WorkbenchUiBuilder.CreateHorizontalRow(hhSec, "HhCoinRow");
            WorkbenchUiBuilder.CreateButton(hRow.transform, "BtnHhAdd50", "选中户 +50", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null || context.SelectedHouseholdId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先在右侧选中一户");
                    return;
                }
                context.World.Finance.AddHouseholdCoin(context.SelectedHouseholdId, 50f, "测试发放户内银钱", context.World.Clock.CurrentDayNumber);
                context.NotifyMutated($"户#{context.SelectedHouseholdId} 入账 +50 银钱");
            });
            WorkbenchUiBuilder.CreateButton(hRow.transform, "BtnHhSub50", "选中户 -50", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null || context.SelectedHouseholdId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先在右侧选中一户");
                    return;
                }
                bool ok = context.World.Finance.TrySpendHouseholdCoin(context.SelectedHouseholdId, 50f, "测试扣除户内银钱", context.World.Clock.CurrentDayNumber);
                context.NotifyMutated(ok ? $"户#{context.SelectedHouseholdId} 支出 -50 银钱" : "该户银钱不足 50");
            });

            return root;
        }

        public void Refresh(SystemTestWorkbenchContext context)
        {
            if (context.World == null) return;
            var fin = context.World.Finance;
            if (_enableModuleToggle != null)
            {
                _enableModuleToggle.SetIsOnWithoutNotify(GetEnabled(context.World));
            }
            string unit = fin.Rules.CurrencyDisplayName;

            if (_summaryText != null)
            {
                _summaryText.text =
                    $"县库余额: {fin.CountyBalance:F1} {unit}（透支: {(fin.Rules.AllowCountyDebt ? "允许" : "禁止")}）\n" +
                    $"累计收入: +{fin.TotalCountyIncome:F1} | 累计支出: -{fin.TotalCountyExpense:F1}\n" +
                    $"今日净变: {fin.CountyNetDeltaToday:+0.0;-0.0;0.0} | 流水条数: {fin.Ledger.Count}";
            }

            if (_householdCoinText != null)
            {
                if (context.SelectedHouseholdId > 0 &&
                    context.World.Population.TryGetHousehold(context.SelectedHouseholdId, out var hh) &&
                    hh.IsActive)
                {
                    float bal = fin.GetHouseholdBalance(hh.HouseholdId);
                    _householdCoinText.text = $"选中户「{hh.Name}」账本余额: {bal:F1} {unit}";
                }
                else
                {
                    _householdCoinText.text = "请在右侧「户与居民明细」选择一户查看/调整户内银钱";
                }
            }
        }
    }
}
