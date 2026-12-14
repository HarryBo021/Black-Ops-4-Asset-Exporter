using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // The material side of an effect export: which materials BO3 already ships, the finishing pass that needs the
    // exported pixels (HDR colour maps) and merging everything into one GDT.
    public sealed partial class Bo4AssetExporter
    {
        public const string FxMaterialGdtName = "t8_gfx.gdt";

        static Dictionary<string, string> bo3StockEffectMaterials;
        static readonly Dictionary<string, double> bo3StockEffectScales = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        /// <summary>BO3's own brightness (scaleRGB) of a stock emissive effect material, or NaN.</summary>
        public static double Bo3StockEffectScale(string name)
        {
            double v;
            return Bo3StockEffectMaterialType(name) != null && bo3StockEffectScales.TryGetValue(name, out v) ? v : double.NaN;
        }

        /// <summary>materialType of a BO3 stock effect material (dictionaries\bo3_stock_effect_materials.txt), or null.</summary>
        public static string Bo3StockEffectMaterialType(string name)
        {
            if (bo3StockEffectMaterials == null)
            {
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_stock_effect_materials.txt");
                    if (File.Exists(path))
                        foreach (var line in File.ReadLines(path))
                        {
                            if (line.StartsWith("//")) continue;
                            var p = line.Split('\t');
                            if (p.Length >= 2) d[p[0]] = p[1];
                            double v;
                            if (p.Length >= 3 && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) bo3StockEffectScales[p[0]] = v;
                        }
                }
                catch (IOException) { }
                bo3StockEffectMaterials = d;
            }
            string t;
            return bo3StockEffectMaterials.TryGetValue(name, out t) ? t : null;
        }

        /// <summary>
        /// Finishing pass over exported effect materials once their textures exist:
        /// HDR (BC6H) colour maps - the emissive mask goes into the colour's alpha and scaleRGB becomes the material's
        /// value (BO4's, or adjusted for BO3's bloom - RealEffectBrightness) x white point. Other materials keep
        /// BO4's mask as it is.
        /// </summary>
        static readonly Dictionary<string, double> MergedColours = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); // keyed by path: each export has its own scratch folder

        public static string FinishEffectMaterials(string gdt, string textureDir, IDictionary<string, double> peaks, List<string> notes)
        {
            var inv = CultureInfo.InvariantCulture;
            return Regex.Replace(gdt, "(?s)(\\t\"([^\"]+)\" \\( \"material\\.gdf\" \\)\\s*\\{)(.*?)(\\r?\\n\\t\\})", m =>
            {
                string name = m.Groups[2].Value, body = m.Groups[3].Value;
                if (!Regex.IsMatch(body, "\"materialType\" \"effect[^\"]*emissive")) return m.Value;
                string col = Regex.Match(body, "\"colorMap\" \"([^\"]+)\"").Groups[1].Value;
                string mask = Regex.Match(body, "\"alphaRevealMap\" \"([^\"]+)\"").Groups[1].Value;
                string colPath = Path.Combine(textureDir, col + ".png"), maskPath = Path.Combine(textureDir, mask + ".png");
                double peak;
                try
                {
                    if (col.Length > 0 && peaks != null && peaks.TryGetValue(col + ".png", out peak) && File.Exists(colPath))
                    {
                        // BO4's HDR effect shader (techset 216bd2eb7ba0de5c) uses the mask only as alpha (coverage) - the glow is
                        // the HDR texture itself, unmasked. BO3's emissive blend multiplies the glow by the colour's alpha and by
                        // its emissive mask, so: colour / mask (alpha x that = the HDR texture again), mask as alpha, white mask.
                        double unpremul = 1;
                        if (mask.Length > 0 && !mask.StartsWith("$") && File.Exists(maskPath))
                        {
                            // materials sharing this colour and mask get the same result: the merge changes the colour file, so it runs once
                            string merge = colPath + "|" + maskPath;
                            lock (MergedColours)
                                if (!MergedColours.TryGetValue(merge, out unpremul))
                                    MergedColours[merge] = unpremul = MergeMaskUnpremultiplied(colPath, maskPath);
                            body = Regex.Replace(body, "\"alphaRevealMap\" \"[^\"]*\"", "\"alphaRevealMap\" \"$$white_reveal\"");
                        }
                        double scale;
                        if (!double.TryParse(Regex.Match(body, "\"scaleRGB\" \"([^\"]+)\"").Groups[1].Value, NumberStyles.Float, inv, out scale) || scale <= 0) scale = 1;
                        double s = scale * peak * unpremul, bo4;
                        // adjusted for BO3's bloom: the limit goes on the brightest pixel, so after the white point
                        if (!RealEffectBrightness && (effectValue.TryGetValue(name, out bo4) || (name.StartsWith("gfx8_hash_") && effectValue.TryGetValue(name.Substring(5), out bo4)) || (name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase) && effectValue.TryGetValue(name.Substring(0, name.Length - 3), out bo4))))
                            s = Bo4BloomLimit(bo4 * peak * unpremul);
                        s = Math.Round(s, 4);
                        body = Regex.Replace(body, "\"scaleRGB\" \"[^\"]*\"", "\"scaleRGB\" \"" + s.ToString(inv) + "\"");
                        notes.Add(name + ": HDR white point " + peak.ToString("0", inv) + " -> scaleRGB " + s.ToString(inv));
                    }
                    // any other mask is BO4's own and stays, however little of the colour image it covers: the old "low score ->
                    // $white_reveal" swap came from small masks decoded from the wrong end (fixed 2026-12-08), and it also hit real ones
                    // (BO3's stock gfx_laser_dust_em has such a mask)
                }
                catch (Exception ex) { notes.Add(name + ": " + ex.Message); }
                return m.Groups[1].Value + body + m.Groups[4].Value;
            });
        }

        static byte[] Pixels(string path, int w, int h)
        {
            using (var src = Image.FromFile(path))
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; g.DrawImage(src, 0, 0, w, h); }
                var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var px = new byte[w * h * 4]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); return px;
            }
        }

        static double SrgbToLinear(double c) { return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        static double LinearToSrgb(double c) { return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055; }

        /// <summary>
        /// HDR colour (sRGB PNG at its white point) divided by the mask in linear space, re-normalised to the 99.5th
        /// percentile of the result, with the mask as alpha. Returns the extra white-point factor for scaleRGB.
        /// </summary>
        public static double MergeMaskUnpremultiplied(string colPath, string maskPath)
        {
            int w, h;
            using (var img = Image.FromFile(colPath)) { w = img.Width; h = img.Height; }
            var c = Pixels(colPath, w, h); var m = Pixels(maskPath, w, h);
            int n = w * h; var lin = new double[n * 3]; var alpha = new byte[n]; var peaks = new List<double>();
            for (int i = 0; i < n; i++)
            {
                byte a = Math.Max(m[i * 4], Math.Max(m[i * 4 + 1], m[i * 4 + 2]));
                alpha[i] = a;
                double div = Math.Max(a / 255.0, 1 / 255.0), mx = 0;
                for (int k = 0; k < 3; k++) { double v = SrgbToLinear(c[i * 4 + k] / 255.0) / div; lin[i * 3 + k] = v; mx = Math.Max(mx, v); }
                if (a >= 8) peaks.Add(mx); // where the sprite is really visible
            }
            peaks.Sort();
            double white = peaks.Count > 0 ? Math.Max(peaks[Math.Min(peaks.Count - 1, (int)(peaks.Count * 0.995))], 1e-6) : 1;
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < 3; k++) c[i * 4 + k] = (byte)Math.Round(255 * LinearToSrgb(Math.Min(1, lin[i * 3 + k] / white)));
                c[i * 4 + 3] = alpha[i];
            }
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(c, 0, d.Scan0, c.Length); b.UnlockBits(d);
                b.Save(colPath, ImageFormat.Png);
            }
            return white;
        }

        /// <summary>
        /// A copy of a colour map with BO4's soft-light tint baked in (see ApplySoftLightTints): per texel, in linear space,
        /// lerp(c, tint^2 * (1 - 2c) + 2c * tint, alpha); alpha kept. The PNG is sRGB (BGRA in memory).
        /// </summary>
        public static void BakeSoftLightTint(string srcPath, string dstPath, float r, float g, float b)
        {
            int w, h;
            using (var img = Image.FromFile(srcPath)) { w = img.Width; h = img.Height; }
            var c = Pixels(srcPath, w, h);
            var lut = new double[256];
            for (int i = 0; i < 256; i++) lut[i] = SrgbToLinear(i / 255.0);
            var tint = new double[] { b, g, r }; // BGRA order
            for (int i = 0; i < c.Length; i += 4)
            {
                double a = c[i + 3] / 255.0;
                for (int k = 0; k < 3; k++)
                {
                    double x = lut[c[i + k]], t = tint[k];
                    double soft = t * t * (1 - 2 * x) + 2 * x * t;
                    double v = x + (soft - x) * a;
                    c[i + k] = (byte)Math.Round(255 * LinearToSrgb(Math.Min(1, Math.Max(0, v))));
                }
            }
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(c, 0, d.Scan0, c.Length); bmp.UnlockBits(d);
                bmp.Save(dstPath, ImageFormat.Png);
            }
        }

        static void MergeMaskIntoAlpha(string colPath, string maskPath)
        {
            int w, h;
            using (var img = Image.FromFile(colPath)) { w = img.Width; h = img.Height; }
            var c = Pixels(colPath, w, h); var m = Pixels(maskPath, w, h);
            for (int i = 0; i < c.Length; i += 4) c[i + 3] = Math.Max(m[i], Math.Max(m[i + 1], m[i + 2]));
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(c, 0, d.Scan0, c.Length); b.UnlockBits(d);
                b.Save(colPath, ImageFormat.Png);
            }
        }

        // a GDT entry: "name" ( "type.gdf" ) { ... } or a derived one, "name" [ "parent" ] { ... }
        static readonly Regex GdtEntryRx = new Regex("(?s)\\t\"([^\"]+)\" ([\\(\\[]) \"([^\"]+?)(?:\\.gdf)?\" [\\)\\]]\\s*\\{.*?\\r?\\n\\t\\}");
        static readonly Regex GdtEntryHeadRx = new Regex("\\t\"([^\"]+)\" ([\\(\\[]) \"([^\"]+?)(?:\\.gdf)?\" [\\)\\]]");

        // an entry's gdf (null for a derived entry: it's its parent's type, so it matches that name of any type)
        static string EntryGdf(Match m) { return m.Groups[2].Value == "(" ? m.Groups[3].Value.ToLowerInvariant() : null; }

        static bool SameGdtAsset(string name, string gdf, string name2, string gdf2)
        {
            return string.Equals(name, name2, StringComparison.OrdinalIgnoreCase) && (gdf == null || gdf2 == null || gdf == gdf2);
        }

        /// <summary>
        /// Writes GDT entries into a GDT file's text (null/empty = new file): an asset it already has is replaced where it
        /// is, the rest are added at the end - exporting an asset again updates it, never duplicates it. Assets another of
        /// the exporter's GDTs already defines (definedElsewhere: "name|gdf" -> file, see GdtAssetFiles) are left out - the
        /// same asset in two GDTs is a "Duplicate asset" error in gdtDB - and listed in skipped ("name (file)").
        /// </summary>
        public static string MergeGdtEntries(string existing, IEnumerable<string> gdtTexts, IDictionary<string, string> definedElsewhere,
            out int added, out int replaced, List<string> skipped = null)
        {
            added = 0; int rep = 0;
            string baseText = string.IsNullOrWhiteSpace(existing) ? "{\r\n}\r\n" : existing;
            var elsewhere = new Dictionary<string, List<Tuple<string, string>>>(StringComparer.OrdinalIgnoreCase); // name -> (gdf, file)
            foreach (var kv in definedElsewhere ?? new Dictionary<string, string>())
            {
                int bar = kv.Key.LastIndexOf('|');
                string n = kv.Key.Substring(0, bar), g = bar + 1 < kv.Key.Length ? kv.Key.Substring(bar + 1) : null;
                List<Tuple<string, string>> l;
                if (!elsewhere.TryGetValue(n, out l)) elsewhere[n] = l = new List<Tuple<string, string>>();
                l.Add(Tuple.Create(g, kv.Value));
            }
            var incoming = new List<Tuple<string, string, string>>(); // name, gdf, entry text (the last one of an asset wins)
            foreach (var t in gdtTexts)
                foreach (Match e in GdtEntryRx.Matches(t))
                {
                    string name = e.Groups[1].Value, gdf = EntryGdf(e);
                    List<Tuple<string, string>> same;
                    var other = elsewhere.TryGetValue(name, out same) ? same.FirstOrDefault(o => o.Item1 == null || gdf == null || o.Item1 == gdf) : null;
                    if (other != null) { if (skipped != null) skipped.Add(name + " (" + other.Item2 + ")"); continue; }
                    incoming.RemoveAll(i => SameGdtAsset(i.Item1, i.Item2, name, gdf));
                    incoming.Add(Tuple.Create(name, gdf, e.Value.Replace("\r\n", "\n").Replace("\n", "\r\n")));
                }
            var written = new bool[incoming.Count];
            string merged = GdtEntryRx.Replace(baseText, m =>
            {
                int i = incoming.FindIndex(e => SameGdtAsset(e.Item1, e.Item2, m.Groups[1].Value, EntryGdf(m)));
                if (i < 0) return m.Value;
                if (written[i]) return ""; // a second copy already in the file goes
                written[i] = true; rep++;
                return incoming[i].Item3;
            });
            merged = Regex.Replace(merged, "(\\r?\\n){3,}", "\r\n\r\n");
            // gdtDB needs a derived entry's parent defined before it: the new ones go in parent-first order
            var pending = Enumerable.Range(0, incoming.Count).Where(i => !written[i]).ToList();
            var placed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            while (pending.Count > 0)
            {
                int pick = -1;
                foreach (int i in pending)
                {
                    var pm = Regex.Match(incoming[i].Item3, "^\\t\"[^\"]+\" \\[ \"([^\"]+)\" \\]");
                    if (!pm.Success || placed.Contains(pm.Groups[1].Value) || !pending.Any(j => string.Equals(incoming[j].Item1, pm.Groups[1].Value, StringComparison.OrdinalIgnoreCase))) { pick = i; break; }
                }
                if (pick < 0) pick = pending[0]; // a parent loop: keep the export's order
                sb.Append(incoming[pick].Item3).Append("\r\n"); added++;
                placed.Add(incoming[pick].Item1); pending.Remove(pick);
            }
            replaced = rep;
            int end = merged.LastIndexOf('}');
            return ParentsFirst(merged.Substring(0, end).TrimEnd() + "\r\n" + sb + "}\r\n");
        }

        /// <summary>
        /// gdtDB needs a derived entry's parent defined ABOVE it in the file ("Parent Entity 'x' does not exist in GDT"
        /// otherwise). Entries replaced in place keep their old position, so an earlier export can leave a child above its
        /// parent (2026-11-18: ray_gun_mk2v_upgraded_zm [ ray_gun_mk2v_zm ] above ray_gun_mk2v_zm, which itself derives from
        /// ray_gun_mk2_zm). This moves only such children: each goes right after the last entry it needs; everything else
        /// keeps its order. A file already in order is returned unchanged.
        /// </summary>
        public static string ParentsFirst(string text)
        {
            var ms = GdtEntryRx.Matches(text).Cast<Match>().ToList();
            if (ms.Count < 2) return text;
            var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ms.Count; i++) if (!index.ContainsKey(ms[i].Groups[1].Value)) index[ms[i].Groups[1].Value] = i;
            Func<int, string> parentOf = i => ms[i].Groups[2].Value == "[" ? ms[i].Groups[3].Value : null;
            bool ok = true;
            for (int i = 0; i < ms.Count && ok; i++) { string p = parentOf(i); int pi; if (p != null && index.TryGetValue(p, out pi) && pi > i) ok = false; }
            if (ok) return text;
            var pending = Enumerable.Range(0, ms.Count).ToList();
            var placed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var order = new List<int>();
            while (pending.Count > 0)
            {
                int pick = -1;
                foreach (int i in pending)
                {
                    string p = parentOf(i);
                    if (p == null || placed.Contains(p) || !pending.Any(j => string.Equals(ms[j].Groups[1].Value, p, StringComparison.OrdinalIgnoreCase))) { pick = i; break; }
                }
                if (pick < 0) pick = pending[0]; // a parent loop: keep the file's order
                order.Add(pick); placed.Add(ms[pick].Groups[1].Value); pending.Remove(pick);
            }
            var sb = new StringBuilder(text.Substring(0, ms[0].Index));
            for (int k = 0; k < order.Count; k++) sb.Append(ms[order[k]].Value).Append("\r\n");
            int tail = ms[ms.Count - 1].Index + ms[ms.Count - 1].Length;
            sb.Append(text.Substring(tail).TrimStart('\r', '\n'));
            return sb.ToString();
        }

        /// <summary>
        /// Before entries are written into a GDT box GDT (a gun's own GDT): the same assets in the exporter's other GDTs - the
        /// plain per-type bo4_*.gdt (where a weapon export puts what other guns use too) and earlier GDT box GDTs (the box was
        /// renamed) - are taken out, so the export claims them instead of skipping them as "already in another GDT". Never
        /// the other way: a per-type write doesn't touch a GDT box GDT. Returns the removed entries (their files are the
        /// caller's to move).
        /// </summary>
        public static List<string> ClaimFromPerTypeGdts(string sourceDataDir, string targetFile, IEnumerable<string> gdtTexts)
        {
            var moved = new List<string>();
            if (!Directory.Exists(sourceDataDir)) return moved;
            var wanted = gdtTexts.SelectMany(t => GdtEntryHeadRx.Matches(t).Cast<Match>()).Select(m => Tuple.Create(m.Groups[1].Value, EntryGdf(m))).ToList();
            // a per-type GDT claims only the types that always live there (rumbles, tracers...: SharedGdtGdfs) - from the gun
            // GDTs earlier exports put them in (2026-11-02)
            // t8_gfx.gdt claims all it gets (effect materials and their textures always live there - an earlier export may have
            // put a lens flare's texture in a gun's GDT)
            if (!CustomGdtNames.Contains(targetFile ?? "") && !string.Equals(targetFile, FxMaterialGdtName, StringComparison.OrdinalIgnoreCase))
                wanted = wanted.Where(w => w.Item2 != null && SharedGdtGdfs.Contains(w.Item2)).ToList();
            if (wanted.Count == 0) return moved;
            var others = ExporterGdtNames();
            others.Remove(targetFile);
            foreach (var f in Directory.GetFiles(sourceDataDir, "*.gdt"))
            {
                if (!others.Contains(Path.GetFileName(f))) continue;
                string text = File.ReadAllText(f);
                bool changed = false;
                string left = GdtEntryRx.Replace(text, m =>
                {
                    if (!wanted.Any(w => SameGdtAsset(w.Item1, w.Item2, m.Groups[1].Value, EntryGdf(m)))) return m.Value;
                    moved.Add(m.Value); changed = true; return "";
                });
                if (!changed) continue;
                // a shared model's own GDT with nothing left (its model moved into the GDT of the gun it's named for) goes
                if (ModelGdtNames.Contains(Path.GetFileName(f)) && GdtEntryNames(left).Count == 0)
                {
                    File.Delete(f);
                    lock (ClaimedFrom) ClaimedFrom.Add(Path.GetFileName(f) + " (now empty, deleted - delete your copy too)");
                    continue;
                }
                File.WriteAllText(f, Regex.Replace(left, "(\\r?\\n){3,}", "\r\n\r\n")); lock (ClaimedFrom) ClaimedFrom.Add(Path.GetFileName(f));
            }
            return moved;
        }

        /// <summary>The other GDTs claiming took entries out of during an export (the caller lists them: copies of the old ones
        /// left in the mod tools would define those assets twice). Cleared by the caller.</summary>
        public static readonly HashSet<string> ClaimedFrom = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// After an export: entries of the plain per-type GDTs (bo4_*.gdt - the shared fallback) that another GDT in the same
        /// source_data also defines - one of the exporter's GDT box GDTs, or any GDT dropped in there (a hand port) - are
        /// removed from the per-type GDT, so gdtDB never sees the asset twice. Only per-type GDTs lose entries. Returns the
        /// removed entries (their files are the caller's to clean up) and the texts of every GDT left (what still uses files).
        /// </summary>
        public static List<string> PrunePerTypeDuplicates(string sourceDataDir, out List<string> remaining)
        {
            var removed = new List<string>();
            remaining = new List<string>();
            if (!Directory.Exists(sourceDataDir)) return removed;
            var perType = ExporterGdtNames();
            perType.ExceptWith(CustomGdtNames);
            var files = Directory.GetFiles(sourceDataDir, "*.gdt").ToList();
            var texts = files.ToDictionary(f => f, f => { try { return File.ReadAllText(f); } catch (IOException) { return ""; } });
            // name -> gdfs defined by the GDTs that aren't per-type
            var elsewhere = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files.Where(f => !perType.Contains(Path.GetFileName(f))))
                foreach (Match m in GdtEntryHeadRx.Matches(texts[f]))
                {
                    List<string> l;
                    if (!elsewhere.TryGetValue(m.Groups[1].Value, out l)) elsewhere[m.Groups[1].Value] = l = new List<string>();
                    l.Add(EntryGdf(m));
                }
            foreach (var f in files.Where(f => perType.Contains(Path.GetFileName(f))))
            {
                bool changed = false;
                string left = GdtEntryRx.Replace(texts[f], m =>
                {
                    List<string> gdfs; string gdf = EntryGdf(m);
                    if (!elsewhere.TryGetValue(m.Groups[1].Value, out gdfs) || !gdfs.Any(g => g == null || gdf == null || g == gdf)) return m.Value;
                    removed.Add(m.Value); changed = true; return "";
                });
                if (changed) { left = Regex.Replace(left, "(\\r?\\n){3,}", "\r\n\r\n"); File.WriteAllText(f, left); texts[f] = left; }
            }
            remaining.AddRange(texts.Values);
            return removed;
        }

        /// <summary>A GDT text without the entries drop(name, gdf) says to leave out (gdf null for a derived entry).</summary>
        public static string WithoutGdtEntries(string gdtText, Func<string, string, bool> drop, List<string> dropped = null)
        {
            return GdtEntryRx.Replace(gdtText ?? "", m =>
            {
                if (!drop(m.Groups[1].Value, EntryGdf(m))) return m.Value;
                if (dropped != null) dropped.Add(m.Groups[1].Value);
                return "";
            });
        }

        static readonly Dictionary<string, Tuple<DateTime, long, List<string>>> modToolsGdtCache = new Dictionary<string, Tuple<DateTime, long, List<string>>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The asset names the mod tools' non-stock GDTs define (Black Ops III\source_data and model_export, where gdtDB looks):
        /// the user's own and community ports. BO3's stock GDTs are skipped - the stock index covers them - and so are the
        /// exporter's own (bo4_*.gdt, GDT box / model GDTs copied over from the export folder: re-exporting replaces those).
        /// Read only; cached per file by date + size.
        /// </summary>
        public static HashSet<string> ModToolsGdtNames(string bo3Dir)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(bo3Dir) || !Directory.Exists(Path.Combine(bo3Dir, "source_data"))) return names;
            var files = new List<string>(Directory.GetFiles(Path.Combine(bo3Dir, "source_data"), "*.gdt", SearchOption.TopDirectoryOnly));
            if (Directory.Exists(Path.Combine(bo3Dir, "model_export")))
                try { files.AddRange(Directory.GetFiles(Path.Combine(bo3Dir, "model_export"), "*.gdt", SearchOption.AllDirectories)); } catch (Exception) { }
            var own = ExporterGdtNames();
            foreach (var f in files)
            {
                string rel = f.Substring(bo3Dir.TrimEnd('\\').Length + 1);
                if (IsBo3StockGdtFile(rel) || own.Contains(Path.GetFileName(f))) continue;
                try
                {
                    var fi = new FileInfo(f);
                    Tuple<DateTime, long, List<string>> c;
                    lock (modToolsGdtCache)
                        if (!modToolsGdtCache.TryGetValue(f, out c) || c.Item1 != fi.LastWriteTimeUtc || c.Item2 != fi.Length)
                            modToolsGdtCache[f] = c = Tuple.Create(fi.LastWriteTimeUtc, fi.Length, GdtEntryHeadRx.Matches(File.ReadAllText(f)).Cast<Match>().Select(m => m.Groups[1].Value).ToList());
                    names.UnionWith(c.Item3);
                }
                catch (IOException) { }
            }
            return names;
        }

        /// <summary>The entries of a GDT text for the same assets as the incoming entries (what a merge will replace).</summary>
        public static List<string> GdtEntriesFor(string gdtText, IEnumerable<string> incomingTexts)
        {
            var wanted = incomingTexts.SelectMany(t => GdtEntryHeadRx.Matches(t).Cast<Match>()).Select(m => Tuple.Create(m.Groups[1].Value, EntryGdf(m))).ToList();
            return GdtEntryRx.Matches(gdtText ?? "").Cast<Match>().Where(m => wanted.Any(w => SameGdtAsset(w.Item1, w.Item2, m.Groups[1].Value, EntryGdf(m)))).Select(m => m.Value).ToList();
        }

        /// <summary>The exporter's own combined GDTs (t8_materials.gdt, t8_images.gdt...).</summary>
        public static HashSet<string> ExporterGdtNames()
        {
            var s = new HashSet<string>(Enum.GetValues(typeof(Bo4AssetType)).Cast<Bo4AssetType>().Select(t => Bo4Asset.CombinedGdtFor(t)), StringComparer.OrdinalIgnoreCase);
            s.Add(Bo4Asset.CombinedGdtFor(Bo4AssetType.ScriptBundle, aiFx: true));
            s.Add(Bo4Asset.CombinedGdtFor(Bo4AssetType.ScriptBundle, destructible: true));
            s.Add(ImageGdtName); s.Add(FxMaterialGdtName); s.Add(AnimatedModelGdtName);
            s.UnionWith(CustomGdtNames);
            s.UnionWith(ModelGdtNames);
            s.UnionWith(LegacyGdtNames().Keys);
            return s;
        }

        /// <summary>The names the exporter's per-type GDTs had before 2026-10-31 (bo4_ prefix; t8_ is the engine's name) -> the
        /// current one: still the exporter's own, and moved over in an export folder (MigrateLegacyGdts).</summary>
        public static Dictionary<string, string> LegacyGdtNames()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in Enum.GetValues(typeof(Bo4AssetType)).Cast<Bo4AssetType>().Select(t => Bo4Asset.CombinedGdtFor(t))
                .Concat(new[] { Bo4Asset.CombinedGdtFor(Bo4AssetType.ScriptBundle, aiFx: true), Bo4Asset.CombinedGdtFor(Bo4AssetType.ScriptBundle, destructible: true), ImageGdtName, WeaponIconGdtName, FlareImageGdtName }))
                if (t != null && t.StartsWith("t8_")) d["bo4_" + t.Substring(3)] = t;
            d["bo4_fx_materials.gdt"] = FxMaterialGdtName;
            return d;
        }

        /// <summary>
        /// An export folder's source_data from before the t8_ names: each bo4_*.gdt becomes its t8_ name - renamed, or (both
        /// there) its entries the t8_ one doesn't have are added to it and the old file goes. Only the export folder; returns
        /// what was moved.
        /// </summary>
        public static List<string> MigrateLegacyGdts(string sourceDataDir)
        {
            var done = new List<string>();
            if (!Directory.Exists(sourceDataDir)) return done;
            foreach (var kv in LegacyGdtNames())
            {
                string oldPath = Path.Combine(sourceDataDir, kv.Key), newPath = Path.Combine(sourceDataDir, kv.Value);
                if (!File.Exists(oldPath)) continue;
                try
                {
                    if (!File.Exists(newPath)) File.Move(oldPath, newPath);
                    else
                    {
                        string have = File.ReadAllText(newPath);
                        var names = new HashSet<string>(GdtEntryNames(have), StringComparer.OrdinalIgnoreCase);
                        var missing = GdtEntryRx.Matches(File.ReadAllText(oldPath)).Cast<Match>().Where(m => !names.Contains(m.Groups[1].Value)).Select(m => m.Value).ToList();
                        int added, replaced;
                        if (missing.Count > 0) File.WriteAllText(newPath, MergeGdtEntries(have, missing, null, out added, out replaced));
                        File.Delete(oldPath);
                    }
                    done.Add(kv.Key + " -> " + kv.Value);
                }
                catch (IOException) { }
            }
            return done;
        }

        /// <summary>Where animated models (the Animations tab's skeletons) go when the GDT box is empty.</summary>
        public const string AnimatedModelGdtName = "animated_models.gdt";

        /// <summary>A shared model's own GDT (its view + world entries and the materials / images only they bring), named as its
        /// folder: attach_t8_optic_acog.gdt. Written by weapon exports; the exporter's own too (claimed from, pruned).</summary>
        public static readonly HashSet<string> ModelGdtNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The GDTs the GDT box has exported into (they're the exporter's own too).</summary>
        public static readonly HashSet<string> CustomGdtNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>"name|gdf" (derived entries: "name|") -> file name, for every asset in the exporter's own combined GDTs
        /// except one (the GDT being merged into) - the mod tools' / your own GDTs aren't looked at.</summary>
        public static Dictionary<string, string> GdtAssetFiles(string sourceDataDir, string exceptFile)
        {
            var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(sourceDataDir)) return keys;
            var own = ExporterGdtNames();
            foreach (var f in Directory.GetFiles(sourceDataDir, "*.gdt"))
            {
                if (!own.Contains(Path.GetFileName(f)) || string.Equals(Path.GetFileName(f), exceptFile, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    foreach (Match m in GdtEntryHeadRx.Matches(File.ReadAllText(f)))
                    {
                        string key = m.Groups[1].Value + "|" + EntryGdf(m);
                        if (!keys.ContainsKey(key)) keys[key] = Path.GetFileName(f);
                    }
                }
                catch (IOException) { }
            }
            return keys;
        }

        /// <summary>The asset names a GDT text defines.</summary>
        public static List<string> GdtEntryNames(string gdt)
        {
            return GdtEntryHeadRx.Matches(gdt ?? "").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        }

        /// <summary>A material's GDT text renamed for an effect (unresolved hash_ names get the gfx8_ prefix the .efx uses).</summary>
        public static string RenameEffectMaterial(string gdt, string bo4Name)
        {
            string base0 = Bo4Asset.MaterialBaseName(bo4Name), bo3 = EfxMaterialName(bo4Name);
            return base0 == bo3 ? gdt : gdt.Replace("\"" + base0 + "\" ( \"material.gdf\" )", "\"" + bo3 + "\" ( \"material.gdf\" )");
        }
    }
}
