# R1 场景配置加载与美术资源对接规范

> **维护小组**：Design 策划小组（与程序小组、美术小组三方对齐基准）  
> **归属文档**：[r1_requirements.md](r1_requirements.md)  
> **配置文件位置（仓库内）**：  
> - 初步场景配置 JSON：[scene_system_test_default.json](../../Assets/_Project/Configs/Json/scene_system_test_default.json)  
> - R1 资源键映射清单：[asset_manifest_r1.json](../../Assets/_Project/Configs/Json/asset_manifest_r1.json)

---

## 一、核心设计目标：HD-2D 丹青微缩画卷 + 数据驱动零代码热替换

> **重大渲染管线拍板（D-11 · HD-2D 丹青立片方案）**：为绕开复杂 3D 建模与绑骨瓶颈、100% 保留美术高水准 2D 明代丹青矿彩画质，制作人已正式拍板转向 **「HD-2D 丹青微缩画卷」**（固定 `45°` 斜俯视 + 现有 Unity 3D URP 实时光影/阴影代理/粒子水波 + 2D 透明底丹青立片），**对 `MingCounty.Core`、`scene_*.json`、`assetKey` 与统一 `4.0m` 单位格架构零返工**！

为确保「策划配场景 / 美术出 2D 丹青资产 / 程序写加载器」三线并行、互不阻塞：
1. **策划**通过 JSON 定义初始场景（地形尺寸、固定 45° 镜头参数、静态环境、房屋、农田、户与居民、初始县库与收租率），所有对象只引用逻辑键 **`prefabKey`**（不写死路径）。
2. **美术**不再制作复杂 3D FBX 建模与人形绑骨；改为按 `asset_manifest_r1.json` 交付**统一 45° 斜俯视、统一左上暖阳主光、透明底去死影的高清 2D 丹青 PNG 立片与无缝地表/水田贴图**，由程序或美术装入标准 `PF_*.prefab`（含立片 + 隐形阴影盒 + Socket 挂点）。
3. **程序**基于 `scene_*.json` + `asset_manifest_r1.json` 构建统一场景加载器与对象工厂：加载时自动初始化 `MingCounty.Core` 数据并在 3D 沙盘生成对应实体对象；若某 `PF_*.prefab` 尚未提交，加载器按清单内的 `fallbackPrimitive + footprintMeters + fallbackColorHex` 自动生成占位体，**保证零报错、不阻塞开发**。

---

## 二、给程序小组的资源加载与场景初始化对接设计

### 2.1 加载与初始化管线（推荐架构）

```mermaid
flowchart LR
    A["1. 读取 JSON<br/>scene_system_test_default.json<br/>asset_manifest_r1.json"] --> B["2. 清理旧场景对象<br/>重置 Core 世界与随机种子"]
    B --> C["3. 初始化 Core 状态<br/>Time / Finance / Houses<br/>Households / Agriculture"]
    C --> D["4. 资源解析与创建 3D 对象<br/>IAssetProvider.LoadPrefab(key)<br/>(缺失则走 Fallback 白盒兜底)"]
    D --> E["5. 绑定双向映射<br/>HouseId/PlotId/ResidentId<br/>↔ Scene GameObject"]
    E --> F["6. 应用镜头配置<br/>Bounds / Focus / Pitch / FOV"]
```

### 2.2 关键技术契约（防踩坑约定）
1. **Unity `JsonUtility` 原生兼容**：
   - 两份 JSON 均避免裸 `Dictionary` 和顶层数组，全部采用扁平结构与具名数组，可直接使用 `JsonUtility.FromJson`（或 `Newtonsoft.Json`）解析。
   - 所有业务 ID（`houseId / plotId / householdId / residentId`）统一从 `1` 起编；**`<= 0`（约定 `-1`）表示空引用**（如 `houseId: -1` 代表无房户），避免 `JsonUtility` 将 `null` 反序列化成 `0` 造成歧义。
