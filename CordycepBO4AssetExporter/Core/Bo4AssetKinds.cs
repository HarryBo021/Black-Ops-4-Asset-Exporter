using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- Asset sub types (File types sub categories) and keeping assets apart: a material export writes only the material
    // entry, an image export only the PNG and its own image entry. An image's entry is set up the way the asset that uses it
    // needs it (a material's texture slot, a lens flare's effect map, a 2D image for weapon icons / UI), so the two can be
    // exported in any order.
    public sealed partial class Bo4AssetExporter
    {
        public const string SubMaterialModel = "model", SubMaterialWorld = "world", SubMaterialEffect = "effect", SubMaterialOther = "other",
            SubMaterialUnnamed = "unnamed";
        public const string SubImageMaterial = "material", SubImageEffect = "effect", SubImageWeaponIcon = "weapon icon",
            SubImageLensFlare = "lens flare", SubImage2D = "2d";

        Dictionary<long, List<Bo4Asset>> imageUsers = new Dictionary<long, List<Bo4Asset>>(); // image header -> materials using it
        HashSet<long> effectDrawnMaterials;                                                    // materials the loaded effects draw
        Dictionary<long, int[]> trailMaterials;                                                // materials trail elements draw -> their falloff angles
        HashSet<long> beamMaterials;                                                           // materials beams draw (ribbons too: same no-fade rule)
        HashSet<long> tracerMaterials;                                                         // materials tracers draw (+0x18) - their own brightness rule

        /// <summary>The materials that use each image (built when the list loads).</summary>
        public Dictionary<long, List<Bo4Asset>> ImageUsers { get { return imageUsers; } }

        /// <summary>A material that exports as a BO3 effect material (ei/ class, gfx names, or unnamed on an effect-only
        /// technique set) - the same test the material export uses.</summary>
        public bool IsEffectMaterial(long header)
        {
            // data first: a material an effect draws is an effect material, whatever its name says (2026-11-02:
            // 48a4a616144a0f1f, named "mc/mtl_p9_usa_hotel_sundowner_small_window_glassdr331q|dup" by a cracked-hash list,
            // is drawn by fx\bo4\hash_7f43baa480dc2f73 - the mc/ name made it a model material, lit_emissive, in the shotgun's GDT)
            if (effectDrawnMaterials != null && effectDrawnMaterials.Contains(header)) return true;
            var m = Read(header, MaterialSize);
            string full = N(m.Hash(0)), name = Bo4Asset.MaterialBaseName(full);
            return full.StartsWith("ei/") || name.StartsWith("gfx")
                || (name.StartsWith("hash_") && m.Ptr(0x30) != 0 && effectTechsets.Contains(Read(m.Ptr(0x30), 8).Hash(0)));
        }

        string MaterialKind(Bo4Asset a)
        {
            try { if (IsEffectMaterial(a.Header)) return SubMaterialEffect; } catch (Exception) { }
            string n = a.Name ?? "";
            if (n.StartsWith("hash_")) return SubMaterialUnnamed;
            if (Regex.IsMatch(n, "^(mc|mcs|clt)/")) return SubMaterialModel;
            if (Regex.IsMatch(n, "^(wc|splm)/")) return SubMaterialWorld;
            return SubMaterialOther; // UI, post-fx, code materials
        }

        /// <summary>Sorts materials and images into their sub types (File types sub categories). Call after names resolve.</summary>
        public void ClassifyAssets(List<Bo4Asset> list)
        {
            // the materials the loaded effects draw (their sprite / tail / trail... elements' visuals, decal volumes)
            var drawn = new HashSet<long>(); var trail = new Dictionary<long, int[]>();
            foreach (var fx in list.Where(a => a.Type == Bo4AssetType.Fx))
            {
                try { foreach (long p in EffectVisualPointers(fx.Header, false)) drawn.Add(p); } catch (Exception) { }
                try { TrailElementMaterials(fx.Header, trail); } catch (Exception) { }
            }
            // ...and the materials beams draw (+0x10 material, +0x18 perpendicular card): the beam's GDT names them as effect
            // materials (gfx8_ for an unnamed one) - 2026-11-10: the Mk2-V beam's hash_7bd138261e5e18a4 went to t8_materials.gdt
            // as a model material while beam8_zm_raygun2v_elec asked for gfx8_hash_7bd138261e5e18a4
            var beamDrawn = new HashSet<long>();
            foreach (var beam in list.Where(a => a.Type == Bo4AssetType.Beam))
                try { var b = Read(beam.Header, BeamSize); foreach (int o in new[] { 0x10, 0x18 }) { long p = b.Ptr(o); if (p != 0) { drawn.Add(p); beamDrawn.Add(p); } } } catch (Exception) { }
            // ...and the materials tracers draw (+0x18): identified by use, not by "tracer" in the name
            var tracerDrawn = new HashSet<long>();
            foreach (var tr in list.Where(a => a.Type == Bo4AssetType.Tracer))
                try { long p = Read(tr.Header, TracerSize).Ptr(0x18); if (p != 0) tracerDrawn.Add(p); } catch (Exception) { }
            effectDrawnMaterials = drawn;
            beamMaterials = beamDrawn;
            trailMaterials = trail;
            tracerMaterials = tracerDrawn;
            var tracerNames = new List<string>();
            foreach (long p in tracerDrawn) try { tracerNames.Add(N(Read(p, 8).Hash(0))); } catch (Exception) { }
            SetTracerMaterialNames(tracerNames);
            var mats = list.Where(a => a.Type == Bo4AssetType.Material).ToList();
            LearnEffectTechsets(mats.Select(a => new KeyValuePair<long, string>(a.Header, a.Name)));
            foreach (var m in mats) m.SubKind = MaterialKind(m);
            FindOtherBrightness(mats.Where(m => m.SubKind == SubMaterialEffect));
            imageUsers = MaterialsByImage(mats);
            var icons = new HashSet<long>();
            foreach (var w in list.Where(a => a.Type == Bo4AssetType.Weapon))
                try { foreach (var p in WeaponIconImages(w.Header).Values) icons.Add(p); } catch (Exception) { }
            var flares = new HashSet<long>();
            foreach (var k in list.Where(a => a.Type == Bo4AssetType.LensFlare))
                try { foreach (var p in KlfImages(k.Header).Values) flares.Add(p); } catch (Exception) { }
            foreach (var img in list.Where(a => a.Type == Bo4AssetType.Image))
            {
                List<Bo4Asset> users;
                if (icons.Contains(img.Header)) img.SubKind = SubImageWeaponIcon;
                else if (flares.Contains(img.Header)) img.SubKind = SubImageLensFlare;
                else if (imageUsers.TryGetValue(img.Header, out users) && users.Count > 0)
                    img.SubKind = users.Any(u => u.SubKind == SubMaterialEffect) ? SubImageEffect : SubImageMaterial;
                else img.SubKind = SubImage2D;
            }
        }

        /// <summary>A GDT without its image.gdf entries (a material export writes only the material).</summary>
        public static string StripImageEntries(string gdt)
        {
            return Regex.Replace(gdt, "(?s)\\t\"[^\"]+\" \\( \"image\\.gdf\" \\)\\s*\\{.*?\\r?\\n\\t\\}\\r?\\n?", "");
        }

        static string ExtractImageEntry(string gdt, string image)
        {
            var m = Regex.Match(gdt, "(?s)\\t\"" + Regex.Escape(image) + "\" \\( \"image\\.gdf\" \\)\\s*\\{.*?\\r?\\n\\t\\}");
            return m.Success ? m.Value : null;
        }

        /// <summary>
        /// An image's own BO3 entry: as the material that uses it sets it up (that material's texture slot; effect materials via
        /// effectGdt, the effect material export), a lens flare's effect map, or a 2D image (weapon icons, UI, unused).
        /// </summary>
        public string ImageEntryGdt(Bo4Asset image, Func<Bo4Asset, string> effectGdt)
        {
            string name = GdtImageName(image.Name);
            if (image.SubKind == SubImageLensFlare)
            {
                var sb = new StringBuilder(GdtOpen());
                GdtEntry(sb, name, "image", KlfImageFields(name));
                return sb.Append(GdtClose()).ToString();
            }
            List<Bo4Asset> users = null;
            // an effect image (an effect material uses it - it goes to t8_gfx.gdt) is set up as the effect material uses it,
            // even when a model material uses it too: BO3's effect types reject anything but an effectMap image
            // (fxt8_spark_shower_core_sparse_hdr: also a lit_emissive window glass's colour - its diffuseMap entry broke
            // ei/gfx8_spark_shower_core_sparse_hdr, 2026-11-02)
            bool effectFirst = image.SubKind == SubImageEffect;
            if (image.SubKind != SubImageWeaponIcon && imageUsers.TryGetValue(image.Header, out users))
                foreach (var u in users.OrderBy(u => (u.SubKind == SubMaterialEffect) == effectFirst ? 0 : 1))
                {
                    string g;
                    try { g = u.SubKind == SubMaterialEffect ? (effectGdt == null ? null : effectGdt(u)) : ExportMaterial(u.Header); } catch (Exception) { continue; }
                    string e = g == null ? null : ExtractImageEntry(g, name);
                    if (e != null) return "// BO4 image " + image.Name + " - set up as material " + u.Name + " uses it\n" + GdtOpen() + e + "\n" + GdtClose();
                }
            // a material texture no material export gives an entry (its slot has no key in the BO3 type the material became,
            // or BO3's stock image stands in for it): set up for the slot BO4 uses it in, not as a 2D (UI) image
            if (image.SubKind != SubImageWeaponIcon)
                foreach (var sem in ImageSemantics(image.Header))
                {
                    var slot = ImageSlotForSemantic(sem);
                    if (slot == null) continue;
                    // an effect material's colour map is an effectMap image in BO3 (as the effect material export sets it up)
                    bool effectUser = users != null && users.Any(u => u.SubKind == SubMaterialEffect);
                    if (slot[0] == "colorMap" && effectUser)
                        slot = new[] { "colorMap", "effectMap", "sRGB3chAlpha", "compressed high color" };
                    var sb = new StringBuilder("// BO4 image " + image.Name + " - set up for its BO4 slot " + sem + "\n");
                    sb.Append(GdtOpen());
                    AppendImageEntry(sb, name, slot, effect: effectUser, noMips: Read(image.Header + 0x75, 1).Byte(0) == 1);
                    return sb.Append(GdtClose()).ToString();
                }
            return ExportImageGdt(image); // 2D: weapon icons (BO3's icon keys are images), UI
        }

        /// <summary>The image jobs an effect material's finishing pass needs (its colour and emissive mask - HDR white point,
        /// mask match), to decode into a scratch folder: nothing of them is exported with the material.</summary>
        public List<ImageJob> EffectFinishJobs(Bo4Asset material, string effectGdt)
        {
            var jobs = new List<ImageJob>();
            if (effectGdt == null || !Regex.IsMatch(effectGdt, "\"materialType\" \"effect[^\"]*emissive")) return jobs;
            var want = new HashSet<string>(new[] { "colorMap", "alphaRevealMap" }.Select(k => Regex.Match(effectGdt, "\"" + k + "\" \"([^\"$][^\"]*)\"").Groups[1].Value).Where(v => v.Length > 0), StringComparer.OrdinalIgnoreCase);
            foreach (var t in ReadMaterialTextures(Read(material.Header, MaterialSize)))
            {
                if (t.Image == 0 || !want.Remove(GdtImageName(t.ImageName))) continue;
                var job = ImageJobFor(t.Image, t.ImageName);
                if (job != null) jobs.Add(job);
            }
            return jobs;
        }

        /// <summary>For an exported image that is an HDR emissive effect material's colour: the mask job to merge into it (BO3's
        /// emissive blend wants colour / mask with the mask in alpha), or null.</summary>
        public ImageJob EffectMaskFor(Bo4Asset image, Func<Bo4Asset, string> effectGdt)
        {
            List<Bo4Asset> users;
            if (!imageUsers.TryGetValue(image.Header, out users)) return null;
            string name = GdtImageName(image.Name);
            foreach (var u in users.Where(u => u.SubKind == SubMaterialEffect))
            {
                string g = effectGdt(u);
                if (g == null || !Regex.IsMatch(g, "\"materialType\" \"effect[^\"]*emissive")) continue;
                if (!string.Equals(Regex.Match(g, "\"colorMap\" \"([^\"]+)\"").Groups[1].Value, name, StringComparison.OrdinalIgnoreCase)) continue;
                string mask = Regex.Match(g, "\"alphaRevealMap\" \"([^\"$][^\"]*)\"").Groups[1].Value;
                if (mask.Length == 0) continue;
                foreach (var t in ReadMaterialTextures(Read(u.Header, MaterialSize)))
                    if (t.Image != 0 && string.Equals(GdtImageName(t.ImageName), mask, StringComparison.OrdinalIgnoreCase)) return ImageJobFor(t.Image, t.ImageName);
            }
            return null;
        }
    }
}
