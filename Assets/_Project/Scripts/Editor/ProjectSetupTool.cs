using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MingCounty.Editor
{
    /// <summary>
    /// R0 工程基线构建与修复工具：
    /// 负责幂等生成 3D URP 管线资产、VolumeProfile、参考材质、四个标准场景及 BuildSettings 登记。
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

        private const string MaterialsDir = "Assets/_Project/Art/Materials";
        private const string RefGroundMatPath = MaterialsDir + "/M_Ref_Ground.mat";
        private const string RefArchitectureMatPath = MaterialsDir + "/M_Ref_Architecture.mat";
        private const string RefAccentMatPath = MaterialsDir + "/M_Ref_Accent.mat";

        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string BootstrapScenePath = ScenesDir + "/Bootstrap.unity";
        private const string MainMenuScenePath = ScenesDir + "/MainMenu.unity";
        private const string CountyGameplayScenePath = ScenesDir + "/CountyGameplay.unity";
        private const string SandboxArtTestScenePath = ScenesDir + "/Sandbox_ArtTest.unity";

        [MenuItem("MingCounty/Setup/Run R0 Project Bootstrap")]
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
                Debug.Log("[ProjectSetupTool] R0 bootstrap completed successfully.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ProjectSetupTool] R0 bootstrap failed: {ex}");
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
            // 1. 基础项目配置：线性色彩空间、产品标识与双输入后端兼容
            ConfigurePlayerAndProjectSettings();

            // 2. 创建并绑定 3D URP 管线资产、全局设置与所有画质档位
            var pipelineAsset = EnsureUrpAssetsAndBindSettings();

            // 3. 创建持久化后处理 VolumeProfile
            var volumeProfile = EnsureDefaultVolumeProfile();

            // 4. 创建 URP Lit 白盒参考材质，避免使用 Built-in Standard 材质
            var groundMat = EnsureUrpLitMaterial(RefGroundMatPath, new Color(0.45f, 0.48f, 0.40f, 1f), 0.15f);
            var archMat = EnsureUrpLitMaterial(RefArchitectureMatPath, new Color(0.56f, 0.57f, 0.55f, 1f), 0.25f);
            var accentMat = EnsureUrpLitMaterial(RefAccentMatPath, new Color(0.58f, 0.18f, 0.15f, 1f), 0.35f);

            // 5. 通过 Unity Editor API 生成四个标准场景并登记 Build Settings
            CreateBootstrapScene();
            CreateMainMenuScene(volumeProfile);
            CreateCountyGameplayScene(volumeProfile, groundMat);
            CreateSandboxArtTestScene(volumeProfile, groundMat, archMat, accentMat);
            ConfigureBuildSettings();

            // 6. 落盘并回读校验，确保保存后的工程状态无缺失引用
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            VerifyPersistedState(pipelineAsset);
        }

        private static void ConfigurePlayerAndProjectSettings()
        {
            PlayerSettings.productName = "MingCounty";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // 将 activeInputHandler 设为 2 (Both)，兼容新 Input System 与常规编辑器/UI 过渡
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

            // 创建或加载 3D UniversalRendererData 并绑定默认 PostProcessData 与内置资源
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

            // 创建或加载 UniversalRenderPipelineAsset
            var pipelineAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipelineAsset == null)
            {
                pipelineAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipelineAsset, PipelineAssetPath);
            }

            ConfigurePipelineQualityDefaults(pipelineAsset, rendererData);

            // 若 URP 已自动生成 GlobalSettings 且位于 Assets 根目录，则规整迁移到 Assets/_Project/Settings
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

            // 绑定 GraphicsSettings 及全部 QualitySettings 画质档位
            GraphicsSettings.defaultRenderPipeline = pipelineAsset;
            int originalQuality = QualitySettings.GetQualityLevel();
            int qualityCount = QualitySettings.names.Length;
            for (int i = 0; i < qualityCount; i++)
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
                if (rendererList.arraySize == 0)
                {
                    rendererList.arraySize = 1;
                }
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

            var reloaded = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (reloaded == null || reloaded.components.Count < 4 || reloaded.components.Any(c => c == null))
            {
                throw new InvalidOperationException("DefaultVolumeProfile failed persistence verification.");
            }

            return reloaded;
        }

        private static T EnsureVolumeOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing) && existing != null)
            {
                return existing;
            }

            var component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
            return component;
        }

        private static Material EnsureUrpLitMaterial(string assetPath, Color baseColor, float smoothness)
        {
            EnsureAssetFolder(Path.GetDirectoryName(assetPath)?.Replace("\\", "/"));

            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Cannot find shader 'Universal Render Pipeline/Lit'.");
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateBootstrapScene()
        {
            EnsureAssetFolder(ScenesDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 启动场景仅保留纯色主相机与系统启动根节点
            var camObj = CreateUrpCamera("Main Camera", new Vector3(0f, 0f, -10f), Quaternion.identity, 60f, false);
            var cam = camObj.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.08f, 0.09f, 1f);

            var systemRoot = new GameObject("--- System ---");
            var bootstrapRoot = new GameObject("BootstrapRoot");
            bootstrapRoot.transform.SetParent(systemRoot.transform, false);

            SaveSceneStrict(scene, BootstrapScenePath);
        }

        private static void CreateMainMenuScene(VolumeProfile volumeProfile)
        {
            EnsureAssetFolder(ScenesDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightingRoot = new GameObject("--- Lighting ---");
            var sun = CreateDirectionalLight("Directional Light", new Vector3(42f, -30f, 0f), new Color(1.0f, 0.95f, 0.88f), 1.15f);
            sun.transform.SetParent(lightingRoot.transform, false);
            var volume = CreateGlobalVolume("Global Volume", volumeProfile);
            volume.transform.SetParent(lightingRoot.transform, false);

            var cameraRoot = new GameObject("--- Camera ---");
            var cam = CreateUrpCamera("Main Camera", new Vector3(0f, 12f, -20f), Quaternion.Euler(22f, 0f, 0f), 40f, true);
            cam.transform.SetParent(cameraRoot.transform, false);

            var uiRoot = new GameObject("--- UI ---");
            var menuRoot = new GameObject("MainMenuRoot");
            menuRoot.transform.SetParent(uiRoot.transform, false);

            ConfigureSceneAmbientLighting();
            SaveSceneStrict(scene, MainMenuScenePath);
        }

        private static void CreateCountyGameplayScene(VolumeProfile volumeProfile, Material groundMat)
        {
            EnsureAssetFolder(ScenesDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 光照与后处理
            var lightingRoot = new GameObject("--- Lighting ---");
            var sun = CreateDirectionalLight("Sun_DirectionalLight", new Vector3(50f, -35f, 0f), new Color(1.0f, 0.95f, 0.86f), 1.25f);
            sun.transform.SetParent(lightingRoot.transform, false);
            var volume = CreateGlobalVolume("Global Volume", volumeProfile);
            volume.transform.SetParent(lightingRoot.transform, false);

            // 2.5D 斜俯视参考主相机（参考《海岛大亨》《文明》俯视角与低畸变 FOV）
            var cameraRoot = new GameObject("--- Camera ---");
            var cam = CreateUrpCamera("Main Camera", new Vector3(0f, 32f, -32f), Quaternion.Euler(45f, 0f, 0f), 35f, true);
            cam.transform.SetParent(cameraRoot.transform, false);

            // 环境与白盒参考地面
            var envRoot = new GameObject("--- Environment ---");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_ReferencePlane";
            ground.transform.SetParent(envRoot.transform, false);
            ground.transform.localScale = new Vector3(8f, 1f, 8f); // 80m x 80m
            AssignMaterial(ground, groundMat);

            // 玩法/UI/系统层级占位节点
            var gameplayRoot = new GameObject("--- Gameplay ---");
            new GameObject("PlotsRoot").transform.SetParent(gameplayRoot.transform, false);
            new GameObject("BuildingsRoot").transform.SetParent(gameplayRoot.transform, false);
            new GameObject("UnitsRoot").transform.SetParent(gameplayRoot.transform, false);

            new GameObject("--- UI ---");
            new GameObject("--- System ---");

            ConfigureSceneAmbientLighting();
            SaveSceneStrict(scene, CountyGameplayScenePath);
        }

        private static void CreateSandboxArtTestScene(
            VolumeProfile volumeProfile,
            Material groundMat,
            Material archMat,
            Material accentMat)
        {
            EnsureAssetFolder(ScenesDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 光照与后处理（与主玩法场景保持一致，确保美术联调光影基线对齐）
            var lightingRoot = new GameObject("--- Lighting ---");
            var sun = CreateDirectionalLight("Sun_DirectionalLight", new Vector3(50f, -35f, 0f), new Color(1.0f, 0.95f, 0.86f), 1.25f);
            sun.transform.SetParent(lightingRoot.transform, false);
            var volume = CreateGlobalVolume("Global Volume", volumeProfile);
            volume.transform.SetParent(lightingRoot.transform, false);

            var cameraRoot = new GameObject("--- Camera ---");
            var cam = CreateUrpCamera("Main Camera", new Vector3(0f, 24f, -24f), Quaternion.Euler(45f, 0f, 0f), 35f, true);
            cam.transform.SetParent(cameraRoot.transform, false);

            // 白盒地坪与建筑/人高比例参照物
            var stageRoot = new GameObject("--- ArtTestStage ---");

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Stage_Ground_40x40m";
            ground.transform.SetParent(stageRoot.transform, false);
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
            AssignMaterial(ground, groundMat);

            var hallRef = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hallRef.name = "ScaleRef_YamenHall_8x5x6m";
            hallRef.transform.SetParent(stageRoot.transform, false);
            hallRef.transform.position = new Vector3(0f, 2.5f, 4f);
            hallRef.transform.localScale = new Vector3(8f, 5f, 6f);
            AssignMaterial(hallRef, archMat);

            var plotRef = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plotRef.name = "ScaleRef_PlotPad_4x0.2x4m";
            plotRef.transform.SetParent(stageRoot.transform, false);
            plotRef.transform.position = new Vector3(-7f, 0.1f, -2f);
            plotRef.transform.localScale = new Vector3(4f, 0.2f, 4f);
            AssignMaterial(plotRef, archMat);

            var humanRef = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            humanRef.name = "ScaleRef_Human_1.75m";
            humanRef.transform.SetParent(stageRoot.transform, false);
            humanRef.transform.position = new Vector3(3f, 0.875f, -2f);
            humanRef.transform.localScale = new Vector3(0.55f, 0.875f, 0.55f);
            AssignMaterial(humanRef, accentMat);

            ConfigureSceneAmbientLighting();
            SaveSceneStrict(scene, SandboxArtTestScenePath);
        }

        private static GameObject CreateUrpCamera(
            string objectName,
            Vector3 position,
            Quaternion rotation,
            float fieldOfView,
            bool enablePostProcessing)
        {
            var camObj = new GameObject(objectName);
            camObj.tag = "MainCamera";
            camObj.transform.position = position;
            camObj.transform.rotation = rotation;

            var cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 500f;

            camObj.AddComponent<AudioListener>();

            var urpCamData = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = enablePostProcessing;
            urpCamData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            return camObj;
        }

        private static GameObject CreateDirectionalLight(string objectName, Vector3 eulerAngles, Color color, float intensity)
        {
            var lightObj = new GameObject(objectName);
            lightObj.transform.rotation = Quaternion.Euler(eulerAngles);

            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.82f;

            lightObj.AddComponent<UniversalAdditionalLightData>();
            return lightObj;
        }

        private static GameObject CreateGlobalVolume(string objectName, VolumeProfile profile)
        {
            var volumeObj = new GameObject(objectName);
            var volume = volumeObj.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            return volumeObj;
        }

        private static void ConfigureSceneAmbientLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.66f, 0.78f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.45f, 0.42f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.19f, 1f);
        }

        private static void AssignMaterial(GameObject target, Material mat)
        {
            var renderer = target.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
            }
        }

        private static void SaveSceneStrict(Scene scene, string scenePath)
        {
            if (!EditorSceneManager.SaveScene(scene, scenePath))
            {
                throw new InvalidOperationException($"Failed to save scene at {scenePath}.");
            }
        }

        private static void ConfigureBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(BootstrapScenePath, true),
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(CountyGameplayScenePath, true),
                new EditorBuildSettingsScene(SandboxArtTestScenePath, false)
            };

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void VerifyPersistedState(UniversalRenderPipelineAsset expectedPipeline)
        {
            var graphicsUrp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (graphicsUrp == null || graphicsUrp != expectedPipeline)
            {
                throw new InvalidOperationException("GraphicsSettings.defaultRenderPipeline was not persisted to expected URP asset.");
            }

            var serializedPipeline = new SerializedObject(graphicsUrp);
            var rendererListProp = serializedPipeline.FindProperty("m_RendererDataList");
            if (rendererListProp == null || rendererListProp.arraySize == 0)
            {
                throw new InvalidOperationException("URP asset has no m_RendererDataList configured.");
            }

            var renderer = rendererListProp.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData;
            if (renderer == null || renderer.postProcessData == null)
            {
                throw new InvalidOperationException("URP UniversalRendererData or PostProcessData is null.");
            }

            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                var qAsset = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                if (qAsset == null)
                {
                    throw new InvalidOperationException($"Quality level '{QualitySettings.names[i]}' has no URP asset assigned.");
                }
            }

            string[] requiredScenes = { BootstrapScenePath, MainMenuScenePath, CountyGameplayScenePath, SandboxArtTestScenePath };
            foreach (var scenePath in requiredScenes)
            {
                if (!File.Exists(scenePath))
                {
                    throw new InvalidOperationException($"Expected scene file does not exist: {scenePath}");
                }
            }

            Debug.Log($"[ProjectSetupTool] Verified URP='{graphicsUrp.name}', QualityLevels={QualitySettings.names.Length}, Scenes={requiredScenes.Length}, ColorSpace={PlayerSettings.colorSpace}.");
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            var segments = assetPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }
                current = next;
            }
        }

        private static void SetSerializedBoolIfFound(SerializedObject so, string propName, bool value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.boolValue = value;
            }
        }

        private static void SetSerializedIntIfFound(SerializedObject so, string propName, int value)
        {
            var prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.intValue = value;
            }
        }
    }
}
