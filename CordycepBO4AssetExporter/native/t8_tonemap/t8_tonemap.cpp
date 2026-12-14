// t8_tonemap.dll - BO4's tonemap and bloom placement for BO3, loaded from the map's UI Lua with package.loadlib.
//
// Why (research\bo4_tonemap_bloom.md): BO3 and BO4 put the same values in the scene buffer (same exposure maths, same effect
// shaders), but BO3's last post pass (bloom_bloom_apply_lut) runs every colour channel through a fixed filmic curve on its own and
// adds the bloom after it, so very bright coloured light clips to white with a big halo. BO4 (bloom_colorgrade_lut3d +
// create_tonemap_luts_compute) adds the bloom in linear HDR first, then tonemaps brightness only (ITU-R BT.2390 EETF in ICtCp),
// keeping hue - a hot yellow glow stays yellow.
//
// What it does: finds BO3's bloom_bloom_apply_lut pixel shaders in memory (by their bytecode - the fastfile keeps it next to the
// D3D shader object), compiles a replacement with BO4's maths on BO3's own D3D11 device, and swaps it in whenever BO3 binds the
// original (ID3D11DeviceContext::PSSetShader). BO3's scene fetch, vignette / lens distortion, auto exposure, overlay, colour LUT
// (map grading and visionsets) and the second output (luma) are kept exactly; only the curve and where the bloom goes change.
// BO4's SDR settings: black 0 nits, peak 100 nits (r_minLumSDR / r_maxLumSDR defaults), scene 1.0 = 100 nits.
//
// It also gives BO3's effect sprites BO4's glow maths: BO3's oit_apply compute shaders (where "compute sprite" effects are
// shaded) are found the same way, patched at the bytecode level (see "BO4's sprite glow maths" below) and swapped in at
// ID3D11DeviceContext::CSSetShader. A/B switches: t8_tonemap_off.txt / t8_oit_off.txt next to the DLL at game start.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <d3dcompiler.h>
#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdarg.h>
#include <math.h>
#include <stdlib.h>

#pragma comment(lib, "d3d11.lib")
#pragma comment(lib, "d3dcompiler.lib")

static HMODULE g_self;

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH) { g_self = module; DisableThreadLibraryCalls(module); }
    return TRUE;
}

static void Log(const char* fmt, ...)
{
    char path[MAX_PATH];
    DWORD n = GetModuleFileNameA(g_self, path, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return;
    char* slash = strrchr(path, '\\');
    if (!slash) return;
    strcpy_s(slash + 1, MAX_PATH - (slash + 1 - path), "t8_tonemap.log");
    FILE* f = nullptr;
    if (fopen_s(&f, path, "a") != 0 || !f) return;
    SYSTEMTIME t; GetLocalTime(&t);
    fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d  ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    va_list a; va_start(a, fmt); vfprintf(f, fmt, a); va_end(a);
    fputc('\n', f);
    fclose(f);
}

// ---------------------------------------------------------------- the replacement pixel shader (BO3 interface, BO4 maths)
static const char kHlsl[] = R"HLSL(
SamplerState bilinearClamp : register(s0);
Texture2D codeTexture0 : register(t0);   // overlay (screen blend, as BO3)
Texture3D codeTexture1 : register(t1);   // BO3's colour LUT (map grading / visionsets)
Texture2D codeTexture2 : register(t2);   // HDR scene
Texture2D codeTexture4 : register(t4);   // bloom
#if LENS
cbuffer PostFxCBuffer : register(b8) { float4 postFxControl0; float4 postFxControl1; };
#endif

struct PSIn { float2 uv : TEXCOORD0; nointerpolation float exposure : TEXCOORD1; float4 pos : SV_POSITION; };
struct PSOut { float3 color : SV_Target0; float luma : SV_Target1; };

static const float3x3 R709to2020 = { 0.627404, 0.329283, 0.043313,  0.069097, 0.919540, 0.011362,  0.016391, 0.088013, 0.895595 };
static const float3x3 R2020toLMS = { 0.412109, 0.523926, 0.063965,  0.166748, 0.720459, 0.112793,  0.024170, 0.075439, 0.900391 };
static const float3x3 LMStoR2020 = { 3.436607, -2.506452, 0.069845,  -0.791330, 1.983600, -0.192271,  -0.025950, -0.098914, 1.124864 };
static const float3x3 R2020to709 = { 1.660491, -0.587641, -0.072850,  -0.124550, 1.132900, -0.008349,  -0.018151, -0.100579, 1.118730 };

float3 PQEncode(float3 y) { y = pow(max(y, 0), 0.1593017578125); return pow((0.8359375 + 18.8515625 * y) / (1 + 18.6875 * y), 78.84375); }
float PQEncode1(float y) { return PQEncode(y.xxx).x; }
float3 PQDecode(float3 e) { e = pow(max(e, 0), 1 / 78.84375); return pow(max(e - 0.8359375, 0) / (18.8515625 - 18.6875 * e), 1 / 0.1593017578125); }

// BO4 create_tonemap_luts_compute (SDR branch): BT.2390 EETF on ICtCp intensity, saturation kept in proportion.
// In: Rec.2020 linear nits. Out: Rec.2020 linear, 0..1 = black..white nits.
float3 Bo4Tonemap(float3 nits)
{
    const float minLum = 0, maxLum = 100, blackNits = 0, whiteNits = 100;
    float3 lms = PQEncode(min(mul(R2020toLMS, nits) * 1e-4, 1));
    float I = 0.5 * (lms.x + lms.y);
    float Ct = dot(lms, float3(1.613770, -3.323486, 1.709717));
    float Cp = dot(lms, float3(4.378174, -4.245605, -0.132568));
    float maxPQ = PQEncode1(maxLum * 1e-4), minPQ = PQEncode1(minLum * 1e-4);
    float ks = 1.5 * maxPQ - 0.5;
    float e = I;
    if (I >= ks)
    {
        float t = (I - ks) / (1 - ks), t2 = t * t, t3 = t2 * t;
        e = (t3 - t2 - t + 1) * ks + (t3 - 2 * t2 + t) + (3 * t2 - 2 * t3) * maxPQ;
    }
    float e3 = e + minPQ * pow(1 - e, 4);
    float s = I > 1e-6 && e3 > 1e-6 ? min(e3 / I, I / e3) : 1;
    Ct *= s; Cp *= s;
    float3 lms2 = float3(e3 + 0.008609 * Ct + 0.111030 * Cp, e3 - 0.008609 * Ct - 0.111030 * Cp, e3 + 0.560031 * Ct - 0.320627 * Cp);
    float3 rgb = mul(LMStoR2020, PQDecode(lms2) * 10000);
    return max((rgb - blackNits) / (whiteNits - blackNits), 0);
}

float3 Rec709Oetf(float3 v) { return saturate(v < 0.018054 ? v * 4.5 : 1.099297 * pow(max(v, 0), 0.45) - 0.099297); }

PSOut main(PSIn i)
{
    // BO3's scene fetch, unchanged
#if LENS
    float4 p = i.uv.xyxy * 2 - 1;
    float2 q = p.zw * p.zw * postFxControl0.xy;
    float r = sqrt(q.x + q.y), r2 = r * r;
    float k = r2 * postFxControl1.x + r * r2 * postFxControl1.y + r2 * r2 * postFxControl1.z + postFxControl1.w;
    p = p * (k * postFxControl0.zzww) * 0.5 + 0.5;
    float3 scene = float3(codeTexture2.Sample(bilinearClamp, p.xy).xy, codeTexture2.Sample(bilinearClamp, p.zw).z);
#else
    float3 scene = codeTexture2.Sample(bilinearClamp, i.uv).xyz;
#endif
    // BO3's auto exposure, then the bloom added in linear HDR before the tonemap (BO4's order; BO3 added it after)
    float3 hdr = scene * i.exposure + codeTexture4.Sample(bilinearClamp, i.uv).xyz * (1.0 / 32768);

    // BO4 bloom_colorgrade_lut3d: Rec.2020 scene, x0.01 into PQ space (1.0 = 100 nits), soft roll-off above 87.5
    float3 b = max(mul(R709to2020, hdr), 0);
    float3 scaled = b * 0.01;
    if (max(scaled.x, max(scaled.y, scaled.z)) > 0.875)
        scaled = b > 87.5 ? max(0.875 + 0.125 * (1 - exp(10.098866 - 0.115416 * b)), 0) : scaled;
    float3 graded = Rec709Oetf(saturate(mul(R2020to709, Bo4Tonemap(scaled * 10000))));

    // BO3's overlay (screen blend) and colour LUT, unchanged
    float3 o = saturate(codeTexture0.Sample(bilinearClamp, i.uv).xyz * (1.0 / 256));
    graded = graded + o - graded * o;
    PSOut r0;
    r0.color = codeTexture1.Sample(bilinearClamp, graded * 0.96875 + 0.015625).xyz;
    // BO3's second output: CIE L* of the result
    float y = dot(r0.color, float3(0.000006, 0.000022, 0.000002));
    float f = y > 0.008856 ? pow(y, 1.0 / 3) : y * 7.787037 + 0.137931;
    r0.luma = f * 1.16 - 0.16;
    return r0;
}
)HLSL";

