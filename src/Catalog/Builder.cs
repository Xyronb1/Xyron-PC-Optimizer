using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xyron.Core;

namespace Xyron.Catalog
{
    /// <summary>Small fluent layer that keeps the catalogue files readable.</summary>
    public sealed class B
    {
        public const Hive LM = Hive.HKLM;
        public const Hive CU = Hive.HKCU;
        public const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

        public readonly Tweak T;

        public B(string id, Category cat, Importance imp, Restart restart, string source)
        {
            T = new Tweak { Id = id, Category = cat, Importance = imp, Restart = restart, Source = source };
        }

        public B Title(string tr, string en, string ru) { T.Title = new Tri(tr, en, ru); return this; }
        public B What(string tr, string en, string ru) { T.What = new Tri(tr, en, ru); return this; }
        public B Side(string tr, string en, string ru) { T.Side = new Tri(tr, en, ru); return this; }
        public B NoSide() { T.Side = Texts.NoSide; return this; }
        public B Os(int min, int max = int.MaxValue) { T.MinBuild = min; T.MaxBuild = max; return this; }
        public B Risk() { T.Risky = true; return this; }
        public B Needs(Tri reason) { T.MissingReason = reason; return this; }
        public B Options(int def, params Tri[] labels) { T.Choices = labels; T.DefaultChoice = def; return this; }

        public B Add(Func<Sys, int, IEnumerable<Atom>> f) { T.Builders.Add(f); return this; }
        public B Add(Func<Sys, IEnumerable<Atom>> f) { T.Builders.Add((s, c) => f(s)); return this; }

        public B Dword(Hive h, string path, string name, uint value, bool absentIsTarget = false)
        {
            return Add(s => new Atom[] { RegOf(h, path, name, RegData.Dword(value).Encode(), absentIsTarget) });
        }

        public B Text(Hive h, string path, string name, string value) { return Add(s => new Atom[] { RegOf(h, path, name, "S:" + value) }); }
        public B Bin(Hive h, string path, string name, string hex) { return Add(s => new Atom[] { RegOf(h, path, name, "B:" + hex) }); }
        public B Del(Hive h, string path, string name) { return Add(s => new Atom[] { RegOf(h, path, name, Atom.Absent) }); }

        public B Token(Hive h, string path, string name, string token, string value)
        {
            return Add(s => new Atom[] { new TokenAtom { Hive = h, P2 = path, P3 = name + "|" + token, Target = value } });
        }

        /// <summary>Clears the masked bits. Skipped when the value is missing, because then Windows uses its own defaults.</summary>
        public B ClearBits(Hive h, string path, string name, string mask)
        {
            return Add(s =>
            {
                var a = new BitsAtom { Hive = h, P2 = path, P3 = name + "|" + mask, Target = new string('0', mask.Length) };
                return a.Read(s) == null ? new Atom[0] : new Atom[] { a };
            });
        }

        public B NoKey(Hive h, string path) { return Add(s => new Atom[] { new TreeAtom { Hive = h, P2 = path, Target = Atom.Absent } }); }

        public B Service(int start, params string[] names)
        {
            Needs(Texts.NoService);
            return Add(s => names.Where(n => s.Services.Get(n) != null)
                                 .Select(n => (Atom)new ServiceAtom { P1 = n, Target = start + "|0|0" }));
        }

        /// <summary>Writes one index (plugged in only) into the plan that is active right now.</summary>
        public B ActivePlanAc(Guid sub, Guid setting, uint value)
        {
            Needs(Texts.NoPowerSetting);
            return Add(s =>
            {
                var a = new PowerAtom { P1 = s.Power.Active().ToString(), P2 = sub.ToString(), P3 = setting + "|AC", Target = value.ToString(CultureInfo.InvariantCulture) };
                return a.Read(s) == null ? new Atom[0] : new Atom[] { a };
            });
        }

        public static RegAtom RegOf(Hive h, string path, string name, string target, bool absentIsTarget = false)
        {
            return new RegAtom { Hive = h, P2 = path, P3 = name, Target = target, AbsentIsTarget = absentIsTarget };
        }
    }

