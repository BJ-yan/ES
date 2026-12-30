# 系统策划案：居民系统 v1（Resident System · R1）

> **迭代归属**：R1（需求类型：**新增系统**）  
> **维护小组**：Design 策划小组  
> **文档状态**：**v1.0 整编版** —— 已汇入 R1 总需求文档 [r1_requirements.md](../r1_requirements.md)，随仓库 Git 统一管理。  
> **对应工程模块**：`MingCounty.Core.Population` + `MingCounty.Core.Time`（纯 C# 无引擎依赖）+ `Sandbox_SystemTest.unity`（系统测试工作台挂载模块）。

---

## 1. 系统定位与 R1 边界

### 1.1 系统职责
管理县内所有 **家庭（户 / Household）** 与 **居民个体（Resident）** 的：
- 年龄推进、年龄段流转、本地繁衍与高龄寿终；
- 人口两大来源入口：**接纳流民** 与 **本地繁衍**；
- 职业状态管理（未成年 → 成年无业 → 定职锁定，以及玩家强制指派）；
- 房屋绑定与储粮上限约束（**无房不能储粮**）；
- 每日食物消耗与**断粮超 7 天逐人减员**机制。

### 1.2 严守系统边界（R1 不做什么）
遵循“按系统开发（仅新增系统 / 升级系统）”原则，R1 **不夹带**以下后续系统，仅预留清晰接口：
- 不做农田建造与种粮产出（预留 `DeliverFood` 食物供给接口）；
- 不做自由建房与聚落自动盖房（预留 `RegisterHouse / AssignHouse / RemoveHouse` 房屋管理接口）；
- 不做税租政策曲线与职业偏好算法（预留 `IProfessionDecisionPolicy` 择业策略接口，待后续政策系统接入或升级居民系统 v2）；
- 不做官差实体派遣与满意度惩罚（R1 先以玩家直接调用 `ForceAssignProfession` 验证强制指派规则，官差与满意度在后续系统/v2 升级中挂载）；
- 不做婚姻配对、分家、市场交易与疾病/治安事件。

---

## 2. 核心规则详述

### 2.1 双层实体结构：户（Household）→ 居民个体（Resident）
- **户（Household）**负责资源容器与居住状态：绑定房屋、户内储粮、连续断粮天数、生育冷却、家庭成员列表。
- **居民个体（Resident）**负责生命周期与职业身份：年龄、年龄段、职业、工作/存活状态。
- *架构前瞻*：户内成员可各自定职（支持本地子女成年后按当期政策择业），同时保留可选的 `FamilyOriginProfession`（家世/祖业标签）字段，若未来决定加入“家族世袭倾向加权”可零返工启用。

### 2.2 时间基准与年龄段流转
- **日历基准**：`1 年 = 12 月 = 360 天`（每月 30 天）；支持暂停（`0x`）与实时多倍速（`1x / 2x / 4x`），默认 `1x` 为现实 `2.0 秒 = 游戏 1 天`（外置可调）。
- **年龄段划分**（参数外置配置）：

| 年龄段枚举 | 默认年龄区间（周岁） | 职业与劳力特征 | 默认日耗粮 |
| :--- | :--- | :--- | :--- |
| `Minor`（未成年） | `0 ~ 14` 岁 | 职业为 `None`（不工作、不可被指派职业）；满 15 岁当日自动转为 `Adult` 且职业变为 `Unassigned` | `0.5` |
| `Adult`（青壮年） | `15 ~ 59` 岁 | 有效劳动力；可定职、可被强制指派；适龄期（`18 ~ 45` 岁）参与本地繁衍 | `1.0` |
| `Elder`（老年） | `60` 岁及以上 | 退出生育；触发高龄自然寿终概率判定（超过最大寿限 `80` 岁必寿终） | `0.8` |

### 2.3 人口两大来源
1. **本地繁衍（Local Birth）**：
   - 满足以下全部条件时，户在日结时按配置概率诞生 `1` 名新生儿（`AgeDays = 0`、`AgeStage = Minor`、`Profession = None`）：
     - 该户已绑定房屋，且当前户内存活人数 `< House.ResidentCapacity`；
     - 该户未处于断粮状态（`StarvationDays == 0`）且户内储粮 `>= BirthMinFoodReserve`（默认 `15` 单位，约满足温饱储备）；
     - 户内至少有 `2` 名育龄 `Adult`（`18 ~ 45` 岁）；
     - 距离该户上一次生育已满冷却期 `BirthCooldownDays`（默认 `360` 天）。
