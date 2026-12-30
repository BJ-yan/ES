using System;
using System.Collections.Generic;
using System.Linq;
using MingCounty.Core.Finance;
using MingCounty.Core.Grid;
using MingCounty.Core.Population;

namespace MingCounty.Core.Agriculture
{
    /// <summary>
    /// 农业系统 v0.1 全局规则配置（支持 D-09 自定义 M×N 单位格参数化缩放）。
    /// </summary>
    public sealed class AgricultureRulesConfig
    {
        public float CellSizeMeters { get; set; } = 4.0f;
        public float PlotBuildCostBaseCoin { get; set; } = 0.0f;
        public float PlotBuildCostPerCellCoin { get; set; } = 20.0f;
        public int MinPlotWidthCells { get; set; } = 1;
        public int MaxPlotWidthCells { get; set; } = 6;
        public int MinPlotHeightCells { get; set; } = 1;
        public int MaxPlotHeightCells { get; set; } = 6;
        public int DefaultPlotWidthCells { get; set; } = 1;
        public int DefaultPlotHeightCells { get; set; } = 1;

        public float MaxWorkersBase { get; set; } = 0.0f;
        public float MaxWorkersPerCell { get; set; } = 1.0f;
        public int MinWorkersPerPlot { get; set; } = 1;

        public int HarvestCycleDays { get; set; } = 30;
        public float GrainPerWorkerPerHarvest { get; set; } = 60.0f;
        public float GrainPerCellBonusPerHarvest { get; set; } = 0.0f;
        public float AdultEfficiency { get; set; } = 1.0f;
        public float ElderEfficiency { get; set; } = 0.5f;
        public float DefaultFarmRentRate { get; set; } = 0.30f;
        public float MinFarmRentRate { get; set; } = 0.0f;
        public float MaxFarmRentRate { get; set; } = 0.90f;
        public float RentGrainToCoinRate { get; set; } = 1.0f;

        /// <summary>
        /// 兼容单格口径的便捷属性（映射到 1×1 开垦费）。
        /// </summary>
        public float PlotBuildCostCoin
        {
            get => CalculateBuildCost(1, 1);
            set
            {
                PlotBuildCostBaseCoin = 0f;
                PlotBuildCostPerCellCoin = value;
            }
        }

        public float CostPerCellCoin
        {
            get => PlotBuildCostPerCellCoin;
            set => PlotBuildCostPerCellCoin = value;
        }

        /// <summary>
        /// 按收获进度映射 3 阶段稻田生长状态（0=插秧蓄水 0~33%, 1=拔节生长 34~79%, 2=秋熟丰收 80~100%）。
        /// </summary>
        public int EvaluateGrowthStage(FarmlandPlotState plot)
        {
            if (plot == null || !plot.HasWorkers || HarvestCycleDays <= 0)
            {
                return 0;
            }

            float progress = (float)plot.DaysSinceLastHarvest / HarvestCycleDays;
            if (progress >= 0.80f) return 2;
            if (progress > 0.333f) return 1;
            return 0;
        }

        public int MaxWorkersPerPlot
        {
            get => CalculateMaxWorkers(1, 1);
            set
            {
                MaxWorkersBase = 0f;
                MaxWorkersPerCell = Math.Max(1, value);
            }
        }

        public bool IsValidDimensions(int widthCells, int heightCells)
        {
            return widthCells >= MinPlotWidthCells
                && widthCells <= MaxPlotWidthCells
                && heightCells >= MinPlotHeightCells
                && heightCells <= MaxPlotHeightCells;
        }

        public float CalculateBuildCost(int widthCells, int heightCells)
        {
            int area = Math.Max(1, widthCells) * Math.Max(1, heightCells);
            return Math.Max(0f, PlotBuildCostBaseCoin + PlotBuildCostPerCellCoin * area);
        }

        public int CalculateMaxWorkers(int widthCells, int heightCells)
        {
            int area = Math.Max(1, widthCells) * Math.Max(1, heightCells);
            int computed = (int)Math.Floor(MaxWorkersBase + MaxWorkersPerCell * area);
            return Math.Max(Math.Max(1, MinWorkersPerPlot), computed);
        }

