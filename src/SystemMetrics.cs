using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace HogWatch
{
    public sealed class MemorySnapshot
    {
        public double SampleTimeMs { get; set; }
        public ulong TotalPhysicalBytes { get; set; }
        public ulong AvailablePhysicalBytes { get; set; }
        public ulong UsedPhysicalBytes { get; set; }
        public double PhysicalPercent { get; set; }

        public ulong SystemCacheBytes { get; set; }
        public ulong CommitTotalBytes { get; set; }
        public ulong CommitLimitBytes { get; set; }
        public ulong CommitFreeBytes { get; set; }
        public double CommitPercent { get; set; }

        public double CpuPercent { get; set; }
        public uint ProcessCount { get; set; }

        public double TotalPhysicalGB { get { return TotalPhysicalBytes / 1073741824.0; } }
        public double UsedPhysicalGB { get { return UsedPhysicalBytes / 1073741824.0; } }
        public double AvailablePhysicalGB { get { return AvailablePhysicalBytes / 1073741824.0; } }
        public double SystemCacheGB { get { return SystemCacheBytes / 1073741824.0; } }
        public double CommitTotalGB { get { return CommitTotalBytes / 1073741824.0; } }
        public double CommitLimitGB { get { return CommitLimitBytes / 1073741824.0; } }
        public double CommitFreeGB { get { return CommitFreeBytes / 1073741824.0; } }
    }

    public sealed class ProcessItemInfo
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public long PrivateBytes { get; set; }
        public long WorkingSetBytes { get; set; }
        public string WindowTitle { get; set; }
        internal ProcessIdentity Identity { get; set; }
    }

    public sealed class ProcessGroupInfo
    {
        public string Name { get; set; }
        public int Count { get; set; }
        public long TotalPrivateBytes { get; set; }
        public long TotalWorkingSetBytes { get; set; }
        public bool IsProtected { get; set; }
        public List<ProcessItemInfo> Children { get; set; }

        public ProcessGroupInfo()
        {
            Children = new List<ProcessItemInfo>();
        }
    }

    internal sealed class ProcessIdentity
    {
        public readonly int Pid;
        public readonly ulong Created;
        public readonly string ImagePath;

        public ProcessIdentity(int pid, ulong created, string imagePath)
        {
            Pid = pid;
            Created = created;
            ImagePath = imagePath;
        }

        public bool Matches(ProcessIdentity other)
        {
            return other != null && Pid == other.Pid && Created == other.Created &&
                string.Equals(ImagePath, other.ImagePath, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal enum CleanStatus { Completed, Cancelled, Failed }

    public sealed class TrimResult
    {
        public int TrimmedCount { get; set; }
        public double AvailableMemoryChangeMB { get; set; }
        public bool MeasuredMemoryChange { get; set; }
        public bool ClearedSystemCache { get; set; }
        public bool ClearedStandbyList { get; set; }
        internal CleanStatus Status { get; set; }
    }

    public sealed class MetricsSampler
    {
        internal const double TrendWindowMs = 60000;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly List<MemorySnapshot> _history = new List<MemorySnapshot>(128);
        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private bool _hasCpuBaseline;

        private static readonly HashSet<string> ProtectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "System", "Registry", "Memory Compression",
            "smss", "csrss", "wininit", "services", "lsass", "lsm",
            "winlogon", "fontdrvhost", "dwm", "svchost", "explorer",
            "sihost", "ctfmon", "Taskmgr", "MsMpEng", "NisSrv", "audiodg",
            "SecurityHealthService", "ShellExperienceHost", "StartMenuExperienceHost",
            "SearchHost", "RuntimeBroker", "HogWatch"
        };

        // Low-latency interactive/shell/audio processes skipped during memory trimming to avoid stutter or audio glitches
        private static readonly HashSet<string> TrimSkipNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "dwm", "audiodg", "explorer", "ShellExperienceHost",
            "StartMenuExperienceHost", "TextInputHost", "ctfmon"
        };

        public MemorySnapshot Latest { get; private set; }

        public IList<MemorySnapshot> GetHistoryCopy()
        {
            return new List<MemorySnapshot>(_history);
        }

        public MemorySnapshot Sample()
        {
            MemorySnapshot snap = new MemorySnapshot();
            snap.SampleTimeMs = _clock.Elapsed.TotalMilliseconds;

            NativeMethods.MEMORYSTATUSEX memEx = new NativeMethods.MEMORYSTATUSEX();
            memEx.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            if (NativeMethods.GlobalMemoryStatusEx(ref memEx))
            {
                snap.TotalPhysicalBytes = memEx.ullTotalPhys;
                snap.AvailablePhysicalBytes = memEx.ullAvailPhys;
                snap.UsedPhysicalBytes = memEx.ullTotalPhys >= memEx.ullAvailPhys
                    ? (memEx.ullTotalPhys - memEx.ullAvailPhys)
                    : 0;
                snap.PhysicalPercent = memEx.ullTotalPhys > 0
                    ? (snap.UsedPhysicalBytes * 100.0 / memEx.ullTotalPhys)
                    : memEx.dwMemoryLoad;
            }

            NativeMethods.PERFORMANCE_INFORMATION perf = new NativeMethods.PERFORMANCE_INFORMATION();
            uint perfSize = (uint)Marshal.SizeOf(typeof(NativeMethods.PERFORMANCE_INFORMATION));
            if (NativeMethods.GetPerformanceInfo(out perf, perfSize))
            {
                ulong pageSize = (ulong)perf.PageSize.ToInt64();
                ulong commitTotal = (ulong)perf.CommitTotal.ToInt64() * pageSize;
                ulong commitLimit = (ulong)perf.CommitLimit.ToInt64() * pageSize;
                ulong sysCache = (ulong)perf.SystemCache.ToInt64() * pageSize;

                snap.CommitTotalBytes = commitTotal;
                snap.CommitLimitBytes = commitLimit;
                snap.CommitFreeBytes = commitLimit >= commitTotal ? (commitLimit - commitTotal) : 0;
                snap.CommitPercent = commitLimit > 0 ? (commitTotal * 100.0 / commitLimit) : 0;
                snap.SystemCacheBytes = sysCache;
                snap.ProcessCount = perf.ProcessCount;
            }
            else if (memEx.ullTotalPageFile > 0)
            {
                snap.CommitLimitBytes = memEx.ullTotalPageFile;
                snap.CommitFreeBytes = memEx.ullAvailPageFile;
                snap.CommitTotalBytes = memEx.ullTotalPageFile >= memEx.ullAvailPageFile
                    ? (memEx.ullTotalPageFile - memEx.ullAvailPageFile)
                    : 0;
                snap.CommitPercent = snap.CommitTotalBytes * 100.0 / memEx.ullTotalPageFile;
            }

            snap.CpuPercent = SampleCpuPercent();

            Latest = snap;
            // Retain a time window at any configured interval. Coalesce samples
            // taken in quick succession by commands such as manual refresh.
            int last = _history.Count - 1;
            if (last > 0 && snap.SampleTimeMs - _history[last].SampleTimeMs < 100 &&
                snap.SampleTimeMs - _history[last - 1].SampleTimeMs < 100)
                _history[last] = snap;
            else
                _history.Add(snap);
            int expired = 0;
            while (expired < _history.Count - 1 && snap.SampleTimeMs - _history[expired].SampleTimeMs > TrendWindowMs) expired++;
            if (expired > 0) _history.RemoveRange(0, expired);

            return snap;
        }

        private double SampleCpuPercent()
        {
            NativeMethods.FILETIME idleFt, kernelFt, userFt;
            if (!NativeMethods.GetSystemTimes(out idleFt, out kernelFt, out userFt))
            {
                return 0.0;
            }

            ulong idle = idleFt.ToUInt64();
            ulong kernel = kernelFt.ToUInt64();
            ulong user = userFt.ToUInt64();

            if (!_hasCpuBaseline)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasCpuBaseline = true;
                return 0.0;
            }

            ulong dIdle = idle >= _prevIdle ? (idle - _prevIdle) : 0;
            ulong dKernel = kernel >= _prevKernel ? (kernel - _prevKernel) : 0;
            ulong dUser = user >= _prevUser ? (user - _prevUser) : 0;

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;

            ulong total = dKernel + dUser;
            if (total == 0) return 0.0;

            double busy = (total > dIdle) ? ((total - dIdle) * 100.0 / total) : 0.0;
            if (busy < 0) busy = 0;
            if (busy > 100) busy = 100;
            return busy;
        }

        public static List<ProcessGroupInfo> GetTopProcessGroups(bool sortByCommit, int topN, bool includeDetails = true, string expandedGroup = null)
        {
            Dictionary<string, ProcessGroupInfo> map = new Dictionary<string, ProcessGroupInfo>(StringComparer.OrdinalIgnoreCase);
            Process[] procs = null;
            try
            {
                procs = Process.GetProcesses();
                for (int i = 0; i < procs.Length; i++)
                {
                    Process p = procs[i];
                    try
                    {
                        int pid = p.Id;
                        if (pid == 0) continue;

                        string name = p.ProcessName;
                        if (string.IsNullOrEmpty(name)) continue;

                        long priv = 0;
                        long ws = 0;
                        try { priv = p.PrivateMemorySize64; } catch { }
                        try { ws = p.WorkingSet64; } catch { }

                        if (priv <= 0 && ws <= 0) continue;

                        string title = string.Empty;
                        if (includeDetails && string.Equals(expandedGroup, name, StringComparison.OrdinalIgnoreCase))
                        {
                            try { title = p.MainWindowTitle; } catch { }
                        }

                        ProcessGroupInfo grp;
                        if (!map.TryGetValue(name, out grp))
                        {
                            grp = new ProcessGroupInfo();
                            grp.Name = name;
                            grp.IsProtected = IsProtectedName(name);
                            map[name] = grp;
                        }

                        grp.Count++;
                        grp.TotalPrivateBytes += priv;
                        grp.TotalWorkingSetBytes += ws;

                        ProcessItemInfo item = new ProcessItemInfo();
                        item.Pid = pid;
                        item.Name = name;
                        item.PrivateBytes = priv;
                        item.WorkingSetBytes = ws;
                        item.WindowTitle = title;
                        grp.Children.Add(item);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
            catch
            {
            }

            List<ProcessGroupInfo> list = new List<ProcessGroupInfo>(map.Values);
            for (int i = 0; i < list.Count; i++)
            {
                list[i].Children.Sort(delegate(ProcessItemInfo a, ProcessItemInfo b)
                {
                    long av = sortByCommit ? a.PrivateBytes : a.WorkingSetBytes;
                    long bv = sortByCommit ? b.PrivateBytes : b.WorkingSetBytes;
                    return av == bv ? a.Pid.CompareTo(b.Pid) : bv.CompareTo(av);
                });
            }

            list.Sort(delegate(ProcessGroupInfo a, ProcessGroupInfo b)
            {
                long av = sortByCommit ? a.TotalPrivateBytes : a.TotalWorkingSetBytes;
                long bv = sortByCommit ? b.TotalPrivateBytes : b.TotalWorkingSetBytes;
                return av == bv ? StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name) : bv.CompareTo(av);
            });

            if (topN > 0 && list.Count > topN)
            {
                list.RemoveRange(topN, list.Count - topN);
            }

            if (includeDetails)
            {
                foreach (ProcessGroupInfo group in list)
                {
                    if (group.IsProtected) continue;
                    foreach (ProcessItemInfo item in group.Children)
                    {
                        item.Identity = ReadIdentity(item.Pid, item.Name);
                    }
                }
            }

            return list;
        }

        private const int HelperExitMarker = 0x48570000;
        private const int HelperCountMask = 0x3fff;
        private const int HelperCacheFlag = 0x4000;
        private const int HelperStandbyFlag = 0x8000;

        private static ulong? ReadAvailableMemory()
        {
            NativeMethods.MEMORYSTATUSEX memory = new NativeMethods.MEMORYSTATUSEX();
            memory.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            return NativeMethods.GlobalMemoryStatusEx(ref memory) ? (ulong?)memory.ullAvailPhys : null;
        }

        private static void MeasureMemoryChange(TrimResult result, ulong? before)
        {
            // Sample on the worker after immediate page faults have had a chance to settle.
            System.Threading.Thread.Sleep(350);
            ulong? after = ReadAvailableMemory();
            if (before.HasValue && after.HasValue)
            {
                result.AvailableMemoryChangeMB = ((double)after.Value - before.Value) / 1048576.0;
                result.MeasuredMemoryChange = true;
            }
        }

        public static TrimResult GentleTrimWorkingSets(int protectedPid)
        {
            ulong? before = ReadAvailableMemory();
            TrimResult result = new TrimResult();
            result.TrimmedCount = TrimCurrentUserWorkingSets(protectedPid, 0, false);
            MeasureMemoryChange(result, before);
            return result;
        }

        private sealed class TrimCandidate
        {
            internal ProcessIdentity Identity;
            internal long WorkingSet;
            internal ulong CpuTicks;
            internal long Timestamp;
        }

        internal const int GentleLimit = 8;

        internal static bool IsLargeEnough(long bytes, bool deep)
        {
            return bytes >= (deep ? 16L : 64L) * 1024 * 1024;
        }

        internal static bool IsQuietEnough(ulong start, ulong end, double elapsedMs, bool deep)
        {
            // GetProcessTimes uses 100 ns units. Express activity as a fraction of one core.
            return elapsedMs > 0 && end >= start &&
                end - start < elapsedMs * 10000.0 * (deep ? 0.50 : 0.10);
        }

        private static int TrimCurrentUserWorkingSets(int protectedPid, int callerPid, bool deep)
        {
            int selfPid;
            uint session;
            using (Process current = Process.GetCurrentProcess())
            {
                selfPid = current.Id;
                session = (uint)current.SessionId;
            }
            if (session == 0) return 0;

            ProcessIdentity previous = ReadIdentity(protectedPid, null);
            List<TrimCandidate> candidates = new List<TrimCandidate>();
            foreach (Process process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        int pid = process.Id;
                        if (pid <= 4 || pid == selfPid || pid == callerPid || pid == protectedPid ||
                            process.SessionId != session || IsProtectedName(process.ProcessName)) continue;
                        long bytes = process.WorkingSet64;
                        if (!IsLargeEnough(bytes, deep)) continue;

                        using (SafeProcessHandle handle = NativeMethods.OpenProcess(
                            NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid))
                        {
                            ulong cpu;
                            ProcessIdentity identity = ReadIdentity(handle, pid, out cpu);
                            if (identity == null || IsProtectedName(Path.GetFileNameWithoutExtension(identity.ImagePath)) ||
                                SameImage(identity, previous)) continue;
                            candidates.Add(new TrimCandidate { Identity = identity, WorkingSet = bytes,
                                CpuTicks = cpu, Timestamp = Stopwatch.GetTimestamp() });
                        }
                    }
                    catch (InvalidOperationException) { }
                    catch (Win32Exception) { }
                }
            }

            if (candidates.Count == 0) return 0;
            candidates.Sort(delegate(TrimCandidate a, TrimCandidate b) { return b.WorkingSet.CompareTo(a.WorkingSet); });
            // One shared observation window for the whole batch, never a delay per PID.
            System.Threading.Thread.Sleep(250);
            int count = 0;
            using (WindowsIdentity user = WindowsIdentity.GetCurrent())
            {
                foreach (TrimCandidate candidate in candidates)
                {
                    if (!deep && count >= GentleLimit) break;
                    int pid = candidate.Identity.Pid;
                    using (SafeProcessHandle handle = NativeMethods.OpenProcess(
                        NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION | NativeMethods.PROCESS_SET_QUOTA, false, pid))
                    {
                        ulong cpu;
                        ProcessIdentity target = ReadIdentity(handle, pid, out cpu);
                        double elapsed = (Stopwatch.GetTimestamp() - candidate.Timestamp) * 1000.0 / Stopwatch.Frequency;
                        if (!candidate.Identity.Matches(target) || !IsQuietEnough(candidate.CpuTicks, cpu, elapsed, deep) ||
                            !CanModifyProcess(handle, pid, user.User, session)) continue;

                        int active = NativeMethods.GetForegroundProcessId();
                        if (active <= 4 || active == pid) continue;
                        ProcessIdentity foreground = ReadIdentity(active, null);
                        if (foreground == null || SameImage(target, foreground) ||
                            NativeMethods.GetForegroundProcessId() != active) continue;
                        if (NativeMethods.EmptyWorkingSet(handle)) count++;
                    }
                }
            }
            return count;
        }

        private static bool SameImage(ProcessIdentity left, ProcessIdentity right)
        {
            return right != null && string.Equals(left.ImagePath, right.ImagePath, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsProtectedName(string name)
        {
            return ProtectedNames.Contains(name) || TrimSkipNames.Contains(name);
        }

        internal static int RunDeepCleanHelper(int protectedPid, int parentPid)
        {
            if (!NativeMethods.IsCurrentProcessElevated() || parentPid <= 4) return 1;

            // The caller is still running while we execute. Compare token users before
            // trimming so credential-based elevation cannot trim a different user's apps.
            int trimmed = 0;
            using (WindowsIdentity user = WindowsIdentity.GetCurrent())
            using (SafeProcessHandle parent = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, parentPid))
            {
                ProcessIdentity caller = ReadIdentity(parent, parentPid);
                using (Process current = Process.GetCurrentProcess())
                {
                    uint parentSession;
                    if (caller == null || parentPid == current.Id ||
                        !string.Equals(caller.ImagePath, current.MainModule.FileName, StringComparison.OrdinalIgnoreCase) ||
                        !NativeMethods.ProcessIdToSessionId((uint)parentPid, out parentSession) ||
                        parentSession == 0 || parentSession != current.SessionId) return 1;
                }
                if (TokenMatchesUser(parent, user.User))
                {
                    trimmed = TrimCurrentUserWorkingSets(protectedPid, parentPid, true);
                }
            }

            int status = HelperExitMarker | Math.Min(trimmed, HelperCountMask);
            if (NativeMethods.EnablePrivilege("SeIncreaseQuotaPrivilege") &&
                NativeMethods.SetSystemFileCacheSize(new IntPtr(-1), new IntPtr(-1), 0))
            {
                status |= HelperCacheFlag;
            }

            if (NativeMethods.EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                int command = NativeMethods.MemoryPurgeStandbyList;
                if (NativeMethods.NtSetSystemInformation(NativeMethods.SystemMemoryListInformation,
                    ref command, sizeof(int)) == 0) status |= HelperStandbyFlag;
            }
            return status;
        }

        internal static TrimResult DeepCleanWithElevation(int protectedPid, Action reportStillRunning)
        {
            try
            {
                ulong? before = ReadAvailableMemory();
                bool needsElevation = !NativeMethods.IsCurrentProcessElevated();
                using (Process current = Process.GetCurrentProcess())
                {
                    ProcessStartInfo launcher = new ProcessStartInfo();
                    launcher.FileName = current.MainModule.FileName;
                    launcher.Arguments = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "--deep-clean-helper {0} {1}", protectedPid, current.Id);
                    launcher.WorkingDirectory = Environment.SystemDirectory;
                    launcher.UseShellExecute = needsElevation;
                    if (needsElevation) launcher.Verb = "runas";
                    launcher.WindowStyle = ProcessWindowStyle.Hidden;
                    launcher.CreateNoWindow = !needsElevation;

                    using (Process helper = Process.Start(launcher))
                    {
                        if (helper == null) return new TrimResult { Status = CleanStatus.Failed };
                        if (!helper.WaitForExit(30000))
                        {
                            if (reportStillRunning != null) reportStillRunning();
                            helper.WaitForExit();  // Keep the operation in flight until the helper actually exits.
                        }
                        TrimResult result = DecodeDeepCleanStatus(helper.ExitCode);
                        if (result.Status == CleanStatus.Completed) MeasureMemoryChange(result, before);
                        return result;
                    }
                }
            }
            catch (Win32Exception ex)
            {
                return new TrimResult { Status = ex.NativeErrorCode == 1223 ? CleanStatus.Cancelled : CleanStatus.Failed };
            }
            catch (InvalidOperationException)
            {
                return new TrimResult { Status = CleanStatus.Failed };
            }
        }

        internal static TrimResult DecodeDeepCleanStatus(int status)
        {
            if ((status & unchecked((int)0xffff0000)) != HelperExitMarker)
                return new TrimResult { Status = CleanStatus.Failed };
            TrimResult result = new TrimResult();
            result.TrimmedCount = status & HelperCountMask;
            result.ClearedSystemCache = (status & HelperCacheFlag) != 0;
            result.ClearedStandbyList = (status & HelperStandbyFlag) != 0;
            return result;
        }

        private static ProcessIdentity ReadIdentity(int pid, string expectedName)
        {
            if (pid <= 4) return null;
            using (SafeProcessHandle handle = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid))
            {
                ProcessIdentity identity = ReadIdentity(handle, pid);
                if (identity == null || (expectedName != null && !string.Equals(expectedName,
                    Path.GetFileNameWithoutExtension(identity.ImagePath), StringComparison.OrdinalIgnoreCase))) return null;
                return identity;
            }
        }

        private static ProcessIdentity ReadIdentity(SafeProcessHandle handle, int pid)
        {
            ulong ignored;
            return ReadIdentity(handle, pid, out ignored);
        }

        private static ProcessIdentity ReadIdentity(SafeProcessHandle handle, int pid, out ulong cpuTicks)
        {
            cpuTicks = 0;
            if (handle == null || handle.IsInvalid) return null;
            NativeMethods.FILETIME created, exited, kernel, user;
            uint exitCode;
            if (!NativeMethods.GetProcessTimes(handle, out created, out exited, out kernel, out user) ||
                !NativeMethods.GetExitCodeProcess(handle, out exitCode) || exitCode != 259) return null;
            cpuTicks = kernel.ToUInt64() + user.ToUInt64();
            StringBuilder image = new StringBuilder(1024);
            int capacity = image.Capacity;
            if (!NativeMethods.QueryFullProcessImageName(handle, 0, image, ref capacity)) return null;
            return new ProcessIdentity(pid, created.ToUInt64(), image.ToString());
        }

        private static bool TokenMatchesUser(SafeProcessHandle process, SecurityIdentifier expectedUser)
        {
            if (process == null || process.IsInvalid || expectedUser == null) return false;
            const uint tokenQuery = 0x0008;
            SafeAccessTokenHandle token;
            if (!NativeMethods.OpenProcessToken(process, tokenQuery, out token)) return false;
            using (token)
            {
                try
                {
                    using (WindowsIdentity identity = new WindowsIdentity(token.DangerousGetHandle()))
                        return expectedUser.Equals(identity.User);
                }
                catch (System.Security.SecurityException) { return false; }
                catch (ArgumentException) { return false; }
            }
        }

        private static bool CanModifyProcess(SafeProcessHandle process, int pid, SecurityIdentifier user, uint session)
        {
            bool critical;
            uint processSession;
            return NativeMethods.IsProcessCritical(process, out critical) && !critical &&
                NativeMethods.ProcessIdToSessionId((uint)pid, out processSession) && processSession == session &&
                TokenMatchesUser(process, user);
        }

        public static string FormatMB(double mb)
        {
            string sign = mb < 0 ? "-" : "+";
            mb = Math.Abs(mb);
            if (mb >= 1024.0)
            {
                return string.Format("{0}{1:0.00} GB", sign, mb / 1024.0);
            }
            return string.Format("{0}{1:0} MB", sign, mb);
        }

        internal static bool TryEndProcess(ProcessIdentity confirmed, out string error)
        {
            error = Strings.MsgTargetUnavailable;
            if (confirmed == null || confirmed.Pid <= 4 || IsProtectedName(Path.GetFileNameWithoutExtension(confirmed.ImagePath)))
                return false;

            using (Process current = Process.GetCurrentProcess())
            using (WindowsIdentity user = WindowsIdentity.GetCurrent())
            using (SafeProcessHandle target = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION | NativeMethods.PROCESS_TERMINATE, false, confirmed.Pid))
            {
                if (confirmed.Pid == current.Id || !confirmed.Matches(ReadIdentity(target, confirmed.Pid))) return false;
                if (!CanModifyProcess(target, confirmed.Pid, user.User, (uint)current.SessionId))
                {
                    error = Strings.MsgProtected;
                    return false;
                }
                if (!NativeMethods.TerminateProcess(target, 1))
                {
                    error = Strings.MsgTargetUnavailable;
                    return false;
                }
            }
            error = string.Empty;
            return true;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            if (bytes >= 1073741824L)
            {
                return string.Format("{0:0.00} GB", bytes / 1073741824.0);
            }
            if (bytes >= 1048576L)
            {
                return string.Format("{0:0} MB", bytes / 1048576.0);
            }
            return string.Format("{0:0} KB", bytes / 1024.0);
        }
    }
}
