# Validation

## Windows optical backend and settings 1.3 — current

- Target: Windows 10 build 19041+, ClassIsland 2.1.0.1. No Windows/Sunlogin runtime was available; actual remote visibility, PrintWindow output, driver compatibility and final optical appearance remain unverified.
- Source removes 1.2's CaptureExclusion path, all SetWindowDisplayAffinity calls and desktop BitBlt capture. Version 1.3 does not modify host capture policy. Upgrading from 1.2 requires fully quitting and restarting the old process to release its exclusion state.
- Background selection accepts only the first visible intersecting window below the main window when it fully covers the requested region and is neither transparent nor owned by this process. Partial/transparent/own-process foreground candidates cause fallback rather than drawing a deeper window through them.
- Synchronous PrintWindow runs on one bounded background worker. Incomplete/sentinel, black, unsupported and slow responses clear the dynamic image and use static glass. A slow native call may continue until it returns; no additional work is queued. Desktop/GPU/multi-window backgrounds may remain static.
- All 32 managed checks pass on macOS, covering material/persistence, optical renderer, platform guard, backdrop selection/output validation and topmost preference persistence. Preset/reset preservation is confirmed by controller source review.
- Real macOS standalone-window interaction confirmed four common sliders (transparency, blur, refraction, radius), collapsed advanced sections, and a fixed preview while scrolling advanced settings down two pages. Topmost was toggled off/on and saved. Material appearance values were preserved.
- Synthetic preview/UI checks do not establish Windows capture, remote visibility or Apple visual fidelity. Follow WINDOWS-验证.md on target hardware.

## Historical Windows optical backend 1.2 — superseded

The following records 1.2 behavior and its original checks. Its desktop capture/exclusion backend has been removed in 1.3; it is not a description of the current package.

- New deployment target: Windows 10 build 19041+, ClassIsland 2.1.0.1. No Windows machine was available for native capture or final appearance verification.
- 23 managed checks pass on Mac: old material/persistence checks plus lens center neutrality, edge sign and symmetry, rounded coverage, DIP/DPI scaling, real edge pixel displacement, unchanged center, premultiplied output, optical input validation and non-Windows platform guard.
- Release CPU benchmark was approximately 10ms for a 1000×80 strip on the development Mac, excluding capture, upload and layout. This is not a Windows performance guarantee.
- Native Mac setting window showed the new optical controls, correctly disabled Windows capture switch, Apple preset and synthetic same-renderer preview. Preset changed the expected parameters; optical slider changed its value and preview. Existing user material values were restored after testing.
- Lifecycle source review identified ordinary host theme switches as a missing stop path; the controller now observes ordered EnabledThemes changes, stops promptly and reapplies only own resources after reload. Service checks active theme before acquisition, each tick and frame submission. Stale errors and queued post-shutdown refreshes are guarded.
- One worker, bounded area, frame generation checks, GDI cleanup and best-effort prior capture-affinity restoration are implemented. Restoration does not overwrite a capture policy changed by another component, and its Windows API result has not been verified. An already executing native capture may finish while stopping; its frame is discarded and no further regions are captured.
- Windows native GDI/WDA behavior, actual exclusion restoration, mixed-DPI alignment, multi-display capture, timing during Fluent transitions and driver compatibility remain pending. The synthetic preview is not evidence those passed.

## Settings plugin 1.1.0

- Built against ClassIsland.PluginSdk 2.1.0.1 / .NET 8 with zero compiler warnings or errors. Installed `luyuan.liquidglass.settings` into the real local app and confirmed it in the app's loaded-plugin log.
- 11 managed checks pass: invalid input handling, reference optical mapping, opaque solid mode, dark/light text, JSON persistence, all dynamic resource values at parameter boundaries. Original eight Node tests remain available for the offline generator.
- Native standalone window displayed all seven sliders and both appearance switches; transparency changed to 65%, dark state changed, and both survived app restart. Pure mode disabled the transparency slider. Radius changed to 8px.
- Theme off restored `classisland.fluent`; on restored the glass theme. The app log showed only its initial theme load during subsequent slider changes, supporting in-place resource updates rather than template reloads.
- Main-window screenshot confirmed dark solid material and 8px corners, with course text and progress intact. First-run welcome and Done button were exercised.
- The host's standard settings window crashed while CUA read its accessibility tree, with the pre-existing `FluentAvalonia.UI.Controls.ItemsRepeaterAutomationPeer.GetChildrenCore` null-reference trace (also documented by another local plugin). The plugin therefore provides a separate native adjustment window. The official settings-page registration is compiled and navigation is registered, but standard host-page interaction is not counted as verified.
- Windows and newer ClassIsland versions are not runtime tested for this plugin. It controls the 2.1.0.1 portable material only, not the optional newer Windows-native theme.

Environment: macOS, installed ClassIsland 2.1.0.1, 2026-11-14 (Asia/Shanghai).

## Offline themes 1.0 — confirmed

- Generated both packages with no external build dependencies.
- All eight Node test cases passed: invalid inputs, optical independence, installed Fluent delegation, full native animation/transition/name preservation, degradation, material attributes, all slider extremes, ZIP headers.
- Python parsed both AXAML files and verified both ZIP entry CRCs.
- Installed the portable theme in the local app's Config/Themes directory, backed up EnabledThemes.json, enabled only the portable theme and restarted ClassIsland.
- ClassIsland log reports the new Styles.axaml file loading. Main course strip, date, selected lesson and progress bar appear in the native accessibility tree and screenshot.
- Corrected light-glass primary text after checking a screenshot. Secondary text has a dedicated `.l-secondary` override, confirmed in the final app screenshot (course time now dark and readable).
- Browser parameter controls initialize; switching to native enables native-only inputs. Changing transparency updates its displayed value. Reload retained the changed value; pure mode disabled native-only sliders. Reset restored defaults. A ZIP downloaded from the real browser was parsed and all CRCs passed. The installation dialog opened and closed successfully.

## Offline themes 1.0 — limits

- No Windows native backend is available on this machine. Native package is source/structure checked, not a Windows runtime acceptance result.
- These offline themes do not displace desktop pixels. Portable appearance is layered transparent glass styling; the optional native theme uses the material library's approximation. The separate 1.3 plugin implements optical displacement using background-window images, with Windows runtime verification still pending as described above.
- Notification timing is preserved structurally. No classroom reminder was triggered against the user's live schedule for a visual timing measurement.
- Original app logs already contained null notification-content and settings binding warnings. Loading without XAML errors does not establish the app has no unrelated warnings.
- Backgrounds with real presentation text, multiple displays and 150%/200% display scaling still require target classroom hardware testing.

## Historical finish checks — offline 1.0 and settings plugin 1.1

A fresh source/artifact reviewer found two inaccurate compatibility/foreground claims. Both were corrected and scored resolved; the final disposition was ship within the documented backend and runtime limits. A separate documenter checked the finished source, README, design tokens and validation notes and found no material discrepancies. Neither review establishes Windows native rendering acceptance.

Plugin finish review: a separate reviewer reran all 11 managed checks and verified package/build consistency; disposition ship with no material findings. A separate documentation check confirmed plugin capabilities and clarified autosave timing, ordered restore and portable-only scope.

Historical final 1.2 check: corrected bitmap source-rectangle units after native preview exposed high-DPI cropping; full PixelSize now maps to DIP Bounds. Final native synthetic preview showed lens image and border aligned, with original material parameters restored. A focused independent source pass verified the fix against pinned Avalonia/Skia source. Windows CIPX CRC, manifest version, binary and packaged README match final source/build. This remains source/algorithm/UI acceptance, not Windows desktop-capture acceptance.
