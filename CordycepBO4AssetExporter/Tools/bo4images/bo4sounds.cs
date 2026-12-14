using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CascLib.NET;
using CascLib.NET.RootHandlers;

// BO4 sounds -> WAV, for the Black Ops 4 Asset Exporter (part of bo4images.dll).
//
//   bo4images --sounds <bo4 dir> <sab index file> <requests file>
//
// The index (every local zone\snd\...\*.sab* bank's entry table) is built on first use and cached at <sab index file>.
// Each request line: key(hex) <tab> out .wav   (key = the alias's file hash - FNV of the BO4 file name, e.g.
// wpn\smg\capacity\fire.ln100.pc.snd). Prints "ok <wav>" / "fail <wav>: reason" per line.
//
// SAB v21 ("2UX#"): +0x14 entry count (u32), +0x28 entry table offset (u64); 0x30 per entry: key u64, ? u64, data offset
// u64, data size u32, frames u32 ... Each entry's data is a whole FLAC file (48 kHz), decoded here to PCM WAV.
static class Sounds
{
    static string[] files; static ulong[] keys; static int[] fileOf; static long[] offs; static int[] sizes;

    public static int Run(string gameDir, string indexFile, string requests)
    {
        using var storage = new CascStorage(gameDir, new TVFSRootHandler());
        NativeCasc.Dir = gameDir;
        if (NativeCasc.IndexStale(indexFile)) BuildIndex(storage, indexFile);
        LoadIndex(indexFile);
        var open = new Dictionary<int, Stream>();
        try
        {
            foreach (var line in File.ReadLines(requests))
            {
                var p = line.Split('\t');
                if (p.Length < 2) continue;
                string wav = p[1];
                try
                {
                    ulong key = Convert.ToUInt64(p[0], 16) & 0x7FFFFFFFFFFFFFFFUL;
                    int i = Array.BinarySearch(keys, key);
                    if (i < 0) { Console.WriteLine($"fail {wav}: key {key:X16} isn't in any local sound bank"); continue; }
                    if (!open.TryGetValue(fileOf[i], out var st)) open[fileOf[i]] = st = NativeCasc.OpenAny(storage, files[fileOf[i]]);
                    if (offs[i] + sizes[i] > st.Length) { Console.WriteLine($"fail {wav}: data is past the end of {files[fileOf[i]]}"); continue; }
                    st.Seek(offs[i], SeekOrigin.Begin);
                    byte[] flac = P.ReadExact(st, sizes[i]);
                    Directory.CreateDirectory(Path.GetDirectoryName(wav));
                    Flac.ToWav(flac, wav);
                    if (Environment.GetEnvironmentVariable("BO4SND_KEEPFLAC") != null) File.WriteAllBytes(Path.ChangeExtension(wav, ".flac"), flac); // debugging: the bank's own bytes
                    Console.WriteLine("ok " + wav);
                }
                catch (Exception ex) { Console.WriteLine($"fail {wav}: {ex.Message}"); }
            }
        }
        finally { foreach (var s in open.Values) s.Dispose(); }
        return 0;
    }

