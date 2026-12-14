# APE asset types the exporter doesn't export yet

APE's full GDF list compared with the exporter (2026-10-26). Delete a line once its type is exported.
BO4 pool numbers are from research\bo4_asset_pools.txt.

## Done
- entityfximpacts (57), bullet_penetration (66), locdmgtable (67), aimtable (68), shellshock (79) - 2026-10-26
- zbarrier (59) - 2026-10-26 (sound / effect / anim-state slots unplaced: never set on zm_white)
- aitype (38), character (39), xmodelalias (40), playersoundstable (24), playerfxtable (25) - 2026-10-27
- vehicle (52), vehiclefxdef (60), vehiclesounddef (61) - 2026-10-27 (vehicle: 392 keys verified on 8 anchors; keys kept from
  BO3 listed in Bo4WeaponSupport.cs VehicleKeeps - boost, compass flags, passengers, antennas, dogfight, part of nitrous)

- destructibledef (2) - 2026-10-28 (Core\Bo4Destructible.cs: def + destructiblepiece per piece; checked vs BO3 stock
  defaultdestructible; not placed: break sound / notify, base effect + tags, break anim, phys preset, spawn models (stage +0x18 block),
  stage tick boxes, damage / burn sound, phys constraint, piece label; BO3-stock names skipped like materials)

- xmodel (4) - 2026-10-28 (Core\Bo4XModel.cs: best LOD as .xmodel_bin + xmodel GDT entry in bo4_xmodels.gdt, and / or
  .cast / .semodel - Settings > Model formats; checked vs Saluki casts + the user's Maya-made bins of the Brutus models, link
  test passed. Every LOD written (own files, GDT LOD slots, distances 0 = BO3's automatic switching). Not read yet:
  usage_* flags, submodels)

- rawfile (41), stringtable (43), structuredtable (44) - 2026-11-06 (Core\Bo4GameData.cs: BO3's share/raw/gamedata and other plain files, each
  at its own path under share/raw)
- ddl (46), playeranimation (150) - 2026-11-06 (Bo4GameData.cs: compiled, rebuilt as .ddl / .script text)
- 2026-11-07 (Bo4SoundGlobals.cs): rumble graphs on their own (share/raw/rumble/*.rmb), bitfield (88 -> bitfields/*.json),
  snddriverglobals (32 -> sound/globals volume_group / curve / pan / duck_group / master / futz .csv + sound/contexts/*.ctx), sound
  banks' ducks / reverbs / ambients (sound/ducks/*.duk, sound/reverb + sound/ambients/<bank>.csv). Not yet: bank music sets
  (+0xA8 list -> sound/music/*.mus)

## BO3 share/raw folders not covered yet (2026-11-07 survey of the user's BO3 + BO4 pools)
- DONE 2026-11-07: animtrees/*.atr <- animtree (42): the .atr source itself, raw deflate after a u32 length (exact copies; only
  generic + all_player exist, in core_common; mp_common / zm_common carry empty ones)
- lua, ui, ui_mp (.luac) <- luafile (103, 3,380): T8 HavokScript bytecode - can be written as is, BO3's runtime likely can't run it
- scripts (.gsc / .csc) <- scriptparsetree (48, 1,169): compiled T8 GSC only (decompiled: github ate47/bo4-source)
- fonticon/*.csv <- fonticon (15, 3)
- streamerhints/*.sth <- streamerhint (100, 24)
- sound/music/*.mus <- sound bank music sets
- leaderboards <- leaderboarddef (45, 63) (BO3's folder only has reset csvs, already exported as string tables)
- glass/*.csv (glass settings) - glasses (47) are per map; needs a map with glass
- grades (.lvi / .lvx colour grading volumes) - BO4 source not found yet (lighting / postfxbundle?)
- not BO4 data: maps (compiled levels), fpsTool, con_restrict, clientscripts_copy, xanim_raw_, sound/templates / zoneconfig /
  loadspec / locale / platform (build settings). Language folders: only English is installed (localizedstrings already)

## Other BO4 pools still not exported (no BO3 folder above)
gesture (18) / gesturetable (19), cgmediatable (23), customizationtable (30/31), sanim (77), lightdescription (78), statuseffect (80),
cinematic_camera / sequence (81/82), postfxbundle (102), renderoverridebundle (105), scriptbundlelist (64), maptable* (89-93),
objective / objectivelist (94/95), tacticalquery (124), hierarchicaltasknetwork (126), ragdoll (127), storagefile (128/129),
ballisticdesc (158), playerroletemplate / characterbodytype / playeroutfit (108-112), rank / prestige tables (134-137), talents (148/149),
store / entitlement / sku (131-144), playlists (119-121), keyvaluepairs (51), physconstraints (1, parked)

## BO4 has an equivalent pool
- physconstraints (1) - LOOKED AT 2026-10-28, parked: BO4 header is 0x40 (name, count +0x10, constraint array +0x28), the
  constraint layout is changed (fields +4..+0x10 vs BO3, extra 0x28 blocks of tag_origin / body between), 298 loaded but almost
  all hash-named and none of BO3's 13 stock constraint names exist in BO4 -> no anchor to place fields; needs a known constraint
- glass (BO4 "glasses", 47) - LOOKED AT 2026-10-28: pool 47 is the per-map Glasses (panes -> GlassDef = BO3 glass.gdf);
  zm_escape and core_frontend have 0 panes, so no GlassDef is loaded - needs a map with breakable glass (not Blackout)
- lightdescription (78)
- sanim (77)
- postfxbundle (102)
- cgmediatable (23)
- maptable (89)
- objective / objectivelist (94 / 95)
- duprenderbundle - BO4 renderoverridebundle (105) may be it, not checked

## BO4 script bundle types (zm_white + common) - exported as JSON only, no BO3 GDT entry yet
- fxcharacterdef, gibcharacterdef, ragdollsettings, vehiclecustomsettings, vehicleriders, turretanims, teamcolorfx
- killstreak, killcam, gamedifficulty, collectible, sentient_events (BO3 sentientevents)
- mpdialog, mpdialog_commander, mpdialog_player, mpdialog_scorestreak, mpdialog_taacom
- weaponcustomsettings (BO3 characterweaponcustomsettings?) - check
- not seen as BO4 bundles yet: botsettings

## No BO4 pool or bundle type of that name (BO3 MP / CP / meta systems)
accolade, accoladelist, aiassassination, ainames, attachmentcosmeticvariant, attackables, bonuszmdata,
charactercustomizationtable, codfuanims, collectiblelist, containers, customizationcolor, cybercomweapon,
doors, emblem, gallery_image, gallery_imagelist, light, maptableentry, medal, medalcase, medalcaseentry, medaltable,
mpbody, player_character, playerbodystyle, playerbodytype, playerhead, playerhelmetstyle, sitrep, trainingsimrating,
trainingsimratinglist, turretweapon

## Not the exporter's job
- xanim - Cordycep -> Cast -> Maya (models are exported now, see Done)
- lensflare - deprecated in BO3 (no stock entries); BO4 klf are exported as .klf files
