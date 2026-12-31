using System;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

[assembly: AssemblyProduct("pinShot")]
[assembly: AssemblyVersion(PinShot.Protocol.Version + ".0")]
[assembly: AssemblyFileVersion(PinShot.Protocol.Version + ".0")]
[assembly: AssemblyInformationalVersion(PinShot.Protocol.Version)]

namespace PinShot
{
    sealed class Fault : Exception
    {
        public readonly string Code;
        public Fault(string code, string message) : base(message) { Code = code; }
    }

    static class Protocol
    {
        public const string Version = "2.0.0";
        public static readonly string[] Commands = {
            "status", "show", "hide", "minimize", "tray repair", "hotkey Ctrl+Alt+A", "hotkey clipboard Alt+Shift+A",
            "edit pin|clipboard", "menu settings|startup", "startup on|off [confirm]", "capture select", "cancel",
            "capture clipboard select", "capture clipboard full", "capture clipboard X Y WIDTH HEIGHT",
            "capture full", "capture X Y WIDTH HEIGHT", "move ID X Y", "move toolbar X Y", "zoom ID PERCENT",
            "copy ID", "ocr ID [copy]", "close ID|all", "quit"
        };

        static readonly SecurityIdentifier User = WindowsIdentity.GetCurrent().User;
        static readonly int Session = System.Diagnostics.Process.GetCurrentProcess().SessionId;
        // The pipe protocol and single-instance key remain compatible across product versions.
        public static readonly string Name = "PinShot.v1." + Session + "." + User.Value;

        [DllImport("kernel32.dll")]
        static extern bool GetNamedPipeClientSessionId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint session);

        public static string Json(object obj) { return new JavaScriptSerializer().Serialize(obj); }
        public static string Error(string code, string message)
        {
            return Json(new { ok = false, error = new { code, message } });
        }

        static void Send(PipeStream pipe, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            var frame = new byte[bytes.Length + 4];
            BitConverter.GetBytes(bytes.Length).CopyTo(frame, 0);
            bytes.CopyTo(frame, 4);
            if (!pipe.WriteAsync(frame, 0, frame.Length).Wait(3000)) throw new TimeoutException();
        }

        static byte[] Read(PipeStream pipe, int count, int timeout)
        {
            byte[] buf = new byte[count];
            for (int at = 0; at < count;)
            {
                var part = pipe.ReadAsync(buf, at, count - at);
                if (!part.Wait(timeout)) throw new TimeoutException();
                if (part.Result == 0) throw new EndOfStreamException();
                at += part.Result;
            }
            return buf;
        }

        static string Receive(PipeStream pipe, int limit, int timeout)
        {
            int count = BitConverter.ToInt32(Read(pipe, 4, timeout), 0);
            if (count <= 0 || count > limit) throw new InvalidDataException();
            return Encoding.UTF8.GetString(Read(pipe, count, timeout));
        }

        public static string Call(string[] args)
        {
            string request = Json(args);
            if (Encoding.UTF8.GetByteCount(request) > 4096)
                return Error("invalid_argument", "命令过长。");
            using (var pipe = new NamedPipeClientStream(".", Name, PipeDirection.InOut,
                PipeOptions.Asynchronous, TokenImpersonationLevel.Identification))
            {
                try { pipe.Connect(1200); }
                catch (TimeoutException) { return Error("not_running", "请先启动 PinShot.exe。"); }
                Send(pipe, request);
                bool confirming = args.Length == 3 && args[0] == "startup" && args[2] == "confirm";
                bool recognizing = args.Length > 0 && args[0] == "ocr";
                string result = Receive(pipe, 2097152, confirming ? 180000 : recognizing ? 60000 : 12000);
                pipe.WriteByte(1);
                return result;
            }
        }

        public static void Serve(Func<string[], string> execute, Func<bool> stopping, Action quit)
        {
            var security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
                PipeAccessRights.FullControl, AccessControlType.Deny));
            security.AddAccessRule(new PipeAccessRule(User, PipeAccessRights.FullControl, AccessControlType.Allow));
            var worker = new Thread((ThreadStart)delegate {
                while (!stopping())
                {
                    try
                    {
                        using (var pipe = new NamedPipeServerStream(Name, PipeDirection.InOut, 1,
                            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 8192, security))
                        {
                            pipe.WaitForConnection();
                            uint clientSession;
                            if (!GetNamedPipeClientSessionId(pipe.SafePipeHandle, out clientSession) || clientSession != Session)
                                continue;
                            string request = Receive(pipe, 4096, 2000);
                            string[] args;
                            try { args = new JavaScriptSerializer().Deserialize<string[]>(request); }
                            catch (Exception) { args = null; }
                            Send(pipe, execute(args));
                            Read(pipe, 1, 2000);
                        }
                    }
                    catch (Exception) { Thread.Sleep(50); }
                }
                quit();
            });
            worker.IsBackground = true;
            worker.Start();
        }
    }
}
