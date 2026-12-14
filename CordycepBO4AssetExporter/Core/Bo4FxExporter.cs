using System;
using System.Collections.Generic;
using System.Linq;

namespace CordycepBO4AssetExporter.Core
{
    // BO4 effects (ASSET_TYPE_FX, pool 33). Layout from FiggleFX (github.com/Aidan601/FiggleFX, a HydraX fork) checked
    // against memory - its .efx output isn't fully right (it skips some fields and its axes disagree with BO4's own
    // bounding box), so this dumps everything raw for now: decoded fields plus the bytes nobody has named yet.
    //
    // FxEffectDef (0xB0): +0x00 name, +0x10 flags, +0x14/+0x18/+0x1C looping / non-looping / GPU life, +0x24/+0x26/+0x28
    //   looping / one-shot / emission element counts (u16), +0x30 elements*, +0x38 bounding box size, +0x44 centre.
    // FxElemDef (0x280 each): +0x00 visual (material / model / fx header, or a pointer to an array of them when the
    //   visual count +0x26E is > 1; dynamicLight2: light struct*), +0x80 trail def*, +0x88 velocity samples (0x60 each,
    //   count +0x26F + 1), +0x90 inherit samples, +0x98 visual samples (0x68: base half + amplitude half of 0x34, count
    //   +0x273 + 1), +0xA0 attractor samples, +0x108.. spawn / life / ranges / origin / angles (FxFloatRange = base,
    //   amplitude), +0x264 element type.
    public sealed partial class Bo4AssetExporter
    {
        const int FxEffectDefSize = 0xB0, FxElemDefSize = 0x280, FxVisualSampleSize = 0x68, FxVelocitySampleSize = 0x60;

        static readonly string[] FxElemTypeNames =
        {
            "billboardSprite", "orientedSprite", "rotatedSprite", "tail", "line", "trail", "cloud", "model", "dynamicLight2",
            "light", "dynamicSound", "lensFlare", "type12", "decal", "runner", "beamSource", "beamTarget",
        };

        static readonly string[] FxFlagNames = // +0x118 bits (FiggleFX)
        {
            null, "spawnRelative", "spawnFrustumCull", null, "spawnOffset0", "spawnOffset1", "runRel0", "runRel1",
            "runRelToOffsetEffectNow", "useCollision", "dieOnTouch", "drawPastFog", "drawWithViewModel", null, null, null,
            "inheritParentMovement", null, "attractorGraphEnable",
        };

        string FxDescribe(Block h)
        {
            return string.Format("{0} looping, {1} one-shot, {2} emission", h.UShort(0x24), h.UShort(0x26), h.UShort(0x28));
        }

        static object[] Range(Block b, int o) { return new object[] { b.Float(o), b.Float(o + 4) }; }
        static object[] IRange(Block b, int o) { return new object[] { b.Int(o), b.Int(o + 4) }; }
        static object[] FxVec3(Block b, int o) { return new object[] { b.Float(o), b.Float(o + 4), b.Float(o + 8) }; }

