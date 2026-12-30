using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace PinShot
{
    static class Ocr
    {
        [ComImport, Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMemoryBufferByteAccess
        {
            void GetBuffer(out IntPtr pixels, out uint capacity);
        }

        // Draw directly into the locked WinRT surface. The GDI+ view must not outlive the lock.
        static void Draw(Bitmap image, SoftwareBitmap target)
        {
            using (var buffer = target.LockBuffer(BitmapBufferAccessMode.Write))
            using (var reference = buffer.CreateReference())
            {
                IntPtr pixels;
                uint capacity;
                ((IMemoryBufferByteAccess)reference).GetBuffer(out pixels, out capacity);
                var plane = buffer.GetPlaneDescription(0);
                if (plane.StartIndex < 0 || plane.Stride < plane.Width * 4 ||
                    plane.StartIndex + (long)plane.Stride * plane.Height > capacity)
                    throw new InvalidOperationException();
                using (var view = new Bitmap(plane.Width, plane.Height, plane.Stride,
                    PixelFormat.Format32bppRgb, IntPtr.Add(pixels, plane.StartIndex)))
                using (var g = Graphics.FromImage(view))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(image, 0, 0, view.Width, view.Height);
                }
            }
        }

        public static async Task<string> Read(Bitmap image)
        {
            var engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
            {
                var language = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
                if (language != null) engine = OcrEngine.TryCreateFromLanguage(language);
            }
            if (engine == null)
                throw new Fault("ocr_unavailable", "请在 Windows 语言设置中安装文字识别组件。");

            int side = Math.Max(image.Width, image.Height);
            double scale = Math.Min(side <= 1200 ? 2 : 1, OcrEngine.MaxImageDimension / (double)side);
            using (var bitmap = new SoftwareBitmap(BitmapPixelFormat.Bgra8,
                Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)), BitmapAlphaMode.Ignore))
            {
                Draw(image, bitmap);
                // Use the installed split WinMetadata files without requiring a Windows SDK.
                var operation = engine.RecognizeAsync(bitmap);
                var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                operation.Completed = (op, status) => ready.TrySetResult(true);
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45)))
                using (timeout.Token.Register(() => ready.TrySetResult(false)))
                {
                    if (!await ready.Task.ConfigureAwait(false))
                    {
                        operation.Cancel();
                        throw new Fault("ocr_failed", "文字识别超时，请缩小截图范围后重试。");
                    }
                }
                var result = operation.GetResults();
                return string.Join(Environment.NewLine, result.Lines.Select(line => CleanLine(line.Text)));
            }
        }

        // Windows separates Chinese characters with spaces. Preserve spaces between Latin words.
        static string CleanLine(string line)
        {
            return Regex.Replace(line.Trim(), @"(?<=[\u3400-\u9fff\u3000-\u303f\uff01-\uff65]) +(?=[\u3400-\u9fff\u3000-\u303f\uff01-\uff65])", "");
        }
    }
}
