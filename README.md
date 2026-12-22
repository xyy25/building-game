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

## WebGL 构建与手动重新构建

已成功生成静态网页包到 `Builds/WebGL/`：入口 `index.html`，资源位于 `Build/`（`WebGL.loader.js`、`WebGL.data.unityweb`、`WebGL.framework.js.unityweb`、`WebGL.wasm.unityweb`），构建报告为 `Succeeded`，约 7.1 MB。**只修改源码不会自动更新这个目录，必须重新构建。**

- **内置字库**：`Assets/Resources/Fonts/NotoSansSC-Regular.ttf` 与 `NotoSansSC-Bold.ttf` 是 Noto Sans SC 的静态字重子集（SIL OFL 1.1，许可见 `OFL-NotoSansSC.txt`）。`GameHud` 通过 Resources 加载它们，不再调用 `Font.CreateDynamicFontFromOSFont`；浏览器中没有系统字体也不会丢字。
- **WebGL 点击门控**：WebGL 构建启动时先显示“点击开始游戏”遮罩，只有在用户按下遮罩后才请求鼠标锁定。模板监听 `pointerlockchange` / `pointerlockerror` 并通过 `SendMessage` 通知 `Main`，因此浏览器拒绝锁定或按 Esc 释放时会显示“点击画面继续”，不会误以为已锁定。按住 Alt 解锁、松开重新锁定仍保留；若浏览器拒绝无手势的重锁则回退到点击继续。该逻辑只在实际 WebGL 平台启用，Editor / Windows 原流程不变。
- **浏览器输入拦截**：自定义模板 `Assets/WebGLTemplates/BuildingGame/index.html` 在画布区域阻止右键上下文菜单，并阻止 Alt 激活浏览器菜单；它同时提供全视口画布、中文加载页和内联 favicon。
- **发布设置**：`PlayerSettings.WebGL.compressionFormat = Gzip`、`decompressionFallback = true`、`dataCaching = true`、`threadsSupport = false`、`template = PROJECT:BuildingGame`。
- **Editor 工具**：`Assets/Editor/BuildingGameBuild.cs` 提供 **Tools > Building Game > Configure WebGL Settings** 和 **Build WebGL**。

### 改代码后手动重新构建（完整步骤）

1. 回到 Unity 编辑器并保存所有改动（`Ctrl+S`）。确保当前不在 Play Mode；如果在 Play Mode，先点击 Play 按钮停止。若静态服务器正在运行，最好先停止，避免重建时文件占用或浏览器继续读取旧文件。
2. 等待脚本编译和域重载结束，确认 Console 没有编译错误。如果控制台有错误，先修复再继续。
3. 确认当前平台是 WebGL：`File > Build Settings` 中选 **WebGL**；若旁边有 **Switch Platform**，点击并等待重新编译完成。项目必须安装 2022.3.62f3c1 对应的 WebGL Build Support（本机已安装）。
4. 确认 `Scenes In Build` 中只有/至少 `Assets/Scenes/MainScene.unity` 已勾选；并确认 `Main` 组件 Inspector 中已保存的配置就是期望的开局默认值。**场景里保存的序列化值优先于 C# 字段默认值**。
5. 最简单的方式：执行菜单 **Tools > Building Game > Build WebGL**。它会自动：
   - 应用 WebGL 设置（Gzip、DecompressionFallback=true、DataCaching=true、Threads=false、Exception=ExplicitlyThrownExceptionsOnly、模板=PROJECT:BuildingGame）；
   - 保存打开的场景、确保 MainScene 在 Build Settings；
   - 需要时切换到 WebGL 目标；
   - **清空并重建** `Builds/WebGL`；
   - 调用 `BuildPipeline.BuildPlayer` 并检查 `BuildReport`。
