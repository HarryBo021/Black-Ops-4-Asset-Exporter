using System;
using System.Collections.Generic;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ Fog (from the BO4 "lighting" asset, pool 146)
    // BO4 has no fog asset: the map's fog banks are baked into its lighting data, like the sun settings (SSI). The debug ELF's
    // GfxConfig_FogBank / GfxConfig_LitFogBank fields are BO3's fog.gdf keys (research\bo4_fogbank_structs.txt), so they
    // map one to one. Found in retail (zm_escape, 2026-10-13):
    //   lighting +0x158 int lit fog volume count, +0x160 GfxConfig_LitFogVolume array (0x168 each, = the debug size),
    //   +0x168 / +0x170 its plane count / planes.
    //   volume +0x00 planeStart, +0x04 planeCount, +0x08 mins, +0x14 maxs, ... +0x38 bank[4] (one per lighting state,
    //   GfxConfig_LitFogBank 0x4C): extcolor float3, suncoloroverride float4, basedist, halfdist, baseheight, halfheight,
    //   probebakelitfogdensityscaler, distribution, albedo, densityscaler, probecontributionscaler, sunintensityscale,
    //   maxlitsunfogdistance, maxlitomnispotfogdistance.
    // World fog volumes (GfxConfig_FogBank: fogcolor, opacity, distances, sun fog, atmosphere haze...) weren't found in
    // zm_escape's lighting or gfx_map data - none of its lists hold fog-bank-shaped data, so it may simply have none. Only lit
    // fog is exported until a map that has world fog shows where retail keeps them.
    public sealed partial class Bo4AssetExporter
    {
        const int FogHeaderSize = 0x178, LitFogVolumeSize = 0x168, LitFogBanksOffset = 0x38, LitFogBankSize = 0x4C, FogStates = 4;

        /// <summary>How many lit fog volumes the lighting asset has (0 = no fog asset in the list).</summary>
        public int LitFogVolumeCount(long lightingHeader)
        {
            var h = Read(lightingHeader, FogHeaderSize);
            int n = h.Int(0x158);
            return n > 0 && n <= 256 && h.Ptr(0x160) != 0 ? n : 0;
        }

        string DescribeFog(Block h)
        {
            int n = h.Int(0x158);
            if (n <= 0 || n > 256 || h.Ptr(0x160) == 0) return "no fog";
            int on = 0;
            for (int v = 0; v < n; v++)
                for (int k = 0; k < FogStates; k++)
                    if (Read(h.Ptr(0x160) + (long)v * LitFogVolumeSize + LitFogBanksOffset + k * LitFogBankSize, LitFogBankSize).Float(0x20) > 0) { on++; break; }
            return string.Format("{0} lit fog volume{1}{2}", n, n == 1 ? "" : "s", on == 0 ? " (all at defaults - halfdist 0, so off)" : ", " + on + " with fog");
        }

        // linear float3 -> GDT colour (sRGB), the way APE writes them
        static string FogColor(Block b, int o, float alpha)
        {
            return Color(b.Float(o), b.Float(o + 4), b.Float(o + 8), alpha);
        }

        /// <summary>
        /// BO3 fog.gdf entries, one per distinct lighting-state bank of each lit fog volume: "&lt;map&gt;_t8_fog" for the
        /// first, "&lt;map&gt;_t8_fog_v&lt;volume&gt;_s&lt;state&gt;" for the rest. World fog keys stay at BO3's defaults (off).
        /// </summary>
        string ExportFog(long header, string assetName)
        {
            var h = Read(header, FogHeaderSize);
            string map = LightingMapName(assetName);
            if (map.StartsWith("hash_") || map.Length == 0) map = "map_" + h.Hash(0).ToString("x");
            int volumes = Math.Min(h.Int(0x158), 256);
            long arr = h.Ptr(0x160);

            var entries = new StringBuilder();
            var seen = new List<string>();
            for (int v = 0; v < volumes && arr != 0; v++)
            {
                var vol = Read(arr + (long)v * LitFogVolumeSize, LitFogVolumeSize);
                for (int k = 0; k < FogStates; k++)
                {
                    int o = LitFogBanksOffset + k * LitFogBankSize;
                    string key = Convert.ToBase64String(vol.Bytes(o, LitFogBankSize));
                    if (seen.Contains(key)) continue; // same as an earlier state / volume
                    seen.Add(key);
                    string name = seen.Count == 1 ? map + "_t8_fog" : map + "_t8_fog_v" + v + "_s" + (k + 1);
                    bool on = vol.Float(o + 0x20) > 0; // a lit fog bank with no half distance does nothing
                    var f = new List<KeyValuePair<string, string>>();
                    Action<string, string> kv = (a, b) => f.Add(new KeyValuePair<string, string>(a, b));
                    kv("albedo", F(vol.Float(o + 0x34)));
                    kv("basedist", F(vol.Float(o + 0x1C)));
                    kv("baseheight", F(vol.Float(o + 0x24)));
                    kv("densityscaler", F(vol.Float(o + 0x38)));
                    kv("distribution", F(vol.Float(o + 0x30)));
                    kv("extcolor", FogColor(vol, o, 1));
                    kv("halfdist", F(vol.Float(o + 0x20)));
                    kv("halfheight", F(vol.Float(o + 0x28)));
                    kv("litfog", on ? "1" : "0");
                    kv("maxlitomnispotfogdistance", F(vol.Float(o + 0x48)));
                    kv("maxlitsunfogdistance", F(vol.Float(o + 0x44)));
                    kv("probebakelitfogdensityscaler", F(vol.Float(o + 0x2C)));
                    kv("probecontributionscaler", F(vol.Float(o + 0x3C)));
                    kv("suncoloroverride", FogColor(vol, o + 0x0C, vol.Float(o + 0x18)));
                    kv("suncoloroverridenenabled", vol.Float(o + 0x18) > 0 ? "1" : "0"); // (sic - BO3's key name)
                    kv("sunintensityscale", F(vol.Float(o + 0x40)));
                    kv("type", "fog");
                    kv("worldfog", "0");
                    kv("sunfog", "0");
                    kv("atmospherefog", "0");
                    f.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
                    entries.AppendFormat("// {0}: lit fog volume {1} (box {2} {3} {4} - {5} {6} {7}), lighting state {8}{9}\n", name, v,
                        F(vol.Float(0x08)), F(vol.Float(0x0C)), F(vol.Float(0x10)), F(vol.Float(0x14)), F(vol.Float(0x18)), F(vol.Float(0x1C)), k + 1,
                        on ? "" : " - at BO4's defaults (halfdist 0), so litfog is off");
                    GdtEntry(entries, name, "fog", f);
                }
            }
            var sb = new StringBuilder();
            sb.AppendLine("// BO4 fog (lighting asset) for " + assetName + " -> BO3 fog.gdf entries. BO4's lit fog banks map one to one");
            sb.AppendLine("// (same field names in BO4's debug build). World fog volumes weren't found in this map's data, so the world /");
            sb.AppendLine("// sun / atmosphere fog switches are left off.");
            if (entries.Length > 0) sb.Append(CommentsFirst(entries.ToString()));
            return sb.ToString();
        }

        JObj RawFog(long header)
        {
            var h = Read(header, FogHeaderSize);
            var o = new JObj();
            int volumes = Math.Min(h.Int(0x158), 256);
            long arr = h.Ptr(0x160);
            o.Add("litFogVolumeCount", volumes);
            o.Add("litFogPlaneCount", h.Int(0x168));
            var list = new List<object>();
            for (int v = 0; v < volumes && arr != 0; v++)
            {
                var vol = Read(arr + (long)v * LitFogVolumeSize, LitFogVolumeSize);
                var e = new JObj();
                e.Add("planeStart", vol.Int(0x00)); e.Add("planeCount", vol.Int(0x04));
                e.Add("mins", new[] { vol.Float(0x08), vol.Float(0x0C), vol.Float(0x10) });
                e.Add("maxs", new[] { vol.Float(0x14), vol.Float(0x18), vol.Float(0x1C) });
                var head = new float[(LitFogBanksOffset - 0x20) / 4];
                for (int i = 0; i < head.Length; i++) head[i] = vol.Float(0x20 + i * 4);
                e.Add("unmappedFloatsFrom0x20", head);
                var banks = new List<object>();
                for (int k = 0; k < FogStates; k++)
                {
                    int b = LitFogBanksOffset + k * LitFogBankSize;
                    var j = new JObj();
                    j.Add("extcolor", new[] { vol.Float(b), vol.Float(b + 4), vol.Float(b + 8) });
                    j.Add("suncoloroverride", new[] { vol.Float(b + 0xC), vol.Float(b + 0x10), vol.Float(b + 0x14), vol.Float(b + 0x18) });
                    j.Add("basedist", vol.Float(b + 0x1C)); j.Add("halfdist", vol.Float(b + 0x20));
                    j.Add("baseheight", vol.Float(b + 0x24)); j.Add("halfheight", vol.Float(b + 0x28));
                    j.Add("probebakelitfogdensityscaler", vol.Float(b + 0x2C)); j.Add("distribution", vol.Float(b + 0x30));
                    j.Add("albedo", vol.Float(b + 0x34)); j.Add("densityScaler", vol.Float(b + 0x38));
                    j.Add("probeContributionScaler", vol.Float(b + 0x3C)); j.Add("sunintensityscale", vol.Float(b + 0x40));
                    j.Add("maxlitsunfogdistance", vol.Float(b + 0x44)); j.Add("maxlitomnispotfogdistance", vol.Float(b + 0x48));
                    banks.Add(j);
                }
                e.Add("banks", banks);
                list.Add(e);
            }
            o.Add("litFogVolumes", list);
            return o;
        }
    }
}
