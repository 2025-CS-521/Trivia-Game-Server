using System.Text;
using System.Text.Json;

namespace MultiArena.Core;

/// <summary>
/// Full-rules chess. Seat 0 = White, seat 1 = Black.
/// Moves: {"from":"e2","to":"e4"} (+ "promo":"q|r|b|n" when a pawn reaches the last rank, default queen) or {"type":"resign"}.
/// Rules implemented: castling (both sides, through/into/out of check forbidden), en passant, promotion, check,
/// checkmate, stalemate, insufficient material, fifty-move rule, threefold repetition.
/// Squares are indexed rank*8+file with a1 = 0 and h8 = 63.
/// </summary>
public sealed class Chess : IGame
{
    public readonly record struct Move(int From, int To, char Promo = '\0')
    {
        public override string ToString() => SquareName(From) + SquareName(To) + (Promo != '\0' ? Promo.ToString() : "");
    }

    private sealed class UndoInfo
    {
        public char Moved, Captured;
        public int CaptureSquare;
        public bool CK, CQ, Ck, Cq;
        public int Ep, Half, Full;
    }

    public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

    private readonly char[] _b = new char[64];
    private bool _white = true;
    private bool _cK, _cQ, _ck, _cq;
    private int _ep = -1, _half, _full = 1;
    private readonly Dictionary<string, int> _seen = new();
    private List<Move> _legal = new();
    private string _result = "";
    private string _lastMove = "";

    public Chess() : this(StartFen) { }

    public Chess(string fen)
    {
        var parts = fen.Split(' ');
        var rows = parts[0].Split('/');
        if (rows.Length != 8) throw new ArgumentException("Bad FEN");
        for (var i = 0; i < 64; i++) _b[i] = '.';
        for (var i = 0; i < 8; i++)
        {
            var rank = 7 - i;
            var file = 0;
            foreach (var ch in rows[i])
            {
                if (char.IsDigit(ch)) file += ch - '0';
                else _b[rank * 8 + file++] = ch;
            }
            if (file != 8) throw new ArgumentException("Bad FEN rank");
        }
        _white = parts.Length < 2 || parts[1] == "w";
        var castling = parts.Length > 2 ? parts[2] : "-";
        _cK = castling.Contains('K'); _cQ = castling.Contains('Q'); _ck = castling.Contains('k'); _cq = castling.Contains('q');
        if (parts.Length > 3 && parts[3] != "-") _ep = ParseSquare(parts[3]);
        _half = parts.Length > 4 ? int.Parse(parts[4]) : 0;
        _full = parts.Length > 5 ? int.Parse(parts[5]) : 1;
        _legal = GenerateLegal();
        RecordPosition();
        Evaluate(moverSeat: _white ? 1 : 0, lastWasResign: false);
    }

    // ---- IGame ------------------------------------------------------------------------------

    public string Id => "chess";
    public int PlayerCount => 2;
    public bool IsOver { get; private set; }
    public int Winner { get; private set; } = -1;
    public int CurrentPlayer => IsOver ? -1 : (_white ? 0 : 1);
    public IReadOnlyList<int> Scores => new[] { Winner == 0 ? 1 : 0, Winner == 1 ? 1 : 0 };
    public string Result => _result;
    public IReadOnlyList<Move> LegalMoves => _legal;
    public bool InCheck => KingAttacked(_white);

