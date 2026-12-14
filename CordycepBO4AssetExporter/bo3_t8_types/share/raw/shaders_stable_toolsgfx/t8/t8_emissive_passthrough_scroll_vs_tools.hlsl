// Tools (APE / Radiant) vertex shader for emissive_passthrough_transparent_scroll_t8 (Black Ops 4 Asset Exporter): what the
// game's own vertex shader gives t8_emissive_passthrough_scroll_ps.hlsl, without flag motion (BO4's shader has none).
// The game build of the techset keeps BO3's own vertex shader with its wind constants at zero; this is only compiled for the tools.
#include "t8/t8_tools_common.h"

struct VertexShaderInput
{
	float3 Position : POSITION;
	float4 Colour   : COLOR;
	float2 TexCoord : TEXCOORD;
	float3 Normal   : NORMAL;
	float4 Tangent  : TANGENT;
	float4 Weights  : BLENDWEIGHT;
	uint4  Indices  : BLENDINDICES;
};

struct VertexShaderOutput
{
	float4                 Position  : SV_POSITION;
	float                  Alpha     : COLOR1;
	float2                 TexCoord  : TEXCOORD0;
	nointerpolation float3 UVOffsets : UVOFFSETS;
	float3                 Normal    : TEXCOORD1;
	float3                 Tangent   : TEXCOORD2;
	float3                 BiTangent : TEXCOORD3;
	float3                 OffPos    : OFFPOSITION;
};

VertexShaderOutput vs_main(in VertexShaderInput IN, in uint instance : T8_INSTANCE_SEMANTIC)
{
	VertexShaderOutput OUT = (VertexShaderOutput)0;
	float3 pos = IN.Position, nor = IN.Normal, tan = IN.Tangent.xyz; // the tools' vertices are SNORM: no decode
	T8_SkinVertex(pos, nor, tan, IN.Indices, IN.Weights);

	row_major float4x4 world = T8_WorldMatrix(instance);
	float3 wpos = mul(float4(pos, 1), world).xyz;
	OUT.OffPos = wpos - gScene.wldCameraPosition;
	OUT.Position = mul(float4(OUT.OffPos, 1), gScene.transforms.offToClpMatrix);
	OUT.Alpha = IN.Colour.a;
	OUT.TexCoord = IN.TexCoord;
	OUT.UVOffsets = frac(world[3].xyz * 0.1);
	OUT.Normal = normalize(mul(nor, (float3x3)world));
	OUT.Tangent = normalize(mul(tan, (float3x3)world));
	OUT.BiTangent = normalize(mul(cross(nor, tan) * IN.Tangent.w, (float3x3)world));
	return OUT;
}
