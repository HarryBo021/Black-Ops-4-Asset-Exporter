using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// A Maya scene read without Maya (conversion rigs: people only have the .mb / .ma): the nodes a rig is made of - joints,
    /// transforms, constraints - with the attributes they set, and the scene's connections. Everything else (meshes, skin
    /// clusters, shaders, plugin nodes) is skipped.
    /// Maya binary (.mb) is IFF: groups "FOR4"/"FOR8" (+ "LIS"/"CAT"/"PROP") and data chunks. Maya 2014+ writes the 64-bit
    /// form (FOR8): tag, 4 pad bytes, u64 big-endian size; older Maya FOR4: tag, u32 size. A group's data starts with its 4-byte
    /// form type (a node type: JOIN joint, XFRM transform, DPAR parentConstraint...); its chunks follow, each padded to 8 (FOR8)
    /// / 4 (FOR4) bytes from its data start - groups themselves aren't padded. A node's CREA chunk is a flag byte, its name, its
    /// parent's name (DAG nodes), then its uuid; each set attribute is a chunk (DBLE / DBL3 / FLGS...) of "attr\0", a flag byte
    /// and big-endian values. The connections are a CONN group (in a LIS CONS list) of CWFL chunks: a flag byte, "src.plug\0", "dst.plug\0".
    /// Angles are stored in radians, lengths in centimetres. Maya ASCII (.ma) is MEL: createNode / setAttr / connectAttr, in
    /// the units its currentUnit line names. Verified 2026-10-28 against Maya 2018's own world matrices (Blak's rig as Maya
    /// 2016 .mb, re-saved as Maya 2018 .mb / .ma, and a test scene with every constraint type).
    /// </summary>
    public sealed class MayaScene
    {
        public sealed class Node
        {
            public string Type, Name, Parent;
            /// <summary>Attribute (short name, as the file sets it: "t", "jo", "tg[0].tot") -> its values; angles in degrees.</summary>
            public readonly Dictionary<string, double[]> Attrs = new Dictionary<string, double[]>(StringComparer.Ordinal);

            public double[] Get(string attr, params double[] fallback)
            {
                double[] v;
                return Attrs.TryGetValue(attr, out v) && v.Length >= fallback.Length ? v : fallback;
            }

            public override string ToString() { return Type + " " + Name; }
        }

        public readonly List<Node> Nodes = new List<Node>();
        /// <summary>Source plug -> destination plug ("src_arm.pm" -> "par_parentConstraint1.tg[0].tpm").</summary>
        public readonly List<KeyValuePair<string, string>> Connections = new List<KeyValuePair<string, string>>();
        public string Version = "";

        // the node types a rig needs: .mb form type -> Maya node type
        static readonly Dictionary<string, string> MbTypes = new Dictionary<string, string>
        {
            { "JOIN", "joint" }, { "XFRM", "transform" }, { "DPAR", "parentConstraint" }, { "DPTC", "pointConstraint" },
            { "DORC", "orientConstraint" }, { "DSCC", "scaleConstraint" }, { "DAMC", "aimConstraint" },
        };

        // angle attributes (stored in radians in .mb, in the file's angle unit in .ma) - kept in degrees
        static readonly HashSet<string> AngleAttrs = new HashSet<string> { "r", "jo", "ra", "o", "lr", "rsrr", "tor", "rx", "ry", "rz", "jox", "joy", "joz", "rax", "ray", "raz", "ox", "oy", "oz", "torx", "tory", "torz" };

        static bool IsAngle(string attr)
        {
            int dot = attr.LastIndexOf('.');
            return AngleAttrs.Contains(dot >= 0 ? attr.Substring(dot + 1) : attr);
        }

        public static MayaScene Load(string path)
        {
            var b = File.ReadAllBytes(path);
            if (b.Length >= 4 && (Tag(b, 0) == "FOR8" || Tag(b, 0) == "FOR4")) return ReadBinary(b);
            return ReadAscii(Encoding.UTF8.GetString(b));
        }

        public Node Find(string name) { return Nodes.FirstOrDefault(n => n.Name == name); }

        // ------------------------------------------------------------------ .mb
        static string Tag(byte[] b, long o) { return Encoding.ASCII.GetString(b, (int)o, 4); }

        static MayaScene ReadBinary(byte[] b)
        {
            var s = new MayaScene();
            bool wide = Tag(b, 0) == "FOR8";
            s.Walk(b, 0, b.Length, wide, null);
            return s;
        }

        long Size(byte[] b, long o, bool wide)
        {
            long v = 0;
            int n = wide ? 8 : 4;
            for (int i = 0; i < n; i++) v = v << 8 | b[o + i];
            return v;
        }

        void Walk(byte[] b, long o, long end, bool wide, Node node)
        {
            int head = wide ? 16 : 8, align = wide ? 8 : 4;
            while (o + head <= end)
            {
                string tag = Tag(b, o);
                long size = Size(b, o + (wide ? 8 : 4), wide), data = o + head;
                if (size < 0 || data + size > b.Length) return;
                bool group = tag.StartsWith("FOR") || tag.StartsWith("LIS") || tag.StartsWith("CAT") || tag.StartsWith("PRO");
                if (group)
                {
                    string form = Tag(b, data);
                    string type;
                    if (form == "CONN" || form == "CONS" || form == "Maya" || form == "HEAD") Walk(b, data + 4, data + size, wide, null);
                    else if (MbTypes.TryGetValue(form, out type))
                    {
                        var n = new Node { Type = type };
                        Walk(b, data + 4, data + size, wide, n);
                        if (n.Name != null) Nodes.Add(n);
                    }
                    // other node types (meshes, shaders, plugin nodes...) aren't read
                    o = data + size;
                    continue;
                }
                if (tag == "VERS") Version = CStr(b, data, out _);
                else if (tag == "CWFL" && size > 2)
                {
                    int p; string src = CStr(b, data + 1, out p), dst = CStr(b, p, out p);
                    Connections.Add(new KeyValuePair<string, string>(src, dst));
                }
                else if (node != null && tag == "CREA")
                {
                    int p; node.Name = CStr(b, data + 1, out p);
                    if (p < data + size && b[p] != 0 && node.Type != null) { string par = CStr(b, p, out p); node.Parent = par.Length > 0 ? Short(par) : null; }
                    node.Name = Short(node.Name);
                }
                else if (node != null && (tag == "DBLE" || tag == "DBL2" || tag == "DBL3" || tag == "DBL4" || tag == "FLT2" || tag == "FLT3" || tag == "FLGS" || tag == "MATR"))
                {
                    int p; string attr = CStr(b, data, out p);
                    p++; // flag byte
                    int width = tag.StartsWith("FLT") ? 4 : 8;
                    long stop = data + size;
                    var vals = new List<double>();
                    if (tag != "FLGS" && tag != "MATR")
                        for (long q = p; q + width <= stop; q += width) vals.Add(width == 8 ? BeDouble(b, q) : BeFloat(b, q));
                    if (vals.Count > 0)
                    {
                        if (IsAngle(attr)) for (int i = 0; i < vals.Count; i++) vals[i] *= 180 / Math.PI;
                        node.Attrs[attr.StartsWith(".") ? attr.Substring(1) : attr] = vals.ToArray();
                    }
                }
                o = data + (size + align - 1) / align * align;
            }
        }

        static string CStr(byte[] b, long o, out int next)
        {
            int e = (int)o;
            while (e < b.Length && b[e] != 0) e++;
            next = e + 1;
            return Encoding.UTF8.GetString(b, (int)o, e - (int)o);
        }

        static double BeDouble(byte[] b, long o) { var t = new byte[8]; for (int i = 0; i < 8; i++) t[i] = b[o + 7 - i]; return BitConverter.ToDouble(t, 0); }
        static double BeFloat(byte[] b, long o) { var t = new byte[4]; for (int i = 0; i < 4; i++) t[i] = b[o + 3 - i]; return BitConverter.ToSingle(t, 0); }

        // a DAG path or name -> the node's own name ("|Joints|t7:tag_view" -> "t7:tag_view")
        static string Short(string n) { int bar = n.LastIndexOf('|'); return bar >= 0 ? n.Substring(bar + 1) : n; }

        // ------------------------------------------------------------------ .ma
        static readonly Regex Statement = new Regex("(\"(?:[^\"\\\\]|\\\\.)*\"|[^;\"])+;", RegexOptions.Compiled);
        static readonly Regex Token = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"|(\\S+)", RegexOptions.Compiled);

        static MayaScene ReadAscii(string text)
        {
            var s = new MayaScene();
            double lin = 1, ang = 1; // to cm / degrees
            Node cur = null;
            foreach (Match st in Statement.Matches(text))
            {
                var tok = Token.Matches(st.Value.TrimEnd(';')).Cast<Match>().Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToList();
                if (tok.Count == 0) continue;
                switch (tok[0])
                {
                    case "requires":
                        if (tok.Count >= 3 && tok[1] == "maya") s.Version = tok[2];
                        break;
                    case "currentUnit":
                        for (int i = 1; i + 1 < tok.Count; i++)
                        {
                            if (tok[i] == "-l") lin = LinearUnit(tok[i + 1]);
                            if (tok[i] == "-a") ang = tok[i + 1].StartsWith("rad") ? 180 / Math.PI : 1;
                        }
                        break;
                    case "createNode":
                    {
                        cur = new Node { Type = tok[1] };
                        for (int i = 2; i + 1 < tok.Count; i++)
                        {
                            if (tok[i] == "-n") cur.Name = Short(tok[i + 1]);
                            if (tok[i] == "-p") cur.Parent = Short(tok[i + 1]);
                        }
                        if (cur.Name != null && MbTypes.ContainsValue(cur.Type)) s.Nodes.Add(cur); else cur = null;
                        break;
                    }
                    case "select": case "rename": case "lockNode": case "addAttr": case "relationship": case "fileInfo": case "file":
                        if (tok[0] == "select") cur = null;
                        break;
                    case "setAttr":
                        if (cur != null) SetAttr(cur, tok, lin, ang);
                        break;
                    case "connectAttr":
                    {
                        var plugs = tok.Skip(1).Where(t => !t.StartsWith("-")).ToList();
                        if (plugs.Count >= 2) s.Connections.Add(new KeyValuePair<string, string>(plugs[0], plugs[1]));
                        break;
                    }
                }
            }
            return s;
        }

        static double LinearUnit(string u)
        {
            switch (u)
            {
                case "mm": case "millimeter": return 0.1;
                case "m": case "meter": return 100;
                case "in": case "inch": return 2.54;
                case "ft": case "foot": return 30.48;
                case "yd": case "yard": return 91.44;
                default: return 1; // cm
            }
        }

        // setAttr [-k on -s 2 ...] ".attr" [-type "double3"] values...
        static void SetAttr(Node n, List<string> tok, double lin, double ang)
        {
            int i = 1;
            while (i < tok.Count && tok[i].StartsWith("-") && !IsNumber(tok[i])) i += tok[i] == "-type" ? 2 : FlagArgs(tok[i]) + 1;
            if (i >= tok.Count) return;
            string attr = tok[i++];
            if (!attr.StartsWith(".")) return;
            attr = attr.Substring(1);
            var vals = new List<double>();
            for (; i < tok.Count; i++)
            {
                if (tok[i] == "-type") { i++; continue; }
                double v;
                if (double.TryParse(tok[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) vals.Add(v);
                else if (tok[i] == "yes" || tok[i] == "on" || tok[i] == "true") vals.Add(1);
                else if (tok[i] == "no" || tok[i] == "off" || tok[i] == "false") vals.Add(0);
            }
            if (vals.Count == 0 || attr.Contains(":")) return; // ranges (".tg[0:1]") aren't needed
            string leaf = attr.Substring(attr.LastIndexOf('.') + 1);
            double scale = IsAngle(attr) ? ang : leaf == "t" || leaf == "tx" || leaf == "ty" || leaf == "tz" || leaf == "tot" || leaf == "totx" || leaf == "toty" || leaf == "totz" || leaf == "rst" ? lin : 1;
            n.Attrs[attr] = vals.Select(v => v * scale).ToArray();
        }

        static bool IsNumber(string t) { double v; return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        // setAttr flags that take a value ("-s 2", "-l on"...); the rest are switches
        static int FlagArgs(string f)
        {
            switch (f) { case "-s": case "-size": case "-k": case "-keyable": case "-l": case "-lock": case "-cb": case "-channelBox": return 1; default: return 0; }
        }
    }
}