2. **接纳流民（Refugee Intake）**：
   - 通过统一接口 `AdmitRefugeeHousehold(memberSpecs, optionalHouseId)` 迁入新户；
   - 流民成员中的 `Adult` 初始职业统一为 `Unassigned`（无业），`Minor` 为 `None`；
   - 默认无房入住（除非接纳时指定空房），可直接衔接“无房不能存粮 → 7 天后减员”的真实生存压力。

### 2.4 职业规则（成年无业 → 定职锁定 → 强制指派）
- **基础职业枚举（R1 占位表，数据驱动可扩展）**：
  - `None`：未成年 / 不适用
  - `Unassigned`：无业（本地成年人与新入流民的默认初始职业）
  - `Farmer`：农民
  - `Artisan`：工匠
  - `Bailiff`：差役
- **核心硬约束**：
  1. **未成年**不可定职；本地繁衍人口**成年当日**自动置为 `Unassigned`（无业）；接纳的成年流民入县即 `Unassigned`（无业）。
  2. **未定职（`Unassigned`）**的成年人未来将通过 `IProfessionDecisionPolicy` 接口根据当前政策自主选择职业（**R1 阶段暂保持 `Unassigned` 等待玩家指派或等后续政策系统接入**，避免在政策细节未定前写死假逻辑）。
  3. **一旦确定了具体职业（非 `None` 且非 `Unassigned`），系统绝不会主动改变其职业**；唯一变更途径为玩家调用强制指派命令 `ForceAssignProfession(residentId, newProfession)`（R1 直接在界面操作生效；后续升级由官差执行并扣减满意度）。

### 2.5 房屋绑定、食物储存与断粮超 7 天减员（方案 A：逐人递减）
- **房屋与储粮硬约束**：
  - **无房屋（`HouseId == null`）**：该户储粮上限 `FoodStorageCapacity = 0`，`FoodStored` 恒为 `0`。当日若有外部供给的食物，只允许抵扣**当日消耗**，吃不完的部分无法存过夜，日结时直接清零。
  - **有房屋（`HouseId != null`）**：该户获得房屋提供的储粮上限 `House.FoodStorageCapacity`（默认荒寨茅屋容量 `60` 单位、居住上限 `6` 人），每日结余食物可累计存留，供次日及后续消耗。
- **每日耗粮与断粮判定**：
  - 户内当日总需求 `DailyNeed = Σ 户内所有存活成员的日耗粮`。
  - 当日可用食物 `AvailableFood = FoodStored + TodayIncomingFood`。
  - 若 `AvailableFood >= DailyNeed`：扣除 `DailyNeed`，剩余食物按 `FoodStorageCapacity` 截断存回 `FoodStored`；**`StarvationDays` 重置为 `0`**。
  - 若 `AvailableFood < DailyNeed`：可用食物耗尽（`FoodStored = 0`），视为当日断粮，**`StarvationDays += 1`**。
- **断粮超 7 天逐人递减（已拍板方案 A）**：
  - 连续断粮满 7 天内（`StarvationDays <= 7`）：仅预警，不减人口（保留救灾窗口）。
  - **超过 7 天（`StarvationDays == 8`）**：触发首次减员，该户减少 **1 名** 存活居民。
  - **持续断粮递减**：若后续仍未恢复供粮，每隔 `SubsequentStarvationLossDays`（默认 **3 天**，即第 `11、14、17…` 天）再减少 **1 名** 居民，直至该户清空。
  - **确定性减员优先级**：`Elder（最年长优先） -> Minor（最年幼优先） -> Adult（最年长优先）`，同条件按 `ResidentId` 升序；减员发出事件 `ResidentLost(reason = Starvation)`。
  - **空户回收**：当一户存活成员数为 `0` 时，自动解除房屋绑定并注销该户。

---

## 3. 每日确定性结算顺序（`OnDayTick`）

为保证纯 C# 核心层（`MingCounty.Core`）无竞态、可复现、易于单元测试，每日日结严格按以下 6 步顺序执行：

