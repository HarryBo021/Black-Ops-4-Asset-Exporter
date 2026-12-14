using System;
using System.Collections.Generic;
using System.Linq;

namespace CordycepBO4AssetExporter.Core
{
    // ---- "Also export what it uses" (File types: each type's include toggles). An exported asset normally writes only itself
    // and names what it uses; a ticked rule also exports those assets (the ones loaded), and theirs in turn by their own
    // rules - a weapon pulls its effects, the effects their materials, the materials their images. Every reader below is a
    // pointer the asset's own export already follows (same offsets), so an included asset is exactly the one it names.
    public sealed partial class Bo4AssetExporter
    {
        public sealed class IncludeRule
        {
            public string Key, Group, Label, Tip;   // Group: the File types group (or Models / Weapons tab settings) the toggle shows under
            public Bo4AssetType[] Owners;           // the asset types it adds to
            internal Func<Bo4AssetExporter, Bo4Asset, IEnumerable<long>> Read;
            /// <summary>When set, the list entry of this type with that header (a collision map shares its model's header).</summary>
            public Bo4AssetType? Target;
        }

        static IncludeRule R(string key, string group, string label, string tip, Bo4AssetType[] owners, Func<Bo4AssetExporter, Bo4Asset, IEnumerable<long>> read, Bo4AssetType? target = null)
        {
            return new IncludeRule { Key = key, Group = group, Label = label, Tip = tip, Owners = owners, Read = read, Target = target };
        }

        static Bo4AssetType[] T(params Bo4AssetType[] t) { return t; }

