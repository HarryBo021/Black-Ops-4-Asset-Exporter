using System;
using System.IO;
using System.Runtime.InteropServices;
using CascLib.NET;

// Fallback CASC reader. CascLib.NET throws on some installed BO4 files (zone\snd\all\zm_common.all.p.sabl, core_ui.all.p.sabl,
// zm_office.all.sabs, zm_mansion.en.sabs - 2026-11-22), so they were silently left out of the indexes and their sounds /
// images "weren't in any local bank". tools\bo4casc.dll (CascLib itself, the library wolffzones.exe links) reads them.
static class NativeCasc
{
    [DllImport("bo4casc.dll", CharSet = CharSet.Unicode)] static extern IntPtr nc_open(string dir);
    [DllImport("bo4casc.dll", CharSet = CharSet.Ansi)] static extern IntPtr nc_file(IntPtr storage, string name);
    [DllImport("bo4casc.dll")] static extern long nc_size(IntPtr file);
    [DllImport("bo4casc.dll")] static extern int nc_read(IntPtr file, long offset, byte[] buffer, int n);
    [DllImport("bo4casc.dll")] static extern void nc_close_file(IntPtr file);

    /// <summary>The game folder the fallback opens (set by each entry point).</summary>
    public static string Dir;
    static IntPtr storage;

    /// <summary>The file through CascLib.NET, or through CascLib when CascLib.NET can't open it.</summary>
    public static Stream OpenAny(CascStorage s, string name)
    {
        try { return s.OpenFile(name); }
        catch (Exception first)
        {
            try
            {
                if (storage == IntPtr.Zero && Dir != null) storage = nc_open(Dir);
                IntPtr f = storage == IntPtr.Zero ? IntPtr.Zero : nc_file(storage, name);
                if (f == IntPtr.Zero) throw first;
                return new FileStream_(f);
            }
            catch (DllNotFoundException) { throw first; }
        }
    }

    /// <summary>An index built by an older helper is rebuilt (a fixed reader can index more).</summary>
    public static bool IndexStale(string indexFile)
    {
        if (!File.Exists(indexFile)) return true;
        string me = typeof(NativeCasc).Assembly.Location;
        return me.Length > 0 && File.GetLastWriteTimeUtc(indexFile) < File.GetLastWriteTimeUtc(me);
    }

    sealed class FileStream_ : Stream
    {
        IntPtr f; readonly long len; long pos;
        public FileStream_(IntPtr file) { f = file; len = nc_size(file); }
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => len;
        public override long Position { get => pos; set => pos = value; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (pos >= len || count <= 0) return 0;
            count = (int)Math.Min(count, len - pos);
            byte[] tmp = offset == 0 ? buffer : new byte[count];
            int got = nc_read(f, pos, tmp, count);
            if (got < 0) throw new IOException("CascLib read failed");
            if (offset != 0) Array.Copy(tmp, 0, buffer, offset, got);
            pos += got;
            return got;
        }
        public override long Seek(long offset, SeekOrigin origin)
        {
            pos = origin == SeekOrigin.Begin ? offset : origin == SeekOrigin.Current ? pos + offset : len + offset;
            return pos;
        }
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (f != IntPtr.Zero) { nc_close_file(f); f = IntPtr.Zero; } base.Dispose(disposing); }
    }
}
