using System.Collections;
using MingCounty.Bootstrap;
using MingCounty.Core.Grid;
using MingCounty.Gameplay.CameraControl;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace MingCounty.Tests.PlayMode
{
    /// <summary>
    /// R1 PlayMode 运行时验收测试（覆盖 AC-10 镜头与 UI 尺寸/单 EventSystem/防穿透、AC-11 JSON 加载与 Fallback、AC-12 框选建造状态机）。
    /// </summary>
    public class SandboxSystemTestPlayModeTests
    {
        [UnityTest]
        public IEnumerator WorkbenchRuntime_LoadsDefaultJson_BuildsValidUi_AndVerifiesCameraAndBuildMode()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<UnityEngine.Camera>();
            camGo.AddComponent<IsometricCameraController>();

            var bootGo = new GameObject("SandboxBootstrapTest");
            var bootstrapper = bootGo.AddComponent<SandboxSystemTestBootstrapper>();

            yield return null; // 触发 Start() 自动加载 scene_system_test_default.json 并搭建 uGUI 工作台
            Canvas.ForceUpdateCanvases();
            yield return null;

            try
            {
                // 1. 验证 AC-11 JSON 加载与 Core 状态初始化
                var session = bootstrapper.CurrentSession;
                Assert.That(session, Is.Not.Null);
                Assert.That(session.World.Population.GetSummary().TotalPopulation, Is.EqualTo(8));
                Assert.That(session.World.Agriculture.Plots.Count, Is.EqualTo(1));
                Assert.That(session.World.Agriculture.Plots[1].WidthCells, Is.EqualTo(2));
                Assert.That(session.World.Agriculture.Plots[1].HeightCells, Is.EqualTo(2));
                Assert.That(session.ViewSync.HouseObjects.Count, Is.EqualTo(3));
                Assert.That(session.ViewSync.PlotObjects.Count, Is.EqualTo(1));
                Assert.That(session.ViewSync.ResidentObjects.Count, Is.EqualTo(8));

                // 2. 验证 uGUI 布局（遵循 ugui-skill Checks：单一 EventSystem，各主面板 rect.size > 0）
                var eventSystems = Object.FindObjectsOfType<EventSystem>();
                Assert.That(eventSystems.Length, Is.EqualTo(1), "场景必须且仅有一个 EventSystem");

                var ui = bootstrapper.WorkbenchUi;
                Assert.That(ui.TopBarRect.rect.width, Is.GreaterThan(0f));
                Assert.That(ui.TopBarRect.rect.height, Is.GreaterThan(0f));
                Assert.That(ui.LeftPanelRect.rect.width, Is.GreaterThan(0f));
                Assert.That(ui.RightPanelRect.rect.width, Is.GreaterThan(0f));

                // 3. 验证 AC-10 镜头默认锁朝向（HD-2D v1.3.2）、UI 防穿透、边界限位、复位与左右面板折叠
                var camCtrl = bootstrapper.CameraController;
                Assert.That(camCtrl.AllowYawRotation, Is.False, "HD-2D 默认应锁定 45° 最佳朝向");
                Assert.That(camCtrl.ApplyYawDelta(45f), Is.False);
                camCtrl.PointerOverUiOverride = () => true;
                float distBefore = camCtrl.TargetDistance;
                Assert.That(camCtrl.ApplyZoomInput(2f), Is.False);
                Assert.That(camCtrl.TargetDistance, Is.EqualTo(distBefore).Within(0.01f));

                camCtrl.PointerOverUiOverride = () => false;
                Assert.That(camCtrl.ApplyZoomInput(2f), Is.True);
                camCtrl.ApplyPanInput(1f, 0f, 10f);
                Assert.That(camCtrl.TargetFocus.x, Is.LessThanOrEqualTo(camCtrl.BoundsMax.x));

                ui.SetLeftPanelCollapsed(true);
                ui.SetRightPanelCollapsed(true);
                Assert.That(ui.LeftPanelRect.gameObject.activeSelf, Is.False);
                Assert.That(ui.RightPanelRect.gameObject.activeSelf, Is.False);
                ui.SetLeftPanelCollapsed(false);
                ui.SetRightPanelCollapsed(false);

                // 4. 验证 AC-12 框选建造态切换、D-10 逻辑网格动态显隐与 M×N 校验
                var boxSel = bootstrapper.GridBoxSelection;
                var gridOverlay = bootstrapper.UnitGridOverlay;
                Assert.That(gridOverlay.IsOverlayVisible, Is.False, "D-10：常规视图下逻辑网格必须默认隐藏，保持地表纯净");

                boxSel.EnterFarmlandBuildMode();
                Assert.That(boxSel.IsBuildModeActive, Is.True);
                Assert.That(ui.Context.IsFarmlandBoxBuildActive, Is.True);
                Assert.That(gridOverlay.IsOverlayVisible, Is.True, "D-10：进入框选建造态后逻辑网格应自动亮起");

                var valid3x2 = session.World.Agriculture.ValidateBuildFarmland(new GridFootprint(3, -3, 3, 2), checkFinance: true);
                Assert.That(valid3x2.IsValid, Is.True);
                Assert.That(valid3x2.BuildCostCoin, Is.EqualTo(120f).Within(0.01f));

                boxSel.ExitBuildMode();
                Assert.That(boxSel.IsBuildModeActive, Is.False);
                Assert.That(gridOverlay.IsOverlayVisible, Is.False, "D-10：退出建造态后逻辑网格应自动隐藏");

                // 验证顶部「调试格网」显式开关
                ui.SetDebugGridEnabled(true);
                Assert.That(gridOverlay.IsOverlayVisible, Is.True);
                ui.SetDebugGridEnabled(false);
                Assert.That(gridOverlay.IsOverlayVisible, Is.False);

                // 5. 验证时间轴步进 +30 天后 UI 与 3D 农田同步无错
                session.World.AdvanceDays(30);
                ui.RefreshAll();
                Assert.That(session.World.Clock.TotalDaysElapsed, Is.EqualTo(30));
                Assert.That(session.World.Finance.CountyBalance, Is.EqualTo(518f).Within(0.01f)); // 500 + 1 农 60*0.3=18
            }
            finally
            {
                if (bootstrapper.WorkbenchUi != null && bootstrapper.WorkbenchUi.RootCanvas != null)
                {
                    Object.Destroy(bootstrapper.WorkbenchUi.RootCanvas.gameObject);
                }
                var es = Object.FindObjectOfType<EventSystem>();
                if (es != null) Object.Destroy(es.gameObject);
                var wr = GameObject.Find("--- WorldRoot ---");
                if (wr != null) Object.Destroy(wr);
                Object.Destroy(bootGo);
                Object.Destroy(camGo);
            }
        }
    }
}
