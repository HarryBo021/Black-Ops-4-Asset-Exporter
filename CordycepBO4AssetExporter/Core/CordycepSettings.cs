using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Where Cordycep and Black Ops 4 are, and what to load when the exporter starts Cordycep itself.
    /// Saved to %AppData%\Black Ops 4 Asset Exporter\cordycep.ini (its own file - FileTypeFilter rewrites settings.ini).
    /// </summary>
    public sealed class CordycepSettings
    {
        /// <summary>Full path to Cordycep.CLI.exe. Not set until the user picks it (asked on first run).</summary>
        public string CordycepExe { get; set; } = "";
        /// <summary>The Black Ops 4 install folder (what RunBO4.bat passes to init). Not set until the user picks it.</summary>
        public string GameDir { get; set; } = "";
        /// <summary>setlocaleprefix - loads the en_ version of each fast file too.</summary>
        public string LocalePrefix { get; set; } = "en_";
        /// <summary>Fast files to load after the common ones, separated by spaces or commas (e.g. "zm_escape").</summary>
        public string FastFiles { get; set; } = "zm_escape";
        /// <summary>Which of Cordycep's common files to load: "*" = all of them (loadcommonfiles), otherwise a list (can be empty).</summary>
        public string CommonFiles { get; set; } = AllCommonFiles;
        public const string AllCommonFiles = "*";
        /// <summary>Close Cordycep when the exporter closes - only ever a Cordycep the exporter started itself.</summary>
        public bool CloseOnExit { get; set; } = true;
        /// <summary>Load assets with Wolff (tools\wolffzones.exe: zone images on disk, no Cordycep or game running) instead of Cordycep.</summary>
        public bool UseWolff { get; set; }
        /// <summary>Also write each asset as BO4 stores it (no BO3 changes) to raw\ under the export folder.</summary>
        public bool ExportRaw { get; set; } = false;
        /// <summary>Exporting a material also writes its BO4 shaders (DXBC + annotated disassembly) to bo4_shaders\&lt;material&gt;.</summary>
        public bool ExportShaders { get; set; } = false;
        /// <summary>The ticked "also export what it uses" rules (Bo4AssetExporter.IncludeRules keys, File types window).</summary>
        public HashSet<string> Includes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Exporting a material also writes its textures as PNGs to texture_assets\black_ops_4 (needs the .NET 8 runtime).</summary>
        public bool ExportTextures { get; set; } = true;
        /// <summary>Exporting a sound bank also writes the audio its aliases play as WAVs to sound_assets (needs the .NET 8 runtime).</summary>
        public bool ExportSounds { get; set; } = true;
        /// <summary>Assets identical to BO3's own (weapon-support / gameplay tables, stock images and materials, BO3's effect
        /// materials) are written too, under BO3's name - unless BO3's entry is already in a GDT in the export folder.</summary>
        public bool ExportBo3Matches { get; set; }
        /// <summary>Effect materials keep BO4's own brightness (needs t8_bloom.dll + t8_tonemap.dll in the map; absolute ones at BO4 / 256); off: adjusted for BO3's own bloom.</summary>
        public bool RealEffectBrightness { get; set; } = true;
        /// <summary>The Black Ops III folder (mod tools): its non-stock GDTs are read so an export doesn't re-export what's already
        /// ported there. Empty = not set (never looked up from Steam).</summary>
        public string ModToolsDir { get; set; } = "";
        /// <summary>Settings > Skip what's already in my BO3 GDTs: read the mod tools' own / community GDTs (off by default).</summary>
        public bool CheckModTools { get; set; }
        /// <summary>Weapon variants (upgraded, dual optic...) exported together with their base weapon are written as derived
        /// GDT entries ("child" [ "parent" ], only the keys that differ) instead of full ones.</summary>
        public bool DeriveWeapons { get; set; } = true;
        /// <summary>Model formats (Settings ▾ > Model formats): BO3 .xmodel_bin + its xmodel GDT entry, Cast and SEModel for Maya.</summary>
        public bool ModelBin { get; set; } = true;
        public bool ModelCast { get; set; }
        public bool ModelSEModel { get; set; }
        /// <summary>Every LOD of a model (own files, listed in the GDT entry), not just the best one.</summary>
        public bool ModelAllLods { get; set; } = true;

        /// <summary>Maya's mayapy.exe - converts Maya conversion rigs (Animations tab > Add conversion rig > Import Maya rig). Found under Program Files\Autodesk when empty.</summary>
        public string MayaPy { get; set; } = "";

        /// <summary>Animations tab > Settings: the formats an animation exports as.</summary>
        public bool AnimBin { get; set; } = true;
        public bool AnimSEAnim { get; set; }
        public bool AnimCast { get; set; }

        /// <summary>Animations tab: the model anims are previewed on in APE through a conversion rig (a BO3 model weighted to
        /// its target joints, e.g. stock T7 viewarms) - the xanim entries' previewModel.</summary>
        public string AnimPreviewModel { get; set; } = "";

        /// <summary>Weapons tab > Settings: exporting a weapon also exports its models / its viewmodel anims (through
        /// WeaponConversionRig, a file in conversion_rigs - empty: none), into black_ops_4\&lt;weapon&gt;.</summary>
        public bool WeaponModels { get; set; }
        public bool WeaponAnims { get; set; }
        /// <summary>Weapons tab > Settings: exporting a gun also writes its sound aliases - share\raw\sound\aliases\&lt;gun&gt;.csv - and
        /// (with Also export sound files) their WAVs; CombinedSoundAliases merges the same rows into t8_weapons.csv too.</summary>
        public bool WeaponSounds { get; set; } = true;
        public bool CombinedSoundAliases { get; set; } = true;
        public string WeaponConversionRig { get; set; } = "";

        /// <summary>The GDT box: every GDT entry an export writes goes into source_data\<this> (empty: each type's own combined GDT).</summary>
        public string CustomGdt { get; set; } = "";

        /// <summary>Every GDT the GDT box has exported into - the exporter's own, like t8_materials.gdt (an asset in one isn't written to another).</summary>
        public List<string> CustomGdts { get; set; } = new List<string>();
        /// <summary>The model GDTs weapon exports have written (a shared model's own GDT: attach_t8_optic_acog.gdt) - the exporter's own too.</summary>
        public List<string> ModelGdts { get; set; } = new List<string>();
        /// <summary>Which camo table a weapon GDT's "camo" key names: "bo4" (BO4's camos), "bo3" (the _t7 table with BO3's stock
        /// camos) or "none".</summary>
        public string WeaponCamoTable { get; set; } = "bo4";        /// <summary>Check the hash-slinging-slasher name lists for updates when the exporter starts (NameListUpdater).</summary>
        public bool UpdateNamesOnStart { get; set; } = true;
        /// <summary>The all_names commit the dictionaries were last updated to ("" = never).</summary>
        public string NamesCommit { get; set; } = "";
        /// <summary>The cod-name-db release Saluki's name packs were last updated to ("" = never).</summary>
        public string NamePacksVersion { get; set; } = "";

        public string CordycepDir { get { return Path.GetDirectoryName(CordycepExe); } }

        public bool CordycepExeValid { get { return !string.IsNullOrWhiteSpace(CordycepExe) && File.Exists(CordycepExe); } }
        public bool GameDirValid { get { return !string.IsNullOrWhiteSpace(GameDir) && Directory.Exists(GameDir); } }

        /// <summary>True once cordycep.ini exists (the paths have been saved at least once).</summary>
        public static bool HasSavedFile { get { return File.Exists(SettingsPath); } }
        public string LogPath { get { return Path.Combine(CordycepDir, "Log.txt"); } }

        public List<string> FastFileList { get { return SplitNames(FastFiles); } }

        public bool LoadsAllCommonFiles { get { return (CommonFiles ?? "").Trim() == AllCommonFiles; } }

        /// <summary>The common files that get loaded, in the order Cordycep's handler config lists them.</summary>
        public List<string> CommonFileList
        {
            get
            {
                var handler = HandlerCommonFiles();
                if (LoadsAllCommonFiles) return handler;
                return SplitNames(CommonFiles).OrderBy(n => { int i = handler.FindIndex(h => h.Equals(n, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; }).ToList();
            }
        }

        static List<string> SplitNames(string s)
        {
            return (s ?? "").Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(n => n.Trim()).Where(n => n.Length > 0 && n != AllCommonFiles).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>The command line: RunBO4.bat's, then the common files (loadcommonfiles when all are ticked), then "load" for each fast file.</summary>
        public string Arguments
        {
            get
            {
                string args = "sethandler bo4 init \"" + GameDir.TrimEnd('\\') + "\"";
                if (!string.IsNullOrWhiteSpace(LocalePrefix))
                    args += " setlocaleprefix \"" + LocalePrefix.Trim() + "\"";
                if (LoadsAllCommonFiles) args += " loadcommonfiles";
                foreach (string ff in LoadList)
                    args += " load " + ff;
                return args;
            }
        }

        /// <summary>Every fast file named by its own "load" (individually ticked common files, then the rest) - what the launcher waits for.</summary>
        public List<string> LoadList
        {
            get
            {
                var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (LoadsAllCommonFiles) loaded.UnionWith(HandlerCommonFiles());
                var list = new List<string>();
                foreach (string ff in LoadsAllCommonFiles ? FastFileList : CommonFileList.Concat(FastFileList))
                    if (loaded.Add(ff)) list.Add(ff);
                return list;
            }
        }

        // ------------------------------------------------------------------ fast file lists

        // Cordycep 2.9's CoDBO4Handler.toml CommonFiles, for when the config can't be read
        static readonly string[] DefaultCommonFiles =
        {
            "core_bootstrap", "core_frontend", "core_ui", "core_common", "core_all",
            "mp_common", "mp_common_all", "mp_common_script", "zm_common", "zm_common_all", "zm_common_script",
            "wz_common", "wz_common_all", "wz_common_script",
        };

        /// <summary>What "loadcommonfiles" loads: CommonFiles in Cordycep's Data\Configs\CoDBO4Handler.toml.</summary>
        public List<string> HandlerCommonFiles()
        {
            try
            {
                if (CordycepExeValid)
                {
                    string toml = Path.Combine(CordycepDir, "Data", "Configs", "CoDBO4Handler.toml");
                    if (File.Exists(toml))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(toml), @"(?m)^\s*CommonFiles\s*=\s*\[(.*?)\]", System.Text.RegularExpressions.RegexOptions.Singleline);
                        if (m.Success)
                        {
                            var names = m.Groups[1].Value.Split('\n')
                                .Select(l => { int c = l.IndexOf('#'); return c >= 0 ? l.Substring(0, c) : l; })
                                .SelectMany(l => System.Text.RegularExpressions.Regex.Matches(l, "\"([^\"]+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value))
                                .ToList();
                            if (names.Count > 0) return ForThisSource(names);
                        }
                    }
                }
            }
            catch (Exception) { } // fall back to the stock list
            return ForThisSource(DefaultCommonFiles.ToList());
        }

        // Wolff's "all the common files" leaves Blackout's out (they stay under Blackout in the fast file list, to tick by hand)
        List<string> ForThisSource(List<string> names)
        {
            if (UseWolff) names.RemoveAll(n => n.StartsWith("wz_", StringComparison.OrdinalIgnoreCase));
            return names;
        }

        static string FastFileCachePath
        {
            get { return Path.Combine(Path.GetDirectoryName(SettingsPath), "fastfiles.txt"); }
        }

        /// <summary>The fast file list last read from this Black Ops 4 folder, or null if there isn't one.</summary>
        public static List<string> CachedFastFiles(string gameDir)
        {
            try
            {
                if (!File.Exists(FastFileCachePath)) return null;
                var lines = File.ReadAllLines(FastFileCachePath);
                if (lines.Length == 0 || !lines[0].Equals("# " + (gameDir ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return null;
                return lines.Skip(1).Where(l => l.Length > 0).ToList();
            }
            catch (Exception) { return null; }
        }

        public static void CacheFastFiles(string gameDir, IEnumerable<string> names)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FastFileCachePath));
                File.WriteAllLines(FastFileCachePath, new[] { "# " + (gameDir ?? "").TrimEnd('\\') }.Concat(names));
            }
            catch (Exception) { } // it's only a cache
        }

        /// <summary>Why Cordycep can't be started with these settings, or null if it can.</summary>
        public string Problem()
        {
            if (string.IsNullOrWhiteSpace(CordycepExe) || !File.Exists(CordycepExe))
                return "Cordycep.CLI.exe wasn't found. Set where it is in Settings ▾ > Set Cordycep path.";
            if (string.IsNullOrWhiteSpace(GameDir) || !Directory.Exists(GameDir))
                return "The Black Ops 4 folder wasn't found. Set it in Settings ▾ > Set Black Ops 4 path.";
            return null;
        }

        // ------------------------------------------------------------------ cordycep.ini

        static string SettingsPath
        {
            get { return Path.Combine(AppInfo.RoamingDir, "cordycep.ini"); }
        }

        public static CordycepSettings Load()
        {
            var s = new CordycepSettings();
            try
            {
                if (!File.Exists(SettingsPath)) { s.UseWolff = true; return s; } // a new install needs nothing but the game; a saved one keeps its choice
                foreach (var line in File.ReadAllLines(SettingsPath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "cordycep_exe": s.CordycepExe = value; break;
                        case "game_dir": s.GameDir = value; break;
                        case "locale_prefix": s.LocalePrefix = value; break;
                        case "fast_files": s.FastFiles = value; break;
                        case "common_files": s.CommonFiles = value; break;
                        case "close_on_exit": s.CloseOnExit = value == "1"; break;
                        case "use_wolff": s.UseWolff = value == "1"; break;
                        case "export_raw": s.ExportRaw = value == "1"; break;
                        case "export_shaders": s.ExportShaders = value == "1"; break;
                        case "include": foreach (var k in value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) s.Includes.Add(k.Trim()); break;
                        case "export_textures": s.ExportTextures = value == "1"; break;
                        case "export_sounds": s.ExportSounds = value == "1"; break;
                        case "export_bo3_matches": s.ExportBo3Matches = value == "1"; break;
                    case "real_effect_brightness": s.RealEffectBrightness = value == "1"; break;
                        case "mod_tools_dir": s.ModToolsDir = value; break;
                        case "check_mod_tools": s.CheckModTools = value == "1"; break;                        case "derive_weapons": s.DeriveWeapons = value == "1"; break;
                        case "model_bin": s.ModelBin = value == "1"; break;
                        case "model_cast": s.ModelCast = value == "1"; break;
                        case "model_semodel": s.ModelSEModel = value == "1"; break;
                        case "model_all_lods": s.ModelAllLods = value == "1"; break;
                    case "mayapy": s.MayaPy = value; break;
                    case "anim_bin": s.AnimBin = value == "1"; break;
                    case "anim_seanim": s.AnimSEAnim = value == "1"; break;
                    case "anim_cast": s.AnimCast = value == "1"; break;
                    case "anim_preview_model": s.AnimPreviewModel = value; break;
                    case "weapon_models": s.WeaponModels = value == "1"; break;
                    case "weapon_anims": s.WeaponAnims = value == "1"; break;
                    case "weapon_sounds": s.WeaponSounds = value == "1"; break;
                    case "combined_sound_aliases": s.CombinedSoundAliases = value == "1"; break;
                    case "weapon_conversion_rig": s.WeaponConversionRig = value; break;
                    case "custom_gdt": s.CustomGdt = value; break;
                    case "custom_gdts": s.CustomGdts = value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList(); break;
                    case "model_gdts": s.ModelGdts = value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList(); break;
                        case "weapon_camo_table": if (value == "bo4" || value == "bo3" || value == "none") s.WeaponCamoTable = value; break;                        case "update_names_on_start": s.UpdateNamesOnStart = value == "1"; break;
                        case "names_commit": s.NamesCommit = value; break;
                        case "name_packs_version": s.NamePacksVersion = value; break;
                    }
                }
            }
            catch (Exception) { } // unreadable settings just means defaults
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                File.WriteAllLines(SettingsPath, new[]
                {
                    "cordycep_exe=" + CordycepExe,
                    "game_dir=" + GameDir,
                    "locale_prefix=" + LocalePrefix,
                    "fast_files=" + FastFiles,
                    "common_files=" + CommonFiles,
                    "close_on_exit=" + (CloseOnExit ? "1" : "0"),
                    "use_wolff=" + (UseWolff ? "1" : "0"),
                    "export_raw=" + (ExportRaw ? "1" : "0"),
                    "export_shaders=" + (ExportShaders ? "1" : "0"),
                    "include=" + string.Join(",", Includes.OrderBy(k => k)),
                    "export_textures=" + (ExportTextures ? "1" : "0"),
                    "export_sounds=" + (ExportSounds ? "1" : "0"),
                    "export_bo3_matches=" + (ExportBo3Matches ? "1" : "0"),
                "real_effect_brightness=" + (RealEffectBrightness ? "1" : "0"),
                    "mod_tools_dir=" + (ModToolsDir ?? ""),
                    "check_mod_tools=" + (CheckModTools ? "1" : "0"),                    "derive_weapons=" + (DeriveWeapons ? "1" : "0"),
                    "model_bin=" + (ModelBin ? "1" : "0"),
                    "model_cast=" + (ModelCast ? "1" : "0"),
                    "model_semodel=" + (ModelSEModel ? "1" : "0"),
                    "model_all_lods=" + (ModelAllLods ? "1" : "0"),
                "mayapy=" + MayaPy,
                "anim_bin=" + (AnimBin ? "1" : "0"),
                "anim_seanim=" + (AnimSEAnim ? "1" : "0"),
                "anim_cast=" + (AnimCast ? "1" : "0"),
                "anim_preview_model=" + AnimPreviewModel,
                "weapon_models=" + (WeaponModels ? "1" : "0"),
                "weapon_anims=" + (WeaponAnims ? "1" : "0"),
                "weapon_sounds=" + (WeaponSounds ? "1" : "0"),
                "combined_sound_aliases=" + (CombinedSoundAliases ? "1" : "0"),
                "weapon_conversion_rig=" + WeaponConversionRig,
                "custom_gdt=" + CustomGdt,
                "custom_gdts=" + string.Join(";", CustomGdts),
                "model_gdts=" + string.Join(";", ModelGdts),
                    "weapon_camo_table=" + WeaponCamoTable,                    "update_names_on_start=" + (UpdateNamesOnStart ? "1" : "0"),
                    "names_commit=" + NamesCommit,
                    "name_packs_version=" + NamePacksVersion,
                });
            }
            catch (Exception) { } // not being able to save shouldn't stop anything working
        }
    }
}
