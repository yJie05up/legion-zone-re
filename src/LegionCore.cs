using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace LegionModeControl
{
    public struct ModeState
    {
        public uint Thermal;
        public uint SmartFan;
        public uint Charge;

        public ModeState(uint thermal, uint smartFan, uint charge)
        {
            Thermal = thermal;
            SmartFan = smartFan;
            Charge = charge;
        }

        public uint Effective
        {
            get { return Charge == 1 ? SmartFan : Thermal; }
        }

        public bool IsAligned
        {
            get { return Thermal == SmartFan; }
        }

        public bool IsSupportedEffective
        {
            get { return ModeDescriptor.IsSupportedTarget(Effective); }
        }

        public string RawSummary
        {
            get
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "ThermalMode {0}   SmartFanMode {1}   PowerCharge {2}",
                    Thermal, SmartFan, Charge);
            }
        }

        public string ToCliLine(string prefix)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} thermal={1} ({2}), smartFan={3} ({4}), powerCharge={5}, effective={6} ({7})",
                prefix,
                Thermal, ModeDescriptor.GetEnglishName(Thermal),
                SmartFan, ModeDescriptor.GetEnglishName(SmartFan),
                Charge,
                Effective, ModeDescriptor.GetEnglishName(Effective));
        }
    }

    public sealed class ModeDescriptor
    {
        public uint Value { get; private set; }
        public string Key { get; private set; }
        public string ChineseName { get; private set; }
        public string ShortChineseName { get; private set; }
        public string EnglishName { get; private set; }
        public string Subtitle { get; private set; }
        public string HotkeyHint { get; private set; }

        private ModeDescriptor(
            uint value,
            string key,
            string chineseName,
            string shortChineseName,
            string englishName,
            string subtitle,
            string hotkeyHint)
        {
            Value = value;
            Key = key;
            ChineseName = chineseName;
            ShortChineseName = shortChineseName;
            EnglishName = englishName;
            Subtitle = subtitle;
            HotkeyHint = hotkeyHint;
        }

        private static readonly ModeDescriptor[] AllModes = new ModeDescriptor[]
        {
            new ModeDescriptor(1,   "quiet",       "安静模式", "安静", "quiet",       "低功耗 · 低噪声",          "Ctrl+Alt+1"),
            new ModeDescriptor(2,   "balanced",    "均衡模式", "均衡", "balanced",    "日常使用 · 自动平衡",      "Ctrl+Alt+2"),
            new ModeDescriptor(3,   "performance", "野兽模式", "野兽", "performance", "更高性能释放",             "Ctrl+Alt+3"),
            new ModeDescriptor(224, "extreme",     "超能模式", "超能", "extreme",     "满血性能 · 建议连接原装电源", "Ctrl+Alt+4")
        };

        private static readonly Dictionary<string, uint> KeyLookup = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            { "quiet", 1 },
            { "silent", 1 },
            { "balanced", 2 },
            { "balance", 2 },
            { "performance", 3 },
            { "beast", 3 },
            { "extreme", 224 }
        };

        public static IList<ModeDescriptor> All
        {
            get { return Array.AsReadOnly(AllModes); }
        }

        public static bool IsSupportedTarget(uint value)
        {
            return value == 1 || value == 2 || value == 3 || value == 224;
        }

        public static ModeDescriptor FindByValue(uint value)
        {
            for (int i = 0; i < AllModes.Length; i++)
            {
                if (AllModes[i].Value == value) return AllModes[i];
            }
            return null;
        }

        public static bool TryParseKey(string key, out uint value)
        {
            value = 0;
            if (string.IsNullOrEmpty(key)) return false;
            return KeyLookup.TryGetValue(key.Trim(), out value);
        }

        public static string GetChineseName(uint value)
        {
            ModeDescriptor desc = FindByValue(value);
            if (desc != null) return desc.ChineseName;
            if (value == 255) return "自定义模式";
            return "未知模式";
        }

        public static string GetShortChineseName(uint value)
        {
            ModeDescriptor desc = FindByValue(value);
            if (desc != null) return desc.ShortChineseName;
            if (value == 255) return "自定义";
            return "未知";
        }

        public static string GetEnglishName(uint value)
        {
            ModeDescriptor desc = FindByValue(value);
            if (desc != null) return desc.EnglishName;
            if (value == 255) return "custom";
            return "unknown";
        }
    }

    public enum ApplyOutcome
    {
        Success = 0,
        AlreadyAtTarget = 1,
        PowerGated = 2,
        ReadbackMismatch = 3,
        SnapshotMissing = 4,
        UnsupportedSnapshotMode = 5,
        Error = 6
    }

    public sealed class ApplyResult
    {
        public ApplyOutcome Outcome { get; set; }
        public uint Target { get; set; }
        public bool Restoring { get; set; }
        public ModeState? Before { get; set; }
        public ModeState? After { get; set; }
        public string Message { get; set; }
        public string RawError { get; set; }
        public string WriteDiagnostic { get; set; }

        public bool IsSuccess
        {
            get { return Outcome == ApplyOutcome.Success || Outcome == ApplyOutcome.AlreadyAtTarget; }
        }
    }

    public sealed class SnapshotInfo
    {
        public int Version { get; set; }
        public string SavedAt { get; set; }
        public uint Thermal { get; set; }
        public uint SmartFan { get; set; }
        public uint Charge { get; set; }
        public bool Exists { get; set; }
        public string FilePath { get; set; }

        public bool IsSupportedMode
        {
            get { return ModeDescriptor.IsSupportedTarget(SmartFan); }
        }
    }

    public static class LegionPaths
    {
        public static string DataDirectory
        {
            get
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(dir, "LegionMode");
            }
        }

        public static string SnapshotPath
        {
            get { return Path.Combine(DataDirectory, "snapshot.txt"); }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(DataDirectory, "settings.conf"); }
        }

        public static string TraceLogPath
        {
            get { return Path.Combine(DataDirectory, "gui-trace.log"); }
        }

        public static string ErrorLogPath
        {
            get { return Path.Combine(DataDirectory, "gui-error.log"); }
        }
    }

    public sealed class LegionWmiClient
    {
        public const string WmiNamespace = @"root\wmi";
        public const string GameZoneClass = "LENOVO_GAMEZONE_DATA";
        public const string OtherMethodClass = "LENOVO_OTHER_METHOD";

        public const int ReadbackPollAttempts = 15;
        public const int ReadbackPollIntervalMs = 180;

        public static bool IsElevated()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static string UnwrapError(Exception ex)
        {
            if (ex == null) return string.Empty;
            Exception e = ex;
            while (e.InnerException != null) e = e.InnerException;
            return e.Message;
        }

        public static ManagementScope ConnectWmiScope()
        {
            ConnectionOptions opts = new ConnectionOptions();
            opts.Impersonation = ImpersonationLevel.Impersonate;
            opts.EnablePrivileges = true;
            opts.Timeout = TimeSpan.FromSeconds(8);
            ManagementScope scope = new ManagementScope(@"\\.\" + WmiNamespace, opts);
            scope.Connect();
            return scope;
        }

        public static T WithWmiInstance<T>(string wmiClass, Func<ManagementObject, T> action)
        {
            ManagementScope scope = ConnectWmiScope();
            using (ManagementClass mc = new ManagementClass(scope, new ManagementPath(wmiClass), null))
            {
                mc.Get();
                using (ManagementObjectCollection instances = mc.GetInstances())
                {
                    List<ManagementObject> items = new List<ManagementObject>();
                    try
                    {
                        foreach (ManagementObject item in instances)
                        {
                            items.Add(item);
                        }
                        if (items.Count == 0)
                        {
                            throw new InvalidOperationException(string.Format("No {0} instance is available.", wmiClass));
                        }
                        ManagementObject target = items[items.Count - 1];
                        return action(target);
                    }
                    finally
                    {
                        for (int i = 0; i < items.Count; i++)
                        {
                            if (items[i] != null) items[i].Dispose();
                        }
                    }
                }
            }
        }

        public static uint InvokeReadUInt(ManagementObject instance, string methodName)
        {
            using (ManagementBaseObject result = instance.InvokeMethod(methodName, null, null))
            {
                if (result == null)
                {
                    throw new InvalidOperationException(methodName + " returned no result.");
                }
                object ret = null;
                object data = null;
                StringBuilder names = new StringBuilder();
                foreach (PropertyData p in result.Properties)
                {
                    names.Append(p.Name).Append(' ');
                    if (p.Name == "ReturnValue") ret = p.Value;
                    if (p.Name == "Data") data = p.Value;
                }
                if (ret != null && !Convert.ToBoolean(ret, CultureInfo.InvariantCulture))
                {
                    throw new InvalidOperationException(methodName + " returned false.");
                }
                if (data == null)
                {
                    throw new InvalidOperationException(methodName + " returned no Data (" + names.ToString().Trim() + ").");
                }
                return Convert.ToUInt32(data, CultureInfo.InvariantCulture);
            }
        }

        public static bool TryInvokeReadUInt(ManagementObject instance, string methodName, out uint value)
        {
            value = 0;
            try
            {
                value = InvokeReadUInt(instance, methodName);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string InvokeSetUInt(ManagementObject instance, string methodName, uint value)
        {
            using (ManagementBaseObject input = instance.GetMethodParameters(methodName))
            {
                if (input == null)
                {
                    throw new InvalidOperationException(methodName + " input parameters are unavailable.");
                }
                string paramName = "Data";
                bool hasData = false;
                string firstParam = null;
                foreach (PropertyData p in input.Properties)
                {
                    if (firstParam == null) firstParam = p.Name;
                    if (p.Name == "Data")
                    {
                        hasData = true;
                        break;
                    }
                }
                if (!hasData && firstParam != null) paramName = firstParam;
                input[paramName] = value;

                using (ManagementBaseObject result = instance.InvokeMethod(methodName, input, null))
                {
                    if (result == null) return "result-object=<absent>";
                    object ret = null;
                    StringBuilder names = new StringBuilder();
                    foreach (PropertyData p in result.Properties)
                    {
                        names.Append(p.Name).Append(' ');
                        if (p.Name == "ReturnValue") ret = p.Value;
                    }
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "properties={0} ReturnValue={1}",
                        names.ToString().Trim(),
                        ret == null ? "<absent>" : ret.ToString());
                }
            }
        }

        public static bool TryInvokeGetFeatureValue(ManagementObject otherInstance, uint featureId, out uint value)
        {
            value = 0;
            try
            {
                using (ManagementBaseObject input = otherInstance.GetMethodParameters("GetFeatureValue"))
                {
                    if (input == null) return false;
                    string idParam = "IDs";
                    bool hasIds = false;
                    string firstParam = null;
                    foreach (PropertyData p in input.Properties)
                    {
                        if (firstParam == null) firstParam = p.Name;
                        if (p.Name == "IDs")
                        {
                            hasIds = true;
                            break;
                        }
                    }
                    if (!hasIds && firstParam != null) idParam = firstParam;
                    input[idParam] = featureId;

                    using (ManagementBaseObject result = otherInstance.InvokeMethod("GetFeatureValue", input, null))
                    {
                        if (result == null) return false;
                        object ret = null;
                        object val = null;
                        foreach (PropertyData p in result.Properties)
                        {
                            if (p.Name == "ReturnValue") ret = p.Value;
                            if (p.Name == "Value" || p.Name == "Data")
                            {
                                if (val == null || p.Name == "Value") val = p.Value;
                            }
                        }
                        if (ret != null && !Convert.ToBoolean(ret, CultureInfo.InvariantCulture)) return false;
                        if (val == null) return false;
                        value = Convert.ToUInt32(val, CultureInfo.InvariantCulture);
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        public ModeState ReadState()
        {
            return WithWmiInstance(GameZoneClass, delegate(ManagementObject mo)
            {
                return ReadStateFromInstance(mo);
            });
        }

        private static ModeState ReadStateFromInstance(ManagementObject mo)
        {
            uint thermal = InvokeReadUInt(mo, "GetThermalMode");
            uint smartFan = InvokeReadUInt(mo, "GetSmartFanMode");
            uint charge = InvokeReadUInt(mo, "GetPowerChargeMode");
            return new ModeState(thermal, smartFan, charge);
        }

        public ApplyResult ApplyMode(uint target, bool restoring)
        {
            ApplyResult res = new ApplyResult();
            res.Target = target;
            res.Restoring = restoring;

            if (!ModeDescriptor.IsSupportedTarget(target))
            {
                if (target == 255)
                {
                    res.Outcome = restoring ? ApplyOutcome.UnsupportedSnapshotMode : ApplyOutcome.Error;
                    res.Message = "不支持自定义模式 255（已拒绝写入固件，请在 Lenovo Legion Zone 中调整）。";
                    res.RawError = "Mode 255 is excluded by safety whitelist.";
                }
                else
                {
                    res.Outcome = ApplyOutcome.Error;
                    res.Message = string.Format(CultureInfo.InvariantCulture, "不支持的目标模式值 {0}。", target);
                    res.RawError = "Target outside whitelist {1,2,3,224}.";
                }
                return res;
            }

            string targetName = ModeDescriptor.GetChineseName(target);
            try
            {
                return WithWmiInstance(GameZoneClass, delegate(ManagementObject mo)
                {
                    ModeState before = ReadStateFromInstance(mo);
                    res.Before = before;
                    res.After = before;

                    // PowerCharge gate applies to BOTH normal switch AND restore
                    if (before.Charge == 2 && (target == 3 || target == 224))
                    {
                        res.Outcome = ApplyOutcome.PowerGated;
                        res.Message = string.Format("请连接原装电源适配器后再切换到{0}（PowerCharge=2）。", targetName);
                        res.RawError = "Restricted power state (PowerCharge=2) blocks performance/extreme mode.";
                        return res;
                    }

                    if (!restoring)
                    {
                        SaveSnapshot(before, false);
                    }

                    if (before.Thermal == target && before.SmartFan == target && before.Effective == target)
                    {
                        res.Outcome = ApplyOutcome.AlreadyAtTarget;
                        res.Message = string.Format("已处于{0} · 无需重复写入", targetName);
                        return res;
                    }

                    // Write SmartFanMode; never treat result object null/value as success
                    res.WriteDiagnostic = InvokeSetUInt(mo, "SetSmartFanMode", target);

                    ModeState after = before;
                    bool verified = false;
                    for (int i = 0; i < ReadbackPollAttempts; i++)
                    {
                        Thread.Sleep(ReadbackPollIntervalMs);
                        after = ReadStateFromInstance(mo);
                        if (after.Thermal == target && after.SmartFan == target)
                        {
                            verified = true;
                            break;
                        }
                    }

                    res.After = after;
                    if (verified)
                    {
                        res.Outcome = ApplyOutcome.Success;
                        res.Message = (restoring ? "已恢复 · " : "已生效 · ") + targetName + "（双通道读回一致）";
                    }
                    else
                    {
                        res.Outcome = ApplyOutcome.ReadbackMismatch;
                        res.Message = "写入后读回不一致 · 请点刷新或恢复原始模式";
                        res.RawError = string.Format(
                            CultureInfo.InvariantCulture,
                            "Expected Thermal={0} SmartFan={0}, got Thermal={1} SmartFan={2}.",
                            target, after.Thermal, after.SmartFan);
                    }
                    return res;
                });
            }
            catch (Exception ex)
            {
                res.Outcome = ApplyOutcome.Error;
                string raw = UnwrapError(ex);
                res.RawError = raw;
                res.Message = "操作未确认 · " + raw;
                return res;
            }
        }

        public ApplyResult RestoreFromSnapshot()
        {
            SnapshotInfo snap;
            string error;
            if (!TryReadSnapshot(out snap, out error))
            {
                ApplyResult missing = new ApplyResult();
                missing.Restoring = true;
                missing.Outcome = snap != null && snap.Exists ? ApplyOutcome.Error : ApplyOutcome.SnapshotMissing;
                missing.Message = error;
                missing.RawError = error;
                return missing;
            }

            if (snap == null || !snap.Exists)
            {
                ApplyResult missing = new ApplyResult();
                missing.Restoring = true;
                missing.Outcome = ApplyOutcome.SnapshotMissing;
                missing.Message = "尚无原始模式快照，首次实际切换前会自动备份。";
                missing.RawError = "Snapshot file does not exist.";
                return missing;
            }

            if (snap.SmartFan == 255)
            {
                ApplyResult unsupported = new ApplyResult();
                unsupported.Restoring = true;
                unsupported.Target = 255;
                unsupported.Outcome = ApplyOutcome.UnsupportedSnapshotMode;
                unsupported.Message = "原始快照记录为自定义模式 (255)，本工具安全策略禁止写入 255，请在 Legion Zone 中恢复。";
                unsupported.RawError = "Snapshot contains mode 255 which is forbidden by firmware safety policy.";
                return unsupported;
            }

            if (!snap.IsSupportedMode)
            {
                ApplyResult unsupported = new ApplyResult();
                unsupported.Restoring = true;
                unsupported.Target = snap.SmartFan;
                unsupported.Outcome = ApplyOutcome.UnsupportedSnapshotMode;
                unsupported.Message = string.Format(CultureInfo.InvariantCulture, "快照包含不支持的模式值 {0}，已拒绝恢复。", snap.SmartFan);
                unsupported.RawError = "Unsupported snapshot smartFan value.";
                return unsupported;
            }

            return ApplyMode(snap.SmartFan, true);
        }

        public SnapshotInfo ReadSnapshot()
        {
            SnapshotInfo info;
            string error;
            if (!TryReadSnapshot(out info, out error))
            {
                if (info != null && info.Exists)
                {
                    throw new InvalidOperationException(error);
                }
            }
            return info;
        }

        public bool TryReadSnapshot(out SnapshotInfo info, out string error)
        {
            string path = LegionPaths.SnapshotPath;
            info = new SnapshotInfo();
            info.FilePath = path;
            info.Exists = File.Exists(path);
            error = null;

            if (!info.Exists)
            {
                return true;
            }

            try
            {
                Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
                string[] lines = File.ReadAllLines(path, Encoding.ASCII);
                for (int i = 0; i < lines.Length; i++)
                {
                    string raw = lines[i];
                    int idx = raw.IndexOf('=');
                    if (idx > 0)
                    {
                        d[raw.Substring(0, idx)] = raw.Substring(idx + 1);
                    }
                }

                string verStr;
                int ver;
                if (!d.TryGetValue("version", out verStr) || !int.TryParse(verStr, NumberStyles.None, CultureInfo.InvariantCulture, out ver) || ver != 1)
                {
                    error = "快照版本不受支持或已损坏。";
                    return false;
                }

                uint thermal = ParseSnapshotField(d, "thermal");
                uint smartFan = ParseSnapshotField(d, "smartFan");
                uint charge = ParseSnapshotUInt(d, "powerCharge");

                info.Version = ver;
                string savedAt;
                info.SavedAt = d.TryGetValue("savedAt", out savedAt) ? savedAt : "unknown";
                info.Thermal = thermal;
                info.SmartFan = smartFan;
                info.Charge = charge;
                return true;
            }
            catch (Exception ex)
            {
                error = UnwrapError(ex);
                return false;
            }
        }

        private static uint ParseSnapshotField(Dictionary<string, string> d, string key)
        {
            uint v = ParseSnapshotUInt(d, key);
            if (!ModeDescriptor.IsSupportedTarget(v) && v != 255)
            {
                throw new InvalidOperationException("快照包含不支持的模式值: " + key + "=" + v);
            }
            return v;
        }

        private static uint ParseSnapshotUInt(Dictionary<string, string> d, string key)
        {
            string raw;
            uint v;
            if (!d.TryGetValue(key, out raw) || !uint.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out v))
            {
                throw new InvalidOperationException("快照缺少或损坏字段: " + key);
            }
            return v;
        }

        public bool SaveSnapshot(ModeState state, bool overwrite)
        {
            string path = LegionPaths.SnapshotPath;
            if (!overwrite && File.Exists(path))
            {
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string content = string.Format(
                CultureInfo.InvariantCulture,
                "version=1\nsavedAt={0}\nthermal={1}\nsmartFan={2}\npowerCharge={3}\n",
                DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                state.Thermal,
                state.SmartFan,
                state.Charge);

            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, content, Encoding.ASCII);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            File.Move(tempPath, path);
            return true;
        }
    }

    public static class AppLogger
    {
        private const long MaxTraceBytes = 128 * 1024;
        private const long MaxErrorBytes = 256 * 1024;
        private static readonly object LogLock = new object();

        public static void Trace(string step)
        {
            if (string.IsNullOrEmpty(step)) return;
            try
            {
                int pid = Process.GetCurrentProcess().Id;
                string line = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} pid={1} {2}\r\n",
                    DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                    pid,
                    step);
                AppendBounded(LegionPaths.TraceLogPath, line, MaxTraceBytes);
            }
            catch { }
        }

        public static void Error(Exception ex)
        {
            Error(null, ex);
        }

        public static void Error(string context, Exception ex)
        {
            try
            {
                string body = string.IsNullOrEmpty(context)
                    ? (ex != null ? ex.ToString() : "unknown error")
                    : (context + ": " + (ex != null ? ex.ToString() : "unknown error"));
                string line = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1}\r\n",
                    DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                    body);
                AppendBounded(LegionPaths.ErrorLogPath, line, MaxErrorBytes);
            }
            catch { }
        }

        private static void AppendBounded(string path, string line, long maxBytes)
        {
            lock (LogLock)
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                if (File.Exists(path))
                {
                    FileInfo fi = new FileInfo(path);
                    if (fi.Length > maxBytes)
                    {
                        TrimFileToHalf(path, maxBytes / 2);
                    }
                }

                File.AppendAllText(path, line, new UTF8Encoding(false));
            }
        }

        private static void TrimFileToHalf(string path, long targetBytes)
        {
            try
            {
                byte[] all = File.ReadAllBytes(path);
                if (all.Length <= targetBytes) return;

                int start = all.Length - (int)targetBytes;
                while (start < all.Length && all[start] != (byte)'\n')
                {
                    start++;
                }
                if (start < all.Length) start++;

                string temp = path + ".tmp";
                using (FileStream fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(all, start, all.Length - start);
                }
                File.Delete(path);
                File.Move(temp, path);
            }
            catch
            {
                try { File.WriteAllText(path, string.Empty, new UTF8Encoding(false)); } catch { }
            }
        }
    }

    public sealed class SingleInstanceGuard : IDisposable
    {
        public const string MutexName = @"Local\LegionModeGui_Mutex";
        public const string WakeupEventName = @"Local\LegionModeGui_Wakeup";

        private Mutex mutex;
        private EventWaitHandle wakeupEvent;
        private ManualResetEvent stopEvent;
        private Thread listenerThread;
        private bool ownsMutex;
        private bool disposed;

        public bool IsPrimaryInstance { get; private set; }

        public SingleInstanceGuard()
        {
            bool createdNew;
            mutex = new Mutex(true, MutexName, out createdNew);
            ownsMutex = createdNew;
            IsPrimaryInstance = createdNew;

            wakeupEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeupEventName);
            stopEvent = new ManualResetEvent(false);
        }

        public void SignalExistingInstance()
        {
            try
            {
                if (wakeupEvent != null)
                {
                    wakeupEvent.Set();
                }
            }
            catch { }
        }

        public void StartListening(Action onWakeup)
        {
            if (!IsPrimaryInstance || onWakeup == null || listenerThread != null || disposed) return;

            listenerThread = new Thread(delegate()
            {
                WaitHandle[] handles = new WaitHandle[] { stopEvent, wakeupEvent };
                while (!disposed)
                {
                    try
                    {
                        int signaled = WaitHandle.WaitAny(handles);
                        if (signaled == 0 || disposed) break;
                        if (signaled == 1)
                        {
                            try { onWakeup(); } catch { }
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            });
            listenerThread.IsBackground = true;
            listenerThread.Name = "LegionModeWakeupListener";
            listenerThread.Start();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            try { if (stopEvent != null) stopEvent.Set(); } catch { }
            try { if (listenerThread != null && listenerThread.IsAlive) listenerThread.Join(500); } catch { }
            try { if (stopEvent != null) stopEvent.Dispose(); } catch { }
            try { if (wakeupEvent != null) wakeupEvent.Dispose(); } catch { }
            try
            {
                if (mutex != null)
                {
                    if (ownsMutex) mutex.ReleaseMutex();
                    mutex.Dispose();
                }
            }
            catch { }
        }
    }
}
