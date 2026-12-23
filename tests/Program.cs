using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Win32;
using Xyron.Catalog;
using Xyron.Core;
using Xyron.Modules;

namespace Xyron.Tests
{
    /// <summary>Own small runner, so no test framework has to be installed. Argument: project folder.</summary>
    public static class Program
    {
        private static readonly int[] Builds = { 19045, 22631, 26100 };
        private static string _root;

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            _root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
            var tests = new List<KeyValuePair<string, Action>>();
            Action<string, Action> T = (n, a) => tests.Add(new KeyValuePair<string, Action>(n, a));

            T("registry values survive encode/decode", EncodeDecode);
            T("catalogue: ids, texts and sources are complete", CatalogueComplete);
            T("catalogue: no registry value is shared by two tweaks", NoSharedAtoms);
            T("catalogue: nothing protected is touched", NothingProtected);
            T("catalogue: guard lets every tweak through on Windows 10 and 11", () => Each((pc, t, c) => Check.True(pc.Engine.Apply(t, c).Ok, t.Id)));
            T("apply shows Applied, undo returns the exact old state", RoundTrip);
            T("undo restores unusual old values", OddOldValues);
            T("apply twice keeps the first old value", ApplyTwice);
            T("all tweaks on, then undone in random order", AllTogether);
            T("a failed write rolls everything back", Rollback);
            T("unsupported Windows versions are refused", Unsupported);
            T("undo without a record changes nothing", UndoWithoutRecord);
            T("backup file: survives a restart of the app", BackupPersists);
            T("backup file: damaged file is kept aside", BackupCorrupt);
            T("guard blocks protected keys, values and services", Guard);
            T("update pause: end date, expiry and undo", Pause);
            T("mouse curve matches the known 100% values", MouseCurve);
            T("scancode map keeps other keys", Scancodes);
            T("string list keeps other entries", Tokens);
            T("cleaner: only old files in known folders, links are not followed", Cleaning);
            T("cleaner: a folder swapped for a link is not followed", LinkAttack);
            T("backup file: damaged file falls back to the previous copy", BackupFallback);
            T("cleaner: dry-run deletes nothing", CleaningDryRun);
            T("startup: off and on without deleting", StartupToggle);
            T("startup: security and Dell items are locked", StartupProtected);
            T("apps: list, locks and uninstall commands", Apps);
            T("files: only ordinary user files can be removed", RemovableFiles);
            T("files: duplicates by content, one copy must stay equal", DuplicateFiles);
            T("files: dry-run moves nothing", RecycleDryRun);
            T("running apps: Windows, security and Dell are out of reach", RunningLocked);
            T("pop-ups: switch, names and locks", PopupSwitch);
            T("health: limits", HealthLimits);
            T("virus scan: arguments", ScanArguments);
            T("tools: https and official addresses only", ToolLinks);
            T("answer file: valid XML, no bypass, checked user name", AnswerFile);
            T("CPU core masks", CoreMasks);
            T("licences: Apache-2.0 for this project, MIT text of the original scripts kept", Licence);
            T("interface texts: every key once, in three languages", InterfaceTexts);
            T("this PC (read only): every tweak can be read and simulated", ThisPc);

            // Independent of each other, so they run side by side.
            var results = new string[tests.Count];
            Parallel.For(0, tests.Count, i =>
            {
                var sw = Stopwatch.StartNew();
                try { tests[i].Value(); results[i] = "ok    " + tests[i].Key + "  (" + sw.ElapsedMilliseconds + " ms)"; }
                catch (Exception ex) { results[i] = "FAIL  " + tests[i].Key + "\n      " + (ex is Fail ? ex.Message : ex.ToString()); }
            });
            foreach (var r in results) Console.WriteLine(r);
            int failed = results.Count(r => r.StartsWith("FAIL"));
            Console.WriteLine(failed == 0 ? "All " + tests.Count + " tests passed." : failed + " of " + tests.Count + " tests failed.");
            return failed == 0 ? 0 : 1;
        }

        private static int Choices(Tweak t) { return t.Choices == null ? 1 : t.Choices.Length; }

        /// <summary>Runs on a fresh fake PC for each supported tweak, choice and Windows build.</summary>
        private static void Each(Action<FakePc, Tweak, int> f)
        {
            foreach (int b in Builds)
                foreach (var t in Tweaks.All)
                {
                    if (b < t.MinBuild || b > t.MaxBuild) continue;
                    for (int c = 0; c < Choices(t); c++)
                    {
                        var pc = new FakePc(b, b == 19045 ? "IoTEnterpriseS" : "Professional");
                        if (t.Build(pc.Sys, c).Count > 0) f(pc, t, c);
                    }
                }
        }

        private static void EncodeDecode()
        {
            var all = new[]
            {
                RegData.Dword(0), RegData.Dword(uint.MaxValue), new RegData(RegistryValueKind.QWord, ulong.MaxValue), RegData.Str(""), RegData.Str("a;b:c \"ğ\" д"), RegData.Expand("%x%"),
                RegData.Bin(new byte[0]), RegData.Bin(new byte[] { 0, 255, 16 }), new RegData(RegistryValueKind.MultiString, new[] { "a,b", "", "ş" }), new RegData(RegistryValueKind.MultiString, new string[0]), new RegData(RegistryValueKind.None, new byte[] { 1 })
            };
            foreach (var d in all)
            {
                var back = RegData.Decode(d.Encode());
                Check.Same(d.Kind, back.Kind, "kind");
                Check.Same(d.Encode(), back.Encode(), "value");
            }
            Check.Throws<FormatException>(() => RegData.Decode("nonsense"), "bad record");
        }

