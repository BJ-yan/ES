# 系统策划案：农业系统 v0.1.1（Agriculture System · R1 起步版 + D-09 自定义 M×N 单位格补丁）

> **迭代归属**：R1（需求类型：**新增系统 · 最小起步版 v0.1.1**）  
> **维护小组**：Design 策划小组  
> **文档状态**：**v0.1.1 补丁定稿（对应 R1 v1.3.1，含 D-09 单位格与 D-09b 框选建造）** —— 已汇入 R1 总需求文档 [r1_requirements.md](../r1_requirements.md)  
> **定位**：基于全项目统一单位格体系（`1×1 = 4.0×4.0m`），搭建“自定义 `M×N` 开垦农田 → 农民耕种 → 周期产粮 → 农业收租分成”的最小可跑骨架，在系统测试场景中与「居民系统 v1」「金融系统 v0.1」串联跑通时间轴验证；地形肥力、四季节气、种子农具与自愿择业留待后续版本升级细化。

---

## 1. 系统边界（v0.1.1 做什么 / 不做什么）

- **v0.1.1 要做**：
  - 支持在统一网格坐标系内**自定义矩形尺寸 `M × N`（宽 × 高，单位格）**开垦农田，并执行越界与网格占用冲突校验；
  - 开垦费用与最大容工上限均按面积 `AreaCells = M × N` 线性缩放；
  - 3D 场景表现由 `M × N` 个可四边无缝拼接的 `4.0×4.0m` 农田模块（`PF_Bld_RicePaddy_Lv1`）平铺组成，并可按生长进度同步切换 `Stage_01/02/03` 表现；
  - 将存活 `Farmer` 绑定至农田耕种，按固定周期产粮并依据**农业收租率**分成：农户自留粮送入居民系统（受无房不可储粮约束），官府收租折算入县库资金。
- **v0.1.1 不做（后续升级细化）**：土地肥力差异、多作物种类、春播秋收季节波动、农具种子启动成本、不规则多边形田块、官仓实粮储存与市场售卖。

---

## 2. 自定义 `M×N` 农田核心规则

1. **尺寸范围与占地校验**：
   - 允许自定义 `widthCells (M)` 与 `heightCells (N)`，外置默认范围 **`1 ≤ M ≤ 6`、`1 ≤ N ≤ 6`**（即最小 `1×1 = 1` 格，最大 `6×6 = 36` 格）；
   - 农田总面积：`AreaCells = widthCells * heightCells`；
   - 开垦时指定起始格 `(gridX, gridZ)`（测试面板未指定坐标时，由系统自动扫描寻找首个不越界且未被占用的 `M×N` 空矩形）；若越界、尺寸非法或任一格已被建筑/其他农田占用，拒绝开垦并返回明确失败码。
2. **开垦费用（对接金融系统 v0.1）**：
   - `BuildCost = costPerCellCoin * AreaCells`（默认 **`20` 钱/格**）；
   - 示例：`1×1` = `20` 钱、`2×2` = `80` 钱、`3×2` = `120` 钱；县库余额不足时禁止开垦。
3. **最大容工数与劳力绑定**：
   - `MaxWorkers = maxWorkersPerCell * AreaCells`（默认 **`1` 名农民/格**）；
   - 示例：`1×1` 最多容 `1` 名农民、`2×2` 最多容 `4` 名农民、`3×2` 最多容 `6` 名农民；
   - 仅 `IsAlive && Profession == Farmer` 的居民可绑定至农田（`Adult` 效率 `1.0`，`Elder` 效率 `0.5`），每名农民同一时间最多绑定 1 块农田；
   - 若绑定农民死亡或被强制改为非 `Farmer` 职业，日结开始前自动解绑释放工位。
4. **周期产粮与收租分成**：
   - 有至少 `1` 名有效农民在岗的农田，每日 `DaysSinceLastHarvest += 1`（无人在岗暂停累计）；
   - 达到 `harvestCycleDays`（默认 `30` 天）触发收获并清零计数：
     - **按实际在岗农民结算**（杜绝“建 6×6 大田只派 1 人白嫖全田产量”）：每名在岗农民贡献 `GrossGrain = grainPerWorkerPerHarvest * AgeEfficiency`（青壮默认 `60` 单位，整块田满编峰值产出为 `AreaCells × maxWorkersPerCell × 60`）；
     - **官府收租**：`RentGrain = GrossGrain * FarmRentRate`，v0.1 直接按 `rentGrainToCoinRate`（默认 `1.0`）折算为财政收入写入金融系统 `AddCountyIncome`；
     - **农户自留**：`KeepGrain = GrossGrain - RentGrain`，调用居民系统 `DeliverFoodToHousehold(resident.HouseholdId, KeepGrain)`。