        public static readonly IncludeRule[] IncludeRules =
        {
            R("material.images", "Materials", "Their textures (images)",
                "Exporting a material also exports the textures it uses (PNG + image entry). BO3's own stock images are referenced, not exported.",
                T(Bo4AssetType.Material), (x, a) => x.MaterialImagePointers(a.Header)),
            R("fx.materials", "Raw files", "Effects' materials",
                "Exporting an effect also exports the effect materials it draws with (into source_data\\t8_gfx.gdt).",
                T(Bo4AssetType.Fx), (x, a) => x.EffectVisualPointers(a.Header, false)),
            R("fx.effects", "Raw files", "Effects they spawn (runner effects)",
                "Exporting an effect also exports the effects its runner elements spawn.",
                T(Bo4AssetType.Fx), (x, a) => x.EffectVisualPointers(a.Header, true)),
            R("fx.models", "Raw files", "Effects' models",
                "Exporting an effect also exports the models its model elements spawn (blood droplets, shell casings...) - without them BO3 reports 'Unknown editor elem'.",
                T(Bo4AssetType.Fx), (x, a) => x.EffectModelPointers(a.Header)),
            R("beam.materials", "Beams", "Beams' materials",
                "Exporting a beam also exports its materials.",
                T(Bo4AssetType.Beam), (x, a) => x.Ptrs(x.Read(a.Header, BeamSize), 0x10, 0x18)),
            R("weapon.effects", "Weapons", "Their effects",
                "Weapons: flash, shell eject, projectile, trail, persistent... effects. Attachment uniques: their flash effects. Lasers: their impact effect. Tag FX: their effects. Physics presets: their trail effect.",
                T(Bo4AssetType.Weapon, Bo4AssetType.AttachmentUnique, Bo4AssetType.Laser, Bo4AssetType.TagFx, Bo4AssetType.PhysPreset), (x, a) => x.EffectPointers(a)),
            R("weapon.icons", "Weapons", "Weapons' icons (images)",
                "Exporting a weapon also exports its HUD / kill / gadget / dpad icons.",
                T(Bo4AssetType.Weapon), (x, a) => x.WeaponIconImages(a.Header).Values),
            R("weapon.camo", "Weapons", "Camo tables",
                "Exporting a weapon or attachment unique also exports the camo table it names - the one the camo setting picks (T8: BO4's, T7: the _t7 twin); none when the setting is neither.",
                T(Bo4AssetType.Weapon, Bo4AssetType.AttachmentUnique), (x, a) => x.WeaponCamoMode == "none" ? new long[0] : a.Type == Bo4AssetType.Weapon
                    ? x.Ptrs(x.Read(a.Header, WeaponSize), 0xa28) : x.Ptrs(x.Read(a.Header, AttachmentUniqueSize), 0x408)),
            R("weapon.support", "Weapons", "Tracers, rumbles, xcams, impact tables, tag FX, shared sounds, lasers, flame tables, AI accuracy graphs",
                "Exporting a weapon also exports the weapon-support assets it names (each named against BO3 as usual: BO3's own ones aren't written), and its AI accuracy graphs (.accu files in share\\raw\\accuracy). Attachment uniques: their lasers. Physics presets: their impact FX / sound tables.",
                T(Bo4AssetType.Weapon, Bo4AssetType.AttachmentUnique, Bo4AssetType.PhysPreset), (x, a) => x.SupportPointers(a)),
            R("support.contents", "Weapons", "What tracers, lasers and impact / sound tables use",
                "Tracers and lasers: their materials. Impact FX tables: their surface FX tables and entity FX impacts. Impact sound tables and shared weapon sounds: their surface sound defs. Entity FX impacts: their effects.",
                T(Bo4AssetType.Tracer, Bo4AssetType.Laser, Bo4AssetType.ImpactFxTable, Bo4AssetType.ImpactSoundsTable, Bo4AssetType.SharedWeaponSounds, Bo4AssetType.EntityFxImpacts), (x, a) => x.SupportContentPointers(a)),
            R("camo.materials", "Weapons", "Camo tables' camo materials and masks",
                "Exporting a camo table also exports the camo mask images its entries name (T8 and T7 tables both use them), and the camo materials its camos put on the weapon - those only with the camo setting on T8: T7 uses BO3's stock camos.",
                T(Bo4AssetType.WeaponCamo), (x, a) => x.CamoMaskPointers(a.Header).Concat(x.WeaponCamoMode == "bo3" ? new long[0] : x.ReadCamoSlots(a.Header).SelectMany(s => s).Where(b => b.Channel != null).Select(b => b.Channel.Material))),
            R("footstep.sounds", "Footstep tables", "Their surface sound defs",
                "Exporting a footstep table also exports the surface sound defs it plays.",
                T(Bo4AssetType.FootstepTable), (x, a) => x.Ptrs(x.Read(a.Header, FootstepTableSize), Enumerable.Range(0, 8).Select(m => XHashSize + m * 8).ToArray())),
            R("surfacefx.effects", "Surface FX tables", "Their effects",
                "Exporting a surface FX table also exports the effect it plays on each surface.",
                T(Bo4AssetType.SurfaceFxTable), (x, a) => x.Ptrs(x.Read(a.Header, SurfaceFxTableSize), Enumerable.Range(0, SurfaceCount).Select(i => XHashSize + i * 8).ToArray())),
            R("model.materials", "Models", "Their materials",
                "Exporting a model also exports the materials its surfaces use - every LOD's (a lower LOD can use different ones). Tick Materials > Their textures too for the images.",
                T(Bo4AssetType.XModel), (x, a) => x.ModelMaterialPointers(a.Header)),
            R("model.collmap", "Models", "Their collision maps",
                "Exporting a model also exports its collision brushes / physics shapes as its collmap .map (the GDT entry's CollisionMap names it).",
                T(Bo4AssetType.XModel), (x, a) => x.HasCollmap(a.Header) ? new[] { a.Header } : new long[0], Bo4AssetType.Collmap),
            R("model.physics", "Models", "Their physics presets",
                "Exporting a model also exports the physics preset its GDT entry names (into source_data\\t8_physpresets.gdt).",
                T(Bo4AssetType.XModel), (x, a) => x.Ptrs(x.Read(a.Header, XModelSize), 0x58)),
            R("model.submodels", "Models", "Their submodels",
                "Exporting a model also exports the models attached as its submodels (submodel0_Name...).",
                T(Bo4AssetType.XModel), (x, a) => x.SubmodelPointers(a.Header)),
        };

