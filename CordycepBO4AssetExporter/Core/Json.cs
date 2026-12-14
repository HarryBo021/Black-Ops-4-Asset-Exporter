using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>Ordered JSON object, written in the same 4-space style as the BO3 mod tools files.</summary>
    public sealed class JObj : IEnumerable<KeyValuePair<string, object>>
    {
        readonly List<KeyValuePair<string, object>> items = new List<KeyValuePair<string, object>>();

        public void Add(string key, object value) { items.Add(new KeyValuePair<string, object>(key, value)); }
        public int Count { get { return items.Count; } }

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() { return items.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return items.GetEnumerator(); }

        public override string ToString()
        {
            var sb = new StringBuilder();
            Write(sb, this, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        static void Indent(StringBuilder sb, int n) { sb.Append(' ', n * 4); }

        static void Write(StringBuilder sb, object v, int depth)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is string) { WriteString(sb, (string)v); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is int || v is long) { sb.Append(v.ToString()); return; }
            if (v is float) { sb.Append(((float)v).ToString("0.######", CultureInfo.InvariantCulture)); return; }

            var obj = v as JObj;
            if (obj != null)
            {
                sb.Append("{\n");
                for (int i = 0; i < obj.items.Count; i++)
                {
                    Indent(sb, depth + 1);
                    WriteString(sb, obj.items[i].Key);
                    sb.Append(": ");
                    Write(sb, obj.items[i].Value, depth + 1);
                    if (i < obj.items.Count - 1) sb.Append(',');
                    sb.Append('\n');
                }
                Indent(sb, depth); sb.Append('}');
                return;
            }

            var list = v as IList;
            if (list != null)
            {
                sb.Append("[\n");
                for (int i = 0; i < list.Count; i++)
                {
                    Indent(sb, depth + 1);
                    Write(sb, list[i], depth + 1);
                    if (i < list.Count - 1) sb.Append(',');
                    sb.Append('\n');
                }
                Indent(sb, depth); sb.Append(']');
                return;
            }

            WriteString(sb, v.ToString());
        }

        static void WriteString(StringBuilder sb, string s)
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
                    default: if (c < 0x20) sb.AppendFormat("\\u{0:x4}", (int)c); else sb.Append(c); break;
                }
            }
            sb.Append('"');
        }
    }
}
