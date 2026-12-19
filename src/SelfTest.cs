using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;

namespace HogWatch
{
    internal static class SelfTest
    {
        internal static int Run(string reportPath)
        {
            List<string> results = new List<string>();
            bool passed = Check(results, "Windows memory counters", CheckMemory);
            passed &= Check(results, "Alert thresholds and privacy defaults", CheckAlerts);
            passed &= Check(results, "Process identity and group selection", CheckProcessSelection);
            passed &= Check(results, "Full process list and title privacy", CheckProcessList);
            passed &= Check(results, "Fullscreen vs maximized windows", CheckFullscreen);
            passed &= Check(results, "Gentle and deep candidate policy (no trim)", CheckTrimPolicy);
            passed &= Check(results, "Deep-clean result decoding", CheckHelperStatus);
            passed &= Check(results, "Skin, locale, trend and layout", CheckPresentation);
            results.Add(passed ? "HOGWATCH_SELF_TEST_OK" : "HOGWATCH_SELF_TEST_FAILED");
            try
            {
                using (FileStream output = new FileStream(reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                using (StreamWriter writer = new StreamWriter(output, new UTF8Encoding(false)))
                {
                    foreach (string line in results) writer.WriteLine(line);
                }
            }
            catch (IOException) { return 2; }
            catch (UnauthorizedAccessException) { return 2; }
            return passed ? 0 : 1;
        }

        private static bool Check(List<string> results, string description, Func<bool> assertion)
        {
            try
            {
                bool passed = assertion();
                results.Add((passed ? "PASS " : "FAIL ") + description);
                return passed;
            }
            catch (Exception ex)
            {
                results.Add("FAIL " + description + " (" + ex.GetType().Name + ")");
                return false;
            }
        }

        private static bool CheckMemory()
        {
            MetricsSampler sampler = new MetricsSampler();
            sampler.Sample();
            Thread.Sleep(200);
            MemorySnapshot sample = sampler.Sample();
            List<ProcessGroupInfo> groups = MetricsSampler.GetTopProcessGroups(true, 5, false);
            return sample.TotalPhysicalBytes > 0 && sample.AvailablePhysicalBytes <= sample.TotalPhysicalBytes &&
                sample.UsedPhysicalBytes > 0 && sample.CommitLimitBytes > 0 && sample.CommitTotalBytes > 0 &&
                sample.CommitTotalBytes <= sample.CommitLimitBytes && sample.CpuPercent >= 0 && sample.CpuPercent <= 100 &&
                sampler.GetHistoryCopy().Count == 2 && groups.Count > 0 && groups.Count <= 5;
        }

        private static bool CheckAlerts()
        {
            AppConfig config = new AppConfig();
            MemorySnapshot sample = new MemorySnapshot { CommitLimitBytes = 1, CommitPercent = config.CommitAlertThreshold };
            if (config.ShowAlertProcessNames || HogWatchContext.IsMemoryAlert(config, new MemorySnapshot())) return false;
            foreach (HostDisplayMode mode in Enum.GetValues(typeof(HostDisplayMode)))
            {
                config.DisplayMode = mode;
                if (!HogWatchContext.IsMemoryAlert(config, sample)) return false;
            }
            config.EnableAlerts = false;
            return !HogWatchContext.IsMemoryAlert(config, sample);
        }

        private static bool CheckProcessSelection()
        {
            ProcessIdentity first = new ProcessIdentity(1000, 100, "first\\worker.exe");
            ProcessIdentity sibling = new ProcessIdentity(1001, 101, "FIRST\\WORKER.EXE");
            ProcessIdentity reusedPid = new ProcessIdentity(1000, 102, "first\\worker.exe");
            ProcessIdentity differentImage = new ProcessIdentity(1002, 103, "second\\worker.exe");
            ProcessGroupInfo group = new ProcessGroupInfo();
            group.Children.Add(new ProcessItemInfo { Identity = first });
            group.Children.Add(new ProcessItemInfo { Identity = sibling });
            List<ProcessIdentity> selected = DetailFlyoutForm.GetGroupTargets(group);
            if (!first.Matches(first) || first.Matches(reusedPid) || selected == null || selected.Count != 2) return false;
            group.Children.Add(new ProcessItemInfo { Identity = differentImage });
            return DetailFlyoutForm.GetGroupTargets(group) == null && selected.Count == 2;
        }

        private static bool CheckProcessList()
        {
            foreach (bool byCommit in new bool[] { true, false })
            {
                List<ProcessGroupInfo> groups = MetricsSampler.GetTopProcessGroups(byCommit, 0);
                if (groups.Count == 0) return false;
                long last = long.MaxValue;
                foreach (ProcessGroupInfo group in groups)
                {
                    long current = byCommit ? group.TotalPrivateBytes : group.TotalWorkingSetBytes;
                    if (last < current || group.Children.Count != group.Count) return false;
                    last = current;
                    foreach (ProcessItemInfo item in group.Children)
                    {
                        if (!string.IsNullOrEmpty(item.WindowTitle) ||
                            (group.IsProtected && item.Identity != null)) return false;
                    }
                }
            }
            return true;
        }

        private static bool CheckFullscreen()
        {
            Rectangle monitor = new Rectangle(0, 0, 1920, 1080);
            Rectangle left = new Rectangle(-1920, -100, 1920, 1080);
            return TaskbarWidgetForm.IsFullscreenContent(monitor, monitor) &&
                TaskbarWidgetForm.IsFullscreenContent(left, left) &&
                !TaskbarWidgetForm.IsFullscreenContent(monitor, left) &&
                !TaskbarWidgetForm.IsFullscreenContent(monitor, new Rectangle(0, 0, 1920, 1032)) &&
                !TaskbarWidgetForm.IsFullscreenContent(monitor, new Rectangle(-8, -8, 1936, 1096));
        }

        private static bool CheckTrimPolicy()
        {
            const long mb = 1024 * 1024;
            return !MetricsSampler.IsLargeEnough(64 * mb - 1, false) &&
                MetricsSampler.IsLargeEnough(64 * mb, false) &&
                !MetricsSampler.IsLargeEnough(16 * mb - 1, true) &&
                MetricsSampler.IsLargeEnough(16 * mb, true) &&
                MetricsSampler.IsQuietEnough(0, 249999, 250, false) &&
                !MetricsSampler.IsQuietEnough(0, 250000, 250, false) &&
                MetricsSampler.IsQuietEnough(0, 250000, 250, true) &&
                !MetricsSampler.IsQuietEnough(0, 1250000, 250, true) &&
                !MetricsSampler.IsQuietEnough(2, 1, 250, true) &&
                !MetricsSampler.IsQuietEnough(0, 0, 0, false);
        }

        private static bool CheckHelperStatus()
        {
            TrimResult result = MetricsSampler.DecodeDeepCleanStatus(0x48574007);
            TrimResult both = MetricsSampler.DecodeDeepCleanStatus(0x4857c000);
            return both.ClearedStandbyList && both.ClearedSystemCache && both.TrimmedCount == 0 &&
                result.Status == CleanStatus.Completed && result.TrimmedCount == 7 &&
                result.ClearedSystemCache && !result.ClearedStandbyList &&
                MetricsSampler.DecodeDeepCleanStatus(0).Status == CleanStatus.Failed;
        }

        private static bool CheckPresentation()
        {
            foreach (SkinStyle skin in Enum.GetValues(typeof(SkinStyle)))
            {
                ThemePalette light = ThemePalette.Create(skin, false);
                ThemePalette dark = ThemePalette.Create(skin, true);
                if (light.Surface.IsEmpty || dark.Surface.IsEmpty || light.Surface == dark.Surface ||
                    light.FlyoutOpacity <= 0 || dark.FlyoutOpacity > 1) return false;
            }
            Strings.Current = AppLanguage.ZhCN;
            string chinese = Strings.PhysicalRam;
            Strings.Current = AppLanguage.EnUS;
            string english = Strings.PhysicalRam;
            return !string.IsNullOrWhiteSpace(chinese) && !string.IsNullOrWhiteSpace(english) && chinese != english &&
                DetailFlyoutForm.SampleFraction(10000, 70000) == 0 &&
                DetailFlyoutForm.SampleFraction(40000, 70000) == 0.5f &&
                DetailFlyoutForm.SampleFraction(70000, 70000) == 1 &&
                DetailFlyoutForm.FitLayoutScale(436, 628, 1) == 1 &&
                DetailFlyoutForm.FitLayoutScale(872, 690, 2) < 2 && CheckMonitorBounds();
        }

        private static bool CheckMonitorBounds()
        {
            Rectangle left = new Rectangle(-1920, -180, 1920, 1040);
            Rectangle right = new Rectangle(0, 0, 1920, 1040);
            Rectangle compact = new Rectangle(1920, -300, 420, 260);
            Rectangle panelLeft = DetailFlyoutForm.CalculateAnchoredBounds(
                new Rectangle(-120, 862, 100, 40), left, 1.5f);
            Rectangle panelRight = DetailFlyoutForm.CalculateAnchoredBounds(
                new Rectangle(1800, 1042, 100, 40), right, 1);
            Rectangle panelCompact = DetailFlyoutForm.CalculateAnchoredBounds(
                new Rectangle(2260, -340, 80, 40), compact, 2);
            return left.Contains(panelLeft) && right.Contains(panelRight) && compact.Contains(panelCompact) &&
                panelLeft.Width == 654 && panelRight.Width == 436 && panelRight.Height == 768;
        }
    }
}
