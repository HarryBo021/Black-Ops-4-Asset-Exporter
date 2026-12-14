// Tools (APE / Radiant) constant buffers and transforms for the t8 material types (Black Ops 4 Asset Exporter).
// The structures are the mod tools' own, as published by Blakintosh in github.com/Blakintosh/bo3-shaders
// (deps/shaders_stable_toolsgfx/blak, MIT License, Copyright (c) 2026 Blakintosh) - only what these shaders need.
#ifndef T8_TOOLS_COMMON_INCLUDED
#define T8_TOOLS_COMMON_INCLUDED

#define T8_INSTANCE_SEMANTIC INSTANCEID

struct T8CodeSceneTransforms
{
	row_major float4x4 wldToCamMatrix;
	row_major float4x4 camToOffMatrix;
	row_major float4x4 offToCamMatrix;
	row_major float4x4 camToClpMatrix;
	row_major float4x4 camToWldMatrix;
	row_major float4x4 wldToClpMatrix;
	row_major float4x4 offToClpMatrix;
	row_major float4x4 clpToCamMatrix;
};

struct T8CoreFogConstants
{
	float4 fogColor;
	float4 sunFogColor;
	float  K0;
	float  skyK0;
	float  expMul;
	float  expAdd;
	float  heightFalloff;
	float  skyHeightFalloff;
	float  K0b;
	float  padding0;
	float  skyK0b;
	float3 wldSunFogDir;
	float2 sunFogAngles;
	float  atmospheresunstrength;
	float  atmosphereMieSchlickK;
	float2 atmosphereskyfogdensityatcamera;
	float  atmosphereExtinctionIntensity;
	float  atmosphereInScatterIntensity;
	float3 atmosphereRayleighDensity;
	float  atmospherehazebasedist;
	float3 atmosphereMieDensity;
	float  atmospherehazefadedist;
	float3 atmosphereTotalDensity;
	float  worldfogskysize;
	float3 atmosphereInScatterIntensityOverTotalDensity;
	float  blendAmount;
	float2 atmosphereskyfogheightdensityscale;
	float2 atmospherefogdistanceoffset;
	float2 atmospherefogdistancedensityscale;
	float2 atmospherefogheightdensityscale;
	float2 atmospherefogdensityatcamera;
	float2 padding1;
};

struct T8SSTConstants
{
	float2 dimensionInTiles;
	float  inchesPerTexel;
	float  spanInInches;
};

struct T8SSTLightingConstants
{
	T8SSTConstants     constants;
	row_major float4x4 offToPinTransform;
	float              coordScale;
	uint               rootOffset;
	uint2              pad0;
};

struct T8CoreSunConstants
{
	float3 wldDir;
	float  splitDepthOffset;
	float3 color;
	float  specScale;
	float  globalProbeExposure;
	float3 avgGlobalProbeColor;
	float4 splitPinTransform[3];
	uint   sunCookieIndex;
	float  sunCookieIntensity;
	float  sunVolumetricCookieIntensity;
	uint   toolsGfxDisableSunShadow;
	float4 sunCookieTransform[2];
	float  intensity;
	int    splitArrayOffset;
	float2 pad0;
	T8SSTLightingConstants sstLightingConstants;
};

struct T8CoreGlobalProbePack { uint4 data[3]; };

struct T8CoreWeatherConsts
{
	float  rain;
	float  windSpeed;
	float  windDirSin;
	float  windDirCos;
	float  weatherTile;
	float3 weatherVector;
	float3 weatherVector2;
	float  padding0;
	float3 weatherTint;
	float  padding1;
	float3 weatherTint2;
	float  padding2;
};

struct T8TriDensitySettings { uint4 flags; float4 params; };

struct T8ShaderDebugConstants
{
	float4 debugTunable0;
	float4 debugTunable1;
	float4 debugTunable2;
	float4 debugTunable3;
	float  debugSlider0;
	float  debugSlider1;
	float  debugSlider2;
	float  debugSlider3;
	uint   debugToggle0;
	uint   debugToggle1;
	uint   debugToggle2;
	uint   debugToggle3;
};

struct T8CodeSceneConsts
{
	T8CodeSceneTransforms  transforms;
	T8CoreFogConstants     fog;
	T8CoreSunConstants     sun;
	T8CoreGlobalProbePack  globalProbe;
	T8CoreWeatherConsts    weather;
	T8TriDensitySettings   triDensity;
	T8SSTLightingConstants outdoorOcclusionTreeConstants;
	float4                 outdoorPinToWorldZ;
	T8ShaderDebugConstants shaderDebugConstants;
	float3                 wldCameraPosition;
	float                  padding1;
	float4                 viewSpaceScaleBias;
	uint2                  renderTargetSize;
	float2                 renderTargetInvSize;
	float                  nearClip;
	float                  farClipScale;
	float                  time;
	float                  siegeTime;
	float                  exposure;
	float                  invExposure;
	float                  exposureClamped;
	float                  padding2;
	uint                   numLights;
	uint                   numProbes;
	uint                   numShadowedLights;
	uint                   numOverrideProbes;
	uint                   lightingMode;
	uint                   numLitFogVolumes;
	uint                   numComputeSprites;
	uint                   padding3;
	float2                 gSpotShadowResolutionAndRcp;
	uint                   computeSpritesDebug;
	uint                   numComputeLmaps;
	float2                 skyRotation;
	float                  skySize;
	float                  skyTransition;
	uint                   forceViewToNormal;
	uint                   numForwardDecals;
	uint                   numAttenuationVolumes;
	uint                   fullHDR;
	float4                 extraClipPlane0;
	float4                 extraClipPlane1;
};

struct T8CodeObjectConsts
{
	row_major float4x4 worldMatrix;
	float4             customFloat4s[7];
	int4               customInt4s;
	uint               hasBones;
	uint               hasSiegeAnim;
	float              siegeAnimOffset;
	float              sortDepth;
};

struct T8CodeObjectBonesConst
{
	row_major float3x4 objMatrixT;
	float4             extra;
};

cbuffer CodeSceneConstBuffer : register(b9)
{
	T8CodeSceneConsts gScene : packoffset(c0.x);
};

cbuffer CodeObjectConstBuffer : register(b10)
{
	T8CodeObjectConsts gObject : packoffset(c0.x);
};

cbuffer CodeObjectBonesConstBuffer : register(b11)
{
	T8CodeObjectBonesConst gObjectBones[1024] : packoffset(c0.x);
};

StructuredBuffer<T8CodeObjectConsts> gObjectInstanceData : register(t30);

row_major float4x4 T8_WorldMatrix(uint instance)
{
	return instance ? gObjectInstanceData[instance].worldMatrix : gObject.worldMatrix;
}

// linear blend skinning, as BO3's game vertex shaders do
void T8_SkinVertex(inout float3 pos, inout float3 nor, inout float3 tan, uint4 indices, float4 weights)
{
	if (!gObject.hasBones)
		return;
	float3x4 m = gObjectBones[indices.x].objMatrixT * weights.x + gObjectBones[indices.y].objMatrixT * weights.y
	           + gObjectBones[indices.z].objMatrixT * weights.z + gObjectBones[indices.w].objMatrixT * weights.w;
	pos = mul(m, float4(pos, 1));
	nor = mul((float3x3)m, nor);
	tan = mul((float3x3)m, tan);
}

#endif // T8_TOOLS_COMMON_INCLUDED
