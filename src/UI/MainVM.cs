using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Xyron.Catalog;
using Xyron.Core;
using Xyron.Modules;

namespace Xyron.UI
{
    public sealed partial class MainVM : Notify
    {
        public readonly Host H;
        private readonly Settings _settings;
        private readonly Cleaner _cleaner;
        private readonly StartupManager _startup;
        private readonly AppsManager _apps;
        private readonly LoadMeter _meter = new LoadMeter();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private MachineInfo _info;

        private static Loc L { get { return Loc.I; } }

        public MainVM(Host h, Settings settings)
        {
            H = h;
            _settings = settings;
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            IDeleter deleter = new JournalDeleter(h.Note);
            ITasks tasks = new RealTasks();
#if !PREVIEW
            if (!h.Sys.DryRun) deleter = new RealDeleter(); else
#endif
            tasks = new OverlayTasks(tasks, h.Note);
            _cleaner = new Cleaner(h.Profile, Environment.GetFolderPath(Environment.SpecialFolder.Windows), programData, deleter, IsRunning, () => DateTime.UtcNow);
            _startup = new StartupManager(h.Sys, tasks, Path.Combine(h.Profile, @"AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup"), Path.Combine(programData, @"Microsoft\Windows\Start Menu\Programs\Startup"));
            _apps = new AppsManager(h.Sys, h.OtherUserSid);

            Nav = new List<NavItem> { new NavItem { Key = "status" }, new NavItem { Key = "boost" }, new NavItem { Key = "health" }, new NavItem { Key = "settings", IsHeader = true }, new NavItem { Key = "important" } };
            foreach (Category c in Enum.GetValues(typeof(Category))) Nav.Add(new NavItem { Key = c.ToString(), Category = c });
            Nav.Add(new NavItem { Key = "tools", IsHeader = true });
            foreach (var k in new[] { "clean", "startup", "apps", "popups", "tools" }) Nav.Add(new NavItem { Key = k });
            Nav.Add(new NavItem { Key = "app", IsHeader = true });
            foreach (var k in new[] { "history", "about" }) Nav.Add(new NavItem { Key = k });

            Tweaks = Catalog.Tweaks.All.Select(t => new TweakVM(t, this)).ToList();
            CleanItems = _cleaner.Targets.Select(t => new CleanVM(t, this)).ToList();
            ToolGroups = Tools.All().Select(g => new ToolGroupVM(g, this)).ToList();
            CreateCommands();
            CreateCare();
            CreateTray();
            _nav = Nav[0];
            _timer.Tick += (o, e) => { RaiseLoad(); CheckAutoBoost(); };
        }

        // ---------- navigation and search ----------

        public List<NavItem> Nav { get; private set; }
        private NavItem _nav;
        private string _sub;     // tool page opened from "Tools"
        private string _search = "";

        public NavItem Current
        {
            get { return _nav; }
            set
            {
                if (value == null || value.IsHeader) return;
                _nav = value;
                _sub = null;
                _search = "";
                foreach (var n in new[] { "Current", "Search", "Page", "PageTitle", "Rows", "NoRows", "PageHasMust" }) Raise(n);
                PageOpened();
            }
        }

        public void Go(string key) { var n = Nav.FirstOrDefault(x => x.Key == key && !x.IsHeader); if (n != null) Current = n; }
        private void OpenSub(string page) { _sub = page; Raise("Page"); Raise("PageTitle"); PageOpened(); }

        public string Search
        {
            get { return _search; }
            set
            {
                _search = value ?? "";
                foreach (var n in new[] { "Search", "Page", "PageTitle", "Rows", "NoRows", "PageHasMust" }) Raise(n);
            }
        }

        private bool Searching { get { return _search.Trim().Length > 0; } }
        public string Page { get { return Searching ? "tweaks" : _sub ?? (_nav.Category != null || _nav.Key == "important" ? "tweaks" : _nav.Key); } }

        public string PageTitle
        {
            get
            {
                if (Searching) return L.F("search.results", _search.Trim());
                if (_sub != null) return ToolGroups.SelectMany(g => g.Items).First(i => i.T.Id == _sub).Title;
                return _nav.Title;
            }
        }

