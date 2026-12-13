using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

// Persistent GTP client for an open-source Go engine. KataGo CPU (bundled with
// the Pachi release) is preferred; Pachi and GNU Go are also accepted.
sealed class GoEngine : IDisposable {
    const string Letters = "ABCDEFGHJKLMNOPQRST";
    readonly object sync = new object();
    Process process;
    StreamWriter input;
    StreamReader output;
    string exe = null, args = "", working = "", engineName = "";
    string lastError = "";
    int thinkMs = 5000;
    bool disposed;

    public string Name { get { return string.IsNullOrEmpty(engineName) ? "内置围棋" : engineName; } }
    public string Error { get { lock (sync) return lastError; } }
    public bool Available { get { return exe != null; } }

    public GoEngine() {
        Find();
    }

    void Find() {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        int thinkSeconds = 5;
        try {
            string ini = Path.Combine(baseDir, "engine.ini");
            if (File.Exists(ini)) {
                foreach (string raw in File.ReadAllLines(ini, Encoding.UTF8)) {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = raw.Substring(eq + 1).Trim();
                    if (key == "gopath" && value.Length > 0) {
                        string candidate = Path.IsPathRooted(value) ? value : Path.Combine(baseDir, value);
                        if (File.Exists(candidate)) exe = candidate;
                        else if (Directory.Exists(candidate)) exe = FindInDirectory(candidate);
                    } else if (key == "gothink") {
                        int sec;
                        if (int.TryParse(value, out sec) && sec > 0) thinkSeconds = Math.Min(60, sec);
                    } else if (key == "goargs" && value.Length > 0) {
                        args = value;
                    }
                }
            }
        } catch { }
        thinkMs = thinkSeconds * 1000;

        if (exe == null) {
            string[] roots = {
                baseDir,
                Path.GetFullPath(Path.Combine(baseDir, "..")),
                Path.GetFullPath(Path.Combine(baseDir, "..", ".."))
            };
            string[] relatives = {
                Path.Combine("engine", "go"),
                Path.Combine("dist", "engine", "go"),
                Path.Combine("engine", "go", "Pachi-12.90"),
                Path.Combine("dist", "engine", "go", "Pachi-12.90")
            };
            foreach (string root in roots) {
                foreach (string rel in relatives) {
                    exe = FindInDirectory(Path.Combine(root, rel));
                    if (exe != null) break;
                }
                if (exe != null) break;
            }
        }
        if (exe == null) return;
        working = Path.GetDirectoryName(exe);

        string name = Path.GetFileName(exe).ToLowerInvariant();
        if (name.Contains("katago")) {
            engineName = "KataGo";
            string model = FindModel(working);
            string config = Path.Combine(working, "katago.cfg");
            if (model == null || !File.Exists(config)) {
                exe = null;
                return;
            }
            if (args.Length == 0)
                args = "gtp -model " + Quote(model) + " -config " + Quote(config);
        } else if (name.Contains("pachi")) {
            engineName = "Pachi";
            if (args.Length == 0) args = "-t " + Math.Max(1, thinkMs / 1000);
        } else if (name.Contains("gnugo")) {
            engineName = "GNU Go";
            if (args.Length == 0) args = "--mode gtp";
        } else {
            engineName = Path.GetFileNameWithoutExtension(exe);
        }
    }

