# Changelog

All notable changes to **HogWatch** will be documented in this file.

## [1.1.2] - Unreleased

- Host the RAM indicator in a HogWatch child window on the Windows taskbar so Quick Settings does not cover it.
- Recreate the control when Explorer restarts and fall back to an independent overlay if the shell cannot host it.

## [1.1.0] - Unreleased

- Restore the taskbar widget after foreground and stacking changes. Use the visible client area for fullscreen detection.
- Show all readable process groups in a taller, keyboard-scrollable flyout. Sample in the background and fetch titles only for the expanded group.
- Filter working sets by recent CPU use and size. Gentle Clean handles up to eight processes. Both modes recheck process identity before trimming.
- Keep the detail panel reusable after Alt+F4 and guard against stale row clicks during scrolling or refresh.

## [1.0.0]

### Added
- Native zero-dependency Windows 11 taskbar RAM & Commit (OOM) monitor (`HogWatch.exe`, x64).
- True per-pixel transparent taskbar widget (`UpdateLayeredWindow`) with independent topmost positioning, Explorer restart recovery, and fullscreen auto-hide.
- 3 hot-switchable skins: **Fluent 2**, **Bento**, and **Swiss** (synchronized across taskbar widget, tray icon, and detail flyout).
- Live bilingual UI switcher (**简体中文** / **English**) without restart.
- Detail flyout with dual Physical RAM & Commit gauges, 60-second dual-line telemetry trend chart, grouped Top Memory Hogs list with scrolling PID detail and confirmed process termination, plus **Gentle Clean** and **Deep Clean** (on-demand UAC for the system file cache and standby list) across all 3 skins.
- In-flyout **Move Icon** position mode (unlocks direct left-drag on the taskbar widget plus inline `←` / `→` nudging and reset).
- Desktop memory alerts in every display mode, with cooling-off periods and an optional top-three process summary.
- Embedded multi-resolution `HogWatch.ico` icon, `AssemblyInfo.cs` metadata, and GitHub Actions CI/Release workflows.
