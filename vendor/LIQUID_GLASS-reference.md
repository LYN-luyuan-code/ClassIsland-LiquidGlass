**Liquid Glass 制作与移植说明**

依据 LYN PDF编辑器 v1.0.15 的实际代码整理。实现方式为 HTML/CSS + SVG 滤镜 + Canvas 生成位移贴图，在项目的 Electron/Chromium 环境中验证。它是玻璃外观与局部光学行为的近似实现，不是 Apple 原生材质，也不是完整的三维光线追踪。

**1. 整体分成五层**

| 层 | 实现 | 作用 |
|---|---|---|
| 中性灰底 | 半透明渐变背景 | 降低后方文字与图形的干扰 |
| 背景透射 | backdrop-filter 的可调 blur | 产生玻璃内部的柔化感 |
| 边缘折射 | 圆角距离场 → 法线贴图 → SVG 位移 | 中间基本不变，仅边缘轻微弯曲 |
| 表面与边缘反光 | 两个伪元素、径向渐变、圆锥渐变、环形遮罩 | 产生宽高光、弱二次反射和细亮边 |
| 内容 | 正常 DOM/SVG 图标，可选独立底托 | 保持文字、按钮清晰和可点击 |

模糊、灰度、透明度、高光强度不是同一个参数。分别控制它们，避免为了得到“玻璃感”而把整个控件变白、变糊或严重扭曲。

**2. 先实现灰底与可调模糊**

当前参数与映射：

| 参数 | 范围 | 默认 | 映射 |
|---|---|---|---|
| Liquid 透明度 T | 0–90% | 35% | alpha = (1 - T / 100)² |
| 底色灰度 G | 0–100% | 35% | tone = round(255 - G × 0.85) |
| 玻璃模糊 b | 0–12 px，步长 0.5 | 3 px | CSS blur(b) |
| 按钮底托 | 开/关 | 开 | 不改变玻璃本体 |

底色 RGB 三通道都取 tone；渐变亮端取 min(255, tone + 14)。亮端 alpha 比主体高 0.08，最大为 1。透明度采用平方映射，滑块数值不等于直接写入 CSS 的 alpha。

核心背景处理顺序：

```css
.glass-surface {
  position: relative;
  border-radius: 15px;
  background: var(--glass-bg);
  backdrop-filter:
    blur(var(--liquid-blur, 3px))
    var(--liquid-filter, blur(0px))
    saturate(1.12)
    brightness(1.01);
}
```

这段是移植示意，真实选择器还需受外观类型和渲染模式约束。不要对整个元素使用 filter: blur，否则图标和文字也会模糊。

**3. 生成圆角镜片折射贴图**

在 Canvas 中逐像素生成位移场；Canvas 仅用于生成贴图，不截取 PDF 或屏幕。

设玻璃 CSS 尺寸为 W、H，圆角半径为 r。用圆角矩形有符号距离场描述形状：

```text
q = abs(p - (W/2, H/2)) - ((W/2, H/2) - r)
d = min(max(q.x, q.y), 0) + length(max(q, 0)) - r
```

d 在玻璃内部为负。用对称差分估计二维法线：

```text
gx = distance(x + 0.5, y) - distance(x - 0.5, y)
gy = distance(x, y + 0.5) - distance(x, y - 0.5)
n  = normalize(gx, gy)

t = max(0, 1 - max(0, -d) / 7)
a = t² × (3 - 2t)

R = 128 - nx × 64 × a
G = 128 - ny × 64 × a
B = 128
A = 255
```

效果：距边缘约 7 CSS px 内才有位移，越靠内部越接近中性值。负法线方向模拟轻微凸透镜感，平滑权重避免折射突然截止。

位移图分辨率必须与 CSS 尺寸区分：

```text
density = clamp(devicePixelRatio, 2, 3)
canvasWidth  = ceil(W × density)
canvasHeight = ceil(H × density)
CSS 坐标 p = (物理像素索引 + 0.5) / density
```

SVG 的 feImage 宽高仍为 W、H，并设置 preserveAspectRatio="none"。不要把高分辨率图片的物理宽高直接当成 SVG 的 CSS 宽高。

**4. 用 SVG 滤镜施加轻微折射**

每个玻璃表面使用唯一的 filter ID，并将 URL 写入该元素的 --liquid-filter：

```text
SourceGraphic
  → feGaussianBlur(stdDeviation=0.35, edgeMode=duplicate)
  → feDisplacementMap(in2=curvedLens, scale=6, R控制X, G控制Y)

高分辨率位移图
  → feImage
  → feGaussianBlur(stdDeviation=1.6, edgeMode=duplicate)
  → curvedLens
```

两个 Gaussian blur 的用途不同：0.35 是极轻的背景预处理，1.6 用于平滑位移场，用户滑块控制的主体模糊则在 CSS 层。

filter 使用 primitiveUnits="userSpaceOnUse" 和 color-interpolation-filters="sRGB"；当前滤镜范围比表面向外扩展约 3 CSS px，以减少边缘采样裁切。

scale=6 不代表背景偏移 6 px。位移还乘以归一化通道与 0.5 的差值，本配置最大单轴位移约 1.5 px。过大的 scale 会出现放大镜、拉扯或锯齿感。

**5. 用独立反射层做玻璃质感**

