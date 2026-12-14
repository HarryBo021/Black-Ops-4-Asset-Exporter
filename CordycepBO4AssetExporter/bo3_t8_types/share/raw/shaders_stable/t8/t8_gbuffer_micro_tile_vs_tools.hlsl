// Tools (APE / Radiant) gbuffer vertex shader for the t8 micro tile types (Black Ops 4 Asset Exporter): what the game's
// own vertex shader gives t8_gbuffer_micro_tile_triple_mix_ps.hlsl (UVs, world tile offsets = frac(model origin * 0.1),
// world normal / tangent / bitangent), plus the world position the tools pixel shader takes the view direction from.
// The game build of the techset keeps BO3's own vertex shader; this file is only compiled for the tools.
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
	float4                 Position      : SV_POSITION;
	float2                 TexCoord      : TEXCOORD0;
	nointerpolation float3 UVOffsets     : UVOFFSETS;
	float3                 Normal        : TEXCOORD1;
	float3                 Tangent       : TEXCOORD2;
	float3                 BiTangent     : TEXCOORD3;
	float3                 WorldPosition : TEXCOORD4;
#if GENERATE_MOTION_VECTOR
	float4                 PrevClipPosition : TEXCOORD7; // the tools don't keep last frame's: no motion
#endif
};

VertexShaderOutput vs_main(in VertexShaderInput IN, in uint instance : T8_INSTANCE_SEMANTIC)
{
	VertexShaderOutput OUT = (VertexShaderOutput)0;
	float3 pos = IN.Position, nor = IN.Normal, tan = IN.Tangent.xyz; // the tools' vertices are SNORM: no decode
	T8_SkinVertex(pos, nor, tan, IN.Indices, IN.Weights);

	row_major float4x4 world = T8_WorldMatrix(instance);
	float3 wpos = mul(float4(pos, 1), world).xyz;
	OUT.Position = mul(float4(wpos - gScene.wldCameraPosition, 1), gScene.transforms.offToClpMatrix);
	OUT.TexCoord = IN.TexCoord;
	OUT.UVOffsets = frac(world[3].xyz * 0.1);
	OUT.Normal = normalize(mul(nor, (float3x3)world));
	OUT.Tangent = normalize(mul(tan, (float3x3)world));
	OUT.BiTangent = normalize(mul(cross(nor, tan) * IN.Tangent.w, (float3x3)world));
	OUT.WorldPosition = wpos;
#if GENERATE_MOTION_VECTOR
	OUT.PrevClipPosition = OUT.Position;
#endif
	return OUT;
}
