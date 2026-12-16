using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Threading;

namespace LegionModeControl
{
    public sealed class HardwareEventArgs : EventArgs
    {
        public string Source { get; private set; }
        public DateTime Timestamp { get; private set; }

        public HardwareEventArgs(string source)
        {
            Source = source;
            Timestamp = DateTime.Now;
        }
    }

    public sealed class HardwareEventMonitor : IDisposable
    {
        private static readonly string[] EventClasses = new string[]
        {
            "LENOVO_GAMEZONE_SMART_FAN_MODE_EVENT",
            "LENOVO_GAMEZONE_THERMAL_MODE_EVENT",
            "LENOVO_GAMEZONE_POWER_CHARGE_MODE_EVENT",
            "LENOVO_AC_PD_EVENT"
        };

        private readonly List<ManagementEventWatcher> watchers = new List<ManagementEventWatcher>();
        private readonly object gate = new object();
        private Timer debounceTimer;
        private string lastSource = "Combined";
        private bool started;
        private bool disposed;

        public event EventHandler<HardwareEventArgs> HardwareChanged;

        public int ActiveWatcherCount
        {
            get { lock (gate) { return watchers.Count; } }
        }

        public void Start()
        {
            lock (gate)
            {
                if (started || disposed) return;
                started = true;
                debounceTimer = new Timer(OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);
            }

            ManagementScope scope;
            try
            {
                scope = LegionWmiClient.ConnectWmiScope();
            }
            catch
            {
                return;
            }

            for (int i = 0; i < EventClasses.Length; i++)
            {
                string cls = EventClasses[i];
                try
                {
                    WqlEventQuery query = new WqlEventQuery("SELECT * FROM " + cls);
                    ManagementEventWatcher watcher = new ManagementEventWatcher(scope, query);
                    string captured = cls;
                    watcher.EventArrived += delegate(object sender, EventArrivedEventArgs e)
                    {
                        ScheduleDebounce(captured);
                    };
                    watcher.Start();
                    lock (gate)
                    {
                        if (disposed)
                        {
                            try { watcher.Stop(); } catch { }
                            watcher.Dispose();
                            return;
                        }
                        watchers.Add(watcher);
                    }
                }
                catch
                {
                    // Fail-safe: individual event class may not exist on every BIOS or non-elevated session
                }
            }
        }

        private void ScheduleDebounce(string source)
        {
            lock (gate)
            {
                if (disposed || debounceTimer == null) return;
                lastSource = source;
                try
                {
                    debounceTimer.Change(250, Timeout.Infinite);
                }
                catch { }
            }
        }

        private void OnDebounceElapsed(object state)
        {
            if (disposed) return;
            string src;
            lock (gate)
            {
                if (disposed) return;
                src = lastSource;
            }
            EventHandler<HardwareEventArgs> handler = HardwareChanged;
            if (handler != null)
            {
                try
                {
                    handler(this, new HardwareEventArgs(src));
                }
                catch { }
            }
        }

        public void Dispose()
        {
            List<ManagementEventWatcher> toDispose;
            Timer timerToDispose;
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                toDispose = new List<ManagementEventWatcher>(watchers);
                watchers.Clear();
                timerToDispose = debounceTimer;
                debounceTimer = null;
            }

            if (timerToDispose != null)
            {
                try { timerToDispose.Dispose(); } catch { }
            }

