BO3 mod tools files for the Black Ops 4 Asset Exporter
======================================================

Some BO4 materials have no BO3 material type that draws them the same way, so the exporter writes them with extra
types named *_t8. Exports that use them only link once these files are in your BO3.

INSTALL (all types at once)
  Copy the share, source_data and texture_assets folders into your BO3 root. They only add files - nothing stock is
  replaced. Then open APE (or run gdtdb\gdtdb.exe /update).
  deffiles\weaponcamo.awi is different: it REPLACES BO3's stock one (raises the base materials per camo from 10 to 32 -
  BO4 guns need more). Back up your deffiles\weaponcamo.awi before copying it.

UPDATING FROM AN OLDER COPY
  APE doesn't notice changed shader source. Close APE, delete this type's folders in
  share\assetconvert\ToolsGfx\shaders_modtools\v14\f8\ (the ones named t8_...hlsl - they only hold these types' compiled
  shaders) and reopen APE. The game build is compiled again when you link.


lit_micro_tile_triple_mix_advanced_t8 - BO4 thin film
-----------------------------------------------------
BO3's lit_micro_tile_triple_mix_advanced with two things BO4's lit_micro_tile_mix does that BO3's doesn't:

  - Thin-film interference (the "_t" textures, BO4 semantic thinFilmThicknessMap): an iridescent oil / heat-tint
    sheen. BO4's shader: thickness map * sat(thickness * 0.0004) * sat(IOR * 0.4) and 1 - N.V look up BO4's own
    interference table ($thinfilm_lookup, included), added to the specular colour.
  - Layer 3 gloss from its gloss map (Detail Maps3 > Gloss Map) between glossRangeMin3 / Max3. BO3's stock shader
    ignores that map and uses glossRangeMax3 as a flat value.

Everything else is BO3's own shader, rebuilt from the mod tools' compiled one (same inputs, same G-buffer output).

Files: share\raw\techsetdefs_stable\geometry_advanced\lit_micro_tile_triple_mix_advanced_t8.techsetdef (+ _toolsgfx copy),
       share\raw\shaders_stable\t8\t8_gbuffer_micro_tile_* and t8_tools_common.h (+ the same in shaders_stable_toolsgfx\t8),
       source_data\t8_material_types.gdt ($thinfilm_lookup image), texture_assets\t8\thinfilm_lookup.png

Use: Geometry Advanced > lit_micro_tile_triple_mix_advanced_t8 (prefixes mc/ and mcs/ - models). All the stock triple
mix keys work as before. The thin film is in APE's "Thin Film (BO4)" group. BO3's material.awi only allows its own keys,
so the values sit in spare generic ones:
    cg28_x  film thickness in nm (0 = off)          cg28_y  film IOR
    cg28_z / cg28_w  thickness map scale X / Y      colorMap08  thickness map (the BO4 "_t" image)
    cg29_x / y / z  layer 1 / 2 / 3 on (1) or off (0) - BO4 can limit the film to some micro-tile layers
The thickness map image should use semantic thicknessMap (Linear1ch), as the exporter's Images export writes it.

Notes: supports BO3's "gbuffer motion vector" technique (motion blur / TAA) like the stock shader. The thickness map
uses the mesh UVs * cg28_z/w (BO4's most common setup; a few BO4 materials tile it with a micro-tile layer's UVs).


lit_micro_tile_triple_mix_fullspec_t8 - triple mix with colour spec maps
-----------------------------------------------------------------------
The same as lit_micro_tile_triple_mix_advanced_t8 (same keys, thin film included), but the three layers' spec maps are
colours (semantic specularMap) instead of masks, as in BO4's micro-tile variant the Mk2 weapon parts use (e.g. the
Vanguard and flechette Mk2s): the colour spec maps are blended by the mix map as they are, with no spec tint, and don't
darken the albedo. BO3 has no colour-spec triple mix of its own (its 2-layer one, lit_micro_tile_mix_fullspec, is stock).

Files: share\raw\techsetdefs_stable\geometry_advanced\lit_micro_tile_triple_mix_fullspec_t8.techsetdef (+ _toolsgfx copy),
       share\raw\shaders_stable\t8\t8_gbuffer_micro_tile_triple_mix_fullspec_ps.hlsl (+ shaders_stable_toolsgfx\t8) - it
       uses the triple mix _t8 pixel shader above, so install that type's files too (copying everything does).
Use: Geometry Advanced > lit_micro_tile_triple_mix_fullspec_t8 (prefixes mc/ and mcs/). The spec tint keys aren't used.


