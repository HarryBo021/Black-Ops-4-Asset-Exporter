// t8_melee.dll - BO4's specialist melee layout for BO3 weapons, loaded from the map's UI Lua with package.loadlib.
//
// BO4 (user's in-game test + retail code, research\bo4_melee_inputs.md): right trigger = power loop (beam), left trigger =
// left power melee (strike), melee button = strike as well, both triggers together = plain melee (lv3 deploy). BO3 with
// BO4's own weapon values already does right and left trigger; this DLL adds the other two, for the weapons listed under
// [bo4_melee_layout] in t8_weapons.txt next to the DLL (the exporter writes it from BO4's +0x115D flag; add any other
// weapon's name by hand). Until 2026-11-10 the switch was the weapon's "ignoresPowerArmor" key:
//   - melee button          -> the left-trigger button bit (BO3 then runs the left power melee = strike)
//   - left + right together -> the melee button bit (BO3 then runs the plain melee = deploy)
// It works on each frame's usercmd, right after BO3's CL_FinishMove fills it (buttons + held weapon).
//
// Retail BO3 (BlackOps3_dump.exe, matched to the 2015 debug ELF):
//   CL_FinishMove(LocalClientNum_t, usercmd_s*)  - found by its first 40 bytes (unique)
//   usercmd_s: +0x00 serverTime (int), +0x04 button bits (bitarray<72>: 3 x uint32, bit n = word n>>5, mask 0x80000000 >> (n&31)),
//              +0x20 weapon (Weapon: low 9 bits = weapon index)
//   button bits: 0 = attack (right trigger), 2 = melee, 0x18 = left trigger (dual wield / meleeWithLeftHand left fire)
//   weapon index -> WeaponVariantDef* table (found through BG_GetWeaponDef's lea), WeaponDef* at variant +0x18,
//   WeaponVariantDef +0x00 = szInternalName (the weapon's name, matched against t8_weapons.txt)
//   Bullet_Fire (RVA 0x1580000 in the 2026 dump) - matched by its actor rewind, weapClass 3 / 13 checks, damage-range calls
//     and additionalTracesOffset (field table 0x1078 -> +0xD78) read; CG_SimulateBulletFire (RVA 0x1238A60) - the only
//     caller of CG_PrepFireParams (0x12212A0), starts with BG_GetFireType / UsesChargeShot / shots-fired like the debug one
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>
#include <stdarg.h>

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
    strcpy_s(slash + 1, MAX_PATH - (slash + 1 - path), "t8_melee.log");
    FILE* f = nullptr;
    if (fopen_s(&f, path, "a") != 0 || !f) return;
    SYSTEMTIME t; GetLocalTime(&t);
    fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d  ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    va_list a; va_start(a, fmt); vfprintf(f, fmt, a); va_end(a);
    fputc('\n', f);
    fclose(f);
}

// ---------------------------------------------------------------- t8_weapons.txt: which weapons get which BO4 behaviour
// "[section]" lines, then one weapon name per line; '#' comments. Read once when the DLL loads.
enum ListSection { LIST_MELEE_LAYOUT, LIST_SCRIPT_WEAPON, LIST_FIRE_VARIANTS, LIST_ALT_ON_ADS, LIST_COUNT };
static const char* const kSections[LIST_COUNT] = { "bo4_melee_layout", "script_weapon", "fire_variants", "alt_on_ads" };
static char* g_names[LIST_COUNT][256];
static int g_nameCount[LIST_COUNT];
// [fire_variants] lines are "<weapon> fire:<xanim> [ads] [swim:<xanim>] [swimads]": the second variant's xanim for the fire /
// swim fire slots, and whether ADS fire / swim ADS fire alternate too (sharing that anim) - VARIANT_* bits
enum { VARIANT_FIRE = 1, VARIANT_ADS = 2, VARIANT_SWIM = 4, VARIANT_SWIM_ADS = 8 };
static int g_options[LIST_COUNT][256];
static char* g_fireAnim[256];   // [fire_variants] entry -> xanim for the fire slot's second variant
static char* g_swimAnim[256];   // ... and the swim fire slot's

