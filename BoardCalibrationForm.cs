using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Visual first-launch calibration & live ONNX recognition preview wizard.
// Replaces F8/F9 blind hotkeys: the user visually boxes the chessboard once,
// verifies the 9x10 grid and live piece preview, and saves the profile.
sealed class BoardCalibrationForm : Form {
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    sealed class TargetInfo {
        public IntPtr Handle;
        public string Title = "";
        public string ProcessName = "";
        public bool IsDesktop;
        public int Priority;
        public override string ToString() {
            if (IsDesktop) return Title;
            return string.IsNullOrEmpty(ProcessName) ? Title : Title + "  [" + ProcessName + "]";
        }
    }

    sealed class CalibrationCanvas : Control {
        public Bitmap SourceImage;
        public PointF[] Corners = new PointF[4]; // TL, TR, BL, BR in image coords
        public bool HasSelection;
        public bool ShowGrid = true;

        RectangleF drawRect;
        float imgScale = 1f;
        int dragCorner = -1;
        bool draggingNewBox;
        PointF boxAnchorImg;
        PointF cursorImg;
        bool cursorInside;

        public event EventHandler CornersChanged;
        public event EventHandler<RectangleF> BoxDragged;

        public CalibrationCanvas() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(9, 14, 18);
            Cursor = Cursors.Cross;
        }

        public void SetDefaultBox() {
            if (SourceImage == null) return;
            float w = SourceImage.Width, h = SourceImage.Height;
            float bw = Math.Min(w * 0.72f, h * 0.68f * 0.9f);
            float bh = bw * 9f / 8f;
            if (bh > h * 0.80f) { bh = h * 0.80f; bw = bh * 8f / 9f; }
            float x0 = (w - bw) * 0.5f, y0 = (h - bh) * 0.5f;
            Corners[0] = new PointF(x0, y0);
            Corners[1] = new PointF(x0 + bw, y0);
            Corners[2] = new PointF(x0, y0 + bh);
            Corners[3] = new PointF(x0 + bw, y0 + bh);
            HasSelection = true;
            Invalidate();
        }

        void UpdateLayoutRect() {
            if (SourceImage == null || SourceImage.Width <= 0 || SourceImage.Height <= 0) {
                drawRect = RectangleF.Empty;
                imgScale = 1f;
                return;
            }
            float pad = 12f;
            float availW = Math.Max(1f, Width - pad * 2);
            float availH = Math.Max(1f, Height - pad * 2);
            imgScale = Math.Min(availW / SourceImage.Width, availH / SourceImage.Height);
            float dw = SourceImage.Width * imgScale;
            float dh = SourceImage.Height * imgScale;
            drawRect = new RectangleF((Width - dw) * 0.5f, (Height - dh) * 0.5f, dw, dh);
        }

        PointF ImgToView(PointF p) {
            return new PointF(drawRect.X + p.X * imgScale, drawRect.Y + p.Y * imgScale);
        }

        PointF ViewToImg(Point p) {
            if (SourceImage == null || imgScale <= 0) return PointF.Empty;
            float x = (p.X - drawRect.X) / imgScale;
            float y = (p.Y - drawRect.Y) / imgScale;
            x = Math.Max(0f, Math.Min(SourceImage.Width - 1f, x));
            y = Math.Max(0f, Math.Min(SourceImage.Height - 1f, y));
            return new PointF(x, y);
        }

