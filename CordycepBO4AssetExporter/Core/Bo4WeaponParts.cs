using System;
using System.Collections.Generic;
using System.Linq;

namespace CordycepBO4AssetExporter.Core
{
    // ---- A weapon's parts for the Animations tab's animated model (Add weapon…): its view model and every attachment model,
    // each placed as BO4 places it - all by pointer, so hashed names don't matter.
    //   anim -> weapon: the weapons whose anim table (+0x8b8) points at the anim
    //   weapon -> gun: its first view model (+0xa70), on the arms' joint the weapon names (+0x1184 viewmodelTag, script string)
    //   weapon -> attachments: the attachment uniques sharing its camo table (AU +0x408 == weapon +0xa28 - the weapon's own
    //     +0xa48 list only holds its none / default ones) plus that list; each AU's view models (two model sets, two models
    //     each, and the five base slots - every loot variant) with their tag, offset and rotation (pitch, yaw, roll). An empty
    //     tag is the gun's root, tag_weapon (the Cordite's extended mag / bolt carry their own reload / fire keys, so they
    //     hang off tag_weapon, not off the gun's own animated tag_clip / tag_bolt_animate their offsets land on). A tag the gun
    //     doesn't have belongs to another attachment (Blackout's tape on tag_ext_mag_01_attach).
    public sealed partial class Bo4AssetExporter
    {
        public sealed class WeaponPart
        {
            public string Model; public long Header;
            /// <summary>The model it goes on (null: the arms / the conversion rig - the gun itself), and that model's joint.</summary>
            public string ParentModel; public string Joint;
            public double[] Offset = new double[3], Rotation = new double[3];
            /// <summary>Where the placement comes from ("weapon viewmodelTag", "au_smg_capacity_t8_extclip set 0 model 1").</summary>
            public string Source;
            public List<string> Joints = new List<string>();
            public bool IsGun;
            /// <summary>Merged into the gun by its joints of the same name (the view mag: its root is the gun's tag_clip).</summary>
            public bool Merge;
        }

        /// <summary>The weapons whose anim table points at an anim.</summary>
        public List<long> WeaponsUsingAnim(long animHeader)
        {
            var list = new List<long>();
            if (weaponHeaders == null) return list;
            foreach (long w in weaponHeaders)
                try
                {
                    long table = Read(w, WeaponSize).Ptr(0x8b8);
                    if (!Plausible(table)) continue;
                    var t = Read(table, WeaponAnimSlots * 8);
                    for (int i = 0; i < WeaponAnimSlots; i++) if (t.Ptr(i * 8) == animHeader) { list.Add(w); break; }
                }
                catch (Exception) { }
            return list;
        }

        public IEnumerable<long> WeaponHeaders { get { return weaponHeaders ?? new HashSet<long>(); } }

        public string WeaponName(long w) { return N(Read(w, 8).Hash(0)); }

