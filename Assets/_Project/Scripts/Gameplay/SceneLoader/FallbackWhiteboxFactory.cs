using System;
using System.Collections.Generic;
using MingCounty.Data.Assets;
using MingCounty.Data.Configs;
using UnityEngine;

namespace MingCounty.Gameplay.SceneLoader
{
    public enum SceneEntityKind
    {
        StaticProp = 0,
        House = 1,
        Farmland = 2,
        Resident = 3
    }

    /// <summary>
    /// 挂在场景 3D 实例根节点上的业务标记，用于 3D 视口点选与双向定位。
    /// </summary>
    public sealed class SceneEntityTag : MonoBehaviour
    {
        public SceneEntityKind Kind;
        public int EntityId;
        public string AssetKey;
        public bool IsFallbackVisual;
    }

    /// <summary>
    /// 资源解析与白盒 Fallback 占位工厂：
    /// 严格按 assetKey 通过 IAssetRegistry 加载美术正式 Prefab；若尚未入库，自动按清单中的
    /// fallbackPrimitive + footprintMeters + fallbackColorHex 生成底部中心 Pivot (0,0,0) 白盒占位，输出清晰 Warning 且不抛错。
    /// </summary>
    public sealed class FallbackWhiteboxFactory
    {
        private readonly IAssetRegistry _registry;
        private readonly Dictionary<string, Material> _materialCache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private readonly HashSet<string> _warnedMissingKeys = new HashSet<string>(StringComparer.Ordinal);

        public int FallbackSpawnCount { get; private set; }
        public int PrefabSpawnCount { get; private set; }

