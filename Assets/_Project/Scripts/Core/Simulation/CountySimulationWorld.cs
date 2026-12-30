using System;
using System.Collections.Generic;
using MingCounty.Core.Agriculture;
using MingCounty.Core.Finance;
using MingCounty.Core.Grid;
using MingCounty.Core.Population;
using MingCounty.Core.Time;

namespace MingCounty.Core.Simulation
{
    public enum WorldEventSeverity
    {
        Info = 0,
        Warning = 1,
        Major = 2
    }

    public readonly struct WorldEventRecord
    {
        public int Day { get; }
        public string Category { get; }
        public WorldEventSeverity Severity { get; }
        public string Message { get; }

        public WorldEventRecord(int day, string category, WorldEventSeverity severity, string message)
        {
            Day = day;
            Category = category ?? "System";
            Severity = severity;
            Message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// 每日轻量级历史统计摘要（供方案 A 正向时间轴刻度轨与历史日统计回看使用）。
    /// </summary>
    public readonly struct DailySnapshot
    {
        public int Day { get; }
        public CalendarDate Date { get; }
        public int TotalPopulation { get; }
        public int TotalHouseholds { get; }
        public int HomelessHouseholds { get; }
        public int StarvingHouseholds { get; }
        public float TotalFoodStored { get; }
        public int UnassignedCount { get; }
        public int AssignedWorkerCount { get; }
        public int FarmlandCount { get; }
        public int AssignedFarmers { get; }
        public float CountyBalance { get; }
        public float CountyNetDeltaToday { get; }
        public int EventsTodayCount { get; }
        public bool HasMajorEvent { get; }

        public DailySnapshot(
            int day,
            CalendarDate date,
            int totalPopulation,
            int totalHouseholds,
            int homelessHouseholds,
            int starvingHouseholds,
            float totalFoodStored,
            int unassignedCount,
            int assignedWorkerCount,
            int farmlandCount,
            int assignedFarmers,
            float countyBalance,
            float countyNetDeltaToday,
            int eventsTodayCount,
            bool hasMajorEvent)
        {
            Day = day;
            Date = date;
            TotalPopulation = totalPopulation;
            TotalHouseholds = totalHouseholds;
            HomelessHouseholds = homelessHouseholds;
            StarvingHouseholds = starvingHouseholds;
            TotalFoodStored = totalFoodStored;
            UnassignedCount = unassignedCount;
            AssignedWorkerCount = assignedWorkerCount;
            FarmlandCount = farmlandCount;
            AssignedFarmers = assignedFarmers;
            CountyBalance = countyBalance;
            CountyNetDeltaToday = countyNetDeltaToday;
            EventsTodayCount = eventsTodayCount;
            HasMajorEvent = hasMajorEvent;
        }
    }

    /// <summary>
    /// R1 系统模块组合开关（支持单测居民或三系统联调）。
    /// </summary>
    public sealed class SystemFeatureFlags
    {
        public bool ResidentEnabled { get; set; } = true;
        public bool AgricultureEnabled { get; set; } = true;
        public bool FinanceEnabled { get; set; } = true;
    }

    /// <summary>
    /// 纯 C# 县域模拟世界协调器：
    /// 统一装配 Time / Population / Agriculture / Finance，按 PRD 冻结顺序执行确定性日结，并维护轻量级日历史与事件日志。
    /// </summary>
    public sealed class CountySimulationWorld
    {
        private const int MaxEventLogCount = 4000;

        private readonly List<DailySnapshot> _dailyHistory = new List<DailySnapshot>();
        private readonly List<WorldEventRecord> _eventLog = new List<WorldEventRecord>();
        private int _eventsRecordedInCurrentDay;
        private bool _majorEventInCurrentDay;

        public ulong Seed { get; }
        public DeterministicRng Rng { get; }
        public GameClock Clock { get; }
        public UnitGridMap Grid { get; }
        public SystemFeatureFlags Flags { get; }
        public PopulationSystem Population { get; }
        public FinanceSystem Finance { get; }
        public AgricultureSystem Agriculture { get; }

        public IReadOnlyList<DailySnapshot> DailyHistory => _dailyHistory;
        public IReadOnlyList<WorldEventRecord> EventLog => _eventLog;

        public event Action<DailySnapshot> OnDayCompleted;
        public event Action<WorldEventRecord> OnWorldEventLogged;

        public CountySimulationWorld(
            ulong seed = 13680101UL,
            ResidentRulesConfig residentRules = null,
            AgricultureRulesConfig agricultureRules = null,
            FinanceRulesConfig financeRules = null,
            SystemFeatureFlags featureFlags = null,
            IProfessionDecisionPolicy professionPolicy = null,
            int startYear = 1,
            int startMonth = 1,
            int startDay = 1,
            float defaultTimeScale = 0f,
            float gridCellSizeMeters = 4.0f,
            int minGridX = -12,
            int maxGridX = 12,
            int minGridZ = -12,
            int maxGridZ = 12)
        {
            Seed = seed;
            Rng = new DeterministicRng(seed);
            Flags = featureFlags ?? new SystemFeatureFlags();
            Grid = new UnitGridMap(gridCellSizeMeters, minGridX, maxGridX, minGridZ, maxGridZ);

            var resolvedResidentRules = residentRules != null ? residentRules.Clone() : new ResidentRulesConfig();
            Clock = new GameClock(
                startYear,
                startMonth,
                startDay,
                resolvedResidentRules.DaysPerMonth,
                resolvedResidentRules.MonthsPerYear,
                resolvedResidentRules.SecondsPerGameDayAt1x,
                defaultTimeScale);

            Population = new PopulationSystem(resolvedResidentRules, professionPolicy);
            Finance = new FinanceSystem(financeRules);
            Agriculture = new AgricultureSystem(Population, Finance, agricultureRules, Grid);

            WireCrossSystemBindings();
        }

        private void WireCrossSystemBindings()
        {
            Population.OnHouseholdCreated += evt =>
            {
                Finance.EnsureHouseholdAccount(evt.HouseholdId);
                if (evt.IsRefugee)
                {
                    LogEvent(evt.Day, "居民", WorldEventSeverity.Info,
                        $"接纳流民户「{evt.HouseholdName}」（{(evt.HouseId.HasValue ? $"入住房#{evt.HouseId.Value}" : "无房")}）");
                }
            };

            Population.OnHouseholdDissolved += evt =>
            {
                Finance.RemoveHouseholdAccount(evt.HouseholdId);
                LogEvent(evt.Day, "居民", WorldEventSeverity.Major,
                    $"「{evt.HouseholdName}」已无存活成员，空户注销" +
                    (evt.HouseId.HasValue ? $"并释放房屋#{evt.HouseId.Value}" : string.Empty));
            };

            Population.OnResidentAgedUpToAdult += evt =>
            {
                LogEvent(evt.Day, "居民", WorldEventSeverity.Major,
                    $"{evt.ResidentName} 满 15 岁成年，转为无业（Unassigned）");
            };

            Population.OnResidentAgedUpToElder += evt =>
            {
                LogEvent(evt.Day, "居民", WorldEventSeverity.Info,
                    $"{evt.ResidentName} 步入老年（Elder）");
            };

            Population.OnResidentBorn += evt =>
            {
                LogEvent(evt.Day, "居民", WorldEventSeverity.Major,
                    $"本地繁衍：{evt.ResidentName} 诞生（0 岁未成年）");
            };

            Population.OnResidentLost += evt =>
            {
                Agriculture.CleanupInvalidWorkers();
                string reasonText = evt.Reason == ResidentLossReason.Starvation ? "断粮减员" : "高龄寿终";
                LogEvent(evt.Day, "居民", WorldEventSeverity.Major,
                    $"{evt.ResidentName}（{ResidentRulesConfig.GetAgeStageDisplayName(evt.AgeStage)}/{ResidentRulesConfig.GetProfessionDisplayName(evt.Profession)}）因{reasonText}离世");
            };

            Population.OnHouseholdStarvationChanged += evt =>
            {
                if (evt.CurrentStarvationDays == 1)
                {
                    LogEvent(evt.Day, "居民", WorldEventSeverity.Warning,
                        $"「{evt.HouseholdName}」开始断粮（第 1 天）");
                }
                else if (evt.CurrentStarvationDays == Population.Rules.StarvationGraceDays)
                {
                    LogEvent(evt.Day, "居民", WorldEventSeverity.Warning,
                        $"「{evt.HouseholdName}」已连续断粮 {evt.CurrentStarvationDays} 天，明日将开始减员！");
                }
                else if (evt.CurrentStarvationDays == 0 && evt.PreviousStarvationDays > 0)
                {
                    LogEvent(evt.Day, "居民", WorldEventSeverity.Info,
                        $"「{evt.HouseholdName}」恢复供粮，断粮计数清零");
                }
            };

            Population.OnProfessionChanged += evt =>
            {
                Agriculture.CleanupInvalidWorkers();
                if (evt.IsForced)
                {
                    LogEvent(evt.Day, "居民", WorldEventSeverity.Info,
                        $"强制指派：{evt.ResidentName} 职业 {ResidentRulesConfig.GetProfessionDisplayName(evt.OldProfession)} -> {ResidentRulesConfig.GetProfessionDisplayName(evt.NewProfession)}");
                }
            };

            Population.OnHouseRemoved += houseId =>
            {
                Grid.Release(GridOccupantType.House, houseId);
            };

            Agriculture.OnHarvestCompleted += evt =>
            {
                LogEvent(evt.Day, "农业", WorldEventSeverity.Major,
                    $"农田#{evt.PlotId}({evt.WidthCells}x{evt.HeightCells}格)收获（{evt.WorkerCount}名农工）：总产 {evt.GrossGrain:F1} 粮，农户自留 {evt.KeepGrain:F1} 粮，收租折银 +{evt.RentCoin:F1}");
            };

            Finance.OnCountyBalanceDepleted += (day, balance) =>
            {
                LogEvent(day, "金融", WorldEventSeverity.Major,
                    $"县库资金已耗尽（余额 {balance:F1} {Finance.Rules.CurrencyDisplayName}）");
            };
        }

        /// <summary>
        /// 在初始场景或预设装配完毕后记录开局基准快照（Day 0），便于时间轴对比演化起点。
        /// </summary>
        public DailySnapshot CaptureBaselineSnapshot()
        {
            var snap = BuildSnapshot(dayIndex: 0, Clock.CurrentDate);
            if (_dailyHistory.Count == 0)
            {
                _dailyHistory.Add(snap);
            }
            else
            {
                _dailyHistory[0] = snap;
            }

            return snap;
        }

        /// <summary>
        /// 实时帧推进入口：按当前倍速累加器决定今日是否执行日结。
        /// </summary>
        public int TickRealTime(float deltaTime)
        {
            int daysToStep = Clock.AccumulateRealTime(deltaTime);
            if (daysToStep > 0)
            {
                AdvanceDays(daysToStep);
            }

            return daysToStep;
        }

        /// <summary>
        /// 确定性离散天数步进：严格按 PRD 5.1 固定顺序逐日结算。
        /// </summary>
        public void AdvanceDays(int days)
        {
            if (days <= 0)
            {
                return;
            }

            if (_dailyHistory.Count == 0)
            {
                CaptureBaselineSnapshot();
            }

            for (int i = 0; i < days; i++)
            {
                int simDay = Clock.TotalDaysElapsed + 1;
                _eventsRecordedInCurrentDay = 0;
                _majorEventInCurrentDay = false;

                Finance.BeginDay();
                Population.SetCurrentDay(simDay);

                // Step 0: 农业日结（若启用，固定早于居民食物日结）
                if (Flags.AgricultureEnabled && Flags.ResidentEnabled)
                {
                    Agriculture.StepDaily(simDay, creditFinance: Flags.FinanceEnabled);
                }

                // Step 1 ~ 6: 居民系统每日 6 步确定性结算
                if (Flags.ResidentEnabled)
                {
                    Population.StepDaily(simDay, Rng);
                }

                // 推进历法并写入当日轻量级历史快照
                CalendarDate newDate = Clock.AdvanceOneDay();
                var snapshot = BuildSnapshot(simDay, newDate);
                _dailyHistory.Add(snapshot);
                OnDayCompleted?.Invoke(snapshot);
            }
        }

        public DailySnapshot GetCurrentSnapshot()
        {
            return BuildSnapshot(Clock.TotalDaysElapsed, Clock.CurrentDate);
        }

        public List<WorldEventRecord> GetEventsForDay(int day)
        {
            var result = new List<WorldEventRecord>();
            for (int i = 0; i < _eventLog.Count; i++)
            {
                if (_eventLog[i].Day == day)
                {
                    result.Add(_eventLog[i]);
                }
            }

            return result;
        }

        public void LogManualEvent(string category, string message, WorldEventSeverity severity = WorldEventSeverity.Info)
        {
            LogEvent(Math.Max(1, Clock.CurrentDayNumber), category, severity, message);
        }

        private void LogEvent(int day, string category, WorldEventSeverity severity, string message)
        {
            var record = new WorldEventRecord(day, category, severity, message);
            _eventLog.Add(record);
            if (_eventLog.Count > MaxEventLogCount)
            {
                _eventLog.RemoveRange(0, _eventLog.Count - MaxEventLogCount);
            }

            _eventsRecordedInCurrentDay++;
            if (severity == WorldEventSeverity.Major)
            {
                _majorEventInCurrentDay = true;
            }

            OnWorldEventLogged?.Invoke(record);
        }

        private DailySnapshot BuildSnapshot(int dayIndex, CalendarDate date)
        {
            PopulationSummary pop = Population.GetSummary();
            return new DailySnapshot(
                dayIndex,
                date,
                pop.TotalPopulation,
                pop.ActiveHouseholds,
                pop.HomelessHouseholds,
                pop.StarvingHouseholds,
                pop.TotalFoodStored,
                pop.UnassignedCount,
                pop.AssignedWorkerCount,
                Agriculture.Plots.Count,
                Agriculture.GetTotalAssignedWorkers(),
                Finance.CountyBalance,
                Finance.CountyNetDeltaToday,
                _eventsRecordedInCurrentDay,
                _majorEventInCurrentDay);
        }
    }
}
