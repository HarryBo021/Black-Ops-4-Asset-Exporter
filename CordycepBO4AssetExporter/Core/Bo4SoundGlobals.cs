using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ---- share/raw files that come from inside other assets: rumble graphs (share/raw/rumble/*.rmb), bitfields
    // (share/raw/bitfields/*.json), the sound driver globals (share/raw/sound/globals/*.csv + sound/contexts/*.ctx) and what a
    // sound bank holds besides its aliases (sound/ducks/*.duk, sound/reverb + sound/ambients/<bank>.csv). Listed and written
    // like the game data files (Bo4GameData.cs): at their own path, never over a different file already there.
    //
    // Layouts (retail; the debug ELF's structs have a 4-byte id where retail has a 16-byte XHash, so retail = debug + 0xC after it).
    // Placed by lining BO4's entries up against BO3's stock ones of the same name (curve default / rcurve0..2, futz bfutz /
    // default / dlc_res_*, master bass_boost / default / headphones..., reverb sndHealth_* / test, ducks cmn_* / cod_*):
    //  snddriverglobals (pool 32, 0x80): 7 x {u32 count, ptr}: volume groups 0xB0, curves 0x90, pans 0x70, duck groups 0x50,
    //   contexts 0x560, masters 0x158, futzes 0xB8. Each starts char[64] name, XHash id.
    //  volume group: +0x40 parent name char[64], +0x90 parent index, +0x94 category (SndMenuCategory), +0x98 / 0x9C / 0xA0 / 0xA4
    //   attenuation sp / mp / cz / zm (linear: BO3's 0-100 = 100 + 20 log10, Snd100), +0xA8 a fifth one BO3 has no column for
    //  curve: +0x50 8 x (x, y) - y linear (rcurve0 0.04467 = BO3's 73)
    //  pan: +0x50 front back surround center lfe left right (linear)
    //  context: +0x50 defaultAlwaysPlay, +0x51 16 x char[64] values, +0x558 value count, +0x55C entity, ambient, global
    //  master: +0x50.. the debug SndMaster's fields (+0xC): low / peak1 / peak2 / hi band (enable int, gain, freq, q), eq gain,
    //   dynamics 1 = BO3's Comp*, dynamics 2 = BO3's Limit*, bus gains + enables (Pfutz 0.93382 and Vcs 1.07051 = BO3's exactly)
    //  futz: +0x50 bpfF bpfQ lsG lsF lsQ distortion preG postG th tg clipPre clipPost blend, +0x88 / 0x98 / 0xA8 start / stop /
    //   loop alias (XHash). No enable flag in BO4.
    //  sound bank (0x130): +0x48 / 0x50 reverbs (0xC0), +0x58 / 0x60 ducks (0xC0), +0x68 / 0x70 ambients (0x238)
    //  reverb: +0x50 master return, +0x54 early (pre delay, input lpf, feedback, smear, base delay, return), +0x6C near and +0x94
    //   far (input lpf, feedback, return, low damp, high damp, decay, smear, pre delay); +0x8C / 0x90 BO4-only
    //  duck: +0x50 fade in, fade out, start delay, distance, length, +0x68 / 0x78 fade in / out curve (XHash), +0x88 attenuation,
    //   +0x90 lpf (64 floats each, one per global duck group, x 100 = BO3's), +0x98 a third array BO3 has no key for,
    //   +0xA0 update while paused, track amplitude, disable in splitscreen (bytes), +0xA4 / 0xA8 duck alias attenuation / lpf,
    //   +0xB0 duck alias (XHash)
    //  ambient (0x238): +0x50 default room, +0x68 reverb name char[64], +0x148 / 0x14C dry / wet, +0x158 loop alias, +0x168 duck
    //   name char[64], +0x1B8.. entity context type / value 0-2, global context type / value (XHash each, 16 apart)
    //  bitfield (pool 88, 0x28): +0x10 mbits, +0x14 row count, +0x18 row size, +0x20 fields (u64 each) - BO3's json as is
    public sealed partial class Bo4AssetExporter
    {
        // what each derived list entry's Header indexes
        readonly List<long> rumbleGraphHeaders = new List<long>();          // RumbleGraph: the graph itself
        readonly List<KeyValuePair<string, List<long>>> bitfieldSets = new List<KeyValuePair<string, List<long>>>(); // Bitfields: suffix -> assets
        long soundGlobalsHeader;
        readonly List<long> soundBankHeaders = new List<long>();          // SoundBankData

        const int SndGlobalsSize = 0x80, SndBankHeaderSize = 0x130;
        static readonly int[] SndGlobalSizes = { 0xB0, 0x90, 0x70, 0x50, 0x560, 0x158, 0xB8 };
        const int SgGroups = 0, SgCurves = 1, SgPans = 2, SgDuckGroups = 3, SgContexts = 4, SgMasters = 5, SgFutzes = 6;
        const int SndReverbSize = 0xC0, SndDuckSize = 0xC0, SndAmbientSize = 0x238;
        static readonly string[] SndCategories = { "sfx", "music", "voice", "ui", "cinematic" };

        // BO3's own spelling of the bitfield sets it has (its stock mp_sector_bitfields.json / zm_bitfields.json)
        static readonly string[] Bo3BitfieldNames = { "demoPlayerStateFields", "clientUiModelStateFields", "playerEntityStateFields", "corpseEntityStateFields",
            "itemEntityStateFields", "scriptMoverStateFields", "vehicleEntityStateFields", "eventEntityStateFields", "missileEntityStateFields",
            "entityStateFields", "fxStateFields", "helicopterEntityStateFields", "turretEntityStateFields" };

        static string SndName(byte[] b, int at)
        {
            int end = at;
            while (end < at + 64 && end < b.Length && b[end] != 0) end++;
            return Encoding.ASCII.GetString(b, at, end - at);
        }

        byte[] SndArray(long p, int count, int size) { return count > 0 && p != 0 ? ReadBig(p, count * size) : new byte[0]; }

        /// <summary>The list entries for files that come from inside other assets (rumble graphs, bitfields, sound globals,
        /// sound bank ducks / reverbs / ambients).</summary>
        public List<Bo4Asset> InnerFileAssets(Func<int, List<long>> headersOf, Func<long, string> zoneOf)
        {
            var list = new List<Bo4Asset>();
            rumbleGraphHeaders.Clear(); bitfieldSets.Clear(); soundBankHeaders.Clear(); soundGlobalsHeader = 0;

            // rumble graphs: every distinct graph the loaded rumbles use
            var seen = new HashSet<long>();
            foreach (long r in headersOf((int)Bo4AssetType.Rumble))
            {
                Block b;
                try { b = Read(r, RumbleSize); } catch (Exception) { continue; }
                string rumble = N(b.Hash(0));
                for (int k = 0; k < 2; k++)
                {
                    long p = b.Ptr(0x18 + k * 8);
                    if (!Plausible(p)) continue;
                    // a graph pointer can look fine and still not be readable (zm_escape + zm_white loaded, 2026-11-10: one
                    // rumble's graph at 0x10901653052B) - that graph is left out instead of failing the whole load
                    long h; int knots;
                    try { h = Read(p, 0x10).Hash(0) & 0x7FFFFFFFFFFFFFFFL; knots = Read(p, 0x14).Int(0x10); } catch (Exception) { continue; }
                    string suffix = k == 0 ? "_h" : "_l";
                    string known;
                    if (!dict.TryGet(h, out known))
                        foreach (var c in new[] { rumble + suffix + ".rmb", rumble + (k == 0 ? "_high" : "_low") + ".rmb" }) if (dict.TryMatch(h, c)) break;
                    if (!seen.Add(h)) continue;
                    rumbleGraphHeaders.Add(p);
                    list.Add(new Bo4Asset { Type = Bo4AssetType.RumbleGraph, Header = rumbleGraphHeaders.Count - 1, NameHash = h, Zone = zoneOf(r), Info = knots + " knots" });
                }
            }

            // bitfields: one json per set (BO4's names end _default / _zm: BO3 keeps a set per file the same way)
            var bySuffix = new SortedDictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);
            var bfZones = new Dictionary<string, List<string>>();
            foreach (long h in headersOf(88))
            {
                string n = N(Read(h, 0x10).Hash(0));
                int us = n.LastIndexOf('_');
                string set = n.StartsWith("hash_") || us <= 0 ? "unnamed" : n.Substring(us + 1);
                List<long> l;
                if (!bySuffix.TryGetValue(set, out l)) { bySuffix[set] = l = new List<long>(); bfZones[set] = new List<string>(); }
                l.Add(h); bfZones[set].Add(zoneOf(h));
            }
            foreach (var kv in bySuffix)
            {
                bitfieldSets.Add(new KeyValuePair<string, List<long>>(kv.Key, kv.Value));
                string name = "bitfields/" + kv.Key + "_bitfields.json";
                dict.Add(name);
                list.Add(new Bo4Asset { Type = Bo4AssetType.Bitfields, Header = bitfieldSets.Count - 1, NameHash = HashDictionary.Hash(name), Zone = ZoneSummary(bfZones[kv.Key]), Info = kv.Value.Count + " bitfields" });
            }

            // sound driver globals: one asset (core_bootstrap's "singleton")
            var globals = headersOf(32);
            if (globals.Count > 0)
            {
                soundGlobalsHeader = globals[0];
                const string name = "sound/globals";
                dict.Add(name);
                byte[] g = mem.Read(soundGlobalsHeader, SndGlobalsSize);
                var counts = Enumerable.Range(0, 7).Select(k => BitConverter.ToInt32(g, 0x10 + k * 0x10)).ToArray();
                list.Add(new Bo4Asset { Type = Bo4AssetType.SoundGlobals, Header = 0, NameHash = HashDictionary.Hash(name), Zone = zoneOf(soundGlobalsHeader),
                    Info = string.Format("{0} volume groups, {1} curves, {2} pans, {3} duck groups, {4} contexts, {5} masters, {6} futzes", counts[0], counts[1], counts[2], counts[3], counts[4], counts[5], counts[6]) });
                AddSoundGlobalNames();
            }

            // sound banks' ducks / reverbs / ambients
            foreach (long h in headersOf((int)Bo4AssetType.Sound))
            {
                byte[] b;
                try { b = mem.Read(h, SndBankHeaderSize); } catch (Exception) { continue; }
                int reverbs = BitConverter.ToInt32(b, 0x48), ducks = BitConverter.ToInt32(b, 0x58), ambients = BitConverter.ToInt32(b, 0x68);
                if (reverbs + ducks + ambients == 0) continue;
                string bank = CString(BitConverter.ToInt64(b, 0));
                soundBankHeaders.Add(h);
                string name = "sound/" + bank;
                dict.Add(name);
                list.Add(new Bo4Asset { Type = Bo4AssetType.SoundBankData, Header = soundBankHeaders.Count - 1, NameHash = HashDictionary.Hash(name), Zone = zoneOf(h),
                    Info = string.Format("{0} ducks, {1} reverbs, {2} ambients", ducks, reverbs, ambients), SoundBankName = bank });
            }
            return list;
        }

        // the names inside the globals (curves, contexts and their values, duck groups) so ducks / ambients that name them by hash read
        void AddSoundGlobalNames()
        {
            byte[] g = mem.Read(soundGlobalsHeader, SndGlobalsSize);
            foreach (int k in new[] { SgCurves, SgDuckGroups, SgContexts, SgGroups, SgPans, SgMasters, SgFutzes })
            {
                int n = BitConverter.ToInt32(g, 0x10 + k * 0x10);
                byte[] arr = SndArray(BitConverter.ToInt64(g, 0x18 + k * 0x10), n, SndGlobalSizes[k]);
                for (int i = 0; i < n; i++)
                {
                    dict.Add(SndName(arr, i * SndGlobalSizes[k]));
                    if (k == SgContexts) for (int v = 0; v < 16; v++) { string s = SndName(arr, i * SndGlobalSizes[k] + 0x51 + v * 64); if (s.Length > 0) dict.Add(s); }
                }
            }
        }

        string DuckGroupName(int index)
        {
            if (soundGlobalsHeader == 0) return "group_" + index;
            byte[] g = mem.Read(soundGlobalsHeader, SndGlobalsSize);
            int n = BitConverter.ToInt32(g, 0x10 + SgDuckGroups * 0x10);
            if (index >= n) return null;
            return SndName(mem.Read(BitConverter.ToInt64(g, 0x18 + SgDuckGroups * 0x10) + index * SndGlobalSizes[SgDuckGroups], 64), 0);
        }

        int DuckGroupCount()
        {
            if (soundGlobalsHeader == 0) return 64;
            return Math.Min(64, BitConverter.ToInt32(mem.Read(soundGlobalsHeader, SndGlobalsSize), 0x10 + SgDuckGroups * 0x10));
        }

        string HashOrBlank(long h) { h &= 0x7FFFFFFFFFFFFFFFL; return h == 0 ? "" : N(h); }

        /// <summary>The files a list entry that writes several writes (path under share/raw, text), or null for the single-file ones.</summary>
        List<KeyValuePair<string, string>> InnerFiles(Bo4Asset a)
        {
            switch (a.Type)
            {
                case Bo4AssetType.RumbleGraph: return new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(a.GameDataPath, RumbleGraphFileText(rumbleGraphHeaders[(int)a.Header])) };
                case Bo4AssetType.Bitfields: return new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(a.GameDataPath, BitfieldJson(bitfieldSets[(int)a.Header].Value)) };
                case Bo4AssetType.SoundGlobals: return SoundGlobalFiles();
                case Bo4AssetType.SoundBankData: return SoundBankFiles(soundBankHeaders[(int)a.Header], a.SoundBankName);
                default: return null;
            }
        }

        // ---- rumble graph: BO3's RUMBLEGRAPHFILE text, as the rumble export writes it (Bo4WeaponSupport.RumbleGraph)
        string RumbleGraphFileText(long p)
        {
            var g = Read(p, 0x14 + 16 * 8);
            int n = Math.Max(0, Math.Min(16, g.Int(0x10)));
            var text = new StringBuilder("RUMBLEGRAPHFILE\r\n\r\n" + n + "\r\n");
            for (int i = 0; i < n; i++) text.Append(g.Float(0x14 + i * 8).ToString("0.0000", CultureInfo.InvariantCulture) + " " + g.Float(0x18 + i * 8).ToString("0.0000", CultureInfo.InvariantCulture) + "\r\n");
            return text.ToString();
        }

        // ---- bitfields json, laid out like BO3's
        string BitfieldJson(List<long> headers)
        {
            var sb = new StringBuilder("{\r\n");
            for (int i = 0; i < headers.Count; i++)
            {
                var h = Read(headers[i], 0x28);
                string n = N(h.Hash(0));
                int us = n.LastIndexOf('_');
                string key = n.StartsWith("hash_") || us <= 0 ? n : n.Substring(0, us);
                string display = Bo3BitfieldNames.FirstOrDefault(s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase)) ?? key;
                int mbits = h.Int(0x10), rows = h.Int(0x14), rowSize = h.Int(0x18);
                long count = (long)rows * rowSize;
                if (count < 0 || count > 1 << 20) throw new InvalidOperationException("Implausible bitfield " + n + ": " + rows + " x " + rowSize + ".");
                byte[] fields = count > 0 ? ReadBig(h.Ptr(0x20), (int)count * 8) : new byte[0];
                sb.AppendFormat("    \"{0}\": {{\r\n        \"rowSize\": {1},\r\n        \"rowCount\": {2},\r\n        \"mbits\": {3},\r\n        \"name\": \"{4}\",\r\n        \"fields\": [", key, rowSize, rows, mbits, display);
                for (int f = 0; f < count; f++) sb.Append(f == 0 ? "\r\n" : ",\r\n").Append("            \"x64:").Append(BitConverter.ToUInt64(fields, f * 8).ToString("x")).Append('"');
                sb.Append(count > 0 ? "\r\n        ]\r\n" : "]\r\n").Append(i + 1 < headers.Count ? "    },\r\n" : "    }\r\n");
            }
            return sb.Append("}\r\n").ToString();
        }

        // ---- sound/globals/*.csv + sound/contexts/*.ctx
        List<KeyValuePair<string, string>> SoundGlobalFiles()
        {
            var files = new List<KeyValuePair<string, string>>();
            byte[] g = mem.Read(soundGlobalsHeader, SndGlobalsSize);
            Func<int, int> count = k => BitConverter.ToInt32(g, 0x10 + k * 0x10);
            Func<int, byte[]> arr = k => SndArray(BitConverter.ToInt64(g, 0x18 + k * 0x10), count(k), SndGlobalSizes[k]);
            Func<byte[], int, float> Fl = (b, at) => BitConverter.ToSingle(b, at);
            Func<byte[], int, int> In = (b, at) => BitConverter.ToInt32(b, at);

            var csv = new StringBuilder("Name,AttenuationSp,AttenuationMp,AttenuationZm,AttenuationCz,Category,Parent\r\n");
            byte[] a = arr(SgGroups);
            for (int i = 0; i < count(SgGroups); i++)
            {
                int at = i * SndGlobalSizes[SgGroups], cat = In(a, at + 0x94);
                csv.Append(string.Join(",", SndName(a, at), Snd100(Fl(a, at + 0x98)), Snd100(Fl(a, at + 0x9C)), Snd100(Fl(a, at + 0xA4)), Snd100(Fl(a, at + 0xA0)),
                    cat >= 0 && cat < SndCategories.Length ? SndCategories[cat] : cat.ToString(CultureInfo.InvariantCulture), SndName(a, at + 0x40))).Append("\r\n");
            }
            files.Add(new KeyValuePair<string, string>("sound/globals/volume_group.csv", csv.ToString()));

            csv = new StringBuilder("Name," + string.Join(",", Enumerable.Range(0, 8).Select(i => "X" + i + ",Y" + i)) + "\r\n");
            a = arr(SgCurves);
            for (int i = 0; i < count(SgCurves); i++)
            {
                int at = i * SndGlobalSizes[SgCurves];
                csv.Append(SndName(a, at));
                for (int p = 0; p < 8; p++) csv.Append(',').Append(F(Fl(a, at + 0x50 + p * 8))).Append(',').Append(Snd100(Fl(a, at + 0x54 + p * 8)));
                csv.Append("\r\n");
            }
            files.Add(new KeyValuePair<string, string>("sound/globals/curve.csv", csv.ToString()));

            csv = new StringBuilder("Name,Front,Back,Surround,Center,Lfe,Left,Right\r\n");
            a = arr(SgPans);
            for (int i = 0; i < count(SgPans); i++)
            {
                int at = i * SndGlobalSizes[SgPans];
                csv.Append(SndName(a, at));
                for (int p = 0; p < 7; p++) csv.Append(',').Append(Snd100(Fl(a, at + 0x50 + p * 4)));
                csv.Append("\r\n");
            }
            files.Add(new KeyValuePair<string, string>("sound/globals/pan.csv", csv.ToString()));

            csv = new StringBuilder("Name\r\n");
            a = arr(SgDuckGroups);
            for (int i = 0; i < count(SgDuckGroups); i++) csv.Append(SndName(a, i * SndGlobalSizes[SgDuckGroups])).Append("\r\n");
            files.Add(new KeyValuePair<string, string>("sound/globals/duck_group.csv", csv.ToString()));

            // masters: BO3's column -> retail offset (debug SndMaster + 0xC); E columns are ints
            var master = new[]
            {
                "LowE:50i", "LowG:54", "LowF:58", "LowQ:5c", "Peak1E:60i", "Peak1G:64", "Peak1F:68", "Peak1Q:6c", "Peak2E:70i", "Peak2G:74", "Peak2F:78", "Peak2Q:7c",
                "HiE:80i", "HiG:84", "HiF:88", "HiQ:8c", "EqG:90",
                "CompE:94i", "CompPG:98", "CompMG:9c", "CompT:a0", "CompR:a4", "CompTA:a8", "CompTR:ac", "CompITU1770:b8i", "CompLinear:b4i", "CompSpread:b0",
                "LimitE:bci", "LimitPG:c0", "LimitMG:c4", "LimitT:c8", "LimitR:cc", "LimitTA:d0", "LimitTR:d4", "LimitITU1770:e0i", "LimitLinear:dci", "LimitSpread:d8",
                "BusNearVerbG:e4", "BusFarVerbG:e8", "BusEarlyVerbG:ec", "BusReverbG:f0", "BusFxG:f8", "BusVoiceG:fc", "BusPfutzG:100", "BusHdrfxG:104", "BusUiG:108",
                "BusMusicG:10c", "BusMovieG:110", "BusMasterG:118", "BusVcsG:114",
                "BusNearVerbE:11ci", "BusFarVerbE:120i", "BusEarlyVerbE:124i", "BusReverbE:128i", "BusFxE:130i", "BusVoiceE:134i", "BusPfutzE:138i", "BusHdrfxE:13ci",
                "BusUiE:140i", "BusMusicE:144i", "BusMovieE:148i", "HdrFxCompE:14ci", "VoiceEqE:150i", "VoiceCompE:154i",
            };
            csv = new StringBuilder("Name," + string.Join(",", master.Select(m => m.Split(':')[0])) + "\r\n");
            a = arr(SgMasters);
            for (int i = 0; i < count(SgMasters); i++)
            {
                int at = i * SndGlobalSizes[SgMasters];
                csv.Append(SndName(a, at));
                foreach (var m in master)
                {
                    string spec = m.Split(':')[1];
                    bool isInt = spec.EndsWith("i");
                    int off = Convert.ToInt32(isInt ? spec.Substring(0, spec.Length - 1) : spec, 16);
                    csv.Append(',').Append(isInt ? In(a, at + off).ToString(CultureInfo.InvariantCulture) : F(Fl(a, at + off)));
                }
                csv.Append("\r\n");
            }
            files.Add(new KeyValuePair<string, string>("sound/globals/master.csv", csv.ToString()));

            csv = new StringBuilder("Name,Enable,BpfF,BpfQ,LsG,LsF,LsQ,Distortion,Blend,PreG,PostG,TH,TG,ClipPre,ClipPost,StartAlias,StopAlias,LoopAlias\r\n");
            a = arr(SgFutzes);
            for (int i = 0; i < count(SgFutzes); i++)
            {
                int at = i * SndGlobalSizes[SgFutzes];
                csv.Append(string.Join(",", SndName(a, at), "FALSE", F(Fl(a, at + 0x50)), F(Fl(a, at + 0x54)), F(Fl(a, at + 0x58)), F(Fl(a, at + 0x5C)), F(Fl(a, at + 0x60)),
                    F(Fl(a, at + 0x64)), F(Fl(a, at + 0x80)), F(Fl(a, at + 0x68)), F(Fl(a, at + 0x6C)), F(Fl(a, at + 0x70)), F(Fl(a, at + 0x74)), F(Fl(a, at + 0x78)), F(Fl(a, at + 0x7C)),
                    HashOrBlank(BitConverter.ToInt64(a, at + 0x88)), HashOrBlank(BitConverter.ToInt64(a, at + 0x98)), HashOrBlank(BitConverter.ToInt64(a, at + 0xA8)))).Append("\r\n");
            }
            files.Add(new KeyValuePair<string, string>("sound/globals/futz.csv", csv.ToString()));

            a = arr(SgContexts);
            for (int i = 0; i < count(SgContexts); i++)
            {
                int at = i * SndGlobalSizes[SgContexts];
                string name = SndName(a, at);
                int values = Math.Max(0, Math.Min(16, In(a, at + 0x558)));
                var ctx = new StringBuilder("{\r\n");
                ctx.Append(" \"Name\" : ").Append(JsonText(name)).Append(",\r\n");
                ctx.Append(" \"CtxType\" : ").Append(JsonText(name)).Append(",\r\n");
                ctx.Append(" \"DefaultAlwaysPlay\" : ").Append(a[at + 0x50] != 0 ? "true" : "false").Append(",\r\n");
                ctx.Append(" \"Entity\" : ").Append(a[at + 0x55C] != 0 ? "true" : "false").Append(",\r\n");
                ctx.Append(" \"Ambient\" : ").Append(a[at + 0x55D] != 0 ? "true" : "false").Append(",\r\n");
                ctx.Append(" \"Global\" : ").Append(a[at + 0x55E] != 0 ? "true" : "false").Append(",\r\n");
                ctx.Append(" \"CtxValues\" : [\r\n");
                for (int v = 0; v < values; v++) ctx.Append(JsonText(SndName(a, at + 0x51 + v * 64))).Append(v + 1 < values ? ",\r\n" : "\r\n");
                ctx.Append("]\r\n}\r\n");
                files.Add(new KeyValuePair<string, string>("sound/contexts/" + name + ".ctx", ctx.ToString()));
            }
            return files;
        }

        // ---- a bank's ducks (.duk each), reverbs and ambients (one csv each, named after the bank)
        List<KeyValuePair<string, string>> SoundBankFiles(long header, string bank)
        {
            var files = new List<KeyValuePair<string, string>>();
            byte[] b = mem.Read(header, SndBankHeaderSize);
            string file = Bo4Asset.SafeFileName(bank.Replace('.', '_'));

            int count = BitConverter.ToInt32(b, 0x58);
            byte[] ducks = SndArray(BitConverter.ToInt64(b, 0x60), count, SndDuckSize);
            int groups = DuckGroupCount();
            for (int i = 0; i < count; i++)
            {
                int at = i * SndDuckSize;
                string name = SndName(ducks, at);
                Func<int, string> fl = off => F(BitConverter.ToSingle(ducks, at + off));
                var d = new StringBuilder("{\r\n");
                Action<string, string> kv = (k, v) => d.Append(" \"").Append(k).Append("\" : ").Append(v).Append(",\r\n");
                kv("Name", JsonText(name));
                kv("FadeIn", fl(0x50)); kv("FadeInCurve", JsonText(HashOrBlank(BitConverter.ToInt64(ducks, at + 0x68))));
                kv("FadeOut", fl(0x54)); kv("FadeOutCurve", JsonText(HashOrBlank(BitConverter.ToInt64(ducks, at + 0x78))));
                kv("Distance", fl(0x5C)); kv("Length", fl(0x60)); kv("StartDelay", fl(0x58));
                kv("UpdateWhilePaused", ducks[at + 0xA0] != 0 ? "true" : "false"); kv("TrackAmplitude", ducks[at + 0xA1] != 0 ? "true" : "false");
                kv("DuckAlias", JsonText(HashOrBlank(BitConverter.ToInt64(ducks, at + 0xB0))));
                kv("DuckAliasLpf", F(BitConverter.ToSingle(ducks, at + 0xA8) * 100)); kv("DuckAliasAttenuation", F(BitConverter.ToSingle(ducks, at + 0xA4) * 100));
                kv("DisableInSplitScreen", ducks[at + 0xA2] != 0 ? "true" : "false");
                d.Append(" \"Values\" : [\r\n");
                long attenP = BitConverter.ToInt64(ducks, at + 0x88), lpfP = BitConverter.ToInt64(ducks, at + 0x90);
                byte[] atten = attenP != 0 ? mem.Read(attenP, 256) : null, lpf = lpfP != 0 ? mem.Read(lpfP, 256) : null;
                for (int gi = 0; gi < groups; gi++)
                {
                    string group = DuckGroupName(gi);
                    if (group == null) break;
                    d.Append("{\r\n \"Name\" : ").Append(JsonText(name)).Append(",\r\n \"DuckGroup\" : ").Append(JsonText(group))
                     .Append(",\r\n \"UseDefaultValue\" : false,\r\n \"Lpf\" : ").Append(lpf == null ? "100" : F(BitConverter.ToSingle(lpf, gi * 4) * 100))
                     .Append(",\r\n \"Attenuation\" : ").Append(atten == null ? "100" : F(BitConverter.ToSingle(atten, gi * 4) * 100)).Append("\r\n}").Append(gi + 1 < groups ? ",\r\n" : "\r\n");
                }
                d.Append("]\r\n}\r\n");
                files.Add(new KeyValuePair<string, string>("sound/ducks/" + name + ".duk", d.ToString()));
            }

            count = BitConverter.ToInt32(b, 0x48);
            if (count > 0)
            {
                byte[] r = SndArray(BitConverter.ToInt64(b, 0x50), count, SndReverbSize);
                var csv = new StringBuilder("Name,MasterReturn,EarlyInputLpf,EarlyFeedback,EarlySmear,EarlyBaseDelayMs,EarlyPreDelayMs,EarlyReturn,NearInputLpf,NearFeedback,NearReturn,NearLowDamp,NearHighDamp,NearDecayTime,NearSmear,NearPreDelayMs,FarInputLpf,FarFeedback,FarReturn,FarLowDamp,FarHighDamp,FarDecayTime,FarSmear,FarPreDelayMs\r\n");
                int[] order = { 0x50, 0x58, 0x5C, 0x60, 0x64, 0x54, 0x68, 0x6C, 0x70, 0x74, 0x78, 0x7C, 0x80, 0x84, 0x88, 0x94, 0x98, 0x9C, 0xA0, 0xA4, 0xA8, 0xAC, 0xB0 };
                for (int i = 0; i < count; i++)
                {
                    int at = i * SndReverbSize;
                    csv.Append(SndName(r, at));
                    foreach (int off in order) csv.Append(',').Append(F(BitConverter.ToSingle(r, at + off)));
                    csv.Append("\r\n");
                }
                files.Add(new KeyValuePair<string, string>("sound/reverb/" + file + ".csv", csv.ToString()));
            }

            count = BitConverter.ToInt32(b, 0x68);
            if (count > 0)
            {
                byte[] am = SndArray(BitConverter.ToInt64(b, 0x70), count, SndAmbientSize);
                var csv = new StringBuilder("Name,Loadspec,DefaultRoom,Reverb,ReverbDryLevel,ReverbWetLevel,EntityContextType0,EntityContextValue0,EntityContextType1,EntityContextValue1,EntityContextType2,EntityContextValue2,GlobalContextType,GlobalContextValue,Loop,Duck\r\n");
                for (int i = 0; i < count; i++)
                {
                    int at = i * SndAmbientSize;
                    var cells = new List<string> { SndName(am, at), "", am[at + 0x50] != 0 ? "yes" : "no", SndName(am, at + 0x68), F(BitConverter.ToSingle(am, at + 0x148)), F(BitConverter.ToSingle(am, at + 0x14C)) };
                    for (int c = 0; c < 8; c++) cells.Add(HashOrBlank(BitConverter.ToInt64(am, at + 0x1B8 + c * 0x10)));
                    cells.Add(HashOrBlank(BitConverter.ToInt64(am, at + 0x158)));
                    cells.Add(SndName(am, at + 0x168));
                    csv.Append(string.Join(",", cells)).Append("\r\n");
                }
                files.Add(new KeyValuePair<string, string>("sound/ambients/" + file + ".csv", csv.ToString()));
            }
            return files;
        }
    }
}
