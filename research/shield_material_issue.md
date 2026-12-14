# Spectral Shield material issue (PARKED 2026-11-08 - come back to it)

**Symptom (user):** at IDLE, with no spectral vision in use, the BO3 shield doesn't match BO4.
- BO4 idle (user's reference screenshot, "Attuned Spectral Shield"): rusty door frame, clear window, cobwebs. No glow.
- BO3 idle (zm_brutus): a glowing blue "electric" frame around the window, and the view looks teal.

**User's correction:** my reading was wrong. I blamed BO4's render override bundle `rob_shield_window` / spectral vision
(the csc turns it on with the `afterlife_window` clientfield), but the user says both screenshots are idle, so that isn't the
explanation. Start again from the data. Don't assume it's spectral-vision only.

**Data gathered so far (not conclusions):**
- door_view (zhield_spectral_lh gun) materials include two BO4 `lit_emissive` techsets:
  - `hash_548f7c065c09d291`: `mc/lit_emissive#1a0ebdec`, colour `hash_1bc8340e14f0f88d`, glow `hash_1bc82e0e14f0ee5b`, scaleRGB 2048, falloff 0.3
  - `hash_247dfdceafdf8993`: `mc/lit_emissive#0c770819` (a different variant), colour/glow `i_postfx_zm_chaos_temp_c`, tint 0.42 0.70 1,
    scaleRGB 32. Constants 0x120=[0 0 0.004 0.3] 0x130=[3 0.2 0 0] 0x140=[1 2 0 0] 0x160=[32 0.5 0 0]. Constant names not read yet.
- Glass `hash_4d9deb52a3255516`: `mc/lit_transparent#5c678f47` thin film (125 nm, IOR 1.5) -> lit_transparent_plus; thin film dropped.
- spectral_door_view (the turret's gun) uses the same set minus some micro-tile layers.
- Probes: scratchpad doormats*.cs (material list / Export text / constant names via ShaderAnalyzer.Candidates).

## 2026-11-10: hash_247dfdceafdf8993 decoded from its BO4 shader (technique 6) and BO3's compiled shader

**BO4 shader:** no colour map, normal map or lighting; only emissiveMap. Glow = map RGB * tint * map ALPHA * pow(1 - NdotV, 0.5)
* saturate(object constant +36) * 32 * relative HDR. Tint is picked between 4 colours by object constant +40.

**BO3 twin = `emissive_passthrough_transparent_scroll`** ("blend + depth", no base colour). Its compiled PS reads the same per-object
buffer, `shaderConstantSetBuffer` (stride 384, offset 32): `+36 * hdrScale`. +32 is index 2 of 16-byte sets, believed to be scriptVector2
(.y = intensity, .z = tint) - check against stock csc before relying on the name. The techsetdef's cg00 scriptControl is
"Script Simulation (Tools Only)" and the game PS marks it [unused], so a GDT value can't set the in-game level.

**cb0 layout (BO4 view) -> BO3 key:**
[2].xy rotateUVs (0 0), [2].zw scrollUVs (0.004 0.3), [3].xy scaleUVs detailScaleX/Y (3 0.2), [3].zw offsetUVs (0 0),
[4].xy zoomUVs (1 2), [5].x zoomRate (0), [5].y layerDepth (0), [5].zw clampU/V (0 0), [6].x scaleRGB (32), [6].y emissiveFalloff (0.5),
[7].rgb tint, [7].w relativeHDR (1), [8].x invertFalloff (1), [9]/[10]/[11] tints 1-3 (same blue here).
ShaderAnalyzer's "cloakBase" label on [3].x is wrong (it is UV scale). [4].zw (0 0) is an extra BO4 UV oscillation with no BO3 key.

**What we export wrongly today:** opaque `lit_emissive` with colorMap = the chaos map (BO4 has no colour map, hence the solid teal noise),
no UV scale/scroll (BO4 stretches it x3 / x0.2), and a glow that is always on at 32.

**Stage 1 done 2026-11-10:** ShaderAnalyzer.EmissiveOverlay + AddEmissiveOverlaySettings; exactly 1 of 27,092 BO4 materials matches. Installed
entry replaced (backup Desktop\CordycepBO4AssetExporter\backup_2026-11-10_shield_window). Awaiting link + in-game check.

**BO3 needs two values, BO4 uses one:** BO3's PS outputs rgb * alpha with alpha = alphaMap * object +32, glow = object +36 * hdrScale. BO4 reads only
+36 (and +40 tint). So nothing shows in BO3 until +32 and +36 are both non-zero.

**Idle source found 2026-11-10:** zm_weap_spectral_shield.gsc sets clientfield `afterlife_window` = 1 whenever the current weapon is a spectral one
(shield or turret), 0 on destroy / switching away. The csc then plays `rob_shield_window`. So the bundle runs at NORMAL IDLE (user confirmed the wisps frame is idle).
My old "only during spectral vision" claim was wrong; spectral vision is the separate `afterlife_vision_play`.

**rob_shield_window (pool 105, retail layout, no override material):** header +0x30 -> 3 stages of 0x30 (length +0, material +8, numConsts low dword +0x20, params +0x28);
2 constants per stage = 6 records of 0x10 from +0x368 (byte 1 = component count, ptr +8); component entries 0x18 = hdr dword, float key (component 0-3), float value.
Values: stage 0 = (0, .5, .5, 0) and (0, 1, 1, 0); stage 1 = (0, 1, 1, 0) and (x 0, w 0); stage 2 = (x 0, w 0). Read as scriptVector2 = (0, brightness, tint, 0).
Held value taken as y = 1, z = 1. Which of the two records per stage is start vs end is inferred (PostfxConstant has start/end), not proven.

**Stage 3, 2026-11-10: `emissive_passthrough_transparent_scroll_t8` (bo3_t8_types, installed).** User's APE test of the stock type: warped mesh, black instead of transparent.
- Warp = stock VS: displacement = (sines of uv * wind + time * speed) * vertex colour G. The techset now defines flagParams / wind1-3Parms as literal 0 instead of including flag_motion_base, so
  the stock compiled VS stays (cache hit) and every sine is 0. Tools use t8_emissive_passthrough_scroll_vs_tools.hlsl (no flag motion).
- Black = stock PS: alpha = alphaMap * script x, so unlit texels are opaque. New PS takes alpha from the glow's luminance * vertex alpha as BO4 does, tint lerp as BO4.
  Blend: NOT premultiplied (my first build was, and looked too bright with hard edges). BO4's OIT pass (technique 7, line 669) stores rgb * alpha; technique 6 outputs (rgb, alpha) = alpha blend. So state "blend + depth", and the OIT path multiplies by alpha.
  It keeps sampling alphaMap and flickerLookupMap so techset texture positions stay as stock. Fog omitted (view model overlay).
  First build had no "oit" technique and APE drew nothing (it compiled fine). Added Technique("oit") with USE_OIT, writing BO3's OIT buffers as stock does (game limit oitMaxEntries c58.z, tools 9).
- D3DCompile for game and tools: OK; $Globals offsets, s/t slots and game input signature match stock. Not linked yet.
- Exporter: stock type name still drives inputs/keys; GDT writes the _t8 name. Preview cg00 x/y = 1 (HDR, tint); z unused.

**Link confirmed by the user 2026-11-10:** zm_brutus links with the window (emissive_passthrough_transparent_scroll_t8) and the
rune quad (lit_emissive_transparent, colorTint 0, depth 0), plus the core_metal_rusty_m and entity sound impact fixes.

**Material names (parked by the user 2026-11-10):** the shield models' 20+ hash_ materials and most of their images are unnamed.
Brute force tried (scratchpad hashbrute.cs, brute_stems.txt, brute_words.txt / brute_words2.txt): 54 stems (mtl_wpn_t8_zm_esc_shield /
spectral / zhield / afterlife...) x 2 words from 201 and 547-word lists, prefixes "", mc/, i_ and image suffixes - nothing found.
Material hashes include the mc/ prefix. If resumed: max 2 threads, low priority, short chunks (the full-core run BSODed the PC).

**Open:** in game the preview is ignored: needs csc `MapShaderConstant( lcn, 0, "scriptVector2", 0, 1, 1, 0 )` on the player while a spectral weapon is held
(with the _t8 PS x is unused; precedent: _zm_weap_raygun_mark3.csc on the player). Other things to check when fixing: whether BO3's PS uses emissive alpha like BO4; BO3's tint switch
is conditional where BO4 lerps. How many other BO4 materials share this variant is not counted yet.
