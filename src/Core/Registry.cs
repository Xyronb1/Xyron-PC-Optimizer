using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace Xyron.Core
{
    public enum Hive { HKLM, HKCU }

    /// <summary>One registry value. Encodes to a single string so it can be stored in the backup file.</summary>
    public sealed class RegData
    {
        public readonly RegistryValueKind Kind;
        public readonly object Value;

        public RegData(RegistryValueKind kind, object value) { Kind = kind; Value = value; }

        public static RegData Dword(uint v) { return new RegData(RegistryValueKind.DWord, v); }
        public static RegData Str(string v) { return new RegData(RegistryValueKind.String, v); }
        public static RegData Expand(string v) { return new RegData(RegistryValueKind.ExpandString, v); }
        public static RegData Bin(byte[] v) { return new RegData(RegistryValueKind.Binary, v); }

        public string Encode()
        {
            switch (Kind)
            {
                case RegistryValueKind.DWord: return "D:" + Convert.ToUInt32(Value).ToString(CultureInfo.InvariantCulture);
                case RegistryValueKind.QWord: return "Q:" + Convert.ToUInt64(Value).ToString(CultureInfo.InvariantCulture);
                case RegistryValueKind.String: return "S:" + (string)Value;
                case RegistryValueKind.ExpandString: return "E:" + (string)Value;
                case RegistryValueKind.MultiString:
                    return "M:" + string.Join(",", ((string[])Value).Select(x => Convert.ToBase64String(Encoding.UTF8.GetBytes(x))));
                case RegistryValueKind.Binary: return "B:" + Hex.To((byte[])Value);
                default: return "N:" + Hex.To(Value as byte[] ?? new byte[0]);
            }
        }

        public static RegData Decode(string s)
        {
            if (s == null || s.Length < 2 || s[1] != ':') throw new FormatException("Unreadable registry record: " + s);
            string body = s.Substring(2);
            switch (s[0])
            {
                case 'D': return Dword(uint.Parse(body, CultureInfo.InvariantCulture));
                case 'Q': return new RegData(RegistryValueKind.QWord, ulong.Parse(body, CultureInfo.InvariantCulture));
                case 'S': return Str(body);
                case 'E': return Expand(body);
                case 'M':
                    return new RegData(RegistryValueKind.MultiString, body.Length == 0
                        ? new string[0]
                        : body.Split(',').Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x))).ToArray());
                case 'B': return Bin(Hex.From(body));
                case 'N': return new RegData(RegistryValueKind.None, Hex.From(body));
                default: throw new FormatException("Unknown registry kind: " + s[0]);
            }
        }

        /// <summary>Value as plain text, or null when it is not a string.</summary>
        public string AsText() { return Value as string; }
        public uint? AsDword() { return Kind == RegistryValueKind.DWord ? (uint?)Convert.ToUInt32(Value) : null; }
        public byte[] AsBytes() { return Kind == RegistryValueKind.Binary ? (byte[])Value : null; }
    }

    public static class Hex
    {
        public static string To(byte[] b) { return BitConverter.ToString(b).Replace("-", ""); }

        public static byte[] From(string s)
        {
            if (s.Length % 2 != 0) throw new FormatException("Odd hex length");
            var r = new byte[s.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = byte.Parse(s.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return r;
        }
    }

    public interface IRegistryReader
    {
        RegData GetValue(Hive hive, string path, string name);
        bool KeyExists(Hive hive, string path);
        string[] SubKeys(Hive hive, string path);
        string[] ValueNames(Hive hive, string path);
    }

    public interface IRegistry : IRegistryReader
    {
        void SetValue(Hive hive, string path, string name, RegData data);
        void DeleteValue(Hive hive, string path, string name);
        void CreateKey(Hive hive, string path);
        void DeleteTree(Hive hive, string path);
    }

    public sealed class EmptyRegistry : IRegistryReader
    {
        public RegData GetValue(Hive hive, string path, string name) { return null; }
        public bool KeyExists(Hive hive, string path) { return false; }
        public string[] SubKeys(Hive hive, string path) { return new string[0]; }
        public string[] ValueNames(Hive hive, string path) { return new string[0]; }
    }

    /// <summary>
    /// Keeps every write in memory on top of a read-only source. Dry-run uses it over the real registry,
    /// the tests use it over an empty one, so both run exactly the same code.
    /// </summary>
    public sealed class OverlayRegistry : IRegistry
    {
        private readonly IRegistryReader _inner;
        private readonly Action<string> _journal;
        private readonly Dictionary<string, RegData> _values = new Dictionary<string, RegData>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _created = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _cut = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new object();

        public OverlayRegistry(IRegistryReader inner, Action<string> journal = null)
        {
            _inner = inner;
            _journal = journal ?? (_ => { });
        }

        private static string K(Hive h, string path) { return h + "\\" + path.Trim('\\'); }
        private static string V(Hive h, string path, string name) { return K(h, path) + "\0" + (name ?? ""); }

        private bool IsCut(string key)
        {
            for (string k = key; ;)
            {
                if (_cut.Contains(k)) return true;
                int i = k.LastIndexOf('\\');
                if (i < 0) return false;
                k = k.Substring(0, i);
            }
        }

        public RegData GetValue(Hive hive, string path, string name)
        {
            lock (_lock)
            {
                RegData d;
                if (_values.TryGetValue(V(hive, path, name), out d)) return d;
                return IsCut(K(hive, path)) ? null : _inner.GetValue(hive, path, name);
            }
        }

        public bool KeyExists(Hive hive, string path)
        {
            lock (_lock)
            {
                string k = K(hive, path);
                return _created.Contains(k) || (!IsCut(k) && _inner.KeyExists(hive, path));
            }
        }

        public string[] SubKeys(Hive hive, string path)
        {
            lock (_lock)
            {
                string k = K(hive, path);
                var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                if (!IsCut(k))
                    foreach (var n in _inner.SubKeys(hive, path))
                        if (!_cut.Contains(k + "\\" + n)) names.Add(n);
                string prefix = k + "\\";
                foreach (var c in _created)
                    if (c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && c.IndexOf('\\', prefix.Length) < 0)
                        names.Add(c.Substring(prefix.Length));
                return names.ToArray();
            }
        }

        public string[] ValueNames(Hive hive, string path)
        {
            lock (_lock)
            {
                string k = K(hive, path);
                var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                if (!IsCut(k)) foreach (var n in _inner.ValueNames(hive, path)) names.Add(n);
                string prefix = k + "\0";
                foreach (var kv in _values)
                {
                    if (!kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    string n = kv.Key.Substring(prefix.Length);
                    if (kv.Value == null) names.Remove(n); else names.Add(n);
                }
                return names.ToArray();
            }
        }

        public void SetValue(Hive hive, string path, string name, RegData data)
        {
            lock (_lock)
            {
                CreateKeyCore(hive, path);
                _values[V(hive, path, name)] = RegData.Decode(data.Encode());
            }
            _journal("SET " + K(hive, path) + " [" + (string.IsNullOrEmpty(name) ? "(default)" : name) + "] = " + data.Encode());
        }

        public void DeleteValue(Hive hive, string path, string name)
        {
            lock (_lock) { _values[V(hive, path, name)] = null; }
            _journal("DELETE VALUE " + K(hive, path) + " [" + (string.IsNullOrEmpty(name) ? "(default)" : name) + "]");
        }

        public void CreateKey(Hive hive, string path)
        {
            lock (_lock) { CreateKeyCore(hive, path); }
        }

        private void CreateKeyCore(Hive hive, string path)
        {
            string k = K(hive, path);
            while (k.IndexOf('\\') > 0)
            {
                _created.Add(k);
                k = k.Substring(0, k.LastIndexOf('\\'));
            }
        }

        public void DeleteTree(Hive hive, string path)
        {
            lock (_lock)
            {
                string k = K(hive, path);
                string sub = k + "\\";
                foreach (var v in _values.Keys.Where(x => x.StartsWith(sub, StringComparison.OrdinalIgnoreCase)
                                                       || x.StartsWith(k + "\0", StringComparison.OrdinalIgnoreCase)).ToList())
                    _values.Remove(v);
                _created.RemoveWhere(x => x.Equals(k, StringComparison.OrdinalIgnoreCase) || x.StartsWith(sub, StringComparison.OrdinalIgnoreCase));
                _cut.Add(k);
            }
            _journal("DELETE KEY " + K(hive, path));
        }
    }

    public static class RegistryExtensions
    {
        /// <summary>Topmost ancestor (or the key itself) that does not exist yet; null when the key exists.</summary>
        public static string FirstMissing(this IRegistryReader reg, Hive hive, string path)
        {
            string missing = null;
            string p = path.Trim('\\');
            while (p.Length > 0 && !reg.KeyExists(hive, p))
            {
                missing = p;
                int i = p.LastIndexOf('\\');
                if (i < 0) break;
                p = p.Substring(0, i);
            }
            return missing;
        }

        /// <summary>Removes empty keys from <paramref name="path"/> up to and including <paramref name="top"/>.</summary>
        public static void PruneEmpty(this IRegistry reg, Hive hive, string path, string top)
        {
            string p = path.Trim('\\');
            while (p.Length >= top.Length && p.StartsWith(top, StringComparison.OrdinalIgnoreCase))
            {
                if (reg.KeyExists(hive, p))
                {
                    if (reg.SubKeys(hive, p).Length > 0 || reg.ValueNames(hive, p).Length > 0) return;
                    reg.DeleteTree(hive, p);
                }
                int i = p.LastIndexOf('\\');
                if (i < 0) return;
                p = p.Substring(0, i);
            }
        }

        public static uint? Dword(this IRegistryReader reg, Hive hive, string path, string name)
        {
            var d = reg.GetValue(hive, path, name);
            return d == null ? null : d.AsDword();
        }

        public static string Text(this IRegistryReader reg, Hive hive, string path, string name)
        {
            var d = reg.GetValue(hive, path, name);
            return d == null ? null : d.AsText();
        }
    }
}
