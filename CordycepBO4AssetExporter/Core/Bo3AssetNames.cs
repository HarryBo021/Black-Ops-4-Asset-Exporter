using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- BO4 assets named like a BO3 asset (user, 2026-11-19). BO4 reuses many BO3 names for different assets
    // (fx_shotgun_shell, ui_cam_icon_pistol_shotgun...), so a BO4 model / material / image / anim / xcam whose name BO3's
    // fast files also use is written as <name>_t8, identical copies included. BO3's stock mod-tools entries are the
    // exception: those are BO3's own, referenced by name, never exported (IsBo3StockEntry, as before).
    // The names: dictionaries\bo3_asset_names.txt ("<type>\t<name>"), every zone-level asset of BO3's 264 fast files, read
    // with Wolff's t7 profile (Tools\wolffzones\bo3names), plus BO3's sound alias names (soundalias). Never read from the
    // user's install at export time.
    public sealed partial class Bo4AssetExporter
    {
        static HashSet<string> bo3AssetNames;
        static readonly object bo3AssetNamesLock = new object();

        static HashSet<string> Bo3AssetNameSet
        {
            get
            {
                lock (bo3AssetNamesLock)
                {
                    if (bo3AssetNames != null) return bo3AssetNames;
                    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_asset_names.txt");
                    try { if (File.Exists(path)) foreach (var l in File.ReadLines(path)) if (l.Length > 0 && l[0] != '#') set.Add(l); }
                    catch (IOException) { }
                    return bo3AssetNames = set;
                }
            }
        }

        /// <summary>The asset types (GDT gdf names) renamed when BO3's fast files have one of that name.</summary>
        // (xcams, rumbles, tracers... - weapon support types - are named by Resolve, which compares with BO3's stock ones first)
        public static readonly string[] Bo3ClashTypes = { "xmodel", "material", "image", "xanim", "surfacesounddef" };

        /// <summary>True when BO3's fast files have an asset of this type and name that isn't one of BO3's stock mod-tools
        /// entries: BO4's is then written as &lt;name&gt;_t8.</summary>
        public static bool Bo3AssetNameClashes(string type, string name)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith("hash_") || name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) return false;
            return Bo3AssetNameSet.Contains(type + "\t" + name) && !IsBo3StockEntry(type, name) && !Bo3CamoTemplateNames.Contains(name);
        }

        // what the _t7 camo tables name on purpose: BO3's own stock camos (dictionaries\bo3_camo_table_template.gdt's values) -
        // never renamed, they're BO3's assets, not BO4's
        static HashSet<string> bo3CamoTemplateNames;
        static HashSet<string> Bo3CamoTemplateNames
        {
            get
            {
                lock (bo3AssetNamesLock)
                {
                    if (bo3CamoTemplateNames != null) return bo3CamoTemplateNames;
                    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_camo_table_template.gdt");
                    try { if (File.Exists(path)) foreach (Match m in Regex.Matches(File.ReadAllText(path), "\"[^\"]+\" \"([^\"\\\\]+)\"")) set.Add(m.Groups[1].Value); }
                    catch (IOException) { }
                    return bo3CamoTemplateNames = set;
                }
            }
        }

        /// <summary>A BO4 asset's name as written for BO3: &lt;name&gt;_t8 when BO3 has its own of that type and name.</summary>
        public static string Bo3ClashName(string type, string name)
        {
            return Bo3AssetNameClashes(type, name) ? name + "_t8" : name ?? "";
        }

        /// <summary>The name an asset of the exporter's list is written under (models, materials, images, anims, xcams).</summary>
        public static string Bo3ClashName(Bo4Asset a)
        {
            switch (a.Type)
            {
                case Bo4AssetType.XModel: return Bo3ClashName("xmodel", a.Name);
                case Bo4AssetType.Material: return Bo3ClashName("material", Bo4Asset.MaterialBaseName(a.Name));
                case Bo4AssetType.Image: return Bo3ClashName("image", GdtImageName(a.Name));
                case Bo4AssetType.XAnim: return Bo3ClashName("xanim", a.Name);
                case Bo4AssetType.SurfaceSoundDef: return Bo3ClashName("surfacesounddef", a.Name);
                default: return a.Name;
            }
        }

        static readonly Regex ClashEntryHeadRx = new Regex("(?m)^(\\t\")([^\"]+)(\" \\( \")(xmodel|material|image|xanim|surfacesounddef)(\\.gdf\" \\))");
        static readonly Regex ClashFieldRx = new Regex("(?m)^(\\t\\t\"[^\"]+\" \")([^\"\\\\]+)(\")");

        // A reference is renamed only when that asset IS exported as <name>_t8 (in the export folder already, or by this export):
        // a field value that merely matches a BO3 name ("default", hud_mp_firerate_single - BO3's own HUD images) and anything
        // BO4 shares with BO3 that isn't exported (the staff's crawl anims, viewmodel_hands_no_model) keeps BO3's name (user,
        // 2026-11-19). Filled per export (SetBo3T8Names); the entries' own names follow Bo3ClashName always.
        static readonly HashSet<string> bo3T8Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The names (without _t8) exported as &lt;name&gt;_t8: this export's clashing assets and the export folder's _t8 entries.</summary>
        public static void SetBo3T8Names(IEnumerable<string> names)
        {
            lock (bo3T8Names) { bo3T8Names.Clear(); foreach (var n in names) if (!string.IsNullOrEmpty(n)) bo3T8Names.Add(n); }
        }

        static void AddBo3T8Name(string name) { lock (bo3T8Names) bo3T8Names.Add(name); }

        /// <summary>A reference to an asset: &lt;name&gt;_t8 when BO3 has its own of that name and BO4's is exported as _t8.</summary>
        public static string Bo3ClashRef(string type, string name)
        {
            if (!Bo3AssetNameClashes(type, name)) return name ?? "";
            lock (bo3T8Names) return bo3T8Names.Contains(name) ? name + "_t8" : name;
        }

        /// <summary>
        /// A GDT text with the BO3-clashing names renamed: entries of the clash types (their heads, always), and every field
        /// whose whole value is the name of one of those entries exported as _t8 (a material's colorMap, a weapon's model /
        /// anim...). Every GDT the export writes goes through this (MergeIntoGdt).
        /// </summary>
        public static string Bo3ClashRenamed(string gdt)
        {
            if (string.IsNullOrEmpty(gdt)) return gdt;
            string t = ClashEntryHeadRx.Replace(gdt, m =>
            {
                if (!Bo3AssetNameClashes(m.Groups[4].Value, m.Groups[2].Value)) return m.Value;
                AddBo3T8Name(m.Groups[2].Value);
                return m.Groups[1].Value + m.Groups[2].Value + "_t8" + m.Groups[3].Value + m.Groups[4].Value + m.Groups[5].Value;
            });
            return ClashFieldRx.Replace(t, m =>
            {
                string v = m.Groups[2].Value;
                bool exported; lock (bo3T8Names) exported = bo3T8Names.Contains(v);
                return exported && Bo3ClashTypes.Any(ty => Bo3AssetNameClashes(ty, v)) ? m.Groups[1].Value + v + "_t8" + m.Groups[3].Value : m.Value;
            });
        }
    }
}
