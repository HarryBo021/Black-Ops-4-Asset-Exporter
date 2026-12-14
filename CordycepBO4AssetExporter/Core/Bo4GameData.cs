using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ---- game data: what BO3 keeps in share/raw/gamedata (and other plain files), each written at its own path under share/raw.
    // BO4 keeps them in three pools:
    //  rawfile (41, 0x20): +0x10 length, +0x18 bytes - the file itself (.cfg, .vision, .graph, .baseline, .txt...)
    //  stringtable (43, 0x40): +0x10 columns, +0x14 rows, +0x28 cells (0x18 each) - a .csv compiled to typed cells
    //  structured table (44, 0x40): +0x14 columns, +0x18 rows, +0x20 cells (0x10 each), +0x30 column names (0x10 each) - a .json
    //
    // A stringtable cell: +0 value, +0x10 hash of its text (seed 5381, h * 33 + lower-cased signed byte; a hash cell: the value's
    // low 32 bits), +0x14 type. That hash shows the text BO4's compiler had, so the cell text below isn't a guess - checked on
    // every cell of the 52 non-Blackout fast files, 2026-11-06: an int is its decimal, a bool true / false, a float C's %f of
    // the float (64.1 -> 64.099998, 0 -> 0.000000).
    public sealed partial class Bo4AssetExporter
    {
        const int RawFileSize = 0x20, StringTableSize = 0x40, StructuredTableSize = 0x40;
        const int MaxGameDataBytes = 256 * 1024 * 1024, MaxCellText = 1024 * 1024;
        const int StringCellSize = 0x18, StructuredCellSize = 0x10;

        void DescribeGameData(Bo4Asset a, Block h)
        {
            switch (a.Type)
            {
                case Bo4AssetType.RawFile:
                {
                    int length = h.Int(0x10);
                    bool binary = length > 0 && h.Ptr(0x18) != 0 && LooksBinary(mem.Read(h.Ptr(0x18), Math.Min(length, 512)));
                    a.RawFileExtension = binary ? ".bin" : ".txt"; // only used when no hash list names it
                    a.Info = length == 0 ? "empty in the fast file" : length.ToString("N0") + " bytes" + (binary ? ", binary" : "");
                    break;
                }
                case Bo4AssetType.StringTable:
                    a.Info = h.Int(0x10) + " columns, " + h.Int(0x14).ToString("N0") + " rows";
                    break;
                case Bo4AssetType.StructuredTable:
                    a.Info = h.Int(0x14) + " columns, " + h.Int(0x18).ToString("N0") + " rows";
                    break;
                case Bo4AssetType.Ddl:
                {
                    byte[] d = h.Ptr(0x10) != 0 ? mem.Read(h.Ptr(0x10), DdlDefSize) : null;
                    a.Info = d == null ? "empty" : "version " + BitConverter.ToUInt16(d, 0x50) + ", " + BitConverter.ToInt32(d, 0x40) + " structs, " + BitConverter.ToInt32(d, 0x44) + " enums";
                    break;
                }
                case Bo4AssetType.PlayerAnimation:
                    a.Info = "player anim scripts: " + h.Int(0x10).ToString("N0") + " anims";
                    break;
                case Bo4AssetType.AnimTree:
                {
                    int packed = h.Int(0x20);
                    a.Info = packed > 4 && h.Ptr(0x28) != 0 ? BitConverter.ToInt32(mem.Read(h.Ptr(0x28), 4), 0).ToString("N0") + " bytes of .atr text" : "empty";
                    break;
                }
            }
        }

        static bool LooksBinary(byte[] b) { return Array.IndexOf(b, (byte)0) >= 0; }

        /// <summary>The file a game data asset exports as: a raw file's own bytes, or a table / DDL / player anim scripts rebuilt as text.</summary>
        public byte[] GameDataBytes(Bo4Asset a)
        {
            var utf8 = new UTF8Encoding(false);
            var inner = InnerFiles(a);
            if (inner != null) return utf8.GetBytes(inner.Count == 1 ? inner[0].Value : string.Join("\r\n", inner.Select(f => "// ---- " + f.Key + "\r\n" + f.Value)));
            switch (a.Type)
            {
                case Bo4AssetType.RawFile: return RawFileBytes(a.Header);
                case Bo4AssetType.StringTable: return utf8.GetBytes(StringTableCsv(a.Header));
                case Bo4AssetType.StructuredTable: return utf8.GetBytes(StructuredTableJson(a.Header));
                case Bo4AssetType.Ddl: return utf8.GetBytes(DdlText(a.Header, a.GameDataPath));
                case Bo4AssetType.AnimTree: return AnimTreeBytes(a.Header);
                case Bo4AssetType.PlayerAnimation:
                    return utf8.GetBytes(string.Join("\r\n", PlayerAnimScripts(a.Header).Select(s => "// ---- " + s.Key + ".script\r\n" + s.Value)));
                default: throw new InvalidOperationException("Not a game data asset.");
            }
        }

        /// <summary>Writes a game data asset under root's share\raw, never over what's there (GameDataClashes). Returns the files
        /// written, relative to root: none when every one is byte for byte BO3's own.</summary>
        public List<string> WriteGameData(Bo4Asset a, string root, bool evenIfStock, bool raw)
        {
            var written = new List<string>();
            Func<string, byte[], bool, bool> write = (path, data, primary) => // returns whether it went to t8_<name>
            {
                bool same;
                bool t8 = GameDataClashes(path, data, root, out same);
                if (primary) a.GameDataT8 = t8;
                string folder = Bo4Asset.GameDataFolderOf(path), file = (t8 ? "t8_" : "") + Bo4Asset.GameDataFileOf(path);
                if (raw)
                {
                    string rawDir = Path.Combine(root, "raw", a.TypeLabel.ToLowerInvariant(), folder);
                    Directory.CreateDirectory(rawDir);
                    File.WriteAllBytes(Path.Combine(rawDir, Bo4Asset.GameDataFileOf(path)), data);
                }
                if (same && !evenIfStock) return t8;
                string dir = Path.Combine(root, "share", "raw", folder);
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, file), data);
                written.Add(Path.Combine("share", "raw", folder, file));
                return t8;
            };
            var inner = InnerFiles(a);
            if (inner != null)
            {
                for (int i = 0; i < inner.Count; i++) write(inner[i].Key, new UTF8Encoding(false).GetBytes(inner[i].Value), i == 0);
                return written;
            }
            if (a.Type != Bo4AssetType.PlayerAnimation) { write(a.GameDataPath, GameDataBytes(a), true); return written; }

            // the scripts first: playeranim_main lists them by the names they were written under
            var utf8 = new UTF8Encoding(false);
            var loads = new List<string>();
            string folderPath = a.GameDataPath.Substring(0, a.GameDataPath.LastIndexOf('/') + 1);
            foreach (var s in PlayerAnimScripts(a.Header))
                loads.Add((write(folderPath + s.Key + ".script", utf8.GetBytes(s.Value), false) ? "t8_" : "") + s.Key);
            write(a.GameDataPath, utf8.GetBytes("LOADSCRIPTS\r\n\r\n" + string.Join("\r\n", loads) + "\r\n"), true);
            return written;
        }

        // preview: the file's text, or its size and first bytes when it's binary (constbaselines)
        string GameDataPreview(Bo4Asset a)
        {
            byte[] b = GameDataBytes(a);
            if (a.Type != Bo4AssetType.RawFile || !LooksBinary(b.Length > 4096 ? b.Take(4096).ToArray() : b)) return Encoding.UTF8.GetString(b);
            var sb = new StringBuilder("Binary file, " + b.Length.ToString("N0") + " bytes. Exports as it is.\n\n");
            for (int i = 0; i < Math.Min(b.Length, 512); i++) sb.Append(b[i].ToString("x2")).Append((i + 1) % 16 == 0 ? "\n" : " ");
            return sb.ToString();
        }

        byte[] RawFileBytes(long header)
        {
            var h = Read(header, RawFileSize);
            int length = h.Int(0x10);
            if (length == 0) return new byte[0];
            if (length < 0 || length > MaxGameDataBytes) throw new InvalidOperationException("Implausible raw file length " + length + ".");
            if (h.Ptr(0x18) == 0) throw new InvalidOperationException("The raw file has no data.");
            return ReadBig(h.Ptr(0x18), length);
        }

        // ---- animtree (pool 42, 0x30): +0x20 packed length, +0x28 data = u32 text length + the .atr source, raw deflate (Treyarch's
        // own file, comments and all: generic 23,710 bytes, all_player 19,440 - the stored lengths)
        byte[] AnimTreeBytes(long header)
        {
            var h = Read(header, 0x30);
            int packed = h.Int(0x20);
            if (packed <= 4 || h.Ptr(0x28) == 0) return new byte[0];
            if (packed > MaxGameDataBytes) throw new InvalidOperationException("Implausible animtree length " + packed + ".");
            byte[] data = ReadBig(h.Ptr(0x28), packed);
            int length = BitConverter.ToInt32(data, 0);
            if (length < 0 || length > MaxGameDataBytes) throw new InvalidOperationException("Implausible animtree text length " + length + ".");
            using (var input = new MemoryStream(data, 4, data.Length - 4))
            using (var inflate = new System.IO.Compression.DeflateStream(input, System.IO.Compression.CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                inflate.CopyTo(output);
                if (output.Length != length) throw new InvalidOperationException("The animtree unpacked to " + output.Length + " bytes, not the " + length + " it says.");
                return output.ToArray();
            }
        }

        byte[] ReadBig(long address, int length)
        {
            var bytes = new byte[length];
            const int chunk = 1024 * 1024;
            for (int done = 0; done < length; done += chunk)
            {
                int n = Math.Min(chunk, length - done);
                Buffer.BlockCopy(mem.Read(address + done, n), 0, bytes, done, n);
            }
            return bytes;
        }

        // UTF-8 text at p, however long: a fixed read can run off the end of what's readable
        string TextAt(long p)
        {
            if (p == 0) return "";
            using (var text = new MemoryStream())
            {
                while (text.Length < MaxCellText)
                {
                    byte[] b = null;
                    foreach (int n in new[] { 512, 64, 8, 1 }) { try { b = mem.Read(p, n); break; } catch (InvalidOperationException) { } }
                    if (b == null) break;
                    int end = Array.IndexOf(b, (byte)0);
                    if (end >= 0) { text.Write(b, 0, end); break; }
                    text.Write(b, 0, b.Length);
                    p += b.Length;
                }
                return Encoding.UTF8.GetString(text.ToArray());
            }
        }

        // ---- .csv

        string StringTableCsv(long header)
        {
            var h = Read(header, StringTableSize);
            int columns = h.Int(0x10), rows = h.Int(0x14);
            if (columns <= 0 || rows <= 0 || h.Ptr(0x28) == 0) return "";
            long cellCount = (long)columns * rows * StringCellSize;
            if (cellCount > MaxGameDataBytes) throw new InvalidOperationException("Implausible table size " + columns + " x " + rows + ".");
            byte[] cells = ReadBig(h.Ptr(0x28), (int)cellCount);
            var sb = new StringBuilder();
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    if (c > 0) sb.Append(',');
                    AppendCsvCell(sb, StringCellText(cells, (r * columns + c) * StringCellSize));
                }
                sb.Append("\r\n"); // BO3's own .csv files use CRLF
            }
            return sb.ToString();
        }

        string StringCellText(byte[] cells, int at)
        {
            long value = BitConverter.ToInt64(cells, at);
            switch (cells[at + 0x14])
            {
                case 2: case 8: return value == 0 ? "" : N(value); // names kept as a hash in the fast file
                case 7: // a localized string: the reference its entry has in the exported t8_*.str file
                {
                    if (value == 0) return "";
                    string file, reference;
                    Bo3LocalizeParts(value, out file, out reference);
                    return file.ToUpperInvariant() + "_" + reference;
                }
                case 3: case 4: return value.ToString(CultureInfo.InvariantCulture);
                case 5: return ((double)BitConverter.ToSingle(cells, at)).ToString("F6", CultureInfo.InvariantCulture); // C's %f of the float
                case 6: return (cells[at] != 0) ? "true" : "false";
                default: return TextAt(value); // 1: text; 0 and 9: nothing in the cell
            }
        }

        static void AppendCsvCell(StringBuilder sb, string text)
        {
            if (text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0) { sb.Append(text); return; }
            sb.Append('"').Append(text.Replace("\"", "\"\"")).Append('"');
        }

        // ---- .json, laid out like BO3's gamedata\tables\*.json. A cell with nothing in it is no key in that row, as the source had it.

        string StructuredTableJson(long header)
        {
            var h = Read(header, StructuredTableSize);
            int columns = h.Int(0x14), rows = h.Int(0x18);
            var sb = new StringBuilder("{\r\n    \"_meta\": {},\r\n    \"data\": [");
            if (columns > 0 && rows > 0 && h.Ptr(0x20) != 0 && h.Ptr(0x30) != 0)
            {
                long cellCount = (long)columns * rows * StructuredCellSize;
                if (cellCount > MaxGameDataBytes) throw new InvalidOperationException("Implausible table size " + columns + " x " + rows + ".");
                byte[] cells = ReadBig(h.Ptr(0x20), (int)cellCount), names = ReadBig(h.Ptr(0x30), columns * StructuredCellSize);
                var columnNames = new string[columns];
                for (int c = 0; c < columns; c++) columnNames[c] = TextAt(BitConverter.ToInt64(names, c * StructuredCellSize));
                for (int r = 0; r < rows; r++)
                {
                    sb.Append(r == 0 ? "\r\n        {" : ",\r\n        {");
                    bool first = true;
                    for (int c = 0; c < columns; c++)
                    {
                        int at = (r * columns + c) * StructuredCellSize;
                        int type = BitConverter.ToInt32(cells, at + 8);
                        long value = BitConverter.ToInt64(cells, at);
                        string json;
                        if (type == 2) json = BitConverter.ToInt32(cells, at).ToString(CultureInfo.InvariantCulture);
                        else if (value == 0) continue; // nothing in this cell
                        else json = JsonText(TextAt(value));
                        sb.Append(first ? "\r\n            " : ",\r\n            ").Append(JsonText(columnNames[c])).Append(": ").Append(json);
                        first = false;
                    }
                    sb.Append("\r\n        }");
                }
                sb.Append("\r\n    ");
            }
            sb.Append("]\r\n}\r\n");
            return sb.ToString();
        }

        static string JsonText(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            }
            return sb.Append('"').ToString();
        }

        // ---- never replacing what's already there: dictionaries\bo3_stock_raw_files.tsv = BO3's share/raw files from Steam's
        // manifests (path, SHA-1), so nothing has to be read from a BO3 install; the export folder's own copy is compared too,
        // because a BO3 folder also holds files from elsewhere (rips, a mod's own tables).

        static Dictionary<string, string> stockRawFiles;
        static readonly object stockRawLock = new object();

        static Dictionary<string, string> StockRawFiles
        {
            get
            {
                lock (stockRawLock)
                {
                    if (stockRawFiles != null) return stockRawFiles;
                    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_stock_raw_files.tsv");
                    if (File.Exists(path))
                        foreach (var line in File.ReadLines(path))
                        {
                            int tab = line.IndexOf('\t');
                            if (tab > 0) d[line.Substring(0, tab)] = line.Substring(tab + 1).Trim();
                        }
                    return stockRawFiles = d;
                }
            }
        }

        static string Sha1Of(byte[] data)
        {
            using (var sha = SHA1.Create()) return string.Concat(sha.ComputeHash(data).Select(b => b.ToString("x2")));
        }

        /// <summary>Where a game data file goes against what exists. Returns true for t8_&lt;name&gt; (BO3 has a different file at that
        /// path, or the export folder does); sameAsStock: it's byte for byte BO3's own, so there's nothing to write.</summary>
        public static bool GameDataClashes(string path, byte[] data, string root, out bool sameAsStock)
        {
            sameAsStock = false;
            string stockSha;
            if (StockRawFiles.TryGetValue(path, out stockSha))
            {
                sameAsStock = string.Equals(stockSha, Sha1Of(data), StringComparison.OrdinalIgnoreCase);
                return !sameAsStock;
            }
            string there = Path.Combine(root, "share", "raw", Bo4Asset.GameDataFolderOf(path), Bo4Asset.GameDataFileOf(path));
            if (!File.Exists(there)) return false;
            // rumble graphs: the same knots in BO3's spacing are the same graph (as the rumble export decides it, Bo4WeaponSupport.Resolve)
            if (path.EndsWith(".rmb", StringComparison.OrdinalIgnoreCase)) return Norm(File.ReadAllText(there)) != Norm(Encoding.UTF8.GetString(data));
            var info = new FileInfo(there);
            return info.Length != data.Length || !File.ReadAllBytes(there).SequenceEqual(data);
        }

        // ---- .ddl (pool 46): DDLRoot 0x18 (+0x10 first DDLDef). BO4 keeps them compiled, and BO3's mod tools have no .ddl of their
        // own to copy the layout from, so this is the debug ELF's structures written as Treyarch's usual text, with what the text
        // can't say in a comment. A member's bits are laid out in the order the source declared them, so that's the order here.
        // DDLDef 0x58: +0x20 structs, +0x28 enums, +0x30 next version, +0x38 bits, +0x3C bytes, +0x40 struct count, +0x44 enum count,
        //   +0x48 header bits, +0x4C header bytes, +0x50 version (u16), +0x52 flags
        // DDLStruct 0x40: +0x00 name, +0x10 bits, +0x14 member count, +0x18 members
        // DDLMember 0x28: +0x00 name, +0x10 bits, +0x14 limit bits, +0x18 offset, +0x1C range limit, +0x20 array size (u16),
        //   +0x22 external index (u16: its struct / enum), +0x24 array's enum (u16, 0xFFFF: none), +0x26 type (byte: DDLType with
        //   hash added after uint64: confirmed by bit sizes and string / struct / enum use), +0x27 a flag (1 on some members,
        //   meaning not found: kept in the comment). Fixed point: +0x1C = fraction bits (DDL_GetFixedPoint divides by 1 << it).
        // Checked on all 321 DDLs in core: every struct's size = its last member's end, every member starts where the last one ended.
        // DDLEnum 0x30: +0x00 name, +0x10 members (16 bytes each), +0x18 member count
        const int DdlDefSize = 0x58, DdlStructSize = 0x40, DdlMemberSize = 0x28, DdlEnumSize = 0x30, DdlMaxVersions = 512;
        static readonly string[] DdlTypes = { "byte", "short", "uint", "int", "uint64", "hash", "float", "fixed", "string", "struct", "enum", "pad" };
        static readonly int[] DdlNaturalBits = { 8, 16, 32, 32, 64, 64, 32, 0, 0, 0, 0, 0 };

        string DdlText(long header, string path)
        {
            var sb = new StringBuilder();
            sb.Append("// ").Append(path).Append(" - Black Ops 4 keeps this compiled: rebuilt from the fast file, members in layout order\r\n");
            long def = Read(header, 0x18).Ptr(0x10);
            for (int v = 0; def != 0 && v < DdlMaxVersions; v++)
            {
                byte[] d = mem.Read(def, DdlDefSize);
                sb.Append("\r\nversion ").Append(BitConverter.ToUInt16(d, 0x50));
                sb.AppendFormat(" // {0:N0} bits, {1:N0} bytes, header {2} bits, flags 0x{3:x}, checksum 0x{4:x}\r\n{{\r\n", BitConverter.ToInt32(d, 0x38), BitConverter.ToInt32(d, 0x3C), BitConverter.ToInt32(d, 0x48), BitConverter.ToUInt16(d, 0x52), BitConverter.ToInt64(d, 0x18));
                int structCount = BitConverter.ToInt32(d, 0x40), enumCount = BitConverter.ToInt32(d, 0x44);
                if (structCount < 0 || enumCount < 0 || structCount > MaxCount || enumCount > MaxCount) throw new InvalidOperationException("Implausible DDL: " + structCount + " structs, " + enumCount + " enums.");
                byte[] enums = enumCount > 0 ? ReadBig(BitConverter.ToInt64(d, 0x28), enumCount * DdlEnumSize) : new byte[0];
                byte[] structs = structCount > 0 ? ReadBig(BitConverter.ToInt64(d, 0x20), structCount * DdlStructSize) : new byte[0];
                var enumNames = new string[enumCount];
                var structNames = new string[structCount];
                for (int i = 0; i < enumCount; i++) enumNames[i] = N(BitConverter.ToInt64(enums, i * DdlEnumSize));
                for (int i = 0; i < structCount; i++) structNames[i] = N(BitConverter.ToInt64(structs, i * DdlStructSize));
                for (int i = 0; i < enumCount; i++)
                {
                    int count = BitConverter.ToInt32(enums, i * DdlEnumSize + 0x18);
                    sb.Append("\tenum ").Append(enumNames[i]).Append("\r\n\t{\r\n");
                    byte[] values = count > 0 ? ReadBig(BitConverter.ToInt64(enums, i * DdlEnumSize + 0x10), count * 16) : new byte[0];
                    for (int k = 0; k < count; k++) sb.Append("\t\t").Append(N(BitConverter.ToInt64(values, k * 16))).Append(k + 1 < count ? ",\r\n" : "\r\n");
                    sb.Append("\t};\r\n\r\n");
                }
                for (int i = 0; i < structCount; i++)
                {
                    int at = i * DdlStructSize, count = BitConverter.ToInt32(structs, at + 0x14);
                    sb.AppendFormat("\tstruct {0} // {1:N0} bits\r\n\t{{\r\n", structNames[i], BitConverter.ToInt32(structs, at + 0x10));
                    byte[] members = count > 0 ? ReadBig(BitConverter.ToInt64(structs, at + 0x18), count * DdlMemberSize) : new byte[0];
                    foreach (int m in Enumerable.Range(0, count).OrderBy(k => BitConverter.ToInt32(members, k * DdlMemberSize + 0x18)))
                        AppendDdlMember(sb, members, m * DdlMemberSize, structNames, enumNames);
                    sb.Append("\t};\r\n");
                    if (i + 1 < structCount) sb.Append("\r\n");
                }
                sb.Append("}\r\n");
                def = BitConverter.ToInt64(d, 0x30);
            }
            return sb.ToString();
        }

        void AppendDdlMember(StringBuilder sb, byte[] b, int at, string[] structNames, string[] enumNames)
        {
            int bits = BitConverter.ToInt32(b, at + 0x10), limit = BitConverter.ToInt32(b, at + 0x14), offset = BitConverter.ToInt32(b, at + 0x18);
            uint range = BitConverter.ToUInt32(b, at + 0x1C);
            int array = BitConverter.ToUInt16(b, at + 0x20), external = BitConverter.ToUInt16(b, at + 0x22), arrayEnum = BitConverter.ToUInt16(b, at + 0x24), type = b[at + 0x26], flag = b[at + 0x27];
            int elementBits = array > 1 ? bits / array : bits;
            string typeText;
            if (type == 9) typeText = external < structNames.Length ? structNames[external] : "struct_" + external;
            else if (type == 10) typeText = external < enumNames.Length ? enumNames[external] : "enum_" + external;
            else if (type == 8) typeText = "string(" + elementBits / 8 + ")";
            else if (type >= 0 && type < DdlTypes.Length)
            {
                typeText = DdlTypes[type];
                if (type == 11 || type == 7 || DdlNaturalBits[type] != elementBits) typeText += ":" + elementBits;
            }
            else typeText = "type_" + type + ":" + elementBits;
            string arrayText = "";
            if (array > 1) arrayText = "[" + (arrayEnum != 0xFFFF && arrayEnum < enumNames.Length ? enumNames[arrayEnum] : array.ToString(CultureInfo.InvariantCulture)) + "]";
            string name = N(BitConverter.ToInt64(b, at));
            if (name.Length == 0) name = "unnamed_" + offset;
            sb.Append("\t\t").Append(typeText).Append(' ').Append(name).Append(arrayText).Append("; // +").Append(offset);
            if (limit != 0 && limit != elementBits) sb.Append(", ").Append(limit).Append(" bits used");
            if (flag != 0) sb.Append(", flag ").Append(flag);
            bool plainRange = range == 0 || range == 0xFFFFFFFFu || range == 0x7FFFFFFFu || (type <= 3 && elementBits < 32 && (range == (1u << elementBits) - 1 || range == (1u << (elementBits - 1)) - 1));
            if (!plainRange) sb.Append(type == 7 ? ", " + range + " fraction bits" : ", max " + range);
            sb.Append("\r\n");
        }

        // ---- player anim scripts (pool 150, one asset): BO3's gamedata\playeranim\*.script, which BO4 compiles. PlayerAnimation 0x60:
        // +0x10 anim count, +0x20 anims (16 bytes each: name hash), +0x28 / +0x30 move types, +0x38 / +0x40 events.
        // A list entry (0x18): +0x00 its name (text), +0x08 item count, +0x10 items. An item is one { } block, checked first to last
        // (0x28): +0x00 condition count, +0x08 conditions (index, value), +0x10 anims (u32 index each), +0x18 weights (float each,
        // BO3 scripts list a block's alternatives on their own lines), +0x20 anim count (u16), +0x22 body part (u16).
        // Condition, value and body part names: the tables in the retail game (animConditionsStr, animConditionsTable: value type 0 =
        // bit flags, 1 = a value, 2 = no value). The source's #gametype blocks, defines and comments aren't in the asset. A condition's
        // values were checked against the anims they pick: dmgtype burned -> pb_death_prone_fire, stance crouch -> *_crouch_*...
        const int PlayerAnimationSize = 0x60, AnimListEntrySize = 0x18, AnimItemSize = 0x28;
        const string PlayerAnimTypesFile = "gamedata/playeranim/playeranimtypes.txt";

        sealed class AnimCondition
        {
            public string Name; public int Kind; public string[] Values;
            public AnimCondition(string name, int kind, string values = null) { Name = name; Kind = kind; Values = values == null ? null : values.Split(' '); }
        }
        const int CondFlags = 0, CondValue = 1, CondEnabled = 2;
        const string WeaponClasses = "rifle mg smg spread pistol grenade rocketlauncher turret non-player gas item melee killstreak_alt_stored_weapon pistol_spread ball";

        static readonly AnimCondition[] AnimConditions =
        {
            new AnimCondition("default", CondEnabled),
            new AnimCondition("playeranimtype", CondValue), // names: playeranimtypes.txt
            new AnimCondition("weaponclass", CondFlags, WeaponClasses),
            new AnimCondition("weapontype", CondFlags, "bullet grenade projectile binoculars gas bomb mine melee riotshield script"),
            new AnimCondition("nextplayeranimtype", CondValue),
            new AnimCondition("nextweaponclass", CondFlags, WeaponClasses),
            new AnimCondition("weaponpowerlevel", CondValue),
            new AnimCondition("movestatus", CondFlags, "stationary walk run sprint slide wallrun doublejump turn"),
            new AnimCondition("direction", CondValue, "none forward backward left right forward_left forward_right backward_left backward_right"),
            new AnimCondition("dmgdirection", CondValue, "none front back left right above below above_front above_back above_left above_right below_front below_back below_left below_right"),
            new AnimCondition("dmgtype", CondValue, "normal normal_shotgun explosive melee meleecharge meleeassassinate meleebash meleearmblade melee_shield burned suicide gas falling blowback electrified fireflies annihilator bowpartialcharge bowfullcharge meleebat energy_weapon radiation"),
            new AnimCondition("hitlocation", CondValue, "hit_torso hit_head hit_neck hit_legs"),
            new AnimCondition("stance", CondValue, "stand crouch prone"),
            new AnimCondition("lowready", CondEnabled),
            new AnimCondition("weapon_position", CondValue, "hip ads raised rest"),
            new AnimCondition("perk", CondFlags, "unused laststand laststand_alt fastmantle turned sprintfire overclock"),
            new AnimCondition("meleecount", CondValue),
            new AnimCondition("swimtype", CondValue, "none surface underwater"),
            new AnimCondition("wallrun_side", CondValue, "none right left"),
            new AnimCondition("inair", CondEnabled),
            new AnimCondition("motion_matching_enabled", CondEnabled),
            new AnimCondition("overclock", CondEnabled),
            new AnimCondition("mountableweaponheight", CondValue, "none low high 44 40 36 32 28 24"),
            new AnimCondition("gender", CondValue, "male female"),
            new AnimCondition("dmgdistance", CondValue, "near far"),
            new AnimCondition("meleedistance", CondValue, "near far"),
            new AnimCondition("invehicle", CondEnabled),
        };

        // BO4's body parts -> the keyword BO3's scripts have (BO3: both / torso / legs); the block notes BO4's own
        static readonly string[] AnimBodyParts = { "UNUSED", "LOCOMOTION", "EVENT0", "FULLBODY", "EVENT1", "EVENT_BOTH", "MOTION_MATCHING" };
        static readonly string[] AnimBodyPartKeywords = { "both", "both", "torso", "both", "torso", "both", "both" };

        // playeranimtypes.txt: a playerAnimType's value is its line in this file
        string[] PlayerAnimTypeNames()
        {
            long wanted = HashDictionary.Hash(PlayerAnimTypesFile);
            foreach (long h in rawFileHeaders ?? new List<long>())
            {
                if ((Read(h, 0x10).Hash(0) & 0x7FFFFFFFFFFFFFFFL) != wanted) continue;
                return Encoding.ASCII.GetString(RawFileBytes(h)).Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
            }
            return new string[0];
        }

        List<long> rawFileHeaders;
        /// <summary>The loaded raw files (pool 41): the player anim export needs playeranimtypes.txt.</summary>
        public void SetRawFileHeaders(List<long> headers) { rawFileHeaders = headers; }

        static string AnimConditionText(int index, uint value, string[] animTypes)
        {
            if (index < 0 || index >= AnimConditions.Length) return "condition_" + index + " " + value;
            var c = AnimConditions[index];
            if (c.Kind == CondEnabled) return value == 1 ? c.Name : c.Name + " " + value;
            string[] names = c.Values ?? (index == 1 || index == 4 ? animTypes : null);
            if (c.Kind == CondValue) return c.Name + " " + (names != null && value < names.Length ? names[value] : value.ToString(CultureInfo.InvariantCulture));
            var set = new List<string>();
            for (int bit = 0; bit < 32; bit++)
                if ((value >> bit & 1) != 0) set.Add(names != null && bit < names.Length ? names[bit] : "bit_" + bit);
            return c.Name + " " + string.Join(" AND ", set);
        }

        /// <summary>The scripts (name, text), in the order playeranim_main loads them. BO4's 13 source files can't be told apart once compiled.</summary>
        List<KeyValuePair<string, string>> PlayerAnimScripts(long header)
        {
            byte[] h = mem.Read(header, PlayerAnimationSize);
            int animCount = BitConverter.ToInt32(h, 0x10);
            if (animCount < 0 || animCount > MaxCount) throw new InvalidOperationException("Implausible anim count " + animCount + ".");
            byte[] anims = animCount > 0 ? ReadBig(BitConverter.ToInt64(h, 0x20), animCount * 16) : new byte[0];
            var used = new bool[animCount];
            string[] animTypes = PlayerAnimTypeNames();
            const string Note = "// Black Ops 4 keeps these compiled: rebuilt from the fast file. Blocks are in the order the game checks them; the source's comments, defines and #gametype blocks aren't in it.\r\n\r\n";

            var moves = new StringBuilder(Note + "ANIMATIONS\r\n\r\nSTATE COMBAT\r\n{\r\n");
            AppendAnimLists(moves, h, 0x28, anims, used, animTypes, "\t");
            moves.Append("}\r\n");
            var events = new StringBuilder(Note + "EVENTS\r\n\r\n");
            AppendAnimLists(events, h, 0x38, anims, used, animTypes, "");

            var scripts = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("playeranim_loco_states", moves.ToString()),
                new KeyValuePair<string, string>("playeranim_events", events.ToString()),
            };
            // anims no block plays: loaded for code and script (BO3 lists its own in a forceload block). In BO4's: none.
            if (used.Contains(false))
            {
                var forceload = new StringBuilder(Note + "EVENTS\r\n\r\nforceload\r\n{\r\n");
                for (int i = 0; i < animCount; i++) if (!used[i]) forceload.Append('\t').Append(N(BitConverter.ToInt64(anims, i * 16))).Append("\r\n");
                forceload.Append("}\r\n");
                scripts.Add(new KeyValuePair<string, string>("playeranim_forceload", forceload.ToString()));
            }
            return scripts;
        }

        void AppendAnimLists(StringBuilder sb, byte[] header, int listAt, byte[] anims, bool[] used, string[] animTypes, string indent)
        {
            int listCount = BitConverter.ToInt32(header, listAt);
            if (listCount < 0 || listCount > MaxCount) throw new InvalidOperationException("Implausible list count " + listCount + ".");
            byte[] lists = listCount > 0 ? ReadBig(BitConverter.ToInt64(header, listAt + 8), listCount * AnimListEntrySize) : new byte[0];
            for (int l = 0; l < listCount; l++)
            {
                int itemCount = BitConverter.ToInt32(lists, l * AnimListEntrySize + 8);
                if (itemCount <= 0) continue;
                string name = TextAt(BitConverter.ToInt64(lists, l * AnimListEntrySize)).ToLowerInvariant();
                sb.Append(indent).Append(name).Append("\r\n").Append(indent).Append("{\r\n");
                byte[] items = ReadBig(BitConverter.ToInt64(lists, l * AnimListEntrySize + 0x10), itemCount * AnimItemSize);
                for (int k = 0; k < itemCount; k++)
                {
                    int at = k * AnimItemSize, conditionCount = BitConverter.ToInt32(items, at), animCount = BitConverter.ToUInt16(items, at + 0x20), part = BitConverter.ToUInt16(items, at + 0x22);
                    byte[] conditions = conditionCount > 0 ? mem.Read(BitConverter.ToInt64(items, at + 8), conditionCount * 8) : new byte[0];
                    var text = new List<string>();
                    for (int c = 0; c < conditionCount; c++) text.Add(AnimConditionText(BitConverter.ToInt32(conditions, c * 8), BitConverter.ToUInt32(conditions, c * 8 + 4), animTypes));
                    sb.Append(indent).Append('\t').Append(string.Join(", ", text)).Append("\r\n").Append(indent).Append("\t{\r\n");
                    string partName = part < AnimBodyParts.Length ? AnimBodyParts[part] : "part_" + part, keyword = part < AnimBodyPartKeywords.Length ? AnimBodyPartKeywords[part] : "both";
                    if (animCount == 0) sb.Append(indent).Append("\t\t// none\r\n");
                    else
                    {
                        sb.Append(indent).Append("\t\t// ").Append(partName).Append("\r\n");
                        byte[] indexes = mem.Read(BitConverter.ToInt64(items, at + 0x10), animCount * 4), weights = mem.Read(BitConverter.ToInt64(items, at + 0x18), animCount * 4);
                        bool even = true;
                        for (int a = 1; a < animCount; a++) if (Math.Abs(BitConverter.ToSingle(weights, a * 4) - BitConverter.ToSingle(weights, 0)) > 1e-5f) even = false;
                        for (int a = 0; a < animCount; a++)
                        {
                            int index = BitConverter.ToInt32(indexes, a * 4);
                            if (index < 0 || index >= used.Length) { sb.Append(indent).Append("\t\t// anim ").Append(index).Append(" is out of range\r\n"); continue; }
                            used[index] = true;
                            sb.Append(indent).Append("\t\t").Append(keyword).Append(' ').Append(N(BitConverter.ToInt64(anims, index * 16)));
                            if (!even) sb.Append(" // weight ").Append(BitConverter.ToSingle(weights, a * 4).ToString("R", CultureInfo.InvariantCulture));
                            sb.Append("\r\n");
                        }
                    }
                    sb.Append(indent).Append("\t}\r\n");
                }
                sb.Append(indent).Append("}\r\n\r\n");
            }
        }
    }
}
