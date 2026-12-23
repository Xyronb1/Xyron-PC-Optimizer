using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using Xyron.Core;
using Xyron.Modules;
using Forms = System.Windows.Forms;

namespace Xyron.UI
{
    /// <summary>One running copy per PC. A second start wakes the first one, which may only be visible as an icon next to the clock.</summary>
    public sealed class SingleInstance : IDisposable
    {
        private readonly Mutex _mutex;
        private readonly EventWaitHandle _show;
        private RegisteredWaitHandle _wait;
        public readonly bool IsFirst;

        public SingleInstance(string name)
        {
            _mutex = new Mutex(true, name, out IsFirst);
            _show = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Show");
        }

        public void OnWake(Action show) { _wait = ThreadPool.RegisterWaitForSingleObject(_show, (s, timeout) => show(), null, Timeout.Infinite, false); }

        public void WakeFirst()
        {
            AllowSetForegroundWindow(-1); // otherwise Windows only lets the first copy blink in the taskbar
            _show.Set();
        }

        public void Dispose()
        {
            if (_wait != null) _wait.Unregister(null);
            _show.Dispose();
            _mutex.Dispose();
        }

        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool AllowSetForegroundWindow(int process);
    }

    /// <summary>
    /// Icon in the notification area with a small panel: load, boost and background programs.
    /// While it is on, closing the main window only hides it.
    /// </summary>
    public sealed class Tray : IDisposable
    {
        private readonly Window _main, _panel;
        private readonly MainVM _vm;
        private readonly Settings _settings;
        private readonly Forms.NotifyIcon _icon;
        private readonly System.Drawing.Icon _image;
        private int _hiddenAt = Environment.TickCount - 10000;
        private bool _exiting;

        public Window Panel { get { return _panel; } }

        public Tray(Window main, MainVM vm, Settings settings)
        {
            _main = main;
            _vm = vm;
            _settings = settings;

            // Explorer sends this message after a restart; without the call it never reaches a program with administrator rights.
            ChangeWindowMessageFilter(RegisterWindowMessage("TaskbarCreated"), 1);
            using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")) _image = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize);
            _icon = new Forms.NotifyIcon { Icon = _image, Text = "Xyron PC Optimizer" };
            _icon.MouseClick += (o, e) => { if (e.Button == Forms.MouseButtons.Left) Toggle(); };
            _icon.MouseMove += (o, e) => _icon.Text = "Xyron PC Optimizer\n" + _vm.LoadLine();
            _icon.BalloonTipClicked += (o, e) => Open();
            var menu = new Forms.ContextMenu();
            menu.Popup += (o, e) => FillMenu(menu);
            FillMenu(menu); // an empty menu is never opened
            _icon.ContextMenu = menu;

            _panel = (Window)XamlReader.Parse(AppMain.Resource("Tray.xaml"));
            _panel.DataContext = vm;
            _panel.Left = _panel.Top = -10000; // the size is known only after it has been shown once
            _panel.SizeChanged += (o, e) => Place();
            _panel.Deactivated += (o, e) => { if (!Dialog.IsOpen) Hide(); };
            _panel.PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) Hide(); };
            _panel.Closing += (o, e) => { if (!_exiting) { e.Cancel = true; Hide(); } }; // Alt+F4
            Dialog.Closed += Refocus;

