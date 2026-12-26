using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class CopyPathName {
    static readonly string TempDir = Path.Combine(Path.GetTempPath(), "CopyPathName");
    static readonly string SessionFile = Path.Combine(TempDir, "session.txt");
    const string MutexName = "Local\\CopyPathName_Session_v1";
    const int QuietMs = 200;
    const int MaxWaitMs = 3000;
    const int PollMs = 40;
    static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    class VerbDef {
        public string Key;
        public string Text;
        public string Mode;
        public string Icon;
        public VerbDef(string key, string text, string mode, string icon) {
            Key = key; Text = text; Mode = mode; Icon = icon;
        }
    }

    class LocationDef {
        public string Path;
        public string Token;
        public bool OnlyPath;
        public LocationDef(string path, string token, bool onlyPath) { Path = path; Token = token; OnlyPath = onlyPath; }
    }

    static readonly VerbDef[] Verbs = new VerbDef[] {
        new VerbDef("CopyFullPath", "复制路径", "path", @"C:\Windows\System32\imageres.dll,-5302"),
        new VerbDef("CopyName", "复制名称", "name", @"C:\Windows\System32\imageres.dll,-5304"),
        new VerbDef("CopyPathAndName", "复制路径和名称", "both", @"C:\Windows\System32\imageres.dll,-5304")
    };

    static readonly LocationDef[] Locations = new LocationDef[] {
        new LocationDef(@"Software\Classes\*\shell", "%1", false),
        new LocationDef(@"Software\Classes\Directory\shell", "%1", false),
        new LocationDef(@"Software\Classes\Directory\Background\shell", "%V", true),
        new LocationDef(@"Software\Classes\Drive\shell", "%1", false),
        new LocationDef(@"Software\Classes\DesktopBackground\shell", "%V", true)
    };

    static string TargetExePath {
        get {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "CopyPathName", "CopyPathName.exe");
        }
    }

    [STAThread]
    static int Main() {
        string[] args = ParseRawArgs(Environment.CommandLine);
        if (args.Length >= 2) {
            string mode = args[0].ToLowerInvariant();
            if (mode == "path" || mode == "name" || mode == "both") {
                return RunCopy(mode, args[1]);
            }
        }
        if (args.Length >= 1) {
            string cmd = args[0].ToLowerInvariant();
            if (cmd == "install") {
                try { Install(); return 0; } catch { return 2; }
            }
            if (cmd == "uninstall") {
                try { Uninstall(); return 0; } catch { return 2; }
            }
            if (cmd == "status") {
                return IsInstalled() ? 0 : 1;
            }
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
        return 0;
    }

    static string Install() {
        string target = TargetExePath;
        string current = Application.ExecutablePath;
        if (!string.Equals(Path.GetFullPath(current), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) {
            string dir = Path.GetDirectoryName(target);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            try {
                File.Copy(current, target, true);
            } catch (IOException) {
                if (!File.Exists(target)) throw;
            }
        }
        using (RegistryKey root = Registry.CurrentUser) {
            foreach (LocationDef loc in Locations) {
                foreach (VerbDef v in Verbs) {
                    try { root.DeleteSubKeyTree(loc.Path + "\\" + v.Key, false); } catch { }
                }
            }
            foreach (LocationDef loc in Locations) {
                foreach (VerbDef v in Verbs) {
                    if (loc.OnlyPath && v.Mode != "path") continue;
                    string keyPath = loc.Path + "\\" + v.Key;
                    using (RegistryKey k = root.CreateSubKey(keyPath)) {
                        k.SetValue("", v.Text, RegistryValueKind.String);
                        k.SetValue("Icon", v.Icon, RegistryValueKind.String);
                        k.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
                        using (RegistryKey ck = root.CreateSubKey(keyPath + "\\command")) {
                            ck.SetValue("", "\"" + target + "\" " + v.Mode + " \"" + loc.Token + "\"", RegistryValueKind.String);
                        }
                    }
                }
            }
        }
        return target;
    }

    static void Uninstall() {
        using (RegistryKey root = Registry.CurrentUser) {
            foreach (LocationDef loc in Locations) {
                foreach (VerbDef v in Verbs) {
                    try { root.DeleteSubKeyTree(loc.Path + "\\" + v.Key, false); } catch { }
                }
            }
        }
    }

    static bool IsInstalled() {
        try {
            using (RegistryKey root = Registry.CurrentUser) {
                using (RegistryKey k = root.OpenSubKey(@"Software\Classes\*\shell\CopyFullPath\command")) {
                    if (k == null) return false;
                    object val = k.GetValue("");
                    return val != null && val.ToString().Length > 0;
                }
            }
        } catch {
            return false;
        }
    }

    static int RunCopy(string mode, string path) {
        if (path.Length == 0) return 1;
        bool isLeader = Register(mode, path);
        if (!isLeader) return 0;
        List<string> items = Collect();
        if (items.Count == 0) return 0;
        string text = BuildText(items, mode);
        if (!SetClipboard(text)) return 2;
        return 0;
    }

    static bool Register(string mode, string path) {
        using (Mutex mutex = new Mutex(false, MutexName)) {
            bool locked = false;
            try {
                try { locked = mutex.WaitOne(3000); } catch (AbandonedMutexException) { locked = true; }
                Directory.CreateDirectory(TempDir);
                bool append = false;
                if (File.Exists(SessionFile)) {
                    try {
                        double age = (DateTime.UtcNow - File.GetLastWriteTimeUtc(SessionFile)).TotalMilliseconds;
                        if (age < 1500) append = true;
                    } catch { }
                }
                string line = mode + "\t" + path.Replace("\r", " ").Replace("\n", " ") + "\n";
                if (append) File.AppendAllText(SessionFile, line, Utf8NoBom);
                else File.WriteAllText(SessionFile, line, Utf8NoBom);
                return !append;
            } finally {
                if (locked) mutex.ReleaseMutex();
            }
        }
    }

    static List<string> Collect() {
        List<string> result = new List<string>();
        DateTime start = DateTime.UtcNow;
        long lastLen = -1;
        DateTime lastChange = DateTime.UtcNow;
        while (true) {
            Thread.Sleep(PollMs);
            long len = 0;
            try {
                FileInfo fi = new FileInfo(SessionFile);
                if (fi.Exists) len = fi.Length;
            } catch { }
            if (len != lastLen) {
                lastLen = len;
                lastChange = DateTime.UtcNow;
            }
            double quiet = (DateTime.UtcNow - lastChange).TotalMilliseconds;
            double total = (DateTime.UtcNow - start).TotalMilliseconds;
            if (quiet >= QuietMs || total >= MaxWaitMs) break;
        }
        using (Mutex mutex = new Mutex(false, MutexName)) {
            bool locked = false;
            try {
                try { locked = mutex.WaitOne(3000); } catch (AbandonedMutexException) { locked = true; }
                if (File.Exists(SessionFile)) {
                    string[] lines = File.ReadAllLines(SessionFile, Utf8NoBom);
                    HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string line in lines) {
                        int tab = line.IndexOf('\t');
                        if (tab <= 0) continue;
                        string p = line.Substring(tab + 1);
                        if (p.Length > 0 && seen.Add(p)) result.Add(p);
                    }
                    File.Delete(SessionFile);
                }
            } finally {
                if (locked) mutex.ReleaseMutex();
            }
        }
        return result;
    }

    static string BuildText(List<string> items, string mode) {
        StringBuilder sb = new StringBuilder();
        foreach (string path in items) {
            if (mode == "path") {
                sb.Append(path).Append("\r\n");
            } else if (mode == "name") {
                sb.Append(GetName(path)).Append("\r\n");
            } else {
                sb.Append(path).Append("\r\n");
                sb.Append(GetName(path)).Append("\r\n");
            }
        }
        return sb.ToString().TrimEnd('\r', '\n');
    }

    static string GetName(string path) {
        string p = path.TrimEnd('\\', '/');
        if (p.Length == 0) return path;
        if (p.Length == 2 && p[1] == ':') return p + "\\";
        string name = Path.GetFileName(p);
        return string.IsNullOrEmpty(name) ? path : name;
    }

    static bool SetClipboard(string text) {
        for (int i = 0; i < 10; i++) {
            try {
                Clipboard.SetDataObject(text, true, 10, 100);
                return true;
            } catch {
                Thread.Sleep(50);
            }
        }
        return false;
    }

    static string[] ParseRawArgs(string cmdLine) {
        List<string> result = new List<string>();
        int i = 0;
        int n = cmdLine.Length;
        if (i < n && cmdLine[i] == '"') {
            i++;
            while (i < n && cmdLine[i] != '"') i++;
            if (i < n) i++;
        } else {
            while (i < n && !char.IsWhiteSpace(cmdLine[i])) i++;
        }
        while (i < n) {
            while (i < n && char.IsWhiteSpace(cmdLine[i])) i++;
            if (i >= n) break;
            if (cmdLine[i] == '"') {
                i++;
                int start = i;
                while (i < n && cmdLine[i] != '"') i++;
                result.Add(cmdLine.Substring(start, i - start));
                if (i < n) i++;
            } else {
                int start = i;
                while (i < n && !char.IsWhiteSpace(cmdLine[i])) i++;
                result.Add(cmdLine.Substring(start, i - start));
            }
        }
        return result.ToArray();
    }

    class MainForm : Form {
        Label statusLabel;
        Button installButton;
        Button uninstallButton;

        public MainForm() {
            Text = "复制路径和名称";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(420, 200);
            Font = new Font("Microsoft YaHei UI", 9F);

            Label title = new Label();
            title.Text = "右键菜单：复制路径 / 复制名称 / 复制路径和名称";
            title.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            title.AutoSize = false;
            title.Location = new Point(20, 18);
            title.Size = new Size(380, 24);
            Controls.Add(title);

            statusLabel = new Label();
            statusLabel.AutoSize = false;
            statusLabel.Location = new Point(20, 52);
            statusLabel.Size = new Size(380, 22);
            Controls.Add(statusLabel);

            installButton = new Button();
            installButton.Text = "安装右键菜单";
            installButton.Location = new Point(20, 90);
            installButton.Size = new Size(180, 34);
            installButton.Click += delegate { DoInstall(); };
            Controls.Add(installButton);

            uninstallButton = new Button();
            uninstallButton.Text = "移除右键菜单";
            uninstallButton.Location = new Point(220, 90);
            uninstallButton.Size = new Size(180, 34);
            uninstallButton.Click += delegate { DoUninstall(); };
            Controls.Add(uninstallButton);

            Label hint = new Label();
            hint.Text = "安装后，在文件、文件夹、驱动器、文件夹空白处和桌面空白处右键即可看到上述选项。";
            hint.ForeColor = Color.Gray;
            hint.AutoSize = false;
            hint.Location = new Point(20, 138);
            hint.Size = new Size(380, 44);
            Controls.Add(hint);

            UpdateStatus();
        }

        void UpdateStatus() {
            if (IsInstalled()) {
                statusLabel.Text = "当前状态：已安装";
                statusLabel.ForeColor = Color.FromArgb(0, 128, 0);
            } else {
                statusLabel.Text = "当前状态：未安装";
                statusLabel.ForeColor = Color.FromArgb(160, 0, 0);
            }
        }

        void DoInstall() {
            installButton.Enabled = false;
            uninstallButton.Enabled = false;
            try {
                Install();
                UpdateStatus();
                MessageBox.Show(this, "已安装右键菜单。", "复制路径和名称", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex) {
                MessageBox.Show(this, "安装失败：" + ex.Message, "复制路径和名称", MessageBoxButtons.OK, MessageBoxIcon.Error);
            } finally {
                installButton.Enabled = true;
                uninstallButton.Enabled = true;
            }
        }

        void DoUninstall() {
            installButton.Enabled = false;
            uninstallButton.Enabled = false;
            try {
                Uninstall();
                UpdateStatus();
                MessageBox.Show(this, "已移除右键菜单。", "复制路径和名称", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex) {
                MessageBox.Show(this, "移除失败：" + ex.Message, "复制路径和名称", MessageBoxButtons.OK, MessageBoxIcon.Error);
            } finally {
                installButton.Enabled = true;
                uninstallButton.Enabled = true;
            }
        }
    }
}