    static string FindInDirectory(string dir) {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
        string[] names = { "katago_cpu.exe", "katago.exe", "pachi.exe", "gnugo.exe" };
        foreach (string name in names) {
            string p = Path.Combine(dir, name);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    static string FindModel(string dir) {
        try {
            string[] files = Directory.GetFiles(dir, "*.bin.gz");
            if (files.Length > 0) return files[0];
            files = Directory.GetFiles(dir, "*.bin");
            if (files.Length > 0) return files[0];
        } catch { }
        return null;
    }

    static string Quote(string path) { return "\"" + path + "\""; }

    public void Warmup() {
        try { lock (sync) Ensure(); } catch { }
    }

    bool Ensure() {
        if (disposed) return false;
        if (process != null && !process.HasExited) return true;
        if (exe == null) {
            lastError = "未找到围棋引擎（engine\\go）";
            return false;
        }
        try {
            var psi = new ProcessStartInfo(exe, args) {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = working
            };
            process = Process.Start(psi);
            if (process == null) {
                lastError = "围棋引擎启动失败";
                return false;
            }
            process.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { };
            process.BeginErrorReadLine();
            input = process.StandardInput;
            output = process.StandardOutput;
            input.AutoFlush = true;
            string response;
            if (!Send("version", 45000, out response)) {
                lastError = "围棋引擎握手超时: " + lastError;
                Stop();
                return false;
            }
            return true;
        } catch (Exception ex) {
            lastError = ex.Message;
            Stop();
            return false;
        }
    }

    public Point Choose(int[,] board, int side, int size, out bool pass, out string error) {
        pass = false;
        error = "";
        lock (sync) {
            if (!Ensure()) { error = lastError; return new Point(-1, -1); }
            string response;
            if (!Send("boardsize " + size, 10000, out response)) { Fail("boardsize", out error); return new Point(-1, -1); }
            if (!Send("clear_board", 10000, out response)) { Fail("clear_board", out error); return new Point(-1, -1); }
            Send("komi 6.5", 5000, out response);
            if (engineName == "KataGo") {
                string seconds = (thinkMs / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
                Send("time_settings 0 " + seconds + " 0", 5000, out response);
            }
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    int stone = board[x, y];
                    if (stone == 0) continue;
                    string color = stone == 1 ? "black" : "white";
                    if (!Send("play " + color + " " + Coord(x, y, size), 8000, out response)) {
                        Fail("play", out error);
                        return new Point(-1, -1);
                    }
                }
            }
            string who = side == 1 ? "black" : "white";
            int budget = Math.Max(10000, thinkMs + 15000);
            if (!Send("genmove " + who, budget, out response)) {
                Fail("genmove", out error);
                return new Point(-1, -1);
            }
            response = response.Trim().ToLowerInvariant();
            if (response == "pass" || response.StartsWith("resign")) {
                pass = true;
                return new Point(-1, -1);
            }
            Point point;
            if (!TryParse(response, size, out point)) {
                error = "围棋引擎返回无法解析的着法: " + response;
                return new Point(-1, -1);
            }
            return point;
        }
    }

    void Fail(string stage, out string error) {
        error = "围棋引擎 " + stage + " 失败: " + lastError;
        Stop();
    }

    bool Send(string command, int timeoutMs, out string response) {
        response = "";
        try {
            if (input == null || output == null || process == null || process.HasExited) {
                lastError = "围棋引擎进程未运行";
                return false;
            }
            input.WriteLine(command);
            input.Flush();
        } catch (Exception ex) {
            lastError = ex.Message;
            return false;
        }
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeoutMs) {
            string line;
            try {
                var task = output.ReadLineAsync();
                int remaining = (int)Math.Max(1, timeoutMs - watch.ElapsedMilliseconds);
                if (!task.Wait(remaining)) {
                    lastError = "等待 " + command + " 超时";
                    return false;
                }
                line = task.Result;
            } catch (Exception ex) {
                lastError = ex.Message;
                return false;
            }
            if (line == null) {
                lastError = "围棋引擎输出结束";
                return false;
            }
            line = line.Trim();
            if (line.StartsWith("=")) {
                response = line.Substring(1).Trim();
                return true;
            }
            if (line.StartsWith("?")) {
                lastError = line.Substring(1).Trim();
                return false;
            }
        }
        lastError = "等待 " + command + " 超时";
        return false;
    }

    static string Coord(int x, int y, int size) {
        if (x < 0 || x >= Letters.Length || y < 0 || y >= size) return "pass";
        return Letters[x] + (size - y).ToString(CultureInfo.InvariantCulture);
    }

    static bool TryParse(string text, int size, out Point point) {
        point = new Point(-1, -1);
        text = text.Trim();
        if (text.Length < 2) return false;
        int x = Letters.IndexOf(char.ToUpperInvariant(text[0]));
        int row;
        if (x < 0 || !int.TryParse(text.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out row)) return false;
        int y = size - row;
        if (x < 0 || x >= size || y < 0 || y >= size) return false;
        point = new Point(x, y);
        return true;
    }

    void Stop() {
        try { if (input != null) input.Close(); } catch { }
        try { if (output != null) output.Close(); } catch { }
        try { if (process != null && !process.HasExited) process.Kill(); } catch { }
        try { if (process != null) process.Dispose(); } catch { }
        process = null;
        input = null;
        output = null;
    }

    public void Dispose() {
        lock (sync) {
            disposed = true;
            Stop();
        }
    }
}
