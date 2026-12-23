using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using Microsoft.Win32;

namespace Xyron.Core
{
    /// <summary>Reads the live registry. HKCU is redirected to the signed-in user when the app was elevated with another account.</summary>
    public class RealRegistryReader : IRegistryReader
    {
        private readonly string _userSid;

        /// <param name="userSid">SID of the desktop user when it differs from the process user, otherwise null.</param>
        public RealRegistryReader(string userSid) { _userSid = userSid; }

        protected RegistryKey Root(Hive hive, ref string path)
        {
            path = path.Trim('\\');
            if (hive == Hive.HKLM) return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            if (_userSid == null) return RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
            path = _userSid + "\\" + path;
            return RegistryKey.OpenBaseKey(RegistryHive.Users, RegistryView.Registry64);
        }

        private T With<T>(Hive hive, string path, T missing, Func<RegistryKey, T> f)
        {
            using (var root = Root(hive, ref path))
            {
                RegistryKey k;
                try { k = root.OpenSubKey(path, false); }
                catch (System.Security.SecurityException) { return missing; }
                if (k == null) return missing;
                using (k) return f(k);
            }
        }

        public RegData GetValue(Hive hive, string path, string name)
        {
            return With(hive, path, null, k =>
            {
                object v = k.GetValue(name ?? "", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v == null) return null;
                var kind = k.GetValueKind(name ?? "");
                if (kind == RegistryValueKind.DWord) return RegData.Dword(unchecked((uint)(int)v));
                if (kind == RegistryValueKind.QWord) return new RegData(kind, unchecked((ulong)(long)v));
                return new RegData(kind, v);
            });
        }

        public bool KeyExists(Hive hive, string path) { return With(hive, path, false, k => true); }
        public string[] SubKeys(Hive hive, string path) { return With(hive, path, new string[0], k => k.GetSubKeyNames()); }
        public string[] ValueNames(Hive hive, string path) { return With(hive, path, new string[0], k => k.GetValueNames()); }
    }

#if !PREVIEW
    /// <summary>The only class that writes to the live registry. It is not compiled into the preview build.</summary>
    public sealed class RealRegistry : RealRegistryReader, IRegistry
    {
        public RealRegistry(string userSid) : base(userSid) { }

        public void SetValue(Hive hive, string path, string name, RegData data)
        {
            object v = data.Value;
            if (data.Kind == RegistryValueKind.DWord) v = unchecked((int)Convert.ToUInt32(v));
            else if (data.Kind == RegistryValueKind.QWord) v = unchecked((long)Convert.ToUInt64(v));
            using (var root = Root(hive, ref path))
            using (var k = root.CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
            {
                if (k == null) throw new InvalidOperationException("Cannot open key: " + path);
                k.SetValue(name ?? "", v, data.Kind);
            }
        }

        public void DeleteValue(Hive hive, string path, string name)
        {
            using (var root = Root(hive, ref path))
            using (var k = root.OpenSubKey(path, true))
                if (k != null) k.DeleteValue(name ?? "", false);
        }

        public void CreateKey(Hive hive, string path)
        {
            using (var root = Root(hive, ref path))
            using (root.CreateSubKey(path)) { }
        }

        public void DeleteTree(Hive hive, string path)
        {
            using (var root = Root(hive, ref path)) root.DeleteSubKeyTree(path, false);
        }
    }
#endif

    public static class RealServices
    {
        /// <summary>Read-only query, shared by the live and dry-run versions.</summary>
        public static Func<string, ServiceInfo> Reader(IRegistryReader reg)
        {
            return name =>
            {
                string key = @"SYSTEM\CurrentControlSet\Services\" + name;
                uint? start = reg.Dword(Hive.HKLM, key, "Start");
                if (start == null) return null;
                bool running = false;
                try { using (var c = new ServiceController(name)) running = c.Status == ServiceControllerStatus.Running; }
                catch (InvalidOperationException) { }
                return new ServiceInfo { Start = (int)start.Value, Delayed = reg.Dword(Hive.HKLM, key, "DelayedAutostart") == 1, Running = running };
            };
        }

#if !PREVIEW
        public sealed class Live : IServices
        {
            private readonly Func<string, ServiceInfo> _read;
            public Live(IRegistryReader reg) { _read = Reader(reg); }
            public ServiceInfo Get(string name) { return _read(name); }

