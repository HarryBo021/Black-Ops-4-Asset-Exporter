// reticle_dynamic_post_blur_t8 - game pixel shader, BO3's own (Weapons\reticle_dynamic.hlsl ps_main_FMP44JEHGFNVMHCUWY7NZUTMTB: CONFIG_UNLIT,
// MTL_BLEND_MODE_CUSTOM, POST_BLUR, NEW_COLOR_SCALE) decompiled with t7kb (McReaper's t7_dxbc); slots and constants are the stock
// program's. Changed (T8): the colour map is sampled at the mesh UV, as BO4's mesh-UV reticle variant does. Included by
// t8_reticle_dynamic_post_blur_ps.hlsl.
// Decompiled by github.com/McReaper/t7_dxbc

struct GpuShaderConstantSet
{
  float4 scriptVector0;
  float4 scriptVector1;
  float4 scriptVector2;
  float4 scriptVector3;
  float4 scriptVector4;
  float4 scriptVector5;
  float4 scriptVector6;
  float4 scriptVector7;
  float4 weaponParam0;
  float4 weaponParam1;
  float4 weaponParam2;
  float4 weaponParam3;
  float4 weaponParam4;
  float4 weaponParam5;
  float4 weaponParam6;
  float4 weaponParam7;
  float4 characterParam0;
  float4 characterParam1;
  float4 characterParam2;
  float4 characterParam3;
  float4 characterParam4;
  float4 characterParam5;
  float4 characterParam6;
  float4 characterParam7;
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
float3 Glow_Color;
float Noise_Scale;
float Color_Map_Scale;
float Glow_Falloff;
float Color_Map_Noise;
float Background;
float3 Reticle_Color;
float Reticle_Color_Multiplier;
float Glow_Color_Multiplier;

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

SamplerState Detail_Map_Sampler : register(s1);
SamplerState Color_Map_Sampler : register(s2);
StructuredBuffer<GpuShaderConstantSet> shaderConstantSetBuffer : register(t0);
StructuredBuffer<ModelInstanceData> modelInstanceBuffer : register(t4);
Texture2D<float4> Detail_Map : register(t6);
Texture2D<float4> Color_Map : register(t7);

void ps_main(float4 in_SV_POSITION0 : SV_POSITION0,
  float2 in_TEXCOORD0 : TEXCOORD0,
  float2 in_TEXCOORD1 : TEXCOORD1,
  float in_TEXCOORD2 : TEXCOORD2,
  nointerpolation uint in_TEXCOORD3 : TEXCOORD3,
  out float4 out_SV_TARGET0 : SV_TARGET0)
{
  float4 r1, r2, r3;
  uint4 i0, i1;
  
  // T8: BO4's reticle_dynamic_post_blur (#c78950f1) maps the reticle by the mesh's own UVs - its vertex shader packs the
  // projected uv (0.5 +- sin(angle) * Color_Map_Scale, as BO3's) as mesh uv + projected * 0.0001 and the pixel shader samples that
  float2 t8_uv = in_TEXCOORD0.xy + in_TEXCOORD1.xy * 0.0001;
  i0.xy = t8_uv < (float2(0, 0)) ? 0xffffffffu : 0u;
  i0.zw = (float2(1.0, 1.0)) < t8_uv ? 0xffffffffu : 0u;
  i0.x = i0.z | i0.x;
  i0.x = i0.y | i0.x;
  i0.x = i0.w | i0.x;
  i0.yzw = asuint(Color_Map.Sample(Color_Map_Sampler, t8_uv).xyz);
  i0.xyz = i0.xxx ? (asuint(float3(0, 0, 0))) : i0.yzw;
  i0.y = asuint(log2(abs(asfloat(i0.y))));
  i0.y = asuint(asfloat(i0.y) * Glow_Falloff);
  i0.y = asuint(exp2(asfloat(i0.y)));
  r1.xyz = asfloat(i0.yyy) * Glow_Color.xyz;
  r1.xyz = r1.xyz * (float3(Glow_Color_Multiplier, Glow_Color_Multiplier, Glow_Color_Multiplier));
  i0.yw = asuint(in_TEXCOORD0.xy * (float2(Noise_Scale, Noise_Scale)));
  i0.y = asuint(Detail_Map.Sample(Detail_Map_Sampler, asfloat(i0.yw)).x);
  r1.xyz = asfloat(i0.yyy) * r1.xyz;
  i0.y = asuint(mad((-Color_Map_Noise), asfloat(i0.y), 1.0));
  r2.xyz = asfloat(i0.xxx) * Reticle_Color.xyz;
  r3.w = asfloat(i0.z) * Background;
  i0.xzw = asuint(r2.xyz * (float3(Reticle_Color_Multiplier, Reticle_Color_Multiplier, Reticle_Color_Multiplier)));
  r3.xyz = mad(asfloat(i0.xzw), asfloat(i0.yyy), r1.xyz);
  i0.x = modelInstanceBuffer[in_TEXCOORD3.x].shaderConstantSet;
  i0.y = asuint(shaderConstantSetBuffer[i0.x].weaponParam0.y);
  i0.x = asuint(shaderConstantSetBuffer[i0.x].weaponParam0.w);
  i0.x = asuint(saturate(asfloat(i0.x) + asfloat(i0.x)));
  i0.y = asuint((-asfloat(i0.y)) + 1.0);
  {
    float4 dxbc_v = asfloat(i0.yyyy) * r3.xyzw;
    r1.xyz = dxbc_v.xyz;
    i1.w = asuint(dxbc_v.w);
  }
  i0.xyzw = asuint(asfloat(i0.xxxx) * (float4(r1.x, r1.y, r1.z, asfloat(i1.w))));
  r1.xyz = saturate(asfloat(i0.xyz));
  r1.xyz = r1.xyz * (float3(32768.0, 32768.0, 32768.0));
  i1.w = 0 < relHDRExposure.w ? 0xffffffffu : 0u;
  out_SV_TARGET0.xyz = asfloat(i1.www ? asuint(r1.xyz) : i0.xyz);
  out_SV_TARGET0.w = asfloat(i0.w);
  return;
}
