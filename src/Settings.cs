using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.VisualBasic.FileIO;

namespace PinShot
{
    sealed class Settings
    {
        readonly string file, portable, link, exe;
        const string Description = "浮光截图 · PinShot";

        public static Settings ForUser(string executable = null)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (executable == null) executable = System.Reflection.Assembly.GetExecutingAssembly().Location;
            string id = WindowsIdentity.GetCurrent().User.Value;
            return new Settings(
                string.IsNullOrEmpty(local) ? null : Path.Combine(local, "PinShot", "hotkey.txt"),
                Path.Combine(Path.GetDirectoryName(executable), "PinShot." + id + ".hotkey.txt"),
                string.IsNullOrEmpty(startup) ? null : Path.Combine(startup, "浮光截图.lnk"), executable);
        }

        public Settings(string file, string portable, string link, string exe)
        {
            this.file = file;
            this.portable = portable;
            this.link = link;
            this.exe = exe;
        }

        public Settings ClipboardKeys()
        {
            return new Settings(Path.ChangeExtension(file, "clipboard.txt"),
                Path.ChangeExtension(portable, "clipboard.txt"), link, exe);
        }

        public string LoadHotkey(out string source, string fallback = Shortcut.Default)
        {
            // Use the most recently saved valid setting even if one folder becomes read-only.
            string value = fallback;
            DateTime newest = DateTime.MinValue;
            source = "default";
            foreach (var path in new[] { file, portable })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var stamp = File.GetLastWriteTimeUtc(path);
                    if (stamp < newest) continue;
                    value = Shortcut.Parse(File.ReadAllText(path).Trim()).Text;
                    source = path == file ? "file" : "portable";
                    newest = stamp;
                }
                catch (Exception) { /* Ignore an invalid or inaccessible copy. */ }
            }
            return value;
        }

        public string SaveHotkey(string value)
        {
            foreach (string path in new[] { file, portable })
            {
                if (path == null) continue;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllText(temp, value);
                        if (File.Exists(path)) File.Replace(temp, path, null);
                        else File.Move(temp, path);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                    string source;
                    if (LoadHotkey(out source) == value && source != "default") return source;
                }
                catch (Exception) { /* Try the other location before falling back to this session. */ }
            }
            return "session";
        }

        // Only manage our own shortcut in the current user's Windows Startup folder.
        string InspectLink(string path, bool write)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            try
            {
                dynamic shortcut = shell.CreateShortcut(path);
                try
                {
                    if (write)
                    {
                        shortcut.TargetPath = exe;
                        shortcut.WorkingDirectory = Path.GetDirectoryName(exe);
                        shortcut.Arguments = "--tray";
                        shortcut.Description = Description;
                        shortcut.Save();
                    }
                    if (shortcut.Description != Description || shortcut.Arguments != "--tray") return "conflict";
                    return string.Equals((string)shortcut.TargetPath, exe, StringComparison.OrdinalIgnoreCase)
                        ? "on" : "other_path";
                }
                finally { Marshal.FinalReleaseComObject(shortcut); }
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        public string Startup
        {
            get
            {
                if (link == null || !Directory.Exists(Path.GetDirectoryName(link))) return "unavailable";
                try
                {
                    var attributes = File.GetAttributes(link);
                    if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                        return "conflict";
                    return InspectLink(link, false);
                }
                catch (FileNotFoundException) { return "off"; }
                catch (Exception) { return "unavailable"; }
            }
        }

        // Use the Windows file-operation dialog only on an explicit interactive request.
        // The screenshot process stays unelevated. Windows handles permission and cancellation.
        void InteractiveChange(bool enabled)
        {
            if (!enabled)
            {
                FileSystem.DeleteFile(link, UIOption.AllDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                return;
            }
            string temp = Path.Combine(Path.GetDirectoryName(exe), "PinShot-" + Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                InspectLink(temp, true);
                FileSystem.CopyFile(temp, link, UIOption.AllDialogs, UICancelOption.ThrowException);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public void SetStartup(bool enabled, bool interactive = false)
        {
            string current = Startup;
            string desired = enabled ? "on" : "off";
            if (current == desired) return;
            if (current == "conflict") throw new Fault("startup_conflict", "启动文件夹已有同名快捷方式，未修改。");
            if (current == "unavailable") throw new Fault("startup_failed", "无法访问当前用户的 Windows 启动文件夹。");
            try
            {
                if (interactive) InteractiveChange(enabled);
                else if (enabled) InspectLink(link, true);
                else File.Delete(link);
            }
            catch (OperationCanceledException) { throw new Fault("startup_cancelled", "已取消修改开机启动设置。"); }
            catch (Exception ex)
            {
                throw new Fault("startup_failed", "无法修改启动快捷方式（0x" + ex.HResult.ToString("X8") +
                    "），请检查 Windows 权限或策略。");
            }
            if (Startup != desired) throw new Fault("startup_failed", "Windows 未保存开机启动设置。");
        }
    }
}
