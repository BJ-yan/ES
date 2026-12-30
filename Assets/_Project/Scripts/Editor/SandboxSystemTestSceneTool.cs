using System;
using System.Collections.Generic;
using System.Linq;
using MingCounty.Bootstrap;
using MingCounty.Gameplay.Building;
using MingCounty.Gameplay.CameraControl;
using MingCounty.UI.SystemTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MingCounty.Editor
{
    /// <summary>
    /// R1 系统测试场景构建与资产刷新工具：
    /// 幂等生成 Assets/_Project/Scenes/Sandbox_SystemTest.unity（不进正式出包，仅开发验收），
    /// 并刷新导入所有 JSON 配置生成标准 .meta 文件。
    /// </summary>
    public static class SandboxSystemTestSceneTool
    {
        public const string SystemTestScenePath = "Assets/_Project/Scenes/Sandbox_SystemTest.unity";
        private const string DefaultVolumeProfilePath = "Assets/_Project/Settings/DefaultVolumeProfile.asset";

        [MenuItem("MingCounty/Setup/Build SystemTest Scene")]
        public static void BuildSceneMenu()
        {
            BuildSceneInternal();
        }

        /// <summary>
        /// Batchmode 入口：-executeMethod MingCounty.Editor.SandboxSystemTestSceneTool.BuildScene
        /// </summary>
        public static void BuildScene()
        {
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                BuildSceneInternal();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                Debug.Log($"[SandboxSystemTestSceneTool] Built {SystemTestScenePath} and refreshed all .meta files successfully.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SandboxSystemTestSceneTool] Failed: {ex}");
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

        private static void BuildSceneInternal()
        {
            var volumeProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultVolumeProfilePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. 光照与后处理（与 CountyGameplay.unity / 方向 C 江南日照基线保持一致）
            var lightingRoot = new GameObject("--- Lighting ---");
            var sunObj = new GameObject("Sun_DirectionalLight");
            sunObj.transform.SetParent(lightingRoot.transform, false);
            sunObj.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            var sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.95f, 0.86f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sunObj.AddComponent<UniversalAdditionalLightData>();

            if (volumeProfile != null)
            {
                var volumeObj = new GameObject("Global Volume");
                volumeObj.transform.SetParent(lightingRoot.transform, false);
                var vol = volumeObj.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 0f;
                vol.weight = 1f;
                vol.sharedProfile = volumeProfile;
            }

            // 2. 2.5D 斜俯视通用主相机
            var cameraRoot = new GameObject("--- Camera ---");
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(cameraRoot.transform, false);
            camObj.transform.position = new Vector3(0f, 28.284f, -28.284f);
            camObj.transform.rotation = Quaternion.Euler(45f, 0f, 0f);

            var cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 500f;
            camObj.AddComponent<AudioListener>();

            var urpCam = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var camCtrl = camObj.AddComponent<IsometricCameraController>();

            // 3. 运行时 JSON 数据驱动 3D 沙盘容器
            var worldRoot = new GameObject("--- WorldRoot ---");

            // 4. uGUI 工作台 Canvas + 单一 EventSystem
            var uiRoot = new GameObject("--- UI ---");
            var canvasObj = new GameObject("WorkbenchCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(uiRoot.transform, false);
            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var eventSystemObj = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystemObj.transform.SetParent(uiRoot.transform, false);

            // 5. 系统启动装配器 + 3D 框选建造控制器 + 工作台 UI 控制器
            var systemRoot = new GameObject("--- System ---");
            var bootObj = new GameObject("SandboxSystemTestRoot");
            bootObj.transform.SetParent(systemRoot.transform, false);

            var gridBox = bootObj.AddComponent<GridBoxSelectionController>();
            var gridOverlay = bootObj.AddComponent<UnitGridOverlayView>();
            var uiCtrl = bootObj.AddComponent<SystemTestWorkbenchController>();
            var bootstrapper = bootObj.AddComponent<SandboxSystemTestBootstrapper>();

            // 序列化绑定引用，确保进 Play Mode 零查找延迟
            var so = new SerializedObject(bootstrapper);
            so.FindProperty("worldRoot").objectReferenceValue = worldRoot.transform;
            so.FindProperty("cameraController").objectReferenceValue = camCtrl;
            so.FindProperty("gridBoxSelection").objectReferenceValue = gridBox;
            so.FindProperty("unitGridOverlay").objectReferenceValue = gridOverlay;
            so.FindProperty("workbenchUi").objectReferenceValue = uiCtrl;
            so.FindProperty("workbenchCanvas").objectReferenceValue = canvas;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 环境光（江南柔和漫反射三色光）
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.66f, 0.78f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.45f, 0.42f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.19f, 1f);

            if (!EditorSceneManager.SaveScene(scene, SystemTestScenePath))
            {
                throw new InvalidOperationException($"Failed to save scene at {SystemTestScenePath}.");
            }

            RegisterSceneInBuildSettingsDisabled();
        }

        private static void RegisterSceneInBuildSettingsDisabled()
        {
            // R1 单场景纪律：Build Settings 严格仅保留唯一的系统测试场景
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SystemTestScenePath, true)
            };
        }
    }
}
