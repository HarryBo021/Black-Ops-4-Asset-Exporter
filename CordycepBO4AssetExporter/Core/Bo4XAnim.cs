using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ---- Animations (xanim, pool 3): listed on the Animations tab, exported against the animated model set up beside them
    // (body + head merged, arms + gun parented...) as BO3's .xanim_bin + xanim GDT entry, and / or .seanim / .cast for Maya.
    // Retail XAnimParts (0x140; the debug ELF's 0x108 is reordered), measured 2026-10-29 in Cordycep - every track of all 54
    // Saluki-exported Ray Gun Mk2 / prototype anims decodes exactly:
    //   +0x08 bone names (u32 script strings), +0x18 delta part (root motion), +0x38 notifies (0x28 each), +0x58 dataByte,
    //   +0x68 randomDataByte, +0x70 name hash, +0x80 floats (dataInt), +0x90 dataShort, +0x98 randomDataShort,
    //   +0xc0 framerate, +0xc4 frequency, +0xdc randomDataShort count (u16s), +0xe4 dataByte count, +0xe8 float count,
    //   +0xec dataShort count, +0xf4 randomDataByte count, +0xfc boneCount[10] (u16: rotation none / 2D / full / 2D static /
    //   full static, translation 8-bit / 16-bit / static / none, total), +0x110 notify count, +0x112 numBones, +0x114 last
    //   frame index, +0x118 bDelta, +0x119 bDelta3D, +0x11e bLoop, +0x11f bLoopSync, +0x120 anim kind (6 = additive: walk_f /
    //   jump / jump_land, as the Cordite's stock-style GDT has them; 1 viewmodel, 2 AI).
    // Bones are listed by rotation kind. Rotations: dataShort holds each keyed (2D, full) bone's key count - 1, dataByte its
    // key frames (dataShort when the anim has 256+ frames), randomDataShort the keys: 2D = float z (w = sqrt(1 - z^2), bit 30 its sign),
    // full = a packed u64 (smallest three: bits 0-1 index i, the largest component is (4 - i) % 4 and bit 63 its sign; the
    // next three components cyclically after it are 20-bit signed fields at bits 2 / 22 / 42, scaled to +-1/sqrt2).
    // Static rotations follow in dataShort (2D: a float, full: a packed u64). Translations: each bone by index (dataByte /
    // dataShort), 8-bit and 16-bit ones with key counts in dataShort, frames in dataByte, mins + size in the floats and
    // the xyz keys in randomDataByte (8-bit) / randomDataShort (16-bit, after the rotations); static ones are 3 floats; none
    // keep the model's rest. Rotation-none bones are identity (as Saluki writes them). Inches.
    // Delta part: +0 translation (u16 key count - 1, byte small (8-bit keys), then a vec3 when static, else mins, size, keys
    // pointer and the frame indices inline), +8 yaw (u16 key count - 1, then a float z when static, else the keys pointer
    // and frame indices inline), +0x10 full quats (bDelta3D).
    // Notify: +0 name hash, +0x10 name (script string, when there's no hash), +0x14 tag, +0x1c type (script string: sound,
    // 2d sound, rumble, footstep, self notify...), +0x20 time (fraction of the anim). Sounds export as sndnt#<alias>,
    // rumbles as rmbnt#<rumble> (BO3's xanimnt conventions); BO3 adds "end" itself.
    public sealed partial class Bo4AssetExporter
    {
        public const int XAnimSize = 0x140;

        public sealed class AnimTrack
        {
            public readonly List<int> Frames = new List<int>();
            public readonly List<double[]> Values = new List<double[]>();
        }

        public sealed class AnimNote { public int Frame; public string Name; }

        public sealed class AnimData
        {
            public string Name;
            public double Fps;
            public int FrameCount;
            public bool Loop, LoopSync, Delta, Delta3D, Additive;
            /// <summary>+0x120: 1 viewmodel, 2 AI, 6 additive.</summary>
            public int Kind;
            public List<string> Bones = new List<string>();
            /// <summary>Bone -> local rotation keys (quaternions xyzw) / translation keys (inches). A bone with no translation track
            /// keeps its rest translation.</summary>
            public Dictionary<string, AnimTrack> Rot = new Dictionary<string, AnimTrack>(), Trans = new Dictionary<string, AnimTrack>();
            /// <summary>Root motion (delta anims): tag_origin's translation / rotation keys.</summary>
            public AnimTrack DeltaTrans, DeltaRot;
            public List<AnimNote> Notes = new List<AnimNote>();
        }

        static string DescribeXAnim(Block h)
        {
            int frames = h.UShort(0x114) + 1, bones = h.UShort(0x112);
            float fps = h.Float(0xc0);
            var flags = new List<string>();
            if (h.Byte(0x118) != 0) flags.Add("delta");
            if (h.Byte(0x120) == 6) flags.Add("additive");
            if (h.Byte(0x11e) != 0) flags.Add("looping");
            return string.Format("{0} frames at {1} fps, {2} bones{3}", frames, F(fps), bones, flags.Count > 0 ? ", " + string.Join(", ", flags) : "");
        }

        /// <summary>The bones an animation drives, in its order.</summary>
        public List<string> AnimBoneNames(long header)
        {
            var h = Read(header, XAnimSize);
            int n = h.UShort(0x112);
            var list = new List<string>(n);
            if (n == 0) return list;
            var names = Read(h.Ptr(0x08), n * 4);
            for (int i = 0; i < n; i++) list.Add(ScrStringOr(names, i * 4));
            return list;
        }

        public AnimData ReadAnim(long header, string name)
        {
            var h = Read(header, XAnimSize);
            var a = new AnimData
            {
                Name = name, Fps = h.Float(0xc0), FrameCount = h.UShort(0x114) + 1,
                Delta = h.Byte(0x118) != 0, Delta3D = h.Byte(0x119) != 0, Loop = h.Byte(0x11e) != 0, LoopSync = h.Byte(0x11f) != 0, Additive = h.Byte(0x120) == 6, Kind = h.Byte(0x120),
            };
            a.Bones = AnimBoneNames(header);
            var bc = Enumerable.Range(0, 10).Select(i => (int)h.UShort(0xfc + i * 2)).ToArray();
            int nb = h.UShort(0x112), last = a.FrameCount - 1;
            var db = ReadArray(h.Ptr(0x58), h.Int(0xe4), 1); var ds = ReadArray(h.Ptr(0x90), h.Int(0xec), 2); var fl = ReadArray(h.Ptr(0x80), h.Int(0xe8), 4);
            var rds = ReadArray(h.Ptr(0x98), h.Int(0xdc), 2); var rdb = ReadArray(h.Ptr(0x68), h.Int(0xf4), 1);
            int pdb = 0, pds = 0, pfl = 0, prds = 0, prdb = 0;
            bool wideFrames = a.FrameCount > 256, wideIdx = nb > 256;
            Func<int> u16 = () => ds.UShort(2 * pds++);
            Func<int> frame = () => wideFrames ? u16() : db.Byte(pdb++);
            Func<int> boneIdx = () => wideIdx ? u16() : db.Byte(pdb++);
            var names = a.Bones;

            // rotations: none, 2D, full (keyed), 2D static, full static
            for (int i = 0; i < bc[0]; i++) a.Rot[names[i]] = Single(0, 0, 0, 1);
            int keyedCount = bc[1] + bc[2];
            var counts = new int[keyedCount];
            for (int i = 0; i < keyedCount; i++) counts[i] = u16() + 1;
            var keyed = new AnimTrack[keyedCount];
            for (int i = 0; i < keyedCount; i++) { keyed[i] = new AnimTrack(); for (int k = 0; k < counts[i]; k++) keyed[i].Frames.Add(frame()); a.Rot[names[bc[0] + i]] = keyed[i]; }
            for (int i = 0; i < bc[1]; i++) for (int k = 0; k < counts[i]; k++) { keyed[i].Values.Add(Quat2D((uint)rds.Int(prds))); prds += 4; }
            for (int i = bc[1]; i < keyedCount; i++) for (int k = 0; k < counts[i]; k++) { keyed[i].Values.Add(Quat64((ulong)rds.Ptr(prds))); prds += 8; }
            int s0 = bc[0] + keyedCount;
            for (int i = 0; i < bc[3]; i++) { a.Rot[names[s0 + i]] = Single(Quat2D((uint)ds.Int(pds * 2))); pds += 2; }
            for (int i = 0; i < bc[4]; i++) { a.Rot[names[s0 + bc[3] + i]] = Single(Quat64((ulong)ds.Ptr(pds * 2))); pds += 4; }

            // translations: 8-bit, 16-bit (keyed, by bone index), static, none
            int tk = bc[5] + bc[6];
            var tcounts = new int[tk];
            for (int i = 0; i < tk; i++) tcounts[i] = u16() + 1;
            for (int i = 0; i < tk; i++)
            {
                var t = new AnimTrack();
                string bone = names[boneIdx()];
                for (int k = 0; k < tcounts[i]; k++) t.Frames.Add(frame());
                double[] mins = { fl.Float(pfl), fl.Float(pfl + 4), fl.Float(pfl + 8) }, size = { fl.Float(pfl + 12), fl.Float(pfl + 16), fl.Float(pfl + 20) };
                pfl += 24;
                for (int k = 0; k < tcounts[i]; k++)
                {
                    var v = new double[3];
                    for (int c = 0; c < 3; c++)
                        if (i < bc[5]) v[c] = mins[c] + size[c] * rdb.Byte(prdb++);
                        else { v[c] = mins[c] + size[c] * rds.UShort(prds); prds += 2; }
                    t.Values.Add(v);
                }
                a.Trans[bone] = t;
            }
            for (int i = 0; i < bc[7]; i++) { string bone = names[boneIdx()]; a.Trans[bone] = Single(fl.Float(pfl), fl.Float(pfl + 4), fl.Float(pfl + 8)); pfl += 12; }
            for (int i = 0; i < bc[8]; i++) boneIdx(); // none: the rest translation

            if (a.Delta && Plausible(h.Ptr(0x18))) ReadDelta(a, h.Ptr(0x18));
            ReadNotes(a, h);
            return a;
        }

        static AnimTrack Single(params double[] v) { var t = new AnimTrack(); t.Frames.Add(0); t.Values.Add(v); return t; }

        // a 2D (yaw) key: the float z, with bit 30 - never set in a float of magnitude <= 1 - the sign of w (turns past 180)
        static double[] Quat2D(uint raw)
        {
            double z = BitConverter.ToSingle(BitConverter.GetBytes(raw & ~0x40000000u), 0);
            return new[] { 0, 0, z, Math.Sqrt(Math.Max(0, 1 - z * z)) * ((raw & 0x40000000u) != 0 ? -1 : 1) };
        }

        static double[] Quat64(ulong v)
        {
            int idx = (int)(v & 3), big = (4 - idx) & 3;
            var q = new double[4]; double s = 0;
            for (int k = 0; k < 3; k++)
            {
                long f = (long)((v >> (2 + k * 20)) & 0xFFFFF);
                if (f >= 1L << 19) f -= 1L << 20;
                q[(big + 1 + k) & 3] = f / (double)(1L << 19) / Math.Sqrt(2);
            }
            for (int c = 0; c < 4; c++) s += q[c] * q[c];
            q[big] = Math.Sqrt(Math.Max(0, 1 - s)) * ((v >> 63) != 0 ? -1 : 1);
            return q;
        }

        void ReadDelta(AnimData a, long p)
        {
            var d = Read(p, 0x18);
            bool wide = a.FrameCount > 256;
            long tp = d.Ptr(0), qp = d.Ptr(8), q3 = d.Ptr(0x10);
            if (Plausible(tp))
            {
                var t = Read(tp, 0x28);
                int n = t.UShort(0) + 1; bool small = t.Byte(2) != 0;
                var track = new AnimTrack();
                if (n == 1) { track.Frames.Add(0); track.Values.Add(new double[] { t.Float(8), t.Float(12), t.Float(16) }); }
                else
                {
                    var idx = Read(tp + 0x28, n * (wide ? 2 : 1));
                    var keys = Read(t.Ptr(0x20), n * 3 * (small ? 1 : 2));
                    for (int k = 0; k < n; k++)
                    {
                        track.Frames.Add(wide ? idx.UShort(k * 2) : idx.Byte(k));
                        var v = new double[3];
                        for (int c = 0; c < 3; c++) v[c] = t.Float(8 + c * 4) + t.Float(0x14 + c * 4) * (small ? keys.Byte(k * 3 + c) : keys.UShort((k * 3 + c) * 2));
                        track.Values.Add(v);
                    }
                }
                a.DeltaTrans = track;
            }
            // yaw only (z, w), or full quats for 3D deltas
            bool full = Plausible(q3);
            long rp = full ? q3 : qp;
            if (Plausible(rp))
            {
                var q = Read(rp, 0x18);
                int n = q.UShort(0) + 1;
                var track = new AnimTrack();
                if (n == 1) { track.Frames.Add(0); track.Values.Add(full ? Quat64((ulong)q.Ptr(8)) : Quat2D((uint)q.Int(8))); }
                else
                {
                    var idx = Read(rp + 0x10, n * (wide ? 2 : 1));
                    var keys = Read(q.Ptr(8), n * (full ? 8 : 4));
                    for (int k = 0; k < n; k++)
                    {
                        track.Frames.Add(wide ? idx.UShort(k * 2) : idx.Byte(k));
                        track.Values.Add(full ? Quat64((ulong)keys.Ptr(k * 8)) : Quat2D((uint)keys.Int(k * 4)));
                    }
                }
                a.DeltaRot = track;
            }
        }

        void ReadNotes(AnimData a, Block h)
        {
            int n = h.UShort(0x110);
            if (n <= 0 || !Plausible(h.Ptr(0x38))) return;
            var d = ReadArray(h.Ptr(0x38), n, 0x28);
            for (int i = 0; i < n; i++)
            {
                int o = i * 0x28;
                long hash = d.Hash(o);
                string name = hash != 0 ? N(hash) : ScrString(d, o + 0x10) ?? "";
                string type = ScrString(d, o + 0x1c) ?? "";
                int frame = NoteFrame(d.Float(o + 0x20), a.FrameCount);
                if (name.Length == 0 || (name == "end" || name == "loop_end") && frame >= a.FrameCount - 1) continue; // BO3 adds these itself
                if (type == "sound" || type == "2d sound") name = "sndnt#" + Bo3AliasName(name); // _t8 when BO3 has the alias name
                else if (type == "rumble")
                {
                    // the name the rumble's own export writes it under (BO3's, plain, or _t8 - SupportRef)
                    long rh; string rn = hash != 0 && rumbleByHash.TryGetValue(hash, out rh) ? SupportRef(Bo4AssetType.Rumble, rh) : "";
                    name = "rmbnt#" + (rn.Length > 0 ? rn : name);
                }
                a.Notes.Add(new AnimNote { Frame = Math.Max(0, Math.Min(a.FrameCount - 1, frame)), Name = name });
            }
        }

        /// <summary>The sound alias name hashes an anim's sound / 2d sound notetracks play (exported as sndnt#&lt;alias&gt;).</summary>
        public List<long> AnimSoundHashes(long anim)
        {
            var r = new List<long>();
            var h = Read(anim, XAnimSize);
            int n = h.UShort(0x110);
            if (n <= 0 || !Plausible(h.Ptr(0x38))) return r;
            var d = ReadArray(h.Ptr(0x38), n, 0x28);
            for (int i = 0; i < n; i++)
            {
                string type = ScrString(d, i * 0x28 + 0x1c);
                if ((type == "sound" || type == "2d sound") && d.Hash(i * 0x28) != 0) r.Add(d.Hash(i * 0x28));
            }
            return r;
        }

        /// <summary>The rumble name hashes an anim's rumble notetracks play (exported as rmbnt#&lt;rumble&gt;).</summary>
        public List<long> AnimRumbleHashes(long anim)
        {
            var r = new List<long>();
            var h = Read(anim, XAnimSize);
            int n = h.UShort(0x110);
            if (n <= 0 || !Plausible(h.Ptr(0x38))) return r;
            var d = ReadArray(h.Ptr(0x38), n, 0x28);
            for (int i = 0; i < n; i++)
                if (ScrString(d, i * 0x28 + 0x1c) == "rumble" && d.Hash(i * 0x28) != 0) r.Add(d.Hash(i * 0x28));
            return r;
        }

        // rumble (pool 65) headers by name hash - a notetrack names its rumble, it doesn't point at it
        Dictionary<long, long> rumbleByHash = new Dictionary<long, long>();

        public void SetRumbleHeaders(IEnumerable<long> headers)
        {
            var map = new Dictionary<long, long>();
            foreach (long h in headers)
                try { map[Read(h, 8).Hash(0)] = h; } catch (Exception) { }
            rumbleByHash = map;
        }

        /// <summary>The rumbles a weapon's view anims' notetracks play (loaded ones).</summary>
        IEnumerable<long> WeaponAnimRumbles(long weapon)
        {
            var r = new HashSet<long>();
            foreach (long a in WeaponViewAnims(weapon))
                try { foreach (long hash in AnimRumbleHashes(a)) { long h; if (rumbleByHash.TryGetValue(hash, out h)) r.Add(h); } }
                catch (Exception) { }
            return r;
        }

        public static Func<float, int, int> NoteFrame = (t, frames) => (int)Math.Round(t * (frames - 1));

        // ------------------------------------------------------------------ sampling

        static int KeyBefore(AnimTrack t, int frame)
        {
            int lo = 0;
            for (int k = 0; k < t.Frames.Count; k++) if (t.Frames[k] <= frame) lo = k; else break;
            return lo;
        }

        /// <summary>A translation at a frame: linear between its keys.</summary>
        public static double[] SampleTrans(AnimTrack t, int frame)
        {
            int k = KeyBefore(t, frame);
            if (k + 1 >= t.Frames.Count || t.Frames[k] >= frame) return t.Values[k];
            double f = (frame - t.Frames[k]) / (double)(t.Frames[k + 1] - t.Frames[k]);
            var a = t.Values[k]; var b = t.Values[k + 1];
            return new[] { a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, a[2] + (b[2] - a[2]) * f };
        }

        /// <summary>A rotation at a frame: spherical between its keys.</summary>
        public static double[] SampleRot(AnimTrack t, int frame)
        {
            int k = KeyBefore(t, frame);
            if (k + 1 >= t.Frames.Count || t.Frames[k] >= frame) return t.Values[k];
            double f = (frame - t.Frames[k]) / (double)(t.Frames[k + 1] - t.Frames[k]);
            return Slerp(t.Values[k], t.Values[k + 1], f);
        }

        static double[] Slerp(double[] a, double[] b, double f)
        {
            double dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
            var bb = (double[])b.Clone();
            if (dot < 0) { dot = -dot; for (int i = 0; i < 4; i++) bb[i] = -bb[i]; }
            double wa, wb;
            if (dot > 0.9995) { wa = 1 - f; wb = f; }
            else { double th = Math.Acos(dot), s = Math.Sin(th); wa = Math.Sin((1 - f) * th) / s; wb = Math.Sin(f * th) / s; }
            var r = new double[4]; double len = 0;
            for (int i = 0; i < 4; i++) { r[i] = a[i] * wa + bb[i] * wb; len += r[i] * r[i]; }
            len = Math.Sqrt(len);
            for (int i = 0; i < 4; i++) r[i] /= len;
            return r;
        }

        // ------------------------------------------------------------------ the animated model

        /// <summary>One part of an animated model: a model's skeleton, merged into the part before it (same-name joints become
        /// one) or parented to one of its joints, or the root.</summary>
        public sealed class RigInput
        {
            public string Model; public List<ModelBone> Bones; public string Mode; public string Parent; public string Joint;
            /// <summary>Parent to: where the model's root sits in the joint's space (inches) and its turn (pitch, yaw, roll -
            /// BO3's order: yaw about Z, pitch about Y, roll about X), as an attachment unique places an attachment.</summary>
            public double[] Offset, Rotation;
        }

        /// <summary>The animated model's skeleton: the root part's bones, then each other part's - merged ones by name (a joint
        /// both have keeps the first one's place), parented ones under their joint (their root at it, as BO4 attaches a
        /// model to a tag). World space, normal bones before cosmetic ones (BO3's NUMCOSMETICS).</summary>
        public static List<ModelBone> BuildAnimatedModel(IList<RigInput> parts, List<string> notes)
        {
            var bones = new List<ModelBone>();
            var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Func<ModelBone, int, ModelBone> copy = (b, parent) => new ModelBone { Name = b.Name, Parent = parent, Cosmetic = b.Cosmetic, Pos = (double[])b.Pos.Clone(), Rot = (double[])b.Rot.Clone() };
            foreach (var p in parts.Where(p => p.Bones != null))
            {
                // parented parts move to their joint: world' = joint * world
                double[] jp = { 0, 0, 0 }, jr = { 0, 0, 0, 1 };
                bool moved = false;
                if (bones.Count > 0 && p.Mode == "Parent to")
                {
                    int j;
                    if (p.Joint != null && index.TryGetValue(p.Joint, out j))
                    {
                        jp = bones[j].Pos; jr = bones[j].Rot; moved = true;
                        if (p.Offset != null) jp = Add(jp, QRotate(jr, p.Offset));
                        if (p.Rotation != null) jr = QMul(jr, AnglesQuat(p.Rotation));
                    }
                    else notes.Add(p.Model + ": its joint isn't set - parented at the root");
                }
                // merged parts line up on the first joint both have: its own joints are carried from its space into the animated
                // model's. A Brutus head shares the body's space (identity); a view mag is modelled around its tag_clip, so
                // without this its tag_bullet_mover_animate chain stayed at the mag's origin (the Cordite's bullets in your face)
                if (bones.Count > 0 && p.Mode != "Parent to")
                {
                    var anchor = p.Bones.FirstOrDefault(b => index.ContainsKey(b.Name));
                    if (anchor != null)
                    {
                        var at0 = bones[index[anchor.Name]];
                        jr = QMul(at0.Rot, QConj(anchor.Rot));
                        jp = Add(at0.Pos, QRotate(jr, new[] { -anchor.Pos[0], -anchor.Pos[1], -anchor.Pos[2] }));
                        moved = Math.Abs(jp[0]) + Math.Abs(jp[1]) + Math.Abs(jp[2]) > 1e-6 || Math.Abs(Math.Abs(jr[3]) - 1) > 1e-9;
                    }
                }
                bool parented = p.Mode == "Parent to";
                var map = new int[p.Bones.Count];
                for (int i = 0; i < p.Bones.Count; i++)
                {
                    var b = p.Bones[i];
                    int at;
                    if (index.TryGetValue(b.Name, out at)) { map[i] = at; continue; } // a joint both have: the first one's
                    int parent = b.Parent >= 0 ? map[b.Parent] : bones.Count == 0 ? -1 : parented && moved ? index[p.Joint] : 0;
                    var nb = copy(b, parent);
                    if (moved) { nb.Pos = Add(jp, QRotate(jr, b.Pos)); nb.Rot = QMul(jr, b.Rot); }
                    index[b.Name] = map[i] = bones.Count;
                    bones.Add(nb);
                }
            }
            // normal bones first, then cosmetic ones (parents keep their order)
            var order = bones.Select((b, i) => i).OrderBy(i => bones[i].Cosmetic ? 1 : 0).ThenBy(i => i).ToList();
            var at2 = new int[bones.Count];
            for (int k = 0; k < order.Count; k++) at2[order[k]] = k;
            return order.Select(i => { var b = bones[i]; b.Parent = b.Parent < 0 ? -1 : at2[b.Parent]; return b; }).ToList();
        }

        static double[] Add(double[] a, double[] b) { return new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] }; }

        // BO3 / CoD angles (pitch, yaw, roll in degrees) as a quaternion: yaw about Z, then pitch about Y, then roll about X
        public static double[] AnglesQuat(double[] pyr)
        {
            Func<int, double, double[]> axis = (ax, deg) => { double h = deg * Math.PI / 360; var q = new double[] { 0, 0, 0, Math.Cos(h) }; q[ax] = Math.Sin(h); return q; };
            return QMul(QMul(axis(2, pyr[1]), axis(1, pyr[0])), axis(0, pyr[2]));
        }

        /// <summary>The animated model as BO3's .xmodel_bin: the skeleton only (APE's xanim "model": the base pose).</summary>
        public byte[] AnimatedModelBin(string name, List<ModelBone> bones)
        {
            bones = BreadthFirst(bones);
            var m = new ModelData { Name = name, Bones = bones, CosmeticCount = bones.Count(b => b.Cosmetic) };
            return XModelBin(m, new List<GeomSurf>(), "animated model");
        }

        /// <summary>The bones level by level - roots, then their children, then theirs (each level in the original order) - as
        /// Maya / CoDMayaTools write them; normal bones before cosmetic ones. The user's working Cordite animated model (Maya) is
        /// in this order; the depth-first one with the same bones and rest pose didn't animate in game (2026-10-31).</summary>
        public static List<ModelBone> BreadthFirst(List<ModelBone> bones)
        {
            var kids = new List<int>[bones.Count];
            for (int i = 0; i < bones.Count; i++) kids[i] = new List<int>();
            var order = new List<int>();
            for (int pass = 0; pass < 2; pass++) // normal bones, then cosmetic ones
            {
                bool cos = pass == 1;
                var level = Enumerable.Range(0, bones.Count).Where(i => bones[i].Cosmetic == cos && (bones[i].Parent < 0 || bones[bones[i].Parent].Cosmetic != cos)).ToList();
                while (level.Count > 0)
                {
                    order.AddRange(level);
                    var set = new HashSet<int>(level);
                    level = Enumerable.Range(0, bones.Count).Where(i => bones[i].Cosmetic == cos && bones[i].Parent >= 0 && set.Contains(bones[i].Parent)).ToList();
                }
            }
            if (order.Count != bones.Count) return bones; // a loop / bad parent: keep as is
            var at = new int[bones.Count];
            for (int k = 0; k < order.Count; k++) at[order[k]] = k;
            return order.Select(i => new ModelBone { Name = bones[i].Name, Parent = bones[i].Parent < 0 ? -1 : at[bones[i].Parent], Cosmetic = bones[i].Cosmetic, Pos = bones[i].Pos, Rot = bones[i].Rot }).ToList();
        }

        /// <summary>The animated model's xmodel GDT entry (type animated, the skeleton .xmodel_bin).</summary>
        public static string AnimatedModelGdt(string name, string binPath)
        {
            var f = XModelGdtDefaults();
            Action<string, string> set = (k, v) => { int i = f.FindIndex(p => p.Key == k); f[i] = new KeyValuePair<string, string>(k, v); };
            set("filename", binPath.Replace("\\", "\\\\"));
            set("type", "animated");
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("\t\"" + name + "\" ( \"xmodel.gdf\" )");
            sb.AppendLine("\t{");
            foreach (var kv in f) sb.AppendLine("\t\t\"" + kv.Key + "\" \"" + kv.Value + "\"");
            sb.AppendLine("\t}");
            sb.AppendLine("}");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ evaluating an anim on the animated model

        /// <summary>Every bone's local rotation / translation at a frame (the rest pose where the anim has nothing; additive
        /// anims on top of it; tag_origin from the root motion).</summary>
        /// <summary>Viewmodel joints whose anim translation is an offset from the model's rest rather than the position itself -
        /// an engine convention BO4's anim data doesn't mark (Saluki's casts override them to "relative" too). AI anims (kind 2)
        /// store every translation that way: all 82 of Brutus's match the user's Saluki / Maya-made .xanim_bins only as offsets
        /// (his j_mainroot keys are ~0, the model has it 42 in up).</summary>
        public static readonly HashSet<string> RelativeTranslationBones = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "tag_aim", "tag_weapon", "tag_weapon_le" };

        public static Func<AnimData, string, bool> TranslationRelative = (a, n) => a.Kind == 2 || RelativeTranslationBones.Contains(n);

        static void LocalPose(AnimData a, List<ModelBone> bones, double[][] restT, double[][] restR, int frame, double[][] lt, double[][] lr)
        {
            // translations that are offsets from the rest: AI anims' all, viewmodels' tag_weapon and everything under it (the
            // gun's parts - Saluki's relative override on tag_weapon covers its children, as Cast applies it; their keys only
            // make sense on the rest: tag_ik_loc_le's is (2.3, -3.6, -0.4) on a rest of (0, 6, 0))
            var rel = new bool[bones.Count];
            for (int i = 0; i < bones.Count; i++)
                rel[i] = TranslationRelative(a, bones[i].Name) || bones[i].Parent >= 0 && rel[bones[i].Parent] && a.Kind != 2;
            for (int i = 0; i < bones.Count; i++)
            {
                string n = bones[i].Name;
                AnimTrack rt, tt;
                bool hasR = a.Rot.TryGetValue(n, out rt), hasT = a.Trans.TryGetValue(n, out tt);
                if (a.Additive)
                {
                    lr[i] = hasR ? QMul(restR[i], SampleRot(rt, frame)) : restR[i];
                    lt[i] = hasT ? Add(restT[i], SampleTrans(tt, frame)) : restT[i];
                }
                else
                {
                    lr[i] = hasR ? SampleRot(rt, frame) : restR[i];
                    lt[i] = hasT ? (rel[i] ? Add(restT[i], SampleTrans(tt, frame)) : SampleTrans(tt, frame)) : restT[i];
                }
                if (bones[i].Parent < 0 && a.Delta)
                {
                    if (a.DeltaTrans != null) lt[i] = SampleTrans(a.DeltaTrans, frame);
                    if (a.DeltaRot != null) lr[i] = SampleRot(a.DeltaRot, frame);
                }
            }
        }
        static void RestLocal(List<ModelBone> bones, out double[][] t, out double[][] r)
        {
            t = new double[bones.Count][]; r = new double[bones.Count][];
            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                if (b.Parent < 0) { t[i] = b.Pos; r[i] = b.Rot; continue; }
                var p = bones[b.Parent]; var inv = QConj(p.Rot);
                t[i] = QRotate(inv, new[] { b.Pos[0] - p.Pos[0], b.Pos[1] - p.Pos[1], b.Pos[2] - p.Pos[2] });
                r[i] = QMul(inv, b.Rot);
            }
        }

        /// <summary>The bones of the anim the animated model doesn't have.</summary>
        public static List<string> AnimBonesMissing(AnimData a, List<ModelBone> bones)
        {
            var have = new HashSet<string>(bones.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
            return a.Bones.Where(b => !have.Contains(b)).ToList();
        }

        // ------------------------------------------------------------------ .xanim_bin (BO3)
        // PyCoD's xbin anim blocks (xbin.py __xbin_writefile_anim_internal__, what CoDMayaTools writes): parts, framerate, frame
        // count, then per frame each part's world OFFSET (inches) and X / Y / Z axes (as the .xmodel_bin's bones), notes.

        /// <summary>The anim as BO3's .xanim_bin on the animated model; parts = the joints to export (null: all).</summary>
        public byte[] XAnimBin(AnimData a, List<ModelBone> bones, ICollection<string> parts, ConversionRig conv = null)
        {
            var poser = new Poser(a, bones, conv);
            var outBones = poser.Bones;
            var pidx = Enumerable.Range(0, outBones.Count).Where(i => parts == null || parts.Contains(outBones[i].Name)).ToList();
            var x = new XBin();
            x.H(0xC355); x.Pad2(); x.Str("Exported by Black Ops 4 Asset Exporter from Black Ops 4's " + a.Name + (conv != null ? " (through " + conv.Name + ")" : ""));
            x.H(0x7AAC); x.Pad2();
            x.I16(0x24D1, 3);
            x.I16(0x9279, pidx.Count);
            for (int k = 0; k < pidx.Count; k++) { x.I16(0x360B, k); x.Str(outBones[pidx[k]].Name); }
            x.I16(0x92D3, (int)Math.Round(a.Fps));
            x.I32(0xB917, a.FrameCount);
            int[] tags = { 0xDCFD, 0xCCDC, 0xFCBF };
            for (int f = 0; f < a.FrameCount; f++)
            {
                double[][] wt, wr; poser.World(f, out wt, out wr);
                x.I32(0xC723, f);
                for (int k = 0; k < pidx.Count; k++)
                {
                    int i = pidx[k];
                    x.I16(0x745A, k);
                    x.Floats(0x9383, wt[i][0], wt[i][1], wt[i][2]);
                    var ax = QAxes(wr[i]);
                    for (int r = 0; r < 3; r++) { x.H(tags[r]); x.Short(ax[r][0]); x.Short(ax[r][1]); x.Short(ax[r][2]); }
                }
            }
            x.I16(0x7A6C, a.Notes.Count);
            foreach (var n in a.Notes) { x.H(0x1675); x.Pad2(); x.Int(n.Frame); x.Str(n.Name); }
            var raw = x.Bytes();
            var outp = new MemoryStream();
            outp.Write(Encoding.ASCII.GetBytes("*LZ4*"), 0, 5);
            outp.Write(BitConverter.GetBytes(raw.Length), 0, 4);
            var packed = Lz4.Compress(raw);
            outp.Write(packed, 0, packed.Length);
            return outp.ToArray();
        }

        // ------------------------------------------------------------------ posing (and converting) the animated model

        /// <summary>The skeleton an anim is written on: the animated model, or - through a conversion rig - the rig's target
        /// skeleton (e.g. Blak's t7 joints, namespace dropped) plus the animated model's joints the rig doesn't have (a gun:
        /// each hangs under the target joint named like its own parent, so tag_weapon follows t7 tag_weapon_right). Rest pose =
        /// the rig's for its joints, the animated model's (relative to their parent) for the rest.</summary>
        public static List<ModelBone> ConvertedSkeleton(List<ModelBone> bones, ConversionRig conv)
        {
            return new Poser(null, bones, conv).Bones;
        }

        /// <summary>The bones a conversion rig needs from the animated model that it doesn't have.</summary>
        public static List<string> ConversionSourcesMissing(List<ModelBone> bones, ConversionRig conv)
        {
            var have = new HashSet<string>(bones.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
            return conv.SourceJoints().Where(s => !have.Contains(s)).ToList();
        }

        /// <summary>
        /// The joints an anim should be written with through a conversion rig (Animations tab > joints > Auto), from what the
        /// anim drives - as Blak's README has them picked by hand: a joint written is keyed, so in BO3 it overrides whatever
        /// else plays on it. A target joint goes in when the anim drives its source; a model joint (gun, attachments) when the
        /// anim has it. Joints nothing drives ride along: under an included one (sleeves, the gun's static tags), or above one
        /// (tag_cambone above tag_camera), and the rig joint right above an anim-driven one (tag_torso above the shoulders).
        /// The rig's root (tag_view) only when the anim drives a single joint - Blak's ADS /
        /// bob rule (tag_view + tag_torso); full anims leave it and tag_ads out.
        /// </summary>
        public static HashSet<string> AutoJoints(AnimData a, List<ModelBone> bones, ConversionRig conv)
        {
            var poser = new Poser(null, bones, conv);
            var ob = poser.Bones;
            var anim = new HashSet<string>(a.Bones, StringComparer.OrdinalIgnoreCase);
            var inc = new bool[ob.Count];
            var drivenByRig = new bool[ob.Count];
            for (int i = 0; i < ob.Count; i++)
            {
                if (i < conv.Joints.Count)
                {
                    var d = conv.Joints[i].Driver;
                    drivenByRig[i] = d != null;
                    inc[i] = d != null && d.Sources.Any(anim.Contains);
                }
                else inc[i] = anim.Contains(ob[i].Name);
            }
            int driven = inc.Count(v => v);
            // the rig joint right above an anim-driven one (tag_torso above the shoulders - Blak exports tag_torso's hierarchy);
            // not for single-joint anims (ADS: tag_ads above tag_torso stays out)
            if (driven > 1)
            {
                var byAnim = (bool[])inc.Clone();
                for (int i = 0; i < ob.Count; i++) { int p = ob[i].Parent; if (byAnim[i] && p > 0 && drivenByRig[p]) inc[p] = true; }
            }
            // ride along: undriven joints not in the anim under an included one (parents come first)
            for (int i = 0; i < ob.Count; i++)
                if (!inc[i] && !drivenByRig[i] && !anim.Contains(ob[i].Name) && ob[i].Parent >= 0 && inc[ob[i].Parent]) inc[i] = true;
            // and undriven joints above included ones (not the root) - only when the climb ends on a joint the anim writes (or
            // the root): ending on a rig joint it doesn't drive, they'd be written frozen at the rest pose. The Saug's left
            // reload drives tag_ik_loc_le, which the right gun has too: climbing to its tag_weapon (stopping at the undriven
            // tag_weapon_right) pinned the right gun out of view for the whole reload (2026-11-03)
            for (int i = ob.Count - 1; i >= 0; i--)
            {
                if (!inc[i]) continue;
                var chain = new List<int>(); int p = ob[i].Parent;
                for (; p > 0 && !inc[p] && !drivenByRig[p]; p = ob[p].Parent) chain.Add(p);
                if (p <= 0 || inc[p]) foreach (int c in chain) inc[c] = true;
            }
            if (driven == 1 && ob.Count > 0) inc[0] = true;
            return new HashSet<string>(Enumerable.Range(0, ob.Count).Where(i => inc[i]).Select(i => ob[i].Name), StringComparer.OrdinalIgnoreCase);
        }
        sealed class Poser
        {
            readonly AnimData a; readonly List<ModelBone> src; readonly ConversionRig conv;
            readonly double[][] restT, restR;
            public readonly List<ModelBone> Bones = new List<ModelBone>();
            readonly int[] fromSource; // output bone -> the animated model's bone it copies (-1: a rig joint)
            readonly Dictionary<string, int> srcIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            public Poser(AnimData a, List<ModelBone> src, ConversionRig conv)
            {
                this.a = a; this.src = src; this.conv = conv;
                RestLocal(src, out restT, out restR);
                for (int i = 0; i < src.Count; i++) srcIndex[src[i].Name] = i;
                if (conv == null) { Bones = src; fromSource = Enumerable.Range(0, src.Count).ToArray(); return; }
                var outIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var from = new List<int>();
                foreach (var j in conv.Joints)
                {
                    var m = j.World;
                    Bones.Add(new ModelBone { Name = j.Name, Parent = j.Parent, Pos = new[] { m[12], m[13], m[14] }, Rot = ConversionRig.MatQuat(m) });
                    outIndex[j.Name] = Bones.Count - 1; from.Add(-1);
                }
                // the animated model's own joints the rig doesn't have, under the rig joint named like their parent - the models'
                // (gun, attachments), not the rig's own source-only joints (Blak's T8 j_clavicle / tag_accessory: no T7 twin)
                var rigSource = new HashSet<string>(conv.SourceBones.Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < src.Count; i++)
                {
                    var b = src[i];
                    if (outIndex.ContainsKey(b.Name) || rigSource.Contains(b.Name)) continue;
                    string attach;
                    int parent = conv.Attach.TryGetValue(b.Name, out attach) && outIndex.ContainsKey(attach) ? outIndex[attach]
                        : b.Parent >= 0 && outIndex.ContainsKey(src[b.Parent].Name) ? outIndex[src[b.Parent].Name] : 0;
                    var pb = Bones[parent];
                    var pos = Add(pb.Pos, QRotate(pb.Rot, restT[i])); var rot = QMul(pb.Rot, restR[i]);
                    if (b.Parent < 0) { pos = (double[])b.Pos.Clone(); rot = (double[])b.Rot.Clone(); }
                    Bones.Add(new ModelBone { Name = b.Name, Parent = parent, Cosmetic = b.Cosmetic, Pos = pos, Rot = rot });
                    outIndex[b.Name] = Bones.Count - 1; from.Add(i);
                }
                fromSource = from.ToArray();
            }

            // The left hand on BO4's grip target (user, 2026-11-23). Viewmodel anims key tag_ik_loc_le where the left hand belongs
            // on the gun - in idle it IS the wrist, place and turn. vm_titan_fire keeps the wrist on it (0.05") but turns the hand
            // up to 80° a shot; BO4 doesn't show that ("it definitely doesn't do that in BO4") and BO3 has no viewmodel hand IK.
            // So while the wrist is on the target its turn becomes the target's: fully within 0.25", fading out by 1" (reloads,
            // where the hand leaves the gun, are untouched). Viewmodel anims that have the target only.
            const double IkFull = 0.25, IkNone = 1.0;
            int ikWrist = -2, ikTarget = -2;
            bool LeftHandOnTarget(double[][] st, double[][] sr, double[][] lr)
            {
                if (ikWrist == -2)
                {
                    ikWrist = srcIndex.ContainsKey("j_wrist_le") ? srcIndex["j_wrist_le"] : -1;
                    ikTarget = srcIndex.ContainsKey("tag_ik_loc_le") ? srcIndex["tag_ik_loc_le"] : -1;
                }
                if (a == null || a.Kind != 1 || a.Additive || ikWrist < 0 || ikTarget < 0 || src[ikWrist].Parent < 0) return false;
                if (!a.Bones.Any(b => string.Equals(b, "tag_ik_loc_le", StringComparison.OrdinalIgnoreCase))) return false;
                double d = Math.Sqrt(Enumerable.Range(0, 3).Sum(k => (st[ikWrist][k] - st[ikTarget][k]) * (st[ikWrist][k] - st[ikTarget][k])));
                if (d >= IkNone) return false;
                double w = d <= IkFull ? 1 : (IkNone - d) / (IkNone - IkFull);
                var want = Slerp(sr[ikWrist], sr[ikTarget], w);
                lr[ikWrist] = QMul(QConj(sr[src[ikWrist].Parent]), want);
                return true;
            }

            /// <summary>Every output bone's world translation (inches) / rotation at a frame.</summary>
            public void World(int frame, out double[][] wt, out double[][] wr)
            {
                int n = src.Count;
                var lt = new double[n][]; var lr = new double[n][];
                var st = new double[n][]; var sr = new double[n][];
                LocalPose(a, src, restT, restR, frame, lt, lr);
                Action accumulate = () =>
                {
                    for (int i = 0; i < n; i++)
                    {
                        int p = src[i].Parent;
                        if (p < 0) { st[i] = lt[i]; sr[i] = lr[i]; }
                        else { sr[i] = QMul(sr[p], lr[i]); st[i] = Add(st[p], QRotate(sr[p], lt[i])); }
                    }
                };
                accumulate();
                if (LeftHandOnTarget(st, sr, lr)) accumulate();
                if (conv == null) { wt = st; wr = sr; return; }
                var rig = conv.Evaluate(name => { int k; return srcIndex.TryGetValue(name, out k) ? ConversionRig.QuatMat(sr[k], st[k]) : null; });
                wt = new double[Bones.Count][]; wr = new double[Bones.Count][];
                for (int i = 0; i < Bones.Count; i++)
                {
                    int s = fromSource[i];
                    if (s < 0) { var m = rig[i]; wt[i] = new[] { m[12], m[13], m[14] }; wr[i] = ConversionRig.MatQuat(m); continue; }
                    // a joint the rig doesn't have: its local pose under its new parent
                    int p = Bones[i].Parent, sp = src[s].Parent;
                    if (sp < 0) { wt[i] = st[s]; wr[i] = sr[s]; continue; }
                    var inv = QConj(sr[sp]);
                    var localT = QRotate(inv, new[] { st[s][0] - st[sp][0], st[s][1] - st[sp][1], st[s][2] - st[sp][2] });
                    var localR = QMul(inv, sr[s]);
                    wr[i] = QMul(wr[p], localR); wt[i] = Add(wt[p], QRotate(wr[p], localT));
                }
            }
        }
        // ------------------------------------------------------------------ .seanim (SE Tools) / .cast (Cast plugin)
        // BO4's own keys (not baked per frame), local space, centimetres: every rotation-keyed bone, every translated bone,
        // tag_origin's root motion for delta anims; absolute (additive anims: additive, delta anims: delta).

        sealed class KeyedBone { public string Name; public AnimTrack Rot, Trans; }

        static List<KeyedBone> KeyedBones(AnimData a, ICollection<string> parts)
        {
            var list = new List<KeyedBone>();
            if (a.Delta && (a.DeltaTrans != null || a.DeltaRot != null)) list.Add(new KeyedBone { Name = "tag_origin", Rot = a.DeltaRot, Trans = a.DeltaTrans });
            foreach (var n in a.Bones)
            {
                if (parts != null && !parts.Contains(n) || n == "tag_origin" && list.Count > 0) continue;
                AnimTrack r, t; a.Rot.TryGetValue(n, out r); a.Trans.TryGetValue(n, out t);
                if (r != null || t != null) list.Add(new KeyedBone { Name = n, Rot = r, Trans = t });
            }
            return list;
        }

        public byte[] XAnimSEAnim(AnimData a, ICollection<string> parts)
        {
            var bones = KeyedBones(a, parts);
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            int fw = a.FrameCount <= 0xFF ? 1 : a.FrameCount <= 0xFFFF ? 2 : 4;
            Action<int> frame = v => { if (fw == 1) w.Write((byte)v); else if (fw == 2) w.Write((ushort)v); else w.Write(v); };
            w.Write(Encoding.ASCII.GetBytes("SEAnim")); w.Write((ushort)1); w.Write((ushort)0x1C);
            // SE Tools' types: absolute 0, additive 1, relative 2 (translations on the rest, rotations absolute), delta 3 (tag_origin,
            // the rest relative) - AI anims' translations are offsets (relative), viewmodels' absolute but tag_weapon's
            bool aiRelative = a.Kind == 2;
            w.Write((byte)(a.Delta ? 3 : a.Additive ? 1 : aiRelative ? 2 : 0));
            w.Write((byte)(a.Loop ? 1 : 0));
            w.Write((byte)(1 | 2 | (a.Notes.Count > 0 ? 64 : 0))); // locations, rotations, notes
            w.Write((byte)0); w.Write((ushort)0);
            w.Write((float)a.Fps); w.Write(a.FrameCount); w.Write(bones.Count);
            var modifiers = a.Delta || a.Additive || aiRelative ? new List<int>() : Enumerable.Range(0, bones.Count).Where(i => bones[i].Trans != null && TranslationRelative(a, bones[i].Name)).ToList();
            w.Write((byte)modifiers.Count); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);
            w.Write(a.Notes.Count);
            foreach (var b in bones) { w.Write(Encoding.UTF8.GetBytes(b.Name)); w.Write((byte)0); }
            foreach (int i in modifiers) { if (bones.Count <= 0xFF) w.Write((byte)i); else w.Write((ushort)i); w.Write((byte)2); }
            foreach (var b in bones)
            {
                w.Write((byte)0);
                int nt = b.Trans != null ? b.Trans.Frames.Count : 0;
                frame(nt);
                for (int k = 0; k < nt; k++) { frame(b.Trans.Frames[k]); foreach (var v in b.Trans.Values[k]) w.Write((float)(v * Cm)); }
                int nr = b.Rot != null ? b.Rot.Frames.Count : 0;
                frame(nr);
                for (int k = 0; k < nr; k++) { frame(b.Rot.Frames[k]); foreach (var v in b.Rot.Values[k]) w.Write((float)v); }
            }
            foreach (var n in a.Notes) { frame(n.Frame); w.Write(Encoding.UTF8.GetBytes(n.Name)); w.Write((byte)0); }
            w.Flush();
            return ms.ToArray();
        }

        public byte[] XAnimCast(AnimData a, ICollection<string> parts)
        {
            ulong next = 0x4344594345504100UL;
            var root = new CastNode("root", next++);
            var meta = new CastNode("meta", next++);
            meta.S("a", "Black Ops 4 Asset Exporter"); meta.S("s", "Black Ops 4 " + a.Name); meta.S("up", "z");
            root.Kids.Add(meta);
            var anim = new CastNode("anim", next++);
            anim.F("fr", new[] { (float)a.Fps }); anim.B("lo", (byte)(a.Loop ? 1 : 0));
            root.Kids.Add(anim);
            string mode = a.Additive ? "additive" : "absolute";
            int maxFrame = a.FrameCount - 1;
            foreach (var b in KeyedBones(a, parts))
            {
                if (b.Rot != null)
                {
                    var c = new CastNode("curv", next++);
                    c.S("nn", b.Name); c.S("kp", "rq"); c.Ix("kb", b.Rot.Frames, maxFrame);
                    c.V("kv", 4, b.Rot.Values.SelectMany(v => v.Select(q => (float)q)).ToArray()); c.S("m", mode);
                    anim.Kids.Add(c);
                }
                if (b.Trans != null)
                    for (int axis = 0; axis < 3; axis++)
                    {
                        var c = new CastNode("curv", next++);
                        c.S("nn", b.Name); c.S("kp", "t" + "xyz"[axis]); c.Ix("kb", b.Trans.Frames, maxFrame);
                        int ax = axis;
                        // AI translations (and viewmodel tag_weapon's) are offsets from the rest: "relative", as Saluki's casts mark them
                        c.F("kv", b.Trans.Values.Select(v => (float)(v[ax] * Cm)).ToArray());
                        c.S("m", a.Additive ? "additive" : b.Name != "tag_origin" && TranslationRelative(a, b.Name) ? "relative" : "absolute");
                        anim.Kids.Add(c);
                    }
            }
            foreach (var g in a.Notes.GroupBy(n => n.Name))
            {
                var nt = new CastNode("ntif", next++);
                nt.S("n", g.Key); nt.Ix("kb", g.Select(n => n.Frame).ToList(), maxFrame);
                anim.Kids.Add(nt);
            }
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(0x74736163u); w.Write(1u); w.Write(1u); w.Write(0u);
            w.Write(root.Bytes()); w.Flush();
            return ms.ToArray();
        }

        // ------------------------------------------------------------------ baked .seanim / .cast (through a conversion rig)
        // BO4's keys belong to its own skeleton, so an anim converted onto another one is written per frame: every exported
        // joint's local rotation / translation on the converted skeleton, absolute, centimetres.

        void BakedLocals(AnimData a, List<ModelBone> bones, ConversionRig conv, ICollection<string> parts, out List<ModelBone> outBones, out List<int> pidx, out List<double[][]> lts, out List<double[][]> lrs)
        {
            var poser = new Poser(a, bones, conv);
            var ob = poser.Bones;
            outBones = ob;
            pidx = Enumerable.Range(0, ob.Count).Where(i => parts == null || parts.Contains(ob[i].Name)).ToList();
            lts = new List<double[][]>(); lrs = new List<double[][]>();
            for (int f = 0; f < a.FrameCount; f++)
            {
                double[][] wt, wr; poser.World(f, out wt, out wr);
                var lt = new double[ob.Count][]; var lr = new double[ob.Count][];
                for (int i = 0; i < ob.Count; i++)
                {
                    int p = ob[i].Parent;
                    if (p < 0) { lt[i] = wt[i]; lr[i] = wr[i]; continue; }
                    var inv = QConj(wr[p]);
                    lt[i] = QRotate(inv, new[] { wt[i][0] - wt[p][0], wt[i][1] - wt[p][1], wt[i][2] - wt[p][2] });
                    lr[i] = QMul(inv, wr[i]);
                }
                lts.Add(lt); lrs.Add(lr);
            }
        }

        public byte[] XAnimSEAnimBaked(AnimData a, List<ModelBone> bones, ICollection<string> parts, ConversionRig conv)
        {
            List<ModelBone> ob; List<int> pidx; List<double[][]> lts, lrs;
            BakedLocals(a, bones, conv, parts, out ob, out pidx, out lts, out lrs);
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            int fw = a.FrameCount <= 0xFF ? 1 : a.FrameCount <= 0xFFFF ? 2 : 4;
            Action<int> frame = v => { if (fw == 1) w.Write((byte)v); else if (fw == 2) w.Write((ushort)v); else w.Write(v); };
            w.Write(Encoding.ASCII.GetBytes("SEAnim")); w.Write((ushort)1); w.Write((ushort)0x1C);
            w.Write((byte)0); w.Write((byte)(a.Loop ? 1 : 0)); w.Write((byte)(1 | 2 | (a.Notes.Count > 0 ? 64 : 0))); w.Write((byte)0); w.Write((ushort)0);
            w.Write((float)a.Fps); w.Write(a.FrameCount); w.Write(pidx.Count);
            w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);
            w.Write(a.Notes.Count);
            foreach (int i in pidx) { w.Write(Encoding.UTF8.GetBytes(ob[i].Name)); w.Write((byte)0); }
            foreach (int i in pidx)
            {
                w.Write((byte)0);
                frame(a.FrameCount);
                for (int f = 0; f < a.FrameCount; f++) { frame(f); foreach (var v in lts[f][i]) w.Write((float)(v * Cm)); }
                frame(a.FrameCount);
                for (int f = 0; f < a.FrameCount; f++) { frame(f); foreach (var v in lrs[f][i]) w.Write((float)v); }
            }
            foreach (var n in a.Notes) { frame(n.Frame); w.Write(Encoding.UTF8.GetBytes(n.Name)); w.Write((byte)0); }
            w.Flush();
            return ms.ToArray();
        }

        public byte[] XAnimCastBaked(AnimData a, List<ModelBone> bones, ICollection<string> parts, ConversionRig conv)
        {
            List<ModelBone> ob; List<int> pidx; List<double[][]> lts, lrs;
            BakedLocals(a, bones, conv, parts, out ob, out pidx, out lts, out lrs);
            ulong next = 0x4344594345504200UL;
            var root = new CastNode("root", next++);
            var meta = new CastNode("meta", next++);
            meta.S("a", "Black Ops 4 Asset Exporter"); meta.S("s", "Black Ops 4 " + a.Name + " through " + conv.Name); meta.S("up", "z");
            root.Kids.Add(meta);
            var anim = new CastNode("anim", next++);
            anim.F("fr", new[] { (float)a.Fps }); anim.B("lo", (byte)(a.Loop ? 1 : 0));
            root.Kids.Add(anim);
            var frames = Enumerable.Range(0, a.FrameCount).ToList();
            foreach (int i in pidx)
            {
                var c = new CastNode("curv", next++);
                c.S("nn", ob[i].Name); c.S("kp", "rq"); c.Ix("kb", frames, a.FrameCount - 1);
                c.V("kv", 4, lrs.SelectMany(l => l[i].Select(q => (float)q)).ToArray()); c.S("m", "absolute");
                anim.Kids.Add(c);
                for (int axis = 0; axis < 3; axis++)
                {
                    int ax = axis;
                    var ct = new CastNode("curv", next++);
                    ct.S("nn", ob[i].Name); ct.S("kp", "t" + "xyz"[axis]); ct.Ix("kb", frames, a.FrameCount - 1);
                    ct.F("kv", lts.Select(l => (float)(l[i][ax] * Cm)).ToArray()); ct.S("m", "absolute");
                    anim.Kids.Add(ct);
                }
            }
            foreach (var g in a.Notes.GroupBy(n => n.Name))
            {
                var nt = new CastNode("ntif", next++);
                nt.S("n", g.Key); nt.Ix("kb", g.Select(n => n.Frame).ToList(), a.FrameCount - 1);
                anim.Kids.Add(nt);
            }
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(0x74736163u); w.Write(1u); w.Write(1u); w.Write(0u);
            w.Write(root.Bytes()); w.Flush();
            return ms.ToArray();
        }
        // ------------------------------------------------------------------ xanim GDT entry

        /// <summary>The anim's xanim GDT entry: type / looping from BO4's flags (delta, additive, else relative), the animated
        /// model as its base pose, the root part's model to preview it on. Paths are relative to xanim_export / model_export.</summary>
        public static string XAnimGdt(AnimData a, string binPath, string animatedModelBin, string previewModel, string previewAttachModel = "",
            string previewAlignParentTag = "", string previewAlignChildTag = "")
        {
            var f = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "angleError", "0.05" }, { "boneStabilizers", "" }, { "filename", binPath.Replace("\\", "\\\\") }, { "ignoreSpineBones", "0" },
                { "leftHandGripIK", "0" }, { "looping", a.Loop ? "1" : "0" }, { "loopsync", a.LoopSync ? "1" : "0" },
                { "model", (animatedModelBin ?? "").Replace("\\", "\\\\") }, { "node", "" },
                { "previewAlignChildTag", previewAlignChildTag ?? "" }, { "previewAlignParentTag", previewAlignParentTag ?? "" },
                { "previewAttachModel", previewAttachModel ?? "" }, { "previewModel", previewModel ?? "" }, { "translationError", "0.025" },
                { "type", a.Delta ? "delta" : a.Additive ? "additive" : "relative" }, { "useNtExportFile", "0" },
                // viewmodel anims (BO4 kind 1, additive 6: arms + gun together) don't use bones; AI / character ones do - as
                // every stock-style BO3 GDT has them (Cordite / knife / crossbow vm_ anims 0, Brutus / Margwa / ... 1)
                { "useBones", a.Kind == 1 || a.Kind == 6 ? "0" : "1" },
            };
            foreach (var pre in new[] { "", "fx_", "sound_" })
            {
                f[pre + "customnote0action"] = "None"; f[pre + "customnote0actionparam1"] = ""; f[pre + "customnote0actionparam2"] = "";
                f[pre + "customnote0frame"] = "1"; f[pre + "customnote0useexistingnote"] = "";
                foreach (var s in new[] { "shutdownnote0", "startupnote0" }) { f[pre + s + "action"] = "None"; f[pre + s + "actionparam1"] = ""; f[pre + s + "actionparam2"] = ""; }
            }
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("\t\"" + a.Name + "\" ( \"xanim.gdf\" )");
            sb.AppendLine("\t{");
            foreach (var kv in f) sb.AppendLine("\t\t\"" + kv.Key + "\" \"" + kv.Value + "\"");
            sb.AppendLine("\t}");
            sb.AppendLine("}");
            return sb.ToString();
        }
    }
}
