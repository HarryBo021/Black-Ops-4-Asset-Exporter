# BO4 vs BO3 tonemap / bloom (2026-11-11)

Why the upgraded Ray Gun Mk2-V's muzzle glow card (gfx8_light_artifact_14_em_gp_i16, 65536) is a white ball in BO3
but a coloured glow in BO4.

## The effect values are the same in both engines (proven)

**Exposure** is the same in both. R_SetExposure gives `inv = 1/2^(EV-3)`:
- BO3 stores it at view+0x1D44, BO4 at view+0x4D48.
- Code constant 7, REL_HDR_EXPOSURE, is `(1/inv, inv, 0, 0)` in both, set in R_SetConstantsInViewInfo.
- BO3 enum CodeConstantSourceIndex, BO4 enum MaterialCodeConstant.

**Effect shaders:** BO3 effect_simple (PS) and BO4 techset 4b771c6dfc88e293 (VS) compute the same glow:
- `useOldHDRScale ? hdrScale : hdrScale * max(lum(colour), 1e-4, relHDR.x)`, times the per-particle intensity.
- The output is then times relHDR.y.
- So relative (gp) materials land at about hdrScale in the scene buffer in both engines.

**BO4 FX_GenSpriteVerts:** `pow(2, elem.hdrScale) * (elem.useOldHDRScale ? 1 : intensity)`.
- Retail element +0x244 holds the stops: 16 on the glow card.
- BO4 really draws it at 65536.

**BO4-only:** the glow is also times a structured-buffer RGBA (t0) holding team tints (CG_SetFXTeamTints);
otherwise it is white.

## Post-process differs

### BO3: rgp bloomApplyLUT = shader cache `bloom_bloom_apply_lut`
1. `scene * exposure(v1.x) + 0.00873` -> log -> `*0.0727+0.598` -> 5th-order polynomial, saturated, per channel.
   This is the fixed filmic curve.
2. Screen blend with t0 / 256.
3. `+ t4 * 2^-15`, the bloom, added AFTER the tonemap, then saturated.
4. 3D LUT (t1).

Result: per-channel clipping, so a hot yellow goes white; the bloom halo is added on top of the tonemapped image.

### BO4: RB_FxBloomAndColorGrade draws rgp+0x207A0 bloomColorGradeLUT3D = material `bloom_colorgrade_lut3d`
(techset hash_6b39e6097ce554d7)
1. `scene(t2) + bloom(t3)`: the bloom is added in linear HDR BEFORE the tonemap.
2. `*0.01`. If any channel is > 0.875, per channel above 87.5: `0.875 + 0.125*(1-exp(10.0989 - 0.1154*x))`.
   This is a soft highlight roll-off.
3. Screen blend with t0 * 0.01.
4. PQ / ST.2084 encode, then the 3D LUT (t1).
5. The LUT is built each frame by compute shaders:
   - RB_computeToneMapLUTS (rgp+0x20FD0, createToneMapLUTS_cs)
   - RB_computeColorGradeLUT3D (rgp+0x21010 / +0x21018)
   - Their inputs come from the map's lighting / colour grading.

BO4 still ships `bloom_apply_lut` (the same polynomial as BO3, plus a Rec.709 -> sRGB step), but the bloom function
uses the LUT3D path.

## BO4 tonemap = BT.2390 EETF in ICtCp (create_tonemap_luts_compute, compute pool 7)
Input: 32^3 LUT coordinate = PQ code. Steps:
1. PQ -> nits -> LMS (0.4121/0.5239/0.0640 ...) -> PQ.
2. I = 0.5 (L'+M'); Ct and Cp from the 1.6138/-3.3235/1.7097 and 4.3782/-4.2456/-0.1326 rows.
3. BT.2390 Hermite knee on I only:
   - KS = 1.5 * PQ(maxLum) - 0.5
   - E3 = E2 + PQ(minLum) * (1-E2)^4
4. Ct and Cp are scaled by min(I'/I, I/I') (keeps saturation and hue).
5. Back to LMS -> nits -> Rec.2020 (3.4366/-2.5065/0.0698 ...).
6. SDR (cb8[1].x == 0): (rgb - cb8[0].z) / (cb8[0].w - cb8[0].z), Rec.709 OETF (4.5 / 1.0993*x^0.45 - 0.0993),
   then the colour-grade LUT t0 -> u1.
- cb8[0..2] = code constants 0x52/0x53/0x54 (POSTFX_CONTROLB/C/D), from the compute set's argument table at
  set+0x70 (12-byte entries: 06 03 dest | 10 00 08 00 | idx 00 00 01).
