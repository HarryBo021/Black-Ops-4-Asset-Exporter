// wolffzones <bo4 dir> <profiles dir> <out dir> <name>=<hex base> [<name>=<hex base> ...]
//
// Turns Black Ops 4 fast files into zone images the Black Ops 4 Asset Exporter reads directly, without running Cordycep or
// the game. Each fast file comes out of the game's CASC storage (with its .fd patch), is decompressed and walked with Wolff's
// BO4 tables, and every pointer Wolff resolves is set to <base> + where its data is in the zone.
//
//   <name>.zone    the zone, pointers patched
//   <name>.assets  one line per asset instance: type id, zone pos, walk end, 1 if inlined inside another asset
//   <name>.links   binary (i64 field pos, i64 target pos) for the pointers whose target is an asset: the exporter points them
//                  at the copy that wins over all the loaded zones, the way a loader's asset pools would
//
// A name the game doesn't have is reported, not an error (not every fast file has an en_ / 1080_ / 4k_ version).
// Prints: "zone <name> ok|missing|failed <details>" per fast file, flushed as it goes.
//
// A separate program because Wolff is GPL-3.0: see README.md next to this file.
#include <wolff/CascFileSystem.h>
#include <wolff/FastFile.h>
#include <wolff/ZoneLinks.h>
#include <wolff/ZoneTables.h>

#include <algorithm>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <map>
#include <string>
#include <unordered_map>
#include <unordered_set>
#include <vector>

namespace fs = std::filesystem;

static bool Extract(wolff::CascFileSystem& Casc, const std::string& Name, const fs::path& To)
{
    HANDLE H = Casc.OpenFile(Name, "r");
    if (!H || H == INVALID_HANDLE_VALUE) return false;
    const size_t Size = Casc.Size(H);
    std::vector<uint8_t> Bytes(Size);
    size_t Done = 0;
    while (Done < Size)
    {
        const size_t N = Casc.Read(H, Bytes.data() + Done, 0, Size - Done);
        if (N == 0) break;
        Done += N;
    }
    Casc.CloseHandle(H);
    if (Done != Size) return false;
    std::ofstream F(To, std::ios::binary | std::ios::trunc);
    F.write(reinterpret_cast<const char*>(Bytes.data()), (std::streamsize)Bytes.size());
    return (bool)F;
}

// One fast file -> its three files (written under .tmp names, renamed at the end, so a stopped run leaves nothing half done)
static bool Convert(const wolff::ZoneTables::LoadedProfile& Loaded, const std::unordered_map<std::string, int>& TypeIds,
                    const fs::path& Ff, const fs::path& Out, const std::string& Name, uint64_t Base, const wolff::Context& Ctx, std::string& Detail)
{
    wolff::ZoneBytes Zone;
    std::string Error;
    if (!wolff::FastFile::DecompressLatest(Ff.string(), Zone, Error, Ctx)) { Detail = "decompress: " + Error; return false; }

    const fs::path ZonePath = Out / (Name + ".zone"), AssetsPath = Out / (Name + ".assets"), LinksPath = Out / (Name + ".links");
    bool Ok = false;
    size_t Unresolved = 0, Links = 0, Assets = 0;
    wolff::ZoneTables::WalkOnLargeStack([&]
    {
        std::vector<std::pair<int64_t, int64_t>> Resolved;
        std::vector<int64_t> Images;
        {
            wolff::ZoneTables::ProfileWalk W;
            const wolff::ByteView View(Zone.data(), Zone.size());
            if (!wolff::ZoneTables::WalkWithProfile(Loaded, View, W, Error)) { Detail = "walk: " + Error; return; }
            if (!W.Complete) { Detail = "walk stopped: " + W.R.Why; return; }
            auto Res = wolff::ZoneTables::ResolveLinks(W.R, Loaded.Profile.Rules, true, View);
            const auto U = Res.Counters.find("refs_unresolved");
            if (U != Res.Counters.end()) Unresolved = U->second;
            Resolved = std::move(Res.Links);

            std::unordered_set<int64_t> AssetPos;
            std::ofstream A(fs::path(AssetsPath).concat(".tmp"), std::ios::trunc);
            for (const auto& I : W.R.Instances)
            {
                const auto Type = TypeIds.find(W.R.OwnerNames[I.Owner]);
                if (Type == TypeIds.end()) continue;
                A << Type->second << '\t' << I.Pos << '\t' << I.End << '\t' << (I.Parent == -1 ? 0 : 1) << '\n';
                AssetPos.insert(I.Pos);
                if (Type->second == 9) Images.push_back(I.Pos);
                Assets++;
            }
            std::ofstream L(fs::path(LinksPath).concat(".tmp"), std::ios::binary | std::ios::trunc);
            for (const auto& P : Resolved)
                if (P.first >= 0 && P.second >= 0 && AssetPos.count(P.second))
                {
                    L.write(reinterpret_cast<const char*>(&P.first), 8);
                    L.write(reinterpret_cast<const char*>(&P.second), 8);
                    Links++;
                }
        } // the walk's own memory is gone before the zone is written

        for (const auto& P : Resolved)
        {
            if (P.first < 0 || P.second < 0 || (size_t)P.first + 8 > Zone.size()) continue;
            const uint64_t V = Base + (uint64_t)P.second;
            std::memcpy(const_cast<uint8_t*>(reinterpret_cast<const uint8_t*>(Zone.data())) + P.first, &V, 8);
        }
        // An image with a stream header (+0 = -1 in the file) and pixels in the fast file (+0x7c = 0): Wolff's table reads those
        // pixels through +0, where the game's reader fills the image's pixel pointer, +0x18
        uint8_t* Bytes = const_cast<uint8_t*>(reinterpret_cast<const uint8_t*>(Zone.data()));
        for (const int64_t Pos : Images)
        {
            if ((size_t)Pos + 0x88 > Zone.size() || Bytes[Pos + 0x7c] != 0) continue;
            uint64_t Pixels, First;
            std::memcpy(&Pixels, Bytes + Pos + 0x18, 8);
            std::memcpy(&First, Bytes + Pos, 8);
            if (Pixels == ~0ull && First >= Base && First < Base + Zone.size()) std::memcpy(Bytes + Pos + 0x18, &First, 8);
        }
        std::ofstream Z(fs::path(ZonePath).concat(".tmp"), std::ios::binary | std::ios::trunc);
        Z.write(reinterpret_cast<const char*>(Zone.data()), (std::streamsize)Zone.size());
        if (!Z) { Detail = "couldn't write the zone (disk full?)"; return; }
        Ok = true;
    });
    if (!Ok) return false;

    std::error_code Ec;
    for (const fs::path& P : { AssetsPath, LinksPath, ZonePath })
    {
        fs::remove(P, Ec);
        fs::rename(fs::path(P).concat(".tmp"), P, Ec);
        if (Ec) { Detail = "rename: " + Ec.message(); return false; }
    }
    Detail = std::to_string(Zone.size()) + " bytes, " + std::to_string(Assets) + " assets, " + std::to_string(Links) + " asset links, " + std::to_string(Unresolved) + " unresolved";
    return true;
}

