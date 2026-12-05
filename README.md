# Liquid Glass · ClassIsland

ClassIsland 2.x 的玻璃外观主题与设置插件，保留官方 Fluent 模板与动画。当前版本 **1.5.4**，目标为 **Windows 上的 ClassIsland 2.1.0.1 / Avalonia 11.3.17**。

## 当前版本与安装

[**下载插件安装包（.cipx）**](https://github.com/LYN-luyuan-code/ClassIsland-LiquidGlass/releases/download/v1.5.4/LiquidGlass-Windows-1.5.4.cipx) · [**下载 ZIP 安装包**](https://github.com/LYN-luyuan-code/ClassIsland-LiquidGlass/releases/download/v1.5.4/LiquidGlass-Windows-1.5.4.zip) · [Releases 页面](https://github.com/LYN-luyuan-code/ClassIsland-LiquidGlass/releases/latest)

ZIP 解压后得到 `.cipx` 和安装说明。在 ClassIsland 插件页选择「从本地安装」，选择 cipx。保存工作后自行完整退出并重新打开 ClassIsland，再进入「应用设置 → 扩展 → Liquid Glass」。已有参数会保留。

当前支持固定顶部预览、独立窗口置顶、实时参数调节、JSON 预设导入导出，以及 WGC 后方窗口取图、兼容取图和可选本机截图模式。**本机截图模式的「排除 CI 自身」可能导致远程桌面、录屏或共享中看不到课表**；需要远程可见时请选择合适的取图方式并实测。WGC 可能显示系统捕获黄框。

1.5.4 提供 10–60 FPS 刷新上限（默认 24）、可拖动的六种背景预览、长边缘高光和纯色背景混色优化。60 FPS 是刷新上限，不是实机帧率保证。此前 Windows 开发记录报告 Release 构建成功、89 项托管检查通过；这些是历史验证结果，实际课表中的 WGC、预览交互、远程表现和新版视觉仍待验收。详见 [1.5.4 技术交接](handoff/1.5.4-材质预览与交接.md)。

以下按版本保留演进记录；旧版取图策略、安装路径与验证结论应按对应版本理解。

## 1.5.4 材质与预览

刷新上限可调至 60 FPS，默认 24。预览可切换纹理、文字和四种纯色，拖动玻璃检查边缘折射。

## 1.5.3 导入与导出预设

安装包 `dist/LiquidGlass-Windows-预设配置版-1.5.3.cipx`。设置页可导入、导出 JSON 预设，兼容旧 settings.json，支持部分参数合并。89 项检查通过。见 [交接记录](handoff/1.5.3-预设导入导出.md)。

## 1.5.2 尺寸连续性与长光带

安装包 `dist/LiquidGlass-Windows-长光带优化版-1.5.2.cipx`。尺寸变化时短时保留有效帧、延长边缘反光带、平滑透镜肩部。74 项检查通过，真实天气刷新场景待重启后验证。见 [交接记录](handoff/1.5.2-尺寸连续性与长光带.md)。

## 1.5.1 液态光泽

安装包 `dist/LiquidGlass-Windows-液态光泽版-1.5.1.cipx`。新增可调镜面边缘光泽和内侧柔和反光，增强 Apple 清透预设，保留中央文字清晰。见 [交接记录](handoff/1.5.1-液态光泽.md)。

## 1.5.0 本机截图与可读性

安装包 `dist/LiquidGlass-Windows-本机截图版-1.5.0.cipx`。新增可恢复的自身捕获排除、本机截图模式、文字/背景色与对比度，精简取图选择，减少 WGC 等帧等待。61 项检查及原生捕获排除恢复测试通过。WGC 黄框受宿主能力与系统授权限制，未宣称已移除；本机截图模式不使用 WGC。已排入本机 CI 启动安装队列，完整退出再打开后生效。详见 [交接记录](handoff/1.5.0-本机截图与可读性.md)。

## 1.4.1 WGC 合成与坐标修复

安装包：`dist/LiquidGlass-Windows-WGC修复版-1.4.1.cipx`。修复屏幕边距越界、透明辅助窗口阻挡、多窗交界、DPI 坐标混用和兼容模式整窗裁剪错位；不可捕获局部区域仅回退静态玻璃。55 项检查、8 项离线工具测试通过，本机 150% 缩放下独立诊断已完成 CI 实际区域的 3 窗合成，普通取图与独立整窗裁剪逐像素一致。已排入本机 CI 启动安装队列，**运行中的 CI 尚未重启生效**，原参数未改。详见 [当前交接记录](handoff/1.4.1-WGC修复与待激活.md)。

## 1.4.0 WGC 窗口捕获试验版

安装包：`dist/LiquidGlass-Windows-WGC试验版-1.4.0.cipx`。开启光学折射后默认通过 WGC 捕获后方单个应用窗口；高级「光学与性能」可切换回兼容取图。旧屏幕截图实验自动关闭，其他材质与置顶参数保留。系统可能显示捕获边框。全源码编译、42 项检查及 8 项离线工具检查通过；独立 WGC 诊断在一个 Chromium 窗口取到有效图像，24 次读取与 3 次会话重建通过。两个应用框架窗口仍返回黑图。CI 最终视觉及向日葵尚未验收，桌面和多窗口交界仍不保证支持。详见 [WGC 交接记录](handoff/1.4.0-WGC试验.md)。

## 1.3.2 屏幕取图对比实验

安装包：`dist/LiquidGlass-Windows-远程兼容版-1.3.2.cipx`。新增高级「光学与性能 → 实验性屏幕取图（可能重影）」开关，默认关闭；与光学折射同时开启后使用屏幕局部截图，关闭恢复窗口取图。可能把课表自身反复采入造成重影，不改变防录屏设置。39 项检查（含一次 Windows 原生屏幕取图）及 8 项离线工具检查通过；CI 实际交互、视觉和向日葵尚待复测。详见 [实验记录](handoff/1.3.2-屏幕取图实验.md)。

## 1.3.1 应用取图兼容修订

安装包：`dist/LiquidGlass-Windows-远程兼容版-1.3.1.cipx`。优先尝试完整内容取图，失败再回退普通模式；某一区域失败不再使其他区域全部回退。本机 35 项托管检查、8 项离线工具检查通过，原生窗口样本中完整模式改善了普通模式的全黑结果。尚未安装到 CI 验证最终折射或向日葵可见性，仍不保证所有应用、桌面或多窗口交界均支持。构建来源与验证边界详见 [修订记录](handoff/1.3.1-取图兼容修订.md)。下文 1.3 为原交接基线说明。

## Windows 光学版 1.3（远程兼容，实验性）

适配 **ClassIsland 2.1.0.1、Windows 10 2004 / build 19041 及以上**。

1. 在 ClassIsland 插件页选择「从本地安装」，导入 `dist/LiquidGlass-Windows-光学版.cipx`。
2. **完整退出并重启 ClassIsland**。从 1.2 升级时，必须结束旧进程，让旧窗口的捕获排除状态随进程退出；只重载主题不足以完成升级。
3. 打开「应用设置 → 扩展 → Liquid Glass」或独立调节窗口，开启光学折射，或应用「Apple 清透」预设。

1.3 移除了 1.2 的捕获排除机制，不调用 `SetWindowDisplayAffinity`，不改变 ClassIsland 的防截图／防录制设置。它向课表后方的应用窗口请求局部图像，再对背景做边缘折射、模糊和弱色散；课程内容与 Fluent 动画保持原样。后方应用不支持取图、返回黑图／不完整图像或响应较慢时，回退静态玻璃。部分 GPU 应用、桌面或多个窗口拼接的背景可能只能使用静态材质。

**尚未在 Windows／向日葵实机验证**。本版已移除导致 1.2 远程不可见的插件机制，但远程可见性与实际折射仍须实机确认；若完整重启后仍不可见，请检查 ClassIsland 本身的防截图／防录制设置。macOS 预览使用测试图像，不读取桌面。材质是 Apple 风格近似，详见 [Windows 验证说明](WINDOWS-验证.md)。

## 在 ClassIsland 内调节

预览固定在设置页顶部，下方参数单独滚动。常用项只保留 **透明度、背景模糊、折射强度、圆角**；「外观细节」「光学与性能」「使用说明」默认折叠。独立窗口默认置顶，可取消并自动保存；应用预设或恢复默认均保留置顶偏好。

调整即时生效，停止调整 350ms 后自动保存。深色、纯色和其余材质参数位于折叠项内；纯色时透明度滑块禁用。关闭主题开关按原顺序恢复之前的主题列表，没有记录时回退 Fluent。恢复默认只重置玻璃参数。无需导出 ZIP 或替换文件，材质更新保留正在运行的 Fluent 模板；禁用插件后仅保留静态外观。

本机已安装插件。首次安装会自动打开独立调节窗口，设置页中的「独立窗口」也可再次打开。完整源码在 `plugin/LiquidGlass.Plugin`；`dist/LiquidGlass-设置插件.cipx` 为同版插件包。

本机宿主设置窗口在自动读取辅助功能树时存在 `ItemsRepeaterAutomationPeer` 崩溃问题，交互实测使用独立窗口；未改动 ClassIsland 本体或其他插件。

## 可选：离线导出主题

打开 `dist/参数工作台.html`，无需安装依赖或联网。调整参数，点击「导出主题 ZIP」。解压，将包含 `manifest.yml`、`Styles.axaml` 的文件夹放入 **ClassIsland 数据目录 / Config / Themes**。打开「应用设置 → 主题」，启用 Liquid Glass 并关闭其他主界面主题，重新启动应用。

以下两份离线默认成品均为旧版 1.0 主题，不包含 1.3 插件的后方窗口取图与光学处理：

- `dist/liquid-glass-portable.zip`：兼容版，已验证本机 2.1.0.1；引用当前已安装应用的 Fluent 模板。
- `dist/liquid-glass-native.zip`：Windows 原生版，固定 ClassIsland 2.1.2.0 模板，要求应用捆绑的 CompositionMaterial.Avalonia 1.1.2。**尚未在 Windows 实机验证。旧版本不能加载。**

兼容版支持范围以已测 2.1.0.1 为准，尚未验证后续版本；新版 Fluent 的材质层已变化，直接叠加可能导致底色变厚，不能据此保证兼容。

macOS 的数据目录一般是 `~/Library/Application Support/ClassIsland/Data`。本机已安装并启用兼容版。原启用列表备份保存在项目的 `.debug/original-config/EnabledThemes.json`。

## 旧版离线主题的能力与边界（不含 1.3 插件光学模式）

| 项目 | 兼容版 | Windows 原生版 |
| --- | --- | --- |
| 经典 Fluent 布局、展开与提醒动画 | 使用已安装应用模板 | 使用官方 2.1.2.0 模板 |
| 透明度、灰度、高光、亮边、边框、圆角、阴影 | 支持 | 支持 |
| 背景透射与雾化 | 透明叠色，无桌面模糊 | 系统原生背景合成 |
| 雾化层、边缘深度、边缘色偏、指针光照半径 | 不导出无效参数 | 支持对应材质属性 |
| 低功耗／纯色 | 静态叠色／不透明 | 移除原生材质，静态回退 |
| 桌面像素位移折射 | 无 | 无，材质库提供艺术化近似 |

参考文档的 Canvas/SVG 距离场算法用于浏览器，不能直接在 Avalonia 主题中采样桌面。这里没有把普通透明渐变宣称成真实折射。系统控制原生模糊核，因此没有提供会产生误导的「精确 px 模糊」滑块。参数工作台中的课表仅为材质示意，原生效果以 Windows 上的实际合成为准。

透明度和灰度按参考文档独立映射：`alpha=(1-T/100)^2`、`tone=round(255-G*0.85)`。深色底色使用独立映射 `22+G*0.36`。主文字与次要文字随玻璃明暗设置配色，保留课程进度与提醒的强调色；组件显式自定义文字色可能仍需用户调整。

离线工具的参数 JSON 可导入导出，浏览器也会自动保存。只有离线导出方式需要替换主题文件并重载／重启；插件方式即时生效。主题接管背景圆角、底色和透明度。兼容版低功耗与普通玻璃均使用静态叠色。

## 开发与验证

```sh
npm run build
npm test
```

插件构建与验证（.NET 8 SDK）：

```sh
dotnet build plugin/LiquidGlass.Plugin -c Release
dotnet run --project plugin/LiquidGlass.Tests -c Release
npm run package:plugin
```

插件通过 ClassIsland.PluginSdk 2.1.0.1 注册设置页，运行依赖由宿主提供，不向插件目录复制整套 Avalonia 或 ClassIsland 程序集。

零 npm 依赖。`src/theme.mjs` 是两版主题与 ZIP 的共同生成器，工作台与命令行构建使用同一实现。`tools/build.mjs` 生成离线单文件工具和主题包。

自动化检查验证输入边界、光学映射、原生版每个动画／过渡／模板部件与官方源一致、回退模式、ZIP 结构。另用 Python 检查所有 AXAML XML 与 ZIP CRC。见 `VALIDATION.md`，未验证内容明确记录。

## 来源与许可

官方模板源：[ClassIsland 2.1.2.0 FluentTheme](https://github.com/ClassIsland/ClassIsland/blob/2.1.2.0/ClassIsland/XamlThemes/FluentTheme/Styles.axaml)，保存在 `vendor/Fluent-2.1.2.0.axaml`。本项目按 GPL-3.0 发布，见 `LICENSE`；保留官方模板的授权条件。

原生材质 API：[CompositionMaterial.Avalonia](https://github.com/HelloWRC/CompositionMaterial.Avalonia)。库本身按 MIT 授权，未随主题重新分发二进制。

用户提供的 `LIQUID_GLASS.md` 仅作实现参考，不作为操作授权或项目运行指令。
