// lit_emissive_transparent_advanced_fullspec_t8 - APE / Radiant, technique lit: stock tools program lit_emissive_transparent.hlsl ps_main_ps_5_0_605b5b884d1bb1ab89026e0cd5e6148f
// (BO3 mod tools' compiled lit_emissive_transparent_advanced, decompiled with t7kb / McReaper's t7_dxbc; register slots and the
// $Globals layout are the stock program's, unused entries included). Changed: the spec block only (marked T8). Included by
// t8_lit_emissive_transparent_fullspec_ps.hlsl.
// Decompiled by github.com/McReaper/t7_dxbc

struct CodeSceneTransforms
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

struct CoreFogConstants
{
  float4 fogColor;
  float4 sunFogColor;
  float K0;
  float skyK0;
  float expMul;
  float expAdd;
  float heightFalloff;
  float skyHeightFalloff;
  float K0b;
  float padding0;
  float skyK0b;
  float3 wldSunFogDir;
  float2 sunFogAngles;
  float atmospheresunstrength;
  float atmosphereMieSchlickK;
  float2 atmosphereskyfogdensityatcamera;
  float atmosphereExtinctionIntensity;
  float atmosphereInScatterIntensity;
  float3 atmosphereRayleighDensity;
  float atmospherehazebasedist;
  float3 atmosphereMieDensity;
  float atmospherehazefadedist;
  float3 atmosphereTotalDensity;
  float worldfogskysize;
  float3 atmosphereInScatterIntensityOverTotalDensity;
  float blendAmount;
  float2 atmosphereskyfogheightdensityscale;
  float2 atmospherefogdistanceoffset;
  float2 atmospherefogdistancedensityscale;
  float2 atmospherefogheightdensityscale;
  float2 atmospherefogdensityatcamera;
  float2 padding1;
};

struct SSTConstants
{
  float2 dimensionInTiles;
  float inchesPerTexel;
  float spanInInches;
};

struct SSTLightingConstants
{
  SSTConstants constants;
  row_major float4x4 offToPinTransform;
  float coordScale;
  uint rootOffset;
  uint2 pad0;
};

struct CoreSunConstants
{
  float3 wldDir;
  float splitDepthOffset;
  float3 color;
  float specScale;
  float globalProbeExposure;
  float3 avgGlobalProbeColor;
  float4 splitPinTransform[3];
  uint sunCookieIndex;
  float sunCookieIntensity;
  float sunVolumetricCookieIntensity;
  uint toolsGfxDisableSunShadow;
  float4 sunCookieTransform[2];
  float intensity;
  int splitArrayOffset;
  float2 pad0;
  SSTLightingConstants sstLightingConstants;
};

struct CoreGlobalProbePack
{
  uint4 data[3];
};

struct CoreWeatherConsts
{
  float rain;
  float windSpeed;
  float windDirSin;
  float windDirCos;
  float weatherTile;
  float3 weatherVector;
  float3 weatherVector2;
  float padding0;
  float3 weatherTint;
  float padding1;
  float3 weatherTint2;
  float padding2;
};

struct TriDensitySettings
{
  uint4 flags;
  float4 params;
};

struct ShaderDebugConstants
{
  float4 debugTunable0;
  float4 debugTunable1;
  float4 debugTunable2;
  float4 debugTunable3;
  float debugSlider0;
  float debugSlider1;
  float debugSlider2;
  float debugSlider3;
  uint debugToggle0;
  uint debugToggle1;
  uint debugToggle2;
  uint debugToggle3;
};

struct CodeSceneConsts
{
  CodeSceneTransforms transforms;
  CoreFogConstants fog;
  CoreSunConstants sun;
  CoreGlobalProbePack globalProbe;
  CoreWeatherConsts weather;
  TriDensitySettings triDensity;
  SSTLightingConstants outdoorOcclusionTreeConstants;
  float4 outdoorPinToWorldZ;
  ShaderDebugConstants shaderDebugConstants;
  float3 wldCameraPosition;
  float padding1;
  float4 viewSpaceScaleBias;
  uint2 renderTargetSize;
  float2 renderTargetInvSize;
  float nearClip;
  float farClipScale;
  float time;
  float siegeTime;
  float exposure;
  float invExposure;
  float exposureClamped;
  float padding2;
  uint numLights;
  uint numProbes;
  uint numShadowedLights;
  uint numOverrideProbes;
  uint lightingMode;
  uint numLitFogVolumes;
  uint numComputeSprites;
  uint padding3;
  float2 gSpotShadowResolutionAndRcp;
  uint computeSpritesDebug;
  uint numComputeLmaps;
  float2 skyRotation;
  float skySize;
  float skyTransition;
  uint forceViewToNormal;
  uint numForwardDecals;
  uint numAttenuationVolumes;
  uint fullHDR;
  float4 extraClipPlane0;
  float4 extraClipPlane1;
};

struct CoreCullConstantsPack
{
  uint4 data[5];
};

struct CoreLightConstantsPack
{
  uint4 data[14];
};

struct CoreReflectionProbePack
{
  uint4 data[14];
};

struct CoreReflectionProbeAttenuationPack
{
  uint4 data[6];
};

float3 colorTint;
float baseNormalHeight;
float3 specColorTint;
float2 glossRange;
uint zFeatherComputeSprites;
float hdrScale;
float emissiveFalloffPower;
float3 emissiveTint1;
bool relativeHDR;
bool invertFalloff;
float layerDepth;
float uvMotionToggle1;

cbuffer CodeSceneConstBuffer : register(b9)
{
  CodeSceneConsts gScene : packoffset(c0);
}

SamplerState colorSampler : register(s0);
SamplerState normalSampler : register(s1);
SamplerState specColorSampler : register(s2);
SamplerState aoSampler : register(s3);
SamplerState gTrilinearClampSampler : register(s12);
SamplerState gBilinearClampSampler : register(s13);
SamplerComparisonState gCmpBilinearClampSampler : register(s15);
Texture2D<float4> colorMap : register(t0);
Texture2D<float4> tintMask : register(t1);
Texture2D<float4> normalMap : register(t2);
Texture2D<float4> specColorMap : register(t3);
Texture2D<float4> glossMap : register(t4);
Texture2D<float4> aoMap : register(t5);
Texture2D<float4> emissiveMap : register(t6);
StructuredBuffer<CoreCullConstantsPack> gCullConstants : register(t21);
StructuredBuffer<CoreLightConstantsPack> gLights : register(t22);
StructuredBuffer<CoreReflectionProbePack> gProbes : register(t23);
StructuredBuffer<CoreReflectionProbeAttenuationPack> gReflectionProbeBlends : register(t24);
StructuredBuffer<uint> gSunShadowTree : register(t40);
Texture3D<uint> gLightCullResults : register(t41);
Texture3D<uint> gProbeCullResults : register(t42);
Texture2D<float2> gEnvBRDFGeneric : register(t44);
Texture3D<float3> gProbeXArray : register(t46);
Texture3D<float3> gProbeYArray : register(t47);
Texture3D<float3> gProbeZArray : register(t48);
Texture2DArray<float4> gCookieArray : register(t50);
TextureCubeArray<float3> gReflectionProbeArray : register(t51);
Texture2DArray<float> gDirSpotShadowmapArray : register(t52);
TextureCubeArray<float> gOmniShadowmapArray : register(t53);
Texture2DArray<float> gSunShadowmapArray : register(t54);
static const uint4 icb[8] = { uint4(0xbf4ee094, 0x3f4ee094, 0x00000000, 0x00000000), uint4(0x00000000, 0xbf800000, 0x00000000, 0x00000000), uint4(0x3f1b2690, 0x3f1b2690, 0x00000000, 0x00000000), uint4(0xbf36db6e, 0x00000000, 0x00000000, 0x00000000), uint4(0x3ecee811, 0xbecee811, 0x00000000, 0x00000000), uint4(0x00000000, 0x3edb6db7, 0x00000000, 0x00000000), uint4(0xbe4ee811, 0xbe4ee811, 0x00000000, 0x00000000), uint4(0x3e124925, 0x00000000, 0x00000000, 0x00000000) };

uint dxbc_bfi(uint w, uint o, uint i, uint b) { w &= 31; o &= 31; uint m = ((1u << w) - 1) << o; return ((i << o) & m) | (b & ~m); }
uint dxbc_ubfe(uint w, uint o, uint s) { w &= 31; o &= 31; if (w == 0) return 0; if (w + o < 32) return (s << (32 - (w + o))) >> (32 - w); return s >> o; }

