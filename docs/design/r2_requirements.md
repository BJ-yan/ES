# ES 项目 · R2 迭代需求文档（PRD）

> **项目代号**：ES（明代县官模拟经营）  
> **迭代编号**：R2  
> **需求类型**：**新增抽离系统**（身份系统 v1、基础经济系统 v1）+ **升级系统**（时间底座 v1.1、居民系统 v1.1、农业行业 v1、系统测试场景与 HD-2D 人物动画/交互表现 v2）  
> **前置基线**：R1（v1.3.2 冻结定稿，见 [r1_requirements.md](r1_requirements.md)；本文档不改动已冻结的 R1 文档与配置，待 R1 验收通过后按 R2 正式排期启动）  
> **文档状态**：**R2 冻结定稿（v2.1.1 · 制作人已拍板启动开发，含全场景图片零静止 Idle 规则）** —— 已收口至仓库 `docs/design/` 并附带 R2 默认联调场景 JSON，交由 PM 统筹派发程序与美术推进  
> **关联系统详设与配置**：  
> - 身份系统 v1：[systems/sys_identity_v1.md](systems/sys_identity_v1.md)  
> - 基础经济系统 v1（基类架构）：[systems/sys_economy_base_v1.md](systems/sys_economy_base_v1.md)  
> - 农业行业 v1（继承经济基类）：[systems/sys_agriculture_v1.md](systems/sys_agriculture_v1.md)  
> - R2 默认联调场景 JSON：[scene_r2_economy_default.json](../../Assets/_Project/Configs/Json/scene_r2_economy_default.json)

---

## 一、R2 迭代目标与架构升维

R1 已打通「系统测试场景 + 2.5D 镜头 + 居民 v1 + 农/金 v0.1 静态起步版」。R2 聚焦两件核心大事：

1. **双基类抽象（为后续持续“新增/升级系统”铺平道路）**：
   - 将 R1 居民内硬编码的职业枚举抽离为独立 **「身份系统 v1（基类 + 身份扩展）」**，明确身份与生产行业的准入覆盖关系；
   - 将 R1 临时的 `Agriculture v0.1.1` 抽离升格为 **「基础经济系统 v1（行业基类 + 方法扩展）」**，抽离可配置的**人力、产量、生产状态机与季节钩子**，农业作为第 1 个子类行业挂载，后续新增织布、伐木、茶肆等直接继承覆写即可。
2. **打通真实可观测的农业生产闭环**：
   - 居民（`Farmer`）真正参与生产 → 农田按四季随时间演化（春播插秧 → 夏长拔节 → 秋熟收割 → 入冬枯萎）→ 成熟后由农民实际收割并分批运回 → **实打实增加所属户的民居粮食储备**，撑过寒冬与来年青黄不接；
   - 3D 沙盘实时展现农民在**茅草屋 ↔ 农田**之间来回走动耕作运粮，同时纯 C# Core 保持确定性日结，确保时间轴快进 100% 精准。

```text
[居民系统 v1.1]  ──持有 IdentityId──▶  [身份系统 v1 (新增抽离)]
 户/房屋储粮/断粮/繁衍/年龄/寿终         IdentityBase + 5类身份扩展：
       ▲                               准入/定职锁定/强制改职/行业准入/
       │ 秋收分批增加民居粮食储备        劳力权重/外观与图标映射/改职回调
       │                                      ▲
[基础经济系统 v1 (新增抽离)] ──────────────────┘ 查询 CanWorkInIndustry & LaborWeight
 IndustryBase + ProductionSiteBase（抽离人力/产量/季节钩子/通用状态机）
 └── 首个行业扩展：农业行业 v1（5×5标准单位田/1800粮/方案A超载减产/入冬枯萎）
       │ 开垦费 / 农租折银入库
       ▼
[金融系统 v0.1 (沿用)]
```

---

## 二、R2 需求范围与边界

### 2.1 R2 交付范围（In Scope）