// ---------------------------------------------------------------- finding BO3's bloom_bloom_apply_lut shaders
enum Variant { VAR_PLAIN, VAR_LENS, VAR_SKIP };
struct Found { uint8_t* blob; uint32_t size; Variant variant; ID3D11PixelShader* original; ID3D11PixelShader* replacement; };
static Found g_found[32];
static int g_foundCount;

static bool Readable(const MEMORY_BASIC_INFORMATION& m)
{
    if (m.State != MEM_COMMIT || (m.Protect & (PAGE_NOACCESS | PAGE_GUARD))) return false;
    return (m.Protect & (PAGE_READONLY | PAGE_READWRITE | PAGE_WRITECOPY | PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_EXECUTE_WRITECOPY)) != 0;
}

static bool HasFloat(const uint8_t* p, uint32_t n, float v)
{
    for (uint32_t i = 0; i + 4 <= n; i += 4) { float f; memcpy(&f, p + i, 4); if (f == v || (f > v - 1e-5f && f < v + 1e-5f)) return true; }
    return false;
}

static bool HasString(const uint8_t* p, uint32_t n, const char* s)
{
    size_t l = strlen(s);
    for (uint32_t i = 0; i + l <= n; i++) if (memcmp(p + i, s, l) == 0) return true;
    return false;
}

// BO3 oit_apply compute shaders seen by the scan. The same bytecode sits in memory many times (2026-11-13 log: 78 copies of
// ~24 shaders), so each distinct shader (keyed by its DXBC hash) is copied and patched once, and every address is kept.
struct OitShader { uint8_t key[16]; uint32_t size; uint8_t* copy; uint8_t* patched; uint32_t patchedSize; int alphaSites, lumSites; };
static OitShader g_oitShaders[64];
static int g_oitShaderCount;
struct OitBlob { uint8_t* blob; int shader; };
static OitBlob g_oitBlobs[1024];
static int g_oitBlobCount;
// the live D3D compute shaders found for them (filled on the setup thread before the hook goes in; read-only afterwards
// except replacement / failed, which only the render thread touches)
struct OitObject { ID3D11ComputeShader* original; int shader; ID3D11ComputeShader* replacement; bool failed; };
static OitObject g_oitObjects[256];
static int g_oitObjectCount;

static void NoteComputeCandidate(uint8_t* p, uint32_t size)
{
    for (int i = 0; i < g_oitBlobCount; i++) if (g_oitBlobs[i].blob == p) return;
    if (g_oitBlobCount >= 1024) return;
    int s = -1;
    for (int i = 0; i < g_oitShaderCount; i++) if (g_oitShaders[i].size == size && memcmp(g_oitShaders[i].key, p + 4, 16) == 0) { s = i; break; }
    if (s < 0)
    {
        if (g_oitShaderCount >= 64) return;
        uint8_t* copy = (uint8_t*)malloc(size);
        if (!copy) return;
        memcpy(copy, p, size);
        OitShader& f = g_oitShaders[g_oitShaderCount];
        memset(&f, 0, sizeof f);
        memcpy(f.key, p + 4, 16); f.size = size; f.copy = copy;
        s = g_oitShaderCount++;
    }
    g_oitBlobs[g_oitBlobCount].blob = p; g_oitBlobs[g_oitBlobCount].shader = s; g_oitBlobCount++;
}

