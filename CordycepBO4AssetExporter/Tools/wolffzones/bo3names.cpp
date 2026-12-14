// bo3names <bo3 dir> <profiles dir> <out file> <ff path> [<ff path> ...]
//
// Lists every zone-level asset in Black Ops III fast files: one line per asset, "<type>\t<name>\t<fast file>", appended to
// <out file>. The exporter ships the result as dictionaries\bo3_asset_names.txt: BO4 assets whose names BO3 already uses
// (in its fast files, mod tools or not) are written as <name>_t8. Reads the fast files on disk (with their .fd patches);
// the game isn't run.
//
// Prints: "ff <name> ok|failed <details>" per fast file, flushed as it goes.
//
// A separate program because Wolff is GPL-3.0: see README.md next to this file.
#include <wolff/FastFile.h>
#include <wolff/ResumeIndex.h>
#include <wolff/ZoneLinks.h>
#include <wolff/ZoneTables.h>

#include <chrono>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>

namespace fs = std::filesystem;

int main(int argc, char** argv)
{
    if (argc < 5) { std::fprintf(stderr, "usage: bo3names <bo3 dir> <profiles dir> <out file> <ff path> ...\n"); return 2; }
    const std::string Game = argv[1], Profiles = argv[2];
    const fs::path OutPath = argv[3];

    wolff::RegisterBuiltins();
    wolff::OodleDllLoader Oodle({ fs::path(Game) });
    wolff::Context Ctx{ nullptr, &Oodle };
    Ctx.Install = Game;
    Ctx.KeySearch.Network = false;
    wolff::SetDefaultContext(Ctx);
    wolff::ZoneTables::SetProfileRoots({ fs::path(Profiles) });

    std::string Error;
    const auto* Loaded = wolff::ZoneTables::ZoneProfile("t7", Error);
    if (!Loaded) { std::printf("error profile: %s\n", Error.c_str()); return 1; }

    std::ofstream Out(OutPath, std::ios::app | std::ios::binary);
    int Failed = 0;
    for (int I = 4; I < argc; I++)
    {
        const fs::path Ff = argv[I];
        const std::string Name = Ff.stem().string();
        const auto T0 = std::chrono::steady_clock::now();
        std::string Detail;
        bool Ok = false;
        try
        {
            wolff::ZoneBytes Zone;
            if (!wolff::FastFile::DecompressLatest(Ff.string(), Zone, Error, Ctx)) Detail = "decompress: " + Error;
            else
                wolff::ZoneTables::WalkOnLargeStack([&]
                {
                    wolff::ZoneTables::ProfileWalk W;
                    const wolff::ByteView View(Zone.data(), Zone.size());
                    std::string E;
                    if (!wolff::ZoneTables::WalkWithProfile(*Loaded, View, W, E)) { Detail = "walk: " + E; return; }
                    // a walk that stopped part way still names the assets it reached
                    const auto Named = wolff::ResumeIndex::NamedByFirstString(W.R, View);
                    for (const auto& A : Named)
                        if (!A.Name.empty()) Out << A.Type << '\t' << A.Name << '\t' << Name << '\n';
                    // assets defined inline inside another (a material's images, a model's materials...): not in the zone's
                    // asset list, named the same way - the first string their walk reads
                    size_t Inline = 0;
                    for (const auto& I : W.R.Instances)
                    {
                        if (I.Parent == -1) continue;
                        for (uint32_t R = I.FirstRead; R < I.EndRead && R < W.R.Reads.size(); R++)
                        {
                            if (W.R.Reads[R] >= 0) continue;
                            if (R >= W.R.ReadPos.size()) break;
                            const int64_t P = W.R.ReadPos[R];
                            if (P < 0 || (size_t)P >= Zone.size()) break;
                            const char* S = reinterpret_cast<const char*>(Zone.data()) + P;
                            size_t L = 0, Max = Zone.size() - (size_t)P;
                            while (L < Max && L < 512 && S[L] != 0) L++;
                            if (L > 0 && L < 512) { Out << W.R.OwnerNames[I.Owner] << '\t' << std::string(S, L) << '\t' << Name << '\n'; Inline++; }
                            break;
                        }
                    }
                    Out.flush();
                    Detail = std::to_string(Named.size()) + " assets, " + std::to_string(Inline) + " inline" + (W.Complete ? "" : ", walk stopped: " + W.R.Why);
                    Ok = W.Complete;
                });
        }
        catch (const std::exception& E) { Detail = E.what(); }
        if (!Ok) Failed++;
        std::printf("ff %s %s %s (%.1fs)\n", Name.c_str(), Ok ? "ok" : "failed", Detail.c_str(), std::chrono::duration<double>(std::chrono::steady_clock::now() - T0).count());
        std::fflush(stdout);
    }
    return Failed == 0 ? 0 : 1;
}
