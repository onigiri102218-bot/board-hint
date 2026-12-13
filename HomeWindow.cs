using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Ui {
    public static readonly Color Bg = Color.FromArgb(11, 17, 22);
    public static readonly Color Sidebar = Color.FromArgb(15, 24, 32);
    public static readonly Color Card = Color.FromArgb(20, 33, 43);
    public static readonly Color Card2 = Color.FromArgb(25, 42, 53);
    public static readonly Color Border = Color.FromArgb(38, 58, 70);
    public static readonly Color Text = Color.FromArgb(232, 241, 245);
    public static readonly Color Muted = Color.FromArgb(143, 166, 178);
    public static readonly Color Accent = Color.FromArgb(87, 224, 138);
    public static readonly Color Accent2 = Color.FromArgb(64, 180, 235);
    public static readonly Color Danger = Color.FromArgb(235, 105, 105);

    public static Font Font(float size, bool bold) {
        return new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
    }
    public static GraphicsPath Round(Rectangle r, int radius) {
        var path = new GraphicsPath();
        int d = Math.Max(2, radius * 2);
        if (d > r.Width) d = r.Width;
        if (d > r.Height) d = r.Height;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
    public static string Version {
        get {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "1.0.0" : v.Major + "." + v.Minor + "." + v.Build;
        }
    }
    public static string ShortGpu(string name) {
        if (string.IsNullOrEmpty(name)) return "CPU 内置";
        return name.Replace("NVIDIA ", "").Replace("GeForce ", "").Replace(" GPU", "");
    }
}

internal sealed class HomeMove {
    public string Text = "";
    public double Prob;
    public int Cp;
}
internal sealed class HomeSnapshot {
    public string Game = "自动识别";
    public string Status = "等待游戏窗口";
    public string Side = "自动";
    public string Engine = "内置搜索";
    public string EngineKind = "";
    public string Gpu = "";
    public string AnalysisError = "";
    public bool Paused, Calibrating, EngineEnabled;
    public int Depth, MultiPv = 5, ThinkMs = 500;
    public bool LowConfidenceStopped, OnnxReady, HasProfile;
    public double OnnxMinConf, OnnxMeanConf;
    public long OnnxMs;
    public string OnnxNote = "", TurnText = "--";
    public List<HomeMove> Moves = new List<HomeMove>();
}

class Card : Panel {
    public int Radius = 14;
    public Color Fill = Ui.Card;
    public bool DrawBorder = true;
    public Card() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Bg;
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Ui.Round(r, Radius))
        using (var brush = new SolidBrush(Fill)) g.FillPath(brush, path);
        if (DrawBorder) {
            using (var path = Ui.Round(r, Radius))
            using (var pen = new Pen(Ui.Border, 1)) g.DrawPath(pen, path);
        }
    }
}

