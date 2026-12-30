# 明代县官模拟经营 · Unity 工程架构与规范（R0）

> 适用对象：程序 / 美术 / 策划 / PM  
> 维护责任：程序小组（Engineering Team）

---

## 1. 引擎与渲染环境

| 项目 | 选型与配置 | 说明 |
| --- | --- | --- |
| 目标平台 | **PC（Windows / macOS）为主** | 基准分辨率 `1920x1080`（16:9），键鼠交互与桌面级 3D URP 写实光影优先，暂不为移动端做妥协 |
| Unity 版本 | **Unity 2022.3.62f3 LTS** (`96770f904ca7`) | 严禁在未经 PM 通知下自行升级版本 |
| 渲染管线 | **3D URP** (`com.unity.render-pipelines.universal@14.0.12`) | 契合《海岛大亨》《文明》2.5D 斜俯视写实光影，支持后处理与扩展 Renderer Feature |
| 色彩空间 | **Linear** | 写实 PBR 材质与光照标配 |
| UI 技术栈 | **uGUI + TextMeshPro** | `MingCounty.UI` 显式引用 `UnityEngine.UI` 与 `Unity.TextMeshPro`，适配 PC 键鼠与高分屏 `CanvasScaler` |
| 配置表工作流 | **CSV + JSON** | 二维数值表采用 CSV、复杂嵌套结构/事件/全局常量采用 JSON，统一收口 `Assets/_Project/Configs/` 并由编辑器校验 |
| 渲染资产 | `Assets/_Project/Settings/URP_PipelineAsset.asset`、`URP_UniversalRenderer.asset`、`DefaultVolumeProfile.asset` | Graphics Settings 与全部 6 档 Quality Settings 均已显式绑定 URP，不会回退 Built-in |
| 核心 UPM 包 | `com.unity.render-pipelines.universal@14.0.12`、`com.unity.ugui@1.0.0`、`com.unity.textmeshpro@3.0.9`、`com.unity.inputsystem@1.19.0`、`com.unity.ai.navigation@1.1.7`、`com.unity.test-framework@1.4.6`、`com.unity.ide.rider@3.0.40`、`com.unity.ide.visualstudio@2.0.31` | 由 UPM 自动解析兼容版本，禁止手改 `Packages/manifest.json` 填入未验证版本号；`Cinemachine` 暂不引入 |
| 输入后端 | `Active Input Handling = Both` | 过渡期同时兼容新版 Input System 与常规编辑器/UI 组件 |
| 序列化与版本控制 | `Force Text` + `Visible Meta Files` | 配合根目录 `.gitignore` 与 `.gitattributes` 使用；所有资产必须连同 `.meta` 一并提交 |

---

## 2. 工程目录规划

本项目所有自研代码、资产与场景统一收口在 `Assets/_Project/` 下；第三方插件统一隔离在 `Assets/ThirdParty/`；跨团队文档统一在 `docs/` 下。