            public void Configure(string name, int start, bool delayed)
            {
                IntPtr scm = OpenSCManager(null, null, 0x0001);
                if (scm == IntPtr.Zero) throw new Win32Exception();
                try
                {
                    IntPtr svc = OpenService(scm, name, 0x0002);
                    if (svc == IntPtr.Zero) throw new Win32Exception();
                    try
                    {
                        const uint keep = 0xffffffff;
                        if (!ChangeServiceConfig(svc, keep, (uint)start, keep, null, null, IntPtr.Zero, null, null, null, null)) throw new Win32Exception();
                        if (start == 2)
                        {
                            int flag = delayed ? 1 : 0;
                            if (!ChangeServiceConfig2(svc, 3, ref flag)) throw new Win32Exception();
                        }
                    }
                    finally { CloseServiceHandle(svc); }
                }
                finally { CloseServiceHandle(scm); }
            }

            public void Stop(string name)
            {
                using (var c = new ServiceController(name))
                {
                    if (c.Status == ServiceControllerStatus.Stopped || !c.CanStop) return;
                    c.Stop();
                    // Slow services finish on their own; the start type is already changed.
                    try { c.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15)); }
                    catch (System.ServiceProcess.TimeoutException) { }
                }
            }

            public void Run(string name)
            {
                using (var c = new ServiceController(name))
                {
                    if (c.Status == ServiceControllerStatus.Running) return;
                    c.Start();
                    try { c.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15)); }
                    catch (System.ServiceProcess.TimeoutException) { }
                }
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string machine, string db, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenService(IntPtr scm, string name, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ChangeServiceConfig(IntPtr svc, uint type, uint start, uint error, string path, string group, IntPtr tag, string deps, string user, string pwd, string display);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ChangeServiceConfig2(IntPtr svc, int level, ref int info);
        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseServiceHandle(IntPtr h);
#endif
    }

    /// <summary>Power plans through powrprof.dll, so no localised powercfg output has to be parsed.</summary>
    public sealed class RealPower : IPower
    {
        private static void Check(uint rc) { if (rc != 0) throw new Win32Exception((int)rc); }

        public Guid Active()
        {
            IntPtr p;
            Check(PowerGetActiveScheme(IntPtr.Zero, out p));
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
            finally { LocalFree(p); }
        }

        public bool Exists(Guid scheme)
        {
            for (uint i = 0; i < 200; i++)
            {
                Guid g = Guid.Empty;
                uint size = 16;
                if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, ref g, ref size) != 0) return false;
                if (g == scheme) return true;
            }
            return false;
        }

        public uint? Read(Guid scheme, Guid sub, Guid setting, bool ac)
        {
            uint v;
            uint rc = ac ? PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out v) : PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out v);
            return rc == 0 ? (uint?)v : null;
        }

        public bool? Hibernate()
        {
            var caps = new byte[256];
            return GetPwrCapabilities(caps) ? (bool?)(caps[8] != 0) : null; // SYSTEM_POWER_CAPABILITIES.HiberFilePresent
        }

#if PREVIEW
        private static Exception No() { return new NotSupportedException("Preview build cannot change the system"); }
        public void Write(Guid scheme, Guid sub, Guid setting, bool ac, uint value) { throw No(); }
        public void SetActive(Guid scheme) { throw No(); }
        public void Duplicate(Guid source, Guid target, string name) { throw No(); }
        public void Delete(Guid scheme) { throw No(); }
        public void SetHibernate(bool on) { throw No(); }