        /// <summary>The headers of the assets one rule adds for an asset (pointers; the caller keeps the loaded ones).</summary>
        public List<long> IncludedPointers(Bo4Asset asset, IncludeRule rule)
        {
            try { return rule.Read(this, asset).Where(p => p != 0).Distinct().ToList(); }
            catch (Exception) { return new List<long>(); } // unreadable: nothing added
        }

        IEnumerable<long> Ptrs(Block b, params int[] offsets) { return offsets.Select(o => b.Ptr(o)).Where(Plausible); }

        // every mesh's material list (XModel +0xb8, 0x18 per mesh: u16 count, Material**) - the same lists ReadLod names
        IEnumerable<long> ModelMaterialPointers(long model)
        {
            var x = Read(model, XModelSize);
            var list = new List<long>();
            if (!Plausible(x.Ptr(0xb8))) return list;
            for (int l = 0; l < 8; l++)
            {
                if (!Plausible(x.Ptr(0x78 + l * 8))) continue;
                var e = Read(x.Ptr(0xb8) + l * 0x18, 0x18);
                int n = e.UShort(0);
                if (n <= 0 || n > 1024 || !Plausible(e.Ptr(8))) continue;
                var p = Read(e.Ptr(8), n * 8);
                for (int i = 0; i < n; i++) list.Add(p.Ptr(i * 8));
            }
            return list.Where(Plausible);
        }

        // submodels: XModel +0x70, count byte +0x14a, 0x28 each starting with the model pointer (ReadSubmodels)
        IEnumerable<long> SubmodelPointers(long model)
        {
            var x = Read(model, XModelSize);
            int n = x.Byte(0x14a);
            if (n == 0 || !Plausible(x.Ptr(0x70))) return new long[0];
            var r = Read(x.Ptr(0x70), n * 0x28);
            return Enumerable.Range(0, n).Select(i => r.Ptr(i * 0x28)).Where(Plausible).ToList();
        }

        IEnumerable<long> MaterialImagePointers(long material)
        {
            return ReadMaterialTextures(Read(material, MaterialSize)).Where(t => t.Image != 0 && !t.IsPlaceholder).Select(t => t.Image);
        }

        // an effect's element visuals as ExportEfx reads them: runner elements (type 14) spawn effects, models (7) and the
        // inline light / lens flare / decal-volume types aside, the rest are materials
        IEnumerable<long> EffectVisualPointers(long header, bool runners)
        {
            var h = Read(header, FxEffectDefSize);
            int count = h.UShort(0x24) + h.UShort(0x26) + h.UShort(0x28);
            long ep = h.Ptr(0x30), fxHash = h.Hash(0);
            var list = new List<long>();
            for (int i = 0; i < count && ep != 0 && count <= 256; i++)
            {
                var e = Read(ep + (long)i * FxElemDefSize, FxElemDefSize);
                int type = e.Byte(0x264), visCount = e.Byte(0x26E);
                long vp = e.Ptr(0x00);
                // a zone image names what an element spawns on impact / death, emits and attaches, too (Cordycep: stubs)
                if (runners)
                    foreach (int o in new[] { 0xC8, 0xD8, 0xE8, 0xF8 })
                    {
                        long r = e.Ptr(o), loaded;
                        if (IsZoneRunnerHash(r) && fxByHash.TryGetValue(r & 0x7FFFFFFFFFFFFFFFL, out loaded)) list.Add(loaded);
                    }
                if (vp == 0 || type == 7 || type == 8 || type == 9 || type == 10 || type == 11 || type == 12) continue;
                if ((type == 14) != runners) continue;
                if (type == 14)
                {
                    // Cordycep's placeholders: the effect the running game names, when Cordycep's load has it
                    var targets = RunnerTargets(e);
                    for (int vi = 0; vi < targets.Count; vi++)
                    {
                        long p = targets[vi], real;
                        if (p == 0 || IsZoneRunnerHash(p)) continue; // (a zone's hash that stayed: that effect isn't loaded)
                        if (!FxSlotFreed(p)) { list.Add(p); continue; }
                        long n = LiveRunnerName(fxHash, i, vi);
                        if (n != 0 && fxByHash.TryGetValue(n, out real)) list.Add(real);
                    }
                    continue;
                }
                var found = new List<long>();
                if (type == 13) { var arr = Read(vp, Math.Max(visCount, 1) * 0x18); for (int k = 0; k < Math.Max(visCount, 1) * 3; k++) found.Add(arr.Ptr(k * 8)); }
                else if (visCount <= 1) found.Add(vp);
                else { var arr = Read(vp, visCount * 8); for (int k = 0; k < visCount; k++) found.Add(arr.Ptr(k * 8)); }
                list.AddRange(found);
            }
            return list.Where(p => p != 0);
        }

