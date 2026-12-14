using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ Sun settings (BO4 "lighting" asset, pool 146)
    // BO4 keeps a map's sun settings in its own asset (ASSET_TYPE_LIGHTING, named like the map: maps/zm/zm_escape.d3dbsp).
    // BO3 bakes the same thing from its SSI into the world (GfxConfig_Sun.settings[4] = GfxGlobalLightSettings, BO3 debug
    // ELF). Layout, from zm_escape and core_frontend:
    //   header +0x10 int sun volume count, +0x18 GfxSunVolume array (0x14C0 each); +0x20 / +0x28 a second array (6 entries)
    //   volume +0x50: settings[4], 0x394 each (one per lighting state) - BO3's GfxGlobalLightSettings order at the start:
    //     +0x00 pitch, +0x04 yaw, +0x08 colour (linear RGB), +0x14 intensity, +0x18 spec scale, +0x1C penumbra_inches,
    //     +0x20 skyboxmodel char[64], +0x60 flags (bytes), +0x64..+0x70 exposure block (see below), +0x74 int,
    //     +0x78 sun cookie intensity, +0x7C sun cookie light def char[64], +0xBC cookie scale, +0xC0 angle,
    //     +0xC4 rotation, +0xC8 offset x/y, +0xD0 scroll x/y, +0xD8 cookie index, +0xDC volumetric cookie intensity
    //   (BO4's cookie fields sit 4 bytes later than BO3's: BO4 adds the int at +0x74.)
    // Exposure: BO3's SSI has a fixed EV (ev / evcmp / evmin / evmax, e.g. default_day 15 / 0 / 1 / 16). BO4 meters
    // exposure from the scene at run time; its +0x64..+0x70 block holds what look like compensation limits (zm_escape
    // 1, 0, -0.5, 0; the frontend 1, 0, 6, 6), so there is no BO4 EV to copy - they're written as comments only.
    public sealed partial class Bo4AssetExporter
    {
        const int LightingSize = 0x30, SunVolumeSize = 0x14C0, SunSettingsOffset = 0x50, SunSettingsSize = 0x394, SunStates = 4;

        string DescribeLighting(Block h)
        {
            int volumes = h.Int(0x10);
            long p = h.Ptr(0x18);
            if (volumes <= 0 || volumes > 64 || p == 0) return "no sun settings";
            var s = Read(p + SunSettingsOffset, SunSettingsSize);
            return string.Format("{0} sun volume{1}, sun pitch {2} yaw {3}, sky {4}", volumes, volumes == 1 ? "" : "s",
                F(s.Float(0x00)), F(s.Float(0x04)), InlineString(s, 0x20, 64));
        }

        static string InlineString(Block b, int offset, int max)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < max; i++)
            {
                byte c = b.Byte(offset + i);
                if (c == 0) break;
                sb.Append(c >= 32 && c < 127 ? (char)c : '?');
            }
            return sb.ToString();
        }

        // "maps/zm/zm_escape.d3dbsp" -> "zm_escape"
        public static string LightingMapName(string name)
        {
            string n = (name ?? "").Replace('\\', '/');
            int slash = n.LastIndexOf('/');
            if (slash >= 0) n = n.Substring(slash + 1);
            int dot = n.IndexOf('.');
            return dot > 0 ? n.Substring(0, dot) : n;
        }

        /// <summary>
        /// BO3 SSI GDT entries (ssi.gdf) for each distinct lighting state of each sun volume: "&lt;map&gt;_t8" for the
        /// map's main sun (volume 0, state 1), "&lt;map&gt;_t8_v&lt;volume&gt;_s&lt;state&gt;" for the others.
        /// </summary>
        string ExportLighting(long header, string assetName)
        {
            var h = Read(header, LightingSize);
            string map = LightingMapName(assetName);
            if (map.StartsWith("hash_") || map.Length == 0) map = "map_" + h.Hash(0).ToString("x");
            int volumes = Math.Min(h.Int(0x10), 16);
            long arr = h.Ptr(0x18);

            var sb = new StringBuilder();
            sb.AppendLine("// BO4 sun settings (lighting asset) for " + assetName + " -> BO3 SSI entries. Set the map's worldspawn \"ssi\" key");
            sb.AppendLine("// to the main one. Mapped exactly: pitch, yaw, colour (linear -> sRGB), penumbra, skybox, sun cookie. BO4 values");
            sb.AppendLine("// with no confirmed BO3 key are listed per entry as comments (intensity vs BO3 'stops', spec scale, exposure:");
            sb.AppendLine("// BO4 meters exposure at run time, so its fields are compensation limits, not BO3's fixed EV).");
            var entries = new StringBuilder();
            var seen = new List<string>();
            for (int v = 0; v < volumes && arr != 0; v++)
            {
                for (int k = 0; k < SunStates; k++)
                {
                    var s = Read(arr + (long)v * SunVolumeSize + SunSettingsOffset + k * SunSettingsSize, SunSettingsSize);
                    string sky = InlineString(s, 0x20, 64);
                    if (sky.Length == 0 && s.Float(0x00) == 0 && s.Float(0x04) == 0 && s.Float(0x14) == 0) continue; // unused state
                    string key = Convert.ToBase64String(s.Bytes(0, 0xE0));
                    if (seen.Contains(key)) continue; // same as an earlier state
                    seen.Add(key);

                    string name = v == 0 && k == 0 ? map + "_t8" : map + "_t8_v" + v + "_s" + (k + 1);
                    float r = s.Float(0x08), g = s.Float(0x0C), b = s.Float(0x10), mx = Math.Max(r, Math.Max(g, b));
                    if (mx > 1) { r /= mx; g /= mx; b /= mx; } // colour only - intensity is separate
                    string cookie = InlineString(s, 0x7C, 64);
                    var fields = new List<KeyValuePair<string, string>>
                    {
                        new KeyValuePair<string, string>("colorSRGB", Color(r, g, b, 1)),
                        new KeyValuePair<string, string>("penumbra_inches", F(s.Float(0x1C))),
                        new KeyValuePair<string, string>("pitch", F(s.Float(0x00))),
                        new KeyValuePair<string, string>("skyboxmodel", sky),
                        new KeyValuePair<string, string>("sunCookieAngle", F(s.Float(0xC0))),
                        new KeyValuePair<string, string>("sunCookieIntensity", F(s.Float(0x78))),
                        new KeyValuePair<string, string>("sunCookieLightDefName", cookie),
                        new KeyValuePair<string, string>("sunCookieOffsetX", F(s.Float(0xC8))),
                        new KeyValuePair<string, string>("sunCookieOffsetY", F(s.Float(0xCC))),
                        new KeyValuePair<string, string>("sunCookieRotation", F(s.Float(0xC4))),
                        new KeyValuePair<string, string>("sunCookieScale", F(s.Float(0xBC))),
                        new KeyValuePair<string, string>("sunCookieScrollX", F(s.Float(0xD0))),
                        new KeyValuePair<string, string>("sunCookieScrollY", F(s.Float(0xD4))),
                        new KeyValuePair<string, string>("type", "ssi"),
                        new KeyValuePair<string, string>("yaw", F(s.Float(0x04))),
                    };
                    entries.AppendFormat("// {0}: sun volume {1}, lighting state {2}\n", name, v, k + 1);
                    entries.AppendFormat("//   BO4 intensity {0} (BO3 'stops' not mapped), spec scale {1}, flags {2:x2} {3:x2}, exposure block [{4} {5} {6} {7}] (BO3 ev/evcmp/evmin/evmax not mapped), cookie index {8}, volumetric cookie {9}\n",
                        F(s.Float(0x14)), F(s.Float(0x18)), s.Byte(0x60), s.Byte(0x61), F(s.Float(0x64)), F(s.Float(0x68)), F(s.Float(0x6C)), F(s.Float(0x70)), s.Int(0xD8), F(s.Float(0xDC)));
                    GdtEntry(entries, name, "ssi", fields);
                }
            }
            sb.Append(entries.ToString().Length > 0 ? CommentsFirst(entries.ToString()) : "");
            return sb.ToString();
        }

        // GDT text with per-entry comments kept above the braces (comments inside a GDT block confuse the tools)
        string CommentsFirst(string entries)
        {
            var comments = new StringBuilder(); var body = new StringBuilder();
            foreach (var line in entries.Split('\n'))
            {
                if (line.StartsWith("//")) comments.AppendLine(line);
                else if (line.Length > 0) body.Append(line).Append('\n');
            }
            return comments.ToString() + GdtOpen() + body + GdtClose();
        }

        JObj RawLighting(long header)
        {
            var h = Read(header, LightingSize);
            var o = new JObj();
            int volumes = Math.Min(h.Int(0x10), 16);
            o.Add("sunVolumeCount", volumes);
            o.Add("secondArrayCount", h.Int(0x20));
            long arr = h.Ptr(0x18);
            var list = new List<object>();
            for (int v = 0; v < volumes && arr != 0; v++)
                for (int k = 0; k < SunStates; k++)
                {
                    var s = Read(arr + (long)v * SunVolumeSize + SunSettingsOffset + k * SunSettingsSize, SunSettingsSize);
                    var e = new JObj();
                    e.Add("volume", v); e.Add("state", k + 1);
                    e.Add("pitch", s.Float(0x00)); e.Add("yaw", s.Float(0x04));
                    e.Add("color", new[] { s.Float(0x08), s.Float(0x0C), s.Float(0x10) });
                    e.Add("intensity", s.Float(0x14)); e.Add("specScale", s.Float(0x18)); e.Add("penumbra_inches", s.Float(0x1C));
                    e.Add("skyboxmodel", InlineString(s, 0x20, 64));
                    e.Add("flags", new[] { (int)s.Byte(0x60), (int)s.Byte(0x61), (int)s.Byte(0x62), (int)s.Byte(0x63) });
                    e.Add("exposureBlock", new[] { s.Float(0x64), s.Float(0x68), s.Float(0x6C), s.Float(0x70) });
                    e.Add("int74", s.Int(0x74));
                    e.Add("sunCookieIntensity", s.Float(0x78)); e.Add("sunCookieLightDefName", InlineString(s, 0x7C, 64));
                    e.Add("sunCookieScale", s.Float(0xBC)); e.Add("sunCookieAngle", s.Float(0xC0)); e.Add("sunCookieRotation", s.Float(0xC4));
                    e.Add("sunCookieOffset", new[] { s.Float(0xC8), s.Float(0xCC) }); e.Add("sunCookieScroll", new[] { s.Float(0xD0), s.Float(0xD4) });
                    e.Add("sunCookieIndex", s.Int(0xD8)); e.Add("sunVolumetricCookieIntensity", s.Float(0xDC));
                    var rest = new float[(SunSettingsSize - 0xE0) / 4];
                    for (int i = 0; i < rest.Length; i++) rest[i] = s.Float(0xE0 + i * 4);
                    e.Add("unmappedFloatsFrom0xE0", rest);
                    list.Add(e);
                }
            o.Add("settings", list);
            return o;
        }
    }
}
