using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PinShot
{
    static class Desktop
    {
        public static ContextMenuStrip CreateMenu()
        {
            var menu = new ContextMenuStrip { ShowImageMargin = false };
            if (!SystemInformation.HighContrast)
            {
                menu.Renderer = new MenuRenderer();
                menu.ItemAdded += (s, e) => {
                    if (e.Item is ToolStripMenuItem) e.Item.Padding = new Padding(7, 5, 7, 5);
                };
            }
            return menu;
        }

        sealed class MenuRenderer : ToolStripProfessionalRenderer
        {
            static readonly Color edge = Color.FromArgb(187, 198, 214);
            public MenuRenderer() { RoundedEdges = false; }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                e.Graphics.Clear(Color.FromArgb(247, 250, 255));
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var pen = new Pen(edge))
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected || !e.Item.Enabled) return;
                using (var fill = new SolidBrush(Color.FromArgb(232, 239, 248)))
                    e.Graphics.FillRectangle(fill, 1, 0, e.Item.Width - 2, e.Item.Height);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var bounds = e.TextRectangle;
                bounds.Y = (e.Item.Height - bounds.Height) / 2;
                e.TextRectangle = bounds;
                e.TextColor = !e.Item.Enabled ? Color.FromArgb(87, 104, 125) :
                    e.Item.Selected ? Color.FromArgb(51, 92, 143) : Color.FromArgb(52, 67, 87);
                base.OnRenderItemText(e);
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                using (var pen = new Pen(edge))
                    e.Graphics.DrawLine(pen, 9, e.Item.Height / 2, e.Item.Width - 9, e.Item.Height / 2);
            }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmFlush();

        public static Bitmap Grab(Rectangle area)
        {
            DwmFlush();
            var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb);
            try
            {
                using (var g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
                return bmp;
            }
            catch { bmp.Dispose(); throw; }
        }

        public static DataObject ClipboardImage(Bitmap image)
        {
            var data = new DataObject();
            data.SetImage(image);
            return data;
        }

        public static void Copy(Bitmap image)
        {
            Clipboard.SetDataObject(ClipboardImage(image), true, 10, 40);
        }

        [DllImport("user32.dll")]
        public static extern uint GetClipboardSequenceNumber();

        public static DataObject ClipboardText(string text)
        {
            var data = new DataObject();
            data.SetText(text, TextDataFormat.UnicodeText);
            return data;
        }

        public static void CopyText(string text)
        {
            Clipboard.SetDataObject(ClipboardText(text), true, 10, 40);
        }

        public static Rectangle Between(Point a, Point b)
        {
            return Rectangle.FromLTRB(Math.Min(a.X,b.X), Math.Min(a.Y,b.Y),
                Math.Max(a.X,b.X), Math.Max(a.Y,b.Y));
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        public static void PlaceWindow(IntPtr handle, Rectangle rect, bool moveOnly = false)
        {
            const uint noZOrder = 4, noActivate = 16, noSize = 1;
            if (!SetWindowPos(handle, IntPtr.Zero, rect.X, rect.Y, rect.Width, rect.Height,
                noZOrder | noActivate | (moveOnly ? noSize : 0)))
                throw new System.ComponentModel.Win32Exception();
        }

        public static bool Visible(Rectangle rect)
        {
            return Array.Exists(Screen.AllScreens, s => s.Bounds.IntersectsWith(rect));
        }
    }

    sealed class Selector : Form
    {
        readonly Bitmap frozen;
        readonly Rectangle area;
        readonly Action<Bitmap, Rectangle> done;
        readonly string mode;
        Point? start;
        Point current;
        bool finished;
        readonly Font caption = new Font("Microsoft YaHei UI", 10, FontStyle.Bold);

        public Selector(Bitmap image, Rectangle bounds, Action<Bitmap, Rectangle> callback, bool clipboardOnly = false)
        {
            frozen = image;
            area = bounds;
            done = callback;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            mode = clipboardOnly ? "仅截图" : "截图并贴图";
            Text = "pinShot · " + mode;
            Shown += delegate {
                Bounds = area;
                current = PointToClient(Cursor.Position);
                Activate();
                Focus();
                Invalidate();
            };
            KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) Cancel(); };
            Deactivate += delegate { if (Visible && !finished) Cancel(); };
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var region = start.HasValue ? Desktop.Between(start.Value, current) : Rectangle.Empty;
            using (var shade = new SolidBrush(Color.FromArgb(115, 22, 28, 38)))
            using (var outline = new Pen(Color.FromArgb(33, 45, 58), 4))
            using (var pen = new Pen(Color.FromArgb(255, 233, 154), 2))
            using (var bg = new SolidBrush(Color.FromArgb(245, 40, 52, 69)))
            {
                g.DrawImageUnscaled(frozen, 0, 0);
                var state = g.Save();
                if (region.Width > 0 && region.Height > 0) g.ExcludeClip(region);
                g.FillRectangle(shade, ClientRectangle);
                g.Restore(state);
                if (start.HasValue)
                {
                    g.DrawRectangle(outline, region);
                    g.DrawRectangle(pen, region);
                    if (region.Width >= 16 && region.Height >= 16)
                    {
                        foreach (int xEdge in new[] { region.Left, region.Right })
                            foreach (int yEdge in new[] { region.Top, region.Bottom })
                            {
                                g.FillRectangle(bg, xEdge - 4, yEdge - 4, 8, 8);
                                g.FillRectangle(Brushes.AliceBlue, xEdge - 3, yEdge - 3, 6, 6);
                            }
                    }
                }
                else
                {
                    outline.Width = 3;
                    g.DrawLine(outline, 0, current.Y, Width, current.Y);
                    g.DrawLine(outline, current.X, 0, current.X, Height);
                    pen.Width = 1;
                    g.DrawLine(pen, 0, current.Y, Width, current.Y);
                    g.DrawLine(pen, current.X, 0, current.X, Height);
                }
                string text = start.HasValue ? region.Width + " × " + region.Height :
                    mode + "   ·   拖动框选，右键或 Esc 取消";
                var size = Size.Ceiling(g.MeasureString(text, caption));
                size += new Size(20, 12);
                var screen = RectangleToClient(Screen.FromPoint(PointToScreen(current)).Bounds);
                int x = current.X + 18, y = current.Y + 22;
                if (x + size.Width > screen.Right) x = current.X - size.Width - 16;
                if (y + size.Height > screen.Bottom) y = current.Y - size.Height - 16;
                g.FillRectangle(bg, new Rectangle(new Point(x,y), size));
                g.DrawString(text, caption, Brushes.AliceBlue, x + 10, y + 6);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Cancel(); return; }
            if (e.Button != MouseButtons.Left) return;
            start = current = e.Location;
            Capture = true;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            current = new Point(Math.Max(0, Math.Min(Width, e.X)), Math.Max(0, Math.Min(Height, e.Y)));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !start.HasValue || finished) return;
            var rect = Rectangle.Intersect(ClientRectangle, Desktop.Between(start.Value, e.Location));
            Capture = false;
            if (rect.Width < 2 || rect.Height < 2) { start = null; Invalidate(); return; }
            if (rect.Right == Width - 1) rect.Width++;
            if (rect.Bottom == Height - 1) rect.Height++;
            Bitmap crop = frozen.Clone(rect, PixelFormat.Format24bppRgb);
            rect.Offset(area.Location);
            Finish(crop, rect);
        }

        void Finish(Bitmap result, Rectangle rect)
        {
            if (finished) return;
            finished = true;
            Hide();
            Close();
            done(result, rect);
        }

        public void Cancel() { Finish(null, Rectangle.Empty); }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!finished) { finished = true; done(null, Rectangle.Empty); }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { frozen.Dispose(); caption.Dispose(); }
            base.Dispose(disposing);
        }
    }

    sealed class Pin : Form
    {
        // WinForms constrains Form.Size to the system's minimum caption width, even for small crops.
        void ApplyBounds(Rectangle rect)
        {
            Desktop.PlaceWindow(Handle, rect);
        }

        public readonly int Id;
        public readonly Bitmap Image;
        protected override bool ShowWithoutActivation { get { return true; } }
        public int Percent { get; private set; }
        Point? offset;
        readonly ContextMenuStrip menu = Desktop.CreateMenu();
        readonly ToolStripMenuItem extract;
        readonly ToolTip notice = new ToolTip { ShowAlways = true };
        public string OcrStatus { get; private set; }

        public Pin(int id, Bitmap image, Rectangle source, Action<string[]> run)
        {
            Id = id;
            Image = image;
            Text = "pinShot 贴图 #" + Id;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Cursor = Cursors.SizeAll;
            StartPosition = FormStartPosition.Manual;
            var work = Screen.FromRectangle(source).WorkingArea;
            Percent = Math.Max(1, Math.Min(100,
                Math.Min(work.Width * 80 / image.Width, work.Height * 80 / image.Height)));
            var size = Scaled(Percent);
            Location = Percent == 100 ? new Point(source.X - 1, source.Y - 1)
                : new Point(work.X + (work.Width-size.Width)/2, work.Y + (work.Height-size.Height)/2);
            Size = size;
            Load += delegate { ApplyBounds(new Rectangle(Location, size)); };
            string key = Id.ToString();
            Action copy = () => run(new[] { "copy", key });
            Action close = () => run(new[] { "close", key });
            menu.Items.Add(new ToolStripMenuItem("复制原图", null, (s,e) => copy()) {
                ShortcutKeyDisplayString = "Ctrl+C" });
            OcrStatus = "none";
            extract = new ToolStripMenuItem("提取文字", null, (s,e) => run(new[] { "ocr", key, "copy" })) {
                ShortcutKeyDisplayString = "Ctrl+T", ToolTipText = "识别原图中的文字并复制到剪贴板" };
            menu.Items.Add(extract);
            menu.Items.Add("恢复原始大小", null, (s,e) => run(new[] { "zoom", key, "100" }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("关闭贴图", null, (s,e) => close()) {
                ShortcutKeyDisplayString = "Esc" });
            ContextMenuStrip = menu;
            KeyDown += (s,e) => {
                if (e.KeyCode == Keys.Escape) close();
                if (e.Control && e.KeyCode == Keys.C) copy();
                if (e.KeyData == (Keys.Control | Keys.T))
                {
                    e.SuppressKeyPress = true;
                    if (extract.Enabled) extract.PerformClick();
                }
            };
            MouseDoubleClick += (s,e) => { if (e.Button == MouseButtons.Left) close(); };
            MouseWheel += (s,e) => {
                int next = Math.Max(1, Math.Min(400, Percent + Math.Sign(e.Delta) * Math.Min(10, Math.Max(1, Percent/2))));
                Zoom(next, e.Location);
            };
            MouseDown += (s,e) => {
                if (e.Button == MouseButtons.Left) { offset = e.Location; Capture = true; }
            };
            MouseMove += (s,e) => {
                if (offset.HasValue && Capture)
                    Place(Left + e.X - offset.Value.X, Top + e.Y - offset.Value.Y);
            };
            MouseUp += delegate { offset = null; Capture = false; };
            MouseCaptureChanged += delegate { if (!Capture) offset = null; };
        }

        Size Scaled(int percent)
        {
            return new Size(Math.Max(1,Image.Width * percent / 100) + 2, Math.Max(1,Image.Height * percent / 100) + 2);
        }

        public bool Place(int x, int y)
        {
            var rect = new Rectangle(x, y, Width, Height);
            if (!Desktop.Visible(rect)) return false;
            ApplyBounds(rect);
            return true;
        }

        public void Zoom(int percent, Point anchor)
        {
            if (percent < 1 || percent > 400) throw new Fault("invalid_argument", "缩放比例须为 1 到 400。");
            var size = Scaled(percent);
            var rect = new Rectangle(Left + anchor.X - (int)((long)anchor.X * size.Width / Width),
                Top + anchor.Y - (int)((long)anchor.Y * size.Height / Height), size.Width, size.Height);
            if (!Desktop.Visible(rect))
                rect.Location = Screen.FromRectangle(Bounds).WorkingArea.Location;
            ApplyBounds(rect);
            Percent = percent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (Percent == 100) g.DrawImageUnscaled(Image, 1, 1);
            else g.DrawImage(Image, new Rectangle(1, 1, Width - 2, Height - 2));
            using (var outline = new Pen(Color.FromArgb(117, 144, 176)))
                g.DrawRectangle(outline, 0, 0, Width - 1, Height - 1);
        }

        public void SetOcrStatus(string state, string message)
        {
            OcrStatus = state;
            extract.Enabled = state != "pending";
            extract.Text = extract.Enabled ? "提取文字" : "正在识别…";
            notice.Hide(this);
            if (message != null)
                notice.Show(message, this, Math.Min(12, Width / 2), Math.Min(12, Height / 2), 3500);
        }

        public object Info()
        {
            return new { id = Id, x = Left, y = Top, width = Width, height = Height,
                imageWidth = Image.Width, imageHeight = Image.Height, zoom = Percent, ocrStatus = OcrStatus };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { notice.Dispose(); menu.Dispose(); Image.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
