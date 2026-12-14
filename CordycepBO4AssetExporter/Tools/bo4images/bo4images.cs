using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using CascLib.NET;
using CascLib.NET.RootHandlers;

// BO4 streamed images -> PNG, for the Black Ops 4 Asset Exporter (runs on .NET 8 because CascLib.NET needs it).
//
//   bo4images <bo4 dir> <index file> <requests file>
//
// The index (every local zone\*.xpak's hash table) is built on first use and cached at <index file>.
// Each request line: key(hex) <tab> raw size <tab> dxgi format <tab> width <tab> height <tab> out .png [<tab> normal]
// Prints "ok <png>" / "fail <png>: reason" per line.
//
// XPAK v11 (BO4): "KAPI", +0x20 data offset, +0x30 hash count, +0x38 hash offset; hash entry 0x18 = key, offset (from
// data offset), size. Entry data = 0x80 header (u32 count, u32 ?, u64 command[]: low 24 bits stored size, next byte
// compression - 8 = Oodle (chunk = u32 raw size + Oodle stream), 0 = none) followed by the chunks.
static class P
{
    [DllImport("oo2core_6_win64.dll")]
    static extern long OodleLZ_Decompress(byte[] src, long srcLen, byte[] dst, long dstLen, int fuzz, int crc, int verbose,
        IntPtr dstBase, long dstBaseSize, IntPtr cb, IntPtr cbData, IntPtr decoderMem, long decoderMemSize, int threadPhase);

    static string[] files; static ulong[] keys; static int[] fileOf; static long[] offs, sizes;

    static int Main(string[] a)
    {
        if (a.Length == 2 && a[0] == "--list-ff") return ListFastFiles(a[1]);
        if (a.Length == 4 && a[0] == "--sounds") return Sounds.Run(a[1], a[2], a[3]);
        if (a.Length == 4 && a[0] == "--raw") return Raw(a[1], a[2], a[3]);
        if (a.Length < 3) { Console.WriteLine("usage: bo4images <bo4 dir> <index file> <requests file>\n       bo4images --list-ff <bo4 dir>\n       bo4images --sounds <bo4 dir> <sab index file> <requests file>\n       bo4images --raw <bo4 dir> <index file> <requests file>"); return 1; }
        using var storage = new CascStorage(a[0], new TVFSRootHandler());
        NativeCasc.Dir = a[0];
        if (NativeCasc.IndexStale(a[1])) BuildIndex(storage, a[1]);
        LoadIndex(a[1]);

        var open = new Dictionary<int, Stream>();
        try
        {
            foreach (var line in File.ReadLines(a[2]))
            {
                var p = line.Split('\t');
                if (p.Length < 6) continue;
                string png = p[5];
                try
                {
                    ulong key = Convert.ToUInt64(p[0], 16);
                    int raw = int.Parse(p[1]), fmt = int.Parse(p[2]), w = int.Parse(p[3]), h = int.Parse(p[4]);
                    int i = Array.BinarySearch(keys, key);
                    if (i < 0) { Console.WriteLine($"fail {png}: key {key:X16} isn't in any local xpak"); continue; }
                    if (!open.TryGetValue(fileOf[i], out var st)) open[fileOf[i]] = st = NativeCasc.OpenAny(storage, files[fileOf[i]]);
                    byte[] data = ReadEntry(st, offs[i], (int)(sizes[i] & 0xFFFFFFFF), raw);
                    // An entry holding several mips is the whole chain, LARGEST first (checked on 600 images, 2026-12-08). It was read
                    // from the end until then, which garbled every small texture (one entry = all its mips, mostly 128 and below)
                    int mip = MipSize(fmt, w, h);
                    if (mip > 0 && data.Length > mip) { var top = new byte[mip]; Array.Copy(data, 0, top, 0, mip); data = top; }
                    var rgba = Decode(data, fmt, w, h, out bool normal);
                    if (rgba != null && p.Length > 6 && p[6] == "normal" && !normal) RebuildZ(rgba);
                    if (rgba == null) { Console.WriteLine($"fail {png}: DXGI format {fmt} isn't supported yet"); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(png));
                    WritePng(png, rgba, w, h);
                    Console.WriteLine("ok " + png + (fmt == 95 || fmt == 96 ? "	peak " + Bc6h.LastPeak.ToString(System.Globalization.CultureInfo.InvariantCulture) : ""));
                }
                catch (Exception ex) { Console.WriteLine($"fail {png}: {ex.Message}"); }
            }
        }
        finally { foreach (var s in open.Values) s.Dispose(); }
        return 0;
    }

