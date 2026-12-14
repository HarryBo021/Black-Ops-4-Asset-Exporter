// lit_emissive_transparent_advanced_fullspec_t8 - pixel shader (Black Ops 4 Asset Exporter).
//
// BO3's lit_emissive_transparent_advanced (see-through glow, alpha blended / OIT) with a COLOUR spec map: BO4's see-through
// lit_emissive variants read their spec map as RGB (e.g. the Vanguard scope lens, i_wpn_t8_sniper_vanguard_scope_p8_s - the
// same image BO3's opaque lit_emissive_advanced_fullspec takes on the Power Semi lens), but BO3 only has that type with a
// spec MASK, and BO3's shader sources aren't in the mod tools, so no techsetdef alone can make the combination.
//
// Each body is BO3's own compiled program for lit_emissive_transparent_advanced, decompiled (t7kb shader decompile, McReaper's
// t7_dxbc), recompiled and checked against the stock binary: identical input / output signature, resource slots and $Globals
// offsets. The one change is the spec block, made exactly as BO3's own USE_COLOR_SPEC build of this source
// (lit_emissive_advanced_fullspec vs lit_emissive_advanced) differs: the map's RGB is the reflectance, no specColorTint, no
// albedo darkening. The vertex shader stays BO3's own (the techset's source and defines are the stock type's - a cache hit).
//
// Prefixes mc/ mcs/ only: wc/ models feed a different input layout (vertex colour) that this shader doesn't take.
// The debug-view builds of the stock shader (material debug overrides) aren't reproduced: every permutation uses these bodies.

#if TOOLSGFX
#if USE_OIT
#include "t8/t8_lit_emissive_transparent_fullspec_tools_oit.h"
#else
#include "t8/t8_lit_emissive_transparent_fullspec_tools_lit.h"
#endif
#else
#if USE_OIT
#include "t8/t8_lit_emissive_transparent_fullspec_oit.h"
#else
#include "t8/t8_lit_emissive_transparent_fullspec_lit.h"
#endif
#endif