        public AgricultureRulesConfig Clone()
        {
            return (AgricultureRulesConfig)MemberwiseClone();
        }
    }

    /// <summary>
    /// 农田槽位核心状态（含统一单位格 M×N 占位信息）。
    /// </summary>
    public sealed class FarmlandPlotState
    {
        public int PlotId { get; }
        public GridFootprint Footprint { get; }
        public int WidthCells => Footprint.WidthCells;
        public int HeightCells => Footprint.HeightCells;
        public int AreaCells => Footprint.AreaCells;
        public float BuildCostPaid { get; }
        public int MaxWorkers { get; set; }
        public List<int> AssignedResidentIds { get; } = new List<int>();
        public int DaysSinceLastHarvest { get; set; }
        public float TotalGrainProduced { get; set; }

        public bool HasWorkers => AssignedResidentIds.Count > 0;

        public FarmlandPlotState(int plotId, GridFootprint footprint, int maxWorkers, float buildCostPaid = 0f)
        {
            PlotId = plotId;
            Footprint = footprint;
            MaxWorkers = Math.Max(1, maxWorkers);
            BuildCostPaid = buildCostPaid;
        }
    }

    public readonly struct HarvestCompletedEvent
    {
        public int Day { get; }
        public int PlotId { get; }
        public int WidthCells { get; }
        public int HeightCells { get; }
        public float GrossGrain { get; }
        public float RentGrain { get; }
        public float KeepGrain { get; }
        public float RentCoin { get; }
        public int WorkerCount { get; }

        public HarvestCompletedEvent(
            int day,
            int plotId,
            int widthCells,
            int heightCells,
            float grossGrain,
            float rentGrain,
            float keepGrain,
            float rentCoin,
            int workerCount)
        {
            Day = day;
            PlotId = plotId;
            WidthCells = widthCells;
            HeightCells = heightCells;
            GrossGrain = grossGrain;
            RentGrain = rentGrain;
            KeepGrain = keepGrain;
            RentCoin = rentCoin;
            WorkerCount = workerCount;
        }
    }

    public enum FarmlandBuildFailureReason
    {
        None = 0,
        InvalidDimensions = 1,
        OutOfBounds = 2,
        OverlapsExisting = 3,
        InsufficientFunds = 4,
        NoFreeSpace = 5
    }

