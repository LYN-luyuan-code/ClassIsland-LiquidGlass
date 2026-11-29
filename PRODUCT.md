# Liquid Glass for ClassIsland
<!-- impeccable:product-schema 1 -->

## Platform
Native desktop, Avalonia. Windows is the deployment target for the new optical effects; macOS is the development/UI test machine.

## Purpose and confirmed constraints
Create a ClassIsland 2.x theme with the existing Fluent animations and tunable glass appearance. The user authorized autonomous implementation and local ClassIsland debugging. The installed app is 2.1.0.1 on macOS.

## Implementation
The settings plugin controls the portable edition: it includes the installed application's Fluent style by its absolute avares URI, then changes material resources. The optional offline Windows native edition targets ClassIsland 2.1.2.0 and its bundled CompositionMaterial.Avalonia backend; the plugin does not control that edition. No animation timing changes are permitted.

Version 1.3 keeps the opt-in Windows 10 build 19041+ optical renderer (rounded SDF/Snell lens offsets, blur, weak spectral offsets and background-only highlights), and replaces 1.2's desktop capture/exclusion backend with background-window image requests. It never calls SetWindowDisplayAffinity or changes host capture policy. The first visible intersecting window below ClassIsland must fully contain the requested region and be neither transparent nor owned by this process. PrintWindow runs synchronously on one bounded worker; unsupported, incomplete, black or slow results fall back to static glass. Desktop, GPU and multi-window backgrounds are not guaranteed dynamic refraction. Upgrading from 1.2 requires fully quitting and restarting ClassIsland to release the old process's exclusion state. SDK remains 2.1.0.1. Windows/Sunlogin runtime remains unverified; Mac/Linux show a synthetic algorithm preview.

## Evidence
User reference: vendor/LIQUID_GLASS-reference.md. Official Fluent source pinned to 2.1.2.0. Desktop background refraction from the document cannot be implemented by portable AXAML alone. Native material library also documents simulated edges rather than displacement.

## Configuration
The Liquid Glass settings plugin registers a ClassIsland settings page and a standalone adjustment window. The preview remains fixed above independently scrolling settings. Four common sliders expose transparency, background blur, refraction and radius; appearance details, optics/performance and help are collapsed by default. The standalone window defaults to topmost, with an autosaved preference preserved by presets and material reset. Controls update live resources without reloading Fluent templates. Changes save automatically 350ms after the last adjustment and survive restarts. The theme enable switch restores the prior ordered theme list when disabled, with Fluent as the fallback when no prior list was recorded. Tested target: ClassIsland 2.1.0.1 on macOS.

The original offline editor remains an optional ZIP/JSON export tool. The plugin is the recommended local adjustment workflow. The host settings window's accessibility tree has a pre-existing FluentAvalonia null-reference bug; the plugin's standalone window provides an independently tested alternative.

Optical controls: maximum edge displacement, lens edge width, background blur, dispersion, saturation, refresh cap, pointer light. Apple clear preset is an approximation. No Windows runtime, driver, mixed-DPI or pixel-perfect Apple acceptance has been established on the Mac development machine.
