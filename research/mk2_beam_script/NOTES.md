# Ray Gun Mk2 BO4 beam in BO3: parked 2026-10-28

Parked, and everything was removed from the map. The map is back to the exporter's default tracers: a Smoke laser on
`gfx_trail_laser_em`.

## What BO4 does

A BO4 tracer carries a beam:
- tracer +0xb0 points to a beam asset (pool 99);
- tracer +0xc4 is the fade time in ms (750 on the Mk2);
- tracer +0xc8 is a 6-key curve.

The Mk2's thick green line is that beam, not the tracer.

| | Base Mk2 beam (`hash_796e95c9bacf6b39`) | mk2x beam (`hash_14008bc9255fc567`) |
|---|---|---|
| Shape / width | 16-wide ribbon | 16-wide ribbon |
| Colour | green | blue |
| Material | `gfx_smk_trail_billow_em_pb_i16_no_grf` | `gfx_smk_trail_billow_em_pb_i16_no_grf` |
| Effect every 75 units | `fx8_raygun2_geotrail_zmb` | `bo4\hash_4c6db7c911290f94.efx` |

BO4-only beam data:
- width curves (+0x68: 0.65 -> 1, +0x80: 0.2 -> 1);
- colour curves;
- beamShape 9.

## What we tried (files here)

- **`_t8_zm_raygun_mk2_beam.csc`:** client-only script.
  - Own shots: watches the clip every frame.
  - Other players: `weapon_fired` on their entity (never verified).
  - Draws BeamLaunch between two client-only `tag_origin` markers, fixed in the world, and BeamKill after 0.75 s.
  - Own beam start = camera + offset (`MK2_MUZZLE_HIP` / `_ADS`), because client script can't read the viewmodel's tag_flash.
  - The player's own `tag_flash` is the hidden third-person gun, which is "nowhere near".
- **`mk2_beams.gdt`:** the two beam entries.
  - startWidth 2 / endWidth 16 is the taper that read right.
  - Base beam on `gfx_trail_laser_em`. BO4's smoke material is invisible in BO3 (soft band, mean alpha 0.26).
- **`mk2_beam_materials.gdt`:** the beam material and the base geotrail FX material.
- **`share\raw\fx\...`:** the two exported geotrail FX.

## Results in game

- **Beam drawing works:** a flat 16 is a huge sheet near the camera; the 2 -> 16 taper looked a lot closer.
- **Start point:** the start followed the player until both ends were fixed markers. A camera-offset start is approximate:
  the viewmodel uses a different FOV.
- **Fade:** BO3 can't fade a beam (BeamKill is instant).

## For later

- **Shot detection:** an xanim custom note "Self Notify" on the Mk2 fire anim reaches CSC via
  `level waittill( "notetrack", localclientnum, note )`. See `_hb21_n4l_zm_weap_black_hole_bomb.csc` and the
  `wpn_bhbomb_switch` note. Own shots only, and it carries no position.
- **Muzzle glow:** "Play Viewmodel Fx" notetracks sit on the real muzzle. They could hide the start seam.
- **Root cause:** BO3's tracer has no beam, and BO3's script has no viewmodel tag access. It may simply be an engine
  difference.

## How BO4 gets the muzzle point (found 2026-11-10, BO4 debug ELF)

- **It's the engine, not script.** BO4's Mk2-V CSC (`zm_weap_ray_gun_mk2v.csc`) only does
  `beam::function_cfb2f62a(lcn, player, "tag_flash", marker, "tag_origin", "beam8_zm_raygun2v_elec")`. The marker is a
  `tag_origin` model 4000 up.
- **`CScr_BeamLaunch` @28FF90** has a lambda @29D5A0. When the source entity is the local player and the camera isn't third
  person or demo free-move, it swaps the source to `CG_WeaponDObjHandle(lcn)`, the first-person weapon DObj. So `tag_flash`
  resolves on the viewmodel.
