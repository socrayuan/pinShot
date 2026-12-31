using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

class IconBuilder
{
    static byte[] Render(int n)
    {
        using (var bmp = new Bitmap(n, n))
        using (var g = Graphics.FromImage(bmp))
        using (var shape = new GraphicsPath())
        using (var brush = new LinearGradientBrush(new Point(0, 0), new Point(64, 64),
            Color.FromArgb(247, 250, 255), Color.FromArgb(180, 208, 241)))
        using (var stroke = new Pen(Color.FromArgb(52, 67, 87), 6))
        using (var stream = new MemoryStream())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(n / 64f, n / 64f);
            for (int i = 0; i < 4; i++)
                shape.AddArc(i == 0 || i == 3 ? 1 : 47, i < 2 ? 1 : 47, 16, 16, 180 + 90 * i, 90);
            shape.CloseFigure();
            g.FillPath(brush, shape);
            for (int i = 0; i < 4; i++)
            {
                g.DrawLines(stroke, new [] {new Point(14,26),new Point(14,14),new Point(26,14)});
                g.TranslateTransform(64, 0);
                g.RotateTransform(90);
            }
            using (var center = stroke.Brush) g.FillRectangle(center, 26, 26, 12, 12);
            bmp.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }

    static void Main()
    {
        int[] sizes = {16, 20, 24, 32, 40, 48, 64, 128, 256};
        var frames = sizes.Select(Render).ToArray();
        using (var writer = new BinaryWriter(File.Create(@"obj\PinShot.ico")))
        {
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)sizes.Length);
            int offset = 6 + sizes.Length * 16;
            for (int i = 0; i < sizes.Length; ++i)
            {
                writer.Write((byte)sizes[i]);
                writer.Write((byte)sizes[i]);
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(frames[i].Length);
                writer.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var frame in frames) writer.Write(frame);
        }
    }
}