static void LoadWeaponList()
{
    char path[MAX_PATH];
    DWORD n = GetModuleFileNameA(g_self, path, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return;
    char* slash = strrchr(path, '\\');
    if (!slash) return;
    strcpy_s(slash + 1, MAX_PATH - (slash + 1 - path), "t8_weapons.txt");
    FILE* f = nullptr;
    if (fopen_s(&f, path, "r") != 0 || !f) { Log("t8_weapons.txt not found next to the DLL - no weapon gets a BO4 behaviour"); return; }
    char line[256]; int section = -1;
    while (fgets(line, sizeof line, f))
    {
        char* s = line; while (*s == ' ' || *s == '\t') s++;
        char* e = s + strlen(s); while (e > s && (e[-1] == '\n' || e[-1] == '\r' || e[-1] == ' ' || e[-1] == '\t')) *--e = 0;
        if (!*s || *s == '#') continue;
        if (*s == '[')
        {
            section = -1;
            char* close = strchr(s, ']'); if (close) *close = 0;
            for (int k = 0; k < LIST_COUNT; k++) if (_stricmp(s + 1, kSections[k]) == 0) section = k;
            if (section < 0) Log("t8_weapons.txt: unknown section [%s] - its names are ignored", s + 1);
            continue;
        }
        if (section < 0 || g_nameCount[section] >= 256) continue;
        // the name is the first word; any words after it are options
        int options = 0, idx = g_nameCount[section];
        char* rest = s; while (*rest && *rest != ' ' && *rest != '\t') rest++;
        if (*rest)
        {
            *rest++ = 0;
            char* ctx = nullptr;
            for (char* w = strtok_s(rest, " \t", &ctx); w; w = strtok_s(nullptr, " \t", &ctx))
            {
                char* anim = strchr(w, ':'); if (anim) *anim++ = 0;
                if (_stricmp(w, "fire") == 0) { options |= VARIANT_FIRE; if (anim && *anim && section == LIST_FIRE_VARIANTS) g_fireAnim[idx] = _strdup(anim); }
                else if (_stricmp(w, "ads") == 0) options |= VARIANT_ADS;
                else if (_stricmp(w, "swim") == 0) { options |= VARIANT_SWIM; if (anim && *anim && section == LIST_FIRE_VARIANTS) g_swimAnim[idx] = _strdup(anim); }
                else if (_stricmp(w, "swimads") == 0) options |= VARIANT_SWIM_ADS;
                else Log("t8_weapons.txt: [%s] %s - unknown option '%s' ignored", kSections[section], s, w);
            }
        }
        g_options[section][idx] = options;
        g_names[section][g_nameCount[section]++] = _strdup(s);
    }
    fclose(f);
    for (int k = 0; k < LIST_COUNT; k++) Log("t8_weapons.txt [%s]: %d weapon(s)", kSections[k], g_nameCount[k]);
}

static uint8_t** g_weaponVariants;          // WeaponVariantDef* table, by weapon index (set by InstallHook)

// whether the weapon with this index is listed in a section - looked up by name once per index, then cached
static bool Listed(ListSection section, uint32_t index)
{
    // 0 = not looked up, 1 = listed, -1 = not; keyed by the variant too - the DLL outlives a map, and a new map's weapons
    // get new indices
    static int8_t cache[LIST_COUNT][512];
    static uint8_t* cachedFor[LIST_COUNT][512];
    index &= 0x1FF;
    if (index == 0 || !g_weaponVariants) return false;
    uint8_t* variant = g_weaponVariants[index];
    int8_t& c = cache[section][index];
    if (cachedFor[section][index] != variant) c = 0;
    if (c == 0)
    {
        const char* name = variant ? *(const char**)variant : nullptr; // WeaponVariantDef +0x00 szInternalName
        if (!name) return false; // not loaded yet: look again next time
        cachedFor[section][index] = variant;
        c = -1;
        for (int i = 0; i < g_nameCount[section]; i++)
            if (_stricmp(name, g_names[section][i]) == 0) { c = 1; Log("weapon %u (%s): %s", index, name, kSections[section]); break; }
    }
    return c == 1;
}

// diagnostics: the anim names a weapon variant carries in the fire slots (WeaponVariantDef +0x48 szXAnims, debug layout)
static void LogAnimSlots(uint8_t* variant)
{
    __try
    {
        const char** names = *(const char***)(variant + 0x48);
        if (!names) { Log("  szXAnims: null"); return; }
        const int slots[] = { 1, 4, 0x0A, 0x68, 0x85, 0xA1, 0xA6, 0xA7 };
        for (int s : slots) Log("  szXAnims[0x%X] = %s", s, names[s] ? (names[s][0] ? names[s] : "(empty)") : "(null)");
    }
    __except (EXCEPTION_EXECUTE_HANDLER) { Log("  szXAnims: unreadable at variant +0x48"); }
}

// a [fire_variants] weapon's VARIANT_* bits by weapon index (0 = not listed); cached like Listed
static int VariantOptions(uint32_t index)
{
    static int cache[512];          // -1 = not looked up
    static uint8_t* cachedFor[512];
    static bool init;
    if (!init) { for (int i = 0; i < 512; i++) cache[i] = -1; init = true; }
    index &= 0x1FF;
    if (index == 0 || !g_weaponVariants || g_nameCount[LIST_FIRE_VARIANTS] == 0) return 0;
    uint8_t* variant = g_weaponVariants[index];
    if (cachedFor[index] != variant) cache[index] = -1;
    if (cache[index] < 0)
    {
        const char* name = variant ? *(const char**)variant : nullptr;
        if (!name) return 0;
        cachedFor[index] = variant;
        cache[index] = 0;
        for (int i = 0; i < g_nameCount[LIST_FIRE_VARIANTS]; i++)
            if (_stricmp(name, g_names[LIST_FIRE_VARIANTS][i]) == 0)
            {
                cache[index] = g_options[LIST_FIRE_VARIANTS][i];
                Log("weapon %u (%s): fire_variants 0x%X", index, name, cache[index]);
                LogAnimSlots(variant);
                break;
            }
    }
    return cache[index];
}

// The second variants go in the left-hand fire / swim fire slots of the weapon's anim name list (WeaponVariantDef +0x48
// szXAnims). BO3's linker drops left-hand anims from a weapon that isn't dual wield (2026-11-25 test: slot 0xA1 came out
// empty with fireAnimLeft set in the GDT), so the DLL writes the names itself - the way Blakintosh's weapon_tech (MIT) adds
// its anims: the client builds the viewmodel's anim tree from these names when the weapon is raised, so the anim loads
// into that slot. The xanim has to be in the map's fast file (zone: xanim,<name>). Done once per weapon variant, from the
// first frames on, before the weapon is first raised. A slot that already has an anim is left alone.
const int VARIANT_ANIMS = 0x48;
static const int SLOT_FIRE_LEFT_IDX = 0xA1, SLOT_SWIM_FIRE_LEFT_IDX = 0xA6;
static void InstallVariantAnims()
{
    static uint8_t* done[512];
    static int tick;
    if (!g_weaponVariants || g_nameCount[LIST_FIRE_VARIANTS] == 0 || (tick++ & 31) != 0) return;
    for (int idx = 1; idx < 512; idx++)
    {
        uint8_t* variant = g_weaponVariants[idx];
        if (!variant || done[idx] == variant) continue;
        const char* name = *(const char**)variant;
        if (!name) continue;
        done[idx] = variant;
        for (int i = 0; i < g_nameCount[LIST_FIRE_VARIANTS]; i++)
        {
            if (_stricmp(name, g_names[LIST_FIRE_VARIANTS][i]) != 0) continue;
            __try
            {
                const char** names = *(const char***)(variant + VARIANT_ANIMS);
                if (!names) { Log("weapon %d (%s): no anim list - fire variants not installed", idx, name); break; }
                const struct { int slot; char* anim; } put[] = { { SLOT_FIRE_LEFT_IDX, g_fireAnim[i] }, { SLOT_SWIM_FIRE_LEFT_IDX, g_swimAnim[i] } };
                for (auto& p : put)
                {
                    if (!p.anim) continue;
                    const char* had = names[p.slot];
                    if (had && had[0] && _stricmp(had, p.anim) != 0) { Log("weapon %d (%s): slot 0x%X already holds %s - left alone", idx, name, p.slot, had); continue; }
                    names[p.slot] = p.anim;
                    Log("weapon %d (%s): anim list %p slot 0x%X = %s", idx, name, (void*)names, p.slot, p.anim);
                }
            }
            __except (EXCEPTION_EXECUTE_HANDLER) { Log("weapon %d (%s): anim list not writable - fire variants not installed", idx, name); }
            break;
        }
    }
}

// the anim a weapon carries in a slot ("" when none / unreadable)
static const char* SlotAnim(uint32_t index, int slot)
{
    uint8_t* variant = (index & 0x1FF) && g_weaponVariants ? g_weaponVariants[index & 0x1FF] : nullptr;
    if (!variant) return "";
    __try { const char** names = *(const char***)(variant + VARIANT_ANIMS); return names && names[slot] ? names[slot] : ""; }
    __except (EXCEPTION_EXECUTE_HANDLER) { return ""; }
}

// ---------------------------------------------------------------- signature scan (committed, readable memory only)
static uint8_t* FindPattern(const char* pattern)
{
    uint8_t bytes[128]; bool wild[128]; int len = 0;
    for (const char* p = pattern; *p && len < 128;)
    {
        if (*p == ' ') { p++; continue; }
        if (*p == '?') { wild[len] = true; bytes[len++] = 0; p += (p[1] == '?') ? 2 : 1; continue; }
        char hex[3] = { p[0], p[1], 0 };
        wild[len] = false; bytes[len++] = (uint8_t)strtoul(hex, nullptr, 16); p += 2;
    }
    uint8_t* base = (uint8_t*)GetModuleHandleA(nullptr);
    auto dos = (IMAGE_DOS_HEADER*)base;
    auto nt = (IMAGE_NT_HEADERS64*)(base + dos->e_lfanew);
    uint8_t* end = base + nt->OptionalHeader.SizeOfImage;
    uint8_t* found = nullptr; int hits = 0;
    for (uint8_t* region = base; region < end;)
    {
        MEMORY_BASIC_INFORMATION mbi;
        if (!VirtualQuery(region, &mbi, sizeof mbi)) break;
        uint8_t* rEnd = (uint8_t*)mbi.BaseAddress + mbi.RegionSize;
        bool readable = mbi.State == MEM_COMMIT && !(mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) &&
            (mbi.Protect & (PAGE_READONLY | PAGE_READWRITE | PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_WRITECOPY | PAGE_EXECUTE_WRITECOPY));
        if (readable)
            for (uint8_t* q = region; q + len <= rEnd && q + len <= end; q++)
            {
                int k = 0;
                while (k < len && (wild[k] || q[k] == bytes[k])) k++;
                if (k == len) { if (!found) found = q; hits++; }
            }
        region = rEnd;
    }
    if (hits != 1) { Log("pattern %s: %d matches (need exactly 1)", pattern, hits); return nullptr; }
    return found;
}

// ---------------------------------------------------------------- the hook
struct usercmd_s;
typedef void(__fastcall* FinishMove_t)(int localClientNum, usercmd_s* cmd);
static FinishMove_t g_finishMoveOriginal;   // trampoline: the 15 original prologue bytes + jump back

const int BTN_ATTACK = 0, BTN_MELEE = 2, BTN_ADS = 0x0B, BTN_LEFT = 0x18;   // 0x0B = ADS (debug PM_UpdateAimDownSightFlag)
const int COMBO_WINDOW_MS = 100;            // left + right trigger count as "together" within this time

static inline uint32_t* Buttons(usercmd_s* cmd) { return (uint32_t*)((uint8_t*)cmd + 4); }
static inline bool Bit(usercmd_s* cmd, int n) { return (Buttons(cmd)[n >> 5] & (0x80000000u >> (n & 31))) != 0; }
static inline void SetBit(usercmd_s* cmd, int n, bool on)
{
    uint32_t m = 0x80000000u >> (n & 31);
    if (on) Buttons(cmd)[n >> 5] |= m; else Buttons(cmd)[n >> 5] &= ~m;
}

static bool UsesBo4Layout(usercmd_s* cmd)
{
    uint64_t weapon = *(uint64_t*)((uint8_t*)cmd + 0x20);
    return Listed(LIST_MELEE_LAYOUT, (uint32_t)(weapon & 0x1FF));
}

// per local client: a trigger pressed alone is held back for COMBO_WINDOW_MS in case the other one follows
struct HandState { bool pending, pendingRight, passed, combo; int pressedAt, comboStart; };
static HandState g_state[4];

static void Remap(int lc, usercmd_s* cmd)
{
    HandState& s = g_state[lc & 3];
    if (!UsesBo4Layout(cmd)) { s = HandState(); return; }
    int now = *(int*)cmd;
    bool right = Bit(cmd, BTN_ATTACK), left = Bit(cmd, BTN_LEFT), melee = Bit(cmd, BTN_MELEE);

    if (s.combo)
    {
        // both triggers: plain melee (deploy) - the melee bit for a short burst, both triggers swallowed until released
        if (!right && !left) s.combo = false;
        else
        {
            SetBit(cmd, BTN_ATTACK, false); SetBit(cmd, BTN_LEFT, false);
            SetBit(cmd, BTN_MELEE, now - s.comboStart < COMBO_WINDOW_MS);
            return;
        }
    }
    if (right && left)
    {
        if (s.pending && now - s.pressedAt < COMBO_WINDOW_MS)
        {
            s.combo = true; s.comboStart = now; s.pending = false; s.passed = false;
            SetBit(cmd, BTN_ATTACK, false); SetBit(cmd, BTN_LEFT, false); SetBit(cmd, BTN_MELEE, true);
            return;
        }
        s.pending = false; // one held long before the other: BO3's own handling
    }
    else if (right || left)
    {
        // one trigger alone: held back for the combo window, then passed on (beam / strike)
        if (!s.pending && !s.passed) { s.pending = true; s.pendingRight = right; s.pressedAt = now; }
        if (s.pending)
        {
            if (now - s.pressedAt < COMBO_WINDOW_MS) { SetBit(cmd, BTN_ATTACK, false); SetBit(cmd, BTN_LEFT, false); }
            else { s.pending = false; s.passed = true; }
        }
    }
    else
    {
        // released inside the window with no combo: a quick tap - send it now, for this frame
        if (s.pending) SetBit(cmd, s.pendingRight ? BTN_ATTACK : BTN_LEFT, true);
        s.pending = false; s.passed = false;
    }

    // the melee button: the strike (left power melee)
    if (melee) { SetBit(cmd, BTN_MELEE, false); SetBit(cmd, BTN_LEFT, true); }
}

// ---------------------------------------------------------------- BO4's bAltWeaponOnADS (the Spectral Shield)
// BO4 (retail tunables +0x10D6): holding ADS swaps to the alt weapon, releasing swaps back; you can still move. BO3 has no such
// field, and a dual-wield weapon's ADS fires its left hand. Recognised from the weapon's own data, no extra GDT key:
// a dual-wield weapon whose alt weapon has altWeaponDisableSwitching (only the shield keys of the 1,256 weapons checked).
// While ADS is held the frame's requested weapon becomes the alt weapon; BO3's client still has the key selected, so on
// release the command goes back to the key by itself. ADS is kept from the game during the swap, or the key's left hand would fire.
static inline uint8_t* WeaponVariant(uint32_t index) { return (index && g_weaponVariants) ? g_weaponVariants[index] : nullptr; }
static inline uint8_t* VariantDef(uint8_t* variant) { return variant ? *(uint8_t**)(variant + 0x18) : nullptr; }

const int VARIANT_ALT_INDEX = 0x180, VARIANT_ALT_RAISE_MS = 0x1C0;           // WeaponVariantDef
const int DEF_DUAL_WIELD = 0xE8C, DEF_ALT_DISABLE_SWITCHING = 0xE9C, DEF_ALT_DROP_MS = 0xB04;   // WeaponDef (field table - 0x300)

static int g_adsSince[4]; // serverTime ADS went down on the key (0 = not held)
static const void* g_anyPs;   // the last playerState the anim mapper saw (diagnostics only)
static uint32_t g_swapKey, g_swapAlt; // the last alt-on-ADS pair seen (diagnostics only)

// diagnostics (2026-11-25: "let go of ADS, have to press it again to swap back" + first-ADS put-away): every change of the
// requested weapon, the playerState weapon (+0x2C0), weapon state (+0x5C), its alt-switch weapon (+0x2D0) and the ADS bits,
// while the key or its alt is involved. Offsets from the BO3 debug ELF (PM_Weapon_CheckForChangeWeapon / BG_IsAltSwitch).
static void LogSwapState(usercmd_s* cmd, const char* when)
{
    if (!g_swapKey) return;
    uint32_t want = (uint32_t)(*(uint64_t*)((uint8_t*)cmd + 0x20) & 0x1FF);
    uint32_t from = (uint32_t)(*(uint64_t*)((uint8_t*)cmd + 0x30) & 0x1FF);
    uint32_t psWeapon = 0, psAlt = 0; int psState = -1;
    if (g_anyPs)
    {
        psWeapon = (uint32_t)(*(const uint64_t*)((const uint8_t*)g_anyPs + 0x2C0) & 0x1FF);
        psState = *(const int*)((const uint8_t*)g_anyPs + 0x5C);
        psAlt = (uint32_t)(*(const uint64_t*)((const uint8_t*)g_anyPs + 0x2D0) & 0x1FF);
    }
    bool involved = want == g_swapKey || want == g_swapAlt || psWeapon == g_swapKey || psWeapon == g_swapAlt;
    int ads = (Bit(cmd, BTN_ADS) ? 1 : 0) | (Bit(cmd, BTN_LEFT) ? 2 : 0);
    static uint32_t lastIn[6], lastOut[6]; static int lines = 0;
    uint32_t* last = when[0] == 'i' ? lastIn : lastOut;
    uint32_t now[6] = { want, from, psWeapon, (uint32_t)psState, psAlt, (uint32_t)ads };
    if (!involved || lines >= 400 || memcmp(now, last, sizeof(now)) == 0) return;
    memcpy(last, now, sizeof(now)); lines++;
    Log("swap %s: time %d cmd weapon %u (alt-switch from %u), ps %p weapon %u state %d alt-switch %u, ads bits %d",
        when, *(int*)cmd, want, from, g_anyPs, psWeapon, psState, psAlt, ads);
}

static void AltOnAds(int lc, usercmd_s* cmd)
{
    int& since = g_adsSince[lc & 3];
    uint64_t* weaponField = (uint64_t*)((uint8_t*)cmd + 0x20);
    uint64_t weapon = *weaponField;
    uint8_t* variant = WeaponVariant((uint32_t)(weapon & 0x1FF));
    uint8_t* def = VariantDef(variant);
    // which weapons: BO4's flag itself, listed under [alt_on_ads] by the exporter (the Reaper Scythe, 2026-11-25), or - for
    // lists written before that section existed - a dual-wield weapon whose alt has altWeaponDisableSwitching (the shield keys)
    bool listed = def && Listed(LIST_ALT_ON_ADS, (uint32_t)(weapon & 0x1FF));
    bool dualWield = def && def[DEF_DUAL_WIELD] != 0;
    if (!def || (!listed && !dualWield)) { since = 0; return; }
    uint32_t altIndex = *(uint32_t*)(variant + VARIANT_ALT_INDEX) & 0x1FF;
    uint8_t* altVariant = WeaponVariant(altIndex);
    uint8_t* altDef = VariantDef(altVariant);
    if (!altDef || (!listed && !altDef[DEF_ALT_DISABLE_SWITCHING])) { since = 0; return; }

    g_swapKey = (uint32_t)(weapon & 0x1FF); g_swapAlt = altIndex;
    static uint32_t logged[16];
    uint32_t index = (uint32_t)(weapon & 0x1FF);
    if (!(logged[index >> 5] & (1u << (index & 31))))
    {
        logged[index >> 5] |= 1u << (index & 31);
        const char* name = *(const char**)variant; const char* altName = *(const char**)altVariant;
        Log("ADS alt switch on weapon %u (%s) -> %u (%s), drop %d ms, raise %d ms", index, name ? name : "?", altIndex, altName ? altName : "?",
            *(int*)(def + DEF_ALT_DROP_MS), *(int*)(altVariant + VARIANT_ALT_RAISE_MS));
    }

    // BO4's +0x10FE: the two hands keep their own buttons. Retail BO3's PM_WeaponGetFireButton swaps them when usercmd
    // +0x4C (lastInput) isn't 0 and has no flag to stop it, so it's cleared while this weapon is held
    uint16_t* lastInput = (uint16_t*)((uint8_t*)cmd + 0x4C);
    uint16_t originalInput = *lastInput;
    if (dualWield) *lastInput = 0;   // (only a dual-wield weapon has two hands to swap)

    // diagnostics: each change of the two trigger bits, capped so the log stays small
    static int lastBits = -1, logLines = 0;
    int bits = (Bit(cmd, BTN_ATTACK) ? 1 : 0) | (Bit(cmd, BTN_LEFT) ? 2 : 0);
    if (bits != lastBits && logLines < 60)
    {
        lastBits = bits; logLines++;
        Log("alt-on-ADS weapon: time %d, fire %d, ads %d, lastInput was %u, weapon handle %llX", *(int*)cmd, bits & 1, (bits >> 1) & 1, (unsigned)originalInput, (unsigned long long)weapon);
    }

    // ADS on a weapon that isn't dual wield is button bit 0x0B (debug PM_UpdateAimDownSightFlag tests bit 11); the PC ADS key
    // sets the left-trigger bit 0x18 too. The dual-wield shield key's "ADS" is only 0x18 (its left hand).
    // Only 0x18 follows the key: 0x0B stays set after release while the game isn't allowed to ADS, until the next press
    // (2026-11-25 log: "ads bits 1" for seconds after letting go), so swapping on it needed a second press to come back.
    bool adsHeld = Bit(cmd, BTN_LEFT);
    // a weapon that isn't dual wield (the Scythe): the ADS button only swaps to the alt - it never reaches the game as ADS.
    // Passing it on (2026-11-25 test) left the player in ADS after the swap back, and a quick click went into ADS and stayed;
    // the user: in BO4 ADS is disabled on it. Clearing only 0x18 wasn't enough (still ADS'd: bit 0x0B).
    if (!dualWield) { SetBit(cmd, BTN_LEFT, false); SetBit(cmd, BTN_ADS, false); }
    if (!adsHeld) { since = 0; return; }
    int now = *(int*)cmd;
    if (since == 0) since = now;
    ((uint64_t*)((uint8_t*)cmd + 0x30))[0] = weapon;           // lastWeaponAltModeSwitch: the weapon we swapped from
    *weaponField = (weapon & ~(uint64_t)0x1FF) | altIndex;     // the requested weapon, same attachments
    if (now - since < *(int*)(def + DEF_ALT_DROP_MS) + *(int*)(altVariant + VARIANT_ALT_RAISE_MS))
        SetBit(cmd, BTN_LEFT, false);
}

// BO4 counts an [alt_on_ads] weapon's alt as the same hero gadget. BO3's BG_PlayerGadget_UpdateGadgetState turns a hero gadget
// off (penalty 2, "switched weapon") as soon as the held weapon isn't the gadget weapon itself, and the client then switches
// to the last primary - the Scythe's first-ADS put-away (2026-11-25 log: alt ready, then cmd weapon -> the primary). Only that
// case is skipped: penalty 2, gadget weapon listed, the playerState weapon (+0x2C0) is its alt. Power running out, EMP etc.
// still turn it off. BG_PlayerGadget_OnGadgetOff(pmove_t*, Weapon, gadgetHeldSlot_e, gadgetOffPenalty_e), retail 0x13DF00.
typedef void(__fastcall* GadgetOff_t)(void* pm, uint64_t weapon, int slot, int penalty);
static GadgetOff_t g_gadgetOffOriginal;
static void __fastcall GadgetOffHook(void* pm, uint64_t weapon, int slot, int penalty)
{
    const int PENALTY_WEAPON_SWITCH = 2;
    uint32_t key = (uint32_t)(weapon & 0x1FF);
    const uint8_t* ps = pm ? *(const uint8_t**)pm : nullptr;
    if (penalty == PENALTY_WEAPON_SWITCH && ps && Listed(LIST_ALT_ON_ADS, key))
    {
        uint8_t* variant = WeaponVariant(key);
        uint32_t alt = variant ? (*(uint32_t*)(variant + VARIANT_ALT_INDEX) & 0x1FF) : 0;
        uint32_t held = (uint32_t)(*(const uint64_t*)(ps + 0x2C0) & 0x1FF);
        if (alt && held == alt)
        {
            static int logLines = 0;
            if (logLines < 10) { logLines++; Log("hero gadget kept on: weapon %u, slot %d, holding its alt %u", key, slot, alt); }
            return;
        }
    }
    static int offLines = 0;
    if (offLines < 20 && Listed(LIST_ALT_ON_ADS, key)) { offLines++; Log("hero gadget off: weapon %u, slot %d, penalty %d", key, slot, penalty); }
    g_gadgetOffOriginal(pm, weapon, slot, penalty);
}

static void __fastcall FinishMoveHook(int localClientNum, usercmd_s* cmd)
{
    g_finishMoveOriginal(localClientNum, cmd);
    InstallVariantAnims();
    if (cmd) { LogSwapState(cmd, "in "); Remap(localClientNum, cmd); AltOnAds(localClientNum, cmd); LogSwapState(cmd, "out"); }
}

// ---------------------------------------------------------------- BO4's script weapons ([script_weapon])
// BO4 weapType 9 (script): firing runs the weapon's script only - the engine fires no bullet (no damage, no impacts, no
// tracer). BO3 has no such type, so the weapon stays a bullet weapon and the DLL skips its bullet in both places one is fired:
//   Bullet_Fire(gentity_t*, float, const weaponParms*, const gentity_t*, int)   - server: the traces, damage and the
//       impacts other players see. FireWeapon sends "weapon_fired" before it, so the weapon's script still runs.
//   CG_SimulateBulletFire(LocalClientNum_t, centity_t*, uint, const playerState_s*, Weapon, int, int, int, bool, vec3_t*,
//       vec3_t*) - client: the local player's predicted traces, impact effects and tracers.
// Both return nothing. weaponParms +0x48 = WeaponVariantDef* (the debug build's Bullet_Fire reads the name for its
// profiler label from there); the client gets the Weapon handle itself (low 9 bits = index).

// whether this WeaponVariantDef is listed in a section - for the server, which has the variant, not the index; cached by
// pointer (a new map's variants are new pointers). Only the server thread calls it.
static bool ListedVariant(ListSection section, const uint8_t* variant)
{
    static const uint8_t* seen[64]; static int8_t result[64]; static int next;
    if (!variant) return false;
    for (int i = 0; i < 64; i++) if (seen[i] == variant) return result[i] == 1;
    const char* name = *(const char* const*)variant; // WeaponVariantDef +0x00 szInternalName
    if (!name) return false;
    int8_t r = -1;
    for (int i = 0; i < g_nameCount[section]; i++)
        if (_stricmp(name, g_names[section][i]) == 0) { r = 1; Log("server: %s is a %s - no engine bullets", name, kSections[section]); break; }
    int slot = next++ & 63; seen[slot] = variant; result[slot] = r;
    return r == 1;
}

typedef void(__fastcall* BulletFire_t)(void* attacker, float spread, const uint8_t* weaponParms, void* other, uint64_t gameTime);
static BulletFire_t g_bulletFireOriginal;
static void __fastcall BulletFireHook(void* attacker, float spread, const uint8_t* weaponParms, void* other, uint64_t gameTime)
{
    if (weaponParms && ListedVariant(LIST_SCRIPT_WEAPON, *(const uint8_t* const*)(weaponParms + 0x48))) return;
    g_bulletFireOriginal(attacker, spread, weaponParms, other, gameTime);
}

// eleven arguments, all passed on unchanged (8-byte registers / stack slots)
typedef void(__fastcall* SimulateBulletFire_t)(uint64_t, uint64_t, uint64_t, uint64_t, uint64_t, uint64_t, uint64_t, uint64_t, uint64_t, uint64_t, uint64_t);
static SimulateBulletFire_t g_simulateBulletFireOriginal;
static uint64_t VariantTracerTag(uint64_t ps, uint64_t weapon, uint64_t tag);   // [fire_variants] - defined below
static void __fastcall SimulateBulletFireHook(uint64_t lc, uint64_t cent, uint64_t a2, uint64_t ps, uint64_t weapon, uint64_t a5, uint64_t a6,
    uint64_t a7, uint64_t a8, uint64_t a9, uint64_t a10)
{
    if (Listed(LIST_SCRIPT_WEAPON, (uint32_t)(weapon & 0x1FF))) return;
    a2 = VariantTracerTag(ps, weapon, a2);   // a2 = the tag the tracer / bullet starts from (CG_PrepFireParams)
    g_simulateBulletFireOriginal(lc, cent, a2, ps, weapon, a5, a6, a7, a8, a9, a10);
}

// ---------------------------------------------------------------- BO4's fire anim variants ([fire_variants])
// Retail BO4 (BlackOps4_dump 0x4224020) adds playerState +0x101C % count to the slot BG_MapWeaponAnimStateToAnimIndex picks for
// fire / ADS fire / swim fire / swim ADS fire; +0x101C goes up by one each shot, so a 2-variant weapon (the Reaper Scythe) fires
// R, L, R, L. BO3 has no variant slots: the exporter puts the second variant in the left-hand key of the same anim (fireAnimLeft /
// swimCombatFireLeft - unused on a weapon that isn't dual wield) and this hook sends every other shot's slot there.
// Retail BO3 BG_MapWeaponAnimStateToAnimIndex(const playerState_s*, int state, Weapon, PlayerHandIndex, bool) -> slot, found by its
// prologue + "hand == 1" branch. Slots (BO3 field table, weapon anim array): fire 4, ADS fire 0x68, swim fire 0x85, swim ADS fire
// 0x86; left hand fire 0xA1, left hand swim fire 0xA6. CG StartWeaponAnim plays any slot of the weapon's tree on its viewmodel.
// Which shot: BO3's playerState has no variant counter, so the clip parity stands in for it (one round per shot): a full clip's
// first shot plays the first variant, like BO4's counter after a raise.
typedef int(__fastcall* MapAnim_t)(const void* ps, int state, uint64_t weapon, int hand, uint64_t arg5);
typedef int(__fastcall* AmmoInClip_t)(const void* ps, uint64_t weapon);
static MapAnim_t g_mapAnimOriginal;
static AmmoInClip_t g_ammoInClip;
static bool g_variantHeld;      // the viewmodel weapon the client last looked up (right hand) is a [fire_variants] weapon
static const void* g_variantPs; // ... and its playerState / Weapon (the flash hook has neither)
static uint64_t g_variantWeapon;

// which variant the shot that ammoInClip has just left is: 0 = the first (BO3's own slot), 1 = the second (left-hand slot)
static int VariantForAmmo(int ammo) { return ((ammo + 1) & 1) != 0 ? 1 : 0; }

const int SLOT_FIRE = 4, SLOT_ADS_FIRE = 0x68, SLOT_SWIM_FIRE = 0x85, SLOT_SWIM_ADS_FIRE = 0x86;
const int SLOT_FIRE_LEFT = 0xA1, SLOT_SWIM_FIRE_LEFT = 0xA6;

static int __fastcall MapAnimHook(const void* ps, int state, uint64_t weapon, int hand, uint64_t arg5)
{
    int slot = g_mapAnimOriginal(ps, state, weapon, hand, arg5);
    if (ps && hand == 0) g_anyPs = ps;
    if (!ps || !g_ammoInClip) return slot;
    int options = VariantOptions((uint32_t)(weapon & 0x1FF));
    if (hand == 0) g_variantHeld = options != 0;
    if (!options) return slot;
    if (hand == 0) { g_variantPs = ps; g_variantWeapon = weapon; }
    int bit = slot == SLOT_FIRE ? VARIANT_FIRE : slot == SLOT_ADS_FIRE ? VARIANT_ADS : slot == SLOT_SWIM_FIRE ? VARIANT_SWIM : slot == SLOT_SWIM_ADS_FIRE ? VARIANT_SWIM_ADS : 0;
    int result = slot;
    int ammo = g_ammoInClip(ps, weapon);
    if (hand == 0 && bit && (options & bit) && VariantForAmmo(ammo) == 1)   // odd shot: the second variant (even: BO3's own slot)
    {
        int left = (bit == VARIANT_FIRE || bit == VARIANT_ADS) ? SLOT_FIRE_LEFT : SLOT_SWIM_FIRE_LEFT;
        if (SlotAnim((uint32_t)(weapon & 0x1FF), left)[0]) result = left;   // only when that slot has its anim
    }
    // diagnostics (2026-11-25 test: "neither anim plays"): every lookup for a listed weapon, capped
    static int logLines = 0; static int lastState = -1, lastAmmo = -1, lastResult = -1;
    if (logLines < 200 && (state != lastState || ammo != lastAmmo || result != lastResult))
    {
        logLines++; lastState = state; lastAmmo = ammo; lastResult = result;
        Log("anim map: state %d hand %d arg5 %llu -> slot 0x%X, ammo %d -> 0x%X", state, hand, (unsigned long long)(arg5 & 0xFF), slot, ammo, result);
    }
    return result;
}

// ---------------------------------------------------------------- muzzle flash + tracer from the barrel that fired
// BO4 (debug CG_AddPlayerWeaponFx -> CG_GetWeaponBarrelFlashTag -> BG_GetWeaponBarrelFlashTag): the flash tag is tag_flash /
// tag_flash2 / ... by (first barrel + shot) % barrel count - a "Dual Barrel" weapon alternates. BO3 never does that for a
// player weapon: a right-hand shot always flashes and traces from tag_flash (on the Scythe's viewmodel: the LEFT barrel;
// tag_flash2 is the right one). For [fire_variants] weapons the first variant (BO3's own slot, the R anim) now uses tag_flash2
// and the second (the L anim) tag_flash, by the same clip parity as the anims:
//   - flash: retail WeaponFlash (0x129C170) is Arxan-guarded, so the hook is on what it plays the effect with
//     (0x7F8B60: lc, FxEffectDef*, DObj handle, tag, ...) - only for the weapon's own view / world flash effect
//     (WeaponDef +0x2E0 / +0x2E8, as BG_ViewFlashEffect / BG_WorldFlashEffect read them)
//   - tracer: CG_SimulateBulletFire's tag argument (above)
// tag_flash / tag_flash2's script-string ids live in globals BO3 fills at startup (lea "tag_flash2" / call SL / store); found
// from that code, read when used.
static uint32_t* g_tagFlashId;
static uint32_t* g_tagFlash2Id;

// the global BO3 stores a scr_const string's id in: its registration is lea rcx,"name" / mov [prev],eax / call SL_... /
// lea rcx,"next" / mov [this],eax - the store 25 bytes after the lea
static uint32_t* FindScrConstGlobal(const char* name)
{
    uint8_t* base = (uint8_t*)GetModuleHandleA(nullptr);
    auto nt = (IMAGE_NT_HEADERS64*)(base + ((IMAGE_DOS_HEADER*)base)->e_lfanew);
    uint8_t* end = base + nt->OptionalHeader.SizeOfImage;
    size_t len = strlen(name) + 1;
    uint8_t* str = nullptr;
    for (uint8_t* region = base; region < end && !str;)
    {
        MEMORY_BASIC_INFORMATION mbi;
        if (!VirtualQuery(region, &mbi, sizeof mbi)) break;
        uint8_t* rEnd = (uint8_t*)mbi.BaseAddress + mbi.RegionSize;
        // any readable page: the 2026-11-25 test found nothing in PAGE_READONLY ones only (retail's sections aren't marked that way)
        bool readable = mbi.State == MEM_COMMIT && !(mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) &&
            (mbi.Protect & (PAGE_READONLY | PAGE_READWRITE | PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_WRITECOPY | PAGE_EXECUTE_WRITECOPY));
        if (readable)
            for (uint8_t* q = region + 1; q + len <= rEnd; q++)
                if (q[-1] == 0 && memcmp(q, name, len) == 0) { str = q; break; }
        region = rEnd;
    }
    if (!str) { Log("scr_const %s: string not found in memory", name); return nullptr; }
    for (uint8_t* region = base; region < end;)
    {
        MEMORY_BASIC_INFORMATION mbi;
        if (!VirtualQuery(region, &mbi, sizeof mbi)) break;
        uint8_t* rEnd = (uint8_t*)mbi.BaseAddress + mbi.RegionSize;
        bool readable = mbi.State == MEM_COMMIT && !(mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) &&
            (mbi.Protect & (PAGE_READONLY | PAGE_READWRITE | PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_WRITECOPY | PAGE_EXECUTE_WRITECOPY));
        if (readable)
            for (uint8_t* q = region; q + 32 <= rEnd; q++)
            {
                if (q[0] != 0x48 || q[1] != 0x8D || q[2] != 0x0D || q + 7 + *(int32_t*)(q + 3) != str) continue;
                if (q[13] != 0xE8 || q[18] != 0x48 || q[19] != 0x8D || q[20] != 0x0D || q[25] != 0x89 || q[26] != 0x05) continue;
                return (uint32_t*)(q + 31 + *(int32_t*)(q + 27));
            }
        region = rEnd;
    }
    Log("scr_const %s: string at exe+0x%llX, but no registration code found", name, (unsigned long long)(str - base));
    return nullptr;
}

// the tag a [fire_variants] weapon's shot should use instead of tag_flash (tag unchanged otherwise)
static uint32_t VariantFlashTag(const void* ps, uint64_t weapon, uint32_t tag, const char* who)
{
    if (!g_tagFlashId || !g_tagFlash2Id || !ps || !g_ammoInClip || tag == 0 || tag != *g_tagFlashId || *g_tagFlash2Id == 0) return tag;
    if (!(VariantOptions((uint32_t)(weapon & 0x1FF)) & (VARIANT_FIRE | VARIANT_ADS))) return tag;
    int ammo = g_ammoInClip(ps, weapon);
    uint32_t result = VariantForAmmo(ammo) == 0 ? *g_tagFlash2Id : tag;
    static int logLines = 0;   // diagnostics: are flash / tracer in step with the anims (anim map lines)?
    if (logLines < 60) { logLines++; Log("%s: ammo %d -> %s", who, ammo, result == tag ? "tag_flash (left barrel)" : "tag_flash2 (right barrel)"); }
    return result;
}

static uint64_t VariantTracerTag(uint64_t ps, uint64_t weapon, uint64_t tag)
{
    uint32_t t = VariantFlashTag((const void*)ps, weapon, (uint32_t)tag, "tracer");
    return (tag & ~0xFFFFFFFFull) | t;
}

// four stack arguments (the callee reads up to [rsp+98h] = the 8th); all passed on unchanged
typedef void(__fastcall* PlayBoltedFx_t)(int lc, const void* effect, int dobjHandle, uint32_t tag, uint64_t a4, uint64_t a5, uint64_t a6, uint64_t a7);
static PlayBoltedFx_t g_playBoltedFxOriginal;
static void __fastcall PlayBoltedFxHook(int lc, const void* effect, int dobjHandle, uint32_t tag, uint64_t a4, uint64_t a5, uint64_t a6, uint64_t a7)
{
    if (g_variantHeld && effect && g_weaponVariants && g_tagFlashId && tag == *g_tagFlashId)
    {
        uint8_t* def = VariantDef(WeaponVariant((uint32_t)(g_variantWeapon & 0x1FF)));
        if (def && (effect == *(const void**)(def + 0x2E0) || effect == *(const void**)(def + 0x2E8)))
            tag = VariantFlashTag(g_variantPs, g_variantWeapon, tag, effect == *(const void**)(def + 0x2E0) ? "view flash" : "world flash");
    }
    g_playBoltedFxOriginal(lc, effect, dobjHandle, tag, a4, a5, a6, a7);
}

// ---------------------------------------------------------------- hook install
// target's first `stolen` bytes (whole, position-independent instructions, at least 14) move to a trampoline that jumps
// back; they're replaced by an absolute jump to the hook (+ nops). Returns the trampoline (call it for the original).
static void* Detour(uint8_t* target, int stolen, void* hook)
{
    uint8_t* tramp = (uint8_t*)VirtualAlloc(nullptr, 64, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    if (!tramp) { Log("VirtualAlloc failed"); return nullptr; }
    memcpy(tramp, target, stolen);
    uint8_t jmpBack[14] = { 0xFF, 0x25, 0, 0, 0, 0 };
    *(uint64_t*)(jmpBack + 6) = (uint64_t)(target + stolen);
    memcpy(tramp + stolen, jmpBack, sizeof jmpBack);
    FlushInstructionCache(GetCurrentProcess(), tramp, 64);

    uint8_t patch[32];
    memset(patch, 0x90, sizeof patch);
    patch[0] = 0xFF; patch[1] = 0x25; memset(patch + 2, 0, 4);
    *(uint64_t*)(patch + 6) = (uint64_t)hook;
    DWORD old;
    if (!VirtualProtect(target, stolen, PAGE_EXECUTE_READWRITE, &old)) { Log("VirtualProtect failed"); VirtualFree(tramp, 0, MEM_RELEASE); return nullptr; }
    memcpy(target, patch, stolen);
    VirtualProtect(target, stolen, old, &old);
    FlushInstructionCache(GetCurrentProcess(), target, stolen);
    return tramp;
}

static bool InstallHook()
{
    // CL_FinishMove prologue: mov [rsp+8],rbx / mov [rsp+10h],rsi / push rdi / sub rsp,20h (15 bytes), then mov rdi,rdx / mov ebx,ecx / call ...
    uint8_t* target = FindPattern("48 89 5C 24 08 48 89 74 24 10 57 48 83 EC 20 48 8B FA 8B D9 E8 ?? ?? ?? ?? 4C 8B 80 ?? ?? 00 00 F3 0F 10 0D");
    if (!target) { Log("CL_FinishMove not found - nothing changed"); return false; }
    // BG_GetWeaponDef: lea r14,[weaponVariants] / mov esi,edx / and eax,1FFh / mov rax,[r14+rax*8] / mov rdi,[rax+18h]
    uint8_t* lea = FindPattern("4C 8D 35 ?? ?? ?? ?? 8B F2 25 FF 01 00 00 49 8B 04 C6 48 8B 78 18");
    if (!lea) { Log("weapon table not found - nothing changed"); return false; }
    g_weaponVariants = (uint8_t**)(lea + 7 + *(int32_t*)(lea + 3));

    g_finishMoveOriginal = (FinishMove_t)Detour(target, 15, (void*)&FinishMoveHook);
    if (!g_finishMoveOriginal) return false;
    uint8_t* exe = (uint8_t*)GetModuleHandleA(nullptr);
    Log("hooked CL_FinishMove at exe+0x%llX, weapon table at exe+0x%llX", (unsigned long long)(target - exe), (unsigned long long)((uint8_t*)g_weaponVariants - exe));

    // [fire_variants]: only when something is listed
    if (g_nameCount[LIST_FIRE_VARIANTS] > 0)
    {
        // BG_MapWeaponAnimStateToAnimIndex: mov [rsp+8],rbx / mov [rsp+10h],rsi / push rdi / sub rsp,20h (15 bytes stolen), then
        // mov rbx,rcx / cmp r9d,1 / jne / add edx,-2 / cmp edx,78h
        uint8_t* mapAnim = FindPattern("48 89 5C 24 08 48 89 74 24 10 57 48 83 EC 20 48 8B D9 41 83 F9 01 0F 85 ?? ?? ?? ?? 83 C2 FE 83 FA 78");
        // its idle case: mov rdx,r8 / mov rcx,rbx / call BG_GetAmmoInClip / neg eax / sbb eax,eax / add eax,2
        uint8_t* idle = FindPattern("49 8B D0 48 8B CB E8 ?? ?? ?? ?? F7 D8 1B C0 83 C0 02");
        if (idle) g_ammoInClip = (AmmoInClip_t)(idle + 11 + *(int32_t*)(idle + 7));
        if (mapAnim && g_ammoInClip && (g_mapAnimOriginal = (MapAnim_t)Detour(mapAnim, 15, (void*)&MapAnimHook)) != nullptr)
            Log("hooked BG_MapWeaponAnimStateToAnimIndex at exe+0x%llX (ammo in clip exe+0x%llX)", (unsigned long long)(mapAnim - exe), (unsigned long long)((uint8_t*)g_ammoInClip - exe));
        else Log("BG_MapWeaponAnimStateToAnimIndex not hooked - [fire_variants] weapons play their first fire anim only");

        // muzzle flash from the barrel that fired: the bolted-effect call WeaponFlash makes (WeaponFlash itself is Arxan-guarded)
        // 0x7F8B60: mov [rsp+8],rbx / mov [rsp+10h],rbp / mov [rsp+18h],rsi (15 bytes stolen) / push rdi / sub rsp,50h / mov eax,-2 / mov edi,r9d / mov esi,r8d
        g_tagFlashId = FindScrConstGlobal("tag_flash");
        g_tagFlash2Id = FindScrConstGlobal("tag_flash2");
        uint8_t* boltedFx = FindPattern("48 89 5C 24 08 48 89 6C 24 10 48 89 74 24 18 57 48 83 EC 50 B8 FE FF FF FF 41 8B F9 41 8B F0 48 8B EA 8B D9");
        if (!g_tagFlashId || !g_tagFlash2Id) Log("tag_flash / tag_flash2 ids not found - [fire_variants] flash / tracer stay on tag_flash");
        else if (boltedFx && (g_playBoltedFxOriginal = (PlayBoltedFx_t)Detour(boltedFx, 15, (void*)&PlayBoltedFxHook)) != nullptr)
            Log("hooked the weapon flash effect at exe+0x%llX (tag_flash id at exe+0x%llX, tag_flash2 at exe+0x%llX)", (unsigned long long)(boltedFx - exe),
                (unsigned long long)((uint8_t*)g_tagFlashId - exe), (unsigned long long)((uint8_t*)g_tagFlash2Id - exe));
        else Log("weapon flash effect not hooked - [fire_variants] flash stays on tag_flash");
        // (BO4 cuts the previous barrel's anim at the next shot too - its per-slot fire blend time is 0 for the Scythe - so there
        // is no overlap to add; 2026-11-25 retail BO4 check)
    }

    // [alt_on_ads]: keep a hero gadget on while its alt is held. BG_PlayerGadget_OnGadgetOff: mov [rsp+8],rbx / mov [rsp+18h],rsi /
    // mov [rsp+10h],rdx (15 bytes stolen), push rdi/r14/r15, sub rsp,30h, mov r15,[rcx], movsxd rdi,r8d, mov esi,r9d
    if (g_nameCount[LIST_ALT_ON_ADS] > 0)
    {
        uint8_t* gadgetOff = FindPattern("48 89 5C 24 08 48 89 74 24 18 48 89 54 24 10 57 41 56 41 57 48 83 EC 30 4C 8B 39 49 63 F8 41 8B F1");
        if (gadgetOff && (g_gadgetOffOriginal = (GadgetOff_t)Detour(gadgetOff, 15, (void*)&GadgetOffHook)) != nullptr)
            Log("hooked BG_PlayerGadget_OnGadgetOff at exe+0x%llX", (unsigned long long)(gadgetOff - exe));
        else Log("BG_PlayerGadget_OnGadgetOff not hooked - a hero [alt_on_ads] weapon is put away the first time its alt is raised");
    }

    // Bullet_Fire: [script_weapon] only. CG_SimulateBulletFire: [script_weapon] (skip the client bullet) and [fire_variants]
    // (the tracer's tag). Each hook is found and installed on its own; a missing one is logged.
    if (g_nameCount[LIST_SCRIPT_WEAPON] > 0)
    {
        // Bullet_Fire: push rbp/rsi/rdi/r12-r15, lea rbp,[rsp-3CD0h] (20 bytes stolen), then mov eax,3DD0h / call __chkstk / sub rsp,rax
        uint8_t* bulletFire = FindPattern("40 55 56 57 41 54 41 55 41 56 41 57 48 8D AC 24 30 C3 FF FF B8 D0 3D 00 00 E8 ?? ?? ?? ?? 48 2B E0");
        if (bulletFire && (g_bulletFireOriginal = (BulletFire_t)Detour(bulletFire, 20, (void*)&BulletFireHook)) != nullptr)
            Log("hooked Bullet_Fire at exe+0x%llX", (unsigned long long)(bulletFire - exe));
        else Log("Bullet_Fire not hooked - [script_weapon] weapons still fire server bullets");
    }
    if (g_nameCount[LIST_SCRIPT_WEAPON] == 0 && g_nameCount[LIST_FIRE_VARIANTS] == 0) return true;
    // CG_SimulateBulletFire: push rbp/rbx/rsi/r12/r14/r15, lea rbp,[rsp-148h] (18 bytes stolen), sub rsp,248h, stack cookie, mov rbx,[rbp+1A0h] (the Weapon)
    uint8_t* simulate = FindPattern("40 55 53 56 41 54 41 56 41 57 48 8D AC 24 B8 FE FF FF 48 81 EC 48 02 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 85 80 00 00 00 48 8B 9D A0 01 00 00");
    if (simulate && (g_simulateBulletFireOriginal = (SimulateBulletFire_t)Detour(simulate, 18, (void*)&SimulateBulletFireHook)) != nullptr)
        Log("hooked CG_SimulateBulletFire at exe+0x%llX", (unsigned long long)(simulate - exe));
    else Log("CG_SimulateBulletFire not hooked - [script_weapon] client bullets / [fire_variants] tracer barrel unchanged");
    return true;
}

// Lua C function (lua_State* -> number of results). The map's Lua calls it once after loadlib.
extern "C" __declspec(dllexport) int init(void* /*lua_State*/)
{
    static bool done = false;
    if (done) return 0;
    done = true;
    Log("t8_melee loaded (BlackOps3.exe base %p)", (void*)GetModuleHandleA(nullptr));
    LoadWeaponList();
    InstallHook();
    return 0;
}