| 模块编号 | 模块名称 | 需求类型 | 核心职责 |
| :--- | :--- | :--- | :--- |
| **R2-M1** | **身份系统 v1**（`MingCounty.Core.Identity`） | **新增抽离系统** | 抽离 `IdentityBase` 基类与配置表，管理 5 类初始身份（`Minor / Unassigned / Farmer / Artisan / Bailiff`）、行业准入、年龄劳力权重、定职锁定/强制改职及回调解绑、3D/UI 外观键映射 |
| **R2-M2** | **时间底座 v1.1**（`MingCounty.Core.Time`） | **升级系统** | 在 `1 年 = 12 月 = 360 天` 基础上正式引入**四季（春 1~3 月 / 夏 4~6 月 / 秋 7~9 月 / 冬 10~12 月）**与 `OnSeasonChanged` 事件 |
| **R2-M3** | **基础经济系统 v1**（`MingCounty.Core.Economy`） | **新增抽离系统** | 抽离通用 `IndustryBase` + `ProductionSiteBase`：可配置人力与产量、标准生产单位、覆盖效率计算虚方法、6 态生产状态机、季节钩子及税租/民居入仓结算 |
| **R2-M4** | **农业行业 v1**（`MingCounty.Core.Economy.Agriculture`） | **升级系统** | 继承 `IndustryBase` 替换 R1 农业起步版：`5×5=25` 格为 1 标准单位田（满产 `1800` 粮=5 人 1 年口粮）、方案 A 超负荷减产、四季农时、秋收分批入民居粮仓、10 月 1 日入冬未收作物枯萎、框选单边上限放宽至 `10×10` |
| **R2-M5** | **居民系统 v1.1**（`MingCounty.Core.Population`） | **升级系统** | 剥离硬编码职业逻辑转为引用 `IdentityId`；因一年一熟过冬储粮需要，将 Lv1 茅草屋默认储粮上限从 `60` 外置调高至 **`2000`**（无房储粮上限仍严格为 `0`） |
| **R2-M6** | **测试场景与 HD-2D 沙盘工作台 v2**（唯一场景 `Sandbox_SystemTest.unity`） | **升级系统** | 沿用 D-12 严格单场景与单行 `44px` 极简顶栏（左区升级为 `居民\|身份\|经济·农业\|金融`，各模块开关位于左栏首行；中区增加季节显示与 `+1季(90天)` 步进；历史滑条保留在右侧「日统计」页签）；新增 R2 默认 `5×5` 农田预设 JSON 与农田 3 阶段/冬季枯萎切换 |
| **R2-M7** | **HD-2D 人物动画与沙盘交互表现 v1**（`MingCounty.Gameplay` / `MingCounty.UI`） | **新增表现模块** | 完整落地 HD-2D 人物 5 态动画（待机呼吸/行走步态与翻面/挥锄耕作/秋收割稻/背粮回屋）+ 状态动效（改职闪光/断粮预警脉动/茅屋有粮炊烟）+ 沙盘直接交互（悬停 Tooltip、左键点选高亮「人↔屋↔田」关联线、点人再点田快捷派工、入仓飘字与屋体微弹） |

### 2.2 R2 明确不做（Out of Scope，留待后续迭代）
- **不做**第 2 个正式行业（如手工作坊/织布/商铺——仅通过基类架构确保未来可直接扩展）；
- **不做**市场交易系统（家庭超温饱余粮卖成货币留待 R3）；
- **不做**无业成年人按政策/收租率自动择业（身份系统预留 `IIdentityTransitionPolicy` 策略接口，待后续接入）；
- **不做**官差单位派遣与满意度惩罚、土地肥力差异、农具种子成本、正式主游戏场景与胜负条件。

---

## 三、核心业务规则详述

### 3.1 身份系统 v1（R2-M1，详设见 [sys_identity_v1.md](systems/sys_identity_v1.md)）
- **身份基类 `IdentityBase` 统一抽象**：
  - `CanAssignTo(resident)`：校验年龄段门槛（如 `Minor` 仅限未成年，其余仅限已成年）；
  - `CanWorkInIndustry(industryId)`：声明行业准入覆盖关系（`Farmer` → `["agriculture"]`；未来 `Artisan` → `["craft"]`）；
  - `GetLaborWeight(ageStage)`：返回有效人力权重（`Adult = 1.0`、`Elder = 0.5`、`Minor = 0.0`）；
  - `OnAssigned / OnRevoked`：改职回调（如从 `Farmer` 改为其他身份时自动解绑当前农田工位）；
  - `OnDailyIdentityTick(resident)`：预留每日身份行为扩展口（未来差役发俸禄/影响治安覆写此处）；
  - `VisualProfile`：统一映射该身份的 3D Prefab 键（`unit_resident_*`）与 UI 图标键（`icon_prof_*`）。