    // Streamed xpak entries written out as-is after decompression (model mesh data...). Request line: key(hex) <tab> raw size
    // <tab> out file. Prints "ok <file>" / "fail <file>: reason".
    static int Raw(string dir, string index, string requests)
    {
        using var storage = new CascStorage(dir, new TVFSRootHandler());
        NativeCasc.Dir = dir;
        if (NativeCasc.IndexStale(index)) BuildIndex(storage, index);
        LoadIndex(index);
        var open = new Dictionary<int, Stream>();
        try
        {
            foreach (var line in File.ReadLines(requests))
            {
                var p = line.Split('\t');
                if (p.Length < 3) continue;
                string outFile = p[2];
                try
                {
                    ulong key = Convert.ToUInt64(p[0], 16);
                    int raw = int.Parse(p[1]);
                    int i = Array.BinarySearch(keys, key);
                    if (i < 0) { Console.WriteLine($"fail {outFile}: key {key:X16} isn't in any local xpak"); continue; }
                    if (!open.TryGetValue(fileOf[i], out var st)) open[fileOf[i]] = st = NativeCasc.OpenAny(storage, files[fileOf[i]]);
                    byte[] data = ReadEntry(st, offs[i], (int)(sizes[i] & 0xFFFFFFFF), raw);
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outFile)));
                    File.WriteAllBytes(outFile, data);
                    Console.WriteLine("ok " + outFile);
                }
                catch (Exception ex) { Console.WriteLine($"fail {outFile}: {ex.Message}"); }
            }
        }
        finally { foreach (var s in open.Values) s.Dispose(); }
        return 0;
    }

    // Every installed fast file (zone\*.ff in the CASC storage), one name per line without the extension
    static int ListFastFiles(string dir)
    {
        using var storage = new CascStorage(dir, new TVFSRootHandler());
        foreach (var name in storage.Files.Where(f => f.IsLocal && f.FileName.EndsWith(".ff", StringComparison.OrdinalIgnoreCase))
                     .Select(f => Path.GetFileNameWithoutExtension(f.FileName)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n))
            Console.WriteLine(name);
        return 0;
    }

    // ------------------------------------------------------------------ xpak index

    static void BuildIndex(CascStorage s, string outFile)
    {
        var list = s.Files.Where(f => f.IsLocal && f.FileName.EndsWith(".xpak", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.FileName).ToList();
        var recs = new List<(ulong key, int file, long off, long size)>();
        for (int i = 0; i < list.Count; i++)
        {
            try
            {
                using var st = NativeCasc.OpenAny(s, list[i].FileName);
                var h = ReadExact(st, 0x80);
                if (BitConverter.ToUInt32(h, 0) != 0x4950414B) continue;
                long dataOff = BitConverter.ToInt64(h, 0x20), count = BitConverter.ToInt64(h, 0x30), hashOff = BitConverter.ToInt64(h, 0x38);
                st.Seek(hashOff, SeekOrigin.Begin);
                var t = ReadExact(st, (int)(count * 0x18));
                for (int e = 0; e < count; e++)
                    recs.Add((BitConverter.ToUInt64(t, e * 0x18), i, dataOff + BitConverter.ToInt64(t, e * 0x18 + 8), BitConverter.ToInt64(t, e * 0x18 + 16)));
            }
            catch (Exception) { } // a damaged / partial xpak just isn't indexed
        }
        recs.Sort((x, y) => x.key.CompareTo(y.key));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outFile)));
        using var w = new BinaryWriter(File.Create(outFile));
        w.Write(list.Count);
        foreach (var f in list) w.Write(f.FileName);
        w.Write(recs.Count);
        foreach (var r in recs) { w.Write(r.key); w.Write(r.file); w.Write(r.off); w.Write(r.size); }
        Console.WriteLine($"indexed {list.Count} xpaks, {recs.Count} entries");
    }

    static void LoadIndex(string indexFile)
    {
        using var r = new BinaryReader(File.OpenRead(indexFile));
        files = new string[r.ReadInt32()];
        for (int i = 0; i < files.Length; i++) files[i] = r.ReadString();
        int n = r.ReadInt32();
        keys = new ulong[n]; fileOf = new int[n]; offs = new long[n]; sizes = new long[n];
        for (int i = 0; i < n; i++) { keys[i] = r.ReadUInt64(); fileOf[i] = r.ReadInt32(); offs[i] = r.ReadInt64(); sizes[i] = r.ReadInt64(); }
    }

    internal static byte[] ReadExact(Stream st, int len)
    {
        var b = new byte[len]; int got = 0;
        while (got < len) { int n = st.Read(b, got, len - got); if (n <= 0) throw new EndOfStreamException(); got += n; }
        return b;
    }

    // One xpak entry's payload: block header(s) + chunks, decompressed to raw bytes
    static byte[] ReadEntry(Stream st, long off, int size, int raw)
    {
        st.Seek(off, SeekOrigin.Begin);
        var data = ReadExact(st, size);
        var outBuf = new byte[raw]; int outPos = 0, pos = 0;
        while (pos + 0x80 <= data.Length && outPos < raw)
        {
            int count = BitConverter.ToInt32(data, pos);
            if (Environment.GetEnvironmentVariable("BO4IMG_PROBE") != null)
                Console.WriteLine($" probe: block at 0x{pos:X} of 0x{data.Length:X}, count {count}, out 0x{outPos:X}, head {BitConverter.ToString(data, pos, Math.Min(32, data.Length - pos))}");
            if (count <= 0 || count > 30) break;
            int p = pos + 0x80;
            for (int c = 0; c < count && outPos < raw; c++)
            {
                uint cmd = BitConverter.ToUInt32(data, pos + 8 + c * 4);
                int len = (int)(cmd & 0xFFFFFF), comp = (int)((cmd >> 24) & 0xFF);
                if (len == 0) continue;
                // 0xCF: a padding chunk (zeros, nothing to output) - large textures have one between their data blocks
                if (comp == 0xCF) { p += len; continue; }
                if (comp == 0) { int n = Math.Min(len, raw - outPos); Array.Copy(data, p, outBuf, outPos, n); outPos += n; }
                else
                {
                    // Oodle chunk: u32 decompressed size, then the Oodle stream
                    int chunkRaw = BitConverter.ToInt32(data, p);
                    var src = new byte[len - 4]; Array.Copy(data, p + 4, src, 0, len - 4);
                    var dst = new byte[chunkRaw];
                    long got = OodleLZ_Decompress(src, src.Length, dst, chunkRaw, 1, 0, 0, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, 3);
                    if (Environment.GetEnvironmentVariable("BO4IMG_PROBE") != null)
                        Console.WriteLine($"  probe: chunk {c} len 0x{len:X} raw 0x{chunkRaw:X} cmd {cmd:X16} -> 0x{got:X} (want 0x{raw:X})");
                    if (got <= 0) throw new InvalidDataException($"oodle failed (compression {comp})");
                    int take = (int)Math.Min(got, raw - outPos);
                    Array.Copy(dst, 0, outBuf, outPos, take); outPos += take;
                }
                p += len;
            }
            pos = (p + 0x7F) & ~0x7F;
        }
        if (outPos < raw) throw new InvalidDataException($"only 0x{outPos:X} of 0x{raw:X} bytes");
        return outBuf;
    }

    // ------------------------------------------------------------------ decoding -> RGBA8

    static byte[] Decode(byte[] d, int fmt, int w, int h, out bool normal)
    {
        normal = false;
        switch (fmt)
        {
            case 28: case 29: return Copy(d, w * h * 4); // R8G8B8A8
            case 87: case 91: return Swizzle(d, w, h, 2, 1, 0, 3); // B8G8R8A8
            case 88: case 93: return Swizzle(d, w, h, 2, 1, 0, -1); // B8G8R8X8
            case 61: case 63: return Grey(d, w, h); // R8
            case 71: case 72: return Blocks(d, w, h, 8, DecodeBc1);
            case 74: case 75: return Blocks(d, w, h, 16, DecodeBc2);
            case 77: case 78: return Blocks(d, w, h, 16, DecodeBc3);
            case 80: case 81: return Blocks(d, w, h, 8, DecodeBc4);
            case 83: case 84: normal = true; return Blocks(d, w, h, 16, DecodeBc5);
            case 98: case 99: return Blocks(d, w, h, 16, Bc7.Decode);
            case 95: case 96: return Bc6h.DecodeImage(d, w, h, fmt == 96);
        }
        return null;
    }

    // BO4 normal maps keep X/Y in red/green only - rebuild Z (blue) so BO3 gets a regular RGB normal map
    static void RebuildZ(byte[] rgba)
    {
        for (int i = 0; i < rgba.Length; i += 4)
        {
            double nx = rgba[i] / 127.5 - 1, ny = rgba[i + 1] / 127.5 - 1, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
            rgba[i + 2] = (byte)Math.Round((nz + 1) * 127.5); rgba[i + 3] = 255;
        }
    }

    static int MipSize(int fmt, int w, int h)
    {
        int bw = Math.Max(1, (w + 3) / 4), bh = Math.Max(1, (h + 3) / 4);
        switch (fmt)
        {
            case 71: case 72: case 80: case 81: return bw * bh * 8;
            case 74: case 75: case 77: case 78: case 83: case 84: case 98: case 99: case 95: case 96: return bw * bh * 16;
            case 28: case 29: case 87: case 88: case 91: case 93: return w * h * 4;
            case 61: case 63: return w * h;
        }
        return 0;
    }

    static byte[] Copy(byte[] d, int n) { var o = new byte[n]; Array.Copy(d, o, Math.Min(n, d.Length)); return o; }

    static byte[] Swizzle(byte[] d, int w, int h, int r, int g, int b, int a)
    {
        var o = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++) { o[i * 4] = d[i * 4 + r]; o[i * 4 + 1] = d[i * 4 + g]; o[i * 4 + 2] = d[i * 4 + b]; o[i * 4 + 3] = a < 0 ? (byte)255 : d[i * 4 + a]; }
        return o;
    }

    static byte[] Grey(byte[] d, int w, int h)
    {
        var o = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++) { o[i * 4] = o[i * 4 + 1] = o[i * 4 + 2] = d[i]; o[i * 4 + 3] = 255; }
        return o;
    }

    delegate void BlockDecoder(byte[] src, int off, byte[] px); // px = 16 * RGBA

    static byte[] Blocks(byte[] d, int w, int h, int blockSize, BlockDecoder dec)
    {
        var o = new byte[w * h * 4]; var px = new byte[64];
        int bw = Math.Max(1, (w + 3) / 4), bh = Math.Max(1, (h + 3) / 4);
        for (int by = 0; by < bh; by++)
            for (int bx = 0; bx < bw; bx++)
            {
                int off = (by * bw + bx) * blockSize;
                if (off + blockSize > d.Length) return o;
                dec(d, off, px);
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                    {
                        int X = bx * 4 + x, Y = by * 4 + y;
                        if (X >= w || Y >= h) continue;
                        Array.Copy(px, (y * 4 + x) * 4, o, (Y * w + X) * 4, 4);
                    }
            }
        return o;
    }

    static void Rgb565(int c, out int r, out int g, out int b)
    {
        r = ((c >> 11) & 31) * 255 / 31; g = ((c >> 5) & 63) * 255 / 63; b = (c & 31) * 255 / 31;
    }

    static void ColorBlock(byte[] s, int off, byte[] px, bool forceFour)
    {
        int c0 = s[off] | s[off + 1] << 8, c1 = s[off + 2] | s[off + 3] << 8;
        Rgb565(c0, out int r0, out int g0, out int b0); Rgb565(c1, out int r1, out int g1, out int b1);
        var pal = new int[16];
        pal[0] = r0; pal[1] = g0; pal[2] = b0; pal[3] = 255; pal[4] = r1; pal[5] = g1; pal[6] = b1; pal[7] = 255;
        if (c0 > c1 || forceFour)
        {
            pal[8] = (2 * r0 + r1) / 3; pal[9] = (2 * g0 + g1) / 3; pal[10] = (2 * b0 + b1) / 3; pal[11] = 255;
            pal[12] = (r0 + 2 * r1) / 3; pal[13] = (g0 + 2 * g1) / 3; pal[14] = (b0 + 2 * b1) / 3; pal[15] = 255;
        }
        else { pal[8] = (r0 + r1) / 2; pal[9] = (g0 + g1) / 2; pal[10] = (b0 + b1) / 2; pal[11] = 255; pal[15] = 0; }
        uint idx = BitConverter.ToUInt32(s, off + 4);
        for (int i = 0; i < 16; i++) { int k = (int)((idx >> (i * 2)) & 3) * 4; px[i * 4] = (byte)pal[k]; px[i * 4 + 1] = (byte)pal[k + 1]; px[i * 4 + 2] = (byte)pal[k + 2]; px[i * 4 + 3] = (byte)pal[k + 3]; }
    }

    static void DecodeBc1(byte[] s, int off, byte[] px) { ColorBlock(s, off, px, false); }

    static void DecodeBc2(byte[] s, int off, byte[] px)
    {
        ColorBlock(s, off + 8, px, true);
        for (int i = 0; i < 16; i++) { int a = (s[off + i / 2] >> ((i & 1) * 4)) & 15; px[i * 4 + 3] = (byte)(a * 17); }
    }

    static void AlphaBlock(byte[] s, int off, byte[] outv) // 16 values
    {
        int a0 = s[off], a1 = s[off + 1];
        var pal = new int[8]; pal[0] = a0; pal[1] = a1;
        if (a0 > a1) for (int i = 1; i < 7; i++) pal[i + 1] = ((7 - i) * a0 + i * a1) / 7;
        else { for (int i = 1; i < 5; i++) pal[i + 1] = ((5 - i) * a0 + i * a1) / 5; pal[6] = 0; pal[7] = 255; }
        ulong bits = 0; for (int i = 0; i < 6; i++) bits |= (ulong)s[off + 2 + i] << (8 * i);
        for (int i = 0; i < 16; i++) outv[i] = (byte)pal[(bits >> (3 * i)) & 7];
    }

    static void DecodeBc3(byte[] s, int off, byte[] px)
    {
        ColorBlock(s, off + 8, px, true);
        var a = new byte[16]; AlphaBlock(s, off, a);
        for (int i = 0; i < 16; i++) px[i * 4 + 3] = a[i];
    }

    static void DecodeBc4(byte[] s, int off, byte[] px)
    {
        var a = new byte[16]; AlphaBlock(s, off, a);
        for (int i = 0; i < 16; i++) { px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = a[i]; px[i * 4 + 3] = 255; }
    }

    // Two-channel normal map: X/Y stored, Z rebuilt so BO3 gets a normal RGB normal map
    static void DecodeBc5(byte[] s, int off, byte[] px)
    {
        var x = new byte[16]; var y = new byte[16]; AlphaBlock(s, off, x); AlphaBlock(s, off + 8, y);
        for (int i = 0; i < 16; i++)
        {
            double nx = x[i] / 127.5 - 1, ny = y[i] / 127.5 - 1, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
            px[i * 4] = x[i]; px[i * 4 + 1] = y[i]; px[i * 4 + 2] = (byte)Math.Round((nz + 1) * 127.5); px[i * 4 + 3] = 255;
        }
    }

    // ------------------------------------------------------------------ PNG

    static void WritePng(string path, byte[] rgba, int w, int h)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true))
            for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgba, y * w * 4, w * 4); }
        using var f = File.Create(path);
        f.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        Be(ihdr, 0, w); Be(ihdr, 4, h); ihdr[8] = 8; ihdr[9] = 6; // 8-bit RGBA
        Chunk(f, "IHDR", ihdr); Chunk(f, "IDAT", ms.ToArray()); Chunk(f, "IEND", new byte[0]);
    }

    static void Be(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    static void Chunk(Stream f, string type, byte[] data)
    {
        var len = new byte[4]; Be(len, 0, data.Length); f.Write(len);
        var t = System.Text.Encoding.ASCII.GetBytes(type); f.Write(t); f.Write(data);
        uint crc = Crc(Crc(0xFFFFFFFF, t), data) ^ 0xFFFFFFFF;
        var c = new byte[4]; Be(c, 0, (int)crc); f.Write(c);
    }

    static uint[] crcTable;
    static uint Crc(uint c, byte[] d)
    {
        if (crcTable == null) { crcTable = new uint[256]; for (uint n = 0; n < 256; n++) { uint k = n; for (int i = 0; i < 8; i++) k = (k & 1) != 0 ? 0xEDB88320 ^ (k >> 1) : k >> 1; crcTable[n] = k; } }
        foreach (var b in d) c = crcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return c;
    }
}