```mermaid
flowchart LR
    S1["1. 全员增龄<br/>未成年满15岁→成年无业<br/>满60岁→老年"] --> S2["2. 食物日结<br/>无房不可存粮<br/>耗粮/更新断粮天数"]
    S2 --> S3["3. 断粮减员<br/>StarvationDays > 7<br/>逐人递减/空户回收"]
    S3 --> S4["4. 高龄寿终<br/>按寿限与概率判定<br/>空户回收"]
    S4 --> S5["5. 本地繁衍<br/>有房/不缺粮/有育龄<br/>新生儿入户(Minor)"]
    S5 --> S6["6. 择业钩子<br/>无业成年人调用策略接口<br/>(R1 默认占位)"]
```

---

## 4. 数据结构与配置表 Schema（程序接口契约）

### 4.1 运行时纯 C# 核心状态（`MingCounty.Core.Population`）

| 实体 | 关键字段 | 类型 | 说明 |
| :--- | :--- | :--- | :--- |
| `HouseholdState` | `HouseholdId` | `int` | 户唯一 ID |
| | `HouseId` | `int?` | 绑定房屋 ID；`null` 表示无房（储粮上限强制为 `0`） |
| | `FoodStored` | `float` | 当前户内储粮（无房时恒为 `0`） |
| | `TodayIncomingFood` | `float` | 当日外部投放/产出的临时口粮缓冲（日结清零） |
| | `StarvationDays` | `int` | 连续断粮天数（吃饱清零，>7 触发减员） |
| | `DaysSinceLastBirth` | `int` | 距上次本地生育天数 |
| | `FamilyOriginProfession` | `ProfessionType` | 可选家世标签（R1 默认 `None`，预留未来世袭倾向扩展） |
| | `MemberIds` | `List<int>` | 户内现存成员 ID 列表 |
| `ResidentState` | `ResidentId` | `int` | 居民唯一 ID |
| | `HouseholdId` | `int` | 所属户 ID |
| | `AgeDays` | `int` | 当前年龄（天，`AgeYears = AgeDays / 360`） |
| | `AgeStage` | `AgeStage` | `Minor / Adult / Elder` |
| | `Profession` | `ProfessionType` | `None / Unassigned / Farmer / Artisan / Bailiff` |
| | `IsAlive` | `bool` | 存活标志 |
| `HouseSlotState` | `HouseId` | `int` | R1 抽象房屋槽位 ID（后续由房屋/建造系统接管） |
| | `ResidentCapacity` | `int` | 最大居住人口（默认茅屋 `6`） |
| | `FoodStorageCapacity` | `float` | 最大储粮容量（默认茅屋 `60`） |
| | `OccupiedByHouseholdId` | `int?` | 当前入住户 ID |

### 4.2 策划外置配置表 Schema（JSON / ScriptableObject 共用字段）

#### 表 A：`CFG_ResidentRules`（居民系统全局规则表）

```json
{
  "daysPerMonth": 30,
  "monthsPerYear": 12,
  "secondsPerGameDayAt1x": 2.0,
  "adultAgeYears": 15,
  "elderAgeYears": 60,
  "naturalDeathMinAgeYears": 60,
  "maxLifespanYears": 80,
  "elderDailyDeathChance": 0.0005,
  "starvationGraceDays": 7,
  "subsequentStarvationLossDays": 3,
  "birthMinParentAgeYears": 18,
  "birthMaxParentAgeYears": 45,
  "birthMinAdultCount": 2,
  "birthMinFoodReserve": 15.0,
  "birthCooldownDays": 360,
  "birthDailyChance": 0.004
}
```

#### 表 B：`CFG_AgeStageTable`（年龄段配置表）

| `stageId` | `displayName` | `minAgeYears` | `dailyFoodConsumption` | `canHoldProfession` |
| :--- | :--- | :---: | :---: | :---: |
| `Minor` | 未成年 | `0` | `0.5` | `false` |
| `Adult` | 青壮年 | `15` | `1.0` | `true` |
| `Elder` | 老年 | `60` | `0.8` | `true` |

#### 表 C：`CFG_ProfessionTable`（职业基础表 · R1 占位）

