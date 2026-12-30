using System;
using System.Collections.Generic;
using System.IO;
using MingCounty.Data.Assets;
using MingCounty.Data.Configs;
using MingCounty.Gameplay.HD2D;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MingCounty.Editor
{
    /// <summary>
    /// R1 v1.3.2「HD-2D 丹青微缩画卷」幂等自动 Prefab 装配工具：
    /// 依据 asset_manifest_r1.json (v1.2) 与美术锁定的 HD-2D 透明底 PNG / 无缝地表贴图路径，
    /// 一键生成/更新对应正式 Prefab（AlphaClip+ZWrite + 隐形 ShadowsOnly 阴影代理 + 底部中心 Pivot (0,0,0)）；
    /// 缺失源图自动跳过并沿用运行时白盒 Fallback，绝不报错。
    /// </summary>
    public static class HD2DPrefabBuilderTool
    {
        private const string MaterialsOutputDir = "Assets/_Project/Art/Materials/HD2D";
        private const string RiceCropS1Path = "Assets/_Project/Art/Sprites/HD2D/Crops/SP_HD2D_Crop_Rice_S1.png";
        private const string RiceCropS2Path = "Assets/_Project/Art/Sprites/HD2D/Crops/SP_HD2D_Crop_Rice_S2.png";
        private const string RiceCropS3Path = "Assets/_Project/Art/Sprites/HD2D/Crops/SP_HD2D_Crop_Rice_S3.png";

        // Track B 6 类人物立片统一标尺（PM + Art 锁定）：256 px/m -> 512x512 画布严格为 2.00m x 2.00m，脚底距底边 8px
        private const float CharacterPixelsPerMeter = 256.0f;
        private const float CharacterCanvasWorldSize = 2.0f;
        private const float CharacterFootPaddingPx = 8.0f;
        private const float CharacterFootOffsetMeters = CharacterFootPaddingPx / CharacterPixelsPerMeter; // 0.03125m

        // Track A 建筑/垂柳/稻秧画布实心留白校准（经像素 Alpha 盒核验，确保贴地无悬空、体量对齐单位格）
        private const float BuildingOpaqueWidthRatio = 959.0f / 1024.0f;
        private const float BuildingBottomPadRatio = 17.0f / 1024.0f;
        private const float WillowOpaqueHeightRatio = 942.0f / 1024.0f;
        private const float WillowBottomPadRatio = 21.0f / 1024.0f;
        private const float CropBottomPadRatio = 12.0f / 512.0f;

        private static readonly Dictionary<string, string> SourceTextureMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "env_ground_jiangnan_flat", "Assets/_Project/Art/Textures/HD2D/T_HD2D_GroundJiangnan_D.png" },
            { "env_water_canal_strip", "Assets/_Project/Art/Textures/HD2D/T_HD2D_WaterCanal_D.png" },
            { "bld_rice_paddy_lv1", "Assets/_Project/Art/Textures/HD2D/T_HD2D_RicePaddy_Base_D.png" },
            { "bld_yamen_lv0", "Assets/_Project/Art/Sprites/HD2D/Buildings/SP_HD2D_Bld_YamenLv0.png" },
            { "bld_house_thatch_lv1", "Assets/_Project/Art/Sprites/HD2D/Buildings/SP_HD2D_Bld_ThatchHouse_Lv1.png" },
            { "env_willow_tree", "Assets/_Project/Art/Sprites/HD2D/Environment/SP_HD2D_Env_WillowTree.png" },
            { "unit_resident_unassigned", "Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentUnassigned.png" },
            { "unit_resident_farmer", "Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentFarmer.png" },
            { "unit_resident_artisan", "Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentArtisan.png" },
            { "unit_resident_bailiff", "Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentBailiff.png" },
            { "unit_resident_minor", "Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentMinor.png" },
            { "unit_resident_elder", "Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentElder.png" }
        };

        [MenuItem("MingCounty/Setup/Build HD2D Prefabs")]
        public static void BuildAllAvailablePrefabsMenu()
        {
            BuildAllAvailablePrefabsInternal();
        }

        /// <summary>
        /// Batchmode 入口：-executeMethod MingCounty.Editor.HD2DPrefabBuilderTool.BuildAllAvailablePrefabs
        /// </summary>
        public static void BuildAllAvailablePrefabs()
        {
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                BuildAllAvailablePrefabsInternal();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[HD2DPrefabBuilderTool] Failed: {ex}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        private static void BuildAllAvailablePrefabsInternal()
        {
            var manifest = JsonConfigLoader.LoadFromAssetPathOrDefault<AssetManifestData>(
                AssetManifestRegistry.DefaultManifestAssetPath, out bool loaded);
            if (!loaded || manifest.entries == null)
            {
                Debug.LogWarning("[HD2DPrefabBuilderTool] Could not load asset_manifest_r1.json.");
                return;
            }

            EnsureAssetFolder(MaterialsOutputDir);

            int builtCount = 0;
            int skippedCount = 0;
            int iconConfiguredCount = 0;

            for (int i = 0; i < manifest.entries.Length; i++)
            {
                var entry = manifest.entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.assetKey)) continue;

                if (string.Equals(entry.renderMode, "UIIcon", StringComparison.OrdinalIgnoreCase))
                {
                    if (EnsureUiIconImportedAsSprite(entry.assetPath))
                    {
                        iconConfiguredCount++;
                    }
                    continue;
                }

                if (!SourceTextureMap.TryGetValue(entry.assetKey, out string sourceTexPath) || !File.Exists(sourceTexPath))
                {
                    skippedCount++;
                    Debug.Log($"[HD2DPrefabBuilderTool] Source PNG not present yet for '{entry.assetKey}' ({sourceTexPath}), skipping (runtime uses Fallback).");
                    continue;
                }

                ConfigureSourceTextureImporter(sourceTexPath, entry.renderMode);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(sourceTexPath);
                if (tex == null)
                {
                    skippedCount++;
                    continue;
                }

                bool built = false;
                switch (entry.renderMode)
                {
                    case "GroundPlaneTexture":
                        built = BuildGroundPlanePrefab(entry, tex);
                        break;
                    case "GroundTileWithSpriteLayers":
                        built = BuildRicePaddyTilePrefab(entry, tex);
                        break;
                    case "HD2D_SpriteCard":
                        built = BuildSpriteCardPrefab(entry, tex, isCharacter: false);
                        break;
                    case "HD2D_CharacterSprite":
                        built = BuildSpriteCardPrefab(entry, tex, isCharacter: true);
                        break;
                }

                if (built) builtCount++;
                else skippedCount++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[HD2DPrefabBuilderTool] Completed: Built={builtCount} HD-2D Prefabs, Skipped(missing PNG)={skippedCount}, UIIconsConfigured={iconConfiguredCount}.");
        }

        private static bool BuildGroundPlanePrefab(AssetManifestEntryDto entry, Texture2D tex)
        {
            bool isWater = string.Equals(entry.assetKey, "env_water_canal_strip", StringComparison.Ordinal);
            // 水渠贴图为 1024x512 (2:1)，在 40x8m (5:1) 上按 (2.5, 1) 平铺保持 1:1 像素等比；地面 100x100m 按 12x12 无缝平铺
            Vector2 tiling = isWater
                ? new Vector2(Mathf.Max(1f, entry.footprintMeters.x / (entry.footprintMeters.z * 2f)), 1f)
                : new Vector2(12f, 12f);

            string matPath = $"{MaterialsOutputDir}/M_HD2D_{entry.assetKey}.mat";
            Material mat = EnsureUrpLitMaterial(matPath, tex, alphaClip: false, smoothness: isWater ? 0.42f : 0.10f, tiling: tiling);

            var root = new GameObject(Path.GetFileNameWithoutExtension(entry.assetPath));
            try
            {
                var surface = GameObject.CreatePrimitive(isWater ? PrimitiveType.Cube : PrimitiveType.Plane);
                surface.name = isWater ? "WaterSurface" : "GroundSurface";
                surface.transform.SetParent(root.transform, false);

                if (isWater)
                {
                    float h = entry.footprintMeters.y > 0.05f ? entry.footprintMeters.y : 0.2f;
                    surface.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                    surface.transform.localScale = new Vector3(entry.footprintMeters.x, h, entry.footprintMeters.z);
                }
                else
                {
                    surface.transform.localPosition = Vector3.zero;
                    surface.transform.localScale = new Vector3(entry.footprintMeters.x / 10f, 1f, entry.footprintMeters.z / 10f);
                }

                surface.GetComponent<MeshRenderer>().sharedMaterial = mat;
                return SavePrefab(root, entry.assetPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static bool BuildRicePaddyTilePrefab(AssetManifestEntryDto entry, Texture2D baseTex)
        {
            string baseMatPath = $"{MaterialsOutputDir}/M_HD2D_{entry.assetKey}_Base.mat";
            Material baseMat = EnsureUrpLitMaterial(baseMatPath, baseTex, alphaClip: false, smoothness: 0.22f, tiling: Vector2.one);

            var root = new GameObject(Path.GetFileNameWithoutExtension(entry.assetPath));
            try
            {
                float w = entry.footprintMeters.x > 0.1f ? entry.footprintMeters.x : 4.0f;
                float h = entry.footprintMeters.y > 0.02f ? entry.footprintMeters.y : 0.20f;
                float d = entry.footprintMeters.z > 0.1f ? entry.footprintMeters.z : 4.0f;

                var baseTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseTile.name = "PaddyBase_4x4m";
                baseTile.transform.SetParent(root.transform, false);
                baseTile.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                baseTile.transform.localScale = new Vector3(w, h, d);
                baseTile.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

                // 挂接 3 阶段稻秧立片分层（Stage_01_Transplant / Stage_02_Growing / Stage_03_Harvest）
                // 512x512 稻秧画布实心位于下半区（38%~49% 高度），按整画布高度 1.8 / 2.2 / 2.5m 校准得到 ~0.7 / 1.0 / 1.2m 实高
                BuildCropStageLayer(root.transform, "Stage_01_Transplant", RiceCropS1Path, w, h, cropCanvasHeight: 1.85f, active: true);
                BuildCropStageLayer(root.transform, "Stage_02_Growing", RiceCropS2Path, w, h, cropCanvasHeight: 2.20f, active: false);
                BuildCropStageLayer(root.transform, "Stage_03_Harvest", RiceCropS3Path, w, h, cropCanvasHeight: 2.50f, active: false);

                return SavePrefab(root, entry.assetPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildCropStageLayer(
            Transform parent,
            string stageName,
            string cropTexPath,
            float tileWidth,
            float baseHeight,
            float cropCanvasHeight,
            bool active)
        {
            var stageRoot = new GameObject(stageName);
            stageRoot.transform.SetParent(parent, false);
            stageRoot.transform.localPosition = Vector3.zero;

            if (File.Exists(cropTexPath))
            {
                ConfigureSourceTextureImporter(cropTexPath, "HD2D_SpriteCard");
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(cropTexPath);
                if (tex != null)
                {
                    string matPath = $"{MaterialsOutputDir}/M_HD2D_{stageName}.mat";
                    Material cropMat = EnsureUrpLitMaterial(matPath, tex, alphaClip: true, smoothness: 0.10f, tiling: Vector2.one);

                    float sinkOffset = cropCanvasHeight * CropBottomPadRatio;
                    float cardWidth = tileWidth * 0.88f;

                    // 在 4×4m 单格内排布 2 排错位稻秧立片，底根沉入水面基准，兼顾 45° 斜俯视丰满度与极低面数
                    float[] zRows = { -0.85f, 0.85f };
                    for (int r = 0; r < zRows.Length; r++)
                    {
                        var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        card.name = $"CropRow_{r}";
                        card.transform.SetParent(stageRoot.transform, false);
                        card.transform.localPosition = new Vector3(0f, baseHeight + (cropCanvasHeight * 0.5f) - sinkOffset, zRows[r]);
                        card.transform.localScale = new Vector3(cardWidth, cropCanvasHeight, 1f);
                        card.GetComponent<MeshRenderer>().sharedMaterial = cropMat;
                        card.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        UnityEngine.Object.DestroyImmediate(card.GetComponent<Collider>());
                        var bb = card.AddComponent<HD2DSpriteCardBillboard>();
                        bb.TiltTowardCameraDegrees = 25f;
                    }
                }
            }

            stageRoot.SetActive(active);
        }

        private static bool BuildSpriteCardPrefab(AssetManifestEntryDto entry, Texture2D tex, bool isCharacter)
        {
            string matPath = $"{MaterialsOutputDir}/M_HD2D_{entry.assetKey}.mat";
            Material cardMat = EnsureUrpLitMaterial(matPath, tex, alphaClip: true, smoothness: 0.08f, tiling: Vector2.one);

            var root = new GameObject(Path.GetFileNameWithoutExtension(entry.assetPath));
            try
            {
                float logicalHeight = entry.footprintMeters.y > 0.2f ? entry.footprintMeters.y : (isCharacter ? 1.75f : 3.4f);
                float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;

                float cardWidth;
                float cardHeight;
                float bottomSinkOffset;

                if (isCharacter)
                {
                    // Track B 统一世界标尺 256 px/m：整张 512x512 画布恒为 2.00m x 2.00m，脚底下沉 8/256 = 0.03125m 贴地
                    // 绝不对画布按 footprintMeters.y 二次缩放，确保幼童(1.15m)/老人(1.66m)/成年(1.75m)保持原画精准身高比例
                    cardHeight = CharacterCanvasWorldSize;
                    cardWidth = CharacterCanvasWorldSize * aspect;
                    bottomSinkOffset = CharacterFootOffsetMeters;
                }
                else if (string.Equals(entry.assetKey, "env_willow_tree", StringComparison.Ordinal))
                {
                    // 垂柳按实心高度占比 942/1024 换算画布高度，底部下沉 21/1024 贴地
                    cardHeight = logicalHeight / WillowOpaqueHeightRatio;
                    cardWidth = cardHeight * aspect;
                    bottomSinkOffset = cardHeight * WillowBottomPadRatio;
                }
                else
                {
                    // 建筑（寨署 8m / 茅屋 4m）按实心底宽占比 959/1024 对齐单位格，底部下沉 17/1024 贴地
                    float targetWidth = entry.footprintMeters.x > 0.5f ? entry.footprintMeters.x : 4.0f;
                    cardWidth = targetWidth / BuildingOpaqueWidthRatio;
                    cardHeight = aspect > 0.01f ? cardWidth / aspect : cardWidth;
                    bottomSinkOffset = cardHeight * BuildingBottomPadRatio;
                }

                // 1. HD-2D 透明立片节点（底部对齐 Y=0，挂朝向组件防 rotationY 致侧片变薄）
                var cardPivot = new GameObject("VisualCardPivot");
                cardPivot.transform.SetParent(root.transform, false);
                cardPivot.transform.localPosition = Vector3.zero;
                var billboard = cardPivot.AddComponent<HD2DSpriteCardBillboard>();
                billboard.TiltTowardCameraDegrees = isCharacter ? 20f : 24f;

                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "HD2D_CardQuad";
                quad.transform.SetParent(cardPivot.transform, false);
                quad.transform.localPosition = new Vector3(0f, (cardHeight * 0.5f) - bottomSinkOffset, 0f);
                quad.transform.localScale = new Vector3(cardWidth, cardHeight, 1f);
                var quadRenderer = quad.GetComponent<MeshRenderer>();
                quadRenderer.sharedMaterial = cardMat;
                quadRenderer.shadowCastingMode = ShadowCastingMode.Off; // 真实阴影交给背后 ShadowsOnly 代理体，避免纸片阴影
                quadRenderer.receiveShadows = true;
                UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());

                // 2. 隐形 ShadowsOnly 3D 阴影代理盒/柱（使用逻辑 footprintMeters，投射与身高/建筑体量匹配的 URP 动态太阳阴影）
                var shadowProxy = GameObject.CreatePrimitive(isCharacter ? PrimitiveType.Capsule : PrimitiveType.Cube);
                shadowProxy.name = "ShadowProxy_ShadowsOnly";
                shadowProxy.transform.SetParent(root.transform, false);
                if (isCharacter)
                {
                    float radius = Mathf.Max(0.28f, entry.footprintMeters.x * 0.5f);
                    shadowProxy.transform.localPosition = new Vector3(0f, logicalHeight * 0.45f, 0f);
                    shadowProxy.transform.localScale = new Vector3(radius * 2f, logicalHeight * 0.45f, radius * 2f);
                }
                else
                {
                    float sx = Mathf.Max(1.0f, entry.footprintMeters.x * 0.72f);
                    float sy = Mathf.Max(1.0f, logicalHeight * 0.78f);
                    float sz = Mathf.Max(1.0f, entry.footprintMeters.z * 0.72f);
                    shadowProxy.transform.localPosition = new Vector3(0f, sy * 0.5f, 0f);
                    shadowProxy.transform.localScale = new Vector3(sx, sy, sz);
                }

                var proxyRenderer = shadowProxy.GetComponent<MeshRenderer>();
                proxyRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                proxyRenderer.receiveShadows = false;
                UnityEngine.Object.DestroyImmediate(shadowProxy.GetComponent<Collider>());

                // 3. 根碰撞体（供 3D 视口左键点击选中居民/房屋）
                if (isCharacter)
                {
                    var capCol = root.AddComponent<CapsuleCollider>();
                    capCol.center = new Vector3(0f, logicalHeight * 0.5f, 0f);
                    capCol.radius = Mathf.Max(0.32f, entry.footprintMeters.x * 0.55f);
                    capCol.height = logicalHeight;

                    var animator = root.AddComponent<HD2DCharacterAnimator>();
                    animator.SetVisualCard(quad.transform);
                }
                else
                {
                    var boxCol = root.AddComponent<BoxCollider>();
                    boxCol.center = new Vector3(0f, logicalHeight * 0.5f, 0f);
                    boxCol.size = new Vector3(
                        Mathf.Max(1f, entry.footprintMeters.x),
                        logicalHeight,
                        Mathf.Max(1f, entry.footprintMeters.z));

                    if (string.Equals(entry.assetKey, "env_willow_tree", StringComparison.Ordinal))
                    {
                        quad.AddComponent<HD2DFoliageSway>();
                    }

                    if (string.Equals(entry.assetKey, "bld_house_thatch_lv1", StringComparison.Ordinal))
                    {
                        CreateSocket(root.transform, "Socket_DoorEntry", new Vector3(0f, 0f, -entry.footprintMeters.z * 0.5f));
                        CreateSocket(root.transform, "Socket_Smoke", new Vector3(0.6f, logicalHeight * 0.95f, 0f));
                        CreateSocket(root.transform, "Socket_StatusIcon", new Vector3(0f, logicalHeight + 0.55f, 0f));
                    }
                }

                return SavePrefab(root, entry.assetPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateSocket(Transform parent, string name, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
        }

        private static void ConfigureSourceTextureImporter(string assetPath, string renderMode)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool isGround = string.Equals(renderMode, "GroundPlaneTexture", StringComparison.Ordinal)
                         || string.Equals(renderMode, "GroundTileWithSpriteLayers", StringComparison.Ordinal);

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                dirty = true;
            }

            if (!isGround && !importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }

            TextureWrapMode desiredWrap = isGround ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (importer.wrapMode != desiredWrap)
            {
                importer.wrapMode = desiredWrap;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static bool EnsureUiIconImportedAsSprite(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
            {
                return false;
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return false;

            if (importer.textureType != TextureImporterType.Sprite || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
                return true;
            }

            return false;
        }

        private static Material EnsureUrpLitMaterial(
            string materialPath,
            Texture2D albedo,
            bool alphaClip,
            float smoothness,
            Vector2 tiling)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Cannot find shader 'Universal Render Pipeline/Lit'.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, materialPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);

            if (alphaClip)
            {
                mat.SetFloat("_Surface", 0f); // Opaque + AlphaClip -> ZWrite On，确保真实 3D 深度排序
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.35f);
                mat.SetFloat("_Cull", 0f); // Double-sided，确保 flipX 水平镜像不背面剔除
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_Cull", 2f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool SavePrefab(GameObject root, string prefabAssetPath)
        {
            EnsureAssetFolder(Path.GetDirectoryName(prefabAssetPath)?.Replace("\\", "/"));
            var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabAssetPath);
            return saved != null;
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            string[] segments = assetPath.Split('/');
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
    }
}
