using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Xyron.Core;
using Xyron.Modules;

namespace Xyron.UI
{
    public sealed class RunningVM : Notify
    {
        public readonly RunningApp A;
        private bool _selected;
        public RunningVM(RunningApp a, MainVM main) { A = a; Close = new Cmd(() => main.CloseApps(new List<RunningVM> { this }), () => IsFree && !main.IsWorking); }
        public ICommand Close { get; private set; }
        public string Name { get { return A.Name; } }
        public string Detail { get { return string.Join("  ·  ", new[] { A.Publisher, Loc.I[A.HasWindow ? "b.window" : "b.hidden"], A.Processes.Count > 1 ? Loc.I.F("b.count", A.Processes.Count) : "" }.Where(s => s.Length > 0)); } }
        public string Path { get { return A.Path; } }
        public string Memory { get { return Loc.I.Size(A.Memory); } }
        public bool IsProtected { get { return A.Protected; } }
        public bool IsFree { get { return !A.Protected; } }
        public bool Selected { get { return _selected; } set { _selected = value && IsFree; Raise("Selected"); } }
    }

    public sealed class HealthVM : Notify
    {
        public readonly HealthItem I;
        public HealthVM(HealthItem i, MainVM main) { I = i; Fix = new Cmd(() => main.Fix(I.Go)); }
        public ICommand Fix { get; private set; }
        public string Title { get { return Loc.I["hc." + I.Id]; } }
        public string Level { get { return I.Level.ToString(); } }
        public bool HasFix { get { return I.Go != null; } }
        public string Detail
        {
            get
            {
                if (I.Level == HealthLevel.Unknown) return Loc.I["hc.unknown"];
                string key = "hc." + I.Id + "." + I.Level;
                if (!Loc.Has(key)) key = "hc." + I.Id + ".Look"; // the same words fit both levels
                return Loc.I.F(key, I.Args.Select(a => a is long ? Loc.I.Size((long)a) : a).ToArray());
            }
        }
    }

    public sealed class PopupVM : Notify
    {
        public readonly NotifyItem I;
        public PopupVM(NotifyItem i, MainVM main) { I = i; Toggle = new Cmd(() => main.TogglePopup(this), () => IsFree); }
        public ICommand Toggle { get; private set; }
        public string Name { get { return I.Name; } }
        public string Id { get { return I.Id; } }
        public string State { get { return Loc.I[I.Enabled ? "u.on" : "u.off"]; } }
        public bool IsOn { get { return I.Enabled; } }
        public bool IsProtected { get { return I.Protected; } }
        public bool IsFree { get { return !I.Protected; } }
        public string Button { get { return Loc.I[I.Enabled ? "u.turnoff" : "u.turnon"]; } }
    }

    /// <summary>A found file, or the heading above a group of equal files.</summary>
    public sealed class FileVM : Notify
    {
        private readonly MainVM _main;
        private bool _selected;
        public readonly string FullName;
        public readonly long Bytes;
        public readonly DuplicateGroup Group;

        public FileVM(string path, long bytes, DuplicateGroup group, MainVM main)
        {
            FullName = path; Bytes = bytes; Group = group; _main = main;
            Show = new Cmd(() => Proc.ShowInFolder(FullName));
            IsFree = path != null && UserFiles.IsRemovable(path);
        }

        public ICommand Show { get; private set; }
        public bool IsHead { get { return FullName == null; } }
        public bool IsFile { get { return FullName != null; } }
        public string Head { get { return IsHead ? Loc.I.F("d.group", Group.Paths.Count, Loc.I.Size(Group.Size)) : ""; } }
        public string Name { get { return IsHead ? "" : System.IO.Path.GetFileName(FullName); } }
        public string Folder { get { return IsHead ? "" : System.IO.Path.GetDirectoryName(FullName); } }
        public string Size { get { return Loc.I.Size(Bytes); } }
        public bool IsFree { get; private set; }
        public bool Selected { get { return _selected; } set { _selected = value && IsFree; Raise("Selected"); _main.FileSelectionChanged(); } }
    }