- **锁定规则延续 R1**：未成年自动 `Minor`，满 15 岁与接纳成年流民自动转为 `Unassigned`；一旦定职（非 `Minor/Unassigned`）永不自发转行，仅玩家强制指派可改职。

### 3.2 四季时间模型（R2-M2）
沿用 `1 年 = 12 月 = 360 天`（每月 30 天），划分为 4 个等长季节（每季 `90` 天，外置可配）：
- **春季（`Spring`）**：1 ~ 3 月（年内第 `1 ~ 90` 天）—— 开春解冻、春耕播种窗口；
- **夏季（`Summer`）**：4 ~ 6 月（年内第 `91 ~ 180` 天）—— 作物生长与田间照料期；
- **秋季（`Autumn`）**：7 ~ 9 月（年内第 `181 ~ 270` 天）—— 作物成熟与抢收运粮入民居期；
- **冬季（`Winter`）**：10 ~ 12 月（年内第 `271 ~ 360` 天）—— **10 月 1 日触发入冬事件**，农业覆写此事件令未收作物全部枯萎，农田冬闲休耕，全户靠民居存粮过冬。

### 3.3 基础经济系统基类（R2-M3，详设见 [sys_economy_base_v1.md](systems/sys_economy_base_v1.md)）
所有行业继承 `IndustryBase`，并操作标准 `ProductionSiteBase` 设施，基类抽离 4 组核心可配置/可覆写能力：
1. **可配置人力与单位规模**：`RequiredIdentityId`、`UnitAreaCells`（单人标准负责面积）、`RequiredLabor = AreaCells / UnitAreaCells`、`CalculateCoverageEfficiency(actualLabor, requiredLabor)`（虚方法）；
2. **可配置产出基准**：`OutputResourceId`、`BaseYieldPerStandardUnit`（每标准单位满产量）、`TaxOrRentRate`；
3. **通用 6 态生命周期机**：`Fallow（空闲/休耕） → Prepare（准备/播种） → Producing（生产/生长） → Mature（成熟待收） → Collecting（收获入仓中） → Withered（枯萎/失效）`；
4. **可覆写季节与结算钩子**：`OnSeasonChanged(season)`（供农业覆写入冬枯萎，室内工坊默认忽略）、`SettleProducedResource(site, workers, amount)`（统一按税租率拆分：官府入金融县库，劳动者自留部分写入对应民居储备）。

### 3.4 农业行业 v1 核心规则（R2-M4，详设见 [sys_agriculture_v1.md](systems/sys_agriculture_v1.md)）

#### 1) 面积—人力—产量公式（已拍板方案 A：超负荷减产，人多按面积封顶）
- **标准生产单位**：`1` 名标准青壮农民负责 **`5×5 = 25` 单位格**（`unitAreaCells = 25`）；
- **基准满产量**：`1` 个标准单位田（`5×5`）一年基准满产 **`1800` 单位粮食**（按标准成年人 `1.0 粮/天 × 360 天 = 360`，正好够 **5 个标准人口吃 1 年**，全外置可配）；
- 任意玩家框选 `M×N` 农田（单边范围放宽为 **`1 ~ 10`** 格）：
  - `AreaCells = M × N`；`StandardUnits = AreaCells / 25.0`；
  - 理想需求人力：`RequiredLabor = StandardUnits`（`5×5` 需 `1.0` 人、`10×5` 需 `2.0` 人、`2×2` 需 `0.16` 人）；
  - 地块最大满产封顶：`MaxPlotYield = StandardUnits × 1800`；
  - 当前在岗有效人力：`ActualLabor = Σ 身份系统.GetLaborWeight(worker)`；
  - **每日有效照料效率（`DailyEffectiveScore`，方案 A）**：
    - `ActualLabor == 0`：`0.0`（无人照料）；
    - `ActualLabor >= RequiredLabor`：**`1.0`**（满效照料，产量按地块面积封顶，多余人手不白涨总产）；
    - `0 < ActualLabor < RequiredLabor`（**田多了、人手不足超负荷 → 产量下降**）：
      - 超载比 `OverloadRatio = RequiredLabor / ActualLabor`（`> 1.0`）；
      - 超载衰减系数 `OverloadPenalty = Max(minOverloadEfficiency, 1.0 - overloadDecayPerExcessUnit × (OverloadRatio - 1.0))`（默认 `overloadDecayPerExcessUnit = 0.35`，`minOverloadEfficiency = 0.25`）；
      - `DailyEffectiveScore = (ActualLabor / RequiredLabor) × OverloadPenalty`。
  - **典型数值验算**（全年稳定在岗）：
    - `1` 名青壮农民种 `5×5`（`25` 格）：`OverloadRatio = 1.0` → 总产 **`1800`** 粮（满产）；
    - `2` 名青壮农民种 `5×5`（`25` 格）：人多按面积封顶 → 总产 **`1800`** 粮；
    - `1` 名青壮农民硬扛 `6×6`（`36` 格，`OverloadRatio = 1.44`）：`OverloadPenalty = 0.846` → 总产 **`1522.8`** 粮（田多了反而减产）；
    - `1` 名青壮农民硬扛 `10×5`（`50` 格，`OverloadRatio = 2.0`）：`OverloadPenalty = 0.65` → 总产 **`1170`** 粮（贪多嚼不烂）；补足第 `2` 名农民后立即满效达 **`3600`** 粮！