    // Every local bank's entry table. A key in several banks keeps the patch (.p.) copy, the newest.
    static void BuildIndex(CascStorage s, string outFile)
    {
        var list = s.Files.Where(f => f.IsLocal && f.FileName.StartsWith("zone\\snd\\", StringComparison.OrdinalIgnoreCase)
                && (f.FileName.EndsWith(".sabl", StringComparison.OrdinalIgnoreCase) || f.FileName.EndsWith(".sabs", StringComparison.OrdinalIgnoreCase)))
            .Select(f => f.FileName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f).ToList();
        var recs = new Dictionary<ulong, (int file, long off, int size, bool patch)>();
        for (int i = 0; i < list.Count; i++)
        {
            try
            {
                using var st = NativeCasc.OpenAny(s, list[i]);
                var h = P.ReadExact(st, 0x30);
                if (BitConverter.ToUInt32(h, 0) != 0x23585532) continue; // "2UX#"
                int count = BitConverter.ToInt32(h, 0x14); long table = BitConverter.ToInt64(h, 0x28);
                if (count <= 0 || count > 1000000) continue;
                st.Seek(table, SeekOrigin.Begin);
                var t = P.ReadExact(st, count * 0x30);
                bool patch = list[i].IndexOf(".p.", StringComparison.OrdinalIgnoreCase) >= 0;
                for (int e = 0; e < count; e++)
                {
                    ulong key = BitConverter.ToUInt64(t, e * 0x30) & 0x7FFFFFFFFFFFFFFFUL;
                    long off = BitConverter.ToInt64(t, e * 0x30 + 0x10); int size = BitConverter.ToInt32(t, e * 0x30 + 0x18);
                    if (size <= 0 || (recs.TryGetValue(key, out var old) && (old.patch || !patch))) continue;
                    recs[key] = (i, off, size, patch);
                }
            }
            catch (Exception) { } // a bank that can't be read just isn't indexed
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outFile)));
        using var w = new BinaryWriter(File.Create(outFile));
        w.Write(list.Count);
        foreach (var f in list) w.Write(f);
        w.Write(recs.Count);
        foreach (var r in recs.OrderBy(r => r.Key)) { w.Write(r.Key); w.Write(r.Value.file); w.Write(r.Value.off); w.Write(r.Value.size); }
        Console.WriteLine($"indexed {list.Count} sound banks, {recs.Count} sounds");
    }

    static void LoadIndex(string indexFile)
    {
        using var r = new BinaryReader(File.OpenRead(indexFile));
        files = new string[r.ReadInt32()];
        for (int i = 0; i < files.Length; i++) files[i] = r.ReadString();
        int n = r.ReadInt32();
        keys = new ulong[n]; fileOf = new int[n]; offs = new long[n]; sizes = new int[n];
        for (int i = 0; i < n; i++) { keys[i] = r.ReadUInt64(); fileOf[i] = r.ReadInt32(); offs[i] = r.ReadInt64(); sizes[i] = r.ReadInt32(); }
    }
}

// A plain FLAC decoder (fixed / LPC / verbatim / constant subframes, Rice residuals, stereo decorrelation) -> PCM WAV at
// the stream's own rate, channel count and bit depth.
static class Flac
{
    sealed class Bits
    {
        readonly byte[] d; int pos; int bit; // byte position, bits used of d[pos]
        public Bits(byte[] data, int start) { d = data; pos = start; }
        public int Pos => pos;
        public bool Done => pos >= d.Length;
        public uint Read(int n)
        {
            uint v = 0;
            while (n > 0)
            {
                if (pos >= d.Length) throw new EndOfStreamException("FLAC data ended early");
                int avail = 8 - bit, take = Math.Min(avail, n);
                int shift = avail - take;
                v = (v << take) | (uint)((d[pos] >> shift) & ((1 << take) - 1));
                bit += take; n -= take;
                if (bit == 8) { bit = 0; pos++; }
            }
            return v;
        }
        public int ReadSigned(int n) { if (n == 0) return 0; uint v = Read(n); int s = 32 - n; return (int)(v << s) >> s; }
        public uint Unary() { uint z = 0; while (Read(1) == 0) z++; return z; }
        public void Align() { if (bit != 0) { bit = 0; pos++; } }
        public long Utf8()
        {
            uint b = Read(8); int extra; long v;
            if ((b & 0x80) == 0) return b;
            if ((b & 0xE0) == 0xC0) { extra = 1; v = b & 0x1F; }
            else if ((b & 0xF0) == 0xE0) { extra = 2; v = b & 0x0F; }
            else if ((b & 0xF8) == 0xF0) { extra = 3; v = b & 0x07; }
            else if ((b & 0xFC) == 0xF8) { extra = 4; v = b & 0x03; }
            else if ((b & 0xFE) == 0xFC) { extra = 5; v = b & 0x01; }
            else { extra = 6; v = 0; }
            for (int i = 0; i < extra; i++) v = (v << 6) | (Read(8) & 0x3F);
            return v;
        }
    }

