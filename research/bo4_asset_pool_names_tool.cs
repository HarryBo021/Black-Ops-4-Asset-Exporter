using System; using System.Collections.Generic; using System.IO; using System.Text;
// BO4 g_assetNames: find the pointer array (image VAs of "physpreset", "physconstraints", ...) in the dump exe and list
// every pool index -> name.
public static class AssetNames {
  public static string Run(string path) {
    var b = File.ReadAllBytes(path); int pe = BitConverter.ToInt32(b, 0x3C); int nsec = BitConverter.ToUInt16(b, pe + 6); int optSize = BitConverter.ToUInt16(b, pe + 20);
    long imageBase = BitConverter.ToInt64(b, pe + 24 + 24); int sec = pe + 24 + optSize; var secs = new List<int[]>();
    for (int i = 0; i < nsec; i++) { int o = sec + i * 40; secs.Add(new[] { BitConverter.ToInt32(b, o + 12), BitConverter.ToInt32(b, o + 8), BitConverter.ToInt32(b, o + 20), BitConverter.ToInt32(b, o + 16) }); } // va, vsize, rawptr, rawsize
    Func<long, long> fileToVa = fo => { foreach (var s in secs) if (fo >= s[2] && fo < s[2] + s[3]) return imageBase + s[0] + (fo - s[2]); return -1; };
    Func<long, long> vaToFile = va => { long rva = va - imageBase; foreach (var s in secs) if (rva >= s[0] && rva < s[0] + Math.Max(s[1], s[3])) return s[2] + (rva - s[0]); return -1; };
    byte[] key = Encoding.ASCII.GetBytes("physpreset\0"); var o2 = new StringBuilder();
    for (int i = 0; i + key.Length < b.Length; i++) { bool ok = true; for (int k = 0; k < key.Length && ok; k++) ok = b[i + k] == key[k]; if (!ok) continue; if (i > 0 && b[i - 1] != 0) continue;
      long va = fileToVa(i); if (va < 0) continue; byte[] q = BitConverter.GetBytes(va);
      for (int j = 0; j + 8 <= b.Length; j += 8) { if (BitConverter.ToInt64(b, j) != va) continue;
        // read names until a pointer isn't a valid string
        o2.AppendLine("table at file 0x" + j.ToString("x") + " (string at 0x" + i.ToString("x") + ")"); var names = new List<string>();
        for (int n = 0; n < 200; n++) { long p = BitConverter.ToInt64(b, j + n * 8); long fo = vaToFile(p); if (fo < 0) break; int e = (int)fo; while (e < b.Length && b[e] != 0) e++; string s = Encoding.ASCII.GetString(b, (int)fo, e - (int)fo); if (s.Length == 0 || s.Length > 40) break; names.Add(n + "=" + s); }
        o2.AppendLine(string.Join(", ", names)); if (names.Count > 50) return o2.ToString(); } }
    return o2.ToString(); } }
