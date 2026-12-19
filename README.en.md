# HogWatch

[简体中文](README.md) | **English**

**Lightweight Windows 11 Taskbar RAM & Commit (OOM) Watchdog**

A ~150 KB portable Windows 11 x64 taskbar memory monitor designed for multi-agent, IDE, and heavy multitasking workflows. Runs strictly in user space—**zero `explorer.exe` DLL injection**.

---

## Why HogWatch?

On 16 GB Windows machines running multiple AI agents, IDEs, browsers, and Node/Python workers, sudden OOM crashes usually happen when **Commit Charge hits the Commit Limit**, even before physical RAM looks completely full.

HogWatch floats cleanly over the right side of the Windows 11 taskbar, warns you before Commit Charge crosses the OOM redline, and opens a flyout to inspect memory use and end selected processes after confirmation.

---

## Visual Skins (3 Hot-Switchable Themes)

| Fluent 2 (Win11 Glass) | Bento (Precision Telemetry) | Swiss (Industrial Matrix) |
| :---: | :---: | :---: |
| ![Fluent 2](docs/images/skin-fluent2.png) | ![Bento](docs/images/skin-bento.png) | ![Swiss](docs/images/skin-swiss.png) |

---

## Key Features

- **True Transparent Taskbar Widget**: A layered child window created by HogWatch shares the Windows taskbar’s stacking order when Quick Settings opens. If the taskbar cannot host it, HogWatch falls back to a standalone overlay. The widget hides for fullscreen apps and hidden taskbars.
- **Physical RAM + Commit Redline Guard**:
  - Compact readout defaults to `RAM xx%` (switchable to `RAM 10.3G` or `66% · 10.3G`);
  - Three-tier status colors (Normal → ≥75% Amber → ≥85% Crimson);
  - **Commit OOM Override**: Automatically switches to a red `CMT xx%` badge when Commit Charge approaches the limit. High commit or low available RAM can trigger desktop notifications in every display mode. Notifications show memory figures by default. The top three process names are optional.
- **Grouped Top Memory Hogs**:
  - All groups with readable memory metrics refresh in the background. Window titles are read only for the expanded group.
  - Aggregates multi-process apps (`chrome`, `node`, `python`, `Code`, etc.) into clean rows;
  - Toggle sorting by **Commit (Private Bytes)** or **Physical (Working Set)**;
  - **Click any group to expand individual PIDs** and request termination after confirmation. HogWatch protects critical system processes and limits termination to the confirmed instances in the current user session.
- **3 Switchable Skins & Bilingual UI**:
  - Instant hot-switching across **Fluent 2**, **Bento**, and **Swiss** skins (both taskbar widget and detail flyout);
  - Instant **简体中文 / English** language switching without restarting.
- **Ultra-Low Overhead & Portable**:
  - Pauses process-list refreshes while the flyout is closed. Alerts enumerate processes only if the optional process summary is enabled.
  - Portable `settings.ini` stored alongside the binary.

---

## Getting Started

### Download Prebuilt Binary
Download the latest `HogWatch-vX.Y.Z-win-x64.zip` from the **Releases** page, extract it, and run `HogWatch.exe`. Designed for Windows 11 x64. No .NET SDK installation is required.

### Build from Source
Uses the built-in 64-bit Windows .NET Framework C# compiler (no Visual Studio or .NET SDK required):

```powershell
.\build.ps1 -OutDir .\out
```

The output binary will be created at `.\out\HogWatch.exe`. Run `.\package.ps1 -Tag dev -OutDir .\out` to create a test ZIP and checksums.

---

## Controls & Shortcuts

| Action | Behavior |
| :--- | :--- |
| **Left-click** taskbar widget / tray icon | Toggle the detail flyout |
| **Right-click** taskbar widget / tray icon | Switch skin, language, compact format, display mode, position, gentle/deep clean, or auto-start |
| **Move Icon** button in detail flyout | Unlocks direct left-drag on the taskbar widget + inline `←` / `→` nudge & reset bar |
| `Shift` + **Left-drag** on taskbar widget | Fine-tune horizontal taskbar offset anytime (auto-saved) |
| Flyout header icons (left to right) | Switch Language (`EN`/`中`) · Switch Skin · Pin Panel · Refresh (`F5`) · Task Manager · Settings · Close (`Esc`) |
| Mouse wheel, `Page Up` / `Page Down`, `Home` / `End` | Scroll, page through the list, or jump to the first or last group |
| **Click any process group row** | Expand child PIDs & window titles to terminate a specific leaking process |

---

## Security & FAQ

- **Why might Windows SmartScreen prompt on first run?**  
  Independent open-source releases are unsigned. Release binaries are transparently built by GitHub Actions from this repository with matching `SHA256SUMS.txt`, or you can compile locally with `.\build.ps1`.
- **Does HogWatch inject into `explorer.exe`?**  
  **No.** It runs purely as a standard user-mode process with zero shell injection, zero network access, and zero dependency on Windows debug symbols. See [SECURITY.md](SECURITY.md) for the full privilege boundary and security policy.
- **What is the difference between "Gentle Clean" and "Deep Clean"?**  
  - **Gentle Clean** trims up to eight eligible background working sets, largest first. Each must be at least 64 MiB and use less than 10% of one CPU core during sampling.
  - **Deep Clean** requests UAC as needed for a short-lived helper. It attempts to clear the system file cache and standby list. With same-account elevation, it also targets background working sets of at least 16 MiB using less than 50% of one core. Elevating with a different administrator account limits the helper to system cache operations.
  - Both modes skip protected processes, the foreground application and its executable siblings. Working-set trimming is restricted to the current user and session. The roughly 250 ms sample measures recent CPU activity only. A quiet process can still have important work in progress.
  - The reported number is the net change in available physical memory. Working-set and cache trimming do not decommit application allocations. Accessing evicted pages can bring them back into memory.

---

## License

Released under the [MIT License](LICENSE).
