// lit_micro_tile_triple_mix_advanced_t8 - gbuffer pixel shader (Black Ops 4 Asset Exporter).
//
// BO3's own lit_micro_tile_triple_mix_advanced gbuffer pixel shader, rebuilt instruction by instruction from the mod
// tools' compiled gbuffer_micro_tile_triple_mix.hlsl (share\assetconvert\shaders\pc\v7, game build: USE_WORLD_TILE_OFFSET,
// USE_TRIPLE_MIX, skinned models), with what BO4's lit_micro_tile_mix adds:
//   - layer 3 gloss from glossMapDetail3 between glossRange3 min / max (BO3's shader only uses glossRange3.y)
//   - thin-film interference: the film thickness map (thinFilmThicknessMap, mesh UVs * thinFilmScale) times
//     sat(thickness * 0.0004) * sat(IOR * 0.4) and 1 - N.V look up BO4's $thinfilm_lookup table, added to the specular
//     colour - as BO4's shader does. thinFilmLayers (1, 1, 1 = all) picks the micro-tile layers that get it.
// In game the vertex shader stays BO3's own (the techset's gbuffer source); its outputs are this input struct. The tools
// build (APE / Radiant) pairs it with t8_gbuffer_micro_tile_vs_tools.hlsl and takes the view direction from the world
// position. GENERATE_MOTION_VECTOR ("gbuffer motion vector") adds BO3's motion vector target as its own shader does.
// FANCY_VEHICLE_EXTRA (the techset define of BO3's lit_micro_tile_triple_mix_levels_advanced, used here by
// lit_micro_tile_triple_mix_levels_fullspec_t8): BO3's levels type, as its compiled shader does it and BO4's
// lit_micro_tile_mix #b8d96a7f / #de5b64ad (the T8 grenades) do too - each layer's colour map tiled by its own colorMapTile,
// and both mix channels remapped by levelsControls / levelsControls1 (input min/max -> output min/max; (0,1,0,1) = off).
// Reference for BO3 shader authoring: github.com/Blakintosh/bo3-shaders (MIT), github.com/olie304/BO3-Shader-Research.

#if TOOLSGFX
// APE / Radiant: the tools' scene constants (camera position, render target size), vertex shader t8_gbuffer_micro_tile_vs_tools
#include "t8/t8_tools_common.h"
#else
cbuffer PerSceneConsts : register(b1)
{
	row_major float4x4 inverseProjectionMatrix : packoffset(c12);
	row_major float4x4 inverseViewMatrix       : packoffset(c16);
	float4             renderTargetSize        : packoffset(c44);
	float4             subpixelOffset          : packoffset(c71);
}
#endif

// material constants (the techset's names). The tools fill them where BO3's own tools build of
// gbuffer_micro_tile_triple_mix has them (APE drew flat normals and a constant mix with the game layout), so that build
// declares them in its order and types - unused ones included, as they hold the places; BO4's thin film comes after both.
#if TOOLSGFX
float  baseNormalHeight;
float3 specColorTint;
float2 glossRange;
float2 mixScale;
float  detailScaleHeight1;
float  detailScaleHeight2;
float4 colorTint;
float4 colorTint1;
float2 glossRange2;
float  rotateUVs1;
float  rotateUVs2;
bool   useUVOffsets1;
bool   useUVOffsets2;
float  detailScaleHeight3;
float4 colorTint2;
float2 glossRange3;
float  rotateUVs3;
bool   useUVOffsets3;
float2 detailScale1;
float2 detailScale2;
float2 detailScale3;
float4 specColorTint1;
float4 specColorTint2;
float2 colorMapTile1;
float2 colorMapTile2;
float2 colorMapTile3;
float4 levelsControls;
float4 levelsControls1;
#else
// BO3's own game build's layout, unused ones included (same reason as the tools: the values go where it has them)
float4 flagParams;
float4 colorObjMin;
float4 colorObjMax;
float  colorObjMinBaseBlend;
float  colorObjMaxBaseBlend;
float2 uvScroll;
float4 detailScale;
float4 detailScale1;
float4 detailScale2;
float4 detailScale3;
float4 alphaRevealParms;
float4 colorDetailScale;
float3 specColorTint;
float  baseNormalHeight;
float2 glossRange;
float2 mixScale;
float  detailScaleHeight1;
float  detailScaleHeight2;
float4 colorTint;
float4 colorTint1;
float2 glossRange2;
float  rotateUVs1;
float  rotateUVs2;
bool   useUVOffsets1;
bool   useUVOffsets2;
float  detailScaleHeight3;
float4 colorTint2;
float2 glossRange3;
float  rotateUVs3;
bool   useUVOffsets3;
float4 specColorTint1;
float4 specColorTint2;
#if FANCY_VEHICLE_EXTRA
// BO3's levels build appends these (cb0[21..24], as its compiled gbuffer_micro_tile_triple_mix does)
float2 colorMapTile1;
float2 colorMapTile2;
float2 colorMapTile3;
float4 levelsControls;
float4 levelsControls1;
#endif
#endif
float  thinFilmThickness;
float  thinFilmIOR;
float2 thinFilmScale;
float3 thinFilmLayers;

