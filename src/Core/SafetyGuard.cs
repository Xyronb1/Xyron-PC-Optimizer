using System;
using System.Collections.Generic;
using System.Linq;

namespace Xyron.Core
{
    public sealed class SafetyException : Exception
    {
        public SafetyException(string message) : base(message) { }
    }

    /// <summary>
    /// Last line of defence: every registry write and service change passes through here, so a catalogue
    /// mistake cannot reach a Windows protection, Windows Update or a Dell service.
    /// </summary>
    public static class SafetyGuard
    {
        private static readonly string[] DeniedPathParts =
        {
            "windows defender", "microsoft antimalware", "windefend", "windowsfirewall", "firewallpolicy", "securityhealth",
            "security center", "smartscreen", "deviceguard", @"\control\lsa", @"\control\ci", "secureboot", "bitlocker", @"\fve",
            "image file execution options", "silentprocessexit", @"\winlogon", "softwareprotectionplatform", "windowsupdate", "windows script host",
            @"\policies\system", @"\policies\attachments", @"\apphost", "mitigation", "credentialguard", "applocker", @"\safer\",
            "exploit guard", "passwordless", "supportassist", @"\dell", "alienware", @"\safeboot", "systemrestore", "protectedeventlogging"
        };

        private static readonly string[] DeniedNames =
        {
            "enablelua", "consentpromptbehavioradmin", "consentpromptbehavioruser", "promptonsecuredesktop", "smartscreenenabled",
            "enablesmartscreen", "featuresettingsoverride", "featuresettingsoverridemask", "mitigationoptions", "securityhealth",
            "disableantispyware", "enablewebcontentevaluation", "enablevirtualizationbasedsecurity", "hypervisorenforcedcodeintegrity",
            "disablewpbtexecution", "protectionmode"
        };

        // The only Windows Update values the application may write: temporary pause, driver updates, restart notice, Store auto-update.
        private static readonly HashSet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings|PauseUpdatesStartTime",
            @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings|PauseUpdatesExpiryTime",
            @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings|PauseFeatureUpdatesStartTime",
            @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings|PauseFeatureUpdatesEndTime",
            @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings|PauseQualityUpdatesStartTime",
            @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings|PauseQualityUpdatesEndTime",
            @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings|RestartNotificationsAllowed2",
            @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate|ExcludeWUDriversInQualityUpdate",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate|AutoDownload"
        };

        public static readonly IReadOnlyCollection<string> AllowedServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DiagTrack", "Fax", "MapsBroker", "RetailDemo", "SysMain", "WSearch", "Spooler",
            "XblAuthManager", "XblGameSave", "XboxNetApiSvc", "XboxGipSvc"
        };

        private static readonly string[] DellMarkers = { "dell", "supportassist", "alienware", "awcc" };
        private static readonly string[] SecurityMarkers = { "securityhealth", "windows security", "windows defender", "windefend" };
        // Other antivirus products: switching off their startup entry or removing them here would lower protection.
        private static readonly string[] AntivirusMarkers =
        {
            "trend micro", "kaspersky", "bitdefender", "eset, spol", "eset security", @"\eset\", "avast", "avg technologies", "avg antivirus", @"\avg\", "norton", "symantec", "gen digital", "mcafee",
            "malwarebytes", "sophos", "avira", "f-secure", "withsecure", "panda security", "watchguard", "webroot", "comodo", "g data", "emsisoft", "zonealarm", "check point", "crowdstrike", "sentinelone"
        };

        public static void CheckRegistry(string path, string name)
        {
            string p = path.Trim('\\');
            if (Allowed.Contains(p + "|" + (name ?? ""))) return;

            string low = "\\" + p.ToLowerInvariant() + "\\";
            foreach (var d in DeniedPathParts)
                if (low.Contains(d)) throw new SafetyException("Blocked protected registry path: " + p);

            // Services are changed only through the service manager with the allow list below.
            if (low.Contains(@"\services\") && !low.Contains(@"\services\tcpip6\parameters\"))
                throw new SafetyException("Blocked service key: " + p);

            string n = (name ?? "").ToLowerInvariant();
            if (DeniedNames.Contains(n)) throw new SafetyException("Blocked protected registry value: " + name);
        }

        public static void CheckService(string name)
        {
            if (!AllowedServices.Contains(name)) throw new SafetyException("Service is not on the safe list: " + name);
        }

        /// <summary>Startup items, tasks and apps that must stay as they are (Windows security, antivirus, Dell/Alienware).</summary>
        public static bool IsProtectedItem(params string[] texts)
        {
            foreach (var t in texts)
            {
                if (string.IsNullOrEmpty(t)) continue;
                string low = t.ToLowerInvariant();
                if (DellMarkers.Any(low.Contains) || SecurityMarkers.Any(low.Contains) || AntivirusMarkers.Any(low.Contains)) return true;
            }
            return false;
        }
    }

    public sealed class GuardedRegistry : IRegistry
    {
        private readonly IRegistry _inner;
        public GuardedRegistry(IRegistry inner) { _inner = inner; }

        public RegData GetValue(Hive hive, string path, string name) { return _inner.GetValue(hive, path, name); }
        public bool KeyExists(Hive hive, string path) { return _inner.KeyExists(hive, path); }
        public string[] SubKeys(Hive hive, string path) { return _inner.SubKeys(hive, path); }
        public string[] ValueNames(Hive hive, string path) { return _inner.ValueNames(hive, path); }

        public void SetValue(Hive hive, string path, string name, RegData data)
        {
            SafetyGuard.CheckRegistry(path, name);
            _inner.SetValue(hive, path, name, data);
        }

        public void DeleteValue(Hive hive, string path, string name)
        {
            SafetyGuard.CheckRegistry(path, name);
            _inner.DeleteValue(hive, path, name);
        }

        public void CreateKey(Hive hive, string path)
        {
            SafetyGuard.CheckRegistry(path, null);
            _inner.CreateKey(hive, path);
        }

        public void DeleteTree(Hive hive, string path)
        {
            // Pruning an empty Windows Update key that this app itself created is fine; anything with content is not.
            bool empty = _inner.SubKeys(hive, path).Length == 0 && _inner.ValueNames(hive, path).Length == 0;
            if (!empty)
            {
                if (path.Trim('\\').Split('\\').Length < 4) throw new SafetyException("Refusing to delete a top level key: " + path);
                SafetyGuard.CheckRegistry(path, null);
            }
            _inner.DeleteTree(hive, path);
        }
    }

    public sealed class GuardedServices : IServices
    {
        private readonly IServices _inner;
        public GuardedServices(IServices inner) { _inner = inner; }
        public ServiceInfo Get(string name) { return _inner.Get(name); }
        public void Configure(string name, int start, bool delayed) { SafetyGuard.CheckService(name); _inner.Configure(name, start, delayed); }
        public void Stop(string name) { SafetyGuard.CheckService(name); _inner.Stop(name); }
        public void Run(string name) { SafetyGuard.CheckService(name); _inner.Run(name); }
    }
}