        public List<WeaponPart> WeaponParts(long weapon)
        {
            var parts = new List<WeaponPart>();
            var w = Read(weapon, WeaponSize);
            long gun = FirstModel(w, 0xa70);
            if (!IsModel(gun)) return parts;
            Func<long, string> modelName = h => N(Read(h, 8).Hash(0));
            Func<long, List<string>> joints = h => { try { return ReadModelBones(h).Select(b => b.Name).ToList(); } catch (Exception) { return new List<string>(); } };
            string vmTag = w.Int(0x1184) > 0 ? ScrString(w, 0x1184) : null;
            parts.Add(new WeaponPart { Model = modelName(gun), Header = gun, Joint = string.IsNullOrEmpty(vmTag) ? "tag_weapon_right" : vmTag, IsGun = true,
                Source = string.IsNullOrEmpty(vmTag) ? "the weapon's view model (no viewmodelTag - tag_weapon_right)" : "the weapon's view model, on its viewmodelTag", Joints = joints(gun) });
            var gunJoints = new HashSet<string>(parts[0].Joints, StringComparer.OrdinalIgnoreCase);

            // the weapon's own view mag (+0xb08: view mags, then world ones): merged into the gun on the joint they share
            long mag = FirstModel(w, 0xb08);
            if (IsModel(mag) && mag != gun)
            {
                var mj = joints(mag);
                // merged only when the mag's ROOT is on the gun (the Cordite: tag_clip). The MP40's mag is tag_clip >
                // tag_bullet_animate and its gun has only tag_bullet_animate: merged there, the animated model hung tag_clip off the
                // rig's root, so the reloads' tag_clip motion was converted against the wrong parent and the mag never moved in game.
                // Not merged it goes on the gun's root like the AR's, where the exported gun gets tag_clip too (GunExtraJoints;
                // user, 2026-11-22)
                var shared = mj.Count > 0 && gunJoints.Contains(mj[0]) ? new List<string> { mj[0] } : new List<string>();
                var mp = new WeaponPart { Model = modelName(mag), Header = mag, Joints = mj, ParentModel = parts[0].Model, Merge = shared.Count > 0, Joint = shared.Count > 0 ? shared[0] : "tag_weapon",
                    Source = shared.Count > 0 ? "the weapon's view mag, merged into the gun at " + shared[0] : "the weapon's view mag (shares no joint with the gun - on tag_weapon at its slot offset)" };
                // not merged: at the slot's offset, where BO4 rests the mag's root - the reloads' tag_clip translations are offsets
                // from there and their turns are about it (the gun's added tag_clip sits there too: GunExtraJoints, 2026-11-23)
                if (!mp.Merge) { double[] o, r; ViewMagPlacement(weapon, out o, out r); mp.Offset = o; mp.Rotation = r; }
                parts.Add(mp);
            }

            var aus = WeaponAus(w);

            var found = new Dictionary<long, WeaponPart>();
            foreach (long a in aus)
            {
                Block b; try { b = Read(a, AttachmentUniqueSize); } catch (Exception) { continue; }
                string au = N(b.Hash(0));
                int variants = Math.Max(1, Math.Min(16, b.Int(0xbc)));
                var slots = new List<Tuple<string, int, int, int, int>>();
                for (int s = 0; s < 2; s++)
                    for (int k = 0; k < 2; k++) { int io = 0xc0 + s * 0xf8 + 8 + k * 0x28; slots.Add(Tuple.Create("set " + s + " model " + k, io, io + 0x10, io + 0x18, io + 0x20)); }
                for (int k = 0; k < 5; k++) { int g = 0x2b0 + k * 0x20; slots.Add(Tuple.Create("base slot " + (k + 1), g, g + 8, g + 0x10, g + 0x18)); }
                foreach (var sl in slots)
                {
                    long arr = b.Ptr(sl.Item2);
                    if (!Plausible(arr)) continue;
                    var ms = Read(arr, variants * 8);
                    long tags = b.Ptr(sl.Item3), offs = b.Ptr(sl.Item4), rots = b.Ptr(sl.Item5);
                    for (int v = 0; v < variants; v++)
                    {
                        long m = ms.Ptr(v * 8);
                        if (!IsModel(m) || m == gun || m == mag || found.ContainsKey(m)) continue;
                        var trb = Plausible(tags) ? Read(tags + v * 4, 4) : new Block(new byte[4]);
                        string tag = trb.Int(0) > 0 ? ScrString(trb, 0) ?? "" : "";
                        var p = new WeaponPart { Model = modelName(m), Header = m, Joints = joints(m), Source = au + " " + sl.Item1 + (v > 0 ? " (variant " + v + ")" : "") };
                        if (Plausible(offs)) { var o = Read(offs + v * 12, 12); for (int c = 0; c < 3; c++) p.Offset[c] = Sane(o.Float(c * 4)); }
                        if (Plausible(rots)) { var r = Read(rots + v * 12, 12); for (int c = 0; c < 3; c++) p.Rotation[c] = Sane(r.Float(c * 4)); }
                        if (tag.Length == 0 || gunJoints.Contains(tag)) { p.ParentModel = parts[0].Model; p.Joint = tag.Length == 0 ? "tag_weapon" : tag; }
                        else p.Joint = tag; // another attachment's joint - resolved below
                        found[m] = p;
                    }
                }
            }
            // a tag on another attachment: the part that has that joint (it goes before this one)
            var list = found.Values.ToList();
            foreach (var p in list.Where(q => q.ParentModel == null))
            {
                // the base attachment (not a loot variant), shortest name first: tag_ext_mag_01_attach -> ext_mag_01, not ext_mag_01_uber
                var host = list.Where(q => q != p && q.Joints.Contains(p.Joint, StringComparer.OrdinalIgnoreCase))
                    .OrderBy(q => q.Source.Contains("variant") ? 1 : 0).ThenBy(q => q.Model.Length).FirstOrDefault();
                p.ParentModel = host != null ? host.Model : parts[0].Model;
                if (host == null) p.Source += " - its tag " + p.Joint + " is on no loaded model; on tag_weapon";
                if (host == null) p.Joint = "tag_weapon";
            }
            // hosts before the parts on them
            var ordered = new List<WeaponPart>();
            Action<WeaponPart> add = null;
            add = p => { if (ordered.Contains(p)) return; var host = list.FirstOrDefault(q => q.Model == p.ParentModel); if (host != null) add(host); ordered.Add(p); };
            foreach (var p in list.OrderBy(q => q.Source.Contains("variant") ? 1 : 0).ThenBy(q => q.Model, StringComparer.Ordinal)) add(p);
            parts.AddRange(ordered);
            return parts;
        }

