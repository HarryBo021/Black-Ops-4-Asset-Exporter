// t8_bloom.dll - BO4's bloom limit for BO3, loaded from the map's UI Lua with package.loadlib.
//
// Why (research\bo4_tonemap_bloom.md): BO4's bloom_downsample_cs limits how much any pixel can add to the bloom (never more than
// 100, however bright it is); BO3's bloom_bloom_downsample_l1 has no limit. BO4 effects use brightness values up to 65536, so in
// BO3 they bloom into a giant ball wherever the map has bloom (confirmed in game 2026-12-09).
//
// What it does: BO3's shader averages the scene, then (bloom = average x settings) goes into its curve. The limit is put between
// the two, on the average's brightness L, as BO4 does after its own average:
//      y = L / 100;  y > 0.5:  y' = 0.5 + 0.5 (1 - 1 / (1 + 2 (y - 0.5)))  =  1 - 1 / (4 y);  colour x y' / y
//      = colour x q (4 - 4 q),  q = 25 / max(L, 50)          (L <= 50: exactly x 1, BO3's bloom unchanged)
// Nothing else changes: BO3's bloom settings, blur, tonemap and everything below 50 stay BO3's.
//
// How: finds the shader's bytecode in memory, builds a patched copy, and swaps it in when BO3 binds the original
// (ID3D11DeviceContext::PSSetShader). No game data is written. Creating t8_bloom_off.txt next to the DLL turns it off while the
// game runs (checked every 2 seconds); deleting it turns it back on. Log: t8_bloom.log next to the DLL.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdarg.h>
#include <math.h>
#include <stdlib.h>
#pragma comment(lib, "d3d11.lib")

static HMODULE g_self;

static bool OwnPath(char (&path)[MAX_PATH], const char* name)
{
    DWORD n = GetModuleFileNameA(g_self, path, MAX_PATH);
    char* slash = (n && n < MAX_PATH) ? strrchr(path, '\\') : nullptr;
    return slash && strcpy_s(slash + 1, MAX_PATH - (slash + 1 - path), name) == 0;
}

static void Log(const char* fmt, ...)
{
    char path[MAX_PATH]; FILE* f = nullptr;
    if (!OwnPath(path, "t8_bloom.log") || fopen_s(&f, path, "a") != 0 || !f) return;
    SYSTEMTIME t; GetLocalTime(&t);
    fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d  ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    va_list a; va_start(a, fmt); vfprintf(f, fmt, a); va_end(a);
    fputc('\n', f); fclose(f);
}

// ---------------------------------------------------------------- the bytecode patch (DXBC checksum = an MD5 variant)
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

static uint32_t InstrLen(const uint32_t* c, uint32_t i, uint32_t n) { if ((c[i] & 0x7FF) == 0x35) return i + 1 < n ? c[i + 1] : 0; return (c[i] >> 24) & 0x7F; }
static uint32_t Bits(float f) { uint32_t u; memcpy(&u, &f, 4); return u; }