2. **资源加载接口抽象、HD-2D 立片装配与 `M×N` 平铺（`IAssetRegistry / IAssetLoader`）**：
   - 通过 `assetKey` 查 `asset_manifest_r1.json`（或由该 JSON 自动生成的 `CFG_AssetCatalog.asset`）拿到对应 `Prefab` / `Sprite` 引用；
   - **HD-2D Prefab 通用装配规范（保证 3D 立体沙盘感，不显廉价纸片）**：
     - 建筑与垂柳（`HD2D_SpriteCard`）：透明 PNG 立片材质启用 **AlphaClip + 写入深度缓冲（ZWrite On）**，实现真实 3D 前后遮挡（人物绕屋后自然被挡）；立片固定朝向 `45°` 主镜头，背后内置一个极简 **`ShadowsOnly` 隐形阴影代理盒** 投出真实 URP 动态太阳阴影；`scene_*.json` 中对立片建筑的 `rotationY >= 180` 可选映射为立片水平镜像（`flipX`）以丰富朝向变化；
     - 人物（`HD2D_CharacterSprite`）：透明 PNG 立片配脚底柔影或 AlphaClip 阴影投射，通过轻量程序动画（走路轻快微弹跳、左右移动自动 `flipX`、劳作/锄地轻微摇摆与尘土粒子）表现生命力；
     - 地面/水渠/水田（`GroundPlaneTexture` / `GroundTileWithSpriteLayers`）：铺于 3D 平面并叠加 URP 浅水波纹与 2D 透明稻秧分层卡片；
   - **统一单位格换算与占位校验**：所有建筑与农田按 `cellSizeMeters = 4.0m` 与 `(gridX, gridZ, widthCells, heightCells)` 注册网格占用；单格坐标 `(gx, gz)` 映射至世界中心 `(gx * 4.0, 0, gz * 4.0)`，矩形实体中心位于 `((gridX + (widthCells - 1) * 0.5) * 4.0, 0, (gridZ + (heightCells - 1) * 0.5) * 4.0)`；
   - **农田自定义 `M×N` 平铺实例化**：对于 `agriculture.plots` 中每块农田，程序以 `FarmlandPlot_<plotId>` 为父节点，对其覆盖的 `M×N` 个单位格逐格实例化 `tilePrefabKey`（`bld_rice_paddy_lv1`），并按生长进度同步驱动各格 `Stage_01_Transplant / Stage_02_Growing / Stage_03_Harvest` 显隐；
   - **必须内置 Fallback 兜底**：当某 `assetPath` 尚未存在对应 Prefab 时，自动创建指定 `fallbackPrimitive`（`Plane / Cube / Capsule / Cylinder`）、缩放为 `footprintMeters` 并应用 `fallbackColorHex` 材质，且输出一条可读 Warning 日志（不得 Throw 中断加载）。
3. **运行时动态同步（场景对象 ↔ Core 事件）**：
   - **新增实体**：测试面板点击「新增茅屋」「开垦农田」「接纳流民」或触发「本地繁衍新生」时，由对象工厂在空位自动按对应 `assetKey` 实例化 3D 对象并写入映射表；
   - **状态变更**：居民被「强制指派改职」或「满 15 岁成年转无业」时，按新职业/年龄段对应的 `unit_resident_*` 切换外观模型（或材质变体）；户进入断粮或无房状态时，更新房屋/居民头顶状态标；
   - **销毁回收**：居民因断粮/寿终离世或房屋/农田被拆除时，同步销毁对应 3D GameObject 并清理映射表。
4. **多预设热切换**：
   - 顶部功能栏「加载预设」只需扫描/注册多个 `scene_*.json` 文件，点击后复用同一套“清理 → 重建 Core → 重新实例化对象”管线即可。
5. **Unity `.meta` 提醒**：
   - 策划已将初始 JSON 放入 `Assets/_Project/Configs/Json/`，请程序首次打开 Unity 刷新导入后，连同 Unity 自动生成的 `.json.meta` 一并纳入 Git 提交。

---

## 三、给美术小组的 R1 资产准备清单（D-11 · HD-2D 丹青立片与 2D 贴图管线）

> **核心变更（解放建模瓶颈）**：**全面取消复杂 3D FBX 建模与人形骨骼绑定！** 发挥美术 2D 丹青出图高精度优势，严格遵循「方向 C × 江南水乡」矿彩色板与明代史料红线（严禁清代服饰、剃发辫子与皇室黄琉璃瓦），统一输出 **高清透明底 PNG（立片 / 贴图 / 图标）**：
> - **统一出图三大硬红线**：① 建筑/树木/人物一律锁死 **统一 `45°` 斜俯视视角**；② 统一 **左上 `45°` 暖阳受光方向**；③ **严禁在 PNG 里画死黑地面投影**（完全透明抠净，由 Unity URP 隐形阴影盒统一投射真实动态阴影）；
> - **统一地表无死线红线（D-10）**：地面贴图保持纯粹自然无缝草土/宣纸底色，**严禁在美术贴图上画网格线**。

### 3.1 HD-2D 场景贴图与立片预制体（P0 · 共 12 项，0 建模 0 绑骨，统一 `1 格 = 4.0×4.0m`）

