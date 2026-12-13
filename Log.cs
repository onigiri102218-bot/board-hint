using System;
using System.IO;
using System.Text;
using System.Threading;

// Thread-safe rolling log. Kept deliberately small: status transitions,
// engine decisions, calibration timing and exceptions, never screenshots.
static class Log {
    static readonly object sync = new object();
    static string file = "";
    const long MaxBytes = 5L * 1024 * 1024;

    public static string Path { get { return file; } }
    public static string DirectoryPath {
        get { return string.IsNullOrEmpty(file) ? "" : System.IO.Path.GetDirectoryName(file); }
    }

    public static void Init() {
        if (!string.IsNullOrEmpty(file)) return;
        string dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BoardHint", "logs");
        System.IO.Directory.CreateDirectory(dir);
        file = System.IO.Path.Combine(dir, "boardhint.log");
        Info("===== Board Hint start " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " =====");
    }

    public static void Info(string message) { Write("INFO", message); }
    public static void Warn(string message) { Write("WARN", message); }
    public static void Error(string message) { Write("ERROR", message); }

    static void Write(string level, string message) {
        try {
            lock (sync) {
                InitFileOnly();
                if (File.Exists(file) && new FileInfo(file).Length > MaxBytes) {
                    string old = file + ".1";
                    try { if (File.Exists(old)) File.Delete(old); File.Move(file, old); } catch { }
                }
                string line = string.Format("{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] [{2}] {3}\r\n",
                    DateTime.Now, level, Thread.CurrentThread.ManagedThreadId, message ?? "");
                File.AppendAllText(file, line, Encoding.UTF8);
            }
        } catch { }
    }

    static void InitFileOnly() {
        if (!string.IsNullOrEmpty(file)) return;
        string dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BoardHint", "logs");
        System.IO.Directory.CreateDirectory(dir);
        file = System.IO.Path.Combine(dir, "boardhint.log");
    }
}
