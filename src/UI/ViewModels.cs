using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Xyron.Catalog;
using Xyron.Core;
using Xyron.Modules;

namespace Xyron.UI
{
    public abstract class Notify : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged = delegate { };
        protected void Raise(string name) { PropertyChanged(this, new PropertyChangedEventArgs(name)); }
        /// <summary>Everything changed: used after a language switch.</summary>
        public void RaiseAll() { Raise(""); }
    }

    public sealed class Cmd : ICommand
    {
        private readonly Action<object> _run;
        private readonly Func<object, bool> _can;
        public Cmd(Action run, Func<bool> can = null) { _run = _ => run(); if (can != null) _can = _ => can(); }
        public Cmd(Action<object> run) { _run = run; }
        public bool CanExecute(object p) { return _can == null || _can(p); }
        public void Execute(object p) { _run(p); }
        public event EventHandler CanExecuteChanged { add { CommandManager.RequerySuggested += value; } remove { CommandManager.RequerySuggested -= value; } }
    }

    /// <summary>Entry of a selection box. The object stays the same when the language changes, so the selection is kept.</summary>
    public sealed class Option : Notify
    {
        private readonly Func<string> _text;
        public Option(Func<string> text) { _text = text; Loc.I.PropertyChanged += (o, e) => { if (e.PropertyName == "Lang") Raise("Text"); }; }
        public string Text { get { return _text(); } }
        public override string ToString() { return Text; }
    }

    public sealed class NavItem : Notify
    {
        public string Key;
        public Category? Category;
        public bool IsHeader { get; set; }
        public bool IsItem { get { return !IsHeader; } }
        public string Title { get { return Loc.I[(IsHeader ? "g." : "nav.") + Key]; } }
    }

    public sealed class TweakVM : Notify
    {
        public readonly Tweak T;
        private readonly MainVM _main;
        private TweakState _state = TweakState.Unknown;
        private bool _busy, _selected, _loaded;
        private int _choice;
        private List<string> _tech;

        public TweakVM(Tweak t, MainVM main)
        {
            T = t;
            _main = main;
            var rec = main.H.Engine.Store.Get(t.Id);
            _choice = rec == null ? t.DefaultChoice : rec.choice;
            if (t.Choices != null) Choices = t.Choices.Select(c => new Option(() => c[Loc.I.Lang])).ToList();
            Apply = new Cmd(() => _main.ApplyOne(this), () => CanApply);
            Undo = new Cmd(() => _main.UndoOne(this), () => CanUndo);
        }

        public ICommand Apply { get; private set; }
        public ICommand Undo { get; private set; }

        private static string L(string k) { return Loc.I[k]; }
        public string Title { get { return T.Title[Loc.I.Lang]; } }
        public string What { get { return T.What[Loc.I.Lang]; } }
        public string Side { get { return T.Side[Loc.I.Lang]; } }
        public string RestartText { get { return L("r." + T.Restart); } }
        public bool IsMust { get { return T.Importance == Importance.Essential; } }
        public string Tag { get { return L(IsMust ? "tag.must" : "tag.opt"); } }
        public bool IsRisky { get { return T.Risky; } }

        public string OsText
        {
            get
            {
                var l = Loc.I;
                string s = T.MaxBuild < 22000 ? l["os.10"] : T.MinBuild >= 22000 ? l["os.11"] : l["os.all"];
                if (T.MinBuild > 0 && T.MinBuild != 22000) s += ", " + l.F("os.min", T.MinBuild.ToString(CultureInfo.InvariantCulture));
                if (T.MaxBuild < int.MaxValue && T.MaxBuild != 21999) s += ", " + l.F("os.max", T.MaxBuild.ToString(CultureInfo.InvariantCulture));
                return s;
            }
        }

        public TweakState State { get { return _state; } set { _state = value; _loaded = true; RaiseAll(); } }
        public string StateName { get { return _busy ? "Busy" : !_loaded ? "Loading" : _state.ToString(); } }
        public string StateText { get { return _busy ? L("st.busy") : !_loaded ? "…" : L("st." + _state); } }
        public bool Busy { get { return _busy; } set { _busy = value; RaiseAll(); } }
        public bool IsSupported { get { return !_loaded || _state != TweakState.Unsupported; } }
        public bool HasReason { get { return !IsSupported; } }

        public string Reason
        {
            get
            {
                if (IsSupported) return "";
                if (!T.FitsOs(_main.H.Sys.Os)) return Loc.I.F("why.os", OsText);
                return T.MissingReason != null ? T.MissingReason[Loc.I.Lang] : L("why.missing");
            }
        }

        public bool Selected { get { return _selected; } set { if (_selected == value) return; _selected = value; Raise("Selected"); _main.SelectionChanged(); } }
        public bool HasChoices { get { return T.Choices != null; } }
        public List<Option> Choices { get; private set; }

        public int Choice
        {
            get { return _choice; }
            set { if (value >= 0 && value != _choice) { _choice = value; _tech = null; RaiseAll(); } }
        }

        public bool CanApply { get { return !_busy && _loaded && _state != TweakState.Unsupported && _state != TweakState.Unknown && (_state != TweakState.Applied || HasChoices); } }
        public bool CanUndo { get { return !_busy && _main.H.Engine.CanUndo(T); } }

        public string Saved
        {
            get
            {
                var r = _main.H.Engine.Store.Get(T.Id);
                return r == null ? L("saved.none") : Loc.I.F("saved.at", When(r.utc));
            }
        }

        public static string When(string utc)
        {
            DateTime d;
            return Dynamic.TryIso(utc, out d) ? d.ToLocalTime().ToString("g", Loc.I.Culture) : utc;
        }

        public List<string> Tech
        {
            get
            {
                if (_tech != null) return _tech;
                if (!IsSupported) return _tech = new List<string>();
                try { _tech = T.Build(_main.H.Sys, _choice).Select(a => a.Describe()).ToList(); }
                catch (Exception) { return new List<string>(); }
                if (_tech.Count > 8) { int more = _tech.Count - 7; _tech = _tech.Take(7).ToList(); _tech.Add("+ " + more); }
                return _tech;
            }
        }
        public bool HasTech { get { return Tech.Count > 0; } }

        /// <summary>Search looks in all three languages, so "taskbar" also works in the Turkish interface.</summary>
        public bool Hits(string[] words)
        {
            var c = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
            string all = string.Join("\n", T.Title.All.Concat(T.What.All)) + "\n" + T.Id;
            return words.All(w => c.IndexOf(all, w, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0
                               || all.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }

    public sealed class InfoRow : Notify
    {
        private readonly Func<string> _label, _value;
        public InfoRow(Func<string> label, Func<string> value) { _label = label; _value = value; }
        public string Label { get { return _label(); } }
        public string Value { get { return _value(); } }
    }

    public sealed class DriveVM : Notify
    {
        private readonly DriveRow _d;
        public DriveVM(DriveRow d) { _d = d; }
        public string Name { get { return _d.Name; } }
        public double Used { get { return _d.UsedShare * 100; } }
        public bool Low { get { return _d.UsedShare > 0.9; } }
        public string Text { get { return Loc.I.F("s.free", Loc.I.Size(_d.Free), Loc.I.Size(_d.Total)) + (Low ? "  ·  " + Loc.I["s.lowdisk"] : ""); } }
    }

    public sealed class CleanVM : Notify
    {
        public readonly CleanTarget T;
        private readonly MainVM _main;
        private CleanResult _r;
        private bool _selected, _busy;
        public CleanVM(CleanTarget t, MainVM main) { T = t; _main = main; _selected = t.Default; }
        public string Title { get { return T.Title[Loc.I.Lang]; } }
        public string Note { get { return T.Note[Loc.I.Lang]; } }
        public bool Selected { get { return _selected; } set { _selected = value; Raise("Selected"); _main.CleanSelectionChanged(); } }
        public bool Busy { set { _busy = value; RaiseAll(); } }
        public CleanResult Result { get { return _r; } set { _r = value; _busy = false; RaiseAll(); } }
        public string Text
        {
            get
            {
                if (_busy) return Loc.I["st.busy"];
                if (_r == null) return Loc.I["c.notscanned"];
                if (_r.Blocked != null && T.Id == "updates") return Loc.I["c.updating"];
                if (_r.Blocked != null) return Loc.I.F("c.blocked", char.ToUpperInvariant(_r.Blocked[0]) + _r.Blocked.Substring(1));
                return _r.Files == 0 ? Loc.I["c.empty"] : Loc.I.F("c.found", Loc.I.Size(_r.Bytes), _r.Files.ToString("N0", Loc.I.Culture));
            }
        }
    }

    public sealed class StartupVM : Notify
    {
        public readonly StartupItem I;
        public StartupVM(StartupItem i, MainVM main) { I = i; Toggle = new Cmd(() => main.ToggleStartup(this), () => !I.Protected); }
        public ICommand Toggle { get; private set; }
        public string Name { get { return I.Name; } }
        public string Detail { get { return (string.IsNullOrWhiteSpace(I.Publisher) ? "" : I.Publisher + "  ·  ") + Loc.I["u." + I.Source]; } }
        public string Command { get { return I.Command; } }
        public string State { get { return Loc.I[I.Enabled ? "u.on" : "u.off"]; } }
        public bool IsOn { get { return I.Enabled; } }
        public bool IsProtected { get { return I.Protected; } }
        public bool IsFree { get { return !I.Protected; } }
        public string Button { get { return Loc.I[I.Enabled ? "u.turnoff" : "u.turnon"]; } }
    }

    public sealed class AppVM : Notify
    {
        public readonly AppItem A;
        public AppVM(AppItem a, MainVM main) { A = a; Remove = new Cmd(() => main.RemoveApp(this), () => !A.Protected); OpenFolder = new Cmd(() => Proc.OpenAsUser(A.Folder)); }
        public ICommand OpenFolder { get; private set; }
        public bool HasFolder { get { return A.Folder != null; } }
        public ICommand Remove { get; private set; }
        public string Name { get { return A.Name; } }
        public string Detail { get { return string.Join("  ·  ", new[] { A.Publisher, A.Version, A.SizeKb > 0 ? Loc.I.Size(A.SizeKb * 1024) : "" }.Where(s => !string.IsNullOrWhiteSpace(s))); } }
        public bool IsProtected { get { return A.Protected; } }
        public bool IsFree { get { return !A.Protected; } }
        public bool IsSuggested { get { return A.Suggested; } }
    }

    public sealed class ToolVM : Notify
    {
        public readonly ToolItem T;
        public ToolVM(ToolItem t, MainVM main) { T = t; Open = new Cmd(() => main.OpenTool(t)); }
        public ICommand Open { get; private set; }
        public string Title { get { return T.Title[Loc.I.Lang]; } }
        public string What { get { return T.What[Loc.I.Lang]; } }
        public string Button { get { return Loc.I[T.Kind == ToolKind.Internal ? "run" : "open"]; } }
        public string Tip { get { return T.Kind == ToolKind.Web ? T.Target : null; } }
    }

    public sealed class ToolGroupVM : Notify
    {
        private readonly Tri _title;
        public ToolGroupVM(ToolGroup g, MainVM main) { _title = g.Title; Items = g.Items.Select(i => new ToolVM(i, main)).ToList(); }
        public string Title { get { return _title[Loc.I.Lang]; } }
        public List<ToolVM> Items { get; private set; }
    }

    public sealed class RecordVM : Notify
    {
        public readonly Record R;
        private readonly Tweak _t;
        public RecordVM(Record r, MainVM main) { R = r; _t = Tweaks.All.FirstOrDefault(t => t.Id == r.tweak); Undo = new Cmd(() => main.UndoRecord(this)); }
        public ICommand Undo { get; private set; }
        public string Title { get { return _t == null ? R.tweak : _t.Title[Loc.I.Lang]; } }
        public string When { get { return TweakVM.When(R.utc); } }
        public List<string> Lines
        {
            get
            {
                var l = R.items.Take(6).Select(i => (i.p2.Length > 0 && i.type != "pwr" ? i.p1 + "\\" + i.p2 + " [" + i.p3 + "]" : i.type + " " + i.p1 + " " + i.p3)
                    + "   " + Loc.I["h.old"] + ": " + Shown(i.old) + "   " + Loc.I["h.new"] + ": " + Shown(i.now)).ToList();
                if (R.items.Count > 6) l.Add("+ " + (R.items.Count - 6));
                return l;
            }
        }
        private static string Shown(string v) { return v == null || v == Atom.Absent ? Loc.I["h.absent"] : v.Length > 60 ? v.Substring(0, 57) + "…" : v; }
    }
}
