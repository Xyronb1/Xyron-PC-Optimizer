using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Xyron.Core;

namespace Xyron.Modules
{
    public sealed class AppItem
    {
        public string Name, Publisher = "", Version = "";
        public long SizeKb;
        public bool Store;            // Microsoft Store (MSIX) package
        public bool Protected;        // cannot be removed from here
        public bool Suggested;        // commonly unwanted
        public bool PerUser;          // registered under HKCU, where any program can write the uninstall command
        public string Folder;         // install folder, or null
        public string UninstallCommand, PackageFullName, FamilyName;
    }

    /// <summary>
    /// Lists desktop programs and Store apps. The original script removed nearly every package at once, including the
    /// Store itself; here each app is chosen by hand and system parts are locked.
    /// </summary>
    public sealed class AppsManager
    {
        private readonly Sys _sys;
        private readonly string _otherUserSid;

        public AppsManager(Sys sys, string otherUserSid) { _sys = sys; _otherUserSid = otherUserSid; }

        // Name prefixes. Store, installers, codecs, security, shell parts, runtimes and hardware tools stay.
        private static readonly string[] Locked =
        {
            "Microsoft.WindowsStore", "Microsoft.StorePurchaseApp", "Microsoft.DesktopAppInstaller", "Microsoft.SecHealthUI", "Microsoft.Windows.",
            "MicrosoftWindows.", "Microsoft.VCLibs", "Microsoft.UI.Xaml", "Microsoft.NET.", "Microsoft.WindowsAppRuntime", "Microsoft.WinAppRuntime", "MicrosoftCorporationII.WinAppRuntime",
            "Microsoft.HEIF", "Microsoft.HEVC", "Microsoft.VP9", "Microsoft.AV1", "Microsoft.Webp", "Microsoft.WebMedia", "Microsoft.RawImage", "Microsoft.MPEG2", "Microsoft.AVCEncoder",
            "Microsoft.Services.Store", "Microsoft.LanguageExperiencePack", "Microsoft.AAD", "Microsoft.AccountsControl", "Microsoft.CredDialogHost", "Microsoft.LockApp",
            "Microsoft.Win32WebViewHost", "Microsoft.MicrosoftEdge", "Microsoft.AsyncTextService", "Microsoft.BioEnrollment", "Microsoft.ECApp", "Windows.", "windows.", "NcsiUwpApp",
            "Microsoft.ApplicationCompatibilityEnhancements", "Microsoft.Winget", "Microsoft.StartExperiencesApp", "DellInc", "AppUp.Intel", "NVIDIACorp", "AdvancedMicroDevices", "Realtek"
        };

        private static readonly Dictionary<string, string> Unwanted = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Microsoft.BingNews", "Microsoft News" }, { "Microsoft.BingWeather", "Weather" }, { "Microsoft.BingSearch", "Bing Search" }, { "Microsoft.GetHelp", "Get Help" }, { "Microsoft.Getstarted", "Tips" },
            { "Microsoft.MicrosoftSolitaireCollection", "Solitaire Collection" }, { "Microsoft.MicrosoftOfficeHub", "Microsoft 365 (Office)" }, { "Microsoft.MixedReality.Portal", "Mixed Reality Portal" },
            { "Microsoft.Microsoft3DViewer", "3D Viewer" }, { "Microsoft.Print3D", "Print 3D" }, { "Microsoft.SkypeApp", "Skype" }, { "Microsoft.People", "People" }, { "Microsoft.WindowsFeedbackHub", "Feedback Hub" },
            { "Microsoft.WindowsMaps", "Maps" }, { "Microsoft.ZuneVideo", "Movies & TV" }, { "Microsoft.Todos", "Microsoft To Do" }, { "Microsoft.PowerAutomateDesktop", "Power Automate" },
            { "Microsoft.Copilot", "Copilot" }, { "Microsoft.OutlookForWindows", "Outlook (new)" }, { "Microsoft.549981C3F5F10", "Cortana" }, { "Clipchamp.Clipchamp", "Clipchamp" },
            { "MicrosoftCorporationII.MicrosoftFamily", "Family" }, { "MicrosoftTeams", "Microsoft Teams (personal)" }, { "Microsoft.Windows.DevHome", "Dev Home" }, { "Microsoft.Office.OneNote", "OneNote" },
            { "Microsoft.OneConnect", "Mobile Plans" }, { "Microsoft.Wallet", "Wallet" }, { "king.com.CandyCrushSaga", "Candy Crush Saga" }, { "7EE7776C.LinkedInforWindows", "LinkedIn" }
        };