// BC7 decoder (spec: DirectX BC7 format, modes 0-7)
static class Bc7
{
    static readonly int[] Subsets = { 3, 2, 3, 2, 1, 1, 1, 2 };
    static readonly int[] PartBits = { 4, 6, 6, 6, 0, 0, 0, 6 };
    static readonly int[] RotBits = { 0, 0, 0, 0, 2, 2, 0, 0 };
    static readonly int[] IdxSelBits = { 0, 0, 0, 0, 1, 0, 0, 0 };
    static readonly int[] ColorBits = { 4, 6, 5, 7, 5, 7, 7, 5 };
    static readonly int[] AlphaBits = { 0, 0, 0, 0, 6, 8, 7, 5 };
    static readonly int[] EpPBits = { 1, 0, 0, 1, 0, 0, 1, 1 };
    static readonly int[] SharedPBits = { 0, 1, 0, 0, 0, 0, 0, 0 };
    static readonly int[] IdxBits = { 3, 3, 2, 2, 2, 2, 4, 2 };
    static readonly int[] Idx2Bits = { 0, 0, 0, 0, 3, 2, 0, 0 };

    static readonly int[] W2 = { 0, 21, 43, 64 };
    static readonly int[] W3 = { 0, 9, 18, 27, 37, 46, 55, 64 };
    static readonly int[] W4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

