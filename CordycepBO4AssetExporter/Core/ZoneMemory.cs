using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Zone images on disk (tools\wolffzones.exe wrote them), read at the addresses their pointers use: each fast file has its
    /// own fixed range. They're memory mapped, so they cost page cache, not the exporter's own memory.
    /// </summary>
    public sealed class ZoneMemory : ProcessMemory
    {
        public const long FirstBase = 0x100000000000L;
        public const long Spacing = 0x400000000L; // 16 GB per fast file - the biggest are well under 1 GB

        public sealed class Zone
        {
            public string Name;
            public long Base, Size;
            public MemoryMappedFile File;
            public MemoryMappedViewAccessor View;
            public IntPtr Data;
            internal long[] StringAddresses;
        }

        readonly Dictionary<long, Zone> zones = new Dictionary<long, Zone>();

        public static long BaseOf(int index) { return FirstBase + index * Spacing; }

        public Zone Map(string name, string path, int index)
        {
            long size = new FileInfo(path).Length;
            var z = new Zone { Name = name, Base = BaseOf(index), Size = size };
            if (size > 0)
            {
                // a shared file mapping, written through: the asset links are pointed at the winning copies in place (WolffSource),
                // and whatever isn't being read can be dropped from memory
                z.File = MemoryMappedFile.CreateFromFile(path, FileMode.Open, null, size, MemoryMappedFileAccess.ReadWrite);
                z.View = z.File.CreateViewAccessor(0, size, MemoryMappedFileAccess.ReadWrite);
                z.Data = z.View.SafeMemoryMappedViewHandle.DangerousGetHandle() + (int)z.View.PointerOffset;
            }
            zones[index] = z;
            return z;
        }

        Zone Find(long address)
        {
            if (address < FirstBase) return null;
            Zone z;
            return zones.TryGetValue((address - FirstBase) / Spacing, out z) && address - z.Base < z.Size ? z : null;
        }

        /// <summary>Whether a value is an address in a loaded zone. (A runner's field in a zone holds its effect's name hash instead.)</summary>
        public bool IsAddress(long value) { return Find(value) != null; }

        public override byte[] Read(long address, int size)
        {
            var buffer = new byte[size];
            if (size == 0) return buffer;
            var z = Find(address);
            if (z == null) throw new InvalidOperationException(string.Format("Failed to read 0x{0:X} bytes at 0x{1:X}.", size, address));
            long at = address - z.Base;
            // Reads just past a zone's end (a fixed-size read near its last bytes) see zeros, the rest of a loader's block
            Marshal.Copy(new IntPtr(z.Data.ToInt64() + at), buffer, 0, (int)Math.Min(size, z.Size - at));
            return buffer;
        }

        // The script string a value in a zone's data names: it's that zone's own string table's slot, not a shared buffer's offset.
        // 0 if the slot is empty or it isn't an address in a zone. The table: i32 count at 0, the slots at 0x20 (8 bytes each,
        // -1 = its text follows, in order, after the slots).
        public long ScrStringAddress(long fieldAddress, int index)
        {
            var z = Find(fieldAddress);
            if (z == null || index < 0) return 0;
            var table = z.StringAddresses ?? (z.StringAddresses = ReadStringTable(z));
            return index < table.Length ? table[index] : 0;
        }

        static long[] ReadStringTable(Zone z)
        {
            if (z.Size < 0x20) return new long[0];
            int count = Marshal.ReadInt32(z.Data);
            if (count <= 0 || 0x20L + count * 8L > z.Size) return new long[0];
            var table = new long[count];
            long pos = 0x20 + count * 8L, data = z.Data.ToInt64();
            for (int i = 0; i < count; i++)
            {
                if (Marshal.ReadInt64(new IntPtr(data + 0x20 + i * 8L)) != -1) continue;
                table[i] = z.Base + pos;
                while (pos < z.Size && Marshal.ReadByte(new IntPtr(data + pos)) != 0) pos++;
                pos++;
            }
            return table;
        }

        public override void Dispose()
        {
            foreach (var z in zones.Values)
            {
                if (z.View != null) z.View.Dispose();
                if (z.File != null) z.File.Dispose();
            }
            zones.Clear();
        }
    }
}
