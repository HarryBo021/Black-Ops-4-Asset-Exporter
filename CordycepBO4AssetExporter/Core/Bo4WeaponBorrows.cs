using System;
using System.Collections.Generic;
using System.Linq;

namespace CordycepBO4AssetExporter.Core
{
    // ---- What a weapon borrows from other weapons. A weapon's family is every weapon on the same gun: the same view model,
    // or the same gun name (smg_capacity_t8_zm / _wz / _upgraded_zm - Blackout's versions have their own view models). For the rest:
    //   anims: the gun joint names an anim drives against each weapon's parts (gun, mag, attachment models), a numbered
    //     series counting as one name (JointKind: mag bullet countdowns). Another weapon's parts having more of them = made
    //     for that gun (the Cordite's swim_to_land drives the pump shotgun's pump / shell joints): borrowed - not exported
    //     with the weapon, it stays a missing asset. A tie with another weapon that uses it too (jump / fall / walk / ADS
    //     anims drive no gun joint) has no data to go on, so (the user's call) its name decides: named for this gun
    //     (vm_smg_capacity_jump) = its own, named for another loaded gun = that gun's (left out), hashed or named for no gun
    //     = shared. A gun's names: its weapon name before _t8, and its art name - the longest stem most of the anims only it
    //     uses share (the MX9, smg_standard, plays vm_mp9_*).
    //   models: used by another weapon too (its own model tables or its attachment uniques) = shared. Nothing in the data
    //     names an owner: generic optics sit in some guns' own tables (the quickscope sniper's built-in ACOG), and BO4 places
    //     no attachment model at zero on any gun, so AU placement can't either.
    //   materials: used by another weapon's models too = shared. images: used by another weapon's materials too = shared.
    // A shared model / material / image named for this gun (its weapon or art name: mtl_attach_t8_lmg_titan_rails -> the
    // LMG) is its own after all - nothing in the data says otherwise, so the name decides, as for anims.
    // What a weapon export does with them (decisions: research\weapon_export_decisions.md): made for another gun = left out;
    // shared = exported once into the plain per-type GDT (t8_<type>.gdt, never the GDT box) unless a GDT already has it; a
    // gun exporting its own asset claims it from the per-type GDT into its own GDT / folder.
    public sealed partial class Bo4AssetExporter
    {
        public sealed class WeaponBorrow
        {
            public string Kind, Name;
            public long Header;
            /// <summary>True: made for another weapon (a weapon export leaves it out). False: shared with other weapons (exported once to the per-type GDT).</summary>
            public bool Borrowed;
            /// <summary>The weapon it was made for (borrowed) / the other weapons using it (shared).</summary>
            public string Owner;
            public string Detail;
            /// <summary>Shared, but its name names a loaded gun (its weapon or art name): that gun's folder (wpn_t8_smg_mp9). A
            /// weapon export writes it into that gun's GDT + model_export folder, even when that gun doesn't use it (user,
            /// 2026-11-19: attach_t8_smg_mp9_silencer_02 -> wpn_t8_smg_mp9). Null: nobody's (own model GDT / per-type GDT).</summary>
            public string NamedFolder;
        }

        // the folders (and GDT names) a family's guns export into, as a weapon export names them: each weapon's family folder,
        // else its gun model without _view / _world / _dw / _lh. A family can have several gun models (pistol_standard_zm on
        // wpn_t7_mr6, pistol_standard_t8_zm on wpn_t8_pistol_standard). Shortest weapon name first (plain before upgraded)
        List<string> FamilyFolders(WeaponIndex ix, long family)
        {
            var folders = new List<string>();
            foreach (long w in ix.Weapons.Where(q => ix.Family[q] == family).OrderBy(q => ix.Names[q].Length).ThenBy(q => ix.Names[q], StringComparer.Ordinal))
            {
                string f = null;
                try { string ff = WeaponFamilyFolder(w); if (!string.IsNullOrEmpty(ff)) f = Bo4Asset.SafeFileName(ff); } catch (Exception) { }
                if (f == null)
                    try
                    {
                        var ps = WeaponParts(w);
                        if (ps.Count > 0 && !string.IsNullOrEmpty(ps[0].Model) && !ps[0].Model.StartsWith("hash_"))
                            f = Bo4Asset.SafeFileName(System.Text.RegularExpressions.Regex.Replace(ViewWorldStem(ps[0].Model) ?? ps[0].Model, "_(dw|lh)$", ""));
                    }
                    catch (Exception) { }
                if (f != null && !folders.Contains(f, StringComparer.OrdinalIgnoreCase)) folders.Add(f);
            }
            return folders;
        }