int main(int argc, char** argv)
{
    if (argc < 5) { std::fprintf(stderr, "usage: wolffzones <bo4 dir> <profiles dir> <out dir> <name>=<hex base> ...\n"); return 2; }
    const std::string Game = argv[1], Profiles = argv[2];
    const fs::path Out = argv[3];
    fs::create_directories(Out);

    wolff::RegisterBuiltins();
    wolff::OodleDllLoader Oodle({ fs::path(Game) });
    wolff::Context Ctx{ nullptr, &Oodle };
    Ctx.Install = Game;
    Ctx.KeySearch.Network = false;
    wolff::SetDefaultContext(Ctx);
    wolff::ZoneTables::SetProfileRoots({ fs::path(Profiles) });

    std::string Error;
    const auto* Loaded = wolff::ZoneTables::ZoneProfile("bo4", Error);
    if (!Loaded) { std::printf("error profile: %s\n", Error.c_str()); return 1; }
    std::unordered_map<std::string, int> TypeIds;
    for (size_t I = 0; I < Loaded->Profile.TypeNames.size(); I++)
        if (!Loaded->Profile.TypeNames[I].empty()) TypeIds[Loaded->Profile.TypeNames[I]] = (int)I;

    wolff::CascFileSystem Casc(Game);
    std::unordered_map<std::string, std::string> Files;
    for (const char* Mask : { "*.ff", "*.fd" })
        Casc.EnumerateFiles(Mask, [&](const std::string& F, size_t) { const fs::path P(F); Files.emplace(P.filename().string(), F); });
    std::printf("casc %zu files\n", Files.size());
    std::fflush(stdout);

    int Failed = 0;
    for (int I = 4; I < argc; I++)
    {
        const std::string Arg = argv[I];
        const size_t Eq = Arg.find('=');
        if (Eq == std::string::npos) { std::printf("zone %s failed bad argument\n", Arg.c_str()); Failed++; continue; }
        const std::string Name = Arg.substr(0, Eq);
        const uint64_t Base = std::stoull(Arg.substr(Eq + 1), nullptr, 16);
        const auto Found = Files.find(Name + ".ff");
        if (Found == Files.end()) { std::printf("zone %s missing\n", Name.c_str()); std::fflush(stdout); continue; }

        const auto T0 = std::chrono::steady_clock::now();
        const fs::path Ff = Out / (Name + ".ff"), Fd = Out / (Name + ".fd");
        std::string Detail;
        bool Ok = Extract(Casc, Found->second, Ff);
        if (!Ok) Detail = "couldn't read it from the game's storage";
        else
        {
            const auto Patch = Files.find(Name + ".fd");
            if (Patch != Files.end()) Extract(Casc, Patch->second, Fd);
            try { Ok = Convert(*Loaded, TypeIds, Ff, Out, Name, Base, Ctx, Detail); }
            catch (const std::exception& E) { Ok = false; Detail = E.what(); }
        }
        std::error_code Ignore;
        fs::remove(Ff, Ignore);
        fs::remove(Fd, Ignore);
        if (!Ok) Failed++;
        std::printf("zone %s %s %s (%.1fs)\n", Name.c_str(), Ok ? "ok" : "failed", Detail.c_str(), std::chrono::duration<double>(std::chrono::steady_clock::now() - T0).count());
        std::fflush(stdout);
    }
    return Failed == 0 ? 0 : 1;
}
