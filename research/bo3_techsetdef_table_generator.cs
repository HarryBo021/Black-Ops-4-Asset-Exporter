using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions;
// One-off generator: BO3 techsetdefs (share\raw\techsetdefs_stable) -> per material type texture inputs (name -> GDT key,
// default, image semantic) and constants (name -> GDT key expressions), plus image semantic -> core semantic / compression
// from the stock GDT image entries. Output = the exporter's dictionaries\bo3_material_types.txt.
public static class TechsetGen {
  static readonly Dictionary<string, string> Defines = new Dictionary<string, string> { { "PLAT_PC", "1" }, { "TOOLSGFX", "0" }, { "TETRAHEDRON_OMNI_SHADOWS", "1" } };
  static string Def(string n) { string v; return Defines.TryGetValue(n, out v) ? v : "0"; }
  static bool Eval(string c) {
    c = c.Trim(); if (c.Contains("||")) return c.Split(new[] { "||" }, StringSplitOptions.None).Any(Eval);
    if (c.Contains("&&")) return c.Split(new[] { "&&" }, StringSplitOptions.None).All(Eval);
    var m = Regex.Match(c, "^(\\w+)\\s*(==|!=)\\s*\"?(\\w*)\"?$"); if (m.Success) return (Def(m.Groups[1].Value) == m.Groups[3].Value) == (m.Groups[2].Value == "==");
    if (c.StartsWith("!")) return !Eval(c.Substring(1)); if (c == "0") return false; if (c == "1") return true; return Def(c) != "0"; }
  static string Load(string file, string incDir, HashSet<string> stack) {
    var sb = new StringBuilder(); var cond = new Stack<bool[]>(); // [active, taken]
    string text = Regex.Replace(File.ReadAllText(file), "/\\*.*?\\*/", "", RegexOptions.Singleline);
    foreach (var raw in text.Split('\n')) {
      string line = Regex.Replace(raw, "//.*$", "").TrimEnd('\r'); string t = line.Trim(); bool active = cond.All(x => x[0]);
      if (t.StartsWith("#if")) { bool v = active && Eval(t.Substring(3)); cond.Push(new[] { v, v }); continue; }
      if (t.StartsWith("#else")) { var top = cond.Pop(); bool outer = cond.All(x => x[0]); cond.Push(new[] { outer && !top[1], true }); continue; }
      if (t.StartsWith("#endif")) { cond.Pop(); continue; }
      if (!active) continue;
      var inc = Regex.Match(t, "^#include\\s+\"([^\"]+)\""); if (inc.Success) {
        string p = Path.Combine(incDir, inc.Groups[1].Value + ".techsetdef"); if (!File.Exists(p)) p = Path.Combine(Path.GetDirectoryName(file), inc.Groups[1].Value + ".techsetdef");
        if (File.Exists(p) && stack.Add(p)) { sb.AppendLine(Load(p, incDir, stack)); stack.Remove(p); } continue; }
      sb.AppendLine(line); }
    return sb.ToString(); }
  static string Block(string s, int open, out int end) { int d = 0; for (int i = open; i < s.Length; i++) { if (s[i] == '{') d++; else if (s[i] == '}') { d--; if (d == 0) { end = i; return s.Substring(open + 1, i - open - 1); } } } end = s.Length; return ""; }
  static string StripNested(string body) { var sb = new StringBuilder(); int d = 0; foreach (char c in body) { if (c == '{') d++; else if (c == '}') d--; else if (d == 0) sb.Append(c); } return sb.ToString(); }
  class Tex { public string Key = "", Default = "", Semantic = ""; }
  public static string Run(string root, string gdtDir, string outFile) {
    string inc = Path.Combine(root, "include"); var o = new StringBuilder(); int types = 0;
    o.AppendLine("// BO3 material types from the mod tools' techsetdefs (share\\raw\\techsetdefs_stable) - generated once, not read at run time.");
    o.AppendLine("// type <TAB> category <TAB> tex <TAB> input name (= BO4 semantic name) <TAB> GDT key <TAB> default image <TAB> image semantic");
    o.AppendLine("// type <TAB> category <TAB> const <TAB> input name <TAB> component=expression ... (GDT keys in <>)");
    o.AppendLine("// sem <TAB> image semantic <TAB> core semantic <TAB> compression (most used in the stock GDTs)");
    var stmt = new Regex("\\b(Texture|float[1-4]|Color|Bool|uint1)\\s*\\(\\s*\"([^\"]+)\"\\s*\\)\\s*(:\\s*\"[^\"]*\"\\s*)?(\\{|\\.\\s*(\\w+)\\s*=\\s*([^\\r\\n]+))");
    foreach (var f in Directory.GetFiles(root, "*.techsetdef", SearchOption.AllDirectories).OrderBy(x => x)) {
      if (f.StartsWith(inc + "\\", StringComparison.OrdinalIgnoreCase) || f.IndexOf("\\Code\\", StringComparison.OrdinalIgnoreCase) >= 0) continue;
      string type = Path.GetFileNameWithoutExtension(f); string s = Load(f, inc, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
      string category = ""; foreach (Match g in Regex.Matches(s, "category\\s*=\\s*\"([^\"]+)\"")) { } // tweak categories also match - use Globals only
      foreach (Match g in Regex.Matches(s, "Globals\\s*\\(\\s*\\)\\s*\\{")) { int e; var body = StripNested(Block(s, g.Index + g.Length - 1, out e)); var c = Regex.Match(body, "category\\s*=\\s*\"([^\"]+)\""); if (c.Success) category = c.Groups[1].Value; }
      var tex = new Dictionary<string, Tex>(); var order = new List<string>(); var consts = new Dictionary<string, Dictionary<string, string>>(); var corder = new List<string>();
      int pos = 0; Match m;
      while ((m = stmt.Match(s, pos)).Success) {
        string kind = m.Groups[1].Value, name = m.Groups[2].Value; pos = m.Index + m.Length;
        var props = new List<KeyValuePair<string, string>>();
        if (m.Groups[4].Value == "{") { int e; string rawBody = Block(s, m.Groups[4].Index, out e); string body = StripNested(rawBody); pos = e + 1;
          // image = Image() { map = <key, default> } form
          var mp = Regex.Match(rawBody, "\\bmap\\s*=\\s*<\\s*(\\w+)\\s*(?:,\\s*([^>\\s]+))?\\s*>");
          if (kind == "Texture" && mp.Success) body = Regex.Replace(body, "image\\s*=\\s*Image\\(\\s*\\)", "image = Image( <" + mp.Groups[1].Value + (mp.Groups[2].Success ? ", " + mp.Groups[2].Value : "") + "> )");
          foreach (Match p in Regex.Matches(body, "(\\w+)\\s*=\\s*([^\\r\\n]+)")) props.Add(new KeyValuePair<string, string>(p.Groups[1].Value, p.Groups[2].Value.Trim()));
          if (kind == "Texture") { tex[name] = new Tex(); } else consts[name] = new Dictionary<string, string>(); }
        else props.Add(new KeyValuePair<string, string>(m.Groups[5].Value, m.Groups[6].Value.Trim()));
        if (kind == "Texture") { Tex t; if (!tex.TryGetValue(name, out t)) tex[name] = t = new Tex(); if (!order.Contains(name)) order.Add(name);
          foreach (var p in props) { if (p.Key == "image") { var im = Regex.Match(p.Value, "Image\\(\\s*(?:<\\s*(\\w+)\\s*(?:,\\s*([^>\\s]+))?\\s*>|\"([^\"]+)\")?\\s*\\)"); if (im.Success) { t.Key = im.Groups[1].Value; t.Default = im.Groups[1].Success ? im.Groups[2].Value : im.Groups[3].Value; } }
            else if (p.Key == "semantic") t.Semantic = p.Value.Split(',')[0].Trim('"', ' '); } }
        else { Dictionary<string, string> c; if (!consts.TryGetValue(name, out c)) consts[name] = c = new Dictionary<string, string>(); if (!corder.Contains(name)) corder.Add(name);
          foreach (var p in props) if (Regex.IsMatch(p.Key, "^(x|y|z|w|value)$")) c[p.Key] = p.Value; } }
      // only material-facing inputs (a GDT key); code textures / literal images are left out
      int n = 0;
      foreach (var k in order) { var t = tex[k]; if (t.Key == "" || t.Key.StartsWith("sw_")) continue; o.AppendLine(string.Join("\t", type, category, "tex", k, t.Key, t.Default, t.Semantic)); n++; }
      foreach (var k in corder) { var c = consts[k]; var parts = c.Where(p => p.Value.Contains("<")).Select(p => p.Key + "=" + Regex.Replace(p.Value, "\\s+", " ")).ToList(); if (parts.Count == 0) continue; o.AppendLine(string.Join("\t", type, category, "const", k) + "\t" + string.Join("\t", parts)); }
      if (n > 0) types++; }
    // image semantic -> core semantic / compression, from the stock GDT image entries
    var counts = new Dictionary<string, Dictionary<string, int>>(); var entry = new Regex("^\\s*\"([^\"]+)\"\\s*\\(\\s*\"image\\.gdf\"\\s*\\)"); var kv = new Regex("^\\s*\"([^\"]+)\"\\s*\"([^\"]*)\"");
    foreach (var g in Directory.GetFiles(gdtDir, "*.gdt")) { Dictionary<string, string> d = null;
      foreach (var line in File.ReadLines(g)) { if (entry.IsMatch(line)) { d = new Dictionary<string, string>(); continue; } if (d == null) continue;
        if (line.Trim() == "}") { string sem, core, comp; if (d.TryGetValue("semantic", out sem) && d.TryGetValue("coreSemantic", out core) && d.TryGetValue("compressionMethod", out comp)) { Dictionary<string, int> c; if (!counts.TryGetValue(sem, out c)) counts[sem] = c = new Dictionary<string, int>(); string k = core + "\t" + comp; c[k] = (c.ContainsKey(k) ? c[k] : 0) + 1; } d = null; continue; }
        var k2 = kv.Match(line); if (k2.Success) d[k2.Groups[1].Value] = k2.Groups[2].Value; } }
    foreach (var c in counts.OrderBy(x => x.Key)) o.AppendLine("sem\t" + c.Key + "\t" + c.Value.OrderByDescending(v => v.Value).First().Key);
    File.WriteAllText(outFile, o.ToString()); return "types " + types + ", semantics " + counts.Count; } }
