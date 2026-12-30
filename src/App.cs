using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using D = System.Drawing;
using Forms = System.Windows.Forms;

namespace PinShot
{
    sealed class App : IDisposable
    {
        const string DefaultFooter = "点击键帽修改快捷键";
        readonly System.Windows.Threading.DispatcherTimer feedback = new System.Windows.Threading.DispatcherTimer {
            Interval = TimeSpan.FromSeconds(4)
        };
        string pendingAction;
        public readonly Window Panel;
        readonly TrayIcon tray;
        readonly Forms.ToolStripMenuItem clearPins, pinCapture, clipCapture;
        readonly Forms.ContextMenuStrip menu;
        readonly D.Icon icon;
        readonly Shortcut shortcut, clipShortcut;
        Shortcut editing;
        bool recording { get { return editing != null; } }
        readonly Settings settings;
        readonly Dictionary<int,Pin> pins = new Dictionary<int,Pin>();
        readonly Func<D.Rectangle, D.Bitmap> grab;
        readonly Action<D.Bitmap> copy;
        readonly Func<D.Bitmap, Task<string>> recognize;
        readonly Action<string> copyText;
        int serial;
        bool restorePanel, busy, selectionClipboard;
        string pendingStartup;
        public volatile bool Stopping;
        Selector selector;
        string lastCopy = "none";
        string lastSelection = "none";
        int? lastSelectedId;