| `assetKey` | 目标 Prefab 路径（`Assets/_Project/Prefabs/` 下） | 呈现模式 / 占地 | 对应体量 (m) | 美术 2D 出图与交付要点 |
| :--- | :--- | :---: | :---: | :--- |
| `env_ground_jiangnan_flat` | `Environment/PF_Env_GroundJiangnanFlat.prefab` | 平面无缝贴图 (`25×25`) | `100×100` | `1024/2048` 四方连续江南草土/宣纸底色无缝地表贴图（**D-10 严禁画网格线**） |
| `env_water_canal_strip` | `Environment/PF_Env_WaterCanalStrip.prefab` | 平面贴图 (`10×2`) | `40×8` | 江南浅石绿水渠 + 两侧青石驳岸 2D 贴图（交程序叠加 URP 浅水波纹） |
| `env_willow_tree` | `Environment/PF_Env_WillowTree.prefab` | HD-2D 立片 (`1×1`) | `3×5` | `512/1024` 透明底 PNG：45° 斜俯视江南垂柳/竹丛，去地面死影，树干底中心 Pivot |
| `bld_yamen_lv0` | `Buildings/PF_Bld_YamenLv0.prefab` | HD-2D 立片 (`2×2`) | `8×5` | `1024` 透明底 PNG：45° 斜俯视荒废寨署/简陋公堂（小青瓦+粉墙+旧朱砂门柱），去地面死影 |
| `bld_house_thatch_lv1` | `Buildings/PF_Bld_ThatchHouse_Lv1.prefab` | HD-2D 立片 (`1×1`) | `4×3.4` | `1024` 透明底 PNG：45° 斜俯视江南 Lv1 茅草圩舍（可直接精修复用已过审的茅草屋定稿图去背）；预留 `Socket_DoorEntry / Socket_Smoke / Socket_StatusIcon` |
| `bld_rice_paddy_lv1` | `Buildings/PF_Bld_RicePaddy_Lv1.prefab` | 平铺贴图+分层片 (`1×1`) | `4×4` | 1 张 `4×4m` 四边无缝泥埂水田底图 + 3 组透明 PNG 稻秧分层片（`Stage_01` 插秧 / `Stage_02` 拔节 / `Stage_03` 金穗熟稻；另备冬季枯泥/无秧态） |
| `unit_resident_unassigned` | `Units/PF_Unit_ResidentUnassigned.prefab` | HD-2D 人物立片 | 高 `1.72` | `512` 透明底 PNG：45° 斜俯视明代无业流民粗麻布衣全身像（去地影，脚底中心对齐） |
| `unit_resident_farmer` | `Units/PF_Unit_ResidentFarmer.prefab` | HD-2D 人物立片 | 高 `1.75` | `512` 透明底 PNG：45° 斜俯视明代江南农夫（靛青包头+石青短褐），可加出 1 张持锄/背粮姿态差分图 |
| `unit_resident_artisan` | `Units/PF_Unit_ResidentArtisan.prefab` | HD-2D 人物立片 | 高 `1.75` | `512` 透明底 PNG：45° 斜俯视明代工匠（包头巾+石青灰围裙短衣） |
| `unit_resident_bailiff` | `Units/PF_Unit_ResidentBailiff.prefab` | HD-2D 人物立片 | 高 `1.75` | `512` 透明底 PNG：45° 斜俯视明代差役皂隶（瓦楞帽+铁黑陈朱砂直身、水火棍） |
| `unit_resident_minor` | `Units/PF_Unit_ResidentMinor.prefab` | HD-2D 人物立片 | 高 `1.15` | `512` 透明底 PNG：45° 斜俯视明代幼童（双丫髻/总角+嫩石绿短褐） |
| `unit_resident_elder` | `Units/PF_Unit_ResidentElder.prefab` | HD-2D 人物立片 | 高 `1.66` | `512` 透明底 PNG：45° 斜俯视明代老年村民（深灰布巾+白须+木杖） |

> **产能优势**：美术可直接在现有高准度 2D 出图管线上批量输出以上透明底 PNG（存放至 `Assets/_Project/Art/Sprites/Buildings/`、`Environment/`、`Units/` 或对应 `Textures/`），单资产从数天建模缩短至数十分钟精修去背！

### 3.2 UI 基础图标与 2D 户籍立绘头像（P1）

- **UI 小图标（8 张，64×64 透明底 PNG）**：存放于 `Assets/_Project/Art/Sprites/Icons/`
  - 职业图标（4 张）：`IC_Prof_Unassigned.png`、`IC_Prof_Farmer.png`、`IC_Prof_Artisan.png`、`IC_Prof_Bailiff.png`
  - 资源与预警图标（4 张）：`IC_Res_Grain.png`、`IC_Res_Coin.png`、`IC_State_NoHouse.png`、`IC_State_Starvation.png`
- **2D 工笔户籍头像（延用既有美术规划）**：存放于 `Assets/_Project/Art/Sprites/Portraits/`（`PT_Res_Child / Farmer_M / Farmer_F / Elder / Vagrant.png`）。

### 3.3 预制体制作通用约定（美术 & 程序对齐）
- **轴心（Pivot）**：所有建筑、环境与人物立片 Prefab 的根 Pivot 统一位于**底部中心 `(0, 0, 0)`**，确保程序按 JSON 的 `(x, 0, z)` 直接贴地不悬空；
- **碰撞体（Collider）**：房屋、农田、居民 Prefab 根/子节点附带简单 Box/Capsule Collider，方便后续鼠标点选场景中对象直接选中对应户/人。
