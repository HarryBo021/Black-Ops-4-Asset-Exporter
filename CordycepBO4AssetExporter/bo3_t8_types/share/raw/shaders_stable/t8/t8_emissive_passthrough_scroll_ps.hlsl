// emissive_passthrough_transparent_scroll_t8 - pixel shader (Black Ops 4 Asset Exporter).
//
// BO4's glow overlay (mc/lit_emissive#0c770819, the Spectral Shield's window), on BO3's emissive passthrough scroll layout:
// same constants and UV maths as BO3's specialty/emissive_passthrough_scroll.hlsl, with what BO4's shader does differently:
//   - alpha comes from the glow's brightness * vertex alpha (and blends the colour), so dark texels stay see-through and it fades out softly
//   - script brightness = scriptVector2.y, tint = scriptVector2.z; there is no script alpha (BO3 uses scriptVector2.x)
//   - the tint blends between the four tint states
// Distance / height fog isn't applied (view model overlay). In game the vertex shader stays BO3's own; the tools build
// (APE / Radiant) pairs this with t8_emissive_passthrough_scroll_vs_tools.hlsl and reads the Script Simulation values.

#if TOOLSGFX
#include "t8/t8_tools_common.h"
#else
cbuffer PerSceneConsts : register(b1)
{
	float4 gameTime       : packoffset(c69);
	float4 relHDRExposure : packoffset(c85);
}

struct T8ShaderConstantSet { float4 values[24]; };
struct T8ModelInstance { uint unused0; uint shaderConstantSet; uint unused2; uint unused3; uint unused4; uint unused5; };
StructuredBuffer<T8ShaderConstantSet> shaderConstantSetBuffer : register(t0);
StructuredBuffer<T8ModelInstance>     modelInstanceBuffer     : register(t4);
#endif

// BO3's own builds' layouts, unused ones included: the values go where those builds have them
#if TOOLSGFX
float  baseNormalHeight;
float3 specColorTint;
float2 glossRange;
#else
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
#endif
float2 rotateUVs;
float2 scrollUVs;
float2 scaleUVs;
float2 offsetUVs;
float2 zoomUVs;
float  zoomRate;
float  layerDepth;
bool   clampU;
bool   clampV;
float2 flickerSeed;
float  flickerSpeed;
float2 flickerRange;
float  flickerPower;
#if TOOLSGFX
float4 flagParams;
#endif
float2 wind1Parms;
float2 wind2Parms;
float2 wind3Parms;
uint   zFeatherComputeSprites;
float  hdrScale;
float  emissiveFalloffPower;
float3 emissiveTint1;
bool   relativeHDR;
bool   invertFalloff;
float3 scriptControl;
float3 tint1;
float3 tint2;
float3 tint3;

#if TOOLSGFX
#define T8_SLOT(game, tools) register(tools)
#else
#define T8_SLOT(game, tools) register(game)
#endif

SamplerState colorSampler  : T8_SLOT(s1, s0);
SamplerState lookupSampler : T8_SLOT(s3, s1);

Texture2D<float4> flickerLookupMap : T8_SLOT(t21, t0);
Texture2D<float4> emissiveMap      : T8_SLOT(t22, t1);
Texture2D<float4> alphaMap         : T8_SLOT(t24, t2);

#if USE_OIT
// BO3's order-independent transparency pass, as its stock transparent shaders write it: colour packed with a shared exponent, alpha and depth in the second word
#if TOOLSGFX
RWTexture2D<uint>       gOITFragmentCount : register(u6);
RWTexture2DArray<uint2> gOITFragmentData  : register(u7);
#define T8_OIT_MAX_ENTRIES 9
#else
RWTexture2D<uint>       gOITFragmentCount : register(u6);
RWTexture2DArray<uint2> gOITFragmentData  : register(u7);
cbuffer LightingGlobals : register(b2)
{
	uint oitMaxEntries : packoffset(c58.z);
}
#define T8_OIT_MAX_ENTRIES oitMaxEntries
#endif

// false = the pixel's list is full (the fallback blend draws it)
bool T8_StoreOit(float3 position, float3 colour, float alpha)
{
	if (all(colour == 0) && alpha == 0)
		return true;
	uint2 pixel = (uint2)position.xy;
	uint count;
	InterlockedAdd(gOITFragmentCount[pixel], 1, count);
	if (count >= T8_OIT_MAX_ENTRIES)
		return false;
	uint exponent = (asuint(abs(max(max(colour.x, colour.y), colour.z))) & 0x7f800000) + 0x00800000;
	uint3 bits = asuint(colour + asfloat(exponent)) >> 15;
	uint packed = (exponent << 1) + (bits.x & 0xff) + ((bits.y & 0xff) << 8) + ((bits.z & 0xff) << 16);
	uint depth = (asuint(position.z) << 2) & ~0x7ffu;
	uint coverage = (uint)(saturate(alpha) * 2046.0) & 2046;
#if TOOLSGFX
	gOITFragmentData[uint3(pixel, count)] = uint2(packed, depth | coverage);
#else
	gOITFragmentData[uint3(pixel, count)] = uint2(packed, depth | coverage | (zFeatherComputeSprites & 1));
#endif
	return true;
}
#endif