        static string Hex(Block b, int from, int to)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = from; i < to; i++) sb.Append(b.Byte(i).ToString("x2"));
            return sb.ToString();
        }

        string SampleHex(long p, int count, int size)
        {
            if (p < 0x10000000000L || p > 0x7FF000000000L || count <= 0 || count > 256) return null;
            try { return Hex(Read(p, count * size), 0, count * size); } catch (Exception) { return null; }
        }

        // Name of the asset a visual points at (material / model / fx header start with their name hash)
        string FxVisualName(long header)
        {
            if (header == 0) return null;
            if (IsZoneRunnerHash(header)) return N(header & 0x7FFFFFFFFFFFFFFFL);
            try { return N(Read(header, 8).Hash(0)); } catch (Exception) { return null; }
        }

        // In a zone image a runner's field isn't a pointer: it's the name hash of the effect it spawns, which the game looks up
        // when it registers the effect (Cordycep shows a placeholder slot there, the reason for Capture from game).
        bool IsZoneRunnerHash(long value)
        {
            var zones = mem as ZoneMemory;
            return zones != null && value != 0 && !zones.IsAddress(value);
        }

        /// <summary>
        /// An effect pool slot that was freed (its zone unloaded): where the name hash was, it holds the pool's next-slot
        /// pointer. Runners still point at such slots (the Cordite's muzzle flashes / shell eject in zm_escape: the slot's
        /// first qword = its own address + 0xB0) - the effect they spawned isn't loaded, so its name can't be read.
        /// </summary>
        bool FxSlotFreed(long header)
        {
            try { long v = Read(header, 8).Ptr(0); return Plausible(v); } catch (Exception) { return false; }
        }

        JObj RawFx(long header)
        {
            var h = Read(header, FxEffectDefSize);
            var o = new JObj();
            o.Add("name", N(h.Hash(0)));
            o.Add("flags", "0x" + h.UInt(0x10).ToString("x"));
            o.Add("msecLoopingLife", h.Int(0x14));
            o.Add("msecNonLoopingLife", h.Int(0x18));
            o.Add("msecGpuLife", h.Int(0x1C));
            o.Add("unknown_0x20", "0x" + h.UInt(0x20).ToString("x"));
            int looping = h.UShort(0x24), oneShot = h.UShort(0x26), emission = h.UShort(0x28);
            o.Add("elemCountLooping", looping);
            o.Add("elemCountOneShot", oneShot);
            o.Add("elemCountEmission", emission);
            o.Add("boundingBoxSize", FxVec3(h, 0x38));
            o.Add("boundingBoxCentre", FxVec3(h, 0x44));
            o.Add("headerHex", Hex(h, 0, FxEffectDefSize));

            int count = looping + oneShot + emission;
            var elems = new List<object>();
            long ep = h.Ptr(0x30);
            if (ep != 0 && count > 0 && count <= 256)
            {
                for (int i = 0; i < count; i++)
                {
                    var e = Read(ep + (long)i * FxElemDefSize, FxElemDefSize);
                    string group = i < looping ? "looping" : i < looping + oneShot ? "oneShot" : "emission";
                    elems.Add(RawFxElem(e, group));
                }
            }
            o.Add("elements", elems);
            return o;
        }

        JObj RawFxElem(Block e, string group)
        {
            var o = new JObj();
            int type = e.Byte(0x264);
            o.Add("group", group);
            o.Add("type", type < FxElemTypeNames.Length ? FxElemTypeNames[type] : "type" + type);
            int visCount = e.Byte(0x26E);
            o.Add("visualCount", visCount);

            // visuals: materials / models / runner effects (single header, or an array when there are several)
            var visuals = new List<object>();
            long vp = e.Ptr(0x00);
            bool named = type <= 7 || type == 13 || type == 14;
            if (named && vp != 0)
            {
                int n = type == 13 ? Math.Max(visCount, 1) * 2 : Math.Max(visCount, 1);
                if (visCount <= 1 && type != 13) visuals.Add(FxVisualName(vp));
                else
                {
                    var arr = Read(vp, n * 8);
                    for (int i = 0; i < n; i++) visuals.Add(FxVisualName(arr.Ptr(i * 8)));
                }
            }
            o.Add("visuals", visuals);
            if (type == 8 && vp != 0) o.Add("light", RawFxLight(vp));

            uint flags = e.UInt(0x118);
            var flagNames = new List<object>();
            for (int b = 0; b < 32; b++)
                if ((flags & (1u << b)) != 0) flagNames.Add(b < FxFlagNames.Length && FxFlagNames[b] != null ? FxFlagNames[b] : "bit" + b);
            o.Add("flags", "0x" + flags.ToString("x"));
            o.Add("flagNames", flagNames);
            o.Add("extraFlags", "0x" + e.UInt(0x11C).ToString("x"));

            o.Add("spawnLooping", IRange(e, 0x108));
            o.Add("spawnLoopingSpawnCount", IRange(e, 0x110));
            o.Add("spawnDelayMsec", IRange(e, 0x120));
            o.Add("lifeSpanMsec", IRange(e, 0x128));
            o.Add("spawnRange", Range(e, 0x130));
            o.Add("fadeInRange", Range(e, 0x138));
            o.Add("fadeOutRange", Range(e, 0x140));
            o.Add("spawnOrgX", Range(e, 0x148));
            o.Add("spawnOrgY", Range(e, 0x150));
            o.Add("spawnOrgZ", Range(e, 0x158));
            o.Add("spawnOffsetRadius", Range(e, 0x160));
            o.Add("spawnOffsetHeight", Range(e, 0x168));
            o.Add("spawnAnglePitch", Range(e, 0x170)); // radians
            o.Add("spawnAngleYaw", Range(e, 0x178));
            o.Add("spawnAngleRoll", Range(e, 0x180));
            o.Add("angleVelPitch", Range(e, 0x188));
            o.Add("angleVelYaw", Range(e, 0x190));
            o.Add("angleVelRoll", Range(e, 0x198));
            o.Add("initialRot", Range(e, 0x1A0));
            o.Add("gravity", Range(e, 0x1A8));
            o.Add("elasticity", Range(e, 0x1B0));
            o.Add("emitDist", Range(e, 0x1B8));
            o.Add("emitDistVariance", Range(e, 0x1C0));
            o.Add("collMins", FxVec3(e, 0x1D8));
            o.Add("collMaxs", FxVec3(e, 0x1E4));
            o.Add("attractorLocalPosition", FxVec3(e, 0x1F0));
            o.Add("billboardPivot", new object[] { e.Float(0x214), e.Float(0x218) });
            o.Add("alphaDissolve", e.Float(0x21C));
            o.Add("zFeather", e.Float(0x220));
            o.Add("falloffBeginAngle", e.Int(0x228));
            o.Add("falloffEndAngle", e.Int(0x22C));
            o.Add("spawnFrustumCullRadius", e.Float(0x234));
            o.Add("windinfluence", e.Float(0x240));
            o.Add("alphafadetimemsec", e.UShort(0x25C));
            o.Add("maxwind_mag", e.UShort(0x25E));
            o.Add("maxwind_interval", e.UShort(0x260));
            o.Add("maxwind_life", e.UShort(0x262));
            o.Add("atlas", new JObj
            {
                { "behavior", e.Byte(0x265) }, { "index", e.Byte(0x266) }, { "fps", e.Byte(0x267) }, { "loopCount", e.Byte(0x268) },
                { "colIndexBits", e.Byte(0x269) }, { "rowIndexBits", e.Byte(0x26A) }, { "indexRange", e.Byte(0x26B) },
            });
            o.Add("displacement", e.Byte(0x274));
            o.Add("lightingFrac", e.Byte(0x275) / 255.0);

            // visual samples: every float of both halves (FiggleFX skips 0x08, 0x18-0x1F, 0x24 and 0x20 outside lights;
            // 0x20 on sprites varies 0.01..1 - looks like a per-particle intensity, the half float the shaders multiply by)
            int visN = e.Byte(0x273) + 1;
            var vis = new List<object>();
            long vsp = e.Ptr(0x98);
            if (vsp != 0 && visN <= 256)
            {
                var s = Read(vsp, visN * FxVisualSampleSize);
                for (int i = 0; i < visN; i++)
                {
                    int b = i * FxVisualSampleSize;
                    vis.Add(new JObj { { "base", FxVisualHalf(s, b) }, { "amplitude", FxVisualHalf(s, b + 0x34) } });
                }
            }
            o.Add("visualSamples", vis);

            int velN = e.Byte(0x26F) + 1;
            var vel = new List<object>();
            long vlp = e.Ptr(0x88);
            if (vlp != 0 && velN <= 256)
            {
                var s = Read(vlp, velN * FxVelocitySampleSize);
                for (int i = 0; i < velN; i++)
                {
                    int b = i * FxVelocitySampleSize;
                    vel.Add(new JObj
                    {
                        { "vel0Base", FxVec3(s, b) }, { "vel0Amplitude", FxVec3(s, b + 0x0C) },
                        { "unknown_0x18", FxVec3(s, b + 0x18) }, { "unknown_0x24", FxVec3(s, b + 0x24) },
                        { "vel1Base", FxVec3(s, b + 0x30) }, { "vel1Amplitude", FxVec3(s, b + 0x3C) },
                        { "unknown_0x48", FxVec3(s, b + 0x48) }, { "unknown_0x54", FxVec3(s, b + 0x54) },
                    });
                }
            }
            o.Add("velocitySamples", vel);
            o.Add("sampleCounts", new JObj { { "velocity", velN }, { "inherit", e.Byte(0x270) + 1 }, { "attractor", e.Byte(0x271) + 1 }, { "visual", visN } });

            // research: every pointer in the element (effect / sound / trail references not decoded yet), with the asset name
            // it starts with when that resolves, plus the inherit / attractor samples and trail def as raw bytes
            var ptrs = new JObj();
            for (int off = 0; off < 0x108; off += 8)
            {
                long p = e.Ptr(off);
                if (p < 0x10000000000L || p > 0x7FF000000000L) continue;
                string name = null;
                try { name = N(Read(p, 8).Hash(0)); } catch (Exception) { }
                ptrs.Add("0x" + off.ToString("x3"), name ?? "ptr");
            }
            o.Add("pointers", ptrs);
            o.Add("inheritHex", SampleHex(e.Ptr(0x90), e.Byte(0x270) + 1, 0x10));
            o.Add("attractorHex", SampleHex(e.Ptr(0xA0), e.Byte(0x271) + 1, 0x10));
            if (type == 5) o.Add("trailHex", SampleHex(e.Ptr(0x80), 1, 0x60));
            o.Add("elemHex", Hex(e, 0, FxElemDefSize));
            return o;
        }

        // dynamicLight2's light: BO4 bakes the Radiant lightdef into its runtime form (FiggleFX only recovers the radius and
        // colour and writes the rest at defaults). Named fields come from comparing Brutus' lights (only the volumetric
        // chest spotlight sets +0x124 bit 16 and +0x12C); everything else non-zero is listed by offset.
        const int FxLightSize = 0x180;

        JObj RawFxLight(long p)
        {
            var l = Read(p, FxLightSize);
            uint flags = l.UInt(0x124);
            var o = new JObj
            {
                { "colorTimesIntensity", FxVec3(l, 0xB8) }, // linear RGB x intensity
                { "cosInnerAngle", l.Float(0xCC) },
                { "radius", l.Float(0xDC) },
                { "type", l.UInt(0x120) },
                { "flags", "0x" + flags.ToString("x") },
                { "volumetric", (flags & 0x10000) != 0 },
                { "volumetricIntensityBoost", l.Float(0x12C) },
            };
            var other = new JObj();
            for (int off = 0; off < FxLightSize; off += 4)
            {
                uint u = l.UInt(off);
                if (u == 0) continue;
                float f = l.Float(off);
                other.Add("0x" + off.ToString("x3"), Math.Abs(f) > 1e-5f && Math.Abs(f) < 1e7f ? (object)f : "0x" + u.ToString("x8"));
            }
            o.Add("fields", other);
            return o;
        }

        static JObj FxVisualHalf(Block s, int b)
        {
            return new JObj
            {
                { "color", new object[] { s.Byte(b), s.Byte(b + 1), s.Byte(b + 2), s.Byte(b + 3) } },
                { "rotation", s.Float(b + 0x04) },
                { "unknown_0x08", s.Float(b + 0x08) },
                { "size0", s.Float(b + 0x0C) },
                { "size1", s.Float(b + 0x10) },
                { "scale", s.Float(b + 0x14) },
                { "unknown_0x18", s.Float(b + 0x18) },
                { "unknown_0x1C", s.Float(b + 0x1C) },
                { "lightIntensity_or_intensity_0x20", s.Float(b + 0x20) },
                { "unknown_0x24", s.Float(b + 0x24) },
                { "lightRadius", s.Float(b + 0x28) },
                { "lightFov", s.Float(b + 0x2C) },
                { "childSizeScale", s.Float(b + 0x30) },
            };
        }
    }
}