    internal static class Texts
    {
        public static readonly Tri NoSide = new Tri("Bilinen bir yan etkisi yok.", "No known side effects.", "Побочные эффекты не известны.");
        public static readonly Tri NoService = new Tri("Bu Windows kurulumunda bu servis yok.", "This service does not exist on this Windows installation.", "В этой установке Windows такой службы нет.");
        public static readonly Tri NoPowerSetting = new Tri("Bu bilgisayarın güç planı bu ayarı sunmuyor.", "This PC's power plan does not offer this setting.", "План питания этого ПК не содержит такого параметра.");
        public static readonly Tri NoNvidia = new Tri("NVIDIA ekran kartı bulunamadı.", "No NVIDIA graphics card found.", "Видеокарта NVIDIA не найдена.");
        public static readonly Tri NoAmd = new Tri("AMD ekran kartı bulunamadı.", "No AMD graphics card found.", "Видеокарта AMD не найдена.");
        public static readonly Tri NoDevice = new Tri("Bu ayarın geçerli olduğu bir aygıt bulunamadı.", "No device that supports this setting was found.", "Устройство с поддержкой этого параметра не найдено.");
        public static readonly Tri NothingToDo = new Tri("Bu bilgisayarda değiştirilecek bir kayıt yok.", "There is nothing to change on this PC.", "На этом ПК нечего изменять.");
    }

    /// <summary>Builders that have to look at the machine first (graphics adapters, network cards, devices).</summary>
    public static class Dynamic
    {
        private const string DisplayClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        private const string NetClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
        private const string Enum = @"SYSTEM\CurrentControlSet\Enum";

        private static bool IsIndex(string n) { return n.Length == 4 && n.All(char.IsDigit); }

        /// <summary>Class keys of display adapters whose PCI vendor id matches (10DE NVIDIA, 1002 AMD).</summary>
        public static IEnumerable<string> Adapters(Sys s, string vendor)
        {
            foreach (var n in s.Reg.SubKeys(Hive.HKLM, DisplayClass).Where(IsIndex))
            {
                string key = DisplayClass + "\\" + n;
                string id = s.Reg.Text(Hive.HKLM, key, "MatchingDeviceId") ?? "";
                if (id.IndexOf("ven_" + vendor, StringComparison.OrdinalIgnoreCase) >= 0) yield return key;
            }
        }

        public static IEnumerable<string> AdapterNames(Sys s)
        {
            foreach (var n in s.Reg.SubKeys(Hive.HKLM, DisplayClass).Where(IsIndex))
            {
                string key = DisplayClass + "\\" + n;
                string id = s.Reg.Text(Hive.HKLM, key, "MatchingDeviceId") ?? "";
                string name = s.Reg.Text(Hive.HKLM, key, "DriverDesc");
                if (name != null && id.StartsWith("pci", StringComparison.OrdinalIgnoreCase)) yield return name;
            }
        }

        public static IEnumerable<Atom> AdapterDword(Sys s, string vendor, string name, uint value)
        {
            return Adapters(s, vendor).Select(k => (Atom)B.RegOf(Hive.HKLM, k, name, RegData.Dword(value).Encode()));
        }

        /// <summary>Message signalled interrupts for display devices that already expose the MSI key.</summary>
        public static IEnumerable<Atom> DisplayMsi(Sys s)
        {
            const string pci = Enum + @"\PCI";
            foreach (var dev in s.Reg.SubKeys(Hive.HKLM, pci))
            {
                if (dev.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) < 0 && dev.IndexOf("VEN_1002", StringComparison.OrdinalIgnoreCase) < 0
                    && dev.IndexOf("VEN_8086", StringComparison.OrdinalIgnoreCase) < 0) continue;
                foreach (var inst in s.Reg.SubKeys(Hive.HKLM, pci + "\\" + dev))
                {
                    string k = pci + "\\" + dev + "\\" + inst;
                    if (!"{4d36e968-e325-11ce-bfc1-08002be10318}".Equals(s.Reg.Text(Hive.HKLM, k, "ClassGUID"), StringComparison.OrdinalIgnoreCase)) continue;
                    string msi = k + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
                    if (s.Reg.KeyExists(Hive.HKLM, msi)) yield return B.RegOf(Hive.HKLM, msi, "MSISupported", "D:1");
                }
            }
        }

