using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ---- Collision maps: an xmodel's collision brushes / physics shapes, written back as the Radiant .map BO3 compiles them
    // from (share\raw\collmaps\<model>.map, the xmodel's "CollisionMap" key). BO4 keeps them in the xmodel (no collmap
    // pool), in the same structures as BO3 (measured 2026-10-22 against BO3's own compiled collmaps in zm_island and the
    // stock source .maps):
    //   XModel +0x60 -> Collmap[u8 count at +0x14d], 0x20 each {PhysGeomList*, u16 bone}
    //   PhysGeomList {u32 count, u32 contents, entries*}; entry 0x10 {brush*, PhysGeomInfo*} - one of the two is set
    //   brush (16-aligned) {cplane 0x14 planes*, vec3 verts*, mins, u32 contents, maxs, u16 axial material[6], u16 numVerts, u16 numPlanes}
    //     the 6 axial planes are implied by mins / maxs (BO3's cbrush_t the same), verts = each face's polygon corners
    //   PhysGeomInfo {int type, vec3 orientation[3], vec3 offset, vec3 halfLengths} (BO3's minus the brush pointer)
    //     type 1 box, 3 cylinder (half.x = half height, half.y = radius), 5 capsule
    // Contents use BO3's bits (clip 0x20430200, clip_physics 0x20000400...). The surface type isn't stored per brush - a
    // u16 index into a clip material list that isn't in the loaded data - so materials that need one (metal_clip...) take
    // the model's own materials' surface, and the .map says so.
    public sealed partial class Bo4AssetExporter
    {
        public const int XModelSize = 0x160;

        sealed class CollShape
        {
            public int Type;                   // 2 brush, 1 box, 3 cylinder, 4 large cylinder, 5 capsule
            public uint Contents;
            public int MaterialIndex = -1;     // brushes: BO4's clip material index
            public List<double[]> Planes = new List<double[]>(); // brushes: normal xyz + dist (axial ones included)
            public List<double[]> Verts = new List<double[]>();
            public double[] Axis = new double[9], Offset = new double[3], Half = new double[3];
        }

        sealed class CollData { public int Bone = 0xffff; public uint Contents; public List<CollShape> Shapes = new List<CollShape>(); }

        // the xmodel's collmap, or null (no collision brushes / shapes)
        CollData ReadCollmap(long model)
        {
            // XModel +0x60: the collmaps, u8 count at +0x14d, 0x20 each (+0x00 PhysGeomList*, +0x08 u16 bone) - the game's own
            // reader reads them from there. (This used to look past the +0x48 block for the next pointer: that block is shared
            // between models, so it found another model's collision.)
            var x = Read(model, XModelSize);
            int collmaps = x.Byte(0x14d);
            long list = x.Ptr(0x60);
            if (collmaps <= 0 || !Plausible(list)) return null;
            var b = Read(list, collmaps * 0x20);
            for (int o = 0; o < collmaps * 0x20; o += 0x20)
            {
                long gl = b.Ptr(o);
                if (!Plausible(gl)) continue;
                Block g;
                try { g = Read(gl, 0x10); } catch (Exception) { continue; }
                int count = g.Int(0); uint contents = g.UInt(4); long entries = g.Ptr(8);
                if (count <= 0 || count > 512 || (contents >> 28) != 2 || !Plausible(entries)) continue;
                var data = new CollData { Contents = contents, Bone = b.UShort(o + 8) };
                var e = Read(entries, count * 0x10);
                for (int i = 0; i < count; i++)
                {
                    long brush = e.Ptr(i * 0x10), geom = e.Ptr(i * 0x10 + 8);
                    if (Plausible(brush)) data.Shapes.Add(ReadCollBrush(brush));
                    else if (Plausible(geom)) data.Shapes.Add(ReadCollGeom(geom, contents));
                }
                return data.Shapes.Count > 0 ? data : null;
            }
            return null;
        }

        CollShape ReadCollBrush(long p)
        {
            var br = Read(p, 0x3c);
            var s = new CollShape { Type = 2, Contents = br.UInt(0x1c), MaterialIndex = br.UShort(0x2c) };
            double[] mins = { br.Float(0x10), br.Float(0x14), br.Float(0x18) }, maxs = { br.Float(0x20), br.Float(0x24), br.Float(0x28) };
            for (int k = 0; k < 3; k++)
            {
                var n = new double[4]; n[k] = 1; n[3] = maxs[k]; s.Planes.Add(n);
                var m = new double[4]; m[k] = -1; m[3] = -mins[k]; s.Planes.Add(m);
            }
            int nv = br.UShort(0x38), np = br.UShort(0x3a);
            if (np > 0 && np < 1024 && Plausible(br.Ptr(0)))
            {
                var pl = Read(br.Ptr(0), np * 0x14);
                for (int k = 0; k < np; k++) s.Planes.Add(new double[] { pl.Float(k * 0x14), pl.Float(k * 0x14 + 4), pl.Float(k * 0x14 + 8), pl.Float(k * 0x14 + 12) });
            }
            if (nv > 0 && nv < 8192 && Plausible(br.Ptr(8)))
            {
                var vv = Read(br.Ptr(8), nv * 12);
                for (int k = 0; k < nv; k++) s.Verts.Add(new double[] { vv.Float(k * 12), vv.Float(k * 12 + 4), vv.Float(k * 12 + 8) });
            }
            return s;
        }

        CollShape ReadCollGeom(long p, uint contents)
        {
            var g = Read(p, 0x40);
            var s = new CollShape { Type = g.Int(0), Contents = contents };
            for (int k = 0; k < 9; k++) s.Axis[k] = g.Float(4 + k * 4);
            for (int k = 0; k < 3; k++) { s.Offset[k] = g.Float(0x28 + k * 4); s.Half[k] = g.Float(0x34 + k * 4); }
            return s;
        }

        /// <summary>Whether a loaded xmodel has collision brushes / shapes (listed as a COLLMAP).</summary>
        public bool HasCollmap(long model)
        {
            try { return ReadCollmap(model) != null; } catch (Exception) { return false; }
        }

        string DescribeCollmap(long model)
        {
            var c = ReadCollmap(model);
            if (c == null) return "no collision";
            var kinds = c.Shapes.GroupBy(s => s.Type).Select(g => g.Count() + " " + CollTypeName(g.Key) + (g.Count() == 1 ? "" : g.Key == 2 || g.Key == 1 ? "es" : "s"));
            return string.Join(", ", kinds) + ", " + ClipMaterialFor(c.Contents, null) + (c.Bone != 0xffff ? ", bone " + c.Bone : "");
        }

        static string CollTypeName(int type)
        {
            switch (type) { case 1: return "box"; case 2: return "brush"; case 3: case 4: return "cylinder"; case 5: return "capsule"; case 6: return "point"; default: return "shape type " + type; }
        }

        // ------------------------------------------------------------------ BO3 clip materials

        // name -> contents / surface type (dictionaries\bo3_clip_materials.tsv: BO3's stock clip materials with the contents
        // their GDT clip keys compile to - bits worked out against BO3's compiled maps, see the file's header)
        static List<Tuple<string, uint, string>> bo3ClipMaterials;

        static List<Tuple<string, uint, string>> Bo3ClipMaterials
        {
            get
            {
                if (bo3ClipMaterials != null) return bo3ClipMaterials;
                var l = new List<Tuple<string, uint, string>>();
                try
                {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_clip_materials.tsv");
                    if (File.Exists(path))
                        foreach (var line in File.ReadLines(path))
                        {
                            if (line.StartsWith("//")) continue;
                            var p = line.Split('\t');
                            uint ct;
                            if (p.Length >= 2 && uint.TryParse(p[1].Replace("0x", ""), NumberStyles.HexNumber, null, out ct))
                                l.Add(Tuple.Create(p[0], ct, p.Length > 2 ? p[2] : ""));
                        }
                }
                catch (IOException) { }
                if (l.Count == 0) // the common ones, if the file is missing
                    foreach (var t in new[] { Tuple.Create("clip", 0x20430200u, ""), Tuple.Create("clip_physics", 0x20000400u, ""), Tuple.Create("clip_nosight", 0x20431640u, ""),
                        Tuple.Create("clip_player", 0x20010000u, ""), Tuple.Create("clip_player_playervehicle", 0x20050000u, ""), Tuple.Create("clip_full", 0x204336c0u, "") })
                        l.Add(t);
                // plain names first among equals (clip before glass_clip_car, clip_nosight before clip_nosight_nothing)
                return bo3ClipMaterials = l.OrderBy(m => m.Item1.Length).ThenBy(m => m.Item1).ToList();
            }
        }

        // the clip bits BO3's materials set (anything else BO4 adds has no BO3 key)
        static uint ClipBits { get { return Bo3ClipMaterials.Aggregate(0u, (a, m) => a | m.Item2) & ~0x20000000u; } }

        // The stock BO3 clip material for these contents: exact bits with the model's surface, else with no surface, else any
        // surface; with no exact match the closest (fewest differing bits, blocking at least as much first) - exact = false
        static string ClipMaterialFor(uint contents, string surface, out bool exact)
        {
            var same = Bo3ClipMaterials.Where(m => m.Item2 == contents).ToList();
            var pick = (!string.IsNullOrEmpty(surface) ? same.FirstOrDefault(m => m.Item3 == surface) : null) ?? same.FirstOrDefault(m => m.Item3 == "") ?? same.FirstOrDefault();
            exact = pick != null;
            if (pick != null) return pick.Item1;
            uint known = contents & (ClipBits | 0x20000000u);
            var near = Bo3ClipMaterials.OrderBy(m => BitCount(m.Item2 ^ known)).ThenBy(m => (m.Item2 & known) == known ? 0 : 1)
                .ThenBy(m => m.Item3 == (surface ?? "") ? 0 : m.Item3 == "" ? 1 : 2).FirstOrDefault();
            return near != null ? near.Item1 : "clip";
        }

        static string ClipMaterialFor(uint contents, string surface) { bool exact; return ClipMaterialFor(contents, surface, out exact); }

        static int BitCount(uint v) { int n = 0; while (v != 0) { n += (int)(v & 1); v >>= 1; } return n; }

        // whether BO3 has these contents as surface-typed materials (metal_clip...) - then the model's surface decides
        static bool ClipNeedsSurface(uint contents)
        {
            return Bo3ClipMaterials.Any(m => m.Item2 == contents && m.Item3 != "");
        }

        // the most common surface type of the model's own materials (BO4 material surface bits)
        string ModelSurface(long model)
        {
            var counts = new Dictionary<string, int>();
            foreach (long m in ModelMaterials(model))
            {
                string s;
                try { s = SurfaceTypeName(Read(m, MaterialSize)); } catch (Exception) { continue; }
                if (s == "<none>" || s == "defaultsurface") continue;
                int n; counts.TryGetValue(s, out n); counts[s] = n + 1;
            }
            return counts.Count == 0 ? null : counts.OrderByDescending(k => k.Value).First().Key;
        }

        // ------------------------------------------------------------------ .map writer

        static string MapNum(double v) { v = Math.Round(v, 4); return (v == 0 ? 0 : v).ToString("0.####", CultureInfo.InvariantCulture); }
        static string MapPoint(double[] p) { return "( " + MapNum(p[0]) + " " + MapNum(p[1]) + " " + MapNum(p[2]) + " )"; }
        static double[] Sub(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        static double[] Cross(double[] a, double[] b) { return new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] }; }
        static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
        static double Len(double[] a) { return Math.Sqrt(Dot(a, a)); }
        static string MapGuid() { return "{" + Guid.NewGuid().ToString().ToUpperInvariant() + "}"; }

        /// <summary>The xmodel's collision as BO3's collmap .map (share\raw\collmaps\&lt;model&gt;.map).</summary>
        public string ExportCollmap(long model, string modelName)
        {
            var c = ReadCollmap(model);
            if (c == null) throw new InvalidOperationException("the model has no collision brushes or shapes");
            string surface = null; bool surfaceRead = false;
            var sb = new StringBuilder();
            sb.Append("iwmap 4\n\"script_startingnumber\" 0\n\"000_Global\" flags  active\n\"The Map\" flags expanded \n");
            sb.Append("// BO4 collision of " + modelName + (c.Bone != 0xffff ? " (on bone " + c.Bone + ")" : "") + "\n");
            sb.Append("// entity 0\n{\n\"classname\" \"worldspawn\"\n");
            int n = 0;
            foreach (var s in c.Shapes)
            {
                uint contents = s.Type == 2 ? s.Contents : c.Contents;
                if ((contents & ClipBits) == 0)
                {
                    sb.Append("// shape " + n++ + ": BO4 " + CollTypeName(s.Type) + " with no clip flags (contents 0x" + contents.ToString("x8") + ") - blocks nothing BO3 has a key for, left out\n");
                    continue;
                }
                string mat, note = "";
                bool exact;
                if (ClipNeedsSurface(contents))
                {
                    if (!surfaceRead) { surface = ModelSurface(model); surfaceRead = true; }
                    mat = ClipMaterialFor(contents, surface, out exact);
                    note = " - surface " + (surface ?? "none") + " from the model's materials (BO4 only keeps a clip material index" + (s.MaterialIndex >= 0 ? " " + s.MaterialIndex : "") + ")";
                }
                else mat = ClipMaterialFor(contents, null, out exact);
                if (!exact) note += " - BO4 clip flags 0x" + contents.ToString("x8") + " have no exact BO3 material, closest used";
                switch (s.Type)
                {
                    case 2: WriteCollBrush(sb, n++, s.Planes, s.Verts, mat, note); break;
                    case 1: WriteCollBrush(sb, n++, BoxPlanes(s), BoxCorners(s), mat, note + " (BO4 physics box)"); break;
                    case 3: case 4: case 5:
                    {
                        // BO3 has cylinders, not capsules: a capsule becomes the cylinder around it (caps included)
                        double half = s.Half[0] + (s.Type == 5 ? s.Half[1] : 0), radius = s.Half[1];
                        sb.Append("// brush " + n++ + (s.Type == 5 ? " - BO4 capsule written as the cylinder around it" : "") + note + "\n");
                        sb.Append("  {\n    guid \"" + MapGuid() + "\"\n    physics_cylinder\n    {\n      ");
                        sb.Append(string.Join(" ", new[] { s.Axis[0], s.Axis[1], s.Axis[2], s.Offset[0], s.Offset[1], s.Offset[2], half * 2, radius }.Select(v => v.ToString("0.000000", CultureInfo.InvariantCulture))));
                        sb.Append("\n    }\n    matName " + mat + "\n  }\n");
                        break;
                    }
                    default: sb.Append("// shape " + n++ + ": BO4 " + CollTypeName(s.Type) + " - no BO3 equivalent, left out\n"); break;
                }
            }
            sb.Append("}\n// entity 1\n{\n\"origin\" \"0 0 0\"\n\"model\" \"" + modelName + "\"\n\"classname\" \"misc_model\"\n}\n");
            return sb.ToString().Replace("\n", "\r\n");
        }

        // a brush: every plane with 3+ of its corners on it is a face, written as three of those corners ordered so
        // (p3-p1)x(p2-p1) is the outward normal (Radiant's convention - checked against stock collmaps)
        static void WriteCollBrush(StringBuilder sb, int index, List<double[]> planes, List<double[]> verts, string mat, string note)
        {
            sb.Append("// brush " + index + note + "\n{\n guid \"" + MapGuid() + "\"\n");
            var done = new List<double[]>();
            foreach (var p in planes)
            {
                double[] nrm = { p[0], p[1], p[2] };
                if (Len(nrm) < 0.5 || done.Any(d => Dot(d, nrm) > 0.9999 && Math.Abs(d[3] - p[3]) < 0.01)) continue;
                var on = verts.Where(v => Math.Abs(Dot(nrm, v) - p[3]) < 0.02).ToList();
                if (on.Count < 3) continue;
                double[] b1 = on[0], b2 = on[1], b3 = on[2]; double best = -1;
                for (int u = 0; u < on.Count; u++) for (int v = u + 1; v < on.Count; v++) for (int w = v + 1; w < on.Count; w++)
                {
                    double ar = Len(Cross(Sub(on[v], on[u]), Sub(on[w], on[u])));
                    if (ar > best) { best = ar; b1 = on[u]; b2 = on[v]; b3 = on[w]; }
                }
                if (best < 1e-3) continue;
                if (Dot(Cross(Sub(b3, b1), Sub(b2, b1)), nrm) < 0) { var t = b2; b2 = b3; b3 = t; }
                sb.Append(" " + MapPoint(b1) + " " + MapPoint(b2) + " " + MapPoint(b3) + " " + mat + " 64 64 0 0 0 0 lightmap_gray 16384 16384 0 0 0 0\n");
                done.Add(new[] { nrm[0], nrm[1], nrm[2], p[3] });
            }
            sb.Append("}\n");
        }

        // an oriented box (BO4 physics box): its 8 corners and 6 planes
        static List<double[]> BoxCorners(CollShape s)
        {
            var l = new List<double[]>();
            for (int i = 0; i < 8; i++)
            {
                double sx = (i & 1) != 0 ? 1 : -1, sy = (i & 2) != 0 ? 1 : -1, sz = (i & 4) != 0 ? 1 : -1;
                var p = new double[3];
                for (int k = 0; k < 3; k++) p[k] = s.Offset[k] + s.Axis[k] * s.Half[0] * sx + s.Axis[3 + k] * s.Half[1] * sy + s.Axis[6 + k] * s.Half[2] * sz;
                l.Add(p);
            }
            return l;
        }

        static List<double[]> BoxPlanes(CollShape s)
        {
            var l = new List<double[]>();
            for (int a = 0; a < 3; a++)
                foreach (int sign in new[] { 1, -1 })
                {
                    double[] nrm = { s.Axis[a * 3] * sign, s.Axis[a * 3 + 1] * sign, s.Axis[a * 3 + 2] * sign };
                    l.Add(new[] { nrm[0], nrm[1], nrm[2], Dot(nrm, s.Offset) + s.Half[a] });
                }
            return l;
        }
    }
}
