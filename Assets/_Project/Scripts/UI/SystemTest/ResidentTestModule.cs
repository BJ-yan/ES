using MingCounty.Core.Population;
using MingCounty.Core.Simulation;
using UnityEngine;

namespace MingCounty.UI.SystemTest
{
    /// <summary>
    /// 居民系统 v1 系统测试模块面板：
    /// 映射流民接纳、房屋分配/撤除、投粮/清粮、强制指派职业及参数热调接口。
    /// </summary>
    public sealed class ResidentTestModule : ISystemTestModule
    {
        public string ModuleId => "resident_v1";
        public string DisplayName => "居民";
        public string VersionLabel => "v1";
        public bool IsOptional => false;

        private UnityEngine.UI.Text _selectionInfoText;
        private UnityEngine.UI.Text _paramsText;
        private GameObject _paramsBody;
        private bool _paramsExpanded;

        public bool GetEnabled(CountySimulationWorld world) => world == null || world.Flags.ResidentEnabled;

        public void SetEnabled(CountySimulationWorld world, bool enabled)
        {
            if (world != null) world.Flags.ResidentEnabled = enabled;
        }

        public GameObject BuildPanel(Transform parent, SystemTestWorkbenchContext context)
        {
            var root = new GameObject("ResidentModuleRoot", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            root.transform.SetParent(parent, false);
            var vlg = root.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 当前选中目标概览
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "当前选中对象（点击右侧列表切换）", out var selSec);
            _selectionInfoText = WorkbenchUiBuilder.CreateText(selSec, "SelectionInfo", "未选中户/居民", WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary);
            var selLe = _selectionInfoText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            selLe.minHeight = 36f;

            // 1. 人口流入（接纳流民）
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "人口流入 · 接纳流民", out var refSec);
            WorkbenchUiBuilder.CreateButton(refSec, "BtnAdmitFamily", "接纳流民户（2成人+1幼童 · 无房）", WorkbenchTheme.ButtonPrimaryBg, () =>
            {
                if (context.World == null) return;
                var hh = context.World.Population.AdmitRefugeeHousehold(new[]
                {
                    new ResidentMemberSpec(null, 30),
                    new ResidentMemberSpec(null, 27),
                    new ResidentMemberSpec(null, 8)
                }, optionalHouseId: null);
                context.SelectedHouseholdId = hh.HouseholdId;
                context.SelectedResidentId = hh.MemberIds.Count > 0 ? hh.MemberIds[0] : -1;
                context.NotifyMutated($"已接纳无房流民户「{hh.Name}」（3人）");
            });

