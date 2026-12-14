using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// Which asset types the list shows. Edited in the File types window; MainWindow re-filters on Changed.
    /// Saved to %AppData%\Black Ops 4 Asset Exporter\settings.ini whenever it changes, and loaded at startup.
    /// </summary>
    public sealed class FileTypeFilter
    {
        public bool Ast { get; set; } = true;
        public bool Am { get; set; } = true;
        public bool Asm { get; set; } = true;
        public bool Bt { get; set; } = true;
        public bool Bsm { get; set; } = true;
        public bool FootTable { get; set; } = true;     // footstep tables
        public bool FootSoundDef { get; set; } = true;  // surface sound defs
        public bool FootFx { get; set; } = true;        // surface FX tables
        public bool AiFx { get; set; } = true;       // AI FX bundles (aifxtable script bundles)
        public bool Destructible { get; set; } = true; // destructible character defs (destructiblecharacterdef script bundles)
        public bool PhysPreset { get; set; } = true; // physics presets
        public bool Sound { get; set; } = true;      // sound banks (alias CSVs)
        public bool Ttf { get; set; } = true;        // fonts
        // materials by sub type (tens of thousands, so off by default)
        public bool MatModel { get; set; } = false;     // model materials (mc/, mcs/, clt/)
        public bool MatWorld { get; set; } = false;     // world materials (wc/, splm/)
        public bool MatEffect { get; set; } = false;    // effect materials (ei/, gfx..., unnamed on effect-only technique sets)
        public bool MatOther { get; set; } = false;     // UI, post-fx and code materials
        public bool MatUnnamed { get; set; } = false;   // materials no hash list names (not effect ones)
        public bool Fx { get; set; } = false;        // effects - thousands, so off by default
        public bool Bundle { get; set; } = false;    // default for script bundle types not seen before - thousands of them, so off
        public bool Destructibles { get; set; } = true; // prop / vehicle destructible defs (BO3 destructibledef + destructiblepiece)
        public bool Beam { get; set; } = true;       // beams (BO3 beam GDT entries)
        public bool LensFlare { get; set; } = true;  // lens flares (BO3 .klf files)
        public bool Ssi { get; set; } = true;        // sun settings (BO4 "lighting" -> BO3 SSI GDT entries)
        public bool Fog { get; set; } = true;        // fog (from the lighting asset -> BO3 fog GDT entries)
        // images by what uses them (tens of thousands, so off by default)
        public bool ImgMaterial { get; set; } = false;   // textures of model / world / other materials
        public bool ImgEffect { get; set; } = false;     // textures of effect materials
        public bool ImgWeaponIcon { get; set; } = false; // weapon HUD / kill / gadget icons
        public bool ImgLensFlare { get; set; } = false;  // lens flare textures
        public bool Img2D { get; set; } = false;         // no material uses them (UI, menus, loot icons...)
        public bool LocDmg { get; set; } = true;
        public bool AimTable { get; set; } = true;
        public bool Shellshock { get; set; } = true;
        public bool ZBarrier { get; set; } = true;
        public bool PlayerSounds { get; set; } = true;
        public bool PlayerFx { get; set; } = true;
        public bool ModelAlias { get; set; } = true;
        public bool Character { get; set; } = true;
        public bool AiType { get; set; } = true;
        public bool Vehicles { get; set; } = true;
        public bool VehicleFx { get; set; } = true;
        public bool VehicleSound { get; set; } = true;
        public bool Rumble { get; set; } = true;
        public bool XCam { get; set; } = true;
        public bool Localize { get; set; } = true;   // localized strings, one entry per BO3 .str file
        public bool Collmap { get; set; } = true;    // xmodel collision maps (BO3 share/raw/collmaps .map files)
        public bool RawFile { get; set; } = true;    // raw files (.cfg, .vision, .graph, .baseline...), at their own path under share/raw
        public bool StringTable { get; set; } = true;     // string tables (.csv)
        public bool StructuredTable { get; set; } = true; // structured tables (.json)
        public bool Ddl { get; set; } = true;             // DDLs (.ddl)
        public bool PlayerAnim { get; set; } = true;      // player anim scripts (.script)
        public bool RumbleGraph { get; set; } = true;     // rumble graphs (share/raw/rumble/*.rmb)
        public bool AnimTree { get; set; } = true;        // animtrees (share/raw/animtrees/*.atr)
        public bool Bitfields { get; set; } = true;       // bitfields (share/raw/bitfields/*.json)
        public bool SoundGlobals { get; set; } = true;    // sound globals, contexts, ducks, reverbs, ambients

        // Script bundles by bundle type (APE's script bundle categories: aitype settings, fxcharacterdef, ...). AI FX
        // (aifxtable) and destructible defs (destructiblecharacterdef) keep their own boxes above.
        readonly SortedDictionary<string, bool> bundleTypes = new SortedDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public const string AiFxBundleType = "aifxtable", DestructibleBundleType = "destructiblecharacterdef";

        /// <summary>The bundle types with their own tick box (every type seen in a load or in the saved settings).</summary>
        public IEnumerable<string> BundleTypes { get { return bundleTypes.Keys; } }

        /// <summary>The tick box for bundles with no bundle type (2,132 of zm_escape's 4,636).</summary>
        public const string UntypedBundle = "(untyped)";

        public static string BundleKey(string type) { return string.IsNullOrEmpty(type) ? UntypedBundle : type; }

        public bool BundleShown(string type)
        {
            type = BundleKey(type);
            if (string.Equals(type, AiFxBundleType, StringComparison.OrdinalIgnoreCase)) return AiFx;
            if (string.Equals(type, DestructibleBundleType, StringComparison.OrdinalIgnoreCase)) return Destructible;
            bool v;
            return bundleTypes.TryGetValue(type ?? "", out v) ? v : Bundle;
        }

        public void SetBundle(string type, bool value)
        {
            if (string.Equals(type, AiFxBundleType, StringComparison.OrdinalIgnoreCase)) AiFx = value;
            else if (string.Equals(type, DestructibleBundleType, StringComparison.OrdinalIgnoreCase)) Destructible = value;
            else bundleTypes[type ?? ""] = value;
        }

        /// <summary>Gives every bundle type in a load its own tick box (new ones start as the "other bundles" default).</summary>
        public void AddBundleTypes(IEnumerable<string> types)
        {
            foreach (var t in types)
                if (!string.IsNullOrEmpty(t) && !bundleTypes.ContainsKey(t) && !string.Equals(t, AiFxBundleType, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(t, DestructibleBundleType, StringComparison.OrdinalIgnoreCase))
                    bundleTypes[t] = Bundle;
        }

        /// <summary>Tick boxes in the File types window (the fixed types plus one per bundle type).</summary>
        public int Total { get { return FixedValues().Count() + bundleTypes.Count; } }

        public int Count
        {
            get
            {
                int n = 0;
                foreach (var kv in FixedValues()) if (kv.Value) n++;
                foreach (var kv in bundleTypes) if (kv.Value) n++;
                return n;
            }
        }

        /// <summary>Materials / images: shown by their sub type (Bo4Asset.SubKind).</summary>
        public bool MaterialShown(string kind)
        {
            switch (kind)
            {
                case "model": return MatModel; case "world": return MatWorld; case "effect": return MatEffect;
                case "unnamed": return MatUnnamed; default: return MatOther;
            }
        }

        public bool ImageShown(string kind)
        {
            switch (kind)
            {
                case "material": return ImgMaterial; case "effect": return ImgEffect; case "weapon icon": return ImgWeaponIcon;
                case "lens flare": return ImgLensFlare; default: return Img2D;
            }
        }

        public event Action Changed;

        public void RaiseChanged()
        {
            Save();
            var handler = Changed;
            if (handler != null) handler();
        }

        public void SetAll(bool value)
        {
            Ast = Am = Asm = Bt = Bsm = FootTable = FootSoundDef = FootFx = AiFx = Destructible = PhysPreset = Sound = Ttf = Fx = Beam = Destructibles = LensFlare = Ssi = Fog = LocDmg = AimTable = Shellshock = ZBarrier = PlayerSounds = PlayerFx = ModelAlias = Character = AiType = Vehicles = VehicleFx = VehicleSound = Rumble = XCam = Localize = Collmap = RawFile = StringTable = StructuredTable = Ddl = PlayerAnim = RumbleGraph = Bitfields = SoundGlobals = AnimTree = value;
            MatModel = MatWorld = MatEffect = MatOther = MatUnnamed = value;
            ImgMaterial = ImgEffect = ImgWeaponIcon = ImgLensFlare = Img2D = value;
            SetAllBundles(value);
        }

        /// <summary>Every script bundle type (and AI FX / destructible defs) on or off.</summary>
        public void SetAllBundles(bool value)
        {
            AiFx = Destructible = Bundle = value;
            foreach (var k in bundleTypes.Keys.ToList()) bundleTypes[k] = value;
        }

        // ------------------------------------------------------------------ settings.ini

        static string SettingsPath
        {
            get { return Path.Combine(Core.AppInfo.RoamingDir, "settings.ini"); }
        }

        // Where the tool kept them when it was the Cordycep AI Exporter - read once if there's nothing at SettingsPath yet
        static string OldSettingsPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CordycepAIExporter", "settings.ini"); }
        }

        // every saved setting: the fixed boxes, the "other bundles" default and one line per bundle type
        IEnumerable<KeyValuePair<string, bool>> Values()
        {
            foreach (var kv in FixedValues()) yield return kv;
            yield return new KeyValuePair<string, bool>("show_bundle", Bundle);
            foreach (var kv in bundleTypes) yield return new KeyValuePair<string, bool>(BundleKeyPrefix + kv.Key, kv.Value);
        }

        const string BundleKeyPrefix = "show_bundle_";

        // the fixed tick boxes (not the per-bundle-type ones)
        IEnumerable<KeyValuePair<string, bool>> FixedValues()
        {
            yield return new KeyValuePair<string, bool>("show_ast", Ast);
            yield return new KeyValuePair<string, bool>("show_am", Am);
            yield return new KeyValuePair<string, bool>("show_asm", Asm);
            yield return new KeyValuePair<string, bool>("show_bt", Bt);
            yield return new KeyValuePair<string, bool>("show_bsm", Bsm);
            yield return new KeyValuePair<string, bool>("show_foot_table", FootTable);
            yield return new KeyValuePair<string, bool>("show_foot_sounddef", FootSoundDef);
            yield return new KeyValuePair<string, bool>("show_foot_fx", FootFx);
            yield return new KeyValuePair<string, bool>("show_aifx", AiFx);
            yield return new KeyValuePair<string, bool>("show_destructible", Destructible);
            yield return new KeyValuePair<string, bool>("show_physpreset", PhysPreset);
            yield return new KeyValuePair<string, bool>("show_sound", Sound);
            yield return new KeyValuePair<string, bool>("show_ttf", Ttf);
            yield return new KeyValuePair<string, bool>("show_mat_model", MatModel);
            yield return new KeyValuePair<string, bool>("show_mat_world", MatWorld);
            yield return new KeyValuePair<string, bool>("show_mat_effect", MatEffect);
            yield return new KeyValuePair<string, bool>("show_mat_other", MatOther);
            yield return new KeyValuePair<string, bool>("show_mat_unnamed", MatUnnamed);
            yield return new KeyValuePair<string, bool>("show_fx", Fx);
            yield return new KeyValuePair<string, bool>("show_beam", Beam);
            yield return new KeyValuePair<string, bool>("show_destructibles", Destructibles);
            yield return new KeyValuePair<string, bool>("show_lensflare", LensFlare);
            yield return new KeyValuePair<string, bool>("show_ssi", Ssi);
            yield return new KeyValuePair<string, bool>("show_fog", Fog);
            yield return new KeyValuePair<string, bool>("show_img_material", ImgMaterial);
            yield return new KeyValuePair<string, bool>("show_img_effect", ImgEffect);
            yield return new KeyValuePair<string, bool>("show_img_weaponicon", ImgWeaponIcon);
            yield return new KeyValuePair<string, bool>("show_img_lensflare", ImgLensFlare);
            yield return new KeyValuePair<string, bool>("show_img_2d", Img2D);
            yield return new KeyValuePair<string, bool>("show_locdmg", LocDmg);
            yield return new KeyValuePair<string, bool>("show_aimtable", AimTable);
            yield return new KeyValuePair<string, bool>("show_shellshock", Shellshock);
            yield return new KeyValuePair<string, bool>("show_zbarrier", ZBarrier);
            yield return new KeyValuePair<string, bool>("show_playersounds", PlayerSounds);
            yield return new KeyValuePair<string, bool>("show_playerfx", PlayerFx);
            yield return new KeyValuePair<string, bool>("show_modelalias", ModelAlias);
            yield return new KeyValuePair<string, bool>("show_character", Character);
            yield return new KeyValuePair<string, bool>("show_aitype", AiType);
            yield return new KeyValuePair<string, bool>("show_vehicles", Vehicles);
            yield return new KeyValuePair<string, bool>("show_vehiclefx", VehicleFx);
            yield return new KeyValuePair<string, bool>("show_vehiclesound", VehicleSound);
            yield return new KeyValuePair<string, bool>("show_rumble", Rumble);
            yield return new KeyValuePair<string, bool>("show_xcam", XCam);
            yield return new KeyValuePair<string, bool>("show_localize", Localize);
            yield return new KeyValuePair<string, bool>("show_collmap", Collmap);
            yield return new KeyValuePair<string, bool>("show_rawfile", RawFile);
            yield return new KeyValuePair<string, bool>("show_stringtable", StringTable);
            yield return new KeyValuePair<string, bool>("show_structuredtable", StructuredTable);
            yield return new KeyValuePair<string, bool>("show_ddl", Ddl);
            yield return new KeyValuePair<string, bool>("show_playeranim", PlayerAnim);
            yield return new KeyValuePair<string, bool>("show_rumblegraph", RumbleGraph);
            yield return new KeyValuePair<string, bool>("show_animtree", AnimTree);
            yield return new KeyValuePair<string, bool>("show_bitfields", Bitfields);
            yield return new KeyValuePair<string, bool>("show_soundglobals", SoundGlobals);
        }

        void Set(string key, bool value)
        {
            if (key.StartsWith(BundleKeyPrefix)) { bundleTypes[key.Substring(BundleKeyPrefix.Length)] = value; return; }
            switch (key)
            {
                case "show_ast": Ast = value; break;
                case "show_am": Am = value; break;
                case "show_asm": Asm = value; break;
                case "show_bt": Bt = value; break;
                case "show_bsm": Bsm = value; break;
                case "show_footstep": FootTable = FootSoundDef = FootFx = value; break; // before the sub types existed
                case "show_foot_table": FootTable = value; break;
                case "show_foot_sounddef": FootSoundDef = value; break;
                case "show_foot_fx": FootFx = value; break;
                case "show_aifx": AiFx = value; break;
                case "show_destructible": Destructible = value; break;
                case "show_physpreset": PhysPreset = value; break;
                case "show_sound": Sound = value; break;
                case "show_ttf": Ttf = value; break;
                case "show_material": MatModel = MatWorld = MatEffect = MatOther = MatUnnamed = value; break; // before the sub types existed
                case "show_mat_model": MatModel = value; break;
                case "show_mat_world": MatWorld = value; break;
                case "show_mat_effect": MatEffect = value; break;
                case "show_mat_other": MatOther = value; break;
                case "show_mat_unnamed": MatUnnamed = value; break;
                case "show_fx": Fx = value; break;
                case "show_bundle": Bundle = value; break;
                case "show_beam": Beam = value; break;
                case "show_destructibles": Destructibles = value; break;
                case "show_lensflare": LensFlare = value; break;
                case "show_ssi": Ssi = value; break;
                case "show_fog": Fog = value; break;
                case "show_image": ImgMaterial = ImgEffect = ImgWeaponIcon = ImgLensFlare = Img2D = value; break; // before the sub types existed
                case "show_img_material": ImgMaterial = value; break;
                case "show_img_effect": ImgEffect = value; break;
                case "show_img_weaponicon": ImgWeaponIcon = value; break;
                case "show_img_lensflare": ImgLensFlare = value; break;
                case "show_img_2d": Img2D = value; break;
                case "show_locdmg": LocDmg = value; break;
                case "show_aimtable": AimTable = value; break;
                case "show_shellshock": Shellshock = value; break;
                case "show_zbarrier": ZBarrier = value; break;
                case "show_playersounds": PlayerSounds = value; break;
                case "show_playerfx": PlayerFx = value; break;
                case "show_modelalias": ModelAlias = value; break;
                case "show_character": Character = value; break;
                case "show_aitype": AiType = value; break;
                case "show_vehicles": Vehicles = value; break;
                case "show_vehiclefx": VehicleFx = value; break;
                case "show_vehiclesound": VehicleSound = value; break;
                case "show_rumble": Rumble = value; break;
                case "show_xcam": XCam = value; break;
                case "show_localize": Localize = value; break;
                case "show_collmap": Collmap = value; break;
                case "show_rawfile": RawFile = value; break;
                case "show_stringtable": StringTable = value; break;
                case "show_structuredtable": StructuredTable = value; break;
                case "show_ddl": Ddl = value; break;
                case "show_playeranim": PlayerAnim = value; break;
                case "show_rumblegraph": RumbleGraph = value; break;
                case "show_animtree": AnimTree = value; break;
                case "show_bitfields": Bitfields = value; break;
                case "show_soundglobals": SoundGlobals = value; break;
            }
        }

        /// <summary>Restores the saved tick boxes. Types added since the file was saved keep their defaults.</summary>
        public void Load()
        {
            try
            {
                string path = File.Exists(SettingsPath) ? SettingsPath : OldSettingsPath;
                if (!File.Exists(path)) return;
                foreach (var line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    Set(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim() == "1");
                }
            }
            catch (Exception) { } // unreadable settings just means defaults
        }

        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                var lines = new List<string>();
                foreach (var kv in Values()) lines.Add(kv.Key + "=" + (kv.Value ? "1" : "0"));
                File.WriteAllLines(SettingsPath, lines);
            }
            catch (Exception) { } // not being able to save shouldn't stop the filter working
        }
    }
}
