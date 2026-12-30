# 系统策划案：农业行业 v1（Agriculture Industry · R2，继承经济基类）

> **迭代归属**：R2（需求类型：**升级系统** —— 将 R1 农业 v0.1.1 升级重构为 `Economy` 经济基类的首个正式行业扩展）  
> **维护小组**：Design 策划小组  
> **归属总纲**：[r2_requirements.md](../r2_requirements.md) · **父类架构**：[sys_economy_base_v1.md](sys_economy_base_v1.md)  
> **对应工程模块**：`MingCounty.Core.Economy.Agriculture`

---

## 1. 相对 R1（v0.1.1）的核心升级点

- **架构升级**：由独立起步脚本升级为继承 `IndustryBase` 的标准行业实现，复用通用单位格、建造、用工、结算与事件管线；
- **人地覆盖关系（方案 A）**：确立 **1 名青壮农民 = `5×5`（25 格）标准单位田**，田多了（人手不足超负荷）产量真实下降，人多了按地块面积封顶；
- **年度四季农时闭环**：基准单单位田满产 **`1800` 粮/年**（够 5 名标准成年人吃 1 年），完整经历 **春播 → 夏长 → 秋熟分批收割入民居粮仓 → 入冬未收作物全部枯萎**；
- **3D 沙盘活态演出**：农民在茅草屋 ↔ 农田之间真实来回移动耕作与运粮，水田同步切 3 阶段与冬季枯萎表现，Core 层仍保持 100% 确定性日结。

---

## 2. 覆写方法与精确数学公式

### 2.1 单位田规模与建造成本（覆写 `ValidateBuild / GetBuildCost`）
- 沿用 `4.0m` 单位格与 3D 沙盘左键框选建造，单边尺寸配置放宽为 **`1 ≤ M, N ≤ 10`**；
- `AreaCells = M × N`；`StandardUnits = AreaCells / 25.0`（`unitAreaCells = 25`）；
- 开垦费：`BuildCost = 4.0 × AreaCells`（开垦 1 块 `5×5` 标准单人田 = `100` 银钱，参数外置）。

### 2.2 人力覆盖与方案 A 超负荷减产（覆写 `CalculateDailyEffectiveScore`）
- **身份准入**：仅向身份系统查询 `CanWorkInIndustry("agriculture") == true`（即存活 `Farmer`）；
- **理想需求人力**：`RequiredLabor = StandardUnits`（如 `5×5` = `1.0` 人，`10×5` = `2.0` 人，`2×2` = `0.16` 人）；
- **允许绑定上限**：`MaxAssignableWorkers = Max(1, Ceil(StandardUnits) + 1)`；
- **当前有效人力**：`ActualLabor = Σ 身份系统.GetLaborWeight(worker)`（青壮 `1.0`，老年 `0.5`）；
- **每日有效照料效率（方案 A）**：
  - `ActualLabor <= 0` → `DailyEffectiveScore = 0.0`
  - `ActualLabor >= RequiredLabor` → `DailyEffectiveScore = 1.0`（按面积封顶，多余人手不白涨总产）
  - `0 < ActualLabor < RequiredLabor`（**超负荷减产**）：
    - `OverloadRatio = RequiredLabor / ActualLabor`（`> 1.0`）
    - `OverloadPenalty = Max(0.25, 1.0 - 0.35 × (OverloadRatio - 1.0))`
    - `DailyEffectiveScore = (ActualLabor / RequiredLabor) × OverloadPenalty`

| 农田尺寸 | 格数 / 标准单位 | 在岗农民（青壮） | 超载比 | 满季有效总产（粮） | 说明 |
| :---: | :---: | :---: | :---: | :---: | :--- |
| `5×5` | `25` 格 / `1.0` 单位 | `1` 人 | `1.00` | **`1800`** | 标准 1 人满效（够 5 人口吃 1 年） |
| `5×5` | `25` 格 / `1.0` 单位 | `2` 人 | `0.50`（富裕） | **`1800`** | 人多按地块面积封顶不白涨 |
| `6×6` | `36` 格 / `1.44` 单位 | `1` 人 | `1.44` | **`1522.8`** | 田多了超负荷，产量低于 `5×5` |
| `10×5` | `50` 格 / `2.0` 单位 | `1` 人 | `2.00` | **`1170`** | 贪多嚼不烂，明显减产 |
| `10×5` | `50` 格 / `2.0` 单位 | `2` 人 | `1.00` | **`3600`** | 配足 2 人立即恢复满效双倍产粮 |
| `2×2` | `4` 格 / `0.16` 单位 | `1` 人 | `0.16`（富裕） | **`288`** | 小块实验田按面积比例产出 |

### 2.3 四季生产状态机与入冬枯萎（覆写 `OnDayTick / OnSeasonChanged`）

```mermaid
stateDiagram-v2
    [*] --> Fallow: 开垦完成
    Fallow --> Prepare: 春季(1~3月)且在岗有效人力 > 0
    Prepare --> Producing: 播种进度满 1.0 (基准15人·天/单位)
    Producing --> Mature: 生长满 120 天 (锁定总产 = 满产 × 生长期平均照料分)
    Mature --> Collecting: 在岗有效人力 > 0 (秋收开始)
    Collecting --> Fallow: 剩余粮食收割归零 (分批入民居粮仓 + 抽租入库)
    Prepare --> Withered: 10月1日入冬 (未收作物清零)
    Producing --> Withered: 10月1日入冬 (未收作物清零)
    Mature --> Withered: 10月1日入冬 (未收作物清零)
    Collecting --> Withered: 10月1日入冬 (田里残余作物清零，已入屋保留)
    Withered --> Fallow: 次年1月1日开春解冻
```

- **分批秋收与民居储粮闭环**：
  - 进入 `Collecting` 后，每日按 `harvestStep = Min(1.0, ActualLabor / RequiredLabor) / 15.0` 收割对应比例的粮食 `HarvestedToday`；
  - 扣除 `FarmRentRate`（默认 `30%`）折银写入金融县库；自留部分按各在岗农民劳力占比，调用 `DeliverFoodToHousehold` 实时存入其**民居粮食储备**（Lv1 茅草屋默认储粮上限同步外置调至 `2000`；无房户依然无法储存过夜）；
  - 3D 沙盘根据 `Phase` 与进度驱动农田各格切换 `Stage_01_Transplant`（播种/初长）、`Stage_02_Growing`（生长 ≥25%）、`Stage_03_Harvest`（成熟/收割）及冬季休耕枯萎态，同时驱动农民在茅草屋 ↔ 农田之间往返耕作与运粮。
