#if PREVIEW
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Xyron.Core;
using Xyron.Modules;

namespace Xyron.UI
{
    /// <summary>Preview build only: made-up data for the pictures in the documentation, so that no real PC is shown.</summary>
    public sealed partial class MainVM
    {
        public bool Showcase;

        public void StartSamples()
        {
            Showcase = true;
            _timer.Stop();
            _info = new MachineInfo
            {
                Os = "Windows 11 Pro 24H2 (26100)", Board = "Example Desktop", Cpu = "Example CPU 8-Core", Cores = 8, Threads = 16, Gpu = "Example Graphics 12 GB", Bios = "1.20", SecureBoot = true,
                Antivirus = "Windows Defender", Drives = { new DriveRow { Name = "C:", Total = 1000L << 30, Free = 412L << 30 }, new DriveRow { Name = "D:", Total = 2000L << 30, Free = 130L << 30 } }
            };
            foreach (var t in Tweaks.Where(t => t.IsMust && !t.IsRisky && t.CanApply).Take(9).ToList()) H.Engine.Apply(t.T, t.Choice);
        }

        /// <summary>Replaces what the page has just read from this PC.</summary>
        public void Sample(string page)
        {
            const string home = @"C:\Users\Alex\";
            Cpu = 14; Ram = 58; RamText = L.F("s.used", L.Size((long)(18.6 * (1L << 30))), L.Size(32L << 30)); _tempBytes = (long)(2.4 * (1L << 30));
            foreach (var n in new[] { "Cpu", "CpuText", "Ram", "RamShare", "RamText", "TempText", "IsDry" }) Raise(n);
            BuildInfoRows();

            if (page == "boost")
            {
                Func<string, string, double, bool, int, bool, RunningVM> app = (name, by, mb, window, count, locked) => new RunningVM(new RunningApp
                {
                    Name = name, Publisher = by, Memory = (long)(mb * (1 << 20)), HasWindow = window, Protected = locked, ProcessName = name, Path = @"C:\Program Files\" + name + @"\app.exe",
                    Processes = Enumerable.Range(1, count).Select(i => new KeyValuePair<int, DateTime>(i, DateTime.MinValue)).ToList()
                }, this);
                Running = new List<RunningVM>
                {
                    app("Web Browser", "Example Corp.", 2140, true, 18, false), app("Chat", "Example Chat Inc.", 612, false, 6, false), app("Game Launcher", "Example Games", 438, false, 4, false), app("Photo Editor", "Example Studio", 391, true, 1, false),
                    app("Music Player", "Example Music", 274, true, 3, false), app("Cloud Sync", "Example Cloud", 156, false, 1, false), app("Mouse Software", "Example Devices", 88, false, 2, false), app("Antivirus", "Example Security", 203, false, 3, true)
                };
                Running[1].Selected = Running[2].Selected = true;
                RaiseRunning();
            }
            if (page == "health")
            {
                var now = DateTime.UtcNow;
                HealthItems = Health.Evaluate(new HealthFacts
                {
                    Antivirus = "Windows Defender", AntivirusOn = true, AntivirusCurrent = true, FirewallOn = true, LastUpdateUtc = now.AddDays(-6), RestoreOn = false, Drives = _info.Drives, BadDisks = 0, DeviceErrors = 0,
                    Battery = 0.91, TempBytes = _tempBytes, StartupOn = 13, MemoryShare = 0.58, Uptime = TimeSpan.FromDays(2)
                }, now).Select(i => new HealthVM(i, this)).ToList();
                Raise("HealthItems"); Raise("HealthSummary");
            }
            if (page == "popups")
            {
                Popups = new[] { "Chat", "Cloud Sync", "Game Launcher", "Mail", "Music Player", "Photo Editor", "Shopping Assistant", "Web Browser" }.Select((n, i) => new PopupVM(new NotifyItem { Id = "Example." + n.Replace(" ", ""), Name = n, Enabled = i % 3 != 2 }, this))
                    .Concat(new[] { new PopupVM(new NotifyItem { Id = "Windows.SystemToast.SecurityAndMaintenance", Name = "Windows Security", Enabled = true, Protected = true }, this) }).ToList();
                Raise("Popups");
            }
            if (page == "clean")
            {
                var mb = new Dictionary<string, int> { { "usertemp", 1840 }, { "wintemp", 610 }, { "crash", 322 }, { "wer", 41 }, { "thumbs", 96 }, { "shader", 1210 }, { "chrome", 780 }, { "msedge", 415 }, { "discord", 268 } };
                foreach (var c in CleanItems) { int m; c.Result = new CleanResult { Bytes = mb.TryGetValue(c.T.Id, out m) ? (long)m << 20 : 0, Files = m * 7 }; }
                Raise("CleanTotal");
            }
            if (page == "startup")
            {
                StartupItems = new[]
                {
                    new StartupItem { Name = "Chat", Publisher = "Example Chat Inc.", Source = "user", Command = home + @"AppData\Local\Chat\chat.exe --minimized", Enabled = true },
                    new StartupItem { Name = "Cloud Sync", Publisher = "Example Cloud", Source = "user", Command = @"C:\Program Files\Cloud Sync\sync.exe", Enabled = true },
                    new StartupItem { Name = "Game Launcher", Publisher = "Example Games", Source = "machine", Command = @"C:\Program Files\Game Launcher\launcher.exe -silent", Enabled = false },
                    new StartupItem { Name = "Music Player", Publisher = "Example Music", Source = "user", Command = home + @"AppData\Roaming\Music\player.exe", Enabled = false },
                    new StartupItem { Name = "Updater", Publisher = "Example Studio", Source = "task", Command = @"C:\Program Files\Photo Editor\update.exe", Enabled = true },
                    new StartupItem { Name = "Windows Security", Publisher = "Microsoft Corporation", Source = "machine", Command = @"C:\Windows\System32\SecurityHealthSystray.exe", Enabled = true, Protected = true }
                }.Select(i => new StartupVM(i, this)).ToList();
                Raise("StartupItems"); Raise("NoStartup");
            }
            if (page == "apps")
            {
                Func<string, string, int, bool, AppItem> a = (n, by, mb, locked) => new AppItem { Name = n, Publisher = by, Version = "1.4", SizeKb = mb * 1024L, Protected = locked, Folder = @"C:\Program Files\" + n };
                _desktop = new List<AppItem> { a("Antivirus", "Example Security", 720, true), a("Chat", "Example Chat Inc.", 380, false), a("Cloud Sync", "Example Cloud", 210, false), a("Game Launcher", "Example Games", 940, false), a("Music Player", "Example Music", 310, false), a("Photo Editor", "Example Studio", 2850, false), a("Video Editor", "Example Studio", 4120, false), a("Web Browser", "Example Corp.", 640, false) };
                AppSort = 1;
                RaiseApps();
            }
            if (page == "largefiles" || page == "duplicates")
            {
                Places = new List<string> { @"D:\" };
                Raise("Places");
                Place = Places[0];
            }
            if (page == "duplicates")
            {
                ShowDuplicates(new[]
                {
                    new DuplicateGroup { Size = 4L << 30, Paths = { @"D:\Videos\holiday-2025.mp4", @"D:\Backup\Videos\holiday-2025.mp4", @"D:\Phone\Camera\VID_20250714.mp4" } },
                    new DuplicateGroup { Size = 1300L << 20, Paths = { @"D:\Archive\project-assets.zip", @"D:\Downloads\project-assets (1).zip" } },
                    new DuplicateGroup { Size = 420L << 20, Paths = { @"D:\Music\live-set.flac", @"D:\Music\Unsorted\live-set copy.flac" } }
                });
                SelectCopies.Execute(null);
            }
        }
    }

    public static partial class Shots
    {
        public static void StartShowcase(Application app, Window win, MainVM vm, Tray tray, string dir)
        {
            Directory.CreateDirectory(dir);
            Scale = 2;
            Motion.Allowed = false;
            win.IsHitTestVisible = false; // the real mouse must not light up a button
            win.Loaded += async (o, e) =>
            {
                int code = 0;
                try
                {
                    await vm.Start();
                    vm.StartSamples();
                    await vm.RefreshStates(vm.Tweaks);
                    foreach (var page in new[] { "status", "boost", "health", "important", "Privacy", "Gaming", "clean", "startup", "apps", "popups", "tools", "duplicates", "history" })
                    {
                        if (page == "duplicates") vm.OpenTool(vm.ToolGroups.SelectMany(g => g.Items).First(i => i.T.Id == page).T); else vm.Go(page);
                        await Settle(vm);
                        vm.Sample(page);
                        if (page == "Privacy") foreach (var t in vm.Rows.Where(r => r.CanApply).Take(3)) t.Selected = true;
                        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
                        await Task.Delay(500); // the bar in the navigation has to arrive
                        await Settle(vm);
                        Write((FrameworkElement)win.Content, Path.Combine(dir, page.ToLowerInvariant() + ".png"));
                        vm.ClearSelection.Execute(null);
                    }
                    foreach (var lang in new[] { "tr", "ru" })
                    {
                        vm.SwitchLang(lang);
                        vm.Go("boost");
                        await Settle(vm);
                        vm.Sample("boost");
                        await Task.Delay(500);
                        Write((FrameworkElement)win.Content, Path.Combine(dir, "boost-" + lang + ".png"));
                    }
                    vm.SwitchLang("en");
                    await Info(win, vm, dir, "en", new List<string>());
                    tray.Open();
                    await Settle(vm);
                    vm.Sample("boost");
                    System.Windows.Input.CommandManager.InvalidateRequerySuggested();
                    await Task.Delay(300);
                    Write((FrameworkElement)tray.Panel.Content, Path.Combine(dir, "tray.png"));
                    tray.Hide();
                    vm.MiniOn = true;
                    vm.Sample("");
                    await Settle(vm);
                    Write((FrameworkElement)Application.Current.Windows.Cast<Window>().First(w => w.Title == "Xyron").Content, Path.Combine(dir, "mini.png"));
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString()); code = 1; }
                app.Shutdown(code);
            };
            win.Show();
        }
    }
}
#endif
