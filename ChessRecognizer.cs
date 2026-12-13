using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

sealed class BoardCorners {
    public PointF TopLeft;
    public PointF TopRight;
    public PointF BottomLeft;
    public PointF BottomRight;
    public float MinPoseScore;
    public float[] Scores = new float[4];
    public long ElapsedMs;
}

sealed class RecognitionResult : IDisposable {
    public const int UnknownCell = 99;
    public const float DefaultMinCellConfidence = 0.72f;
    public const float DefaultMeanConfidence = 0.80f;

    public int[,] RawBoard = new int[9, 10];
    public int[,] CanonicalBoard = new int[9, 10];
    public float[,] CellConfidence = new float[9, 10];
    public char[,] CellChars = new char[9, 10];
    public bool RedAtTop;
    public float MinConfidence;
    public float MeanConfidence;
    public int OccludedCount;
    public List<Point> LowConfidenceCells = new List<Point>();
    public bool IsHighConfidence;
    public bool IsStructurallyValid;
    public bool IsReliable { get { return IsHighConfidence && IsStructurallyValid; } }
    public string FailureReason = "";
    public long ElapsedMs;
    public Bitmap WarpedPreview;

    public void Dispose() {
        if (WarpedPreview != null) {
            WarpedPreview.Dispose();
            WarpedPreview = null;
        }
    }
}

sealed class ChessRecognizer : IDisposable {
    const int LayoutInputW = 280;
    const int LayoutInputH = 315;
    const int PoseInputSize = 256;
    const float PosePadding = 1.25f;

    static readonly float[] Mean = { 123.675f, 116.28f, 103.53f };
    static readonly float[] Std = { 58.395f, 57.12f, 57.375f };
    static readonly int[] ClassCodes = { 0, RecognitionResult.UnknownCell, 1, 2, 3, 4, 5, 6, 7, -1, -2, -3, -4, -5, -6, -7 };
    static readonly char[] ClassChars = { '.', 'x', 'K', 'A', 'B', 'N', 'R', 'C', 'P', 'k', 'a', 'b', 'n', 'r', 'c', 'p' };

    static readonly object singletonLock = new object();
    static ChessRecognizer instance;

    public static ChessRecognizer Instance {
        get {
            if (instance != null) return instance;
            lock (singletonLock) {
                if (instance == null) instance = new ChessRecognizer();
                return instance;
            }
        }
    }

    public static void Shutdown() {
        lock (singletonLock) {
            if (instance != null) {
                instance.Dispose();
                instance = null;
            }
        }
    }

    readonly object inferLock = new object();
    OnnxSession poseSession;
    OnnxSession layoutSession;
    readonly float[] layoutTensor = new float[3 * LayoutInputH * LayoutInputW];
    readonly float[] poseTensor = new float[3 * PoseInputSize * PoseInputSize];
    byte[] pixelScratch = new byte[0];
    string loadError = "";
    bool initialized;

    public bool IsReady {
        get {
            EnsureLoaded();
            return layoutSession != null;
        }
    }

    public bool HasPoseModel {
        get {
            EnsureLoaded();
            return poseSession != null;
        }
    }

    public string LoadError { get { return loadError; } }

    public void Warmup() {
        EnsureLoaded();
    }

    void EnsureLoaded() {
        if (initialized) return;
        lock (inferLock) {
            if (initialized) return;
            try {
                string layoutPath = OnnxSession.FindBundledFile(
                    Path.Combine("models", "layout.onnx"),
                    "layout.onnx",
                    Path.Combine("engine", "cchess-ocr", "models", "layout.onnx"));
                string posePath = OnnxSession.FindBundledFile(
                    Path.Combine("models", "pose.onnx"),
                    "pose.onnx",
                    Path.Combine("engine", "cchess-ocr", "models", "pose.onnx"));

                if (layoutPath == null) {
                    loadError = "未找到识别模型 models\\layout.onnx";
                    initialized = true;
                    return;
                }
                int threads = Math.Max(2, Math.Min(4, Environment.ProcessorCount));
                layoutSession = new OnnxSession(layoutPath, threads);
                if (posePath != null) {
                    poseSession = new OnnxSession(posePath, threads);
                }
                loadError = "";
            } catch (Exception ex) {
                loadError = ex.Message;
                if (layoutSession != null) { try { layoutSession.Dispose(); } catch { } layoutSession = null; }
                if (poseSession != null) { try { poseSession.Dispose(); } catch { } poseSession = null; }
            } finally {
                initialized = true;
            }
        }
    }

