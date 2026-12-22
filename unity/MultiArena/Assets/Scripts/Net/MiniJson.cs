using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MultiArena.Net
{
    /// <summary>
    /// Read-only, null-safe view over parsed JSON: missing keys / wrong types yield <see cref="Null"/> (0, "", false)
    /// instead of exceptions, so view code can write state["board"][3].Int without checks.
    /// </summary>
    public sealed class JNode : IEnumerable<JNode>
    {
        public static readonly JNode Null = new JNode(null);
        private readonly object _v;

        public JNode(object v) { _v = v; }

        public JNode this[string key] =>
            _v is Dictionary<string, object> d && d.TryGetValue(key, out var x) ? new JNode(x) : Null;

        public JNode this[int index] =>
            _v is List<object> l && index >= 0 && index < l.Count ? new JNode(l[index]) : Null;

        public bool IsNull => _v == null;
        public bool Has(string key) => _v is Dictionary<string, object> d && d.ContainsKey(key);
        public int Int => _v is double d ? (int)Math.Round(d) : 0;
        public double Dbl => _v is double d ? d : 0.0;
        public float Flt => (float)Dbl;
        public string Str => _v as string ?? "";
        public bool Bool => _v is bool b && b;
        public int Count => _v is List<object> l ? l.Count : _v is Dictionary<string, object> d ? d.Count : 0;

        public IEnumerator<JNode> GetEnumerator()
        {
            if (_v is List<object> l)
                foreach (var x in l) yield return new JNode(x);
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public static JNode Parse(string json)
        {
            try { return new JNode(new Parser(json).ParseRoot()); }
            catch (FormatException) { return Null; }
        }

        public override string ToString() => _v?.ToString() ?? "null";

        private sealed class Parser
        {
            private readonly string _s;
            private int _i;
            public Parser(string s) { _s = s; }

            public object ParseRoot()
            {
                var v = Value();
                Ws();
                if (_i != _s.Length) throw new FormatException("trailing data");
                return v;
            }

            private void Ws() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }

            private object Value()
            {
                Ws();
                if (_i >= _s.Length) throw new FormatException("eof");
                var c = _s[_i];
                if (c == '{') return Obj();
                if (c == '[') return Arr();
                if (c == '"') return Str_();
                if (Match("true")) return true;
                if (Match("false")) return false;
                if (Match("null")) return null;
                return Num();
            }

            private bool Match(string w)
            {
                if (string.CompareOrdinal(_s, _i, w, 0, w.Length) != 0) return false;
                _i += w.Length;
                return true;
            }

            private Dictionary<string, object> Obj()
            {
                var d = new Dictionary<string, object>();
                _i++; Ws();
                if (_i < _s.Length && _s[_i] == '}') { _i++; return d; }
                while (true)
                {
                    Ws();
                    if (_i >= _s.Length || _s[_i] != '"') throw new FormatException("key");
                    var k = Str_();
                    Ws();
                    if (_i >= _s.Length || _s[_i] != ':') throw new FormatException(":");
                    _i++;
                    d[k] = Value();
                    Ws();
                    if (_i >= _s.Length) throw new FormatException("eof");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return d; }
                    throw new FormatException("obj");
                }
            }

            private List<object> Arr()
            {
                var l = new List<object>();
                _i++; Ws();
                if (_i < _s.Length && _s[_i] == ']') { _i++; return l; }
                while (true)
                {
                    l.Add(Value());
                    Ws();
                    if (_i >= _s.Length) throw new FormatException("eof");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return l; }
                    throw new FormatException("arr");
                }
            }

            private string Str_()
            {
                var sb = new StringBuilder();
                _i++;
                while (true)
                {
                    if (_i >= _s.Length) throw new FormatException("string");
                    var c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length) throw new FormatException("escape");
                    var e = _s[_i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw new FormatException("unicode");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: sb.Append(e); break;
                    }
                }
            }

            private double Num()
            {
                var start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (start == _i || !double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                    throw new FormatException("number");
                return v;
            }
        }
    }

    /// <summary>Builds outgoing messages and serialises them to one JSON line.</summary>
    public static class JsonOut
    {
        /// <summary>Obj("t","move","m",Obj("cell",4)) -> {"t":"move","m":{"cell":4}}</summary>
        public static Dictionary<string, object> Obj(params object[] keyValues)
        {
            var d = new Dictionary<string, object>();
            for (var i = 0; i + 1 < keyValues.Length; i += 2) d[(string)keyValues[i]] = keyValues[i + 1];
            return d;
        }

        public static string Write(object o)
        {
            var sb = new StringBuilder();
            Append(sb, o);
            return sb.ToString();
        }

        private static void Append(StringBuilder sb, object o)
        {
            switch (o)
            {
                case null: sb.Append("null"); break;
                case string s: Quote(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case float f: sb.Append(((double)f).ToString("R", CultureInfo.InvariantCulture)); break;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                case IDictionary<string, object> dict:
                {
                    sb.Append('{');
                    var first = true;
                    foreach (var kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Quote(sb, kv.Key);
                        sb.Append(':');
                        Append(sb, kv.Value);
                    }
                    sb.Append('}');
                    break;
                }
                case IEnumerable list:
                {
                    sb.Append('[');
                    var first = true;
                    foreach (var x in list)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Append(sb, x);
                    }
                    sb.Append(']');
                    break;
                }
                default: throw new ArgumentException("Unsupported JSON type " + o.GetType());
            }
        }

        private static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
