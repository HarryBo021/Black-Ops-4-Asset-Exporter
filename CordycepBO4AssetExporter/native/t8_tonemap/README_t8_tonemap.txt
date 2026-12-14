t8_tonemap.dll - BO4's tonemap for BO3 (Black Ops 4 Asset Exporter)
===================================================================

BO4 and BO3 put the same light values on screen before the final pass, but they turn them into colours differently:
  - BO3 runs red, green and blue through a fixed filmic curve each on its own, and adds the bloom afterwards. Very bright
    coloured light (BO4 effects are made much hotter than BO3's) clips to white and spreads into a big halo.
  - BO4 adds the bloom first, then compresses brightness only (the ITU-R BT.2390 curve, in ICtCp colour space), keeping
    the colour. A hot yellow glow stays yellow.
This DLL swaps BO3's final post shader (bloom_bloom_apply_lut) for one with BO4's maths while your map runs. Everything
else in that pass is BO3's own: the scene, vignette / lens distortion, auto exposure, the screen overlay, your map's colour
LUT (grading and visionsets) and the second output. Only the curve and where the bloom is added change.
BO4's SDR settings are used: black 0 nits, peak 100 nits (r_minLumSDR / r_maxLumSDR defaults), scene 1.0 = 100 nits.

It changes the look of the WHOLE map, not just effects: mid-tones come out about 10% darker (BO4's curve), and bright
saturated colours stay coloured instead of going white.

EFFECT GLOW (oit_apply)
  Effect sprites are shaded in BO3's oit_apply compute shader. BO4's version of that shader fades a sprite's glow once
  more by the sprite's alpha x fade (soft edges, depth feather, dissolve), and works out the glow's relative brightness
  from the particle colour rather than the lit colour. The DLL patches BO3's oit_apply the same way (two instructions per
  glow block, checked against every shipped permutation) so BO4 effects keep BO4's glow size instead of a big soft ball.
  A/B test: put an empty t8_oit_off.txt next to the DLL to keep BO3's own (t8_tonemap_off.txt does the same for the
  tonemap); the log says which is on.

INSTALL (usermap)
  1. Copy into usermaps\<your map>\ (the folders match the map's own):
        zone\t8_tonemap.dll
        ui\t8_tonemap\t8_tonemap.lua
  2. Add to zone_source\<your map>.zone:
        rawfile,ui/t8_tonemap/t8_tonemap.lua
  3. Add to your map's client script (scripts\zm\<your map>.csc), in main() after zm_usermap::main();
        luiLoad( "ui.t8_tonemap.t8_tonemap" );
  4. Link the map. The DLL is loaded from usermaps\<your map>\zone, so it goes out with the map's zone folder.

CHECKING IT WORKS
  The DLL writes t8_tonemap.log next to itself (usermaps\<your map>\zone\t8_tonemap.log): how many of BO3's apply_lut
  shaders it found, the D3D shader each one belongs to, the PSSetShader hook, "replacement shader(s) ready" and
  "first swap" once BO3 draws with it. It looks for the shaders by their code (no fixed addresses); if it finds none, it
  logs that and changes nothing. If the Lua can't load it, the game shows a "t8_tonemap:" error.

LIMITS
  - Usermaps only for now (it looks for the DLL in usermaps\<map>\zone, not in a mod).
  - BO3's bloom texture is BO3's own (BO4's bloom chain isn't ported); only its place in the pass is BO4's.
  - The lens distortion debug-grid variant is left as BO3's.
  - Needs Windows' d3dcompiler_47.dll (part of Windows 10/11).

SOURCE
  source\t8_tonemap.cpp, source\build.bat (Visual Studio 2022 C++; static runtime, so players need nothing installed).
  Run build.bat to rebuild t8_tonemap.dll next to it.