#### 2) 四季流转、分批秋收入民居与入冬枯萎
1. **播种（`Prepare`，春 1~3 月启动）**：田地处于 `Fallow` 且有至少 `1` 名在岗农民时开始播种，需累计进度 `1.0`（基准工时 `sowingDaysPerUnit = 15` 天，日推进 `Min(1.0, ActualLabor / RequiredLabor) / 15`）；视觉切为 `Stage_01_Transplant`。
2. **生长（`Producing`，跨春夏约 `120` 天）**：播种完成后自动进入生长期，每日生长进度 `+1 / 120`（视觉在生长进度达 `25%` 时切换为 `Stage_02_Growing`），同时每日采样记录 `DailyEffectiveScore` 累加求平均，得到全季平均照料系数 `AvgCareFactor`（杜绝最后一天塞农民白嫖满产）。
3. **成熟与秋收（`Mature → Collecting`，视觉 `Stage_03_Harvest`）**：
   - 生长进度满 `1.0` 即成熟，锁定本季总可收获粮 `TotalMatureGrain = MaxPlotYield × AvgCareFactor`，`RemainingGrain = TotalMatureGrain`；
   - **必须由在岗农民实际收割**：收割基准工时 `harvestDaysPerUnit = 15` 天，每日按 `Min(1.0, ActualLabor / RequiredLabor) / 15` 推进收割进度并**每日分批结算已收割粮食**：
     - 扣除 `FarmRentRate`（默认 `30%`）折算为银钱记入金融系统县库；
     - 自留部分按在岗农民劳力占比，调用居民系统 `DeliverFoodToHousehold` **实时增加对应农民的民居粮食储备**（若农民无房，当日余粮依然无法存过夜）；
   - 当 `RemainingGrain <= 0` 收割完毕，农田回到 `Fallow`。
4. **冬季枯萎（`Withered`，10 月 1 日硬触发）**：
   - 进入冬季第 1 天（`Season.Winter`），所有仍处于 `Prepare / Producing / Mature / Collecting` 的农田，**尚未收回仓库的剩余作物全部枯萎清零**（已抢收回民居的粮食保留），触发事件 `OnCropWithered(plotId, lostGrain)`；
   - 次年春季第 1 天（1 月 1 日）自动从 `Withered` 恢复为 `Fallow`，开启新一轮春耕。

#### 3) 农田建造成本与容工绑定调整
- 沿用 R1 `4.0m` 单位格与 3D 鼠标左键框选建造，框选单边上限放宽为 **`1 ~ 10`** 格；
- 为匹配 `5×5 = 25` 格为 1 份标准田的尺度，R2 将每格开垦费外置调优为 **`costPerCellCoin = 4.0` 银钱/格**（则开垦 `1` 块 `5×5` 标准单人田 = `100` 钱，初期 `500` 县库银钱可开垦多块标准田，全外置可调）；
- 允许绑定至同一块田的最大农民数设为 `MaxAssignableWorkers = Max(1, Ceil(StandardUnits) + 1)`（允许玩家略微超配加速播种/收割或测试面积封顶，具体数值外置可配）。

---

## 四、HD-2D 沙盘人物动画、交互表现与测试场景升级（R2-M6 & R2-M7）

