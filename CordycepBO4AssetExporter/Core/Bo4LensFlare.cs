using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ Lens flares (BO4 "klf" asset, pool 35)
    // BO4 keeps lens flares compiled for the GPU; BO3 wants the editor .klf back (share/raw/lensflares). Effects find a
    // flare by its uuid, and BO4 names every effect-used flare after its uuid string. The compiled -> editor rules were
    // read off the flares both games ship (BO3's stock lf_flash_exp_grenade, lf_flash_spark_sm,
    // lf_light_fluorescent_streak_large... = the BO4 klf of the same uuid, field for field):
    //   root (0xE8): +0x00 char* name, +0x08 XHash, +0x28 elems (0x2D8 each), +0xC0 u16 elem count,
    //     +0xC8 grime image, +0xD0 1 = directional
    //   elem: +0x08 count; gradient descs (0x34: int mode[2] (0 = no gradient, else the gradient mode), int mix,
    //     float begin[2] = CenterPos, end[2] = EdgePos, inner[2] = CenterValue, outer[2] = EdgeValue, power[2]):
    //     +0x10/+0x44 position x/y (BO4 only), +0xA0/+0xD4 offset x/y, +0x158/+0x18C scale x/y, +0x1E0 colour, +0x24C taper
    //   distributions (base = min, spacing = (max - min) / (count - 1) when distributed, variance = max - min when random,
    //     seed = seed[seedIndex], flags bit 2 = screen relative / screen offset; a constrained y is a copy of x):
    //     +0x78/+0x8C position (x 0.2), +0x108/+0x11C offset (/ 50), +0x130 rotation (radians, seed +0x144,
    //     facing = +0x148 >> 3), +0x1C0/+0x1D0 scale (0x10 each, / 50), +0x214 colour strength (seed +0x220)
    //   +0x14C scale type, +0x150 scale ratio, +0x154 mirrored, +0x224 tint (colour / 255),
    //   +0x230 depth fade: in scale/bias = -1/(begin-end), begin/(begin-end); out scale/bias = 1/(begin-end), -end/(begin-end);
    //     value scale/bias = max - min, min; power (disabled = 0 1 0 1 0 1 1), +0x280 maxTaper (radians),
    //   +0x2C8 texture image, +0x2D0 colorIntensity, +0x2D4 grimeIntensity.
    public sealed partial class Bo4AssetExporter
    {
        const int KlfSize = 0xE8, KlfElemSize = 0x2D8;
        public const string FlareImageGdtName = "t8_lensflare_images.gdt";

        static readonly string[] KlfGradientModes = { "FX_LENSFLARE_GRADIENT_OFF", "FX_LENSFLARE_GRADIENT_SPRITE_TO_SCREEN", "FX_LENSFLARE_GRADIENT_SPRITE_TO_SCREEN_X",
            "FX_LENSFLARE_GRADIENT_SPRITE_TO_SCREEN_Y", "FX_LENSFLARE_GRADIENT_SPRITE_TO_RAY", "FX_LENSFLARE_GRADIENT_SOURCE_TO_SCREEN",
            "FX_LENSFLARE_GRADIENT_SOURCE_TO_SCREEN_X", "FX_LENSFLARE_GRADIENT_SOURCE_TO_SCREEN_Y" };
        static readonly string[] KlfMixModes = { "FX_LENSFLARE_GRADIENT_MULTIPLY", "FX_LENSFLARE_GRADIENT_ADD", "FX_LENSFLARE_GRADIENT_MIN", "FX_LENSFLARE_GRADIENT_MAX" };
        static readonly string[] KlfRatios = { "FX_LENSFLARE_RATIO_OFF", "FX_LENSFLARE_RATIO_1_1", "FX_LENSFLARE_RATIO_1_2", "FX_LENSFLARE_RATIO_1_4",
            "FX_LENSFLARE_RATIO_1_8", "FX_LENSFLARE_RATIO_2_1", "FX_LENSFLARE_RATIO_4_1", "FX_LENSFLARE_RATIO_8_1" };
        static readonly string[] KlfFacings = { "FX_LENSFLARE_FACING_NONE", "FX_LENSFLARE_FACING_SCREEN_CENTER", "FX_LENSFLARE_FACING_SCREEN_CENTER_HORIZONTAL",
            "FX_LENSFLARE_FACING_SCREEN_CENTER_VERTICAL", "FX_LENSFLARE_FACING_SOURCE", "FX_LENSFLARE_FACING_SOURCE_HORIZONTAL", "FX_LENSFLARE_FACING_SOURCE_VERTICAL" };

        void DescribeKlf(Bo4Asset a, Block h)
        {
            // the name is a plain string (often the uuid the effects use) - put it in the dictionary so the list shows it
            string name = CString(h.Ptr(0x00));
            if (name.Length > 0) dict.Add(name);
            a.NameHash = h.Hash(0x08);
            int count = h.UShort(0xC0);
            a.Info = count + " element" + (count == 1 ? "" : "s") + (h.Int(0xD0) == 1 ? ", directional" : "") + ", grime " + (KlfImageName(h.Ptr(0xC8)) ?? "none");
        }

        string KlfImageName(long image) { return image == 0 ? null : N(ImageNameHash(image)); }

        // BO3 ships the fxt_ flare textures (fxt_lf_*, fxt_light_incandescent_hot, fxt_ring_ui); BO4's own (fxt8_,
        // unresolved hashes) are exported with the flare
        static bool KlfImageIsBo3(string name) { return name.StartsWith("fxt_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("$"); }

        static bool IsUuid(string s) { Guid g; return Guid.TryParse(s, out g) && s.Length == 36; }

        // A stable uuid for a flare BO4 names by something else (BO3's .klf needs one)
        static string UuidFor(string name)
        {
            using (var md5 = MD5.Create())
            {
                var b = md5.ComputeHash(Encoding.UTF8.GetBytes("bo4klf:" + name));
                b[6] = (byte)((b[6] & 0x0F) | 0x30); b[8] = (byte)((b[8] & 0x3F) | 0x80);
                return new Guid(b).ToString();
            }
        }

        static string Kf(double v)
        {
            // trim float noise (2499.99976 -> 2500) without losing small values
            double r = Math.Round(v, 6);
            if (Math.Abs(r) >= 1 && Math.Abs(r - Math.Round(r)) < 0.001 * Math.Abs(r)) r = Math.Round(r);
            else if (Math.Abs(r) >= 1) r = Math.Round(r, 4);
            return r.ToString("0.######", CultureInfo.InvariantCulture);
        }

        /// <summary>The flare textures BO3 doesn't ship (elements + grime), to export as PNGs.</summary>
        public List<ImageJob> KlfImageJobs(long header, List<string> skipped)
        {
            var jobs = new List<ImageJob>();
            foreach (var img in KlfImages(header))
            {
                var job = ImageJobFor(img.Value, img.Key);
                if (job != null) jobs.Add(job); else skipped.Add(img.Key + " (not streamed)");
            }
            return jobs;
        }

        // image name -> GfxImage for the textures to export
        Dictionary<string, long> KlfImages(long header)
        {
            var r = Read(header, KlfSize);
            var list = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            Action<long> add = p => { string n = KlfImageName(p); if (n != null && !KlfImageIsBo3(n) && !list.ContainsKey(n)) list[n] = p; };
            add(r.Ptr(0xC8));
            int count = Math.Min((int)r.UShort(0xC0), 64);
            long ep = r.Ptr(0x28);
            for (int i = 0; i < count && ep != 0; i++) add(Read(ep + (long)i * KlfElemSize, KlfElemSize).Ptr(0x2C8));
            return list;
        }

        /// <summary>image.gdf entries for the flare's own textures, set up like BO3's lens flare images (effectMap, clamped, no mips).</summary>
        public string KlfImageGdt(long header)
        {
            var sb = new StringBuilder(GdtOpen());
            foreach (var img in KlfImages(header)) GdtEntry(sb, GdtImageName(img.Key), "image", KlfImageFields(GdtImageName(img.Key)));
            sb.Append(GdtClose());
            return sb.ToString();
        }

        /// <summary>image.gdf fields of a lens flare texture: like BO3's lens flare images (effectMap, clamped, no mips).</summary>
        static List<KeyValuePair<string, string>> KlfImageFields(string image)
        {
            var f = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (k, v) => f.Add(new KeyValuePair<string, string>(k, v));
            add("arabicUnsafe", "0"); add("baseImage", MaterialImageFolder + image + ".png");
            add("clampU", "1"); add("clampV", "1"); add("colorSRGB", "0");
            add("compressionMethod", "compressed high color"); add("coreSemantic", "sRGB3chAlpha");
            add("doNotResize", "0"); add("forceStreaming", "0"); add("fromAlpha", "0"); add("germanUnsafe", "0");
            add("glossVarianceScale", "1"); add("himipStreaming", "0"); add("imageType", "Texture"); add("japaneseUnsafe", "0");
            add("legallyApproved", "0"); add("matureContent", "0"); add("mipBase", "1/1"); add("mipMode", "Luminance Alpha");
            add("mipNorm", "0"); add("noMipMaps", "1"); add("noPicMip", "0"); add("premulAlpha", "1"); add("semantic", "effectMap");
            add("streamable", "0"); add("textureAtlasColumnCount", "1"); add("textureAtlasRowCount", "1"); add("type", "image");
            return f;
        }

        sealed class KlfAxis { public double Min, Max, Variance; public string Mode; public int Seed; public int Flags; }

        // A distribution block -> editor min / max / mode / variance (values x unit = editor units)
        static KlfAxis ReadKlfAxis(Block e, int o, int seedOffset, int count, double unit)
        {
            double b = e.Float(o), s = e.Float(o + 4), v = e.Float(o + 8);
            var a = new KlfAxis { Seed = e.Int(seedOffset), Min = b * unit };
            if (s != 0 && count > 1) { a.Mode = "FX_LENSFLARE_DISTRIBUTED"; a.Max = (b + s * (count - 1)) * unit; a.Variance = v * unit; }
            else if (v != 0) { a.Mode = "FX_LENSFLARE_RANDOM"; a.Max = (b + v) * unit; a.Variance = 0; }
            else { a.Mode = "FX_LENSFLARE_FIXED"; a.Max = a.Min; a.Variance = 0; }
            return a;
        }

        static bool SameAxis(Block e, int x, int y, int len)
        {
            for (int i = 0; i < len; i += 4) if (e.UInt(x + i) != e.UInt(y + i)) return false;
            return true;
        }

        string ExportKlf(long header)
        {
            var r = Read(header, KlfSize);
            string name = CString(r.Ptr(0x00));
            if (name.Length == 0) name = N(r.Hash(0x08));
            string uuid = IsUuid(name) ? name : UuidFor(name);
            int count = Math.Min((int)r.UShort(0xC0), 64);
            long ep = r.Ptr(0x28);
            var sb = new StringBuilder();
            Action<int, string> line = (indent, s) => sb.Append(new string(' ', indent * 4)).Append(s).Append("\r\n");
            sb.Append("gradientDefVersion 1\r\nelemDefVersion 11\r\ndefVersion 6\r\n{\r\n");
            line(1, "name \"" + name + "\"");
            line(1, "uuid \"" + uuid + "\"");
            line(1, "type " + (r.Int(0xD0) == 1 ? "FX_LENSFLARE_DIRECTIONAL" : "FX_LENSFLARE_RADIAL"));
            line(1, "grimeName \"" + (KlfImageName(r.Ptr(0xC8)) ?? "") + "\"");
            line(1, "elems [");
            for (int i = 0; i < count && ep != 0; i++)
            {
                var e = Read(ep + (long)i * KlfElemSize, KlfElemSize);
                int n = Math.Max(1, e.Int(0x08));
                Action<string, string> kv = (k, v) => line(3, k + " " + v);

                var posX = ReadKlfAxis(e, 0x78, 0x84, n, 5); var posY = ReadKlfAxis(e, 0x8C, 0x98, n, 5);
                var offX = ReadKlfAxis(e, 0x108, 0x114, n, 50); var offY = ReadKlfAxis(e, 0x11C, 0x128, n, 50);
                var rot = ReadKlfAxis(e, 0x130, 0x144, n, 180 / Math.PI);
                var sclX = ReadKlfAxis(e, 0x1C0, 0x1CC, n, 50); var sclY = ReadKlfAxis(e, 0x1D0, 0x1DC, n, 50);
                var col = ReadKlfAxis(e, 0x214, 0x220, n, 1);
                posX.Flags = e.Int(0x88); offX.Flags = e.Int(0x118);

                // seed slots: every distinct seed the element uses gets one of the four
                var seeds = new List<int>();
                Func<int, int> slot = s => { int k = seeds.IndexOf(s); if (k >= 0) return k; if (seeds.Count < 4) { seeds.Add(s); return seeds.Count - 1; } return 0; };
                int colSlot = slot(col.Seed), posXSlot = slot(posX.Seed), offXSlot = slot(offX.Seed), sclXSlot = slot(sclX.Seed);
                int rotSlot = slot(rot.Seed), posYSlot = slot(posY.Seed), offYSlot = slot(offY.Seed), sclYSlot = slot(sclY.Seed);
                int[] defaults = { 10, 20, 30, 40 };
                for (int k = seeds.Count; k < 4; k++) seeds.Add(defaults[k]);

                line(2, "{");
                kv("name", "\"elem" + i + "\"");
                kv("count", n.ToString());
                long tex = e.Ptr(0x2C8);
                kv("textureName", "\"" + (tex != 0 ? GdtImageName(KlfImageName(tex)) : "$white") + "\"");
                line(3, "seed ["); foreach (int s in seeds) line(4, s.ToString()); line(3, "]");
                line(3, "seedLocked ["); for (int k = 0; k < 4; k++) line(4, "0"); line(3, "]");
                kv("order", "FX_LENSFLARE_ORDER_SRPO");
                kv("colorIntensity", Kf(e.Float(0x2D0)));
                kv("grimeIntensity", Kf(e.Float(0x2D4)));
                line(3, "color [");
                for (int k = 0; k < 3; k++) line(4, ((int)Math.Round(Math.Max(0, Math.Min(1, e.Float(0x224 + k * 4))) * 255)).ToString());
                line(3, "]");
                kv("colorMode", col.Mode); kv("colorSeedIndex", colSlot.ToString()); kv("colorVariance", Kf(col.Variance));
                kv("minColorStrength", Kf(col.Min)); kv("maxColorStrength", Kf(col.Max)); kv("previousMaxColorStrength", Kf(col.Max));

                // depth fade
                double ia = e.Float(0x230), ib = e.Float(0x234), oc = e.Float(0x238), oe = e.Float(0x23C), vs = e.Float(0x240), vb = e.Float(0x244), dp = e.Float(0x248);
                bool depth = !(ia == 0 && oc == 0 && vs == 0 && vb == 1);
                double bfi = 0, efi = 0, bfo = 0, efo = 0;
                if (depth && ia != 0) { bfi = -ib / ia; efi = bfi + 1 / ia; }
                if (depth && oc != 0) { efo = -oe / oc; bfo = efo + 1 / oc; }
                kv("colorDepthEnabled", depth ? "1" : "0");
                kv("colorDepthBeginFadeIn", Kf(bfi)); kv("colorDepthEndFadeIn", Kf(efi));
                kv("colorDepthBeginFadeOut", Kf(bfo)); kv("colorDepthEndFadeOut", Kf(efo));
                kv("colorDepthPower", Kf(depth ? dp : 1)); kv("colorDepthMin", Kf(depth ? vb : 0)); kv("colorDepthMax", Kf(depth ? vs + vb : 1));

                KlfGradient(kv, "color", e, 0x1E0, "FX_LENSFLARE_GRADIENT_SOURCE_TO_SCREEN");
                kv("maxTaper", Kf(e.Float(0x280) * 180 / Math.PI));
                KlfGradient(kv, "taper", e, 0x24C, "FX_LENSFLARE_GRADIENT_SPRITE_TO_SCREEN");

                bool posConstrained = SameAxis(e, 0x78, 0x8C, 0x14);
                kv("positionType", (posX.Flags & 4) != 0 ? "FX_LENSFLARE_POSITION_SCREEN_RELATIVE" : "FX_LENSFLARE_POSITION_RAY_RELATIVE");
                KlfAxisFields(kv, "Position", posX, posY, posXSlot, posYSlot, posConstrained, "positionIsConstrained");

                bool offConstrained = SameAxis(e, 0x108, 0x11C, 0x14);
                kv("offsetType", (offX.Flags & 4) != 0 ? "FX_LENSFLARE_SCREEN_OFFSET" : "FX_LENSFLARE_SELF_OFFSET");
                KlfAxisFields(kv, "Offset", offX, offY, offXSlot, offYSlot, offConstrained, "offsetIsConstrained");
                KlfGradient(kv, "offset", e, 0xA0, "FX_LENSFLARE_GRADIENT_SOURCE_TO_SCREEN");

                kv("scaleType", e.Int(0x14C) == 1 ? "FX_LENSFLARE_WORLD_SCALE" : "FX_LENSFLARE_SCREEN_SCALE");
                kv("xScaleMode", sclX.Mode); kv("yScaleMode", sclY.Mode);
                kv("xScaleSeedIndex", sclXSlot.ToString()); kv("yScaleSeedIndex", sclYSlot.ToString());
                kv("xScaleVariance", Kf(sclX.Variance)); kv("yScaleVariance", Kf(sclY.Variance));
                kv("scaleIsMirrored", e.Int(0x154) != 0 ? "1" : "0");
                string ratio = Pick(KlfRatios, e.Int(0x150), "FX_LENSFLARE_RATIO_OFF");
                kv("scaleRatio", ratio); kv("previousScaleRatio", ratio);
                kv("minXScale", Kf(sclX.Min)); kv("maxXScale", Kf(sclX.Max)); kv("minYScale", Kf(sclY.Min)); kv("maxYScale", Kf(sclY.Max));
                kv("previousMaxXScale", Kf(sclX.Max)); kv("previousMinYScale", Kf(sclY.Min)); kv("previousMaxYScale", Kf(sclY.Max));
                kv("previousYScaleMode", sclY.Mode); kv("previousYScaleSeedIndex", sclYSlot.ToString()); kv("previousYScaleVariance", Kf(sclY.Variance));
                KlfGradient(kv, "scale", e, 0x158, "FX_LENSFLARE_GRADIENT_SOURCE_TO_SCREEN");

                int facing = e.Int(0x148) >> 3;
                kv("rotationFacing", Pick(KlfFacings, facing, "FX_LENSFLARE_FACING_NONE"));
                kv("rotationMode", rot.Mode); kv("rotationSeedIndex", rotSlot.ToString()); kv("rotationVariance", Kf(rot.Variance));
                kv("minAngle", Kf(rot.Min)); kv("maxAngle", Kf(rot.Max));
                kv("FOVMultiplier", "1");
                kv("previousMaxAngle", Kf(rot.Max));
                kv("invisible", "0");
                kv("exportable", "1");
                line(2, "}");
            }
            line(1, "]");
            line(1, "offscreenBufferSize 0");
            line(1, "checksum 0");
            line(1, "exportable 1");
            line(1, "invisible 0");
            sb.Append("}\r\n");
            return sb.ToString();
        }

        // What a .klf can't carry over (it has no comment syntax, so these go in the raw export)
        List<string> KlfNotes(Block r)
        {
            var notes = new List<string>();
            int count = Math.Min((int)r.UShort(0xC0), 64);
            long ep = r.Ptr(0x28);
            for (int i = 0; i < count && ep != 0; i++)
            {
                var e = Read(ep + (long)i * KlfElemSize, KlfElemSize);
                if (!SameAxis(e, 0xA0, 0xD4, 0x34)) notes.Add("elem" + i + ": BO4 has a separate y offset gradient - BO3 uses the x one");
                if (!SameAxis(e, 0x158, 0x18C, 0x34)) notes.Add("elem" + i + ": BO4 has a separate y scale gradient - BO3 uses the x one");
                if (e.Int(0x10) != 0 || e.Int(0x14) != 0) notes.Add("elem" + i + ": BO4 position gradient dropped (BO3 has none)");
            }
            return notes;
        }

        static void KlfAxisFields(Action<string, string> kv, string what, KlfAxis x, KlfAxis y, int xSlot, int ySlot, bool constrained, string constrainedKey)
        {
            kv("x" + what + "Mode", x.Mode); kv("y" + what + "Mode", y.Mode);
            kv("x" + what + "SeedIndex", xSlot.ToString()); kv("y" + what + "SeedIndex", ySlot.ToString());
            kv(constrainedKey, constrained ? "1" : "0");
            kv("x" + what + "Variance", Kf(x.Variance)); kv("y" + what + "Variance", Kf(y.Variance));
            kv("minX" + what, Kf(x.Min)); kv("maxX" + what, Kf(x.Max)); kv("minY" + what, Kf(y.Min)); kv("maxY" + what, Kf(y.Max));
            kv("previousMaxX" + what, Kf(x.Max)); kv("previousMinY" + what, Kf(y.Min)); kv("previousMaxY" + what, Kf(y.Max));
            kv("previousY" + what + "Mode", y.Mode); kv("previousY" + what + "SeedIndex", ySlot.ToString()); kv("previousY" + what + "Variance", Kf(y.Variance));
        }

        // One compiled gradient desc -> gradient1 / gradient2 / mix mode keys
        static void KlfGradient(Action<string, string> kv, string what, Block e, int o, string defaultMode)
        {
            for (int g = 0; g < 2; g++)
            {
                int mode = e.Int(o + g * 4);
                string p = what + "Gradient" + (g + 1);
                kv(p + "Type", mode == 0 ? "FX_LENSFLARE_NO_GRADIENT" : "FX_LENSFLARE_PROCEDURAL_GRADIENT");
                kv(p + "Mode", mode == 0 ? defaultMode : Pick(KlfGradientModes, mode & 7, defaultMode));
                kv(p + "CenterValue", Kf(e.Float(o + 0x1C + g * 4)));
                kv(p + "CenterPos", Kf(e.Float(o + 0x0C + g * 4)));
                kv(p + "Power", Kf(e.Float(o + 0x2C + g * 4)));
                kv(p + "EdgeValue", Kf(e.Float(o + 0x24 + g * 4)));
                kv(p + "EdgePos", Kf(e.Float(o + 0x14 + g * 4)));
                kv(p + "TextureName", "\"$white\"");
            }
            kv(what + "GradientMixMode", Pick(KlfMixModes, e.Int(o + 8) & 3, "FX_LENSFLARE_GRADIENT_MULTIPLY"));
        }

        JObj RawKlf(long header)
        {
            var r = Read(header, KlfSize);
            var o = new JObj();
            o.Add("name", CString(r.Ptr(0x00)));
            o.Add("type", r.Int(0xD0));
            o.Add("grime", KlfImageName(r.Ptr(0xC8)) ?? "");
            int count = Math.Min((int)r.UShort(0xC0), 64);
            long ep = r.Ptr(0x28);
            var elems = new List<object>();
            for (int i = 0; i < count && ep != 0; i++)
            {
                var e = Read(ep + (long)i * KlfElemSize, KlfElemSize);
                var j = new JObj();
                j.Add("texture", KlfImageName(e.Ptr(0x2C8)) ?? "");
                var words = new List<object>();
                for (int k = 0; k < 0x288; k += 4)
                {
                    if (e.UInt(k) == 0) continue;
                    var w = new JObj(); w.Add("offset", "0x" + k.ToString("x")); w.Add("float", e.Float(k)); w.Add("int", e.Int(k)); words.Add(w);
                }
                j.Add("words", words);
                j.Add("colorIntensity", e.Float(0x2D0)); j.Add("grimeIntensity", e.Float(0x2D4));
                elems.Add(j);
            }
            o.Add("elems", elems);
            o.Add("notBo3", KlfNotes(r));
            return o;
        }
    }
}