// returns a patched copy of the DXBC blob (malloc), or null if it isn't BO3's bloom_bloom_downsample_l1. The place (all 12 stock versions):
//      mul D.xyz, S.xyzx, cb8[80].xxxx
//      dp3 D.w,   S.xyzx, cb8[80].yzwy
//                                                  <- limit inserted here: D.xyzw is linear in S, so D x (y'/y) = the same as limiting S
//      mul X.xyzw, D.xyzw, l(5.5555..)             (1 / 0.18, start of BO3's curve)
static uint8_t* PatchBloom(const uint8_t* b, uint32_t total, uint32_t* outSize)
{
    uint32_t nChunks = *(const uint32_t*)(b + 28), shexAt = 0;
    if (nChunks == 0 || nChunks > 16 || 32 + nChunks * 4 > total) return nullptr;
    for (uint32_t k = 0; k < nChunks; k++) { uint32_t off = *(const uint32_t*)(b + 32 + k * 4); if (off + 8 <= total && (!memcmp(b + off, "SHEX", 4) || !memcmp(b + off, "SHDR", 4))) shexAt = off; }
    if (!shexAt) return nullptr;
    uint32_t chunk = *(const uint32_t*)(b + shexAt + 4), n = chunk / 4;
    if (shexAt + 8 + chunk > total || n < 16) return nullptr;
    const uint32_t* c = (const uint32_t*)(b + shexAt + 8);
    if ((c[0] >> 16) != 0) return nullptr;                                             // 0 = pixel shader
    uint32_t tempsAt = 0, at = 0, D = 0, S = 0; int sites = 0;
    for (uint32_t i = 2; i < n; )
    {
        uint32_t L = InstrLen(c, i, n);
        if (!L || i + L > n) return nullptr;
        if ((c[i] & 0x7FF) == 0x68 && L == 2) tempsAt = i + 1;                         // dcl_temps
        if ((c[i] & 0x7FF) == 0x38 && L == 8 && i + 8 + 8 + 10 <= n && c[i + 1] == 0x00100072u && c[i + 3] == 0x00100246u && c[i + 5] == 0x00208006u && c[i + 6] == 8 && c[i + 7] == 80)
        {
            const uint32_t* p = c + i + 8; const uint32_t* q = p + 8;
            float k = 0; memcpy(&k, q + 6, 4);
            if ((p[0] & 0x7FF) == 0x10 && InstrLen(c, i + 8, n) == 8 && p[1] == 0x00100082u && p[2] == c[i + 2] && p[3] == 0x00100246u && p[4] == c[i + 4] && p[5] == 0x00208796u && p[6] == 8 && p[7] == 80
                && (q[0] & 0x7FF) == 0x38 && q[3] == 0x00100E46u && q[4] == c[i + 2] && q[5] == 0x00004002u && k > 5.5555f && k < 5.5556f && c[i + 2] != c[i + 4])
            { at = i + 16; D = c[i + 2]; S = c[i + 4]; sites++; }
        }
        i += L;
    }
    if (sites != 1 || !tempsAt || !DxbcChecksumOk(b, total)) return nullptr;
    const uint32_t T = c[tempsAt];                                                     // a new temp register
    const uint32_t ins[] =
    {
        0x10u | (10u << 24), 0x00100012u, T, 0x00100246u, S, 0x00004002u, Bits(0.2126f), Bits(0.7152f), Bits(0.0722f), 0,   // dp3 T.x, S, Rec.709 luminance
        0x34u | (7u << 24), 0x00100012u, T, 0x0010000Au, T, 0x00004001u, Bits(50.0f),                                        // max T.x, T.x, 50
        0x0Eu | (7u << 24), 0x00100012u, T, 0x00004001u, Bits(25.0f), 0x0010000Au, T,                                        // div T.x, 25, T.x      (q)
        0x32u | (9u << 24), 0x00100022u, T, 0x0010000Au, T, 0x00004001u, Bits(-4.0f), 0x00004001u, Bits(4.0f),               // mad T.y, T.x, -4, 4
        0x38u | (7u << 24), 0x00100012u, T, 0x0010000Au, T, 0x0010001Au, T,                                                  // mul T.x, T.x, T.y
        0x38u | (7u << 24), 0x001000F2u, D, 0x00100E46u, D, 0x00100006u, T,                                                  // mul D.xyzw, D.xyzw, T.xxxx
    };
    const uint32_t grow = sizeof ins, outTotal = total + grow;
    uint8_t* o = (uint8_t*)malloc(outTotal);
    if (!o) return nullptr;
    const uint32_t cut = shexAt + 8 + at * 4;
    memcpy(o, b, cut); memcpy(o + cut, ins, grow); memcpy(o + cut + grow, b + cut, total - cut);
    uint32_t v = chunk + grow; memcpy(o + shexAt + 4, &v, 4);
    v = c[1] + grow / 4; memcpy(o + shexAt + 8 + 4, &v, 4);                            // SHEX length token
    v = T + 1; memcpy(o + shexAt + 8 + tempsAt * 4, &v, 4);                            // dcl_temps
    memcpy(o + 24, &outTotal, 4);
    for (uint32_t k = 0; k < nChunks; k++) { uint32_t off = *(const uint32_t*)(b + 32 + k * 4); if (off > shexAt) { off += grow; memcpy(o + 32 + k * 4, &off, 4); } }
    uint32_t h[4]; DxbcChecksum(o, outTotal, h); memcpy(o + 4, h, 16);
    *outSize = outTotal;
    return o;
}