        public FallbackWhiteboxFactory(IAssetRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        public GameObject InstantiateAsset(
            string assetKey,
            string instanceName,
            Vector3 worldPosition,
            float rotationY,
            Vector3 scale,
            Transform parent,
            SceneEntityKind kind,
            int entityId,
            float groundSizeX = 100f,
            float groundSizeZ = 100f,
            float gridCellSize = 4f)
        {
            GameObject prefab = _registry.LoadPrefab(assetKey);
            GameObject instance;
            bool isFallback;

            if (prefab != null)
            {
                instance = UnityEngine.Object.Instantiate(prefab, worldPosition, Quaternion.Euler(0f, rotationY, 0f), parent);
                instance.name = instanceName;
                instance.transform.localScale = SanitizeScale(scale);
                isFallback = false;
                PrefabSpawnCount++;
            }
            else
            {
                instance = CreateFallbackObject(assetKey, instanceName, worldPosition, rotationY, scale, parent, groundSizeX, groundSizeZ, gridCellSize);
                isFallback = true;
                FallbackSpawnCount++;
            }

            var tag = instance.GetComponent<SceneEntityTag>();
            if (tag == null) tag = instance.AddComponent<SceneEntityTag>();
            tag.Kind = kind;
            tag.EntityId = entityId;
            tag.AssetKey = assetKey;
            tag.IsFallbackVisual = isFallback;

            if (kind == SceneEntityKind.House || kind == SceneEntityKind.Resident)
            {
                EnsureStatusMarker(instance, assetKey);
            }

            return instance;
        }

        /// <summary>
        /// 按 D-09 规范实例化 M×N 自定义单位格农田：在 M×N 区域内按 1×1 单位格平铺实例化，保证无缝拼接与清晰格子感。
        /// </summary>
        public GameObject InstantiateTiledFarmland(
            string assetKey,
            string instanceName,
            Vector3 worldCenterPosition,
            float rotationY,
            int widthCells,
            int heightCells,
            float cellSizeMeters,
            Transform parent,
            int plotId)
        {
            int w = Mathf.Max(1, widthCells);
            int h = Mathf.Max(1, heightCells);
            float cellSize = cellSizeMeters > 0.1f ? cellSizeMeters : 4.0f;

            var root = new GameObject(instanceName);
            root.transform.SetParent(parent, false);
            root.transform.position = worldCenterPosition;
            root.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);

            GameObject tilePrefab = _registry.LoadPrefab(assetKey);
            bool isFallback = tilePrefab == null;

            _registry.TryGetEntry(assetKey, out var entry);
            if (isFallback)
            {
                LogMissingPrefabOnce(assetKey, entry);
                FallbackSpawnCount++;
            }
            else
            {
                PrefabSpawnCount++;
            }

            float tileHeight = entry != null && entry.footprintMeters.y > 0.05f ? entry.footprintMeters.y : 0.25f;
            Material dikeMat = GetOrCreateLitMaterial("paddy_dike_#6E6251", "#6E6251", 0.10f);
            Material stage1Mat = GetOrCreateLitMaterial("paddy_s1_#7B9A8B", "#7B9A8B", 0.28f); // 蓄水插秧石绿
            Material stage2Mat = GetOrCreateLitMaterial("paddy_s2_#6B8556", "#6B8556", 0.16f); // 青翠拔节汁绿
            Material stage3Mat = GetOrCreateLitMaterial("paddy_s3_#C4A66A", "#C4A66A", 0.14f); // 秋熟金穗熟赭

            if (isFallback)
            {
                // 底层统一田埂框，提供整体 M×N 轮廓边界
                var baseDike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseDike.name = "Farmland_OuterDike";
                baseDike.transform.SetParent(root.transform, false);
                baseDike.transform.localPosition = new Vector3(0f, tileHeight * 0.4f, 0f);
                baseDike.transform.localScale = new Vector3(w * cellSize, tileHeight * 0.8f, h * cellSize);
                AssignMaterial(baseDike, dikeMat);
            }

            // 在 M×N 区域内逐格平铺 1×1 单元（含 Stage_01/02/03 三阶段节点，兼容正式 Prefab 与白盒 Fallback）
            for (int dx = 0; dx < w; dx++)
            {
                for (int dz = 0; dz < h; dz++)
                {
                    float localX = (dx - (w - 1) * 0.5f) * cellSize;
                    float localZ = (dz - (h - 1) * 0.5f) * cellSize;

                    if (!isFallback)
                    {
                        var tile = UnityEngine.Object.Instantiate(tilePrefab, root.transform, false);
                        tile.name = $"Tile_{dx}_{dz}";
                        tile.transform.localPosition = new Vector3(localX, 0f, localZ);
                        tile.transform.localRotation = Quaternion.identity;
                    }
                    else
                    {
                        var tileRoot = new GameObject($"Cell_{dx}_{dz}");
                        tileRoot.transform.SetParent(root.transform, false);
                        tileRoot.transform.localPosition = new Vector3(localX, 0f, localZ);

                        CreateFallbackPaddyStage(tileRoot.transform, "Stage_01_Transplant", cellSize - 0.24f, tileHeight, stage1Mat, true);
                        CreateFallbackPaddyStage(tileRoot.transform, "Stage_02_Growing", cellSize - 0.24f, tileHeight + 0.14f, stage2Mat, false);
                        CreateFallbackPaddyStage(tileRoot.transform, "Stage_03_Harvest", cellSize - 0.24f, tileHeight + 0.26f, stage3Mat, false);
                    }
                }
            }

            var tag = root.AddComponent<SceneEntityTag>();
            tag.Kind = SceneEntityKind.Farmland;
            tag.EntityId = plotId;
            tag.AssetKey = assetKey;
            tag.IsFallbackVisual = isFallback;

            return root;
        }

        private static void CreateFallbackPaddyStage(
            Transform parent,
            string stageName,
            float width,
            float height,
            Material mat,
            bool active)
        {
            var stage = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stage.name = stageName;
            stage.transform.SetParent(parent, false);
            stage.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            stage.transform.localScale = new Vector3(width, height, width);
            AssignMaterial(stage, mat);
            RemoveCollider(stage);
            stage.SetActive(active);
        }