        private static void CatalogueComplete()
        {
            var all = Tweaks.All;
            Check.True(all.Count >= 130, "count " + all.Count);
            Check.Same(all.Count, all.Select(t => t.Id.ToLowerInvariant()).Distinct().Count(), "unique ids");
            foreach (var t in all)
            {
                foreach (var tri in new[] { t.Title, t.What, t.Side }.Concat(t.Choices ?? new Tri[0]))
                {
                    Check.True(tri != null, t.Id + " text missing");
                    foreach (var s in tri.All) Check.True(!string.IsNullOrWhiteSpace(s), t.Id + " empty text");
                }
                Check.True(Regex.IsMatch(t.What.Ru, "[а-яА-Я]"), t.Id + " Russian text is not Russian");
                Check.True(!Regex.IsMatch(t.What.En, "[ğışçöüĞİŞÇÖÜа-яА-Я]"), t.Id + " English text has foreign letters: " + t.What.En);
                Check.True(!t.All().Any(x => Regex.IsMatch(x, "fr33thy|ultimate ?windows", RegexOptions.IgnoreCase)), t.Id + " old project name");
                Check.True(t.Source.Length > 0, t.Id + " source");
                Check.True(t.Builders.Count > 0, t.Id + " does nothing");
            }
            Check.Same(Enum.GetValues(typeof(Category)).Length, all.Select(t => t.Category).Distinct().Count(), "every category has items");
            foreach (var t in all)
                Check.True(Builds.Any(b => b >= t.MinBuild && b <= t.MaxBuild && Enumerable.Range(0, Choices(t)).Any(c => t.Build(new FakePc(b).Sys, c).Count > 0)), t.Id + " never applies anywhere");
        }

        private static IEnumerable<string> All(this Tweak t) { return t.Title.All.Concat(t.What.All).Concat(t.Side.All); }

        private static void NoSharedAtoms()
        {
            foreach (int b in Builds)
            {
                var pc = new FakePc(b);
                var owner = new Dictionary<string, string>();
                foreach (var t in Tweaks.All.Where(x => x.FitsOs(pc.Sys.Os)))
                    foreach (var a in t.Build(pc.Sys, t.DefaultChoice))
                    {
                        string other;
                        if (owner.TryGetValue(a.Key, out other)) throw new Fail((other == t.Id ? "twice in " : other + " and ") + t.Id + ": " + a.Key);
                        owner[a.Key] = t.Id;
                    }
            }
        }

        /// <summary>Independent of SafetyGuard: looks at what the catalogue really writes.</summary>
        private static void NothingProtected()
        {
            var bad = new Regex(@"defender|smartscreen|enablelua|consentprompt|firewall|deviceguard|hypervisorenforced|\\lsa|bitlocker|featuresettingsoverride|image file execution|mitigation|secureboot|noautoupdate|dell|supportassist|alienware|wuauserv|usosvc|bits\b|waasmedic|windefend|wscsvc|securityhealth|mpssvc|executionpolicy|scriptblocklogging|disableautoupdate", RegexOptions.IgnoreCase);
            Each((pc, t, c) =>
            {
                Check.True(pc.Engine.Apply(t, c).Ok, t.Id);
                foreach (var line in pc.Journal)
                {
                    Check.True(!bad.IsMatch(line), t.Id + " writes " + line);
                    if (line.IndexOf("WindowsUpdate", StringComparison.OrdinalIgnoreCase) >= 0)
                        Check.True(Regex.IsMatch(line, @"Pause|ExcludeWUDrivers|RestartNotifications|WindowsStore\\WindowsUpdate"), t.Id + " update setting " + line);
                }
            });
        }

        private static void RoundTrip()
        {
            Each((pc, t, c) =>
            {
                string before = pc.Dump();
                Check.True(!pc.Engine.CanUndo(t), t.Id + " can undo too early");
                var r = pc.Engine.Apply(t, c);
                Check.True(r.Ok, t.Id + " " + r.Error);
                Check.Same(TweakState.Applied, pc.Engine.GetState(t), t.Id + " on " + pc.Sys.Os.Build + " after apply");
                Check.True(pc.Engine.CanUndo(t), t.Id + " cannot undo");
                r = pc.Engine.Undo(t.Id);
                Check.True(r.Ok, t.Id + " undo " + r.Error);
                string after = pc.Dump();
                Check.True(before == after, t.Id + " on " + pc.Sys.Os.Build + " not restored. " + FakePc.FirstDifference(before, after));
                Check.True(!pc.Engine.CanUndo(t), t.Id + " record left behind");
            });
        }

        private static void OddOldValues()
        {
            var odd = new[] { "D:77", "S:something else", "B:AABB", "Q:9", "M:YQ==,Yg==", "E:%TEMP%" };
            int i = 0;
            Each((pc, t, c) =>
            {
                foreach (var a in t.Build(pc.Sys, c).OfType<RegAtom>())
                    if (pc.Sys.Reg.GetValue(a.Hive, a.P2, a.P3) == null) pc.Raw.SetValue(a.Hive, a.P2, a.P3, RegData.Decode(odd[i++ % odd.Length]));
                if (t.Build(pc.Sys, c).Count == 0) return;
                string before = pc.Dump();
                var r = pc.Engine.Apply(t, c);
                Check.True(r.Ok, t.Id + " " + r.Error);
                Check.True(pc.Engine.Undo(t.Id).Ok, t.Id + " undo");
                Check.True(before == pc.Dump(), t.Id + " " + FakePc.FirstDifference(before, pc.Dump()));
            });
        }

        private static void ApplyTwice()
        {
            Each((pc, t, c) =>
            {
                string before = pc.Dump();
                Check.True(pc.Engine.Apply(t, c).Ok, t.Id);
                pc.Now = pc.Now.AddDays(2);
                Check.True(pc.Engine.Apply(t, (c + 1) % Choices(t)).Ok, t.Id + " second");
                Check.True(pc.Engine.Undo(t.Id).Ok, t.Id + " undo");
                Check.True(before == pc.Dump(), t.Id + " " + FakePc.FirstDifference(before, pc.Dump()));
            });
        }

        private static void AllTogether()
        {
            foreach (int b in Builds)
                for (int seed = 0; seed < 4; seed++)
                {
                    var pc = new FakePc(b);
                    string exact = pc.Dump(), values = pc.Dump(false);
                    var rnd = new Random(seed);
                    var list = Tweaks.All.Where(t => t.FitsOs(pc.Sys.Os)).OrderBy(_ => rnd.Next()).OrderBy(t => t.Id == "power.plan" ? 0 : 1) /* the others write to the active plan */.Where(t => pc.Engine.Apply(t, t.DefaultChoice).Ok).ToList();
                    Check.True(list.Count > 100, "applied only " + list.Count);
                    foreach (var t in list) Check.Same(TweakState.Applied, pc.Engine.GetState(t), t.Id + " with everything on");
                    var order = seed == 0 ? Enumerable.Reverse(list).ToList() : list.OrderBy(_ => rnd.Next()).ToList();
                    foreach (var t in order) Check.True(pc.Engine.Undo(t.Id).Ok, t.Id);
                    Check.True(values == pc.Dump(false), b + " values: " + FakePc.FirstDifference(values, pc.Dump(false)));
                    if (seed == 0) Check.True(exact == pc.Dump(), b + " keys: " + FakePc.FirstDifference(exact, pc.Dump()));
                }
        }