- cb8[0].y = target max nits, .x = target min nits, .z/.w = output black / white.
- Defaults (R_RegisterDvars): r_minLumSDR 0 (0..1), r_maxLumSDR 100 (100..500), r_paperWhite 200 (80..500,
  "SDR paperWhite nits value"), r_maxLumHDR 1000 (100..10000). r_updateToneMapLUT forces a rebuild.
- Scene scale: the colour-grade PS feeds (scene+bloom)*0.01 into PQ, so scene buffer 1.0 = 100 nits = SDR max.

## Why gp glows blow up inside BO3 probe volumes (2026-11-12)
BO3 effect_simple PS (e.g. ps_main_4HJOOKST6LY5XF5BZNBFB6EOUN), relative mode:
    dp3 r0.y, v1.xyz, (0.299, 0.587, 0.114)    <- v1 = the particle's LIT colour (colour x lighting incl. probes)
    max r0.y, r0.y, 0.0001
    max r0.y, r0.y, cb1[85].x                  <- relHDRExposure.x
    mul r0.y, r0.y, cb0[12].x                  <- hdrScale
    movc r0.y, cb0[14].x (useOldHDRScale), hdrScale, r0.y
    glow = v2 * mask * r0.y ... + v1
BO4 techset 4b771c VS: the same max(lum, relHDR.x) uses VS input v1 = the RAW particle colour.
- **BO3:** gp glow = hdrScale * max(lum(lit) * relHDR.y, 1). In a bright probe the lit colour pushes it far up.
- **BO4:** lum(colour) <= 1 <= relHDR.x, so the glow is constant.
- **Evidence:** the user saw the upgraded Mk2-V glow card fine outdoors and in fog, and blown up only inside the
  probe volume.

**Fix idea (DLL):** for every BO3 effect PS blob with that dp3 immediate (0.299, 0.587, 0.114) next to
relHDRExposure, zero the three weights. Then lum = 0 and max -> relHDR.x, which is BO4's result for colours <= 1.
Fix the DXBC checksum, create the patched PS on the render thread, and swap via the PSSetShader hook (header:
blob-0x18 = ID3D11PixelShader*).

## The Mk2-V "ball": what was actually found (2026-11-13)
- **CORRECTED by the user 2026-12-09: the Mk2-V effect WAS drawn outside, just without the huge glow. So portal culling does not explain "ball inside, not outside"; the pbg_box bloom boxes do fit (see bo4-bloom-cap).**
- **Indoor-only:** the upgraded muzzle effect (hash_39fbf4ea1af51945) has efPortalledBoundingBox (FX_EFFECT_BBOX_PORTALLED,
  Umbra query in R_UpdatePortalledEffects). Outside the user's map culls it, so the card isn't drawn there at all.
  Probe / fog / light / exposure / bloom / draw-with-viewmodel tests were all side effects of that.
- **Sprites are compute sprites:** FX_GenSpriteVerts fills HLSL::FxComputeSprite_Data and FxComputeRender_Add packs it.
  The shading is in the **oit_apply compute shader** (BO3 share\assetconvert\shaders\pc\v7\oit_apply*, BO4 pool 7
  oit_apply / oit_apply_ship), not effect_simple. So turning OIT off doesn't bypass it.
- Both engines: Data.hdrScale = BO4 2^elem(+0x244) x intensity, BO3 elem(+0x240, linear) x intensity. BO3 packs it
  with f32tof16 (clamps to 65504); BO4 packs a full float. Both are equal in practice.
- **BO4-only, in oit_apply:** the glow is multiplied by a per-sprite half3 from FxComputeSprite_ExtraPack +12, the
  element's retail **+0x208 RGB glow tint**. Only sprite types 0-4 carry it. It follows the material: 1 default,
  0.0212 on *_hdr sparks/fire, (0.1798 0.2932 0.575) on light_phosphorous / light_artifact cards, 0 on distortion /
  spec / mask materials (unused). Applying it fixed the base Mk2-V muzzle in game (yellow, small white core = BO4).
- **BO4-only:** the relative term max(lum, relHDR.x) uses the sprite's RAW colour. BO3 uses the LIT colour
  (lighting x colour), so BO3 is brighter for relative (gp) glows in lit areas.
- Checked equal: .efx size (converter passes 0.5 = half size), intensity (+0x20, StopsToIntensity at convert),
  dissolve (1/d), zFeather (1/z), spawn / bolt / hide-bolted rules, draw-pass filters.

