using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MingCounty.Editor
{
    /// <summary>
    /// 工程渲染与基础设置校验工具（不创建多余占位场景，严格遵守单场景管理纪律）：
    /// 负责幂等维护 3D URP 管线资产、VolumeProfile 与 Linear 色彩空间基线。
    /// </summary>
    public static class ProjectSetupTool
    {
        private const string UrpPackagePath = "Packages/com.unity.render-pipelines.universal";
        private const string DefaultPostProcessDataPath = UrpPackagePath + "/Runtime/Data/PostProcessData.asset";

        private const string SettingsDir = "Assets/_Project/Settings";
        private const string RendererAssetPath = SettingsDir + "/URP_UniversalRenderer.asset";
        private const string PipelineAssetPath = SettingsDir + "/URP_PipelineAsset.asset";
        private const string GlobalSettingsAssetPath = SettingsDir + "/UniversalRenderPipelineGlobalSettings.asset";
        private const string VolumeProfilePath = SettingsDir + "/DefaultVolumeProfile.asset";

        [MenuItem("MingCounty/Setup/Verify URP Baseline")]
        public static void RunR0BootstrapMenu()
        {
            RunR0BootstrapInternal();
        }

        /// <summary>
        /// Batchmode 入口：-executeMethod MingCounty.Editor.ProjectSetupTool.RunR0Bootstrap
        /// </summary>
        public static void RunR0Bootstrap()
        {
            try
            {
                RunR0BootstrapInternal();
                Debug.Log("[ProjectSetupTool] URP & single-scene baseline verified successfully.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ProjectSetupTool] Baseline verification failed: {ex}");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
                else
                {
                    throw;
                }
            }
        }

        private static void RunR0BootstrapInternal()
        {
            ConfigurePlayerAndProjectSettings();
            var pipelineAsset = EnsureUrpAssetsAndBindSettings();
            EnsureDefaultVolumeProfile();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            VerifyPersistedState(pipelineAsset);
        }

        private static void ConfigurePlayerAndProjectSettings()
        {
            PlayerSettings.productName = "MingCounty";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            var playerSettingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (playerSettingsAssets != null && playerSettingsAssets.Length > 0)
            {
                var serialized = new SerializedObject(playerSettingsAssets[0]);
                var inputHandlerProp = serialized.FindProperty("activeInputHandler");
                if (inputHandlerProp != null && inputHandlerProp.intValue != 2)
                {
                    inputHandlerProp.intValue = 2;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(playerSettingsAssets[0]);
                }
            }
        }

        private static UniversalRenderPipelineAsset EnsureUrpAssetsAndBindSettings()
        {
            EnsureAssetFolder(SettingsDir);

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererAssetPath);
            }

            var defaultPostProcess = AssetDatabase.LoadAssetAtPath<PostProcessData>(DefaultPostProcessDataPath);
            if (defaultPostProcess == null)
            {
                throw new InvalidOperationException($"Failed to load URP PostProcessData from {DefaultPostProcessDataPath}.");
            }

            rendererData.postProcessData = defaultPostProcess;
            ResourceReloader.ReloadAllNullIn(rendererData, UrpPackagePath);
            EditorUtility.SetDirty(rendererData);

            var pipelineAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipelineAsset == null)
            {
                pipelineAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipelineAsset, PipelineAssetPath);
            }

            ConfigurePipelineQualityDefaults(pipelineAsset, rendererData);

            var existingGlobalSettings = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            if (existingGlobalSettings != null)
            {
                string currentGlobalPath = AssetDatabase.GetAssetPath(existingGlobalSettings);
                if (!string.IsNullOrEmpty(currentGlobalPath) &&
                    currentGlobalPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                    !currentGlobalPath.StartsWith(SettingsDir + "/", StringComparison.OrdinalIgnoreCase))
                {
                    AssetDatabase.MoveAsset(currentGlobalPath, GlobalSettingsAssetPath);
                }
            }

            GraphicsSettings.defaultRenderPipeline = pipelineAsset;
            int originalQuality = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipelineAsset;
            }
            QualitySettings.SetQualityLevel(originalQuality, false);

            AssetDatabase.SaveAssets();
            return pipelineAsset;
        }

        private static void ConfigurePipelineQualityDefaults(
            UniversalRenderPipelineAsset pipelineAsset,
            UniversalRendererData rendererData)
        {
            pipelineAsset.supportsHDR = true;
            pipelineAsset.msaaSampleCount = 4;
            pipelineAsset.supportsCameraDepthTexture = true;
            pipelineAsset.supportsCameraOpaqueTexture = true;
            pipelineAsset.shadowDistance = 120f;
            pipelineAsset.shadowCascadeCount = 4;

            var serialized = new SerializedObject(pipelineAsset);
            var rendererList = serialized.FindProperty("m_RendererDataList");
            if (rendererList != null)
            {
                if (rendererList.arraySize == 0) rendererList.arraySize = 1;
                rendererList.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            }

            SetSerializedBoolIfFound(serialized, "m_MainLightShadowsSupported", true);
            SetSerializedIntIfFound(serialized, "m_MainLightShadowmapResolution", 2048);
            SetSerializedBoolIfFound(serialized, "m_SoftShadowsSupported", true);
            SetSerializedBoolIfFound(serialized, "m_ReflectionProbeBlending", true);
            SetSerializedBoolIfFound(serialized, "m_ReflectionProbeBoxProjection", true);

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipelineAsset);
        }

        private static VolumeProfile EnsureDefaultVolumeProfile()
        {
            EnsureAssetFolder(SettingsDir);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            var tonemapping = EnsureVolumeOverride<Tonemapping>(profile);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;

            var bloom = EnsureVolumeOverride<Bloom>(profile);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.25f;

            var colorAdjustments = EnsureVolumeOverride<ColorAdjustments>(profile);
            colorAdjustments.postExposure.overrideState = true;
            colorAdjustments.postExposure.value = 0.0f;
            colorAdjustments.contrast.overrideState = true;
            colorAdjustments.contrast.value = 6.0f;

            var vignette = EnsureVolumeOverride<Vignette>(profile);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.18f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(VolumeProfilePath);
            return AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        }

        private static T EnsureVolumeOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing) && existing != null) return existing;
            var component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
            return component;
        }

        private static void VerifyPersistedState(UniversalRenderPipelineAsset expectedPipeline)
        {
            var graphicsUrp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (graphicsUrp == null || graphicsUrp != expectedPipeline)
            {
                throw new InvalidOperationException("GraphicsSettings.defaultRenderPipeline mismatch.");
            }

            if (!File.Exists(SandboxSystemTestSceneTool.SystemTestScenePath))
            {
                throw new InvalidOperationException($"Missing active scene: {SandboxSystemTestSceneTool.SystemTestScenePath}");
            }

            Debug.Log($"[ProjectSetupTool] Verified URP='{graphicsUrp.name}', QualityLevels={QualitySettings.names.Length}, ColorSpace={PlayerSettings.colorSpace}.");
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath)) return;
            var segments = assetPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, segments[i]);
                current = next;
            }
        }

        private static void SetSerializedBoolIfFound(SerializedObject so, string propName, bool value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.boolValue = value;
        }

        private static void SetSerializedIntIfFound(SerializedObject so, string propName, int value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }
    }
}
