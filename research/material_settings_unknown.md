# Material settings we still can't get from BO4

Kept up to date while working out BO4 material constants. The exporter writes the raw BO4 rows of every material as
`// BO4 constants (linear)` comments in its GDT, so the numbers are never lost - only their meaning is missing.

## PAUSED 2026-10-13 - still needs further investigation

Material work stopped here at the user's request (moved on to script bundles). Open items, most useful first:

| What | Notes |
|---|---|
| Weapon camo tables -> BO3 weaponcamo.gdf | Retail layout decoded (see "weapon camos"); export not built. Needs a test weapon whose parts match the table's base materials. |
| Camo masks | camoMaskMap / tintMask / customizeMask, flipbook rows / cols, wobble (wobbleMap, zoom row .zw) not carried over. IX's camo (techset 230069...) still misses its layer-3 tint. |
| Emissive falloff direction | lava camo exports emissiveFalloff 12 + invertFalloff 1 (BO4 = pow(1 - N.V, 12)); looked right to the user, but BO3's invert meaning isn't verified from its shader. |
| Forward-only unnamed technique sets | 498 sets / 1,233 materials - transparent vs emissive needs the pass blend state, not shader code. |
| BO4 GSC 32-bit name hash | Not FNV-1a (any basis / order / final multiply) nor truncated FNV-64. Known pairs (BO4 scripts/zm/ai/zm_ai_brutus.gsc export table, entry = [checksum, offset, name hash, namespace x2, flags]): registerbehaviorscriptfunctions 583ff2ed, on_brutus_killed fc5aa54d, \_\_init\_\_system\_\_ 089f2df9, brutuslockdownstub ebaa334b, smoke_vo 1c5f1086, brutustargetservice d6ac45bb, namespace zm_ai_brutus b19ed8b9. Cracking it would let us read map script values (e.g. PaP camo index). |
| Older open items | Everything under "Still unknown" / "Still open" below (eye, hair_cinematic textures, lit_flag ripple, sky stops, character-customization decals, reticle / hud outline...). |

## How BO4 stores them (for whoever picks this up)

- Material +0x120 = constant buffer size, +0x128 = pointer. Floats, colours **linear** (GDT wants sRGB - exact sRGB curve).
- No names for these values anywhere in retail BO4 (shaders have no RDEF; technique tables only name a few:
  `colorTint`@0x04, `emissiveTint1`@0x70, `colorTint1`@0xA0, `colorTint2`@0xC0, unnamed `hash_da230abb`, `hash_1e846229`).
- The block repeats per pass at 0x100 steps; some types only fill a later copy (lit_transparent: 0x200).
- Layout changes per technique-set **variant** (`type#hash`), e.g. 125 variants of lit_emissive.
- **Best method (2026-10-10): disassemble the variant's shaders.** Shader bytecode (DXBC) is in Cordycep's memory:
  techset +0x28.. = technique pointers, technique +0x38 = pass, pass +0x10 vertex / +0x18 pixel shader struct
  (+0x18 bytecode ptr, +0x20 size). `D3DDisassemble` (d3dcompiler_47.dll, part of Windows) gives readable code. The main
  lit technique (techset +0x58) binds the material buffer as `CB0` starting at **+0x100** (CB0[n] = buffer +0x100 + n*16),
  so what each value does is visible (pow = falloff, multiplies the result = HDR, etc.). No names needed.
- Older method: compile a BO3 test material with unique values, read it with Cordycep's `bo3` handler
  (`load "..\usermaps\zm_brutus\zone\zm_brutus"`), then match the pattern against BO4's materials of that type.
  Materials that exist in both games with real values in BO3 GDTs are the other source (only ~21 found).

## BO3 techsetdefs = the slot / type source of truth (2026-10-12)

BO3's mod tools ship its material type definitions: `share\raw\techsetdefs_stable\<category>\<type>.techsetdef` (+ `include\`).
Each `Texture( "name" ) { image = Image( <gdtKey, $default> ) semantic = "..." }` is one input, and **the input names are
exactly BO4's texture semantics** (colorMapDetail3, mixMap, emissiveMap, transRevealMap, baseColorMap, breakUpMap...).
`float1/2/4`, `Color`, `Bool` blocks name the constants with the GDT keys they read (`x = <glossRangeMin3>`).
`research\bo3_techsetdef_table_generator.cs` turns them (includes, `#if` with PLAT_PC=1 / TOOLSGFX=0, the
`image = Image() { map = <...> }` form, `.image =` overrides) into the exporter's `dictionaries\bo3_material_types.tsv`
(708 types; image semantic -> core semantic / compression from the stock GDT images). Not read at run time.

What it fixed / added in the exporter:

