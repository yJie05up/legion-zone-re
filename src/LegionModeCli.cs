using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LegionModeControl
{
    public static class LegionModeCli
    {
        private static StreamWriter logWriter;

        private static void Say(string line)
        {
            if (logWriter != null)
            {
                logWriter.WriteLine(line);
                logWriter.Flush();
            }
            try
            {
                Console.WriteLine(line);
            }
            catch (IOException) { }
        }

        private static int Usage()
        {
            Say("Usage: LegionMode.exe [status|quiet|balanced|performance|extreme|backup|restore|telemetry|toggles|kb-diag|kb <off|low|high|0|1|2>] [--log <path>]");
            return 2;
        }

        private static int RunStatus(LegionWmiClient client)
        {
            ModeState state = client.ReadState();
            Say(state.ToCliLine("STATUS"));
            return 0;
        }

        private static int RunBackup(LegionWmiClient client)
        {
            ModeState state = client.ReadState();
            client.SaveSnapshot(state, true);
            Say("SNAPSHOT_SAVED " + LegionPaths.SnapshotPath);
            Say(state.ToCliLine("SNAPSHOT"));
            return 0;
        }

        private static int RunApply(LegionWmiClient client, uint target, bool restoring)
        {
            bool hadSnapshot = File.Exists(LegionPaths.SnapshotPath);
            ApplyResult res = client.ApplyMode(target, restoring);

            if (res.Before.HasValue)
            {
                Say(res.Before.Value.ToCliLine("BEFORE"));
            }

            if (!restoring && !hadSnapshot && File.Exists(LegionPaths.SnapshotPath))
            {
                Say("SNAPSHOT_SAVED " + LegionPaths.SnapshotPath);
            }

            switch (res.Outcome)
            {
                case ApplyOutcome.PowerGated:
                    Say("REFUSED restricted power state (powerCharge=2); connect the original power adapter before using performance or extreme.");
                    return 7;

                case ApplyOutcome.AlreadyAtTarget:
                    if (res.Before.HasValue)
                    {
                        Say(res.Before.Value.ToCliLine("VERIFIED (no write needed)"));
                    }
                    else
                    {
                        Say("VERIFIED (no write needed)");
                    }
                    return 0;

                case ApplyOutcome.Success:
                    Say(string.Format(
                        CultureInfo.InvariantCulture,
                        "WRITE_INVOKED SetSmartFanMode Data={0} {1} (success is decided only by readback)",
                        target,
                        res.WriteDiagnostic ?? string.Empty));
                    if (res.After.HasValue)
                    {
                        Say(res.After.Value.ToCliLine("READBACK"));
                    }
                    Say(string.Format(
                        CultureInfo.InvariantCulture,
                        "VERIFIED mode={0} ({1})",
                        target,
                        ModeDescriptor.GetEnglishName(target)));
                    return 0;

                case ApplyOutcome.ReadbackMismatch:
                    Say(string.Format(
                        CultureInfo.InvariantCulture,
                        "WRITE_INVOKED SetSmartFanMode Data={0} {1} (success is decided only by readback)",
                        target,
                        res.WriteDiagnostic ?? string.Empty));
                    if (res.After.HasValue)
                    {
                        Say(res.After.Value.ToCliLine("READBACK"));
                    }
                    Say(string.Format(
                        CultureInfo.InvariantCulture,
                        "VERIFY_FAILED expected {0} but readback differed.",
                        target));
                    return 6;

                default:
                    Say("ERROR " + (string.IsNullOrEmpty(res.RawError) ? res.Message : res.RawError));
                    return 3;
            }
        }

        private static int RunRestore(LegionWmiClient client)
        {
            SnapshotInfo snap;
            string error;
            if (!client.TryReadSnapshot(out snap, out error))
            {
                Say("ERROR " + error);
                return 3;
            }
            if (snap == null || !snap.Exists)
            {
                Say("ERROR No snapshot exists. Run backup first or change a mode once to create one automatically.");
                return 3;
            }
            if (snap.SmartFan == 255)
            {
                Say("ERROR Snapshot contains mode 255 (custom), which this tool refuses to write.");
                return 3;
            }
            if (!snap.IsSupportedMode)
            {
                Say(string.Format(CultureInfo.InvariantCulture, "ERROR Snapshot contains unsupported mode value {0}.", snap.SmartFan));
                return 3;
            }

            Say(string.Format(
                CultureInfo.InvariantCulture,
                "RESTORING original smartFan={0} ({1}), savedAt={2}",
                snap.SmartFan,
                ModeDescriptor.GetEnglishName(snap.SmartFan),
                snap.SavedAt ?? "unknown"));

            return RunApply(client, snap.SmartFan, true);
        }

        private static int RunTelemetry()
        {
            TelemetrySnapshot t = LegionHardware.ReadTelemetry();
            Say(string.Format(
                CultureInfo.InvariantCulture,
                "TELEMETRY cpuTemp={0} gpuTemp={1} cpuFanRpm={2} gpuFanRpm={3} battery={4} acOnline={5}",
                t.CpuTempC.HasValue ? t.CpuTempC.Value.ToString(CultureInfo.InvariantCulture) : "N/A",
                t.GpuTempC.HasValue ? t.GpuTempC.Value.ToString(CultureInfo.InvariantCulture) : "N/A",
                t.CpuFanRpm.HasValue ? t.CpuFanRpm.Value.ToString(CultureInfo.InvariantCulture) : "N/A",
                t.GpuFanRpm.HasValue ? t.GpuFanRpm.Value.ToString(CultureInfo.InvariantCulture) : "N/A",
                t.BatteryPercent.HasValue ? t.BatteryPercent.Value.ToString(CultureInfo.InvariantCulture) : "N/A",
                t.AcOnline.HasValue ? (t.AcOnline.Value ? "true" : "false") : "N/A"));
            return 0;
        }

        private static int RunToggles()
        {
            List<QuickToggleInfo> toggles = LegionHardware.ProbeQuickToggles();
            if (toggles.Count == 0)
            {
                Say("TOGGLES_NONE");
            }
            else
            {
                for (int i = 0; i < toggles.Count; i++)
                {
                    QuickToggleInfo q = toggles[i];
                    Say(string.Format(
                        CultureInfo.InvariantCulture,
                        "TOGGLE key={0} label={1} level={2}/{3} state={4}{5}",
                        q.Key,
                        q.EnglishLabel,
                        q.Level,
                        q.MaxLevel,
                        q.IsOn ? "on" : "off",
                        string.IsNullOrEmpty(q.Backend) ? string.Empty : (" backend=" + q.Backend)));
                }
            }

            List<SystemBadgeInfo> badges = LegionHardware.ProbeSystemBadges();
            for (int i = 0; i < badges.Count; i++)
            {
                SystemBadgeInfo b = badges[i];
                Say(string.Format(
                    CultureInfo.InvariantCulture,
                    "BADGE key={0} label={1} raw={2} active={3}",
                    b.Key,
                    b.Label,
                    b.RawValue,
                    b.IsActive ? "true" : "false"));
            }
            return 0;
        }

        private static int RunKbDiag()
        {
            Say(LegionHardware.DiagnoseKeyboardBacklight());
            return 0;
        }

        private static int RunKbSet(string levelArg)
        {
            if (string.IsNullOrEmpty(levelArg)) return Usage();
            string s = levelArg.Trim().ToLowerInvariant();
            int level;
            if (s == "off" || s == "0") level = 0;
            else if (s == "low" || s == "1") level = 1;
            else if (s == "high" || s == "on" || s == "2") level = 2;
            else if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out level) || level < 0 || level > 10)
            {
                return Usage();
            }

            ToggleResult res = LegionHardware.SetQuickToggle("kb_backlight", level);
            Say(string.Format(
                CultureInfo.InvariantCulture,
                "KB_SET target={0} success={1} newLevel={2} msg={3}{4}",
                level,
                res.Success ? "true" : "false",
                res.NewLevel,
                res.Message ?? string.Empty,
                string.IsNullOrEmpty(res.RawError) ? string.Empty : (" | " + res.RawError)));
            return res.Success ? 0 : 6;
        }

        public static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { }

            List<string> rest = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--log" && i + 1 < args.Length)
                {
                    logWriter = new StreamWriter(args[++i], false, new UTF8Encoding(false));
                }
                else
                {
                    rest.Add(args[i]);
                }
            }

            if (logWriter != null)
            {
                logWriter.WriteLine("BOOT args=" + string.Join(" ", rest.ToArray()));
                logWriter.Flush();
            }

            try
            {
                if (!LegionWmiClient.IsElevated())
                {
                    Say("ERROR This tool must run elevated (Administrator) to access Lenovo firmware WMI.");
                    return 3;
                }

                if (rest.Count == 0)
                {
                    return Usage();
                }

                string cmd = rest[0].ToLowerInvariant();
                LegionWmiClient client = new LegionWmiClient();

                if (cmd == "status" || cmd == "get") return RunStatus(client);
                if (cmd == "backup") return RunBackup(client);
                if (cmd == "restore") return RunRestore(client);
                if (cmd == "telemetry") return RunTelemetry();
                if (cmd == "toggles") return RunToggles();
                if (cmd == "kb-diag") return RunKbDiag();
                if (cmd == "kb") return RunKbSet(rest.Count > 1 ? rest[1] : null);

                uint target;
                if (ModeDescriptor.TryParseKey(cmd, out target))
                {
                    return RunApply(client, target, false);
                }

                return Usage();
            }
            catch (Exception ex)
            {
                Exception inner = ex;
                while (inner.InnerException != null) inner = inner.InnerException;
                Say(string.Format(
                    CultureInfo.InvariantCulture,
                    "ERROR {0}: {1} | base: {2}: {3}",
                    ex.GetType().Name,
                    ex.Message,
                    inner.GetType().Name,
                    inner.Message));
                Say(ex.StackTrace);
                return 3;
            }
            finally
            {
                if (logWriter != null) logWriter.Dispose();
            }
        }
    }
}