```text
ES/
├── .gitignore
├── .gitattributes
├── Packages/                              # UPM 依赖清单（manifest.json / packages-lock.json）
├── ProjectSettings/                       # Unity 工程设置（版本、渲染、画质、场景列表等）
├── docs/                                  # 跨团队协作文档
│   ├── pm/                                # 排期、里程碑、会议纪要
│   ├── design/                            # 玩法策划案、数值表、系统规则
│   ├── art/                               # 美术风格指南、资产规范、色板与光影参考
│   └── engineering/                       # 技术架构、工程规范（本文档）
└── Assets/
    ├── ThirdParty/                        # 第三方插件 / Asset Store 资产隔离区
    └── _Project/                          # 项目全部自研内容
        ├── Art/                           # 美术与音频原始资源
        │   ├── Animations/                # 动画片段、Animator Controller
        │   ├── Audio/
        │   │   ├── Ambience/              # 环境音（市井、风声、雨声等）
        │   │   ├── BGM/                   # 背景音乐
        │   │   └── SFX/                   # 界面/建造/军事/政令音效
        │   ├── Fonts/                     # 字体与 TMP SDF Font Asset
        │   ├── Materials/                 # URP 材质（含 M_Ref_* 白盒参考材质）
        │   ├── Models/
        │   │   ├── Buildings/             # 县衙、民宅、农田、市集、城防等建筑模型
        │   │   ├── Characters/            # 县官、衙役、百姓、兵丁角色模型
        │   │   ├── Environment/           # 地形、植被、水体、道路、山石
        │   │   └── Props/                 # 摊位、旗帜、轿子、农具等摆件
        │   ├── Shaders/                   # 自定义 URP Shader / ShaderGraph
        │   ├── Sprites/
        │   │   ├── Icons/                 # 资源、政令、建筑、兵种图标
        │   │   ├── Portraits/             # 人物立绘与头像
        │   │   └── UI/                    # 奏折、边框、九宫格面板与印章切片
        │   ├── Textures/                  # 模型贴图（Albedo/Normal/Mask）
        │   └── VFX/                       # 粒子、炊烟、天气与建造反馈特效
        ├── Configs/                       # 策划配置数据资产（CSV 二维表 / JSON 结构表）
        │   ├── Csv/                       # 建筑、政令、兵种、赋税与人口系数等二维数值表（UTF-8 无 BOM）
        │   └── Json/                      # 事件分支、剧本初态、律法组合与全局平衡常量（UTF-8 无 BOM）
        ├── Prefabs/                       # 预制体
        │   ├── Buildings/                 # 建筑预制体
        │   ├── Environment/               # 地块与环境预制体
        │   ├── System/                    # 相机、管理器与全局服务预制体
        │   ├── UI/                        # HUD、面板、弹窗与列表项预制体
        │   └── Units/                     # 单位、巡逻衙役与兵卒预制体
        ├── Scenes/                        # 标准游戏与联调场景
        │   ├── Bootstrap.unity            # [Build 0] 启动与全局服务初始化入口
        │   ├── MainMenu.unity             # [Build 1] 主菜单与读档入口
        │   ├── CountyGameplay.unity       # [Build 2] 县城主玩法场景（含 2.5D 参考相机与光照）
        │   └── Sandbox_ArtTest.unity      # [仅开发] 美术风格/光影/建筑比例白盒联调场景
        ├── Scripts/                       # C# 源码（按 Asmdef 严格分层）
        │   ├── Bootstrap/                 # MingCounty.Bootstrap（启动入口与依赖装配）
        │   ├── Core/                      # MingCounty.Core（纯 C# 核心模拟层，禁止引用 UnityEngine）
        │   │   ├── Economy/               # 赋税、粮储、财政与生产模拟
        │   │   ├── Law/                   # 律法、政令与修正器系统
        │   │   ├── Military/              # 招兵买马、操练、治安与城防模拟
        │   │   ├── Population/            # 人口增长、流民、民心与繁荣度演化
        │   │   ├── Save/                  # 纯数据快照与序列化契约
        │   │   └── Time/                  # 明代纪年、日/月/季/年时间推进与调度
        │   ├── Data/                      # MingCounty.Data（配置 Schema 与 ScriptableObject）
        │   ├── Editor/                    # MingCounty.Editor（工程校验、导表与场景工具）
        │   ├── Gameplay/                  # MingCounty.Gameplay（2.5D 相机、地块建造、表现同步）
        │   ├── Tests/
        │   │   ├── EditMode/              # MingCounty.Tests.EditMode（纯逻辑与工程守卫测试）
        │   │   └── PlayMode/              # MingCounty.Tests.PlayMode（场景流转与集成回归测试）
        │   └── UI/                        # MingCounty.UI（HUD、奏折/政令界面绑定）
        └── Settings/                      # URP 管线、Renderer、GlobalSettings 与 VolumeProfile
```

---

## 3. 代码程序集（Asmdef）分层依赖规范

核心架构原则：**模拟逻辑与表现层彻底解耦，数据配置驱动，单向无环依赖**。

```mermaid
flowchart TD
    Bootstrap["MingCounty.Bootstrap"] --> Gameplay["MingCounty.Gameplay"]
    Bootstrap --> UI["MingCounty.UI"]
    Bootstrap --> Data["MingCounty.Data"]
    Bootstrap --> Core["MingCounty.Core (Pure C#, noEngineReferences=true)"]
    Gameplay --> Data
    Gameplay --> Core
    UI --> Data
    UI --> Core
    Data --> Core
    Editor["MingCounty.Editor (Editor Only)"] --> Bootstrap
    EditTests["MingCounty.Tests.EditMode"] --> Editor
    PlayTests["MingCounty.Tests.PlayMode"] --> Bootstrap
```

### 硬性约束

