using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xyron.Core;

namespace Xyron.Tests
{
    public sealed class Fail : Exception { public Fail(string m) : base(m) { } }

    public static class Check
    {
        public static void True(bool b, string what) { if (!b) throw new Fail(what); }
        public static void Same<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Fail(what + ": expected <" + expected + ">, got <" + actual + ">");
        }
        public static void Throws<T>(Action a, string what) where T : Exception
        {
            try { a(); } catch (T) { return; }
            throw new Fail(what + ": no " + typeof(T).Name);
        }
    }

    public sealed class FakePower : IPower
    {
        public Guid Current = PlanAtom.Balanced;
        public readonly HashSet<Guid> Plans = new HashSet<Guid> { PlanAtom.Balanced, PlanAtom.High };
        public bool Hiber = true;
        public Guid Active() { return Current; }
        public bool Exists(Guid s) { return Plans.Contains(s); }
        public uint? Read(Guid scheme, Guid sub, Guid setting, bool ac) { return 7; }
        public void Write(Guid scheme, Guid sub, Guid setting, bool ac, uint value) { throw new NotSupportedException(); }
        public void SetActive(Guid s) { throw new NotSupportedException(); }
        public void Duplicate(Guid a, Guid b, string n) { throw new NotSupportedException(); }
        public void Delete(Guid s) { throw new NotSupportedException(); }
        public bool? Hibernate() { return Hiber; }
        public void SetHibernate(bool on) { throw new NotSupportedException(); }
    }

    /// <summary>Registry that fails on the n-th write, to test the rollback.</summary>
    public sealed class FlakyRegistry : IRegistry
    {
        private readonly IRegistry _inner;
        public int FailAt = int.MaxValue;
        private int _writes;
        public FlakyRegistry(IRegistry inner) { _inner = inner; }
        public RegData GetValue(Hive h, string p, string n) { return _inner.GetValue(h, p, n); }
        public bool KeyExists(Hive h, string p) { return _inner.KeyExists(h, p); }
        public string[] SubKeys(Hive h, string p) { return _inner.SubKeys(h, p); }
        public string[] ValueNames(Hive h, string p) { return _inner.ValueNames(h, p); }
        private void Tick() { if (++_writes == FailAt) throw new UnauthorizedAccessException("Access denied (test)"); }
        public void SetValue(Hive h, string p, string n, RegData d) { Tick(); _inner.SetValue(h, p, n, d); }
        public void DeleteValue(Hive h, string p, string n) { Tick(); _inner.DeleteValue(h, p, n); }
        public void CreateKey(Hive h, string p) { _inner.CreateKey(h, p); }
        public void DeleteTree(Hive h, string p) { _inner.DeleteTree(h, p); }
    }

    public sealed class FakePc
    {
        public Sys Sys;
        public Engine Engine;
        public OverlayRegistry Raw;
        public readonly List<string> Journal = new List<string>();
        public DateTime Now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

        public static readonly string[] ServiceNames =
        {
            "DiagTrack", "Fax", "MapsBroker", "RetailDemo", "SysMain", "WSearch", "Spooler", "XblAuthManager", "XblGameSave", "XboxNetApiSvc", "XboxGipSvc",
            "wuauserv", "WinDefend", "DellTechHub", "SupportAssistAgent"
        };

        public FakePc(int build, string edition = "Professional", string backup = null)
        {
            Raw = new OverlayRegistry(new EmptyRegistry(), Journal.Add);
            Seed();
            Journal.Clear();
            Sys = new Sys
            {
                Reg = new GuardedRegistry(Raw),
                Services = new GuardedServices(new OverlayServices(n => ServiceNames.Contains(n) ? new ServiceInfo { Start = 2, Delayed = n == "MapsBroker", Running = n != "Fax" } : null, Journal.Add)),
                Power = new OverlayPower(new FakePower(), Journal.Add),
                Memory = new OverlayMemoryAgent(f => true, Journal.Add),
                Os = new OsInfo { Build = build, EditionId = edition, Display = "test" },
                UtcNow = () => Now
            };
            Engine = new Engine(Sys, new BackupStore(backup));
        }

        private void Set(Hive h, string p, string n, string v) { Raw.SetValue(h, p, n, RegData.Decode(v)); }

        private void Seed()
        {
            const string cls = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\";
            const string net = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\";
            const string en = @"SYSTEM\CurrentControlSet\Enum\";
            Set(Hive.HKLM, cls + "0000", "MatchingDeviceId", @"S:pci\ven_10de&dev_2684");
            Set(Hive.HKLM, cls + "0000", "DriverDesc", "S:NVIDIA Test");
            Set(Hive.HKLM, cls + "0001", "MatchingDeviceId", @"S:PCI\VEN_1002&DEV_164E");
            Set(Hive.HKLM, cls + "0001", "DriverDesc", "S:AMD Test");
            Set(Hive.HKLM, cls + "0002", "MatchingDeviceId", @"S:root\basicdisplay");
            foreach (var n in new[] { "*EEE", "*FlowControl", "*InterruptModeration", "EnableGreenEthernet", "GigaLite", "PowerSavingMode", "*WakeOnMagicPacket", "*WakeOnPattern", "AdvancedEEE", "ULPMode", "EEELinkAdvertisement", "*SelectiveSuspend" })
                Set(Hive.HKLM, net + "0001", n, "S:1");
            Set(Hive.HKLM, net + "0001", "MatchingDeviceId", @"S:pci\ven_8086&dev_15f3");
            string gpu = en + @"PCI\VEN_10DE&DEV_2684\4&1";
            Set(Hive.HKLM, gpu, "ClassGUID", "S:{4d36e968-e325-11ce-bfc1-08002be10318}");
            Set(Hive.HKLM, gpu + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties", "MSISupported", "D:0");
            foreach (var n in new[] { "EnhancedPowerManagementEnabled", "SelectiveSuspendOn", "AllowIdleIrpInD3", "SelectiveSuspendEnabled", "DeviceSelectiveSuspended", "WaitWakeEnabled" })
                Set(Hive.HKLM, en + @"USB\VID_046D&PID_C08B\1\Device Parameters", n, "D:1");
            Set(Hive.HKLM, en + @"HID\VID_046D&PID_C08B\1\Device Parameters", "SelectiveSuspendEnabled", "B:01");
            Set(Hive.HKLM, en + @"SCSI\Disk&Ven_NVMe\1\Device Parameters\Disk", "UserWriteCacheSetting", "D:1");
            Set(Hive.HKLM, @"SYSTEM\CurrentControlSet\Control\Keyboard Layout", "Scancode Map", "B:0000000000000000020000003A00460000000000");

            Set(Hive.HKCU, @"Control Panel\Desktop", "UserPreferencesMask", "B:9E3E078012000000");
            Set(Hive.HKCU, @"Control Panel\Desktop", "MenuShowDelay", "S:400");
            Set(Hive.HKCU, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "S:1");
            Set(Hive.HKCU, @"Control Panel\Mouse", "MouseSpeed", "S:1");
            Set(Hive.HKCU, @"Control Panel\Accessibility\StickyKeys", "Flags", "S:510");
            Set(Hive.HKCU, @"AppEvents\Schemes", "", "S:.Default");
            Set(Hive.HKCU, @"AppEvents\Schemes\Apps\.Default\Ding\.Current", "", @"E:%SystemRoot%\media\ding.wav");
            Set(Hive.HKCU, @"AppEvents\Schemes\Apps\Explorer\Empty\.Current", "", @"S:C:\x.wav");
            Set(Hive.HKCU, @"Control Panel\NotifyIconSettings\123", "ExecutablePath", "S:x.exe");
            Set(Hive.HKCU, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", "S:VRROptimizeEnable=0;Other=5;");
            Set(Hive.HKCU, @"Software\Policies\Microsoft\Edge", "KeepMe", "D:42");
            Set(Hive.HKLM, @"SOFTWARE\Policies\Microsoft\Edge", "KeepMe", "D:42");
            foreach (var k in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion", @"SYSTEM\CurrentControlSet\Control" }) Raw.CreateKey(Hive.HKLM, k);
            Raw.CreateKey(Hive.HKCU, B.Adv);
            foreach (var k in new[] { @"54533251-82be-4824-96c1-47b60b740d00\0cc5b647-c1df-4637-891a-dec35c318583", @"2a737441-1930-4402-8d77-b2bebba308a3\0853a681-27c8-4100-a2fd-82013e970683" })
                Set(Hive.HKLM, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\" + k, "Attributes", "D:1");
        }

        private static class B { public const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"; }

        /// <summary>Whole machine state as text.</summary>
        public string Dump(bool emptyKeys = true)
        {
            var sb = new StringBuilder();
            foreach (Hive h in new[] { Hive.HKLM, Hive.HKCU })
                foreach (var top in new[] { "SOFTWARE", "SYSTEM", "Control Panel", "AppEvents", "Keyboard Layout", "Environment" })
                    if (Sys.Reg.KeyExists(h, top)) Walk(sb, h, top, emptyKeys);
            foreach (var n in ServiceNames) { var i = Sys.Services.Get(n); sb.Append(n + "=" + i.Start + i.Delayed + i.Running + "\n"); }
            sb.Append(Sys.Power.Active() + " " + Sys.Power.Exists(PlanAtom.Ours) + " " + Sys.Power.Hibernate() + "\n");
            foreach (var plan in new[] { PlanAtom.Balanced, PlanAtom.High })
                foreach (var f in typeof(PowerIds).GetFields()) foreach (var g in typeof(PowerIds).GetFields()) sb.Append(Sys.Power.Read(plan, (Guid)f.GetValue(null), (Guid)g.GetValue(null), true));
            sb.Append(Sys.Memory.Get("MemoryCompression") + " " + Sys.Memory.Get("PageCombining"));
            return sb.ToString();
        }

        private void Walk(StringBuilder sb, Hive h, string p, bool emptyKeys)
        {
            if (emptyKeys) sb.Append(h + "\\" + p.ToLowerInvariant() + "\n");
            foreach (var n in Sys.Reg.ValueNames(h, p)) sb.Append(h + "\\" + p.ToLowerInvariant() + " [" + n + "] " + Sys.Reg.GetValue(h, p, n).Encode() + "\n");
            foreach (var k in Sys.Reg.SubKeys(h, p)) Walk(sb, h, p + "\\" + k, emptyKeys);
        }

        public static string FirstDifference(string a, string b)
        {
            var x = a.Split('\n');
            var y = b.Split('\n');
            return "missing: " + string.Join(" , ", x.Except(y).Take(3)) + " | extra: " + string.Join(" , ", y.Except(x).Take(3));
        }
    }
}