## Matching BO4 in BO3 (DLL)
1. Hook D3D11 CreatePixelShader / PSSetShader. When BO3 binds its bloom_bloom_apply_lut PS, bind a replacement
   that does BO4's maths.
2. Bloom: the replacement has to add BO3's bloom texture in linear space before the tonemap, at the right scale.
   BO3's t4 is pre-scaled for after-tonemap use (`* 2^-15`).
3. The tonemap LUT: bake BO4's createToneMapLUTS_cs + colour-grade LUT3D output offline. This needs those compute
   shaders' code plus a BO4 map's tonemap settings. Ship it as a 3D texture the DLL binds.
4. Open question: BO3's own colour LUT (t1, per-map vision / grading) has to be kept or combined.

Shader dumps: scratchpad bo3_bloom.txt, bo4postmats2.txt. Tools: bo4postmats.cs, dxdis.cs, dwarfconst.cs.

## oit_apply: BO4 fades the glow once more (2026-11-13) - patched in t8_tonemap.dll
Comparing BO3's oit_apply glow block with BO4's (normal path, every permutation, retail oit_apply / _ship / _debug):
- BO3: glow = tex.rgb x (a)^2 x colour x hdr x emissiveMask, a = fade x alpha (alpha = dissolved alpha when alphaDissolve != 1,
  per pixel: saturate((alpha + tex.a - 1) / d); fade = depth feather x distance fades).
- BO4: the same x lerp(2^-17, 1, a) once more -> a^3. Constants 0x37000000 / 0x3F7FFF80 (1 - 2^-17).
- Texture alpha is NOT a glow factor in either engine (tex.rgb only; tex.a goes to dissolve and coverage). The Mk2-V card
  fxt8_light_artifact_14 has linear rgb ~= alpha, white; installed PNG == BO4 decode (no unpremultiply), both sRGB.
- Mk2-V card: alpha 0.698, alphaDissolve 0.392 -> D = saturate(2.55 (tex.a - 0.302)); BO3 D^2 vs BO4 D^3 = 2-4x dimmer
  rings, more with feather. Impact effect (hash_5b9391c35d70815e, _pb_ cards) shows the same ball for the same reason.
- BO4 relative term uses the raw particle colour; BO3 the lit colour (also patched).
- BO4 bit 30 of the packed uv word (r26.x) selects a second path (colour from mask x packed 10:10:10, glow a^2); the
  debug ELF's DataPack has emissiveMask at bit 30 / maskTexture bit 31 of a different word (older layout).
DLL patch (t8_tonemap.cpp, PatchOit): after "ubfe T,1,30,F / if_nz T / mul A,A,S / ushr T,F,31" insert
"mad T,A,1-2^-17,2^-17 / mul A,A,T"; the luminance dp3 reads the RAW register from the following
"mad LIT.xyz, RAW, G, LIT". DXBC checksum = MD5 variant (verified on all 36 stock blobs). 24 of 36 permutations have
the glow block (2 sites each = 48). WARP creates every patched blob; C++ and C# patchers byte-identical.
Offline tool: scratchpad oitpatch.cs. A/B: t8_oit_off.txt next to the DLL.

## BO3 exposure clamp (R_UpdateExposureValue, debug ELF)
lum = clamp(probeExposure(GfxExposureGrid) x 2^evcmp, 0.18 x 2^(evmin-3), 0.18 x 2^(evmax-3)), 8-frame average,
EV = log2(avg / 0.18) + 3, relHDR = 2^(EV-3). evcmp/evmin/evmax = GfxGlobalLightSettings (SSI bank, +0x68/+0x6C/+0x70),
overridden by exposure volumes (GfxExposureVolume evmin/evmax/evcmp u16 = v/1024 - 32). SSI "ev" is not read here.
2026-11-13 test (ev 3, evmin 0, evmax 0.5, compiled + linked) still ran at EV 3.24-3.39: the new clamp didn't reach the
game - unexplained, parked (SSI restored).

## Why 65536 is a giant sun in BO3 (2026-12-08): BO4 caps the bloom source, BO3 doesn't
Both read from shader code. Dumps, simulation and the .ff reader are in research\bloom_2026-12-08.
- BO4 bloom_downsample_cs (pool 7): Karis average (5 taps) -> L x max(L - 1.5, 0) / L -> y = L / 100; y > 0.5: y = 0.5 + 0.5 x (1 - 1 / (1 + 2 (y - 0.5))).
  So no pixel adds more than 100 to the bloom (64 -> 61, 256 -> 90, 65536 -> 100). Its output matrix row (85.53, 220.56, 19.25)
  is undone exactly by bloom_blur_mip_y_l1 (0.01 / each), so this pass feeds that chain. BO4 has no downsample_l0 / l1 materials any more.