// a DXBC blob at p (already seen to start with "DXBC"): is it one of BO3's bloom_bloom_apply_lut pixel shaders, or a compute
// shader that may be oit_apply (it has the 1e30 "empty slot" marker and the Rec.601 luminance weights)?
static void CheckBlob(uint8_t* p, size_t avail)
{
    __try
    {
        uint32_t size = *(uint32_t*)(p + 24), chunks = *(uint32_t*)(p + 28);
        if (size < 64 || size > (1u << 20) || size > avail || chunks == 0 || chunks > 16) return;
        {
            uint8_t* code = nullptr;
            for (uint32_t c = 0; c < chunks; c++)
            {
                uint32_t off = *(uint32_t*)(p + 32 + c * 4);
                if (off + 12 > size) return;
                if (memcmp(p + off, "SHEX", 4) == 0 || memcmp(p + off, "SHDR", 4) == 0) code = p + off + 8;
            }
            if (code && (*(uint32_t*)code >> 16) == 5) // program type 5 = compute shader
            {
                if (size >= 4096 && HasFloat(p, size, 1e30f) && HasFloat(p, size, 0.299f) && HasFloat(p, size, 0.587f)) NoteComputeCandidate(p, size);
                return;
            }
        }
        if (size > 65536) return;
        // the curve BO3's apply_lut uses (log encode + polynomial) and the resources it binds
        if (!HasFloat(p, size, 0.072703f) || !HasFloat(p, size, 0.598206f) || !HasFloat(p, size, 7.712947f) || !HasFloat(p, size, -19.311527f)) return;
        if (!HasString(p, size, "codeTexture1") || !HasString(p, size, "codeTexture4")) return;
        uint8_t* shex = nullptr;
        for (uint32_t c = 0; c < chunks; c++)
        {
            uint32_t off = *(uint32_t*)(p + 32 + c * 4);
            if (off + 8 > size) return;
            if (memcmp(p + off, "SHEX", 4) == 0 || memcmp(p + off, "SHDR", 4) == 0) shex = p + off + 8;
        }
        if (!shex || (*(uint32_t*)shex >> 16) != 0) return; // program type 0 = pixel shader
        for (int i = 0; i < g_foundCount; i++) if (g_found[i].blob == p) return;
        if (g_foundCount >= 32) return;
        Found& f = g_found[g_foundCount++];
        f.blob = p; f.size = size; f.original = nullptr; f.replacement = nullptr;
        f.variant = HasString(p, size, "gridTex2D") ? VAR_SKIP : HasString(p, size, "PostFxCBuffer") ? VAR_LENS : VAR_PLAIN;
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {}
}

static void ScanRegionForBlobs(uint8_t* base, size_t size)
{
    __try
    {
        for (size_t i = 0; i + 64 <= size; i += 4)
            if (*(uint32_t*)(base + i) == 0x43425844u) CheckBlob(base + i, size - i); // "DXBC"
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {}
}

// BO3 PC keeps each pixel shader's bytecode right after its header (seen in game 2026-11-11):
//   blob - 0x18: ID3D11PixelShader* (null for permutations never created)
//   blob - 0x10: pointer to the bytecode (= blob)
//   blob - 0x08: bytecode size
// The header must point back at the blob with the right size, and the object's function table must be inside d3d11.dll,
// before anything is called on it. (An earlier build asked unverified nearby pointers "are you a shader?" - that ran random
// graphics-driver code and froze the PC. Never call anything on an unverified pointer.)
static uint8_t* g_d3d11Lo; static uint8_t* g_d3d11Hi;

static bool InD3D11(const void* p) { return (const uint8_t*)p >= g_d3d11Lo && (const uint8_t*)p < g_d3d11Hi; }

// the verified D3D shader object in front of a blob, or null (nothing is called on it)
static void* ResolveObject(uint8_t* blob, uint32_t size, const char* kind, bool quietUnused)
{
    __try
    {
        uint8_t* h = blob - 0x18;
        MEMORY_BASIC_INFORMATION m;
        if (!VirtualQuery(h, &m, sizeof m) || !Readable(m) || (uint8_t*)m.BaseAddress > h) return nullptr;
        if (*(uint8_t**)(blob - 0x10) != blob || *(uint32_t*)(blob - 0x08) != size) { Log("  blob %p: header doesn't point back at it - left alone", blob); return nullptr; }
        uint8_t* obj = *(uint8_t**)h;
        if (!obj) { if (!quietUnused) Log("  blob %p: no D3D shader created for it (unused permutation)", blob); return nullptr; }
        if (((uintptr_t)obj & 7) || !VirtualQuery(obj, &m, sizeof m) || !Readable(m)) { Log("  blob %p: shader pointer %p not readable - left alone", blob, obj); return nullptr; }
        void* vtable = *(void**)obj;
        if (!InD3D11(vtable)) { Log("  blob %p: object %p isn't a d3d11.dll object (vtable %p) - left alone", blob, obj, vtable); return nullptr; }
        Log("  blob %p: D3D %s shader %p", blob, kind, obj);
        return obj;
    }
    __except (EXCEPTION_EXECUTE_HANDLER) { Log("  blob %p: header unreadable - left alone", blob); }
    return nullptr;
}

static void ResolveHeader(Found& f) { f.original = (ID3D11PixelShader*)ResolveObject(f.blob, f.size, "pixel", false); }

// ---------------------------------------------------------------- BO4's sprite glow maths in BO3's oit_apply (bytecode patch)
// Effect sprites ("compute sprites") are shaded in the oit_apply compute shader in both games (research\bo4_tonemap_bloom.md,
// "The Mk2-V ball"). Comparing the two shaders, BO4's glow differs from BO3's in two places:
//   1. BO4 multiplies the glow once more by lerp(2^-17, 1, a), a = the sprite's alpha x fade (alpha graph or dissolved alpha,
//      times the depth feather / distance fades) - every BO4 permutation does it, constants 0x37000000 / 0x3F7FFF80.
//      BO3 has the glow at a^2, BO4 at a^3: the faint, feathered outside of a hot glow card fades out much sooner.
//   2. The relative-HDR term max(lum(colour), relHDR.x) uses the particle's own colour in BO4, the lit colour in BO3.
// BO3's oit_apply glow block always reads (all 48 sites in the 36 shipped permutations):
//      ubfe T, l(1), l(30), F      glow on?
//      if_nz T
//        mul A, A, S               A = fade x alpha
//        ushr T, F, l(31)          (T is rewritten here, so it is free just before)
//        ...  dp3 L, LIT.xyzx, l(0.299, 0.587, 0.114, 0)  ...  mad LIT.xyz, RAW.xyzx, G, LIT.xyzx
// Patch: insert "mad T, A, 1-2^-17, 2^-17 ; mul A, A, T" before the ushr, and point the dp3 at RAW. DXBC flow control is
// structured (no jump offsets), so inserting instructions is safe; the SHEX length, chunk offsets, container size and the
// DXBC checksum are rebuilt. Checked offline on all 36 stock permutations (checksum code reproduces the stored hashes, WARP
// creates every patched shader, disassembly shows exactly the two edits).
static uint32_t RotL(uint32_t x, int c) { return (x << c) | (x >> (32 - c)); }
static void Md5Block(uint32_t st[4], const uint32_t m[16])
{
    static const int S[64] = { 7,12,17,22,7,12,17,22,7,12,17,22,7,12,17,22, 5,9,14,20,5,9,14,20,5,9,14,20,5,9,14,20,
                               4,11,16,23,4,11,16,23,4,11,16,23,4,11,16,23, 6,10,15,21,6,10,15,21,6,10,15,21,6,10,15,21 };
    static uint32_t K[64]; static bool init = false;
    if (!init) { for (int i = 0; i < 64; i++) K[i] = (uint32_t)(long long)floor(fabs(sin((double)(i + 1))) * 4294967296.0); init = true; }
    uint32_t a = st[0], b = st[1], c = st[2], d = st[3];
    for (int i = 0; i < 64; i++)
    {
        uint32_t f; int g;
        if (i < 16) { f = (b & c) | (~b & d); g = i; }
        else if (i < 32) { f = (d & b) | (~d & c); g = (5 * i + 1) % 16; }
        else if (i < 48) { f = b ^ c ^ d; g = (3 * i + 5) % 16; }
        else { f = c ^ (b | ~d); g = (7 * i) % 16; }
        uint32_t t = d; d = c; c = b; b = b + RotL(a + f + K[i] + m[g], S[i]); a = t;
    }
    st[0] += a; st[1] += b; st[2] += c; st[3] += d;
}
static void DxbcChecksum(const uint8_t* blob, uint32_t total, uint32_t out[4])
{
    const uint8_t* p = blob + 20; uint32_t size = total - 20, bits = size * 8;
    uint32_t st[4] = { 0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476 }, w[16];
    uint32_t full = size / 64 * 64;
    for (uint32_t o = 0; o < full; o += 64) { memcpy(w, p + o, 64); Md5Block(st, w); }
    uint32_t last = size - full; uint8_t blk[64];
    memset(blk, 0, 64);
    if (last >= 56)
    {
        memcpy(blk, p + full, last); blk[last] = 0x80; memcpy(w, blk, 64); Md5Block(st, w);
        memset(blk, 0, 64); memcpy(blk, &bits, 4); uint32_t t = (bits >> 2) | 1; memcpy(blk + 60, &t, 4); memcpy(w, blk, 64); Md5Block(st, w);
    }
    else
    {
        memcpy(blk, &bits, 4); memcpy(blk + 4, p + full, last); blk[4 + last] = 0x80; uint32_t t = (bits >> 2) | 1; memcpy(blk + 60, &t, 4);
        memcpy(w, blk, 64); Md5Block(st, w);
    }
    memcpy(out, st, 16);
}
static bool DxbcChecksumOk(const uint8_t* blob, uint32_t total) { uint32_t h[4]; DxbcChecksum(blob, total, h); return memcmp(h, blob + 4, 16) == 0; }

static uint32_t OpOf(uint32_t t) { return t & 0x7FF; }
static uint32_t InstrLen(const uint32_t* c, uint32_t i, uint32_t n) { if (OpOf(c[i]) == 0x35) return i + 1 < n ? c[i + 1] : 0; return (c[i] >> 24) & 0x7F; }
// a plain temp register operand (no modifiers, 1D immediate index) with one component (mask, select_1 or a xxxx swizzle)
static bool TempOp(const uint32_t* c, uint32_t i, uint32_t n, int& reg, int& comp)
{
    if (i + 1 >= n) return false;
    uint32_t t = c[i];
    if ((t & 0x80000000u) || ((t >> 12) & 0xFF) != 0 || ((t >> 20) & 3) != 1 || ((t >> 22) & 7) != 0 || (t & 3) != 2) return false;
    uint32_t mode = (t >> 2) & 3, sel = (t >> 4) & 0xFF; reg = (int)c[i + 1];
    if (mode == 0) { if (sel == 1) comp = 0; else if (sel == 2) comp = 1; else if (sel == 4) comp = 2; else if (sel == 8) comp = 3; else return false; }
    else if (mode == 2) comp = (int)(sel & 3);
    else if (mode == 1) { int x = (int)(sel & 3); if ((int)((sel >> 2) & 3) != x || (int)((sel >> 4) & 3) != x || (int)((sel >> 6) & 3) != x) return false; comp = x; }
    else return false;
    return true;
}
static bool ImmIs(const uint32_t* c, uint32_t i, uint32_t n, uint32_t v) { return i + 1 < n && c[i] == 0x00004001u && c[i + 1] == v; }
static bool NearF(uint32_t bits, float v) { float f; memcpy(&f, &bits, 4); return f > v - 1e-5f && f < v + 1e-5f; }

// patches f.copy into f.patched; returns the number of glow sites changed
static int PatchOit(OitShader& f)
{
    const uint8_t* b = f.copy; uint32_t total = f.size, nChunks = *(const uint32_t*)(b + 28);
    if (!DxbcChecksumOk(b, total)) return 0;              // only blobs whose hash our code reproduces
    uint32_t shexAt = 0;
    for (uint32_t k = 0; k < nChunks; k++) { uint32_t off = *(const uint32_t*)(b + 32 + k * 4); if (off + 8 <= total && (!memcmp(b + off, "SHEX", 4) || !memcmp(b + off, "SHDR", 4))) shexAt = off; }
    if (!shexAt) return 0;
    uint32_t chunkSize = *(const uint32_t*)(b + shexAt + 4), n = chunkSize / 4;
    if (shexAt + 8 + chunkSize > total || n < 2) return 0;
    uint32_t* c = (uint32_t*)malloc(chunkSize); if (!c) return 0;
    memcpy(c, b + shexAt + 8, chunkSize);
    uint32_t* starts = (uint32_t*)malloc(n * sizeof(uint32_t)); uint32_t ns = 0;
    if (!starts) { free(c); return 0; }
    for (uint32_t i = 2; i < n; ) { uint32_t L = InstrLen(c, i, n); if (!L || i + L > n) { free(c); free(starts); return 0; } starts[ns++] = i; i += L; }
    // up to 16 sites: insert position (token index) + the 16 tokens to insert there
    uint32_t insAt[16]; uint32_t ins[16][16]; int sites = 0, lum = 0;
    for (uint32_t s = 0; s + 3 < ns && sites < 16; s++)
    {
        uint32_t i0 = starts[s], i1 = starts[s + 1], i2 = starts[s + 2], i3 = starts[s + 3];
        int tReg, tComp, fReg, fComp, x, y, aReg, aComp, a2Reg, a2Comp, sReg, sComp;
        if (OpOf(c[i0]) != 0x8A || InstrLen(c, i0, n) != 9) continue;                                        // ubfe T, l(1), l(30), F
        if (!TempOp(c, i0 + 1, n, tReg, tComp) || !ImmIs(c, i0 + 3, n, 1) || !ImmIs(c, i0 + 5, n, 30) || !TempOp(c, i0 + 7, n, fReg, fComp)) continue;
        if (OpOf(c[i1]) != 0x1F || InstrLen(c, i1, n) != 3 || !((c[i1] >> 18) & 1) || !TempOp(c, i1 + 1, n, x, y) || x != tReg || y != tComp) continue;   // if_nz T
        if (OpOf(c[i2]) != 0x38 || InstrLen(c, i2, n) != 7 || (c[i2] & 0x2000) || !TempOp(c, i2 + 1, n, aReg, aComp) || !TempOp(c, i2 + 3, n, a2Reg, a2Comp) || a2Reg != aReg || a2Comp != aComp || !TempOp(c, i2 + 5, n, sReg, sComp)) continue;   // mul A, A, S
        if (OpOf(c[i3]) != 0x55 || InstrLen(c, i3, n) != 7 || !TempOp(c, i3 + 1, n, x, y) || x != tReg || y != tComp || !TempOp(c, i3 + 3, n, x, y) || x != fReg || y != fComp || !ImmIs(c, i3 + 5, n, 31)) continue;   // ushr T, F, l(31)
        uint32_t dT = 0x00100002u | ((1u << tComp) << 4), dA = 0x00100002u | ((1u << aComp) << 4), sA = 0x0010000Au | ((uint32_t)aComp << 4), sT = 0x0010000Au | ((uint32_t)tComp << 4);
        uint32_t add[16] = { 0x32u | (9u << 24), dT, (uint32_t)tReg, sA, (uint32_t)aReg, 0x00004001u, 0x3F7FFF80u, 0x00004001u, 0x37000000u,
                             0x38u | (7u << 24), dA, (uint32_t)aReg, sA, (uint32_t)aReg, sT, (uint32_t)tReg };
        insAt[sites] = i3; memcpy(ins[sites], add, sizeof add); sites++;
        // the luminance dp3 that follows, and the "mad LIT.xyz, RAW, G, LIT" that shows which register holds the raw colour
        uint32_t dpS = 0; bool haveDp = false;
        for (uint32_t q = s + 4; q < ns && q < s + 80; q++)
        {
            uint32_t iq = starts[q];
            if (OpOf(c[iq]) != 0x10 || InstrLen(c, iq, n) < 10) continue;
            uint32_t ii = iq + 5;
            if (((c[ii] >> 12) & 0xFF) == 4 && (c[ii] & 3) == 2 && NearF(c[ii + 1], 0.299f) && NearF(c[ii + 2], 0.587f) && NearF(c[ii + 3], 0.114f)) { dpS = q; haveDp = true; break; }
        }
        if (!haveDp) continue;
        uint32_t dp = starts[dpS], litTok = c[dp + 3]; int litReg = (int)c[dp + 4];
        if ((litTok & 0xFFFFF00Fu) != 0x00100006u) continue;                         // a plain swizzled temp
        int rawReg = -1; uint32_t madS = 0;
        for (uint32_t q = dpS + 1; q < ns && q < dpS + 20; q++)
        {
            uint32_t iq = starts[q];
            if (OpOf(c[iq]) == 0x32 && InstrLen(c, iq, n) == 9 && c[iq + 1] == 0x00100072u && (int)c[iq + 2] == litReg && (int)c[iq + 8] == litReg && (c[iq + 3] & 0xFFFFF00Fu) == 0x00100006u) { rawReg = (int)c[iq + 4]; madS = q; break; }
        }
        if (rawReg < 0) continue;
        bool clobbered = false;
        for (uint32_t q = dpS; q < madS; q++) { uint32_t iq = starts[q]; if (OpOf(c[iq]) != 0x1F && InstrLen(c, iq, n) >= 3 && ((c[iq + 1] >> 12) & 0xFF) == 0 && (int)c[iq + 2] == rawReg) clobbered = true; }
        if (clobbered) continue;
        c[dp + 4] = (uint32_t)rawReg; lum++;
    }
    if (!sites) { free(c); free(starts); return 0; }
    uint32_t grow = (uint32_t)sites * 16 * 4, outTotal = total + grow;
    uint8_t* o = (uint8_t*)malloc(outTotal);
    if (!o) { free(c); free(starts); return 0; }
    memcpy(o, b, shexAt + 4);
    uint32_t newChunk = chunkSize + grow; memcpy(o + shexAt + 4, &newChunk, 4);
    uint32_t* ot = (uint32_t*)(o + shexAt + 8); uint32_t w = 0; int nextSite = 0;
    for (uint32_t i = 0; i < n; i++)
    {
        if (nextSite < sites && insAt[nextSite] == i) { memcpy(ot + w, ins[nextSite], 64); w += 16; nextSite++; }
        ot[w++] = c[i];
    }
    ot[1] = w;                                                                        // SHEX length token (in dwords)
    uint32_t after = shexAt + 8 + chunkSize;
    memcpy(o + after + grow, b + after, total - after);
    memcpy(o + 24, &outTotal, 4);
    for (uint32_t k = 0; k < nChunks; k++) { uint32_t off = *(const uint32_t*)(b + 32 + k * 4); if (off > shexAt) { off += grow; memcpy(o + 32 + k * 4, &off, 4); } }
    uint32_t h[4]; DxbcChecksum(o, outTotal, h); memcpy(o + 4, h, 16);
    free(c); free(starts);
    f.patched = o; f.patchedSize = outTotal; f.alphaSites = sites; f.lumSites = lum;
    return sites;
}

// private, plain read/write memory only: fastfile data is a private allocation. Mapped files would make the scan read gigabytes
// from disk, DLL images hold no asset data, and write-combined / uncached pages are graphics-mapped memory that mustn't be read.
// Idle priority with short pauses, so the game and the PC keep their time.
static void ScanMemory()
{
    MEMORY_BASIC_INFORMATION m;
    unsigned long long bytes = 0, nextReport = 2ull << 30, sincePause = 0; unsigned regions = 0;
    DWORD t0 = GetTickCount();
    for (uint8_t* a = (uint8_t*)0x10000; VirtualQuery(a, &m, sizeof m); a = (uint8_t*)m.BaseAddress + m.RegionSize)
    {
        if ((uint8_t*)m.BaseAddress + m.RegionSize <= a) break;
        if (m.State != MEM_COMMIT || m.Type != MEM_PRIVATE) continue;
        if ((m.Protect & 0xFF) != PAGE_READWRITE && (m.Protect & 0xFF) != PAGE_READONLY) continue;
        if (m.Protect & (PAGE_GUARD | PAGE_NOCACHE | PAGE_WRITECOMBINE)) continue;
        ScanRegionForBlobs((uint8_t*)m.BaseAddress, m.RegionSize);
        bytes += m.RegionSize; regions++; sincePause += m.RegionSize;
        if (sincePause >= (64ull << 20)) { Sleep(1); sincePause = 0; }
        if (bytes >= nextReport) { Log("  shader scan: %llu MB in %u regions, %u ms", bytes >> 20, regions, GetTickCount() - t0); nextReport += 2ull << 30; }
    }
    Log("  shader scan done: %llu MB in %u regions, %u ms", bytes >> 20, regions, GetTickCount() - t0);
}

// the same memory, same rules, looking for pointers to the oit_apply bytecode copies
static void ScanRegionForRefs(uint8_t* base, size_t size);
static void ScanMemoryForRefs()
{
    MEMORY_BASIC_INFORMATION m;
    unsigned long long sincePause = 0;
    for (uint8_t* a = (uint8_t*)0x10000; VirtualQuery(a, &m, sizeof m); a = (uint8_t*)m.BaseAddress + m.RegionSize)
    {
        if ((uint8_t*)m.BaseAddress + m.RegionSize <= a) break;
        if (m.State != MEM_COMMIT || m.Type != MEM_PRIVATE) continue;
        if ((m.Protect & 0xFF) != PAGE_READWRITE && (m.Protect & 0xFF) != PAGE_READONLY) continue;
        if (m.Protect & (PAGE_GUARD | PAGE_NOCACHE | PAGE_WRITECOMBINE)) continue;
        ScanRegionForRefs((uint8_t*)m.BaseAddress, m.RegionSize);
        sincePause += m.RegionSize;
        if (sincePause >= (64ull << 20)) { Sleep(1); sincePause = 0; }
    }
}

// ---------------------------------------------------------------- oit_apply: which live D3D compute shader belongs to which bytecode
// Compute shaders don't keep the pixel-shader header in front of their bytecode (2026-11-13 log: "header doesn't point back"
// for all 78 copies). So: find every pointer to any copy in the same private memory the shader scan reads, look at the qwords
// around each reference for a pointer to an object whose function table is inside d3d11.dll (read only - nothing is called),
// and take the offset that the references agree on. Objects must all share one function table (one class) or none is used.
static bool PlainReadable(const void* p)
{
    MEMORY_BASIC_INFORMATION m;
    if (!VirtualQuery(p, &m, sizeof m) || m.State != MEM_COMMIT) return false;
    if (m.Protect & (PAGE_GUARD | PAGE_NOCACHE | PAGE_WRITECOMBINE)) return false;
    DWORD pr = m.Protect & 0xFF;
    return pr == PAGE_READWRITE || pr == PAGE_READONLY || pr == PAGE_WRITECOPY;
}
struct OitRef { uint8_t* at; int shader; };
static OitRef g_oitRefs[4096];
static int g_oitRefCount;
static uint8_t* g_oitSorted[1024]; static int g_oitSortedShader[1024]; static int g_oitSortedCount;

static void ScanRegionForRefs(uint8_t* base, size_t size)
{
    if (!g_oitSortedCount) return;
    uint64_t lo = (uint64_t)g_oitSorted[0], hi = (uint64_t)g_oitSorted[g_oitSortedCount - 1];
    __try
    {
        for (size_t i = 0; i + 8 <= size; i += 8)
        {
            uint64_t v = *(uint64_t*)(base + i);
            if (v < lo || v > hi) continue;
            int a = 0, b = g_oitSortedCount - 1;
            while (a <= b) { int m = (a + b) / 2; uint64_t x = (uint64_t)g_oitSorted[m]; if (x == v) { if (g_oitRefCount < 4096) { g_oitRefs[g_oitRefCount].at = base + i; g_oitRefs[g_oitRefCount].shader = g_oitSortedShader[m]; g_oitRefCount++; } break; } if (x < v) a = m + 1; else b = m - 1; }
        }
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {}
}

// the qword at 'at' as an object pointer whose function table is in d3d11.dll, else null
static void* D3DObjectAt(uint8_t* at, void** vtableOut)
{
    __try
    {
        uint8_t* q = *(uint8_t**)at;
        if (!q || ((uintptr_t)q & 7) || (uintptr_t)q < 0x10000 || !PlainReadable(q)) return nullptr;
        void* vt = *(void**)q;
        if (!InD3D11(vt)) return nullptr;
        *vtableOut = vt;
        return q;
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {}
    return nullptr;
}

static void LogWindow(uint8_t* at)
{
    __try
    {
        char line[512]; int n = 0;
        n += sprintf_s(line + n, sizeof line - n, "    ref %p:", at);
        for (int d = -8; d <= 8; d++) { uint64_t v = *(uint64_t*)(at + d * 8); n += sprintf_s(line + n, sizeof line - n, " %s%llX", d == 0 ? "*" : "", (unsigned long long)v); if (n > 480) break; }
        Log("%s", line);
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {}
}

static void ScanMemoryForRefs();
static int FindOitObjects()
{
    // sorted list of every copy's address
    g_oitSortedCount = 0;
    for (int i = 0; i < g_oitBlobCount; i++) if (g_oitShaders[g_oitBlobs[i].shader].patched) { g_oitSorted[g_oitSortedCount] = g_oitBlobs[i].blob; g_oitSortedShader[g_oitSortedCount] = g_oitBlobs[i].shader; g_oitSortedCount++; }
    for (int i = 1; i < g_oitSortedCount; i++) for (int j = i; j > 0 && g_oitSorted[j - 1] > g_oitSorted[j]; j--) { uint8_t* t = g_oitSorted[j]; g_oitSorted[j] = g_oitSorted[j - 1]; g_oitSorted[j - 1] = t; int s = g_oitSortedShader[j]; g_oitSortedShader[j] = g_oitSortedShader[j - 1]; g_oitSortedShader[j - 1] = s; }
    if (!g_oitSortedCount) return 0;
    DWORD t0 = GetTickCount();
    ScanMemoryForRefs();
    Log("oit_apply: %d pointer(s) to the %d bytecode copies found in %u ms", g_oitRefCount, g_oitSortedCount, GetTickCount() - t0);
    for (int i = 0; i < g_oitRefCount && i < 3; i++) LogWindow(g_oitRefs[i].at);
    // vote: which neighbouring qword (-0x40..+0x40) holds a d3d11.dll object
    int votes[17] = {}; void* vt0[17] = {};
    for (int r = 0; r < g_oitRefCount; r++)
        for (int d = -8; d <= 8; d++)
        {
            if (!d) continue;
            void* vt = nullptr;
            if (D3DObjectAt(g_oitRefs[r].at + d * 8, &vt)) { votes[d + 8]++; if (!vt0[d + 8]) vt0[d + 8] = vt; }
        }
    int best = -1;
    for (int k = 0; k < 17; k++) { if (votes[k]) Log("  object at reference %+d bytes: %d vote(s) (function table %p)", (k - 8) * 8, votes[k], vt0[k]); if (votes[k] && (best < 0 || votes[k] > votes[best])) best = k; }
    if (best < 0) { Log("  no D3D object next to any reference - oit_apply left as BO3's"); return 0; }
    // map object -> shader at that offset; one function table only; an object claimed by two different shaders is dropped
    int dropped = 0;
    for (int r = 0; r < g_oitRefCount; r++)
    {
        void* vt = nullptr;
        uint8_t* obj = (uint8_t*)D3DObjectAt(g_oitRefs[r].at + (best - 8) * 8, &vt);
        if (!obj || vt != vt0[best]) continue;
        int found = -1;
        for (int k = 0; k < g_oitObjectCount; k++) if ((uint8_t*)g_oitObjects[k].original == obj) { found = k; break; }
        if (found >= 0) { if (g_oitObjects[found].shader != g_oitRefs[r].shader && g_oitObjects[found].shader >= 0) { g_oitObjects[found].shader = -1; dropped++; } continue; }
        if (g_oitObjectCount >= 256) break;
        OitObject& o = g_oitObjects[g_oitObjectCount++];
        memset(&o, 0, sizeof o); o.original = (ID3D11ComputeShader*)obj; o.shader = g_oitRefs[r].shader;
    }
    // compact out the conflicting ones
    int w = 0; for (int k = 0; k < g_oitObjectCount; k++) if (g_oitObjects[k].shader >= 0) g_oitObjects[w++] = g_oitObjects[k];
    g_oitObjectCount = w;
    Log("  using offset %+d: %d live oit_apply compute shader(s) mapped (%d dropped as ambiguous)", (best - 8) * 8, g_oitObjectCount, dropped);
    for (int k = 0; k < g_oitObjectCount && k < 40; k++) Log("    D3D compute shader %p -> patched shader #%d (%u bytes)", g_oitObjects[k].original, g_oitObjects[k].shader, g_oitShaders[g_oitObjects[k].shader].patchedSize);
    return g_oitObjectCount;
}

// ---------------------------------------------------------------- PSSetShader hook
typedef void(STDMETHODCALLTYPE* PSSetShader_t)(ID3D11DeviceContext*, ID3D11PixelShader*, ID3D11ClassInstance* const*, UINT);
typedef void(STDMETHODCALLTYPE* DrawIndexed_t)(ID3D11DeviceContext*, UINT, UINT, INT);
typedef void(STDMETHODCALLTYPE* Draw_t)(ID3D11DeviceContext*, UINT, UINT);
typedef void(STDMETHODCALLTYPE* DrawIndexedInstanced_t)(ID3D11DeviceContext*, UINT, UINT, UINT, INT, UINT);
typedef void(STDMETHODCALLTYPE* DrawInstanced_t)(ID3D11DeviceContext*, UINT, UINT, UINT, UINT);
typedef void(STDMETHODCALLTYPE* CSSetShader_t)(ID3D11DeviceContext*, ID3D11ComputeShader*, ID3D11ClassInstance* const*, UINT);
struct Patched { void** vtable; PSSetShader_t original; DrawIndexed_t drawIndexed; Draw_t draw; DrawIndexedInstanced_t drawIndexedInstanced; DrawInstanced_t drawInstanced; CSSetShader_t csSetShader; };
static Patched g_patched[4];
static volatile LONG g_patchedCount;
static volatile LONG g_swaps;
// IUnknown 3 + ID3D11DeviceChild 4, then VSSetConstantBuffers 7, PSSetShaderResources 8, PSSetShader 9, PSSetSamplers 10,
// VSSetShader 11, DrawIndexed 12, Draw 13, ... DrawIndexedInstanced 20, DrawInstanced 21
const int VT_PSSETSHADER = 9, VT_DRAWINDEXED = 12, VT_DRAW = 13, VT_DRAWINDEXEDINSTANCED = 20, VT_DRAWINSTANCED = 21;
const int VT_CSSETSHADER = 69;               // ... CSSetShaderResources 67, CSSetUnorderedAccessViews 68, CSSetShader 69
static volatile LONG g_csSwaps;
static bool g_ourShaderBound;               // our replacement is the current pixel shader (render thread only)

static ID3DBlob* g_compiled[2];             // compiled on the setup thread (CPU only)
static volatile LONG g_createFailed;

// ---------------------------------------------------------------- measurement: BO3's GPU auto exposure (read only)
// BO3's final pass multiplies the image by the GPU auto-exposure value its vertex shader reads from t3 (a tiny texture, texel
// 0,0). BO4 folds that metering into the EV instead (R_UpdateExposureValue reads R_GetGPUExposureOutput), so its gp effects
// aren't boosted by it. This logs BO3's value, read back through a ring of 1x1 staging copies on the render thread
// (never waiting on the GPU). It changes nothing.
static bool g_measureNext;
static ID3D11Texture2D* g_staging[3];
static DXGI_FORMAT g_stagingFormat;
static int g_ring, g_readings;
static DWORD g_lastLog;
static bool g_measureOff;

static float Half(uint16_t h)
{
    uint32_t s = (h >> 15) & 1, e = (h >> 10) & 31, m = h & 1023, f;
    if (e == 0) { float v = m / 1024.0f / 16384.0f; return s ? -v : v; }
    if (e == 31) f = (s << 31) | 0x7F800000 | (m << 13);
    else f = (s << 31) | ((e + 112) << 23) | (m << 13);
    float r; memcpy(&r, &f, 4); return r;
}

static bool MeasureExposure(ID3D11DeviceContext* ctx, int when)
{
    static bool loggedEmpty[2];
    if (g_measureOff) return false;
    ID3D11ShaderResourceView* srv = nullptr;
    ctx->VSGetShaderResources(3, 1, &srv);
    if (!srv)
    {
        if (!loggedEmpty[when]) { loggedEmpty[when] = true; Log("exposure measure: VS t3 empty %s", when ? "on the call after the final pass" : "when the final pass's shader is bound"); }
        return false;
    }
    ID3D11Resource* res = nullptr;
    srv->GetResource(&res);
    srv->Release();
    if (!res) return false;
    D3D11_RESOURCE_DIMENSION dim; res->GetType(&dim);
    if (dim != D3D11_RESOURCE_DIMENSION_TEXTURE2D) { res->Release(); return false; }
    D3D11_TEXTURE2D_DESC d; ((ID3D11Texture2D*)res)->GetDesc(&d);
    // BO3's metering texture is 47x24 R32_FLOAT; its final-pass VS reads texel (0,0) - that one texel is copied
    if (d.Width > 256 || d.Height > 256 || d.SampleDesc.Count != 1 || d.Format != DXGI_FORMAT_R32_FLOAT)
    {
        static bool loggedBig[2];
        if (!loggedBig[when]) { loggedBig[when] = true; Log("exposure measure: VS t3 is %ux%u format %d %s - not the exposure texture", d.Width, d.Height, (int)d.Format, when ? "after the final pass" : "at the swap"); }
        res->Release(); return false;
    }
    if (!g_staging[0])
    {
        ID3D11Device* device = nullptr; ctx->GetDevice(&device);
        if (!device) { res->Release(); return false; }
        D3D11_TEXTURE2D_DESC s = {};
        s.Width = 1; s.Height = 1; s.MipLevels = 1; s.ArraySize = 1; s.Format = d.Format; s.SampleDesc.Count = 1;
        s.Usage = D3D11_USAGE_STAGING; s.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
        for (int i = 0; i < 3; i++)
            if (FAILED(device->CreateTexture2D(&s, nullptr, &g_staging[i]))) { Log("exposure measure: staging texture failed, measuring off"); g_measureOff = true; }
        device->Release();
        g_stagingFormat = d.Format;
        Log("exposure measure: VS t3 = %ux%u format %d, %u mip(s)", d.Width, d.Height, (int)d.Format, d.MipLevels);
        if (g_measureOff) { res->Release(); return false; }
    }
    // one copy at a time: copy the texel, then try to read that copy on later frames until the GPU has finished it
    // (copying every frame meant no copy was ever finished when read - only one reading in the first test)
    static bool pending; static int framesSinceRead;
    if (!pending)
    {
        if (++framesSinceRead < 60) { res->Release(); return true; }
        framesSinceRead = 0;
        D3D11_BOX box = { 0, 0, 0, 1, 1, 1 };
        ctx->CopySubresourceRegion(g_staging[0], 0, 0, 0, 0, res, 0, &box);
        pending = true;
        res->Release();
        return true;
    }
    res->Release();
    g_ring = 0;
    D3D11_MAPPED_SUBRESOURCE m;
    if (ctx->Map(g_staging[0], 0, D3D11_MAP_READ, D3D11_MAP_FLAG_DO_NOT_WAIT, &m) != S_OK) return true;
    pending = false;
    float v[4] = { 0, 0, 0, 0 }; int ch = 0;
    switch (g_stagingFormat)
    {
    case DXGI_FORMAT_R32_FLOAT: ch = 1; memcpy(v, m.pData, 4); break;
    case DXGI_FORMAT_R32G32_FLOAT: ch = 2; memcpy(v, m.pData, 8); break;
    case DXGI_FORMAT_R32G32B32A32_FLOAT: ch = 4; memcpy(v, m.pData, 16); break;
    case DXGI_FORMAT_R16_FLOAT: ch = 1; v[0] = Half(((uint16_t*)m.pData)[0]); break;
    case DXGI_FORMAT_R16G16_FLOAT: ch = 2; for (int i = 0; i < 2; i++) v[i] = Half(((uint16_t*)m.pData)[i]); break;
    case DXGI_FORMAT_R16G16B16A16_FLOAT: ch = 4; for (int i = 0; i < 4; i++) v[i] = Half(((uint16_t*)m.pData)[i]); break;
    default: break;
    }
    uint32_t raw = *(uint32_t*)m.pData;
    ctx->Unmap(g_staging[g_ring], 0);
    DWORD now = GetTickCount();
    if (now - g_lastLog >= 2000 && g_readings < 600)
    {
        g_lastLog = now;
        if (ch) Log("exposure measure: GPU auto exposure = %.5g (x%.3g stops %.2f)%s%.5g %.5g %.5g", v[0], v[0], v[0] > 0 ? log2f(v[0]) : -99.0f, ch > 1 ? "  other channels " : "", v[1], v[2], v[3]);
        else Log("exposure measure: format %d not decoded, raw 0x%08X", (int)g_stagingFormat, raw);
        g_readings++;
    }
    return true;
}

// once: what BO3 has bound to the vertex shader for its final pass (where the exposure value lives)
static void LogVsSlots(ID3D11DeviceContext* ctx)
{
    static bool done; if (done) return; done = true;
    ID3D11ShaderResourceView* srvs[8] = {};
    ctx->VSGetShaderResources(0, 8, srvs);
    for (int s = 0; s < 8; s++)
    {
        if (!srvs[s]) { Log("  final pass VS t%d: empty", s); continue; }
        ID3D11Resource* r = nullptr; srvs[s]->GetResource(&r);
        D3D11_RESOURCE_DIMENSION dim = D3D11_RESOURCE_DIMENSION_UNKNOWN; if (r) r->GetType(&dim);
        if (r && dim == D3D11_RESOURCE_DIMENSION_TEXTURE2D) { D3D11_TEXTURE2D_DESC d; ((ID3D11Texture2D*)r)->GetDesc(&d); Log("  final pass VS t%d: texture %ux%u format %d", s, d.Width, d.Height, (int)d.Format); }
        else if (r && dim == D3D11_RESOURCE_DIMENSION_BUFFER) { D3D11_BUFFER_DESC d; ((ID3D11Buffer*)r)->GetDesc(&d); Log("  final pass VS t%d: buffer %u bytes, stride %u", s, d.ByteWidth, d.StructureByteStride); }
        else Log("  final pass VS t%d: resource type %d", s, (int)dim);
        if (r) r->Release();
        srvs[s]->Release();
    }
}

static Patched* PatchedFor(ID3D11DeviceContext* ctx)
{
    void** vt = *(void***)ctx;
    for (LONG i = 0; i < g_patchedCount; i++) if (g_patched[i].vtable == vt) return &g_patched[i];
    return nullptr;
}

// measurement: BO3's relHDRExposure (code constant 7 = PerSceneConsts offset 1360, bound to cb slot 1) = (2^(EV-3),
// 2^-(EV-3)). Every effect's glow ends multiplied by .y, so a lower EV in a room makes effects brighter there. Read through
// a 16-byte staging buffer, one copy at a time, never waiting on the GPU. Changes nothing.
static void MeasureRelHdr(ID3D11DeviceContext* ctx)
{
    static ID3D11Buffer* staging; static bool off, pending; static int frames; static DWORD lastLog; static int logs;
    if (off) return;
    if (!pending)
    {
        // about once a second (called from PSSetShader, before BO3 changes shader - the previous draw's buffers are bound)
        static DWORD next; DWORD t = GetTickCount();
        if ((int)(t - next) < 0) return;
        next = t + 1000;
        (void)frames;
        ID3D11Buffer* cb = nullptr;
        ctx->PSGetConstantBuffers(1, 1, &cb);
        if (!cb) return;
        D3D11_BUFFER_DESC d; cb->GetDesc(&d);
        if (d.ByteWidth < 1376 || d.ByteWidth > 65536) { cb->Release(); return; }
        if (!staging)
        {
            ID3D11Device* device = nullptr; ctx->GetDevice(&device);
            if (!device) { cb->Release(); return; }
            D3D11_BUFFER_DESC s = {}; s.ByteWidth = 16; s.Usage = D3D11_USAGE_STAGING; s.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
            if (FAILED(device->CreateBuffer(&s, nullptr, &staging))) { off = true; Log("relHDR measure: staging buffer failed, off"); }
            device->Release();
            if (off) { cb->Release(); return; }
            Log("relHDR measure: PerSceneConsts buffer %u bytes", d.ByteWidth);
        }
        D3D11_BOX box = { 1360, 0, 0, 1376, 1, 1 };
        ctx->CopySubresourceRegion(staging, 0, 0, 0, 0, cb, 0, &box);
        cb->Release();
        pending = true;
        return;
    }
    D3D11_MAPPED_SUBRESOURCE m;
    if (ctx->Map(staging, 0, D3D11_MAP_READ, D3D11_MAP_FLAG_DO_NOT_WAIT, &m) != S_OK) return;
    float v[4]; memcpy(v, m.pData, 16);
    ctx->Unmap(staging, 0);
    pending = false;
    // only a real relHDRExposure: (2^(EV-3), 2^-(EV-3)) - x*y = 1 (any other buffer in slot 1 is ignored)
    if (!(v[0] > 0 && v[1] > 0 && fabsf(v[0] * v[1] - 1.0f) < 0.02f)) return;
    DWORD now = GetTickCount();
    if (now - lastLog >= 2000 && logs < 600)
    {
        lastLog = now; logs++;
        Log("relHDR measure: relHDRExposure = %.5g %.5g %.5g %.5g  -> EV %.2f, effects x%.3g", v[0], v[1], v[2], v[3], v[0] > 0 ? log2f(v[0]) + 3 : -99.0f, v[1]);
    }
}

// the final pass's draw: everything it uses is bound now
static void AtFinalDraw(ID3D11DeviceContext* ctx, const char* which)
{
    if (!g_ourShaderBound) return;
    g_ourShaderBound = false;
    static bool logged; if (!logged) { logged = true; Log("final pass drawn with %s", which); }
    LogVsSlots(ctx);
    MeasureExposure(ctx, 1);
}

static void STDMETHODCALLTYPE DrawIndexedHook(ID3D11DeviceContext* ctx, UINT count, UINT start, INT base)
{
    AtFinalDraw(ctx, "DrawIndexed");
    Patched* p = PatchedFor(ctx); if (p) p->drawIndexed(ctx, count, start, base);
}

static void STDMETHODCALLTYPE DrawHook(ID3D11DeviceContext* ctx, UINT count, UINT start)
{
    AtFinalDraw(ctx, "Draw");
    Patched* p = PatchedFor(ctx); if (p) p->draw(ctx, count, start);
}

static void STDMETHODCALLTYPE DrawIndexedInstancedHook(ID3D11DeviceContext* ctx, UINT count, UINT instances, UINT start, INT base, UINT startInstance)
{
    AtFinalDraw(ctx, "DrawIndexedInstanced");
    Patched* p = PatchedFor(ctx); if (p) p->drawIndexedInstanced(ctx, count, instances, start, base, startInstance);
}

static void STDMETHODCALLTYPE DrawInstancedHook(ID3D11DeviceContext* ctx, UINT count, UINT instances, UINT start, UINT startInstance)
{
    AtFinalDraw(ctx, "DrawInstanced");
    Patched* p = PatchedFor(ctx); if (p) p->drawInstanced(ctx, count, instances, start, startInstance);
}

// A/B switch: "t8_tonemap_off.txt" next to the DLL at game start = BO3's own tonemap (no swap); delete it for BO4's
static int PassThrough()
{
    static int v = -1;
    if (v < 0)
    {
        char path[MAX_PATH];
        DWORD n = GetModuleFileNameA(g_self, path, MAX_PATH);
        char* slash = (n && n < MAX_PATH) ? strrchr(path, '\\') : nullptr;
        v = 0;
        if (slash)
        {
            strcpy_s(slash + 1, MAX_PATH - (slash + 1 - path), "t8_tonemap_off.txt");
            v = GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES ? 1 : 0;
        }
        Log(v ? "t8_tonemap_off.txt found - BO3's own tonemap kept (A/B test)" : "BO4 tonemap on");
    }
    return v;
}

static void STDMETHODCALLTYPE PSSetShaderHook(ID3D11DeviceContext* ctx, ID3D11PixelShader* ps, ID3D11ClassInstance* const* ci, UINT n)
{
    g_ourShaderBound = false;
    MeasureRelHdr(ctx);
    if (ps && !PassThrough())
        for (int k = 0; k < g_foundCount; k++)
        {
            Found& f = g_found[k];
            if (f.original != ps || f.variant == VAR_SKIP) continue;
            // the replacement is created here, on BO3's render thread, the first time BO3 binds the original - the setup thread never
            // touches the device
            if (!f.replacement && !g_createFailed && g_compiled[f.variant])
            {
                ID3D11Device* device = nullptr;
                ctx->GetDevice(&device);
                if (device)
                {
                    HRESULT hr = device->CreatePixelShader(g_compiled[f.variant]->GetBufferPointer(), g_compiled[f.variant]->GetBufferSize(), nullptr, &f.replacement);
                    device->Release();
                    if (FAILED(hr)) { InterlockedExchange(&g_createFailed, 1); f.replacement = nullptr; Log("CreatePixelShader failed (0x%08X) - BO3's tonemap kept", (unsigned)hr); }
                    else Log("replacement shader created on the render thread for blob %p", f.blob);
                }
            }
            if (f.replacement)
            {
                if (InterlockedIncrement(&g_swaps) == 1) Log("first swap: BO3 bound apply_lut shader %p, drawing BO4's tonemap instead", ps);
                ps = f.replacement; ci = nullptr; n = 0;
            }
            g_ourShaderBound = f.replacement != nullptr; // measured at its draw
            break;
        }
    Patched* p = PatchedFor(ctx); if (p) p->original(ctx, ps, ci, n);
}

// A/B switch: "t8_oit_off.txt" next to the DLL at game start = BO3's own effect sprite shading (no oit_apply swap)
static int OitOff()
{
    static int v = -1;
    if (v < 0)
    {
        char path[MAX_PATH];
        DWORD n = GetModuleFileNameA(g_self, path, MAX_PATH);
        char* slash = (n && n < MAX_PATH) ? strrchr(path, '\\') : nullptr;
        v = 0;
        if (slash)
        {
            strcpy_s(slash + 1, MAX_PATH - (slash + 1 - path), "t8_oit_off.txt");
            v = GetFileAttributesA(path) != INVALID_FILE_ATTRIBUTES ? 1 : 0;
        }
        Log(v ? "t8_oit_off.txt found - BO3's own effect glow kept (A/B test)" : "BO4 effect glow maths on");
    }
    return v;
}

static void STDMETHODCALLTYPE CSSetShaderHook(ID3D11DeviceContext* ctx, ID3D11ComputeShader* cs, ID3D11ClassInstance* const* ci, UINT n)
{
    if (cs && !OitOff())
        for (int k = 0; k < g_oitObjectCount; k++)
        {
            OitObject& f = g_oitObjects[k];
            if (f.original != cs) continue;
            const OitShader& s = g_oitShaders[f.shader];
            // created here, on BO3's render thread, the first time BO3 binds the original
            if (!f.replacement && !f.failed)
            {
                ID3D11Device* device = nullptr;
                ctx->GetDevice(&device);
                if (device)
                {
                    HRESULT hr = device->CreateComputeShader(s.patched, s.patchedSize, nullptr, &f.replacement);
                    device->Release();
                    if (FAILED(hr)) { f.failed = true; f.replacement = nullptr; Log("CreateComputeShader failed (0x%08X) for oit_apply shader %p - BO3's kept for it", (unsigned)hr, cs); }
                    else Log("patched oit_apply created on the render thread for shader %p (%u bytes)", cs, s.patchedSize);
                }
            }
            if (f.replacement)
            {
                if (InterlockedIncrement(&g_csSwaps) == 1) Log("first oit_apply swap: BO3 bound %p, dispatching BO4's glow maths instead", cs);
                cs = f.replacement; ci = nullptr; n = 0;
            }
            break;
        }
    Patched* p = PatchedFor(ctx); if (p && p->csSetShader) p->csSetShader(ctx, cs, ci, n);
}

static void PatchContext(ID3D11DeviceContext* ctx, const char* what)
{
    void** vt = *(void***)ctx;
    for (LONG i = 0; i < g_patchedCount; i++) if (g_patched[i].vtable == vt) return;
    if (g_patchedCount >= 4) return;
    if (vt[VT_PSSETSHADER] == (void*)&PSSetShaderHook) return;
    Patched& p = g_patched[g_patchedCount];
    p.vtable = vt; p.original = (PSSetShader_t)vt[VT_PSSETSHADER];
    p.drawIndexed = (DrawIndexed_t)vt[VT_DRAWINDEXED]; p.draw = (Draw_t)vt[VT_DRAW];
    p.drawIndexedInstanced = (DrawIndexedInstanced_t)vt[VT_DRAWINDEXEDINSTANCED]; p.drawInstanced = (DrawInstanced_t)vt[VT_DRAWINSTANCED];
    p.csSetShader = (CSSetShader_t)vt[VT_CSSETSHADER];
    InterlockedIncrement(&g_patchedCount);   // the originals are in place before any hook can run
    DWORD old;
    const SIZE_T span = (VT_DRAWINSTANCED - VT_PSSETSHADER + 1) * sizeof(void*);
    if (!VirtualProtect(&vt[VT_PSSETSHADER], span, PAGE_EXECUTE_READWRITE, &old)) { Log("VirtualProtect on the %s vtable failed", what); return; }
    InterlockedExchangePointer(&vt[VT_DRAWINDEXED], (void*)&DrawIndexedHook);
    InterlockedExchangePointer(&vt[VT_DRAW], (void*)&DrawHook);
    InterlockedExchangePointer(&vt[VT_DRAWINDEXEDINSTANCED], (void*)&DrawIndexedInstancedHook);
    InterlockedExchangePointer(&vt[VT_DRAWINSTANCED], (void*)&DrawInstancedHook);
    InterlockedExchangePointer(&vt[VT_PSSETSHADER], (void*)&PSSetShaderHook);
    VirtualProtect(&vt[VT_PSSETSHADER], span, old, &old);
    Log("hooked PSSetShader and the four draw calls on the %s context (vtable %p)", what, vt);
    if (g_oitObjectCount && p.csSetShader)
    {
        if (!VirtualProtect(&vt[VT_CSSETSHADER], sizeof(void*), PAGE_EXECUTE_READWRITE, &old)) { Log("VirtualProtect on the %s vtable's CSSetShader failed", what); return; }
        InterlockedExchangePointer(&vt[VT_CSSETSHADER], (void*)&CSSetShaderHook);
        VirtualProtect(&vt[VT_CSSETSHADER], sizeof(void*), old, &old);
        Log("hooked CSSetShader on the %s context", what);
    }
}

// ---------------------------------------------------------------- setup (on its own thread, so the map load isn't held up)
static DWORD WINAPI Setup(LPVOID)
{
    SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_IDLE);
    Log("setup thread started - looking for BO3's bloom_bloom_apply_lut and oit_apply shaders");
    HMODULE d3d11 = GetModuleHandleA("d3d11.dll");
    if (!d3d11) { Log("d3d11.dll not loaded - nothing changed"); return 0; }
    {
        auto nt = (IMAGE_NT_HEADERS64*)((uint8_t*)d3d11 + ((IMAGE_DOS_HEADER*)d3d11)->e_lfanew);
        g_d3d11Lo = (uint8_t*)d3d11; g_d3d11Hi = g_d3d11Lo + nt->OptionalHeader.SizeOfImage;
    }
    DWORD t0 = GetTickCount();
    ScanMemory();
    Log("found %d bloom_bloom_apply_lut shader blob(s) in %u ms", g_foundCount, GetTickCount() - t0);
    int originals = 0;
    for (int k = 0; k < g_foundCount; k++)
    {
        Log("  blob %p, %u bytes, %s", g_found[k].blob, g_found[k].size, g_found[k].variant == VAR_LENS ? "lens distortion" : g_found[k].variant == VAR_PLAIN ? "plain" : "lens distortion debug grid (left alone)");
        ResolveHeader(g_found[k]);
        if (g_found[k].original && g_found[k].variant != VAR_SKIP) originals++;
    }
    if (!originals) Log("no D3D shader object in the apply_lut shaders' headers - BO3's tonemap unchanged");
    else
    {
        for (int v = 0; v < 2; v++)
        {
            D3D_SHADER_MACRO defines[] = { { "LENS", v == VAR_LENS ? "1" : "0" }, { nullptr, nullptr } };
            ID3DBlob* errors = nullptr;
            HRESULT hr = D3DCompile(kHlsl, sizeof kHlsl - 1, "t8_tonemap", defines, nullptr, "main", "ps_5_0", D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &g_compiled[v], &errors);
            if (FAILED(hr)) { g_compiled[v] = nullptr; Log("compiling the %s replacement failed (0x%08X): %s", v == VAR_LENS ? "lens" : "plain", (unsigned)hr, errors ? (const char*)errors->GetBufferPointer() : ""); }
            if (errors) errors->Release();
        }
        if (!g_compiled[VAR_PLAIN] && !g_compiled[VAR_LENS]) { Log("nothing compiled - BO3's tonemap unchanged"); originals = 0; }
    }

    // oit_apply: patch each distinct candidate whose glow block matches, then find the live D3D shaders for them
    int csPatched = 0, csLive = 0;
    for (int k = 0; k < g_oitShaderCount; k++)
    {
        OitShader& f = g_oitShaders[k];
        if (PatchOit(f)) { csPatched++; Log("  oit_apply shader #%d, %u bytes: %d glow site(s) patched (%d luminance) -> %u bytes", k, f.size, f.alphaSites, f.lumSites, f.patchedSize); }
        free(f.copy); f.copy = nullptr;
    }
    Log("oit_apply: %d compute shader copies, %d distinct, %d patched", g_oitBlobCount, g_oitShaderCount, csPatched);
    if (csPatched) csLive = FindOitObjects();

    if (!originals && !csLive) { Log("nothing to replace - BO3 unchanged"); return 0; }

    // the immediate context's function table, through the verified apply_lut pixel shader (an accessor - no rendering).
    // The compute shader objects found by the vote are never called, only compared.
    ID3D11Device* device = nullptr;
    for (int k = 0; k < g_foundCount && !device; k++) if (g_found[k].original) g_found[k].original->GetDevice(&device);
    if (!device) { Log("no verified pixel shader to reach the device through - BO3 unchanged"); return 0; }
    ID3D11DeviceContext* immediate = nullptr;
    device->GetImmediateContext(&immediate);
    device->Release();
    if (!immediate) { Log("no immediate context - BO3's tonemap unchanged"); return 0; }
    if (!InD3D11(*(void**)immediate)) Log("note: the immediate context's function table isn't in d3d11.dll (an overlay or layer wraps it) - hooking it anyway");
    PatchContext(immediate, "immediate");
    immediate->Release();
    Log("%d apply_lut shader(s) and %d oit_apply shader(s) to replace - each switches on the next time BO3 binds it", originals, csLive);
    return 0;
}

#ifdef T8_OIT_TEST
// offline check (cl /DT8_OIT_TEST): t8_oit_test.exe <in dir> <out dir> - patches every oit_apply* file like the DLL does
int main(int argc, char** argv)
{
    if (argc < 3) return 1;
    char pat[MAX_PATH]; sprintf_s(pat, "%s\\oit_apply*", argv[1]);
    WIN32_FIND_DATAA fd; HANDLE h = FindFirstFileA(pat, &fd); if (h == INVALID_HANDLE_VALUE) return 2;
    do
    {
        char in[MAX_PATH], out[MAX_PATH]; sprintf_s(in, "%s\\%s", argv[1], fd.cFileName); sprintf_s(out, "%s\\%s", argv[2], fd.cFileName);
        FILE* f = nullptr; if (fopen_s(&f, in, "rb") || !f) continue;
        fseek(f, 0, SEEK_END); long n = ftell(f); fseek(f, 0, SEEK_SET);
        OitShader c; memset(&c, 0, sizeof c); c.size = (uint32_t)n; c.copy = (uint8_t*)malloc(n); fread(c.copy, 1, n, f); fclose(f);
        int s = PatchOit(c);
        printf("%s: checksum %s, %d sites, %d lum, %u -> %u\n", fd.cFileName, DxbcChecksumOk(c.copy, c.size) ? "ok" : "BAD", s, c.lumSites, c.size, c.patchedSize);
        if (c.patched && !fopen_s(&f, out, "wb") && f) { fwrite(c.patched, 1, c.patchedSize, f); fclose(f); }
    } while (FindNextFileA(h, &fd));
    FindClose(h);
    return 0;
}
#endif

// Lua C function (lua_State* -> number of results). The map's Lua calls it once after loadlib.
extern "C" __declspec(dllexport) int init(void* /*lua_State*/)
{
    static bool done = false;
    if (done) return 0;
    done = true;
    Log("t8_tonemap loaded (BlackOps3.exe base %p)", (void*)GetModuleHandleA(nullptr));
    HANDLE h = CreateThread(nullptr, 0, Setup, nullptr, 0, nullptr);
    if (h) CloseHandle(h); else Log("CreateThread failed");
    return 0;
}