    public sealed class LinkVM : Notify
    {
        public LinkVM(string name, string target, MainVM main)
        {
            Name = name; Target = target;
            Open = new Cmd(() => Proc.OpenAsUser(Target));
            Remove = new Cmd(() => main.RemoveLink(this));
        }
        public string Name { get; private set; }
        public string Target { get; private set; }
        public ICommand Open { get; private set; }
        public ICommand Remove { get; private set; }

        /// <summary>Web pages, Windows settings pages and existing files or folders. They open with normal user rights.</summary>
        public static bool IsValid(string target)
        {
            if (string.IsNullOrWhiteSpace(target) || target.IndexOf('"') >= 0) return false;
            Uri u;
            if (target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) return true;
            if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return Uri.TryCreate(target, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http");
            return target.Length > 3 && target[1] == ':' && target[2] == '\\' && (File.Exists(target) || Directory.Exists(target));
        }
    }

    /// <summary>The care pages: boost, health check, pop-ups, files, virus scan, own shortcuts and the desktop bar.</summary>
    public sealed partial class MainVM
    {
        private BackgroundApps _running;
        private NotificationManager _popups;
        private Recycler _recycler;
        private VirusScan _virus;

        public ICommand BoostNow { get; private set; }
        public ICommand CloseSelected { get; private set; }
        public ICommand ReloadRunning { get; private set; }
        public ICommand HealthCheck { get; private set; }
        public ICommand GoHealth { get; private set; }
        public ICommand GoBoost { get; private set; }
        public ICommand RunTool { get; private set; }
        public ICommand PickFolder { get; private set; }
        public ICommand RecycleFiles { get; private set; }
        public ICommand FindDuplicates { get; private set; }
        public ICommand SelectCopies { get; private set; }
        public ICommand AddLink { get; private set; }
        public ICommand ToggleMini { get; private set; }

        private void CreateCare()
        {
            _running = new BackgroundApps(H.Sys);
            _popups = new NotificationManager(H.Sys);
            _recycler = new Recycler(H.Sys);
            _virus = new VirusScan(H.Sys);
            Places = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed).Select(d => d.Name).ToList();
            string downloads = UserFiles.Downloads(H.Sys, H.Profile);
            if (Directory.Exists(downloads)) Places.Add(downloads);
            _place = Places.FirstOrDefault();
            Links = _settings.Links.Select(l => new LinkVM(l.Key, l.Value, this)).ToList();

            BoostNow = new Cmd(() => { _ = Boost(); }, () => !IsWorking);
            CloseSelected = new Cmd(() => CloseApps(Running.Where(r => r.Selected).ToList()), () => !IsWorking && Running != null && Running.Any(r => r.Selected));
            ReloadRunning = new Cmd(() => { _ = LoadRunning(); }, () => !IsWorking);
            HealthCheck = new Cmd(() => { _ = LoadHealth(true); }, () => !IsWorking);
            GoHealth = new Cmd(() => Go("health"));
            GoBoost = new Cmd(() => Go("boost"));
            RunTool = new Cmd(p => Fix((string)p));
            PickFolder = new Cmd(ChooseFolder, () => !_searchingFiles);
            RecycleFiles = new Cmd(RecycleSelected, () => !IsWorking && CurrentFiles.Any(f => f.Selected));
            FindDuplicates = new Cmd(ToggleDuplicates, () => _searchingFiles || !IsWorking);
            SelectCopies = new Cmd(() => { foreach (var f in DuplicateItems.Where(f => f.IsFile)) f.Selected = f.FullName != f.Group.Paths[0]; }, () => DuplicateItems != null && DuplicateItems.Count > 0);
            AddLink = new Cmd(SaveLink, () => LinkName.Trim().Length > 0 && LinkVM.IsValid(LinkTarget.Trim()));
            ToggleMini = new Cmd(() => MiniOn = !MiniOn);
        }

        private void RaiseCare()
        {
            foreach (var l in new IEnumerable<Notify>[] { Running, HealthItems, Popups, LargeItems, DuplicateItems }) if (l != null) foreach (var i in l) i.RaiseAll();
        }