        // the attachment uniques: the weapon's own list, then every one sharing its camo table
        List<long> WeaponAus(Block w)
        {
            var aus = new List<long>();
            long own = w.Ptr(0xa48);
            if (Plausible(own)) { var arr = Read(own, 64 * 8); for (int i = 0; i < 64; i++) { long a = arr.Ptr(i * 8); if (a == 0) break; if (attachmentUniqueHeaders != null && attachmentUniqueHeaders.Contains(a)) aus.Add(a); } }
            long camo = w.Ptr(0xa28);
            if (Plausible(camo) && attachmentUniqueHeaders != null)
                foreach (long a in attachmentUniqueHeaders) try { if (Read(a, 0x410).Ptr(0x408) == camo && !aus.Contains(a)) aus.Add(a); } catch (Exception) { }
            return aus;
        }

        /// <summary>Every model a weapon's attachment uniques put on it - view, view ADS and world, both model sets and the
        /// base attach slots, every loot variant (WeaponParts has only the view ones: the animated model's).</summary>
        public List<long> WeaponAttachmentModels(long weapon)
        {
            var list = new List<long>();
            foreach (long a in WeaponAus(Read(weapon, WeaponSize)))
            {
                Block b; try { b = Read(a, AttachmentUniqueSize); } catch (Exception) { continue; }
                int variants = Math.Max(1, Math.Min(16, b.Int(0xbc)));
                var arrays = new List<long>();
                for (int s = 0; s < 2; s++)
                    for (int k = 0; k < 4; k++)
                    {
                        int io = 0xc0 + s * 0xf8 + 8 + k * 0x28;   // view #1 / #2, world #1 / #2
                        arrays.Add(b.Ptr(io));
                        if (k < 2) arrays.Add(b.Ptr(io + 8));      // view ADS models
                    }
                for (int k = 0; k < 10; k++) arrays.Add(b.Ptr((k < 5 ? 0x2b0 : 0x350) + (k % 5) * 0x20)); // base slots, view then world
                foreach (long arr in arrays)
                {
                    if (!Plausible(arr)) continue;
                    var ms = Read(arr, variants * 8);
                    for (int v = 0; v < variants; v++) { long m = ms.Ptr(v * 8); if (IsModel(m) && !list.Contains(m)) list.Add(m); }
                }
            }
            return list;
        }

        bool modelPairsBuilt;

