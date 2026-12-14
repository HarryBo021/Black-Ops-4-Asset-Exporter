using System;
using System.Collections.Generic;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ Beams (BO4 "beam" asset, pool 99)
    // BO3's beam.gdf fields and their runtime offsets come from Radiant's field table (Radiant_modtools.exe, the
    // cspField list starting "material, maxLength, useVirtualTarget..."). BO4's BeamDef (0x4E8) is the same struct with
    // an XHash name (+8 on everything) and new blocks inserted; checked against the beams both games ship
    // (electric_lightning_wunderfizz and electric_arc_beam_electroball match BO3's GDT values field for field).
    //   +0x00 XHash name, +0x10 material, +0x18 perpendicularMaterial, +0x20 numSegments, +0x24 curveType,
    //   +0x28 msecAnimLoopTime, +0x2C maxLength, +0x30 virtualTargetDistance, +0x34 virtualTargetMass,
    //   +0x38 int useVirtualTarget, +0x3C beamInitialSpeed, +0x40 beamGravity, +0x44 int ?, +0x48 launchSpeed,
    //   +0x4C int beamAffectedByGravity, +0x50 int ?, +0x54 startWidth, +0x58 endWidth, +0x5C..+0x8F width graphs (new),
    //   +0x90 textureRepeatLength, +0x94 leadoutDistance, +0x98 cos(breakAngle), +0x9C leadinDistance, +0xA0 retractSpeed,
    //   +0xA4/+0xA8 ? (-1/1), +0xAC beamEffectDistance, +0xB0 beamEffectSpeed, +0xB4..+0x14F new,
    //   +0x150 uvMode, +0x154 beamShape, +0x158 beamShapeRotation, +0x15C beamShapeHorizontalScale (+ graph),
    //   +0x190 beamShapeVerticalScale (+ graph), +0x1C0 collisionMode, +0x1C4 collision content mask,
    //   +0x1DC startColor, +0x1EC endColor, +0x1FC..+0x21F colour graphs (new),
    //   +0x220..+0x3F3 waves / weights / slack = BO3 +0x9C..+0x26F exactly (+0x184),
    //   +0x3F8 originEffect, +0x400 launch effect (BO4-only, no BO3 key), +0x408 targetEffect, +0x410 deathEffect, +0x418 beamEffect,
    //   +0x420 blockedEffect. The effect slots are NOT covered by the two shared beams (BO3's GDT has all their effects empty);
    //   they're from retail BO4's own beam code (BlackOps4_dump.exe, 2026-11-17): CG_BeamUpdateAll (RVA 0x78F904) plays
    //   +0x3F8 (0x7972B0) and +0x400 (0x797370, own handle, at a computed point) at launch, +0x408 only while attached (0x796D70
    //   = debug PlayAttachEffect = targetEffect), +0x410 inline right before KillAllBeamEffects (0x796D00) = debug
    //   PlayDeathEffect, +0x418 the moving beam effects (0x790120), +0x420 PlayBlockedEffect (0x797000). +0x410 is empty on
    //   every BO4 beam - BO4 beams have no death effect (the Mk2-V's old "death" cloud at the gun was its target effect).
    //   +0x428/+0x42C/+0x430 ints (flags), +0x438 blockedEffectSound, +0x448 unblockedEffectSound, +0x458.. new (lightning beams).
    public sealed partial class Bo4AssetExporter
    {
        const int BeamSize = 0x4E8;

        static readonly string[] BeamCurveTypes = { "bspline", "smooth", "rounded" };
        static readonly string[] BeamUvModes = { "horizontal", "repeating horizontal", "vertical", "repeating vertical" };
        static readonly string[] BeamSlackModes = { "Loop Slack", "Keep Slack", "One Slack Cycle Only", "Stay Slack Until Attached" };
        static readonly string[] BeamShapes = { "cross", "star", "ribbon", "triangle", "square", "pentagon", "hexagon", "heptagon", "octagon" };
        static readonly string[] BeamCollisionModes = { "none", "nodes", "verts" };
        static readonly string[] BeamWaves = { "sine", "sawtooth", "square", "triangle" };

        // BO4 stores the content mask a BeamCollisionMask computes to, not the enum. Masks from ComputeCollisionMask in the
        // BO4 debug ELF (switch in enum order); names = BO3 Radiant's collisionMask list, same order.
        static readonly Tuple<uint, string>[] BeamCollisionMasks =
        {
            Tuple.Create(0x0280E813u, "shot"), Tuple.Create(0x0280E833u, "shot and water"), Tuple.Create(0x00806813u, "shot and not body"),
            Tuple.Create(0xFFFFFFFFu, "all"), Tuple.Create(0x00000811u, "solid"), Tuple.Create(0x02818011u, "player solid"),
            Tuple.Create(0x00010811u, "dead solid"), Tuple.Create(0x00000020u, "water"), Tuple.Create(0x00000801u, "opaque"),
            Tuple.Create(0x02009841u, "can shoot"), Tuple.Create(0x00806C31u, "client effects"), Tuple.Create(0x00000831u, "ground trace"),
            Tuple.Create(0x0280B001u, "cross hair trace"), Tuple.Create(0x00802013u, "dynent client"), Tuple.Create(0x0280A893u, "missile shot"),
            Tuple.Create(0x00000211u, "vehicle"),
        };

        string DescribeBeam(Block b)
        {
            return string.Format("{0}, width {1}-{2}, {3} segments", FxVisualName(b.Ptr(0x10)) ?? "no material", F(b.Float(0x54)), F(b.Float(0x58)), b.Int(0x20));
        }

        // beam colours are stored as the GDT has them (no sRGB conversion - checked against the beams both games ship)
        static string RawColor(Block b, int o) { return F(b.Float(o)) + " " + F(b.Float(o + 4)) + " " + F(b.Float(o + 8)) + " " + F(b.Float(o + 12)); }

        static string Pick(string[] names, int i, string fallback) { return i >= 0 && i < names.Length ? names[i] : fallback; }

        // A beam's effect, as BO3's GDT wants it: path under share/raw/fx with (escaped) backslashes and .efx
        string BeamFx(Block b, int offset)
        {
            long p = b.Ptr(offset);
            if (p == 0) return "";
            string name = EfxPathFor(FxVisualName(p) ?? "");
            return name.Length == 0 ? "" : name.Replace('/', '\\').Replace("\\", "\\\\") + ".efx";
        }

        /// <summary>The BO4 materials a beam draws with (exported with it, like an effect's).</summary>
        public List<string> BeamMaterials(long header)
        {
            var b = Read(header, BeamSize);
            var list = new List<string>();
            foreach (int o in new[] { 0x10, 0x18 })
            {
                string m = FxVisualName(b.Ptr(o));
                if (!string.IsNullOrEmpty(m) && !list.Contains(m)) list.Add(m);
            }
            return list;
        }

        string ExportBeam(long header)
        {
            var b = Read(header, BeamSize);
            string name = N(b.Hash(0));
            var f = new List<KeyValuePair<string, string>>();
            Action<string, string> kv = (k, v) => f.Add(new KeyValuePair<string, string>(k, v));
            Func<int, string> fl = o => F(b.Float(o));
            Func<long, string> mat = p => { string m = FxVisualName(p); return string.IsNullOrEmpty(m) ? "" : EfxMaterialName(m); };

            var notes = new List<string>();
            int uv = b.Int(0x150), shape = b.Int(0x154), cmode = b.Int(0x1C0);
            uint mask = b.UInt(0x1C4);
            if (uv < 0 || uv >= BeamUvModes.Length) notes.Add("uvMode " + uv + " is BO4-only - written as repeating horizontal");
            if (shape < 0 || shape >= BeamShapes.Length) notes.Add("beamShape " + shape + " is BO4-only (its lightning beams) - written as ribbon");
            var maskEntry = Array.Find(BeamCollisionMasks, m => m.Item1 == mask);
            string maskName = maskEntry != null ? maskEntry.Item2 : "shot";
            if (maskEntry == null) notes.Add("collision mask 0x" + mask.ToString("x8") + " has no BO3 name - written as shot");
            double cosBreak = Math.Max(-1, Math.Min(1, b.Float(0x98)));

            kv("beamAffectedByGravity", b.Int(0x4C) != 0 ? "1" : "0");
            kv("beamEffect", BeamFx(b, 0x418));
            kv("beamEffectDistance", fl(0xAC));
            kv("beamEffectSpeed", fl(0xB0));
            kv("beamGravity", fl(0x40));
            kv("beamInitialSpeed", fl(0x3C));
            kv("beamShape", Pick(BeamShapes, shape, "ribbon"));
            kv("beamShapeHorizontalScale", fl(0x15C));
            kv("beamShapeRotation", fl(0x158));
            kv("beamShapeVerticalScale", fl(0x190));
            kv("blockedEffect", BeamFx(b, 0x420));
            kv("blockedEffectSound", b.Hash(0x438) != 0 ? N(b.Hash(0x438)) : "");
            kv("breakAngle", F((float)(Math.Acos(cosBreak) * 180 / Math.PI)));
            kv("collisionMask", maskName);
            kv("collisionMode", Pick(BeamCollisionModes, cmode, "nodes"));
            kv("configstringFileType", "BEAM");
            kv("curveType", Pick(BeamCurveTypes, b.Int(0x24), "smooth"));
            kv("deathEffect", BeamFx(b, 0x410));
            kv("dieIfBlocked", "0");
            kv("dieIfTooLong", "0");
            kv("drawPerpendicularCard", b.Ptr(0x18) != 0 ? "1" : "0");
            kv("endColor", RawColor(b, 0x1EC));
            kv("endWidth", fl(0x58));
            kv("launchSpeed", fl(0x48));
            kv("leadinDistance", fl(0x9C));
            kv("leadoutDistance", fl(0x94));
            kv("material", mat(b.Ptr(0x10)));
            kv("maxLength", fl(0x2C));
            kv("msecAnimLoopTime", b.Int(0x28).ToString());
            kv("numSegments", b.Int(0x20).ToString());
            kv("originEffect", BeamFx(b, 0x3F8));
            kv("perpendicularMaterial", mat(b.Ptr(0x18)));
            kv("retractSpeed", fl(0xA0));
            kv("reverseRetract", "0");

            // Waves: BO3 +0x9C.. = BO4 +0x220.., per wave amplitude xy, gradient (4 positions, 4 values, power),
            // frequency xy, gradient, [harmonics for all but sine], speed xy
            var waves = new SortedDictionary<string, string>(StringComparer.Ordinal);
            int o2 = 0x220;
            for (int w = 0; w < 4; w++)
            {
                string n = BeamWaves[w];
                foreach (string part in new[] { "Amplitude", "Frequency" })
                {
                    waves[n + part + "X"] = fl(o2); waves[n + part + "Y"] = fl(o2 + 4);
                    waves[n + part + "GradientStart"] = fl(o2 + 8); waves[n + part + "GradientP1"] = fl(o2 + 12);
                    waves[n + part + "GradientP2"] = fl(o2 + 16); waves[n + part + "GradientEnd"] = fl(o2 + 20);
                    waves[n + part + "GradientStartValue"] = fl(o2 + 24); waves[n + part + "GradientP1Value"] = fl(o2 + 28);
                    waves[n + part + "GradientP2Value"] = fl(o2 + 32); waves[n + part + "GradientEndValue"] = fl(o2 + 36);
                    waves[n + part + "GradientPower"] = fl(o2 + 40);
                    o2 += 44;
                }
                if (w > 0) { waves[n + "Harmonics"] = b.Int(o2).ToString(); o2 += 4; }
                waves[n + "SpeedX"] = fl(o2); waves[n + "SpeedY"] = fl(o2 + 4);
                o2 += 8;
            }
            // o2 is now 0x3AC: weights start / mid / end, each sine, sawtooth, square, triangle
            string[] stage = { "Start", "Mid", "End" };
            for (int s = 0; s < 3; s++)
                for (int w = 0; w < 4; w++) waves[BeamWaves[w] + "Weight" + stage[s]] = fl(0x3AC + s * 16 + w * 4);

            foreach (var w in waves)
                if (w.Key.StartsWith("sawtooth") || w.Key.StartsWith("sine")) kv(w.Key, w.Value);
            kv("slackDurationMsec", b.Int(0x3E4).ToString());
            kv("slackEaseInTimeMsec", b.Int(0x3E0).ToString());
            kv("slackEaseOutTimeMsec", b.Int(0x3E8).ToString());
            kv("slackLoopMode", Pick(BeamSlackModes, b.Int(0x3EC), "Loop Slack"));
            kv("slackMinSlack", fl(0x3F0));
            kv("slackStartTimeMsec", b.Int(0x3DC).ToString());
            foreach (var w in waves)
                if (w.Key.StartsWith("square")) kv(w.Key, w.Value);
            kv("startColor", RawColor(b, 0x1DC));
            kv("startWidth", fl(0x54));
            kv("targetEffect", BeamFx(b, 0x408));
            kv("textureRepeatLength", fl(0x90));
            foreach (var w in waves)
                if (w.Key.StartsWith("triangle")) kv(w.Key, w.Value);
            kv("unblockedEffectSound", b.Hash(0x448) != 0 ? N(b.Hash(0x448)) : "");
            kv("useVirtualTarget", b.Int(0x38) != 0 ? "1" : "0");
            kv("uvMode", Pick(BeamUvModes, uv, "repeating horizontal"));
            kv("virtualTargetDistance", fl(0x30));
            kv("virtualTargetMass", fl(0x34));

            var sb = new StringBuilder();
            sb.AppendLine("// BO4 beam " + name + " -> BO3 beam.gdf. Its materials export to " + FxMaterialGdtName + " with it; export the effects it");
            sb.AppendLine("// names separately. BO4-only data with no BO3 field (width / colour graphs along the beam, lightning-beam settings)");
            sb.AppendLine("// is listed below; dieIfBlocked / dieIfTooLong / reverseRetract aren't located in BO4's beam yet and are left 0.");
            foreach (var n in notes) sb.AppendLine("// " + n);
            sb.AppendFormat("// BO4 extras: +0x44 {0}, +0x50 {1}, +0x5C {2}, +0x60 {3}, width graphs {4}/{5} keys, +0xA4/+0xA8 {6}/{7}, colour graphs {8}/{9} keys, flags {10}/{11}/{12}\n",
                b.Int(0x44), b.Int(0x50), b.Int(0x5C), F(b.Float(0x60)), b.Int(0x70), b.Int(0x88), F(b.Float(0xA4)), F(b.Float(0xA8)), b.Int(0x208), b.Int(0x218),
                b.Int(0x428), b.Int(0x42C), b.Int(0x430));
            sb.Append(GdtOpen());
            GdtEntry(sb, name, "beam", f);
            sb.Append(GdtClose());
            return sb.ToString();
        }

        JObj RawBeam(long header)
        {
            var b = Read(header, BeamSize);
            var o = new JObj();
            o.Add("name", N(b.Hash(0)));
            o.Add("material", FxVisualName(b.Ptr(0x10)) ?? "");
            o.Add("perpendicularMaterial", FxVisualName(b.Ptr(0x18)) ?? "");
            foreach (var e in new[] { new KeyValuePair<string, int>("originEffect", 0x3F8), new KeyValuePair<string, int>("launchEffect_0x400", 0x400), new KeyValuePair<string, int>("targetEffect", 0x408),
                                      new KeyValuePair<string, int>("deathEffect", 0x410), new KeyValuePair<string, int>("beamEffect", 0x418), new KeyValuePair<string, int>("blockedEffect", 0x420) })
                o.Add(e.Key, FxVisualName(b.Ptr(e.Value)) ?? "");
            o.Add("blockedEffectSound", b.Hash(0x438) != 0 ? N(b.Hash(0x438)) : "");
            o.Add("unblockedEffectSound", b.Hash(0x448) != 0 ? N(b.Hash(0x448)) : "");
            // every other 4-byte word, as float and int, so nothing is lost
            var words = new List<object>();
            for (int i = 0x20; i < BeamSize; i += 4)
            {
                if (b.UInt(i) == 0) continue;
                var w = new JObj(); w.Add("offset", "0x" + i.ToString("x")); w.Add("float", b.Float(i)); w.Add("int", b.Int(i)); words.Add(w);
            }
            o.Add("words", words);
            return o;
        }
    }
}