        /// <summary>Opens the page or tool with this key.</summary>
        public void Fix(string key)
        {
            if (Nav.Any(n => n.Key == key && !n.IsHeader)) { Go(key); return; }
            var t = ToolGroups.SelectMany(g => g.Items).FirstOrDefault(i => i.T.Id == key);
            if (t != null) OpenTool(t.T);
        }

        /// <summary>Keeps the app "working" across several steps, so no second job can start in between.</summary>
        private IDisposable Busy() { return new Hold(this); }
        private sealed class Hold : IDisposable
        {
            private readonly MainVM _vm;
            public Hold(MainVM vm) { _vm = vm; _vm._working++; _vm.Raise("IsWorking"); }
            public void Dispose() { _vm._working--; _vm.Raise("IsWorking"); CommandManager.InvalidateRequerySuggested(); }
        }

        // ---------- boost ----------

        public List<RunningVM> Running { get; private set; }
        public bool RunningLoading { get { return Running == null; } }
        public string RunningSummary { get { return Running == null ? "" : L.F("b.sum", Running.Count, L.Size(Running.Sum(r => r.A.Memory))); } }
        private long _tempBytes = -1;
        public string TempText { get { return _tempBytes < 0 ? L["loading"] : L.Size(_tempBytes); } }
        private bool _boosting;
        private DateTime _lastBoost = DateTime.MinValue, _lastTemp = DateTime.MinValue;

        public bool AutoBoost { get { return _settings.AutoBoost; } set { _settings.AutoBoost = value; _settings.Save(); Raise("AutoBoost"); } }

        private static readonly string[] TempTargets = { "usertemp", "wintemp" };
        private long ScanTemp() { return _cleaner.Targets.Where(t => TempTargets.Contains(t.Id)).Sum(t => _cleaner.Scan(t).Bytes); }

        private async Task LoadRunning()
        {
            var chosen = new HashSet<string>(Running == null ? new string[0] : Running.Where(r => r.Selected).Select(r => r.Path), StringComparer.OrdinalIgnoreCase);
            var l = await Run(() => _running.List());
            if (l == null) return;
            Running = l.Select(a => new RunningVM(a, this) { Selected = chosen.Contains(a.Path) }).ToList();
            RaiseRunning();
            await LoadTemp();
        }

        private void RaiseRunning() { foreach (var n in new[] { "Running", "RunningLoading", "RunningSummary", "TrayApps", "NoTrayApps" }) Raise(n); }

        private async Task LoadTemp()
        {
            _lastTemp = DateTime.UtcNow;
            _tempBytes = await Run(() => ScanTemp(), 0L);
            Raise("TempText");
        }

        private async Task Boost()
        {
            if (_boosting) return;
            _boosting = true;
            _lastBoost = DateTime.UtcNow;
            using (Busy())
            try
            {
                Message = L["b.working"];
                ulong total, before, after;
                LoadMeter.Memory(out total, out before);
                await Run(() => _running.TrimMemory());
                long bytes = await Run(() => _cleaner.Targets.Where(t => TempTargets.Contains(t.Id)).Sum(t => _cleaner.Clean(t).Bytes), 0L);
                LoadMeter.Memory(out total, out after);
                foreach (var c in CleanItems.Where(c => TempTargets.Contains(c.T.Id))) c.Result = null; // the old scan no longer fits
                Raise("CleanTotal");
                await LoadTemp();
                RaiseLoad();
                Message = L.F("b.done", L.Size(after > before ? (long)(after - before) : 0), L.Size(bytes));
            }
            finally { _boosting = false; }
        }

