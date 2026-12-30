# R2 里程碑统筹与验收看板（PM 基线）

> **迭代状态**：**R2 需求冻结定稿（v2.1.1 · 含 `D-13` 全场景 HD-2D Idle 活态硬规则，制作人已拍板启动 R2 开发）**  
> **维护人**：PM（`R0 - PM`）  
> **前置基线**：R1 HD-2D 12 个正式 Prefab 与 `Sandbox_SystemTest.unity` 已装配实机验收通过（待制作人授权清理废弃低精 `.fbx` 并打 `[R1]` Git 基线节点）。

---

## 一、R2 冻结范围（7 大模块 + `R2-AC-01 ~ R2-AC-10`）

主需求文档：[r2_requirements.md](../design/r2_requirements.md) · 详设：[sys_identity_v1.md](../design/systems/sys_identity_v1.md) · [sys_economy_base_v1.md](../design/systems/sys_economy_base_v1.md) · [sys_agriculture_v1.md](../design/systems/sys_agriculture_v1.md) · 预设：[scene_r2_economy_default.json](../../Assets/_Project/Configs/Json/scene_r2_economy_default.json)

| 模块 | 名称 | 类型 | 负责组 | 核心职责与交付 |
| :--- | :--- | :--- | :--- | :--- |
| **R2-M1** | **身份系统 v1**（`MingCounty.Core.Identity`） | 新增抽离 | 程序 | `IdentityBase` 基类 + 5 类初始身份（`Minor/Unassigned/Farmer/Artisan/Bailiff`）、准入、行业覆盖、劳力权重、改职回调自动解绑与外观键映射 |
| **R2-M2** | **时间底座 v1.1**（`MingCounty.Core.Time`） | 升级系统 | 程序 | 正式引入四季（春/夏/秋/冬各 90 天）与 `OnSeasonChanged` 事件 |
| **R2-M3** | **基础经济系统 v1**（`MingCounty.Core.Economy`） | 新增抽离 | 程序 | `IndustryBase + ProductionSiteBase` 双基类架构（可配人力/产量/覆盖效率虚方法/6态周期机/季节与结算钩子），以 `MockCraftIndustry` 单测验扩展性（`R2-AC-02`） |
| **R2-M4** | **农业行业 v1**（`MingCounty.Core.Economy.Agriculture`） | 升级系统 | 程序 + 美术 | 继承 `IndustryBase`：`5×5=25` 格标准单位田（满产 `1800` 粮）、方案 A 超负荷减产/人多封顶、四季农时（春播/夏长日采样/秋收分批入民居/10月1日入冬枯萎）、框选单边放宽至 `10×10`、开垦费 `4` 钱/格 |
| **R2-M5** | **居民系统 v1.1**（`MingCounty.Core.Population`） | 升级系统 | 程序 | 改为引用 `IdentityId`；Lv1 茅草屋默认储粮上限外置提升至 **`2000`**（无房仍严格为 `0`） |
| **R2-M6** | **测试场景工作台 v2**（唯一场景 `Sandbox_SystemTest.unity`） | 升级系统 | 程序 | 严格沿用 D-12 单场景 + 单行 `44px` 顶栏（`居民\|身份\|经济·农业\|金融` + 季节显示 + `+1季(90天)` 步进）+ `scene_r2_economy_default.json` + 冬季枯泥切换 |
| **R2-M7** | **HD-2D 人物动画、全场景 Idle 活态（`D-13`）与沙盘交互表现 v1** | 新增表现 | 程序 + 美术 | ① **全场景所有 HD-2D 图片均具错相 `Idle` 活态**（人物呼吸张望、垂柳风摆、水渠流动、风吹稻浪、茅屋炊烟/寨署飘带暖光、状态标悬浮与连线流动）；<br>② 5 态人物动画（待机/行走翻面弹跳/挥锄/割稻/运粮往返茅屋）+ 飘字/果冻弹跳/改职闪环/减员墨烟；<br>③ 悬停 Tooltip/点选「人↔屋↔田」关联虚线/选中农民点田快捷派工 |

---

## 二、R2 HD-2D 增补美术资产路径约定（美术 & 程序零返工对齐）

严格沿用 `D-11` HD-2D 透明底 PNG 管线（`512×512` 人物标尺 `256 px/m` = `2.00m`、脚底对齐 `X=256, 距底 8px`、统一 45° 斜俯视、左上暖阳、零地面黑影）：

| 优先级 | 资产 | 仓库约定路径 | 状态 |
| :--- | :--- | :--- | :--- |
| **P0** | 冬季枯萎/休耕水田贴图（`4×4m` 无缝） | `Assets/_Project/Art/Textures/HD2D/T_HD2D_RicePaddy_Winter_D.png` | **已在仓**（请美术复核确认适配 R2 冬季枯萎） |
| **P0** | 农夫挥锄/插秧姿态透明立片 | `Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentFarmer_WorkHoe.png` | 待美术产出（缺失时程序自动回退基础农夫立片+程序挥动动画） |
| **P0** | 农夫背粮/提筐运粮姿态透明立片 | `Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentFarmer_CarryGrain.png` | 待美术产出（缺失时程序自动回退基础农夫立片+程序负重步态） |
| **P1** | 农夫行走第 2 步帧（可选加分） | `Assets/_Project/Art/Sprites/HD2D/Units/SP_HD2D_Unit_ResidentFarmer_Walk2.png` | 可选增补 |
| **P1** | 轻量粒子贴图（炊烟/水花/稻穗/微尘） | `Assets/_Project/Art/Sprites/HD2D/VFX/SP_HD2D_VFX_{SmokePuff,Splash,RiceGrain,Dust}.png` | 可选增补（缺失时程序内置柔和圆形/丹青粒子材质兜底） |

---

## 三、R1 收口与 Git 卫生提醒

- **R1 Git 基线**：当前仓库 `HEAD` 仍停留在 `aee1768 [R0] init`；待制作人确认是否清理 `Assets/_Project/Art/Models/` 下已废弃的旧 Blender 3D `.fbx` 脚本粗模后，建议先打一个干净的 `[R1] HD-2D baseline` 提交作为安全回退点，再推进 R2 提交。
- **跨组边界**：美术仅更新 `Assets/_Project/Art/` 与 `docs/art/`；程序负责 `Scripts/`、`Prefabs/`、`Scenes/`、`Configs/Json/*.meta` 与自动化验收测试，互不踩踏。
