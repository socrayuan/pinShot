using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Automation;
using Image = System.Drawing.Image;
using Button = System.Windows.Controls.Button;
using System.Windows.Media.Imaging;
using Ole = System.Runtime.InteropServices.ComTypes;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using Forms = System.Windows.Forms;

namespace PinShot
{
    static class Tests
    {
        static int assertions;
        static void PumpUntil(Func<bool> done)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!done())
            {
                if (timer.Elapsed.TotalSeconds > 15) throw new TimeoutException("OCR response");
                Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(5);
            }
        }

        static string Execute(this App app, params string[] args)
        {
            var reply = app.ExecuteAsync(args);
            PumpUntil(() => reply.IsCompleted);
            return reply.GetAwaiter().GetResult();
        }

        static void Check(bool pass, string label)
        {
            if (!pass) throw new Exception(label);
            assertions++;
        }
        static void Has(string result, string pattern)
        {
            Check(result.Contains(pattern), "Expected " + pattern + " in " + result);
        }
        static void Click(App app, string name)
        {
            var button = (Button)app.Panel.FindName(name);
            Check(button.IsEnabled && button.IsVisible, "unavailable button " + name);
            button.Focus();
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            app.Panel.UpdateLayout();
        }

        static void Press(Window panel, Key key)
        {
            var input = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(panel), 0, key);
            input.RoutedEvent = Keyboard.PreviewKeyDownEvent;
            panel.RaiseEvent(input);
        }

        static double Linear(byte channel)
        {
            double c = channel / 255.0;
            return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
        }

        static double Luminance(Window panel, string name)
        {
            var color = ((System.Windows.Media.SolidColorBrush)panel.FindResource(name)).Color;
            return .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
        }

        static void Contrast(Window panel, string a, string b, double minimum = 4.5)
        {
            double x = Luminance(panel, a), y = Luminance(panel, b);
            double ratio = (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
            Check(ratio >= minimum, a + "/" + b + " contrast " + ratio);
        }

        static void CheckPanel(App app)
        {
            var panel = app.Panel;
            foreach (string bg in new[] { "Surface", "PanelFill" })
            {
                foreach (string fg in new[] { "Ink", "Muted", "Accent", "Error" })
                    Contrast(panel, fg, bg);
                Contrast(panel, "Ring", bg, 3);
                Contrast(panel, "ControlEdge", bg, 3);
            }
            Contrast(panel, "Ink", "KeyFill");
            Contrast(panel, "Accent", "Soft");
            Contrast(panel, "OnAccent", "Accent");
            Contrast(panel, "OnAccent", "Error");
            Contrast(panel, "Error", "Alert");
            Check(panel.Title == "pinShot" && panel.FindName("Select") == null && panel.FindName("Full") == null,
                "settings-only panel");
            Check(panel.AllowsTransparency && ((Border)panel.Content).CornerRadius.TopLeft >= 10, "round window");
            foreach (var id in new[] { "Min", "Hide", "ClipEdit", "Edit", "Startup", "Quit" })
            {
                var control = (Control)panel.FindName(id);
                Check(control.ActualHeight >= 44 && control.ActualWidth >= 44, id + " target");
                Check(control.FocusVisualStyle != null && control.Focusable &&
                    !string.IsNullOrEmpty(AutomationProperties.GetName(control)), id + " keyboard and accessibility");
            }
            var clip = (Button)panel.FindName("ClipEdit");
            var edit = (Button)panel.FindName("Edit");
            var hint = (TextBlock)panel.FindName("KeyHint");
            Check(AutomationProperties.GetAcceleratorKey(edit) == "Ctrl+Shift+F21", "accelerator label");
            Check(edit.TabIndex < clip.TabIndex, "keyboard order");
            Check(!((Button)panel.FindName("Clear")).IsVisible, "hide empty bulk action");
            var scroll = (ScrollViewer)panel.FindName("ContentScroll");
            double max = scroll.MaxHeight;
            Check(panel.ActualWidth <= 380 && panel.ActualHeight <= 320, "compact window");
            Check(!hint.IsVisible && !((TextBlock)panel.FindName("StartupHint")).IsVisible, "compact normal rows");
            scroll.MaxHeight = 148;
            panel.UpdateLayout();
            Check(scroll.ScrollableHeight > 0 && scroll.ScrollableWidth == 0, "short work area");
            scroll.MaxHeight = max;
            panel.UpdateLayout();
            Click(app,"Edit");
            Has(app.Execute("status"), "\"editingHotkey\":true");
            Check(((TextBlock)panel.FindName("Change")).IsVisible, "recording cancel is visible");
            Press(panel,Key.A);
            panel.UpdateLayout();
            Check(hint.IsVisible, "invalid shortcut is visible");
            Check(hint.Text.Contains("Ctrl") && AutomationProperties.GetHelpText(edit) == hint.Text, "inline validation");
            Preview(panel, "panel-recording");
            Press(panel,Key.Escape);
            Has(app.Execute("status"), "\"editingHotkey\":false");
            Check(!hint.Text.Contains("Ctrl") && !hint.IsVisible, "inline error clears");
            Click(app, "Edit");
            Press(panel,Key.Tab);
            Has(app.Execute("status"), "\"editingHotkey\":false");
            Click(app, "Edit");
            Has(app.Execute("cancel"), "\"editingHotkey\":false");
            Click(app, "ClipEdit");
            Has(app.Execute("status"), "\"editingMode\":\"clipboard\"");
            Press(panel,Key.A);
            Check(((TextBlock)panel.FindName("ClipKeyHint")).IsVisible && !hint.IsVisible, "clipboard error in correct row");
            Press(panel,Key.F18);
            Has(app.Execute("status"), "\"clipboardHotkey\":\"F18\"");
            Has(app.Execute("status"), "\"hotkey\":\"Ctrl+Shift+F21\"");
            Has(app.Execute("hotkey","clipboard","Shift+Ctrl+F21"), "hotkey_conflict");
            Has(app.Execute("hotkey","F18"), "hotkey_conflict");
            Has(app.Execute("hotkey","clipboard","F12"), "invalid_hotkey");
            Has(app.Execute("hotkey","clipboard","Ctrl+Shift+F20"), "\"clipboardHotkeyActive\":true");
            Has(app.Execute("tray","repair"), "tray_unavailable");
        }
        static Bitmap Fixture(Rectangle r)
        {
            var bmp = new Bitmap(r.Width, r.Height);
            using (var g = Graphics.FromImage(bmp)) g.Clear(Color.CornflowerBlue);
            return bmp;
        }

        static void CheckOcr(Settings config)
        {
            const string lines = "提取文字\r\nPinShot Test 2026";
            Check(Desktop.ClipboardText(lines).GetText(Forms.TextDataFormat.UnicodeText) == lines, "Unicode clipboard");
            string copied = null;
            int writes = 0;
            bool blocked = false;
            var pending = new TaskCompletionSource<string>();
            Func<Bitmap,Task<string>> read = bmp => pending.Task;
            using (var app = new App(config, Fixture, bmp => {}, false, true, bmp => read(bmp), value => {
                if (blocked) throw new ExternalException();
                copied = value;
                writes++;
            }))
            {
                Has(app.Execute("ocr"), "invalid_argument");
                Has(app.Execute("ocr", "bad"), "invalid_argument");
                Has(app.Execute("ocr", "1", "extra"), "invalid_argument");
                Has(app.Execute("ocr", "1"), "not_found");
                Has(app.Execute("capture", "0", "0", "240", "80"), "\"ocrStatus\":\"none\"");
                var pin = Forms.Application.OpenForms.OfType<Pin>().Single();
                var item = pin.ContextMenuStrip.Items[1];
                Has(app.Execute("zoom", "1", "50"), "\"zoom\":50");
                item.PerformClick();
                Check(!item.Enabled, "disabled during recognition");
                Has(app.Execute("status"), "\"ocrStatus\":\"pending\"");
                Has(app.Execute("ocr", "1"), "\"code\":\"busy\"");
                pending.SetResult(lines);
                PumpUntil(() => item.Enabled);
                Check(writes == 1 && copied == lines, "menu copies multiline Unicode text");
                string status = app.Execute("status");
                Has(status, "\"ocrStatus\":\"ok\"");
                Check(!status.Contains("PinShot Test"), "status omits recognized text");

                read = bmp => {
                    if (bmp.Width != 240 || bmp.Height != 80 || ReferenceEquals(pin.Image, bmp))
                        throw new Exception("expected original-size snapshot");
                    return Task.FromResult(lines);
                };
                string result = app.Execute("ocr", "1");
                Has(result, "\"text\":" + Protocol.Json(lines));
                Has(result, "\"copyStatus\":\"skipped\"");
                Check(writes == 1, "query preserves clipboard");
                blocked = true;
                result = app.Execute("ocr", "1", "copy");
                Has(result, "\"copied\":false");
                Has(result, "\"copyStatus\":\"clipboard_busy\"");
                Has(result, "PinShot Test");
                Has(app.Execute("status"), "\"lastCopy\":\"clipboard_busy\"");
                blocked = false;
                var key = new Forms.KeyEventArgs(Forms.Keys.Control | Forms.Keys.T);
                typeof(Forms.Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance).Invoke(pin, new object[] { key });
                PumpUntil(() => item.Enabled);
                Check(key.SuppressKeyPress && writes == 2, "Ctrl+T retries text copy");
                Has(app.Execute("status"), "\"lastCopy\":\"ok\"");
                read = bmp => Task.FromResult(" \r\n");
                Has(app.Execute("ocr", "1", "copy"), "\"code\":\"no_text\"");
                Has(app.Execute("status"), "\"ocrStatus\":\"no_text\"");
                read = bmp => { throw new Fault("ocr_unavailable", "language"); };
                Has(app.Execute("ocr", "1", "copy"), "\"code\":\"ocr_unavailable\"");
                read = bmp => { throw new InvalidOperationException(); };
                Has(app.Execute("ocr", "1"), "\"code\":\"ocr_failed\"");
                Check(item.Enabled && writes == 2, "errors preserve clipboard and allow retry");
                pending = new TaskCompletionSource<string>();
                read = bmp => pending.Task;
                var request = app.ExecuteAsync("ocr", "1", "copy");
                Has(app.Execute("close", "1"), "\"pins\":[]");
                pending.SetResult(lines);
                PumpUntil(() => request.IsCompleted);
                Has(request.Result, "not_found");
                Check(writes == 2, "closed pin cannot overwrite clipboard");
            }
        }

        static void CheckWindowsOcr(Settings config)
        {
            using (var app = new App(config, r => {
                var bmp = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(bmp))
                using (var font = new Font("Microsoft YaHei UI", 22, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.White);
                    if (r.Width > 200)
                        g.DrawString("PinShot Test 2026\n提取文字", font, Brushes.Black, 10, 10);
                }
                return bmp;
            }, bmp => {}, false, true))
            {
                Has(app.Execute("capture", "0", "0", "440", "140"), "\"id\":1");
                Has(app.Execute("zoom", "1", "25"), "\"zoom\":25");
                string result = app.Execute("ocr", "1");
                Console.WriteLine(result);
                Has(result, "PinShot Test 2026");
                Has(app.Execute("capture", "0", "0", "120", "90"), "\"id\":2");
                Has(app.Execute("ocr", "2"), "\"code\":\"no_text\"");
            }
        }

        static void Preview(Window panel, string name)
        {
            panel.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(panel.ActualWidth),(int)Math.Ceiling(panel.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bmp.Render(panel);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using (var file = File.Create("obj/" + name + ".png")) encoder.Save(file);
        }

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);

        // Only the size, test HWND and icon ID are needed for NIM_DELETE (Windows x64).
        [StructLayout(LayoutKind.Sequential, Size = 976)]
        struct DeleteIcon { public int size; public IntPtr window; public uint id; }

        [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", ExactSpelling = true)]
        static extern bool Notify(uint action, ref DeleteIcon icon);

        static void CheckTray(Settings config, bool requireRegistration)
        {
            using (var app = new App(config, Fixture, bmp => {}, true, true))
            {
                var handle = new System.Windows.Interop.WindowInteropHelper(app.Panel).Handle;
                var entry = new DeleteIcon { size = Marshal.SizeOf(typeof(DeleteIcon)), window = handle, id = 1 };
                if (!requireRegistration && app.Execute("status").Contains("\"trayError\":5"))
                {
                    Has(app.Execute("hide"), "tray_unavailable");
                    Has(app.Execute("status"), "\"visible\":true");
                    Console.WriteLine("PASS: denied tray registration keeps window accessible. Run --tray-test in the install directory for Explorer integration.");
                    return;
                }
                Has(app.Execute("status"), "\"trayRegistered\":true");
                Has(app.Execute("status"), "\"visible\":false");
                Has(app.Execute("show"), "\"visible\":true");
                Check(Notify(2, ref entry), "remove only the test icon");
                Has(app.Execute("hide"), "\"trayRegistered\":true");
                Has(app.Execute("status"), "\"trayError\":0");
                Check(Notify(2, ref entry), "hide restored test icon");
                SendMessage(handle, RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero);
                app.Panel.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => {}));
                Check(Notify(2, ref entry), "taskbar recreation restored test icon");
                Has(app.Execute("tray","repair"), "\"trayRegistered\":true");
                SendMessage(handle, 0x8000 + 54, IntPtr.Zero, new IntPtr((1 << 16) | 0x400));
                Has(app.Execute("status"), "\"visible\":true");
                Click(app, "Hide");
                Has(app.Execute("status"), "\"visible\":false");
                SendMessage(handle, 0x8000 + 54, IntPtr.Zero, new IntPtr((1 << 16) | 0x401));
                Has(app.Execute("status"), "\"visible\":true");
                app.Panel.Close();
                app.Panel.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => {}));
                Has(app.Execute("status"), "\"visible\":false");
                Check(Notify(2, ref entry), "close to tray preserves Explorer icon");
            }
        }

        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(System.Drawing.Point pt);

        [DllImport("ole32.dll")]
        static extern void ReleaseStgMedium(ref Ole.STGMEDIUM medium);

        // Request the Windows CF_BITMAP transfer format without replacing the user's clipboard.
        static void CheckClipboard(Bitmap bmp)
        {
            Ole.IDataObject data = Desktop.ClipboardImage(bmp);
            var format = new Ole.FORMATETC { cfFormat = 2, dwAspect = Ole.DVASPECT.DVASPECT_CONTENT,
                lindex = -1, tymed = Ole.TYMED.TYMED_GDI };
            Ole.STGMEDIUM medium;
            data.GetData(ref format, out medium);
            try
            {
                using (var result = Image.FromHbitmap(medium.unionmember))
                {
                    Check(result.Size == bmp.Size, "clipboard dimensions");
                    Check(result.GetPixel(0,0).ToArgb() == Color.CornflowerBlue.ToArgb(), "clipboard image");
                }
            }
            finally { ReleaseStgMedium(ref medium); }
        }

        static void CheckCapture()
        {
            using (var target = new Forms.Form { FormBorderStyle = Forms.FormBorderStyle.None,
                TopMost = true, BackColor = Color.CornflowerBlue, StartPosition = Forms.FormStartPosition.CenterScreen,
                Size = new System.Drawing.Size(220, 150) })
            {
                target.Show();
                target.Refresh();
                var sample = target.PointToScreen(new System.Drawing.Point(65,50));
                if (WindowFromPoint(sample) != target.Handle ||
                    WindowFromPoint(new System.Drawing.Point(sample.X+40,sample.Y+30)) != target.Handle)
                    throw new Exception("Test window obscured, skipping screen read.");
                using (var capture = Desktop.Grab(new Rectangle(sample.X,sample.Y,40,30)))
                    Check(capture.GetPixel(5,5).ToArgb() == Color.CornflowerBlue.ToArgb(), "screen pixel");
            }
        }

        static void Drag(Forms.Form form, int x, int y, int dx, int dy)
        {
            IntPtr handle = form.Handle;
            SendMessage(handle, 0x201, new IntPtr(1), new IntPtr(x | y << 16));
            var end = new IntPtr((x+dx) | (y+dy) << 16);
            SendMessage(handle, 0x200, new IntPtr(1), end);
            SendMessage(handle, 0x202, IntPtr.Zero, end);
        }

        static void CheckOverlay()
        {
            var area = new Rectangle(50, 50, 320, 180);
            using (var white = new Bitmap(area.Width, area.Height))
            using (var output = new Bitmap(area.Width, area.Height))
            {
                using (var g = Graphics.FromImage(white)) g.Clear(Color.White);
                using (var selector = new Selector(white, area, (crop, rect) => {
                    Check(crop != null && crop.GetPixel(0,0).ToArgb() == Color.White.ToArgb(),
                        "overlay excluded from crop");
                    crop.Dispose();
                }))
                {
                    selector.Show();
                    SendMessage(selector.Handle, 0x201, new IntPtr(1), new IntPtr(20 | 20 << 16));
                    SendMessage(selector.Handle, 0x200, new IntPtr(1), new IntPtr(180 | 110 << 16));
                    selector.DrawToBitmap(output, selector.ClientRectangle);
                    Check(output.GetPixel(60,60).ToArgb() == Color.White.ToArgb(), "untinted selection");
                    Check(output.GetPixel(60,20).B > 240 && output.GetPixel(60,18).B < 60, "two-tone selection border");
                    output.Save("obj/selection.png", System.Drawing.Imaging.ImageFormat.Png);
                    SendMessage(selector.Handle, 0x202, IntPtr.Zero, new IntPtr(180 | 110 << 16));
                }
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            string link = Path.GetFullPath("obj/startup-test-" + Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                Check(Shortcut.Parse("alt+CTRL+7").Text == "Ctrl+Alt+7", "normalize");
                Check(Shortcut.Parse("F8").Key == 119, "F8");
                Check(Shortcut.Parse("PrtSc").Key == 44, "PrtSc");
                Check(Desktop.Between(new System.Drawing.Point(99,12), new System.Drawing.Point(-12,42)) ==
                    new Rectangle(-12,12,111,30), "reverse drag");
                var wpf = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (args.Length == 1 && args[0] == "--ocr-test")
                {
                    var testConfig = new Settings(null, null, link, Path.GetFullPath("obj/test.exe"));
                    CheckOcr(testConfig);
                    CheckWindowsOcr(testConfig);
                    wpf.Shutdown();
                    Console.WriteLine("PASS: pin OCR and Windows engine");
                    return 0;
                }
                if (args.Length == 1 && args[0] == "--tray-test")
                {
                    CheckTray(new Settings(null, null, link, Path.GetFullPath("obj/test.exe")), true);
                    wpf.Shutdown();
                    Console.WriteLine("PASS: tray registration, hide, restore, TaskbarCreated, repair, activation");
                    return 0;
                }
                if (args.Length >= 1 && args[0] == "--preview")
                {
                    var preview = Settings.ForUser(Path.GetFullPath(args.Length > 1 ? args[1] : @"bin\PinShot.exe"));
                    using (var app = new App(preview, Fixture, bmp => {}, false))
                        Preview(app.Panel, "PinShot");
                    wpf.Shutdown();
                    return 0;
                }
                CheckCapture();
                CheckOverlay();
                string path = Path.GetFullPath("obj/test-key.txt");
                File.WriteAllText(path, "Ctrl+Shift+F21");
                string exe = Path.GetFullPath(@"obj\PinShot Test.exe");
                string portable = Path.GetFullPath("obj/test-portable-" + Guid.NewGuid().ToString("N") + ".txt");
                var config = new Settings(path, portable, link, exe);
                var clipFile = Path.ChangeExtension(path, "clipboard.txt");
                File.WriteAllText(clipFile, "Ctrl+Shift+F19");
                CheckTray(config, false);
                CheckOcr(config);
                string source;
                Check(config.LoadHotkey(out source) == "Ctrl+Shift+F21" && source == "file", "legacy key");
                var unavailable = new Settings(null, Path.Combine(path,"invalid"), null, exe);
                Check(unavailable.Startup == "unavailable", "startup read failure");
                try { unavailable.SetStartup(true); throw new Exception("expected startup_failed"); }
                catch (Fault ex) { Check(ex.Code == "startup_failed", "startup write failure"); }
                Check(unavailable.SaveHotkey("Ctrl+F18") == "session", "session fallback");
                var fileOnly = new Settings(path, null, null, exe);
                Check(fileOnly.SaveHotkey("Ctrl+F18") == "file", "file fallback");
                Check(fileOnly.LoadHotkey(out source) == "Ctrl+F18", "file roundtrip");
                Check(fileOnly.SaveHotkey("Ctrl+Shift+F21") == "file", "replace fallback");
                using (var hidden = new Forms.Form())
                {
                    var memoryKey = new Shortcut(hidden.Handle, unavailable);
                    memoryKey.Set("Ctrl+F20", true);
                    Check(memoryKey.Active && memoryKey.Value == "Ctrl+F20" && memoryKey.Storage == "session",
                        "save failure keeps the requested shortcut active");
                    memoryKey.Release();
                }
                int copies = 0;
                bool blocked = false;
                using (var app = new App(config, Fixture, bmp => {
                    if (blocked) throw new ExternalException();
                    CheckClipboard(bmp);
                    copies++;
                }, false))
                {
                    Preview(app.Panel, "panel");
                    CheckPanel(app);
                    Has(app.Execute("status"), "\"hotkeyActive\":true");
                    Has(app.Execute("status"), "\"startup\":false");
                    Has(app.Execute("startup","maybe"), "invalid_argument");
                    Has(app.Execute("startup","on","invalid"), "invalid_argument");
                    Has(app.Execute("startup","on"), "\"startup\":true");
                    Has(app.Execute("startup","on"), "\"startupState\":\"on\"");
                    var toggle = (System.Windows.Controls.CheckBox)app.Panel.FindName("Startup");
                    Check(toggle.IsChecked == true, "CLI updates checkbox");
                    Check(File.Exists(link), "shortcut created");
                    toggle.IsChecked = false;
                    toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(config.Startup == "off", "checkbox updates settings");
                    Check(!File.Exists(link), "shortcut removed");
                    Has(app.Execute("startup","on","confirm"), "\"startup\":true");
                    Has(app.Execute("startup","off"), "\"startup\":false");
                    Directory.CreateDirectory(link);
                    try
                    {
                        Has(app.Execute("startup","on"), "startup_conflict");
                        Has(app.Execute("startup","off"), "startup_conflict");
                        app.Panel.UpdateLayout();
                        var warning = (TextBlock)app.Panel.FindName("StartupHint");
                        Check(warning.IsVisible && !toggle.IsEnabled && warning.Text.Contains("同名"), "show startup conflict");
                        Preview(app.Panel, "panel-conflict");
                        Check(Directory.Exists(link), "preserve unrelated entry");
                    }
                    finally { Directory.Delete(link); }
                    var previous = new Settings(path, portable, link, @"C:\Old\PinShot.exe");
                    previous.SetStartup(true);
                    Has(app.Execute("status"), "\"startupState\":\"other_path\"");
                    Has(app.Execute("startup","on"), "\"startup\":true");
                    Has(app.Execute("startup","off"), "\"startup\":false");
                    Has(app.Execute("startup","off"), "\"startup\":false");
                    Has(app.Execute("hotkey","Alt+Shift+F22"), "\"hotkey\":\"Alt+Shift+F22\"");
                    Check(config.LoadHotkey(out source) == "Alt+Shift+F22" && source == "file", "persist");
                    Has(app.Execute("hotkey","F12"), "invalid_hotkey");
                    Has(app.Execute("hotkey","A"), "invalid_hotkey");
                    Has(app.Execute("hotkey","Ctrl+Ctrl+C"), "invalid_hotkey");
                    // The existing registration must survive a failed change.
                    using (var hidden = new Forms.Form())
                    {
                        var other = new Shortcut(hidden.Handle, config);
                        other.Set("Ctrl+F23", false);
                        Has(app.Execute("hotkey","Ctrl+F23"), "hotkey_unavailable");
                        other.Release();
                    }
                    Has(app.Execute("status"), "Alt+Shift+F22");
                    Has(app.Execute("capture","0","0","1","2"), "invalid_region");
                    Has(app.Execute("capture","1","2","2147483647","7"), "invalid_region");
                    Has(app.Execute("capture","0","0","120","90"), "\"copied\":true");
                    Has(app.Execute("status"), "\"imageWidth\":120");
                    Has(app.Execute("move","1","50","30"), "\"x\":50");
                    var pin = Forms.Application.OpenForms.OfType<Pin>().Single();
                    var menu = pin.ContextMenuStrip;
                    menu.Show(pin, new System.Drawing.Point(15, 15));
                    menu.Items[0].Select();
                    using (var preview = new Bitmap(menu.Width, menu.Height))
                    {
                        menu.DrawToBitmap(preview, menu.ClientRectangle);
                        preview.Save("obj/pin-menu.png", System.Drawing.Imaging.ImageFormat.Png);
                        Check(menu.Items.Count == 5 && menu.Items[0].Available &&
                            menu.Items[1].Text == "提取文字" &&
                            ((Forms.ToolStripMenuItem)menu.Items[1]).ShortcutKeyDisplayString == "Ctrl+T", "pin menu actions");
                    }
                    menu.Close();
                    Check(pin.Size == new System.Drawing.Size(122,92), "small image size " + pin.Size);
                    Drag(pin, 10, 10, 20, 20);
                    Check(pin.Left == 70 && pin.Top == 50, "mouse drag " + pin.Bounds);
                    Has(app.Execute("zoom","1","150"), "\"zoom\":150");
                    Has(app.Execute("move","1","999999","999999"), "offscreen");
                    Has(app.Execute("zoom","1","0"), "invalid_argument");
                    Has(app.Execute("copy","1"), "\"ok\":true");
                    Check(copies == 2, "capture and recopy");
                    blocked = true;
                    Has(app.Execute("capture","full"), "\"copied\":false");
                    Has(app.Execute("copy","2"), "clipboard_busy");
                    blocked = false;
                    Has(app.Execute("copy","2"), "\"ok\":true");
                    Has(app.Execute("show"), "\"visible\":true");
                    Click(app, "Clear");
                    Has(app.Execute("status"), "\"pendingAction\":\"close_all\"");
                    Check(((TextBlock)app.Panel.FindName("Count")).Text == "2 张", "pin count with context");
                    Preview(app.Panel, "panel-confirm");
                    var confirmBar = (StackPanel)app.Panel.FindName("ConfirmBar");
                    Check(confirmBar.IsVisible && confirmBar.ActualWidth >= confirmBar.DesiredSize.Width,
                        "confirmation buttons fit");
                    Check(((TextBlock)app.Panel.FindName("Footer")).ActualHeight <= 44, "compact confirmation");
                    Press(app.Panel, Key.Escape);
                    Has(app.Execute("status"), "\"pendingAction\":null");
                    Has(app.Execute("status"), "\"id\":1");
                    Click(app, "Quit");
                    Has(app.Execute("status"), "\"pendingAction\":\"quit\"");
                    Has(app.Execute("cancel"), "\"pendingAction\":null");
                    Check(!app.Stopping, "cancel quit");
                    Has(app.Execute("close","1"), "\"id\":2");
                    Has(app.Execute("close","1"), "not_found");
                    Click(app, "Clear");
                    Click(app, "Proceed");
                    Has(app.Execute("status"), "\"pins\":[]");
                    Has(app.Execute("close","all"), "\"pins\":[]");
                    Has(app.Execute("show"), "\"visible\":true");
                    Has(app.Execute("capture","select"), "\"selecting\":true");
                    Has(app.Execute("capture","full"), "\"code\":\"selecting\"");
                    Has(app.Execute("cancel"), "\"lastSelection\":\"cancelled\"");
                    Has(app.Execute("cancel"), "not_selecting");
                    Has(app.Execute("capture","select"), "\"selecting\":true");
                    SendMessage(Forms.Application.OpenForms.OfType<Selector>().Single().Handle, 0x100, new IntPtr(27), IntPtr.Zero);
                    Has(app.Execute("status"), "\"selecting\":false");
                    Has(app.Execute("hide"), "\"visible\":false");
                    SendMessage(new System.Windows.Interop.WindowInteropHelper(app.Panel).Handle,
                        0x0312, new IntPtr(102), IntPtr.Zero);
                    Has(app.Execute("status"), "\"selecting\":true");
                    var select = Forms.Application.OpenForms.OfType<Selector>().Single();
                    var v = Forms.SystemInformation.VirtualScreen;
                    Drag(select, 180-v.Left, 150-v.Top, -100, -80);
                    string status = app.Execute("status");
                    Has(status, "\"lastSelection\":\"completed\"");
                    Has(status, "\"imageWidth\":100");
                    Has(status, "\"imageHeight\":80");
                    Check(copies == 4, "one copy per successful capture or explicit copy");
                    Has(app.Execute("capture","clipboard","0","0","20","15"), "\"pin\":null");
                    Has(app.Execute("status"), "\"imageWidth\":100");
                    Check(Forms.Application.OpenForms.OfType<Pin>().Count() == 1 && copies == 5,
                        "clipboard only preserves existing pins");
                    SendMessage(Forms.Application.OpenForms.OfType<Pin>().Single().Handle, 0x100, new IntPtr(27), IntPtr.Zero);
                    Has(app.Execute("status"), "\"pins\":[]");
                    Has(app.Execute("capture","clipboard","full"), "\"copied\":true");
                    Has(app.Execute("capture","clipboard","0","0","0","1"), "invalid_region");
                    Has(app.Execute("capture","clipboard"), "invalid_argument");
                    Has(app.Execute("capture","clipboard","select"), "\"mode\":\"clipboard\"");
                    Check(Forms.Application.OpenForms.OfType<Selector>().Single().Text.Contains("仅复制截图"), "capture mode label");
                    Has(app.Execute("cancel"), "\"lastSelection\":\"cancelled\"");
                    Check(copies == 6, "cancel does not copy");
                    SendMessage(new System.Windows.Interop.WindowInteropHelper(app.Panel).Handle,
                        0x0312, new IntPtr(201), IntPtr.Zero);
                    Has(app.Execute("status"), "\"selecting\":true");
                    Drag(Forms.Application.OpenForms.OfType<Selector>().Single(), 180-v.Left, 150-v.Top, -100, -80);
                    var clipStatus = app.Execute("status");
                    Has(clipStatus, "\"lastSelectionMode\":\"clipboard\"");
                    Has(clipStatus, "\"lastSelection\":\"completed\"");
                    Has(clipStatus, "\"lastSelectedId\":null");
                    Has(clipStatus, "\"pins\":[]");
                    Check(copies == 7 && !Forms.Application.OpenForms.OfType<Pin>().Any(), "clipboard hotkey creates no pin");
                    blocked = true;
                    Has(app.Execute("capture","clipboard","0","0","30","20"), "clipboard_busy");
                    Has(app.Execute("capture","clipboard","select"), "\"selecting\":true");
                    Drag(Forms.Application.OpenForms.OfType<Selector>().Single(), 180-v.Left, 150-v.Top, -100, -80);
                    Has(app.Execute("status"), "\"lastSelection\":\"failed\"");
                    Has(app.Execute("status"), "\"lastCopy\":\"clipboard_busy\"");
                    Has(app.Execute("status"), "\"pins\":[]");
                    blocked = false;
                    Has(app.Execute("hide"), "\"visible\":false");
                    Has(app.Execute("bad-command"), "invalid_argument");
                    Has(app.Execute("quit"), "\"stopping\":true");
                }
                var blockedDir = new Settings(Path.Combine(path,"invalid"), portable, link, exe);
                Check(config.ClipboardKeys().LoadHotkey(out source) == "Ctrl+Shift+F20", "independent clipboard settings");
                File.Delete(clipFile);
                Check(blockedDir.ClipboardKeys().SaveHotkey("Ctrl+F17") == "portable", "portable clipboard setting");
                Check(blockedDir.SaveHotkey("Alt+Shift+F22") == "portable", "unwritable profile fallback");
                using (var app = new App(blockedDir, Fixture, bmp => {}, false, true))
                {
                    Has(app.Execute("status"), "\"visible\":false");
                    Has(app.Execute("status"), "\"hotkeyActive\":true");
                    Has(app.Execute("status"), "\"hotkey\":\"Alt+Shift+F22\"");
                    Has(app.Execute("hotkey","Ctrl+F20"), "\"hotkeyStorage\":\"portable\"");
                    Has(app.Execute("show"), "\"visible\":true");
                }
                using (var app = new App(blockedDir, Fixture, bmp => {}, false))
                {
                    Has(app.Execute("status"), "\"hotkey\":\"Ctrl+F20\"");
                    Has(app.Execute("status"), "\"clipboardHotkey\":\"Ctrl+F17\"");
                    if (app.Execute("hotkey", "Ctrl+Alt+Shift+F19").Contains("\"ok\":true"))
                    {
                        app.Panel.UpdateLayout();
                        var edit = (Button)app.Panel.FindName("Edit");
                        Check(edit.ActualWidth >= edit.DesiredSize.Width - 1, "long shortcut fits");
                    }
                }
                // Read the widest supported combination even if another application has registered it.
                File.WriteAllText(portable, "Ctrl+Alt+Shift+PrintScreen");
                using (var app = new App(blockedDir, Fixture, bmp => {}, false))
                {
                    var panel = app.Panel;
                    var scroll = (ScrollViewer)panel.FindName("ContentScroll");
                    var edit = (Button)panel.FindName("Edit");
                    var caps = (StackPanel)panel.FindName("Caps");
                    Has(app.Execute("status"), "\"hotkey\":\"Ctrl+Alt+Shift+PrintScreen\"");
                    Preview(panel, "panel-long");
                    Check(caps.Children.Count == 4 && ((TextBlock)((Border)caps.Children[3]).Child).Text == "PrtSc",
                        "PrintScreen compact key label");
                    Check(AutomationProperties.GetName(edit).Contains("PrintScreen"), "spoken shortcut stays complete");
                    scroll.MaxHeight = 148;
                    panel.UpdateLayout();
                    var pencil = (FrameworkElement)panel.FindName("Pencil");
                    var end = pencil.TranslatePoint(new System.Windows.Point(pencil.ActualWidth, 0), edit);
                    Check(scroll.ScrollableHeight > 0 && end.X <= edit.ActualWidth &&
                        edit.TranslatePoint(end, scroll).X <= scroll.ViewportWidth, "long shortcut and pencil fit with scrollbar");
                }
                File.Delete(portable);
                File.Delete(Path.ChangeExtension(portable, "clipboard.txt"));
                wpf.Shutdown();
                Console.WriteLine("PASS: {0} assertions", assertions);
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally { if (File.Exists(link)) File.Delete(link); }
        }
    }
}

