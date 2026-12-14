using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>Attaches to a running Cordycep.CLI and walks its asset pools.</summary>
    public sealed class Cordycep : IAssetSource
    {
        public string Description { get { return "pools @ 0x" + AssetPools.ToString("X"); } }

        // CordycepXAssetPool64: FirstXAsset, LastXAsset, LookupTable, HeaderMemory, Padding
        const int PoolSize = 0x28;
        // CordycepXAsset64: Header, Temp, Next, Previous
        const int NodeNext = 0x10;

        public ProcessMemory Memory { get; private set; }
        public string GameId { get; private set; }
        public long AssetPools { get; private set; }
        /// <summary>Cordycep's script string buffer (a ScrString is a byte offset into it), or 0 if the handler has none.</summary>
        public long Strings { get; private set; }
        public string ProcessPath { get; private set; }

        public static Cordycep Attach()
        {
            var process = Process.GetProcessesByName("Cordycep.CLI").FirstOrDefault();
            if (process == null)
                throw new InvalidOperationException("Cordycep.CLI is not running. Start it and load Black Ops 4 first.");

            return Attach(process);
        }

        /// <summary>Attaches to this Cordycep.CLI (e.g. the one CordycepLauncher started).</summary>
        public static Cordycep Attach(Process process)
        {
            string exe;
            try { exe = process.MainModule.FileName; }
            catch (System.ComponentModel.Win32Exception)
            {
                throw new InvalidOperationException("Cordycep is running as administrator, so the exporter can't read it. Run the exporter as administrator too, or start Cordycep normally.");
            }
            string handler = Path.Combine(Path.GetDirectoryName(exe), "Data", "CurrentHandler.csi");
            if (!File.Exists(handler))
                throw new InvalidOperationException("Cordycep is running but hasn't loaded a game yet (Data\\CurrentHandler.csi missing). Wait for it to load, then press Load again.");

            // CurrentHandler.json names the Cordycep that wrote the handler - a different pid means it's left over from an earlier run
            string json = Path.Combine(Path.GetDirectoryName(handler), "CurrentHandler.json");
            if (File.Exists(json))
            {
                var pid = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(json), "\"pid\"\\s*:\\s*(\\d+)");
                if (pid.Success && pid.Groups[1].Value != process.Id.ToString())
                    throw new InvalidOperationException("Cordycep is running but hasn't loaded a game yet (its handler is from an earlier run). Wait for it to load, then press Load again.");
            }

            byte[] csi = File.ReadAllBytes(handler);
            if (csi.Length < 16)
                throw new InvalidOperationException("Cordycep has no game loaded (CurrentHandler.csi is empty).");

            return new Cordycep
            {
                Memory = new ProcessMemory(process.Id),
                GameId = Encoding.ASCII.GetString(csi, 0, 8),
                AssetPools = BitConverter.ToInt64(csi, 8),
                Strings = csi.Length >= 0x18 ? BitConverter.ToInt64(csi, 0x10) : 0,
                ProcessPath = exe,
            };
        }

        /// <summary>Returns the header address of every asset in a pool.</summary>
        public List<long> GetAssetHeaders(int poolIndex)
        {
            var headers = new List<long>();
            long node = Memory.ReadInt64(AssetPools + (long)PoolSize * poolIndex);
            var seen = new HashSet<long>();
            while (node != 0 && seen.Add(node))
            {
                var n = new Block(Memory.Read(node, 0x20));
                if (n.Ptr(0) != 0) headers.Add(n.Ptr(0));
                node = n.Ptr(NodeNext);
            }
            return headers;
        }

        // CordycepXAsset64 goes on past the 4 fields above: +0x20 name hash, +0x28 type, +0x30 header size, ..., +0x58 the fast
        // file that loaded it (Cordycep's fast file record: +0x00 its name as an MSVC std::string - text inline when the
        // capacity at +0x18 is < 16, else a pointer - and +0x10 the length)
        const int NodeFastFile = 0x58;
        readonly Dictionary<long, string> fastFileNames = new Dictionary<long, string>();

        /// <summary>Every asset in a pool with the fast file (zone) Cordycep loaded it from ("" if unknown).</summary>
        public List<KeyValuePair<long, string>> GetAssetsWithZones(int poolIndex)
        {
            var list = new List<KeyValuePair<long, string>>();
            long node = Memory.ReadInt64(AssetPools + (long)PoolSize * poolIndex);
            var seen = new HashSet<long>();
            while (node != 0 && seen.Add(node))
            {
                var n = new Block(Memory.Read(node, 0x60));
                if (n.Ptr(0) != 0) list.Add(new KeyValuePair<long, string>(n.Ptr(0), FastFileName(n.Ptr(NodeFastFile))));
                node = n.Ptr(NodeNext);
            }
            return list;
        }

        string FastFileName(long record)
        {
            if (record == 0) return "";
            string name;
            if (fastFileNames.TryGetValue(record, out name)) return name;
            name = "";
            try
            {
                var r = new Block(Memory.Read(record, 0x20));
                long len = r.Ptr(0x10), cap = r.Ptr(0x18);
                if (len > 0 && len < 256)
                {
                    byte[] text = cap < 16 ? Memory.Read(record, (int)len) : Memory.Read(r.Ptr(0), (int)len);
                    name = Encoding.ASCII.GetString(text);
                }
            }
            catch (Exception) { }
            fastFileNames[record] = name;
            return name;
        }

        public void Dispose()
        {
            if (Memory != null) Memory.Dispose();
        }
    }
}