### 4.1 确定性模拟与表现严格解耦
- **核心原则**：所有农时推进、产量核算、入仓与枯萎均在纯 C# `MingCounty.Core` 日结完成，**绝不依赖 3D/HD-2D 移动与动画跑完才结算**，保证时间轴 `+30 天 / +1 季 / +1 年` 一帧算完且结果 100% 确定性。

### 4.2 HD-2D 全场景图片 `Idle` 活态原则与人物动画规范（0 建模 0 绑骨）

#### 0) 全场景图片零静止硬规则（制作人拍板补丁 v2.1.1）
场景中**所有 HD-2D 图片/立片/贴片都必须具备自然的 `Idle` 活态动效，严禁出现“死板静止纸片”**（全部优先由轻量程序动画 / URP 顶点摇摆与水波 Shader 驱动，不额外增加美术逐帧负担；全员必须按实例 ID/坐标做**错相偏移**，杜绝全场齐步同步晃动）：

| 资产类别 | `Idle` 活态表现规范 |
| :--- | :--- |
| **全部人物立片**（6 类全覆盖） | 柔和错相呼吸缩放（`ScaleY ±2.5%~3.5%` 配反相 `ScaleX ∓1.2%` 保持体积感）+ 极轻度 `RotZ ±1.2°` 微摆 + 待机偶发自然左右张望（`flipX`） |
| **植被/树木立片**（垂柳/竹丛） | 底部锚定、树冠顶部随微风持续柔和摇曳（UV/顶点 Shader 或轻量周期微倾） |
| **水体与农田稻秧**（水渠/圩田 3 阶段） | 水渠与水田水面保持慢速柔和波纹流动与微光；`Stage_01/02/03` 稻秧分层片随风持续错相摇曳形成“微风稻浪” |
| **建筑立片**（茅草屋/荒废寨署） | 建筑墙体主体保持稳重不晕眩，通过**附属活态元素**打破静止：有粮茅草屋持续飘起 `Socket_Smoke` 袅袅青烟；荒废寨署挂接微风轻摆的陈朱砂小旗/飘带或门前暖灯呼吸光晕 |
| **场景状态标与连线**（浮标/选中环/关联虚线） | 头顶图标柔和上下悬浮呼吸；选中圈与「人↔屋↔田」关联虚线缓慢柔和流动 |

*(注：时间轴暂停 `0x` 时，建议基于 `unscaledTime` 保留极轻缓的环境微风/水波/呼吸，或提供可配开关，确保画面始终如活态丹青画卷。)*

#### 1) 人物 5 态行为动画与状态反馈
每个沙盘居民挂接统一的 `ResidentVisualController`，监听 Core 暴露的 `ResidentWorkVisualState` 与生存/身份事件，播放以下 5 态动画与状态反馈（即使美术差分立片未到位，程序也可仅凭现有 1 张基础立片流畅驱动全部程序动画）：

| 状态 / 事件 | 美术轻量差分立片（可选加分） | 程序二次动画与粒子反馈（必做） |
| :--- | :--- | :--- |
| **`Idle`（待机/在家门口）** | 默认站立立片 | 柔和错相呼吸缩放（`ScaleY ±2.5%` 缓动，按 `ResidentId` 随机初相避免齐步走） |
| **`MovingToSite` / 行走** | 可选 2 帧步态立片（或单张基础立片） | 依水平移动方向自动 `flipX` 转向 + 轻快弹跳步态（`PosY` 正弦小跳 + `RotZ ±5°` 轻晃）+ 脚底微尘粒子；速度随时间轴 `1x/2x/4x` 自适应（`20x` 或步进跳日直接瞬移对齐） |
| **`Working`（春播/夏耘耕作）** | 农夫 `Work_Hoe` 挥锄/插秧立片（1~2 帧） | 周期性前倾顿挫挥动动画 + 田间水花/泥点微粒 |
| **`Harvesting`（秋收割稻）** | 农夫 `Work_Harvest` 或复用 `Work_Hoe` 立片 | 割稻节奏挥动 + 金色稻穗微粒；水田进度同步刷新 |
| **`CarryingToHouse`（运粮回屋）** | 农夫 `Carry_Grain` 背粮/提筐立片 | 沉稳负重步态（步频略慢）在农田 ↔ 茅屋 `Socket_DoorEntry` 间往返；抵门触发 `0.3s` 停顿入仓演出 |
| **入仓与房屋联动反馈** | 复用 `Socket_Smoke` | 抵屋弹出丹青飘字（`+{N} 粮`；抽租同步轻飘 `+{M} 钱`）、茅草屋微幅果冻回弹（Squash & Stretch）；**有粮户茅屋常燃袅袅炊烟，断粮户炊烟熄灭** |
| **身份变动 / 断粮 / 离世** | 切新身份立片 + `IC_State_Starvation / NoHouse` | 强制改职/成年转无业触发原地轻跳+暖墨光环；断粮时头顶预警图标脉动（第 6~7 天朱砂加快闪烁）且步态萎靡放慢；减员/寿终触发淡出墨烟消隐 |