- **DObj numbers >= 0x700** are client DObjs. `CG_GetDObjOrientation` takes their origin and axis from the client globals
  (cg +0x2DBDB8), not from an entity.
- **`CG_BeamUpdateAll`** does the following each frame:
  - re-reads the tag (`GetTagOrientation` -> `FX_GetBoneOrientation`);
  - handles a virtual target (`IsUsingVirtualTarget`);
  - plays the beam's launch, attach, blocked and death effects, stopping them with `FX_ThroughWithEffect`.
- **The Mk2-V impact FX:** `hash_312cfcc69b1c0b9` loops forever (BO4 loop count INT_MAX), so something must stop it. That is
  presumably this beam's attach or blocked effect. Not checked: the beam isn't exported yet.
- **BO3 already does the same swap: no DLL needed** (retail dump, 2026-11-10). BO3's `CScr_BeamLaunch` is at RVA 0x293A60,
  found from the xref to its "cannot find beam" string.
  - It reads the args (lcn, entity, tag, target, target tag, beam name).
  - At 0x293B5B it calls 0x283D00(&out, lcn, entnum), an Arxan-obfuscated check. If that is true, the source becomes
    0x44D4C0(lcn) = `lea eax,[rcx+700h]`, i.e. lcn + 0x700, the client's first-person weapon DObj, as in BO4.
  - It then calls the beam launch at 0x198A20.
- **Mk2-V port, BO4's way (2026-11-10, stage 1 written, not yet linked):**
  - Scripts: `usermaps\zm_brutus\scripts\zm\weapons\zm_weap_ray_gun_mk2v.gsc/.csc`, `#using` from zm_brutus.gsc/.csc.
  - Zone: the 2 scriptparsetrees, the beams `beam8_zm_raygun2v_elec` / `_ug_elec`, and `fx,bo4/hash_26ac45625e745ea8`
    (the muzzle FX for both 1p and 3p).
  - Backup: `backup_2026-11-10_mk2v_beam`.
  - Each beam's blockedEffect + deathEffect = `hash_312cfcc69b1c0b9`, the infinite impact FX.
  - beamEffect `hash_48ee522bfc704d6e`, target `hash_5b9391c35d70815e`.
  - originEffect: `hash_26ac45625e745ea8` (base) / `hash_39fbf4ea1af51945` (upgraded).
  - Stage 2 is not ported: stun counter, upgraded lightning-chain arcs, death FX (`hash_4b0f5fb2f910fe94`), and the CSC stun
    zap / eye / explode FX (`zm_weapons/fx8_aat_elec_*`, arc `hash_137c5ba31b8e6395`).
  - **Answered 2026-11-10: the Mk2-V is a BO4 SCRIPT weapon.**
    - Tunables +0x5C0 `type` = 9. Wolff's bo4 profile names it "script"; the debug ELF's enum stops at riotshield = 8.
    - The engine fires no bullet for it, so there's no damage, impact event or impact FX. The script beam does all of it.
    - Its impact FX loop forever: every looping count and the header's looping life are INT_MAX.
    - The exporter's WeapTypes stopped at 8, so 9 became "bullet".
    - Dead ends checked on the way:
      - `Bullet_ImpactEffect`'s skip is BulletTraceResults.ignoreHitEnt.
      - The FireWeapon / CG_FireWeapon `bIsSupplyDropWeapon` check is mapped and is 0 here.
      - `doNotReflectImpactFX` only affects reflections.
      - `CG_GetNormalImpactFxTable` is a cosmetic weapon-FX override.
    - BO3 has no script weapon type (the type comes from the GDF). How to port it is the user's call.
- **So `beamlaunch(lcn, player, "tag_flash", ...)` should start on the viewmodel muzzle.** The earlier "player tag_flash =
  hidden 3p gun" finding came from other tag reads (gettagorigin / markers), not from beamlaunch on the player. Not yet
  tested in game.
