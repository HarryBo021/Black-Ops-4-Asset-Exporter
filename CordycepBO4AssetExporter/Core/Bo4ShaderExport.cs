using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- Material shaders (Settings ▾ > Also export material shaders): every technique's BO4 vertex / pixel shader as BO4 has
    // it (.dxbc) and disassembled (.asm), annotated with what is known about it - the texture slots (BO4 semantic + the image
    // this material binds there), each cb0 read (the setting ShaderAnalyzer recognises at that offset + this material's
    // value), the technique set's own named constants - plus a summary (.txt) with the whole constant buffer. For porting BO4
    // shaders to BO3 _t8 material types (bo3_t8_types): the .asm is what lit_micro_tile_triple_mix_advanced_t8's thin film was
    // read from. BO4 shaders carry no reflection names, so only what the exporter has worked out gets a name.
    public sealed partial class Bo4AssetExporter
    {
        /// <summary>Folder (under the export folder) the material shaders go to: bo4_shaders\&lt;material&gt;.</summary>
        public static string ShaderFolder(Bo4Asset material)
        {
            return Path.Combine("bo4_shaders", Bo4Asset.SafeFileName(Bo4Asset.MaterialBaseName(material.Name)));
        }

        static readonly Regex AsmCbRef = new Regex(@"cb0\[(\d+)\]\.([xyzw]+)");
        static readonly Regex AsmTexRef = new Regex(@"\b(t\d+)\.[xyzw]{1,4}\b");

        /// <summary>Writes a material's shaders to dir; returns the files written (names only).</summary>
        public List<string> ExportShaders(Bo4Asset material, string dir)
        {
            var written = new List<string>();
            var m = Read(material.Header, MaterialSize);
            long techset = m.Ptr(0x30);
            if (techset == 0) return written;
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            Block cb;
            int cbSize = ReadConstantBuffer(m, out cb);
            Func<int, float?> value = o => o >= 0 && o + 4 <= cbSize ? cb.Float(o) : (float?)null;

            // what's known per buffer offset: ShaderAnalyzer's recognised settings (absolute offsets)
            var names = new Dictionary<int, List<string>>();
            if (cbSize > 0)
                foreach (var kv in shaders.Candidates(material.Header, cbSize))
                    foreach (int o in kv.Value)
                    {
                        List<string> l;
                        if (!names.TryGetValue(o, out l)) names[o] = l = new List<string>();
                        if (!l.Contains(kv.Key)) l.Add(kv.Key);
                    }
            var textures = ReadMaterialTextures(m);

            Directory.CreateDirectory(dir);
            var sum = new StringBuilder();
            sum.AppendLine("BO4 material " + material.Name);
            sum.AppendLine("technique set " + TechsetName(m));
            sum.AppendLine("constant buffer " + cbSize + " bytes");
            sum.AppendLine();
            sum.AppendLine("textures (BO4 slot: image, size):");
            foreach (var t in textures)
                sum.AppendLine("  " + t.Semantic + ": " + (t.Image == 0 ? "(not loaded)" : t.ImageName + "  " + t.Width + "x" + t.Height + (t.IsPlaceholder ? "  placeholder" : "")));
            sum.AppendLine();
            sum.AppendLine("techniques (index: cb0 view, shaders):");

            for (int k = 0; k < ShaderAnalyzer.TechniqueCount; k++)
            {
                int viewOffset, viewSize;
                bool hasView = shaders.View(material.Header, k, out viewOffset, out viewSize);
                var slots = shaders.TextureSlots(techset, k);
                var consts = shaders.NamedConstants(techset, k);
                var parts = new List<string>();
                foreach (var pass in new[] { new KeyValuePair<int, string>(0x10, "vs"), new KeyValuePair<int, string>(0x18, "ps") })
                {
                    byte[] code;
                    try { code = shaders.ShaderCode(techset, k, pass.Key); } catch (Exception) { code = null; }
                    if (code == null) continue;
                    string baseName = "technique" + k.ToString("00") + "_" + pass.Value;
                    File.WriteAllBytes(Path.Combine(dir, baseName + ".dxbc"), code);
                    written.Add(baseName + ".dxbc");
                    string asm = ShaderAnalyzer.Disassemble(code);
                    if (asm == null) { parts.Add(pass.Value + " " + code.Length + " bytes (no disassembly)"); continue; }

                    var o = new StringBuilder();
                    o.AppendLine("// BO4 " + (pass.Value == "vs" ? "vertex" : "pixel") + " shader - material " + material.Name + ", technique set " + TechsetName(m) + ", technique " + k);
                    o.AppendLine("// cb0 = the material's constant buffer from byte " + (hasView ? viewOffset + " (" + viewSize + " bytes)" : "? (no view)") + "; values below are this material's");
                    foreach (var s in slots.OrderBy(x => int.Parse(x.Key.Substring(1))))
                    {
                        var t = textures.Find(x => x.Semantic == s.Value);
                        o.AppendLine("// " + s.Key + " = " + s.Value + (t != null && t.Image != 0 ? " (" + t.ImageName + ")" : ""));
                    }
                    foreach (var c in consts.OrderBy(x => x.Value))
                        o.AppendLine("// named constant " + c.Key + " at cb0 byte " + c.Value);
                    o.AppendLine("//");
                    foreach (var line in asm.Replace("\r", "").Split('\n'))
                        o.AppendLine(Annotate(line, hasView ? viewOffset : 0, slots, names, value));
                    File.WriteAllText(Path.Combine(dir, baseName + ".asm"), o.ToString());
                    written.Add(baseName + ".asm");
                    parts.Add(pass.Value + " " + code.Length + " bytes");
                }
                if (parts.Count > 0)
                    sum.AppendLine("  " + k.ToString("00") + ": " + (hasView ? "cb0 @" + viewOffset + " (" + viewSize + " bytes)" : "no cb0") + ", " + string.Join(", ", parts) +
                        (slots.Count > 0 ? ", textures " + string.Join(" ", slots.OrderBy(x => int.Parse(x.Key.Substring(1))).Select(x => x.Key + "=" + x.Value)) : ""));
            }

            // the whole constant buffer, 16 bytes a row, with the recognised settings
            sum.AppendLine();
            sum.AppendLine("constant buffer (byte: values; recognised settings):");
            for (int row = 0; row < cbSize; row += 16)
            {
                var vals = Enumerable.Range(0, 4).Where(i => row + i * 4 + 4 <= cbSize).Select(i => cb.Float(row + i * 4).ToString("0.#####", CultureInfo.InvariantCulture));
                var known = Enumerable.Range(0, 4).Select(i => row + i * 4).Where(names.ContainsKey).Select(off => "+" + (off - row) + " " + string.Join("/", names[off]));
                sum.AppendLine(string.Format("  {0,5}: {1,-44} {2}", row, string.Join("  ", vals), string.Join(", ", known)));
            }
            File.WriteAllText(Path.Combine(dir, "material.txt"), sum.ToString());
            written.Add("material.txt");
            return written;
        }

        // one disassembly line + what its cb0 / texture reads are
        static string Annotate(string line, int viewOffset, Dictionary<string, string> slots, Dictionary<int, List<string>> names, Func<int, float?> value)
        {
            if (line.TrimStart().StartsWith("//") || line.TrimStart().StartsWith("dcl_")) return line;
            var notes = new List<string>();
            foreach (Match m in AsmCbRef.Matches(line))
            {
                int row = int.Parse(m.Groups[1].Value);
                foreach (char c in m.Groups[2].Value.Distinct())
                {
                    int off = viewOffset + row * 16 + "xyzw".IndexOf(c) * 4;
                    float? v = value(off);
                    List<string> n;
                    string note = "cb0[" + row + "]." + c + "=" + (v.HasValue ? v.Value.ToString("0.#####", CultureInfo.InvariantCulture) : "?") +
                        (names.TryGetValue(off, out n) ? " " + string.Join("/", n) : "");
                    if (!notes.Contains(note)) notes.Add(note);
                }
            }
            foreach (Match m in AsmTexRef.Matches(line))
            {
                string s;
                if (slots.TryGetValue(m.Groups[1].Value, out s) && !notes.Contains(m.Groups[1].Value + "=" + s)) notes.Add(m.Groups[1].Value + "=" + s);
            }
            return notes.Count == 0 ? line : line.TrimEnd() + "    // " + string.Join("  ", notes);
        }
    }
}
