using System;

namespace MingCounty.Core.Time
{
    /// <summary>
    /// 历法日期值对象（默认 1 年 = 12 月 = 360 天，每月 30 天）。
    /// </summary>
    public readonly struct CalendarDate : IEquatable<CalendarDate>
    {
        public int Year { get; }
        public int Month { get; }
        public int Day { get; }
        public int TotalDaysElapsed { get; }
        public int DisplayDay => TotalDaysElapsed + 1;

        public CalendarDate(int year, int month, int day, int totalDaysElapsed)
        {
            Year = year;
            Month = month;
            Day = day;
            TotalDaysElapsed = totalDaysElapsed;
        }

        public static CalendarDate FromElapsedDays(
            int totalDaysElapsed,
            int startYear = 1,
            int startMonth = 1,
            int startDay = 1,
            int daysPerMonth = 30,
            int monthsPerYear = 12)
        {
            if (daysPerMonth <= 0) daysPerMonth = 30;
            if (monthsPerYear <= 0) monthsPerYear = 12;

            int daysPerYear = daysPerMonth * monthsPerYear;
            int baseOffset = Math.Max(0, startYear - 1) * daysPerYear
                           + Math.Max(0, startMonth - 1) * daysPerMonth
                           + Math.Max(0, startDay - 1);
            int absoluteDays = baseOffset + Math.Max(0, totalDaysElapsed);

            int year = (absoluteDays / daysPerYear) + 1;
            int dayInYear = absoluteDays % daysPerYear;
            int month = (dayInYear / daysPerMonth) + 1;
            int day = (dayInYear % daysPerMonth) + 1;

            return new CalendarDate(year, month, day, Math.Max(0, totalDaysElapsed));
        }

        public string ToChineseString()
        {
            return $"第 {Year} 年 {Month} 月 {Day} 日 (第 {DisplayDay} 天)";
        }

        public bool Equals(CalendarDate other)
        {
            return Year == other.Year && Month == other.Month && Day == other.Day && TotalDaysElapsed == other.TotalDaysElapsed;
        }

        public override bool Equals(object obj) => obj is CalendarDate other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Year;
                hash = (hash * 397) ^ Month;
                hash = (hash * 397) ^ Day;
                hash = (hash * 397) ^ TotalDaysElapsed;
                return hash;
            }
        }

        public override string ToString() => ToChineseString();
    }

    /// <summary>
    /// 纯 C# 时间推进底座：支持实时倍速累加（0x/1x/2x/4x/20x）与确定性离散天数步进。
    /// </summary>
    public sealed class GameClock
    {
        public int StartYear { get; private set; }
        public int StartMonth { get; private set; }
        public int StartDay { get; private set; }
        public int DaysPerMonth { get; private set; }
        public int MonthsPerYear { get; private set; }
        public int DaysPerYear => DaysPerMonth * MonthsPerYear;

        public float SecondsPerGameDayAt1x { get; set; }
        public float TimeScale { get; private set; }
        public int TotalDaysElapsed { get; private set; }
        public float AccumulatedSeconds { get; private set; }

        public bool IsPaused => TimeScale <= 0f;
        public int CurrentDayNumber => TotalDaysElapsed + 1;
        public CalendarDate CurrentDate => CalendarDate.FromElapsedDays(
            TotalDaysElapsed, StartYear, StartMonth, StartDay, DaysPerMonth, MonthsPerYear);

        public GameClock(
            int startYear = 1,
            int startMonth = 1,
            int startDay = 1,
            int daysPerMonth = 30,
            int monthsPerYear = 12,
            float secondsPerGameDayAt1x = 2.0f,
            float initialTimeScale = 0.0f)
        {
            Reset(startYear, startMonth, startDay, daysPerMonth, monthsPerYear, secondsPerGameDayAt1x, initialTimeScale);
        }

        public void Reset(
            int startYear = 1,
            int startMonth = 1,
            int startDay = 1,
            int daysPerMonth = 30,
            int monthsPerYear = 12,
            float secondsPerGameDayAt1x = 2.0f,
            float initialTimeScale = 0.0f)
        {
            StartYear = Math.Max(1, startYear);
            StartMonth = Math.Max(1, startMonth);
            StartDay = Math.Max(1, startDay);
            DaysPerMonth = Math.Max(1, daysPerMonth);
            MonthsPerYear = Math.Max(1, monthsPerYear);
            SecondsPerGameDayAt1x = Math.Max(0.05f, secondsPerGameDayAt1x);
            TimeScale = Math.Max(0f, initialTimeScale);
            TotalDaysElapsed = 0;
            AccumulatedSeconds = 0f;
        }

        public void SetTimeScale(float scale)
        {
            TimeScale = Math.Max(0f, scale);
        }

        /// <summary>
        /// 按实时帧间隔累计时间，返回本次需要执行的完整日结天数（不自动改写 TotalDaysElapsed，由调度器按天消费）。
        /// </summary>
        public int AccumulateRealTime(float deltaTime)
        {
            if (deltaTime <= 0f || TimeScale <= 0f || SecondsPerGameDayAt1x <= 0f)
            {
                return 0;
            }

            AccumulatedSeconds += deltaTime * TimeScale;
            int wholeDays = (int)(AccumulatedSeconds / SecondsPerGameDayAt1x);
            if (wholeDays > 0)
            {
                AccumulatedSeconds -= wholeDays * SecondsPerGameDayAt1x;
            }

            return wholeDays;
        }

        /// <summary>
        /// 推进 1 天计数，返回推进后的新日期。
        /// </summary>
        public CalendarDate AdvanceOneDay()
        {
            TotalDaysElapsed += 1;
            return CurrentDate;
        }
    }
}
