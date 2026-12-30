using System;
using System.Collections.Generic;

namespace MingCounty.Core.Grid
{
    public enum GridOccupantType
    {
        StaticLandmark = 0,
        House = 1,
        Farmland = 2,
        Other = 3
    }

    public readonly struct GridCoord : IEquatable<GridCoord>
    {
        public int X { get; }
        public int Z { get; }

        public GridCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        public bool Equals(GridCoord other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);

        public override int GetHashCode()
        {
            unchecked { return (X * 397) ^ Z; }
        }

        public override string ToString() => $"({X}, {Z})";
    }

    /// <summary>
    /// 统一单位格矩形占位结构（服务房屋、地标建筑及自定义 M×N 农田等一切单位建造）。
    /// </summary>
    public readonly struct GridFootprint : IEquatable<GridFootprint>
    {
        public int GridX { get; }
        public int GridZ { get; }
        public int WidthCells { get; }
        public int HeightCells { get; }

        public int AreaCells => WidthCells * HeightCells;
        public int MaxExclusiveX => GridX + WidthCells;
        public int MaxExclusiveZ => GridZ + HeightCells;

        public GridFootprint(int gridX, int gridZ, int widthCells, int heightCells)
        {
            GridX = gridX;
            GridZ = gridZ;
            WidthCells = Math.Max(1, widthCells);
            HeightCells = Math.Max(1, heightCells);
        }

        public bool Contains(int x, int z)
        {
            return x >= GridX && x < MaxExclusiveX && z >= GridZ && z < MaxExclusiveZ;
        }

        public bool Overlaps(GridFootprint other)
        {
            return GridX < other.MaxExclusiveX
                && MaxExclusiveX > other.GridX
                && GridZ < other.MaxExclusiveZ
                && MaxExclusiveZ > other.GridZ;
        }

        /// <summary>
        /// 由对角两格（支持任意四象限拖拽方向）生成规范化的 M×N 网格占位。
        /// </summary>
        public static GridFootprint FromDragCorners(int startGridX, int startGridZ, int endGridX, int endGridZ)
        {
            int minX = Math.Min(startGridX, endGridX);
            int maxX = Math.Max(startGridX, endGridX);
            int minZ = Math.Min(startGridZ, endGridZ);
            int maxZ = Math.Max(startGridZ, endGridZ);
            return new GridFootprint(minX, minZ, (maxX - minX) + 1, (maxZ - minZ) + 1);
        }

        /// <summary>
        /// 计算该网格占位底面中心的世界坐标（v1.3.1 锁定公式：单格中心 (gx*cell, gz*cell)，M×N 中心 (gridX + (W-1)*0.5)*cell）。
        /// </summary>
        public void GetWorldCenter(float cellSizeMeters, out float worldX, out float worldZ)
        {
            worldX = (GridX + (WidthCells - 1) * 0.5f) * cellSizeMeters;
            worldZ = (GridZ + (HeightCells - 1) * 0.5f) * cellSizeMeters;
        }

        /// <summary>
        /// 由底面中心世界坐标反算最接近的整数网格起点。
        /// </summary>
        public static GridFootprint FromWorldCenter(
            float worldX,
            float worldZ,
            int widthCells,
            int heightCells,
            float cellSizeMeters)
        {
            int w = Math.Max(1, widthCells);
            int h = Math.Max(1, heightCells);
            float safeCell = cellSizeMeters > 0.01f ? cellSizeMeters : 4.0f;
            int gx = (int)Math.Round((worldX / safeCell) - ((w - 1) * 0.5f), MidpointRounding.AwayFromZero);
            int gz = (int)Math.Round((worldZ / safeCell) - ((h - 1) * 0.5f), MidpointRounding.AwayFromZero);
            return new GridFootprint(gx, gz, w, h);
        }

        public bool Equals(GridFootprint other)
        {
            return GridX == other.GridX
                && GridZ == other.GridZ
                && WidthCells == other.WidthCells
                && HeightCells == other.HeightCells;
        }

        public override bool Equals(object obj) => obj is GridFootprint other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = GridX;
                hash = (hash * 397) ^ GridZ;
                hash = (hash * 397) ^ WidthCells;
                hash = (hash * 397) ^ HeightCells;
                return hash;
            }
        }

        public override string ToString() => $"[{GridX},{GridZ} {WidthCells}x{HeightCells}]";
    }

    public readonly struct GridOccupancyRecord
    {
        public GridOccupantType OccupantType { get; }
        public int EntityId { get; }
        public string Label { get; }
        public GridFootprint Footprint { get; }

        public GridOccupancyRecord(GridOccupantType occupantType, int entityId, string label, GridFootprint footprint)
        {
            OccupantType = occupantType;
            EntityId = entityId;
            Label = label ?? string.Empty;
            Footprint = footprint;
        }
    }

    /// <summary>
    /// 纯 C# 场景单位格占位表：负责建造越界校验、防重叠占位、拆迁释放及自动螺旋寻址空位。
    /// </summary>
    public sealed class UnitGridMap
    {
        private readonly Dictionary<GridCoord, GridOccupancyRecord> _cellLookup = new Dictionary<GridCoord, GridOccupancyRecord>();
        private readonly Dictionary<(GridOccupantType, int), GridOccupancyRecord> _entityLookup = new Dictionary<(GridOccupantType, int), GridOccupancyRecord>();

        public float CellSizeMeters { get; private set; }
        public int MinGridX { get; private set; }
        public int MaxGridX => MaxExclusiveGridX - 1;
        public int MaxExclusiveGridX { get; private set; }
        public int MinGridZ { get; private set; }
        public int MaxGridZ => MaxExclusiveGridZ - 1;
        public int MaxExclusiveGridZ { get; private set; }

        public int OccupiedCellCount => _cellLookup.Count;
        public int OccupantCount => _entityLookup.Count;

        public UnitGridMap(
            float cellSizeMeters = 4.0f,
            int minGridX = -12,
            int maxGridX = 12,
            int minGridZ = -12,
            int maxGridZ = 12)
        {
            ConfigureGridBounds(cellSizeMeters, minGridX, maxGridX, minGridZ, maxGridZ);
        }

        public void ConfigureGridBounds(
            float cellSizeMeters,
            int minGridX,
            int maxGridX,
            int minGridZ,
            int maxGridZ)
        {
            CellSizeMeters = cellSizeMeters > 0.1f ? cellSizeMeters : 4.0f;
            MinGridX = Math.Min(minGridX, maxGridX);
            MaxExclusiveGridX = Math.Max(minGridX, maxGridX) + 1;
            MinGridZ = Math.Min(minGridZ, maxGridZ);
            MaxExclusiveGridZ = Math.Max(minGridZ, maxGridZ) + 1;
        }

        public void Configure(
            float cellSizeMeters,
            float worldMinX,
            float worldMaxX,
            float worldMinZ,
            float worldMaxZ)
        {
            CellSizeMeters = cellSizeMeters > 0.1f ? cellSizeMeters : 4.0f;
            int minX = (int)Math.Ceiling((worldMinX + CellSizeMeters * 0.5f) / CellSizeMeters);
            int maxX = (int)Math.Floor((worldMaxX - CellSizeMeters * 0.5f) / CellSizeMeters);
            int minZ = (int)Math.Ceiling((worldMinZ + CellSizeMeters * 0.5f) / CellSizeMeters);
            int maxZ = (int)Math.Floor((worldMaxZ - CellSizeMeters * 0.5f) / CellSizeMeters);
            ConfigureGridBounds(CellSizeMeters, minX, maxX, minZ, maxZ);
        }

        public bool IsWithinBounds(GridFootprint fp)
        {
            return fp.GridX >= MinGridX
                && fp.MaxExclusiveX <= MaxExclusiveGridX
                && fp.GridZ >= MinGridZ
                && fp.MaxExclusiveZ <= MaxExclusiveGridZ;
        }

        public GridCoord WorldToGridCoord(float worldX, float worldZ)
        {
            int gx = (int)Math.Round(worldX / CellSizeMeters, MidpointRounding.AwayFromZero);
            int gz = (int)Math.Round(worldZ / CellSizeMeters, MidpointRounding.AwayFromZero);
            return new GridCoord(gx, gz);
        }

        public bool CanPlace(GridFootprint fp)
        {
            if (!IsWithinBounds(fp))
            {
                return false;
            }

            for (int x = fp.GridX; x < fp.MaxExclusiveX; x++)
            {
                for (int z = fp.GridZ; z < fp.MaxExclusiveZ; z++)
                {
                    if (_cellLookup.ContainsKey(new GridCoord(x, z)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool TryOccupy(GridOccupantType occupantType, int entityId, string label, GridFootprint fp)
        {
            var key = (occupantType, entityId);
            if (_entityLookup.ContainsKey(key))
            {
                return false;
            }

            if (!CanPlace(fp))
            {
                return false;
            }

            var record = new GridOccupancyRecord(occupantType, entityId, label, fp);
            _entityLookup[key] = record;

            for (int x = fp.GridX; x < fp.MaxExclusiveX; x++)
            {
                for (int z = fp.GridZ; z < fp.MaxExclusiveZ; z++)
                {
                    _cellLookup[new GridCoord(x, z)] = record;
                }
            }

            return true;
        }

        public bool Release(GridOccupantType occupantType, int entityId)
        {
            var key = (occupantType, entityId);
            if (!_entityLookup.TryGetValue(key, out var record))
            {
                return false;
            }

            _entityLookup.Remove(key);
            var fp = record.Footprint;
            for (int x = fp.GridX; x < fp.MaxExclusiveX; x++)
            {
                for (int z = fp.GridZ; z < fp.MaxExclusiveZ; z++)
                {
                    _cellLookup.Remove(new GridCoord(x, z));
                }
            }

            return true;
        }

        public bool TryGetEntityFootprint(GridOccupantType occupantType, int entityId, out GridFootprint footprint)
        {
            if (_entityLookup.TryGetValue((occupantType, entityId), out var record))
            {
                footprint = record.Footprint;
                return true;
            }

            footprint = default;
            return false;
        }

        public bool TryGetOccupantAt(int gridX, int gridZ, out GridOccupancyRecord record)
        {
            return _cellLookup.TryGetValue(new GridCoord(gridX, gridZ), out record);
        }

        /// <summary>
        /// 从期望起点附近由近及远确定性搜索一块满足 W×H 的不重叠合法空位。
        /// </summary>
        public bool TryFindFreeFootprint(
            int widthCells,
            int heightCells,
            int preferredGridX,
            int preferredGridZ,
            out GridFootprint result)
        {
            int w = Math.Max(1, widthCells);
            int h = Math.Max(1, heightCells);
            int maxRadius = Math.Max(MaxExclusiveGridX - MinGridX, MaxExclusiveGridZ - MinGridZ);

            for (int r = 0; r <= maxRadius; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dz) != r)
                        {
                            continue;
                        }

                        var candidate = new GridFootprint(preferredGridX + dx, preferredGridZ + dz, w, h);
                        if (CanPlace(candidate))
                        {
                            result = candidate;
                            return true;
                        }
                    }
                }
            }

            result = default;
            return false;
        }

        public void Clear()
        {
            _cellLookup.Clear();
            _entityLookup.Clear();
        }
    }
}