    internal static readonly uint[] P2 = {
        0xCCCC,0x8888,0xEEEE,0xECC8,0xC880,0xFEEC,0xFEC8,0xEC80,0xC800,0xFFEC,0xFE80,0xE800,0xFFE8,0xFF00,0xFFF0,0xF000,
        0xF710,0x008E,0x7100,0x08CE,0x008C,0x7310,0x3100,0x8CCE,0x088C,0x3110,0x6666,0x366C,0x17E8,0x0FF0,0x718E,0x399C,
        0xAAAA,0xF0F0,0x5A5A,0x33CC,0x3C3C,0x55AA,0x9696,0xA55A,0x73CE,0x13C8,0x324C,0x3BDC,0x6996,0xC33C,0x9966,0x0660,
        0x0272,0x04E4,0x4E40,0x2720,0xC936,0x936C,0x39C6,0x639C,0x9336,0x9CC6,0x817E,0xE718,0xCCF0,0x0FCC,0x7744,0xEE22 };

    static readonly byte[] P3 = {
        0,0,1,1,0,0,1,1,0,2,2,1,2,2,2,2, 0,0,0,1,0,0,1,1,2,2,1,1,2,2,2,1, 0,0,0,0,2,0,0,1,2,2,1,1,2,2,1,1, 0,2,2,2,0,0,2,2,0,0,1,1,0,1,1,1,
        0,0,0,0,0,0,0,0,1,1,2,2,1,1,2,2, 0,0,1,1,0,0,1,1,0,0,2,2,0,0,2,2, 0,0,2,2,0,0,2,2,1,1,1,1,1,1,1,1, 0,0,1,1,0,0,1,1,2,2,1,1,2,2,1,1,
        0,0,0,0,0,0,0,0,1,1,1,1,2,2,2,2, 0,0,0,0,1,1,1,1,1,1,1,1,2,2,2,2, 0,0,0,0,1,1,1,1,2,2,2,2,2,2,2,2, 0,0,1,2,0,0,1,2,0,0,1,2,0,0,1,2,
        0,1,1,2,0,1,1,2,0,1,1,2,0,1,1,2, 0,1,2,2,0,1,2,2,0,1,2,2,0,1,2,2, 0,0,1,1,0,1,1,2,1,1,2,2,1,2,2,2, 0,0,1,1,2,0,0,1,2,2,0,0,2,2,2,0,
        0,0,0,1,0,0,1,1,0,1,1,2,1,1,2,2, 0,1,1,1,0,0,1,1,2,0,0,1,2,2,0,0, 0,0,0,0,1,1,2,2,1,1,2,2,1,1,2,2, 0,0,2,2,0,0,2,2,0,0,2,2,1,1,1,1,
        0,1,1,1,0,1,1,1,0,2,2,2,0,2,2,2, 0,0,0,1,0,0,0,1,2,2,2,1,2,2,2,1, 0,0,0,0,0,0,1,1,0,1,2,2,0,1,2,2, 0,0,0,0,1,1,0,0,2,2,1,0,2,2,1,0,
        0,1,2,2,0,1,2,2,0,0,1,1,0,0,0,0, 0,0,1,2,0,0,1,2,1,1,2,2,2,2,2,2, 0,1,1,0,1,2,2,1,1,2,2,1,0,1,1,0, 0,0,0,0,0,1,1,0,1,2,2,1,1,2,2,1,
        0,0,2,2,1,1,0,2,1,1,0,2,0,0,2,2, 0,1,1,0,0,1,1,0,2,0,0,2,2,2,2,2, 0,0,1,1,0,1,2,2,0,1,2,2,0,0,1,1, 0,0,0,0,2,0,0,0,2,2,1,1,2,2,2,1,
        0,0,0,0,0,0,0,2,1,1,2,2,1,2,2,2, 0,2,2,2,0,0,2,2,0,0,1,2,0,0,1,1, 0,0,1,1,0,0,1,2,0,0,2,2,0,2,2,2, 0,1,2,0,0,1,2,0,0,1,2,0,0,1,2,0,
        0,0,0,0,1,1,1,1,2,2,2,2,0,0,0,0, 0,1,2,0,1,2,0,1,2,0,1,2,0,1,2,0, 0,1,2,0,2,0,1,2,1,2,0,1,0,1,2,0, 0,0,1,1,2,2,0,0,1,1,2,2,0,0,1,1,
        0,0,1,1,1,1,2,2,2,2,0,0,0,0,1,1, 0,1,0,1,0,1,0,1,2,2,2,2,2,2,2,2, 0,0,0,0,0,0,0,0,2,1,2,1,2,1,2,1, 0,0,2,2,1,1,2,2,0,0,2,2,1,1,2,2,
        0,0,2,2,0,0,1,1,0,0,2,2,0,0,1,1, 0,2,2,0,1,2,2,1,0,2,2,0,1,2,2,1, 0,1,0,1,2,2,2,2,2,2,2,2,0,1,0,1, 0,0,0,0,2,1,2,1,2,1,2,1,2,1,2,1,
        0,1,0,1,0,1,0,1,0,1,0,1,2,2,2,2, 0,2,2,2,0,1,1,1,0,2,2,2,0,1,1,1, 0,0,0,2,1,1,1,2,0,0,0,2,1,1,1,2, 0,0,0,0,2,1,1,2,2,1,1,2,2,1,1,2,
        0,2,2,2,0,1,1,1,0,1,1,1,0,2,2,2, 0,0,0,2,1,1,1,2,1,1,1,2,0,0,0,2, 0,1,1,0,0,1,1,0,0,1,1,0,2,2,2,2, 0,0,0,0,0,0,0,0,2,1,1,2,2,1,1,2,
        0,1,1,0,0,1,1,0,2,2,2,2,2,2,2,2, 0,0,2,2,0,0,1,1,0,0,1,1,0,0,2,2, 0,0,2,2,1,1,2,2,1,1,2,2,0,0,2,2, 0,0,0,0,0,0,0,0,0,0,0,0,2,1,1,2,
        0,0,0,2,0,0,0,1,0,0,0,2,0,0,0,1, 0,2,2,2,1,2,2,2,0,2,2,2,1,2,2,2, 0,1,0,1,2,2,2,2,2,2,2,2,2,2,2,2, 0,1,1,1,2,0,1,1,2,2,0,1,2,2,2,0 };

