Black Ops 4 Asset Exporter
==========================

Ports Black Ops 4 assets into Black Ops 3 mod tools formats. It reads them straight from the game's files, or through
Cordycep if you prefer.

Keep the folder together: the exe needs dictionaries\, tools\, conversion_rigs\, strings.txt and bo4decrypt.dll
next to it.

You need
--------
- Windows 10/11 with .NET Framework 4.8 (built in).
- Black Ops 4 installed, with its files downloaded locally (textures in "remote" xpaks can't be exported).
  It doesn't have to be running.
- The .NET 8 runtime, for texture / model / sound export and the fast file list (https://dotnet.microsoft.com/download/dotnet/8.0).
- The Microsoft Visual C++ 2015-2022 x64 runtime (most PCs already have it), for tools\bo4casc.dll, which reads the
  BO4 files the other reader can't (https://aka.ms/vs/17/release/vc_redist.x64.exe).

First run
---------
The exporter asks where your Black Ops 4 folder is. Change it later in Settings.
On the first texture export it copies oo2core_6_win64.dll from your Black Ops 4 folder into tools\
(it isn't shipped - it's part of the game).

Settings and caches are kept in %AppData%\Black Ops 4 Asset Exporter\ (older versions, named Cordycep BO4 Asset Exporter,
used %AppData%\CordycepBO4AssetExporter\ - the first start moves it, and the converted zones, to the new name).

Loading assets
--------------
Pick the maps in Settings > Fast files to load, then press Load Black Ops 4.

Load reads the fast files with Wolff: neither Cordycep nor the game has to run. Each fast file is converted once to
%LocalAppData%\Black Ops 4 Asset Exporter\zones and kept until the game updates, so the first Load takes a few minutes and
later ones take under a minute. It takes disk space rather than memory: about 2.4 GB for the common files plus one
map. Delete that folder to get the space back; files are converted again when needed.

Only assets from the fast files you picked are listed. Blackout's common files (wz_common...) aren't part of "all
the common files" here; tick them under Blackout if you want them.

Using Cordycep instead (optional)
---------------------------------
Untick Settings > Load assets with Wolff to load through Cordycep. You then need Cordycep.CLI.exe (2.9.x tested),
whose BO4 handler needs a game dump made once, offline: run Cordycep's "dump" command on BlackOps4.exe (creates
Data\Dumps\BlackOps4_dump.exe). If Cordycep runs as administrator, run the exporter as administrator too.

Cordycep's load size depends on the fast files you pick. On a 16 GB PC keep it small - e.g. core_common zm_common
zm_common_all zm_common_script + one map.

Cordycep can't link BO4 effects that spawn other effects ("runners" - muzzle smoke, impact sparks). Wolff reads them
from the fast files. For Cordycep the links are kept in dictionaries\bo4_fx_runners.tsv (~2,700 captured from the zombies
maps, used automatically); to add more, use Settings > Collect effects' runner slots, then press Capture from game
with Black Ops 4 in a match on that map.

Exports
-------
Exported files keep BO3 paths (source_data\, model_export\, xanim_export\, texture_assets\, share\raw\...): export
into your BO3 folder, or copy the export folder's contents there, so APE finds them.

GDTs: with the GDT box empty, each type goes to its own t8_ GDT (t8_materials.gdt, t8_images.gdt...), effect
materials and their textures to t8_gfx.gdt. A weapon export puts what the gun owns into the gun's own GDT, named after
its model (wpn_t8_smg_capacity.gdt); type a name in the GDT box to use that GDT instead. Re-exporting replaces entries
in place. When an export moves entries out of a GDT, the status bar says which - copy those GDTs to BO3 again too.

Weapons tab
-----------
Exports weapons with their models, animations (through a conversion rig - Blak's T8-T7 rig is in conversion_rigs\),
camo tables, tracers, impact tables, rumbles and effects (Settings... on the tab picks what comes along).
Assets made for another gun are left out (the Borrows pane says which and why); assets several guns share are
exported once. Exporting several guns together works best.

BO4 weapon behaviour BO3 can't do on its own - bo3_usermap_files\t8_melee (a small DLL your map loads; install steps in
its README_t8_melee.txt). It acts only on the weapons named in t8_weapons.txt, which weapon exports write from BO4's own
data into the export folder's t8_melee\zone\ (copy it next to the DLL; add or remove names by hand):
- Specialist melee layout: BO4 specialist weapons like the Scepter of Ra (right trigger = beam / power loop, left
  trigger and the melee button = melee, both triggers = deploy).
- Script weapons (the Ray Gun Mk2-V): BO4 fires no engine bullet for them, their script does everything.
- Left / right fire animations (the Scythe).
- Hold ADS for the alt weapon (the Spectral Shield's key into the shield): dual-wield weapons whose alt weapon has "Alt
  Weapon Disable Switching" ticked, as the exporter writes them.

Effect brightness
-----------------
BO4 effects are much brighter than BO3's. Settings > "Use BO4's real effect brightness" (ticked by default) keeps BO4's
values (absolute / _pb_ materials at BO4's value / 256, the same conversion Treyarch used for materials both games
ship). Maps using these effects need two small DLLs from bo3_usermap_files (install steps in their READMEs):
- t8_bloom: BO4's bloom limit. Without it very bright effects turn into a giant ball of light wherever the map has bloom.
- t8_tonemap: BO4's tonemap. Keeps hot fire orange instead of white (it changes the whole map's look slightly too).
Untick the setting to lower the brightness to suit BO3's own bloom instead (no DLLs; smaller hot cores on the brightest
effects). It only changes what the next export writes.