        [STAThread]
        static void Main(string[] args)
        {
            bool startInTray = args.Length == 1 && args[0] == "--tray";
            using (var gate = new System.Threading.Mutex(false, @"Local\" + Protocol.Name))
            {
                bool owner;
                try { owner = gate.WaitOne(0); }
                catch (System.Threading.AbandonedMutexException) { owner = true; }
                if (!owner)
                {
                    if (!startInTray)
                        try { Protocol.Call(new[] { "show" }); } catch (Exception) { }
                    return;
                }
                try
                {
                    var wpf = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    using (var app = new App(Settings.ForUser(), Desktop.Grab, Desktop.Copy, true, startInTray))
                    {
                        Protocol.Serve(command => wpf.Dispatcher.Invoke(() => app.ExecuteAsync(command)).GetAwaiter().GetResult(),
                            () => app.Stopping, () => wpf.Dispatcher.BeginInvoke(new Action(wpf.Shutdown)));
                        wpf.Run();
                    }
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "pinShot · 无法启动"); }
                finally { gate.ReleaseMutex(); }
            }
        }

        T Get<T>(string name) where T : class { return (T)Panel.FindName(name); }
        Brush Paint(string name) { return (Brush)Panel.FindResource(name); }

        public App(Settings config, Func<D.Rectangle,D.Bitmap> capture, Action<D.Bitmap> clipboard, bool notify,
            bool startInTray = false, Func<D.Bitmap, Task<string>> recognize = null, Action<string> copyText = null)
        {
            settings = config;
            grab = capture;
            copy = clipboard;
            this.recognize = recognize ?? Ocr.Read;
            this.copyText = copyText ?? Desktop.CopyText;
            var assembly = Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream("Panel.xaml"))
                Panel = (Window)XamlReader.Load(stream);
            Get<TextBlock>("Footer").Text = DefaultFooter;
            Get<ScrollViewer>("ContentScroll").MaxHeight = Math.Max(148, SystemParameters.WorkArea.Height - 140);
            feedback.Tick += delegate { ResetFeedback(); };
            icon = D.Icon.ExtractAssociatedIcon(assembly.Location);
            Panel.Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            Get<Image>("Brand").Source = Panel.Icon;
            Panel.Closing += (s,e) => {
                if (!Stopping)
                {
                    e.Cancel = true;
                    Panel.Dispatcher.BeginInvoke(new Action(() => Run("hide")));
                }
            };
            Panel.Activated += delegate { Panel.Topmost = pins.Count > 0; RefreshStartup(); };
            Panel.Deactivated += delegate { Panel.Topmost = false; if (recording) EndRecording(); };
            Panel.PreviewKeyDown += Record;
            Panel.PreviewKeyUp += (s,e) => {
                int vk = KeyInterop.VirtualKeyFromKey(e.Key);
                if (recording && vk == 44) { e.Handled = true; SaveKey(44); }
            };
            Get<Grid>("Header").MouseLeftButtonDown += (s,e) => {
                if (e.LeftButton == MouseButtonState.Pressed) Panel.DragMove();
            };
            Get<Button>("Min").Click += delegate { Run("minimize"); };
            Get<Button>("Hide").Click += delegate { Run("hide"); };
            Get<Button>("Clear").Click += delegate { Ask("close_all"); };
            Get<Button>("Quit").Click += delegate { Ask("quit"); };
            Get<Button>("Keep").Click += delegate { CancelPrompt(true); };
            Get<Button>("Proceed").Click += delegate {
                var action = pendingAction;
                CancelPrompt(false);
                if (action == "quit") Stop();
                if (action == "close_all") { Run("close","all"); Get<Button>("Edit").Focus(); }
            };
            Get<CheckBox>("Startup").Click += (s,e) => {
                Run("startup", Get<CheckBox>("Startup").IsChecked == true ? "on" : "off");
                RefreshStartup();
            };
            Get<Button>("ConfirmStartup").Click += delegate {
                if (pendingStartup != null) Run("startup", pendingStartup, "confirm");
            };
            var handle = new WindowInteropHelper(Panel).EnsureHandle();
            HwndSource.FromHwnd(handle).AddHook(HotkeyMessage);
            shortcut = new Shortcut(handle, config);
            clipShortcut = new Shortcut(handle, config.ClipboardKeys(), true);
            BindEditor("Edit", shortcut);
            BindEditor("ClipEdit", clipShortcut);

            menu = Desktop.CreateMenu();
            menu.Items.Add("打开 pinShot", null, (s,e) => Run("show"));
            menu.Items.Add(new Forms.ToolStripSeparator());
            pinCapture = new Forms.ToolStripMenuItem("截图并贴图", null, (s,e) => Run("capture", "select"));
            clipCapture = new Forms.ToolStripMenuItem("仅复制截图", null, (s,e) => Run("capture", "clipboard", "select"));
            menu.Items.Add(pinCapture);
            menu.Items.Add(clipCapture);
            menu.Items.Add("全屏截图并贴图", null, (s,e) => Run("capture", "full"));
            menu.Items.Add(new Forms.ToolStripSeparator());
            clearPins = new Forms.ToolStripMenuItem("关闭所有贴图", null, (s,e) => Ask("close_all"));
            menu.Items.Add(clearPins);
            menu.Items.Add("退出程序", null, (s,e) => Ask("quit"));
            if (notify)
                tray = new TrayIcon(handle, icon, menu, () => Run("show"), RecoverPanel);
            try { shortcut.Load(); }
            catch (Fault ex) { Message(ex.Message); }
            try { clipShortcut.Load(shortcut); }
            catch (Fault ex) { Message(ex.Message); }
            Refresh();
            RefreshStartup();
            if (!startInTray) Panel.Show();
        }

        void RecoverPanel()
        {
            if (Stopping || selector != null) return;
            if (!Panel.IsVisible) ShowPanel();
            Message(TrayError());
        }

        string TrayError()
        {
            return tray != null && tray.LastError == 5 ?
                "Windows 拒绝注册托盘图标，请从普通用户目录运行。" :
                "托盘暂不可用，请先最小化窗口。";
        }

        void BindEditor(string name, Shortcut key)
        {
            var button = Get<Button>(name);
            button.Click += delegate {
                if (editing == key) EndRecording();
                else { CancelPrompt(false); ResetFeedback(); editing = key; Refresh(); }
            };
            button.LostKeyboardFocus += delegate { if (editing == key) EndRecording(); };
        }

        void Stop()
        {
            Run("quit");
            if (Stopping) Application.Current.Shutdown();
        }

