using System;
using System.Collections.Generic;
using MingCounty.Data.Configs;
using UnityEngine;

namespace MingCounty.Data.Assets
{
    [Serializable]
    public struct GridFootprintDto
    {
        public int widthCells;
        public int heightCells;
    }

    [Serializable]
    public sealed class AssetManifestEntryDto
    {
        public string assetKey;
        public string category;
        public string renderMode;
        public string priority;
        public string assetPath;
        public GridFootprintDto gridFootprint;
        public bool isTileable;
        public Vec3Dto footprintMeters;
        public string fallbackPrimitive;
        public string fallbackColorHex;
        public string artNotes;
    }

    [Serializable]
    public sealed class AssetManifestData
    {
        public string schemaVersion = "1.2";
        public string artStyleBaseline = "Direction_C_Danqing_Jiangnan_HD2D";
        public string renderPipelineNote;
        public float cellSizeMeters = 4.0f;
        public AssetManifestEntryDto[] entries = Array.Empty<AssetManifestEntryDto>();
    }

    public interface IAssetRegistry
    {
        IReadOnlyDictionary<string, AssetManifestEntryDto> Entries { get; }
        bool TryGetEntry(string assetKey, out AssetManifestEntryDto entry);
        GameObject LoadPrefab(string assetKey);
        Sprite LoadSprite(string assetKey);
    }

    [Serializable]
    public sealed class AssetCatalogBinding
    {
        public string assetKey;
        public GameObject prefab;
        public Sprite sprite;
    }

    /// <summary>
    /// 可选运行时资产索引 ScriptableObject（用于正式出包热绑定，Editor 下亦可直接通过 assetPath 无缝加载美术 Prefab）。
    /// </summary>
    [CreateAssetMenu(fileName = "CFG_AssetCatalog", menuName = "MingCounty/Configs/Asset Catalog")]
    public sealed class AssetCatalogSO : ScriptableObject
    {
        public List<AssetCatalogBinding> bindings = new List<AssetCatalogBinding>();

        public GameObject FindPrefab(string assetKey)
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                if (string.Equals(bindings[i].assetKey, assetKey, StringComparison.Ordinal))
                {
                    return bindings[i].prefab;
                }
            }
            return null;
        }

        public Sprite FindSprite(string assetKey)
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                if (string.Equals(bindings[i].assetKey, assetKey, StringComparison.Ordinal))
                {
                    return bindings[i].sprite;
                }
            }
            return null;
        }
    }

    /// <summary>
    /// 基于 asset_manifest_r1.json 的统一资源注册与加载器：
    /// 严格按 assetKey 解耦查找真实 Prefab / Sprite；资源尚未入库时返回 null，交由白盒 Fallback 工厂零报错兜底。
    /// </summary>
    public sealed class AssetManifestRegistry : IAssetRegistry
    {
        public const string DefaultManifestAssetPath = "Assets/_Project/Configs/Json/asset_manifest_r1.json";

        private readonly Dictionary<string, AssetManifestEntryDto> _entries = new Dictionary<string, AssetManifestEntryDto>(StringComparer.Ordinal);
        private readonly AssetCatalogSO _catalogOverride;
        private readonly Func<string, GameObject> _customPrefabLoader;
        private readonly Func<string, Sprite> _customSpriteLoader;

        public string ArtStyleBaseline { get; private set; } = string.Empty;
        public IReadOnlyDictionary<string, AssetManifestEntryDto> Entries => _entries;

        public AssetManifestRegistry(
            AssetManifestData manifestData,
            AssetCatalogSO catalogOverride = null,
            Func<string, GameObject> customPrefabLoader = null,
            Func<string, Sprite> customSpriteLoader = null)
        {
            _catalogOverride = catalogOverride;
            _customPrefabLoader = customPrefabLoader;
            _customSpriteLoader = customSpriteLoader;
            LoadManifest(manifestData);
        }

        public static AssetManifestRegistry LoadFromAssetPath(
            string manifestAssetPath = DefaultManifestAssetPath,
            AssetCatalogSO catalogOverride = null)
        {
            var data = JsonConfigLoader.LoadFromAssetPathOrDefault<AssetManifestData>(manifestAssetPath, out _);
            return new AssetManifestRegistry(data, catalogOverride);
        }

        private void LoadManifest(AssetManifestData manifestData)
        {
            _entries.Clear();
            if (manifestData == null)
            {
                return;
            }

            ArtStyleBaseline = manifestData.artStyleBaseline ?? string.Empty;
            if (manifestData.entries == null)
            {
                return;
            }

            for (int i = 0; i < manifestData.entries.Length; i++)
            {
                var entry = manifestData.entries[i];
                if (entry != null && !string.IsNullOrEmpty(entry.assetKey))
                {
                    _entries[entry.assetKey] = entry;
                }
            }
        }

        public bool TryGetEntry(string assetKey, out AssetManifestEntryDto entry)
        {
            if (string.IsNullOrEmpty(assetKey))
            {
                entry = null;
                return false;
            }

            return _entries.TryGetValue(assetKey, out entry);
        }

        public GameObject LoadPrefab(string assetKey)
        {
            if (string.IsNullOrEmpty(assetKey))
            {
                return null;
            }

            if (_customPrefabLoader != null)
            {
                return _customPrefabLoader(assetKey);
            }

            if (_catalogOverride != null)
            {
                var fromCatalog = _catalogOverride.FindPrefab(assetKey);
                if (fromCatalog != null) return fromCatalog;
            }

            if (!_entries.TryGetValue(assetKey, out var entry) || string.IsNullOrEmpty(entry.assetPath))
            {
                return null;
            }

#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(entry.assetPath);
#else
            return null;
#endif
        }

        public Sprite LoadSprite(string assetKey)
        {
            if (string.IsNullOrEmpty(assetKey))
            {
                return null;
            }

            if (_customSpriteLoader != null)
            {
                var custom = _customSpriteLoader(assetKey);
                if (custom != null) return custom;
            }

            if (_catalogOverride != null)
            {
                var fromCatalog = _catalogOverride.FindSprite(assetKey);
                if (fromCatalog != null) return fromCatalog;
            }

            if (!_entries.TryGetValue(assetKey, out var entry) || string.IsNullOrEmpty(entry.assetPath))
            {
                return null;
            }

#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(entry.assetPath);
#else
            return null;
#endif
        }
    }
}
