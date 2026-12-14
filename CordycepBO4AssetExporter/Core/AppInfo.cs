using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyTitle("Black Ops 4 Asset Exporter")]
[assembly: AssemblyProduct("Black Ops 4 Asset Exporter")]
[assembly: AssemblyDescription("Exports Black Ops 4 assets for the Black Ops III mod tools")]

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// The tool's name and its settings / cache folders. It was the Cordycep BO4 Asset Exporter until 2026-12-14 (renamed by
    /// the user: Cordycep is only one of the ways it loads assets now). The code keeps its old namespace; everything users
    /// see uses Name. The old %AppData% / %LocalAppData% folders are moved to the new name the first time they're used,
    /// so settings, indexes and the converted zones (several GB) carry over.
    /// </summary>
    public static class AppInfo
    {
        public const string Name = "Black Ops 4 Asset Exporter";
        public const string FolderName = "Black Ops 4 Asset Exporter";
        const string OldFolderName = "CordycepBO4AssetExporter";
        static readonly object gate = new object();

        /// <summary>%AppData%\Black Ops 4 Asset Exporter (settings, indexes).</summary>
        public static string RoamingDir { get { return Folder(Environment.SpecialFolder.ApplicationData); } }

        /// <summary>%LocalAppData%\Black Ops 4 Asset Exporter (converted zones).</summary>
        public static string LocalDir { get { return Folder(Environment.SpecialFolder.LocalApplicationData); } }

        /// <summary>A file name prefix for temporary files.</summary>
        public const string TempPrefix = "BO4AssetExporter_";

        static string Folder(Environment.SpecialFolder where)
        {
            string root = Environment.GetFolderPath(where);
            string now = Path.Combine(root, FolderName), old = Path.Combine(root, OldFolderName);
            lock (gate)
            {
                if (!Directory.Exists(now) && Directory.Exists(old))
                {
                    // same drive: a rename, instant even for the zones. If something holds a file open, keep using the old one.
                    try { Directory.Move(old, now); }
                    catch { return old; }
                }
            }
            return now;
        }
    }
}