        /// <summary>Called by the 2-second timer. At most one automatic run in 30 minutes.</summary>
        private async void CheckAutoBoost()
        {
            if (!AutoBoost || IsWorking || _boosting || DateTime.UtcNow - _lastBoost < TimeSpan.FromMinutes(30)) return;
            ulong total, free;
            LoadMeter.Memory(out total, out free);
            bool full = total > 0 && (double)(total - free) / total >= 0.85;
            if (!full)
            {
                if (DateTime.UtcNow - _lastTemp < TimeSpan.FromMinutes(10)) return;
                await LoadTemp();
                if (_tempBytes < (1L << 30) || !AutoBoost || IsWorking) return; // things may have changed during the scan
            }
            await Boost();
        }

        public async void CloseApps(List<RunningVM> list)
        {
            if (list.Count == 0) return;
            string names = string.Join("\n", list.Take(14).Select(r => "•  " + r.Name)) + (list.Count > 14 ? "\n+ " + (list.Count - 14) : "");
            if (!Dialog.Confirm(L.F("b.confirm", list.Count), L["b.confirmtext"] + "\n\n" + names, L["b.close"])) return;
            using (Busy())
            {
                int closed = 0;
                var left = new List<RunningVM>();
                foreach (var r in list)
                {
                    int n = await Run(() => _running.Close(r.A, false), -1);
                    if (n == 0) closed++; else if (n > 0) left.Add(r);
                }
                if (left.Count > 0 && Dialog.Confirm(L.F("b.force", left.Count), L["b.forcetext"] + "\n\n" + string.Join("\n", left.Select(r => "•  " + r.Name)), L["b.forcebutton"]))
                    foreach (var r in left.ToList())
                        if (await Run(() => _running.Close(r.A, true), -1) == 0) { closed++; left.Remove(r); }
                await LoadRunning();
                Message = L.F("b.closed", closed, list.Count - closed);
            }
        }

        // ---------- health ----------

        public List<HealthVM> HealthItems { get; private set; }
        public bool HealthLoading { get; private set; }
        public string HealthSummary
        {
            get
            {
                if (HealthLoading) return L["hc.running"];
                if (HealthItems == null) return "";
                int bad = HealthItems.Count(i => i.I.Level == HealthLevel.Problem), look = HealthItems.Count(i => i.I.Level == HealthLevel.Look);
                return bad + look == 0 ? L["hc.fine"] : L.F("hc.sum", bad, look);
            }
        }

        private async Task LoadHealth(bool again)
        {
            if (HealthLoading || (!again && HealthItems != null)) return;
            HealthLoading = true;
            Raise("HealthSummary");
            var l = await Run(() => Health.Evaluate(Health.Read(H.Sys, ScanTemp(), _startup.List().Count(i => i.Enabled)), DateTime.UtcNow));
            HealthLoading = false;
            if (l != null) HealthItems = l.Select(i => new HealthVM(i, this)).ToList();
            Raise("HealthItems");
            Raise("HealthSummary");
        }

        // ---------- pop-ups ----------

        public List<PopupVM> Popups { get; private set; }
        public bool NoPopups { get { return Popups != null && Popups.Count == 0; } }

        private async Task LoadPopups()
        {
            var l = await Run(() => _popups.List());
            if (l == null) return;
            Popups = l.Select(i => new PopupVM(i, this)).ToList();
            Raise("Popups");
            Raise("NoPopups");
        }

        public async void TogglePopup(PopupVM p)
        {
            bool on = !p.I.Enabled;
            bool ok = await Run(() => { _popups.SetEnabled(p.I, on); return true; });
            p.RaiseAll();
            if (ok) Message = L.F("o.done", p.Name, L[on ? "u.on" : "u.off"].ToLower(L.Culture));
        }

        // ---------- files ----------

        private bool _searchingFiles, _stopFiles;
        private string _place;
        private int _fileType, _fileSize = 1;
        private static readonly long[] Sizes = { 1L << 20, 100L << 20, 1L << 30 };

