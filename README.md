# Building Game

基于 Unity 2022.3.62f3c1 的第一人称放置交互小游戏。

## 运行

1. 使用 Unity 2022.3 打开本工程。
2. 打开 `Assets/Scenes/MainScene.unity`。
3. 进入 Play Mode。

初始画面：

![初始画面](Docs/Screenshots/01-start.png)

## 操作

- `W` `A` `S` `D`：相对当前朝向在 XZ 平面移动；Y 固定为 0，可以走出地图。
- 移动鼠标：调整视角；俯仰限制在 -80° 到 80°。
- 按住 `Alt`：解除鼠标锁定，可以点击 HUD；松开后重新锁定。
- 鼠标左键：选中黄色待操作格；当前没有待操作格时取消选中。
- 鼠标右键：若当前黄色待操作格未占用且金币足够，立即建造一个建筑。
- 选中格离开可操作距离后仍然保留，HUD 按钮继续可用；可操作距离只用于判定黄色待操作格。

选中格与待操作格可以同时存在，红色和黄色线框分别显示：

![选中格与待操作格](Docs/Screenshots/02-selection-and-target.png)

## 规则摘要

- 地图使用 Unity 默认的 Y-up 与 XZ 水平面。可操作格位于 `y=0`，格原点为 `(x,0,z)`，格中心为 `(x+0.5,0,z+0.5)`。
- 角色根节点以脚底为原点，位于出生格中心且 `y=0`。Main Camera 是 Player 的子节点，局部位置固定 `(0,1,0)`。
- 默认朝向为 `+Z`，为了开局能看见 2×2 地图，默认俯角为 35°。
- 待操作格由相机中心射线与 `y=0` 平面的交点决定：交点落入合法地图格，且相机到交点的距离不超过可操作距离时有效。超出范围不会改选其他格。
- 建造消耗金币；金币不足或格已占用时无效果。第一版每格最多一个建筑；底层占用数据按数量保存，为以后多个建筑预留。
- 拆除清除该格全部建筑实例，并按次返还一次配置的返还金币。
- 当前金币不足以建造时，HUD 的建造按钮置灰且不可点击；拆除按钮在格无建筑时置灰。

建筑状态与拆除按钮：

![建造状态](Docs/Screenshots/03-built.png)

菜单弹窗固定居中，只有一个“重置游戏”选单；右上角的 `×` 只关闭菜单：

![菜单弹窗](Docs/Screenshots/04-menu.png)

## 全局配置

在 `MainScene` 的 `GameRoot` 对象上选中 `Main` 组件，展开 **全局初始配置**：

| 字段 | 含义 | 默认值 |
| --- | --- | --- |
| `mapSize` | X 方向宽、Z 方向深，均可操作格数 | `(2, 2)` |
| `playerSpawnCell` | 玩家出生格的 (X, Z) | `(0, 0)` |
| `initialCoins` | 初始金币 | `180` |
| `buildCost` | 建造消耗 | `60` |
| `demolishRefund` | 每次拆除返还 | `30` |
| `operationRange` | 相机到中心射线交点的最大距离 | `3` |

`OnValidate` 会把地图长宽限制为至少 1，把金币限制为至少 1，把费用与距离限制为非负，并把出生格夹到地图内。

开局时复制一份配置快照。重置游戏使用该快照恢复金币、建筑、选中状态、玩家位置与视角，运行时临时改动 Inspector 不会改变本次重置结果。

## 地图与动态 Ground

`Map` 保持在原点，`Ground` 保留为它的子节点。代码在开始和重置时根据地图宽深以及 `Ground` 的网格包围盒计算：

- 位置：`(width / 2, 0, depth / 2)`
- 缩放：`(width / meshSize.x, 1, depth / meshSize.z)`

对当前 10×10 的内置 Plane，默认 2×2 对应位置 `(1,0,1)`、缩放 `(0.2,1,0.2)`。实现不写死 10。

建筑以 `Building.prefab` 为模板，实例直接挂在 `Map` 下，位于对应格中心；Prefab 根节点 Pivot 在底面中心，立方体范围为局部 `y=0..1`。

`CellOutline.prefab` 是只有 12 条边线的 1×1×1 空心立方体，由两个 `LineRenderer` 实例分别应用红色与黄色材质。同一格既是选中格又是待操作格时只显示黄色。

## WebGL 发布准备

WebGL 访问限制相关的适配已提前完成，但尚未执行实际 WebGL 构建，当前也没有生成 `Builds/WebGL` 产物。