// Slots: the game build uses BO3's own game shader's (sparse) ones; the tools bind the textures where BO3's own tools build
// of gbuffer_micro_tile_triple_mix has them (s0-s4, t0-t13 - APE drew normal maps as colour with the game slots), BO4's
// additions after them
#if TOOLSGFX
#define T8_SLOT(game, tools) register(tools)
#else
#define T8_SLOT(game, tools) register(game)
#endif

SamplerState colorSampler     : T8_SLOT(s1, s0);
SamplerState normalSampler    : T8_SLOT(s3, s1);
SamplerState specColorSampler : T8_SLOT(s2, s2);
SamplerState aoSampler        : T8_SLOT(s4, s3);
SamplerState mixSampler       : T8_SLOT(s5, s4);
SamplerState thinFilmSampler  : T8_SLOT(s6, s5);

Texture2D<float4> colorMap             : T8_SLOT(t0, t0);
Texture2D<float4> normalMap            : T8_SLOT(t7, t1);
Texture2D<float4> specColorMap         : T8_SLOT(t6, t2);
Texture2D<float4> glossMap             : T8_SLOT(t9, t3);
Texture2D<float4> aoMap                : T8_SLOT(t10, t4);
Texture2D<float4> detailMap1           : T8_SLOT(t11, t5);
Texture2D<float4> detailMap2           : T8_SLOT(t12, t6);
Texture2D<float4> glossMapDetail2      : T8_SLOT(t14, t7);
Texture2D<float4> colorMapDetail2      : T8_SLOT(t15, t8);
Texture2D<float4> detailMap3           : T8_SLOT(t16, t9);
Texture2D<float4> colorMapDetail3      : T8_SLOT(t17, t10);
Texture2D<float4> mixMap               : T8_SLOT(t18, t11);
Texture2D<float4> specularMapDetail2   : T8_SLOT(t19, t12);
Texture2D<float4> specularMapDetail3   : T8_SLOT(t20, t13);
Texture2D<float4> glossMapDetail3      : T8_SLOT(t13, t14);
Texture2D<float4> thinFilmThicknessMap : T8_SLOT(t21, t15);
Texture2D<float4> thinFilmLookup       : T8_SLOT(t22, t16);

