# BO4 melee inputs: what the engine code says (2026-11-08)

Source: BO4 PS4 debug ELF (`Desktop\bo4 elf\cod_Debug.elf`, elfscan dis). NOTE: the debug build is OLDER than retail. Retail
weapons use inventory types 0-8, the debug enum only 0-7. Retail data: 6 = specialist weapons + abilities (all `hero_*`,
`gadget_*`, `ability_*`, scepter), 7 = heavy / ultimates (`minigun_zm`, `null_offhand_ultimate_mp`, `hero_pineapple_grenade_mp`,
`hero_minigun_t8_lv2/3_grenade_zm`, `shotgun_trenchgun_t8_upgraded_grenade_zm`), 8 = new in retail (only `zhield_spectral_dw(_upgraded)_zm`).
Debug enum: 6 ABILITY, 7 HEAVY.

## The heavy-melee input (dedicated button bits 0x48 / 0x46, each behind a dvar)
`BG_WasMeleeButtonPressed` -> `BG_PlayerGadget_IsHeavyMeleeWeaponUsable(ps)`:
- `BG_IsHeavyMeleeWeapon(ps weapon @ps+0x2D8)` = `BG_IsHeavyWeapon` (WeaponDef+0x1EC inventoryType == 7 HEAVY) AND
  WeaponDef+0x1368 `meleeLungeRange` > 0
- and the gadget can activate or is active (`BG_GadgetPower_CanActivateGadget` / `BG_GadgetPlayer_IsGadgetActive`)
- and, when ps+0x20 & 0x40, WeaponDef+0x3E3 bit 0
**No retail weapon meets it:** the inventory 7 weapons all have meleeLungeRange 0, and the scepter is inventory 6 with lunge 0.
So it is NOT what drives the scepter.

## The rest of BG_WasMeleeButtonPressed (in order; any true = melee pressed, "fresh" = down now, not last frame)
1. heavy-melee path above
2. `IsQASMeleeEither(ps)` (ps+0x6C / +0x88 state 3/4/5: already in a melee)
3. fresh button bit 2 (the melee button)
4. dual wield (`BG_IsDualWield`) and fresh bit 0x18
5. melee weapon `activatesSlamAsPowerMeleeLeft` (+0xF40) and fresh left-hand fire button
6. melee weapon `meleePowerTimeLeft` (+0xC38) != 0 and fresh left-hand fire button, unless ps+0x10 bit 60
   (set / cleared by script `AllowMeleePowerLeft`)
7. melee weapon == current weapon: `meleeWithLeftHand` (+0x137E) and fresh right-hand fire; or fireType == 11 MELEE and fresh
   button (bit at [rbp-0A0h]) / bit 0

## PM_WeaponGetFireButton(hand, weapon)
- dvar && (ball, or (weapType GRENADE/MINE and hasDetonator +0x12E5)) -> 0x18
- ball -> its throw button; two-hand sword with alternate special left attack -> its own button
- dual wield, inventory DWLEFTHAND (5) or meleeWithLeftHand -> PM_WeaponGetDualWieldFireButtonForControllerType (ADS for left)
- else 0 (attack) for BOTH hands. So for the scepter the "left-hand fire" is the right trigger too.

## BO4 scepter script (bo4-source zm_weap_scepter.gsc)
- `weapon_melee_power` -> beam (held while attackbuttonpressed && !fragbuttonpressed)
- `weapon_melee_power_left` -> strike (all levels)
- `weapon_melee` -> lv3 plant (deploy); lv1/2 strike
- no AllowMeleePowerLeft / ADS / button calls

## RETAIL (BlackOps4_dump.exe, 2026-11-08) - offsets are the exporter's tunables block (i.T)
Found by field reads (pescan xrefs / new `cmps` mode). Weapon flag hits from scratchpad flagprobe.cs (Wolff data).
- **Per-hand melee check `41EDAE0`** (hand in r8d: 0 right, 1 left). Fire button per hand from `41F77D0`.
  - Right hand: if flag **+0x115D** -> melee when cmd button bit 82 (dword +0x44 mask 0x2000) is down; otherwise when bit 2
    (the melee button) is down. Then the hand's fire button fresh-pressed (weapon state 3/4/5 rules), then the left fire
    button held + flag +0x11BD -> melee.
  - Left hand: (dual wield (`4223000`) or `activatesSlamAsPowerMelee` +0x10B3 or `meleePowerTimeLeft` +0xF28 != 0) and not
    flag +0x11BE -> melee while the left fire button is down. (= the left power melee, `weapon_melee_power_left`)
