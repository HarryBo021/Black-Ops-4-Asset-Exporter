using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- weapon camo tables (BO4 pool 29 "weaponcamo") -> BO3 weaponcamotable + weaponcamo GDT entries.
    //
    // Retail layout (zm_escape: 77 tables x 398 slots; debug ELF names in research\bo4_camo_structs.txt):
    //   table 0x30:   +0x00 name XHash, +0x10 slots*, +0x18 slot count          (slot index = camo index; lava 155-159 = BOTD PaP)
    //   slot 0x10:    +0x00 entries*, +0x08 entry count                         (the gun and one per attachment, in no fixed
    //                 order - the ICR-7's gun is entry 0, the Cordite's the last: CamoGunMaterials decides by models)
    //   entry 0x20:   +0x00 Material** base materials, +0x08 GfxImage** masks (null in every BO4 table seen), +0x10 channel*
    //                 (one 0x40 channel per base material), +0x18 u16 base material count
    //   channel 0x40: +0x00 camo Material*, +0x08 translation xy, +0x10 scale xy, +0x18 rotation (radians), +0x1C normal blend,
    //                 +0x20 gloss blend, +0x24 albedo tint (GfxColor, no BO3 field), +0x28 detail GfxImage*, +0x30 detail height,
    //                 +0x34 detail scale xy, +0x3C u16 replace flags (WCM_REPLACE_*: 2 normal, 8 gloss...)
    // BO4 keeps the camo mask inside each base material (its camoMaskMap texture) - that image is the BO3 camo_mask.
    //
    // BO3 (deffiles\weaponcamo.awi / weaponcamotable.awi): a weaponcamo holds up to 75 camos from baseIndex (<= 256, so camo
    // indices stop at 330), each with 2 material parts of base materials + masks sharing one replacement material and
    // transform; a weaponcamotable lists up to 10 weaponcamos. The weapon GDT's "camo" key names the table.
    //
    // Only the tables are written: the camo materials, base materials and mask images are referenced by their BO4 names (as
    // the material / image exports name them) - export those yourself from the Material / Image lists if you need them.
    //
    // Two tables per BO4 camo table:
    //   <name>      BO4's own camos, slot N -> BO3 camo index N (so BO4's camo numbers, e.g. the PaP camo, stay the same)
    //   <name>_t7   BO3's stock camos (dictionaries\bo3_camo_table_template.gdt: every stock index, replacement material
    //               and setting) on the BO4 weapon's base materials - part 1 = the weapon, part 2 = its attachments
    public sealed partial class Bo4AssetExporter
    {
        const int CamoTableSize = 0x30;
        // base materials per part: the engine's CamoMaterial holds a ushort count + pointer (debug ELF) - only stock weaponcamo.awi
        // stops at 10 (MAX_BASE_MATERIALS); the user's AWI is raised to 32 (2026-10-26, stock copy in exports\weaponcamo.awi.stock)
        const int Bo3MaxCamos = 75, Bo3MaxBaseIndex = 256, Bo3MaxBaseMaterials = 32, Bo3MaxCamoTables = 10;
        // BO3 weaponcamo assets the BO4 slots are split into: 1-75, 76-150, 151-225, 226-255, 256-330 (baseIndex <= 256)
        static readonly int[][] Bo3CamoChunks = { new[] { 1, 75 }, new[] { 76, 150 }, new[] { 151, 225 }, new[] { 226, 255 }, new[] { 256, 330 } };

        /// <summary>Which table a weapon's "camo" key names: "bo4" (BO4's camos), "bo3" (the _t7 table - BO3's stock camos) or
        /// "none" (left empty). The camo tables themselves are exported from the camo list, not with the weapon.</summary>
        public string WeaponCamoMode = "bo4";

        sealed class CamoChannel
        {
            public long Material, Detail;
            public float Tx, Ty, Sx, Sy, Rotation, NormalBlend, GlossBlend, DetailHeight, DetailSx, DetailSy;
            public uint Tint; public int Flags;
            public string Key { get { return string.Join("|", Material, Tx, Ty, Sx, Sy, Rotation, NormalBlend, GlossBlend, Detail, DetailHeight, DetailSx, DetailSy, Flags); } }
        }

        sealed class CamoBase { public long Material, Mask; public int Entry; public CamoChannel Channel; }

        /// <summary>The BO4 camo table (pool 29 header) a weapon uses, or 0.</summary>
        long WeaponCamoTable(Block w) { long p = w.Ptr(0xa28); return Plausible(p) ? p : 0; }

        string CamoTableName(long table) { return N(Read(table, CamoTableSize).Hash(0)); }

        /// <summary>The weapon GDT's "camo" value for the current WeaponCamoMode ("" without a table).</summary>
        string Bo3WeaponCamoKey(Block w)
        {
            long t = WeaponCamoTable(w);
            if (t == 0 || WeaponCamoMode == "none") return "";
            string name = Bo3CamoName(CamoTableName(t));
            return WeaponCamoMode == "bo3" ? name + "_t7" : name;
        }

        static string Bo3CamoName(string bo4) { return Regex.Replace(bo4, "[^A-Za-z0-9_]", "_"); }

        List<List<CamoBase>> ReadCamoSlots(long table)
        {
            var c = Read(table, CamoTableSize);
            long sp = c.Ptr(0x10); int n = c.Int(0x18);
            var slots = new List<List<CamoBase>>();
            if (!Plausible(sp) || n <= 0 || n > 4096) return slots;
            var sb = Read(sp, n * 0x10);
            for (int s = 0; s < n; s++)
            {
                var list = new List<CamoBase>();
                slots.Add(list);
                long ep = sb.Ptr(s * 0x10); int ne = sb.Int(s * 0x10 + 8);
                if (!Plausible(ep) || ne <= 0 || ne > 256) continue;
                var es = Read(ep, ne * 0x20);
                for (int e = 0; e < ne; e++)
                {
                    int o = e * 0x20, nb = es.UShort(o + 0x18);
                    long bp = es.Ptr(o), mp = es.Ptr(o + 8), chp = es.Ptr(o + 0x10);
                    if (nb <= 0 || nb > 256 || !Plausible(bp)) continue;
                    var bases = Read(bp, nb * 8);
                    bool hasMasks = Plausible(mp), hasCh = Plausible(chp);
                    var masks = hasMasks ? Read(mp, nb * 8) : default(Block);
                    var ch = hasCh ? Read(chp, nb * 0x40) : default(Block);
                    for (int k = 0; k < nb; k++)
                    {
                        long mat = bases.Ptr(k * 8);
                        if (!Plausible(mat)) continue;
                        list.Add(new CamoBase { Material = mat, Mask = hasMasks ? masks.Ptr(k * 8) : 0, Entry = e, Channel = hasCh ? ReadCamoChannel(ch, k * 0x40) : null });
                    }
                }
            }
            return slots;
        }

        static CamoChannel ReadCamoChannel(Block b, int o)
        {
            return new CamoChannel
            {
                Material = b.Ptr(o), Tx = b.Float(o + 0x08), Ty = b.Float(o + 0x0C), Sx = b.Float(o + 0x10), Sy = b.Float(o + 0x14),
                Rotation = b.Float(o + 0x18), NormalBlend = b.Float(o + 0x1C), GlossBlend = b.Float(o + 0x20), Tint = b.UInt(o + 0x24),
                Detail = b.Ptr(o + 0x28), DetailHeight = b.Float(o + 0x30), DetailSx = b.Float(o + 0x34), DetailSy = b.Float(o + 0x38),
                Flags = b.UShort(o + 0x3C),
            };
        }

        string CamoMaterialName(long material) { return Plausible(material) ? Bo4Asset.MaterialBaseName(N(Read(material, 8).Hash(0))) : ""; }
        string CamoImageName(long image) { return Plausible(image) ? GdtImageName(N(Read(image, 0x28).Hash(0x20))) : ""; }

        readonly Dictionary<long, string> camoMaskCache = new Dictionary<long, string>();

        /// <summary>A base material's camo mask: the table's own mask when it has one, else the material's camoMaskMap.</summary>
        string CamoMask(CamoBase b)
        {
            if (Plausible(b.Mask)) return CamoImageName(b.Mask);
            string m;
            if (camoMaskCache.TryGetValue(b.Material, out m)) return m;
            m = "";
            try
            {
                var t = ReadMaterialTextures(Read(b.Material, MaterialSize)).Find(x => x.Semantic == "camoMaskMap" && x.Image != 0);
                if (t != null) m = GdtImageName(t.ImageName);
            }
            catch (Exception) { }
            camoMaskCache[b.Material] = m;
            return m;
        }

        /// <summary>The camo mask images a camo table's entries name (both the BO4 table and its _t7 twin write them as
        /// camo_mask_N): the table's own mask, else the base material's camoMaskMap. BO3 materials have no camo mask slot, so
        /// a material export never writes them.</summary>
        internal List<long> CamoMaskPointers(long table)
        {
            var r = new HashSet<long>();
            foreach (var b in ReadCamoSlots(table).SelectMany(s => s))
            {
                if (Plausible(b.Mask)) { r.Add(b.Mask); continue; }
                try
                {
                    var t = ReadMaterialTextures(Read(b.Material, MaterialSize)).Find(x => x.Semantic == "camoMaskMap" && x.Image != 0);
                    if (t != null) r.Add(t.Image);
                }
                catch (Exception) { }
            }
            return r.ToList();
        }

        string DescribeCamoTable(long header)
        {
            var slots = ReadCamoSlots(header);
            int used = slots.Count(s => s.Count > 0);
            var mats = new HashSet<long>(slots.SelectMany(s => s).Where(b => b.Channel != null).Select(b => b.Channel.Material));
            int over = Enumerable.Range(0, slots.Count).Count(i => i > Bo3CamoChunks.Last()[1] && slots[i].Count > 0);
            return string.Format("{0} camos ({1} slots), {2} camo materials{3}", used, slots.Count, mats.Count, over > 0 ? ", " + over + " past BO3's index 330" : "");
        }

        // one BO3 part: base materials (+ masks) sharing a replacement material / transform
        sealed class Bo3CamoPart { public List<CamoBase> Bases = new List<CamoBase>(); public List<KeyValuePair<string, string>> Settings; }

        // the BO3 fields of a BO4 channel (replacement material, transform, normal / gloss use, detail normal)
        List<KeyValuePair<string, string>> Bo3CamoSettings(CamoChannel ch)
        {
            var f = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (k, v) => f.Add(new KeyValuePair<string, string>(k, v));
            string detail = CamoImageName(ch.Detail);
            add("material", CamoMaterialName(ch.Material));
            add("trans_x", F(ch.Tx)); add("trans_y", F(ch.Ty));
            add("scale_x", F(ch.Sx == 0 ? 1 : ch.Sx)); add("scale_y", F(ch.Sy == 0 ? 1 : ch.Sy));
            // BO4 radians -> BO3 fraction of a circle
            float rot = (float)(ch.Rotation / (2 * Math.PI)); rot -= (float)Math.Floor(rot);
            add("rotation", F(rot));
            // BO4's blends: 0 = camo map, 1 = the weapon's (BO3's normal_amount / gloss_blend tooltips); BO3's use* switches
            // turn the weapon map on in the camo at all
            add("useNormalMap", ch.NormalBlend > 0 ? "1" : "0"); add("normal_amount", F(ch.NormalBlend));
            add("useGlossMap", ch.GlossBlend > 0 ? "1" : "0"); add("gloss_blend", F(ch.GlossBlend));
            add("detail_normal_map", detail);
            add("detail_normal_height", F(detail.Length > 0 ? ch.DetailHeight : 1));
            add("detail_normal_scale_x", F(detail.Length > 0 && ch.DetailSx > 0 ? ch.DetailSx : 8));
            add("detail_normal_scale_y", F(detail.Length > 0 && ch.DetailSy > 0 ? ch.DetailSy : 8));
            return f;
        }

        // a slot's base materials grouped by channel into BO3's 2 parts of <= Bo3MaxBaseMaterials (weapon first); what doesn't fit is reported
        List<Bo3CamoPart> Bo3CamoParts(List<CamoBase> slot, List<string> notes, int index)
        {
            var parts = new List<Bo3CamoPart>();
            var seen = new HashSet<long>();
            // (the slot is already one table's materials) bigger channel groups first, masked bases first in a group, so BO3's
            // 2-part cap drops the unmasked ones first
            var groups = slot.Where(b => b.Channel != null && seen.Add(b.Material)).GroupBy(b => b.Channel.Key)
                .OrderByDescending(g => g.Count()).ToList();
            foreach (var g in groups)
            {
                var bases = g.OrderBy(b => CamoMaskRank(b)).ToList();
                for (int i = 0; i < bases.Count; i += Bo3MaxBaseMaterials)
                    parts.Add(new Bo3CamoPart { Bases = bases.Skip(i).Take(Bo3MaxBaseMaterials).ToList(), Settings = Bo3CamoSettings(bases[0].Channel) });
            }
            if (parts.Count > 2)
            {
                notes.Add(string.Format("camo {0}: {1} base materials dropped (BO3 has 2 parts of {2})", index, parts.Skip(2).Sum(p => p.Bases.Count), Bo3MaxBaseMaterials));
                parts = parts.Take(2).ToList();
            }
            if (slot.Any(b => b.Channel != null && b.Channel.Tint != 0 && b.Channel.Tint != 0xFFFFFFFF))
                notes.Add(string.Format("camo {0}: BO4 albedo tint not carried over (BO3 has no field)", index));
            return parts;
        }

        // which bases BO3's 2-part cap keeps first: a real mask image, then a $ stand-in ($white), then none (screws, springs)
        int CamoMaskRank(CamoBase b) { string m = CamoMask(b); return m.Length == 0 ? 2 : m.StartsWith("$") ? 1 : 0; }

        static void AddCamoPart(List<KeyValuePair<string, string>> f, int part, int c, List<CamoBase> bases, Func<CamoBase, string> baseName,
            Func<CamoBase, string> mask, List<KeyValuePair<string, string>> settings)
        {
            string p = "material" + part + "_" + c + "_";
            f.Add(new KeyValuePair<string, string>(p + "numBaseMaterials", bases.Count.ToString()));
            for (int i = 0; i < bases.Count; i++)
            {
                f.Add(new KeyValuePair<string, string>(p + "base_material_" + (i + 1), baseName(bases[i])));
                f.Add(new KeyValuePair<string, string>(p + "camo_mask_" + (i + 1), mask(bases[i])));
            }
            foreach (var s in settings) f.Add(new KeyValuePair<string, string>(p + s.Key, s.Value));
        }

        static void AppendCamoTable(StringBuilder sb, string name, List<string> camos)
        {
            var f = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("configstringFileType", "WEAPONCAMOTABLE"),
                new KeyValuePair<string, string>("numCamoTables", camos.Count.ToString()) };
            for (int i = 0; i < camos.Count; i++) f.Add(new KeyValuePair<string, string>("table_" + (i + 1).ToString("00") + "_name", camos[i]));
            GdtEntry(sb, name, "weaponcamotable", f);
        }

        string ExportCamoTable(long header)
        {
            string name = Bo3CamoName(CamoTableName(header));
            var slots = ReadCamoSlots(header);
            var notes = new List<string>();
            var sb = new StringBuilder(GdtOpen());

            // ---- BO4's camos: slot N = BO3 camo index N. As BO3's stock camos keep an attachment's camo on its attachment
            // unique, the weapon's table holds only the gun's own materials (CamoGunMaterials) and each attachment gets its
            // own table (CamoGroupTable - its attachment unique's camo key)
            // the camo setting picks the tables (2026-10-31): T8 = BO4's tables only, T7 = the _t7 twins only (BO3's stock camos -
            // nothing of BO4's camo materials is used), neither = both (only when a table is exported by hand)
            bool writeT8 = WeaponCamoMode != "bo3", writeT7 = WeaponCamoMode != "bo4";
            var weaponMats = CamoGunMaterials(header, slots);
            var groups = CamoAttachmentGroups(header, slots, weaponMats);
            int camos = 0;
            if (writeT8)
            {
                camos = AppendT8Tables(sb, name, FilterSlots(slots, weaponMats), notes);
                foreach (var g in groups) AppendT8Tables(sb, CamoGroupTable(name, g, false), FilterSlots(slots, new HashSet<long>(g.Materials)), notes);
            }
            else notes.Add("camo setting T7: BO4's own camo tables not written (the weapon names the _t7 twin, BO3's stock camos)");
            int over = Enumerable.Range(0, slots.Count).Count(i => i > Bo3CamoChunks.Last()[1] && slots[i].Count > 0);
            if (over > 0) notes.Add(over + " camos past index 330 left out (BO3's baseIndex stops at 256)");
            if (slots.Count > 0 && slots[0].Count > 0) notes.Add("camo 0 left out (BO3 camo index 0 = no camo)");
            int unowned = slots.SelectMany(s => s).Select(b => b.Material).Distinct().Count(m => !weaponMats.Contains(m) && !groups.Any(g => g.Materials.Contains(m)));
            if (unowned > 0) notes.Add(unowned + " base materials left out: on neither this gun's models nor a loaded attachment model (other skins' / guns' materials)");
            notes.Insert(0, string.Format("BO4 camos: weapon table {0} + {1} attachment tables ({2})", name, groups.Count, string.Join(", ", groups.Select(g => CamoGroupTable(name, g, false)))));

            // ---- BO3's stock camos on the same split (the _t7 tables)
            string t7 = writeT7 ? ExportCamoTableT7(header, name, slots, notes) : null;
            if (t7 != null) sb.Append(t7);
            if (!writeT7) notes.Add("camo setting T8: the _t7 twin (BO3's stock camos) not written");

            sb.Append(GdtClose());
            var head = new StringBuilder();
            head.Append("// BO4 camo table " + name + ": " + camos + " weaponcamo assets in table " + name + (t7 != null ? ", BO3 stock camos in table " + name + "_t7" : "") + "\n");
            head.Append("// Camo / base materials and mask images are referenced by name - export them from the Material / Image lists.\n");
            foreach (var n in notes.Distinct().Take(40)) head.Append("// " + n + "\n");
            return head.ToString() + sb.ToString();
        }

        // the slots with only these base materials (entries keep their index, so the attachment grouping still works)
        static List<List<CamoBase>> FilterSlots(List<List<CamoBase>> slots, HashSet<long> mats)
        {
            return slots.Select(s => s.Where(b => mats.Contains(b.Material)).ToList()).ToList();
        }

        // one BO4-camo table: weaponcamo assets of up to 75 camos (base1 / 76 / 151 / 226 / 256) + the weaponcamotable listing
        // them; returns how many weaponcamo assets it wrote
        int AppendT8Tables(StringBuilder sb, string table, List<List<CamoBase>> slots, List<string> notes)
        {
            Func<CamoBase, string> baseName = b => CamoMaterialName(b.Material);
            var camos = new List<string>();
            foreach (var chunk in Bo3CamoChunks)
            {
                int last = Enumerable.Range(chunk[0], chunk[1] - chunk[0] + 1).Where(i => i < slots.Count && slots[i].Count > 0).DefaultIfEmpty(-1).Max();
                if (last < 0) continue;
                string cname = table + "_base" + chunk[0];
                var f = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("configstringFileType", "WEAPONCAMO"),
                    new KeyValuePair<string, string>("numCamos", (last - chunk[0] + 1).ToString()), new KeyValuePair<string, string>("baseIndex", chunk[0].ToString()) };
                for (int i = chunk[0]; i <= last; i++)
                {
                    if (i >= slots.Count || slots[i].Count == 0) continue;
                    var parts = Bo3CamoParts(slots[i], notes, i);
                    for (int p = 0; p < parts.Count; p++) AddCamoPart(f, p + 1, i - chunk[0] + 1, parts[p].Bases, baseName, CamoMask, parts[p].Settings);
                }
                GdtEntry(sb, cname, "weaponcamo", f);
                camos.Add(cname);
            }
            if (camos.Count > 0) AppendCamoTable(sb, table, camos);
            return camos.Count;
        }

        /// <summary>The camo table an attachment unique's camo key names: the attachment table (CamoGroupTable) holding its models'
        /// materials, BO4 camos or BO3 stock camos (_t7) per WeaponCamoMode; "" if none.</summary>
        string AttachmentCamoTable(long camoTable, IEnumerable<long> models)
        {
            if (camoTable == 0 || WeaponCamoMode == "none") return "";
            var slots = ReadCamoSlots(camoTable);
            var weaponMats = CamoGunMaterials(camoTable, slots);
            var mine = new HashSet<long>(models.SelectMany(ModelMaterials));
            var best = CamoAttachmentGroups(camoTable, slots, weaponMats).Select(g => new { G = g, Hits = g.Materials.Count(mine.Contains) }).Where(g => g.Hits > 0).OrderByDescending(g => g.Hits).FirstOrDefault();
            if (best == null) return "";
            return CamoGroupTable(Bo3CamoName(CamoTableName(camoTable)), best.G, WeaponCamoMode == "bo3");
        }

        // ---- who a camo table's base materials belong to. BO4's camo entries don't say: the ICR-7's gun is entry 0 of each
        // slot, the Cordite's its LAST entry (entry 0 there is the barrel attachment) - so it's decided by models instead.
        sealed class CamoGroup { public string Key; public bool Shared; public List<long> Materials = new List<long>(); }

        // the materials of the models the weapon file itself carries: its view / world model and every attach slot model (the
        // Cordite's clip on tag_clip) - of the weapon using this table with the shortest name (the base weapon, not its
        // _upgraded / operator copies). Without one loaded: the materials only wpn_ models carry.
        HashSet<long> CamoGunMaterials(long table, List<List<CamoBase>> slots)
        {
            var mats = new HashSet<long>();
            long best = 0; string bestName = null;
            foreach (long w in weaponHeaders ?? new HashSet<long>())
            {
                try { if (Read(w, WeaponSize).Ptr(0xa28) != table) continue; } catch (Exception) { continue; }
                string n = N(Read(w, 8).Hash(0));
                if (bestName == null || n.Length < bestName.Length) { best = w; bestName = n; }
            }
            if (best != 0)
            {
                var b = Read(best, WeaponSize);
                var fields = new List<int> { 0xa70, 0xcc8 };
                for (int s = 0; s < 10; s++) fields.Add(0xa88 + s * 0x20);
                foreach (int f in fields) { long m = FirstModel(b, f); if (m != 0) mats.UnionWith(ModelMaterials(m)); }
                mats.IntersectWith(slots.SelectMany(s => s).Select(c => c.Material));
                return mats;
            }
            foreach (long m in slots.SelectMany(s => s).Select(c => c.Material).Distinct())
            {
                var carriers = ModelsUsing(m).Select(h => N(Read(h, 8).Hash(0))).ToList();
                if (carriers.Any(n => n.StartsWith("wpn_")) && !carriers.Any(n => n.StartsWith("attach_"))) mats.Add(m);
            }
            return mats;
        }

        // every other base material goes to the attachment model carrying it - the one an attachment unique of this table uses
        // when there is one, else the shortest-named - grouped by that model's short name. A model named for this gun
        // (attach_t8_smg_capacity_ext_mag_03 for camo_t8_smg_capacity) is the gun's own attachment; any other (optics,
        // silencers, foregrips: the same model on every gun) is Shared and gets one table for all guns. Materials no loaded
        // attach_ model carries (other skins' / guns') are left out.
        List<CamoGroup> CamoAttachmentGroups(long table, List<List<CamoBase>> slots, HashSet<long> gunMats)
        {
            var auModels = new HashSet<long>();
            foreach (long a in attachmentUniqueHeaders ?? new HashSet<long>())
                try { var b = Read(a, AttachmentUniqueSize); if (b.Ptr(0x408) == table) auModels.UnionWith(AuModels(b)); } catch (Exception) { }
            string stem = Regex.Replace(Bo3CamoName(CamoTableName(table)), "^camo_(t8_)?", "");
            var groups = new Dictionary<string, CamoGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (long m in slots.SelectMany(s => s).Select(b => b.Material).Distinct())
            {
                if (gunMats.Contains(m)) continue;
                var carriers = ModelsUsing(m).Select(h => new { H = h, N = N(Read(h, 8).Hash(0)) }).Where(c => c.N.StartsWith("attach_")).ToList();
                if (carriers.Count == 0) continue;
                var pick = carriers.OrderBy(c => auModels.Contains(c.H) ? 0 : 1).ThenBy(c => c.N.Length).ThenBy(c => c.N, StringComparer.Ordinal).First();
                // an optic's ADS model is the same attachment (attach_t8_optic_mms_ads -> optic_mms); the gun's own attachments
                // drop the gun's name (camo_t8_smg_capacity_barrel, not ..._smg_capacity_smg_capacity_barrel)
                string key = Regex.Replace(T7AttachmentSuffix(pick.N), "_ads(_wz|_\\d+)?$", "");
                bool shared = stem.Length == 0 || key.IndexOf(stem, StringComparison.OrdinalIgnoreCase) < 0;
                if (!shared) key = Regex.Replace(key, "^(wz_)?" + Regex.Escape(stem) + "_", "$1");
                CamoGroup g;
                if (!groups.TryGetValue(key, out g)) groups[key] = g = new CamoGroup { Key = key, Shared = shared };
                g.Materials.Add(m);
            }
            foreach (var g in groups.Values) g.Materials = g.Materials.OrderBy(m => CamoMaterialName(m), StringComparer.Ordinal).ToList();
            return groups.Values.OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        }

        /// <summary>An attachment's camo table: &lt;table&gt;_&lt;attachment&gt; (_t7_ for BO3's stock camos) for the gun's own
        /// attachments; camo_t8_attach_&lt;attachment&gt; (+ _t7) for shared ones, so every gun names the same table.</summary>
        static string CamoGroupTable(string table, CamoGroup g, bool t7)
        {
            return g.Shared ? "camo_t8_attach_" + g.Key + (t7 ? "_t7" : "") : table + (t7 ? "_t7_" : "_") + g.Key;
        }

        // The BO3 stock-camo table template - source_data\camo_table_template.gdt is the user's own file (not in the Steam
        // manifests; made 2018 to fill a table the mod tools lack, confirmed correct 2026-10-21): (weaponcamo name suffix, baseIndex, numCamos, per camo index + part the
        // replacement material and its settings). Shipped as dictionaries\bo3_camo_table_template.gdt (a copy of it - the
        // exporter never reads the Black Ops III / Steam folder for it; 2026-11-02), never written.
        sealed class StockCamo { public string Suffix; public int BaseIndex, NumCamos; public Dictionary<string, List<KeyValuePair<string, string>>> Parts = new Dictionary<string, List<KeyValuePair<string, string>>>(); }
        List<StockCamo> stockCamos;

        List<StockCamo> StockCamos()
        {
            if (stockCamos != null && stockCamos.Count > 0) return stockCamos;
            stockCamos = new List<StockCamo>();
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_camo_table_template.gdt");
            if (!File.Exists(path)) return stockCamos;
            string text = File.ReadAllText(path);
            var entries = Regex.Matches(text, "(?s)\\t\"(\\w+)\" \\( \"(\\w+)\\.gdf\" \\)\\s*\\{(.*?)\\n\\t\\}").Cast<Match>().ToList();
            var table = entries.FirstOrDefault(e => e.Groups[2].Value == "weaponcamotable");
            if (table == null) return stockCamos;
            var order = Regex.Matches(table.Groups[3].Value, "\"table_\\d+_name\" \"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            string prefix = table.Groups[1].Value;
            foreach (var cname in order)
            {
                var e = entries.FirstOrDefault(x => x.Groups[1].Value == cname && x.Groups[2].Value == "weaponcamo");
                if (e == null) continue;
                var kv = Regex.Matches(e.Groups[3].Value, "\"(\\w+)\" \"([^\"]*)\"").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
                int bi, nc; int.TryParse(kv.ContainsKey("baseIndex") ? kv["baseIndex"] : "1", out bi); int.TryParse(kv.ContainsKey("numCamos") ? kv["numCamos"] : "0", out nc);
                var sc = new StockCamo { Suffix = cname.StartsWith(prefix) ? cname.Substring(prefix.Length) : "_" + cname, BaseIndex = bi, NumCamos = nc };
                foreach (var k in kv)
                {
                    var m = Regex.Match(k.Key, "^material([12])_(\\d+)_(\\w+)$");
                    if (!m.Success || Regex.IsMatch(m.Groups[3].Value, "^(numBaseMaterials|base_material_\\d+|camo_mask_\\d+)$")) continue;
                    string key = m.Groups[1].Value + "_" + m.Groups[2].Value;
                    List<KeyValuePair<string, string>> l;
                    if (!sc.Parts.TryGetValue(key, out l)) sc.Parts[key] = l = new List<KeyValuePair<string, string>>();
                    l.Add(new KeyValuePair<string, string>(m.Groups[3].Value, k.Value));
                }
                stockCamos.Add(sc);
            }
            return stockCamos;
        }

        // ---- XModel materials (retail XModel +0xb8 -> {u16 count, Material** list}; debug meshMaterials): which models carry a
        // material, to tell the weapon's own camo materials from each attachment's
        Dictionary<long, List<long>> modelsByMaterial;   // material header -> models using it
        readonly Dictionary<long, HashSet<long>> modelMaterials = new Dictionary<long, HashSet<long>>();

        HashSet<long> ModelMaterials(long model)
        {
            HashSet<long> s;
            if (modelMaterials.TryGetValue(model, out s)) return s;
            s = new HashSet<long>();
            try
            {
                long mm = Read(model, 0xc0).Ptr(0xb8);
                if (Plausible(mm))
                {
                    var h = Read(mm, 0x10); int n = h.UShort(0); long lp = h.Ptr(8);
                    if (n > 0 && n <= 256 && Plausible(lp)) { var l = Read(lp, n * 8); for (int i = 0; i < n; i++) if (Plausible(l.Ptr(i * 8))) s.Add(l.Ptr(i * 8)); }
                }
            }
            catch (Exception) { }
            modelMaterials[model] = s;
            return s;
        }

        List<long> ModelsUsing(long material)
        {
            if (modelsByMaterial == null)
            {
                modelsByMaterial = new Dictionary<long, List<long>>();
                foreach (long m in modelHeaders ?? new HashSet<long>())
                    foreach (long mat in ModelMaterials(m))
                    {
                        List<long> l;
                        if (!modelsByMaterial.TryGetValue(mat, out l)) modelsByMaterial[mat] = l = new List<long>();
                        l.Add(m);
                    }
            }
            List<long> r;
            return modelsByMaterial.TryGetValue(material, out r) ? r : new List<long>();
        }

        /// <summary>The short name of an attachment model for its _t7 camo table: attach_t8_loot_ar_standard_bolt_hical_view ->
        /// ar_standard_bolt_hical (view / world share the table).</summary>
        public static string T7AttachmentSuffix(string model)
        {
            string s = Regex.Replace(model, "^(attach_t8_loot_|attach_t8_|wpn_t8_loot_|wpn_t8_|attach_)", "");
            return Regex.Replace(s, "_(view|world)$", "");
        }

        // BO3 keeps an attachment's camo on its attachment unique (its own camo table, like stock camo_t7_attach_ext_mag_ar_arak),
        // so the _t7 export is one table for the weapon (the materials of the models that carry the weapon body - the gun and
        // its default mag) plus one per attachment model, each with every BO3 stock camo from the mod tools' template
        string ExportCamoTableT7(long header, string name, List<List<CamoBase>> slots, List<string> notes)
        {
            var stock = StockCamos();
            if (stock.Count == 0) { notes.Add("no _t7 tables: dictionaries\\bo3_camo_table_template.gdt is missing from the exporter's folder"); return null; }
            var all = slots.SelectMany(s => s).GroupBy(b => b.Material).Select(g => g.First()).ToList();
            if (all.Count == 0) return null;
            // masked materials first in each table, so BO3's 20-material cap drops the unmasked ones (screws, springs...) first
            Func<IEnumerable<CamoBase>, List<CamoBase>> ordered = l => l.OrderBy(b => CamoMaskRank(b)).ThenBy(b => CamoMaterialName(b.Material), StringComparer.Ordinal).ToList();
            var weaponMats = CamoGunMaterials(header, slots);
            var weapon = ordered(all.Where(b => weaponMats.Contains(b.Material)));
            var groups = CamoAttachmentGroups(header, slots, weaponMats);
            var sb = new StringBuilder();
            AppendT7Tables(sb, name + "_t7", weapon, stock, notes);
            foreach (var g in groups) AppendT7Tables(sb, CamoGroupTable(name, g, true), ordered(g.Materials.Select(m => all.First(b => b.Material == m))), stock, notes);
            notes.Add(string.Format("_t7: weapon table {0} ({1} materials) + {2} attachment tables ({3})", name + "_t7", weapon.Count, groups.Count, string.Join(", ", groups.Select(g => CamoGroupTable(name, g, true)))));
            return sb.ToString();
        }

        // one _t7 table: the template's camo assets (ship, dlc1_base76...) on these base materials - part 1 the first
        // Bo3MaxBaseMaterials, part 2 the rest (the template's part 2 settings, or part 1's where it has none)
        void AppendT7Tables(StringBuilder sb, string table, List<CamoBase> bases, List<StockCamo> stock, List<string> notes)
        {
            if (bases.Count == 0) return;
            if (bases.Count > 2 * Bo3MaxBaseMaterials) notes.Add(string.Format("{0}: {1} base materials, BO3 takes {2} - the rest left out", table, bases.Count, 2 * Bo3MaxBaseMaterials));
            var part1 = bases.Take(Bo3MaxBaseMaterials).ToList();
            var part2 = bases.Skip(Bo3MaxBaseMaterials).Take(Bo3MaxBaseMaterials).ToList();
            Func<CamoBase, string> baseName = b => CamoMaterialName(b.Material);
            var camos = new List<string>();
            foreach (var sc in stock.Take(Bo3MaxCamoTables))
            {
                string cname = table + sc.Suffix;
                var f = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("configstringFileType", "WEAPONCAMO"),
                    new KeyValuePair<string, string>("numCamos", sc.NumCamos.ToString()), new KeyValuePair<string, string>("baseIndex", sc.BaseIndex.ToString()) };
                for (int c = 1; c <= Math.Min(sc.NumCamos, Bo3MaxCamos); c++)
                {
                    List<KeyValuePair<string, string>> p1, p2;
                    sc.Parts.TryGetValue("1_" + c, out p1); sc.Parts.TryGetValue("2_" + c, out p2);
                    Func<List<KeyValuePair<string, string>>, bool> has = p => p != null && p.Any(k => k.Key == "material" && k.Value.Length > 0);
                    if (!has(p1)) continue; // stock index with no camo
                    if (!has(p2)) p2 = p1;
                    AddCamoPart(f, 1, c, part1, baseName, CamoMask, p1);
                    if (part2.Count > 0) AddCamoPart(f, 2, c, part2, baseName, CamoMask, p2);
                }
                GdtEntry(sb, cname, "weaponcamo", f);
                camos.Add(cname);
            }
            AppendCamoTable(sb, table, camos);
        }

        JObj RawCamoTable(long header)
        {
            var o = new JObj();
            o.Add("name", CamoTableName(header));
            var slots = ReadCamoSlots(header);
            var list = new List<object>();
            for (int s = 0; s < slots.Count; s++)
            {
                if (slots[s].Count == 0) continue;
                var so = new JObj();
                so.Add("index", s);
                so.Add("bases", slots[s].Select(b =>
                {
                    var bo = new JObj();
                    bo.Add("entry", b.Entry); bo.Add("material", CamoMaterialName(b.Material)); bo.Add("mask", Plausible(b.Mask) ? CamoImageName(b.Mask) : "");
                    if (b.Channel != null)
                    {
                        var ch = b.Channel;
                        bo.Add("camoMaterial", CamoMaterialName(ch.Material)); bo.Add("translation", new List<object> { ch.Tx, ch.Ty }); bo.Add("scale", new List<object> { ch.Sx, ch.Sy });
                        bo.Add("rotationRadians", ch.Rotation); bo.Add("normalBlend", ch.NormalBlend); bo.Add("glossBlend", ch.GlossBlend); bo.Add("albedoTint", ch.Tint.ToString("x8"));
                        bo.Add("detailMap", CamoImageName(ch.Detail)); bo.Add("detailHeight", ch.DetailHeight); bo.Add("detailScale", new List<object> { ch.DetailSx, ch.DetailSy });
                        bo.Add("replaceFlags", ch.Flags);
                    }
                    return (object)bo;
                }).ToList());
                list.Add(so);
            }
            o.Add("slots", list);
            return o;
        }
    }
}
