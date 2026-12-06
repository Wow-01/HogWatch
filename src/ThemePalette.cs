using System;
using System.Drawing;
using Microsoft.Win32;

namespace HogWatch
{
    public sealed class ThemePalette
    {
        public SkinStyle Skin { get; private set; }
        public bool IsDark { get; private set; }

        public Color Surface { get; private set; }
        public Color CardBg { get; private set; }
        public Color CardHover { get; private set; }
        public Color FooterBg { get; private set; }
        public Color Border { get; private set; }
        public Color WindowBorder { get; private set; }
        public Color TextPrimary { get; private set; }
        public Color TextSecondary { get; private set; }
        public Color TrackBg { get; private set; }

        public Color AccentBlue { get; private set; }
        public Color AccentCommit { get; private set; }
        public Color WarnAmber { get; private set; }
        public Color CritCrimson { get; private set; }
        public Color OkGreen { get; private set; }

        public double FlyoutOpacity { get; private set; }

        private static readonly Color[] MonogramPalette = new Color[]
        {
            Color.FromArgb(37, 99, 235),
            Color.FromArgb(14, 165, 233),
            Color.FromArgb(16, 185, 129),
            Color.FromArgb(124, 58, 237),
            Color.FromArgb(217, 119, 6),
            Color.FromArgb(234, 88, 12),
            Color.FromArgb(219, 39, 119),
            Color.FromArgb(79, 70, 229)
        };

        public static ThemePalette Create(SkinStyle skin, bool dark)
        {
            ThemePalette p = new ThemePalette();
            p.Skin = skin;
            p.IsDark = dark;

            if (skin == SkinStyle.Swiss)
            {
                p.FlyoutOpacity = 1.0;
                if (dark)
                {
                    p.Surface = Color.FromArgb(18, 18, 20);
                    p.CardBg = Color.FromArgb(24, 24, 27);
                    p.CardHover = Color.FromArgb(36, 36, 41);
                    p.FooterBg = Color.FromArgb(18, 18, 20);
                    p.Border = Color.FromArgb(46, 46, 52);
                    p.WindowBorder = Color.FromArgb(63, 63, 70);
                    p.TextPrimary = Color.FromArgb(244, 244, 245);
                    p.TextSecondary = Color.FromArgb(161, 161, 170);
                    p.TrackBg = Color.FromArgb(39, 39, 42);
                    p.AccentBlue = Color.FromArgb(96, 165, 250);
                    p.AccentCommit = Color.FromArgb(167, 139, 250);
                    p.WarnAmber = Color.FromArgb(251, 191, 36);
                    p.CritCrimson = Color.FromArgb(248, 113, 113);
                    p.OkGreen = Color.FromArgb(52, 211, 153);
                }
                else
                {
                    p.Surface = Color.FromArgb(245, 245, 242);
                    p.CardBg = Color.FromArgb(245, 245, 242);
                    p.CardHover = Color.FromArgb(234, 234, 229);
                    p.FooterBg = Color.FromArgb(245, 245, 242);
                    p.Border = Color.FromArgb(204, 204, 198);
                    p.WindowBorder = Color.FromArgb(24, 24, 27);
                    p.TextPrimary = Color.FromArgb(17, 17, 19);
                    p.TextSecondary = Color.FromArgb(82, 82, 91);
                    p.TrackBg = Color.FromArgb(228, 228, 231);
                    p.AccentBlue = Color.FromArgb(37, 99, 235);
                    p.AccentCommit = Color.FromArgb(124, 58, 237);
                    p.WarnAmber = Color.FromArgb(217, 119, 6);
                    p.CritCrimson = Color.FromArgb(220, 38, 38);
                    p.OkGreen = Color.FromArgb(16, 185, 129);
                }
                return p;
            }

            if (skin == SkinStyle.Bento)
            {
                p.FlyoutOpacity = 1.0;
                if (dark)
                {
                    // Exact Bento Dark colors from approved mockup
                    p.Surface = Color.FromArgb(22, 24, 29);
                    p.CardBg = Color.FromArgb(32, 35, 42);
                    p.CardHover = Color.FromArgb(44, 48, 58);
                    p.FooterBg = Color.FromArgb(22, 24, 29);
                    p.Border = Color.FromArgb(46, 50, 61);
                    p.WindowBorder = Color.FromArgb(56, 61, 74);
                    p.TextPrimary = Color.FromArgb(248, 250, 252);
                    p.TextSecondary = Color.FromArgb(151, 160, 175);
                    p.TrackBg = Color.FromArgb(48, 53, 64);
                    p.AccentBlue = Color.FromArgb(96, 165, 250);
                    p.AccentCommit = Color.FromArgb(167, 139, 250);
                    p.WarnAmber = Color.FromArgb(251, 191, 36);
                    p.CritCrimson = Color.FromArgb(248, 113, 113);
                    p.OkGreen = Color.FromArgb(52, 211, 153);
                }
                else
                {
                    // Exact Bento Light colors from approved mockup (#FAFBFD / #F2F4F8 / #0F172A / muted slate)
                    p.Surface = Color.FromArgb(250, 251, 253);
                    p.CardBg = Color.FromArgb(242, 244, 248);
                    p.CardHover = Color.FromArgb(232, 236, 243);
                    p.FooterBg = Color.FromArgb(250, 251, 253);
                    p.Border = Color.FromArgb(226, 232, 240);
                    p.WindowBorder = Color.FromArgb(209, 217, 228);
                    p.TextPrimary = Color.FromArgb(15, 23, 42);
                    p.TextSecondary = Color.FromArgb(100, 112, 130);
                    p.TrackBg = Color.FromArgb(223, 228, 236);
                    p.AccentBlue = Color.FromArgb(37, 99, 235);
                    p.AccentCommit = Color.FromArgb(124, 58, 237);
                    p.WarnAmber = Color.FromArgb(217, 119, 6);
                    p.CritCrimson = Color.FromArgb(220, 38, 38);
                    p.OkGreen = Color.FromArgb(16, 185, 129);
                }
                return p;
            }

            // Default: SkinStyle.Fluent2 (Exact colors from approved mockup)
            p.FlyoutOpacity = 1.0;
            if (dark)
            {
                p.Surface = Color.FromArgb(30, 34, 42);
                p.CardBg = Color.FromArgb(40, 45, 55);
                p.CardHover = Color.FromArgb(52, 58, 70);
                p.FooterBg = Color.FromArgb(23, 27, 34);
                p.Border = Color.FromArgb(54, 60, 74);
                p.WindowBorder = Color.FromArgb(66, 74, 90);
                p.TextPrimary = Color.FromArgb(241, 245, 249);
                p.TextSecondary = Color.FromArgb(160, 170, 184);
                p.TrackBg = Color.FromArgb(58, 65, 80);
                p.AccentBlue = Color.FromArgb(96, 165, 250);
                p.AccentCommit = Color.FromArgb(167, 139, 250);
                p.WarnAmber = Color.FromArgb(251, 191, 36);
                p.CritCrimson = Color.FromArgb(248, 113, 113);
                p.OkGreen = Color.FromArgb(52, 211, 153);
            }
            else
            {
                p.Surface = Color.FromArgb(247, 250, 253);
                p.CardBg = Color.FromArgb(255, 255, 255);
                p.CardHover = Color.FromArgb(238, 244, 251);
                p.FooterBg = Color.FromArgb(235, 241, 248);
                p.Border = Color.FromArgb(226, 233, 242);
                p.WindowBorder = Color.FromArgb(206, 217, 230);
                p.TextPrimary = Color.FromArgb(22, 29, 41);
                p.TextSecondary = Color.FromArgb(98, 108, 124);
                p.TrackBg = Color.FromArgb(226, 234, 243);
                p.AccentBlue = Color.FromArgb(37, 99, 235);
                p.AccentCommit = Color.FromArgb(124, 58, 237);
                p.WarnAmber = Color.FromArgb(217, 119, 6);
                p.CritCrimson = Color.FromArgb(220, 38, 38);
                p.OkGreen = Color.FromArgb(16, 185, 129);
            }
            return p;
        }

