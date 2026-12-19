using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace HogWatch
{
    public sealed class HogWatchContext : ApplicationContext
    {
        private readonly AppConfig _config;
        private readonly MetricsSampler _sampler;
        private readonly ContextMenuStrip _menu;
        private readonly NotifyIcon _trayIcon;
        private readonly TaskbarWidgetForm _widget;
        private readonly DetailFlyoutForm _flyout;
        private readonly System.Windows.Forms.Timer _sampleTimer;
        private readonly System.Windows.Forms.Timer _positionTimer;
        private readonly Control _dispatcher;
        private AlertForm _alertForm;
        private readonly Stopwatch _alertCooldown = new Stopwatch();

        private int _lastIconPercent = -1;
        private Color _lastIconAccent = Color.Empty;
        private SkinStyle? _lastIconSkin;
        private readonly Stopwatch _processAge = new Stopwatch();
        private bool _readingProcesses;
        private bool _refreshPending;

        // Menu items rebuilt/updated on language change
        private ToolStripMenuItem _miOpen;
        private ToolStripMenuItem _miTrim;
        private ToolStripMenuItem _miDeepTrim;
        private ToolStripMenuItem _miTaskMgr;
        private bool _cleanRunning;
        private readonly int _selfPid = Process.GetCurrentProcess().Id;
        private int _lastForegroundPid;
        private readonly NativeMethods.WinEventDelegate _foregroundChanged;
        private readonly IntPtr _foregroundHook;
        private ToolStripMenuItem _miSkinRoot;
        private ToolStripMenuItem _miSkinFluent;
        private ToolStripMenuItem _miSkinBento;
        private ToolStripMenuItem _miSkinSwiss;
        private ToolStripMenuItem _miLangRoot;
        private ToolStripMenuItem _miLangZh;
        private ToolStripMenuItem _miLangEn;
        private ToolStripMenuItem _miFmtRoot;
        private ToolStripMenuItem _miFmtPercent;
        private ToolStripMenuItem _miFmtGB;
        private ToolStripMenuItem _miFmtBoth;
        private ToolStripMenuItem _miModeRoot;
        private ToolStripMenuItem _miModeBoth;
        private ToolStripMenuItem _miModeTaskbar;
        private ToolStripMenuItem _miModeTray;
        private ToolStripMenuItem _miPosRoot;
        private ToolStripMenuItem _miPosLeft;
        private ToolStripMenuItem _miPosRight;
        private ToolStripMenuItem _miPosReset;
        private ToolStripMenuItem _miAlerts;
        private ToolStripMenuItem _miAutoStart;
        private ToolStripMenuItem _miSettings;
        private ToolStripMenuItem _miExit;

        public HogWatchContext()
        {
            _config = AppConfig.Load();
            _sampler = new MetricsSampler();
            _menu = BuildContextMenu();
            _dispatcher = new Control();
            _dispatcher.CreateControl();

            _trayIcon = new NotifyIcon();
            _trayIcon.ContextMenuStrip = _menu;
            _trayIcon.Text = Strings.AppName;
            _trayIcon.MouseUp += OnTrayMouseUp;

            _widget = new TaskbarWidgetForm(_config, _menu);
            _widget.ToggleFlyoutRequested += ToggleFlyout;
            _widget.OffsetChanged += OnWidgetOffsetChanged;
            _widget.OffsetSaveFailed += delegate { ShowMessage(Strings.SettingsTitle, Strings.MsgSettingsSaveFailed, ToolTipIcon.Warning); };

            _flyout = new DetailFlyoutForm(_config);
            _flyout.OpenSettingsRequested += OpenSettingsDialog;
            _flyout.ManualRefreshRequested += ForceRefreshAll;
            _flyout.ExpansionChanged += RefreshProcesses;
            _flyout.CycleSkinRequested += CycleSkin;
            _flyout.ToggleLanguageRequested += ToggleLanguage;
            _flyout.GentleCleanRequested += RunQuickTrim;
            _flyout.DeepCleanRequested += RunDeepClean;
            _flyout.DragModeChanged += OnDragModeChanged;
            _flyout.NudgeOffsetRequested += NudgeOffset;
            _flyout.ResetOffsetRequested += ResetOffset;

            _sampleTimer = new System.Windows.Forms.Timer();
            _sampleTimer.Interval = _config.RefreshIntervalMs;
            _sampleTimer.Tick += OnSampleTick;

            _positionTimer = new System.Windows.Forms.Timer();
            _positionTimer.Interval = 1100;
            _positionTimer.Tick += OnPositionTick;

            _foregroundChanged = delegate(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId,
                uint threadId, uint time) { CaptureForegroundWindow(window); };
            _foregroundHook = NativeMethods.SetWinEventHook(NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _foregroundChanged, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);
            CaptureActiveForegroundPid();

            SystemEvents.UserPreferenceChanged += OnSystemThemeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            ApplyConfigAndVisibility();
            ForceRefreshAll();

            _sampleTimer.Start();
            _positionTimer.Start();
        }

        private ContextMenuStrip BuildContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Opening += delegate
            {
                CaptureActiveForegroundPid();
                SyncMenuState();
            };

            _miOpen = new ToolStripMenuItem(Strings.MenuOpenDetails, null, delegate { ShowFlyout(); });
            _miTrim = new ToolStripMenuItem(Strings.MenuTrimMemory, null, delegate { RunQuickTrim(); });
            _miDeepTrim = new ToolStripMenuItem(Strings.MenuDeepClean, null, delegate { RunDeepClean(); });
            _miTaskMgr = new ToolStripMenuItem(Strings.MenuTaskManager, null, delegate { OpenTaskManager(); });
            menu.Items.AddRange(new ToolStripItem[] { _miOpen, _miTrim, _miDeepTrim, _miTaskMgr, new ToolStripSeparator() });

            _miSkinRoot = new ToolStripMenuItem(Strings.MenuSkin);
            _miSkinFluent = new ToolStripMenuItem(Strings.SkinFluent, null, delegate { SetSkin(SkinStyle.Fluent2); });
            _miSkinBento = new ToolStripMenuItem(Strings.SkinBento, null, delegate { SetSkin(SkinStyle.Bento); });
            _miSkinSwiss = new ToolStripMenuItem(Strings.SkinSwiss, null, delegate { SetSkin(SkinStyle.Swiss); });
            _miSkinRoot.DropDownItems.AddRange(new ToolStripItem[] { _miSkinFluent, _miSkinBento, _miSkinSwiss });
            menu.Items.Add(_miSkinRoot);

            _miLangRoot = new ToolStripMenuItem(Strings.MenuLanguage);
            _miLangZh = new ToolStripMenuItem(Strings.LangZh, null, delegate { SetLanguage(AppLanguage.ZhCN); });
            _miLangEn = new ToolStripMenuItem(Strings.LangEn, null, delegate { SetLanguage(AppLanguage.EnUS); });
            _miLangRoot.DropDownItems.AddRange(new ToolStripItem[] { _miLangZh, _miLangEn });
            menu.Items.Add(_miLangRoot);

            _miFmtRoot = new ToolStripMenuItem(Strings.MenuFormat);
            _miFmtPercent = new ToolStripMenuItem(Strings.FmtPercent, null, delegate { SetFormat(CompactDisplayFormat.Percent); });
            _miFmtGB = new ToolStripMenuItem(Strings.FmtUsedGB, null, delegate { SetFormat(CompactDisplayFormat.UsedGB); });
            _miFmtBoth = new ToolStripMenuItem(Strings.FmtBoth, null, delegate { SetFormat(CompactDisplayFormat.Both); });
            _miFmtRoot.DropDownItems.AddRange(new ToolStripItem[] { _miFmtPercent, _miFmtGB, _miFmtBoth });
            menu.Items.Add(_miFmtRoot);

            _miModeRoot = new ToolStripMenuItem(Strings.MenuHostMode);
            _miModeBoth = new ToolStripMenuItem(Strings.ModeBoth, null, delegate { SetMode(HostDisplayMode.TaskbarAndTray); });
            _miModeTaskbar = new ToolStripMenuItem(Strings.ModeTaskbar, null, delegate { SetMode(HostDisplayMode.TaskbarOnly); });
            _miModeTray = new ToolStripMenuItem(Strings.ModeTray, null, delegate { SetMode(HostDisplayMode.TrayOnly); });
            _miModeRoot.DropDownItems.AddRange(new ToolStripItem[] { _miModeBoth, _miModeTaskbar, _miModeTray });
            menu.Items.Add(_miModeRoot);

            _miPosRoot = new ToolStripMenuItem(Strings.MenuPosition);
            _miPosLeft = new ToolStripMenuItem(Strings.PosLeft, null, delegate { NudgeOffset(-12); });
            _miPosRight = new ToolStripMenuItem(Strings.PosRight, null, delegate { NudgeOffset(12); });
            _miPosReset = new ToolStripMenuItem(Strings.PosReset, null, delegate { ResetOffset(); });
            _miPosRoot.DropDownItems.AddRange(new ToolStripItem[] { _miPosLeft, _miPosRight, _miPosReset });
            menu.Items.Add(_miPosRoot);

            menu.Items.Add(new ToolStripSeparator());

            _miAlerts = new ToolStripMenuItem(Strings.MenuAlerts, null, delegate
            {
                _config.EnableAlerts = !_config.EnableAlerts;
                SaveConfig();
            });
            _miAutoStart = new ToolStripMenuItem(Strings.MenuAutoStart, null, delegate
            {
                if (!AppConfig.SetAutoStart(!AppConfig.IsAutoStartEnabled()))
                    ShowMessage(Strings.SettingsTitle, Strings.MsgAutoStartFailed, ToolTipIcon.Warning);
            });
            _miSettings = new ToolStripMenuItem(Strings.MenuSettings, null, delegate { OpenSettingsDialog(); });
            _miExit = new ToolStripMenuItem(Strings.MenuExit, null, delegate { ExitThread(); });

            menu.Items.AddRange(new ToolStripItem[] { _miAlerts, _miAutoStart, _miSettings, new ToolStripSeparator(), _miExit });
            return menu;
        }

        private void SyncMenuState()
        {
            _miOpen.Text = Strings.MenuOpenDetails;
            _miTrim.Text = Strings.MenuTrimMemory;
            _miDeepTrim.Text = Strings.MenuDeepClean;
            _miTaskMgr.Text = Strings.MenuTaskManager;
            _miSkinRoot.Text = Strings.MenuSkin;
            _miSkinFluent.Text = Strings.SkinFluent;
            _miSkinBento.Text = Strings.SkinBento;
            _miSkinSwiss.Text = Strings.SkinSwiss;
            _miLangRoot.Text = Strings.MenuLanguage;
            _miFmtRoot.Text = Strings.MenuFormat;
            _miFmtPercent.Text = Strings.FmtPercent;
            _miFmtGB.Text = Strings.FmtUsedGB;
            _miFmtBoth.Text = Strings.FmtBoth;
            _miModeRoot.Text = Strings.MenuHostMode;
            _miModeBoth.Text = Strings.ModeBoth;
            _miModeTaskbar.Text = Strings.ModeTaskbar;
            _miModeTray.Text = Strings.ModeTray;
            _miPosRoot.Text = Strings.MenuPosition;
            _miPosLeft.Text = Strings.PosLeft;
            _miPosRight.Text = Strings.PosRight;
            _miPosReset.Text = Strings.PosReset;
            _miAlerts.Text = Strings.MenuAlerts;
            _miAutoStart.Text = Strings.MenuAutoStart;
            _miSettings.Text = Strings.MenuSettings;
            _miExit.Text = Strings.MenuExit;

            _miSkinFluent.Checked = _config.Skin == SkinStyle.Fluent2;
            _miSkinBento.Checked = _config.Skin == SkinStyle.Bento;
            _miSkinSwiss.Checked = _config.Skin == SkinStyle.Swiss;

            _miLangZh.Checked = _config.Language == AppLanguage.ZhCN;
            _miLangEn.Checked = _config.Language == AppLanguage.EnUS;

            _miFmtPercent.Checked = _config.DisplayFormat == CompactDisplayFormat.Percent;
            _miFmtGB.Checked = _config.DisplayFormat == CompactDisplayFormat.UsedGB;
            _miFmtBoth.Checked = _config.DisplayFormat == CompactDisplayFormat.Both;

            _miModeBoth.Checked = _config.DisplayMode == HostDisplayMode.TaskbarAndTray;
            _miModeTaskbar.Checked = _config.DisplayMode == HostDisplayMode.TaskbarOnly;
            _miModeTray.Checked = _config.DisplayMode == HostDisplayMode.TrayOnly;

            _miTrim.Enabled = !_cleanRunning;
            _miDeepTrim.Enabled = !_cleanRunning;
            _miAlerts.Checked = _config.EnableAlerts;
            _miAutoStart.Checked = AppConfig.IsAutoStartEnabled();
        }

        private void SetSkin(SkinStyle skin)
        {
            _config.Skin = skin;
            SaveConfig();
            _widget.ForceRedraw();
            _flyout.RefreshAppearance();
            if (_sampler.Latest != null) UpdateTrayIcon(_sampler.Latest);
        }

        private void CycleSkin()
        {
            int next = ((int)_config.Skin + 1) % 3;
            SkinStyle nextSkin = (SkinStyle)next;
            SetSkin(nextSkin);
            string skinLabel = nextSkin == SkinStyle.Fluent2 ? "Fluent 2" : (nextSkin == SkinStyle.Bento ? "Bento" : "Swiss");
            _flyout.ShowTemporaryStatus(skinLabel);
        }

        private void SetLanguage(AppLanguage lang)
        {
            _config.Language = lang;
            Strings.Current = lang;
            SaveConfig();
            SyncMenuState();
            _widget.UpdateSnapshot(_sampler.Latest);
            _flyout.RefreshAppearance();
        }

        private void ToggleLanguage()
        {
            AppLanguage next = _config.Language == AppLanguage.ZhCN ? AppLanguage.EnUS : AppLanguage.ZhCN;
            SetLanguage(next);
        }

        private void SetFormat(CompactDisplayFormat fmt)
        {
            _config.DisplayFormat = fmt;
            SaveConfig();
            _widget.ForceRedraw();
        }

        private void SetMode(HostDisplayMode mode)
        {
            _config.DisplayMode = mode;
            SaveConfig();
            ApplyConfigAndVisibility();
        }

        private void NudgeOffset(int delta)
        {
            _config.OffsetX = Math.Max(-1200, Math.Min(1200, _config.OffsetX + delta));
            SaveConfig();
            _widget.UpdateTaskbarPosition(true);
            _flyout.NotifyOffsetUpdated();
        }

        private void ResetOffset()
        {
            _config.OffsetX = 0;
            SaveConfig();
            _widget.UpdateTaskbarPosition(true);
            _flyout.NotifyOffsetUpdated();
        }

        private void OnWidgetOffsetChanged()
        {
            SyncMenuState();
            _flyout.NotifyOffsetUpdated();
        }

        private void OnDragModeChanged(bool unlocked)
        {
            _widget.DragUnlocked = unlocked;
        }

        private void ApplyConfigAndVisibility()
        {
            Strings.Current = _config.Language;
            SyncMenuState();
            _sampleTimer.Interval = _config.RefreshIntervalMs;
            _trayIcon.Visible = _config.DisplayMode != HostDisplayMode.TaskbarOnly;
            _widget.ApplyDisplayModeVisibility();
            _flyout.RefreshAppearance();
            if (_sampler.Latest != null)
            {
                UpdateTrayIcon(_sampler.Latest);
                _widget.UpdateSnapshot(_sampler.Latest);
            }
        }

        private void OnTrayMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ToggleFlyout();
            }
        }

        private void ToggleFlyout()
        {
            if (_flyout.Visible)
            {
                _flyout.Hide();
            }
            else
            {
                ShowFlyout();
            }
        }

        private void CaptureActiveForegroundPid()
        {
            CaptureForegroundWindow(NativeMethods.GetForegroundWindow());
        }

        private void CaptureForegroundWindow(IntPtr fg)
        {
            if (fg == IntPtr.Zero) return;
            string cls = NativeMethods.GetWindowClassName(fg);
            if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls == "Progman" ||
                cls == "WorkerW" || cls == "NotifyIconOverflowWindow" || cls == "TopLevelWindowForOverflowXamlIsland")
            {
                return;
            }
            uint pid;
            NativeMethods.GetWindowThreadProcessId(fg, out pid);
            int p = (int)pid;
            if (p > 4 && p != _selfPid)
            {
                _lastForegroundPid = p;
            }
        }

        private void ShowFlyout()
        {
            CaptureActiveForegroundPid();
            MemorySnapshot snap = _sampler.Sample();
            _flyout.UpdateData(snap, _sampler.GetHistoryCopy(), new List<ProcessGroupInfo>());
            float dpiScale;
            Rectangle anchor = _widget.GetAnchorScreenBounds(out dpiScale);
            _flyout.ShowAtAnchor(anchor, dpiScale);
            RefreshProcesses();
        }

        // Keep enumeration and window-title queries off the UI thread. Coalesce
        // fast changes and never publish an old sort or expansion over a new one.
        private void RefreshProcesses()
        {
            if (!_flyout.Visible) return;
            if (_readingProcesses)
            {
                _refreshPending = true;
                return;
            }
            _readingProcesses = true;
            _processAge.Restart();
            bool byCommit = _config.SortByCommit;
            string expanded = _flyout.ExpandedGroup;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<ProcessGroupInfo> groups = null;
                try { groups = MetricsSampler.GetTopProcessGroups(byCommit, 0, true, expanded); }
                catch (Win32Exception) { }
                catch (InvalidOperationException) { }
                catch (ArgumentException) { }
                catch (System.Security.SecurityException) { }
                Dispatch(delegate
                {
                    _readingProcesses = false;
                    bool retry = _refreshPending;
                    _refreshPending = false;
                    if (_flyout.IsDisposed || !_flyout.Visible) return;
                    if (retry) RefreshProcesses();
                    else if (groups != null) _flyout.UpdateData(_sampler.Latest, _sampler.GetHistoryCopy(), groups);
                });
            });
        }

        private void ForceRefreshAll()
        {
            MemorySnapshot snap = _sampler.Sample();
            _widget.UpdateSnapshot(snap);
            UpdateTrayIcon(snap);

            if (_flyout.Visible)
            {
                _flyout.UpdateData(snap, _sampler.GetHistoryCopy(), null);
                RefreshProcesses();
            }
        }

        private void OnSampleTick(object sender, EventArgs e)
        {
            CaptureActiveForegroundPid();
            MemorySnapshot snap = _sampler.Sample();
            _widget.UpdateSnapshot(snap);
            UpdateTrayIcon(snap);

            if (_flyout.Visible)
            {
                _flyout.UpdateData(snap, _sampler.GetHistoryCopy(), null);
                if (!_readingProcesses && _processAge.ElapsedMilliseconds >= 3000) RefreshProcesses();
            }

            CheckAndSendAlert(snap);
        }

        private void OnPositionTick(object sender, EventArgs e)
        {
            _widget.RefreshThemeAndRedraw();
            _widget.UpdateTaskbarPosition(false);
            PositionFlyout();
        }

        private void OnSystemThemeChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            Dispatch(delegate
            {
                if (_widget.IsDisposed || _flyout.IsDisposed) return;
                _widget.RefreshThemeAndRedraw();
                _flyout.RefreshAppearance();
            });
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            Dispatch(delegate
            {
                _widget.UpdateTaskbarPosition(true);
                PositionFlyout();
            });
        }

        private void PositionFlyout()
        {
            if (!_flyout.Visible) return;
            float dpiScale;
            Rectangle anchor = _widget.GetAnchorScreenBounds(out dpiScale);
            _flyout.PositionAtAnchor(anchor, dpiScale);
        }

        private void SaveConfig()
        {
            if (!_config.Save())
                ShowMessage(Strings.SettingsTitle, Strings.MsgSettingsSaveFailed, ToolTipIcon.Warning);
        }

        internal static void OpenTaskManager()
        {
            try
            {
                ProcessStartInfo start = new ProcessStartInfo(
                    System.IO.Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"));
                start.WorkingDirectory = Environment.SystemDirectory;
                using (Process taskManager = Process.Start(start)) { }
            }
            catch (Win32Exception)
            {
                MessageBox.Show(Strings.MsgTaskManagerFailed, Strings.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RunQuickTrim()
        {
            StartCleaning(false);
        }

        private void RunDeepClean()
        {
            StartCleaning(true);
        }

        private void StartCleaning(bool deep)
        {
            if (_cleanRunning) return;
            _cleanRunning = true;
            _flyout.SetCleaning(true, deep);
            CaptureActiveForegroundPid();
            int protectedPid = _lastForegroundPid;
            string title = deep ? Strings.DeepCleanBalloonTitle : Strings.TrimBalloonTitle;
            ShowMessage(title, deep ? Strings.MsgDeepCleaning : Strings.MsgGentleCleaning, ToolTipIcon.Info);
            ThreadPool.QueueUserWorkItem(delegate
            {
                TrimResult result;
                try
                {
                    result = deep
                        ? MetricsSampler.DeepCleanWithElevation(protectedPid,
                            delegate { Dispatch(delegate { ShowMessage(title, Strings.MsgDeepCleanWaiting, ToolTipIcon.Info); }); })
                        : MetricsSampler.GentleTrimWorkingSets(protectedPid);
                }
                catch (Exception)
                {
                    result = new TrimResult { Status = CleanStatus.Failed };
                }
                Dispatch(delegate
                {
                    _cleanRunning = false;
                    _flyout.SetCleaning(false, deep);
                    ForceRefreshAll();
                    string message;
                    if (result.Status == CleanStatus.Cancelled) message = Strings.MsgDeepCleanCancelled;
                    else if (result.Status == CleanStatus.Failed) message = Strings.MsgCleanFailed;
                    else
                    {
                        string change = result.MeasuredMemoryChange
                            ? MetricsSampler.FormatMB(result.AvailableMemoryChangeMB) : Strings.ValueUnavailable;
                        message = deep
                            ? string.Format(Strings.MsgDeepCleanResultFmt, result.TrimmedCount, change,
                                result.ClearedSystemCache ? Strings.StatusSucceeded : Strings.StatusUnavailable,
                                result.ClearedStandbyList ? Strings.StatusSucceeded : Strings.StatusUnavailable)
                            : result.TrimmedCount == 0 ? string.Format(Strings.MsgNoneTrimmed, change)
                            : string.Format(Strings.MsgTrimmedFmt, result.TrimmedCount, change);
                    }
                    bool unavailable = deep && (!result.ClearedSystemCache || !result.ClearedStandbyList);
                    ShowMessage(title, message, result.Status == CleanStatus.Failed ||
                        (result.Status == CleanStatus.Completed && unavailable) ? ToolTipIcon.Warning : ToolTipIcon.Info);
                });
            });
        }

        private void Dispatch(Action action)
        {
            try { _dispatcher.BeginInvoke(action); }
            catch (InvalidOperationException) { }  // Application is already closing.
        }

        private void ShowMessage(string title, string message, ToolTipIcon icon)
        {
            if (_flyout != null && _flyout.Visible) _flyout.ShowTemporaryStatus(message);
            else if (_trayIcon != null) ShowDesktopMessage(title, message, icon);
        }

        private void ShowDesktopMessage(string title, string message, ToolTipIcon icon)
        {
            if (_trayIcon.Visible)
            {
                _trayIcon.ShowBalloonTip(6000, title, message, icon);
                return;
            }

            if (_alertForm != null && !_alertForm.IsDisposed) _alertForm.Close();
            _alertForm = new AlertForm(title, message);
            _alertForm.Show();
        }

        private void OpenSettingsDialog()
        {
            using (SettingsForm dlg = new SettingsForm(_config))
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    ApplyConfigAndVisibility();
                    ForceRefreshAll();
                }
            }
        }

        internal static bool IsMemoryAlert(AppConfig config, MemorySnapshot snap)
        {
            if (!config.EnableAlerts || snap == null) return false;
            return (snap.CommitLimitBytes > 0 && snap.CommitPercent >= config.CommitAlertThreshold) ||
                (snap.TotalPhysicalBytes > 0 && snap.AvailablePhysicalGB <= config.AlertFreeRamGB);
        }

        private void CheckAndSendAlert(MemorySnapshot snap)
        {
            if (!IsMemoryAlert(_config, snap)) return;
            if (_alertCooldown.IsRunning && _alertCooldown.Elapsed.TotalSeconds < _config.AlertCooldownSeconds) return;

            string message = string.Format(Strings.AlertBodyFmt, snap.PhysicalPercent,
                snap.AvailablePhysicalGB, snap.CommitPercent, snap.CommitFreeGB);
            if (_config.ShowAlertProcessNames)
            {
                List<ProcessGroupInfo> top = MetricsSampler.GetTopProcessGroups(true, 3, false);
                List<string> names = new List<string>();
                foreach (ProcessGroupInfo group in top)
                {
                    names.Add(string.Format("{0} ({1})", group.Name, MetricsSampler.FormatBytes(group.TotalPrivateBytes)));
                }
                if (names.Count > 0) message += Environment.NewLine + string.Format(Strings.AlertTopFmt, string.Join(", ", names));
            }

            try
            {
                ShowDesktopMessage(Strings.AlertTitle, message, ToolTipIcon.Warning);
                _alertCooldown.Restart();
            }
            catch (Win32Exception) { }
            catch (InvalidOperationException) { }
        }

        private void UpdateTrayIcon(MemorySnapshot snap)
        {
            if (snap == null || !_trayIcon.Visible) return;

            bool commitCrit = _config.ShowCommitOverride && snap.CommitPercent >= _config.CommitAlertThreshold;
            int displayPct = (int)Math.Round(commitCrit ? snap.CommitPercent : snap.PhysicalPercent);
            if (displayPct > 100) displayPct = 100;
            if (displayPct < 0) displayPct = 0;

            ThemePalette pal = ThemePalette.Create(_config.Skin, ThemePalette.IsSystemTaskbarDark());
            Color accent = commitCrit
                ? pal.CritCrimson
                : pal.GetStatusColor(snap.PhysicalPercent, _config.WarnThreshold, _config.CriticalThreshold);

            string tipText = string.Format(
                "HogWatch\nRAM {0:0}% ({1:0.0}/{2:0.0}G)\nCMT {3:0}% ({4:0.0}/{5:0.0}G)",
                snap.PhysicalPercent, snap.UsedPhysicalGB, snap.TotalPhysicalGB,
                snap.CommitPercent, snap.CommitTotalGB, snap.CommitLimitGB);
            if (tipText.Length > 63) tipText = tipText.Substring(0, 63);
            _trayIcon.Text = tipText;

            if (displayPct == _lastIconPercent && accent == _lastIconAccent && _lastIconSkin == _config.Skin)
            {
                return;
            }
            _lastIconPercent = displayPct;
            _lastIconAccent = accent;
            _lastIconSkin = _config.Skin;

            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (SolidBrush bg = new SolidBrush(accent))
                {
                    if (_config.Skin == SkinStyle.Swiss)
                    {
                        g.FillRectangle(bg, 2, 2, 28, 28);
                    }
                    else
                    {
                        g.FillEllipse(bg, 1, 1, 30, 30);
                    }
                }

                string txt = displayPct.ToString();
                using (Font f = new Font(_config.Skin == SkinStyle.Swiss ? "Consolas" : "Segoe UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush fg = new SolidBrush(Color.White))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(txt, f, fg, new RectangleF(0, 1, 32, 31), sf);
                }

                IntPtr newHIcon = bmp.GetHicon();
                try
                {
                    using (Icon tempIcon = Icon.FromHandle(newHIcon))
                    {
                        Icon oldIcon = _trayIcon.Icon;
                        _trayIcon.Icon = (Icon)tempIcon.Clone();
                        if (oldIcon != null)
                        {
                            oldIcon.Dispose();
                        }
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(newHIcon);
                }
            }
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.UserPreferenceChanged -= OnSystemThemeChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

            if (_foregroundHook != IntPtr.Zero) NativeMethods.UnhookWinEvent(_foregroundHook);
            _sampleTimer.Stop();
            _positionTimer.Stop();
            _sampleTimer.Dispose();
            _positionTimer.Dispose();

            _trayIcon.Visible = false;
            if (_trayIcon.Icon != null)
            {
                _trayIcon.Icon.Dispose();
                _trayIcon.Icon = null;
            }
            _trayIcon.Dispose();

            if (!_flyout.IsDisposed) _flyout.Dispose();
            if (!_widget.IsDisposed) _widget.Dispose();
            if (_alertForm != null) _alertForm.Dispose();
            _dispatcher.Dispose();
            _menu.Dispose();

            base.ExitThreadCore();
        }
    }

    internal static class Program
    {
        private const string MutexName = @"Local\HogWatch_SingleInstance_v1";

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0)
            {
                if (args[0] == "--deep-clean-helper")
                {
                    int foreground, parent;
                    if (args.Length != 3 || !int.TryParse(args[1], out foreground) ||
                        !int.TryParse(args[2], out parent)) return 2;
                    return MetricsSampler.RunDeepCleanHelper(foreground, parent);
                }

                if (args[0] == "--self-test")
                {
                    if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1])) return 2;
                    return SelfTest.Run(args[1]);
                }

                return 2;
            }

            NativeMethods.EnablePerMonitorDpi();
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew) return 0;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new HogWatchContext());
            }
            return 0;
        }
    }
}
