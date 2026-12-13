using System;
using System.Collections.Generic;
using System.Drawing;

// Deterministic move & turn tracker for Xiangqi.
// Never guesses blindly: checks legal single-move transitions and king-attack consistency.
sealed class XiangqiTracker {
    public int[,] LastBoard { get; private set; }
    public int Turn { get; private set; } // 1 = Red, -1 = Black, 0 = Unknown
    public int MySide { get; private set; } // 1 = Red, -1 = Black
    public bool RedAtTop { get; private set; }

    static readonly int[,] OpeningBoard = Xiangqi.Parse(Xiangqi.Initial);

    public void Reset() {
        LastBoard = null;
        Turn = 0;
        MySide = 1;
        RedAtTop = false;
    }

    public void ApplyManualCorrection(int[,] canonical, bool redAtTop, int mySide, int turn) {
        LastBoard = (int[,])canonical.Clone();
        RedAtTop = redAtTop;
        MySide = mySide == -1 ? -1 : 1;
        Turn = turn == -1 ? -1 : 1;
    }

    public static bool SameBoard(int[,] a, int[,] b) {
        if (a == null || b == null) return false;
        if (a.GetLength(0) != 9 || a.GetLength(1) != 10 || b.GetLength(0) != 9 || b.GetLength(1) != 10) return false;
        for (int x = 0; x < 9; x++) {
            for (int y = 0; y < 10; y++) {
                if (a[x, y] != b[x, y]) return false;
            }
        }
        return true;
    }

    public static bool IsOneLegalMove(int[,] before, int[,] after, int side) {
        if (before == null || after == null) return false;
        var moves = ChessEngine.LegalMoves(before, side);
        foreach (var m in moves) {
            int cap = ChessEngine.Make(before, m);
            bool eq = SameBoard(before, after);
            ChessEngine.Unmake(before, m, cap);
            if (eq) return true;
        }
        return false;
    }

    public void Update(int[,] canonical, bool redAtTop, int sideMode, int configuredInitialTurn) {
        RedAtTop = redAtTop;
        if (sideMode == 1) MySide = 1;
        else if (sideMode == 2) MySide = -1;
        else MySide = redAtTop ? -1 : 1; // Bottom seat is mine

        if (SameBoard(LastBoard, canonical)) return;

        // Opening position always starts with Red to move.
        if (SameBoard(canonical, OpeningBoard)) {
            LastBoard = (int[,])canonical.Clone();
            Turn = 1;
            return;
        }

        if (LastBoard != null) {
            bool redMoved = IsOneLegalMove(LastBoard, canonical, 1);
            bool blackMoved = IsOneLegalMove(LastBoard, canonical, -1);
            if (redMoved && !blackMoved) {
                LastBoard = (int[,])canonical.Clone();
                Turn = -1;
                return;
            }
            if (blackMoved && !redMoved) {
                LastBoard = (int[,])canonical.Clone();
                Turn = 1;
                return;
            }
            if (redMoved && blackMoved) {
                LastBoard = (int[,])canonical.Clone();
                if (Turn != 0) Turn = -Turn;
                else Turn = MySide;
                return;
            }
        }

        // First mid-game observation or multi-move jump (e.g. undo / reconnect).
        LastBoard = (int[,])canonical.Clone();

        string dummy;
        bool redTurnOk = ChessRecognizer.ValidateTurnConsistency(canonical, 1, out dummy);
        bool blackTurnOk = ChessRecognizer.ValidateTurnConsistency(canonical, -1, out dummy);
        if (redTurnOk && !blackTurnOk) {
            Turn = 1;
            return;
        }
        if (blackTurnOk && !redTurnOk) {
            Turn = -1;
            return;
        }

        if (configuredInitialTurn == 1) Turn = 1;
        else if (configuredInitialTurn == 2) Turn = -1;
        else if (Turn != 0) {
            // Keep existing turn if consistent, otherwise fall back to MySide.
            if (!ChessRecognizer.ValidateTurnConsistency(canonical, Turn, out dummy)) Turn = MySide;
        } else {
            Turn = MySide;
        }
    }
}