#if TOOLSGFX
// t8_gbuffer_micro_tile_vs_tools's outputs
struct PixelShaderInput
{
	float4                 Position      : SV_POSITION;
	float2                 TexCoord      : TEXCOORD0;
	nointerpolation float3 UVOffsets     : UVOFFSETS;
	float3                 Normal        : TEXCOORD1;
	float3                 Tangent       : TEXCOORD2;
	float3                 BiTangent     : TEXCOORD3;
	float3                 WorldPosition : TEXCOORD4;
#else
// BO3's vertex shader outputs (skinned models - mc/ mcs/)
struct PixelShaderInput
{
	float4                 Position  : SV_POSITION;
	float                  Alpha     : COLOR1;
	float2                 TexCoord  : TEXCOORD0;
	nointerpolation float3 UVOffsets : UVOFFSETS;
	float3                 Normal    : TEXCOORD1;
	float3                 Tangent   : TEXCOORD2;
	float3                 BiTangent : TEXCOORD3;
#endif
#if GENERATE_MOTION_VECTOR
	float4                 PrevClipPosition : TEXCOORD7;  // the "gbuffer motion vector" technique: last frame's clip position
#endif
	bool                   FrontFace : SV_IsFrontFace;
};

struct PixelShaderGBufferOutput
{
	float4 Albedo               : SV_TARGET0;
	float4 NormalGloss          : SV_TARGET1;
	float4 ReflectanceOcclusion : SV_TARGET2;
#if GENERATE_MOTION_VECTOR
	float2 MotionVector         : SV_TARGET3;
#endif
};

// a micro-tile layer's UVs: rotated about the centre, scaled, optionally offset by the model's world position
float2 LayerUV(float2 centred, float rotation, float2 scale, bool useOffsets, float3 offsets)
{
	float s, c;
	sincos(rotation, s, c);
	float2 r = float2(centred.x * c + centred.y * s, -centred.x * s + centred.y * c);
	return useOffsets ? (r + offsets.yx + (offsets.z + 0.5)) * scale : (r + 0.5) * scale;
}

// a detail normal map's xy (-1..1) and its gloss variance (z squared / 3)
float3 DetailNormal(float3 t)
{
	return float3(t.xy * 1.9921875 - 1, min(t.z * t.z * 0.333333343, 1));
}

#if FANCY_VEHICLE_EXTRA
// BO3's (and BO4's) mix levels: (m - in min) / (in max - in min), clamped, into out min..max; (0, 1, 0, 1) leaves m as is
float Levels(float m, float4 lc)
{
	if (all(lc == float4(0, 1, 0, 1))) return m;
	return min(saturate(m - lc.x) / max(lc.y - lc.x, 0.0001), 1) * (lc.w - lc.z) + lc.z;
}
#endif

PixelShaderGBufferOutput ps_main(in PixelShaderInput IN)
{
	PixelShaderGBufferOutput OUT;
	float2 centred = IN.TexCoord - 0.5;
	float2 uv1 = LayerUV(centred, rotateUVs1, detailScale1.xy, useUVOffsets1, IN.UVOffsets);
	float2 uv2 = LayerUV(centred, rotateUVs2, detailScale2.xy, useUVOffsets2, IN.UVOffsets);
	float2 uv3 = LayerUV(centred, rotateUVs3, detailScale3.xy, useUVOffsets3, IN.UVOffsets);
	float2 mix = mixMap.Sample(mixSampler, IN.TexCoord * mixScale).xy;
#if FANCY_VEHICLE_EXTRA
	// levels type: the mix remapped (everything below uses it), colour maps on their own tiling
	mix = float2(Levels(mix.x, levelsControls), Levels(mix.y, levelsControls1));
	float2 cuv1 = LayerUV(centred, rotateUVs1, colorMapTile1, useUVOffsets1, IN.UVOffsets);
	float2 cuv2 = LayerUV(centred, rotateUVs2, colorMapTile2, useUVOffsets2, IN.UVOffsets);
	float2 cuv3 = LayerUV(centred, rotateUVs3, colorMapTile3, useUVOffsets3, IN.UVOffsets);
#else
	float2 cuv1 = uv1, cuv2 = uv2, cuv3 = uv3;
#endif

	// -- albedo: each layer's colour * lerp(1, tint, colour alpha), blended by the mix map, darkened by the spec mask
	float4 c1 = colorMap.Sample(colorSampler, cuv1);
	float4 c2 = colorMapDetail2.Sample(colorSampler, cuv2);
	float4 c3 = colorMapDetail3.Sample(colorSampler, cuv3);
	float3 albedo = c1.rgb * (c1.a * (colorTint.rgb - 1) + 1);
	albedo = lerp(albedo, c2.rgb * (c2.a * (colorTint1.rgb - 1) + 1), mix.x);
	albedo = lerp(albedo, c3.rgb * (c3.a * (colorTint2.rgb - 1) + 1), mix.y);

#if USE_COLOR_SPEC
	// lit_micro_tile_triple_mix_fullspec_t8: each layer's spec map is a colour (BO4 #996a796c reads RGB, no tint) and doesn't darken the albedo
	float3 sc1 = specColorMap.Sample(specColorSampler, uv1).rgb;
	float3 sc2 = specularMapDetail2.Sample(specColorSampler, uv2).rgb;
	float3 sc3 = specularMapDetail3.Sample(specColorSampler, uv3).rgb;
	OUT.Albedo = float4(albedo, 1);
#else
	float spec1 = specColorMap.Sample(specColorSampler, uv1).x;
	float spec2 = specularMapDetail2.Sample(specColorSampler, uv2).x;
	float spec3 = specularMapDetail3.Sample(specColorSampler, uv3).x;
	float specMask = lerp(lerp(spec1, spec2, mix.x), spec3, mix.y);
	OUT.Albedo = float4(albedo * (1 - specMask), 1);
#endif

	// -- normal: the base normal map plus each layer's detail normal, blended by the mix map
	float3 baseN = normalMap.Sample(normalSampler, IN.TexCoord).xyz;
	baseN = (baseN - float3(0.5, 0.5, 0)) * baseNormalHeight + float3(0.5, 0.5, 0);
	float3 base = DetailNormal(baseN);                      // xy, z = gloss variance
	float nz = sqrt(max(1 - dot(base.xy, base.xy), 0));
	float3 d1 = DetailNormal(detailMap1.Sample(normalSampler, uv1).xyz);
	float3 d2 = DetailNormal(detailMap2.Sample(normalSampler, uv2).xyz);
	float3 d3 = DetailNormal(detailMap3.Sample(normalSampler, uv3).xyz);
	float4 n1 = float4(normalize(float3(d1.xy * detailScaleHeight1 + base.xy, nz)), d1.z * detailScaleHeight1 + base.z);
	float4 n2 = float4(normalize(float3(d2.xy * detailScaleHeight2 + base.xy, nz)), d2.z * detailScaleHeight2 + base.z);
	float4 n3 = float4(normalize(float3(d3.xy * detailScaleHeight3 + base.xy, nz)), d3.z * detailScaleHeight3 + base.z);
	float4 n = lerp(lerp(n1, n2, mix.x), n3, mix.y);

	// -- gloss: each layer's gloss map between its range, / 17, blended; the normal maps' variance lowers it
	float g1 = saturate((glossRange.x + glossMap.Sample(specColorSampler, uv1).x * (glossRange.y - glossRange.x)) * 0.0588235296);
	float g2 = saturate((glossRange2.x + glossMapDetail2.Sample(specColorSampler, uv2).x * (glossRange2.y - glossRange2.x)) * 0.0588235296);
	float g3 = saturate((glossRange3.x + glossMapDetail3.Sample(specColorSampler, uv3).x * (glossRange3.y - glossRange3.x)) * 0.0588235296); // BO4
	float gloss = lerp(lerp(g1, g2, mix.x), g3, mix.y);
	gloss = saturate(log2(exp2(gloss * -17) + n.w) * -0.0588235296);
	OUT.NormalGloss.z = gloss * 0.49755621 + 0.00146627566;

	// -- tangent space -> world, then BO3's normal encoding (largest-axis selector in w)
	float face = IN.FrontFace ? 1 : -1;
	float3 B = normalize(IN.BiTangent) * face;
	float3 T = normalize(IN.Tangent) * face;
	float3 N = normalize(IN.Normal) * face;
	float3 world = normalize(B * n.y + T * n.x + N * n.z);

	float avg = (N.x + N.y + N.z) * 0.5;
	float3 axis = N - avg;
	float best = max(max(max(axis.z, axis.y), axis.x), avg);
	uint sel = 0;
	float3 v = world;
	if (axis.x == best) { sel = 1; v = world * float3(1, -1, -1); best += 2; }
	if (axis.y == best) { sel = 2; v = v * float3(-1, 1, -1); best += 2; }
	if (axis.z == best) { sel = 3; v = v * float3(-1, -1, 1); }
	float3 e = float3(-v.y * 3 + (v.y + v.x + v.z), v.z - v.x, v.y + v.x + v.z) * float3(0.408248305, 0.707106769, 0.577350259);
	e.xy *= rsqrt(abs(e.z) + 1);
	OUT.NormalGloss.xy = e.xy * 0.588235319 + 0.5;
	OUT.NormalGloss.w = (float)sel * 0.333333343;

#if USE_COLOR_SPEC
	// -- specular colour: the layers' colour specs blended by the mix map; BO4's shader then blends layer 2 in a second time
	// (#996a796c, lines 300-305 of its G-buffer pass) - kept, so it matches
	float3 spec = lerp(lerp(sc1, sc2, mix.x), sc3, mix.y);
	spec = lerp(spec, sc2, mix.x);
#else
	// -- specular colour: lerp(0.04, layer spec tint, layer spec mask), blended
	float3 s1 = lerp(0.04, specColorTint.rgb, spec1);
	float3 s2 = lerp(0.04, specColorTint1.rgb, spec2);
	float3 s3 = lerp(0.04, specColorTint2.rgb, spec3);
	float3 spec = lerp(lerp(s1, s2, mix.x), s3, mix.y);
#endif

	// -- BO4 thin film: added to the specular colour
	float thickness = thinFilmThickness * lerp(lerp(thinFilmLayers.x, thinFilmLayers.y, mix.x), thinFilmLayers.z, mix.y);
	if (thinFilmIOR > 0 && thickness > 0)
	{
#if TOOLSGFX
		float3 ray = IN.WorldPosition - gScene.wldCameraPosition;
#else
		// view direction from the pixel (as BO3's gbuffer_decal rebuilds positions): camera-relative ray through it
		float2 ndc = (IN.Position.xy - subpixelOffset.xy) * renderTargetSize.zw * float2(2, -2) + float2(-1, 1);
		float3 ray = mul(float3(ndc.x * inverseProjectionMatrix._11, ndc.y * inverseProjectionMatrix._22, 1), (float3x3)inverseViewMatrix);
#endif
		float NdotV = saturate(dot(world, -normalize(ray)));
		float film = thinFilmThicknessMap.Sample(normalSampler, IN.TexCoord * thinFilmScale).x;
		film *= saturate(thinFilmIOR * 0.4) * saturate(thickness * 0.0004);
		spec += thinFilmLookup.SampleLevel(thinFilmSampler, float2(film, 1 - NdotV), 0).rgb;
	}

	// -- BO3's reflectance encoding: luma + one chroma channel, alternating per pixel (checkerboard)
	float co = spec.x - spec.z;
	float t = co * 0.5 + spec.z;
	float cg = spec.y - t;
	float y = cg * 0.5 + t;
	uint2 p = (uint2)IN.Position.xy & 1;
	float2 yc = p.x == p.y ? float2(y, co) : float2(y, cg);
	OUT.ReflectanceOcclusion.xy = yc * float2(1, 0.5) + float2(0, 0.5);
	OUT.ReflectanceOcclusion.z = aoMap.Sample(aoSampler, IN.TexCoord).x;
	OUT.ReflectanceOcclusion.w = 0.333333343;

#if GENERATE_MOTION_VECTOR
	// BO3's motion vector: pixels moved since last frame, compressed (linear to 10 px, then to 40 px), sign kept
#if TOOLSGFX
	float2 targetSize = (float2)gScene.renderTargetSize;
#else
	float2 targetSize = renderTargetSize.xy;
#endif
	float2 prev = IN.PrevClipPosition.xy / IN.PrevClipPosition.w;
	float2 prevPixel = float2(prev.x, -prev.y) * targetSize * 0.5 + targetSize * 0.5;
	float2 moved = IN.Position.xy - prevPixel;
	float2 nearPart = min(abs(moved) * 0.1, 1);
	float2 farPart = saturate((abs(moved) - 10) * 0.0333333351);
	float2 mv = (nearPart - farPart) * 0.5 + farPart;
	OUT.MotionVector = float2(moved.x >= 0 ? mv.x : -mv.x, moved.y >= 0 ? mv.y : -mv.y);
#endif
	return OUT;
}
