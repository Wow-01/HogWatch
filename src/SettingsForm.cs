using System;
using System.Drawing;
using System.Windows.Forms;

namespace HogWatch
{
    public sealed class SettingsForm : Form
    {
        private readonly AppConfig _config;
        private readonly ComboBox _cmbSkin;
        private readonly ComboBox _cmbLang;
        private readonly ComboBox _cmbFormat;
        private readonly ComboBox _cmbMode;
        private readonly NumericUpDown _numOffset;
        private readonly NumericUpDown _numWarn;
        private readonly NumericUpDown _numCrit;
        private readonly NumericUpDown _numCommit;
        private readonly NumericUpDown _numFreeGB;
        private readonly NumericUpDown _numCooldown;
        private readonly NumericUpDown _numRefresh;
        private readonly CheckBox _chkAlerts;
        private readonly CheckBox _chkCommitOverride;
        private readonly CheckBox _chkShowAlertNames;
        private readonly CheckBox _chkAutoStart;
        private readonly bool _autoStartInitial;

        public SettingsForm(AppConfig config)
        {
            _config = config;

            Text = Strings.SettingsTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            Font = new Font("Segoe UI", 9.0f);
            ClientSize = new Size(430, 544);

            int y = 16;
            int lblX = 18;
            int ctrlX = 198;
            int ctrlW = 212;

            AddLabel(Strings.SetSkin, lblX, y);
            _cmbSkin = new ComboBox();
            _cmbSkin.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbSkin.Items.AddRange(new object[] { Strings.SkinFluent, Strings.SkinBento, Strings.SkinSwiss });
            _cmbSkin.SelectedIndex = SafeIndex((int)_config.Skin, _cmbSkin.Items.Count);
            _cmbSkin.SetBounds(ctrlX, y - 2, ctrlW, 24);
            Controls.Add(_cmbSkin);
            y += 34;

            AddLabel(Strings.SetLanguage, lblX, y);
            _cmbLang = new ComboBox();
            _cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbLang.Items.AddRange(new object[] { Strings.LangZh, Strings.LangEn });
            _cmbLang.SelectedIndex = SafeIndex((int)_config.Language, _cmbLang.Items.Count);
            _cmbLang.SetBounds(ctrlX, y - 2, ctrlW, 24);
            Controls.Add(_cmbLang);
            y += 34;

            AddLabel(Strings.SetFormat, lblX, y);
            _cmbFormat = new ComboBox();
            _cmbFormat.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbFormat.Items.AddRange(new object[] { Strings.FmtPercent, Strings.FmtUsedGB, Strings.FmtBoth });
            _cmbFormat.SelectedIndex = SafeIndex((int)_config.DisplayFormat, _cmbFormat.Items.Count);
            _cmbFormat.SetBounds(ctrlX, y - 2, ctrlW, 24);
            Controls.Add(_cmbFormat);
            y += 34;

            AddLabel(Strings.SetMode, lblX, y);
            _cmbMode = new ComboBox();
            _cmbMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbMode.Items.AddRange(new object[] { Strings.ModeBoth, Strings.ModeTaskbar, Strings.ModeTray });
            _cmbMode.SelectedIndex = SafeIndex((int)_config.DisplayMode, _cmbMode.Items.Count);
            _cmbMode.SetBounds(ctrlX, y - 2, ctrlW, 24);
            Controls.Add(_cmbMode);
            y += 34;

            AddLabel(Strings.SetOffset, lblX, y);
            _numOffset = CreateNumeric(-1200, 1200, _config.OffsetX, 0, ctrlX, y - 2, 108);
            Controls.Add(_numOffset);
            y += 34;

            AddLabel(Strings.SetWarn, lblX, y);
            _numWarn = CreateNumeric(40, 90, _config.WarnThreshold, 0, ctrlX, y - 2, 108);
            Controls.Add(_numWarn);
            y += 34;

            AddLabel(Strings.SetCrit, lblX, y);
            _numCrit = CreateNumeric(50, 98, _config.CriticalThreshold, 0, ctrlX, y - 2, 108);
            Controls.Add(_numCrit);
            y += 34;

            AddLabel(Strings.SetCommit, lblX, y);
            _numCommit = CreateNumeric(50, 98, _config.CommitAlertThreshold, 0, ctrlX, y - 2, 108);
            Controls.Add(_numCommit);
            y += 34;

            AddLabel(Strings.SetFreeGB, lblX, y);
            _numFreeGB = CreateNumeric(0.3m, 8.0m, (decimal)Math.Max(0.3, Math.Min(8.0, double.IsNaN(_config.AlertFreeRamGB) ? 1.5 : _config.AlertFreeRamGB)), 1, ctrlX, y - 2, 108);
            _numFreeGB.Increment = 0.5m;
            Controls.Add(_numFreeGB);
            y += 34;

            AddLabel(Strings.SetCooldown, lblX, y);
            _numCooldown = CreateNumeric(30, 3600, _config.AlertCooldownSeconds, 0, ctrlX, y - 2, 108);
            _numCooldown.Increment = 30;
            Controls.Add(_numCooldown);
            y += 34;

            AddLabel(Strings.SetRefresh, lblX, y);
            _numRefresh = CreateNumeric(500, 5000, _config.RefreshIntervalMs, 0, ctrlX, y - 2, 108);
            _numRefresh.Increment = 250;
            Controls.Add(_numRefresh);
            y += 36;

            _chkCommitOverride = new CheckBox();
            _chkCommitOverride.Text = Strings.SetCommitOverride;
            _chkCommitOverride.Checked = _config.ShowCommitOverride;
            _chkCommitOverride.SetBounds(lblX, y, 394, 22);
            Controls.Add(_chkCommitOverride);
            y += 28;

            _chkAlerts = new CheckBox();
            _chkAlerts.Text = Strings.SetEnableAlerts;
            _chkAlerts.Checked = _config.EnableAlerts;
            _chkAlerts.SetBounds(lblX, y, 394, 22);
            Controls.Add(_chkAlerts);
            y += 28;

            _chkShowAlertNames = new CheckBox();
            _chkShowAlertNames.Text = Strings.SetShowAlertProcessNames;
            _chkShowAlertNames.Checked = _config.ShowAlertProcessNames;
            _chkShowAlertNames.SetBounds(lblX, y, 394, 22);
            Controls.Add(_chkShowAlertNames);
            y += 28;

            _chkAutoStart = new CheckBox();
            _chkAutoStart.Text = Strings.SetAutoStart;
            _autoStartInitial = AppConfig.IsAutoStartEnabled();
            _chkAutoStart.Checked = _autoStartInitial;
            _chkAutoStart.SetBounds(lblX, y, 394, 22);
            Controls.Add(_chkAutoStart);
            y += 38;

            Button btnSave = new Button();
            btnSave.Text = Strings.BtnSave;
            btnSave.SetBounds(224, y, 102, 30);
            btnSave.Click += OnSaveClick;
            Controls.Add(btnSave);

            Button btnCancel = new Button();
            btnCancel.Text = Strings.BtnCancel;
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.SetBounds(334, y, 76, 30);
            Controls.Add(btnCancel);

            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void AddLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y + 2);
            Controls.Add(lbl);
        }

