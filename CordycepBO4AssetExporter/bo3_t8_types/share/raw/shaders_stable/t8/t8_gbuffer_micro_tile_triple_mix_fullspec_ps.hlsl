// lit_micro_tile_triple_mix_fullspec_t8 - gbuffer pixel shader (Black Ops 4 Asset Exporter): the triple mix _t8 pixel shader with
// colour spec maps (BO4's lit_micro_tile_mix #996a796c, e.g. the Vanguard / flechette Mk2 parts). The define lives here, not on the
// technique, so the game build keeps hitting BO3's prebuilt vertex shader.
#define USE_COLOR_SPEC 1
#include "t8/t8_gbuffer_micro_tile_triple_mix_ps.hlsl"