### 4.3 沙盘人物与设施直接交互表现（PC 键鼠）
在非「框选建田」模式下，玩家可直接在中央沙盘与人物、茅草屋、农田互动（严格遵守鼠标悬停 UI 防穿透原则）：
1. **鼠标悬停（Hover）**：
   - 悬停于人物/房屋/农田上时，脚底显示淡墨石绿光环 + 立片轻微提亮，弹出简洁 **随行 Tooltip**：姓名、年龄、身份图标、当前行为（如「正在 `1号圩田` 耕作」/「正运粮回 `王氏茅屋`」/「断粮第 4 天！」）。
2. **鼠标左键点选人物（Click Select）**：
   - 选中后脚底常亮陈朱砂/金赭选中环，右侧面板自动定位该居民详情卡（含 2D 工笔头像 + 所属户储粮 + 强制改职入口）；
   - **「人 ↔ 屋 ↔ 田」空间关联线**：地面自动绘制极淡丹青虚线/光环，连接选中居民与其**居住茅草屋**及**绑定农田**，一眼看清归属关系；
   - **沙盘快捷指派**：选中 `Farmer` 后，可直接点击沙盘上任意一块空余农田（或点击人物快捷气泡按钮）直接完成派工绑定，并发出即时确认反馈（农田石绿闪边 + 农夫立刻转身出发！）。
3. **点击茅草屋 / 农田双向联动**：
   - 点选茅草屋：高亮全户成员，浮显 `储粮 / 2000` 进度条与断粮预警；
   - 点选农田：高亮所有在岗农民，浮显 `M×N` 面积、人力覆盖比（如 `1.0/2.0 超载减产中`）、当前阶段进度与预计秋收产量。

### 4.4 测试场景工作台升级（沿用 D-12 单场景 & 单行 `44px` 极简顶栏口径）
- 严格复用全工程唯一场景 `Sandbox_SystemTest.unity`；
- 顶栏左区页签升级为 **`居民 | 身份 | 经济·农业 | 金融`**，各模块启用开关统一置于对应左栏首行；
- 顶栏中区时间轴增加 **当前季节显示（春/夏/秋/冬）** 及 **`+1 季 (90 天)`** 快捷步进按钮；右区工具下拉（预设/镜头复位/4m 调试格网）、`[重置]`、`[收起面板]` 与右侧「日统计」页签内的方案 A 历史滑条保持一致；
- 已产出 R2 专属预设 JSON：[scene_r2_economy_default.json](../../Assets/_Project/Configs/Json/scene_r2_economy_default.json)（默认配好 `1` 块 `5×5` 标准田、`1` 户 5 口有房农户储粮上限 `2000`、`1` 户含空闲农民+工匠民户与 `1` 户无房流民户，开局位于第 1 年春 1 月 1 日，可直接覆盖 `R2-AC-01 ~ R2-AC-10` 全流程验收）。

---

## 五、外置配置表 Schema 增量（`Assets/_Project/Configs/Json/`）

