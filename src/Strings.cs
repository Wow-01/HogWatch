using System;

namespace HogWatch
{
    public enum AppLanguage
    {
        ZhCN = 0,
        EnUS = 1
    }

    public static class Strings
    {
        public static AppLanguage Current { get; set; }

        static Strings()
        {
            Current = AppLanguage.ZhCN;
        }

        private static bool IsEn { get { return Current == AppLanguage.EnUS; } }

        public static string AppName { get { return "HogWatch"; } }

        // Status badges
        public static string StatusHealthy { get { return IsEn ? "Healthy" : "健康"; } }
        public static string StatusElevated { get { return IsEn ? "Elevated" : "偏高"; } }
        public static string StatusCritical { get { return IsEn ? "OOM Risk" : "OOM 高危"; } }

        // Menu
        public static string MenuOpenDetails { get { return IsEn ? "Open Details" : "打开详情面板"; } }
        public static string MenuTrimMemory { get { return IsEn ? "Gentle Clean" : "温和释放内存"; } }
        public static string MenuDeepClean { get { return IsEn ? "Deep Clean" : "深度释放内存"; } }
        public static string MenuTaskManager { get { return IsEn ? "Open Task Manager" : "打开任务管理器"; } }
        public static string MenuSkin { get { return IsEn ? "Skin Theme" : "界面皮肤"; } }
        public static string SkinFluent { get { return IsEn ? "Fluent 2 (Win11 Glass)" : "Fluent 2 · Win11 原生磨砂"; } }
        public static string SkinBento { get { return IsEn ? "Bento (iStat Telemetry)" : "Bento · 精密遥测卡片"; } }
        public static string SkinSwiss { get { return IsEn ? "Swiss (Industrial Matrix)" : "Swiss · 瑞士精密仪表"; } }
        public static string MenuLanguage { get { return IsEn ? "Language / 语言" : "界面语言 / Language"; } }
        public static string LangZh { get { return "简体中文"; } }
        public static string LangEn { get { return "English"; } }
        public static string MenuFormat { get { return IsEn ? "Compact Format" : "简略态格式"; } }
        public static string FmtPercent { get { return IsEn ? "Percent (RAM 66%)" : "百分比 (RAM 66%)"; } }
        public static string FmtUsedGB { get { return IsEn ? "Used GB (RAM 10.3G)" : "已用容量 (RAM 10.3G)"; } }
        public static string FmtBoth { get { return IsEn ? "Both (66% · 10.3G)" : "双显 (66% · 10.3G)"; } }
        public static string MenuHostMode { get { return IsEn ? "Display Mode" : "显示位置模式"; } }
        public static string ModeBoth { get { return IsEn ? "Taskbar Widget + Tray Icon" : "任务栏右侧 + 托盘图标"; } }
        public static string ModeTaskbar { get { return IsEn ? "Taskbar Widget Only" : "仅任务栏右侧"; } }
        public static string ModeTray { get { return IsEn ? "System Tray Only" : "仅系统托盘图标"; } }
        public static string MenuPosition { get { return IsEn ? "Nudge Position" : "任务栏位置微调"; } }
        public static string PosLeft { get { return IsEn ? "Move Left 12px" : "向左移 12px"; } }
        public static string PosRight { get { return IsEn ? "Move Right 12px" : "向右移 12px"; } }
        public static string PosReset { get { return IsEn ? "Reset Position" : "重置默认位置"; } }
        public static string MenuAlerts { get { return IsEn ? "High-Memory OOM Alerts" : "高水位 OOM 预警通知"; } }
        public static string MenuAutoStart { get { return IsEn ? "Start with Windows" : "开机自动启动"; } }
        public static string MenuSettings { get { return IsEn ? "Settings..." : "详细设置..."; } }
        public static string MenuExit { get { return IsEn ? "Exit HogWatch" : "退出 HogWatch"; } }