        public List<TweakVM> Tweaks { get; private set; }

        public List<TweakVM> Rows
        {
            get
            {
                if (Searching)
                {
                    var words = _search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    return Tweaks.Where(t => t.Hits(words)).ToList();
                }
                if (_nav.Key == "important") return Tweaks.Where(t => t.IsMust).ToList();
                return Tweaks.Where(t => t.T.Category == _nav.Category).ToList();
            }
        }
        public bool NoRows { get { return Page == "tweaks" && Rows.Count == 0; } }
        public bool PageHasMust { get { return Rows.Any(r => r.IsMust); } }

        private void PageOpened()
        {
            switch (Page)
            {
                case "status": _ = LoadInfo(); break;
                case "boost": RaiseLoad(); _ = LoadRunning(); break;
                case "health": _ = LoadHealth(false); break;
                case "popups": _ = LoadPopups(); break;
                case "largefiles": case "duplicates": Raise("FileTotal"); break;
                case "startup": _ = LoadStartup(); break;
                case "apps": _ = LoadApps(false); break;
                case "history": Raise("Records"); Raise("NoRecords"); Raise("Journal"); break;
                case "tuner": _ = LoadPrograms(); break;
            }
        }

        // ---------- status bar ----------

        private string _message;
        private int _working;
        private bool _pending;
        public string Message { get { return _message ?? L["ready"]; } private set { _message = value; Raise("Message"); if (_trayOpen) Note(value); } }
        public bool IsWorking { get { return _working > 0; } }
        public bool Pending { get { return _pending; } }
#if PREVIEW
        public bool IsDry { get { return H.Sys.DryRun && !Showcase; } }
#else
        public bool IsDry { get { return H.Sys.DryRun; } }
#endif

        /// <summary>Runs slow work off the interface thread and reports failures in plain words.</summary>
        private async Task<T> Run<T>(Func<T> work, T onError = default(T))
        {
            _working++;
            Raise("IsWorking");
            try { return await Task.Run(work); }
            catch (Exception ex) { Message = L.F("err.any", ex.Message.Trim()); return onError; }
            finally { _working--; Raise("IsWorking"); CommandManager.InvalidateRequerySuggested(); }
        }

        private Task Run(Action work) { return Run(() => { work(); return true; }); }

        // ---------- commands ----------

        public ICommand SetLang { get; private set; }
        public ICommand SelectMust { get; private set; }
        public ICommand ClearSelection { get; private set; }
        public ICommand ApplySelected { get; private set; }
        public ICommand UndoSelected { get; private set; }
        public ICommand Refresh { get; private set; }
        public ICommand UndoAll { get; private set; }
        public ICommand GoImportant { get; private set; }
        public ICommand GoClean { get; private set; }
        public ICommand Scan { get; private set; }
        public ICommand Clean { get; private set; }
        public ICommand Back { get; private set; }
        public ICommand OpenDry { get; private set; }
        public ICommand TuneApply { get; private set; }
        public ICommand FindLarge { get; private set; }
        public ICommand SaveUnattend { get; private set; }
        public ICommand ClearSearch { get; private set; }

        private void CreateCommands()
        {
            SetLang = new Cmd(p => { SwitchLang((string)p); _settings.Lang = L.Lang; _settings.Save(); });
            SelectMust = new Cmd(() => { foreach (var t in Rows.Where(r => r.IsMust && !r.IsRisky && r.CanApply)) t.Selected = true; });
            ClearSelection = new Cmd(() => { foreach (var t in Tweaks) t.Selected = false; });
            ApplySelected = new Cmd(ApplyMany, () => !IsWorking);
            UndoSelected = new Cmd(() => UndoMany(Tweaks.Where(t => t.Selected && t.CanUndo).ToList()), () => !IsWorking && Tweaks.Any(t => t.Selected && t.CanUndo));
            Refresh = new Cmd(() => { _ = RefreshStates(Tweaks); }, () => !IsWorking);
            UndoAll = new Cmd(UndoEverything, () => !IsWorking && H.Engine.Store.All.Any());
            GoImportant = new Cmd(() => Go("important"));
            GoClean = new Cmd(() => Go("clean"));
            Scan = new Cmd(ScanAll, () => !IsWorking);
            Clean = new Cmd(CleanSelected, () => !IsWorking && CleanItems.Any(c => c.Selected));
            Back = new Cmd(() => Go("tools"));
            OpenDry = new Cmd(() => Proc.OpenSystem(System.Reflection.Assembly.GetExecutingAssembly().Location, "--dry-run"), () => !IsDry);
            TuneApply = new Cmd(Tune, () => Program != null && !IsWorking);
            FindLarge = new Cmd(ToggleLarge, () => _searchingFiles || !IsWorking);
            SaveUnattend = new Cmd(WriteUnattend, () => Unattend.IsValidUser(UnattendUser));
            ClearSearch = new Cmd(() => Search = "");
        }