### 1. `CFG_IdentityTable`（身份配置表）
```json
{
  "identities": [
    { "identityId": "Minor", "displayName": "未成年", "minAgeStage": "Minor", "isLockedOnceAssigned": false, "allowForceAssign": false, "allowedIndustryIds": [], "adultLaborWeight": 0.0, "elderLaborWeight": 0.0, "prefabKey": "unit_resident_minor", "iconKey": "icon_prof_unassigned" },
    { "identityId": "Unassigned", "displayName": "无业", "minAgeStage": "Adult", "isLockedOnceAssigned": false, "allowForceAssign": false, "allowedIndustryIds": [], "adultLaborWeight": 0.0, "elderLaborWeight": 0.0, "prefabKey": "unit_resident_unassigned", "iconKey": "icon_prof_unassigned" },
    { "identityId": "Farmer", "displayName": "农民", "minAgeStage": "Adult", "isLockedOnceAssigned": true, "allowForceAssign": true, "allowedIndustryIds": ["agriculture"], "adultLaborWeight": 1.0, "elderLaborWeight": 0.5, "prefabKey": "unit_resident_farmer", "iconKey": "icon_prof_farmer" },
    { "identityId": "Artisan", "displayName": "工匠", "minAgeStage": "Adult", "isLockedOnceAssigned": true, "allowForceAssign": true, "allowedIndustryIds": [], "adultLaborWeight": 1.0, "elderLaborWeight": 0.5, "prefabKey": "unit_resident_artisan", "iconKey": "icon_prof_artisan" },
    { "identityId": "Bailiff", "displayName": "差役", "minAgeStage": "Adult", "isLockedOnceAssigned": true, "allowForceAssign": true, "allowedIndustryIds": [], "adultLaborWeight": 1.0, "elderLaborWeight": 0.5, "prefabKey": "unit_resident_bailiff", "iconKey": "icon_prof_bailiff" }
  ]
}
```

### 2. `CFG_AgricultureV1Rules`（农业行业配置表，覆盖经济基类参数）
```json
{
  "industryId": "agriculture",
  "requiredIdentityId": "Farmer",
  "outputResourceId": "Grain",
  "cellSizeMeters": 4.0,
  "minWidthCells": 1,
  "maxWidthCells": 10,
  "minHeightCells": 1,
  "maxHeightCells": 10,
  "costPerCellCoin": 4.0,
  "unitAreaCells": 25,
  "baseYieldPerStandardUnit": 1800.0,
  "overloadDecayPerExcessUnit": 0.35,
  "minOverloadEfficiency": 0.25,
  "sowingDaysPerUnit": 15,
  "growingDaysRequired": 120,
  "harvestDaysPerUnit": 15,
  "witherOnWinterStart": true,
  "defaultFarmRentRate": 0.30,
  "rentGrainToCoinRate": 1.0,
  "defaultHouseFoodStorageCapacity": 2000.0
}
```

---

## 六、R2 验收标准（`R2-AC-01 ~ R2-AC-10`）