6. 等待构建结束，看到 Console 出现 `[BuildingGame] WebGL 构建成功：Succeeded` 才表示完成。若通过脚本调用时 MCP 超时，Unity 可能仍在后台构建，请先查看 Console 和 `Builds/WebGL` 文件是否在写入，不要立即重复触发构建。
7. 如不使用菜单工具，纯手动路线也要设置：`Project Settings > Player > WebGL` 的 Compression Format=`Gzip`、Decompression Fallback=`true`、Data Caching=`true`、Threads Support=`false`；`Resolution and Presentation` 选择自定义模板 **BuildingGame**；然后从 Build Settings 构建到 `Builds/WebGL`。手动构建不会自动清理旧目录，建议先删除旧输出。
8. 重新用静态 HTTP 服务启动 `Builds/WebGL`（不能直接 `file://` 打开）：
   ```text
   python -m http.server 8765 --bind 127.0.0.1 --directory "G:/codes/unity projects/Building Game/Builds/WebGL"
   ```
   浏览器打开 `http://127.0.0.1:8765/`；保持窗口前台、按 `Ctrl+F5` 强制刷新。若仍看到旧版本，关闭该页再打开、用无痕窗口，或在源站清理缓存。
9. 用真人鼠标点击“点击开始游戏”。验证中文、金币栏、左键选中、右键快速建造、按住 Alt 后点击 HUD、菜单与重置。Pointer Lock 需要真实用户手势：如果仍显示“点击画面继续”，请先在前台直接点击游戏画面一次，并确认页面没有被不带 `allow=pointer-lock` 的 iframe 嵌入。

### 手动重建注意事项

- **不要直接改 `Builds/WebGL/index.html` 或 `Build/` 中的文件**：它们会在下次构建时被清理覆盖。所有改动应改 `Assets/WebGLTemplates/BuildingGame/index.html` 或代码后再构建。
- **新增/修改中文界面文案时检查字库子集**：当前字体只包含脚本中实际出现的字符。出现 tofu 方块时，需把新字符补进字体子集或换成完整 Noto Sans SC 字体文件，再重建。
- 修改 `GameConfig` 的字段默认值不会自动覆盖场景对象 `GameRoot/Main` 已保存的配置；请改 Inspector 并保存。`Rebuild Scene Setup` 会把配置恢复为默认值，不要误把它当作普通构建。
- `BuildWebGL` 会先删除 `Builds/WebGL`。不要在该目录中放 `CNAME`、README 或唯一的自定义文件；应放在外部或构建后重新设置。
- 不要在 Play Mode、正在编译/导入资源、或 Console 有编译错误时构建；会得到失败或旧的包。
- `BuildWebGL` 需要 WebGL Build Support。输出在 `Assets` 外更合适；不要把 `Builds/WebGL` 移进 `Assets`。
- WebGL 的 `Gzip + DecompressionFallback=true` 让普通静态服务器也能加载；若改用 Brotli 或关闭回退，必须配置服务器正确的 `Content-Encoding` / `application/wasm` 响应头。
- 修改源码、场景、Prefab、模板或字体后，都必须重新点击 Build WebGL，再刷新浏览器验证。
- 如果 Console 出现 Chrome 的 `WebGL: INVALID_ENUM: getInternalformatParameter` 或初始 `AudioContext was not allowed to start`（用户点击前），这是 Unity WebGL/浏览器自动播放限制产生的非致命告警；页面加载、字体、点击和玩法不受影响。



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
- WebGL 静态包：`Builds/WebGL` 构建报告为 `Succeeded`、约 7.1 MB；页面经本地 HTTP 服务器加载，字体/金币/HUD 正常，资源请求均为 200/304 且无未捕获脚本错误。
- WebGL 操作回归（自动化浏览器）：失败 Pointer Lock 后正确回退到“点击画面继续”；用模拟成功回调进入游戏后，左键选中（HUD 显示坐标 (0,0,1)、未占用）、右键建造（180→120）、Alt 后点击 HUD 拆除（120→150）、打开菜单、点击 × 关闭、重置回 180 并回到“点击开始游戏”，以及 W 键移动均正常。
- WebGL 限制：本次自动化 Chrome 页面禁用/不承认 Pointer Lock 的真实用户手势，因此真实浏览器点击后的“锁定成功”需要用户用实体鼠标手动确认。模板已监听 pointerlockchange/error 与未处理 Promise，失败会安全显示点击继续而不是卡住。
