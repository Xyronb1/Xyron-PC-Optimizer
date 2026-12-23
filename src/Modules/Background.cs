using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Xyron.Core;

namespace Xyron.Modules
{
    /// <summary>One program with all of its processes.</summary>
    public sealed class RunningApp
    {
        public string Name, Path, ProcessName, Publisher = "";
        public long Memory;
        public bool HasWindow, Protected;
        public List<KeyValuePair<int, DateTime>> Processes = new List<KeyValuePair<int, DateTime>>(); // id and start time, because Windows reuses ids
    }

    /// <summary>
    /// Programs of the signed-in user that run right now. Windows' own processes are never listed; security programs, antivirus and
    /// Dell/Alienware are shown but locked.
    /// </summary>
    public sealed class BackgroundApps
    {
        private readonly Sys _sys;
        private readonly string _windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        public BackgroundApps(Sys sys) { _sys = sys; }

        /// <summary>Whether a program may appear in the list at all.</summary>
        public static bool IsUserProgram(string processName, string path, string windowsFolder)
        {
            return !string.IsNullOrEmpty(path) && !path.StartsWith(windowsFolder, StringComparison.OrdinalIgnoreCase)
                && path.IndexOf(@"\antigravity\", StringComparison.OrdinalIgnoreCase) < 0 /* its helpers have other names */ && !ProcessTuner.IsSystem(processName);
        }

        public List<RunningApp> List()
        {
            var map = new Dictionary<string, RunningApp>(StringComparer.OrdinalIgnoreCase);
            using (var me = Process.GetCurrentProcess())
                foreach (var p in Process.GetProcesses())
                    using (p)
                    {
                        try
                        {
                            if (p.Id == me.Id || p.SessionId != me.SessionId) continue;
                            string path = ImagePath(p.Id);
                            if (!IsUserProgram(p.ProcessName, path, _windows)) continue;
                            RunningApp a;
                            if (!map.TryGetValue(path, out a)) map[path] = a = Describe(p.ProcessName, path);
                            a.Processes.Add(new KeyValuePair<int, DateTime>(p.Id, p.StartTime));
                            a.Memory += p.PrivateMemorySize64;
                            a.HasWindow |= p.MainWindowHandle != IntPtr.Zero;
                        }
                        catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { } // ended meanwhile, or not ours
                    }
            return map.Values.Where(a => a.Processes.Count > 0).OrderBy(a => a.Protected).ThenByDescending(a => a.Memory).ToList();
        }

        private static RunningApp Describe(string process, string path)
        {
            string name = null, company = "";
            try { var v = FileVersionInfo.GetVersionInfo(path); name = v.FileDescription; company = (v.CompanyName ?? "").Trim(); }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { }
            return new RunningApp
            {
                ProcessName = process, Path = path, Publisher = company, Name = string.IsNullOrWhiteSpace(name) ? process : name.Trim(),
                Protected = SafetyGuard.IsProtectedItem(process, path, name, company)
            };
        }

        /// <summary>
        /// Closes a program. Programs with a window are asked first, so they can offer to save; "force" ends what is left.
        /// Returns the number of processes that are still running.
        /// </summary>
        public int Close(RunningApp a, bool force)
        {
            if (a.Protected || SafetyGuard.IsProtectedItem(a.ProcessName, a.Path, a.Name, a.Publisher) || !IsUserProgram(a.ProcessName, a.Path, _windows)) throw new SafetyException("Protected program: " + a.Name);
            if (_sys.DryRun) { _sys.Journal((force ? "END " : "CLOSE ") + a.ProcessName + " (" + a.Processes.Count + ")"); return 0; }
#if PREVIEW
            return a.Processes.Count;
#else
            var alive = Alive(a);
            try
            {
                if (!force && alive.Any(HasWindow)) // looked up again: a window may have opened since the list was made
                {
                    foreach (var p in alive.Where(HasWindow)) try { p.CloseMainWindow(); } catch (InvalidOperationException) { }
                    var wait = Stopwatch.StartNew();
                    while (wait.ElapsedMilliseconds < 5000 && !alive.All(HasEnded)) Thread.Sleep(100);
                }
                else
                {
                    foreach (var p in alive) try { if (!HasEnded(p)) p.Kill(); } catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { }
                    var wait = Stopwatch.StartNew();
                    while (wait.ElapsedMilliseconds < 3000 && !alive.All(HasEnded)) Thread.Sleep(50);
                }
                return alive.Count(p => !HasEnded(p));
            }
            finally { foreach (var p in alive) p.Dispose(); }
#endif
        }

        private static bool HasEnded(Process p) { try { return p.HasExited; } catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { return false; } }
        private static bool HasWindow(Process p) { try { return p.MainWindowHandle != IntPtr.Zero; } catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { return false; } }

        /// <summary>The same processes as in the list: id, start time and program must still match.</summary>
        private static List<Process> Alive(RunningApp a)
        {
            var r = new List<Process>();
            foreach (var id in a.Processes)
            {
                Process p = null;
                try
                {
                    p = Process.GetProcessById(id.Key);
                    if (p.StartTime == id.Value && string.Equals(ImagePath(p.Id), a.Path, StringComparison.OrdinalIgnoreCase)) { r.Add(p); p = null; }
                }
                catch (Exception ex) when (ex is ArgumentException || ex is Win32Exception || ex is InvalidOperationException) { }
                finally { if (p != null) p.Dispose(); }
            }
            return r;
        }

        /// <summary>
        /// Asks Windows to take unused memory back from background programs. Nothing is closed; the program in front is left alone,
        /// because it would stutter. The effect is short: programs fetch what they need again.
        /// </summary>
        public int TrimMemory()
        {
            var all = List();
            var front = Front(all);
            var list = all.Where(a => !a.Protected && a != front).ToList();
            if (_sys.DryRun) { _sys.Journal("TRIM MEMORY of " + list.Count + " programs"); return list.Count; }
            int n = 0;
#if !PREVIEW
            foreach (var a in list)
            {
                var alive = Alive(a);
                foreach (var p in alive)
                    using (p)
                    {
                        try { EmptyWorkingSet(p.Handle); }
                        catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { }
                    }
                if (alive.Count > 0) n++;
            }
#endif
            return n;
        }

        /// <summary>
        /// The program the user works with. This app itself is in front while its button is pressed, so the uppermost
        /// normal window of a listed program counts.
        /// </summary>
        public static RunningApp Front(List<RunningApp> list)
        {
            RunningApp found = null;
            EnumWindows((w, _) => // goes from the top to the bottom
            {
                if (!IsWindowVisible(w) || IsIconic(w) || (GetWindowLong(w, -20) & 0x80) != 0 /* tool window */ || GetWindowTextLength(w) == 0) return true;
                int cloaked;
                if (DwmGetWindowAttribute(w, 14, out cloaked, 4) == 0 && cloaked != 0) return true; // on another desktop or suspended
                uint id;
                GetWindowThreadProcessId(w, out id);
                found = list.FirstOrDefault(a => a.Processes.Any(p => p.Key == id));
                return found == null;
            }, IntPtr.Zero);
            return found;
        }

        private static string ImagePath(int id)
        {
            IntPtr h = OpenProcess(0x1000, false, id); // query limited information
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder name, ref int size);
#if !PREVIEW
        [DllImport("psapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EmptyWorkingSet(IntPtr process);
#endif
        private delegate bool WindowVisitor(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumWindows(WindowVisitor visit, IntPtr data);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    }
}
