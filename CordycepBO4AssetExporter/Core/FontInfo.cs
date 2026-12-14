using System;
using System.Collections.Generic;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Reads the format and the name table of a TrueType / OpenType font (or the first font of a .ttc collection), so fonts
    /// whose asset names are still hashed can be named from the file itself.
    /// </summary>
    public sealed class FontInfo
    {
        public string Format { get; private set; }     // "TrueType", "OpenType (CFF)", "TrueType collection"
        public string Extension { get; private set; }  // ".ttf", ".otf", ".ttc"
        public string Family { get; private set; }     // name ID 1
        public string Style { get; private set; }      // name ID 2
        public string FullName { get; private set; }   // name ID 4
        public string PostScriptName { get; private set; } // name ID 6, e.g. "NotoSans-Bold" (BO4's source files are named after it)

        /// <summary>A readable name for display: full name, else family + style, else the PostScript name.</summary>
        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrEmpty(FullName)) return FullName;
                if (!string.IsNullOrEmpty(Family)) return (Family + " " + Style).Trim();
                return PostScriptName ?? "";
            }
        }

        /// <summary>read(offset, count) returns bytes from the start of the font file.</summary>
        public static FontInfo Read(Func<long, int, byte[]> read, long fileLength)
        {
            var info = new FontInfo { Format = "unknown", Extension = ".ttf" };
            if (fileLength < 12) return info;

            byte[] head = read(0, 12);
            uint tag = U32(head, 0);
            long font = 0; // start of the offset table
            if (tag == 0x74746366) // 'ttcf'
            {
                info.Format = "TrueType collection";
                info.Extension = ".ttc";
                if (U32(head, 8) == 0) return info;
                font = U32(read(12, 4), 0); // first font in the collection
                if (font + 12 > fileLength) return info;
                tag = U32(read(font, 4), 0);
            }
            else if (tag == 0x4F54544F) { info.Format = "OpenType (CFF)"; info.Extension = ".otf"; } // 'OTTO'
            else if (tag == 0x00010000 || tag == 0x74727565) info.Format = "TrueType"; // 1.0 / 'true'
            else return info;

            try { info.ReadNames(read, fileLength, font); } catch (Exception) { } // a damaged name table just leaves the names empty
            return info;
        }

        void ReadNames(Func<long, int, byte[]> read, long fileLength, long font)
        {
            int numTables = U16(read(font + 4, 2), 0);
            if (numTables <= 0 || numTables > 512) return;
            byte[] records = read(font + 12, numTables * 16);

            for (int t = 0; t < numTables; t++)
            {
                if (U32(records, t * 16) != 0x6E616D65) continue; // 'name'
                long offset = U32(records, t * 16 + 8), length = U32(records, t * 16 + 12);
                if (offset + length > fileLength || length < 6 || length > 4 * 1024 * 1024) return;

                byte[] table = read(offset, (int)length);
                int count = U16(table, 2), strings = U16(table, 4);
                var best = new Dictionary<int, KeyValuePair<int, string>>(); // nameID -> (score, text)

                for (int i = 0; i < count && 6 + i * 12 + 12 <= table.Length; i++)
                {
                    int r = 6 + i * 12;
                    int platform = U16(table, r), encoding = U16(table, r + 2), language = U16(table, r + 4), nameId = U16(table, r + 6);
                    int len = U16(table, r + 8), off = strings + U16(table, r + 10);
                    if (nameId != 1 && nameId != 2 && nameId != 4 && nameId != 6) continue;
                    if (off + len > table.Length) continue;

                    string text;
                    int score;
                    if (platform == 3 || platform == 0) // Windows / Unicode: UTF-16 BE
                    {
                        text = Encoding.BigEndianUnicode.GetString(table, off, len);
                        score = platform == 3 && language == 0x409 ? 3 : 2; // prefer English (US)
                    }
                    else if (platform == 1 && encoding == 0) // Mac Roman
                    {
                        text = Encoding.ASCII.GetString(table, off, len);
                        score = 1;
                    }
                    else continue;

                    text = text.Trim('\0', ' ');
                    if (text.Length == 0) continue;
                    KeyValuePair<int, string> have;
                    if (!best.TryGetValue(nameId, out have) || score > have.Key) best[nameId] = new KeyValuePair<int, string>(score, text);
                }

                KeyValuePair<int, string> v;
                if (best.TryGetValue(1, out v)) Family = v.Value;
                if (best.TryGetValue(2, out v)) Style = v.Value;
                if (best.TryGetValue(4, out v)) FullName = v.Value;
                if (best.TryGetValue(6, out v)) PostScriptName = v.Value;
                return;
            }
        }

        /// <summary>
        /// Likely source file names ("NotoSans-Bold.ttf") and asset names ("notosans_bold") built from the font's names,
        /// to test against the hashes.
        /// </summary>
        public IEnumerable<string> NameCandidates(bool withExtension)
        {
            var bases = new List<string>();
            foreach (var n in new[] { PostScriptName, FullName, Family, (Family + " " + Style).Trim(), (Family + "-" + Style) })
            {
                if (string.IsNullOrEmpty(n) || n == "-") continue;
                bases.Add(n);
                bases.Add(n.Replace(" ", ""));
                bases.Add(n.Replace(" ", "_"));
                bases.Add(n.Replace(" ", "-"));
                bases.Add(n.Replace("-", "_").Replace(" ", "_"));
                bases.Add(n.Replace("-", "").Replace(" ", ""));
            }
            foreach (var b in bases)
            {
                if (!withExtension) { yield return b; continue; }
                yield return b + Extension;
                yield return b + ".ttf";
                yield return b + ".otf";
                yield return b + ".ttc";
            }
        }

        static uint U32(byte[] b, int o) { return (uint)(b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]); }
        static int U16(byte[] b, int o) { return b[o] << 8 | b[o + 1]; }
    }
}