            for (int i = 0; i < toDispose.Count; i++)
            {
                ManagementEventWatcher w = toDispose[i];
                if (w == null) continue;
                try { w.Stop(); } catch { }
                try { w.Dispose(); } catch { }
            }
        }
    }

    public sealed class TelemetrySnapshot
    {
        public int? CpuTempC { get; set; }
        public int? GpuTempC { get; set; }
        public int? CpuFanRpm { get; set; }
        public int? GpuFanRpm { get; set; }
        public int? BatteryPercent { get; set; }
        public bool? AcOnline { get; set; }

        public bool HasAnySensor
        {
            get
            {
                return CpuTempC.HasValue || GpuTempC.HasValue || CpuFanRpm.HasValue || GpuFanRpm.HasValue;
            }
        }
    }

    public sealed class QuickToggleInfo
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string EnglishLabel { get; set; }
        public bool IsSupported { get; set; }
        public bool IsOn { get; set; }
        public int Level { get; set; }
        public int MaxLevel { get; set; }
        public string StateText { get; set; }
    }

    public sealed class SystemBadgeInfo
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string ValueText { get; set; }
        public int RawValue { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class ToggleResult
    {
        public bool Success { get; set; }
        public string Key { get; set; }
        public int NewLevel { get; set; }
        public string Message { get; set; }
        public string RawError { get; set; }
    }

    public sealed class QuickToggleService
    {
        private const uint IOCTL_ENERGYDRV_READ = 0x831020F8;
        private const uint IOCTL_ENERGYDRV_WRITE = 0x831020FC;
        private const uint ENERGYDRV_CONSERVATION_QUERY = 0x02;
        private const uint ENERGYDRV_CONSERVATION_ON = 0x03;
        private const uint ENERGYDRV_CONSERVATION_OFF = 0x05;

        private const int ReadbackAttempts = 6;
        private const int ReadbackDelayMs = 80;

        private sealed class WmiToggleDef
        {
            public string Key;
            public string Label;
            public string EnglishLabel;
            public string SupportMethod;
            public string GetMethod;
            public string SetMethod;
            public int MaxLevel;
        }

        private static readonly WmiToggleDef[] WmiToggleDefs = new WmiToggleDef[]
        {
            new WmiToggleDef
            {
                Key = "fan_cooling",
                Label = "风扇强冷",
                EnglishLabel = "Max Fan Cooling",
                SupportMethod = "IsSupportFanCooling",
                GetMethod = "GetFanCoolingStatus",
                SetMethod = "SetFanCooling",
                MaxLevel = 1
            },
            new WmiToggleDef
            {
                Key = "overdrive",
                Label = "屏幕超频",
                EnglishLabel = "Panel Overdrive",
                SupportMethod = "IsSupportOD",
                GetMethod = "GetODStatus",
                SetMethod = "SetODStatus",
                MaxLevel = 1
            },
            new WmiToggleDef
            {
                Key = "winkey_lock",
                Label = "Win键锁",
                EnglishLabel = "Win Key Lock",
                SupportMethod = "IsSupportDisableWinKey",
                GetMethod = "GetWinKeyStatus",
                SetMethod = "SetWinKeyStatus",
                MaxLevel = 1
            },
            new WmiToggleDef
            {
                Key = "touchpad_lock",
                Label = "触控板锁",
                EnglishLabel = "Touchpad Lock",
                SupportMethod = "IsSupportDisableTP",
                GetMethod = "GetTPStatus",
                SetMethod = "SetTPStatus",
                MaxLevel = 1
            },
            new WmiToggleDef
            {
                Key = "kb_backlight",
                Label = "键盘背光",
                EnglishLabel = "Keyboard Backlight",
                SupportMethod = "IsSupportLightingFeature",
                GetMethod = "GetKeyboardLight",
                SetMethod = "SetKeyboardLight",
                MaxLevel = 2
            }
        };

        public List<QuickToggleInfo> ProbeQuickToggles()
        {
            List<QuickToggleInfo> list = new List<QuickToggleInfo>();

            // 1. Battery Conservation via EnergyDrv IOCTL
            bool conservationOn;
            if (TryReadConservationMode(out conservationOn))
            {
                QuickToggleInfo c = new QuickToggleInfo();
                c.Key = "conservation";
                c.Label = "电池养护";
                c.EnglishLabel = "Conservation Mode";
                c.IsSupported = true;
                c.Level = conservationOn ? 1 : 0;
                c.MaxLevel = 1;
                c.IsOn = conservationOn;
                c.StateText = conservationOn ? "开启" : "关闭";
                list.Add(c);
            }

            // 2. WMI LENOVO_GAMEZONE_DATA toggles
            try
            {
                LegionWmiClient.WithWmiInstance(LegionWmiClient.GameZoneClass, delegate(ManagementObject mo)
                {
                    for (int i = 0; i < WmiToggleDefs.Length; i++)
                    {
                        WmiToggleDef def = WmiToggleDefs[i];
                        uint support;
                        if (!LegionWmiClient.TryInvokeReadUInt(mo, def.SupportMethod, out support) || support == 0)
                        {
                            continue;
                        }

                        uint levelVal;
                        if (!LegionWmiClient.TryInvokeReadUInt(mo, def.GetMethod, out levelVal))
                        {
                            continue;
                        }

                        int level = (int)levelVal;
                        if (level < 0) level = 0;
                        if (level > def.MaxLevel) level = def.MaxLevel;

                        QuickToggleInfo info = new QuickToggleInfo();
                        info.Key = def.Key;
                        info.Label = def.Label;
                        info.EnglishLabel = def.EnglishLabel;
                        info.IsSupported = true;
                        info.Level = level;
                        info.MaxLevel = def.MaxLevel;
                        info.IsOn = level > 0;
                        info.StateText = FormatToggleStateText(def.Key, level);
                        list.Add(info);
                    }
                    return true;
                });
            }
            catch
            {
                // Non-elevated or unavailable WMI: gracefully hide WMI toggles
            }

            return list;
        }

        public List<SystemBadgeInfo> ProbeSystemBadges()
        {
            List<SystemBadgeInfo> badges = new List<SystemBadgeInfo>();
            try
            {
                LegionWmiClient.WithWmiInstance(LegionWmiClient.GameZoneClass, delegate(ManagementObject mo)
                {
                    uint gsyncSupport;
                    uint gsyncVal;
                    if (LegionWmiClient.TryInvokeReadUInt(mo, "IsSupportGSync", out gsyncSupport) &&
                        gsyncSupport > 0 &&
                        LegionWmiClient.TryInvokeReadUInt(mo, "GetGSyncStatus", out gsyncVal))
                    {
                        SystemBadgeInfo b = new SystemBadgeInfo();
                        b.Key = "gsync";
                        b.Label = "G-Sync";
                        b.RawValue = (int)gsyncVal;
                        b.IsActive = gsyncVal != 0;
                        b.ValueText = gsyncVal != 0 ? "G-Sync 已开" : "G-Sync 关闭";
                        badges.Add(b);
                    }

                    uint igpuSupport;
                    uint igpuVal;
                    if (LegionWmiClient.TryInvokeReadUInt(mo, "IsSupportIGPUMode", out igpuSupport) &&
                        igpuSupport > 0 &&
                        LegionWmiClient.TryInvokeReadUInt(mo, "GetIGPUModeStatus", out igpuVal))
                    {
                        SystemBadgeInfo b = new SystemBadgeInfo();
                        b.Key = "igpu_mode";
                        b.Label = "显卡模式";
                        b.RawValue = (int)igpuVal;
                        b.IsActive = igpuVal != 0;
                        if (igpuVal == 0) b.ValueText = "混合模式";
                        else if (igpuVal == 1) b.ValueText = "纯核显";
                        else if (igpuVal == 2) b.ValueText = "自动切换";
                        else b.ValueText = "显卡模式 " + igpuVal.ToString(CultureInfo.InvariantCulture);
                        badges.Add(b);
                    }

                    return true;
                });
            }
            catch
            {
                // Fail-safe when non-elevated or unsupported
            }
            return badges;
        }

        public ToggleResult SetQuickToggle(string key, bool enable)
        {
            return SetQuickToggle(key, enable ? 1 : 0);
        }

        public ToggleResult SetQuickToggle(string key, int nextValue)
        {
            ToggleResult res = new ToggleResult();
            res.Key = key;

            if (string.Equals(key, "conservation", StringComparison.OrdinalIgnoreCase))
            {
                bool targetOn = nextValue != 0;
                return SetConservationMode(targetOn);
            }

            WmiToggleDef def = FindDef(key);
            if (def == null)
            {
                res.Success = false;
                res.Message = "未知快捷开关: " + key;
                res.RawError = "Unknown toggle key";
                return res;
            }

            int clamped = nextValue;
            if (clamped < 0) clamped = 0;
            if (clamped > def.MaxLevel) clamped = def.MaxLevel;

            try
            {
                return LegionWmiClient.WithWmiInstance(LegionWmiClient.GameZoneClass, delegate(ManagementObject mo)
                {
                    uint support;
                    if (!LegionWmiClient.TryInvokeReadUInt(mo, def.SupportMethod, out support) || support == 0)
                    {
                        res.Success = false;
                        res.Message = def.Label + " 在当前设备上不受支持";
                        res.RawError = def.SupportMethod + " returned 0";
                        return res;
                    }

                    LegionWmiClient.InvokeSetUInt(mo, def.SetMethod, (uint)clamped);

                    uint readback = 0;
                    bool verified = false;
                    for (int i = 0; i < ReadbackAttempts; i++)
                    {
                        Thread.Sleep(ReadbackDelayMs);
                        if (LegionWmiClient.TryInvokeReadUInt(mo, def.GetMethod, out readback) && (int)readback == clamped)
                        {
                            verified = true;
                            break;
                        }
                    }

                    res.NewLevel = (int)readback;
                    res.Success = verified;
                    if (verified)
                    {
                        res.Message = def.Label + " · " + FormatToggleStateText(def.Key, clamped);
                    }
                    else
                    {
                        res.Message = def.Label + " 写入后读回不一致";
                        res.RawError = string.Format(
                            CultureInfo.InvariantCulture,
                            "Expected {0}={1}, got {2}",
                            def.GetMethod, clamped, readback);
                    }
                    return res;
                });
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.RawError = LegionWmiClient.UnwrapError(ex);
                res.Message = def.Label + " 切换失败 · " + res.RawError;
                return res;
            }
        }

        private static bool TryReadConservationMode(out bool isOn)
        {
            isOn = false;
            try
            {
                byte[] inBuf = BitConverter.GetBytes(ENERGYDRV_CONSERVATION_QUERY);
                byte[] outBuf = new byte[16];
                int bytesReturned;
                if (!NativeInterop.TryEnergyDrvIoctl(IOCTL_ENERGYDRV_READ, inBuf, outBuf, out bytesReturned))
                {
                    return false;
                }
                if (bytesReturned < 2)
                {
                    return false;
                }
                isOn = (outBuf[1] & 0x20) != 0;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static ToggleResult SetConservationMode(bool enable)
        {
            ToggleResult res = new ToggleResult();
            res.Key = "conservation";
            try
            {
                byte[] inBuf = BitConverter.GetBytes(enable ? ENERGYDRV_CONSERVATION_ON : ENERGYDRV_CONSERVATION_OFF);
                byte[] outBuf = new byte[16];
                int bytesReturned;
                if (!NativeInterop.TryEnergyDrvIoctl(IOCTL_ENERGYDRV_WRITE, inBuf, outBuf, out bytesReturned))
                {
                    res.Success = false;
                    res.Message = "电池养护驱动不可用（需要管理员权限及 EnergyDrv）";
                    res.RawError = "EnergyDrv DeviceIoControl write failed.";
                    return res;
                }

                bool currentOn = false;
                bool verified = false;
                for (int i = 0; i < ReadbackAttempts; i++)
                {
                    Thread.Sleep(ReadbackDelayMs);
                    if (TryReadConservationMode(out currentOn) && currentOn == enable)
                    {
                        verified = true;
                        break;
                    }
                }

                res.NewLevel = currentOn ? 1 : 0;
                res.Success = verified;
                res.Message = verified
                    ? ("电池养护 · " + (enable ? "开启" : "关闭"))
                    : "电池养护写入后读回不一致";
                if (!verified)
                {
                    res.RawError = "Conservation readback did not match target.";
                }
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.RawError = LegionWmiClient.UnwrapError(ex);
                res.Message = "电池养护切换失败 · " + res.RawError;
                return res;
            }
        }

        private static WmiToggleDef FindDef(string key)
        {
            for (int i = 0; i < WmiToggleDefs.Length; i++)
            {
                if (string.Equals(WmiToggleDefs[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return WmiToggleDefs[i];
                }
            }
            return null;
        }

        private static string FormatToggleStateText(string key, int level)
        {
            if (string.Equals(key, "kb_backlight", StringComparison.OrdinalIgnoreCase))
            {
                if (level <= 0) return "关闭";
                if (level == 1) return "低亮";
                return "高亮";
            }
            return level > 0 ? "开启" : "关闭";
        }
    }

    public static class LegionHardware
    {
        private const uint FEATURE_CPU_TEMP = 84148224;
        private const uint FEATURE_GPU_TEMP = 84213760;
        private const uint FEATURE_CPU_FAN_RPM = 67305473;
        private const uint FEATURE_GPU_FAN_RPM = 67305474;

        private static readonly QuickToggleService SharedToggleService = new QuickToggleService();

        public static TelemetrySnapshot ReadTelemetry()
        {
            TelemetrySnapshot snap = new TelemetrySnapshot();

            // 1. OS Battery & AC state (works even when non-elevated)
            try
            {
                NativeInterop.SYSTEM_POWER_STATUS pwr;
                if (NativeInterop.GetSystemPowerStatus(out pwr))
                {
                    if (pwr.ACLineStatus == 0) snap.AcOnline = false;
                    else if (pwr.ACLineStatus == 1) snap.AcOnline = true;

                    if (pwr.BatteryLifePercent <= 100)
                    {
                        snap.BatteryPercent = (int)pwr.BatteryLifePercent;
                    }
                }
            }
            catch { }

            // 2. Primary source: LENOVO_OTHER_METHOD.GetFeatureValue
            try
            {
                LegionWmiClient.WithWmiInstance(LegionWmiClient.OtherMethodClass, delegate(ManagementObject mo)
                {
                    uint val;
                    if (LegionWmiClient.TryInvokeGetFeatureValue(mo, FEATURE_CPU_TEMP, out val))
                    {
                        snap.CpuTempC = ValidateTemp(val);
                    }
                    if (LegionWmiClient.TryInvokeGetFeatureValue(mo, FEATURE_GPU_TEMP, out val))
                    {
                        snap.GpuTempC = ValidateTemp(val);
                    }
                    if (LegionWmiClient.TryInvokeGetFeatureValue(mo, FEATURE_CPU_FAN_RPM, out val))
                    {
                        snap.CpuFanRpm = ValidateRpm(val);
                    }
                    if (LegionWmiClient.TryInvokeGetFeatureValue(mo, FEATURE_GPU_FAN_RPM, out val))
                    {
                        snap.GpuFanRpm = ValidateRpm(val);
                    }
                    return true;
                });
            }
            catch { }

            // 3. Fallback: LENOVO_GAMEZONE_DATA for any missing sensor
            if (!snap.CpuTempC.HasValue || !snap.GpuTempC.HasValue || !snap.CpuFanRpm.HasValue || !snap.GpuFanRpm.HasValue)
            {
                try
                {
                    LegionWmiClient.WithWmiInstance(LegionWmiClient.GameZoneClass, delegate(ManagementObject mo)
                    {
                        uint val;
                        if (!snap.CpuTempC.HasValue && LegionWmiClient.TryInvokeReadUInt(mo, "GetCPUTemp", out val))
                        {
                            snap.CpuTempC = ValidateTemp(val);
                        }
                        if (!snap.GpuTempC.HasValue && LegionWmiClient.TryInvokeReadUInt(mo, "GetGPUTemp", out val))
                        {
                            snap.GpuTempC = ValidateTemp(val);
                        }
                        if (!snap.CpuFanRpm.HasValue && LegionWmiClient.TryInvokeReadUInt(mo, "GetFan1Speed", out val))
                        {
                            snap.CpuFanRpm = ValidateRpm(val);
                        }
                        if (!snap.GpuFanRpm.HasValue && LegionWmiClient.TryInvokeReadUInt(mo, "GetFan2Speed", out val))
                        {
                            snap.GpuFanRpm = ValidateRpm(val);
                        }
                        return true;
                    });
                }
                catch { }
            }

            return snap;
        }

        private static int? ValidateTemp(uint raw)
        {
            if (raw >= 1 && raw <= 130)
            {
                return (int)raw;
            }
            return null;
        }

        private static int? ValidateRpm(uint raw)
        {
            if (raw >= 1 && raw <= 9000)
            {
                return (int)raw;
            }
            return null;
        }

        public static List<QuickToggleInfo> ProbeQuickToggles()
        {
            return SharedToggleService.ProbeQuickToggles();
        }

        public static ToggleResult SetQuickToggle(string key, int nextValue)
        {
            return SharedToggleService.SetQuickToggle(key, nextValue);
        }

        public static ToggleResult SetQuickToggle(string key, bool enable)
        {
            return SharedToggleService.SetQuickToggle(key, enable);
        }

        public static List<SystemBadgeInfo> ProbeSystemBadges()
        {
            return SharedToggleService.ProbeSystemBadges();
        }
    }
}