        void Ask(string action)
        {
            if (pins.Count == 0)
            {
                if (action == "quit") Stop();
                return;
            }
            if (!Panel.IsVisible || Panel.WindowState == WindowState.Minimized) ShowPanel();
            ResetFeedback();
            pendingAction = action;
            Get<StackPanel>("ConfirmBar").Visibility = Visibility.Visible;
            Get<Button>("Quit").Visibility = Visibility.Collapsed;
            Get<Button>("Proceed").Content = action == "quit" ? "确认退出" : "确认关闭";
            Get<Border>("FooterBar").Background = Paint("Alert");
            Footer((action == "quit" ? "退出并关闭 " : "关闭 ") + pins.Count + " 张贴图？无法恢复。", "Error");
            Get<Button>("Keep").Focus();
        }

        void CancelPrompt(bool focus)
        {
            if (pendingAction == null) return;
            string previous = pendingAction;
            pendingAction = null;
            Get<StackPanel>("ConfirmBar").Visibility = Visibility.Collapsed;
            Get<Button>("Quit").Visibility = Visibility.Visible;
            Get<Border>("FooterBar").Background = Paint("PanelFill");
            ResetFeedback();
            if (focus) Get<Button>(previous == "quit" ? "Quit" : "Clear").Focus();
        }

        IntPtr HotkeyMessage(IntPtr handle, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != 0x0312) return IntPtr.Zero;
            var key = shortcut.Matches(wParam) ? shortcut : clipShortcut.Matches(wParam) ? clipShortcut : null;
            if (key != null)
            {
                handled = true;
                if (recording) SetRecordedKey(key.Value);
                else if (selector == null && !busy)
                {
                    if (key == clipShortcut) Run("capture", "clipboard", "select");
                    else Run("capture", "select");
                }
            }
            return IntPtr.Zero;
        }

        void SetRecordedKey(string value)
        {
            if (editing == clipShortcut) Run("hotkey", "clipboard", value);
            else Run("hotkey", value);
        }