        private static void Rollback()
        {
            int tried = 0;
            Each((pc, t, c) =>
            {
                int writes = t.Build(pc.Sys, c).Count(a => a is RegAtom);
                for (int at = 1; at <= Math.Min(writes, 4); at++)
                {
                    var p = new FakePc(pc.Sys.Os.Build, pc.Sys.Os.EditionId);
                    p.Sys.Reg = new FlakyRegistry(p.Sys.Reg) { FailAt = at };
                    string before = p.Dump();
                    if (p.Engine.Apply(t, c).Ok) continue; // fewer writes than expected
                    tried++;
                    Check.True(before == p.Dump(), t.Id + " write " + at + ": " + FakePc.FirstDifference(before, p.Dump()));
                    Check.True(!p.Engine.CanUndo(t), t.Id + " record left behind");
                }
            });
            Check.True(tried > 100, "only " + tried + " failures simulated");
        }

        private static void Unsupported()
        {
            foreach (var t in Tweaks.All)
                foreach (int b in new[] { 19045, 26100 }.Where(b => b < t.MinBuild || b > t.MaxBuild))
                {
                    var pc = new FakePc(b);
                    Check.Same(TweakState.Unsupported, pc.Engine.GetState(t), t.Id);
                    Check.True(!pc.Engine.Apply(t, t.DefaultChoice).Ok && pc.Journal.Count == 0, t.Id + " was applied on " + b);
                }
        }

        private static void UndoWithoutRecord()
        {
            var pc = new FakePc(19045);
            Check.True(!pc.Engine.Undo("perf.menudelay").Ok, "undo should fail");
            Check.Same(0, pc.Journal.Count, "writes");
        }

