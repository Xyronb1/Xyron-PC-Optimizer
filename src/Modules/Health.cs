using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Xyron.Catalog;
using Xyron.Core;

namespace Xyron.Modules
{
    public enum HealthLevel { Good, Look, Problem, Unknown }

    /// <summary>Everything the health check has measured. Null means that Windows did not tell.</summary>
    public sealed class HealthFacts
    {
        public string Antivirus = "";
        public bool? AntivirusOn, AntivirusCurrent, FirewallOn;
        public DateTime? LastUpdateUtc, PausedUntilUtc;
        public bool RestartPending, RestoreOn;
        public List<DriveRow> Drives = new List<DriveRow>();
        public int? BadDisks, DeviceErrors;
        public string DeviceNames = "";
        public double? Battery;      // full charge now / when new
        public long TempBytes;
        public int StartupOn;
        public double MemoryShare;
        public TimeSpan Uptime;
    }

    public sealed class HealthItem
    {
        public string Id;            // text key "hc.<id>"
        public HealthLevel Level;
        public object[] Args = new object[0];
        public string Go;            // page or tool that solves it; null when there is nothing to do
    }

    public static class Health
    {
        /// <summary>Turns the facts into findings. No Windows calls here, so every limit can be tested.</summary>
        public static List<HealthItem> Evaluate(HealthFacts f, DateTime utcNow)
        {
            var r = new List<HealthItem>();
            Action<string, HealthLevel, string, object[]> add = (id, level, go, args) => r.Add(new HealthItem { Id = id, Level = level, Go = level == HealthLevel.Good ? null : go, Args = args });
            Func<bool?, HealthLevel> must = b => b == null ? HealthLevel.Unknown : b.Value ? HealthLevel.Good : HealthLevel.Problem;

            add("av", f.AntivirusOn == true && f.AntivirusCurrent == false ? HealthLevel.Look : must(f.AntivirusOn), "security", new object[] { f.Antivirus });
            add("fw", must(f.FirewallOn), "security", new object[0]);

            bool paused = f.PausedUntilUtc > utcNow;
            double days = f.LastUpdateUtc == null ? -1 : (utcNow - f.LastUpdateUtc.Value).TotalDays;
            if (paused) add("paused", HealthLevel.Look, "update", new object[] { f.PausedUntilUtc.Value.ToLocalTime() });
            add("update", days < 0 ? HealthLevel.Unknown : days > 45 ? HealthLevel.Look : HealthLevel.Good, "update", new object[] { days < 0 ? (object)"" : f.LastUpdateUtc.Value.ToLocalTime() });
            add("restart", f.RestartPending ? HealthLevel.Look : HealthLevel.Good, null, new object[0]);
            add("restore", f.RestoreOn ? HealthLevel.Good : HealthLevel.Look, "protection", new object[0]);

            var full = f.Drives.Where(d => d.Total > 0 && d.UsedShare > 0.9).ToList();
            add("space", full.Any(d => d.UsedShare > 0.97) ? HealthLevel.Problem : full.Count > 0 ? HealthLevel.Look : HealthLevel.Good, "clean", new object[] { string.Join(", ", full.Select(d => d.Name)) });
            add("disk", f.BadDisks == null ? HealthLevel.Unknown : f.BadDisks > 0 ? HealthLevel.Problem : HealthLevel.Good, "chkdsk", new object[] { f.BadDisks ?? 0 });
            add("device", f.DeviceErrors == null ? HealthLevel.Unknown : f.DeviceErrors > 0 ? HealthLevel.Look : HealthLevel.Good, "devmgmt", new object[] { f.DeviceErrors ?? 0, f.DeviceNames });
            if (f.Battery != null) add("battery", f.Battery < 0.5 ? HealthLevel.Problem : f.Battery < 0.7 ? HealthLevel.Look : HealthLevel.Good, "battery", new object[] { Math.Round(Math.Min(1, f.Battery.Value) * 100) });
            add("temp", f.TempBytes > (1L << 30) ? HealthLevel.Look : HealthLevel.Good, "clean", new object[] { f.TempBytes });
            add("startup", f.StartupOn > 10 ? HealthLevel.Look : HealthLevel.Good, "startup", new object[] { f.StartupOn });
            add("memory", f.MemoryShare > 0.85 ? HealthLevel.Look : HealthLevel.Good, "boost", new object[] { Math.Round(f.MemoryShare * 100) });
            add("uptime", f.Uptime.TotalDays > 7 ? HealthLevel.Look : HealthLevel.Good, null, new object[] { (int)f.Uptime.TotalDays });
            return r.OrderBy(i => i.Level == HealthLevel.Problem ? 0 : i.Level == HealthLevel.Look ? 1 : i.Level == HealthLevel.Unknown ? 2 : 3).ToList();
        }

