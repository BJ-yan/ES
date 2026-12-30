using MingCounty.Core.Grid;
using UnityEngine;

namespace MingCounty.Gameplay.Building
{
    /// <summary>
    /// D-10 程序逻辑层动态单位格网格叠加层（单 Mesh Lines DrawCall）：
    /// 默认常规视图隐藏，保证美术/白盒地表完全纯净无硬线；
    /// 仅在进入「框选建造态」或测试台主动勾选「调试格网」时动态显出，退出自动隐藏。
    /// </summary>
    public sealed class UnitGridOverlayView : MonoBehaviour
    {
        private static readonly Color GridLineColor = new Color(0.243f, 0.271f, 0.298f, 0.42f); // 淡墨黛网格线

        private GameObject _gridMeshObject;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _gridMesh;
        private Material _lineMaterial;

        private bool _buildModeActive;
        private bool _debugGridEnabled;

        public bool IsBuildModeActive => _buildModeActive;
        public bool IsDebugGridEnabled => _debugGridEnabled;
        public bool IsOverlayVisible => _gridMeshObject != null && _gridMeshObject.activeSelf;

        public void ConfigureForGrid(UnitGridMap grid)
        {
            if (grid == null) return;

            EnsureVisualObject();
            RebuildLinesMesh(grid);
            UpdateVisibility();
        }

        public void SetBuildModeActive(bool active)
        {
            _buildModeActive = active;
            UpdateVisibility();
        }

        public void SetDebugGridEnabled(bool enabled)
        {
            _debugGridEnabled = enabled;
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            bool shouldShow = _buildModeActive || _debugGridEnabled;
            if (_gridMeshObject != null && _gridMeshObject.activeSelf != shouldShow)
            {
                _gridMeshObject.SetActive(shouldShow);
            }
        }

        private void EnsureVisualObject()
        {
            if (_gridMeshObject != null) return;

            _gridMeshObject = new GameObject("LogicUnitGridOverlay");
            _gridMeshObject.transform.SetParent(transform, false);
            _gridMeshObject.transform.localPosition = Vector3.zero;

            _meshFilter = _gridMeshObject.AddComponent<MeshFilter>();
            _meshRenderer = _gridMeshObject.AddComponent<MeshRenderer>();
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            _lineMaterial = new Material(shader);
            if (_lineMaterial.HasProperty("_Surface"))
            {
                _lineMaterial.SetFloat("_Surface", 1f);
                _lineMaterial.SetFloat("_Blend", 0f);
                _lineMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _lineMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _lineMaterial.SetFloat("_ZWrite", 0f);
                _lineMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                _lineMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            if (_lineMaterial.HasProperty("_BaseColor")) _lineMaterial.SetColor("_BaseColor", GridLineColor);
            else if (_lineMaterial.HasProperty("_Color")) _lineMaterial.SetColor("_Color", GridLineColor);

            _meshRenderer.sharedMaterial = _lineMaterial;
            _gridMeshObject.SetActive(false);
        }

        private void RebuildLinesMesh(UnitGridMap grid)
        {
            if (_gridMesh != null)
            {
                if (Application.isPlaying) Destroy(_gridMesh);
                else DestroyImmediate(_gridMesh);
            }

            float cell = grid.CellSizeMeters;
            float half = cell * 0.5f;
            float minX = (grid.MinGridX * cell) - half;
            float maxX = (grid.MaxGridX * cell) + half;
            float minZ = (grid.MinGridZ * cell) - half;
            float maxZ = (grid.MaxGridZ * cell) + half;
            const float y = 0.04f;

            int countX = (grid.MaxGridX - grid.MinGridX) + 2;
            int countZ = (grid.MaxGridZ - grid.MinGridZ) + 2;
            int totalVerts = (countX + countZ) * 2;

            var vertices = new Vector3[totalVerts];
            var indices = new int[totalVerts];
            int cursor = 0;

            for (int i = 0; i < countX; i++)
            {
                float x = minX + i * cell;
                vertices[cursor] = new Vector3(x, y, minZ);
                indices[cursor] = cursor;
                cursor++;
                vertices[cursor] = new Vector3(x, y, maxZ);
                indices[cursor] = cursor;
                cursor++;
            }

            for (int j = 0; j < countZ; j++)
            {
                float z = minZ + j * cell;
                vertices[cursor] = new Vector3(minX, y, z);
                indices[cursor] = cursor;
                cursor++;
                vertices[cursor] = new Vector3(maxX, y, z);
                indices[cursor] = cursor;
                cursor++;
            }

            _gridMesh = new Mesh { name = "UnitGridLinesMesh" };
            _gridMesh.vertices = vertices;
            _gridMesh.SetIndices(indices, MeshTopology.Lines, 0);
            _gridMesh.RecalculateBounds();
            _meshFilter.sharedMesh = _gridMesh;
        }

        private void OnDestroy()
        {
            if (_gridMesh != null)
            {
                if (Application.isPlaying) Destroy(_gridMesh);
                else DestroyImmediate(_gridMesh);
            }
            if (_lineMaterial != null)
            {
                if (Application.isPlaying) Destroy(_lineMaterial);
                else DestroyImmediate(_lineMaterial);
            }
        }
    }
}
