using System.Collections.Generic;

namespace MultiArena.Games
{
    /// <summary>
    /// Geometry of the classic cross-shaped Ludo board on a 15x15 grid. Pure C# (no Unity types) so it is unit-tested.
    ///
    /// Server progress -> board cell:
    ///   -1       token in base (one of 4 slots in its colour's corner square)
    ///   0..50    ring cell  Ring[(colour*13 + progress + 1) % 52]   (clockwise, 52 cells)
    ///   51..55   home lane, five cells pointing at the centre
    ///   56       home (centre triangle of its colour)
    /// Colours: 0 green (top-left), 1 yellow (top-right), 2 blue (bottom-right), 3 red (bottom-left).
    /// A seat's colour is offset / 13, where offset comes from the server snapshot (2-player games use 0 and 26: opposite corners).
    /// Coordinates returned are continuous cell units: a cell (r,c) has its centre at (r + 0.5, c + 0.5).
    /// </summary>
    public static class LudoBoard
    {
        public const int Grid = 15, RingLength = 52, Home = 56;

        public static readonly (int r, int c)[] Ring = BuildRing();
        public static readonly string[] ColorNames = { "Green", "Yellow", "Blue", "Red" };

        private static (int, int)[] BuildRing()
        {
            var l = new List<(int, int)>();
            for (var c = 0; c <= 5; c++) l.Add((6, c));          // left arm, upper row, heading east
            for (var r = 5; r >= 0; r--) l.Add((r, 6));          // top arm, left column, heading north
            l.Add((0, 7));                                       // top end
            for (var r = 0; r <= 5; r++) l.Add((r, 8));          // top arm, right column, heading south
            for (var c = 9; c <= 14; c++) l.Add((6, c));         // right arm, upper row, heading east
            l.Add((7, 14));                                      // right end
            for (var c = 14; c >= 9; c--) l.Add((8, c));         // right arm, lower row, heading west
            for (var r = 9; r <= 14; r++) l.Add((r, 8));         // bottom arm, right column, heading south
            l.Add((14, 7));                                      // bottom end
            for (var r = 14; r >= 9; r--) l.Add((r, 6));         // bottom arm, left column, heading north
            for (var c = 5; c >= 0; c--) l.Add((8, c));          // left arm, lower row, heading west
            l.Add((7, 0));                                       // left end
            return l.ToArray();
        }

        public static int ColorOfOffset(int offset) => ((offset % RingLength) + RingLength) % RingLength / 13;

        /// <summary>Ring index of the first square a colour enters (green 1, yellow 14, blue 27, red 40).</summary>
        public static int StartIndex(int color) => (color * 13 + 1) % RingLength;

        public static (int r, int c) StartCell(int color) => Ring[StartIndex(color)];

        /// <summary>Safe squares: each colour's start and the square 8 steps after it (the stars).</summary>
        public static bool IsSafeIndex(int ringIndex)
        {
            var k = ((ringIndex - 1) % RingLength + RingLength) % RingLength;
            return k % 13 == 0 || k % 13 == 8;
        }

        /// <summary>Cell of the n-th lane square (n = 1..5) for a colour.</summary>
        public static (int r, int c) LaneCell(int color, int n)
        {
            switch (color)
            {
                case 0: return (7, n);
                case 1: return (n, 7);
                case 2: return (7, 14 - n);
                default: return (14 - n, 7);
            }
        }

        public static (int r0, int c0) BaseOrigin(int color)
        {
            switch (color)
            {
                case 0: return (0, 0);
                case 1: return (0, 9);
                case 2: return (9, 9);
                default: return (9, 0);
            }
        }

        /// <summary>Centre of one of the four base slots (continuous cell units, (y, x)).</summary>
        public static (float y, float x) BaseSlot(int color, int token)
        {
            var (r0, c0) = BaseOrigin(color);
            return (r0 + (token / 2 == 0 ? 1.8f : 4.2f), c0 + (token % 2 == 0 ? 1.8f : 4.2f));
        }

        /// <summary>Where a token is drawn. Returns continuous (y, x) in cell units; token 0..3 spreads tokens that share a square.</summary>
        public static (float y, float x) Position(int offset, int progress, int token)
        {
            var color = ColorOfOffset(offset);
            if (progress < 0) return BaseSlot(color, token);
            if (progress <= 50)
            {
                var (r, c) = Ring[(offset + progress + 1) % RingLength];
                return (r + 0.5f, c + 0.5f);
            }
            if (progress < Home)
            {
                var (r, c) = LaneCell(color, progress - 50);
                return (r + 0.5f, c + 0.5f);
            }
            // home: centroid of the colour's centre triangle, tokens fanned out along the triangle's base
            var spread = (token - 1.5f) * 0.28f;
            switch (color)
            {
                case 0: return (7.5f + spread, 6.55f);
                case 1: return (6.55f, 7.5f + spread);
                case 2: return (7.5f + spread, 8.45f);
                default: return (8.45f, 7.5f + spread);
            }
        }

        public static bool IsLaneCell(int r, int c) =>
            (r == 7 && ((c >= 1 && c <= 5) || (c >= 9 && c <= 13))) || (c == 7 && ((r >= 1 && r <= 5) || (r >= 9 && r <= 13)));
    }
}
