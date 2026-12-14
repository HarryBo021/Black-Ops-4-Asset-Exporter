// lit_emissive_transparent_advanced_fullspec_t8 - APE / Radiant, technique oit: stock tools program lit_emissive_transparent.hlsl ps_main_ps_5_0_39f80f9a05d23025857a9cf73c7818f4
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
RWTexture2D<uint> gOITFragmentCount : register(u6);
RWTexture2DArray<uint2> gOITFragmentData : register(u7);

uint dxbc_bfi(uint w, uint o, uint i, uint b) { w &= 31; o &= 31; uint m = ((1u << w) - 1) << o; return ((i << o) & m) | (b & ~m); }
uint dxbc_ubfe(uint w, uint o, uint s) { w &= 31; o &= 31; if (w == 0) return 0; if (w + o < 32) return (s << (32 - (w + o))) >> (32 - w); return s >> o; }

[earlydepthstencil]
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
  float4 r5, r6, r7;
  uint4 i0, i1, i2, i3, i4, i5, i6, i7, i8, i9, i10, i11, i12, i13, i14, i15, i16, i17, i18, i19, i20, i21, i22, i23, i24, i25, i26, i27, i28, i29, i30, i31, i32, i33, i34, i35, i36, i37;
  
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
  i5.xyz = asuint(asfloat(i3.zzz) * in_TEXCOORD2.xyz);
  i5.xyz = asuint(asfloat(i3.yyy) * asfloat(i5.xyz));
  i3.z = asuint(dot(in_TEXCOORD3.xyz, in_TEXCOORD3.xyz));
  i3.z = asuint(rsqrt(asfloat(i3.z)));
  {
    float3 dxbc_v = asfloat(i3.zzz) * in_TEXCOORD3.xyz;
    r6.z = dxbc_v.z;
    i6.xy = asuint(dxbc_v.xy);
  }
  i3.yzw = asuint(asfloat(i3.yyy) * (float3(asfloat(i6.x), asfloat(i6.y), r6.z)));
  i2.x = asuint(asfloat(i2.x) * (-17.0));
  i2.x = asuint(exp2(asfloat(i2.x)));
  i2.x = asuint(asfloat(i2.x) + asfloat(i2.w));
  i2.x = asuint(log2(asfloat(i2.x)));
  i2.x = asuint(asfloat(i2.x) * (-0.05882353));
  i6.y = asuint(max(asfloat(i2.x), 0));
  i2.xzw = asuint(asfloat(i2.zzz) * asfloat(i3.yzw));
  i2.xyz = asuint(mad(asfloat(i5.xyz), asfloat(i2.yyy), asfloat(i2.xzw)));
  i2.xyz = asuint(mad(asfloat(i4.xyz), asfloat(i3.xxx), asfloat(i2.xyz)));
  i2.w = asuint(dot(asfloat(i2.xyz), asfloat(i2.xyz)));
  i2.w = asuint(rsqrt(asfloat(i2.w)));
  i2.xyz = asuint(asfloat(i2.www) * asfloat(i2.xyz));
  i3.x = asuint(dot(-in_OFFPOSITION0.xyz, -in_OFFPOSITION0.xyz));
  i3.x = asuint(rsqrt(asfloat(i3.x)));
  r7.xyz = asfloat(i3.xxx) * (-in_OFFPOSITION0.xyz);
  i3.x = asuint(dot(r7.xyz, asfloat(i4.xyz)));
  i4.x = asuint(dot(r7.xyz, asfloat(i5.xyz)));
  i4.y = asuint(dot(r7.xyz, asfloat(i3.yzw)));
  i3.y = 0 < asfloat(i3.x) ? 0xffffffffu : 0u;
  i3.zw = asuint((-asfloat(i4.xy)) / asfloat(i3.xx));
  i3.yz = i3.zw & i3.yy;
  i3.w = asuint(layerDepth + 1e-05);
  i3.yz = asuint(mad(asfloat(i3.yz), asfloat(i3.ww), in_TEXCOORD0.xy));
  i4.xyzw = asuint(emissiveMap.Sample(colorSampler, asfloat(i3.yz)).xyzw);
  i3.yzw = asuint(asfloat(i4.xyz) * emissiveTint1.xyz);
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
  i4.x = asuint(asfloat(i4.w) * hdrScale);
  i3.x = asuint(asfloat(i3.x) * asfloat(i4.x));
  i3.xyz = asuint(asfloat(i3.xxx) * asfloat(i3.yzw));
  i4.xy = uint2(in_SV_POSITION0.xy);
  i4.w = asuint(max(in_SV_POSITION0.z, 1e-08));
  i4.w = asuint(1.0 / asfloat(i4.w));
  i5.xyz = (uint3(gScene.forceViewToNormal, gScene.forceViewToNormal, gScene.forceViewToNormal)) ? i2.xyz : asuint(r7.xyz);
  i6.x = asuint(saturate(dot(asfloat(i2.xyz), asfloat(i5.xyz))));
  r5.w = dot(-asfloat(i5.xyz), asfloat(i2.xyz));
  r5.w = r5.w + r5.w;
  r7.xyz = mad(asfloat(i2.xyz), (-r5.www), (-asfloat(i5.xyz)));
  r5.w = asfloat(i6.y) * 17.0;
  r5.w = exp2(r5.w);
  r5.w = r5.w + 2.0;
  r5.w = 2.0 / r5.w;
  r6.z = sqrt(r5.w);
  i6.w = asuint((-asfloat(i6.y)) + 1.0);
  i8.x = asuint(asfloat(i6.w) * 5.0);
  i8.y = asuint(mad(asfloat(i6.w), 5.0, (-2.5)));
  i8.y = asuint(asfloat(i8.y) * 0.4);
  i8.y = asuint(max(asfloat(i8.y), 0));
  i8.zw = asuint(mad((-asfloat(i6.ww)), (float2(10.0, 5.0)), (float2(6.85741, 7.085))));
  i8.z = asuint(exp2(asfloat(i8.z)));
  i8.z = asuint(asfloat(i6.x) * asfloat(i8.z));
  i9.x = asuint(asfloat(i6.w) * asfloat(i8.x));
  i8.w = asuint(mad((-asfloat(i9.x)), 2.015905, asfloat(i8.w)));
  i8.w = asuint(exp2(asfloat(i8.w)));
  i8.w = asuint(asfloat(i6.x) * asfloat(i8.w));
  i8.yzw = asuint(asfloat(i8.yzw) * (float3(100.0, 9.13681, 9.70809)));
  i8.z = asuint(max(asfloat(i8.w), asfloat(i8.z)));
  i8.z = asuint(max(asfloat(i8.z), 1.26816));
  i8.w = asuint((-asint(gScene.numOverrideProbes)) + asint(gScene.numProbes));
  i4.w = asuint(asfloat(i4.w) * 0.0078125);
  i4.w = asuint(min(asfloat(i4.w), 15.0));
  i4.w = uint(asfloat(i4.w));
  i9.xy = i4.xy >> (uint2(6u, 6u));
  i9.z = asuint(asint(i4.w) << 4);
  i4.w = i8.w & 0xffffffe0u;
  i9.w = asuint((-asint(i4.w)) + asint(i8.w));
  i10.x = 0xffffffe0u & gScene.numProbes;
  i10.y = asuint((-asint(i10.x)) + asint(gScene.numProbes));
  i11.xy = asuint(float2(0, 0));
  i12.w = asuint(0);
  i13.yz = asuint(float2(0, 1.0));
  i14.xy = asuint(float2(0, 0));
  i15.x = asuint(1.0);
  i16.xy = asuint(float2(0, 0));
  i17.xy = asuint(float2(0, 0));
  i18.xyzw = asuint(float4(0, 0, 0, 0));
  i19.yzw = asuint(float3(0, 0, 0));
  i10.z = i4.w;
  while (true) {
    i10.w = i10.z >= gScene.numProbes ? 0xffffffffu : 0u;
    if (i10.w != 0) break;
    i11.z = i10.z >> 5u;
    i12.xyz = asuint(asint(i9.xyz) + asint(i11.xyz));
    i10.w = gProbeCullResults.Load(asint(i12.xyzw));
    i11.z = asint(i4.w) == asint(i10.z) ? 0xffffffffu : 0u;
    i11.w = dxbc_bfi(i9.w, 0u, 0u, i10.w);
    i10.w = i11.z ? i11.w : i10.w;
    i11.z = asint(i10.x) == asint(i10.z) ? 0xffffffffu : 0u;
    i11.w = dxbc_ubfe(i10.y, 0u, i10.w);
    i10.w = i11.z ? i11.w : i10.w;
    i11.z = asuint(asint(i10.z) + asint(gScene.numLights));
    i20.xyzw = i18.xyzw;
    i21.xyz = i19.yzw;
    i11.w = i10.w;
    while (true) {
      if (i11.w == 0) break;
      i12.x = firstbitlow(i11.w);
      i12.y = asuint(1 << asint(i12.x));
      i12.z = i11.w & i12.y;
      if (i12.z != 0) {
        i11.w = i11.w ^ i12.y;
        i12.y = asuint(asint(i11.z) + asint(i12.x));
        i22.xyzw = gCullConstants[i12.y].data[0].xyzw;
        i23.xy = gCullConstants[i12.y].data[1].xy;
        i22.xyz = asuint(asfloat(i22.xyz) + (-in_OFFPOSITION0.xyz));
        i23.z = i22.w;
        i22.xyz = abs(asfloat(i22.xyz)) < asfloat(i23.zxy) ? 0xffffffffu : 0u;
        i12.y = i22.y & i22.x;
        i12.y = i22.z & i12.y;
        if (i12.y != 0) {
          i12.x = asuint(asint(i10.z) + asint(i12.x));
          i22.xyzw = gProbes[i12.x].data[0].wxyz;
          i12.yz = gProbes[i12.x].data[6].xy;
          i15.zw = gProbes[i12.x].data[7].yz;
          i23.xyz = asuint((-asfloat(i22.yzw)) + in_OFFPOSITION0.xyz);
          i13.w = i15.w & 65535u;
          i14.w = dxbc_ubfe(6u, 25u, i15.w);
          i24.xyzw = gReflectionProbeBlends[i13.w].data[0].xyzw;
          i25.xyzw = gReflectionProbeBlends[i13.w].data[1].xyzw;
          i26.xyzw = gReflectionProbeBlends[i13.w].data[2].xyzw;
          i27.xyzw = gReflectionProbeBlends[i13.w].data[3].xyzw;
          i28.xyzw = gReflectionProbeBlends[i13.w].data[4].xyzw;
          i29.xyzw = gReflectionProbeBlends[i13.w].data[5].xyzw;
          i16.w = asuint(dot(asfloat(i24.xyz), asfloat(i23.xyz)));
          i16.w = asuint(saturate(asfloat(i24.w) + asfloat(i16.w)));
          i17.w = asuint(dot(asfloat(i25.xyz), asfloat(i23.xyz)));
          i17.w = asuint(saturate(asfloat(i25.w) + asfloat(i17.w)));
          i16.w = asuint(asfloat(i16.w) * asfloat(i17.w));
          i17.w = asuint(dot(asfloat(i26.xyz), asfloat(i23.xyz)));
          i17.w = asuint(saturate(asfloat(i26.w) + asfloat(i17.w)));
          i16.w = asuint(asfloat(i16.w) * asfloat(i17.w));
          i17.w = asuint(dot(asfloat(i27.xyz), asfloat(i23.xyz)));
          i17.w = asuint(saturate(asfloat(i27.w) + asfloat(i17.w)));
          i16.w = asuint(asfloat(i16.w) * asfloat(i17.w));
          i17.w = asuint(dot(asfloat(i28.xyz), asfloat(i23.xyz)));
          i17.w = asuint(saturate(asfloat(i28.w) + asfloat(i17.w)));
          i16.w = asuint(asfloat(i16.w) * asfloat(i17.w));
          i17.w = asuint(dot(asfloat(i29.xyz), asfloat(i23.xyz)));
          i17.w = asuint(saturate(asfloat(i29.w) + asfloat(i17.w)));
          i13.x = asuint(asfloat(i16.w) * asfloat(i17.w));
          i16.w = i12.y & 1u;
          i24.xy = i16.ww ? i13.xy : i13.zx;
          i13.x = i12.y;
          i25.xy = i24.xy;
          i16.w = 1u;
          while (true) {
            i17.w = asint(i16.w) >= asint(i14.w) ? 0xffffffffu : 0u;
            if (i17.w != 0) break;
            i17.w = asuint(asint(i13.w) + asint(i16.w));
            i26.xyzw = gReflectionProbeBlends[i17.w].data[0].xyzw;
            i27.xyzw = gReflectionProbeBlends[i17.w].data[1].xyzw;
            i28.xyzw = gReflectionProbeBlends[i17.w].data[2].xyzw;
            i29.xyzw = gReflectionProbeBlends[i17.w].data[3].xyzw;
            i30.xyzw = gReflectionProbeBlends[i17.w].data[4].xyzw;
            i31.xyzw = gReflectionProbeBlends[i17.w].data[5].xyzw;
            i17.w = asuint(dot(asfloat(i26.xyz), asfloat(i23.xyz)));
            i17.w = asuint(saturate(asfloat(i26.w) + asfloat(i17.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i25.x));
            i22.w = asuint(dot(asfloat(i27.xyz), asfloat(i23.xyz)));
            i22.w = asuint(saturate(asfloat(i27.w) + asfloat(i22.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i28.xyz), asfloat(i23.xyz)));
            i22.w = asuint(saturate(asfloat(i28.w) + asfloat(i22.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i29.xyz), asfloat(i23.xyz)));
            i22.w = asuint(saturate(asfloat(i29.w) + asfloat(i22.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i30.xyz), asfloat(i23.xyz)));
            i22.w = asuint(saturate(asfloat(i30.w) + asfloat(i22.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i31.xyz), asfloat(i23.xyz)));
            i22.w = asuint(saturate(asfloat(i31.w) + asfloat(i22.w)));
            i25.x = asuint(asfloat(i17.w) * asfloat(i22.w));
            i23.w = i13.x >> 2u;
            i24.z = dxbc_ubfe(1u, 2u, i13.x);
            i24.w = i23.w & 2u;
            i25.z = asuint(max(asfloat(i25.x), asfloat(i25.y)));
            i17.w = asuint(mad((-asfloat(i17.w)), asfloat(i22.w), 1.0));
            i17.w = asuint(asfloat(i17.w) * asfloat(i25.y));
            i15.y = i24.w ? i17.w : i25.z;
            i25.xy = i24.zz ? i25.xy : i15.xy;
            i16.w = asuint(asint(i16.w) + 1);
            i13.x = i23.w;
          }
          i25.y = asuint(saturate(asfloat(i25.y)));
          i12.y = asuint(asfloat(i12.z) * asfloat(i25.y));
          i13.x = 0 < asfloat(i12.y) ? 0xffffffffu : 0u;
          if (i13.x != 0) {
            i24.xyzw = gProbes[i12.x].data[1].xyzw;
            i26.xyzw = gProbes[i12.x].data[2].yxwz;
            i27.xyzw = gProbes[i12.x].data[3].xyzw;
            i28.xyzw = gProbes[i12.x].data[4].zwxy;
            i29.xyzw = gProbes[i12.x].data[5].xyzw;
            i30.xyzw = gProbes[i12.x].data[8].xyzw;
            i31.xyzw = gProbes[i12.x].data[9].xyzw;
            i32.xyzw = gProbes[i12.x].data[10].xyzw;
            i33.xyzw = gProbes[i12.x].data[11].xyzw;
            i34.xyzw = gProbes[i12.x].data[12].xyzw;
            i35.xyzw = gProbes[i12.x].data[13].xyzw;
            i21.z = asuint(mad(asfloat(i25.y), asfloat(i12.z), asfloat(i21.z)));
            i12.x = asuint(asfloat(i15.z) * asfloat(i12.y));
            i12.y = asuint(dot(r7.xyz, asfloat(i30.xyz)));
            i12.z = asuint(dot(asfloat(i23.xyz), asfloat(i30.xyz)));
            i12.z = asuint((-asfloat(i30.w)) + asfloat(i12.z));
            i13.x = asfloat(i12.z) >= 0 ? 0xffffffffu : 0u;
            i12.z = asuint(max(asfloat(i8.y), abs(asfloat(i12.z))));
            i12.z = i13.x ? i12.z : asuint(-asfloat(i12.z));
            i12.y = asuint(max((-asfloat(i12.y)), 1e-07));
            i12.y = asuint(asfloat(i12.z) / asfloat(i12.y));
            i12.y = asuint(min(abs(asfloat(i12.y)), 131072.0));
            i12.z = asuint(dot(r7.xyz, asfloat(i31.xyz)));
            i13.x = asuint(dot(asfloat(i23.xyz), asfloat(i31.xyz)));
            i13.x = asuint((-asfloat(i31.w)) + asfloat(i13.x));
            i13.w = asfloat(i13.x) >= 0 ? 0xffffffffu : 0u;
            i13.x = asuint(max(asfloat(i8.y), abs(asfloat(i13.x))));
            i13.x = i13.w ? i13.x : asuint(-asfloat(i13.x));
            i12.z = asuint(max((-asfloat(i12.z)), 1e-07));
            i12.z = asuint(asfloat(i13.x) / asfloat(i12.z));
            i12.y = asuint(min(abs(asfloat(i12.z)), asfloat(i12.y)));
            i12.z = asuint(dot(r7.xyz, asfloat(i32.xyz)));
            i13.x = asuint(dot(asfloat(i23.xyz), asfloat(i32.xyz)));
            i13.x = asuint((-asfloat(i32.w)) + asfloat(i13.x));
            i13.w = asfloat(i13.x) >= 0 ? 0xffffffffu : 0u;
            i13.x = asuint(max(asfloat(i8.y), abs(asfloat(i13.x))));
            i13.x = i13.w ? i13.x : asuint(-asfloat(i13.x));
            i12.z = asuint(max((-asfloat(i12.z)), 1e-07));
            i12.z = asuint(asfloat(i13.x) / asfloat(i12.z));
            i12.y = asuint(min(abs(asfloat(i12.z)), asfloat(i12.y)));
            i12.z = asuint(dot(r7.xyz, asfloat(i33.xyz)));
            i13.x = asuint(dot(asfloat(i23.xyz), asfloat(i33.xyz)));
            i13.x = asuint((-asfloat(i33.w)) + asfloat(i13.x));
            i13.w = asfloat(i13.x) >= 0 ? 0xffffffffu : 0u;
            i13.x = asuint(max(asfloat(i8.y), abs(asfloat(i13.x))));
            i13.x = i13.w ? i13.x : asuint(-asfloat(i13.x));
            i12.z = asuint(max((-asfloat(i12.z)), 1e-07));
            i12.z = asuint(asfloat(i13.x) / asfloat(i12.z));
            i12.y = asuint(min(abs(asfloat(i12.z)), asfloat(i12.y)));
            i12.z = asuint(dot(r7.xyz, asfloat(i34.xyz)));
            i13.x = asuint(dot(asfloat(i23.xyz), asfloat(i34.xyz)));
            i13.x = asuint((-asfloat(i34.w)) + asfloat(i13.x));
            i13.w = asfloat(i13.x) >= 0 ? 0xffffffffu : 0u;
            i13.x = asuint(max(asfloat(i8.y), abs(asfloat(i13.x))));
            i13.x = i13.w ? i13.x : asuint(-asfloat(i13.x));
            i12.z = asuint(max((-asfloat(i12.z)), 1e-07));
            i12.z = asuint(asfloat(i13.x) / asfloat(i12.z));
            i12.y = asuint(min(abs(asfloat(i12.z)), asfloat(i12.y)));
            i12.z = asuint(dot(r7.xyz, asfloat(i35.xyz)));
            i13.x = asuint(dot(asfloat(i23.xyz), asfloat(i35.xyz)));
            i13.x = asuint((-asfloat(i35.w)) + asfloat(i13.x));
            i13.w = asfloat(i13.x) >= 0 ? 0xffffffffu : 0u;
            i13.x = asuint(max(asfloat(i8.y), abs(asfloat(i13.x))));
            i13.x = i13.w ? i13.x : asuint(-asfloat(i13.x));
            i12.z = asuint(max((-asfloat(i12.z)), 1e-07));
            i12.z = asuint(asfloat(i13.x) / asfloat(i12.z));
            i12.y = asuint(min(abs(asfloat(i12.z)), asfloat(i12.y)));
            i30.x = i27.w;
            i30.yz = i28.zw;
            i25.xzw = asuint(asfloat(i23.xyz) + asfloat(i30.xyz));
            i25.xzw = asuint(mad(r7.xyz, asfloat(i12.yyy), asfloat(i25.xzw)));
            i12.z = asuint(dot(asfloat(i25.xzw), asfloat(i25.xzw)));
            i12.z = asuint(sqrt(asfloat(i12.z)));
            i12.y = asuint(asfloat(i12.y) / asfloat(i12.z));
            i12.y = asuint(asfloat(i12.y) + asfloat(i12.y));
            i12.y = asuint(sqrt(asfloat(i12.y)));
            i12.y = asuint(mad(asfloat(i6.w), 5.0, asfloat(i12.y)));
            i12.y = asuint(asfloat(i12.y) + (-0.8448));
            i22.y = i24.z;
            i22.z = i26.x;
            i30.x = asuint(dot(asfloat(i25.xzw), asfloat(i22.xyz)));
            i31.xy = i24.xw;
            i31.z = i26.w;
            i30.y = asuint(dot(asfloat(i25.xzw), asfloat(i31.xyz)));
            i26.x = i24.y;
            i30.z = asuint(dot(asfloat(i25.xzw), asfloat(i26.xyz)));
            i12.z = dxbc_ubfe(9u, 16u, i15.w);
            i30.w = asuint(float(i12.z));
            i15.yzw = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i30.xyzw), asfloat(i12.y)).xyz);
            i24.x = asuint(dot(asfloat(i23.xyz), asfloat(i22.xyz)));
            i24.y = asuint(dot(asfloat(i23.xyz), asfloat(i31.xyz)));
            i24.z = asuint(dot(asfloat(i23.xyz), asfloat(i26.xyz)));
            i23.xyz = asuint(saturate(mad(asfloat(i24.xyz), asfloat(i27.xyz), (float3(0.5, 0.5, 0.5)))));
            i28.z = i29.x;
            i23.xyz = asuint(mad(asfloat(i23.xyz), asfloat(i28.xyz), asfloat(i29.yzw)));
            i30.x = asuint(dot(asfloat(i2.xyz), asfloat(i22.xyz)));
            i30.y = asuint(dot(asfloat(i2.xyz), asfloat(i31.xyz)));
            i30.z = asuint(dot(asfloat(i2.xyz), asfloat(i26.xyz)));
            i22.xyz = (float3(0, 0, 0)) < asfloat(i30.xyz) ? 0xffffffffu : 0u;
            i14.z = asuint(i22.x ? 0 : 0.5);
            i24.xyz = asuint(asfloat(i14.xyz) + asfloat(i23.xyz));
            i24.xyz = asuint(gProbeXArray.SampleLevel(gBilinearClampSampler, asfloat(i24.xyz), 0).xyz);
            i25.xzw = asuint(asfloat(i30.xyz) * asfloat(i30.xyz));
            i25.xzw = asuint(asfloat(i12.xxx) * asfloat(i25.xzw));
            i16.z = asuint(i22.y ? 0 : 0.5);
            i22.xyw = asuint(asfloat(i16.xyz) + asfloat(i23.xyz));
            i22.xyw = asuint(gProbeYArray.SampleLevel(gBilinearClampSampler, asfloat(i22.xyw), 0).xyz);
            i22.xyw = asuint(asfloat(i25.zzz) * asfloat(i22.xyw));
            i22.xyw = asuint(mad(asfloat(i24.xyz), asfloat(i25.xxx), asfloat(i22.xyw)));
            i17.z = asuint(i22.z ? 0 : 0.5);
            i23.xyz = asuint(asfloat(i17.xyz) + asfloat(i23.xyz));
            i23.xyz = asuint(gProbeZArray.SampleLevel(gBilinearClampSampler, asfloat(i23.xyz), 0).xyz);
            i22.xyz = asuint(mad(asfloat(i23.xyz), asfloat(i25.www), asfloat(i22.xyw)));
            i23.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i30.xyzw), 6.0).xyz);
            i24.xyz = asuint(asfloat(i22.xyz) * asfloat(i23.xyz));
            i12.y = asuint(dot(asfloat(i24.xyz), float3(0.2126, 0.7152, 0.0722)));
            i20.xyz = asuint(mad(asfloat(i22.xyz), asfloat(i23.xyz), asfloat(i20.xyz)));
            i12.z = asuint(asfloat(i8.z) * asfloat(i12.y));
            i15.yzw = asuint(asfloat(i12.xxx) * asfloat(i15.yzw));
            i12.x = asuint(dot(asfloat(i15.yzw), float3(0.2126, 0.7152, 0.0722)));
            i12.x = asuint(mad(asfloat(i8.z), asfloat(i12.y), asfloat(i12.x)));
            i12.x = asuint(asfloat(i12.z) / asfloat(i12.x));
            i22.x = i20.w;
            i22.yz = i21.xy;
            i21.xyw = asuint(mad(asfloat(i15.zwy), asfloat(i12.xxx), asfloat(i22.yzx)));
            i20.w = i21.w;
          }
        }
      }
    }
    i18.xyzw = i20.xyzw;
    i19.yzw = i21.xyz;
    i10.z = asuint(asint(i10.z) + 32);
  }
  i10.x = asfloat(i19.w) < 1.0 ? 0xffffffffu : 0u;
  if (i10.x != 0) {
    i10.xy = asuint(float2(0, 0));
    i11.w = asuint(0);
    i12.yz = asuint(float2(0, 1.0));
    i13.xy = asuint(float2(0, 0));
    i14.x = asuint(1.0);
    i15.xy = asuint(float2(0, 0));
    i16.xy = asuint(float2(0, 0));
    i17.x = i18.w;
    i17.yzw = i19.yzw;
    i20.xyz = i18.xyz;
    i10.w = i19.w;
    i12.w = asuint(0);
    while (true) {
      i13.w = i12.w >= i8.w ? 0xffffffffu : 0u;
      if (i13.w != 0) break;
      i10.z = i12.w >> 5u;
      i11.xyz = asuint(asint(i9.xyz) + asint(i10.xyz));
      i10.z = gProbeCullResults.Load(asint(i11.xyzw));
      i11.x = asint(i4.w) == asint(i12.w) ? 0xffffffffu : 0u;
      i11.y = dxbc_ubfe(i9.w, 0u, i10.z);
      i10.z = i11.x ? i11.y : i10.z;
      i11.x = asuint(asint(i12.w) + asint(gScene.numLights));
      i21.xyzw = i17.xyzw;
      i22.xyz = i20.xyz;
      i11.y = i10.w;
      i11.z = i10.z;
      while (true) {
        if (i11.z == 0) break;
        i13.w = firstbitlow(i11.z);
        i14.z = asuint(1 << asint(i13.w));
        i14.w = i11.z & i14.z;
        if (i14.w != 0) {
          i11.z = i11.z ^ i14.z;
          i14.z = asuint(asint(i11.x) + asint(i13.w));
          i23.xyzw = gCullConstants[i14.z].data[0].xyzw;
          i24.xy = gCullConstants[i14.z].data[1].xy;
          i23.xyz = asuint(asfloat(i23.xyz) + (-in_OFFPOSITION0.xyz));
          i24.z = i23.w;
          i23.xyz = abs(asfloat(i23.xyz)) < asfloat(i24.zxy) ? 0xffffffffu : 0u;
          i14.z = i23.y & i23.x;
          i14.z = i23.z & i14.z;
          if (i14.z != 0) {
            i13.w = asuint(asint(i12.w) + asint(i13.w));
            i23.xyzw = gProbes[i13.w].data[0].wxyz;
            i14.zw = gProbes[i13.w].data[6].xy;
            i24.xy = gProbes[i13.w].data[7].yz;
            i25.xyz = asuint((-asfloat(i23.yzw)) + in_OFFPOSITION0.xyz);
            i15.w = i24.y & 65535u;
            i16.w = dxbc_ubfe(6u, 25u, i24.y);
            i26.xyzw = gReflectionProbeBlends[i15.w].data[0].xyzw;
            i27.xyzw = gReflectionProbeBlends[i15.w].data[1].xyzw;
            i28.xyzw = gReflectionProbeBlends[i15.w].data[2].xyzw;
            i29.xyzw = gReflectionProbeBlends[i15.w].data[3].xyzw;
            i30.xyzw = gReflectionProbeBlends[i15.w].data[4].xyzw;
            i31.xyzw = gReflectionProbeBlends[i15.w].data[5].xyzw;
            i20.w = asuint(dot(asfloat(i26.xyz), asfloat(i25.xyz)));
            i20.w = asuint(saturate(asfloat(i26.w) + asfloat(i20.w)));
            i22.w = asuint(dot(asfloat(i27.xyz), asfloat(i25.xyz)));
            i22.w = asuint(saturate(asfloat(i27.w) + asfloat(i22.w)));
            i20.w = asuint(asfloat(i20.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i28.xyz), asfloat(i25.xyz)));
            i22.w = asuint(saturate(asfloat(i28.w) + asfloat(i22.w)));
            i20.w = asuint(asfloat(i20.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i29.xyz), asfloat(i25.xyz)));
            i22.w = asuint(saturate(asfloat(i29.w) + asfloat(i22.w)));
            i20.w = asuint(asfloat(i20.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i30.xyz), asfloat(i25.xyz)));
            i22.w = asuint(saturate(asfloat(i30.w) + asfloat(i22.w)));
            i20.w = asuint(asfloat(i20.w) * asfloat(i22.w));
            i22.w = asuint(dot(asfloat(i31.xyz), asfloat(i25.xyz)));
            i22.w = asuint(saturate(asfloat(i31.w) + asfloat(i22.w)));
            i12.x = asuint(asfloat(i20.w) * asfloat(i22.w));
            i20.w = i14.z & 1u;
            i24.zw = i20.ww ? i12.xy : i12.zx;
            i12.x = i14.z;
            i26.xy = i24.zw;
            i20.w = 1u;
            while (true) {
              i22.w = asint(i20.w) >= asint(i16.w) ? 0xffffffffu : 0u;
              if (i22.w != 0) break;
              i22.w = asuint(asint(i15.w) + asint(i20.w));
              i27.xyzw = gReflectionProbeBlends[i22.w].data[0].xyzw;
              i28.xyzw = gReflectionProbeBlends[i22.w].data[1].xyzw;
              i29.xyzw = gReflectionProbeBlends[i22.w].data[2].xyzw;
              i30.xyzw = gReflectionProbeBlends[i22.w].data[3].xyzw;
              i31.xyzw = gReflectionProbeBlends[i22.w].data[4].xyzw;
              i32.xyzw = gReflectionProbeBlends[i22.w].data[5].xyzw;
              i22.w = asuint(dot(asfloat(i27.xyz), asfloat(i25.xyz)));
              i22.w = asuint(saturate(asfloat(i27.w) + asfloat(i22.w)));
              i22.w = asuint(asfloat(i22.w) * asfloat(i26.x));
              i23.w = asuint(dot(asfloat(i28.xyz), asfloat(i25.xyz)));
              i23.w = asuint(saturate(asfloat(i28.w) + asfloat(i23.w)));
              i22.w = asuint(asfloat(i22.w) * asfloat(i23.w));
              i23.w = asuint(dot(asfloat(i29.xyz), asfloat(i25.xyz)));
              i23.w = asuint(saturate(asfloat(i29.w) + asfloat(i23.w)));
              i22.w = asuint(asfloat(i22.w) * asfloat(i23.w));
              i23.w = asuint(dot(asfloat(i30.xyz), asfloat(i25.xyz)));
              i23.w = asuint(saturate(asfloat(i30.w) + asfloat(i23.w)));
              i22.w = asuint(asfloat(i22.w) * asfloat(i23.w));
              i23.w = asuint(dot(asfloat(i31.xyz), asfloat(i25.xyz)));
              i23.w = asuint(saturate(asfloat(i31.w) + asfloat(i23.w)));
              i22.w = asuint(asfloat(i22.w) * asfloat(i23.w));
              i23.w = asuint(dot(asfloat(i32.xyz), asfloat(i25.xyz)));
              i23.w = asuint(saturate(asfloat(i32.w) + asfloat(i23.w)));
              i26.x = asuint(asfloat(i22.w) * asfloat(i23.w));
              i25.w = i12.x >> 2u;
              i26.z = dxbc_ubfe(1u, 2u, i12.x);
              i26.w = i25.w & 2u;
              i27.x = asuint(max(asfloat(i26.x), asfloat(i26.y)));
              i22.w = asuint(mad((-asfloat(i22.w)), asfloat(i23.w), 1.0));
              i22.w = asuint(asfloat(i22.w) * asfloat(i26.y));
              i14.y = i26.w ? i22.w : i27.x;
              i26.xy = i26.zz ? i26.xy : i14.xy;
              i20.w = asuint(asint(i20.w) + 1);
              i12.x = i25.w;
            }
            i12.x = asuint(saturate((-asfloat(i11.y)) + asfloat(i26.y)));
            i14.y = asuint(asfloat(i14.w) * asfloat(i12.x));
            i14.z = 0 < asfloat(i14.y) ? 0xffffffffu : 0u;
            if (i14.z != 0) {
              i27.xyzw = gProbes[i13.w].data[1].xyzw;
              i28.xyzw = gProbes[i13.w].data[2].yxwz;
              i29.xyzw = gProbes[i13.w].data[3].xyzw;
              i30.xyzw = gProbes[i13.w].data[4].zwxy;
              i31.xyzw = gProbes[i13.w].data[5].xyzw;
              i32.xyzw = gProbes[i13.w].data[8].xyzw;
              i33.xyzw = gProbes[i13.w].data[9].xyzw;
              i34.xyzw = gProbes[i13.w].data[10].xyzw;
              i35.xyzw = gProbes[i13.w].data[11].xyzw;
              i36.xyzw = gProbes[i13.w].data[12].xyzw;
              i37.xyzw = gProbes[i13.w].data[13].xyzw;
              i21.w = asuint(mad(asfloat(i12.x), asfloat(i14.w), asfloat(i21.w)));
              i12.x = asuint(asfloat(i24.x) * asfloat(i14.y));
              i13.w = asuint(dot(r7.xyz, asfloat(i32.xyz)));
              i14.y = asuint(dot(asfloat(i25.xyz), asfloat(i32.xyz)));
              i14.y = asuint((-asfloat(i32.w)) + asfloat(i14.y));
              i14.z = asfloat(i14.y) >= 0 ? 0xffffffffu : 0u;
              i14.y = asuint(max(asfloat(i8.y), abs(asfloat(i14.y))));
              i14.y = i14.z ? i14.y : asuint(-asfloat(i14.y));
              i13.w = asuint(max((-asfloat(i13.w)), 1e-07));
              i13.w = asuint(asfloat(i14.y) / asfloat(i13.w));
              i13.w = asuint(min(abs(asfloat(i13.w)), 131072.0));
              i14.y = asuint(dot(r7.xyz, asfloat(i33.xyz)));
              i14.z = asuint(dot(asfloat(i25.xyz), asfloat(i33.xyz)));
              i14.z = asuint((-asfloat(i33.w)) + asfloat(i14.z));
              i14.w = asfloat(i14.z) >= 0 ? 0xffffffffu : 0u;
              i14.z = asuint(max(asfloat(i8.y), abs(asfloat(i14.z))));
              i14.z = i14.w ? i14.z : asuint(-asfloat(i14.z));
              i14.y = asuint(max((-asfloat(i14.y)), 1e-07));
              i14.y = asuint(asfloat(i14.z) / asfloat(i14.y));
              i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.y))));
              i14.y = asuint(dot(r7.xyz, asfloat(i34.xyz)));
              i14.z = asuint(dot(asfloat(i25.xyz), asfloat(i34.xyz)));
              i14.z = asuint((-asfloat(i34.w)) + asfloat(i14.z));
              i14.w = asfloat(i14.z) >= 0 ? 0xffffffffu : 0u;
              i14.z = asuint(max(asfloat(i8.y), abs(asfloat(i14.z))));
              i14.z = i14.w ? i14.z : asuint(-asfloat(i14.z));
              i14.y = asuint(max((-asfloat(i14.y)), 1e-07));
              i14.y = asuint(asfloat(i14.z) / asfloat(i14.y));
              i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.y))));
              i14.y = asuint(dot(r7.xyz, asfloat(i35.xyz)));
              i14.z = asuint(dot(asfloat(i25.xyz), asfloat(i35.xyz)));
              i14.z = asuint((-asfloat(i35.w)) + asfloat(i14.z));
              i14.w = asfloat(i14.z) >= 0 ? 0xffffffffu : 0u;
              i14.z = asuint(max(asfloat(i8.y), abs(asfloat(i14.z))));
              i14.z = i14.w ? i14.z : asuint(-asfloat(i14.z));
              i14.y = asuint(max((-asfloat(i14.y)), 1e-07));
              i14.y = asuint(asfloat(i14.z) / asfloat(i14.y));
              i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.y))));
              i14.y = asuint(dot(r7.xyz, asfloat(i36.xyz)));
              i14.z = asuint(dot(asfloat(i25.xyz), asfloat(i36.xyz)));
              i14.z = asuint((-asfloat(i36.w)) + asfloat(i14.z));
              i14.w = asfloat(i14.z) >= 0 ? 0xffffffffu : 0u;
              i14.z = asuint(max(asfloat(i8.y), abs(asfloat(i14.z))));
              i14.z = i14.w ? i14.z : asuint(-asfloat(i14.z));
              i14.y = asuint(max((-asfloat(i14.y)), 1e-07));
              i14.y = asuint(asfloat(i14.z) / asfloat(i14.y));
              i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.y))));
              i14.y = asuint(dot(r7.xyz, asfloat(i37.xyz)));
              i14.z = asuint(dot(asfloat(i25.xyz), asfloat(i37.xyz)));
              i14.z = asuint((-asfloat(i37.w)) + asfloat(i14.z));
              i14.w = asfloat(i14.z) >= 0 ? 0xffffffffu : 0u;
              i14.z = asuint(max(asfloat(i8.y), abs(asfloat(i14.z))));
              i14.z = i14.w ? i14.z : asuint(-asfloat(i14.z));
              i14.y = asuint(max((-asfloat(i14.y)), 1e-07));
              i14.y = asuint(asfloat(i14.z) / asfloat(i14.y));
              i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.y))));
              i32.x = i29.w;
              i32.yz = i30.zw;
              i14.yzw = asuint(asfloat(i25.xyz) + asfloat(i32.xyz));
              i14.yzw = asuint(mad(r7.xyz, asfloat(i13.www), asfloat(i14.yzw)));
              i15.w = asuint(dot(asfloat(i14.yzw), asfloat(i14.yzw)));
              i15.w = asuint(sqrt(asfloat(i15.w)));
              i13.w = asuint(asfloat(i13.w) / asfloat(i15.w));
              i13.w = asuint(asfloat(i13.w) + asfloat(i13.w));
              i13.w = asuint(sqrt(asfloat(i13.w)));
              i13.w = asuint(mad(asfloat(i6.w), 5.0, asfloat(i13.w)));
              i13.w = asuint(asfloat(i13.w) + (-0.8448));
              i23.y = i27.z;
              i23.z = i28.x;
              i32.x = asuint(dot(asfloat(i14.yzw), asfloat(i23.xyz)));
              i33.xy = i27.xw;
              i33.z = i28.w;
              i32.y = asuint(dot(asfloat(i14.yzw), asfloat(i33.xyz)));
              i28.x = i27.y;
              i32.z = asuint(dot(asfloat(i14.yzw), asfloat(i28.xyz)));
              i14.y = dxbc_ubfe(9u, 16u, i24.y);
              i32.w = asuint(float(i14.y));
              i14.yzw = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i32.xyzw), asfloat(i13.w)).xyz);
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
              i13.z = asuint(i23.x ? 0 : 0.5);
              i25.xyz = asuint(asfloat(i13.xyz) + asfloat(i24.xyz));
              i25.xyz = asuint(gProbeXArray.SampleLevel(gBilinearClampSampler, asfloat(i25.xyz), 0).xyz);
              i26.xzw = asuint(asfloat(i32.xyz) * asfloat(i32.xyz));
              i26.xzw = asuint(asfloat(i12.xxx) * asfloat(i26.xzw));
              i15.z = asuint(i23.y ? 0 : 0.5);
              i23.xyw = asuint(asfloat(i15.xyz) + asfloat(i24.xyz));
              i23.xyw = asuint(gProbeYArray.SampleLevel(gBilinearClampSampler, asfloat(i23.xyw), 0).xyz);
              i23.xyw = asuint(asfloat(i26.zzz) * asfloat(i23.xyw));
              i23.xyw = asuint(mad(asfloat(i25.xyz), asfloat(i26.xxx), asfloat(i23.xyw)));
              i16.z = asuint(i23.z ? 0 : 0.5);
              i24.xyz = asuint(asfloat(i16.xyz) + asfloat(i24.xyz));
              i24.xyz = asuint(gProbeZArray.SampleLevel(gBilinearClampSampler, asfloat(i24.xyz), 0).xyz);
              i23.xyz = asuint(mad(asfloat(i24.xyz), asfloat(i26.www), asfloat(i23.xyw)));
              i24.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i32.xyzw), 6.0).xyz);
              i25.xyz = asuint(asfloat(i23.xyz) * asfloat(i24.xyz));
              i13.z = asuint(dot(asfloat(i25.xyz), float3(0.2126, 0.7152, 0.0722)));
              i22.xyz = asuint(mad(asfloat(i23.xyz), asfloat(i24.xyz), asfloat(i22.xyz)));
              i13.w = asuint(asfloat(i8.z) * asfloat(i13.z));
              i14.yzw = asuint(asfloat(i12.xxx) * asfloat(i14.yzw));
              i12.x = asuint(dot(asfloat(i14.yzw), float3(0.2126, 0.7152, 0.0722)));
              i12.x = asuint(mad(asfloat(i8.z), asfloat(i13.z), asfloat(i12.x)));
              i12.x = asuint(asfloat(i13.w) / asfloat(i12.x));
              i21.xyz = asuint(mad(asfloat(i14.yzw), asfloat(i12.xxx), asfloat(i21.xyz)));
            }
          }
        }
      }
      i17.xyzw = i21.xyzw;
      i20.xyz = i22.xyz;
      i12.w = asuint(asint(i12.w) + 32);
    }
    i19.xyzw = i17.zxyw;
    i18.xyz = i20.xyz;
    i19.xyzw = i19.yzxw;
  } else {
    i19.x = i18.w;
  }
  i4.w = asuint(max(asfloat(i19.w), 1.0));
  i4.w = asuint(rcp(asfloat(i4.w)));
  i19.w = asuint(saturate(asfloat(i19.w)));
  i8.yzw = asuint(asfloat(i4.www) * asfloat(i18.xyz));
  i10.xyz = asuint(asfloat(i4.www) * asfloat(i19.xyz));
  i6.w = asfloat(i19.w) < 0.99 ? 0xffffffffu : 0u;
  if (i6.w != 0) {
    i6.w = asuint((-asfloat(i19.w)) + 1.0);
    i9.w = asuint(asfloat(i6.w) * gScene.sun.globalProbeExposure);
    i11.xyz = asuint(in_OFFPOSITION0.xyz + (-asfloat(gScene.globalProbe.data[0].xyz)));
    i12.x = asuint(asfloat(i11.x) * asfloat(gScene.globalProbe.data[0].w));
    i12.yz = asuint(asfloat(i11.yz) * asfloat(gScene.globalProbe.data[1].xy));
    i11.xyz = asuint(saturate(asfloat(i12.xyz) + (float3(0.5, 0.5, 0.5))));
    i12.xy = asuint(asfloat(i11.xy) * asfloat(gScene.globalProbe.data[1].zw));
    i12.z = asuint(asfloat(i11.z) * asfloat(gScene.globalProbe.data[2].x));
    i11.xyz = asuint(asfloat(i12.xyz) + asfloat(gScene.globalProbe.data[2].yzw));
    i12.xyz = (float3(0, 0, 0)) < asfloat(i2.xyz) ? 0xffffffffu : 0u;
    i12.xyz = asuint(i12.xyz ? (float3(0, 0, 0)) : (float3(0.5, 0.5, 0.5)));
    i12.w = asuint(0);
    i13.xyz = asuint(asfloat(i11.xyz) + asfloat(i12.wwx));
    i13.xyz = asuint(gProbeXArray.SampleLevel(gBilinearClampSampler, asfloat(i13.xyz), 0).xyz);
    i14.xyz = asuint(asfloat(i2.xyz) * asfloat(i2.xyz));
    i14.xyz = asuint(asfloat(i9.www) * asfloat(i14.xyz));
    i15.xyz = asuint(asfloat(i11.xyz) + asfloat(i12.wwy));
    i15.xyz = asuint(gProbeYArray.SampleLevel(gBilinearClampSampler, asfloat(i15.xyz), 0).xyz);
    i15.xyz = asuint(asfloat(i14.yyy) * asfloat(i15.xyz));
    i13.xyz = asuint(mad(asfloat(i13.xyz), asfloat(i14.xxx), asfloat(i15.xyz)));
    i11.xyz = asuint(asfloat(i11.xyz) + asfloat(i12.wwz));
    i11.xyz = asuint(gProbeZArray.SampleLevel(gBilinearClampSampler, asfloat(i11.xyz), 0).xyz);
    i11.xyz = asuint(mad(asfloat(i11.xyz), asfloat(i14.zzz), asfloat(i13.xyz)));
    i2.w = asuint(0);
    i12.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, asfloat(i2.xyzw), 6.0).xyz);
    i11.xyz = asuint(asfloat(i11.xyz) * asfloat(i12.xyz));
    i2.w = asuint(dot(asfloat(i11.xyz), float3(0.2126, 0.7152, 0.0722)));
    i8.yzw = asuint(mad(asfloat(i18.xyz), asfloat(i4.www), asfloat(i11.xyz)));
    i7.w = asuint(0);
    i11.xyz = asuint(gReflectionProbeArray.SampleLevel(gTrilinearClampSampler, float4(r7.x, r7.y, r7.z, asfloat(i7.w)), asfloat(i8.x)).xyz);
    i4.w = asuint(mad(gScene.sun.globalProbeExposure, asfloat(i6.w), (-asfloat(i2.w))));
    i2.w = asuint(mad(asfloat(i6.y), asfloat(i4.w), asfloat(i2.w)));
    i10.xyz = asuint(mad(asfloat(i11.xyz), asfloat(i2.www), asfloat(i10.xyz)));
  }
  i2.w = asuint(asfloat(i1.x) + asfloat(i6.x));
  i2.w = asuint(log2(abs(asfloat(i2.w))));
  i2.w = asuint(asfloat(i2.w) * r6.z);
  i2.w = asuint(exp2(asfloat(i2.w)));
  i2.w = asuint(asfloat(i1.x) + asfloat(i2.w));
  i2.w = asuint(saturate(asfloat(i2.w) + (-1.0)));
  i8.xyz = asuint(asfloat(i1.xxx) * asfloat(i8.yzw));
  i6.yw = asuint(mad(asfloat(i6.xy), (float2(0.984375, 0.984375)), (float2(0.0078125, 0.0078125))));
  i6.yw = asuint(gEnvBRDFGeneric.SampleLevel(gBilinearClampSampler, asfloat(i6.yw), 0).xy);
  i10.xyz = asuint(asfloat(i2.www) * asfloat(i10.xyz));
  i11.xyz = asuint(asfloat(i6.yyy) * asfloat(i10.yzx));
  i10.xyz = asuint(asfloat(i6.www) * asfloat(i10.xyz));
  i1.x = asuint(sqrt(r6.z));
  i1.x = asuint(mad(asfloat(i1.x), 0.5, 0.5));
  i1.x = asuint(asfloat(i1.x) * asfloat(i1.x));
  i2.w = asuint(asfloat(i1.x) * 0.5);
  i1.x = asuint(mad((-asfloat(i1.x)), 0.5, 1.0));
  i4.w = asuint(mad(asfloat(i6.x), asfloat(i1.x), asfloat(i2.w)));
  i1.x = asuint(asfloat(i1.x) * asfloat(i4.w));
  i2.w = asuint(asfloat(i2.w) * asfloat(i4.w));
  i4.w = asuint(dot(asfloat(i2.xyz), gScene.sun.wldDir.xyz));
  i6.y = asuint(saturate(asfloat(i4.w)));
  i6.w = 0 >= asfloat(i6.y) ? 0xffffffffu : 0u;
  if (i6.w != 0) {
    i7.w = asuint(0);
  }
  if (i6.w == 0) {
    i6.w = 1 != asint(gScene.sun.toolsGfxDisableSunShadow) ? 0xffffffffu : 0u;
    if (i6.w != 0) {
      i12.xyz = asuint(in_OFFPOSITION0.yyy * (float3(gScene.sun.sstLightingConstants.offToPinTransform._m10, gScene.sun.sstLightingConstants.offToPinTransform._m11, gScene.sun.sstLightingConstants.offToPinTransform._m12)));
      i12.xyz = asuint(mad(in_OFFPOSITION0.xxx, (float3(gScene.sun.sstLightingConstants.offToPinTransform._m00, gScene.sun.sstLightingConstants.offToPinTransform._m01, gScene.sun.sstLightingConstants.offToPinTransform._m02)), asfloat(i12.xyz)));
      i12.xyz = asuint(mad(in_OFFPOSITION0.zzz, (float3(gScene.sun.sstLightingConstants.offToPinTransform._m20, gScene.sun.sstLightingConstants.offToPinTransform._m21, gScene.sun.sstLightingConstants.offToPinTransform._m22)), asfloat(i12.xyz)));
      i12.xyz = asuint(asfloat(i12.xyz) + (float3(gScene.sun.sstLightingConstants.offToPinTransform._m30, gScene.sun.sstLightingConstants.offToPinTransform._m31, gScene.sun.sstLightingConstants.offToPinTransform._m32)));
      i6.w = asuint(asfloat(i12.z) + (-gScene.sun.splitDepthOffset));
      i6.w = asuint(mad((-asfloat(i6.w)), 6.1035156e-05, 1.0));
      i9.w = asuint(saturate(asfloat(i6.w)));
      i9.w = asfloat(i6.w) == asfloat(i9.w) ? 0xffffffffu : 0u;
      if (i9.w != 0) {
        i9.w = asuint(0);
        i13.xy = asuint(float2(0, 0));
        while (true) {
          i10.w = asfloat(i9.w) >= 3.0 ? 0xffffffffu : 0u;
          if (i10.w != 0) break;
          i10.w = uint(asfloat(i9.w));
          i14.xy = asuint(asfloat(i12.xy) + (-gScene.sun.splitPinTransform[asint(i10.w)].xy));
          i14.xy = asuint(asfloat(i14.xy) * gScene.sun.splitPinTransform[asint(i10.w)].zz);
          i10.w = asuint(max(abs(asfloat(i14.y)), abs(asfloat(i14.x))));
          i10.w = asfloat(i10.w) < 1.0 ? 0xffffffffu : 0u;
          if (i10.w != 0) {
            i13.xy = asuint(mad(asfloat(i14.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
            break;
          }
          i9.w = asuint(asfloat(i9.w) + 1.0);
          i13.xy = asuint(float2(0, 0));
        }
      } else {
        i9.w = asuint(3.0);
      }
      i10.w = asfloat(i9.w) >= 3.0 ? 0xffffffffu : 0u;
      if (i10.w != 0) {
        i14.xyz = asuint((float3(128.0, 0.5, 0.5)) * (float3(gScene.sun.sstLightingConstants.constants.inchesPerTexel, gScene.sun.sstLightingConstants.constants.dimensionInTiles.x, gScene.sun.sstLightingConstants.constants.dimensionInTiles.y)));
        i15.xz = asuint(rcp(asfloat(i14.xx)));
        i15.y = asuint(-asfloat(i15.z));
        i14.xyz = asuint(mad(asfloat(i12.xyx), asfloat(i15.xyz), asfloat(i14.yzy)));
        i15.xyz = asuint((float3(-0.0078125, -0.0078125, -0.0078125)) + gScene.sun.sstLightingConstants.constants.dimensionInTiles.xyx);
        i14.xyz = asuint(max(asfloat(i14.xyz), (float3(0, 0, 0))));
        i14.xyz = asuint(min(asfloat(i15.xyz), asfloat(i14.xyz)));
        i15.xy = asuint(asfloat(i14.zy) * (float2(gScene.sun.sstLightingConstants.coordScale, gScene.sun.sstLightingConstants.coordScale)));
        i15.xy = asuint(floor(asfloat(i15.xy)));
        i12.w = asuint(asfloat(i15.y) * gScene.sun.sstLightingConstants.constants.dimensionInTiles.x);
        i12.w = asuint(mad(asfloat(i12.w), gScene.sun.sstLightingConstants.coordScale, asfloat(i15.x)));
        i12.w = uint(asfloat(i12.w));
        i12.w = asuint(asint(i12.w) + asint(gScene.sun.sstLightingConstants.rootOffset));
        i13.w = gSunShadowTree[i12.w];
        i14.w = i13.w & 0x40000000u;
        i15.x = asuint(asint(i13.w) << 2);
        if (i14.w == 0) {
          i14.w = i13.w & 0x01ffffffu;
          i16.x = asuint(asint(i12.w) + asint(i14.w));
          i12.w = i13.w >> 25u;
          i12.w = asuint(float(i12.w));
          i14.xyz = asuint(asfloat(i12.www) * asfloat(i14.xyz));
          i14.xyz = asuint(frac(asfloat(i14.xyz)));
          i14.xyz = asuint(asfloat(i14.xyz) * (float3(128.0, 128.0, 128.0)));
          i14.xyz = uint3(asfloat(i14.xyz));
          i16.z = gSunShadowTree[i16.x];
          i15.yz = i14.zy >> (uint2(6u, 6u));
          i12.w = i16.z & 0xc0000000u;
          i13.w = asuint(asint(i16.x) + 1);
          i13.w = gSunShadowTree[i13.w];
          i13.w = i15.z ? i16.z : i13.w;
          i14.w = i13.w >> 13u;
          i13.w = i15.y ? i14.w : i13.w;
          i13.w = i13.w & 8191u;
          i17.x = asuint(asint(i13.w) + asint(i16.x));
          i17.z = gSunShadowTree[i17.x];
          i16.y = asuint(0);
          i17.y = 1u;
          i15.yzw = i12.www ? i16.xyz : i17.xyz;
          i17.yz = i12.ww ? (uint2(6u, 1u)) : (uint2(5u, 2u));
          i18.xy = i14.zy >> i17.yy;
          i18.xy = i18.xy & (uint2(1u, 1u));
          i13.w = i15.w & 0xc0000000u;
          i14.w = asuint(asint(i15.y) + 1);
          i14.w = gSunShadowTree[i14.w];
          i14.w = i18.y ? i15.w : i14.w;
          i16.w = i14.w >> 13u;
          i14.w = i18.x ? i16.w : i14.w;
          i14.w = i14.w & 8191u;
          i17.x = asuint(asint(i14.w) + asint(i15.y));
          i17.w = gSunShadowTree[i17.x];
          i15.yzw = i13.www ? i15.yzw : i17.xzw;
          i15.yzw = i12.www ? i16.xyz : i15.yzw;
          i12.w = i15.w & 0xc0000000u;
          if (i12.w == 0) {
            i12.w = asuint((-asint(i15.z)) + 6);
            i16.xy = i14.zy >> i12.ww;
            i12.w = i15.w | 0x40000000u;
            i13.w = dxbc_bfi(1u, 1u, i16.y, 0u);
            i13.w = dxbc_bfi(1u, 0u, i16.x, i13.w);
            i13.w = asuint(asint(i13.w) * 10);
            i12.w = i12.w >> i13.w;
            i12.w = i12.w & 1023u;
            i16.x = asuint(asint(i12.w) + asint(i15.y));
            i16.w = gSunShadowTree[i16.x];
            i16.yz = asuint(asint(i15.zz) + (int2(1, 2)));
            i12.w = asuint((-asint(i16.y)) + 6);
            i17.xy = i14.zy >> i12.ww;
            i12.w = i16.w & 0xc0000000u;
            i13.w = i16.w | 0x40000000u;
            i14.w = dxbc_bfi(1u, 1u, i17.y, 0u);
            i14.w = dxbc_bfi(1u, 0u, i17.x, i14.w);
            i14.w = asuint(asint(i14.w) * 10);
            i13.w = i13.w >> i14.w;
            i13.w = i13.w & 1023u;
            i17.x = asuint(asint(i13.w) + asint(i16.x));
            i17.z = gSunShadowTree[i17.x];
            i17.y = i16.z;
            i17.xyz = i12.www ? i16.xyw : i17.xyz;
            i13.w = asuint((-asint(i17.y)) + 6);
            i16.yz = i14.zy >> i13.ww;
            i13.w = i17.z & 0xc0000000u;
            i14.w = i17.z | 0x40000000u;
            i15.z = dxbc_bfi(1u, 1u, i16.z, 0u);
            i15.z = dxbc_bfi(1u, 0u, i16.y, i15.z);
            i15.z = asuint(asint(i15.z) * 10);
            i14.w = i14.w >> i15.z;
            i14.w = i14.w & 1023u;
            i18.x = asuint(asint(i14.w) + asint(i17.x));
            i18.y = gSunShadowTree[i18.x];
            i16.yz = i13.ww ? i17.xz : i18.xy;
            i15.yw = i12.ww ? i16.xw : i16.yz;
          }
          i12.w = i15.w & 0xc0000000u;
          if (i12.w == 0) {
            i13.w = dxbc_ubfe(14u, 15u, i15.w);
            i13.w = asuint(float(i13.w));
            i13.w = asuint(asfloat(i13.w) * gScene.sun.sstLightingConstants.constants.spanInInches);
            i13.w = asuint(asfloat(i13.w) * 6.103888e-05);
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
            i14.x = asuint(mad(asfloat(i14.x), 0.003921569, asfloat(i13.w)));
            i14.y = asuint(asint(i16.z) + 1);
            i14.z = dxbc_ubfe(1u, 1u, i14.z);
            i14.y = asuint(asint(i14.z) + asint(i14.y));
            i14.y = asuint(asint(i14.y) + asint(i15.y));
            i14.y = gSunShadowTree[i14.y];
            i14.y = i14.y >> i16.w;
            i14.y = i14.y & 65535u;
            i14.y = asuint(float(i14.y));
            i14.y = asuint(asfloat(i14.w) * asfloat(i14.y));
            i13.w = asuint(mad(asfloat(i14.y), 1.5259022e-05, asfloat(i13.w)));
            i15.x = i16.y ? i14.x : i13.w;
          } else {
            i13.w = i15.w & 0x80000000u;
            i14.x = asuint(asint(i15.y) + 1);
            i14.x = gSunShadowTree[i14.x];
            i13.w = i13.w ? i14.x : asuint(0);
            i14.x = asuint(asint(i15.w) << 2);
            i14.y = i13.w >> 16u;
            i14.y = asuint(f16tof32(i14.y));
            i13.w = i13.w & 65535u;
            i13.w = asuint(f16tof32(i13.w));
            i12.x = asuint(mad(asfloat(i12.x), asfloat(i14.y), asfloat(i14.x)));
            i12.x = asuint(mad(asfloat(i12.y), asfloat(i13.w), asfloat(i12.x)));
            i15.x = i12.w ? i12.x : i15.x;
          }
        }
        i12.x = asuint(mad((-gScene.sun.sstLightingConstants.constants.inchesPerTexel), 2.0, asfloat(i12.z)));
        i12.x = asfloat(i15.x) < asfloat(i12.x) ? 0xffffffffu : 0u;
        i7.w = asuint(i12.x ? 0 : 1.0);
      }
      if (i10.w == 0) {
        i10.w = asuint(float(gScene.sun.splitArrayOffset));
        i9.w = asuint(asfloat(i9.w) + asfloat(i10.w));
        i9.w = uint(asfloat(i9.w));
        i13.z = asuint(float(i9.w));
        i7.w = asuint(gSunShadowmapArray.SampleCmpLevelZero(gCmpBilinearClampSampler, asfloat(i13.xyz), asfloat(i6.w)));
      }
    } else {
      i7.w = asuint(1.0);
    }
  }
  i6.w = 0 < asfloat(i6.y) ? 0xffffffffu : 0u;
  if (i6.w != 0) {
    i6.w = 0 < asfloat(i7.w) ? 0xffffffffu : 0u;
    if (i6.w != 0) {
      i6.w = asuint(r5.w * gScene.sun.specScale);
      i6.w = asuint(asfloat(i6.y) * asfloat(i6.w));
      if (gScene.sun.sunCookieIndex != 0) {
        i12.xyz = asuint(in_OFFPOSITION0.xyz + gScene.wldCameraPosition.xyz);
        i12.w = asuint(1.0);
        i9.w = asuint(dot(gScene.sun.sunCookieTransform[0].xyzw, asfloat(i12.xyzw)));
        i10.w = asuint(dot(gScene.sun.sunCookieTransform[1].xyzw, asfloat(i12.xyzw)));
        i12.x = asuint(frac(asfloat(i9.w)));
        i12.y = asuint(frac(asfloat(i10.w)));
        i9.w = asuint((-1) + asint(gScene.sun.sunCookieIndex));
        i12.z = asuint(float(i9.w));
        i12.xyz = asuint(gCookieArray.SampleLevel(gBilinearClampSampler, asfloat(i12.xyz), 0).xyz);
        i12.xyz = asuint(asfloat(i12.xyz) + (float3(-1.0, -1.0, -1.0)));
        i12.xyz = asuint(mad((float3(gScene.sun.sunCookieIntensity, gScene.sun.sunCookieIntensity, gScene.sun.sunCookieIntensity)), asfloat(i12.xyz), (float3(1.0, 1.0, 1.0))));
        i12.xyz = asuint(asfloat(i12.xyz) * gScene.sun.color.xyz);
      } else {
        i12.xyz = asuint(gScene.sun.color.xyz);
      }
      i9.w = asuint(mad((-asfloat(i6.x)), 0.5, 1.0));
      i9.w = asuint(mad((-asfloat(i6.y)), asfloat(i9.w), 1.0));
      i9.w = asuint(asfloat(i9.w) * asfloat(i9.w));
      i9.w = asuint(mad((-asfloat(i9.w)), 0.62, 0.62));
      i9.w = asuint((-asfloat(i6.y)) + asfloat(i9.w));
      i9.w = asuint(mad(r6.z, asfloat(i9.w), asfloat(i6.y)));
      i9.w = asuint(asfloat(i7.w) * asfloat(i9.w));
      i4.w = 0 < asfloat(i4.w) ? 0xffffffffu : 0u;
      i13.xyz = asuint(mad(asfloat(i9.www), asfloat(i12.xyz), asfloat(i8.xyz)));
      i14.xyz = asuint(asfloat(i5.xyz) + gScene.sun.wldDir.xyz);
      i9.w = asuint(dot(asfloat(i14.xyz), asfloat(i14.xyz)));
      i9.w = asuint(rsqrt(asfloat(i9.w)));
      i14.xyz = asuint(asfloat(i9.www) * asfloat(i14.xyz));
      i9.w = asuint(dot(asfloat(i14.xyz), asfloat(i5.xyz)));
      i10.w = asuint(dot(asfloat(i2.xyz), asfloat(i14.xyz)));
      i12.w = asuint(mad(abs(asfloat(i10.w)), r5.w, (-abs(asfloat(i10.w)))));
      i10.w = asuint(mad(abs(asfloat(i10.w)), asfloat(i12.w), 1.0));
      i6.y = asuint(mad(asfloat(i6.y), asfloat(i1.x), asfloat(i2.w)));
      i10.w = asuint(asfloat(i10.w) * asfloat(i10.w));
      i6.y = asuint(asfloat(i6.y) * asfloat(i10.w));
      i6.y = asuint(rcp(asfloat(i6.y)));
      i6.y = asuint(asfloat(i6.w) * asfloat(i6.y));
      i6.y = asuint(asfloat(i6.y) * asfloat(i7.w));
      i6.y = asuint(asfloat(i6.y) * 0.25);
      i14.xyz = asuint(mad(asfloat(i6.yyy), asfloat(i12.xyz), asfloat(i10.xyz)));
      i6.w = asuint(saturate((-asfloat(i9.w)) + 1.0));
      i7.w = asuint(asfloat(i6.w) * asfloat(i6.w));
      i7.w = asuint(asfloat(i7.w) * asfloat(i7.w));
      i6.w = asuint(asfloat(i6.w) * asfloat(i7.w));
      i6.y = asuint(asfloat(i6.w) * asfloat(i6.y));
      i12.xyz = asuint(mad(asfloat(i6.yyy), asfloat(i12.yzx), asfloat(i11.xyz)));
      i13.w = i12.z;
      i8.w = i11.z;
      i8.xyzw = i4.wwww ? i13.xyzw : i8.xyzw;
      i12.zw = i14.xy;
      i11.zw = i10.xy;
      i12.xyzw = i4.wwww ? i12.xyzw : i11.xyzw;
      i10.z = i4.w ? i14.z : i10.z;
      i11.z = i8.w;
      i11.xy = i12.xy;
      i10.xy = i12.zw;
    }
  }
  i4.w = asuint(mad((-asfloat(i6.x)), 0.5, 1.0));
  i12.xy = asuint(float2(0, 0));
  i13.w = asuint(0);
  i14.xyz = asuint(in_OFFPOSITION0.xyz);
  i14.w = asuint(1.0);
  i15.z = asuint(1.0);
  i16.w = asuint(1.0);
  i6.xyw = i8.xyz;
  i17.xyz = i11.zxy;
  i18.xyz = i10.xyz;
  i7.w = asuint(0);
  while (true) {
    i8.w = i7.w >= gScene.numLights ? 0xffffffffu : 0u;
    if (i8.w != 0) break;
    i12.z = i7.w >> 5u;
    i13.xyz = asuint(asint(i9.xyz) + asint(i12.xyz));
    i8.w = gLightCullResults.Load(asint(i13.xyzw));
    i13.xyz = i6.xyw;
    i19.xyz = i17.xyz;
    i20.xyz = i18.xyz;
    i9.w = i8.w;
    while (true) {
      if (i9.w == 0) break;
      i10.w = firstbitlow(i9.w);
      i11.w = asuint(1 << asint(i10.w));
      i12.z = i9.w & i11.w;
      if (i12.z != 0) {
        i9.w = i9.w ^ i11.w;
        i10.w = asuint(asint(i7.w) + asint(i10.w));
        i21.xyzw = gCullConstants[i10.w].data[0].xyzw;
        i22.xy = gCullConstants[i10.w].data[1].xy;
        i21.xyz = asuint(asfloat(i21.xyz) + (-in_OFFPOSITION0.xyz));
        i22.z = i21.w;
        i21.xyz = abs(asfloat(i21.xyz)) < asfloat(i22.zxy) ? 0xffffffffu : 0u;
        i11.w = i21.y & i21.x;
        i11.w = i21.z & i11.w;
        if (i11.w != 0) {
          i21.xyzw = gLights[i10.w].data[0].wxyz;
          i22.xyzw = gLights[i10.w].data[1].zxyw;
          i23.xyzw = gLights[i10.w].data[2].xyzw;
          i11.w = gLights[i10.w].data[3].x;
          i24.xyzw = uint4(gLights[i10.w].data[4].y, gLights[i10.w].data[3].z, gLights[i10.w].data[3].w, gLights[i10.w].data[4].x);
          i25.xyzw = uint4(gLights[i10.w].data[4].z, gLights[i10.w].data[4].w, gLights[i10.w].data[5].x, gLights[i10.w].data[5].y);
          i26.xyzw = uint4(gLights[i10.w].data[6].y, gLights[i10.w].data[5].z, gLights[i10.w].data[5].w, gLights[i10.w].data[6].x);
          i12.z = dxbc_ubfe(3u, 16u, i22.w);
          switch (asint(i12.z)) {
            case 4:
            i12.z = 0 < asfloat(i26.x) ? 0xffffffffu : 0u;
            i27.xyz = asuint(mad((-asfloat(i26.yzw)), (float3(0.5, 0.5, 0.5)), asfloat(i21.yzw)));
            i28.xyz = asuint(asfloat(i27.xyz) + (-in_OFFPOSITION0.xyz));
            i12.w = asuint(dot(asfloat(i26.yzw), asfloat(i28.xyz)));
            i15.w = asuint(saturate((-asfloat(i12.w)) / asfloat(i26.x)));
            i29.xyz = asuint(mad(asfloat(i15.www), asfloat(i26.yzw), asfloat(i27.xyz)));
            i29.xyz = i12.zzz ? i29.xyz : i21.yzw;
            i29.xyz = asuint(asfloat(i29.xyz) + (-in_OFFPOSITION0.xyz));
            i17.w = asuint(dot(asfloat(i29.xyz), asfloat(i29.xyz)));
            i18.w = asuint(rsqrt(asfloat(i17.w)));
            i29.xyz = asuint(asfloat(i18.www) * asfloat(i29.xyz));
            i18.w = asuint(dot(asfloat(i2.xyz), asfloat(i29.xyz)));
            i19.w = asuint(saturate(asfloat(i18.w)));
            i20.w = 0 < asfloat(i19.w) ? 0xffffffffu : 0u;
            if (i20.w != 0) {
              i20.w = asuint(sqrt(asfloat(i17.w)));
              i27.w = asuint(asfloat(i11.w) * asfloat(i11.w));
              i17.w = asuint(asfloat(i27.w) / asfloat(i17.w));
              i17.w = asuint(min(asfloat(i17.w), 1.0));
              i29.xy = asuint(saturate(mad(asfloat(i20.ww), asfloat(i23.xz), asfloat(i23.yw))));
              i29.zw = asuint(asfloat(i29.xy) * asfloat(i29.xy));
              i29.xy = asuint(mad(asfloat(i29.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
              i29.xy = asuint(asfloat(i29.xy) * asfloat(i29.zw));
              i17.w = asuint(asfloat(i17.w) * asfloat(i29.x));
              i17.w = asuint(asfloat(i29.y) * asfloat(i17.w));
              i20.w = 0 < asfloat(i17.w) ? 0xffffffffu : 0u;
              if (i20.w != 0) {
                i20.w = dxbc_ubfe(3u, 19u, i22.w);
                i20.w = asint(i20.w) != 1 ? 0xffffffffu : 0u;
                if (i20.w != 0) {
                  i20.w = asuint(mad(abs(asfloat(i18.w)), (-0.2), 0.4));
                  i29.xyz = asuint(mad(asfloat(i2.xyz), asfloat(i20.www), in_OFFPOSITION0.xyz));
                  i24.yz = i25.xy;
                  i29.xyz = asuint((-asfloat(i24.xyz)) + asfloat(i29.xyz));
                  i20.w = asuint(max(abs(asfloat(i29.z)), abs(asfloat(i29.y))));
                  i20.w = asuint(max(asfloat(i20.w), abs(asfloat(i29.x))));
                  i20.w = asuint(asfloat(i25.z) / asfloat(i20.w));
                  i20.w = asuint(asfloat(i25.w) + asfloat(i20.w));
                  i27.w = asuint(dot(asfloat(i29.xyz), asfloat(i29.xyz)));
                  i27.w = asuint(rsqrt(asfloat(i27.w)));
                  i29.xyz = asuint(asfloat(i27.www) * asfloat(i29.xyz));
                  i20.w = asuint(max(asfloat(i20.w), 6.1035156e-05));
                  i27.w = i22.w & 65535u;
                  i29.w = asuint(float(i27.w));
                  i20.w = asuint(gOmniShadowmapArray.SampleCmpLevelZero(gCmpBilinearClampSampler, asfloat(i29.xyzw), asfloat(i20.w)));
                } else {
                  i20.w = asuint(1.0);
                }
                i17.w = asuint(asfloat(i17.w) * asfloat(i20.w));
                i20.w = 0 < asfloat(i17.w) ? 0xffffffffu : 0u;
                if (i20.w != 0) {
                  i20.w = asuint(r5.w * asfloat(i22.x));
                  i20.w = asuint(asfloat(i20.w) * 0.25);
                  i27.w = asuint(dot(asfloat(i26.yzw), r7.xyz));
                  i28.x = asuint(dot(r7.xyz, asfloat(i28.xyz)));
                  i28.y = asuint(mad((-asfloat(i27.w)), asfloat(i27.w), asfloat(i26.x)));
                  i12.w = asuint(mad(asfloat(i27.w), asfloat(i28.x), (-asfloat(i12.w))));
                  i12.w = asuint(saturate(asfloat(i12.w) / asfloat(i28.y)));
                  i27.w = asuint(asfloat(i28.y) / asfloat(i26.x));
                  i27.w = asuint(asfloat(i27.w) * 10.0);
                  i27.w = asuint(min(asfloat(i27.w), 1.0));
                  i12.w = asuint((-asfloat(i15.w)) + asfloat(i12.w));
                  i12.w = asuint(mad(asfloat(i27.w), asfloat(i12.w), asfloat(i15.w)));
                  i27.xyz = asuint(mad(asfloat(i12.www), asfloat(i26.yzw), asfloat(i27.xyz)));
                  i27.xyz = i12.zzz ? i27.xyz : i21.yzw;
                  i27.xyz = asuint(asfloat(i27.xyz) + (-in_OFFPOSITION0.xyz));
                  i12.z = asuint(dot(asfloat(i27.xyz), asfloat(i27.xyz)));
                  i12.z = asuint(rsqrt(asfloat(i12.z)));
                  i28.xyz = asuint(asfloat(i12.zzz) * asfloat(i27.xyz));
                  i12.w = asuint(mad((-asfloat(i19.w)), asfloat(i4.w), 1.0));
                  i12.w = asuint(asfloat(i12.w) * asfloat(i12.w));
                  i12.w = asuint(mad((-asfloat(i12.w)), 0.62, 0.62));
                  i12.w = asuint((-asfloat(i19.w)) + asfloat(i12.w));
                  i12.w = asuint(mad(r6.z, asfloat(i12.w), asfloat(i19.w)));
                  i12.w = asuint(asfloat(i17.w) * asfloat(i12.w));
                  i22.x = i21.x;
                  i15.w = 0 < asfloat(i18.w) ? 0xffffffffu : 0u;
                  i29.xyz = asuint(mad(asfloat(i12.www), asfloat(i22.xyz), asfloat(i13.xyz)));
                  i12.w = asuint(saturate(dot(asfloat(i2.xyz), asfloat(i28.xyz))));
                  i27.xyz = asuint(mad(asfloat(i27.xyz), asfloat(i12.zzz), asfloat(i5.xyz)));
                  i12.z = asuint(dot(asfloat(i27.xyz), asfloat(i27.xyz)));
                  i12.z = asuint(rsqrt(asfloat(i12.z)));
                  i27.xyz = asuint(asfloat(i12.zzz) * asfloat(i27.xyz));
                  i12.z = asuint(dot(asfloat(i27.xyz), asfloat(i5.xyz)));
                  i18.w = asuint(dot(asfloat(i2.xyz), asfloat(i27.xyz)));
                  i19.w = asuint(mad(abs(asfloat(i18.w)), r5.w, (-abs(asfloat(i18.w)))));
                  i18.w = asuint(mad(abs(asfloat(i18.w)), asfloat(i19.w), 1.0));
                  i19.w = asuint(mad(asfloat(i12.w), asfloat(i1.x), asfloat(i2.w)));
                  i18.w = asuint(asfloat(i18.w) * asfloat(i18.w));
                  i18.w = asuint(asfloat(i19.w) * asfloat(i18.w));
                  i18.w = asuint(rcp(asfloat(i18.w)));
                  i12.w = asuint(asfloat(i20.w) * asfloat(i12.w));
                  i12.w = asuint(asfloat(i12.w) * asfloat(i18.w));
                  i12.w = asuint(asfloat(i17.w) * asfloat(i12.w));
                  i27.xyz = asuint(mad(asfloat(i12.www), asfloat(i22.xyz), asfloat(i20.xyz)));
                  i12.z = asuint(saturate((-asfloat(i12.z)) + 1.0));
                  i17.w = asuint(asfloat(i12.z) * asfloat(i12.z));
                  i17.w = asuint(asfloat(i17.w) * asfloat(i17.w));
                  i12.z = asuint(asfloat(i12.z) * asfloat(i17.w));
                  i12.z = asuint(asfloat(i12.z) * asfloat(i12.w));
                  i28.xyz = asuint(mad(asfloat(i12.zzz), asfloat(i22.xyz), asfloat(i19.xyz)));
                  i13.xyz = i15.www ? i29.xyz : i13.xyz;
                  i19.xyz = i15.www ? i28.xyz : i19.xyz;
                  i20.xyz = i15.www ? i27.xyz : i20.xyz;
                }
              }
            }
            break;
            case 2:
            i27.xyz = asuint(asfloat(i24.yzw) + (-in_OFFPOSITION0.xyz));
            i12.z = asuint(dot(asfloat(i27.xyz), asfloat(i27.xyz)));
            i12.z = asuint(rsqrt(asfloat(i12.z)));
            i28.xyz = asuint(asfloat(i12.zzz) * asfloat(i27.xyz));
            i12.w = asuint(dot(asfloat(i2.xyz), asfloat(i28.xyz)));
            i15.w = asuint(saturate(asfloat(i12.w)));
            i17.w = 0 < asfloat(i15.w) ? 0xffffffffu : 0u;
            if (i17.w != 0) {
              i28.xyzw = uint4(gLights[i10.w].data[7].y, gLights[i10.w].data[6].z, gLights[i10.w].data[6].w, gLights[i10.w].data[7].x);
              i29.xyzw = uint4(gLights[i10.w].data[8].y, gLights[i10.w].data[7].z, gLights[i10.w].data[7].w, gLights[i10.w].data[8].x);
              i30.xyzw = uint4(gLights[i10.w].data[8].z, gLights[i10.w].data[8].w, gLights[i10.w].data[9].x, gLights[i10.w].data[9].y);
              i31.x = i28.x;
              i31.yzw = i29.yzw;
              i17.w = asuint(dot(asfloat(i31.xyzw), asfloat(i14.xyzw)));
              i18.w = asfloat(i17.w) < 1.0 ? 0xffffffffu : 0u;
              if (i18.w != 0) {
                i32.xyz = asuint(float3(1.0, 1.0, 1.0));
                i18.w = asuint(0);
              } else {
                i33.xyzw = uint4(gLights[i10.w].data[10].z, gLights[i10.w].data[10].w, gLights[i10.w].data[11].x, gLights[i10.w].data[11].y);
                i34.xyz = asuint(asfloat(i21.yzw) + (-in_OFFPOSITION0.xyz));
                i11.w = asuint(asfloat(i11.w) * asfloat(i11.w));
                i19.w = asuint(dot(asfloat(i34.xyz), asfloat(i34.xyz)));
                i11.w = asuint(asfloat(i11.w) / asfloat(i19.w));
                i11.w = asuint(min(asfloat(i11.w), 1.0));
                i23.xy = asuint(saturate(mad(asfloat(i17.ww), asfloat(i23.xz), asfloat(i23.yw))));
                i23.zw = asuint(asfloat(i23.xy) * asfloat(i23.xy));
                i23.xy = asuint(mad(asfloat(i23.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
                i23.xy = asuint(asfloat(i23.xy) * asfloat(i23.zw));
                i11.w = asuint(asfloat(i11.w) * asfloat(i23.x));
                i11.w = asuint(asfloat(i23.y) * asfloat(i11.w));
                i24.yzw = i25.xyz;
                i23.x = asuint(dot(asfloat(i24.xyzw), asfloat(i14.xyzw)));
                i34.x = i25.w;
                i34.yzw = i26.yzw;
                i23.y = asuint(dot(asfloat(i34.xyzw), asfloat(i14.xyzw)));
                i15.xy = asuint(asfloat(i23.xy) / asfloat(i17.ww));
                i17.w = asfloat(i30.w) < 0.00048828125 ? 0xffffffffu : 0u;
                if (i17.w != 0) {
                  i23.xy = asuint(saturate(mad(abs(asfloat(i15.xy)), asfloat(i33.xy), asfloat(i33.zw))));
                  i23.zw = asuint(asfloat(i23.xy) * asfloat(i23.xy));
                  i23.xy = asuint(mad(asfloat(i23.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
                  i23.xy = asuint(asfloat(i23.xy) * asfloat(i23.zw));
                  i17.w = asuint(asfloat(i23.y) * asfloat(i23.x));
                } else {
                  i23.xyzw = uint4(gLights[i10.w].data[9].z, gLights[i10.w].data[9].w, gLights[i10.w].data[10].x, gLights[i10.w].data[10].y);
                  i23.xyzw = asuint(saturate(abs(asfloat(i15.yyxx)) * asfloat(i23.xyzw)));
                  i23.xyzw = asuint(log2(asfloat(i23.xyzw)));
                  i23.xyzw = asuint(asfloat(i23.xyzw) * asfloat(i33.zzzz));
                  i23.xyzw = asuint(exp2(asfloat(i23.xyzw)));
                  i23.xy = asuint(asfloat(i23.zw) + asfloat(i23.xy));
                  i23.xy = asuint(log2(asfloat(i23.xy)));
                  i23.xy = asuint(asfloat(i23.xy) * asfloat(i33.ww));
                  i23.xy = asuint(exp2(asfloat(i23.xy)));
                  i19.w = asuint(asfloat(i23.x) * asfloat(i33.x));
                  i20.w = asuint(mad(asfloat(i33.y), asfloat(i23.y), (-1.0)));
                  i19.w = asuint(mad(asfloat(i33.y), asfloat(i23.y), (-asfloat(i19.w))));
                  i19.w = asuint(saturate(asfloat(i20.w) / asfloat(i19.w)));
                  i20.w = asuint(asfloat(i19.w) * asfloat(i19.w));
                  i19.w = asuint(mad(asfloat(i19.w), (-2.0), 3.0));
                  i17.w = asuint(asfloat(i19.w) * asfloat(i20.w));
                }
                i18.w = asuint(asfloat(i11.w) * asfloat(i17.w));
                i11.w = i22.w >> 24u;
                if (i11.w != 0) {
                  i23.xyzw = uint4(gLights[i10.w].data[11].z, gLights[i10.w].data[11].w, gLights[i10.w].data[12].x, gLights[i10.w].data[12].y);
                  i33.xy = gLights[i10.w].data[12].zw;
                  i10.w = asuint(dot(asfloat(i23.xyz), asfloat(i15.xyz)));
                  i33.z = i23.w;
                  i15.x = asuint(dot(asfloat(i33.zxy), asfloat(i15.xyz)));
                  i23.x = asuint(frac(asfloat(i10.w)));
                  i23.y = asuint(frac(asfloat(i15.x)));
                  i10.w = asuint(asint(i11.w) + (-1));
                  i23.z = asuint(float(i10.w));
                  i32.xyz = asuint(gCookieArray.SampleLevel(gBilinearClampSampler, asfloat(i23.xyz), 0).xyz);
                } else {
                  i32.xyz = asuint(float3(1.0, 1.0, 1.0));
                }
              }
              i21.yz = i22.yz;
              i21.xyz = asuint(asfloat(i32.xyz) * asfloat(i21.xyz));
              i10.w = 0 < asfloat(i18.w) ? 0xffffffffu : 0u;
              if (i10.w != 0) {
                i10.w = dxbc_ubfe(3u, 19u, i22.w);
                i10.w = asint(i10.w) != 1 ? 0xffffffffu : 0u;
                if (i10.w != 0) {
                  i10.w = asuint(mad(abs(asfloat(i12.w)), (-0.2), 0.4));
                  i16.xyz = asuint(mad(asfloat(i2.xyz), asfloat(i10.www), in_OFFPOSITION0.xyz));
                  i28.x = i26.x;
                  i10.w = asuint(dot(asfloat(i28.xyzw), asfloat(i16.xyzw)));
                  i11.w = asuint(dot(asfloat(i31.xyzw), asfloat(i16.xyzw)));
                  i15.x = asfloat(i11.w) >= asfloat(i10.w) ? 0xffffffffu : 0u;
                  if (i15.x != 0) {
                    i24.yzw = i25.xyz;
                    i15.x = asuint(dot(asfloat(i24.xyzw), asfloat(i16.xyzw)));
                    i26.x = i25.w;
                    i15.y = asuint(dot(asfloat(i26.xyzw), asfloat(i16.xyzw)));
                    i15.xy = asuint(asfloat(i15.xy) / asfloat(i11.ww));
                    i15.xy = asuint(saturate(mad(asfloat(i15.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5)))));
                    i29.y = i30.y;
                    i16.xy = asuint(mad(asfloat(i15.xy), asfloat(i29.xy), asfloat(i30.xz)));
                    i10.w = asuint(asfloat(i10.w) / asfloat(i11.w));
                    i10.w = asuint(max(asfloat(i10.w), 6.1035156e-05));
                    i11.w = i22.w & 65535u;
                    i16.z = asuint(float(i11.w));
                    i10.w = asuint(gDirSpotShadowmapArray.SampleCmpLevelZero(gCmpBilinearClampSampler, asfloat(i16.xyz), asfloat(i10.w)));
                  } else {
                    i10.w = asuint(1.0);
                  }
                } else {
                  i10.w = asuint(1.0);
                }
                i10.w = asuint(asfloat(i10.w) * asfloat(i18.w));
                i11.w = 0 < asfloat(i10.w) ? 0xffffffffu : 0u;
                if (i11.w != 0) {
                  i11.w = asuint(r5.w * asfloat(i22.x));
                  i11.w = asuint(asfloat(i15.w) * asfloat(i11.w));
                  i15.x = asuint(mad((-asfloat(i15.w)), asfloat(i4.w), 1.0));
                  i15.x = asuint(asfloat(i15.x) * asfloat(i15.x));
                  i15.x = asuint(mad((-asfloat(i15.x)), 0.62, 0.62));
                  i15.x = asuint((-asfloat(i15.w)) + asfloat(i15.x));
                  i15.x = asuint(mad(r6.z, asfloat(i15.x), asfloat(i15.w)));
                  i15.x = asuint(asfloat(i10.w) * asfloat(i15.x));
                  i12.w = 0 < asfloat(i12.w) ? 0xffffffffu : 0u;
                  i16.xyz = asuint(mad(asfloat(i15.xxx), asfloat(i21.xyz), asfloat(i13.xyz)));
                  i22.xyz = asuint(mad(asfloat(i27.xyz), asfloat(i12.zzz), asfloat(i5.xyz)));
                  i12.z = asuint(dot(asfloat(i22.xyz), asfloat(i22.xyz)));
                  i12.z = asuint(rsqrt(asfloat(i12.z)));
                  i22.xyz = asuint(asfloat(i12.zzz) * asfloat(i22.xyz));
                  i12.z = asuint(dot(asfloat(i22.xyz), asfloat(i5.xyz)));
                  i15.x = asuint(dot(asfloat(i2.xyz), asfloat(i22.xyz)));
                  i15.y = asuint(mad(abs(asfloat(i15.x)), r5.w, (-abs(asfloat(i15.x)))));
                  i15.x = asuint(mad(abs(asfloat(i15.x)), asfloat(i15.y), 1.0));
                  i15.y = asuint(mad(asfloat(i15.w), asfloat(i1.x), asfloat(i2.w)));
                  i15.x = asuint(asfloat(i15.x) * asfloat(i15.x));
                  i15.x = asuint(asfloat(i15.y) * asfloat(i15.x));
                  i15.x = asuint(rcp(asfloat(i15.x)));
                  i11.w = asuint(asfloat(i11.w) * asfloat(i15.x));
                  i10.w = asuint(asfloat(i10.w) * asfloat(i11.w));
                  i10.w = asuint(asfloat(i10.w) * 0.25);
                  i15.xyw = asuint(mad(asfloat(i10.www), asfloat(i21.xyz), asfloat(i20.xyz)));
                  i11.w = asuint(saturate((-asfloat(i12.z)) + 1.0));
                  i12.z = asuint(asfloat(i11.w) * asfloat(i11.w));
                  i12.z = asuint(asfloat(i12.z) * asfloat(i12.z));
                  i11.w = asuint(asfloat(i11.w) * asfloat(i12.z));
                  i10.w = asuint(asfloat(i10.w) * asfloat(i11.w));
                  i21.xyz = asuint(mad(asfloat(i10.www), asfloat(i21.xyz), asfloat(i19.xyz)));
                  i13.xyz = i12.www ? i16.xyz : i13.xyz;
                  i19.xyz = i12.www ? i21.xyz : i19.xyz;
                  i20.xyz = i12.www ? i15.xyw : i20.xyz;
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
    i6.xyw = i13.xyz;
    i17.xyz = i19.xyz;
    i18.xyz = i20.xyz;
    i7.w = asuint(asint(i7.w) + 32);
  }
  i2.xyz = asuint((-asfloat(i1.yzw)) + (float3(1.0, 1.0, 1.0)));
  i2.xyz = asuint(asfloat(i2.xyz) * asfloat(i17.xyz));
  i1.xyz = asuint(mad(asfloat(i18.xyz), asfloat(i1.yzw), asfloat(i2.xyz)));
  i0.xyz = asuint(mad(asfloat(i6.xyw), asfloat(i0.xyz), asfloat(i1.xyz)));
  i1.x = asuint(dot(asfloat(i0.xyz), float3(0.299, 0.587, 0.114)));
  i1.x = asuint(max(asfloat(i1.x), 0.0001));
  i1.w = asuint(max(asfloat(i1.x), gScene.exposureClamped));
  i1.xyz = asuint(asfloat(i1.www) * asfloat(i3.xyz));
  i3.w = asuint(1.0);
  i1.xyzw = (uint4((relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u))) ? i1.xyzw : i3.xyzw;
  i0.xyz = asuint(asfloat(i0.xyz) + asfloat(i1.xyz));
  i1.w = asuint(asfloat(i1.w) * hdrScale);
  i1.w = asuint(max(asfloat(i1.w), 1.0));
  i1.xyz = asuint(asfloat(i1.xyz) / asfloat(i1.www));
  i1.x = asuint(saturate(dot(asfloat(i1.xyz), float3(0.299, 0.587, 0.114))));
  i1.w = asuint(mad(asfloat(i0.w), in_COLOR1.x, asfloat(i1.x)));
  i0.w = 0 < gScene.fog.atmosphereExtinctionIntensity ? 0xffffffffu : 0u;
  if (i0.w != 0) {
    i0.w = asuint(dot(in_OFFPOSITION0.xyz, in_OFFPOSITION0.xyz));
    i2.x = asuint(rsqrt(asfloat(i0.w)));
    i2.xyz = asuint(asfloat(i2.xxx) * in_OFFPOSITION0.xyz);
    i0.w = asuint(sqrt(asfloat(i0.w)));
    i2.w = 0 < gScene.fog.blendAmount ? 0xffffffffu : 0u;
    if (i2.w != 0) {
      i3.xy = asuint(mad(asfloat(i0.ww), gScene.fog.atmospherefogdistancedensityscale.xy, gScene.fog.atmospherefogdistanceoffset.xy));
      i3.xy = asuint(asfloat(i3.xy) * gScene.fog.atmospherefogdensityatcamera.xy);
      i2.w = 0.01 < abs(in_OFFPOSITION0.z) ? 0xffffffffu : 0u;
      i3.zw = asuint(in_OFFPOSITION0.zz * gScene.fog.atmospherefogheightdensityscale.xy);
      i5.xy = asuint(asfloat(i3.zw) * (float2(-1.442695, -1.442695)));
      i5.xy = asuint(exp2(asfloat(i5.xy)));
      i5.xy = asuint((-asfloat(i5.xy)) + (float2(1.0, 1.0)));
      i3.zw = asuint(asfloat(i5.xy) / asfloat(i3.zw));
      i3.zw = asuint(asfloat(i3.zw) * asfloat(i3.xy));
      i3.xy = i2.ww ? i3.zw : i3.xy;
      i3.xzw = asuint(asfloat(i3.xxx) * gScene.fog.atmosphereTotalDensity.xyz);
      i3.xzw = asuint(exp2(asfloat(i3.xzw)));
      i5.xyz = asuint(asfloat(i3.yyy) * gScene.fog.atmosphereTotalDensity.xyz);
      i5.xyz = asuint(exp2(asfloat(i5.xyz)));
      i5.xyz = asuint((-asfloat(i3.xzw)) + asfloat(i5.xyz));
      i3.xyz = asuint(mad((float3(gScene.fog.blendAmount, gScene.fog.blendAmount, gScene.fog.blendAmount)), asfloat(i5.xyz), asfloat(i3.xzw)));
    } else {
      i2.w = asuint(mad(asfloat(i0.w), gScene.fog.atmospherefogdistancedensityscale.x, gScene.fog.atmospherefogdistanceoffset.x));
      i2.w = asuint(asfloat(i2.w) * gScene.fog.atmospherefogdensityatcamera.x);
      i3.w = 0.01 < abs(in_OFFPOSITION0.z) ? 0xffffffffu : 0u;
      i4.w = asuint(in_OFFPOSITION0.z * gScene.fog.atmospherefogheightdensityscale.x);
      i5.x = asuint(asfloat(i4.w) * (-1.442695));
      i5.x = asuint(exp2(asfloat(i5.x)));
      i5.x = asuint((-asfloat(i5.x)) + 1.0);
      i4.w = asuint(asfloat(i5.x) / asfloat(i4.w));
      i4.w = asuint(asfloat(i2.w) * asfloat(i4.w));
      i2.w = i3.w ? i4.w : i2.w;
      i5.xyz = asuint(asfloat(i2.www) * gScene.fog.atmosphereTotalDensity.xyz);
      i3.xyz = asuint(exp2(asfloat(i5.xyz)));
    }
    i3.xyz = asuint(mad(asfloat(i3.xyz), (float3(gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity)), (float3(1.0, 1.0, 1.0))));
    i3.xyz = asuint(saturate(asfloat(i3.xyz) + (-(float3(gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity, gScene.fog.atmosphereExtinctionIntensity)))));
    i2.x = asuint(dot(gScene.fog.wldSunFogDir.xyz, -asfloat(i2.xyz)));
    i2.y = asuint(mad((-gScene.fog.atmosphereMieSchlickK), gScene.fog.atmosphereMieSchlickK, 1.0));
    i2.z = asuint(mad(gScene.fog.atmosphereMieSchlickK, (-asfloat(i2.x)), 1.0));
    i2.z = asuint(asfloat(i2.z) * asfloat(i2.z));
    i2.z = asuint(asfloat(i2.z) * 12.566371);
    i2.y = asuint(asfloat(i2.y) / asfloat(i2.z));
    i0.w = asuint(asfloat(i0.w) + (-gScene.fog.atmospherehazebasedist));
    i0.w = asuint(saturate(asfloat(i0.w) * gScene.fog.atmospherehazefadedist));
    i0.w = asuint(asfloat(i0.w) * asfloat(i2.y));
    i2.x = asuint(saturate(asfloat(i2.x)));
    i2.x = asuint(mad(asfloat(i2.x), asfloat(i2.x), 1.0));
    i2.x = asuint(mad(asfloat(i2.x), 0.059683103, (-1.0)));
    i2.x = asuint(mad(gScene.fog.atmospheresunstrength, asfloat(i2.x), 1.0));
    i2.yzw = asuint(asfloat(i0.www) * gScene.fog.atmosphereMieDensity.xyz);
    i2.xyz = asuint(mad(asfloat(i2.xxx), gScene.fog.atmosphereRayleighDensity.xyz, asfloat(i2.yzw)));
    i2.xyz = asuint(asfloat(i2.xyz) * (float3(gScene.fog.atmosphereInScatterIntensity, gScene.fog.atmosphereInScatterIntensity, gScene.fog.atmosphereInScatterIntensity)));
    i5.xyz = asuint((-asfloat(i3.xyz)) + (float3(1.0, 1.0, 1.0)));
    i2.xyz = asuint(asfloat(i2.xyz) * asfloat(i5.xyz));
    i2.xyz = asuint(mad(asfloat(i0.xyz), asfloat(i3.xyz), asfloat(i2.xyz)));
  } else {
    i0.w = asuint(in_OFFPOSITION0.z * gScene.fog.heightFalloff);
    i2.w = asuint(mad(gScene.fog.heightFalloff, in_OFFPOSITION0.z, gScene.fog.K0));
    i3.x = abs(asfloat(i0.w)) < 0.0001 ? 0xffffffffu : 0u;
    i3.y = asuint(asfloat(i2.w) * 1.442695);
    i3.y = asuint(exp2(asfloat(i3.y)));
    i3.z = asuint(saturate(gScene.fog.K0b));
    i3.w = asfloat(i2.w) < 0 ? 0xffffffffu : 0u;
    i2.w = asuint(asfloat(i2.w) + 1.0);
    i2.w = i3.w ? i3.y : i2.w;
    i2.w = asuint(asfloat(i2.w) + (-gScene.fog.K0b));
    i0.w = i3.x ? asuint(1.0) : i0.w;
    i0.w = asuint(asfloat(i2.w) / asfloat(i0.w));
    i0.w = i3.x ? i3.z : i0.w;
    i0.w = asuint(asfloat(i0.w) * gScene.fog.expMul);
    i2.w = asuint(dot(in_OFFPOSITION0.xyz, in_OFFPOSITION0.xyz));
    i3.x = asuint(sqrt(asfloat(i2.w)));
    i0.w = asuint(mad(asfloat(i0.w), asfloat(i3.x), gScene.fog.expAdd));
    i0.w = asuint(exp2(asfloat(i0.w)));
    i0.w = asuint(min(asfloat(i0.w), 1.0));
    i0.w = asuint((-asfloat(i0.w)) + 1.0);
    i2.w = asuint(rsqrt(asfloat(i2.w)));
    i3.xyz = asuint(asfloat(i2.www) * in_OFFPOSITION0.xyz);
    i2.w = asuint(dot(gScene.fog.wldSunFogDir.xyz, asfloat(i3.xyz)));
    i2.w = asuint(saturate(mad(gScene.fog.sunFogAngles.y, asfloat(i2.w), gScene.fog.sunFogAngles.x)));
    i3.xyzw = asuint(gScene.fog.fogColor.xyzw + (-gScene.fog.sunFogColor.xyzw));
    i3.xyzw = asuint(mad(asfloat(i2.wwww), asfloat(i3.xyzw), gScene.fog.sunFogColor.xyzw));
    i0.w = asuint(asfloat(i0.w) * asfloat(i3.w));
    i3.xyz = asuint((-asfloat(i0.xyz)) + asfloat(i3.xyz));
    i2.xyz = asuint(mad(asfloat(i0.www), asfloat(i3.xyz), asfloat(i0.xyz)));
  }
  i0.xyz = asuint(asfloat(i2.xyz) * (float3(gScene.invExposure, gScene.invExposure, gScene.invExposure)));
  i2.xyz = i2.xyz & (uint3(0x7f800000u, 0x7f800000u, 0x7f800000u));
  i2.xyz = asint(i2.xyz) != (int3(2139095040, 2139095040, 2139095040)) ? 0xffffffffu : 0u;
  i0.w = i2.y & i2.x;
  i0.w = i2.z & i0.w;
  i2.xyz = i0.xyz & i0.www;
  i3.xyz = asfloat(i0.xyz) >= (float3(6.1035156e-05, 6.1035156e-05, 6.1035156e-05)) ? 0xffffffffu : 0u;
  i0.xyz = i0.xyz & i3.xyz;
  i0.xyz = asuint(min(asfloat(i0.xyz), (float3(65024.0, 65024.0, 64512.0))));
  i0.xyz = (uint3(gScene.fullHDR, gScene.fullHDR, gScene.fullHDR)) ? i2.xyz : i0.xyz;
  i1.xyz = asuint(asfloat(i1.www) * asfloat(i0.xyz));
  i2.xyzw = asfloat(i1.xyzw) == (float4(0, 0, 0, 0)) ? 0xffffffffu : 0u;
  i2.xy = i2.zw & i2.xy;
  i2.x = i2.y & i2.x;
  if (i2.x == 0) {
    {
      uint dxbc_before;
      InterlockedAdd(gOITFragmentCount[i4.xy], 1u, dxbc_before);
      i4.z = dxbc_before;
    }
    i2.x = i4.z < 9u ? 0xffffffffu : 0u;
    if (i2.x != 0) {
      i1.y = asuint(max(asfloat(i1.z), asfloat(i1.y)));
      i1.x = asuint(max(asfloat(i1.y), asfloat(i1.x)));
      i1.x = asuint(abs(asfloat(i1.x)));
      i1.x = i1.x & 0x7f800000u;
      i1.x = asuint(asint(i1.x) + 8388608);
      i2.yzw = asuint(mad(asfloat(i0.xyz), asfloat(i1.www), asfloat(i1.xxx)));
      i1.y = dxbc_ubfe(8u, 15u, i2.y);
      i2.yz = i2.zw >> (uint2(15u, 15u));
      i2.yz = uint2(dxbc_bfi(8u, 8u, i2.y, 0u), dxbc_bfi(8u, 16u, i2.z, 0u));
      i1.y = asuint(asint(i1.y) + asint(i2.y));
      i1.y = asuint(asint(i2.z) + asint(i1.y));
      i1.x = asuint(asint(i1.x) << 1);
      i3.xzw = asuint(asint(i1.xxx) + asint(i1.yyy));
      i1.x = asuint(saturate(asfloat(i1.w)));
      i1.x = asuint(asfloat(i1.x) * 2046.0);
      i1.x = uint(asfloat(i1.x));
      i1.y = asuint(asint(in_SV_POSITION0.z) << 2);
      i1.x = i1.x & 2046u;
      i3.y = dxbc_bfi(11u, 0u, i1.x, i1.y);
      gOITFragmentData[i4.xyz] = i3.xy;
    }
  } else {
    i2.x = 0xffffffffu;
  }
  i0.w = i1.w;
  out_SV_TARGET0.xyzw = asfloat(i2.xxxx ? (asuint(float4(0, 0, 0, 0))) : i0.xyzw);
  return;
}
