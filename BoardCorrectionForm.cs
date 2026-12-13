using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

// Modal / non-blocking-safe correction dialog shown when live ONNX recognition
// hits low confidence, occlusion, or an impossible board state.
// Hints remain hidden until the user fixes the board, retries, or recalibrates.
sealed class BoardCorrectionForm : Form {
    public enum CorrectionAction {
        Pause,
        ApplyFix,
        RetryCapture,
        Recalibrate
    }

    sealed class WarpedView : Control {
        public Bitmap Image;
        public List<Point> Highlights = new List<Point>();

        public WarpedView() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(12, 18, 24);
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (Image == null) return;
            g.DrawImage(Image, new Rectangle(0, 0, Width, Height));
            float sx = Width / 400f;
            float sy = Height / 450f;
            using (var pen = new Pen(Color.FromArgb(255, 110, 65), 2.5f)) {
                foreach (var pt in Highlights) {
                    float cx = (25f + pt.X * (350f / 8f)) * sx;
                    float cy = (25f + pt.Y * (400f / 9f)) * sy;
                    float r = 19f * Math.Min(sx, sy);
                    g.DrawRectangle(pen, cx - r, cy - r, r * 2, r * 2);
                }
            }
        }
    }

    readonly int[,] editedRaw = new int[9, 10];
    readonly float[,] confs;
    readonly Button[,] buttons = new Button[9, 10];
    readonly ComboBox brushBox, sideBox, turnBox;
    readonly WarpedView warpedView;
    Bitmap previewBmp;

    static readonly string[] PieceNames = {
        "空", "帅", "仕", "相", "马", "车", "炮", "兵",
        "将", "士", "象", "马", "车", "炮", "卒"
    };

    public CorrectionAction Action { get; private set; }
    public int[,] CorrectedCanonical { get; private set; }
    public bool CorrectedRedAtTop { get; private set; }
    public int CorrectedMySide { get; private set; }
    public int CorrectedTurn { get; private set; }

    public BoardCorrectionForm(RecognitionResult res, int currentMySide, int currentTurn) {
        Action = CorrectionAction.Pause;
        Text = "识别置信度过低 · 已暂停提示，请核对修正";
        ClientSize = new Size(920, 580);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        BackColor = Ui.Bg;
        ForeColor = Ui.Text;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        confs = (float[,])res.CellConfidence.Clone();
        for (int x = 0; x < 9; x++) {
            for (int y = 0; y < 10; y++) {
                editedRaw[x, y] = res.RawBoard[x, y];
            }
        }
        if (res.WarpedPreview != null) previewBmp = (Bitmap)res.WarpedPreview.Clone();

        var banner = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.FromArgb(52, 24, 24) };
        var warnLbl = new Label {
            Text = "⚠ 已停止出提示：" + (string.IsNullOrEmpty(res.FailureReason) ? "识别不确定" : res.FailureReason)
                 + string.Format("（最低 {0:P1}，平均 {1:P1}）", res.MinConfidence, res.MeanConfidence),
            ForeColor = Color.FromArgb(255, 200, 175),
            BackColor = Color.FromArgb(52, 24, 24),
            Font = Ui.Font(9.5f, true),
            AutoSize = false,
            Size = new Size(892, 40),
            Location = new Point(14, 7),
            TextAlign = ContentAlignment.MiddleLeft
        };
        banner.Controls.Add(warnLbl);
        Controls.Add(banner);

        var lblImg = new Label { Text = "实拍透视截图（橙框为低置信度格）", ForeColor = Ui.Muted, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(18, 66) };
        warpedView = new WarpedView {
            Location = new Point(18, 88),
            Size = new Size(340, 382),
            Image = previewBmp,
            Highlights = new List<Point>(res.LowConfidenceCells)
        };
        Controls.Add(lblImg);
        Controls.Add(warpedView);

        var lblGrid = new Label { Text = "识别结果修正（点击格子应用左侧选中的棋子）", ForeColor = Ui.Muted, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(376, 66) };
        Controls.Add(lblGrid);

        for (int y = 0; y < 10; y++) {
            for (int x = 0; x < 9; x++) {
                int cx = x, cy = y;
                var btn = new Button {
                    Left = 376 + x * 37,
                    Top = 88 + y * 37 + (y >= 5 ? 10 : 0),
                    Width = 36,
                    Height = 36,
                    FlatStyle = FlatStyle.Flat,
                    Font = Ui.Font(10f, true),
                    TabStop = false
                };
                btn.Click += delegate {
                    int idx = brushBox.SelectedIndex;
                    editedRaw[cx, cy] = idx <= 7 ? idx : 7 - idx;
                    confs[cx, cy] = 1.0f;
                    PaintCell(cx, cy);
                };
                buttons[x, y] = btn;
                Controls.Add(btn);
                PaintCell(x, y);
            }
        }

        int sideX = 724;
        var lblBrush = new Label { Text = "放置棋子（画笔）", ForeColor = Ui.Muted, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(sideX, 88) };
        brushBox = new ComboBox {
            DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(sideX, 110), Width = 178,
            BackColor = Ui.Card2, ForeColor = Ui.Text, Font = Ui.Font(9.5f, false)
        };
        brushBox.Items.Add("清空该位置");
        for (int i = 1; i < PieceNames.Length; i++) brushBox.Items.Add((i <= 7 ? "红" : "黑") + PieceNames[i]);
        brushBox.SelectedIndex = 0;

        var lblMySide = new Label { Text = "我方执子", ForeColor = Ui.Muted, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(sideX, 152) };
        sideBox = new ComboBox {
            DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(sideX, 174), Width = 178,
            BackColor = Ui.Card2, ForeColor = Ui.Text, Font = Ui.Font(9.5f, false)
        };
        sideBox.Items.AddRange(new object[] { "红方", "黑方" });
        sideBox.SelectedIndex = currentMySide == -1 ? 1 : 0;

        var lblTurn = new Label { Text = "当前轮到谁走", ForeColor = Ui.Muted, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(sideX, 216) };
        turnBox = new ComboBox {
            DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(sideX, 238), Width = 178,
            BackColor = Ui.Card2, ForeColor = Ui.Text, Font = Ui.Font(9.5f, false)
        };
        turnBox.Items.AddRange(new object[] { "红方走", "黑方走" });
        turnBox.SelectedIndex = currentTurn == -1 ? 1 : 0;

        var applyBtn = new ModernButton { Text = "应用修正并继续", Style = ModernButton.Kind.Primary, Location = new Point(sideX, 294), Width = 178, Height = 38 };
        var retryBtn = new ModernButton { Text = "重新抓图识别", Style = ModernButton.Kind.Secondary, Location = new Point(sideX, 342), Width = 178, Height = 36 };
        var recalBtn = new ModernButton { Text = "重新框选棋盘", Style = ModernButton.Kind.Secondary, Location = new Point(sideX, 388), Width = 178, Height = 36 };
        var pauseBtn = new ModernButton { Text = "暂停自动识别", Style = ModernButton.Kind.Ghost, Location = new Point(sideX, 434), Width = 178, Height = 36 };

        applyBtn.Click += delegate { TryApplyFix(); };
        retryBtn.Click += delegate { Action = CorrectionAction.RetryCapture; DialogResult = DialogResult.Retry; Close(); };
        recalBtn.Click += delegate { Action = CorrectionAction.Recalibrate; DialogResult = DialogResult.Abort; Close(); };
        pauseBtn.Click += delegate { Action = CorrectionAction.Pause; DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[] { lblBrush, brushBox, lblMySide, sideBox, lblTurn, turnBox, applyBtn, retryBtn, recalBtn, pauseBtn });

        var foot = new Label {
            Text = "安全保障：在完成修正或重新识别通过合法性校验前，助手不会显示任何落点提示。",
            ForeColor = Ui.Muted, Font = Ui.Font(8.5f, false), AutoSize = true, Location = new Point(18, 536)
        };
        Controls.Add(foot);
    }

    void PaintCell(int x, int y) {
        int v = editedRaw[x, y];
        float c = confs[x, y];
        var cell = buttons[x, y];
        bool low = v == RecognitionResult.UnknownCell || c < RecognitionResult.DefaultMinCellConfidence;

        cell.BackColor = low ? Color.FromArgb(72, 34, 24) : Color.FromArgb(228, 206, 166);
        cell.FlatAppearance.BorderSize = low ? 2 : 1;
        cell.FlatAppearance.BorderColor = low ? Color.FromArgb(245, 130, 65) : Color.FromArgb(120, 100, 75);

        if (v == RecognitionResult.UnknownCell) {
            cell.Text = "?";
            cell.ForeColor = Color.FromArgb(255, 220, 120);
        } else if (v == 0) {
            cell.Text = "";
            cell.ForeColor = Color.Black;
        } else {
            int abs = Math.Abs(v);
            cell.Text = v > 0 ? PieceNames[abs] : PieceNames[7 + abs];
            cell.ForeColor = v > 0 ? Color.FromArgb(185, 20, 20) : Color.FromArgb(15, 20, 25);
        }
    }

    void TryApplyFix() {
        int[,] canonical;
        bool redTop;
        string reason;
        if (!ChessRecognizer.ValidateRawBoard(editedRaw, out canonical, out redTop, out reason)) {
            MessageBox.Show(this, "棋盘局面仍不合法：" + reason, "无法应用", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        int mySide = sideBox.SelectedIndex == 1 ? -1 : 1;
        int turn = turnBox.SelectedIndex == 1 ? -1 : 1;
        if (!ChessRecognizer.ValidateTurnConsistency(canonical, turn, out reason)) {
            MessageBox.Show(this, reason, "无法应用", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        CorrectedCanonical = canonical;
        CorrectedRedAtTop = redTop;
        CorrectedMySide = mySide;
        CorrectedTurn = turn;
        Action = CorrectionAction.ApplyFix;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing) {
        if (disposing && previewBmp != null) {
            previewBmp.Dispose();
            previewBmp = null;
        }
        base.Dispose(disposing);
    }
}