        // materials an effect's trail elements (type 5) draw -> that element's falloff angles (+0x228 / +0x22C)
        void TrailElementMaterials(long header, Dictionary<long, int[]> into)
        {
            var h = Read(header, FxEffectDefSize);
            int count = h.UShort(0x24) + h.UShort(0x26) + h.UShort(0x28);
            long ep = h.Ptr(0x30);
            for (int i = 0; i < count && ep != 0 && count <= 256; i++)
            {
                var e = Read(ep + (long)i * FxElemDefSize, FxElemDefSize);
                if (e.Byte(0x264) != 5 || e.Ptr(0x00) == 0) continue;
                int visCount = e.Byte(0x26E);
                var mats = new List<long>();
                if (visCount <= 1) mats.Add(e.Ptr(0x00));
                else { var arr = Read(e.Ptr(0x00), visCount * 8); for (int k = 0; k < visCount; k++) mats.Add(arr.Ptr(k * 8)); }
                foreach (long m in mats) if (m != 0 && !into.ContainsKey(m)) into[m] = new[] { e.Int(0x228), e.Int(0x22C) };
            }
        }

        // an effect's model elements' models (type 7: one model, or an array when there are several) - what ExportEfx names
        IEnumerable<long> EffectModelPointers(long header)
        {
            var h = Read(header, FxEffectDefSize);
            int count = h.UShort(0x24) + h.UShort(0x26) + h.UShort(0x28);
            long ep = h.Ptr(0x30);
            var list = new List<long>();
            for (int i = 0; i < count && ep != 0 && count <= 256; i++)
            {
                var e = Read(ep + (long)i * FxElemDefSize, FxElemDefSize);
                if (e.Byte(0x264) != 7) continue;
                int visCount = e.Byte(0x26E);
                long vp = e.Ptr(0x00);
                if (vp == 0) continue;
                if (visCount <= 1) list.Add(vp);
                else { var arr = Read(vp, visCount * 8); for (int k = 0; k < visCount; k++) list.Add(arr.Ptr(k * 8)); }
            }
            return list.Where(p => p != 0);
        }


        IEnumerable<long> EffectPointers(Bo4Asset a)
        {
            switch (a.Type)
            {
                case Bo4AssetType.Weapon: { var w = Read(a.Header, WeaponSize); return WeaponEffects.Select(e => w.Ptr(e.Key)).Where(Plausible); }
                case Bo4AssetType.AttachmentUnique: return Ptrs(Read(a.Header, AttachmentUniqueSize), 0x778, 0x780, 0x400);
                case Bo4AssetType.Laser: return Ptrs(Read(a.Header, LaserSize), 0x40);
                case Bo4AssetType.PhysPreset: return Ptrs(Read(a.Header, PhysPresetSize), 0x60);
                case Bo4AssetType.TagFx:
                {
                    var b = Read(a.Header, TagFxSize);
                    int n = Math.Max(0, Math.Min(64, b.Int(0x10)));
                    if (n == 0 || !Plausible(b.Ptr(0x18))) return new long[0];
                    var items = Read(b.Ptr(0x18), n * 0x78);
                    return Enumerable.Range(0, n).SelectMany(i => Enumerable.Range(0, 13).Select(e => items.Ptr(i * 0x78 + e * 8))).Where(Plausible).ToList();
                }
                default: return new long[0];
            }
        }