    public MoveResult Apply(int seat, JsonElement move)
    {
        if (IsOver) return MoveResult.Fail("Game is over");
        if (seat != CurrentPlayer) return MoveResult.Fail("Not your turn");

        if (J.TryString(move, "type", out var type))
        {
            if (type != "resign") return MoveResult.Fail("Unknown move type");
            IsOver = true;
            Winner = 1 - seat;
            _result = "resignation";
            return MoveResult.Success;
        }

        if (!J.TryString(move, "from", out var from) || !J.TryString(move, "to", out var to))
            return MoveResult.Fail("from and to required");
        var f = ParseSquare(from);
        var t = ParseSquare(to);
        if (f < 0 || t < 0) return MoveResult.Fail("Bad square");
        var promo = '\0';
        if (J.TryString(move, "promo", out var ps) && ps.Length == 1) promo = char.ToLowerInvariant(ps[0]);

        var candidates = _legal.Where(m => m.From == f && m.To == t).ToList();
        if (candidates.Count == 0) return MoveResult.Fail("Illegal move");
        Move chosen;
        if (candidates[0].Promo != '\0')
        {
            if (promo == '\0') promo = 'q';
            var match = candidates.FirstOrDefault(m => m.Promo == promo);
            if (match.Promo == '\0') return MoveResult.Fail("Promote to q, r, b or n");
            chosen = match;
        }
        else chosen = candidates[0];

        Do(chosen);
        _lastMove = chosen.ToString();
        _legal = GenerateLegal();
        RecordPosition();
        Evaluate(moverSeat: seat, lastWasResign: false);
        return MoveResult.Success;
    }

    public void Tick(double dt) { }

    public object Snapshot()
    {
        var rows = new string[8];
        for (var i = 0; i < 8; i++)
        {
            var rank = 7 - i;
            var sb = new StringBuilder(8);
            for (var file = 0; file < 8; file++) sb.Append(_b[rank * 8 + file]);
            rows[i] = sb.ToString();
        }
        return new
        {
            board = rows,
            turn = CurrentPlayer,
            check = !IsOver && InCheck || (IsOver && _result == "checkmate"),
            legal = IsOver ? Array.Empty<string>() : _legal.Select(m => m.ToString()).ToArray(),
            lastMove = _lastMove,
            result = _result,
            halfmove = _half,
            fullmove = _full,
            fen = Fen(),
        };
    }

    // ---- notation ---------------------------------------------------------------------------

    public static string SquareName(int sq) => "" + (char)('a' + sq % 8) + (char)('1' + sq / 8);

    public static int ParseSquare(string s) =>
        s.Length == 2 && s[0] >= 'a' && s[0] <= 'h' && s[1] >= '1' && s[1] <= '8' ? (s[1] - '1') * 8 + (s[0] - 'a') : -1;

    public string Fen()
    {
        var sb = new StringBuilder();
        for (var rank = 7; rank >= 0; rank--)
        {
            var empty = 0;
            for (var file = 0; file < 8; file++)
            {
                var c = _b[rank * 8 + file];
                if (c == '.') { empty++; continue; }
                if (empty > 0) { sb.Append(empty); empty = 0; }
                sb.Append(c);
            }
            if (empty > 0) sb.Append(empty);
            if (rank > 0) sb.Append('/');
        }
        sb.Append(_white ? " w " : " b ");
        var cast = (_cK ? "K" : "") + (_cQ ? "Q" : "") + (_ck ? "k" : "") + (_cq ? "q" : "");
        sb.Append(cast.Length == 0 ? "-" : cast);
        sb.Append(' ').Append(_ep < 0 ? "-" : SquareName(_ep)).Append(' ').Append(_half).Append(' ').Append(_full);
        return sb.ToString();
    }

    // ---- end-of-game detection --------------------------------------------------------------

    private void RecordPosition()
    {
        var key = PositionKey();
        _seen[key] = _seen.GetValueOrDefault(key) + 1;
    }

    private string PositionKey()
    {
        // en-passant square only counts when an en-passant capture is actually legal
        var epCounts = _ep >= 0 && _legal.Any(m => m.To == _ep && char.ToLower(_b[m.From]) == 'p');
        var fen = Fen().Split(' ');
        return fen[0] + " " + fen[1] + " " + fen[2] + " " + (epCounts ? fen[3] : "-");
    }

