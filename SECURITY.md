# Security Policy / 安全策略

## Permissions and local data

- HogWatch runs with the invoking user's permissions (`asInvoker`). The application has no telemetry, update client or network endpoints. Its Win32 imports are resolved from the Windows system directory.
- HogWatch checks that the taskbar and the desktop shell share a process before creating a child window on the taskbar. The control runs in HogWatch and uses its own window procedure. It requires no DLL injection or administrator rights. A standalone overlay is used if hosting fails.
- The process list reads window titles only for the expanded group and clears its list on close. Desktop alerts show memory figures by default. The settings dialog lets users opt in to process names in notifications. The CI self-test report contains pass/fail results.
- Ending a process requires confirmation. HogWatch verifies the confirmed PID, creation time and executable path on the handle used for termination. It rejects protected processes and processes outside the current user session. Group termination is available only for verified instances of a single executable image.
- Deep Clean requests UAC as needed for a one-shot helper. The helper checks that the specified caller is running from the same executable path in the same interactive session. It sends its status back through its process exit code. It accepts no output path and creates no result file. Background working-set trimming is limited to the same user and interactive session. The helper also attempts system file-cache and standby-list operations.
- Portable preferences are written to `settings.ini` beside the application. Optional sign-in startup uses the current user's Windows Run key.

## Release and disclosure

Official release binaries are unsigned. GitHub Actions builds the assets and publishes SHA-256 checksums for integrity verification.

Report vulnerabilities privately through **Security → Advisories → Report a vulnerability**. Include the version and impact. Remove usernames, window titles and other personal details from attachments before sending them.

Before the first public push, use a repository-specific commit identity with your GitHub-provided `noreply` email if you want to keep your personal email private. Enable **Private vulnerability reporting** in the public repository's settings before announcing a release.

## 中文说明

程序默认以当前用户权限运行，无遥测或更新请求。HogWatch 在核对任务栏与桌面外壳属于同一进程后，在任务栏内创建自己的子窗口。控件由 HogWatch 进程处理，无需注入 DLL 或提权。创建失败时回退到独立悬浮窗。进程窗口标题只在本机详情里显示，通知默认仅包含内存数据。结束进程需要确认，程序会核对进程身份并保护系统关键进程。深度释放按需请求 UAC，助手仅通过退出码返回结果。

发现漏洞时，请通过 GitHub 的私密漏洞报告入口提交，并先遮盖附件里的用户名、窗口标题等个人信息。