struct PixelShaderInput
{
	float4                 Position  : SV_POSITION;
	float                  Alpha     : COLOR1;
	float2                 TexCoord  : TEXCOORD0;
	nointerpolation float3 UVOffsets : UVOFFSETS;
#if !TOOLSGFX
	nointerpolation uint   Instance  : TEXCOORD4;
#endif
	float3                 Normal    : TEXCOORD1;
	float3                 Tangent   : TEXCOORD2;
	float3                 BiTangent : TEXCOORD3;
	float3                 OffPos    : OFFPOSITION;
	bool                   FrontFace : SV_IsFrontFace;
};

// BO4's tint: blends between the four states by the script value (below 0 = white)
float3 ScriptTint(float state)
{
	if (state > 2) return lerp(tint2, tint3, state - 2);
	if (state > 1) return lerp(tint1, tint2, state - 1);
	if (state >= 0) return lerp(emissiveTint1, tint1, state);
	return float3(1, 1, 1);
}

[earlydepthstencil]
float4 ps_main(in PixelShaderInput IN) : SV_TARGET
{
#if TOOLSGFX
	float time = gScene.time;
	float script = scriptControl.x, state = scriptControl.y;
	float relative = gScene.exposureClamped;
#else
	float time = gameTime.w;
	float4 vector2 = shaderConstantSetBuffer[modelInstanceBuffer[IN.Instance].shaderConstantSet].values[2];
	float script = vector2.y, state = vector2.z;
	float relative = max(relHDRExposure.x, 0.0001);
#endif

	float3 view = normalize(-IN.OffPos);
	float facing = dot(view, IN.Normal);
	float2 parallax = facing > 0 ? -float2(dot(view, IN.Tangent), dot(view, IN.BiTangent)) / facing : float2(0, 0);

	float2 uv = (parallax * (layerDepth + 0.00001) + (IN.TexCoord - 0.5) + offsetUVs) * scaleUVs;
	float s, c;
	sincos((1 + rotateUVs.y * time) * rotateUVs.x * 0.0174532925, s, c);
	uv = float2(dot(float2(c, s), uv), dot(float2(-s, c), uv));
	uv += scrollUVs * time * scaleUVs;
	uv /= lerp(zoomUVs.x, zoomUVs.y, 0.5 - 0.5 * cos(zoomRate * time));
	uv += 0.5;
	if (clampU) uv.x = saturate(uv.x);
	if (clampV) uv.y = saturate(uv.y);

	float4 glow = emissiveMap.Sample(colorSampler, uv);
	float mask = alphaMap.Sample(colorSampler, IN.TexCoord).x;

	float nv = saturate(dot(view, normalize(IN.Normal) * (IN.FrontFace ? 1 : -1)));
	float falloff = emissiveFalloffPower == 0 ? 1 : pow(invertFalloff ? 1 - nv : nv, emissiveFalloffPower);

	float row = frac(IN.UVOffsets.x + IN.UVOffsets.y + IN.UVOffsets.z + flickerSeed.y) + time * flickerSpeed;
	float lookup = flickerLookupMap.SampleLevel(lookupSampler, float2(flickerSeed.x, row), 0).x;
	float flicker = lerp(flickerRange.x, flickerRange.y, pow(abs(lookup), flickerPower));

	float intensity = saturate(script) * hdrScale * (relativeHDR ? relative : 1);
	float3 colour = ScriptTint(state) * glow.rgb * glow.a * falloff * mask * flicker * intensity;

	float alpha = saturate(dot(colour / max(intensity, 1), float3(0.299, 0.587, 0.114))) * IN.Alpha;

#if TOOLSGFX
	float3 output = gScene.fullHDR ? colour : colour * gScene.invExposure;
#else
	float3 output = colour * relHDRExposure.y;
#endif
	output *= output >= 0.000061;
	output = min(output, float3(65024, 65024, 64512));
	// as BO4's two passes: alpha blended, and in the OIT pass the colour is multiplied by the alpha before it's stored
#if USE_OIT
	output *= alpha;
	if (T8_StoreOit(IN.Position.xyz, output, alpha))
		return float4(0, 0, 0, 0);
#endif
	return float4(output, alpha);
}
