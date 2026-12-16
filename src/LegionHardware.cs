using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Text;
using System.Threading;
using Microsoft.Management.Infrastructure;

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
            "LENOVO_AC_PD_EVENT",
            "LENOVO_LIGHTING_EVENT"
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
        public string Backend { get; set; }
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
            }
        };

        private const string LightingDataClass = "LENOVO_LIGHTING_DATA";
        private const string LightingMethodClass = "LENOVO_LIGHTING_METHOD";
        private const int LightingReadbackAttempts = 10;
        private const int LightingReadbackDelayMs = 150;
        private const int LightingInitialSettleMs = 250;
        private static bool? cachedLightingZeroBased;

        private sealed class LightingDataRow
        {
            public bool HasId;
            public int LightingId;
            public bool HasType;
            public int LightingType;
            public bool HasInterface;
            public int LightingInterface;
            public bool HasBrightnessLevel;
            public int BrightnessLevel;
            public bool HasDefaultBrightnessLevel;
            public int DefaultBrightnessLevel;
            public string RawSummary;
        }

        private enum BacklightBackendKind
        {
            None = 0,
            LenovoLightingMethod = 1,
            SpectrumHid = 2,
            LegacyGameZone = 3
        }

        private sealed class BacklightProbeState
        {
            public BacklightBackendKind Kind;
            public int UiLevel;
            public int UiMaxLevel;
            public int MinRaw;
            public int MaxRaw;
            public bool ExplicitOneBased;
            public int RawBrightness;
            public int RawStateType;
            public LightingDataRow LightingData;
            public string BackendName;
            public string HidDeviceInfo;
        }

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
                c.Backend = "EnergyDrv";
                list.Add(c);
            }

            // 2. WMI LENOVO_GAMEZONE_DATA toggles (non-backlight)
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
                        info.StateText = FormatToggleStateText(def.Key, level, def.MaxLevel);
                        info.Backend = LegionWmiClient.GameZoneClass;
                        list.Add(info);
                    }
                    return true;
                });
            }
            catch
            {
                // Non-elevated or unavailable WMI: gracefully hide WMI toggles
            }

            // 3. 3-tier Keyboard Backlight probe
            BacklightProbeState kb = ProbeKeyboardBacklight();
            if (kb.Kind != BacklightBackendKind.None)
            {
                QuickToggleInfo kbInfo = new QuickToggleInfo();
                kbInfo.Key = "kb_backlight";
                kbInfo.Label = "键盘背光";
                kbInfo.EnglishLabel = "Keyboard Backlight";
                kbInfo.IsSupported = true;
                kbInfo.Level = kb.UiLevel;
                kbInfo.MaxLevel = kb.UiMaxLevel;
                kbInfo.IsOn = kb.UiLevel > 0;
                kbInfo.StateText = FormatToggleStateText("kb_backlight", kb.UiLevel, kb.UiMaxLevel);
                kbInfo.Backend = kb.BackendName;
                list.Add(kbInfo);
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

            if (string.Equals(key, "kb_backlight", StringComparison.OrdinalIgnoreCase))
            {
                return SetKeyboardBacklight(nextValue);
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
                        res.Message = def.Label + " · " + FormatToggleStateText(def.Key, clamped, def.MaxLevel);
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

        private static string FormatToggleStateText(string key, int level, int maxLevel)
        {
            if (string.Equals(key, "kb_backlight", StringComparison.OrdinalIgnoreCase))
            {
                if (level <= 0) return "关闭";
                if (maxLevel <= 1) return "开启";
                if (maxLevel == 2) return level == 1 ? "低亮" : "高亮";
                if (level >= maxLevel) return "高亮";
                return string.Format(CultureInfo.InvariantCulture, "等级 {0}", level);
            }
            return level > 0 ? "开启" : "关闭";
        }

        private static List<LightingDataRow> ReadLightingDataRows(out string queryError)
        {
            List<LightingDataRow> rows = new List<LightingDataRow>();
            queryError = null;
            try
            {
                ManagementScope scope = LegionWmiClient.ConnectWmiScope();
                using (ManagementClass mc = new ManagementClass(scope, new ManagementPath(LightingDataClass), null))
                {
                    mc.Get();
                    using (ManagementObjectCollection col = mc.GetInstances())
                    {
                        List<ManagementObject> items = new List<ManagementObject>();
                        try
                        {
                            foreach (ManagementObject item in col)
                            {
                                items.Add(item);
                            }
                            for (int i = 0; i < items.Count; i++)
                            {
                                ManagementObject mo = items[i];
                                LightingDataRow row = new LightingDataRow();
                                StringBuilder raw = new StringBuilder();
                                foreach (PropertyData p in mo.Properties)
                                {
                                    if (raw.Length > 0) raw.Append(", ");
                                    raw.Append(p.Name).Append('=').Append(p.Value == null ? "<null>" : Convert.ToString(p.Value, CultureInfo.InvariantCulture));

                                    int intVal;
                                    if (!TryConvertToInt(p.Value, out intVal)) continue;

                                    if (string.Equals(p.Name, "Lighting_Id", StringComparison.OrdinalIgnoreCase))
                                    {
                                        row.HasId = true;
                                        row.LightingId = intVal;
                                    }
                                    else if (string.Equals(p.Name, "Lighting_Type", StringComparison.OrdinalIgnoreCase))
                                    {
                                        row.HasType = true;
                                        row.LightingType = intVal;
                                    }
                                    else if (string.Equals(p.Name, "Control_Interface", StringComparison.OrdinalIgnoreCase) ||
                                             string.Equals(p.Name, "Lighting_Interface", StringComparison.OrdinalIgnoreCase))
                                    {
                                        row.HasInterface = true;
                                        row.LightingInterface = intVal;
                                    }
                                    else if (string.Equals(p.Name, "Brightness_Level", StringComparison.OrdinalIgnoreCase))
                                    {
                                        row.HasBrightnessLevel = true;
                                        row.BrightnessLevel = intVal;
                                    }
                                    else if (string.Equals(p.Name, "Default_Brightness_Level", StringComparison.OrdinalIgnoreCase))
                                    {
                                        row.HasDefaultBrightnessLevel = true;
                                        row.DefaultBrightnessLevel = intVal;
                                    }
                                }
                                row.RawSummary = raw.ToString();
                                rows.Add(row);
                            }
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
            catch (Exception ex)
            {
                queryError = LegionWmiClient.UnwrapError(ex);
            }
            return rows;
        }

        private static LightingDataRow FindPrimaryLightingDataRow(List<LightingDataRow> rows)
        {
            if (rows == null || rows.Count == 0) return null;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].HasId && rows[i].LightingId == 0) return rows[i];
            }
            return rows[0];
        }

        private static bool TryConvertToInt(object value, out int result)
        {
            result = 0;
            if (value == null) return false;
            try
            {
                result = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string FindParamName(ManagementBaseObject input, string preferred)
        {
            string first = null;
            foreach (PropertyData p in input.Properties)
            {
                if (first == null) first = p.Name;
                if (string.Equals(p.Name, preferred, StringComparison.OrdinalIgnoreCase))
                {
                    return p.Name;
                }
            }
            return first ?? preferred;
        }

        private static bool TryGetLightingCurrentStatus(byte lightingId, out byte stateType, out byte brightness, out string error)
        {
            stateType = 0;
            brightness = 0;
            error = null;

            string cimError = null;
            try
            {
                using (CimSession session = CimSession.Create(null))
                {
                    List<CimInstance> instances = new List<CimInstance>();
                    try
                    {
                        foreach (CimInstance inst in session.EnumerateInstances(LegionWmiClient.WmiNamespace, LightingMethodClass))
                        {
                            instances.Add(inst);
                        }

                        if (instances.Count == 0)
                        {
                            cimError = "No CIM LENOVO_LIGHTING_METHOD instance.";
                        }
                        else
                        {
                            CimInstance target = instances[0];
                            CimMethodParametersCollection inParams = new CimMethodParametersCollection();
                            inParams.Add(CimMethodParameter.Create("Lighting_ID", lightingId, Microsoft.Management.Infrastructure.CimType.UInt8, CimFlags.In));
                            using (CimMethodResult result = session.InvokeMethod(LegionWmiClient.WmiNamespace, target, "Get_Lighting_Current_Status", inParams))
                            {
                                object retVal = result.ReturnValue != null ? result.ReturnValue.Value : null;
                                if (retVal is bool && !((bool)retVal))
                                {
                                    cimError = "CIM Get_Lighting_Current_Status returned false.";
                                }
                                else
                                {
                                    CimMethodParameter brParam = result.OutParameters["Current_Brightness_Level"];
                                    CimMethodParameter stParam = result.OutParameters["Current_State_Type"];
                                    if (brParam != null && brParam.Value != null)
                                    {
                                        brightness = Convert.ToByte(brParam.Value, CultureInfo.InvariantCulture);
                                        stateType = (stParam != null && stParam.Value != null)
                                            ? Convert.ToByte(stParam.Value, CultureInfo.InvariantCulture)
                                            : (byte)0;
                                        return true;
                                    }
                                    cimError = "CIM Get_Lighting_Current_Status missing Current_Brightness_Level.";
                                }
                            }
                        }
                    }
                    finally
                    {
                        for (int i = 0; i < instances.Count; i++)
                        {
                            if (instances[i] != null) instances[i].Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                cimError = "CIM: " + LegionWmiClient.UnwrapError(ex);
            }

            // Fallback to System.Management
            try
            {
                byte stOut = 0;
                byte brOut = 0;
                bool ok = LegionWmiClient.WithWmiInstance(LightingMethodClass, delegate(ManagementObject mo)
                {
                    using (ManagementBaseObject input = mo.GetMethodParameters("Get_Lighting_Current_Status"))
                    {
                        if (input == null) return false;
                        input[FindParamName(input, "Lighting_ID")] = lightingId;
                        using (ManagementBaseObject result = mo.InvokeMethod("Get_Lighting_Current_Status", input, null))
                        {
                            if (result == null) return false;
                            object ret = null;
                            object stObj = null;
                            object brObj = null;
                            foreach (PropertyData p in result.Properties)
                            {
                                if (string.Equals(p.Name, "ReturnValue", StringComparison.OrdinalIgnoreCase)) ret = p.Value;
                                else if (string.Equals(p.Name, "Current_State_Type", StringComparison.OrdinalIgnoreCase)) stObj = p.Value;
                                else if (string.Equals(p.Name, "Current_Brightness_Level", StringComparison.OrdinalIgnoreCase)) brObj = p.Value;
                            }
                            if (ret is bool && !((bool)ret)) return false;
                            if (brObj == null) return false;
                            brOut = Convert.ToByte(brObj, CultureInfo.InvariantCulture);
                            stOut = stObj != null ? Convert.ToByte(stObj, CultureInfo.InvariantCulture) : (byte)0;
                            return true;
                        }
                    }
                });
                stateType = stOut;
                brightness = brOut;
                if (!ok) error = (cimError != null ? cimError + " | " : string.Empty) + "WMI Get_Lighting_Current_Status returned empty or false.";
                return ok;
            }
            catch (Exception ex)
            {
                error = (cimError != null ? cimError + " | " : string.Empty) + "WMI: " + LegionWmiClient.UnwrapError(ex);
                return false;
            }
        }

        private static string InvokeSetLightingCurrentStatus(byte lightingId, byte stateType, byte brightness)
        {
            string cimError = null;
            try
            {
                using (CimSession session = CimSession.Create(null))
                {
                    List<CimInstance> instances = new List<CimInstance>();
                    try
                    {
                        foreach (CimInstance inst in session.EnumerateInstances(LegionWmiClient.WmiNamespace, LightingMethodClass))
                        {
                            instances.Add(inst);
                        }

                        if (instances.Count > 0)
                        {
                            CimInstance target = instances[0];
                            CimMethodParametersCollection inParams = new CimMethodParametersCollection();
                            inParams.Add(CimMethodParameter.Create("Lighting_ID", lightingId, Microsoft.Management.Infrastructure.CimType.UInt8, CimFlags.In));
                            inParams.Add(CimMethodParameter.Create("Current_State_Type", stateType, Microsoft.Management.Infrastructure.CimType.UInt8, CimFlags.In));
                            inParams.Add(CimMethodParameter.Create("Current_Brightness_Level", brightness, Microsoft.Management.Infrastructure.CimType.UInt8, CimFlags.In));

                            using (CimMethodResult result = session.InvokeMethod(LegionWmiClient.WmiNamespace, target, "Set_Lighting_Current_Status", inParams))
                            {
                                object retVal = (result != null && result.ReturnValue != null) ? result.ReturnValue.Value : null;
                                return "via=CIM ReturnValue=" + (retVal == null ? "<absent>" : Convert.ToString(retVal, CultureInfo.InvariantCulture));
                            }
                        }
                        cimError = "No CIM LENOVO_LIGHTING_METHOD instance.";
                    }
                    finally
                    {
                        for (int i = 0; i < instances.Count; i++)
                        {
                            if (instances[i] != null) instances[i].Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                cimError = LegionWmiClient.UnwrapError(ex);
            }

            // Fallback to System.Management
            string wmiRes = LegionWmiClient.WithWmiInstance(LightingMethodClass, delegate(ManagementObject mo)
            {
                using (ManagementBaseObject input = mo.GetMethodParameters("Set_Lighting_Current_Status"))
                {
                    if (input == null)
                    {
                        throw new InvalidOperationException("Set_Lighting_Current_Status input parameters unavailable.");
                    }
                    input[FindParamName(input, "Lighting_ID")] = lightingId;
                    input[FindParamName(input, "Current_State_Type")] = stateType;
                    input[FindParamName(input, "Current_Brightness_Level")] = brightness;

                    using (ManagementBaseObject result = mo.InvokeMethod("Set_Lighting_Current_Status", input, null))
                    {
                        if (result == null) return "via=WMI result-object=<absent>";
                        object ret = null;
                        foreach (PropertyData p in result.Properties)
                        {
                            if (string.Equals(p.Name, "ReturnValue", StringComparison.OrdinalIgnoreCase))
                            {
                                ret = p.Value;
                                break;
                            }
                        }
                        return "via=WMI ReturnValue=" + (ret == null ? "<absent>" : ret.ToString());
                    }
                }
            });
            return string.IsNullOrEmpty(cimError) ? wmiRes : (wmiRes + " (cimErr=" + cimError + ")");
        }

        private static void ComputeLightingRange(int dataBrightnessLevel, int defaultBrightnessLevel, int rawBrightness, out int minRaw, out int maxRaw, out bool explicitOneBased)
        {
            explicitOneBased = false;
            bool useZeroBased;

            if (defaultBrightnessLevel >= 1)
            {
                explicitOneBased = true;
                cachedLightingZeroBased = false;
                useZeroBased = false;
            }
            else if (cachedLightingZeroBased.HasValue)
            {
                useZeroBased = cachedLightingZeroBased.Value;
            }
            else if (rawBrightness == 0 || defaultBrightnessLevel == 0)
            {
                cachedLightingZeroBased = true;
                useZeroBased = true;
            }
            else
            {
                useZeroBased = false;
            }

            if (useZeroBased)
            {
                minRaw = 0;
                maxRaw = dataBrightnessLevel >= 3
                    ? (dataBrightnessLevel - 1)
                    : (dataBrightnessLevel >= 1 ? dataBrightnessLevel : 2);
            }
            else
            {
                minRaw = 1;
                maxRaw = Math.Max(2, dataBrightnessLevel);
            }

            if (dataBrightnessLevel < 2 && rawBrightness > maxRaw)
            {
                maxRaw = rawBrightness;
            }
        }

        private static int MapHidToUiLevel(int hidLevel)
        {
            if (hidLevel <= 0) return 0;
            if (hidLevel <= 5) return 1;
            return 2;
        }

        private static byte MapUiToHidLevel(int uiLevel)
        {
            if (uiLevel <= 0) return 0;
            if (uiLevel == 1) return 5;
            return 9;
        }

        private static BacklightProbeState ProbeKeyboardBacklight()
        {
            BacklightProbeState state = new BacklightProbeState();
            state.Kind = BacklightBackendKind.None;

            string dataErr;
            List<LightingDataRow> rows = ReadLightingDataRows(out dataErr);
            LightingDataRow primaryData = FindPrimaryLightingDataRow(rows);
            state.LightingData = primaryData;

            bool preferSpectrumHid = primaryData != null && primaryData.HasType && ((primaryData.LightingType & 1) != 0);

            // Priority 2 override if Lighting_Type bit 0 == 1 and Spectrum HID exists
            if (preferSpectrumHid)
            {
                int hidLevel;
                string hidDev;
                if (NativeInterop.TryReadSpectrumBrightness(out hidLevel, out hidDev))
                {
                    state.Kind = BacklightBackendKind.SpectrumHid;
                    state.BackendName = "Spectrum HID";
                    state.HidDeviceInfo = hidDev;
                    state.RawBrightness = hidLevel;
                    state.MinRaw = 0;
                    state.MaxRaw = 9;
                    state.UiMaxLevel = 2;
                    state.UiLevel = MapHidToUiLevel(hidLevel);
                    return state;
                }
            }

            // Priority 1: LENOVO_LIGHTING_DATA + LENOVO_LIGHTING_METHOD
            byte ecStateType;
            byte ecBrightness;
            string ecErr;
            if (TryGetLightingCurrentStatus(0, out ecStateType, out ecBrightness, out ecErr))
            {
                int dataMax = (primaryData != null && primaryData.HasBrightnessLevel) ? primaryData.BrightnessLevel : 0;
                int defBright = (primaryData != null && primaryData.HasDefaultBrightnessLevel) ? primaryData.DefaultBrightnessLevel : -1;
                int minRaw;
                int maxRaw;
                bool explicitOneBased;
                ComputeLightingRange(dataMax, defBright, ecBrightness, out minRaw, out maxRaw, out explicitOneBased);

                int uiMax = Math.Max(1, maxRaw - minRaw);
                int uiLevel = Math.Max(0, Math.Min(uiMax, (int)ecBrightness - minRaw));

                state.Kind = BacklightBackendKind.LenovoLightingMethod;
                state.BackendName = LightingMethodClass;
                state.RawStateType = ecStateType;
                state.RawBrightness = ecBrightness;
                state.MinRaw = minRaw;
                state.MaxRaw = maxRaw;
                state.ExplicitOneBased = explicitOneBased;
                state.UiMaxLevel = uiMax;
                state.UiLevel = uiLevel;
                return state;
            }

            // Priority 2: USB HID Spectrum RGB (0x048D, 0xFF89:0x07)
            {
                int hidLevel;
                string hidDev;
                if (NativeInterop.TryReadSpectrumBrightness(out hidLevel, out hidDev))
                {
                    state.Kind = BacklightBackendKind.SpectrumHid;
                    state.BackendName = "Spectrum HID";
                    state.HidDeviceInfo = hidDev;
                    state.RawBrightness = hidLevel;
                    state.MinRaw = 0;
                    state.MaxRaw = 9;
                    state.UiMaxLevel = 2;
                    state.UiLevel = MapHidToUiLevel(hidLevel);
                    return state;
                }
            }

            // Priority 3: Legacy LENOVO_GAMEZONE_DATA.GetKeyboardLight / SetKeyboardLight
            try
            {
                bool foundLegacy = LegionWmiClient.WithWmiInstance(LegionWmiClient.GameZoneClass, delegate(ManagementObject mo)
                {
                    uint support;
                    uint levelVal;
                    if (LegionWmiClient.TryInvokeReadUInt(mo, "IsSupportLightingFeature", out support) &&
                        support > 0 &&
                        LegionWmiClient.TryInvokeReadUInt(mo, "GetKeyboardLight", out levelVal))
                    {
                        int lvl = (int)levelVal;
                        if (lvl < 0) lvl = 0;
                        if (lvl > 2) lvl = 2;
                        state.Kind = BacklightBackendKind.LegacyGameZone;
                        state.BackendName = LegionWmiClient.GameZoneClass;
                        state.RawBrightness = (int)levelVal;
                        state.MinRaw = 0;
                        state.MaxRaw = 2;
                        state.UiMaxLevel = 2;
                        state.UiLevel = lvl;
                        return true;
                    }
                    return false;
                });
                if (foundLegacy) return state;
            }
            catch { }

            return state;
        }

        private static ToggleResult SetKeyboardBacklight(int nextValue)
        {
            ToggleResult res = new ToggleResult();
            res.Key = "kb_backlight";

            BacklightProbeState probe = ProbeKeyboardBacklight();
            if (probe.Kind == BacklightBackendKind.None)
            {
                res.Success = false;
                res.Message = "键盘背光在当前设备上不受支持";
                res.RawError = "No lighting backend (LENOVO_LIGHTING_METHOD / Spectrum HID / LEGACY) available.";
                return res;
            }

            int clamped = nextValue;
            if (clamped < 0) clamped = 0;
            if (clamped > probe.UiMaxLevel) clamped = probe.UiMaxLevel;

            if (probe.Kind == BacklightBackendKind.LenovoLightingMethod)
            {
                return SetLightingMethodBacklight(probe, clamped);
            }
            if (probe.Kind == BacklightBackendKind.SpectrumHid)
            {
                return SetSpectrumHidBacklight(clamped);
            }
            return SetLegacyGameZoneBacklight(clamped);
        }

        private static ToggleResult SetLightingMethodBacklight(BacklightProbeState probe, int clampedUi)
        {
            ToggleResult res = new ToggleResult();
            res.Key = "kb_backlight";

            byte targetRaw = (byte)(probe.MinRaw + clampedUi);
            try
            {
                string setDiag = InvokeSetLightingCurrentStatus(0, 0, targetRaw);
                Thread.Sleep(LightingInitialSettleMs);

                byte rbState = 0;
                byte rbBright = (byte)probe.RawBrightness;
                bool verified = false;
                string rbErr = null;

                for (int i = 0; i < LightingReadbackAttempts; i++)
                {
                    if (TryGetLightingCurrentStatus(0, out rbState, out rbBright, out rbErr) && rbBright == targetRaw)
                    {
                        verified = true;
                        break;
                    }
                    Thread.Sleep(LightingReadbackDelayMs);
                }

                if (verified)
                {
                    if (probe.MinRaw == 1 && targetRaw >= 3)
                    {
                        cachedLightingZeroBased = false;
                    }
                    res.Success = true;
                    res.NewLevel = clampedUi;
                    res.Message = "键盘背光 · " + FormatToggleStateText("kb_backlight", clampedUi, probe.UiMaxLevel);
                    return res;
                }

                // Auto-probe 0-based fallback ONLY when Default_Brightness_Level did NOT explicitly indicate 1-based
                if (!probe.ExplicitOneBased && probe.MinRaw == 1 && !cachedLightingZeroBased.HasValue)
                {
                    int dataMax = (probe.LightingData != null && probe.LightingData.HasBrightnessLevel) ? probe.LightingData.BrightnessLevel : 0;
                    int zeroMaxRaw = dataMax >= 3 ? (dataMax - 1) : (dataMax >= 1 ? dataMax : 2);
                    int zeroUi = Math.Max(0, Math.Min(zeroMaxRaw, clampedUi));
                    byte zeroTarget = (byte)zeroUi;

                    setDiag = InvokeSetLightingCurrentStatus(0, 0, zeroTarget);
                    Thread.Sleep(LightingInitialSettleMs);
                    bool zeroVerified = false;
                    for (int i = 0; i < LightingReadbackAttempts; i++)
                    {
                        if (TryGetLightingCurrentStatus(0, out rbState, out rbBright, out rbErr) && rbBright == zeroTarget)
                        {
                            zeroVerified = true;
                            break;
                        }
                        Thread.Sleep(LightingReadbackDelayMs);
                    }

                    if (zeroVerified)
                    {
                        cachedLightingZeroBased = true;
                        res.Success = true;
                        res.NewLevel = zeroUi;
                        res.Message = "键盘背光 · " + FormatToggleStateText("kb_backlight", zeroUi, zeroMaxRaw);
                        return res;
                    }
                    targetRaw = zeroTarget;
                }

                res.Success = false;
                res.NewLevel = Math.Max(0, Math.Min(probe.UiMaxLevel, (int)rbBright - probe.MinRaw));
                res.Message = "键盘背光写入后读回不一致";
                res.RawError = string.Format(
                    CultureInfo.InvariantCulture,
                    "LENOVO_LIGHTING_METHOD(id=0): wrote state=0, bright={0} ({1}); readback state={2}, bright={3}; data: type={4}, iface={5}, max={6}{7}",
                    targetRaw,
                    setDiag,
                    rbState,
                    rbBright,
                    (probe.LightingData != null && probe.LightingData.HasType) ? probe.LightingData.LightingType.ToString(CultureInfo.InvariantCulture) : "N/A",
                    (probe.LightingData != null && probe.LightingData.HasInterface) ? probe.LightingData.LightingInterface.ToString(CultureInfo.InvariantCulture) : "N/A",
                    (probe.LightingData != null && probe.LightingData.HasBrightnessLevel) ? probe.LightingData.BrightnessLevel.ToString(CultureInfo.InvariantCulture) : "N/A",
                    string.IsNullOrEmpty(rbErr) ? string.Empty : ("; err=" + rbErr));
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.RawError = LegionWmiClient.UnwrapError(ex);
                res.Message = "键盘背光切换失败 · " + res.RawError;
                return res;
            }
        }

        private static ToggleResult SetSpectrumHidBacklight(int clampedUi)
        {
            ToggleResult res = new ToggleResult();
            res.Key = "kb_backlight";

            byte targetHid = MapUiToHidLevel(clampedUi);
            try
            {
                if (!NativeInterop.TryWriteSpectrumBrightness(targetHid))
                {
                    res.Success = false;
                    res.Message = "键盘背光 HID 写入失败";
                    res.RawError = "TryWriteSpectrumBrightness returned false for VID_048D 0xFF89:0x07.";
                    return res;
                }

                int rbHid = 0;
                string devInfo = null;
                bool verified = false;
                for (int i = 0; i < 8; i++)
                {
                    Thread.Sleep(ReadbackDelayMs);
                    if (NativeInterop.TryReadSpectrumBrightness(out rbHid, out devInfo) && rbHid == targetHid)
                    {
                        verified = true;
                        break;
                    }
                }

                res.Success = verified;
                res.NewLevel = MapHidToUiLevel(rbHid);
                res.Message = verified
                    ? ("键盘背光 · " + FormatToggleStateText("kb_backlight", clampedUi, 2))
                    : "键盘背光写入后读回不一致";
                if (!verified)
                {
                    res.RawError = string.Format(
                        CultureInfo.InvariantCulture,
                        "Spectrum HID (0xFF89:0x07): wrote={0}, readback={1}, dev={2}",
                        targetHid, rbHid, devInfo ?? "N/A");
                }
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.RawError = LegionWmiClient.UnwrapError(ex);
                res.Message = "键盘背光切换失败 · " + res.RawError;
                return res;
            }
        }

        private static ToggleResult SetLegacyGameZoneBacklight(int clampedUi)
        {
            ToggleResult res = new ToggleResult();
            res.Key = "kb_backlight";
            try
            {
                return LegionWmiClient.WithWmiInstance(LegionWmiClient.GameZoneClass, delegate(ManagementObject mo)
                {
                    LegionWmiClient.InvokeSetUInt(mo, "SetKeyboardLight", (uint)clampedUi);

                    uint readback = 0;
                    bool verified = false;
                    for (int i = 0; i < ReadbackAttempts; i++)
                    {
                        Thread.Sleep(ReadbackDelayMs);
                        if (LegionWmiClient.TryInvokeReadUInt(mo, "GetKeyboardLight", out readback) && (int)readback == clampedUi)
                        {
                            verified = true;
                            break;
                        }
                    }

                    res.NewLevel = (int)readback;
                    res.Success = verified;
                    if (verified)
                    {
                        res.Message = "键盘背光 · " + FormatToggleStateText("kb_backlight", clampedUi, 2);
                    }
                    else
                    {
                        res.Message = "键盘背光写入后读回不一致";
                        res.RawError = string.Format(
                            CultureInfo.InvariantCulture,
                            "LENOVO_GAMEZONE_DATA.SetKeyboardLight: wrote={0}, readback GetKeyboardLight={1}",
                            clampedUi, readback);
                    }
                    return res;
                });
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.RawError = LegionWmiClient.UnwrapError(ex);
                res.Message = "键盘背光切换失败 · " + res.RawError;
                return res;
            }
        }

        public string DiagnoseKeyboardBacklightReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== Keyboard Backlight Diagnostics (Read-Only) ===");

            string dataErr;
            List<LightingDataRow> rows = ReadLightingDataRows(out dataErr);
            sb.AppendLine("[1] LENOVO_LIGHTING_DATA:");
            if (!string.IsNullOrEmpty(dataErr))
            {
                sb.AppendLine("  error: " + dataErr);
            }
            else if (rows.Count == 0)
            {
                sb.AppendLine("  <no instances>");
            }
            else
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    sb.AppendLine("  row[" + i + "]: " + rows[i].RawSummary);
                }
            }

            sb.AppendLine("[2] LENOVO_LIGHTING_METHOD.Get_Lighting_Current_Status(0):");
            byte st;
            byte br;
            string mErr;
            if (TryGetLightingCurrentStatus(0, out st, out br, out mErr))
            {
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  Current_State_Type={0}, Current_Brightness_Level={1}",
                    st, br));
            }
            else
            {
                sb.AppendLine("  unavailable: " + (mErr ?? "unknown"));
            }

            sb.AppendLine("[3] LENOVO_GAMEZONE_DATA Legacy:");
            try
            {
                LegionWmiClient.WithWmiInstance(LegionWmiClient.GameZoneClass, delegate(ManagementObject mo)
                {
                    uint sup;
                    uint lvl;
                    bool hasSup = LegionWmiClient.TryInvokeReadUInt(mo, "IsSupportLightingFeature", out sup);
                    bool hasLvl = LegionWmiClient.TryInvokeReadUInt(mo, "GetKeyboardLight", out lvl);
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "  IsSupportLightingFeature={0}, GetKeyboardLight={1}",
                        hasSup ? sup.ToString(CultureInfo.InvariantCulture) : "<err>",
                        hasLvl ? lvl.ToString(CultureInfo.InvariantCulture) : "<err>"));
                    return true;
                });
            }
            catch (Exception ex)
            {
                sb.AppendLine("  error: " + LegionWmiClient.UnwrapError(ex));
            }

            sb.AppendLine("[4] HID VID_048D Interfaces:");
            List<string> hids = NativeInterop.EnumerateLenovoHidInterfaces();
            if (hids.Count == 0)
            {
                sb.AppendLine("  <none detected>");
            }
            else
            {
                for (int i = 0; i < hids.Count; i++)
                {
                    sb.AppendLine("  " + hids[i]);
                }
            }

            int specLvl;
            string specDev;
            if (NativeInterop.TryReadSpectrumBrightness(out specLvl, out specDev))
            {
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  Spectrum Read (0xFF89:0x07): level={0}, device={1}",
                    specLvl, specDev));
            }
            else
            {
                sb.AppendLine("  Spectrum Read (0xFF89:0x07): <not present>");
            }

            BacklightProbeState probe = ProbeKeyboardBacklight();
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "[5] Active Backend: {0} (level={1}/{2}, raw={3}, rawRange={4}..{5})",
                probe.BackendName ?? "None",
                probe.UiLevel,
                probe.UiMaxLevel,
                probe.RawBrightness,
                probe.MinRaw,
                probe.MaxRaw));

            return sb.ToString().TrimEnd();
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

        public static string DiagnoseKeyboardBacklight()
        {
            return SharedToggleService.DiagnoseKeyboardBacklightReport();
        }
    }
}