        // Flyout labels
        public static string PhysicalRam { get { return IsEn ? "Physical RAM" : "物理内存"; } }
        public static string CommitRedline { get { return IsEn ? "Commit Limit" : "提交红线"; } }
        public static string CommitShort { get { return IsEn ? "Commit" : "已提交"; } }
        public static string AvailableFmt { get { return IsEn ? "Avail {0:0.0} GB" : "可用 {0:0.0} GB"; } }
        public static string HeadroomFmt { get { return IsEn ? "Free {0:0.0} GB" : "余量 {0:0.0} GB"; } }
        public static string CacheFmt { get { return IsEn ? "Cache {0:0.0}G" : "缓存 {0:0.0}G"; } }
        public static string TrendTitle { get { return IsEn ? "60s Telemetry" : "近期内存走势"; } }
        public static string TrendLegendFmt { get { return IsEn ? "— RAM · -- Commit · CPU {0:0}%" : "— 物理 · -- 提交 · CPU {0:0}%"; } }
        public static string TopHogsTitle { get { return IsEn ? "{0} groups · Click to expand" : "{0} 个进程组 · 点击展开 PID"; } }
        public static string SortCommit { get { return IsEn ? "Commit ▾" : "按提交 ▾"; } }
        public static string SortPhysical { get { return IsEn ? "Physical ▾" : "按物理 ▾"; } }
        public static string BtnTrim { get { return IsEn ? "Gentle Clean" : "温和释放内存"; } }
        public static string BtnDeepTrim { get { return IsEn ? "Deep Clean" : "深度释放内存"; } }
        public static string BtnMovePill { get { return IsEn ? "Move Icon" : "移动图标"; } }
        public static string BtnMoveDone { get { return IsEn ? "Done" : "完成"; } }
        public static string BtnResetPos { get { return IsEn ? "Reset" : "复位"; } }
        public static string MoveBarHint { get { return IsEn ? "Drag taskbar icon or nudge:" : "直接拖动任务栏图标，或微调:"; } }
        public static string TagSystem { get { return IsEn ? "SYS" : "系统"; } }
        public static string TagKill { get { return IsEn ? "End" : "结束"; } }
        public static string TagKillSwiss { get { return IsEn ? "KILL" : "结束"; } }
        public static string SwissRamHeader { get { return IsEn ? "PHYSICAL RAM" : "物理内存 · RAM"; } }
        public static string SwissCommitHeader { get { return IsEn ? "COMMIT LIMIT" : "提交上限 · CMT"; } }
        public static string SwissRamMatrix { get { return IsEn ? "RAM MATRIX [20-SEG]" : "RAM 矩阵 [20格]"; } }
        public static string SwissCommitRedline { get { return IsEn ? "COMMIT REDLINE" : "COMMIT 红线"; } }
        public static string SwissTelemetry { get { return IsEn ? "TELEMETRY 60S" : "60秒 走势遥测"; } }
        public static string SwissProcMetaFmt { get { return IsEn ? "CPU {0:0}% · PROC {1}" : "CPU {0:0}% · {1} 进程"; } }
        public static string SwissTopGroups { get { return IsEn ? "{0} GROUPS [CLICK +]" : "{0} 个进程组 [点击 + 展开]"; } }
        public static string LangToggleLabel { get { return IsEn ? "中" : "EN"; } }
        public static string TipLangToggle { get { return IsEn ? "Switch to 简体中文" : "切换为 English"; } }
        public static string FooterMetaFmt { get { return IsEn ? "Cache {0:0.0} GB · {1} procs" : "缓存 {0:0.0} GB · {1} 进程"; } }
        public static string NowLabel { get { return IsEn ? "Now" : "现在"; } }
        public static string Sampling { get { return IsEn ? "Sampling..." : "正在采样..."; } }

        // Tooltips & feedback
        public static string TipSkin { get { return IsEn ? "Switch Skin (Fluent 2 / Bento / Swiss)" : "切换皮肤 (Fluent 2 / Bento / Swiss)"; } }
        public static string TipPin { get { return IsEn ? "Pin panel open" : "固定面板"; } }
        public static string TipUnpin { get { return IsEn ? "Unpin panel" : "取消固定"; } }
        public static string TipRefresh { get { return IsEn ? "Refresh (F5)" : "立即刷新 (F5)"; } }
        public static string TipTaskMgr { get { return IsEn ? "Task Manager" : "打开任务管理器"; } }
        public static string TipSettings { get { return IsEn ? "Settings" : "详细设置"; } }
        public static string TipClose { get { return IsEn ? "Close (Esc)" : "收起面板 (Esc)"; } }
        public static string TipSort { get { return IsEn ? "Toggle sort: Commit vs Physical RAM" : "切换排序：按已提交(Commit) / 按物理内存"; } }
        public static string TipTrim { get { return IsEn ? "Trim up to 8 quiet background processes (64 MB or more, no admin)" : "整理最多 8 个低活动后台进程（工作集至少 64 MB，免管理员权限）"; } }
        public static string TipDeepTrim { get { return IsEn ? "Trim larger background processes (16 MB or more) and clear file cache and standby list (UAC)" : "整理后台进程（工作集至少 16 MB），尝试清理文件缓存和待机列表（需管理员 UAC）"; } }
        public static string TipMovePill { get { return IsEn ? "Unlock direct dragging & nudging of the taskbar icon" : "解锁任务栏缩略图标位置调整（支持直接左键拖动或微调）"; } }
        public static string TipRowExpand { get { return IsEn ? "Click to expand / collapse child PIDs" : "点击展开 / 收起该应用的子进程 PID 明细"; } }
        public static string TipKill { get { return IsEn ? "End process (with confirmation)" : "结束进程（将弹出二次确认）"; } }
        public static string MsgMoveUnlocked { get { return IsEn ? "Drag taskbar icon directly to reposition" : "已解锁：可直接左键拖动任务栏图标，或用下方微调"; } }
        public static string MsgMoveLocked { get { return IsEn ? "Taskbar icon position saved" : "任务栏图标位置已锁定保存"; } }

