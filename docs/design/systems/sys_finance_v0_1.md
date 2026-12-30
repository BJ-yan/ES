# 系统策划案：金融系统 v0.1（Finance System · R1 起步版）

> **迭代归属**：R1（需求类型：**新增系统 · 最小起步版 v0.1**）  
> **维护小组**：Design 策划小组  
> **文档状态**：**v0.1 整编版** —— 已汇入 R1 总需求文档 [r1_requirements.md](../r1_requirements.md)  
> **定位**：仅搭建县库与户内货币两本最简账本及标准收支流水接口，支撑 R1 系统测试场景中“花钱开田、收租入库”的最小循环；铜钱/白银双币制、市场物价波动、官差俸禄、借贷与税目细分留待后续版本升级细化。

---

## 1. 系统边界（v0.1 做什么 / 不做什么）

- **v0.1 要做**：
  - 统一单一抽象货币单位（`Coin`，钱/银），管理 **县库资金（`CountyTreasury`）** 与 **户内资金（`HouseholdBalances`）**；
  - 提供标准扣款、入账、转账接口，拒绝余额不足的非法透支；
  - 记录按日期归档的收支流水（`LedgerEntry`），供系统测试场景与时间轴观测财政余额变化趋势。
- **v0.1 不做（后续升级细化）**：银钱比价、市场买卖定价、定期俸禄/军饷自动扣除、朝廷解运考成、官银借贷与利息。

---

## 2. 核心规则

1. **县库账户（官府财政）**：
   - 开局持有可配置的初始资金 `initialCountyCoin`（默认 `500`）；
   - 所有财政支出（如 R1 农业开垦农田）统一调用 `TrySpendCounty(amount, reason)`，余额不足返回失败；
   - 所有财政收入（如 R1 农业收租折银）统一调用 `AddCountyIncome(amount, reason)`。
2. **户内资金账户（预留家庭积累容器）**：
   - 按 `HouseholdId` 索引，新户创建时默认初始资金 `initialHouseholdCoin`（默认 `0`），户注销时清理对应账户；
   - 提供 `AddHouseholdCoin / TrySpendHouseholdCoin` 接口，R1 仅支持在测试面板观测与手动增减，为后续“余粮入市换货币”预留完整账本通道。
3. **财务流水与日统计**：
   - 每一笔非零收支写入 `LedgerEntry(Day, AccountType, AccountOwnerId, Delta, BalanceAfter, Reason)`；
   - 每日日结汇总当日财政净收支，纳入测试场景时间轴历史日统计摘要。

---

## 3. 数据结构与配置表（`MingCounty.Core.Finance`）

### 运行时状态
- `FinanceState`：
  - `CountyBalance (float)`
  - `HouseholdBalances (Dictionary<int, float>)`
  - `TotalCountyIncome (float)` / `TotalCountyExpense (float)`
  - `Ledger (List<LedgerEntry>)`

### 配置表 `CFG_FinanceV01Rules`
```json
{
  "currencyDisplayName": "银钱",
  "initialCountyCoin": 500.0,
  "initialHouseholdCoin": 0.0,
  "allowCountyDebt": false,
  "maxLedgerEntries": 2000
}
```

### 对外接口
- `GetCountyBalance()` / `TrySpendCounty(amount, reason)` / `AddCountyIncome(amount, reason)`
- `GetHouseholdBalance(householdId)` / `AddHouseholdCoin(householdId, amount, reason)` / `TrySpendHouseholdCoin(householdId, amount, reason)`
- `EnsureHouseholdAccount(householdId)` / `RemoveHouseholdAccount(householdId)`
- 事件：`OnCountyBalanceChanged(delta, balanceAfter, reason)`、`OnHouseholdBalanceChanged(householdId, delta, balanceAfter, reason)`
