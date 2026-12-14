using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Reads the LZ4-compressed name databases shipped with Saluki (.cdb, "PNDB") and Greyhound (.wni, "WNI ").
    /// </summary>
    public static class NameDatabase
    {
        public static bool IsNameDatabase(string path)
        {
            try
            {
                using (var f = File.OpenRead(path))
                {
                    var magic = new byte[4];
                    if (f.Read(magic, 0, 4) != 4) return false;
                    string m = Encoding.ASCII.GetString(magic);
                    return m == "PNDB" || m == "WNI ";
                }
            }
            catch { return false; }
        }

        /// <summary>
        /// Returns (hash, name) pairs. Saluki's PNDB only stores names, so their hash is 0 (hash them yourself).
        /// Greyhound's WNI stores a hash with each name.
        /// </summary>
        public static List<KeyValuePair<long, string>> Read(string path)
        {
            var b = File.ReadAllBytes(path);
            var list = new List<KeyValuePair<long, string>>();
            string magic = Encoding.ASCII.GetString(b, 0, 4);

            if (magic == "WNI ")
            {
                // "WNI " u16 version, u32 count, u32 packed size, u32 unpacked size, LZ4 block of { u64 hash, cstring }
                int count = BitConverter.ToInt32(b, 6), packed = BitConverter.ToInt32(b, 10), unpacked = BitConverter.ToInt32(b, 14);
                var data = Lz4Block(b, 18, packed, unpacked);
                int p = 0;
                for (int i = 0; i < count && p + 8 <= data.Length; i++)
                {
                    long h = BitConverter.ToInt64(data, p); p += 8;
                    int e = p; while (e < data.Length && data[e] != 0) e++;
                    list.Add(new KeyValuePair<long, string>(h, Encoding.ASCII.GetString(data, p, e - p)));
                    p = e + 1;
                }
            }
            else if (magic == "PNDB")
            {
                // "PNDB" u32 count, u32 packed size, u32 unpacked size, LZ4 block of cstrings
                int count = BitConverter.ToInt32(b, 4), packed = BitConverter.ToInt32(b, 8), unpacked = BitConverter.ToInt32(b, 12);
                var data = Lz4Block(b, 16, packed, unpacked);
                int p = 0;
                for (int i = 0; i < count && p < data.Length; i++)
                {
                    int e = p; while (e < data.Length && data[e] != 0) e++;
                    list.Add(new KeyValuePair<long, string>(0, Encoding.ASCII.GetString(data, p, e - p)));
                    p = e + 1;
                }
            }
            return list;
        }

        /// <summary>Standard LZ4 block decompression.</summary>
        static byte[] Lz4Block(byte[] src, int start, int srcLen, int dstLen)
        {
            var dst = new byte[dstLen];
            int s = start, end = start + srcLen, d = 0;
            while (s < end)
            {
                int token = src[s++];
                int lit = token >> 4;
                if (lit == 15) { int x; do { x = src[s++]; lit += x; } while (x == 255); }
                Buffer.BlockCopy(src, s, dst, d, lit);
                s += lit; d += lit;
                if (s >= end) break;

                int off = src[s] | (src[s + 1] << 8);
                s += 2;
                int len = token & 15;
                if (len == 15) { int x; do { x = src[s++]; len += x; } while (x == 255); }
                len += 4;
                int m = d - off;
                for (int i = 0; i < len; i++) dst[d++] = dst[m + i];
            }
            return dst;
        }
    }
}