1. **`MingCounty.Core` 强制纯 C#**：`.asmdef` 已启用 `"noEngineReferences": true`，由编译器禁止引入 `UnityEngine` / `UnityEditor`。所有时间、经济、律法、军事、人口、存档快照计算必须在 `Core` 内实现，支持确定性复现与高速无场景单元测试。
2. **`Gameplay` 与 `UI` 互不直接依赖**：两者只依赖 `Core` 与 `Data`，通过事件/只读状态视图交互，由 `Bootstrap` 统一完成依赖注入与装配。
3. **`Editor` 严禁被运行时程序集引用**：编辑器工具、导表校验、白盒搭建脚手架全部放入 `MingCounty.Editor`（`includePlatforms: ["Editor"]`）。
4. **测试分离**：数值规则、状态演化与配置校验优先写 `EditMode` 测试（毫秒级执行）；相机、输入、场景加载与 UI 交互写 `PlayMode` 测试。

---

## 4. 资产命名规范

采用 **英文帕斯卡命名 + 类型前缀**，禁止在路径与文件名中使用中文、空格或特殊符号（避免跨平台构建及资源加载异常）。

| 资产类别 | 前缀 | 存放路径 | 示例 |
| --- | --- | --- | --- |
| 场景 | 无前缀（沙盒用 `Sandbox_`） | `Assets/_Project/Scenes/` | `CountyGameplay.unity`、`Sandbox_ArtTest.unity` |
| 预制体 | `PF_` | `Assets/_Project/Prefabs/<分类>/` | `PF_Bld_YamenHall.prefab`、`PF_UI_DecreePanel.prefab` |
| 模型（FBX） | `SM_`（静态）/ `SK_`（骨骼） | `Assets/_Project/Art/Models/<分类>/` | `SM_Bld_HouseLv1.fbx`、`SK_Char_Magistrate.fbx` |
| 材质 | `M_`（白盒参考用 `M_Ref_`） | `Assets/_Project/Art/Materials/` | `M_Bld_GreyBrick.mat`、`M_Ref_Ground.mat` |
| 贴图 | `T_` + 通道后缀（`_D/_N/_M/_R`） | `Assets/_Project/Art/Textures/` | `T_Bld_GreyBrick_D.png`、`T_Bld_GreyBrick_N.png` |
| 自定义 Shader | `SG_`（ShaderGraph）/ `SH_`（HLSL） | `Assets/_Project/Art/Shaders/` | `SG_Env_Water.shadergraph` |
| UI 精灵 / 图标 | `UI_` / `IC_` / `PT_` | `Assets/_Project/Art/Sprites/<分类>/` | `UI_Frame_Memorial.png`、`IC_Res_Silver.png` |
| 音频 | `BGM_` / `SFX_` / `AMB_` | `Assets/_Project/Art/Audio/<分类>/` | `SFX_UI_SealStamp.wav`、`AMB_Town_Day.ogg` |
| 配置资产（CSV / JSON） | `TBL_`（CSV）/ `CFG_`（JSON） | `Assets/_Project/Configs/Csv/`、`Json/` | `TBL_Building.csv`、`TBL_Decree.csv`、`CFG_GlobalBalance.json` |

---

## 5. 场景流转与 Build Settings 规范

Build Settings 已按如下顺序登记：

| Build Index | 场景路径 | 进包状态 | 职责说明 |
| --- | --- | --- | --- |
| `0` | `Assets/_Project/Scenes/Bootstrap.unity` | Enabled | 唯一合法启动入口：初始化配置、存档、音频与全局服务后进入 `MainMenu` |
| `1` | `Assets/_Project/Scenes/MainMenu.unity` | Enabled | 主菜单：开始新任期、继续读档、设置与退出 |
| `2` | `Assets/_Project/Scenes/CountyGameplay.unity` | Enabled | 县城主玩法场景：已预置 2.5D 斜俯视参考主相机（`45°` 俯角、`FOV 35`）、暖日光主平行光、URP `Global Volume` 与分层节点 |
| `3` | `Assets/_Project/Scenes/Sandbox_ArtTest.unity` | Disabled | 美术风格/光影/建筑比例白盒联调场（内置 1.75m 人高、4x4m 地块、8x5x6m 衙署体量参照物，与主玩法光照/后处理同源，不进正式出包） |

> 工程维护菜单：`MingCounty -> Setup -> Run R0 Project Bootstrap`（对应 `MingCounty.Editor.ProjectSetupTool.RunR0Bootstrap`），可用于在环境重置或白盒验证时幂等检查并修复基础 URP 与场景基线。