    byte[] CopyBitmapBgr(Bitmap bmp, out int w, out int h, out int stride) {
        w = bmp.Width;
        h = bmp.Height;
        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try {
            stride = data.Stride;
            int total = stride * h;
            if (pixelScratch.Length < total) pixelScratch = new byte[total];
            Marshal.Copy(data.Scan0, pixelScratch, 0, total);
            return pixelScratch;
        } finally {
            bmp.UnlockBits(data);
        }
    }

    static void SampleBilinearRgb(byte[] bgra, int w, int h, int stride, float sx, float sy, out float r, out float g, out float b) {
        if (sx < 0 || sy < 0 || sx >= w - 1 || sy >= h - 1) {
            if (sx < -0.5f || sy < -0.5f || sx > w - 0.5f || sy > h - 0.5f) {
                r = g = b = 0f;
                return;
            }
            int cx = Math.Max(0, Math.Min(w - 1, (int)Math.Round(sx)));
            int cy = Math.Max(0, Math.Min(h - 1, (int)Math.Round(sy)));
            int idx = cy * stride + cx * 4;
            b = bgra[idx];
            g = bgra[idx + 1];
            r = bgra[idx + 2];
            return;
        }

        int x0 = (int)sx;
        int y0 = (int)sy;
        float fx = sx - x0;
        float fy = sy - y0;
        float w00 = (1f - fx) * (1f - fy);
        float w10 = fx * (1f - fy);
        float w01 = (1f - fx) * fy;
        float w11 = fx * fy;

        int i00 = y0 * stride + x0 * 4;
        int i10 = i00 + 4;
        int i01 = i00 + stride;
        int i11 = i01 + 4;

        b = bgra[i00] * w00 + bgra[i10] * w10 + bgra[i01] * w01 + bgra[i11] * w11;
        g = bgra[i00 + 1] * w00 + bgra[i10 + 1] * w10 + bgra[i01 + 1] * w01 + bgra[i11 + 1] * w11;
        r = bgra[i00 + 2] * w00 + bgra[i10 + 2] * w10 + bgra[i01 + 2] * w01 + bgra[i11 + 2] * w11;
    }

    // Solves 3x3 homography mapping dst points -> src points (h22 = 1).
    static double[] SolveHomography(PointF[] dst, PointF[] src) {
        double[,] a = new double[8, 9];
        for (int i = 0; i < 4; i++) {
            double x = dst[i].X, y = dst[i].Y;
            double u = src[i].X, v = src[i].Y;
            int r1 = 2 * i, r2 = r1 + 1;
            a[r1, 0] = x; a[r1, 1] = y; a[r1, 2] = 1;
            a[r1, 6] = -u * x; a[r1, 7] = -u * y; a[r1, 8] = u;
            a[r2, 3] = x; a[r2, 4] = y; a[r2, 5] = 1;
            a[r2, 6] = -v * x; a[r2, 7] = -v * y; a[r2, 8] = v;
        }
        for (int col = 0; col < 8; col++) {
            int piv = col;
            double maxVal = Math.Abs(a[col, col]);
            for (int r = col + 1; r < 8; r++) {
                double val = Math.Abs(a[r, col]);
                if (val > maxVal) { maxVal = val; piv = r; }
            }
            if (piv != col) {
                for (int c = col; c < 9; c++) {
                    double t = a[col, c]; a[col, c] = a[piv, c]; a[piv, c] = t;
                }
            }
            double div = a[col, col];
            if (Math.Abs(div) < 1e-12) div = 1e-12;
            for (int c = col; c < 9; c++) a[col, c] /= div;
            for (int r = 0; r < 8; r++) {
                if (r == col) continue;
                double factor = a[r, col];
                if (factor == 0) continue;
                for (int c = col; c < 9; c++) a[r, c] -= factor * a[col, c];
            }
        }
        return new double[] {
            a[0, 8], a[1, 8], a[2, 8],
            a[3, 8], a[4, 8], a[5, 8],
            a[6, 8], a[7, 8], 1.0
        };
    }

