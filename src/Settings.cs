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
        const string Description = "PinShot";
        internal const string StartupFile = Description + ".lnk";
        string legacyLink;
        bool checkedLegacy;

        public static Settings ForUser(string executable = null)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (executable == null) executable = System.Reflection.Assembly.GetExecutingAssembly().Location;
            string id = WindowsIdentity.GetCurrent().User.Value;
            return new Settings(
                string.IsNullOrEmpty(local) ? null : Path.Combine(local, "PinShot", "hotkey.txt"),
                Path.Combine(Path.GetDirectoryName(executable), "PinShot." + id + ".hotkey.txt"),
                string.IsNullOrEmpty(startup) ? null : Path.Combine(startup, StartupFile), executable);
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
        string InspectLink(string path, bool write, string previousPath = null)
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
                    string target = shortcut.TargetPath;
                    string expected = previousPath == null ? Description : Path.GetFileNameWithoutExtension(previousPath) + " · " + Description;
                    if (shortcut.Description != expected || shortcut.Arguments != "--tray") return "conflict";
                    if (previousPath != null &&
                        (!string.Equals(Path.GetFileName(target), "PinShot.exe", StringComparison.OrdinalIgnoreCase) ||
                         !string.Equals((string)shortcut.WorkingDirectory, Path.GetDirectoryName(target), StringComparison.OrdinalIgnoreCase)))
                        return "conflict";
                    return string.Equals(target, exe, StringComparison.OrdinalIgnoreCase)
                        ? "on" : "other_path";
                }
                finally { Marshal.FinalReleaseComObject(shortcut); }
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        string LinkState(string path, string previousPath = null)
        {
            try
            {
                if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                    return "conflict";
                return InspectLink(path, false, previousPath);
            }
            catch (FileNotFoundException) { return "off"; }
            catch (Exception) { return "unavailable"; }
        }

        // Earlier releases used a four-character shortcut name as the description prefix.
        // Identify it once, then revalidate ownership on every read. Queries never rename files.
        string StartupState(out string active)
        {
            active = link;
            if (link == null || !Directory.Exists(Path.GetDirectoryName(link))) return "unavailable";
            string state = LinkState(link);
            if (state != "off" || Path.GetFileName(link) != StartupFile) return state;
            if (!checkedLegacy)
            {
                try
                {
                    string found = null;
                    foreach (string candidate in Directory.EnumerateFiles(Path.GetDirectoryName(link), "*.lnk"))
                    {
                        if (Path.GetFileNameWithoutExtension(candidate).Length != 4) continue;
                        string previous = LinkState(candidate, candidate);
                        if (previous != "on" && previous != "other_path") continue;
                        if (found != null) return "conflict";
                        found = candidate;
                    }
                    legacyLink = found;
                    checkedLegacy = true;
                }
                catch (Exception) { return "unavailable"; }
            }
            if (legacyLink == null) return "off";
            state = LinkState(legacyLink, legacyLink);
            if (state != "off") active = legacyLink;
            return state;
        }

        public string Startup
        {
            get { string active; return StartupState(out active); }
        }

        // Use the Windows file-operation dialog only on an explicit interactive request.
        // The screenshot process stays unelevated. Windows handles permission and cancellation.
        void InteractiveChange(bool enabled, string active)
        {
            if (!enabled)
            {
                FileSystem.DeleteFile(active, UIOption.AllDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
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
            string active;
            string current = StartupState(out active);
            string desired = enabled ? "on" : "off";
            if (current == desired && active == link) return;
            if (current == "conflict") throw new Fault("startup_conflict", "启动文件夹已有同名快捷方式，未修改。");
            if (current == "unavailable") throw new Fault("startup_failed", "无法访问当前用户的 Windows 启动文件夹。");
            try
            {
                // Move before refreshing the target so a failed migration cannot leave two login entries.
                bool migrate = enabled && active != link;
                if (migrate)
                {
                    if (interactive) FileSystem.MoveFile(active, link, UIOption.AllDialogs, UICancelOption.ThrowException);
                    else File.Move(active, link);
                }
                try
                {
                    if (interactive) InteractiveChange(enabled, active);
                    else if (enabled) InspectLink(link, true);
                    else File.Delete(active);
                }
                catch
                {
                    if (migrate && LinkState(link, active) == current)
                        File.Move(link, active);
                    throw;
                }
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