        public Color GetStatusColor(double percent, int warn, int crit)
        {
            if (percent >= crit) return CritCrimson;
            if (percent >= warn) return WarnAmber;
            return AccentBlue;
        }

        public Color GetCommitColor(double percent, int warn, int crit)
        {
            if (percent >= crit) return CritCrimson;
            if (percent >= warn) return WarnAmber;
            return AccentCommit;
        }

        public static Color GetMonogramColor(string processName, bool isProtected)
        {
            if (isProtected) return Color.FromArgb(100, 116, 139);
            if (string.IsNullOrEmpty(processName)) return MonogramPalette[0];
            int hash = 17;
            for (int i = 0; i < processName.Length; i++)
            {
                hash = hash * 31 + char.ToUpperInvariant(processName[i]);
            }
            int idx = Math.Abs(hash) % MonogramPalette.Length;
            return MonogramPalette[idx];
        }

        public static bool IsSystemTaskbarDark()
        {
            return IsDarkRegistryValue("SystemUsesLightTheme", false);
        }

        public static bool IsAppsThemeDark()
        {
            return IsDarkRegistryValue("AppsUseLightTheme", false);
        }

        private static bool IsDarkRegistryValue(string valueName, bool fallbackDark)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key == null) return fallbackDark;
                    object val = key.GetValue(valueName);
                    if (val is int)
                    {
                        return ((int)val) == 0;
                    }
                }
            }
            catch
            {
            }
            return fallbackDark;
        }
    }
}