        /// <summary>
        /// 同步切换整块 M×N 农田所有 1×1 格内的 3 阶段水稻子节点显隐（正式 Prefab 与白盒 Fallback 同源驱动）。
        /// </summary>
        public static void ApplyFarmlandGrowthStage(GameObject plotRoot, int stageIndex)
        {
            if (plotRoot == null) return;
            int clamped = Mathf.Clamp(stageIndex, 0, 2);

            for (int i = 0; i < plotRoot.transform.childCount; i++)
            {
                Transform tile = plotRoot.transform.GetChild(i);
                Transform s1 = tile.Find("Stage_01_Transplant");
                Transform s2 = tile.Find("Stage_02_Growing");
                Transform s3 = tile.Find("Stage_03_Harvest");
                if (s1 == null && s2 == null && s3 == null) continue;

                if (s1 != null) s1.gameObject.SetActive(clamped == 0);
                if (s2 != null) s2.gameObject.SetActive(clamped == 1);
                if (s3 != null) s3.gameObject.SetActive(clamped == 2);
            }
        }

        private GameObject CreateFallbackObject(
            string assetKey,
            string instanceName,
            Vector3 worldPosition,
            float rotationY,
            Vector3 scale,
            Transform parent,
            float groundSizeX,
            float groundSizeZ,
            float gridCellSize)
        {
            _registry.TryGetEntry(assetKey, out var entry);
            LogMissingPrefabOnce(assetKey, entry);

            var root = new GameObject(instanceName);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPosition;
            root.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
            root.transform.localScale = SanitizeScale(scale);

            Vector3 footprint = entry != null && entry.footprintMeters.x > 0.01f
                ? entry.footprintMeters.ToVector3()
                : new Vector3(1f, 1f, 1f);

            string primName = entry != null && !string.IsNullOrEmpty(entry.fallbackPrimitive)
                ? entry.fallbackPrimitive
                : "Cube";

            string colorHex = entry != null && !string.IsNullOrEmpty(entry.fallbackColorHex)
                ? entry.fallbackColorHex
                : "#B5A48B";

            PrimitiveType primType = ParsePrimitive(primName);
            var visual = GameObject.CreatePrimitive(primType);
            visual.name = $"Fallback_{primType}";
            visual.transform.SetParent(root.transform, false);

            // 严格保证根 Pivot 位于底部中心 (0, 0, 0)
            switch (primType)
            {
                case PrimitiveType.Plane:
                    float gx = groundSizeX > 1f ? groundSizeX : footprint.x;
                    float gz = groundSizeZ > 1f ? groundSizeZ : footprint.z;
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localScale = new Vector3(gx / 10f, 1f, gz / 10f);
                    // D-10：地面必须保持自然纯净无网格线；4m 逻辑网格交由 UnitGridOverlayView 动态控制
                    AssignMaterial(visual, GetOrCreateGroundMaterial(colorHex));
                    break;

                case PrimitiveType.Capsule:
                case PrimitiveType.Cylinder:
                    visual.transform.localPosition = new Vector3(0f, footprint.y * 0.5f, 0f);
                    visual.transform.localScale = new Vector3(footprint.x, footprint.y * 0.5f, footprint.z);
                    AssignMaterial(visual, GetOrCreateLitMaterial($"unit_{assetKey}_{colorHex}", colorHex, 0.16f));
                    break;

                default: // Cube / Sphere
                    visual.transform.localPosition = new Vector3(0f, footprint.y * 0.5f, 0f);
                    visual.transform.localScale = new Vector3(footprint.x, footprint.y, footprint.z);
                    AssignMaterial(visual, GetOrCreateLitMaterial($"prop_{assetKey}_{colorHex}", colorHex, 0.14f));
                    break;
            }

            return root;
        }

