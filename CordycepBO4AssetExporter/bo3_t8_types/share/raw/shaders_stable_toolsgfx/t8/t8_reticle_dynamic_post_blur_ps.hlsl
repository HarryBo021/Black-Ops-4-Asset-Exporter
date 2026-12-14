// reticle_dynamic_post_blur_t8 - pixel shader (Black Ops 4 Asset Exporter).
//
// BO3's reticle_dynamic_post_blur maps the reticle texture by screen projection: uv = 0.5 +- sin(angle off the scope axis) *
// Color_Map_Scale (cg00_x). BO4's mesh-UV variant of the same technique (#c78950f1 - the T8 sniper scopes) samples it at the
// reticle mesh's own UVs: its vertex shader packs mesh uv + projected uv * 0.0001. So a reticle texture that draws the lens edge
// (the Mini14's dark ring in its blue channel) sits on the scope's housing in BO4 but at a Color_Map_Scale-dependent size in BO3.
// This is BO3's own compiled pixel shader with that one change; BO3's vertex shaders (mc/ and mcs/) are used as they are - they
// already pass the mesh UV (TEXCOORD0) beside the projected one (TEXCOORD1).
// APE: BO3 ships no tools build of this shader and APE doesn't draw reticles - the techset keeps the stock pixel shader there.

#include "t8/t8_reticle_dynamic_post_blur_game.h"