        public void SwitchLang(string lang)
        {
            L.Lang = lang;
            foreach (var n in Nav) n.RaiseAll();
            foreach (var t in Tweaks) t.RaiseAll();
            foreach (var c in CleanItems) c.RaiseAll();
            foreach (var g in ToolGroups) { g.RaiseAll(); foreach (var i in g.Items) i.RaiseAll(); }
            if (StartupItems != null) foreach (var s in StartupItems) s.RaiseAll();
            RaiseCare();
            _message = null;
            BuildInfoRows();
            RaiseAll();
        }

        public bool IsTr { get { return L.Lang == "tr"; } }
        public bool IsEn { get { return L.Lang == "en"; } }
        public bool IsRu { get { return L.Lang == "ru"; } }

        // ---------- tweaks ----------

        public async Task RefreshStates(IEnumerable<TweakVM> list)
        {
            var l = list.ToList();
            var states = await Run(() => l.Select(t => H.Engine.GetState(t.T)).ToList());
            if (states == null) return;
            for (int i = 0; i < l.Count; i++) l[i].State = states[i];
            RaiseSummary();
        }

        private void RaiseSummary()
        {
            foreach (var n in new[] { "MustSummary", "AllSummary", "Records", "NoRecords", "Journal", "Pending" }) Raise(n);
        }

        public string MustSummary { get { var m = Tweaks.Where(t => t.IsMust && t.IsSupported).ToList(); return L.F("s.mustsum", m.Count(t => t.State == TweakState.Applied), m.Count); } }
        public string AllSummary { get { var m = Tweaks.Where(t => t.IsSupported).ToList(); return L.F("s.allsum", m.Count(t => t.State == TweakState.Applied), m.Count); } }

        public int SelectedCount { get { return Tweaks.Count(t => t.Selected); } }
        public bool HasSelection { get { return SelectedCount > 0; } }
        public string SelectionText { get { return L.F("sel.count", SelectedCount); } }
        public void SelectionChanged() { Raise("SelectionText"); Raise("HasSelection"); }

        private OpResult ApplyCore(TweakVM t) { return H.Engine.Apply(t.T, t.Choice); }

        private string ApplyError(TweakVM t, string error) { return L.F(H.Engine.CanUndo(t.T) ? "err.applypart" : "err.apply", t.Title, error); }

        public async void ApplyOne(TweakVM t)
        {
            t.Busy = true;
            var r = await Run(() => { var x = ApplyCore(t); ShellNotify.Broadcast(H.Sys); return x; }, OpResult.Fail("?"));
            t.Busy = false;
            if (r.Ok && t.T.Restart != Restart.None) _pending = true;
            await RefreshStates(Tweaks.Where(x => x.T.Category == t.T.Category));
            Message = r.Ok ? L.F("done.apply", t.Title) + (t.T.Restart == Restart.None ? "" : " " + t.RestartText + ".") : ApplyError(t, r.Error);
        }