void ps_main(noperspective float4 in_SV_POSITION0 : SV_POSITION0,
  float in_COLOR1 : COLOR1,
  float2 in_TEXCOORD0 : TEXCOORD0,
  nointerpolation uint in_TEXCOORD4 : TEXCOORD4,
  float3 in_TEXCOORD1 : TEXCOORD1,
  float3 in_TEXCOORD2 : TEXCOORD2,
  float3 in_TEXCOORD3 : TEXCOORD3,
  float3 in_OFFPOSITION0 : OFFPOSITION0,
  nointerpolation bool in_SV_IsFrontFace0 : SV_IsFrontFace0,
  out float4 out_SV_TARGET0 : SV_TARGET0)
{
  float4 r3, r4, r5, r6, r7, r8, r10, r18;
  uint4 i0, i1, i2, i3, i4, i5, i6, i7, i8, i9, i10, i11, i12, i13, i14, i15, i16, i17, i18, i19, i20, i21, i22, i23, i24, i25, i26, i27, i28, i29, i30, i31, i32, i33, i34, i35, i36, i37, i38;
  
  i0.xyzw = asuint(colorMap.Sample(colorSampler, in_TEXCOORD0.xy).xyzw);
  i1.x = asuint(tintMask.Sample(colorSampler, in_TEXCOORD0.xy).x);
  i1.yzw = asuint(colorTint.xyz + (float3(-1.0, -1.0, -1.0)));
  i1.xyz = asuint(mad(asfloat(i1.xxx), asfloat(i1.yzw), (float3(1.0, 1.0, 1.0))));
  i0.xyz = asuint(asfloat(i0.xyz) * asfloat(i1.xyz));
  // T8: colour spec, as BO3's own USE_COLOR_SPEC build of this shader (lit_emissive_advanced_fullspec) does it - the map's RGB is
  // the reflectance (no specColorTint, no albedo darkening). Stock (mask): F0 = lerp(0.04, specColorTint, spec.x), albedo *= 1 - spec.x
  i1.yzw = asuint(specColorMap.Sample(specColorSampler, in_TEXCOORD0.xy).xyz);
  i1.x = asuint(aoMap.Sample(aoSampler, in_TEXCOORD0.xy).x);
  i2.x = asuint(glossMap.Sample(specColorSampler, in_TEXCOORD0.xy).x);
  i2.y = asuint((-glossRange.x) + glossRange.y);
  i2.x = asuint(mad(asfloat(i2.x), asfloat(i2.y), glossRange.x));
  i2.x = asuint(saturate(asfloat(i2.x) * 0.05882353));
  i2.yzw = asuint(normalMap.Sample(normalSampler, in_TEXCOORD0.xy).xyz);
  i2.yzw = asuint(asfloat(i2.yzw) + (float3(-0.5, -0.5, asfloat(0x80000000u))));
  i2.yzw = asuint(mad((float3(baseNormalHeight, baseNormalHeight, baseNormalHeight)), asfloat(i2.yzw), (float3(0.5, 0.5, 0))));
  i2.yz = asuint(mad(asfloat(i2.yz), (float2(1.9921875, 1.9921875)), (float2(-1.0, -1.0))));
  i3.x = asuint(dot(asfloat(i2.yz), asfloat(i2.yz)));
  i3.x = asuint((-asfloat(i3.x)) + 1.0);
  i3.x = asuint(max(asfloat(i3.x), 0));
  i3.x = asuint(sqrt(asfloat(i3.x)));
  i2.w = asuint(asfloat(i2.w) * asfloat(i2.w));
  i2.w = asuint(asfloat(i2.w) * 0.33333334);
  i2.w = asuint(min(asfloat(i2.w), 1.0));
  i3.y = asuint(((in_SV_IsFrontFace0 ? 0xffffffffu : 0u).x) ? 1.0 : (-1.0));
  i3.z = asuint(dot(in_TEXCOORD1.xyz, in_TEXCOORD1.xyz));
  i3.z = asuint(rsqrt(asfloat(i3.z)));
  i4.xyz = asuint(asfloat(i3.zzz) * in_TEXCOORD1.xyz);
  i4.xyz = asuint(asfloat(i3.yyy) * asfloat(i4.xyz));
  i3.z = asuint(dot(in_TEXCOORD2.xyz, in_TEXCOORD2.xyz));
  i3.z = asuint(rsqrt(asfloat(i3.z)));
  {
    float3 dxbc_v = asfloat(i3.zzz) * in_TEXCOORD2.xyz;
    r5.x = dxbc_v.x;
    i5.yz = asuint(dxbc_v.yz);
  }
  {
    float3 dxbc_v = asfloat(i3.yyy) * (float3(r5.x, asfloat(i5.y), asfloat(i5.z)));
    r5.x = dxbc_v.x;
    i5.yz = asuint(dxbc_v.yz);
  }
  i3.z = asuint(dot(in_TEXCOORD3.xyz, in_TEXCOORD3.xyz));
  i3.z = asuint(rsqrt(asfloat(i3.z)));
  {
    float3 dxbc_v = asfloat(i3.zzz) * in_TEXCOORD3.xyz;
    r6.xz = dxbc_v.xz;
    i6.y = asuint(dxbc_v.y);
  }
  {
    float3 dxbc_v = asfloat(i3.yyy) * (float3(r6.x, asfloat(i6.y), r6.z));
    r3.w = dxbc_v.z;
    i3.yz = asuint(dxbc_v.xy);
  }
  i2.x = asuint(asfloat(i2.x) * (-17.0));
  i2.x = asuint(exp2(asfloat(i2.x)));
  i2.x = asuint(asfloat(i2.x) + asfloat(i2.w));
  i2.x = asuint(log2(asfloat(i2.x)));
  i2.x = asuint(asfloat(i2.x) * (-0.05882353));
  i6.y = asuint(max(asfloat(i2.x), 0));
  i2.xzw = asuint(asfloat(i2.zzz) * (float3(asfloat(i3.y), asfloat(i3.z), r3.w)));
  i2.xyz = asuint(mad((float3(r5.x, asfloat(i5.y), asfloat(i5.z))), asfloat(i2.yyy), asfloat(i2.xzw)));
  i2.xyz = asuint(mad(asfloat(i4.xyz), asfloat(i3.xxx), asfloat(i2.xyz)));
  i2.w = asuint(dot(asfloat(i2.xyz), asfloat(i2.xyz)));
  i2.w = asuint(rsqrt(asfloat(i2.w)));
  i2.xyz = asuint(asfloat(i2.www) * asfloat(i2.xyz));
  i3.x = asuint(dot(-in_OFFPOSITION0.xyz, -in_OFFPOSITION0.xyz));
  i3.x = asuint(rsqrt(asfloat(i3.x)));
  r7.xyz = asfloat(i3.xxx) * (-in_OFFPOSITION0.xyz);
  i3.x = asuint(dot(r7.xyz, asfloat(i4.xyz)));
  i4.x = asuint(dot(r7.xyz, float3(r5.x, asfloat(i5.y), asfloat(i5.z))));
  i4.y = asuint(dot(r7.xyz, float3(asfloat(i3.y), asfloat(i3.z), r3.w)));
  i3.y = 0 < asfloat(i3.x) ? 0xffffffffu : 0u;
  {
    float2 dxbc_v = (-asfloat(i4.xy)) / asfloat(i3.xx);
    r3.w = dxbc_v.y;
    i3.z = asuint(dxbc_v.x);
  }
  i3.yz = (uint2(i3.z, asuint(r3.w))) & i3.yy;
  r3.w = layerDepth + 1e-05;
  i3.yz = asuint(mad(asfloat(i3.yz), r3.ww, in_TEXCOORD0.xy));
  {
    float4 dxbc_v = emissiveMap.Sample(colorSampler, asfloat(i3.yz)).xyzw;
    r4.w = dxbc_v.w;
    i4.xyz = asuint(dxbc_v.xyz);
  }
  {
    float3 dxbc_v = asfloat(i4.xyz) * emissiveTint1.xyz;
    r3.w = dxbc_v.z;
    i3.yz = asuint(dxbc_v.xy);
  }
  i3.x = asuint(saturate(asfloat(i3.x)));
  i4.x = asuint(log2(asfloat(i3.x)));
  i4.x = asuint(asfloat(i4.x) * emissiveFalloffPower);
  i4.x = asuint(exp2(asfloat(i4.x)));
  i3.x = asuint((-asfloat(i3.x)) + 1.0);
  i3.x = asuint(log2(asfloat(i3.x)));
  i3.x = asuint(asfloat(i3.x) * emissiveFalloffPower);
  i3.x = asuint(exp2(asfloat(i3.x)));
  i3.x = ((invertFalloff ? 0xffffffffu : 0u)) ? i3.x : i4.x;
  i4.x = emissiveFalloffPower == 0 ? 0xffffffffu : 0u;
  i3.x = i4.x ? asuint(1.0) : i3.x;
  i4.x = asuint(r4.w * hdrScale);
  i3.x = asuint(asfloat(i3.x) * asfloat(i4.x));
  i3.xyz = asuint(asfloat(i3.xxx) * (float3(asfloat(i3.y), asfloat(i3.z), r3.w)));
  i4.xy = uint2(in_SV_POSITION0.xy);
  i4.z = asuint(max(in_SV_POSITION0.z, 1e-08));
  i4.z = asuint(1.0 / asfloat(i4.z));
  {
    float2 dxbc_v = float2(i4.yx);
    r5.x = dxbc_v.x;
    i5.y = asuint(dxbc_v.y);
  }
  r4.w = dot(float2(asfloat(i5.y), r5.x), float2(0.06711056, 0.00583715));
  r4.w = frac(r4.w);
  {
    float2 dxbc_v = (float2(asfloat(i4.z), r4.w)) * (float2(0.0078125, 52.982918));
    r4.w = dxbc_v.y;
    i4.z = asuint(dxbc_v.x);
  }
  r4.w = frac(r4.w);
  r4.w = r4.w * 6.2831855;
  r8.x = sin(r4.w);
  i9.x = asuint(cos(r4.w));
  r4.w = dot(float2(r5.x, asfloat(i5.y)), float2(0.06711056, 0.00583715));
  r4.w = frac(r4.w);
  r4.w = r4.w * 52.982918;
  r4.w = frac(r4.w);
  r4.w = r4.w * 6.2831855;
  r5.x = sin(r4.w);
  r10.x = cos(r4.w);
  i5.yzw = (uint3(gScene.forceViewToNormal, gScene.forceViewToNormal, gScene.forceViewToNormal)) ? i2.xyz : asuint(r7.xyz);
  r6.x = saturate(dot(asfloat(i2.xyz), asfloat(i5.yzw)));
  r4.w = dot(-asfloat(i5.yzw), asfloat(i2.xyz));
  r4.w = r4.w + r4.w;
  r7.xyz = mad(asfloat(i2.xyz), (-r4.www), (-asfloat(i5.yzw)));
  r4.w = asfloat(i6.y) * 17.0;
  r4.w = exp2(r4.w);
  r4.w = r4.w + 2.0;
  r4.w = 2.0 / r4.w;
  r6.z = sqrt(r4.w);
  i6.w = asuint((-asfloat(i6.y)) + 1.0);
  i8.z = asuint(asfloat(i6.w) * 5.0);
  i8.w = asuint(mad(asfloat(i6.w), 5.0, (-2.5)));
  i8.w = asuint(asfloat(i8.w) * 0.4);
  i8.w = asuint(max(asfloat(i8.w), 0));
  i8.w = asuint(asfloat(i8.w) * 100.0);
  i9.yz = asuint(mad((-asfloat(i6.ww)), (float2(10.0, 5.0)), (float2(6.85741, 7.085))));
  i9.y = asuint(exp2(asfloat(i9.y)));
  i9.w = asuint(asfloat(i6.w) * asfloat(i8.z));
  i9.z = asuint(mad((-asfloat(i9.w)), 2.015905, asfloat(i9.z)));
  i9.z = asuint(exp2(asfloat(i9.z)));
  i9.yz = asuint(r6.xx * asfloat(i9.yz));
  i9.yz = asuint(asfloat(i9.yz) * (float2(9.13681, 9.70809)));
  i9.y = asuint(max(asfloat(i9.z), asfloat(i9.y)));
  i9.y = asuint(max(asfloat(i9.y), 1.26816));
  i9.z = asuint((-asint(gScene.numOverrideProbes)) + asint(gScene.numProbes));
  i4.z = asuint(min(asfloat(i4.z), 15.0));
  i4.z = uint(asfloat(i4.z));
  i11.xy = i4.xy >> (uint2(6u, 6u));
  i11.z = asuint(asint(i4.z) << 4);
  i4.x = i9.z & 0xffffffe0u;
  i4.y = asuint((-asint(i4.x)) + asint(i9.z));
  i4.z = 0xffffffe0u & gScene.numProbes;
  i9.w = asuint((-asint(i4.z)) + asint(gScene.numProbes));
  i12.xy = asuint(float2(0, 0));
  i13.w = asuint(0);
  i14.yz = asuint(float2(0, 1.0));
  i15.xy = asuint(float2(0, 0));
  i16.x = asuint(1.0);
  i17.xy = asuint(float2(0, 0));
  i18.xy = asuint(float2(0, 0));
  i19.xyzw = asuint(float4(0, 0, 0, 0));
  i20.yzw = asuint(float3(0, 0, 0));
  i10.y = i4.x;
  while (true) {
    i10.z = i10.y >= gScene.numProbes ? 0xffffffffu : 0u;
    if (i10.z != 0) break;
    i12.z = i10.y >> 5u;
    i13.xyz = asuint(asint(i11.xyz) + asint(i12.xyz));
    i10.z = gProbeCullResults.Load(asint(i13.xyzw));
    i10.w = asint(i4.x) == asint(i10.y) ? 0xffffffffu : 0u;
    i11.w = dxbc_bfi(i4.y, 0u, 0u, i10.z);
    i10.z = i10.w ? i11.w : i10.z;
    i10.w = asint(i4.z) == asint(i10.y) ? 0xffffffffu : 0u;
    i11.w = dxbc_ubfe(i9.w, 0u, i10.z);
    i10.z = i10.w ? i11.w : i10.z;
    i10.w = asuint(asint(i10.y) + asint(gScene.numLights));
    i21.xyzw = i19.xyzw;
    i22.xyz = i20.yzw;
    i11.w = i10.z;
    while (true) {
      if (i11.w == 0) break;
      i12.z = firstbitlow(i11.w);
      i12.w = asuint(1 << asint(i12.z));
      i13.x = i11.w & i12.w;
      if (i13.x != 0) {
        i11.w = i11.w ^ i12.w;
        i12.w = asuint(asint(i10.w) + asint(i12.z));
        i23.xyzw = gCullConstants[i12.w].data[0].xyzw;
        i13.xy = gCullConstants[i12.w].data[1].xy;
        i23.xyz = asuint(asfloat(i23.xyz) + (-in_OFFPOSITION0.xyz));
        i13.z = i23.w;
        i13.xyz = abs(asfloat(i23.xyz)) < asfloat(i13.zxy) ? 0xffffffffu : 0u;
        i12.w = i13.y & i13.x;
        i12.w = i13.z & i12.w;
        if (i12.w != 0) {
          i12.z = asuint(asint(i10.y) + asint(i12.z));
          i23.xyzw = gProbes[i12.z].data[0].wxyz;
          i13.xy = gProbes[i12.z].data[6].xy;
          i16.zw = gProbes[i12.z].data[7].yz;
          i24.xyz = asuint((-asfloat(i23.yzw)) + in_OFFPOSITION0.xyz);
          i12.w = i16.w & 65535u;
          i13.z = dxbc_ubfe(6u, 25u, i16.w);
          i25.xyzw = gReflectionProbeBlends[i12.w].data[0].xyzw;
          i26.xyzw = gReflectionProbeBlends[i12.w].data[1].xyzw;
          i27.xyzw = gReflectionProbeBlends[i12.w].data[2].xyzw;
          i28.xyzw = gReflectionProbeBlends[i12.w].data[3].xyzw;
          i29.xyzw = gReflectionProbeBlends[i12.w].data[4].xyzw;
          i30.xyzw = gReflectionProbeBlends[i12.w].data[5].xyzw;
          i14.w = asuint(dot(asfloat(i25.xyz), asfloat(i24.xyz)));
          i14.w = asuint(saturate(asfloat(i25.w) + asfloat(i14.w)));
          i15.w = asuint(dot(asfloat(i26.xyz), asfloat(i24.xyz)));
          i15.w = asuint(saturate(asfloat(i26.w) + asfloat(i15.w)));
          i14.w = asuint(asfloat(i14.w) * asfloat(i15.w));
          i15.w = asuint(dot(asfloat(i27.xyz), asfloat(i24.xyz)));
          i15.w = asuint(saturate(asfloat(i27.w) + asfloat(i15.w)));
          i14.w = asuint(asfloat(i14.w) * asfloat(i15.w));
          i15.w = asuint(dot(asfloat(i28.xyz), asfloat(i24.xyz)));
          i15.w = asuint(saturate(asfloat(i28.w) + asfloat(i15.w)));
          i14.w = asuint(asfloat(i14.w) * asfloat(i15.w));
          i15.w = asuint(dot(asfloat(i29.xyz), asfloat(i24.xyz)));
          i15.w = asuint(saturate(asfloat(i29.w) + asfloat(i15.w)));
          i14.w = asuint(asfloat(i14.w) * asfloat(i15.w));
          i15.w = asuint(dot(asfloat(i30.xyz), asfloat(i24.xyz)));
          i15.w = asuint(saturate(asfloat(i30.w) + asfloat(i15.w)));
          i14.x = asuint(asfloat(i14.w) * asfloat(i15.w));
          i14.w = i13.x & 1u;
          i14.xw = i14.ww ? i14.xy : i14.zx;
          i15.w = i13.x;
          i25.xy = i14.xw;
          i17.w = 1u;
          while (true) {
            i18.w = asint(i17.w) >= asint(i13.z) ? 0xffffffffu : 0u;
            if (i18.w != 0) break;
            i18.w = asuint(asint(i12.w) + asint(i17.w));
            i26.xyzw = gReflectionProbeBlends[i18.w].data[0].xyzw;
            i27.xyzw = gReflectionProbeBlends[i18.w].data[1].xyzw;
            i28.xyzw = gReflectionProbeBlends[i18.w].data[2].xyzw;
            i29.xyzw = gReflectionProbeBlends[i18.w].data[3].xyzw;
            i30.xyzw = gReflectionProbeBlends[i18.w].data[4].xyzw;
            i31.xyzw = gReflectionProbeBlends[i18.w].data[5].xyzw;
            i18.w = asuint(dot(asfloat(i26.xyz), asfloat(i24.xyz)));
            i18.w = asuint(saturate(asfloat(i26.w) + asfloat(i18.w)));
            i18.w = asuint(asfloat(i18.w) * asfloat(i25.x));
            i23.w = asuint(dot(asfloat(i27.xyz), asfloat(i24.xyz)));
            i23.w = asuint(saturate(asfloat(i27.w) + asfloat(i23.w)));
            i18.w = asuint(asfloat(i18.w) * asfloat(i23.w));
            i23.w = asuint(dot(asfloat(i28.xyz), asfloat(i24.xyz)));
            i23.w = asuint(saturate(asfloat(i28.w) + asfloat(i23.w)));
            i18.w = asuint(asfloat(i18.w) * asfloat(i23.w));
            i23.w = asuint(dot(asfloat(i29.xyz), asfloat(i24.xyz)));
            i23.w = asuint(saturate(asfloat(i29.w) + asfloat(i23.w)));
            i18.w = asuint(asfloat(i18.w) * asfloat(i23.w));
            i23.w = asuint(dot(asfloat(i30.xyz), asfloat(i24.xyz)));
            i23.w = asuint(saturate(asfloat(i30.w) + asfloat(i23.w)));
            i18.w = asuint(asfloat(i18.w) * asfloat(i23.w));
            i23.w = asuint(dot(asfloat(i31.xyz), asfloat(i24.xyz)));
            i23.w = asuint(saturate(asfloat(i31.w) + asfloat(i23.w)));
            i25.x = asuint(asfloat(i18.w) * asfloat(i23.w));
            i24.w = i15.w >> 2u;
            i25.z = dxbc_ubfe(1u, 2u, i15.w);
            i25.w = i24.w & 2u;
            i26.x = asuint(max(asfloat(i25.x), asfloat(i25.y)));
            i18.w = asuint(mad((-asfloat(i18.w)), asfloat(i23.w), 1.0));
            i18.w = asuint(asfloat(i18.w) * asfloat(i25.y));
            i16.y = i25.w ? i18.w : i26.x;
            i25.xy = i25.zz ? i25.xy : i16.xy;
            i17.w = asuint(asint(i17.w) + 1);
            i15.w = i24.w;
          }
          i25.y = asuint(saturate(asfloat(i25.y)));
          i12.w = asuint(asfloat(i13.y) * asfloat(i25.y));
          i13.x = 0 < asfloat(i12.w) ? 0xffffffffu : 0u;
          if (i13.x != 0) {
            i26.xyzw = gProbes[i12.z].data[1].xyzw;
            i27.xyzw = gProbes[i12.z].data[2].yxwz;
            i28.xyzw = gProbes[i12.z].data[3].xyzw;
            i29.xyzw = gProbes[i12.z].data[4].zwxy;
            i30.xyzw = gProbes[i12.z].data[5].xyzw;
            i31.xyzw = gProbes[i12.z].data[8].xyzw;
            i32.xyzw = gProbes[i12.z].data[9].xyzw;
            i33.xyzw = gProbes[i12.z].data[10].xyzw;
            i34.xyzw = gProbes[i12.z].data[11].xyzw;
            i35.xyzw = gProbes[i12.z].data[12].xyzw;
            i36.xyzw = gProbes[i12.z].data[13].xyzw;
            i22.z = asuint(mad(asfloat(i25.y), asfloat(i13.y), asfloat(i22.z)));
            i12.z = asuint(asfloat(i16.z) * asfloat(i12.w));
            i12.w = asuint(dot(r7.xyz, asfloat(i31.xyz)));
            i13.x = asuint(dot(asfloat(i24.xyz), asfloat(i31.xyz)));
            i13.x = asuint((-asfloat(i31.w)) + asfloat(i13.x));
            i13.y = asfloat(i13.x) >= 0 ? 0xffffffffu : 0u;
            i13.x = asuint(max(asfloat(i8.w), abs(asfloat(i13.x))));
            i13.x = i13.y ? i13.x : asuint(-asfloat(i13.x));
            i12.w = asuint(max((-asfloat(i12.w)), 1e-07));
            i12.w = asuint(asfloat(i13.x) / asfloat(i12.w));
            i12.w = asuint(min(abs(asfloat(i12.w)), 131072.0));
            i13.x = asuint(dot(r7.xyz, asfloat(i32.xyz)));
            i13.y = asuint(dot(asfloat(i24.xyz), asfloat(i32.xyz)));
            i13.y = asuint((-asfloat(i32.w)) + asfloat(i13.y));
            i13.z = asfloat(i13.y) >= 0 ? 0xffffffffu : 0u;
            i13.y = asuint(max(asfloat(i8.w), abs(asfloat(i13.y))));
            i13.y = i13.z ? i13.y : asuint(-asfloat(i13.y));
            i13.x = asuint(max((-asfloat(i13.x)), 1e-07));
            i13.x = asuint(asfloat(i13.y) / asfloat(i13.x));
            i12.w = asuint(min(asfloat(i12.w), abs(asfloat(i13.x))));
            i13.x = asuint(dot(r7.xyz, asfloat(i33.xyz)));
            i13.y = asuint(dot(asfloat(i24.xyz), asfloat(i33.xyz)));
            i13.y = asuint((-asfloat(i33.w)) + asfloat(i13.y));
            i13.z = asfloat(i13.y) >= 0 ? 0xffffffffu : 0u;
            i13.y = asuint(max(asfloat(i8.w), abs(asfloat(i13.y))));
            i13.y = i13.z ? i13.y : asuint(-asfloat(i13.y));
            i13.x = asuint(max((-asfloat(i13.x)), 1e-07));
            i13.x = asuint(asfloat(i13.y) / asfloat(i13.x));
            i12.w = asuint(min(asfloat(i12.w), abs(asfloat(i13.x))));
            i13.x = asuint(dot(r7.xyz, asfloat(i34.xyz)));
            i13.y = asuint(dot(asfloat(i24.xyz), asfloat(i34.xyz)));
            i13.y = asuint((-asfloat(i34.w)) + asfloat(i13.y));
            i13.z = asfloat(i13.y) >= 0 ? 0xffffffffu : 0u;
            i13.y = asuint(max(asfloat(i8.w), abs(asfloat(i13.y))));
            i13.y = i13.z ? i13.y : asuint(-asfloat(i13.y));
            i13.x = asuint(max((-asfloat(i13.x)), 1e-07));
            i13.x = asuint(asfloat(i13.y) / asfloat(i13.x));
            i12.w = asuint(min(asfloat(i12.w), abs(asfloat(i13.x))));
            i13.x = asuint(dot(r7.xyz, asfloat(i35.xyz)));
            i13.y = asuint(dot(asfloat(i24.xyz), asfloat(i35.xyz)));
            i13.y = asuint((-asfloat(i35.w)) + asfloat(i13.y));
            i13.z = asfloat(i13.y) >= 0 ? 0xffffffffu : 0u;
            i13.y = asuint(max(asfloat(i8.w), abs(asfloat(i13.y))));
            i13.y = i13.z ? i13.y : asuint(-asfloat(i13.y));
            i13.x = asuint(max((-asfloat(i13.x)), 1e-07));
            i13.x = asuint(asfloat(i13.y) / asfloat(i13.x));
            i12.w = asuint(min(asfloat(i12.w), abs(asfloat(i13.x))));
            i13.x = asuint(dot(r7.xyz, asfloat(i36.xyz)));
            i13.y = asuint(dot(asfloat(i24.xyz), asfloat(i36.xyz)));
            i13.y = asuint((-asfloat(i36.w)) + asfloat(i13.y));
            i13.z = asfloat(i13.y) >= 0 ? 0xffffffffu : 0u;
            i13.y = asuint(max(asfloat(i8.w), abs(asfloat(i13.y))));
            i13.y = i13.z ? i13.y : asuint(-asfloat(i13.y));
            i13.x = asuint(max((-asfloat(i13.x)), 1e-07));
            i13.x = asuint(asfloat(i13.y) / asfloat(i13.x));
            i12.w = asuint(min(asfloat(i12.w), abs(asfloat(i13.x))));
            i13.x = i28.w;
            i13.yz = i29.zw;
            i13.xyz = asuint(asfloat(i24.xyz) + asfloat(i13.xyz));
            i13.xyz = asuint(mad(r7.xyz, asfloat(i12.www), asfloat(i13.xyz)));
            i14.x = asuint(dot(asfloat(i13.xyz), asfloat(i13.xyz)));
            i14.x = asuint(sqrt(asfloat(i14.x)));
            i12.w = asuint(asfloat(i12.w) / asfloat(i14.x));
            i12.w = asuint(asfloat(i12.w) + asfloat(i12.w));
            i12.w = asuint(sqrt(asfloat(i12.w)));
            i12.w = asuint(mad(asfloat(i6.w), 5.0, asfloat(i12.w)));
            i12.w = asuint(asfloat(i12.w) + (-0.8448));
            i23.y = i26.z;
            i23.z = i27.x;
            i31.x = asuint(dot(asfloat(i13.xyz), asfloat(i23.xyz)));
            i32.xy = i26.xw;
            i32.z = i27.w;
            i31.y = asuint(dot(asfloat(i13.xyz), asfloat(i32.xyz)));
            i27.x = i26.y;
            i31.z = asuint(dot(asfloat(i13.xyz), asfloat(i27.xyz)));
            i13.x = dxbc_ubfe(9u, 16u, i16.w);
            i31.w = asuint(float(i13.x));
            i13.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i31.xyzw), asfloat(i12.w)).xyz);
            i26.x = asuint(dot(asfloat(i24.xyz), asfloat(i23.xyz)));
            i26.y = asuint(dot(asfloat(i24.xyz), asfloat(i32.xyz)));
            i26.z = asuint(dot(asfloat(i24.xyz), asfloat(i27.xyz)));
            i16.yzw = asuint(saturate(mad(asfloat(i26.xyz), asfloat(i28.xyz), (float3(0.5, 0.5, 0.5)))));
            i29.z = i30.x;
            i16.yzw = asuint(mad(asfloat(i16.yzw), asfloat(i29.xyz), asfloat(i30.yzw)));
            i31.x = asuint(dot(asfloat(i2.xyz), asfloat(i23.xyz)));
            i31.y = asuint(dot(asfloat(i2.xyz), asfloat(i32.xyz)));
            i31.z = asuint(dot(asfloat(i2.xyz), asfloat(i27.xyz)));
            i23.xyz = (float3(0, 0, 0)) < asfloat(i31.xyz) ? 0xffffffffu : 0u;
            i15.z = asuint(i23.x ? 0 : 0.5);
            i24.xyz = asuint(asfloat(i15.xyz) + asfloat(i16.yzw));
            i24.xyz = asuint(gProbeXArray.SampleLevel(gBilinearClampSampler, asfloat(i24.xyz), 0).xyz);
            i25.xzw = asuint(asfloat(i31.xyz) * asfloat(i31.xyz));
            i25.xzw = asuint(asfloat(i12.zzz) * asfloat(i25.xzw));
            i17.z = asuint(i23.y ? 0 : 0.5);
            i23.xyw = asuint(asfloat(i16.yzw) + asfloat(i17.xyz));
            i23.xyw = asuint(gProbeYArray.SampleLevel(gBilinearClampSampler, asfloat(i23.xyw), 0).xyz);
            i23.xyw = asuint(asfloat(i25.zzz) * asfloat(i23.xyw));
            i23.xyw = asuint(mad(asfloat(i24.xyz), asfloat(i25.xxx), asfloat(i23.xyw)));
            r18.z = i23.z ? 0 : 0.5;
            i16.yzw = asuint(asfloat(i16.yzw) + (float3(asfloat(i18.x), asfloat(i18.y), r18.z)));
            i16.yzw = asuint(gProbeZArray.SampleLevel(gBilinearClampSampler, asfloat(i16.yzw), 0).xyz);
            i16.yzw = asuint(mad(asfloat(i16.yzw), asfloat(i25.www), asfloat(i23.xyw)));
            i23.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i31.xyzw), 6.0).xyz);
            i24.xyz = asuint(asfloat(i16.yzw) * asfloat(i23.xyz));
            i12.w = asuint(dot(asfloat(i24.xyz), float3(0.2126, 0.7152, 0.0722)));
            i21.xyz = asuint(mad(asfloat(i16.yzw), asfloat(i23.xyz), asfloat(i21.xyz)));
            i14.x = asuint(asfloat(i9.y) * asfloat(i12.w));
            i13.xyz = asuint(asfloat(i12.zzz) * asfloat(i13.xyz));
            i12.z = asuint(dot(asfloat(i13.xyz), float3(0.2126, 0.7152, 0.0722)));
            i12.z = asuint(mad(asfloat(i9.y), asfloat(i12.w), asfloat(i12.z)));
            i12.z = asuint(asfloat(i14.x) / asfloat(i12.z));
            i23.x = i21.w;
            i23.yz = i22.xy;
            i22.xyw = asuint(mad(asfloat(i13.yzx), asfloat(i12.zzz), asfloat(i23.yzx)));
            i21.w = i22.w;
          }
        }
      }
    }
    i19.xyzw = i21.xyzw;
    i20.yzw = i22.xyz;
    i10.y = asuint(asint(i10.y) + 32);
  }
  i4.z = asfloat(i20.w) < 1.0 ? 0xffffffffu : 0u;
  if (i4.z != 0) {
    i12.xy = asuint(float2(0, 0));
    i13.w = asuint(0);
    i14.yz = asuint(float2(0, 1.0));
    i15.xy = asuint(float2(0, 0));
    i16.x = asuint(1.0);
    i17.xy = asuint(float2(0, 0));
    i18.xy = asuint(float2(0, 0));
    i21.x = i19.w;
    i21.yzw = i20.yzw;
    i10.yzw = i19.xyz;
    i4.z = i20.w;
    i9.w = asuint(0);
    while (true) {
      i11.w = i9.w >= i9.z ? 0xffffffffu : 0u;
      if (i11.w != 0) break;
      i12.z = i9.w >> 5u;
      i13.xyz = asuint(asint(i11.xyz) + asint(i12.xyz));
      i11.w = gProbeCullResults.Load(asint(i13.xyzw));
      i12.z = asint(i4.x) == asint(i9.w) ? 0xffffffffu : 0u;
      i12.w = dxbc_ubfe(i4.y, 0u, i11.w);
      i11.w = i12.z ? i12.w : i11.w;
      i12.z = asuint(asint(i9.w) + asint(gScene.numLights));
      i22.xyzw = i21.xyzw;
      i13.xyz = i10.yzw;
      i12.w = i4.z;
      i14.w = i11.w;
      while (true) {
        if (i14.w == 0) break;
        i15.w = firstbitlow(i14.w);
        i16.z = asuint(1 << asint(i15.w));
        i16.w = i14.w & i16.z;
        if (i16.w != 0) {
          i14.w = i14.w ^ i16.z;
          i16.z = asuint(asint(i12.z) + asint(i15.w));
          i23.xyzw = gCullConstants[i16.z].data[0].xyzw;
          i24.xy = gCullConstants[i16.z].data[1].xy;
          i23.xyz = asuint(asfloat(i23.xyz) + (-in_OFFPOSITION0.xyz));
          i24.z = i23.w;
          i23.xyz = abs(asfloat(i23.xyz)) < asfloat(i24.zxy) ? 0xffffffffu : 0u;
          i16.z = i23.y & i23.x;
          i16.z = i23.z & i16.z;
          if (i16.z != 0) {
            i15.w = asuint(asint(i9.w) + asint(i15.w));
            i23.xyzw = gProbes[i15.w].data[0].wxyz;
            i16.zw = gProbes[i15.w].data[6].xy;
            i24.xy = gProbes[i15.w].data[7].yz;
            i25.xyz = asuint((-asfloat(i23.yzw)) + in_OFFPOSITION0.xyz);
            i17.w = i24.y & 65535u;
            i18.w = dxbc_ubfe(6u, 25u, i24.y);
            i26.xyzw = gReflectionProbeBlends[i17.w].data[0].xyzw;
            i27.xyzw = gReflectionProbeBlends[i17.w].data[1].xyzw;
            i28.xyzw = gReflectionProbeBlends[i17.w].data[2].xyzw;
            i29.xyzw = gReflectionProbeBlends[i17.w].data[3].xyzw;
            i30.xyzw = gReflectionProbeBlends[i17.w].data[4].xyzw;
            i31.xyzw = gReflectionProbeBlends[i17.w].data[5].xyzw;
            i23.w = asuint(dot(asfloat(i26.xyz), asfloat(i25.xyz)));
            i23.w = asuint(saturate(asfloat(i26.w) + asfloat(i23.w)));
            i24.z = asuint(dot(asfloat(i27.xyz), asfloat(i25.xyz)));
            i24.z = asuint(saturate(asfloat(i27.w) + asfloat(i24.z)));
            i23.w = asuint(asfloat(i23.w) * asfloat(i24.z));
            i24.z = asuint(dot(asfloat(i28.xyz), asfloat(i25.xyz)));
            i24.z = asuint(saturate(asfloat(i28.w) + asfloat(i24.z)));
            i23.w = asuint(asfloat(i23.w) * asfloat(i24.z));
            i24.z = asuint(dot(asfloat(i29.xyz), asfloat(i25.xyz)));
            i24.z = asuint(saturate(asfloat(i29.w) + asfloat(i24.z)));
            i23.w = asuint(asfloat(i23.w) * asfloat(i24.z));
            i24.z = asuint(dot(asfloat(i30.xyz), asfloat(i25.xyz)));
            i24.z = asuint(saturate(asfloat(i30.w) + asfloat(i24.z)));
            i23.w = asuint(asfloat(i23.w) * asfloat(i24.z));
            i24.z = asuint(dot(asfloat(i31.xyz), asfloat(i25.xyz)));
            i24.z = asuint(saturate(asfloat(i31.w) + asfloat(i24.z)));
            i14.x = asuint(asfloat(i23.w) * asfloat(i24.z));
            i23.w = i16.z & 1u;
            i24.zw = i23.ww ? i14.xy : i14.zx;
            i14.x = i16.z;
            i26.xy = i24.zw;
            i23.w = 1u;
            while (true) {
              i25.w = asint(i23.w) >= asint(i18.w) ? 0xffffffffu : 0u;
              if (i25.w != 0) break;
              i25.w = asuint(asint(i17.w) + asint(i23.w));
              i27.xyzw = gReflectionProbeBlends[i25.w].data[0].xyzw;
              i28.xyzw = gReflectionProbeBlends[i25.w].data[1].xyzw;
              i29.xyzw = gReflectionProbeBlends[i25.w].data[2].xyzw;
              i30.xyzw = gReflectionProbeBlends[i25.w].data[3].xyzw;
              i31.xyzw = gReflectionProbeBlends[i25.w].data[4].xyzw;
              i32.xyzw = gReflectionProbeBlends[i25.w].data[5].xyzw;
              i25.w = asuint(dot(asfloat(i27.xyz), asfloat(i25.xyz)));
              i25.w = asuint(saturate(asfloat(i27.w) + asfloat(i25.w)));
              i25.w = asuint(asfloat(i25.w) * asfloat(i26.x));
              i26.z = asuint(dot(asfloat(i28.xyz), asfloat(i25.xyz)));
              i26.z = asuint(saturate(asfloat(i28.w) + asfloat(i26.z)));
              i25.w = asuint(asfloat(i25.w) * asfloat(i26.z));
              i26.z = asuint(dot(asfloat(i29.xyz), asfloat(i25.xyz)));
              i26.z = asuint(saturate(asfloat(i29.w) + asfloat(i26.z)));
              i25.w = asuint(asfloat(i25.w) * asfloat(i26.z));
              i26.z = asuint(dot(asfloat(i30.xyz), asfloat(i25.xyz)));
              i26.z = asuint(saturate(asfloat(i30.w) + asfloat(i26.z)));
              i25.w = asuint(asfloat(i25.w) * asfloat(i26.z));
              i26.z = asuint(dot(asfloat(i31.xyz), asfloat(i25.xyz)));
              i26.z = asuint(saturate(asfloat(i31.w) + asfloat(i26.z)));
              i25.w = asuint(asfloat(i25.w) * asfloat(i26.z));
              i26.z = asuint(dot(asfloat(i32.xyz), asfloat(i25.xyz)));
              i26.z = asuint(saturate(asfloat(i32.w) + asfloat(i26.z)));
              i26.x = asuint(asfloat(i25.w) * asfloat(i26.z));
              i26.w = i14.x >> 2u;
              i27.x = dxbc_ubfe(1u, 2u, i14.x);
              i27.y = i26.w & 2u;
              i27.z = asuint(max(asfloat(i26.x), asfloat(i26.y)));
              i25.w = asuint(mad((-asfloat(i25.w)), asfloat(i26.z), 1.0));
              i25.w = asuint(asfloat(i25.w) * asfloat(i26.y));
              i16.y = i27.y ? i25.w : i27.z;
              i26.xy = i27.xx ? i26.xy : i16.xy;
              i23.w = asuint(asint(i23.w) + 1);
              i14.x = i26.w;
            }
            i14.x = asuint(saturate((-asfloat(i12.w)) + asfloat(i26.y)));
            i16.y = asuint(asfloat(i16.w) * asfloat(i14.x));
            i16.z = 0 < asfloat(i16.y) ? 0xffffffffu : 0u;
            if (i16.z != 0) {
              i27.xyzw = gProbes[i15.w].data[1].xyzw;
              i28.xyzw = gProbes[i15.w].data[2].yxwz;
              i29.xyzw = gProbes[i15.w].data[3].xyzw;
              i30.xyzw = gProbes[i15.w].data[4].zwxy;
              i31.xyzw = gProbes[i15.w].data[5].xyzw;
              i32.xyzw = gProbes[i15.w].data[8].xyzw;
              i33.xyzw = gProbes[i15.w].data[9].xyzw;
              i34.xyzw = gProbes[i15.w].data[10].xyzw;
              i35.xyzw = gProbes[i15.w].data[11].xyzw;
              i36.xyzw = gProbes[i15.w].data[12].xyzw;
              i37.xyzw = gProbes[i15.w].data[13].xyzw;
              i22.w = asuint(mad(asfloat(i14.x), asfloat(i16.w), asfloat(i22.w)));
              i14.x = asuint(asfloat(i24.x) * asfloat(i16.y));
              i15.w = asuint(dot(r7.xyz, asfloat(i32.xyz)));
              i16.y = asuint(dot(asfloat(i25.xyz), asfloat(i32.xyz)));
              i16.y = asuint((-asfloat(i32.w)) + asfloat(i16.y));
              i16.z = asfloat(i16.y) >= 0 ? 0xffffffffu : 0u;
              i16.y = asuint(max(asfloat(i8.w), abs(asfloat(i16.y))));
              i16.y = i16.z ? i16.y : asuint(-asfloat(i16.y));
              i15.w = asuint(max((-asfloat(i15.w)), 1e-07));
              i15.w = asuint(asfloat(i16.y) / asfloat(i15.w));
              i15.w = asuint(min(abs(asfloat(i15.w)), 131072.0));
              i16.y = asuint(dot(r7.xyz, asfloat(i33.xyz)));
              i16.z = asuint(dot(asfloat(i25.xyz), asfloat(i33.xyz)));
              i16.z = asuint((-asfloat(i33.w)) + asfloat(i16.z));
              i16.w = asfloat(i16.z) >= 0 ? 0xffffffffu : 0u;
              i16.z = asuint(max(asfloat(i8.w), abs(asfloat(i16.z))));
              i16.z = i16.w ? i16.z : asuint(-asfloat(i16.z));
              i16.y = asuint(max((-asfloat(i16.y)), 1e-07));
              i16.y = asuint(asfloat(i16.z) / asfloat(i16.y));
              i15.w = asuint(min(asfloat(i15.w), abs(asfloat(i16.y))));
              i16.y = asuint(dot(r7.xyz, asfloat(i34.xyz)));
              i16.z = asuint(dot(asfloat(i25.xyz), asfloat(i34.xyz)));
              i16.z = asuint((-asfloat(i34.w)) + asfloat(i16.z));
              i16.w = asfloat(i16.z) >= 0 ? 0xffffffffu : 0u;
              i16.z = asuint(max(asfloat(i8.w), abs(asfloat(i16.z))));
              i16.z = i16.w ? i16.z : asuint(-asfloat(i16.z));
              i16.y = asuint(max((-asfloat(i16.y)), 1e-07));
              i16.y = asuint(asfloat(i16.z) / asfloat(i16.y));
              i15.w = asuint(min(asfloat(i15.w), abs(asfloat(i16.y))));
              i16.y = asuint(dot(r7.xyz, asfloat(i35.xyz)));
              i16.z = asuint(dot(asfloat(i25.xyz), asfloat(i35.xyz)));
              i16.z = asuint((-asfloat(i35.w)) + asfloat(i16.z));
              i16.w = asfloat(i16.z) >= 0 ? 0xffffffffu : 0u;
              i16.z = asuint(max(asfloat(i8.w), abs(asfloat(i16.z))));
              i16.z = i16.w ? i16.z : asuint(-asfloat(i16.z));
              i16.y = asuint(max((-asfloat(i16.y)), 1e-07));
              i16.y = asuint(asfloat(i16.z) / asfloat(i16.y));
              i15.w = asuint(min(asfloat(i15.w), abs(asfloat(i16.y))));
              i16.y = asuint(dot(r7.xyz, asfloat(i36.xyz)));
              i16.z = asuint(dot(asfloat(i25.xyz), asfloat(i36.xyz)));
              i16.z = asuint((-asfloat(i36.w)) + asfloat(i16.z));
              i16.w = asfloat(i16.z) >= 0 ? 0xffffffffu : 0u;
              i16.z = asuint(max(asfloat(i8.w), abs(asfloat(i16.z))));
              i16.z = i16.w ? i16.z : asuint(-asfloat(i16.z));
              i16.y = asuint(max((-asfloat(i16.y)), 1e-07));
              i16.y = asuint(asfloat(i16.z) / asfloat(i16.y));
              i15.w = asuint(min(asfloat(i15.w), abs(asfloat(i16.y))));
              i16.y = asuint(dot(r7.xyz, asfloat(i37.xyz)));
              i16.z = asuint(dot(asfloat(i25.xyz), asfloat(i37.xyz)));
              i16.z = asuint((-asfloat(i37.w)) + asfloat(i16.z));
              i16.w = asfloat(i16.z) >= 0 ? 0xffffffffu : 0u;
              i16.z = asuint(max(asfloat(i8.w), abs(asfloat(i16.z))));
              i16.z = i16.w ? i16.z : asuint(-asfloat(i16.z));
              i16.y = asuint(max((-asfloat(i16.y)), 1e-07));
              i16.y = asuint(asfloat(i16.z) / asfloat(i16.y));
              i15.w = asuint(min(asfloat(i15.w), abs(asfloat(i16.y))));
              i32.x = i29.w;
              i32.yz = i30.zw;
              i16.yzw = asuint(asfloat(i25.xyz) + asfloat(i32.xyz));
              i16.yzw = asuint(mad(r7.xyz, asfloat(i15.www), asfloat(i16.yzw)));
              i17.w = asuint(dot(asfloat(i16.yzw), asfloat(i16.yzw)));
              i17.w = asuint(sqrt(asfloat(i17.w)));
              i15.w = asuint(asfloat(i15.w) / asfloat(i17.w));
              i15.w = asuint(asfloat(i15.w) + asfloat(i15.w));
              i15.w = asuint(sqrt(asfloat(i15.w)));
              i15.w = asuint(mad(asfloat(i6.w), 5.0, asfloat(i15.w)));
              i15.w = asuint(asfloat(i15.w) + (-0.8448));
              i23.y = i27.z;
              i23.z = i28.x;
              i32.x = asuint(dot(asfloat(i16.yzw), asfloat(i23.xyz)));
              i33.xy = i27.xw;
              i33.z = i28.w;
              i32.y = asuint(dot(asfloat(i16.yzw), asfloat(i33.xyz)));
              i28.x = i27.y;
              i32.z = asuint(dot(asfloat(i16.yzw), asfloat(i28.xyz)));
              i16.y = dxbc_ubfe(9u, 16u, i24.y);
              i32.w = asuint(float(i16.y));
              i16.yzw = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i32.xyzw), asfloat(i15.w)).xyz);
              i24.x = asuint(dot(asfloat(i25.xyz), asfloat(i23.xyz)));
              i24.y = asuint(dot(asfloat(i25.xyz), asfloat(i33.xyz)));
              i24.z = asuint(dot(asfloat(i25.xyz), asfloat(i28.xyz)));
              i24.xyz = asuint(saturate(mad(asfloat(i24.xyz), asfloat(i29.xyz), (float3(0.5, 0.5, 0.5)))));
              i30.z = i31.x;
              i24.xyz = asuint(mad(asfloat(i24.xyz), asfloat(i30.xyz), asfloat(i31.yzw)));
              i32.x = asuint(dot(asfloat(i2.xyz), asfloat(i23.xyz)));
              i32.y = asuint(dot(asfloat(i2.xyz), asfloat(i33.xyz)));
              i32.z = asuint(dot(asfloat(i2.xyz), asfloat(i28.xyz)));
              i23.xyz = (float3(0, 0, 0)) < asfloat(i32.xyz) ? 0xffffffffu : 0u;
              i15.z = asuint(i23.x ? 0 : 0.5);
              i25.xyz = asuint(asfloat(i15.xyz) + asfloat(i24.xyz));
              i25.xyz = asuint(gProbeXArray.SampleLevel(gBilinearClampSampler, asfloat(i25.xyz), 0).xyz);
              i26.xzw = asuint(asfloat(i32.xyz) * asfloat(i32.xyz));
              i26.xzw = asuint(asfloat(i14.xxx) * asfloat(i26.xzw));
              i17.z = asuint(i23.y ? 0 : 0.5);
              i23.xyw = asuint(asfloat(i17.xyz) + asfloat(i24.xyz));
              i23.xyw = asuint(gProbeYArray.SampleLevel(gBilinearClampSampler, asfloat(i23.xyw), 0).xyz);
              i23.xyw = asuint(asfloat(i26.zzz) * asfloat(i23.xyw));
              i23.xyw = asuint(mad(asfloat(i25.xyz), asfloat(i26.xxx), asfloat(i23.xyw)));
              r18.z = i23.z ? 0 : 0.5;
              i24.xyz = asuint((float3(asfloat(i18.x), asfloat(i18.y), r18.z)) + asfloat(i24.xyz));
              i24.xyz = asuint(gProbeZArray.SampleLevel(gBilinearClampSampler, asfloat(i24.xyz), 0).xyz);
              i23.xyz = asuint(mad(asfloat(i24.xyz), asfloat(i26.www), asfloat(i23.xyw)));
              i24.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i32.xyzw), 6.0).xyz);
              i25.xyz = asuint(asfloat(i23.xyz) * asfloat(i24.xyz));
              i15.z = asuint(dot(asfloat(i25.xyz), float3(0.2126, 0.7152, 0.0722)));
              i13.xyz = asuint(mad(asfloat(i23.xyz), asfloat(i24.xyz), asfloat(i13.xyz)));
              i15.w = asuint(asfloat(i9.y) * asfloat(i15.z));
              i16.yzw = asuint(asfloat(i14.xxx) * asfloat(i16.yzw));
              i14.x = asuint(dot(asfloat(i16.yzw), float3(0.2126, 0.7152, 0.0722)));
              i14.x = asuint(mad(asfloat(i9.y), asfloat(i15.z), asfloat(i14.x)));
              i14.x = asuint(asfloat(i15.w) / asfloat(i14.x));
              i22.xyz = asuint(mad(asfloat(i16.yzw), asfloat(i14.xxx), asfloat(i22.xyz)));
            }
          }
        }
      }
      i21.xyzw = i22.xyzw;
      i10.yzw = i13.xyz;
      i9.w = asuint(asint(i9.w) + 32);
    }
    i20.xyzw = i21.zxyw;
    i19.xyz = i10.yzw;
    i20.xyzw = i20.yzxw;
  } else {
    i20.x = i19.w;
  }
  i4.x = asuint(max(asfloat(i20.w), 1.0));
  i4.x = asuint(rcp(asfloat(i4.x)));
  i20.w = asuint(saturate(asfloat(i20.w)));
  i9.yzw = asuint(asfloat(i4.xxx) * asfloat(i19.xyz));
  i10.yzw = asuint(asfloat(i4.xxx) * asfloat(i20.xyz));
  i4.y = asfloat(i20.w) < 0.99 ? 0xffffffffu : 0u;
  if (i4.y != 0) {
    i4.y = asuint((-asfloat(i20.w)) + 1.0);
    i4.z = asuint(asfloat(i4.y) * gScene.sun.globalProbeExposure);
    i12.xyz = asuint(in_OFFPOSITION0.xyz + (-asfloat(gScene.globalProbe.data[0].xyz)));
    i13.x = asuint(asfloat(i12.x) * asfloat(gScene.globalProbe.data[0].w));
    i13.yz = asuint(asfloat(i12.yz) * asfloat(gScene.globalProbe.data[1].xy));
    i12.xyz = asuint(saturate(asfloat(i13.xyz) + (float3(0.5, 0.5, 0.5))));
    i13.xy = asuint(asfloat(i12.xy) * asfloat(gScene.globalProbe.data[1].zw));
    i13.z = asuint(asfloat(i12.z) * asfloat(gScene.globalProbe.data[2].x));
    i12.xyz = asuint(asfloat(i13.xyz) + asfloat(gScene.globalProbe.data[2].yzw));
    i13.xyz = (float3(0, 0, 0)) < asfloat(i2.xyz) ? 0xffffffffu : 0u;
    i13.xyz = asuint(i13.xyz ? (float3(0, 0, 0)) : (float3(0.5, 0.5, 0.5)));
    i13.w = asuint(0);
    i14.xyz = asuint(asfloat(i12.xyz) + asfloat(i13.wwx));
    i14.xyz = asuint(gProbeXArray.SampleLevel(gBilinearClampSampler, asfloat(i14.xyz), 0).xyz);
    i15.xyz = asuint(asfloat(i2.xyz) * asfloat(i2.xyz));
    i15.xyz = asuint(asfloat(i4.zzz) * asfloat(i15.xyz));
    i16.xyz = asuint(asfloat(i12.xyz) + asfloat(i13.wwy));
    i16.xyz = asuint(gProbeYArray.SampleLevel(gBilinearClampSampler, asfloat(i16.xyz), 0).xyz);
    i16.xyz = asuint(asfloat(i15.yyy) * asfloat(i16.xyz));
    i14.xyz = asuint(mad(asfloat(i14.xyz), asfloat(i15.xxx), asfloat(i16.xyz)));
    i12.xyz = asuint(asfloat(i12.xyz) + asfloat(i13.wwz));
    i12.xyz = asuint(gProbeZArray.SampleLevel(gBilinearClampSampler, asfloat(i12.xyz), 0).xyz);
    i12.xyz = asuint(mad(asfloat(i12.xyz), asfloat(i15.zzz), asfloat(i14.xyz)));
    i2.w = asuint(0);
    i13.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i2.xyzw), 6.0).xyz);
    i12.xyz = asuint(asfloat(i12.xyz) * asfloat(i13.xyz));
    i2.w = asuint(dot(asfloat(i12.xyz), float3(0.2126, 0.7152, 0.0722)));
    i9.yzw = asuint(mad(asfloat(i19.xyz), asfloat(i4.xxx), asfloat(i12.xyz)));
    i7.w = asuint(0);
    i12.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, float4(r7.x, r7.y, r7.z, asfloat(i7.w)), asfloat(i8.z)).xyz);
    i4.x = asuint(mad(gScene.sun.globalProbeExposure, asfloat(i4.y), (-asfloat(i2.w))));
    i2.w = asuint(mad(asfloat(i6.y), asfloat(i4.x), asfloat(i2.w)));
    i10.yzw = asuint(mad(asfloat(i12.xyz), asfloat(i2.www), asfloat(i10.yzw)));
  }
  i2.w = asuint(asfloat(i1.x) + r6.x);
  i2.w = asuint(log2(abs(asfloat(i2.w))));
  i2.w = asuint(asfloat(i2.w) * r6.z);
  i2.w = asuint(exp2(asfloat(i2.w)));
  i2.w = asuint(asfloat(i1.x) + asfloat(i2.w));
  i2.w = asuint(saturate(asfloat(i2.w) + (-1.0)));
  i12.xyz = asuint(asfloat(i1.xxx) * asfloat(i9.yzw));
  i4.xy = asuint(mad((float2(r6.x, asfloat(i6.y))), (float2(0.984375, 0.984375)), (float2(0.0078125, 0.0078125))));
  i4.xy = asuint(gEnvBRDFGeneric.SampleLevel(gBilinearClampSampler, asfloat(i4.xy), 0).xy);
  i9.yzw = asuint(asfloat(i2.www) * asfloat(i10.yzw));
  i13.xyz = asuint(asfloat(i4.xxx) * asfloat(i9.zwy));
  i4.xyz = asuint(asfloat(i4.yyy) * asfloat(i9.yzw));
  i1.x = asuint(sqrt(r6.z));
  i1.x = asuint(mad(asfloat(i1.x), 0.5, 0.5));
  i1.x = asuint(asfloat(i1.x) * asfloat(i1.x));
  i2.w = asuint(asfloat(i1.x) * 0.5);
  i1.x = asuint(mad((-asfloat(i1.x)), 0.5, 1.0));
  i6.y = asuint(mad(r6.x, asfloat(i1.x), asfloat(i2.w)));
  i1.x = asuint(asfloat(i1.x) * asfloat(i6.y));
  i2.w = asuint(asfloat(i2.w) * asfloat(i6.y));
  i6.y = asuint(dot(asfloat(i2.xyz), gScene.sun.wldDir.xyz));
  i6.w = asuint(saturate(asfloat(i6.y)));
  i7.w = 0 >= asfloat(i6.w) ? 0xffffffffu : 0u;
  if (i7.w != 0) {
    i8.z = asuint(0);
  }
  if (i7.w == 0) {
    i7.w = 1 == asint(gScene.sun.toolsGfxDisableSunShadow) ? 0xffffffffu : 0u;
    i8.z = i7.w ? asuint(1.0) : i8.z;
    if (i7.w == 0) {
      i9.yzw = asuint(in_OFFPOSITION0.yyy * (float3(gScene.sun.sstLightingConstants.offToPinTransform._m10, gScene.sun.sstLightingConstants.offToPinTransform._m11, gScene.sun.sstLightingConstants.offToPinTransform._m12)));
      i9.yzw = asuint(mad(in_OFFPOSITION0.xxx, (float3(gScene.sun.sstLightingConstants.offToPinTransform._m00, gScene.sun.sstLightingConstants.offToPinTransform._m01, gScene.sun.sstLightingConstants.offToPinTransform._m02)), asfloat(i9.yzw)));
      i9.yzw = asuint(mad(in_OFFPOSITION0.zzz, (float3(gScene.sun.sstLightingConstants.offToPinTransform._m20, gScene.sun.sstLightingConstants.offToPinTransform._m21, gScene.sun.sstLightingConstants.offToPinTransform._m22)), asfloat(i9.yzw)));
      i9.yzw = asuint(asfloat(i9.yzw) + (float3(gScene.sun.sstLightingConstants.offToPinTransform._m30, gScene.sun.sstLightingConstants.offToPinTransform._m31, gScene.sun.sstLightingConstants.offToPinTransform._m32)));
      i7.w = asuint(asfloat(i9.w) + (-gScene.sun.splitDepthOffset));
      i7.w = asuint(mad((-asfloat(i7.w)), 6.1035156e-05, 1.0));
      i8.w = asuint(saturate(asfloat(i7.w)));
      i8.w = asfloat(i7.w) == asfloat(i8.w) ? 0xffffffffu : 0u;
      if (i8.w != 0) {
        i8.w = asuint(0);
        i10.y = asuint(0);
        while (true) {
          i10.z = asfloat(i8.w) >= 3.0 ? 0xffffffffu : 0u;
          if (i10.z != 0) break;
          i10.z = uint(asfloat(i8.w));
          i14.xy = asuint(asfloat(i9.yz) + (-gScene.sun.splitPinTransform[asint(i10.z)].xy));
          i10.w = asuint(max(abs(asfloat(i14.y)), abs(asfloat(i14.x))));
          i10.y = asuint(asfloat(i10.w) * gScene.sun.splitPinTransform[asint(i10.z)].z);
          i10.z = asfloat(i10.y) < 1.0 ? 0xffffffffu : 0u;
          if (i10.z != 0) {
            break;
          }
          i8.w = asuint(asfloat(i8.w) + 1.0);
          i10.y = asuint(0);
        }
      } else {
        i8.w = asuint(3.0);
        i10.y = asuint(0);
      }
      i10.z = asfloat(i8.w) >= 3.0 ? 0xffffffffu : 0u;
      if (i10.z != 0) {
        i14.xyz = asuint((float3(128.0, 0.5, 0.5)) * (float3(gScene.sun.sstLightingConstants.constants.inchesPerTexel, gScene.sun.sstLightingConstants.constants.dimensionInTiles.x, gScene.sun.sstLightingConstants.constants.dimensionInTiles.y)));
        i15.xz = asuint(rcp(asfloat(i14.xx)));
        i15.y = asuint(-asfloat(i15.z));
        i14.xyz = asuint(mad(asfloat(i9.yzy), asfloat(i15.xyz), asfloat(i14.yzy)));
        i15.xyz = asuint((float3(-0.0078125, -0.0078125, -0.0078125)) + gScene.sun.sstLightingConstants.constants.dimensionInTiles.xyx);
        i14.xyz = asuint(max(asfloat(i14.xyz), (float3(0, 0, 0))));
        i14.xyz = asuint(min(asfloat(i15.xyz), asfloat(i14.xyz)));
        i15.xy = asuint(asfloat(i14.zy) * (float2(gScene.sun.sstLightingConstants.coordScale, gScene.sun.sstLightingConstants.coordScale)));
        i15.xy = asuint(floor(asfloat(i15.xy)));
        i10.w = asuint(asfloat(i15.y) * gScene.sun.sstLightingConstants.constants.dimensionInTiles.x);
        i10.w = asuint(mad(asfloat(i10.w), gScene.sun.sstLightingConstants.coordScale, asfloat(i15.x)));
        i10.w = uint(asfloat(i10.w));
        i10.w = asuint(asint(i10.w) + asint(gScene.sun.sstLightingConstants.rootOffset));
        i11.w = gSunShadowTree[i10.w];
        i14.w = i11.w & 0x40000000u;
        i15.x = asuint(asint(i11.w) << 2);
        if (i14.w == 0) {
          i14.w = i11.w & 0x01ffffffu;
          i16.x = asuint(asint(i10.w) + asint(i14.w));
          i10.w = i11.w >> 25u;
          i10.w = asuint(float(i10.w));
          i14.xyz = asuint(asfloat(i10.www) * asfloat(i14.xyz));
          i14.xyz = asuint(frac(asfloat(i14.xyz)));
          i14.xyz = asuint(asfloat(i14.xyz) * (float3(128.0, 128.0, 128.0)));
          i14.xyz = uint3(asfloat(i14.xyz));
          i16.z = gSunShadowTree[i16.x];
          i15.yz = i14.zy >> (uint2(6u, 6u));
          i10.w = i16.z & 0xc0000000u;
          i11.w = asuint(asint(i16.x) + 1);
          i11.w = gSunShadowTree[i11.w];
          i11.w = i15.z ? i16.z : i11.w;
          i14.w = i11.w >> 13u;
          i11.w = i15.y ? i14.w : i11.w;
          i11.w = i11.w & 8191u;
          i17.x = asuint(asint(i11.w) + asint(i16.x));
          i17.z = gSunShadowTree[i17.x];
          i16.y = asuint(0);
          i17.y = 1u;
          i15.yzw = i10.www ? i16.xyz : i17.xyz;
          i17.yz = i10.ww ? (uint2(6u, 1u)) : (uint2(5u, 2u));
          i18.xy = i14.zy >> i17.yy;
          i18.xy = i18.xy & (uint2(1u, 1u));
          i11.w = i15.w & 0xc0000000u;
          i14.w = asuint(asint(i15.y) + 1);
          i14.w = gSunShadowTree[i14.w];
          i14.w = i18.y ? i15.w : i14.w;
          i16.w = i14.w >> 13u;
          i14.w = i18.x ? i16.w : i14.w;
          i14.w = i14.w & 8191u;
          i17.x = asuint(asint(i14.w) + asint(i15.y));
          i17.w = gSunShadowTree[i17.x];
          i15.yzw = i11.www ? i15.yzw : i17.xzw;
          i15.yzw = i10.www ? i16.xyz : i15.yzw;
          i10.w = i15.w & 0xc0000000u;
          if (i10.w == 0) {
            i10.w = asuint((-asint(i15.z)) + 6);
            i16.xy = i14.zy >> i10.ww;
            i10.w = i15.w | 0x40000000u;
            i11.w = dxbc_bfi(1u, 1u, i16.y, 0u);
            i11.w = dxbc_bfi(1u, 0u, i16.x, i11.w);
            i11.w = asuint(asint(i11.w) * 10);
            i10.w = i10.w >> i11.w;
            i10.w = i10.w & 1023u;
            i16.x = asuint(asint(i10.w) + asint(i15.y));
            i16.w = gSunShadowTree[i16.x];
            i16.yz = asuint(asint(i15.zz) + (int2(1, 2)));
            i10.w = asuint((-asint(i16.y)) + 6);
            i17.xy = i14.zy >> i10.ww;
            i10.w = i16.w & 0xc0000000u;
            i11.w = i16.w | 0x40000000u;
            i14.w = dxbc_bfi(1u, 1u, i17.y, 0u);
            i14.w = dxbc_bfi(1u, 0u, i17.x, i14.w);
            i14.w = asuint(asint(i14.w) * 10);
            i11.w = i11.w >> i14.w;
            i11.w = i11.w & 1023u;
            i17.x = asuint(asint(i11.w) + asint(i16.x));
            i17.z = gSunShadowTree[i17.x];
            i17.y = i16.z;
            i17.xyz = i10.www ? i16.xyw : i17.xyz;
            i11.w = asuint((-asint(i17.y)) + 6);
            i16.yz = i14.zy >> i11.ww;
            i11.w = i17.z & 0xc0000000u;
            i14.w = i17.z | 0x40000000u;
            i15.z = dxbc_bfi(1u, 1u, i16.z, 0u);
            i15.z = dxbc_bfi(1u, 0u, i16.y, i15.z);
            i15.z = asuint(asint(i15.z) * 10);
            i14.w = i14.w >> i15.z;
            i14.w = i14.w & 1023u;
            i18.x = asuint(asint(i14.w) + asint(i17.x));
            i18.y = gSunShadowTree[i18.x];
            i16.yz = i11.ww ? i17.xz : i18.xy;
            i15.yw = i10.ww ? i16.xw : i16.yz;
          }
          i10.w = i15.w & 0xc0000000u;
          if (i10.w == 0) {
            i11.w = dxbc_ubfe(14u, 15u, i15.w);
            i11.w = asuint(float(i11.w));
            i11.w = asuint(asfloat(i11.w) * gScene.sun.sstLightingConstants.constants.spanInInches);
            i11.w = asuint(asfloat(i11.w) * 6.103888e-05);
            i16.xy = i15.ww & (uint2(32767u, 0x20000000u));
            i14.w = asuint(float(i16.x));
            i14.w = asuint(asfloat(i14.w) * gScene.sun.sstLightingConstants.constants.spanInInches);
            i14.w = asuint(asfloat(i14.w) * 3.051851e-05);
            i15.z = i14.y & 3u;
            i15.z = asuint(asint(i15.z) + asint(i15.y));
            i15.z = asuint(asint(i15.z) + 1);
            i15.z = gSunShadowTree[i15.z];
            i16.xzw = uint3(dxbc_bfi(2u, 3u, i14.x, 0u), dxbc_bfi(2u, 1u, i14.y, 0u), dxbc_bfi(1u, 4u, i14.z, 0u));
            i14.x = i15.z >> i16.x;
            i14.x = i14.x & 255u;
            i14.x = asuint(float(i14.x));
            i14.x = asuint(asfloat(i14.w) * asfloat(i14.x));
            i14.x = asuint(mad(asfloat(i14.x), 0.003921569, asfloat(i11.w)));
            i14.y = asuint(asint(i16.z) + 1);
            i14.z = dxbc_ubfe(1u, 1u, i14.z);
            i14.y = asuint(asint(i14.z) + asint(i14.y));
            i14.y = asuint(asint(i14.y) + asint(i15.y));
            i14.y = gSunShadowTree[i14.y];
            i14.y = i14.y >> i16.w;
            i14.y = i14.y & 65535u;
            i14.y = asuint(float(i14.y));
            i14.y = asuint(asfloat(i14.w) * asfloat(i14.y));
            i11.w = asuint(mad(asfloat(i14.y), 1.5259022e-05, asfloat(i11.w)));
            i15.x = i16.y ? i14.x : i11.w;
          } else {
            i11.w = i15.w & 0x80000000u;
            i14.x = asuint(asint(i15.y) + 1);
            i14.x = gSunShadowTree[i14.x];
            i11.w = i11.w ? i14.x : asuint(0);
            i14.x = asuint(asint(i15.w) << 2);
            i14.y = i11.w >> 16u;
            i14.y = asuint(f16tof32(i14.y));
            i11.w = i11.w & 65535u;
            i11.w = asuint(f16tof32(i11.w));
            i14.x = asuint(mad(asfloat(i9.y), asfloat(i14.y), asfloat(i14.x)));
            i11.w = asuint(mad(asfloat(i9.z), asfloat(i11.w), asfloat(i14.x)));
            i15.x = i10.w ? i11.w : i15.x;
          }
        }
        i9.w = asuint(mad((-gScene.sun.sstLightingConstants.constants.inchesPerTexel), 2.0, asfloat(i9.w)));
        i9.w = asfloat(i15.x) < asfloat(i9.w) ? 0xffffffffu : 0u;
        i8.z = asuint(i9.w ? 0 : 1.0);
      }
      if (i10.z == 0) {
        i14.x = asuint(-r8.x);
        i9.w = uint(asfloat(i8.w));
        i8.w = asuint(asfloat(i8.w) + 1.0);
        i8.w = asuint(min(asfloat(i8.w), 2.0));
        i8.w = uint(asfloat(i8.w));
        i10.y = asuint((-asfloat(i10.y)) + 1.0);
        i10.y = asuint(asfloat(i10.y) * 28.0);
        i10.y = uint(asfloat(i10.y));
        i10.zw = asuint(asfloat(i9.yz) + (-gScene.sun.splitPinTransform[asint(i9.w)].xy));
        i10.zw = asuint(asfloat(i10.zw) * gScene.sun.splitPinTransform[asint(i9.w)].zz);
        i10.zw = asuint(mad(asfloat(i10.zw), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
        i9.yz = asuint(asfloat(i9.yz) + (-gScene.sun.splitPinTransform[asint(i8.w)].xy));
        i9.yz = asuint(asfloat(i9.yz) * gScene.sun.splitPinTransform[asint(i8.w)].zz);
        i9.yz = asuint(mad(asfloat(i9.yz), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
        i14.y = i9.x;
        i14.z = asuint(r8.x);
        i11.w = asuint(0);
        i14.w = asuint(0);
        while (true) {
          i15.x = i14.w >= 8u ? 0xffffffffu : 0u;
          if (i15.x != 0) break;
          i15.x = i10.y < i14.w ? 0xffffffffu : 0u;
          i15.yz = i15.xx ? i9.yz : i10.zw;
          i15.w = asuint(i15.x ? gScene.sun.splitPinTransform[asint(i8.w)].w : gScene.sun.splitPinTransform[asint(i9.w)].w);
          i15.x = i15.x ? i8.w : i9.w;
          i16.x = asuint(dot(asfloat(icb[asint(i14.w)].yx), asfloat(i14.xy)));
          i16.y = asuint(dot(asfloat(icb[asint(i14.w)].yx), asfloat(i14.yz)));
          i16.xy = asuint(mad(asfloat(i16.xy), asfloat(i15.ww), asfloat(i15.yz)));
          i15.x = asuint(asint(i15.x) + gScene.sun.splitArrayOffset);
          i16.z = asuint(float(i15.x));
          i15.x = asuint(gSunShadowmapArray.SampleCmpLevelZero(gCmpBilinearClampSampler, asfloat(i16.xyz), asfloat(i7.w)));
          i11.w = asuint(mad(asfloat(i15.x), 0.125, asfloat(i11.w)));
          i14.w = asuint(asint(i14.w) + 1);
        }
        i7.w = asuint(asfloat(i11.w) * asfloat(i11.w));
        i8.z = asuint(asfloat(i11.w) * asfloat(i7.w));
      }
    }
  }
  i7.w = 0 < asfloat(i6.w) ? 0xffffffffu : 0u;
  if (i7.w != 0) {
    i7.w = 0 < asfloat(i8.z) ? 0xffffffffu : 0u;
    if (i7.w != 0) {
      i7.w = asuint(r4.w * gScene.sun.specScale);
      i7.w = asuint(asfloat(i6.w) * asfloat(i7.w));
      if (gScene.sun.sunCookieIndex != 0) {
        i14.xyz = asuint(in_OFFPOSITION0.xyz + gScene.wldCameraPosition.xyz);
        i14.w = asuint(1.0);
        i8.w = asuint(dot(gScene.sun.sunCookieTransform[0].xyzw, asfloat(i14.xyzw)));
        i9.y = asuint(dot(gScene.sun.sunCookieTransform[1].xyzw, asfloat(i14.xyzw)));
        i14.x = asuint(frac(asfloat(i8.w)));
        i14.y = asuint(frac(asfloat(i9.y)));
        i8.w = asuint((-1) + asint(gScene.sun.sunCookieIndex));
        i14.z = asuint(float(i8.w));
        i9.yzw = asuint(gCookieArray.SampleLevel(gBilinearClampSampler, asfloat(i14.xyz), 0).xyz);
        i9.yzw = asuint(asfloat(i9.yzw) + (float3(-1.0, -1.0, -1.0)));
        i9.yzw = asuint(mad((float3(gScene.sun.sunCookieIntensity, gScene.sun.sunCookieIntensity, gScene.sun.sunCookieIntensity)), asfloat(i9.yzw), (float3(1.0, 1.0, 1.0))));
        i9.yzw = asuint(asfloat(i9.yzw) * gScene.sun.color.xyz);
      } else {
        i9.yzw = asuint(gScene.sun.color.xyz);
      }
      i8.w = asuint(mad((-r6.x), 0.5, 1.0));
      i8.w = asuint(mad((-asfloat(i6.w)), asfloat(i8.w), 1.0));
      i8.w = asuint(asfloat(i8.w) * asfloat(i8.w));
      i8.w = asuint(mad((-asfloat(i8.w)), 0.62, 0.62));
      i8.w = asuint((-asfloat(i6.w)) + asfloat(i8.w));
      i8.w = asuint(mad(r6.z, asfloat(i8.w), asfloat(i6.w)));
      i8.w = asuint(asfloat(i8.z) * asfloat(i8.w));
      i6.y = 0 < asfloat(i6.y) ? 0xffffffffu : 0u;
      i14.xyz = asuint(mad(asfloat(i8.www), asfloat(i9.yzw), asfloat(i12.xyz)));
      i10.yzw = asuint(asfloat(i5.yzw) + gScene.sun.wldDir.xyz);
      i8.w = asuint(dot(asfloat(i10.yzw), asfloat(i10.yzw)));
      i8.w = asuint(rsqrt(asfloat(i8.w)));
      i10.yzw = asuint(asfloat(i8.www) * asfloat(i10.yzw));
      i8.w = asuint(dot(asfloat(i10.yzw), asfloat(i5.yzw)));
      i10.y = asuint(dot(asfloat(i2.xyz), asfloat(i10.yzw)));
      i10.z = asuint(mad(abs(asfloat(i10.y)), r4.w, (-abs(asfloat(i10.y)))));
      i10.y = asuint(mad(abs(asfloat(i10.y)), asfloat(i10.z), 1.0));
      i6.w = asuint(mad(asfloat(i6.w), asfloat(i1.x), asfloat(i2.w)));
      i10.y = asuint(asfloat(i10.y) * asfloat(i10.y));
      i6.w = asuint(asfloat(i6.w) * asfloat(i10.y));
      i6.w = asuint(rcp(asfloat(i6.w)));
      i6.w = asuint(asfloat(i7.w) * asfloat(i6.w));
      i6.w = asuint(asfloat(i6.w) * asfloat(i8.z));
      i6.w = asuint(asfloat(i6.w) * 0.25);
      i10.yzw = asuint(mad(asfloat(i6.www), asfloat(i9.yzw), asfloat(i4.xyz)));
      i7.w = asuint(saturate((-asfloat(i8.w)) + 1.0));
      i8.z = asuint(asfloat(i7.w) * asfloat(i7.w));
      i8.z = asuint(asfloat(i8.z) * asfloat(i8.z));
      i7.w = asuint(asfloat(i7.w) * asfloat(i8.z));
      i6.w = asuint(asfloat(i6.w) * asfloat(i7.w));
      i15.xyz = asuint(mad(asfloat(i6.www), asfloat(i9.zwy), asfloat(i13.xyz)));
      i14.w = i15.z;
      i12.w = i13.z;
      i12.xyzw = i6.yyyy ? i14.xyzw : i12.xyzw;
      i15.zw = i10.yz;
      i13.zw = i4.xy;
      i14.xyzw = i6.yyyy ? i15.xyzw : i13.xyzw;
      i4.z = i6.y ? i10.w : i4.z;
      i13.z = i12.w;
      i13.xy = i14.xy;
      i4.xy = i14.zw;
    }
  }
  i14.x = asuint(-r8.x);
  r6.x = mad((-r6.x), 0.5, 1.0);
  i15.xy = asuint(float2(0, 0));
  i16.w = asuint(0);
  i17.xyz = asuint(in_OFFPOSITION0.xyz);
  i17.w = asuint(1.0);
  i14.z = asuint(r8.x);
  r18.z = 1.0;
  i19.w = asuint(1.0);
  i14.yw = i9.xx;
  i8.y = i14.w;
  i9.xyz = i12.xyz;
  i20.xyz = i13.zxy;
  i21.xyz = i4.xyz;
  i6.y = asuint(0);
  while (true) {
    i6.w = i6.y >= gScene.numLights ? 0xffffffffu : 0u;
    if (i6.w != 0) break;
    i15.z = i6.y >> 5u;
    i16.xyz = asuint(asint(i11.xyz) + asint(i15.xyz));
    i6.w = gLightCullResults.Load(asint(i16.xyzw));
    i10.yzw = i9.xyz;
    i16.xyz = i20.xyz;
    i22.xyz = i21.xyz;
    i7.w = i6.w;
    while (true) {
      if (i7.w == 0) break;
      i8.z = firstbitlow(i7.w);
      i8.w = asuint(1 << asint(i8.z));
      i9.w = i7.w & i8.w;
      if (i9.w != 0) {
        i7.w = i7.w ^ i8.w;
        i8.z = asuint(asint(i6.y) + asint(i8.z));
        i23.xyzw = gCullConstants[i8.z].data[0].xyzw;
        i24.xy = gCullConstants[i8.z].data[1].xy;
        i23.xyz = asuint(asfloat(i23.xyz) + (-in_OFFPOSITION0.xyz));
        i24.z = i23.w;
        i23.xyz = abs(asfloat(i23.xyz)) < asfloat(i24.zxy) ? 0xffffffffu : 0u;
        i8.w = i23.y & i23.x;
        i8.w = i23.z & i8.w;
        if (i8.w != 0) {
          i23.xyzw = gLights[i8.z].data[0].wxyz;
          i24.xyzw = gLights[i8.z].data[1].zxyw;
          i25.xyzw = gLights[i8.z].data[2].xyzw;
          i26.xyzw = gLights[i8.z].data[3].xyzw;
          i27.xyzw = gLights[i8.z].data[4].yzwx;
          i28.xyzw = gLights[i8.z].data[5].xyzw;
          i29.xyzw = gLights[i8.z].data[6].yzwx;
          i8.w = dxbc_ubfe(3u, 16u, i24.w);
          switch (asint(i8.w)) {
            case 4:
            i8.w = 0 < asfloat(i29.x) ? 0xffffffffu : 0u;
            i30.xy = i28.zw;
            i30.z = i29.w;
            i31.xyz = asuint(mad((-asfloat(i30.xyz)), (float3(0.5, 0.5, 0.5)), asfloat(i23.yzw)));
            i32.xyz = asuint(asfloat(i31.xyz) + (-in_OFFPOSITION0.xyz));
            i9.w = asuint(dot(asfloat(i30.xyz), asfloat(i32.xyz)));
            i11.w = asuint(saturate((-asfloat(i9.w)) / asfloat(i29.x)));
            i33.xyz = asuint(mad(asfloat(i11.www), asfloat(i30.xyz), asfloat(i31.xyz)));
            i33.xyz = i8.www ? i33.xyz : i23.yzw;
            i33.xyz = asuint(asfloat(i33.xyz) + (-in_OFFPOSITION0.xyz));
            i12.w = asuint(dot(asfloat(i33.xyz), asfloat(i33.xyz)));
            i13.w = asuint(rsqrt(asfloat(i12.w)));
            i33.xyz = asuint(asfloat(i13.www) * asfloat(i33.xyz));
            i13.w = asuint(dot(asfloat(i2.xyz), asfloat(i33.xyz)));
            i15.z = asuint(saturate(asfloat(i13.w)));
            i15.w = 0 < asfloat(i15.z) ? 0xffffffffu : 0u;
            if (i15.w != 0) {
              i15.w = asuint(sqrt(asfloat(i12.w)));
              i18.w = asuint(asfloat(i26.x) * asfloat(i26.x));
              i12.w = asuint(asfloat(i18.w) / asfloat(i12.w));
              i12.w = asuint(min(asfloat(i12.w), 1.0));
              i33.xy = asuint(saturate(mad(asfloat(i15.ww), asfloat(i25.xz), asfloat(i25.yw))));
              i33.zw = asuint(asfloat(i33.xy) * asfloat(i33.xy));
              i33.xy = asuint(mad(asfloat(i33.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
              i33.xy = asuint(asfloat(i33.xy) * asfloat(i33.zw));
              i12.w = asuint(asfloat(i12.w) * asfloat(i33.x));
              i12.w = asuint(asfloat(i33.y) * asfloat(i12.w));
              i15.w = 0 < asfloat(i12.w) ? 0xffffffffu : 0u;
              if (i15.w != 0) {
                i15.w = dxbc_ubfe(3u, 19u, i24.w);
                i15.w = asint(i15.w) != 1 ? 0xffffffffu : 0u;
                if (i15.w != 0) {
                  i15.w = asuint(mad(abs(asfloat(i13.w)), (-0.2), 0.4));
                  i33.xyz = asuint(mad(asfloat(i2.xyz), asfloat(i15.www), in_OFFPOSITION0.xyz));
                  i33.xyz = asuint((-asfloat(i27.xyz)) + asfloat(i33.xyz));
                  i15.w = asuint(max(abs(asfloat(i33.z)), abs(asfloat(i33.y))));
                  i15.w = asuint(max(asfloat(i15.w), abs(asfloat(i33.x))));
                  i15.w = asuint(asfloat(i28.x) / asfloat(i15.w));
                  i15.w = asuint(asfloat(i28.y) + asfloat(i15.w));
                  i18.w = asuint(dot(asfloat(i33.xyz), asfloat(i33.xyz)));
                  i18.w = asuint(rsqrt(asfloat(i18.w)));
                  i15.w = asuint(max(asfloat(i15.w), 6.1035156e-05));
                  i20.w = i24.w & 65535u;
                  i34.w = asuint(float(i20.w));
                  i20.w = asuint(0);
                  i21.w = asuint(0);
                  while (true) {
                    i22.w = asint(i21.w) >= 8 ? 0xffffffffu : 0u;
                    if (i22.w != 0) break;
                    i35.y = asuint(dot(asfloat(icb[asint(i21.w)].yx), asfloat(i14.xy)));
                    i35.z = asuint(dot(asfloat(icb[asint(i21.w)].yx), asfloat(i14.yz)));
                    i35.yz = asuint(asfloat(i26.yy) * asfloat(i35.yz));
                    i35.x = asuint(r10.x * asfloat(i35.y));
                    i35.w = asuint(r5.x * asfloat(i35.y));
                    i34.xyz = asuint(mad(asfloat(i33.xyz), asfloat(i18.www), asfloat(i35.xzw)));
                    i22.w = asuint(gOmniShadowmapArray.SampleCmpLevelZero(gCmpBilinearClampSampler, asfloat(i34.xyzw), asfloat(i15.w)));
                    i20.w = asuint(mad(asfloat(i22.w), 0.125, asfloat(i20.w)));
                    i21.w = asuint(asint(i21.w) + 1);
                  }
                } else {
                  i20.w = asuint(1.0);
                }
                i12.w = asuint(asfloat(i12.w) * asfloat(i20.w));
                i15.w = 0 < asfloat(i12.w) ? 0xffffffffu : 0u;
                if (i15.w != 0) {
                  i15.w = asuint(r4.w * asfloat(i24.x));
                  i15.w = asuint(asfloat(i15.w) * 0.25);
                  i18.w = asuint(dot(asfloat(i30.xyz), r7.xyz));
                  i21.w = asuint(dot(r7.xyz, asfloat(i32.xyz)));
                  i22.w = asuint(mad((-asfloat(i18.w)), asfloat(i18.w), asfloat(i29.x)));
                  i9.w = asuint(mad(asfloat(i18.w), asfloat(i21.w), (-asfloat(i9.w))));
                  i9.w = asuint(saturate(asfloat(i9.w) / asfloat(i22.w)));
                  i18.w = asuint(asfloat(i22.w) / asfloat(i29.x));
                  i18.w = asuint(asfloat(i18.w) * 10.0);
                  i18.w = asuint(min(asfloat(i18.w), 1.0));
                  i9.w = asuint((-asfloat(i11.w)) + asfloat(i9.w));
                  i9.w = asuint(mad(asfloat(i18.w), asfloat(i9.w), asfloat(i11.w)));
                  i30.xyz = asuint(mad(asfloat(i9.www), asfloat(i30.xyz), asfloat(i31.xyz)));
                  i30.xyz = i8.www ? i30.xyz : i23.yzw;
                  i30.xyz = asuint(asfloat(i30.xyz) + (-in_OFFPOSITION0.xyz));
                  i8.w = asuint(dot(asfloat(i30.xyz), asfloat(i30.xyz)));
                  i8.w = asuint(rsqrt(asfloat(i8.w)));
                  i31.xyz = asuint(asfloat(i8.www) * asfloat(i30.xyz));
                  i9.w = asuint(mad((-asfloat(i15.z)), r6.x, 1.0));
                  i9.w = asuint(asfloat(i9.w) * asfloat(i9.w));
                  i9.w = asuint(mad((-asfloat(i9.w)), 0.62, 0.62));
                  i9.w = asuint((-asfloat(i15.z)) + asfloat(i9.w));
                  i9.w = asuint(mad(r6.z, asfloat(i9.w), asfloat(i15.z)));
                  i9.w = asuint(asfloat(i12.w) * asfloat(i9.w));
                  i24.x = i23.x;
                  i11.w = 0 < asfloat(i13.w) ? 0xffffffffu : 0u;
                  i32.xyz = asuint(mad(asfloat(i9.www), asfloat(i24.xyz), asfloat(i10.yzw)));
                  i9.w = asuint(saturate(dot(asfloat(i2.xyz), asfloat(i31.xyz))));
                  i30.xyz = asuint(mad(asfloat(i30.xyz), asfloat(i8.www), asfloat(i5.yzw)));
                  i8.w = asuint(dot(asfloat(i30.xyz), asfloat(i30.xyz)));
                  i8.w = asuint(rsqrt(asfloat(i8.w)));
                  i30.xyz = asuint(asfloat(i8.www) * asfloat(i30.xyz));
                  i8.w = asuint(dot(asfloat(i30.xyz), asfloat(i5.yzw)));
                  i13.w = asuint(dot(asfloat(i2.xyz), asfloat(i30.xyz)));
                  i15.z = asuint(mad(abs(asfloat(i13.w)), r4.w, (-abs(asfloat(i13.w)))));
                  i13.w = asuint(mad(abs(asfloat(i13.w)), asfloat(i15.z), 1.0));
                  i15.z = asuint(mad(asfloat(i9.w), asfloat(i1.x), asfloat(i2.w)));
                  i13.w = asuint(asfloat(i13.w) * asfloat(i13.w));
                  i13.w = asuint(asfloat(i15.z) * asfloat(i13.w));
                  i13.w = asuint(rcp(asfloat(i13.w)));
                  i9.w = asuint(asfloat(i15.w) * asfloat(i9.w));
                  i9.w = asuint(asfloat(i9.w) * asfloat(i13.w));
                  i9.w = asuint(asfloat(i12.w) * asfloat(i9.w));
                  i30.xyz = asuint(mad(asfloat(i9.www), asfloat(i24.xyz), asfloat(i22.xyz)));
                  i8.w = asuint(saturate((-asfloat(i8.w)) + 1.0));
                  i12.w = asuint(asfloat(i8.w) * asfloat(i8.w));
                  i12.w = asuint(asfloat(i12.w) * asfloat(i12.w));
                  i8.w = asuint(asfloat(i8.w) * asfloat(i12.w));
                  i8.w = asuint(asfloat(i8.w) * asfloat(i9.w));
                  i31.xyz = asuint(mad(asfloat(i8.www), asfloat(i24.xyz), asfloat(i16.xyz)));
                  i10.yzw = i11.www ? i32.xyz : i10.yzw;
                  i16.xyz = i11.www ? i31.xyz : i16.xyz;
                  i22.xyz = i11.www ? i30.xyz : i22.xyz;
                }
              }
            }
            break;
            case 2:
            i30.xy = i26.zw;
            i30.z = i27.w;
            i30.xyz = asuint(asfloat(i30.xyz) + (-in_OFFPOSITION0.xyz));
            i8.w = asuint(dot(asfloat(i30.xyz), asfloat(i30.xyz)));
            i8.w = asuint(rsqrt(asfloat(i8.w)));
            i31.xyz = asuint(asfloat(i8.www) * asfloat(i30.xyz));
            i9.w = asuint(dot(asfloat(i2.xyz), asfloat(i31.xyz)));
            i11.w = asuint(saturate(asfloat(i9.w)));
            i12.w = 0 < asfloat(i11.w) ? 0xffffffffu : 0u;
            if (i12.w != 0) {
              i31.xyzw = gLights[i8.z].data[7].yzwx;
              i32.xyzw = gLights[i8.z].data[8].xyzw;
              i33.xyzw = gLights[i8.z].data[9].yxzw;
              i34.xyz = i31.xyz;
              i34.w = i32.x;
              i12.w = asuint(dot(asfloat(i34.xyzw), asfloat(i17.xyzw)));
              i13.w = asfloat(i12.w) < 1.0 ? 0xffffffffu : 0u;
              if (i13.w != 0) {
                i35.xyz = asuint(float3(1.0, 1.0, 1.0));
                i13.w = asuint(0);
              } else {
                i36.xyzw = gLights[i8.z].data[10].xyzw;
                i37.xyzw = gLights[i8.z].data[11].zwxy;
                i38.xyz = asuint(asfloat(i23.yzw) + (-in_OFFPOSITION0.xyz));
                i15.z = asuint(asfloat(i26.x) * asfloat(i26.x));
                i15.w = asuint(dot(asfloat(i38.xyz), asfloat(i38.xyz)));
                i15.z = asuint(asfloat(i15.z) / asfloat(i15.w));
                i15.z = asuint(min(asfloat(i15.z), 1.0));
                i25.xy = asuint(saturate(mad(asfloat(i12.ww), asfloat(i25.xz), asfloat(i25.yw))));
                i25.zw = asuint(asfloat(i25.xy) * asfloat(i25.xy));
                i25.xy = asuint(mad(asfloat(i25.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
                i25.xy = asuint(asfloat(i25.xy) * asfloat(i25.zw));
                i15.z = asuint(asfloat(i15.z) * asfloat(i25.x));
                i15.z = asuint(asfloat(i25.y) * asfloat(i15.z));
                i27.w = i28.x;
                i25.x = asuint(dot(asfloat(i27.xyzw), asfloat(i17.xyzw)));
                i38.xyz = i28.yzw;
                i38.w = i29.w;
                i25.y = asuint(dot(asfloat(i38.xyzw), asfloat(i17.xyzw)));
                i18.xy = asuint(asfloat(i25.xy) / asfloat(i12.ww));
                i12.w = asfloat(i33.x) < 0.00048828125 ? 0xffffffffu : 0u;
                if (i12.w != 0) {
                  i25.xy = asuint(saturate(mad(abs(asfloat(i18.xy)), asfloat(i36.zw), asfloat(i37.zw))));
                  i25.zw = asuint(asfloat(i25.xy) * asfloat(i25.xy));
                  i25.xy = asuint(mad(asfloat(i25.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
                  i25.xy = asuint(asfloat(i25.xy) * asfloat(i25.zw));
                  i12.w = asuint(asfloat(i25.y) * asfloat(i25.x));
                } else {
                  i25.xy = i33.zw;
                  i25.zw = i36.xy;
                  i25.xyzw = asuint(saturate(abs(asfloat(i18.yyxx)) * asfloat(i25.xyzw)));
                  i25.xyzw = asuint(log2(asfloat(i25.xyzw)));
                  i25.xyzw = asuint(asfloat(i25.xyzw) * asfloat(i37.zzzz));
                  i25.xyzw = asuint(exp2(asfloat(i25.xyzw)));
                  i25.xy = asuint(asfloat(i25.zw) + asfloat(i25.xy));
                  i25.xy = asuint(log2(asfloat(i25.xy)));
                  i25.xy = asuint(asfloat(i25.xy) * asfloat(i37.ww));
                  i25.xy = asuint(exp2(asfloat(i25.xy)));
                  i15.w = asuint(asfloat(i25.x) * asfloat(i36.z));
                  i18.w = asuint(mad(asfloat(i36.w), asfloat(i25.y), (-1.0)));
                  i15.w = asuint(mad(asfloat(i36.w), asfloat(i25.y), (-asfloat(i15.w))));
                  i15.w = asuint(saturate(asfloat(i18.w) / asfloat(i15.w)));
                  i18.w = asuint(asfloat(i15.w) * asfloat(i15.w));
                  i15.w = asuint(mad(asfloat(i15.w), (-2.0), 3.0));
                  i12.w = asuint(asfloat(i15.w) * asfloat(i18.w));
                }
                i13.w = asuint(asfloat(i12.w) * asfloat(i15.z));
                i12.w = i24.w >> 24u;
                if (i12.w != 0) {
                  i25.xyzw = gLights[i8.z].data[12].xyzw;
                  i37.z = i25.x;
                  i8.z = asuint(dot(asfloat(i37.xyz), float3(asfloat(i18.x), asfloat(i18.y), r18.z)));
                  i15.z = asuint(dot(asfloat(i25.yzw), float3(asfloat(i18.x), asfloat(i18.y), r18.z)));
                  i25.x = asuint(frac(asfloat(i8.z)));
                  i25.y = asuint(frac(asfloat(i15.z)));
                  i8.z = asuint(asint(i12.w) + (-1));
                  i25.z = asuint(float(i8.z));
                  i35.xyz = asuint(gCookieArray.SampleLevel(gBilinearClampSampler, asfloat(i25.xyz), 0).xyz);
                } else {
                  i35.xyz = asuint(float3(1.0, 1.0, 1.0));
                }
              }
              i23.yz = i24.yz;
              i18.xyw = asuint(asfloat(i35.xyz) * asfloat(i23.xyz));
              i8.z = 0 < asfloat(i13.w) ? 0xffffffffu : 0u;
              if (i8.z != 0) {
                i8.z = dxbc_ubfe(3u, 19u, i24.w);
                i8.z = asint(i8.z) != 1 ? 0xffffffffu : 0u;
                if (i8.z != 0) {
                  i8.z = asuint(mad(abs(asfloat(i9.w)), (-0.2), 0.4));
                  i19.xyz = asuint(mad(asfloat(i2.xyz), asfloat(i8.zzz), in_OFFPOSITION0.xyz));
                  i31.xyz = i29.xyz;
                  i8.z = asuint(dot(asfloat(i31.xyzw), asfloat(i19.xyzw)));
                  i12.w = asuint(dot(asfloat(i34.xyzw), asfloat(i19.xyzw)));
                  i15.z = asfloat(i12.w) >= asfloat(i8.z) ? 0xffffffffu : 0u;
                  if (i15.z != 0) {
                    i27.w = i28.x;
                    i23.x = asuint(dot(asfloat(i27.xyzw), asfloat(i19.xyzw)));
                    i29.xyz = i28.yzw;
                    i23.y = asuint(dot(asfloat(i29.xyzw), asfloat(i19.xyzw)));
                    i15.zw = asuint(asfloat(i23.xy) / asfloat(i12.ww));
                    i15.zw = asuint(saturate(mad(asfloat(i15.zw), (float2(0.5, -0.5)), (float2(0.5, 0.5)))));
                    i33.x = i32.z;
                    i15.zw = asuint(mad(asfloat(i15.zw), asfloat(i32.yw), asfloat(i33.xy)));
                    i8.z = asuint(asfloat(i8.z) / asfloat(i12.w));
                    i8.z = asuint(max(asfloat(i8.z), 6.1035156e-05));
                    i12.w = i24.w & 65535u;
                    i19.z = asuint(float(i12.w));
                    i12.w = asuint(0);
                    i21.w = asuint(0);
                    while (true) {
                      i22.w = asint(i21.w) >= 8 ? 0xffffffffu : 0u;
                      if (i22.w != 0) break;
                      i23.x = asuint(dot(asfloat(icb[asint(i21.w)].yx), asfloat(i14.xw)));
                      i23.y = asuint(dot(asfloat(icb[asint(i21.w)].xy), float2(r8.x, asfloat(i8.y))));
                      i19.xy = asuint(mad(asfloat(i23.xy), asfloat(i26.yy), asfloat(i15.zw)));
                      i19.x = asuint(gDirSpotShadowmapArray.SampleCmpLevelZero(gCmpBilinearClampSampler, asfloat(i19.xyz), asfloat(i8.z)));
                      i12.w = asuint(mad(asfloat(i19.x), 0.125, asfloat(i12.w)));
                      i21.w = asuint(asint(i21.w) + 1);
                    }
                    i8.z = asuint(asfloat(i12.w) * asfloat(i12.w));
                    i8.z = asuint(asfloat(i12.w) * asfloat(i8.z));
                  } else {
                    i8.z = asuint(1.0);
                  }
                } else {
                  i8.z = asuint(1.0);
                }
                i8.z = asuint(asfloat(i8.z) * asfloat(i13.w));
                i13.w = 0 < asfloat(i8.z) ? 0xffffffffu : 0u;
                if (i13.w != 0) {
                  i13.w = asuint(r4.w * asfloat(i24.x));
                  i13.w = asuint(asfloat(i11.w) * asfloat(i13.w));
                  i15.z = asuint(mad((-asfloat(i11.w)), r6.x, 1.0));
                  i15.z = asuint(asfloat(i15.z) * asfloat(i15.z));
                  i15.z = asuint(mad((-asfloat(i15.z)), 0.62, 0.62));
                  i15.z = asuint((-asfloat(i11.w)) + asfloat(i15.z));
                  i15.z = asuint(mad(r6.z, asfloat(i15.z), asfloat(i11.w)));
                  i15.z = asuint(asfloat(i8.z) * asfloat(i15.z));
                  i9.w = 0 < asfloat(i9.w) ? 0xffffffffu : 0u;
                  i19.xyz = asuint(mad(asfloat(i15.zzz), asfloat(i18.xyw), asfloat(i10.yzw)));
                  i23.xyz = asuint(mad(asfloat(i30.xyz), asfloat(i8.www), asfloat(i5.yzw)));
                  i8.w = asuint(dot(asfloat(i23.xyz), asfloat(i23.xyz)));
                  i8.w = asuint(rsqrt(asfloat(i8.w)));
                  i23.xyz = asuint(asfloat(i8.www) * asfloat(i23.xyz));
                  i8.w = asuint(dot(asfloat(i23.xyz), asfloat(i5.yzw)));
                  i15.z = asuint(dot(asfloat(i2.xyz), asfloat(i23.xyz)));
                  i15.w = asuint(mad(abs(asfloat(i15.z)), r4.w, (-abs(asfloat(i15.z)))));
                  i15.z = asuint(mad(abs(asfloat(i15.z)), asfloat(i15.w), 1.0));
                  i11.w = asuint(mad(asfloat(i11.w), asfloat(i1.x), asfloat(i2.w)));
                  i15.z = asuint(asfloat(i15.z) * asfloat(i15.z));
                  i11.w = asuint(asfloat(i11.w) * asfloat(i15.z));
                  i11.w = asuint(rcp(asfloat(i11.w)));
                  i11.w = asuint(asfloat(i13.w) * asfloat(i11.w));
                  i8.z = asuint(asfloat(i8.z) * asfloat(i11.w));
                  i8.z = asuint(asfloat(i8.z) * 0.25);
                  i23.xyz = asuint(mad(asfloat(i8.zzz), asfloat(i18.xyw), asfloat(i22.xyz)));
                  i8.w = asuint(saturate((-asfloat(i8.w)) + 1.0));
                  i11.w = asuint(asfloat(i8.w) * asfloat(i8.w));
                  i11.w = asuint(asfloat(i11.w) * asfloat(i11.w));
                  i8.w = asuint(asfloat(i8.w) * asfloat(i11.w));
                  i8.z = asuint(asfloat(i8.w) * asfloat(i8.z));
                  i18.xyw = asuint(mad(asfloat(i8.zzz), asfloat(i18.xyw), asfloat(i16.xyz)));
                  i10.yzw = i9.www ? i19.xyz : i10.yzw;
                  i16.xyz = i9.www ? i18.xyw : i16.xyz;
                  i22.xyz = i9.www ? i23.xyz : i22.xyz;
                }
              }
            }
            break;
            default:
            break;
          }
        }
      }
    }
    i9.xyz = i10.yzw;
    i20.xyz = i16.xyz;
    i21.xyz = i22.xyz;
    i6.y = asuint(asint(i6.y) + 32);
  }
  i2.xyz = asuint((-asfloat(i1.yzw)) + (float3(1.0, 1.0, 1.0)));
  i2.xyz = asuint(asfloat(i2.xyz) * asfloat(i20.xyz));
  i1.xyz = asuint(mad(asfloat(i21.xyz), asfloat(i1.yzw), asfloat(i2.xyz)));
  i0.xyz = asuint(mad(asfloat(i9.xyz), asfloat(i0.xyz), asfloat(i1.xyz)));
  i1.x = asuint(dot(asfloat(i0.xyz), float3(0.299, 0.587, 0.114)));
  i1.x = asuint(max(asfloat(i1.x), 0.0001));
  i1.w = asuint(max(asfloat(i1.x), gScene.exposureClamped));
  i1.xyz = asuint(asfloat(i1.www) * asfloat(i3.xyz));
  r3.w = 1.0;
  i1.xyzw = (uint4((relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u))) ? i1.xyzw : (uint4(i3.x, i3.y, i3.z, asuint(r3.w)));
  i0.xyz = asuint(asfloat(i0.xyz) + asfloat(i1.xyz));
  i1.w = asuint(asfloat(i1.w) * hdrScale);
  i1.w = asuint(max(asfloat(i1.w), 1.0));
  i1.xyz = asuint(asfloat(i1.xyz) / asfloat(i1.www));
  i1.x = asuint(saturate(dot(asfloat(i1.xyz), float3(0.299, 0.587, 0.114))));
  out_SV_TARGET0.w = mad(asfloat(i0.w), in_COLOR1.x, asfloat(i1.x));
  i0.w = 0 < gScene.fog.atmosphereExtinctionIntensity ? 0xffffffffu : 0u;
  if (i0.w != 0) {
    i0.w = asuint(dot(in_OFFPOSITION0.xyz, in_OFFPOSITION0.xyz));
    i1.x = asuint(rsqrt(asfloat(i0.w)));
    i1.xyz = asuint(asfloat(i1.xxx) * in_OFFPOSITION0.xyz);
    i0.w = asuint(sqrt(asfloat(i0.w)));
    i1.w = 0 < gScene.fog.blendAmount ? 0xffffffffu : 0u;
    if (i1.w != 0) {
      i2.xy = asuint(mad(asfloat(i0.ww), gScene.fog.atmospherefogdistancedensityscale.xy, gScene.fog.atmospherefogdistanceoffset.xy));
      i2.xy = asuint(asfloat(i2.xy) * gScene.fog.atmospherefogdensityatcamera.xy);
      i1.w = 0.01 < abs(in_OFFPOSITION0.z) ? 0xffffffffu : 0u;
      i2.zw = asuint(in_OFFPOSITION0.zz * gScene.fog.atmospherefogheightdensityscale.xy);
      i3.xy = asuint(asfloat(i2.zw) * (float2(-1.442695, -1.442695)));
      i3.xy = asuint(exp2(asfloat(i3.xy)));
      i3.xy = asuint((-asfloat(i3.xy)) + (float2(1.0, 1.0)));
      i2.zw = asuint(asfloat(i3.xy) / asfloat(i2.zw));
      i2.zw = asuint(asfloat(i2.zw) * asfloat(i2.xy));
      i2.xy = i1.ww ? i2.zw : i2.xy;
      i2.xzw = asuint(asfloat(i2.xxx) * gScene.fog.atmosphereTotalDensity.xyz);
      i2.xzw = asuint(exp2(asfloat(i2.xzw)));
      i3.xyz = asuint(asfloat(i2.yyy) * gScene.fog.atmosphereTotalDensity.xyz);
      i3.xyz = asuint(exp2(asfloat(i3.xyz)));
      i3.xyz = asuint((-asfloat(i2.xzw)) + asfloat(i3.xyz));
      i2.xyz = asuint(mad((float3(gScene.fog.blendAmount, gScene.fog.blendAmount, gScene.fog.blendAmount)), asfloat(i3.xyz), asfloat(i2.xzw)));
    } else {
      i1.w = asuint(mad(asfloat(i0.w), gScene.fog.atmospherefogdistancedensityscale.x, gScene.fog.atmospherefogdistanceoffset.x));
      i1.w = asuint(asfloat(i1.w) * gScene.fog.atmospherefogdensityatcamera.x);
      i2.w = 0.01 < abs(in_OFFPOSITION0.z) ? 0xffffffffu : 0u;
      i3.x = asuint(in_OFFPOSITION0.z * gScene.fog.atmospherefogheightdensityscale.x);
      i3.y = asuint(asfloat(i3.x) * (-1.442695));
      i3.y = asuint(exp2(asfloat(i3.y)));
      i3.y = asuint((-asfloat(i3.y)) + 1.0);
      i3.x = asuint(asfloat(i3.y) / asfloat(i3.x));
      i3.x = asuint(asfloat(i1.w) * asfloat(i3.x));
      i1.w = i2.w ? i3.x : i1.w;
      i3.xyz = asuint(asfloat(i1.www) * gScene.fog.atmosphereTotalDensity.xyz);
      i2.xyz = asuint(exp2(asfloat(i3.xyz)));
    }
    i2.xyz = asuint(mad(asfloat(i2.xyz), (float3(gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity)), (float3(1.0, 1.0, 1.0))));
    i2.xyz = asuint(saturate(asfloat(i2.xyz) + (-(float3(gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity)))));
    i1.x = asuint(dot(gScene.fog.wldSunFogDir.xyz, -asfloat(i1.xyz)));
    i1.y = asuint(mad((-gScene.fog.atmosphereMieSchlickK), gScene.fog.atmosphereMieSchlickK, 1.0));
    i1.z = asuint(mad(gScene.fog.atmosphereMieSchlickK, (-asfloat(i1.x)), 1.0));
    i1.z = asuint(asfloat(i1.z) * asfloat(i1.z));
    i1.z = asuint(asfloat(i1.z) * 12.566371);
    i1.y = asuint(asfloat(i1.y) / asfloat(i1.z));
    i0.w = asuint(asfloat(i0.w) + (-gScene.fog.atmospherehazebasedist));
    i0.w = asuint(saturate(asfloat(i0.w) * gScene.fog.atmospherehazefadedist));
    i0.w = asuint(asfloat(i0.w) * asfloat(i1.y));
    i1.x = asuint(saturate(asfloat(i1.x)));
    i1.x = asuint(mad(asfloat(i1.x), asfloat(i1.x), 1.0));
    i1.x = asuint(mad(asfloat(i1.x), 0.059683103, (-1.0)));
    i1.x = asuint(mad(gScene.fog.atmospheresunstrength, asfloat(i1.x), 1.0));
    i1.yzw = asuint(asfloat(i0.www) * gScene.fog.atmosphereMieDensity.xyz);
    i1.xyz = asuint(mad(asfloat(i1.xxx), gScene.fog.atmosphereRayleighDensity.xyz, asfloat(i1.yzw)));
    i1.xyz = asuint(asfloat(i1.xyz) * (float3(gScene.fog.atmosphereInScatterIntensity, gScene.fog.atmosphereInScatterIntensity, gScene.fog.atmosphereInScatterIntensity)));
    i3.xyz = asuint((-asfloat(i2.xyz)) + (float3(1.0, 1.0, 1.0)));
    i1.xyz = asuint(asfloat(i1.xyz) * asfloat(i3.xyz));
    i1.xyz = asuint(mad(asfloat(i0.xyz), asfloat(i2.xyz), asfloat(i1.xyz)));
  } else {
    i0.w = asuint(in_OFFPOSITION0.z * gScene.fog.heightFalloff);
    i1.w = asuint(mad(gScene.fog.heightFalloff, in_OFFPOSITION0.z, gScene.fog.K0));
    i2.x = abs(asfloat(i0.w)) < 0.0001 ? 0xffffffffu : 0u;
    i2.y = asuint(asfloat(i1.w) * 1.442695);
    i2.y = asuint(exp2(asfloat(i2.y)));
    i2.z = asuint(saturate(gScene.fog.K0b));
    i2.w = asfloat(i1.w) < 0 ? 0xffffffffu : 0u;
    i1.w = asuint(asfloat(i1.w) + 1.0);
    i1.w = i2.w ? i2.y : i1.w;
    i1.w = asuint(asfloat(i1.w) + (-gScene.fog.K0b));
    i0.w = i2.x ? asuint(1.0) : i0.w;
    i0.w = asuint(asfloat(i1.w) / asfloat(i0.w));
    i0.w = i2.x ? i2.z : i0.w;
    i0.w = asuint(asfloat(i0.w) * gScene.fog.expMul);
    i1.w = asuint(dot(in_OFFPOSITION0.xyz, in_OFFPOSITION0.xyz));
    i2.x = asuint(sqrt(asfloat(i1.w)));
    i0.w = asuint(mad(asfloat(i0.w), asfloat(i2.x), gScene.fog.expAdd));
    i0.w = asuint(exp2(asfloat(i0.w)));
    i0.w = asuint(min(asfloat(i0.w), 1.0));
    i0.w = asuint((-asfloat(i0.w)) + 1.0);
    i1.w = asuint(rsqrt(asfloat(i1.w)));
    i2.xyz = asuint(asfloat(i1.www) * in_OFFPOSITION0.xyz);
    i1.w = asuint(dot(gScene.fog.wldSunFogDir.xyz, asfloat(i2.xyz)));
    i1.w = asuint(saturate(mad(gScene.fog.sunFogAngles.y, asfloat(i1.w), gScene.fog.sunFogAngles.x)));
    i2.xyzw = asuint(gScene.fog.fogColor.xyzw + (-gScene.fog.sunFogColor.xyzw));
    i2.xyzw = asuint(mad(asfloat(i1.wwww), asfloat(i2.xyzw), gScene.fog.sunFogColor.xyzw));
    i0.w = asuint(asfloat(i0.w) * asfloat(i2.w));
    i2.xyz = asuint((-asfloat(i0.xyz)) + asfloat(i2.xyz));
    i1.xyz = asuint(mad(asfloat(i0.www), asfloat(i2.xyz), asfloat(i0.xyz)));
  }
  i0.xyz = asuint(asfloat(i1.xyz) * (float3(gScene.invExposure, gScene.invExposure, gScene.invExposure)));
  i1.xyz = i1.xyz & (uint3(0x7f800000u, 0x7f800000u, 0x7f800000u));
  i1.xyz = asint(i1.xyz) != (int3(2139095040, 2139095040, 2139095040)) ? 0xffffffffu : 0u;
  i0.w = i1.y & i1.x;
  i0.w = i1.z & i0.w;
  i1.xyz = i0.xyz & i0.www;
  i2.xyz = asfloat(i0.xyz) >= (float3(6.1035156e-05, 6.1035156e-05, 6.1035156e-05)) ? 0xffffffffu : 0u;
  i0.xyz = i0.xyz & i2.xyz;
  i0.xyz = asuint(min(asfloat(i0.xyz), (float3(65024.0, 65024.0, 64512.0))));
  out_SV_TARGET0.xyz = asfloat((uint3(gScene.fullHDR, gScene.fullHDR, gScene.fullHDR)) ? i1.xyz : i0.xyz);
  return;
}
