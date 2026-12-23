using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Xyron.Core;

namespace Xyron.UI
{
    /// <summary>Visible when the value equals the parameter; without a parameter when it is true, not empty and not zero. "!" turns it round.</summary>
    public sealed class ShowIf : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c)
        {
            string want = p as string;
            bool not = want == "!";
            bool on = want == null || not ? (v is bool ? (bool)v : v is string ? ((string)v).Length > 0 : v != null) : want.Split('|').Contains(System.Convert.ToString(v, CultureInfo.InvariantCulture));
            return on != not ? Visibility.Visible : Visibility.Collapsed;
        }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }

    public sealed class Not : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { return !(v is bool && (bool)v); }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { return !(v is bool && (bool)v); }
    }

    /// <summary>Interface settings, kept next to the backup. Nothing is written in dry-run.</summary>
    public sealed class Settings
    {
        private readonly string _path;
        public string Lang;
        public bool Motion = true, AutoBoost, Tray = true, TrayHint;
        public List<KeyValuePair<string, string>> Links = new List<KeyValuePair<string, string>>();

        public Settings(string backupPath)
        {
            _path = backupPath == null ? null : Path.ChangeExtension(backupPath, ".settings.json");
            string ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Lang = ui == "tr" || ui == "ru" ? ui : "en";
            try
            {
                if (_path == null || !File.Exists(_path)) return;
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(_path));
                if (d == null) return;
                if (d.ContainsKey("lang")) Lang = d["lang"];
                Motion = !d.ContainsKey("motion") || d["motion"] != "0";
                AutoBoost = d.ContainsKey("autoboost") && d["autoboost"] == "1";
                Tray = !d.ContainsKey("tray") || d["tray"] != "0";
                TrayHint = d.ContainsKey("trayhint") && d["trayhint"] == "1";
                foreach (var k in d.Keys.Where(k => k.StartsWith("link:") && k.Length > 5)) Links.Add(new KeyValuePair<string, string>(k.Substring(5), d[k]));
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is UnauthorizedAccessException) { }
        }

        public void Save()
        {
            if (_path == null) return;
            var d = new Dictionary<string, string> { { "lang", Lang }, { "motion", Motion ? "1" : "0" }, { "autoboost", AutoBoost ? "1" : "0" }, { "tray", Tray ? "1" : "0" }, { "trayhint", TrayHint ? "1" : "0" } };
            foreach (var l in Links) d["link:" + l.Key] = l.Value;
            try { File.WriteAllText(_path, new JavaScriptSerializer().Serialize(d), new UTF8Encoding(false)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
    }

    public static class Dialog
    {
        private static int _open;
        public static bool IsOpen { get { return _open > 0; } }
        public static event Action Closed;

        /// <summary>Index of the pressed button; the second button is also used for Esc and the close box.</summary>
        public static int Ask(string title, string text, string check, ref bool isChecked, params string[] buttons)
        {
            int result = 1;
            var owner = Application.Current.MainWindow;
            if (owner != null && (!owner.IsVisible || owner.WindowState == WindowState.Minimized)) owner = null; // a dialog of a hidden window would be hidden too
            var w = new Window
            {
                Title = "Xyron PC Optimizer", SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                Owner = owner, Topmost = owner == null,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
            };
            w.SetResourceReference(FrameworkElement.StyleProperty, "DialogWindow");
            var panel = new StackPanel { Margin = new Thickness(24, 20, 24, 20), MinWidth = 340, MaxWidth = 520 };
            var head = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap };
            head.SetResourceReference(FrameworkElement.StyleProperty, "H2");
            panel.Children.Add(head);
            panel.Children.Add(new ScrollViewer { MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 10, 0, 0), Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 19 } });
            CheckBox box = null;
            if (check != null) panel.Children.Add(box = new CheckBox { Content = check, IsChecked = isChecked, Margin = new Thickness(0, 16, 0, 0) });
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            for (int i = 0; i < buttons.Length; i++)
            {
                int n = i;
                var b = new Button { Content = buttons[i], Margin = new Thickness(8, 0, 0, 0), IsCancel = i == 1 || buttons.Length == 1, IsDefault = i == 0 };
                if (i == 0) b.SetResourceReference(FrameworkElement.StyleProperty, "Primary");
                b.Click += (o, e) => { result = n; w.Close(); };
                row.Children.Add(b);
            }
            panel.Children.Add(row);
            w.Content = panel;
            AppMain.DarkTitle(w);
            w.Loaded += (o, e) => Motion.Appear(panel, 6);
            _open++;
            try { w.ShowDialog(); }
            finally { _open--; }
            if (Closed != null) Closed();
            if (box != null) isChecked = box.IsChecked == true;
            return result;
        }

        public static bool Confirm(string title, string text, string yes) { bool none = false; return Ask(title, text, null, ref none, yes, Loc.I["cancel"]) == 0; }
        public static void Show(string title, string text) { bool none = false; Ask(title, text, null, ref none, Loc.I["ok"]); }
    }

    public static class AppMain
    {
        public static string Resource(string name)
        {
            using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }

        /// <summary>Dark title bar on Windows 10 2004 and later; older versions ignore the call.</summary>
        public static void DarkTitle(Window w)
        {
            w.SourceInitialized += (o, e) => { int on = 1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref on, 4); };
        }
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        private static string Arg(string[] a, string name)
        {
            int i = Array.FindIndex(a, x => x.Equals(name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        // Switches: --dry-run, --fake-build <n> (dry-run only), --lang tr|en|ru, --page <key>
        [STAThread]
        public static int Main(string[] args)
        {
            bool dry = args.Contains("--dry-run", StringComparer.OrdinalIgnoreCase);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            SingleInstance one = null;
            Tray tray = null;
            try
            {
                app.Resources["Loc"] = Loc.I;
                app.Resources["ShowIf"] = new ShowIf();
                app.Resources["Not"] = new Not();
                app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Resource("Styles.xaml")));
                app.DispatcherUnhandledException += (o, e) => { e.Handled = true; Dialog.Show(Loc.I["err.title"], Loc.I.F("err.any", e.Exception.Message)); };

#if !PREVIEW
                if (!dry)
                {
                    one = new SingleInstance(@"Global\XyronPCOptimizer"); // two copies would overwrite each other's backup file
                    if (!one.IsFirst) { one.WakeFirst(); return 0; }
                    if (!DesktopUser.IsAdmin) { MessageBox.Show("Yönetici izni gerekli. / Administrator rights are required. / Требуются права администратора.", "Xyron PC Optimizer"); return 1; }
                }
#endif
                int fake;
                int.TryParse(Arg(args, "--fake-build") ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture, out fake);
                var host = Host.Create(dry, fake);
                var settings = new Settings(host.BackupPath);
                Loc.I.Lang = Arg(args, "--lang") ?? settings.Lang;
                Motion.Allowed = settings.Motion;
                Motion.Register();
                var vm = new MainVM(host, settings);
                var win = (Window)XamlReader.Parse(Resource("Main.xaml"));
                using (var icon = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                    win.Icon = BitmapFrame.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                win.DataContext = vm;
                Motion.Attach(win, vm);
                DarkTitle(win);
                app.MainWindow = win;
                win.Closed += (o, e) => app.Shutdown();
                tray = new Tray(win, vm, settings);
                if (Arg(args, "--page") != null) vm.Go(Arg(args, "--page"));
#if PREVIEW
                if (Arg(args, "--showcase") != null) { Shots.StartShowcase(app, win, vm, tray, Arg(args, "--showcase")); return app.Run(); }
                if (Arg(args, "--shots") != null) { Shots.Start(app, win, vm, tray, Arg(args, "--shots"), Arg(args, "--only")); return app.Run(); }
#endif
                tray.Apply();
                if (one != null) one.OnWake(() => app.Dispatcher.BeginInvoke(new Action(tray.ShowMain)));
                win.Loaded += async (o, e) => await vm.Start();
                win.Show();
                return app.Run();
            }
            catch (Exception ex)
            {
#if PREVIEW
                if (Arg(args, "--shots") != null) { File.WriteAllText(Path.Combine(Arg(args, "--shots"), (Arg(args, "--only") ?? "all") + "-report.txt"), "START " + ex); return 1; }
#endif
                MessageBox.Show(ex.Message, "Xyron PC Optimizer", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
            finally { if (one != null) one.Dispose(); if (tray != null) tray.Dispose(); }
        }
    }
}
