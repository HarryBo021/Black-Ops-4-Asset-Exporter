using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // BO4 effect -> BO3 .efx (iwfx 3), written straight from BO4's FxEffectDef / FxElemDef.
    //
    // Field meanings come from BO3's own structs and enums (PS4 debug build, research\bo3_fx_structs.txt / bo3_fx_enums.txt);
    // BO4 offsets and unit conversions were checked against the 557 effects that exist in both games, comparing with
    // Treyarch's own .efx sources from the mod tools (dated 2018). Notable conversions:
    //   angles rad -> deg, angular velocity rad/ms -> deg/s (x1000), gravity x100, sizes x2, billboard pivot (x/2, -y/2),
    //   local velocity sample = graph value / (1000 * (samples - 1)), sounds are name hashes, effect references are
    //   handles (pointer -> pointer -> FxEffectDef). Hidden (dontExport) elements don't exist in compiled data.
    // Porting rules (BO4 renders effects in physical units with exposure; BO3 doesn't): stop-encoded materials are
    // scaled in the material export (2^(NN-12)); colours are written as stored (visual sample +0x20 is the light intensity
    // graph, not a sprite brightness), light intensity is x11 (BO3/BO4 ratio of Treyarch's shared effects) and lens flare
    // intensity is BO4's own value.
    public sealed partial class Bo4AssetExporter
    {
        /// <summary>What an .efx export needs besides the text: the materials it uses (BO4 names) and anything unresolved.</summary>
        public sealed class EfxExport
        {
            public string Text;
            /// <summary>The emitted effect rebuilt from this effect's emission list when BO4 only has a stub for it: written
            /// next to the effect as &lt;name&gt;_emit.efx (EmitText null = none).</summary>
            public string EmitText;
            public readonly List<string> Materials = new List<string>();      // BO4 material names used by sprites etc.
            public readonly List<string> Warnings = new List<string>();
        }

        /// <summary>Decides whether a material is emissive (true) - the export uses it for the per-particle intensity fold.
        /// Null means "assume emissive when the name says _em".</summary>
        public Func<string, bool?> EfxMaterialIsEmissive;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string Fn(double v) { if (Math.Abs(v) < 1e-9) v = 0; return Math.Round(v, 6).ToString("0.######", Inv); }

        // BO3 FX_ELEM_* flags (same bits in BO4) -> .efx words
        static readonly Tuple<uint, string>[] EfxFlagWords =
        {
            Tuple.Create(0x2u, "spawnRelative"), Tuple.Create(0x4u, "spawnFrustumCull"), Tuple.Create(0x8u, "runnerUsesRandRot"),
            Tuple.Create(0x200u, "useCollision"), Tuple.Create(0x400u, "dieOnTouch"), Tuple.Create(0x800u, "drawPastFog"),
            Tuple.Create(0x1000u, "drawWithViewModel"), Tuple.Create(0x2000u, "blocksSight"), Tuple.Create(0x4000u, "useItemClip"),
            Tuple.Create(0x8000u, "useOcclusionQuery"), Tuple.Create(0x10000u, "inheritParentMovement"), Tuple.Create(0x20000u, "useThermal"),
            Tuple.Create(0x40000u, "attractorGraphEnable"), Tuple.Create(0x80000u, "useWorldUp"), Tuple.Create(0x100000u, "alignViewpoint"),
            Tuple.Create(0x200000u, "useBillboardPivot"), Tuple.Create(0x400000u, "useGaussianCloud"), Tuple.Create(0x800000u, "useRotationAxis"),
            Tuple.Create(0x8000000u, "modelUsesPhysics"), Tuple.Create(0x10000000u, "nonUniformScale"), Tuple.Create(0x20000000u, "noComputeSprites"),
            Tuple.Create(0x40000000u, "spawnDynEnt"), Tuple.Create(0x80000000u, "isMatureContent"),
        };

        // BO4 extra flags: BO3's FX_ELEM_EX_* bits up to 7, then shifted up one (BO4 added a bit at 8). Matches the
        // BO4 debug ELF's FX_ELEM_EX enum shifted one bit from 0x100 up (0x400 GPUFX_CAPABLE, 0x80000 NO_BEAM_TARGET_REQUIRED,
        // 0x400000/0x800000 IMPACT and 0x1000000 ORIENT_SHADOW_TO_VIEW have no BO3 keyword)
        static readonly Tuple<uint, string>[] EfxExtraWords =
        {
            Tuple.Create(0x1u, "distribX"), Tuple.Create(0x2u, "distribY"), Tuple.Create(0x4u, "distribZ"), Tuple.Create(0x8u, "teamFriendly"),
            Tuple.Create(0x10u, "teamFoe"), Tuple.Create(0x20u, "castShadow"), Tuple.Create(0x40u, "underwaterOnly"), Tuple.Create(0x80u, "overwaterOnly"),
            Tuple.Create(0x200u, "waterRelaxedCull"), Tuple.Create(0x800u, "gameplayIntensity"), Tuple.Create(0x1000u, "useSizeBasedDensityEmission"),
            Tuple.Create(0x2000u, "useSizeBasedDensityAttachment"), Tuple.Create(0x4000u, "lfOccludeGeometry"), Tuple.Create(0x8000u, "lfOccludeParticles"),
            Tuple.Create(0x10000u, "respectExclusionVolumes"), Tuple.Create(0x20000u, "noGpuFx"), Tuple.Create(0x40000u, "indoor"),
            Tuple.Create(0x100000u, "useGlobalTint"), Tuple.Create(0x200000u, "useTrailTrapezoidFix"),
        };

        static readonly string[] EfxVisualKeyword =
        {
            "billboardSprite", "orientedSprite", "rotatedSprite", "tail", "line", "trail", "cloud", "model", "dynamicLight2",
            "light", "sound", "lensFlare", "type12", "decal", "runner",
        };

        // Treyarch's own editorFlags for most elements (graphs keep two curves, the editor just picks between them)
        const string EfxRandFlags = "useRandVel0 useRandVel1 useRandScale useRandomChildSizeScaleGraph useRandColor useRandAlpha inheritParentMovementGraphEnable useRandomAttractorGraph useRandRotDelta useRandSize0 useRandSize1 useRandIntensity useRandRadius useRandFov";

        /// <summary>Name of the effect a BO4 effect reference points at ("" when that effect isn't loaded - BO4 then points at a stub).</summary>
        string EfxEffectRef(long handle)
        {
            if (IsZoneRunnerHash(handle)) return N(handle & 0x7FFFFFFFFFFFFFFFL) ?? ""; // a zone image names the effect (see IsZoneRunnerHash)
            if (handle < 0x10000000000L || handle > 0x7FF000000000L) return "";
            try
            {
                long nameHash = Read(handle, 8).Ptr(0);
                if (nameHash == 0 || (nameHash >= 0x10000000000L && nameHash <= 0x7FF000000000L)) return ""; // unloaded reference (stub)
                return N(nameHash & 0x7FFFFFFFFFFFFFFFL) ?? "";
            }
            catch (Exception) { return ""; }
        }

        /// <summary>BO3 effect path for a BO4 effect name (".efx" and a leading "fx/" stripped; unresolved -> bo4/hash_x).</summary>
        public static string EfxPathFor(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string n = name.Replace('\\', '/');
            if (n.StartsWith("fx/")) n = n.Substring(3);
            if (n.EndsWith(".efx")) n = n.Substring(0, n.Length - 4);
            if (n.StartsWith("hash_")) n = "bo4/" + n;
            // BO4 kept many BO3 effect names (zombie/fx_powerup_on_green_zmb...) with new content - a _t8 suffix keeps
            // the export (and every reference to it) from overwriting BO3's stock .efx. BO4's own fx8_ names can't clash.
            else
            {
                string file = n.Substring(n.LastIndexOf('/') + 1);
                if (!file.StartsWith("fx8", StringComparison.OrdinalIgnoreCase) && !file.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) n += "_t8";
            }
            return n;
        }

        /// <summary>BO3 material name for a BO4 effect material (class folder dropped; unresolved hashes get a gfx8_ name,
        /// since Radiant only draws effect materials whose name starts with gfx).</summary>
        public static string EfxMaterialName(string bo4Name)
        {
            if (string.IsNullOrEmpty(bo4Name)) return "";
            string b = Bo4Asset.MaterialBaseName(bo4Name);
            if (b.StartsWith("hash_")) return "gfx8_" + b;
            // tracer materials keep BO4's own brightness (see AddEffectSettings), which isn't BO3's: BO4's gfx_green_tracer is 8192,
            // BO3's stock one 128 - so one BO3 also ships is written as its own _t8 copy instead of using BO3's (user's in-game
            // test 2026-11-25: the Scythe's bullet at BO4's 8192 matched BO4 footage, at 128 it was a thin line)
            // (only an emissive one - BO3's stock type, dictionaries\bo3_stock_effect_materials.txt: a lit smoke trail's brightness
            // isn't a glow, BO3's stock material stays)
            if (IsTracerMaterial(bo4Name) && IsBo3StockEntry("material", b) && !b.EndsWith("_t8", StringComparison.OrdinalIgnoreCase))
            {
                string stockType = Bo3StockEffectMaterialType(b);
                if (stockType != null && stockType.Contains("emissive")) return b + "_t8";
            }
            if (HasOtherBrightness(bo4Name)) return b + "_t8"; // BO4 and BO3 share the name, not the brightness
            return Bo3ClashName("material", b); // _t8 when BO3 has its own of that name
        }

        // the loaded effect materials BO3 ships under the same name with another brightness (gfx_gas_blur_core_thick_em: BO3 256, BO4
        // 1024): BO4 effects get a _t8 copy with BO4's, BO3's own stay as they are (user, 2026-12-09). Filled by ClassifyAssets.
        static readonly HashSet<string> otherBrightnessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static bool HasOtherBrightness(string bo4Name)
        {
            if (string.IsNullOrEmpty(bo4Name)) return false;
            lock (otherBrightnessNames) return otherBrightnessNames.Contains(Bo4Asset.MaterialBaseName(bo4Name));
        }
        void FindOtherBrightness(IEnumerable<Bo4Asset> effectMaterials)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in effectMaterials)
            {
                string b = Bo4Asset.MaterialBaseName(m.Name);
                if (m.Name.Contains("|dup") || found.Contains(b)) continue;
                double bo3 = Bo3StockEffectScale(b);
                if (double.IsNaN(bo3)) continue;
                try
                {
                    var i = EffectScaleInfo(m.Header);
                    if (i != null && !float.IsNaN(i[0]) && i[0] > 0 && (i[1] == 1 || Math.Abs(i[0] - bo3) > 0.01 * bo3)) found.Add(b);
                }
                catch (Exception) { }
            }
            lock (otherBrightnessNames) { otherBrightnessNames.Clear(); otherBrightnessNames.UnionWith(found); }
        }

        // the materials the loaded tracers draw (by BO4 base name) - ClassifyAssets fills it from the tracers' +0x18
        static readonly HashSet<string> tracerMaterialNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static void SetTracerMaterialNames(IEnumerable<string> bo4Names)
        {
            lock (tracerMaterialNames) { tracerMaterialNames.Clear(); foreach (var n in bo4Names) if (!string.IsNullOrEmpty(n)) tracerMaterialNames.Add(Bo4Asset.MaterialBaseName(n)); }
        }
        /// <summary>True for a material a loaded tracer draws (by BO4 name).</summary>
        public static bool IsTracerMaterial(string bo4Name)
        {
            if (string.IsNullOrEmpty(bo4Name)) return false;
            lock (tracerMaterialNames) return tracerMaterialNames.Contains(Bo4Asset.MaterialBaseName(bo4Name));
        }

        // ---- runners captured from the game (Bo4FxRunners.cs - "Capture from game" fills dictionaries\bo4_fx_runners.tsv):
        // Cordycep points every runner at an empty placeholder, the game at the real effects. The capture keeps only the
        // names (element by element, visual by visual - the same asset, so the same layout); the effects themselves are
        // still read from Cordycep's load when it has them.
        Dictionary<long, long> fxByHash = new Dictionary<long, long>();                   // Cordycep's effects by name hash

        /// <summary>Effects whose runners were filled from the captured links this export (the caller lists and clears them).</summary>
        public readonly HashSet<string> LiveFilledFx = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Captured runner effects Cordycep's load doesn't have (referenced, not exported).</summary>
        public readonly HashSet<string> LiveOnlyRunners = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Cordycep's effect headers (pool 33) - captured runner names are looked up here.</summary>
        public void SetFxHeaders(IEnumerable<long> headers)
        {
            var map = new Dictionary<long, long>();
            foreach (long h in headers)
                try { long n = Read(h, 8).Hash(0); if (!map.ContainsKey(n)) map[n] = h; } catch (Exception) { }
            fxByHash = map;
            lock (fxEmptyCache) fxEmptyCache.Clear();
        }

        /// <summary>After a capture: effects that were empty may not be any more.</summary>
        public void ResetFxEmptyCache() { lock (fxEmptyCache) fxEmptyCache.Clear(); }

        // a runner element's targets in element order (zeros kept, so Cordycep's and the game's line up)
        List<long> RunnerTargets(Block e)
        {
            var ptrs = new List<long>();
            int visCount = e.Byte(0x26E); long vp = e.Ptr(0x00);
            if (vp == 0) return ptrs;
            if (visCount <= 1) ptrs.Add(vp);
            else { var arr = Read(vp, visCount * 8); for (int i = 0; i < visCount; i++) ptrs.Add(arr.Ptr(i * 8)); }
            // zone images: name hashes -> the loaded effects (a hash that stays is an effect that isn't loaded)
            for (int i = 0; i < ptrs.Count; i++)
            {
                long real;
                if (IsZoneRunnerHash(ptrs[i]) && fxByHash.TryGetValue(ptrs[i] & 0x7FFFFFFFFFFFFFFFL, out real)) ptrs[i] = real;
            }
            return ptrs;
        }

        /// <summary>The runner slots of these effects that point at Cordycep's placeholder: (effect hash, element, visual).</summary>
        public List<Tuple<long, int, int>> PlaceholderRunnerSlots(IEnumerable<long> fxHeaders)
        {
            var slots = new List<Tuple<long, int, int>>();
            foreach (long header in fxHeaders)
                try
                {
                    var h = Read(header, FxEffectDefSize);
                    int count = h.UShort(0x24) + h.UShort(0x26) + h.UShort(0x28); long ep = h.Ptr(0x30), fxHash = h.Hash(0);
                    for (int i = 0; i < count && ep != 0 && count <= 256; i++)
                    {
                        var e = Read(ep + (long)i * FxElemDefSize, FxElemDefSize);
                        if (e.Byte(0x264) != 14) continue;
                        var t = RunnerTargets(e);
                        for (int v = 0; v < t.Count; v++) if (t[v] != 0 && FxSlotFreed(t[v])) slots.Add(Tuple.Create(fxHash, i, v));
                    }
                }
                catch (Exception) { }
            return slots;
        }

        /// <summary>Read from the game's memory (an exporter on it): an effect's runner names per element (0 = none / a
        /// placeholder there too), or null when header isn't a readable effect.</summary>
        public List<List<long>> RunnerNamesOf(long header)
        {
            try
            {
                var h = Read(header, FxEffectDefSize);
                int count = h.UShort(0x24) + h.UShort(0x26) + h.UShort(0x28); long ep = h.Ptr(0x30);
                if (count <= 0 || count > 256 || !Plausible(ep)) return null;
                var per = new List<List<long>>();
                for (int i = 0; i < count; i++)
                {
                    var e = Read(ep + (long)i * FxElemDefSize, FxElemDefSize);
                    var names = new List<long>();
                    if (e.Byte(0x264) == 14)
                        foreach (long p in RunnerTargets(e))
                        {
                            long n = 0;
                            if (p != 0 && !FxSlotFreed(p)) try { n = Read(p, 8).Hash(0); } catch (Exception) { }
                            names.Add(n);
                        }
                    per.Add(names);
                }
                return per;
            }
            catch (Exception) { return null; }
        }

        /// <summary>The captured name for a placeholder runner of Cordycep's (0 = none).</summary>
        long LiveRunnerName(long fxHash, int elem, int visual) { return Bo4FxRunners.Get(fxHash, elem, visual); }

        readonly Dictionary<long, bool> fxEmptyCache = new Dictionary<long, bool>();

        /// <summary>The effects references were blanked for this export (FxEmpty) - the caller lists and clears them.</summary>
        public readonly HashSet<string> BlankedFx = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// An effect nothing can be written for: every element is a runner whose spawned effect Cordycep can't read (the
        /// placeholder slots - the Cordite's muzzle flashes, BO4's robot bullet impacts). BO3 rejects an .efx with no elements,
        /// so it isn't written and whatever names it gets an empty key instead (the user's call, 2026-10-31 - to revisit).
        /// </summary>
        public bool FxEmpty(long header)
        {
            if (!Plausible(header)) return false;
            bool v;
            lock (fxEmptyCache) if (fxEmptyCache.TryGetValue(header, out v)) return v;
            try { v = !ExportEfx(header).Text.Contains("\n{"); } catch (Exception) { v = false; }
            lock (fxEmptyCache) fxEmptyCache[header] = v;
            return v;
        }

        public EfxExport ExportEfx(long header)
        {
            var x = new EfxExport();
            var h = Read(header, FxEffectDefSize);
            var sb = new StringBuilder();
            EfxHeader(sb, h, true);

            int looping = h.UShort(0x24), oneShot = h.UShort(0x26), emission = h.UShort(0x28), count = looping + oneShot + emission;
            long ep = h.Ptr(0x30), fxHash = h.Hash(0);
            // The emission list is the linker's inlined copy of the effects an element emits (BO3's Ray Gun trail: the smoke
            // sprite emits fx_raygun_trail_ring_emit_zmb, compiled as looping 2 / emission 1). Written as elements of this
            // effect they compile as one-shots - a ring spawned once at the muzzle, facing the world (2026-11-04, Cordycep BO3
            // dumps of zm_factory vs test links). So they're left out: the emitter names its effect, and when BO4 only has a
            // stub for it, the list is written as <name>_emit.efx and the emitter points there.
            string emitFallback = null;
            bool emitter = false; // no element emits anything: the list can't be anyone's copy - written inline as before
            if (emission > 0 && ep != 0 && count <= 256)
            {
                bool stub = false;
                for (int i = 0; i < looping + oneShot; i++)
                {
                    long r = Read(ep + (long)i * FxElemDefSize, FxElemDefSize).Ptr(0xE8);
                    if (Plausible(r) || IsZoneRunnerHash(r)) { emitter = true; if (EmitRefIsStub(r)) stub = true; }
                }
                // a decal-only emission list rebuilt as <effect>_emit would crash BO3's linker (EmitsOnlyDecals): not written,
                // so the emitter's reference stays empty
                if (stub && ElementsAllDecals(k => Read(ep + (long)k * FxElemDefSize, FxElemDefSize), looping + oneShot, count))
                {
                    x.Warnings.Add("emission list is decal-only - not rebuilt as _emit (BO3's linker crashes on an emitted decal-only effect)");
                    stub = false;
                }
                if (stub)
                {
                    string own = EfxPathFor(N(fxHash & 0x7FFFFFFFFFFFFFFFL));
                    if (own.Length > 0)
                    {
                        emitFallback = own + "_emit";
                        var eb = new StringBuilder(); EfxHeader(eb, h, false);
                        var ec = new Dictionary<string, int>();
                        for (int i = looping + oneShot; i < count; i++)
                        {
                            try { EfxElement(eb, Read(ep + (long)i * FxElemDefSize, FxElemDefSize), "oneshot", ec, x, fxHash, i, null, true); }
                            catch (Exception ex) { x.Warnings.Add("emitted element " + i + ": " + ex.Message); }
                        }
                        x.EmitText = eb.ToString().Replace("\n", "\r\n");
                    }
                }
            }

            var typeCounters = new Dictionary<string, int>();
            for (int i = 0; i < (emitter ? looping + oneShot : count) && ep != 0 && count <= 256; i++)
            {
                var e = Read(ep + (long)i * FxElemDefSize, FxElemDefSize);
                string group = i < looping ? "looping" : i < looping + oneShot ? "oneshot" : "emission";
                try { EfxElement(sb, e, group, typeCounters, x, fxHash, i, emitFallback); }
                catch (Exception ex) { x.Warnings.Add("element " + i + ": " + ex.Message); }
            }
            x.Text = sb.ToString().Replace("\n", "\r\n");
            return x;
        }

        // effect header (BO3 FxEffectDef / FX_EFFECT_* flags); an emitted effect rebuilt from the emission list has none of its
        // own stored, so it gets the defaults
        void EfxHeader(StringBuilder sb, Block h, bool own)
        {
            sb.Append("iwfx 3\n\n");
            uint ef = own ? h.UInt(0x18) : 0;
            var efw = new List<string>();
            if ((ef & 0x2) != 0) efw.Add("efMature");
            if ((ef & 0x4) != 0) efw.Add("efUseBoundingBox");
            if ((ef & 0x8) != 0) efw.Add("efLocalBoundingBox");
            if ((ef & 0x200) != 0) efw.Add("efSpawnCullBoundingBox");
            if ((ef & 0x400) != 0) efw.Add("efPortalledBoundingBox");
            if ((ef & 0x800) != 0) efw.Add("efIgnoreTeleporting");
            float[] dim = { h.Float(0x38), h.Float(0x3C), h.Float(0x40) }, ctr = { h.Float(0x44), h.Float(0x48), h.Float(0x4C) };
            if ((ef & 0x4) == 0) { dim = new float[3]; ctr = new float[3]; }
            sb.Append("\teditorFlags;\n");
            sb.Append("\tefFlags" + (efw.Count > 0 ? " " + string.Join(" ", efw) : "") + ";\n");
            sb.Append("\tefPriority " + h.Byte(0x8C) + ";\n");
            sb.AppendFormat("\tefBoundingBoxMin {0} {1} {2};\n", Fn(ctr[0] - dim[0]), Fn(ctr[1] - dim[1]), Fn(ctr[2] - dim[2]));
            sb.AppendFormat("\tefBoundingBoxMax {0} {1} {2};\n", Fn(ctr[0] + dim[0]), Fn(ctr[1] + dim[1]), Fn(ctr[2] + dim[2]));
            sb.Append("\tocclusionQueryDepthBias 0;\n\tocclusionQueryFadeIn 0;\n\tocclusionQueryFadeOut 0;\n\tocclusionQueryScaleRange 1 0;\n");
            sb.Append("\tnormalsShape 0;\n\tnormalsShapeOffset 0 0 0;\n\tnormalsShapeRadius 0;\n\tnormalsShapeLength 0;\n\tnormalsShapeAngles 0 0 0;\n");
            sb.Append("\tnormalsShapeVisualizationColor 0 0 0 0;\n\tefCompletion 0;\n\tlodDefault0 0 0;\n\tlodDefault1 0 0;\n\tlodDefault2 0 0;\n\tlodDefault3 0 0;\n");
        }

        // An element's emitted effect that can't be named (Cordycep: a stub) or isn't loaded (a zone's hash with no such effect):
        // the effect's emission list is its copy, rebuilt as <effect>_emit
        bool EmitRefIsStub(long r)
        {
            if (IsZoneRunnerHash(r)) return !fxByHash.ContainsKey(r & 0x7FFFFFFFFFFFFFFFL);
            return Plausible(r) && EfxEffectRef(r).Length == 0;
        }

        /// <summary>
        /// True when an element's emitted effect has only decal elements. BO3's linker crashes (access violation, no
        /// message) on an emission whose effect is decal-only; BO4 does this. Found by test links on 2026-11-10: the Mk2-V
        /// beam impact (hash_312cfcc69b1c0b9) emits scorch decals (hash_11254c348d78833c). An effect with a decal among
        /// other elements links fine. None of the 102 effects BO3's own .efx sources emit has a decal.
        /// </summary>
        bool EmitsOnlyDecals(long emitHandle)
        {
            try
            {
                long header = emitHandle;
                if (IsZoneRunnerHash(emitHandle) && !fxByHash.TryGetValue(emitHandle & 0x7FFFFFFFFFFFFFFFL, out header)) return false;
                if (!Plausible(header)) return false;
                var h = Read(header, FxEffectDefSize);
                int n = h.UShort(0x24) + h.UShort(0x26); long ep = h.Ptr(0x30);
                if (n <= 0 || n > 256 || ep == 0) return false;
                for (int i = 0; i < n; i++)
                    if (Read(ep + (long)i * FxElemDefSize, FxElemDefSize).Byte(0x264) != 13) return false;
                return true;
            }
            catch (Exception) { return false; }
        }

        static bool ElementsAllDecals(Func<int, Block> elem, int from, int to)
        {
            if (to <= from) return false;
            for (int i = from; i < to; i++) if (elem(i).Byte(0x264) != 13) return false;
            return true;
        }

        void EfxElement(StringBuilder sb, Block e, string group, Dictionary<string, int> counters, EfxExport x, long fxHash = 0, int elem = -1, string emitFallback = null, bool inlinedCopy = false)
        {
            // the effect this element emits as it moves: BO4's name, else (a stub - not loaded) the rebuilt <effect>_emit
            long emitHandle = e.Ptr(0xE8);
            string emitRef = EfxPathFor(EfxEffectRef(emitHandle));
            if (emitFallback != null && EmitRefIsStub(emitHandle)) emitRef = emitFallback;
            else if (emitRef.Length > 0 && EmitsOnlyDecals(emitHandle))
            {
                // BO3's linker crashes on an emitted decal-only effect (EmitsOnlyDecals) - left out, and said so
                x.Warnings.Add("element " + elem + ": emission \"" + emitRef + "\" left empty - it is decal-only, which crashes BO3's linker");
                emitRef = "";
            }
            int type = e.Byte(0x264);
            string kw = type < EfxVisualKeyword.Length ? EfxVisualKeyword[type] : "type" + type;
            string ckey = group + "_" + kw; int idx; counters.TryGetValue(ckey, out idx); counters[ckey] = idx + 1;
            uint flags = e.UInt(0x118), extra = e.UInt(0x11C);
            // an emission-list element is the linker's inlined copy, which it stores relative to the world: BO3's own emitted
            // ring (fx_raygun_trail_ring_emit_zmb) is runRelToSpawn and its inlined copy in the trail world (0x46 -> 0x06).
            // Rebuilt as its own effect it needs the spawn frame back, or it keeps one world-fixed facing (in-game, 2026-11-04)
            if (inlinedCopy && (flags & 0x1C0) == 0) flags |= 0x40;

            // visuals first: materials decide whether the intensity fold applies
            var visuals = EfxVisuals(e, type, x, fxHash, elem);
            if (type == 14 && visuals.Count == 0) { counters[ckey] = idx; return; } // a runner with nothing loaded to spawn

            int visN = e.Byte(0x273) + 1, velN = e.Byte(0x26F) + 1;
            var vis = Read(e.Ptr(0x98), visN * FxVisualSampleSize);
            bool hasVel = e.Ptr(0x88) != 0; var vel = hasVel ? Read(e.Ptr(0x88), velN * FxVelocitySampleSize) : default(Block);

            sb.Append("{\n");
            sb.AppendFormat("\tname \"{0}_{1}_{2}\";\n", group, kw, idx);
            // playOnRun: Treyarch's sources set it on elements that emit an effect (editor-only - the compiled data is the same)
            sb.Append("\teditorFlags " + (group == "looping" ? "looping " : "") + EfxRandFlags + (emitRef.Length > 0 ? " playOnRun" : "") + ";\n");

            var fw = new List<string>();
            if ((flags & 0x2) != 0) fw.Add("spawnRelative");      // Treyarch's order: spawnRelative, spawnFrustumCull, offset, run, rest
            if ((flags & 0x4) != 0) fw.Add("spawnFrustumCull");
            uint off = flags & 0x30; fw.Add(off == 0x10 ? "spawnOffsetSphere" : off == 0x20 ? "spawnOffsetCylinder" : "spawnOffsetNone");
            uint run = flags & 0x1C0; fw.Add(run == 0x40 ? "runRelToSpawn" : run == 0x80 ? "runRelToEffect" : run == 0xC0 ? "runRelToOffset" : run == 0x100 ? "runRelToOffsetEffectNow" : "runRelToWorld");
            foreach (var f in EfxFlagWords) if ((flags & f.Item1) != 0 && f.Item1 != 0x2 && f.Item1 != 0x4) fw.Add(f.Item2);
            sb.Append("\tflags " + string.Join(" ", fw) + ";\n");
            var xw = EfxExtraWords.Where(f => (extra & f.Item1) != 0).Select(f => f.Item2).ToList();
            sb.Append("\textraFlags" + (xw.Count > 0 ? " " + string.Join(" ", xw) : "") + ";\n");

            Action<string, int, double> range = (k, o, mul) => sb.AppendFormat("\t{0} {1} {2};\n", k, Fn(e.Float(o) * mul), Fn(e.Float(o + 4) * mul));
            Action<string, int> irange = (k, o) => sb.AppendFormat("\t{0} {1} {2};\n", k, e.Int(o), e.Int(o + 4));
            double deg = 180.0 / Math.PI;
            range("spawnRange", 0x130, 1); range("fadeInRange", 0x138, 1); range("fadeOutRange", 0x140, 1);
            sb.Append("\tspawnFrustumCullRadius " + Fn(e.Float(0x234)) + ";\n");
            // Emitters shorter-lived than one BO3 frame (~16 ms): BO4 keeps one emitter alive at a time (interval = life on
            // nearly all of its 88 loaded emitters) and the Ray Gun geotrails use 10 / 10 ms. BO3 counts emitDist per particle,
            // so a 10 ms emitter rarely travels far enough to emit - the rings came out rare. Raised to 50 ms (2026-11-04, regular
            // rings), keeping BO4's own relation life = interval: one emitter alive at a time. (BO3's Ray Gun's 400 +- 300 life
            // overlapped ~14 emitters, each dropping its own rings - doubled rings along the trail, 2026-11-14.)
            bool subFrameEmitter = group == "looping" && emitRef.Length > 0 && e.Int(0x128) + Math.Max(0, e.Int(0x12C)) < 16;
            if (subFrameEmitter) sb.Append("\tspawnLooping 50 0;\n\tspawnLoopingSpawnCount 1 0;\n\tspawnOneShot 1 0;\n");
            else if (group == "looping") { sb.AppendFormat("\tspawnLooping {0} {1};\n", e.Int(0x108), e.Int(0x10C) == int.MaxValue ? 0 : e.Int(0x10C)); irange("spawnLoopingSpawnCount", 0x110); sb.Append("\tspawnOneShot 1 0;\n"); }
            else { sb.Append("\tspawnLooping 200 0;\n\tspawnLoopingSpawnCount 1 0;\n"); irange("spawnOneShot", 0x108); }
            irange("spawnDelayMsec", 0x120);
            if (subFrameEmitter) sb.Append("\tlifeSpanMsec 50 0;\n"); else irange("lifeSpanMsec", 0x128);
            range("spawnOrgX", 0x148, 1); range("spawnOrgY", 0x150, 1); range("spawnOrgZ", 0x158, 1);
            range("spawnOffsetRadius", 0x160, 1); range("spawnOffsetHeight", 0x168, 1);
            sb.Append("\tspawnOffsetCylindricalAxis 0;\n");
            range("spawnAnglePitch", 0x170, deg); range("spawnAngleYaw", 0x178, deg); range("spawnAngleRoll", 0x180, deg);
            range("angleVelPitch", 0x188, deg * 1000); range("angleVelYaw", 0x190, deg * 1000); range("angleVelRoll", 0x198, deg * 1000);
            range("initialRot", 0x1A0, deg);
            sb.Append("\trotationAxis 0 0 0 1;\n");
            range("gravity", 0x1A8, 100); range("elasticity", 0x1B0, 1);
            sb.Append("\twindinfluence " + Fn(e.Float(0x240)) + ";\n");

            // atlas (BO3 FX_ATLAS_*)
            int ab = e.Byte(0x265);
            var aw = new List<string> { new[] { "startFixed", "startRandom", "startIndexed", "startFixedRange" }[ab & 3] };
            if ((ab & 0x4) != 0) aw.Add("playOverLife"); if ((ab & 0x8) != 0) aw.Add("loopOnlyNTimes"); if ((ab & 0x10) != 0) aw.Add("lerpFrames"); if ((ab & 0x20) != 0) aw.Add("reverse");
            int colBits = e.Byte(0x269), rowBits = e.Byte(0x26A);
            sb.Append("\tatlasBehavior " + string.Join(" ", aw) + ";\n");
            sb.Append("\tatlasIndex " + e.Byte(0x266) + ";\n\tatlasFps " + e.Byte(0x267) + ";\n\tatlasLoopCount " + e.Byte(0x268) + ";\n");
            sb.Append("\tatlasColIndexBits " + colBits + ";\n\tatlasRowIndexBits " + rowBits + ";\n");
            sb.Append("\tatlasEntryCount " + (colBits + rowBits > 0 ? (1 << colBits) * (1 << rowBits) : 0) + ";\n");
            sb.Append("\tatlasIndexRange " + (e.Byte(0x26B) <= 1 ? 0 : e.Byte(0x26B)) + ";\n");

            // velocity graphs: sample = graph / (1000 * (n - 1)) (local frame at +0x00, world at +0x30)
            double vf = 1000.0 * Math.Max(1, velN - 1);
            for (int frame = 0; frame < 2; frame++)
                for (int c = 0; c < 3; c++)
                {
                    int fo = frame * 0x30;
                    EfxGraph(sb, "velGraph" + frame + "XYZ"[c], velN,
                        k => !hasVel ? 0 : vel.Float(k * FxVelocitySampleSize + fo + c * 4) * vf,
                        k => !hasVel ? 0 : (vel.Float(k * FxVelocitySampleSize + fo + c * 4) + vel.Float(k * FxVelocitySampleSize + fo + 0x0C + c * 4)) * vf);
                }

            Func<int, int, float> vb = (k, o) => vis.Float(k * FxVisualSampleSize + o);          // base half
            Func<int, int, float> va = (k, o) => vis.Float(k * FxVisualSampleSize + 0x34 + o);   // amplitude half
            // rotation delta is stored per sample interval; with useBackCompatVel off (how this writes) the graph is
            // delta * 1000 * (n - 1) / life (checked against Treyarch's sources: 93.5%; the back-compat form is x deg, no /life)
            double rf = 1000.0 * Math.Max(1, visN - 1) / Math.Max(1, e.Int(0x128));
            EfxGraph(sb, "rotGraph", visN, k => vb(k, 0x04) * rf, k => (vb(k, 0x04) + va(k, 0x04)) * rf);
            EfxGraph(sb, "sizeGraph0", visN, k => 2 * vb(k, 0x0C), k => 2 * (vb(k, 0x0C) + va(k, 0x0C)));
            EfxGraph(sb, "sizeGraph1", visN, k => 2 * vb(k, 0x10), k => 2 * (vb(k, 0x10) + va(k, 0x10)));
            // scale only matters on models (BO4 stores the graph value); elsewhere BO4 has 1 and Treyarch's sources 0
            double so = type == 7 ? 0 : 1;
            EfxGraph(sb, "scaleGraph", visN, k => vb(k, 0x14) - so, k => vb(k, 0x14) + va(k, 0x14) - so);
            EfxGraph(sb, "childSizeScaleGraph", visN, k => vb(k, 0x30), k => vb(k, 0x30) + va(k, 0x30));

            // BO4 glow tint (retail +0x208 RGB, sprite types 0-4 only): BO4's oit_apply multiplies only a compute
            // sprite's glow by it (FxComputeSprite_ExtraPack +12). It follows the material: 1 default, 0.0212 on _hdr
            // sparks / fire, (0.1798 0.2932 0.575) on light_phosphorous / light_artifact cards, 0 where the material
            // has no glow (unused - left alone). BO3's only glow-only per-element multiplier is the intensity
            // (Data.hdrScale = elem hdrScale x intensity), so the tint's scale goes into lightIntensityGraph and only a
            // coloured tint's hue ratio into the colour (in game 2026-11-13: base Mk2-V muzzle then matched BO4).
            double tr = 1, tg = 1, tb = 1, tintScale = 1;
            if (type <= 4)
            {
                double r8 = e.Float(0x208), g8 = e.Float(0x20C), b8 = e.Float(0x210), m8 = Math.Max(r8, Math.Max(g8, b8));
                if (m8 > 0 && !double.IsNaN(m8) && m8 < 1e6) { tintScale = m8; tr = r8 / m8; tg = g8 / m8; tb = b8 / m8; }
            }
            // colour: base / amplitude halves hold the two curves' colours, as stored, times a coloured tint's hue
            Func<int, int, int, double> col = (k, half, c) => vis.Byte(k * FxVisualSampleSize + half * 0x34 + c) / 255.0 * (c == 0 ? tr : c == 1 ? tg : tb);
            EfxColorGraph(sb, visN, col);
            EfxGraph(sb, "alphaGraph", visN, k => vis.Byte(k * FxVisualSampleSize + 3) / 255.0, k => vis.Byte(k * FxVisualSampleSize + 0x34 + 3) / 255.0, true);

            // light graphs: dynamic lights x11 (BO3/BO4 ratio across Treyarch's shared effects), lens flares as BO4 stores
            // them. On sprites +0x20 is BO3's lightIntensityGraph (equal on 2007 of 2907 shared sprite elements): both
            // engines multiply a compute sprite's glow (only) by it - BO4 2^elem stops x intensity, BO3 material scale x
            // intensity - so it stays BO4's value, times the glow tint above. (Folding it into the colour instead left
            // low-value sprites, power-up core 0.01, up to 100x too dark - 2026-10-12.)
            if (type == 8 || type == 9) EfxGraph(sb, "lightIntensityGraph", visN, k => 11 * vb(k, 0x20), k => 11 * (vb(k, 0x20) + va(k, 0x20)));
            else EfxGraph(sb, "lightIntensityGraph", visN, k => vb(k, 0x20) * tintScale, k => (vb(k, 0x20) + va(k, 0x20)) * tintScale);
            EfxGraph(sb, "lightRadiusGraph", visN, k => vb(k, 0x28), k => vb(k, 0x28) + va(k, 0x28));
            EfxGraph(sb, "lightFovGraph", visN, k => vb(k, 0x2C), k => vb(k, 0x2C) + va(k, 0x2C));

            // inherit / attractor samples: FxFloatRange per sample
            int inhN = e.Byte(0x270) + 1, attN = e.Byte(0x271) + 1;
            bool hasInh = e.Ptr(0x90) != 0; var inh = hasInh ? Read(e.Ptr(0x90), inhN * 8) : default(Block);
            bool hasAtt = e.Ptr(0xA0) != 0; var att = hasAtt ? Read(e.Ptr(0xA0), attN * 8) : default(Block);
            EfxGraph(sb, "inheritParentMovementGraph", !hasInh ? 1 : inhN, k => !hasInh ? 1 : inh.Float(k * 8), k => !hasInh ? 1 : inh.Float(k * 8) + inh.Float(k * 8 + 4));
            EfxGraph(sb, "attractorGraph", !hasAtt ? 1 : attN, k => !hasAtt ? 1 : att.Float(k * 8), k => !hasAtt ? 1 : att.Float(k * 8) + att.Float(k * 8 + 4));

            sb.AppendFormat("\tattractorLocalPosition {0} {1} {2};\n", Fn(e.Float(0x1F0)), Fn(e.Float(0x1F4)), Fn(e.Float(0x1F8)));
            sb.Append("\tlightingFrac " + Fn(e.Byte(0x275) / 255.0) + ";\n");
            // collision: BO3 stores mins/maxs = offset -/+ radius
            float r = (e.Float(0x1E4) - e.Float(0x1D8)) / 2;
            sb.AppendFormat("\tcollOffset {0} {1} {2};\n", Fn((e.Float(0x1D8) + e.Float(0x1E4)) / 2), Fn((e.Float(0x1DC) + e.Float(0x1E8)) / 2), Fn((e.Float(0x1E0) + e.Float(0x1EC)) / 2));
            sb.Append("\tcollRadius " + Fn(r) + ";\n");
            sb.AppendFormat("\tfxOnImpact \"{0}\";\n", EfxPathFor(EfxEffectRef(e.Ptr(0xC8))));
            sb.AppendFormat("\tfxOnDeath \"{0}\";\n", EfxPathFor(EfxEffectRef(e.Ptr(0xD8))));
            sb.Append("\tdisplacement " + e.Byte(0x274) + ";\n");
            sb.AppendFormat("\temission \"{0}\";\n", emitRef);
            range("emitDist", 0x1B8, 1); range("emitDistVariance", 0x1C0, 1); range("emitDensity", 0x1C8, 1);
            sb.Append("\temitSizeForDensity " + Fn(e.Float(0x238)) + ";\n");
            sb.AppendFormat("\tattachment \"{0}\";\n", EfxPathFor(EfxEffectRef(e.Ptr(0xF8))));
            range("attachmentDensity", 0x1D0, 1);
            sb.Append("\tattachmentSizeForDensity " + Fn(e.Float(0x23C)) + ";\n");

            // trail def (BO3 FxTrailDef layout)
            if (type == 5 && e.Ptr(0x80) != 0)
            {
                var t = Read(e.Ptr(0x80), 0x14);
                sb.Append("\ttrailSplitDist " + t.Int(0x08) + ";\n\ttrailScrollTime " + Fn(t.Int(0x00) / 1000.0) + ";\n\ttrailRepeatDist " + t.Int(0x04) + ";\n");
                sb.Append("\ttrailFadeInDist " + Fn(t.Float(0x0C)) + ";\n\ttrailFadeOutDist " + Fn(t.Float(0x10)) + ";\n");
            }
            else sb.Append("\ttrailSplitDist 0;\n\ttrailScrollTime 0;\n\ttrailRepeatDist 0;\n\ttrailFadeInDist 0;\n\ttrailFadeOutDist 0;\n");
            sb.Append("\talphafadetimemsec " + e.UShort(0x25C) + ";\n\tmaxwind_mag " + e.UShort(0x25E) + ";\n\tmaxwind_life " + e.UShort(0x262) + ";\n\tmaxwind_interval " + e.UShort(0x260) + ";\n");

            // sounds: alias name hashes
            string spawnSnd = e.Ptr(0xB0) != 0 ? Bo3AliasName(N(e.Hash(0xB0))) : null, followSnd = e.Ptr(0xB8) != 0 ? Bo3AliasName(N(e.Hash(0xB8))) : null; // _t8 when BO3 has the alias name
            sb.Append("\telemSpawnSound\n\t{\n" + (spawnSnd != null ? "\t\t\"" + spawnSnd + "\"\n" : "") + "\t};\n");
            sb.Append("\telemFollowSound\n\t{\n" + (followSnd != null ? "\t\t\"" + followSnd + "\"\n" : "") + "\t};\n");
            sb.Append("\tcloudDensity 1024 0;\n");
            if (type == 8 || type == 9 || type == 10) sb.Append("\tspotLightFovInnerFraction 0.5;\n\tspotLightStartRadius 36;\n\tspotLightEndRadius 196;\n");
            else sb.Append("\tspotLightFovInnerFraction 0;\n\tspotLightStartRadius 0;\n\tspotLightEndRadius 0;\n");
            sb.Append("\talphaDissolve " + Fn(e.Float(0x21C)) + ";\n\tzFeather " + Fn(e.Float(0x220)) + ";\n");
            sb.Append("\tfalloffBeginAngle " + e.Int(0x228) + ";\n\tfalloffEndAngle " + e.Int(0x22C) + ";\n");
            if (type == 11) sb.AppendFormat("\tlfSourceDir {0} {1} {2};\n\tlfSourceSize {3};\n", Fn(e.Float(0x10)), Fn(e.Float(0x14)), Fn(e.Float(0x18)), Fn(e.Float(0x1C)));
            else sb.Append("\tlfSourceDir 0 0 0;\n\tlfSourceSize 0;\n");
            // trail cross-section (BO3 FxTrailDef +0x14 vertCount, +0x18 FxTrailVertex* (pos xy, normal xy, texCoord;
            // 0x14 each), +0x20 indCount, +0x28 u16 indices = line segment pairs) -> "trailDef { x y texCoord } { index }"
            // as Treyarch's .efx write it; the linker refuses a trail without one ("Trail cross-section cannot be empty")
            if (type == 5 && e.Ptr(0x80) != 0)
            {
                var t = Read(e.Ptr(0x80), 0x30);
                int vc = t.Int(0x14), ic = t.Int(0x20);
                if (vc > 0 && vc <= 1024 && ic > 0 && ic <= 4096 && t.Ptr(0x18) != 0 && t.Ptr(0x28) != 0)
                {
                    var verts = Read(t.Ptr(0x18), vc * 0x14);
                    var inds = Read(t.Ptr(0x28), ic * 2);
                    sb.Append("\ttrailDef\n\t{\n");
                    for (int k = 0; k < vc; k++)
                        sb.AppendFormat("\t\t{0} {1} {2}\n", Fn(verts.Float(k * 0x14)), Fn(verts.Float(k * 0x14 + 4)), Fn(verts.Float(k * 0x14 + 0x10)));
                    sb.Append("\t} {\n");
                    for (int k = 0; k < ic; k++) sb.Append("\t\t" + inds.UShort(k * 2) + "\n");
                    sb.Append("\t};\n");
                }
                else x.Warnings.Add("trail element without a cross-section");
            }
            sb.AppendFormat("\tbillboardPivot {0} {1};\n", Fn(e.Float(0x214) / 2), Fn(-e.Float(0x218) / 2));
            sb.Append("\tlevelOfDetail 0;\n");

            // visual block
            sb.Append("\t" + kw + "\n\t{\n");
            if (type == 8 && e.Ptr(0x00) != 0) EfxLightDef(sb, e.Ptr(0x00), vb(0, 0x2C));
            else if (type == 11)
            {
                // FxLensFlareVisualDef inline: uuid (Windows GUID byte order), source dir, source size; a pointer here = no flare
                long first = e.Ptr(0x00);
                if (first != 0 && (first < 0x10000000000L || first > 0x7FF000000000L))
                {
                    uint d1 = e.UInt(0x00); ushort d2 = e.UShort(0x04), d3 = e.UShort(0x06);
                    var d4 = new byte[8]; for (int i = 0; i < 8; i++) d4[i] = e.Byte(0x08 + i);
                    sb.AppendFormat("\t\t\"{0:x8}-{1:x4}-{2:x4}-{3:x2}{4:x2}-{5:x2}{6:x2}{7:x2}{8:x2}{9:x2}{10:x2}\"\n", d1, d2, d3, d4[0], d4[1], d4[2], d4[3], d4[4], d4[5], d4[6], d4[7]);
                }
            }
            else foreach (var v in visuals) sb.Append("\t\t\"" + v.Item1 + "\"\n");
            sb.Append("\t};\n}\n");
        }

        /// <summary>The element's visuals as (BO3 name, BO4 name) - materials, models, runner effects, decal materials.</summary>
        List<Tuple<string, string>> EfxVisuals(Block e, int type, EfxExport x, long fxHash = 0, int elem = -1)
        {
            var list = new List<Tuple<string, string>>();
            int visCount = e.Byte(0x26E);
            long vp = e.Ptr(0x00);
            if (vp == 0 || type == 8 || type == 9 || type == 10 || type == 11 || type == 12) return list;
            var ptrs = new List<long>();
            if (type == 13) { var arr = Read(vp, Math.Max(visCount, 1) * 0x18); for (int i = 0; i < Math.Max(visCount, 1) * 3; i++) ptrs.Add(arr.Ptr(i * 8)); }
            else if (visCount <= 1) ptrs.Add(vp);
            else { var arr = Read(vp, visCount * 8); for (int i = 0; i < visCount; i++) ptrs.Add(arr.Ptr(i * 8)); }
            for (int vi = 0; vi < ptrs.Count; vi++)
            {
                long p = ptrs[vi];
                if (p == 0) continue;
                if (type == 14 && FxSlotFreed(p))
                {
                    // Cordycep's placeholder: the running game's copy of this effect names the real one
                    long liveName = elem >= 0 ? LiveRunnerName(fxHash, elem, vi) : 0;
                    if (liveName != 0)
                    {
                        string ln = N(liveName);
                        list.Add(Tuple.Create(EfxPathFor(ln), ln));
                        lock (LiveFilledFx) LiveFilledFx.Add(N(fxHash));
                        if (!fxByHash.ContainsKey(liveName)) lock (LiveOnlyRunners) LiveOnlyRunners.Add(ln);
                        continue;
                    }
                    x.Warnings.Add("a runner's effect isn't loaded (its zone was unloaded) - that runner was left out; load a zone that has it to export it");
                    continue;
                }
                string bo4 = FxVisualName(p) ?? "";
                if (type == 14 && IsZoneRunnerHash(p) && !fxByHash.ContainsKey(p & 0x7FFFFFFFFFFFFFFFL)) lock (LiveOnlyRunners) LiveOnlyRunners.Add(bo4);
                if (type == 14) { list.Add(Tuple.Create(EfxPathFor(bo4), bo4)); continue; }
                if (type == 7) { list.Add(Tuple.Create(Bo3ClashRef("xmodel", bo4), bo4)); continue; } // _t8 when BO3 has its own of that name and BO4's is exported as _t8
                string bo3 = EfxMaterialName(bo4);
                list.Add(Tuple.Create(bo3, bo4));
                if (!x.Materials.Contains(bo4)) x.Materials.Add(bo4);
                if (bo4.StartsWith("hash_")) x.Warnings.Add("unresolved material " + bo4);
            }
            return list;
        }

        // dynamicLight2's embedded Radiant lightdef, rebuilt from BO4's baked light (colour x intensity, radius, inner cone,
        // volumetric flag / boost, cookie def name) on Treyarch's template
        void EfxLightDef(StringBuilder sb, long p, float fov)
        {
            var l = Read(p, FxLightSize);
            float cr = l.Float(0xB8), cg = l.Float(0xBC), cb = l.Float(0xC0), mx = Math.Max(cr, Math.Max(cg, cb));
            Func<float, string> srgb = v => { double c = mx > 0 ? v / mx : 1; c = c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055; return Fn(c); };
            bool spot = l.Float(0xCC) > -0.99f && l.Float(0xCC) < 0.9999f;
            bool volumetric = (l.UInt(0x124) & 0x10000) != 0;
            var defName = new StringBuilder(); for (int i = 0x158; i < 0x158 + 64 && l.Byte(i) != 0; i++) defName.Append((char)l.Byte(i));
            sb.Append("\t\tnew\n\t\t{\n");
            Action<string> kv = s => sb.Append("\t\t\t" + s + "\n");
            kv("PRIMARY_TYPE " + (spot ? "PRIMARY_SPOT" : "PRIMARY_OMNI"));
            kv("_color " + srgb(cr) + " " + srgb(cg) + " " + srgb(cb));
            kv("angles 0 0 0"); kv("culling_cutoff 0"); kv("culling_falloff 0"); kv("cut_on 0");
            if (defName.Length > 0) kv("def " + defName);
            kv("falloffdistance 10"); kv("far_edge " + Fn(l.Float(0xD8))); kv("fov_outer " + Fn(fov > 0 ? fov : 90)); kv("near_edge 0");
            kv("penumbraRadius 3"); kv("radius " + Fn(l.Float(0xDC))); kv("shadowmapScale 1"); kv("spec_comp 0"); kv("superellipse 0.75 1 0.75 1");
            kv("ENABLE_FALLOFF 1"); kv("NO_CULL 0"); kv("PRIMARY_NOSHADOWMAP 1"); kv("PROBE_ONLY 0"); kv("bake_intensity_scale 1"); kv("bulbLength 0");
            kv("classname light"); kv("client_server ClientSide"); kv("cull_dist 0"); kv("culling_use_pure_radius 0"); kv("def_angle 0"); kv("def_center 0 0");
            kv("def_offset 0 0"); kv("def_rotation 0"); kv("def_scroll 0 0"); kv("def_shear 0 0"); kv("def_tile 1 1"); kv("excludeDedicated Off");
            kv("lightingstate1 1"); kv("lightingstate2 1"); kv("lightingstate3 1"); kv("lightingstate4 1"); kv("min_light_cutoff 0"); kv("name light");
            kv("origin 0 0 0"); kv("ortho_effect 0"); kv("roundness 0.5"); kv("scriptable 0"); kv("shadowUpdate Never"); kv("stops 11");
            kv("volumetric " + (volumetric ? 1 : 0)); kv("volumetricCookies 0"); kv("volumetricIntensityBoost " + Fn(volumetric ? l.Float(0x12C) : 0)); kv("volumetricSampleCount 8");
            sb.Append("\t\t};\n");
        }

        // A graph: two curves sampled at BO4's n evenly spaced sample times; scale = largest magnitude, keys normalised
        static void EfxGraph(StringBuilder sb, string name, int n, Func<int, double> c1, Func<int, double> c2, bool unitScale = false)
        {
            n = Math.Max(1, n);
            var a = new double[n]; var b = new double[n]; double mx = 0;
            for (int k = 0; k < n; k++) { a[k] = c1(k); b[k] = c2(k); mx = Math.Max(mx, Math.Max(Math.Abs(a[k]), Math.Abs(b[k]))); }
            double scale = unitScale ? 1 : mx;
            sb.Append("\t" + name + " " + Fn(scale) + "\n\t{\n");
            foreach (var curve in new[] { a, b })
            {
                sb.Append("\t\t{\n");
                if (n == 1) { sb.Append("\t\t\t0 " + Fn(scale == 0 ? 0 : curve[0] / scale) + "\n\t\t\t1 " + Fn(scale == 0 ? 0 : curve[0] / scale) + "\n"); }
                else for (int k = 0; k < n; k++) sb.Append("\t\t\t" + Fn(k / (double)(n - 1)) + " " + Fn(scale == 0 ? 0 : curve[k] / scale) + "\n");
                sb.Append("\t\t}\n");
            }
            sb.Append("\t};\n");
        }

        static void EfxColorGraph(StringBuilder sb, int n, Func<int, int, int, double> col)
        {
            n = Math.Max(1, n);
            sb.Append("\tcolorGraph 1\n\t{\n");
            for (int half = 0; half < 2; half++)
            {
                sb.Append("\t\t{\n");
                for (int k = 0; k < Math.Max(2, n); k++)
                {
                    int s = n == 1 ? 0 : k; double t = n == 1 ? k : k / (double)(n - 1);
                    sb.AppendFormat("\t\t\t{0} {1} {2} {3}\n", Fn(t), Fn(col(s, half, 0)), Fn(col(s, half, 1)), Fn(col(s, half, 2)));
                    if (n > 1 && k == n - 1) break;
                }
                sb.Append("\t\t}\n");
            }
            sb.Append("\t};\n");
        }
    }
}