    public BoardCorners DetectCorners(Bitmap bmp, RectangleF? searchRoi = null) {
        if (bmp == null) throw new ArgumentNullException("bmp");
        EnsureLoaded();
        if (poseSession == null) return null;

        var sw = Stopwatch.StartNew();
        lock (inferLock) {
            int w, h, stride;
            byte[] bgra = CopyBitmapBgr(bmp, out w, out h, out stride);

            RectangleF roi = searchRoi.HasValue && searchRoi.Value.Width >= 40 && searchRoi.Value.Height >= 40
                ? searchRoi.Value
                : new RectangleF(0, 0, w, h);

            float cx = roi.X + roi.Width * 0.5f;
            float cy = roi.Y + roi.Height * 0.5f;
            float scale = Math.Max(roi.Width, roi.Height) * PosePadding;
            float half = scale * 0.5f;

            int plane = PoseInputSize * PoseInputSize;
            float invSize = scale / PoseInputSize;
            float startX = cx - half;
            float startY = cy - half;

            for (int y = 0; y < PoseInputSize; y++) {
                float sy = startY + y * invSize;
                int rowOff = y * PoseInputSize;
                for (int x = 0; x < PoseInputSize; x++) {
                    float sx = startX + x * invSize;
                    float r, g, b;
                    SampleBilinearRgb(bgra, w, h, stride, sx, sy, out r, out g, out b);
                    int p = rowOff + x;
                    poseTensor[p] = (r - Mean[0]) / Std[0];
                    poseTensor[plane + p] = (g - Mean[1]) / Std[1];
                    poseTensor[2 * plane + p] = (b - Mean[2]) / Std[2];
                }
            }

            var outputs = poseSession.RunFloat(poseTensor, new long[] { 1, 3, PoseInputSize, PoseInputSize });
            float[] simccX = outputs[0].Data;
            float[] simccY = outputs[1].Data;
            int bins = 512;
            var pts = new PointF[4];
            var scores = new float[4];

            for (int k = 0; k < 4; k++) {
                int off = k * bins;
                int ix = 0, iy = 0;
                float mx = float.NegativeInfinity, my = float.NegativeInfinity;
                for (int i = 0; i < bins; i++) {
                    float vx = simccX[off + i];
                    if (vx > mx) { mx = vx; ix = i; }
                    float vy = simccY[off + i];
                    if (vy > my) { my = vy; iy = i; }
                }
                float nx = ix / (float)(PoseInputSize * 2);
                float ny = iy / (float)(PoseInputSize * 2);
                pts[k] = new PointF(startX + nx * scale, startY + ny * scale);
                scores[k] = mx * my;
            }

            float minScore = float.MaxValue;
            foreach (float s in scores) if (s < minScore) minScore = s;

            // Preserve pose model's semantic corner order (A0, A8, J0, J8) so rotated boards stay upright after warp.
            return new BoardCorners {
                TopLeft = pts[0],
                TopRight = pts[1],
                BottomLeft = pts[2],
                BottomRight = pts[3],
                Scores = scores,
                MinPoseScore = minScore,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }
    }

    public RecognitionResult Recognize(Bitmap bmp, PointF tl, PointF tr, PointF bl, PointF br,
        bool buildPreview = false,
        float minCellThreshold = RecognitionResult.DefaultMinCellConfidence,
        float minMeanThreshold = RecognitionResult.DefaultMeanConfidence) {
        if (bmp == null) throw new ArgumentNullException("bmp");
        EnsureLoaded();
        if (layoutSession == null) {
            return new RecognitionResult {
                FailureReason = string.IsNullOrEmpty(loadError) ? "识别模型未加载" : loadError
            };
        }

        var sw = Stopwatch.StartNew();
        lock (inferLock) {
            int w, h, stride;
            byte[] bgra = CopyBitmapBgr(bmp, out w, out h, out stride);

            // Exact perspective mapping used by layout.onnx training:
            // (50,50),(400,50),(50,450),(400,450) in 450x500 -> center crop 400x450 -> resize 280x315.
            PointF[] dstPts = {
                new PointF(50f, 50f),
                new PointF(400f, 50f),
                new PointF(50f, 450f),
                new PointF(400f, 450f)
            };
            PointF[] srcPts = { tl, tr, bl, br };
            double[] hom = SolveHomography(dstPts, srcPts);

            int plane = LayoutInputH * LayoutInputW;
            float scaleX = 400f / LayoutInputW;
            float scaleY = 450f / LayoutInputH;

            for (int dy = 0; dy < LayoutInputH; dy++) {
                double wy = (dy + 0.5) * scaleY - 0.5 + 25.0;
                int rowOff = dy * LayoutInputW;
                for (int dx = 0; dx < LayoutInputW; dx++) {
                    double wx = (dx + 0.5) * scaleX - 0.5 + 25.0;
                    double denom = hom[6] * wx + hom[7] * wy + hom[8];
                    if (Math.Abs(denom) < 1e-9) denom = 1e-9;
                    float sx = (float)((hom[0] * wx + hom[1] * wy + hom[2]) / denom);
                    float sy = (float)((hom[3] * wx + hom[4] * wy + hom[5]) / denom);
                    float r, g, b;
                    SampleBilinearRgb(bgra, w, h, stride, sx, sy, out r, out g, out b);
                    int p = rowOff + dx;
                    layoutTensor[p] = (r - Mean[0]) / Std[0];
                    layoutTensor[plane + p] = (g - Mean[1]) / Std[1];
                    layoutTensor[2 * plane + p] = (b - Mean[2]) / Std[2];
                }
            }

            Bitmap previewBmp = null;
            if (buildPreview) {
                previewBmp = BuildWarpedPreview(bgra, w, h, stride, hom);
            }

            var outputs = layoutSession.RunFloat(layoutTensor, new long[] { 1, 3, LayoutInputH, LayoutInputW });
            float[] probs = outputs[0].Data;

            var res = new RecognitionResult();
            res.WarpedPreview = previewBmp;
            float minC = float.MaxValue;
            double sumC = 0;
            int occluded = 0;

            for (int row = 0; row < 10; row++) {
                for (int col = 0; col < 9; col++) {
                    int cell = row * 9 + col;
                    int baseOff = cell * 16;
                    int bestIdx = 0;
                    float bestP = probs[baseOff];
                    for (int c = 1; c < 16; c++) {
                        float p = probs[baseOff + c];
                        if (p > bestP) { bestP = p; bestIdx = c; }
                    }
                    int code = ClassCodes[bestIdx];
                    res.RawBoard[col, row] = code;
                    res.CellConfidence[col, row] = bestP;
                    res.CellChars[col, row] = ClassChars[bestIdx];
                    if (bestP < minC) minC = bestP;
                    sumC += bestP;
                    if (code == RecognitionResult.UnknownCell) {
                        occluded++;
                        res.LowConfidenceCells.Add(new Point(col, row));
                    } else if (bestP < minCellThreshold) {
                        res.LowConfidenceCells.Add(new Point(col, row));
                    }
                }
            }

            res.MinConfidence = minC;
            res.MeanConfidence = (float)(sumC / 90.0);
            res.OccludedCount = occluded;
            res.IsHighConfidence = occluded == 0 && res.MinConfidence >= minCellThreshold && res.MeanConfidence >= minMeanThreshold;

            string reason;
            bool redTop;
            int[,] canonical;
            res.IsStructurallyValid = ValidateRawBoard(res.RawBoard, out canonical, out redTop, out reason);
            res.CanonicalBoard = canonical;
            res.RedAtTop = redTop;

            if (!res.IsHighConfidence) {
                if (occluded > 0) res.FailureReason = string.Format("有 {0} 格被遮挡或无法辨认（标记为 ?）", occluded);
                else if (res.MinConfidence < minCellThreshold) res.FailureReason = string.Format("单格最低置信度过低（{0:P1} < {1:P0}）", res.MinConfidence, minCellThreshold);
                else res.FailureReason = string.Format("全盘平均置信度过低（{0:P1} < {1:P0}）", res.MeanConfidence, minMeanThreshold);
                if (!res.IsStructurallyValid && !string.IsNullOrEmpty(reason)) res.FailureReason += "；" + reason;
            } else if (!res.IsStructurallyValid) {
                res.FailureReason = reason;
            }

            res.ElapsedMs = sw.ElapsedMilliseconds;
            return res;
        }
    }

    static Bitmap BuildWarpedPreview(byte[] bgra, int w, int h, int stride, double[] hom) {
        const int pw = 400, ph = 450;
        var bmp = new Bitmap(pw, ph, PixelFormat.Format32bppRgb);
        var data = bmp.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try {
            byte[] outBytes = new byte[data.Stride * ph];
            for (int y = 0; y < ph; y++) {
                double wy = y + 25.0;
                int rowOff = y * data.Stride;
                for (int x = 0; x < pw; x++) {
                    double wx = x + 25.0;
                    double denom = hom[6] * wx + hom[7] * wy + hom[8];
                    if (Math.Abs(denom) < 1e-9) denom = 1e-9;
                    float sx = (float)((hom[0] * wx + hom[1] * wy + hom[2]) / denom);
                    float sy = (float)((hom[3] * wx + hom[4] * wy + hom[5]) / denom);
                    float r, g, b;
                    SampleBilinearRgb(bgra, w, h, stride, sx, sy, out r, out g, out b);
                    int idx = rowOff + x * 4;
                    outBytes[idx] = (byte)Math.Max(0, Math.Min(255, (int)(b + 0.5f)));
                    outBytes[idx + 1] = (byte)Math.Max(0, Math.Min(255, (int)(g + 0.5f)));
                    outBytes[idx + 2] = (byte)Math.Max(0, Math.Min(255, (int)(r + 0.5f)));
                    outBytes[idx + 3] = 255;
                }
            }
            Marshal.Copy(outBytes, 0, data.Scan0, outBytes.Length);
        } finally {
            bmp.UnlockBits(data);
        }
        return bmp;
    }

    public static bool ValidateRawBoard(int[,] raw, out int[,] canonical, out bool redAtTop, out string reason) {
        canonical = new int[9, 10];
        redAtTop = false;
        reason = "";
        if (raw == null || raw.GetLength(0) != 9 || raw.GetLength(1) != 10) {
            reason = "棋盘尺寸不是 9×10";
            return false;
        }

        int redKings = 0, blackKings = 0;
        Point rk = Point.Empty, bk = Point.Empty;
        for (int x = 0; x < 9; x++) {
            for (int y = 0; y < 10; y++) {
                int v = raw[x, y];
                if (v == RecognitionResult.UnknownCell) {
                    reason = string.Format("第 {0} 列第 {1} 行棋子不明确", x + 1, y + 1);
                    return false;
                }
                if (v == 1) { redKings++; rk = new Point(x, y); }
                else if (v == -1) { blackKings++; bk = new Point(x, y); }
            }
        }
        if (redKings != 1 || blackKings != 1) {
            reason = string.Format("将帅数量异常（红帅 {0} 个，黑将 {1} 个）", redKings, blackKings);
            return false;
        }
        if (rk.X < 3 || rk.X > 5 || bk.X < 3 || bk.X > 5) {
            reason = "将或帅不在九宫格中线范围内";
            return false;
        }
        if (rk.Y >= 7 && bk.Y <= 2) redAtTop = false;
        else if (rk.Y <= 2 && bk.Y >= 7) redAtTop = true;
        else {
            reason = "将帅位置上下关系不合法";
            return false;
        }

        for (int x = 0; x < 9; x++) {
            for (int y = 0; y < 10; y++) {
                canonical[x, y] = raw[redAtTop ? 8 - x : x, redAtTop ? 9 - y : y];
            }
        }
        return ValidateCanonicalBoard(canonical, out reason);
    }

    public static bool ValidateCanonicalBoard(int[,] b, out string reason) {
        reason = "";
        int[] redCount = new int[8];
        int[] blackCount = new int[8];
        int[] maxCount = { 0, 1, 2, 2, 2, 2, 2, 5 };

        int rx = -1, ry = -1, bx = -1, by = -1;
        for (int x = 0; x < 9; x++) {
            for (int y = 0; y < 10; y++) {
                int v = b[x, y];
                if (v == 0) continue;
                int t = Math.Abs(v);
                if (t < 1 || t > 7) {
                    reason = "存在未知棋子类型";
                    return false;
                }
                if (v > 0) {
                    redCount[t]++;
                    if (t == 1) { rx = x; ry = y; }
                } else {
                    blackCount[t]++;
                    if (t == 1) { bx = x; by = y; }
                }

                // Position invariants in canonical coordinates (Red bottom y=5..9, Black top y=0..4).
                if (t == 2) {
                    bool ok = v > 0
                        ? ((x == 3 || x == 5) && (y == 7 || y == 9)) || (x == 4 && y == 8)
                        : ((x == 3 || x == 5) && (y == 0 || y == 2)) || (x == 4 && y == 1);
                    if (!ok) { reason = string.Format("士/仕位置不合法（第 {0} 列第 {1} 行）", x + 1, y + 1); return false; }
                } else if (t == 3) {
                    bool ok = v > 0
                        ? ((x == 2 || x == 6) && (y == 5 || y == 9)) || ((x == 0 || x == 4 || x == 8) && y == 7)
                        : ((x == 2 || x == 6) && (y == 0 || y == 4)) || ((x == 0 || x == 4 || x == 8) && y == 2);
                    if (!ok) { reason = string.Format("象/相位置不合法（第 {0} 列第 {1} 行）", x + 1, y + 1); return false; }
                } else if (t == 7) {
                    if (v > 0) {
                        if (y >= 7 || ((y == 5 || y == 6) && (x % 2 != 0))) {
                            reason = string.Format("红兵位置不合法（第 {0} 列第 {1} 行）", x + 1, y + 1);
                            return false;
                        }
                    } else {
                        if (y <= 2 || ((y == 3 || y == 4) && (x % 2 != 0))) {
                            reason = string.Format("黑卒位置不合法（第 {0} 列第 {1} 行）", x + 1, y + 1);
                            return false;
                        }
                    }
                }
            }
        }

        string[] names = { "", "将/帅", "士/仕", "象/相", "马", "车", "炮", "兵/卒" };
        for (int t = 1; t <= 7; t++) {
            if (redCount[t] > maxCount[t]) {
                reason = string.Format("红方{0}数量超限（{1} > {2}）", names[t], redCount[t], maxCount[t]);
                return false;
            }
            if (blackCount[t] > maxCount[t]) {
                reason = string.Format("黑方{0}数量超限（{1} > {2}）", names[t], blackCount[t], maxCount[t]);
                return false;
            }
        }
        if (redCount[1] != 1 || blackCount[1] != 1 || rx < 3 || rx > 5 || ry < 7 || bx < 3 || bx > 5 || by > 2) {
            reason = "将帅位置或数量不合法";
            return false;
        }
        if (rx == bx) {
            int between = 0;
            for (int y = by + 1; y < ry; y++) if (b[rx, y] != 0) between++;
            if (between == 0) {
                reason = "将帅照面（非法局面）";
                return false;
            }
        }
        return true;
    }

    public static bool ValidateTurnConsistency(int[,] canonical, int sideToMove, out string reason) {
        reason = "";
        if (sideToMove != 1 && sideToMove != -1) {
            reason = "行棋方未确定";
            return false;
        }
        // The side that JUST moved (-sideToMove) cannot leave its own king in check.
        if (ChessEngine.Attacked(canonical, -sideToMove)) {
            reason = (sideToMove == 1 ? "黑方" : "红方") + "当前处于被将军状态，行棋方或棋子识别可能有误";
            return false;
        }
        return true;
    }

    public static PointF CellToImagePoint(PointF tl, PointF tr, PointF bl, PointF br, bool redAtTop, Point canonicalCell) {
        int rx = redAtTop ? 8 - canonicalCell.X : canonicalCell.X;
        int ry = redAtTop ? 9 - canonicalCell.Y : canonicalCell.Y;
        PointF[] dstPts = {
            new PointF(50f, 50f),
            new PointF(400f, 50f),
            new PointF(50f, 450f),
            new PointF(400f, 450f)
        };
        PointF[] srcPts = { tl, tr, bl, br };
        double[] hom = SolveHomography(dstPts, srcPts);
        double wx = 50.0 + rx * (350.0 / 8.0);
        double wy = 50.0 + ry * (400.0 / 9.0);
        double denom = hom[6] * wx + hom[7] * wy + hom[8];
        if (Math.Abs(denom) < 1e-9) denom = 1e-9;
        return new PointF(
            (float)((hom[0] * wx + hom[1] * wy + hom[2]) / denom),
            (float)((hom[3] * wx + hom[4] * wy + hom[5]) / denom));
    }

    public static double ApproxCellStep(PointF tl, PointF tr, PointF bl, PointF br) {
        double topW = Math.Sqrt((tr.X - tl.X) * (tr.X - tl.X) + (tr.Y - tl.Y) * (tr.Y - tl.Y));
        double botW = Math.Sqrt((br.X - bl.X) * (br.X - bl.X) + (br.Y - bl.Y) * (br.Y - bl.Y));
        double leftH = Math.Sqrt((bl.X - tl.X) * (bl.X - tl.X) + (bl.Y - tl.Y) * (bl.Y - tl.Y));
        double rightH = Math.Sqrt((br.X - tr.X) * (br.X - tr.X) + (br.Y - tr.Y) * (br.Y - tr.Y));
        double stepX = (topW + botW) / 16.0;
        double stepY = (leftH + rightH) / 18.0;
        return Math.Max(12.0, (stepX + stepY) * 0.5);
    }

    public void Dispose() {
        lock (inferLock) {
            if (poseSession != null) { try { poseSession.Dispose(); } catch { } poseSession = null; }
            if (layoutSession != null) { try { layoutSession.Dispose(); } catch { } layoutSession = null; }
        }
    }
}
