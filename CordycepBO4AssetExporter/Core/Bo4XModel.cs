using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ---- Models (xmodel, pool 4): the best LOD as BO3's .xmodel_bin + an xmodel GDT entry pointing at it (ready for APE /
    // the linker), and / or Cast / SEModel files for Maya (Models tab > Settings).
    // Retail layout, measured 2026-10-28 in Cordycep against Saluki's .cast exports of the same models (c_t8_zmb_mob_brutus_body /
    // _helmet: every position, normal, UV, weight and bone matrix identical). The debug ELF's XModel (0x180) is reordered in
    // retail (0x160):
    //   XModel +0x00 name hash, +0x10 bone names (u32 script strings, numBones + numCosmeticBones of them), +0x20 parent list
    //     (a byte per non-root bone: normal bones store i - parent, cosmetic bones the parent index itself), +0x28 local quats,
    //     +0x30 local trans, +0x38 part classification, +0x40 base matrices (DObjAnimMat 0x20: world quat xyzw, world trans,
    //     weight), +0x48 bone info, +0x50 bullet collision surfaces, +0x58 physPreset, +0x68 physConstraints, +0x78 meshes[8]
    //     (lowest detail first; mesh +0x4e is its LOD), +0xb8 per-mesh material lists (0x18 each in mesh order: u16 count,
    //     Material** - one per surface, a material can repeat), +0x144 u16 numCosmeticBones, +0x14b numBones, +0x14c numRootBones.
    //     Cosmetic bones come after the normal ones (BO3 wants them last too: NUMCOSMETICS).
    //   XModelMesh (pool 5) +0x10 surfaces, +0x18 shared, +0x28 xpak key of its streamed data, +0x4c numSurfs, +0x4e LOD
    //   XSurface (0x30) +0x02 vertListCount, +0x04 vertCount, +0x06 triCount, +0x08 baseVert, +0x0c baseIndex, +0x18 vertLists
    //     (8 each: u16 bone, u16 vertCount, u16 triOffset, u16 triCount - rigid surfaces; skinned ones have none)
    //   XSurfaceShared +0x04 vertCount, +0x08 skinVertCount, +0x0c indexCount, +0x20 data (resident LODs - the best LODs are
    //     streamed: read from the xpak), +0x28 data size, +0x2c positions (float3, inches), +0x30 vertices (16 bytes: RGBA
    //     colour, half2 UV, 10:10:10 normal ((v - 512) / 511), packed tangent), +0x34 indices (u16, surface-relative, BO3's
    //     winding), +0x38 skin weights (12 bytes: u8 weight[4] / 255, u16 bone[4])
    // LODs: BO4 switches them by screen area, with no distances - so does BO3's mod tools (deffiles\xmodel.awi hides the LOD
    // distance boxes and accepts 0; 3,600+ stock BO3 models have LOD files with every distance 0). Each LOD gets its own
    // .xmodel_bin (<model>.xmodel_bin, <model>_LOD1...) listed in the GDT's mediumLod / lowLod / lowestLod / lod4-7File,
    // distances left 0. LOD5 of the helmet uses a different (non-_igc) material than LOD0 - each LOD keeps its own materials.
    public sealed partial class Bo4AssetExporter
    {
        public sealed class ModelBone { public string Name; public int Parent = -1; public bool Cosmetic; public double[] Pos = new double[3], Rot = { 0, 0, 0, 1 }; }

        public sealed class MeshSurface { public int Flags, VertCount, TriCount, BaseVert, BaseIndex; public List<int[]> VertLists = new List<int[]>(); public string Material; }

        /// <summary>A model's best LOD as read from Cordycep. Data is the LOD's vertex / index blob - resident in memory, or read
        /// from the xpak entry XpakKey names (ModelData.Data stays null until it's been fetched).</summary>
        public sealed class ModelData
        {
            public string Name;
            public List<ModelBone> Bones = new List<ModelBone>();
            public int CosmeticCount;
            public List<MeshSurface> Surfaces = new List<MeshSurface>();
            public int Lod, LodCount, VertCount, IndexCount, SkinVertCount, DataSize, PosOffset, VertOffset, IndexOffset, WeightOffset;
            public long DataPtr;
            public ulong XpakKey;
            public byte[] Data;
            public string PhysPreset, PhysConstraints;
            public bool BulletCollision, Collmap;
            public List<string> Notes = new List<string>();
            public Dictionary<string, string> ColorMaps = new Dictionary<string, string>(); // material -> its colour map's PNG name
            /// <summary>The resident LODs below the best one (best first), for when the streamed data isn't installed.</summary>
            public List<ModelData> Fallbacks = new List<ModelData>();
            /// <summary>Every LOD, best first (the first is this one).</summary>
            public List<ModelData> Lods = new List<ModelData>();
            public List<Submodel> Submodels = new List<Submodel>();
            /// <summary>Bullet collision surfaces (triangles rebuilt as corners, inches) - empty when the model has none.</summary>
            public List<CollSurf> CollSurfs = new List<CollSurf>();
            /// <summary>Material -> its surface type (the bullet mesh picks materials by the collision surface's type).</summary>
            public Dictionary<string, string> MaterialSurfaces = new Dictionary<string, string>();
            /// <summary>Most bones any vertex is weighted to (0 until the geometry has been decoded).</summary>
            public int MaxInfluence;
            public int VertStride { get { int end = WeightOffset > 0 ? WeightOffset : DataSize; return VertCount > 0 ? (end - VertOffset) / VertCount : 16; } }
            public bool Skinned { get { return SkinVertCount > 0 && WeightOffset > 0; } }
        }

        public sealed class Submodel { public string Model, ParentTag; public double[] Offset = new double[3], Angles = new double[3]; }

        public sealed class CollSurf { public int Bone; public uint Contents, SurfFlags; public List<double[]> Tris = new List<double[]>(); public string Surface; }

        // BO3's BulletCollisionLOD option for each LOD slot (filename, mediumLod, lowLod, lowestLod, lod4-7File)
        static readonly string[] BulletLodNames = { "High", "Medium", "Low", "Lowest", "LOD4", "LOD5", "LOD6", "LOD7" };

        /// <summary>The bullet mesh .xmodel_bin name (BulletCollisionLOD Custom - BO4's own collision triangles).</summary>
        public static string BulletMeshName(string name) { return Bo4Asset.SafeFileName(name) + "_bulletmesh.xmodel_bin"; }

        /// <summary>BO3's BulletCollisionLOD for these written LODs: None, the LOD slot whose triangles BO4's collision is
        /// (same count), or Custom (the collision is its own mesh - written as the bullet mesh file).</summary>
        public static string BulletCollisionLod(ModelData m, IList<ModelData> lods)
        {
            if (m.CollSurfs.Count == 0) return "None";
            int tris = m.CollSurfs.Sum(c => c.Tris.Count);
            for (int i = 0; i < lods.Count && i < BulletLodNames.Length; i++) if (lods[i].IndexCount / 3 == tris) return BulletLodNames[i];
            return "Custom";
        }

        /// <summary>Model formats the export writes (Models tab > Settings): .xmodel_bin + its GDT entry, .cast, .semodel.</summary>
        public bool ModelBin = true, ModelCast, ModelSEModel;
        /// <summary>Every LOD, not just the best one (Models tab > Settings > All LODs).</summary>
        public bool ModelAllLods = true;

        // BO3's xmodel.gdf LOD file keys after "filename" (LOD0), in LOD order
        static readonly string[] LodFileKeys = { "mediumLod", "lowLod", "lowestLod", "lod4File", "lod5File", "lod6File", "lod7File" };

        /// <summary>A LOD's .xmodel_bin name: the main one is &lt;model&gt;.xmodel_bin, the rest &lt;model&gt;_LOD&lt;n&gt;.xmodel_bin.</summary>
        public static string ModelBinName(string name, int lod, bool main) { return Bo4Asset.SafeFileName(name) + (main ? "" : "_LOD" + lod) + ".xmodel_bin"; }

        /// <summary>Where a model's files go, under the export root (BO3's model_export, like the GDT's filename key).</summary>
        public static string ModelFolder(string name) { return Path.Combine("model_export", "black_ops_4", ModelSubFolder(name)); }

        /// <summary>Models exported with a weapon (Weapons tab > Settings > Also export its models): model name -> the weapon's
        /// folder, so all of them go to black_ops_4\&lt;weapon&gt; (otherwise each model has its own folder).</summary>
        public static readonly Dictionary<string, string> ModelFolderOverride = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Hashed view / world models' shared folder (BuildModelPairs: paired by the weapon / attachment unique tables).</summary>
        public static readonly Dictionary<string, string> ModelPairFolder = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // a view model and its world model share one folder, named without the suffix (attach_t8_optic_acog_view / _world ->
        // attach_t8_optic_acog); hashed ones by their pair from the weapon data; a weapon's models go to the weapon's folder
        static string ModelSubFolder(string name)
        {
            string f, n = name ?? "";
            if (ModelFolderOverride.TryGetValue(n, out f)) return f;
            if (ModelPairFolder.TryGetValue(n, out f)) return f;
            string stem = ViewWorldStem(n);
            return Bo4Asset.SafeFileName(stem ?? n);
        }

        public static string ViewWorldStem(string name)
        {
            foreach (var s in new[] { "_view", "_world" })
                if (name.EndsWith(s, StringComparison.OrdinalIgnoreCase) && name.Length > s.Length) return name.Substring(0, name.Length - s.Length);
            return null;
        }

        string DescribeXModel(long header)
        {
            var m = ReadModel(header, "", false);
            string s = m.Bones.Count - m.CosmeticCount + " bones" + (m.CosmeticCount > 0 ? " (+" + m.CosmeticCount + " cosmetic)" : "");
            return s + ", " + m.LodCount + " LODs, LOD" + m.Lod + " " + m.VertCount + " verts / " + m.IndexCount / 3 + " tris in " + m.Surfaces.Count + " surfaces";
        }

        /// <summary>Just a model's skeleton (normal bones, then cosmetic ones) - the Animations tab's rig setup.</summary>
        public List<ModelBone> ReadModelBones(long header) { return ReadBones(Read(header, XModelSize)); }

        List<ModelBone> ReadBones(Block x)
        {
            var bones = new List<ModelBone>();
            int nb = x.Byte(0x14b), nr = x.Byte(0x14c), nc = x.UShort(0x144), total = nb + nc;
            if (total == 0) return bones;
            var names = Read(x.Ptr(0x10), total * 4);
            var par = total > nr ? Read(x.Ptr(0x20), total - nr) : new Block(new byte[0]);
            var bm = Read(x.Ptr(0x40), total * 0x20);
            for (int i = 0; i < total; i++)
            {
                var b = new ModelBone { Name = ScrStringOr(names, i * 4), Cosmetic = i >= nb };
                if (string.IsNullOrEmpty(b.Name)) b.Name = i == 0 ? "tag_origin" : "bone_" + i; // an empty name (some props' root) - BO3 needs one
                if (i >= nr) b.Parent = i >= nb ? par.Byte(i - nr) : i - par.Byte(i - nr);
                for (int k = 0; k < 4; k++) b.Rot[k] = bm.Float(i * 0x20 + k * 4);
                for (int k = 0; k < 3; k++) b.Pos[k] = bm.Float(i * 0x20 + 0x10 + k * 4);
                bones.Add(b);
            }
            return bones;
        }

        /// <summary>Reads a model's skeleton and best LOD (not its vertex data - see FetchModelData / ModelData.Data).</summary>
        public ModelData ReadModel(long header, string name, bool full = true)
        {
            var x = Read(header, XModelSize);
            var m = new ModelData { Name = name };
            int nb = x.Byte(0x14b), nc = x.UShort(0x144), total = nb + nc;
            if (!full) for (int i = 0; i < total; i++) m.Bones.Add(new ModelBone { Cosmetic = i >= nb }); // the list only counts them
            else m.Bones = ReadBones(x);
            m.CosmeticCount = nc;

            // the meshes, best (lowest LOD number) first
            var meshes = new List<KeyValuePair<int, long>>(); // slot -> mesh
            for (int l = 0; l < 8; l++) if (Plausible(x.Ptr(0x78 + l * 8))) meshes.Add(new KeyValuePair<int, long>(l, x.Ptr(0x78 + l * 8)));
            if (meshes.Count == 0) throw new InvalidOperationException("the model has no meshes");
            var lods = meshes.Select(kv => new { Slot = kv.Key, Mesh = Read(kv.Value, 0x80) }).OrderBy(t => t.Mesh.Byte(0x4e)).ToList();
            m.LodCount = lods.Count;
            bool first = true;
            foreach (var l in lods)
            {
                var lod = first ? m : new ModelData { Name = name, Bones = m.Bones, CosmeticCount = nc, LodCount = m.LodCount };
                ReadLod(lod, x, l.Slot, l.Mesh, full);
                m.Lods.Add(lod);
                if (first) first = false;
                else if (lod.DataPtr != 0) m.Fallbacks.Add(lod);
                if (!full) break;
            }
            if (!full) return m;

            if (Plausible(x.Ptr(0x58))) m.PhysPreset = N(Read(x.Ptr(0x58), 8).Hash(0));
            if (Plausible(x.Ptr(0x68))) m.PhysConstraints = N(Read(x.Ptr(0x68), 8).Hash(0));
            m.BulletCollision = Plausible(x.Ptr(0x50));
            m.Collmap = HasCollmap(header);
            ReadSubmodels(m, x);
            if (m.BulletCollision) ReadCollSurfs(m, x);
            return m;
        }

        // XSubmodel (0x28) array at XModel +0x70, count = byte +0x14a: {XModel*, u32 bone scr string (0 = none), vec3 offset,
        // vec3 angles (pitch yaw roll, degrees)} - e.g. p8_cas_money_duffel_bag_02_open_full's 21 money bundles
        void ReadSubmodels(ModelData m, Block x)
        {
            int n = x.Byte(0x14a);
            if (n == 0 || !Plausible(x.Ptr(0x70))) return;
            var r = Read(x.Ptr(0x70), n * 0x28);
            for (int i = 0; i < n; i++)
            {
                int o = i * 0x28;
                var s = new Submodel { Model = Plausible(r.Ptr(o)) ? N(Read(r.Ptr(o), 8).Hash(0)) : "", ParentTag = r.Int(o + 8) != 0 ? ScrStringOr(r, o + 8) : "" };
                for (int k = 0; k < 3; k++) { s.Offset[k] = r.Float(o + 0x0c + k * 4); s.Angles[k] = r.Float(o + 0x18 + k * 4); }
                m.Submodels.Add(s);
            }
        }

        // Bullet collision: XModel +0x50 -> surfaces (0x38 each, count = int +0x140): {XModelCollTri* tris, tree*, u32 count,
        // vec3 mins, vec3 maxs, u32 bone, u32 contents, u32 surfFlags (surface type = bits 20-25, BO3's order)}. A collision
        // triangle (0x30) is plane (n, d) + svec / tvec: s = dot(svec.xyz, p) - svec.w, t likewise; its corners are where
        // (s, t) = (0, 0), (1, 0), (0, 1) on the plane - solved here back to vertices (checked: neighbouring triangles share
        // corners exactly). Often the same triangles as one LOD (BulletCollisionLOD High...), usually its own simple mesh.
        void ReadCollSurfs(ModelData m, Block x)
        {
            int n = x.Int(0x140);
            if (n <= 0 || n > 256) n = 1;
            var s = Read(x.Ptr(0x50), n * 0x38);
            for (int i = 0; i < n; i++)
            {
                int o = i * 0x38, count = s.Int(o + 0x10);
                if (!Plausible(s.Ptr(o)) || count <= 0 || count > 200000) continue;
                var c = new CollSurf { Bone = s.Int(o + 0x2c), Contents = s.UInt(o + 0x30), SurfFlags = s.UInt(o + 0x34) };
                int st = (int)((c.SurfFlags >> 20) & 63);
                c.Surface = st > 0 && st < SurfaceSoundKeys.Length ? SurfaceSoundKeys[st] : null;
                if (c.Bone < 0 || c.Bone >= Math.Max(1, m.Bones.Count)) c.Bone = 0;
                var t = Read(s.Ptr(o), count * 0x30);
                for (int k = 0; k < count; k++)
                {
                    var r = new double[12];
                    for (int q = 0; q < 12; q++) r[q] = t.Float(k * 0x30 + q * 4);
                    var tri = new double[12]; bool good = true;
                    tri[9] = r[0]; tri[10] = r[1]; tri[11] = r[2]; // the plane normal - faces are turned to it
                    double[][] st3 = { new[] { 0.0, 0 }, new[] { 1.0, 0 }, new[] { 0.0, 1 } };
                    for (int v = 0; v < 3 && good; v++)
                    {
                        var p = Solve3(new[] { r[0], r[1], r[2], r[4], r[5], r[6], r[8], r[9], r[10] }, new[] { r[3], st3[v][0] + r[7], st3[v][1] + r[11] });
                        if (p == null) good = false; else Array.Copy(p, 0, tri, v * 3, 3);
                    }
                    if (good) c.Tris.Add(tri);
                }
                m.CollSurfs.Add(c);
            }
        }

        static double[] Solve3(double[] m, double[] y)
        {
            Func<double[], double> det = a => a[0] * (a[4] * a[8] - a[5] * a[7]) - a[1] * (a[3] * a[8] - a[5] * a[6]) + a[2] * (a[3] * a[7] - a[4] * a[6]);
            double d = det(m);
            if (Math.Abs(d) < 1e-12) return null;
            var r = new double[3];
            for (int col = 0; col < 3; col++) { var c = (double[])m.Clone(); for (int row = 0; row < 3; row++) c[row * 3 + col] = y[row]; r[col] = det(c) / d; }
            return r;
        }

        /// <summary>BO4's bullet collision as a BO3 bullet mesh (.xmodel_bin, the GDT's BulletCollisionFile): each collision
        /// triangle rigid on its surface's bone, with a model material of the same surface type (that's where BO3 takes a
        /// bullet hit's surface from).</summary>
        public byte[] XModelBulletBin(ModelData m)
        {
            var mats = m.Lods.SelectMany(l => l.Surfaces).Select(s => s.Material).Where(n => n != "$default").Distinct().ToList();
            var surfs = new List<GeomSurf>();
            foreach (var c in m.CollSurfs)
            {
                string mat = mats.FirstOrDefault(n => c.Surface != null && m.Lods.Any(l => { string st; return l.MaterialSurfaces.TryGetValue(n, out st) && st == c.Surface; }))
                    ?? mats.FirstOrDefault() ?? "$default";
                var g = new GeomSurf { Material = mat };
                foreach (var t in c.Tris)
                {
                    double[] e1 = { t[3] - t[0], t[4] - t[1], t[5] - t[2] }, e2 = { t[6] - t[0], t[7] - t[1], t[8] - t[2] };
                    double[] n = { e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0] };
                    double len = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]);
                    if (len < 1e-9) continue;
                    int b = g.Verts.Count;
                    for (int v = 0; v < 3; v++)
                    {
                        var gv = new GeomVert { Color = 0xFFFFFFFF };
                        for (int k = 0; k < 3; k++) { gv.Pos[k] = t[v * 3 + k]; gv.Normal[k] = t[9 + k]; }
                        gv.Weights.Add(new KeyValuePair<int, double>(c.Bone, 1));
                        g.Verts.Add(gv);
                    }
                    // BO3's winding faces away from cross(e1, e2) (render triangles checked against their normals): keep the
                    // collision plane's normal as the front
                    bool front = -(n[0] * t[9] + n[1] * t[10] + n[2] * t[11]) >= 0;
                    g.Faces.Add(front ? new[] { b, b + 1, b + 2 } : new[] { b, b + 2, b + 1 });
                }
                if (g.Faces.Count > 0) surfs.Add(g);
            }
            if (surfs.Count == 0) throw new InvalidOperationException("the bullet collision has no usable triangles");
            return XModelBin(m, surfs, "bullet collision");
        }

        void ReadLod(ModelData m, Block x, int slot, Block mesh, bool full)
        {
            m.Lod = mesh.Byte(0x4e);
            int ns = mesh.Byte(0x4c);
            var surfs = Read(mesh.Ptr(0x10), ns * 0x30);
            var sh = Read(mesh.Ptr(0x18), 0x40);
            m.VertCount = sh.Int(0x04); m.SkinVertCount = sh.Int(0x08); m.IndexCount = sh.Int(0x0c);
            m.DataSize = sh.Int(0x28); m.PosOffset = sh.Int(0x2c); m.VertOffset = sh.Int(0x30); m.IndexOffset = sh.Int(0x34); m.WeightOffset = sh.Int(0x38);
            m.DataPtr = Plausible(sh.Ptr(0x20)) ? sh.Ptr(0x20) : 0;
            m.XpakKey = (ulong)mesh.Ptr(0x28);
            if (!full) { for (int s = 0; s < ns; s++) m.Surfaces.Add(new MeshSurface()); return; }

            // this mesh's material list (one per surface)
            var mats = new List<string>();
            long mm = x.Ptr(0xb8);
            if (Plausible(mm))
            {
                var e = Read(mm + slot * 0x18, 0x18);
                int n = e.UShort(0);
                if (n > 0 && n <= 1024 && Plausible(e.Ptr(8)))
                {
                    var l = Read(e.Ptr(8), n * 8);
                    for (int i = 0; i < n; i++)
                    {
                        long mp = l.Ptr(i * 8);
                        // the material as referenced (_t8 when BO3 has its own of that name and BO4's is exported as _t8)
                        string mn = Plausible(mp) ? Bo3ClashRef("material", Bo4Asset.MaterialBaseName(N(Read(mp, 8).Hash(0)))) : "";
                        mats.Add(mn);
                        if (mn.Length > 0 && !m.MaterialSurfaces.ContainsKey(mn))
                            try { m.MaterialSurfaces[mn] = SurfaceTypeName(Read(mp, MaterialSize)); } catch (Exception) { }
                        // its colour map, for the .xmodel_bin's material line (Maya's colour preview, as CoDMayaTools writes it)
                        if (mn.Length > 0 && !m.ColorMaps.ContainsKey(mn))
                            try
                            {
                                var cm = ReadMaterialTextures(Read(mp, MaterialSize)).Find(t => t.Semantic == "colorMap" && t.Image != 0 && !t.IsPlaceholder);
                                m.ColorMaps[mn] = cm != null && !string.IsNullOrEmpty(cm.ImageName) ? GdtImageName(cm.ImageName) + ".png" : null;
                            }
                            catch (Exception) { m.ColorMaps[mn] = null; }
                    }
                }
            }
            for (int s = 0; s < ns; s++)
            {
                int o = s * 0x30;
                var sf = new MeshSurface { Flags = surfs.UShort(o), VertCount = surfs.UShort(o + 4), TriCount = surfs.UShort(o + 6), BaseVert = surfs.Int(o + 8), BaseIndex = surfs.Int(o + 0x0c) };
                int vl = surfs.Byte(o + 2);
                if (vl > 0 && Plausible(surfs.Ptr(o + 0x18)))
                {
                    var v = Read(surfs.Ptr(o + 0x18), vl * 8);
                    for (int k = 0; k < vl; k++) sf.VertLists.Add(new int[] { v.UShort(k * 8), v.UShort(k * 8 + 2) });
                }
                sf.Material = s < mats.Count && mats[s].Length > 0 ? mats[s] : "$default";
                m.Surfaces.Add(sf);
            }
            if (mats.Count != ns) m.Notes.Add("LOD" + m.Lod + " has " + ns + " surfaces but " + mats.Count + " materials - the rest use $default");
        }

        /// <summary>A resident LOD's data straight from memory (the streamed ones come from the xpak - ImageExtractor.ReadXpakEntries).</summary>
        public byte[] ReadResidentModelData(ModelData m)
        {
            if (m.DataPtr == 0 || m.DataSize <= 0) return null;
            var bytes = new byte[m.DataSize];
            const int chunk = 1024 * 1024;
            for (int done = 0; done < m.DataSize; done += chunk)
            {
                int n = Math.Min(chunk, m.DataSize - done);
                Buffer.BlockCopy(mem.Read(m.DataPtr + done, n), 0, bytes, done, n);
            }
            return bytes;
        }

        // ------------------------------------------------------------------ decoded geometry

        sealed class GeomVert { public double[] Pos = new double[3], Normal = new double[3]; public double U, V; public uint Color; public List<KeyValuePair<int, double>> Weights = new List<KeyValuePair<int, double>>(); }
        sealed class GeomSurf { public List<GeomVert> Verts = new List<GeomVert>(); public List<int[]> Faces = new List<int[]>(); public string Material; }

        static double Half(ushort h)
        {
            int e = (h >> 10) & 0x1f, f = h & 0x3ff; double v;
            if (e == 0) v = f / 1024.0 * Math.Pow(2, -14);
            else if (e == 31) v = f == 0 ? double.PositiveInfinity : double.NaN;
            else v = (1 + f / 1024.0) * Math.Pow(2, e - 15);
            return (h & 0x8000) != 0 ? -v : v;
        }

        static List<GeomSurf> DecodeGeometry(ModelData m)
        {
            var d = m.Data;
            if (d == null || d.Length < m.DataSize) throw new InvalidOperationException("the LOD's vertex data wasn't read");
            int stride = m.VertStride;
            if (stride < 16) throw new InvalidOperationException("unexpected vertex size " + stride);
            var list = new List<GeomSurf>();
            foreach (var s in m.Surfaces)
            {
                var g = new GeomSurf { Material = s.Material };
                // rigid surfaces: each vert list puts its run of vertices on one bone
                var rigidBone = new int[s.VertCount];
                bool rigid = s.VertLists.Count > 0;
                if (rigid)
                {
                    int at = 0;
                    foreach (var vl in s.VertLists) for (int k = 0; k < vl[1] && at < s.VertCount; k++) rigidBone[at++] = vl[0];
                    for (; at < s.VertCount; at++) rigidBone[at] = s.VertLists[s.VertLists.Count - 1][0];
                }
                for (int i = 0; i < s.VertCount; i++)
                {
                    int v = s.BaseVert + i;
                    var gv = new GeomVert();
                    for (int k = 0; k < 3; k++) gv.Pos[k] = BitConverter.ToSingle(d, m.PosOffset + v * 12 + k * 4);
                    int vo = m.VertOffset + v * stride;
                    gv.Color = BitConverter.ToUInt32(d, vo);
                    gv.U = Half(BitConverter.ToUInt16(d, vo + 4)); gv.V = Half(BitConverter.ToUInt16(d, vo + 6));
                    uint n = BitConverter.ToUInt32(d, vo + 8);
                    double nx = ((int)(n & 0x3ff) - 512) / 511.0, ny = ((int)((n >> 10) & 0x3ff) - 512) / 511.0, nz = ((int)((n >> 20) & 0x3ff) - 512) / 511.0;
                    double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (len > 1e-6) { nx /= len; ny /= len; nz /= len; }
                    gv.Normal[0] = nx; gv.Normal[1] = ny; gv.Normal[2] = nz;
                    if (rigid) gv.Weights.Add(new KeyValuePair<int, double>(rigidBone[i], 1));
                    else if (m.Skinned && v < m.SkinVertCount)
                    {
                        int wo = m.WeightOffset + v * 12; double sum = 0;
                        for (int k = 0; k < 4; k++) sum += d[wo + k];
                        for (int k = 0; k < 4; k++)
                        {
                            int w = d[wo + k];
                            if (w == 0) continue;
                            int bone = BitConverter.ToUInt16(d, wo + 4 + k * 2);
                            int dup = gv.Weights.FindIndex(p => p.Key == bone);
                            if (dup >= 0) gv.Weights[dup] = new KeyValuePair<int, double>(bone, gv.Weights[dup].Value + w / sum);
                            else gv.Weights.Add(new KeyValuePair<int, double>(bone, w / sum));
                        }
                    }
                    if (gv.Weights.Count == 0) gv.Weights.Add(new KeyValuePair<int, double>(0, 1));
                    if (gv.Weights.Any(w => w.Key >= m.Bones.Count)) throw new InvalidOperationException("a vertex weight names bone " + gv.Weights.Max(w => w.Key) + " of " + m.Bones.Count);
                    g.Verts.Add(gv);
                }
                for (int t = 0; t < s.TriCount; t++)
                {
                    int io = m.IndexOffset + (s.BaseIndex + t * 3) * 2;
                    int a = BitConverter.ToUInt16(d, io), b = BitConverter.ToUInt16(d, io + 2), c = BitConverter.ToUInt16(d, io + 4);
                    if (a >= s.VertCount || b >= s.VertCount || c >= s.VertCount) throw new InvalidOperationException("a triangle names a vertex outside its surface");
                    if (a == b || b == c || a == c) continue; // degenerate - Maya and the linker both reject them
                    g.Faces.Add(new[] { a, b, c });
                }
                list.Add(g);
            }
            m.MaxInfluence = list.SelectMany(s => s.Verts).Select(v => v.Weights.Count).DefaultIfEmpty(1).Max();
            return list;
        }

        // bone local transforms (Cast / SEModel), from the world ones BO4 keeps
        static double[] QMul(double[] a, double[] b)
        {
            return new[] {
                a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
                a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
                a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
                a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2] };
        }
        static double[] QConj(double[] q) { return new[] { -q[0], -q[1], -q[2], q[3] }; }
        static double[] QRotate(double[] q, double[] v) { var r = QMul(QMul(q, new[] { v[0], v[1], v[2], 0 }), QConj(q)); return new[] { r[0], r[1], r[2] }; }

        static void LocalTransform(ModelData m, int i, out double[] pos, out double[] rot)
        {
            var b = m.Bones[i];
            if (b.Parent < 0 || b.Parent >= m.Bones.Count) { pos = (double[])b.Pos.Clone(); rot = (double[])b.Rot.Clone(); return; }
            var p = m.Bones[b.Parent]; var inv = QConj(p.Rot);
            pos = QRotate(inv, new[] { b.Pos[0] - p.Pos[0], b.Pos[1] - p.Pos[1], b.Pos[2] - p.Pos[2] });
            rot = QMul(inv, b.Rot);
        }

        // the world rotation's axes (columns) - xmodel_export's X / Y / Z rows
        static double[][] QAxes(double[] q)
        {
            double x = q[0], y = q[1], z = q[2], w = q[3];
            return new[] {
                new[] { 1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w) },
                new[] { 2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w) },
                new[] { 2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y) } };
        }

        static List<string> UniqueMaterials(List<GeomSurf> g) { return g.Select(s => s.Material).Distinct().ToList(); }

        // ------------------------------------------------------------------ .xmodel_bin (BO3, version 7)
        // PyCoD's xbin block format (Documents\maya\2018\scripts\pycod\xbin.py - what CoDMayaTools writes): "*LZ4*", u32 size,
        // one LZ4 block of u16-hash-tagged blocks. Bone OFFSET / X Y Z are world space (inches), verts and faces as BO3's.

        sealed class XBin
        {
            readonly MemoryStream ms = new MemoryStream();
            readonly BinaryWriter w;
            public XBin() { w = new BinaryWriter(ms); }
            public void H(int hash) { w.Write((ushort)hash); }
            public void Pad2() { w.Write((ushort)0); }
            public void I16(int hash, int v) { H(hash); w.Write((short)v); }
            public void U16(int hash, int v) { H(hash); w.Write((ushort)v); }
            public void I32(int hash, int v) { H(hash); Pad2(); w.Write(v); }
            public void Floats(int hash, params double[] v) { H(hash); Pad2(); foreach (var f in v) w.Write((float)f); }
            public void Str(string s) { var b = Encoding.UTF8.GetBytes(s); w.Write(b); int n = b.Length + 1, p = (n + 3) & ~3; for (int i = b.Length; i < p; i++) w.Write((byte)0); }
            public void Short(double v) { w.Write((short)Math.Max(-32768, Math.Min(32767, (int)(v * 32767)))); }
            public void Raw(byte[] b) { w.Write(b); }
            public void Byte(int b) { w.Write((byte)b); }
            public void Float(double f) { w.Write((float)f); }
            public void Int(int v) { w.Write(v); }
            public byte[] Bytes() { w.Flush(); return ms.ToArray(); }
        }

        public byte[] XModelBin(ModelData m) { return XModelBin(m, DecodeGeometry(m), "LOD" + m.Lod); }

        byte[] XModelBin(ModelData m, List<GeomSurf> g, string what)
        {
            var mats = UniqueMaterials(g);
            var bones = m.Bones.Count > 0 ? m.Bones : new List<ModelBone> { new ModelBone { Name = "tag_origin" } };
            int total = g.Sum(s => s.Verts.Count);
            bool v32 = total > 0xFFFF;
            var x = new XBin();
            x.H(0xC355); x.Pad2(); x.Str("Exported by Black Ops 4 Asset Exporter from Black Ops 4's " + m.Name + " (" + what + ")");
            x.H(0x46C8); x.Pad2();
            x.I16(0x24D1, 7);
            x.I16(0x76BA, bones.Count);
            if (m.CosmeticCount > 0) x.I32(0x7836, m.CosmeticCount);
            for (int i = 0; i < bones.Count; i++) { x.H(0xF099); x.Pad2(); x.Int(i); x.Int(bones[i].Parent); x.Str(bones[i].Name); }
            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                x.I16(0xDD9A, i);
                x.Floats(0x9383, b.Pos[0], b.Pos[1], b.Pos[2]);
                x.Floats(0x1C56, 1, 1, 1);
                var ax = QAxes(b.Rot);
                int[] tags = { 0xDCFD, 0xCCDC, 0xFCBF };
                for (int k = 0; k < 3; k++) { x.H(tags[k]); x.Short(ax[k][0]); x.Short(ax[k][1]); x.Short(ax[k][2]); }
            }
            Action<int> vertIndex = i => { if (v32) x.I32(0xB097, i); else x.U16(0x8F03, i); };
            if (v32) x.I32(0x2AEC, total); else x.U16(0x950D, total);
            int at = 0;
            foreach (var s in g)
                foreach (var v in s.Verts)
                {
                    vertIndex(at++);
                    x.Floats(0x9383, v.Pos[0], v.Pos[1], v.Pos[2]);
                    x.I16(0xEA46, v.Weights.Count);
                    foreach (var w in v.Weights) { x.H(0xF1AB); x.Raw(BitConverter.GetBytes((short)w.Key)); x.Float(w.Value); }
                }
            x.I32(0xBE92, g.Sum(s => s.Faces.Count));
            int baseVert = 0;
            for (int si = 0; si < g.Count; si++)
            {
                var s = g[si]; int mi = mats.IndexOf(s.Material);
                foreach (var f in s.Faces)
                {
                    if (si > 255 || mi > 255) { x.H(0x6711); x.Raw(BitConverter.GetBytes((ushort)0)); x.Raw(BitConverter.GetBytes((ushort)si)); x.Raw(BitConverter.GetBytes((ushort)mi)); }
                    else { x.H(0x562F); x.Byte(si); x.Byte(mi); }
                    foreach (int c in f) // BO4's own winding is BO3's (checked against a Maya-made xmodel_export of the same model)
                    {
                        var v = s.Verts[c];
                        vertIndex(baseVert + c);
                        x.H(0x89EC); x.Short(v.Normal[0]); x.Short(v.Normal[1]); x.Short(v.Normal[2]);
                        x.H(0x6DD8); x.Pad2(); x.Raw(BitConverter.GetBytes(v.Color));
                        x.H(0x1AD4); x.Raw(BitConverter.GetBytes((short)1)); x.Float(v.U); x.Float(v.V);
                    }
                }
                baseVert += s.Verts.Count;
            }
            x.I16(0x62AF, g.Count);
            for (int si = 0; si < g.Count; si++) { x.I16(0x87D4, si); x.Str("mesh" + si); }
            x.I16(0xA1B2, mats.Count);
            for (int mi = 0; mi < mats.Count; mi++)
            {
                string colorMap; m.ColorMaps.TryGetValue(mats[mi], out colorMap);
                x.I16(0xA700, mi); x.Str(mats[mi]); x.Str("Lambert"); x.Str(colorMap != null ? "color_map:" + colorMap : "color:$none.tga");
                x.H(0x6DD8); x.Pad2(); x.Raw(new byte[] { 0, 0, 0, 255 });
                x.Floats(0x6DAB, 0, 0, 0, 1); x.Floats(0x37FF, 0, 0, 0, 1); x.Floats(0x4265, 0, 0, 0, 1);
                x.Floats(0xC835, 0.8, 0); x.Floats(0xFE0C, 0, 0); x.Floats(0x7E24, 6, 1);
                x.Floats(0x317C, -1, -1, -1, 1); x.Floats(0xE593, -1, -1, -1, 1);
                x.Floats(0x7D76, -1, 1); x.Floats(0x83C7, -1, -1); x.Floats(0x5CD2, -1);
            }
            var raw = x.Bytes();
            var outp = new MemoryStream();
            outp.Write(Encoding.ASCII.GetBytes("*LZ4*"), 0, 5);
            outp.Write(BitConverter.GetBytes(raw.Length), 0, 4);
            var packed = Lz4.Compress(raw);
            outp.Write(packed, 0, packed.Length);
            return outp.ToArray();
        }

        // ------------------------------------------------------------------ .cast (Maya: the Cast plugin)
        // As Saluki writes them (meta + model: skeleton, materials, meshes), in centimetres, faces reversed for Maya.
        // Cast has no cosmetic flag: cosmetic bones are the skeleton's last bones (mark them with CoDMayaTools' Mark Cosmetic).

        sealed class CastNode
        {
            public uint Id; public ulong Hash; public List<byte[]> Props = new List<byte[]>(); public List<CastNode> Kids = new List<CastNode>();
            public CastNode(string id, ulong hash) { Id = BitConverter.ToUInt32(Encoding.ASCII.GetBytes(id), 0); Hash = hash; }
            byte[] Prop(string type, string name, int count, Action<BinaryWriter> data)
            {
                var ms = new MemoryStream(); var w = new BinaryWriter(ms);
                var t = Encoding.ASCII.GetBytes(type); w.Write((ushort)(t[0] | (t.Length > 1 ? t[1] << 8 : 0)));
                var n = Encoding.ASCII.GetBytes(name); w.Write((ushort)n.Length); w.Write(count); w.Write(n); data(w); w.Flush();
                return ms.ToArray();
            }
            public void S(string name, string v) { Props.Add(Prop("s", name, 1, w => { w.Write(Encoding.UTF8.GetBytes(v)); w.Write((byte)0); })); }
            public void B(string name, params byte[] v) { Props.Add(Prop("b", name, v.Length, w => w.Write(v))); }
            public void I(string name, params uint[] v) { Props.Add(Prop("i", name, v.Length, w => { foreach (var x in v) w.Write(x); })); }
            public void L(string name, ulong v) { Props.Add(Prop("l", name, 1, w => w.Write(v))); }
            public void F(string name, IList<float> v) { Props.Add(Prop("f", name, v.Count, w => { foreach (var x in v) w.Write(x); })); }
            public void V(string name, int dim, IList<float> v) { Props.Add(Prop(dim + "v", name, v.Count / dim, w => { foreach (var x in v) w.Write(x); })); }
            // indices: the smallest type that holds max
            public void Ix(string name, IList<int> v, int max)
            {
                if (max <= 0xFF) Props.Add(Prop("b", name, v.Count, w => { foreach (var x in v) w.Write((byte)x); }));
                else if (max <= 0xFFFF) Props.Add(Prop("h", name, v.Count, w => { foreach (var x in v) w.Write((ushort)x); }));
                else Props.Add(Prop("i", name, v.Count, w => { foreach (var x in v) w.Write((uint)x); }));
            }
            public byte[] Bytes()
            {
                var body = new MemoryStream();
                foreach (var p in Props) body.Write(p, 0, p.Length);
                foreach (var k in Kids) { var kb = k.Bytes(); body.Write(kb, 0, kb.Length); }
                var ms = new MemoryStream(); var w = new BinaryWriter(ms);
                w.Write(Id); w.Write((uint)(24 + body.Length)); w.Write(Hash); w.Write((uint)Props.Count); w.Write((uint)Kids.Count);
                body.WriteTo(ms); w.Flush();
                return ms.ToArray();
            }
        }

        const double Cm = 2.54;

        public byte[] XModelCast(ModelData m)
        {
            var g = DecodeGeometry(m);
            ulong next = 0x4344594345503000UL; // "CDYCEP0" + a counter: unique node hashes
            var root = new CastNode("root", next++);
            var meta = new CastNode("meta", next++);
            meta.S("a", "Black Ops 4 Asset Exporter"); meta.S("s", "Black Ops 4 " + m.Name + " LOD" + m.Lod); meta.S("up", "z");
            root.Kids.Add(meta);
            var model = new CastNode("modl", next++);
            root.Kids.Add(model);
            var skel = new CastNode("skel", next++);
            model.Kids.Add(skel);
            for (int i = 0; i < m.Bones.Count; i++)
            {
                var b = m.Bones[i]; double[] lp, lr; LocalTransform(m, i, out lp, out lr);
                var bn = new CastNode("bone", next++);
                bn.S("n", b.Name); bn.I("p", b.Parent < 0 ? 0xFFFFFFFFu : (uint)b.Parent); bn.B("ssc", 1);
                bn.V("lp", 3, lp.Select(v => (float)(v * Cm)).ToArray()); bn.V("lr", 4, lr.Select(v => (float)v).ToArray());
                bn.V("wp", 3, b.Pos.Select(v => (float)(v * Cm)).ToArray()); bn.V("wr", 4, b.Rot.Select(v => (float)v).ToArray());
                bn.V("s", 3, new float[] { 1, 1, 1 });
                skel.Kids.Add(bn);
            }
            var matHash = new Dictionary<string, ulong>();
            foreach (var name in UniqueMaterials(g))
            {
                var mn = new CastNode("matl", next++);
                mn.S("n", name); mn.S("t", "pbr");
                matHash[name] = mn.Hash;
                model.Kids.Add(mn);
            }
            int maxBone = Math.Max(1, m.Bones.Count - 1);
            foreach (var s in g)
            {
                var me = new CastNode("mesh", next++);
                int mi = Math.Max(1, s.Verts.Max(v => v.Weights.Count));
                var vp = new List<float>(); var vn = new List<float>(); var uv = new List<float>(); var col = new List<uint>(); var wb = new List<int>(); var wv = new List<float>();
                foreach (var v in s.Verts)
                {
                    for (int k = 0; k < 3; k++) { vp.Add((float)(v.Pos[k] * Cm)); vn.Add((float)v.Normal[k]); }
                    uv.Add((float)v.U); uv.Add((float)v.V); col.Add(v.Color);
                    for (int k = 0; k < mi; k++) { wb.Add(k < v.Weights.Count ? v.Weights[k].Key : 0); wv.Add(k < v.Weights.Count ? (float)v.Weights[k].Value : 0); }
                }
                var f = new List<int>();
                foreach (var t in s.Faces) { f.Add(t[2]); f.Add(t[1]); f.Add(t[0]); }
                me.B("ul", 1); me.B("mi", (byte)mi); me.B("cl", 1); me.S("sm", "linear");
                me.V("vp", 3, vp); me.V("vn", 3, vn); me.I("c0", col.ToArray()); me.V("u0", 2, uv);
                me.Ix("wb", wb, maxBone); me.F("wv", wv);
                me.Ix("f", f, s.Verts.Count - 1);
                me.L("m", matHash[s.Material]);
                model.Kids.Add(me);
            }
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(0x74736163u); w.Write(1u); w.Write(1u); w.Write(0u);
            var rb = root.Bytes(); w.Write(rb); w.Flush();
            return ms.ToArray();
        }

        // ------------------------------------------------------------------ .semodel (Maya: SE Tools)
        // SEModel v1 (SETools' semodel.py): bones with global + local matrices, meshes (positions, one UV layer, normals,
        // colours, weights), simple materials. Centimetres; faces in BO4's order (the importer turns them for Maya), UVs as
        // stored (it flips V). No cosmetic flag in the format: cosmetic bones are the skeleton's last bones.
        public byte[] XModelSEModel(ModelData m)
        {
            var g = DecodeGeometry(m);
            var mats = UniqueMaterials(g);
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("SEModel")); w.Write((ushort)1);
            w.Write((ushort)0x14);
            w.Write((byte)(1 | 2 | 4)); w.Write((byte)(1 | 2)); w.Write((byte)(1 | 2 | 4 | 8));
            w.Write((uint)m.Bones.Count); w.Write((uint)g.Count); w.Write((uint)mats.Count);
            w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);
            foreach (var b in m.Bones) { w.Write(Encoding.UTF8.GetBytes(b.Name)); w.Write((byte)0); }
            for (int i = 0; i < m.Bones.Count; i++)
            {
                var b = m.Bones[i]; double[] lp, lr; LocalTransform(m, i, out lp, out lr);
                w.Write((byte)0); w.Write(b.Parent);
                foreach (var v in b.Pos) w.Write((float)(v * Cm)); foreach (var v in b.Rot) w.Write((float)v);
                foreach (var v in lp) w.Write((float)(v * Cm)); foreach (var v in lr) w.Write((float)v);
            }
            int boneSize = m.Bones.Count <= 0xFF ? 1 : m.Bones.Count <= 0xFFFF ? 2 : 4;
            foreach (var s in g)
            {
                int mi = Math.Max(1, s.Verts.Max(v => v.Weights.Count));
                w.Write((byte)0); w.Write((byte)1); w.Write((byte)mi); w.Write((uint)s.Verts.Count); w.Write((uint)s.Faces.Count);
                foreach (var v in s.Verts) foreach (var p in v.Pos) w.Write((float)(p * Cm));
                foreach (var v in s.Verts) { w.Write((float)v.U); w.Write((float)v.V); }
                foreach (var v in s.Verts) foreach (var n in v.Normal) w.Write((float)n);
                foreach (var v in s.Verts) w.Write(v.Color);
                foreach (var v in s.Verts)
                    for (int k = 0; k < mi; k++)
                    {
                        int bone = k < v.Weights.Count ? v.Weights[k].Key : 0;
                        if (boneSize == 1) w.Write((byte)bone); else if (boneSize == 2) w.Write((ushort)bone); else w.Write((uint)bone);
                        w.Write(k < v.Weights.Count ? (float)v.Weights[k].Value : 0f);
                    }
                int faceSize = s.Verts.Count <= 0xFF ? 1 : s.Verts.Count <= 0xFFFF ? 2 : 4;
                foreach (var f in s.Faces)
                    foreach (int c in f) { if (faceSize == 1) w.Write((byte)c); else if (faceSize == 2) w.Write((ushort)c); else w.Write((uint)c); }
                w.Write(mats.IndexOf(s.Material));
            }
            foreach (var name in mats)
            {
                w.Write(Encoding.UTF8.GetBytes(name)); w.Write((byte)0);
                w.Write((byte)1); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); // simple material, no image paths
            }
            w.Flush();
            return ms.ToArray();
        }

        // ------------------------------------------------------------------ xmodel GDT entry

        // every xmodel.gdf key with APE's default (deffiles\xmodel.awi), as APE saves them
        static List<KeyValuePair<string, string>> XModelGdtDefaults()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "arabicUnsafe", "0" }, { "autogenLowestLod", "0" }, { "autogenLowestLodPercent", "13" }, { "autogenLowLod", "0" }, { "autogenLowLodPercent", "25" },
                { "autogenMediumLod", "0" }, { "autogenMediumLodPercent", "50" }, { "boneControllers", "" }, { "boneStabilizers", "" }, { "BulletCollisionFile", "" },
                { "BulletCollisionLOD", "None" }, { "BulletCollisionRigid", "0" }, { "CollisionMap", "" }, { "cullOutDiameter", "0" }, { "cullOutOffsetCP", "1" },
                { "cullOutOffsetMP", "1" }, { "customAutogenParams", "0" }, { "DetailShadows", "0" }, { "doNotUse", "0" }, { "dropLOD", "Auto" }, { "filename", "" },
                { "forceLowestLodRigid", "0" }, { "forceLowLodRigid", "0" }, { "forceMediumLodRigid", "0" }, { "forceResident", "0" }, { "fp32", "0" },
                { "germanUnsafe", "0" }, { "heroAsset", "0" }, { "heroLighting", "0" }, { "highLodDist", "0" }, { "hitBoxModel", "" }, { "isSiege", "0" },
                { "japaneseUnsafe", "0" }, { "LODBiasOffsetCP", "0" }, { "LODBiasOffsetMP", "0" }, { "LODBiasPercent", "0" }, { "LodColorPriority", "0.008" },
                { "lodNormalPriority", "1.54" }, { "lodPositionPriority", "12" }, { "lodPresets", "performance" }, { "LodUvPriority", "3.5" }, { "lowestLod", "" },
                { "lowestLodDist", "0" }, { "lowLod", "" }, { "lowLodDist", "0" }, { "materials", "" }, { "mediumLod", "" }, { "mediumLodDist", "0" },
                { "noCastShadow", "0" }, { "noOutdoorOcclude", "0" }, { "notInEditor", "0" }, { "physicsConstraints", "" }, { "physicsPreset", "" },
                { "preserveOriginalUVs", "0" }, { "scale", "1" }, { "scaleCollMap", "0" }, { "ShadowLOD", "Auto" }, { "skinOverride", "" }, { "type", "rigid" },
                { "usage_attachment", "0" }, { "usage_hero", "0" }, { "usage_view", "0" }, { "usage_weapon", "0" }, { "usage_zombie_body", "0" }, { "usage_zombie_world_prop", "0" },
            };
            for (int l = 4; l <= 7; l++)
            {
                d["autogenLod" + l] = "0"; d["autogenLod" + l + "Percent"] = "13"; d["forceLod" + l + "Rigid"] = "0"; d["lod" + l + "Dist"] = "0"; d["lod" + l + "File"] = "";
            }
            for (int s = 0; s < 16; s++)
                foreach (var k in new[] { "Name", "OffsetPitch", "OffsetRoll", "OffsetX", "OffsetY", "OffsetYaw", "OffsetZ", "ParentTag" })
                    d["submodel" + s + "_" + k] = k == "Name" || k == "ParentTag" ? "" : "0";
            return d.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // XSurface flags (debug ELF enum): XSURFACE_FLAG_SKINNED 0x2, CONSTANT_COLOR 0x4, SIEGE_SKIN 0x8, STREAMED 0x10,
        // UMBRA_OCCLUDER 0x20, DEFORMED 0x80, BLEND_TARGETS 0x100
        const int SurfSkinned = 0x2, SurfDeformed = 0x80;

        // BO3's "type" from BO4's own marking: a model whose surfaces BO4 flags skinned / deformed is animated (the Cordite's
        // guns, view mags, bolts), one with none is rigid (single-bone parts, world mags); blended weights always animate
        static string ModelType(ModelData m, IList<ModelData> lods)
        {
            string n = (m.Name ?? "").ToLowerInvariant();
            if (n.Contains("viewhands") || n.Contains("viewarms")) return "viewhands";
            bool skinned = lods.Any(l => l.Surfaces.Any(s => (s.Flags & (SurfSkinned | SurfDeformed)) != 0));
            return skinned || lods.Max(l => l.MaxInfluence) > 1 ? "animated" : "rigid";
        }

        /// <summary>The LODs an export writes, best first: every LOD (Models tab > Settings > All LODs) or the best one.</summary>
        public List<ModelData> LodsToWrite(ModelData m) { return ModelAllLods && m.Lods.Count > 0 ? m.Lods.ToList() : new List<ModelData> { m }; }

        /// <summary>The model's xmodel GDT entry, with // notes for the preview. lods = the LODs written, best first: the first is
        /// "filename", the rest mediumLod / lowLod / lowestLod / lod4-7File (distances 0: BO3 picks LODs itself, like BO4).</summary>
        public string XModelGdt(ModelData m, IList<ModelData> lods = null)
        {
            if (lods == null || lods.Count == 0) lods = LodsToWrite(m);
            var f = XModelGdtDefaults();
            Action<string, string> set = (k, v) => { int i = f.FindIndex(p => p.Key == k); f[i] = new KeyValuePair<string, string>(k, v); };
            string folder = Path.Combine("black_ops_4", ModelSubFolder(m.Name));
            set("filename", Path.Combine(folder, ModelBinName(m.Name, lods[0].Lod, true)).Replace("\\", "\\\\"));
            for (int i = 1; i < lods.Count && i <= LodFileKeys.Length; i++)
                set(LodFileKeys[i - 1], Path.Combine(folder, ModelBinName(m.Name, lods[i].Lod, false)).Replace("\\", "\\\\"));
            set("type", ModelType(m, lods));
            if (!string.IsNullOrEmpty(m.PhysPreset)) set("physicsPreset", m.PhysPreset);
            if (!string.IsNullOrEmpty(m.PhysConstraints) && !m.PhysConstraints.StartsWith("hash_")) set("physicsConstraints", m.PhysConstraints);
            string bullet = BulletCollisionLod(m, lods);
            set("BulletCollisionLOD", bullet);
            if (bullet == "Custom") set("BulletCollisionFile", Path.Combine(folder, BulletMeshName(m.Name)).Replace("\\", "\\\\"));
            for (int i = 0; i < m.Submodels.Count && i < 16; i++)
            {
                var s = m.Submodels[i]; string p = "submodel" + i + "_";
                set(p + "Name", s.Model); set(p + "ParentTag", s.ParentTag);
                set(p + "OffsetX", F((float)s.Offset[0])); set(p + "OffsetY", F((float)s.Offset[1])); set(p + "OffsetZ", F((float)s.Offset[2]));
                set(p + "OffsetPitch", F((float)s.Angles[0])); set(p + "OffsetYaw", F((float)s.Angles[1])); set(p + "OffsetRoll", F((float)s.Angles[2]));
            }
            if (m.Collmap) set("CollisionMap", Bo4Asset.SafeFileName(m.Name) + ".map");
            var sb = new StringBuilder();
            sb.Append("// BO4 model " + m.Name + ": " + (m.Bones.Count - m.CosmeticCount) + " bones" + (m.CosmeticCount > 0 ? " + " + m.CosmeticCount + " cosmetic (written as NUMCOSMETICS, after the others)" : "")
                + ", " + m.LodCount + " LODs\n");
            for (int i = 0; i < lods.Count; i++)
            {
                var l = lods[i];
                sb.Append("//   " + (i == 0 ? "filename" : i <= LodFileKeys.Length ? LodFileKeys[i - 1] : "(no BO3 slot)") + ": LOD" + l.Lod + " - " + l.VertCount + " verts, " + l.IndexCount / 3 + " tris, "
                    + l.Surfaces.Count + " surfaces" + (l.DataPtr == 0 && l.XpakKey != 0 ? " (streamed - read from Black Ops 4's xpaks)" : "") + "\n");
            }
            sb.Append("// LOD distances stay 0: BO3 picks LODs by screen size itself (its xmodel.awi hides them), as BO4 does\n");
            sb.Append("// materials: " + string.Join(", ", lods.SelectMany(l => l.Surfaces).Select(s => s.Material).Distinct()) + " - export them from Materials (and their textures from Images)\n");
            if (m.Collmap) sb.Append("// CollisionMap: export the model's collision from Raw files > Collision maps\n");
            sb.Append("// physics preset: " + (string.IsNullOrEmpty(m.PhysPreset) ? "none" : m.PhysPreset + " (export it from Physics presets)") + "\n");
            int ctris = m.CollSurfs.Sum(c => c.Tris.Count);
            sb.Append("// bullet collision: " + (bullet == "None" ? "none in BO4" : bullet == "Custom"
                ? "BO4's own " + ctris + "-triangle mesh (" + string.Join(", ", m.CollSurfs.Select(c => c.Tris.Count + " tris on " + (c.Bone < m.Bones.Count ? m.Bones[c.Bone].Name : "bone " + c.Bone) + (c.Surface != null ? " (" + c.Surface + ")" : ""))) + ") -> " + BulletMeshName(m.Name)
                : "the " + bullet + " LOD's triangles (" + ctris + ", as BO4)") + "\n");
            if (m.Submodels.Count > 0) sb.Append("// submodels: " + string.Join(", ", m.Submodels.Select(s => s.Model + (s.ParentTag.Length > 0 ? " on " + s.ParentTag : ""))) + (m.Submodels.Count > 16 ? " - BO3 has 16 slots, the rest left out" : "") + " - export those models too\n");
            if (!string.IsNullOrEmpty(m.PhysConstraints) && m.PhysConstraints.StartsWith("hash_")) sb.Append("// BO4 physics constraints " + m.PhysConstraints + " (no name, not exported) - left out\n");
            sb.Append("// usage_* flags aren't read from BO4 yet - BO3's defaults\n");
            foreach (var n in lods.SelectMany(l => l.Notes).Distinct()) sb.Append("// " + n + "\n");
            sb.Append(GdtOpen());
            GdtEntry(sb, m.Name, "xmodel", f);
            sb.Append(GdtClose());
            return sb.ToString();
        }

        string ExportXModelPreview(long header, string name)
        {
            var m = ReadModel(header, name);
            var lods = LodsToWrite(m);
            string lodRange = lods.Count == 1 ? "LOD" + lods[0].Lod : "LOD" + lods[0].Lod + "-" + lods[lods.Count - 1].Lod;
            var formats = new List<string>();
            if (ModelBin) formats.Add(lodRange + " .xmodel_bin + the entry in source_data\\" + Bo4Asset.CombinedGdtFor(Bo4AssetType.XModel));
            if (ModelCast) formats.Add(lodRange + " .cast");
            if (ModelSEModel) formats.Add(lodRange + " .semodel");
            var sb = new StringBuilder();
            sb.Append("// writes to " + ModelFolder(name) + ": " + (formats.Count > 0 ? string.Join("; ", formats) : "nothing - tick a format in the Models tab's Settings") + "\n");
            if (m.CosmeticCount > 0)
                sb.Append("// cosmetic bones: " + string.Join(", ", m.Bones.Where(b => b.Cosmetic).Select(b => b.Name + " (on " + m.Bones[b.Parent].Name + ")")) + "\n");
            sb.Append(XModelGdt(m, lods));
            return sb.ToString();
        }
    }

    /// <summary>LZ4 block compression (the format BO3's *LZ4* .xmodel_bin files hold) - greedy, 64 KB window.</summary>
    static class Lz4
    {
        public static byte[] Compress(byte[] src)
        {
            int n = src.Length;
            var o = new MemoryStream(n / 2 + 64);
            var table = new int[1 << 16];
            for (int k = 0; k < table.Length; k++) table[k] = -1;
            int anchor = 0, i = 0;
            const int MinMatch = 4, LastLiterals = 5, MfLimit = 12;
            if (n > MfLimit)
            {
                int limit = n - MfLimit;
                while (i < limit)
                {
                    uint seq = BitConverter.ToUInt32(src, i);
                    int h = (int)((seq * 2654435761u) >> 16);
                    int r = table[h]; table[h] = i;
                    if (r >= 0 && i - r <= 0xFFFF && BitConverter.ToUInt32(src, r) == seq)
                    {
                        int len = MinMatch, maxEnd = n - LastLiterals;
                        while (i + len < maxEnd && src[r + len] == src[i + len]) len++;
                        Sequence(o, src, anchor, i - anchor, i - r, len);
                        int end = i + len;
                        // keep the table filled across the match (cheap: every other position)
                        for (int p = i + 1; p < end && p < limit; p += 2) table[(int)((BitConverter.ToUInt32(src, p) * 2654435761u) >> 16)] = p;
                        i = end; anchor = i;
                        continue;
                    }
                    i++;
                }
            }
            Literals(o, src, anchor, n - anchor);
            return o.ToArray();
        }

        static void Length(Stream o, int v) { while (v >= 255) { o.WriteByte(255); v -= 255; } o.WriteByte((byte)v); }

        static void Sequence(Stream o, byte[] src, int litStart, int litLen, int offset, int matchLen)
        {
            int ml = matchLen - 4;
            o.WriteByte((byte)((Math.Min(litLen, 15) << 4) | Math.Min(ml, 15)));
            if (litLen >= 15) Length(o, litLen - 15);
            o.Write(src, litStart, litLen);
            o.WriteByte((byte)offset); o.WriteByte((byte)(offset >> 8));
            if (ml >= 15) Length(o, ml - 15);
        }

        static void Literals(Stream o, byte[] src, int litStart, int litLen)
        {
            o.WriteByte((byte)(Math.Min(litLen, 15) << 4));
            if (litLen >= 15) Length(o, litLen - 15);
            o.Write(src, litStart, litLen);
        }
    }
}