#else
        public void Write(Guid scheme, Guid sub, Guid setting, bool ac, uint value)
        {
            Check(ac ? PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, value) : PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, value));
        }

        public void SetActive(Guid scheme) { Check(PowerSetActiveScheme(IntPtr.Zero, ref scheme)); }

        public void Duplicate(Guid source, Guid target, string name)
        {
            IntPtr dest = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.StructureToPtr(target, dest, false);
                Check(PowerDuplicateScheme(IntPtr.Zero, ref source, ref dest));
                var text = Encoding.Unicode.GetBytes(name + "\0");
                Check(PowerWriteFriendlyName(IntPtr.Zero, ref target, IntPtr.Zero, IntPtr.Zero, text, (uint)text.Length));
            }
            finally { Marshal.FreeHGlobal(dest); }
        }

        public void Delete(Guid scheme) { Check(PowerDeleteScheme(IntPtr.Zero, ref scheme)); }

        public void SetHibernate(bool on)
        {
            var r = Proc.Run(Proc.System32("powercfg.exe"), "/hibernate " + (on ? "on" : "off"), 30000);
            if (r.ExitCode != 0) throw new InvalidOperationException("powercfg: " + r.Output.Trim());
        }

        [DllImport("powrprof.dll")] private static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("powrprof.dll")] private static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] private static extern uint PowerDuplicateScheme(IntPtr root, ref Guid source, ref IntPtr dest);
        [DllImport("powrprof.dll")] private static extern uint PowerDeleteScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] private static extern uint PowerWriteFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] name, uint size);
