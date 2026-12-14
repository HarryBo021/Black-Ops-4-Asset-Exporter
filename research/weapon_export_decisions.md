# Weapon export decisions

What a weapon export (Weapons tab, Settings… › Its models / Its animations) does with each asset, and why. Each entry has the
date it was decided and what was rejected, so a decision can be revisited. Code: `Core\Bo4WeaponBorrows.cs` (who owns
what), `MainWindow.xaml.cs` `Export` (what is written where), `Core\Bo4FxPort.cs` `ClaimFromPerTypeGdts` (moving).

## 1. Naming

- **Weapon entries keep their BO4 name, suffix and all** (user's call, 2026-10-31): `smg_capacity_t8_zm`,
  `smg_capacity_t8_upgraded_zm`, and `_mp` stays `_mp`. The weapon's file is named the same. Derived-entry matching compares
  names without the suffix, so an `_upgraded_zm` still derives from its base (same suffix preferred).
  - History: before 2026-10-30, every entry was forced to `_zm` (`_mp` -> `_zm`). On 2026-10-30 it was "no suffix anywhere"
    (`smg_capacity_t8`); the user then corrected that to apply to folders only, not to weapon files.
  - Weapon *references* (`altWeapon`, `dualWieldWeapon`, `splitWeapon`, AU `altWeapon`) stay **without** the suffix
    (`Bo3WeaponRef`): the engine appends the mode suffix itself when it resolves them (user, 2026-10-31). Don't add it.
  - **Except names BO3 already uses** (user, 2026-11-03): BO4's `ray_gun_zm` / `ray_gun_upgraded_zm` share BO3's own
    weapon (and ammo / clip) names, so they become `ray_gun_t8_zm` / `ray_gun_t8_upgraded_zm`. That covers the file, the
    entry, the derived-from parent, `parentWeaponName`, `ammoName` / `clipName` and references from other weapons
    (`Bo3NameClashes` in `Bo3WeaponRef`). It's a list of one for now; add stems there.
- **Folders / the animated model have no mode suffix** (2026-10-30).
- **The folder is always the gun's name** (user, 2026-11-02): the gun's view model name minus `_view` / `_world`, as the
  other model folders (`wpn_t8_smg_capacity_view` -> `black_ops_4\wpn_t8_smg_capacity\`, anims in
  `xanim_export\black_ops_4\wpn_t8_smg_capacity\`, `wpn_t8_smg_capacity_animated_model`); the weapon name only when the gun
  model is hashed. The GDT box no longer names the folder.
  - History: 2026-10-31 to 11-02 the GDT box, when set, named the folder and animated model instead.
- **The gun's GDT** (user, 2026-11-02): what the gun owns - its weapon files, own models, anims + animated model, camo
  tables, and what those pull in that isn't shared (materials, images, AUs, xcams...) - goes to one GDT: the GDT box when
  set, else `<gun folder>.gdt` (`wpn_t8_smg_capacity.gdt`). Before, an empty box sent these to the per-type GDTs. The gun's
  GDT counts as a GDT box GDT (claims its assets from the per-type GDTs, prune keeps it). Unchanged: shared assets
  (per-type / their model's GDT), effect materials (`t8_gfx.gdt`), tracers / tables / rumbles (their `t8_` GDTs).
- **Dual-wield rigs: right gun only** (2026-11-03). I tried adding the partner's left gun to the rig, and the right gun
  vanished in game. REVERTED: the user's working Ray Gun Mk2 converts all its dual-wield anims (`_l` and `_r`) against
  the gun's one animated model, with the right gun only and no `_le` joints. The union of every weapon's rig for the same
  animated model stays.
- **Left-hand ammo comes from the data only** (user: "dont guess, you should be getting all this from data"). Copying the
  right-hand partner's clip flag was REVERTED. BO4 sets it per weapon: the Saug's left hand has flag 0 and 3 / 6, the
  Mk2's left hand flag 1 and 0 / 0. BO3's own left-hand weapons (`pistol_standard_lh_mp` 8 / 16, `special_crossbowlh_zm`
  6 / 6) have their own rounds and flag 0.
  - **Then, from the user's in-game check** (BO4 starts the Saug's left gun on a full 36): a `dwlefthand` weapon whose start
    is below one clip has its counts read as clips (flag set). Its raw 3 / 6 with flag 0 can't be rounds. Others are left
    as BO4 has them.
  - **One stock for both hands** (user): a `dwlefthand` weapon's `ammoName` is its right-hand partner's (W+0x740), as
    BO3's `special_crossbowlh_zm` uses `special_crossbow`. `clipName` stays its own, so each gun keeps its own clip.
- **Auto joints climbing to an undriven rig joint** (2026-11-03): the "write the joints above a driven one" step only
  writes the chain if it reaches a joint the anim also writes, or the root. The Saug's left reload drives
  `tag_ik_loc_le`, which the right gun also has. Climbing to the right gun's `tag_weapon` (stopping at the undriven
  `tag_weapon_right`) wrote it frozen at rest, so the right gun vanished during the left reload. BO4's anim drives no
  right-side joint.
- **Left-hand hide tags** (2026-11-03, from the data): a hide tag that isn't a joint of the gun model, when `<tag>_le` is,
  is written as `<tag>_le`. The Saug's left-hand weapon lists `tag_rail_optic` / `tag_sights_off`; its gun only has the
  `_le` joints. It also leaves out `tag_clan_tag`, which that gun hasn't got, so the list was made for the left gun and
  BO4 resolves the names. BO3 needs the joint itself.
- **Upgraded left-hand weapons derive from the plain left-hand one** (2026-11-03). `smg_handling_t8_upgraded_lh_zm`'s BO4
  base is the plain Saug, but left-hand weapons are `dualwieldweapon` and the Saug is `bulletweapon`, and a derived entry
  must share its parent's GDF. So when the base's GDF differs, the parent is the same name without `_upgraded`
  (`smg_handling_t8_lh_zm`), if that's in the export with the same GDF.
- **Dual-wield / left-hand guns share the base gun's folder and GDT** (user, 2026-11-03). The folder name drops a
  trailing `_dw` / `_lh` (`wpn_t8_smg_handling_dw` → `wpn_t8_smg_handling`). Each gun model keeps its own animated
  model in that folder (`wpn_t8_smg_handling_dw_animated_model` beside `wpn_t8_smg_handling_animated_model`), so neither
  overwrites the other. For the borrow check, a `_dw` / `_lh` gun model is the same gun as its base.
- **A derived weapon on its own gun model shares its base's folder and GDT** (user, 2026-11-03). `ray_gun_upgraded_zm`
  uses `wpn_t8_zm_raygun_upg_view`, so it got `wpn_t8_zm_raygun_upg.gdt`. Now, when a weapon's BO4 base (W+0x70, mode
  suffix dropped) is a weapon in the same export on another gun, that gun's folder and GDT become the base gun's
  (`wpn_t8_zm_raygun`), following chains. Each gun model still keeps its own animated model in the folder.
  Base guns write their anims first, so anims both share (`vm_raygun_*`) are converted against the base's animated
  model with the base gun in the preview, not the upgraded one.
- **Weapons with the same base weapon are one family** (user, 2026-11-04: "all 3 levels should combine to one gdt").
  The specialist levels (`hero_scepter_lv1..3` on `wpn_t8_zm_melee_staff_ra_lvl1..3`) all have base `hero_scepter_lv1`
  (W+0x70, hash checked 2026-11-06). The rule above only joins a weapon to a base in the same export, so exporting lv1
  alone put its `vm_zom_scepter_*` anims in `t8_xanims.gdt` as "shared" with lv2 / lv3. Now:
  - Folder + GDT: what the family's named gun folders (`_dw` / `_lh` cut) have in common, in whole `_` segments, over
    every LOADED member: `wpn_t8_zm_melee_staff_ra` (user: not `..._lvl1`). Fewer than 4 segments in common (molotov +
    incendiary: `wpn`) → the first gun's folder. Each level exported alone lands there too (`WeaponFamilyFolder`).
    Each gun model keeps its own animated model (`wpn_t8_zm_melee_staff_ra_lvl1_animated_model`).
  - Borrow check: the family is one gun, so anims only the levels share are its own.
  - Survey of every loaded weapon's base (131 bases): the groups are variants only - specialist levels (scepter,
    chakrams, hammer, Hellfire, hand cannons), dual-wield halves, ray gun + upgrade, molotov + incendiary grenade,
    the Alcatraz shield key / spectral door. All-hashed families keep their own folders.
- **One folder per gun** (2026-10-30). Weapons on the same gun (same view model, or same gun name) exported together share
  the shortest name's folder, and their anims are exported once. The upgraded Cordite adds only anims the base lacks.
- **View + world model share a folder** (2026-10-30), named without the suffix: `attach_t8_optic_acog_view` + `_world` →
  `attach_t8_optic_acog\`. Hashed pairs are matched from the data (`BuildModelPairs`: a weapon's or AU's view and world
  arrays at the same variant index). A hashed pair takes the named partner's stem, else the view model's hash. ADS models
  keep their own folder. One GDT was already the case (`bo4_xmodels.gdt` / the GDT box).

- **GDT names use `t8_`, not `bo4_`** (user, 2026-10-31: "t8_ is the engine name"). Every per-type GDT is now `t8_xmodels.gdt`,
  `t8_materials.gdt`, `t8_images.gdt`, `t8_weapon_icons.gdt` and so on. Older `bo4_*.gdt` names below are the same files.
  On the next export, an export folder's `bo4_*.gdt` is renamed to the `t8_` name, or merged into it when both exist
  (`MigrateLegacyGdts`). Old names still count as the exporter's own.
- **Effect materials go to `t8_gfx.gdt`** (user, 2026-10-31): every effect (gfx) material and its textures, always, never
  the GDT box (replaces `bo4_fx_materials.gdt`).
  - Lens flares' textures too (2026-11-02). An image a lens flare uses is classed as a lens-flare image, even when an
    effect material uses it as well (`fxt8_light_incandescent_hot`), so it had gone to the AR's GDT. Writing to
    `t8_gfx.gdt` takes those entries back out of the gun GDTs.
  - **Effect material = an effect draws it** (data, not names; 2026-11-02). Material `48a4a616144a0f1f` has a cracked-list
    name, `mc/mtl_p9_usa_hotel_sundowner_small_window_glassdr331q|dup`. The `mc/` made it a model material (`lit_emissive`,
    in the shotgun's GDT), but `fx\bo4\hash_7f43baa480dc2f73` draws it. Its texture `fxt8_spark_shower_core_sparse_hdr`
    then got a model (`diffuseMap`) entry, which broke the real effect material `ei/gfx8_spark_shower_core_sparse_hdr`.
    Now any material a loaded effect draws is an effect material. An image both kinds use is set up the effect way.
  - **Models effects spawn go to `t8_gfx.gdt`** (user, 2026-11-02): shell casings, debris and so on (the `fx.models`
    include), with the materials and textures they bring.

## 2. A weapon's family

The same gun = same view model **or** same gun name. The gun name is the weapon name before `_t8`, else the name without
`_zm` / `_mp` / `_wz` / `_cp` / `_upgraded` / `_dw` / `_lh`. Name was added (2026-10-30) because Blackout versions have
their own view models: without it, `ar_damage_t8_zm`'s own attachments were "shared" with `ar_damage_t8_wz`.

## 3. Who owns an asset

- **Anims, from data** (2026-10-30). Compare the joints the anim drives with each gun's parts (gun, mag, all attachment
  models). If another gun's parts cover more of them, the anim was made for that gun. Examples: the Cordite's
  `vm_shotgun_pump_swim_to_land` (pump shotgun), `vm_mp9_swim_uw_putaway` (MX9, `smg_standard`), and
  `vm_bare_hands_t8_swim_*_sprint_loop` (pistol).
  - **A skipped anim isn't "done"** (2026-11-03): in one export of several guns, a gun skipping a borrowed anim no
    longer marks it as handled. The Cordite skipping `vm_mp9_swim_uw_putaway` / `vm_mp9_walk_f_ads` (the MP9's) stopped
    the MP9, later in the same export, from writing them. It only worked when the MP9 was exported alone.
  - **Scored by the whole gun family** (2026-11-03): each side's joint names are the union of every weapon on that gun.
    Scored by one weapon's own parts, the left-hand Saug (only the left gun) lost its dual-wield anims to
    `smg_fastburst`, 10 names to 9, so `vm_smg_handling_dw_reload_l` and the rest were left out. Other guns' borrows were
    unchanged by this.
  - **Joint names, not joint counts** (user, 2026-11-02). A numbered series counts as one name
    (`tag_bullet_deplete_sqtl_00..29` = one). By raw count, `vm_ar_accurate_swim_from_land` went to the LMG Spray (30 vs
    26) only because its mag has more bullet joints; the joints only the AR has (`tag_select_fire`, `tag_trigger`, ext-mag
    joints) were outvoted. By names: AR 10, LMG 6. The other borrows didn't change (shotgun swim on the Cordite 18 vs 11).
- **Named for this gun = its own, before the joints** (user, 2026-11-22). The joint count compares with every loaded gun,
  including guns that don't play the anim, and generic joint names let an unrelated gun win. All 30 of the MP40's
  `vm_mp40_*` were "made for `ar_galil_t8_zm`" (15 joint names to 10), so the MP40 export wrote only its hand poses and
  ADS anims and BO3 errored on the rest. Now an anim whose name names this gun (weapon or art name) is its own and the
  joints aren't asked. Checked over the 30 loaded ported guns: only the MP40's anims changed.
- **Named for a gun that doesn't play it -> that gun's GDT and folder** (user, 2026-11-22; same as the 11-19 rule for
  models / materials / images). `vm_mp9_jump` / `_jump_land` are named for the MX9 (`smg_standard`, art name `mp9`), but
  only `smg_fastfire` plays them. Left to the MX9, nobody wrote them. Now `WeaponBorrow.NamedFolder` is set for such
  anims: ported gun -> written by whichever gun plays it into `xanim_export\black_ops_4\<that gun>\` and that gun's GDT
  (converted against the playing gun's animated model); not ported -> left out until it is.
- **Left hand on BO4's grip target** (user, 2026-11-23: option 1, "it definitely doesn't do that in BO4"). The fire anim
  `vm_titan_fire` keeps the left wrist on `tag_ik_loc_le` (0.05") but turns the hand up to 80° a shot. In BO4 data the
  target is the idle hand, place and turn. Checked and ruled out in BO4's debug ELF:
  - `bLeftHandGripIK` (retail +0x11C) is 0 everywhere.
  - `extraFlags` +0x121 is `XAnimPartsFlags` (USE_BONES 1, PARALLEL 2). The Titan's fire is 3, most others 2.
  - The IK system (`IK_Layer_LeftHandOnGun`) is per entity, and no view model code calls it.

  The exporter's poser (`Poser.LeftHandOnTarget`, viewmodel anims keying the target) now gives the wrist the target's turn
  while it's on it: full within 0.25", fading out by 1". Reloads, where the hand leaves the gun, are untouched. Survey of
  other anims turned off the target while on it: crawls / sprint-outs / raises (up to ~20°), now also pinned.
- **Anims the joints can't decide, by name** (user's call, 2026-10-30). Jump / fall / walk / ADS anims drive no gun joint,
  and ties go the same way. The rules:
  - Named for this gun → its own.
  - Named for another gun → that gun's.
  - Hashed / no gun name → shared.
  - A gun's names are its gun name and its **art name**: the longest stem at least half (and 3 or more) of the anims only
    that gun uses share. The MX9 (`smg_standard`) plays `vm_mp9_*`. (The Saug is `smg_handling`; older notes here
    called `smg_standard` the Saug by mistake, corrected 2026-11-19.)
- **Models, materials, images: no data owner.** Generic optics sit in some guns' own model tables (the quickscope sniper's
  ACOG), and no attachment model is placed at zero on any gun. So "used by another gun too" = shared.
  - Rejected (2026-10-30): "only through an AU while another gun has it built in = that gun's" (it called the ACOG the
    sniper's).
  - Proposed, not adopted: "built into exactly one gun and added to ≤6 others = that gun's" (it gets the power-semi scope
    right). Revisit if needed.
- **Shared models / materials / images named for this gun are its own** (user's call, 2026-10-31). The name decides, as for
  anims, art names included. So `mtl_attach_t8_lmg_titan_rails` is the LMG's (`lmg_titan`). Generic ones
  (`i_t7_micro_*`, optics) name no gun and stay shared.
  - **Named for a gun that doesn't use it → that gun's GDT and folder anyway** (user's exception, 2026-11-19).
    `attach_t8_smg_mp9_silencer_02` is named for the `mp9` art name (`smg_standard`), but `smg_standard` has no
    silencer_02; its users are `smg_capacity` and `smg_fastfire` (as attachment models).
    - Before: shared, never claimed, so it stayed in its own model GDT.
    - Now: a shared model, material or image whose name names a gun (`WeaponBorrow.NamedFolder`) belongs to that gun.
      - **That gun is ported** (its GDT is in the export folder's `source_data`, or this export writes it): written into
        that gun's GDT (`wpn_t8_smg_mp9.gdt`), with its files in that gun's `model_export` folder, by whichever gun's
        export reaches it. It's refreshed on every export, like a gun's own asset, and claimed out of the exporter's
        per-type and model GDTs (an emptied model GDT is deleted).
      - **That gun isn't ported** (user, 2026-11-19: "fixed when that gun is actually ported, like with anims"): the borrow
        check marks it made for that gun (`Borrowed`, Owner = that gun). It's left out as a missing asset, listed under
        that gun in the Borrows pane, and named in the export status ("borrowed from other guns: lmg_standard_t8_zm - 1
        material"). Exporting that gun brings it if that gun uses it.
      - A family with several gun models (pistol_standard: `wpn_t7_mr6` + `wpn_t8_pistol_standard`) uses whichever
        folder is ported. BO3 stock GDTs are never targets (stock `wpn_t7_mr6.gdt` is in `model_export`; the one in
        `source_data` is a port).
    - Art names count: `mr6` = pistol_standard (`i_c_t8_detail_plastic_grainy_mr6_6_n` → `wpn_t8_pistol_standard`),
      `titan` = lmg_standard, the War Machine = `hero_pineapplegun`.
    - Applied to the existing exports on 2026-11-19 (backup: `backup_2026-11-19_named_shared`):
      - silencer_02 GDT + folder → `wpn_t8_smg_mp9`;
      - the mp9 textures → `wpn_t8_smg_mp9`;
      - the mr6 texture → `wpn_t8_pistol_standard`;
      - removed as not ported yet: the war machine projectile (its GDT, folder and textures), the war machine body2
        material (the MX9's model uses it, so it's missing until the War Machine is ported), the ar_stealth bayonet /
        decals, the tripwire ziptie and the titan rails.

## 4. What the export does with each class

| Class | Export | Since |
|---|---|---|
| Own | Written to the weapon's folder and the GDT box (or the per-type GDT when the box is empty). | — |
| Made for another gun | **Left out.** Stays a missing asset, named in the weapon entry. | 2026-10-30 |
| Shared model | **Exported once into its own GDT**, named as its folder (`attach_t8_optic_acog\` → `attach_t8_optic_acog.gdt`): its view + world entries and the materials / textures only it brings. Never the GDT box. Skipped when any GDT in the export folder's `source_data` already has it. These model GDTs are the exporter's own (remembered in settings `model_gdts`). | 2026-10-31 |
| Other shared (materials / textures of the gun's own models, anims) | **Exported once** into the plain per-type GDT (`bo4_materials.gdt`, `bo4_images.gdt`, `bo4_xanims.gdt`), never the GDT box; skipped when a GDT already has it. No model to belong to. | 2026-10-31 (option B) |
| Picked by hand | Always exported, as own. | — |

History of the shared rule, to make reverting easy:

- **2026-10-30, fallback:** shared → default folder / per-type GDT. With the GDT box set, everything still landed in the
  box's GDT (all optics, shared materials and images in one file).
- **2026-10-30, option C:** shared → left out entirely. This left the shared detail textures (`i_t8_micro_metal_*`)
  missing in APE.
- **2026-10-31, option B:** shared → exported once to the per-type GDT, skipped if a GDT has it. Rejected:
  - A: "always export textures with their material", because every gun rewrote them into its own GDT.
  - C: "a one-off shared-assets export", because it's huge (every optic and detail texture of ~850 weapons).
- **2026-10-31, model GDTs (current):** the user: shared models "belong to that model", so each gets its own GDT named as
  its folder (view + world together, as the folders) with its materials / textures. Only shared assets with no model
  (detail textures of the gun's own materials, anims) stay in the per-type GDTs.

**BO3 stock names (2026-10-31):** any GDT entry whose type + name is one of BO3's stock entries
(`dictionaries\bo3_stock_gdt_entries.txt`) is not written; BO3's is used. Before this, only images, materials and
destructible defs were checked. With "include everything", BO4's `weapon_clip_empty` (physpreset),
`surface_enter/exit_bullet_small` (surface FX tables) and five surface sound defs duplicated stock `physicsettings.gdt`,
`surfacefximpacts.gdt`, `surfacesounddefs.gdt` and `surfacesoundimpacts.gdt`. Settings › Also export assets identical to
BO3's still writes them, unless BO3's entry is in the export folder.

**Mod tools GDTs (2026-10-31):** the exporter reads (never writes) the non-stock GDTs in the Black Ops III folder's
`source_data` and `model_export`. That's the user's own and community ports, e.g. `t8_gfx.gdt`, `c_t8_zmb_mob_brutus.gdt`,
`black_ops_3_fx.gdt`, Kingslayer's packs. Anything an export pulls in through the include rules whose name one of those
defines is referenced, not exported again. Picked-by-hand assets and the weapon's own models / anims are always written.
BO3's stock GDTs (stock index) and the exporter's own GDTs copied over (`bo4_*`, GDT box, model GDTs) aren't counted as
ports. Path: Settings › Set Black Ops III (mod tools) path…, else found from Steam (`mod_tools_dir`). **A toggle, off by
default** (user, 2026-10-31): Settings › Skip what's already in my BO3 GDTs (`check_mod_tools`).

When a gun's own asset is written into a GDT box GDT, the same entry in the per-type `bo4_*.gdt` files is **moved** out
(claimed), not skipped. When an entry is re-exported to a new path (shared folder → the gun's folder), the old
`.xmodel_bin` / `.xanim_bin` files (+ `.cast` / `.semodel` / `.seanim` beside them) the new entry doesn't use are deleted,
and the old folder too if it's empty. This happens only in the exporter's output folder, never in the mod tools.

- Also claims from **earlier GDT box GDTs** (2026-10-31): renaming the GDT box and re-exporting moves the entries into the new
  GDT. Before this they were skipped (`0 new, 0 replaced`) because the old box GDT still had them.
- Never the reverse: a shared (per-type) write never pulls an entry out of a gun's GDT; it's skipped as "already in another
  GDT".
- Applies to every GDT box export, not just weapons: an asset exported earlier into a per-type GDT moves into the box's GDT
  when exported with the box set.
- **Duplicate pass after every export** (2026-10-31): an entry in a per-type or model GDT that any other GDT in the export
  folder's `source_data` also defines (a gun's GDT, or a hand port dropped in there) is removed from the per-type / model
  GDT, with its files unless another GDT still uses them. The export folder is the only place checked: hand ports that live
  only in BO3's `source_data` aren't seen (copy them into the export folder's `source_data` to have them respected).

## 5b. Flags that mean something else in BO3

- **`canUseInVehicle` only on gadgets** (2026-11-03). BO4 sets tunable `+0x10e1` on nearly every weapon, but its exe reads
  that byte in just two places, both in the gadget code (`CanActivateGadget` and its neighbour). BO3 sets it on none of its
  own weapons, and on a projectile weapon it stops firing on foot: the BO4 Ray Gun fired only once after a sprint. Found
  by an in-game bisect of every value that differed from BO3's `ray_gun_zm` (test weapons derived from a copy of the
  entry; only `canUseInVehicle 0` fixed it; models, anims, ammo, overheat, intro fire, turret / vehicle scalars ruled out).
  Now written from BO4 only when `gadget_type` (T+0x3c0) isn't none; everything else gets BO3's 0.
- **Power-melee loop weapons get `meleeWithLeftHand 1`** (2026-11-05). The Scepter of Ra's held beam is BO4's power-melee
  loop (`meleePowerIn/Loop/OutAnim` = `vm_zom_scepter_fire_in/loop/out`). Two things were needed in BO3:
  - `useAsMeleePowerLoop` was unmapped: tunable `+0x115a` (after `useAsMelee` 0x1158 / `useAsMeleeLunge` 0x1159), set on
    exactly the six `hero_scepter` weapons of 656 loaded. Now mapped.
  - With it alone BO3 still swung a plain melee on fire. BO3's glaive (its only `useAsMeleePowerLoop` weapon) worked; a
    group bisect of the glaive's differing keys, then a single-key one, found `meleeWithLeftHand 1` (`activatesSlam`,
    `activatesSlamAsPowerMeleeLeft`, `doAnnihilate`, `twoHanded`, `disallowUseAsOffhandMelee` didn't; slam-left "did
    something, not the right thing"). BO4 has `meleeWithLeftHand` (+0x116b) only on `bare_hands_mp`, so this is a BO3
    requirement: written as 1 whenever `useAsMeleePowerLoop` is. Confirmed both ways (lv3 test x4, 2026-11-05): with it
    0, fire is a plain swing again AND ADS no longer sends `weapon_melee_power_left` - it is what makes ADS the left action.
  - **REMOVED 2026-11-11 (user):** `meleePowerLoopTime` is BO4's own value again (0.8 on the scepter).
    - Both engines' debug code treat it the same:
      - BG_GetMeleePowerLoopTime is identical.
      - PM_Weapon_MeleePowerLoop sets weaponTime = loop time.
      - PM_Weapon checks the fire button only when that time runs out (loop again / out).
    - BO4 hides the linger in script. zm_weap_scepter.gsc polls `attackbuttonpressed()` every frame and, on release, clears
      `skull_turret_beam_fire` / `scepter_beam_flash` and notifies `stop_damage`. So BO4's beam stops at once while the
      engine loop runs out.
    - The 0.2 below was a stand-in for that unported script.
  - (old) Its `meleePowerLoopTime` = the loop anim's length (slot 165): BO4's 0.8 s against a 0.2 s `vm_zom_scepter_fire_loop`
    held the beam ~a second after letting go. BO3 runs the loop cycle for that time (glaive: `slash_loop` 0.70 s → 0.9).
    In-game: loop 0.2 right, with `meleePowerTimeLeft` 0.2 or BO4's 0.8 alike, so only the loop time changes.
  - BO3 inputs (debug-printed notifies): hold fire → `weapon_melee_power` (beam), melee button → `weapon_melee`
    (`meleeAnim`: lv3 `vm_zom_scepter_plant`), ADS → `weapon_melee_power_left` (`meleePowerAnimLeft`: strike). BO4's script
    (`zm_weap_scepter.gsc`) uses the same three notifies (BO4's melee button = power_left, LT+RT / Q = weapon_melee), so on
    lv3 BO3's melee button plants and ADS strikes. Rule below kept by the user 2026-11-06 ("keep what the exporter would
    export under the new rules"); the engine DLL alternative is parked. Holding ADS and tapping fire also sends
    `weapon_melee_power_left` (fast), so BO3 has an ADS+fire route - the export now SWAPS the two actions for power-loop
    weapons. Every plain-melee slot holding BO4's plain-melee anim (`meleeAnim`, `meleeMissAnim`, `meleeAnimEmpty`,
    `meleeChargeAnim*` - lv3 has the plant in all of them, filled from slot 154) gets the left power anim and
    `meleePowerAnimLeft` gets the plain-melee anim (first version moved only meleeAnim/MissAnim - user: incomplete);
    Plus (lv3 bisect, user picked h1 as closest, 2026-11-05): `activatesSlamAsPowerMeleeLeft 1` (the left action then
    needs fire too: ADS alone nothing, ADS-then-fire deploys) and `slamViewAngle 0` (BO4 never slams this weapon).
    Rejected: `activatesSlam` (ADS alone deploys + leap; with leap 0 smooth but ADS alone still deploys), `customBool1`
    "Allow Power Melee Right" (beam ignores melee, but ADS alone deploys), holdFireAnim / doAnnihilate / twoHanded / leap
    timings / single plain-melee slots / glaive ammo / disallowUseAsOffhandMelee (no change), melee charge/lunge range 1
    (weapon can't be raised). Known quirk: fire held THEN ADS = BO3 plain melee cut by the beam (jerk).
    WHY no exact LT+RT (code, 2026-11-05): BO4's `BG_WasMeleeButtonPressed` (bo4 debug ELF) first checks a gadget
    "heavy melee" input (`BG_PlayerGadget_IsHeavyMeleeWeaponUsable` + dvars + dedicated button bits 0x46/0x48 = LT+RT /
    Q); retail BO3's same function (BlackOps3_dump.exe RVA 15E5C0, found via the weapon field table) has no such input -
    only the left-trigger paths (slam-left + fresh left fire; meleePowerTimeLeft != 0 + fresh left fire unless ps flag bit
    60; meleeWithLeftHand on the melee weapon). `PM_WeaponGetFireButton`: dual wield / class 5 / meleeWithLeftHand => the
    left hand fires on the ADS button; `PM_UpdateAimDownSightFlag`: those weapons can't ADS. Retail BO3 WeaponDef offsets
    (field table offset - 0x300): useAsMelee 0x1169, useAsMeleePowerLoop 0x116B, meleeWithLeftHand 0x116E,
    disallowUseAsOffhandMelee 0x1179, activatesSlam 0xD6D, slam-left 0xD70, meleePowerTimeLeft 0xA6C, customBool1 0x15D0.
    `meleeTime` ↔ `meleePowerTimeLeft`, `meleeDelay` ↔
    `meleePowerDelayLeft`. Result: melee button = strike, ADS / ADS+fire = lv3 plant, as BO4 (ADS alone also plants). The
    ported script must swap the notifies too (dome on power_left, strike on weapon_melee). The beam itself (beam
    assets `beam8_zm_scepter_ray_lvl1..3`, FX, sounds) is client script - not weapon data.
  - **"Hold while firing" = BO3 continuous fire** (2026-11-09, `FireDelayHoldsPose` in Bo4Weapons.cs). When the fire-delay anim (slot 139) ends on the fire anim's (135) first pose and the fire anim ends on the delay anim's first pose, the two differing (right wrist / elbow / tag_weapon_right rotations): continuousFire 1, in = delay anim (its length), loop = fire anim at 10 s (APE's max, so it sits on the held first frame; an empty loop drops to idle), out = fire anim (its length), fireDelay 0, fireDelayAnim empty. Matches 3 of the 12 weapons with a delay anim: both Spectral Shield keys and sig_buckler_dw_mp. No new anims (user). In-game verified by hand on the shield first; the exporter's turret keeps continuousFire 0 where the hand test inherited 1.
  - **Alt slots of an alt-mode weapon are not filled from the base anims** (2026-11-09). The fallback "empty altRaiseAnim / altDropAnim = raiseAnim / dropAnim"
    now skips inventory 3: BO3's stock alt-mode weapons have no alt anim with a time of 0 (81 of 82 are time 0 and empty, the other has its own anim), and BO4
    leaves the Spectral Shield turret's empty. Filled in, ADS played the key's deploy and then the turret's pull-out. Shield export: only those 2 keys on the 2 turrets changed.
  - **REPLACED 2026-11-10 (user):** the DLL's switches are a weapon-name list, `t8_weapons.txt` next to the DLL, with
    sections [bo4_melee_layout] (+0x115D) and [script_weapon] (weapType 9).
    - Each weapon export updates its own lines (Bo4Weapons.UpdateT8WeaponList).
    - `ignoresPowerArmor` is mapped 1:1 again, from BO4's own +0x1109.
    - The user chose the list when the script-weapon switch came up, then said "swap the scepter to this too".
    - The old decision, kept for history:
  - (old) **`ignoresPowerArmor` = the engine DLL's per-weapon switch, filled from BO4's +0x115D** (2026-11-08, user-approved,
    REVISIT LATER). +0x115D (53 specialists incl. the scepter) moves the plain melee to LT+RT and makes the melee button
    the left power melee; BO3 has no field for it (BO3's slot there is meleeWithLeftHand). Every BO3 bulletweapon custom
    field is used, and the unread BO3 checkboxes are all fields the exporter fills from BO4. `ignoresPowerArmor` is set on
    no BO3 and no BO4 weapon (BO4's own +0x1109 is always 0) and BO3 zombies has no player power armor, so nothing real is
    lost. Rejected: `heroVersion_2_0` (BO4 sets it on 78 weapons, not the same 53; BO3's UI reads it), `specialPain` (AI
    pain category), `damageAlwaysKillsPlayer`, a Lua weapon list (user wants the switch in APE). Tick it on any weapon in
    APE (e.g. the user's glaive) for BO4's layout; unticked = BO3's. Scepter export: only that key changed.
  - **`meleeWithLeftHand` = tunables +0x11BD, not +0x116B** (2026-11-08). Retail PM_WeaponGetFireButton puts the left hand on
    ADS for +0x11BD / +0x11BE where debug's checks meleeWithLeftHand; +0x11BD is set on 44 weapons (specialists incl. the
    scepter and gravity spikes, bare_hands_mp) - BO3's own hero_gravityspikes_melee_zm and bare_hands_mp have it 1. +0x116B
    (only bare_hands_mp) is retail's 3-hit melee combo cycle - now unmapped. So the scepter's meleeWithLeftHand 1 is BO4
    data (the old "BO3 requirement" was this offset bug). Scepter export: only that key changed. Full input study + the
    user's in-game BO4 test: research\bo4_melee_inputs.md.
  - **SUPERSEDED 2026-11-08: the BO3 input workarounds above are REMOVED from the exporter** (meleeWithLeftHand 1, the
    plain/left melee swap of anims + times + delays, activatesSlamAsPowerMeleeLeft 1, slamViewAngle 0). User: "we wont need
    any bo3 workarounds once this works, this should just be how the exporter works natively". Power-loop weapons now get
    BO4's own values; BO4's inputs come from the engine DLL (RT = power loop, LT alone nothing, LT+RT = plain melee
    `weapon_melee`, melee button = left power melee `weapon_melee_power_left`). Still written: `meleePowerLoopTime` = loop
    anim length (BO3 timing, not input) and hero `disallowUseAsOffhandMelee 1`. Verified on the scepter (scratch export):
    only the workaround keys changed. Until the DLL exists, a fresh scepter export won't play right in BO3. The DLL's opt-in
    key is next - user: it should come from the BO4 flag that marks these weapons (what
    `BG_PlayerGadget_IsHeavyMeleeWeaponUsable` reads), not a rule of ours.

## 6. What a weapon export collects

- Own models: the weapon's model tables (`+0xa70..0xbc8`, `+0xcc0..0xd20`) read with `ModelRun`, which stops at the first
  slot that isn't a model. The arrays are short and many fields point into shared zero padding: a fixed 12-slot read
  pulled in the neighbouring weapon's models (tac rifle mid-burst, vanguard). Fixed 2026-10-30.
- Attachment models: `WeaponAttachmentModels` covers view, view ADS and world, both model sets plus base slots, every
  variant (world added 2026-10-30). `WeaponParts` stays view-only; it's the animated model's.
- Models are added before the "also export what it uses" rules run, so their materials and textures follow. The Weapons
  tab settings show the Models / Materials include toggles (same switches as the Models tab and File types).
- Effects (2026-10-31): the Weapons tab settings also show the effect toggles (Effects' materials, Effects they spawn, and the
  new **Effects' models**, which exports the models an effect's model elements spawn, e.g. `p8_fxp_fluid_droplet_blood`). Without
  them the impact effects linked with "Material gfx8_... not found" and "Unknown editor elem".
- Not collected: the attachment uniques and attachments themselves (select them on the Weapons tab), sounds, localized
  strings, accuracy graphs, third-person anims. Viewmodel anims = anim table slots 0-336; 337 / 338 are the body's
  finger poses (`pt_smg_handling_weapon_fingers_l`, `pb_...`) in every table, so the view range stops there (was 340
  until 2026-11-03, which pulled `pt_..._fingers_l` into weapon exports).
- **Left-gun joint rename (2026-11-03, user: "try renaming the joints"):** BO3 puts both dual-wield guns in one viewmodel,
  so the left gun's joints must not share names with the right gun's. BO4's left guns end their joints in `_le` except a
  few (`tag_camo_darkmatter`, `tag_camo_diamond` on `wpn_t8_smg_handling_dw_view`), so hiding them on one gun hid them on
  the other / not at all and the dark matter crystals showed. From data: a weapon's +0x740 partner; of the two view guns
  (+0xa70, every model in the run), the one whose joints are mostly `_le` is the left gun; its non-`_le` joints the right
  gun also has get `_le` added on export (`RenameLeftGunJoints`, after `AddGunExtraJoints`). hideTags: the left weapon's
  own list uses the renamed names; the right weapon also gets the left gun's renamed joints appended (max 32), since
  BO3 hides tags on the whole viewmodel.

## 6a. Tracers and impact / entity tables (2026-11-02)

Tracers, impact FX / sound tables and entity FX / sound impacts are **always** written as `<name>_t8` (a BO4 name already
ending in `_t8`, like the `smg_t8` tracer, keeps it), even when BO3 has an identical or no asset of that name. They go in
their own `t8_` GDTs (`t8_tracers.gdt`, `t8_impact_fx_tables.gdt`...), never a weapon's / the GDT box (`AlwaysT8Gdfs`).
Weapons and tables reference the `_t8` names. Before this, they were named against BO3: BO3's when identical (not
written), `_t8` when different, the BO4 name when BO3 had none. The other weapon-support types (lasers, tag FX, shared
weapon sounds, rumbles, xcams, flame tables) keep that rule. Surface FX tables / sound defs aren't included (footsteps / AI
use them too).

**Claim duplicates (2026-11-02):** claiming edits the GDTs it takes entries from. A stale copy of one of those left in BO3
(e.g. `attach_t8_smg_mp9_silencer_02.gdt` after a claim of the silencer) defines the asset twice. The export status now
names every GDT claiming changed, to copy over too. Considered: leaving out shared assets named for another gun (no
claiming at all); not chosen, the user had no preference and earlier asked for reorganising.

## 6b. Camo follows the camo setting (2026-10-31)

The camo setting (Weapons tab › Settings: T8 / T7 / neither) decides what the camo export writes:

- **T7** (BO3's stock camos): only the `_t7` twin tables. No BO4 camo tables, no T8 camo materials or textures (`camo.materials`
  adds nothing).
- **T8**: only BO4's tables, plus their camo materials / textures when "Camo tables' camo materials" is ticked.
- **Neither**: a weapon pulls in no camo table; a table exported by hand writes both.

Why: a T7 Cordite export wrote 209 T8 camo materials + 321 textures nothing used.

The `_t7` tables are built from the user's `camo_table_template.gdt` (2018, not stock). The exporter ships a copy,
`dictionaries\bo3_camo_table_template.gdt`, and reads only that (2026-11-02). Before, it was read from the export
folder's `source_data`: an export into `exported_files` had no copy, so with T7 on nothing camo came out at all.

Camo masks (2026-11-02): both tables write each base material's camo mask (`camo_mask_N`) - BO4's camoMaskMap. BO3
materials have no camo mask slot, so the material export never wrote those images (`hash_46fe8f7f5ad7e9ff`, a mask shared
by most guns, came up missing on the Cordite's `_t7` table). The "Camo tables' camo materials and masks" toggle now brings
the masks in both modes (camo materials still T8 only). They follow the usual image rules: hashed / shared ones go to
`t8_images.gdt` once, other guns' masks stay theirs, BO3 `$` images are referenced.

Rumbles (user, 2026-11-02): always `t8_rumbles.gdt`, never the weapon's GDT (`SharedGdtGdfs` = the always-_t8 types +
rumble). Unlike tracers they keep their usual name (plain / BO3's / `_t8` vs stock), because anim notetracks name them
(`rmbnt#weapon_raise_quick`). The weapon-support include now also brings the rumbles a weapon's view anims' notetracks
play, not only its rumble fields (`weapon_raise_quick` from `vm_mp9_pullout` was missing). Writing these types into their
t8_ GDT takes the same entries out of the gun GDTs earlier exports put them in.

Shared weapon sounds and surface sound defs / surface FX tables (user, 2026-11-02): also always their own `t8_` GDT
(`t8_shared_weapon_sounds.gdt`, `t8_surface_sound_defs.gdt`, `t8_surface_fx_tables.gdt`), never a weapon's - also when
exported on their own with the GDT box set. Names unchanged (`shotgun_t8`, `surface_shotgun_exit`). Re-exporting moves the
copies earlier exports put in the gun GDTs.

Tagless attach slots (2026-11-03): the AR Accurate's view mag slot has no tag in BO4, only an offset (5.5 / 0 / 3.5).
- If the slot's model shares a joint with the gun: that joint becomes the tag, at no offset (view and world).
- The AR's mag shares none. Its gun view model has no `tag_clip`; `tag_clip` is the mag model's own root, and the reload
  anims move it (it rests on the gun's root, then drops about 26 units away). BO3 pins an attached model's root to its
  attach point, so the mag stayed in the gun. The Cordite worked because its gun has its own `tag_clip`.
  - The fix (`GunExtraJoints` / `AddGunExtraJoints`): the gun view model is exported with the mag's root joint added,
    at the gun root's rest position, and the view mag slot is tagged with it, keeping BO4's offset.
  - Only for guns with no cosmetic bones; with cosmetics the joint can't be added without moving the weight indices.
  - World slots are left alone: BO3 already moves the AR's world mag.
- **The real cause** (found after the above didn't fix it): the AR's animated model had no `tag_clip` or mag joints (136
  bones against the Cordite's 175). BO3 converts the anims against the animated model, so the mag's motion was dropped.
  Every weapon on the gun (`_mp`, `_swat_mp`, `_wz`, `_zm`, `_upgraded_zm`) rewrites the animated model, built from
  only the anims it adds. The last one needed no mag, so its smaller rig overwrote the full one.
  - Now each write builds the rig from all of the gun's anims, so the animated model is always complete.
  - The extra gun joint and mag tag above stay: BO3 still pins the attached mag's root.

- **Only the mag's root joint counts** (user, 2026-11-22). The MP40's mag is `tag_clip` > `tag_bullet_animate`. Its gun has
  `tag_bullet_animate` but no `tag_clip`, so "shares a joint" tagged the view mag `tag_bullet_animate`. BO3 put the mag's root
  there: too high, poking out of the top, and never moving (the reloads move `tag_clip`). Now a tagless slot is tagged with
  the model's root only if the gun has that joint. Otherwise the view mag takes the AR path: `GunExtraJoints` adds the root
  (also tested on the root now) and the slot is tagged with it. Checked over 29 ported guns: only the MP40's
  `attachViewModelTag5` changed (`tag_clip`). Its animated model and anims already had `tag_clip`.
  - Same rule for the animated model (2026-11-22, the mag still didn't move). `WeaponParts` merged the view mag on any shared
    joint, so `BuildAnimatedModel` aligned it on `tag_bullet_animate` and hung `tag_clip` off the rig's root (bone 0). The
    reloads' `tag_clip` motion was converted against that parent, while in game `tag_clip` is under `tag_weapon`. Now a mag
    merges only when its root is on the gun (only the Cordite of 29 ported guns); otherwise it's parented on `tag_weapon`
    like the AR's. Only the MP40 changed.
- **The added joint sits at the slot offset** (user, 2026-11-23: the MP40's mag moved but wasn't in the hand). BO4 rests
  the mag's root at the view mag slot's offset (+0xb18 / rotation +0xb20). The reloads' `tag_clip` translations are offsets
  from that rest, and their turns are about it. The joint was added at the gun's root with the offset left on the slot, so
  every turn swung the mag about the gun's root (the MP40: 11.8" out, turned ~120°).
  - Found by fitting the pivot that keeps `tag_clip` still in the left wrist while it's held. The fit is the slot offset:
    MP40 11.79 / 0 / 0.18 (slot 11.8 / 0 / 0.185), AR 5.38 / 0.11 / 3.49 (slot 5.506 / 0 / 3.536).
  - Now:
    - `AddGunExtraJoints` adds the joint at the slot placement (`GunExtraJointPlacement`; first weapon on the gun).
    - The GDT slot keeps only the difference (0 / 0 / 0).
    - `WeaponParts` puts the unmerged view mag in the animated model at the same offset / rotation.
  - Largest drift in the hand while held, over the ported guns, old -> new: MP40 5.75 -> 0.02", Fastburst 8.7 -> 0.4,
    MX9 4.5 -> 0.03, Thompson 3.1 -> 0.02, AR 0.45 -> 0.03; VMP 3.0 -> 1.3 (its hand slides).
  - Cordite (merged), shotgun (offset 0) and the pistols without a held stretch are unchanged in effect.
  - Every gun with an added joint needs a re-export (model, anims, weapon file).
Accuracy graphs (2026-11-02): a weapon export writes the `.accu` files its GDT names (`share\raw\accuracy\aivsai` /
`aivsplayer`) when "Tracers, rumbles, ... AI accuracy graphs" (weapon.support) is ticked. Before, the graphs were thrown
away (export them from the accuracy list), so `shotgun.accu` was missing. A graph already there with the same knots is
skipped; a different one already there makes the BO4 graph `t8_<name>`.

Nothing reads Steam (user, 2026-11-02): no BO3 folder lookup from the Steam registry / library folders. The Black Ops III
path is used only when the user sets it in Settings (for the off-by-default "skip what's in my BO3 GDTs" check).

## 7. Weapons tab scope (2026-10-30)

Only types used solely by weapons are on the Weapons tab: weapon, attachment, AU, camo table, tracer, impact FX / sound
tables, entity FX / sound impacts, tag FX, shared weapon sounds, laser, flame table, accuracy graph, bullet penetration.
Effects, rumbles, xcams, localized strings and images stay on Assets / File types ("not just for weapons").

## 8. Name brute force (2026-10-30, don't repeat)

With all dictionaries loaded (`.cdb` / `.wni` too; probes must load them), every zombies weapon anim is named. The 195
still hashed (MP specialist gear, amulet fist / secret santa melee, Sig bow, Ray Gun Mk2-Y) survived two passes:
1M pattern × gun-name candidates, and a 332M stem × suffix search.

## 9. Unreadable effects — TO REVISIT (user asked to come back to this)

Some BO4 effects contain nothing but runner elements pointing at FX slots Cordycep can't read: 432 of 4,878 loaded
effects. Examples are the Cordite's `fx8_muz_smg_cap_1p/_3p`, all 12 `fx8_bul_impact_robot_*`, and the hashed PaP flashes.
Written out, they were `.efx` files with no elements, and BO3 rejects those: one linker error per element line, for
every weapon / impact table / entity FX impact that names them.

- **Current (user's pick, 2026-10-31): blank the references.** An empty effect isn't written (status "Not written"), and
  every key naming it (weapon / AU flash, impact effects, tag FX...) is left empty. The export status lists the blanked
  effects. `FxEmpty()` in `Bo4EfxWriter.cs` checks whether the writer produces any element.
- Options not taken (yet):
  - keep the BO4 name and don't write the file (one "missing fx" error per reference, fixed by hand);
  - point at BO3 stock automatically by role (flash → stock flash for the weapon class, robot impacts → BO3's), which
    needs a mapping table.
- **Planned: a setting so the user picks one of the three.**
- Earlier, by hand (2026-10-23): the Cordite GDT pointed its flashes / shell ejects at BO3 stock
  (`fx_muz_sm_pistol_1p/3p_6star_mb`, `fx_shellejects_pistol`, PaP `..._6star_ug_zmb`). See the memory note on runner
  placeholders.
- **Fill from the running game (user's idea, 2026-11-02).** The running Black Ops 4 has the real runners
  (`fx8_muz_smg_cap_1p` → `fx8_muz_sm_gas_1p` + `fx8_muz_md_smk_1p`; robot impact → `fx8_bul_impact_robot_base`). Setting
  "Fill effects' runners from the running game" (off by default): an export reads, only reads, the game's copy of each
  effect for its runner names (`Core\Bo4LiveGame.cs`); the runner effects' data still comes from Cordycep's load. The user
  picked this over a full live source. A filled effect isn't empty any more, so it's written and not blanked. Effects the
  map you're in doesn't load stay blanked.
  - Tested end to end (zm_escape): the Cordite flashes went from 0 to 2 runner elements, the robot impact from 0 to 1,
    and all 5 runner effects were in Cordycep's load.
  - **Capture once, never need the game again** (user, 2026-11-02; replaces the "Attach to game" button and the
    "Fill effects' runners from the running game" setting, both removed). Runner links are fixed game data.
    - **Load** (Cordycep) writes the runner slots its load leaves as the placeholder to
      `dictionaries\bo4_fx_runner_slots.tsv` (effect hash, element, visual). It's added to across loads.
    - **Capture from game** (top bar, game only, once per map) attaches read-only and saves the lookup table to
      `live_game\<map>_lookup.tsv`. Then, for each missing slot, it reads the game's copy of that effect: from the lookup
      table, else one full memory search (about 2 minutes). Copies are checked and the one with the most filled runners
      wins. The links are added to `dictionaries\bo4_fx_runners.tsv` (hashes plus names, never overwritten).
    - **Export** fills placeholder runners from that file. The status says what's still missing.

## Fire anim variants (2026-11-24)
BO4 count-2 fire variants (weapon +0x1370 / +0x1374 mode 2-4, not dual wield): 2nd variant -> fireAnimLeft / swimCombatFireLeft (unused on non-DW weapons), t8_weapons.txt [fire_variants] lists what alternates; the t8_melee DLL swaps the slot every other shot. Mode 1 / counts 3+ not ported (no BO3 slots). Details: research\bo4_fire_variants.md.
