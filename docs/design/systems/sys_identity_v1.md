# 系统策划案：身份系统 v1（Identity System · R2）

> **迭代归属**：R2（需求类型：**新增抽离系统** —— 从 R1 居民系统剥离职业硬编码）  
> **维护小组**：Design 策划小组  
> **归属总纲**：[r2_requirements.md](../r2_requirements.md)  
> **对应工程模块**：`MingCounty.Core.Identity`（纯 C# 无引擎依赖）

---

## 1. 系统定位与设计原则

将“**生物人与户（居民系统）**”和“**社会身份与职业能力（身份系统）**”彻底解耦：
- **居民系统**只维护年龄、年龄段、存活、所属户与 1 个 `IdentityId` 字符串/枚举引用；
- **身份系统**采用 **「配置表 + 身份基类（`IdentityBase`）+ 扩展子类」**，统一管控每个身份的准入门槛、行业覆盖关系、劳力权重、定职锁定/改职回调、外观资产映射及未来扩展的每日身份行为（如差役发俸禄、乡兵巡防、商贩入市）。

---

## 2. 基类与可覆写扩展点（`IdentityBase`）

| 方法 / 属性 | 职责 | R2 默认实现 | 未来扩展示例 |
| :--- | :--- | :--- | :--- |
| `IdentityId / DisplayName` | 身份唯一标识与显示名 | 读配置表 `CFG_IdentityTable` | 新增 `Merchant`、`Militia`、`Gentry` |
| `CanAssignTo(resident, ctx)` | 身份准入校验 | 检查 `resident.IsAlive` 与 `AgeStage >= MinAgeStage` | 乡兵需强壮青年；官吏需文识门槛 |
| `CanWorkInIndustry(industryId)` | **身份 ↔ 经济行业覆盖关系** | 查询 `AllowedIndustryIds`（`Farmer` 覆盖 `agriculture`） | `Artisan` 覆盖织布/铁匠；`Merchant` 覆盖市集 |
| `GetLaborWeight(ageStage)` | 有效劳力权重 | `Adult = 1.0`，`Elder = 0.5`，`Minor = 0.0` | 工匠学徒/大师可按熟练度覆写 |
| `OnAssigned(resident)` | 获得身份回调 | 发出 `OnIdentityChanged` 触发 3D 外观与 UI 图标切换 | 差役入职扣县库入职装备费 |
| `OnRevoked(resident)` | 失去/改职回调 | 发出 `OnIdentityRevoked`，通知经济系统立即解绑该居民占用的设施工位 | 兵丁退伍收回兵器 |
| `OnDailyIdentityTick(resident)` | 每日身份专属钩子 | R2 全部默认空实现（No-op） | 差役/兵丁按月领县库俸禄、影响治安 |
| `IIdentityTransitionPolicy` | 自主择业策略接口 | 承接 R1 空实现；仅对 `Unassigned` 成年人开放 | 接入税租/行业净积累吸引力实现自主择业 |

---

## 3. R2 首批挂载身份清单

| `IdentityId` | 显示名 | 准入年龄段 | 定职锁定 | 允许强派 | 允许进入行业 | 3D 外观键 / UI 图标键 |
| :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| `Minor` | 未成年 | `Minor` | 否（自动） | 否 | 无 | `unit_resident_minor` / `icon_prof_unassigned` |
| `Unassigned` | 无业 | `Adult+` | 否 | 否 | 无 | `unit_resident_unassigned` / `icon_prof_unassigned` |
| `Farmer` | 农民 | `Adult+` | **是** | **是** | `agriculture` | `unit_resident_farmer` / `icon_prof_farmer` |
| `Artisan` | 工匠 | `Adult+` | **是** | **是** | *(预留手工业)* | `unit_resident_artisan` / `icon_prof_artisan` |
| `Bailiff` | 差役 | `Adult+` | **是** | **是** | *(预留行政/治安)* | `unit_resident_bailiff` / `icon_prof_bailiff` |

---

## 4. 状态流转规则

1. **本地新生**：出生时自动赋予 `Minor`；满 `15` 岁当日由居民系统触发成年事件，身份系统自动切换为 `Unassigned`。
2. **接纳流民**：成年成员入县自动赋予 `Unassigned`，未成年赋予 `Minor`。
3. **锁定与强制改职**：一旦通过玩家强制指派（或未来择业策略）成为 `Farmer / Artisan / Bailiff`，系统绝不自发变动；仅玩家调用 `ForceChangeIdentity(residentId, targetIdentityId)` 可改职，并先触发旧身份 `OnRevoked`（确保经济设施自动解绑），再触发新身份 `OnAssigned`。