        // the weapon-support assets a weapon names - the same pointers its export reads (Bo4Weapons.cs)
        IEnumerable<long> SupportPointers(Bo4Asset a)
        {
            var list = new List<long>();
            if (a.Type == Bo4AssetType.AttachmentUnique) return Ptrs(Read(a.Header, AttachmentUniqueSize), 0x840, 0x850);
            if (a.Type == Bo4AssetType.PhysPreset) return Ptrs(Read(a.Header, PhysPresetSize), 0x68, 0x70);
            if (a.Type != Bo4AssetType.Weapon) return list;
            var w = Read(a.Header, WeaponSize);
            list.AddRange(WeaponTagFx.Select(t => w.Ptr(t.Key)));
            list.Add(w.Ptr(0xc10));                                                                 // shared weapon sounds
            long tl = w.Ptr(0xa20);                                                                 // tracer list: own / enemy / underwater
            if (Plausible(tl)) { var t = Read(tl, 24); list.Add(t.Ptr(0)); list.Add(t.Ptr(8)); list.Add(t.Ptr(16)); }
            list.AddRange(new[] { 0x8e8, 0x8f0, 0x8f8 }.Select(o => w.Ptr(o)));                     // xcams
            list.AddRange(new[] { 0xfb8, 0xfc0, 0xfc8, 0xfd0, 0xfe0, 0xfe8, 0xff0, 0xff8 }.Select(o => w.Ptr(o))); // impact FX / sound tables
            list.AddRange(new[] { 0xdc0, 0xdd0, 0xdd8, 0xde0, 0xde8, 0xdf0, 0xdf8 }.Select(o => w.Ptr(o)));     // rumbles
            list.AddRange(WeaponAnimRumbles(a.Header));                                             // + the ones its anims' notetracks play
            list.AddRange(new[] { 0xe38, 0xe40, 0xe48, 0xe50 }.Select(o => w.Ptr(o)));             // lasers, flame tables
            return list.Where(Plausible);
        }

        IEnumerable<long> SupportContentPointers(Bo4Asset a)
        {
            switch (a.Type)
            {
                case Bo4AssetType.Tracer: return Ptrs(Read(a.Header, TracerSize), 0x18);
                case Bo4AssetType.Laser: return Ptrs(Read(a.Header, LaserSize), 0x10);
                case Bo4AssetType.ImpactFxTable: return Ptrs(Read(a.Header, ImpactFxTableSize), 0x10, 0x18); // + entity FX impacts
                case Bo4AssetType.EntityFxImpacts: return Ptrs(Read(a.Header, EntityFxImpactsSize), Enumerable.Range(0, 72).Select(s => 0x10 + s * 8).ToArray());
                case Bo4AssetType.ImpactSoundsTable: return Ptrs(Read(a.Header, ImpactSoundsTableSize), 0x10, 0x18, 0x20); // + entity / victim sound impacts
                case Bo4AssetType.SharedWeaponSounds: return Ptrs(Read(a.Header, SharedWeaponSoundsSize), 0x10, 0x18, // melee surface sounds
                    0x20, 0x28, 0x30, 0x38, 0x40, 0x48, 0x50, 0x58, 0x60); // the 9 melee entity sound impacts its GDT entry names (BuildSharedWeaponSounds)
                default: return new long[0];
            }
        }
    }
}
