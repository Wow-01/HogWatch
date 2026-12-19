using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace HogWatch
{
    public sealed class TaskbarWidgetForm : Form
    {
        private readonly AppConfig _config;
        private readonly ContextMenuStrip _menu;
        private readonly ToolTip _toolTip;
        private readonly uint _taskbarCreatedMsg;

        private MemorySnapshot _snapshot;
        private readonly List<double> _miniBars = new List<double>();
        private bool _taskbarDark;
        private bool _isHovered;
        private bool _dragUnlocked;
        private bool _isDragging;
        private int _dragStartScreenX;
        private int _dragStartOffsetX;
        private bool _dragMoved;

        private int _lastX = int.MinValue;
        private int _lastY = int.MinValue;
        private int _lastW = -1;
        private int _lastH = -1;
        private string _lastRenderSignature = string.Empty;
        private IntPtr _winEventHook = IntPtr.Zero;
        private NativeMethods.WinEventDelegate _winEventProc;
        private readonly System.Windows.Forms.Timer _zOrderTimer;
        private bool _recheckAfterSwitch;
        private TaskbarControl _hosted;
        private IntPtr _failedTray;
        private readonly System.Diagnostics.Stopwatch _retry = new System.Diagnostics.Stopwatch();

        // Keep the controller outside Explorer's lifetime. Its small, replaceable
        // child control shares the taskbar's stacking order even in Quick Settings.
        private sealed class TaskbarControl : Control
        {
            internal readonly IntPtr Tray;

            internal TaskbarControl(IntPtr tray)
            {
                Tray = tray;
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.Parent = Tray;
                    cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_NOACTIVATE;
                    return cp;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
                {
                    m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
                    return;
                }
                base.WndProc(ref m);
            }
        }

        private void ReleaseControl()
        {
            TaskbarControl old = _hosted;
            if (old == null) return;
            _hosted = null;
            _lastRenderSignature = string.Empty;
            _isHovered = false;
            if (_isDragging)
            {
                _isDragging = _dragMoved = false;
                _config.OffsetX = _dragStartOffsetX;
            }
            _toolTip.SetToolTip(old, null);
            old.Dispose();
        }

        private void HideWidget()
        {
            ReleaseControl();
            if (Visible) Hide();
        }

        private bool TryHost(IntPtr tray, int x, int y, int width, int height, float scale, string sig, bool repaint)
        {
            if (_hosted != null && (_hosted.Tray != tray || !_hosted.IsHandleCreated || _hosted.IsDisposed))
                ReleaseControl();
            if (_failedTray == tray && _retry.ElapsedMilliseconds < 5000) return false;
            NativeMethods.POINT local = new NativeMethods.POINT(x, y);
            if (!NativeMethods.ScreenToClient(tray, ref local)) return false;
            try
            {
                bool created = _hosted == null;
                if (created)
                {
                    if (!NativeMethods.IsShellTaskbar(tray)) return false;
                    // The hidden form dispatches foreground and Explorer restart events.
                    if (!IsHandleCreated) CreateHandle();
                    _hosted = new TaskbarControl(tray);
                    _hosted.Bounds = new Rectangle(local.X, local.Y, width, height);
                    _hosted.Cursor = Cursor;
                    _hosted.MouseDown += delegate(object sender, MouseEventArgs e) { OnMouseDown(e); };
                    _hosted.MouseMove += delegate(object sender, MouseEventArgs e) { OnMouseMove(e); };
                    _hosted.MouseUp += delegate(object sender, MouseEventArgs e) { OnMouseUp(e); };
                    _hosted.MouseEnter += delegate { OnMouseEnter(EventArgs.Empty); };
                    _hosted.MouseLeave += delegate { OnMouseLeave(EventArgs.Empty); };
                    _hosted.MouseCaptureChanged += delegate { OnMouseCaptureChanged(EventArgs.Empty); };
                    _toolTip.SetToolTip(_hosted, _toolTip.GetToolTip(this));
                }

                IntPtr child = _hosted.Handle;
                if (NativeMethods.GetAncestor(child, NativeMethods.GA_ROOT) != tray) return false;
                if (created || repaint || sig != _lastRenderSignature)
                {
                    if (!RenderAndCommitLayered(child, local.X, local.Y, width, height, scale)) return false;
                    _lastRenderSignature = sig;
                }
                if (created || repaint || !NativeMethods.IsWindowVisible(child))
                    return NativeMethods.SetWindowPos(child, IntPtr.Zero, local.X, local.Y, width, height,
                        NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                return true;
            }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        public event Action ToggleFlyoutRequested;
        public event Action OffsetChanged;
        public event Action OffsetSaveFailed;

        public TaskbarWidgetForm(AppConfig config, ContextMenuStrip menu)
        {
            _config = config;
            _menu = menu;
            _taskbarDark = ThemePalette.IsSystemTaskbarDark();
            _taskbarCreatedMsg = NativeMethods.RegisterWindowMessageW("TaskbarCreated");

            FormBorderStyle = FormBorderStyle.None;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            Cursor = Cursors.Hand;

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 350;
            _toolTip.ReshowDelay = 200;
            _toolTip.AutoPopDelay = 6000;
            _toolTip.ShowAlways = true;

            Size = new Size(96, 36);

            _zOrderTimer = new System.Windows.Forms.Timer();
            _zOrderTimer.Interval = 220;
            _zOrderTimer.Tick += delegate { EnsureAboveTaskbar(); };
            _zOrderTimer.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            InstallForegroundHook();
        }

        private void InstallForegroundHook()
        {
            if (_winEventHook != IntPtr.Zero) return;
            _winEventProc = new NativeMethods.WinEventDelegate(OnForegroundChanged);
            _winEventHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _winEventProc,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT);
        }

        private void OnForegroundChanged(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (!IsHandleCreated || IsDisposed || _config.DisplayMode == HostDisplayMode.TrayOnly) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed || Disposing || !IsHandleCreated) return;
                    // Explorer may raise the taskbar again after the foreground event.
                    _recheckAfterSwitch = true;
                    UpdateTaskbarPosition(false, true);
                }));
            }
            catch
            {
            }
        }

        public void EnsureAboveTaskbar()
        {
            if (!IsHandleCreated || IsDisposed || _config.DisplayMode == HostDisplayMode.TrayOnly) return;
            if (_recheckAfterSwitch)
            {
                _recheckAfterSwitch = false;
                UpdateTaskbarPosition(true, true);
                return;
            }
            if (_hosted != null)
            {
                if (!_hosted.IsHandleCreated || !NativeMethods.IsWindowVisible(_hosted.Handle))
                {
                    UpdateTaskbarPosition(true);
                    return;
                }
                IntPtr hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT(_lastX + _lastW / 2, _lastY + _lastH / 2));
                if (hit != _hosted.Handle && NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT) == _hosted.Tray)
                    NativeMethods.SetWindowPos(_hosted.Handle, IntPtr.Zero, 0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                return;
            }
            if (!Visible) return;
            if (NativeMethods.IsIconic(Handle) || !NativeMethods.IsWindowVisible(Handle))
            {
                UpdateTaskbarPosition(true, true);
                return;
            }
            // Keep the overlay independent of Explorer's window lifetime.
            IntPtr trayHwnd = NativeMethods.FindWindowW("Shell_TrayWnd", null);
            if (trayHwnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(trayHwnd))
            {
                // Explorer/taskbar is gone or hidden; do not leave a floating overlay behind.
                Hide();
                return;
            }

            if (!NativeMethods.IsWindowAbove(Handle, trayHwnd))
            {
                NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_LAYERED;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
                return;
            }
            if (_taskbarCreatedMsg != 0 && (uint)m.Msg == _taskbarCreatedMsg && !Disposing && !IsDisposed)
            {
                BeginInvoke(new Action(delegate { _failedTray = IntPtr.Zero; UpdateTaskbarPosition(true); }));
            }
            base.WndProc(ref m);
        }

        public void RefreshThemeAndRedraw()
        {
            bool dark = ThemePalette.IsSystemTaskbarDark();
            if (_taskbarDark != dark)
            {
                _taskbarDark = dark;
                _lastRenderSignature = string.Empty;
                UpdateTaskbarPosition(true);
            }
        }

        public void ForceRedraw()
        {
            _lastRenderSignature = string.Empty;
            UpdateTaskbarPosition(true);
        }

        public bool DragUnlocked
        {
            get { return _dragUnlocked; }
            set
            {
                if (_dragUnlocked != value)
                {
                    _dragUnlocked = value;
                    Cursor = _dragUnlocked ? Cursors.SizeWE : Cursors.Hand;
                    if (_hosted != null) _hosted.Cursor = Cursor;
                    _lastRenderSignature = string.Empty;
                    UpdateTaskbarPosition(true);
                }
            }
        }

        public void UpdateSnapshot(MemorySnapshot snap)
        {
            _snapshot = snap;
            if (snap != null)
            {
                _miniBars.Add(snap.PhysicalPercent);
                if (_miniBars.Count > 4) _miniBars.RemoveAt(0);

                string tip = string.Format(
                    Strings.WidgetTooltipFmt,
                    snap.UsedPhysicalGB, snap.TotalPhysicalGB, snap.PhysicalPercent,
                    snap.CommitTotalGB, snap.CommitLimitGB, snap.CommitPercent, snap.CommitFreeGB);
                if (_toolTip.GetToolTip(this) != tip)
                {
                    _toolTip.SetToolTip(this, tip);
                    if (_hosted != null && _hosted.IsHandleCreated) _toolTip.SetToolTip(_hosted, tip);
                }
            }

            UpdateTaskbarPosition(false);
        }

        public void ApplyDisplayModeVisibility()
        {
            if (_config.DisplayMode == HostDisplayMode.TrayOnly)
            {
                HideWidget();
                return;
            }
            _lastRenderSignature = string.Empty;
            UpdateTaskbarPosition(true);
        }

        internal Rectangle GetAnchorScreenBounds(out float dpiScale)
        {
            IntPtr trayHwnd = NativeMethods.FindWindowW("Shell_TrayWnd", null);
            if ((_hosted != null && _hosted.IsHandleCreated || Visible) && _lastW > 0 && _lastH > 0)
            {
                dpiScale = NativeMethods.GetScaleForWindow(_hosted != null ? _hosted.Handle : Handle);
                return new Rectangle(_lastX, _lastY, _lastW, _lastH);
            }

            Screen host = trayHwnd != IntPtr.Zero ? Screen.FromHandle(trayHwnd) : Screen.PrimaryScreen;
            dpiScale = trayHwnd != IntPtr.Zero ? NativeMethods.GetScaleForWindow(trayHwnd) : 1.0f;
            Rectangle wa = host.WorkingArea;
            return new Rectangle(wa.Right - ScaleInt(140, dpiScale), wa.Bottom,
                ScaleInt(120, dpiScale), ScaleInt(40, dpiScale));
        }

        public void UpdateTaskbarPosition(bool forceRepaint)
        {
            UpdateTaskbarPosition(forceRepaint, false);
        }

        private void UpdateTaskbarPosition(bool forceRepaint, bool restoreOrder)
        {
            if (_config.DisplayMode == HostDisplayMode.TrayOnly)
            {
                HideWidget();
                return;
            }

            IntPtr trayHwnd = NativeMethods.FindWindowW("Shell_TrayWnd", null);
            NativeMethods.RECT trayRect;
            if (trayHwnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(trayHwnd) ||
                !NativeMethods.GetWindowRect(trayHwnd, out trayRect) ||
                trayRect.Width <= 100 || trayRect.Height <= 20)
            {
                HideWidget();
                return;
            }

            Rectangle hostBounds = Screen.FromHandle(trayHwnd).Bounds;
            float scale = NativeMethods.GetScaleForWindow(trayHwnd);
            if (trayRect.Top >= hostBounds.Bottom - 4 || trayRect.Bottom <= hostBounds.Top + 4 ||
                IsFullscreenAppActive(hostBounds, trayHwnd))
            {
                HideWidget();
                return;
            }

            Size desired = MeasureDesiredSize(trayRect.Height, scale);
            int desiredW = desired.Width;
            int desiredH = desired.Height;

            int anchorRight = trayRect.Right - ScaleInt(220, scale);
            if (trayHwnd != IntPtr.Zero)
            {
                IntPtr notifyHwnd = NativeMethods.FindWindowExW(trayHwnd, IntPtr.Zero, "TrayNotifyWnd", null);
                NativeMethods.RECT notifyRect;
                if (notifyHwnd != IntPtr.Zero && NativeMethods.GetWindowRect(notifyHwnd, out notifyRect) && notifyRect.Width > 20)
                {
                    anchorRight = notifyRect.Left - ScaleInt(6, scale);
                }
            }

            int x = anchorRight - desiredW + _config.OffsetX;
            int minX = trayRect.Left + ScaleInt(60, scale);
            int maxX = trayRect.Right - desiredW - ScaleInt(4, scale);
            if (maxX < minX)
            {
                // Very narrow taskbar: keep the widget inside the host monitor rather
                // than forcing it past the right edge.
                x = Math.Max(hostBounds.Left, Math.Min(x, hostBounds.Right - desiredW));
            }
            else
            {
                if (x < minX) x = minX;
                if (x > maxX) x = maxX;
            }

            int y = trayRect.Top + (trayRect.Height - desiredH) / 2;
            if (y < hostBounds.Top) y = hostBounds.Top;
            if (y + desiredH > hostBounds.Bottom) y = Math.Max(hostBounds.Top, hostBounds.Bottom - desiredH);

            bool geometryChanged = x != _lastX || y != _lastY || desiredW != _lastW || desiredH != _lastH;
            string sig = BuildRenderSignature(desiredW, desiredH);
            if (TryHost(trayHwnd, x, y, desiredW, desiredH, scale, sig, forceRepaint || geometryChanged))
            {
                _failedTray = IntPtr.Zero;
                if (Visible) Hide();
                _lastX = x;
                _lastY = y;
                _lastW = desiredW;
                _lastH = desiredH;
                return;
            }
            ReleaseControl();
            _failedTray = trayHwnd;
            _retry.Restart();
            geometryChanged |= !Visible;
            bool visualChanged = forceRepaint || geometryChanged || !string.Equals(sig, _lastRenderSignature, StringComparison.Ordinal);

            if (!Visible)
            {
                Bounds = new Rectangle(x, y, desiredW, desiredH);
                Show();
            }
            else if (NativeMethods.IsIconic(Handle) || !NativeMethods.IsWindowVisible(Handle))
            {
                NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNOACTIVATE);
                visualChanged = true;
                restoreOrder = true;
            }

            _lastX = x;
            _lastY = y;
            _lastW = desiredW;
            _lastH = desiredH;

            if (visualChanged)
            {
                // Only cache pixels Windows accepted. A new shell or display can reject an in-flight draw.
                _lastRenderSignature = RenderAndCommitLayered(Handle, x, y, desiredW, desiredH, scale) ? sig : string.Empty;
            }

            if (restoreOrder || geometryChanged || !NativeMethods.IsWindowAbove(Handle, trayHwnd))
            {
                NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, x, y, desiredW, desiredH,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }
        }

        private string BuildRenderSignature(int w, int h)
        {
            double ram = _snapshot != null ? Math.Round(_snapshot.PhysicalPercent) : -1;
            double gb = _snapshot != null ? Math.Round(_snapshot.UsedPhysicalGB, 1) : -1;
            double cmt = _snapshot != null ? Math.Round(_snapshot.CommitPercent) : -1;
            int severity = GetPhysicalSeverity();
            int commitCrossed = IsCommitAlertCrossed() ? 1 : 0;

            StringBuilder sb = new StringBuilder(128);
            sb.Append(_config.Skin.ToString()).Append('|')
              .Append(_config.DisplayFormat.ToString()).Append('|')
              .Append(_taskbarDark ? 1 : 0).Append('|')
              .Append(_isHovered ? 1 : 0).Append('|')
              .Append(_dragUnlocked ? 1 : 0).Append('|')
              .Append(ram.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(gb.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(cmt.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(severity).Append('|')
              .Append(commitCrossed).Append('|')
              .Append(_config.ShowCommitOverride ? 1 : 0).Append('|')
              .Append(w).Append('|')
              .Append(h).Append('|');

            sb.Append("bars:");
            for (int i = 0; i < _miniBars.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Math.Round(_miniBars[i], 1).ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private int GetPhysicalSeverity()
        {
            if (_snapshot == null) return 0;
            if (_snapshot.PhysicalPercent >= _config.CriticalThreshold) return 2;
            if (_snapshot.PhysicalPercent >= _config.WarnThreshold) return 1;
            return 0;
        }

        private bool IsCommitAlertCrossed()
        {
            return _snapshot != null && _snapshot.CommitPercent >= _config.CommitAlertThreshold;
        }

        private Size MeasureDesiredSize(int trayHeight, float scale)
        {
            // Unified compact footprint across all 3 skins (matching compact Bento silhouette)
            int h = Math.Max(ScaleInt(26, scale), Math.Min(trayHeight - ScaleInt(12, scale), ScaleInt(30, scale)));
            int w = _config.DisplayFormat == CompactDisplayFormat.Both
                ? ScaleInt(88, scale)
                : ScaleInt(68, scale);
            return new Size(w, h);
        }

        private string GetCompactLabelText()
        {
            if (_snapshot == null) return "RAM --%";
            bool commitOverride = _config.ShowCommitOverride && _snapshot.CommitPercent >= _config.CommitAlertThreshold;
            if (commitOverride)
            {
                return string.Format("CMT {0:0}%", _snapshot.CommitPercent);
            }

            switch (_config.DisplayFormat)
            {
                case CompactDisplayFormat.UsedGB:
                    return string.Format("RAM {0:0.0}G", _snapshot.UsedPhysicalGB);
                case CompactDisplayFormat.Both:
                    return string.Format("{0:0}% · {1:0.0}G", _snapshot.PhysicalPercent, _snapshot.UsedPhysicalGB);
                case CompactDisplayFormat.Percent:
                default:
                    return string.Format("RAM {0:0}%", _snapshot.PhysicalPercent);
            }
        }

        private bool RenderAndCommitLayered(IntPtr destination, int screenX, int screenY, int w, int h, float scale)
        {
            if (w <= 4 || h <= 4) return false;

            using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                // Near-invisible 1% alpha hit plate so mouse events never fall through transparent pixels
                using (SolidBrush hitBrush = new SolidBrush(Color.FromArgb(2, 128, 128, 128)))
                {
                    FillRoundedRect(g, hitBrush, new RectangleF(0, 0, w, h), ScaleFloat(6f, scale));
                }

                ThemePalette pal = ThemePalette.Create(_config.Skin, _taskbarDark);
                double physPct = _snapshot != null ? _snapshot.PhysicalPercent : 0;
                bool commitCrit = IsCommitAlertCrossed() && _config.ShowCommitOverride;
                double activePct = commitCrit ? _snapshot.CommitPercent : physPct;
                Color accent = commitCrit
                    ? pal.CritCrimson
                    : pal.GetStatusColor(physPct, _config.WarnThreshold, _config.CriticalThreshold);
                Color textMain = _taskbarDark ? Color.FromArgb(250, 252, 255) : Color.FromArgb(15, 23, 42);
                Color textSub = _taskbarDark ? Color.FromArgb(210, 235, 240, 248) : Color.FromArgb(195, 30, 41, 59);

                if (_config.Skin == SkinStyle.Fluent2)
                {
                    DrawFluentTaskbar(g, w, h, scale, activePct, commitCrit, accent, textMain);
                }
                else if (_config.Skin == SkinStyle.Bento)
                {
                    DrawBentoTaskbar(g, w, h, scale, activePct, commitCrit, accent, textMain, textSub);
                }
                else
                {
                    DrawSwissTaskbar(g, w, h, scale, activePct, commitCrit, accent, textMain);
                }

                // Subtle dashed highlight ring when unlocked for repositioning
                if (_dragUnlocked)
                {
                    using (Pen dragPen = new Pen(accent, 1.4f))
                    {
                        dragPen.DashStyle = DashStyle.Dash;
                        DrawRoundedRect(g, dragPen, new RectangleF(1f, 1f, w - 2f, h - 2f), ScaleFloat(6f, scale));
                    }
                }

                return NativeMethods.CommitLayeredBitmap(destination, bmp, screenX, screenY, 255);
            }
        }

        private void DrawFluentTaskbar(Graphics g, int w, int h, float scale, double pct, bool commitCrit, Color accent, Color textMain)
        {
            // Borderless by default! Soft Win11 translucent pill ONLY on hover or Commit OOM alert
            if (commitCrit)
            {
                Color critFill = _taskbarDark ? Color.FromArgb(85, 220, 38, 38) : Color.FromArgb(46, 220, 38, 38);
                Color critBorder = Color.FromArgb(140, accent);
                using (SolidBrush b = new SolidBrush(critFill))
                using (Pen p = new Pen(critBorder, 1f))
                {
                    FillRoundedRect(g, b, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), ScaleFloat(6f, scale));
                    DrawRoundedRect(g, p, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), ScaleFloat(6f, scale));
                }
            }
            else if (_isHovered)
            {
                Color hoverFill = _taskbarDark ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(140, 255, 255, 255);
                Color hoverBorder = _taskbarDark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(60, 255, 255, 255);
                using (SolidBrush b = new SolidBrush(hoverFill))
                using (Pen p = new Pen(hoverBorder, 1f))
                {
                    FillRoundedRect(g, b, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), ScaleFloat(6f, scale));
                    DrawRoundedRect(g, p, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), ScaleFloat(6f, scale));
                }
            }

            // Crisp compact circular progress ring on the left (matches unified 68x30 footprint)
            float ringSize = ScaleFloat(15f, scale);
            float ringX = ScaleFloat(7f, scale);
            float ringY = (h - ringSize) / 2f;
            float stroke = ScaleFloat(2.1f, scale);

            Color trackCol = _taskbarDark ? Color.FromArgb(52, 255, 255, 255) : Color.FromArgb(42, 15, 23, 42);
            using (Pen trackPen = new Pen(trackCol, stroke))
            using (Pen arcPen = new Pen(accent, stroke))
            {
                arcPen.StartCap = LineCap.Round;
                arcPen.EndCap = LineCap.Round;
                g.DrawEllipse(trackPen, ringX, ringY, ringSize, ringSize);

                float sweep = (float)(Math.Min(100.0, Math.Max(0.0, pct)) / 100.0 * 360.0);
                if (sweep > 1f)
                {
                    g.DrawArc(arcPen, ringX, ringY, ringSize, ringSize, -90f, sweep);
                }
            }

            string topText;
            string botText;
            if (commitCrit)
            {
                topText = string.Format("{0:0}%", pct);
                botText = "CMT";
            }
            else if (_config.DisplayFormat == CompactDisplayFormat.UsedGB && _snapshot != null)
            {
                topText = string.Format("{0:0.0}G", _snapshot.UsedPhysicalGB);
                botText = "RAM";
            }
            else if (_config.DisplayFormat == CompactDisplayFormat.Both && _snapshot != null)
            {
                topText = string.Format("{0:0}%", _snapshot.PhysicalPercent);
                botText = string.Format("{0:0.0}G", _snapshot.UsedPhysicalGB);
            }
            else
            {
                topText = string.Format("{0:0}%", pct);
                botText = "RAM";
            }

            Color textSub = _taskbarDark ? Color.FromArgb(190, 235, 240, 248) : Color.FromArgb(175, 30, 41, 59);
            float textX = ringX + ringSize + ScaleFloat(5f, scale);
            float textW = w - textX - ScaleFloat(4f, scale);
            RectangleF topRect = new RectangleF(textX, ScaleFloat(1f, scale), textW, h * 0.54f);
            RectangleF botRect = new RectangleF(textX, h * 0.50f, textW, h * 0.45f);

            using (Font topFont = Typography.CreateNumFont(8.8f, true))
            using (Font botFont = Typography.CreateNumFont(6.6f, false))
            using (SolidBrush halo = new SolidBrush(_taskbarDark ? Color.FromArgb(80, 0, 0, 0) : Color.FromArgb(110, 255, 255, 255)))
            using (SolidBrush tb1 = new SolidBrush(commitCrit ? accent : textMain))
            using (SolidBrush tb2 = new SolidBrush(textSub))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(topText, topFont, halo, new RectangleF(topRect.X, topRect.Y + 0.6f, topRect.Width, topRect.Height), sf);
                g.DrawString(topText, topFont, tb1, topRect, sf);
                g.DrawString(botText, botFont, tb2, botRect, sf);
            }
        }

        private void DrawBentoTaskbar(Graphics g, int w, int h, float scale, double pct, bool commitCrit, Color accent, Color textMain, Color textSub)
        {
            if (commitCrit || _isHovered)
            {
                Color fill = commitCrit
                    ? (_taskbarDark ? Color.FromArgb(80, 220, 38, 38) : Color.FromArgb(42, 220, 38, 38))
                    : (_taskbarDark ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(130, 255, 255, 255));
                using (SolidBrush b = new SolidBrush(fill))
                {
                    FillRoundedRect(g, b, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), ScaleFloat(6f, scale));
                }
            }

            // 4 compact vertical micro-bars on the right
            float barW = ScaleFloat(2.6f, scale);
            float barGap = ScaleFloat(2.0f, scale);
            float barsTotalW = barW * 4 + barGap * 3;
            float barsX = w - barsTotalW - ScaleFloat(6f, scale);
            float maxBarH = ScaleFloat(15f, scale);
            float barBaseY = (h + maxBarH) / 2f;

            double[] vals = new double[4];
            for (int i = 0; i < 4; i++)
            {
                int srcIdx = _miniBars.Count - 4 + i;
                vals[i] = srcIdx >= 0 ? _miniBars[srcIdx] : pct;
            }
            vals[3] = pct;

            Color dimBar = _taskbarDark ? Color.FromArgb(85, 255, 255, 255) : Color.FromArgb(72, 15, 23, 42);
            for (int i = 0; i < 4; i++)
            {
                float bh = Math.Max(ScaleFloat(3.0f, scale), (float)(Math.Min(100.0, Math.Max(0.0, vals[i])) / 100.0 * maxBarH));
                float bx = barsX + i * (barW + barGap);
                float by = barBaseY - bh;
                using (SolidBrush bb = new SolidBrush(i == 3 ? accent : dimBar))
                {
                    FillRoundedRect(g, bb, new RectangleF(bx, by, barW, bh), ScaleFloat(1.3f, scale));
                }
            }

            string topText;
            string botText;
            if (commitCrit)
            {
                topText = string.Format("{0:0}%", pct);
                botText = "CMT";
            }
            else if (_config.DisplayFormat == CompactDisplayFormat.UsedGB && _snapshot != null)
            {
                topText = string.Format("{0:0.0}G", _snapshot.UsedPhysicalGB);
                botText = "RAM";
            }
            else if (_config.DisplayFormat == CompactDisplayFormat.Both && _snapshot != null)
            {
                topText = string.Format("{0:0}%", _snapshot.PhysicalPercent);
                botText = string.Format("{0:0.0}G", _snapshot.UsedPhysicalGB);
            }
            else
            {
                topText = string.Format("{0:0}%", pct);
                botText = "RAM";
            }

            float textRight = barsX - ScaleFloat(5f, scale);
            RectangleF topRect = new RectangleF(ScaleFloat(3f, scale), ScaleFloat(1f, scale), textRight - ScaleFloat(3f, scale), h * 0.54f);
            RectangleF botRect = new RectangleF(ScaleFloat(3f, scale), h * 0.50f, textRight - ScaleFloat(3f, scale), h * 0.45f);

            using (Font topFont = Typography.CreateNumFont(8.8f, true))
            using (Font botFont = Typography.CreateNumFont(6.6f, false))
            using (SolidBrush halo = new SolidBrush(_taskbarDark ? Color.FromArgb(80, 0, 0, 0) : Color.FromArgb(110, 255, 255, 255)))
            using (SolidBrush tb1 = new SolidBrush(commitCrit ? accent : textMain))
            using (SolidBrush tb2 = new SolidBrush(textSub))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Far;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(topText, topFont, halo, new RectangleF(topRect.X, topRect.Y + 0.6f, topRect.Width, topRect.Height), sf);
                g.DrawString(topText, topFont, tb1, topRect, sf);
                g.DrawString(botText, botFont, tb2, botRect, sf);
            }
        }

        private void DrawSwissTaskbar(Graphics g, int w, int h, float scale, double pct, bool commitCrit, Color accent, Color textMain)
        {
            Color bg = _taskbarDark
                ? Color.FromArgb(_isHovered ? 235 : 200, 18, 18, 20)
                : Color.FromArgb(_isHovered ? 238 : 208, 245, 245, 242);
            Color border = commitCrit
                ? accent
                : (_taskbarDark ? Color.FromArgb(72, 255, 255, 255) : Color.FromArgb(72, 17, 17, 19));

            using (SolidBrush b = new SolidBrush(bg))
            using (Pen p = new Pen(border, 1f))
            {
                FillRoundedRect(g, b, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), ScaleFloat(4f, scale));
                DrawRoundedRect(g, p, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), ScaleFloat(4f, scale));
            }

            // Compact top text + bottom 8-segment LED bar inside unified 68x30 footprint
            float padX = ScaleFloat(4.5f, scale);
            float innerW = w - padX * 2f;
            bool isBoth = !commitCrit && _config.DisplayFormat == CompactDisplayFormat.Both;
            string leftLbl = commitCrit ? "CMT" : "RAM";
            string rightVal;
            if (commitCrit) rightVal = string.Format("{0:0}%", pct);
            else if (_config.DisplayFormat == CompactDisplayFormat.UsedGB && _snapshot != null) rightVal = string.Format("{0:0.0}G", _snapshot.UsedPhysicalGB);
            else if (isBoth && _snapshot != null) rightVal = string.Format("{0:0}%/{1:0.0}G", _snapshot.PhysicalPercent, _snapshot.UsedPhysicalGB);
            else rightVal = string.Format("{0:0}%", pct);

            float lblPt = isBoth ? 7.4f : 7.8f;
            float valPt = isBoth ? 8.2f : 9.4f;

            Color subCol = _taskbarDark ? Color.FromArgb(205, 244, 244, 245) : Color.FromArgb(195, 17, 17, 19);
            RectangleF topRect = new RectangleF(padX, ScaleFloat(1.5f, scale), innerW, h * 0.62f);
            RectangleF lblRect = new RectangleF(padX, topRect.Y + ScaleFloat(0.8f, scale), innerW, topRect.Height);
            using (Font fLbl = Typography.CreateMonoFont(lblPt, false))
            using (Font fVal = Typography.CreateMonoFont(valPt, true))
            using (SolidBrush bLbl = new SolidBrush(commitCrit ? accent : subCol))
            using (SolidBrush bVal = new SolidBrush(commitCrit ? accent : textMain))
            using (StringFormat sfL = new StringFormat(StringFormat.GenericTypographic))
            using (StringFormat sfR = new StringFormat(StringFormat.GenericTypographic))
            {
                sfL.Alignment = StringAlignment.Near;
                sfL.LineAlignment = StringAlignment.Center;
                sfL.FormatFlags |= StringFormatFlags.NoWrap;
                sfR.Alignment = StringAlignment.Far;
                sfR.LineAlignment = StringAlignment.Center;
                sfR.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(leftLbl, fLbl, bLbl, lblRect, sfL);
                g.DrawString(rightVal, fVal, bVal, topRect, sfR);
            }

            int segCount = 8;
            int activeSegs = (int)Math.Round(Math.Min(100.0, Math.Max(0.0, pct)) / 100.0 * segCount);
            float segGap = ScaleFloat(1.8f, scale);
            float segW = (innerW - segGap * (segCount - 1)) / segCount;
            float segH = ScaleFloat(3.8f, scale);
            float segY = h - segH - ScaleFloat(3.8f, scale);

            Color emptyCol = _taskbarDark ? Color.FromArgb(55, 255, 255, 255) : Color.FromArgb(42, 17, 17, 19);
            Color warnCol = _taskbarDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);
            Color critCol = _taskbarDark ? Color.FromArgb(248, 113, 113) : Color.FromArgb(220, 38, 38);

            for (int i = 0; i < segCount; i++)
            {
                Color c = emptyCol;
                if (i < activeSegs)
                {
                    if (i >= 6) c = critCol;
                    else if (i >= 5) c = warnCol;
                    else c = accent;
                }
                using (SolidBrush sb = new SolidBrush(c))
                {
                    g.FillRectangle(sb, padX + i * (segW + segGap), segY, segW, segH);
                }
            }
        }

        private bool IsFullscreenAppActive(Rectangle primaryBounds, IntPtr trayHwnd)
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == trayHwnd || (IsHandleCreated && fg == Handle) ||
                !NativeMethods.IsWindowVisible(fg) || NativeMethods.IsIconic(fg))
            {
                return false;
            }

            string cls = NativeMethods.GetWindowClassName(fg);
            if (cls == "ControlCenterWindow" || cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
                cls == "TopLevelWindowForOverflowXamlIsland" || cls == "NotifyIconOverflowWindow" || cls == "Windows.UI.Core.CoreWindow")
            {
                return false;
            }

            // GetWindowRect includes invisible resize borders. Only suppress the
            // widget for an actual screen-sized content area on the host monitor.
            NativeMethods.RECT client;
            NativeMethods.POINT origin = new NativeMethods.POINT(0, 0);
            if (!NativeMethods.GetClientRect(fg, out client) ||
                !NativeMethods.ClientToScreen(fg, ref origin)) return false;
            return IsFullscreenContent(primaryBounds, new Rectangle(origin.X, origin.Y, client.Width, client.Height));
        }

        internal static bool IsFullscreenContent(Rectangle monitor, Rectangle content)
        {
            const int tolerance = 1;
            return Math.Abs(content.Left - monitor.Left) <= tolerance &&
                Math.Abs(content.Top - monitor.Top) <= tolerance &&
                Math.Abs(content.Right - monitor.Right) <= tolerance &&
                Math.Abs(content.Bottom - monitor.Bottom) <= tolerance;
        }

        private static int ScaleInt(int logicalPx, float scale)
        {
            return (int)Math.Round(logicalPx * scale);
        }

        private static float ScaleFloat(float logicalPx, float scale)
        {
            return logicalPx * scale;
        }

        private static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0.1f || rect.Width <= d || rect.Height <= d)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void FillRoundedRect(Graphics g, Brush brush, RectangleF rect, float radius)
        {
            using (GraphicsPath p = CreateRoundedPath(rect, radius))
            {
                g.FillPath(brush, p);
            }
        }

        private static void DrawRoundedRect(Graphics g, Pen pen, RectangleF rect, float radius)
        {
            using (GraphicsPath p = CreateRoundedPath(rect, radius))
            {
                g.DrawPath(pen, p);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!_isHovered)
            {
                _isHovered = true;
                UpdateTaskbarPosition(true);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_isHovered)
            {
                _isHovered = false;
                UpdateTaskbarPosition(true);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                if (_dragUnlocked || (ModifierKeys & Keys.Shift) == Keys.Shift)
                {
                    _isDragging = true;
                    _dragMoved = false;
                    _dragStartScreenX = Cursor.Position.X;
                    _dragStartOffsetX = _config.OffsetX;
                    if (_hosted != null) _hosted.Capture = true; else Capture = true;
                }
            }
            else if (e.Button == MouseButtons.Right && _menu != null)
            {
                _menu.Show(Cursor.Position);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging)
            {
                int dx = Cursor.Position.X - _dragStartScreenX;
                if (Math.Abs(dx) > 2) _dragMoved = true;
                int nextOffset = _dragStartOffsetX + dx;
                if (nextOffset < -1200) nextOffset = -1200;
                if (nextOffset > 1200) nextOffset = 1200;
                _config.OffsetX = nextOffset;
                UpdateTaskbarPosition(true);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                if (_isDragging)
                {
                    _isDragging = false;
                    if (_hosted != null) _hosted.Capture = false; else Capture = false;
                    if (_dragMoved)
                    {
                        if (!_config.Save())
                        {
                            // Do not leave an unsaved drag offset in the live config.
                            _config.OffsetX = _dragStartOffsetX;
                            UpdateTaskbarPosition(true);
                            if (OffsetSaveFailed != null) OffsetSaveFailed();
                        }
                        if (OffsetChanged != null) OffsetChanged();
                        return;
                    }
                    if (_dragUnlocked)
                    {
                        // In drag-unlocked mode, plain click without moving does not accidentally close the detail panel
                        return;
                    }
                }

                if (ToggleFlyoutRequested != null)
                {
                    ToggleFlyoutRequested();
                }
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (_isDragging && !(_hosted != null ? _hosted.Capture : Capture))
            {
                // Capture was lost (Alt+Tab, shell restart, etc.). Cancel the in-flight
                // drag instead of leaving a half-applied offset or a stuck drag state.
                _isDragging = false;
                _dragMoved = false;
                _config.OffsetX = _dragStartOffsetX;
                UpdateTaskbarPosition(true);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _zOrderTimer.Stop();
                _zOrderTimer.Dispose();
                if (_winEventHook != IntPtr.Zero)
                {
                    NativeMethods.UnhookWinEvent(_winEventHook);
                    _winEventHook = IntPtr.Zero;
                }
                ReleaseControl();
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