    internal static readonly byte[] Anchor2 = {
        15,15,15,15,15,15,15,15,15,15,15,15,15,15,15,15, 15,2,8,2,2,8,8,15,2,8,2,2,8,8,2,2,
        15,15,6,8,2,8,15,15,2,8,2,2,2,15,15,6, 6,2,6,8,15,15,2,2,15,15,15,15,15,2,2,15 };
    static readonly byte[] Anchor3a = {
        3,3,15,15,8,3,15,15,8,8,6,6,6,5,3,3, 3,3,8,15,3,3,6,10,5,8,8,6,8,5,15,15,
        8,15,3,5,6,10,8,15,15,3,15,5,15,15,15,15, 3,15,5,5,5,8,5,10,5,10,8,13,15,12,3,3 };
    static readonly byte[] Anchor3b = {
        15,8,8,3,15,15,3,8,15,15,15,15,15,15,15,8, 15,8,15,3,15,8,15,8,3,15,6,10,15,15,10,8,
        15,3,15,10,10,8,9,10,6,15,8,15,3,6,6,8, 15,3,15,15,15,15,15,15,15,15,15,15,3,15,15,8 };

    sealed class Bits
    {
        readonly byte[] b; readonly int o; int pos;
        public Bits(byte[] b, int o) { this.b = b; this.o = o; }
        public int Read(int n) { int v = 0; for (int i = 0; i < n; i++, pos++) v |= ((b[o + (pos >> 3)] >> (pos & 7)) & 1) << i; return v; }
    }