emissive_passthrough_transparent_scroll_t8 - BO4 glow overlay
-------------------------------------------------------------
BO3's emissive_passthrough_transparent_scroll drawn the way BO4's script-driven glow overlay is (e.g. the Spectral Shield's
window, which the exporter finds from BO4's own shader). Same GDT keys as the stock type. What differs from stock:

  - The glow is see-through where it's dark: alpha comes from the glow's brightness * the mesh's vertex alpha, as BO4's.
    BO3's stock type draws unlit texels as opaque black.
  - No vertex motion. BO3's stock type bends the mesh by its flag / wind settings (by vertex colour green); BO4's has none.
    The game keeps BO3's own vertex shader with those settings held at zero.
  - Script tint blends between the four tint states, as BO4's.
  - No distance fog (it's made for close-up view model overlays).

Files: share\raw\techsetdefs_stable\specialty\emissive_passthrough_transparent_scroll_t8.techsetdef (+ _toolsgfx copy),
       share\raw\shaders_stable\t8\t8_emissive_passthrough_scroll_ps.hlsl, t8_emissive_passthrough_scroll_vs_tools.hlsl,
       t8_tools_common.h (+ the same in shaders_stable_toolsgfx\t8)

Use: Specialty > emissive_passthrough_transparent_scroll_t8 (prefixes mc/, mcs/, wc/).
The brightness is driven by script, as in BO4 - nothing shows in game until a script sets it:
    in game:  self MapShaderConstant( localClientNum, 0, "scriptVector2", 0, <brightness 0-1>, <tint state 0-3>, 0 );
              (client script, on the entity that draws the material - for a weapon, the player)
    in APE:   Script Simulation (Tools Only) > ScriptProxy: HDR Scale = brightness, Tint = tint state (the exporter fills
              them with BO4's own idle values; the third box isn't used)
  The Spectral Shield's window: BO4 turns its glow on (brightness 1, tint 1) whenever a spectral weapon is held.


lit_emissive_transparent_advanced_fullspec_t8 - see-through glow with a colour spec map
---------------------------------------------------------------------------------------
BO3's lit_emissive_transparent_advanced (see-through glow) with a COLOUR spec map (semantic specularMap) instead of a spec
mask, as BO4's see-through lit_emissive variants have (e.g. the Vanguard scope lenses). BO3 only has a colour spec on the
opaque glow (lit_emissive_advanced_fullspec), so the same spec image couldn't be used by both before ("mismatched usage").

The pixel shader is BO3's own compiled lit_emissive_transparent_advanced shader (game and APE builds, normal and OIT),
decompiled and checked against the original (same inputs, outputs, texture slots and constants). The only change is the
spec, made the way BO3's own fullspec build of this shader does it: the map's colour is the reflectance, no spec tint, no
albedo darkening. The vertex shader is BO3's own.

Files: share\raw\techsetdefs_stable\geometry_advanced\lit_emissive_transparent_advanced_fullspec_t8.techsetdef (+ _toolsgfx copy),
       share\raw\shaders_stable\t8\t8_lit_emissive_transparent_fullspec_* (5 files, + the same in shaders_stable_toolsgfx\t8)
Use: Geometry Advanced > lit_emissive_transparent_advanced_fullspec_t8 (prefixes mc/ and mcs/ - models). The same keys as
lit_emissive_transparent_advanced, without Spec Color (the map is the colour).
Note: BO3's debug views of material channels (developer render options) aren't reproduced in this shader.


reticle_dynamic_post_blur_t8 - scope reticle mapped by the mesh's UVs
--------------------------------------------------------------------
BO3's reticle_dynamic_post_blur projects the reticle texture onto the view (uv = 0.5 +- sin(angle off the scope axis) *
Color_Map_Scale). BO4's variant on most T8 sniper scopes maps it by the reticle mesh's own UVs instead (its vertex shader keeps
the projection only * 0.0001). A reticle texture that draws the lens edge (e.g. the Mini14's dark ring) then sits on the scope
housing in BO4, but at a size that depends on Color_Map_Scale in BO3. This type samples at the mesh UV exactly as BO4 does.

The pixel shader is BO3's own compiled reticle_dynamic_post_blur shader, decompiled, with that one change (same inputs, outputs,
slots and constants). The vertex shaders are BO3's own. BO3 has no APE build of this shader (APE doesn't draw reticles), so APE
behaves as with the stock type.

Files: share\raw\techsetdefs_stable\weapons\reticle_dynamic_post_blur_t8.techsetdef (+ _toolsgfx copy),
       share\raw\shaders_stable\t8\t8_reticle_dynamic_post_blur_* (2 files, + the same in shaders_stable_toolsgfx\t8)
Use: Weapons > reticle_dynamic_post_blur_t8 (prefixes mc/ and mcs/). The same keys as reticle_dynamic_post_blur;
Color_Map_Scale (cg00_x) no longer moves the texture (as in BO4).


CREDITS
  Built with BO3 shader research by Blakintosh (github.com/Blakintosh/bo3-shaders, MIT - the tools header's structures
  are his) and olie304 (github.com/olie304/BO3-Shader-Research) as reference. Decompiled with t7kb (McReaper's t7_dxbc).
