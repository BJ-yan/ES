using System;
using System.Collections.Generic;

namespace MingCounty.Core.Finance
{
    public enum LedgerAccountType
    {
        CountyTreasury = 0,
        Household = 1
    }

    /// <summary>
    /// 金融系统 v0.1 全局规则配置（对应 CFG_FinanceV01Rules）。
    /// </summary>
    public sealed class FinanceRulesConfig
    {
        public string CurrencyDisplayName { get; set; } = "银钱";
        public float InitialCountyCoin { get; set; } = 500.0f;
        public float InitialHouseholdCoin { get; set; } = 0.0f;
        public bool AllowCountyDebt { get; set; } = false;
        public int MaxLedgerEntries { get; set; } = 2000;

        public FinanceRulesConfig Clone()
        {
            return (FinanceRulesConfig)MemberwiseClone();
        }
    }

    /// <summary>
    /// 财务收支流水条目。
    /// </summary>
    public readonly struct LedgerEntry
    {
        public int Day { get; }
        public LedgerAccountType AccountType { get; }
        public int AccountOwnerId { get; }
        public float Delta { get; }
        public float BalanceAfter { get; }
        public string Reason { get; }

        public LedgerEntry(
            int day,
            LedgerAccountType accountType,
            int accountOwnerId,
            float delta,
            float balanceAfter,
            string reason)
        {
            Day = day;
            AccountType = accountType;
            AccountOwnerId = accountOwnerId;
            Delta = delta;
            BalanceAfter = balanceAfter;
            Reason = reason ?? string.Empty;
        }
    }

    /// <summary>
    /// 金融系统 v0.1 核心纯 C# 账本：
    /// 管理单一货币（银钱）的县库账本、户内账本、防透支收支接口与流水日志。
    /// </summary>
    public sealed class FinanceSystem
    {
        private const float CoinEpsilon = 0.0001f;

        private readonly Dictionary<int, float> _householdBalances = new Dictionary<int, float>();
        private readonly List<LedgerEntry> _ledger = new List<LedgerEntry>();

        public FinanceRulesConfig Rules { get; }
        public float CountyBalance { get; private set; }
        public float TotalCountyIncome { get; private set; }
        public float TotalCountyExpense { get; private set; }
        public float CountyNetDeltaToday { get; private set; }

        public IReadOnlyDictionary<int, float> HouseholdBalances => _householdBalances;
        public IReadOnlyList<LedgerEntry> Ledger => _ledger;

        public event Action<float, float, string> OnCountyBalanceChanged;
        public event Action<int, float, float, string> OnHouseholdBalanceChanged;
        public event Action<int, float> OnCountyBalanceDepleted;

        public FinanceSystem(FinanceRulesConfig rules = null)
        {
            Rules = rules != null ? rules.Clone() : new FinanceRulesConfig();
            CountyBalance = Math.Max(0f, Rules.InitialCountyCoin);
        }

        public void BeginDay()
        {
            CountyNetDeltaToday = 0f;
        }

        public float GetCountyBalance() => CountyBalance;

        public bool CanAffordCounty(float amount)
        {
            if (amount <= 0f) return true;
            return Rules.AllowCountyDebt || CountyBalance + CoinEpsilon >= amount;
        }

        public bool TrySpendCounty(float amount, string reason, int currentDay = 1)
        {
            if (amount <= 0f)
            {
                return true;
            }

            if (!CanAffordCounty(amount))
            {
                return false;
            }

            float prev = CountyBalance;
            CountyBalance -= amount;
            if (!Rules.AllowCountyDebt && CountyBalance < 0f && CountyBalance > -CoinEpsilon)
            {
                CountyBalance = 0f;
            }

            TotalCountyExpense += amount;
            CountyNetDeltaToday -= amount;
            RecordLedger(currentDay, LedgerAccountType.CountyTreasury, 0, -amount, CountyBalance, reason);
            OnCountyBalanceChanged?.Invoke(-amount, CountyBalance, reason);

            if (prev > CoinEpsilon && CountyBalance <= CoinEpsilon)
            {
                OnCountyBalanceDepleted?.Invoke(currentDay, CountyBalance);
            }

            return true;
        }

        public void AddCountyIncome(float amount, string reason, int currentDay = 1)
        {
            if (amount <= 0f)
            {
                return;
            }

            CountyBalance += amount;
            TotalCountyIncome += amount;
            CountyNetDeltaToday += amount;
            RecordLedger(currentDay, LedgerAccountType.CountyTreasury, 0, amount, CountyBalance, reason);
            OnCountyBalanceChanged?.Invoke(amount, CountyBalance, reason);
        }

        public void ClearCountyBalance(string reason, int currentDay = 1)
        {
            if (Math.Abs(CountyBalance) <= CoinEpsilon)
            {
                CountyBalance = 0f;
                return;
            }

            float delta = -CountyBalance;
            CountyBalance = 0f;
            if (delta < 0f)
            {
                TotalCountyExpense += -delta;
            }
            CountyNetDeltaToday += delta;
            RecordLedger(currentDay, LedgerAccountType.CountyTreasury, 0, delta, CountyBalance, reason);
            OnCountyBalanceChanged?.Invoke(delta, CountyBalance, reason);
            OnCountyBalanceDepleted?.Invoke(currentDay, CountyBalance);
        }

        public void EnsureHouseholdAccount(int householdId, float? initialCoin = null)
        {
            if (householdId <= 0)
            {
                return;
            }

            if (!_householdBalances.ContainsKey(householdId))
            {
                _householdBalances[householdId] = Math.Max(0f, initialCoin ?? Rules.InitialHouseholdCoin);
            }
        }

        public void RemoveHouseholdAccount(int householdId)
        {
            _householdBalances.Remove(householdId);
        }

        public float GetHouseholdBalance(int householdId)
        {
            return _householdBalances.TryGetValue(householdId, out float bal) ? bal : 0f;
        }

        public void AddHouseholdCoin(int householdId, float amount, string reason, int currentDay = 1)
        {
            if (householdId <= 0 || amount <= 0f)
            {
                return;
            }

            EnsureHouseholdAccount(householdId);
            _householdBalances[householdId] += amount;
            float after = _householdBalances[householdId];
            RecordLedger(currentDay, LedgerAccountType.Household, householdId, amount, after, reason);
            OnHouseholdBalanceChanged?.Invoke(householdId, amount, after, reason);
        }

        public bool TrySpendHouseholdCoin(int householdId, float amount, string reason, int currentDay = 1)
        {
            if (householdId <= 0)
            {
                return false;
            }

            if (amount <= 0f)
            {
                return true;
            }

            EnsureHouseholdAccount(householdId);
            float current = _householdBalances[householdId];
            if (current + CoinEpsilon < amount)
            {
                return false;
            }

            float after = Math.Max(0f, current - amount);
            _householdBalances[householdId] = after;
            RecordLedger(currentDay, LedgerAccountType.Household, householdId, -amount, after, reason);
            OnHouseholdBalanceChanged?.Invoke(householdId, -amount, after, reason);
            return true;
        }

        private void RecordLedger(
            int day,
            LedgerAccountType accountType,
            int ownerId,
            float delta,
            float balanceAfter,
            string reason)
        {
            if (Math.Abs(delta) <= CoinEpsilon)
            {
                return;
            }

            _ledger.Add(new LedgerEntry(day, accountType, ownerId, delta, balanceAfter, reason));

            int maxEntries = Math.Max(10, Rules.MaxLedgerEntries);
            if (_ledger.Count > maxEntries)
            {
                _ledger.RemoveRange(0, _ledger.Count - maxEntries);
            }
        }
    }
}