- **Fire button `41F77D0`** (retail PM_WeaponGetFireButton): ball / (weapType 1 or 6 + flag +0x119D) -> 0x18 behind a dvar;
  two-hand-sword-alt (`4223C90`), dual wield (`4223000`), inventory 5, flag **+0x11BD** or flag **+0x11BE** -> dual-wield
  buttons: left = 0x18, right = 0 when controller type == 0 or flag +0x10FE, else swapped; anything else -> 0 (attack) both hands.
- Debug's `meleeWithLeftHand` (+0x137E) is the only flag in debug's fire-button check. Retail checks +0x11BD and +0x11BE instead,
  so **+0x11BD is probably the real `meleeWithLeftHand`**. The exporter maps meleeWithLeftHand to +0x116B (set only on
  bare_hands_mp; retail uses +0x116B for a 3-hit melee combo cycle) -> likely WRONG. bare_hands_mp has both.
- Flags on `hero_scepter_lv1_zm`: +0x10FE 1, +0x115A 1 (useAsMeleePowerLoop), **+0x115D 1**, **+0x11BD 1**, +0x11EA 1; +0x116B 0, +0x11BE 0,
  slam flags +0x10B0..+0x10B3 0.
  - +0x11BD on 44 weapons (specialists, bare_hands_mp); +0x115D on 53 (specialists); +0x11BE on 11 (lv1 katana / hammer /
    spikes, sig_blade, ballistic knife dw); +0x10FE on 57; +0x11EA on 67; +0x1214 only sig_blade_mp; +0x116B only bare_hands_mp.
- Other retail-only check (`41F6E2E`, `4205145`, `4206601`): inventory 6 (specialist) && weapClass 11 MELEE -> the weapon
  does its own melee (like a primary), not the offhand knife. Relevant to the disallowUseAsOffhandMelee reminder.