    public readonly struct FarmlandBuildValidation
    {
        public bool IsValid { get; }
        public FarmlandBuildFailureReason FailureReason { get; }
        public GridFootprint Footprint { get; }
        public float BuildCostCoin { get; }
        public int MaxWorkers { get; }
        public string Message { get; }

        public FarmlandBuildValidation(
            bool isValid,
            FarmlandBuildFailureReason failureReason,
            GridFootprint footprint,
            float buildCostCoin,
            int maxWorkers,
            string message)
        {
            IsValid = isValid;
            FailureReason = failureReason;
            Footprint = footprint;
            BuildCostCoin = buildCostCoin;
            MaxWorkers = maxWorkers;
            Message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// 农业系统 v0.1 核心纯 C# 模拟器：
    /// 负责基于统一 UnitGridMap 校验并扣县库开垦自定义 M×N 农田、绑定存活 Farmer 耕种、30 天周期收获并按收租率分成。
    /// </summary>
    public sealed class AgricultureSystem
    {
        private readonly PopulationSystem _population;
        private readonly FinanceSystem _finance;
        private readonly UnitGridMap _grid;
        private readonly Dictionary<int, FarmlandPlotState> _plots = new Dictionary<int, FarmlandPlotState>();

        private int _nextPlotId = 1;

        public AgricultureRulesConfig Rules { get; }
        public float FarmRentRate { get; private set; }
        public IReadOnlyDictionary<int, FarmlandPlotState> Plots => _plots;

        public event Action<FarmlandPlotState> OnFarmlandBuilt;
        public event Action<int> OnFarmlandRemoved;
        public event Action<int, int> OnFarmerAssigned;
        public event Action<int, int> OnFarmerUnassigned;
        public event Action<HarvestCompletedEvent> OnHarvestCompleted;

        public AgricultureSystem(
            PopulationSystem population,
            FinanceSystem finance,
            AgricultureRulesConfig rules = null,
            UnitGridMap grid = null)
        {
            _population = population ?? throw new ArgumentNullException(nameof(population));
            _finance = finance ?? throw new ArgumentNullException(nameof(finance));
            Rules = rules != null ? rules.Clone() : new AgricultureRulesConfig();
            _grid = grid;
            SetFarmRentRate(Rules.DefaultFarmRentRate);
        }

        public void SetFarmRentRate(float rate)
        {
            if (rate < Rules.MinFarmRentRate) rate = Rules.MinFarmRentRate;
            if (rate > Rules.MaxFarmRentRate) rate = Rules.MaxFarmRentRate;
            FarmRentRate = rate;
        }

        /// <summary>
        /// 校验指定 M×N 网格占位是否满足尺寸上限、地图边界、防重叠及县库资金要求（供 3D 框选实时预览与落田前复用）。
        /// </summary>
        public FarmlandBuildValidation ValidateBuildFarmland(GridFootprint footprint, bool checkFinance = true)
        {
            float cost = Rules.CalculateBuildCost(footprint.WidthCells, footprint.HeightCells);
            int maxWorkers = Rules.CalculateMaxWorkers(footprint.WidthCells, footprint.HeightCells);

            if (!Rules.IsValidDimensions(footprint.WidthCells, footprint.HeightCells))
            {
                return new FarmlandBuildValidation(
                    false,
                    FarmlandBuildFailureReason.InvalidDimensions,
                    footprint,
                    cost,
                    maxWorkers,
                    $"尺寸 {footprint.WidthCells}x{footprint.HeightCells} 超出允许范围 ({Rules.MinPlotWidthCells}~{Rules.MaxPlotWidthCells} × {Rules.MinPlotHeightCells}~{Rules.MaxPlotHeightCells})");
            }

            if (_grid != null)
            {
                if (!_grid.IsWithinBounds(footprint))
                {
                    return new FarmlandBuildValidation(
                        false,
                        FarmlandBuildFailureReason.OutOfBounds,
                        footprint,
                        cost,
                        maxWorkers,
                        "框选区域超出地图边界");
                }

                if (!_grid.CanPlace(footprint))
                {
                    return new FarmlandBuildValidation(
                        false,
                        FarmlandBuildFailureReason.OverlapsExisting,
                        footprint,
                        cost,
                        maxWorkers,
                        "与已有建筑或农田占格重叠");
                }
            }

            if (checkFinance && !_finance.CanAffordCounty(cost))
            {
                return new FarmlandBuildValidation(
                    false,
                    FarmlandBuildFailureReason.InsufficientFunds,
                    footprint,
                    cost,
                    maxWorkers,
                    $"县库银钱不足（需 {cost:F0}，余额 {_finance.GetCountyBalance():F0}）");
            }

            return new FarmlandBuildValidation(
                true,
                FarmlandBuildFailureReason.None,
                footprint,
                cost,
                maxWorkers,
                $"可开垦 {footprint.WidthCells}x{footprint.HeightCells}（{footprint.AreaCells}格 · 耗银 {cost:F0} · 容农工 {maxWorkers}）");
        }

        /// <summary>
        /// 按默认尺寸开垦 1 块农田。
        /// </summary>
        public FarmlandPlotState TryBuildFarmland(
            int currentDay = 1,
            bool chargeFinance = true,
            int? explicitPlotId = null,
            int? customMaxWorkers = null)
        {
            return TryBuildFarmland(
                Rules.DefaultPlotWidthCells,
                Rules.DefaultPlotHeightCells,
                explicitFootprint: null,
                currentDay: currentDay,
                chargeFinance: chargeFinance,
                explicitPlotId: explicitPlotId,
                customMaxWorkers: customMaxWorkers);
        }

        /// <summary>
        /// 按自定义 M×N 单位格开垦农田：先验尺寸与网格不重叠，再扣县库费用，最后占位创建。
        /// </summary>
        public FarmlandPlotState TryBuildFarmland(
            int widthCells,
            int heightCells,
            GridFootprint? explicitFootprint = null,
            int currentDay = 1,
            bool chargeFinance = true,
            int? explicitPlotId = null,
            int? customMaxWorkers = null,
            int preferredGridX = -2,
            int preferredGridZ = -3)
        {
            int w = explicitFootprint.HasValue ? explicitFootprint.Value.WidthCells : widthCells;
            int h = explicitFootprint.HasValue ? explicitFootprint.Value.HeightCells : heightCells;

            if (!Rules.IsValidDimensions(w, h))
            {
                return null;
            }

            GridFootprint resolvedFootprint;
            if (_grid != null)
            {
                if (explicitFootprint.HasValue)
                {
                    if (!_grid.CanPlace(explicitFootprint.Value))
                    {
                        return null;
                    }
                    resolvedFootprint = explicitFootprint.Value;
                }
                else
                {
                    if (!_grid.TryFindFreeFootprint(w, h, preferredGridX, preferredGridZ, out resolvedFootprint))
                    {
                        return null;
                    }
                }
            }
            else
            {
                resolvedFootprint = explicitFootprint ?? new GridFootprint(preferredGridX, preferredGridZ, w, h);
            }

            float cost = Rules.CalculateBuildCost(w, h);
            if (chargeFinance && !_finance.TrySpendCounty(cost, $"开垦农田({w}x{h}格)", currentDay))
            {
                return null;
            }

            int maxWorkers = customMaxWorkers.HasValue && customMaxWorkers.Value > 0
                ? customMaxWorkers.Value
                : Rules.CalculateMaxWorkers(w, h);

            return CreatePlotInternal(explicitPlotId, resolvedFootprint, maxWorkers, cost);
        }

        /// <summary>
        /// 场景预设初始化用：登记既有农田与初始绑定农民（不扣县库开垦费）。
        /// </summary>
        public FarmlandPlotState RegisterInitialPlot(
            int? explicitPlotId,
            int maxWorkers,
            IReadOnlyList<int> assignedResidentIds = null,
            GridFootprint? footprint = null)
        {
            GridFootprint fp;
            if (footprint.HasValue)
            {
                fp = footprint.Value;
            }
            else if (_grid != null && _grid.TryFindFreeFootprint(Rules.DefaultPlotWidthCells, Rules.DefaultPlotHeightCells, -2, -3, out var autoFp))
            {
                fp = autoFp;
            }
            else
            {
                fp = new GridFootprint(-2, -3, Rules.DefaultPlotWidthCells, Rules.DefaultPlotHeightCells);
            }

            int resolvedMaxWorkers = maxWorkers > 0
                ? maxWorkers
                : Rules.CalculateMaxWorkers(fp.WidthCells, fp.HeightCells);

            var plot = CreatePlotInternal(explicitPlotId, fp, resolvedMaxWorkers, buildCostPaid: 0f);
            if (assignedResidentIds != null)
            {
                for (int i = 0; i < assignedResidentIds.Count; i++)
                {
                    AssignFarmerToPlot(assignedResidentIds[i], plot.PlotId);
                }
            }

            return plot;
        }

        private FarmlandPlotState CreatePlotInternal(
            int? explicitPlotId,
            GridFootprint footprint,
            int maxWorkers,
            float buildCostPaid)
        {
            int plotId = AllocatePlotId(explicitPlotId);
            if (_grid != null)
            {
                _grid.TryOccupy(GridOccupantType.Farmland, plotId, $"农田#{plotId}({footprint.WidthCells}x{footprint.HeightCells})", footprint);
            }

            var plot = new FarmlandPlotState(plotId, footprint, maxWorkers, buildCostPaid);
            _plots[plotId] = plot;
            OnFarmlandBuilt?.Invoke(plot);
            return plot;
        }

        public bool RemoveFarmland(int plotId)
        {
            if (!_plots.TryGetValue(plotId, out var plot))
            {
                return false;
            }

            for (int i = plot.AssignedResidentIds.Count - 1; i >= 0; i--)
            {
                int residentId = plot.AssignedResidentIds[i];
                plot.AssignedResidentIds.RemoveAt(i);
                OnFarmerUnassigned?.Invoke(residentId, plotId);
            }

            _plots.Remove(plotId);
            _grid?.Release(GridOccupantType.Farmland, plotId);
            OnFarmlandRemoved?.Invoke(plotId);
            return true;
        }

        public bool AssignFarmerToPlot(int residentId, int plotId)
        {
            if (!_plots.TryGetValue(plotId, out var targetPlot))
            {
                return false;
            }

            if (!_population.TryGetResident(residentId, out var resident) ||
                !resident.IsAlive ||
                resident.Profession != ProfessionType.Farmer)
            {
                return false;
            }

            if (targetPlot.AssignedResidentIds.Contains(residentId))
            {
                return true;
            }

            if (targetPlot.AssignedResidentIds.Count >= targetPlot.MaxWorkers)
            {
                return false;
            }

            UnassignFarmer(residentId);
            targetPlot.AssignedResidentIds.Add(residentId);
            OnFarmerAssigned?.Invoke(residentId, plotId);
            return true;
        }

        public bool UnassignFarmer(int residentId)
        {
            foreach (var plot in _plots.Values)
            {
                if (plot.AssignedResidentIds.Remove(residentId))
                {
                    OnFarmerUnassigned?.Invoke(residentId, plot.PlotId);
                    return true;
                }
            }

            return false;
        }

        public int? FindAssignedPlotId(int residentId)
        {
            foreach (var plot in _plots.Values)
            {
                if (plot.AssignedResidentIds.Contains(residentId))
                {
                    return plot.PlotId;
                }
            }

            return null;
        }

        public int AutoAssignIdleFarmers()
        {
            CleanupInvalidWorkers();

            var busyFarmers = new HashSet<int>();
            foreach (var plot in _plots.Values)
            {
                for (int i = 0; i < plot.AssignedResidentIds.Count; i++)
                {
                    busyFarmers.Add(plot.AssignedResidentIds[i]);
                }
            }

            var idleFarmers = _population.GetSortedAliveResidents()
                .Where(r => r.Profession == ProfessionType.Farmer && !busyFarmers.Contains(r.ResidentId))
                .ToList();

            var sortedPlots = GetSortedPlots();
            int assignedCount = 0;

            for (int f = 0; f < idleFarmers.Count; f++)
            {
                int farmerId = idleFarmers[f].ResidentId;
                for (int p = 0; p < sortedPlots.Count; p++)
                {
                    var plot = sortedPlots[p];
                    if (plot.AssignedResidentIds.Count < plot.MaxWorkers)
                    {
                        if (AssignFarmerToPlot(farmerId, plot.PlotId))
                        {
                            assignedCount++;
                        }
                        break;
                    }
                }
            }

            return assignedCount;
        }

        public int CleanupInvalidWorkers()
        {
            int removed = 0;
            var sortedPlots = GetSortedPlots();

            for (int p = 0; p < sortedPlots.Count; p++)
            {
                var plot = sortedPlots[p];
                for (int i = plot.AssignedResidentIds.Count - 1; i >= 0; i--)
                {
                    int residentId = plot.AssignedResidentIds[i];
                    bool isValid = _population.TryGetResident(residentId, out var resident)
                        && resident.IsAlive
                        && resident.Profession == ProfessionType.Farmer;

                    if (!isValid)
                    {
                        plot.AssignedResidentIds.RemoveAt(i);
                        removed++;
                        OnFarmerUnassigned?.Invoke(residentId, plot.PlotId);
                    }
                }
            }

            return removed;
        }

        public void StepDaily(int currentDay, bool creditFinance = true)
        {
            CleanupInvalidWorkers();

            int cycleDays = Math.Max(1, Rules.HarvestCycleDays);
            var sortedPlots = GetSortedPlots();

            for (int p = 0; p < sortedPlots.Count; p++)
            {
                var plot = sortedPlots[p];
                if (plot.AssignedResidentIds.Count == 0)
                {
                    continue;
                }

                plot.DaysSinceLastHarvest += 1;
                if (plot.DaysSinceLastHarvest < cycleDays)
                {
                    continue;
                }

                plot.DaysSinceLastHarvest = 0;
                float plotGross = 0f;
                float plotRentGrain = 0f;
                float plotKeepGrain = 0f;
                float plotRentCoin = 0f;
                int workerCount = 0;

                // 可选地块面积附加产出按在岗农民均摊（v0.1 默认 0，预留给 Design v1.3.1 缩放公式）
                float perWorkerAreaBonus = Rules.GrainPerCellBonusPerHarvest > 0f && plot.AssignedResidentIds.Count > 0
                    ? (Rules.GrainPerCellBonusPerHarvest * plot.AreaCells) / plot.AssignedResidentIds.Count
                    : 0f;

                for (int w = 0; w < plot.AssignedResidentIds.Count; w++)
                {
                    if (!_population.TryGetResident(plot.AssignedResidentIds[w], out var farmer) || !farmer.IsAlive)
                    {
                        continue;
                    }

                    float efficiency = farmer.AgeStage == AgeStage.Elder
                        ? Rules.ElderEfficiency
                        : Rules.AdultEfficiency;

                    float grossGrain = (Rules.GrainPerWorkerPerHarvest * efficiency) + perWorkerAreaBonus;
                    float rentGrain = grossGrain * FarmRentRate;
                    float keepGrain = grossGrain - rentGrain;
                    float rentCoin = rentGrain * Rules.RentGrainToCoinRate;

                    _population.DeliverFoodToHousehold(farmer.HouseholdId, keepGrain);

                    plotGross += grossGrain;
                    plotRentGrain += rentGrain;
                    plotKeepGrain += keepGrain;
                    plotRentCoin += rentCoin;
                    workerCount++;
                }

                plot.TotalGrainProduced += plotGross;

                if (creditFinance && plotRentCoin > 0f)
                {
                    _finance.AddCountyIncome(plotRentCoin, $"农田#{plot.PlotId}({plot.WidthCells}x{plot.HeightCells})收租", currentDay);
                }

                OnHarvestCompleted?.Invoke(new HarvestCompletedEvent(
                    currentDay,
                    plot.PlotId,
                    plot.WidthCells,
                    plot.HeightCells,
                    plotGross,
                    plotRentGrain,
                    plotKeepGrain,
                    plotRentCoin,
                    workerCount));
            }
        }

        public List<FarmlandPlotState> GetSortedPlots()
        {
            return _plots.Values.OrderBy(p => p.PlotId).ToList();
        }

        public int GetTotalAssignedWorkers()
        {
            int count = 0;
            foreach (var plot in _plots.Values)
            {
                count += plot.AssignedResidentIds.Count;
            }

            return count;
        }

        public int GetTotalFarmlandCells()
        {
            int cells = 0;
            foreach (var plot in _plots.Values)
            {
                cells += plot.AreaCells;
            }

            return cells;
        }

        public bool TryGetPlot(int plotId, out FarmlandPlotState plot)
        {
            return _plots.TryGetValue(plotId, out plot);
        }

        private int AllocatePlotId(int? explicitId)
        {
            if (explicitId.HasValue && explicitId.Value > 0)
            {
                if (_plots.ContainsKey(explicitId.Value))
                {
                    throw new InvalidOperationException($"Duplicate farmland plot ID: {explicitId.Value}");
                }

                if (explicitId.Value >= _nextPlotId)
                {
                    _nextPlotId = explicitId.Value + 1;
                }

                return explicitId.Value;
            }

            while (_plots.ContainsKey(_nextPlotId))
            {
                _nextPlotId++;
            }

            return _nextPlotId++;
        }
    }
}