        public async void UndoOne(TweakVM t)
        {
            t.Busy = true;
            var r = await Run(() => { var x = H.Engine.Undo(t.T.Id); ShellNotify.Broadcast(H.Sys); return x; }, OpResult.Fail("?"));
            t.Busy = false;
            if (r.Ok && t.T.Restart != Restart.None) _pending = true;
            await RefreshStates(Tweaks.Where(x => x.T.Category == t.T.Category));
            Message = r.Ok ? L.F("done.undo", t.Title) + (t.T.Restart == Restart.None ? "" : " " + t.RestartText + ".") : L.F("err.undo", t.Title, r.Error);
        }

        private async void ApplyMany()
        {
            var list = Tweaks.Where(t => t.Selected && t.CanApply).ToList();
            if (list.Count == 0) { ClearSelection.Execute(null); return; }
            bool restore = true;
            string text = L["batch.text"] + "\n\n" + string.Join("\n", list.Take(12).Select(t => "•  " + t.Title)) + (list.Count > 12 ? "\n+ " + (list.Count - 12) : "");
            if (Dialog.Ask(L.F("batch.title", list.Count), text, L["batch.restore"], ref restore, L["apply"], L["cancel"]) != 0) return;
            if (restore && !await MakeRestorePoint(true)) return;

            var errors = new List<string>();
            foreach (var t in list)
            {
                t.Busy = true;
                var r = await Run(() => ApplyCore(t), OpResult.Fail("?"));
                t.Busy = false;
                if (!r.Ok) errors.Add(ApplyError(t, r.Error)); else if (t.T.Restart != Restart.None) _pending = true;
                t.Selected = false;
            }
            await Finish(L.F("done.batch", list.Count - errors.Count, errors.Count), errors);
        }

        private async void UndoMany(List<TweakVM> list)
        {
            if (!Dialog.Confirm(L.F("batch.undo", list.Count), L["batch.undotext"], L["undo"])) return;
            await UndoIds(list.Select(t => t.T.Id).ToList());
            foreach (var t in Tweaks) t.Selected = false;
        }

        private async void UndoEverything()
        {
            var ids = H.Engine.Store.All.Select(r => r.tweak).ToList(); // newest first
            if (Dialog.Confirm(L.F("batch.undo", ids.Count), L["batch.undotext"], L["undo"])) await UndoIds(ids);
        }

        public async void UndoRecord(RecordVM r)
        {
            await UndoIds(new List<string> { r.R.tweak });
        }

        private async Task UndoIds(List<string> ids)
        {
            var errors = new List<string>();
            foreach (var id in ids)
            {
                var r = await Run(() => H.Engine.Undo(id), OpResult.Fail("?"));
                var t = Tweaks.FirstOrDefault(x => x.T.Id == id);
                if (!r.Ok) errors.Add(L.F("err.undo", t == null ? id : t.Title, r.Error));
                else if (t == null || t.T.Restart != Restart.None) _pending = true;
            }
            await Finish(L.F("done.batchundo", ids.Count - errors.Count, errors.Count), errors);
        }

        private async Task Finish(string message, List<string> errors)
        {
            await Run(() => ShellNotify.Broadcast(H.Sys));
            await RefreshStates(Tweaks);
            Message = message;
            if (errors.Count > 0) Dialog.Show(L["err.title"], string.Join("\n\n", errors));
        }

        /// <summary>False when the user decided to stop.</summary>
        private async Task<bool> MakeRestorePoint(bool partOfBatch)
        {
            Message = L["rp.working"];
            string error = null;
            var r = await Run(() => RestorePoint.Create(H.Sys, "Xyron PC Optimizer", out error), RestoreResult.Failed);
            if (r == RestoreResult.Created) { Message = L["rp.done"]; return true; }
            string text = r == RestoreResult.Off ? L["rp.off"] : L.F("rp.fail", error ?? "?");
            Message = text;
            bool none = false;
            int answer = partOfBatch
                ? Dialog.Ask(L["err.title"], text, null, ref none, L["rp.settings"], L["cancel"], L["continue"])
                : Dialog.Ask(L["err.title"], text, null, ref none, L["rp.settings"], L["cancel"]);
            if (answer == 0) Proc.OpenSystem(Proc.System32("SystemPropertiesProtection.exe"), "");
            return answer == 2;
        }

        // ---------- history ----------

