// lit_emissive_transparent_advanced_fullspec_t8 - game, technique oit (mc/ mcs/): stock program lit_emissive_transparent.hlsl_ps_main_AT4VA2SEH2BI6YNSPIR45ADOLO
// (BO3 mod tools' compiled lit_emissive_transparent_advanced, decompiled with t7kb / McReaper's t7_dxbc; register slots and the
// $Globals layout are the stock program's, unused entries included). Changed: the spec block only (marked T8). Included by
// t8_lit_emissive_transparent_fullspec_ps.hlsl.
// Decompiled by github.com/McReaper/t7_dxbc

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

struct SSTMinMaxConstants
{
  float2 sstToMinMaxScale;
  float2 pad0;
  float2 halfMinTexelSize;
  float rcpInchesDimLevel0;
  float shadowBiasInches;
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

struct CoreVolumetricConstants
{
  uint firstSpotLight;
  uint lastSpotLight;
  uint firstOmniLight;
  uint lastOmniLight;
  uint firstProbe;
  uint lastProbe;
  uint padding0;
  uint padding1;
};

struct ModelInstanceData
{
  uint boneArrayIndex;
  uint shaderConstantSet;
  uint flagsAndPrevFrameIndex;
  uint worldMatrix;
  uint siegeAnimStateOffset;
  uint prevFrameSiegeAnimStateOffset;
};

struct CoreCullConstantsPack
{
  uint4 data[5];
};

struct CoreLightConstantsPack
{
  uint4 data[15];
};

struct CoreReflectionProbePack
{
  uint4 data[14];
};

struct CoreReflectionProbeAttenuationPack
{
  uint4 data[6];
};

struct CoreDecalConstantsPack
{
  uint4 data[8];
};

float4 flagParams;
float4 colorObjMin;
float4 colorObjMax;
float colorObjMinBaseBlend;
float colorObjMaxBaseBlend;
float2 uvScroll;
float4 detailScale;
float4 detailScale1;
float4 detailScale2;
float4 detailScale3;
float4 alphaRevealParms;
float4 colorDetailScale;
float3 colorTint;
float3 specColorTint;
float baseNormalHeight;
float2 glossRange;
uint zFeatherComputeSprites;
float hdrScale;
float emissiveFalloffPower;
float3 emissiveTint1;
bool relativeHDR;
bool invertFalloff;
float layerDepth;
float uvMotionToggle1;

cbuffer PerSceneConsts : register(b1)
{
  row_major float4x4 projectionMatrix : packoffset(c0);
  row_major float4x4 viewMatrix : packoffset(c4);
  row_major float4x4 viewProjectionMatrix : packoffset(c8);
  row_major float4x4 inverseProjectionMatrix : packoffset(c12);
  row_major float4x4 inverseViewMatrix : packoffset(c16);
  row_major float4x4 inverseViewProjectionMatrix : packoffset(c20);
  float4 eyeOffset : packoffset(c24);
  float4 adsZScale : packoffset(c25);
  float4 hdrControl0 : packoffset(c26);
  float4 hdrControl1 : packoffset(c27);
  float4 fogColor : packoffset(c28);
  float4 fogConsts : packoffset(c29);
  float4 fogConsts2 : packoffset(c30);
  float4 fogConsts3 : packoffset(c31);
  float4 fogConsts4 : packoffset(c32);
  float4 fogConsts5 : packoffset(c33);
  float4 fogConsts6 : packoffset(c34);
  float4 fogConsts7 : packoffset(c35);
  float4 fogConsts8 : packoffset(c36);
  float4 fogConsts9 : packoffset(c37);
  float3 sunFogDir : packoffset(c38);
  float4 sunFogColor : packoffset(c39);
  float2 sunFog : packoffset(c40);
  float4 zNear : packoffset(c41);
  float3 clothPrimaryTint : packoffset(c42);
  float3 clothSecondaryTint : packoffset(c43);
  float4 renderTargetSize : packoffset(c44);
  float4 upscaledTargetSize : packoffset(c45);
  float4 materialColor : packoffset(c46);
  float4 cameraUp : packoffset(c47);
  float4 cameraLook : packoffset(c48);
  float4 cameraSide : packoffset(c49);
  float4 cameraVelocity : packoffset(c50);
  float4 skyMxR : packoffset(c51);
  float4 skyMxG : packoffset(c52);
  float4 skyMxB : packoffset(c53);
  float4 sunMxR : packoffset(c54);
  float4 sunMxG : packoffset(c55);
  float4 sunMxB : packoffset(c56);
  float4 skyRotationTransition : packoffset(c57);
  float4 debugColorOverride : packoffset(c58);
  float4 debugAlphaOverride : packoffset(c59);
  float4 debugNormalOverride : packoffset(c60);
  float4 debugSpecularOverride : packoffset(c61);
  float4 debugGlossOverride : packoffset(c62);
  float4 debugOcclusionOverride : packoffset(c63);
  float4 debugStreamerControl : packoffset(c64);
  float4 emblemLUTSelector : packoffset(c65);
  float4 colorMatrixR : packoffset(c66);
  float4 colorMatrixG : packoffset(c67);
  float4 colorMatrixB : packoffset(c68);
  float4 gameTime : packoffset(c69);
  float4 gameTick : packoffset(c70);
  float4 subpixelOffset : packoffset(c71);
  float4 viewportDimensions : packoffset(c72);
  float4 viewSpaceScaleBias : packoffset(c73);
  float4 ui3dUVSetup0 : packoffset(c74);
  float4 ui3dUVSetup1 : packoffset(c75);
  float4 ui3dUVSetup2 : packoffset(c76);
  float4 ui3dUVSetup3 : packoffset(c77);
  float4 ui3dUVSetup4 : packoffset(c78);
  float4 ui3dUVSetup5 : packoffset(c79);
  float4 clipSpaceLookupScale : packoffset(c80);
  float4 clipSpaceLookupOffset : packoffset(c81);
  uint4 computeSpriteControl : packoffset(c82);
  float4 invBcTexSizes : packoffset(c83);
  float4 invMaskTexSizes : packoffset(c84);
  float4 relHDRExposure : packoffset(c85);
  uint4 triDensityFlags : packoffset(c86);
  float4 triDensityParams : packoffset(c87);
  float4 voldecalRevealTextureInfo : packoffset(c88);
  float4 extraClipPlane0 : packoffset(c89);
  float4 extraClipPlane1 : packoffset(c90);
  float4 shaderDebug : packoffset(c91);
  uint isDepthHack : packoffset(c92);
}

cbuffer LightingGlobals : register(b2)
{
  uint numLights : packoffset(c0);
  uint numRefProbes : packoffset(c0.y);
  uint numRefProbeBlends : packoffset(c0.z);
  uint numDedicatedLights : packoffset(c0.w);
  float4 clearColor : packoffset(c1);
  float4 sssParams : packoffset(c2);
  CoreFogConstants fogConstants : packoffset(c3);
  CoreSunConstants sunConstants : packoffset(c17);
  SSTMinMaxConstants minMaxConstants : packoffset(c33);
  CoreGlobalProbePack globalProbeConstants : packoffset(c35);
  CoreWeatherConsts weather : packoffset(c38);
  SSTLightingConstants outdoorSSTConstants : packoffset(c43);
  float4 pinToWorldZ : packoffset(c49);
  CoreVolumetricConstants volumetric : packoffset(c50);
  uint viewID : packoffset(c52);
  uint enableCountDebug : packoffset(c52.y);
  uint centerGroupIDx : packoffset(c52.z);
  uint centerGroupIDy : packoffset(c52.w);
  uint viewmodelSunShadowRaw : packoffset(c53);
  uint debugDrawOverlayType : packoffset(c53.y);
  float drawNumLighstScale : packoffset(c53.z);
  float drawNumLightsAlpha : packoffset(c53.w);
  uint probeDebug : packoffset(c54);
  float probeDebugRadius : packoffset(c54.y);
  uint showSunVis : packoffset(c54.z);
  uint enableAO : packoffset(c54.w);
  uint showAO : packoffset(c55);
  uint numGpuCullTilesWidth : packoffset(c55.y);
  uint numGpuCullTilesHeight : packoffset(c55.z);
  int permuteHighlight : packoffset(c55.w);
  uint overdrawOverlayMaxValue : packoffset(c56);
  float overdrawOverlayAlpha : packoffset(c56.y);
  uint overdrawDecals : packoffset(c56.z);
  uint overdrawDecalsLayers : packoffset(c56.w);
  uint permuteStride : packoffset(c57);
  uint numDecals : packoffset(c57.y);
  uint numStaticDecals : packoffset(c57.z);
  uint numDynamicDecals : packoffset(c57.w);
  uint numOverrideProbes : packoffset(c58);
  uint enableDitheredShadow : packoffset(c58.y);
  uint oitMaxEntries : packoffset(c58.z);
  uint numAttenuationVolumes : packoffset(c58.w);
}

SamplerState samp0 : register(s0);
SamplerState colorSampler : register(s1);
SamplerState samplerLinear : register(s2);
SamplerState specColorSampler : register(s3);
SamplerState samplerLinearClamp : register(s4);
SamplerState normalSampler : register(s5);
SamplerState aoSampler : register(s6);
SamplerComparisonState ShadowSamplerComparisonState : register(s13);
Texture2D<float4> colorMap : register(t0);
StructuredBuffer<ModelInstanceData> modelInstanceBuffer : register(t4);
Texture2D<float2> gEnvBRDFGeneric : register(t5);
Texture2DArray<uint> visibleLights : register(t6);
Texture2DArray<uint> visibleProbes : register(t7);
TextureCubeArray<float3> gReflectionProbeArray : register(t8);
Texture2DArray<float> gSpotShadowmapArray : register(t9);
TextureCubeArray<float> gOmniShadowmapArray : register(t10);
StructuredBuffer<CoreCullConstantsPack> gCullConstants : register(t11);
StructuredBuffer<CoreLightConstantsPack> lightConstants : register(t12);
Texture2DArray<float> gSunShadowmapArray : register(t13);
StructuredBuffer<CoreReflectionProbePack> refProbeConstants : register(t15);
StructuredBuffer<CoreReflectionProbeAttenuationPack> refProbeAttenuationConstants : register(t16);
Texture3D<float3> gProbeXArray : register(t17);
Texture3D<float3> gProbeYArray : register(t18);
Texture3D<float3> gProbeZArray : register(t19);
Texture2DArray<float4> gCookieArray : register(t20);
Texture2D<float4> tintMask : register(t21);
Texture2D<float4> specColorMap : register(t22);
StructuredBuffer<uint> gSunShadowTree : register(t23);
Texture2D<float4> normalMap : register(t24);
Texture2D<float4> glossMap : register(t25);
Texture2D<float4> aoMap : register(t26);
Texture2D<float4> emissiveMap : register(t29);
Texture2DArray<float> gTransShadowmapArray : register(t31);
Texture2DArray<uint> visibleDecals : register(t35);
StructuredBuffer<CoreDecalConstantsPack> forwardDecalConstants : register(t36);
Texture2DArray<float4> materialTexBC7 : register(t42);
Texture2DArray<float4> materialTexBC3 : register(t43);
Texture2DArray<float4> materialTexBC7linear : register(t44);
Texture2DArray<float4> materialTexMask : register(t45);
RWTexture2D<uint> gOit_Pixels : register(u6);
RWTexture2DArray<uint2> gOit_Nodes : register(u7);
static const uint4 icb[8] = { uint4(0xbf4ee094, 0x3f4ee094, 0x00000000, 0x00000000), uint4(0x00000000, 0xbf800000, 0x00000000, 0x00000000), uint4(0x3f1b2690, 0x3f1b2690, 0x00000000, 0x00000000), uint4(0xbf36db6e, 0x00000000, 0x00000000, 0x00000000), uint4(0x3ecee811, 0xbecee811, 0x00000000, 0x00000000), uint4(0x00000000, 0x3edb6db7, 0x00000000, 0x00000000), uint4(0xbe4ee811, 0xbe4ee811, 0x00000000, 0x00000000), uint4(0x3e124925, 0x00000000, 0x00000000, 0x00000000) };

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
  float4 r5, r6, r7, r8, r10;
  uint4 i0, i1, i2, i3, i4, i5, i6, i7, i8, i9, i10, i11, i12, i13, i14, i15, i16, i17, i18, i19, i20, i21, i22, i23, i24, i25, i26, i27, i28, i29, i30, i31, i32, i33, i34, i35, i36, i37, i38, i39, i40, i41, i42, i43, i44, i45, i46;
  
