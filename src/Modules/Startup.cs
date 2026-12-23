using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xyron.Core;

namespace Xyron.Modules
{
    public sealed class StartupTask { public string Path; public string Name; public string Command; public bool Enabled; }

    public interface ITasks
    {
        List<StartupTask> LogonTasks();
        void SetEnabled(string path, bool on);
    }

    public sealed class StartupItem
    {
        public string Name, Command, Publisher, Source;   // Source: user / machine / machine32 / userfolder / commonfolder / task
        public bool Enabled, Protected;
        public Hive Hive;
        public string ApprovedKey, ApprovedName, TaskPath;
    }

    /// <summary>
    /// Uses the same on/off switch as Task Manager (StartupApproved), so nothing is deleted.
    /// The original script emptied the Run keys and the startup folders.
    /// </summary>
    public sealed class StartupManager
    {
        private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Run32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
        private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
        private readonly Sys _sys;
        private readonly ITasks _tasks;
        private readonly string _userFolder, _commonFolder;

        public StartupManager(Sys sys, ITasks tasks, string userFolder, string commonFolder)
        {
            _sys = sys; _tasks = tasks; _userFolder = userFolder; _commonFolder = commonFolder;
        }

        public List<StartupItem> List()
        {
            var r = new List<StartupItem>();
            AddRun(r, Hive.HKCU, Run, "Run", "user");
            AddRun(r, Hive.HKLM, Run, "Run", "machine");
            AddRun(r, Hive.HKLM, Run32, "Run32", "machine32");
            AddFolder(r, Hive.HKCU, _userFolder, "userfolder");
            AddFolder(r, Hive.HKLM, _commonFolder, "commonfolder");
            foreach (var t in _tasks.LogonTasks())
                r.Add(new StartupItem { Name = t.Name, Command = t.Command, Source = "task", Enabled = t.Enabled, TaskPath = t.Path });
            foreach (var i in r)
            {
                i.Publisher = Publisher(i.Command);
                i.Protected = SafetyGuard.IsProtectedItem(i.Name, i.Command, i.Publisher, i.TaskPath);
            }
            return r.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private void AddRun(List<StartupItem> r, Hive hive, string key, string approved, string source)
        {
            foreach (var n in _sys.Reg.ValueNames(hive, key))
            {
                string cmd = _sys.Reg.Text(hive, key, n);
                if (n.Length == 0 || string.IsNullOrWhiteSpace(cmd)) continue;
                r.Add(new StartupItem { Name = n, Command = cmd, Source = source, Hive = hive, ApprovedKey = Approved + approved, ApprovedName = n, Enabled = IsOn(hive, Approved + approved, n) });
            }
        }

        private void AddFolder(List<StartupItem> r, Hive hive, string folder, string source)
        {
            if (folder == null || !Directory.Exists(folder)) return;
            foreach (var f in Directory.GetFiles(folder))
            {
                string n = Path.GetFileName(f);
                if (n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                r.Add(new StartupItem { Name = Path.GetFileNameWithoutExtension(f), Command = f, Source = source, Hive = hive, ApprovedKey = Approved + "StartupFolder", ApprovedName = n, Enabled = IsOn(hive, Approved + "StartupFolder", n) });
            }
        }

        private bool IsOn(Hive hive, string key, string name)
        {
            var d = _sys.Reg.GetValue(hive, key, name);
            var b = d == null ? null : d.AsBytes();
            return b == null || b.Length == 0 || (b[0] & 1) == 0; // odd first byte = disabled
        }

        public void SetEnabled(StartupItem i, bool on)
        {
            if (i.Protected) throw new SafetyException("Protected startup item: " + i.Name);
            if (i.Source == "task") _tasks.SetEnabled(i.TaskPath, on);
            else
            {
                var b = new byte[12];
                b[0] = (byte)(on ? 2 : 3);
                if (!on) Array.Copy(BitConverter.GetBytes(_sys.UtcNow().ToFileTimeUtc()), 0, b, 4, 8);
                _sys.Reg.SetValue(i.Hive, i.ApprovedKey, i.ApprovedName, RegData.Bin(b));
            }
            i.Enabled = on;
        }

        /// <summary>Executable part of a command line, or null.</summary>
        public static string ExePath(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;
            string c = Environment.ExpandEnvironmentVariables(command.Trim());
            if (c.StartsWith("\""))
            {
                int e = c.IndexOf('"', 1);
                return e > 1 ? c.Substring(1, e - 1) : null;
            }
            int x = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return x > 0 ? c.Substring(0, x + 4) : c.Split(' ')[0];
        }

        private static string Publisher(string command)
        {
            try
            {
                string exe = ExePath(command);
                return exe != null && Path.IsPathRooted(exe) && File.Exists(exe) ? FileVersionInfo.GetVersionInfo(exe).CompanyName ?? "" : "";
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is NotSupportedException || ex is UnauthorizedAccessException) { return ""; }
        }
    }

    /// <summary>Task Scheduler through its COM interface. Microsoft's own tasks are never listed.</summary>
    public sealed class RealTasks : ITasks
    {
        private static dynamic Connect()
        {
            dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            s.Connect();
            return s;
        }

        public List<StartupTask> LogonTasks()
        {
            var r = new List<StartupTask>();
            try { Walk(Connect().GetFolder("\\"), r); }
            catch (System.Runtime.InteropServices.COMException) { }
            return r;
        }

        private static void Walk(dynamic folder, List<StartupTask> r)
        {
            foreach (dynamic t in folder.GetTasks(1))
            {
                try
                {
                    bool atStart = false;
                    foreach (dynamic g in t.Definition.Triggers) { int type = (int)g.Type; if (type == 8 || type == 9) atStart = true; }
                    if (!atStart) continue;
                    string cmd = "";
                    foreach (dynamic a in t.Definition.Actions) if ((int)a.Type == 0) { cmd = (string)a.Path; break; }
                    r.Add(new StartupTask { Path = (string)t.Path, Name = (string)t.Name, Command = cmd ?? "", Enabled = (bool)t.Enabled });
                }
                catch (System.Runtime.InteropServices.COMException) { }
            }
            foreach (dynamic f in folder.GetFolders(0))
                if (!((string)f.Path).StartsWith(@"\Microsoft", StringComparison.OrdinalIgnoreCase)) Walk(f, r);
        }

        public void SetEnabled(string path, bool on)
        {
#if PREVIEW
            throw new NotSupportedException("Preview build cannot change the system");
#else
            if (path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase)) throw new SafetyException("Windows task: " + path);
            Connect().GetFolder("\\").GetTask(path).Enabled = on;
#endif
        }
    }

    public sealed class OverlayTasks : ITasks
    {
        private readonly ITasks _inner;
        private readonly Action<string> _journal;
        private readonly Dictionary<string, bool> _state = new Dictionary<string, bool>();
        public OverlayTasks(ITasks inner, Action<string> journal) { _inner = inner; _journal = journal; }

        public List<StartupTask> LogonTasks()
        {
            var l = _inner.LogonTasks();
            foreach (var t in l) { bool b; if (_state.TryGetValue(t.Path, out b)) t.Enabled = b; }
            return l;
        }

        public void SetEnabled(string path, bool on) { _state[path] = on; _journal("TASK " + path + " enabled=" + on); }
    }
}
