using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace HogWatch
{
    public sealed class DetailFlyoutForm : Form
    {
        private readonly AppConfig _config;
        private ThemePalette _palette;

        private MemorySnapshot _snapshot;
        private IList<MemorySnapshot> _history = new List<MemorySnapshot>();
        private List<ProcessGroupInfo> _groups = new List<ProcessGroupInfo>();
        private string _expandedGroupName;
        private string _statusMessage = string.Empty;
        private DateTime _statusMessageUntil = DateTime.MinValue;

        private bool _cleaning;
        private bool _deepCleaning;

        internal void SetCleaning(bool running, bool deep)
        {
            _cleaning = running;
            _deepCleaning = deep;
            Invalidate();
        }

        private bool _isPinned;
        private bool _isAdjustingPosition;
        private bool _suppressDeactivate;
        private int _scrollOffset;
        private int _maxScroll;
        private int _listPageStep;
        private bool _listChangedSinceMouseDown;

        private Rectangle _btnLangRect;
        private Rectangle _btnSkinRect;
        private Rectangle _btnPinRect;
        private Rectangle _btnRefreshRect;
        private Rectangle _btnTaskMgrRect;
        private Rectangle _btnSettingsRect;
        private Rectangle _btnCloseRect;
        private Rectangle _btnSortRect;
        private Rectangle _btnTrimRect;
        private Rectangle _btnDeepTrimRect;
        private Rectangle _btnMoveRect;

        // Inline position bar hit rects (visible when _isAdjustingPosition is true)
        private Rectangle _btnNudgeLeftRect;
        private Rectangle _btnNudgeRightRect;
        private Rectangle _btnNudgeResetRect;
        private Rectangle _btnNudgeDoneRect;

        private Rectangle _listViewportRect;
        private readonly List<RowHitTarget> _rowHits = new List<RowHitTarget>();

        private Point _mousePos = new Point(-999, -999);
        private string _lastHoverKey = string.Empty;
        private readonly ToolTip _toolTip;

        public event Action OpenSettingsRequested;
        public event Action ManualRefreshRequested;
        internal event Action ExpansionChanged;
        internal string ExpandedGroup { get { return _expandedGroupName; } }
        public event Action CycleSkinRequested;
        public event Action ToggleLanguageRequested;
        public event Action GentleCleanRequested;
        public event Action DeepCleanRequested;
        public event Action<bool> DragModeChanged;
        public event Action<int> NudgeOffsetRequested;
        public event Action ResetOffsetRequested;

        private sealed class RowHitTarget
        {
            public Rectangle RowRect;
            public Rectangle KillBtnRect;
            public bool IsChild;
            public string GroupName;
            public List<ProcessIdentity> Targets;
        }

        public DetailFlyoutForm(AppConfig config)
        {
            _config = config;
            _palette = ThemePalette.Create(_config.Skin, ThemePalette.IsAppsThemeDark());

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            BackColor = _palette.Surface;
            Opacity = _palette.FlyoutOpacity;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 240;
            _toolTip.ReshowDelay = 120;
            _toolTip.AutoPopDelay = 5000;
            _toolTip.ShowAlways = true;
        }

        private bool IsChinese
        {
            get { return _config.Language == AppLanguage.ZhCN; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyFrameStyle();
        }

        private void ApplyFrameStyle()
        {
            if (!IsHandleCreated) return;
            bool smallCorners = _config.Skin == SkinStyle.Swiss;
            NativeMethods.ApplyWin11Frame(Handle, smallCorners, _palette.IsDark, _palette.WindowBorder);
        }

        public void RefreshAppearance()
        {
            bool dark = ThemePalette.IsAppsThemeDark();
            _palette = ThemePalette.Create(_config.Skin, dark);
            BackColor = _palette.Surface;
            Opacity = _palette.FlyoutOpacity;
            ApplyFrameStyle();
            Invalidate();
        }

        public void UpdateData(MemorySnapshot snap, IList<MemorySnapshot> history, List<ProcessGroupInfo> groups)
        {
            _snapshot = snap;
            _history = history ?? new List<MemorySnapshot>();
            if (groups != null)
            {
                _rowHits.Clear();
                if (MouseButtons == MouseButtons.Left) _listChangedSinceMouseDown = true;
                _groups = groups;
            }
            Invalidate();
        }

        public void NotifyOffsetUpdated()
        {
            if (Visible) Invalidate();
        }

        internal void ShowAtAnchor(Rectangle anchorScreenBounds, float dpiScale)
        {
            RefreshAppearance();
            PositionAtAnchor(anchorScreenBounds, dpiScale);
            ResetScrollToTop();
            _listChangedSinceMouseDown = false;
            Show();
            Activate();
            Invalidate();
        }

        internal void PositionAtAnchor(Rectangle anchor, float dpiScale)
        {
            Rectangle bounds = CalculateAnchoredBounds(anchor, Screen.FromRectangle(anchor).WorkingArea, dpiScale);
            if (Bounds != bounds) Bounds = bounds;
        }

        internal static Rectangle CalculateAnchoredBounds(Rectangle anchor, Rectangle workingArea, float dpiScale)
        {
            int margin = ScaleInt(10, dpiScale);
            int insetX = Math.Min(margin, Math.Max(0, (workingArea.Width - 1) / 2));
            int insetY = Math.Min(margin, Math.Max(0, (workingArea.Height - 1) / 2));
            int width = Math.Min(ScaleInt(436, dpiScale), Math.Max(1, workingArea.Width - 2 * insetX));
            int height = Math.Min(ScaleInt(768, dpiScale), Math.Max(1, workingArea.Height - 2 * insetY));

            int x = Math.Max(workingArea.Left + insetX, Math.Min(anchor.Right - width, workingArea.Right - width - insetX));
            int y = anchor.Top - height - margin;
            if (y < workingArea.Top + insetY)
            {
                int below = anchor.Bottom + margin;
                y = below <= workingArea.Bottom - height - insetY ? below : workingArea.Bottom - height - insetY;
            }
            y = Math.Max(workingArea.Top + insetY, Math.Min(y, workingArea.Bottom - height - insetY));
            return new Rectangle(x, y, width, height);
        }

        public void ShowTemporaryStatus(string message)
        {
            _statusMessage = message;
            _statusMessageUntil = DateTime.Now.AddSeconds(5);
            Invalidate();
        }

        private void SetAdjustingPosition(bool enabled)
        {
            if (_isAdjustingPosition == enabled) return;
            _isAdjustingPosition = enabled;
            if (DragModeChanged != null) DragModeChanged(enabled);
            ShowTemporaryStatus(enabled ? Strings.MsgMoveUnlocked : Strings.MsgMoveLocked);
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                _rowHits.Clear();
                _groups = new List<ProcessGroupInfo>();
            }
            if (!Visible && _isAdjustingPosition)
            {
                _isAdjustingPosition = false;
                if (DragModeChanged != null) DragModeChanged(false);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 should behave like Escape. The context reuses this form.
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!_isPinned && !_isAdjustingPosition && !_suppressDeactivate && Visible)
            {
                Hide();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (_isAdjustingPosition)
                {
                    SetAdjustingPosition(false);
                }
                else
                {
                    Hide();
                }
            }
            else if (e.KeyCode == Keys.F5)
            {
                if (ManualRefreshRequested != null) ManualRefreshRequested();
            }
            else if (e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown ||
                     e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
            {
                if (HandleListScrollKey(e.KeyCode)) e.Handled = true;
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.PageUp || key == Keys.PageDown || key == Keys.Home || key == Keys.End)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        private bool HandleListScrollKey(Keys key)
        {
            if (_maxScroll <= 0) return false;
            if (key == Keys.Home)
            {
                SetScrollOffset(0);
                return true;
            }
            if (key == Keys.End)
            {
                SetScrollOffset(_maxScroll);
                return true;
            }
            int step = _listPageStep > 0 ? _listPageStep : Math.Max(1, _listViewportRect.Height);
            if (key == Keys.PageUp)
            {
                SetScrollOffset(_scrollOffset - step);
                return true;
            }
            if (key == Keys.PageDown)
            {
                SetScrollOffset(_scrollOffset + step);
                return true;
            }
            return false;
        }

        private void SetScrollOffset(int offset)
        {
            if (offset < 0) offset = 0;
            if (offset > _maxScroll) offset = _maxScroll;
            if (offset == _scrollOffset) return;
            _listChangedSinceMouseDown = true;
            _scrollOffset = offset;
            _rowHits.Clear();
            if (_lastHoverKey.Length > 0)
            {
                _lastHoverKey = string.Empty;
                _toolTip.Hide(this);
            }
            Invalidate();
        }

        private void ResetScrollToTop()
        {
            _scrollOffset = 0;
            _rowHits.Clear();
            _lastHoverKey = string.Empty;
            _toolTip.Hide(this);
            Invalidate();
        }

        private string ComputeHoverKey(Point pt, out bool clickable)
        {
            clickable = true;
            if (_btnLangRect.Contains(pt)) return "btn:lang";
            if (_btnSkinRect.Contains(pt)) return "btn:skin";
            if (_btnPinRect.Contains(pt)) return "btn:pin";
            if (_btnRefreshRect.Contains(pt)) return "btn:refresh";
            if (_btnTaskMgrRect.Contains(pt)) return "btn:tm";
            if (_btnSettingsRect.Contains(pt)) return "btn:set";
            if (_btnCloseRect.Contains(pt)) return "btn:close";
            if (_btnSortRect.Contains(pt)) return "btn:sort";
            if (!_cleaning && _btnTrimRect.Contains(pt)) return "btn:trim";
            if (!_cleaning && _btnDeepTrimRect.Width > 0 && _btnDeepTrimRect.Contains(pt)) return "btn:deeptrim";
            if (_btnMoveRect.Width > 0 && _btnMoveRect.Contains(pt)) return "btn:move";

            if (_isAdjustingPosition)
            {
                if (_btnNudgeLeftRect.Contains(pt)) return "pos:left";
                if (_btnNudgeRightRect.Contains(pt)) return "pos:right";
                if (_btnNudgeResetRect.Contains(pt)) return "pos:reset";
                if (_btnNudgeDoneRect.Contains(pt)) return "pos:done";
            }

            if (_listViewportRect.Contains(pt))
            {
                for (int i = 0; i < _rowHits.Count; i++)
                {
                    RowHitTarget hit = _rowHits[i];
                    if (hit.KillBtnRect.Width > 0 && hit.KillBtnRect.Contains(pt))
                    {
                        return "kill:" + i;
                    }
                    if (hit.RowRect.Contains(pt))
                    {
                        return "row:" + i;
                    }
                }
            }

            clickable = false;
            return string.Empty;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mousePos = e.Location;
            bool clickable;
            string key = ComputeHoverKey(_mousePos, out clickable);
            Cursor = clickable ? Cursors.Hand : Cursors.Default;
            if (!string.Equals(key, _lastHoverKey, StringComparison.Ordinal))
            {
                _lastHoverKey = key;
                UpdateNativeTooltip(key);
                Invalidate();
            }
        }

        // Native ToolTip ONLY for non-header controls; header icons use our single instant dark pill (never both!)
        private void UpdateNativeTooltip(string key)
        {
            if (IsHeaderIconKey(key) || string.IsNullOrEmpty(key))
            {
                _toolTip.Hide(this);
                _toolTip.SetToolTip(this, string.Empty);
                return;
            }

            string tip = string.Empty;
            if (key == "btn:sort") tip = Strings.TipSort;
            else if (key == "btn:trim") tip = Strings.TipTrim;
            else if (key == "btn:deeptrim") tip = Strings.TipDeepTrim;
            else if (key == "btn:move") tip = Strings.TipMovePill;
            else if (key.StartsWith("kill:", StringComparison.Ordinal)) tip = Strings.TipKill;
            else if (key.StartsWith("row:", StringComparison.Ordinal)) tip = Strings.TipRowExpand;

            if (string.IsNullOrEmpty(tip))
            {
                _toolTip.Hide(this);
                _toolTip.SetToolTip(this, string.Empty);
            }
            else
            {
                _toolTip.SetToolTip(this, tip);
            }
        }

        private static bool IsHeaderIconKey(string key)
        {
            return key == "btn:lang" || key == "btn:skin" || key == "btn:pin" || key == "btn:refresh" ||
                   key == "btn:tm" || key == "btn:set" || key == "btn:close";
        }

        private string GetInstantHeaderTip(out Rectangle anchorRect)
        {
            anchorRect = Rectangle.Empty;
            if (_lastHoverKey == "btn:lang") { anchorRect = _btnLangRect; return Strings.TipLangToggle; }
            if (_lastHoverKey == "btn:skin") { anchorRect = _btnSkinRect; return Strings.TipSkin; }
            if (_lastHoverKey == "btn:pin") { anchorRect = _btnPinRect; return _isPinned ? Strings.TipUnpin : Strings.TipPin; }
            if (_lastHoverKey == "btn:refresh") { anchorRect = _btnRefreshRect; return Strings.TipRefresh; }
            if (_lastHoverKey == "btn:tm") { anchorRect = _btnTaskMgrRect; return Strings.TipTaskMgr; }
            if (_lastHoverKey == "btn:set") { anchorRect = _btnSettingsRect; return Strings.TipSettings; }
            if (_lastHoverKey == "btn:close") { anchorRect = _btnCloseRect; return Strings.TipClose; }
            return string.Empty;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _mousePos = new Point(-999, -999);
            if (_lastHoverKey.Length > 0)
            {
                _lastHoverKey = string.Empty;
                _toolTip.Hide(this);
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_maxScroll > 0)
            {
                _listChangedSinceMouseDown = true;
                int delta = e.Delta / 3;
                if (delta == 0 && e.Delta != 0) delta = e.Delta > 0 ? 1 : -1;
                SetScrollOffset(_scrollOffset - delta);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _listChangedSinceMouseDown = false;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || _listChangedSinceMouseDown) return;

            Point pt = e.Location;
            if (_btnCloseRect.Contains(pt))
            {
                Hide();
                return;
            }
            if (_btnLangRect.Contains(pt))
            {
                if (ToggleLanguageRequested != null) ToggleLanguageRequested();
                return;
            }
            if (_btnSkinRect.Contains(pt))
            {
                if (CycleSkinRequested != null) CycleSkinRequested();
                return;
            }
            if (_btnPinRect.Contains(pt))
            {
                _isPinned = !_isPinned;
                ShowTemporaryStatus(_isPinned ? Strings.MsgPinned : Strings.MsgUnpinned);
                return;
            }
            if (_btnRefreshRect.Contains(pt))
            {
                if (ManualRefreshRequested != null) ManualRefreshRequested();
                ShowTemporaryStatus(Strings.MsgRefreshed);
                return;
            }
            if (_btnTaskMgrRect.Contains(pt))
            {
                HogWatchContext.OpenTaskManager();
                return;
            }
            if (_btnSettingsRect.Contains(pt))
            {
                _suppressDeactivate = true;
                try
                {
                    if (OpenSettingsRequested != null) OpenSettingsRequested();
                }
                finally
                {
                    _suppressDeactivate = false;
                }
                return;
            }
            if (_btnMoveRect.Width > 0 && _btnMoveRect.Contains(pt))
            {
                SetAdjustingPosition(!_isAdjustingPosition);
                return;
            }

            if (_isAdjustingPosition)
            {
                if (_btnNudgeLeftRect.Contains(pt))
                {
                    if (NudgeOffsetRequested != null) NudgeOffsetRequested(-12);
                    return;
                }
                if (_btnNudgeRightRect.Contains(pt))
                {
                    if (NudgeOffsetRequested != null) NudgeOffsetRequested(12);
                    return;
                }
                if (_btnNudgeResetRect.Contains(pt))
                {
                    if (ResetOffsetRequested != null) ResetOffsetRequested();
                    return;
                }
                if (_btnNudgeDoneRect.Contains(pt))
                {
                    SetAdjustingPosition(false);
                    return;
                }
            }

            if (_btnSortRect.Contains(pt))
            {
                _config.SortByCommit = !_config.SortByCommit;
                if (!_config.Save()) ShowTemporaryStatus(Strings.MsgSettingsSaveFailed);
                ResetScrollToTop();
                _groups = new List<ProcessGroupInfo>();
                if (ManualRefreshRequested != null) ManualRefreshRequested();
                return;
            }
            if (_btnTrimRect.Contains(pt))
            {
                if (!_cleaning && GentleCleanRequested != null) GentleCleanRequested();
                return;
            }
            if (_btnDeepTrimRect.Width > 0 && _btnDeepTrimRect.Contains(pt))
            {
                if (!_cleaning && DeepCleanRequested != null) DeepCleanRequested();
                return;
            }

            if (_listViewportRect.Contains(pt))
            {
                for (int i = 0; i < _rowHits.Count; i++)
                {
                    RowHitTarget hit = _rowHits[i];
                    if (hit.KillBtnRect.Width > 0 && hit.KillBtnRect.Contains(pt))
                    {
                        HandleKillRequest(hit);
                        return;
                    }
                    if (!hit.IsChild && hit.RowRect.Contains(pt))
                    {
                        bool expanding = !string.Equals(_expandedGroupName, hit.GroupName, StringComparison.OrdinalIgnoreCase);
                        _expandedGroupName = expanding ? hit.GroupName : null;
                        int groupRowH;
                        int childRowH;
                        RefreshScrollMetrics(GetCurrentLayoutScale(), out groupRowH, out childRowH);
                        if (expanding) ScrollFirstChildIntoView(groupRowH, childRowH);
                        if (ExpansionChanged != null) ExpansionChanged();
                        _rowHits.Clear();
                        _lastHoverKey = string.Empty;
                        _toolTip.Hide(this);
                        Invalidate();
                        return;
                    }
                }
            }
        }

        private void HandleKillRequest(RowHitTarget hit)
        {
            if (hit.Targets == null || hit.Targets.Count == 0) return;
            _suppressDeactivate = true;
            try
            {
                // The paint pass captured these identities. Later refreshes and the
                // confirmation dialog cannot change the selected process instances.
                ProcessIdentity first = hit.Targets[0];
                string prompt = hit.IsChild
                    ? string.Format(Strings.ConfirmKillPidFmt, hit.GroupName, first.Pid)
                    : string.Format(Strings.ConfirmKillGroupFmt, hit.GroupName, hit.Targets.Count);
                DialogResult response = MessageBox.Show(this, prompt, Strings.ConfirmTitle,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (response != DialogResult.Yes) return;

                int ended = 0;
                string error = string.Empty;
                foreach (ProcessIdentity target in hit.Targets)
                {
                    if (MetricsSampler.TryEndProcess(target, out error)) ended++;
                }

                if (hit.IsChild)
                {
                    ShowTemporaryStatus(ended == 1 ? string.Format(Strings.MsgKilledPidFmt, hit.GroupName, first.Pid)
                        : string.Format(Strings.MsgKillFailedFmt, error));
                }
                else
                {
                    int skipped = hit.Targets.Count - ended;
                    ShowTemporaryStatus(skipped == 0 ? string.Format(Strings.MsgKilledGroupFmt, ended, hit.GroupName)
                        : string.Format(Strings.MsgKilledGroupPartialFmt, ended, hit.GroupName, skipped));
                }

                if (ManualRefreshRequested != null) ManualRefreshRequested();
            }
            finally
            {
                _suppressDeactivate = false;
            }
        }

        internal static float FitLayoutScale(int width, int height, float dpiScale)
        {
            return Math.Min(dpiScale, Math.Min(width / 436.0f, height / 540.0f));
        }

        private static int ScaleInt(int logicalPx, float scale)
        {
            return (int)Math.Round(logicalPx * scale);
        }

        private static float ScaleFloat(float logicalPx, float scale)
        {
            return logicalPx * scale;
        }

        private float GetCurrentLayoutScale()
        {
            float dpiScale = IsHandleCreated ? NativeMethods.GetScaleForWindow(Handle) : 1.0f;
            return FitLayoutScale(ClientSize.Width, ClientSize.Height, dpiScale);
        }

        private void RefreshScrollMetrics(float scale, out int groupRowH, out int childRowH)
        {
            bool swiss = _config.Skin == SkinStyle.Swiss;
            groupRowH = ScaleInt(swiss ? 30 : 34, scale);
            childRowH = ScaleInt(24, scale);
            int totalH = 0;
            for (int i = 0; i < _groups.Count; i++)
            {
                totalH += groupRowH;
                if (string.Equals(_expandedGroupName, _groups[i].Name, StringComparison.OrdinalIgnoreCase))
                {
                    totalH += _groups[i].Children.Count * childRowH;
                }
            }
            _maxScroll = Math.Max(0, totalH - _listViewportRect.Height);
            if (_scrollOffset < 0) _scrollOffset = 0;
            if (_scrollOffset > _maxScroll) _scrollOffset = _maxScroll;
        }

        private void ScrollFirstChildIntoView(int groupRowH, int childRowH)
        {
            // A different expanded group above this row may have just collapsed.
            int index = _groups.FindIndex(delegate(ProcessGroupInfo group)
            {
                return string.Equals(group.Name, _expandedGroupName, StringComparison.OrdinalIgnoreCase);
            });
            if (index < 0 || _listViewportRect.Height <= 0) return;
            int top = index * groupRowH;
            int bottom = top + groupRowH + childRowH;
            SetScrollOffset(Math.Max(bottom - _listViewportRect.Height, Math.Min(top, _scrollOffset)));
        }

        // Crisp Win32 ClearType subpixel rendering for all UI text <= 14pt (zero blur!)
        private static void DrawFluidText(Graphics g, string text, Font font, Rectangle rect, Color color, StringAlignment hAlign)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextFormatFlags flags = TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            if (hAlign == StringAlignment.Far) flags |= TextFormatFlags.Right;
            else if (hAlign == StringAlignment.Center) flags |= TextFormatFlags.HorizontalCenter;
            else flags |= TextFormatFlags.Left;

            TextRenderer.DrawText(g, text, font, rect, color, flags);
        }

        // Smooth vector anti-aliased rendering ONLY for oversized Hero numerals (>= 18pt)
        private static void DrawHeroDisplayText(Graphics g, string text, Font font, Rectangle rect, Color color, StringAlignment hAlign)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextRenderingHint prev = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            try
            {
                using (SolidBrush brush = new SolidBrush(color))
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                {
                    sf.Alignment = hAlign;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    g.DrawString(text, font, brush, new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), sf);
                }
            }
            finally
            {
                g.TextRenderingHint = prev;
            }
        }

        private static SizeF MeasureFluidText(Graphics g, string text, Font font)
        {
            Size sz = TextRenderer.MeasureText(g, text, font, new Size(1000, 200), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return new SizeF(sz.Width, sz.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 100 || h < 120) return;
            float dpiScale = IsHandleCreated ? NativeMethods.GetScaleForWindow(Handle) : 1.0f;
            float scale = FitLayoutScale(w, h, dpiScale);

            _btnMoveRect = Rectangle.Empty;
            _btnNudgeLeftRect = Rectangle.Empty;
            _btnNudgeRightRect = Rectangle.Empty;
            _btnNudgeResetRect = Rectangle.Empty;
            _btnNudgeDoneRect = Rectangle.Empty;

            using (SolidBrush bg = new SolidBrush(_palette.Surface))
            {
                g.FillRectangle(bg, ClientRectangle);
            }

            if (_config.Skin == SkinStyle.Swiss)
            {
                PaintSwissLayout(g, w, h, scale);
            }
            else if (_config.Skin == SkinStyle.Bento)
            {
                PaintBentoLayout(g, w, h, scale);
            }
            else
            {
                PaintFluentLayout(g, w, h, scale);
            }

            // Single crisp instant dark tooltip pill for hovered header icons
            PaintInstantHeaderTooltip(g, w, scale);
        }

        // =========================================================================
        // SKIN 1: FLUENT 2 (Win11 Glass · Dual Rings · Fluid Variable Typography)
        // =========================================================================
        private void PaintFluentLayout(Graphics g, int w, int h, float scale)
        {
            int pad = ScaleInt(16, scale);
            int innerW = w - pad * 2;
            int y = ScaleInt(14, scale);

            y = PaintVectorHeader(g, pad, y, innerW, scale, false);
            y += ScaleInt(12, scale);

            int gap = ScaleInt(10, scale);
            int halfW = (innerW - gap) / 2;
            int ringCardH = ScaleInt(92, scale);

            double physPct = _snapshot != null ? _snapshot.PhysicalPercent : 0;
            double cmtPct = _snapshot != null ? _snapshot.CommitPercent : 0;
            Color physCol = _palette.GetStatusColor(physPct, _config.WarnThreshold, _config.CriticalThreshold);
            Color cmtCol = _palette.GetCommitColor(cmtPct, _config.WarnThreshold, _config.CommitAlertThreshold);

            PaintRingCard(
                g, new Rectangle(pad, y, halfW, ringCardH), scale,
                physPct, "RAM", physCol,
                Strings.PhysicalRam,
                _snapshot != null ? string.Format("{0:0.0} / {1:0.0} GB", _snapshot.UsedPhysicalGB, _snapshot.TotalPhysicalGB) : "--",
                _snapshot != null ? string.Format(Strings.AvailableFmt, _snapshot.AvailablePhysicalGB) : "--");

            PaintRingCard(
                g, new Rectangle(pad + halfW + gap, y, innerW - halfW - gap, ringCardH), scale,
                cmtPct, "CMT", cmtCol,
                Strings.CommitRedline,
                _snapshot != null ? string.Format("{0:0.0} / {1:0.0} GB", _snapshot.CommitTotalGB, _snapshot.CommitLimitGB) : "--",
                _snapshot != null ? string.Format(Strings.HeadroomFmt, _snapshot.CommitFreeGB) : "--");

            y += ringCardH + ScaleInt(10, scale);

            int chartCardH = ScaleInt(90, scale);
            PaintSmoothChartCard(g, new Rectangle(pad, y, innerW, chartCardH), scale, physCol, cmtCol, false);
            y += chartCardH + ScaleInt(10, scale);

            int footerH = ScaleInt(46, scale);
            int statusH = ScaleInt(18, scale);
            int footerY = h - footerH;
            int posBarH = _isAdjustingPosition ? ScaleInt(36, scale) : 0;
            int posBarY = footerY - posBarH - (_isAdjustingPosition ? ScaleInt(6, scale) : 0);
            int statusY = (_isAdjustingPosition ? posBarY : footerY) - statusH - ScaleInt(4, scale);

            int procH = Math.Max(0, statusY - y - ScaleInt(6, scale));
            PaintModernProcessCard(g, new Rectangle(pad, y, innerW, procH), scale, true);

            PaintFooterStatusText(g, new Rectangle(pad, statusY, innerW, statusH), physCol);

            if (_isAdjustingPosition)
            {
                PaintInlinePositionBar(g, new Rectangle(pad, posBarY, innerW, posBarH), scale, physCol, false);
            }

            using (SolidBrush fb = new SolidBrush(_palette.FooterBg))
            using (Pen fp = new Pen(_palette.Border, 1f))
            {
                g.FillRectangle(fb, 0, footerY, w, footerH);
                g.DrawLine(fp, 0, footerY, w, footerY);
            }

            int btnH = ScaleInt(30, scale);
            int btnY = footerY + (footerH - btnH) / 2;
            int btnGap = ScaleInt(8, scale);
            int moveW = ScaleInt(92, scale);
            int cleanW = (innerW - moveW - btnGap * 2) / 2;
            int deepW = innerW - cleanW - moveW - btnGap * 2;

            _btnTrimRect = new Rectangle(pad, btnY, cleanW, btnH);
            _btnDeepTrimRect = new Rectangle(_btnTrimRect.Right + btnGap, btnY, deepW, btnH);
            _btnMoveRect = new Rectangle(_btnDeepTrimRect.Right + btnGap, btnY, moveW, btnH);

            DrawPillButton(g, _btnTrimRect, Strings.BtnTrim, physCol, Color.White, ScaleInt(8, scale), null);
            Color deepBg = Color.FromArgb(_palette.IsDark ? 44 : 24, physCol);
            Color deepBorder = Color.FromArgb(_palette.IsDark ? 140 : 120, physCol);
            DrawPillButton(g, _btnDeepTrimRect, Strings.BtnDeepTrim, deepBg, physCol, ScaleInt(8, scale), deepBorder);
            Color moveBg = _isAdjustingPosition ? Color.FromArgb(34, physCol) : _palette.CardBg;
            Color moveFg = _isAdjustingPosition ? physCol : _palette.TextPrimary;
            Color moveBorder = _isAdjustingPosition ? Color.FromArgb(120, physCol) : _palette.Border;
            DrawPillButton(g, _btnMoveRect, Strings.BtnMovePill, moveBg, moveFg, ScaleInt(8, scale), moveBorder);
        }

        private void PaintRingCard(Graphics g, Rectangle card, float scale, double pct, string centerSub, Color ringCol, string title, string mainVal, string subVal)
        {
            DrawSoftCard(g, card, ScaleInt(12, scale), true);

            int ringSize = ScaleInt(54, scale);
            int ringX = card.Left + ScaleInt(12, scale);
            int ringY = card.Top + (card.Height - ringSize) / 2;
            float stroke = ScaleFloat(5.0f, scale);

            using (Pen trackPen = new Pen(_palette.TrackBg, stroke))
            using (Pen arcPen = new Pen(ringCol, stroke))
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

            Rectangle centerTop = new Rectangle(ringX, ringY + ScaleInt(10, scale), ringSize, ScaleInt(22, scale));
            Rectangle centerBot = new Rectangle(ringX, ringY + ScaleInt(31, scale), ringSize, ScaleInt(14, scale));
            using (Font cf1 = Typography.CreateHeroNumFont(10.5f))
            using (Font cf2 = Typography.CreateNumFont(7.6f, false))
            {
                DrawFluidText(g, string.Format("{0:0}%", pct), cf1, centerTop, _palette.TextPrimary, StringAlignment.Center);
                DrawFluidText(g, centerSub, cf2, centerBot, _palette.TextSecondary, StringAlignment.Center);
            }

            int tx = ringX + ringSize + ScaleInt(11, scale);
            int tw = card.Right - tx - ScaleInt(8, scale);
            int ty = card.Top + ScaleInt(12, scale);
            using (Font fTitle = Typography.CreateUiFont(9.6f, true, IsChinese))
            using (Font fVal = Typography.CreateNumFont(9.4f, true))
            using (Font fSub = Typography.CreateUiFont(8.6f, false, IsChinese))
            {
                DrawFluidText(g, title, fTitle, new Rectangle(tx, ty, tw, ScaleInt(20, scale)), _palette.TextPrimary, StringAlignment.Near);
                DrawFluidText(g, mainVal, fVal, new Rectangle(tx, ty + ScaleInt(22, scale), tw, ScaleInt(20, scale)), _palette.TextPrimary, StringAlignment.Near);
                DrawFluidText(g, subVal, fSub, new Rectangle(tx, ty + ScaleInt(43, scale), tw, ScaleInt(18, scale)), _palette.TextSecondary, StringAlignment.Near);
            }
        }

        // =========================================================================
        // SKIN 2: BENTO (iStat Telemetry · Fluid Display Hero Numerals · Zero Dup)
        // =========================================================================
        private void PaintBentoLayout(Graphics g, int w, int h, float scale)
        {
            int pad = ScaleInt(16, scale);
            int innerW = w - pad * 2;
            int y = ScaleInt(14, scale);

            y = PaintVectorHeader(g, pad, y, innerW, scale, false);
            y += ScaleInt(12, scale);

            int gap = ScaleInt(10, scale);
            int halfW = (innerW - gap) / 2;
            int heroH = ScaleInt(116, scale);

            double physPct = _snapshot != null ? _snapshot.PhysicalPercent : 0;
            double cmtPct = _snapshot != null ? _snapshot.CommitPercent : 0;
            Color physCol = _palette.GetStatusColor(physPct, _config.WarnThreshold, _config.CriticalThreshold);
            Color cmtCol = _palette.GetCommitColor(cmtPct, _config.WarnThreshold, _config.CommitAlertThreshold);

            PaintBentoHeroTile(
                g, new Rectangle(pad, y, halfW, heroH), scale,
                Strings.PhysicalRam,
                _snapshot != null ? string.Format(Strings.AvailableFmt, _snapshot.AvailablePhysicalGB) : "--",
                physPct, physCol,
                _snapshot != null ? string.Format("{0:0.0} / {1:0.0} GB", _snapshot.UsedPhysicalGB, _snapshot.TotalPhysicalGB) : "--");

            PaintBentoHeroTile(
                g, new Rectangle(pad + halfW + gap, y, innerW - halfW - gap, heroH), scale,
                Strings.CommitShort,
                _snapshot != null ? string.Format(Strings.HeadroomFmt, _snapshot.CommitFreeGB) : "--",
                cmtPct, cmtCol,
                _snapshot != null ? string.Format("{0:0.0} / {1:0.0} GB", _snapshot.CommitTotalGB, _snapshot.CommitLimitGB) : "--");

            y += heroH + ScaleInt(10, scale);

            int chartH = ScaleInt(94, scale);
            PaintSmoothChartCard(g, new Rectangle(pad, y, innerW, chartH), scale, physCol, cmtCol, true);
            y += chartH + ScaleInt(10, scale);

            int footerH = ScaleInt(38, scale);
            int statusH = ScaleInt(18, scale);
            int footerY = h - pad - footerH;
            int posBarH = _isAdjustingPosition ? ScaleInt(36, scale) : 0;
            int posBarY = footerY - posBarH - (_isAdjustingPosition ? ScaleInt(6, scale) : 0);
            int statusY = (_isAdjustingPosition ? posBarY : footerY) - statusH - ScaleInt(4, scale);

            int procH = Math.Max(0, statusY - y - ScaleInt(8, scale));
            PaintModernProcessCard(g, new Rectangle(pad, y, innerW, procH), scale, false);

            PaintFooterStatusText(g, new Rectangle(pad, statusY, innerW, statusH), physCol);

            if (_isAdjustingPosition)
            {
                PaintInlinePositionBar(g, new Rectangle(pad, posBarY, innerW, posBarH), scale, physCol, false);
            }

            // Bento Footer: Gentle Clean + Deep Clean + Move Icon
            int btnGap = ScaleInt(8, scale);
            int moveW = ScaleInt(92, scale);
            int cleanW = (innerW - moveW - btnGap * 2) / 2;
            int deepW = innerW - cleanW - moveW - btnGap * 2;
            int bH = footerH - ScaleInt(2, scale);

            _btnTrimRect = new Rectangle(pad, footerY, cleanW, bH);
            _btnDeepTrimRect = new Rectangle(_btnTrimRect.Right + btnGap, footerY, deepW, bH);
            _btnMoveRect = new Rectangle(_btnDeepTrimRect.Right + btnGap, footerY, moveW, bH);

            DrawPillButton(g, _btnTrimRect, Strings.BtnTrim, physCol, Color.White, ScaleInt(10, scale), null);
            Color deepBg = Color.FromArgb(_palette.IsDark ? 44 : 24, physCol);
            Color deepBorder = Color.FromArgb(_palette.IsDark ? 140 : 120, physCol);
            DrawPillButton(g, _btnDeepTrimRect, Strings.BtnDeepTrim, deepBg, physCol, ScaleInt(10, scale), deepBorder);
            Color moveBg = _isAdjustingPosition ? Color.FromArgb(34, physCol) : _palette.CardBg;
            Color moveFg = _isAdjustingPosition ? physCol : _palette.TextPrimary;
            Color moveBorder = _isAdjustingPosition ? Color.FromArgb(120, physCol) : _palette.Border;
            DrawPillButton(g, _btnMoveRect, Strings.BtnMovePill, moveBg, moveFg, ScaleInt(10, scale), moveBorder);
        }

        private void PaintBentoHeroTile(Graphics g, Rectangle card, float scale, string title, string topRight, double pct, Color accent, string bottomText)
        {
            DrawSoftCard(g, card, ScaleInt(14, scale), false);

            int px = card.Left + ScaleInt(13, scale);
            int pw = card.Width - ScaleInt(26, scale);
            int curY = card.Top + ScaleInt(10, scale);

            using (Font fTop = Typography.CreateUiFont(9.0f, false, IsChinese))
            using (Font fTopR = Typography.CreateUiFont(8.8f, true, IsChinese))
            {
                Rectangle rTop = new Rectangle(px, curY, pw, ScaleInt(18, scale));
                DrawFluidText(g, title, fTop, rTop, _palette.TextSecondary, StringAlignment.Near);
                DrawFluidText(g, topRight, fTopR, rTop, accent, StringAlignment.Far);
            }

            curY += ScaleInt(18, scale);
            using (Font fBig = Typography.CreateHeroNumFont(24.0f))
            using (Font fPct = Typography.CreateNumFont(11.5f, false))
            {
                string numStr = string.Format("{0:0}", pct);
                SizeF numSz;
                using (StringFormat msf = new StringFormat(StringFormat.GenericTypographic))
                {
                    numSz = g.MeasureString(numStr, fBig, 400, msf);
                }
                DrawHeroDisplayText(g, numStr, fBig, new Rectangle(px, curY, (int)Math.Ceiling(numSz.Width) + ScaleInt(6, scale), ScaleInt(40, scale)), _palette.TextPrimary, StringAlignment.Near);
                DrawFluidText(g, "%", fPct, new Rectangle(px + (int)Math.Ceiling(numSz.Width) + ScaleInt(3, scale), curY + ScaleInt(14, scale), ScaleInt(22, scale), ScaleInt(20, scale)), _palette.TextSecondary, StringAlignment.Near);
            }

            int barY = card.Bottom - ScaleInt(34, scale);
            int barH = ScaleInt(5, scale);
            using (SolidBrush tb = new SolidBrush(_palette.TrackBg))
            {
                FillRoundedRect(g, tb, new Rectangle(px, barY, pw, barH), ScaleInt(3, scale));
            }
            int fw = (int)Math.Round(pw * Math.Min(100.0, Math.Max(0.0, pct)) / 100.0);
            if (fw > 2)
            {
                using (SolidBrush fb = new SolidBrush(accent))
                {
                    FillRoundedRect(g, fb, new Rectangle(px, barY, fw, barH), ScaleInt(3, scale));
                }
            }

            using (Font fSub = Typography.CreateNumFont(8.8f, false))
            {
                DrawFluidText(g, bottomText, fSub, new Rectangle(px, barY + ScaleInt(9, scale), pw, ScaleInt(18, scale)), _palette.TextSecondary, StringAlignment.Near);
            }
        }

        // =========================================================================
        // SKIN 4: SWISS INDUSTRIAL (Cascadia Mono Hero · 20-Seg LED Matrix)
        // =========================================================================
        private void PaintSwissLayout(Graphics g, int w, int h, float scale)
        {
            int pad = ScaleInt(15, scale);
            int innerW = w - pad * 2;
            int y = ScaleInt(12, scale);

            y = PaintVectorHeader(g, pad, y, innerW, scale, true);
            y += ScaleInt(8, scale);

            using (Pen div = new Pen(_palette.Border, 1f))
            {
                g.DrawLine(div, 0, y, w, y);
            }
            y += ScaleInt(12, scale);

            double physPct = _snapshot != null ? _snapshot.PhysicalPercent : 0;
            double cmtPct = _snapshot != null ? _snapshot.CommitPercent : 0;
            Color physCol = _palette.GetStatusColor(physPct, _config.WarnThreshold, _config.CriticalThreshold);
            Color cmtCol = _palette.GetCommitColor(cmtPct, _config.WarnThreshold, _config.CommitAlertThreshold);

            using (Font fTiny = IsChinese ? Typography.CreateUiFont(8.0f, true, true) : Typography.CreateMonoFont(8.2f, true))
            using (Font fHero = Typography.CreateMonoFont(23.0f, true))
            using (Font fSubHero = Typography.CreateMonoFont(16.5f, true))
            using (Font fMeta = IsChinese ? Typography.CreateUiFont(8.2f, false, true) : Typography.CreateMonoFont(8.4f, false))
            {
                Rectangle leftTop = new Rectangle(pad, y, innerW / 2, ScaleInt(16, scale));
                Rectangle rightTop = new Rectangle(pad + innerW / 2, y, innerW / 2, ScaleInt(16, scale));
                DrawFluidText(g, Strings.SwissRamHeader, fTiny, leftTop, _palette.TextSecondary, StringAlignment.Near);
                DrawFluidText(g, Strings.SwissCommitHeader, fTiny, rightTop, _palette.TextSecondary, StringAlignment.Far);

                y += ScaleInt(15, scale);
                DrawHeroDisplayText(g, string.Format("{0:0}%", physPct), fHero, new Rectangle(pad, y, innerW / 2, ScaleInt(38, scale)), _palette.TextPrimary, StringAlignment.Near);
                DrawHeroDisplayText(g, string.Format("{0:0}%", cmtPct), fSubHero, new Rectangle(pad + innerW / 2, y + ScaleInt(6, scale), innerW / 2, ScaleInt(30, scale)), cmtCol, StringAlignment.Far);

                y += ScaleInt(36, scale);
                string ramSub = _snapshot != null ? string.Format("{0:0.0} / {1:0.0} GB", _snapshot.UsedPhysicalGB, _snapshot.TotalPhysicalGB) : "--";
                string cmtSub = _snapshot != null ? string.Format(Strings.HeadroomFmt, _snapshot.CommitFreeGB) : "--";
                DrawFluidText(g, ramSub, fMeta, new Rectangle(pad, y, innerW / 2, ScaleInt(16, scale)), _palette.TextSecondary, StringAlignment.Near);
                DrawFluidText(g, cmtSub, fMeta, new Rectangle(pad + innerW / 2, y, innerW / 2, ScaleInt(16, scale)), _palette.TextSecondary, StringAlignment.Far);
            }

            y += ScaleInt(20, scale);

            PaintSwissMatrixRow(g, pad, y, innerW, scale, Strings.SwissRamMatrix, _snapshot != null ? string.Format(Strings.AvailableFmt, _snapshot.AvailablePhysicalGB) : "--", physPct, physCol);
            y += ScaleInt(30, scale);
            PaintSwissMatrixRow(g, pad, y, innerW, scale, Strings.SwissCommitRedline, _snapshot != null ? string.Format("{0:0.0}/{1:0.0}G", _snapshot.CommitTotalGB, _snapshot.CommitLimitGB) : "--", cmtPct, cmtCol);
            y += ScaleInt(32, scale);

            int oscH = ScaleInt(68, scale);
            Rectangle oscBand = new Rectangle(0, y, w, oscH);
            using (Pen div = new Pen(_palette.Border, 1f))
            {
                g.DrawLine(div, 0, oscBand.Top, w, oscBand.Top);
                g.DrawLine(div, 0, oscBand.Bottom, w, oscBand.Bottom);
            }

            int dotStep = ScaleInt(10, scale);
            Color dotCol = _palette.IsDark ? Color.FromArgb(32, 255, 255, 255) : Color.FromArgb(38, 24, 24, 27);
            using (SolidBrush db = new SolidBrush(dotCol))
            {
                for (int dx = pad; dx < w - pad; dx += dotStep)
                {
                    for (int dy = oscBand.Top + ScaleInt(18, scale); dy < oscBand.Bottom - ScaleInt(4, scale); dy += dotStep)
                    {
                        g.FillRectangle(db, dx, dy, 1.5f, 1.5f);
                    }
                }
            }

            using (Font fTiny = IsChinese ? Typography.CreateUiFont(7.8f, false, true) : Typography.CreateMonoFont(7.4f, false))
            {
                Rectangle oh = new Rectangle(pad, oscBand.Top + ScaleInt(4, scale), innerW, ScaleInt(14, scale));
                DrawFluidText(g, Strings.SwissTelemetry, fTiny, oh, _palette.TextSecondary, StringAlignment.Near);
                double cpu = _snapshot != null ? _snapshot.CpuPercent : 0;
                uint pc = _snapshot != null ? _snapshot.ProcessCount : 0;
                DrawFluidText(g, string.Format(Strings.SwissProcMetaFmt, cpu, pc), fTiny, oh, _palette.TextSecondary, StringAlignment.Far);
            }

            Rectangle plot = new Rectangle(pad, oscBand.Top + ScaleInt(20, scale), innerW, oscH - ScaleInt(26, scale));
            DrawSparklineSeries(g, plot, physCol, cmtCol, false, scale);

            y = oscBand.Bottom + ScaleInt(8, scale);

            int footerH = ScaleInt(44, scale);
            int statusH = ScaleInt(18, scale);
            int footerY = h - footerH;
            int posBarH = _isAdjustingPosition ? ScaleInt(34, scale) : 0;
            int posBarY = footerY - posBarH - (_isAdjustingPosition ? ScaleInt(6, scale) : 0);
            int statusY = (_isAdjustingPosition ? posBarY : footerY) - statusH - ScaleInt(4, scale);

            int procH = Math.Max(0, statusY - y - ScaleInt(6, scale));
            PaintSwissProcessTable(g, new Rectangle(pad, y, innerW, procH), scale);

            PaintFooterStatusText(g, new Rectangle(pad, statusY, innerW, statusH), physCol);

            if (_isAdjustingPosition)
            {
                PaintInlinePositionBar(g, new Rectangle(pad, posBarY, innerW, posBarH), scale, physCol, true);
            }

            using (Pen div = new Pen(_palette.Border, 1f))
            {
                g.DrawLine(div, 0, footerY, w, footerY);
            }

            int btnH = ScaleInt(28, scale);
            int btnY = footerY + (footerH - btnH) / 2;
            int btnGap = ScaleInt(8, scale);
            int moveW = ScaleInt(92, scale);
            int cleanW = (innerW - moveW - btnGap * 2) / 2;
            int deepW = innerW - cleanW - moveW - btnGap * 2;

            _btnTrimRect = new Rectangle(pad, btnY, cleanW, btnH);
            _btnDeepTrimRect = new Rectangle(_btnTrimRect.Right + btnGap, btnY, deepW, btnH);
            _btnMoveRect = new Rectangle(_btnDeepTrimRect.Right + btnGap, btnY, moveW, btnH);

            Color swissBtnBg = _palette.IsDark ? Color.FromArgb(244, 244, 245) : Color.FromArgb(17, 17, 19);
            Color swissBtnFg = _palette.IsDark ? Color.FromArgb(17, 17, 19) : Color.White;
            DrawPillButton(g, _btnTrimRect, Strings.BtnTrim, swissBtnBg, swissBtnFg, ScaleInt(4, scale), null);
            Color swissDeepBg = _palette.IsDark ? Color.FromArgb(36, 36, 41) : Color.FromArgb(234, 234, 229);
            Color swissDeepFg = _palette.TextPrimary;
            Color swissDeepBorder = _palette.IsDark ? Color.FromArgb(161, 161, 170) : Color.FromArgb(24, 24, 27);
            DrawPillButton(g, _btnDeepTrimRect, Strings.BtnDeepTrim, swissDeepBg, swissDeepFg, ScaleInt(4, scale), swissDeepBorder);
            Color moveBg = _isAdjustingPosition ? Color.FromArgb(38, physCol) : _palette.TrackBg;
            Color moveFg = _isAdjustingPosition ? physCol : _palette.TextPrimary;
            Color moveBorder = _isAdjustingPosition ? physCol : _palette.Border;
            DrawPillButton(g, _btnMoveRect, Strings.BtnMovePill, moveBg, moveFg, ScaleInt(4, scale), moveBorder);
        }

        private void PaintInlinePositionBar(Graphics g, Rectangle bar, float scale, Color accent, bool swiss)
        {
            int rad = ScaleInt(swiss ? 4 : 9, scale);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(_palette.IsDark ? 28 : 20, accent)))
            using (Pen bp = new Pen(Color.FromArgb(95, accent), 1f))
            {
                FillRoundedRect(g, bg, bar, rad);
                DrawRoundedRect(g, bp, bar, rad);
            }

            int btnH = ScaleInt(22, scale);
            int by = bar.Top + (bar.Height - btnH) / 2;
            int doneW = ScaleInt(44, scale);
            int resetW = ScaleInt(44, scale);
            int arrowW = ScaleInt(24, scale);
            int offsetW = ScaleInt(46, scale);
            int gap = ScaleInt(4, scale);

            _btnNudgeDoneRect = new Rectangle(bar.Right - ScaleInt(6, scale) - doneW, by, doneW, btnH);
            _btnNudgeResetRect = new Rectangle(_btnNudgeDoneRect.Left - gap - resetW, by, resetW, btnH);
            _btnNudgeRightRect = new Rectangle(_btnNudgeResetRect.Left - gap - arrowW, by, arrowW, btnH);
            Rectangle offRect = new Rectangle(_btnNudgeRightRect.Left - offsetW, bar.Top, offsetW, bar.Height);
            _btnNudgeLeftRect = new Rectangle(offRect.Left - arrowW, by, arrowW, btnH);

            Rectangle hintRect = new Rectangle(bar.Left + ScaleInt(8, scale), bar.Top, _btnNudgeLeftRect.Left - bar.Left - ScaleInt(12, scale), bar.Height);
            using (Font fHint = Typography.CreateUiFont(7.6f, false, IsChinese))
            using (Font fNum = Typography.CreateNumFont(7.6f, true))
            {
                DrawFluidText(g, Strings.MoveBarHint, fHint, hintRect, _palette.TextPrimary, StringAlignment.Near);
                DrawFluidText(g, string.Format("{0}px", _config.OffsetX), fNum, offRect, accent, StringAlignment.Center);
            }

            int smRad = ScaleInt(swiss ? 3 : 6, scale);
            DrawPillButton(g, _btnNudgeLeftRect, "←", _palette.CardBg, _palette.TextPrimary, smRad);
            DrawPillButton(g, _btnNudgeRightRect, "→", _palette.CardBg, _palette.TextPrimary, smRad);
            DrawPillButton(g, _btnNudgeResetRect, Strings.BtnResetPos, _palette.CardBg, _palette.TextSecondary, smRad);
            DrawPillButton(g, _btnNudgeDoneRect, Strings.BtnMoveDone, accent, Color.White, smRad);
        }

        private void PaintSwissMatrixRow(Graphics g, int x, int y, int w, float scale, string leftLbl, string rightLbl, double pct, Color accent)
        {
            using (Font f = IsChinese ? Typography.CreateUiFont(7.8f, false, true) : Typography.CreateMonoFont(7.2f, false))
            {
                Rectangle r = new Rectangle(x, y, w, ScaleInt(14, scale));
                DrawFluidText(g, leftLbl, f, r, _palette.TextSecondary, StringAlignment.Near);
                DrawFluidText(g, rightLbl, f, r, _palette.TextSecondary, StringAlignment.Far);
            }

            int segs = 20;
            int active = (int)Math.Round(Math.Min(100.0, Math.Max(0.0, pct)) / 100.0 * segs);
            float gap = ScaleFloat(3.0f, scale);
            float segW = (w - gap * (segs - 1)) / segs;
            float segH = ScaleFloat(10.5f, scale);
            float sy = y + ScaleFloat(15f, scale);

            for (int i = 0; i < segs; i++)
            {
                Color c = _palette.TrackBg;
                if (i < active)
                {
                    if (i >= 17) c = _palette.CritCrimson;
                    else if (i >= 15) c = _palette.WarnAmber;
                    else c = accent;
                }
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.FillRectangle(b, x + i * (segW + gap), sy, segW, segH);
                }
            }
        }

        // =========================================================================
        // SHARED COMPONENTS (Vector Icons · Single Instant Tip · Smooth Charts)
        // =========================================================================
        private int PaintVectorHeader(Graphics g, int x, int y, int w, float scale, bool swiss)
        {
            int headerH = ScaleInt(28, scale);
            double phys = _snapshot != null ? _snapshot.PhysicalPercent : 0;
            double cmt = _snapshot != null ? _snapshot.CommitPercent : 0;
            bool isCrit = phys >= _config.CriticalThreshold || cmt >= _config.CommitAlertThreshold;
            bool isWarn = !isCrit && (phys >= _config.WarnThreshold || cmt >= _config.WarnThreshold);

            string badgeText = isCrit ? Strings.StatusCritical : (isWarn ? Strings.StatusElevated : Strings.StatusHealthy);
            Color badgeColor = isCrit ? _palette.CritCrimson : (isWarn ? _palette.WarnAmber : _palette.OkGreen);

            int cursorX = x;
            if (_config.Skin == SkinStyle.Bento)
            {
                int dot = ScaleInt(8, scale);
                using (SolidBrush db = new SolidBrush(badgeColor))
                {
                    g.FillEllipse(db, cursorX, y + (headerH - dot) / 2, dot, dot);
                }
                cursorX += dot + ScaleInt(8, scale);
            }

            string titleStr = swiss ? "HOGWATCH" : Strings.AppName;
            using (Font tf = swiss ? Typography.CreateMonoFont(10.2f, true) : Typography.CreateHeroNumFont(11.4f))
            {
                SizeF ts = MeasureFluidText(g, titleStr, tf);
                int tw = (int)Math.Ceiling(ts.Width) + ScaleInt(4, scale);
                DrawFluidText(g, titleStr, tf, new Rectangle(cursorX, y, tw, headerH), _palette.TextPrimary, StringAlignment.Near);
                cursorX += tw + ScaleInt(6, scale);
            }

            if (_config.Skin != SkinStyle.Bento)
            {
                using (Font bf = swiss ? Typography.CreateMonoFont(7.4f, true) : Typography.CreateUiFont(7.6f, true, IsChinese))
                {
                    SizeF bs = MeasureFluidText(g, badgeText, bf);
                    int bw = (int)Math.Ceiling(bs.Width) + ScaleInt(14, scale);
                    int bh = ScaleInt(19, scale);
                    Rectangle br = new Rectangle(cursorX, y + (headerH - bh) / 2, bw, bh);
                    if (swiss)
                    {
                        using (SolidBrush sb = new SolidBrush(badgeColor))
                        {
                            FillRoundedRect(g, sb, br, ScaleInt(3, scale));
                        }
                        DrawFluidText(g, badgeText, bf, br, Color.White, StringAlignment.Center);
                    }
                    else
                    {
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(28, badgeColor)))
                        {
                            FillRoundedRect(g, sb, br, ScaleInt(9, scale));
                        }
                        DrawFluidText(g, badgeText, bf, br, badgeColor, StringAlignment.Center);
                    }
                }
            }

            int btnSize = ScaleInt(26, scale);
            int gap = ScaleInt(3, scale);
            int right = x + w;
            int by = y + (headerH - btnSize) / 2;

            _btnCloseRect = new Rectangle(right - btnSize, by, btnSize, btnSize);
            _btnSettingsRect = new Rectangle(_btnCloseRect.Left - gap - btnSize, by, btnSize, btnSize);
            _btnTaskMgrRect = new Rectangle(_btnSettingsRect.Left - gap - btnSize, by, btnSize, btnSize);
            _btnRefreshRect = new Rectangle(_btnTaskMgrRect.Left - gap - btnSize, by, btnSize, btnSize);
            _btnPinRect = new Rectangle(_btnRefreshRect.Left - gap - btnSize, by, btnSize, btnSize);
            _btnSkinRect = new Rectangle(_btnPinRect.Left - gap - btnSize, by, btnSize, btnSize);
            int langW = ScaleInt(28, scale);
            _btnLangRect = new Rectangle(_btnSkinRect.Left - gap - langW, by, langW, btnSize);

            DrawLangToggleButton(g, _btnLangRect, scale);
            DrawGhostIconButton(g, _btnSkinRect, "skin", false, scale);
            DrawGhostIconButton(g, _btnPinRect, "pin", _isPinned, scale);
            DrawGhostIconButton(g, _btnRefreshRect, "refresh", false, scale);
            DrawGhostIconButton(g, _btnTaskMgrRect, "tm", false, scale);
            DrawGhostIconButton(g, _btnSettingsRect, "settings", false, scale);
            DrawGhostIconButton(g, _btnCloseRect, "close", false, scale);

            return y + headerH;
        }

        private void DrawLangToggleButton(Graphics g, Rectangle r, float scale)
        {
            bool hover = r.Contains(_mousePos);
            Color bg = hover
                ? (_palette.IsDark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(18, 15, 23, 42))
                : Color.Transparent;
            if (bg != Color.Transparent)
            {
                using (SolidBrush b = new SolidBrush(bg))
                {
                    FillRoundedRect(g, b, r, ScaleInt(6, scale));
                }
            }
            using (Pen bp = new Pen(_palette.Border, 1f))
            {
                DrawRoundedRect(g, bp, new Rectangle(r.X + 1, r.Y + 3, r.Width - 2, r.Height - 6), ScaleInt(5, scale));
            }
            Color fg = hover ? _palette.AccentBlue : _palette.TextSecondary;
            using (Font f = Typography.CreateUiFont(7.8f, true, !IsChinese))
            {
                DrawFluidText(g, Strings.LangToggleLabel, f, r, fg, StringAlignment.Center);
            }
        }

        private void DrawGhostIconButton(Graphics g, Rectangle r, string iconType, bool active, float scale)
        {
            bool hover = r.Contains(_mousePos);
            if (active || hover)
            {
                Color bg = active
                    ? Color.FromArgb(36, _palette.AccentBlue)
                    : (_palette.IsDark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(16, 15, 23, 42));
                using (SolidBrush b = new SolidBrush(bg))
                {
                    FillRoundedRect(g, b, r, ScaleInt(6, scale));
                }
            }

            Color strokeCol = active ? _palette.AccentBlue : (hover ? _palette.TextPrimary : _palette.TextSecondary);
            float cx = r.Left + r.Width / 2f;
            float cy = r.Top + r.Height / 2f;
            float s = ScaleFloat(5.5f, scale);

            using (Pen p = new Pen(strokeCol, ScaleFloat(1.5f, scale)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                if (iconType == "close")
                {
                    float d = s * 0.72f;
                    g.DrawLine(p, cx - d, cy - d, cx + d, cy + d);
                    g.DrawLine(p, cx + d, cy - d, cx - d, cy + d);
                }
                else if (iconType == "skin")
                {
                    float d = s * 0.78f;
                    g.DrawRectangle(p, cx - d, cy - d, d * 1.35f, d * 1.35f);
                    g.DrawRectangle(p, cx - d * 0.25f, cy - d * 0.25f, d * 1.35f, d * 1.35f);
                }
                else if (iconType == "pin")
                {
                    g.DrawLine(p, cx - s * 0.55f, cy - s * 0.75f, cx + s * 0.55f, cy - s * 0.75f);
                    g.DrawLine(p, cx, cy - s * 0.75f, cx, cy + s * 0.2f);
                    g.DrawLine(p, cx - s * 0.7f, cy + s * 0.2f, cx + s * 0.7f, cy + s * 0.2f);
                    g.DrawLine(p, cx, cy + s * 0.2f, cx, cy + s * 0.9f);
                }
                else if (iconType == "refresh")
                {
                    float d = s * 0.95f;
                    g.DrawArc(p, cx - d, cy - d, d * 2f, d * 2f, 35f, 285f);
                    g.DrawLine(p, cx + d * 0.65f, cy - d * 0.85f, cx + d * 0.95f, cy - d * 0.25f);
                }
                else if (iconType == "tm")
                {
                    float d = s * 0.95f;
                    g.DrawRectangle(p, cx - d, cy - d * 0.8f, d * 2f, d * 1.6f);
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - d * 0.65f, cy + d * 0.15f),
                        new PointF(cx - d * 0.2f, cy - d * 0.35f),
                        new PointF(cx + d * 0.15f, cy + d * 0.2f),
                        new PointF(cx + d * 0.65f, cy - d * 0.4f)
                    });
                }
                else if (iconType == "settings")
                {
                    float d = s * 0.9f;
                    g.DrawLine(p, cx - d, cy - d * 0.45f, cx + d, cy - d * 0.45f);
                    g.DrawLine(p, cx - d, cy + d * 0.45f, cx + d, cy + d * 0.45f);
                    using (SolidBrush sb = new SolidBrush(strokeCol))
                    {
                        float rDot = ScaleFloat(2.1f, scale);
                        g.FillEllipse(sb, cx - d * 0.35f - rDot, cy - d * 0.45f - rDot, rDot * 2f, rDot * 2f);
                        g.FillEllipse(sb, cx + d * 0.35f - rDot, cy + d * 0.45f - rDot, rDot * 2f, rDot * 2f);
                    }
                }
            }
        }

        private void PaintInstantHeaderTooltip(Graphics g, int formWidth, float scale)
        {
            Rectangle anchor;
            string text = GetInstantHeaderTip(out anchor);
            if (string.IsNullOrEmpty(text) || anchor.IsEmpty) return;

            using (Font f = Typography.CreateUiFont(8.6f, false, IsChinese))
            {
                SizeF sz = MeasureFluidText(g, text, f);
                int padX = ScaleInt(10, scale);
                int padY = ScaleInt(5, scale);
                int tipW = (int)Math.Ceiling(sz.Width) + padX * 2;
                int tipH = (int)Math.Ceiling(sz.Height) + padY * 2;

                int tipX = anchor.Left + (anchor.Width - tipW) / 2;
                int margin = ScaleInt(10, scale);
                if (tipX < margin) tipX = margin;
                if (tipX + tipW > formWidth - margin) tipX = formWidth - margin - tipW;
                int tipY = anchor.Bottom + ScaleInt(6, scale);

                Rectangle tipRect = new Rectangle(tipX, tipY, tipW, tipH);
                Color bg = _palette.IsDark ? Color.FromArgb(244, 15, 18, 25) : Color.FromArgb(245, 24, 30, 42);
                Color border = _palette.IsDark ? Color.FromArgb(75, 255, 255, 255) : Color.FromArgb(36, 0, 0, 0);

                using (SolidBrush sb = new SolidBrush(bg))
                using (Pen bp = new Pen(border, 1f))
                {
                    FillRoundedRect(g, sb, tipRect, ScaleInt(6, scale));
                    DrawRoundedRect(g, bp, tipRect, ScaleInt(6, scale));
                }
                DrawFluidText(g, text, f, tipRect, Color.White, StringAlignment.Center);
            }
        }

        private void PaintSmoothChartCard(Graphics g, Rectangle card, float scale, Color physCol, Color cmtCol, bool showAxisLabels)
        {
            DrawSoftCard(g, card, ScaleInt(showAxisLabels ? 14 : 12, scale), !showAxisLabels);

            int px = card.Left + ScaleInt(12, scale);
            int pw = card.Width - ScaleInt(24, scale);
            Rectangle head = new Rectangle(px, card.Top + ScaleInt(8, scale), pw, ScaleInt(16, scale));

            using (Font fL = Typography.CreateUiFont(9.2f, true, IsChinese))
            using (Font fR = Typography.CreateUiFont(8.4f, false, IsChinese))
            {
                DrawFluidText(g, Strings.TrendTitle, fL, head, _palette.TextPrimary, StringAlignment.Near);
                double cpu = _snapshot != null ? _snapshot.CpuPercent : 0;
                DrawFluidText(g, string.Format(Strings.TrendLegendFmt, cpu), fR, head, _palette.TextSecondary, StringAlignment.Far);
            }

            int axisReserve = showAxisLabels ? ScaleInt(16, scale) : ScaleInt(6, scale);
            Rectangle plot = new Rectangle(px, card.Top + ScaleInt(28, scale), pw, card.Height - ScaleInt(32, scale) - axisReserve);

            DrawSubtleGuide(g, plot, _config.WarnThreshold, Color.FromArgb(55, _palette.WarnAmber));
            DrawSubtleGuide(g, plot, _config.CriticalThreshold, Color.FromArgb(65, _palette.CritCrimson));

            DrawSparklineSeries(g, plot, physCol, cmtCol, true, scale);

            if (showAxisLabels)
            {
                Rectangle ax = new Rectangle(px, plot.Bottom + ScaleInt(2, scale), pw, ScaleInt(14, scale));
                using (Font af = Typography.CreateUiFont(7.2f, false, IsChinese))
                {
                    DrawFluidText(g, "-60s", af, ax, _palette.TextSecondary, StringAlignment.Near);
                    DrawFluidText(g, "-30s", af, ax, _palette.TextSecondary, StringAlignment.Center);
                    DrawFluidText(g, Strings.NowLabel, af, ax, _palette.TextSecondary, StringAlignment.Far);
                }
            }
        }

        private void DrawSubtleGuide(Graphics g, Rectangle plot, int pct, Color col)
        {
            float ly = plot.Bottom - (float)(pct / 100.0) * plot.Height;
            using (Pen p = new Pen(col, 1f))
            {
                p.DashStyle = DashStyle.Dot;
                g.DrawLine(p, plot.Left, ly, plot.Right, ly);
            }
        }

        internal static float SampleFraction(double timestamp, double newest)
        {
            return (float)Math.Max(0, Math.Min(1, 1 - (newest - timestamp) / MetricsSampler.TrendWindowMs));
        }

        private void DrawSparklineSeries(Graphics g, Rectangle plot, Color physCol, Color cmtCol, bool fillGradient, float scale)
        {
            if (_history == null || _history.Count < 2 || plot.Width < 10 || plot.Height < 10) return;

            int count = _history.Count;
            PointF[] physPts = new PointF[count];
            PointF[] cmtPts = new PointF[count];
            double newest = _history[count - 1].SampleTimeMs;
            for (int i = 0; i < count; i++)
            {
                float px = plot.Left + SampleFraction(_history[i].SampleTimeMs, newest) * plot.Width;
                float pyPhys = plot.Bottom - (float)(Math.Min(100.0, Math.Max(0.0, _history[i].PhysicalPercent)) / 100.0) * plot.Height;
                float pyCmt = plot.Bottom - (float)(Math.Min(100.0, Math.Max(0.0, _history[i].CommitPercent)) / 100.0) * plot.Height;
                physPts[i] = new PointF(px, pyPhys);
                cmtPts[i] = new PointF(px, pyCmt);
            }

            if (fillGradient)
            {
                using (GraphicsPath area = new GraphicsPath())
                {
                    area.AddCurve(physPts, 0.35f);
                    area.AddLine(physPts[count - 1].X, plot.Bottom, physPts[0].X, plot.Bottom);
                    area.CloseFigure();
                    using (LinearGradientBrush lgb = new LinearGradientBrush(
                        new Point(plot.Left, plot.Top),
                        new Point(plot.Left, plot.Bottom),
                        Color.FromArgb(64, physCol),
                        Color.FromArgb(4, physCol)))
                    {
                        g.FillPath(lgb, area);
                    }
                }
            }

            using (Pen cp = new Pen(cmtCol, ScaleFloat(1.35f, scale)))
            {
                cp.DashStyle = DashStyle.Dash;
                g.DrawCurve(cp, cmtPts, 0.35f);
            }

            using (Pen pp = new Pen(physCol, ScaleFloat(2.0f, scale)))
            {
                pp.StartCap = LineCap.Round;
                pp.EndCap = LineCap.Round;
                g.DrawCurve(pp, physPts, 0.35f);
            }

            PointF last = physPts[count - 1];
            float dotR = ScaleFloat(3.0f, scale);
            using (SolidBrush db = new SolidBrush(physCol))
            {
                g.FillEllipse(db, last.X - dotR, last.Y - dotR, dotR * 2f, dotR * 2f);
            }
        }

        private void PaintModernProcessCard(Graphics g, Rectangle card, float scale, bool withBorder)
        {
            DrawSoftCard(g, card, ScaleInt(withBorder ? 12 : 14, scale), withBorder);

            int pad = ScaleInt(11, scale);
            Rectangle head = new Rectangle(card.Left + pad, card.Top + ScaleInt(8, scale), card.Width - pad * 2, ScaleInt(22, scale));
            using (Font hf = Typography.CreateUiFont(9.4f, true, IsChinese))
            {
                DrawFluidText(g, string.Format(Strings.TopHogsTitle, _groups.Count), hf, head, _palette.TextPrimary, StringAlignment.Near);
            }

            int sortW = ScaleInt(76, scale);
            _btnSortRect = new Rectangle(head.Right - sortW, head.Top, sortW, head.Height);
            using (Font sf = Typography.CreateUiFont(8.6f, false, IsChinese))
            {
                Color sortCol = _btnSortRect.Contains(_mousePos) ? _palette.AccentBlue : _palette.TextSecondary;
                DrawFluidText(g, _config.SortByCommit ? Strings.SortCommit : Strings.SortPhysical, sf, _btnSortRect, sortCol, StringAlignment.Far);
            }

            _listViewportRect = new Rectangle(card.Left + ScaleInt(6, scale), card.Top + ScaleInt(34, scale),
                Math.Max(0, card.Width - ScaleInt(12, scale)), Math.Max(0, card.Height - ScaleInt(40, scale)));
            PaintProcessListItems(g, scale, false);
        }

        private void PaintSwissProcessTable(Graphics g, Rectangle area, float scale)
        {
            Rectangle head = new Rectangle(area.Left, area.Top, area.Width, ScaleInt(20, scale));
            using (Font hf = IsChinese ? Typography.CreateUiFont(8.2f, true, true) : Typography.CreateMonoFont(7.6f, true))
            {
                DrawFluidText(g, string.Format(Strings.SwissTopGroups, _groups.Count), hf, head, _palette.TextSecondary, StringAlignment.Near);
                int sortW = ScaleInt(74, scale);
                _btnSortRect = new Rectangle(head.Right - sortW, head.Top, sortW, head.Height);
                Color sortCol = _btnSortRect.Contains(_mousePos) ? _palette.AccentBlue : _palette.TextSecondary;
                DrawFluidText(g, _config.SortByCommit ? Strings.SortCommit : Strings.SortPhysical, hf, _btnSortRect, sortCol, StringAlignment.Far);
            }

            _listViewportRect = new Rectangle(area.Left, area.Top + ScaleInt(22, scale),
                area.Width, Math.Max(0, area.Height - ScaleInt(24, scale)));
            PaintProcessListItems(g, scale, true);
        }

        private void PaintProcessListItems(Graphics g, float scale, bool swiss)
        {
            _rowHits.Clear();
            if (_listViewportRect.Width <= 0 || _listViewportRect.Height <= 0)
            {
                _maxScroll = 0;
                _listPageStep = 0;
                return;
            }
            int groupRowH;
            int childRowH;
            RefreshScrollMetrics(scale, out groupRowH, out childRowH);
            _listPageStep = Math.Max(groupRowH, _listViewportRect.Height - groupRowH);

            GraphicsState saved = g.Save();
            g.SetClip(_listViewportRect);

            long maxBytes = 1L;
            if (_groups.Count > 0)
            {
                maxBytes = _config.SortByCommit ? _groups[0].TotalPrivateBytes : _groups[0].TotalWorkingSetBytes;
                if (maxBytes <= 0) maxBytes = 1L;
            }

            int curY = _listViewportRect.Top - _scrollOffset;
            using (Font nameFont = swiss ? Typography.CreateMonoFont(9.0f, true) : Typography.CreateUiFont(9.2f, false, IsChinese))
            using (Font subFont = swiss ? Typography.CreateMonoFont(8.2f, false) : Typography.CreateUiFont(8.4f, false, IsChinese))
            using (Font numFont = Typography.CreateMonoFont(8.8f, true))
            using (Font badgeFont = Typography.CreateNumFont(8.0f, true))
            {
                for (int i = 0; i < _groups.Count; i++)
                {
                    if (curY >= _listViewportRect.Bottom) break;
                    ProcessGroupInfo grp = _groups[i];
                    Rectangle rowRect = new Rectangle(_listViewportRect.Left, curY, _listViewportRect.Width - ScaleInt(6, scale), groupRowH - ScaleInt(2, scale));
                    bool expanded = string.Equals(_expandedGroupName, grp.Name, StringComparison.OrdinalIgnoreCase);

                    if (rowRect.Bottom >= _listViewportRect.Top && rowRect.Top <= _listViewportRect.Bottom)
                    {
                        List<ProcessIdentity> groupTargets = GetGroupTargets(grp);
                        bool hover = rowRect.Contains(_mousePos);
                        long primaryBytes = _config.SortByCommit ? grp.TotalPrivateBytes : grp.TotalWorkingSetBytes;
                        double relRatio = Math.Min(1.0, (double)primaryBytes / maxBytes);

                        if (swiss)
                        {
                            if (hover || expanded)
                            {
                                using (SolidBrush hb = new SolidBrush(_palette.CardHover))
                                {
                                    g.FillRectangle(hb, rowRect);
                                }
                            }
                            using (Pen sep = new Pen(_palette.Border, 1f))
                            {
                                g.DrawLine(sep, rowRect.Left, rowRect.Bottom, rowRect.Right, rowRect.Bottom);
                            }

                            Rectangle killRect = new Rectangle(rowRect.Right - ScaleInt(42, scale), rowRect.Top + ScaleInt(4, scale), ScaleInt(38, scale), ScaleInt(20, scale));
                            Rectangle memRect = new Rectangle(killRect.Left - ScaleInt(74, scale), rowRect.Top, ScaleInt(70, scale), rowRect.Height);
                            Rectangle nameRect = new Rectangle(rowRect.Left + ScaleInt(4, scale), rowRect.Top, memRect.Left - rowRect.Left - ScaleInt(6, scale), rowRect.Height);

                            string prefix = expanded ? "− " : "+ ";
                            string label = grp.Count > 1 ? string.Format("{0}{1} ×{2}", prefix, grp.Name, grp.Count) : (prefix + grp.Name);
                            DrawFluidText(g, label, nameFont, nameRect, _palette.TextPrimary, StringAlignment.Near);
                            DrawFluidText(g, MetricsSampler.FormatBytes(primaryBytes), numFont, memRect, _palette.TextPrimary, StringAlignment.Far);

                            if (grp.IsProtected)
                            {
                                DrawFluidText(g, Strings.TagSystem, subFont, killRect, _palette.TextSecondary, StringAlignment.Center);
                            }
                            else
                            {
                                if (groupTargets != null) DrawKillChip(g, killRect, Strings.TagKillSwiss, scale, true);
                            }

                            AddHit(rowRect, groupTargets == null ? Rectangle.Empty : killRect, false, grp.Name, groupTargets);
                        }
                        else
                        {
                            int fillW = (int)Math.Round(rowRect.Width * relRatio * 0.85);
                            if (fillW > 8)
                            {
                                Color barFill = _palette.IsDark
                                    ? Color.FromArgb(24, _palette.AccentBlue)
                                    : Color.FromArgb(18, _palette.AccentBlue);
                                using (SolidBrush fb = new SolidBrush(barFill))
                                {
                                    FillRoundedRect(g, fb, new Rectangle(rowRect.Left, rowRect.Top, fillW, rowRect.Height), ScaleInt(7, scale));
                                }
                            }

                            if (hover || expanded)
                            {
                                using (SolidBrush hb = new SolidBrush(Color.FromArgb(_palette.IsDark ? 20 : 14, _palette.TextPrimary)))
                                {
                                    FillRoundedRect(g, hb, rowRect, ScaleInt(7, scale));
                                }
                            }

                            int iconSz = ScaleInt(20, scale);
                            Rectangle iconRect = new Rectangle(rowRect.Left + ScaleInt(7, scale), rowRect.Top + (rowRect.Height - iconSz) / 2, iconSz, iconSz);
                            Color monoCol = ThemePalette.GetMonogramColor(grp.Name, grp.IsProtected);
                            using (SolidBrush mb = new SolidBrush(monoCol))
                            {
                                FillRoundedRect(g, mb, iconRect, ScaleInt(5, scale));
                            }
                            string initial = grp.Name.Length > 0 ? grp.Name.Substring(0, 1).ToUpperInvariant() : "?";
                            DrawFluidText(g, initial, badgeFont, iconRect, Color.White, StringAlignment.Center);

                            Rectangle killRect = new Rectangle(rowRect.Right - ScaleInt(44, scale), rowRect.Top + ScaleInt(6, scale), ScaleInt(40, scale), ScaleInt(20, scale));
                            Rectangle memRect = new Rectangle(killRect.Left - ScaleInt(74, scale), rowRect.Top, ScaleInt(70, scale), rowRect.Height);
                            Rectangle nameRect = new Rectangle(iconRect.Right + ScaleInt(9, scale), rowRect.Top, memRect.Left - iconRect.Right - ScaleInt(12, scale), rowRect.Height);

                            string dispName = grp.Count > 1 ? string.Format("{0} ({1})", grp.Name, grp.Count) : grp.Name;
                            DrawFluidText(g, dispName, nameFont, nameRect, _palette.TextPrimary, StringAlignment.Near);
                            DrawFluidText(g, MetricsSampler.FormatBytes(primaryBytes), numFont, memRect, _palette.TextPrimary, StringAlignment.Far);

                            if (grp.IsProtected)
                            {
                                DrawFluidText(g, Strings.TagSystem, subFont, killRect, _palette.TextSecondary, StringAlignment.Center);
                            }
                            else if (hover || expanded)
                            {
                                if (groupTargets != null) DrawKillChip(g, killRect, Strings.TagKill, scale, false);
                            }

                            AddHit(rowRect, groupTargets == null || !(hover || expanded) ? Rectangle.Empty : killRect, false, grp.Name, groupTargets);
                        }
                    }

                    curY += groupRowH;

                    if (expanded)
                    {
                        for (int c = 0; c < grp.Children.Count; c++)
                        {
                            if (curY >= _listViewportRect.Bottom) break;
                            ProcessItemInfo child = grp.Children[c];
                            Rectangle cRect = new Rectangle(_listViewportRect.Left + ScaleInt(26, scale), curY, _listViewportRect.Width - ScaleInt(32, scale), childRowH - ScaleInt(2, scale));
                            if (cRect.Bottom >= _listViewportRect.Top && cRect.Top <= _listViewportRect.Bottom)
                            {
                                bool cHover = cRect.Contains(_mousePos);
                                Color cBg = cHover
                                    ? _palette.CardHover
                                    : (_palette.IsDark ? Color.FromArgb(14, 255, 255, 255) : Color.FromArgb(10, 15, 23, 42));
                                using (SolidBrush cb = new SolidBrush(cBg))
                                {
                                    FillRoundedRect(g, cb, cRect, ScaleInt(5, scale));
                                }

                                long childBytes = _config.SortByCommit ? child.PrivateBytes : child.WorkingSetBytes;
                                string cLabel = string.IsNullOrEmpty(child.WindowTitle)
                                    ? string.Format("#{0}", child.Pid)
                                    : string.Format("#{0} · {1}", child.Pid, child.WindowTitle);

                                Rectangle cKillRect = new Rectangle(cRect.Right - ScaleInt(40, scale), cRect.Top + ScaleInt(2, scale), ScaleInt(36, scale), ScaleInt(18, scale));
                                Rectangle cMemRect = new Rectangle(cKillRect.Left - ScaleInt(68, scale), cRect.Top, ScaleInt(64, scale), cRect.Height);
                                Rectangle cNameRect = new Rectangle(cRect.Left + ScaleInt(6, scale), cRect.Top, cMemRect.Left - cRect.Left - ScaleInt(8, scale), cRect.Height);

                                DrawFluidText(g, cLabel, subFont, cNameRect, _palette.TextSecondary, StringAlignment.Near);
                                DrawFluidText(g, MetricsSampler.FormatBytes(childBytes), subFont, cMemRect, _palette.TextSecondary, StringAlignment.Far);

                                List<ProcessIdentity> target = null;
                                if (!grp.IsProtected && child.Identity != null)
                                {
                                    target = new List<ProcessIdentity> { child.Identity };
                                    DrawKillChip(g, cKillRect, swiss ? Strings.TagKillSwiss : Strings.TagKill, scale, swiss);
                                }

                                AddHit(cRect, target == null ? Rectangle.Empty : cKillRect, true, grp.Name, target);
                            }
                            curY += childRowH;
                        }
                    }
                }
            }

            g.Restore(saved);

            if (_maxScroll > 0)
            {
                int trackH = _listViewportRect.Height;
                int totalH = trackH + _maxScroll;
                int thumbH = Math.Min(trackH, Math.Max(ScaleInt(24, scale), (int)(trackH * ((double)trackH / totalH))));
                int thumbY = _listViewportRect.Top + (int)((trackH - thumbH) * ((double)_scrollOffset / _maxScroll));
                using (SolidBrush sb = new SolidBrush(_palette.Border))
                {
                    FillRoundedRect(g, sb, new Rectangle(_listViewportRect.Right - ScaleInt(3, scale), thumbY, ScaleInt(3, scale), thumbH), 2);
                }
            }
        }

        internal static List<ProcessIdentity> GetGroupTargets(ProcessGroupInfo group)
        {
            if (group.IsProtected || group.Children.Count == 0) return null;
            List<ProcessIdentity> targets = new List<ProcessIdentity>();
            foreach (ProcessItemInfo child in group.Children)
            {
                ProcessIdentity identity = child.Identity;
                if (identity == null || (targets.Count > 0 && !string.Equals(identity.ImagePath,
                    targets[0].ImagePath, StringComparison.OrdinalIgnoreCase))) return null;
                targets.Add(identity);
            }
            return targets;
        }

        private void AddHit(Rectangle rowRect, Rectangle killRect, bool isChild, string groupName,
            List<ProcessIdentity> targets)
        {
            _rowHits.Add(new RowHitTarget
            {
                RowRect = rowRect,
                KillBtnRect = killRect,
                IsChild = isChild,
                GroupName = groupName,
                Targets = targets
            });
        }

        private void PaintFooterStatusText(Graphics g, Rectangle rect, Color accent)
        {
            string info;
            Color col = _palette.TextSecondary;
            if (!string.IsNullOrEmpty(_statusMessage) && DateTime.Now <= _statusMessageUntil)
            {
                info = _statusMessage;
                col = accent;
            }
            else if (_snapshot != null)
            {
                info = string.Format(Strings.FooterMetaFmt, _snapshot.SystemCacheGB, _snapshot.ProcessCount);
            }
            else
            {
                info = Strings.Sampling;
            }

            using (Font f = _config.Skin == SkinStyle.Swiss ? Typography.CreateMonoFont(8.4f, false) : Typography.CreateUiFont(8.6f, false, IsChinese))
            {
                DrawFluidText(g, info, f, rect, col, StringAlignment.Near);
            }
        }

        private void DrawSoftCard(Graphics g, Rectangle rect, int radius, bool border)
        {
            using (SolidBrush b = new SolidBrush(_palette.CardBg))
            {
                FillRoundedRect(g, b, rect, radius);
            }
            if (border)
            {
                using (Pen p = new Pen(_palette.Border, 1f))
                {
                    DrawRoundedRect(g, p, rect, radius);
                }
            }
        }

        private void DrawPillButton(Graphics g, Rectangle rect, string text, Color bg, Color fg, int radius)
        {
            DrawPillButton(g, rect, text, bg, fg, radius, null);
        }

        private void DrawPillButton(Graphics g, Rectangle rect, string text, Color bg, Color fg, int radius, Color? borderColor)
        {
            bool busy = _cleaning && (rect == _btnTrimRect || rect == _btnDeepTrimRect);
            if (busy)
            {
                if (_deepCleaning == (rect == _btnDeepTrimRect)) text = Strings.BtnCleaning;
                bg = _palette.TrackBg;
                fg = _palette.TextSecondary;
                borderColor = null;
            }
            bool hover = !busy && rect.Contains(_mousePos);
            Color fill = hover
                ? (bg.A < 255 ? Color.FromArgb(Math.Min(255, bg.A + 28), bg.R, bg.G, bg.B) : ControlPaint.Light(bg, 0.08f))
                : bg;
            using (SolidBrush b = new SolidBrush(fill))
            using (Font f = _config.Skin == SkinStyle.Swiss
                ? (IsChinese ? Typography.CreateUiFont(8.8f, true, true) : Typography.CreateMonoFont(8.4f, true))
                : Typography.CreateUiFont(9.0f, true, IsChinese))
            {
                FillRoundedRect(g, b, rect, radius);
                if (borderColor.HasValue)
                {
                    using (Pen p = new Pen(borderColor.Value, 1f))
                    {
                        DrawRoundedRect(g, p, new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1), radius);
                    }
                }
                DrawFluidText(g, text, f, rect, fg, StringAlignment.Center);
            }
        }

        private void DrawKillChip(Graphics g, Rectangle rect, string text, float scale, bool swiss)
        {
            bool hover = rect.Contains(_mousePos);
            Color bg = hover
                ? _palette.CritCrimson
                : (swiss ? _palette.TrackBg : Color.FromArgb(24, _palette.CritCrimson));
            Color fg = hover ? Color.White : _palette.CritCrimson;

            using (SolidBrush b = new SolidBrush(bg))
            using (Font f = swiss ? Typography.CreateMonoFont(7.2f, true) : Typography.CreateUiFont(7.4f, true, IsChinese))
            {
                FillRoundedRect(g, b, rect, ScaleInt(swiss ? 2 : 5, scale));
                DrawFluidText(g, text, f, rect, fg, StringAlignment.Center);
            }
        }

        private static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0 || rect.Width <= d || rect.Height <= d)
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

        private static void FillRoundedRect(Graphics g, Brush brush, Rectangle rect, int radius)
        {
            using (GraphicsPath p = CreateRoundedPath(rect, radius))
            {
                g.FillPath(brush, p);
            }
        }

        private static void DrawRoundedRect(Graphics g, Pen pen, Rectangle rect, int radius)
        {
            using (GraphicsPath p = CreateRoundedPath(rect, radius))
            {
                g.DrawPath(pen, p);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