  i0.xyzw = asuint(colorMap.Sample(colorSampler, in_TEXCOORD0.xy).xyzw);
  i1.x = asuint(tintMask.Sample(colorSampler, in_TEXCOORD0.xy).x);
  i1.yzw = asuint(colorTint.xyz + (float3(-1.0, -1.0, -1.0)));
  i1.xyz = asuint(mad(asfloat(i1.xxx), asfloat(i1.yzw), (float3(1.0, 1.0, 1.0))));
  i0.xyz = asuint(asfloat(i0.xyz) * asfloat(i1.xyz));
  i0.w = asuint(asfloat(i0.w) * in_COLOR1.x);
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
    r5.y = dxbc_v.y;
    i5.xz = asuint(dxbc_v.xz);
  }
  {
    float3 dxbc_v = asfloat(i3.yyy) * (float3(asfloat(i5.x), r5.y, asfloat(i5.z)));
    r5.y = dxbc_v.y;
    i5.xz = asuint(dxbc_v.xz);
  }
  i3.z = asuint(dot(in_TEXCOORD3.xyz, in_TEXCOORD3.xyz));
  i3.z = asuint(rsqrt(asfloat(i3.z)));
  {
    float3 dxbc_v = asfloat(i3.zzz) * in_TEXCOORD3.xyz;
    r6.x = dxbc_v.x;
    i6.yz = asuint(dxbc_v.yz);
  }
  {
    float3 dxbc_v = asfloat(i3.yyy) * (float3(r6.x, asfloat(i6.y), asfloat(i6.z)));
    r6.x = dxbc_v.x;
    i6.yz = asuint(dxbc_v.yz);
  }
  i2.x = asuint(asfloat(i2.x) * (-17.0));
  i2.x = asuint(exp2(asfloat(i2.x)));
  i2.x = asuint(asfloat(i2.x) + asfloat(i2.w));
  i2.x = asuint(log2(asfloat(i2.x)));
  i2.x = asuint(asfloat(i2.x) * (-0.05882353));
  i2.x = asuint(max(asfloat(i2.x), 0));
  r7.xyz = asfloat(i2.zzz) * (float3(r6.x, asfloat(i6.y), asfloat(i6.z)));
  i2.yzw = asuint(mad((float3(asfloat(i5.x), r5.y, asfloat(i5.z))), asfloat(i2.yyy), r7.xyz));
  i2.yzw = asuint(mad(asfloat(i4.xyz), asfloat(i3.xxx), asfloat(i2.yzw)));
  i3.x = asuint(dot(asfloat(i2.yzw), asfloat(i2.yzw)));
  i3.x = asuint(rsqrt(asfloat(i3.x)));
  i2.yzw = asuint(asfloat(i2.yzw) * asfloat(i3.xxx));
  i3.x = in_SV_POSITION0.z >= 0.984375 ? 0xffffffffu : 0u;
  i3.z = asuint(in_SV_POSITION0.z * 1.0158731);
  i3.w = asuint(mad(in_SV_POSITION0.z, 64.0, (-63.0)));
  i3.x = i3.x ? i3.w : i3.z;
  i3.x = asuint(max(asfloat(i3.x), 1e-08));
  i3.x = asuint(rcp(asfloat(i3.x)));
  i3.zw = uint2(in_SV_POSITION0.xy);
  r7.xyz = ddx_coarse(in_OFFPOSITION0.xyz);
  r8.xyz = ddy_coarse(in_OFFPOSITION0.xyz);
  i4.w = asuint(asint(numRefProbes) + asint(numLights));
  i5.w = modelInstanceBuffer[in_TEXCOORD4.x].flagsAndPrevFrameIndex;
  i9.xy = i5.ww & (uint2(0x10000000u, 0x20000000u));
  if (i9.x != 0) {
    {
      float3 dxbc_v = in_OFFPOSITION0.xyz + eyeOffset.xyz;
      r10.x = dxbc_v.x;
      i10.yz = asuint(dxbc_v.yz);
    }
    i5.w = asuint(asfloat(i3.x) * 0.0078125);
    i5.w = asuint(min(asfloat(i5.w), 15.0));
    i5.w = uint(asfloat(i5.w));
    i11.xy = i3.zw >> (uint2(6u, 6u));
    i11.z = asuint(asint(i5.w) << 4);
    i5.w = numStaticDecals & 0xffffffe0u;
    i6.w = asuint((-asint(i5.w)) + asint(numStaticDecals));
    i12.xy = asuint(float2(0, 0));
    i13.w = asuint(0);
    i10.w = asuint(1.0);
    i14.xyzw = asuint(float4(0, 0, 0, 0));
    i9.xzw = asuint(float3(0, 0, 0));
    i15.yz = asuint(float2(0, 0));
    i16.xy = asuint(float2(0, 0));
    i7.w = asuint(0);
    while (true) {
      i8.w = i7.w >= numStaticDecals ? 0xffffffffu : 0u;
      if (i8.w != 0) break;
      i12.z = i7.w >> 5u;
      i13.xyz = asuint(asint(i11.xyz) + asint(i12.xyz));
      i8.w = visibleDecals.Load(asint(i13.xyzw));
      i11.w = asint(i5.w) == asint(i7.w) ? 0xffffffffu : 0u;
      i12.z = dxbc_ubfe(i6.w, 0u, i8.w);
      i8.w = i11.w ? i12.z : i8.w;
      i11.w = asuint(asint(i4.w) + asint(i7.w));
      i17.xyzw = i14.xzwy;
      i13.xyz = i9.xzw;
      i18.yz = i15.yz;
      i19.xy = i16.xy;
      i12.z = i8.w;
      while (true) {
        if (i12.z == 0) break;
        i12.w = firstbitlow(i12.z);
        i15.w = asuint(1 << asint(i12.w));
        i16.w = i12.z & i15.w;
        if (i16.w != 0) {
          i12.z = i12.z ^ i15.w;
          i15.w = asuint(asint(i11.w) + asint(i12.w));
          i20.xyzw = gCullConstants[i15.w].data[0].xyzw;
          i21.xy = gCullConstants[i15.w].data[1].xy;
          i20.xyz = asuint(asfloat(i20.xyz) + (-in_OFFPOSITION0.xyz));
          i21.z = i20.w;
          i20.xyz = abs(asfloat(i20.xyz)) < asfloat(i21.zxy) ? 0xffffffffu : 0u;
          i15.w = i20.y & i20.x;
          i15.w = i20.z & i15.w;
          if (i15.w != 0) {
            i12.w = asuint(asint(i7.w) + asint(i12.w));
            i20.xyz = forwardDecalConstants[i12.w].data[0].xyz;
            i21.xyz = forwardDecalConstants[i12.w].data[1].xyz;
            i22.xyz = forwardDecalConstants[i12.w].data[2].xyz;
            i23.x = i20.x;
            i23.y = i21.x;
            i23.z = i22.x;
            i15.w = asuint(dot(asfloat(i23.xyz), asfloat(i23.xyz)));
            i15.w = asuint(rsqrt(asfloat(i15.w)));
            i24.xyz = asuint(asfloat(i15.www) * asfloat(i23.xyz));
            i15.w = asuint(dot(asfloat(i24.xyz), in_TEXCOORD1.xyz));
            i15.w = asfloat(i15.w) >= 0.5 ? 0xffffffffu : 0u;
            if (i15.w != 0) {
              i25.xyw = forwardDecalConstants[i12.w].data[3].xyz;
              i23.w = i25.x;
              i23.x = asuint(dot(float4(r10.x, asfloat(i10.y), asfloat(i10.z), asfloat(i10.w)), asfloat(i23.xyzw)));
              i26.x = i20.y;
              i26.y = i21.y;
              i26.z = i22.y;
              i26.w = i25.y;
              i23.y = asuint(dot(float4(r10.x, asfloat(i10.y), asfloat(i10.z), asfloat(i10.w)), asfloat(i26.xyzw)));
              i25.x = i20.z;
              i25.y = i21.z;
              i25.z = i22.z;
              i23.z = asuint(dot(float4(r10.x, asfloat(i10.y), asfloat(i10.z), asfloat(i10.w)), asfloat(i25.xyzw)));
              i20.xyz = abs(asfloat(i23.xyz)) < (float3(1.0, 1.0, 1.0)) ? 0xffffffffu : 0u;
              i15.w = i20.y & i20.x;
              i15.w = i20.z & i15.w;
              if (i15.w != 0) {
                i20.xyzw = forwardDecalConstants[i12.w].data[4].xyzw;
                i21.xyzw = forwardDecalConstants[i12.w].data[5].xyzw;
                i22.xyzw = forwardDecalConstants[i12.w].data[6].xyzw;
                i27.x = asuint(dot(r7.xyz, asfloat(i26.xyz)));
                i27.y = asuint(dot(r7.xyz, asfloat(i25.xyz)));
                i28.x = asuint(dot(r8.xyz, asfloat(i26.xyz)));
                i28.y = asuint(dot(r8.xyz, asfloat(i25.xyz)));
                i23.xy = asuint(mad(asfloat(i23.yz), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
                i27.xyz = asuint(asfloat(i27.xyx) * (float3(0.5, -0.5, 0.5)));
                i28.xyz = asuint(asfloat(i28.xyx) * (float3(0.5, -0.5, 0.5)));
                i23.zw = i21.yz & (uint2(65535u, 65535u));
                if (i23.z != 0) {
                  i15.w = dxbc_ubfe(4u, 24u, i21.w);
                  i15.w = asuint(1 << asint(i15.w));
                  i16.w = i21.w >> 28u;
                  i16.w = asuint(1 << asint(i16.w));
                  i18.w = asint(i23.z) == 4 ? 0xffffffffu : 0u;
                  if (i18.w != 0) {
                    i18.w = i21.w & 4095u;
                    i19.w = dxbc_ubfe(12u, 12u, i21.w);
                    i24.w = i22.w & 1023u;
                    i29.xz = asuint(float2(i15.ww));
                    i29.y = asuint(float(i16.w));
                    i30.xy = asuint(mad(asfloat(i23.xy), asfloat(i29.zy), (float2(0.5, 0.5))));
                    i30.zw = asuint(asfloat(i29.zy) + (float2(-0.5, -0.5)));
                    i30.xy = asuint(min(asfloat(i30.zw), asfloat(i30.xy)));
                    i31.x = asuint(float(i18.w));
                    i31.y = asuint(float(i19.w));
                    i30.xy = asuint(asfloat(i30.xy) + asfloat(i31.xy));
                    i30.xy = asuint(asfloat(i30.xy) * invBcTexSizes.xy);
                    i30.z = asuint(float(i24.w));
                    i31.xyz = asuint(asfloat(i27.zyz) * invBcTexSizes.xyx);
                    i31.xyz = asuint(asfloat(i29.xyz) * asfloat(i31.xyz));
                    i32.xyz = asuint(asfloat(i28.zyz) * invBcTexSizes.xyx);
                    i29.xyz = asuint(asfloat(i29.xyz) * asfloat(i32.xyz));
                    i29.xyzw = asuint(materialTexBC7.SampleGrad(samplerLinearClamp, asfloat(i30.xyz), asfloat(i31.xy), asfloat(i29.xy)).xyzw);
                  } else {
                    i18.w = asint(i23.z) == 1 ? 0xffffffffu : 0u;
                    if (i18.w != 0) {
                      i18.w = i21.w & 4095u;
                      i19.w = dxbc_ubfe(12u, 12u, i21.w);
                      i21.w = i22.w & 1023u;
                      i30.xz = asuint(float2(i15.ww));
                      i30.y = asuint(float(i16.w));
                      i31.xy = asuint(mad(asfloat(i23.xy), asfloat(i30.zy), (float2(0.5, 0.5))));
                      i31.zw = asuint(asfloat(i30.zy) + (float2(-0.5, -0.5)));
                      i31.xy = asuint(min(asfloat(i31.zw), asfloat(i31.xy)));
                      i32.x = asuint(float(i18.w));
                      i32.y = asuint(float(i19.w));
                      i31.xy = asuint(asfloat(i31.xy) + asfloat(i32.xy));
                      i31.xy = asuint(asfloat(i31.xy) * invBcTexSizes.zw);
                      i31.z = asuint(float(i21.w));
                      i32.xyz = asuint(asfloat(i27.zyz) * invBcTexSizes.zwz);
                      i32.xyz = asuint(asfloat(i30.xyz) * asfloat(i32.xyz));
                      i33.xyz = asuint(asfloat(i28.zyz) * invBcTexSizes.zwz);
                      i30.xyz = asuint(asfloat(i30.xyz) * asfloat(i33.xyz));
                      i29.xyzw = asuint(materialTexBC3.SampleGrad(samplerLinearClamp, asfloat(i31.xyz), asfloat(i32.xy), asfloat(i30.xy)).xyzw);
                    } else {
                      i29.xyzw = asuint(float4(1.0, 1.0, 1.0, 1.0));
                    }
                  }
                  i20.xyz = asuint(asfloat(i20.xyz) * asfloat(i29.xyz));
                  i15.w = asuint(asfloat(i20.w) * asfloat(i29.w));
                } else {
                  i20.xyz = asuint(float3(0, 0, 0));
                  i15.w = asuint(0);
                }
                i16.w = asfloat(i21.x) != 1.0 ? 0xffffffffu : 0u;
                i18.w = asuint(asfloat(i20.w) + asfloat(i15.w));
                i18.w = asuint(saturate(mad(asfloat(i18.w), asfloat(i21.x), (-asfloat(i21.x)))));
                i15.w = i16.w ? i18.w : i15.w;
                if (i23.w != 0) {
                  i16.w = dxbc_ubfe(4u, 24u, i22.y);
                  i16.w = asuint(1 << asint(i16.w));
                  i18.w = i22.y >> 28u;
                  i18.w = asuint(1 << asint(i18.w));
                  i19.w = asint(i23.w) == 2 ? 0xffffffffu : 0u;
                  if (i19.w != 0) {
                    i19.w = i22.y & 4095u;
                    i21.xw = uint2(dxbc_ubfe(12u, 12u, i22.y), dxbc_ubfe(10u, 20u, i22.w));
                    i29.xz = asuint(float2(i16.ww));
                    i29.y = asuint(float(i18.w));
                    i30.xy = asuint(mad(asfloat(i23.xy), asfloat(i29.zy), (float2(0.5, 0.5))));
                    i30.zw = asuint(asfloat(i29.zy) + (float2(-0.5, -0.5)));
                    i30.xy = asuint(min(asfloat(i30.zw), asfloat(i30.xy)));
                    i31.x = asuint(float(i19.w));
                    i31.y = asuint(float(i21.x));
                    i30.xy = asuint(asfloat(i30.xy) + asfloat(i31.xy));
                    i30.xy = asuint(asfloat(i30.xy) * invMaskTexSizes.xy);
                    i30.z = asuint(float(i21.w));
                    i31.xyz = asuint(asfloat(i27.zyz) * invMaskTexSizes.xyx);
                    i31.xyz = asuint(asfloat(i29.xyz) * asfloat(i31.xyz));
                    i32.xyz = asuint(asfloat(i28.zyz) * invMaskTexSizes.xyx);
                    i29.xyz = asuint(asfloat(i29.xyz) * asfloat(i32.xyz));
                    i19.w = asuint(materialTexMask.SampleGrad(samplerLinearClamp, asfloat(i30.xyz), asfloat(i31.xy), asfloat(i29.xy)).x);
                  } else {
                    i20.w = asint(i23.w) == 4 ? 0xffffffffu : 0u;
                    if (i20.w != 0) {
                      i20.w = i22.y & 4095u;
                      i21.xw = uint2(dxbc_ubfe(12u, 12u, i22.y), dxbc_ubfe(10u, 20u, i22.w));
                      i29.xz = asuint(float2(i16.ww));
                      i29.y = asuint(float(i18.w));
                      i23.zw = asuint(mad(asfloat(i23.xy), asfloat(i29.zy), (float2(0.5, 0.5))));
                      i30.xy = asuint(asfloat(i29.zy) + (float2(-0.5, -0.5)));
                      i23.zw = asuint(min(asfloat(i23.zw), asfloat(i30.xy)));
                      i30.x = asuint(float(i20.w));
                      i30.yz = asuint(float2(i21.xw));
                      i23.zw = asuint(asfloat(i23.zw) + asfloat(i30.xy));
                      i30.xy = asuint(asfloat(i23.zw) * invBcTexSizes.xy);
                      i31.xyz = asuint(asfloat(i27.zyz) * invBcTexSizes.xyx);
                      i31.xyz = asuint(asfloat(i29.xyz) * asfloat(i31.xyz));
                      i32.xyz = asuint(asfloat(i28.zyz) * invBcTexSizes.xyx);
                      i29.xyz = asuint(asfloat(i29.xyz) * asfloat(i32.xyz));
                      i19.w = asuint(materialTexBC7.SampleGrad(samplerLinearClamp, asfloat(i30.xyz), asfloat(i31.xy), asfloat(i29.xy)).x);
                    } else {
                      i20.w = i22.y & 4095u;
                      i21.xw = uint2(dxbc_ubfe(12u, 12u, i22.y), dxbc_ubfe(10u, 20u, i22.w));
                      i29.xz = asuint(float2(i16.ww));
                      i29.y = asuint(float(i18.w));
                      i23.zw = asuint(mad(asfloat(i23.xy), asfloat(i29.zy), (float2(0.5, 0.5))));
                      i30.xy = asuint(asfloat(i29.zy) + (float2(-0.5, -0.5)));
                      i23.zw = asuint(min(asfloat(i23.zw), asfloat(i30.xy)));
                      i30.x = asuint(float(i20.w));
                      i30.yz = asuint(float2(i21.xw));
                      i23.zw = asuint(asfloat(i23.zw) + asfloat(i30.xy));
                      i30.xy = asuint(asfloat(i23.zw) * invBcTexSizes.zw);
                      i31.xyz = asuint(asfloat(i27.zyz) * invBcTexSizes.zwz);
                      i31.xyz = asuint(asfloat(i29.xyz) * asfloat(i31.xyz));
                      i32.xyz = asuint(asfloat(i28.zyz) * invBcTexSizes.zwz);
                      i29.xyz = asuint(asfloat(i29.xyz) * asfloat(i32.xyz));
                      i19.w = asuint(materialTexBC3.SampleGrad(samplerLinearClamp, asfloat(i30.xyz), asfloat(i31.xy), asfloat(i29.xy)).x);
                    }
                  }
                  i29.xyz = asuint(mad(asfloat(i19.www), (float3(0.96, 0.96, 0.96)), (float3(0.04, 0.04, 0.04))));
                  i16.w = asuint(saturate((-asfloat(i19.w)) + 1.0));
                  i20.xyz = asuint(asfloat(i16.www) * asfloat(i20.xyz));
                } else {
                  i29.xyz = asuint(float3(0.04, 0.04, 0.04));
                }
                i21.xy = i21.zy >> (uint2(16u, 16u));
                if (i21.x != 0) {
                  i16.w = asint(i21.x) == 2 ? 0xffffffffu : 0u;
                  if (i16.w != 0) {
                    i12.w = forwardDecalConstants[i12.w].data[7].x;
                    i21.zw = uint2(dxbc_ubfe(4u, 24u, i22.z), dxbc_ubfe(12u, 12u, i22.z));
                    i16.w = asuint(1 << asint(i21.z));
                    i18.w = i22.z >> 28u;
                    i18.w = asuint(1 << asint(i18.w));
                    i19.w = i22.z & 4095u;
                    i12.w = i12.w & 1023u;
                    i30.xz = asuint(float2(i16.ww));
                    i30.y = asuint(float(i18.w));
                    i22.yz = asuint(mad(asfloat(i23.xy), asfloat(i30.zy), (float2(0.5, 0.5))));
                    i23.zw = asuint(asfloat(i30.zy) + (float2(-0.5, -0.5)));
                    i22.yz = asuint(min(asfloat(i22.yz), asfloat(i23.zw)));
                    i31.x = asuint(float(i19.w));
                    i31.y = asuint(float(i21.w));
                    i21.zw = asuint(asfloat(i22.yz) + asfloat(i31.xy));
                    i31.xy = asuint(asfloat(i21.zw) * invMaskTexSizes.xy);
                    i31.z = asuint(float(i12.w));
                    i32.xyz = asuint(asfloat(i27.zyz) * invMaskTexSizes.xyx);
                    i32.xyz = asuint(asfloat(i30.xyz) * asfloat(i32.xyz));
                    i33.xyz = asuint(asfloat(i28.zyz) * invMaskTexSizes.xyx);
                    i30.xyz = asuint(asfloat(i30.xyz) * asfloat(i33.xyz));
                    i12.w = asuint(materialTexMask.SampleGrad(samplerLinearClamp, asfloat(i31.xyz), asfloat(i32.xy), asfloat(i30.xy)).x);
                  } else {
                    i16.w = asint(i21.x) == 6 ? 0xffffffffu : 0u;
                    i12.w = asuint(i16.w ? 0 : 1.0);
                  }
                } else {
                  i12.w = asuint(1.0);
                }
                i12.w = asuint(saturate(asfloat(i12.w) * 0.7647059));
                if (i21.y != 0) {
                  i16.w = asint(i21.y) == 3 ? 0xffffffffu : 0u;
                  if (i16.w != 0) {
                    i21.xyz = uint3(dxbc_ubfe(4u, 24u, i22.x), dxbc_ubfe(12u, 12u, i22.x), dxbc_ubfe(10u, 10u, i22.w));
                    i16.w = asuint(1 << asint(i21.x));
                    i18.w = i22.x >> 28u;
                    i18.w = asuint(1 << asint(i18.w));
                    i19.w = i22.x & 4095u;
                    i22.xz = asuint(float2(i16.ww));
                    i22.y = asuint(float(i18.w));
                    i21.xw = asuint(mad(asfloat(i23.xy), asfloat(i22.xy), (float2(0.5, 0.5))));
                    i23.xy = asuint(asfloat(i22.zy) + (float2(-0.5, -0.5)));
                    i21.xw = asuint(min(asfloat(i21.xw), asfloat(i23.xy)));
                    i23.x = asuint(float(i19.w));
                    i23.yz = asuint(float2(i21.yz));
                    i21.xy = asuint(asfloat(i21.xw) + asfloat(i23.xy));
                    i23.xy = asuint(asfloat(i21.xy) * invMaskTexSizes.zw);
                    i21.xyz = asuint(asfloat(i27.xyz) * invMaskTexSizes.zwz);
                    i21.xyz = asuint(asfloat(i22.xyz) * asfloat(i21.xyz));
                    i27.xyz = asuint(asfloat(i28.xyz) * invMaskTexSizes.zwz);
                    i22.xyz = asuint(asfloat(i22.xyz) * asfloat(i27.xyz));
                    i21.xyz = asuint(materialTexBC7linear.SampleGrad(samplerLinearClamp, asfloat(i23.xyz), asfloat(i21.xy), asfloat(i22.xy)).xyz);
                  } else {
                    i21.xyz = asuint(float3(0.5, 0.5, 1.0));
                  }
                  i21.xy = asuint(mad(asfloat(i21.xy), (float2(1.9921875, 1.9921875)), (float2(-1.0, -1.0))));
                  i16.w = asuint(dot(asfloat(i21.xy), asfloat(i21.xy)));
                  i16.w = asuint((-asfloat(i16.w)) + 1.0);
                  i16.w = asuint(max(asfloat(i16.w), 0));
                  i16.w = asuint(sqrt(asfloat(i16.w)));
                  i18.w = asuint(asfloat(i21.z) * asfloat(i21.z));
                  i18.w = asuint(asfloat(i18.w) * 0.33333334);
                  i18.w = asuint(min(asfloat(i18.w), 1.0));
                  i19.w = asuint(dot(asfloat(i26.xyz), asfloat(i26.xyz)));
                  i19.w = asuint(rsqrt(asfloat(i19.w)));
                  i22.xyz = asuint(asfloat(i19.www) * asfloat(i26.xyz));
                  i19.w = asuint(dot(-asfloat(i25.xyz), -asfloat(i25.xyz)));
                  i19.w = asuint(rsqrt(asfloat(i19.w)));
                  i23.xyz = asuint(asfloat(i19.www) * (-asfloat(i25.xyz)));
                  i24.xyz = asuint(asfloat(i3.yyy) * asfloat(i24.xyz));
                  i22.xyz = asuint(asfloat(i3.yyy) * asfloat(i22.xyz));
                  i23.xyz = asuint(asfloat(i3.yyy) * asfloat(i23.xyz));
                  i19.w = asuint(asfloat(i12.w) * (-17.0));
                  i19.w = asuint(exp2(asfloat(i19.w)));
                  i18.w = asuint(asfloat(i18.w) + asfloat(i19.w));
                  i18.w = asuint(log2(asfloat(i18.w)));
                  i18.w = asuint(asfloat(i18.w) * (-0.05882353));
                  i12.w = asuint(max(asfloat(i18.w), 0));
                  i21.yzw = asuint(asfloat(i21.yyy) * asfloat(i23.xyz));
                  i21.xyz = asuint(mad(asfloat(i22.xyz), asfloat(i21.xxx), asfloat(i21.yzw)));
                  i21.xyz = asuint(mad(asfloat(i24.xyz), asfloat(i16.www), asfloat(i21.xyz)));
                  i16.w = asuint(dot(asfloat(i21.xyz), asfloat(i21.xyz)));
                  i16.w = asuint(rsqrt(asfloat(i16.w)));
                  i21.xyz = asuint(asfloat(i16.www) * asfloat(i21.xyz));
                  i16.w = asuint((-asfloat(i15.w)) + 1.0);
                  i18.x = i17.x;
                  i22.xyz = asuint(asfloat(i16.www) * asfloat(i18.xyz));
                  i18.xyz = asuint(mad(asfloat(i21.xyz), asfloat(i15.www), asfloat(i22.xyz)));
                  i17.x = i18.x;
                }
                i16.w = asuint((-asfloat(i15.w)) + 1.0);
                i21.xyz = asuint(asfloat(i13.xyz) * asfloat(i16.www));
                i13.xyz = asuint(mad(asfloat(i20.xyz), asfloat(i15.www), asfloat(i21.xyz)));
                i19.z = i17.y;
                i20.xyz = asuint(asfloat(i16.www) * asfloat(i19.xyz));
                i19.xyz = asuint(mad(asfloat(i29.xyz), asfloat(i15.www), asfloat(i20.xyz)));
                i18.x = asuint(asfloat(i16.w) * asfloat(i17.w));
                i17.z = asuint(mad(asfloat(i17.z), asfloat(i16.w), asfloat(i15.w)));
                i17.w = asuint(mad(asfloat(i12.w), asfloat(i15.w), asfloat(i18.x)));
                i17.y = i19.z;
              }
            }
          }
        }
      }
      i14.xyzw = i17.xwyz;
      i9.xzw = i13.xyz;
      i15.yz = i18.yz;
      i16.xy = i19.xy;
      i7.w = asuint(asint(i7.w) + 32);
    }
    i15.x = i14.x;
    i16.z = i14.z;
    i14.xy = i14.wy;
  } else {
    i9.xzw = asuint(float3(0, 0, 0));
    i15.xyz = asuint(float3(0, 0, 0));
    i16.xyz = asuint(float3(0, 0, 0));
    i14.xy = asuint(float2(0, 0));
  }
  if (i9.y != 0) {
    {
      float3 dxbc_v = in_OFFPOSITION0.xyz + eyeOffset.xyz;
      r10.x = dxbc_v.x;
      i10.yz = asuint(dxbc_v.yz);
    }
    i5.w = asuint(asint(numDynamicDecals) + asint(numStaticDecals));
    i6.w = asuint(asfloat(i3.x) * 0.0078125);
    i6.w = asuint(min(asfloat(i6.w), 15.0));
    i6.w = uint(asfloat(i6.w));
    i11.xy = i3.zw >> (uint2(6u, 6u));
    i11.z = asuint(asint(i6.w) << 4);
    i6.w = numStaticDecals & 0xffffffe0u;
    i7.w = asuint((-asint(i6.w)) + asint(numStaticDecals));
    i8.w = i5.w & 0xffffffe0u;
    i9.y = asuint(asint(i5.w) + (-asint(i8.w)));
    i12.xy = asuint(float2(0, 0));
    i13.w = asuint(0);
    i10.w = asuint(1.0);
    i17.xyz = i9.xzw;
    i18.xyz = i15.xyz;
    i19.xyz = i16.xyz;
    i20.xy = i14.xy;
    i11.w = i6.w;
    while (true) {
      i12.w = i11.w >= i5.w ? 0xffffffffu : 0u;
      if (i12.w != 0) break;
      i12.z = i11.w >> 5u;
      i13.xyz = asuint(asint(i11.xyz) + asint(i12.xyz));
      i12.z = visibleDecals.Load(asint(i13.xyzw));
      i12.w = asint(i6.w) == asint(i11.w) ? 0xffffffffu : 0u;
      i13.x = dxbc_bfi(i7.w, 0u, 0u, i12.z);
      i12.z = i12.w ? i13.x : i12.z;
      i12.w = asint(i8.w) == asint(i11.w) ? 0xffffffffu : 0u;
      i13.x = dxbc_ubfe(i9.y, 0u, i12.z);
      i12.z = i12.w ? i13.x : i12.z;
      i12.w = asuint(asint(i4.w) + asint(i11.w));
      i13.xyz = i17.xyz;
      i21.xyz = i18.xyz;
      i22.xyz = i19.xyz;
      i14.zw = i20.xy;
      i15.w = i12.z;
      while (true) {
        if (i15.w == 0) break;
        i16.w = firstbitlow(i15.w);
        i17.w = asuint(1 << asint(i16.w));
        i18.w = i15.w & i17.w;
        if (i18.w != 0) {
          i15.w = i15.w ^ i17.w;
          i17.w = asuint(asint(i12.w) + asint(i16.w));
          i23.xyzw = gCullConstants[i17.w].data[0].xyzw;
          i24.xy = gCullConstants[i17.w].data[1].xy;
          i23.xyz = asuint(asfloat(i23.xyz) + (-in_OFFPOSITION0.xyz));
          i24.z = i23.w;
          i23.xyz = abs(asfloat(i23.xyz)) < asfloat(i24.zxy) ? 0xffffffffu : 0u;
          i17.w = i23.y & i23.x;
          i17.w = i23.z & i17.w;
          if (i17.w != 0) {
            i16.w = asuint(asint(i11.w) + asint(i16.w));
            i23.xyz = forwardDecalConstants[i16.w].data[0].xyz;
            i24.xyz = forwardDecalConstants[i16.w].data[1].xyz;
            i25.xyz = forwardDecalConstants[i16.w].data[2].xyz;
            i26.x = i23.x;
            i26.y = i24.x;
            i26.z = i25.x;
            i17.w = asuint(dot(asfloat(i26.xyz), asfloat(i26.xyz)));
            i17.w = asuint(rsqrt(asfloat(i17.w)));
            i27.xyz = asuint(asfloat(i17.www) * asfloat(i26.xyz));
            i17.w = asuint(dot(asfloat(i27.xyz), in_TEXCOORD1.xyz));
            i17.w = asfloat(i17.w) >= 0.5 ? 0xffffffffu : 0u;
            if (i17.w != 0) {
              i28.xyw = forwardDecalConstants[i16.w].data[3].xyz;
              i26.w = i28.x;
              i26.x = asuint(dot(float4(r10.x, asfloat(i10.y), asfloat(i10.z), asfloat(i10.w)), asfloat(i26.xyzw)));
              i29.x = i23.y;
              i29.y = i24.y;
              i29.z = i25.y;
              i29.w = i28.y;
              i26.y = asuint(dot(float4(r10.x, asfloat(i10.y), asfloat(i10.z), asfloat(i10.w)), asfloat(i29.xyzw)));
              i28.x = i23.z;
              i28.y = i24.z;
              i28.z = i25.z;
              i26.z = asuint(dot(float4(r10.x, asfloat(i10.y), asfloat(i10.z), asfloat(i10.w)), asfloat(i28.xyzw)));
              i23.xyz = abs(asfloat(i26.xyz)) < (float3(1.0, 1.0, 1.0)) ? 0xffffffffu : 0u;
              i17.w = i23.y & i23.x;
              i17.w = i23.z & i17.w;
              if (i17.w != 0) {
                i23.xyzw = forwardDecalConstants[i16.w].data[4].xyzw;
                i24.xyzw = forwardDecalConstants[i16.w].data[5].xyzw;
                i25.xyzw = forwardDecalConstants[i16.w].data[6].xyzw;
                i30.x = asuint(dot(r7.xyz, asfloat(i29.xyz)));
                i30.y = asuint(dot(r7.xyz, asfloat(i28.xyz)));
                i31.x = asuint(dot(r8.xyz, asfloat(i29.xyz)));
                i31.y = asuint(dot(r8.xyz, asfloat(i28.xyz)));
                i20.zw = asuint(mad(asfloat(i26.yz), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
                i26.xyz = asuint(asfloat(i30.xyx) * (float3(0.5, -0.5, 0.5)));
                i30.xyz = asuint(asfloat(i31.xyx) * (float3(0.5, -0.5, 0.5)));
                i31.xy = i24.yz & (uint2(65535u, 65535u));
                if (i31.x != 0) {
                  i17.w = dxbc_ubfe(4u, 24u, i24.w);
                  i17.w = asuint(1 << asint(i17.w));
                  i18.w = i24.w >> 28u;
                  i18.w = asuint(1 << asint(i18.w));
                  i19.w = asint(i31.x) == 4 ? 0xffffffffu : 0u;
                  if (i19.w != 0) {
                    i19.w = i24.w & 4095u;
                    i21.w = dxbc_ubfe(12u, 12u, i24.w);
                    i22.w = i25.w & 1023u;
                    i32.xz = asuint(float2(i17.ww));
                    i32.y = asuint(float(i18.w));
                    i31.zw = asuint(mad(asfloat(i20.zw), asfloat(i32.zy), (float2(0.5, 0.5))));
                    i33.xy = asuint(asfloat(i32.zy) + (float2(-0.5, -0.5)));
                    i31.zw = asuint(min(asfloat(i31.zw), asfloat(i33.xy)));
                    i33.x = asuint(float(i19.w));
                    i33.y = asuint(float(i21.w));
                    i31.zw = asuint(asfloat(i31.zw) + asfloat(i33.xy));
                    i33.xy = asuint(asfloat(i31.zw) * invBcTexSizes.xy);
                    i33.z = asuint(float(i22.w));
                    i34.xyz = asuint(asfloat(i26.zyz) * invBcTexSizes.xyx);
                    i34.xyz = asuint(asfloat(i32.xyz) * asfloat(i34.xyz));
                    i35.xyz = asuint(asfloat(i30.zyz) * invBcTexSizes.xyx);
                    i32.xyz = asuint(asfloat(i32.xyz) * asfloat(i35.xyz));
                    i32.xyzw = asuint(materialTexBC7.SampleGrad(samplerLinearClamp, asfloat(i33.xyz), asfloat(i34.xy), asfloat(i32.xy)).xyzw);
                  } else {
                    i19.w = asint(i31.x) == 1 ? 0xffffffffu : 0u;
                    if (i19.w != 0) {
                      i19.w = i24.w & 4095u;
                      i21.w = dxbc_ubfe(12u, 12u, i24.w);
                      i22.w = i25.w & 1023u;
                      i33.xz = asuint(float2(i17.ww));
                      i33.y = asuint(float(i18.w));
                      i31.xz = asuint(mad(asfloat(i20.zw), asfloat(i33.zy), (float2(0.5, 0.5))));
                      i34.xy = asuint(asfloat(i33.zy) + (float2(-0.5, -0.5)));
                      i31.xz = asuint(min(asfloat(i31.xz), asfloat(i34.xy)));
                      i34.x = asuint(float(i19.w));
                      i34.y = asuint(float(i21.w));
                      i31.xz = asuint(asfloat(i31.xz) + asfloat(i34.xy));
                      i34.xy = asuint(asfloat(i31.xz) * invBcTexSizes.zw);
                      i34.z = asuint(float(i22.w));
                      i31.xzw = asuint(asfloat(i26.zyz) * invBcTexSizes.zwz);
                      i31.xzw = asuint(asfloat(i33.xyz) * asfloat(i31.xzw));
                      i35.xyz = asuint(asfloat(i30.zyz) * invBcTexSizes.zwz);
                      i33.xyz = asuint(asfloat(i33.xyz) * asfloat(i35.xyz));
                      i32.xyzw = asuint(materialTexBC3.SampleGrad(samplerLinearClamp, asfloat(i34.xyz), asfloat(i31.xz), asfloat(i33.xy)).xyzw);
                    } else {
                      i32.xyzw = asuint(float4(1.0, 1.0, 1.0, 1.0));
                    }
                  }
                  i23.xyz = asuint(asfloat(i23.xyz) * asfloat(i32.xyz));
                  i17.w = asuint(asfloat(i23.w) * asfloat(i32.w));
                } else {
                  i23.xyz = asuint(float3(0, 0, 0));
                  i17.w = asuint(0);
                }
                i18.w = asfloat(i24.x) != 1.0 ? 0xffffffffu : 0u;
                i19.w = asuint(asfloat(i23.w) + asfloat(i17.w));
                i19.w = asuint(saturate(mad(asfloat(i19.w), asfloat(i24.x), (-asfloat(i24.x)))));
                i17.w = i18.w ? i19.w : i17.w;
                if (i31.y != 0) {
                  i18.w = dxbc_ubfe(4u, 24u, i25.y);
                  i18.w = asuint(1 << asint(i18.w));
                  i19.w = i25.y >> 28u;
                  i19.w = asuint(1 << asint(i19.w));
                  i21.w = asint(i31.y) == 2 ? 0xffffffffu : 0u;
                  if (i21.w != 0) {
                    i21.w = i25.y & 4095u;
                    i24.xw = uint2(dxbc_ubfe(12u, 12u, i25.y), dxbc_ubfe(10u, 20u, i25.w));
                    i32.xz = asuint(float2(i18.ww));
                    i32.y = asuint(float(i19.w));
                    i31.xz = asuint(mad(asfloat(i20.zw), asfloat(i32.zy), (float2(0.5, 0.5))));
                    i33.xy = asuint(asfloat(i32.zy) + (float2(-0.5, -0.5)));
                    i31.xz = asuint(min(asfloat(i31.xz), asfloat(i33.xy)));
                    i33.x = asuint(float(i21.w));
                    i33.yz = asuint(float2(i24.xw));
                    i31.xz = asuint(asfloat(i31.xz) + asfloat(i33.xy));
                    i33.xy = asuint(asfloat(i31.xz) * invMaskTexSizes.xy);
                    i31.xzw = asuint(asfloat(i26.zyz) * invMaskTexSizes.xyx);
                    i31.xzw = asuint(asfloat(i32.xyz) * asfloat(i31.xzw));
                    i34.xyz = asuint(asfloat(i30.zyz) * invMaskTexSizes.xyx);
                    i32.xyz = asuint(asfloat(i32.xyz) * asfloat(i34.xyz));
                    i21.w = asuint(materialTexMask.SampleGrad(samplerLinearClamp, asfloat(i33.xyz), asfloat(i31.xz), asfloat(i32.xy)).x);
                  } else {
                    i22.w = asint(i31.y) == 4 ? 0xffffffffu : 0u;
                    if (i22.w != 0) {
                      i22.w = i25.y & 4095u;
                      i24.xw = uint2(dxbc_ubfe(12u, 12u, i25.y), dxbc_ubfe(10u, 20u, i25.w));
                      i31.xz = asuint(float2(i18.ww));
                      i31.y = asuint(float(i19.w));
                      i32.xy = asuint(mad(asfloat(i20.zw), asfloat(i31.zy), (float2(0.5, 0.5))));
                      i32.zw = asuint(asfloat(i31.zy) + (float2(-0.5, -0.5)));
                      i32.xy = asuint(min(asfloat(i32.zw), asfloat(i32.xy)));
                      i33.x = asuint(float(i22.w));
                      i33.y = asuint(float(i24.x));
                      i32.xy = asuint(asfloat(i32.xy) + asfloat(i33.xy));
                      i32.xy = asuint(asfloat(i32.xy) * invBcTexSizes.xy);
                      i32.z = asuint(float(i24.w));
                      i33.xyz = asuint(asfloat(i26.zyz) * invBcTexSizes.xyx);
                      i33.xyz = asuint(asfloat(i31.xyz) * asfloat(i33.xyz));
                      i34.xyz = asuint(asfloat(i30.zyz) * invBcTexSizes.xyx);
                      i31.xyz = asuint(asfloat(i31.xyz) * asfloat(i34.xyz));
                      i21.w = asuint(materialTexBC7.SampleGrad(samplerLinearClamp, asfloat(i32.xyz), asfloat(i33.xy), asfloat(i31.xy)).x);
                    } else {
                      i22.w = i25.y & 4095u;
                      i24.xw = uint2(dxbc_ubfe(12u, 12u, i25.y), dxbc_ubfe(10u, 20u, i25.w));
                      i31.xz = asuint(float2(i18.ww));
                      i31.y = asuint(float(i19.w));
                      i32.xy = asuint(mad(asfloat(i20.zw), asfloat(i31.zy), (float2(0.5, 0.5))));
                      i32.zw = asuint(asfloat(i31.zy) + (float2(-0.5, -0.5)));
                      i32.xy = asuint(min(asfloat(i32.zw), asfloat(i32.xy)));
                      i33.x = asuint(float(i22.w));
                      i33.y = asuint(float(i24.x));
                      i32.xy = asuint(asfloat(i32.xy) + asfloat(i33.xy));
                      i32.xy = asuint(asfloat(i32.xy) * invBcTexSizes.zw);
                      i32.z = asuint(float(i24.w));
                      i33.xyz = asuint(asfloat(i26.zyz) * invBcTexSizes.zwz);
                      i33.xyz = asuint(asfloat(i31.xyz) * asfloat(i33.xyz));
                      i34.xyz = asuint(asfloat(i30.zyz) * invBcTexSizes.zwz);
                      i31.xyz = asuint(asfloat(i31.xyz) * asfloat(i34.xyz));
                      i21.w = asuint(materialTexBC3.SampleGrad(samplerLinearClamp, asfloat(i32.xyz), asfloat(i33.xy), asfloat(i31.xy)).x);
                    }
                  }
                  i31.xyz = asuint(mad(asfloat(i21.www), (float3(0.96, 0.96, 0.96)), (float3(0.04, 0.04, 0.04))));
                  i18.w = asuint(saturate((-asfloat(i21.w)) + 1.0));
                  i23.xyz = asuint(asfloat(i18.www) * asfloat(i23.xyz));
                } else {
                  i31.xyz = asuint(float3(0.04, 0.04, 0.04));
                }
                i24.xy = i24.zy >> (uint2(16u, 16u));
                if (i24.x != 0) {
                  i18.w = asint(i24.x) == 2 ? 0xffffffffu : 0u;
                  if (i18.w != 0) {
                    i16.w = forwardDecalConstants[i16.w].data[7].x;
                    i24.zw = uint2(dxbc_ubfe(4u, 24u, i25.z), dxbc_ubfe(12u, 12u, i25.z));
                    i18.w = asuint(1 << asint(i24.z));
                    i19.w = i25.z >> 28u;
                    i19.w = asuint(1 << asint(i19.w));
                    i21.w = i25.z & 4095u;
                    i16.w = i16.w & 1023u;
                    i32.xz = asuint(float2(i18.ww));
                    i32.y = asuint(float(i19.w));
                    i25.yz = asuint(mad(asfloat(i20.zw), asfloat(i32.zy), (float2(0.5, 0.5))));
                    i33.xy = asuint(asfloat(i32.zy) + (float2(-0.5, -0.5)));
                    i25.yz = asuint(min(asfloat(i25.yz), asfloat(i33.xy)));
                    i33.x = asuint(float(i21.w));
                    i33.y = asuint(float(i24.w));
                    i24.zw = asuint(asfloat(i25.yz) + asfloat(i33.xy));
                    i33.xy = asuint(asfloat(i24.zw) * invMaskTexSizes.xy);
                    i33.z = asuint(float(i16.w));
                    i34.xyz = asuint(asfloat(i26.zyz) * invMaskTexSizes.xyx);
                    i34.xyz = asuint(asfloat(i32.xyz) * asfloat(i34.xyz));
                    i35.xyz = asuint(asfloat(i30.zyz) * invMaskTexSizes.xyx);
                    i32.xyz = asuint(asfloat(i32.xyz) * asfloat(i35.xyz));
                    i16.w = asuint(materialTexMask.SampleGrad(samplerLinearClamp, asfloat(i33.xyz), asfloat(i34.xy), asfloat(i32.xy)).x);
                  } else {
                    i18.w = asint(i24.x) == 6 ? 0xffffffffu : 0u;
                    i16.w = asuint(i18.w ? 0 : 1.0);
                  }
                } else {
                  i16.w = asuint(1.0);
                }
                i16.w = asuint(saturate(asfloat(i16.w) * 0.7647059));
                if (i24.y != 0) {
                  i18.w = asint(i24.y) == 3 ? 0xffffffffu : 0u;
                  if (i18.w != 0) {
                    i24.xyz = uint3(dxbc_ubfe(4u, 24u, i25.x), dxbc_ubfe(12u, 12u, i25.x), dxbc_ubfe(10u, 10u, i25.w));
                    i18.w = asuint(1 << asint(i24.x));
                    i19.w = i25.x >> 28u;
                    i19.w = asuint(1 << asint(i19.w));
                    i21.w = i25.x & 4095u;
                    i25.xz = asuint(float2(i18.ww));
                    i25.y = asuint(float(i19.w));
                    i20.zw = asuint(mad(asfloat(i20.zw), asfloat(i25.xy), (float2(0.5, 0.5))));
                    i24.xw = asuint(asfloat(i25.zy) + (float2(-0.5, -0.5)));
                    i20.zw = asuint(min(asfloat(i20.zw), asfloat(i24.xw)));
                    i32.x = asuint(float(i21.w));
                    i32.yz = asuint(float2(i24.yz));
                    i20.zw = asuint(asfloat(i20.zw) + asfloat(i32.xy));
                    i32.xy = asuint(asfloat(i20.zw) * invMaskTexSizes.zw);
                    i24.xyz = asuint(asfloat(i26.xyz) * invMaskTexSizes.zwz);
                    i24.xyz = asuint(asfloat(i25.xyz) * asfloat(i24.xyz));
                    i26.xyz = asuint(asfloat(i30.xyz) * invMaskTexSizes.zwz);
                    i25.xyz = asuint(asfloat(i25.xyz) * asfloat(i26.xyz));
                    i24.xyz = asuint(materialTexBC7linear.SampleGrad(samplerLinearClamp, asfloat(i32.xyz), asfloat(i24.xy), asfloat(i25.xy)).xyz);
                  } else {
                    i24.xyz = asuint(float3(0.5, 0.5, 1.0));
                  }
                  i20.zw = asuint(mad(asfloat(i24.xy), (float2(1.9921875, 1.9921875)), (float2(-1.0, -1.0))));
                  i18.w = asuint(dot(asfloat(i20.zw), asfloat(i20.zw)));
                  i18.w = asuint((-asfloat(i18.w)) + 1.0);
                  i18.w = asuint(max(asfloat(i18.w), 0));
                  i18.w = asuint(sqrt(asfloat(i18.w)));
                  i19.w = asuint(asfloat(i24.z) * asfloat(i24.z));
                  i19.w = asuint(asfloat(i19.w) * 0.33333334);
                  i19.w = asuint(min(asfloat(i19.w), 1.0));
                  i21.w = asuint(dot(asfloat(i29.xyz), asfloat(i29.xyz)));
                  i21.w = asuint(rsqrt(asfloat(i21.w)));
                  i24.xyz = asuint(asfloat(i21.www) * asfloat(i29.xyz));
                  i21.w = asuint(dot(-asfloat(i28.xyz), -asfloat(i28.xyz)));
                  i21.w = asuint(rsqrt(asfloat(i21.w)));
                  i25.xyz = asuint(asfloat(i21.www) * (-asfloat(i28.xyz)));
                  i26.xyz = asuint(asfloat(i3.yyy) * asfloat(i27.xyz));
                  i24.xyz = asuint(asfloat(i3.yyy) * asfloat(i24.xyz));
                  i25.xyz = asuint(asfloat(i3.yyy) * asfloat(i25.xyz));
                  i21.w = asuint(asfloat(i16.w) * (-17.0));
                  i21.w = asuint(exp2(asfloat(i21.w)));
                  i19.w = asuint(asfloat(i19.w) + asfloat(i21.w));
                  i19.w = asuint(log2(asfloat(i19.w)));
                  i19.w = asuint(asfloat(i19.w) * (-0.05882353));
                  i16.w = asuint(max(asfloat(i19.w), 0));
                  i25.xyz = asuint(asfloat(i20.www) * asfloat(i25.xyz));
                  i24.xyz = asuint(mad(asfloat(i24.xyz), asfloat(i20.zzz), asfloat(i25.xyz)));
                  i24.xyz = asuint(mad(asfloat(i26.xyz), asfloat(i18.www), asfloat(i24.xyz)));
                  i18.w = asuint(dot(asfloat(i24.xyz), asfloat(i24.xyz)));
                  i18.w = asuint(rsqrt(asfloat(i18.w)));
                  i24.xyz = asuint(asfloat(i18.www) * asfloat(i24.xyz));
                  i18.w = asuint((-asfloat(i17.w)) + 1.0);
                  i25.xyz = asuint(asfloat(i18.www) * asfloat(i21.xyz));
                  i21.xyz = asuint(mad(asfloat(i24.xyz), asfloat(i17.www), asfloat(i25.xyz)));
                }
                i18.w = asuint((-asfloat(i17.w)) + 1.0);
                i24.xyz = asuint(asfloat(i13.xyz) * asfloat(i18.www));
                i13.xyz = asuint(mad(asfloat(i23.xyz), asfloat(i17.www), asfloat(i24.xyz)));
                i23.xyz = asuint(asfloat(i18.www) * asfloat(i22.xyz));
                i22.xyz = asuint(mad(asfloat(i31.xyz), asfloat(i17.www), asfloat(i23.xyz)));
                i19.w = asuint(asfloat(i14.w) * asfloat(i18.w));
                i14.z = asuint(mad(asfloat(i14.z), asfloat(i18.w), asfloat(i17.w)));
                i14.w = asuint(mad(asfloat(i16.w), asfloat(i17.w), asfloat(i19.w)));
              }
            }
          }
        }
      }
      i17.xyz = i13.xyz;
      i18.xyz = i21.xyz;
      i19.xyz = i22.xyz;
      i20.xy = i14.zw;
      i11.w = asuint(asint(i11.w) + 32);
    }
    i9.xzw = i17.xyz;
    i15.xyz = i18.xyz;
    i16.xyz = i19.xyz;
    i14.xy = i20.xy;
  }
  i14.x = asuint(saturate(asfloat(i14.x)));
  i3.y = asuint((-asfloat(i14.x)) + 1.0);
  i0.xyz = asuint(mad(asfloat(i0.xyz), asfloat(i3.yyy), asfloat(i9.xzw)));
  i0.w = asuint(mad(asfloat(i0.w), asfloat(i3.y), asfloat(i14.x)));
  i2.yzw = asuint(mad(asfloat(i2.yzw), asfloat(i3.yyy), asfloat(i15.xyz)));
  i4.w = asuint(dot(asfloat(i2.yzw), asfloat(i2.yzw)));
  i4.w = asuint(rsqrt(asfloat(i4.w)));
  r7.xyz = asfloat(i2.yzw) * asfloat(i4.www);
  i2.y = asuint(mad(asfloat(i2.x), asfloat(i3.y), asfloat(i14.y)));
  i1.yzw = asuint(mad(asfloat(i1.yzw), asfloat(i3.yyy), asfloat(i16.xyz)));
  i2.z = asuint(dot(-in_OFFPOSITION0.xyz, -in_OFFPOSITION0.xyz));
  i2.z = asuint(rsqrt(asfloat(i2.z)));
  r8.xyz = asfloat(i2.zzz) * (-in_OFFPOSITION0.xyz);
  i2.w = asuint(dot(r8.xyz, asfloat(i4.xyz)));
  i4.x = asuint(dot(r8.xyz, float3(asfloat(i5.x), r5.y, asfloat(i5.z))));
  i4.y = asuint(dot(r8.xyz, float3(r6.x, asfloat(i6.y), asfloat(i6.z))));
  i4.z = 0 < asfloat(i2.w) ? 0xffffffffu : 0u;
  i4.xy = asuint((-asfloat(i4.xy)) / asfloat(i2.ww));
  i4.xy = i4.xy & i4.zz;
  i4.z = asuint(layerDepth + 1e-05);
  i4.xy = asuint(mad(asfloat(i4.xy), asfloat(i4.zz), in_TEXCOORD0.xy));
  i4.xyzw = asuint(emissiveMap.Sample(colorSampler, asfloat(i4.xy)).xyzw);
  i4.xyz = asuint(asfloat(i4.xyz) * emissiveTint1.xyz);
  i2.w = asuint(saturate(asfloat(i2.w)));
  i5.x = asuint(log2(asfloat(i2.w)));
  i5.x = asuint(asfloat(i5.x) * emissiveFalloffPower);
  i5.x = asuint(exp2(asfloat(i5.x)));
  i2.w = asuint((-asfloat(i2.w)) + 1.0);
  i2.w = asuint(log2(asfloat(i2.w)));
  i2.w = asuint(asfloat(i2.w) * emissiveFalloffPower);
  i2.w = asuint(exp2(asfloat(i2.w)));
  i2.w = ((invertFalloff ? 0xffffffffu : 0u)) ? i2.w : i5.x;
  i5.x = emissiveFalloffPower == 0 ? 0xffffffffu : 0u;
  i2.w = i5.x ? asuint(1.0) : i2.w;
  i4.w = asuint(asfloat(i4.w) * hdrScale);
  i2.w = asuint(asfloat(i2.w) * asfloat(i4.w));
  i2.w = asuint(asfloat(i3.y) * asfloat(i2.w));
  i4.xyz = asuint(asfloat(i2.www) * asfloat(i4.xyz));
  i2.w = asint(isDepthHack) != 0 ? 0xffffffffu : 0u;
  {
    float2 dxbc_v = float2(i3.wz);
    r5.y = dxbc_v.y;
    i5.x = asuint(dxbc_v.x);
  }
  i3.y = asuint(dot(float2(r5.y, asfloat(i5.x)), float2(0.06711056, 0.00583715)));
  i3.y = asuint(frac(asfloat(i3.y)));
  i3.xy = asuint(asfloat(i3.xy) * (float2(0.0078125, 52.982918)));
  i3.y = asuint(frac(asfloat(i3.y)));
  i3.y = asuint(mad(asfloat(i3.y), 6.2831855, gameTick.w));
  r6.x = sin(asfloat(i3.y));
  i9.x = asuint(cos(asfloat(i3.y)));
  i3.y = asuint(dot(float2(asfloat(i5.x), r5.y), float2(0.06711056, 0.00583715)));
  i3.y = asuint(frac(asfloat(i3.y)));
  i3.y = asuint(asfloat(i3.y) * 52.982918);
  i3.y = asuint(frac(asfloat(i3.y)));
  i3.y = asuint(mad(asfloat(i3.y), 6.2831855, gameTick.w));
  i5.x = asuint(sin(asfloat(i3.y)));
  r10.x = cos(asfloat(i3.y));
  i2.x = asuint(saturate(dot(r7.xyz, r8.xyz)));
  i3.y = asuint(dot(-r8.xyz, r7.xyz));
  i3.y = asuint(asfloat(i3.y) + asfloat(i3.y));
  i11.xyz = asuint(mad(r7.xyz, (-asfloat(i3.yyy)), (-r8.xyz)));
  i3.y = asuint(asfloat(i2.y) * 17.0);
  i3.y = asuint(exp2(asfloat(i3.y)));
  i3.y = asuint(asfloat(i3.y) + 2.0);
  i3.y = asuint(2.0 / asfloat(i3.y));
  r5.y = sqrt(asfloat(i3.y));
  i5.z = asuint((-asfloat(i2.y)) + 1.0);
  i5.w = asuint(asfloat(i5.z) * 5.0);
  i6.z = asuint(mad(asfloat(i5.z), 5.0, (-2.5)));
  i6.z = asuint(saturate(asfloat(i6.z) * 0.4));
  i6.z = asuint(asfloat(i6.z) * 100.0);
  i10.yz = asuint(mad((-asfloat(i5.zz)), (float2(10.0, 5.0)), (float2(6.85741, 7.085))));
  i6.w = asuint(exp2(asfloat(i10.y)));
  i6.w = asuint(asfloat(i2.x) * asfloat(i6.w));
  i6.w = asuint(asfloat(i6.w) * 9.13681);
  i8.w = asuint(asfloat(i5.z) * asfloat(i5.w));
  i8.w = asuint(mad((-asfloat(i8.w)), 2.015905, asfloat(i10.z)));
  i8.w = asuint(exp2(asfloat(i8.w)));
  i8.w = asuint(asfloat(i2.x) * asfloat(i8.w));
  i8.w = asuint(asfloat(i8.w) * 9.70809);
  i6.w = asuint(max(asfloat(i6.w), asfloat(i8.w)));
  i6.w = asuint(max(asfloat(i6.w), 1.26816));
  i8.w = asuint(asint(numRefProbes) + (-asint(numOverrideProbes)));
  i3.x = asuint(min(asfloat(i3.x), 15.0));
  i3.x = uint(asfloat(i3.x));
  i12.xy = i3.zw >> (uint2(6u, 6u));
  i12.z = asuint(asint(i3.x) << 4);
  i3.x = i8.w & 0xffffffe0u;
  i3.z = asuint((-asint(i3.x)) + asint(i8.w));
  i3.w = numRefProbes & 0xffffffe0u;
  i9.w = asuint((-asint(i3.w)) + asint(numRefProbes));
  i13.xy = asuint(float2(0, 0));
  i14.w = asuint(0);
  i15.yz = asuint(float2(0, 1.0));
  i16.xy = asuint(float2(0, 0));
  i17.x = asuint(1.0);
  i18.xy = asuint(float2(0, 0));
  i19.xy = asuint(float2(0, 0));
  i20.xyzw = asuint(float4(0, 0, 0, 0));
  i21.yzw = asuint(float3(0, 0, 0));
  i10.y = i3.x;
  while (true) {
    i10.z = i10.y >= numRefProbes ? 0xffffffffu : 0u;
    if (i10.z != 0) break;
    i13.z = i10.y >> 5u;
    i14.xyz = asuint(asint(i12.xyz) + asint(i13.xyz));
    i10.z = visibleProbes.Load(asint(i14.xyzw));
    i10.w = asint(i3.x) == asint(i10.y) ? 0xffffffffu : 0u;
    i12.w = dxbc_bfi(i3.z, 0u, 0u, i10.z);
    i10.z = i10.w ? i12.w : i10.z;
    i10.w = asint(i3.w) == asint(i10.y) ? 0xffffffffu : 0u;
    i12.w = dxbc_ubfe(i9.w, 0u, i10.z);
    i10.z = i10.w ? i12.w : i10.z;
    i10.w = asuint(asint(i10.y) + asint(numLights));
    i22.xyzw = i20.xyzw;
    i23.xyz = i21.yzw;
    i12.w = i10.z;
    while (true) {
      if (i12.w == 0) break;
      i13.z = firstbitlow(i12.w);
      i13.w = asuint(1 << asint(i13.z));
      i14.x = i12.w & i13.w;
      if (i14.x != 0) {
        i12.w = i12.w ^ i13.w;
        i13.w = asuint(asint(i10.w) + asint(i13.z));
        i24.xyzw = gCullConstants[i13.w].data[0].xyzw;
        i14.xy = gCullConstants[i13.w].data[1].xy;
        i24.xyz = asuint(asfloat(i24.xyz) + (-in_OFFPOSITION0.xyz));
        i14.z = i24.w;
        i14.xyz = abs(asfloat(i24.xyz)) < asfloat(i14.zxy) ? 0xffffffffu : 0u;
        i13.w = i14.y & i14.x;
        i13.w = i14.z & i13.w;
        if (i13.w != 0) {
          i13.z = asuint(asint(i10.y) + asint(i13.z));
          i24.xyzw = refProbeConstants[i13.z].data[0].wxyz;
          i14.xy = refProbeConstants[i13.z].data[6].xy;
          i25.xyzw = uint4(refProbeConstants[i13.z].data[7].w, refProbeConstants[i13.z].data[8].x, refProbeConstants[i13.z].data[7].y, refProbeConstants[i13.z].data[7].z);
          i26.xyz = asuint((-asfloat(i24.yzw)) + in_OFFPOSITION0.xyz);
          i13.w = i25.w & 65535u;
          i14.z = dxbc_ubfe(6u, 25u, i25.w);
          i27.xyzw = refProbeAttenuationConstants[i13.w].data[0].xyzw;
          i28.xyzw = refProbeAttenuationConstants[i13.w].data[1].xyzw;
          i29.xyzw = refProbeAttenuationConstants[i13.w].data[2].xyzw;
          i30.xyzw = refProbeAttenuationConstants[i13.w].data[3].xyzw;
          i31.xyzw = refProbeAttenuationConstants[i13.w].data[4].xyzw;
          i32.xyzw = refProbeAttenuationConstants[i13.w].data[5].xyzw;
          i15.w = asuint(dot(asfloat(i27.xyz), asfloat(i26.xyz)));
          i15.w = asuint(saturate(asfloat(i27.w) + asfloat(i15.w)));
          i16.w = asuint(dot(asfloat(i28.xyz), asfloat(i26.xyz)));
          i16.w = asuint(saturate(asfloat(i28.w) + asfloat(i16.w)));
          i15.w = asuint(asfloat(i15.w) * asfloat(i16.w));
          i16.w = asuint(dot(asfloat(i29.xyz), asfloat(i26.xyz)));
          i16.w = asuint(saturate(asfloat(i29.w) + asfloat(i16.w)));
          i15.w = asuint(asfloat(i15.w) * asfloat(i16.w));
          i16.w = asuint(dot(asfloat(i30.xyz), asfloat(i26.xyz)));
          i16.w = asuint(saturate(asfloat(i30.w) + asfloat(i16.w)));
          i15.w = asuint(asfloat(i15.w) * asfloat(i16.w));
          i16.w = asuint(dot(asfloat(i31.xyz), asfloat(i26.xyz)));
          i16.w = asuint(saturate(asfloat(i31.w) + asfloat(i16.w)));
          i15.w = asuint(asfloat(i15.w) * asfloat(i16.w));
          i16.w = asuint(dot(asfloat(i32.xyz), asfloat(i26.xyz)));
          i16.w = asuint(saturate(asfloat(i32.w) + asfloat(i16.w)));
          i15.x = asuint(asfloat(i15.w) * asfloat(i16.w));
          i15.w = i14.x & 1u;
          i15.xw = i15.ww ? i15.xy : i15.zx;
          i16.w = i14.x;
          i27.xy = i15.xw;
          i17.z = 1u;
          while (true) {
            i17.w = asint(i17.z) >= asint(i14.z) ? 0xffffffffu : 0u;
            if (i17.w != 0) break;
            i17.w = asuint(asint(i13.w) + asint(i17.z));
            i28.xyzw = refProbeAttenuationConstants[i17.w].data[0].xyzw;
            i29.xyzw = refProbeAttenuationConstants[i17.w].data[1].xyzw;
            i30.xyzw = refProbeAttenuationConstants[i17.w].data[2].xyzw;
            i31.xyzw = refProbeAttenuationConstants[i17.w].data[3].xyzw;
            i32.xyzw = refProbeAttenuationConstants[i17.w].data[4].xyzw;
            i33.xyzw = refProbeAttenuationConstants[i17.w].data[5].xyzw;
            i17.w = asuint(dot(asfloat(i28.xyz), asfloat(i26.xyz)));
            i17.w = asuint(saturate(asfloat(i28.w) + asfloat(i17.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i27.x));
            i18.w = asuint(dot(asfloat(i29.xyz), asfloat(i26.xyz)));
            i18.w = asuint(saturate(asfloat(i29.w) + asfloat(i18.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i18.w));
            i18.w = asuint(dot(asfloat(i30.xyz), asfloat(i26.xyz)));
            i18.w = asuint(saturate(asfloat(i30.w) + asfloat(i18.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i18.w));
            i18.w = asuint(dot(asfloat(i31.xyz), asfloat(i26.xyz)));
            i18.w = asuint(saturate(asfloat(i31.w) + asfloat(i18.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i18.w));
            i18.w = asuint(dot(asfloat(i32.xyz), asfloat(i26.xyz)));
            i18.w = asuint(saturate(asfloat(i32.w) + asfloat(i18.w)));
            i17.w = asuint(asfloat(i17.w) * asfloat(i18.w));
            i18.w = asuint(dot(asfloat(i33.xyz), asfloat(i26.xyz)));
            i18.w = asuint(saturate(asfloat(i33.w) + asfloat(i18.w)));
            i27.x = asuint(asfloat(i17.w) * asfloat(i18.w));
            i19.w = i16.w >> 2u;
            i24.w = dxbc_ubfe(1u, 2u, i16.w);
            i26.w = i19.w & 2u;
            i27.z = asuint(max(asfloat(i27.x), asfloat(i27.y)));
            i17.w = asuint(mad((-asfloat(i17.w)), asfloat(i18.w), 1.0));
            i17.w = asuint(asfloat(i17.w) * asfloat(i27.y));
            i17.y = i26.w ? i17.w : i27.z;
            i27.xy = i24.ww ? i27.xy : i17.xy;
            i17.z = asuint(asint(i17.z) + 1);
            i16.w = i19.w;
          }
          i27.y = asuint(saturate(asfloat(i27.y)));
          i13.w = asuint(asfloat(i14.y) * asfloat(i27.y));
          i14.x = 0 < asfloat(i13.w) ? 0xffffffffu : 0u;
          if (i14.x != 0) {
            i28.xyzw = refProbeConstants[i13.z].data[1].xyzw;
            i29.xyzw = refProbeConstants[i13.z].data[2].yxwz;
            i30.xyzw = refProbeConstants[i13.z].data[3].xyzw;
            i31.xyzw = refProbeConstants[i13.z].data[4].zwxy;
            i32.xyzw = refProbeConstants[i13.z].data[5].xyzw;
            i33.xyzw = uint4(refProbeConstants[i13.z].data[8].w, refProbeConstants[i13.z].data[9].x, refProbeConstants[i13.z].data[8].y, refProbeConstants[i13.z].data[8].z);
            i34.xyzw = uint4(refProbeConstants[i13.z].data[9].w, refProbeConstants[i13.z].data[10].x, refProbeConstants[i13.z].data[9].y, refProbeConstants[i13.z].data[9].z);
            i35.xyzw = uint4(refProbeConstants[i13.z].data[10].w, refProbeConstants[i13.z].data[11].x, refProbeConstants[i13.z].data[10].y, refProbeConstants[i13.z].data[10].z);
            i36.xyzw = uint4(refProbeConstants[i13.z].data[11].w, refProbeConstants[i13.z].data[12].x, refProbeConstants[i13.z].data[11].y, refProbeConstants[i13.z].data[11].z);
            i37.xyzw = uint4(refProbeConstants[i13.z].data[12].y, refProbeConstants[i13.z].data[12].z, refProbeConstants[i13.z].data[12].w, refProbeConstants[i13.z].data[13].x);
            i38.xy = refProbeConstants[i13.z].data[13].yz;
            i23.z = asuint(mad(asfloat(i27.y), asfloat(i14.y), asfloat(i23.z)));
            i13.z = asuint(asfloat(i25.z) * asfloat(i13.w));
            i25.z = i33.z;
            i13.w = asuint(dot(asfloat(i11.xyz), asfloat(i25.xyz)));
            i14.x = asuint(dot(asfloat(i26.xyz), asfloat(i25.xyz)));
            i14.x = asuint((-asfloat(i33.w)) + asfloat(i14.x));
            i14.y = asfloat(i14.x) >= 0 ? 0xffffffffu : 0u;
            i14.x = asuint(max(asfloat(i6.z), abs(asfloat(i14.x))));
            i14.x = i14.y ? i14.x : asuint(-asfloat(i14.x));
            i13.w = asuint(max((-asfloat(i13.w)), 1e-07));
            i13.w = asuint(asfloat(i14.x) / asfloat(i13.w));
            i13.w = asuint(min(abs(asfloat(i13.w)), 131072.0));
            i33.z = i34.z;
            i14.x = asuint(dot(asfloat(i11.xyz), asfloat(i33.xyz)));
            i14.y = asuint(dot(asfloat(i26.xyz), asfloat(i33.xyz)));
            i14.y = asuint((-asfloat(i34.w)) + asfloat(i14.y));
            i14.z = asfloat(i14.y) >= 0 ? 0xffffffffu : 0u;
            i14.y = asuint(max(asfloat(i6.z), abs(asfloat(i14.y))));
            i14.y = i14.z ? i14.y : asuint(-asfloat(i14.y));
            i14.x = asuint(max((-asfloat(i14.x)), 1e-07));
            i14.x = asuint(asfloat(i14.y) / asfloat(i14.x));
            i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.x))));
            i34.z = i35.z;
            i14.x = asuint(dot(asfloat(i11.xyz), asfloat(i34.xyz)));
            i14.y = asuint(dot(asfloat(i26.xyz), asfloat(i34.xyz)));
            i14.y = asuint((-asfloat(i35.w)) + asfloat(i14.y));
            i14.z = asfloat(i14.y) >= 0 ? 0xffffffffu : 0u;
            i14.y = asuint(max(asfloat(i6.z), abs(asfloat(i14.y))));
            i14.y = i14.z ? i14.y : asuint(-asfloat(i14.y));
            i14.x = asuint(max((-asfloat(i14.x)), 1e-07));
            i14.x = asuint(asfloat(i14.y) / asfloat(i14.x));
            i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.x))));
            i35.z = i36.z;
            i14.x = asuint(dot(asfloat(i11.xyz), asfloat(i35.xyz)));
            i14.y = asuint(dot(asfloat(i26.xyz), asfloat(i35.xyz)));
            i14.y = asuint((-asfloat(i36.w)) + asfloat(i14.y));
            i14.z = asfloat(i14.y) >= 0 ? 0xffffffffu : 0u;
            i14.y = asuint(max(asfloat(i6.z), abs(asfloat(i14.y))));
            i14.y = i14.z ? i14.y : asuint(-asfloat(i14.y));
            i14.x = asuint(max((-asfloat(i14.x)), 1e-07));
            i14.x = asuint(asfloat(i14.y) / asfloat(i14.x));
            i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.x))));
            i36.z = i37.x;
            i14.x = asuint(dot(asfloat(i11.xyz), asfloat(i36.xyz)));
            i14.y = asuint(dot(asfloat(i26.xyz), asfloat(i36.xyz)));
            i14.y = asuint((-asfloat(i37.y)) + asfloat(i14.y));
            i14.z = asfloat(i14.y) >= 0 ? 0xffffffffu : 0u;
            i14.y = asuint(max(asfloat(i6.z), abs(asfloat(i14.y))));
            i14.y = i14.z ? i14.y : asuint(-asfloat(i14.y));
            i14.x = asuint(max((-asfloat(i14.x)), 1e-07));
            i14.x = asuint(asfloat(i14.y) / asfloat(i14.x));
            i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.x))));
            i38.zw = i37.zw;
            i14.x = asuint(dot(asfloat(i11.zxy), asfloat(i38.xzw)));
            i14.y = asuint(dot(asfloat(i26.zxy), asfloat(i38.xzw)));
            i14.y = asuint((-asfloat(i38.y)) + asfloat(i14.y));
            i14.z = asfloat(i14.y) >= 0 ? 0xffffffffu : 0u;
            i14.y = asuint(max(asfloat(i6.z), abs(asfloat(i14.y))));
            i14.y = i14.z ? i14.y : asuint(-asfloat(i14.y));
            i14.x = asuint(max((-asfloat(i14.x)), 1e-07));
            i14.x = asuint(asfloat(i14.y) / asfloat(i14.x));
            i13.w = asuint(min(asfloat(i13.w), abs(asfloat(i14.x))));
            i14.x = i30.w;
            i14.yz = i31.zw;
            i14.xyz = asuint(asfloat(i26.xyz) + asfloat(i14.xyz));
            i14.xyz = asuint(mad(asfloat(i11.xyz), asfloat(i13.www), asfloat(i14.xyz)));
            i15.x = asuint(dot(asfloat(i14.xyz), asfloat(i14.xyz)));
            i15.x = asuint(sqrt(asfloat(i15.x)));
            i13.w = asuint(asfloat(i13.w) / asfloat(i15.x));
            i13.w = asuint(asfloat(i13.w) + asfloat(i13.w));
            i13.w = asuint(sqrt(asfloat(i13.w)));
            i13.w = asuint(mad(asfloat(i5.z), 5.0, asfloat(i13.w)));
            i13.w = asuint(asfloat(i13.w) + (-0.8448));
            i24.y = i28.z;
            i24.z = i29.x;
            i33.x = asuint(dot(asfloat(i14.xyz), asfloat(i24.xyz)));
            i25.xy = i28.xw;
            i25.z = i29.w;
            i33.y = asuint(dot(asfloat(i14.xyz), asfloat(i25.xyz)));
            i29.x = i28.y;
            i33.z = asuint(dot(asfloat(i14.xyz), asfloat(i29.xyz)));
            i14.x = dxbc_ubfe(9u, 16u, i25.w);
            i33.w = asuint(float(i14.x));
            i14.xyz = asuint(gReflectionProbeArray.SampleLevel(samplerLinear, asfloat(i33.xyzw), asfloat(i13.w)).xyz);
            i28.x = asuint(dot(asfloat(i26.xyz), asfloat(i24.xyz)));
            i28.y = asuint(dot(asfloat(i26.xyz), asfloat(i25.xyz)));
            i28.z = asuint(dot(asfloat(i26.xyz), asfloat(i29.xyz)));
            i17.yzw = asuint(saturate(mad(asfloat(i28.xyz), asfloat(i30.xyz), (float3(0.5, 0.5, 0.5)))));
            i31.z = i32.x;
            i17.yzw = asuint(mad(asfloat(i17.yzw), asfloat(i31.xyz), asfloat(i32.yzw)));
            i33.x = asuint(dot(r7.xyz, asfloat(i24.xyz)));
            i33.y = asuint(dot(r7.xyz, asfloat(i25.xyz)));
            i33.z = asuint(dot(r7.xyz, asfloat(i29.xyz)));
            i24.xyz = (float3(0, 0, 0)) < asfloat(i33.xyz) ? 0xffffffffu : 0u;
            i16.z = asuint(i24.x ? 0 : 0.5);
            i25.xyz = asuint(asfloat(i16.xyz) + asfloat(i17.yzw));
            i25.xyz = asuint(gProbeXArray.SampleLevel(samplerLinearClamp, asfloat(i25.xyz), 0).xyz);
            i26.xyz = asuint(asfloat(i33.xyz) * asfloat(i33.xyz));
            i26.xyz = asuint(asfloat(i13.zzz) * asfloat(i26.xyz));
            i18.z = asuint(i24.y ? 0 : 0.5);
            i24.xyw = asuint(asfloat(i17.yzw) + asfloat(i18.xyz));
            i24.xyw = asuint(gProbeYArray.SampleLevel(samplerLinearClamp, asfloat(i24.xyw), 0).xyz);
            i24.xyw = asuint(asfloat(i26.yyy) * asfloat(i24.xyw));
            i24.xyw = asuint(mad(asfloat(i25.xyz), asfloat(i26.xxx), asfloat(i24.xyw)));
            i19.z = asuint(i24.z ? 0 : 0.5);
            i17.yzw = asuint(asfloat(i17.yzw) + asfloat(i19.xyz));
            i17.yzw = asuint(gProbeZArray.SampleLevel(samplerLinearClamp, asfloat(i17.yzw), 0).xyz);
            i17.yzw = asuint(mad(asfloat(i17.yzw), asfloat(i26.zzz), asfloat(i24.xyw)));
            i24.xyz = asuint(gReflectionProbeArray.SampleLevel(samplerLinear, asfloat(i33.xyzw), 6.0).xyz);
            i25.xyz = asuint(asfloat(i17.yzw) * asfloat(i24.xyz));
            i13.w = asuint(dot(asfloat(i25.xyz), float3(0.2126, 0.7152, 0.0722)));
            i22.xyz = asuint(mad(asfloat(i17.yzw), asfloat(i24.xyz), asfloat(i22.xyz)));
            i15.x = asuint(asfloat(i6.w) * asfloat(i13.w));
            i14.xyz = asuint(asfloat(i13.zzz) * asfloat(i14.xyz));
            i13.z = asuint(dot(asfloat(i14.xyz), float3(0.2126, 0.7152, 0.0722)));
            i13.z = asuint(mad(asfloat(i6.w), asfloat(i13.w), asfloat(i13.z)));
            i13.z = asuint(asfloat(i15.x) / asfloat(i13.z));
            i24.x = i22.w;
            i24.yz = i23.xy;
            i23.xyw = asuint(mad(asfloat(i14.yzx), asfloat(i13.zzz), asfloat(i24.yzx)));
            i22.w = i23.w;
          }
        }
      }
    }
    i20.xyzw = i22.xyzw;
    i21.yzw = i23.xyz;
    i10.y = asuint(asint(i10.y) + 32);
  }
  i3.w = asfloat(i21.w) < 1.0 ? 0xffffffffu : 0u;
  if (i3.w != 0) {
    i13.xy = asuint(float2(0, 0));
    i14.w = asuint(0);
    i15.yz = asuint(float2(0, 1.0));
    i16.xy = asuint(float2(0, 0));
    i17.x = asuint(1.0);
    i18.xy = asuint(float2(0, 0));
    i19.xy = asuint(float2(0, 0));
    i22.x = i20.w;
    i22.yzw = i21.yzw;
    i10.yzw = i20.xyz;
    i3.w = i21.w;
    i9.w = asuint(0);
    while (true) {
      i12.w = i9.w >= i8.w ? 0xffffffffu : 0u;
      if (i12.w != 0) break;
      i13.z = i9.w >> 5u;
      i14.xyz = asuint(asint(i12.xyz) + asint(i13.xyz));
      i12.w = visibleProbes.Load(asint(i14.xyzw));
      i13.z = asint(i3.x) == asint(i9.w) ? 0xffffffffu : 0u;
      i13.w = dxbc_ubfe(i3.z, 0u, i12.w);
      i12.w = i13.z ? i13.w : i12.w;
      i13.z = asuint(asint(i9.w) + asint(numLights));
      i23.xyzw = i22.xyzw;
      i14.xyz = i10.yzw;
      i13.w = i3.w;
      i15.w = i12.w;
      while (true) {
        if (i15.w == 0) break;
        i16.w = firstbitlow(i15.w);
        i17.z = asuint(1 << asint(i16.w));
        i17.w = i15.w & i17.z;
        if (i17.w != 0) {
          i15.w = i15.w ^ i17.z;
          i17.z = asuint(asint(i13.z) + asint(i16.w));
          i24.xyzw = gCullConstants[i17.z].data[0].xyzw;
          i25.xy = gCullConstants[i17.z].data[1].xy;
          i24.xyz = asuint(asfloat(i24.xyz) + (-in_OFFPOSITION0.xyz));
          i25.z = i24.w;
          i24.xyz = abs(asfloat(i24.xyz)) < asfloat(i25.zxy) ? 0xffffffffu : 0u;
          i17.z = i24.y & i24.x;
          i17.z = i24.z & i17.z;
          if (i17.z != 0) {
            i16.w = asuint(asint(i9.w) + asint(i16.w));
            i24.xyzw = refProbeConstants[i16.w].data[0].wxyz;
            i17.zw = refProbeConstants[i16.w].data[6].xy;
            i25.xyzw = uint4(refProbeConstants[i16.w].data[7].w, refProbeConstants[i16.w].data[8].x, refProbeConstants[i16.w].data[7].y, refProbeConstants[i16.w].data[7].z);
            i26.xyz = asuint((-asfloat(i24.yzw)) + in_OFFPOSITION0.xyz);
            i18.w = i25.w & 65535u;
            i19.w = dxbc_ubfe(6u, 25u, i25.w);
            i27.xyzw = refProbeAttenuationConstants[i18.w].data[0].xyzw;
            i28.xyzw = refProbeAttenuationConstants[i18.w].data[1].xyzw;
            i29.xyzw = refProbeAttenuationConstants[i18.w].data[2].xyzw;
            i30.xyzw = refProbeAttenuationConstants[i18.w].data[3].xyzw;
            i31.xyzw = refProbeAttenuationConstants[i18.w].data[4].xyzw;
            i32.xyzw = refProbeAttenuationConstants[i18.w].data[5].xyzw;
            i24.w = asuint(dot(asfloat(i27.xyz), asfloat(i26.xyz)));
            i24.w = asuint(saturate(asfloat(i27.w) + asfloat(i24.w)));
            i26.w = asuint(dot(asfloat(i28.xyz), asfloat(i26.xyz)));
            i26.w = asuint(saturate(asfloat(i28.w) + asfloat(i26.w)));
            i24.w = asuint(asfloat(i24.w) * asfloat(i26.w));
            i26.w = asuint(dot(asfloat(i29.xyz), asfloat(i26.xyz)));
            i26.w = asuint(saturate(asfloat(i29.w) + asfloat(i26.w)));
            i24.w = asuint(asfloat(i24.w) * asfloat(i26.w));
            i26.w = asuint(dot(asfloat(i30.xyz), asfloat(i26.xyz)));
            i26.w = asuint(saturate(asfloat(i30.w) + asfloat(i26.w)));
            i24.w = asuint(asfloat(i24.w) * asfloat(i26.w));
            i26.w = asuint(dot(asfloat(i31.xyz), asfloat(i26.xyz)));
            i26.w = asuint(saturate(asfloat(i31.w) + asfloat(i26.w)));
            i24.w = asuint(asfloat(i24.w) * asfloat(i26.w));
            i26.w = asuint(dot(asfloat(i32.xyz), asfloat(i26.xyz)));
            i26.w = asuint(saturate(asfloat(i32.w) + asfloat(i26.w)));
            i15.x = asuint(asfloat(i24.w) * asfloat(i26.w));
            i24.w = i17.z & 1u;
            i27.xy = i24.ww ? i15.xy : i15.zx;
            i15.x = i17.z;
            i28.xy = i27.xy;
            i24.w = 1u;
            while (true) {
              i26.w = asint(i24.w) >= asint(i19.w) ? 0xffffffffu : 0u;
              if (i26.w != 0) break;
              i26.w = asuint(asint(i18.w) + asint(i24.w));
              i29.xyzw = refProbeAttenuationConstants[i26.w].data[0].xyzw;
              i30.xyzw = refProbeAttenuationConstants[i26.w].data[1].xyzw;
              i31.xyzw = refProbeAttenuationConstants[i26.w].data[2].xyzw;
              i32.xyzw = refProbeAttenuationConstants[i26.w].data[3].xyzw;
              i33.xyzw = refProbeAttenuationConstants[i26.w].data[4].xyzw;
              i34.xyzw = refProbeAttenuationConstants[i26.w].data[5].xyzw;
              i26.w = asuint(dot(asfloat(i29.xyz), asfloat(i26.xyz)));
              i26.w = asuint(saturate(asfloat(i29.w) + asfloat(i26.w)));
              i26.w = asuint(asfloat(i26.w) * asfloat(i28.x));
              i27.z = asuint(dot(asfloat(i30.xyz), asfloat(i26.xyz)));
              i27.z = asuint(saturate(asfloat(i30.w) + asfloat(i27.z)));
              i26.w = asuint(asfloat(i26.w) * asfloat(i27.z));
              i27.z = asuint(dot(asfloat(i31.xyz), asfloat(i26.xyz)));
              i27.z = asuint(saturate(asfloat(i31.w) + asfloat(i27.z)));
              i26.w = asuint(asfloat(i26.w) * asfloat(i27.z));
              i27.z = asuint(dot(asfloat(i32.xyz), asfloat(i26.xyz)));
              i27.z = asuint(saturate(asfloat(i32.w) + asfloat(i27.z)));
              i26.w = asuint(asfloat(i26.w) * asfloat(i27.z));
              i27.z = asuint(dot(asfloat(i33.xyz), asfloat(i26.xyz)));
              i27.z = asuint(saturate(asfloat(i33.w) + asfloat(i27.z)));
              i26.w = asuint(asfloat(i26.w) * asfloat(i27.z));
              i27.z = asuint(dot(asfloat(i34.xyz), asfloat(i26.xyz)));
              i27.z = asuint(saturate(asfloat(i34.w) + asfloat(i27.z)));
              i28.x = asuint(asfloat(i26.w) * asfloat(i27.z));
              i27.w = i15.x >> 2u;
              i28.z = dxbc_ubfe(1u, 2u, i15.x);
              i28.w = i27.w & 2u;
              i29.x = asuint(max(asfloat(i28.x), asfloat(i28.y)));
              i26.w = asuint(mad((-asfloat(i26.w)), asfloat(i27.z), 1.0));
              i26.w = asuint(asfloat(i26.w) * asfloat(i28.y));
              i17.y = i28.w ? i26.w : i29.x;
              i28.xy = i28.zz ? i28.xy : i17.xy;
              i24.w = asuint(asint(i24.w) + 1);
              i15.x = i27.w;
            }
            i15.x = asuint(saturate((-asfloat(i13.w)) + asfloat(i28.y)));
            i17.y = asuint(asfloat(i17.w) * asfloat(i15.x));
            i17.z = 0 < asfloat(i17.y) ? 0xffffffffu : 0u;
            if (i17.z != 0) {
              i27.xyzw = refProbeConstants[i16.w].data[1].xyzw;
              i29.xyzw = refProbeConstants[i16.w].data[2].yxwz;
              i30.xyzw = refProbeConstants[i16.w].data[3].xyzw;
              i31.xyzw = refProbeConstants[i16.w].data[4].zwxy;
              i32.xyzw = refProbeConstants[i16.w].data[5].xyzw;
              i33.xyzw = uint4(refProbeConstants[i16.w].data[8].w, refProbeConstants[i16.w].data[9].x, refProbeConstants[i16.w].data[8].y, refProbeConstants[i16.w].data[8].z);
              i34.xyzw = uint4(refProbeConstants[i16.w].data[9].w, refProbeConstants[i16.w].data[10].x, refProbeConstants[i16.w].data[9].y, refProbeConstants[i16.w].data[9].z);
              i35.xyzw = uint4(refProbeConstants[i16.w].data[10].w, refProbeConstants[i16.w].data[11].x, refProbeConstants[i16.w].data[10].y, refProbeConstants[i16.w].data[10].z);
              i36.xyzw = uint4(refProbeConstants[i16.w].data[11].w, refProbeConstants[i16.w].data[12].x, refProbeConstants[i16.w].data[11].y, refProbeConstants[i16.w].data[11].z);
              i37.xyzw = uint4(refProbeConstants[i16.w].data[12].y, refProbeConstants[i16.w].data[12].z, refProbeConstants[i16.w].data[12].w, refProbeConstants[i16.w].data[13].x);
              i38.xy = refProbeConstants[i16.w].data[13].yz;
              i23.w = asuint(mad(asfloat(i15.x), asfloat(i17.w), asfloat(i23.w)));
              i15.x = asuint(asfloat(i25.z) * asfloat(i17.y));
              i25.z = i33.z;
              i16.w = asuint(dot(asfloat(i11.xyz), asfloat(i25.xyz)));
              i17.y = asuint(dot(asfloat(i26.xyz), asfloat(i25.xyz)));
              i17.y = asuint((-asfloat(i33.w)) + asfloat(i17.y));
              i17.z = asfloat(i17.y) >= 0 ? 0xffffffffu : 0u;
              i17.y = asuint(max(asfloat(i6.z), abs(asfloat(i17.y))));
              i17.y = i17.z ? i17.y : asuint(-asfloat(i17.y));
              i16.w = asuint(max((-asfloat(i16.w)), 1e-07));
              i16.w = asuint(asfloat(i17.y) / asfloat(i16.w));
              i16.w = asuint(min(abs(asfloat(i16.w)), 131072.0));
              i33.z = i34.z;
              i17.y = asuint(dot(asfloat(i11.xyz), asfloat(i33.xyz)));
              i17.z = asuint(dot(asfloat(i26.xyz), asfloat(i33.xyz)));
              i17.z = asuint((-asfloat(i34.w)) + asfloat(i17.z));
              i17.w = asfloat(i17.z) >= 0 ? 0xffffffffu : 0u;
              i17.z = asuint(max(asfloat(i6.z), abs(asfloat(i17.z))));
              i17.z = i17.w ? i17.z : asuint(-asfloat(i17.z));
              i17.y = asuint(max((-asfloat(i17.y)), 1e-07));
              i17.y = asuint(asfloat(i17.z) / asfloat(i17.y));
              i16.w = asuint(min(asfloat(i16.w), abs(asfloat(i17.y))));
              i34.z = i35.z;
              i17.y = asuint(dot(asfloat(i11.xyz), asfloat(i34.xyz)));
              i17.z = asuint(dot(asfloat(i26.xyz), asfloat(i34.xyz)));
              i17.z = asuint((-asfloat(i35.w)) + asfloat(i17.z));
              i17.w = asfloat(i17.z) >= 0 ? 0xffffffffu : 0u;
              i17.z = asuint(max(asfloat(i6.z), abs(asfloat(i17.z))));
              i17.z = i17.w ? i17.z : asuint(-asfloat(i17.z));
              i17.y = asuint(max((-asfloat(i17.y)), 1e-07));
              i17.y = asuint(asfloat(i17.z) / asfloat(i17.y));
              i16.w = asuint(min(asfloat(i16.w), abs(asfloat(i17.y))));
              i35.z = i36.z;
              i17.y = asuint(dot(asfloat(i11.xyz), asfloat(i35.xyz)));
              i17.z = asuint(dot(asfloat(i26.xyz), asfloat(i35.xyz)));
              i17.z = asuint((-asfloat(i36.w)) + asfloat(i17.z));
              i17.w = asfloat(i17.z) >= 0 ? 0xffffffffu : 0u;
              i17.z = asuint(max(asfloat(i6.z), abs(asfloat(i17.z))));
              i17.z = i17.w ? i17.z : asuint(-asfloat(i17.z));
              i17.y = asuint(max((-asfloat(i17.y)), 1e-07));
              i17.y = asuint(asfloat(i17.z) / asfloat(i17.y));
              i16.w = asuint(min(asfloat(i16.w), abs(asfloat(i17.y))));
              i36.z = i37.x;
              i17.y = asuint(dot(asfloat(i11.xyz), asfloat(i36.xyz)));
              i17.z = asuint(dot(asfloat(i26.xyz), asfloat(i36.xyz)));
              i17.z = asuint((-asfloat(i37.y)) + asfloat(i17.z));
              i17.w = asfloat(i17.z) >= 0 ? 0xffffffffu : 0u;
              i17.z = asuint(max(asfloat(i6.z), abs(asfloat(i17.z))));
              i17.z = i17.w ? i17.z : asuint(-asfloat(i17.z));
              i17.y = asuint(max((-asfloat(i17.y)), 1e-07));
              i17.y = asuint(asfloat(i17.z) / asfloat(i17.y));
              i16.w = asuint(min(asfloat(i16.w), abs(asfloat(i17.y))));
              i38.zw = i37.zw;
              i17.y = asuint(dot(asfloat(i11.zxy), asfloat(i38.xzw)));
              i17.z = asuint(dot(asfloat(i26.zxy), asfloat(i38.xzw)));
              i17.z = asuint((-asfloat(i38.y)) + asfloat(i17.z));
              i17.w = asfloat(i17.z) >= 0 ? 0xffffffffu : 0u;
              i17.z = asuint(max(asfloat(i6.z), abs(asfloat(i17.z))));
              i17.z = i17.w ? i17.z : asuint(-asfloat(i17.z));
              i17.y = asuint(max((-asfloat(i17.y)), 1e-07));
              i17.y = asuint(asfloat(i17.z) / asfloat(i17.y));
              i16.w = asuint(min(asfloat(i16.w), abs(asfloat(i17.y))));
              i25.x = i30.w;
              i25.yz = i31.zw;
              i17.yzw = asuint(asfloat(i26.xyz) + asfloat(i25.xyz));
              i17.yzw = asuint(mad(asfloat(i11.xyz), asfloat(i16.www), asfloat(i17.yzw)));
              i18.w = asuint(dot(asfloat(i17.yzw), asfloat(i17.yzw)));
              i18.w = asuint(sqrt(asfloat(i18.w)));
              i16.w = asuint(asfloat(i16.w) / asfloat(i18.w));
              i16.w = asuint(asfloat(i16.w) + asfloat(i16.w));
              i16.w = asuint(sqrt(asfloat(i16.w)));
              i16.w = asuint(mad(asfloat(i5.z), 5.0, asfloat(i16.w)));
              i16.w = asuint(asfloat(i16.w) + (-0.8448));
              i24.y = i27.z;
              i24.z = i29.x;
              i33.x = asuint(dot(asfloat(i17.yzw), asfloat(i24.xyz)));
              i25.xy = i27.xw;
              i25.z = i29.w;
              i33.y = asuint(dot(asfloat(i17.yzw), asfloat(i25.xyz)));
              i29.x = i27.y;
              i33.z = asuint(dot(asfloat(i17.yzw), asfloat(i29.xyz)));
              i17.y = dxbc_ubfe(9u, 16u, i25.w);
              i33.w = asuint(float(i17.y));
              i17.yzw = asuint(gReflectionProbeArray.SampleLevel(samplerLinear, asfloat(i33.xyzw), asfloat(i16.w)).xyz);
              i27.x = asuint(dot(asfloat(i26.xyz), asfloat(i24.xyz)));
              i27.y = asuint(dot(asfloat(i26.xyz), asfloat(i25.xyz)));
              i27.z = asuint(dot(asfloat(i26.xyz), asfloat(i29.xyz)));
              i26.xyz = asuint(saturate(mad(asfloat(i27.xyz), asfloat(i30.xyz), (float3(0.5, 0.5, 0.5)))));
              i31.z = i32.x;
              i26.xyz = asuint(mad(asfloat(i26.xyz), asfloat(i31.xyz), asfloat(i32.yzw)));
              i33.x = asuint(dot(r7.xyz, asfloat(i24.xyz)));
              i33.y = asuint(dot(r7.xyz, asfloat(i25.xyz)));
              i33.z = asuint(dot(r7.xyz, asfloat(i29.xyz)));
              i24.xyz = (float3(0, 0, 0)) < asfloat(i33.xyz) ? 0xffffffffu : 0u;
              i16.z = asuint(i24.x ? 0 : 0.5);
              i25.xyz = asuint(asfloat(i16.xyz) + asfloat(i26.xyz));
              i25.xyz = asuint(gProbeXArray.SampleLevel(samplerLinearClamp, asfloat(i25.xyz), 0).xyz);
              i27.xyz = asuint(asfloat(i33.xyz) * asfloat(i33.xyz));
              i27.xyz = asuint(asfloat(i15.xxx) * asfloat(i27.xyz));
              i18.z = asuint(i24.y ? 0 : 0.5);
              i24.xyw = asuint(asfloat(i18.xyz) + asfloat(i26.xyz));
              i24.xyw = asuint(gProbeYArray.SampleLevel(samplerLinearClamp, asfloat(i24.xyw), 0).xyz);
              i24.xyw = asuint(asfloat(i27.yyy) * asfloat(i24.xyw));
              i24.xyw = asuint(mad(asfloat(i25.xyz), asfloat(i27.xxx), asfloat(i24.xyw)));
              i19.z = asuint(i24.z ? 0 : 0.5);
              i25.xyz = asuint(asfloat(i19.xyz) + asfloat(i26.xyz));
              i25.xyz = asuint(gProbeZArray.SampleLevel(samplerLinearClamp, asfloat(i25.xyz), 0).xyz);
              i24.xyz = asuint(mad(asfloat(i25.xyz), asfloat(i27.zzz), asfloat(i24.xyw)));
              i25.xyz = asuint(gReflectionProbeArray.SampleLevel(samplerLinear, asfloat(i33.xyzw), 6.0).xyz);
              i26.xyz = asuint(asfloat(i24.xyz) * asfloat(i25.xyz));
              i16.z = asuint(dot(asfloat(i26.xyz), float3(0.2126, 0.7152, 0.0722)));
              i14.xyz = asuint(mad(asfloat(i24.xyz), asfloat(i25.xyz), asfloat(i14.xyz)));
              i16.w = asuint(asfloat(i6.w) * asfloat(i16.z));
              i17.yzw = asuint(asfloat(i15.xxx) * asfloat(i17.yzw));
              i15.x = asuint(dot(asfloat(i17.yzw), float3(0.2126, 0.7152, 0.0722)));
              i15.x = asuint(mad(asfloat(i6.w), asfloat(i16.z), asfloat(i15.x)));
              i15.x = asuint(asfloat(i16.w) / asfloat(i15.x));
              i23.xyz = asuint(mad(asfloat(i17.yzw), asfloat(i15.xxx), asfloat(i23.xyz)));
            }
          }
        }
      }
      i22.xyzw = i23.xyzw;
      i10.yzw = i14.xyz;
      i9.w = asuint(asint(i9.w) + 32);
    }
    i21.xyzw = i22.zxyw;
    i20.xyz = i10.yzw;
    i21.xyzw = i21.yzxw;
  } else {
    i21.x = i20.w;
  }
  i3.x = asuint(max(asfloat(i21.w), 1.0));
  i3.x = asuint(rcp(asfloat(i3.x)));
  i21.w = asuint(saturate(asfloat(i21.w)));
  i10.yzw = asuint(asfloat(i3.xxx) * asfloat(i20.xyz));
  i13.xyz = asuint(asfloat(i3.xxx) * asfloat(i21.xyz));
  i3.z = asfloat(i21.w) < 0.99 ? 0xffffffffu : 0u;
  if (i3.z != 0) {
    i3.z = asuint((-asfloat(i21.w)) + 1.0);
    i3.w = asuint(asfloat(i3.z) * sunConstants.globalProbeExposure);
    i14.xyz = asuint(in_OFFPOSITION0.xyz + (-asfloat(globalProbeConstants.data[0].xyz)));
    i15.x = asuint(asfloat(i14.x) * asfloat(globalProbeConstants.data[0].w));
    i15.yz = asuint(asfloat(i14.yz) * asfloat(globalProbeConstants.data[1].xy));
    i14.xyz = asuint(saturate(asfloat(i15.xyz) + (float3(0.5, 0.5, 0.5))));
    i15.xy = asuint(asfloat(i14.xy) * asfloat(globalProbeConstants.data[1].zw));
    i15.z = asuint(asfloat(i14.z) * asfloat(globalProbeConstants.data[2].x));
    i14.xyz = asuint(asfloat(i15.xyz) + asfloat(globalProbeConstants.data[2].yzw));
    i15.xyz = (float3(0, 0, 0)) < r7.xyz ? 0xffffffffu : 0u;
    i15.xyz = asuint(i15.xyz ? (float3(0, 0, 0)) : (float3(0.5, 0.5, 0.5)));
    i15.w = asuint(0);
    i16.xyz = asuint(asfloat(i14.xyz) + asfloat(i15.wwx));
    i16.xyz = asuint(gProbeXArray.SampleLevel(samplerLinearClamp, asfloat(i16.xyz), 0).xyz);
    i17.xyz = asuint(r7.xyz * r7.xyz);
    i17.xyz = asuint(asfloat(i3.www) * asfloat(i17.xyz));
    i18.xyz = asuint(asfloat(i14.xyz) + asfloat(i15.wwy));
    i18.xyz = asuint(gProbeYArray.SampleLevel(samplerLinearClamp, asfloat(i18.xyz), 0).xyz);
    i18.xyz = asuint(asfloat(i17.yyy) * asfloat(i18.xyz));
    i16.xyz = asuint(mad(asfloat(i16.xyz), asfloat(i17.xxx), asfloat(i18.xyz)));
    i14.xyz = asuint(asfloat(i14.xyz) + asfloat(i15.wwz));
    i14.xyz = asuint(gProbeZArray.SampleLevel(samplerLinearClamp, asfloat(i14.xyz), 0).xyz);
    i14.xyz = asuint(mad(asfloat(i14.xyz), asfloat(i17.zzz), asfloat(i16.xyz)));
    i7.w = asuint(0);
    i15.xyz = asuint(gReflectionProbeArray.SampleLevel(samplerLinear, float4(r7.x, r7.y, r7.z, asfloat(i7.w)), 6.0).xyz);
    i14.xyz = asuint(asfloat(i14.xyz) * asfloat(i15.xyz));
    i3.w = asuint(dot(asfloat(i14.xyz), float3(0.2126, 0.7152, 0.0722)));
    i10.yzw = asuint(mad(asfloat(i20.xyz), asfloat(i3.xxx), asfloat(i14.xyz)));
    i11.w = asuint(0);
    i14.xyz = asuint(gReflectionProbeArray.SampleLevel(samplerLinear, asfloat(i11.xyzw), asfloat(i5.w)).xyz);
    i3.x = asuint(mad(sunConstants.globalProbeExposure, asfloat(i3.z), (-asfloat(i3.w))));
    i3.x = asuint(mad(asfloat(i2.y), asfloat(i3.x), asfloat(i3.w)));
    i13.xyz = asuint(mad(asfloat(i14.xyz), asfloat(i3.xxx), asfloat(i13.xyz)));
  }
  i3.x = asuint(asfloat(i1.x) + asfloat(i2.x));
  i3.x = asuint(log2(abs(asfloat(i3.x))));
  i3.x = asuint(asfloat(i3.x) * r5.y);
  i3.x = asuint(exp2(asfloat(i3.x)));
  i3.x = asuint(asfloat(i1.x) + asfloat(i3.x));
  i3.x = asuint(saturate(asfloat(i3.x) + (-1.0)));
  i14.xyz = asuint(asfloat(i1.xxx) * asfloat(i10.yzw));
  i3.zw = asuint(mad(asfloat(i2.xy), (float2(0.984375, 0.984375)), (float2(0.0078125, 0.0078125))));
  i3.zw = asuint(gEnvBRDFGeneric.SampleLevel(samplerLinear, asfloat(i3.zw), 0).xy);
  i10.yzw = asuint(asfloat(i3.xxx) * asfloat(i13.xyz));
  i13.xyz = asuint(asfloat(i3.zzz) * asfloat(i10.zwy));
  i3.xzw = asuint(asfloat(i3.www) * asfloat(i10.yzw));
  i1.x = asuint(sqrt(r5.y));
  i1.x = asuint(mad(asfloat(i1.x), 0.5, 0.5));
  i1.x = asuint(asfloat(i1.x) * asfloat(i1.x));
  i2.y = asuint(asfloat(i1.x) * 0.5);
  i1.x = asuint(mad((-asfloat(i1.x)), 0.5, 1.0));
  i5.z = asuint(mad(asfloat(i2.x), asfloat(i1.x), asfloat(i2.y)));
  i1.x = asuint(asfloat(i1.x) * asfloat(i5.z));
  i2.y = asuint(asfloat(i2.y) * asfloat(i5.z));
  i5.z = asuint(dot(r7.xyz, sunConstants.wldDir.xyz));
  i5.w = asuint(saturate(asfloat(i5.z)));
  i6.z = 0 >= asfloat(i5.w) ? 0xffffffffu : 0u;
  if (i6.z != 0) {
    i6.w = asuint(0);
  }
  if (i6.z == 0) {
    i10.yzw = asuint(in_OFFPOSITION0.yyy * (float3(sunConstants.sstLightingConstants.offToPinTransform._m10, sunConstants.sstLightingConstants.offToPinTransform._m11, sunConstants.sstLightingConstants.offToPinTransform._m12)));
    i10.yzw = asuint(mad(in_OFFPOSITION0.xxx, (float3(sunConstants.sstLightingConstants.offToPinTransform._m00, sunConstants.sstLightingConstants.offToPinTransform._m01, sunConstants.sstLightingConstants.offToPinTransform._m02)), asfloat(i10.yzw)));
    i10.yzw = asuint(mad(in_OFFPOSITION0.zzz, (float3(sunConstants.sstLightingConstants.offToPinTransform._m20, sunConstants.sstLightingConstants.offToPinTransform._m21, sunConstants.sstLightingConstants.offToPinTransform._m22)), asfloat(i10.yzw)));
    i10.yzw = asuint(asfloat(i10.yzw) + (float3(sunConstants.sstLightingConstants.offToPinTransform._m30, sunConstants.sstLightingConstants.offToPinTransform._m31, sunConstants.sstLightingConstants.offToPinTransform._m32)));
    i6.z = asuint(asfloat(i10.w) + (-sunConstants.splitDepthOffset));
    i6.z = asuint(mad((-asfloat(i6.z)), 6.1035156e-05, 1.0));
    i7.w = asuint(saturate(asfloat(i6.z)));
    i7.w = asfloat(i6.z) == asfloat(i7.w) ? 0xffffffffu : 0u;
    if (i7.w != 0) {
      i7.w = asuint(0);
      i8.w = asuint(0);
      while (true) {
        i9.w = asfloat(i7.w) >= 3.0 ? 0xffffffffu : 0u;
        if (i9.w != 0) break;
        i9.w = uint(asfloat(i7.w));
        i15.xy = asuint(asfloat(i10.yz) + (-sunConstants.splitPinTransform[asint(i9.w)].xy));
        i11.w = asuint(max(abs(asfloat(i15.y)), abs(asfloat(i15.x))));
        i8.w = asuint(asfloat(i11.w) * sunConstants.splitPinTransform[asint(i9.w)].z);
        i9.w = asfloat(i8.w) < 1.0 ? 0xffffffffu : 0u;
        if (i9.w != 0) {
          break;
        }
        i7.w = asuint(asfloat(i7.w) + 1.0);
        i8.w = asuint(0);
      }
    } else {
      i7.w = asuint(3.0);
      i8.w = asuint(0);
    }
    i9.w = asfloat(i7.w) >= 3.0 ? 0xffffffffu : 0u;
    if (i9.w != 0) {
      i15.xyz = asuint((float3(128.0, 0.5, 0.5)) * (float3(sunConstants.sstLightingConstants.constants.inchesPerTexel, sunConstants.sstLightingConstants.constants.dimensionInTiles.x, sunConstants.sstLightingConstants.constants.dimensionInTiles.y)));
      i16.xz = asuint(rcp(asfloat(i15.xx)));
      i16.y = asuint(-asfloat(i16.z));
      i15.xyz = asuint(mad(asfloat(i10.yzy), asfloat(i16.xyz), asfloat(i15.yzy)));
      i16.xyz = asuint((float3(-0.0078125, -0.0078125, -0.0078125)) + sunConstants.sstLightingConstants.constants.dimensionInTiles.xyx);
      i15.xyz = asuint(max(asfloat(i15.xyz), (float3(0, 0, 0))));
      i15.xyz = asuint(min(asfloat(i16.xyz), asfloat(i15.xyz)));
      i16.xy = asuint(asfloat(i15.zy) * (float2(sunConstants.sstLightingConstants.coordScale, sunConstants.sstLightingConstants.coordScale)));
      i16.xy = asuint(floor(asfloat(i16.xy)));
      i11.w = asuint(asfloat(i16.y) * sunConstants.sstLightingConstants.constants.dimensionInTiles.x);
      i11.w = asuint(mad(asfloat(i11.w), sunConstants.sstLightingConstants.coordScale, asfloat(i16.x)));
      i11.w = uint(asfloat(i11.w));
      i11.w = asuint(asint(i11.w) + asint(sunConstants.sstLightingConstants.rootOffset));
      i12.w = gSunShadowTree[i11.w];
      i15.w = i12.w & 0x40000000u;
      i16.x = asuint(asint(i12.w) << 2);
      if (i15.w == 0) {
        i15.w = i12.w & 0x01ffffffu;
        i17.x = asuint(asint(i11.w) + asint(i15.w));
        i11.w = i12.w >> 25u;
        i11.w = asuint(float(i11.w));
        i15.xyz = asuint(asfloat(i11.www) * asfloat(i15.xyz));
        i15.xyz = asuint(frac(asfloat(i15.xyz)));
        i15.xyz = asuint(asfloat(i15.xyz) * (float3(128.0, 128.0, 128.0)));
        i15.xyz = uint3(asfloat(i15.xyz));
        i17.z = gSunShadowTree[i17.x];
        i16.yz = i15.zy >> (uint2(6u, 6u));
        i11.w = i17.z & 0xc0000000u;
        i12.w = asuint(asint(i17.x) + 1);
        i12.w = gSunShadowTree[i12.w];
        i12.w = i16.z ? i17.z : i12.w;
        i15.w = i12.w >> 13u;
        i12.w = i16.y ? i15.w : i12.w;
        i12.w = i12.w & 8191u;
        i18.x = asuint(asint(i12.w) + asint(i17.x));
        i18.z = gSunShadowTree[i18.x];
        i17.y = asuint(0);
        i18.y = 1u;
        i16.yzw = i11.www ? i17.xyz : i18.xyz;
        i18.yz = i11.ww ? (uint2(6u, 1u)) : (uint2(5u, 2u));
        i19.xy = i15.zy >> i18.yy;
        i19.xy = i19.xy & (uint2(1u, 1u));
        i12.w = i16.w & 0xc0000000u;
        i15.w = asuint(asint(i16.y) + 1);
        i15.w = gSunShadowTree[i15.w];
        i15.w = i19.y ? i16.w : i15.w;
        i17.w = i15.w >> 13u;
        i15.w = i19.x ? i17.w : i15.w;
        i15.w = i15.w & 8191u;
        i18.x = asuint(asint(i15.w) + asint(i16.y));
        i18.w = gSunShadowTree[i18.x];
        i16.yzw = i12.www ? i16.yzw : i18.xzw;
        i16.yzw = i11.www ? i17.xyz : i16.yzw;
        i11.w = i16.w & 0xc0000000u;
        if (i11.w == 0) {
          i11.w = asuint((-asint(i16.z)) + 6);
          i17.xy = i15.zy >> i11.ww;
          i11.w = i16.w | 0x40000000u;
          i12.w = dxbc_bfi(1u, 1u, i17.y, 0u);
          i12.w = dxbc_bfi(1u, 0u, i17.x, i12.w);
          i12.w = asuint(asint(i12.w) * 10);
          i11.w = i11.w >> i12.w;
          i11.w = i11.w & 1023u;
          i17.x = asuint(asint(i11.w) + asint(i16.y));
          i17.w = gSunShadowTree[i17.x];
          i17.yz = asuint(asint(i16.zz) + (int2(1, 2)));
          i11.w = asuint((-asint(i17.y)) + 6);
          i18.xy = i15.zy >> i11.ww;
          i11.w = i17.w & 0xc0000000u;
          i12.w = i17.w | 0x40000000u;
          i15.w = dxbc_bfi(1u, 1u, i18.y, 0u);
          i15.w = dxbc_bfi(1u, 0u, i18.x, i15.w);
          i15.w = asuint(asint(i15.w) * 10);
          i12.w = i12.w >> i15.w;
          i12.w = i12.w & 1023u;
          i18.x = asuint(asint(i12.w) + asint(i17.x));
          i18.z = gSunShadowTree[i18.x];
          i18.y = i17.z;
          i18.xyz = i11.www ? i17.xyw : i18.xyz;
          i12.w = asuint((-asint(i18.y)) + 6);
          i17.yz = i15.zy >> i12.ww;
          i12.w = i18.z & 0xc0000000u;
          i15.w = i18.z | 0x40000000u;
          i16.z = dxbc_bfi(1u, 1u, i17.z, 0u);
          i16.z = dxbc_bfi(1u, 0u, i17.y, i16.z);
          i16.z = asuint(asint(i16.z) * 10);
          i15.w = i15.w >> i16.z;
          i15.w = i15.w & 1023u;
          i19.x = asuint(asint(i15.w) + asint(i18.x));
          i19.y = gSunShadowTree[i19.x];
          i17.yz = i12.ww ? i18.xz : i19.xy;
          i16.yw = i11.ww ? i17.xw : i17.yz;
        }
        i11.w = i16.w & 0xc0000000u;
        if (i11.w == 0) {
          i12.w = dxbc_ubfe(14u, 15u, i16.w);
          i12.w = asuint(float(i12.w));
          i12.w = asuint(asfloat(i12.w) * sunConstants.sstLightingConstants.constants.spanInInches);
          i12.w = asuint(asfloat(i12.w) * 6.103888e-05);
          i17.xy = i16.ww & (uint2(32767u, 0x20000000u));
          i15.w = asuint(float(i17.x));
          i15.w = asuint(asfloat(i15.w) * sunConstants.sstLightingConstants.constants.spanInInches);
          i15.w = asuint(asfloat(i15.w) * 3.051851e-05);
          i16.z = i15.y & 3u;
          i16.z = asuint(asint(i16.z) + asint(i16.y));
          i16.z = asuint(asint(i16.z) + 1);
          i16.z = gSunShadowTree[i16.z];
          i17.xzw = uint3(dxbc_bfi(2u, 3u, i15.x, 0u), dxbc_bfi(2u, 1u, i15.y, 0u), dxbc_bfi(1u, 4u, i15.z, 0u));
          i15.x = i16.z >> i17.x;
          i15.x = i15.x & 255u;
          i15.x = asuint(float(i15.x));
          i15.x = asuint(asfloat(i15.w) * asfloat(i15.x));
          i15.x = asuint(mad(asfloat(i15.x), 0.003921569, asfloat(i12.w)));
          i15.y = asuint(asint(i17.z) + 1);
          i15.z = dxbc_ubfe(1u, 1u, i15.z);
          i15.y = asuint(asint(i15.z) + asint(i15.y));
          i15.y = asuint(asint(i15.y) + asint(i16.y));
          i15.y = gSunShadowTree[i15.y];
          i15.y = i15.y >> i17.w;
          i15.y = i15.y & 65535u;
          i15.y = asuint(float(i15.y));
          i15.y = asuint(asfloat(i15.w) * asfloat(i15.y));
          i12.w = asuint(mad(asfloat(i15.y), 1.5259022e-05, asfloat(i12.w)));
          i16.x = i17.y ? i15.x : i12.w;
        } else {
          i12.w = i16.w & 0x80000000u;
          i15.x = asuint(asint(i16.y) + 1);
          i15.x = gSunShadowTree[i15.x];
          i12.w = i12.w ? i15.x : asuint(0);
          i15.x = asuint(asint(i16.w) << 2);
          i15.y = i12.w >> 16u;
          i15.y = asuint(f16tof32(i15.y));
          i12.w = i12.w & 65535u;
          i12.w = asuint(f16tof32(i12.w));
          i15.x = asuint(mad(asfloat(i10.y), asfloat(i15.y), asfloat(i15.x)));
          i12.w = asuint(mad(asfloat(i10.z), asfloat(i12.w), asfloat(i15.x)));
          i16.x = i11.w ? i12.w : i16.x;
        }
      }
      i10.w = asuint(mad((-sunConstants.sstLightingConstants.constants.inchesPerTexel), 2.0, asfloat(i10.w)));
      i10.w = asfloat(i16.x) < asfloat(i10.w) ? 0xffffffffu : 0u;
      i6.w = asuint(i10.w ? 0 : 1.0);
    }
    if (i9.w == 0) {
      if (enableDitheredShadow == 0) {
        i9.w = uint(asfloat(i7.w));
        i15.xy = asuint(asfloat(i10.yz) + (-sunConstants.splitPinTransform[asint(i9.w)].xy));
        i15.xy = asuint(asfloat(i15.xy) * sunConstants.splitPinTransform[asint(i9.w)].zz);
        i15.xy = asuint(mad(asfloat(i15.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
        i9.w = asuint(float(sunConstants.splitArrayOffset));
        i15.z = asuint(asfloat(i7.w) + asfloat(i9.w));
        i9.w = asuint(gSunShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i15.xyz), asfloat(i6.z)));
        i10.w = asuint(gTransShadowmapArray.SampleLevel(samp0, asfloat(i15.xyz), 0));
        i9.w = asuint(asfloat(i9.w) + asfloat(i10.w));
        i9.w = asuint(saturate(asfloat(i9.w) + (-1.0)));
        i10.w = asuint(asfloat(i9.w) * asfloat(i9.w));
        i6.w = asuint(asfloat(i9.w) * asfloat(i10.w));
      }
      if (enableDitheredShadow != 0) {
        i15.x = asuint(-r6.x);
        i9.w = uint(asfloat(i7.w));
        i7.w = asuint(asfloat(i7.w) + 1.0);
        i7.w = asuint(min(asfloat(i7.w), 2.0));
        i7.w = uint(asfloat(i7.w));
        i8.w = asuint((-asfloat(i8.w)) + 1.0);
        i8.w = asuint(asfloat(i8.w) * 28.0);
        i8.w = uint(asfloat(i8.w));
        i16.xy = asuint(asfloat(i10.yz) + (-sunConstants.splitPinTransform[asint(i9.w)].xy));
        i16.xy = asuint(asfloat(i16.xy) * sunConstants.splitPinTransform[asint(i9.w)].zz);
        i16.xy = asuint(mad(asfloat(i16.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
        i10.yz = asuint(asfloat(i10.yz) + (-sunConstants.splitPinTransform[asint(i7.w)].xy));
        i10.yz = asuint(asfloat(i10.yz) * sunConstants.splitPinTransform[asint(i7.w)].zz);
        i10.yz = asuint(mad(asfloat(i10.yz), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
        i15.y = i9.x;
        i15.z = asuint(r6.x);
        i10.w = asuint(0);
        i11.w = asuint(0);
        while (true) {
          i12.w = i11.w >= 8u ? 0xffffffffu : 0u;
          if (i12.w != 0) break;
          i12.w = i8.w < i11.w ? 0xffffffffu : 0u;
          i16.zw = i12.ww ? i10.yz : i16.xy;
          i15.w = asuint(i12.w ? sunConstants.splitPinTransform[asint(i7.w)].w : sunConstants.splitPinTransform[asint(i9.w)].w);
          i12.w = i12.w ? i7.w : i9.w;
          i17.x = asuint(dot(asfloat(icb[asint(i11.w)].yx), asfloat(i15.xy)));
          i17.y = asuint(dot(asfloat(icb[asint(i11.w)].yx), asfloat(i15.yz)));
          i17.xy = asuint(mad(asfloat(i17.xy), asfloat(i15.ww), asfloat(i16.zw)));
          i12.w = asuint(asint(i12.w) + sunConstants.splitArrayOffset);
          i17.z = asuint(float(i12.w));
          i12.w = asuint(gSunShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i17.xyz), asfloat(i6.z)));
          i15.w = asuint(gTransShadowmapArray.SampleLevel(samp0, asfloat(i17.xyz), 0));
          i12.w = asuint(asfloat(i12.w) + asfloat(i15.w));
          i12.w = asuint(saturate(asfloat(i12.w) + (-1.0)));
          i10.w = asuint(mad(asfloat(i12.w), 0.125, asfloat(i10.w)));
          i11.w = asuint(asint(i11.w) + 1);
        }
        i6.z = asuint(asfloat(i10.w) * asfloat(i10.w));
        i6.w = asuint(asfloat(i10.w) * asfloat(i6.z));
      }
    }
  }
  i6.z = 0 < asfloat(i5.w) ? 0xffffffffu : 0u;
  if (i6.z != 0) {
    i6.z = 0 < asfloat(i6.w) ? 0xffffffffu : 0u;
    if (i6.z != 0) {
      i6.z = asuint(asfloat(i3.y) * sunConstants.specScale);
      i6.z = asuint(asfloat(i5.w) * asfloat(i6.z));
      if (sunConstants.sunCookieIndex != 0) {
        i15.xyz = asuint(in_OFFPOSITION0.xyz + eyeOffset.xyz);
        i15.w = asuint(1.0);
        i7.w = asuint(dot(sunConstants.sunCookieTransform[0].xyzw, asfloat(i15.xyzw)));
        i8.w = asuint(dot(sunConstants.sunCookieTransform[1].xyzw, asfloat(i15.xyzw)));
        i15.x = asuint(frac(asfloat(i7.w)));
        i15.y = asuint(frac(asfloat(i8.w)));
        i7.w = asuint((-1) + asint(sunConstants.sunCookieIndex));
        i15.z = asuint(float(i7.w));
        i10.yzw = asuint(gCookieArray.SampleLevel(samplerLinear, asfloat(i15.xyz), 0).xyz);
        i10.yzw = asuint(asfloat(i10.yzw) + (float3(-1.0, -1.0, -1.0)));
        i10.yzw = asuint(mad((float3(sunConstants.sunCookieIntensity, sunConstants.sunCookieIntensity, sunConstants.sunCookieIntensity)), asfloat(i10.yzw), (float3(1.0, 1.0, 1.0))));
        i10.yzw = asuint(asfloat(i10.yzw) * sunConstants.color.xyz);
      } else {
        i10.yzw = asuint(sunConstants.color.xyz);
      }
      i7.w = viewmodelSunShadowRaw >> 16u;
      i8.w = 0u < i7.w ? 0xffffffffu : 0u;
      i8.w = i2.w & i8.w;
      if (i8.w != 0) {
        i7.w = asuint(asint(i7.w) + asint(numLights));
        i7.w = asuint(asint(i7.w) + (-1));
        i8.w = lightConstants[i7.w].data[3].y;
        i15.xyzw = uint4(lightConstants[i7.w].data[4].y, lightConstants[i7.w].data[4].z, lightConstants[i7.w].data[4].w, lightConstants[i7.w].data[5].x);
        i16.xyzw = uint4(lightConstants[i7.w].data[5].y, lightConstants[i7.w].data[5].z, lightConstants[i7.w].data[5].w, lightConstants[i7.w].data[6].x);
        i17.xyzw = uint4(lightConstants[i7.w].data[8].y, lightConstants[i7.w].data[8].z, lightConstants[i7.w].data[8].w, lightConstants[i7.w].data[9].x);
        i18.xyzw = uint4(lightConstants[i7.w].data[9].y, lightConstants[i7.w].data[9].z, lightConstants[i7.w].data[9].w, lightConstants[i7.w].data[10].x);
        i9.w = asuint(mad(abs(asfloat(i5.z)), (-0.2), 0.4));
        i19.xyz = asuint(mad(r7.xyz, asfloat(i9.www), in_OFFPOSITION0.xyz));
        i19.w = asuint(1.0);
        i15.x = asuint(dot(asfloat(i15.xyzw), asfloat(i19.xyzw)));
        i15.y = asuint(dot(asfloat(i16.xyzw), asfloat(i19.xyzw)));
        i15.xy = asuint(mad(asfloat(i15.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
        i15.xy = asuint(asfloat(i18.zw) + asfloat(i15.xy));
        i15.xy = asuint(asfloat(i18.xy) * asfloat(i15.xy));
        i15.zw = asuint(asfloat(i8.ww) / asfloat(i17.xz));
        i16.xy = asuint((-asfloat(i15.zw)) + (float2(1.0, 1.0)));
        i16.xy = asfloat(i15.xy) >= asfloat(i16.xy) ? 0xffffffffu : 0u;
        i15.zw = asfloat(i15.zw) >= asfloat(i15.xy) ? 0xffffffffu : 0u;
        i15.zw = i15.zw | i16.xy;
        i9.w = i15.w | i15.z;
        if (i9.w == 0) {
          i9.w = lightConstants[i7.w].data[1].w;
          i16.xyzw = uint4(lightConstants[i7.w].data[6].y, lightConstants[i7.w].data[6].z, lightConstants[i7.w].data[6].w, lightConstants[i7.w].data[7].x);
          i15.zw = lightConstants[i7.w].data[10].yz;
          i7.w = asuint(dot(asfloat(i16.xyzw), asfloat(i19.xyzw)));
          i15.xy = asuint(saturate(asfloat(i15.xy)));
          i16.xy = asuint(mad(asfloat(i15.xy), asfloat(i17.xz), asfloat(i17.yw)));
          i7.w = asuint(asfloat(i15.z) + asfloat(i7.w));
          i7.w = asuint(asfloat(i7.w) / asfloat(i15.w));
          i7.w = asuint(max(asfloat(i7.w), 6.1035156e-05));
          i9.w = i9.w & 65535u;
          if (enableDitheredShadow != 0) {
            i15.x = asuint(-r6.x);
            i17.z = asuint(float(i9.w));
            i15.y = i9.x;
            i15.z = asuint(r6.x);
            i11.w = asuint(0);
            i12.w = asuint(0);
            while (true) {
              i15.w = asint(i12.w) >= 8 ? 0xffffffffu : 0u;
              if (i15.w != 0) break;
              i18.x = asuint(dot(asfloat(icb[asint(i12.w)].yx), asfloat(i15.xy)));
              i18.y = asuint(dot(asfloat(icb[asint(i12.w)].yx), asfloat(i15.yz)));
              i17.xy = asuint(mad(asfloat(i18.xy), asfloat(i8.ww), asfloat(i16.xy)));
              i15.w = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i17.xyz), asfloat(i7.w)));
              i11.w = asuint(mad(asfloat(i15.w), 0.125, asfloat(i11.w)));
              i12.w = asuint(asint(i12.w) + 1);
            }
          } else {
            i16.z = asuint(float(i9.w));
            i11.w = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i16.xyz), asfloat(i7.w)));
          }
          i7.w = asuint(asfloat(i11.w) * asfloat(i11.w));
          i7.w = asuint(asfloat(i11.w) * asfloat(i7.w));
        } else {
          i7.w = asuint(1.0);
        }
        i6.w = asuint(asfloat(i6.w) * asfloat(i7.w));
      } else {
        i7.w = viewmodelSunShadowRaw & 65535u;
        i8.w = 0u < i7.w ? 0xffffffffu : 0u;
        i9.w = ~i2.w;
        i8.w = i8.w & i9.w;
        if (i8.w != 0) {
          i7.w = asuint(asint(i7.w) + asint(numLights));
          i7.w = asuint(asint(i7.w) + (-1));
          i8.w = lightConstants[i7.w].data[3].y;
          i15.xyzw = uint4(lightConstants[i7.w].data[4].y, lightConstants[i7.w].data[4].z, lightConstants[i7.w].data[4].w, lightConstants[i7.w].data[5].x);
          i16.xyzw = uint4(lightConstants[i7.w].data[5].y, lightConstants[i7.w].data[5].z, lightConstants[i7.w].data[5].w, lightConstants[i7.w].data[6].x);
          i17.xyzw = uint4(lightConstants[i7.w].data[8].y, lightConstants[i7.w].data[8].z, lightConstants[i7.w].data[8].w, lightConstants[i7.w].data[9].x);
          i18.xyzw = uint4(lightConstants[i7.w].data[9].y, lightConstants[i7.w].data[9].z, lightConstants[i7.w].data[9].w, lightConstants[i7.w].data[10].x);
          i9.w = asuint(mad(abs(asfloat(i5.z)), (-0.2), 0.4));
          i19.xyz = asuint(mad(r7.xyz, asfloat(i9.www), in_OFFPOSITION0.xyz));
          i19.w = asuint(1.0);
          i15.x = asuint(dot(asfloat(i15.xyzw), asfloat(i19.xyzw)));
          i15.y = asuint(dot(asfloat(i16.xyzw), asfloat(i19.xyzw)));
          i15.xy = asuint(mad(asfloat(i15.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
          i15.xy = asuint(asfloat(i18.zw) + asfloat(i15.xy));
          i15.xy = asuint(asfloat(i18.xy) * asfloat(i15.xy));
          i15.zw = asuint(asfloat(i8.ww) / asfloat(i17.xz));
          i16.xy = asuint((-asfloat(i15.zw)) + (float2(1.0, 1.0)));
          i16.xy = asfloat(i15.xy) >= asfloat(i16.xy) ? 0xffffffffu : 0u;
          i15.zw = asfloat(i15.zw) >= asfloat(i15.xy) ? 0xffffffffu : 0u;
          i15.zw = i15.zw | i16.xy;
          i9.w = i15.w | i15.z;
          if (i9.w == 0) {
            i9.w = lightConstants[i7.w].data[1].w;
            i16.xyzw = uint4(lightConstants[i7.w].data[6].y, lightConstants[i7.w].data[6].z, lightConstants[i7.w].data[6].w, lightConstants[i7.w].data[7].x);
            i15.zw = lightConstants[i7.w].data[10].yz;
            i7.w = asuint(dot(asfloat(i16.xyzw), asfloat(i19.xyzw)));
            i15.xy = asuint(saturate(asfloat(i15.xy)));
            i16.xy = asuint(mad(asfloat(i15.xy), asfloat(i17.xz), asfloat(i17.yw)));
            i7.w = asuint(asfloat(i15.z) + asfloat(i7.w));
            i7.w = asuint(asfloat(i7.w) / asfloat(i15.w));
            i7.w = asuint(max(asfloat(i7.w), 6.1035156e-05));
            i9.w = i9.w & 65535u;
            if (enableDitheredShadow != 0) {
              i15.x = asuint(-r6.x);
              i17.z = asuint(float(i9.w));
              i15.y = i9.x;
              i15.z = asuint(r6.x);
              i11.w = asuint(0);
              i12.w = asuint(0);
              while (true) {
                i15.w = asint(i12.w) >= 8 ? 0xffffffffu : 0u;
                if (i15.w != 0) break;
                i18.x = asuint(dot(asfloat(icb[asint(i12.w)].yx), asfloat(i15.xy)));
                i18.y = asuint(dot(asfloat(icb[asint(i12.w)].yx), asfloat(i15.yz)));
                i17.xy = asuint(mad(asfloat(i18.xy), asfloat(i8.ww), asfloat(i16.xy)));
                i15.w = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i17.xyz), asfloat(i7.w)));
                i11.w = asuint(mad(asfloat(i15.w), 0.125, asfloat(i11.w)));
                i12.w = asuint(asint(i12.w) + 1);
              }
            } else {
              i16.z = asuint(float(i9.w));
              i11.w = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i16.xyz), asfloat(i7.w)));
            }
            i7.w = asuint(asfloat(i11.w) * asfloat(i11.w));
            i7.w = asuint(asfloat(i11.w) * asfloat(i7.w));
          } else {
            i7.w = asuint(1.0);
          }
          i6.w = asuint(asfloat(i6.w) * asfloat(i7.w));
        }
      }
      i7.w = asuint(mad((-asfloat(i2.x)), 0.5, 1.0));
      i7.w = asuint(mad((-asfloat(i5.w)), asfloat(i7.w), 1.0));
      i7.w = asuint(asfloat(i7.w) * asfloat(i7.w));
      i7.w = asuint(mad((-asfloat(i7.w)), 0.62, 0.62));
      i7.w = asuint((-asfloat(i5.w)) + asfloat(i7.w));
      i7.w = asuint(mad(r5.y, asfloat(i7.w), asfloat(i5.w)));
      i7.w = asuint(asfloat(i6.w) * asfloat(i7.w));
      i5.z = 0 < asfloat(i5.z) ? 0xffffffffu : 0u;
      i15.xyz = asuint(mad(asfloat(i7.www), asfloat(i10.yzw), asfloat(i14.xyz)));
      i16.xyz = asuint(mad((-in_OFFPOSITION0.xyz), asfloat(i2.zzz), sunConstants.wldDir.xyz));
      i2.z = asuint(dot(asfloat(i16.xyz), asfloat(i16.xyz)));
      i2.z = asuint(rsqrt(asfloat(i2.z)));
      i16.xyz = asuint(asfloat(i2.zzz) * asfloat(i16.xyz));
      i2.z = asuint(dot(asfloat(i16.xyz), r8.xyz));
      i7.w = asuint(dot(r7.xyz, asfloat(i16.xyz)));
      i8.w = asuint(mad(abs(asfloat(i7.w)), asfloat(i3.y), (-abs(asfloat(i7.w)))));
      i7.w = asuint(mad(abs(asfloat(i7.w)), asfloat(i8.w), 1.0));
      i5.w = asuint(mad(asfloat(i5.w), asfloat(i1.x), asfloat(i2.y)));
      i7.w = asuint(asfloat(i7.w) * asfloat(i7.w));
      i5.w = asuint(asfloat(i5.w) * asfloat(i7.w));
      i5.w = asuint(rcp(asfloat(i5.w)));
      i5.w = asuint(asfloat(i6.z) * asfloat(i5.w));
      i5.w = asuint(asfloat(i5.w) * asfloat(i6.w));
      i5.w = asuint(asfloat(i5.w) * 0.25);
      i16.xyz = asuint(mad(asfloat(i5.www), asfloat(i10.yzw), asfloat(i3.xzw)));
      i2.z = asuint(saturate((-asfloat(i2.z)) + 1.0));
      i6.z = asuint(asfloat(i2.z) * asfloat(i2.z));
      i6.z = asuint(asfloat(i6.z) * asfloat(i6.z));
      i2.z = asuint(asfloat(i2.z) * asfloat(i6.z));
      i2.z = asuint(asfloat(i2.z) * asfloat(i5.w));
      i17.xyz = asuint(mad(asfloat(i2.zzz), asfloat(i10.zwy), asfloat(i13.xyz)));
      i15.w = i17.z;
      i14.w = i13.z;
      i14.xyzw = i5.zzzz ? i15.xyzw : i14.xyzw;
      i17.zw = i16.xy;
      i13.zw = i3.xz;
      i15.xyzw = i5.zzzz ? i17.xyzw : i13.xyzw;
      i3.w = i5.z ? i16.z : i3.w;
      i13.z = i14.w;
      i13.xy = i15.xy;
      i3.xz = i15.zw;
    }
  }
  i15.x = asuint(-r6.x);
  i2.z = ~i2.w;
  i2.x = asuint(mad((-asfloat(i2.x)), 0.5, 1.0));
  i16.xy = asuint(float2(0, 0));
  i17.w = asuint(0);
  i18.xyz = asuint(in_OFFPOSITION0.xyz);
  i18.w = asuint(1.0);
  i19.w = asuint(1.0);
  i15.z = asuint(r6.x);
  i20.w = asuint(1.0);
  i21.z = asuint(1.0);
  i22.w = asuint(1.0);
  i15.yw = i9.xx;
  i6.y = i15.w;
  i23.w = asuint(1.0);
  i9.y = i15.x;
  i9.z = asuint(r6.x);
  i24.w = asuint(1.0);
  i25.x = i9.x;
  i25.y = i15.x;
  i25.z = asuint(r6.x);
  i26.x = i9.x;
  i26.y = i15.x;
  i26.z = asuint(r6.x);
  i27.x = i9.x;
  i27.y = i15.x;
  i27.z = asuint(r6.x);
  i10.yzw = i14.xyz;
  i28.xyz = i13.zxy;
  i29.xyz = i3.xzw;
  i5.z = enableDitheredShadow;
  i5.w = asuint(0);
  while (true) {
    i6.z = i5.w >= numLights ? 0xffffffffu : 0u;
    if (i6.z != 0) break;
    i16.z = i5.w >> 5u;
    i17.xyz = asuint(asint(i12.xyz) + asint(i16.xyz));
    i6.z = visibleLights.Load(asint(i17.xyzw));
    i17.xyz = i10.yzw;
    i30.xyz = i28.xyz;
    i31.xyz = i29.xyz;
    i6.w = i5.z;
    i7.w = i6.z;
    while (true) {
      if (i7.w == 0) break;
      i8.w = firstbitlow(i7.w);
      i9.w = asuint(1 << asint(i8.w));
      i11.w = i7.w & i9.w;
      if (i11.w != 0) {
        i7.w = i7.w ^ i9.w;
        i8.w = asuint(asint(i5.w) + asint(i8.w));
        i32.xyzw = gCullConstants[i8.w].data[0].xyzw;
        i33.xy = gCullConstants[i8.w].data[1].xy;
        i32.xyz = asuint(asfloat(i32.xyz) + (-in_OFFPOSITION0.xyz));
        i33.z = i32.w;
        i32.xyz = abs(asfloat(i32.xyz)) < asfloat(i33.zxy) ? 0xffffffffu : 0u;
        i9.w = i32.y & i32.x;
        i9.w = i32.z & i9.w;
        if (i9.w != 0) {
          i32.xyzw = lightConstants[i8.w].data[0].wxyz;
          i33.xyzw = lightConstants[i8.w].data[1].zxyw;
          i34.xyzw = lightConstants[i8.w].data[2].xyzw;
          i35.xyzw = lightConstants[i8.w].data[3].xyzw;
          i36.xyzw = lightConstants[i8.w].data[4].yzwx;
          i37.xyzw = lightConstants[i8.w].data[5].xyzw;
          i38.xyzw = lightConstants[i8.w].data[6].yzwx;
          i9.w = dxbc_ubfe(3u, 24u, i33.w);
          switch (asint(i9.w)) {
            case 4:
            i9.w = 0 < asfloat(i38.x) ? 0xffffffffu : 0u;
            i39.xy = i37.zw;
            i39.z = i38.w;
            i40.xyz = asuint(mad((-asfloat(i39.xyz)), (float3(0.5, 0.5, 0.5)), asfloat(i32.yzw)));
            i41.xyz = asuint(asfloat(i40.xyz) + (-in_OFFPOSITION0.xyz));
            i11.w = asuint(dot(asfloat(i39.xyz), asfloat(i41.xyz)));
            i12.w = asuint(saturate((-asfloat(i11.w)) / asfloat(i38.x)));
            i42.xyz = asuint(mad(asfloat(i12.www), asfloat(i39.xyz), asfloat(i40.xyz)));
            i42.xyz = i9.www ? i42.xyz : i32.yzw;
            i42.xyz = asuint(asfloat(i42.xyz) + (-in_OFFPOSITION0.xyz));
            i13.w = asuint(dot(asfloat(i42.xyz), asfloat(i42.xyz)));
            i14.w = asuint(rsqrt(asfloat(i13.w)));
            i42.xyz = asuint(asfloat(i14.www) * asfloat(i42.xyz));
            i14.w = asuint(dot(r7.xyz, asfloat(i42.xyz)));
            i16.z = asuint(saturate(asfloat(i14.w)));
            i16.w = 0 < asfloat(i16.z) ? 0xffffffffu : 0u;
            if (i16.w != 0) {
              i16.w = asuint(sqrt(asfloat(i13.w)));
              i21.w = asuint(asfloat(i35.x) * asfloat(i35.x));
              i13.w = asuint(asfloat(i21.w) / asfloat(i13.w));
              i13.w = asuint(min(asfloat(i13.w), 1.0));
              i42.xy = asuint(saturate(mad(asfloat(i16.ww), asfloat(i34.xz), asfloat(i34.yw))));
              i42.zw = asuint(asfloat(i42.xy) * asfloat(i42.xy));
              i42.xy = asuint(mad(asfloat(i42.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
              i42.xy = asuint(asfloat(i42.xy) * asfloat(i42.zw));
              i13.w = asuint(asfloat(i13.w) * asfloat(i42.x));
              i13.w = asuint(asfloat(i42.y) * asfloat(i13.w));
              i16.w = 0 < asfloat(i13.w) ? 0xffffffffu : 0u;
              if (i16.w != 0) {
                i16.w = dxbc_ubfe(3u, 27u, i33.w);
                i16.w = asint(i16.w) != 1 ? 0xffffffffu : 0u;
                if (i16.w != 0) {
                  i16.w = asuint(mad(abs(asfloat(i14.w)), (-0.2), 0.4));
                  i42.xyz = asuint(mad(r7.xyz, asfloat(i16.www), in_OFFPOSITION0.xyz));
                  i42.xyz = asuint((-asfloat(i36.xyz)) + asfloat(i42.xyz));
                  i16.w = asuint(max(abs(asfloat(i42.z)), abs(asfloat(i42.y))));
                  i16.w = asuint(max(asfloat(i16.w), abs(asfloat(i42.x))));
                  i16.w = asuint(asfloat(i37.x) / asfloat(i16.w));
                  i16.w = asuint(asfloat(i37.y) + asfloat(i16.w));
                  i21.w = asuint(dot(asfloat(i42.xyz), asfloat(i42.xyz)));
                  i21.w = asuint(rsqrt(asfloat(i21.w)));
                  i16.w = asuint(max(asfloat(i16.w), 6.1035156e-05));
                  i25.w = i33.w & 65535u;
                  i43.w = asuint(float(i25.w));
                  i25.w = asuint(0);
                  i26.w = asuint(0);
                  while (true) {
                    i27.w = asint(i26.w) >= 8 ? 0xffffffffu : 0u;
                    if (i27.w != 0) break;
                    i44.y = asuint(dot(asfloat(icb[asint(i26.w)].yx), asfloat(i15.xy)));
                    i44.z = asuint(dot(asfloat(icb[asint(i26.w)].yx), asfloat(i15.yz)));
                    i44.yz = asuint(asfloat(i35.yy) * asfloat(i44.yz));
                    i44.x = asuint(r10.x * asfloat(i44.y));
                    i44.w = asuint(asfloat(i5.x) * asfloat(i44.y));
                    i43.xyz = asuint(mad(asfloat(i42.xyz), asfloat(i21.www), asfloat(i44.xzw)));
                    i27.w = asuint(gOmniShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i43.xyzw), asfloat(i16.w)));
                    i25.w = asuint(mad(asfloat(i27.w), 0.125, asfloat(i25.w)));
                    i26.w = asuint(asint(i26.w) + 1);
                  }
                } else {
                  i25.w = asuint(1.0);
                }
                i13.w = asuint(asfloat(i13.w) * asfloat(i25.w));
                i16.w = 0 < asfloat(i13.w) ? 0xffffffffu : 0u;
                if (i16.w != 0) {
                  i16.w = asuint(asfloat(i3.y) * asfloat(i33.x));
                  i16.w = asuint(asfloat(i16.w) * 0.25);
                  i21.w = asuint(dot(asfloat(i39.xyz), asfloat(i11.xyz)));
                  i26.w = asuint(dot(asfloat(i11.xyz), asfloat(i41.xyz)));
                  i27.w = asuint(mad((-asfloat(i21.w)), asfloat(i21.w), asfloat(i38.x)));
                  i11.w = asuint(mad(asfloat(i21.w), asfloat(i26.w), (-asfloat(i11.w))));
                  i11.w = asuint(saturate(asfloat(i11.w) / asfloat(i27.w)));
                  i21.w = asuint(asfloat(i27.w) / asfloat(i38.x));
                  i21.w = asuint(asfloat(i21.w) * 10.0);
                  i21.w = asuint(min(asfloat(i21.w), 1.0));
                  i11.w = asuint((-asfloat(i12.w)) + asfloat(i11.w));
                  i11.w = asuint(mad(asfloat(i21.w), asfloat(i11.w), asfloat(i12.w)));
                  i39.xyz = asuint(mad(asfloat(i11.www), asfloat(i39.xyz), asfloat(i40.xyz)));
                  i39.xyz = i9.www ? i39.xyz : i32.yzw;
                  i39.xyz = asuint(asfloat(i39.xyz) + (-in_OFFPOSITION0.xyz));
                  i9.w = asuint(dot(asfloat(i39.xyz), asfloat(i39.xyz)));
                  i9.w = asuint(rsqrt(asfloat(i9.w)));
                  i40.xyz = asuint(asfloat(i9.www) * asfloat(i39.xyz));
                  i11.w = dxbc_ubfe(4u, 16u, i33.w);
                  i12.w = 0u < i11.w ? 0xffffffffu : 0u;
                  i12.w = i2.w & i12.w;
                  if (i12.w != 0) {
                    i11.w = asuint(asint(i11.w) + asint(numLights));
                    i11.w = asuint(asint(i11.w) + (-1));
                    i12.w = lightConstants[i11.w].data[3].y;
                    i41.xyzw = uint4(lightConstants[i11.w].data[6].y, lightConstants[i11.w].data[6].z, lightConstants[i11.w].data[6].w, lightConstants[i11.w].data[7].x);
                    i42.xyzw = uint4(lightConstants[i11.w].data[7].y, lightConstants[i11.w].data[7].z, lightConstants[i11.w].data[7].w, lightConstants[i11.w].data[8].x);
                    i21.w = asuint(mad(abs(asfloat(i14.w)), (-0.2), 0.4));
                    i19.xyz = asuint(mad(r7.xyz, asfloat(i21.www), in_OFFPOSITION0.xyz));
                    i21.w = asuint(dot(asfloat(i41.xyzw), asfloat(i19.xyzw)));
                    i26.w = asuint(dot(asfloat(i42.xyzw), asfloat(i19.xyzw)));
                    i27.w = asfloat(i26.w) < asfloat(i21.w) ? 0xffffffffu : 0u;
                    if (i27.w == 0) {
                      i41.xyzw = uint4(lightConstants[i11.w].data[4].y, lightConstants[i11.w].data[4].z, lightConstants[i11.w].data[4].w, lightConstants[i11.w].data[5].x);
                      i42.xyzw = uint4(lightConstants[i11.w].data[5].y, lightConstants[i11.w].data[5].z, lightConstants[i11.w].data[5].w, lightConstants[i11.w].data[6].x);
                      i43.xyzw = uint4(lightConstants[i11.w].data[8].y, lightConstants[i11.w].data[8].z, lightConstants[i11.w].data[8].w, lightConstants[i11.w].data[9].x);
                      i44.xyzw = uint4(lightConstants[i11.w].data[9].y, lightConstants[i11.w].data[9].z, lightConstants[i11.w].data[9].w, lightConstants[i11.w].data[10].x);
                      i45.xy = lightConstants[i11.w].data[10].yz;
                      i41.x = asuint(dot(asfloat(i41.xyzw), asfloat(i19.xyzw)));
                      i41.y = asuint(dot(asfloat(i42.xyzw), asfloat(i19.xyzw)));
                      i19.xy = asuint(asfloat(i41.xy) / asfloat(i26.ww));
                      i19.xy = asuint(mad(asfloat(i19.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
                      i19.xy = asuint(asfloat(i44.zw) + asfloat(i19.xy));
                      i19.xy = asuint(asfloat(i44.xy) * asfloat(i19.xy));
                      i41.xy = asuint(asfloat(i12.ww) / asfloat(i43.xz));
                      i41.zw = asuint((-asfloat(i41.xy)) + (float2(1.0, 1.0)));
                      i41.zw = asfloat(i19.xy) >= asfloat(i41.zw) ? 0xffffffffu : 0u;
                      i41.xy = asfloat(i41.xy) >= asfloat(i19.xy) ? 0xffffffffu : 0u;
                      i41.xy = i41.xy | i41.zw;
                      i19.z = i41.y | i41.x;
                      i19.xy = asuint(saturate(asfloat(i19.xy)));
                      i41.xy = asuint(mad(asfloat(i19.xy), asfloat(i43.xz), asfloat(i43.yw)));
                      i19.x = asuint(asfloat(i26.w) * asfloat(i45.y));
                      i19.y = asuint(mad(asfloat(i45.x), asfloat(i26.w), asfloat(i21.w)));
                      i19.x = asuint(asfloat(i19.y) / asfloat(i19.x));
                    } else {
                      i19.z = 0xffffffffu;
                    }
                    i19.y = i27.w | i19.z;
                    if (i19.y == 0) {
                      i11.w = lightConstants[i11.w].data[1].w;
                      i19.x = asuint(max(asfloat(i19.x), 6.1035156e-05));
                      i11.w = i11.w & 65535u;
                      if (i6.w != 0) {
                        i42.z = asuint(float(i11.w));
                        i19.yz = asuint(float2(0, 0));
                        while (true) {
                          i21.w = asint(i19.z) >= 8 ? 0xffffffffu : 0u;
                          if (i21.w != 0) break;
                          i43.x = asuint(dot(asfloat(icb[asint(i19.z)].yx), asfloat(i15.xw)));
                          i43.y = asuint(dot(asfloat(icb[asint(i19.z)].xy), float2(r6.x, asfloat(i6.y))));
                          i42.xy = asuint(mad(asfloat(i43.xy), asfloat(i12.ww), asfloat(i41.xy)));
                          i21.w = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i42.xyz), asfloat(i19.x)));
                          i19.y = asuint(mad(asfloat(i21.w), 0.125, asfloat(i19.y)));
                          i19.z = asuint(asint(i19.z) + 1);
                        }
                      } else {
                        i41.z = asuint(float(i11.w));
                        i19.y = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i41.xyz), asfloat(i19.x)));
                      }
                      i11.w = asuint(asfloat(i19.y) * asfloat(i19.y));
                      i11.w = asuint(asfloat(i19.y) * asfloat(i11.w));
                    } else {
                      i11.w = asuint(1.0);
                    }
                    i13.w = asuint(asfloat(i11.w) * asfloat(i13.w));
                  } else {
                    i11.w = dxbc_ubfe(4u, 20u, i33.w);
                    i12.w = 0u < i11.w ? 0xffffffffu : 0u;
                    i12.w = i2.z & i12.w;
                    if (i12.w != 0) {
                      i11.w = asuint(asint(i11.w) + asint(numLights));
                      i11.w = asuint(asint(i11.w) + (-1));
                      i12.w = lightConstants[i11.w].data[3].y;
                      i41.xyzw = uint4(lightConstants[i11.w].data[6].y, lightConstants[i11.w].data[6].z, lightConstants[i11.w].data[6].w, lightConstants[i11.w].data[7].x);
                      i42.xyzw = uint4(lightConstants[i11.w].data[7].y, lightConstants[i11.w].data[7].z, lightConstants[i11.w].data[7].w, lightConstants[i11.w].data[8].x);
                      i19.x = asuint(mad(abs(asfloat(i14.w)), (-0.2), 0.4));
                      i20.xyz = asuint(mad(r7.xyz, asfloat(i19.xxx), in_OFFPOSITION0.xyz));
                      i19.x = asuint(dot(asfloat(i41.xyzw), asfloat(i20.xyzw)));
                      i19.z = asuint(dot(asfloat(i42.xyzw), asfloat(i20.xyzw)));
                      i21.w = asfloat(i19.z) < asfloat(i19.x) ? 0xffffffffu : 0u;
                      if (i21.w == 0) {
                        i41.xyzw = uint4(lightConstants[i11.w].data[4].y, lightConstants[i11.w].data[4].z, lightConstants[i11.w].data[4].w, lightConstants[i11.w].data[5].x);
                        i42.xyzw = uint4(lightConstants[i11.w].data[5].y, lightConstants[i11.w].data[5].z, lightConstants[i11.w].data[5].w, lightConstants[i11.w].data[6].x);
                        i43.xyzw = uint4(lightConstants[i11.w].data[8].y, lightConstants[i11.w].data[8].z, lightConstants[i11.w].data[8].w, lightConstants[i11.w].data[9].x);
                        i44.xyzw = uint4(lightConstants[i11.w].data[9].y, lightConstants[i11.w].data[9].z, lightConstants[i11.w].data[9].w, lightConstants[i11.w].data[10].x);
                        i45.xy = lightConstants[i11.w].data[10].yz;
                        i41.x = asuint(dot(asfloat(i41.xyzw), asfloat(i20.xyzw)));
                        i41.y = asuint(dot(asfloat(i42.xyzw), asfloat(i20.xyzw)));
                        i20.xy = asuint(asfloat(i41.xy) / asfloat(i19.zz));
                        i20.xy = asuint(mad(asfloat(i20.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
                        i20.xy = asuint(asfloat(i44.zw) + asfloat(i20.xy));
                        i20.xy = asuint(asfloat(i44.xy) * asfloat(i20.xy));
                        i41.xy = asuint(asfloat(i12.ww) / asfloat(i43.xz));
                        i41.zw = asuint((-asfloat(i41.xy)) + (float2(1.0, 1.0)));
                        i41.zw = asfloat(i20.xy) >= asfloat(i41.zw) ? 0xffffffffu : 0u;
                        i41.xy = asfloat(i41.xy) >= asfloat(i20.xy) ? 0xffffffffu : 0u;
                        i41.xy = i41.xy | i41.zw;
                        i20.z = i41.y | i41.x;
                        i20.xy = asuint(saturate(asfloat(i20.xy)));
                        i41.xy = asuint(mad(asfloat(i20.xy), asfloat(i43.xz), asfloat(i43.yw)));
                        i20.x = asuint(asfloat(i19.z) * asfloat(i45.y));
                        i19.x = asuint(mad(asfloat(i45.x), asfloat(i19.z), asfloat(i19.x)));
                        i19.x = asuint(asfloat(i19.x) / asfloat(i20.x));
                      } else {
                        i20.z = 0xffffffffu;
                      }
                      i19.z = i21.w | i20.z;
                      if (i19.z == 0) {
                        i11.w = lightConstants[i11.w].data[1].w;
                        i19.x = asuint(max(asfloat(i19.x), 6.1035156e-05));
                        i11.w = i11.w & 65535u;
                        if (i6.w != 0) {
                          i20.z = asuint(float(i11.w));
                          i19.z = asuint(0);
                          i21.w = asuint(0);
                          while (true) {
                            i26.w = asint(i21.w) >= 8 ? 0xffffffffu : 0u;
                            if (i26.w != 0) break;
                            i42.x = asuint(dot(asfloat(icb[asint(i21.w)].xy), asfloat(i9.xy)));
                            i42.y = asuint(dot(asfloat(icb[asint(i21.w)].yx), asfloat(i9.xz)));
                            i20.xy = asuint(mad(asfloat(i42.xy), asfloat(i12.ww), asfloat(i41.xy)));
                            i20.x = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i20.xyz), asfloat(i19.x)));
                            i19.z = asuint(mad(asfloat(i20.x), 0.125, asfloat(i19.z)));
                            i21.w = asuint(asint(i21.w) + 1);
                          }
                        } else {
                          i41.z = asuint(float(i11.w));
                          i19.z = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i41.xyz), asfloat(i19.x)));
                        }
                        i11.w = asuint(asfloat(i19.z) * asfloat(i19.z));
                        i11.w = asuint(asfloat(i19.z) * asfloat(i11.w));
                      } else {
                        i11.w = asuint(1.0);
                      }
                      i13.w = asuint(asfloat(i11.w) * asfloat(i13.w));
                    }
                  }
                  i11.w = asuint(mad((-asfloat(i16.z)), asfloat(i2.x), 1.0));
                  i11.w = asuint(asfloat(i11.w) * asfloat(i11.w));
                  i11.w = asuint(mad((-asfloat(i11.w)), 0.62, 0.62));
                  i11.w = asuint((-asfloat(i16.z)) + asfloat(i11.w));
                  i11.w = asuint(mad(r5.y, asfloat(i11.w), asfloat(i16.z)));
                  i11.w = asuint(asfloat(i13.w) * asfloat(i11.w));
                  i33.x = i32.x;
                  i12.w = 0 < asfloat(i14.w) ? 0xffffffffu : 0u;
                  i20.xyz = asuint(mad(asfloat(i11.www), asfloat(i33.xyz), asfloat(i17.xyz)));
                  i11.w = asuint(saturate(dot(r7.xyz, asfloat(i40.xyz))));
                  i39.xyz = asuint(mad(asfloat(i39.xyz), asfloat(i9.www), r8.xyz));
                  i9.w = asuint(dot(asfloat(i39.xyz), asfloat(i39.xyz)));
                  i9.w = asuint(rsqrt(asfloat(i9.w)));
                  i39.xyz = asuint(asfloat(i9.www) * asfloat(i39.xyz));
                  i9.w = asuint(dot(asfloat(i39.xyz), r8.xyz));
                  i14.w = asuint(dot(r7.xyz, asfloat(i39.xyz)));
                  i16.z = asuint(mad(abs(asfloat(i14.w)), asfloat(i3.y), (-abs(asfloat(i14.w)))));
                  i14.w = asuint(mad(abs(asfloat(i14.w)), asfloat(i16.z), 1.0));
                  i16.z = asuint(mad(asfloat(i11.w), asfloat(i1.x), asfloat(i2.y)));
                  i14.w = asuint(asfloat(i14.w) * asfloat(i14.w));
                  i14.w = asuint(asfloat(i16.z) * asfloat(i14.w));
                  i14.w = asuint(rcp(asfloat(i14.w)));
                  i11.w = asuint(asfloat(i16.w) * asfloat(i11.w));
                  i11.w = asuint(asfloat(i11.w) * asfloat(i14.w));
                  i11.w = asuint(asfloat(i13.w) * asfloat(i11.w));
                  i39.xyz = asuint(mad(asfloat(i11.www), asfloat(i33.xyz), asfloat(i31.xyz)));
                  i9.w = asuint(saturate((-asfloat(i9.w)) + 1.0));
                  i13.w = asuint(asfloat(i9.w) * asfloat(i9.w));
                  i13.w = asuint(asfloat(i13.w) * asfloat(i13.w));
                  i9.w = asuint(asfloat(i9.w) * asfloat(i13.w));
                  i9.w = asuint(asfloat(i9.w) * asfloat(i11.w));
                  i40.xyz = asuint(mad(asfloat(i9.www), asfloat(i33.xyz), asfloat(i30.xyz)));
                  i17.xyz = i12.www ? i20.xyz : i17.xyz;
                  i30.xyz = i12.www ? i40.xyz : i30.xyz;
                  i31.xyz = i12.www ? i39.xyz : i31.xyz;
                }
              }
            }
            break;
            case 2:
            i20.xy = i35.zw;
            i20.z = i36.w;
            i20.xyz = asuint(asfloat(i20.xyz) + (-in_OFFPOSITION0.xyz));
            i9.w = asuint(dot(asfloat(i20.xyz), asfloat(i20.xyz)));
            i9.w = asuint(rsqrt(asfloat(i9.w)));
            i39.xyz = asuint(asfloat(i9.www) * asfloat(i20.xyz));
            i11.w = asuint(dot(r7.xyz, asfloat(i39.xyz)));
            i12.w = asuint(saturate(asfloat(i11.w)));
            i13.w = 0 < asfloat(i12.w) ? 0xffffffffu : 0u;
            if (i13.w != 0) {
              i39.xyzw = lightConstants[i8.w].data[7].yzwx;
              i40.xyzw = lightConstants[i8.w].data[8].zxyw;
              i41.xyz = i39.xyz;
              i41.w = i40.y;
              i13.w = asuint(dot(asfloat(i41.xyzw), asfloat(i18.xyzw)));
              i14.w = asfloat(i13.w) < 1.0 ? 0xffffffffu : 0u;
              if (i14.w != 0) {
                i42.xyz = asuint(float3(1.0, 1.0, 1.0));
                i14.w = asuint(0);
              } else {
                i43.xyzw = uint4(lightConstants[i8.w].data[11].x, lightConstants[i8.w].data[11].y, lightConstants[i8.w].data[11].z, lightConstants[i8.w].data[10].w);
                i44.xyzw = uint4(lightConstants[i8.w].data[12].z, lightConstants[i8.w].data[11].w, lightConstants[i8.w].data[12].x, lightConstants[i8.w].data[12].y);
                i45.xyzw = uint4(lightConstants[i8.w].data[12].w, lightConstants[i8.w].data[13].x, lightConstants[i8.w].data[13].y, lightConstants[i8.w].data[13].z);
                i16.z = lightConstants[i8.w].data[14].w;
                i46.xyz = asuint(asfloat(i32.yzw) + (-in_OFFPOSITION0.xyz));
                i16.w = asuint(asfloat(i35.x) * asfloat(i35.x));
                i19.x = asuint(dot(asfloat(i46.xyz), asfloat(i46.xyz)));
                i16.w = asuint(asfloat(i16.w) / asfloat(i19.x));
                i16.w = asuint(min(asfloat(i16.w), 1.0));
                i34.xy = asuint(saturate(mad(asfloat(i13.ww), asfloat(i34.xz), asfloat(i34.yw))));
                i34.zw = asuint(asfloat(i34.xy) * asfloat(i34.xy));
                i34.xy = asuint(mad(asfloat(i34.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
                i34.xy = asuint(asfloat(i34.xy) * asfloat(i34.zw));
                i16.w = asuint(asfloat(i16.w) * asfloat(i34.x));
                i16.w = asuint(asfloat(i34.y) * asfloat(i16.w));
                i36.w = i37.x;
                i34.x = asuint(dot(asfloat(i36.xyzw), asfloat(i18.xyzw)));
                i46.xyz = i37.yzw;
                i46.w = i38.w;
                i34.y = asuint(dot(asfloat(i46.xyzw), asfloat(i18.xyzw)));
                i21.xy = asuint(asfloat(i34.xy) / asfloat(i13.ww));
                i13.w = asfloat(i43.w) < 0.00048828125 ? 0xffffffffu : 0u;
                if (i13.w != 0) {
                  i44.y = i45.x;
                  i34.xy = asuint(saturate(mad(abs(asfloat(i21.xy)), asfloat(i44.zw), asfloat(i44.xy))));
                  i34.zw = asuint(asfloat(i34.xy) * asfloat(i34.xy));
                  i34.xy = asuint(mad(asfloat(i34.xy), (float2(-2.0, -2.0)), (float2(3.0, 3.0))));
                  i34.xy = asuint(asfloat(i34.xy) * asfloat(i34.zw));
                  i13.w = asuint(asfloat(i34.y) * asfloat(i34.x));
                } else {
                  i43.w = i44.y;
                  i34.xyzw = asuint(saturate(abs(asfloat(i21.yyxx)) * asfloat(i43.xyzw)));
                  i34.xyzw = asuint(log2(asfloat(i34.xyzw)));
                  i34.xyzw = asuint(asfloat(i34.xyzw) * asfloat(i44.xxxx));
                  i34.xyzw = asuint(exp2(asfloat(i34.xyzw)));
                  i34.xy = asuint(asfloat(i34.zw) + asfloat(i34.xy));
                  i34.xy = asuint(log2(asfloat(i34.xy)));
                  i34.xy = asuint(asfloat(i34.xy) * asfloat(i45.xx));
                  i34.xy = asuint(exp2(asfloat(i34.xy)));
                  i19.x = asuint(asfloat(i34.x) * asfloat(i44.z));
                  i21.w = asuint(mad(asfloat(i44.w), asfloat(i34.y), (-1.0)));
                  i19.x = asuint(mad(asfloat(i44.w), asfloat(i34.y), (-asfloat(i19.x))));
                  i19.x = asuint(saturate(asfloat(i21.w) / asfloat(i19.x)));
                  i21.w = asuint(asfloat(i19.x) * asfloat(i19.x));
                  i19.x = asuint(mad(asfloat(i19.x), (-2.0), 3.0));
                  i13.w = asuint(asfloat(i19.x) * asfloat(i21.w));
                }
                i14.w = asuint(asfloat(i13.w) * asfloat(i16.w));
                i13.w = i16.z & 255u;
                if (i13.w != 0) {
                  i34.xyz = uint3(lightConstants[i8.w].data[13].w, lightConstants[i8.w].data[14].x, lightConstants[i8.w].data[14].y);
                  i16.z = asuint(dot(asfloat(i45.yzw), asfloat(i21.xyz)));
                  i16.w = asuint(dot(asfloat(i34.xyz), asfloat(i21.xyz)));
                  i34.xy = asuint(frac(asfloat(i16.zw)));
                  i13.w = asuint(asint(i13.w) + (-1));
                  i34.z = asuint(float(i13.w));
                  i42.xyz = asuint(gCookieArray.SampleLevel(samplerLinear, asfloat(i34.xyz), 0).xyz);
                } else {
                  i42.xyz = asuint(float3(1.0, 1.0, 1.0));
                }
              }
              i32.yz = i33.yz;
              i21.xyw = asuint(asfloat(i42.xyz) * asfloat(i32.xyz));
              i13.w = 0 < asfloat(i14.w) ? 0xffffffffu : 0u;
              if (i13.w != 0) {
                i13.w = dxbc_ubfe(3u, 27u, i33.w);
                i13.w = asint(i13.w) != 1 ? 0xffffffffu : 0u;
                if (i13.w != 0) {
                  i13.w = asuint(mad(abs(asfloat(i11.w)), (-0.2), 0.4));
                  i22.xyz = asuint(mad(r7.xyz, asfloat(i13.www), in_OFFPOSITION0.xyz));
                  i39.xyz = i38.xyz;
                  i13.w = asuint(dot(asfloat(i39.xyzw), asfloat(i22.xyzw)));
                  i16.z = asuint(dot(asfloat(i41.xyzw), asfloat(i22.xyzw)));
                  i16.w = asfloat(i16.z) >= asfloat(i13.w) ? 0xffffffffu : 0u;
                  if (i16.w != 0) {
                    i40.y = lightConstants[i8.w].data[9].x;
                    i36.w = i37.x;
                    i32.x = asuint(dot(asfloat(i36.xyzw), asfloat(i22.xyzw)));
                    i38.xyz = i37.yzw;
                    i32.y = asuint(dot(asfloat(i38.xyzw), asfloat(i22.xyzw)));
                    i22.xy = asuint(asfloat(i32.xy) / asfloat(i16.zz));
                    i22.xy = asuint(saturate(mad(asfloat(i22.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5)))));
                    i22.xy = asuint(mad(asfloat(i22.xy), asfloat(i40.zw), asfloat(i40.xy)));
                    i8.w = asuint(asfloat(i13.w) / asfloat(i16.z));
                    i8.w = asuint(max(asfloat(i8.w), 6.1035156e-05));
                    i13.w = i33.w & 65535u;
                    if (i6.w != 0) {
                      i32.z = asuint(float(i13.w));
                      i16.zw = asuint(float2(0, 0));
                      while (true) {
                        i19.x = asint(i16.w) >= 8 ? 0xffffffffu : 0u;
                        if (i19.x != 0) break;
                        i34.x = asuint(dot(asfloat(icb[asint(i16.w)].xy), asfloat(i25.xy)));
                        i34.y = asuint(dot(asfloat(icb[asint(i16.w)].yx), asfloat(i25.xz)));
                        i32.xy = asuint(mad(asfloat(i34.xy), asfloat(i35.yy), asfloat(i22.xy)));
                        i19.x = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i32.xyz), asfloat(i8.w)));
                        i16.z = asuint(mad(asfloat(i19.x), 0.125, asfloat(i16.z)));
                        i16.w = asuint(asint(i16.w) + 1);
                      }
                    } else {
                      i22.z = asuint(float(i13.w));
                      i16.z = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i22.xyz), asfloat(i8.w)));
                    }
                    i8.w = asuint(asfloat(i16.z) * asfloat(i16.z));
                    i8.w = asuint(asfloat(i16.z) * asfloat(i8.w));
                  } else {
                    i8.w = asuint(1.0);
                  }
                } else {
                  i8.w = asuint(1.0);
                }
                i8.w = asuint(asfloat(i8.w) * asfloat(i14.w));
                i13.w = 0 < asfloat(i8.w) ? 0xffffffffu : 0u;
                if (i13.w != 0) {
                  i13.w = asuint(asfloat(i3.y) * asfloat(i33.x));
                  i13.w = asuint(asfloat(i12.w) * asfloat(i13.w));
                  i14.w = dxbc_ubfe(4u, 16u, i33.w);
                  i16.w = 0u < i14.w ? 0xffffffffu : 0u;
                  i16.w = i2.w & i16.w;
                  if (i16.w != 0) {
                    i14.w = asuint(asint(i14.w) + asint(numLights));
                    i14.w = asuint(asint(i14.w) + (-1));
                    i16.w = lightConstants[i14.w].data[3].y;
                    i32.xyzw = uint4(lightConstants[i14.w].data[4].y, lightConstants[i14.w].data[4].z, lightConstants[i14.w].data[4].w, lightConstants[i14.w].data[5].x);
                    i34.xyzw = uint4(lightConstants[i14.w].data[5].y, lightConstants[i14.w].data[5].z, lightConstants[i14.w].data[5].w, lightConstants[i14.w].data[6].x);
                    i35.xyzw = uint4(lightConstants[i14.w].data[6].y, lightConstants[i14.w].data[6].z, lightConstants[i14.w].data[6].w, lightConstants[i14.w].data[7].x);
                    i36.xyzw = uint4(lightConstants[i14.w].data[7].y, lightConstants[i14.w].data[7].z, lightConstants[i14.w].data[7].w, lightConstants[i14.w].data[8].x);
                    i37.xyzw = uint4(lightConstants[i14.w].data[8].y, lightConstants[i14.w].data[8].z, lightConstants[i14.w].data[8].w, lightConstants[i14.w].data[9].x);
                    i38.xyzw = uint4(lightConstants[i14.w].data[9].y, lightConstants[i14.w].data[9].z, lightConstants[i14.w].data[9].w, lightConstants[i14.w].data[10].x);
                    i19.x = asuint(mad(abs(asfloat(i11.w)), (-0.2), 0.4));
                    i23.xyz = asuint(mad(r7.xyz, asfloat(i19.xxx), in_OFFPOSITION0.xyz));
                    i22.x = asuint(dot(asfloat(i32.xyzw), asfloat(i23.xyzw)));
                    i22.y = asuint(dot(asfloat(i34.xyzw), asfloat(i23.xyzw)));
                    i19.x = asuint(dot(asfloat(i35.xyzw), asfloat(i23.xyzw)));
                    i22.z = asuint(dot(asfloat(i36.xyzw), asfloat(i23.xyzw)));
                    i23.x = asfloat(i22.z) < asfloat(i19.x) ? 0xffffffffu : 0u;
                    i22.xy = asuint(asfloat(i22.xy) / asfloat(i22.zz));
                    i22.xy = asuint(mad(asfloat(i22.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
                    i22.xy = asuint(asfloat(i38.zw) + asfloat(i22.xy));
                    i22.xy = asuint(asfloat(i38.xy) * asfloat(i22.xy));
                    i23.yz = asuint(asfloat(i16.ww) / asfloat(i37.xz));
                    i32.xy = asuint((-asfloat(i23.yz)) + (float2(1.0, 1.0)));
                    i32.xy = asfloat(i22.xy) >= asfloat(i32.xy) ? 0xffffffffu : 0u;
                    i23.yz = asfloat(i23.yz) >= asfloat(i22.xy) ? 0xffffffffu : 0u;
                    i23.yz = i23.yz | i32.xy;
                    i23.y = i23.z | i23.y;
                    i23.x = i23.x | i23.y;
                    if (i23.x == 0) {
                      i23.x = lightConstants[i14.w].data[1].w;
                      i23.yz = lightConstants[i14.w].data[10].yz;
                      i22.xy = asuint(saturate(asfloat(i22.xy)));
                      i32.xy = asuint(mad(asfloat(i22.xy), asfloat(i37.xz), asfloat(i37.yw)));
                      i14.w = asuint(asfloat(i22.z) * asfloat(i23.z));
                      i19.x = asuint(mad(asfloat(i23.y), asfloat(i22.z), asfloat(i19.x)));
                      i14.w = asuint(asfloat(i19.x) / asfloat(i14.w));
                      i14.w = asuint(max(asfloat(i14.w), 6.1035156e-05));
                      i19.x = i23.x & 65535u;
                      if (i6.w != 0) {
                        i22.z = asuint(float(i19.x));
                        i23.xy = asuint(float2(0, 0));
                        while (true) {
                          i23.z = asint(i23.y) >= 8 ? 0xffffffffu : 0u;
                          if (i23.z != 0) break;
                          i33.x = asuint(dot(asfloat(icb[asint(i23.y)].xy), asfloat(i26.xy)));
                          i33.y = asuint(dot(asfloat(icb[asint(i23.y)].yx), asfloat(i26.xz)));
                          i22.xy = asuint(mad(asfloat(i33.xy), asfloat(i16.ww), asfloat(i32.xy)));
                          i22.x = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i22.xyz), asfloat(i14.w)));
                          i23.x = asuint(mad(asfloat(i22.x), 0.125, asfloat(i23.x)));
                          i23.y = asuint(asint(i23.y) + 1);
                        }
                      } else {
                        i32.z = asuint(float(i19.x));
                        i23.x = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i32.xyz), asfloat(i14.w)));
                      }
                      i14.w = asuint(asfloat(i23.x) * asfloat(i23.x));
                      i14.w = asuint(asfloat(i23.x) * asfloat(i14.w));
                    } else {
                      i14.w = asuint(1.0);
                    }
                    i8.w = asuint(asfloat(i8.w) * asfloat(i14.w));
                  } else {
                    i14.w = dxbc_ubfe(4u, 20u, i33.w);
                    i16.w = 0u < i14.w ? 0xffffffffu : 0u;
                    i16.w = i2.z & i16.w;
                    if (i16.w != 0) {
                      i14.w = asuint(asint(i14.w) + asint(numLights));
                      i14.w = asuint(asint(i14.w) + (-1));
                      i16.w = lightConstants[i14.w].data[3].y;
                      i32.xyzw = uint4(lightConstants[i14.w].data[4].y, lightConstants[i14.w].data[4].z, lightConstants[i14.w].data[4].w, lightConstants[i14.w].data[5].x);
                      i33.xyzw = uint4(lightConstants[i14.w].data[5].y, lightConstants[i14.w].data[5].z, lightConstants[i14.w].data[5].w, lightConstants[i14.w].data[6].x);
                      i34.xyzw = uint4(lightConstants[i14.w].data[6].y, lightConstants[i14.w].data[6].z, lightConstants[i14.w].data[6].w, lightConstants[i14.w].data[7].x);
                      i35.xyzw = uint4(lightConstants[i14.w].data[7].y, lightConstants[i14.w].data[7].z, lightConstants[i14.w].data[7].w, lightConstants[i14.w].data[8].x);
                      i36.xyzw = uint4(lightConstants[i14.w].data[8].y, lightConstants[i14.w].data[8].z, lightConstants[i14.w].data[8].w, lightConstants[i14.w].data[9].x);
                      i37.xyzw = uint4(lightConstants[i14.w].data[9].y, lightConstants[i14.w].data[9].z, lightConstants[i14.w].data[9].w, lightConstants[i14.w].data[10].x);
                      i19.x = asuint(mad(abs(asfloat(i11.w)), (-0.2), 0.4));
                      i24.xyz = asuint(mad(r7.xyz, asfloat(i19.xxx), in_OFFPOSITION0.xyz));
                      i22.x = asuint(dot(asfloat(i32.xyzw), asfloat(i24.xyzw)));
                      i22.y = asuint(dot(asfloat(i33.xyzw), asfloat(i24.xyzw)));
                      i19.x = asuint(dot(asfloat(i34.xyzw), asfloat(i24.xyzw)));
                      i22.z = asuint(dot(asfloat(i35.xyzw), asfloat(i24.xyzw)));
                      i23.y = asfloat(i22.z) < asfloat(i19.x) ? 0xffffffffu : 0u;
                      i22.xy = asuint(asfloat(i22.xy) / asfloat(i22.zz));
                      i22.xy = asuint(mad(asfloat(i22.xy), (float2(0.5, -0.5)), (float2(0.5, 0.5))));
                      i22.xy = asuint(asfloat(i37.zw) + asfloat(i22.xy));
                      i22.xy = asuint(asfloat(i37.xy) * asfloat(i22.xy));
                      i24.xy = asuint(asfloat(i16.ww) / asfloat(i36.xz));
                      i32.xy = asuint((-asfloat(i24.xy)) + (float2(1.0, 1.0)));
                      i32.xy = asfloat(i22.xy) >= asfloat(i32.xy) ? 0xffffffffu : 0u;
                      i24.xy = asfloat(i24.xy) >= asfloat(i22.xy) ? 0xffffffffu : 0u;
                      i24.xy = i24.xy | i32.xy;
                      i23.z = i24.y | i24.x;
                      i23.y = i23.y | i23.z;
                      if (i23.y == 0) {
                        i23.y = lightConstants[i14.w].data[1].w;
                        i24.xy = lightConstants[i14.w].data[10].yz;
                        i22.xy = asuint(saturate(asfloat(i22.xy)));
                        i32.xy = asuint(mad(asfloat(i22.xy), asfloat(i36.xz), asfloat(i36.yw)));
                        i14.w = asuint(asfloat(i22.z) * asfloat(i24.y));
                        i19.x = asuint(mad(asfloat(i24.x), asfloat(i22.z), asfloat(i19.x)));
                        i14.w = asuint(asfloat(i19.x) / asfloat(i14.w));
                        i14.w = asuint(max(asfloat(i14.w), 6.1035156e-05));
                        i19.x = i23.y & 65535u;
                        if (i6.w != 0) {
                          i22.z = asuint(float(i19.x));
                          i23.yz = asuint(float2(0, 0));
                          while (true) {
                            i24.x = asint(i23.z) >= 8 ? 0xffffffffu : 0u;
                            if (i24.x != 0) break;
                            i24.x = asuint(dot(asfloat(icb[asint(i23.z)].xy), asfloat(i27.xy)));
                            i24.y = asuint(dot(asfloat(icb[asint(i23.z)].yx), asfloat(i27.xz)));
                            i22.xy = asuint(mad(asfloat(i24.xy), asfloat(i16.ww), asfloat(i32.xy)));
                            i22.x = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i22.xyz), asfloat(i14.w)));
                            i23.y = asuint(mad(asfloat(i22.x), 0.125, asfloat(i23.y)));
                            i23.z = asuint(asint(i23.z) + 1);
                          }
                        } else {
                          i32.z = asuint(float(i19.x));
                          i23.y = asuint(gSpotShadowmapArray.SampleCmpLevelZero(ShadowSamplerComparisonState, asfloat(i32.xyz), asfloat(i14.w)));
                        }
                        i14.w = asuint(asfloat(i23.y) * asfloat(i23.y));
                        i14.w = asuint(asfloat(i23.y) * asfloat(i14.w));
                      } else {
                        i14.w = asuint(1.0);
                      }
                      i8.w = asuint(asfloat(i8.w) * asfloat(i14.w));
                    }
                  }
                  i14.w = asuint(mad((-asfloat(i12.w)), asfloat(i2.x), 1.0));
                  i14.w = asuint(asfloat(i14.w) * asfloat(i14.w));
                  i14.w = asuint(mad((-asfloat(i14.w)), 0.62, 0.62));
                  i14.w = asuint((-asfloat(i12.w)) + asfloat(i14.w));
                  i14.w = asuint(mad(r5.y, asfloat(i14.w), asfloat(i12.w)));
                  i14.w = asuint(asfloat(i8.w) * asfloat(i14.w));
                  i11.w = 0 < asfloat(i11.w) ? 0xffffffffu : 0u;
                  i22.xyz = asuint(mad(asfloat(i14.www), asfloat(i21.xyw), asfloat(i17.xyz)));
                  i20.xyz = asuint(mad(asfloat(i20.xyz), asfloat(i9.www), r8.xyz));
                  i9.w = asuint(dot(asfloat(i20.xyz), asfloat(i20.xyz)));
                  i9.w = asuint(rsqrt(asfloat(i9.w)));
                  i20.xyz = asuint(asfloat(i9.www) * asfloat(i20.xyz));
                  i9.w = asuint(dot(asfloat(i20.xyz), r8.xyz));
                  i14.w = asuint(dot(r7.xyz, asfloat(i20.xyz)));
                  i16.w = asuint(mad(abs(asfloat(i14.w)), asfloat(i3.y), (-abs(asfloat(i14.w)))));
                  i14.w = asuint(mad(abs(asfloat(i14.w)), asfloat(i16.w), 1.0));
                  i12.w = asuint(mad(asfloat(i12.w), asfloat(i1.x), asfloat(i2.y)));
                  i14.w = asuint(asfloat(i14.w) * asfloat(i14.w));
                  i12.w = asuint(asfloat(i12.w) * asfloat(i14.w));
                  i12.w = asuint(rcp(asfloat(i12.w)));
                  i12.w = asuint(asfloat(i13.w) * asfloat(i12.w));
                  i8.w = asuint(asfloat(i8.w) * asfloat(i12.w));
                  i8.w = asuint(asfloat(i8.w) * 0.25);
                  i20.xyz = asuint(mad(asfloat(i8.www), asfloat(i21.xyw), asfloat(i31.xyz)));
                  i9.w = asuint(saturate((-asfloat(i9.w)) + 1.0));
                  i12.w = asuint(asfloat(i9.w) * asfloat(i9.w));
                  i12.w = asuint(asfloat(i12.w) * asfloat(i12.w));
                  i9.w = asuint(asfloat(i9.w) * asfloat(i12.w));
                  i8.w = asuint(asfloat(i8.w) * asfloat(i9.w));
                  i21.xyw = asuint(mad(asfloat(i8.www), asfloat(i21.xyw), asfloat(i30.xyz)));
                  i17.xyz = i11.www ? i22.xyz : i17.xyz;
                  i30.xyz = i11.www ? i21.xyw : i30.xyz;
                  i31.xyz = i11.www ? i20.xyz : i31.xyz;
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
    i10.yzw = i17.xyz;
    i28.xyz = i30.xyz;
    i29.xyz = i31.xyz;
    i5.w = asuint(asint(i5.w) + 32);
  }
  i2.xyz = asuint((-asfloat(i1.yzw)) + (float3(1.0, 1.0, 1.0)));
  i2.xyz = asuint(asfloat(i2.xyz) * asfloat(i28.xyz));
  i1.xyz = asuint(mad(asfloat(i29.xyz), asfloat(i1.yzw), asfloat(i2.xyz)));
  i0.xyz = asuint(mad(asfloat(i10.yzw), asfloat(i0.xyz), asfloat(i1.xyz)));
  i1.x = asuint(dot(asfloat(i0.xyz), float3(0.299, 0.587, 0.114)));
  i1.x = asuint(max(asfloat(i1.x), 0.0001));
  i1.w = asuint(max(asfloat(i1.x), relHDRExposure.x));
  i1.xyz = asuint(asfloat(i1.www) * asfloat(i4.xyz));
  i4.w = asuint(1.0);
  i1.xyzw = (uint4((relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u), (relativeHDR ? 0xffffffffu : 0u))) ? i1.xyzw : i4.xyzw;
  i0.xyz = asuint(asfloat(i0.xyz) + asfloat(i1.xyz));
  i1.w = asuint(asfloat(i1.w) * hdrScale);
  i1.w = asuint(max(asfloat(i1.w), 1.0));
  i1.xyz = asuint(asfloat(i1.xyz) / asfloat(i1.www));
  i1.x = asuint(saturate(dot(asfloat(i1.xyz), float3(0.299, 0.587, 0.114))));
  i1.w = asuint(asfloat(i0.w) + asfloat(i1.x));
  i0.w = 0 < fogConstants.atmosphereExtinctionIntensity ? 0xffffffffu : 0u;
  if (i0.w != 0) {
    i0.w = asuint(dot(in_OFFPOSITION0.xyz, in_OFFPOSITION0.xyz));
    i2.x = asuint(rsqrt(asfloat(i0.w)));
    i2.xyz = asuint(asfloat(i2.xxx) * in_OFFPOSITION0.xyz);
    i0.w = asuint(sqrt(asfloat(i0.w)));
    i2.w = 0 < fogConstants.blendAmount ? 0xffffffffu : 0u;
    if (i2.w != 0) {
      i3.xy = asuint(mad(asfloat(i0.ww), fogConstants.atmospherefogdistancedensityscale.xy, fogConstants.atmospherefogdistanceoffset.xy));
      i3.xy = asuint(asfloat(i3.xy) * fogConstants.atmospherefogdensityatcamera.xy);
      i2.w = 0.01 < abs(in_OFFPOSITION0.z) ? 0xffffffffu : 0u;
      i3.zw = asuint(in_OFFPOSITION0.zz * fogConstants.atmospherefogheightdensityscale.xy);
      i4.xy = asuint(asfloat(i3.zw) * (float2(-1.442695, -1.442695)));
      i4.xy = asuint(exp2(asfloat(i4.xy)));
      i4.xy = asuint((-asfloat(i4.xy)) + (float2(1.0, 1.0)));
      i3.zw = asuint(asfloat(i4.xy) / asfloat(i3.zw));
      i3.zw = asuint(asfloat(i3.zw) * asfloat(i3.xy));
      i3.xy = i2.ww ? i3.zw : i3.xy;
      i3.xzw = asuint(asfloat(i3.xxx) * fogConstants.atmosphereTotalDensity.xyz);
      i3.xzw = asuint(exp2(asfloat(i3.xzw)));
      i4.xyz = asuint(asfloat(i3.yyy) * fogConstants.atmosphereTotalDensity.xyz);
      i4.xyz = asuint(exp2(asfloat(i4.xyz)));
      i4.xyz = asuint((-asfloat(i3.xzw)) + asfloat(i4.xyz));
      i3.xyz = asuint(mad((float3(fogConstants.blendAmount, fogConstants.blendAmount, fogConstants.blendAmount)), asfloat(i4.xyz), asfloat(i3.xzw)));
    } else {
      i2.w = asuint(mad(asfloat(i0.w), fogConstants.atmospherefogdistancedensityscale.x, fogConstants.atmospherefogdistanceoffset.x));
      i2.w = asuint(asfloat(i2.w) * fogConstants.atmospherefogdensityatcamera.x);
      i3.w = 0.01 < abs(in_OFFPOSITION0.z) ? 0xffffffffu : 0u;
      i4.x = asuint(in_OFFPOSITION0.z * fogConstants.atmospherefogheightdensityscale.x);
      i4.y = asuint(asfloat(i4.x) * (-1.442695));
      i4.y = asuint(exp2(asfloat(i4.y)));
      i4.y = asuint((-asfloat(i4.y)) + 1.0);
      i4.x = asuint(asfloat(i4.y) / asfloat(i4.x));
      i4.x = asuint(asfloat(i2.w) * asfloat(i4.x));
      i2.w = i3.w ? i4.x : i2.w;
      i4.xyz = asuint(asfloat(i2.www) * fogConstants.atmosphereTotalDensity.xyz);
      i3.xyz = asuint(exp2(asfloat(i4.xyz)));
    }
    i3.xyz = asuint(mad(asfloat(i3.xyz), (float3(fogConstants.atmosphereExtinctionIntensity, fogConstants.atmosphereExtinctionIntensity, fogConstants.atmosphereExtinctionIntensity)), (float3(1.0, 1.0, 1.0))));
    i3.xyz = asuint(saturate(asfloat(i3.xyz) + (-(float3(fogConstants.atmosphereExtinctionIntensity, fogConstants.atmosphereExtinctionIntensity, fogConstants.atmosphereExtinctionIntensity)))));
    i2.x = asuint(dot(fogConstants.wldSunFogDir.xyz, -asfloat(i2.xyz)));
    i2.y = asuint(mad((-fogConstants.atmosphereMieSchlickK), fogConstants.atmosphereMieSchlickK, 1.0));
    i2.z = asuint(mad(fogConstants.atmosphereMieSchlickK, (-asfloat(i2.x)), 1.0));
    i2.z = asuint(asfloat(i2.z) * asfloat(i2.z));
    i2.z = asuint(asfloat(i2.z) * 12.566371);
    i2.y = asuint(asfloat(i2.y) / asfloat(i2.z));
    i0.w = asuint(asfloat(i0.w) + (-fogConstants.atmospherehazebasedist));
    i0.w = asuint(saturate(asfloat(i0.w) * fogConstants.atmospherehazefadedist));
    i0.w = asuint(asfloat(i0.w) * asfloat(i2.y));
    i2.x = asuint(saturate(asfloat(i2.x)));
    i2.x = asuint(mad(asfloat(i2.x), asfloat(i2.x), 1.0));
    i2.x = asuint(mad(asfloat(i2.x), 0.059683103, (-1.0)));
    i2.x = asuint(mad(fogConstants.atmospheresunstrength, asfloat(i2.x), 1.0));
    i2.yzw = asuint(asfloat(i0.www) * fogConstants.atmosphereMieDensity.xyz);
    i2.xyz = asuint(mad(asfloat(i2.xxx), fogConstants.atmosphereRayleighDensity.xyz, asfloat(i2.yzw)));
    i2.xyz = asuint(asfloat(i2.xyz) * (float3(fogConstants.atmosphereInScatterIntensity, fogConstants.atmosphereInScatterIntensity, fogConstants.atmosphereInScatterIntensity)));
    i4.xyz = asuint((-asfloat(i3.xyz)) + (float3(1.0, 1.0, 1.0)));
    i2.xyz = asuint(asfloat(i2.xyz) * asfloat(i4.xyz));
    i2.xyz = asuint(mad(asfloat(i0.xyz), asfloat(i3.xyz), asfloat(i2.xyz)));
  } else {
    i0.w = asuint(in_OFFPOSITION0.z * fogConstants.heightFalloff);
    i2.w = asuint(mad(fogConstants.heightFalloff, in_OFFPOSITION0.z, fogConstants.K0));
    i3.x = abs(asfloat(i0.w)) < 0.0001 ? 0xffffffffu : 0u;
    i3.y = asuint(min(asfloat(i2.w), 64.0));
    i3.y = asuint(asfloat(i3.y) * 1.442695);
    i3.y = asuint(exp2(asfloat(i3.y)));
    i3.z = asuint(saturate(fogConstants.K0b));
    i3.w = asfloat(i2.w) < 0 ? 0xffffffffu : 0u;
    i2.w = asuint(asfloat(i2.w) + 1.0);
    i2.w = i3.w ? i3.y : i2.w;
    i2.w = asuint(asfloat(i2.w) + (-fogConstants.K0b));
    i0.w = i3.x ? asuint(1.0) : i0.w;
    i0.w = asuint(asfloat(i2.w) / asfloat(i0.w));
    i0.w = i3.x ? i3.z : i0.w;
    i0.w = asuint(asfloat(i0.w) * fogConstants.expMul);
    i2.w = asuint(dot(in_OFFPOSITION0.xyz, in_OFFPOSITION0.xyz));
    i3.x = asuint(sqrt(asfloat(i2.w)));
    i0.w = asuint(mad(asfloat(i0.w), asfloat(i3.x), fogConstants.expAdd));
    i0.w = asuint(exp2(asfloat(i0.w)));
    i0.w = asuint(min(asfloat(i0.w), 1.0));
    i0.w = asuint((-asfloat(i0.w)) + 1.0);
    i2.w = asuint(rsqrt(asfloat(i2.w)));
    i3.xyz = asuint(asfloat(i2.www) * in_OFFPOSITION0.xyz);
    i2.w = asuint(dot(fogConstants.wldSunFogDir.xyz, asfloat(i3.xyz)));
    i2.w = asuint(saturate(mad(fogConstants.sunFogAngles.y, asfloat(i2.w), fogConstants.sunFogAngles.x)));
    i3.xyzw = asuint(fogConstants.fogColor.xyzw + (-fogConstants.sunFogColor.xyzw));
    i3.xyzw = asuint(mad(asfloat(i2.wwww), asfloat(i3.xyzw), fogConstants.sunFogColor.xyzw));
    i0.w = asuint(asfloat(i0.w) * asfloat(i3.w));
    i3.xyz = asuint((-asfloat(i0.xyz)) + asfloat(i3.xyz));
    i2.xyz = asuint(mad(asfloat(i0.www), asfloat(i3.xyz), asfloat(i0.xyz)));
  }
  i0.xyz = asuint(asfloat(i2.xyz) * relHDRExposure.yyy);
  i2.xyz = asfloat(i0.xyz) >= (float3(6.1035156e-05, 6.1035156e-05, 6.1035156e-05)) ? 0xffffffffu : 0u;
  i0.xyz = i0.xyz & i2.xyz;
  i0.xyz = asuint(min(asfloat(i0.xyz), (float3(65024.0, 65024.0, 64512.0))));
  i2.xyz = asuint(max(asfloat(i0.xyz), (float3(0, 0, 0))));
  i1.xyz = asuint(asfloat(i1.www) * asfloat(i2.xyz));
  i0.w = i1.w & 0x7f800000u;
  i0.w = asint(i0.w) == 2139095040 ? 0xffffffffu : 0u;
  i3.xyzw = asfloat(i1.xyzw) == (float4(0, 0, 0, 0)) ? 0xffffffffu : 0u;
  i3.xy = i3.zw & i3.xy;
  i2.w = i3.y & i3.x;
  i0.w = i0.w | i2.w;
  if (i0.w == 0) {
    i3.xy = uint2(in_SV_POSITION0.xy);
    i0.w = dxbc_bfi(1u, 16u, zFeatherComputeSprites, 0u);
    i0.w = asuint(asint(i0.w) + 1);
    {
      uint dxbc_before;
      InterlockedAdd(gOit_Pixels[i3.xy], i0.w, dxbc_before);
      i4.x = dxbc_before;
    }
    i3.zw = i4.xx & (uint2(65535u, 65535u));
    i0.w = i3.w < oitMaxEntries ? 0xffffffffu : 0u;
    if (i0.w != 0) {
      i0.w = asuint(max(asfloat(i1.z), asfloat(i1.y)));
      i0.w = asuint(max(asfloat(i0.w), asfloat(i1.x)));
      i0.w = asuint(abs(asfloat(i0.w)));
      i0.w = i0.w & 0x7f800000u;
      i0.w = asuint(asint(i0.w) + 8388608);
      i2.xyz = asuint(mad(asfloat(i2.xyz), asfloat(i1.www), asfloat(i0.www)));
      i2.x = dxbc_ubfe(8u, 15u, i2.x);
      i2.yz = i2.yz >> (uint2(15u, 15u));
      i2.yz = uint2(dxbc_bfi(8u, 8u, i2.y, 0u), dxbc_bfi(8u, 16u, i2.z, 0u));
      i2.x = asuint(asint(i2.y) + asint(i2.x));
      i2.x = asuint(asint(i2.z) + asint(i2.x));
      i0.w = asuint(asint(i0.w) << 1);
      i2.xzw = asuint(asint(i0.www) + asint(i2.xxx));
      i0.w = asuint(saturate(asfloat(i1.w)));
      i0.w = asuint(asfloat(i0.w) * 2046.0);
      i0.w = uint(asfloat(i0.w));
      i4.x = asuint(asint(in_SV_POSITION0.z) << 2);
      i0.w = i0.w & 2046u;
      i0.w = dxbc_bfi(11u, 0u, i0.w, i4.x);
      i2.y = dxbc_bfi(1u, 0u, zFeatherComputeSprites, i0.w);
      gOit_Nodes[i3.xyz] = i2.xy;
      i0.w = 0xffffffffu;
    } else {
      i0.w = asuint(0);
    }
  } else {
    i0.w = 0xffffffffu;
  }
  i1.xyz = asuint(asfloat(i1.www) * asfloat(i0.xyz));
  out_SV_TARGET0.xyzw = asfloat(i0.wwww ? (asuint(float4(0, 0, 0, 0))) : i1.xyzw);
  return;
}