    public static void Decode(byte[] s, int off, byte[] px)
    {
        int mode = 0; while (mode < 8 && ((s[off] >> mode) & 1) == 0) mode++;
        if (mode == 8) { Array.Clear(px, 0, 64); return; }
        var bits = new Bits(s, off); bits.Read(mode + 1);
        int ns = Subsets[mode], part = bits.Read(PartBits[mode]), rot = bits.Read(RotBits[mode]), isel = bits.Read(IdxSelBits[mode]);
        int cb = ColorBits[mode], ab = AlphaBits[mode];
        var ep = new int[6, 4];
        for (int c = 0; c < 3; c++) for (int e = 0; e < ns * 2; e++) ep[e, c] = bits.Read(cb);
        for (int e = 0; e < ns * 2; e++) ep[e, 3] = ab > 0 ? bits.Read(ab) : 255;
        int pb = 0;
        if (EpPBits[mode] != 0)
        {
            for (int e = 0; e < ns * 2; e++) { int p = bits.Read(1); for (int c = 0; c < (ab > 0 ? 4 : 3); c++) ep[e, c] = (ep[e, c] << 1) | p; }
            pb = 1;
        }
        else if (SharedPBits[mode] != 0)
        {
            for (int sub = 0; sub < ns; sub++) { int p = bits.Read(1); for (int e = sub * 2; e < sub * 2 + 2; e++) for (int c = 0; c < 3; c++) ep[e, c] = (ep[e, c] << 1) | p; }
            pb = 1;
        }
        int cbits = cb + pb, abits = ab > 0 ? ab + (EpPBits[mode] != 0 ? 1 : 0) : 0;
        for (int e = 0; e < ns * 2; e++)
        {
            for (int c = 0; c < 3; c++) ep[e, c] = Expand(ep[e, c], cbits);
            ep[e, 3] = ab > 0 ? Expand(ep[e, 3], abits) : 255;
        }

        int ib = IdxBits[mode], ib2 = Idx2Bits[mode];
        var idx = new int[16]; var idx2 = new int[16];
        for (int i = 0; i < 16; i++) idx[i] = bits.Read(IsAnchor(ns, part, i) ? ib - 1 : ib);
        if (ib2 > 0) for (int i = 0; i < 16; i++) idx2[i] = bits.Read(i == 0 ? ib2 - 1 : ib2);

        for (int i = 0; i < 16; i++)
        {
            int sub = ns == 1 ? 0 : ns == 2 ? (int)((P2[part] >> i) & 1) : P3[part * 16 + i];
            int e0 = sub * 2, e1 = sub * 2 + 1;
            int cIdx, cBits, aIdx, aBits;
            if (ib2 == 0) { cIdx = aIdx = idx[i]; cBits = aBits = ib; }
            else if (isel == 0) { cIdx = idx[i]; cBits = ib; aIdx = idx2[i]; aBits = ib2; }
            else { cIdx = idx2[i]; cBits = ib2; aIdx = idx[i]; aBits = ib; }
            int r = Interp(ep[e0, 0], ep[e1, 0], cIdx, cBits), g = Interp(ep[e0, 1], ep[e1, 1], cIdx, cBits), b = Interp(ep[e0, 2], ep[e1, 2], cIdx, cBits);
            int a = Interp(ep[e0, 3], ep[e1, 3], aIdx, aBits);
            switch (rot) { case 1: (a, r) = (r, a); break; case 2: (a, g) = (g, a); break; case 3: (a, b) = (b, a); break; }
            px[i * 4] = (byte)r; px[i * 4 + 1] = (byte)g; px[i * 4 + 2] = (byte)b; px[i * 4 + 3] = (byte)a;
        }
    }

    static bool IsAnchor(int ns, int part, int i)
    {
        if (i == 0) return true;
        if (ns == 2) return i == Anchor2[part];
        if (ns == 3) return i == Anchor3a[part] || i == Anchor3b[part];
        return false;
    }

    static int Expand(int v, int bits) { v <<= 8 - bits; return v | (v >> bits); }

    static int Interp(int e0, int e1, int i, int bits)
    {
        int w = bits == 2 ? W2[i] : bits == 3 ? W3[i] : W4[i];
        return ((64 - w) * e0 + w * e1 + 32) >> 6;
    }
}

// BC6H decoder (DXGI 95 UF16 / 96 SF16), spec: DirectX BC6H format. HDR: the image is scaled to its peak and written as
// sRGB 8-bit; the peak is kept in LastPeak so the material can carry it as its intensity.
static class Bc6h
{
    public static double LastPeak;