#ifndef T8_BLOOM_TEST
BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH) { g_self = module; DisableThreadLibraryCalls(module); }
    return TRUE;
}

// ---------------------------------------------------------------- finding BO3's shaders (same rules as t8_tonemap)
// One entry per copy of the bytecode in memory. BO3 PC keeps a header in front of a pixel shader's bytecode:
//   blob - 0x18 ID3D11PixelShader* (null until BO3 creates it), blob - 0x10 pointer to the bytecode, blob - 0x08 its size
struct Found { uint8_t* blob; uint32_t size; uint8_t key[16]; uint8_t* patched; uint32_t patchedSize; ID3D11PixelShader* volatile original; ID3D11PixelShader* replacement; bool failed; };
static Found g_found[64];
static volatile LONG g_foundCount;
static volatile LONG g_off;                       // t8_bloom_off.txt is there
static uint8_t* g_d3d11Lo; static uint8_t* g_d3d11Hi;

static bool PlainReadable(const void* p)
{
    MEMORY_BASIC_INFORMATION m;
    if (!VirtualQuery(p, &m, sizeof m) || m.State != MEM_COMMIT || (m.Protect & (PAGE_GUARD | PAGE_NOCACHE | PAGE_WRITECOMBINE))) return false;
    DWORD pr = m.Protect & 0xFF;
    return pr == PAGE_READWRITE || pr == PAGE_READONLY || pr == PAGE_WRITECOPY;
}

static void CheckBlob(uint8_t* p, size_t avail)
{
    uint32_t size = *(uint32_t*)(p + 24);
    if (size < 4096 || size > 65536 || size > avail || g_foundCount >= 64) return;
    uint32_t outSize = 0;
    uint8_t* patched = PatchBloom(p, size, &outSize);
    if (!patched) return;
    Found& f = g_found[g_foundCount];
    memset((void*)&f, 0, sizeof f);
    f.blob = p; f.size = size; memcpy(f.key, p + 4, 16); f.patched = patched; f.patchedSize = outSize;
    InterlockedIncrement(&g_foundCount);
}

static void ScanRegion(uint8_t* base, size_t size)
{
    __try { for (size_t i = 0; i + 64 <= size; i += 4) if (*(uint32_t*)(base + i) == 0x43425844u) CheckBlob(base + i, size - i); }
    __except (EXCEPTION_EXECUTE_HANDLER) {}
}

// private, plain read/write memory only (never graphics-mapped, mapped files or images), idle priority with pauses
static void ScanMemory()
{
    MEMORY_BASIC_INFORMATION m; unsigned long long bytes = 0, sincePause = 0; DWORD t0 = GetTickCount();
    for (uint8_t* a = (uint8_t*)0x10000; VirtualQuery(a, &m, sizeof m); a = (uint8_t*)m.BaseAddress + m.RegionSize)
    {
        if ((uint8_t*)m.BaseAddress + m.RegionSize <= a) break;
        if (m.State != MEM_COMMIT || m.Type != MEM_PRIVATE || (m.Protect & (PAGE_GUARD | PAGE_NOCACHE | PAGE_WRITECOMBINE))) continue;
        if ((m.Protect & 0xFF) != PAGE_READWRITE && (m.Protect & 0xFF) != PAGE_READONLY) continue;
        ScanRegion((uint8_t*)m.BaseAddress, m.RegionSize);
        bytes += m.RegionSize; sincePause += m.RegionSize;
        if (sincePause >= (64ull << 20)) { Sleep(1); sincePause = 0; }
    }
    Log("shader scan done: %llu MB in %u ms, %ld copies of the bloom shader", bytes >> 20, GetTickCount() - t0, g_foundCount);
}