            var refRow2 = WorkbenchUiBuilder.CreateHorizontalRow(refSec, "RefugeeRow2");
            WorkbenchUiBuilder.CreateButton(refRow2.transform, "BtnAdmitPair", "2成人·无房", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null) return;
                var hh = context.World.Population.AdmitRefugeeHousehold(new[]
                {
                    new ResidentMemberSpec(null, 28),
                    new ResidentMemberSpec(null, 25)
                }, optionalHouseId: null);
                context.SelectedHouseholdId = hh.HouseholdId;
                context.SelectedResidentId = hh.MemberIds.Count > 0 ? hh.MemberIds[0] : -1;
                context.NotifyMutated($"已接纳无房流民户「{hh.Name}」（2人）");
            });
            WorkbenchUiBuilder.CreateButton(refRow2.transform, "BtnAdmitHoused", "接纳并配空房", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null) return;
                var emptyHouse = context.World.Population.FindFirstEmptyHouse(2);
                int? targetHouseId = emptyHouse != null ? emptyHouse.HouseId : (int?)null;
                var hh = context.World.Population.AdmitRefugeeHousehold(new[]
                {
                    new ResidentMemberSpec(null, 29),
                    new ResidentMemberSpec(null, 26)
                }, optionalHouseId: targetHouseId);
                context.SelectedHouseholdId = hh.HouseholdId;
                context.SelectedResidentId = hh.MemberIds.Count > 0 ? hh.MemberIds[0] : -1;
                context.NotifyMutated(targetHouseId.HasValue
                    ? $"已接纳流民户「{hh.Name}」入住茅屋#{targetHouseId.Value}"
                    : $"无空房可配，「{hh.Name}」暂为无房流民");
            });

            // 2. 房屋模拟
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "房屋模拟（无房储粮上限=0）", out var houseSec);
            WorkbenchUiBuilder.CreateButton(houseSec, "BtnAddHouse", "新增 1 间茅屋（1×1 格 · 容6人/60粮）", WorkbenchTheme.ButtonPrimaryBg, () =>
            {
                if (context.World == null) return;
                var h = context.World.Population.RegisterHouse();
                context.World.LogManualEvent("居民", $"新建茅屋#{h.HouseId}（容 {h.ResidentCapacity} 人 / 储粮 {h.FoodStorageCapacity:F0}）");
                context.NotifyMutated($"已新建茅屋#{h.HouseId}");
            });

            var houseRow = WorkbenchUiBuilder.CreateHorizontalRow(houseSec, "HouseActionRow");
            WorkbenchUiBuilder.CreateButton(houseRow.transform, "BtnAssignHouse", "为选中户配空房", WorkbenchTheme.ButtonBg, () =>
            {
                if (context.World == null || context.SelectedHouseholdId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先在右侧选中一户");
                    return;
                }
                if (!context.World.Population.TryGetHousehold(context.SelectedHouseholdId, out var hh) || !hh.IsActive) return;
                int needCap = Mathf.Max(1, context.World.Population.GetAliveMemberCount(hh));
                var empty = context.World.Population.FindFirstEmptyHouse(needCap);
                if (empty == null)
                {
                    context.ShowFeedback?.Invoke("当前无空闲茅屋，请先新增茅屋");
                    return;
                }
                bool ok = context.World.Population.AssignHouse(hh.HouseholdId, empty.HouseId);
                context.NotifyMutated(ok ? $"已为「{hh.Name}」分配茅屋#{empty.HouseId}" : "分配房屋失败");
            });
            WorkbenchUiBuilder.CreateButton(houseRow.transform, "BtnRemoveHouse", "撤除选中户房屋", WorkbenchTheme.ButtonDangerBg, () =>
            {
                if (context.World == null || context.SelectedHouseholdId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先在右侧选中一户");
                    return;
                }
                bool ok = context.World.Population.UnassignHouse(context.SelectedHouseholdId);
                context.NotifyMutated(ok ? "已撤除选中户房屋绑定并清空其储粮" : "该户当前无房");
            });

            // 3. 食物模拟
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "食物模拟（验证消耗与断粮 7 天机制）", out var foodSec);
            var foodRow1 = WorkbenchUiBuilder.CreateHorizontalRow(foodSec, "FoodRow1");
            WorkbenchUiBuilder.CreateButton(foodRow1.transform, "BtnFood10", "选中户 +10粮", WorkbenchTheme.ButtonBg, () => DeliverToSelected(context, 10f));
            WorkbenchUiBuilder.CreateButton(foodRow1.transform, "BtnFood30", "选中户 +30粮", WorkbenchTheme.ButtonPrimaryBg, () => DeliverToSelected(context, 30f));
            WorkbenchUiBuilder.CreateButton(foodRow1.transform, "BtnFood50", "选中户 +50粮", WorkbenchTheme.ButtonBg, () => DeliverToSelected(context, 50f));

            var foodRow2 = WorkbenchUiBuilder.CreateHorizontalRow(foodSec, "FoodRow2");
            WorkbenchUiBuilder.CreateButton(foodRow2.transform, "BtnFoodAll", "全县各户 +30粮", WorkbenchTheme.ButtonAccentBg, () =>
            {
                if (context.World == null) return;
                int count = context.World.Population.DeliverFoodToAllHouseholds(30f);
                context.NotifyMutated($"已向全县 {count} 户各投放 30 当日口粮");
            });
            WorkbenchUiBuilder.CreateButton(foodRow2.transform, "BtnClearFood", "清空选中户粮食", WorkbenchTheme.ButtonDangerBg, () =>
            {
                if (context.World == null || context.SelectedHouseholdId <= 0)
                {
                    context.ShowFeedback?.Invoke("请先在右侧选中一户");
                    return;
                }
                context.World.Population.ClearHouseholdFood(context.SelectedHouseholdId);
                context.NotifyMutated("已清空选中户储粮与当日来粮");
            });

            // 4. 职业强制指派
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "职业指派（定职锁定 · 拒绝未成年）", out var profSec);
            var profRow = WorkbenchUiBuilder.CreateHorizontalRow(profSec, "ProfRow");
            WorkbenchUiBuilder.CreateButton(profRow.transform, "BtnAssignFarmer", "强派农民", WorkbenchTheme.ButtonPrimaryBg, () => ForceAssignSelected(context, ProfessionType.Farmer));
            WorkbenchUiBuilder.CreateButton(profRow.transform, "BtnAssignArtisan", "强派工匠", WorkbenchTheme.ButtonBg, () => ForceAssignSelected(context, ProfessionType.Artisan));
            WorkbenchUiBuilder.CreateButton(profRow.transform, "BtnAssignBailiff", "强派差役", WorkbenchTheme.ButtonAccentBg, () => ForceAssignSelected(context, ProfessionType.Bailiff));

            // 5. 参数热调（可折叠）
            WorkbenchUiBuilder.CreateSectionCard(root.transform, "规则参数热调（即时生效）", out var paramSec);
            WorkbenchUiBuilder.CreateButton(paramSec, "BtnToggleParams", "展开 / 收起核心参数热调", WorkbenchTheme.ButtonBg, () =>
            {
                _paramsExpanded = !_paramsExpanded;
                if (_paramsBody != null) _paramsBody.SetActive(_paramsExpanded);
            }, preferredHeight: 26f, fontSize: WorkbenchTheme.FontCaption);

            _paramsBody = new GameObject("ParamsBody", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            _paramsBody.transform.SetParent(paramSec, false);
            var pbVlg = _paramsBody.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            pbVlg.spacing = 4f;
            pbVlg.childControlWidth = true;
            pbVlg.childControlHeight = true;
            pbVlg.childForceExpandWidth = true;
            pbVlg.childForceExpandHeight = false;

            _paramsText = WorkbenchUiBuilder.CreateText(_paramsBody.transform, "ParamsSummary", string.Empty, WorkbenchTheme.FontCaption, WorkbenchTheme.TextSecondary);
            var ptLe = _paramsText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            ptLe.minHeight = 36f;

            var pRow1 = WorkbenchUiBuilder.CreateHorizontalRow(_paramsBody.transform, "PRow1", 4f, 26f);
            WorkbenchUiBuilder.CreateButton(pRow1.transform, "BtnGraceMinus", "宽限-1", WorkbenchTheme.ButtonBg, () => AdjustGrace(context, -1), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(pRow1.transform, "BtnGracePlus", "宽限+1", WorkbenchTheme.ButtonBg, () => AdjustGrace(context, 1), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(pRow1.transform, "BtnIntMinus", "间隔-1", WorkbenchTheme.ButtonBg, () => AdjustInterval(context, -1), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(pRow1.transform, "BtnIntPlus", "间隔+1", WorkbenchTheme.ButtonBg, () => AdjustInterval(context, 1), 24f, fontSize: WorkbenchTheme.FontCaption);

            var pRow2 = WorkbenchUiBuilder.CreateHorizontalRow(_paramsBody.transform, "PRow2", 4f, 26f);
            WorkbenchUiBuilder.CreateButton(pRow2.transform, "BtnCoolMinus", "冷却-30", WorkbenchTheme.ButtonBg, () => AdjustCooldown(context, -30), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(pRow2.transform, "BtnCoolPlus", "冷却+30", WorkbenchTheme.ButtonBg, () => AdjustCooldown(context, 30), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(pRow2.transform, "BtnReserveMinus", "繁衍粮-5", WorkbenchTheme.ButtonBg, () => AdjustBirthReserve(context, -5f), 24f, fontSize: WorkbenchTheme.FontCaption);
            WorkbenchUiBuilder.CreateButton(pRow2.transform, "BtnReservePlus", "繁衍粮+5", WorkbenchTheme.ButtonBg, () => AdjustBirthReserve(context, 5f), 24f, fontSize: WorkbenchTheme.FontCaption);

            _paramsBody.SetActive(_paramsExpanded);
            return root;
        }

        public void Refresh(SystemTestWorkbenchContext context)
        {
            if (context.World == null) return;

            if (_selectionInfoText != null)
            {
                string hhDesc = "户：未选中";
                if (context.SelectedHouseholdId > 0 &&
                    context.World.Population.TryGetHousehold(context.SelectedHouseholdId, out var hh) &&
                    hh.IsActive)
                {
                    string houseTxt = hh.HasHouse ? $"房#{hh.HouseId.Value}" : "无房";
                    hhDesc = $"户：「{hh.Name}」({houseTxt} | 储粮 {hh.FoodStored:F1} + 来粮 {hh.TodayIncomingFood:F1} | 断粮 {hh.StarvationDays}天)";
                }

                string resDesc = "人：未选中";
                if (context.SelectedResidentId > 0 &&
                    context.World.Population.TryGetResident(context.SelectedResidentId, out var r) &&
                    r.IsAlive)
                {
                    resDesc = $"人：{r.Name} (#{r.ResidentId} | {r.GetAgeYears(context.World.Population.Rules.DaysPerYear)}岁 {ResidentRulesConfig.GetAgeStageDisplayName(r.AgeStage)} | {ResidentRulesConfig.GetProfessionDisplayName(r.Profession)})";
                }

                _selectionInfoText.text = $"{hhDesc}\n{resDesc}";
            }

            if (_paramsText != null)
            {
                var rules = context.World.Population.Rules;
                _paramsText.text =
                    $"断粮宽限: {rules.StarvationGraceDays}天 | 后续减员间隔: {rules.SubsequentStarvationLossDays}天\n" +
                    $"生育冷却: {rules.BirthCooldownDays}天 | 繁衍储粮门槛: {rules.BirthMinFoodReserve:F0}";
            }
        }

        private static void DeliverToSelected(SystemTestWorkbenchContext context, float amount)
        {
            if (context.World == null || context.SelectedHouseholdId <= 0)
            {
                context.ShowFeedback?.Invoke("请先在右侧选中一户");
                return;
            }

            bool ok = context.World.Population.DeliverFoodToHousehold(context.SelectedHouseholdId, amount);
            context.NotifyMutated(ok ? $"已向户#{context.SelectedHouseholdId}投放 +{amount:F0} 当日口粮" : "投放粮食失败");
        }

        private static void ForceAssignSelected(SystemTestWorkbenchContext context, ProfessionType target)
        {
            if (context.World == null || context.SelectedResidentId <= 0)
            {
                context.ShowFeedback?.Invoke("请先在右侧选中一名居民");
                return;
            }

            var res = context.World.Population.ForceAssignProfession(context.SelectedResidentId, target);
            context.NotifyMutated(res.Message);
        }

        private static void AdjustGrace(SystemTestWorkbenchContext context, int delta)
        {
            if (context.World == null) return;
            context.World.Population.Rules.StarvationGraceDays = Mathf.Max(0, context.World.Population.Rules.StarvationGraceDays + delta);
            context.NotifyMutated();
        }

        private static void AdjustInterval(SystemTestWorkbenchContext context, int delta)
        {
            if (context.World == null) return;
            context.World.Population.Rules.SubsequentStarvationLossDays = Mathf.Max(1, context.World.Population.Rules.SubsequentStarvationLossDays + delta);
            context.NotifyMutated();
        }

        private static void AdjustCooldown(SystemTestWorkbenchContext context, int delta)
        {
            if (context.World == null) return;
            context.World.Population.Rules.BirthCooldownDays = Mathf.Max(30, context.World.Population.Rules.BirthCooldownDays + delta);
            context.NotifyMutated();
        }

        private static void AdjustBirthReserve(SystemTestWorkbenchContext context, float delta)
        {
            if (context.World == null) return;
            context.World.Population.Rules.BirthMinFoodReserve = Mathf.Max(0f, context.World.Population.Rules.BirthMinFoodReserve + delta);
            context.NotifyMutated();
        }
    }
}
