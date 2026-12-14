using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Works out where a BO4 technique set keeps each material setting by disassembling its main pixel shader.
    ///
    /// Retail BO4 has no names for material constants, and every technique-set variant lays them out differently. But the
    /// shader code shows what each value does: the gloss range is lerped by the gloss map and scaled by 1/17, the falloff
    /// is pow(N.V, x) with a zero check, depth gets +0.00001 and offsets the glow texture, and so on.
    ///
    /// Technique k (techset +0x28 + k*8) binds part of the material's constant buffer as CB0: the material's view k
    /// (material +0xC0 + k*8 -> +0x40 offset, +0x44 size) says which part, so CB0[row].comp is buffer offset
    /// view offset + row * 16 + comp * 4. Opaque types read their settings in the G-buffer techniques (k 3/4), forward
    /// types (emissive, transparent, glass) in k 6. Every technique with a view is checked; the first find wins.
    ///
    /// Shader bytecode is standard DXBC; D3DDisassemble (d3dcompiler_47.dll) ships with Windows.
    /// </summary>
    public sealed class ShaderAnalyzer
    {
        const int Techniques = 12; // material views +0xC0..+0x118

        readonly ProcessMemory mem;
        readonly Dictionary<long, Dictionary<string, List<int>>> cache = new Dictionary<long, Dictionary<string, List<int>>>();

        readonly Func<uint, string> semanticName;

        /// <param name="semanticName">Texture slot name from its R_HashString hash (e.g. colorMapDetail2), for layered materials.</param>
        public ShaderAnalyzer(ProcessMemory mem, Func<uint, string> semanticName = null) { this.mem = mem; this.semanticName = semanticName; }

        // Technique k's texture registers -> slot names, from its resource table (technique +0x28: 12-byte records
        // [descriptor][count][R_HashString name]; a texture's descriptor is 0x0101 | register << 16; +0x11 / +0x12 counts)
        Dictionary<string, string> TextureNames(long techset, int k)
        {
            var names = new Dictionary<string, string>();
            if (semanticName == null) return names;
            long technique = mem.ReadInt64(techset + 0x28 + k * 8);
            if (!Valid(technique)) return names;
            var tb = mem.Read(technique, 0x40);
            int count = tb[0x11] + tb[0x12];
            long table = BitConverter.ToInt64(tb, 0x28);
            if (!Valid(table) || count <= 0 || count > 128) return names;
            var rb = mem.Read(table, count * 12);
            for (int i = 0; i < count; i++)
            {
                uint desc = BitConverter.ToUInt32(rb, i * 12), hash = BitConverter.ToUInt32(rb, i * 12 + 8);
                if ((desc & 0xFFFF) == 0x0101) names["t" + (desc >> 16)] = semanticName(hash);
            }
            return names;
        }

        // Technique k's named constants: records whose descriptor's low byte is 0x81 carry the BO3 GDT key's
        // R_HashString and its byte offset in the technique's view (desc >> 16) - e.g. backlightScatterColor @0x10.
        // Only a few are named; the rest of the buffer is unnamed.
        Dictionary<string, int> ConstantNames(long techset, int k)
        {
            var names = new Dictionary<string, int>();
            if (semanticName == null) return names;
            long technique = mem.ReadInt64(techset + 0x28 + k * 8);
            if (!Valid(technique)) return names;
            var tb = mem.Read(technique, 0x40);
            int count = tb[0x11] + tb[0x12];
            long table = BitConverter.ToInt64(tb, 0x28);
            if (!Valid(table) || count <= 0 || count > 128) return names;
            var rb = mem.Read(table, count * 12);
            for (int i = 0; i < count; i++)
            {
                uint desc = BitConverter.ToUInt32(rb, i * 12), hash = BitConverter.ToUInt32(rb, i * 12 + 8);
                string n;
                if ((desc & 0xFF) == 0x81 && !(n = semanticName(hash)).StartsWith("hash_")) names[n] = (int)(desc >> 16);
            }
            return names;
        }

        /// <summary>The last technique that couldn't be read, for diagnosing (its layout entries are just missing).</summary>
        public string LastError { get; private set; }

        /// <summary>Setting name -> byte offset (the first place found), for this material's technique set.</summary>
        public Dictionary<string, int> Layout(long material, int cbSize)
        {
            var d = new Dictionary<string, int>();
            foreach (var kv in Candidates(material, cbSize)) d[kv.Key] = kv.Value[0];
            return d;
        }

        /// <summary>
        /// Setting name -> every byte offset it's read from (one per technique that uses it), for this material's technique
        /// set. Passes can hold their own copy, and not every pass's copy is filled in (effects), so callers pick the one
        /// with a real value. Cached per technique set - its materials share the same views.
        /// </summary>
        public Dictionary<string, List<int>> Candidates(long material, int cbSize)
        {
            long techset = mem.ReadInt64(material + 0x30);
            Dictionary<string, List<int>> all;
            if (cache.TryGetValue(techset, out all)) return all;
            all = new Dictionary<string, List<int>>();
            for (int k = 0; k < Techniques; k++)
            {
                try
                {
                    long view = mem.ReadInt64(material + 0xC0 + k * 8);
                    if (!Valid(view)) continue;
                    var vb = mem.Read(view + 0x40, 8);
                    int offset = BitConverter.ToInt32(vb, 0), size = BitConverter.ToInt32(vb, 4);
                    if (size <= 0 || offset < 0 || offset + size > cbSize) continue;
                    var found = new Dictionary<string, int>();
                    string ps = Shader(techset, k, 0x18), vs = Shader(techset, k, 0x10);
                    if (ps != null)
                    {
                        var lines = ps.Split('\n');
                        Detect(lines, found, offset);
                        DetectExtra(lines, found, offset);
                        var tex = TextureNames(techset, k);
                        // layered materials, and lit_micro_tiled (one rotated / scaled / world-space tiling layer, no mix map)
                        if (tex.ContainsValue("mixMap") || Array.Exists(lines, x => x.TrimStart().StartsWith("sincos") && x.Contains("cb0[")))
                            DetectLayers(lines, found, offset, tex);
                        if (tex.Values.Any(n => n != null && (n.StartsWith("detail") || n == "colorMap00"))) DetectDetail(lines, found, offset, tex);
                        if (tex.ContainsValue("emissiveMap1") || tex.ContainsValue("emissiveMap2") || tex.ContainsValue("emissiveMap3"))
                            DetectScrollLayers(lines, found, offset, tex);
                        if (tex.ContainsValue("thicknessMap") && !ConstantNames(techset, k).ContainsKey("backlightScatterColor"))
                            DetectBacklight(lines, found, offset, tex);
                        if (tex.ContainsValue("thinFilmThicknessMap")) DetectThinFilm(lines, found, offset, tex);
                    }
                    if (vs != null) DetectVertex(vs.Split('\n'), found, offset);
                    foreach (var c in ConstantNames(techset, k))
                        if (!found.ContainsKey("const." + c.Key) && c.Value < size) found["const." + c.Key] = offset + c.Value;
                    foreach (var f in found)
                    {
                        List<int> list;
                        if (!all.TryGetValue(f.Key, out list)) all[f.Key] = list = new List<int>();
                        if (!list.Contains(f.Value)) list.Add(f.Value);
                    }
                }
                catch (Exception ex) { LastError = "technique " + k + ": " + ex.GetType().Name + " " + ex.Message; } // unreadable technique - skip it
            }
            cache[techset] = all;
            return all;
        }

        readonly Dictionary<long, bool> alphaTestCache = new Dictionary<long, bool>();

        /// <summary>
        /// Whether the material's technique set alpha-tests: its pixel shaders throw cut-out pixels away with `discard`
        /// (Brutus' barbwire chain does; none of his other materials do). BO4 keeps alpha test inside "lit", BO3 has
        /// separate lit_alphatest types.
        /// </summary>
        public bool AlphaTested(long material)
        {
            long techset = mem.ReadInt64(material + 0x30);
            bool tested;
            if (alphaTestCache.TryGetValue(techset, out tested)) return tested;
            tested = false;
            for (int k = 0; k < Techniques && !tested; k++)
            {
                try
                {
                    string ps = PixelShader(techset, k);
                    if (ps != null && Regex.IsMatch(ps, @"(?m)^\s*discard")) tested = true;
                }
                catch (Exception) { }
            }
            alphaTestCache[techset] = tested;
            return tested;
        }

        readonly Dictionary<long, bool> reticleMeshUvCache = new Dictionary<long, bool>();

        /// <summary>
        /// Whether a reticle technique set maps its reticle texture by the mesh's own UVs: the vertex shader computes BO3's projected
        /// uv (0.5 +- sin(angle) * Color_Map_Scale) but outputs mesh uv + projected * 0.0001 - BO4 reticle_dynamic_post_blur#c78950f1
        /// (the T8 sniper scopes: `mad o1.zw, r0.zzzw, l(0, 0, 0.000100, 0.000100), v1.xxxy`). BO3's projects it (reticle_dynamic_post_blur_t8).
        /// </summary>
        public bool ReticleMeshUv(long material)
        {
            long techset = mem.ReadInt64(material + 0x30);
            bool mesh;
            if (reticleMeshUvCache.TryGetValue(techset, out mesh)) return mesh;
            mesh = false;
            for (int k = 0; k < Techniques && !mesh; k++)
            {
                try
                {
                    string vs = Shader(techset, k, 0x10);
                    if (vs != null && Regex.IsMatch(vs, @"(?m)^\s*mad o\d+\.\w+, r\d+\.\w+, l\([^)]*0\.000100[^)]*\), v\d+\.\w+")) mesh = true;
                }
                catch (Exception) { }
            }
            reticleMeshUvCache[techset] = mesh;
            return mesh;
        }

        readonly Dictionary<long, int> blendCache = new Dictionary<long, int>();

        /// <summary>
        /// The forward pass's blend (k6, else k5): state block (pass +0x00) word 0 holds D3D11_BLEND factors - source in bits 12-15,
        /// destination in bits 8-11. 0x562a = SRC_ALPHA / INV_SRC_ALPHA (all 58 lit_transparent sets, the Spectral Shield's
        /// window and its rune quad), 0x2624 = ONE / INV_SRC_ALPHA (glass), 0x2104 / 0x2124 = ONE / ZERO (lit, opaque emissive).
        /// Returns (source << 4) | destination, or -1 when it can't be read.
        /// </summary>
        public int ForwardBlend(long material)
        {
            long techset = mem.ReadInt64(material + 0x30);
            int blend;
            if (blendCache.TryGetValue(techset, out blend)) return blend;
            blend = -1;
            try
            {
                foreach (int k in new[] { 6, 5 })
                {
                    long technique = mem.ReadInt64(techset + 0x28 + k * 8);
                    if (!Valid(technique)) continue;
                    long pass = mem.ReadInt64(technique + 0x38);
                    if (!Valid(pass)) continue;
                    long state = mem.ReadInt64(pass);
                    if (!Valid(state)) continue;
                    uint word = BitConverter.ToUInt32(mem.Read(state, 4), 0);
                    blend = (int)((word >> 12) & 0xF) << 4 | (int)((word >> 8) & 0xF);
                    break;
                }
            }
            catch (Exception) { }
            blendCache[techset] = blend;
            return blend;
        }

        /// <summary>The forward pass alpha blends (SRC_ALPHA / INV_SRC_ALPHA) - a transparent material whatever its technique set is called.</summary>
        public bool AlphaBlended(long material) { return ForwardBlend(material) == 0x56; }

        readonly Dictionary<long, int> emissiveOverlayCache = new Dictionary<long, int>();

        /// <summary>
        /// A forward glow overlay: the pass samples only the emissive map, has no colour map, scrolls its UVs and scales the glow by the
        /// object's script constant (+36, tint index +40) - BO3's emissive_passthrough_transparent_scroll shader, compiled later
        /// (hash_247dfdceafdf8993, the Spectral Shield's window). scaleRegister = the cb0 register holding UV scale; every other
        /// setting sits at a fixed distance from it. cbOffset = the pass's cb0 view inside the material's constant buffer.
        /// </summary>
        public bool EmissiveOverlay(long material, out int scaleRegister, out int cbOffset)
        {
            const int Pass = 6;
            scaleRegister = -1; cbOffset = 0;
            long techset = mem.ReadInt64(material + 0x30);
            int reg;
            if (!emissiveOverlayCache.TryGetValue(techset, out reg))
            {
                reg = -1;
                try
                {
                    var names = TextureNames(techset, Pass);
                    string ps = names == null ? null : PixelShader(techset, Pass);
                    if (ps != null && names.Count == 1 && names.Values.Contains("emissiveMap")
                        && Regex.IsMatch(ps, @"stride=384\)\([^)]*\)\s+r\d+\.\w+,\s*r\d+\.\w+,\s*l\(36\)") && ps.Contains("sincos"))
                    {
                        // UV offset * UV scale: "mad r2.xy, cb0[3].zwzz, cb0[3].xyxx, r2.xyxx"; the HDR scale and falloff switch confirm the layout
                        var m = Regex.Match(ps, @"mad r\d+\.xy, cb0\[(\d+)\]\.zwzz, cb0\[\1\]\.xyxx, r\d+\.xyxx");
                        if (m.Success)
                        {
                            int n = int.Parse(m.Groups[1].Value);
                            if (Regex.IsMatch(ps, @"mul r\d+\.\w, r\d+\.\w, cb0\[" + (n + 3) + @"\]\.x") && Regex.IsMatch(ps, @"movc r\d+\.\w, cb0\[" + (n + 5) + @"\]\.x,")) reg = n;
                        }
                    }
                }
                catch (Exception) { }
                emissiveOverlayCache[techset] = reg;
            }
            if (reg < 0) return false;
            int size;
            if (!View(material, Pass, out cbOffset, out size)) return false;
            scaleRegister = reg;
            return true;
        }

        readonly Dictionary<long, bool> specRgbCache = new Dictionary<long, bool>();

        /// <summary>Whether any pixel shader of the technique set samples a spec map (specColorMap, specularMapDetail2 / 3) as RGB -
        /// a colour spec (micro-tile layers included, which SpecIsMask doesn't look at).</summary>
        public bool SpecReadsRgb(long material)
        {
            long techset = mem.ReadInt64(material + 0x30);
            bool rgb;
            if (specRgbCache.TryGetValue(techset, out rgb)) return rgb;
            rgb = false;
            for (int k = 0; k < Techniques && !rgb; k++)
            {
                try
                {
                    var names = TextureNames(techset, k);
                    if (names == null) continue;
                    var slots = names.Where(n => n.Value == "specColorMap" || n.Value == "specularMapDetail2" || n.Value == "specularMapDetail3").Select(n => n.Key).ToList();
                    if (slots.Count == 0) continue;
                    string ps = PixelShader(techset, k);
                    if (ps == null) continue;
                    foreach (var slot in slots)
                        foreach (Match m in Regex.Matches(ps, @"(?m)^\s*sample\S*\s+r\d+\.([xyzw]+),[^\r\n]*\b" + slot + @"\."))
                            if (m.Groups[1].Value.Length >= 3) rgb = true;
                }
                catch (Exception) { }
            }
            specRgbCache[techset] = rgb;
            return rgb;
        }

        readonly Dictionary<long, bool> specMaskCache = new Dictionary<long, bool>();

        /// <summary>
        /// Whether the material's technique set reads its spec map as a mask: every pixel shader that samples specColorMap takes
        /// one channel from it (`sample ... r0.w, ..., t7.yzwx`, then lerp(0.04, specColorTint, mask)). Three channels = a colour spec.
        /// Same BO4 slot either way, so only the shader tells them apart (mtl_p8_zm_esc_gutter: a grey map and a copper tint).
        /// </summary>
        public bool SpecIsMask(long material)
        {
            long techset = mem.ReadInt64(material + 0x30);
            bool mask;
            if (specMaskCache.TryGetValue(techset, out mask)) return mask;
            bool sampled = false, colour = false;
            for (int k = 0; k < Techniques && !colour; k++)
            {
                try
                {
                    var names = TextureNames(techset, k);
                    string slot = names == null ? null : names.Where(n => n.Value == "specColorMap").Select(n => n.Key).FirstOrDefault();
                    string ps = slot == null ? null : PixelShader(techset, k);
                    if (ps == null) continue;
                    foreach (Match m in Regex.Matches(ps, @"(?m)^\s*sample\S*\s+r\d+\.([xyzw]+),[^\r\n]*\b" + slot + @"\."))
                    {
                        sampled = true;
                        if (m.Groups[1].Value.Length >= 3) colour = true;
                    }
                }
                catch (Exception) { }
            }
            mask = sampled && !colour;
            specMaskCache[techset] = mask;
            return mask;
        }

        readonly Dictionary<long, bool> decalCache = new Dictionary<long, bool>();

        /// <summary>
        /// Whether the material's G-buffer technique (k3) is a decal's: it writes its alpha into the targets to blend over
        /// what's there (`mov o0.w, rN.w` - opaque types write a constant 0) or fills only some of the three targets
        /// (normal-only / colour-only / AO decals). Checked on zm_escape's 1,936 technique sets: every named decal family
        /// but lit_decal_metallic_fullspec matches, no named non-decal does. For technique sets BO4 doesn't name.
        /// </summary>
        public bool IsDecal(long material) { string outs; return IsDecal(material, out outs); }

        /// <param name="targets">The G-buffer targets the pass writes ("012": 0 = albedo, 1 = normal, 2 = gloss / spec / AO).</param>
        public bool IsDecal(long material, out string targets)
        {
            long techset = mem.ReadInt64(material + 0x30);
            bool decal;
            if (decalCache.TryGetValue(techset, out decal)) { targets = decalTargets[techset]; return decal; }
            decal = false; targets = "";
            try
            {
                string ps = PixelShader(techset, 3);
                if (ps != null)
                {
                    var outs = Regex.Matches(ps, @"dcl_output o(\d)").Cast<Match>().Select(x => x.Groups[1].Value).ToList();
                    targets = string.Concat(outs.OrderBy(x => x));
                    decal = outs.Count > 0 && (Regex.IsMatch(ps, @"(?m)^\s*mov o[01]\.w, r\d+\.w\s*$") || !(outs.Contains("0") && outs.Contains("1") && outs.Contains("2")));
                }
            }
            catch (Exception) { }
            decalCache[techset] = decal; decalTargets[techset] = targets;
            return decal;
        }

        readonly Dictionary<long, string> decalTargets = new Dictionary<long, string>();

        /// <summary>What an effect technique set does, read from its forward pass rather than guessed from names.</summary>
        public sealed class EffectBehavior
        {
            /// <summary>The forward pass samples an emissive (glow) map - BO3's effect_lit_emissive_* types.</summary>
            public bool Emissive;
            /// <summary>The forward pass draws both faces - BO3's _nocull types.</summary>
            public bool NoCull;
            /// <summary>The forward pass offsets the screen position by the colour map (x2 - 1) and samples the scene there.</summary>
            public bool Distortion;
        }

        readonly Dictionary<long, EffectBehavior> effectCache = new Dictionary<long, EffectBehavior>();

        /// <summary>
        /// An effect material's behaviour from its technique set's forward pass (k6; k5 when it has none). Checked on the
        /// 2,050 named effect materials loaded with zm_white (2026-10-28): every _em technique set's forward pass samples
        /// emissiveMap and no _lit one does; the pass state block (pass +0x00) has back-face culling in bit 0x02 of +0x2C
        /// (0x42 culled, 0x40 on every _nocull technique set - and on the tracer / beam-trail one BO3's own tracers use);
        /// only the distortion technique set decodes its colour map to a screen-space offset. Null when it can't be read.
        /// </summary>
        public EffectBehavior Effect(long material)
        {
            long techset = mem.ReadInt64(material + 0x30);
            EffectBehavior e;
            if (effectCache.TryGetValue(techset, out e)) return e;
            e = null;
            try
            {
                foreach (int k in new[] { 6, 5 })
                {
                    string ps = PixelShader(techset, k);
                    if (ps == null) continue;
                    long technique = mem.ReadInt64(techset + 0x28 + k * 8), pass = mem.ReadInt64(technique + 0x38), state = mem.ReadInt64(pass);
                    if (!Valid(state)) continue;
                    e = new EffectBehavior
                    {
                        Emissive = TextureNames(techset, k).ContainsValue("emissiveMap"),
                        NoCull = (mem.Read(state + 0x2C, 1)[0] & 0x02) == 0,
                        Distortion = Regex.IsMatch(ps, @"l\(2\.000000, 2\.000000[^)]*\), l\(-1\.000000")
                            && Regex.IsMatch(ps, @"(?m)^\s*mad r\d+\.\w+, r\d+\.\w+, v\d\.\w+, v0\.\w+"),
                    };
                    break;
                }
            }
            catch (Exception ex) { LastError = "effect behaviour: " + ex.GetType().Name + " " + ex.Message; e = null; }
            effectCache[techset] = e;
            return e;
        }

        /// <summary>The disassembly of technique k's pixel shader, or null.</summary>
        public string PixelShader(long techset, int k) { return Shader(techset, k, 0x18); }

        /// <summary>A colour layer BO4 tints with soft light: the BO4 texture slot (colorMap, colorMapDetail2...) and the tint's
        /// cb0 register + its three components (swizzle, e.g. "xyz" / "yzw").</summary>
        public struct SoftLightTint { public string Semantic; public int Register; public string Swizzle; }

        /// <summary>
        /// The colour layers technique k's pixel shader tints with BO4's soft light, tint^2 * (1 - 2c) + 2c * tint, blended in by
        /// the colour's alpha (2026-11-18: 19 BO4 materials on 14 technique sets - e.g. mtl_eqp_t8_grenade_emp_body #b8d96a7f,
        /// mtl_p8_fxp_fluid_blood lit_backlit #9e7b26f5; everything else tints like BO3, c * lerp(1, tint, alpha)). Found by the
        /// three terms on one colour register: cb0[n]*cb0[n] (tint^2), (c + c) * cb0[n] (2c tint) and -c * 2 + 1.
        /// </summary>
        public List<SoftLightTint> SoftLightTints(long techset, int k)
        {
            var res = new List<SoftLightTint>();
            string ps = PixelShader(techset, k);
            if (ps == null) return res;
            var slots = TextureSlots(techset, k) ?? new Dictionary<string, string>();
            var lines = ps.Split('\n').Select(s => { int c = s.IndexOf("//"); return (c >= 0 ? s.Substring(0, c) : s).Trim(); }).ToArray();
            // the components an operand feeds a destination mask: swizzle character per mask letter (r1.xyw <- .xyxz = x, y, z)
            Func<string, string, string> used = (mask, swz) => new string(mask.Select(l => swz.Length == 4 ? swz["xyzw".IndexOf(l)] : swz[Math.Min(swz.Length - 1, "xyzw".IndexOf(l))]).ToArray());
            var square = new Regex(@"^mul r\d+\.(\w+), cb0\[(\d+)\]\.(\w+), cb0\[\2\]\.\3");
            for (int i = 0; i < lines.Length; i++)
            {
                var q = square.Match(lines[i]);
                if (!q.Success || q.Groups[1].Value.Length < 3) continue;
                int reg = int.Parse(q.Groups[2].Value);
                string sw = used(q.Groups[1].Value, q.Groups[3].Value);
                string colour = null; int doubledAt = -1;
                for (int j = Math.Max(0, i - 40); j < Math.Min(lines.Length, i + 40) && colour == null; j++)
                {
                    var pm = Regex.Match(lines[j], @"^mul r\d+\.(\w+), (r\d+)\.\w+, cb0\[" + reg + @"\]\.(\w+)$");
                    if (!pm.Success || pm.Groups[1].Value.Length < 3 || used(pm.Groups[1].Value, pm.Groups[3].Value) != sw) continue;
                    pm = Regex.Match(lines[j], @"^mul r\d+\.\w+, (r\d+)\.\w+, cb0\[");
                    for (int b = j - 1; b >= Math.Max(0, j - 8); b--)
                    {
                        var am = Regex.Match(lines[b], "^add " + pm.Groups[1].Value + @"\.\w+, (r\d+)\.(\w+), \1\.\2$");
                        if (am.Success) { colour = am.Groups[1].Value; doubledAt = b; break; }
                    }
                }
                if (colour == null) continue;
                bool oneMinus2c = false;
                for (int j = Math.Max(0, doubledAt - 8); j < Math.Min(lines.Length, doubledAt + 12) && !oneMinus2c; j++)
                    oneMinus2c = Regex.IsMatch(lines[j], @"^mad r\d+\.\w+, -" + colour + @"\.\w+, l\(2\.0+, 2\.0+, 2\.0+, [^)]*\), l\(1\.0+, 1\.0+, 1\.0+");
                if (!oneMinus2c) continue;
                for (int b = doubledAt; b >= 0; b--)
                {
                    var sm = Regex.Match(lines[b], @"^sample\S*\s+" + colour + @"\.\w+, [^,]+, (t\d+)\.");
                    if (!sm.Success) continue;
                    string sem;
                    if (slots.TryGetValue(sm.Groups[1].Value, out sem) && !res.Exists(r => r.Semantic == sem))
                        res.Add(new SoftLightTint { Semantic = sem, Register = reg, Swizzle = sw.Substring(0, 3) });
                    break;
                }
            }
            return res;
        }

        /// <summary>The disassembly of one of technique k's shaders (pass +0x10 vertex, +0x18 pixel), or null.</summary>
        public string Shader(long techset, int k, int passOffset)
        {
            var bytes = ShaderCode(techset, k, passOffset);
            return bytes == null ? null : Disassemble(bytes);
        }

        /// <summary>One of technique k's shaders as BO4 has it (DXBC; pass +0x10 vertex, +0x18 pixel), or null.</summary>
        public byte[] ShaderCode(long techset, int k, int passOffset)
        {
            if (techset == 0) return null;
            long technique = mem.ReadInt64(techset + 0x28 + k * 8);
            if (!Valid(technique)) return null;
            long pass = mem.ReadInt64(technique + 0x38);
            if (!Valid(pass)) return null;
            long ps = mem.ReadInt64(pass + passOffset);
            if (!Valid(ps)) return null;
            long code = mem.ReadInt64(ps + 0x18);
            int size = (int)(mem.ReadInt64(ps + 0x20) & 0xFFFFFFFF);
            if (!Valid(code) || size <= 0x20 || size > 0x400000) return null;
            var bytes = mem.Read(code, size);
            return bytes[0] == 'D' && bytes[1] == 'X' && bytes[2] == 'B' && bytes[3] == 'C' ? bytes : null;
        }

        /// <summary>Technique k's texture registers ("t7") -> BO4 slot names, from its resource table.</summary>
        public Dictionary<string, string> TextureSlots(long techset, int k) { return TextureNames(techset, k); }

        /// <summary>Technique k's few named constants -> byte offset within its view of the material's constant buffer.</summary>
        public Dictionary<string, int> NamedConstants(long techset, int k) { return ConstantNames(techset, k); }

        /// <summary>Where technique k's cb0 sits in the material's constant buffer (material view +0x40: offset, size).</summary>
        public bool View(long material, int k, out int offset, out int size)
        {
            offset = size = 0;
            long view = mem.ReadInt64(material + 0xC0 + k * 8);
            if (!Valid(view)) return false;
            var vb = mem.Read(view + 0x40, 8);
            offset = BitConverter.ToInt32(vb, 0);
            size = BitConverter.ToInt32(vb, 4);
            return size > 0 && offset >= 0;
        }

        /// <summary>Material views per technique set (+0xC0 ..).</summary>
        public static int TechniqueCount { get { return Techniques; } }

        static bool Valid(long p) { return p > 0x10000000000L && p < 0x7FF000000000L; }

        // ------------------------------------------------------------------ pattern detection

        static readonly Regex CbRef = new Regex(@"cb0\[(\d+)\]\.([xyzw]+)");

        [ThreadStatic] static int Cb0Base; // the view offset of the technique being read

        static int Offset(Match m, int comp = 0)
        {
            int row = int.Parse(m.Groups[1].Value);
            string sw = m.Groups.Count > 2 ? m.Groups[2].Value : "";
            if (sw.Length == 0) return Cb0Base + row * 16; // whole row (e.g. a .xyz colour)
            return Cb0Base + row * 16 + Math.Max(0, "xyzw".IndexOf(sw[Math.Min(comp, sw.Length - 1)])) * 4;
        }

        static string Dest(string line)
        {
            var m = Regex.Match(line.Trim(), @"^\S+\s+(r\d+)"); // opcodes like sample_indexable(texture2d)(float,...) have no spaces
            return m.Success ? m.Groups[1].Value : null;
        }

        static void Detect(string[] l, Dictionary<string, int> o, int baseOffset)
        {
            Cb0Base = baseOffset;
            // Height and gloss can appear once per layer (micro-tile materials): only a single one is the base value; every
            // one is also kept as "<setting>@t<texture register>" so layers can be told apart by their textures
            var heights = new List<int>(); var glosses = new List<int[]>();
            for (int i = 0; i < l.Length; i++)
            {
                string s = l[i].Trim();
                Match m;

                // Normal height: (normal - 0.5) * height + 0.5
                m = Regex.Match(s, @"^mad r\d+\.\w+, cb0\[(\d+)\]\.([xyzw])\w*, r\d+\.\w+, l\(0\.500000, 0\.500000,");
                if (m.Success)
                {
                    heights.Add(Offset(m));
                    string tex = SampledTexture(l, i, 3);
                    if (tex != null) o["normalHeightScale@" + tex] = Offset(m);
                }

                // Gloss range: lerp(min, max, glossMap) then * 1/17
                m = Regex.Match(s, @"^add (r\d+)\.(\w), -cb0\[(\d+)\]\.(\w), cb0\[(\d+)\]\.(\w)");
                if (m.Success && i + 2 < l.Length && l[i + 2].Contains("l(0.058824)"))
                {
                    int min = Cb0Base + int.Parse(m.Groups[3].Value) * 16 + "xyzw".IndexOf(m.Groups[4].Value[0]) * 4;
                    int max = Cb0Base + int.Parse(m.Groups[5].Value) * 16 + "xyzw".IndexOf(m.Groups[6].Value[0]) * 4;
                    glosses.Add(new[] { min, max });
                    string tex = SampledTexture(l, i, 3);
                    if (tex != null) { o["glossRangeMin@" + tex] = min; o["glossRangeMax@" + tex] = max; }
                }

                // Depth: depth + 0.00001, then offsets the glow texture's UVs
                m = Regex.Match(s, @"^add r\d+\.\w, cb0\[(\d+)\]\.([xyzw]), l\(0\.000010\)");
                if (m.Success)
                {
                    if (!o.ContainsKey("depth")) o["depth"] = Offset(m);
                    // The glow texture sampled with those UVs, multiplied by the tint
                    for (int k = i + 1; k < Math.Min(l.Length, i + 6) && !o.ContainsKey("emissiveTint"); k++)
                    {
                        if (!l[k].Contains("sample")) continue;
                        string tex = Dest(l[k]);
                        for (int j = k + 1; j < Math.Min(l.Length, k + 4); j++)
                        {
                            var t = Regex.Match(l[j].Trim(), @"^mul r\d+\.xyz, " + tex + @"\.xyz\w*, cb0\[(\d+)\]\.xyz");
                            if (t.Success) { o["emissiveTint"] = Offset(t); break; }
                        }
                        break;
                    }
                }

                // Falloff: pow(x, falloff) twice (N.V and 1-N.V), picked by invert, skipped when falloff == 0
                m = Regex.Match(s, @"^eq r\d+\.\w, cb0\[(\d+)\]\.([xyzw]), l\(0\.000000\)");
                if (m.Success && !o.ContainsKey("emissiveFalloff") && i >= 2 && Regex.IsMatch(Window(l, i - 8, i), @"log[\s\S]*mul[^\n]*cb0\[" + m.Groups[1].Value + @"\]\." + m.Groups[2].Value + @"[\s\S]*exp"))
                {
                    o["emissiveFalloff"] = Offset(m);
                    for (int k = i - 1; k >= Math.Max(0, i - 3); k--)
                    {
                        var inv = Regex.Match(l[k].Trim(), @"^movc r\d+\.\w, cb0\[(\d+)\]\.([xyzw])");
                        if (inv.Success) { o["invertFalloff"] = Offset(inv); break; }
                    }
                }

                // Gameplay intensity: movc(flag, max(..., global intensity), 1)
                m = Regex.Match(s, @"^movc (r\d+)\.(\w), cb0\[(\d+)\]\.([xyzw]), r\d+\.\w, l\(1\.000000\)");
                if (m.Success && i >= 1 && l[i - 1].Contains("cb2[110].x") && !o.ContainsKey("gameplayIntensity"))
                {
                    o["gameplayIntensity"] = Cb0Base + int.Parse(m.Groups[3].Value) * 16 + "xyzw".IndexOf(m.Groups[4].Value[0]) * 4;
                    string g = m.Groups[1].Value + "." + m.Groups[2].Value;
                    // HDR scale: multiplied straight into the intensity, or into what the intensity is multiplied with
                    var direct = Regex.Match(l[Math.Min(l.Length - 1, i + 1)].Trim(), @"^mul " + Regex.Escape(g) + @", " + Regex.Escape(g) + @", cb0\[(\d+)\]\.([xyzw])");
                    if (direct.Success) o["scaleRGB"] = Offset(direct);
                    else
                    {
                        var use = Regex.Match(l[Math.Min(l.Length - 1, i + 1)].Trim(), @"^mul (r\d+\.\w), \1, " + Regex.Escape(g));
                        if (use.Success)
                            for (int k = i - 1; k >= Math.Max(0, i - 80); k--)
                            {
                                var h = Regex.Match(l[k].Trim(), @"^mul " + Regex.Escape(use.Groups[1].Value) + @", " + Regex.Escape(use.Groups[1].Value) + @", cb0\[(\d+)\]\.([xyzw])");
                                if (h.Success) { o["scaleRGB"] = Offset(h); break; }
                            }
                    }
                }

                // Emissive tint as the first stop of a colour ramp (lerp chain with a white default)
                m = Regex.Match(s, @"^add (r\d+)\.xyz, -cb0\[(\d+)\]\.xyz\w*, cb0\[(\d+)\]\.xyz");
                if (m.Success && !o.ContainsKey("emissiveTint") && i + 2 < l.Length && l[i + 1].Contains("cb0[" + m.Groups[2].Value + "].xyz")
                    && l[i + 2].Contains("l(1.000000,1.000000,1.000000,0)"))
                    o["emissiveTint"] = Cb0Base + int.Parse(m.Groups[2].Value) * 16;

                // Effects - desaturation: lerp(colour, luminance(colour), amount)
                m = Regex.Match(s, @"^mad r\d+\.xyz, cb0\[(\d+)\]\.([xyzw])\w*, r\d+\.xyz\w*, r\d+\.xyz");
                if (m.Success && !o.ContainsKey("desaturationAmount") && Window(l, i - 2, i - 1).Contains("l(0.212600, 0.715200, 0.072200"))
                    o["desaturationAmount"] = Offset(m);

                // Effects - shadow pass: alpha = 1 - x * s, where s = sqrt(ShadowTransparency) (BO3 test: 5.5 -> 2.3452)
                m = Regex.Match(s, @"^mad_sat o0\.w, -r\d+\.\w, cb0\[(\d+)\]\.([xyzw]), l\(1\.000000\)");
                if (m.Success && !o.ContainsKey("shadowOpacitySqrt")) o["shadowOpacitySqrt"] = Offset(m);

                // Effects - levels: (in min, in max, out min, out max), skipped when they're (0, 1, 0, 1)
                m = Regex.Match(s, @"^eq r\d+\.xyzw, cb0\[(\d+)\]\.xyzw, l\(0\.000000, 1\.000000, 0\.000000, 1\.000000\)");
                if (m.Success && !o.ContainsKey("levels")) o["levels"] = Offset(m);
            }

            // A single height / gloss range in the shader is the material's own; several mean layers (left to the
            // "@t<n>" entries)
            if (heights.Count == 1 && !o.ContainsKey("normalHeightScale")) o["normalHeightScale"] = heights[0];
            if (glosses.Count == 1 && !o.ContainsKey("glossRangeMin")) { o["glossRangeMin"] = glosses[0][0]; o["glossRangeMax"] = glosses[0][1]; }
            if (heights.Count > 1) o["layeredHeights"] = heights.Count;
            if (glosses.Count > 1) o["layeredGlosses"] = glosses.Count;
        }

        // ------------------------------------------------------------------ layered (micro-tile) materials
        // Each layer samples its own textures, so a setting belongs to the layer whose texture it feeds:
        //   layer 1 = colorMap / specColorMap / glossMap / detailMap1, layer 2 = colorMapDetail2 / specularMapDetail2 /
        //   glossMapDetail2 / detailMap2, layer 3 = the Detail3 / detailMap3 set (BO4's 3-layer variants), mix = mixMap.
        // Per layer: rotation (sincos), UV scale (uv * cb0.xy), world-space switch (movc world/mesh UVs), albedo tint
        // (lerp(1, tint, colour alpha)), gloss range (lerp(min, max, gloss) / 17), detail normal height, spec tint
        // (cb0.xyz - 0.04 blend). Mix: UV scale. Keys: "mt1.*", "mt2.*", "mt3.*", "mtmix.*".

        static int LayerOf(string tex)
        {
            if (tex == null) return -1;
            if (tex == "mixMap") return 0;
            if (tex.Contains("Detail3") || tex == "detailMap3") return 3;
            if (tex.Contains("Detail2") || tex == "detailMap2") return 2;
            if (tex == "colorMap" || tex == "specColorMap" || tex == "glossMap" || tex == "detailMap1" || tex == "detailMap") return 1;
            return -1;
        }

        static int CompOffset(string row, char comp) { return Cb0Base + int.Parse(row) * 16 + Math.Max(0, "xyzw".IndexOf(comp)) * 4; }

        // The cb0 component a write-masked instruction puts in its first written component: `.zw = cb0[5].xxxy` -> x, y
        static char Aligned(string mask, string swizzle, int n)
        {
            char c = mask[Math.Min(n, mask.Length - 1)];
            return swizzle[Math.Min("xyzw".IndexOf(c), swizzle.Length - 1)];
        }

        static readonly Regex SrcReg = new Regex(@"(?<![\w\[])(r\d+)\.([xyzw]+)");

        // The texture whose sample last wrote reg.comp before line i (component-aware, one hop), or null. No line window: the
        // search ends at the component's last write anyway, and 3-layer micro tile shaders sample the detail spec maps ~190
        // lines before their spec tint lerp (a 160-line window lost layer 2 / 3 spec tints on 1441 of 1913 materials).
        static string WrittenBySample(string[] l, int i, string reg, char comp)
        {
            for (int k = i - 1; k >= 0; k--)
            {
                var d = Regex.Match(l[k].Trim(), @"^\S+\s+(r\d+)\.([xyzw]+),");
                if (!d.Success || d.Groups[1].Value != reg || d.Groups[2].Value.IndexOf(comp) < 0) continue;
                var t = Regex.Match(l[k].Trim(), @"^sample\S*\s.*\b(t\d+)\.");
                return t.Success ? t.Groups[1].Value : null;
            }
            return null;
        }

        // The texture and channel a sample put in reg.comp before line i (one hop): "sample r4.xz, uv, t11.xzyw" gives
        // r4.x = t11 red, r4.z = t11 green (the swizzle is indexed by the destination component)
        static bool SampledChannel(string[] l, int i, string reg, char comp, out string texture, out char channel)
        {
            texture = null; channel = '\0';
            for (int k = i - 1; k >= 0; k--)
            {
                var d = Regex.Match(l[k].Trim(), @"^\S+\s+(r\d+)\.([xyzw]+),");
                if (!d.Success || d.Groups[1].Value != reg || d.Groups[2].Value.IndexOf(comp) < 0) continue;
                var t = Regex.Match(l[k].Trim(), @"^sample\S*\s.*\b(t\d+)\.([xyzw]{4})");
                if (!t.Success) return false;
                texture = t.Groups[1].Value;
                channel = t.Groups[2].Value["xyzw".IndexOf(comp)];
                return true;
            }
            return false;
        }

        // Whether reg.comp, as of line i, was last written by a load from the model instance record (stride 384) at byte
        // `offset` (the first loaded component; .z of "r0.xz ... t0.xxyx" is offset + 4)
        static bool FromInstance(string[] l, int i, string reg, char comp, int offset)
        {
            for (int k = i - 1; k >= 0; k--)
            {
                // (structured loads have a space in the opcode: "ld_structured_indexable(structured_buffer, stride=384)(..)")
                var d = Regex.Match(l[k].Trim(), @"^\S+(?:\s+stride=\S+)?\s+(r\d+)\.([xyzw]+),");
                if (!d.Success || d.Groups[1].Value != reg || d.Groups[2].Value.IndexOf(comp) < 0) continue;
                var ld = Regex.Match(l[k].Trim(), @"stride=384\)\S*\s+r\d+\.(\w+),\s*\S+,\s*l\((\d+)\)");
                return ld.Success && ld.Groups[1].Value.IndexOf(comp) == 0 && int.Parse(ld.Groups[2].Value) == offset;
            }
            return false;
        }

        // The layer (and texture name) of the first source register on line i that comes straight from a sample
        static int SourceLayer(string[] l, int i, Dictionary<string, string> tex, out string name)
        {
            name = null;
            var ms = SrcReg.Matches(l[i].Trim());
            for (int n = 1; n < ms.Count; n++) // 0 = destination
            {
                string t = WrittenBySample(l, i, ms[n].Groups[1].Value, ms[n].Groups[2].Value[0]);
                if (t != null && tex.TryGetValue(t, out name) && LayerOf(name) >= 0) return LayerOf(name);
            }
            return -1;
        }

        // The height a detail normal sampled on line i is scaled by: decoded (* 1.992188 - 1), then `mad n, cb0, ...` -
        // its components are followed (other normals can share the register: r6.xy layer 1, r6.zw layer 2). -1 if none.
        static int DetailHeight(string[] l, int i)
        {
            string s = l[i].Trim();
            var dest = Regex.Match(s, @"^\S+\s+(r\d+)\.(\w+)");
            if (!dest.Success) return -1;
            var comps = new HashSet<string>();
            foreach (char c in dest.Groups[2].Value) comps.Add(dest.Groups[1].Value + c);
            bool decoded = false;
            for (int k = i + 1; k < Math.Min(l.Length, i + 90); k++)
            {
                string ln = l[k].Trim();
                var ops = SrcReg.Matches(ln);
                if (ops.Count == 0) continue;
                bool reads = false;
                for (int n = 1; n < ops.Count && !reads; n++)
                    foreach (char c in ops[n].Groups[2].Value) if (comps.Contains(ops[n].Groups[1].Value + c)) { reads = true; break; }
                var h = Regex.Match(ln, @"^mad r\d+\.\w+, (r\d+)\.(\w+), cb0\[(\d+)\]\.([xyzw])");
                if (decoded && reads && h.Success && comps.Contains(h.Groups[1].Value + h.Groups[2].Value[0]))
                    return CompOffset(h.Groups[3].Value, h.Groups[4].Value[0]);
                bool decode = reads && ln.Contains("1.992188");
                if (decode) decoded = true;
                // a write replaces those components - with the decoded normal, or with something else
                foreach (char c in ops[0].Groups[2].Value)
                    if (decode) comps.Add(ops[0].Groups[1].Value + c); else comps.Remove(ops[0].Groups[1].Value + c);
                if (comps.Count == 0) break;
            }
            return -1;
        }

        // Detail textures outside micro-tile layers ("dt.<slot>.scaleX/Y", "dt.<slot>.height"): the UV scale is
        // `mul uv, v1 (mesh UVs), cb0` straight before the sample; the height is the traced `mad` above, or - multidetail,
        // where a mask picks one of four detail normals per branch - `mul h, mask channel, cb0` right after the sample.
        static void DetectDetail(string[] l, Dictionary<string, int> o, int baseOffset, Dictionary<string, string> tex)
        {
            Cb0Base = baseOffset;
            Action<string, int> put = (k, v) => { if (!o.ContainsKey(k)) o[k] = v; };
            for (int i = 0; i < l.Length; i++)
            {
                string s = l[i].Trim(), name;
                if (!s.StartsWith("sample")) continue;
                var t = Regex.Match(s, @"\b(t\d+)\.");
                // (colorMap00 = lit_flag's colour detail: scale only)
                if (!t.Success || !tex.TryGetValue(t.Groups[1].Value, out name) || name == "detailNormalMask"
                    || !(name.StartsWith("detail") || name == "colorMap00")) continue;
                string p = "dt." + name + ".";
                var coord = Regex.Match(s, @"^\S+\s+r\d+\.\w+,\s*(r\d+)\.");
                if (coord.Success)
                    for (int k = i - 1; k >= Math.Max(0, i - 3); k--)
                    {
                        var sc = Regex.Match(l[k].Trim(), @"^mul " + coord.Groups[1].Value + @"\.(\w+), v\d+\.\w+, cb0\[(\d+)\]\.(\w+)");
                        if (!sc.Success) continue;
                        put(p + "scaleX", CompOffset(sc.Groups[2].Value, Aligned(sc.Groups[1].Value, sc.Groups[3].Value, 0)));
                        put(p + "scaleY", CompOffset(sc.Groups[2].Value, Aligned(sc.Groups[1].Value, sc.Groups[3].Value, 1)));
                        break;
                    }
                if (!name.StartsWith("detail")) continue;
                int h = DetailHeight(l, i);
                if (h < 0)
                    for (int k = i + 1; k < Math.Min(l.Length, i + 3) && h < 0; k++)
                    {
                        var mh = Regex.Match(l[k].Trim(), @"^mul r\d+\.\w, (r\d+)\.(\w), cb0\[(\d+)\]\.([xyzw])");
                        string mt;
                        if (mh.Success && (mt = WrittenBySample(l, k, mh.Groups[1].Value, mh.Groups[2].Value[0])) != null
                            && tex.TryGetValue(mt, out name) && name == "detailNormalMask")
                            h = CompOffset(mh.Groups[3].Value, mh.Groups[4].Value[0]);
                    }
                if (h >= 0) put(p + "height", h);
            }
        }

        static void DetectLayers(string[] l, Dictionary<string, int> o, int baseOffset, Dictionary<string, string> tex)
        {
            Cb0Base = baseOffset;
            Action<string, int> put = (k, v) => { if (!o.ContainsKey(k)) o[k] = v; };
            Func<int, string> prefix = layer => "mt" + (layer == 0 ? "mix" : layer.ToString()) + ".";
            for (int i = 0; i < l.Length; i++)
            {
                string s = l[i].Trim(), name;
                Match m;

                if (s.StartsWith("sample"))
                {
                    var t = Regex.Match(s, @"\b(t\d+)\.");
                    if (!t.Success || !tex.TryGetValue(t.Groups[1].Value, out name)) continue;
                    int layer = LayerOf(name);
                    if (layer < 0) continue;
                    string p = prefix(layer);
                    // a layer spec map sampled as RGB: some variants (grenade_concussion_glossy_metal, #996a796c) blend the
                    // layers' colour spec maps as they are, no tint - marked so the export writes a white tint, not BO3's default
                    if (name == "specColorMap" || name.StartsWith("specularMapDetail"))
                    {
                        var dm = Regex.Match(s, @"^\S+\s+r\d+\.([xyzw]+),");
                        if (dm.Success && dm.Groups[1].Value.Length >= 3) put(p + "specRgb", 0);
                    }
                    var coord = Regex.Match(s, @"^\S+\s+(r\d+)\.\w+,\s*(r\d+)\.");
                    if (!coord.Success) continue; // mesh UVs straight from the vertex (v1) - no layer settings
                    string uv = coord.Groups[2].Value;

                    if (layer == 0)
                    {
                        // mix map: uv * cb0 straight before the sample
                        for (int k = i - 1; k >= Math.Max(0, i - 3); k--)
                        {
                            var sc = Regex.Match(l[k].Trim(), @"^mul " + uv + @"\.(\w+), v\d+\.\w+, cb0\[(\d+)\]\.(\w+)");
                            if (!sc.Success) continue;
                            put(p + "scaleX", CompOffset(sc.Groups[2].Value, Aligned(sc.Groups[1].Value, sc.Groups[3].Value, 0)));
                            put(p + "scaleY", CompOffset(sc.Groups[2].Value, Aligned(sc.Groups[1].Value, sc.Groups[3].Value, 1)));
                            break;
                        }
                        continue;
                    }

                    // the coords' movc (world-space UVs or mesh UVs), the scale before it and the rotation before that
                    for (int k = i - 1; k >= Math.Max(0, i - 25); k--)
                    {
                        var mv = Regex.Match(l[k].Trim(), @"^movc " + uv + @"\.\w+, cb0\[(\d+)\]\.([xyzw])");
                        if (!mv.Success) continue;
                        put(p + "world", CompOffset(mv.Groups[1].Value, mv.Groups[2].Value[0]));
                        for (int j = k - 1; j >= Math.Max(0, k - 8); j--)
                        {
                            var sc = Regex.Match(l[j].Trim(), @"^mul r\d+\.(\w+), r\d+\.\w+, cb0\[(\d+)\]\.(\w+)");
                            if (!sc.Success) continue;
                            put(p + "scaleX", CompOffset(sc.Groups[2].Value, Aligned(sc.Groups[1].Value, sc.Groups[3].Value, 0)));
                            put(p + "scaleY", CompOffset(sc.Groups[2].Value, Aligned(sc.Groups[1].Value, sc.Groups[3].Value, 1)));
                            break;
                        }
                        for (int j = k - 1; j >= Math.Max(0, k - 20); j--)
                        {
                            var rot = Regex.Match(l[j].Trim(), @"^sincos r\d+\.\w+, r\d+\.\w+, cb0\[(\d+)\]\.([xyzw])");
                            if (rot.Success) { put(p + "rotation", CompOffset(rot.Groups[1].Value, rot.Groups[2].Value[0])); break; }
                        }
                        break;
                    }

                    // detail normal: decoded (* 1.992188 - 1), then scaled by the layer's height - follow its components
                    // (other layers' normals can share the register: r6.xy layer 1, r6.zw layer 2)
                    if (name.StartsWith("detailMap"))
                    {
                        int h = DetailHeight(l, i);
                        if (h >= 0) put(p + "height", h);
                    }
                    continue;
                }

                // albedo tint: lerp(1, tint, colour alpha) = mad(alpha, tint - 1, 1) - the layer is the colour map the alpha
                // comes from (some variants work the tint out before sampling)
                m = Regex.Match(s, @"^add (r\d+)\.(\w+), cb0\[(\d+)\]\.(\w+), l\(([^)]*)\)");
                if (m.Success)
                {
                    var lit = m.Groups[5].Value.Split(',');
                    string mask = m.Groups[2].Value, dst = m.Groups[1].Value;
                    if (lit.Length == 4 && lit["xyzw".IndexOf(mask[0])].Trim().StartsWith("-1.0"))
                        for (int k = i + 1; k < Math.Min(l.Length, i + 40); k++)
                        {
                            var md = Regex.Match(l[k].Trim(), @"^mad r\d+\.\w+, (r\d+)\.(\w)\w*, " + dst + @"\.\w+, l\([^)]*1\.000000");
                            if (!md.Success) continue;
                            string t = WrittenBySample(l, k, md.Groups[1].Value, md.Groups[2].Value[0]);
                            // the blend can come from a mask instead of the colour's alpha - then it's the colour map the
                            // tint multiplies straight after (mul colour.xyz, colour.xyz, tint)
                            if (t == null || !tex.TryGetValue(t, out name) || !name.StartsWith("colorMap"))
                            {
                                t = null;
                                string tinted = Regex.Match(l[k].Trim(), @"^mad (r\d+)").Groups[1].Value;
                                for (int j = k + 1; j < Math.Min(l.Length, k + 4) && t == null; j++)
                                {
                                    var mu = Regex.Match(l[j].Trim(), @"^mul r\d+\.\w+, (r\d+)\.(\w)\w*, (r\d+)\.(\w)\w*$");
                                    if (!mu.Success) continue;
                                    if (mu.Groups[3].Value == tinted) t = WrittenBySample(l, j, mu.Groups[1].Value, mu.Groups[2].Value[0]);
                                    else if (mu.Groups[1].Value == tinted) t = WrittenBySample(l, j, mu.Groups[3].Value, mu.Groups[4].Value[0]);
                                }
                            }
                            if (t != null && tex.TryGetValue(t, out name) && name.StartsWith("colorMap") && LayerOf(name) > 0)
                                put(prefix(LayerOf(name)) + "tint", CompOffset(m.Groups[3].Value, Aligned(mask, m.Groups[4].Value, 0)));
                            break;
                        }
                }

                // gloss range per layer: max - min, then lerp(min, max, gloss map) - one add can hold two layers' ranges
                // (.xy = cb0[9].ywyy - cb0[9].xzxx)
                m = Regex.Match(s, @"^add (r\d+)\.(\w+), -cb0\[(\d+)\]\.(\w+), cb0\[(\d+)\]\.(\w+)");
                if (m.Success)
                {
                    string dst = m.Groups[1].Value, mask = m.Groups[2].Value;
                    for (int n = 0; n < mask.Length; n++)
                    {
                        char cMin = Aligned(mask, m.Groups[4].Value, n), cMax = Aligned(mask, m.Groups[6].Value, n);
                        var lerp = new Regex(@"^mad r\d+\.\w+, (r\d+)\.(\w)\w*, " + dst + @"\." + mask[n] + @"\w*, cb0\[" + m.Groups[3].Value + @"\]\." + cMin);
                        for (int k = i + 1; k < Math.Min(l.Length, i + 150); k++) // a packed pair's second lerp can come much later
                        {
                            var md = lerp.Match(l[k].Trim());
                            if (!md.Success) continue;
                            string t = WrittenBySample(l, k, md.Groups[1].Value, md.Groups[2].Value[0]);
                            if (t != null && tex.TryGetValue(t, out name) && name.StartsWith("gloss") && LayerOf(name) > 0)
                            {
                                put(prefix(LayerOf(name)) + "glossMin", CompOffset(m.Groups[3].Value, cMin));
                                put(prefix(LayerOf(name)) + "glossMax", CompOffset(m.Groups[5].Value, cMax));
                            }
                            break;
                        }
                    }
                    continue;
                }

                // mix map levels (3-layer variants): applied when cb0[N] != (0, 1, 0, 1) - (inMin, inMax, outMin, outMax),
                // saturate(mix - inMin) / max(inMax - inMin, 0.0001), then * (outMax - outMin) + outMin. The mix channel
                // it reads picks the layer: R = layer 2, G = layer 3.
                m = Regex.Match(s, @"^ne r\d+\.xyzw, cb0\[(\d+)\]\.xyzw, l\(0\.000000, 1\.000000, 0\.000000, 1\.000000\)");
                if (m.Success)
                {
                    string row = m.Groups[1].Value;
                    var use = new Regex(@"^add_sat r\d+\.\w+, (r\d+)\.(\w)\w*, -cb0\[" + row + @"\]\.x");
                    for (int k = Math.Max(0, i - 15); k < Math.Min(l.Length, i + 15); k++)
                    {
                        var u = use.Match(l[k].Trim());
                        if (!u.Success) continue;
                        string t; char ch;
                        if (SampledChannel(l, k, u.Groups[1].Value, u.Groups[2].Value[0], out t, out ch) && tex.TryGetValue(t, out name) && name == "mixMap" && (ch == 'x' || ch == 'y'))
                            put("mt" + (ch == 'x' ? 2 : 3) + ".levels", CompOffset(row, 'x'));
                        break;
                    }
                    continue;
                }

                // spec tint: lerp(0.04, tint, layer spec map)
                m = Regex.Match(s, @"^add r\d+\.(\w+), cb0\[(\d+)\]\.(\w+), l\(-0\.040000");
                if (m.Success && i + 1 < l.Length)
                {
                    int layer = SourceLayer(l, i + 1, tex, out name);
                    if (layer > 0) put(prefix(layer) + "specTint", CompOffset(m.Groups[2].Value, Aligned(m.Groups[1].Value, m.Groups[3].Value, 0)));
                }
            }
        }

        // Hair (and anything else using the same code): angle falloff + depth feather on the alpha, inside
        // `if_nz cb0` (the zFeather switch): angles = cb0 * 0.017453 (degrees -> radians, falloffBeginAngle / EndAngle),
        // depth = 1 / cb0 with 0 -> 60000 (zFeatherDepth). Spec: saturate(colour * 0.02 + 0.04) * cb0 (specColorTint,
        // grey - the rest of the colour follows in the row).
        static void DetectExtra(string[] l, Dictionary<string, int> o, int baseOffset)
        {
            Cb0Base = baseOffset;
            Action<string, int> put = (k, v) => { if (!o.ContainsKey(k)) o[k] = v; };
            for (int i = 0; i < l.Length; i++)
            {
                string s = l[i].Trim();
                // (any write mask: .xy with l(0.017453, 0.017453, ..) or .yw with l(0, 0.017453, 0, 0.017453))
                var m = Regex.Match(s, @"^mul r\d+\.(\w\w), cb0\[(\d+)\]\.(\w+), l\(([^)]*)\)");
                if (m.Success)
                {
                    var lanes = m.Groups[4].Value.Split(',');
                    string mk = m.Groups[1].Value;
                    if (lanes.Length != 4 || lanes["xyzw".IndexOf(mk[0])].Trim() != "0.017453" || lanes["xyzw".IndexOf(mk[1])].Trim() != "0.017453")
                        m = Match.Empty;
                }
                if (m.Success)
                {
                    put("falloffBeginAngle", CompOffset(m.Groups[2].Value, Aligned(m.Groups[1].Value, m.Groups[3].Value, 0)));
                    put("falloffEndAngle", CompOffset(m.Groups[2].Value, Aligned(m.Groups[1].Value, m.Groups[3].Value, 1)));
                    for (int k = i - 1; k >= Math.Max(0, i - 4); k--)
                    {
                        var sw = Regex.Match(l[k].Trim(), @"^if_nz cb0\[(\d+)\]\.([xyzw])");
                        if (sw.Success) { put("zFeather", CompOffset(sw.Groups[1].Value, sw.Groups[2].Value[0])); break; }
                    }
                    continue;
                }
                m = Regex.Match(s, @"^div r\d+\.\w, l\(1\.000000, 1\.000000, 1\.000000, 1\.000000\), cb0\[(\d+)\]\.([xyzw])");
                if (m.Success && i + 1 < l.Length && l[i + 1].Contains("l(60000.000000)"))
                {
                    put("zFeatherDepth", CompOffset(m.Groups[1].Value, m.Groups[2].Value[0]));
                    continue;
                }
                // emissive whose glow intensity comes from the model's instance data (BO4's per-object / script glow,
                // instance record +36): saturate(intensity) * cb0[n].c -> that cb0 is the HDR scale (zm_red's
                // spartan_eye_emissive(_script), lit_emissive#567e3398)
                m = Regex.Match(s, @"^mov_sat (r\d+)\.([xyzw]), \1\.\2$");
                if (m.Success && i + 1 < l.Length)
                {
                    var mu = Regex.Match(l[i + 1].Trim(), @"^mul " + m.Groups[1].Value + @"\." + m.Groups[2].Value + ", " + m.Groups[1].Value + @"\." + m.Groups[2].Value + @", cb0\[(\d+)\]\.([xyzw])");
                    if (mu.Success && FromInstance(l, i, m.Groups[1].Value, m.Groups[2].Value[0], 36))
                    { put("scaleRGB", CompOffset(mu.Groups[1].Value, mu.Groups[2].Value[0])); continue; }
                }
                // reticle_dynamic_post_blur: the noise scroll uv + cb0[n].zw * time -> its rows are n-1 .. n+3
                m = Regex.Match(s, @"^mad r\d+\.xy, cb0\[(\d+)\]\.zw\w*, cb2\[89\]\.wwww, v\d+\.xy");
                if (m.Success && int.Parse(m.Groups[1].Value) >= 1) { put("reticleBase", CompOffset((int.Parse(m.Groups[1].Value) - 1).ToString(), 'x')); continue; }
                // scope mask (BO4 lit_transparent lens variants = BO3 lit_transparent_scope's USE_SCOPE_MASK): the inner / outer
                // diameters in pixels * 1 / render size (cb0[n].zzww * cb2[61].zwzw), smoothstep on the pixel's distance from the screen
                // centre, then the spec crushed by cb0[m].x where the mask is 0 (spec * crush lerped back to spec). T6 ACOG lens: 200, 300,
                // 0.001 = BO3's own (2026-11-24)
                m = Regex.Match(s, @"^mul r\d+\.xyzw, cb0\[(\d+)\]\.zzww, cb2\[61\]\.zwzw");
                if (m.Success)
                {
                    put("scopeDiameterInner", CompOffset(m.Groups[1].Value, 'z'));
                    put("scopeDiameterOuter", CompOffset(m.Groups[1].Value, 'w'));
                    for (int k = i + 1; k < Math.Min(l.Length, i + 30); k++)
                    {
                        var cr = Regex.Match(l[k].Trim(), @"^mul r\d+\.xyz, r\d+\.xyzx?, cb0\[(\d+)\]\.xxxx");
                        if (cr.Success) { put("scopeCrush", CompOffset(cr.Groups[1].Value, 'x')); break; }
                    }
                    continue;
                }
                // cloaking: reveal speed cb0[n].x * time, uv scale cb0[n].z -> its rows are n-2 .. n
                m = Regex.Match(s, @"^mul r\d+\.z, cb0\[(\d+)\]\.x, cb2\[89\]\.w");
                if (m.Success && int.Parse(m.Groups[1].Value) >= 2) { put("cloakBase", CompOffset((int.Parse(m.Groups[1].Value) - 2).ToString(), 'x')); continue; }
                // albedo tint: lerp(1, tint, alpha) = (tint - 1) * alpha + 1 (the first one is the base colour's)
                m = Regex.Match(s, @"^add r\d+\.(\w+), cb0\[(\d+)\]\.(\w+), l\(([^)]*)\)");
                if (m.Success && m.Groups[1].Value.Length >= 3)
                {
                    var lanes = m.Groups[4].Value.Split(',');
                    string mk = m.Groups[1].Value;
                    if (lanes.Length == 4 && mk.Take(3).All(c => lanes["xyzw".IndexOf(c)].Trim() == "-1.000000"))
                    {
                        put("colorTint", CompOffset(m.Groups[2].Value, Aligned(mk, m.Groups[3].Value, 0)));
                        continue;
                    }
                }
                // spec tint: lerp(0.04, tint, spec map) = (tint - 0.04) * spec + 0.04 (the first one is the base layer's)
                m = Regex.Match(s, @"^add r\d+\.(\w+), cb0\[(\d+)\]\.(\w+), l\(-0\.040000");
                if (m.Success) { put("specColorTint", CompOffset(m.Groups[2].Value, Aligned(m.Groups[1].Value, m.Groups[3].Value, 0))); continue; }
                // fixed gloss (variants with no gloss map): saturate(cb0 * 1/17) straight into the G-buffer gloss
                m = Regex.Match(s, @"^mul_sat r\d+\.\w, cb0\[(\d+)\]\.([xyzw]), l\(0\.058824\)");
                if (m.Success) { put("glossConst", CompOffset(m.Groups[1].Value, m.Groups[2].Value[0])); continue; }
                m = Regex.Match(s, @"^mad_sat (r\d+)\.(\w), r\d+\.\w, l\(0\.020000\), l\(0\.040000\)");
                if (m.Success && i + 1 < l.Length)
                {
                    var sp = Regex.Match(l[i + 1].Trim(), @"^mul " + m.Groups[1].Value + @"\.\w, " + m.Groups[1].Value + @"\.\w, cb0\[(\d+)\]\.([xyzw])");
                    if (sp.Success) put("hairSpecTint", CompOffset(sp.Groups[1].Value, sp.Groups[2].Value[0]));
                }
            }
        }

        // Scrolling glow layers (BO4's emissiveMap1-3 - weapon camos like zm_escape's lava PaP camo): the same code as BO3's
        // lit_emissive_scroll_3layer (scroll_base / flipbook_base). Per layer, before its sample: rotation
        // angle * (1 + rate * time) from cb0[A] (.x angle in degrees, .y rate, .zw scroll * time), scale / offset cb0[B]
        // (.xy scale, .zw offset), a pulsing zoom between cb0[C].x and .y, cb0[D] (.x zoom rate, .y parallax depth, .zw
        // clamp U / V); after it the layer tint (cb0[T].xyz or .yzw) and, on the first layer, .w = HDR scale (layers 2 / 3
        // multiply their alpha by it). Keys: "sl<n>.rot" / ".so" / ".zoom" / ".rate" / ".tint" / ".fb" (flipbook) / ".flk"
        // (flicker seed + speed) / ".flr" (flicker range + power), "sl.hdr".
        static void DetectScrollLayers(string[] l, Dictionary<string, int> o, int baseOffset, Dictionary<string, string> tex)
        {
            Cb0Base = baseOffset;
            Action<string, int> put = (k, v) => { if (!o.ContainsKey(k)) o[k] = v; };
            for (int i = 0; i < l.Length; i++)
            {
                var sm = Regex.Match(l[i].Trim(), @"^sample\S*\s+(r\d+)\.\w+, \S+, t(\d+)\.");
                if (!sm.Success) continue;
                string name; if (!tex.TryGetValue("t" + sm.Groups[2].Value, out name)) continue;
                int layer = name == "emissiveMap1" ? 1 : name == "emissiveMap2" ? 2 : name == "emissiveMap3" ? 3 : 0;
                if (layer == 0) continue;
                string p = "sl" + layer + ".";
                for (int k = i - 1; k >= Math.Max(0, i - 75); k--)
                {
                    string s = l[k].Trim(); Match m;
                    if (k < i - 1 && Regex.IsMatch(s, @"^sample\S*\s+r\d+\.\w+, \S+, t\d+\.")) break; // the previous layer's sample
                    if ((m = Regex.Match(s, @"^mad r\d+\.\w, cb0\[(\d+)\]\.y, cb2\[89\]\.w, l\(1\.000000\)")).Success) put(p + "rot", CompOffset(m.Groups[1].Value, 'x'));
                    else if ((m = Regex.Match(s, @"^mad r\d+\.\w+, cb0\[(\d+)\]\.z\w*, cb0\[\1\]\.x\w*, r\d+\.\w+")).Success) put(p + "so", CompOffset(m.Groups[1].Value, 'x'));
                    else if ((m = Regex.Match(s, @"^add r\d+\.\w, -cb0\[(\d+)\]\.x, cb0\[\1\]\.y")).Success) put(p + "zoom", CompOffset(m.Groups[1].Value, 'x'));
                    else if ((m = Regex.Match(s, @"^mul r\d+\.\w, cb0\[(\d+)\]\.x, cb2\[89\]\.w")).Success) put(p + "rate", CompOffset(m.Groups[1].Value, 'x'));
                    // flipbook (flipbook_base): if cb0[F].x > 0.5, frame = round(time / cb0[F].w) over cb0[F].y rows x cb0[F].z columns
                    else if ((m = Regex.Match(s, @"^div r\d+\.\w, cb2\[89\]\.w, cb0\[(\d+)\]\.w")).Success) put(p + "fb", CompOffset(m.Groups[1].Value, 'x'));
                }
                // flicker (flicker_base): after the layer's sample, a flickerLookupMap (tv_lookup) sample at u = cb0[S].x (style),
                // v = frac(position + cb0[S].y) + time * cb0[S].z; the glow x lerp(cb0[R].x, cb0[R].y, lookup ^ cb0[R].z)
                // (Ray Gun Mk2 glow materials, 2026-10-26)
                for (int k = i + 1; k < Math.Min(l.Length, i + 30); k++)
                {
                    var fs = Regex.Match(l[k].Trim(), @"^sample\S*\s+r\d+\.\w+, \S+, t(\d+)\.");
                    if (!fs.Success) continue;
                    string fn;
                    if (!tex.TryGetValue("t" + fs.Groups[1].Value, out fn) || fn != "flickerLookupMap") break; // the next layer's sample
                    for (int j = k - 1; j >= Math.Max(i, k - 6); j--)
                    {
                        var fm = Regex.Match(l[j].Trim(), @"^mad r\d+\.\w, cb2\[89\]\.w, cb0\[(\d+)\]\.z");
                        if (fm.Success) { put(p + "flk", CompOffset(fm.Groups[1].Value, 'x')); break; }
                    }
                    for (int j = k + 1; j < Math.Min(l.Length, k + 8); j++)
                    {
                        var fm = Regex.Match(l[j].Trim(), @"^add r\d+\.\w, -cb0\[(\d+)\]\.x, cb0\[\1\]\.y");
                        if (fm.Success) { put(p + "flr", CompOffset(fm.Groups[1].Value, 'x')); break; }
                    }
                    break;
                }
                // relative HDR (BO3 relativeHDR = emissiveIncompetence): glow x max(luminance(lit surface), exposure floor),
                // picked by movc cb0[N].x after the max with cb2[110].x - without it the camo glow is absolute (blown out
                // at night, invisible in daylight)
                for (int k = 0; k < l.Length && !o.ContainsKey("sl.relative"); k++)
                {
                    if (!Regex.IsMatch(l[k].Trim(), @"^max r\d+\.\w, r\d+\.\w, cb2\[110\]\.x")) continue;
                    for (int j = k + 1; j < Math.Min(l.Length, k + 5); j++)
                    {
                        var rm = Regex.Match(l[j].Trim(), @"^movc r\d+\.\w+, cb0\[(\d+)\]\.x");
                        if (rm.Success) { put("sl.relative", CompOffset(rm.Groups[1].Value, 'x')); break; }
                    }
                }
                string reg = sm.Groups[1].Value;
                for (int k = i + 1; k < Math.Min(l.Length, i + 4); k++)
                {
                    // (the result can go to another register with any 3+ lane mask: mul r6.xzw, r11.xxyz, cb0[18].yyzw)
                    var t = Regex.Match(l[k].Trim(), @"^mul r\d+\.(\w{3,4}), " + reg + @"\.\w+, cb0\[(\d+)\]\.(\w+)");
                    if (!t.Success) continue;
                    string mask = t.Groups[1].Value, sw = t.Groups[3].Value;
                    put(p + "tint", CompOffset(t.Groups[2].Value, Aligned(mask, sw, 0)));
                    if (mask == "xyzw" && sw == "xyzw") put("sl.hdr", CompOffset(t.Groups[2].Value, 'w'));
                    break;
                }
            }
        }

        // Backlight scatter colour where the technique doesn't name it (lit_transparent_backlit): the light through the
        // surface = thickness map x cb0.xyz (or the colour x cb0.xyz straight after the thickness sample, lit_backlit)
        static void DetectBacklight(string[] l, Dictionary<string, int> o, int baseOffset, Dictionary<string, string> tex)
        {
            Cb0Base = baseOffset;
            for (int i = 0; i < l.Length && !o.ContainsKey("const.backlightScatterColor"); i++)
            {
                var m = Regex.Match(l[i].Trim(), @"^mul r\d+\.xyz, (r\d+)\.(\w)\w*, cb0\[(\d+)\]\.xyz");
                if (!m.Success) continue;
                string t = WrittenBySample(l, i, m.Groups[1].Value, m.Groups[2].Value[0]), name;
                bool thick = t != null && tex.TryGetValue(t, out name) && name == "thicknessMap";
                for (int k = i - 1; k >= Math.Max(0, i - 2) && !thick; k--)
                {
                    var s = Regex.Match(l[k].Trim(), @"^sample\S*\s.*\b(t\d+)\.");
                    thick = s.Success && tex.TryGetValue(s.Groups[1].Value, out name) && name == "thicknessMap";
                }
                if (thick) o["const.backlightScatterColor"] = CompOffset(m.Groups[3].Value, 'x');
            }
        }

        // Thin-film interference (BO4's iridescent sheen; BO3 has nothing like it): the film thickness map (thinFilmThicknessMap,
        // its UVs * a cb0 scale) times sat(thickness * 0.0004) * sat(IOR * 0.4) looks up a code-bound table with 1 - N.V, added to
        // the specular colour; off unless thickness > 1 and IOR > 0. Cordite receiver_black_metal: 70 / 1.47, a diamond camo
        // 200 / 2.418 (diamond's refractive index). BO4 keeps no names for them. Keys "thinFilm.*".
        static void DetectThinFilm(string[] l, Dictionary<string, int> o, int baseOffset, Dictionary<string, string> tex)
        {
            Cb0Base = baseOffset;
            for (int i = 0; i < l.Length; i++)
            {
                string s = l[i].Trim();
                // mul_sat r4.xz, cb0[2].yyxy, l(0.400000, 0.000000, 0.000400, 0.000000) -> IOR cb0[2].y, thickness cb0[2].x
                var m = Regex.Match(s, @"^mul_sat r\d+\.([xyzw]+), cb0\[(\d+)\]\.([xyzw]+), l\(([^)]*)\)");
                if (m.Success && !o.ContainsKey("thinFilm.ior"))
                {
                    var lits = m.Groups[4].Value.Split(',').Select(x => x.Trim()).ToArray();
                    string sw = m.Groups[3].Value;
                    int ior = -1, thickness = -1;
                    foreach (char c in m.Groups[1].Value)
                    {
                        int ci = "xyzw".IndexOf(c);
                        if (ci >= lits.Length) continue;
                        char src = sw[Math.Min(ci, sw.Length - 1)];
                        if (lits[ci] == "0.400000") ior = CompOffset(m.Groups[2].Value, src);
                        else if (lits[ci] == "0.000400") thickness = CompOffset(m.Groups[2].Value, src);
                    }
                    if (ior >= 0 && thickness >= 0) { o["thinFilm.ior"] = ior; o["thinFilm.thickness"] = thickness; }
                }
                // per-layer variant (lit_micro_tile_mix, heli_light_*_pnt_body): mul_sat r0.z, cb0[1].z, l(0.400000) = IOR, and
                // mul_sat r1.x, r1.x, l(0.000400) where r1.x = (layer switches blended by the mix weights) * cb0[1].y = thickness
                m = Regex.Match(s, @"^mul_sat r\d+\.\w, cb0\[(\d+)\]\.([xyzw]), l\(0\.400000\)");
                if (m.Success && !o.ContainsKey("thinFilm.ior")) o["thinFilm.ior"] = CompOffset(m.Groups[1].Value, m.Groups[2].Value[0]);
                m = Regex.Match(s, @"^mul_sat (r\d+)\.(\w), \1\.\2, l\(0\.000400\)");
                if (m.Success && !o.ContainsKey("thinFilm.thickness"))
                    for (int k = i - 1; k >= Math.Max(0, i - 16); k--)
                    {
                        var t = Regex.Match(l[k].Trim(), @"^mul " + m.Groups[1].Value + @"\." + m.Groups[2].Value + @", " + m.Groups[1].Value + @"\." + m.Groups[2].Value + @", cb0\[(\d+)\]\.([xyzw])");
                        if (!t.Success) continue;
                        o["thinFilm.thickness"] = CompOffset(t.Groups[1].Value, t.Groups[2].Value[0]);
                        // the layer switches: movc r1.x, cb0[3].x, l(1), l(0) (layer 3) then movc r2.xyz, cb0[2].zwzz,
                        // l(1,1,-1,0), l(0,0,-0,0) (layers 1, 2): lerp(lerp(layer 1, layer 2, mix 1), layer 3, mix 2)
                        for (int j = k - 1; j >= Math.Max(0, k - 8); j--)
                        {
                            var two = Regex.Match(l[j].Trim(), @"^movc r\d+\.xyz, cb0\[(\d+)\]\.([xyzw]{2})\w*, l\(1\.000000,1\.000000,-1\.000000,0\)");
                            if (!two.Success) continue;
                            o["thinFilm.layer1"] = CompOffset(two.Groups[1].Value, two.Groups[2].Value[0]);
                            o["thinFilm.layer2"] = CompOffset(two.Groups[1].Value, two.Groups[2].Value[1]);
                            var three = Regex.Match(l[j - 1].Trim(), @"^movc r\d+\.\w, cb0\[(\d+)\]\.([xyzw]), l\(1\.000000\), l\(0\)");
                            if (j > 0 && three.Success) o["thinFilm.layer3"] = CompOffset(three.Groups[1].Value, three.Groups[2].Value[0]);
                            break;
                        }
                        break;
                    }
                // the map sampled at uv * cb0 scale: mul r3.zw, v1.yyyz, cb0[2].zzzw / sample r3.z, r3.zwzz, t11 (mesh UVs; the
                // micro-tiled types scale their tiled UVs instead: mul r2.xy, r3.zwzz, cb0[2].zwzz)
                var sm = Regex.Match(s, @"^sample\S*\s+r\d+\.\w+, (r\d+)\.([xyzw]{2})\w*, (t\d+)\.");
                string name;
                if (!sm.Success || o.ContainsKey("thinFilm.scaleX") || !tex.TryGetValue(sm.Groups[3].Value, out name) || name != "thinFilmThicknessMap") continue;
                for (int k = i - 1; k >= Math.Max(0, i - 4); k--)
                {
                    var u = Regex.Match(l[k].Trim(), @"^mul " + sm.Groups[1].Value + @"\.([xyzw]+), [vr]\d+\.\w+, cb0\[(\d+)\]\.([xyzw]+)");
                    if (!u.Success) continue;
                    char cx = sm.Groups[2].Value[0], cy = sm.Groups[2].Value[1];
                    string usw = u.Groups[3].Value;
                    if (u.Groups[1].Value.IndexOf(cx) < 0 || u.Groups[1].Value.IndexOf(cy) < 0) break;
                    o["thinFilm.scaleX"] = CompOffset(u.Groups[2].Value, usw[Math.Min("xyzw".IndexOf(cx), usw.Length - 1)]);
                    o["thinFilm.scaleY"] = CompOffset(u.Groups[2].Value, usw[Math.Min("xyzw".IndexOf(cy), usw.Length - 1)]);
                    break;
                }
            }
        }

        // Vertex shader settings. Effects: intensity = max(vertex colour luminance, global intensity) * HDR, and a switch
        // that uses the HDR alone (BO4's _pb_ materials) instead of with the global gameplay intensity (_gp_)
        static void DetectVertex(string[] l, Dictionary<string, int> o, int baseOffset)
        {
            Cb0Base = baseOffset;
            for (int i = 1; i < l.Length; i++)
            {
                string s = l[i].Trim();
                // lit_flag: wave time = (cb0 phase + time cb2[89].w) * cb0 speed
                var fl = Regex.Match(s, @"^add (r\d+\.\w), cb0\[(\d+)\]\.([xyzw]), cb2\[89\]\.w");
                if (fl.Success && i + 1 < l.Length)
                {
                    var sp = Regex.Match(l[i + 1].Trim(), @"^mul " + Regex.Escape(fl.Groups[1].Value) + @", " + Regex.Escape(fl.Groups[1].Value) + @", cb0\[(\d+)\]\.([xyzw])");
                    if (sp.Success && !o.ContainsKey("flagSpeed"))
                    {
                        o["flagPhase"] = CompOffset(fl.Groups[2].Value, fl.Groups[3].Value[0]);
                        o["flagSpeed"] = CompOffset(sp.Groups[1].Value, sp.Groups[2].Value[0]);
                    }
                }
                var m = Regex.Match(s, @"^mul (r\d+\.\w), \1, cb0\[(\d+)\]\.([xyzw])");
                if (!m.Success || !l[i - 1].Contains("cb2[110].x")) continue;
                if (!o.ContainsKey("scaleRGB")) o["scaleRGB"] = Cb0Base + int.Parse(m.Groups[2].Value) * 16 + "xyzw".IndexOf(m.Groups[3].Value[0]) * 4;
                if (i + 1 < l.Length)
                {
                    var f = Regex.Match(l[i + 1].Trim(), @"^movc " + Regex.Escape(m.Groups[1].Value) + @", cb0\[(\d+)\]\.([xyzw])");
                    if (f.Success && !o.ContainsKey("noGameplayIntensity")) o["noGameplayIntensity"] = Offset(f);
                }
            }
        }

        // The texture register (t<n>) whose sample feeds the value used on line i (the value's register traced back up to
        // `depth` instructions to a sample), or null
        static string SampledTexture(string[] l, int i, int depth)
        {
            var regs = new HashSet<string>();
            foreach (Match r in Regex.Matches(l[i].Trim().Substring(l[i].Trim().IndexOf(' ') + 1), @"r\d+")) regs.Add(r.Value);
            for (int k = i - 1; k >= Math.Max(0, i - 40) && depth > 0; k--)
            {
                string s = l[k].Trim();
                string d = Dest(s);
                if (d == null || !regs.Contains(d)) continue;
                if (s.StartsWith("sample"))
                {
                    var t = Regex.Match(s, @"\b(t\d+)\.");
                    return t.Success ? t.Groups[1].Value : null;
                }
                foreach (Match r in Regex.Matches(s.Substring(s.IndexOf(' ') + 1), @"r\d+")) regs.Add(r.Value);
                depth--;
            }
            return null;
        }

        static string Window(string[] l, int from, int to)
        {
            from = Math.Max(0, from); to = Math.Min(l.Length - 1, to);
            return from > to ? "" : string.Join("\n", l, from, to - from + 1);
        }

        // ------------------------------------------------------------------ D3DDisassemble

        [DllImport("d3dcompiler_47.dll")]
        static extern int D3DDisassemble(byte[] src, UIntPtr len, uint flags, string comments, out IntPtr blob);

        [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ID3DBlob { [PreserveSig] IntPtr GetBufferPointer(); [PreserveSig] UIntPtr GetBufferSize(); }

        public static string Disassemble(byte[] code)
        {
            IntPtr p;
            if (D3DDisassemble(code, (UIntPtr)code.Length, 0, null, out p) != 0 || p == IntPtr.Zero) return null;
            try
            {
                var blob = (ID3DBlob)Marshal.GetObjectForIUnknown(p);
                return Marshal.PtrToStringAnsi(blob.GetBufferPointer(), (int)blob.GetBufferSize());
            }
            finally { Marshal.Release(p); }
        }
    }
}