// the blob is still there and its header still points at it; gives the D3D object pointer in the header (nothing is called on it)
static ID3D11PixelShader* HeaderObject(const Found& f)
{
    __try
    {
        if (!PlainReadable(f.blob - 0x18) || *(uint8_t**)(f.blob - 0x10) != f.blob || *(uint32_t*)(f.blob - 0x08) != f.size) return nullptr;
        if (*(uint32_t*)f.blob != 0x43425844u || memcmp(f.blob + 4, f.key, 16) != 0) return nullptr;
        return *(ID3D11PixelShader**)(f.blob - 0x18);
    }
    __except (EXCEPTION_EXECUTE_HANDLER) { return nullptr; }
}

// a real d3d11.dll object? (function table inside d3d11.dll; only reads)
static bool IsD3D11Object(void* obj)
{
    __try
    {
        if (!obj || ((uintptr_t)obj & 7) || !PlainReadable(obj)) return false;
        uint8_t* vt = *(uint8_t**)obj;
        return vt >= g_d3d11Lo && vt < g_d3d11Hi;
    }
    __except (EXCEPTION_EXECUTE_HANDLER) { return false; }
}

// ---------------------------------------------------------------- PSSetShader hook (render thread)
typedef void(STDMETHODCALLTYPE* PSSetShader_t)(ID3D11DeviceContext*, ID3D11PixelShader*, ID3D11ClassInstance* const*, UINT);
static PSSetShader_t g_original;
static const int VT_PSSETSHADER = 9;
static volatile LONG g_swaps;

static void STDMETHODCALLTYPE PSSetShaderHook(ID3D11DeviceContext* ctx, ID3D11PixelShader* ps, ID3D11ClassInstance* const* ci, UINT n)
{
    if (ps && !g_off)
        for (LONG k = 0; k < g_foundCount; k++)
        {
            Found& f = g_found[k];
            if (f.original != ps) continue;
            if (HeaderObject(f) != ps) { f.original = nullptr; continue; }             // BO3 freed or replaced it: stop using it
            if (!f.replacement && !f.failed)
            {
                ID3D11Device* device = nullptr; ctx->GetDevice(&device);
                if (device)
                {
                    HRESULT hr = device->CreatePixelShader(f.patched, f.patchedSize, nullptr, &f.replacement);
                    device->Release();
                    if (FAILED(hr)) { f.failed = true; f.replacement = nullptr; Log("CreatePixelShader failed (0x%08X) - BO3's bloom kept", (unsigned)hr); }
                }
            }
            if (f.replacement)
            {
                if (InterlockedIncrement(&g_swaps) == 1) Log("BO4's bloom limit is on (first swap, shader %p)", ps);
                ps = f.replacement; ci = nullptr; n = 0;
            }
            break;
        }
    g_original(ctx, ps, ci, n);
}

static bool Hook(ID3D11PixelShader* verified)
{
    ID3D11Device* device = nullptr; verified->GetDevice(&device);
    if (!device) return false;
    ID3D11DeviceContext* ctx = nullptr; device->GetImmediateContext(&ctx); device->Release();
    if (!ctx) return false;
    void** vt = *(void***)ctx; ctx->Release();
    DWORD old;
    g_original = (PSSetShader_t)vt[VT_PSSETSHADER];
    if (!VirtualProtect(&vt[VT_PSSETSHADER], sizeof(void*), PAGE_EXECUTE_READWRITE, &old)) { Log("VirtualProtect failed - BO3 unchanged"); return false; }
    InterlockedExchangePointer(&vt[VT_PSSETSHADER], (void*)&PSSetShaderHook);
    VirtualProtect(&vt[VT_PSSETSHADER], sizeof(void*), old, &old);
    Log("hooked PSSetShader");
    return true;
}