        public List<RecordVM> Records { get { return Page == "history" ? H.Engine.Store.All.Select(r => new RecordVM(r, this)).ToList() : new List<RecordVM>(); } }
        public bool NoRecords { get { return !H.Engine.Store.All.Any(); } }
        public string RecordFile { get { return H.BackupPath == null ? L["h.memory"] : L.F("h.file", H.BackupPath); } }
        public string Journal { get { lock (H.Journal) return string.Join(Environment.NewLine, Enumerable.Reverse(H.Journal).Take(300)); } }

        // ---------- overview ----------

        public List<InfoRow> InfoRows { get; private set; }
        public List<DriveVM> Drives { get; private set; }

        public async Task Start()
        {
            _meter.Cpu();
            _timer.Start();
            if (H.Engine.Store.CorruptCopy != null) Dialog.Show(L["err.title"], L.F(H.Engine.Store.Recovered ? "err.backupold" : "err.backup", H.Engine.Store.CorruptCopy));
            await LoadInfo();
            await RefreshStates(Tweaks);
        }

        private async Task LoadInfo()
        {
            if (_info == null) _info = await Run(() => MachineInfo.Read(H.Sys));
            BuildInfoRows();
            RaiseLoad();
        }

        private void BuildInfoRows()
        {
            if (_info == null) return;
            var m = _info;
            Func<string, string> or = v => string.IsNullOrWhiteSpace(v) ? L["s.unknown"] : v;
            InfoRows = new List<InfoRow>
            {
                new InfoRow(() => L["s.os"], () => m.Os),
                new InfoRow(() => L["s.model"], () => or(m.Board)),
                new InfoRow(() => L["s.cpu"], () => m.Cpu + "\n" + L.F("s.cores", m.Cores, m.Threads)),
                new InfoRow(() => L["s.gpu"], () => or(m.Gpu)),
                new InfoRow(() => L["s.bios"], () => or(m.Bios)),
                new InfoRow(() => L["s.sb"], () => m.SecureBoot == null ? L["s.unknown"] : L[m.SecureBoot.Value ? "s.on" : "s.off"]),
                new InfoRow(() => L["s.av"], () => or(m.Antivirus)),
                new InfoRow(() => L["s.reboot"], () => L[m.RestartPending ? "s.rebootyes" : "s.rebootno"])
            };
            Drives = m.Drives.Select(d => new DriveVM(d)).ToList();
            Raise("InfoRows");
            Raise("Drives");
        }

        private void RaiseLoad()
        {
            if (_mini != null || _trayOpen || (!MainHidden && (Page == "status" || Page == "boost")))
            {
                Cpu = Math.Round(_meter.Cpu() * 100);
                ulong total, free;
                LoadMeter.Memory(out total, out free);
                Ram = total == 0 ? 0 : Math.Round(100.0 * (total - free) / total);
                RamText = L.F("s.used", L.Size((long)(total - free)), L.Size((long)total));
                foreach (var n in new[] { "Cpu", "CpuText", "Ram", "RamShare", "RamText", "Uptime" }) Raise(n);
            }
        }

        public double Cpu { get; private set; }
        public string CpuText { get { return L.Percent(Cpu); } }
        public double Ram { get; private set; }
        public string RamText { get; private set; }
        public string Uptime { get { var u = LoadMeter.Uptime; return L.F("s.uptimev", (int)u.TotalDays, u.Hours, u.Minutes); } }

        // ---------- cleanup ----------

        public List<CleanVM> CleanItems { get; private set; }
        public string CleanTotal { get { return L.F("c.total", L.Size(CleanItems.Where(c => c.Selected && c.Result != null && c.Result.Blocked == null).Sum(c => c.Result.Bytes))); } }
        public void CleanSelectionChanged() { Raise("CleanTotal"); }

        private static bool IsRunning(string name)
        {
            var l = Process.GetProcessesByName(name);
            foreach (var p in l) p.Dispose();
            return l.Length > 0;
        }

        private async void ScanAll()
        {
            foreach (var c in CleanItems) c.Busy = true;
            foreach (var c in CleanItems) { var t = c; t.Result = await Run(() => _cleaner.Scan(t.T)); }
            Raise("CleanTotal");
        }

