# R1 里程碑统筹与验收看板（PM 基线）

> **迭代状态**：**R1 v1.3.2 锁版定稿（`D-11` 切换 HD-2D 丹青微缩画卷，AC-01 ~ AC-12），美术双线并行制 2D 丹青立片、程序同步对接 HD-2D 装配与固定 45° 镜头**  
> **维护人**：PM（`R0 - PM`）  
> **前置基线**：`R0` Unity `2022.3.62f3 LTS + 3D URP` 工程已初始化并提交至 `origin/main`（`aee1768 [R0] init`）；美术方向已锁定「**方向 C：3D 写实结构 × 明代丹青矿彩 · 江南水乡**」。

---

## 一、R1 冻结范围（6 大模块 + 11 条验收用例）

主需求文档：[r1_requirements.md](../design/r1_requirements.md) · 场景与资产对接规范：[r1_scene_config_and_assets.md](../design/r1_scene_config_and_assets.md)

| 模块 | 名称 | 类型 | 负责组 | 核心交付与验收 |
| :--- | :--- | :--- | :--- | :--- |
| **R1-M1** | 通用系统测试场景 & JSON 场景加载器（`Sandbox_SystemTest.unity`） | 基础工作台 | 程序（策划供配置、美术供资产） | JSON 数据驱动加载 + 缺失 Prefab 白盒 Fallback 兜底 + 顶部系统开关/预设 + 方案 A 正向时间轴（AC-11） |
| **R1-M2** | 2.5D 斜俯视镜头控制（PC 键鼠通用组件） | 基础交互 | 程序 | WASD/拖拽平移、滚轮缩放、Q/E/Alt 旋转、边界限位、平滑阻尼、复位、UI 防穿透（AC-10） |
| **R1-M3** | 时间推进底座（`MingCounty.Core.Time`） | 核心底座 | 程序 | 1年=12月=360天、实时倍速/暂停与确定性 `AdvanceDays` 日结顺序 |
| **R1-M4** | **居民系统 v1**（`MingCounty.Core.Population`） | **新增系统（完整版）** | 程序 + 美术 | 户/人双层、`Minor/Adult/Elder`、本地繁衍/接纳流民、职业锁定与强制指派、无房不可储粮、断粮超 7 天方案 A 逐人递减（AC-01 ~ AC-07） |
| **R1-M5** | **农业系统 v0.1**（`MingCounty.Core.Agriculture`） | **新增系统（起步版）** | 程序 + 美术 | 扣县库开田、绑定农民、30 天周期产粮、可调收租率分给农户与县库（AC-08 ~ AC-09） |
| **R1-M6** | **金融系统 v0.1**（`MingCounty.Core.Finance`） | **新增系统（起步版）** | 程序 | 单一货币银钱、县库/户内双账本、防透支收支接口与流水（AC-08 ~ AC-09） |

---

## 二、PM 跨组口径对齐追踪（需在资产正式入库前收口）

