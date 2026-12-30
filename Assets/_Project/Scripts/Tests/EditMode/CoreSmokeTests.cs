using System;
using System.IO;
using System.Linq;
using MingCounty.Core;
using NUnit.Framework;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MingCounty.Tests.EditMode
{
    public class CoreSmokeTests
    {
        [Test]
        public void CoreAssembly_HasNoUnityEngineDependency()
        {
            var coreAssembly = typeof(CoreAssemblyInfo).Assembly;
            var referencedNames = coreAssembly
                .GetReferencedAssemblies()
                .Select(a => a.Name)
                .ToArray();

            Assert.That(coreAssembly.GetName().Name, Is.EqualTo(CoreAssemblyInfo.AssemblyName));
            Assert.That(
                referencedNames.Any(n => n.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) ||
                                         n.StartsWith("UnityEditor", StringComparison.OrdinalIgnoreCase)),
                Is.False,
                "MingCounty.Core must remain pure C# without UnityEngine/UnityEditor references.");
        }

        [Test]
        public void CoreAssembly_DeterministicRng_ProducesReproducibleSequence()
        {
            const ulong seed = 13680101UL;
            var rngA = new DeterministicRng(seed);
            var rngB = new DeterministicRng(seed);

            for (int i = 0; i < 32; i++)
            {
                int a = rngA.NextInt(0, 10000);
                int b = rngB.NextInt(0, 10000);
                Assert.That(a, Is.EqualTo(b), $"Mismatch at step {i}");
                Assert.That(a, Is.InRange(0, 9999));
            }
        }

        [Test]
        public void ProjectSettings_UsesUniversalRenderPipeline_OnGraphicsAndAllQualityLevels()
        {
            var graphicsUrp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            Assert.That(graphicsUrp, Is.Not.Null, "GraphicsSettings.defaultRenderPipeline must be a UniversalRenderPipelineAsset.");

            var serializedPipeline = new SerializedObject(graphicsUrp);
            var rendererListProp = serializedPipeline.FindProperty("m_RendererDataList");
            Assert.That(rendererListProp, Is.Not.Null);
            Assert.That(rendererListProp.arraySize, Is.GreaterThan(0));

            var defaultRenderer = rendererListProp.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData;
            Assert.That(defaultRenderer, Is.Not.Null, "Default renderer must be UniversalRendererData (3D URP).");
            Assert.That(defaultRenderer.postProcessData, Is.Not.Null, "UniversalRendererData must reference valid PostProcessData.");

            int qualityCount = QualitySettings.names.Length;
            Assert.That(qualityCount, Is.GreaterThan(0));
            for (int i = 0; i < qualityCount; i++)
            {
                var qualityAsset = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                Assert.That(qualityAsset, Is.Not.Null, $"Quality level '{QualitySettings.names[i]}' must assign a URP asset.");
            }

            Assert.That(PlayerSettings.colorSpace, Is.EqualTo(ColorSpace.Linear), "3D URP realistic lighting expects Linear color space.");
        }

        [Test]
        public void ProjectAssets_DefaultVolumeProfile_HasPersistedOverrides()
        {
            const string profilePath = "Assets/_Project/Settings/DefaultVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            Assert.That(profile, Is.Not.Null, $"Missing VolumeProfile at {profilePath}.");
            Assert.That(profile.components.Any(c => c == null), Is.False, "VolumeProfile must not contain null override references.");

            Assert.That(profile.TryGet<Tonemapping>(out var tonemapping) && tonemapping != null, Is.True);
            Assert.That(profile.TryGet<Bloom>(out var bloom) && bloom != null, Is.True);
            Assert.That(profile.TryGet<ColorAdjustments>(out var colorAdjustments) && colorAdjustments != null, Is.True);
            Assert.That(profile.TryGet<Vignette>(out var vignette) && vignette != null, Is.True);
        }

        [Test]
        public void ProjectScenes_AllExpectedScenesExist_AndBuildSettingsAreConfigured()
        {
            string[] expectedScenePaths =
            {
                "Assets/_Project/Scenes/Bootstrap.unity",
                "Assets/_Project/Scenes/MainMenu.unity",
                "Assets/_Project/Scenes/CountyGameplay.unity",
                "Assets/_Project/Scenes/Sandbox_ArtTest.unity"
            };

            foreach (var path in expectedScenePaths)
            {
                Assert.That(File.Exists(path), Is.True, $"Missing scene file: {path}");
                var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                Assert.That(sceneAsset, Is.Not.Null, $"Failed to load SceneAsset: {path}");
            }

            var enabledBuildScenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            Assert.That(enabledBuildScenes, Is.EqualTo(new[]
            {
                "Assets/_Project/Scenes/Bootstrap.unity",
                "Assets/_Project/Scenes/MainMenu.unity",
                "Assets/_Project/Scenes/CountyGameplay.unity"
            }));
        }

        [Test]
        public void ProjectTechStack_PcUguiConfigsAndAiNavigation_AreConfigured()
        {
            Assert.That(PlayerSettings.defaultScreenWidth, Is.EqualTo(1920));
            Assert.That(PlayerSettings.defaultScreenHeight, Is.EqualTo(1080));

            Assert.That(typeof(NavMeshSurface).Assembly.GetName().Name, Is.EqualTo("Unity.AI.Navigation"));
            Assert.That(typeof(CanvasScaler).Assembly.GetName().Name, Is.EqualTo("UnityEngine.UI"));
            Assert.That(typeof(TMP_Text).Assembly.GetName().Name, Is.EqualTo("Unity.TextMeshPro"));

            string gameplayAsmdef = File.ReadAllText("Assets/_Project/Scripts/Gameplay/MingCounty.Gameplay.asmdef");
            Assert.That(gameplayAsmdef, Does.Contain("\"Unity.AI.Navigation\""));

            string uiAsmdef = File.ReadAllText("Assets/_Project/Scripts/UI/MingCounty.UI.asmdef");
            Assert.That(uiAsmdef, Does.Contain("\"UnityEngine.UI\""));
            Assert.That(uiAsmdef, Does.Contain("\"Unity.TextMeshPro\""));

            Assert.That(AssetDatabase.IsValidFolder("Assets/_Project/Configs/Csv"), Is.True, "Missing Assets/_Project/Configs/Csv folder.");
            Assert.That(AssetDatabase.IsValidFolder("Assets/_Project/Configs/Json"), Is.True, "Missing Assets/_Project/Configs/Json folder.");
        }
    }
}