        private async void CleanSelected()
        {
            var list = CleanItems.Where(c => c.Selected).ToList();
            foreach (var c in list.Where(c => c.Result == null)) { var t = c; t.Busy = true; t.Result = await Run(() => _cleaner.Scan(t.T)); }
            list = list.Where(c => c.Result != null && c.Result.Blocked == null && c.Result.Files > 0).ToList();
            Raise("CleanTotal");
            if (list.Count == 0) { Message = L["c.empty"]; return; }
            string size = L.Size(list.Sum(c => c.Result.Bytes));
            if (!Dialog.Confirm(L.F("c.confirm", size), L["c.confirmtext"] + "\n\n" + string.Join("\n", list.Select(c => "•  " + c.Title + "  " + c.Text)), L["c.delete"])) return;
            long bytes = 0;
            int skipped = 0;
            foreach (var c in list)
            {
                var t = c;
                t.Busy = true;
                var r = await Run(() => _cleaner.Clean(t.T));
                if (r != null) { bytes += r.Bytes; skipped += r.Skipped; }
                t.Result = await Run(() => _cleaner.Scan(t.T));
            }
            Raise("CleanTotal");
            Message = L.F("c.done", L.Size(bytes), skipped);
        }

        // ---------- startup ----------

        public List<StartupVM> StartupItems { get; private set; }
        public bool NoStartup { get { return StartupItems != null && StartupItems.Count == 0; } }

        private async Task LoadStartup()
        {
            var l = await Run(() => _startup.List());
            if (l == null) return;
            StartupItems = l.Select(i => new StartupVM(i, this)).ToList();
            Raise("StartupItems");
            Raise("NoStartup");
        }

        public async void ToggleStartup(StartupVM s)
        {
            bool on = !s.I.Enabled;
            bool ok = await Run(() => { _startup.SetEnabled(s.I, on); return true; });
            s.RaiseAll();
            if (ok) Message = L.F("u.done", s.Name, L[on ? "u.on" : "u.off"].ToLower(L.Culture));
        }

        // ---------- apps ----------