sealed class ModernButton : Control {
    public enum Kind { Primary, Secondary, Ghost }
    public Kind Style = Kind.Secondary;
    bool hover, down;
    public ModernButton() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = Ui.Font(9.5f, true);
        Height = 38;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 1, Width - 1, Height - 3);
        Color fill, border, ink;
        if (Style == Kind.Primary) {
            fill = down ? Color.FromArgb(70, 196, 120) : hover ? Color.FromArgb(101, 237, 153) : Ui.Accent;
            border = fill;
            ink = Color.FromArgb(8, 30, 20);
        } else if (Style == Kind.Ghost) {
            fill = hover ? Color.FromArgb(28, 44, 55) : Ui.Card;
            border = Ui.Border;
            ink = Ui.Muted;
        } else {
            fill = down ? Color.FromArgb(18, 30, 39) : hover ? Color.FromArgb(31, 49, 61) : Ui.Card2;
            border = Ui.Border;
            ink = Ui.Text;
        }
        using (var path = Ui.Round(r, 10))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(border, 1)) {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, r, ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

sealed class NavButton : Control {
    public bool Selected;
    bool hover;
    public NavButton(string text) {
        Text = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = Ui.Font(10f, true);
        Height = 44;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 2, Width - 1, Height - 5);
        if (Selected || hover) {
            using (var path = Ui.Round(r, 10))
            using (var brush = new SolidBrush(Selected ? Color.FromArgb(21, 39, 51) : Color.FromArgb(18, 31, 41)))
                g.FillPath(brush, path);
        }
        if (Selected) {
            using (var brush = new SolidBrush(Ui.Accent)) g.FillRectangle(brush, 0, 12, 3, 20);
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(18, 2, Width - 24, Height - 5),
            Selected ? Ui.Text : (hover ? Color.FromArgb(200, 216, 224) : Ui.Muted),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

sealed class StatCard : Card {
    readonly Label title, value, sub;
    public StatCard(string t, string v, string s) {
        title = new Label { Text = t, ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(16, 13) };
        value = new Label { Text = v, ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(16f, true), AutoSize = true, Location = new Point(16, 36) };
        sub = new Label { Text = s, ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(16, 68) };
        Controls.Add(title); Controls.Add(value); Controls.Add(sub);
    }
    public void SetValue(string v, string s) { value.Text = v; sub.Text = s; }
}

sealed class Slider : Control {
    int minimum = 0, maximum = 100, value = 0;
    bool dragging;
    public Slider() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 30;
        Cursor = Cursors.Hand;
    }
    public int Minimum { get { return minimum; } set { minimum = value; if (this.value < minimum) this.value = minimum; Invalidate(); } }
    public int Maximum { get { return maximum; } set { maximum = value; if (this.value > maximum) this.value = maximum; Invalidate(); } }
    public int Value {
        get { return value; }
        set {
            int next = Math.Max(minimum, Math.Min(maximum, value));
            if (next == this.value) return;
            this.value = next;
            Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }
    public bool Dragging { get { return dragging; } }
    public event EventHandler ValueChanged;
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) { dragging = true; SetFromX(e.X); }
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (dragging) SetFromX(e.X);
        base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { dragging = false; base.OnMouseUp(e); }
    void SetFromX(int x) {
        int left = 8, width = Math.Max(1, Width - 16);
        double ratio = (double)(x - left) / width;
        ratio = Math.Max(0, Math.Min(1, ratio));
        Value = minimum + (int)Math.Round(ratio * (maximum - minimum));
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int left = 8, width = Math.Max(1, Width - 16), cy = Height / 2;
        using (var track = new SolidBrush(Color.FromArgb(39, 54, 64))) g.FillRectangle(track, left, cy - 3, width, 6);
        double ratio = maximum == minimum ? 0 : (double)(value - minimum) / (maximum - minimum);
        int fill = (int)Math.Round(ratio * width);
        using (var brush = new SolidBrush(Ui.Accent)) g.FillRectangle(brush, left, cy - 3, fill, 6);
        int knob = left + fill;
        using (var brush = new SolidBrush(Ui.Text)) g.FillEllipse(brush, knob - 7, cy - 7, 14, 14);
        using (var pen = new Pen(Ui.Accent, 2)) g.DrawEllipse(pen, knob - 7, cy - 7, 14, 14);
    }
}

sealed class Stepper : Control {
    int minimum = 1, maximum = 8, value = 5;
    readonly Font glyph = Ui.Font(13f, true), number = Ui.Font(10.5f, true);
    public Stepper() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 32;
        Cursor = Cursors.Hand;
    }
    public int Minimum { get { return minimum; } set { minimum = value; if (this.value < minimum) this.value = minimum; Invalidate(); } }
    public int Maximum { get { return maximum; } set { maximum = value; if (this.value > maximum) this.value = maximum; Invalidate(); } }
    public int Value {
        get { return value; }
        set { int next = Math.Max(minimum, Math.Min(maximum, value)); if (next == this.value) return; this.value = next; Invalidate(); }
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button == MouseButtons.Left) {
            if (e.X < 32) Value = value - 1;
            else if (e.X > Width - 32) Value = value + 1;
        }
        base.OnMouseDown(e);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 1, Width - 1, Height - 3);
        using (var path = Ui.Round(r, 9))
        using (var brush = new SolidBrush(Ui.Card2))
        using (var pen = new Pen(Ui.Border, 1)) {
            g.FillPath(brush, path); g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, "−", glyph, new Rectangle(6, 1, 26, Height - 3), Ui.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, value.ToString(), number, new Rectangle(32, 1, Width - 64, Height - 3), Ui.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "+", glyph, new Rectangle(Width - 32, 1, 26, Height - 3), Ui.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
    protected override void Dispose(bool disposing) {
        if (disposing) { glyph.Dispose(); number.Dispose(); }
        base.Dispose(disposing);
    }
}

sealed class GameCard : Card {
    public readonly string Game;
    public bool Selected;
    bool hover;
    readonly string blurb;
    readonly Font fCircle = Ui.Font(13f, true), fTitle = Ui.Font(12f, true), fDesc = Ui.Font(8.5f, false), fSel = Ui.Font(8.5f, true);
    public GameCard(string game, string blurb) {
        Game = game; this.blurb = blurb;
        Cursor = Cursors.Hand;
        Font = Ui.Font(12f, true);
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Fill = Selected ? Color.FromArgb(23, 42, 51) : (hover ? Color.FromArgb(24, 40, 51) : Ui.Card);
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Selected) {
            using (var path = Ui.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
            using (var pen = new Pen(Ui.Accent, 2)) g.DrawPath(pen, path);
        }
        using (var brush = new SolidBrush(Selected ? Ui.Accent : Ui.Card2))
            g.FillEllipse(brush, 18, 18, 34, 34);
        TextRenderer.DrawText(g, Game.Substring(0, 1), fCircle, new Rectangle(18, 18, 34, 34),
            Selected ? Color.FromArgb(8, 30, 20) : Ui.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Game, fTitle, new Rectangle(64, 16, Width - 80, 24), Ui.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, blurb, fDesc, new Rectangle(64, 42, Width - 80, 40), Ui.Muted,
            TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        if (Selected)
            TextRenderer.DrawText(g, "已选择", fSel, new Rectangle(Width - 70, Height - 26, 54, 18),
                Ui.Accent, TextFormatFlags.Right | TextFormatFlags.NoPadding);
    }
    protected override void Dispose(bool disposing) {
        if (disposing) { fCircle.Dispose(); fTitle.Dispose(); fDesc.Dispose(); fSel.Dispose(); }
        base.Dispose(disposing);
    }
}

sealed class MoveRow : Control {
    int rank, cp;
    double prob;
    string text = "";
    readonly Font fRank = Ui.Font(8f, true), fText = Ui.Font(10f, false), fCp = Ui.Font(8.5f, false), fPct = Ui.Font(10f, true);
    public MoveRow() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Card;
        Height = 34;
    }
    public void SetData(int rank, string text, double prob, int cp) {
        this.rank = rank; this.text = text; this.prob = prob; this.cp = cp;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cy = Height / 2f;
        using (var brush = new SolidBrush(rank == 1 ? Ui.Accent : Ui.Card2))
            g.FillEllipse(brush, 0, cy - 9, 18, 18);
        TextRenderer.DrawText(g, rank.ToString(), fRank, new Rectangle(0, (int)cy - 9, 18, 18),
            rank == 1 ? Color.FromArgb(8, 30, 20) : Ui.Accent2,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, text, fText, new Rectangle(28, (int)cy - 10, 150, 20), Ui.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        string cpText = cp >= 29000 ? "绝杀" : (cp > 0 ? "+" + cp : cp.ToString());
        TextRenderer.DrawText(g, cpText, fCp, new Rectangle(190, (int)cy - 9, 58, 18), Ui.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        int barX = 258, barW = Math.Max(60, Width - barX - 78);
        using (var track = new SolidBrush(Color.FromArgb(39, 54, 64)))
            g.FillRectangle(track, barX, cy - 2, barW, 4);
        int fill = (int)Math.Round(Math.Max(0, Math.Min(1, prob)) * barW);
        using (var brush = new SolidBrush(rank == 1 ? Ui.Accent : Ui.Accent2))
            g.FillRectangle(brush, barX, cy - 2, fill, 4);
        TextRenderer.DrawText(g, (prob * 100).ToString("0.0") + "%", fPct,
            new Rectangle(Width - 72, (int)cy - 10, 72, 20), rank == 1 ? Ui.Accent : Ui.Text,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
    protected override void Dispose(bool disposing) {
        if (disposing) { fRank.Dispose(); fText.Dispose(); fCp.Dispose(); fPct.Dispose(); }
        base.Dispose(disposing);
    }
}

sealed class HomeWindow : Form {
    readonly Assistant owner;
    readonly Timer refresh = new Timer();
    readonly Panel content;
    readonly NavButton[] nav = new NavButton[5];
    readonly Panel[] pages = new Panel[5];
    int page = -1;
    bool exiting, notified;

    Label heroStatus, sideLabel, engineLine, gpuLine, engineWarn;
    ModernButton pauseBtn;
    StatCard gameStat, engineStat, candStat, gpuStat;
    MoveRow[] rows = new MoveRow[5];
    Label emptyMoves;
    GameCard[] games = new GameCard[5];
    GameCard autoCard;
    Stepper multiStep;
    Label aboutVersion;
    Slider thinkSlider;
    Label thinkValue;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, int w, int l);

    public HomeWindow(Assistant owner) {
        this.owner = owner;
        Text = "黑棋落点助手";
        ClientSize = new Size(1000, 680);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Ui.Bg;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        ShowInTaskbar = true;
        KeyPreview = true;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        BuildTitle();
        BuildSidebar();
        content = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg, Padding = new Padding(0) };
        Controls.Add(content);
        content.BringToFront();

        BuildOverview();
        BuildGames();
        BuildEngine();
        BuildCalibrate();
        BuildAbout();
        ShowPage(0);

        refresh.Interval = 700;
        refresh.Tick += delegate { RefreshState(); };
        refresh.Start();
        RefreshState();
    }

    void BuildTitle() {
        var bar = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Ui.Sidebar };
        Controls.Add(bar);
        var logo = new PictureBox { Location = new Point(18, 11), Size = new Size(32, 32), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Ui.Sidebar };
        try { logo.Image = Icon.ToBitmap(); } catch { }
        var title = new Label { Text = "黑棋落点助手", ForeColor = Ui.Text, BackColor = Ui.Sidebar, Font = Ui.Font(12f, true), AutoSize = true, Location = new Point(60, 10) };
        var sub = new Label { Text = "本地 AI 棋盘提示 · 不上传棋局", ForeColor = Ui.Muted, BackColor = Ui.Sidebar, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(60, 31) };
        var min = new Label { Text = "—", ForeColor = Ui.Muted, BackColor = Ui.Sidebar, Font = Ui.Font(12f, true), AutoSize = false, Size = new Size(38, 30), Location = new Point(900, 12), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand };
        var close = new Label { Text = "×", ForeColor = Ui.Muted, BackColor = Ui.Sidebar, Font = Ui.Font(14f, true), AutoSize = false, Size = new Size(38, 30), Location = new Point(942, 12), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand };
        foreach (var c in new Control[] { bar, logo, title, sub }) c.MouseDown += Drag;
        min.MouseEnter += delegate { min.ForeColor = Ui.Text; };
        min.MouseLeave += delegate { min.ForeColor = Ui.Muted; };
        min.Click += delegate { WindowState = FormWindowState.Minimized; };
        close.MouseEnter += delegate { close.ForeColor = Ui.Text; };
        close.MouseLeave += delegate { close.ForeColor = Ui.Muted; };
        close.Click += delegate { Close(); };
        bar.Controls.AddRange(new Control[] { logo, title, sub, min, close });
    }

    void Drag(object sender, MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, 0xA1, 0x2, 0);
    }

    void BuildSidebar() {
        var side = new Panel { Dock = DockStyle.Left, Width = 216, BackColor = Ui.Sidebar };
        Controls.Add(side);
        side.BringToFront();
        string[] names = { "概览", "棋种", "AI 引擎", "校准与残局", "关于" };
        for (int i = 0; i < names.Length; i++) {
            int index = i;
            var b = new NavButton(names[i]) { Location = new Point(16, 28 + i * 54), Width = 184 };
            b.Click += delegate { ShowPage(index); };
            nav[i] = b;
            side.Controls.Add(b);
        }
        var state = new Label { Text = "●  提示服务正在运行", ForeColor = Ui.Accent, BackColor = Ui.Sidebar, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(20, 468) };
        var ver = new Label { Text = "版本 " + Ui.Version + " · MIT", ForeColor = Ui.Muted, BackColor = Ui.Sidebar, Font = Ui.Font(8f, false), AutoSize = true, Location = new Point(20, 492) };
        var restart = new ModernButton { Text = "识别失败 · 强制重启", Style = ModernButton.Kind.Ghost, Location = new Point(16, 522), Width = 184, Height = 34 };
        restart.Click += delegate { owner.ForceRestart(); };
        var exit = new ModernButton { Text = "退出助手", Style = ModernButton.Kind.Ghost, Location = new Point(16, 564), Width = 184, Height = 34 };
        exit.Click += delegate { owner.ExitAssistant(); };
        side.Controls.Add(state); side.Controls.Add(ver); side.Controls.Add(restart); side.Controls.Add(exit);
    }

    Panel AddPage(string title, string subtitle) {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
        var t = new Label { Text = title, ForeColor = Ui.Text, BackColor = Ui.Bg, Font = Ui.Font(20f, true), AutoSize = true, Location = new Point(28, 22) };
        var s = new Label { Text = subtitle, ForeColor = Ui.Muted, BackColor = Ui.Bg, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(30, 58) };
        p.Controls.Add(t); p.Controls.Add(s);
        content.Controls.Add(p);
        return p;
    }

    void BuildOverview() {
        var p = AddPage("概览", "选择棋种后切回游戏；轮到你走时自动给出建议");
        pages[0] = p;

        var hero = new Card { Location = new Point(28, 92), Size = new Size(728, 142) };
        var hTitle = new Label { Text = "让每一步都有依据", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(17f, true), AutoSize = true, Location = new Point(24, 18) };
        heroStatus = new Label { Text = "等待游戏窗口", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9.5f, false), AutoSize = true, Location = new Point(24, 52) };
        sideLabel = new Label { Text = "执子方 · 自动", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(24, 82) };
        pauseBtn = new ModernButton { Text = "暂停提示", Style = ModernButton.Kind.Primary, Location = new Point(540, 86), Width = 160, Height = 40 };
        pauseBtn.Click += delegate { owner.TogglePause(); RefreshState(); };
        var cal = new ModernButton { Text = "校准棋盘", Style = ModernButton.Kind.Secondary, Location = new Point(400, 86), Width = 128, Height = 40 };
        cal.Click += delegate { owner.BeginCalibration(); Hide(); };
        hero.Controls.AddRange(new Control[] { hTitle, heroStatus, sideLabel, pauseBtn, cal });
        p.Controls.Add(hero);

        gameStat = new StatCard("当前棋种", "自动识别", "根据前台窗口自动切换");
        engineStat = new StatCard("AI 引擎", "内置搜索", "px0 / Pikafish");
        candStat = new StatCard("候选概率", "5 招", "访问次数 / 评分");
        gpuStat = new StatCard("显卡", "检测中", "本地 DirectML");
        int y = 250;
        gameStat.Location = new Point(28, y); gameStat.Size = new Size(172, 94);
        engineStat.Location = new Point(212, y); engineStat.Size = new Size(172, 94);
        candStat.Location = new Point(396, y); candStat.Size = new Size(172, 94);
        gpuStat.Location = new Point(580, y); gpuStat.Size = new Size(176, 94);
        p.Controls.AddRange(new Control[] { gameStat, engineStat, candStat, gpuStat });

        var recent = new Card { Location = new Point(28, 362), Size = new Size(728, 232) };
        var rTitle = new Label { Text = "最近分析", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(11.5f, true), AutoSize = true, Location = new Point(20, 16) };
        recent.Controls.Add(rTitle);
        for (int i = 0; i < rows.Length; i++) {
            rows[i] = new MoveRow { Location = new Point(20, 50 + i * 34), Width = 688 };
            recent.Controls.Add(rows[i]);
        }
        emptyMoves = new Label { Text = "切回游戏窗口，轮到你会自动分析并在这里显示候选概率。", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = false, Size = new Size(660, 40), Location = new Point(20, 112), TextAlign = ContentAlignment.MiddleCenter };
        recent.Controls.Add(emptyMoves);
        p.Controls.Add(recent);
        var note = new Label { Text = "首次分析会把网络载入 DirectML，约 5 秒；之后每步约 2 秒。", ForeColor = Ui.Muted, BackColor = Ui.Bg, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(30, 604) };
        p.Controls.Add(note);
    }

    void BuildGames() {
        var p = AddPage("棋种", "选择要辅助的游戏；也可以让助手根据窗口标题自动识别");
        pages[1] = p;
        autoCard = new GameCard("自动识别", "根据前台窗口标题自动选择棋种，适合频繁切换。") { Location = new Point(28, 92), Size = new Size(728, 66) };
        autoCard.Click += delegate { owner.SelectGame("自动识别"); RefreshState(); };
        p.Controls.Add(autoCard);
        string[][] info = {
            new[] { "中国象棋", "9×10 · 多层搜索、px0 GPU 分析与每招概率" },
            new[] { "五子棋", "13 / 15 / 19 路 · 成五与封堵" },
            new[] { "黑白棋", "8×8 · 合法落点与翻子方向" },
            new[] { "围棋", "9 / 13 / 19 路 · 气、提子与棋形" },
            new[] { "经典斗地主", "本地 OCR 手牌 · 阵营胜率模拟" }
        };
        int[] xs = { 28, 392, 28, 392, 28 };
        int[] ys = { 178, 178, 298, 298, 418 };
        for (int i = 0; i < info.Length; i++) {
            var card = new GameCard(info[i][0], info[i][1]) { Location = new Point(xs[i], ys[i]), Size = new Size(356, 110) };
            card.Click += delegate { owner.SelectGame(info[i][0]); RefreshState(); };
            games[i] = card;
            p.Controls.Add(card);
        }
        var tip = new Label { Text = "提示：手动校准会隐藏主页面，请在游戏窗口按 F8 指向左上和右下两个落点。", ForeColor = Ui.Muted, BackColor = Ui.Bg, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(30, 548) };
        p.Controls.Add(tip);
    }

    void BuildEngine() {
        var p = AddPage("AI 引擎", "默认自动检测 engine\\px0\\lc0.exe；没有外部引擎时使用内置搜索");
        pages[2] = p;
        var status = new Card { Location = new Point(28, 92), Size = new Size(728, 128) };
        var st = new Label { Text = "引擎状态", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(20, 16) };
        engineLine = new Label { Text = "内置搜索", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(13f, true), AutoSize = true, Location = new Point(20, 42) };
        gpuLine = new Label { Text = "CPU", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(20, 72) };
        engineWarn = new Label { Text = "", ForeColor = Ui.Danger, BackColor = Ui.Card, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(20, 96) };
        var reload = new ModernButton { Text = "重新加载外部引擎", Style = ModernButton.Kind.Secondary, Location = new Point(500, 30), Width = 200, Height = 36 };
        reload.Click += delegate { owner.ReloadEngine(); RefreshState(); };
        var folder = new ModernButton { Text = "打开引擎文件夹", Style = ModernButton.Kind.Ghost, Location = new Point(500, 72), Width = 200, Height = 36 };
        folder.Click += delegate { owner.OpenEngineFolder(); };
        status.Controls.AddRange(new Control[] { st, engineLine, gpuLine, engineWarn, reload, folder });
        p.Controls.Add(status);

        var cfg = new Card { Location = new Point(28, 238), Size = new Size(728, 196) };
        var s1 = new Label { Text = "思考时间", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(10f, true), AutoSize = true, Location = new Point(24, 20) };
        thinkValue = new Label { Text = "500 ms", ForeColor = Ui.Accent, BackColor = Ui.Card, Font = Ui.Font(10f, true), AutoSize = true, Location = new Point(396, 52) };
        thinkSlider = new Slider { Minimum = 200, Maximum = 5000, Value = 500, Location = new Point(24, 48), Width = 350 };
        thinkSlider.ValueChanged += delegate { thinkValue.Text = thinkSlider.Value + " ms"; };
        var s2 = new Label { Text = "候选数", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(10f, true), AutoSize = true, Location = new Point(500, 20) };
        multiStep = new Stepper { Minimum = 3, Maximum = 8, Value = 5, Location = new Point(500, 48), Width = 104 };
        var apply = new ModernButton { Text = "应用并重载引擎", Style = ModernButton.Kind.Primary, Location = new Point(24, 132), Width = 190, Height = 38 };
        apply.Click += delegate { owner.ApplyEngine(thinkSlider.Value, multiStep.Value); RefreshState(); };
        var hint = new Label { Text = "150 MB 网络首次载入约 5 秒；峰值显存约 5.5 GB。设置会写入 engine.ini；只读安装包内仅本次会话生效。", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(8.5f, false), AutoSize = false, Size = new Size(660, 40), Location = new Point(24, 92) };
        cfg.Controls.AddRange(new Control[] { s1, thinkSlider, thinkValue, s2, multiStep, apply, hint });
        p.Controls.Add(cfg);
    }

    void BuildCalibrate() {
        var p = AddPage("校准与残局", "标题不匹配或棋盘位置偏移时，用 F8 绑定两个落点");
        pages[3] = p;
        var card = new Card { Location = new Point(28, 92), Size = new Size(728, 250) };
        var t = new Label { Text = "手动校准", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(13f, true), AutoSize = true, Location = new Point(24, 18) };
        var step1 = new Label { Text = "1. 选择棋种，点击「开始校准」；主页面会隐藏。\n2. 切回游戏，把鼠标指向左上第一个落点按 F8，再指向右下最后一个落点按 F8。\n3. 重新打开主页面查看状态；调整窗口大小后需要重新校准。", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = false, Size = new Size(660, 78), Location = new Point(24, 52) };
        var cal = new ModernButton { Text = "开始校准（F8）", Style = ModernButton.Kind.Primary, Location = new Point(24, 150), Width = 180, Height = 40 };
        cal.Click += delegate { owner.BeginCalibration(); Hide(); };
        var reset = new ModernButton { Text = "重新识别棋盘与执子方", Style = ModernButton.Kind.Secondary, Location = new Point(216, 150), Width = 210, Height = 40 };
        reset.Click += delegate { owner.ResetBoard(); RefreshState(); };
        card.Controls.AddRange(new Control[] { t, step1, cal, reset });
        p.Controls.Add(card);

        var end = new Card { Location = new Point(28, 360), Size = new Size(728, 250) };
        var et = new Label { Text = "残局与行棋方", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(13f, true), AutoSize = true, Location = new Point(24, 18) };
        var ed = new Label { Text = "从指定残局或执白/执黑接入；也可以导入象棋 FEN，或按画面方向标注棋子。", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = false, Size = new Size(660, 36), Location = new Point(24, 52) };
        var fen = new ModernButton { Text = "导入象棋 FEN", Style = ModernButton.Kind.Secondary, Location = new Point(24, 120), Width = 170, Height = 40 };
        fen.Click += delegate { owner.ImportFen(); };
        var editor = new ModernButton { Text = "按屏幕标注残局", Style = ModernButton.Kind.Secondary, Location = new Point(206, 120), Width = 180, Height = 40 };
        editor.Click += delegate { owner.OpenEndgameEditor(); };
        var sideTip = new Label { Text = "无法判断走子方时，在这里指定；之后按棋盘变化自动跟随。", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(24, 168) };
        var red = new ModernButton { Text = "我执红 · 现在走", Style = ModernButton.Kind.Secondary, Location = new Point(24, 196), Width = 160, Height = 38 };
        red.Click += delegate { owner.StartPuzzleSide(1); };
        var black = new ModernButton { Text = "我执黑 · 现在走", Style = ModernButton.Kind.Secondary, Location = new Point(196, 196), Width = 160, Height = 38 };
        black.Click += delegate { owner.StartPuzzleSide(2); };
        var setup = new ModernButton { Text = "棋盘设置（大小/方向）", Style = ModernButton.Kind.Secondary, Location = new Point(380, 196), Width = 200, Height = 38 };
        setup.Click += delegate { owner.OpenVisualCalibration(); };
        end.Controls.Add(setup);
        var ocr = new Label { Text = "OCR 识谱：先 F8 校准，切回棋盘按 F9（默认下方为我方）", ForeColor = Ui.Accent2, BackColor = Ui.Card, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(24, 238) };
        end.Controls.Add(ocr);
        end.Controls.AddRange(new Control[] { et, ed, fen, editor, sideTip, red, black });
        p.Controls.Add(end);
    }

    void BuildAbout() {
        var p = AddPage("关于", "Board Hint · 本地运行，不上传棋局");
        pages[4] = p;
        var card = new Card { Location = new Point(28, 92), Size = new Size(728, 330) };
        var logo = new PictureBox { Location = new Point(24, 22), Size = new Size(56, 56), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Ui.Card };
        try { logo.Image = Icon.ToBitmap(); } catch { }
        var name = new Label { Text = "黑棋落点助手", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(16f, true), AutoSize = true, Location = new Point(96, 22) };
        aboutVersion = new Label { Text = "版本 " + Ui.Version + " · MIT License", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(98, 54) };
        var text = new Label {
            Text = "棋盘画面在本机内存中处理；AI 分析使用本机 CPU/GPU。\n"
                 + "GPU 引擎：px0（lc0 中国象棋分支，GPL-3.0）+ PXZero 网络（CC0）。\n"
                 + "ONNX Runtime（MIT）通过 DirectML 后端调用显卡；内置搜索为 CPU alpha-beta。\n"
                 + "参考：Pikafish、jev-xiangqi-lab、ChineseChess-AlphaZero。",
            ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = false,
            Size = new Size(640, 110), Location = new Point(24, 100)
        };
        var px0 = new LinkLabel { Text = "px0 开源仓库", ForeColor = Ui.Accent2, LinkColor = Ui.Accent2, ActiveLinkColor = Ui.Accent, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(24, 226) };
        px0.LinkClicked += delegate { OpenUrl("https://github.com/official-pikafish/px0"); };
        var pika = new LinkLabel { Text = "Pikafish", ForeColor = Ui.Accent2, LinkColor = Ui.Accent2, ActiveLinkColor = Ui.Accent, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(170, 226) };
        pika.LinkClicked += delegate { OpenUrl("https://github.com/official-pikafish/Pikafish"); };
        var third = new LinkLabel { Text = "第三方声明", ForeColor = Ui.Accent2, LinkColor = Ui.Accent2, ActiveLinkColor = Ui.Accent, BackColor = Ui.Card, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(260, 226) };
        third.LinkClicked += delegate { OpenUrl("https://github.com/official-pikafish/pxzero-networks"); };
        var close = new ModernButton { Text = "关闭主页面（回到托盘）", Style = ModernButton.Kind.Secondary, Location = new Point(24, 262), Width = 240, Height = 40 };
        close.Click += delegate { Close(); };
        card.Controls.AddRange(new Control[] { logo, name, aboutVersion, text, px0, pika, third, close });
        p.Controls.Add(card);
    }

    static void OpenUrl(string url) {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    internal void ShowPage(int index) {
        if (page == index) { RefreshState(); return; }
        page = index;
        for (int i = 0; i < pages.Length; i++) {
            if (pages[i] != null) pages[i].Visible = i == index;
            if (nav[i] != null) { nav[i].Selected = i == index; nav[i].Invalidate(); }
        }
        RefreshState();
    }

    public void RefreshState() {
        if (!Visible || IsDisposed) return;
        HomeSnapshot s;
        try { s = owner.Snapshot(); } catch { return; }
        heroStatus.Text = s.Calibrating ? "校准中 · 按 F8 指向两个落点" : s.Status;
        sideLabel.Text = "执子方 · " + s.Side + "   |   " + (s.Paused ? "提示已暂停" : "提示运行中");
        pauseBtn.Text = s.Paused ? "继续提示" : "暂停提示";
        gameStat.SetValue(s.Game, s.Game == "自动识别" ? "根据前台窗口自动切换" : "已锁定棋种");
        engineStat.SetValue(ShortEngine(s.Engine), s.EngineKind.Length > 0 ? s.EngineKind : (s.EngineEnabled ? "外部引擎" : "内置 CPU"));
        candStat.SetValue(s.MultiPv + " 招", s.Depth > 0 ? "深度 " + s.Depth : "等待分析");
        gpuStat.SetValue(s.EngineEnabled ? Ui.ShortGpu(s.Gpu) : "CPU 内置", s.EngineEnabled ? "ONNX DirectML" : "无外部引擎");
        engineLine.Text = s.Engine + (s.EngineKind.Length > 0 ? " · " + s.EngineKind : "");
        gpuLine.Text = s.EngineEnabled ? ("GPU：" + (s.Gpu.Length > 0 ? s.Gpu : "检测中") + " · 深度 " + s.Depth) : "GPU 未启用，使用内置搜索";
        engineWarn.Text = s.AnalysisError.Length > 0 ? s.AnalysisError : "";
        int think = Math.Max(thinkSlider.Minimum, Math.Min(thinkSlider.Maximum, s.ThinkMs));
        if (!thinkSlider.Dragging) { thinkSlider.Value = think; thinkValue.Text = think + " ms"; }
        multiStep.Value = Math.Max(multiStep.Minimum, Math.Min(multiStep.Maximum, s.MultiPv));
        for (int i = 0; i < rows.Length; i++) {
            bool has = i < s.Moves.Count;
            rows[i].Visible = has;
            if (has) rows[i].SetData(i + 1, s.Moves[i].Text, s.Moves[i].Prob, s.Moves[i].Cp);
        }
        emptyMoves.Visible = s.Moves.Count == 0;
        if (autoCard != null) { autoCard.Selected = s.Game == "自动识别"; autoCard.Invalidate(); }
        for (int i = 0; i < games.Length; i++) {
            if (games[i] != null) { games[i].Selected = games[i].Game == s.Game; games[i].Invalidate(); }
        }
        if (aboutVersion != null) aboutVersion.Text = "版本 " + Ui.Version + " · MIT License";
    }

    static string ShortEngine(string name) {
        if (string.IsNullOrEmpty(name)) return "内置搜索";
        int sp = name.IndexOf(" v", StringComparison.Ordinal);
        if (sp > 0) name = name.Substring(0, sp);
        return name;
    }

    public void NotifyHidden() {
        if (notified) return;
        notified = true;
        owner.NotifyHomeHidden();
    }

    public void CloseForExit() {
        exiting = true;
        try { Close(); } catch { }
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (!exiting) {
            e.Cancel = true;
            Hide();
            NotifyHidden();
        }
        base.OnFormClosing(e);
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        try { int pref = 2; DwmSetWindowAttribute(Handle, 33, ref pref, 4); } catch { }
        try { int dark = 1; DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch { }
    }

    protected override void Dispose(bool disposing) {
        if (disposing) { refresh.Stop(); refresh.Dispose(); }
        base.Dispose(disposing);
    }
}
