using System;
using System.Runtime.InteropServices;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>Read-only access to another process's memory (or, ZoneMemory, to zone images on disk at the addresses their pointers use).</summary>
    public class ProcessMemory : IDisposable
    {
        const int PROCESS_VM_READ = 0x0010;
        const int PROCESS_QUERY_INFORMATION = 0x0400;

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, IntPtr size, out IntPtr read);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);

        IntPtr handle;

        protected ProcessMemory() { }

        public ProcessMemory(int pid)
        {
            handle = OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, false, pid);
            if (handle == IntPtr.Zero)
                throw new InvalidOperationException("Could not open Cordycep process (error " + Marshal.GetLastWin32Error() + ").");
        }

        public virtual byte[] Read(long address, int size)
        {
            var buffer = new byte[size];
            if (size == 0) return buffer;
            IntPtr read;
            if (address == 0 || !ReadProcessMemory(handle, new IntPtr(address), buffer, new IntPtr(size), out read) || read.ToInt64() != size)
                throw new InvalidOperationException(string.Format("Failed to read 0x{0:X} bytes at 0x{1:X}.", size, address));
            return buffer;
        }

        public long ReadInt64(long address) { return BitConverter.ToInt64(Read(address, 8), 0); }

        public virtual void Dispose()
        {
            if (handle != IntPtr.Zero) { CloseHandle(handle); handle = IntPtr.Zero; }
        }
    }

    /// <summary>A block of memory copied out of the target, read with struct offsets.</summary>
    public struct Block
    {
        readonly byte[] data;
        /// <summary>Where it was read from (0 if not known). Script strings in a zone image are numbered per zone, so reading one needs this.</summary>
        public readonly long Address;
        public Block(byte[] data, long address = 0) { this.data = data; Address = address; }
        public long Hash(int o) { return BitConverter.ToInt64(data, o) & 0x7FFFFFFFFFFFFFFFL; }
        public long Ptr(int o) { return BitConverter.ToInt64(data, o); }
        public int Int(int o) { return BitConverter.ToInt32(data, o); }
        public float Float(int o) { return BitConverter.ToSingle(data, o); }
        public bool Bool(int o) { return data[o] != 0; }
        public byte Byte(int o) { return data[o]; }
        public ushort UShort(int o) { return BitConverter.ToUInt16(data, o); }
        public uint UInt(int o) { return BitConverter.ToUInt32(data, o); }
        public byte[] Bytes(int o, int n) { var b = new byte[n]; Array.Copy(data, o, b, 0, n); return b; }
    }
}
