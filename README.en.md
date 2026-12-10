# GrassSystem

[简体中文](README.md) | **English**

Procedural grass painting, shading, and player-bending toolkit for **Unity 2022.3 (Built-in Render Pipeline)** and **PCVR VRChat Worlds**.

| Realistic & Stylized Presets | More Presets & Landforms |
| --- | --- |
| ![Presets A](docs/images/showcase-a.png) | ![Presets B](docs/images/showcase-b.png) |

| Close-Up Detail | Backlit Anti-Shimmer (Left: Off / Right: On) |
| --- | --- |
| ![Close-Up](docs/images/showcase-closeup.png) | ![Anti-Shimmer](docs/images/anti-shimmer.png) |

## Requirements

- **Unity**: `2022.3` (Built-in Render Pipeline, Windows / D3D11).
- **VRChat Worlds SDK**: Optional (`VRC_SDK_VRCSDK3` + UdonSharp are detected automatically; works in standard Unity BIRP projects without the SDK).
- **Not supported**: URP, HDRP, Quest / Android standalone.

## Installation

- **Option 1 (Recommended)**: Download `GrassTool-v1.0-MIT.unitypackage` from [Releases](https://github.com/chris0214/GrassSystem/releases) and import it into Unity.
- **Option 2**: Copy `Assets/MeadowGrass/` from this repository into your Unity project's `Assets/` folder.

## Quick Start

1. **Open the tool**: Go to `Tools > GrassTool > 打开 GrassTool`.
2. **Create & bind ground**: Click **新建** (New) in the top bar to create a grass dataset and material, then assign your `Terrain` or ground `Collider` to **生长地面** (or select it in the Hierarchy and click **拾取**).
3. **Paint or scatter**:
   - **绘制 (Paint)**: Choose `种植 / 擦除 / 高度`, click **开始绘制**, and paint in the Scene view (`LMB` paint, `Shift` erase, `Alt` orbit). With lightweight draft mode enabled, click **生成草地** when done.
   - **散布 (Scatter)**: Set region bounds, density, slope/elevation/layer/mask filters, and click **执行散布生成**.
4. **Look & terrain blending**:
   - In **外观 (Look)**, pick one of the 12 presets as a starting point, then expand color, blade/crown, lighting/cloud-shadow, or distant-cover sections as needed.
   - Click **烘焙地形融合色图** to sample your terrain surface colors into the grass roots.
5. **Wind, VRChat interaction & saving**:
   - In **环境 (Environment)**, adjust global wind, add scene `MeadowGustZone` objects (unlimited in scene; nearest 8 stream automatically at runtime), and click **创建运行控制器** to add `MeadowEnvironmentController` for player bending (up to 16 actors in VRChat) and mirror culling.
   - Click **保存** in the bottom bar to save both grass assets and the active `.unity` scene.

## License & Third-Party Assets

- Code, shaders, and editor tools are licensed under the [MIT License](LICENSE).
- Bundled botanical textures (`Botanical Crowns.png`, `Reed Blade CC0.png`) are derived from **CC0 1.0 Public Domain** sources — see [THIRD_PARTY_NOTICES.md](Assets/MeadowGrass/THIRD_PARTY_NOTICES.md).