// ---------------------------------------------------------------- setup thread: scan once, then watch for shaders BO3 creates later and the off file
static DWORD WINAPI Setup(LPVOID)
{
    SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_IDLE);
    HMODULE d3d11 = GetModuleHandleA("d3d11.dll");
    if (!d3d11) { Log("d3d11.dll not loaded - nothing changed"); return 0; }
    auto nt = (IMAGE_NT_HEADERS64*)((uint8_t*)d3d11 + ((IMAGE_DOS_HEADER*)d3d11)->e_lfanew);
    g_d3d11Lo = (uint8_t*)d3d11; g_d3d11Hi = g_d3d11Lo + nt->OptionalHeader.SizeOfImage;
    ScanMemory();
    if (!g_foundCount) { Log("BO3's bloom shader wasn't found - nothing changed"); return 0; }
    bool hooked = false; LONG wasOff = -1; char offPath[MAX_PATH]; bool haveOff = OwnPath(offPath, "t8_bloom_off.txt");
    for (;;)
    {
        LONG off = haveOff && GetFileAttributesA(offPath) != INVALID_FILE_ATTRIBUTES ? 1 : 0;
        InterlockedExchange(&g_off, off);
        if (off != wasOff) { Log(off ? "t8_bloom_off.txt found - BO3's own bloom" : "limit switched on"); wasOff = off; }
        for (LONG k = 0; k < g_foundCount; k++)
        {
            Found& f = g_found[k];
            if (f.original) continue;
            ID3D11PixelShader* obj = HeaderObject(f);
            if (!obj || !IsD3D11Object(obj)) continue;
            Log("  bloom shader copy %ld (%u -> %u bytes) is live: %p", k, f.size, f.patchedSize, obj);
            f.original = obj;
            if (!hooked) { hooked = Hook(obj); if (!hooked) { Log("couldn't reach the D3D context - BO3 unchanged"); return 0; } }
        }
        Sleep(2000);
    }
}

