using System;
using System.Collections.Generic;
using System.Linq;
using Xyron.Core;

namespace Xyron.Modules
{
    public sealed class NotifyItem { public string Id, Name; public bool Enabled, Protected; }

    /// <summary>
    /// Programs that have shown notifications (pop-ups at the lower right). Uses the same switch as Settings > Notifications.
    /// Messages of Windows security, antivirus, Windows Update and Dell stay on.
    /// </summary>
    public sealed class NotificationManager
    {
        private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
        private static readonly string[] Keep = { "securityandmaintenance", "sechealthui", "windowsupdate", "monotification", "usoclient", "bitlocker", "firewall", "defender", "lowdisk", "backuprestore" };
        private readonly Sys _sys;
        public NotificationManager(Sys sys) { _sys = sys; }

        public List<NotifyItem> List()
        {
            var r = new List<NotifyItem>();
            foreach (var id in _sys.Reg.SubKeys(Hive.HKCU, Key))
            {
                string k = Key + "\\" + id;
                string shown = Registered(id);
                // Tools sometimes create an entry for every shortcut. Only programs that really sent something or registered a name count.
                if (shown == null && _sys.Reg.GetValue(Hive.HKCU, k, "LastNotificationAddedTime") == null) continue;
                if (shown == null && id.IndexOf('{') >= 0) continue; // internal Windows ids that nobody could recognise
                string name = shown ?? NameOf(id);
                r.Add(new NotifyItem { Id = id, Name = name, Enabled = _sys.Reg.Dword(Hive.HKCU, k, "Enabled") != 0, Protected = IsLocked(id, name) });
            }
            return r.OrderBy(i => i.Protected).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public void SetEnabled(NotifyItem i, bool on)
        {
            if (i.Protected || IsLocked(i.Id, i.Name)) throw new SafetyException("Protected notifications: " + i.Name);
            _sys.Reg.SetValue(Hive.HKCU, Key + "\\" + i.Id, "Enabled", RegData.Dword(on ? 1u : 0u));
            i.Enabled = on;
        }

        public static bool IsLocked(string id, string name)
        {
            string low = id.ToLowerInvariant();
            return Keep.Any(low.Contains) || SafetyGuard.IsProtectedItem(id, name);
        }

        private string Registered(string id)
        {
            foreach (var h in new[] { Hive.HKCU, Hive.HKLM })
            {
                string n = _sys.Reg.Text(h, @"Software\Classes\AppUserModelId\" + id, "DisplayName");
                if (!string.IsNullOrWhiteSpace(n) && n[0] != '@' && !n.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase)) return n.Trim();
            }
            return null;
        }

        /// <summary>Readable name from an id such as "Vendor.App_hash!App" or "C:/folder/app.exe".</summary>
        public static string NameOf(string id)
        {
            string s = id.Replace('/', '\\');
            int slash = s.LastIndexOf('\\');
            if (slash >= 0 && slash < s.Length - 1) s = s.Substring(slash + 1);
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return s.Substring(0, s.Length - 4);
            foreach (var prefix in new[] { "com.squirrel.", "electron.app." })
                if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && s.Length > prefix.Length) return s.Substring(s.LastIndexOf('.') + 1);
            int bang = s.IndexOf('!'), under = s.IndexOf('_');
            if (bang > 0 && under > 0 && under < bang) { s = s.Substring(0, under); int dot = s.LastIndexOf('.'); if (dot >= 0 && dot < s.Length - 1) s = s.Substring(dot + 1); }
            return s;
        }
    }
}