        private static readonly Dictionary<string, string> Friendly = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Microsoft.ZuneMusic", "Media Player" }, { "Microsoft.WindowsCalculator", "Calculator" }, { "Microsoft.Windows.Photos", "Photos" }, { "Microsoft.WindowsCamera", "Camera" }, { "Microsoft.ScreenSketch", "Snipping Tool" },
            { "Microsoft.WindowsNotepad", "Notepad" }, { "Microsoft.Paint", "Paint" }, { "Microsoft.MSPaint", "Paint 3D" }, { "Microsoft.WindowsAlarms", "Clock" }, { "Microsoft.WindowsSoundRecorder", "Sound Recorder" },
            { "Microsoft.WindowsTerminal", "Terminal" }, { "Microsoft.YourPhone", "Phone Link" }, { "microsoft.windowscommunicationsapps", "Mail and Calendar" }, { "Microsoft.MicrosoftStickyNotes", "Sticky Notes" },
            { "Microsoft.XboxGamingOverlay", "Xbox Game Bar" }, { "Microsoft.GamingApp", "Xbox" }, { "Microsoft.XboxIdentityProvider", "Xbox Identity Provider" }, { "Microsoft.Xbox.TCUI", "Xbox TCUI" }, { "Microsoft.XboxSpeechToTextOverlay", "Xbox Speech To Text" }
        };

        public static bool IsLocked(string name, bool nonRemovable, bool framework, string signature)
        {
            if (nonRemovable || framework || string.Equals(signature, "System", StringComparison.OrdinalIgnoreCase)) return true;
            if (Unwanted.ContainsKey(name) || Friendly.ContainsKey(name)) return false;
            return Locked.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        }

        public List<AppItem> Desktop()
        {
            var r = new List<AppItem>();
            const string key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", key32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
            foreach (var src in new[] { new { H = Hive.HKLM, K = key }, new { H = Hive.HKLM, K = key32 }, new { H = Hive.HKCU, K = key } })
                foreach (var sub in _sys.Reg.SubKeys(src.H, src.K))
                {
                    string k = src.K + "\\" + sub;
                    string name = _sys.Reg.Text(src.H, k, "DisplayName"), cmd = _sys.Reg.Text(src.H, k, "UninstallString");
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(cmd)) continue;
                    if (_sys.Reg.Dword(src.H, k, "SystemComponent") == 1 || _sys.Reg.Text(src.H, k, "ParentKeyName") != null) continue;
                    string pub = _sys.Reg.Text(src.H, k, "Publisher") ?? "";
                    r.Add(new AppItem
                    {
                        Name = name.Trim(), Publisher = pub, Version = _sys.Reg.Text(src.H, k, "DisplayVersion") ?? "",
                        SizeKb = _sys.Reg.Dword(src.H, k, "EstimatedSize") ?? 0, UninstallCommand = cmd, PerUser = src.H == Hive.HKCU, Folder = FolderOf(_sys.Reg.Text(src.H, k, "InstallLocation")),
                        Protected = SafetyGuard.IsProtectedItem(name, pub) || _sys.Reg.Dword(src.H, k, "NoRemove") == 1
                    });
                }
            return r.GroupBy(a => a.Name + "|" + a.Version, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                    .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static string FolderOf(string v)
        {
            string p = (v ?? "").Trim().Trim('"').TrimEnd('\\');
            return p.Length > 3 && p.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(p) && Directory.Exists(p) ? p : null;
        }

        public List<AppItem> StoreApps(out string error)
        {
            string who = _otherUserSid == null ? "" : " -User '" + _otherUserSid + "'";
            var p = Proc.PowerShell("ConvertTo-Json -Compress -InputObject @(Get-AppxPackage" + who + " -ErrorAction Stop | ForEach-Object { @{ n = $_.Name; f = $_.PackageFullName; y = $_.PackageFamilyName; v = [string]$_.Version; r = [bool]$_.NonRemovable; w = [bool]$_.IsFramework; s = [string]$_.SignatureKind } })", 60000);
            error = p.ExitCode == 0 ? null : p.Output.Trim();
            return p.ExitCode == 0 ? Parse(p.Output) : new List<AppItem>();
        }

        public static List<AppItem> Parse(string json)
        {
            var r = new List<AppItem>();
            var rows = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Dictionary<string, object>>>(json.Trim()) ?? new List<Dictionary<string, object>>();
            foreach (var d in rows)
            {
                string n = (string)d["n"], shown;
                bool framework = (bool)d["w"];
                if (framework) continue;
                bool unwanted = Unwanted.TryGetValue(n, out shown);
                if (!unwanted && !Friendly.TryGetValue(n, out shown)) shown = n;
                bool locked = IsLocked(n, (bool)d["r"], false, d["s"] as string);
                r.Add(new AppItem { Name = shown, Publisher = n, Version = d["v"] as string ?? "", Store = true, PackageFullName = (string)d["f"], FamilyName = (string)d["y"], Protected = locked, Suggested = unwanted && !locked });
            }
            return r.OrderBy(a => a.Protected).ThenByDescending(a => a.Suggested).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>Splits an uninstall string into program and arguments; "msiexec /I" (repair) becomes "/X" (remove).</summary>
        public static bool SplitCommand(string command, out string exe, out string args)
        {
            exe = StartupManager.ExePath(command);
            args = "";
            if (string.IsNullOrEmpty(exe)) return false;
            string c = Environment.ExpandEnvironmentVariables(command.Trim());
            int at = c.IndexOf(exe, StringComparison.OrdinalIgnoreCase) + exe.Length;
            args = c.Substring(at).TrimStart('"').Trim();
            if (Path.GetFileName(exe).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) || exe.Equals("msiexec", StringComparison.OrdinalIgnoreCase))
            {
                exe = Proc.System32("msiexec.exe");
                args = Regex.Replace(args, @"^/I", "/X", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            return Path.IsPathRooted(exe);
        }

        public void Uninstall(AppItem a)
        {
            if (a.Protected) throw new SafetyException("Protected app: " + a.Name);
            if (a.Store)
            {
                if (!Regex.IsMatch(a.PackageFullName, @"^[A-Za-z0-9._~\-]+$")) throw new FormatException("Unexpected package name");
                if (_sys.DryRun) { _sys.Journal("REMOVE APP " + a.PackageFullName); return; }
#if !PREVIEW
                string who = _otherUserSid == null ? "" : " -User '" + _otherUserSid + "'";
                var p = Proc.PowerShell("Remove-AppxPackage -Package '" + a.PackageFullName + "'" + who + " -ErrorAction Stop", 180000);
                if (p.ExitCode != 0) throw new InvalidOperationException(p.Output.Trim());
#endif
                return;
            }
            // An elevated app must not run a command that a normal program could have planted. Windows removes these itself.
            if (a.PerUser) { Proc.OpenAsUser("ms-settings:appsfeatures"); return; }
            string exe, args;
            if (!SplitCommand(a.UninstallCommand, out exe, out args) || !File.Exists(exe)) throw new FileNotFoundException("Uninstaller not found: " + a.UninstallCommand);
            if (_sys.DryRun) { _sys.Journal("RUN UNINSTALLER " + exe + " " + args); return; }
#if !PREVIEW
            Proc.OpenSystem(exe, args);
#endif
        }
    }
}