Game data
---------
BO4's gamedata files (what BO3 keeps in share\raw\gamedata: tables, configs, stats, loot, weapons...) are on the Assets
tab: type gamedata in the search box and press Export all shown. Each goes to its own path under share\raw. Raw files
are the game's own bytes; .csv and .json tables are rebuilt from the fast file, so Treyarch's comment rows are gone.
Names BO4 only keeps as a hash stay hash_<hash> when no name list knows them.
gamedata\ddl and gamedata\playeranim are compiled in BO4, so they're rebuilt as text too: .ddl (every version, bit offsets in
comments; for reading, BO3's tools have no .ddl compiler to check them against) and playeranim_main, _loco_states and _events
.script (BO4's 13 source files can't be told apart, and their comments, defines, #gametype blocks and blend settings are gone).
A file already at that path is never replaced: byte for byte BO3's own = nothing written, anything different =
t8_<name> next to it. Each fast file has its own files: MP's baselines and tables need mp_common and an MP map loaded.

Sound globals, rumble graphs, bitfields
---------------------------------------
Also on the Assets tab (File types: Raw files, Rumbles & cameras): the sound globals (sound\globals\*.csv and
sound\contexts\*.ctx), each sound bank's ducks, reverbs and ambients (sound\ducks, sound\reverb, sound\ambients), every
rumble graph on its own (rumble\*.rmb) and the bitfields (bitfields\*.json). Same rule: nothing already there is replaced.

BO3 mod tools files
-------------------
Some BO4 materials have no BO3 equivalent, so the exporter writes them with extra material types (named *_t8):
lit_micro_tile_triple_mix_advanced_t8 for BO4's thin film (the Cordite), emissive_passthrough_transparent_scroll_t8
for BO4's glow overlays (the Spectral Shield's window - its glow is switched on by script, see the README). Install
them once: copy the folders in bo3_mod_tools_files\ into your BO3 root, again after updating the exporter. Details and
how to use each type in bo3_mod_tools_files\README_t8_material_types.txt.
bo3_mod_tools_files\deffiles\weaponcamo.awi REPLACES BO3's stock one (it raises the base materials per camo from 10
to 32 - BO4 guns need more): back up your deffiles\weaponcamo.awi first.

Names come from the hash dictionaries in dictionaries\ (hash-slinging-slasher, Greyhound, Saluki and names
found while porting) - checked for updates at start (Settings). Add your own with Add dictionary.

Licences
--------
tools\wolffzones.exe is GPL-3.0 (it links Wolff, https://github.com/Kenshin9977/wolff). Its complete source and licence
are in tools\wolffzones_source. See THIRD_PARTY_NOTICES.txt for this and the other third party parts.