        void SaveKey(int vk)
        {
            var m = Keyboard.Modifiers;
            string key = vk >= 48 && vk <= 57 ? ((char)vk).ToString() :
                vk == 44 ? "PrintScreen" : ((Forms.Keys)vk).ToString();
            string value = ((m & ModifierKeys.Windows) != 0 ? "Win+" : "") +
                ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") +
                ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "") +
                ((m & ModifierKeys.Shift) != 0 ? "Shift+" : "") + key;
            SetRecordedKey(value);
        }

        void Record(object sender, KeyEventArgs e)
        {
            if (pendingAction != null && e.Key == Key.Escape)
            {
                e.Handled = true;
                CancelPrompt(true);
                return;
            }
            if (!recording) return;
            if (e.Key == Key.Tab) { EndRecording(); return; }
            e.Handled = true;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape) { EndRecording(); return; }
            if (e.IsRepeat || key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftShift ||
                key == Key.RightShift || key == Key.LeftAlt || key == Key.RightAlt || key == Key.LWin || key == Key.RWin) return;
            SaveKey(KeyInterop.VirtualKeyFromKey(key));
        }

        void EndRecording() { editing = null; Refresh(); }

        void RefreshStartup()
        {
            var state = settings.Startup;
            if (state == pendingStartup || state == "unavailable" || state == "conflict")
            {
                pendingStartup = null;
                Get<Button>("ConfirmStartup").Visibility = Visibility.Collapsed;
            }
            var toggle = Get<CheckBox>("Startup");
            toggle.IsChecked = state == "on";
            toggle.IsEnabled = state != "conflict" && state != "unavailable";
            var hint = Get<TextBlock>("StartupHint");
            hint.Foreground = Paint(toggle.IsEnabled ? "Muted" : "Error");
            hint.Text = pendingStartup != null ? "操作未完成，请通过 Windows 确认" :
                state == "conflict" ? "同名启动项已被其他程序使用" :
                state == "unavailable" ? "无法读取 Windows 启动项" :
                state == "other_path" ? "启动项指向旧位置，开启后更新为当前路径" :
                "登录 Windows 后在系统托盘运行";
            if (pendingStartup != null) hint.Foreground = Paint("Error");
            hint.Visibility = pendingStartup != null || !toggle.IsEnabled || state == "other_path"
                ? Visibility.Visible : Visibility.Collapsed;
            toggle.ToolTip = hint.Text;
            AutomationProperties.SetHelpText(toggle, hint.Text);
        }

        void Refresh()
        {
            bool active = shortcut.Active && clipShortcut.Active;
            Get<TextBlock>("Status").Text = active ? "已就绪" : "请检查快捷键";
            Get<Border>("Badge").Background = active ? Brushes.Transparent : Paint("Alert");
            Get<TextBlock>("Status").Foreground = Paint(active ? "Muted" : "Error");
            Get<System.Windows.Shapes.Ellipse>("Led").Fill = Paint(active ? "Accent" : "Error");
            RefreshEditor(shortcut, "", "截图并贴图", pinCapture);
            RefreshEditor(clipShortcut, "Clip", "仅复制截图", clipCapture);
            Get<TextBlock>("Count").Text = pins.Count + " 张";
            Get<TextBlock>("Empty").Visibility = pins.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Get<Border>("NumberBadge").Visibility = Get<Button>("Clear").Visibility =
                pins.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            AutomationProperties.SetName(Get<Button>("Clear"), "关闭全部 " + pins.Count + " 张贴图");
            clearPins.Enabled = Get<Button>("Clear").IsEnabled = pins.Count > 0;
            if (pins.Count == 0) Panel.Topmost = false;
        }

        void RefreshEditor(Shortcut key, string prefix, string description, Forms.ToolStripMenuItem item)
        {
            bool listening = editing == key;
            bool active = key.Active;
            var edit = Get<Button>(prefix + "Edit");
            edit.Background = listening ? Paint("Soft") : Brushes.Transparent;
            edit.BorderBrush = listening ? Paint("Accent") : Brushes.Transparent;
            var hint = Get<TextBlock>(prefix + "KeyHint");
            hint.Foreground = Paint(listening ? "Accent" : (!active || key.Storage == "session" ? "Error" : "Muted"));
            hint.Text = listening ? "按下新组合键，按 Esc 取消" :
                (!active ? "请点击快捷键，换用其他组合键" :
                    key.Storage == "session" ? "仅本次运行有效，点击快捷键可重试保存" : description);
            hint.Visibility = !listening && (!active || key.Storage == "session")
                ? Visibility.Visible : Visibility.Collapsed;
            edit.ToolTip = listening ? hint.Text : "修改快捷键  ·  " + key.Value;
            AutomationProperties.SetName(edit, listening ? "取消录入快捷键" : "修改“" + description + "”快捷键，当前为 " + key.Value);
            AutomationProperties.SetHelpText(edit, hint.Text);
            Get<System.Windows.Shapes.Path>(prefix + "Pencil").Visibility = listening ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>(prefix + "Change").Visibility = listening ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetAcceleratorKey(edit, active ? key.Value : "");
            item.ShortcutKeyDisplayString = active ? key.Value : "";
            var caps = Get<StackPanel>(prefix + "Caps");
            caps.Children.Clear();
            if (listening)
            {
                caps.Children.Add(new TextBlock { Text = "按下新组合键" });
                return;
            }
            var style = (Style)Panel.FindResource("KeyCap");
            foreach (string part in key.Value.Split('+'))
            {
                caps.Children.Add(new Border {
                    Style = style, Margin = new Thickness(caps.Children.Count == 0 ? 0 : 4,0,0,0),
                    Child = new TextBlock { Text = part == "PrintScreen" ? "PrtSc" : part,
                        HorizontalAlignment = HorizontalAlignment.Center, FontFamily = new FontFamily("Consolas") }
                });
            }
        }

        void HidePanel()
        {
            CancelPrompt(false);
            if (recording) EndRecording();
            Panel.Hide();
        }

        void ShowPanel()
        {
            Panel.Show();
            Panel.WindowState = WindowState.Normal;
            Panel.Activate();
            Panel.Topmost = Panel.IsActive && pins.Count > 0;
        }

        void Footer(string text, string color)
        {
            var label = Get<TextBlock>("Footer");
            label.Text = text;
            label.Foreground = Get<System.Windows.Shapes.Path>("Info").Stroke = Paint(color);
            if (text != DefaultFooter) Announce(label);
        }

        static void Announce(TextBlock label)
        {
            if (!label.IsVisible || !AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)) return;
            var peer = UIElementAutomationPeer.CreatePeerForElement(label);
            if (peer != null) peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        void ResetFeedback()
        {
            feedback.Stop();
            if (pendingAction == null) Footer(DefaultFooter, "Muted");
        }

        void Message(string message, bool success = false)
        {
            CancelPrompt(false);
            feedback.Stop();
            Footer(message, success ? "Accent" : "Error");
            if (success) feedback.Start();
            if (!success && !Panel.IsVisible && tray != null) tray.Warn(message);
        }

        async void Run(params string[] args) { await ExecuteAsync(args); }

        static int Number(string input)
        {
            int value;
            if (!int.TryParse(input, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                throw new Fault("invalid_argument", "参数须为整数。");
            return value;
        }

        static object Rect(D.Rectangle r) { return new { x = r.X, y = r.Y, width = r.Width, height = r.Height }; }

        object Status()
        {
            var startup = settings.Startup;
            return new { hotkey = shortcut.Value, hotkeyActive = shortcut.Active,
                hotkeyStorage = shortcut.Storage,
                clipboardHotkey = clipShortcut.Value, clipboardHotkeyActive = clipShortcut.Active,
                clipboardHotkeyStorage = clipShortcut.Storage,
                editingMode = !recording ? null : editing == clipShortcut ? "clipboard" : "pin",
                lastSelectionMode = lastSelection == "none" ? null : selectionClipboard ? "clipboard" : "pin",
                trayRegistered = tray != null && tray.Registered, trayLocated = tray != null && tray.Located,
                trayError = tray == null ? 0 : tray.LastError,
                startup = startup == "on", startupState = startup,
                visible = Panel.IsVisible, editingHotkey = recording, pendingAction, pendingStartup,
                minimized = Panel.WindowState == WindowState.Minimized, selecting = selector != null,
                lastSelection, lastSelectedId, lastCopy, desktop = Rect(Forms.SystemInformation.VirtualScreen),
                screens = Forms.Screen.AllScreens.Select(s => Rect(s.Bounds)).ToArray(),
                pins = pins.Values.Select(p => p.Info()).ToArray() };
        }

        public async Task<string> ExecuteAsync(params string[] args)
        {
            if (busy || Stopping) return Protocol.Error("busy", "正在处理其他操作。");
            bool ocr = args != null && args.Length > 0 && args[0] == "ocr";
            if (!ocr) busy = true;
            try
            {
                object result = ocr ? await ExtractText(args) : Dispatch(args);
                return Protocol.Json(new { ok = true, result });
            }
            catch (Fault ex)
            {
                if (ex.Code.StartsWith("startup_"))
                {
                    pendingStartup = ex.Code == "startup_failed" ? args[1] : null;
                    RefreshStartup();
                    Get<Button>("ConfirmStartup").Visibility = pendingStartup == null ? Visibility.Collapsed : Visibility.Visible;
                    var warning = Get<TextBlock>("StartupHint");
                    if (ex.Code == "startup_conflict" && warning.IsVisible)
                    {
                        CancelPrompt(false);
                        ResetFeedback();
                        Announce(warning);
                    }
                    else Message(ex.Message);
                }
                else if (ex.Code.Contains("hotkey"))
                {
                    string prefix = args.Length == 3 && args[1] == "clipboard" ? "Clip" : "";
                    var hint = Get<TextBlock>(prefix + "KeyHint");
                    hint.Text = ex.Code == "invalid_hotkey" ? "请用 Ctrl 或 Alt 加字母、数字，或按功能键" : ex.Message;
                    hint.Foreground = Paint("Error");
                    AutomationProperties.SetHelpText(Get<Button>(prefix + "Edit"), hint.Text);
                    if (recording && (editing == clipShortcut) == (prefix == "Clip")) { hint.Visibility = Visibility.Visible; Announce(hint); }
                    else Message(ex.Message);
                }
                else if (!ocr && (ex.Code == "clipboard_busy" || ex.Code == "tray_unavailable" || ex.Code.EndsWith("_failed")))
                    Message(ex.Message);
                return Protocol.Error(ex.Code, ex.Message);
            }
            catch (Exception)
            {
                const string message = "操作失败，请检查桌面是否可用。";
                Message(message);
                return Protocol.Error("operation_failed", message);
            }
            finally { if (!ocr) busy = false; }
        }

        Pin FindPin(string id)
        {
            Pin pin;
            if (!pins.TryGetValue(Number(id), out pin)) throw new Fault("not_found", "贴图不存在。");
            return pin;
        }

        async Task<object> ExtractText(string[] args)
        {
            if (selector != null) throw new Fault("selecting", "请先结束或取消当前框选。");
            bool toClipboard = args.Length == 3 && args[2] == "copy";
            if (args.Length != 2 && !toClipboard) throw Usage();
            var pin = FindPin(args[1]);
            if (pin.OcrStatus == "pending") throw new Fault("busy", "正在识别这张贴图。");

            uint sequence = toClipboard ? Desktop.GetClipboardSequenceNumber() : 0;
            pin.SetOcrStatus("pending", toClipboard ? "正在识别文字…" : null);
            string text;
            try
            {
                // Painting, zooming and closing the pin must remain safe while OCR runs.
                using (var snapshot = (D.Bitmap)pin.Image.Clone())
                    text = await Task.Run(() => recognize(snapshot));
                if (string.IsNullOrWhiteSpace(text))
                    throw new Fault("no_text", "未识别到文字，请尝试更清晰的截图。");
            }
            catch (Exception ex)
            {
                var fault = ex as Fault ?? new Fault("ocr_failed", "文字识别失败，请检查 Windows 文字识别组件。");
                if (!Stopping && !pin.IsDisposed) pin.SetOcrStatus(fault.Code, toClipboard ? fault.Message : null);
                throw fault;
            }
            if (Stopping || pin.IsDisposed) throw new Fault("not_found", "贴图已关闭。");

            string copyStatus = "skipped";
            string message = null;
            if (toClipboard)
            {
                if (sequence != Desktop.GetClipboardSequenceNumber())
                {
                    copyStatus = "clipboard_changed";
                    message = "剪贴板内容已更改，未覆盖。请重新提取。";
                }
                else
                {
                    try
                    {
                        copyText(text);
                        lastCopy = copyStatus = "ok";
                        message = "文字已复制，可按 Ctrl+V 粘贴";
                    }
                    catch (Exception)
                    {
                        lastCopy = copyStatus = "clipboard_busy";
                        message = "文字已识别，剪贴板忙。请重新提取。";
                    }
                }
            }
            pin.SetOcrStatus(toClipboard ? copyStatus : "ok", message);
            return new { id = pin.Id, text, copied = copyStatus == "ok", copyStatus };
        }

        object Dispatch(string[] args)
        {
            if (args == null || args.Length < 1 || args.Any(string.IsNullOrWhiteSpace)) throw Usage();
            string verb = args[0];
            int n = args.Length;
            if (n == 1 && verb == "status") return Status();
            if (n == 1 && verb == "quit") { Stopping = true; return new { stopping = true }; }
            if (n == 1 && verb == "cancel")
            {
                if (pendingAction != null) { CancelPrompt(true); return Status(); }
                if (recording) { EndRecording(); return Status(); }
                if (selector == null) throw new Fault("not_selecting", "当前没有进行框选、快捷键录入或关闭确认。");
                selector.Cancel();
                return Status();
            }
            if (selector != null) throw new Fault("selecting", "请先结束或取消当前框选。");
            if (n == 1 && verb == "show") { ShowPanel(); return Status(); }
            if (n == 2 && verb == "tray" && args[1] == "repair")
            {
                if (tray == null || !tray.Ensure())
                    throw new Fault("tray_unavailable", TrayError());
                return Status();
            }
            if (n == 1 && verb == "hide")
            {
                if (tray != null && !tray.Ensure())
                {
                    ShowPanel();
                    throw new Fault("tray_unavailable", TrayError());
                }
                HidePanel();
                return Status();
            }
            if (n == 1 && verb == "minimize") { Panel.Show(); Panel.WindowState = WindowState.Minimized; return Status(); }
            if (verb == "hotkey" && (n == 2 || (n == 3 && args[1] == "clipboard")))
            {
                var target = n == 3 ? clipShortcut : shortcut;
                var other = n == 3 ? shortcut : clipShortcut;
                string value = Shortcut.Parse(args[n-1]).Text;
                if (other.Value == value) throw new Fault("hotkey_conflict", "两个截图快捷键不能相同。");
                target.Set(value, true);
                if (!other.Active && other.Value != value)
                {
                    try { other.Set(other.Value, false); }
                    catch (Fault) { /* The other row remains available for editing. */ }
                }
                EndRecording();
                Message(target.Storage == "session" ? "快捷键仅本次运行有效，请检查保存权限。" :
                    "快捷键已保存。", target.Storage != "session");
                return Status();
            }
            if (verb == "startup" && (n == 2 || (n == 3 && args[2] == "confirm")) &&
                (args[1] == "on" || args[1] == "off"))
            {
                settings.SetStartup(args[1] == "on", n == 3);
                pendingStartup = null;
                Get<Button>("ConfirmStartup").Visibility = Visibility.Collapsed;
                RefreshStartup();
                Message(args[1] == "on" ? "已开启开机启动，下次登录时将在托盘运行。" : "已关闭开机启动。", true);
                return Status();
            }
            if (verb == "capture")
            {
                var screen = Forms.SystemInformation.VirtualScreen;
                bool clipboardOnly = n > 1 && args[1] == "clipboard";
                int start = clipboardOnly ? 2 : 1;
                if (n == start + 1 && (args[start] == "select" || args[start] == "full"))
                    return Capture(screen, args[start] == "select", clipboardOnly);
                if (n != start + 4) throw Usage();
                var r = new D.Rectangle(Number(args[start]), Number(args[start+1]), Number(args[start+2]), Number(args[start+3]));
                if (r.X < screen.X || r.Y < screen.Y || r.Width < 2 || r.Height < 2 ||
                    (long)r.X + r.Width > screen.Right || (long)r.Y + r.Height > screen.Bottom || !Desktop.Visible(r))
                    throw new Fault("invalid_region", "区域须在虚拟桌面内，最小为 2 × 2 像素。");
                return Capture(r, false, clipboardOnly);
            }
            if (n == 2 && verb == "close" && args[1] == "all")
            {
                foreach (var p in pins.Values.ToArray()) p.Close();
                return Status();
            }
            if (!((n == 2 && (verb == "close" || verb == "copy")) ||
                  (n == 4 && verb == "move") || (n == 3 && verb == "zoom"))) throw Usage();
            var pin = FindPin(args[1]);
            switch (verb)
            {
                case "close": pin.Close(); return Status();
                case "copy": Copy(pin.Image, true); break;
                case "move":
                    if (!pin.Place(Number(args[2]), Number(args[3])))
                        throw new Fault("offscreen", "贴图须至少部分可见。");
                    break;
                case "zoom": pin.Zoom(Number(args[2]), new D.Point(pin.Width/2, pin.Height/2)); break;
            }
            return pin.Info();
        }

        static Fault Usage() { return new Fault("invalid_argument", "命令或参数错误，请运行 pinshot-cli help。"); }

        object Capture(D.Rectangle rect, bool select, bool clipboardOnly)
        {
            restorePanel = Panel.IsVisible && Panel.WindowState != WindowState.Minimized;
            if (tray != null && !tray.Ensure()) restorePanel = true;
            HidePanel();
            if (select)
            {
                lastSelection = "pending";
                selectionClipboard = clipboardOnly;
                lastSelectedId = null;
            }
            try
            {
                var image = grab(rect);
                if (!select)
                {
                    var result = FinishCapture(image, rect, clipboardOnly);
                    if (tray != null && !tray.Registered) RecoverPanel();
                    return result;
                }
                selector = new Selector(image, rect, OnSelection, clipboardOnly);
                selector.Show();
                return new { selecting = selector != null, mode = clipboardOnly ? "clipboard" : "pin" };
            }
            catch (Fault)
            {
                if (restorePanel) ShowPanel();
                throw;
            }
            catch
            {
                if (select) lastSelection = "failed";
                if (selector != null) { selector.Dispose(); selector = null; }
                if (restorePanel) ShowPanel();
                throw new Fault("capture_failed", "无法截取屏幕，请检查桌面是否可用。");
            }
        }

        void OnSelection(D.Bitmap image, D.Rectangle rect)
        {
            selector = null;
            if (image == null)
            {
                lastSelection = "cancelled";
                if (restorePanel && !Stopping) ShowPanel();
                return;
            }
            try
            {
                FinishCapture(image, rect, selectionClipboard);
                if (!selectionClipboard) lastSelectedId = serial;
                lastSelection = "completed";
                if (tray != null && !tray.Registered) RecoverPanel();
            }
            catch (Fault ex)
            {
                lastSelection = "failed";
                if (restorePanel) ShowPanel();
                Message(ex.Message);
            }
            catch (Exception)
            {
                lastSelection = "failed";
                Message("创建贴图失败，请重试。");
            }
        }

        object FinishCapture(D.Bitmap image, D.Rectangle source, bool clipboardOnly)
        {
            if (clipboardOnly)
            {
                using (image)
                {
                    Copy(image, false);
                    return new { mode = "clipboard", pin = (object)null, copied = true,
                        copyStatus = lastCopy, imageWidth = image.Width, imageHeight = image.Height };
                }
            }
            var pin = new Pin(++serial, image, source, Run);
            pins.Add(pin.Id, pin);
            pin.FormClosed += delegate { pins.Remove(pin.Id); if (!Stopping) { CancelPrompt(false); Refresh(); } };
            try { pin.Show(); }
            catch { pins.Remove(pin.Id); pin.Dispose(); throw; }
            Refresh();
            try { Copy(pin.Image, true); }
            catch (Fault ex) { Message(ex.Message); }
            return new { mode = "pin", pin = pin.Info(), copied = lastCopy == "ok", copyStatus = lastCopy };
        }

        void Copy(D.Bitmap image, bool pinned)
        {
            try
            {
                copy(image);
                if (lastCopy == "clipboard_busy")
                    Message("已成功复制到剪贴板。", true);
                lastCopy = "ok";
            }
            catch (Exception)
            {
                lastCopy = "clipboard_busy";
                throw new Fault(lastCopy, pinned ? "复制失败，贴图已保留。请右键贴图重新复制。" :
                    "剪贴板暂不可用，未保存截图。请重新截图。");
            }
        }

        public void Dispose()
        {
            feedback.Stop();
            Stopping = true;
            if (selector != null) selector.Cancel();
            foreach (var p in pins.Values.ToArray()) p.Close();
            shortcut.Release();
            clipShortcut.Release();
            if (tray != null) tray.Dispose();
            menu.Dispose();
            icon.Dispose();
            if (Panel.IsLoaded || new WindowInteropHelper(Panel).Handle != IntPtr.Zero) Panel.Close();
        }
    }
}