        private List<AppItem> _desktop, _store;
        private bool _storeTab;
        private string _appSearch = "";
        public bool DesktopTab { get { return !_storeTab; } set { if (value) { _storeTab = false; RaiseApps(); _ = LoadApps(false); } } }
        public bool StoreTab { get { return _storeTab; } set { if (value) { _storeTab = true; RaiseApps(); _ = LoadApps(false); } } }
        public string AppSearch { get { return _appSearch; } set { _appSearch = value ?? ""; RaiseApps(); } }
        public string AppsIntro { get { return L[_storeTab ? "a.introstore" : "a.introdesktop"]; } }
        public bool AppsLoading { get { return (_storeTab ? _store : _desktop) == null; } }
        public bool NoApps { get { return !AppsLoading && Apps.Count == 0; } }
        public List<AppVM> Apps
        {
            get
            {
                return ((_storeTab ? _store : _desktop) ?? new List<AppItem>())
                    .Where(a => L.Culture.CompareInfo.IndexOf(a.Name + " " + a.Publisher, _appSearch.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                    .OrderByDescending(a => _appSort == 1 ? a.SizeKb : 0).Select(a => new AppVM(a, this)).ToList(); // a stable sort, so equal ones keep the order by name
            }
        }
        private int _appSort;
        public int AppSort { get { return _appSort; } set { if (value >= 0 && value != _appSort) { _appSort = value; Raise("AppSort"); RaiseApps(); } } }
        public List<Option> AppSorts { get; private set; } = new[] { "a.sortname", "a.sortsize" }.Select(k => new Option(() => L[k])).ToList();
        private void RaiseApps() { foreach (var n in new[] { "DesktopTab", "StoreTab", "AppSearch", "AppsIntro", "AppsLoading", "Apps", "NoApps" }) Raise(n); }

        private async Task LoadApps(bool again)
        {
            bool store = _storeTab;
            if (!again && (store ? _store : _desktop) != null) { RaiseApps(); return; }
            string error = null;
            var l = await Run(() => store ? _apps.StoreApps(out error) : _apps.Desktop(), new List<AppItem>());
            if (store) _store = l; else _desktop = l;
            if (error != null) Message = L.F("err.any", error);
            RaiseApps();
        }

        public async void RemoveApp(AppVM a)
        {
            if (!Dialog.Confirm(L.F("a.confirm", a.Name), a.Detail + "\n\n" + L[a.A.Store ? "a.introstore" : "a.introdesktop"], L["a.remove"])) return;
            bool ok = await Run(() => { _apps.Uninstall(a.A); return true; });
            if (!ok) return;
            await LoadApps(true);
            Message = L.F(a.A.Store ? "a.done" : "a.started", a.Name);
        }

        // ---------- tools ----------

        public List<ToolGroupVM> ToolGroups { get; private set; }

        public async void OpenTool(ToolItem t)
        {
            try
            {
                if (t.Kind == ToolKind.Web || t.Kind == ToolKind.Settings) { Proc.OpenAsUser(t.Target); return; }
                if (t.Kind == ToolKind.User)
                {
                    string exe = Proc.System32(t.Target);
                    if (File.Exists(exe)) Proc.OpenAsUser(exe); else Message = L.F("t.missing", t.Title[L.Lang]);
                    return;
                }
                if (await CareTool(t)) return;
                if (t.Kind == ToolKind.Program) { Proc.OpenSystem(Proc.System32(t.Target), t.Args); return; }
                switch (t.Id)
                {
                    case "restorepoint": await MakeRestorePoint(false); break;
                    case "sfc": Console(t, "dism.exe /Online /Cleanup-Image /RestoreHealth & sfc.exe /scannow"); break;
                    case "componentclean": Console(t, "dism.exe /Online /Cleanup-Image /StartComponentCleanup"); break;
                    case "flushdns":
                        if (H.Sys.DryRun) H.Note("RUN ipconfig /flushdns");
                        else await Run(() => Proc.Run(Proc.System32("ipconfig.exe"), "/flushdns", 15000));
                        Message = L["t.dns"];
                        break;
                    case "firmware": RestartToFirmware(); break;
                    case "timer":
                        TimerResolution.Set(H.Sys, !TimerResolution.On);
                        Message = L[TimerResolution.On ? "t.timeron" : "t.timeroff"] + ". " + L.F("t.timer", TimerResolution.CurrentMs().ToString("0.0##", L.Culture));
                        break;
                    case "driverpage": OpenDriverPage(); break;
                    default: OpenSub(t.Id); break;
                }
            }
            catch (Exception ex) { Message = L.F("err.any", ex.Message.Trim()); }
        }

        /// <summary>Long Windows repairs run in a visible window so that their progress can be followed.</summary>
        private void Console(ToolItem t, string commands)
        {
            if (!Dialog.Confirm(t.Title[L.Lang], t.What[L.Lang] + "\n\n" + commands.Replace(" & ", "\n"), L["run"])) return;
            if (H.Sys.DryRun) H.Note("RUN " + commands);
            else Proc.OpenSystem(Proc.System32("cmd.exe"), "/d /k \"cd /d " + Environment.SystemDirectory + " & " + commands + "\"");
            Message = L["t.started"];
        }

        private void RestartToFirmware()
        {
            int type;
            if (!GetFirmwareType(out type) || type != 2) { Dialog.Show(L["err.title"], L["t.fwno"]); return; }
            if (!Dialog.Confirm(L["t.confirm"], L["t.fw"], L["continue"])) return;
            if (H.Sys.DryRun) { H.Note("RUN shutdown /r /fw /t 0"); Message = L["ready"]; return; }
            var r = Proc.Run(Proc.System32("shutdown.exe"), "/r /fw /t 0", 15000);
            if (r.ExitCode != 0) Message = L.F("err.any", r.Output.Trim());
        }

        private void OpenDriverPage()
        {
            string model = _info == null ? "" : _info.Board;
            if (model.IndexOf("dell", StringComparison.OrdinalIgnoreCase) >= 0 || model.IndexOf("alienware", StringComparison.OrdinalIgnoreCase) >= 0) Proc.OpenAsUser("https://www.dell.com/support/home/");
            else Proc.OpenAsUser("https://www.google.com/search?q=" + Uri.EscapeDataString(model + " support drivers BIOS"));
        }

        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetFirmwareType(out int type);

        // priority and cores
        public sealed class ProgramRow { public Process P; public string Name; public override string ToString() { return Name; } }
        public List<ProgramRow> Programs { get; private set; }
        public ProgramRow Program { get; set; }
        public bool NoPrograms { get { return Programs != null && Programs.Count == 0; } }
        public List<Option> Priorities { get; private set; } = new[] { "p.normal", "p.above", "p.high" }.Select(k => new Option(() => L[k])).ToList();
        public List<Option> CoreModes { get; private set; } = new[] { "p.c0", "p.c1", "p.c2", "p.c3" }.Select(k => new Option(() => L[k])).ToList();
        private int _priority, _coreMode;
        public int Priority { get { return _priority; } set { if (value >= 0) _priority = value; } }
        public int CoreMode { get { return _coreMode; } set { if (value >= 0) _coreMode = value; } }

        private async Task LoadPrograms()
        {
            Programs = await Run(() => ProcessTuner.Candidates().Select(p => new ProgramRow { P = p, Name = p.ProcessName + "  (" + L.Size(p.WorkingSet64) + ")" }).ToList());
            Raise("Programs"); // the new list clears the old selection, so the program is chosen afterwards
            Program = Programs == null ? null : Programs.FirstOrDefault();
            Raise("Program");
            Raise("NoPrograms");
        }

        private async void Tune()
        {
            var p = Program;
            var pr = Priority == 2 ? ProcessPriorityClass.High : Priority == 1 ? ProcessPriorityClass.AboveNormal : ProcessPriorityClass.Normal;
            int mode = Math.Max(0, CoreMode);
            if (await Run(() => { ProcessTuner.Set(H.Sys, p.P, pr, CpuTopology.Mask(CpuTopology.Read(), mode)); return true; })) Message = L.F("p.done", p.Name);
        }

        // answer file
        private string _unattendUser = "";
        public string UnattendUser { get { return _unattendUser; } set { _unattendUser = value ?? ""; Raise("UnattendUser"); Raise("UnattendBad"); } }
        public bool UnattendBad { get { return _unattendUser.Length > 0 && !Unattend.IsValidUser(_unattendUser); } }
        public string UnattendLang { get { return L.F("n.lang", CultureInfo.InstalledUICulture.Name, TimeZoneInfo.Local.Id); } }

        private void WriteUnattend()
        {
            var d = new Microsoft.Win32.SaveFileDialog { FileName = "autounattend.xml", Filter = "XML|*.xml", InitialDirectory = Path.Combine(H.Profile, "Documents") };
            if (d.ShowDialog(Application.Current.MainWindow) != true) return;
            try
            {
                string lcid = CultureInfo.CurrentCulture.LCID.ToString("x4", CultureInfo.InvariantCulture), layout = CurrentKeyboard();
                File.WriteAllText(d.FileName, Unattend.Build(_unattendUser, CultureInfo.InstalledUICulture.Name, CultureInfo.CurrentCulture.Name, lcid + ":" + layout, TimeZoneInfo.Local.Id), new UTF8Encoding(false));
                Message = L.F("n.saved", d.FileName);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Message = L.F("err.any", ex.Message); }
        }

        private static string CurrentKeyboard() { var sb = new StringBuilder(9); return GetKeyboardLayoutName(sb) ? sb.ToString().ToLowerInvariant() : "00000409"; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetKeyboardLayoutName(StringBuilder name);

        // ---------- about ----------

        public string Version { get { return L.F("ab.version", System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3)); } }
        public string LicenceText { get { return AppMain.Resource("NOTICE") + "\r\n\r\n" + AppMain.Resource("LICENSE") + "\r\n\r\n" + AppMain.Resource("FR33THY-MIT.txt"); } }
    }
}
