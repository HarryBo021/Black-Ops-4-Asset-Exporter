t8_bloom.dll - BO4's bloom limit for BO3 (Black Ops 4 Asset Exporter)
=====================================================================

BO4's bloom never counts a pixel as brighter than 100, however hot the effect is. BO3's bloom has no limit, so BO4 effects at
BO4's own brightness (up to 65536) turn into a giant ball of light wherever the map has bloom (a pbg_box with a bloom .lvi).
This DLL puts BO4's limit into BO3's bloom (the bloom_downsample_l1 shader) while your map runs. Pixels of 50 or less are not
changed at all, so BO3's own lights and effects keep their look unless they are very hot.

DO I NEED IT?
  The exporter's Settings > "Use BO4's real effect brightness (needs t8_bloom + t8_tonemap)":
    ticked (default)  effect materials keep BO4's real brightness (absolute / _pb_ ones at BO4's value / 256, as Treyarch
                      converted its shared materials) - the map needs this DLL and t8_tonemap.dll.
    unticked          the brightness is lowered to suit BO3's own bloom - no DLL. Close to BO4, with smaller hot cores on the
                      brightest effects.
  The setting only changes what the next export writes. Re-export the effect materials after changing it.

INSTALL (usermap)
  1. Copy into usermaps\<your map>\ (the folders match the map's own):
        zone\t8_bloom.dll
        ui\t8_bloom\t8_bloom.lua
  2. Add to zone_source\<your map>.zone:
        rawfile,ui/t8_bloom/t8_bloom.lua
  3. Add to your map's client script (scripts\zm\<your map>.csc), in main() after zm_usermap::main();
        luiLoad( "ui.t8_bloom.t8_bloom" );
  4. Link the map. The DLL is loaded from usermaps\<your map>\zone, so it goes out with the map's zone folder.

CHECKING IT WORKS
  The DLL writes t8_bloom.log next to itself. "BO4's bloom limit is on" means it's working. It takes a few seconds after the map
  loads (about 15 on the PC it was made on): the shaders are found by their code, not at fixed addresses. If it finds none, it
  logs that and changes nothing.
  To compare while you play: put an empty t8_bloom_off.txt next to the DLL for BO3's own bloom, delete it for BO4's limit again
  (checked every 2 seconds).

LIMITS
  - Usermaps only for now (it looks for the DLL in usermaps\<map>\zone, not in a mod).
  - Only the limit is BO4's. The bloom's shape, strength and colour are still BO3's, from your map's bloom .lvi.
  - It is separate from t8_tonemap.dll and doesn't need it. The two haven't been tested together.

SOURCE
  source\t8_bloom.cpp, source\build.bat (Visual Studio 2022 C++; static runtime, so players need nothing installed).
  Run build.bat to rebuild t8_bloom.dll next to it.