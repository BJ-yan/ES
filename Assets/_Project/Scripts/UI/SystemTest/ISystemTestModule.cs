using System;
using MingCounty.Core.Simulation;
using UnityEngine;

namespace MingCounty.UI.SystemTest
{
    /// <summary>
    /// 系统测试工作台运行上下文（供各插件化系统测试模块读写当前世界、选中对象与回调）。
    /// </summary>
    public sealed class SystemTestWorkbenchContext
    {
        public CountySimulationWorld World { get; set; }
        public int SelectedHouseholdId { get; set; } = -1;
        public int SelectedResidentId { get; set; } = -1;
        public int SelectedPlotId { get; set; } = -1;
        public bool IsFarmlandBoxBuildActive { get; set; }

        public Action RequestFullRefresh { get; set; }
        public Action<string> ShowFeedback { get; set; }
        public Action RequestToggleFarmlandBoxBuild { get; set; }

        public void NotifyMutated(string feedbackMessage = null)
        {
            if (!string.IsNullOrEmpty(feedbackMessage))
            {
                ShowFeedback?.Invoke(feedbackMessage);
            }

            RequestFullRefresh?.Invoke();
        }
    }

    /// <summary>
    /// 系统测试场景模块统一注册接口（支持 R1 居民/农业/金融及 R2+ 新增/升级系统无耦合挂载）。
    /// </summary>
    public interface ISystemTestModule
    {
        string ModuleId { get; }
        string DisplayName { get; }
        string VersionLabel { get; }
        bool IsOptional { get; }

        bool GetEnabled(CountySimulationWorld world);
        void SetEnabled(CountySimulationWorld world, bool enabled);

        GameObject BuildPanel(Transform parent, SystemTestWorkbenchContext context);
        void Refresh(SystemTestWorkbenchContext context);
    }
}