| 编号 | 差异点 | 现状对比 | PM 协调建议 | 状态 |
| :--- | :--- | :--- | :--- | :--- |
| **SYNC-01** | **农田底座尺寸 → 自定义 `M×N` 框选单位格（`D-09`）** | 策划已升级至 **R1 v1.3.1**，全项目统一 `cellSizeMeters = 4.0m`（`25×25` 格），农田支持左键框选 `1×1 ~ 6×6`（`BuildCost = 20×M×N`、`MaxWorkers = 1×M×N`），新增 **AC-12** 验收 | 已完成自动化交叉校验（0 重叠/0 越界/0 断链）并同步锁版至美术与程序 | **已收口（v1.3.1）** |
| **SYNC-02** | **Prefab 命名与路径统一** | 统一对齐美术规格书：`bld_house_thatch_lv1` → `PF_Bld_ThatchHouse_Lv1.prefab`；`bld_rice_paddy_lv1` → `PF_Bld_RicePaddy_Lv1.prefab`（`1×1` 可平铺 + 3 阶段子节点） | `asset_manifest_r1.json` 与 `scene_system_test_default.json` 均升级至 `schemaVersion: 1.1`，三组口径完全一致 | **已收口（v1.3.1）** |
| **SYNC-03** | **未成年枚举与 R1 资产范围** | 美术规格书沿用旧称 `Child` 且首期聚焦茅草屋/农田/5类居民；冻结版 PRD 统一为 `Minor` 并扩展至 12 个 P0 3D Prefab（含荒寨县署/地形/水渠/垂柳/工匠/差役）+ 8 张 P1 UI 图标 | 枚举统一以冻结版 **`Minor / Adult / Elder`** 为准；其余未到位的 P0/P1 资产由程序白盒 Fallback 兜底，不阻塞开发 | 已同步 |
| **SYNC-04** | **Git `.meta` 与统一提交流程** | 仓库现有 Design/Art 新增与改动文件，其中 `Assets/_Project/Configs/Json/*.json` 需伴随 `.meta` 规范提交 | 由程序小组经 Unity 刷新确认 `.meta` 完整后，按制作人授权统一提交 | 待程序处理 |
| **D-10** | **地面美术严禁画死网格线** | 制作人明确指出：地面露着线破坏自然感，网格属于程序逻辑层 | 策划从 `asset_manifest_r1.json` 移除“底板叠加 4×4m 墨线网格”要求；美术交付纯粹自然江南草土地表；程序仅在建造/框选/可选调试开关开启时通过代码/Shader 动态绘制格网 | **制作人已拍板（立刻执行）** |
| **D-11** | **正式切换「HD-2D 丹青微缩画卷」管线（v1.3.2）** | 制作人拍板全面绕开复杂 3D 建模与绑骨，发挥高精 2D 丹青矿彩优势 + 保留 Unity 3D URP 实时光影/阴影代理/水波与粒子 | ① 美术即刻停 3D，按统一 45° 斜俯视、左上暖阳、去死黑投影、底部中心 Pivot 规范双线并行产出 12 项 P0 贴图/立片（落库 `Textures/HD2D/` 与 `Sprites/HD2D/`）；<br>② 程序零返工保留 Core/单位格/框选，升级镜头默认 `allowYawRotation = false`（固定 45°）并构建 HD-2D Prefab 自动装配器（AlphaClip+ZWrite + `ShadowsOnly` 阴影盒 + 人物程序微动画）；<br>③ 8 张 64×64 UI 图标与 5 张 2D 工笔头像继续沿用 | **已拍板 · 全组切换执行中** |
| **D-12** | **单场景收口 & 顶栏极简重构** | 制作人反馈场景太多且顶栏杂乱，要求聚焦唯一测试场景并清爽布局 | 程序已清理 4 个空壳占位场景，全工程与 Build Settings 仅保留 `Sandbox_SystemTest.unity`；工作台顶栏由双行 112px 重构为单行 44px（预设/镜头复位/调试格网收纳进下拉浮层，历史回看滑条归位右侧日统计页签） | **已落地** |

---

## 三、三组当前任务分派

- **Design 策划小组（`Design`）**：R1 需求文档与初始 JSON 已冻结交付，进入答疑与验收配合阶段；待 `SYNC-01/02` 敲定后配合微调清单字段。
- **美术小组（`Art`）**：待制作人完成茅草屋/农田/居民样稿与 3D 生产管线（本地 Blender 5.3.1 vs Tripo 3D）拍板后，按 `SYNC-01~03` 对齐后的规范分批交付 P0 3D 资产与 P1 图标/2D 工笔头像。
- **程序小组（`Engineering`）**：按 `r1_requirements.md` 与 `r1_scene_config_and_assets.md` 启动 R1 全面实现（纯 C# Core + EditMode 单测 → 2.5D 镜头控制 → JSON 场景加载器与 Fallback 兜底 → `Sandbox_SystemTest.unity` 三页签工作台），并负责刷新 `.json.meta` 与全量编译/AC-01~AC-11 验收。