5. **3D 模块化平铺与生长阶段映射**：
   - 整块 `M×N` 农田由程序按占据格 `x ∈ [gridX, gridX+M-1]`、`z ∈ [gridZ, gridZ+N-1]` 实例化 `M×N` 个 `bld_rice_paddy_lv1`（`4.0×4.0m`）；
   - 按 `progress = DaysSinceLastHarvest / harvestCycleDays` 同步驱动各格 `PF_Bld_RicePaddy_Lv1` 的 3 阶段子节点显隐：`0% ~ 33%` → `Stage_01_Transplant`，`34% ~ 79%` → `Stage_02_Growing`，`80% ~ 100%` → `Stage_03_Harvest`（无人在岗时保持 `Stage_01_Transplant` 或停滞）。
6. **3D 沙盘框选建造交互（D-09b 拍板）**：
   - **进入建造态**：点击农业测试面板主按钮 `[框选开垦农田]` 进入农田框选建造态；
   - **鼠标左键拖拽框选**：在中央 3D 沙盘按住左键拖拽，通过地面射线拾取自动吸附至 `4.0m` 单位格，将起点格与当前格规范为矩形 `(minGridX, minGridZ, widthCells, heightCells)`；
   - **实时预览与合法性着色**：地面同步显示 `M×N` 预览网格框及随行浮标（`M×N 格 | 费用 {M*N*20} 银钱 | 容工 {M*N} 农`），并实时校验尺寸范围（`1~6`）、地图边界、网格占位冲突与县库余额：
     - **合法**：丹青石绿/汁绿半透明高亮（参考 `#667D52`）；
     - **非法**：陈朱砂半透明警示（参考 `#A84232`）并显示具体拦截原因（超尺寸/越界/格位被占/银钱不足）；
   - **落田与退出**：松开鼠标左键时若合法则扣款、注册农田并平铺生成 `M×N` 格模块；若非法则不落田并提示原因。按 `Esc` 或**鼠标右键短按**（拖动 `< 6px`）取消框选并退出建造态；
   - **输入隔离**：框选占**鼠标左键**，右键长拖（`>= 6px`）仍正常执行 2.5D 镜头平移，建造态中可自由 `WASD`/滚轮/旋转调整视角；鼠标悬停任何 UI 面板时屏蔽框选起点触发。
   - **测试快捷入口保留**：面板保留折叠/辅助区「快速填 `M×N` 自动寻空位开垦」，方便一键压测与无场景 `EditMode` 单测。
7. **日结顺序**：农业日结在**居民食物日结之前**执行，确保收获当日的粮食可立即计入当日口粮与有房储粮。

---

## 3. 数据结构与配置表（`MingCounty.Core.Agriculture`）

### 运行时状态
- `GridFootprint`：`GridX (int)`、`GridZ (int)`、`WidthCells (int)`、`HeightCells (int)`、`AreaCells => WidthCells * HeightCells`
- `FarmlandPlotState`：`PlotId (int)`、`Footprint (GridFootprint)`、`MaxWorkers (int)`、`AssignedResidentIds (List<int>)`、`DaysSinceLastHarvest (int)`、`TotalGrainProduced (float)`
- `AgricultureState`：`FarmRentRate (float, 默认 0.30, 范围 0.0~0.9)`、`Plots (List<FarmlandPlotState>)`

### 配置表 `CFG_AgricultureV01Rules`
```json
{
  "cellSizeMeters": 4.0,
  "minWidthCells": 1,
  "maxWidthCells": 6,
  "minHeightCells": 1,
  "maxHeightCells": 6,
  "costPerCellCoin": 20.0,
  "maxWorkersPerCell": 1,
  "harvestCycleDays": 30,
  "grainPerWorkerPerHarvest": 60.0,
  "adultEfficiency": 1.0,
  "elderEfficiency": 0.5,
  "defaultFarmRentRate": 0.30,
  "minFarmRentRate": 0.0,
  "maxFarmRentRate": 0.90,
  "rentGrainToCoinRate": 1.0
}
```

### 对外接口
- `TryBuildFarmland(int widthCells, int heightCells, int? gridX = null, int? gridZ = null)`（返回详细结果码：`Success / InvalidSize / OutOfBounds / GridOccupied / InsufficientFunds`）
- `RemoveFarmland(int plotId)`（同时释放所占全部 `M×N` 单位格）
- `AssignFarmerToPlot(int residentId, int plotId)` / `UnassignFarmer(int residentId)` / `AutoAssignIdleFarmers()`
- `SetFarmRentRate(float rate)`
- 事件：`OnFarmlandBuilt(plot)`、`OnFarmlandRemoved(plotId)`、`OnHarvestCompleted(plotId, grossGrain, rentGrain, keepGrain, rentCoin)`