        private static int SafeIndex(int index, int count)
        {
            return index >= 0 && index < count ? index : 0;
        }

        private static void CopyConfig(AppConfig source, AppConfig target)
        {
            target.Skin = source.Skin;
            target.Language = source.Language;
            target.DisplayFormat = source.DisplayFormat;
            target.DisplayMode = source.DisplayMode;
            target.OffsetX = source.OffsetX;
            target.WarnThreshold = source.WarnThreshold;
            target.CriticalThreshold = source.CriticalThreshold;
            target.CommitAlertThreshold = source.CommitAlertThreshold;
            target.AlertFreeRamGB = source.AlertFreeRamGB;
            target.EnableAlerts = source.EnableAlerts;
            target.AlertCooldownSeconds = source.AlertCooldownSeconds;
            target.ShowCommitOverride = source.ShowCommitOverride;
            target.ShowAlertProcessNames = source.ShowAlertProcessNames;
            target.RefreshIntervalMs = source.RefreshIntervalMs;
            target.SortByCommit = source.SortByCommit;
        }

        private static NumericUpDown CreateNumeric(decimal min, decimal max, decimal val, int decimals, int x, int y, int w)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.DecimalPlaces = decimals;
            if (val < min) val = min;
            if (val > max) val = max;
            n.Value = val;
            n.SetBounds(x, y, w, 24);
            return n;
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            // Build a candidate first. The live config object is only updated after the
            // settings file has been persisted successfully.
            AppConfig candidate = new AppConfig { SortByCommit = _config.SortByCommit };
            candidate.Skin = (SkinStyle)_cmbSkin.SelectedIndex;
            candidate.Language = (AppLanguage)_cmbLang.SelectedIndex;
            candidate.DisplayFormat = (CompactDisplayFormat)_cmbFormat.SelectedIndex;
            candidate.DisplayMode = (HostDisplayMode)_cmbMode.SelectedIndex;
            candidate.OffsetX = (int)_numOffset.Value;
            candidate.WarnThreshold = (int)_numWarn.Value;
            candidate.CriticalThreshold = Math.Max(candidate.WarnThreshold + 5, (int)_numCrit.Value);
            candidate.CommitAlertThreshold = (int)_numCommit.Value;
            candidate.AlertFreeRamGB = (double)_numFreeGB.Value;
            candidate.AlertCooldownSeconds = (int)_numCooldown.Value;
            candidate.RefreshIntervalMs = (int)_numRefresh.Value;
            candidate.ShowCommitOverride = _chkCommitOverride.Checked;
            candidate.EnableAlerts = _chkAlerts.Checked;
            candidate.ShowAlertProcessNames = _chkShowAlertNames.Checked;

            if (!candidate.Save())
            {
                MessageBox.Show(this, Strings.MsgSettingsSaveFailed, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            CopyConfig(candidate, _config);
            if (_chkAutoStart.Checked != _autoStartInitial && !AppConfig.SetAutoStart(_chkAutoStart.Checked))
            {
                MessageBox.Show(this, Strings.MsgAutoStartFailed, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
