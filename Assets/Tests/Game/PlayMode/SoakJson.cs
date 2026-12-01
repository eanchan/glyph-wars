using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GameOff.Game.Tests
{
    /// <summary>A tiny JSON object writer for the soak results (one object per line; no dependencies).</summary>
    public sealed class SoakJson
    {
        private readonly StringBuilder _sb = new StringBuilder(4096);
        private bool _first = true;

        public SoakJson() => _sb.Append('{');

        private void Key(string k)
        {
            if (!_first) _sb.Append(',');
            _first = false;
            Str(_sb, k);
            _sb.Append(':');
        }

        public SoakJson Add(string k, string v)
        {
            Key(k);
            if (v == null) _sb.Append("null");
            else Str(_sb, v);
            return this;
        }

        public SoakJson Add(string k, int v)
        {
            Key(k);
            _sb.Append(v.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public SoakJson Add(string k, long v)
        {
            Key(k);
            _sb.Append(v.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public SoakJson Add(string k, float v)
        {
            Key(k);
            _sb.Append(float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture));
            return this;
        }

        public SoakJson Add(string k, bool v)
        {
            Key(k);
            _sb.Append(v ? "true" : "false");
            return this;
        }

        public SoakJson Add(string k, IEnumerable<string> list)
        {
            Key(k);
            _sb.Append('[');
            bool first = true;
            foreach (string s in list)
            {
                if (!first) _sb.Append(',');
                first = false;
                Str(_sb, s);
            }
            _sb.Append(']');
            return this;
        }

        public SoakJson Add(string k, IEnumerable<int> list)
        {
            Key(k);
            _sb.Append('[');
            bool first = true;
            foreach (int v in list)
            {
                if (!first) _sb.Append(',');
                first = false;
                _sb.Append(v.ToString(CultureInfo.InvariantCulture));
            }
            _sb.Append(']');
            return this;
        }

        /// <summary>A list of lists of strings (the offers, one list a screen).</summary>
        public SoakJson Add(string k, IEnumerable<IReadOnlyList<string>> lists)
        {
            Key(k);
            _sb.Append('[');
            bool first = true;
            foreach (IReadOnlyList<string> l in lists)
            {
                if (!first) _sb.Append(',');
                first = false;
                _sb.Append('[');
                for (int i = 0; i < l.Count; i++)
                {
                    if (i > 0) _sb.Append(',');
                    Str(_sb, l[i]);
                }
                _sb.Append(']');
            }
            _sb.Append(']');
            return this;
        }

        /// <summary>A string → number map.</summary>
        public SoakJson Add(string k, IEnumerable<KeyValuePair<string, long>> map)
        {
            Key(k);
            _sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, long> kv in map)
            {
                if (!first) _sb.Append(',');
                first = false;
                Str(_sb, kv.Key);
                _sb.Append(':').Append(kv.Value.ToString(CultureInfo.InvariantCulture));
            }
            _sb.Append('}');
            return this;
        }

        /// <summary>A nested object written by <paramref name="inner"/>.</summary>
        public SoakJson Add(string k, SoakJson inner)
        {
            Key(k);
            _sb.Append(inner);
            return this;
        }

        /// <summary>A list of nested objects.</summary>
        public SoakJson Add(string k, IEnumerable<SoakJson> list)
        {
            Key(k);
            _sb.Append('[');
            bool first = true;
            foreach (SoakJson o in list)
            {
                if (!first) _sb.Append(',');
                first = false;
                _sb.Append(o);
            }
            _sb.Append(']');
            return this;
        }

        public override string ToString() => _sb + "}";

        private static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20 || c > 0x7e) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