        /// <summary>
        /// Only values that the driver already created are changed. The original scripts wrote them to every device,
        /// also with a misspelled name, which left useless entries behind.
        /// </summary>
        public static IEnumerable<Atom> DeviceValues(Sys s, string[] buses, string[] names)
        {
            foreach (var bus in buses)
                foreach (var dev in s.Reg.SubKeys(Hive.HKLM, Enum + "\\" + bus))
                    foreach (var inst in s.Reg.SubKeys(Hive.HKLM, Enum + "\\" + bus + "\\" + dev))
                    {
                        string root = Enum + "\\" + bus + "\\" + dev + "\\" + inst + @"\Device Parameters";
                        foreach (var k in new[] { root, root + @"\WDF" })
                            foreach (var n in names)
                            {
                                var d = s.Reg.GetValue(Hive.HKLM, k, n);
                                if (d == null) continue;
                                if (d.AsDword() != null) yield return B.RegOf(Hive.HKLM, k, n, "D:0");
                                else if (d.AsBytes() != null) yield return B.RegOf(Hive.HKLM, k, n, "B:" + new string('0', d.AsBytes().Length * 2));
                            }
                    }
        }

        /// <summary>Existing driver options of physical PCI/USB network cards.</summary>
        public static IEnumerable<Atom> NetOptions(Sys s, params string[] names)
        {
            foreach (var n in s.Reg.SubKeys(Hive.HKLM, NetClass).Where(IsIndex))
            {
                string k = NetClass + "\\" + n;
                string id = s.Reg.Text(Hive.HKLM, k, "MatchingDeviceId") ?? "";
                if (!id.StartsWith("pci", StringComparison.OrdinalIgnoreCase) && !id.StartsWith("usb", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var name in names)
                {
                    var d = s.Reg.GetValue(Hive.HKLM, k, name);
                    if (d == null) continue;
                    if (d.AsText() != null) yield return B.RegOf(Hive.HKLM, k, name, "S:0");
                    else if (d.AsDword() != null) yield return B.RegOf(Hive.HKLM, k, name, "D:0");
                }
            }
        }

        public static IEnumerable<Atom> DiskPowerProtected(Sys s)
        {
            foreach (var bus in new[] { "SCSI", "NVME" })
                foreach (var dev in s.Reg.SubKeys(Hive.HKLM, Enum + "\\" + bus).Where(d => d.StartsWith("Disk", StringComparison.OrdinalIgnoreCase)))
                    foreach (var inst in s.Reg.SubKeys(Hive.HKLM, Enum + "\\" + bus + "\\" + dev))
                        yield return B.RegOf(Hive.HKLM, Enum + "\\" + bus + "\\" + dev + "\\" + inst + @"\Device Parameters\Disk", "CacheIsPowerProtected", "D:1");
        }

        /// <summary>Default value of every ".Current" key of the sound scheme.</summary>
        public static IEnumerable<Atom> SilentSounds(Sys s)
        {
            const string root = @"AppEvents\Schemes\Apps";
            yield return B.RegOf(Hive.HKCU, @"AppEvents\Schemes", "", "S:.None");
            foreach (var app in s.Reg.SubKeys(Hive.HKCU, root))
                foreach (var ev in s.Reg.SubKeys(Hive.HKCU, root + "\\" + app))
                {
                    string k = root + "\\" + app + "\\" + ev + @"\.Current";
                    var d = s.Reg.GetValue(Hive.HKCU, k, "");
                    if (d != null && d.AsText() != null) yield return B.RegOf(Hive.HKCU, k, "", (d.Kind == Microsoft.Win32.RegistryValueKind.ExpandString ? "E:" : "S:"));
                }
        }

        public static IEnumerable<Atom> TrayPromote(Sys s)
        {
            const string root = @"Control Panel\NotifyIconSettings";
            return s.Reg.SubKeys(Hive.HKCU, root).Select(k => (Atom)B.RegOf(Hive.HKCU, root + "\\" + k, "IsPromoted", "D:1"));
        }

        /// <summary>
        /// Straight (1:1) SmoothMouse curves for the current display scale. Computed instead of the fixed hex strings
        /// of the original, two of which had missing digits.
        /// </summary>
        public static IEnumerable<Atom> LinearMouse(Sys s)
        {
            uint dpi = s.Reg.Dword(Hive.HKCU, @"Control Panel\Desktop\WindowMetrics", "AppliedDPI")
                       ?? s.Reg.Dword(Hive.HKCU, @"Control Panel\Desktop", "LogPixels") ?? 96;
            string x, y;
            LinearCurve(dpi / 96.0, out x, out y);
            yield return B.RegOf(Hive.HKCU, @"Control Panel\Mouse", "SmoothMouseXCurve", "B:" + x);
            yield return B.RegOf(Hive.HKCU, @"Control Panel\Mouse", "SmoothMouseYCurve", "B:" + y);
        }

        public static void LinearCurve(double scale, out string x, out string y)
        {
            long stepX = (long)Math.Floor(12.8 * scale * 65536) & ~0xFL;
            const long stepY = 56L * 65536;
            var bx = new List<byte>();
            var by = new List<byte>();
            for (int i = 0; i < 5; i++)
            {
                bx.AddRange(BitConverter.GetBytes(i * stepX));
                by.AddRange(BitConverter.GetBytes(i * stepY));
            }
            x = Hex.To(bx.ToArray());
            y = Hex.To(by.ToArray());
        }

        /// <summary>Adds "Windows keys do nothing" to the scancode map and keeps any mapping that is already there.</summary>
        public static IEnumerable<Atom> NoWindowsKeys(Sys s)
        {
            const string key = @"SYSTEM\CurrentControlSet\Control\Keyboard Layout";
            var cur = s.Reg.GetValue(Hive.HKLM, key, "Scancode Map");
            string merged = MergeScancodes(cur == null ? null : cur.AsBytes(), 0xE05B, 0xE05C);
            if (merged != null) yield return B.RegOf(Hive.HKLM, key, "Scancode Map", "B:" + merged);
        }

        public static string MergeScancodes(byte[] existing, params ushort[] disabled)
        {
            var map = new List<uint>();
            if (existing != null)
            {
                if (existing.Length < 16) return null;
                int count = BitConverter.ToInt32(existing, 8);
                if (count < 1 || 12 + count * 4 > existing.Length) return null;
                for (int i = 0; i < count - 1; i++) map.Add(BitConverter.ToUInt32(existing, 12 + i * 4));
            }
            foreach (var d in disabled)
            {
                map.RemoveAll(m => m >> 16 == d);
                map.Add((uint)d << 16);
            }
            var r = new List<byte>(new byte[8]);
            r.AddRange(BitConverter.GetBytes(map.Count + 1));
            foreach (var m in map) r.AddRange(BitConverter.GetBytes(m));
            r.AddRange(new byte[4]);
            return Hex.To(r.ToArray());
        }

        /// <summary>Temporary pause with an end date; Windows resumes by itself.</summary>
        public static IEnumerable<Atom> PauseUpdates(Sys s, int days)
        {
            const string key = @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
            DateTime now = s.UtcNow();
            string from = "S:" + Iso(now), to = "S:" + Iso(now.AddDays(days));
            Func<string, bool> future = v =>
            {
                DateTime d;
                return v != Atom.Absent && TryIso(RegData.Decode(v).AsText(), out d) && d > s.UtcNow();
            };
            foreach (var n in new[] { "PauseUpdatesStartTime", "PauseFeatureUpdatesStartTime", "PauseQualityUpdatesStartTime" })
                yield return new RegAtom { Hive = Hive.HKLM, P2 = key, P3 = n, Target = from, Match = v => v != Atom.Absent && future(s.Reg.GetValue(Hive.HKLM, key, "PauseUpdatesExpiryTime") == null ? Atom.Absent : s.Reg.GetValue(Hive.HKLM, key, "PauseUpdatesExpiryTime").Encode()) };
            foreach (var n in new[] { "PauseUpdatesExpiryTime", "PauseFeatureUpdatesEndTime", "PauseQualityUpdatesEndTime" })
                yield return new RegAtom { Hive = Hive.HKLM, P2 = key, P3 = n, Target = to, Match = future };
        }

        private static string Iso(DateTime d) { return d.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture); }

        public static bool TryIso(string t, out DateTime d)
        {
            return DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d);
        }
    }
}