        int HitCorner(Point viewPt) {
            if (!HasSelection) return -1;
            int best = -1;
            double bestDist = 14.0;
            for (int i = 0; i < 4; i++) {
                PointF vp = ImgToView(Corners[i]);
                double d = Math.Sqrt((vp.X - viewPt.X) * (vp.X - viewPt.X) + (vp.Y - viewPt.Y) * (vp.Y - viewPt.Y));
                if (d <= bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            if (e.Button == MouseButtons.Left && SourceImage != null) {
                UpdateLayoutRect();
                int hit = HitCorner(e.Location);
                if (hit >= 0) {
                    dragCorner = hit;
                    cursorImg = Corners[hit];
                    cursorInside = true;
                    Invalidate();
                } else if (drawRect.Contains(e.Location)) {
                    draggingNewBox = true;
                    boxAnchorImg = ViewToImg(e.Location);
                    cursorImg = boxAnchorImg;
                    cursorInside = true;
                    Corners[0] = boxAnchorImg;
                    Corners[1] = boxAnchorImg;
                    Corners[2] = boxAnchorImg;
                    Corners[3] = boxAnchorImg;
                    HasSelection = true;
                    Invalidate();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            if (SourceImage != null) {
                UpdateLayoutRect();
                PointF imgPt = ViewToImg(e.Location);
                cursorImg = imgPt;
                cursorInside = drawRect.Contains(e.Location);
                if (dragCorner >= 0) {
                    Corners[dragCorner] = imgPt;
                    Invalidate();
                } else if (draggingNewBox) {
                    float x0 = Math.Min(boxAnchorImg.X, imgPt.X);
                    float y0 = Math.Min(boxAnchorImg.Y, imgPt.Y);
                    float x1 = Math.Max(boxAnchorImg.X, imgPt.X);
                    float y1 = Math.Max(boxAnchorImg.Y, imgPt.Y);
                    Corners[0] = new PointF(x0, y0);
                    Corners[1] = new PointF(x1, y0);
                    Corners[2] = new PointF(x0, y1);
                    Corners[3] = new PointF(x1, y1);
                    Invalidate();
                } else {
                    Cursor = HitCorner(e.Location) >= 0 ? Cursors.SizeAll : Cursors.Cross;
                }
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            if (e.Button == MouseButtons.Left) {
                if (dragCorner >= 0) {
                    dragCorner = -1;
                    Invalidate();
                    if (CornersChanged != null) CornersChanged(this, EventArgs.Empty);
                } else if (draggingNewBox) {
                    draggingNewBox = false;
                    float x0 = Math.Min(Corners[0].X, Corners[3].X);
                    float y0 = Math.Min(Corners[0].Y, Corners[3].Y);
                    float x1 = Math.Max(Corners[0].X, Corners[3].X);
                    float y1 = Math.Max(Corners[0].Y, Corners[3].Y);
                    if (x1 - x0 < 40 || y1 - y0 < 40) {
                        SetDefaultBox();
                        if (CornersChanged != null) CornersChanged(this, EventArgs.Empty);
                    } else {
                        var rect = new RectangleF(x0, y0, x1 - x0, y1 - y0);
                        if (BoxDragged != null) BoxDragged(this, rect);
                        else if (CornersChanged != null) CornersChanged(this, EventArgs.Empty);
                    }
                    Invalidate();
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(BackColor);
            UpdateLayoutRect();

            if (SourceImage == null) {
                TextRenderer.DrawText(g, "请选择目标窗口或点击「刷新截图」", Ui.Font(11f, false),
                    ClientRectangle, Ui.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            g.DrawImage(SourceImage, drawRect);

            if (!HasSelection) return;

            PointF tl = ImgToView(Corners[0]);
            PointF tr = ImgToView(Corners[1]);
            PointF bl = ImgToView(Corners[2]);
            PointF br = ImgToView(Corners[3]);

            // Dim outside quad slightly for clear visual focus.
            using (var region = new Region(drawRect))
            using (var quadPath = new GraphicsPath()) {
                quadPath.AddPolygon(new[] { tl, tr, br, bl });
                region.Exclude(quadPath);
                using (var dim = new SolidBrush(Color.FromArgb(115, 5, 10, 14))) {
                    g.FillRegion(dim, region);
                }
            }

            // Draw 9x10 perspective grid overlay.
            if (ShowGrid && !draggingNewBox) {
                using (var gridPen = new Pen(Color.FromArgb(175, 87, 224, 138), 1.2f)) {
                    for (int row = 0; row < 10; row++) {
                        float v = row / 9f;
                        PointF left = Lerp(tl, bl, v);
                        PointF right = Lerp(tr, br, v);
                        g.DrawLine(gridPen, left, right);
                    }
                    for (int col = 0; col < 9; col++) {
                        float u = col / 8f;
                        PointF top = Lerp(tl, tr, u);
                        PointF bot = Lerp(bl, br, u);
                        g.DrawLine(gridPen, top, bot);
                    }
                }
            }

            using (var borderPen = new Pen(Ui.Accent, 2f)) {
                g.DrawPolygon(borderPen, new[] { tl, tr, br, bl });
            }

            string[] labels = { "左上", "右上", "左下", "右下" };
            for (int i = 0; i < 4; i++) {
                PointF p = ImgToView(Corners[i]);
                bool active = i == dragCorner;
                float r = active ? 9f : 7f;
                using (var fill = new SolidBrush(active ? Color.FromArgb(255, 220, 90) : Ui.Accent))
                using (var edge = new Pen(Color.FromArgb(12, 24, 18), 2f)) {
                    g.FillEllipse(fill, p.X - r, p.Y - r, r * 2, r * 2);
                    g.DrawEllipse(edge, p.X - r, p.Y - r, r * 2, r * 2);
                }
                TextRenderer.DrawText(g, labels[i], Ui.Font(7.5f, true),
                    new Point((int)p.X + 10, (int)p.Y - 8), Color.White, Color.FromArgb(180, 10, 18, 24),
                    TextFormatFlags.NoPadding);
            }

            // Draw 2.5x magnifier loupe while dragging a corner handle.
            if (dragCorner >= 0 && cursorInside) {
                int loupeSize = 136;
                int lx = Width - loupeSize - 16;
                int ly = 16;
                if (ImgToView(Corners[dragCorner]).X > Width - loupeSize - 40 && ImgToView(Corners[dragCorner]).Y < loupeSize + 40) {
                    lx = 16;
                }
                float cropW = 54f;
                RectangleF srcRect = new RectangleF(cursorImg.X - cropW * 0.5f, cursorImg.Y - cropW * 0.5f, cropW, cropW);
                var dst = new Rectangle(lx, ly, loupeSize, loupeSize);
                g.SetClip(dst);
                g.Clear(Color.Black);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(SourceImage, dst, srcRect, GraphicsUnit.Pixel);
                g.ResetClip();
                using (var cross = new Pen(Color.FromArgb(220, 87, 224, 138), 1.5f)) {
                    float cx = lx + loupeSize * 0.5f, cy = ly + loupeSize * 0.5f;
                    g.DrawLine(cross, cx - 18, cy, cx + 18, cy);
                    g.DrawLine(cross, cx, cy - 18, cx, cy + 18);
                }
                using (var frame = new Pen(Ui.Accent, 2f)) g.DrawRectangle(frame, dst);
            }
        }

        static PointF Lerp(PointF a, PointF b, float t) {
            return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }
    }

    sealed class PreviewBoardControl : Control {
        public RecognitionResult Result;
        public Point SelectedCell = new Point(-1, -1);
        public event EventHandler<Point> CellClicked;

        static readonly string[] RedNames = { "", "帅", "仕", "相", "马", "车", "炮", "兵" };
        static readonly string[] BlackNames = { "", "将", "士", "象", "马", "车", "炮", "卒" };

        public PreviewBoardControl() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(16, 26, 34);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            if (e.Button == MouseButtons.Left && Result != null) {
                float padX = 20f, padY = 20f;
                float stepX = (Width - padX * 2) / 8f;
                float stepY = (Height - padY * 2) / 9f;
                int col = (int)Math.Round((e.X - padX) / stepX);
                int row = (int)Math.Round((e.Y - padY) / stepY);
                if (col >= 0 && col < 9 && row >= 0 && row < 10) {
                    SelectedCell = new Point(col, row);
                    Invalidate();
                    if (CellClicked != null) CellClicked(this, SelectedCell);
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            float padX = 22f, padY = 22f;
            float stepX = (Width - padX * 2) / 8f;
            float stepY = (Height - padY * 2) / 9f;

            // Board grid lines
            using (var pen = new Pen(Color.FromArgb(72, 95, 110), 1f)) {
                for (int r = 0; r < 10; r++) g.DrawLine(pen, padX, padY + r * stepY, padX + 8 * stepX, padY + r * stepY);
                for (int c = 0; c < 9; c++) {
                    if (c == 0 || c == 8) {
                        g.DrawLine(pen, padX + c * stepX, padY, padX + c * stepX, padY + 9 * stepY);
                    } else {
                        g.DrawLine(pen, padX + c * stepX, padY, padX + c * stepX, padY + 4 * stepY);
                        g.DrawLine(pen, padX + c * stepX, padY + 5 * stepY, padX + c * stepX, padY + 9 * stepY);
                    }
                }
                g.DrawLine(pen, padX + 3 * stepX, padY, padX + 5 * stepX, padY + 2 * stepY);
                g.DrawLine(pen, padX + 5 * stepX, padY, padX + 3 * stepX, padY + 2 * stepY);
                g.DrawLine(pen, padX + 3 * stepX, padY + 7 * stepY, padX + 5 * stepX, padY + 9 * stepY);
                g.DrawLine(pen, padX + 5 * stepX, padY + 7 * stepY, padX + 3 * stepX, padY + 9 * stepY);
            }

            if (Result == null) {
                TextRenderer.DrawText(g, "等待识别预览…", Ui.Font(10f, false), ClientRectangle, Ui.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            float radius = Math.Max(9f, Math.Min(stepX, stepY) * 0.42f);
            using (var pieceFont = new Font("Microsoft YaHei UI", Math.Max(8f, radius * 0.72f), FontStyle.Bold)) {
                for (int col = 0; col < 9; col++) {
                    for (int row = 0; row < 10; row++) {
                        float cx = padX + col * stepX;
                        float cy = padY + row * stepY;
                        int code = Result.RawBoard[col, row];
                        float conf = Result.CellConfidence[col, row];
                        bool low = code == RecognitionResult.UnknownCell || conf < RecognitionResult.DefaultMinCellConfidence;

                        if (low) {
                            using (var warnPen = new Pen(Color.FromArgb(245, 130, 65), 2f)) {
                                g.DrawRectangle(warnPen, cx - radius - 2, cy - radius - 2, (radius + 2) * 2, (radius + 2) * 2);
                            }
                        }
                        if (SelectedCell.X == col && SelectedCell.Y == row) {
                            using (var selPen = new Pen(Ui.Accent2, 2f)) {
                                g.DrawRectangle(selPen, cx - radius - 3, cy - radius - 3, (radius + 3) * 2, (radius + 3) * 2);
                            }
                        }

                        if (code == 0) continue;

                        if (code == RecognitionResult.UnknownCell) {
                            using (var bg = new SolidBrush(Color.FromArgb(140, 50, 30)))
                            using (var rim = new Pen(Color.FromArgb(245, 130, 65), 1.5f)) {
                                g.FillEllipse(bg, cx - radius, cy - radius, radius * 2, radius * 2);
                                g.DrawEllipse(rim, cx - radius, cy - radius, radius * 2, radius * 2);
                            }
                            TextRenderer.DrawText(g, "?", pieceFont,
                                new Rectangle((int)(cx - radius), (int)(cy - radius), (int)(radius * 2), (int)(radius * 2)),
                                Color.FromArgb(255, 220, 120),
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                            continue;
                        }

                        bool isRed = code > 0;
                        int abs = Math.Abs(code);
                        string label = abs >= 1 && abs <= 7 ? (isRed ? RedNames[abs] : BlackNames[abs]) : "?";
                        using (var disc = new SolidBrush(Color.FromArgb(240, 220, 182)))
                        using (var rim = new Pen(isRed ? Color.FromArgb(195, 55, 55) : Color.FromArgb(45, 55, 65), 1.8f)) {
                            g.FillEllipse(disc, cx - radius, cy - radius, radius * 2, radius * 2);
                            g.DrawEllipse(rim, cx - radius, cy - radius, radius * 2, radius * 2);
                        }
                        TextRenderer.DrawText(g, label, pieceFont,
                            new Rectangle((int)(cx - radius), (int)(cy - radius), (int)(radius * 2), (int)(radius * 2)),
                            isRed ? Color.FromArgb(185, 25, 25) : Color.FromArgb(20, 26, 32),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                }
            }
        }
    }

    readonly ComboBox windowBox, sideBox, turnBox;
    readonly CheckBox autoSnapCheck;
    readonly CalibrationCanvas canvas;
    readonly PreviewBoardControl preview;
    readonly Label confLabel, validLabel, cellInfoLabel, timingLabel;
    readonly ModernButton confirmBtn, autoCornerBtn;
    readonly System.Windows.Forms.Timer debounce = new System.Windows.Forms.Timer();

    Bitmap captured;
    TargetInfo currentTarget;
    RecognitionResult latestResult;
    int previewGen;
    int activeGen;

    public BoardProfile ResultProfile { get; private set; }
    public RecognitionResult InitialRecognition { get; private set; }

    public BoardCalibrationForm(BoardProfile existing = null, Bitmap seededImage = null) {
        Text = "Board Hint · 可视化框选与识别预览（仅需配置一次）";
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(980, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Ui.Bg;
        ForeColor = Ui.Text;
        TopMost = true;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var topBar = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Ui.Sidebar, Padding = new Padding(14, 12, 14, 10) };
        var lblWin = new Label { Text = "目标窗口", ForeColor = Ui.Muted, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(16, 22) };
        windowBox = new ComboBox {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(84, 18), Width = 340,
            BackColor = Ui.Card2, ForeColor = Ui.Text, Font = Ui.Font(9.5f, false)
        };
        var refreshBtn = new ModernButton { Text = "刷新截图", Style = ModernButton.Kind.Secondary, Location = new Point(436, 14), Width = 104, Height = 34 };
        autoCornerBtn = new ModernButton { Text = "自动定位四角", Style = ModernButton.Kind.Secondary, Location = new Point(550, 14), Width = 128, Height = 34 };
        autoSnapCheck = new CheckBox {
            Text = "框选后自动吸附四角", Checked = true,
            ForeColor = Ui.Text, BackColor = Ui.Sidebar, Font = Ui.Font(9f, false),
            AutoSize = true, Location = new Point(692, 21)
        };
        var tipTop = new Label {
            Text = "在左侧拖拽框选棋盘区域，或拖动绿色角点对齐外框交叉点",
            ForeColor = Ui.Accent, BackColor = Ui.Sidebar, Font = Ui.Font(9f, true),
            AutoSize = true, Location = new Point(850, 21)
        };
        topBar.Controls.AddRange(new Control[] { lblWin, windowBox, refreshBtn, autoCornerBtn, autoSnapCheck, tipTop });

        var rightPanel = new Panel { Dock = DockStyle.Right, Width = 390, BackColor = Ui.Sidebar, Padding = new Padding(16) };
        var prevTitle = new Label { Text = "实时识别预览（9×10）", ForeColor = Ui.Text, Font = Ui.Font(12f, true), AutoSize = true, Location = new Point(16, 14) };
        preview = new PreviewBoardControl { Location = new Point(16, 44), Size = new Size(358, 360) };
        cellInfoLabel = new Label { Text = "点击预览棋格可查看单格置信度", ForeColor = Ui.Muted, Font = Ui.Font(8.5f, false), AutoSize = false, Size = new Size(358, 20), Location = new Point(16, 408) };

        var metricCard = new Card { Location = new Point(16, 434), Size = new Size(358, 92), Fill = Ui.Card };
        confLabel = new Label { Text = "最低置信度：--   平均：--", ForeColor = Ui.Text, BackColor = Ui.Card, Font = Ui.Font(9.5f, true), AutoSize = false, Size = new Size(334, 22), Location = new Point(12, 10) };
        validLabel = new Label { Text = "正在等待框选棋盘…", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(8.5f, false), AutoSize = false, Size = new Size(334, 34), Location = new Point(12, 34) };
        timingLabel = new Label { Text = "ONNX Runtime C# 常驻推理", ForeColor = Ui.Muted, BackColor = Ui.Card, Font = Ui.Font(8f, false), AutoSize = false, Size = new Size(334, 18), Location = new Point(12, 68) };
        metricCard.Controls.AddRange(new Control[] { confLabel, validLabel, timingLabel });

        var lblSide = new Label { Text = "我方执子", ForeColor = Ui.Muted, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(16, 540) };
        sideBox = new ComboBox {
            DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(92, 536), Width = 282,
            BackColor = Ui.Card2, ForeColor = Ui.Text, Font = Ui.Font(9f, false)
        };
        sideBox.Items.AddRange(new object[] {
            "自动（棋盘下方为我方 · 推荐）",
            "固定我执红方",
            "固定我执黑方"
        });
        sideBox.SelectedIndex = existing != null ? Math.Max(0, Math.Min(2, existing.SideMode)) : 0;

        var lblTurn = new Label { Text = "当前轮到", ForeColor = Ui.Muted, Font = Ui.Font(9f, false), AutoSize = true, Location = new Point(16, 576) };
        turnBox = new ComboBox {
            DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(92, 572), Width = 282,
            BackColor = Ui.Card2, ForeColor = Ui.Text, Font = Ui.Font(9f, false)
        };
        turnBox.Items.AddRange(new object[] {
            "自动跟踪（开局红先 / 随走子切换）",
            "现在轮到红方走",
            "现在轮到黑方走"
        });
        turnBox.SelectedIndex = existing != null ? Math.Max(0, Math.Min(2, existing.InitialTurn)) : 0;

        confirmBtn = new ModernButton { Text = "保存并开启全自动提示", Style = ModernButton.Kind.Primary, Location = new Point(16, 620), Width = 248, Height = 42, Enabled = false };
        var cancelBtn = new ModernButton { Text = "取消", Style = ModernButton.Kind.Ghost, Location = new Point(274, 620), Width = 100, Height = 42 };
        rightPanel.Controls.AddRange(new Control[] { prevTitle, preview, cellInfoLabel, metricCard, lblSide, sideBox, lblTurn, turnBox, confirmBtn, cancelBtn });

        canvas = new CalibrationCanvas { Dock = DockStyle.Fill };
        Controls.Add(canvas);
        Controls.Add(rightPanel);
        Controls.Add(topBar);

        debounce.Interval = 90;
        debounce.Tick += delegate {
            debounce.Stop();
            TriggerPreviewAsync();
        };

        canvas.CornersChanged += delegate { SchedulePreview(); };
        canvas.BoxDragged += delegate(object s, RectangleF rect) {
            if (autoSnapCheck.Checked && ChessRecognizer.Instance.HasPoseModel && captured != null) {
                TrySnapCornersInBox(rect);
            }
            SchedulePreview();
        };
        preview.CellClicked += delegate(object s, Point cell) {
            if (latestResult == null) return;
            int code = latestResult.RawBoard[cell.X, cell.Y];
            float conf = latestResult.CellConfidence[cell.X, cell.Y];
            string piece = DescribeCell(code);
            cellInfoLabel.Text = string.Format("第 {0} 列第 {1} 行：{2} · 置信度 {3:P1}", cell.X + 1, cell.Y + 1, piece, conf);
            cellInfoLabel.ForeColor = conf < RecognitionResult.DefaultMinCellConfidence || code == RecognitionResult.UnknownCell ? Color.FromArgb(245, 160, 80) : Ui.Accent2;
        };

        refreshBtn.Click += delegate { CaptureSelectedTarget(existing); };
        autoCornerBtn.Click += delegate {
            if (captured == null) return;
            RectangleF? roi = null;
            if (canvas.HasSelection) {
                float x0 = Math.Min(canvas.Corners[0].X, canvas.Corners[2].X);
                float y0 = Math.Min(canvas.Corners[0].Y, canvas.Corners[1].Y);
                float x1 = Math.Max(canvas.Corners[1].X, canvas.Corners[3].X);
                float y1 = Math.Max(canvas.Corners[2].Y, canvas.Corners[3].Y);
                if (x1 - x0 >= 80 && y1 - y0 >= 80) roi = new RectangleF(x0, y0, x1 - x0, y1 - y0);
            }
            TrySnapCornersInBox(roi);
            SchedulePreview();
        };
        windowBox.SelectedIndexChanged += delegate {
            if (seededImage == null) CaptureSelectedTarget(existing);
        };
        confirmBtn.Click += delegate { SaveAndAccept(); };
        cancelBtn.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

        Shown += delegate {
            ChessRecognizer.Instance.Warmup();
            if (seededImage != null) {
                captured = (Bitmap)seededImage.Clone();
                canvas.SourceImage = captured;
                if (existing != null && existing.IsValid && existing.ClientW == captured.Width && existing.ClientH == captured.Height) {
                    canvas.Corners[0] = existing.TopLeft;
                    canvas.Corners[1] = existing.TopRight;
                    canvas.Corners[2] = existing.BottomLeft;
                    canvas.Corners[3] = existing.BottomRight;
                    canvas.HasSelection = true;
                } else {
                    TrySnapCornersInBox(null);
                }
                SchedulePreview();
            } else {
                PopulateWindows(existing);
                CaptureSelectedTarget(existing);
            }
        };
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        // Exclude this wizard from CopyFromScreen so capturing the underlying game window never captures the wizard itself.
        try { Native.SetWindowDisplayAffinity(Handle, 0x11); } catch { }
    }

    void PopulateWindows(BoardProfile existing) {
        var list = new List<TargetInfo>();
        IntPtr self = Handle;
        EnumWindows(delegate(IntPtr h, IntPtr lp) {
            if (h == self || !IsWindowVisible(h) || IsIconic(h)) return true;
            foreach (Form f in Application.OpenForms) {
                if (f.IsHandleCreated && f.Handle == h) return true;
            }
            Native.RectangleEdges r;
            if (!Native.GetClientRect(h, out r) || r.right < 240 || r.bottom < 240) return true;
            var sb = new StringBuilder(256);
            Native.GetWindowText(h, sb, sb.Capacity);
            string title = sb.ToString().Trim();
            if (title.Length == 0) return true;
            string procName = "";
            try {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                using (var p = Process.GetProcessById((int)pid)) procName = p.ProcessName;
            } catch { }

            string low = (title + " " + procName).ToLowerInvariant();
            int prio = 0;
            if (existing != null && !string.IsNullOrEmpty(existing.WindowTitle) && title == existing.WindowTitle) prio = 100;
            else if (low.Contains("jj") && low.Contains("象棋")) prio = 90;
            else if (low.Contains("象棋") || low.Contains("xiangqi")) prio = 80;
            else if (low.Contains("棋")) prio = 40;
            list.Add(new TargetInfo { Handle = h, Title = title, ProcessName = procName, Priority = prio });
            return true;
        }, IntPtr.Zero);

        list.Sort(delegate(TargetInfo a, TargetInfo b) {
            int p = b.Priority.CompareTo(a.Priority);
            return p != 0 ? p : string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
        });
        list.Add(new TargetInfo {
            Title = "整个主屏幕（固定屏幕区域框选）",
            IsDesktop = true,
            Priority = -1
        });

        windowBox.BeginUpdate();
        windowBox.Items.Clear();
        foreach (var item in list) windowBox.Items.Add(item);
        if (windowBox.Items.Count > 0) windowBox.SelectedIndex = 0;
        windowBox.EndUpdate();
    }

    void CaptureSelectedTarget(BoardProfile existing) {
        var target = windowBox.SelectedItem as TargetInfo;
        if (target == null) return;
        currentTarget = target;
        Bitmap next = null;
        try {
            if (target.IsDesktop) {
                var bounds = Screen.PrimaryScreen.Bounds;
                next = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
                using (var g = Graphics.FromImage(next)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            } else if (Native.IsWindow(target.Handle)) {
                Native.RectangleEdges r;
                if (Native.GetClientRect(target.Handle, out r) && r.right >= 200 && r.bottom >= 200) {
                    Point origin = Point.Empty;
                    Native.ClientToScreen(target.Handle, ref origin);
                    next = new Bitmap(r.right, r.bottom, PixelFormat.Format32bppRgb);
                    using (var g = Graphics.FromImage(next)) g.CopyFromScreen(origin, Point.Empty, new Size(r.right, r.bottom));
                }
            }
        } catch {
            if (next != null) { next.Dispose(); next = null; }
        }
        if (next == null) return;

        if (captured != null) captured.Dispose();
        captured = next;
        canvas.SourceImage = captured;

        if (existing != null && existing.IsValid && existing.WindowTitle == target.Title && !existing.IsDesktopRegion) {
            PointF tl, tr, bl, br;
            existing.GetScaledCorners(captured.Width, captured.Height, out tl, out tr, out bl, out br);
            canvas.Corners[0] = tl;
            canvas.Corners[1] = tr;
            canvas.Corners[2] = bl;
            canvas.Corners[3] = br;
            canvas.HasSelection = true;
        } else {
            TrySnapCornersInBox(null);
        }
        canvas.Invalidate();
        SchedulePreview();
    }

    void TrySnapCornersInBox(RectangleF? roi) {
        if (captured == null) return;
        if (ChessRecognizer.Instance.HasPoseModel) {
            var corners = ChessRecognizer.Instance.DetectCorners(captured, roi);
            if (corners != null && corners.MinPoseScore >= 0.12f) {
                double step = ChessRecognizer.ApproxCellStep(corners.TopLeft, corners.TopRight, corners.BottomLeft, corners.BottomRight);
                if (step >= 16.0 && step <= Math.Min(captured.Width, captured.Height) * 0.2) {
                    canvas.Corners[0] = corners.TopLeft;
                    canvas.Corners[1] = corners.TopRight;
                    canvas.Corners[2] = corners.BottomLeft;
                    canvas.Corners[3] = corners.BottomRight;
                    canvas.HasSelection = true;
                    canvas.Invalidate();
                    return;
                }
            }
        }
        if (roi.HasValue) {
            RectangleF r = roi.Value;
            canvas.Corners[0] = new PointF(r.Left, r.Top);
            canvas.Corners[1] = new PointF(r.Right, r.Top);
            canvas.Corners[2] = new PointF(r.Left, r.Bottom);
            canvas.Corners[3] = new PointF(r.Right, r.Bottom);
            canvas.HasSelection = true;
        } else {
            canvas.SetDefaultBox();
        }
        canvas.Invalidate();
    }

    void SchedulePreview() {
        debounce.Stop();
        debounce.Start();
    }

    void TriggerPreviewAsync() {
        if (captured == null || !canvas.HasSelection) return;
        Bitmap snap;
        try { snap = (Bitmap)captured.Clone(); } catch { return; }
        PointF tl = canvas.Corners[0], tr = canvas.Corners[1], bl = canvas.Corners[2], br = canvas.Corners[3];
        int gen = Interlocked.Increment(ref previewGen);
        activeGen = gen;

        var worker = new Thread(delegate() {
            RecognitionResult res = null;
            try {
                res = ChessRecognizer.Instance.Recognize(snap, tl, tr, bl, br, false);
            } catch (Exception ex) {
                res = new RecognitionResult { FailureReason = ex.Message };
            } finally {
                snap.Dispose();
            }
            try {
                if (!IsDisposed && IsHandleCreated) {
                    BeginInvoke((Action)delegate { ApplyPreview(gen, res); });
                } else if (res != null) {
                    res.Dispose();
                }
            } catch {
                if (res != null) res.Dispose();
            }
        });
        worker.IsBackground = true;
        worker.Name = "calib-preview";
        worker.Start();
    }

    void ApplyPreview(int gen, RecognitionResult res) {
        if (IsDisposed || gen != activeGen) {
            if (res != null) res.Dispose();
            return;
        }
        if (latestResult != null) latestResult.Dispose();
        latestResult = res;
        preview.Result = res;
        preview.Invalidate();

        if (res == null) {
            confirmBtn.Enabled = false;
            return;
        }
        confLabel.Text = string.Format("最低置信度：{0:P1}   平均：{1:P1}", res.MinConfidence, res.MeanConfidence);
        confLabel.ForeColor = res.IsHighConfidence ? Ui.Accent : Color.FromArgb(245, 130, 65);
        timingLabel.Text = string.Format("ONNX C# 常驻推理 · 本帧耗时 {0} ms", res.ElapsedMs);

        if (res.IsReliable) {
            string bottomSide = res.RedAtTop ? "黑方" : "红方";
            validLabel.Text = "✓ 识别可靠，棋盘合法（下方为" + bottomSide + "）。可保存开启全自动提示。";
            validLabel.ForeColor = Ui.Accent;
            confirmBtn.Enabled = true;
        } else {
            validLabel.Text = "✕ " + (string.IsNullOrEmpty(res.FailureReason) ? "识别未通过校验，请重新框选或微调四角" : res.FailureReason);
            validLabel.ForeColor = Ui.Danger;
            confirmBtn.Enabled = false;
        }
    }

    void SaveAndAccept() {
        if (latestResult == null || !latestResult.IsReliable || captured == null) return;
        var p = new BoardProfile {
            Version = 2,
            Game = "中国象棋",
            Cells = 9,
            Rows = 10,
            SideMode = sideBox.SelectedIndex,
            InitialTurn = turnBox.SelectedIndex,
            WindowTitle = currentTarget != null ? currentTarget.Title : "",
            ProcessName = currentTarget != null ? currentTarget.ProcessName : "",
            IsDesktopRegion = currentTarget != null && currentTarget.IsDesktop,
            ClientW = captured.Width,
            ClientH = captured.Height,
            TopLeft = canvas.Corners[0],
            TopRight = canvas.Corners[1],
            BottomLeft = canvas.Corners[2],
            BottomRight = canvas.Corners[3]
        };
        p.Save();
        ResultProfile = p;
        InitialRecognition = latestResult;
        latestResult = null; // Ownership transferred
        DialogResult = DialogResult.OK;
        Close();
    }

    static string DescribeCell(int code) {
        if (code == 0) return "空位";
        if (code == RecognitionResult.UnknownCell) return "不确定 / 遮挡 (?)";
        string[] names = { "", "帅", "仕", "相", "马", "车", "炮", "兵", "将", "士", "象", "马", "车", "炮", "卒" };
        int abs = Math.Abs(code);
        return (code > 0 ? "红" : "黑") + (code > 0 ? names[abs] : names[7 + abs]);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            debounce.Stop();
            debounce.Dispose();
            if (captured != null) { captured.Dispose(); captured = null; }
            if (latestResult != null) { latestResult.Dispose(); latestResult = null; }
        }
        base.Dispose(disposing);
    }
}
