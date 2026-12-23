using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace Xyron.Core
{
    /// <summary>
    /// Smallest reversible piece of a tweak. State is a plain string, "-" means "does not exist"
    /// and null means "could not be read".
    /// </summary>
    public abstract class Atom
    {
        public const string Absent = "-";

        public string P1 = "", P2 = "", P3 = "";
        public string Target;

        public abstract string Type { get; }
        public abstract string Read(Sys s);
        public abstract void Write(Sys s, string state);
        public virtual bool Matches(string current) { return current == Target; }
        public virtual string Missing(Sys s) { return null; }
        public virtual void AfterRestore(Sys s, string missing) { }
        public abstract string Describe();

        public string Key { get { return (Type + "|" + P1 + "|" + P2 + "|" + P3).ToLowerInvariant(); } }

        public static Atom Create(string type, string p1, string p2, string p3)
        {
            Atom a;
            switch (type)
            {
                case "reg": a = new RegAtom(); break;
                case "token": a = new TokenAtom(); break;
                case "bits": a = new BitsAtom(); break;
                case "tree": a = new TreeAtom(); break;
                case "svc": a = new ServiceAtom(); break;
                case "pwr": a = new PowerAtom(); break;
                case "plan": a = new PlanAtom(); break;
                case "hib": a = new HibernateAtom(); break;
                case "mma": a = new MemoryAtom(); break;
                default: throw new FormatException("Unknown record type: " + type);
            }
            a.P1 = p1 ?? ""; a.P2 = p2 ?? ""; a.P3 = p3 ?? "";
            return a;
        }
    }

    public abstract class RegistryAtom : Atom
    {
        public Hive Hive { get { return (Hive)Enum.Parse(typeof(Hive), P1); } set { P1 = value.ToString(); } }
        public override string Missing(Sys s) { return s.Reg.FirstMissing(Hive, P2); }

        public override void AfterRestore(Sys s, string missing)
        {
            if (!string.IsNullOrEmpty(missing)) s.Reg.PruneEmpty(Hive, P2, missing);
        }
    }

    public sealed class RegAtom : RegistryAtom
    {
        /// <summary>Windows behaves as if the target were set when the value is missing.</summary>
        public bool AbsentIsTarget;
        public Func<string, bool> Match;

        public override string Type { get { return "reg"; } }

        public override string Read(Sys s)
        {
            var d = s.Reg.GetValue(Hive, P2, P3);
            return d == null ? Absent : d.Encode();
        }

        public override void Write(Sys s, string state)
        {
            if (state == Absent)
            {
                if (s.Reg.GetValue(Hive, P2, P3) != null) s.Reg.DeleteValue(Hive, P2, P3);
            }
            else s.Reg.SetValue(Hive, P2, P3, RegData.Decode(state));
        }

        public override bool Matches(string current)
        {
            if (AbsentIsTarget && current == Absent) return true;
            return Match != null ? Match(current) : current == Target;
        }

        public override string Describe()
        {
            return P1 + "\\" + P2 + "  [" + (P3.Length == 0 ? "(default)" : P3) + "] = " + (Target == Absent ? "(—)" : Target);
        }
    }

    /// <summary>One "name=value;" pair inside a string value, so other pairs in the list survive.</summary>
    public sealed class TokenAtom : RegistryAtom
    {
        public override string Type { get { return "token"; } }
        private string ValueName { get { return P3.Split('|')[0]; } }
        private string Token { get { return P3.Split('|')[1]; } }

        private List<KeyValuePair<string, string>> Parse(Sys s)
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var part in (s.Reg.Text(Hive, P2, ValueName) ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = part.IndexOf('=');
                list.Add(i < 0 ? new KeyValuePair<string, string>(part, null) : new KeyValuePair<string, string>(part.Substring(0, i), part.Substring(i + 1)));
            }
            return list;
        }

        public override string Read(Sys s)
        {
            foreach (var kv in Parse(s))
                if (kv.Key.Equals(Token, StringComparison.OrdinalIgnoreCase)) return kv.Value ?? "";
            return Absent;
        }

        public override void Write(Sys s, string state)
        {
            var list = Parse(s);
            int at = list.FindIndex(x => x.Key.Equals(Token, StringComparison.OrdinalIgnoreCase));
            if (state == Absent) { if (at >= 0) list.RemoveAt(at); }
            else
            {
                var kv = new KeyValuePair<string, string>(Token, state);
                if (at >= 0) list[at] = kv; else list.Add(kv);
            }
            if (list.Count == 0)
            {
                if (s.Reg.GetValue(Hive, P2, ValueName) != null) s.Reg.DeleteValue(Hive, P2, ValueName);
                return;
            }
            s.Reg.SetValue(Hive, P2, ValueName, RegData.Str(string.Concat(list.Select(x => x.Value == null ? x.Key + ";" : x.Key + "=" + x.Value + ";"))));
        }

        public override string Describe() { return P1 + "\\" + P2 + "  [" + ValueName + "] " + Token + "=" + Target; }
    }

    /// <summary>Selected bits of a binary value (P3 = "name|hexmask"). Other bits are never touched.</summary>
    public sealed class BitsAtom : RegistryAtom
    {
        public override string Type { get { return "bits"; } }
        private string ValueName { get { return P3.Split('|')[0]; } }
        private byte[] Mask { get { return Hex.From(P3.Split('|')[1]); } }

        private byte[] Current(Sys s)
        {
            var d = s.Reg.GetValue(Hive, P2, ValueName);
            var b = d == null ? null : d.AsBytes();
            return b == null || b.Length < Mask.Length ? null : b;
        }

        public override string Read(Sys s)
        {
            var b = Current(s);
            return b == null ? null : Hex.To(Mask.Select((m, i) => (byte)(b[i] & m)).ToArray());
        }

        public override void Write(Sys s, string state)
        {
            var b = Current(s);
            if (b == null) throw new InvalidOperationException("Unexpected data in " + P2 + " [" + ValueName + "]");
            var bits = Hex.From(state);
            var r = (byte[])b.Clone();
            for (int i = 0; i < Mask.Length; i++) r[i] = (byte)((b[i] & ~Mask[i]) | (bits[i] & Mask[i]));
            s.Reg.SetValue(Hive, P2, ValueName, RegData.Bin(r));
        }

        public override string Describe() { return P1 + "\\" + P2 + "  [" + ValueName + "] mask " + P3.Split('|')[1] + " -> " + Target; }
    }

    /// <summary>A whole key that is removed; the complete content is kept for undo.</summary>
    public sealed class TreeAtom : RegistryAtom
    {
        public override string Type { get { return "tree"; } }

        public override string Read(Sys s)
        {
            return s.Reg.KeyExists(Hive, P2) ? "T:" + new JavaScriptSerializer().Serialize(Dump(s, P2, 0)) : Absent;
        }

        private Dictionary<string, object> Dump(Sys s, string path, int depth)
        {
            if (depth > 12) throw new InvalidOperationException("Registry key is too deep: " + path);
            var values = new Dictionary<string, object>();
            foreach (var n in s.Reg.ValueNames(Hive, path)) values["v" + n] = s.Reg.GetValue(Hive, path, n).Encode();
            var keys = new Dictionary<string, object>();
            foreach (var k in s.Reg.SubKeys(Hive, path)) keys["k" + k] = Dump(s, path + "\\" + k, depth + 1);
            return new Dictionary<string, object> { { "v", values }, { "k", keys } };
        }

        public override void Write(Sys s, string state)
        {
            if (state == Absent)
            {
                if (s.Reg.KeyExists(Hive, P2)) s.Reg.DeleteTree(Hive, P2);
                return;
            }
            Restore(s, P2, new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(state.Substring(2)));
        }

        private void Restore(Sys s, string path, Dictionary<string, object> node)
        {
            s.Reg.CreateKey(Hive, path);
            foreach (var kv in (Dictionary<string, object>)node["v"]) s.Reg.SetValue(Hive, path, kv.Key.Substring(1), RegData.Decode((string)kv.Value));
            foreach (var kv in (Dictionary<string, object>)node["k"]) Restore(s, path + "\\" + kv.Key.Substring(1), (Dictionary<string, object>)kv.Value);
        }

        public override string Describe() { return P1 + "\\" + P2 + "  (—)"; }
    }

    /// <summary>State: start|delayed|running.</summary>
    public sealed class ServiceAtom : Atom
    {
        public override string Type { get { return "svc"; } }

        public override string Read(Sys s)
        {
            var i = s.Services.Get(P1);
            return i == null ? Absent : i.Start + "|" + (i.Delayed ? 1 : 0) + "|" + (i.Running ? 1 : 0);
        }

        public override void Write(Sys s, string state)
        {
            if (state == Absent) return;
            var p = state.Split('|');
            int start = int.Parse(p[0], CultureInfo.InvariantCulture);
            s.Services.Configure(P1, start, p[1] == "1");
            var now = s.Services.Get(P1);
            if (start == 4 && now != null && now.Running) s.Services.Stop(P1);
            else if (p[2] == "1" && now != null && !now.Running) s.Services.Run(P1);
        }

        public override bool Matches(string current) { return current != null && current != Absent && current.Split('|')[0] == Target.Split('|')[0]; }
        public override string Describe() { return "service " + P1 + "  start=" + Target.Split('|')[0]; }
    }

    /// <summary>One index in a power plan. P1 = plan, P2 = sub group, P3 = setting|AC or setting|DC.</summary>
    public sealed class PowerAtom : Atom
    {
        public override string Type { get { return "pwr"; } }
        private Guid Setting { get { return new Guid(P3.Split('|')[0]); } }
        private bool Ac { get { return P3.EndsWith("|AC", StringComparison.OrdinalIgnoreCase); } }

        public override string Read(Sys s)
        {
            var v = s.Power.Read(new Guid(P1), new Guid(P2), Setting, Ac);
            return v == null ? null : v.Value.ToString(CultureInfo.InvariantCulture);
        }

        public override void Write(Sys s, string state)
        {
            var scheme = new Guid(P1);
            if (!s.Power.Exists(scheme)) return; // plan was removed since then, nothing to restore
            s.Power.Write(scheme, new Guid(P2), Setting, Ac, uint.Parse(state, CultureInfo.InvariantCulture));
            if (s.Power.Active() == scheme) s.Power.SetActive(scheme);
        }

        public override string Describe() { return "powercfg " + P3 + " = " + Target; }
    }

    /// <summary>Creates and activates the separate "Xyron" plan; existing plans stay untouched. State: active plan|plan exists.</summary>
    public sealed class PlanAtom : Atom
    {
        public static readonly Guid Ours = new Guid("b7f0c5a2-6d1e-4c58-9a43-58595230f001");
        public static readonly Guid Ultimate = new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61");
        public static readonly Guid High = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        public static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");

        // sub group, setting, value for AC only: battery behaviour is left alone on purpose.
        private static readonly object[][] AcValues =
        {
            new object[] { PowerIds.Disk, PowerIds.DiskIdle, 0u },
            new object[] { PowerIds.Usb, PowerIds.UsbSuspend, 0u },
            new object[] { PowerIds.Pcie, PowerIds.Aspm, 0u },
            new object[] { PowerIds.Cpu, PowerIds.CpuMax, 100u },
            new object[] { PowerIds.Cpu, PowerIds.CoreParkMin, 100u },
            new object[] { PowerIds.Cpu, PowerIds.Cooling, 1u },
            new object[] { PowerIds.Wifi, PowerIds.WifiSaving, 0u }
        };

        public override string Type { get { return "plan"; } }
        public override string Read(Sys s) { return s.Power.Active() + "|" + (s.Power.Exists(Ours) ? 1 : 0); }
        public override bool Matches(string current) { return current != null && current.StartsWith(Ours.ToString(), StringComparison.OrdinalIgnoreCase); }

        public override void Write(Sys s, string state)
        {
            if (state == Target && Target != null) { Install(s); return; }
            var p = state.Split('|');
            var old = new Guid(p[0]);
            s.Power.SetActive(s.Power.Exists(old) ? old : Balanced);
            if (p[1] == "0" && s.Power.Exists(Ours)) s.Power.Delete(Ours);
        }

        private static void Install(Sys s)
        {
            if (!s.Power.Exists(Ours))
            {
                Exception last = null;
                bool done = false;
                foreach (var src in new[] { Ultimate, High, Balanced })
                {
                    try { s.Power.Duplicate(src, Ours, "Xyron Performance"); done = true; break; }
                    catch (Exception ex) { last = ex; }
                }
                if (!done) throw last;
            }
            foreach (var v in AcValues)
            {
                // Settings that this hardware does not expose are skipped.
                if (s.Power.Read(Ours, (Guid)v[0], (Guid)v[1], true) == null) continue;
                s.Power.Write(Ours, (Guid)v[0], (Guid)v[1], true, (uint)v[2]);
            }
            s.Power.SetActive(Ours);
        }

        public override string Describe() { return "power plan " + Ours + " (copy of Ultimate / High performance)"; }
    }

    public static class PowerIds
    {
        public static readonly Guid Disk = new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442");
        public static readonly Guid DiskIdle = new Guid("6738e2c4-e8a5-4a42-b16a-e040e769756e");
        public static readonly Guid Usb = new Guid("2a737441-1930-4402-8d77-b2bebba308a3");
        public static readonly Guid UsbSuspend = new Guid("48e6b7a6-50f5-4782-a5d4-53bb8f07e226");
        public static readonly Guid Pcie = new Guid("501a4d13-42af-4429-9fd1-a8218c268e20");
        public static readonly Guid Aspm = new Guid("ee12f906-d277-404b-b6da-e5fa1a576df5");
        public static readonly Guid Cpu = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        public static readonly Guid CpuMax = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec");
        public static readonly Guid CoreParkMin = new Guid("0cc5b647-c1df-4637-891a-dec35c318583");
        public static readonly Guid Cooling = new Guid("94d3a615-a899-4ac5-ae2b-e4d8f634367f");
        public static readonly Guid Wifi = new Guid("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1");
        public static readonly Guid WifiSaving = new Guid("12bbebe6-58d6-4636-95bb-3217ef867c1a");
        public static readonly Guid Sleep = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        public static readonly Guid WakeTimers = new Guid("bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d");
    }

    public sealed class HibernateAtom : Atom
    {
        public override string Type { get { return "hib"; } }
        public override string Read(Sys s) { var h = s.Power.Hibernate(); return h == null ? null : h.Value ? "1" : "0"; }
        public override void Write(Sys s, string state) { s.Power.SetHibernate(state == "1"); }
        public override string Describe() { return "powercfg /hibernate " + (Target == "1" ? "on" : "off"); }
    }

    public sealed class MemoryAtom : Atom
    {
        public override string Type { get { return "mma"; } }
        public override string Read(Sys s) { var b = s.Memory.Get(P1); return b == null ? null : b.Value ? "1" : "0"; }
        public override void Write(Sys s, string state) { s.Memory.Set(P1, state == "1"); }
        public override string Describe() { return "MMAgent " + P1 + " = " + (Target == "1" ? "on" : "off"); }
    }
}