    // per mode: mode value (2 or 5 bits), endpoint field layout after the mode bits, base bits, delta bits r/g/b,
    // transformed (deltas), regions
    sealed class Mode { public int Value, ModeBits, Base, Dr, Dg, Db, Regions; public bool Transformed; public (int ep, int bit)[] Fields; }
    static readonly Mode[] Modes = Build();

    static Mode[] Build()
    {
        var specs = new (int value, int modeBits, int bas, int dr, int dg, int db, bool tr, int reg, string layout)[]
        {
            (0x00, 2, 10, 5, 5, 5, true, 2, "g2[4] b2[4] b3[4] r0[9:0] g0[9:0] b0[9:0] r1[4:0] g3[4] g2[3:0] g1[4:0] b3[0] g3[3:0] b1[4:0] b3[1] b2[3:0] r2[4:0] b3[2] r3[4:0] b3[3]"),
            (0x01, 2, 7, 6, 6, 6, true, 2, "g2[5] g3[4] g3[5] r0[6:0] b3[0] b3[1] b2[4] g0[6:0] b2[5] b3[2] g2[4] b0[6:0] b3[3] b3[5] b3[4] r1[5:0] g2[3:0] g1[5:0] g3[3:0] b1[5:0] b2[3:0] r2[5:0] r3[5:0]"),
            (0x02, 5, 11, 5, 4, 4, true, 2, "r0[9:0] g0[9:0] b0[9:0] r1[4:0] r0[10] g2[3:0] g1[3:0] g0[10] b3[0] g3[3:0] b1[3:0] b0[10] b3[1] b2[3:0] r2[4:0] b3[2] r3[4:0] b3[3]"),
            (0x06, 5, 11, 4, 5, 4, true, 2, "r0[9:0] g0[9:0] b0[9:0] r1[3:0] r0[10] g3[4] g2[3:0] g1[4:0] g0[10] g3[3:0] b1[3:0] b0[10] b3[1] b2[3:0] r2[3:0] b3[0] b3[2] r3[3:0] g2[4] b3[3]"),
            (0x0A, 5, 11, 4, 4, 5, true, 2, "r0[9:0] g0[9:0] b0[9:0] r1[3:0] r0[10] b2[4] g2[3:0] g1[3:0] g0[10] b3[0] g3[3:0] b1[4:0] b0[10] b2[3:0] r2[3:0] b3[1] b3[2] r3[3:0] b3[4] b3[3]"),
            (0x0E, 5, 9, 5, 5, 5, true, 2, "r0[8:0] b2[4] g0[8:0] g2[4] b0[8:0] b3[4] r1[4:0] g3[4] g2[3:0] g1[4:0] b3[0] g3[3:0] b1[4:0] b3[1] b2[3:0] r2[4:0] b3[2] r3[4:0] b3[3]"),
            (0x12, 5, 8, 6, 5, 5, true, 2, "r0[7:0] g3[4] b2[4] g0[7:0] b3[2] g2[4] b0[7:0] b3[3] b3[4] r1[5:0] g2[3:0] g1[4:0] b3[0] g3[3:0] b1[4:0] b3[1] b2[3:0] r2[5:0] r3[5:0]"),
            (0x16, 5, 8, 5, 6, 5, true, 2, "r0[7:0] b3[0] b2[4] g0[7:0] g2[5] g2[4] b0[7:0] g3[5] b3[4] r1[4:0] g3[4] g2[3:0] g1[5:0] g3[3:0] b1[4:0] b3[1] b2[3:0] r2[4:0] b3[2] r3[4:0] b3[3]"),
            (0x1A, 5, 8, 5, 5, 6, true, 2, "r0[7:0] b3[1] b2[4] g0[7:0] b2[5] g2[4] b0[7:0] b3[5] b3[4] r1[4:0] g3[4] g2[3:0] g1[4:0] b3[0] g3[3:0] b1[5:0] b2[3:0] r2[4:0] b3[2] r3[4:0] b3[3]"),
            (0x1E, 5, 6, 6, 6, 6, false, 2, "r0[5:0] g3[4] b3[0] b3[1] b2[4] g0[5:0] g2[5] b2[5] b3[2] g2[4] b0[5:0] g3[5] b3[3] b3[5] b3[4] r1[5:0] g2[3:0] g1[5:0] g3[3:0] b1[5:0] b2[3:0] r2[5:0] r3[5:0]"),
            (0x03, 5, 10, 10, 10, 10, false, 1, "r0[9:0] g0[9:0] b0[9:0] r1[9:0] g1[9:0] b1[9:0]"),
            (0x07, 5, 11, 9, 9, 9, true, 1, "r0[9:0] g0[9:0] b0[9:0] r1[8:0] r0[10] g1[8:0] g0[10] b1[8:0] b0[10]"),
            (0x0B, 5, 12, 8, 8, 8, true, 1, "r0[9:0] g0[9:0] b0[9:0] r1[7:0] r0[10:11] g1[7:0] g0[10:11] b1[7:0] b0[10:11]"),
            (0x0F, 5, 16, 4, 4, 4, true, 1, "r0[9:0] g0[9:0] b0[9:0] r1[3:0] r0[10:15] g1[3:0] g0[10:15] b1[3:0] b0[10:15]"),
        };
        var list = new List<Mode>();
        foreach (var s in specs)
        {
            var fields = new List<(int, int)>();
            foreach (var tok in s.layout.Split(' '))
            {
                // "g2[4]", "r0[9:0]" (bits 0..9 in read order), "r0[10:15]" (reversed: 15 down to 10)
                int comp = "rgb".IndexOf(tok[0]), e = tok[1] - '0', ep = e * 3 + comp;
                var range = tok.Substring(3, tok.Length - 4).Split(':');
                int a = int.Parse(range[0]), b = range.Length > 1 ? int.Parse(range[1]) : a;
                if (a >= b) for (int bit = b; bit <= a; bit++) fields.Add((ep, bit));
                else for (int bit = b; bit >= a; bit--) fields.Add((ep, bit));
            }
            list.Add(new Mode { Value = s.value, ModeBits = s.modeBits, Base = s.bas, Dr = s.dr, Dg = s.dg, Db = s.db, Transformed = s.tr, Regions = s.reg, Fields = fields.ToArray() });
        }
        return list.ToArray();
    }