    private void Evaluate(int moverSeat, bool lastWasResign)
    {
        if (_legal.Count == 0)
        {
            IsOver = true;
            if (InCheck) { Winner = moverSeat; _result = "checkmate"; }
            else { Winner = -1; _result = "stalemate"; }
        }
        else if (InsufficientMaterial())
        {
            IsOver = true; Winner = -1; _result = "insufficient material";
        }
        else if (_half >= 100)
        {
            IsOver = true; Winner = -1; _result = "fifty-move rule";
        }
        else if (_seen.GetValueOrDefault(PositionKey()) >= 3)
        {
            IsOver = true; Winner = -1; _result = "threefold repetition";
        }
    }

    private bool InsufficientMaterial()
    {
        var minors = new List<(char piece, int sq)>();
        for (var i = 0; i < 64; i++)
        {
            var c = char.ToLower(_b[i]);
            if (c is 'p' or 'r' or 'q') return false;
            if (c is 'b' or 'n') minors.Add((c, i));
        }
        if (minors.Count <= 1) return true;
        if (minors.All(m => m.piece == 'b'))
        {
            var colour = (minors[0].sq / 8 + minors[0].sq % 8) % 2;
            return minors.All(m => (m.sq / 8 + m.sq % 8) % 2 == colour);
        }
        return false;
    }

    // ---- move generation --------------------------------------------------------------------

    private static bool IsWhite(char c) => c >= 'A' && c <= 'Z';

    private static readonly (int df, int dr)[] KnightD = { (1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2) };
    private static readonly (int df, int dr)[] KingD = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
    private static readonly (int df, int dr)[] RookD = { (1, 0), (-1, 0), (0, 1), (0, -1) };
    private static readonly (int df, int dr)[] BishopD = { (1, 1), (1, -1), (-1, 1), (-1, -1) };

    private bool Attacked(int sq, bool byWhite)
    {
        int f = sq % 8, r = sq / 8;
        // pawns: a white pawn attacks diagonally upwards, so it sits one rank below the target
        var pr = byWhite ? r - 1 : r + 1;
        if (pr >= 0 && pr < 8)
        {
            var pawn = byWhite ? 'P' : 'p';
            if (f > 0 && _b[pr * 8 + f - 1] == pawn) return true;
            if (f < 7 && _b[pr * 8 + f + 1] == pawn) return true;
        }
        var knight = byWhite ? 'N' : 'n';
        foreach (var (df, dr) in KnightD)
        {
            int nf = f + df, nr = r + dr;
            if (nf >= 0 && nf < 8 && nr >= 0 && nr < 8 && _b[nr * 8 + nf] == knight) return true;
        }
        var king = byWhite ? 'K' : 'k';
        foreach (var (df, dr) in KingD)
        {
            int nf = f + df, nr = r + dr;
            if (nf >= 0 && nf < 8 && nr >= 0 && nr < 8 && _b[nr * 8 + nf] == king) return true;
        }
        char rook = byWhite ? 'R' : 'r', bishop = byWhite ? 'B' : 'b', queen = byWhite ? 'Q' : 'q';
        foreach (var (df, dr) in RookD)
            if (Slide(f, r, df, dr, rook, queen)) return true;
        foreach (var (df, dr) in BishopD)
            if (Slide(f, r, df, dr, bishop, queen)) return true;
        return false;
    }

    private bool Slide(int f, int r, int df, int dr, char a, char b)
    {
        int nf = f + df, nr = r + dr;
        while (nf >= 0 && nf < 8 && nr >= 0 && nr < 8)
        {
            var c = _b[nr * 8 + nf];
            if (c != '.') return c == a || c == b;
            nf += df; nr += dr;
        }
        return false;
    }

    private int KingSquare(bool white)
    {
        var k = white ? 'K' : 'k';
        for (var i = 0; i < 64; i++) if (_b[i] == k) return i;
        return -1;
    }

