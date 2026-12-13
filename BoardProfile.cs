using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

sealed class BoardProfile {
    public int Version = 2;
    public string Game = "中国象棋";
    public int Cells = 9;
    public int Rows = 10;
    // 0 = bottom seat is mine (auto red/black per game), 1 = always Red/Black(first), 2 = always Black/White(second)
    public int SideMode = 0;
    // 0 = auto, 1 = Red/First, 2 = Black/Second
    public int InitialTurn = 0;
    public string WindowTitle = "";
    public string ProcessName = "";
    public bool IsDesktopRegion;
    public int ClientW;
    public int ClientH;
    public PointF TopLeft;
    public PointF TopRight;
    public PointF BottomLeft;
    public PointF BottomRight;

    public static string DefaultPath {
        get {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BoardHint",
                "profile.ini");
        }
    }

    public bool IsValid {
        get {
            if (Version < 2 || ClientW < 100 || ClientH < 100) return false;
            double step = ChessRecognizer.ApproxCellStep(TopLeft, TopRight, BottomLeft, BottomRight);
            return step >= 12.0;
        }
    }

    public void GetScaledCorners(int currentW, int currentH, out PointF tl, out PointF tr, out PointF bl, out PointF br) {
        if (ClientW <= 0 || ClientH <= 0 || (currentW == ClientW && currentH == ClientH)) {
            tl = TopLeft;
            tr = TopRight;
            bl = BottomLeft;
            br = BottomRight;
            return;
        }
        float sx = currentW / (float)ClientW;
        float sy = currentH / (float)ClientH;
        tl = new PointF(TopLeft.X * sx, TopLeft.Y * sy);
        tr = new PointF(TopRight.X * sx, TopRight.Y * sy);
        bl = new PointF(BottomLeft.X * sx, BottomLeft.Y * sy);
        br = new PointF(BottomRight.X * sx, BottomRight.Y * sy);
    }

    public RectangleF GetBoundingBox(int currentW, int currentH, float padRatio = 0.08f) {
        PointF tl, tr, bl, br;
        GetScaledCorners(currentW, currentH, out tl, out tr, out bl, out br);
        float minX = Math.Min(Math.Min(tl.X, tr.X), Math.Min(bl.X, br.X));
        float minY = Math.Min(Math.Min(tl.Y, tr.Y), Math.Min(bl.Y, br.Y));
        float maxX = Math.Max(Math.Max(tl.X, tr.X), Math.Max(bl.X, br.X));
        float maxY = Math.Max(Math.Max(tl.Y, tr.Y), Math.Max(bl.Y, br.Y));
        float padX = (maxX - minX) * padRatio;
        float padY = (maxY - minY) * padRatio;
        float x = Math.Max(0, minX - padX);
        float y = Math.Max(0, minY - padY);
        float r = Math.Min(currentW, maxX + padX);
        float b = Math.Min(currentH, maxY + padY);
        return new RectangleF(x, y, Math.Max(1, r - x), Math.Max(1, b - y));
    }

    public static BoardProfile Load(string path = null) {
        if (string.IsNullOrEmpty(path)) path = DefaultPath;
        try {
            if (!File.Exists(path)) return null;
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8)) {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                map[raw.Substring(0, eq).Trim()] = raw.Substring(eq + 1).Trim();
            }
            int ver;
            if (!TryInt(map, "version", out ver) || ver < 2) return null;

            var p = new BoardProfile();
            p.Version = ver;
            p.Game = GetStr(map, "game", "中国象棋");
            TryInt(map, "cells", out p.Cells); if (p.Cells < 2) p.Cells = 9;
            TryInt(map, "rows", out p.Rows); if (p.Rows < 2) p.Rows = 10;
            TryInt(map, "sideMode", out p.SideMode);
            TryInt(map, "initialTurn", out p.InitialTurn);
            p.WindowTitle = GetStr(map, "title", "");
            p.ProcessName = GetStr(map, "process", "");
            int desktop;
            if (TryInt(map, "desktop", out desktop)) p.IsDesktopRegion = desktop != 0;
            if (!TryInt(map, "clientW", out p.ClientW) || !TryInt(map, "clientH", out p.ClientH)) return null;

            float tlx, tly, trx, try_, blx, bly, brx, bry;
            if (!TryFloat(map, "tlX", out tlx) || !TryFloat(map, "tlY", out tly) ||
                !TryFloat(map, "trX", out trx) || !TryFloat(map, "trY", out try_) ||
                !TryFloat(map, "blX", out blx) || !TryFloat(map, "blY", out bly) ||
                !TryFloat(map, "brX", out brx) || !TryFloat(map, "brY", out bry)) {
                return null;
            }
            p.TopLeft = new PointF(tlx, tly);
            p.TopRight = new PointF(trx, try_);
            p.BottomLeft = new PointF(blx, bly);
            p.BottomRight = new PointF(brx, bry);
            return p.IsValid ? p : null;
        } catch {
            return null;
        }
    }

    public void Save(string path = null) {
        if (string.IsNullOrEmpty(path)) path = DefaultPath;
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var sb = new StringBuilder();
        sb.AppendLine("version=" + Version);
        sb.AppendLine("game=" + Game);
        sb.AppendLine("cells=" + Cells);
        sb.AppendLine("rows=" + Rows);
        sb.AppendLine("sideMode=" + SideMode);
        sb.AppendLine("initialTurn=" + InitialTurn);
        sb.AppendLine("title=" + WindowTitle);
        sb.AppendLine("process=" + ProcessName);
        sb.AppendLine("desktop=" + (IsDesktopRegion ? 1 : 0));
        sb.AppendLine("clientW=" + ClientW);
        sb.AppendLine("clientH=" + ClientH);
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "tlX={0:F2}", TopLeft.X));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "tlY={0:F2}", TopLeft.Y));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "trX={0:F2}", TopRight.X));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "trY={0:F2}", TopRight.Y));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "blX={0:F2}", BottomLeft.X));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "blY={0:F2}", BottomLeft.Y));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "brX={0:F2}", BottomRight.X));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "brY={0:F2}", BottomRight.Y));
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    static string GetStr(Dictionary<string, string> m, string k, string def) {
        string v;
        return m.TryGetValue(k, out v) ? v : def;
    }

    static bool TryInt(Dictionary<string, string> m, string k, out int val) {
        val = 0;
        string v;
        return m.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
    }

    static bool TryFloat(Dictionary<string, string> m, string k, out float val) {
        val = 0;
        string v;
        return m.TryGetValue(k, out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
    }
}