// Lua C function (lua_State* -> number of results). The map's Lua calls it once after loadlib.
extern "C" __declspec(dllexport) int init(void* /*lua_State*/)
{
    static bool done = false;
    if (done) return 0;
    done = true;
    Log("t8_bloom loaded");
    HANDLE h = CreateThread(nullptr, 0, Setup, nullptr, 0, nullptr);
    if (h) CloseHandle(h); else Log("CreateThread failed");
    return 0;
}
#else
// ---------------------------------------------------------------- offline check (cl /DT8_BLOOM_TEST): t8_bloom_test.exe <dir with the stock compiled shaders>
// Software device (WARP): draws one pixel of a flat scene with the stock and the patched shader. patched(V) must equal stock(limit(V)).
#include <d3dcompiler.h>
#pragma comment(lib, "d3dcompiler.lib")
static ID3D11Device* dev; static ID3D11DeviceContext* ctx;
static bool Draw(const uint8_t* code, size_t size, const float rgb[3], float out[8][4])
{
    ID3D11PixelShader* ps = nullptr; if (FAILED(dev->CreatePixelShader(code, size, nullptr, &ps))) return false;
    ID3D11Texture2D* t; ID3D11ShaderResourceView* srv; float px[16 * 4]; for (int i = 0; i < 16; i++) { px[i * 4] = rgb[0]; px[i * 4 + 1] = rgb[1]; px[i * 4 + 2] = rgb[2]; px[i * 4 + 3] = 1; }
    D3D11_TEXTURE2D_DESC td = {}; td.Width = td.Height = 4; td.MipLevels = td.ArraySize = 1; td.Format = DXGI_FORMAT_R32G32B32A32_FLOAT; td.SampleDesc.Count = 1; td.BindFlags = D3D11_BIND_SHADER_RESOURCE;
    D3D11_SUBRESOURCE_DATA sd = { px, 4 * 16, 0 }; dev->CreateTexture2D(&td, &sd, &t); dev->CreateShaderResourceView(t, nullptr, &srv);
    ID3D11ShaderResourceView* srvs[2] = { srv, srv }; ctx->PSSetShaderResources(0, 2, srvs);
    ID3D11RenderTargetView* rtv[8]; ID3D11Texture2D* rt[8]; td.Width = td.Height = 1; td.BindFlags = D3D11_BIND_RENDER_TARGET;
    for (int i = 0; i < 8; i++) { dev->CreateTexture2D(&td, nullptr, &rt[i]); dev->CreateRenderTargetView(rt[i], nullptr, &rtv[i]); float z[4] = {}; ctx->ClearRenderTargetView(rtv[i], z); }
    ctx->OMSetRenderTargets(8, rtv, nullptr); D3D11_VIEWPORT vp = { 0, 0, 1, 1, 0, 1 }; ctx->RSSetViewports(1, &vp);
    ctx->PSSetShader(ps, nullptr, 0); ctx->Draw(3, 0);
    td.BindFlags = 0; td.Usage = D3D11_USAGE_STAGING; td.CPUAccessFlags = D3D11_CPU_ACCESS_READ; ID3D11Texture2D* st; dev->CreateTexture2D(&td, nullptr, &st);
    for (int i = 0; i < 8; i++) { ctx->CopyResource(st, rt[i]); D3D11_MAPPED_SUBRESOURCE m; ctx->Map(st, 0, D3D11_MAP_READ, 0, &m); memcpy(out[i], m.pData, 16); ctx->Unmap(st, 0); rtv[i]->Release(); rt[i]->Release(); }
    st->Release(); srv->Release(); t->Release(); ps->Release(); return true;
}
int main(int argc, char** argv)
{
    if (argc < 2 || FAILED(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_WARP, nullptr, 0, nullptr, 0, D3D11_SDK_VERSION, &dev, nullptr, &ctx))) return 1;
    const char vsSrc[] = "void main(uint i : SV_VertexID, out float2 uv : TEXCOORD0, out float4 p : SV_POSITION) { uv = float2(i == 1 ? 2 : 0, i == 2 ? 2 : 0); p = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1); }";
    ID3DBlob* b = nullptr; D3DCompile(vsSrc, sizeof vsSrc - 1, nullptr, nullptr, nullptr, "main", "vs_5_0", 0, 0, &b, nullptr); ID3D11VertexShader* vs; dev->CreateVertexShader(b->GetBufferPointer(), b->GetBufferSize(), nullptr, &vs);
    ctx->VSSetShader(vs, nullptr, 0); ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    static float cb[256 * 4]; for (int i = 0; i < 256 * 4; i++) cb[i] = 1;
    const float c80[8] = { 1.1345f, 0.2126f, 0.7152f, 0.0722f, 1.3236f, 1.25f, 1 / 1.3236f, 1 / 1.25f }; memcpy(cb + 80 * 4, c80, sizeof c80);          // zm_factory's bloom
    D3D11_BUFFER_DESC bd = { sizeof cb, D3D11_USAGE_DEFAULT, D3D11_BIND_CONSTANT_BUFFER, 0, 0, 0 }; D3D11_SUBRESOURCE_DATA bs = { cb, 0, 0 }; ID3D11Buffer* buf; dev->CreateBuffer(&bd, &bs, &buf);
    for (UINT s = 0; s < 14; s++) ctx->PSSetConstantBuffers(s, 1, &buf);
    D3D11_SAMPLER_DESC smd = {}; smd.Filter = D3D11_FILTER_MIN_MAG_LINEAR_MIP_POINT; smd.AddressU = smd.AddressV = smd.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; smd.MaxLOD = 100; smd.ComparisonFunc = D3D11_COMPARISON_NEVER;
    ID3D11SamplerState* sm; dev->CreateSamplerState(&smd, &sm); for (UINT s = 0; s < 4; s++) ctx->PSSetSamplers(s, 1, &sm);
    char pat[MAX_PATH]; sprintf_s(pat, "%s\\*bloom*", argv[1]); WIN32_FIND_DATAA fd; HANDLE h = FindFirstFileA(pat, &fd); int patchedCount = 0, other = 0, bad = 0, l1 = 0; bool table = false;
    if (h == INVALID_HANDLE_VALUE) return 2;
    do
    {
        char in[MAX_PATH]; sprintf_s(in, "%s\\%s", argv[1], fd.cFileName); FILE* f = nullptr; if (fopen_s(&f, in, "rb") || !f) continue;
        fseek(f, 0, SEEK_END); long n = ftell(f); fseek(f, 0, SEEK_SET); uint8_t* file = (uint8_t*)malloc(n); fread(file, 1, n, f); fclose(f);
        long at = -1; for (long i = 0; i + 32 < n; i++) if (!memcmp(file + i, "DXBC", 4)) { at = i; break; }
        if (at < 0) { free(file); continue; }
        uint8_t* code = file + at; uint32_t size = *(uint32_t*)(code + 24), ps = 0; bool isL1 = strstr(fd.cFileName, "downsample_l1.hlsl_ps") != nullptr; if (isL1) l1++;
        uint8_t* p = (long)(at + size) <= n ? PatchBloom(code, size, &ps) : nullptr;
        if (!p) { if (isL1) { printf("NOT PATCHED %s\n", fd.cFileName); bad++; } else other++; free(file); continue; }
        patchedCount++; if (!isL1) { printf("patched a different shader: %s\n", fd.cFileName); bad++; }
        float worst = 0, vals[] = { 0, 0.01f, 0.5f, 5, 40, 50, 64, 256, 1024, 20000, 65504 }; bool ok = true, sawOut = false;
        const float tint[2][3] = { { 1, 1, 1 }, { 0.3127f, 0.50995f, 0.02f } };
        for (int ti = 0; ti < 2; ti++) for (float V : vals)
        {
            float c0[3] = { V * tint[ti][0], V * tint[ti][1], V * tint[ti][2] }, L = 0.2126f * c0[0] + 0.7152f * c0[1] + 0.0722f * c0[2], y = L / 100, y2 = y > 0.5f ? 0.5f + 0.5f * (1 - 1 / (1 + 2 * (y - 0.5f))) : y, k = y > 0 ? y2 / y : 1;
            float c1[3] = { c0[0] * k, c0[1] * k, c0[2] * k }, A[8][4], B[8][4], O[8][4];
            if (!Draw(p, ps, c0, A) || !Draw(code, size, c1, B) || !Draw(code, size, c0, O)) { ok = false; break; }
            // the bloom output is the one that differs from the stock shader at 65504; compare it with stock(limit(V))
            int bt = -1; { float T0[8][4], T1[8][4]; float big[3] = { 65504, 65504, 65504 }; Draw(p, ps, big, T0); Draw(code, size, big, T1); for (int r = 0; r < 8; r++) if (memcmp(T0[r], T1[r], 16)) bt = bt == -1 ? r : 99; }
            if (bt < 0 || bt > 7) { ok = false; printf("  output target %d\n", bt); break; } sawOut = true;
            for (int ch = 0; ch < 4; ch++) { float e = fabsf(A[bt][ch] - B[bt][ch]) / (fabsf(B[bt][ch]) + 1e-4f); if (!(e <= worst)) worst = e; }
            for (int r = 0; r < 8; r++) if (r != bt && memcmp(A[r], O[r], 16)) { ok = false; printf("  another output changed (target %d)\n", r); }
            if (!table && ti == 0) printf("  scene %8g  stock bloom %10.4f  patched %10.4f  (limit %.3f)\n", V, O[bt][0], A[bt][0], c1[0]);
        }
        table = true;
        bool good = ok && sawOut && worst < 1e-3f; if (!good) bad++;
        printf("%s %s: %u -> %u bytes, worst difference %.2g\n", good ? "ok " : "BAD", fd.cFileName + (strlen(fd.cFileName) > 60 ? strlen(fd.cFileName) - 60 : 0), size, ps, worst);
        free(p); free(file);
    } while (FindNextFileA(h, &fd));
    printf("bloom_downsample_l1 files %d, patched %d, other bloom shaders left alone %d, problems %d\n", l1, patchedCount, other, bad);
    return bad ? 3 : 0;
}
#endif