| `professionId` | `displayName` | `isLockedOnceAssigned` | `allowForceAssign` | 备注 |
| :--- | :--- | :---: | :---: | :--- |
| `None` | 未成年 | `false` | `false` | 系统自动管理 |
| `Unassigned` | 无业 | `false` | `false` | 成年/流民初始态，等待择业或指派 |
| `Farmer` | 农民 | `true` | `true` | 定职后永不自发变更 |
| `Artisan` | 工匠 | `true` | `true` | 定职后永不自发变更 |
| `Bailiff` | 差役 | `true` | `true` | 定职后永不自发变更 |

### 4.3 对外扩展接口契约（供 R2+ 新系统无耦合接入）

- **时间输入**：`AdvanceDays(int days)` / `Tick(float deltaTime)`
- **房屋接口**：`RegisterHouse(capacity, foodCap)`、`RemoveHouse(houseId)`（拆房/无房立即清空该户储粮）、`AssignHouse(householdId, houseId)`
- **食物接口**：`DeliverFoodToHousehold(householdId, amount)`（供给当日口粮与余粮入仓）
- **人口流入接口**：`AdmitRefugeeHousehold(memberSpecs, optionalHouseId)`
- **行政强派接口**：`ForceAssignProfession(residentId, targetProfession)`（返回明确结果码，拒绝未成年或非法目标）
- **择业策略接口**：`IProfessionDecisionPolicy.SelectProfession(resident, household, worldContext)`（R1 注入 `NoOpPolicy`，后续接入政策系统直接替换）
- **事件输出**：`OnResidentAgedUpToAdult`、`OnResidentBorn`、`OnResidentLost(reason)`、`OnHouseholdStarvationChanged`、`OnProfessionChanged(isForced)`

---

## 5. R1 实机验收载体与标准用例

R1 **暂不开发主游戏场景**，全部验收均在专用 **系统测试场景（`Sandbox_SystemTest.unity`）** 中进行（界面与时间轴规范见 [system_test_scene_spec.md](../system_test_scene_spec.md)），同时在 `MingCounty.Tests.EditMode` 覆盖 100% 纯逻辑自动化测试。

通过测试场景的功能栏（居民系统 v1 页签）与全局时间轴（倍速 + 快捷步进 `+1天/+7天/+30天/+1年/+5年`）逐项验证以下 7 条标准场景：

1. **增龄与成年转无业**：选中 14 岁未成年，时间轴步进 `+1 年（360 天）` 满 15 岁，验证自动切换 `Adult` 且职业由 `None` 变为 `Unassigned`。
2. **有房储粮与日耗粮**：向有房户投放 `30` 粮食，时间轴步进 `+1 天` 多次，验证日结扣除当日口粮后余粮留存 `FoodStored` 并逐日递减。
3. **无房不可储粮**：向无房户当日投放 `30` 粮食，步进 `+1 天`，验证当日吃饱不计断粮，但余粮无法存过夜（`FoodStored == 0`）；次日不投粮再步进 `+1 天`，立即计入 `StarvationDays = 1`。
4. **断粮超 7 天逐人递减**：清空某户储粮，步进 `+7 天`，验证人口不变且日志触发断粮预警；再步进 `+1 天`（第 8 天）验证减少 1 人（优先老/幼）；继续步进 `+3 天`（第 11 天）再减 1 人；中途投粮吃饱后 `StarvationDays` 归零、停止减员。
5. **职业锁定与强制指派**：对无业成年人执行强制指派为 `Farmer`，时间轴步进 `+5 年`，验证职业始终锁定不自发变更；再执行强制指派可正常转为 `Artisan` / `Bailiff`；对未成年尝试指派被正确拒绝。
6. **本地繁衍闭环**：加载「温饱繁衍测试」预设（有房、足粮、2 名育龄成人），通过时间轴步进 `+1 年 ~ +5 年` 验证新生儿诞生（`Age = 0, Minor, None`），继续步进至满 15 岁验证自动成年变为 `Unassigned`。
7. **接纳流民闭环**：点击“接纳流民”生成无房新户（成年均 `Unassigned`）；不给房步进 `+8 天` 验证无法储粮并触发减员；另接纳一户并分配房屋与粮食，验证稳定留存并可指派职业。