        // every loaded weapon's parts, model and anim users - built once per load (SetWeaponAssetHeaders resets it)
        sealed class WeaponIndex
        {
            public List<long> Weapons = new List<long>();
            public Dictionary<long, long> Family = new Dictionary<long, long>();               // weapon -> its gun
            public Dictionary<long, HashSet<string>> Joints = new Dictionary<long, HashSet<string>>(); // weapon -> its parts' joints
            public Dictionary<long, HashSet<string>> JointKinds = new Dictionary<long, HashSet<string>>(); // the same as JointKind names
            public Dictionary<long, HashSet<long>> OwnModels = new Dictionary<long, HashSet<long>>();  // weapon -> its own tables' models
            public Dictionary<long, HashSet<long>> AuModels = new Dictionary<long, HashSet<long>>();   // weapon -> its AUs' models (not in its own tables)
            public Dictionary<long, HashSet<long>> AnimUsers = new Dictionary<long, HashSet<long>>();  // anim -> weapons
            public Dictionary<long, HashSet<long>> MaterialFamilies;                                   // material -> families (lazy)
            public Dictionary<long, HashSet<long>> ImageFamilies;                                      // image -> families (lazy)
            public Dictionary<long, string> Names = new Dictionary<long, string>();
            public List<KeyValuePair<string, long>> Tokens = new List<KeyValuePair<string, long>>();       // gun name token -> family, longest first
            public HashSet<long> NoGun = new HashSet<long>();                                          // weapons whose gun model draws nothing
        }

        // a joint's name with its series number cut (tag_bullet_deplete_sqtl_05_animate -> tag_bullet_deplete_sqtl_#_animate):
        // a mag's bullet countdown is one joint name however many bullets it holds, so a bigger mag doesn't out-score the gun
        // an anim was made for (vm_ar_accurate_swim_from_land: 30 bullets, the AR's mag has 17, the LMG Spray's 25)
        static string JointKind(string joint)
        {
            return System.Text.RegularExpressions.Regex.Replace(joint, "_\\d+(?=_|$)", "_#");
        }

        // a weapon name's gun token: smg_capacity_t8_zm -> smg_capacity (before _t8, else without _zm / _mp / _wz / _upgraded...)
        static string GunToken(string weapon)
        {
            if (string.IsNullOrEmpty(weapon) || weapon.StartsWith("hash_")) return null;
            string n = weapon.ToLowerInvariant();
            int t8 = n.IndexOf("_t8");
            if (t8 > 0) n = n.Substring(0, t8);
            else
            {
                string[] suffixes = { "_zm", "_mp", "_wz", "_cp", "_upgraded", "_dw", "_lh" };
                for (bool cut = true; cut; ) { cut = false; foreach (var s in suffixes) if (n.EndsWith(s)) { n = n.Substring(0, n.Length - s.Length); cut = true; } }
            }
            return n.Length >= 4 ? n : null;
        }