        /// <summary>Pairs hashed view and world models (ModelPairFolder) from the data: a weapon's view models (+0xa70) / view mags
        /// (+0xb08) and world models (+0xcc8) / world mags (+0xce0), an attachment unique's view #1 / #2 and world #1 / #2 and its
        /// base view / world slots - the same loot variant index is the same part. Named ones pair by name anyway.</summary>
        public void BuildModelPairs()
        {
            if (modelPairsBuilt) return;
            modelPairsBuilt = true;
            var pairs = new List<long[]>();
            Action<List<long>, List<long>> zip = (v, w) => { for (int i = 0; i < Math.Min(v.Count, w.Count); i++) pairs.Add(new[] { v[i], w[i] }); };
            foreach (long weapon in WeaponHeaders)
                try
                {
                    var w = Read(weapon, WeaponSize);
                    zip(ModelRun(w.Ptr(0xa70)), ModelRun(w.Ptr(0xcc8)));
                    zip(ModelRun(w.Ptr(0xb08)), ModelRun(w.Ptr(0xce0)));
                }
                catch (Exception) { }
            Func<long, int, List<long>> variantsOf = (arr, n) =>
            {
                var l = new List<long>();
                if (!Plausible(arr)) return l;
                var ms = Read(arr, n * 8);
                for (int v = 0; v < n; v++) l.Add(ms.Ptr(v * 8));
                return l;
            };
            foreach (long a in attachmentUniqueHeaders ?? new HashSet<long>())
                try
                {
                    var b = Read(a, AttachmentUniqueSize);
                    int n = Math.Max(1, Math.Min(16, b.Int(0xbc)));
                    var both = new List<int[]>();
                    for (int s = 0; s < 2; s++) for (int k = 0; k < 2; k++) { int io = 0xc0 + s * 0xf8 + 8 + k * 0x28; both.Add(new[] { io, io + 0x50 }); } // view #k, world #k
                    for (int k = 0; k < 5; k++) both.Add(new[] { 0x2b0 + k * 0x20, 0x350 + k * 0x20 });                                               // base slot view, world
                    foreach (var vw in both)
                    {
                        var v = variantsOf(b.Ptr(vw[0]), n); var w = variantsOf(b.Ptr(vw[1]), n);
                        for (int i = 0; i < Math.Min(v.Count, w.Count); i++) if (IsModel(v[i]) && IsModel(w[i])) pairs.Add(new[] { v[i], w[i] });
                    }
                }
                catch (Exception) { }
            foreach (var p in pairs)
            {
                if (p[0] == p[1]) continue;
                string vn = N(Read(p[0], 8).Hash(0)), wn = N(Read(p[1], 8).Hash(0));
                if (!vn.StartsWith("hash_") && !wn.StartsWith("hash_")) continue; // named: paired by name
                string folder = Bo4Asset.SafeFileName(ViewWorldStem(vn) ?? ViewWorldStem(wn) ?? vn);
                if (!ModelPairFolder.ContainsKey(vn)) ModelPairFolder[vn] = folder;
                if (!ModelPairFolder.ContainsKey(wn)) ModelPairFolder[wn] = folder;
            }
        }

        /// <summary>Every model a weapon's own model tables point at (view / world models and mags, every loot variant, the
        /// projectile and shield damage states) - the models exported with the weapon.</summary>
        public List<long> WeaponModelHeaders(long weapon)
        {
            var w = Read(weapon, WeaponSize);
            var list = new List<long>();
            foreach (var range in new[] { new[] { 0xa70, 0xbc8 }, new[] { 0xcc0, 0xd20 } })
                for (int f = range[0]; f < range[1]; f += 8)
                {
                    foreach (long q in ModelRun(w.Ptr(f))) if (!list.Contains(q)) list.Add(q);
                }
            foreach (int f in new[] { 0xec8, 0xed0, 0x1428, 0x1430, 0x1470, 0x1478, 0x14b8, 0x14c0 })
            {
                long q = w.Ptr(f);
                if (IsModel(q) && !list.Contains(q)) list.Add(q);
            }
            return list;
        }

        /// <summary>The weapon's viewmodel anims: its anim table's viewmodel slots (the third-person ones after them play on the
        /// player's body, not the arms).</summary>
        public List<long> WeaponViewAnims(long weapon)
        {
            var list = new List<long>();
            long table = Read(weapon, WeaponSize).Ptr(0x8b8);
            if (!Plausible(table)) return list;
            var t = Read(table, WeaponViewAnimSlots * 8);
            for (int s = 0; s < WeaponViewAnimSlots; s++) { long a = t.Ptr(s * 8); if (IsXAnim(a) && !list.Contains(a)) list.Add(a); }
            return list;
        }

        public string AnimAssetName(long anim) { return N(Read(anim, XAnimSize).Hash(0x70)); }
        static double Sane(float v) { return float.IsNaN(v) || Math.Abs(v) > 10000 ? 0 : v; }
    }
}