        public List<string> Places { get; private set; }
        public string Place { get { return _place; } set { if (value != null) { _place = value; Raise("Place"); } } }
        public List<Option> FileTypes { get; private set; } = Enumerable.Range(0, UserFiles.Types.Length).Select(i => new Option(() => L["f.type" + i])).ToList();
        public List<Option> FileSizes { get; private set; } = Sizes.Select(s => new Option(() => L.F("f.min", L.Size(s)))).ToList();
        public int FileType { get { return _fileType; } set { if (value >= 0 && value != _fileType) { _fileType = value; Raise("FileType"); } } }
        public int FileSize { get { return _fileSize; } set { if (value >= 0 && value != _fileSize) { _fileSize = value; Raise("FileSize"); } } }
        public string FindText { get { return L[_searchingFiles ? "l.stop" : "c.scan"]; } }

        public List<FileVM> LargeItems { get; private set; }
        public List<FileVM> DuplicateItems { get; private set; }
        private IEnumerable<FileVM> CurrentFiles { get { return (Page == "duplicates" ? DuplicateItems : LargeItems) ?? new List<FileVM>(); } }
        public string FileTotal { get { return L.F("c.total", L.Size(CurrentFiles.Where(f => f.Selected).Sum(f => f.Bytes))); } }
        public void FileSelectionChanged() { Raise("FileTotal"); }

