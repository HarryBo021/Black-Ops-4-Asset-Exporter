using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// A conversion rig (e.g. Blak's T8 -> T7 rig): a Maya scene in which one skeleton (the target, e.g. "t7:" joints) is
    /// constrained to another (the source, the BO4 joints an anim drives). Read from the .mb / .ma itself (MayaScene - no
    /// Maya needed): the target joints with their rest pose, and each constraint (parent / point / orient) with its source
    /// joints, weights and offsets. Exporting an anim through it evaluates the source skeleton per frame, drives the target
    /// joints through the constraints (the rest follow their parent), and writes the anim on the target skeleton.
    /// Maya's matrices (row vectors): joint = S * RA * R(ro) * JO * IS * T, transform = S * -RP * RA * R * RP * RPT * T;
    /// constraints: parent = offset(tor, tot) * target world, point = target world position + offset, orient = offset * target
    /// world rotation. Centimetres in the scene, inches here.
    /// </summary>
    public sealed class ConversionRig
    {
        public sealed class Joint
        {
            public string Name;      // without the namespace ("j_elbow_le")
            public string FullName;  // as in the scene ("t7:j_elbow_le")
            public int Parent = -1;
            public double[] World;   // rest, 4x4 row-major (row vectors), inches
            public double[] Local;   // rest, relative to the parent
            public Drive Driver;
        }

        public sealed class Drive
        {
            public string Type;                       // parentConstraint / pointConstraint / orientConstraint
            public List<string> Sources = new List<string>(); // source joint names (no namespace)
            public List<string> SourceNodes = new List<string>(); // as in the scene
            public List<double> Weights = new List<double>();
            public List<double[]> Offsets = new List<double[]>(); // per source, 4x4 (parent: tor / tot; orient: o)
            public double[] PointOffset;              // point constraint offset (inches)
            public bool Translate, Rotate;
        }

        public string Name, File, TargetNamespace;
        public List<Joint> Joints = new List<Joint>();
        /// <summary>The rig's own source skeleton (e.g. Blak's T8 viewarms: the joints its constraints follow, with everything
        /// in their hierarchy outside the target namespace) - the anims play on this, so no BO4 arms model is needed.</summary>
        public List<Bo4AssetExporter.ModelBone> SourceBones = new List<Bo4AssetExporter.ModelBone>();
        /// <summary>A model parented straight to a target joint the source skeleton has no joint of that name for: its root
        /// bone -> that target joint (set from the Animations tab's rows).</summary>
        public Dictionary<string, string> Attach = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>How the target joints are shown (their namespace, e.g. "t7:tag_weapon_right").</summary>
        public string Display(string name) { return TargetNamespace.Length > 0 ? TargetNamespace + ":" + name : name; }
        public List<string> Notes = new List<string>();

        const double Cm = 2.54;

        // ------------------------------------------------------------------ Maya matrices (row-major, row vectors)

        public static double[] Identity() { return new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }; }

        public static double[] Mul(double[] a, double[] b)
        {
            var r = new double[16];
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                {
                    double s = 0;
                    for (int k = 0; k < 4; k++) s += a[i * 4 + k] * b[k * 4 + j];
                    r[i * 4 + j] = s;
                }
            return r;
        }

        static double[] Translate(double x, double y, double z) { var m = Identity(); m[12] = x; m[13] = y; m[14] = z; return m; }
        static double[] Scale(double x, double y, double z) { var m = Identity(); m[0] = x; m[5] = y; m[10] = z; return m; }

        static double[] Rot(int axis, double deg)
        {
            double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            var m = Identity();
            if (axis == 0) { m[5] = c; m[6] = s; m[9] = -s; m[10] = c; }
            else if (axis == 1) { m[0] = c; m[2] = -s; m[8] = s; m[10] = c; }
            else { m[0] = c; m[1] = s; m[4] = -s; m[5] = c; }
            return m;
        }

        // rotate order: 0 xyz, 1 yzx, 2 zxy, 3 xzy, 4 yxz, 5 zyx (the first axis is applied first)
        static readonly int[][] Orders = { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 2, 1, 0 } };

        public static double[] Euler(double[] deg, int order)
        {
            var o = Orders[Math.Max(0, Math.Min(5, order))];
            return Mul(Mul(Rot(o[0], deg[o[0]]), Rot(o[1], deg[o[1]])), Rot(o[2], deg[o[2]]));
        }

        public static double[] Inverse(double[] m)
        {
            // rigid-ish inverse: general 4x4 by cofactors
            var inv = new double[16];
            inv[0] = m[5] * m[10] * m[15] - m[5] * m[11] * m[14] - m[9] * m[6] * m[15] + m[9] * m[7] * m[14] + m[13] * m[6] * m[11] - m[13] * m[7] * m[10];
            inv[4] = -m[4] * m[10] * m[15] + m[4] * m[11] * m[14] + m[8] * m[6] * m[15] - m[8] * m[7] * m[14] - m[12] * m[6] * m[11] + m[12] * m[7] * m[10];
            inv[8] = m[4] * m[9] * m[15] - m[4] * m[11] * m[13] - m[8] * m[5] * m[15] + m[8] * m[7] * m[13] + m[12] * m[5] * m[11] - m[12] * m[7] * m[9];
            inv[12] = -m[4] * m[9] * m[14] + m[4] * m[10] * m[13] + m[8] * m[5] * m[14] - m[8] * m[6] * m[13] - m[12] * m[5] * m[10] + m[12] * m[6] * m[9];
            inv[1] = -m[1] * m[10] * m[15] + m[1] * m[11] * m[14] + m[9] * m[2] * m[15] - m[9] * m[3] * m[14] - m[13] * m[2] * m[11] + m[13] * m[3] * m[10];
            inv[5] = m[0] * m[10] * m[15] - m[0] * m[11] * m[14] - m[8] * m[2] * m[15] + m[8] * m[3] * m[14] + m[12] * m[2] * m[11] - m[12] * m[3] * m[10];
            inv[9] = -m[0] * m[9] * m[15] + m[0] * m[11] * m[13] + m[8] * m[1] * m[15] - m[8] * m[3] * m[13] - m[12] * m[1] * m[11] + m[12] * m[3] * m[9];
            inv[13] = m[0] * m[9] * m[14] - m[0] * m[10] * m[13] - m[8] * m[1] * m[14] + m[8] * m[2] * m[13] + m[12] * m[1] * m[10] - m[12] * m[2] * m[9];
            inv[2] = m[1] * m[6] * m[15] - m[1] * m[7] * m[14] - m[5] * m[2] * m[15] + m[5] * m[3] * m[14] + m[13] * m[2] * m[7] - m[13] * m[3] * m[6];
            inv[6] = -m[0] * m[6] * m[15] + m[0] * m[7] * m[14] + m[4] * m[2] * m[15] - m[4] * m[3] * m[14] - m[12] * m[2] * m[7] + m[12] * m[3] * m[6];
            inv[10] = m[0] * m[5] * m[15] - m[0] * m[7] * m[13] - m[4] * m[1] * m[15] + m[4] * m[3] * m[13] + m[12] * m[1] * m[7] - m[12] * m[3] * m[5];
            inv[14] = -m[0] * m[5] * m[14] + m[0] * m[6] * m[13] + m[4] * m[1] * m[14] - m[4] * m[2] * m[13] - m[12] * m[1] * m[6] + m[12] * m[2] * m[5];
            inv[3] = -m[1] * m[6] * m[11] + m[1] * m[7] * m[10] + m[5] * m[2] * m[11] - m[5] * m[3] * m[10] - m[9] * m[2] * m[7] + m[9] * m[3] * m[6];
            inv[7] = m[0] * m[6] * m[11] - m[0] * m[7] * m[10] - m[4] * m[2] * m[11] + m[4] * m[3] * m[10] + m[8] * m[2] * m[7] - m[8] * m[3] * m[6];
            inv[11] = -m[0] * m[5] * m[11] + m[0] * m[7] * m[9] + m[4] * m[1] * m[11] - m[4] * m[3] * m[9] - m[8] * m[1] * m[7] + m[8] * m[3] * m[5];
            inv[15] = m[0] * m[5] * m[10] - m[0] * m[6] * m[9] - m[4] * m[1] * m[10] + m[4] * m[2] * m[9] + m[8] * m[1] * m[6] - m[8] * m[2] * m[5];
            double det = m[0] * inv[0] + m[1] * inv[4] + m[2] * inv[8] + m[3] * inv[12];
            if (Math.Abs(det) < 1e-12) return Identity();
            for (int i = 0; i < 16; i++) inv[i] /= det;
            return inv;
        }

        /// <summary>A node's local matrix from its attributes (cm, as Maya stores it).</summary>
        public static double[] LocalMatrix(MayaScene.Node n, MayaScene.Node parent)
        {
            var t = n.Get("t", 0, 0, 0); var r = n.Get("r", 0, 0, 0); var s = n.Get("s", 1, 1, 1); var ra = n.Get("ra", 0, 0, 0);
            Comp(n, "t", t); Comp(n, "r", r); Comp(n, "s", s); Comp(n, "ra", ra);
            int ro = (int)n.Get("ro", 0)[0];
            var m = Mul(Mul(Scale(s[0], s[1], s[2]), Euler(ra, 0)), Euler(r, ro));
            if (n.Type == "joint")
            {
                var jo = n.Get("jo", 0, 0, 0); Comp(n, "jo", jo);
                m = Mul(m, Euler(jo, 0));
                bool ssc = n.Get("ssc", 1)[0] != 0;
                if (ssc && parent != null && parent.Type == "joint")
                {
                    var ps = parent.Get("s", 1, 1, 1); Comp(parent, "s", ps);
                    m = Mul(m, Scale(1 / ps[0], 1 / ps[1], 1 / ps[2]));
                }
                return Mul(m, Translate(t[0], t[1], t[2]));
            }
            var rp = n.Get("rp", 0, 0, 0); var rpt = n.Get("rpt", 0, 0, 0);
            m = Mul(Mul(Mul(Scale(s[0], s[1], s[2]), Translate(-rp[0], -rp[1], -rp[2])), Mul(Euler(ra, 0), Euler(r, ro))), Translate(rp[0] + rpt[0], rp[1] + rpt[1], rp[2] + rpt[2]));
            return Mul(m, Translate(t[0], t[1], t[2]));
        }

        // a compound set per component ("tx" after "t")
        static void Comp(MayaScene.Node n, string attr, double[] v)
        {
            for (int i = 0; i < 3; i++) { double[] c; if (n.Attrs.TryGetValue(attr + "xyz"[i], out c) && c.Length > 0) v[i] = c[0]; }
        }

        /// <summary>World matrices of every joint / transform in the scene (cm), by node name.</summary>
        public static Dictionary<string, double[]> SceneWorld(MayaScene s)
        {
            var byName = new Dictionary<string, MayaScene.Node>();
            foreach (var n in s.Nodes) if (n.Type == "joint" || n.Type == "transform") byName[n.Name] = n;
            var world = new Dictionary<string, double[]>();
            Func<MayaScene.Node, double[]> get = null;
            get = n =>
            {
                double[] w;
                if (world.TryGetValue(n.Name, out w)) return w;
                MayaScene.Node p = null;
                if (n.Parent != null) byName.TryGetValue(n.Parent, out p);
                var local = LocalMatrix(n, p);
                w = p != null ? Mul(local, get(p)) : local;
                world[n.Name] = w;
                return w;
            };
            foreach (var n in byName.Values) get(n);
            return world;
        }

        // ------------------------------------------------------------------ reading a rig

        /// <summary>Reads a conversion rig from a Maya scene: the joints its constraints drive, and their whole skeleton
        /// (that namespace's hierarchy), with each driven joint's sources.</summary>
        public static ConversionRig Load(string path)
        {
            var scene = MayaScene.Load(path);
            var rig = new ConversionRig { Name = Path.GetFileNameWithoutExtension(path), File = path };
            var nodes = scene.Nodes.ToDictionary(n => n.Name, n => n);
            var world = SceneWorld(scene);
            // constraint -> driven node (its outputs go into a node's t / r), sources (tg[i].tpm <- source.pm / wm)
            var drives = new Dictionary<string, Drive>();
            foreach (var c in scene.Nodes.Where(n => n.Type.EndsWith("Constraint")))
            {
                var outs = scene.Connections.Where(k => k.Key.StartsWith(c.Name + ".c")).ToList();
                var driven = outs.Select(k => k.Value.Substring(0, k.Value.IndexOf('.'))).FirstOrDefault(n => n != c.Name);
                if (driven == null) continue;
                var d = new Drive { Type = c.Type };
                d.Translate = outs.Any(k => k.Key.Substring(c.Name.Length + 1).StartsWith("ct"));
                d.Rotate = outs.Any(k => k.Key.Substring(c.Name.Length + 1).StartsWith("cr"));
                for (int i = 0; i < 64; i++)
                {
                    var src = scene.Connections.FirstOrDefault(k => k.Value == c.Name + ".tg[" + i + "].tpm" || k.Value == c.Name + ".tg[" + i + "].tm");
                    if (src.Key == null) { if (i > 0) break; continue; }
                    string sn = src.Key.Substring(0, src.Key.IndexOf('.'));
                    d.Sources.Add(Short(sn)); d.SourceNodes.Add(sn);
                    d.Weights.Add(c.Get("w" + i, 1)[0]);
                    var tot = c.Get("tg[" + i + "].tot", 0, 0, 0); var tor = c.Get("tg[" + i + "].tor", 0, 0, 0);
                    for (int k = 0; k < 3; k++)
                    {
                        double[] v;
                        if (c.Attrs.TryGetValue("tg[" + i + "].tot" + "xyz"[k], out v)) tot[k] = v[0];
                        if (c.Attrs.TryGetValue("tg[" + i + "].tor" + "xyz"[k], out v)) tor[k] = v[0];
                    }
                    d.Offsets.Add(Mul(Euler(tor, 0), Translate(tot[0] / Cm, tot[1] / Cm, tot[2] / Cm)));
                }
                if (c.Type == "orientConstraint")
                {
                    var o = c.Get("o", 0, 0, 0);
                    MayaScene.Node dn; int dro = nodes.TryGetValue(driven, out dn) ? (int)dn.Get("ro", 0)[0] : 0;
                    d.Offsets = d.Sources.Select(_ => Euler(o, dro)).ToList(); // in the driven joint's rotate order
                }
                if (c.Type == "pointConstraint") { var o = c.Get("o", 0, 0, 0); d.PointOffset = new[] { o[0] / Cm, o[1] / Cm, o[2] / Cm }; }
                if (c.Type == "aimConstraint" || c.Type == "scaleConstraint") rig.Notes.Add(c.Name + ": " + c.Type + "s aren't used in conversion yet - " + driven + " follows its parent");
                else if (d.Sources.Count > 0) drives[driven] = d;
            }
            if (drives.Count == 0) throw new InvalidOperationException("no constraints drive any joint in " + Path.GetFileName(path));
            // which skeleton is which comes from the constraints, not names: the target skeleton is every joint in the
            // hierarchies of the joints they drive (their topmost joint down), the source skeleton every other joint in the
            // hierarchies of the joints they follow
            var joints = scene.Nodes.Where(n => n.Type == "joint").GroupBy(n => n.Name).ToDictionary(g => g.Key, g => g.First());
            Func<string, string> rootOf = name =>
            {
                MayaScene.Node n;
                if (!joints.TryGetValue(name, out n)) return null;
                while (n.Parent != null && joints.ContainsKey(n.Parent)) n = joints[n.Parent];
                return n.Name;
            };
            var targetRoots = new HashSet<string>(drives.Keys.Select(rootOf).Where(r => r != null));
            var sourceRoots = new HashSet<string>(drives.Values.SelectMany(d => d.SourceNodes).Select(rootOf).Where(r => r != null));
            if (targetRoots.Overlaps(sourceRoots)) rig.Notes.Add("the driven joints and the ones they follow are in one skeleton - only the driven joints' own branches are converted");
            var inTargetSet = new HashSet<string>(joints.Keys.Where(k => targetRoots.Contains(rootOf(k)) && !sourceRoots.Contains(rootOf(k))));
            if (inTargetSet.Count == 0) // one shared hierarchy: the driven joints and everything under them
                foreach (var k in joints.Keys) for (var n = joints[k]; n != null; n = n.Parent != null && joints.ContainsKey(n.Parent) ? joints[n.Parent] : null) if (drives.ContainsKey(n.Name)) { inTargetSet.Add(k); break; }
            // shown with their namespace when they all share one (Blak's "t7:")
            var spaces = inTargetSet.Select(Ns).Distinct().ToList();
            string ns = spaces.Count == 1 ? spaces[0] : "";
            rig.TargetNamespace = ns;
            var inTarget = scene.Nodes.Where(n => n.Type == "joint" && inTargetSet.Contains(n.Name)).ToList();
            var index = new Dictionary<string, int>();
            // parents before children
            var ordered = new List<MayaScene.Node>();
            Action<MayaScene.Node> add = null;
            add = n => { if (index.ContainsKey(n.Name)) return; MayaScene.Node p; if (n.Parent != null && nodes.TryGetValue(n.Parent, out p) && inTargetSet.Contains(p.Name)) add(p); index[n.Name] = ordered.Count; ordered.Add(n); };
            foreach (var n in inTarget) add(n);
            foreach (var n in ordered)
            {
                var j = new Joint { FullName = n.Name, Name = Short(n.Name), World = ToInches(world[n.Name]) };
                int pi;
                if (n.Parent != null && index.TryGetValue(n.Parent, out pi)) j.Parent = pi;
                j.Local = j.Parent >= 0 ? Mul(j.World, Inverse(rig.Joints[j.Parent].World)) : j.World;
                Drive d; if (drives.TryGetValue(n.Name, out d)) j.Driver = d;
                rig.Joints.Add(j);
            }
            // the source skeleton: the hierarchies the constraints follow (their roots down), minus the target joints
            var srcNodes = scene.Nodes.Where(n => n.Type == "joint" && !inTargetSet.Contains(n.Name) && sourceRoots.Contains(rootOf(n.Name))).ToList();
            var byShort = new Dictionary<string, MayaScene.Node>();
            foreach (var n in srcNodes) byShort[n.Name] = n;
            var roots = new HashSet<string>(sourceRoots.Where(byShort.ContainsKey));
            var sIndex = new Dictionary<string, int>();
            Action<MayaScene.Node> addSrc = null;
            addSrc = n =>
            {
                var m = ToInches(world[n.Name]);
                var b = new Bo4AssetExporter.ModelBone { Name = Short(n.Name), Pos = new[] { m[12], m[13], m[14] }, Rot = MatQuat(m) };
                int pi; if (n.Parent != null && sIndex.TryGetValue(n.Parent, out pi)) b.Parent = pi;
                sIndex[n.Name] = rig.SourceBones.Count; rig.SourceBones.Add(b);
                foreach (var c in srcNodes.Where(k => k.Parent == n.Name)) addSrc(c);
            };
            foreach (var r in roots) addSrc(byShort[r]);

            // the target skeleton's rest: Maya doesn't save a constrained joint's translate / rotate (the constraint gives them),
            // so the file alone puts the driven joints on their parents - evaluate the constraints on the source skeleton's rest,
            // as Maya does opening the scene (this is the animated model APE converts the anims against)
            var srcRest = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in srcNodes) srcRest[Short(n.Name)] = ToInches(world[n.Name]);
            var rest = rig.Evaluate(name => { double[] m; return srcRest.TryGetValue(name, out m) ? m : null; });
            for (int i = 0; i < rig.Joints.Count; i++) rig.Joints[i].World = rest[i];
            for (int i = 0; i < rig.Joints.Count; i++)
            {
                var j = rig.Joints[i];
                if (j.Driver != null) j.Local = j.Parent >= 0 ? Mul(j.World, Inverse(rig.Joints[j.Parent].World)) : j.World;
            }
            return rig;
        }

        static string Ns(string n) { int c = n.LastIndexOf(':'); return c >= 0 ? n.Substring(0, c) : ""; }
        static string Short(string n) { int c = n.LastIndexOf(':'); return c >= 0 ? n.Substring(c + 1) : n; }

        static double[] ToInches(double[] m) { var r = (double[])m.Clone(); r[12] /= Cm; r[13] /= Cm; r[14] /= Cm; return r; }

        public IEnumerable<string> SourceJoints() { return Joints.Where(j => j.Driver != null).SelectMany(j => j.Driver.Sources).Distinct(); }

        // ------------------------------------------------------------------ driving the target skeleton

        /// <summary>The target joints' world matrices for one pose of the source joints (name -> world, inches).</summary>
        public double[][] Evaluate(Func<string, double[]> sourceWorld)
        {
            var w = new double[Joints.Count][];
            for (int i = 0; i < Joints.Count; i++)
            {
                var j = Joints[i];
                var parentWorld = j.Parent >= 0 ? w[j.Parent] : Identity();
                var follow = Mul(j.Local, parentWorld); // the rest relative to its parent
                if (j.Driver == null) { w[i] = follow; continue; }
                var d = j.Driver;
                var srcs = d.Sources.Select(sourceWorld).ToList();
                if (srcs.Any(s => s == null)) { w[i] = follow; continue; }
                double total = d.Weights.Sum(); if (total <= 0) total = 1;
                double[] pos = { follow[12], follow[13], follow[14] };
                double[] rot = MatQuat(follow);
                if (d.Type == "parentConstraint")
                {
                    var mats = srcs.Select((s, k) => Mul(d.Offsets[k], s)).ToList();
                    if (d.Translate) pos = Blend(mats.Select(m => new[] { m[12], m[13], m[14] }).ToList(), d.Weights, total);
                    if (d.Rotate) rot = BlendQ(mats.Select(MatQuat).ToList(), d.Weights);
                }
                else if (d.Type == "pointConstraint")
                {
                    if (d.Translate) { pos = Blend(srcs.Select(m => new[] { m[12], m[13], m[14] }).ToList(), d.Weights, total); for (int k = 0; k < 3; k++) pos[k] += d.PointOffset[k]; }
                }
                else if (d.Type == "orientConstraint")
                {
                    if (d.Rotate) rot = BlendQ(srcs.Select((s, k) => MatQuat(Mul(d.Offsets[k], s))).ToList(), d.Weights);
                }
                w[i] = Compose(rot, pos, follow);
            }
            return w;
        }

        static double[] Blend(List<double[]> v, List<double> wts, double total)
        {
            var r = new double[3];
            for (int k = 0; k < v.Count; k++) for (int c = 0; c < 3; c++) r[c] += v[k][c] * wts[k] / total;
            return r;
        }

        static double[] BlendQ(List<double[]> q, List<double> wts)
        {
            var r = new double[4];
            for (int k = 0; k < q.Count; k++)
            {
                double s = k > 0 && q[k][0] * q[0][0] + q[k][1] * q[0][1] + q[k][2] * q[0][2] + q[k][3] * q[0][3] < 0 ? -1 : 1;
                for (int c = 0; c < 4; c++) r[c] += q[k][c] * wts[k] * s;
            }
            double len = Math.Sqrt(r.Sum(x => x * x));
            for (int c = 0; c < 4; c++) r[c] /= len;
            return r;
        }

        /// <summary>A rotation matrix's quaternion (xyzw, the Hamilton convention the exporter uses: the matrix rows are the
        /// rotated X / Y / Z axes).</summary>
        public static double[] MatQuat(double[] m)
        {
            // rows = axes; the column-vector rotation matrix R has R[i][j] = m[j*4+i]
            double r00 = m[0], r11 = m[5], r22 = m[10];
            double r01 = m[4], r10 = m[1], r02 = m[8], r20 = m[2], r12 = m[9], r21 = m[6];
            // normalise the axes (scaled joints)
            double sx = Math.Sqrt(m[0] * m[0] + m[1] * m[1] + m[2] * m[2]), sy = Math.Sqrt(m[4] * m[4] + m[5] * m[5] + m[6] * m[6]), sz = Math.Sqrt(m[8] * m[8] + m[9] * m[9] + m[10] * m[10]);
            r00 /= sx; r10 /= sx; r20 /= sx; r01 /= sy; r11 /= sy; r21 /= sy; r02 /= sz; r12 /= sz; r22 /= sz;
            double tr = r00 + r11 + r22, x, y, z, w;
            if (tr > 0) { double s = Math.Sqrt(tr + 1) * 2; w = s / 4; x = (r21 - r12) / s; y = (r02 - r20) / s; z = (r10 - r01) / s; }
            else if (r00 > r11 && r00 > r22) { double s = Math.Sqrt(1 + r00 - r11 - r22) * 2; w = (r21 - r12) / s; x = s / 4; y = (r01 + r10) / s; z = (r02 + r20) / s; }
            else if (r11 > r22) { double s = Math.Sqrt(1 + r11 - r00 - r22) * 2; w = (r02 - r20) / s; x = (r01 + r10) / s; y = s / 4; z = (r12 + r21) / s; }
            else { double s = Math.Sqrt(1 + r22 - r00 - r11) * 2; w = (r10 - r01) / s; x = (r02 + r20) / s; y = (r12 + r21) / s; z = s / 4; }
            return new[] { x, y, z, w };
        }

        public static double[] QuatMat(double[] q, double[] pos)
        {
            double x = q[0], y = q[1], z = q[2], w = q[3];
            return new[]
            {
                1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0,
                2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
                2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0,
                pos[0], pos[1], pos[2], 1,
            };
        }

        static double[] Compose(double[] q, double[] pos, double[] scaleFrom)
        {
            var m = QuatMat(q, pos);
            // keep the joint's own axis lengths (scale) from where it would have been
            for (int r = 0; r < 3; r++)
            {
                double len = Math.Sqrt(scaleFrom[r * 4] * scaleFrom[r * 4] + scaleFrom[r * 4 + 1] * scaleFrom[r * 4 + 1] + scaleFrom[r * 4 + 2] * scaleFrom[r * 4 + 2]);
                for (int c = 0; c < 3; c++) m[r * 4 + c] *= len;
            }
            return m;
        }
    }
}