        public static string MsgPinned { get { return IsEn ? "Panel pinned" : "已固定详情面板"; } }
        public static string MsgUnpinned { get { return IsEn ? "Panel unpinned" : "已取消固定"; } }
        public static string MsgRefreshed { get { return IsEn ? "Metrics refreshed" : "已刷新内存与进程"; } }
        public static string MsgProtected { get { return IsEn ? "Process is protected or outside your session." : "该进程受保护或不属于当前用户会话。"; } }
        public static string MsgTargetUnavailable { get { return IsEn ? "The confirmed process is unavailable." : "已确认的进程已退出、已变化或无法访问。"; } }
        public static string BtnCleaning { get { return IsEn ? "Cleaning…" : "正在清理…"; } }
        public static string MsgNoneTrimmed { get { return IsEn ? "No working sets trimmed. Available RAM {0}." : "本次未修剪工作集。可用内存变化 {0}。"; } }
        public static string MsgGentleCleaning { get { return IsEn ? "Trimming background working sets…" : "正在整理后台进程的工作集…"; } }
        public static string MsgTrimmedFmt { get { return IsEn ? "Trimmed {0} processes. Available RAM change: {1}." : "已整理 {0} 个进程。可用物理内存变化 {1}。"; } }
        public static string MsgDeepCleaning { get { return IsEn ? "Deep clean in progress. Approve UAC if prompted." : "正在深度释放内存。如出现 UAC 提示，请确认。"; } }
        public static string MsgDeepCleanWaiting { get { return IsEn ? "Deep clean is still running after 30 seconds." : "深度释放已用时 30 秒，仍在运行。"; } }
        public static string MsgDeepCleanResultFmt { get { return IsEn ? "Trimmed {0} · RAM {1} · Cache {2} · Standby {3}" : "整理 {0} 个 · 可用内存 {1} · 缓存{2} · 待机{3}"; } }
        public static string MsgDeepCleanCancelled { get { return IsEn ? "UAC cancelled. Deep clean skipped." : "已取消管理员授权，深度释放未执行。"; } }
        public static string MsgCleanFailed { get { return IsEn ? "Memory clean did not return a valid result." : "内存清理未返回有效结果。"; } }
        public static string StatusSucceeded { get { return IsEn ? "OK" : "成功"; } }
        public static string StatusUnavailable { get { return IsEn ? "N/A" : "未清理"; } }
        public static string ValueUnavailable { get { return IsEn ? "unavailable" : "不可用"; } }
        public static string MsgSettingsSaveFailed { get { return IsEn ? "Could not save settings.ini." : "无法保存 settings.ini。"; } }
        public static string MsgAutoStartFailed { get { return IsEn ? "Could not change the sign-in setting." : "无法修改开机自启设置。"; } }
        public static string MsgTaskManagerFailed { get { return IsEn ? "Could not open Windows Task Manager." : "无法打开 Windows 任务管理器。"; } }
        public static string MsgKilledPidFmt { get { return IsEn ? "Requested termination of {0} (PID {1})." : "已请求结束 {0}（PID {1}）。"; } }
        public static string MsgKillFailedFmt { get { return IsEn ? "Could not end process. {0}" : "无法结束进程。{0}"; } }
        public static string MsgKilledGroupFmt { get { return IsEn ? "Requested termination of {0} {1} processes." : "已请求结束 {0} 个 {1} 进程。"; } }
        public static string MsgKilledGroupPartialFmt { get { return IsEn ? "Requested termination of {0} {1} processes. Skipped {2}." : "已请求结束 {0} 个 {1} 进程，跳过 {2} 个。"; } }

        public static string ConfirmKillPidFmt
        {
            get
            {
                return IsEn
                    ? "End this single process?\n\nProcess: {0} (PID: {1})\n\nMake sure it is not an active task with unsaved work."
                    : "确认结束单个进程？\n\n进程：{0} (PID: {1})\n\n请确认该进程不是正在执行的任务，以免丢失未保存数据。";
            }
        }