        private void EnsureStatusMarker(GameObject root, string assetKey)
        {
            if (root.transform.Find("StatusMarker") != null)
            {
                return;
            }

            float height = 2.2f;
            if (_registry.TryGetEntry(assetKey, out var entry) && entry.footprintMeters.y > 0.2f)
            {
                height = entry.footprintMeters.y + 0.55f;
            }

            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "StatusMarker";
            marker.transform.SetParent(root.transform, false);
            marker.transform.localPosition = new Vector3(0f, height, 0f);
            marker.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
            AssignMaterial(marker, GetOrCreateLitMaterial("status_warn_#A84232", "#A84232", 0.35f));
            RemoveCollider(marker);
            marker.SetActive(false);
        }

        public static void SetStatusMarkerVisible(GameObject entityRoot, bool visible)
        {
            if (entityRoot == null) return;
            Transform marker = entityRoot.transform.Find("StatusMarker");
            if (marker != null && marker.gameObject.activeSelf != visible)
            {
                marker.gameObject.SetActive(visible);
            }
        }

        private void LogMissingPrefabOnce(string assetKey, AssetManifestEntryDto entry)
        {
            if (_warnedMissingKeys.Contains(assetKey))
            {
                return;
            }

            _warnedMissingKeys.Add(assetKey);
            string pathInfo = entry != null ? entry.assetPath : "<unregistered>";
            string primInfo = entry != null ? entry.fallbackPrimitive : "Cube";
            string sizeInfo = entry != null
                ? $"{entry.footprintMeters.x:F1}x{entry.footprintMeters.y:F1}x{entry.footprintMeters.z:F1}m"
                : "1x1x1m";

            Debug.LogWarning(
                $"[FallbackWhiteboxFactory] Prefab missing for assetKey='{assetKey}' (expected '{pathInfo}'). " +
                $"Using {primInfo} whitebox fallback ({sizeInfo}).");
        }

        /// <summary>
        /// D-10 纯净自然地表白盒材质（无烘焙网格线，哑光江南宣纸草土底色）。
        /// </summary>
        private Material GetOrCreateGroundMaterial(string colorHex)
        {
            string key = $"ground_clean_{colorHex}";
            if (_materialCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            Material mat = CreateBaseUrpMaterial(ParseHexColor(colorHex, new Color(0.851f, 0.816f, 0.745f, 1f)), 0.10f);
            _materialCache[key] = mat;
            return mat;
        }

        private Material GetOrCreateLitMaterial(string cacheKey, string colorHex, float smoothness)
        {
            if (_materialCache.TryGetValue(cacheKey, out var cached) && cached != null)
            {
                return cached;
            }

            Material mat = CreateBaseUrpMaterial(ParseHexColor(colorHex, Color.gray), smoothness);
            _materialCache[cacheKey] = mat;
            return mat;
        }

        private static Material CreateBaseUrpMaterial(Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            return mat;
        }

        private static PrimitiveType ParsePrimitive(string primitiveName)
        {
            if (string.Equals(primitiveName, "Plane", StringComparison.OrdinalIgnoreCase)) return PrimitiveType.Plane;
            if (string.Equals(primitiveName, "Capsule", StringComparison.OrdinalIgnoreCase)) return PrimitiveType.Capsule;
            if (string.Equals(primitiveName, "Cylinder", StringComparison.OrdinalIgnoreCase)) return PrimitiveType.Cylinder;
            if (string.Equals(primitiveName, "Sphere", StringComparison.OrdinalIgnoreCase)) return PrimitiveType.Sphere;
            return PrimitiveType.Cube;
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static Vector3 SanitizeScale(Vector3 scale)
        {
            return new Vector3(
                Mathf.Approximately(scale.x, 0f) ? 1f : scale.x,
                Mathf.Approximately(scale.y, 0f) ? 1f : scale.y,
                Mathf.Approximately(scale.z, 0f) ? 1f : scale.z);
        }

        private static void AssignMaterial(GameObject target, Material mat)
        {
            var renderer = target.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
            }
        }

        private static void RemoveCollider(GameObject target)
        {
            var col = target.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(col);
            else UnityEngine.Object.DestroyImmediate(col);
        }
    }
}