    private bool KingAttacked(bool white)
    {
        var ks = KingSquare(white);
        return ks >= 0 && Attacked(ks, !white);
    }

    private List<Move> Pseudo()
    {
        var list = new List<Move>(48);
        for (var sq = 0; sq < 64; sq++)
        {
            var p = _b[sq];
            if (p == '.' || IsWhite(p) != _white) continue;
            int f = sq % 8, r = sq / 8;
            switch (char.ToLower(p))
            {
                case 'p': PawnMoves(list, sq, f, r); break;
                case 'n': Steps(list, sq, f, r, KnightD); break;
                case 'k': Steps(list, sq, f, r, KingD); Castling(list, sq); break;
                case 'r': Slides(list, sq, f, r, RookD); break;
                case 'b': Slides(list, sq, f, r, BishopD); break;
                case 'q': Slides(list, sq, f, r, RookD); Slides(list, sq, f, r, BishopD); break;
            }
        }
        return list;
    }

    private void Steps(List<Move> list, int sq, int f, int r, (int df, int dr)[] deltas)
    {
        foreach (var (df, dr) in deltas)
        {
            int nf = f + df, nr = r + dr;
            if (nf < 0 || nf > 7 || nr < 0 || nr > 7) continue;
            var t = nr * 8 + nf;
            var c = _b[t];
            if (c == '.' || IsWhite(c) != _white) list.Add(new Move(sq, t));
        }
    }

    private void Slides(List<Move> list, int sq, int f, int r, (int df, int dr)[] dirs)
    {
        foreach (var (df, dr) in dirs)
        {
            int nf = f + df, nr = r + dr;
            while (nf >= 0 && nf < 8 && nr >= 0 && nr < 8)
            {
                var t = nr * 8 + nf;
                var c = _b[t];
                if (c == '.') list.Add(new Move(sq, t));
                else
                {
                    if (IsWhite(c) != _white) list.Add(new Move(sq, t));
                    break;
                }
                nf += df; nr += dr;
            }
        }
    }

    private void PawnMoves(List<Move> list, int sq, int f, int r)
    {
        var dir = _white ? 1 : -1;
        var startRank = _white ? 1 : 6;
        var lastRank = _white ? 7 : 0;
        var nr = r + dir;
        if (nr < 0 || nr > 7) return;

        void Add(int to)
        {
            if (to / 8 == lastRank) foreach (var pr in "qrbn") list.Add(new Move(sq, to, pr));
            else list.Add(new Move(sq, to));
        }

        if (_b[nr * 8 + f] == '.')
        {
            Add(nr * 8 + f);
            if (r == startRank && _b[(r + 2 * dir) * 8 + f] == '.') list.Add(new Move(sq, (r + 2 * dir) * 8 + f));
        }
        foreach (var df in new[] { -1, 1 })
        {
            var nf = f + df;
            if (nf < 0 || nf > 7) continue;
            var t = nr * 8 + nf;
            var c = _b[t];
            if (c != '.' && IsWhite(c) != _white) Add(t);
            else if (t == _ep && c == '.') list.Add(new Move(sq, t));
        }
    }

    private void Castling(List<Move> list, int sq)
    {
        if (_white)
        {
            if (sq != 4 || _b[4] != 'K' || Attacked(4, false)) return;
            if (_cK && _b[7] == 'R' && _b[5] == '.' && _b[6] == '.' && !Attacked(5, false)) list.Add(new Move(4, 6));
            if (_cQ && _b[0] == 'R' && _b[1] == '.' && _b[2] == '.' && _b[3] == '.' && !Attacked(3, false)) list.Add(new Move(4, 2));
        }
        else
        {
            if (sq != 60 || _b[60] != 'k' || Attacked(60, true)) return;
            if (_ck && _b[63] == 'r' && _b[61] == '.' && _b[62] == '.' && !Attacked(61, true)) list.Add(new Move(60, 62));
            if (_cq && _b[56] == 'r' && _b[57] == '.' && _b[58] == '.' && _b[59] == '.' && !Attacked(59, true)) list.Add(new Move(60, 58));
        }
    }