| 编号 | 验收场景 | 核心验证步骤 | 预期结果 |
| :--- | :--- | :--- | :--- |
| **R2-AC-01** | **身份系统抽离与行业准入** | 尝试将 `Unassigned` / `Artisan` / `Minor` 绑定至农田；再将 `Farmer` 强制改职为 `Artisan` | 非 `Farmer` 全部被身份准入接口拒绝；已绑定农田的 `Farmer` 改职瞬间自动触发 `OnRevoked` 回调解绑农田并同步切换 3D 外观 |
| **R2-AC-02** | **基础经济基类可扩展性验证** | 编写 1 个纯测试用 `MockCraftIndustry : IndustryBase`（EditMode 单测） | 无需修改 `Economy` / `Resident` / `Identity` 底座代码即可注册、建厂、绑 `Artisan` 并产出结算 |
| **R2-AC-03** | **5×5 标准单位田 1 年满产验证** | 春 1 月 1 日框选 `5×5` 农田（扣 `100` 钱），派 `1` 名有房青壮 `Farmer`，收租率 `0%`，步进至秋收结束 | 经历春播(`15`天)→生长(`120`天)→成熟→秋收(`15`天)，总产精确为 **`1800` 粮**并全部存入该户民居（足够 5 名标准成年人口吃满 1 年） |
| **R2-AC-04** | **方案 A 超负荷减产与面积封顶** | ① 同为 `1` 名青壮 `Farmer`，对比种 `5×5` vs `10×5`；② 为 `5×5` 派 `2` 名青壮 `Farmer` | ① `1` 人种 `10×5` 触发超载衰减（`1170` 粮 < `1800` 粮），补入第 2 人后恢复满产 `3600` 粮；② `2` 人种 `5×5` 产量封顶在 `1800` 粮不白涨 |
| **R2-AC-05** | **秋收分批增加民居储粮与无房约束** | 收租率 `30%` 下追踪秋收 15 天过程；另测试无房 `Farmer` 收获 | 有房农户在收割期间每日分批增加民居储粮（合计 `1260` 粮），县库同步入账 `540` 钱；无房农民收割余粮无法过夜储存（`FoodStored == 0`） |
| **R2-AC-06** | **成熟无人收割 → 入冬枯萎** | `5×5` 农田秋熟后立刻撤走所有农民，步进至 `10 月 1 日（入冬）`；另测秋收一半时入冬 | 无人收割的成熟作物在 10 月 1 日全部枯萎清零并记日志，农田转 `Withered`；收割一半时入冬，已入民居的粮保留、留在田里的残余作物枯萎；次年春 1 月 1 日自动恢复 `Fallow` |
| **R2-AC-07** | **过冬储粮全年闭环** | 5 口有房农户（配 1 名 `Farmer` 种 1 块 `5×5` 田、收租 `10%`），时间轴连跳 `+2 年` | 每年秋收补充民居储备，顺利撑过冬季与来年春夏青黄不接，不断粮、可触发本地繁衍 |
| **R2-AC-08** | **全场景图片 Idle 活态、人物 5 态动画与农田阶段表现** | `1x/2x` 实时及 `0x` 暂停下巡视全图，观察 `5×5` 农田、垂柳、水渠、寨署、茅草屋与 6 类居民 | 场景内**无任何完全死静的图片立片**（全部人物错相呼吸微摆、垂柳与稻秧随风轻摇、水渠水波流动、有粮茅屋冒炊烟/寨署附属微动）；农夫完整呈现待机 → 弹跳/翻面走往农田 → 挥锄耕作（水花）→ 水田切 `Stage_01/02/03` → 秋收往返背粮回屋（`+粮` 飘字、茅屋微弹）→ 入冬枯萎休耕 |
| **R2-AC-09** | **快进与实时确定性一致** | 同随机种子下对比 `1x` 跑满 `360` 天 vs 点击 `+1 年` 一步快进 | 民居最终储粮、县库余额、总人口与农田状态 100% 数值一致，无动画/移动依赖漂移 |
| **R2-AC-10** | **沙盘人物点选、关联连线与快捷派工交互** | 非建造态下：① 悬停人物/茅屋/农田；② 左键点选人物；③ 选中农民后直接点沙盘空农田派工；④ 在 UI 面板上点击验证防穿透 | ① 悬停高亮光环并弹出正确 Tooltip；② 点选居民亮选中圈并拉出「人↔屋↔田」关联虚线，右侧同步聚焦该居民详情；③ 点农田后农田闪石绿确认、农夫立刻转身出发；④ 点击 UI 严防穿透误选沙盘人物 |

---

## 七、跨组协作与正式派发清单（R2 冻结定稿 v2.1）

- **PM**：制作人已拍板启动 R2 开发，请以本文档（**v2.1 冻结定稿**）及 3 份子系统详设立项 R2 里程碑、更新项目看板，并统筹程序在导入 `scene_r2_economy_default.json` 生成 `.meta` 后连同 `docs/design/` 全部 R2 文档规范提交 GitHub。
- **程序小组**：将 R1 临时 `Agriculture` 与 `Resident.Profession` 重构演进至 `MingCounty.Core.Identity` + `MingCounty.Core.Economy` 双基类架构，升级 `Time` 四季与 `Sandbox_SystemTest.unity` 4 页签极简工作台，接入 `scene_r2_economy_default.json`，落地 `ResidentVisualController`（5 态程序动画/粒子/飘字/炊烟）与沙盘悬停/点选/「人↔屋↔田」关联线/点击派工交互，补齐 `R2-AC-01 ~ R2-AC-10` 验收。
- **美术小组**：全线沿用 D-11 **HD-2D 丹青透明立片管线**（0 建模 0 绑骨，仅增极轻量 2D 差分立片）：
  1. **冬季枯萎/休耕水田 2D 贴图**（1 张，对齐 `4×4m` 无缝拼接，严守 D-10/D-11 规范）；
  2. **农夫关键姿态差分透明立片**（P0 优先：`Work_Hoe` 挥锄/插秧、`Carry_Grain` 背粮/提筐，各 1~2 张即可，45° 斜俯视、左上暖阳、无死黑地影、脚底中心对齐；`Walk` 第 2 步帧为 P1 可选加分，其余角色均由程序动画无缝驱动）；
  3. **轻粒子贴图**（可选极简墨烟/炊烟、稻穗碎屑、脚底微尘小图，或先由程序 URP 柔和粒子兜底）。
