using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;

namespace HogWatch
{
    internal static class Typography
    {
        private static readonly HashSet<string> Installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static readonly string UiEnRegular;
        public static readonly string UiEnSemi;
        public static readonly string UiZh;
        public static readonly string Mono;

        static Typography()
        {
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    FontFamily[] fams = ifc.Families;
                    for (int i = 0; i < fams.Length; i++)
                    {
                        Installed.Add(fams[i].Name);
                    }
                }
            }
            catch
            {
            }

            // Exact Windows 11 browser/Tailwind sans-serif pairing used in the approved HTML mockups:
            // Segoe UI / Segoe UI Semibold for English & numerals + Microsoft YaHei UI for crisp CJK ClearType
            UiEnSemi = PickFirst("Segoe UI Semibold", "Segoe UI");
            UiEnRegular = PickFirst("Segoe UI");
            UiZh = PickFirst("Microsoft YaHei UI", "Segoe UI");
            Mono = PickFirst("Consolas", "Cascadia Mono", "Courier New");
        }

        private static string PickFirst(params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (Installed.Contains(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return "Segoe UI";
        }

        public static Font CreateUiFont(float ptSize, bool emphasis, bool isChinese)
        {
            if (isChinese)
            {
                return new Font(UiZh, ptSize, emphasis ? FontStyle.Bold : FontStyle.Regular);
            }
            if (emphasis)
            {
                bool intrinsicSemi = UiEnSemi.IndexOf("Semibold", StringComparison.OrdinalIgnoreCase) >= 0;
                return new Font(UiEnSemi, ptSize, intrinsicSemi ? FontStyle.Regular : FontStyle.Bold);
            }
            return new Font(UiEnRegular, ptSize, FontStyle.Regular);
        }

        public static Font CreateHeroNumFont(float ptSize)
        {
            return new Font(UiEnRegular, ptSize, FontStyle.Bold);
        }

        public static Font CreateNumFont(float ptSize, bool semiBold)
        {
            if (semiBold)
            {
                bool intrinsicSemi = UiEnSemi.IndexOf("Semibold", StringComparison.OrdinalIgnoreCase) >= 0;
                return new Font(UiEnSemi, ptSize, intrinsicSemi ? FontStyle.Regular : FontStyle.Bold);
            }
            return new Font(UiEnRegular, ptSize, FontStyle.Regular);
        }

        public static Font CreateMonoFont(float ptSize, bool bold)
        {
            return new Font(Mono, ptSize, bold ? FontStyle.Bold : FontStyle.Regular);
        }
    }
}
