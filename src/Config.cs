using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace HogWatch
{
    public enum SkinStyle
    {
        Fluent2 = 0,
        Bento = 1,
        Swiss = 2
    }

    public enum CompactDisplayFormat
    {
        Percent = 0,
        UsedGB = 1,
        Both = 2
    }

    public enum HostDisplayMode
    {
        TaskbarAndTray = 0,
        TaskbarOnly = 1,
        TrayOnly = 2
    }

    public sealed class AppConfig
    {
        private const string AutoStartRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoStartValueName = "HogWatch";

        public SkinStyle Skin { get; set; }
        public AppLanguage Language { get; set; }
        public CompactDisplayFormat DisplayFormat { get; set; }
        public HostDisplayMode DisplayMode { get; set; }
        public int OffsetX { get; set; }
        public int WarnThreshold { get; set; }
        public int CriticalThreshold { get; set; }
        public int CommitAlertThreshold { get; set; }
        public double AlertFreeRamGB { get; set; }
        public bool EnableAlerts { get; set; }
        public int AlertCooldownSeconds { get; set; }
        public bool ShowCommitOverride { get; set; }
        public bool ShowAlertProcessNames { get; set; }
        public int RefreshIntervalMs { get; set; }
        public bool SortByCommit { get; set; }

        public AppConfig()
        {
            Skin = SkinStyle.Fluent2;
            Language = AppLanguage.ZhCN;
            DisplayFormat = CompactDisplayFormat.Percent;
            DisplayMode = HostDisplayMode.TaskbarAndTray;
            OffsetX = 0;
            WarnThreshold = 75;
            CriticalThreshold = 85;
            CommitAlertThreshold = 85;
            AlertFreeRamGB = 1.5;
            EnableAlerts = true;
            AlertCooldownSeconds = 180;
            ShowCommitOverride = true;
            ShowAlertProcessNames = false;
            RefreshIntervalMs = 1500;
            SortByCommit = true;
        }

        public static string GetConfigPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
        }

        public static AppConfig Load()
        {
            AppConfig cfg = new AppConfig();
            string path = GetConfigPath();
            if (!File.Exists(path))
            {
                Strings.Current = cfg.Language;
                return cfg;
            }

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }

                // Parse into locals first so a malformed file can never leave a partially
                // applied configuration behind.
                SkinStyle skin = ParseEnum<SkinStyle>(map, "Skin", cfg.Skin);
                AppLanguage language = ParseEnum<AppLanguage>(map, "Language", cfg.Language);
                CompactDisplayFormat displayFormat = ParseEnum<CompactDisplayFormat>(map, "DisplayFormat", cfg.DisplayFormat);
                HostDisplayMode displayMode = ParseEnum<HostDisplayMode>(map, "DisplayMode", cfg.DisplayMode);
                int offsetX = Clamp(ParseInt(map, "OffsetX", cfg.OffsetX), -1200, 1200);
                int warnThreshold = Clamp(ParseInt(map, "WarnThreshold", cfg.WarnThreshold), 40, 90);
                int criticalThreshold = Clamp(ParseInt(map, "CriticalThreshold", cfg.CriticalThreshold), warnThreshold + 5, 98);
                int commitAlertThreshold = Clamp(ParseInt(map, "CommitAlertThreshold", cfg.CommitAlertThreshold), 50, 98);
                double alertFreeRamGB = ClampDouble(ParseDouble(map, "AlertFreeRamGB", cfg.AlertFreeRamGB), 0.3, 8.0);
                bool enableAlerts = ParseBool(map, "EnableAlerts", cfg.EnableAlerts);
                int alertCooldownSeconds = Clamp(ParseInt(map, "AlertCooldownSeconds", cfg.AlertCooldownSeconds), 30, 3600);
                bool showCommitOverride = ParseBool(map, "ShowCommitOverride", cfg.ShowCommitOverride);
                bool showAlertProcessNames = ParseBool(map, "ShowAlertProcessNames", cfg.ShowAlertProcessNames);
                int refreshIntervalMs = Clamp(ParseInt(map, "RefreshIntervalMs", cfg.RefreshIntervalMs), 500, 5000);
                bool sortByCommit = ParseBool(map, "SortByCommit", cfg.SortByCommit);

                cfg.Skin = skin;
                cfg.Language = language;
                cfg.DisplayFormat = displayFormat;
                cfg.DisplayMode = displayMode;
                cfg.OffsetX = offsetX;
                cfg.WarnThreshold = warnThreshold;
                cfg.CriticalThreshold = criticalThreshold;
                cfg.CommitAlertThreshold = commitAlertThreshold;
                cfg.AlertFreeRamGB = alertFreeRamGB;
                cfg.EnableAlerts = enableAlerts;
                cfg.AlertCooldownSeconds = alertCooldownSeconds;
                cfg.ShowCommitOverride = showCommitOverride;
                cfg.ShowAlertProcessNames = showAlertProcessNames;
                cfg.RefreshIntervalMs = refreshIntervalMs;
                cfg.SortByCommit = sortByCommit;
            }
            catch
            {
            }

            Strings.Current = cfg.Language;
            return cfg;
        }

        public bool Save()
        {
            string path = GetConfigPath();
            string tempPath = null;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# HogWatch Configuration");
                sb.AppendLine("Skin=" + Skin.ToString());
                sb.AppendLine("Language=" + Language.ToString());
                sb.AppendLine("DisplayFormat=" + DisplayFormat.ToString());
                sb.AppendLine("DisplayMode=" + DisplayMode.ToString());
                sb.AppendLine("OffsetX=" + OffsetX.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WarnThreshold=" + WarnThreshold.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CriticalThreshold=" + CriticalThreshold.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CommitAlertThreshold=" + CommitAlertThreshold.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("AlertFreeRamGB=" + AlertFreeRamGB.ToString("0.0", CultureInfo.InvariantCulture));
                sb.AppendLine("EnableAlerts=" + EnableAlerts.ToString());
                sb.AppendLine("AlertCooldownSeconds=" + AlertCooldownSeconds.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("ShowCommitOverride=" + ShowCommitOverride.ToString());
                sb.AppendLine("ShowAlertProcessNames=" + ShowAlertProcessNames.ToString());
                sb.AppendLine("RefreshIntervalMs=" + RefreshIntervalMs.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SortByCommit=" + SortByCommit.ToString());

                // Persist atomically: write a sibling temp file, then replace the target in
                // one rename. A failed write leaves the previous settings.ini untouched.
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory)) directory = ".";
                tempPath = Path.Combine(directory, Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");

                using (FileStream stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.Write(sb.ToString());
                    writer.Flush();
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(tempPath, path, null);
                }
                else
                {
                    File.Move(tempPath, path);
                }
                tempPath = null;

                Strings.Current = Language;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (tempPath != null)
                {
                    try
                    {
                        if (File.Exists(tempPath)) File.Delete(tempPath);
                    }
                    catch
                    {
                    }
                }
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartRegPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AutoStartValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutoStart(bool enable)
        {
            try
            {
                if (enable)
                {
                    // HKCU only, quoted absolute path, so the portable exe can be launched
                    // from any current directory by the Windows startup shell.
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AutoStartRegPath))
                    {
                        if (key == null) return false;
                        string exePath = Path.GetFullPath(Application.ExecutablePath);
                        key.SetValue(AutoStartValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                        return true;
                    }
                }

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartRegPath, true))
                {
                    if (key == null) return true;
                    key.DeleteValue(AutoStartValueName, false);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static T ParseEnum<T>(Dictionary<string, string> map, string key, T fallback) where T : struct
        {
            string val;
            if (!map.TryGetValue(key, out val)) return fallback;
            val = val.Trim();
            if (val.Length == 0 || val.IndexOf(',') >= 0) return fallback;

            T parsed;
            if (!Enum.TryParse<T>(val, true, out parsed)) return fallback;
            // Enum.TryParse accepts arbitrary numeric values; reject anything that is not
            // one of the declared members (and any combined flags value).
            if (!Enum.IsDefined(typeof(T), parsed)) return fallback;
            return parsed;
        }

        private static int ParseInt(Dictionary<string, string> map, string key, int fallback)
        {
            string val;
            if (!map.TryGetValue(key, out val)) return fallback;
            long parsed;
            if (!long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) return fallback;
            if (parsed < int.MinValue) return int.MinValue;
            if (parsed > int.MaxValue) return int.MaxValue;
            return (int)parsed;
        }

        private static double ParseDouble(Dictionary<string, string> map, string key, double fallback)
        {
            string val;
            if (!map.TryGetValue(key, out val)) return fallback;
            double parsed;
            if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) return fallback;
            if (double.IsNaN(parsed) || double.IsInfinity(parsed)) return fallback;
            return parsed;
        }

        private static bool ParseBool(Dictionary<string, string> map, string key, bool fallback)
        {
            string val;
            if (!map.TryGetValue(key, out val)) return fallback;
            bool parsed;
            return bool.TryParse(val, out parsed) ? parsed : fallback;
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static double ClampDouble(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
