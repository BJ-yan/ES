using System.Text.RegularExpressions;
using MingCounty.Core.Grid;
using MingCounty.Core.Population;
using MingCounty.Data.Assets;
using MingCounty.Data.Configs;
using MingCounty.Gameplay.CameraControl;
using MingCounty.Gameplay.SceneLoader;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MingCounty.Tests.EditMode
{
    /// <summary>
    /// R1-M1（AC-11）JSON 数据驱动场景加载、资源清单完整性、缺失 Prefab 白盒 Fallback 兜底与动态同步测试。
    /// </summary>
    public class R1SceneLoaderAndManifestTests
    {
        [Test]
        public void AssetManifest_AndAllFourPresets_AreValidAndAllPrefabKeysRegistered()
        {
            var registry = AssetManifestRegistry.LoadFromAssetPath();
            Assert.That(registry.Entries.Count, Is.EqualTo(20), "asset_manifest_r1.json 应包含 12 个 P0 3D 资产 + 8 个 P1 图标");
            foreach (var entry in registry.Entries.Values)
            {
                Assert.That(string.IsNullOrEmpty(entry.renderMode), Is.False, $"v1.2 清单条目缺少 renderMode：{entry.assetKey}");
            }

            string[] presetPaths =
            {
                "Assets/_Project/Configs/Json/scene_system_test_default.json",
                "Assets/_Project/Configs/Json/scene_preset_b_birth_test.json",
                "Assets/_Project/Configs/Json/scene_preset_c_empty_world.json",
                "Assets/_Project/Configs/Json/scene_preset_d_agri_finance.json"
            };

            foreach (string path in presetPaths)
            {
                var config = JsonConfigLoader.LoadFromAssetPathOrDefault<SceneConfigData>(path, out bool loaded);
                Assert.That(loaded, Is.True, $"未能从磁盘读取预设 JSON：{path}");
                Assert.That(registry.TryGetEntry(config.terrain.groundPrefabKey, out _), Is.True, $"未注册地面键：{config.terrain.groundPrefabKey}");

                foreach (var prop in config.terrain.staticProps)
                {
                    Assert.That(registry.TryGetEntry(prop.prefabKey, out _), Is.True, $"未注册静态环境键：{prop.prefabKey}");
                }

                foreach (var house in config.houses)
                {
                    Assert.That(registry.TryGetEntry(house.prefabKey, out _), Is.True, $"未注册房屋键：{house.prefabKey}");
                }

                foreach (var plot in config.agriculture.plots)
                {
                    Assert.That(registry.TryGetEntry(plot.ResolvePrefabKey(), out _), Is.True, $"未注册农田键：{plot.ResolvePrefabKey()}");
                }

                foreach (var hh in config.households)
                {
                    foreach (var m in hh.members)
                    {
                        Assert.That(registry.TryGetEntry(m.prefabKey, out _), Is.True, $"未注册居民键：{m.prefabKey}");
                    }
                }
            }
        }

        [Test]
        public void AC11_DefaultSceneLoadsCoreAndVisuals_AndSyncsDynamicChanges()
        {
            var rootGo = new GameObject("TestWorldRoot");
            var camGo = new GameObject("TestCam");
            try
            {
                camGo.AddComponent<UnityEngine.Camera>();
                var camCtrl = camGo.AddComponent<IsometricCameraController>();

                var loader = new SandboxSceneLoader();
                var session = loader.LoadFromAssetPaths(
                    SandboxSceneLoader.DefaultSceneAssetPath,
                    rootGo.transform,
                    camCtrl);

                Assert.That(session, Is.Not.Null);
                Assert.That(session.World.Finance.CountyBalance, Is.EqualTo(500f).Within(0.01f));
                Assert.That(session.World.Population.Houses.Count, Is.EqualTo(3));
                Assert.That(session.World.Population.Households.Count, Is.EqualTo(3));
                Assert.That(session.World.Population.GetSummary().TotalPopulation, Is.EqualTo(8));
                Assert.That(session.World.Agriculture.Plots.Count, Is.EqualTo(1));

                // 3D 对象与双向映射表校验
                Assert.That(session.ViewSync.HouseObjects.Count, Is.EqualTo(3));
                Assert.That(session.ViewSync.PlotObjects.Count, Is.EqualTo(1));
                Assert.That(session.ViewSync.ResidentObjects.Count, Is.EqualTo(8));
                Assert.That(session.WhiteboxFactory.FallbackSpawnCount + session.WhiteboxFactory.PrefabSpawnCount, Is.GreaterThan(0));

                // D-10：若走白盒地面兜底，验证材质无烘焙网格死线
                var groundRoot = session.EnvironmentRoot.transform.Find("Ground_Jiangnan");
                Assert.That(groundRoot, Is.Not.Null);
                var groundTag = groundRoot.GetComponent<SceneEntityTag>();
                if (groundTag != null && groundTag.IsFallbackVisual)
                {
                    var groundMesh = groundRoot.Find("Fallback_Plane")?.GetComponent<MeshRenderer>();
                    Assert.That(groundMesh, Is.Not.Null);
                    Assert.That(groundMesh.sharedMaterial.mainTexture, Is.Null, "D-10：地面白盒材质不得画死网格线贴图");
                }

                // 验证默认场景中 2×2 农田（4 格）及底面中心坐标 (-10, 0, -10) 与 3 阶段生长切换（兼容正式 HD-2D Prefab 与白盒 Fallback）
                Assert.That(session.World.Agriculture.Plots[1].WidthCells, Is.EqualTo(2));
                Assert.That(session.World.Agriculture.Plots[1].HeightCells, Is.EqualTo(2));
                Assert.That(session.World.Agriculture.Plots[1].MaxWorkers, Is.EqualTo(4));
                Assert.That(session.ViewSync.HouseObjects[1].transform.position.y, Is.EqualTo(0f).Within(0.001f));
                Assert.That(session.ViewSync.PlotObjects[1].transform.position.x, Is.EqualTo(-10f).Within(0.001f));
                Assert.That(session.ViewSync.PlotObjects[1].transform.position.z, Is.EqualTo(-10f).Within(0.001f));

                var plot1Go = session.ViewSync.PlotObjects[1];
                var firstTile = plot1Go.transform.Find("Tile_0_0") ?? plot1Go.transform.Find("Cell_0_0");
                Assert.That(firstTile, Is.Not.Null, "2×2 农田应包含模块化平铺单元 Tile_0_0 或 Cell_0_0");

                // 推进 15 天进入 Stage_02_Growing，推进到第 25 天进入 Stage_03_Harvest
                session.World.AdvanceDays(15);
                Assert.That(firstTile.Find("Stage_02_Growing").gameObject.activeSelf, Is.True);
                session.World.AdvanceDays(10);
                Assert.That(firstTile.Find("Stage_03_Harvest").gameObject.activeSelf, Is.True);

                // 验证动态创建 3×2 农田 -> 扣 120 钱并生成 6 个子单位格模块
                var fp = new GridFootprint(3, -3, 3, 2);
                var newPlot = session.World.Agriculture.TryBuildFarmland(3, 2, explicitFootprint: fp, currentDay: 1, chargeFinance: true);
                Assert.That(newPlot, Is.Not.Null);
                Assert.That(session.ViewSync.PlotObjects.TryGetValue(newPlot.PlotId, out var plotGo), Is.True);
                var newPlotTag = plotGo.GetComponent<SceneEntityTag>();
                int expectedChildren = newPlotTag.IsFallbackVisual ? 7 : 6;
                Assert.That(plotGo.transform.childCount, Is.EqualTo(expectedChildren));

                // 验证强制改职自动切换居民视觉键
                var assignRes = session.World.Population.ForceAssignProfession(102, ProfessionType.Bailiff);
                Assert.That(assignRes.IsSuccess, Is.True);
                var updatedTag = session.ViewSync.ResidentObjects[102].GetComponent<SceneEntityTag>();
                Assert.That(updatedTag.AssetKey, Is.EqualTo("unit_resident_bailiff"));

                // 验证拆除农田同步销毁 3D 对象
                Assert.That(session.World.Agriculture.RemoveFarmland(newPlot.PlotId), Is.True);
                Assert.That(session.ViewSync.PlotObjects.ContainsKey(newPlot.PlotId), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(rootGo);
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void AC11_MissingPrefabFallback_SpawnsCleanWhiteboxWithWarningAndNoThrow()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"\[FallbackWhiteboxFactory\] Prefab missing"));

            var rootGo = new GameObject("FallbackOnlyRoot");
            try
            {
                var manifestData = JsonConfigLoader.LoadFromAssetPathOrDefault<AssetManifestData>(
                    AssetManifestRegistry.DefaultManifestAssetPath, out _);
                var sceneData = JsonConfigLoader.LoadFromAssetPathOrDefault<SceneConfigData>(
                    SandboxSceneLoader.DefaultSceneAssetPath, out _);

                // 强制模拟所有 Prefab 缺失，确保持久守卫 Fallback 白盒回退与 D-10 洁净地表
                var emptyRegistry = new AssetManifestRegistry(manifestData, customPrefabLoader: _ => null);
                var loader = new SandboxSceneLoader();
                var session = loader.LoadScene(sceneData, emptyRegistry, rootGo.transform);

                Assert.That(session.WhiteboxFactory.PrefabSpawnCount, Is.EqualTo(0));
                Assert.That(session.WhiteboxFactory.FallbackSpawnCount, Is.GreaterThan(0));
                var groundMesh = session.EnvironmentRoot.transform.Find("Ground_Jiangnan/Fallback_Plane")?.GetComponent<MeshRenderer>();
                Assert.That(groundMesh, Is.Not.Null);
                Assert.That(groundMesh.sharedMaterial.mainTexture, Is.Null, "D-10：白盒回退地面不得画死网格线");
            }
            finally
            {
                Object.DestroyImmediate(rootGo);
            }
        }
    }
}