    private List<Move> GenerateLegal()
    {
        var legal = new List<Move>();
        foreach (var m in Pseudo())
        {
            var mover = _white;
            var u = Do(m);
            if (!KingAttacked(mover)) legal.Add(m);
            Undo(m, u);
        }
        return legal;
    }

    // ---- make / unmake ----------------------------------------------------------------------

    private UndoInfo Do(Move m)
    {
        var u = new UndoInfo
        {
            Moved = _b[m.From], Captured = _b[m.To], CaptureSquare = m.To,
            CK = _cK, CQ = _cQ, Ck = _ck, Cq = _cq, Ep = _ep, Half = _half, Full = _full,
        };
        var piece = _b[m.From];
        var isPawn = char.ToLower(piece) == 'p';

        if (isPawn && m.To == _ep && m.From % 8 != m.To % 8 && _b[m.To] == '.')
        {
            u.CaptureSquare = m.To + (_white ? -8 : 8);
            u.Captured = _b[u.CaptureSquare];
            _b[u.CaptureSquare] = '.';
        }

        _b[m.To] = m.Promo != '\0' ? (_white ? char.ToUpper(m.Promo) : char.ToLower(m.Promo)) : piece;
        _b[m.From] = '.';

        if (char.ToLower(piece) == 'k' && Math.Abs(m.To - m.From) == 2)
        {
            if (m.To > m.From) { _b[m.To - 1] = _b[m.To + 1]; _b[m.To + 1] = '.'; }
            else { _b[m.To + 1] = _b[m.To - 2]; _b[m.To - 2] = '.'; }
        }

        if (piece == 'K') { _cK = false; _cQ = false; }
        if (piece == 'k') { _ck = false; _cq = false; }
        if (m.From == 0 || m.To == 0) _cQ = false;
        if (m.From == 7 || m.To == 7) _cK = false;
        if (m.From == 56 || m.To == 56) _cq = false;
        if (m.From == 63 || m.To == 63) _ck = false;

        _ep = isPawn && Math.Abs(m.To - m.From) == 16 ? (m.From + m.To) / 2 : -1;
        _half = isPawn || u.Captured != '.' ? 0 : _half + 1;
        if (!_white) _full++;
        _white = !_white;
        return u;
    }

    private void Undo(Move m, UndoInfo u)
    {
        _white = !_white;
        var wasEp = char.ToLower(u.Moved) == 'p' && m.To == u.Ep && m.From % 8 != m.To % 8 && u.CaptureSquare != m.To;
        if (char.ToLower(u.Moved) == 'k' && Math.Abs(m.To - m.From) == 2)
        {
            if (m.To > m.From) { _b[m.To + 1] = _b[m.To - 1]; _b[m.To - 1] = '.'; }
            else { _b[m.To - 2] = _b[m.To + 1]; _b[m.To + 1] = '.'; }
        }
        _b[m.From] = u.Moved;
        if (wasEp)
        {
            _b[m.To] = '.';
            _b[u.CaptureSquare] = u.Captured;
        }
        else _b[m.To] = u.Captured;
        _cK = u.CK; _cQ = u.CQ; _ck = u.Ck; _cq = u.Cq; _ep = u.Ep; _half = u.Half; _full = u.Full;
    }

    /// <summary>Counts leaf nodes of the legal-move tree: the standard check that a move generator is correct.</summary>
    public long Perft(int depth)
    {
        if (depth == 0) return 1;
        var moves = GenerateLegal();
        if (depth == 1) return moves.Count;
        long n = 0;
        foreach (var m in moves)
        {
            var u = Do(m);
            n += Perft(depth - 1);
            Undo(m, u);
        }
        return n;
    }
}
