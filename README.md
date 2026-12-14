# Black Ops 4 Asset Exporter - source and research

Ports Black Ops 4 assets (models, animations, materials, effects, weapons, sounds, game data...) into Black Ops III mod
tools formats. This is the source; the ready-to-run program is the release zip (see Releases). How to use it is in
`CordycepBO4AssetExporter/README.txt`, the readme that ships with the release.

(The project folder, namespace and class names still say Cordycep: the tool was called the Cordycep BO4 Asset Exporter
until December 2026. Cordycep is now only one of the two ways it loads assets.)

## Building

`CordycepBO4AssetExporter/CordycepBO4AssetExporter.csproj` - C# / WPF, .NET Framework 4.8. Build with Visual Studio 2022
or MSBuild:

    msbuild CordycepBO4AssetExporter.csproj /p:Configuration=Release

For a release to give out add `/t:Rebuild /p:DebugType=none /p:DebugSymbols=false` (otherwise the exe carries your PDB
path). The exe is `bin\Release\BlackOps4AssetExporter.exe`.

**One file isn't in this repository:** `dictionaries/hss_submissions.txt` (77 MB, over GitHub's file size limit). Copy it
from the release zip's `dictionaries\` folder into `CordycepBO4AssetExporter/dictionaries/` before building; without it
fewer asset names resolve.

## What's where

```
CordycepBO4AssetExporter/      the exporter
  Core/                        asset readers / writers (models, anims, materials, FX, weapons, sounds, gamedata...)
  dictionaries/                hash name lists the exporter loads (copied to the output by the csproj)
  conversion_rigs/             Blak's T8-T7 rig used for weapon anims
  bo3_t8_types/                BO3 mod tools files the exports need (-> bo3_mod_tools_files in the output):
                               the _t8 material types' techsetdefs and shaders
  native/                      bo4decrypt (string decryption) and the BO3 usermap DLLs, each with its source,
                               build script, loader and README; the built DLLs are included:
                                 t8_melee    BO4 weapon behaviour (specialist melee layout, script weapons...)
                                 t8_bloom    BO4's bloom limit (BO4 effects at their real brightness)
                                 t8_tonemap  BO4's tonemap (hot colours stay coloured)
  Tools/bo4images/             the .NET 8 helper for textures / models / sounds / the fast file list. Not built by the
                               csproj: compile bo4images.cs + bo4sounds.cs + nativecasc.cs with Roslyn csc against the
                               .NET 8 reference assemblies and CascLib.NET.dll (/nostdlib /unsafe), and put
                               bo4images.dll, bo4images.runtimeconfig.json and CascLib.NET.dll in the output's tools\
  Tools/bo4casc/               CascLib wrapper DLL (build line at the top of bo4casc.cpp)
  Tools/wolffzones/            the Wolff-based zone loader (GPL-3.0; full source, library sources and licences;
                               build steps in its README.md)
  README.txt                   the user readme that ships with the release
  THIRD_PARTY_NOTICES.txt      licences of everything bundled

research/                      notes and reverse-engineering findings behind the exporter
  weapon_export_decisions.md   every weapon export rule and why
  weapon_unmapped_keys.md      BO3 weapon keys not mapped yet
  remaining_asset_types.md     asset types still to do
  exporter_requirements.md     everything a user needs for the exporter to work
  material_settings_unknown.md / material_types_to_test.md / fx_materials_in_bo3_and_bo4.txt   material research
  bo3_*_structs / bo4_*_structs / *_enums.txt   struct and enum layouts (from the BO3 / BO4 debug builds and data)
  bo4_tonemap_bloom.md         why BO4 effects turned into a giant ball of light in BO3, and the fix (t8_bloom)
  bloom_2026-12-08/            the bloom shader analysis behind it
  bo4_melee_inputs.md, bo4_fire_variants.md, shield_material_issue.md   notes on specific features
  mk2_beam_script/             parked Ray Gun Mk2 beam work
  live_game/                   name lookup captured from the game (zm_escape)
```

## Licence

GPL-3.0 - see [LICENSE](LICENSE). Third-party parts keep their own licences, listed in
`CordycepBO4AssetExporter/THIRD_PARTY_NOTICES.txt` (Wolff is GPL-3.0 too; CascLib, bo4decrypt's ATIAN code and the
vcpkg libraries are MIT / zlib / their own). Black Ops 4 and Black Ops III and their assets belong to Activision; none
of the games' files are included.