#endif
        [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] private static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr sub, uint access, uint index, ref Guid buffer, ref uint size);
        [DllImport("powrprof.dll")] private static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] private static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] [return: MarshalAs(UnmanagedType.I1)] private static extern bool GetPwrCapabilities(byte[] caps);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr p);
    }

    /// <summary>Get-MMAgent through Windows PowerShell. The answer is cached because each call starts a process.</summary>
    public sealed class RealMemoryAgent : IMemoryAgent
    {
        private Dictionary<string, bool> _cache;
        private readonly object _lock = new object();

        public bool? Get(string feature)
        {
            lock (_lock)
            {
                if (_cache == null)
                {
                    _cache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    var r = Proc.PowerShell("$m = Get-MMAgent -ErrorAction Stop; 'MemoryCompression=' + $m.MemoryCompression; 'PageCombining=' + $m.PageCombining", 30000);
                    if (r.ExitCode == 0)
                        foreach (var line in r.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var p = line.Split('=');
                            bool b;
                            if (p.Length == 2 && bool.TryParse(p[1].Trim(), out b)) _cache[p[0].Trim()] = b;
                        }
                }
                bool v;
                return _cache.TryGetValue(feature, out v) ? (bool?)v : null;
            }
        }

        public void Set(string feature, bool on)
        {
#if PREVIEW
            throw new NotSupportedException("Preview build cannot change the system");
#else
            if (feature != "MemoryCompression" && feature != "PageCombining") throw new ArgumentException("Unknown feature: " + feature);
            var r = Proc.PowerShell((on ? "Enable" : "Disable") + "-MMAgent -" + feature + " -ErrorAction Stop", 60000);
            lock (_lock) _cache = null;
            if (r.ExitCode != 0) throw new InvalidOperationException("MMAgent: " + r.Output.Trim());
#endif
        }
    }

    public sealed class ProcResult { public int ExitCode; public string Output = ""; }

    public static class Proc
    {
        public static string System32(string exe) { return Path.Combine(Environment.SystemDirectory, exe); }

        /// <summary>Runs a hidden console program and returns its output (stdout + stderr).</summary>
        public static ProcResult Run(string exe, string args, int timeoutMs)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Environment.SystemDirectory
            };
            var sb = new StringBuilder();
            using (var p = new Process { StartInfo = psi })
            {
                DataReceivedEventHandler h = (o, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.OutputDataReceived += h;
                p.ErrorDataReceived += h;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch (InvalidOperationException) { }
                    return new ProcResult { ExitCode = -1, Output = "timeout" };
                }
                p.WaitForExit();
                lock (sb) return new ProcResult { ExitCode = p.ExitCode, Output = sb.ToString() };
            }
        }

        public static ProcResult PowerShell(string script, int timeoutMs)
        {
            string full = "$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false; try { " + script + " } catch { $_.Exception.Message; exit 1 }";
            return Run(System32(@"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(full)), timeoutMs);
        }

        /// <summary>
        /// Opens a page, settings link or folder through Explorer, so it runs with the normal rights of the desktop user
        /// and not as administrator.
        /// </summary>
        public static void OpenAsUser(string target)
        {
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using (Process.Start(new ProcessStartInfo(explorer, "\"" + target + "\"") { UseShellExecute = false })) { }
        }

        public static void ShowInFolder(string file)
        {
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using (Process.Start(new ProcessStartInfo(explorer, "/select,\"" + file + "\"") { UseShellExecute = false })) { }
        }

        public static void OpenSystem(string exe, string args)
        {
            using (Process.Start(new ProcessStartInfo(exe, args ?? "") { UseShellExecute = true })) { }
        }
    }

    /// <summary>Who is really sitting at the desktop.</summary>
    public static class DesktopUser
    {
        public static string ProcessSid { get { using (var id = WindowsIdentity.GetCurrent()) return id.User.Value; } }

        public static bool IsAdmin
        {
            get { using (var id = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }
        }

        /// <summary>Owner of explorer.exe in this session; falls back to the process user.</summary>
        public static string Sid()
        {
            int session;
            using (var me = Process.GetCurrentProcess()) session = me.SessionId;
            foreach (var p in Process.GetProcessesByName("explorer"))
            {
                using (p)
                {
                    IntPtr token = IntPtr.Zero;
                    try
                    {
                        // 0x000A = TOKEN_QUERY | TOKEN_DUPLICATE, WindowsIdentity copies the handle
                        if (p.SessionId != session || !OpenProcessToken(p.Handle, 0x000A, out token)) continue;
                        using (var id = new WindowsIdentity(token)) return id.User.Value;
                    }
                    catch (Win32Exception) { }
                    catch (InvalidOperationException) { }
                    finally { if (token != IntPtr.Zero) CloseHandle(token); }
                }
            }
            return ProcessSid;
        }

        public static string Profile(IRegistryReader reg, string sid)
        {
            string p = reg.Text(Hive.HKLM, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + sid, "ProfileImagePath");
            p = p == null ? null : Environment.ExpandEnvironmentVariables(p);
            return p != null && Directory.Exists(p) ? p : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        [DllImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr h);
    }

    /// <summary>
    /// The backup is read by an elevated process, so only administrators may write to its folder.
    /// Otherwise a normal program could plant values there and wait for "Undo".
    /// </summary>
    public static class DataFolder
    {
        public static string Location { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "XyronPCOptimizer"); } }

#if !PREVIEW
        public static string Prepare()
        {
            string dir = Location;
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            if (Directory.Exists(dir))
            {
                var owner = Directory.GetAccessControl(dir, AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
                bool link = (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0;
                if (link || owner == null || !(owner.Equals(admins) || owner.Equals(system)))
                    Directory.Move(dir, dir + ".untrusted-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
            }
            var sec = new DirectorySecurity();
            sec.SetAccessRuleProtection(true, false);
            sec.SetOwner(admins);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            sec.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            sec.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            sec.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.ReadAndExecute, inherit, PropagationFlags.None, AccessControlType.Allow));
            if (Directory.Exists(dir)) Directory.SetAccessControl(dir, sec); else Directory.CreateDirectory(dir, sec);
            return dir;
        }
#endif
    }
}
