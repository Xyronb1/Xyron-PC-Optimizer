using System;
using System.Collections.Generic;
using System.Globalization;

namespace Xyron.Core
{
    public sealed class ServiceInfo
    {
        public int Start;          // 2 auto, 3 manual, 4 disabled
        public bool Delayed;
        public bool Running;
        public ServiceInfo Clone() { return new ServiceInfo { Start = Start, Delayed = Delayed, Running = Running }; }
    }

    public interface IServices
    {
        ServiceInfo Get(string name);
        void Configure(string name, int start, bool delayed);
        void Stop(string name);
        void Run(string name);
    }

    public interface IPower
    {
        Guid Active();
        bool Exists(Guid scheme);
        uint? Read(Guid scheme, Guid sub, Guid setting, bool ac);
        void Write(Guid scheme, Guid sub, Guid setting, bool ac, uint value);
        void SetActive(Guid scheme);
        void Duplicate(Guid source, Guid target, string name);
        void Delete(Guid scheme);
        bool? Hibernate();
        void SetHibernate(bool on);
    }

    /// <summary>Windows memory manager switches (Get-MMAgent). Null = could not be read.</summary>
    public interface IMemoryAgent
    {
        bool? Get(string feature);
        void Set(string feature, bool on);
    }

    public sealed class OsInfo
    {
        public int Build;
        public int Revision;
        public string EditionId = "";
        public string Display = "";
        public bool Is11 { get { return Build >= 22000; } }
        public string Name { get { return Is11 ? "Windows 11" : "Windows 10"; } }

        /// <summary>Editions where AllowTelemetry=0 is honoured.</summary>
        public bool IsEnterpriseClass
        {
            get
            {
                foreach (var s in new[] { "Enterprise", "Education", "IoTEnterprise", "Server" })
                    if (EditionId.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                return false;
            }
        }

        public static OsInfo Detect(IRegistryReader reg)
        {
            const string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            int build;
            int.TryParse(reg.Text(Hive.HKLM, key, "CurrentBuildNumber") ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture, out build);
            return new OsInfo
            {
                Build = build,
                Revision = (int)(reg.Dword(Hive.HKLM, key, "UBR") ?? 0),
                EditionId = reg.Text(Hive.HKLM, key, "EditionID") ?? "",
                Display = reg.Text(Hive.HKLM, key, "DisplayVersion") ?? reg.Text(Hive.HKLM, key, "ReleaseId") ?? ""
            };
        }
    }

    /// <summary>Everything the application may touch, behind interfaces.</summary>
    public sealed class Sys
    {
        public IRegistry Reg;
        public IServices Services;
        public IPower Power;
        public IMemoryAgent Memory;
        public OsInfo Os;
        public bool DryRun;
        public Func<DateTime> UtcNow = () => DateTime.UtcNow;
        public Action<string> Journal = _ => { };
    }

    // ---- in-memory versions: used by the dry-run mode and by the tests ----

    public sealed class OverlayServices : IServices
    {
        private readonly Func<string, ServiceInfo> _read;
        private readonly Action<string> _journal;
        private readonly Dictionary<string, ServiceInfo> _state = new Dictionary<string, ServiceInfo>(StringComparer.OrdinalIgnoreCase);

        public OverlayServices(Func<string, ServiceInfo> read, Action<string> journal = null)
        {
            _read = read;
            _journal = journal ?? (_ => { });
        }

        public ServiceInfo Get(string name)
        {
            ServiceInfo s;
            if (_state.TryGetValue(name, out s)) return s.Clone();
            return _read(name);
        }

        private ServiceInfo Edit(string name)
        {
            var s = Get(name);
            if (s == null) throw new InvalidOperationException("Service not found: " + name);
            _state[name] = s;
            return s;
        }

        public void Configure(string name, int start, bool delayed)
        {
            var s = Edit(name);
            s.Start = start;
            s.Delayed = delayed;
            _journal("SERVICE " + name + " start=" + start + (delayed ? " (delayed)" : ""));
        }

        public void Stop(string name) { Edit(name).Running = false; _journal("SERVICE " + name + " stop"); }
        public void Run(string name) { Edit(name).Running = true; _journal("SERVICE " + name + " start"); }
    }

    public sealed class OverlayPower : IPower
    {
        private readonly IPower _inner;
        private readonly Action<string> _journal;
        private readonly Dictionary<string, uint> _values = new Dictionary<string, uint>();
        private readonly Dictionary<Guid, Guid> _copies = new Dictionary<Guid, Guid>();
        private readonly HashSet<Guid> _deleted = new HashSet<Guid>();
        private Guid? _active;
        private bool? _hibernate;

        public OverlayPower(IPower inner, Action<string> journal = null)
        {
            _inner = inner;
            _journal = journal ?? (_ => { });
        }

        private static string Key(Guid s, Guid sub, Guid set, bool ac) { return s + "|" + sub + "|" + set + "|" + ac; }

        public Guid Active() { return _active ?? _inner.Active(); }
        public bool Exists(Guid scheme) { return !_deleted.Contains(scheme) && (_copies.ContainsKey(scheme) || _inner.Exists(scheme)); }

        public uint? Read(Guid scheme, Guid sub, Guid setting, bool ac)
        {
            uint v;
            if (_values.TryGetValue(Key(scheme, sub, setting, ac), out v)) return v;
            Guid src;
            return _copies.TryGetValue(scheme, out src) ? Read(src, sub, setting, ac) : _inner.Read(scheme, sub, setting, ac);
        }

        public void Write(Guid scheme, Guid sub, Guid setting, bool ac, uint value)
        {
            _values[Key(scheme, sub, setting, ac)] = value;
            _journal("POWER " + setting + (ac ? " AC" : " DC") + " = " + value);
        }

        public void SetActive(Guid scheme) { _active = scheme; _journal("POWER active plan = " + scheme); }

        public void Duplicate(Guid source, Guid target, string name)
        {
            _copies[target] = source;
            _deleted.Remove(target);
            _journal("POWER copy plan " + source + " -> " + target + " (" + name + ")");
        }

        public void Delete(Guid scheme) { _copies.Remove(scheme); _deleted.Add(scheme); _journal("POWER delete plan " + scheme); }
        public bool? Hibernate() { return _hibernate ?? _inner.Hibernate(); }
        public void SetHibernate(bool on) { _hibernate = on; _journal("POWER hibernate = " + (on ? "on" : "off")); }
    }

    public sealed class OverlayMemoryAgent : IMemoryAgent
    {
        private readonly Func<string, bool?> _read;
        private readonly Action<string> _journal;
        private readonly Dictionary<string, bool> _state = new Dictionary<string, bool>();

        public OverlayMemoryAgent(Func<string, bool?> read, Action<string> journal = null)
        {
            _read = read;
            _journal = journal ?? (_ => { });
        }

        public bool? Get(string feature)
        {
            bool b;
            return _state.TryGetValue(feature, out b) ? b : _read(feature);
        }

        public void Set(string feature, bool on) { _state[feature] = on; _journal("MMAGENT " + feature + " = " + on); }
    }
}