- Button table: {"+attack","-attack"}, {"+melee",..}, {"+frag"}, {"+smoke"}, {"+breath_sprint"}, ... +speed_throw, +toggleads_throw.
  Bit numbers aren't in the table (set by the IN_ handlers). Bit 2 = melee (debug and retail agree); 0x18 = the dual-wield
  left trigger; bit 82 = unknown (debug's dedicated heavy-melee bits were 0x46 / 0x48).

**What retail data + code give the scepter (pending bit 82):** RT = right-hand fire = beam (power loop); LT = left-hand
fire (+0x11BD) -> left power melee = strike (`weapon_melee_power_left`); plain melee (`weapon_melee`, lv3 plant) on button
bit 82, not the melee button (+0x115D).

## IN-GAME BO4 (user tested the Scepter of Ra, 2026-11-08) - ground truth
- Right trigger (fire) = beam (`weapon_melee_power`, right-hand power loop)
- Left trigger (ADS) = melee / strike (left power melee `weapon_melee_power_left`: +0x11BD puts the left hand on ADS, `meleePowerTimeLeft` != 0)
- Both triggers = deploy (plain melee `weapon_melee` = lv3 plant: +0x115D moves it to button bit 82 = the LT+RT combo)
- Melee button = melee (strike)
So bit 0x18 = LT (as assumed) and bit 82 = both triggers.

**What BO3 already does with BO4's real values** (earlier debug-printed notifies with meleeWithLeftHand 1, no swap):
hold fire -> `weapon_melee_power` (beam) OK; ADS -> `weapon_melee_power_left` (strike) OK; melee button -> `weapon_melee`
(lv3 plant) WRONG, should be the strike; both triggers -> nothing, should be the plant. So the DLL only has to change, for
+0x115D weapons: the melee button -> the left power melee, and LT+RT -> the plain melee.

## BO3 DLL (t8_melee_dll) - confirmed working in game by the user, 2026-11-09
Weapons with `ignoresPowerArmor` ticked: melee button -> left trigger bit (strike), both triggers within 100 ms -> melee bit
(deploy), right / left trigger as BO3 already does them. Detour on retail BO3's CL_FinishMove; details in t8_melee.cpp.

## Spectral Shield controls (2026-11-09, retail BO4 + Wolff data)
- **BO4 flag `bAltWeaponOnADS`** = retail tunables **+0x10D6** (debug +0x10E9, right after bAltWeaponAdsOnly / bAltWeaponDisableSwitching =
  retail +0x10D4 / +0x10D5, whose lookups sit next to its own, `4222AD0` / `4222B70` / `4222C10`). Set on 13 weapons: zhield_spectral dw / lh / turret
  (+ upgraded), sig_buckler lh / dw / turret, sig_blade(+projectile), sig_lmg(+alt). Other readers: `4200FE0`, `420D7A7`, `421C8E8`.
- **BO3 has no such field** (not in the awi files, BO3 struct dump or retail exe strings). BO3's `altWeaponAdsOnly` means something else:
  the alt switch is only allowed while aiming. BO3 does have `CG_AdsAltWeaponDown` / `ToggleWeaponAltMode` (client side).
- Key (dw): inventory 8 (retail-only, 2 weapons), offhand class 4 Gear, slot 2 Tactical, flags 0x10FE 1, 0x115D 0, 0x11BD 0. Inventory 8 is read by 4 functions next
  to offhand class / slot (equipment slot handling, not ADS). Exporter writes it as `primary`. Door (lh): inventory 5, class ITEM, fire MELEE, type RIOTSHIELD.
  Turret: inventory 3 altmode, class MELEE, fire MELEE, type RIOTSHIELD.
- Flags ruled out as the ADS switch: +0x117B (server, 3060370), +0x117D (deep water), +0x1178 (weapon switch permission), +0x1156 (first-person render),
  +0x11E5 (riot shield weapon does bullet hits).
- Hand / button swap: retail BO3 PM_WeaponGetFireButton (RVA 0x2660FF0) gives dual-wield / DWLEFTHAND / meleeWithLeftHand weapons left = 0x18, right = 0 when pmove +0x54
  (usercmd +0x4C lastInput) is 0, and the reverse when it isn't. BO4's matching function also keeps the normal layout when flag +0x10FE is set (on the shield key, not the door).
  What a non-zero lastInput means (mouse? flipped triggers?) isn't proven. The 2015 BO3 debug build has no swap.
- First in-game test of the ADS swap (2026-11-09): log picked weapon 212 dw -> 213 turret, drop 700 ms, but no swap: ADS fired the key, fire did nothing, melee worked.
- Second test (2026-11-09): clearing usercmd +0x4C on the key made fire fire the key (worked). HasWeapon( w.altWeapon ) = 0 after GiveWeapon( key ), which would explain the refused swap
  (PM_Weapon_CheckForChangeWeapon needs BG_IsWeaponValid -> BG_PlayerHasWeapon), although the 2015 debug G_GivePlayerWeapon does hold the alt weapon. Next test: give the turret explicitly.
- Third test (2026-11-09): with the turret given explicitly the ADS swap works (deploy, then an extra pull-out, fixed in the exporter). Door still doesn't move when the key fires although
  vm_spectral_shield_fire moves tag_weapon_le 21.9 in with tag_weapon_left (so not the anim file). Experiment in the DLL: fire both hands together on the key (door's fireAnimLeft = the same anim). Unproven.
- Fourth test (2026-11-09): one deploy anim, correct (user). Firing both hands did NOT make the door move; experiment removed. Unknown whether the left hand actually fired (door is type riotshield).
  Door setup matches the working Saug left gun (viewmodelTag tag_weapon_left, idleAnimLeft / fireAnimLeft set); only playerAnimType differs on the left-hand entry.
  Key "suddenly changes" at the swap: not physics in the data (no physicsPreset / physicsConstraints on key_view or spectral_door_view; tag_key_ring is keyed); end of turret_pullout_alt vs turret_idle
  agrees on tag_key_ring and tag_gun_trigger to 0.02 in and matching axes. Still open: mesh differences between the two models, or when BO3 swaps the model.
- Fifth report (2026-11-09): the door moves with the arm on pull-out, only not on key fire. BO3 starts raises on both hands (PM_StartWeaponAnimBothHands) but fire per hand. Both-hands experiment retried with the door's clip topped up by the test script (HUD showed 0).
  If it works, the proper version would be starting the fire anim on both hands in PM rather than really firing the door.
  Key ring pop (user: visible two frames apart at the deploy): rest pose of tag_key_ring is the same in key_view and spectral_door_view (same offset from tag_weapon / tag_gun, same rotation). Joint data agrees at the handover, so suspect the meshes / skinning. Unsolved, low priority.
- Sixth report (2026-11-09): both arms and the key shake on key fire and always have; only the door doesn't. Ammo / both-hands experiment removed (user: not needed).
  Working theory, NOT proven in the engine: left arm joints take the right hand's fire anim, but the left gun's joints follow only the left hand's anim, which only changes on raises (both hands) and left-hand actions.
  The Saug can't show this: its right-hand fire anims don't move its left side. Proposed fix: DLL hook on PM_StartWeaponAnim to mirror the key's fire to the left hand (BO3 has PM_StartWeaponAnimBothHands); key `fireDelayAnim` has no left-hand slot on the door.
  Relevant BO3 debug functions: CG_UpdateViewWeaponAnim, WeaponShouldPlayAnim, WeaponRunXModelAnims, BG_MapWeaponAnimStateToAnimIndex.
- Key ring pop explained (2026-11-09): BO4's key_view has every vertex rigid on bone 0 (raw XSurface vertLists: [0,2889] and [0,8]), so its ring can't move; tag_key_ring is keyed but drives nothing. The turret's model has the ring on tag_key_ring (931 verts) and the key on tag_gun (1052), posed by the anim. At the swap the ring goes from its fixed spot to the animated pose, about 94 degrees apart in the key's frame. No physics data on either model. BO4's own data, not an export error. User confirmed the same pop happens in BO4 (2026-11-09): correct, closed.
- CONFIRMED in game (user, 2026-11-09): key continuousFire with in = fire_hold 0.33, loop = fire 10 s (APE's max), out = fire 0.667, fireDelay 0, fireDelayAnim empty, fireTime 0.083 gives BO4's hold on BO4's two anims. An empty loop slot fell back to idle. The door also moves with the arm correctly in this setup (user), so the left-hand anim hook isn't needed. Hand-edited in BO3's GDT only; the exporter doesn't write this yet.
- BO4 key fire (user, 2026-11-09): pulls the shield left, right hand out, HOLDS while the trigger is held, returns on release. So fire_hold = in, fire = out. BO3 test with fireTime 0.7: points, snaps back, repeats.
  Test installed by hand on BO3's copies only (not in the exporter): key continuousFire 1, contFireIn = fire_hold 0.33, contFireLoop = new vm_spectral_shield_fire_loop (last frame of fire_hold, 2 frames), contFireOut = fire 0.667, fireDelay 0, fireDelayAnim empty, fireTime 0.083. No stock BO3 weapon in the weapon_assets GDTs uses continuousFire. Backup: backup_2026-11-09_shield_contfire. User: no new anims (BO4 only has these two), so the made-up loop anim was removed (moved to that backup) and contFireLoopAnim left empty for the next test. Door still needs its left-hand anim.
- SUPERSEDED (see the BO4 screenshot note below): the next lines' "left arm shouldn't move / freeze it" conclusion was wrong. A BO4 screenshot of the key firing shows the door pushed out to the left edge of the screen, as vm_spectral_shield_fire_hold / fire key it (tag_weapon_left y +20 in), with the key held forward. So the door SHOULD follow the arm; the PM_StartWeaponAnim-style "start it on the left hand too" idea is back on. Freezing the left arm is rejected.
- Earlier report (2026-11-09, user checked a video of BO4): when the key fires only the RIGHT arm moves; the left arm and door stay still. The door was right, the left arm is wrong. The PM_StartWeaponAnim hook idea is dropped.
  vm_spectral_shield_fire / fire_hold key the left hand ~20 in away from idle (j_wrist_le y 0.37 -> 18.93), so BO4 must not apply the left side of these anims when the key fires, and BO3 does apply it to the arm (not the door).
  Saug's right-hand fire anims keep the left side still (0.001 in). Proposed: write the left arm of the key's fire anims held at the idle pose. Untested.
- BO3 dual wield always fires the left hand on ADS and can't ADS (PM_WeaponGetFireButton / PM_UpdateAimDownSightFlag), so the DLL has to take the ADS bit away
  from the dual-wield key and trigger the alt switch itself. Beam, spectral vision, blast = BO4 script (zm_weap_spectral_shield), not DLL.

## Open
- In the debug code nothing gives the scepter an LT+RT input; the melee button -> `weapon_melee` = lv3 plant. Retail may
  differ (newer build). Next: confirm in the retail BO4 dump (BlackOps4_dump.exe) or from real BO4 footage.
