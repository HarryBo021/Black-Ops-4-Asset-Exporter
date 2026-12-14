using System.Linq;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>BO4 XAssetType pool indices for the assets this tool exports.</summary>
    public enum Bo4AssetType
    {
        PhysPreset = 0,       // ASSET_TYPE_PHYSPRESET (same index in retail and the debug ELF)
        Material = 6,         // ASSET_TYPE_MATERIAL - exported as BO3 material + image GDT entries (texture files come later)
        Image = 9,            // ASSET_TYPE_IMAGE - images on their own (UI / 2D): PNG + BO3 2D image.gdf entry
        Fx = 33,              // ASSET_TYPE_FX - effects; raw JSON dump for now (.efx writer to come)
        LensFlare = 35,       // retail "klf" - lens flares, exported as BO3 .klf files (effects reference them by uuid)
        Sound = 10,           // ASSET_TYPE_SOUND - sound banks (SndBank, e.g. zm_escape.all), exported as BO3 alias CSVs
        Weapon = 20,          // retail "weapon" - exported as BO3 weapon GDTs (bulletweapon, meleeweapon, grenadeweapon...)
        WeaponCamo = 29,      // retail "weaponcamo" - camo tables, exported as BO3 weaponcamotable + weaponcamo GDT entries
        Attachment = 27,      // retail "attachment" - weapon attachments (stat modifiers), exported as BO3 attachment GDT entries
        AttachmentUnique = 28, // retail "attachmentunique" - a weapon + attachment's models / camo / sounds, BO3 attachmentunique GDT entries
        // what weapons reference (Bo4WeaponSupport.cs) - BO3 GDT entries named <name>_t8
        SharedWeaponSounds = 26,
        TagFx = 34,
        ImpactFxTable = 36,
        ImpactSoundsTable = 37,
        EntitySoundImpacts = 58,  // retail "entitysoundimpacts" - victim / entity impact sounds an impact sounds table names
        EntityFxImpacts = 57,     // retail "entityfximpacts" - entity impact effects an impact FX table names
        // gameplay tables, named against BO3 the same way (Bo4WeaponSupport.cs)
        BulletPenetration = 66,   // retail "bulletpenetration" -> BO3 bullet_penetration.gdf
        LocDmgTable = 67,         // retail "locdmgtable" - hit location damage multipliers
        AimTable = 68,            // retail "aimtable" - AI aim limits per cover / locomotion entry
        Shellshock = 79,          // retail "shellshock"
        PlayerSoundsTable = 24,   // retail "playersoundstable" - the player's movement / fall / traversal sounds
        PlayerFxTable = 25,       // retail "playerfxtable" - the player's footstep / land / splash effects
        AiType = 38,              // retail "aitype" - an AI spawner: weapons, ranges, cover / steering, characters, anim trees, bundles
        Character = 39,           // retail "character" - an AI's models, damage models, gib / FX / destructible defs
        XModelAlias = 40,         // retail "xmodelalias" - a list of interchangeable models (zombie heads...)
        ZBarrier = 59,            // retail "zbarrier" - zombie barriers (magic box, pack-a-punch, debris): BO3 zbarrier.gdf
        Vehicle = 52,             // retail "vehicle" - a vehicle / turret / drone spawner: movement, camera, weapons, models, FX, sounds
        VehicleFxDef = 60,        // retail "vehiclefxdef" - a vehicle's tread / peel / skid effects per surface
        VehicleSoundDef = 61,     // retail "vehiclesounddef" - a vehicle's engine / drive-by / aircraft / surface sounds
        Tracer = 53,
        Rumble = 65,              // + share/raw/rumble/*.rmb graphs
        XCam = 84,                // + xanim_export/t8_xcams/*.xcam_export
        FlameTable = 87,
        Laser = 98,
        // Footsteps (retail pools; the debug ELF's XAssetType numbers are 4 lower)
        SurfaceFxTable = 54,  // ASSET_TYPE_SURFACEFX_TABLE, e.g. zm_brutus_footstep (aitype footstepFXTable)
        SurfaceSoundDef = 55, // ASSET_TYPE_SURFACESOUNDDEF, one per footstep move type
        FootstepTable = 56,   // ASSET_TYPE_FOOTSTEP_TABLE (aitype footstepTable)
        ScriptBundle = 63, // settings bundles, e.g. zm_brutus_settings
        AnimSelectorTableSet = 71,
        AnimMappingTable = 72,
        AnimStateMachine = 73,
        BehaviorTree = 74,
        BehaviorStateMachine = 75,
        Ttf = 76,             // ASSET_TYPE_TTF (debug ELF 70) - fonts, exported as the raw .ttf/.otf/.ttc file
        Destructible = 2,         // retail "destructibledef" - prop / vehicle destructibles: BO3 destructibledef + destructiblepiece entries
        XModel = 4,               // retail "xmodel" - models: .xmodel_bin + xmodel GDT entry, and / or .cast / .semodel (Bo4XModel.cs)
        XAnim = 3,                // retail "xanim" - animations: listed on the Animations tab, not the Assets one (Bo4XAnim.cs)
        Beam = 99,            // retail "beam" - exported as BO3 beam GDT entries
        Lighting = 146,       // retail "lighting" (BO4's own g_assetNames table) - a map's sun settings, exported as BO3 SSI entries
        // what BO3 keeps in share/raw/gamedata (Bo4GameData.cs), each at its own path under share/raw
        RawFile = 41,         // retail "rawfile" - .cfg, .vision, .graph, .baseline, .txt...: the file's own bytes
        StringTable = 43,     // retail "stringtable" - .csv
        StructuredTable = 44, // retail "structuredtable" - .json
        Ddl = 46,             // retail "ddl" - compiled, written as .ddl text
        AnimTree = 42,        // retail "animtree" - the .atr source itself, deflated: share/raw/animtrees/*.atr
        PlayerAnimation = 150, // retail "playeranimation" - BO3's gamedata/playeranim/*.script, compiled: written as .script text
        // Not a BO4 pool: the fog baked into a lighting asset (same header), listed on its own and exported as BO3 fog.gdf
        // entries. Values >= 1000 aren't read from Cordycep's pools.
        Fog = 1146,
        // Not pools either: localized strings grouped by the BO3 .str file they go to (from the localize pool, 16), and the
        // accuracy graphs the loaded weapons use (from the weapon pool)
        Localize = 1016,
        Accuracy = 1020,
        // Not a pool: an xmodel's collision brushes / physics shapes (from the xmodel pool, 4), exported as BO3 collmap .maps
        Collmap = 1004,
        // Not pools either: share/raw files inside other assets (Bo4SoundGlobals.cs) - a rumble's graphs (share/raw/rumble/*.rmb),
        // one json per bitfield set (pool 88), the sound driver globals (pool 32: sound/globals/*.csv + sound/contexts/*.ctx), a sound
        // bank's ducks / reverbs / ambients (pool 10: sound/ducks/*.duk, sound/reverb + sound/ambients/<bank>.csv)
        RumbleGraph = 1065,
        Bitfields = 1088,
        SoundGlobals = 1032,
        SoundBankData = 1010,
    }

    public sealed class Bo4Asset : System.ComponentModel.INotifyPropertyChanged
    {
        public Bo4AssetType Type { get; set; }
        public long Header { get; set; }
        public long NameHash { get; set; }
        public string Name { get; set; }
        public string Info { get; set; }
        public bool Selected { get; set; }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        string status = "Loaded";

        /// <summary>The list's Status column, like HydraX: Loaded, then Exported or Error after an export.</summary>
        public string Status
        {
            get { return status; }
            set { status = value; Notify("Status"); }
        }

        string statusDetail;

        /// <summary>Tooltip for the Status column: where it was written, or what went wrong.</summary>
        public string StatusDetail
        {
            get { return statusDetail; }
            set { statusDetail = value; Notify("StatusDetail"); }
        }

        void Notify(string property)
        {
            var handler = PropertyChanged;
            if (handler != null) handler(this, new System.ComponentModel.PropertyChangedEventArgs(property));
        }

        /// <summary>The fast file (zone) Cordycep loaded it from, e.g. zm_escape, en_zm_escape, core_common (several for list
        /// entries built from many assets, e.g. a .str file).</summary>
        public string Zone { get; set; }

        /// <summary>Materials / images: the File types sub category (Bo4AssetExporter.SubMaterial* / SubImage*), set when the list loads.</summary>
        public string SubKind { get; set; }

        /// <summary>Script bundles only: the bundle type (e.g. "aifxtable").</summary>
        public string BundleType { get; set; }

        /// <summary>Fonts only: the original file name (e.g. "NotoSans-Bold.ttf") when it could be resolved.</summary>
        public string SourceFile { get; set; }

        /// <summary>Fonts only: ".ttf", ".otf" or ".ttc" from the file's signature.</summary>
        public string FontExtension { get; set; }

        /// <summary>Fonts only: the name inside the font file - used for the file name when the asset name is still hashed.</summary>
        public string FontName { get; set; }

        /// <summary>Raw files, string tables and structured tables: written at their own path under share/raw (Bo4GameData.cs).</summary>
        public bool IsGameData { get { return Type == Bo4AssetType.RawFile || Type == Bo4AssetType.StringTable || Type == Bo4AssetType.StructuredTable || Type == Bo4AssetType.Ddl || Type == Bo4AssetType.PlayerAnimation || Type == Bo4AssetType.AnimTree || IsInnerFile; } }

        /// <summary>Rumble graphs, bitfields, sound globals and sound bank ducks / reverbs / ambients (Bo4SoundGlobals.cs).</summary>
        public bool IsInnerFile { get { return Type == Bo4AssetType.RumbleGraph || Type == Bo4AssetType.Bitfields || Type == Bo4AssetType.SoundGlobals || Type == Bo4AssetType.SoundBankData; } }

        /// <summary>Sound bank data only: the bank's own name (zm_escape.all).</summary>
        public string SoundBankName { get; set; }

        /// <summary>Raw files only: the extension for one no hash list names (.txt, or .bin when it isn't text).</summary>
        public string RawFileExtension { get; set; }

        /// <summary>Game data: t8_ in front of the file name - BO3, or the export folder, has a different file at that path.</summary>
        public bool GameDataT8 { get; set; }

        /// <summary>Game data: the path under share/raw, as BO4 names it (gamedata/tables/zm/x.csv). Unnamed: gamedata/hash_x.csv.</summary>
        public string GameDataPath
        {
            get
            {
                if (Type == Bo4AssetType.PlayerAnimation) return "gamedata/playeranim/playeranim_main.script"; // the asset is called "default": it's the scripts' whole set
                string n = (Name ?? "").Replace('\\', '/');
                if (Type == Bo4AssetType.RumbleGraph) return "rumble/" + (n.Length > 0 && !n.StartsWith("hash_") ? n : "hash_" + HashText + ".rmb");
                if (Type == Bo4AssetType.SoundGlobals) return "sound/globals/volume_group.csv"; // and the other globals + contexts
                if (Type == Bo4AssetType.SoundBankData) return "sound/" + Bo4Asset.SafeFileName((SoundBankName ?? HashText).Replace('.', '_')); // ducks / reverbs / ambients
                if (Type == Bo4AssetType.Bitfields) return n;
                if (n.Length > 0 && !n.StartsWith("hash_")) return n;
                if (Type == Bo4AssetType.Ddl) return "gamedata/ddl/hash_" + HashText + ".ddl";
                if (Type == Bo4AssetType.AnimTree) return "animtrees/hash_" + HashText + ".atr";
                string extension = Type == Bo4AssetType.StringTable ? ".csv" : Type == Bo4AssetType.StructuredTable ? ".json" : RawFileExtension ?? ".txt";
                return "gamedata/hash_" + HashText + extension;
            }
        }

        /// <summary>Game data: the file name BO4 gives it, without any t8_.</summary>
        public string GameDataBaseName { get { return GameDataFileOf(GameDataPath); } }

        // Game data: the folder part of its path
        string GameDataFolder { get { return GameDataFolderOf(GameDataPath); } }

        /// <summary>A path under share/raw: its file name, safe to be one.</summary>
        public static string GameDataFileOf(string path) { return SafeFileName(path.Substring(path.LastIndexOf('/') + 1)); }

        /// <summary>A path under share/raw: its folder, each part made safe to be a folder name ("..": never above share/raw).</summary>
        public static string GameDataFolderOf(string path)
        {
            int slash = path.LastIndexOf('/');
            if (slash <= 0) return "";
            return System.IO.Path.Combine(path.Substring(0, slash).Split('/').Where(s => s.Length > 0).Select(s => s == "." || s == ".." ? "_" : SafeFileName(s)).ToArray());
        }

        /// <summary>Exported as raw bytes (Bo4AssetExporter.ExportBinary) rather than text.</summary>
        public bool IsBinary { get { return Type == Bo4AssetType.Ttf; } }

        /// <summary>An aitype's AI FX bundle (e.g. fxb8_zm_char_brutus) - exported as a BO3 aifxtable GDT entry.</summary>
        public bool IsAiFxTable { get { return Type == Bo4AssetType.ScriptBundle && BundleType == "aifxtable"; } }

        /// <summary>A character's destructible def (e.g. c_t8_zmb_mob_brutus_dst_def) - exported as a BO3 destructiblecharacterdef GDT entry.</summary>
        public bool IsDestructibleDef { get { return Type == Bo4AssetType.ScriptBundle && BundleType == "destructiblecharacterdef"; } }

        public string TypeLabel
        {
            get
            {
                switch (Type)
                {
                    case Bo4AssetType.AnimSelectorTableSet: return "AI_AST";
                    case Bo4AssetType.AnimMappingTable: return "AI_AM";
                    case Bo4AssetType.AnimStateMachine: return "AI_ASM";
                    case Bo4AssetType.BehaviorTree: return "AI_BT";
                    case Bo4AssetType.BehaviorStateMachine: return "AI_BSM";
                    // script bundles by their bundle type, like APE's script bundle categories
                    case Bo4AssetType.ScriptBundle: return IsAiFxTable ? "AI_FX" : IsDestructibleDef ? "DESTRUCT" : string.IsNullOrEmpty(BundleType) ? "BUNDLE" : BundleType.ToUpperInvariant();
                    case Bo4AssetType.FootstepTable: return "FOOTSTEP";
                    case Bo4AssetType.SurfaceSoundDef: return "SURF_SND";
                    case Bo4AssetType.SurfaceFxTable: return "SURF_FX";
                    case Bo4AssetType.PhysPreset: return "PHYSPRESET";
                    case Bo4AssetType.Material: return "MATERIAL";
                    case Bo4AssetType.Sound: return "SOUND";
                    case Bo4AssetType.Ttf: return "TTF";
                    case Bo4AssetType.PlayerAnimation: return "PLAYERANIM";
                    case Bo4AssetType.RumbleGraph: return "RMB";
                    case Bo4AssetType.Bitfields: return "BITFIELDS";
                    case Bo4AssetType.SoundGlobals: return "SND_GLOBALS";
                    case Bo4AssetType.SoundBankData: return "SND_DUCKS";
                    case Bo4AssetType.Fx: return "FX";
                    case Bo4AssetType.Lighting: return "SSI";
                    case Bo4AssetType.Fog: return "FOG";
                    case Bo4AssetType.Image: return "IMAGE";
                    case Bo4AssetType.Destructible: return "DESTRUCTIBLE";
                    case Bo4AssetType.XModel: return "XMODEL";
                    case Bo4AssetType.XAnim: return "XANIM";
                    case Bo4AssetType.Beam: return "BEAM";
                    case Bo4AssetType.LensFlare: return "KLF";
                    case Bo4AssetType.Weapon: return "WEAPON";
                    case Bo4AssetType.WeaponCamo: return "CAMO";
                    case Bo4AssetType.Attachment: return "ATTACH";
                    case Bo4AssetType.AttachmentUnique: return "AU";
                    case Bo4AssetType.SharedWeaponSounds: return "SHAREDSND";
                    case Bo4AssetType.TagFx: return "TAGFX";
                    case Bo4AssetType.ImpactFxTable: return "IMPACT_FX";
                    case Bo4AssetType.ImpactSoundsTable: return "IMPACT_SND";
                    case Bo4AssetType.EntitySoundImpacts: return "ENTITY_SND";
                    case Bo4AssetType.EntityFxImpacts: return "ENTITY_FX";
                    case Bo4AssetType.BulletPenetration: return "BULLET_PEN";
                    case Bo4AssetType.LocDmgTable: return "LOCDMG";
                    case Bo4AssetType.AimTable: return "AIMTABLE";
                    case Bo4AssetType.Shellshock: return "SHELLSHOCK";
                    case Bo4AssetType.ZBarrier: return "ZBARRIER";
                    case Bo4AssetType.PlayerSoundsTable: return "PLAYERSND";
                    case Bo4AssetType.PlayerFxTable: return "PLAYERFX";
                    case Bo4AssetType.XModelAlias: return "XMODELALIAS";
                    case Bo4AssetType.Character: return "CHARACTER";
                    case Bo4AssetType.AiType: return "AITYPE";
                    case Bo4AssetType.Vehicle: return "VEHICLE";
                    case Bo4AssetType.VehicleFxDef: return "VEHICLEFX";
                    case Bo4AssetType.VehicleSoundDef: return "VEHICLESND";
                    case Bo4AssetType.Tracer: return "TRACER";
                    case Bo4AssetType.Rumble: return "RUMBLE";
                    case Bo4AssetType.XCam: return "XCAM";
                    case Bo4AssetType.FlameTable: return "FLAME";
                    case Bo4AssetType.Laser: return "LASER";
                    case Bo4AssetType.Localize: return "STR";
                    case Bo4AssetType.Accuracy: return "ACCU";
                    case Bo4AssetType.Collmap: return "COLLMAP";
                    default: return Type.ToString().ToUpperInvariant();
                }
            }
        }

        /// <summary>Footstep tables, surface sound defs and surface FX tables.</summary>
        public bool IsFootstep
        {
            get { return Type == Bo4AssetType.FootstepTable || Type == Bo4AssetType.SurfaceSoundDef || Type == Bo4AssetType.SurfaceFxTable; }
        }

        /// <summary>Footstep/surface tables, AI FX bundles, destructible defs, physics presets and materials export as BO3 GDT entries.</summary>
        public bool IsGdt
        {
            get { return IsFootstep || IsAiFxTable || IsDestructibleDef || Type == Bo4AssetType.PhysPreset || Type == Bo4AssetType.Material || Type == Bo4AssetType.Lighting || Type == Bo4AssetType.Fog || Type == Bo4AssetType.Beam || Type == Bo4AssetType.Destructible || Type == Bo4AssetType.XModel || Type == Bo4AssetType.Weapon || Type == Bo4AssetType.WeaponCamo || Type == Bo4AssetType.Attachment || Type == Bo4AssetType.AttachmentUnique || IsWeaponSupport; }
        }

        /// <summary>A tracer / rumble / xcam...'s BO3 entry name once the export has named it against BO3's stock one (BO4 name,
        /// or name_t8 when BO3's differs) - the file name follows it.</summary>
        public string Bo3EntryName { get; set; }

        /// <summary>The BO3 GDF a weapon-support asset is written as.</summary>
        public string SupportGdf
        {
            get
            {
                switch (Type)
                {
                    case Bo4AssetType.SharedWeaponSounds: return "sharedweaponsounds";
                    case Bo4AssetType.TagFx: return "tagfx";
                    case Bo4AssetType.ImpactFxTable: return "impactsfxtable";
                    case Bo4AssetType.ImpactSoundsTable: return "impactsoundstable";
                    case Bo4AssetType.EntitySoundImpacts: return "entitysoundimpacts";
                    case Bo4AssetType.EntityFxImpacts: return "entityfximpacts";
                    case Bo4AssetType.BulletPenetration: return "bullet_penetration";
                    case Bo4AssetType.LocDmgTable: return "locdmgtable";
                    case Bo4AssetType.AimTable: return "aimtable";
                    case Bo4AssetType.Shellshock: return "shellshock";
                    case Bo4AssetType.ZBarrier: return "zbarrier";
                    case Bo4AssetType.PlayerSoundsTable: return "playersoundstable";
                    case Bo4AssetType.PlayerFxTable: return "playerfxtable";
                    case Bo4AssetType.XModelAlias: return "xmodelalias";
                    case Bo4AssetType.Character: return "character";
                    case Bo4AssetType.AiType: return "aitype";
                    case Bo4AssetType.Vehicle: return "vehicle";
                    case Bo4AssetType.VehicleFxDef: return "vehiclefxdef";
                    case Bo4AssetType.VehicleSoundDef: return "vehiclesounddef";
                    case Bo4AssetType.Tracer: return "tracer";
                    case Bo4AssetType.Rumble: return "rumble";
                    case Bo4AssetType.XCam: return "xcam";
                    case Bo4AssetType.FlameTable: return "flametable";
                    case Bo4AssetType.Laser: return "laser";
                    default: return "";
                }
            }
        }

        /// <summary>Tracers, lasers, flame tables, rumbles, impact FX / sound tables, tag FX, shared weapon sounds, xcams (Bo4WeaponSupport.cs).</summary>
        public bool IsWeaponSupport
        {
            get
            {
                switch (Type)
                {
                    case Bo4AssetType.SharedWeaponSounds: case Bo4AssetType.TagFx: case Bo4AssetType.ImpactFxTable: case Bo4AssetType.ImpactSoundsTable: case Bo4AssetType.EntitySoundImpacts:
                    case Bo4AssetType.Tracer: case Bo4AssetType.Rumble: case Bo4AssetType.XCam: case Bo4AssetType.FlameTable: case Bo4AssetType.Laser:
                    case Bo4AssetType.EntityFxImpacts: case Bo4AssetType.BulletPenetration: case Bo4AssetType.LocDmgTable: case Bo4AssetType.AimTable: case Bo4AssetType.Shellshock: case Bo4AssetType.ZBarrier:
                    case Bo4AssetType.PlayerSoundsTable: case Bo4AssetType.PlayerFxTable: case Bo4AssetType.XModelAlias: case Bo4AssetType.Character: case Bo4AssetType.AiType: case Bo4AssetType.Vehicle: case Bo4AssetType.VehicleFxDef: case Bo4AssetType.VehicleSoundDef: return true;
                    default: return false;
                }
            }
        }

        /// <summary>
        /// A material's name as BO3 can use it: BO4 names carry a class folder ("mc/", "ei/") and sometimes a "|dup" style
        /// suffix, neither of which a BO3 asset name or file name can have.
        /// </summary>
        public static string MaterialBaseName(string name)
        {
            int bar = name.IndexOf('|');
            if (bar > 0) name = name.Substring(0, bar);
            int slash = name.LastIndexOf('/');
            return slash >= 0 ? name.Substring(slash + 1) : name;
        }

        public string Extension
        {
            get
            {
                if (Type == Bo4AssetType.Image) return ".png";
                if (IsGameData) return System.IO.Path.GetExtension(GameDataBaseName);
                if (IsGdt) return ".gdt";
                if (Type == Bo4AssetType.ScriptBundle) return ".json";
                if (Type == Bo4AssetType.Sound) return ".csv";
                if (Type == Bo4AssetType.Fx) return ".efx";
                if (Type == Bo4AssetType.Localize) return ".str";
                if (Type == Bo4AssetType.Accuracy) return ".accu";
                if (Type == Bo4AssetType.Collmap) return ".map";
                if (Type == Bo4AssetType.Ttf) return FontExtension ?? ".ttf";
                return "." + TypeLabel.ToLowerInvariant();
            }
        }

        /// <summary>Folder under share/raw that the BO3 mod tools expect this type in.</summary>
        public string RawFolder
        {
            get
            {
                switch (Type)
                {
                    case Bo4AssetType.AnimStateMachine: return "animstatemachines";
                    case Bo4AssetType.BehaviorTree:
                    case Bo4AssetType.BehaviorStateMachine: return "behavior";
                    case Bo4AssetType.ScriptBundle: return string.IsNullOrEmpty(BundleType) ? "scriptbundles" : System.IO.Path.Combine("scriptbundles", SafeFileName(BundleType)); // one folder per bundle type
                    case Bo4AssetType.Fx: return "fx";
                    case Bo4AssetType.LensFlare: return "lensflares";
                    case Bo4AssetType.Ttf: return "fonts"; // BO3 keeps them in share/raw/fonts under their original names
                    case Bo4AssetType.Sound: return System.IO.Path.Combine("sound", "aliases"); // add the CSV to your map's .szc
                    case Bo4AssetType.Localize: return "localizedstrings"; // zone: localize,<file>
                    case Bo4AssetType.Accuracy: return System.IO.Path.Combine("accuracy", Name.Contains("/") ? Name.Substring(0, Name.IndexOf('/')) : "aivsai");
                    case Bo4AssetType.Collmap: return "collmaps"; // the xmodel's CollisionMap key names <model>.map
                    default: return "animtables";
                }
            }
        }

        /// <summary>Output folder relative to the export root (GDTs go to source_data, the rest to share/raw).</summary>
        public string OutputFolder
        {
            get
            {
                if (Type == Bo4AssetType.Image) return System.IO.Path.Combine("texture_assets", "black_ops_4"); // + t8_images.gdt in source_data
                if (IsGameData) return System.IO.Path.Combine("share", "raw", GameDataFolder);
                if (IsGdt) return "source_data";
                if (Type == Bo4AssetType.Fx) // effects go to their own path under share/raw/fx
                {
                    string dir = System.IO.Path.GetDirectoryName(Bo4AssetExporter.EfxPathFor(EffectName).Replace('/', System.IO.Path.DirectorySeparatorChar));
                    return string.IsNullOrEmpty(dir) ? System.IO.Path.Combine("share", "raw", "fx") : System.IO.Path.Combine("share", "raw", "fx", dir);
                }
                return System.IO.Path.Combine("share", "raw", RawFolder);
            }
        }

        public string FileName
        {
            get
            {
                if (IsGameData) return (GameDataT8 ? "t8_" : "") + GameDataBaseName;

                // Fonts: the original file name if known, else the asset name, else the name inside the font file
                if (Type == Bo4AssetType.Ttf)
                {
                    if (!string.IsNullOrEmpty(SourceFile)) return SourceFile;
                    if (Name.StartsWith("hash_") && !string.IsNullOrEmpty(FontName))
                        return SafeFileName(FontName.Replace(' ', '_')) + Extension;
                }

                // Sound banks: zm_escape.all -> zm_escape_all.csv (the dot would read as an extension)
                if (Type == Bo4AssetType.Sound) return SafeFileName(Name.Replace('.', '_')) + Extension;

                if (Type == Bo4AssetType.Material) return SafeFileName(MaterialBaseName(Name)) + Extension;
                if (Type == Bo4AssetType.Image) return SafeFileName(Name) + Extension;

                // Sun settings: maps/zm/zm_escape.d3dbsp -> zm_escape_t8_ssi.gdt
                if (Type == Bo4AssetType.Lighting) return SafeFileName(Bo4AssetExporter.LightingMapName(Name) + "_t8_ssi") + Extension;
                if (Type == Bo4AssetType.Fog) return SafeFileName(Bo4AssetExporter.LightingMapName(Name) + "_t8_fog") + Extension;

                // Attachments: the BO3 entry name (acog -> acog_t8.gdt)
                if (Type == Bo4AssetType.Attachment) return SafeFileName(Bo4AssetExporter.Bo3AttachmentName(Name)) + Extension;
                if (Type == Bo4AssetType.AttachmentUnique) return SafeFileName(Bo4AssetExporter.Bo3AttachmentUniqueName(Name)) + Extension;
                // tracers, rumbles, xcams...: <gdf>_<entry>.gdt - one name can be several of these types ("default" is an impact FX
                // table, impact sounds table, tag FX and shared weapon sounds)
                if (IsWeaponSupport) return SafeFileName(SupportGdf + "_" + (string.IsNullOrEmpty(Bo3EntryName) ? Name : Bo3EntryName)) + Extension;

                // Weapons: the BO3 entry name (_zm), e.g. ar_standard_t8_mp -> ar_standard_t8_zm.gdt
                if (Type == Bo4AssetType.Weapon) return SafeFileName(Bo4AssetExporter.Bo3WeaponName(Name)) + Extension;

                if (Type == Bo4AssetType.Fx) { string p = Bo4AssetExporter.EfxPathFor(EffectName); return SafeFileName(p.Substring(p.LastIndexOf('/') + 1)) + Extension; }

                string n = Name.Replace('\\', '/');
                int slash = n.LastIndexOf('/');
                if (slash >= 0) n = n.Substring(slash + 1);
                return n.EndsWith(Extension) ? n : n + Extension;
            }
        }

        /// <summary>
        /// The combined GDT in source_data this type's entries go into (every material in t8_materials.gdt, every weapon in
        /// t8_weapons.gdt...) - exporting an entry again replaces it there. Images and effect materials have their own
        /// (t8_images.gdt, t8_gfx.gdt).
        /// </summary>
        public string CombinedGdtName { get { return CombinedGdtFor(Type, IsAiFxTable, IsDestructibleDef); } }

        public static string CombinedGdtFor(Bo4AssetType type, bool aiFx = false, bool destructible = false)
        {
            if (aiFx) return "t8_aifxtables.gdt";
            if (destructible) return "t8_destructibledefs.gdt";
            switch (type)
            {
                case Bo4AssetType.Material: return "t8_materials.gdt";
                case Bo4AssetType.Weapon: return "t8_weapons.gdt";
                case Bo4AssetType.WeaponCamo: return "t8_camo_tables.gdt";
                case Bo4AssetType.Attachment: return "t8_attachments.gdt";
                case Bo4AssetType.AttachmentUnique: return "t8_attachment_uniques.gdt";
                case Bo4AssetType.Destructible: return "t8_destructibles.gdt";
                case Bo4AssetType.XModel: return "t8_xmodels.gdt";
                case Bo4AssetType.XAnim: return "t8_xanims.gdt";
                case Bo4AssetType.Beam: return "t8_beams.gdt";
                case Bo4AssetType.Lighting: return "t8_ssi.gdt";
                case Bo4AssetType.Fog: return "t8_fog.gdt";
                case Bo4AssetType.FootstepTable: return "t8_footstep_tables.gdt";
                case Bo4AssetType.SurfaceSoundDef: return "t8_surface_sound_defs.gdt";
                case Bo4AssetType.SurfaceFxTable: return "t8_surface_fx_tables.gdt";
                case Bo4AssetType.PhysPreset: return "t8_physpresets.gdt";
                case Bo4AssetType.SharedWeaponSounds: return "t8_shared_weapon_sounds.gdt";
                case Bo4AssetType.TagFx: return "t8_tag_fx.gdt";
                case Bo4AssetType.ImpactFxTable: return "t8_impact_fx_tables.gdt";
                case Bo4AssetType.ImpactSoundsTable: return "t8_impact_sounds_tables.gdt";
                case Bo4AssetType.EntitySoundImpacts: return "t8_entity_sound_impacts.gdt";
                case Bo4AssetType.EntityFxImpacts: return "t8_entity_fx_impacts.gdt";
                case Bo4AssetType.BulletPenetration: return "t8_bullet_penetration.gdt";
                case Bo4AssetType.LocDmgTable: return "t8_locdmg_tables.gdt";
                case Bo4AssetType.AimTable: return "t8_aim_tables.gdt";
                case Bo4AssetType.Shellshock: return "t8_shellshocks.gdt";
                case Bo4AssetType.ZBarrier: return "t8_zbarriers.gdt";
                case Bo4AssetType.PlayerSoundsTable: return "t8_player_sounds_tables.gdt";
                case Bo4AssetType.PlayerFxTable: return "t8_player_fx_tables.gdt";
                case Bo4AssetType.XModelAlias: return "t8_xmodel_aliases.gdt";
                case Bo4AssetType.Character: return "t8_characters.gdt";
                case Bo4AssetType.AiType: return "t8_aitypes.gdt";
                case Bo4AssetType.Vehicle: return "t8_vehicles.gdt";
                case Bo4AssetType.VehicleFxDef: return "t8_vehicle_fx_defs.gdt";
                case Bo4AssetType.VehicleSoundDef: return "t8_vehicle_sound_defs.gdt";
                case Bo4AssetType.Tracer: return "t8_tracers.gdt";
                case Bo4AssetType.Rumble: return "t8_rumbles.gdt";
                case Bo4AssetType.XCam: return "t8_xcams.gdt";
                case Bo4AssetType.FlameTable: return "t8_flame_tables.gdt";
                case Bo4AssetType.Laser: return "t8_lasers.gdt";
                default: return "bo4_" + type.ToString().ToLowerInvariant() + ".gdt";
            }
        }

        public string HashText { get { return NameHash.ToString("x"); } }

        /// <summary>The normal export changes BO4's data for BO3 (GDT entries, sound alias CSVs) - its raw export is JSON instead.</summary>
        public bool HasBo3Changes { get { return IsGdt || Type == Bo4AssetType.Sound || Type == Bo4AssetType.Fx || Type == Bo4AssetType.LensFlare; } }

        /// <summary>An effect's name for its .efx path (its hash when the dictionaries don't know it).</summary>
        public string EffectName { get { return string.IsNullOrEmpty(Name) ? "hash_" + HashText : Name; } }

        /// <summary>Raw export folder, relative to the export root: raw\&lt;type&gt; (e.g. raw\physpreset, raw\ai_bt).</summary>
        public string RawOutputFolder { get { return IsGameData ? System.IO.Path.Combine("raw", TypeLabel.ToLowerInvariant(), GameDataFolder) : System.IO.Path.Combine("raw", TypeLabel.ToLowerInvariant()); } }

        /// <summary>Raw export file name: .json for types changed for BO3, otherwise the same file as the normal export.</summary>
        public string RawFileName
        {
            get
            {
                if (!HasBo3Changes) return FileName;
                string n = FileName;
                return n.Substring(0, n.Length - Extension.Length) + ".json";
            }
        }

        internal static string SafeFileName(string s)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