        // each family's art name: the anims only that family uses, vm_ cut off; the longest underscore stem at least half of
        // them (and 3 or more) start with - vm_mp9_idle, vm_mp9_reload... -> mp9. A stem two families claim is nobody's.
        List<KeyValuePair<string, long>> ArtTokens(WeaponIndex ix)
        {
            var names = new Dictionary<long, List<string>>();
            foreach (var kv in ix.AnimUsers)
            {
                var fams = kv.Value.Select(w => ix.Family[w]).Distinct().ToList();
                if (fams.Count != 1) continue;
                string n;
                try { n = AnimAssetName(kv.Key); } catch (Exception) { continue; }
                if (!n.StartsWith("vm_")) continue;
                List<string> l;
                if (!names.TryGetValue(fams[0], out l)) names[fams[0]] = l = new List<string>();
                l.Add(n.Substring(3).ToLowerInvariant());
            }
            var claims = new Dictionary<string, List<long>>();
            foreach (var kv in names)
            {
                var counts = new Dictionary<string, int>();
                foreach (var n in kv.Value)
                    for (int i = n.IndexOf('_'); i > 0; i = n.IndexOf('_', i + 1)) { string p = n.Substring(0, i); int c; counts.TryGetValue(p, out c); counts[p] = c + 1; }
                var best = counts.Where(c => c.Value >= 3 && c.Value * 2 >= kv.Value.Count && c.Key.Length >= 3).OrderByDescending(c => c.Key.Length).Select(c => c.Key).FirstOrDefault();
                if (best == null) continue;
                List<long> f;
                if (!claims.TryGetValue(best, out f)) claims[best] = f = new List<long>();
                f.Add(kv.Key);
            }
            return claims.Where(c => c.Value.Count == 1).Select(c => new KeyValuePair<string, long>(c.Key, c.Value[0])).ToList();
        }