    public static void ToWav(byte[] f, string wavPath)
    {
        if (f.Length < 42 || f[0] != 'f' || f[1] != 'L' || f[2] != 'a' || f[3] != 'C') throw new InvalidDataException("not a FLAC file");
        int p = 4, rate = 0, channels = 0, bps = 0; long total = 0; bool last = false;
        while (!last)
        {
            last = (f[p] & 0x80) != 0; int type = f[p] & 0x7F, len = (f[p + 1] << 16) | (f[p + 2] << 8) | f[p + 3];
            if (type == 0)
            {
                int o = p + 4;
                rate = (f[o + 10] << 12) | (f[o + 11] << 4) | (f[o + 12] >> 4);
                channels = ((f[o + 12] >> 1) & 7) + 1;
                bps = (((f[o + 12] & 1) << 4) | (f[o + 13] >> 4)) + 1;
                total = ((long)(f[o + 13] & 0x0F) << 32) | ((long)f[o + 14] << 24) | ((long)f[o + 15] << 16) | ((long)f[o + 16] << 8) | f[o + 17];
            }
            p += 4 + len;
        }
        if (rate == 0) throw new InvalidDataException("no STREAMINFO");
        int bytesPer = (bps + 7) / 8;
        using var pcm = new MemoryStream(total > 0 ? (int)Math.Min(total * channels * bytesPer, int.MaxValue / 2) : 1 << 20);
        var br = new Bits(f, p);
        var ch = new int[channels][];
        while (!br.Done)
        {
            // frame header: sync 0x3FFE (14 bits), reserved, blocking strategy
            if (f.Length - br.Pos < 4) break;
            if (br.Read(14) != 0x3FFE) throw new InvalidDataException("lost FLAC frame sync");
            br.Read(1); br.Read(1);
            int bsCode = (int)br.Read(4), srCode = (int)br.Read(4), chAssign = (int)br.Read(4), ssCode = (int)br.Read(3); br.Read(1);
            br.Utf8();
            int block = bsCode == 1 ? 192 : bsCode >= 2 && bsCode <= 5 ? 576 << (bsCode - 2) : bsCode == 6 ? (int)br.Read(8) + 1 : bsCode == 7 ? (int)br.Read(16) + 1 : 256 << (bsCode - 8);
            if (srCode == 12) br.Read(8); else if (srCode == 13 || srCode == 14) br.Read(16);
            br.Read(8); // CRC-8
            int fbps = ssCode switch { 1 => 8, 2 => 12, 4 => 16, 5 => 20, 6 => 24, 7 => 32, _ => bps };
            int nch = chAssign < 8 ? chAssign + 1 : 2;
            for (int c = 0; c < nch; c++)
            {
                int sbps = fbps + ((chAssign == 8 && c == 1) || (chAssign == 9 && c == 0) || (chAssign == 10 && c == 1) ? 1 : 0);
                if (ch[c] == null || ch[c].Length < block) ch[c] = new int[Math.Max(block, 4608)];
                Subframe(br, ch[c], block, sbps);
            }
            br.Align(); br.Read(16); // CRC-16
            if (chAssign == 8) for (int i = 0; i < block; i++) ch[1][i] = ch[0][i] - ch[1][i];          // left / side
            else if (chAssign == 9) for (int i = 0; i < block; i++) ch[0][i] += ch[1][i];               // side / right
            else if (chAssign == 10) for (int i = 0; i < block; i++)                                    // mid / side
            { long mid = ((long)ch[0][i] << 1) | (ch[1][i] & 1); int side = ch[1][i]; ch[0][i] = (int)((mid + side) >> 1); ch[1][i] = (int)((mid - side) >> 1); }
            for (int i = 0; i < block; i++)
                for (int c = 0; c < nch; c++)
                {
                    int s = ch[c][i];
                    if (bytesPer == 1) pcm.WriteByte((byte)(s + 128)); // 8-bit WAV is unsigned
                    else for (int b = 0; b < bytesPer; b++) pcm.WriteByte((byte)(s >> (8 * b)));
                }
        }
        using var w = new BinaryWriter(File.Create(wavPath));
        int dataLen = (int)pcm.Length;
        w.Write(0x46464952); w.Write(36 + dataLen); w.Write(0x45564157);                  // RIFF, WAVE
        w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)channels);      // fmt, PCM
        w.Write(rate); w.Write(rate * channels * bytesPer); w.Write((short)(channels * bytesPer)); w.Write((short)(bytesPer * 8));
        w.Write(0x61746164); w.Write(dataLen); pcm.Position = 0; pcm.CopyTo(w.BaseStream);  // data
    }

    static void Subframe(Bits br, int[] o, int n, int bps)
    {
        br.Read(1);
        int type = (int)br.Read(6);
        int wasted = 0;
        if (br.Read(1) == 1) { wasted = (int)br.Unary() + 1; bps -= wasted; }
        if (type == 0) { int v = br.ReadSigned(bps); for (int i = 0; i < n; i++) o[i] = v; }
        else if (type == 1) { for (int i = 0; i < n; i++) o[i] = br.ReadSigned(bps); }
        else if (type >= 8 && type <= 12)
        {
            int order = type & 7;
            for (int i = 0; i < order; i++) o[i] = br.ReadSigned(bps);
            Residual(br, o, n, order);
            for (int i = order; i < n; i++)
                switch (order)
                {
                    case 1: o[i] += o[i - 1]; break;
                    case 2: o[i] += 2 * o[i - 1] - o[i - 2]; break;
                    case 3: o[i] += 3 * o[i - 1] - 3 * o[i - 2] + o[i - 3]; break;
                    case 4: o[i] += 4 * o[i - 1] - 6 * o[i - 2] + 4 * o[i - 3] - o[i - 4]; break;
                }
        }
        else if (type >= 32)
        {
            int order = (type & 31) + 1;
            for (int i = 0; i < order; i++) o[i] = br.ReadSigned(bps);
            int precision = (int)br.Read(4) + 1, shift = br.ReadSigned(5);
            var coef = new int[order];
            for (int i = 0; i < order; i++) coef[i] = br.ReadSigned(precision);
            Residual(br, o, n, order);
            for (int i = order; i < n; i++)
            {
                long sum = 0;
                for (int j = 0; j < order; j++) sum += (long)coef[j] * o[i - 1 - j];
                o[i] += (int)(sum >> shift);
            }
        }
        else throw new InvalidDataException("reserved FLAC subframe type " + type);
        if (wasted > 0) for (int i = 0; i < n; i++) o[i] <<= wasted;
    }

    // residuals go into o[order..n) (the predictor adds to them in place)
    static void Residual(Bits br, int[] o, int n, int order)
    {
        int method = (int)br.Read(2);
        int pbits = method == 0 ? 4 : 5, escape = method == 0 ? 15 : 31;
        int porder = (int)br.Read(4), parts = 1 << porder;
        int idx = order;
        for (int pt = 0; pt < parts; pt++)
        {
            int count = porder == 0 ? n - order : pt == 0 ? (n >> porder) - order : n >> porder;
            int k = (int)br.Read(pbits);
            if (k == escape)
            {
                int raw = (int)br.Read(5);
                for (int i = 0; i < count; i++) o[idx++] = br.ReadSigned(raw);
            }
            else
                for (int i = 0; i < count; i++)
                {
                    uint q = br.Unary();
                    uint u = (q << k) | (k > 0 ? br.Read(k) : 0);
                    o[idx++] = (int)(u >> 1) ^ -(int)(u & 1);
                }
        }
    }
}
