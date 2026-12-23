using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Xyron.UI
{
    /// <summary>
    /// Short, quiet movements: pages and dialogs fade in, bars grow to their new value, a thin line runs while the app works.
    /// Off when the user switched them off here or in Windows.
    /// </summary>
    public static class Motion
    {
        public static bool Allowed = true;
        private static bool On { get { return Allowed && SystemParameters.ClientAreaAnimation; } }
        private static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        /// <summary>Every progress bar of the app grows or shrinks smoothly.</summary>
        public static void Register()
        {
            EventManager.RegisterClassHandler(typeof(ProgressBar), RangeBase.ValueChangedEvent, new RoutedPropertyChangedEventHandler<double>((o, e) =>
            {
                var bar = (ProgressBar)o;
                var part = bar.Template == null ? null : bar.Template.FindName("PART_Indicator", bar) as FrameworkElement;
                if (part == null || !On || e.NewValue <= 0) return;
                var scale = new ScaleTransform(1, 1);
                part.RenderTransformOrigin = new Point(0, 0.5);
                part.RenderTransform = scale;
                // The bar already has its new width; it starts at the old length and moves to the new one.
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, Glide(Math.Min(20, e.OldValue / e.NewValue), 1, 450));
            }));
        }

        public static void Appear(FrameworkElement e, double rise)
        {
            if (!On) return;
            var move = new TranslateTransform();
            e.RenderTransform = move;
            var fade = Glide(0, 1, 180);
            fade.FillBehavior = FillBehavior.Stop; // afterwards the element is exactly as before
            e.BeginAnimation(UIElement.OpacityProperty, fade);
            move.BeginAnimation(TranslateTransform.YProperty, Glide(rise, 0, 220));
        }

        private static DoubleAnimation Glide(double from, double to, int ms) { return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Ease }; }

        public static void Attach(Window win, MainVM vm)
        {
            var page = (FrameworkElement)win.FindName("pageHost");
            var title = (FrameworkElement)win.FindName("pageTitle");
            var bar = (FrameworkElement)win.FindName("selectionBar");
            var track = (FrameworkElement)win.FindName("workTrack");
            var line = (FrameworkElement)win.FindName("workLine");
            string shown = vm.Page;
            NavItem nav = vm.Current;
            // Many jobs consist of several short steps; the line ends only when no new step follows.
            bool running = false;
            var idle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            idle.Tick += (o, e) => { idle.Stop(); if (!vm.IsWorking) { running = false; Work(track, line, false); } };
            vm.PropertyChanged += (o, e) =>
            {
                if (e.PropertyName == "IsWorking" && vm.IsWorking && !running) { running = true; Work(track, line, true); }
                if (e.PropertyName == "IsWorking" && !vm.IsWorking) { idle.Stop(); idle.Start(); }
                if (e.PropertyName != "Page" || (vm.Page == shown && vm.Current == nav)) return; // typing in the search box must not flicker
                shown = vm.Page;
                nav = vm.Current;
                Appear(page, 10);
                Appear(title, 4);
            };
            bar.IsVisibleChanged += (o, e) => { if (bar.IsVisible) Appear(bar, 14); };
        }

        /// <summary>The line appears only when something takes longer than a moment, and its animation ends with the work.</summary>
        private static void Work(FrameworkElement track, FrameworkElement line, bool working)
        {
            var move = new TranslateTransform();
            line.RenderTransform = move;
            track.BeginAnimation(UIElement.OpacityProperty, null);
            track.Opacity = 0;
            if (!working) return;
            if (!On) { track.Opacity = 1; return; }
            track.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { BeginTime = TimeSpan.FromMilliseconds(250) });
            move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-line.Width, Math.Max(300, track.ActualWidth), TimeSpan.FromMilliseconds(1300))
            {
                RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
        }
    }

    /// <summary>Small bar on the desktop: load, boost and a few tools. It stays when the main window is minimised.</summary>
    public static class MiniBar
    {
        public static Window Create(MainVM vm)
        {
            var w = (Window)XamlReader.Parse(AppMain.Resource("Mini.xaml"));
            w.DataContext = vm;
            var area = SystemParameters.WorkArea;
            w.Loaded += (o, e) => { w.Left = area.Right - w.ActualWidth - 16; w.Top = area.Bottom - w.ActualHeight - 16; Motion.Appear((FrameworkElement)w.Content, 8); };
            w.MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) w.DragMove(); };
            ((Button)w.FindName("open")).Click += (o, e) =>
            {
                var main = Application.Current.MainWindow;
                if (main.WindowState == WindowState.Minimized) main.WindowState = WindowState.Normal;
                main.Activate();
            };
            ((Button)w.FindName("close")).Click += (o, e) => w.Close();
            return w;
        }
    }
}
