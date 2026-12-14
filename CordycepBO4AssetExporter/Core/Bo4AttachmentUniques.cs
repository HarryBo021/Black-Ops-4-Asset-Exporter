using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- attachment uniques (BO4 pool 28 "attachmentunique", 0x960) -> BO3 attachmentunique.gdf entries.
    //
    // A weapon + attachment pair's models, camo, sounds and effects (au_ar_standard_t8_reflex). Retail keeps the debug ELF's
    // WeaponAttachmentUnique order (research\bo4_weapon_structs.txt) with names as XHashes and, like the weapon's own attach
    // slots, every model / tag / offset / rotation turned into a pointer to a per-loot-variant array (+0xbc variants; entry 0 =
    // the base model, the one BO3 gets). Measured over all 2003 loaded AUs (scratchpad auraw.cs / auhashes.cs / wordstats.cs,
    // 2026-10-20):
    //   +0x00 name, +0x18 display name, +0x28 description (localized), +0x50 / +0x58 HUD icon / attachment image, +0x60 type
    //   (BO4's eAttachment, alphabetical: Bo4AttachmentTypes), +0x78 alt weapon, +0xa8 hide tags (script strings, 0-ended)
    //   +0xc0 / +0x1b8 the two model sets (0xf8 each, BO3's attachment0_ / attachment1_): +0 association (eAttachment), +8 view
    //     model #1 / #2, +0x58 world model #1 / #2 (0x28 each: models*, ADS models*, tags*, offsets*, rotations*), +0xa8 / +0xb8
    //     / +0xc8 short / long name / description (localized), +0xd8 UI image, +0xe0 six BO4-only floats
    //   +0x2b0 / +0x350 the base weapon attach slots, 5 view + 5 world (0x20 each: models*, tags*, offsets*, rotations* - BO3's
    //     attachViewModel1..5: optic, optic ADS, optic 2, iron sights, clip); +0x408 camo table
    //   +0x420..+0x422 disable base attachment / disable base clip / override base offsets (extclip: disable clip, as BO3's),
    //     +0x424 / +0x430 base attachment view / world offset
    //   +0x480 / +0x484 reload ammo / start add, +0x489 segmented reload (speed reloader shotguns: 6 / 4) - unverified in game
    //   +0x500 hit location multipliers (float[21], the weapon's order), +0x508 damage int[6], +0x520 damage range float[6]
    //     (15000 / 16000 = BO3's maxDamageRange / minDamageRange defaults), +0x538 sound override mask
    //   +0x550.. sounds (AuSounds), +0x770 effect override mask, +0x778 / +0x780 view / world flash, +0x7a8 / +0x7b4 flash
    //     offsets (forward, right, up: extended barrels move it forward), +0x840 / +0x850 lasers (steadyaim = BO3's)
    //   +0x8bc / +0x8c0 ADS DOF start / end (BO3's 1.7 / 4.4), +0x8cc / +0x8cd left hand IK overrides, +0x8d0.. IK offset /
    //     rotation, prone offset / rotation (grips), +0x900 quick toss, +0x908 ammo count equipment, +0x90c / +0x910 start /
    //     max ammo (-1 = the weapon's)
    // Not mapped yet (research\weapon_unmapped_keys.md, "Attachment uniques"): the +0x410 table (398 entries of 3 variants - no
    // xanims in it, so BO4 doesn't override anims here), the reload / raise times at +0x454.., explosive / gadget numbers.
    public sealed partial class Bo4AssetExporter
    {
        const int AttachmentUniqueSize = 0x960;

        // BO4's eAttachment (alphabetical; gaps read off the AU names around them)
        static readonly string[] Bo4AttachmentTypes =
        {
            "none", "acog", "adsreload", "barrelchoke", "clantag", "custom1", "custom2", "custom3", null, null,
            "damage", "damage2", "dualoptic", "dw", "dynzoom", "elo", "extbarrel", "extbarrel2", "extclip", "extclip2",
            "extrapellets", "fastlockon", "fastreload", "fastreload2", "fmj", "fmj2", "gl", "grip", "grip2", "hipgrip",
            "holdbreath", "holo", "ir", "is", "killcounter", "mixclip", "mk", "mms", "null", "pistolscope",
            "quickdraw", "quickdraw2", "rangefinder", "recon", "reflex", "rf", "sf", "speedreloader", "stackfire", "stalker",
            "stalker2", "steadyaim", "steadyaim2", "supply", "suppressed", "swayreduc", "tacknife", "uber", "vzoom",
        };

        // XHash slot -> BO3 attachmentunique key (debug order; BO4's killcam fire pair has no BO3 key)
        static readonly KeyValuePair<int, string>[] AuSounds =
        {
            P(0x550, "fireSound"), P(0x560, "fireSoundPlayer"), P(0x570, "fireBurstSound"), P(0x580, "fireBurstSoundPlayer"),
            P(0x590, "loopFireSound"), P(0x5a0, "loopFireSoundPlayer"), P(0x5b0, "loopFireSoundLeft"), P(0x5c0, "loopFireSoundPlayerLeft"),
            P(0x5d0, "loopFireEndSound"), P(0x5e0, "loopFireEndSoundPlayer"), P(0x5f0, "startFireSound"), P(0x600, "startFireSoundPlayer"),
            P(0x610, "lastShotSound"), P(0x620, "lastShotSoundPlayer"), P(0x650, "killcamStartFireSound"), P(0x660, "killcamStartFireSoundPlayer"),
            P(0x670, "crackSound"),
        };
        static readonly KeyValuePair<int, string>[] AuBo4OnlySounds =
        {
            P(0x630, "fireKillcamSound"), P(0x640, "fireKillcamSoundPlayer"), P(0x680, "whizbySound"), P(0x690, "emptyFireSound"),
            P(0x6a0, "emptyFireSoundPlayer"), P(0x6b0, "spinLoopSound"), P(0x6c0, "spinLoopSoundPlayer"), P(0x6d0, "startSpinSound"),
            P(0x6e0, "startSpinSoundPlayer"), P(0x6f0, "stopSpinSound"), P(0x700, "stopSpinSoundPlayer"), P(0x710, "rotateLoopSound"),
            P(0x720, "rotateLoopSoundPlayer"), P(0x730, "rotateStopSound"), P(0x740, "rotateStopSoundPlayer"),
        };
        static readonly KeyValuePair<int, string>[] AuIkFloats =
        {
            P(0x8d0, "ikLeftHandOffsetF"), P(0x8d4, "ikLeftHandOffsetR"), P(0x8d8, "ikLeftHandOffsetU"),
            P(0x8dc, "ikLeftHandRotationP"), P(0x8e0, "ikLeftHandRotationY"), P(0x8e4, "ikLeftHandRotationR"),
            P(0x8e8, "ikLeftHandProneOffsetF"), P(0x8ec, "ikLeftHandProneOffsetR"), P(0x8f0, "ikLeftHandProneOffsetU"),
            P(0x8f4, "ikLeftHandProneRotationP"), P(0x8f8, "ikLeftHandProneRotationY"), P(0x8fc, "ikLeftHandProneRotationR"),
        };

        /// <summary>The BO3 entry name of a BO4 attachment unique: its own name, as BO3 looks AUs up by name
        /// (au_&lt;weapon root&gt;_&lt;attachment&gt; - smg_capacity_t8_zm + extclip -> au_smg_capacity_t8_extclip, like stock
        /// au_smg_standard_extclip). _t8 is added only when BO3 ships an AU of that name.</summary>
        public static string Bo3AttachmentUniqueName(string bo4)
        {
            if (bo4.StartsWith("hash_")) return bo4;
            return IsBo3StockEntry("attachmentunique", bo4) ? bo4 + "_t8" : bo4;
        }

        // ---- derived entries, as BO3's own weapons have them (smg_standard.gdt: au_smg_standard_none is the only full AU, every
        // au_smg_standard_<attachment> is [ "au_smg_standard_none" ] with just its own keys). An AU derives from its weapon's
        // _none AU when that's in the same export; nothing on disk is read.
        HashSet<string> auBatch;
        readonly Dictionary<long, KeyValuePair<string, List<KeyValuePair<string, string>>>> auBuildCache = new Dictionary<long, KeyValuePair<string, List<KeyValuePair<string, string>>>>();
        Dictionary<string, long> auByName;

        /// <summary>The attachment uniques being exported now (BO4 name -> header); empty = no derived entries.</summary>
        public void SetAttachmentUniqueDerivation(IEnumerable<KeyValuePair<string, long>> batch)
        {
            auByName = new Dictionary<string, long>();
            foreach (var a in batch) if (!auByName.ContainsKey(a.Key)) auByName[a.Key] = a.Value;
            auBatch = new HashSet<string>(auByName.Keys);
            auBuildCache.Clear();
            auComments.Clear();
        }

        /// <summary>The BO4 AU this one derives from (au_&lt;weapon&gt;_none in the same export), or null.</summary>
        string AuDerivedParent(string name)
        {
            if (auBatch == null || name.StartsWith("hash_") || name.EndsWith("_none")) return null;
            return auBatch.Where(p => p.EndsWith("_none") && name.StartsWith(p.Substring(0, p.Length - "none".Length)))
                .OrderByDescending(p => p.Length).FirstOrDefault();
        }

        static string Bo4AttachmentType(int id) { return id >= 0 && id < Bo4AttachmentTypes.Length && Bo4AttachmentTypes[id] != null ? Bo4AttachmentTypes[id] : "none"; }

        // BO3 only has its own attachment types: BO4's map like its attachments' attachmenttype (extclip2 -> extclip, elo -> none)
        static string Bo3AttachmentAssociation(int id) { return Bo3AttachmentType(Bo4AttachmentType(id)); }

        // the weapon part of an AU name, for model name guesses (au_ar_standard_t8_reflex -> ar_standard)
        static string AuStem(string name)
        {
            var m = Regex.Match(name, "^au_(.+?)_t8(_|$)");
            return m.Success ? m.Groups[1].Value : Regex.Replace(name, "^au_", "");
        }

        // entry 0 (the base, non-loot model) of a per-variant array
        long AuFirst(long arr) { return Plausible(arr) ? Read(arr, 8).Ptr(0) : 0; }

        string AuModel(long arr, string stem)
        {
            long m = AuFirst(arr);
            return IsModel(m) ? Bo3Unnamed(WeaponModelName(m, stem), "model") : "";
        }

        string AuTag(long arr)
        {
            if (!Plausible(arr)) return "";
            var rb = Read(arr, 4);
            return rb.Int(0) > 0 ? ScrString(rb, 0) ?? "" : "";
        }

        float[] AuVec(long arr)
        {
            var r = new float[3];
            if (!Plausible(arr)) return r;
            var v = Read(arr, 12);
            for (int c = 0; c < 3; c++) { float x = v.Float(c * 4); r[c] = float.IsNaN(x) || Math.Abs(x) > 10000 ? 0 : x; }
            return r;
        }

        // every model the AU names, all loot variants (camo group matching)
        List<long> AuModels(Block b)
        {
            int variants = Math.Max(1, Math.Min(16, b.Int(0xbc)));
            var arrays = new List<long>();
            for (int s = 0; s < 2; s++)
                for (int k = 0; k < 4; k++) { int io = 0xc0 + s * 0xf8 + 8 + k * 0x28; arrays.Add(b.Ptr(io)); arrays.Add(b.Ptr(io + 8)); }
            for (int k = 0; k < 10; k++) arrays.Add(b.Ptr(0x2b0 + k * 0x20));
            var models = new List<long>();
            foreach (long a in arrays.Where(Plausible))
            {
                var v = Read(a, variants * 8);
                for (int i = 0; i < variants; i++) { long m = v.Ptr(i * 8); if (IsModel(m) && !models.Contains(m)) models.Add(m); }
            }
            return models;
        }

        string AuImage(long p) { if (!Plausible(p)) return ""; string n = N(Read(p, 0x28).Hash(0x20)); return Bo3Unnamed(n, "image"); }

        string DescribeAttachmentUnique(long header)
        {
            var b = Read(header, AttachmentUniqueSize);
            var parts = new List<string> { "type " + Bo4AttachmentType(b.Int(0x60)) };
            int models = AuModels(b).Count;
            if (models > 0) parts.Add(models + " model" + (models == 1 ? "" : "s"));
            if (Plausible(b.Ptr(0x408))) parts.Add("camo " + CamoTableName(b.Ptr(0x408)));
            if (AuSounds.Any(s => b.Hash(s.Key) != 0)) parts.Add("sounds");
            if (Plausible(b.Ptr(0x778))) parts.Add("flash fx");
            return string.Join(", ", parts);
        }

        string ExportAttachmentUnique(long header)
        {
            string comment;
            var built = BuildAttachmentUnique(header, out comment);
            string name = built.Key, parent = AuDerivedParent(name);
            var sb = new StringBuilder(comment);
            sb.Append(GdtOpen());
            if (parent == null) GdtEntry(sb, Bo3AttachmentUniqueName(name), "attachmentunique", built.Value);
            else
            {
                string unused;
                var pv = new Dictionary<string, string>();
                foreach (var f in BuildAttachmentUnique(auByName[parent], out unused).Value) pv[f.Key] = f.Value;
                var diff = built.Value.Where(f => { string v; return !pv.TryGetValue(f.Key, out v) || v != f.Value; }).ToList();
                sb.Insert(0, "// Derived from " + Bo3AttachmentUniqueName(parent) + ": only the " + diff.Count + " keys that differ are listed.\n");
                sb.AppendFormat("\t\"{0}\" [ \"{1}\" ]\n\t{{\n", Bo3AttachmentUniqueName(name), Bo3AttachmentUniqueName(parent));
                foreach (var f in diff) sb.AppendFormat("\t\t\"{0}\" \"{1}\"\n", f.Key, f.Value);
                sb.Append("\t}\n");
            }
            sb.Append(GdtClose());
            return sb.ToString();
        }

        // the AU's BO4 name and full BO3 field list (+ its comment lines), cached for the export run so a parent is built once
        KeyValuePair<string, List<KeyValuePair<string, string>>> BuildAttachmentUnique(long header, out string comment)
        {
            KeyValuePair<string, List<KeyValuePair<string, string>>> cached;
            string cachedComment;
            if (auBuildCache.TryGetValue(header, out cached) && auComments.TryGetValue(header, out cachedComment)) { comment = cachedComment; return cached; }
            var b = Read(header, AttachmentUniqueSize);
            string name = N(b.Hash(0)), stem = AuStem(name);
            var fields = AwiDefaults("attachmentunique");
            // AddEntry_ keys built in the .awi's loops ("attachViewModel" + i, prefix + "ViewModel" + suffix) come out as their
            // stems - drop those and add the real keys below
            fields.RemoveAll(f => Regex.IsMatch(f.Key, "^attach(View|World)Model(Tag|OffsetX|OffsetPitch)?$"));
            var set = new Dictionary<string, string>(StringComparer.Ordinal);
            var notes = new List<string>();
            set["configstringFileType"] = "ATTACHMENTUNIQUEFILE";
            set["attachmenttype"] = Bo3AttachmentAssociation(b.Int(0x60));
            foreach (var l in new[] { P(0x18, "displayName"), P(0x28, "displayDesc") }) if (b.Hash(l.Key) != 0) set[l.Value] = Bo3LocalizeRef(b.Hash(l.Key));
            set["modHudIcon"] = AuImage(b.Ptr(0x50));
            set["attachmentImage"] = AuImage(b.Ptr(0x58));
            set["altWeapon"] = Bo3WeaponRef(HashName(b, 0x78));

            // camo: the group of the weapon's camo table holding this AU's models' materials (Bo4Camo.cs)
            set["camo"] = AttachmentCamoTable(b.Ptr(0x408), AuModels(b));

            // hide tags: BO3 stores 32 slots, each followed by a literal \r\n (as the weapon's)
            var hide = new List<string>();
            long hp = b.Ptr(0xa8);
            if (Plausible(hp))
            {
                var hb = Read(hp, 32 * 4);
                for (int k = 0; k < 32; k++) { if (hb.Int(k * 4) == 0) break; string s = ScrString(hb, k * 4); if (string.IsNullOrEmpty(s)) break; hide.Add(s); }
            }
            var hs = new StringBuilder();
            for (int k = 0; k < 32; k++) hs.Append(k < hide.Count ? hide[k] : "").Append("\\r\\n");
            set["hideTags"] = hs.ToString();

            // the two model sets (attachment0_ / attachment1_)
            string[] axes = { "X", "Y", "Z" }, rots = { "Pitch", "Yaw", "Roll" };
            var extra = new List<string>();
            for (int s = 0; s < 2; s++)
            {
                int ms = 0xc0 + s * 0xf8;
                string pre = "attachment" + s + "_";
                set[pre + "ModelAssociation"] = Bo3AttachmentAssociation(b.Int(ms));
                set[pre + "CosmeticVariantOverride"] = "";
                for (int k = 0; k < 4; k++)
                {
                    bool view = k < 2;
                    int io = ms + 8 + k * 0x28;
                    string kind = view ? "ViewModel" : "WorldModel", suf = "_model" + (k % 2);
                    set[pre + kind + suf] = AuModel(b.Ptr(io), stem);
                    if (view) set[pre + "ViewModelADS" + suf] = AuModel(b.Ptr(io + 8), stem);
                    set[pre + kind + "Tag" + suf] = AuTag(b.Ptr(io + 0x10));
                    float[] o = AuVec(b.Ptr(io + 0x18)), r = AuVec(b.Ptr(io + 0x20));
                    for (int c = 0; c < 3; c++) { set[pre + kind + "Offset" + axes[c] + suf] = F(o[c]); set[pre + kind + "Offset" + rots[c] + suf] = F(r[c]); }
                }
                foreach (var l in new[] { P(ms + 0xa8, "displayNameShort"), P(ms + 0xb8, "displayNameLong"), P(ms + 0xc8, "description") })
                    set[pre + l.Value] = b.Hash(l.Key) != 0 ? Bo3LocalizeRef(b.Hash(l.Key)) : "";
                set[pre + "uiMaterial"] = AuImage(b.Ptr(ms + 0xd8));
                var fl = Enumerable.Range(0, 6).Select(i => b.Float(ms + 0xe0 + i * 4)).ToList();
                if (fl.Any(v => v != 0)) extra.Add(pre + " +0xe0 " + string.Join(" ", fl.Select(F)));
            }

            // base weapon attach slots 1-5 (optic, optic ADS, optic 2, iron sights, clip), view then world
            for (int k = 0; k < 10; k++)
            {
                int g = (k < 5 ? 0x2b0 : 0x350) + (k % 5) * 0x20;
                string kind = k < 5 ? "View" : "World"; int n = k % 5 + 1;
                set["attach" + kind + "Model" + n] = AuModel(b.Ptr(g), stem);
                set["attach" + kind + "ModelTag" + n] = AuTag(b.Ptr(g + 8));
                float[] o = AuVec(b.Ptr(g + 0x10)), r = AuVec(b.Ptr(g + 0x18));
                for (int c = 0; c < 3; c++) { set["attach" + kind + "ModelOffset" + axes[c] + n] = F(o[c]); set["attach" + kind + "ModelOffset" + rots[c] + n] = F(r[c]); }
            }
            set["disableBaseWeaponAttachment"] = b.Byte(0x420) != 0 ? "1" : "0";
            set["disableBaseWeaponClip"] = b.Byte(0x421) != 0 ? "1" : "0";
            set["overrideBaseWeaponAttachmentOffsets"] = b.Byte(0x422) != 0 ? "1" : "0";
            for (int c = 0; c < 3; c++)
            {
                set["viewModelOffsetBaseAttachment" + axes[c]] = F(b.Float(0x424 + c * 4));
                set["worldModelOffsetBaseAttachment" + axes[c]] = F(b.Float(0x430 + c * 4));
            }

            // reload adds (unverified), hit locations, damage
            set["reloadAmmoAdd"] = b.Int(0x480).ToString();
            set["reloadStartAdd"] = b.Int(0x484).ToString();
            set["segmentedReload"] = b.Byte(0x489) != 0 ? "1" : "0";
            long loc = b.Ptr(0x500);
            if (Plausible(loc))
            {
                var lb = Read(loc, WeaponHitLocations.Length * 4);
                for (int k = 0; k < WeaponHitLocations.Length; k++) set[WeaponHitLocations[k]] = F(lb.Float(k * 4));
            }
            string[] dmg = { "damage", "damage2", "damage3", "damage4", "damage5", "minDamage" }, rng = { "maxDamageRange", "damageRange2", "damageRange3", "damageRange4", "damageRange5", "minDamageRange" };
            for (int k = 0; k < 6; k++) { set[dmg[k]] = b.Int(0x508 + k * 4).ToString(); set[rng[k]] = F(b.Float(0x520 + k * 4)); }

            // sounds, effects, lasers
            foreach (var s in AuSounds) set[s.Value] = HashName(b, s.Key);
            foreach (var s in AuBo4OnlySounds) { string v = HashName(b, s.Key); if (v.Length > 0) notes.Add(s.Value + " " + v + " (no BO3 attachmentunique key)"); }
            set["viewFlashEffect"] = WeaponFx(b.Ptr(0x778));
            set["worldFlashEffect"] = WeaponFx(b.Ptr(0x780));
            string[] fru = { "F", "R", "U" };
            for (int c = 0; c < 3; c++) { set["viewFlashOffset" + fru[c]] = F(b.Float(0x7a8 + c * 4)); set["worldFlashOffset" + fru[c]] = F(b.Float(0x7b4 + c * 4)); }
            foreach (var l in new[] { P(0x840, "laserType"), P(0x850, "laserTypeWorld") }) set[l.Value] = SupportRef(Bo4AssetType.Laser, b.Ptr(l.Key));

            // ADS depth of field, left hand IK (grips), ammo
            set["adsDofStart"] = F(b.Float(0x8bc));
            set["adsDofEnd"] = F(b.Float(0x8c0));
            set["overrideLeftHandIK"] = b.Byte(0x8cc) != 0 ? "1" : "0";
            set["overrideLeftHandProneIK"] = b.Byte(0x8cd) != 0 ? "1" : "0";
            foreach (var f in AuIkFloats) set[f.Value] = F(b.Float(f.Key));
            set["iCanDoQuickToss"] = b.Int(0x900).ToString();
            set["ammoCountEquipment"] = b.Int(0x908).ToString();
            if (b.Int(0x90c) >= 0) set["startAmmo"] = b.Int(0x90c).ToString();
            if (b.Int(0x910) >= 0) set["maxAmmo"] = b.Int(0x910).ToString();

            // loot variants BO3 can't hold (it has one model per slot)
            int variants = b.Int(0xbc);
            if (variants > 1) notes.Add(variants + " loot variants per model slot - BO3 gets entry 0 (the base model)");
            if (Plausible(b.Ptr(0x3f0))) notes.Add("+0x3f0 model " + Bo3Unnamed(WeaponModelName(b.Ptr(0x3f0), stem), "model") + " (BO4 only: projectile?)");
            if (Plausible(b.Ptr(0x400))) notes.Add("+0x400 effect " + WeaponFx(b.Ptr(0x400)) + " (BO4 only)");
            notes.AddRange(extra.Select(e => e + " (BO4-only floats)"));

            // every key the .awi's loops build - the GDF has them even when this AU leaves them empty
            var keys = new HashSet<string>(fields.Select(f => f.Key));
            foreach (var k in set.Keys.Where(k => !keys.Contains(k)).ToList()) { fields.Add(new KeyValuePair<string, string>(k, set[k])); keys.Add(k); }
            for (int i = 0; i < fields.Count; i++) { string v; if (set.TryGetValue(fields[i].Key, out v)) fields[i] = new KeyValuePair<string, string>(fields[i].Key, v); }
            fields.Sort((x, y) => string.CompareOrdinal(x.Key, y.Key));

            var sb = new StringBuilder();
            sb.Append("// BO4 attachment unique " + name + " -> BO3 attachmentunique.gdf " + Bo3AttachmentUniqueName(name) + " (keys BO4 has no value for keep BO3's attachmentunique.awi defaults)\n");
            sb.Append("// unverified: killcamStartFireSound slots (+0x650), reloadAmmoAdd / reloadStartAdd / segmentedReload (+0x480..)\n");
            foreach (var n in notes) sb.Append("// " + n + "\n");
            comment = sb.ToString();
            var result = new KeyValuePair<string, List<KeyValuePair<string, string>>>(name, fields);
            if (auBatch != null) { auBuildCache[header] = result; auComments[header] = comment; }
            return result;
        }
        readonly Dictionary<long, string> auComments = new Dictionary<long, string>();

        JObj RawAttachmentUnique(long header)
        {
            var b = Read(header, AttachmentUniqueSize);
            var o = new JObj();
            o.Add("name", N(b.Hash(0)));
            o.Add("type", Bo4AttachmentType(b.Int(0x60)));
            o.Add("camoTable", Plausible(b.Ptr(0x408)) ? CamoTableName(b.Ptr(0x408)) : "");
            string stem = AuStem(N(b.Hash(0)));
            o.Add("models", AuModels(b).Select(m => (object)WeaponModelName(m, stem)).ToList());
            var sounds = new JObj();
            foreach (var s in AuSounds.Concat(AuBo4OnlySounds)) { string v = HashName(b, s.Key); if (v.Length > 0) sounds.Add(s.Value, v); }
            o.Add("sounds", sounds);
            var words = new List<object>();
            for (int i = 0x420; i < AttachmentUniqueSize; i += 4) words.Add(b.Float(i));
            o.Add("floatsFrom0x420", words);
            return o;
        }
    }
}
