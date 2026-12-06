using System;
using System.Drawing;
using System.Windows.Forms;

namespace HogWatch
{
    internal sealed class AlertForm : Form
    {
        private readonly Timer _dismissTimer;

        internal AlertForm(string title, string message)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;

            Rectangle screen = Screen.FromPoint(Cursor.Position).WorkingArea;
            Label content = new Label();
            content.AutoSize = true;
            content.MaximumSize = new Size(Math.Max(130, Math.Min(364, screen.Width - 50)), 0);
            content.Location = new Point(12, 10);
            content.Text = message;
            Controls.Add(content);
            Size preferred = content.GetPreferredSize(content.MaximumSize);
            ClientSize = new Size(preferred.Width + 24, preferred.Height + 20);
            Location = new Point(screen.Right - Width - 12, screen.Bottom - Height - 12);

            _dismissTimer = new Timer();
            _dismissTimer.Interval = 7000;
            _dismissTimer.Tick += delegate { Close(); };
            _dismissTimer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= NativeMethods.WS_EX_NOACTIVATE;
                return parameters;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _dismissTimer != null) _dismissTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