| Change | Materials (22,964 BO4 model materials) |
|---|---|
| Micro-tile **mix map is `alphaRevealMap`** (revealMap; multipleMask on triple mix), not colorMap04 - every earlier micro-tile export had its mask ignored | all micro tile |
| 3-layer micro tile -> `lit_micro_tile_triple_mix(_advanced)`: L3 normal colorMap04, colour colorMap05, gloss colorMap06, spec colorMap07; L3 spec tint key is **colorTint3** | 2,051 |
| BO4 mix levels (`ne cb0[N], (0,1,0,1)`, R = layer 2, G = layer 3; inMin, inMax, outMin, outMax) that change the mix -> `lit_micro_tile_triple_mix_levels_advanced` (levelsInput/OutputMin/Max(1), typed 0-1 like stock; Color Tile cg00/cg01 = each layer's detail scale) | where non-identity |
| breakUpMap with no mix map -> `lit_micro_tile_grime_mix` (breakUpMap = alphaRevealMap) | 18 |
| `baseColor` on lit_micro_tiled -> `lit_micro_tiled_macro_color` (baseColorMap = colorMap00) | 36 |
| trans* maps on lit / skin -> `lit_transition(_fullspec)` / `skin_transition`; meltRevealMap -> `skin_transition_melt` | ~30 |
| revealMap on lit_transparent -> `lit_transparent_reveal`; alpha-tested lit + revealMap -> `lit_alphatest_reveal` | ~40 |
| BO3 lit_emissive's glow is **colorMap00** (emissiveMap), colorMap = albedo (no colour map: glow in both, as the approved eyes) | emissive |
| Variant pick by coverage (`BestVariant`): `_detail` = detail normal, `_plus` = gloss + AO, `_advanced` = + spec mask, `_advanced_fullspec` = + colour spec. Old "lit + detailMap -> lit_plus" was wrong (lit_plus has no detail input) | thousands |
| Spec masks BO4 has no texture for -> `$black_specular` (BO4 writes the 0.04 dielectric; techsetdef default is white) | advanced types |
| **2026-10-20 fix (Col.Maverick's Cordite bullet report):** BO4's 8x8 placeholder textures are NOT all black - spec masks are BC4 white (255 = tint fully on) or black, spec colours BC1 ~56 sRGB (0.04 dielectric). The old rule wrote `$black_specular` for all of them, zeroing the spec tint (white-looking metal in APE). Now the placeholder's first texel is decoded (`PlaceholderLevel`): white -> `$white_specular` / `$white_diffuse` / `$white_gloss`, black -> `$black_specular`, anything else -> the BO4 placeholder image itself (export it from Images). `$black_specular` uses over 6,000 materials: ~590 -> 191 (the remaining ones are genuinely black in BO4). | all types |

**Link test method**: zone lines must be `material,mc/<name>` (model prefix). Without `mc/` the linker asks for world
permutations that aren't in BO3's prebuilt shader cache (`share\assetconvert\shaders` - no HLSL ships) and fails with
"failed to open source file techsetdef_buildshadowmap.hlsl / gbuffer_lit.hlsl" even for working materials. With `mc/`,
all 23 new-type test materials compiled (techset `#e6142445`). Throwaway usermap + temporary source_data GDT + `gdtdb\gdtdb.exe /update`, removed after.

Named constants (2026-10-11): BO4 technique resource records with kind 0x81 are the only constant names - 22 distinct
across all 1,936 loaded technique sets. Matched against every techsetdef name: colorTint, colorTint1/2, glossRange,
**glossRange2** (was hash_1e846229), emissiveTint1, backlightScatterColor, treeCanopyScatterColor; 14 stay unresolved
(not BO3 names). So constants stay a shader-analysis job. Texture find: hash_b6335586 (all eye materials) = **causticMap**
(BO3 eye input "Eye Caustic" - no stock image uses that semantic, so the exporter keeps BO3's default and comments it).

Still without a BO3 slot (no BO3 type takes them): camoMaskMap / glossBodyMap / normalBodyMap (BO4 camo), lit + detailMap
+ spec (no BO3 lit type has both), emissive + 4 detail normals, flickerLookupMap on plain lit_emissive (only BO3's scroll
types have it), BaseColorMap on micro tile mix, skin compress/stretchNormal, unresolved hash_ba68f89f (`_t` images),
hash_3edce059 (`_m` images on lit + detailMap), hair_cinematic's four hashes.

## Decoded (in the exporter)

| Type | Settings | Confirmed by |
|---|---|---|
| lit and most lit-family (`lit_micro_tiled`, `hair`, `skin`, `glass`, `cloth`, `lit_backlit`, decals...) | colorTint (+0x04), normalHeightScale (+0x10), glossRangeMin/Max (+0x14/+0x18); spec variants: specColorTint (+0x14), gloss (+0x20/+0x24) | BO3 tests `lit`, `lit_advanced_fullspec`; shared materials |
| decals with reveal | alphaRevealSoftEdge (+0x1C), alphaRevealRamp (+0x20) | shared materials (t7 decals) |
| lit_transparent | same block, in the copy at +0x200 | BO3 test |
| lit_weapon_camo | normalHeightScale (+0x04), gloss (+0x08/+0x0C), no tint | BO3 test |
| lit_decal_normal, lit_decal_normal_ao | normalHeightScale (+0x04) | BO3 test (`_ao` by identical pattern) |
| lit_decal_diffuse_reveal | colorTint (+0x04), softEdge/ramp/revealScaleX/Y (+0x28..+0x34) | BO3 test |
| lit_emissive#b77a4253 (Brutus eyes) | scaleRGB HDR (+0x120), emissiveFalloff (+0x124), colorTint1 emissive tint (+0x130), emissiveIncompetence (+0x13C), invertFalloff (+0x140), waterRoughness = Depth (+0x148) | **Disassembled pixel shader** (corrected an earlier guess) + in-game colour |

## Shader analysis (in the exporter since 2026-10-10)

`Core\ShaderAnalyzer.cs` disassembles each technique set's pixel shaders when a material is exported (cached per
technique set) and finds the settings by what the shader does with them. Technique k reads the material buffer from
the material's view k (material +0xC0 + k*8 -> +0x40 offset, +0x44 size). Found per variant, so it covers variants
nobody has looked at. These override the fixed layouts above:

| Setting | Shader pattern | Coverage (zm_escape) |
|---|---|---|
| normalHeightScale | `mad cb0, (normal - 0.5), 0.5` | nearly every lit-family material |
| glossRangeMin/Max | `lerp(min, max, gloss map)` then `* 1/17` | lit 10,661 / 11,547; most lit-family types |
| scaleRGB (HDR) | multiplies the glow after the gameplay-intensity switch | lit_emissive 1,929 / 1,987 |
| emissiveFalloff + invertFalloff | `pow(N.V or 1-N.V, x)`, zero check | lit_emissive 1,987 |
| emissiveIncompetence (gameplay intensity) | `movc flag, max(.., cb2[110].x), 1` | lit_emissive 1,978 |
| waterRoughness (depth) | `+ 0.00001` then offsets the glow UVs | lit_emissive 1,978 |
| colorTint1 (emissive tint) | glow texture `* cb0.xyz`, or first stop of the colour ramp | lit_emissive 1,924 |

Cross-check against the fixed layouts: 9,741 gloss values agree; the ~130 that differ are cases where the fixed layout
misread a 1 as the gloss max (the shader shows the real slot). Layered shaders (several gloss / height patterns -
mostly lit_micro_tile_mix) don't take a base value from the shader; their layers are decoded separately (below).

### Micro-tile layers (lit_micro_tile_mix -> lit_micro_tile_blend, 2026-10-10)

`ShaderAnalyzer.DetectLayers` names each texture register from the technique's resource table (technique +0x28,
12-byte records `[0x0101 | reg << 16][count][R_HashString name]`) and gives each setting to the layer whose texture it
feeds: layer 1 = colorMap / specColorMap / glossMap / detailMap1, layer 2 = colorMapDetail2 / specularMapDetail2 /
glossMapDetail2 / detailMap2, layer 3 = the Detail3 / detailMap3 set, mix = mixMap. Register numbers move between
variants, so this only works through the names.

| Setting | Shader pattern | BO3 key (L1 / L2 / L3) | Coverage (4,837 zm_escape materials) |
|---|---|---|---|
| UV scale | `uv * cb0.xy` before the world/mesh `movc` | detailScaleX/Y / detail1ScaleX/Y / detail2ScaleX/Y | 4,821 |
| Rotation | `sincos cb0.x` (radians -> degrees) | uvRotationRate / uvRotationRate1 / uvRotationRate2 | 4,821 |
| World-space UVs | `movc uv, cb0, world, mesh` | useWorldOffsets1 / 2 / 3 | 4,821 |
| Detail normal height | decoded normal (`*1.992188-1`) `* cb0` (component-traced) | detailScaleHeight / 1 / 2 | 4,821 / 4,816 / 2,051 |
| Gloss range | `max-min` then `lerp(min, max, gloss map)` (packed pairs too) | glossRangeMin/Max / Min2/Max2 / Min3/Max3 | 4,277 / 4,277 / 2,046 |
| Albedo tint | `mad(alpha or mask, tint-1, 1)` x colour map | colorTint / colorTint1 / colorTint2 | 4,781 / 4,767 / 2,046 |
| Spec tint | `lerp(0.04, tint, spec map)` | specColorTint / specColorTint1 / specColorTint2 | where the variant has spec maps |
| Mix map scale | `uv * cb0.zw` into the mixMap sample | uScale / vScale | 4,821 |

Keys checked against BO3's test material, stock `mtl_p7_zm_vending_champagne_blast_metal` (_advanced) and stock
`lit_micro_tile_triple_mix(_advanced)` materials (layer 3 keys; L2 gloss / spec maps = colorMap02 / colorMap03).
Values sane across all variants (scales 1-128, rotations mostly 0 / 90 degrees, heights 0-1).

### Per-type settings found from the shaders (2026-10-10, second pass)

Checked against every BO3 type the exporter writes: for each, the settings BO3's stock materials change from the
default (13,584 stock materials) vs what the exporter writes.

| Setting (BO3 key) | Types | How it's found |
|---|---|---|
| Detail normal scale / height: detailScaleX/Y + detailScaleHeight, detail1-3ScaleX/Y + detailScaleHeight1-3 | lit_multidetail_advanced_fullspec_cc, skin, cloth, lit_plus, detail decals, lit_flag | `uv (v1) * cb0` straight before the detail sample; height = decoded normal `mad` with cb0, or (multidetail: a mask picks 1 of 4 normals per branch) `mask channel * cb0` after the sample. Slots detailMap / detailNormal1-4 -> BO3 1-4 (stock BO3 materials). Brutus torso: 12 / 30 / 8 / 8 |
| lit_micro_tiled tiling: detailScaleX/Y, detailScaleHeight, uvRotationRate, useWorldOffsets1 | lit_micro_tiled (571) | Same rotate / scale / world code as a micro-tile layer |
| Named constants: backlightScatterColor, treeCanopyScatterColor, colorTint1 | lit_backlit (158/158), vegetation (102/102), lit_flag | Technique resource records with low byte 0x81 carry the BO3 GDT key's R_HashString + byte offset in the view (only these and colorTint/1/2 are named). lit_transparent_backlit (unnamed): `thickness * cb0.xyz` |
| colorTint / specColorTint | all lit-family | Now from the shader's `lerp(1, tint, alpha)` / `lerp(0.04, tint, spec)` rows (the fixed +0x04 / +0x14 could be another technique's copy or a different setting - lit_backlit's scatter colour). No spec lerp in any technique -> no specColorTint |
| Hair: zFeather, zFeatherDepth, falloffBeginAngle / EndAngle, specColorTint | hair / hair_cinematic (297/304, 342/342) | `if_nz cb0` around the alpha falloff (switch), `cb0 * 0.017453` (angles in degrees), `1 / cb0` with 0 -> 60000 (depth), `saturate(c*0.02+0.04) * cb0` (spec). Values match BO3's stock hair (89/90, 35/65 + depth 40) |
| lit_flag wave: flagSpeed, flagPhase; colorDetailScaleX/Y | lit_flag (66) | Vertex shader `(cb0 phase + time) * cb0 speed`; colorMap00 `uv * cb0` |
| heatmap (thermal image) | all | BO4 thermalHeatmap texture -> heatmap slot ("One Channel" Linear1ch like BO3's IR images; flat placeholder -> $gray_32_one_channel) |
| Type fix | lit + emissiveMap + colorMap | lit_emissive_advanced_fullspec (colour + glow in colorMap00) |
| Glow depth NOT exported (2026-10-10) | lit_emissive* | BO4: glow uv = ((uv*2-1) + depth * (-T.V/N.V, 0 when facing away)) * 0.5 + 0.5. BO3's "Depth" (waterRoughness) scales differently: Brutus' helmet at BO4's 0.02 glowed round the silhouette in APE (the lookup wrapped onto the lamp at grazing angles) and looked right at 0. Left at BO3's default 0 (50 / 53 stock lit_emissive_advanced_fullspec); BO4's value stays in the constant comments. The BO3 scale could be found with a test material if a depth effect is ever needed |

**BO3 compile test (2026-10-10)**: test materials (zz_test_reticle / eye / cloaking / hair / flag, unique value per key,
cgNN_c = 100 + NN*4 + component + 0.25) compiled into zm_brutus and read back with Cordycep's bo3 handler. BO3 material:
+0x160..+0x178 pass structs (0x50: +0x28 constant buffer*, +0x30 size; lit_flag uses +0xA0..), +0x278 techset (its
techniques aren't loaded by Cordycep - no BO3 shaders to compare). The test GDT is kept in brutus_suggested\backup.

| Type | BO3 compiled rows (material part) | BO4 match -> exported |
|---|---|---|
| reticle_dynamic_post_blur | [colorTint2 rgb, cg06_x] [cg00_x (other pass), cg04_x, cg08_x, cg09_x] [colorTint1 rgb, cg00_w] [cg02_w]; colours stored AS TYPED (not linear) | BO4 rows from the noise-scroll row - 1: 0 = [colour, w], 2 = [VS, 1.1, 2, 20], 3 = [colour, w], 4 = [x]; row 1 (pulse amp / speed, scroll u / v) is BO4-only. Same shape, stock-like values (cg04_x 0.85-1.5, cg08_x 1-2, cg09_x 20-100) -> exported, colours copied raw. Probable, not proven (no BO3 shader) |
| cloaking | [-, -, cg03_x, cg03_y] [cg02_x..w] [cg04_x, cg05_x, cg03_z, 0] | BO4 rows 2-4 (from reveal-speed row - 2) - values match stock (64 / 16 / (â€¦, 0.5, 3, 0.0001)) -> exported |
| hair | [normalHeightScale, glossMin, glossMax, waterRefractionAmount] [specColorTint linear] [zFeatherDepth, falloffBeginAngle, falloffEndAngle] | Same rows in BO4 -> waterRefractionAmount = .w of the gloss row (confirms the hair mapping above) |
| lit_flag | VS [flagX, flagY, flagZ, -] + rotation rows; PS [colorTint1 linear], detail 0x40, colour detail 0x90, ripple scale / height [2.7, 1.9] | flagSpeed / flagPhase are NOT in BO3's compiled buffers (BO4's VS uses its row 5 as speed / phase); flagZ / ripple not matched to BO4 yet |
| eye | detailScale [7.25 9.75], [glossMin glossMax 0 cg01_z] [cg02_y cg02_x]; colorTint / height not compiled | BO4's eye is a newer shader (no detail map, different rows) - only cg01_z ~ row2.w lines up; not exported |

Still open:

| What | Notes |
|---|---|
| eye cgNN | BO4 eye shader differs from BO3's; needs BO3's eye shader (Cordycep doesn't load BO3 techniques) |
| lit_flag flagZ, ripple scale / height | BO4 row 5.z (0.8, also used by the PS on the normal) is the candidate for one of them |
| sky_latlong_hdr skyStops | BO4 multiplies by 1/1024; BO3 stock 512 / 724 / 5. Test needs an HDR image |
| translucentShadowOpacity (skin / micro tile) | Not in BO4's buffers |
| Effect `sort`, `noFog` | Render state, not constants |
### Script-driven materials (2026-10-10)

BO4 has no script technique sets (BO3 has 27 `_script` types). Script values come from the model's instance record:
`ld_structured t4[stride 32][instance].8` -> index, `ld_structured t0[stride 384][index]` at bytes 64-84 (the elixir icons
read +68 as a UV offset). All 59 `*_script` materials in zm_escape (elixir icons) read that range, but so do a few others
(hud_outline_model +80 - game driven, 13 unnamed at +64), so the exporter goes by the name: a material named `*_script`
gets BO3's `_script` variant of its type (lit_emissive -> lit_emissive_script, _advanced_fullspec, _plus, scroll,
transparent, reveal / decal reveal / decal emissive / hair reveal). Unnamed technique sets (hash_...) now get the shader-read
settings, and a reveal map makes them lit_decal_reveal (elixir icons -> lit_decal_reveal_script). BO4's revealMap texture ->
alphaRevealMap.

zm_red checked (2026-10-10): mtl_p8_zm_red_statue_spartan_eye_emissive_script is an ordinary lit_emissive (#567e3398, same as its non-script twin). Its glow = saturate(instance +36) * HDR and the tint ramp position = instance +40, so script drives intensity and ramp tint (BO3 lit_emissive_script; the ramp also resembles lit_emissive_5tint_script). Reading instance +36 isn't script-only: Brutus' eyes, the ACOG enemy glow and others read it too (per-object glow), so the name stays the switch. New HDR pattern for these variants (mov_sat intensity, then mul by cb0) -> scaleRGB (spartan eye 64, ACOG 8, rob_skull_grab 4096 - all previously missing). t8_zm_wood_burned_emissive_script isn't in zm_red.

Open: elixir reveal settings (BO4 reveal = pow(vertex alpha, cb0[2].x) window with cb0[1].w, cb0[2].w inverts) not mapped to alphaRevealSoftEdge / Ramp yet.

### Effect HDR mode - useOldHDRScale (2026-10-11)

BO3's effect pixel shader (`effect_simple.hlsl`, compiled binaries in share\assetconvert\shaders\pc\v7 keep their RDEF)
and BO4's effect shader (techset 4b771c6dfc88e293) are the same algorithm: premultiplied output, zFeather, falloff,
desaturation, levels, and glow intensity = `useOldHDRScale ? hdrScale : hdrScale * max(lum(particle colour), relHDRExposure.x)`
(BO3 PS cb0[14].x / BO4 VS cb0[5].x). BO4 `_pb_` materials set the switch (absolute), `_gp_` don't. GDT key =
`useOldHDRScale` (effect techsetdefs); the exporter now writes it (it wrote `emissiveIncompetence`, which effect types
ignore). BO4 also converts colours to a wide gamut (BT.709 -> BT.2020 matrix) before lighting - no BO3 equivalent, hue unchanged.

### Effect materials into BO3 (2026-10-10, footstep FX)

- BO4 emissiveMap -> BO3 **Emissive Mask** = `alphaRevealMap` on emissive effect types (321 BO3 FX use it; mask images
  revealMap / Linear1ch). The linker shows it as the effect's emissiveMap. Now automatic in the exporter.
- BO3 effect colour images must be `effectMap` / sRGB3chAlpha (diffuseMap is refused). Now automatic.
- `_hdr` effects (fire, sparks): colour map is BC6H (DXGI 95, HDR RGB, no alpha) + the "emissiveMap" is the opacity /
  glow shape. Exported as: colour = HDR scaled to its 99.5th-percentile white point (sRGB PNG) with the mask as alpha,
  mask also in the Emissive Mask, type emissive, scaleRGB = white point x 2^-13. The white-point step + alpha merge
  were done by hand for Brutus' footstep - not yet automatic in the exporter (image extraction runs after the GDT).
- BO4 HDR fire textures sit at 7,700-15,500 (peaks 65,504) -> BO4 effect brightness is ~13 stops above BO3 in textures
  too, not only in `_iNN`. BO3's own spark blink (512) vs BO4 i16 suggests ~7 for that one - still the open intensity
  decision.
- bo4images: xpak chunks with compression 0xCF are padding (skip); BC6H decoder added.

## Still unknown - micro tile

| What | Materials | Notes |
|---|---|---|
| ~~3-layer BO4 variants (2,051)~~ | **Solved 2026-10-12** | Now `lit_micro_tile_triple_mix(_advanced)` - the old note ("blends by vertex colour, no mix-map slot") was wrong: its techsetdef reads the mix map from alphaRevealMap (multipleMask). See the techsetdef section. |
| ~~Mix-map levels~~ | **Solved 2026-10-12** | Non-identity levels -> `lit_micro_tile_triple_mix_levels_advanced` (same remap maths). |
| Variants with no gloss maps (e.g. #0175862a) | 536 | Nothing to decode - no gloss texture or range in the shader |
| Tint in ~25 odd variants | ~50 | Blend factor from somewhere else - left as comments |
| Non-mix micro tile with breakUpMap (#cbdfc613) | 16 | No layers - takes the base lit settings |

## Still unknown

| Type / setting | Materials | What we know | What would solve it |
|---|---|---|---|
| ~~lit_emissive emissive block~~ | | **Solved by shader analysis** (see above) - a few dozen materials still miss one value (HDR 58, tint 63) | Look at those variants' shaders |
| reticle_dynamic_post_blur, hud_outline_model, lit_decal_diffuse_reveal | ~390 | No known patterns in their shaders (reveal decal keeps its fixed layout) | Look at their shaders |
| **Emissive flicker** (BO4: lookup row / offset / speed, min / max / power - +0x180/+0x190 on the eyes) | emissive | Shader shows the maths; BO3 GDT key names not looked up yet | Find BO3's flicker keys (flickerLookupMap materials) |
| **Emissive extra tint stops** (+0x150/+0x160/+0x170 on the eyes) | emissive | BO4 lerps between 4 tint colours; BO3 has one tint | BO4-only - keep as comments |
| **hair_cinematic** | 342 | Not tested; BO4 first rows are all zero (values live elsewhere) | BO3 test + pattern search |
| **lit_weapon_camo** other variant | ~36 | Main variant decoded; ~21 have height at +0x14 | Check a few by hand |
| **eye** | 31 | Lone value at +0x04 (not a colour) | BO3 test of `eye` |
| **ShadowTransparency** (lit_transparent) | - | Not in the shader buffer at all in BO3 | Find where BO3 stores it (state bits?) |
| **colorTint alpha** | all | BO4 row 0 is `[?, R, G, B]` - alpha not seen | Unknown |
| ~~FX materials: intensity, desaturation, levels, atlas~~ | | **Done (2026-10-10)**: type from the name (`_em` -> effect_lit_emissive_blend, `_lit`/other -> effect_lit_blend, `_add` -> effect_lit_emissive_add, category Effect, like BO3's FX GDTs); `scaleRGB` from the vertex shader (`max(vertex luminance, cb2[110].x) * HDR`, 814/918); `desaturationAmount` (lerp to luminance, 916/918); levels (`eq row, (0,1,0,1)` - in min/max, out min/max, linear -> 0..255 sRGB, 916/918); atlas rows/columns = material +0x22 / +0x23 (all materials). Checked against BO3 GDTs of shared FX (debris 128 / desat 1 / 4x4, billow levels 80/219/110/243, arc 4x2). | |
| ~~FX translucentShadowOpacity~~ | | **Done**: BO3 test `gfx_mtl_test_fx_emissive` stores sqrt(ShadowTransparency) in the shadow pass (5.5 -> 2.3452); BO4 shadow pass `alpha = 1 - x * cb0` gives it, exported squared. Same test confirmed intensity [0,0,HDR,0], desat, levels rows. effect_lit_emissive_blend doesn't compile falloff angles at all (41/77 found nowhere). | |
| FX **zFeatherDepth, depthMultiplier, falloff angles / colours, alpha reveal soft edge / ramp, eyeOffsetDepth** | ~900 | **BO3 doesn't compile them for effect types** (2026-10-10): test `gfx_mtl_test_fx_a` (effect_lit_emissive_blend with zFeather 1 / 23, falloff 1 / 41 / 77 + colours, depthMultiplier 2.5, eyeOffsetDepth 3.7, reveal 0.43 / 0.81) compiled byte-identical to the plain test - the linker even merged their constant buffers - and none of the values exist anywhere in the compiled material. Every BO3 effect type has one technique variant (#2843f95a), so the options don't pick shaders either. BO3's own materials set them (e.g. falloff on gfx_lightning_bolt_trail_em_scroll_distort_staff_) but they don't reach the game data. So there's nothing in BO3 for BO4's values to map to; BO4's `[0 0 65 85]` row stays a comment. Test materials: source_data\zz_brutus_material_tests.gdt (+ zone lines). | Not found in the shaders yet. `gfx_sam_trail_smoke_em` (BO3 zFeather 20, falloff 0/0) stores `[0 0 65 85]` at +0x20 in every pass copy, but no pixel/vertex shader reads that row - maybe falloff angles used elsewhere (compute / other stage) | Trace other shader stages (gs/hs/ds, compute particle shaders) |
| FX `_pb_` / `_gp_` (gameplay intensity switch) | 814 | Vertex shader: `movc noGameplay, HDR, HDR*max(.., global)` - BO3 effect GDTs have no matching key found | Find BO3's key (if any) |
| FX materials with hashed names | ~?,000 | The BO3 type is picked from the name; unnamed effect materials get the lit type | Better effect-name dictionaries |
| Other remaining lit-family variants that fit neither layout | ~760 | Left as comments | Per-variant checks |

## 2026-10-13: unnamed technique sets typed from their shaders (zm_escape survey of all 30,827 materials)

6,796 non-effect materials sit on technique sets BO4 doesn't name (`hash_...`), so their BO3 type came from textures
only - mostly plain `lit`. Survey harness: scratchpad SurveyMain.cs (run from bin\Release so bo3_material_types.tsv loads).

| Change | Materials |
|---|---|
| **Effect materials with unknown names** on technique sets only effects use (named materials on it >= 90% ei/ / gfx) export as effect materials (`LearnEffectTechsets` -> `effectTechsets`; MainWindow now learns them for material exports too) | 1,067 |
| **Decals**: `ShaderAnalyzer.IsDecal` - the G-buffer technique (k3) writes its alpha into the targets (`mov o0.w, rN.w`; opaque types write 0) or fills only some of the three targets. Every named decal family matches except lit_decal_metallic_fullspec; no named non-decal does. Type = `BestDecalType`: most real textures covered, then which targets BO4 writes (0 albedo, 1 normal, 2 gloss/AO) vs the BO3 type (`Bo3DecalWrites`) | ~4,000 (heli markings -> lit_decal_diffuse, character patches -> lit_decal...) |
| **Fixed gloss** (no gloss map): `mul_sat cb0, 1/17` -> glossRangeMin = Max | decals / lit variants without gloss maps |
| **tintMask** on opaque lit (lerp(1, colorTint, mask.r)) -> `lit_multitint(_plus)` (R channel tint) when the tint isn't white | none in zm_escape (all tint masks were on decals, which take tintMask anyway) |
| hair_cinematic tint: the fixed layout read an empty row as a **black** colorTint - all-zero tints now skipped | 342 |
| reticle / cloaking cgNN rows only kept on those types (BO4's camo shader matched the cloaking pattern) | camo materials |

Still open: forward-only unnamed sets (no k3; 498 sets / 1,233 materials) - transparent vs emissive can't be told from
the shader code (needs the pass blend state); character-customization decals take their colour from instance tints
(game-driven, t7 mask = hash_9a97e4b1); hair_cinematic's four extra textures; ~180 materials with nothing decoded
(hud_outline, lui loaders, sonar - UI / game-driven).

## 2026-10-13: weapon camos (BO4 pool 29 "weaponcamo")

Debug ELF: WeaponCamo { name, WeaponCamoMaterialSet* camoMaterials, numCamoMaterials }, CamoMaterial { numBaseMaterials,
CamoBaseMaterial* (material, mask image), activeChannels, CamoMaterialChannel[4] }, channel { replaceFlags, camoMaterial,
translation, scale, rotation, normalBlend, glossBlend, albedoTint, detailMap, detailHeight, detailScale }
(research\bo4_camo_structs.txt). **Retail** (zm_escape, 77 tables x 398 slots): header 0x30 = XHash, +0x10 slots,
+0x18 count; slot 0x10 = [entries*, count]; entry 0x20 = [Material** bases, GfxImage** masks, channel* (one 0x40 per
base material), u16 numBaseMaterials]; channel 0x40 = +0 camo Material*, +8 translation xy, +0x10 scale xy, +0x18
rotation (radians), +0x1C normalBlend, +0x20 glossBlend, +0x24 tint, +0x28 detail image, +0x30 detail height, +0x34
detail scale xy, +0x3C u16 replace flags (0x0A = normal + gloss, WCM_* enum) + u16.
BO3: weaponcamo.gdf, 75 camos per table (baseIndex), 2 channels (material1_N / material2_N) with up to 10 base materials
+ masks each, one transform per channel, useNormalMap / useGlossMap, detail normal (camo_table_template.gdt).
PaP camos come in 5-slot groups (one per PaP tier): greek 73-77, zod 145-149, **lava 155-159 = Blood of the Dead**
(user-confirmed 2026-10-13), 150-154 unresolved names = IX (Spartan helmet on a Greek sun, blue nebula),
pentagon 160-164, mansion 279-283.

Camo materials (2026-10-13): BO4's forward camo shader = BO3's **lit_emissive_scroll_3layer** (scroll_base / flipbook_base,
THREE_LAYER + USE_CAMO_MAPS). Texture names: hash_c089ac16/15/14 = emissiveMap1/2/3 (layer 1/2/3), 9a97e4b1 =
customizeMask, c0f0bf5f = normalBodyMap, 1b768248 = glossBodyMap, 9783e4cd = wobbleMap (all in bo4_material_semantics.txt).
Per layer (k6 view, lava: rows from +0x150 in 0x40 steps): [angle deg, rotation rate, scroll u, v] [scale x, y, offset
u, v] [zoom min, max, wobble u, v] [zoom rate, parallax depth, clamp u, v]; tints after the samples (layer 1 .xyz + .w
= HDR, layer 2 .yzw of the next row, layer 3 .xyz, its .w = falloff); layers 2 / 3 alpha-blend over layer 1. Exporter:
ShaderAnalyzer.DetectScrollLayers + ApplyScrollLayers (layer 2 / 3 -> cg00-cg07 / gCheckBox00-03 per the techsetdef),
type lit_emissive_scroll_3layer(_plus/_advanced), useAsCamo on camo names. Flipbook rows / cols, wobble and the camo /
tint / customize masks aren't carried over. IX's camo (techset 230069..., with wobbleMap) decodes less fully (no layer 3
tint). Test GDT for APE: source_data\bo4_camo_test.gdt (lava_01-05). Relative HDR: after the falloff the glow is multiplied by
max(luminance(lit surface), cb2[110].x) when cb0[N].x is set (`movc` after `max r, r, cb2[110].x`; lava 0x220.x = 1)
= BO3 emissiveIncompetence (relativeHDR). Without it the glow was absolute (blown out at night, gone in daylight);
with it the user judged the lava camo right in APE (2026-10-13). Layer tints can be written to another register
(mul r6.xzw, r11.xxyz, cb0[18].yyzw) - the detector aligns the swizzle to the write mask.

## 2026-10-12: names from BO3's PS4 debug build (cod_Debug.elf)
- `0xda230abb` = **glossRange**: named constant on 2004 BO4 materials, (min, max). Matches the shader-derived gloss on the
  Brutus materials (0-13 / 0-14 / 0-17); the exporter now uses it first and keeps the shader pattern as fallback (some
  copies are 0 0, e.g. brutus alpha2).
- `0x3c88e73f` = **edgeMap** (texture, 3 uses).
- No other material slot/constant names are in BO3's game binaries (all six builds checked) - shader parameter names
  live in shader binaries, not the executable.
- BO4 MaterialTextureDef +0x1C is a usage bitmask (colorMap 1, normalMap 2, specColorMap 4, glossMap 8, aoMap 16,
  customizeMask 64), not BO3's GfxImageSemantic - image GDT semantics stay slot-based.

## 2026-10-21: micro tile spec tints per layer (Col.Maverick report: detail maps 2 / 3 spec colour wrong or missing)

- Bug: ShaderAnalyzer.WrittenBySample / SampledChannel only searched 160 lines back. 3-layer micro tile shaders sample the
  layer spec maps (specColorMap / specularMapDetail2 / specularMapDetail3) ~170-195 lines before the spec tint lerp
  (`add r, cb0[N], l(-0.04..)` + `mad r, specmap, r, l(0.04..)`), so mt1/mt2/mt3.specTint were lost on 1441 of 1913 triple
  mix materials (and on 2-layer blends): specColorTint1 / colorTint3 fell back to BO3's (193, 194, 194), and layer 1's
  specColorTint often took ANOTHER layer's tint (generic "specColorTint" candidate = layer 3's cb0 row). Window removed
  (the trace stops at the register's last write anyway). Checked: slam grip (cb0[1].yzw / cb0[12] / cb0[13]), Cordite bullet
  base (mc/mtl_wpn_t8_smg_capacity_bullet_base: L1 brass 0.59/0.53/0.35, L2 grey 0.539/0.546/0.546 = BO3's default by
  coincidence, L3 copper 0.59/0.27/0.16), a 2-layer blend (L1 gold 1/0.71/0.28 was given L2's teal).
- Variants #996a796c etc. blend RGB layer spec maps with NO tint (grenade_concussion_glossy_metal): "mtN.specRgb" marker ->
  white tint written. Variant #ad09bfb2 (451 materials) has no spec maps at all (constant 0.04) -> black spec maps, tint
  irrelevant. After the fix: 786 triple mix materials without specColorTint1, all of them no-tint / no-spec-map variants.
- RESOLVED (same day): BO3's triple mix blends exactly like BO4's. BO3's compiled stock shaders are on disk in
  share\assetconvert\shaders\pc\v7 (<source>.hlsl_ps_main_<hash>, plain DXBC with RDEF names; 54 variants of
  gbuffer_micro_tile_triple_mix.hlsl; disassembled with ShaderAnalyzer.Disassemble, scratchpad dxbcdis.cs + annot.ps1):
  albedo = lerp(lerp(c1, c2, mix.R), c3, mix.G) * (1 - same lerp of the spec maps), spec = lerp(lerp(F1, F2, R), F3, G)
  with Fn = lerp(0.04, specColorTint / specColorTint1 / specColorTint2 (GDT colorTint3), specMapN) - so the tint layer
  mapping is right. Cordite bullet mix map: R = point cap + primer (L2 steel), G = nose fan (L3 copper), rest = casing (L1
  brass). The "red middle" was the nose: the old export lost L3's tint (BO3 grey default -> white) and gave L1 the copper.
  research\cordite_bullet_spec_layers.png = the fixed export's spec colour per region.

## 2026-10-21: placeholder textures = BO3's stock images (Cordite export, Garrett / user report)

- BO4's 8x8 "placeholder" textures are BO3's stock "$" images with the same names: all 64 "$" names BO3's source_data /
  techsetdefs use, FNV-hashed, matched 52 BO4 images exactly ($black_color, $color, $color_black_40, $gloss, $specular,
  $spec_simple, $gray_32_one_channel, $identitynormalmap, $normal, $white_*, $black_*, camo bases...). The exporter now
  writes such a texture by that name (Bo3StockImages / IsBo3StockImage) - no image entry, never exported. The old first
  texel rule only knew white / black and referenced the rest by hash (dangling), and mapped $spec_simple to $black_specular.
- BO4 reuses BO3 image names for real art too: 3,066 named from BO3's GDT tokens / texture_assets names (exact hashes),
  1,713 of them used by BO3's own materials (HydraX dump) -> dictionaries\bo3_stock_images.txt, treated as stock
  (e.g. the Cordite's detail maps = i_t7_micro_metal_bare_* as BO3 ships them). +59 i_t8_micro_* by number / suffix.
- Cordite: 425 hash refs -> 80 (44 real textures without a verified name: detail layers, screws / _sig normal + occ).

## 2026-10-21: thin film (iridescence) - Col.Maverick's "thickness map" report

- mtl_wpn_t8_smg_capacity_receiver_black_metal (= hash_de927723b00162b with mc/, exact hash; was missing from the Cordite
  bundle because it was unnamed) has i_wpn_t8_smg_capacity_receiver_base_t in BO4 semantic hash_ba68f89f =
  **thinFilmThicknessMap** (R_HashString exact match). It is NOT backlight scatter: the shader never uses the light. It
  samples the map at uv * scale, multiplies by sat(thickness * 0.0004) * sat(IOR * 0.4), looks up a code-bound 2D table
  (t0) with 1 - N.V and adds the result to the specular colour = thin-film interference (oil / heat-tint / anodized sheen).
  Off unless thickness > 1 and IOR > 0. The colour comes from the engine's table, so there is no "thickness tint" value.
- 1,058 loaded MP materials have the map; ShaderAnalyzer.DetectThinFilm finds the values in all of them (offsets differ
  per shader). Values are physical: 70 nm / 1.47 most common, 675 / 1.45, diamond camo 200 / 2.418 (diamond's IOR).
  Per-layer variant (heli_light_*_pnt_body): thickness * layer switches blended by the mix weights.
- BO4 stores no names for these constants. Export keys (our names): thinFilmThicknessMap (image semantic thicknessMap,
  Linear1ch), thinFilmThickness, thinFilmIOR, thinFilmScaleX/Y, thinFilmLayer1-3. No BO3 type reads them (BO3's
  backlightScatterColor / thicknessMap are only on lit_backlit / fxanim_backlit = foliage SSS); gdtDB accepts them. A
  custom *_t8 material type would need the thin-film table too (BO4's t0 isn't a material texture).
