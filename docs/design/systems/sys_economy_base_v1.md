# 系统策划案：基础经济系统 v1（Economy Base System · R2）

> **迭代归属**：R2（需求类型：**新增抽离系统** —— 行业生产通用基类底座）  
> **维护小组**：Design 策划小组  
> **归属总纲**：[r2_requirements.md](../r2_requirements.md)  
> **对应工程模块**：`MingCounty.Core.Economy`（纯 C# 无引擎依赖）

---

## 1. 设计目标

把所有生产类行业（R2 农业、未来手工业/织布坊/伐木场/矿冶/商铺）共有的 **「建造占地 → 人力配置 → 产量配置 → 生产周期推进 → 收获与民居/官府结算」** 沉淀为统一基类，让基础经济系统随着版本迭代一点点丰富，**新增任意新行业只需继承基类并覆写少量差异方法**，零改动居民、身份与金融系统。

---

## 2. 核心抽象模型

### 2.1 通用生产设施基类（`ProductionSiteBase`）
所有行业的地图实体共用同一套运行时基础状态：
- `SiteId (int)`、`IndustryId (string)`、`Footprint (GridFootprint)`（基于统一 `4.0m` 单位格）
- `Phase (ProductionPhase)`：`Fallow / Prepare / Producing / Mature / Collecting / Withered`
- `PhaseProgress (float, 0~1)`、`CareScoreAccumulator (float)`、`CareSampleDays (int)`
- `AssignedResidentIds (List<int>)`
- `MatureOutputRemaining (float)`、`TotalOutputProduced (float)`

### 2.2 行业定义基类（`IndustryBase`）—— 可配置与可覆写方法表

| 模块维度 | 可配置基础参数 | 可覆写虚方法（子类行业按需定制） |
| :--- | :--- | :--- |
| **建造与规模** | `CostPerCellCoin`、`Min/MaxWidthCells`、`Min/MaxHeightCells` | `ValidateBuild(footprint)`、`GetBuildCost(footprint)`（农业按 `M×N` 计费；工坊可覆写固定 `2×2` 固定造价） |
| **人力与覆盖** | `RequiredIdentityId`、`UnitAreaCells`（单人标准单位面积） | `GetRequiredLabor(site)`、`GetMaxAssignableWorkers(site)`、`CalculateDailyEffectiveScore(actualLabor, requiredLabor)`（农业覆写方案 A 超负荷减产；工坊可覆写固定工位线性/阈值模型） |
| **产量与物资** | `OutputResourceId`、`BaseYieldPerStandardUnit`、`TaxOrRentRate` | `GetMaxSiteYield(site)`、`CalculateMatureYield(site)`（农业结合生长照料均分；加工行业可覆写“消耗上游原料换算成品”） |
| **周期与季节** | `PrepareDaysPerUnit`、`ProducingDaysRequired`、`CollectDaysPerUnit` | `OnDayTick(site, ctx)`、`OnSeasonChanged(site, newSeason)`（农业覆写 `Winter` 枯萎；室内工坊直接沿用空实现不受季节影响） |
| **结算与入仓** | `RentToCoinRate` | `SettleCollectedOutput(site, harvestedAmount, workers)`（默认按税租率切分：官府部分入金融县库，自留部分按劳力占比写入对应居民的民居储粮/物资积累） |

---

## 3. 跨系统标准通信契约（解耦守卫）

- **查身份（Economy → Identity）**：通过 `IIdentityService.CanWorkInIndustry(residentId, industryId)` 与 `GetLaborWeight(residentId)` 判定准入与有效人力，并订阅 `OnIdentityRevoked` 自动解绑失效工人；
- **入民居（Economy → Population）**：收获结算统一调用 `IPopulationService.DeliverFoodToHousehold(householdId, amount)`（后续升级多物资时平滑扩展为 `DeliverResourceToHousehold(householdId, resourceId, amount)`），无房户自动受储粮上限 `0` 约束；
- **扣款入库（Economy → Finance）**：建造成本调用 `IFinanceService.TrySpendCounty`，税租折银调用 `AddCountyIncome`；
- **驱动 3D 表现（Economy → Gameplay View）**：对外暴露只读视图 `GetResidentWorkVisualState(residentId)`（`AtHome / MovingToSite / Working / Harvesting / CarryingToHouse`）与 `GetSiteVisualPhase(siteId)`，表现层订阅刷新，**Core 绝不等待动画/寻路**。

---

## 4. 未来扩展新行业的标准接入步骤（示例：R3+ 织布坊）

1. 在 `CFG_IdentityTable` 启用 `Artisan` 的 `allowedIndustryIds: ["weaving"]`；
2. 继承 `IndustryBase` 新增 `WeavingIndustry`（约 50~80 行纯 C#）：覆写固定 `2×2` 占地、无冬季枯萎、按日连续产出 `Cloth`；
3. 在 `Sandbox_SystemTest.unity` 的经济页签下自动注册新行业子项即可联调，**零改动居民/身份/金融/农业代码**。