- **内置字库**：`Assets/Resources/Fonts/NotoSansSC-Regular.ttf` 与 `NotoSansSC-Bold.ttf` 是 Noto Sans SC 的静态字重子集（SIL OFL 1.1，许可见 `OFL-NotoSansSC.txt`）。`GameHud` 通过 Resources 加载它们，不再调用 `Font.CreateDynamicFontFromOSFont`；浏览器中没有系统字体也不会丢字。
- **WebGL 点击门控**：WebGL 构建启动时先显示“点击开始游戏”遮罩，只有在用户按下遮罩后才请求鼠标锁定。浏览器按 Esc 或鼠标锁定未被授予时，会显示“点击画面继续”；按住 Alt 解锁、松开重新锁定仍保留，若浏览器拒绝无手势的重锁则同样回退到点击继续。该逻辑只在实际 WebGL 平台启用，Editor / Windows 原流程不变。
- **浏览器输入拦截**：自定义模板 `Assets/WebGLTemplates/BuildingGame/index.html` 在画布区域阻止右键上下文菜单，并阻止 Alt 激活浏览器菜单；它同时提供全视口画布和中文加载页。
- **发布设置**：`PlayerSettings.WebGL.compressionFormat = Gzip`、`decompressionFallback = true`、`dataCaching = true`、`threadsSupport = false`、`template = PROJECT:BuildingGame`。
- **Editor 工具**：`Assets/Editor/BuildingGameBuild.cs` 提供菜单 **Tools > Building Game > Configure WebGL Settings** 和 **Build WebGL**。构建动作会保存场景、确认 `MainScene` 在 Build Settings、切到 WebGL、清理 `Builds/WebGL` 后调用 `BuildPipeline.BuildPlayer`，并检查 `BuildReport` 是否为成功。

实际构建完成后，应对 `Builds/WebGL` 目录启动 HTTP 静态服务器（不能直接 `file://` 打开），再在桌面 Chrome / Edge 中验证中文、右键、Alt 和光标锁定流程。

## 主要文件

- `Assets/Scripts/Main.cs`：场景编排、输入、状态刷新、重置。
- `Assets/Scripts/GameConfig.cs`：可在 Inspector 编辑并校验的全局配置。
- `Assets/Scripts/GridGameState.cs`：金币与占用/建筑数量的纯逻辑状态。
- `Assets/Scripts/CellTargeting.cs`：中心射线与 `y=0` 平面的求交判定。
- `Assets/Scripts/FirstPersonPlayer.cs`：第一人称移动和俯仰。
- `Assets/Scripts/GameHud.cs`：运行时构建 Canvas、HUD、菜单和按钮状态。
- `Assets/Scripts/PointerDownTrigger.cs`：WebGL 点击开始遮罩的按下事件转发。
- `Assets/Scripts/CellOutlineView.cs`：线框材质与显隐。
- `Assets/Editor/BuildingGameSetup.cs`：可重复执行的场景/Prefab/材料装配工具。
- `Assets/Editor/BuildingGameBuild.cs`：WebGL 发布设置与构建入口。
- `Assets/Resources/Fonts/`：内置 Noto Sans SC 字体子集、许可证及说明。
- `Assets/WebGLTemplates/BuildingGame/`：静态网页模板。
- `Assets/Prefabs/Building.prefab`、`Assets/Prefabs/CellOutline.prefab`。

如需重建生成内容，关闭 Play Mode 后执行菜单 **Tools > Building Game > Rebuild Scene Setup**。该工具会重建生成的 Prefab/材质并将 `GameRoot` 配置恢复默认值。

## 已验证的实际行为

- 启动：金币 180，玩家 `(0.5,0,0.5)`，相机局部 `(0,1,0)`，初始待操作格 `(0,1)`；未选中时格子 HUD 隐藏。
- 待操作：中心射线命中 `(1,0)` 格心时距离约 1.414 并显示黄色；从距离约 3.162 的位置瞄准同一格无待操作格，拉近到约 2.86 后恢复。
- 超出地图的瞄准无效；玩家位于地图外仍能在距离内瞄准合法格；玩家可自由走出地图且 Y 恒为 0。
- 待操作格与选中格相同时只显示黄色；不同时红、黄同时显示并定位到对应格中心。
- HUD 建造：180 → 120，建筑出现在 `Map/Building [1, 0]` 且位于 `(1.5,0,0.5)`；占用格重复点击金币不变；拆除后回到 150，建筑节点被清除。
- 金币 30 < 60 时建造按钮 `interactable=false` 并显示“金币不足”；点击不会扣款或生成建筑。
- 没有待操作格时，已有选中格的 HUD 仍可建造；拆除返还 30 后按钮重新可用。
- 菜单：打开时释放鼠标并在屏幕中心显示含 `×` 的弹窗；`×` 关闭后重新锁定，不改变选中。
- 重置：清空建筑、金币回到 180、玩家回到出生格、视角回到初始俯角、Ground 恢复、菜单/选中/HUD 隐藏、鼠标重新锁定。
- Ground 动态计算：将地图改为 4×3 并重置后，Ground 位置为 `(2,0,1.5)`、缩放为 `(0.4,1,0.3)`、包围盒尺寸为 4×3。
- 内置字体回归：Editor 下两个字体资源可加载，HUD 文本使用 NotoSansSC-Regular / NotoSansSC-Bold；选中、建造、重置流程正常，且 WebGL 点击门控不会在 Editor 中显示。