        private static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "xyron-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        private static void BackupPersists()
        {
            string dir = TempDir();
            try
            {
                string file = Path.Combine(dir, "backup.json");
                foreach (var t in Tweaks.All.Where(x => x.FitsOs(new OsInfo { Build = 19045 })))
                {
                    var pc = new FakePc(19045, "Professional", file);
                    string before = pc.Dump();
                    if (!pc.Engine.Apply(t, t.DefaultChoice).Ok) continue;
                    var second = new Engine(pc.Sys, new BackupStore(file)); // the app was closed and opened again
                    Check.True(second.CanUndo(t), t.Id + " lost");
                    Check.Same(TweakState.Applied, second.GetState(t), t.Id);
                    Check.True(second.Undo(t.Id).Ok, t.Id);
                    Check.True(before == pc.Dump(), t.Id + " " + FakePc.FirstDifference(before, pc.Dump()));
                }
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void BackupCorrupt()
        {
            string dir = TempDir();
            try
            {
                foreach (var bad in new[] { "", "{", "[]", "{\"version\":9}", "null" })
                {
                    string file = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".json");
                    File.WriteAllText(file, bad);
                    var s = new BackupStore(file);
                    Check.True(s.CorruptCopy != null && File.ReadAllText(s.CorruptCopy) == bad, "copy of <" + bad + ">");
                    Check.True(!s.All.Any(), "records");
                }
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void Guard()
        {
            var pc = new FakePc(19045);
            var keys = new[]
            {
                @"SOFTWARE\Policies\Microsoft\Windows Defender|DisableAntiSpyware", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System|EnableLUA",
                @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU|NoAutoUpdate", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate|WUServer",
                @"SYSTEM\CurrentControlSet\Services\WinDefend|Start", @"SYSTEM\CurrentControlSet\Services\DellTechHub|Start", @"SYSTEM\CurrentControlSet\Control\DeviceGuard|EnableVirtualizationBasedSecurity",
                @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|FeatureSettingsOverride", @"SYSTEM\CurrentControlSet\Control\Lsa|RunAsPPL",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer|SmartScreenEnabled", @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile|EnableFirewall",
                @"SOFTWARE\Dell\X|Y", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\a.exe|Debugger"
            };
            foreach (var k in keys)
            {
                var p = k.Split('|');
                Check.Throws<SafetyException>(() => pc.Sys.Reg.SetValue(Hive.HKLM, p[0], p[1], RegData.Dword(1)), k);
                Check.Throws<SafetyException>(() => pc.Sys.Reg.DeleteValue(Hive.HKLM, p[0], p[1]), k);
            }
            pc.Raw.SetValue(Hive.HKLM, @"SOFTWARE\Policies\Microsoft\Windows Defender", "x", RegData.Dword(1));
            Check.Throws<SafetyException>(() => pc.Sys.Reg.DeleteTree(Hive.HKLM, @"SOFTWARE\Policies\Microsoft\Windows Defender"), "tree");
            Check.Throws<SafetyException>(() => pc.Sys.Reg.DeleteTree(Hive.HKLM, @"SOFTWARE\Policies"), "top level tree");
            foreach (var s in new[] { "WinDefend", "wuauserv", "DellTechHub", "SupportAssistAgent", "mpssvc", "BITS", "UsoSvc" })
            {
                Check.Throws<SafetyException>(() => pc.Sys.Services.Configure(s, 4, false), s);
                Check.Throws<SafetyException>(() => pc.Sys.Services.Stop(s), s);
                Check.True(!SafetyGuard.AllowedServices.Contains(s), s + " is on the safe list");
            }
        }

        private static void Pause()
        {
            var t = Tweaks.All.Single(x => x.Category == Category.Updates && x.Choices != null);
            var pc = new FakePc(19045);
            string before = pc.Dump();
            const string key = @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
            for (int c = 0; c < t.Choices.Length; c++)
            {
                Check.True(pc.Engine.Apply(t, c).Ok, "pause");
                DateTime end;
                Check.True(Dynamic.TryIso(pc.Sys.Reg.Text(Hive.HKLM, key, "PauseUpdatesExpiryTime"), out end), "date format");
                double days = (end - pc.Now).TotalDays;
                Check.True(days >= 7 && days <= 35, "pause of " + days + " days is not temporary");
            }
            Check.Same(TweakState.Applied, pc.Engine.GetState(t), "paused");
            pc.Now = pc.Now.AddDays(36);
            Check.Same(TweakState.NotApplied, pc.Engine.GetState(t), "pause must expire");
            Check.True(pc.Engine.Undo(t.Id).Ok, "undo");
            Check.True(before == pc.Dump(), "restored");
        }

        private static void MouseCurve()
        {
            string x, y;
            Dynamic.LinearCurve(1, out x, out y);
            Check.Same("0000000000000000C0CC0C0000000000809919000000000040662600000000000033330000000000", x, "X");
            Check.Same("0000000000000000000038000000000000007000000000000000A800000000000000E00000000000", y, "Y");
            foreach (var s in new[] { 1.25, 1.5, 1.75, 2, 2.25, 2.5, 3, 3.5 }) { Dynamic.LinearCurve(s, out x, out y); Check.Same(80, x.Length, "length at " + s); }
        }

        private static void Scancodes()
        {
            Check.Same("00000000000000000300000000005BE000005CE000000000", Dynamic.MergeScancodes(null, 0xE05B, 0xE05C), "empty");
            Check.Same("0000000000000000040000003A00460000005BE000005CE000000000", Dynamic.MergeScancodes(Hex.From("0000000000000000020000003A00460000000000"), 0xE05B, 0xE05C), "merge");
            Check.True(Dynamic.MergeScancodes(new byte[] { 1, 2 }, 0xE05B) == null, "damaged map is left alone");
        }

        private static void Tokens()
        {
            var pc = new FakePc(22631);
            var a = new TokenAtom { Hive = Hive.HKCU, P2 = @"Software\Microsoft\DirectX\UserGpuPreferences", P3 = "DirectXUserGlobalSettings|SwapEffectUpgradeEnable", Target = "1" };
            a.Write(pc.Sys, "1");
            Check.Same("VRROptimizeEnable=0;Other=5;SwapEffectUpgradeEnable=1;", pc.Sys.Reg.Text(Hive.HKCU, a.P2, "DirectXUserGlobalSettings"), "add");
            a.Write(pc.Sys, Atom.Absent);
            Check.Same("VRROptimizeEnable=0;Other=5;", pc.Sys.Reg.Text(Hive.HKCU, a.P2, "DirectXUserGlobalSettings"), "remove");
        }

        private static string Put(string dir, string rel, int ageHours, int size = 10)
        {
            string f = Path.Combine(dir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllBytes(f, new byte[size]);
            var when = DateTime.UtcNow.AddHours(-ageHours);
            File.SetCreationTimeUtc(f, when);
            File.SetLastWriteTimeUtc(f, when);
            return f;
        }

        private static void Cleaning()
        {
            string dir = TempDir();
            try
            {
                string profile = Path.Combine(dir, "user"), win = Path.Combine(dir, "win"), pd = Path.Combine(dir, "pd");
                string old = Put(profile, @"AppData\Local\Temp\a\old.tmp", 48, 100), fresh = Put(profile, @"AppData\Local\Temp\new.tmp", 1), outside = Put(profile, @"Documents\keep.txt", 999);
                string locked = Put(profile, @"AppData\Local\Temp\locked.tmp", 48), dump = Put(win, "MEMORY.DMP", 48), sys = Put(win, "explorer.exe", 999);
                string login = Put(profile, @"AppData\Local\Google\Chrome\User Data\Default\Login Data", 999), cache = Put(profile, @"AppData\Local\Google\Chrome\User Data\Default\Cache\f1", 0);
                string link = Path.Combine(profile, @"AppData\Local\Temp\link");
                bool linked = Proc.Run(Proc.System32("cmd.exe"), "/c mklink /J \"" + link + "\" \"" + Path.GetDirectoryName(outside) + "\"", 10000).ExitCode == 0;
                Check.True(linked, "junction for the test");
                bool chrome = false;
                var c = new Cleaner(profile, win, pd, new RealDeleter(), n => n == "chrome" && chrome, () => DateTime.UtcNow);
                Func<string, CleanTarget> target = id => c.Targets.Single(t => t.Id == id);

                using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Check.Same(2, c.Scan(target("usertemp")).Files, "scan");
                    var r = c.Clean(target("usertemp"));
                    Check.True(r.Files == 1 && r.Bytes == 100 && r.Skipped == 1, "clean result " + r.Files + " " + r.Bytes + " " + r.Skipped);
                }
                Check.True(!File.Exists(old) && File.Exists(fresh) && File.Exists(locked) && File.Exists(outside), "right files");
                c.Clean(target("crash"));
                Check.True(!File.Exists(dump) && File.Exists(sys), "windows folder");
                chrome = true;
                Check.Same("chrome", c.Clean(target("chrome")).Blocked, "running browser");
                Check.True(File.Exists(cache), "cache while running");
                chrome = false;
                c.Clean(target("chrome"));
                Check.True(!File.Exists(cache) && File.Exists(login), "browser data");
                Directory.Delete(link); // removes only the junction
                foreach (var bad in new[] { profile, Path.Combine(profile, "Documents"), win, dir, Path.GetPathRoot(dir), Path.Combine(profile, @"AppData\Local"), Path.Combine(profile, @"AppData\Local\Temp\..\..\..\Documents") })
                    Check.True(!c.IsSafeRoot(new CleanRoot { Path = bad }), "unsafe root accepted: " + bad);
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>A program replaces the folder by a junction after the scan. Files behind it must survive.</summary>
        private static void LinkAttack()
        {
            string dir = TempDir();
            try
            {
                string victim = Put(dir, @"system\a.dll", 48), normal = Put(dir, @"Temp\b\readonly.tmp", 48);
                File.SetAttributes(normal, FileAttributes.ReadOnly);
                string link = Path.Combine(dir, @"Temp\sub");
                Check.True(Proc.Run(Proc.System32("cmd.exe"), "/c mklink /J \"" + link + "\" \"" + Path.Combine(dir, "system") + "\"", 10000).ExitCode == 0, "junction for the test");
                var d = new RealDeleter();
                Check.Throws<IOException>(() => d.File(Path.Combine(link, "a.dll")), "file behind a link");
                Check.Throws<IOException>(() => d.EmptyDir(link), "the link itself");
                Check.Throws<IOException>(() => d.EmptyDir(Path.Combine(dir, "Temp")), "folder with content");
                Check.Throws<IOException>(() => d.File(Path.Combine(dir, "Temp")), "folder as a file");
                Check.True(File.Exists(victim), "file behind the link was deleted");
                d.File(normal);
                d.EmptyDir(Path.GetDirectoryName(normal));
                Check.True(!Directory.Exists(Path.GetDirectoryName(normal)), "normal delete");
                Directory.Delete(link);
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void BackupFallback()
        {
            string dir = TempDir();
            try
            {
                string file = Path.Combine(dir, "b.json");
                var pc = new FakePc(19045, "Professional", file);
                var two = Tweaks.All.Where(t => t.Id == "perf.menudelay" || t.Id == "perf.maps").ToList();
                foreach (var t in two) Check.True(pc.Engine.Apply(t, 0).Ok, t.Id);
                File.WriteAllText(file, "{ damaged");
                var s = new BackupStore(file);
                Check.True(s.Recovered && s.Get(two[0].Id) != null, "first record is back");
                Check.True(new BackupStore(file).CorruptCopy == null, "file is healthy again");
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void CleaningDryRun()
        {
            string dir = TempDir();
            try
            {
                string f = Put(dir, @"AppData\Local\Temp\a.tmp", 48);
                var log = new List<string>();
                var c = new Cleaner(dir, Path.Combine(dir, "w"), Path.Combine(dir, "p"), new JournalDeleter(log.Add), n => false, () => DateTime.UtcNow);
                Check.Same(1, c.Clean(c.Targets.Single(t => t.Id == "usertemp")).Files, "counted");
                Check.True(File.Exists(f) && log.Count == 1, "file must stay");
            }
            finally { Directory.Delete(dir, true); }
        }

        private sealed class FakeTasks : ITasks
        {
            public readonly List<StartupTask> L = new List<StartupTask>();
            public List<StartupTask> LogonTasks() { return L.Select(t => new StartupTask { Path = t.Path, Name = t.Name, Command = t.Command, Enabled = t.Enabled }).ToList(); }
            public void SetEnabled(string path, bool on) { L.Single(t => t.Path == path).Enabled = on; }
        }

        private static StartupManager StartupPc(out FakePc pc, out FakeTasks tasks)
        {
            pc = new FakePc(19045);
            tasks = new FakeTasks();
            const string run = @"Software\Microsoft\Windows\CurrentVersion\Run";
            pc.Raw.SetValue(Hive.HKCU, run, "Steam", RegData.Str("\"C:\\Steam\\steam.exe\" -silent"));
            pc.Raw.SetValue(Hive.HKLM, run, "SecurityHealth", RegData.Expand(@"%windir%\system32\SecurityHealthSystray.exe"));
            pc.Raw.SetValue(Hive.HKLM, run, "Tool", RegData.Str(@"C:\Program Files\DELL\tool.exe"));
            tasks.L.Add(new StartupTask { Path = @"\Updater", Name = "Updater", Command = "u.exe", Enabled = true });
            tasks.L.Add(new StartupTask { Path = @"\Dell SupportAssistAgent AutoUpdate", Name = "Dell SupportAssistAgent AutoUpdate", Command = "x", Enabled = true });
            return new StartupManager(pc.Sys, tasks, null, null);
        }

        private static void StartupToggle()
        {
            FakePc pc; FakeTasks tasks;
            var m = StartupPc(out pc, out tasks);
            var steam = m.List().Single(i => i.Name == "Steam");
            Check.True(steam.Enabled, "on at first");
            m.SetEnabled(steam, false);
            Check.True(!m.List().Single(i => i.Name == "Steam").Enabled, "off");
            Check.Same("\"C:\\Steam\\steam.exe\" -silent", pc.Sys.Reg.Text(Hive.HKCU, @"Software\Microsoft\Windows\CurrentVersion\Run", "Steam"), "Run entry is kept");
            m.SetEnabled(steam, true);
            Check.True(m.List().Single(i => i.Name == "Steam").Enabled, "on again");
            m.SetEnabled(m.List().Single(i => i.Name == "Updater"), false);
            Check.True(!tasks.L[0].Enabled, "task off");
            Check.Same(@"C:\a b\c.exe", StartupManager.ExePath("\"C:\\a b\\c.exe\" /x"), "quoted path");
            Check.Same(@"C:\a b\c.exe", StartupManager.ExePath(@"C:\a b\c.exe /x"), "path with a space");
        }

        private static void StartupProtected()
        {
            FakePc pc; FakeTasks tasks;
            var m = StartupPc(out pc, out tasks);
            pc.Raw.SetValue(Hive.HKLM, @"Software\Microsoft\Windows\CurrentVersion\Run", "Platinum", RegData.Str("\"C:\\Program Files\\Trend Micro\\Titanium\\x.exe\" 1"));
            Check.True(!SafetyGuard.IsProtectedItem("Presets", "Reset tool", "Javgo"), "ordinary names");
            foreach (var n in new[] { "SecurityHealth", "Tool", "Dell SupportAssistAgent AutoUpdate", "Platinum" })
            {
                var i = m.List().Single(x => x.Name == n);
                Check.True(i.Protected, n);
                Check.Throws<SafetyException>(() => m.SetEnabled(i, false), n);
            }
        }

        private static void Apps()
        {
            const string json = "[{\"n\":\"Microsoft.BingNews\",\"f\":\"Microsoft.BingNews_1_x64__8wekyb3d8bbwe\",\"y\":\"Microsoft.BingNews_8wekyb3d8bbwe\",\"v\":\"1\",\"r\":false,\"w\":false,\"s\":\"Store\"},"
                + "{\"n\":\"Microsoft.WindowsStore\",\"f\":\"Microsoft.WindowsStore_1\",\"y\":\"a\",\"v\":\"1\",\"r\":false,\"w\":false,\"s\":\"Store\"},"
                + "{\"n\":\"Microsoft.VCLibs.140.00\",\"f\":\"x\",\"y\":\"a\",\"v\":\"1\",\"r\":false,\"w\":true,\"s\":\"Store\"},"
                + "{\"n\":\"Some.Shell\",\"f\":\"x\",\"y\":\"a\",\"v\":\"1\",\"r\":false,\"w\":false,\"s\":\"System\"},"
                + "{\"n\":\"Microsoft.Windows.Photos\",\"f\":\"x\",\"y\":\"a\",\"v\":\"1\",\"r\":false,\"w\":false,\"s\":\"Store\"}]";
            var l = AppsManager.Parse(json);
            Check.Same(4, l.Count, "frameworks are hidden");
            Check.True(l.Single(a => a.Publisher == "Microsoft.BingNews").Suggested, "suggested");
            Check.True(l.Single(a => a.Publisher == "Microsoft.WindowsStore").Protected && l.Single(a => a.Publisher == "Some.Shell").Protected, "locked");
            Check.True(!l.Single(a => a.Publisher == "Microsoft.Windows.Photos").Protected, "photos can be removed");
            Check.Same(0, AppsManager.Parse("[]").Count, "empty");
            foreach (var n in new[] { "Microsoft.SecHealthUI", "Microsoft.DesktopAppInstaller", "DellInc.DellSupportAssistforPCs", "Microsoft.HEIFImageExtension", "NVIDIACorp.NVIDIAControlPanel" })
                Check.True(AppsManager.IsLocked(n, false, false, "Store"), n);

            string exe, args;
            Check.True(AppsManager.SplitCommand("MsiExec.exe /I{ABC}", out exe, out args), "msi");
            Check.True(exe.EndsWith(@"\msiexec.exe", StringComparison.OrdinalIgnoreCase) && args == "/X{ABC}", "msi " + exe + " " + args);
            Check.True(AppsManager.SplitCommand("\"C:\\Program Files\\A\\unins000.exe\" /x", out exe, out args), "quoted");
            Check.True(exe == @"C:\Program Files\A\unins000.exe" && args == "/x", "quoted " + exe + "|" + args);
            Check.True(!AppsManager.SplitCommand("unins.exe", out exe, out args), "relative path is refused");

            var pc = new FakePc(19045);
            const string k = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\";
            foreach (var n in new[] { "Game", "Dell SupportAssist" }) { pc.Raw.SetValue(Hive.HKLM, k + n, "DisplayName", RegData.Str(n)); pc.Raw.SetValue(Hive.HKLM, k + n, "UninstallString", RegData.Str("x")); }
            var m = new AppsManager(pc.Sys, null);
            Check.Same(2, m.Desktop().Count, "desktop apps");
            var dell = m.Desktop().Single(a => a.Name.StartsWith("Dell"));
            Check.True(dell.Protected, "Dell is locked");
            Check.Throws<SafetyException>(() => m.Uninstall(dell), "Dell uninstall");
        }

        private static void RemovableFiles()
        {
            foreach (var p in new[] { @"C:\Users\a\Downloads\x.zip", @"D:\Film\a.mkv", @"C:\Users\a\Desktop\eski\b.iso" }) Check.True(UserFiles.IsRemovable(p), p);
            foreach (var p in new[] { null, "", @"C:\pagefile.sys", @"C:\Windows\a.log", @"c:\WINDOWS\Temp\a.zip", @"C:\Program Files\x\a.zip", @"C:\Program Files (x86)\Steam\a.zip", @"C:\ProgramData\x\a.zip", @"C:\Users\a\AppData\Local\x.zip",
                @"D:\SteamLibrary\steamapps\common\g\a.pak", @"D:\$RECYCLE.BIN\S-1\a.zip", @"\\server\share\a.zip", @"C:\Users\a\..\..\Windows\a.zip", @"C:/Users/a/x.zip", @"D:\x\driver.sys", @"D:\x\a.dll", @"C:\Users\a\\x.zip" }) Check.True(!UserFiles.IsRemovable(p), "allowed: " + p);
        }

        private static void DuplicateFiles()
        {
            var g = new DuplicateGroup();
            Check.Same(0, g.Paths.Count, "empty group");
            string dir = TempDir();
            try
            {
                // The temp folder is below AppData, so Find must leave everything out; the comparison itself works anywhere.
                string a = Path.Combine(dir, "a.bin"), b = Path.Combine(dir, "b.bin"), c = Path.Combine(dir, "c.bin");
                var data = Enumerable.Range(0, 100000).Select(i => (byte)i).ToArray();
                File.WriteAllBytes(a, data);
                File.WriteAllBytes(b, data);
                data[99999]++;
                File.WriteAllBytes(c, data);
                Check.True(Duplicates.AreSame(a, b), "equal files");
                Check.True(!Duplicates.AreSame(a, c), "last byte differs");
                Check.True(!Duplicates.AreSame(a, a), "a file is not its own copy");
                Check.True(!Duplicates.AreSame(a, a + "x"), "missing file");
                Check.Same(0, Duplicates.Find(dir, 1, 0, 10, () => false).Count, "program folders are left out");
                Check.Same(3, LargeFiles.Find(dir, 1, 0, 10, () => false).Count, "large files");
                Check.Same(0, LargeFiles.Find(dir, 1, 1, 10, () => false).Count, "type filter");
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void RecycleDryRun()
        {
            var pc = new FakePc(19045);
            pc.Sys.DryRun = true;
            Check.Throws<SafetyException>(() => new Recycler(pc.Sys).Move(@"C:\Windows\win.ini"), "system file");
            Check.Throws<FileNotFoundException>(() => new Recycler(pc.Sys).Move(@"C:\Users\nobody-here\x.zip"), "missing file");
        }

        private static void RunningLocked()
        {
            const string win = @"C:\Windows\";
            Check.True(BackgroundApps.IsUserProgram("discord", @"C:\Users\a\AppData\Local\Discord\Discord.exe", win), "ordinary program");
            foreach (var n in new[] { "explorer", "svchost", "lsass", "csrss", "dwm", "antigravity" }) Check.True(!BackgroundApps.IsUserProgram(n, @"C:\x\" + n + ".exe", win), n);
            Check.True(!BackgroundApps.IsUserProgram("language_server", @"C:\Users\a\AppData\Local\Programs\antigravity\resources\bin\language_server.exe", win), "Antigravity helper");
            Check.True(!BackgroundApps.IsUserProgram("notepad", @"C:\WINDOWS\system32\notepad.exe", win) && !BackgroundApps.IsUserProgram("x", null, win), "Windows folder and unknown path");
            var pc = new FakePc(19045);
            pc.Sys.DryRun = true;
            foreach (var a in new[] { new RunningApp { Name = "SupportAssist", ProcessName = "SupportAssist", Path = @"C:\Program Files\Dell\x.exe" }, new RunningApp { Name = "Shield", ProcessName = "ui", Path = @"C:\Program Files\Trend Micro\ui.exe" }, new RunningApp { Name = "x", ProcessName = "lsass", Path = @"C:\x\lsass.exe" } })
                Check.Throws<SafetyException>(() => new BackgroundApps(pc.Sys).Close(a, true), a.Name);
        }

        private static void PopupSwitch()
        {
            const string key = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\";
            var pc = new FakePc(19045);
            foreach (var id in new[] { "Chrome", "Microsoft.Explorer.Notification.{1E0EFD59-53F4-B99B-99D1-34C241D8260B}", "Windows.SystemToast.SecurityAndMaintenance", "DellInc.DellSupportAssistforPCs_x!App" }) pc.Raw.SetValue(Hive.HKCU, key + id, "LastNotificationAddedTime", RegData.Dword(1));
            pc.Raw.SetValue(Hive.HKCU, key + "C:/Users/a/Start Menu", "Enabled", RegData.Dword(1));
            var m = new NotificationManager(pc.Sys);
            var l = m.List();
            Check.Same(3, l.Count, "folders without messages are hidden");
            var c = l.Single(i => i.Id == "Chrome");
            Check.True(c.Enabled && !c.Protected, "on by default");
            m.SetEnabled(c, false);
            Check.True(!m.List().Single(i => i.Id == "Chrome").Enabled, "off");
            m.SetEnabled(c, true);
            Check.True(m.List().Single(i => i.Id == "Chrome").Enabled, "on again");
            foreach (var p in l.Where(i => i.Id != "Chrome")) { Check.True(p.Protected, p.Id); Check.Throws<SafetyException>(() => m.SetEnabled(p, false), p.Id); }
            Check.Same("WhatsAppDesktop", NotificationManager.NameOf("5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App"), "package name");
            Check.Same("Discord", NotificationManager.NameOf("com.squirrel.Discord.Discord"), "installer prefix");
            Check.Same("LL", NotificationManager.NameOf("C:/Games/LL.exe"), "file name");
        }

        private static void HealthLimits()
        {
            var now = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);
            Func<HealthFacts> good = () => new HealthFacts { AntivirusOn = true, AntivirusCurrent = true, FirewallOn = true, LastUpdateUtc = now.AddDays(-5), RestoreOn = true, BadDisks = 0, DeviceErrors = 0, Battery = 0.9, MemoryShare = 0.5 };
            Check.True(Health.Evaluate(good(), now).All(i => i.Level == HealthLevel.Good && i.Go == null), "healthy PC");
            Action<string, HealthLevel, Action<HealthFacts>> t = (id, level, change) => { var f = good(); change(f); Check.Same(level, Health.Evaluate(f, now).Single(i => i.Id == id).Level, id); };
            t("av", HealthLevel.Problem, f => f.AntivirusOn = false);
            t("av", HealthLevel.Look, f => f.AntivirusCurrent = false);
            t("fw", HealthLevel.Unknown, f => f.FirewallOn = null);
            t("update", HealthLevel.Look, f => f.LastUpdateUtc = now.AddDays(-46));
            t("update", HealthLevel.Unknown, f => f.LastUpdateUtc = null);
            t("paused", HealthLevel.Look, f => f.PausedUntilUtc = now.AddDays(3));
            t("space", HealthLevel.Look, f => f.Drives.Add(new DriveRow { Name = "C:", Total = 100, Free = 8 }));
            t("space", HealthLevel.Problem, f => f.Drives.Add(new DriveRow { Name = "C:", Total = 100, Free = 1 }));
            t("disk", HealthLevel.Problem, f => f.BadDisks = 1);
            t("battery", HealthLevel.Problem, f => f.Battery = 0.4);
            t("temp", HealthLevel.Look, f => f.TempBytes = 2L << 30);
            Check.True(Health.IsOn(0x61000) && !Health.IsOn(0x60000) && Health.IsCurrent(0x61000) && !Health.IsCurrent(0x61010), "Security Center state");
        }

        private static void ScanArguments()
        {
            Check.Same("-Scan -ScanType 1", VirusScan.Arguments(false, null), "quick");
            Check.Same("-Scan -ScanType 2", VirusScan.Arguments(true, null), "full");
            Check.Same("-Scan -ScanType 3 -File \"D:\\\\\"", VirusScan.Arguments(false, @"D:\"), "drive");
            Check.Throws<ArgumentException>(() => VirusScan.Arguments(false, "C:\\a\" -x"), "quote");
        }

        private static void ToolLinks()
        {
            var official = new[]
            {
                "cpuid.com", "techpowerup.com", "hwinfo.com", "mersenne.org", "geeks3d.com", "nvidia.com", "microsoft.com", "testufo.com", "hardwaretester.com", "waveform.com", "pcpartpicker.com", "amd.com", "intel.com", "dell.com",
                "wagnardsoft.com", "github.com", "monitortests.com", "steampowered.com", "epicgames.com", "ea.com", "ubisoft.com", "battle.net", "rockstargames.com", "gog.com", "playvalorant.com", "leagueoflegends.com", "escapefromtarkov.com",
                "roblox.com", "discord.com", "spotify.com", "obsproject.com", "google.com", "mozilla.org", "brave.com", "7-zip.org", "notepad-plus-plus.org", "potplayer.tv", "logi.com", "msi.com", "igorslab.de"
            };
            var items = Tools.All().SelectMany(g => g.Items).ToList();
            Check.Same(items.Count, items.Select(i => i.Id).Distinct().Count(), "unique ids");
            foreach (var i in items)
            {
                foreach (var s in i.Title.All.Concat(i.What.All)) Check.True(!string.IsNullOrWhiteSpace(s), i.Id + " text");
                if (i.Kind != ToolKind.Web) continue;
                var u = new Uri(i.Target);
                Check.Same("https", u.Scheme, i.Id);
                Check.True(official.Any(d => u.Host == d || u.Host.EndsWith("." + d)), i.Id + " unknown site " + u.Host);
                Check.True(i.Target.IndexOf("fr33thy", StringComparison.OrdinalIgnoreCase) < 0, i.Id + " mirror");
                if (u.Host == "github.com") Check.True(u.AbsolutePath.StartsWith("/Orbmu2k/"), i.Id + " repository");
            }
        }

        private static void AnswerFile()
        {
            string xml = Unattend.Build("Ahmet Ç", "tr-TR", "tr-TR", "041f:0000041f", "Turkey Standard Time");
            var d = XDocument.Parse(xml);
            Check.True(d.Descendants().Any(e => e.Name.LocalName == "Name" && e.Value == "Ahmet Ç"), "user");
            Check.True(!Regex.IsMatch(xml, "Bypass|DiskConfiguration|WillWipeDisk|LabConfig|ProtectYourPC>3", RegexOptions.IgnoreCase), "bypass or disk part");
            foreach (var bad in new[] { "", " a", "a\"b", "a&b", "Administrator", new string('x', 21), "a%b", "a.", null }) Check.True(!Unattend.IsValidUser(bad), "accepted <" + bad + ">");
            Check.Throws<ArgumentException>(() => Unattend.Build("a\" /add", "en-US", "en-US", "0409:00000409", "UTC"), "injection");
        }

        private static void CoreMasks()
        {
            // 2 performance cores with 2 threads each, 2 efficiency cores
            var cores = new List<Xyron.Modules.Core> { new Xyron.Modules.Core { Mask = 3, Efficiency = 1 }, new Xyron.Modules.Core { Mask = 12, Efficiency = 1 }, new Xyron.Modules.Core { Mask = 16 }, new Xyron.Modules.Core { Mask = 32 } };
            Check.Same(63UL, CpuTopology.Mask(cores, 0), "all");
            Check.Same(1UL + 4 + 16 + 32, CpuTopology.Mask(cores, 1), "one thread per core");
            Check.Same(60UL, CpuTopology.Mask(cores, 2), "without the first core");
            Check.Same(15UL, CpuTopology.Mask(cores, 3), "performance cores");
            var real = CpuTopology.Read();
            Check.True(real.Count > 0 && real.Count <= Environment.ProcessorCount, "cores of this PC: " + real.Count);
            Check.True(!ProcessTuner.IsAllowed("lsass") && !ProcessTuner.IsAllowed("Explorer") && !ProcessTuner.IsAllowed("DellTechHub") && ProcessTuner.IsAllowed("cs2"), "process list");
        }

        /// <summary>A key that is there twice stops the app at start, and the compiler does not notice it.</summary>
        private static void InterfaceTexts()
        {
            string text = File.ReadAllText(Path.Combine(_root, @"src\UI\Loc.cs"));
            const string part = @"""((?:[^""\\]|\\.)+)""";
            var keys = Regex.Matches(text, @"\{ ""([\w.]+)"", new Tri\(").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Check.True(keys.Count > 300, "texts found: " + keys.Count);
            Check.True(keys.Distinct().Count() == keys.Count, "twice: " + string.Join(", ", keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key)));
            int full = Regex.Matches(text, @"\{ ""[\w.]+"", new Tri\(" + part + ", " + part + ", " + part + @"\) \}").Count;
            Check.True(full == keys.Count, "texts in three languages: " + full + " of " + keys.Count);
            foreach (string file in Directory.GetFiles(Path.Combine(_root, @"src\UI"), "*.xaml"))
                foreach (Match m in Regex.Matches(File.ReadAllText(file), @"\{Binding \[([\w.]+)\]"))
                    Check.True(keys.Contains(m.Groups[1].Value), "missing text " + m.Groups[1].Value + " in " + Path.GetFileName(file));
        }

        private static void Licence()
        {
            string own = File.ReadAllText(Path.Combine(_root, "LICENSE")), notice = File.ReadAllText(Path.Combine(_root, "NOTICE"));
            Check.True(own.Contains("Apache License") && own.Contains("Version 2.0, January 2004") && own.Contains("END OF TERMS AND CONDITIONS"), "Apache text");
            Check.True(notice.Contains("Copyright 2026 Xyron") && notice.Contains("Copyright (c) FR33THY"), "notice");
            string text = File.ReadAllText(Path.Combine(_root, @"licenses\FR33THY-MIT.txt"));
            Check.True(text.Contains("MIT License") && text.Contains("Copyright (c)") && text.Contains("FR33THY"), "copyright line");
        }

        private static void ThisPc()
        {
            var h = Host.Create(true, 0);
            Check.True(h.Sys.DryRun && h.BackupPath == null, "must be a dry-run");
            int applied = 0;
            foreach (var t in Tweaks.All)
            {
                var before = h.Engine.GetState(t);
                if (before == TweakState.Unknown && !DesktopUser.IsAdmin && t.Build(h.Sys, 0).Any(a => a is MemoryAtom)) { Console.WriteLine("this PC: " + t.Id + " needs administrator rights to be read, not checked"); continue; }
                Check.True(before != TweakState.Unknown, t.Id + " cannot be read on this PC");
                if (before == TweakState.Unsupported) continue;
                var r = h.Engine.Apply(t, t.DefaultChoice);
                Check.True(r.Ok, t.Id + " " + r.Error);
                Check.Same(TweakState.Applied, h.Engine.GetState(t), t.Id);
                Check.True(h.Engine.Undo(t.Id).Ok, t.Id + " undo");
                Check.Same(before, h.Engine.GetState(t), t.Id + " after undo");
                applied++;
            }
            Console.WriteLine("this PC: " + h.Sys.Os.Name + " " + h.Sys.Os.Build + ", " + applied + " of " + Tweaks.All.Count + " tweaks available");
        }
    }
}
