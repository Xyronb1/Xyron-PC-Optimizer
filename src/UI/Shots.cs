#if PREVIEW
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Xyron.UI
{
    /// <summary>
    /// Preview build only: opens every page in three languages, saves a picture of the window and writes cut-off texts
    /// and binding errors to report.txt. Used to check the interface without touching the system.
    /// </summary>
    public static partial class Shots
    {
        private sealed class Sink : TraceListener
        {
            public readonly List<string> Lines = new List<string>();
            public override void Write(string m) { }
            public override void WriteLine(string m) { Lines.Add(m); }
        }

        public static void Start(Application app, Window win, MainVM vm, Tray tray, string dir, string only)
        {
            Directory.CreateDirectory(dir);
            var sink = new Sink();
            PresentationTraceSources.Refresh();
            PresentationTraceSources.DataBindingSource.Listeners.Add(sink);
            PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
            var log = new List<string>();

            win.Loaded += async (o, e) =>
            {
                try
                {
                    Motion.Allowed = false; // pictures must not catch a page half faded in
                    await vm.Start();
                    foreach (var lang in only != null ? new[] { only } : new[] { "tr", "en", "ru" })
                    {
                        vm.SwitchLang(lang);
                        foreach (var nav in vm.Nav.Where(n => !n.IsHeader).ToList())
                        {
                            vm.Current = nav;
                            await Settle(vm);
                            Save(win, Path.Combine(dir, lang + "-" + nav.Key + ".png"), log, lang + "/" + nav.Key);
                        }
                        foreach (var id in new[] { "tuner", "largefiles", "duplicates", "unattend" })
                        {
                            vm.OpenTool(vm.ToolGroups.SelectMany(g => g.Items).First(i => i.T.Id == id).T);
                            await Settle(vm);
                            Save(win, Path.Combine(dir, lang + "-" + id + ".png"), log, lang + "/" + id);
                        }
                        await Info(win, vm, dir, lang, log);
                    }
                    Motion.Allowed = true;
                    await Behaviour(win, vm, dir, log);
                    await Care(win, vm, dir, log);
                    await TrayPanel(win, vm, tray, dir, log);
                }
                catch (Exception ex) { log.Add("EXCEPTION " + ex); }
                log.AddRange(sink.Lines.Distinct().Select(l => "BINDING " + l));
                File.WriteAllLines(Path.Combine(dir, (only ?? "all") + "-report.txt"), log.DefaultIfEmpty("no problems"), Encoding.UTF8);
                app.Shutdown(log.Count == 0 ? 0 : 1);
            };
            win.Show();
        }

        private static async Task Settle(MainVM vm)
        {
            for (int i = 0; i < 200; i++)
            {
                await Task.Delay(40);
                await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                if (!vm.IsWorking) break;
            }
            await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        }

        private static void Save(Window win, string file, List<string> log, string where)
        {
            var root = (FrameworkElement)win.Content;
            root.UpdateLayout();
            Write(root, file);
            foreach (var t in Texts(root)) log.Add("CUT " + where + ": " + t);
        }

        private static int Scale = 1;

        private static void Write(FrameworkElement e, string file)
        {
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * Scale), (int)Math.Ceiling(e.ActualHeight * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var c = dv.RenderOpen())
            {
                c.DrawRectangle((Brush)Application.Current.Resources["Bg"], null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
                c.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
            }
            bmp.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(file)) enc.Save(fs);
        }

        /// <summary>Opens the real tooltip and the real popup of the round "i" on the current page.</summary>
        private static async Task Info(Window win, MainVM vm, string dir, string lang, List<string> log)
        {
            vm.Go("Gaming");
            await Settle(vm);
            var button = Find<ToggleButton>(win).First(t => t.Name == "info" && ((TweakVM)t.DataContext).T.Id == "game.hags");
            var popup = (Popup)((Grid)button.Parent).Children[1];
            button.IsChecked = true;
            await Settle(vm);
            if (!popup.IsOpen) log.Add("INFO popup did not open");
            Write((FrameworkElement)popup.Child, Path.Combine(dir, lang + "-info-popup.png"));
            foreach (var t in Texts(popup.Child)) log.Add("CUT info " + t);
            button.IsChecked = false;
            var tip = (ToolTip)button.ToolTip;
            tip.PlacementTarget = button;
            tip.IsOpen = true;
            await Settle(vm);
            Write(tip, Path.Combine(dir, lang + "-info-tip.png"));
            if (!Find<TextBlock>(tip).Any(t => t.Text.Length > 20)) log.Add("INFO tooltip is empty");
            tip.IsOpen = false;
        }

        /// <summary>Saves a picture of the next dialog and presses its first button.</summary>
        private static void AnswerDialog(Window main, string file, List<string> log)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            timer.Tick += (o, e) =>
            {
                var d = Application.Current.Windows.Cast<Window>().FirstOrDefault(w => w != main && w.IsVisible && w.Title == main.Title);
                if (d == null) return;
                timer.Stop();
                Write((FrameworkElement)d.Content, file);
                foreach (var t in Texts(d)) log.Add("CUT dialog " + t);
                Find<Button>(d).First().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            };
            timer.Start();
        }

        private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var c = VisualTreeHelper.GetChild(root, i);
                if (c is T) yield return (T)c;
                foreach (var x in Find<T>(c)) yield return x;
            }
        }

        /// <summary>Buttons through their commands, as a click would do it.</summary>
        private static async Task Behaviour(Window win, MainVM vm, string dir, List<string> log)
        {
            Action<bool, string> check = (ok, what) => { if (!ok) log.Add("BEHAVIOUR " + what); };
            var t = vm.Tweaks.First(x => x.CanApply && !x.HasChoices && x.State == Xyron.Core.TweakState.NotApplied);
            check(!t.Undo.CanExecute(null), "undo is enabled without a record");
            t.Apply.Execute(null);
            await Settle(vm);
            check(t.State == Xyron.Core.TweakState.Applied, "apply button: " + t.T.Id + " is " + t.State);
            check(!t.Apply.CanExecute(null) && t.Undo.CanExecute(null), "buttons after apply");
            vm.Go("history");
            await Settle(vm);
            check(vm.Records.Count == 1 && vm.Journal.Length > 0, "history after apply");
            t.Undo.Execute(null);
            await Settle(vm);
            check(t.State == Xyron.Core.TweakState.NotApplied && !t.CanUndo, "undo button: " + t.State);
            foreach (var q in new[] { "taskbar", "görev", "GÖREV", "мыш", "telemetr" }) { vm.Search = q; check(vm.Rows.Count > 0 && vm.Page == "tweaks", "search " + q); }
            vm.Search = "zzzz";
            check(vm.NoRows, "empty search");
            vm.Search = "";
            vm.Go("important");
            vm.SelectMust.Execute(null);
            check(vm.SelectedCount > 0 && vm.Tweaks.Where(x => x.Selected).All(x => x.IsMust && !x.IsRisky), "select very important");
            int chosen = vm.SelectedCount, start = vm.H.Journal.Count;
            var before = vm.Tweaks.Select(x => x.State).ToList();
            AnswerDialog(win, Path.Combine(dir, Loc.I.Lang + "-dialog-batch.png"), log);
            vm.ApplySelected.Execute(null);
            await Settle(vm);
            check(vm.H.Journal.Skip(start).First().StartsWith("RESTORE POINT"), "restore point must come first");
            check(vm.H.Engine.Store.All.Count() == chosen && vm.SelectedCount == 0, "batch apply: " + vm.H.Engine.Store.All.Count() + " of " + chosen + ", " + vm.Message);
            AnswerDialog(win, Path.Combine(dir, Loc.I.Lang + "-dialog-undo.png"), log);
            vm.UndoAll.Execute(null);
            await Settle(vm);
            check(!vm.H.Engine.Store.All.Any() && vm.Tweaks.Select(x => x.State).SequenceEqual(before), "undo everything");
            vm.SelectMust.Execute(null);
            vm.ClearSelection.Execute(null);
            check(vm.SelectedCount == 0, "clear selection");
            check(vm.H.Sys.DryRun, "preview must be a dry-run");
            string lang = Loc.I.Lang;
            foreach (var page in new[] { "Updates", "tuner" })
            {
                if (page == "tuner") vm.OpenTool(vm.ToolGroups.SelectMany(g => g.Items).First(i => i.T.Id == page).T); else vm.Go(page);
                foreach (var l in new[] { "en", "ru", "tr", lang })
                {
                    await Settle(vm);
                    vm.SwitchLang(l); // while the page is open
                    await Settle(vm);
                    foreach (var x in Texts((DependencyObject)win.Content)) log.Add("CUT after language switch on " + page + ": " + x);
                }
            }
            foreach (var k in Loc.All) foreach (var s in k.Value.All) check(!string.IsNullOrWhiteSpace(s), "empty text " + k.Key);
        }

        /// <summary>The care pages in dry-run: every button runs, nothing outside the app may change.</summary>
        private static async Task Care(Window win, MainVM vm, string dir, List<string> log)
        {
            Action<bool, string> check = (ok, what) => { if (!ok) log.Add("CARE " + what); };
            Func<string, bool> noted = start => { lock (vm.H.Journal) return vm.H.Journal.Any(x => x.StartsWith(start)); };
            string lang = Loc.I.Lang;

            vm.Go("boost");
            await Settle(vm);
            var host = (FrameworkElement)win.FindName("pageHost");
            await Task.Delay(400);
            check(Math.Abs(host.Opacity - 1) < 0.01 && Math.Abs(host.RenderTransform.Value.OffsetY) < 0.1, "page animation does not end");
            check(vm.Running != null && vm.Running.Count > 0 && vm.RunningSummary.Length > 0, "running apps are empty");
            check(!vm.CloseSelected.CanExecute(null), "close is enabled without a selection");
            vm.BoostNow.Execute(null);
            check(!vm.BoostNow.CanExecute(null), "boost can start twice");
            await Settle(vm);
            check(noted("TRIM MEMORY"), "boost: " + vm.Message);
            foreach (var r in vm.Running.Where(x => x.IsProtected)) { r.Selected = true; check(!r.Selected && !r.Close.CanExecute(null), "locked program: " + r.Name); }
            var app = vm.Running.FirstOrDefault(x => x.IsFree);
            if (app != null)
            {
                int id = app.A.Processes[0].Key;
                AnswerDialog(win, Path.Combine(dir, lang + "-dialog-close.png"), log);
                app.Close.Execute(null);
                await Settle(vm);
                check(noted("CLOSE "), "close: " + vm.Message);
                try { using (Process.GetProcessById(id)) { } } catch (ArgumentException) { log.Add("CARE a real program ended: " + app.Name); }
            }
            vm.MiniOn = true;
            await Settle(vm);
            var mini = Application.Current.Windows.Cast<Window>().FirstOrDefault(w => w.Title == "Xyron");
            check(mini != null && mini.IsVisible, "desktop bar does not open");
            if (mini != null) { await Task.Delay(400); Write((FrameworkElement)mini.Content, Path.Combine(dir, lang + "-mini.png")); foreach (var x in Texts(mini)) log.Add("CUT desktop bar " + x); }
            vm.MiniOn = false;
            check(!vm.MiniOn, "desktop bar does not close");

            vm.Go("health");
            await Settle(vm);
            check(vm.HealthItems != null && vm.HealthItems.Count >= 13 && vm.HealthItems.All(h => h.Title[0] != '?' && h.Detail.Length > 0 && h.Detail.IndexOf('{') < 0), "health items");
            foreach (var go in vm.HealthItems.Select(h => h.I.Go).Where(g => g != null)) check(vm.Nav.Any(n => n.Key == go) || vm.ToolGroups.SelectMany(g => g.Items).Any(i => i.T.Id == go), "health target " + go);

            vm.Go("popups");
            await Settle(vm);
            check(vm.Popups != null, "pop-ups are not loaded");
            var pop = vm.Popups == null ? null : vm.Popups.FirstOrDefault(x => x.IsFree);
            if (pop != null)
            {
                bool was = pop.IsOn;
                pop.Toggle.Execute(null);
                await Settle(vm);
                check(pop.IsOn != was, "pop-up switch: " + vm.Message);
                pop.Toggle.Execute(null);
                await Settle(vm);
                check(pop.IsOn == was, "pop-up switch back");
            }

            // Own test files next to the program, because program folders such as AppData are locked for removal.
            string box = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shots-" + Process.GetCurrentProcess().Id);
            Directory.CreateDirectory(box);
            try
            {
                var data = Enumerable.Range(0, 2 << 20).Select(i => (byte)(i % 251)).ToArray();
                foreach (var n in new[] { "a.zip", "b.zip", "c.zip" }) File.WriteAllBytes(Path.Combine(box, n), data);
                vm.Places.Add(box);
                vm.FileSize = 0;
                foreach (var page in new[] { "largefiles", "duplicates" })
                {
                    bool copies = page == "duplicates";
                    vm.OpenTool(vm.ToolGroups.SelectMany(g => g.Items).First(i => i.T.Id == page).T);
                    vm.Place = box;
                    vm.FileType = 5;
                    (copies ? vm.FindDuplicates : vm.FindLarge).Execute(null);
                    await Settle(vm);
                    var items = copies ? vm.DuplicateItems : vm.LargeItems;
                    check(items != null && items.Count(f => f.IsFile && f.IsFree) == 3, page + ": " + vm.Message);
                    if (items == null || items.Count == 0) continue;
                    if (copies) vm.SelectCopies.Execute(null); else items[0].Selected = true;
                    await Settle(vm);
                    Save(win, Path.Combine(dir, lang + "-" + page + "-found.png"), log, page + " with files");
                    check(items.Count(f => f.Selected) == (copies ? 2 : 1), page + " selection");
                    check(vm.RecycleFiles.CanExecute(null), page + " recycle button");
                    AnswerDialog(win, Path.Combine(dir, lang + "-dialog-recycle.png"), log);
                    vm.RecycleFiles.Execute(null);
                    await Settle(vm);
                    check(noted("RECYCLE " + box), page + " recycle: " + vm.Message);
                }
                check(Directory.GetFiles(box).Length == 3, "dry-run removed a real file");
            }
            finally { Directory.Delete(box, true); }

            vm.Go("tools");
            await Settle(vm);
            vm.LinkName = "Test";
            vm.LinkTarget = "C:\\yok\\x.exe";
            check(!vm.AddLink.CanExecute(null), "a missing file is accepted as a shortcut");
            vm.LinkTarget = "https://www.microsoft.com";
            check(vm.AddLink.CanExecute(null), "web shortcut is refused");
            vm.AddLink.Execute(null);
            await Settle(vm);
            check(vm.Links.Count == 1 && vm.LinkName == "", "shortcut is not added");
            vm.Links[0].Remove.Execute(null);
            check(vm.Links.Count == 0, "shortcut is not removed");
            // Only tools that stay inside the app in dry-run; the others would open real windows.
            foreach (var id in new[] { "chkdsk", "optimize", "netreset", "winsat", "iconcache", "docache", "battery", "scanquick", "scanfull", "flushdns", "taskbarundo" })
            {
                int before = vm.H.Journal.Count;
                bool asks = id == "chkdsk" || id == "optimize" || id == "netreset" || id == "winsat";
                if (asks) AnswerDialog(win, Path.Combine(dir, lang + "-dialog-tool.png"), log);
                vm.OpenTool(vm.ToolGroups.SelectMany(g => g.Items).First(i => i.T.Id == id).T);
                await Task.Delay(120);
                await Settle(vm);
                check(id == "taskbarundo" || vm.H.Journal.Count > before, "tool " + id + ": " + vm.Message);
            }
            vm.Go("apps");
            await Settle(vm);
            vm.AppSort = 1;
            var sizes = vm.Apps.Select(a => a.A.SizeKb).ToList();
            check(sizes.SequenceEqual(sizes.OrderByDescending(x => x)), "sort by size");
        }

        private static async Task TrayPanel(Window win, MainVM vm, Tray tray, string dir, List<string> log)
        {
            string lang = Loc.I.Lang;
            Action<bool, string> check = (ok, what) => { if (!ok) log.Add("TRAY " + what); };
            Func<string, int> noted = text => vm.H.Journal.Count(j => j.Contains(text));
            win.Hide();
            tray.Open();
            await Settle(vm);
            await Task.Delay(400);
            check(tray.Panel.IsVisible && vm.Ram > 0 && !vm.RunningLoading, "panel is empty");
            check(vm.TrayApps.All(a => a.IsFree && !a.A.HasWindow), "locked program or program with a window in the list");
            var area = SystemParameters.WorkArea;
            check(tray.Panel.Left >= area.Left && tray.Panel.Top >= area.Top && tray.Panel.Left + tray.Panel.ActualWidth <= area.Right && tray.Panel.Top + tray.Panel.ActualHeight <= area.Bottom, "panel is outside the screen");
            int before = noted("TRIM MEMORY");
            vm.BoostNow.Execute(null);
            await Settle(vm);
            check(noted("TRIM MEMORY") == before + 1 && vm.TrayNote == vm.Message && vm.TrayNote.Length > 0, "boost: " + vm.TrayNote);
            await Task.Delay(100);
            check(tray.Panel.Top + tray.Panel.ActualHeight <= area.Bottom, "panel leaves the screen when the result appears");
            Write((FrameworkElement)tray.Panel.Content, Path.Combine(dir, lang + "-tray.png"));
            foreach (var x in Texts(tray.Panel)) log.Add("CUT tray panel " + x);
            check(!vm.TrayClose.CanExecute(null), "close is enabled without a selection");
            if (vm.TrayApps.Count > 0)
            {
                vm.TraySelect.Execute(null);
                int chosen = vm.TrayApps.Count, closed = noted("CLOSE ");
                check(vm.TrayApps.All(a => a.Selected), "select all");
                AnswerDialog(win, Path.Combine(dir, lang + "-dialog-tray.png"), log);
                vm.TrayClose.Execute(null);
                await Settle(vm);
                check(noted("CLOSE ") - closed == chosen, "close: " + vm.Message);
                check(tray.Panel.IsVisible, "the question closes the panel");
                foreach (var a in vm.Running) a.Selected = false;
            }
            tray.Hide();
            check(!tray.Panel.IsVisible, "panel does not close");
            tray.Open();
            vm.TrayGo.Execute("health");
            await Settle(vm);
            check(win.IsVisible && !tray.Panel.IsVisible && vm.Page == "health", "open a page from the panel");
            check(vm.LoadLine().Length < 40, "tooltip is too long"); // Windows allows 63 characters

            string name = @"Local\XyronCheck" + Process.GetCurrentProcess().Id;
            using (var first = new SingleInstance(name))
            {
                int woken = 0;
                first.OnWake(() => System.Threading.Interlocked.Increment(ref woken));
                await Task.Run(() => { using (var second = new SingleInstance(name)) { check(first.IsFirst && !second.IsFirst, "second copy is not noticed"); second.WakeFirst(); } });
                await Task.Delay(200);
                check(woken == 1, "second copy does not wake the first one");
            }
        }

        /// <summary>A panel around the text can cut its last pixels although the text itself has room.</summary>
        private static bool IsClipped(TextBlock t)
        {
            for (var p = VisualTreeHelper.GetParent(t) as FrameworkElement; p != null && !(p is ScrollContentPresenter) && !(p is Window); p = VisualTreeHelper.GetParent(p) as FrameworkElement)
            {
                var clip = LayoutInformation.GetLayoutClip(p);
                if (clip != null && t.TransformToAncestor(p).TransformBounds(new Rect(t.RenderSize)).Bottom > clip.Bounds.Bottom + 0.2) return true;
            }
            return false;
        }

        private static IEnumerable<string> Texts(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var c = VisualTreeHelper.GetChild(root, i);
                var ui = c as UIElement;
                if (ui != null && !ui.IsVisible) continue;
                var combo = c as ComboBox;
                if (combo != null && combo.Items.Count > 0 && (combo.SelectedIndex < 0 || string.IsNullOrEmpty(Convert.ToString(combo.SelectionBoxItem)))) yield return "empty selection box";
                var t = c as TextBlock;
                if (t != null && t.Text.StartsWith("Xyron.")) yield return "type name " + t.Text;
                if (t != null && !string.IsNullOrEmpty(t.Text) && !"path".Equals(t.Tag))
                {
                    if (t.Text.StartsWith("?")) yield return "missing text " + t.Text;
                    var f = new FormattedText(t.Text, Loc.I.Culture, t.FlowDirection, new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, Brushes.Black, null, TextFormattingMode.Display, 1.0);
                    bool trimmed = t.TextTrimming != TextTrimming.None && t.TextWrapping == TextWrapping.NoWrap && f.WidthIncludingTrailingWhitespace > t.ActualWidth + 3;
                    if (trimmed || LayoutInformation.GetLayoutClip(t) != null || IsClipped(t)) yield return t.Text;
                }
                foreach (var x in Texts(c)) yield return x;
            }
        }
    }
}
#endif
