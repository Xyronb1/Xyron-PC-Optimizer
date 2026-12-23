using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Xyron.Catalog;
using Xyron.Core;

namespace Xyron.Modules
{
    public sealed class DriveRow { public string Name; public long Total, Free; public double UsedShare { get { return Total == 0 ? 0 : 1.0 - (double)Free / Total; } } }

    public sealed class MachineInfo
    {
        public string Os, Cpu, Gpu, Board, Bios, Antivirus;
        public int Cores, Threads;
        public bool? SecureBoot;
        public bool RestartPending;
        public List<DriveRow> Drives = new List<DriveRow>();

        public static MachineInfo Read(Sys s)
        {
            const string bios = @"HARDWARE\DESCRIPTION\System\BIOS";
            var topo = CpuTopology.Read();
            uint? sb = s.Reg.Dword(Hive.HKLM, @"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled");
            var m = new MachineInfo
            {
                Os = s.Os.Name + " " + s.Os.EditionId + " " + s.Os.Display + " (" + s.Os.Build + "." + s.Os.Revision + ")",
                Cpu = (s.Reg.Text(Hive.HKLM, @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") ?? "?").Trim(),
                Gpu = string.Join(", ", Dynamic.AdapterNames(s).Distinct()),
                Board = ((s.Reg.Text(Hive.HKLM, bios, "SystemManufacturer") ?? "") + " " + (s.Reg.Text(Hive.HKLM, bios, "SystemProductName") ?? "")).Trim(),
                Bios = ((s.Reg.Text(Hive.HKLM, bios, "BIOSVersion") ?? "") + "  " + (s.Reg.Text(Hive.HKLM, bios, "BIOSReleaseDate") ?? "")).Trim(),
                Antivirus = AntivirusNames(),
                Cores = topo.Count, Threads = Environment.ProcessorCount,
                SecureBoot = sb == null ? (bool?)null : sb == 1,
                RestartPending = s.Reg.KeyExists(Hive.HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")
                              || s.Reg.KeyExists(Hive.HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")
            };
            foreach (var d in DriveInfo.GetDrives())
            {
                try { if (d.IsReady && d.DriveType == DriveType.Fixed) m.Drives.Add(new DriveRow { Name = d.Name.TrimEnd('\\'), Total = d.TotalSize, Free = d.TotalFreeSpace }); }
                catch (IOException) { }
            }
            return m;
        }

        private static string AntivirusNames()
        {
            try
            {
                using (var q = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT displayName FROM AntiVirusProduct"))
                using (var c = q.Get())
                    return string.Join(", ", c.Cast<ManagementBaseObject>().Select(o => (string)o["displayName"]).Distinct());
            }
            catch (ManagementException) { return ""; }
            catch (COMException) { return ""; }
        }
    }

    /// <summary>Live CPU and memory load.</summary>
    public sealed class LoadMeter
    {
        private ulong _idle, _total;

        public double Cpu()
        {
            long i, k, u;
            if (!GetSystemTimes(out i, out k, out u)) return 0;
            ulong idle = (ulong)i, total = (ulong)(k + u);
            double r = _total == 0 || total == _total ? 0 : 1.0 - (double)(idle - _idle) / (total - _total);
            _idle = idle;
            _total = total;
            return Math.Max(0, Math.Min(1, r));
        }

        public static void Memory(out ulong total, out ulong free)
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            GlobalMemoryStatusEx(ref m);
            total = m.ullTotalPhys;
            free = m.ullAvailPhys;
        }

        public static TimeSpan Uptime { get { return TimeSpan.FromMilliseconds(GetTickCount64()); } }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, a, b, c, d, e; }
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] private static extern ulong GetTickCount64();
    }

    public sealed class Core { public ulong Mask; public int Efficiency; }

    /// <summary>
    /// Physical cores from Windows itself. The original scripts assumed that every even thread is a core, which is wrong
    /// on hybrid Intel CPUs, and overflowed with 32 or more threads.
    /// </summary>
    public static class CpuTopology
    {
        public static List<Core> Read()
        {
            uint len = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref len);
            var r = new List<Core>();
            if (len == 0) return r;
            IntPtr buf = Marshal.AllocHGlobal((int)len);
            try
            {
                if (!GetLogicalProcessorInformationEx(0, buf, ref len)) return r;
                for (int at = 0; at < len;)
                {
                    int size = Marshal.ReadInt32(buf, at + 4);
                    if (size <= 0) break;
                    // PROCESSOR_RELATIONSHIP: Flags, EfficiencyClass, 20 reserved, GroupCount, then GROUP_AFFINITY
                    r.Add(new Core { Efficiency = Marshal.ReadByte(buf, at + 9), Mask = (ulong)Marshal.ReadInt64(buf, at + 32) });
                    at += size;
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return r;
        }

        /// <param name="mode">0 all threads, 1 one thread per core, 2 all but the first core, 3 performance cores only</param>
        public static ulong Mask(List<Core> cores, int mode)
        {
            ulong all = cores.Aggregate(0UL, (a, c) => a | c.Mask), m = 0;
            if (mode == 1) foreach (var c in cores) m |= c.Mask & (~c.Mask + 1);
            else if (mode == 2) foreach (var c in cores.OrderBy(c => c.Mask & (~c.Mask + 1)).Skip(1)) m |= c.Mask;
            else if (mode == 3) { int top = cores.Count == 0 ? 0 : cores.Max(c => c.Efficiency); foreach (var c in cores.Where(c => c.Efficiency == top)) m |= c.Mask; }
            else m = all;
            return m == 0 ? all : m;
        }

        [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLogicalProcessorInformationEx(int relation, IntPtr buffer, ref uint length);
    }

    /// <summary>Priority and cores of a running program. Ends when that program closes.</summary>
    public static class ProcessTuner
    {
        private static readonly HashSet<string> System = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "idle", "system", "registry", "memory compression", "secure system", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost", "dwm", "explorer", "fontdrvhost",
            "msmpeng", "nissrv", "mpdefendercoreservice", "securityhealthservice", "securityhealthsystray", "sihost", "conhost", "audiodg", "taskhostw", "runtimebroker", "antigravity"
        };

        public static bool IsSystem(string name) { return System.Contains(name); }
        public static bool IsAllowed(string name) { return !System.Contains(name) && !SafetyGuard.IsProtectedItem(name); }

        /// <summary>Programs with a window, biggest memory first.</summary>
        public static List<Process> Candidates()
        {
            int me = Process.GetCurrentProcess().Id;
            return Process.GetProcesses().Where(p => p.Id != me && p.MainWindowHandle != IntPtr.Zero && IsAllowed(p.ProcessName)).OrderByDescending(p => p.WorkingSet64).ToList();
        }

        public static void Set(Sys s, Process p, ProcessPriorityClass priority, ulong mask)
        {
            if (!IsAllowed(p.ProcessName)) throw new SafetyException("System process: " + p.ProcessName);
            if (priority == ProcessPriorityClass.RealTime) throw new SafetyException("Real-time priority can freeze Windows");
            if (s.DryRun) { s.Journal("PROCESS " + p.ProcessName + " priority=" + priority + " affinity=0x" + mask.ToString("X")); return; }
#if !PREVIEW
            p.PriorityClass = priority;
            p.ProcessorAffinity = new IntPtr(unchecked((long)mask));
#endif
        }
    }

    /// <summary>Asks for the finest timer while this app is open. Replaces the SYSTEM service of the original script.</summary>
    public static class TimerResolution
    {
        public static bool On { get; private set; }

        public static double CurrentMs()
        {
            uint min, max, cur;
            return NtQueryTimerResolution(out min, out max, out cur) == 0 ? cur / 10000.0 : 0;
        }

        public static void Set(Sys s, bool on)
        {
            if (s.DryRun) { s.Journal("TIMER " + (on ? "maximum" : "default")); On = on; return; }
#if !PREVIEW
            uint min, max, cur;
            if (NtQueryTimerResolution(out min, out max, out cur) != 0 || NtSetTimerResolution(max, on, out cur) > 0x7fffffff) throw new Win32Exception("NtSetTimerResolution");
            On = on;
#endif
        }

        [DllImport("ntdll.dll")] private static extern uint NtQueryTimerResolution(out uint min, out uint max, out uint current);
#if !PREVIEW
        [DllImport("ntdll.dll")] private static extern uint NtSetTimerResolution(uint desired, [MarshalAs(UnmanagedType.U1)] bool set, out uint current);
#endif
    }

    public enum RestoreResult { Created, Off, Failed }

    public static class RestorePoint
    {
        private const string Key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";

        /// <summary>System protection state for the Windows drive (read only).</summary>
        public static bool IsOn(Sys s) { return (s.Reg.Dword(Hive.HKLM, Key, "RPSessionInterval") ?? 0) == 1; }

        /// <summary>
        /// Creates a restore point. Windows allows one per 24 hours, so that limit is lifted for this call only and the old value
        /// is put back. Never switches system protection on by itself.
        /// </summary>
        public static RestoreResult Create(Sys s, string description, out string error)
        {
            error = null;
            if (s.DryRun) { s.Journal("RESTORE POINT " + description); return RestoreResult.Created; }
#if PREVIEW
            return RestoreResult.Failed;
#else
            if (!IsOn(s)) return RestoreResult.Off;
            const string name = "SystemRestorePointCreationFrequency";
            using (var root = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64))
            using (var key = root.OpenSubKey(Key, true))
            {
                if (key == null) return RestoreResult.Off;
                object old = key.GetValue(name);
                try
                {
                    key.SetValue(name, 0, Microsoft.Win32.RegistryValueKind.DWord);
                    uint before = LastSequence();
                    using (var c = new ManagementClass(@"\\.\root\default:SystemRestore"))
                    using (var p = c.GetMethodParameters("CreateRestorePoint"))
                    {
                        p["Description"] = description;
                        p["RestorePointType"] = 12; // MODIFY_SETTINGS
                        p["EventType"] = 100;       // BEGIN_SYSTEM_CHANGE
                        using (var r = c.InvokeMethod("CreateRestorePoint", p, null))
                        {
                            uint rc = Convert.ToUInt32(r["ReturnValue"]);
                            if (rc != 0) { error = new Win32Exception((int)rc).Message; return RestoreResult.Failed; }
                        }
                    }
                    if (LastSequence() > before) return RestoreResult.Created;
                    error = "Windows did not create a new restore point";
                    return RestoreResult.Failed;
                }
                catch (Exception ex) when (ex is ManagementException || ex is COMException || ex is UnauthorizedAccessException)
                {
                    error = ex.Message.Trim();
                    return RestoreResult.Failed;
                }
                finally
                {
                    if (old == null) key.DeleteValue(name, false); else key.SetValue(name, old, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
#endif
        }

#if !PREVIEW
        private static uint LastSequence()
        {
            using (var q = new ManagementObjectSearcher(@"\\.\root\default", "SELECT SequenceNumber FROM SystemRestore"))
            using (var c = q.Get())
                return c.Cast<ManagementBaseObject>().Select(o => Convert.ToUInt32(o["SequenceNumber"])).DefaultIfEmpty(0u).Max();
        }
#endif
    }

    /// <summary>Tells running programs that settings changed, so many tweaks show up without signing out.</summary>
    public static class ShellNotify
    {
        public static void Broadcast(Sys s)
        {
            if (s.DryRun) return;
#if !PREVIEW
            IntPtr r;
            foreach (var area in new[] { "ImmersiveColorSet", "Policy", "TraySettings" })
                SendMessageTimeout(new IntPtr(0xffff), 0x001A, IntPtr.Zero, area, 0x0002, 300, out r);
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
#endif
        }
#if !PREVIEW
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint ms, out IntPtr result);
        [DllImport("shell32.dll")] private static extern void SHChangeNotify(int ev, uint flags, IntPtr a, IntPtr b);
#endif
    }
}