        // the family an asset's name is named for: the longest gun token in it, between underscores (null: hashed / none)
        static long? NamedFamily(WeaponIndex ix, string name, long prefer)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith("hash_")) return null;
            string n = "_" + name.ToLowerInvariant() + "_";
            foreach (var kv in ix.Tokens)
            {
                if (!n.Contains("_" + kv.Key + "_")) continue;
                // the same token on this weapon's own family wins (its upgraded / other-mode versions can be other families)
                var same = ix.Tokens.Where(o => o.Key == kv.Key).Select(o => o.Value).ToList();
                return same.Contains(prefer) ? prefer : same[0];
            }
            return null;
        }

        WeaponIndex weaponIndex;
        readonly object weaponIndexLock = new object();

        WeaponIndex Index()
        {
            lock (weaponIndexLock)
            {
                if (weaponIndex != null) return weaponIndex;
                var ix = new WeaponIndex();
                var gunModel = new Dictionary<long, long>(); // weapon -> its own gun model (before families join)
                foreach (long w in WeaponHeaders)
                {
                    List<WeaponPart> parts;
                    try { parts = WeaponParts(w); } catch (Exception) { continue; }
                    ix.Weapons.Add(w);
                    ix.Names[w] = WeaponName(w);
                    ix.Family[w] = parts.Count > 0 ? parts[0].Header : w;
                    if (parts.Count > 0) gunModel[w] = parts[0].Header;
                    ix.Joints[w] = new HashSet<string>(parts.SelectMany(p => p.Joints), StringComparer.OrdinalIgnoreCase);
                    ix.JointKinds[w] = new HashSet<string>(ix.Joints[w].Select(JointKind), StringComparer.OrdinalIgnoreCase);
                    try { ix.OwnModels[w] = new HashSet<long>(WeaponModelHeaders(w)); } catch (Exception) { ix.OwnModels[w] = new HashSet<long>(); }
                    List<long> auModels;
                    try { auModels = WeaponAttachmentModels(w); } catch (Exception) { auModels = parts.Where(p => !p.IsGun).Select(p => p.Header).ToList(); }
                    ix.AuModels[w] = new HashSet<long>(auModels.Where(m => !ix.OwnModels[w].Contains(m)));
                    try
                    {
                        foreach (long a in WeaponViewAnims(w))
                        {
                            HashSet<long> users;
                            if (!ix.AnimUsers.TryGetValue(a, out users)) ix.AnimUsers[a] = users = new HashSet<long>();
                            users.Add(w);
                        }
                    }
                    catch (Exception) { }
                }
                // one family per gun name too: every family with a weapon of that name joins the first one's
                var canon = new Dictionary<long, long>();
                Func<long, long> root = null;
                root = f => { long p; return canon.TryGetValue(f, out p) && p != f ? root(p) : f; };
                var byToken = new Dictionary<string, long>();
                foreach (long w in ix.Weapons)
                {
                    string token = GunToken(ix.Names[w]);
                    if (token == null) continue;
                    long first;
                    if (!byToken.TryGetValue(token, out first)) { byToken[token] = ix.Family[w]; continue; }
                    long a = root(first), b = root(ix.Family[w]);
                    if (a != b) canon[b] = a;
                }
                // ...and per gun model: a dual-wield / left-hand gun (wpn_t8_smg_handling_dw_view) is its base gun's
                var byStem = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                foreach (long w in ix.Weapons)
                {
                    string gn; try { gn = N(Read(ix.Family[w], 8).Hash(0)); } catch (Exception) { continue; }
                    if (gn.StartsWith("hash_")) continue;
                    string stem = System.Text.RegularExpressions.Regex.Replace(ViewWorldStem(gn) ?? gn, "_(dw|lh)$", "");
                    long first;
                    if (!byStem.TryGetValue(stem, out first)) { byStem[stem] = ix.Family[w]; continue; }
                    long a = root(first), b = root(ix.Family[w]);
                    if (a != b) canon[b] = a;
                }
                // ...and per base weapon (W+0x70): variants of one weapon on different gun models - the specialist levels
                // (hero_scepter_lv1..3: their vm_zom_scepter_* anims went to t8_xanims as "shared", 2026-11-04)
                var byBase = new Dictionary<long, long>();
                foreach (long w in ix.Weapons)
                {
                    long key = WeaponFamilyKey(w);
                    if (key == 0) continue;
                    long first;
                    if (!byBase.TryGetValue(key, out first)) { byBase[key] = ix.Family[w]; continue; }
                    long a = root(first), b = root(ix.Family[w]);
                    if (a != b) canon[b] = a;
                }
                // ...and per dual-wield pair (W+0x740, the weapon's own link): the halves are one gun even when their models' names
                // don't say so - the Spectral Shield's right hand is wpn_t8_zm_esc_shield_key_view, its left wpn_t8_zm_esc_shield_door_view
                var byRef = new Dictionary<string, List<long>>();
                foreach (long w in ix.Weapons)
                {
                    string r = Bo3WeaponRef(ix.Names[w]);
                    List<long> l; if (!byRef.TryGetValue(r, out l)) byRef[r] = l = new List<long>(); l.Add(w);
                }
                foreach (long w in ix.Weapons)
                {
                    string partner;
                    try { partner = Bo3WeaponRef(HashName(Read(w, WeaponSize), 0x740)); } catch (Exception) { continue; }
                    List<long> others;
                    if (partner.Length == 0 || partner.StartsWith("hash_") || !byRef.TryGetValue(partner, out others)) continue;
                    foreach (long p in others)
                    {
                        long a = root(ix.Family[w]), b = root(ix.Family[p]);
                        if (a != b) canon[b] = a;
                    }
                }
                foreach (long w in ix.Weapons) ix.Family[w] = root(ix.Family[w]);
                // weapons with no gun of their own: their gun is the engine's placeholder - the model its built-in defaultweapon
                // holds (viewmodel_default: one 12-triangle test cube), or one that draws nothing. BO4's build parts you carry are
                // such weapons (zitem_spectral_shield_part_3_zm on viewmodel_default, holding the shield's key model; checked over
                // every loaded weapon 2026-11-08: only defaultweapon + the 6 zitem parts). They don't make the models / materials /
                // textures they hold "shared with another gun" (user, 2026-11-08: "this is all one weapon")
                long placeholder = 0;
                long defaultHash = HashDictionary.Hash("defaultweapon") & 0x7FFFFFFFFFFFFFFFL;
                foreach (long w in ix.Weapons)
                    if ((Read(w, 8).Hash(0) & 0x7FFFFFFFFFFFFFFFL) == defaultHash && gunModel.ContainsKey(w)) { placeholder = gunModel[w]; break; }
                foreach (long w in ix.Weapons)
                {
                    long gun;
                    if (!gunModel.TryGetValue(w, out gun)) continue;
                    bool draws;
                    try { draws = gun != placeholder && ModelMaterialPointers(gun).Any(); } catch (Exception) { draws = true; }
                    if (!draws) ix.NoGun.Add(w);
                }
                ix.Tokens = byToken.Select(kv => new KeyValuePair<string, long>(kv.Key, root(kv.Value))).ToList();
                ix.Tokens.AddRange(ArtTokens(ix).Where(kv => !ix.Tokens.Any(o => o.Key == kv.Key)));
                ix.Tokens = ix.Tokens.OrderByDescending(kv => kv.Key.Length).ToList();
                return weaponIndex = ix;
            }
        }

        // material -> the families whose models (own tables + AUs) use it
        Dictionary<long, HashSet<long>> MaterialFamilies(WeaponIndex ix)
        {
            lock (weaponIndexLock)
            {
                if (ix.MaterialFamilies != null) return ix.MaterialFamilies;
                var byModel = new Dictionary<long, List<long>>();
                var map = new Dictionary<long, HashSet<long>>();
                foreach (long w in ix.Weapons.Where(q => !ix.NoGun.Contains(q)))
                    foreach (long m in ix.OwnModels[w].Concat(ix.AuModels[w]))
                    {
                        List<long> mats;
                        if (!byModel.TryGetValue(m, out mats)) { try { mats = ModelMaterialPointers(m).Distinct().ToList(); } catch (Exception) { mats = new List<long>(); } byModel[m] = mats; }
                        foreach (long mat in mats)
                        {
                            HashSet<long> fams;
                            if (!map.TryGetValue(mat, out fams)) map[mat] = fams = new HashSet<long>();
                            fams.Add(ix.Family[w]);
                        }
                    }
                return ix.MaterialFamilies = map;
            }
        }

        // image -> the families whose models' materials use it
        Dictionary<long, HashSet<long>> ImageFamilies(WeaponIndex ix)
        {
            var mats = MaterialFamilies(ix);
            lock (weaponIndexLock)
            {
                if (ix.ImageFamilies != null) return ix.ImageFamilies;
                var map = new Dictionary<long, HashSet<long>>();
                foreach (var kv in mats)
                {
                    List<long> images;
                    try { images = MaterialImagePointers(kv.Key).Distinct().ToList(); } catch (Exception) { continue; }
                    foreach (long img in images)
                    {
                        HashSet<long> fams;
                        if (!map.TryGetValue(img, out fams)) map[img] = fams = new HashSet<long>();
                        fams.UnionWith(kv.Value);
                    }
                }
                return ix.ImageFamilies = map;
            }
        }

        // a family's name for the borrow lists: the member with this weapon's suffix (_zm...), else a named one, else any
        static string FamilyName(WeaponIndex ix, long family, string like)
        {
            var names = ix.Weapons.Where(w => ix.Family[w] == family).Select(w => ix.Names[w]).OrderBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal).ToList(); // acog_ar_accurate_t8_zm -> ar_accurate_t8_zm
            if (names.Count == 0) return "?";
            int us = like.LastIndexOf('_');
            string suffix = us > 0 ? like.Substring(us) : "";
            return names.FirstOrDefault(n => suffix.Length > 0 && n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && !n.StartsWith("hash_"))
                ?? names.FirstOrDefault(n => !n.StartsWith("hash_")) ?? names[0];
        }

        static string NamedFor(WeaponIndex ix, long? named, string me)
        {
            return named != null ? "named for " + FamilyName(ix, named.Value, me) + " (it goes into that gun's GDT and folder)" : "its name names no gun, so it's nobody's";
        }

        static string Names(IEnumerable<string> names)
        {
            var l = names.Distinct().ToList();
            return string.Join(", ", l.Take(3)) + (l.Count > 3 ? " +" + (l.Count - 3) : "");
        }

        /// <summary>What a weapon's anims and models (and those models' materials, when asked) take from other weapons.</summary>
        public List<WeaponBorrow> WeaponBorrows(long weapon, bool materials = true, Func<string, bool> gunPorted = null)
        {
            var list = new List<WeaponBorrow>();
            var ix = Index();
            if (!ix.Family.ContainsKey(weapon)) return list;
            long fam = ix.Family[weapon];
            string me = ix.Names[weapon];
            // a shared model / material / image named for another gun that isn't ported yet (gunPorted(<its gun's GDT>) false):
            // made for that gun - left out, a missing asset until that gun is exported, as its anims are (user, 2026-11-19)
            Func<long?, WeaponBorrow, WeaponBorrow> namedFor = (fam0, b) =>
            {
                if (fam0 == null) return b;
                // the family's ported gun GDT if it has one, else its first gun's (BO3's own GDTs never)
                var folders = FamilyFolders(ix, fam0.Value).Where(f => !IsBo3StockGdtFile(System.IO.Path.Combine("source_data", f + ".gdt"))).ToList();
                if (folders.Count == 0) return b;
                b.NamedFolder = gunPorted == null ? folders[0] : folders.FirstOrDefault(f => gunPorted(f + ".gdt")) ?? folders[0];
                if (gunPorted == null || gunPorted(b.NamedFolder + ".gdt")) return b;
                string owner = FamilyName(ix, fam0.Value, me);
                b.Detail = "named for " + owner + ", which isn't ported yet - left out until you export " + owner + " (other weapons use it too: " + b.Owner + ")";
                b.Owner = owner;
                b.Borrowed = true;
                return b;
            };
            var others = ix.Weapons.Where(w => ix.Family[w] != fam).ToList();

            // this gun's joints = every weapon of its family's parts: a dual-wield anim drives both hands' guns, and the left-hand
            // weapon alone has only the left gun - smg_fastburst out-scored the Saug's own dw anims 10 to 9 (2026-11-03)
            // (every gun is scored by its whole family, the others too)
            var kindsByFamily = ix.Weapons.GroupBy(w => ix.Family[w]).ToDictionary(g => g.Key, g => new HashSet<string>(g.SelectMany(w => ix.JointKinds[w]), StringComparer.OrdinalIgnoreCase));
            foreach (long a in WeaponViewAnims(weapon))
            {
                List<string> bones;
                try { bones = AnimBoneNames(a); } catch (Exception) { continue; }
                var driven = new HashSet<string>(bones.Select(JointKind), StringComparer.OrdinalIgnoreCase);
                Func<long, int> fit = w => driven.Count(kindsByFamily[ix.Family[w]].Contains);
                int score = fit(weapon);
                string name = AnimAssetName(a);
                // named for this gun (its weapon or art name) = its own, whatever the joints say: the joint count compares with
                // every loaded gun, and generic joint names let an unrelated gun win - all 32 of the MP40's vm_mp40_* went to
                // ar_galil_t8_zm (15 joint names to 10), a gun that doesn't even play them, so the MP40 export left them out
                // (user, 2026-11-22)
                var namedFirst = NamedFamily(ix, name, fam);
                if (namedFirst == fam) continue;
                var best = others.Select(w => new { W = w, N = fit(w) }).Where(o => o.N > score).OrderByDescending(o => o.N).ToList();
                if (best.Count > 0)
                {
                    int top = best[0].N;
                    string owner = FamilyName(ix, ix.Family[best[0].W], me);
                    list.Add(new WeaponBorrow { Kind = "Animation", Name = name, Header = a, Borrowed = true, Owner = owner,
                        Detail = string.Format("made for {0}: {1} of the joint names it drives are on {0}'s parts, {2} on {3}'s", owner, top, score, me) });
                    continue;
                }
                HashSet<long> users;
                if (!ix.AnimUsers.TryGetValue(a, out users)) continue;
                var tied = users.Where(w => ix.Family[w] != fam && fit(w) == score).Select(w => ix.Family[w]).Distinct().ToList();
                if (tied.Count == 0) continue;
                // no data to go on: the name, if it has one
                string why = score == 0 ? "drives no gun joint and other weapons use it too" : "fits other weapons that use it as well as " + me;
                var named = namedFirst;
                if (named != null && !users.Any(w => ix.Family[w] == named.Value))
                {
                    // named for a gun that doesn't play it (vm_mp9_jump: the MX9 has no jump anims, smg_fastfire plays them) -
                    // left to that gun it was never written by anyone. As for models / materials / images (2026-11-19): that
                    // gun's GDT + folder when it's ported, else left out until it is (user, 2026-11-22)
                    list.Add(namedFor(named, new WeaponBorrow { Kind = "Animation", Name = name, Header = a, Owner = Names(tied.Select(f => FamilyName(ix, f, me))),
                        Detail = why + " - " + NamedFor(ix, named, me) }));
                    continue;
                }
                if (named != null)
                {
                    string owner = FamilyName(ix, named.Value, me);
                    list.Add(new WeaponBorrow { Kind = "Animation", Name = name, Header = a, Borrowed = true, Owner = owner, Detail = why + " - named for " + owner });
                    continue;
                }
                list.Add(new WeaponBorrow { Kind = "Animation", Name = name, Header = a, Owner = Names(tied.Select(f => FamilyName(ix, f, me))),
                    Detail = why + ", and " + (name.StartsWith("hash_") ? "its name is hashed" : "its name names no loaded gun") + " - can't tell whose it is" });
            }

            var own = ix.OwnModels[weapon];
            var ownModels = new List<long>();
            foreach (long m in own.Concat(ix.AuModels[weapon]).Distinct())
            {
                // gunless weapons (carried build parts) share nothing with a gun; a gunless weapon itself still sees the gun
                var sharers = others.Where(w => !ix.NoGun.Contains(w) && (ix.OwnModels[w].Contains(m) || ix.AuModels[w].Contains(m))).Select(w => ix.Family[w]).Distinct().ToList();
                string mName = N(Read(m, 8).Hash(0));
                var mNamed = sharers.Count > 0 ? NamedFamily(ix, mName, fam) : null;
                if (sharers.Count == 0 || mNamed == fam) { ownModels.Add(m); continue; }
                list.Add(namedFor(mNamed, new WeaponBorrow { Kind = "Model", Name = mName, Header = m, Owner = Names(sharers.Select(f => FamilyName(ix, f, me))),
                    Detail = (own.Contains(m) ? "one of " + me + "'s own models" : me + " uses it through an attachment") + ", and other weapons use it too - " + NamedFor(ix, mNamed, me) }));
            }

            if (materials)
            {
                var famsByMat = MaterialFamilies(ix);
                var famsByImage = ImageFamilies(ix);
                var seen = new HashSet<long>();
                var ownMats = new List<long>();
                foreach (long m in ownModels)
                {
                    IEnumerable<long> mats;
                    try { mats = ModelMaterialPointers(m).ToList(); } catch (Exception) { continue; }
                    foreach (long mat in mats)
                    {
                        HashSet<long> fams;
                        if (!seen.Add(mat) || !famsByMat.TryGetValue(mat, out fams)) continue;
                        var sharers = fams.Where(f => f != fam).ToList();
                        if (sharers.Count == 0) { ownMats.Add(mat); continue; }
                        string name;
                        try { name = Bo4Asset.MaterialBaseName(N(Read(mat, 8).Hash(0))); } catch (Exception) { continue; }
                        var named = NamedFamily(ix, name, fam);
                        if (named == fam) { ownMats.Add(mat); continue; }
                        list.Add(namedFor(named, new WeaponBorrow { Kind = "Material", Name = name, Header = mat, Owner = Names(sharers.Select(f => FamilyName(ix, f, me))),
                            Detail = "other weapons' models use it too - " + NamedFor(ix, named, me) }));
                    }
                }
                // the own materials' textures other guns' materials use too
                var seenImg = new HashSet<long>();
                foreach (long mat in ownMats)
                {
                    List<long> images;
                    try { images = MaterialImagePointers(mat).ToList(); } catch (Exception) { continue; }
                    foreach (long img in images)
                    {
                        HashSet<long> fams;
                        if (!seenImg.Add(img) || !famsByImage.TryGetValue(img, out fams)) continue;
                        var sharers = fams.Where(f => f != fam).ToList();
                        if (sharers.Count == 0) continue;
                        string iName = N(Read(img, GfxImageSize).Hash(0x20));
                        var named = NamedFamily(ix, iName, fam);
                        if (named == fam) continue;
                        list.Add(namedFor(named, new WeaponBorrow { Kind = "Image", Name = iName, Header = img, Owner = Names(sharers.Select(f => FamilyName(ix, f, me))),
                            Detail = "other weapons' materials use it too - " + NamedFor(ix, named, me) }));
                    }
                }
            }
            return list;
        }
    }
}
