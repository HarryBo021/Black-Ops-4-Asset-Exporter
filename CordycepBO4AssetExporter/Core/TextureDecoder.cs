using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// In-app decoding for images whose pixels are resident in Cordycep's memory (most BO4 UI / 2D images aren't streamed
    /// from the xpaks, so tools\bo4images can't reach them). Same decoders as tools\bo4images (BC1-5, BC7, 8-bit RGBA / BGRA /
    /// R8); PNGs are written with System.Drawing. BC6H isn't here - HDR images are always streamed.
    /// </summary>
    public static class TextureDecoder
    {
        /// <summary>Bytes in the top mip of a DXGI format, or 0 if the format isn't supported.</summary>
        public static int MipSize(int fmt, int w, int h)
        {
            int bw = Math.Max(1, (w + 3) / 4), bh = Math.Max(1, (h + 3) / 4);
            switch (fmt)
            {
                case 71: case 72: case 80: case 81: return bw * bh * 8;
                case 74: case 75: case 77: case 78: case 83: case 84: case 98: case 99: return bw * bh * 16;
                case 28: case 29: case 87: case 88: case 91: case 93: return w * h * 4;
                case 61: case 63: return w * h;
            }
            return 0;
        }

        /// <summary>RGBA8 pixels, or null for an unsupported format.</summary>
        public static byte[] Decode(byte[] d, int fmt, int w, int h)
        {
            switch (fmt)
            {
                case 28: case 29: { var o = new byte[w * h * 4]; Array.Copy(d, o, Math.Min(o.Length, d.Length)); return o; } // R8G8B8A8
                case 87: case 91: return Swizzle(d, w, h, 2, 1, 0, 3); // B8G8R8A8
                case 88: case 93: return Swizzle(d, w, h, 2, 1, 0, -1); // B8G8R8X8
                case 61: case 63: return Grey(d, w, h); // R8
                case 71: case 72: return Blocks(d, w, h, 8, DecodeBc1);
                case 74: case 75: return Blocks(d, w, h, 16, DecodeBc2);
                case 77: case 78: return Blocks(d, w, h, 16, DecodeBc3);
                case 80: case 81: return Blocks(d, w, h, 8, DecodeBc4);
                case 83: case 84: return Blocks(d, w, h, 16, DecodeBc5);
                case 98: case 99: return Blocks(d, w, h, 16, Bc7Block.Decode);
            }
            return null;
        }

        /// <summary>BO4 normal maps keep X/Y only - rebuilds Z (blue) for BO3.</summary>
        public static void RebuildZ(byte[] rgba)
        {
            for (int i = 0; i < rgba.Length; i += 4)
            {
                double nx = rgba[i] / 127.5 - 1, ny = rgba[i + 1] / 127.5 - 1, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                rgba[i + 2] = (byte)Math.Round((nz + 1) * 127.5); rgba[i + 3] = 255;
            }
        }

        public static void SavePng(string path, byte[] rgba, int w, int h)
        {
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                var bgra = new byte[w * 4];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int s = (y * w + x) * 4;
                        bgra[x * 4] = rgba[s + 2]; bgra[x * 4 + 1] = rgba[s + 1]; bgra[x * 4 + 2] = rgba[s]; bgra[x * 4 + 3] = rgba[s + 3];
                    }
                    Marshal.Copy(bgra, 0, data.Scan0 + y * data.Stride, w * 4);
                }
                bmp.UnlockBits(data);
                bmp.Save(path, ImageFormat.Png);
            }
        }

        static byte[] Swizzle(byte[] d, int w, int h, int r, int g, int b, int a)
        {
            var o = new byte[w * h * 4];
            for (int i = 0; i < w * h && i * 4 + 3 < d.Length; i++) { o[i * 4] = d[i * 4 + r]; o[i * 4 + 1] = d[i * 4 + g]; o[i * 4 + 2] = d[i * 4 + b]; o[i * 4 + 3] = a < 0 ? (byte)255 : d[i * 4 + a]; }
            return o;
        }

        static byte[] Grey(byte[] d, int w, int h)
        {
            var o = new byte[w * h * 4];
            for (int i = 0; i < w * h && i < d.Length; i++) { o[i * 4] = o[i * 4 + 1] = o[i * 4 + 2] = d[i]; o[i * 4 + 3] = 255; }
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
            int r0, g0, b0, r1, g1, b1; Rgb565(c0, out r0, out g0, out b0); Rgb565(c1, out r1, out g1, out b1);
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

        static void AlphaBlock(byte[] s, int off, byte[] outv)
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

        static void DecodeBc5(byte[] s, int off, byte[] px)
        {
            var x = new byte[16]; var y = new byte[16]; AlphaBlock(s, off, x); AlphaBlock(s, off + 8, y);
            for (int i = 0; i < 16; i++)
            {
                double nx = x[i] / 127.5 - 1, ny = y[i] / 127.5 - 1, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                px[i * 4] = x[i]; px[i * 4 + 1] = y[i]; px[i * 4 + 2] = (byte)Math.Round((nz + 1) * 127.5); px[i * 4 + 3] = 255;
            }
        }

        // BC7 (DirectX BC7, modes 0-7) - the same decoder as tools\bo4images
        static class Bc7Block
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

            static readonly uint[] P2 = {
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

            static readonly byte[] Anchor2 = {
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
                    int a = Interp(ep[e0, 3], ep[e1, 3], aIdx, aBits), t;
                    switch (rot) { case 1: t = a; a = r; r = t; break; case 2: t = a; a = g; g = t; break; case 3: t = a; a = b; b = t; break; }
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
    }
}
