# Liquid Glass theme design

The existing ClassIsland Fluent world is binding. This project changes only the background material and its readable foreground pairing. It preserves native settings controls, course layout, notification masks and their motion.

- Material default: transparency 35%, gray 35%; derived alpha .4225 and neutral tone 225.
- Geometry: 20 px uniform corners, 1 px border, 0/4/10/0 black shadow at .16 alpha.
- Light content: primary #14242E, secondary #42535F. Dark content: #F2F5F8, secondary #CFD9E1.
- Highlights: top-left to bottom-right diagonal gradient, restrained 0.55 surface intensity and 0.65 edge intensity.
- Offline tool: operate mode, native system typography, #F6F7F9 work surface, #0668C7 primary actions, one responsive split between a material example and parameter controls. Native-only controls are disabled for incompatible exports.
- Motion: compatible edition delegates to the installed Fluent theme. Native edition preserves the 2.1.2.0 animation and transition nodes byte-for-byte. No decorative continuous animations.

No stock images or generated raster assets are used. Example gradients are a material test background, not exported wallpaper. Backend capability descriptions remain visible alongside the preview.

The plugin extends the host's native Fluent settings UI using native switches, sliders and buttons. It inherits host typography, focus indicators and dark/light theme. It exposes only effective portable controls, disables transparency in solid mode, and displays save/error status. The standalone 580×780 window keeps the preview above a separate scrolling parameter area. Four common controls expose transparency, background blur, refraction and radius; appearance details, optics/performance and help are collapsed by default. Its topmost checkbox defaults on, autosaves, and retains its preference through presets and material reset. An explicit Done action closes the window. Dynamic resources update only materials; changing parameters never rebuilds notification templates.

Windows optical direction: calm clear center and rounded convex edges, no continuous wobble. The clear preset uses transparency 68%, gray 22%, radius 20 DIP, highlight .6, edge .55, border .75 DIP and shadow .13. A Snell-shaped n=1.5 edge profile defaults to a 10 DIP band, adjustable from 2–24 DIP; maximum displacement defaults to 5 DIP, blur to 2 DIP, weak dispersion to .12 and saturation to 1.12. This is an optical approximation; Apple visual fidelity has not been validated. ClassIsland motion remains delegated to Fluent. Optical backend is opt-in. Version 1.3 requests background-window images without changing capture policy; unsupported or slow responses retain static glass, so dynamic refraction is not guaranteed for every background. Windows/Sunlogin visibility remains unverified. The native preview uses the same pixel renderer on a synthetic test scene and is explicitly not a Windows screenshot.
