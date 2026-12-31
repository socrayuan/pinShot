using System;
using System.Text;
using System.Web.Script.Serialization;

namespace PinShot
{
    static class Cli
    {
        static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                if (args.Length == 0 || args[0] == "help" || args[0] == "--help")
                {
                    Console.WriteLine(Protocol.Json(new { ok = true, version = Protocol.Version, commands = Protocol.Commands }));
                    return 0;
                }
                string reply = Protocol.Call(args);
                var result = new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(reply);
                Console.WriteLine(reply);
                return (bool)result["ok"] ? 0 : 1;
            }
            catch (Exception)
            {
                Console.WriteLine(Protocol.Error("ipc_failed", "无法与截图程序通信，请查询状态确认结果。"));
                return 2;
            }
        }
    }
}
