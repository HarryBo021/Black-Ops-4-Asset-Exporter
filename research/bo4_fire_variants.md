# BO4 anim variants (Reaper Scythe L/R barrels) - 2026-11-24

## BO4 (retail only - the debug ELF predates variant slots)
- Weapon header +0x1370 = variant count, +0x1374 = mode (which anims use variants).
- Retail BlackOps4_dump 0x42241F0 = BG_MapWeaponAnimStateToAnimIndex (base slot: fire 0x87/135, ADS fire 0xFE/254,
  swim fire 0x116/278, swim ADS fire 0x11A/282). Its only caller 0x4224020 adds `playerState +0x101C % count`:
  - slots 135, 254, 278, 282 (fire group): mode 2, 3 or 4
  - slots 128, 142, 146, 154, 160, 167, 203, 208 (idle, hold fire, hold loop, melee, power melee, power melee left, raise, drop): mode 1, 2 or 4
  - needs count > 1; variant slots follow the base slot (135 -> 136...)
- ps +0x101C: 0x4204F60 / 0x42053D4 add one per shot, mod min(count, 4); reset to 0 in other cases.
- Survey (656 weapons): 0/0 = 519; sig_lmg(_alt)_mp 2/3; eq_tripwire(_anims)_mp 2/2; hero_hammer 2/1; melee_bowie_bloody 2/1;
  bare_hands* 3/1; ballistic knife dw 3/1; smg_fastburst 3/0 (filled but mode 0 = unused).

## BO3 (retail BlackOps3_dump)
- BG_MapWeaponAnimStateToAnimIndex at RVA 0x267B390 (prologue 48 89 5C 24 08 48 89 74 24 10 57 48 83 EC 20, then
  48 8B D9 41 83 F9 01 0F 85 .. 83 C2 FE 83 FA 78). Hand 1 branch: attack -> 0xA1 (fireAnimLeft) / swimming 0xA6.
- Slots from the field table (offset - 0x840) / 8: fire 4, lastShot 10, adsFire 0x68, adsLastShot 0x6A, swimCombatFire 0x85,
  swimCombatAdsFire 0x86, fireAnimLeft 0xA1, swimCombatFireLeft 0xA6, lastShotAnimLeft 0xA7.