        public static string ConfirmKillGroupFmt
        {
            get
            {
                return IsEn
                    ? "End the {1} selected instances of {0}?\n\nExpand the group to inspect individual PIDs. Unsaved work may be lost."
                    : "确认结束「{0}」当前选中的 {1} 个实例？\n\n可先展开本组查看单个 PID。结束进程可能丢失未保存的工作。";
            }
        }

        public static string ConfirmTitle { get { return IsEn ? "HogWatch - Confirm End Process" : "HogWatch - 结束进程确认"; } }

        public static string WidgetTooltipFmt
        {
            get
            {
                return IsEn
                    ? "RAM: {0:0.0} / {1:0.0} GB ({2:0}%)\nCommit: {3:0.0} / {4:0.0} GB ({5:0}%, free {6:0.0} GB)\nLeft-click: Details · Shift+Drag: Move · Right-click: Menu"
                    : "物理内存: {0:0.0} / {1:0.0} GB ({2:0}%)\n已提交: {3:0.0} / {4:0.0} GB ({5:0}%，剩余 {6:0.0} GB)\n左键详情 · Shift+拖动微调位置 · 右键菜单";
            }
        }

        public static string AlertTitle { get { return IsEn ? "HogWatch · High Memory OOM Risk" : "HogWatch · 内存高危 OOM 预警"; } }
        public static string AlertBodyFmt
        {
            get
            {
                return IsEn
                    ? "RAM {0:0}% (free {1:0.0} GB) | Commit {2:0}% (free {3:0.0} GB)"
                    : "物理内存 {0:0}%（剩 {1:0.0} GB）| 提交 {2:0}%（剩 {3:0.0} GB）";
            }
        }
        public static string AlertTopFmt { get { return IsEn ? "Top processes: {0}" : "Top 进程：{0}"; } }
        public static string TrimBalloonTitle { get { return IsEn ? "HogWatch · Gentle Clean" : "HogWatch · 温和释放"; } }
        public static string DeepCleanBalloonTitle { get { return IsEn ? "HogWatch · Deep Clean" : "HogWatch · 深度释放"; } }

        // Settings Form
        public static string SetShowAlertProcessNames { get { return IsEn ? "Show process names in OOM notifications" : "在 OOM 预警通知中显示进程名称"; } }
        public static string SettingsTitle { get { return IsEn ? "HogWatch - Settings" : "HogWatch - 设置"; } }
        public static string SetSkin { get { return IsEn ? "Visual Skin:" : "界面皮肤："; } }
        public static string SetLanguage { get { return IsEn ? "Interface Language:" : "界面语言："; } }
        public static string SetFormat { get { return IsEn ? "Compact Format:" : "简略态显示格式："; } }
        public static string SetMode { get { return IsEn ? "Display Mode:" : "显示载体模式："; } }
        public static string SetOffset { get { return IsEn ? "Taskbar X Offset (px):" : "任务栏水平偏移 (px)："; } }
        public static string SetWarn { get { return IsEn ? "RAM Warning (%):" : "物理内存黄色预警 (%)："; } }
        public static string SetCrit { get { return IsEn ? "RAM Critical (%):" : "物理内存红色预警 (%)："; } }
        public static string SetCommit { get { return IsEn ? "Commit OOM Alert (%):" : "Commit OOM 预警 (%)："; } }
        public static string SetFreeGB { get { return IsEn ? "Low Free RAM (GB):" : "可用物理内存低于 (GB)："; } }
        public static string SetCooldown { get { return IsEn ? "Alert Cooldown (sec):" : "预警通知冷却 (秒)："; } }
        public static string SetRefresh { get { return IsEn ? "Refresh Interval (ms):" : "采样刷新间隔 (毫秒)："; } }
        public static string SetCommitOverride { get { return IsEn ? "Switch taskbar label to red CMT xx% on Commit alert" : "Commit 高危时任务栏自动切红字警示 (CMT xx%)"; } }
        public static string SetEnableAlerts { get { return IsEn ? "Enable high-memory OOM desktop notifications" : "启用高水位 OOM 桌面气泡预警"; } }
        public static string SetAutoStart { get { return IsEn ? "Launch HogWatch on Windows startup" : "开机自动启动 HogWatch"; } }
        public static string BtnSave { get { return IsEn ? "Save & Apply" : "保存并应用"; } }
        public static string BtnCancel { get { return IsEn ? "Cancel" : "取消"; } }
    }
}
