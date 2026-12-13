using System;
using System.Collections.Generic;
using System.Drawing;

// Multi-frame (video) board fusion. A single highlighted/animated frame can
// drop one cell below the classifier threshold; several frames of the same
// board vote per cell instead. The result is only used after at least two
// frames agree, and low-confidence cells never open a blocking dialog.
sealed class TemporalBoardFusion {
    const int Capacity = 6;
    sealed class Frame {
        public int[,] Codes;
        public float[,] Conf;
        public bool RedAtTop;
    }

    readonly List<Frame> frames = new List<Frame>();
    public int Count { get { return frames.Count; } }

    public void Reset() { frames.Clear(); }

    public void Add(RecognitionResult result) {
        if (result == null || result.CanonicalBoard == null || result.CellConfidence == null) return;
        frames.Add(new Frame {
            Codes = (int[,])result.CanonicalBoard.Clone(),
            Conf = (float[,])result.CellConfidence.Clone(),
            RedAtTop = result.RedAtTop
        });
        while (frames.Count > Capacity) frames.RemoveAt(0);
    }

    public bool TryConsensus(out int[,] board, out bool redAtTop, out float minConf, out float meanConf) {
        board = new int[9, 10];
        redAtTop = false;
        minConf = 0;
        meanConf = 0;
        if (frames.Count < 2) return false;

        bool latestTop = frames[frames.Count - 1].RedAtTop;
        var same = new List<Frame>();
        foreach (Frame f in frames) if (f.RedAtTop == latestTop) same.Add(f);
        if (same.Count < 2) return false;
        redAtTop = latestTop;

        double confSum = 0;
        int confCount = 0;
        float min = 1f;
        for (int x = 0; x < 9; x++) {
            for (int y = 0; y < 10; y++) {
                var score = new Dictionary<int, double>();
                double total = 0;
                foreach (Frame f in same) {
                    int code = f.Codes[x, y];
                    if (code == RecognitionResult.UnknownCell) continue;
                    double w = Math.Max(0.05, f.Conf[x, y]);
                    double old;
                    score.TryGetValue(code, out old);
                    score[code] = old + w;
                    total += w;
                }
                if (total <= 0) {
                    board[x, y] = 0;
                    continue;
                }
                int bestCode = 0;
                double bestScore = -1;
                foreach (var kv in score) {
                    if (kv.Value > bestScore) { bestScore = kv.Value; bestCode = kv.Key; }
                }
                double share = bestScore / total;
                board[x, y] = bestCode;
                min = Math.Min(min, (float)share);
                confSum += share;
                confCount++;
            }
        }
        minConf = confCount > 0 ? min : 0f;
        meanConf = confCount > 0 ? (float)(confSum / confCount) : 0f;
        return true;
    }
}
