# GrassSystem

**简体中文** | [English](README.en.md)

适用于 **Unity 2022.3（Built-in 内置渲染管线）** 与 **PCVR VRChat 世界** 的程序化刷草与交互插件。

| 写实与手绘预设 | 更多预设与地貌 |
| --- | --- |
| ![预设展示 A](docs/images/showcase-a.png) | ![预设展示 B](docs/images/showcase-b.png) |

| 近景细节 | 正逆光抗闪烁对比（左关 / 右开） |
| --- | --- |
| ![近景细节](docs/images/showcase-closeup.png) | ![抗闪烁对比](docs/images/anti-shimmer.png) |

## 环境要求

- **Unity**：`2022.3`（Built-in 内置管线，Windows / D3D11）。
- **VRChat Worlds SDK**：可选（自动检测 `VRC_SDK_VRCSDK3` 与 UdonSharp，普通 Unity 内置管线工程也可直接使用）。
- **不支持**：URP、HDRP、Quest / Android 移动端。

## 安装

- 方式一（推荐）：在 [Releases](https://github.com/chris0214/GrassSystem/releases) 下载 `GrassTool-v1.0-MIT.unitypackage`，直接拖进 Unity 工程导入。
- 方式二：下载本仓库源码，将 `Assets/MeadowGrass/` 复制到工程的 `Assets/` 目录即可。

## 快速使用

1. **打开窗口**：菜单栏点击 `Tools > GrassTool > 打开 GrassTool`。
2. **新建并绑定地面**：点击顶栏 **新建** 创建一份草地数据与材质；将场景中带 `Collider` 的地面（如 `Terrain`）拖入 **生长地面**，或在 Hierarchy 中选中地面后点 **拾取**。
3. **刷草或铺草**：
   - **绘制**页：选 `种植 / 擦除 / 高度`，点 **开始绘制**，在 Scene 视图按左键涂抹（`Shift` 临时擦除、`Alt` 旋转视角）。默认开启轻量预刷，画完范围后点 **生成草地**。
   - **散布**页：框选矩形范围、设置密度/坡度/海拔/图层或遮罩，点 **执行散布生成**。
4. **调整外观与融地**：
   - 切到 **外观** 页，可先在 12 套预设中选一套接近的基调，再按需展开「色彩与地表融色」「草叶与花冠形态」「光照、云影与抗闪烁」微调。
   - 需要消除草根与地形贴图的接缝时，在「地表融色」处点击 **烘焙地形融合色图**。
5. **风场、VRChat 踩草与保存**：
   - 切到 **环境** 页调整全局风向风力；需要局部风场可点 **+ 在视图落点添加阵风区域**（场景中可放任意个 `MeadowGustZone`，运行时自动启用玩家附近最近 8 个）。
   - 需要玩家走过压草与镜中优化时，点击 **创建运行控制器** 挂载 `MeadowEnvironmentController`（VRChat 中自动追踪本地玩家与附近最多 15 名远端玩家）。
   - 编辑完成后，点底栏 **保存** 同时保存草地资源与当前场景。

## 面板功能速览

- **绘制**：画笔种植/擦除/高度调整、轻量预刷草稿、补密已有草地。
- **散布**：按区域、坡度、海拔、Terrain 图层与灰度遮罩批量生成。
- **外观**：12 套预设（写实 PBR / 手绘 NPR / 特色地貌）、地表融色烘焙、叶片造型与花冠、飘动云影、中远景抗闪烁、远景补色与镜中隐藏几何草。
- **环境**：全局风场、随机阵风、场景 `MeadowGustZone` 列表、角色拨草与运行控制器。
- **设置**：性能/均衡/高质量档位、区块 LOD、简化阴影代理、距离淡出与三角形统计。

## 协议与素材声明

- 代码、Shader 与编辑器工具基于 [MIT License](LICENSE) 开源。
- 内置植物实拍贴图（`Botanical Crowns.png`、`Reed Blade CC0.png`）源自 **CC0 1.0 Public Domain** 素材，来源与改动说明见 [THIRD_PARTY_NOTICES.md](Assets/MeadowGrass/THIRD_PARTY_NOTICES.md)。
