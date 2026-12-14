using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- assets weapons reference: tracers (pool 53), lasers (98), flame tables (87), rumbles (65), impact FX / sound tables
    // (36 / 37), tag FX (34), shared weapon sounds (26), xcams (84) -> BO3 GDT entries (+ .rmb / .xcam_export files).
    //
    // Each is the debug ELF's struct (scratchpad bo4_support_structs*.txt) with the name an XHash (0x10) at the front, so
    // offsets move by +8 after it; checked field by field against BO3's HydraX dumps of the assets both games share
    // (defaulttracer, assaultrifle_uw, default_flame_thirdperson = BO3 exactly, bullet_small_enter, ...) and, for rumbles and
    // xcams, against the mod tools' own source files (source_data rumble entries, xanim_export *.XCAM_EXPORT). BO3 key names
    // and units follow the stock files, not HydraX (stock rumbles: seconds, highRumbleFile / pulseBoneTag).
    //
    // Naming (user: "only make a t8 variant, if its actually different"): BO3 has no asset of that name -> the BO4 name; the
    // same values as BO3's stock one (dictionaries\bo3_stock_weapon_support.gdt; rumble graphs / xcam animation compared with
    // BO3's files) -> nothing written, weapons reference BO3's; different -> <name>_t8, as a second GDT entry of the same name
    // would clash with BO3's. Weapons and attachment uniques reference whichever name that gives (SupportRef).
    public sealed partial class Bo4AssetExporter
    {
        const int TracerSize = 0xd8, LaserSize = 0x78, FlameTableSize = 0x240, RumbleSize = 0x48, ImpactFxTableSize = 0x20,
                  ImpactSoundsTableSize = 0x38, TagFxSize = 0x20, SharedWeaponSoundsSize = 0x228, XCamSize = 0xc0, EntitySoundImpactsSize = 0x4a0,
                  EntityFxImpactsSize = 0x250, BulletPenetrationSize = 0x1f0, LocDmgTableSize = 0x68, AimTableSize = 0x330, ShellshockSize = 0xc0,
                  ZBarrierSize = 0x540, PlayerSoundsTableSize = 0xbc0, PlayerFxTableSize = 0xa8, XModelAliasSize = 0x1a0, CharacterSize = 0x280, AiTypeSize = 0xf00, VehicleSize = 0x1a40, VehicleFxDefSize = 0x3e0, VehicleSoundDefSize = 0x1020;

        /// <summary>A built weapon-support asset before it's written: its GDT keys, plus the .rmb graphs / .xcam_export it brings.
        /// Resolve() then names it against BO3's stock asset of the same name.</summary>
        sealed class SupportBuild
        {
            public SupportBuild(string name, string gdf, string kind, Dictionary<string, string> set, List<string> notes) { Name = name; Gdf = gdf; Kind = kind; Set = set; Notes = notes; }
            public readonly string Name, Gdf, Kind;               // BO4 name, BO3 GDF, label for the header comment
            public readonly Dictionary<string, string> Set;
            public readonly List<string> Notes;
            public readonly List<RumbleGraphFile> Graphs = new List<RumbleGraphFile>();
            public string XCamText;                               // xcam: the .xcam_export
            public string Entry;                                  // the BO3 entry name (Resolve)
            public bool Stock;                                    // the same as an asset BO3 / the export folder has: nothing written
            public string SameAs;                                 // where that one is (stock GDT, BO3's fast files, installed GDT)
            public string Why = "";                               // why it's name_t8 (first difference)
            public string Conflict;                               // name_t8 taken by a different entry: not written
            public string[] Bo3Keeps = new string[0];             // keys BO4 has no value for: BO3's same-name asset's, if any
        }

        sealed class RumbleGraphFile { public string Key, File, Text; public bool Write; }

        readonly Dictionary<long, SupportBuild> supportBuilds = new Dictionary<long, SupportBuild>();
        string supportBuildsRoot;

        SupportBuild BuildSupport(Bo4AssetType type, long header)
        {
            switch (type)
            {
                case Bo4AssetType.Tracer: return BuildTracer(header);
                case Bo4AssetType.Laser: return BuildLaser(header);
                case Bo4AssetType.FlameTable: return BuildFlameTable(header);
                case Bo4AssetType.Rumble: return BuildRumble(header);
                case Bo4AssetType.ImpactFxTable: return BuildImpactFxTable(header);
                case Bo4AssetType.ImpactSoundsTable: return BuildImpactSoundsTable(header);
                case Bo4AssetType.EntitySoundImpacts: return BuildEntitySoundImpacts(header);
                case Bo4AssetType.EntityFxImpacts: return BuildEntityFxImpacts(header);
                case Bo4AssetType.BulletPenetration: return BuildBulletPenetration(header);
                case Bo4AssetType.LocDmgTable: return BuildLocDmgTable(header);
                case Bo4AssetType.AimTable: return BuildAimTable(header);
                case Bo4AssetType.Shellshock: return BuildShellshock(header);
                case Bo4AssetType.ZBarrier: return BuildZBarrier(header);
                case Bo4AssetType.PlayerSoundsTable: return BuildPlayerSoundsTable(header);
                case Bo4AssetType.PlayerFxTable: return BuildPlayerFxTable(header);
                case Bo4AssetType.XModelAlias: return BuildXModelAlias(header);
                case Bo4AssetType.Character: return BuildCharacter(header);
                case Bo4AssetType.AiType: return BuildAiType(header);
                case Bo4AssetType.Vehicle: return BuildVehicle(header);
                case Bo4AssetType.VehicleFxDef: return BuildVehicleFxDef(header);
                case Bo4AssetType.VehicleSoundDef: return BuildVehicleSoundDef(header);
                case Bo4AssetType.TagFx: return BuildTagFx(header);
                case Bo4AssetType.SharedWeaponSounds: return BuildSharedWeaponSounds(header);
                case Bo4AssetType.XCam: return BuildXCam(header);
                default: return null;
            }
        }

        // built + resolved once per asset (and export folder - the stock .rmb / .xcam_export / .awi files are read from it)
        SupportBuild ResolvedSupport(Bo4AssetType type, long header)
        {
            // locked: the Weapons tab's borrow scan and anim alias priming run on background threads on this same exporter - two
            // threads in this plain Dictionary can throw, and SupportRef then fell back to the bare BO4 name (shared weapon sounds
            // named entity_pistol_npc while the table was written as entity_pistol_npc_t8 - link errors, 2026-11-10)
            lock (supportBuilds)
            {
                if (supportBuildsRoot != outputRoot) { supportBuilds.Clear(); supportBuildsRoot = outputRoot; }
                SupportBuild sb;
                if (supportBuilds.TryGetValue(header, out sb)) return sb;
                sb = BuildSupport(type, header);
                if (sb != null) Resolve(sb);
                return supportBuilds[header] = sb;
            }
        }

        // the types whose entries are always <name>_t8 (AlwaysT8Gdfs) - a reference to one must say _t8 too
        static readonly HashSet<Bo4AssetType> AlwaysT8Types = new HashSet<Bo4AssetType> { Bo4AssetType.Tracer, Bo4AssetType.ImpactFxTable,
            Bo4AssetType.ImpactSoundsTable, Bo4AssetType.EntitySoundImpacts, Bo4AssetType.EntityFxImpacts };
        /// <summary>Why the last support reference fell back to its BO4 name (shown in the weapon's comment), or null.</summary>
        public string LastSupportRefError;

        /// <summary>The BO3 entry name a tracer / laser / flame table / rumble / impact table / tag FX / shared weapon sounds /
        /// xcam is written (and referenced) as: BO3's own name when it's the same as BO3's stock asset, the BO4 name when BO3
        /// has no asset of that name, else name_t8.</summary>
        public string SupportEntryName(Bo4AssetType type, long header) { var sb = ResolvedSupport(type, header); return sb == null ? "" : sb.Entry; }

        // a weapon / attachment's pointer to one of these -> the entry name it's written as, "" for none
        string SupportRef(Bo4AssetType type, long p)
        {
            if (!Plausible(p)) return "";
            try { var sb = ResolvedSupport(type, p); if (sb != null && sb.Entry.Length > 0) return sb.Entry; }
            catch (Exception ex) { LastSupportRefError = PointedName(p) + ": " + ex.Message; } // not readable as one: its BO4 name below
            string name = PointedName(p);
            // an always-_t8 table is written as <name>_t8 by its own export, so the reference says the same whatever happened here
            if (AlwaysT8Types.Contains(type) && name.Length > 0 && !name.StartsWith("hash_") && !name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) name += "_t8";
            return name;
        }

        /// <summary>A weapon's impact FX table reference: BO3's own table when BO3 has one of the same name (bullet_small_enter_t8
        /// -> bullet_small_enter), else the reference as it is (BO3's 64 surface FX table cap). "Has" = BO3's game files
        /// (dictionaries\bo3_asset_names.txt) or its mod tools. Only bullet_small_enter / _exit have mod-tools GDT entries, but
        /// the rest (bullet_large_*, shotgun_*, grenade_*...) are in BO3's always-loaded common zone (core_common), and the
        /// linker takes those as present without any GDT (t7kb zone check: a rip GDT's copies of them are never used).
        /// User, 2026-11-22: "set to the t7 ones".</summary>
        static string Bo3StockImpactFxTable(string entry)
        {
            if (string.IsNullOrEmpty(entry) || !entry.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) return entry ?? "";
            string plain = entry.Substring(0, entry.Length - 3);
            return IsBo3StockEntry("impactsfxtable", plain) || Bo3AssetNameSet.Contains("impactsfxtable\t" + plain) ? plain : entry;
        }

        string SupportMaterial(long p) { if (!Plausible(p)) return ""; string m = FxVisualName(p); return string.IsNullOrEmpty(m) ? "" : EfxMaterialName(m); }

        static List<KeyValuePair<string, string>> Kv(Dictionary<string, string> set)
        {
            return set.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => new KeyValuePair<string, string>(k.Key, k.Value)).ToList();
        }

        // ---- BO3's stock values (dictionaries\bo3_stock_weapon_support.gdt: the stock GDTs' entries, then BO3's fast-file assets)
        static Dictionary<string, Dictionary<string, string>> bo3StockSupport;
        static Dictionary<string, Dictionary<string, string>> Bo3StockSupport
        {
            get
            {
                if (bo3StockSupport != null) return bo3StockSupport;
                var d = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_stock_weapon_support.gdt");
                    if (File.Exists(path))
                        foreach (Match m in Regex.Matches(File.ReadAllText(path), "(?ms)^\\s*\"([^\"]+)\"\\s*\\(\\s*\"(\\w+)\\.gdf\"\\s*\\)\\s*\\{(.*?)^\\s*\\}"))
                        {
                            var keys = new Dictionary<string, string>(StringComparer.Ordinal);
                            foreach (Match k in Regex.Matches(m.Groups[3].Value, "\"([^\"]+)\"\\s+\"([^\"]*)\"")) keys[k.Groups[1].Value] = k.Groups[2].Value;
                            d[m.Groups[2].Value.ToLowerInvariant() + ":" + m.Groups[1].Value] = keys;
                        }
                }
                catch (Exception) { } // no stock values: everything that shares a stock name gets _t8
                return bo3StockSupport = d;
            }
        }

        static readonly string[] SupportGdfs = { "tracer", "laser", "flametable", "rumble", "impactsfxtable", "impactsoundstable", "entitysoundimpacts", "tagfx", "sharedweaponsounds", "xcam",
                                                 "entityfximpacts", "bullet_penetration", "locdmgtable", "aimtable", "shellshock", "zbarrier", "playersoundstable", "playerfxtable", "xmodelalias", "character", "aitype", "vehicle", "vehiclefxdef", "vehiclesounddef" };
        /// <summary>Always named &lt;name&gt;_t8 and kept in their own t8_ GDT (never a weapon's / the GDT box).</summary>
        public static readonly HashSet<string> AlwaysT8Gdfs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "tracer", "impactsfxtable", "impactsoundstable", "entitysoundimpacts", "entityfximpacts" };
        /// <summary>GDT types a weapon export writes to their own shared t8_ GDT (t8_rumbles.gdt...), never the GDT box / a gun's
        /// GDT: AlwaysT8Gdfs plus rumbles, shared weapon sounds and the surface sound defs / FX tables impact tables use (user,
        /// 2026-11-02). These keep their usual naming - anim notetracks name rumbles (rmbnt#weapon_raise_quick).</summary>
        public static readonly HashSet<string> SharedGdtGdfs = new HashSet<string>(AlwaysT8Gdfs.Concat(new[] { "rumble", "sharedweaponsounds", "surfacesounddef", "surfacefxtable" }), StringComparer.OrdinalIgnoreCase);

        /// <summary>Whether an asset always goes to its own t8_ GDT (SharedGdtGdfs).</summary>
        public static bool InSharedGdt(Bo4Asset a)
        {
            return a.IsWeaponSupport ? SharedGdtGdfs.Contains(a.SupportGdf ?? "") : a.Type == Bo4AssetType.SurfaceSoundDef || a.Type == Bo4AssetType.SurfaceFxTable;
        }

        static readonly Regex GdtHeader =new Regex("(?ms)^\\s*\"([^\"]+)\"\\s*([\\(\\[])\\s*\"([^\"]+?)(\\.gdf)?\"\\s*[\\)\\]]\\s*\\{(.*?)^\\s*\\}");

        sealed class InstalledEntry { public string File; public Dictionary<string, string> Keys; }

        // These types' entries in the export folder's own GDTs other than the stock ones (dictionaries\bo3_stock_gdt_entries.txt
        // covers those): ports / rips of BO3 assets (t7_rumbles.gdt...) and earlier exports - the linker sees them like stock
        Dictionary<string, List<InstalledEntry>> installedSupport;
        string installedSupportRoot;

        Dictionary<string, List<InstalledEntry>> InstalledSupport
        {
            get
            {
                if (installedSupport != null && installedSupportRoot == outputRoot) return installedSupport;
                installedSupportRoot = outputRoot;
                var d = new Dictionary<string, List<InstalledEntry>>(StringComparer.OrdinalIgnoreCase);
                installedSupport = d;
                string dir = outputRoot == null ? null : Path.Combine(outputRoot, "source_data");
                if (dir == null || !Directory.Exists(dir)) return d;
                var stockFiles = Bo3StockGdtFiles;
                foreach (var path in Directory.EnumerateFiles(dir, "*.gdt", SearchOption.AllDirectories))
                {
                    string rel = path.Substring(outputRoot.Length).TrimStart('\\', '/');
                    if (stockFiles.Contains(rel)) continue;
                    string text;
                    try { text = File.ReadAllText(path); } catch (Exception) { continue; }
                    if (!SupportGdfs.Any(g => text.IndexOf(g + ".gdf", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("\" [", StringComparison.Ordinal) >= 0)) continue;
                    // derived entries ("x" [ "parent" ]) take their parent's type and keys, then their own
                    var all = new Dictionary<string, Tuple<string, string, Dictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);
                    foreach (Match m in GdtHeader.Matches(text))
                    {
                        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
                        foreach (Match k in Regex.Matches(m.Groups[5].Value, "\"([^\"]+)\"\\s+\"([^\"]*)\"")) keys[k.Groups[1].Value] = k.Groups[2].Value;
                        all[m.Groups[1].Value] = Tuple.Create(m.Groups[2].Value, m.Groups[3].Value.ToLowerInvariant(), keys);
                    }
                    foreach (var e in all)
                    {
                        var t = e.Value; var keys = new Dictionary<string, string>(t.Item3, StringComparer.Ordinal);
                        for (int depth = 0; t.Item1 == "[" && depth < 16; depth++)
                        {
                            Tuple<string, string, Dictionary<string, string>> p;
                            if (!all.TryGetValue(t.Item2, out p)) { t = null; break; }
                            foreach (var kv in p.Item3) if (!keys.ContainsKey(kv.Key)) keys[kv.Key] = kv.Value;
                            t = p;
                        }
                        if (t == null || t.Item1 != "(" || !SupportGdfs.Contains(t.Item2)) continue;
                        List<InstalledEntry> l;
                        if (!d.TryGetValue(t.Item2 + ":" + e.Key, out l)) d[t.Item2 + ":" + e.Key] = l = new List<InstalledEntry>();
                        l.Add(new InstalledEntry { File = rel, Keys = keys });
                    }
                }
                return d;
            }
        }

        /// <summary>One of BO3's own GDTs (path relative to the BO3 / export root, e.g. source_data\_t7_wpn.gdt).</summary>
        public static bool IsBo3StockGdtFile(string relPath) { return Bo3StockGdtFiles.Contains(relPath); }

        static HashSet<string> bo3StockGdtFiles;
        static HashSet<string> Bo3StockGdtFiles
        {
            get
            {
                if (bo3StockGdtFiles != null) return bo3StockGdtFiles;
                var s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_stock_gdt_entries.txt");
                    if (File.Exists(path))
                        foreach (var l in File.ReadLines(path))
                        {
                            if (l.StartsWith("//")) continue;
                            var c = l.Split('\t');
                            if (c.Length >= 3) s.Add(c[2]);
                        }
                }
                catch (Exception) { }
                return bo3StockGdtFiles = s;
            }
        }

        // the export's own GDTs for an entry - its type's combined GDT (source_data\t8_tracers.gdt...) and the per-entry file
        // earlier exports wrote (source_data\<gdf>_<entry>.gdt) - never count as someone else's
        static bool IsOwnSupportGdt(string file, string gdf, string entry)
        {
            var type = Bo4AssetTypeForSupportGdf(gdf);
            return string.Equals(file, Path.Combine("source_data", Bo4Asset.SafeFileName(gdf + "_" + entry) + ".gdt"), StringComparison.OrdinalIgnoreCase)
                || type != null && string.Equals(file, Path.Combine("source_data", Bo4Asset.CombinedGdtFor(type.Value)), StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetDirectoryName(file), "source_data", StringComparison.OrdinalIgnoreCase) && CustomGdtNames.Contains(Path.GetFileName(file)); // the GDT box's
        }

        static Bo4AssetType? Bo4AssetTypeForSupportGdf(string gdf)
        {
            foreach (Bo4AssetType t in Enum.GetValues(typeof(Bo4AssetType)))
            {
                var a = new Bo4Asset { Type = t };
                if (a.IsWeaponSupport && a.SupportGdf == gdf) return t;
            }
            return null;
        }

        // the entry of that name BO3 / the export folder already has: an installed GDT's (not the export's own file), else BO3's
        // stock values (stock GDTs + fast files). null when there's none; from = where it is
        Dictionary<string, string> ExistingSupport(string gdf, string name, out string from)
        {
            from = null;
            List<InstalledEntry> l;
            if (InstalledSupport.TryGetValue(gdf + ":" + name, out l))
            {
                var e = l.FirstOrDefault(x => !IsOwnSupportGdt(x.File, gdf, name));
                if (e != null) { from = e.File; return e.Keys; }
            }
            Dictionary<string, string> stock;
            if (Bo3StockSupport.TryGetValue(gdf + ":" + name, out stock))
            {
                string src;
                from = stock.TryGetValue("__source", out src) && src.StartsWith("stock gdt ") ? src.Substring(10) : "BO3's fast files";
                return stock;
            }
            if (IsBo3StockEntry(gdf, name)) { from = "a stock GDT"; return new Dictionary<string, string>(); } // values unknown: never the same
            return null;
        }

        // BO3's sound alias hash (its fast files keep only this for weapon support sounds): sdbm from 5381, lower case -
        // 19 of BO3's alias names hit the stock values exactly, no other candidate hit any
        static string Bo3SoundHash(string name)
        {
            uint h = 5381;
            foreach (char c in name) h = (uint)char.ToLowerInvariant(c) + (h << 6) + (h << 16) - h;
            return h.ToString("x8");
        }

        static string FxPathKey(string v)
        {
            string s = v.Replace("\\\\", "/").Replace('\\', '/').ToLowerInvariant();
            if (s.StartsWith("fx/")) s = s.Substring(3);
            return s.EndsWith(".efx") ? s.Substring(0, s.Length - 4) : s;
        }

        static readonly string[] HashPrefixes = { "", "mc/", "el/", "ei/", "mtl_" };

        // a GDT list value (literal \r\n between items) without its empty / 0 padding lines: BO3 pads aitype lists to 64
        static string ListCore(string v)
        {
            if (!v.Contains("\\r\\n")) return v;
            return string.Join("\\r\\n", v.Split(new[] { "\\r\\n" }, StringSplitOptions.None).Where(x => x.Length > 0 && x != "0"));
        }

        // ours (as this export writes it) vs BO3's stock value
        static bool SameSupportValue(string ours, string stock)
        {
            ours = ListCore(ours.Trim()); stock = ListCore(stock.Trim());
            if (string.Equals(ours, stock, StringComparison.OrdinalIgnoreCase)) return true;
            if ((ours.Length == 0 || ours == "0") && (stock.Length == 0 || stock == "0")) return true; // fast files keep "0" for none
            double a, b;
            if (double.TryParse(ours, NumberStyles.Float, CultureInfo.InvariantCulture, out a) && double.TryParse(stock, NumberStyles.Float, CultureInfo.InvariantCulture, out b))
                return Math.Abs(a - b) <= 1e-4 * Math.Max(1, Math.Abs(b));
            if (ours.EndsWith(".efx", StringComparison.OrdinalIgnoreCase) || stock.EndsWith(".efx", StringComparison.OrdinalIgnoreCase))
                return FxPathKey(ours) == FxPathKey(stock);
            if (Regex.IsMatch(stock, "^[0-9a-f]{8}$")) return Bo3SoundHash(ours) == stock;
            // a BO4 name we don't know: the same hash as BO3's name
            var hm = Regex.Match(ours, "hash_([0-9a-f]+)");
            long h;
            if (hm.Success && stock.Length > 0 && long.TryParse(hm.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out h))
                return HashPrefixes.Any(p => HashDictionary.Hash(p + stock) == h);
            return false;
        }

        static string Norm(string s) { return string.Join("\n", s.Replace("\r", "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0)); }

        // every number in a text, in order
        static List<double> Numbers(string s)
        {
            return Regex.Matches(s, "-?\\d+(?:\\.\\d+)?(?:[eE][-+]?\\d+)?").Cast<Match>().Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
        }

        // the numbers of an .xcam_export the asset keeps: header (scene path aside), the first target model root, cameras onward
        static List<double> XCamNumbers(string text)
        {
            text = Regex.Replace(text, "\"scene\"\\s*:\\s*\"[^\"]*\"", "");
            int roots = text.IndexOf("\"targetModelBoneRoots\"", StringComparison.Ordinal), cams = text.IndexOf("\"cameras\"", StringComparison.Ordinal);
            if (roots < 0 || cams < roots) return Numbers(text);
            string rootText = text.Substring(roots, cams - roots);
            int first = rootText.IndexOf("\"name\"", StringComparison.Ordinal), second = first < 0 ? -1 : rootText.IndexOf("\"name\"", first + 1, StringComparison.Ordinal);
            if (second > 0) rootText = rootText.Substring(0, second);
            return Numbers(text.Substring(0, roots)).Concat(Numbers(rootText)).Concat(Numbers(text.Substring(cams))).ToList();
        }

        // Names it against BO3: no stock asset of that name -> the BO4 name; one with the same values (and the same .rmb graphs /
        // xcam animation) -> BO3's (nothing written); a different one -> name_t8, its graphs t8_<file> where BO3's file differs
        void Resolve(SupportBuild sb)
        {
            // rumble graphs: BO3's file of that name, if it holds the same knots, else t8_<file> (or a new file)
            foreach (var g in sb.Graphs)
            {
                string path = outputRoot == null ? null : Path.Combine(outputRoot, "share", "raw", "rumble", g.File);
                if (path != null && File.Exists(path))
                {
                    if (Norm(File.ReadAllText(path)) == Norm(g.Text)) continue; // BO3's (or an earlier export's) - referenced as is
                    if (!g.File.StartsWith("t8_", StringComparison.OrdinalIgnoreCase)) g.File = "t8_" + g.File;
                }
                g.Write = true;
                sb.Set[g.Key] = g.File;
            }

            sb.Entry = sb.Name;
            string from = null;
            var existing = sb.Name.StartsWith("hash_") ? null : ExistingSupport(sb.Gdf, sb.Name, out from);

            // tracers and impact / entity tables: always <name>_t8 (written even when BO3 has the same) - the user's call,
            // 2026-11-02; they go to their t8_ GDT, never a weapon's (research\weapon_export_decisions.md)
            if (AlwaysT8Gdfs.Contains(sb.Gdf))
            {
                if (existing != null)
                {
                    var keep = sb.Bo3Keeps.Where(k => existing.ContainsKey(k) && !sb.Set.ContainsKey(k)).ToList();
                    foreach (var k in keep) sb.Set[k] = existing[k];
                }
                sb.Entry = sb.Name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase) ? sb.Name : sb.Name + "_t8";
                string ownFrom;
                var own = ExistingSupport(sb.Gdf, sb.Entry, out ownFrom);
                if (own != null && SupportDiffers(sb, own) != null)
                    sb.Conflict = sb.Entry + " already exists in " + ownFrom + " with other values - not written (a second entry would clash in gdtDB)";
                return;
            }
            if (existing == null)
            {
                // BO3's fast files have one of that name, outside the mod tools (dictionaries\bo3_asset_names.txt - its values
                // can't be compared): name_t8, so it never clashes with a port of BO3's (user, 2026-11-19: ui_cam_icon_pistol_shotgun)
                if (sb.Name.StartsWith("hash_") || !Bo3AssetNameSet.Contains(sb.Gdf + "\t" + sb.Name)) return; // BO3 has none of that name: the BO4 name
                sb.Entry = sb.Name + "_t8";
                sb.Why = "BO3's fast files have their own " + sb.Name;
                string t8f;
                var t8e = ExistingSupport(sb.Gdf, sb.Entry, out t8f);
                if (t8e != null && SupportDiffers(sb, t8e) != null)
                    sb.Conflict = sb.Entry + " already exists in " + t8f + " with other values - not written (a second entry would clash in gdtDB)";
                return;
            }
            // what BO4 doesn't store (shellshock loop delays, dry / wet level...) stays as BO3's own asset of that name has it
            var kept = sb.Bo3Keeps.Where(k => existing.ContainsKey(k) && !sb.Set.ContainsKey(k)).ToList();
            foreach (var k in kept) sb.Set[k] = existing[k];
            if (kept.Count > 0) sb.Notes.Add("BO4 has no " + string.Join(" / ", kept) + " - BO3's " + sb.Name + " values kept");
            string why = SupportDiffers(sb, existing);
            if (why == null) { sb.Stock = true; sb.SameAs = from; return; }

            // different: name_t8 - unless the export folder already has a name_t8 of its own (not this export's file)
            sb.Entry = sb.Name + "_t8";
            sb.Why = "BO3 has its own " + sb.Name + " (" + from + ") - " + why;
            string t8From;
            var t8 = ExistingSupport(sb.Gdf, sb.Entry, out t8From);
            if (t8 == null) return;
            if (SupportDiffers(sb, t8) == null) { sb.Stock = true; sb.SameAs = t8From; return; }
            sb.Conflict = sb.Entry + " already exists in " + t8From + " with other values - not written (a second entry would clash in gdtDB)";
        }

        // null when the GDT this export would write (BO3's .awi defaults + ours) holds the same as an existing entry (its missing
        // keys = the defaults; an xcam's animation compared with its .xcam_export), else the first difference
        string SupportDiffers(SupportBuild sb, Dictionary<string, string> existing)
        {
            // BO3 has one of that name in its fast files whose values nobody could read (HydraX / zone asset lists): never the same
            if (existing.Count > 0 && existing.Keys.All(k => k == "__source")) return "BO3's values aren't known";
            var defs = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in AwiDefaults(sb.Gdf)) defs[kv.Key] = kv.Value;
            // editor-only keys (APE's character preview) carry no game data
            var skip = new HashSet<string> { "__source", "configstringFileType", "filename", "previewType", "previewxmodel" };
            foreach (var k in sb.Set.Keys.Concat(existing.Keys).Distinct())
            {
                if (skip.Contains(k)) continue;
                string ours, st;
                if (!existing.TryGetValue(k, out st) && !defs.TryGetValue(k, out st)) st = "";
                // keys the .awi builds in loops (xcam notetracks) aren't in the defaults: the GDF's own default (a combo's
                // first option "None", 0, "") is what an entry without them gets
                if (!sb.Set.ContainsKey(k) && !defs.ContainsKey(k) && (st == "" || st == "0" || st == "None")) continue;
                if (!sb.Set.TryGetValue(k, out ours) && !defs.TryGetValue(k, out ours)) ours = "";
                if (!SameSupportValue(ours, st)) return k + " " + ours + " (BO3: " + st + ")";
            }
            if (existing.Count == 0) return "its values aren't known"; // a stock GDT entry missing from the values list

            // xcam: the animation too - the numbers the asset keeps, BO3's .xcam_export vs ours
            if (sb.XCamText != null)
            {
                string file, path = null;
                if (existing.TryGetValue("filename", out file) && file.Length > 0 && outputRoot != null)
                    path = Path.Combine(outputRoot, "xanim_export", file.Replace("\\\\", "\\").Replace('/', '\\'));
                if (path == null || !File.Exists(path)) return "its .xcam_export (" + (file ?? "") + ") isn't in the export folder to compare";
                var a = XCamNumbers(sb.XCamText); var b = XCamNumbers(File.ReadAllText(path));
                if (a.Count != b.Count || a.Where((x, i) => Math.Abs(x - b[i]) > 1e-3 * Math.Max(1, Math.Abs(b[i]))).Any())
                    return "animation differs from " + file.Replace("\\\\", "\\");
            }
            return null;
        }

        /// <summary>Where the BO3 asset a weapon-support asset is the same as lives (stock GDT / BO3's fast files / an installed
        /// GDT), or null when it's written.</summary>
        public string SupportSameAs(Bo4AssetType type, long header) { var sb = ResolvedSupport(type, header); return sb != null && sb.Stock ? sb.SameAs : null; }

        /// <summary>Why the asset can't be written (its _t8 name is taken by a different entry), or null.</summary>
        public string SupportConflict(Bo4AssetType type, long header) { var sb = ResolvedSupport(type, header); return sb == null ? null : sb.Conflict; }

        /// <summary>Writes a rumble's .rmb graphs (share\raw\rumble) / an xcam's .xcam_export (xanim_export\t8_xcams) into the
        /// export folder - the ones BO3 doesn't already have. Returns the files written, relative to the export folder.
        /// evenIfStock: an asset identical to BO3's is written too (Settings ▾ > Also export assets identical to BO3's).</summary>
        public List<string> WriteWeaponSupportFiles(Bo4AssetType type, long header, bool evenIfStock = false)
        {
            var written = new List<string>();
            var sb = ResolvedSupport(type, header);
            if (sb == null || (sb.Stock && !evenIfStock) || sb.Conflict != null || outputRoot == null) return written;
            foreach (var g in sb.Graphs.Where(g => g.Write))
            {
                string rel = Path.Combine("share", "raw", "rumble", g.File);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(outputRoot, rel)));
                File.WriteAllText(Path.Combine(outputRoot, rel), g.Text.Replace("\n", "\r\n"));
                written.Add(rel);
            }
            if (sb.XCamText != null)
            {
                string rel = Path.Combine("xanim_export", "t8_xcams", sb.Entry + ".xcam_export");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(outputRoot, rel)));
                File.WriteAllText(Path.Combine(outputRoot, rel), sb.XCamText);
                written.Add(rel);
            }
            return written;
        }

        // the GDT text (WriteWeaponSupportFiles writes the graphs / .xcam_export it names)
        string ExportSupport(SupportBuild sb)
        {
            if (sb.XCamText != null) sb.Set["filename"] = "t8_xcams\\\\" + sb.Entry + ".xcam_export";

            // keys this BO4 asset has no value for keep BO3's .awi defaults
            var fields = AwiDefaults(sb.Gdf);
            var have = new HashSet<string>(fields.Select(f => f.Key));
            for (int i = 0; i < fields.Count; i++) { string v; if (sb.Set.TryGetValue(fields[i].Key, out v)) fields[i] = new KeyValuePair<string, string>(fields[i].Key, v); }
            foreach (var kv in Kv(sb.Set)) if (!have.Contains(kv.Key)) fields.Add(kv);
            var o = new StringBuilder();
            o.Append("// BO4 " + sb.Kind + " " + sb.Name + " -> BO3 " + sb.Gdf + ".gdf " + sb.Entry + "\n");
            if (sb.Stock) o.Append("// the same as " + sb.Entry + " in " + sb.SameAs + " - weapons reference that one (the export writes nothing)\n");
            else if (sb.Why.Length > 0) o.Append("// _t8: " + sb.Why + "\n");
            if (sb.Conflict != null) o.Append("// NOT WRITTEN: " + sb.Conflict + "\n");
            foreach (var n in sb.Notes) o.Append("// " + n + "\n");
            foreach (var g in sb.Graphs) o.Append("// " + g.Key + " " + g.File + (g.Write ? "" : " (already in share\\raw\\rumble, the same knots)") + "\n");
            o.Append(GdtOpen());
            GdtEntry(o, sb.Entry, sb.Gdf, fields);
            o.Append(GdtClose());
            return o.ToString();
        }

        /// <summary>The GDT of a tracer / laser / flame table / rumble / impact table / tag FX / shared weapon sounds / xcam.</summary>
        string ExportWeaponSupport(Bo4AssetType type, long header) { var sb = ResolvedSupport(type, header); return sb == null ? "" : ExportSupport(sb); }

        string DescribeWeaponSupport(Bo4AssetType type, long header)
        {
            switch (type)
            {
                case Bo4AssetType.Tracer: return DescribeTracer(header);
                case Bo4AssetType.Laser: return DescribeLaser(header);
                case Bo4AssetType.FlameTable: return DescribeFlameTable(header);
                case Bo4AssetType.Rumble: return DescribeRumble(header);
                case Bo4AssetType.ImpactFxTable: return DescribeImpactFxTable(header);
                case Bo4AssetType.ImpactSoundsTable: return DescribeImpactSoundsTable(header);
                case Bo4AssetType.EntitySoundImpacts: return DescribeEntitySoundImpacts(header);
                case Bo4AssetType.EntityFxImpacts: return DescribeEntityFxImpacts(header);
                case Bo4AssetType.BulletPenetration: return DescribeBulletPenetration(header);
                case Bo4AssetType.LocDmgTable: return DescribeLocDmgTable(header);
                case Bo4AssetType.AimTable: return DescribeAimTable(header);
                case Bo4AssetType.Shellshock: return DescribeShellshock(header);
                case Bo4AssetType.ZBarrier: return DescribeZBarrier(header);
                case Bo4AssetType.PlayerSoundsTable: return DescribePlayerSoundsTable(header);
                case Bo4AssetType.PlayerFxTable: return DescribePlayerFxTable(header);
                case Bo4AssetType.XModelAlias: return DescribeXModelAlias(header);
                case Bo4AssetType.Character: return DescribeCharacter(header);
                case Bo4AssetType.AiType: return DescribeAiType(header);
                case Bo4AssetType.Vehicle: return DescribeVehicle(header);
                case Bo4AssetType.VehicleFxDef: return DescribeVehicleFxDef(header);
                case Bo4AssetType.VehicleSoundDef: return DescribeVehicleSoundDef(header);
                case Bo4AssetType.TagFx: return DescribeTagFx(header);
                case Bo4AssetType.SharedWeaponSounds: return DescribeSharedWeaponSounds(header);
                case Bo4AssetType.XCam: return DescribeXCam(header);
                default: return "";
            }
        }

        JObj RawWords(long header, int size, int nameOffset)
        {
            var b = Read(header, size);
            var o = new JObj();
            o.Add("name", N(b.Hash(nameOffset)));
            var words = new List<object>();
            for (int i = 0; i < size; i += 4) words.Add(b.Float(i));
            o.Add("floats", words);
            return o;
        }

        // ------------------------------------------------------------------ tracer (0xd8)
        // +0x10 type (0 laser, 1 smoke), +0x18 material, +0x24 draw interval, +0x28 speed, +0x2c length, +0x30 width, +0x34..+0x40
        // BO4-only, +0x44 screw radius, +0x48 screw distance, +0x4c fade time, +0x50 fade scale, +0x54 texture repeat, +0x58
        // curve points, +0x5c curve radius, +0x60 5 RGBA colours (assaultrifle_uw: smoke, fade 0.75, alpha 0 / 0.5 = BO3's)
        string DescribeTracer(long header)
        {
            var b = Read(header, TracerSize);
            return (b.Int(0x10) == 1 ? "smoke" : "laser") + ", speed " + F(b.Float(0x28)) + ", length " + F(b.Float(0x2c)) + ", every " + b.Int(0x24);
        }

        SupportBuild BuildTracer(long header)
        {
            var b = Read(header, TracerSize);
            var set = new Dictionary<string, string>
            {
                { "configstringFileType", "TRACER" },
                { "type", b.Int(0x10) == 1 ? "Smoke" : "Laser" },
                { "material", SupportMaterial(b.Ptr(0x18)) },
                { "drawInterval", b.Int(0x24).ToString() },
                { "speed", F(b.Float(0x28)) }, { "beamLength", F(b.Float(0x2c)) }, { "beamWidth", F(b.Float(0x30)) },
                { "screwRadius", F(b.Float(0x44)) }, { "screwDist", F(b.Float(0x48)) }, { "fadeTime", F(b.Float(0x4c)) },
                { "fadeScale", F(b.Float(0x50)) }, { "texRepeatRate", F(b.Float(0x54)) },
                { "curvePoints", b.Int(0x58).ToString() }, { "curveRadius", F(b.Float(0x5c)) },
            };
            for (int i = 0; i < 5; i++)
                for (int c = 0; c < 4; c++) set["color" + "RGBA"[c] + i] = F(b.Float(0x60 + i * 16 + c * 4));
            var notes = new List<string>();
            if (b.Int(0x20) != 0 || b.Float(0x34) != 0 || b.Float(0x38) != 0 || b.Float(0x3c) != 0 || b.Float(0x40) != 0)
                notes.Add("BO4-only values +0x20 / +0x34..+0x40: " + b.Int(0x20) + " " + F(b.Float(0x34)) + " " + F(b.Float(0x38)) + " " + F(b.Float(0x3c)) + " " + F(b.Float(0x40)));

            // BO4 tracers can also lay a beam (+0xb0, beam pool) from the muzzle to the impact that fades out over +0xc4 ms
            // (+0xc8: a 6-key curve for it) - the Ray Gun Mk2's thick green line is its beam, the tracer itself is a 0.75-wide
            // streak. BO3's tracer has no beam field, so the beam is left out and the tracer keeps BO4's own values. (Until
            // 2026-11-10 a glowing beam was faked as a BO3 Smoke laser - gfx_trail_laser_em, half the beam's width, its colours -
            // the user had it removed: a stand-in, not BO4's data. The scripted beam attempt is in research\mk2_beam_script.)
            long beam = b.Ptr(0xb0);
            if (Plausible(beam))
                notes.Add("BO4 beam " + N(Read(beam, BeamSize).Hash(0)) + " (drawn from the muzzle to the impact, fading over " + F(b.Float(0xc4)) + " ms) has no BO3 tracer field - left out");
            return new SupportBuild(N(b.Hash(0)), "tracer", "tracer", set, notes);
        }

        // ------------------------------------------------------------------ laser (0x78)
        // +0x10 material, +0x18 width, +0x1c uv repeat, +0x20 first segment, +0x24 / +0x28 flare / alt, +0x2c / +0x30 / +0x34 range /
        // alt / player, +0x38 end offset, +0x3c no collision, +0x40 impact FX, +0x48 3 RGBA colours
        string DescribeLaser(long header)
        {
            var b = Read(header, LaserSize);
            return "range " + F(b.Float(0x2c)) + ", width " + F(b.Float(0x18)) + (Plausible(b.Ptr(0x40)) ? ", impact fx" : "");
        }

        SupportBuild BuildLaser(long header)
        {
            var b = Read(header, LaserSize);
            var set = new Dictionary<string, string>
            {
                { "configstringFileType", "LASER" },
                { "material", SupportMaterial(b.Ptr(0x10)) },
                { "width", F(b.Float(0x18)) }, { "uvRepeatLength", F(b.Float(0x1c)) }, { "firstSegmentLength", F(b.Float(0x20)) },
                { "flarePct", F(b.Float(0x24)) }, { "flarePctAlt", F(b.Float(0x28)) },
                { "range", F(b.Float(0x2c)) }, { "rangeAlt", F(b.Float(0x30)) }, { "rangePlayer", F(b.Float(0x34)) },
                { "endOffset", F(b.Float(0x38)) }, { "noCollision", b.Byte(0x3c) != 0 ? "1" : "0" },
                { "impactEffect", WeaponFx(b.Ptr(0x40)) },
            };
            for (int i = 0; i < 3; i++)
                for (int c = 0; c < 4; c++) set["color" + "RGBA"[c] + i] = F(b.Float(0x48 + i * 16 + c * 4));
            return new SupportBuild(N(b.Hash(0)), "laser", "laser", set, new List<string>());
        }

        // ------------------------------------------------------------------ flame table (0x240)
        // The debug FlameTable unchanged: 108 floats (BO3's flameVar_* keys in the same order; default_flame_thirdperson = BO3's
        // values exactly), +0x1b0 name, +0x1c0 8 materials (empty in BO4), +0x200 4 sound aliases
        static readonly string[] FlameVars =
        {
            "streamChunkGravityStart", "streamChunkGravityEnd", "streamChunkMaxSize", "streamChunkStartSize", "streamChunkEndSize",
            "streamChunkStartSizeRand", "streamChunkEndSizeRand", "streamChunkDistScalar", "streamChunkDistSwayScale", "streamChunkDistSwayVelMax",
            "streamChunkSpeed", "streamChunkDecel", "streamChunkVelocityAddScale", "streamChunkDuration", "streamChunkDurationScaleMaxVel",
            "streamChunkDurationVelScalar", "streamChunkSizeSpeedScale", "streamChunkSizeAgeScale", "streamChunkSpawnFireIntervalStart",
            "streamChunkSpawnFireIntervalEnd", "streamChunkSpawnFireMinLifeFrac", "streamChunkSpawnFireMaxLifeFrac", "streamChunkFireMinLifeFrac",
            "streamChunkFireMinLifeFracStart", "streamChunkFireMinLifeFracEnd", "streamChunkDripsMinLifeFrac", "streamChunkDripsMinLifeFracStart",
            "streamChunkDripsMinLifeFracEnd", "streamChunkRotationRange", "streamSizeRandSinWave", "streamSizeRandCosWave", "streamDripsChunkInterval",
            "streamDripsChunkMinFrac", "streamDripsChunkRandFrac", "streamSmokeChunkInterval", "streamSmokeChunkMinFrac", "streamSmokeChunkRandFrac",
            "streamChunkCullDistSizeFrac", "streamChunkCullMinLife", "streamChunkCullMaxLife", "streamFuelSizeStart", "streamFuelSizeEnd",
            "streamFuelLength", "streamFuelNumSegments", "streamFuelAnimLoopTime", "streamFlameSizeStart", "streamFlameSizeEnd", "streamFlameLength",
            "streamFlameNumSegments", "streamFlameAnimLoopTime", "streamPrimaryLightRadius", "streamPrimaryLightRadiusFlutter", "streamPrimaryLightR",
            "streamPrimaryLightG", "streamPrimaryLightB", "streamPrimaryLightFlutterR", "streamPrimaryLightFlutterG", "streamPrimaryLightFlutterB",
            "fireLife", "fireLifeRand", "fireSpeedScale", "fireSpeedScaleRand", "fireVelocityAddZ", "fireVelocityAddZRand", "fireVelocityAddSideways",
            "fireGravity", "fireGravityEnd", "fireMaxRotVel", "fireFriction", "fireEndSizeAdd", "fireStartSizeScale", "fireEndSizeScale", "fireBrightness",
            "dripsLife", "dripsLifeRand", "dripsSpeedScale", "dripsSpeedScaleRand", "dripsVelocityAddZ", "dripsVelocityAddZRand", "dripsVelocityAddSideways",
            "dripsGravity", "dripsGravityEnd", "dripsMaxRotVel", "dripsFriction", "dripsEndSizeAdd", "dripsStartSizeScale", "dripsEndSizeScale", "dripsBrightness",
            "smokeLife", "smokeLifeRand", "smokeSpeedScale", "smokeVelocityAddZ", "smokeGravity", "smokeGravityEnd", "smokeMaxRotation", "smokeMaxRotVel",
            "smokeFriction", "smokeEndSizeAdd", "smokeStartSizeAdd", "smokeOriginSizeOfsZScale", "smokeOriginOfsZ", "smokeFadein", "smokeFadeout",
            "smokeMaxAlpha", "smokeBrightness", "smokeOriginOffset", "collisionSpeedScale", "collisionVolumeScale",
        };
        static readonly string[] FlameMaterials = { "fire", "smoke", "heat", "drips", "streamFuel", "streamFuel2", "streamFlame", "streamFlame2" };
        static readonly string[] FlameSounds = { "flameOffLoopSound", "flameIgniteSound", "flameOnLoopSound", "flameCooldownSound" };

        string DescribeFlameTable(long header)
        {
            var b = Read(header, FlameTableSize);
            return "fire life " + F(b.Float(0xe8)) + ", stream speed " + F(b.Float(0x28));
        }

        SupportBuild BuildFlameTable(long header)
        {
            var b = Read(header, FlameTableSize);
            string name = N(b.Hash(0x1b0));
            var set = new Dictionary<string, string>();
            for (int i = 0; i < FlameVars.Length; i++) set["flameVar_" + FlameVars[i]] = F(b.Float(i * 4));
            for (int i = 0; i < FlameMaterials.Length; i++) set[FlameMaterials[i]] = SupportMaterial(b.Ptr(0x1c0 + i * 8));
            for (int i = 0; i < FlameSounds.Length; i++) set[FlameSounds[i]] = HashName(b, 0x200 + i * 0x10);
            var notes = new List<string>();
            if (FlameMaterials.Select((m, i) => b.Ptr(0x1c0 + i * 8)).All(p => p == 0)) notes.Add("BO4 gives this flame table no materials (its flamethrowers draw with beams / FX) - the BO3 material slots stay empty");
            return new SupportBuild(name, "flametable", "flame table", set, notes);
        }

        // ------------------------------------------------------------------ rumble (0x48) + .rmb graphs
        // +0x10 duration (ms), +0x14 range, +0x18 / +0x20 high / low graph {name "<x>.rmb", +0x10 knot count, +0x14 knots (x, y)},
        // +0x28 fade with distance, +0x29 broadcast, +0x2c cam shake scale, +0x30 cam shake duration (ms), +0x34 cam shake range,
        // +0x38 pulse radius, +0x3c pulse scale, +0x40 pulse tag. BO3's GDT takes seconds (stock zm_castle_gate_mash: 0.4).
        string DescribeRumble(long header)
        {
            var b = Read(header, RumbleSize);
            return F(b.Int(0x10) / 1000f) + " s, range " + F(b.Float(0x14));
        }

        SupportBuild BuildRumble(long header)
        {
            var b = Read(header, RumbleSize);
            string name = N(b.Hash(0));
            var notes = new List<string>();
            int tag = b.Int(0x40);
            var set = new Dictionary<string, string>
            {
                { "configstringFileType", "RUMBLE" },
                { "duration", F(b.Int(0x10) / 1000f) }, { "range", F(b.Float(0x14)) },
                { "highRumbleFile", "" },
                { "lowRumbleFile", "" },
                { "fadeWithDistance", b.Byte(0x28) != 0 ? "1" : "0" }, { "broadcast", b.Byte(0x29) != 0 ? "1" : "0" },
                { "camShakeScale", F(b.Float(0x2c)) }, { "camShakeDuration", F(b.Int(0x30) / 1000f) }, { "camShakeRange", F(b.Float(0x34)) },
                { "pulseRadiusOuter", F(b.Float(0x38)) }, { "pulseScale", F(b.Float(0x3c)) },
                { "pulseBoneTag", tag > 0 ? ScrString(b, 0x40) ?? "" : "" },
            };
            var sb = new SupportBuild(name, "rumble", "rumble", set, notes);
            RumbleGraph(sb, "highRumbleFile", b.Ptr(0x18), name, "_h");
            RumbleGraph(sb, "lowRumbleFile", b.Ptr(0x20), name, "_l");
            return sb;
        }

        // A rumble graph as BO3's share\raw\rumble\<name>.rmb ("RUMBLEGRAPHFILE" text); Resolve decides whether BO3's file of
        // that name is the same graph or the BO4 one goes to t8_<name>
        void RumbleGraph(SupportBuild sb, string key, long p, string rumble, string suffix)
        {
            if (!Plausible(p)) return;
            var g = Read(p, 0x14 + 16 * 8);
            long h = g.Hash(0);
            string file;
            if (!dict.TryGet(h, out file))
            {
                file = null;
                foreach (var c in new[] { rumble + suffix + ".rmb", rumble + suffix.Replace("_h", "_high").Replace("_l", "_low") + ".rmb" })
                    if (dict.TryMatch(h, c)) { file = c; break; }
                if (file == null) { file = N(h) + ".rmb"; sb.Notes.Add(key + ": graph name unknown - written as " + file); } // never a made-up name
            }
            int n = Math.Max(0, Math.Min(16, g.Int(0x10)));
            var text = new StringBuilder("RUMBLEGRAPHFILE\n\n" + n + "\n");
            for (int i = 0; i < n; i++) text.Append(g.Float(0x14 + i * 8).ToString("0.0000", CultureInfo.InvariantCulture) + " " + g.Float(0x18 + i * 8).ToString("0.0000", CultureInfo.InvariantCulture) + "\n");
            sb.Graphs.Add(new RumbleGraphFile { Key = key, File = file, Text = text.ToString() });
            sb.Set[key] = file;
        }

        // ------------------------------------------------------------------ impact FX table (0x20) / impact sounds table (0x38)
        // FX: +0x10 surface FX table, +0x18 entity FX impacts. Sounds: +0x10 surface sound def, +0x18 entity sound impacts, +0x20 /
        // +0x28 / +0x30 victim sound impacts for low / medium / high damage (BO3 has one victim table: the low one)
        string DescribeImpactFxTable(long header)
        {
            var b = Read(header, ImpactFxTableSize);
            return "surface " + PointedName(b.Ptr(0x10)) + ", entity " + PointedName(b.Ptr(0x18));
        }

        SupportBuild BuildImpactFxTable(long header)
        {
            var b = Read(header, ImpactFxTableSize);
            var set = new Dictionary<string, string> { { "surfaceFX", SurfaceFxTableName(PointedName(b.Ptr(0x10))) }, { "entityFXImpacts", SupportRef(Bo4AssetType.EntityFxImpacts, b.Ptr(0x18)) } };
            return new SupportBuild(N(b.Hash(0)), "impactsfxtable", "impact FX table", set, new List<string> { "the surface FX table is referenced by BO4 name - export it from its own list" });
        }

        string DescribeImpactSoundsTable(long header)
        {
            var b = Read(header, ImpactSoundsTableSize);
            return "surface " + PointedName(b.Ptr(0x10)) + ", entity " + PointedName(b.Ptr(0x18));
        }

        SupportBuild BuildImpactSoundsTable(long header)
        {
            var b = Read(header, ImpactSoundsTableSize);
            var set = new Dictionary<string, string>
            {
                { "surfaceSoundTable", PointedName(b.Ptr(0x10)) },
                { "entitySoundImpacts", SupportRef(Bo4AssetType.EntitySoundImpacts, b.Ptr(0x18)) }, { "victimSoundImpacts", SupportRef(Bo4AssetType.EntitySoundImpacts, b.Ptr(0x20)) },
            };
            var notes = new List<string>();
            if (Plausible(b.Ptr(0x28)) || Plausible(b.Ptr(0x30)))
                notes.Add("BO4 victim sounds by damage: low " + PointedName(b.Ptr(0x20)) + ", medium " + PointedName(b.Ptr(0x28)) + ", high " + PointedName(b.Ptr(0x30)) + " - BO3 has one victim table (low written)");
            return new SupportBuild(N(b.Hash(0)), "impactsoundstable", "impact sounds table", set, notes);
        }

        // ------------------------------------------------------------------ entity sound impacts (0x4a0)
        // +0x00 name, then 12 entity types x 6 hits of 16-byte sound alias hashes from +0x10 (+0x490: a trailer every asset has,
        // not a sound). BO3's EntitySoundImpacts is the same shape (debug ELF: 11 types x 6 positions); its GDT
        // (entitysoundimpacts.awi) keeps 8 types x head / head fatal / body / body fatal. Read from the aliases each group holds
        // over all 144 zm_white tables (2026-10-26), checked against BO3's stock entity_impact / victim_bullet: type 0 always
        // empty; 1 flesh, 2 zombie (BO3's sound tables give both the same aliases - the entity FX tables, same enum, have the
        // _zm effects in 2), 3 light armour (BO3's flesh / headshot sounds), 4 heavy armour (prj_bullet_impact_armor_heavy /
        // _fatal), 5-7 robots (light, heavy, boss - the bot sounds), 8 power armour (exactly BO3's wpn_power_armor_body_hit /
        // _fatal / head_hit / head_hit_fatal), 9 skeleton, 10 flesh corpse (no BO3 sound key), 11 BO4's body armour
        // (prj_bullet_impact_armor, no BO3 key). Hits: body, body fatal, head, head fatal, limb, limb fatal (the power armour
        // aliases and BO3's robot head = _fatal / head fatal = _headshot pin the order)
        static readonly string[] EntitySoundTypes = { null, "flesh", "zombie", "armorLight", "armorHeavy", "robotLight", null, "robotBoss", "powerArmor", "skeleton", null, null };
        static readonly string[] EntitySoundTypeNames = { "none", "flesh", "zombie", "light armour", "heavy armour", "light robot", "heavy robot", "robot boss", "power armour", "skeleton", "flesh corpse", "BO4 body armour" };
        static readonly string[] EntitySoundHits = { "Body", "BodyFatal", "Head", "HeadFatal", null, null };

        string DescribeEntitySoundImpacts(long header)
        {
            var b = Read(header, EntitySoundImpactsSize);
            int n = Enumerable.Range(0, 72).Count(s => b.Hash(0x10 + s * 16) != 0);
            return n + " of 72 impact sounds";
        }

        SupportBuild BuildEntitySoundImpacts(long header)
        {
            var b = Read(header, EntitySoundImpactsSize);
            var set = new Dictionary<string, string>();
            var dropped = new List<string>();
            for (int t = 0; t < 12; t++)
                for (int p = 0; p < 6; p++)
                {
                    long h = b.Hash(0x10 + (t * 6 + p) * 16);
                    if (EntitySoundTypes[t] != null && EntitySoundHits[p] != null) set[EntitySoundTypes[t] + EntitySoundHits[p]] = h == 0 ? "" : Bo3AliasName(N(h));
                    else if (h != 0 && !dropped.Contains(EntitySoundTypeNames[t] + (EntitySoundHits[p] == null ? " limb" : ""))) dropped.Add(EntitySoundTypeNames[t] + (EntitySoundHits[p] == null ? " limb" : ""));
                }
            var notes = new List<string>();
            if (dropped.Count > 0) notes.Add("BO4 sounds with no BO3 key (left out): " + string.Join(", ", dropped));
            return new SupportBuild(N(b.Hash(0)), "entitysoundimpacts", "entity sound impacts", set, notes);
        }

        // ------------------------------------------------------------------ entity FX impacts (0x250)
        // +0x00 name, then the same 12 entity types x 6 hits as the sound impacts, as effect pointers from +0x10. BO3's
        // EntityFxImpacts (debug ELF: 11 x 6 FX) keeps every type but BO4's body armour in its GDT, limbs included. Checked on
        // entity_enter against BO3's stock one: armour / heavy / boss / power armour / skeleton effects identical, BO4 swapped
        // in fx8_ blood and robot effects
        static readonly string[] EntityFxTypes = { null, "flesh", "zombie", "armorLight", "armorHeavy", "robotLight", "robotHeavy", "robotBoss", "powerArmor", "skeleton", "fleshCorpse", null };
        static readonly string[] EntityImpactHits = { "Body", "BodyFatal", "Head", "HeadFatal", "Limb", "LimbFatal" };

        // an effect as the entityfximpacts.gdf path keys take it (relative to share/raw/fx)
        string EntityFxPath(long p)
        {
            string fx = Plausible(p) ? WeaponFx(p) : "";
            return fx.StartsWith("fx\\\\") ? fx.Substring(4) : fx;
        }

        string DescribeEntityFxImpacts(long header)
        {
            var b = Read(header, EntityFxImpactsSize);
            return Enumerable.Range(0, 72).Count(s => Plausible(b.Ptr(0x10 + s * 8))) + " of 72 impact effects";
        }

        SupportBuild BuildEntityFxImpacts(long header)
        {
            var b = Read(header, EntityFxImpactsSize);
            var set = new Dictionary<string, string>();
            var dropped = new List<string>();
            for (int t = 0; t < 12; t++)
                for (int p = 0; p < 6; p++)
                {
                    long fx = b.Ptr(0x10 + (t * 6 + p) * 8);
                    if (EntityFxTypes[t] != null) set[EntityFxTypes[t] + EntityImpactHits[p]] = EntityFxPath(fx);
                    else if (Plausible(fx) && !dropped.Contains(EntitySoundTypeNames[t])) dropped.Add(EntitySoundTypeNames[t]);
                }
            var notes = new List<string> { "effects are referenced by path - export them from the Effects list" };
            if (dropped.Count > 0) notes.Add("BO4 effects with no BO3 key (left out): " + string.Join(", ", dropped) + " - "
                + string.Join(", ", EntityImpactHits.Select((h, p) => EntityFxPath(b.Ptr(0x10 + (11 * 6 + p) * 8))).Where(s => s.Length > 0).Distinct()));
            return new SupportBuild(N(b.Hash(0)), "entityfximpacts", "entity FX impacts", set, notes);
        }

        // ------------------------------------------------------------------ zbarrier (0x540)
        // BO3's ZBarrierDef (debug ELF) with its names / aliases / anim states as 16-byte XHashes: +0x00 name, +0x68..+0x78
        // earthquake min / max scale, min / max duration, radius, +0x7c board count, +0x80 auto hide open pieces, +0x84 taunts,
        // +0x88 reach through, +0x90 / +0xa0 taunt / reach through anim states, +0xb0 attack slots, +0xb4 attack spot offset,
        // +0xb8 collision model, +0xc0 6 boards of 0xc0: +0x00 / +0x08 / +0x10 board / alternate / upgraded model, +0x18 tear
        // (opening) anim, +0x28 board (closing) anim, +0x48 a BO4-only anim (debris idle), +0xa0 pause and repeat repair sound,
        // +0xb0 / +0xb4 min / max pause, +0xb8 pro board reps. Checked on zm_white's 9 against BO3's stock zmcore_packapunch /
        // zmcore_magicbox (models, anims, pause flags and timings slot for slot). Not seen set in any BO4 barrier yet, so not
        // placed: the 4 general repair sounds, repair delay and earthquake on repair (+0x10..+0x67), and each board's repair
        // effects / offsets / sounds / anim states (+0x38..+0x9f bar +0x48, +0xa4..+0xaf) - written as none / 0 (what an all-zero
        // BO4 field is, whichever key it is), and flagged when a barrier has data there
        const int ZBarrierBoards = 6, ZBarrierBoardSize = 0xc0;

        string DescribeZBarrier(long header)
        {
            var b = Read(header, ZBarrierSize);
            return b.Int(0x7c) + " pieces, model " + PointedName(b.Ptr(0xc0));
        }

        static bool AllZero(Block b, int from, int to) { for (int o = from; o < to; o += 4) if (b.Int(o) != 0) return false; return true; }

        SupportBuild BuildZBarrier(long header)
        {
            var b = Read(header, ZBarrierSize);
            Func<long, string> hashName = h => h == 0 ? "" : N(h);
            Func<long, string> model = p => Plausible(p) ? PointedName(p) : "";
            var set = new Dictionary<string, string>
            {
                { "generalRepairSound0", "" }, { "generalRepairSound1", "" }, { "upgradedGeneralRepairSound0", "" }, { "upgradedGeneralRepairSound1", "" },
                { "useDelayBetweenGeneralRepSounds", "0" }, { "delayBetweenGeneralRepSounds", "0" }, { "earthquakeOnRepair", "0" },
                { "earthquakeMinScale", F(b.Float(0x68)) }, { "earthquakeMaxScale", F(b.Float(0x6c)) },
                { "earthquakeMinDuration", F(b.Float(0x70)) }, { "earthquakeMaxDuration", F(b.Float(0x74)) }, { "earthquakeRadius", F(b.Float(0x78)) },
                { "autoHideOpenPieces", b.Int(0x80) != 0 ? "1" : "0" }, { "taunts", b.Int(0x84) != 0 ? "1" : "0" }, { "reachThroughAttacks", b.Int(0x88) != 0 ? "1" : "0" },
                { "zombieTauntAnimState", hashName(b.Hash(0x90)) }, { "zombieReachThroughAnimState", hashName(b.Hash(0xa0)) },
                { "numAttackSlots", b.Int(0xb0).ToString() }, { "attackSpotHorzOffset", F(b.Float(0xb4)) }, { "collisionModel", model(b.Ptr(0xb8)) },
            };
            var notes = new List<string>();
            if (!AllZero(b, 0x10, 0x68)) notes.Add("BO4 data in the general repair sound / earthquake on repair block (+0x10..+0x67) isn't placed yet - those keys are written as none");
            var extraAnims = new List<string>();
            for (int i = 0; i < ZBarrierBoards; i++)
            {
                int o = 0xc0 + i * ZBarrierBoardSize;
                string k = (i + 1).ToString();
                set["boardModel" + k] = model(b.Ptr(o));
                set["alternateBoardModel" + k] = model(b.Ptr(o + 0x08));
                set["upgradedBoardModel" + k] = model(b.Ptr(o + 0x10));
                set["tearAnim" + k] = hashName(b.Hash(o + 0x18));
                set["boardAnim" + k] = hashName(b.Hash(o + 0x28));
                foreach (var n in new[] { "0", "1" })
                {
                    set["repairFx" + k + n] = "";
                    set["OffsetRepairFxX" + k + n] = "0"; set["OffsetRepairFxY" + k + n] = "0"; set["OffsetRepairFxZ" + k + n] = "0";
                }
                set["boardRepairSound" + k] = ""; set["boardRepairHoverSound" + k] = "";
                set["zombieBoardTearAnimState" + k] = ""; set["zombieBoardTearAnimSubState" + k] = "";
                set["pauseAndRepeatBoardRepairSound" + k] = b.Int(o + 0xa0) != 0 ? "1" : "0";
                set["pauseBetweenRepSoundsMin" + k] = F(b.Float(o + 0xb0));
                set["pauseBetweenRepSoundsMax" + k] = F(b.Float(o + 0xb4));
                set["proBoardNumRepsToTear" + k] = b.Int(o + 0xb8).ToString();
                if (b.Hash(o + 0x48) != 0) extraAnims.Add("piece " + i + " " + N(b.Hash(o + 0x48)));
                if (!AllZero(b, o + 0x38, o + 0x48) || !AllZero(b, o + 0x58, o + 0xa0) || !AllZero(b, o + 0xa4, o + 0xb0))
                    notes.Add("piece " + i + ": BO4 data in the repair effect / sound / anim state block isn't placed yet - those keys are written as none");
            }
            if (extraAnims.Count > 0) notes.Add("BO4's extra piece anim (no BO3 key, left out): " + string.Join(", ", extraAnims));
            notes.Add("models and anims are referenced by name - export them with Cordycep / Cast as usual");
            return new SupportBuild(N(b.Hash(0)), "zbarrier", "zbarrier", set, notes);
        }

        // ------------------------------------------------------------------ xmodel alias (0x1a0)
        // BO3's XModelAlias after the 16-byte name: +0x10 50 model pointers (model1..model50)
        string DescribeXModelAlias(long header)
        {
            var b = Read(header, XModelAliasSize);
            int n = Enumerable.Range(0, 50).Count(i => Plausible(b.Ptr(0x10 + i * 8)));
            return n + " model" + (n == 1 ? "" : "s") + (n > 0 ? ", " + PointedName(b.Ptr(0x10)) : "");
        }

        SupportBuild BuildXModelAlias(long header)
        {
            var b = Read(header, XModelAliasSize);
            var set = new Dictionary<string, string>();
            for (int i = 0; i < 50; i++) { long p = b.Ptr(0x10 + i * 8); set["model" + (i + 1)] = Plausible(p) ? PointedName(p) : ""; }
            return new SupportBuild(N(b.Hash(0)), "xmodelalias", "xmodel alias", set, new List<string> { "models are referenced by name - export them with Cordycep as usual" });
        }

        // ------------------------------------------------------------------ character (0x280)
        // BO3's Character (debug ELF) after the 16-byte name - every field up to the gear slots at BO3's offset + 8 (checked on
        // BO4's c_zom_der_hellhound = BO3's stock one, and the zombies' damage models / gib / fx defs): +0x10 skeleton, +0x14
        // voice, +0x18 destructible def, +0x20 gib def, +0x28 fx def, +0x30 death fx def, +0x38..+0x60 alt fx defs 1-6, +0x68
        // body / +0x70 alias, head / alias, +0x88 head alias zombie, hat / alias, gear / alias, +0xb0 viewmodel, +0xb8 shadow
        // character, +0xc0 torso damage 1-5 (model / alias pairs), +0x110 leg damage 1-4, +0x150 the 17 attached models
        // ({model, required} 0x10 each). Then BO4's own tail: +0x260 a pointer only creatures have (dogs, direwolf, robot -
        // not an effect; no BO3 key), +0x268 eye glow bone (XHash; BO4 has no eye glow effect field), +0x278 / +0x27c head /
        // body impact type (the entity impact enum: 1 flesh, 2 zombie...)
        static readonly string[] CharacterAttachKeys = { "J_ChestGear_RI", "J_ChestGear_LE", "J_FrontPack", "J_FrontPackLow", "J_Backpack",
            "J_GearRear_RI", "J_GearRear_LE", "J_GearSideRear_RI", "J_GearSideRear_LE", "J_GearSide_RI", "J_GearSide_LE", "J_GearFront_RI",
            "J_GearFront_LE", "J_Helmet", "misc1", "misc2", "misc3" };
        static readonly string[] CharacterImpactTypes = { "none", "flesh", "zombie", "armorlight", "armorheavy", "robotlight", "robotheavy", "robotboss", null, "skeleton" };
        static readonly string[] CharacterSkeletons = { "base", "scaled80", "prop80" };
        static readonly string[] CharacterVoices = { "american", "russian", "unita", "cuban", "mujahideen", "pdf", "pmc", "isi", "digbat", "yemeni", "terrorist", "lapd", "secretservice", "mp", "chinese" };

        string DescribeCharacter(long header)
        {
            var b = Read(header, CharacterSize);
            return "body " + (Plausible(b.Ptr(0x68)) ? PointedName(b.Ptr(0x68)) : "none");
        }

        SupportBuild BuildCharacter(long header)
        {
            var b = Read(header, CharacterSize);
            Func<int, string> name = o => Plausible(b.Ptr(o)) ? PointedName(b.Ptr(o)) : "";
            var notes = new List<string> { "models, aliases and gib / fx / destructible defs are referenced by name - export them from their own lists" };
            Func<int, string[], string, string> pick = (v, opts, what) =>
            {
                if (v >= 0 && v < opts.Length && opts[v] != null) return opts[v];
                notes.Add("BO4 " + what + " " + v + " has no BO3 option - written as " + opts[0]);
                return opts[0];
            };
            var set = new Dictionary<string, string>
            {
                { "skeleton", pick(b.Int(0x10), CharacterSkeletons, "skeleton") }, { "voice", pick(b.Int(0x14), CharacterVoices, "voice") },
                { "destructDef", name(0x18) }, { "gibDef", name(0x20) }, { "fxDef", name(0x28) }, { "deathFxDef", name(0x30) },
                { "body", name(0x68) }, { "bodyAlias", name(0x70) }, { "head", name(0x78) }, { "headAlias", name(0x80) }, { "headAliasZombie", name(0x88) },
                { "hat", name(0x90) }, { "hatAlias", name(0x98) }, { "gear", name(0xa0) }, { "gearAlias", name(0xa8) },
                { "viewmodel", name(0xb0) }, { "shadowCharacter", name(0xb8) },
                { "eyeGlowFX", "" }, { "eyeGlowBone", b.Hash(0x268) == 0 ? "" : N(b.Hash(0x268)) },
                { "headImpactType", pick(b.Int(0x278), CharacterImpactTypes, "head impact type") }, { "bodyImpactType", pick(b.Int(0x27c), CharacterImpactTypes, "body impact type") },
            };
            for (int i = 0; i < 6; i++) set["altFxDef" + (i + 1)] = name(0x38 + i * 8);
            for (int i = 0; i < 5; i++) { set["torsoDmg" + (i + 1)] = name(0xc0 + i * 0x10); set["torsoDmg" + (i + 1) + "_Alias"] = name(0xc8 + i * 0x10); }
            for (int i = 0; i < 4; i++) { set["legDmg" + (i + 1)] = name(0x110 + i * 0x10); set["legDmg" + (i + 1) + "_Alias"] = name(0x118 + i * 0x10); }
            for (int i = 0; i < CharacterAttachKeys.Length; i++)
            {
                set[CharacterAttachKeys[i]] = name(0x150 + i * 0x10);
                set[CharacterAttachKeys[i] + "_required"] = b.Int(0x158 + i * 0x10) != 0 ? "1" : "0";
            }
            if (Plausible(b.Ptr(0x260))) notes.Add("BO4-only creature data at +0x260 has no BO3 key - left out");
            return new SupportBuild(N(b.Hash(0)), "character", "character", set, notes);
        }

        // ------------------------------------------------------------------ aitype (0xf00 read)
        // BO3's AIType (debug ELF) order with names as XHashes / script strings and BO4 inserts - placed by value on BO4's
        // spawner_bo3_robot_grunt_assault_mp and $default_aitype vs the user's BO3 rips of the same two (t7_aitype.gdt), every
        // set BO3 value found: +0x30 accuracy, +0x34 health, +0x38 primary weapons [4] (+0x58 count), +0x5c attachment chances,
        // +0x7c0 / +0x7c8 / +0x7d0 sidearm / melee / grenade weapon, +0x7d8 grenade ammo, +0x7e8 fire mode (BO3's option
        // order), +0x7ec / +0x7f0 burst min / max, +0x7f4 / +0x7f8 fire interval min / max (ms), +0x7fc team (1 allies, 2
        // axis), +0x800 species / +0x810 archetype (XHash), +0x820 BO4 sub-archetype (no BO3 key), +0x830 score type /
        // +0x838 shoot at tag / +0x83c aim at tag (script strings), +0x85c / +0x860 phys radius / height, +0x868 path enemy
        // fight dist .. +0x88c pain tolerance, +0x890 footstep table, +0x898 footstep script callback, +0x8a0 footstep FX
        // table, +0x8b0 engage dists, +0x8c0 quadrants, +0x8f8 movement type (XHash), +0x908 / +0x90c traversal factors,
        // +0x910 bools (ignore damage hit locations, ignore vortices, uses cover nodes, accurate fire, aggressive, hero,
        // mature gib, restricted gib), +0x928 procedural traversals, +0x92c shoot angle / close shoot angle / distance,
        // +0x938 cover offsets {x, y, yaw} x 6, +0x980 steering {8 floats} x 3, +0x9e0 can flank, +0x9e4 / +0x9e8 flanking,
        // +0x9ec demo lock-on, +0xa08 characters [8], +0xa50 behavior tree / asm / ast, +0xa68 default mapping table,
        // +0xa70 mapping tables [3], +0xa88 aim table, +0xa90 assassination bundle, +0xa98 AI vs AI melee bundles [5],
        // +0xac8 AI FX bundle, +0xd80 voice prefix, +0xda8 compass icon (XHash), +0xde8 validation required bones.
        // Not located (BO3 defaults kept): csvInclude, primaryWeaponType, banned attachments / allowed camos, fixed node,
        // pacifist, category, names, validationNoCosmeticBones. +0x920 BO4 traversal extents bundle has no BO3 key
        static readonly string[] AiCovers = { "Crouch", "Exposed", "Left", "Pillar", "Right", "Stand" };
        static readonly string[] AiSteering = { "Normal", "Slow", "Vignette" };
        static readonly string[] AiSteeringParams = { "TurnRate", "MaxTurnRateAngle", "SensorSize", "CollisionPenalty", "DodgingPenalty", "PenetrationPenalty", "SidednessChangingPenalty", "VelocityHysteresis" };
        static readonly string[] AiFireModes = { "fullauto", "burst", "singleshot" };

        string DescribeAiType(long header)
        {
            var b = Read(header, AiTypeSize);
            return (b.Hash(0x810) == 0 ? "" : N(b.Hash(0x810)) + ", ") + "health " + b.Int(0x34) + ", " + b.Int(0xa48) + " character" + (b.Int(0xa48) == 1 ? "" : "s");
        }

        SupportBuild BuildAiType(long header)
        {
            var b = Read(header, AiTypeSize);
            var notes = new List<string> { "weapons, characters, anim trees, tables and bundles are referenced by name - export them from their own lists" };
            Func<int, string> name = o => Plausible(b.Ptr(o)) ? PointedName(b.Ptr(o)) : "";
            Func<int, string> hashName = o => b.Hash(o) == 0 ? "" : N(b.Hash(o));
            Func<int, string> scr = o => { return b.Int(o) == 0 ? "" : ScrString(b, o) ?? ""; };
            // BO4 names some of these with their extension already (robot_soldier.ai_bt), others without
            Func<int, string, string> file = (o, ext) => { string n = name(o); return n.Length == 0 || n.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? n : n + ext; };
            Func<int, string> boolAt = o => b.Byte(o) != 0 ? "1" : "0";
            int team = b.Int(0x7fc), fire = b.Int(0x7e8), table = b.Int(0xa68);
            var set = new Dictionary<string, string>
            {
                { "archetype", hashName(0x810) }, { "type", hashName(0x800) }, { "movementtype", hashName(0x8f8) },
                { "team", team == 1 ? "allies" : team == 2 ? "axis" : team == 3 ? "team3" : "neutral" },
                { "accuracy", F(b.Float(0x30)) }, { "health", b.Int(0x34).ToString() },
                { "sidearm", name(0x7c0) }, { "meleeweapon", name(0x7c8) }, { "grenadeWeapon", name(0x7d0) }, { "grenadeAmmo", b.Int(0x7d8).ToString() },
                { "fireMode", fire >= 0 && fire < AiFireModes.Length ? AiFireModes[fire] : "fullauto" },
                { "burstCountMin", b.Int(0x7ec).ToString() }, { "burstCountMax", b.Int(0x7f0).ToString() },
                { "fireIntervalmin", Sec(b.Int(0x7f4)) }, { "fireIntervalmax", Sec(b.Int(0x7f8)) },
                { "scoretype", scr(0x830) }, { "shootAtTag", scr(0x838) }, { "aimAtTag", scr(0x83c) },
                { "physRadius", F(b.Float(0x85c)) }, { "physHeight", F(b.Float(0x860)) },
                { "pathEnemyFightDist", F(b.Float(0x868)) }, { "runAndGunDist", F(b.Float(0x86c)) }, { "faceenemyfightdist", F(b.Float(0x870)) },
                { "coversearchinterval", b.Int(0x874).ToString() }, { "newthreatdelay", b.Int(0x878).ToString() }, { "newpaindelay", b.Int(0x87c).ToString() },
                { "defaultGoalRadius", F(b.Float(0x880)) }, { "sightDistance", F(b.Float(0x888)) }, { "painTolerance", b.Int(0x88c).ToString() },
                { "footstepTable", name(0x890) }, { "footstepScriptCallback", b.Int(0x898) != 0 ? "1" : "0" },
                { "engageMinDist", F(b.Float(0x8b0)) }, { "engageMinFalloffDist", F(b.Float(0x8b4)) }, { "engageMaxDist", F(b.Float(0x8b8)) }, { "engageMaxFalloffDist", F(b.Float(0x8bc)) },
                { "frontQuadrantDegrees", F(b.Float(0x8c0)) }, { "backQuadrantDegrees", F(b.Float(0x8c4)) }, { "leftQuadrantDegrees", F(b.Float(0x8c8)) }, { "rightQuadrantDegrees", F(b.Float(0x8cc)) },
                { "favorTraversalFactor", F(b.Float(0x908)) }, { "favorSpecialTraversalFactor", F(b.Float(0x90c)) },
                { "ignoresDamageHitLocations", boolAt(0x910) }, { "ignoreVortex", boolAt(0x911) }, { "usesCovernodes", boolAt(0x912) }, { "accurateFire", boolAt(0x913) },
                { "aggressiveMode", boolAt(0x914) }, { "hero", boolAt(0x915) }, { "matureGib", boolAt(0x916) }, { "restrictedGib", boolAt(0x917) },
                { "proceduralTraversals", boolAt(0x928) },
                { "shootanglethreshold", F(b.Float(0x92c)) }, { "closeshootanglethreshold", F(b.Float(0x930)) }, { "closeshootangledistance", F(b.Float(0x934)) },
                { "canFlank", boolAt(0x9e0) }, { "flankingScoreScale", b.Int(0x9e4).ToString() }, { "flankingAngle", F(b.Float(0x9e8)) },
                { "demoLockOnHighlightDistance", F(b.Float(0x9ec)) },
                { "demoLockOnViewHeightOffset1", b.Int(0x9f0).ToString() }, { "demoLockOnViewPitchMin1", F(b.Float(0x9f4)) }, { "demoLockOnViewPitchMax1", F(b.Float(0x9f8)) },
                { "demoLockOnViewHeightOffset2", b.Int(0x9fc).ToString() }, { "demoLockOnViewPitchMin2", F(b.Float(0xa00)) }, { "demoLockOnViewPitchMax2", F(b.Float(0xa04)) },
                { "behaviorTreeName", file(0xa50, ".ai_bt") }, { "animStateMachineName", file(0xa58, ".ai_asm") }, { "animSelectorTableName", file(0xa60, ".ai_ast") },
                { "animMappingTableDefault", "table" + (table >= 0 && table < 3 ? table + 1 : 1) },
                { "animMappingTableName", file(0xa70, ".ai_am") }, { "animMappingTableName2", file(0xa78, ".ai_am") }, { "animMappingTableName3", file(0xa80, ".ai_am") },
                { "aimTable", SupportRef(Bo4AssetType.AimTable, b.Ptr(0xa88)) }, { "assassinationBundle", name(0xa90) }, { "aiFxBundle", name(0xac8) },
                { "voicePrefix", scr(0xd80) }, { "compassIcon", hashName(0xda8) },
            };
            for (int i = 0; i < 4; i++) set["primaryweapon" + (i + 1)] = name(0x38 + i * 8);
            for (int i = 0; i < 6; i++) set["primaryAttach" + (i + 1)] = F(b.Float(0x5c + i * 4));
            for (int i = 0; i < 5; i++) set["aivsaiMeleeBundle" + i] = name(0xa98 + i * 8);
            for (int i = 0; i < 8; i++) set["character" + (i + 1)] = SupportRef(Bo4AssetType.Character, b.Ptr(0xa08 + i * 8));
            for (int c = 0; c < AiCovers.Length; c++)
            {
                int o = 0x938 + c * 0xc;
                set["cover" + AiCovers[c] + "PosOffsetX"] = b.Int(o).ToString(); set["cover" + AiCovers[c] + "PosOffsetY"] = b.Int(o + 4).ToString();
                set["cover" + AiCovers[c] + "RotOffset"] = b.Int(o + 8).ToString();
            }
            for (int s = 0; s < AiSteering.Length; s++)
                for (int p = 0; p < AiSteeringParams.Length; p++) set["steering" + AiSteering[s] + AiSteeringParams[p]] = F(b.Float(0x980 + s * 0x20 + p * 4));
            var bones = new List<string>();
            for (int i = 0; i < 64; i++) { string bn = scr(0xde8 + i * 4); if (bn.Length == 0) break; bones.Add(bn); }
            if (bones.Count > 0) set["validationRequiredBones"] = string.Join("\\r\\n", bones);
            if (b.Hash(0x820) != 0 && N(b.Hash(0x820)) != "none") notes.Add("BO4 sub-archetype " + N(b.Hash(0x820)) + " has no BO3 key - left out");
            if (Plausible(b.Ptr(0x8a0))) notes.Add("footstep FX table " + name(0x8a0) + ": BO3's aitype.awi has no key for it (commented out) - left out");
            if (Plausible(b.Ptr(0x920))) notes.Add("BO4 traversal extents bundle " + name(0x920) + " has no BO3 key - left out");
            return new SupportBuild(N(b.Hash(0)), "aitype", "aitype", set, notes);
        }

        // ------------------------------------------------------------------ vehicle (0x1a40)
        // BO3's VehicleDef (debug ELF) order with names as XHashes / script strings and large BO4 inserts - placed by value on
        // 8 BO4 vehicles vs the user's BO3 rips of the same names (t7_vehicles.gdt: defaultvehicle_mp, misc_camera,
        // ai_tank_drone_mp, spawner_bo3_ai_tank_mp, heli_ai_mp, veh_dart_mp, vtol_supplydrop_mp, veh_bo3_mil_gunship_mp).
        // BO4 keeps bools as bytes, speeds in inches / s (GDT mph x 17.6), mantle angles as cos(angle / 2), the turret + 4
        // gunners as 0x30 slots {view limits, weapon XHash, clamp / lock / fire-from-camera}, sounds as 16-byte XHashes.
        // Keys BO4 doesn't have or that couldn't be placed (boost, compass flags, passengers, view resists, antennas,
        // dogfight, graphs, part of the nitrous block, tactical mode...) keep BO3's values - see VehicleKeeps
        public static readonly string[] VehicleLayout =
        {
            "type|10|e:type", "scriptVehicleType|14|s", "archetype|18|h", "scoretype|28|s", "playerDrivenVersion|2c|s",
            "nonstick|78|b", "remoteControl|79|b", "bulletDamage|7a|b", "armorPiercingDamage|7b|b", "grenadeDamage|7c|b", "projectileDamage|7d|b",
            "projectileSplashDamage|7e|b", "heavyExplosiveDamage|7f|b", "burnDamage|80|ib",
            "grenadeLaunchScale|84|f", "projectileLaunchScale|88|f", "explosiveLaunchScale|8c|f", "deathLaunchScale|90|f",
            "grenadeDamageMultiplier|a0|f", "projectileDamageMultiplier|a4|f", "explosiveDamageMultiplier|a8|f", "bulletDamageMultiplier|ac|f", "meleeDamageMultiplier|b0|f",
            "cameraMode|c0|eb:camera", "autoRecenterOnAccel|c2|b", "thirdPersonDriver|c3|b", "thirdPersonCameraPitchVehicleRelative|c9|b", "thirdPersonCameraHeightWorldRelative|ca|b",
            "thirdPersonCameraRange|cc|f", "thirdPersonCameraMinPitchClamp|d0|f", "thirdPersonCameraMaxPitchClamp|d4|f", "thirdPersonCameraHeightMin|d8|f", "thirdPersonCameraHeight|dc|f",
            "thirdPersonCameraPitchMin|e0|f", "thirdPersonCameraPitch|e4|f", "thirdPersonCameraDriveOnWallHeight|e8|f", "cameraAlwaysAutoCenter|ec|ib",
            "cameraAutoCenterLerpRate|f8|f", "cameraAutoCenterMaxLerpRate|fc|f", "lodNoCull|10a|b",
            "thirdPersonCameraSpringDistance|10c|f", "thirdPersonCameraSpringTime|110|f", "thirdPersonCameraHandbrakeTurnRateInc|114|f", "cameraRollFraction|118|f", "cameraTag|11c|s",
            "tagPlayerOffsetX|120|f", "tagPlayerOffsetY|124|f", "tagPlayerOffsetZ|128|f", "cameraMinFOV|12c|f", "cameraMaxFOV|130|f", "cameraMinFOVSpeed|134|f", "cameraMaxFOVSpeed|138|f",
            "blurMin|13c|f", "blurMax|140|f", "blurMinSpeed|144|f", "blurMaxSpeed|148|f", "blurInnerRadius|160|f", "blurOuterRadius|164|f",
            "killcamCollision|168|b", "killcamDist|16c|f", "killcamZDist|170|f", "killcamMinDist|174|f", "killcamZTargetOffset|178|f", "killcamFOV|17c|f",
            "killcamNearBlur|180|f", "killcamNearBlurStart|184|f", "killcamNearBlurEnd|188|f", "killcamFarBlur|18c|f", "killcamFarBlurStart|190|f", "killcamFarBlurEnd|194|f",
            "isDrivable|198|b", "seatSwitchOrder1|19c|i", "seatSwitchOrder2|1a0|i", "seatSwitchOrder3|1a4|i", "seatSwitchOrder4|1a8|i", "seatSwitchOrder5|1ac|i",
            "seatSwitchOrder6|1b0|i", "seatSwitchOrder7|1b4|i", "seatSwitchOrder8|1b8|i", "seatSwitchOrder9|1bc|i", "seatSwitchOrder10|1c0|i", "driverControlledGunPos|1c4|i",
            "enterRadiusDriver|1cc|f", "enterRadiusGunner1|1d0|f", "enterRadiusGunner2|1d4|f", "enterRadiusGunner3|1d8|f", "enterRadiusGunner4|1dc|f",
            "texureScrollScale|29c|f", "wheelRotRate|2a0|f", "extraWheelRotScale|2a4|f", "wheelChildTakesSteerYaw|2a8|b", "useHeliBoneControllers|2a9|b",
            "minSpeed|2ac|mph", "maxSpeed|2b0|mph", "defaultSpeed|2b4|mph", "maxSpeedVertical|2b8|mph", "accel|2bc|mph", "accelVertical|2c4|mph",
            "rotRate|2c8|f", "rotAccel|2cc|f", "angDampening|2d0|f", "maxAngVelocityPitch|2d4|f", "maxTorquePitch|2d8|f", "rotMomentum|2dc|f", "rotYawFromInput|2e0|b",
            "maxBodyPitch|2e4|f", "maxBodyRoll|2e8|f", "collisionDamage|2ec|f", "collisionSpeed|2f0|mph", "suspensionTravel|2f4|f", "aiSlidingTurn|2f8|b", "meleeAvoidance|2fc|b",
            "heliCollisionScalar|300|f", "viewPitchOffset|304|f", "viewInfluence|30c|f",
            "tiltFromAccelerationPitch|310|f", "tiltFromAccelerationRoll|314|f", "tiltFromDecelerationPitch|318|f", "tiltFromDecelerationRoll|31c|f",
            "tiltFromVelocityPitch|324|f", "tiltFromVelocityRoll|328|f", "tiltFromPreviousPitch|32c|f", "tiltFromPreviousRoll|330|f", "tiltSpeedPitch|334|f", "tiltSpeedRoll|338|f",
            "vehHelicopterHoverRadius|33c|f", "vehHelicopterHoverSpeed|340|mph", "vehHelicopterHoverAccel|344|mph",
            "turretHorizSpanLeft|e28|f", "turretHorizSpanRight|e2c|f", "turretVertSpanUp|e30|f", "turretVertSpanDown|e34|f", "turretWeapon|e38|h",
            "turretClampPlayerView|e4e|b", "turretLockTurretToPlayerView|e4f|b", "turretFireFromCamera|e50|ib",
            "gunnerWeapon|e68|h", "gunnerWeapon1|e98|h", "gunnerWeapon2|ec8|h", "gunnerWeapon3|ef8|h",
            "turretSpinSnd|10c0|h", "turretStopSnd|10d0|h", "jumpSnd|10e0|h", "doubleJumpSnd|10f0|h", "boostSnd|1100|h", "wallAttachSnd|1110|h", "wallDetachSnd|1120|h",
            "wheelRoadNoiseSnd|1130|h", "wheelSlidingSnd|1140|h", "wheelPeelingOutSnd|1150|h",
            "skidSpeedMin|1160|f", "skidSpeedMax|1164|f", "peelSpeedMax|116c|f", "futzSnd|1170|h", "futzBlend|1180|f", "soundDef|1188|p",
            "mantleAngleFront|11e4|mantle", "mantleAngleBack|11e8|mantle", "mantleAngleLeft|11ec|mantle", "mantleAngleRight|11f0|mantle",
            "extraWheelLeft1|11f4|s", "extraWheelRight1|11f8|s", "extraWheelLeft2|11fc|s", "extraWheelRight2|1200|s",
            "rotorArmFrontLeft|1204|s", "rotorArmFrontRight|1208|s", "rotorArmBackLeft|120c|s", "rotorArmBackRight|1210|s",
            "rotorArmFlapType1|1214|i", "rotorArmFlapType2|1218|i", "rotorArmFlapType3|121c|i", "rotorArmFlapType4|1220|i",
            "rotorArmFlapType5|1224|i", "rotorArmFlapType6|1228|i", "rotorArmFlapType7|122c|i", "rotorArmFlapType8|1230|i",
            "rotorArmFlapInf1|1234|f", "rotorArmFlapInf2|1238|f", "rotorArmFlapInf3|123c|f", "rotorArmFlapInf4|1240|f",
            "rotorArmFlapInf5|1244|f", "rotorArmFlapInf6|1248|f", "rotorArmFlapInf7|124c|f", "rotorArmFlapInf8|1250|f",
            "driverHideTag1|1254|s", "driverOtherHideTag1|1258|s", "driverOtherHideTag2|125c|s", "driverOtherHideTag3|1260|s", "driverOtherHideTag4|1264|s",
            "mod0|1268|p", "mod1|1270|p", "mod2|1278|p", "mod3|1280|p", "tag0|1288|s", "tag1|128c|s", "tag2|1290|s", "tag3|1294|s",
            "dmod0|1298|p", "dmod1|12a0|p", "dmod2|12a8|p", "dmod3|12b0|p", "dtag0|12b8|s", "dtag1|12bc|s", "dtag2|12c0|s", "dtag3|12c4|s",
            "targetingImmuneSpecialty|12d0|perk", "targetTag1|12d4|s", "targetTag2|12d8|s", "targetTag3|12dc|s", "targetTag4|12e0|s",
            "aimAssistMinsX|12e4|f", "aimAssistMinsY|12e8|f", "aimAssistMinsZ|12ec|f", "aimAssistMaxsX|12f0|f", "aimAssistMaxsY|12f4|f", "aimAssistMaxsZ|12f8|f",
            "tracerOffsetForward|12fc|f", "tracerOffsetUp|1300|f",
            "worldModel|1308|p", "viewModel|1310|p", "deathModel|1318|p", "enemyModel|1320|p", "modelSwapDelay|1328|f",
            "exhaustFx|1330|fx", "exhaustFxTag1|1338|s", "exhaustFxTag2|133c|s", "surfaceFx|1360|p",
            "deathFxName|13a0|fx", "deathFxTag|13a8|s", "deathFxSound|13b0|h",
            "lightFxName1|1408|fx", "lightFxName2|1410|fx", "lightFxName3|1418|fx", "lightFxName4|1420|fx",
            "lightFxTag1|1428|s", "lightFxTag2|142c|s", "lightFxTag3|1430|s", "lightFxTag4|1434|s",
            "radiusDamageMin|14c8|f", "radiusDamageMax|14cc|f", "radiusDamageRadius|14d0|f", "shootShock|14d8|pn",
            "deathQuakeScale|14e0|f", "deathQuakeDuration|14e4|f", "deathQuakeRadius|14e8|f",
            "rumbleType|14f8|pn", "rumbleScale|1500|f", "rumbleDuration|1504|f", "rumbleRadius|1508|f", "rumbleBaseTime|150c|f", "rumbleAdditionalTime|1510|f",
            "healthDefault|1514|i", "team|1520|team", "compassIcon|1540|p", "compassScale|1550|f",
            "steerAxis|1558|c", "gasAxis|1568|c", "gasButton|1578|c", "reverseBrakeButton|1588|c", "handBrakeButton|1598|c", "attackButton|15a8|c",
            "attackSecondaryButton|15b8|c", "boostButton|15c8|c", "moveUpButton|1608|c", "moveDownButton|1618|c", "switchSeatButton|1648|c",
            "isNitrous|1688|ib", "radius|16a0|f", "minHeight|16a4|f", "maxHeight|16a8|f",
            "lightCollisionSpeed|16ac|f", "lightCollisionRumble|16b0|pn", "heavyCollisionSpeed|16b8|f", "heavyCollisionRumble|16c0|pn", "jumpLandingRumble|16c8|pn",
            "noDirectionalDamage|16d0|b", "fakeBodyStabilizer|16d1|b", "turnInPlace|16d2|b", "alwaysDriveForward|16d3|b", "smallVehicleCollision|16d4|ib",
            "vehHelicopterBoundsRadius|16dc|f", "vehHelicopterDecelerationFwd|16e0|f", "vehHelicopterDecelerationSide|16e4|f", "vehHelicopterDecelerationUp|16e8|f",
            "vehHelicopterTiltFromControllerAxes|16ec|f", "vehHelicopterPitchFromLookAxis|16f0|ib", "vehHelicopterTiltFromFwdAndYaw|16f8|f",
            "vehHelicopterTiltFromFwdAndYaw_VelAtMaxTilt|16fc|f", "vehHelicopterTiltMomentum|1708|f",
            "vehHelicopterJitterMinTime|170c|f", "vehHelicopterJitterMaxTime|1710|f",
            "vehHelicopterJitterMinAccelForward|1714|f", "vehHelicopterJitterMinAccelRight|1718|f", "vehHelicopterJitterMinAccelUp|171c|f",
            "vehHelicopterJitterMaxAccelForward|1720|f", "vehHelicopterJitterMaxAccelRight|1724|f", "vehHelicopterJitterMaxAccelUp|1728|f",
            "vehHelicopterJitterVelocityThreshold|172c|f", "vehHelicopterJitterTiltPitchScale|1730|f", "vehHelicopterJitterTiltRollScale|1734|f",
            "vehHelicopterFlapRotor|1738|b", "vehHelicopterQuadRotor|1739|b", "vehHelicopterAccelTwardsView|173a|b", "vehHelicopterAccelTwardsViewWhenFiring|173b|b",
            "maxRotorRotationSpeed|173c|f", "idleRotorRotationSpeed|1740|f", "rotorArmRotateAroundY|1744|b", "maxRotorArmMovementAngle|1748|f", "maxRotorArmRotationAngle|174c|f",
            "vehHelicopterMaintainHeight|1770|b", "vehHelicopterMaintainMaxHeight|1774|b", "vehHelicopterMaintainHeightLimit|1778|f", "vehHelicopterMaintainHeightAccel|177c|f",
            "vehHelicopterMaintainHeightMinimum|1780|f", "vehHelicopterMaintainHeightMaximum|1784|f", "vehHelicopterMaintainCeilingMinimum|1788|f",
            "joltVehicle|178c|b", "joltVehicleDriver|178d|b", "joltMaxTime|1790|f", "joltTime|1794|f", "joltWaves|1798|f", "joltIntensity|179c|f",
            "nitrous_reverse_scale|17a0|f", "nitrous_steer_angle_max|17a4|f", "nitrous_steer_angle_speed_scale|17a8|f", "nitrous_steer_speed|17ac|f",
            "nitrous_wheel_radius|17b8|f", "nitrous_susp_spring_k|17bc|f", "nitrous_susp_damp_k|17c0|f", "nitrous_susp_adj|17c4|f", "nitrous_susp_hard_limit|17c8|f",
            "nitrous_susp_min_height|17cc|f", "nitrous_tire_fric|17d8|f", "nitrous_tire_fric_hand_brake_fwd|17dc|f", "nitrous_tire_fric_hand_brake_side|17e0|f",
            "nitrous_roll_stability|1834|f", "nitrous_pitch_stability|1838|f", "nitrous_roll_resistance|183c|f", "nitrous_yaw_resistance|1840|f", "nitrous_upright_strength|1844|f",
            "nitrous_tire_damp_coast|184c|f", "nitrous_tire_damp_brake|1850|f", "nitrous_tire_damp_hand|1854|f", "autoHandbrakeMinSpeed|1858|mph", "nitrous_max_climb_angle|185c|f",
            "nitrous_hand_brake_slide_time|1860|f", "nitrous_brake_to_reverse_time|1864|f",
            "nitrous_hover_trace_start_offset|1868|f", "nitrous_hover_trace_length_from_ground|186c|f", "nitrous_hover_trace_length_from_wall|1870|f",
            "nitrous_hover_to_wall_gravity_scale|1874|f", "nitrous_hover_to_wall_upright_strength_multiplier|1878|f", "nitrous_hover_to_wall_gravity_lerp_rate|187c|f",
            "nitrous_hover_to_ground_gravity_lerp_rate|1880|f", "nitrous_hover_to_ground_upright_strength_multiplier|1884|f",
            "nitrous_hover_min_speed_to_apply_brakes|1888|f", "nitrous_hover_brake_scale_factor|188c|f", "nitrous_traction_type|1890|e:traction",
            "nitrous_bbox_min_x|18a0|f", "nitrous_bbox_min_y|18a4|f", "nitrous_bbox_min_z|18a8|f", "nitrous_bbox_max_x|18ac|f", "nitrous_bbox_max_y|18b0|f", "nitrous_bbox_max_z|18b4|f",
            "nitrous_mass_center_offset_x|18b8|f", "nitrous_mass_center_offset_y|18bc|f", "nitrous_mass_center_offset_z|18c0|f",
            "nitrous_buoyancybox_min_x|18c4|f", "nitrous_buoyancybox_min_y|18c8|f", "nitrous_buoyancybox_min_z|18cc|f",
            "nitrous_buoyancybox_max_x|18d0|f", "nitrous_buoyancybox_max_y|18d4|f", "nitrous_buoyancybox_max_z|18d8|f",
            "nitrous_water_speed_max|18dc|mph", "nitrous_water_accel_max|18e0|f", "nitrous_water_turn_accel|18e4|f", "nitrous_boat_ebrake_power|18e8|f",
            "nitrous_boat_motor_offset_x|1904|f", "nitrous_boat_motor_offset_y|1908|f", "nitrous_boat_motor_offset_z|190c|f",
            "nitrous_boat_speed_rise|1910|f", "nitrous_boat_speed_tilt|1914|f", "nitrous_boat_side_fric|1918|f", "nitrous_boat_forward_fric|191c|f",
            "nitrous_boat_vertical_fric|1924|f", "nitrous_motorcycle_max_lean|1928|f", "nitrous_jump_force|192c|f", "nitrous_jump_force_in_air|1930|f",
            "nitrous_jump_force_from_wall_max|1944|f", "nitrous_jump_force_from_wall_extra_z|1948|f", "nitrous_jump_gravity_scale_upwards|194c|f",
            "nitrous_jump_gravity_scale_transition_z|1950|f", "nitrous_jump_gravity_scale_downwards|1954|f", "nitrous_jump_from_wall_stick_angle|1958|f",
            "nitrous_jumps_require_button_release|195c|b", "nitrous_drive_on_walls|195d|b", "nitrous_charge_jump|195e|b",
            "nitrous_linear_drag_scale|1960|f", "nitrous_angular_drag_scale|1964|f", "nitrous_gravity_scale|1968|f",
            "doFootSteps|1970|b", "ignoreVortex|1971|b", "isSentient|1972|b", "isPathfinder|1973|b",
            "scriptbundlesettings|1988|p", "vehicleridersbundle|1990|p", "vehicleridersrobotbundle|1998|p", "assassinationBundle|19a0|p",
            "animStateMachineName|19b8|p", "animSelectorTableName|19c0|p", "animMappingTableName|19c8|p",
            "vehicleFootstepTable|19d8|p", "vehicleFootstepFXTable|19e0|sfx", "destructibleDef|19e8|p",
        };
        // not in BO4's vehicle or not placeable from the anchors (their BO4 bytes disagree with BO3's or are all-default)
        static readonly string[] VehicleKeeps =
        {
            "category", "peelSpeedMin", "thirdPersonUseVehicleRoll", "aiJumpingTraversal", "seatSwitchOrder11", "numberOfSeats", "numberOfGunners",
            "turretHorizResistLeft", "turretHorizResistRight", "turretVertResistUp", "turretVertResistDown",
            "boostAccelMultiplier", "boostDuration", "boostDurationMin", "boostRecoveryScalar", "boostSpeedIncrease",
            "addToCompass", "addToCompassEnemy", "addToCompassEnemyFiring", "compassIconTag", "lightFx_numslots",
            "steerGraph", "accelGraph", "noButtonAutoRemap", "isFourWheelSteering", "enableMiddleWheelSteering", "useCollmap",
            "animType", "animSet", "scriptedAnimationEntry", "csvInclude", "customFloat0", "customFloat1", "customFloat2", "customBool0", "customBool1", "customBool2",
            "tacticalModeIcon", "tacticalModeHeight", "nitrous_body_mass", "nitrous_tire_fric_assist", "nitrous_tire_fric_assist_threshold",
            "nitrous_tire_fric_load_factor_min", "nitrous_tire_fric_load_factor_max", "nitrous_hand_brake_fake_rotation_force", "nitrous_hand_brake_redirect_force",
            "nitrous_wheel_offset_x", "nitrous_wheel_offset_y", "nitrous_wheel_offset_z", "nitrous_water_turn_speed_max", "nitrous_jump_force_from_wall",
            "vehHelicopterDogfightRollRate", "vehHelicopterDogfightLocalOffsetForward", "vehHelicopterDogfightLocalOffsetRight", "vehHelicopterDogfightLocalOffsetUp",
            "vehHelicopterDogfightVelocityOffsetScalar", "vehHelicopterDogfightOvershootScalar", "vehHelicopterDogfightDesiredLocationLerpRate",
            "vehHelicopterDogfightSpeedFalloffDistance", "vehHelicopterDogfightSpeedFalloffDistanceExponent", "vehHelicopterDogfightControlLeewayAngle",
            "vehHelicopterDogfightFocusDampingAngle", "vehHelicopterDogfightFocusDampingAngleExponent", "vehHelicopterDogfightFocusAngleDeltaMaxRoll",
            "vehHelicopterDogfightCameraShakeScalar", "vehHelicopterDogfightCameraOffsetForward", "vehHelicopterDogfightCameraOffsetRight",
            "vehHelicopterDogfightCameraOffsetUp", "vehHelicopterDogfightCameraLerpTime",
            "antenna1SpringK", "antenna1Damp", "antenna1Length", "antenna1Gravity", "useAntenna1XAxis", "antenna2SpringK", "antenna2Damp", "antenna2Length", "antenna2Gravity", "useAntenna2XAxis",
            "antenna3SpringK", "antenna3Damp", "antenna3Length", "antenna3Gravity", "useAntenna3XAxis", "antenna4SpringK", "antenna4Damp", "antenna4Length", "antenna4Gravity", "useAntenna4XAxis",
            "passenger1HorizSpanLeft", "passenger1HorizSpanRight", "passenger1VertSpanUp", "passenger1VertSpanDown", "passenger2HorizSpanLeft", "passenger2HorizSpanRight", "passenger2VertSpanUp", "passenger2VertSpanDown",
            "passenger3HorizSpanLeft", "passenger3HorizSpanRight", "passenger3VertSpanUp", "passenger3VertSpanDown", "passenger4HorizSpanLeft", "passenger4HorizSpanRight", "passenger4VertSpanUp", "passenger4VertSpanDown",
            "passenger5HorizSpanLeft", "passenger5HorizSpanRight", "passenger5VertSpanUp", "passenger5VertSpanDown", "passenger6HorizSpanLeft", "passenger6HorizSpanRight", "passenger6VertSpanUp", "passenger6VertSpanDown",
        };
        public static readonly Dictionary<string, string[]> VehicleEnums = new Dictionary<string, string[]>
        {
            { "type", new[] { "4 wheel", "motorcycle", "tank", "plane", "boat", "artillery", "helicopter" } },
            { "camera", new[] { "chase", "first", "view", "strafe", "horse", "oldtank", "hover", "vtol", "quadtank" } },
            { "traction", new[] { "TRACTION_TYPE_FRONT", "TRACTION_TYPE_BACK", "TRACTION_TYPE_ALL_WD" } },
        };
        // BO4 perk ids of the four targeting perks BO3's combo offers (171 = none)
        static readonly Dictionary<int, string> VehiclePerks = new Dictionary<int, string>
        {
            { 67, "specialty_nottargetedbyairsupport" }, { 68, "specialty_nottargetedbyaitank" }, { 69, "specialty_nottargetedbyraps" },
        };

        string DescribeVehicle(long header)
        {
            var b = Read(header, VehicleSize);
            int t = b.Int(0x10);
            var types = VehicleEnums["type"];
            return (t >= 0 && t < types.Length ? types[t] : "type " + t) + ", health " + b.Int(0x1514) + (Plausible(b.Ptr(0x1308)) ? ", " + PointedName(b.Ptr(0x1308)) : "");
        }

        SupportBuild BuildVehicle(long header)
        {
            var b = Read(header, VehicleSize);
            var notes = new List<string> { "models, weapons, sound / FX defs, bundles and anim tables are referenced by name - export them from their own lists" };
            var set = new Dictionary<string, string> { { "configstringFileType", "VEHICLEFILE" } };
            foreach (var row in VehicleLayout)
            {
                var p = row.Split('|'); int o = Convert.ToInt32(p[1], 16); string kind = p[2], v;
                switch (kind)
                {
                    case "f": v = F(b.Float(o)); break;
                    case "mph": v = F(b.Float(o) / 17.6f); break;
                    case "i": v = b.Int(o).ToString(); break;
                    case "ib": v = b.Int(o) != 0 ? "1" : "0"; break;
                    case "b": v = b.Byte(o) != 0 ? "1" : "0"; break;
                    case "s": { v = b.Int(o) == 0 ? "" : ScrString(b, o) ?? ""; break; }
                    case "h": v = b.Hash(o) == 0 ? "" : N(b.Hash(o)); break;
                    case "p": v = Plausible(b.Ptr(o)) ? PointedName(b.Ptr(o)) : ""; break;
                    case "sfx": v = Plausible(b.Ptr(o)) ? SurfaceFxTableName(PointedName(b.Ptr(o))) : ""; break; // a surface FX table: always _t8
                    // shell shock / rumble: BO4 points the unset ones at a nameless default
                    case "pn": { long q = b.Ptr(o); long h = Plausible(q) ? Read(q, 8).Hash(0) : 0; v = (h & 0xFFFFFFFFL) == 0 ? "" : N(h); break; }
                    case "fx": v = EntityFxPath(b.Ptr(o)); break;
                    case "c": v = Plausible(b.Ptr(o)) ? CString(b.Ptr(o)) : ""; break;
                    case "mantle": v = F((float)Math.Round(2 * Math.Acos(Math.Max(-1f, Math.Min(1f, b.Float(o)))) * 180 / Math.PI, 3)); break;
                    case "perk": { int k = b.Int(o); string n; v = VehiclePerks.TryGetValue(k, out n) ? n : "none"; if (k != 171 && n == null) notes.Add("BO4 targeting perk " + k + " has no BO3 option - written as none"); break; }
                    case "team": { int t = b.Int(o); v = t == 1 ? "allies" : t == 2 ? "axis" : t == 3 ? "team3" : "neutral"; break; }
                    default:
                    {
                        var opts = VehicleEnums[kind.Substring(kind.IndexOf(':') + 1)]; int e = kind.StartsWith("eb") ? b.Byte(o) : b.Int(o);
                        if (e >= 0 && e < opts.Length) v = opts[e]; else { v = opts[0]; notes.Add("BO4 " + p[0] + " " + e + " has no BO3 option - written as " + opts[0]); }
                        break;
                    }
                }
                set[p[0]] = v;
            }
            return new SupportBuild(N(b.Hash(0)), "vehicle", "vehicle", set, notes) { Bo3Keeps = VehicleKeeps };
        }

        // ------------------------------------------------------------------ vehicle FX / sound defs
        // GDT key suffix per surface type (the .awi's names; paper, plastic, cushion, fruit, player, tallgrass, riotshield have none)
        static readonly string[] VehicleSurfaceKeys = { "Default", "Bark", "Brick", "Carpet", "Cloth", "Concrete", "Dirt", "Flesh", "Foliage", "Glass",
            "Grass", "Gravel", "Ice", "Metal", "Mud", null, "Plaster", "Rock", "Sand", "Snow", "Water", "Wood", "Asphalt", "Ceramic", null, "Rubber",
            null, null, "PaintedMetal", null, null, null, "MetalThin", "MetalHollow", "MetalCatwalk", "MetalCar", "GlassCar", "GlassBulletproof", "WaterShallow", "BodyArmor" };
        static readonly string[] VehicleFxTypes = { "nitrous", "ground", "aircraft", "boat", "tank" };

        // BO3's VehicleFxDef after the 16-byte name (checked on default_vehiclefx_definition vs BO3's: every surface it sets):
        // +0x10 csvInclude (always none in BO4 - BO3's same-name def's kept), +0x18 type, +0x20 / +0x160 / +0x2a0 tread / peel /
        // skid effect per surface [40]
        string DescribeVehicleFxDef(long header)
        {
            var b = Read(header, VehicleFxDefSize);
            int t = b.Int(0x18);
            return (t >= 0 && t < VehicleFxTypes.Length ? VehicleFxTypes[t] : "type " + t) + ", " + Enumerable.Range(0, 120).Count(i => Plausible(b.Ptr(0x20 + i * 8))) + " effects";
        }

        SupportBuild BuildVehicleFxDef(long header)
        {
            var b = Read(header, VehicleFxDefSize);
            int t = b.Int(0x18);
            var set = new Dictionary<string, string> { { "configstringFileType", "VEHICLEFXDEF" }, { "type", t >= 0 && t < VehicleFxTypes.Length ? VehicleFxTypes[t] : "nitrous" } };
            var kinds = new[] { "treadFx", "peelFx", "skidFx" };
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < VehicleSurfaceKeys.Length; i++)
                    if (VehicleSurfaceKeys[i] != null) set[kinds[k] + VehicleSurfaceKeys[i]] = EntityFxPath(b.Ptr(0x20 + k * 0x140 + i * 8));
            return new SupportBuild(N(b.Hash(0)), "vehiclefxdef", "vehicle FX def", set, new List<string> { "effects are referenced by path - export them from the Effects list" }) { Bo3Keeps = new[] { "csvInclude" } };
        }

        // BO3's VehicleSoundDef with aliases as 16-byte XHashes (placed on veh_amws_mp / veh_vtol_mothership vs the user's BO3
        // rips): +0x10 engine {simple, rpms, torque, braking, +0x24 load fade in / out, +0x34 load volume range, +0x44 load
        // scale ..., +0x60 on-load sounds [5] / +0x150 off-load [5] of {alias, fade in start / end, fade out start / end, pitch
        // ref, vol min / max} 0x30 each, +0x240 gear count, +0x244 loop last gear, +0x260 gears {min, max rpm, ratio} (first
        // 10), +0x328 use audio max speed, +0x32c audio max speed, +0x330 / +0x350 idle / move sound {alias, start / end
        // speed, start / end pitch}, +0x370 offload {alias, start / end pitch}}, +0x388 engine graph (string), +0x398 drive-by
        // radius primary / secondary, +0x3a0 drive-by sounds [40] {apex, alias} 0x18 (20 primary, 20 secondary), +0x760
        // aircraft presets [20] {name, vols, pitches, axes} 0x28, +0xa80 aircraft sounds [20] {preset name, preset, alias, tag}
        // 0x28, +0xda0 surface sounds [40]
        string DescribeVehicleSoundDef(long header)
        {
            var b = Read(header, VehicleSoundDefSize);
            return b.Hash(0x330) != 0 ? "idle " + N(b.Hash(0x330)) : b.Hash(0x60) != 0 ? "engine " + N(b.Hash(0x60)) : "";
        }

        SupportBuild BuildVehicleSoundDef(long header)
        {
            var b = Read(header, VehicleSoundDefSize);
            Func<int, string> alias = o => b.Hash(o) == 0 ? "" : N(b.Hash(o));
            Func<int, string> str = o => Plausible(b.Ptr(o)) ? CString(b.Ptr(o)) : "";
            Func<int, string> boolAt = o => b.Byte(o) != 0 ? "1" : "0";
            var set = new Dictionary<string, string>
            {
                { "configstringFileType", "VEHICLESOUNDDEF" }, { "simpleEngine", boolAt(0x10) },
                { "idleRpms", F(b.Float(0x14)) }, { "maxRpms", F(b.Float(0x18)) }, { "maxTorque", F(b.Float(0x1c)) }, { "brakingCoeff", F(b.Float(0x20)) },
                { "onLoadFadeInStart", F(b.Float(0x24)) }, { "onLoadFadeInEnd", F(b.Float(0x28)) }, { "offLoadFadeOutStart", F(b.Float(0x2c)) }, { "offLoadFadeOutEnd", F(b.Float(0x30)) },
                { "onLoadMin", F(b.Float(0x34)) }, { "onLoadMax", F(b.Float(0x38)) }, { "offLoadMin", F(b.Float(0x3c)) }, { "offLoadMax", F(b.Float(0x40)) },
                { "loadScale", F(b.Float(0x44)) }, { "loadSmooting", F(b.Float(0x48)) }, { "throttleLag", F(b.Float(0x4c)) }, { "pitchScale", F(b.Float(0x50)) },
                { "rpmSmoothing", F(b.Float(0x54)) }, { "differentialRatio", F(b.Float(0x58)) },
                { "numGears", b.Int(0x240).ToString() }, { "loopLastGear", boolAt(0x244) },
                { "use_audio_max_speed", boolAt(0x328) }, { "audio_max_speed", F(b.Float(0x32c)) },
                { "eng_idle_snd_name", alias(0x330) }, { "eng_idle_start_speed", F(b.Float(0x340)) }, { "eng_idle_end_speed", F(b.Float(0x344)) },
                { "eng_idle_start_pitch", F(b.Float(0x348)) }, { "eng_idle_end_pitch", F(b.Float(0x34c)) },
                { "eng_move_snd_name", alias(0x350) }, { "eng_move_start_speed", F(b.Float(0x360)) }, { "eng_move_end_speed", F(b.Float(0x364)) },
                { "eng_move_start_pitch", F(b.Float(0x368)) }, { "eng_move_end_pitch", F(b.Float(0x36c)) },
                { "eng_offload_snd_name", alias(0x370) }, { "eng_offload_start_pitch", F(b.Float(0x380)) }, { "eng_offload_end_pitch", F(b.Float(0x384)) },
                { "engineGraph", str(0x388) },
                { "p_drive_by_sound_radius", F(b.Float(0x398)) }, { "s_drive_by_sound_radius", F(b.Float(0x39c)) },
            };
            foreach (var load in new[] { "on", "off" })
                for (int i = 0; i < 5; i++)
                {
                    int o = (load == "on" ? 0x60 : 0x150) + i * 0x30;
                    string p = load + "_engsnd_";
                    set[p + "name" + i] = alias(o);
                    set[p + "fade_in_start" + i] = F(b.Float(o + 0x10)); set[p + "fade_in_end" + i] = F(b.Float(o + 0x14));
                    set[p + "fade_out_start" + i] = F(b.Float(o + 0x18)); set[p + "fade_out_end" + i] = F(b.Float(o + 0x1c));
                    set[p + "pitch_ref" + i] = F(b.Float(o + 0x20)); set[p + "vol_min" + i] = F(b.Float(o + 0x24)); set[p + "vol_max" + i] = F(b.Float(o + 0x28));
                }
            for (int i = 0; i < 10; i++)
            {
                set["gear_min_rpm" + i] = F(b.Float(0x260 + i * 0xc)); set["gear_max_rpm" + i] = F(b.Float(0x264 + i * 0xc)); set["gear_ratio" + i] = F(b.Float(0x268 + i * 0xc));
            }
            for (int i = 0; i < 40; i++)
            {
                string p = i < 20 ? "p_" : "s_"; int k = i % 20, o = 0x3a0 + i * 0x18;
                set[p + "drive_by_sound_name" + k] = alias(o + 8); set[p + "drive_by_sound_apex" + k] = b.Int(o).ToString();
            }
            for (int i = 0; i < 20; i++)
            {
                int o = 0x760 + i * 0x28;
                set["preset_name" + i] = str(o);
                set["max_speed_vol" + i] = b.Int(o + 8).ToString(); set["min_vol" + i] = F(b.Float(o + 0xc)); set["max_vol" + i] = F(b.Float(o + 0x10));
                set["max_speed_pitch" + i] = b.Int(o + 0x14).ToString(); set["min_pitch" + i] = F(b.Float(o + 0x18)); set["max_pitch" + i] = F(b.Float(o + 0x1c));
                set["axis_x" + i] = boolAt(o + 0x20); set["axis_y" + i] = boolAt(o + 0x21); set["axis_z" + i] = boolAt(o + 0x22);
                int s = 0xa80 + i * 0x28;
                string selected = str(s);
                set["preset_selected" + i] = selected.Length == 0 ? "None" : selected;
                set["alias" + i] = alias(s + 0x10);
                set["tag" + i] = b.Int(s + 0x20) == 0 ? "" : ScrString(b, s + 0x20) ?? "";
            }
            for (int i = 0; i < VehicleSurfaceKeys.Length; i++) if (VehicleSurfaceKeys[i] != null) set["surfaceSound" + VehicleSurfaceKeys[i]] = alias(0xda0 + i * 0x10);
            return new SupportBuild(N(b.Hash(0)), "vehiclesounddef", "vehicle sound def", set, new List<string>());
        }

        // ------------------------------------------------------------------ player FX table (0xa8)
        // BO3's PlayerFXTable reordered, after the 16-byte name - placed on BO4's mp_playerfx vs BO3's stock one: +0x10
        // footstep, +0x18 footstepTracker, +0x20 land, +0x28 BO4-only (Blackout's player_parachute_land), +0x30 jumpStart,
        // +0x38 leapStart (both player_jump_start as BO3's), +0x40..+0x68 six slots empty in every BO4 table (BO3's
        // doubleJumpStart / slideLeftKnee / slideRightKnee are among them - written as none), +0x70 slideLeftFoot, +0x78
        // playerJetEMP (MP only, as BO3), +0x80 underWaterBreathing, +0x88..+0xa0 splash small / med / large / massive
        // (BO3's effects). BO4 has no wallrun / jetpack: wallRunHand, playerJet, playerJetWeak stay none
        string DescribePlayerFxTable(long header)
        {
            var b = Read(header, PlayerFxTableSize);
            return "footstep " + (Plausible(b.Ptr(0x10)) ? PointedName(b.Ptr(0x10)) : "none");
        }

        SupportBuild BuildPlayerFxTable(long header)
        {
            var b = Read(header, PlayerFxTableSize);
            Func<int, string> table = o => Plausible(b.Ptr(o)) ? SurfaceFxTableName(PointedName(b.Ptr(o))) : "";
            var set = new Dictionary<string, string>
            {
                { "footstep", table(0x10) }, { "footstepTracker", table(0x18) }, { "land", table(0x20) },
                { "jumpStart", table(0x30) }, { "leapStart", table(0x38) }, { "doubleJumpStart", "" }, { "slideLeftKnee", "" }, { "slideRightKnee", "" },
                { "slideLeftFoot", table(0x70) },
                { "wallRunHand", "" }, { "playerJet", "" }, { "playerJetWeak", "" }, { "playerJetEMP", EntityFxPath(b.Ptr(0x78)) },
                { "underWaterBreathing", EntityFxPath(b.Ptr(0x80)) },
                { "splashSmall", EntityFxPath(b.Ptr(0x88)) }, { "splashMed", EntityFxPath(b.Ptr(0x90)) },
                { "splashLarge", EntityFxPath(b.Ptr(0x98)) }, { "splashMassive", EntityFxPath(b.Ptr(0xa0)) },
            };
            var notes = new List<string> { "surface FX tables are referenced by BO4 name and effects by path - export them from their own lists" };
            if (Plausible(b.Ptr(0x28))) notes.Add("BO4-only surface FX table " + table(0x28) + " (+0x28, Blackout's parachute land) has no BO3 key - left out");
            if (!AllZero(b, 0x40, 0x70)) notes.Add("BO4 data in +0x40..+0x6f (doubleJumpStart / slide knees are there, order unknown) isn't placed - written as none");
            return new SupportBuild(N(b.Hash(0)), "playerfxtable", "player FX table", set, notes);
        }

        // ------------------------------------------------------------------ player sounds table (0xbc0)
        // BO3's PlayerSoundsTable with aliases as 16-byte XHashes, placed on BO4's mp_playersounds vs BO3's stock one (every
        // named value lands on BO3's key). First person: +0x10 fallImpact surface sounds [3], +0x28 traverseImpact aliases
        // [3], +0x58 waterImpact [3] (BO4 keeps 3 speeds: base, slow, fast - BO3's 5 / no wallrunImpact), +0x88 traverse [22]
        // (the .awi's order), +0x1e8 playerMovementSounds [61], +0x5b8 surface sounds [8]. Third person the same from +0x5f8:
        // fall [3], +0x610 traverseImpact (one), +0x620 water [3], +0x650 traverse [22], +0x7b0 movement [61], +0xb80
        // surface [8]. Movement vs BO3's PlayerMovementSounds enum: 0-25 the same, 26-34 are 9 of BO3's 12 juke / sprint /
        // wallrun energy (all empty in BO4 - order unknown), 35-44 = BO3 38-47, 45 BO4-only, 46-57 = BO3 48-59, 58-60
        // BO4-only. Surface vs PlayerMovementSurfaceSounds: jump, leap, slide start / loop / end, BO4-only, to prone,
        // prone to crouch (the 7 wallrun ones dropped)
        static readonly string[] PlayerMovementKeys = {
            "jetpackStart", "jetpackStartFull", "jetpackLoop", "jetpackEnd", "jetpackExhausted", "jetpackStartEmp", "jetpackStartFullEmp",
            "jetpackLoopEmp", "jetpackEndEmp", "jetpackExhaustedEmp", "jetpackEnergyEmpty", "jetpackDisabled", "jetpackQuietStart",
            "jetpackQuietStartFull", "jetpackQuietLoop", "jetpackQuietEnd", "jetpackQuietExhausted", "jetpackQuietStartEmp",
            "jetpackQuietStartFullEmp", "jetpackQuietLoopEmp", "jetpackQuietEndEmp", "jetpackQuietExhaustedEmp", "jetpackQuietEnergyEmpty",
            "jetpackQuietDisabled", "fallWind", "fallDamage", "jukeStart", "jukeLoop", "jukeEnd", "sprintEnergyStart", "sprintEnergyLoop",
            "sprintEnergyEnd", "wallrunEnergyStart", "wallrunEnergyEnd", "wallrunEnergyLoop", "wallrunQuietEnergyStart", "wallrunQuietEnergyEnd",
            "wallrunQuietEnergyLoop", "slideEnergyStart", "slideEnergyStartQuiet", "slideEnergyEmpStart", "slideEnergyEmpStartQuiet",
            "swimStart", "swimEnd", "underWaterStart", "underWaterEnd", "treadLoop", "underWaterLoop", "walkStart", "walkEnd", "runStart",
            "runEnd", "sprintStart", "sprintEnd", "rotateLoop", "rotateStep", "toStand", "standToCrouch", "assassinationStart", "meleeTinnitus" };
        static readonly string[] PlayerTraverseKeys = {
            "traverseDefault", "traverseStepForward", "traverseStepBack", "traverseStepLeft", "traverseStepRight", "traverseOnLow",
            "traverseOnLowBack", "traverseOnLowLeft", "traverseOnLowRight", "traverseOnMed", "traverseOnMedLeft", "traverseOnMedRight",
            "traverseOverLowVault", "traverseOverLow", "traverseOverLowBack", "traverseOverLowLeft", "traverseOverLowRight", "traverseOverHigh",
            "traverseOverHigher", "traverseOverHighest", "traverseOnHigher", "traverseOnHighest" };
        static readonly string[] PlayerSurfaceKeys = { "jumpTakeoff", "leapTakeoff", "slideStart", "slideLoop", "slideEnd", null, "toProne", "proneToCrouch" };

        // BO4 movement sound index -> BO3's (-1: no BO3 slot)
        static int Bo3MovementIndex(int b) { return b <= 25 ? b : b <= 34 ? -1 : b <= 44 ? b + 3 : b == 45 ? -1 : b <= 57 ? b + 2 : -1; }

        // a first-person key's third-person twin: the Emp / Quiet suffix stays last (jetpackStartEmp -> jetpackStartThirdPersonEmp)
        static string ThirdPersonKey(string key)
        {
            foreach (var suffix in new[] { "Emp", "Quiet" })
                if (key.EndsWith(suffix)) { string stem = key.Substring(0, key.Length - suffix.Length); if (stem.EndsWith("Start") || stem.EndsWith("Full")) return stem + "ThirdPerson" + suffix; }
            return key + "ThirdPerson";
        }

        string DescribePlayerSoundsTable(long header)
        {
            var b = Read(header, PlayerSoundsTableSize);
            int n = 0; for (int o = 0x28; o < 0x5b8; o += 16) if (b.Hash(o) != 0) n++;
            return n + " first-person sounds";
        }

        SupportBuild BuildPlayerSoundsTable(long header)
        {
            var b = Read(header, PlayerSoundsTableSize);
            var keys = new HashSet<string>(AwiDefaults("playersoundstable").Select(k => k.Key));
            var set = new Dictionary<string, string>(); var dropped = new List<string>();
            Func<int, string> alias = o => b.Hash(o) == 0 ? "" : N(b.Hash(o));
            Func<int, string> surf = o => Plausible(b.Ptr(o)) ? PointedName(b.Ptr(o)) : "";
            Action<string, string, string> put = (key, value, what) =>
            {
                if (key != null && keys.Contains(key)) set[key] = value;
                else if (value.Length > 0) dropped.Add(what + " " + value);
            };
            foreach (var tp in new[] { false, true })
            {
                string s = tp ? "ThirdPerson" : "";
                int fall = tp ? 0x5f8 : 0x10, water = tp ? 0x620 : 0x58, trav = tp ? 0x650 : 0x88, move = tp ? 0x7b0 : 0x1e8, surface = tp ? 0xb80 : 0x5b8;
                put("fallImpact" + s, surf(fall), "fall impact"); put("fallImpactSlow" + s, surf(fall + 8), "slow fall impact"); put("fallImpactFast" + s, surf(fall + 16), "fast fall impact");
                if (tp) put("traverseImpactThirdPerson", alias(0x610), "traverse impact");
                else { put("traverseImpact", alias(0x28), "traverse impact"); put("traverseImpactSlow", alias(0x38), "slow traverse impact"); put("traverseImpactFast", alias(0x48), "fast traverse impact"); }
                put(null, alias(water), "base water impact" + (tp ? " (third person)" : "")); put("waterImpactSlow" + s, alias(water + 16), "slow water impact"); put("waterImpactFast" + s, alias(water + 32), "fast water impact");
                for (int i = 0; i < PlayerTraverseKeys.Length; i++) put(PlayerTraverseKeys[i] + s, alias(trav + i * 16), "traverse " + i);
                for (int i = 0; i < 61; i++)
                {
                    int bo3 = Bo3MovementIndex(i);
                    string key = bo3 < 0 ? null : tp ? ThirdPersonKey(PlayerMovementKeys[bo3]) : PlayerMovementKeys[bo3];
                    put(key, alias(move + i * 16), "movement sound " + i + (tp ? " (third person)" : ""));
                }
                for (int i = 0; i < PlayerSurfaceKeys.Length; i++) put(PlayerSurfaceKeys[i] == null ? null : PlayerSurfaceKeys[i] + s, surf(surface + i * 8), "surface sound " + i + (tp ? " (third person)" : ""));
            }
            var notes = new List<string> { "BO4 has slow / fast impact speeds only - Med / Rapid keep BO3's same-name table's values, else none", "surface sound defs are referenced by BO4 name - export them from their own list" };
            if (dropped.Count > 0) notes.Add("BO4 sounds with no BO3 key (left out): " + string.Join(", ", dropped));
            var keep = new List<string>();
            foreach (var kind in new[] { "fallImpact", "traverseImpact", "waterImpact" })
                foreach (var speed in new[] { "Med", "Rapid" }) { keep.Add(kind + speed); if (kind != "traverseImpact") keep.Add(kind + speed + "ThirdPerson"); }
            return new SupportBuild(N(b.Hash(0)), "playersoundstable", "player sounds table", set, notes) { Bo3Keeps = keep.ToArray() };
        }

        // ------------------------------------------------------------------ bullet penetration (0x1f0)
        // +0x00 name, +0x10 / +0xb0 / +0x150 small / medium / large bullet depth per surface type (40 floats each - BO3's
        // BulletPenetrationTable exactly, after the 16-byte name). bullet_penetration.gdf has a key per surface except
        // default, player, tallgrass and riotshield
        static readonly string[] BulletPenSizes = { "small", "medium", "large" };
        static readonly HashSet<string> BulletPenNoKey = new HashSet<string> { "defaultsurface", "player", "tallgrass", "riotshield" };

        string DescribeBulletPenetration(long header)
        {
            var b = Read(header, BulletPenetrationSize);
            return "metal " + string.Join(" / ", Enumerable.Range(0, 3).Select(s => F(b.Float(0x10 + s * 0xa0 + 13 * 4)))) + " (small / medium / large)";
        }

        SupportBuild BuildBulletPenetration(long header)
        {
            var b = Read(header, BulletPenetrationSize);
            var set = new Dictionary<string, string> { { "configstringFileType", "BULLET_PEN_TABLE" } };
            var notes = new List<string>();
            for (int s = 0; s < 3; s++)
                for (int i = 0; i < SurfaceCount; i++)
                {
                    float v = b.Float(0x10 + s * 0xa0 + i * 4);
                    if (!BulletPenNoKey.Contains(SurfaceSoundKeys[i])) set[BulletPenSizes[s] + "_" + SurfaceSoundKeys[i]] = F(v);
                    else if (v != 0) notes.Add(BulletPenSizes[s] + " " + SurfaceSoundKeys[i] + " " + F(v) + " has no BO3 key (left out)");
                }
            return new SupportBuild(N(b.Hash(0)), "bullet_penetration", "bullet penetration table", set, notes);
        }

        // ------------------------------------------------------------------ loc damage table (0x68)
        // +0x00 name, +0x10 21 damage multipliers in BO3's hit location order (debug ELF HITLOC_NONE..HITLOC_SHIELD: right /
        // left alternate) - BO3's LocDmgTable exactly, after the 16-byte name
        static readonly string[] LocDmgKeys = { "none", "helmet", "head", "neck", "torso_upper", "torso_mid", "torso_lower",
            "right_arm_upper", "left_arm_upper", "right_arm_lower", "left_arm_lower", "right_hand", "left_hand",
            "right_leg_upper", "left_leg_upper", "right_leg_lower", "left_leg_lower", "right_foot", "left_foot", "gun", "shield" };

        string DescribeLocDmgTable(long header)
        {
            var b = Read(header, LocDmgTableSize);
            return "head " + F(b.Float(0x10 + 2 * 4)) + ", torso " + F(b.Float(0x10 + 4 * 4)) + ", legs " + F(b.Float(0x10 + 13 * 4));
        }

        SupportBuild BuildLocDmgTable(long header)
        {
            var b = Read(header, LocDmgTableSize);
            var set = new Dictionary<string, string> { { "configstringFileType", "LOCDMGTABLE" } };
            for (int i = 0; i < LocDmgKeys.Length; i++) set[LocDmgKeys[i]] = F(b.Float(0x10 + i * 4));
            return new SupportBuild(N(b.Hash(0)), "locdmgtable", "loc damage table", set, new List<string>());
        }

        // ------------------------------------------------------------------ aim table (0x330)
        // +0x00 name, +0x10 25 entries of 0x20: entry name (XHash), right, left, up, down limits (ints, degrees). BO3's
        // AimTable keeps a ScrString name + 20 entries in the fast file, its GDT 25 (aimtable.awi); BO4's soldier_aim is BO3's
        // stock one row for row, plus values in row 21 (table22)
        const int AimTableEntries = 25;

        string DescribeAimTable(long header)
        {
            var b = Read(header, AimTableSize);
            return Enumerable.Range(0, AimTableEntries).Count(i => b.Hash(0x10 + i * 0x20) != 0) + " entries";
        }

        SupportBuild BuildAimTable(long header)
        {
            var b = Read(header, AimTableSize);
            var set = new Dictionary<string, string>();
            for (int i = 0; i < AimTableEntries; i++)
            {
                int o = 0x10 + i * 0x20;
                long h = b.Hash(o);
                set["table_name" + i] = h == 0 ? "" : N(h);
                set["aim_right_limit" + i] = b.Int(o + 0x10).ToString();
                set["aim_left_limit" + i] = b.Int(o + 0x14).ToString();
                set["aim_up_limit" + i] = b.Int(o + 0x18).ToString();
                set["aim_down_limit" + i] = b.Int(o + 0x1c).ToString();
            }
            return new SupportBuild(N(b.Hash(0)), "aimtable", "aim table", set, new List<string>());
        }

        // ------------------------------------------------------------------ shellshock (0xc0)
        // BO3's ShellshockParams (debug ELF) after the 16-byte name, checked on the BO3 rips of the same shocks (grief_stab_zm,
        // heat_wave, proximity_grenade: every value): +0x10 BO4-only int, +0x14 blur fade, +0x18 blur blend, +0x1c flash white
        // fade, +0x20 flash shot fade (ms), +0x24 screen type (BO3's ShockViewTypes), +0x28 / +0x2c view kick fade / period
        // (ms), +0x30 kick radius, +0x38 sound on, +0x40 BO4-only loop start alias, +0x50 loop, +0x60 end alias, +0x70 room type
        // (string), +0x78 / +0x7c sound fade in / out (ms), +0x88 look control / no lock-on / no slow-down (bytes), +0x8c and
        // +0x90 look fade times (equal in every BO4 shock; BO3 has one), +0x94 mouse sensitivity, +0x98 / +0x9c max pitch / yaw
        // speed, +0xa0 vision set (string), +0xa8 / +0xac its fade in / out (ms), +0xb0 movement scale, +0xb4 cancels movement,
        // +0xb8 3rd person animation. BO4 has no loop silent / end abort aliases, snapshot, dry / wet level or loop delays -
        // those keep BO3's .awi defaults
        static readonly string[] ShockScreenTypes = { "blurred", "flashed", "concussed", "shocked", "none" };

        string DescribeShellshock(long header)
        {
            var b = Read(header, ShellshockSize);
            int type = b.Int(0x24);
            return (type >= 0 && type < ShockScreenTypes.Length ? ShockScreenTypes[type] : "type " + type) + ", fade " + Sec(b.Int(0x14)) + "s, movement " + F(b.Float(0xb0));
        }

        SupportBuild BuildShellshock(long header)
        {
            var b = Read(header, ShellshockSize);
            int type = b.Int(0x24);
            var set = new Dictionary<string, string>
            {
                { "configstringFileType", "SHELLSHOCK" },
                { "screenType", type >= 0 && type < ShockScreenTypes.Length ? ShockScreenTypes[type] : "none" },
                { "screenBlurFadeTime", Sec(b.Int(0x14)) }, { "screenBlurBlendTime", Sec(b.Int(0x18)) },
                { "screenFlashWhiteFadeTime", Sec(b.Int(0x1c)) }, { "screenFlashShotFadeTime", Sec(b.Int(0x20)) },
                { "viewKickFadeTime", Sec(b.Int(0x28)) }, { "viewKickPeriod", Sec(b.Int(0x2c)) }, { "viewKickRadius", F(b.Float(0x30)) },
                { "sound", b.Int(0x38) != 0 ? "1" : "0" },
                { "soundLoop", b.Hash(0x50) == 0 ? "" : N(b.Hash(0x50)) }, { "soundEnd", b.Hash(0x60) == 0 ? "" : N(b.Hash(0x60)) },
                { "soundRoomType", CString(b.Ptr(0x70)) },
                { "soundFadeInTime", Sec(b.Int(0x78)) }, { "soundFadeOutTime", Sec(b.Int(0x7c)) },
                { "lookControl", b.Byte(0x88) != 0 ? "1" : "0" }, { "lookDisableAimAssistLockOn", b.Byte(0x89) != 0 ? "1" : "0" },
                { "lookDisableAimAssistSlowDown", b.Byte(0x8a) != 0 ? "1" : "0" },
                { "lookControlFadeTime", Sec(b.Int(0x90)) }, { "lookControlMouseSensitivity", F(b.Float(0x94)) },
                { "lookControlMaxPitchSpeed", F(b.Float(0x98)) }, { "lookControlMaxYawSpeed", F(b.Float(0x9c)) },
                { "visionSetName", CString(b.Ptr(0xa0)) }, { "visionSetFadeInTime", Sec(b.Int(0xa8)) }, { "visionSetFadeOutTime", Sec(b.Int(0xac)) },
                { "movement", F(b.Float(0xb0)) }, { "cancelsMovement", b.Int(0xb4) != 0 ? "1" : "0" }, { "animation", b.Int(0xb8) != 0 ? "1" : "0" },
            };
            var notes = new List<string>();
            if (b.Hash(0x40) != 0) notes.Add("BO4 loop start sound " + N(b.Hash(0x40)) + " has no BO3 key (left out)");
            if (b.Int(0x10) != 0) notes.Add("BO4-only value at +0x10: " + b.Int(0x10) + " (left out)");
            if (b.Int(0x8c) != b.Int(0x90)) notes.Add("BO4's second look control fade time " + Sec(b.Int(0x8c)) + "s has no BO3 key");
            return new SupportBuild(N(b.Hash(0)), "shellshock", "shellshock", set, notes)
            {
                Bo3Keeps = new[] { "soundLoopSilent", "soundEndAbort", "soundSnapshot", "soundDryLevel", "soundWetLevel", "soundModEndDelay", "soundLoopFadeTime", "soundLoopEndDelay" }
            };
        }

        // ------------------------------------------------------------------ tag FX (0x20)
        // +0x10 item count, +0x18 items (0x78: +0 FX, +8 entity FX table [12 FX, BO4 inline - BO3 takes an entityfxtable asset],
        // +0x68 tag, +0x6c delay (ms), +0x70 bolted)
        string DescribeTagFx(long header)
        {
            var b = Read(header, TagFxSize);
            return b.Int(0x10) + " effect" + (b.Int(0x10) == 1 ? "" : "s");
        }

        SupportBuild BuildTagFx(long header)
        {
            var b = Read(header, TagFxSize);
            int n = Math.Max(0, Math.Min(64, b.Int(0x10)));
            var set = new Dictionary<string, string> { { "tagFXItemCount", n.ToString() } };
            var notes = new List<string>();
            if (n > 0 && Plausible(b.Ptr(0x18)))
            {
                var items = Read(b.Ptr(0x18), n * 0x78);
                for (int i = 0; i < n; i++)
                {
                    int o = i * 0x78;
                    string k = (i + 1).ToString();
                    set["fx" + k] = WeaponFx(items.Ptr(o));
                    set["entityFxTable" + k] = "";
                    set["tag" + k] = items.Int(o + 0x68) > 0 ? ScrString(items, o + 0x68) ?? "" : "";
                    set["timeDelay" + k] = items.Int(o + 0x6c).ToString();
                    set["bolted" + k] = items.Byte(o + 0x70) != 0 ? "1" : "0";
                    var ent = Enumerable.Range(0, 12).Select(e => items.Ptr(o + 8 + e * 8)).Where(Plausible).Select(p => FxVisualName(p)).ToList();
                    if (ent.Count > 0) notes.Add("item " + k + ": BO4 inline entity FX (" + string.Join(", ", ent) + ") - BO3 needs an entityfxtable asset");
                }
            }
            return new SupportBuild(N(b.Hash(0)), "tagfx", "tag FX", set, notes);
        }

        // ------------------------------------------------------------------ shared weapon sounds (0x228)
        // +0x10 / +0x18 melee surface sounds, +0x20 9 entity sound impacts (BO3's first 9 of 13 - BO4 dropped the chain melee
        // ones), +0x68 BO3's 28 sound aliases in its order (checked on knife / launcher: whoosh, power, shield, pickup, raise, ADS,
        // put away)
        static readonly string[] SharedMeleeImpactKeys =
        {
            "meleeEntityImpactSwipe", "meleeEntityImpactSwipeVictim", "meleeEntityImpactSwipePlayer", "meleeEntityImpactPower", "meleeEntityImpactPowerVictim",
            "meleeEntityImpactPowerPlayer", "meleeEntityImpactLunge", "meleeEntityImpactLungeVictim", "meleeEntityImpactLungePlayer",
        };
        static readonly string[] SharedSoundKeys =
        {
            "meleeWhoosh", "meleeWhooshPlayer", "meleeLungeInWhoosh", "meleeLungeInWhooshPlayer", "meleePowerWhoosh", "meleePowerWhooshLeft",
            "meleePowerWhooshPlayer", "meleePowerWhooshPlayerLeft", "meleeHitShield", "meleeHitShieldVictim", "meleeHitShieldPlayer", "meleeFromBehind",
            "meleeFromBehindVictim", "meleeFromBehindPlayer", "pickupWeapon", "pickupWeaponPlayer", "pickupAmmo", "pickupAmmoPlayer", "raiseWeapon",
            "raiseWeaponPlayer", "firstRaiseWeapon", "firstRaiseWeaponPlayer", "raiseADSWeaponPlayer", "lowerADSWeaponPlayer", "putAway", "putAwayPlayer",
            "altSwitch", "altSwitchPlayer",
        };

        string DescribeSharedWeaponSounds(long header)
        {
            var b = Read(header, SharedWeaponSoundsSize);
            return "raise " + HashName(b, 0x68 + 18 * 0x10);
        }

        SupportBuild BuildSharedWeaponSounds(long header)
        {
            var b = Read(header, SharedWeaponSoundsSize);
            var set = new Dictionary<string, string> { { "meleeSurfaceSound", PointedName(b.Ptr(0x10)) }, { "meleeSurfaceSoundPlayer", PointedName(b.Ptr(0x18)) } };
            for (int i = 0; i < SharedMeleeImpactKeys.Length; i++) set[SharedMeleeImpactKeys[i]] = SupportRef(Bo4AssetType.EntitySoundImpacts, b.Ptr(0x20 + i * 8)); // the name the table is exported as (entity_scepter_npc_t8)
            foreach (var k in new[] { "meleeEntityImpactChainMid", "meleeEntityImpactChainMidPlayer", "meleeEntityImpactChainFinish", "meleeEntityImpactChainFinishPlayer" }) set[k] = "";
            for (int i = 0; i < SharedSoundKeys.Length; i++) set[SharedSoundKeys[i]] = Bo3AliasName(HashName(b, 0x68 + i * 0x10)); // _t8 when BO3 has the alias name
            return new SupportBuild(N(b.Hash(0)), "sharedweaponsounds", "shared weapon sounds", set, new List<string> { "surface sound defs / entity sound impacts are referenced by BO4 name - export them from their own lists" });
        }

        // ------------------------------------------------------------------ xcam (0xc0) + .xcam_export
        // +0x10 parent scene, +0x20.. hide HUD, looping, hide local player, first person player, disable near DOF, auto motion blur,
        // ease out, +0x28 cameras, +0x2c frames, +0x30 frame rate, +0x34 frame names, +0x38 align rotation (inverse quat), +0x48
        // align offset, +0x58 target model root {tag, frames, frames* (offset, quat)}, +0x60 cameras (0x20: name, index, frames,
        // aperture, frames* (0x30: frame, origin, quat, fov, focal length, focal distance, f-stop), far Z), +0x68 camera switches,
        // +0x70 frame names {name, frame}, +0x78 / +0x88 / +0x98 notifies / startup / shutdown (+8 count), +0xa4 right stick
        // offset, +0xb0 right stick max degrees, +0xb8 free cursor parallax (BO4 only). Checked against the mod tools' own ui_cam_icon_smg_standard.XCAM_EXPORT, which
        // BO4 also has: camera origins / dir / up / right / fov match; the target bone's offset Y is negated in the source (its rotation isn't:
        // ui_cam_endgame_mp_apartments, whose cameras match on every frame too).
        string DescribeXCam(long header)
        {
            var b = Read(header, XCamSize);
            return b.Int(0x28) + " camera" + (b.Int(0x28) == 1 ? "" : "s") + ", " + b.Int(0x2c) + " frames @ " + b.Int(0x30) + " fps";
        }

        static string Vec(params double[] v) { return "[ " + string.Join(", ", v.Select(x => (Math.Abs(x) < 0.00005 ? 0 : x).ToString("0.0000", CultureInfo.InvariantCulture))) + " ]"; }

        // rotates (x, y, z) by the unit quaternion (qx, qy, qz, qw)
        static double[] QRot(double qx, double qy, double qz, double qw, double x, double y, double z)
        {
            double tx = 2 * (qy * z - qz * y), ty = 2 * (qz * x - qx * z), tz = 2 * (qx * y - qy * x);
            return new[] { x + qw * tx + (qy * tz - qz * ty), y + qw * ty + (qz * tx - qx * tz), z + qw * tz + (qx * ty - qy * tx) };
        }

        SupportBuild BuildXCam(long header)
        {
            var b = Read(header, XCamSize);
            string name = N(b.Hash(0));
            var set = new Dictionary<string, string>
            {
                { "hide_hud", b.Byte(0x20) != 0 ? "1" : "0" }, { "is_looping", b.Byte(0x21) != 0 ? "1" : "0" },
                { "hide_local_player", b.Byte(0x22) != 0 ? "1" : "0" }, { "use_firstperson_player", b.Byte(0x23) != 0 ? "1" : "0" },
                { "disableNearDof", b.Byte(0x24) != 0 ? "1" : "0" }, { "autoMotionBlur", b.Byte(0x25) != 0 ? "1" : "0" },
                { "easeAnimationsOut", b.Byte(0x26) != 0 ? "1" : "0" },
                { "parent_scene", HashName(b, 0x10) },
                { "rightStickRotateOffsetX", F(b.Float(0xa4)) }, { "rightStickRotateOffsetY", F(b.Float(0xa8)) }, { "rightStickRotateOffsetZ", F(b.Float(0xac)) },
                { "rightStickRotateMaxDegreesX", F(b.Float(0xb0)) }, { "rightStickRotateMaxDegreesY", F(b.Float(0xb4)) },
            };
            var notes = new List<string>();
            int[] noteCounts = { b.Byte(0x80), b.Byte(0x90), b.Byte(0xa0) };
            if (noteCounts.Any(c => c > 0))
                notes.Add("BO4 note tracks (notify / startup / shutdown: " + string.Join(" / ", noteCounts) + ") aren't written yet - " + XCamNotes(b));
            if (b.Float(0xb8) != 0) notes.Add("BO4 free cursor parallax " + F(b.Float(0xb8)) + " (no BO3 key)");
            return new SupportBuild(name, "xcam", "xcam", set, notes) { XCamText = XCamExport(b, name) };
        }

        string XCamNotes(Block b)
        {
            var all = new List<string>();
            foreach (var l in new[] { 0x78, 0x88, 0x98 })
            {
                int n = b.Byte(l + 8);
                if (n == 0 || !Plausible(b.Ptr(l))) continue;
                var nb = Read(b.Ptr(l), n * 0x14);
                for (int i = 0; i < n; i++)
                {
                    Func<int, string> s = o => { return nb.Int(i * 0x14 + o) > 0 ? ScrString(nb, i * 0x14 + o) ?? "" : ""; };
                    all.Add(s(0) + " @" + F(nb.Float(i * 0x14 + 4)) + (s(8).Length > 0 ? " " + s(8) : "") + (s(12).Length > 0 ? " " + s(12) : ""));
                }
            }
            return string.Join("; ", all);
        }

        string XCamExport(Block b, string name)
        {
            var o = new StringBuilder();
            Func<double, string> f4 = x => (Math.Abs(x) < 0.00005 ? 0 : x).ToString("0.0000", CultureInfo.InvariantCulture);
            // align node: the stored rotation is the inverse
            double ax = -b.Float(0x38), ay = -b.Float(0x3c), az = -b.Float(0x40), aw = b.Float(0x44);
            if (ax == 0 && ay == 0 && az == 0 && aw == 0) aw = 1;
            o.Append("{\n\t\"version\" : 1,\n\t\"scene\" : \"t8/" + name + ".fbx\",\n");
            o.Append("\t\"align\" : {\n\t\t\"tag\" : \"tag_align\",\n\t\t\"offset\" : " + Vec(b.Float(0x48), b.Float(0x4c), b.Float(0x50)) + ",\n\t\t\"axis\" : {\n");
            o.Append("\t\t\t\"x\" : " + Vec(QRot(ax, ay, az, aw, 1, 0, 0)) + ",\n\t\t\t\"y\" : " + Vec(QRot(ax, ay, az, aw, 0, 1, 0)) + ",\n\t\t\t\"z\" : " + Vec(QRot(ax, ay, az, aw, 0, 0, 1)) + "\n\t\t}\n\t},\n");
            o.Append("\t\"framerate\" : " + b.Int(0x30) + ",\n\t\"numframes\" : " + b.Int(0x2c) + ",\n");

            // target model root (BO4 keeps one; the mod tools' sources can list more, which the asset drops): offsets per frame
            // with Y negated (ui_cam_icon_smg_standard tag_weapon -0.5252), rotations as stored (ui_cam_endgame_mp_apartments
            // TAG_ORIGIN yaw -90 = the stored quat; mirroring it gave +90)
            o.Append("\t\"targetModelBoneRoots\" : [\n");
            long tp = b.Ptr(0x58);
            if (Plausible(tp))
            {
                var t = Read(tp, 0x10);
                int n = Math.Max(0, Math.Min(100000, t.Int(4)));
                if (!Plausible(t.Ptr(8))) n = 0;
                var fr = n > 0 ? Read(t.Ptr(8), n * 0x1c) : default(Block);
                o.Append("\t\t{\n\t\t\t\"name\" : \"" + (t.Int(0) > 0 ? ScrString(t, 0) ?? "" : "") + "\",\n\t\t\t\"animation\" : [\n");
                for (int i = 0; i < n; i++)
                {
                    int q = i * 0x1c;
                    double qx = fr.Float(q + 12), qy = fr.Float(q + 16), qz = fr.Float(q + 20), qw = fr.Float(q + 24);
                    o.Append("\t\t\t\t{\n\t\t\t\t\t\"frame\" : " + i + ",\n\t\t\t\t\t\"offset\" : " + Vec(fr.Float(q), -fr.Float(q + 4), fr.Float(q + 8)) + ",\n\t\t\t\t\t\"axis\" : {\n");
                    o.Append("\t\t\t\t\t\t\"x\" : " + Vec(QRot(qx, qy, qz, qw, 1, 0, 0)) + ",\n\t\t\t\t\t\t\"y\" : " + Vec(QRot(qx, qy, qz, qw, 0, 1, 0)) + ",\n\t\t\t\t\t\t\"z\" : " + Vec(QRot(qx, qy, qz, qw, 0, 0, 1)) + "\n\t\t\t\t\t}\n\t\t\t\t}" + (i + 1 < n ? "," : "") + "\n");
                }
                o.Append("\t\t\t]\n\t\t}\n");
            }
            o.Append("\t],\n");

            // cameras: dir = rotated X, up = rotated Z, right = -rotated Y (= dir x up)
            o.Append("\t\"cameras\" : [\n");
            int cams = Math.Max(0, Math.Min(64, b.Int(0x28)));
            if (!Plausible(b.Ptr(0x60))) cams = 0;
            var cb = cams > 0 ? Read(b.Ptr(0x60), cams * 0x20) : default(Block);
            for (int c = 0; c < cams; c++)
            {
                int co = c * 0x20, nf = Math.Max(0, Math.Min(100000, cb.Int(co + 8)));
                int cn = cb.Int(co);
                if (!Plausible(cb.Ptr(co + 0x10))) nf = 0;
                var fb = nf > 0 ? Read(cb.Ptr(co + 0x10), nf * 0x30) : default(Block);
                Func<int, string, string> frame = (i, ind) =>
                {
                    int q = i * 0x30;
                    double qx = fb.Float(q + 16), qy = fb.Float(q + 20), qz = fb.Float(q + 24), qw = fb.Float(q + 28);
                    var dir = QRot(qx, qy, qz, qw, 1, 0, 0); var up = QRot(qx, qy, qz, qw, 0, 0, 1); var y = QRot(qx, qy, qz, qw, 0, 1, 0);
                    return ind + "\"origin\" : " + Vec(fb.Float(q + 4), fb.Float(q + 8), fb.Float(q + 12)) + ",\n" +
                           ind + "\"dir\" :    " + Vec(dir) + ",\n" + ind + "\"up\" :     " + Vec(up) + ",\n" + ind + "\"right\" :  " + Vec(-y[0], -y[1], -y[2]) + ",\n" +
                           ind + "\"flen\" : " + f4(fb.Float(q + 36)) + ",\n" + ind + "\"fov\" : " + f4(fb.Float(q + 32)) + ",\n" +
                           ind + "\"fdist\" : " + f4(fb.Float(q + 40)) + ",\n" + ind + "\"fstop\" : " + f4(fb.Float(q + 44)) + ",\n" + ind + "\"lense\" : 10";
                };
                o.Append("\t\t{\n\t\t\t\"name\" : \"" + (cn > 0 ? ScrString(cb, co) ?? "" : "") + "\",\n\t\t\t\"index\" : " + cb.Int(co + 4) + ",\n\t\t\t\"type\" : \"Perspective\",\n");
                o.Append("\t\t\t\"aperture\" : \"" + (cb.Int(co + 0xc) == 1 ? "FOCAL_LENGTH" : "FOV") + "\",\n");
                if (nf > 0) o.Append(frame(0, "\t\t\t") + ",\n");
                o.Append("\t\t\t\"aspectratio\" : 1.7786,\n\t\t\t\"nearz\" : 3.9370,\n\t\t\t\"farz\" : " + f4(cb.Float(co + 0x18)) + ",\n\t\t\t\"animation\" : [\n");
                for (int i = 0; i < nf; i++)
                    o.Append("\t\t\t\t{\n\t\t\t\t\t\"frame\" : " + fb.Int(i * 0x30) + ",\n" + frame(i, "\t\t\t\t\t") + "\n\t\t\t\t}" + (i + 1 < nf ? "," : "") + "\n");
                o.Append("\t\t\t]\n\t\t}" + (c + 1 < cams ? "," : "") + "\n");
            }
            o.Append("\t],\n");

            // camera switches (one per frame when present: frame, camera 1, camera 2, dissolve)
            o.Append("\t\"cameraSwitch\" : [\n");
            int frames = Math.Max(0, Math.Min(100000, b.Int(0x2c)));
            if (Plausible(b.Ptr(0x68)) && frames > 0)
            {
                var sw = Read(b.Ptr(0x68), frames * 0x10);
                for (int i = 0; i < frames; i++)
                    o.Append("\t\t{\n\t\t\t\"frame\" : " + sw.Int(i * 16) + ",\n\t\t\t\"cameras\" : [ " + sw.Int(i * 16 + 4) + ", " + sw.Int(i * 16 + 8) + " ],\n\t\t\t\"dissolve\" : " + f4(sw.Float(i * 16 + 12)) + "\n\t\t}" + (i + 1 < frames ? "," : "") + "\n");
            }
            o.Append("\t],\n");

            // frame names -> notetracks
            o.Append("\t\"notetracks\" : [\n");
            int names = Math.Max(0, Math.Min(100000, b.Int(0x34)));
            if (Plausible(b.Ptr(0x70)) && names > 0)
            {
                var nb = Read(b.Ptr(0x70), names * 8);
                for (int i = 0; i < names; i++)
                {
                    o.Append("\t\t{\n\t\t\t\"name\" : \"" + (nb.Int(i * 8) > 0 ? ScrString(nb, i * 8) ?? "" : "") + "\",\n\t\t\t\"frame\" : " + nb.Int(i * 8 + 4) + "\n\t\t}" + (i + 1 < names ? "," : "") + "\n");
                }
            }
            o.Append("\t]\n}\n");
            return o.ToString().Replace("\n", "\r\n");
        }
    }
}
