using System;
using System.Collections.Generic;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>Where the exporter reads BO4's assets from: a running Cordycep, or zone images made with Wolff.</summary>
    public interface IAssetSource : IDisposable
    {
        ProcessMemory Memory { get; }
        /// <summary>The script string buffer a ScrString is a byte offset into. 0: none (a zone image's strings are numbered per zone, see ZoneMemory).</summary>
        long Strings { get; }
        /// <summary>Shown in the window's title line.</summary>
        string Description { get; }
        /// <summary>The header address of every asset in a pool.</summary>
        List<long> GetAssetHeaders(int poolIndex);
        /// <summary>Every asset in a pool with the fast file (zone) it came from ("" if unknown).</summary>
        List<KeyValuePair<long, string>> GetAssetsWithZones(int poolIndex);
    }
}