- ::before：宽而柔和的主高光，位置跟随虚拟光源；反方向再加较弱的二次反射。
- ::after：用 conic-gradient 表现方向性亮边。通过两层 mask 加 mask-composite: exclude，只留下约 1 px 的圆角环。
- 高光层必须 pointer-events: none。不要把内容一起放进折射滤镜，也不要让高光遮挡交互。
- 边框保持细，阴影保持轻，避免整圈粗白描边或强烈彩虹边。

反射强度使用空气/玻璃折射率 1.5 的 Schlick 近似：

```text
F0 = ((1 - 1.5) / (1 + 1.5))² = 0.04
F  = F0 + (1 - F0) × (1 - cosθ)⁵
```

它提供“掠射角更亮”的依据。当前代码再对强度做艺术化限制，而非逐像素计算真实三维入射与出射光。

指针坐标归一化为 x、y ∈ [0,1]，再映射为主高光位置、边缘渐变角度和亮度。光源运动使用指数趋近：

```text
weight = 1 - exp(-clamp(dt, 0, 50) / 65)
current += (target - current) × weight
```

dt 单位为毫秒；这种平滑方式不会过冲，在常见帧率下具有相近的响应时间。接近目标后停止 requestAnimationFrame；指针离开时平滑回到默认光源位置。背景折射由镜片几何决定，不随光源移动反复重建。

**6. 可读性和菜单要独立处理**

按钮底托开关控制普通按钮的浅色底块，选中状态仍保留蓝色提示。图标使用清晰的深色描边和轻微白色边线，避免发虚的强光晕。

画笔、橡皮和页码菜单维持约 96–97% 不透明的浅色背景，配 6 px 的轻微模糊和细玻璃边框。菜单不要继承工具栏的高透明度；打开底托也不应改变整块玻璃的透明度。

**7. 性能与渲染模式**

- 位移图按“宽 × 高 × density”缓存，仅尺寸或像素密度变化时重建。
- ResizeObserver 和窗口 resize 触发合并构建；requestIdleCallback 延迟执行，timeout 为 400 ms，无该 API 时回退到短定时器。
- 指针移动仅更新高光相关 CSS 变量，不重新生成 Canvas，不重画 PDF。
- 页面隐藏、切换外观或渲染模式时取消动画；系统开启 prefers-reduced-motion 时保留静态光效。
- 实时模式启用模糊与折射；低功耗模式使用透明叠色并停用实时模糊、动态跟随；纯色模式停用透明和滤镜。
- 控件保持小面积，避免把同样的多层滤镜直接铺满整个文档区域。

**8. 当前项目的代码入口**

| 文件 | 职责 |
|---|---|
| dist/liquid-glass.js | 镜片贴图、SVG 滤镜、观察器、事件驱动高光 |
| dist/glass-optics.js | 反射率、光源映射、平滑插值和密度函数 |
| dist/floating-toolbar.css | 玻璃各层、边缘、图标底托和降级模式 |
| dist/appearance.js | 参数校验、CSS 变量、localStorage 持久化 |
| dist/index.html | 外观设置控件和玻璃表面的 DOM |
| dist/app.js | 先 mountAppearance()，后 mountLiquidGlass() |
| tests/glass-optics.test.mjs | 光学近似、插值稳定性及密度规则测试 |

只移植玻璃时，复制前四个文件的相关逻辑，并改写设置绑定。mountAppearance() 直接依赖项目内的控件 ID，不能原样放进没有这些 DOM 的页面。CSS 中也有 .bottom-bar、.glass-preview-surface 等项目选择器，需抽取为目标组件的作用域。

mountLiquidGlass() 在初始化时收集 .glass-surface。动态添加组件的项目需扩展注册机制，并实现卸载清理：断开 Observer、移除事件、取消 RAF、删除对应 SVG filter。不要在同一个组件上重复初始化。

当前距离场按统一圆角的矩形计算；若目标组件使用不同角半径或非矩形形状，需同步改写距离场。DPR 已参与缓存键，但仍需要事件触发构建；当前实现通过窗口 resize 调度，移植后应实测跨屏行为，必要时补充 resolution 媒体查询监听。

**9. 验证清单与常见问题**

- 在深色、浅色、密集文字和图像背景上检查玻璃与图标。
- 测试 100%、150%、200% 缩放及跨屏变化，观察边缘有无颗粒或锯齿。
- 验证透明度、灰度、模糊独立生效，底托可开关，刷新后设置保留。
- 验证低功耗、纯色、减少动态效果和页面隐藏时停止动态跟随。
- 检查按钮点击、菜单弹出和工具栏拖动不会被伪元素拦截。
- 控制台无 CSP 错误；项目的 CSP 允许 data: 图片，以供 feImage 使用生成的 PNG。
- 已在本项目 Electron/Chromium 中验证。其他浏览器需要实测 SVG URL backdrop-filter 和 mask 的组合，失败时降级为普通 backdrop blur + 半透明底色。

颗粒化先查贴图分辨率、CSS/物理像素换算、位移场平滑和 scale；玻璃过糊先查 CSS blur；读不清图标先调灰底、透明度与底托；像塑料先减弱粗白边和过强阴影。不要用持续变形或大幅扭曲代替玻璃质感。

项目内完整测试：runtime/node.exe --test tests/*.mjs tests/*.cjs。
本机界面验证脚本位于 .build-tools/glass-qa.cjs（构建工具目录未纳入版本控制）。高 DPI 测试使用 CDP Emulation.setDeviceMetricsOverride 并断言 devicePixelRatio；不要只传缩放启动参数就假定已进入高 DPI。
