using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ---- weapon attachments (BO4 pool 27 "attachment", 0x450) -> BO3 attachment.gdf entries.
    //
    // Retail keeps the debug ELF's WeaponAttachment order (research\bo4_weapon_structs.txt) with the names as XHashes, the four
    // damage scale arrays doubled in place and BO4-only fields slotted in (bayonet / belt-fed / bipod "uber" attachments,
    // hold breath, extra scope values); wall-run bob is gone. Placed by debug order + the value spread over all 458
    // attachments + BO3's HydraX dumps of the 35 attachments both games share (scratchpad attmatch.cs / wordstats.cs, 2026-10-20):
    // e.g. steadyaim's hip sway 1.5 / 5 / 0.5 / -0.5 / 0.075 / 0.075, stalker's ADS move 1.72, fastreload's 0.55 reload scales,
    // extclip's 1.54 clip scale and acog's zoom focal lengths / f-stops all land where BO3 keeps them.
    //
    // Every key the BO3 GDF has that isn't mapped keeps BO3's own default from the mod tools' deffiles\attachment.awi.
    public sealed partial class Bo4AssetExporter
    {
        const int AttachmentSize = 0x450;

        // retail offset -> BO3 key, by kind
        static readonly KeyValuePair<int, string>[] AttachmentFloats =
        {
            P(0x4c, "hipIdleAmount"), P(0x58, "altScopeADSTransInTime"), P(0x5c, "altScopeADSTransOutTime"), P(0x68, "damageRangeScale"),
            P(0x12c, "aimAssistRangeScale"), P(0x130, "aimAssistRangeAdsScale"),
            P(0x16c, "adsFlinchScalar"), P(0x170, "adsFiringFlinchScalar"), P(0x174, "adsTurnRateScalar"),
            P(0x178, "adsAdditiveFallScalar"), P(0x17c, "adsAdditiveJumpScalar"), P(0x180, "adsAdditiveJumpLandScalar"),
            P(0x188, "adsZoom1_focalLength"), P(0x18c, "adsZoom1_fStop"), P(0x190, "adsZoom2_focalLength"), P(0x194, "adsZoom2_fStop"),
            P(0x198, "adsZoom3_focalLength"), P(0x19c, "adsZoom3_fStop"),
            P(0x1a0, "adsZoomInFrac"), P(0x1a4, "adsZoomOutFrac"), P(0x1a8, "adsTransInTimeScale"), P(0x1ac, "adsTransOutTimeScale"),
            P(0x1b0, "adsRecoilReductionRate"), P(0x1b4, "adsRecoilReductionLimit"),
            P(0x1c4, "adsViewKickCenterSpeedScale"), P(0x1c8, "adsIdleAmountScale"),
            P(0x1d4, "adsScopeBlurAmount"), P(0x1d8, "adsScopeBlurStart"),
            P(0x200, "kickAlignedInputScalar"), P(0x204, "kickOpposedInputScalar"),
            P(0x21c, "swayMaxAngle"), P(0x220, "swayLerpSpeed"), P(0x224, "swayPitchScale"), P(0x228, "swayYawScale"), P(0x22c, "swayHorizScale"), P(0x230, "swayVertScale"),
            P(0x238, "adsSwayMaxAngle"), P(0x23c, "adsSwayLerpSpeed"), P(0x240, "adsSwayTransitionLerpSpeed"),
            P(0x244, "adsSwayPitchScale"), P(0x248, "adsSwayYawScale"), P(0x24c, "adsSwayHorizScale"), P(0x250, "adsSwayVertScale"),
            P(0x258, "adsMoveSpeedScale"), P(0x25c, "adsFiringSpeedScale"),
            P(0x2b4, "hipSpreadMinScale"), P(0x2b8, "hipSpreadMaxScale"),
            P(0x2f4, "strafeRotR"), P(0x2f8, "standMoveF"), P(0x2fc, "standRotP"), P(0x304, "standRotR"),
            P(0x308, "fireTimeScale"), P(0x30c, "burstDelayTimeScale"),
            P(0x320, "reloadTimeScale"), P(0x324, "reloadEmptyTimeScale"), P(0x328, "reloadAddTimeScale"), P(0x32c, "reloadEmptyAddTimeScale"),
            P(0x330, "reloadQuickTimeScale"), P(0x334, "reloadQuickEmptyTimeScale"), P(0x338, "reloadQuickAddTimeScale"), P(0x33c, "reloadQuickEmptyAddTimeScale"),
            P(0x358, "clipSizeScale"),
        };
        static readonly KeyValuePair<int, string>[] AttachmentInts = { P(0x48, "firstRaisePriority"), P(0x35c, "clipSize") };
        static readonly KeyValuePair<int, string>[] AttachmentFlags =
        {
            P(0x53, "altWeaponAdsOnly"), P(0x54, "altWeaponDisableSwitching"),
            P(0x60, "silenced"), P(0x61, "DualMag"), P(0x62, "laserSight"), P(0x63, "infraRed"), P(0x64, "useAsMelee"), P(0x65, "sharedAmmo"),
            P(0x218, "swayOverride"), P(0x234, "adsSwayOverride"),
        };

        // BO3's attachment types (attachment.awi), matched against the start of the BO4 attachment's name
        static readonly string[] Bo3AttachmentTypes = { "none", "acog", "damage", "dualclip", "dualoptic", "dw", "dynzoom", "extbarrel", "extclip", "fastads",
            "fastreload", "fmj", "gmod0", "gmod1", "gmod2", "gmod3", "gmod4", "gmod5", "gmod6", "gmod7", "gl", "grip", "holo", "ir", "is", "mk", "mms", "notracer",
            "precision", "quickdraw", "rangefinder", "recon", "reddot", "reflex", "rf", "sf", "stackfire", "stalker", "steadyaim", "supply", "suppressed",
            "swayreduc", "tacknife", "vzoom" };

        /// <summary>The BO3 entry name of a BO4 attachment: _t8 added, so it never replaces BO3's stock attachment of the same
        /// name (acog -> acog_t8); weapons / attachment uniques reference these names.</summary>
        public static string Bo3AttachmentName(string bo4) { return bo4.StartsWith("hash_") || bo4.EndsWith("_t8") ? bo4 : bo4 + "_t8"; }

        static string Bo3AttachmentType(string name)
        {
            return Bo3AttachmentTypes.Where(t => t != "none" && Regex.IsMatch(name, "^" + Regex.Escape(t) + "(\\d*)(_|$)")).OrderByDescending(t => t.Length).FirstOrDefault() ?? "none";
        }

        string DescribeAttachment(long header)
        {
            var b = Read(header, AttachmentSize);
            string name = N(b.Hash(0));
            var notes = new List<string>();
            if (b.Float(0x358) != 1) notes.Add("clip x" + F(b.Float(0x358)));
            if (b.Float(0x320) != 1) notes.Add("reload x" + F(b.Float(0x320)));
            if (b.Float(0x308) != 1) notes.Add("fire time x" + F(b.Float(0x308)));
            if (b.Float(0x188) != 300) notes.Add("scope");
            if (b.Byte(0x60) != 0) notes.Add("silenced");
            return "type " + Bo3AttachmentType(name) + (notes.Count > 0 ? ", " + string.Join(", ", notes) : "");
        }

        string ExportAttachment(long header)
        {
            var b = Read(header, AttachmentSize);
            string name = N(b.Hash(0));
            var fields = AwiDefaults("attachment");
            var set = new Dictionary<string, string>(StringComparer.Ordinal);
            set["configstringFileType"] = "ATTACHMENT";
            set["attachmenttype"] = Bo3AttachmentType(name);
            long disp = b.Hash(0x18);
            if (disp != 0) set["displayName"] = Bo3LocalizeRef(disp);
            int pen = b.Int(0x40), fire = b.Int(0x44);
            string[] pens = { "none", "small", "medium", "large" }, fires = { "Full Auto", "Single Shot", "Burst", "Auto Burst", "Stacked Fire" };
            if (pen >= 0 && pen < pens.Length) set["penetrateType"] = pens[pen];
            if (fire >= 0 && fire < fires.Length) set["fireType"] = fires[fire];
            foreach (var f in AttachmentFloats) set[f.Value] = F(b.Float(f.Key));
            foreach (var f in AttachmentInts) set[f.Value] = b.Int(f.Key).ToString();
            foreach (var f in AttachmentFlags) set[f.Value] = b.Byte(f.Key) != 0 ? "1" : "0";
            for (int i = 0; i < 6; i++)
            {
                set["damageScale" + (i + 1)] = F(b.Float(0x78 + i * 4));
                set["damageRangeScale" + (i + 1)] = F(b.Float(0x90 + i * 4));
                set["multishotBaseDamageScale" + (i + 1)] = F(b.Float(0xa8 + i * 4));
                set["multishotBaseDamageRangeScale" + (i + 1)] = F(b.Float(0xc0 + i * 4));
            }
            set["idleSpeedFromFireTransitionTime"] = F(b.Int(0x1cc) / 1000f); // ms -> BO3 seconds
            for (int i = 0; i < fields.Count; i++) { string v; if (set.TryGetValue(fields[i].Key, out v)) fields[i] = new KeyValuePair<string, string>(fields[i].Key, v); }
            var sb = new StringBuilder();
            sb.Append("// BO4 attachment " + name + " -> BO3 attachment.gdf " + Bo3AttachmentName(name) + " (keys BO4 has no value for keep BO3's attachment.awi defaults)\n");
            sb.Append("// unverified: adsRecoilReductionRate (+0x1b0) - BO3 sets 1 on scopes / grips, BO4 only on Blackout scopes\n");
            sb.Append(GdtOpen());
            GdtEntry(sb, Bo3AttachmentName(name), "attachment", fields);
            sb.Append(GdtClose());
            return sb.ToString();
        }

        JObj RawAttachment(long header)
        {
            var b = Read(header, AttachmentSize);
            var o = new JObj();
            o.Add("name", N(b.Hash(0)));
            o.Add("displayName", N(b.Hash(0x18)));
            var words = new List<object>();
            for (int i = 0x38; i < AttachmentSize; i += 4) words.Add(b.Float(i));
            o.Add("floatsFrom0x38", words);
            return o;
        }

        // ---- BO3 defaults from the mod tools' deffiles\<gdf>.awi (AddEntry_* calls: key + default), in definition order
        readonly Dictionary<string, List<KeyValuePair<string, string>>> awiDefaults = new Dictionary<string, List<KeyValuePair<string, string>>>();

        List<KeyValuePair<string, string>> AwiDefaults(string gdf)
        {
            List<KeyValuePair<string, string>> d;
            if (!awiDefaults.TryGetValue(gdf, out d))
            {
                d = new List<KeyValuePair<string, string>>();
                string path = outputRoot == null ? null : Path.Combine(outputRoot, "deffiles", gdf + ".awi");
                if (path != null && File.Exists(path))
                {
                    var seen = new HashSet<string>();
                    // AddEntry_<kind>( "key"[, "key2", ...], args ) - keys built in loops ("x" + i) aren't literal and are skipped
                    foreach (Match m in Regex.Matches(File.ReadAllText(path), "AddEntry_(\\w+)\\(\\s*((?:\"\\w+\"\\s*,?\\s*)+)([^)]*)\\)"))
                    {
                        string kind = m.Groups[1].Value, args = m.Groups[3].Value.Trim();
                        var keys = Regex.Matches(m.Groups[2].Value, "\"(\\w+)\"").Cast<Match>().Select(k => k.Groups[1].Value).ToList();
                        if (kind == "ButtonGroup" || keys.Count == 0 || args.StartsWith("+")) continue; // "x" + i: built in a loop
                        if (kind == "Vector2" || kind == "Vector3" || kind == "Vector4")
                        {
                            // one key per component, then a default per component
                            var nums = Regex.Matches(args, "-?[0-9]+(\\.[0-9]+)?").Cast<Match>().Select(n => n.Value).ToList();
                            for (int k = 0; k < keys.Count; k++) if (seen.Add(keys[k])) d.Add(new KeyValuePair<string, string>(keys[k], k < nums.Count ? nums[k] : "0"));
                            continue;
                        }
                        string key = keys[0];
                        if (!seen.Add(key)) continue;
                        string def = "";
                        // a Combo's options are the second quoted string, the default its first option
                        if (kind == "Combo") def = keys.Count > 1 ? keys[1] : Regex.Match(m.Value, "\"\\w+\"\\s*,\\s*\"\\s*([^\"|]*?)\\s*(\\||\")").Groups[1].Value;
                        // "None{0} | Civilian{1}...": the GDT stores the number in braces (BO3's stock archetypes: "category" "0")
                        if (kind == "Combo") { var braced = Regex.Match(def, "\\{(\\d+)\\}$"); if (braced.Success) def = braced.Groups[1].Value; }
                        else if (kind == "String" || kind == "Text") def = keys.Count > 1 ? keys[1] : "";
                        else if (kind == "AssetCombo" || kind == "FileCombo" || kind == "BoneCombo") def = "";
                        else if (kind == "CheckBox") def = args.StartsWith("true") ? "1" : "0";
                        else if (kind == "Int" || kind == "Float") def = Regex.Match(args, "^-?[0-9]+(\\.[0-9]+)?").Value;
                        else continue;
                        d.Add(new KeyValuePair<string, string>(key, def.Length == 0 && (kind == "Int" || kind == "Float") ? "0" : def));
                    }
                }
                awiDefaults[gdf] = d;
            }
            return d.ToList();
        }
    }
}