- BO3 bloom_downsample_l1: Karis average, then (x s / 0.18)^p x 0.18 with NO upper limit. Result x / (1 + x), gamma, screen-blended
  over the tonemapped image.
- zm_brutus.ff (unpacked): the map has three pbg_box entities with USE_BLOOM, bloom_lvi zm_factory, bloom_mix 1 (NOT a default, corrected by the user 2026-12-08; spawnflags 8447 = bloom + all banks / light states only). Exactly 3 blocks in the .ff, no other; the fallback outside the boxes is unknown (not found in the .ff). Values: s 1.1345, highlight p = 1 / 1.3236, level weights
  0.053 / 0.106 / 0.213 / 0.319 / 0.425, radii 6..96. GfxVBLOOMGPU = 18 vec4 + name[32]. In .lvi: BLOOMGPU> + 5 bytes.
- Simulated (lit disc 28 px at 1080p; my own blur kernel and card size, so approximate): radius above 50% brightness by scaleRGB:
  16 -> 24 px, 64 -> 28, 256 -> 28, 1024 -> 40, 4096 -> 68, 65536 -> 128. With BO4's cap put into BO3's chain 65536 -> 60.
  BO4's own blur / mixing was not simulated.
- Fits the in-game history: the Mk2-V card 16 fine / 65536 sun; small ribbon values right raw and too dim at /4096;
  November's oit_apply + tonemap DLL didn't help because it kept BO3's uncapped bloom.
- So /4096 only happens to land well for 65536 (-> 16). It is wrong for small values (64 -> 0.016).
- NOT confirmed in game yet. Not settled: absolute (_pb_) materials below i16 (depend on BO4's exposure), tracers (raw 8192 looked right).

## CONFIRMED and built, 2026-12-09
- Cause proven both ways in game: bloom volume on / off (pbg_box), and the limit on / off live (t8_bloom.dll, t8_bloom_off.txt).
- Exporter: Settings > "Use BO4's real effect brightness (needs t8_bloom)", default ON (CordycepSettings.RealEffectBrightness, AddEffectSettings).
  - relative (useOldHDRScale 0): on = BO4's value; off = v <= 50 ? v : 100(1 - 25/v), after the HDR white point for _hdr ones.
  - absolute (useOldHDRScale 1): /4096 in both modes. Both engines multiply these by 2^-(EV-3) and BO4 meters EV, so it is the exposure gap, not the
    bloom. Evidence is still the 2026-10-11 footage match (2^-9 blown out, 2^-12 matched) in one map.
  - tracers: BO4's value in both modes. The separate ribbon rule is gone (real mode gives ribbons BO4's value anyway).
- Stock check: shared relative materials in BO3's texture_assets\gfx.gdt: 28 of 41 identical to BO4, the rest 0.25x - 64x (retuned by Treyarch).

## _pb_ too, 2026-12-09 (supersedes "absolute: /4096 in both modes" above)
- The normal Ray Gun's _pb_ parts at 65536 looked "much closer", then "looks good" (map EV locked 3-3.5, t8_bloom on). User: raw BO4 intensity for ALL materials.
- Exporter: real mode = BO4's value for every effect material; native mode = the limit formula for every one except tracers (untested on absolute ones).
- _hdr materials: raw x texture white point (was /4096 of that).

## Final rule (2026-12-09, confirmed in game)
Relative effect materials (_gp_, useOldHDRScale 0): BO4's raw scaleRGB, with BO4's bloom limit (t8_bloom.dll) and BO4's tonemap (t8_tonemap.dll) in BO3. Absolute ones (_pb_ / HDR, useOldHDRScale 1): BO4's value / 256. BO4 scales absolute materials by its scene exposure and BO3 doesn't; at the raw value Brutus' spawn smoke was a solid white cloud with sprite edges showing. /256 matches Treyarch's own conversion of the materials both games ship (BO4 absolute 65536 -> BO3 256: gfx_fire_flame_base_1/2_anim_em, gfx_exp_alpha_anim_em, gfx_exp_billow_md_anim_em, gfx_fire_flicker_base_1_anim_em). Treyarch's BO3 effect GDTs never use useOldHDRScale 1. BO4's _iNN name suffix = scaleRGB 2^NN exactly (pb_i05 = 32, pb_i08 = 256, pb_i16 = 65536).
