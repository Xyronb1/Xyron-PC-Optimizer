using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Xyron.Core
{
    public enum Category { Performance, Gaming, Power, Look, Taskbar, Explorer, Privacy, Input, Network, Updates, Services }
    public enum Importance { Essential, Optional }
    public enum Restart { None, SignOut, Reboot }
    public enum TweakState { Unknown, Unsupported, NotApplied, Partial, Applied }

    /// <summary>Text in the three interface languages.</summary>
    public sealed class Tri
    {
        public readonly string Tr, En, Ru;
        public Tri(string tr, string en, string ru) { Tr = tr; En = en; Ru = ru; }
        public string this[string lang] { get { return lang == "ru" ? Ru : lang == "en" ? En : Tr; } }
        public IEnumerable<string> All { get { yield return Tr; yield return En; yield return Ru; } }
    }

    public sealed class Tweak
    {
        public string Id;
        public Category Category;
        public Importance Importance;
        public Restart Restart;
        public Tri Title, What, Side;
        public int MinBuild, MaxBuild = int.MaxValue;
        public bool Risky;             // never picked by "select important"
        public string Source = "";     // original file(s), used by the report
        public Tri[] Choices;
        public int DefaultChoice;
        public Tri MissingReason;      // shown when Build returns nothing on this machine
        public readonly List<Func<Sys, int, IEnumerable<Atom>>> Builders = new List<Func<Sys, int, IEnumerable<Atom>>>();

        public List<Atom> Build(Sys s, int choice) { return Builders.SelectMany(b => b(s, choice)).ToList(); }
        public bool FitsOs(OsInfo os) { return os.Build >= MinBuild && os.Build <= MaxBuild; }
    }

    public sealed class RecordItem
    {
        public string type { get; set; }
        public string p1 { get; set; }
        public string p2 { get; set; }
        public string p3 { get; set; }
        public string old { get; set; }
        public string now { get; set; }
        public string missing { get; set; }
        public RecordItem Copy() { return (RecordItem)MemberwiseClone(); }
    }

    public sealed class Record
    {
        public string tweak { get; set; }
        public string utc { get; set; }
        public int choice { get; set; }
        public List<RecordItem> items { get; set; }
    }

    public sealed class BackupFile
    {
        public int version { get; set; }
        public List<Record> records { get; set; }
    }

    /// <summary>Old values, written to disk before the first change. A null path keeps everything in memory (dry-run, tests).</summary>
    public sealed class BackupStore
    {
        private readonly string _path;
        private readonly Dictionary<string, Record> _records = new Dictionary<string, Record>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Set when an unreadable backup file had to be put aside.</summary>
        public string CorruptCopy { get; private set; }

        public BackupStore(string path)
        {
            _path = path;
            if (_path == null || !File.Exists(_path)) return;
            if (Load(_path)) return;
            CorruptCopy = _path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 4);
            File.Copy(_path, CorruptCopy, false);
            // The copy from one save earlier is better than nothing; at most the newest change is missing in it.
            Recovered = File.Exists(_path + ".bak") && Load(_path + ".bak");
            if (Recovered) File.Copy(_path + ".bak", _path, true); // so that the next save does not replace the good copy with the damaged file
        }

        /// <summary>True when the damaged file could be replaced by the previous copy.</summary>
        public bool Recovered { get; private set; }

        private bool Load(string file)
        {
            try
            {
                var f = Json().Deserialize<BackupFile>(File.ReadAllText(file, Encoding.UTF8));
                if (f == null || f.version != 1 || f.records == null || f.records.Any(r => r == null || r.tweak == null || r.items == null)) return false;
                foreach (var r in f.records) _records[r.tweak] = r;
                return true;
            }
            catch (Exception ex) when (ex is FormatException || ex is ArgumentException || ex is InvalidOperationException) { return false; }
        }

        private static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 }; }

        public Record Get(string id) { lock (_records) { Record r; return _records.TryGetValue(id, out r) ? r : null; } }
        public IEnumerable<Record> All { get { lock (_records) return _records.Values.OrderByDescending(r => r.utc, StringComparer.Ordinal).ToList(); } }

        public void Put(Record r) { lock (_records) { _records[r.tweak] = r; Save(); } }
        public void Remove(string id) { lock (_records) { if (_records.Remove(id)) Save(); } }

        private void Save()
        {
            if (_path == null) return;
            string json = Json().Serialize(new BackupFile { version = 1, records = _records.Values.ToList() });
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            string tmp = _path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(json);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(_path)) File.Replace(tmp, _path, _path + ".bak"); else File.Move(tmp, _path);
        }
    }

    public sealed class OpResult
    {
        public bool Ok;
        public string Error;
        public static OpResult Success() { return new OpResult { Ok = true }; }
        public static OpResult Fail(string e) { return new OpResult { Error = e }; }
    }

    public sealed class Engine
    {
        public readonly Sys Sys;
        public readonly BackupStore Store;
        private readonly object _lock = new object();

        public Engine(Sys sys, BackupStore store) { Sys = sys; Store = store; }

        public TweakState GetState(Tweak t)
        {
            if (!t.FitsOs(Sys.Os)) return TweakState.Unsupported;
            lock (_lock)
            {
                var rec = Store.Get(t.Id);
                List<Atom> atoms;
                try { atoms = t.Build(Sys, rec == null ? t.DefaultChoice : rec.choice); }
                catch (Exception) { return TweakState.Unknown; }
                if (atoms.Count == 0) return rec == null ? TweakState.Unsupported : TweakState.Partial;

                int yes = 0, no = 0;
                foreach (var a in atoms)
                {
                    string cur;
                    try { cur = a.Read(Sys); } catch (Exception) { return TweakState.Unknown; }
                    if (cur == null) return TweakState.Unknown;
                    if (a.Matches(cur)) yes++; else no++;
                }
                return no == 0 ? TweakState.Applied : yes == 0 ? TweakState.NotApplied : TweakState.Partial;
            }
        }

        public bool CanUndo(Tweak t) { return Store.Get(t.Id) != null; }

        /// <summary>Saves old values, then writes. If any write fails, everything done in this call is rolled back.</summary>
        public OpResult Apply(Tweak t, int choice)
        {
            if (!t.FitsOs(Sys.Os)) return OpResult.Fail("unsupported");
            lock (_lock)
            {
                Record before = Store.Get(t.Id);
                var written = new List<KeyValuePair<Atom, string>>();
                var missing = new Dictionary<Atom, string>();
                try
                {
                    var atoms = t.Build(Sys, choice);
                    if (atoms.Count == 0) return OpResult.Fail("unsupported");

                    var current = new Dictionary<Atom, string>();
                    foreach (var a in atoms)
                    {
                        string cur = a.Read(Sys);
                        if (cur == null) return OpResult.Fail("unreadable: " + a.Describe());
                        current[a] = cur;
                        missing[a] = a.Missing(Sys);
                    }

                    // Keep the very first old value: applying twice must not overwrite it with our own value.
                    var items = before == null ? new List<RecordItem>() : before.items.Select(i => i.Copy()).ToList();
                    foreach (var a in atoms)
                    {
                        var known = items.FirstOrDefault(i => KeyOf(i) == a.Key);
                        if (known != null) { known.now = a.Target; continue; }
                        items.Add(new RecordItem { type = a.Type, p1 = a.P1, p2 = a.P2, p3 = a.P3, old = current[a], now = a.Target, missing = missing[a] });
                    }
                    Store.Put(new Record { tweak = t.Id, utc = Sys.UtcNow().ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture), choice = choice, items = items });

                    foreach (var a in atoms)
                    {
                        if (current[a] == a.Target) continue;
                        written.Add(new KeyValuePair<Atom, string>(a, current[a])); // listed first: a write may fail half way
                        a.Write(Sys, a.Target);
                    }
                    return OpResult.Success();
                }
                catch (Exception ex)
                {
                    var stuck = new List<string>();
                    foreach (var w in Enumerable.Reverse(written))
                    {
                        try { w.Key.Write(Sys, w.Value); w.Key.AfterRestore(Sys, missing[w.Key]); }
                        catch (Exception) { stuck.Add(w.Key.Describe()); }
                    }
                    if (stuck.Count == 0)
                    {
                        try { if (before == null) Store.Remove(t.Id); else Store.Put(before); } catch (Exception) { }
                        return OpResult.Fail(Short(ex));
                    }
                    // Record stays on disk so that Undo can be tried again.
                    return OpResult.Fail(Short(ex) + " | " + string.Join("; ", stuck));
                }
            }
        }

        /// <summary>Restores the recorded values. Items that fail stay in the record.</summary>
        public OpResult Undo(string tweakId)
        {
            lock (_lock)
            {
                var rec = Store.Get(tweakId);
                if (rec == null) return OpResult.Fail("no-record");
                var left = new List<RecordItem>();
                var errors = new List<string>();
                foreach (var i in Enumerable.Reverse(rec.items))
                {
                    try
                    {
                        var a = Atom.Create(i.type, i.p1, i.p2, i.p3);
                        a.Write(Sys, i.old);
                        a.AfterRestore(Sys, i.missing);
                    }
                    catch (Exception ex)
                    {
                        left.Insert(0, i);
                        errors.Add(Short(ex));
                    }
                }
                try
                {
                    if (left.Count == 0) Store.Remove(tweakId);
                    else Store.Put(new Record { tweak = rec.tweak, utc = rec.utc, choice = rec.choice, items = left });
                }
                catch (Exception ex) { errors.Add(Short(ex)); }
                return errors.Count == 0 ? OpResult.Success() : OpResult.Fail(string.Join("; ", errors.Distinct()));
            }
        }

        private static string KeyOf(RecordItem i) { return (i.type + "|" + i.p1 + "|" + i.p2 + "|" + i.p3).ToLowerInvariant(); }
        private static string Short(Exception ex) { return ex.Message.Split('\r', '\n')[0]; }
    }
}