    static readonly int[] W3 = { 0, 9, 18, 27, 37, 46, 55, 64 };
    static readonly int[] W4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

    static int Bit(byte[] s, int off, int pos) { return (s[off + (pos >> 3)] >> (pos & 7)) & 1; }
    static int Read(byte[] s, int off, ref int pos, int n) { int v = 0; for (int i = 0; i < n; i++) v |= Bit(s, off, pos++) << i; return v; }
    static int SignExtend(int v, int bits) { int m = 1 << (bits - 1); return (v ^ m) - m; }

    static int Unquantize(int c, int bits, bool signed)
    {
        if (!signed)
        {
            if (bits >= 15) return c;
            if (c == 0) return 0;
            if (c == (1 << bits) - 1) return 0xFFFF;
            return ((c << 16) + 0x8000) >> bits;
        }
        if (bits >= 16) return c;
        bool neg = c < 0; if (neg) c = -c;
        int u = c == 0 ? 0 : c >= (1 << (bits - 1)) - 1 ? 0x7FFF : ((c << 15) + 0x4000) >> (bits - 1);
        return neg ? -u : u;
    }

    // one 4x4 block -> 16 RGB floats
    static void DecodeBlock(byte[] s, int off, float[] outv, bool signed)
    {
        int pos = 0;
        int v = Read(s, off, ref pos, 2);
        Mode mode = null;
        if (v < 2) mode = Modes[v];
        else { v |= Read(s, off, ref pos, 3) << 2; foreach (var m in Modes) if (m.ModeBits == 5 && m.Value == v) { mode = m; break; } }
        if (mode == null) { Array.Clear(outv, 0, 48); return; }
        var ep = new int[12];
        foreach (var fld in mode.Fields) ep[fld.ep] |= Bit(s, off, pos++) << fld.bit;
        int nEp = mode.Regions * 2;
        int[] dbits = { mode.Dr, mode.Dg, mode.Db };
        if (signed) for (int c = 0; c < 3; c++) ep[c] = SignExtend(ep[c], mode.Base);
        if (mode.Transformed)
        {
            for (int e = 1; e < nEp; e++) for (int c = 0; c < 3; c++)
            {
                int d = SignExtend(ep[e * 3 + c], dbits[c]);
                int val = (ep[c] + d) & ((1 << mode.Base) - 1);
                ep[e * 3 + c] = signed ? SignExtend(val, mode.Base) : val;
            }
        }
        else if (signed) for (int e = 1; e < nEp; e++) for (int c = 0; c < 3; c++) ep[e * 3 + c] = SignExtend(ep[e * 3 + c], mode.Base);
        for (int i = 0; i < nEp * 3; i++) ep[i] = Unquantize(ep[i], mode.Base, signed);

        int part = mode.Regions == 2 ? Read(s, off, ref pos, 5) : 0;
        int ib = mode.Regions == 2 ? 3 : 4;
        for (int i = 0; i < 16; i++)
        {
            bool anchor = i == 0 || (mode.Regions == 2 && i == Bc7.Anchor2[part]);
            int idx = Read(s, off, ref pos, anchor ? ib - 1 : ib);
            int sub = mode.Regions == 2 ? (int)((Bc7.P2[part] >> i) & 1) : 0;
            int w = ib == 3 ? W3[idx] : W4[idx];
            for (int c = 0; c < 3; c++)
            {
                int e0 = ep[sub * 6 + c], e1 = ep[sub * 6 + 3 + c];
                int interp = ((64 - w) * e0 + w * e1 + 32) >> 6;
                int h;
                if (!signed) h = (interp * 31) >> 6;
                else { h = interp < 0 ? -(((-interp) * 31) >> 5) : (interp * 31) >> 5; h = h < 0 ? (0x8000 | -h) : h; }
                outv[i * 3 + c] = (float)BitConverter.UInt16BitsToHalf((ushort)h);
            }
        }
    }

    public static byte[] DecodeImage(byte[] d, int w, int h, bool signed)
    {
        var rgb = new float[w * h * 3]; var blk = new float[48];
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        for (int by = 0; by < bh; by++)
            for (int bx = 0; bx < bw; bx++)
            {
                int off = (by * bw + bx) * 16; if (off + 16 > d.Length) continue;
                DecodeBlock(d, off, blk, signed);
                for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                {
                    int X = bx * 4 + x, Y = by * 4 + y; if (X >= w || Y >= h) continue;
                    for (int c = 0; c < 3; c++) rgb[(Y * w + X) * 3 + c] = Math.Max(0, blk[(y * 4 + x) * 3 + c]);
                }
            }
        // white point: the 99.5th percentile of lit pixels (a few blown-out cores would otherwise leave the rest black)
        var lit = new List<float>();
        for (int i = 0; i < w * h; i++) { float m = Math.Max(rgb[i * 3], Math.Max(rgb[i * 3 + 1], rgb[i * 3 + 2])); if (m > 1e-3f && !float.IsInfinity(m) && !float.IsNaN(m)) lit.Add(m); }
        lit.Sort();
        double peak = lit.Count == 0 ? 0 : lit[Math.Min(lit.Count - 1, (int)(lit.Count * 0.995))];
        LastPeak = peak;
        var o = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            for (int c = 0; c < 3; c++)
            {
                double v = peak > 0 ? Math.Min(1, rgb[i * 3 + c] / peak) : 0;
                v = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; // linear -> sRGB
                o[i * 4 + c] = (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));
            }
            o[i * 4 + 3] = 255;
        }
        return o;
    }
}