        /// <summary>Reads the state of this PC. Nothing is changed.</summary>
        public static HealthFacts Read(Sys s, long tempBytes, int startupOn)
        {
            var m = MachineInfo.Read(s);
            ulong total, free;
            LoadMeter.Memory(out total, out free);
            var f = new HealthFacts
            {
                RestartPending = m.RestartPending, Drives = m.Drives, RestoreOn = RestorePoint.IsOn(s), TempBytes = tempBytes, StartupOn = startupOn,
                MemoryShare = total == 0 ? 0 : (double)(total - free) / total, Uptime = LoadMeter.Uptime, Antivirus = m.Antivirus
            };

            var av = Query(@"root\SecurityCenter2", "SELECT displayName, productState FROM AntiVirusProduct", o => new { Name = Convert.ToString(o["displayName"]), State = Convert.ToUInt32(o["productState"]) });
            if (av != null && av.Count > 0)
            {
                var on = av.Where(a => IsOn(a.State)).ToList();
                f.AntivirusOn = on.Count > 0;
                f.AntivirusCurrent = on.Any(a => IsCurrent(a.State));
                if (on.Count > 0) f.Antivirus = string.Join(", ", on.Select(a => a.Name).Distinct());
            }
            var fw = Query(@"root\SecurityCenter2", "SELECT productState FROM FirewallProduct", o => Convert.ToUInt32(o["productState"]));
            f.FirewallOn = fw != null && fw.Any(IsOn) ? true : WindowsFirewall(s);

            DateTime until;
            if (Dynamic.TryIso(s.Reg.Text(Hive.HKLM, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime") ?? "", out until)) f.PausedUntilUtc = until.ToUniversalTime();
            f.LastUpdateUtc = LastUpdate();

            var disks = Query(@"root\Microsoft\Windows\Storage", "SELECT HealthStatus FROM MSFT_PhysicalDisk", o => Convert.ToInt32(o["HealthStatus"]));
            if (disks != null && disks.Any(h => h != 5)) f.BadDisks = disks.Count(h => h == 1 || h == 2); // 0 healthy, 1 warning, 2 unhealthy, 5 unknown

            // 22 = switched off by the user, 45 = not connected
            var dev = Query(@"root\cimv2", "SELECT Name FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0 AND ConfigManagerErrorCode <> 22 AND ConfigManagerErrorCode <> 45", o => Convert.ToString(o["Name"]));
            if (dev != null) { f.DeviceErrors = dev.Count; f.DeviceNames = string.Join(", ", dev.Where(n => !string.IsNullOrWhiteSpace(n)).Take(3)); }

            var now = Query(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", o => Convert.ToDouble(o["FullChargedCapacity"]));
            var born = Query(@"root\wmi", "SELECT DesignedCapacity FROM BatteryStaticData", o => Convert.ToDouble(o["DesignedCapacity"]));
            if (now != null && born != null && born.Sum() > 0 && now.Sum() > 0) f.Battery = now.Sum() / born.Sum();
            return f;
        }

        // Security Center state: the second byte tells whether protection is on, the last one whether the definitions are current.
        public static bool IsOn(uint state) { return (state & 0xF000) == 0x1000; }
        public static bool IsCurrent(uint state) { return (state & 0xF0) == 0; }

        private static bool? WindowsFirewall(Sys s)
        {
            var v = new[] { "StandardProfile", "PublicProfile", "DomainProfile" }.Select(p => s.Reg.Dword(Hive.HKLM, @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\" + p, "EnableFirewall")).ToList();
            return v.All(x => x == null) ? (bool?)null : v.All(x => x == null || x == 1);
        }

        private static DateTime? LastUpdate()
        {
            object o = null;
            try
            {
                var t = Type.GetTypeFromProgID("Microsoft.Update.AutoUpdate");
                if (t == null) return null;
                o = Activator.CreateInstance(t);
                object d = ((dynamic)o).Results.LastInstallationSuccessDate; // already UTC
                return d is DateTime && ((DateTime)d).Year > 2000 ? DateTime.SpecifyKind((DateTime)d, DateTimeKind.Utc) : (DateTime?)null;
            }
            catch (Exception ex) when (ex is COMException || ex is UnauthorizedAccessException || ex is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || ex is InvalidCastException) { return null; }
            finally { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }
        }

        /// <summary>Null when the question cannot be answered on this PC.</summary>
        private static List<T> Query<T>(string scope, string wql, Func<ManagementBaseObject, T> read)
        {
            try
            {
                using (var q = new ManagementObjectSearcher(scope, wql))
                {
                    q.Options.Timeout = TimeSpan.FromSeconds(15);
                    using (var c = q.Get()) return c.Cast<ManagementBaseObject>().Select(o => { using (o) return read(o); }).ToList();
                }
            }
            catch (Exception ex) when (ex is ManagementException || ex is COMException || ex is UnauthorizedAccessException || ex is InvalidCastException || ex is FormatException || ex is OverflowException) { return null; }
        }
    }

    /// <summary>Starts a scan with Microsoft Defender's own command line program.</summary>
    public sealed class VirusScan
    {
        private readonly Sys _sys;
        public VirusScan(Sys sys) { _sys = sys; }

        /// <summary>False when another antivirus is in charge and Defender sleeps.</summary>
        public bool Available { get { var s = _sys.Services.Get("WinDefend"); return s != null && s.Running && File.Exists(Exe); } }

        private static string Exe { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpCmdRun.exe"); } }

        /// <param name="folder">Null for a quick or full scan of the PC.</param>
        public static string Arguments(bool full, string folder)
        {
            if (folder == null) return "-Scan -ScanType " + (full ? "2" : "1");
            if (folder.IndexOf('"') >= 0 || !Path.IsPathRooted(folder)) throw new ArgumentException("Unexpected folder: " + folder);
            // A backslash right before the closing quote would escape it.
            return "-Scan -ScanType 3 -File \"" + (folder.EndsWith("\\") ? folder + "\\" : folder) + "\"";
        }

        /// <summary>True: finished, nothing left to do. False: Defender found something or reported an error.</summary>
        public bool Run(bool full, string folder)
        {
            string args = Arguments(full, folder);
            if (_sys.DryRun) { _sys.Journal("RUN MpCmdRun " + args); return true; }
#if PREVIEW
            return false;
#else
            return Proc.Run(Exe, args, 6 * 3600 * 1000).ExitCode == 0;
#endif
        }
    }
}
