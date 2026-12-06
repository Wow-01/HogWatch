# Changelog

All notable changes to **HogWatch** will be documented in this file.

## [1.0.0] - Unreleased

### Added
- Native zero-dependency Windows 11 taskbar RAM & Commit (OOM) monitor (`HogWatch.exe`, x64).
- True per-pixel transparent taskbar widget (`UpdateLayeredWindow`) with independent topmost positioning, Explorer restart recovery, and fullscreen auto-hide.
- 3 hot-switchable skins: **Fluent 2**, **Bento**, and **Swiss** (synchronized across taskbar widget, tray icon, and detail flyout).
- Live bilingual UI switcher (**简体中文** / **English**) without restart.
- Detail flyout with dual Physical RAM & Commit gauges, 60-second dual-line telemetry trend chart, grouped Top Memory Hogs list with scrolling PID detail and confirmed process termination, plus **Gentle Clean** and **Deep Clean** (on-demand UAC for the system file cache and standby list) across all 3 skins.
- In-flyout **Move Icon** position mode (unlocks direct left-drag on the taskbar widget plus inline `←` / `→` nudging and reset).
- Desktop memory alerts in every display mode, with cooling-off periods and an optional top-three process summary.
- Embedded multi-resolution `HogWatch.ico` icon, `AssemblyInfo.cs` metadata, and GitHub Actions CI/Release workflows.
