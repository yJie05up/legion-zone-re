using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace LegionModeControl
{
    public enum ThemePreference
    {
        Auto = 0,
        Dark = 1,
        Light = 2
    }

    public sealed class AppSettings
    {
        public ThemePreference ThemeMode { get; set; }
        public bool MinimizeToTray { get; set; }
        public bool PopoverMode { get; set; }
        public bool OsdEnabled { get; set; }
        public bool HotkeysEnabled { get; set; }
        public bool AutoPowerRuleEnabled { get; set; }
        public uint OnBatteryTarget { get; set; }
        public uint OnAcTarget { get; set; }

        public AppSettings()
        {
            ThemeMode = ThemePreference.Auto;
            MinimizeToTray = true;
            PopoverMode = true;
            OsdEnabled = true;
            HotkeysEnabled = true;
            AutoPowerRuleEnabled = false;
            OnBatteryTarget = 1;
            OnAcTarget = 224;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.ThemeMode = ThemeMode;
            copy.MinimizeToTray = MinimizeToTray;
            copy.PopoverMode = PopoverMode;
            copy.OsdEnabled = OsdEnabled;
            copy.HotkeysEnabled = HotkeysEnabled;
            copy.AutoPowerRuleEnabled = AutoPowerRuleEnabled;
            copy.OnBatteryTarget = OnBatteryTarget;
            copy.OnAcTarget = OnAcTarget;
            return copy;
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            string path = LegionPaths.SettingsPath;
            try
            {
                if (!File.Exists(path)) return s;
                string[] lines = File.ReadAllLines(path, new UTF8Encoding(false));
                Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < lines.Length; i++)
                {
                    string raw = lines[i].Trim();
                    if (raw.Length == 0 || raw[0] == '#') continue;
                    int idx = raw.IndexOf('=');
                    if (idx > 0)
                    {
                        d[raw.Substring(0, idx).Trim()] = raw.Substring(idx + 1).Trim();
                    }
                }

                string val;
                if (d.TryGetValue("themeMode", out val))
                {
                    ThemePreference tp;
                    if (Enum.TryParse<ThemePreference>(val, true, out tp))
                    {
                        s.ThemeMode = tp;
                    }
                }
                s.MinimizeToTray = ParseBool(d, "minimizeToTray", s.MinimizeToTray);
                s.PopoverMode = ParseBool(d, "popoverMode", s.PopoverMode);
                s.OsdEnabled = ParseBool(d, "osdEnabled", s.OsdEnabled);
                s.HotkeysEnabled = ParseBool(d, "hotkeysEnabled", s.HotkeysEnabled);
                s.AutoPowerRuleEnabled = ParseBool(d, "autoPowerRuleEnabled", s.AutoPowerRuleEnabled);

                uint bat = ParseSupportedTarget(d, "onBatteryTarget", s.OnBatteryTarget);
                uint ac = ParseSupportedTarget(d, "onAcTarget", s.OnAcTarget);
                s.OnBatteryTarget = bat;
                s.OnAcTarget = ac;
            }
            catch
            {
                // Fall back to safe defaults on corrupt config
            }
            return s;
        }

        public void Save()
        {
            uint bat = ModeDescriptor.IsSupportedTarget(OnBatteryTarget) ? OnBatteryTarget : 1u;
            uint ac = ModeDescriptor.IsSupportedTarget(OnAcTarget) ? OnAcTarget : 224u;

            string path = LegionPaths.SettingsPath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("version=1");
            sb.AppendLine("themeMode=" + ThemeMode.ToString());
            sb.AppendLine("minimizeToTray=" + (MinimizeToTray ? "true" : "false"));
            sb.AppendLine("popoverMode=" + (PopoverMode ? "true" : "false"));
            sb.AppendLine("osdEnabled=" + (OsdEnabled ? "true" : "false"));
            sb.AppendLine("hotkeysEnabled=" + (HotkeysEnabled ? "true" : "false"));
            sb.AppendLine("autoPowerRuleEnabled=" + (AutoPowerRuleEnabled ? "true" : "false"));
            sb.AppendLine("onBatteryTarget=" + bat.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("onAcTarget=" + ac.ToString(CultureInfo.InvariantCulture));

            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            File.Move(tempPath, path);
        }

        private static bool ParseBool(Dictionary<string, string> d, string key, bool fallback)
        {
            string val;
            bool b;
            if (d.TryGetValue(key, out val) && bool.TryParse(val, out b))
            {
                return b;
            }
            return fallback;
        }

        private static uint ParseSupportedTarget(Dictionary<string, string> d, string key, uint fallback)
        {
            string val;
            uint u;
            if (d.TryGetValue(key, out val) && uint.TryParse(val, NumberStyles.None, CultureInfo.InvariantCulture, out u))
            {
                if (ModeDescriptor.IsSupportedTarget(u)) return u;
            }
            return fallback;
        }
    }

    public sealed class TaskLauncherResult
    {
        public bool Success { get; set; }
        public bool Installed { get; set; }
        public string Message { get; set; }
        public string ShortcutPath { get; set; }
    }

    /// <summary>
    /// Explicit opt-in helper for creating a non-startup on-demand HIGHEST scheduled task
    /// and a desktop launcher shortcut so users do not get prompted by UAC every time.
    /// NEVER called automatically on startup.
    /// </summary>
    public static class TaskLauncherHelper
    {
        public const string TaskName = "LegionModeControl";
        public const string ShortcutFileName = "Legion 性能控制.lnk";
        public const string FallbackCmdFileName = "Legion 性能控制.cmd";

        public static string GetShortcutPath()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Path.Combine(desktop, ShortcutFileName);
        }

        public static string GetFallbackCmdPath()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Path.Combine(desktop, FallbackCmdFileName);
        }

        public static bool IsTaskInstalled()
        {
            try
            {
                string output;
                int code = RunSchtasks("/Query /TN \"" + TaskName + "\"", out output);
                return code == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsShortcutInstalled()
        {
            try
            {
                return File.Exists(GetShortcutPath()) || File.Exists(GetFallbackCmdPath());
            }
            catch
            {
                return false;
            }
        }

        public static TaskLauncherResult InstallNoUacLauncher(string exePath)
        {
            TaskLauncherResult res = new TaskLauncherResult();
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            {
                res.Success = false;
                res.Installed = IsTaskInstalled();
                res.Message = "未找到可执行文件路径: " + (exePath ?? "<null>");
                return res;
            }

            string fullExePath = Path.GetFullPath(exePath);
            string workDir = Path.GetDirectoryName(fullExePath);
            string xmlPath = Path.Combine(Path.GetTempPath(), "legion-mode-task-" + Guid.NewGuid().ToString("N") + ".xml");

            try
            {
                string xml = BuildTaskXml(fullExePath, workDir);
                File.WriteAllText(xmlPath, xml, Encoding.Unicode);

                string schOutput;
                int code = RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + xmlPath + "\" /F", out schOutput);
                if (code != 0)
                {
                    res.Success = false;
                    res.Installed = IsTaskInstalled();
                    res.Message = "创建计划任务失败: " + (string.IsNullOrEmpty(schOutput) ? ("exit " + code) : schOutput.Trim());
                    return res;
                }

                string shortcut = CreateDesktopShortcut(fullExePath);
                res.Success = true;
                res.Installed = true;
                res.ShortcutPath = shortcut;
                res.Message = "已创建免 UAC 桌面启动器（无开机自启，仅按需触发）";
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.Installed = IsTaskInstalled();
                res.Message = "安装免 UAC 启动器失败: " + LegionWmiClient.UnwrapError(ex);
                return res;
            }
            finally
            {
                try { if (File.Exists(xmlPath)) File.Delete(xmlPath); } catch { }
            }
        }

        public static TaskLauncherResult UninstallNoUacLauncher()
        {
            TaskLauncherResult res = new TaskLauncherResult();
            try
            {
                string schOutput;
                int code = RunSchtasks("/Delete /TN \"" + TaskName + "\" /F", out schOutput);

                try
                {
                    string lnk = GetShortcutPath();
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
                catch { }
                try
                {
                    string cmd = GetFallbackCmdPath();
                    if (File.Exists(cmd)) File.Delete(cmd);
                }
                catch { }

                bool stillInstalled = IsTaskInstalled();
                res.Installed = stillInstalled;
                res.Success = !stillInstalled;
                res.Message = res.Success
                    ? "已移除免 UAC 计划任务与桌面快捷方式"
                    : ("移除计划任务失败: " + (string.IsNullOrEmpty(schOutput) ? ("exit " + code) : schOutput.Trim()));
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.Installed = IsTaskInstalled();
                res.Message = "移除失败: " + LegionWmiClient.UnwrapError(ex);
                return res;
            }
        }

        private static string BuildTaskXml(string exePath, string workDir)
        {
            string escapedExe = EscapeXml(exePath);
            string escapedDir = EscapeXml(workDir);
            return
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Description>On-demand elevated launcher for Legion Mode Control (no auto-start).</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers />\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <LogonType>InteractiveToken</LogonType>\r\n" +
                "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <IdleSettings>\r\n" +
                "      <StopOnIdleEnd>false</StopOnIdleEnd>\r\n" +
                "      <RestartOnIdle>false</RestartOnIdle>\r\n" +
                "    </IdleSettings>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <WakeToRun>false</WakeToRun>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>7</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>" + escapedExe + "</Command>\r\n" +
                "      <WorkingDirectory>" + escapedDir + "</WorkingDirectory>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>\r\n";
        }

        private static string EscapeXml(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace("&", "&amp;")
                    .Replace("<", "&lt;")
                    .Replace(">", "&gt;")
                    .Replace("\"", "&quot;")
                    .Replace("'", "&apos;");
        }

        private static string CreateDesktopShortcut(string exePath)
        {
            string lnkPath = GetShortcutPath();
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType != null)
                {
                    object shell = Activator.CreateInstance(shellType);
                    object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                    Type scType = shortcut.GetType();
                    scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { "schtasks.exe" });
                    scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { "/Run /TN \"" + TaskName + "\"" });
                    scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(exePath) });
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
                    scType.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, shortcut, new object[] { 7 });
                    scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "Legion 性能控制 (免 UAC 启动)" });
                    scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                    return lnkPath;
                }
            }
            catch { }

            string cmdPath = GetFallbackCmdPath();
            string cmdContent = "@echo off\r\nschtasks /Run /TN \"" + TaskName + "\" >nul 2>&1\r\n";
            File.WriteAllText(cmdPath, cmdContent, Encoding.Default);
            return cmdPath;
        }

        private static int RunSchtasks(string arguments, out string output)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = "schtasks.exe";
            psi.Arguments = arguments;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;

            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                output = string.IsNullOrEmpty(stderr) ? stdout : (stdout + "\n" + stderr);
                return p.ExitCode;
            }
        }
    }
}