        private void ChooseFolder()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { ShowNewFolderButton = false, Description = L["f.pick"] })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                if (!Places.Contains(d.SelectedPath, StringComparer.OrdinalIgnoreCase)) Places = Places.Concat(new[] { d.SelectedPath }).ToList();
                Raise("Places");
                Place = Places.First(p => p.Equals(d.SelectedPath, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>Second press stops the search; what was found until then is shown.</summary>
        private async Task<T> SearchFiles<T>(Func<T> work, T none)
        {
            _searchingFiles = true;
            _stopFiles = false;
            Raise("FindText");
            Message = L["f.searching"];
            var r = await Run(work, none);
            _searchingFiles = false;
            Raise("FindText");
            return r;
        }

        private async void ToggleLarge()
        {
            if (_searchingFiles) { _stopFiles = true; return; }
            string root = Place;
            long min = Sizes[FileSize];
            int type = FileType;
            if (root == null) return;
            var l = await SearchFiles(() => LargeFiles.Find(root, min, type, 200, () => _stopFiles), new List<FileInfo>());
            LargeItems = l.Select(f => new FileVM(f.FullName, f.Length, null, this)).ToList();
            Raise("LargeItems");
            Raise("FileTotal");
            Message = l.Count == 0 ? L["l.none"] : L.F("l.found", l.Count);
        }

        private async void ToggleDuplicates()
        {
            if (_searchingFiles) { _stopFiles = true; return; }
            string root = Place;
            long min = Sizes[FileSize];
            int type = FileType;
            if (root == null) return;
            var l = await SearchFiles(() => Duplicates.Find(root, min, type, 200, () => _stopFiles), new List<DuplicateGroup>());
            ShowDuplicates(l);
            Message = l.Count == 0 ? L["d.none"] : L.F("d.found", l.Count, L.Size(l.Sum(g => g.Size * (g.Paths.Count - 1))));
        }

        private void ShowDuplicates(IEnumerable<DuplicateGroup> groups)
        {
            DuplicateItems = groups.SelectMany(g => new[] { new FileVM(null, 0, g, this) }.Concat(g.Paths.Select(p => new FileVM(p, g.Size, g, this)))).ToList();
            Raise("DuplicateItems");
            Raise("FileTotal");
        }

        private async void RecycleSelected()
        {
            bool copies = Page == "duplicates";
            var list = CurrentFiles.Where(f => f.Selected).ToList();
            // The Recycle Bin belongs to the account that runs the app; another user would not find the files again.
            if (H.OtherUserSid != null) { Dialog.Show(L["err.title"], L["f.other"]); return; }
            if (copies && list.GroupBy(f => f.Group).Any(g => g.Count() == g.Key.Paths.Count)) { Dialog.Show(L["err.title"], L["d.keepone"]); return; }
            if (!Dialog.Confirm(L.F("f.confirm", list.Count, L.Size(list.Sum(f => f.Bytes))), L["f.confirmtext"] + "\n\n" + string.Join("\n", list.Take(12).Select(f => "•  " + f.FullName)) + (list.Count > 12 ? "\n+ " + (list.Count - 12) : ""), L["f.recycle"])) return;

            var chosen = new HashSet<string>(list.Select(f => f.FullName), StringComparer.OrdinalIgnoreCase);
            var gone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();
            var owner = new System.Windows.Interop.WindowInteropHelper(Application.Current.MainWindow).Handle;
            using (Busy())
                foreach (var f in list)
                {
                    string error = await Run(() =>
                    {
                        try
                        {
                            if (copies && !f.Group.Paths.Any(p => !chosen.Contains(p) && Duplicates.AreSame(p, f.FullName))) return f.FullName + ": " + L["d.changed"];
                            _recycler.Move(f.FullName, owner);
                            return null;
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SafetyException || ex is ArgumentException) { return ex.Message; }
                    }, "?");
                    if (error == null) gone.Add(f.FullName); else errors.Add(error);
                }
            long bytes = list.Where(f => gone.Contains(f.FullName)).Sum(f => f.Bytes);
            if (copies)
            {
                foreach (var g in DuplicateItems.Where(i => i.IsHead).Select(i => i.Group)) g.Paths.RemoveAll(gone.Contains);
                ShowDuplicates(DuplicateItems.Where(i => i.IsHead && i.Group.Paths.Count > 1).Select(i => i.Group).ToList());
            }
            else
            {
                LargeItems = LargeItems.Where(f => !gone.Contains(f.FullName)).ToList();
                Raise("LargeItems");
                Raise("FileTotal");
            }
            Message = L.F("f.done", gone.Count, L.Size(bytes));
            if (errors.Count > 0) Dialog.Show(L["err.title"], string.Join("\n\n", errors.Take(8)));
        }

        // ---------- virus scan ----------

        private bool _scanning;

        private async void ScanForViruses(bool full, bool chooseFolder)
        {
            if (_scanning) { Message = L["v.running"]; return; }
            if (!H.Sys.DryRun && !_virus.Available)
            {
                bool none = false;
                string av = _info == null || string.IsNullOrWhiteSpace(_info.Antivirus) ? "?" : _info.Antivirus;
                if (Dialog.Ask(L["v.title"], L.F("v.other", av), null, ref none, L["v.open"], L["cancel"]) == 0) Proc.OpenAsUser("windowsdefender:");
                return;
            }
            string folder = null;
            if (chooseFolder)
                using (var d = new System.Windows.Forms.FolderBrowserDialog { ShowNewFolderButton = false, Description = L["v.pick"] })
                {
                    if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    folder = d.SelectedPath;
                }
            _scanning = true;
            Message = L["v.running"];
            try
            {
                bool clean = await Task.Run(() => _virus.Run(full, folder)); // may take hours, so the rest of the app stays usable
                Message = L[clean ? "v.clean" : "v.found"];
                bool none = false;
                if (!clean && Dialog.Ask(L["v.title"], L["v.found"], null, ref none, L["v.open"], L["cancel"]) == 0) Proc.OpenAsUser("windowsdefender:");
            }
            catch (Exception ex) { Message = L.F("err.any", ex.Message.Trim()); }
            finally { _scanning = false; }
        }

        // ---------- own shortcuts ----------

        private string _linkName = "", _linkTarget = "";
        public List<LinkVM> Links { get; private set; }
        public string LinkName { get { return _linkName; } set { _linkName = value ?? ""; Raise("LinkName"); } }
        public string LinkTarget { get { return _linkTarget; } set { _linkTarget = value ?? ""; Raise("LinkTarget"); } }

        private void SaveLink()
        {
            Links = Links.Where(l => !l.Name.Equals(LinkName.Trim(), StringComparison.CurrentCultureIgnoreCase)).Concat(new[] { new LinkVM(LinkName.Trim(), LinkTarget.Trim(), this) }).ToList();
            LinkName = LinkTarget = "";
            StoreLinks();
        }

        public void RemoveLink(LinkVM l) { Links = Links.Where(x => x != l).ToList(); StoreLinks(); }

        private void StoreLinks()
        {
            _settings.Links = Links.Select(l => new KeyValuePair<string, string>(l.Name, l.Target)).ToList();
            _settings.Save();
            Raise("Links");
        }

        // ---------- appearance ----------

        public bool MotionOn { get { return _settings.Motion; } set { _settings.Motion = value; Motion.Allowed = value; _settings.Save(); Raise("MotionOn"); } }

        private Window _mini;
        public string MiniText { get { return L[_mini == null ? "m.show" : "m.hide"]; } }
        public bool MiniOn
        {
            get { return _mini != null; }
            set
            {
                if (value == (_mini != null)) return;
                if (value)
                {
                    _mini = MiniBar.Create(this);
                    _mini.Closed += (o, e) => { _mini = null; Raise("MiniOn"); Raise("MiniText"); };
                    _mini.Show();
                    RaiseLoad();
                }
                else _mini.Close();
                Raise("MiniOn");
                Raise("MiniText");
            }
        }
        public string RamShare { get { return L.Percent(Ram); } }

        // ---------- new entries of the tools page ----------

        /// <summary>True when the tool was handled here.</summary>
        private async Task<bool> CareTool(ToolItem t)
        {
            string drive = Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\');
            switch (t.Id)
            {
                case "scanquick": ScanForViruses(false, false); return true;
                case "scanfull": ScanForViruses(true, false); return true;
                case "scanfolder": ScanForViruses(false, true); return true;
                case "chkdsk": Console(t, "chkdsk.exe " + drive + " /scan"); return true;
                case "optimize": Console(t, "defrag.exe " + drive + " /O /U"); return true;
                case "netreset": Console(t, "netsh.exe winsock reset & ipconfig.exe /flushdns"); return true;
                case "winsat": Console(t, "winsat.exe formal"); return true;
                case "iconcache": await Quiet(t, Proc.System32("ie4uinit.exe"), "-show"); return true;
                case "docache":
                    if (H.Sys.DryRun) H.Note("RUN Delete-DeliveryOptimizationCache");
                    else
                    {
                        var r = await Run(() => Proc.PowerShell("Delete-DeliveryOptimizationCache -Force -ErrorAction Stop", 120000));
                        if (r == null) return true;
                        if (r.ExitCode != 0) { Message = L.F("err.any", r.Output.Trim()); return true; }
                    }
                    Message = L.F("t.finished", t.Title[L.Lang]);
                    return true;
                case "battery":
                    string report = Path.Combine(DataFolder.Location, "battery-report.html"); // only administrators can write there
                    if (await Quiet(t, Proc.System32("powercfg.exe"), "/batteryreport /output \"" + report + "\"") && !H.Sys.DryRun) Proc.OpenAsUser(report);
                    return true;
                case "snip":
                    string old = Proc.System32("SnippingTool.exe");
                    Proc.OpenAsUser(File.Exists(old) ? old : "ms-screenclip:");
                    return true;
                case "taskbarundo":
                    var ids = Tweaks.Where(x => x.T.Category == Category.Taskbar && x.CanUndo).Select(x => x.T.Id).ToList();
                    if (ids.Count == 0) { Message = L["t.taskbarnone"]; return true; }
                    if (Dialog.Confirm(L.F("batch.undo", ids.Count), L["batch.undotext"], L["undo"])) await UndoIds(ids);
                    return true;
                case "minibar": MiniOn = !MiniOn; return true;
                default: return false;
            }
        }

        private async Task<bool> Quiet(ToolItem t, string exe, string args)
        {
            if (H.Sys.DryRun) { H.Note("RUN " + Path.GetFileName(exe) + " " + args); Message = L.F("t.finished", t.Title[L.Lang]); return true; }
            var r = await Run(() => Proc.Run(exe, args, 60000));
            if (r == null) return false;
            Message = r.ExitCode == 0 ? L.F("t.finished", t.Title[L.Lang]) : L.F("err.any", r.Output.Trim());
            return r.ExitCode == 0;
        }
    }
}