- Idle case calls BG_GetAmmoInClip(ps, weapon) at 0x266D5E0 (pattern 49 8B D0 48 8B CB E8 .. F7 D8 1B C0 83 C0 02).
- CG StartWeaponAnim (debug) loops all slots 1..0xA4 on the one viewmodel tree: chosen slot weight 1, others 0 (dual wield
  keeps the other hand's) - so a left-hand slot plays fine on a non-dual-wield weapon.

## Port (exporter + t8_melee DLL)
- Exporter FireVariants: count 2, mode 2/3/4, not dual wield -> fireAnimLeft = slot 136, swimCombatFireLeft = slot 279;
  "ads" / "swimads" only when BO4's ADS variant (255 / 283) is the same anim. t8_weapons.txt [fire_variants] "<name> <opts>".
- DLL MapAnimHook: right hand, listed weapon, slot fire/ads/swim/swimads -> left slot when (ammoInClip + 1) is odd
  (clip parity stands in for ps +0x101C; full clip's first shot = first variant).
- Mode 1 weapons (idle / melee / raise variants) and counts 3+ have no BO3 slots - not ported.

## 2026-11-25 in-game findings
- Hook alternates slot 4 / 0xA1 correctly (log), but szXAnims[0xA1] was EMPTY in game: BO3's linker drops left-hand anims on a non-dual-wield weapon (fast file linked after the GDT had fireAnimLeft).
- Fix (weapon_tech's method, Blakintosh, MIT): the DLL writes the xanim names into variant +0x48 szXAnims[0xA1]/[0xA6] from the first frames (InstallVariantAnims, FinishMove hook), before the weapon is raised; the client's tree build (CG_CreateWeaponViewModelXAnim -> CG_GetWeaponAnimName, left range reads a left list first, then the weapon's own) then loads it. Needs zone lines xanim,<name>. t8_weapons.txt: 'name fire:<xanim> [ads] swim:<xanim> [swimads]'. GDT left keys stay empty.
- User: the barrel anim plays very fast - possibly BO3 scaling fire anims to fireTime; check vs BO4 next.
- Left anim plays after the runtime-name fix (user 2026-11-25). Overlap: BO4 keeps the first barrel's anim playing as the second fires; BO3 retail StartWeaponAnim (0x45A170, Arxan-wrapped body, real loop at 0x45BA26: slots 1..0xAC, chosen slot goal 1, others goal 0 via XAnimSetGoalWeight 0x22CC500) cut it off. DLL StartWeaponAnimHook restores the previous fire slot to weight 1 (no restart). Fire anims play at native rate in both games (anim time tables: BO4 debug 0x3073D30 {off,getter} = -1 for fire; BO3 debug 0x30D23E0 {defOff,variantOff,getter} = -1).
- Muzzle flash: BO4 debug BG_GetWeaponFireBarrelInfo: Dual = both barrels, Dual Alternate = (shot+1)%2. Scythe is Dual in data; user sees the flash on one barrel in BO3. Retail BO4 flash choice not found yet - next stage.

## 2026-11-25 retail BO4 StartWeaponAnim + flash
- Retail BO4 StartWeaponAnim 0x1171680 (Arxan-wrapped; real loop 0x11737B0, slots 0x80..0x147): new slot goal 1, every other slot goal 0 over the transition time (dual wield keeps the other hand's). Transition = per-weapon per-slot float array at weapon header +0x11D4 + (slot-0x80)*4 (table 0x4ECF760 {defOff, getter, arg}, caller 0x1188158). Scythe fire 0x87 / variant 0x88 = 0 -> BO4 cuts the previous barrel instantly too. NO overlap in BO4; the overlap hooks are off (StartWeaponAnim hook also hung loading - Arxan). Survey of +0x11EC (fire slot blend): 0=519, 0.01=5, 0.02=1, 0.1=13, 0.2=7 (not exported yet - BO3 key?).
- BO4 debug flash: CG_AddPlayerWeaponFx -> CG_GetWeaponBarrelFlashTag(def, n) -> BG_GetWeaponBarrelFlashTag: (firstBarrel + max(n-1,0)) % barrelCount -> scr_const +0x304/+0x30C/+0x310/+0x314 (tag_flash..4). n = ps +0x60 (viewmodel) / centity +0x638. Dual Barrel = alternates by that shot counter. BO3 instead: BG_GetWeaponFlashTagname(event) - right-hand fire events always tag_flash (BarrelInfo only used by vehicles). Scythe viewmodel: tag_flash = LEFT barrel, tag_flash2 = RIGHT. Retail BO4 flash/tracer code not located yet.

## 2026-11-25 flash + tracer port (DLL, untested)
- Retail BO3: scr_const ids filled at startup (lea "name" / mov [prev],eax / call SL / lea next / mov [this],eax): tag_flash 0xA6AA404, tag_flash_le 0xA6AA408, tag_flash2 0xA6AA40C, tag_flash3 0xA6AA410, tag_flash4 0xA6AA414 (DLL finds them from the code). Event->tag switch near 0x2679E00.
- WeaponFlash 0x129C170 (lc, handle, ps, Weapon, isView, tag, team) is ARXAN-wrapped -> hook its effect call 0x7F8B60 (lc, FxEffectDef*, handle, tag, 4 stack args; clean) only for WeaponDef +0x2E0 (view flash) / +0x2E8 (world flash). CG_AddPlayerWeaponFx retail ~0x1176C8A passes tag_flash.
- Tracer: CG_SimulateBulletFire(lc, cent, TAG, ps, weapon, ...) -> CG_PrepFireParams uses the tag for the bullet/tracer start (CG_GetBoneIndex). Swapped in the existing hook.
- Rule: variant 0 (R anim) -> tag_flash2 (Scythe right barrel), variant 1 -> tag_flash (left). Overlap code removed (BO4 doesn't overlap).
