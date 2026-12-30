using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace PinShot
{
    // Use the panel's persistent HWND (also receives WM_HOTKEY), even while hidden.
    sealed class TrayIcon : IDisposable
    {
        const uint Add = 0, Modify = 1, Delete = 2, SetVersion = 4;
        const uint MessageFlag = 1, IconFlag = 2, TipFlag = 4, InfoFlag = 16, ShowTip = 128;
        const int Callback = 0x8000 + 54;
        const int Select = 0x400, KeySelect = 0x401, Context = 0x7B;
        static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Data
        {
            public int size;
            public IntPtr hwnd;
            public uint id, flags, callback;
            public IntPtr icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string tip;
            public uint state, stateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string info;
            public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string title;
            public uint infoFlags;
            public Guid guid;
            public IntPtr balloon;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Identifier
        {
            public int size;
            public IntPtr hwnd;
            public uint id;
            public Guid guid;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int left, top, right, bottom; }

        [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", ExactSpelling = true, SetLastError = true)]
        static extern bool Notify(uint action, ref Data data);
        [DllImport("shell32.dll", ExactSpelling = true)]
        static extern int Shell_NotifyIconGetRect(ref Identifier id, out Bounds rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr window);

        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly HwndSource source;
        readonly Forms.ContextMenuStrip menu;
        readonly Action show, unavailable;
        Data data;
        int failures;
        bool disposed, version4;

        public TrayIcon(IntPtr hwnd, Icon icon, Forms.ContextMenuStrip menu, Action show, Action unavailable)
        {
            this.menu = menu;
            this.show = show;
            this.unavailable = unavailable;
            data = new Data { size = Marshal.SizeOf(typeof(Data)), hwnd = hwnd, id = 1,
                flags = MessageFlag | IconFlag | TipFlag | ShowTip, callback = Callback, icon = icon.Handle,
                version = 4, tip = "pinShot" };
            source = HwndSource.FromHwnd(hwnd);
            source.AddHook(Handle);
            timer.Tick += delegate { Ensure(); };
            Ensure();
        }

        public bool Registered { get; private set; }
        public int LastError { get; private set; }

        public bool Located
        {
            get
            {
                var id = new Identifier { size = Marshal.SizeOf(typeof(Identifier)), hwnd = data.hwnd, id = data.id };
                Bounds rect;
                return !disposed && Shell_NotifyIconGetRect(ref id, out rect) >= 0 &&
                    rect.right > rect.left && rect.bottom > rect.top;
            }
        }

        // A successful MODIFY confirms Explorer knows this icon. Never delete/re-add a healthy icon.
        public bool Ensure()
        {
            if (disposed) return false;
            if (Notify(Modify, ref data)) Registered = true;
            else
            {
                Registered = Notify(Add, ref data);
                LastError = Registered ? 0 : Marshal.GetLastWin32Error();
                version4 = Registered && Notify(SetVersion, ref data);
            }
            if (Registered) { failures = 0; LastError = 0; }
            else if (++failures == 5) unavailable();
            timer.Interval = TimeSpan.FromSeconds(Registered ? 30 : failures < 5 ? 1 : 5);
            timer.Start();
            return Registered;
        }

        public void Warn(string text)
        {
            if (!Ensure()) return;
            var notice = data;
            notice.flags = InfoFlag;
            notice.title = "pinShot";
            notice.info = text.Length > 255 ? text.Substring(0, 255) : text;
            notice.infoFlags = 2;
            Notify(Modify, ref notice);
        }

        IntPtr Handle(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (disposed) return IntPtr.Zero;
            if (msg == TaskbarCreated && msg != 0)
                source.Dispatcher.BeginInvoke(new Action(() => Ensure()));
            if (msg != Callback) return IntPtr.Zero;
            handled = true;
            int code = (int)(lParam.ToInt64() & 0xffff);
            if (version4 ? code == Select || code == KeySelect : code == 0x202)
                show();
            else if (version4 ? code == Context : code == 0x205)
            {
                long point = wParam.ToInt64();
                var position = version4 ? new Point((short)point, (short)(point >> 16)) : Forms.Cursor.Position;
                if (position.X == -1 && position.Y == -1) position = Forms.Cursor.Position;
                SetForegroundWindow(hwnd);
                menu.Show(position);
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer.Stop();
            if (!source.IsDisposed) source.RemoveHook(Handle);
            Notify(Delete, ref data);
            Registered = false;
        }
    }
}