            vm.ShowMain = ShowMain;
            vm.ExitApp = Exit;
            vm.TrayChanged = Apply;
            main.Closing += OnMainClosing;
            main.IsVisibleChanged += (o, e) => vm.MainHidden = !main.IsVisible;
            Application.Current.SessionEnding += (o, e) => _exiting = true;
        }

        /// <summary>Shows or removes the icon, depending on the setting.</summary>
        public void Apply() { _icon.Visible = _settings.Tray; }

        private void FillMenu(Forms.ContextMenu menu)
        {
            menu.MenuItems.Clear();
            menu.MenuItems.Add(new Forms.MenuItem(Loc.I["m.main"], (o, e) => ShowMain()) { DefaultItem = true });
            menu.MenuItems.Add(new Forms.MenuItem(Loc.I["b.boost"], (o, e) => { Open(); _vm.BoostNow.Execute(null); }) { Enabled = _vm.BoostNow.CanExecute(null) });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(new Forms.MenuItem(Loc.I["tray.exit"], (o, e) => Exit()));
        }

        private void OnMainClosing(object sender, CancelEventArgs e)
        {
            if (_exiting || !_icon.Visible) return;
            e.Cancel = true;
            _main.Hide();
            if (_settings.TrayHint) return;
            _settings.TrayHint = true;
            _settings.Save();
            _icon.ShowBalloonTip(5000, "Xyron PC Optimizer", Loc.I["tray.hint"], Forms.ToolTipIcon.None);
        }

        public void ShowMain()
        {
            Hide();
            if (!_main.IsVisible) _main.Show();
            if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
            _main.Activate();
        }

        /// <summary>A click on the icon takes the focus away first and so has already closed an open panel.</summary>
        private void Toggle()
        {
            if (_panel.IsVisible) Hide();
            else if (unchecked(Environment.TickCount - _hiddenAt) > 400) Open();
        }

        public void Open()
        {
            if (!_panel.IsVisible)
            {
                _vm.TrayOpened();
                _panel.Show();
                Place();
                Motion.Appear((FrameworkElement)_panel.Content, 10);
            }
            _panel.Activate();
        }

        public void Hide()
        {
            if (!_panel.IsVisible) return;
            _panel.Hide();
            _hiddenAt = Environment.TickCount;
            _vm.TrayClosed();
        }

        private void Refocus() { if (_panel.IsVisible) _panel.Activate(); }

        /// <summary>The corner next to the clock, wherever the taskbar is.</summary>
        private void Place()
        {
            var area = SystemParameters.WorkArea;
            _panel.Left = area.Left > 0 ? area.Left + 12 : area.Right - _panel.ActualWidth - 12;
            _panel.Top = area.Top > 0 ? area.Top + 12 : area.Bottom - _panel.ActualHeight - 12;
        }

        private void Exit() { _exiting = true; Hide(); _main.Close(); }

        public void Dispose()
        {
            _exiting = true;
            Dialog.Closed -= Refocus;
            _icon.Visible = false; // otherwise a dead icon stays until the mouse passes over it
            _icon.Dispose();
            _image.Dispose();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ChangeWindowMessageFilter(uint message, uint action);
    }

    public sealed partial class MainVM
    {
        public Action ShowMain = () => { }, ExitApp = () => { }, TrayChanged = () => { };
        public bool MainHidden;
        private bool _trayOpen;

        public ICommand TrayGo { get; private set; }
        public ICommand TraySelect { get; private set; }
        public ICommand TrayClose { get; private set; }
        public ICommand TrayExit { get; private set; }

        private void CreateTray()
        {
            TrayGo = new Cmd(p => { ShowMain(); if (p != null) Go((string)p); });
            TraySelect = new Cmd(() => { bool all = TrayApps.All(a => a.Selected); foreach (var a in TrayApps) a.Selected = !all; }, () => TrayApps.Count > 0);
            TrayClose = new Cmd(() => CloseApps(TrayApps.Where(a => a.Selected).ToList()), () => !IsWorking && TrayApps.Any(a => a.Selected));
            TrayExit = new Cmd(() => ExitApp());
        }

        public bool TrayOn { get { return _settings.Tray; } set { _settings.Tray = value; _settings.Save(); Raise("TrayOn"); TrayChanged(); } }

        /// <summary>Programs without a window that may be closed. Security programs and programs with a window stay out of the small list.</summary>
        public List<RunningVM> TrayApps { get { return Running == null ? new List<RunningVM>() : Running.Where(r => r.IsFree && !r.A.HasWindow).ToList(); } }
        public bool NoTrayApps { get { return Running != null && TrayApps.Count == 0; } }

        /// <summary>What the last action started in the panel has done.</summary>
        public string TrayNote { get; private set; }
        private void Note(string text) { TrayNote = text; Raise("TrayNote"); }

        public void TrayOpened()
        {
            _trayOpen = true;
            Note("");
            RaiseLoad();
            _ = LoadRunning();
        }

        public void TrayClosed() { _trayOpen = false; }

        /// <summary>Memory and processor load for the tooltip of the icon.</summary>
        public string LoadLine()
        {
            ulong total, free;
            LoadMeter.Memory(out total, out free);
            return L["s.ram"] + " " + L.Percent(total == 0 ? 0 : Math.Round(100.0 * (total - free) / total));
        }
    }
}
