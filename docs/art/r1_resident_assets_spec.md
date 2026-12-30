# R1 居民系统 · HD-2D 丹青微缩画卷美术交付清单（Track A · v1.3.2 锁版）

> **迭代归属**：R1（`D-09 / D-10 / D-11` 全部锁定）  
> **维护小组**：美术小组（Art Team）  
> **管线定调**：**HD-2D 丹青微缩画卷**（固定 45° 斜俯视 + Unity 3D URP 实时光影 & `ShadowsOnly` 阴影盒 + 高精度 2D 透明底丹青立片 / 无缝贴图，**全面停用低精 3D 建模与绑骨**）  
> **上游对齐**：[r1_scene_config_and_assets.md](../design/r1_scene_config_and_assets.md) · [asset_manifest_r1.json](../../Assets/_Project/Configs/Json/asset_manifest_r1.json)（v1.2）

---

## 一、四大出图与质检硬红线（全量自检通过）

1. **统一 45° 斜俯视视角**：建筑、垂柳、稻秧立片均锁定 45° 斜俯视等轴视角；
2. **统一左上 45° 暖阳受光**；
3. **严禁自带死黑地面投影**：所有透明底 RGBA PNG 均完成外部地面投影清除、边缘颜色去污染（防白边）与透明区 RGB 像素外扩（防 Unity Mipmap 白边），并经**深炭底 `#21262B` + 江南地表底双背景压测通过**；所有立片均为**底边水平中心对齐（Unity Pivot = `(0.5, 0.0)`）**；
4. **地面严守 `D-10` 红线**：地表贴图纯粹自然江南草土/宣纸底色，**零网格线**；四边经半偏移无缝合成（`2×2` 平铺检验零接缝）。

---

## 二、Track A 已入库交付资产总表（零冲突，不动 Track B `Units/`）

### 2.1 无缝地表 / 水渠 / 水田贴图（`Assets/_Project/Art/Textures/HD2D/`）

| 文件名 | 规格与特性 | 对接 `assetKey` | 质检结果 |
| :--- | :--- | :--- | :--- |
| `T_HD2D_GroundJiangnan_D.png` | `1024×1024` 四边无缝平铺，纯粹自然江南草土/宣纸矿彩（**无网格线**） | `env_ground_jiangnan_flat` | `2×2` 平铺零接缝、`D-10` 通过 |
| `T_HD2D_WaterCanal_D.png` | `1024×512` 沿 X 轴左右无缝平铺，中央石绿水渠 + 上下青石驳岸 | `env_water_canal_strip` | 50% 错位平铺零接缝 |
| `T_HD2D_RicePaddy_Base_D.png` | `1024×1024` 严格 `1×1`（`4×4m`）四边无缝 `M×N` 拼接水田底图 | `bld_rice_paddy_lv1` | `2×2` 拼接自然成细田埂、零闪面 |
| `T_HD2D_RicePaddy_Winter_D.png` | `1024×1024` 冬季枯泥休耕备选底图（供 R2 季节演替备用） | `bld_rice_paddy_lv1`（冬态） | 与主水田 1:1 对齐 |

### 2.2 建筑 / 环境 / 农田作物透明底 HD-2D 立片（`Assets/_Project/Art/Sprites/HD2D/`）

| 文件路径 | 规格与对齐 | 对接 `assetKey` | 质检结果 |
| :--- | :--- | :--- | :--- |
| `Buildings/SP_HD2D_Bld_ThatchHouse_Lv1.png` | `1024×1024` RGBA，底边中心对齐，复用过审江南 Lv1 茅草屋精修去背去地影 | `bld_house_thatch_lv1` | 深/浅双底压测零白边、零地影 |
| `Buildings/SP_HD2D_Bld_YamenLv0.png` | `1024×1024` RGBA，底边中心对齐，荒废寨署（小青瓦/粉墙/旧朱砂门柱/鸣冤鼓/榜栏/照壁，无黄琉璃瓦） | `bld_yamen_lv0` | 深/浅双底压测零白边、零地影 |
| `Environment/SP_HD2D_Env_WillowTree.png` | `1024×1024` RGBA，根底中心对齐，江南水岸飘逸垂柳（细枝叶镂空，非土豆块） | `env_willow_tree` | 深/浅双底压测零白边、枝叶通透 |
| `Crops/SP_HD2D_Crop_Rice_S1.png` | `512×512` RGBA，底部对齐，阶段 1 蓄水插秧嫩苗 | `bld_rice_paddy_lv1`（`Stage_01_Transplant`） | 深/浅双底压测通过 |
| `Crops/SP_HD2D_Crop_Rice_S2.png` | `512×512` RGBA，底部对齐，阶段 2 拔节茂盛汁绿稻丛 | `bld_rice_paddy_lv1`（`Stage_02_Growing`） | 深/浅双底压测通过 |
| `Crops/SP_HD2D_Crop_Rice_S3.png` | `512×512` RGBA，底部对齐，阶段 3 秋熟熟赭金穗稻丛 | `bld_rice_paddy_lv1`（`Stage_03_Harvest`） | 深/浅双底压测通过 |

### 2.3 2D 写实工笔户籍头像（已入库并经 Unity 生成 `.meta`）

存放路径：`Assets/_Project/Art/Sprites/Portraits/`（全部 `512×512` 透明底 PNG，5/5 均为标准 `y` 字形明代交领右衽，已对齐冻结版 `Minor` 枚举）：
- `PT_Res_Minor.png`（幼童）
- `PT_Res_Farmer_M.png`（青壮农夫，已精修校正为标准右衽与纯肩像）
- `PT_Res_Farmer_F.png`（青壮农妇）
- `PT_Res_Elder.png`（老年村民）
- `PT_Res_Unassigned.png`（无业流民）

---

## 三、给程序小组的 Unity 导入与装配要点

1. **Sprite 导入设置**：`SP_HD2D_*.png` 导入为 `Sprite (2D and UI)` 或直接作为 Quad/Card 的 `BaseMap`（材质开启 `Alpha Clipping = ON`，阈值 `0.35–0.45`，`ZWrite = ON`，关闭背面剔除或单面朝向固定 45° 相机），`Pivot` 设为 **`Bottom Center (0.5, 0.0)`**。
2. **阴影代理**：所有立片自身关闭 `Cast Shadows`，改由子物体隐形 `ShadowsOnly` 简化盒体投射实时太阳阴影，避免纸片阴影与地面死黑重影。
3. **旧废弃 `.fbx` 说明**：原试探阶段生成的 3D `.fbx` 暂留原位未删，待程序完成 HD-2D Prefab 装配并经制作人实机验收通过后再统一清理，避免中途断引用。
