t8_melee.dll - BO4 weapon controls for BO3 (Black Ops 4 Asset Exporter)
=======================================================================

Some BO4 weapons use controls or behaviour BO3's engine can't do from a weapon file. This small DLL adds them while your
map runs. It changes nothing else: it rewrites the buttons / held weapon of the player's input each frame and skips the
engine bullet of script weapons, and only for the weapons t8_weapons.txt (next to the DLL) names. The exporter writes
that list from BO4's own data.

THE WEAPON LIST (t8_weapons.txt)
  One BO3 weapon name per line, under the BO4 behaviour it gets; '#' starts a comment. Each export updates the lines of
  the weapons it exported and keeps the rest; add or remove names by hand to opt any weapon in or out.
        [bo4_melee_layout]    hero_scepter_lv1_zm ...
        [script_weapon]       ray_gun_mk2v_zm ...
        [fire_variants]       sig_lmg_mp fire:vm_reaper_lmg_fire_l swim:vm_reaper_lmg_fire_l
  The DLL reads it once when it loads (restart the game after editing it).

WHAT IT DOES
  1. BO4 specialist melee layout - weapons under [bo4_melee_layout] (the exporter lists them from BO4's own data, e.g.
     the Scepter of Ra):
        right trigger      = power loop (beam)          - BO3 does this itself with BO4's weapon values
        left trigger       = left power melee (strike)  - BO3 does this itself
        melee button       = the left power melee too   - added by the DLL
        both triggers      = plain melee (deploy)       - added by the DLL
     List any other weapon (e.g. a glaive) to give it the same layout. (Before 2026-11-10 the switch was the weapon's
     "Ignores Power Armor" box; that key is BO4's own value again.)
  2. BO4 script weapons - weapons under [script_weapon] (BO4 weapType "script", e.g. the Ray Gun Mk2-V): BO4's engine
     fires no bullet for them, their script does everything. The DLL skips BO3's bullet for them: no bullet damage,
     no bullet impact effects / marks, no tracer - on the server (what other players see) and on the shooter's own
     client. Firing still uses ammo and still sends "weapon_fired", so the weapon's script runs as normal.
  3. BO4's "hold ADS = alt weapon" (the Spectral Shield: hold ADS to plug the key into the shield, release to take it
     back - you can still move). Used by a dual-wield weapon whose alt weapon has "Alt Weapon Disable Switching" ticked;
     no other key needed. While ADS is held the player holds the alt weapon; on release they go back.
  4. BO4 fire anim variants - weapons under [fire_variants] (e.g. the Reaper Scythe, sig_lmg: right barrel, left barrel,
     right, left...). BO4 has extra anim slots for them; BO3 doesn't, so the DLL puts the second variant in the weapon's
     unused left-hand fire / swim fire slot when the map loads (BO3's linker drops left-hand anims from a weapon that
     isn't dual wield, so it can't come from the GDT) and plays it on every other shot. After the name:
     fire:<xanim> (hip fire), swim:<xanim> (swim fire), plus "ads" / "swimads" when ADS fire alternates too.
     Each of those xanims needs a line in the map's zone:  xanim,vm_reaper_lmg_fire_l
     Every other shot = by the clip's ammo count, so a full clip starts on the first variant. (Writing anim names into the
     weapon's anim list is how Blakintosh's weapon_tech, MIT, adds its anims.)

INSTALL (usermap)
  1. Copy into usermaps\<your map>\ (the folders match the map's own):
        zone\t8_melee.dll
        zone\t8_weapons.txt   (from the export folder's t8_melee\zone\, written when you export weapons)
        ui\t8_melee\t8_melee.lua
  2. Add to zone_source\<your map>.zone:
        rawfile,ui/t8_melee/t8_melee.lua
  3. Add to your map's client script (scripts\zm\<your map>.csc), in main() after zm_usermap::main();
        luiLoad( "ui.t8_melee.t8_melee" );
  4. Link the map. The DLL is loaded from usermaps\<your map>\zone, so it goes out with the map's zone folder.

CHECKING IT WORKS
  The DLL writes t8_melee.log next to itself (usermaps\<your map>\zone\t8_melee.log): "hooked CL_FinishMove ..." when
  it loads, how many weapons each t8_weapons.txt section lists, then a line the first time each listed weapon is held. If the game's code isn't what it expects
  (a different game build), it logs that and changes nothing. If the Lua can't load it, the game shows a "t8_melee:" error.

LIMITS
  - Usermaps only for now (it looks for the DLL in usermaps\<map>\zone, not in a mod).
  - Made for the Steam BO3 build (the hook is found by searching the game's code, not a fixed address).

SOURCE
  source\t8_melee.cpp, source\build.bat (Visual Studio 2022 C++; static runtime, so players need nothing installed).
  Run build.bat to rebuild t8_melee.dll next to it.
