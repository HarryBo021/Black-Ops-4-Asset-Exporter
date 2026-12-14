using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    /// <summary>
    /// Reads BO4 (retail PC) assets from Cordycep memory and writes them in BO3 mod tools formats.
    ///
    /// Field names/order come from the BO4 debug ELF (DWARF). Retail differs from that build in that
    /// every const char* name / ScrString_t is an XHash (u64 hash + u64 pad = 0x10 bytes), so offsets
    /// below were re-measured against live Cordycep memory.
    /// </summary>
    public sealed partial class Bo4AssetExporter
    {
        const int XHashSize = 0x10;

        // AnimSelectorTableSet (0x20): name, tables, numTables
        // AnimSelectorTable (0x60): name, columns, numColumns, rows, numRows, outParams union[10 ints], blendIn, blendOut, aimTable
        // AnimSelectorTableColumn (0x28): name, parentName, desired, outputColumn, aliasColumn, dataType
        // AnimSelectorTableRow (0x10): entries, numEntries
        // AnimSelectorTableEntry (0x18): name, value (float/int union)
        const int AstTableSize = 0x60, AstColumnSize = 0x28, AstRowSize = 0x10, AstEntrySize = 0x18;

        // AnimMappingTable (0x20): name, entries, numAnimAlias
        // AliasToAnimsEntry (0x20): aliasName, anims (XHash[]), numAnims
        const int AmEntrySize = 0x20;

        // AnimStateMachine (0x40): name, states, numStates, subStates, numSubStates, transitions, numTransitions
        // AnimState (0x28): name, validationFlags, subStateIndices, numSubStates
        // AnimSubState (0xD0): see ReadAsm
        // AnimTransition (0xB0): see ReadAsm
        const int AsmStateSize = 0x28, AsmSubStateSize = 0xD0, AsmTransitionSize = 0xB0;

        // BehaviorTree (0x30): name, nodes, numNodes, interruptNodeIndexes, numInterruptNodes
        // BehaviorTreeNode (0xB0): see WriteBtNode
        const int BtNodeSize = 0xB0;

        // BehaviorStateMachine (0x20): name, behaviorStates, numBehaviorStates (retail has no entryState pointer; flag 0x10 marks it)
        // BehaviorState (0x78): see ExportBsm
        // BehaviorConnection (0x28): toStateIndex, conditionFunction, connectionFlags, minRunningStateTime, unknown int
        const int BsmStateSize = 0x78, BsmConnectionSize = 0x28;

        // Sanity limit so a bad pointer can't make us allocate gigabytes.
        const int MaxCount = 100000;

        readonly ProcessMemory mem;
        readonly HashDictionary dict;
        readonly long strings; // Cordycep's script string buffer (Cordycep.Strings), 0 if unknown

        public Bo4AssetExporter(ProcessMemory mem, HashDictionary dict, long strings = 0)
        {
            this.mem = mem;
            this.dict = dict;
            this.strings = strings;
        }

        // The script string at from + offset, or null when it can't be read. From Cordycep it's a byte offset into its string
        // buffer; in a zone image, a slot of that zone's own string table (so it needs to know where the value was read from).
        string ScrString(Block from, int offset)
        {
            int stringRef = from.Int(offset);
            var zones = mem as ZoneMemory;
            if (zones != null) return ZoneScrString(zones.ScrStringAddress(from.Address, stringRef));
            long at = strings == 0 || stringRef == 0 ? 0 : strings + (uint)stringRef;
            if (at == 0) return null;
            byte[] b;
            try { b = mem.Read(at, 256); }
            catch (InvalidOperationException) { return null; }
            return PlainScrString(b, 0);
        }

        // A zone's string table holds them as the fast file does: encrypted (Cordycep's buffer has the game's decrypted copies)
        readonly Dictionary<long, string> zoneScrStrings = new Dictionary<long, string>();
        string ZoneScrString(long at)
        {
            if (at == 0) return null;
            string s;
            lock (zoneScrStrings)
            {
                if (zoneScrStrings.TryGetValue(at, out s)) return s;
                byte[] raw = mem.Read(at, 0x400);
                int length = Array.IndexOf(raw, (byte)0);
                if (length < 0) length = raw.Length;
                var b = new byte[length + 1];
                Array.Copy(raw, b, length);
                int off;
                try { off = Bo4DecryptString(b); } catch (Exception) { return null; } // bo4decrypt.dll missing
                if (off < 0) off = 0;
                // the decrypter writes 0 for a character whose cipher byte is the character itself ("battle shield", 2 of 25,260)
                for (int i = off; i < length; i++) if (b[i] == 0) b[i] = raw[i];
                s = PlainScrString(b, off);
                zoneScrStrings[at] = s;
                return s;
            }
        }

        static string PlainScrString(byte[] b, int start)
        {
            int end = Array.IndexOf(b, (byte)0, start);
            if (end == start) return "";
            if (end < 0) return null;
            for (int i = start; i < end; i++) if (b[i] < 0x20 || b[i] > 0x7E) return null;
            return Encoding.ASCII.GetString(b, start, end - start);
        }

        string ScrStringOr(Block from, int offset)
        {
            return ScrString(from, offset) ?? string.Format("scrstr_{0:x}", from.UInt(offset));
        }

        Block Read(long address, int size) { return new Block(mem.Read(address, size), address); }

        Block ReadArray(long address, int count, int stride)
        {
            if (count < 0 || count > MaxCount) throw new InvalidOperationException("Implausible element count " + count + ".");
            return count == 0 || address == 0 ? new Block(new byte[0]) : Read(address, count * stride);
        }

        string N(long hash) { return dict.Name(hash); }

        public static int HeaderSize(Bo4AssetType type)
        {
            switch (type)
            {
                case Bo4AssetType.AnimStateMachine: return 0x40;
                case Bo4AssetType.ScriptBundle: return 0x40;
                case Bo4AssetType.BehaviorTree: return 0x30;
                case Bo4AssetType.FootstepTable: return FootstepTableSize;
                case Bo4AssetType.SurfaceSoundDef: return SurfaceSoundDefSize;
                case Bo4AssetType.SurfaceFxTable: return SurfaceFxTableSize;
                case Bo4AssetType.PhysPreset: return PhysPresetSize;
                case Bo4AssetType.Ttf: return TtfSize;
                case Bo4AssetType.RawFile: return RawFileSize;
                case Bo4AssetType.StringTable: return StringTableSize;
                case Bo4AssetType.StructuredTable: return StructuredTableSize;
                case Bo4AssetType.Ddl: return 0x18;
                case Bo4AssetType.AnimTree: return 0x30;
                case Bo4AssetType.PlayerAnimation: return PlayerAnimationSize;
                case Bo4AssetType.Sound: return SndBankSize;
                case Bo4AssetType.Material: return MaterialSize;
                case Bo4AssetType.Fx: return FxEffectDefSize;
                case Bo4AssetType.Lighting: return LightingSize;
                case Bo4AssetType.Fog: return FogHeaderSize;
                case Bo4AssetType.Image: return GfxImageSize;
                case Bo4AssetType.Destructible: return DestructibleSize;
                case Bo4AssetType.Beam: return BeamSize;
                case Bo4AssetType.LensFlare: return KlfSize;
                case Bo4AssetType.Weapon: return 0x10;
                case Bo4AssetType.WeaponCamo: return CamoTableSize;
                case Bo4AssetType.Attachment: return AttachmentSize;
                case Bo4AssetType.AttachmentUnique: return AttachmentUniqueSize;
                case Bo4AssetType.SharedWeaponSounds: return SharedWeaponSoundsSize;
                case Bo4AssetType.TagFx: return TagFxSize;
                case Bo4AssetType.ImpactFxTable: return ImpactFxTableSize;
                case Bo4AssetType.ImpactSoundsTable: return ImpactSoundsTableSize;
                case Bo4AssetType.EntitySoundImpacts: return EntitySoundImpactsSize;
                case Bo4AssetType.EntityFxImpacts: return EntityFxImpactsSize;
                case Bo4AssetType.BulletPenetration: return BulletPenetrationSize;
                case Bo4AssetType.LocDmgTable: return LocDmgTableSize;
                case Bo4AssetType.AimTable: return AimTableSize;
                case Bo4AssetType.Shellshock: return ShellshockSize;
                case Bo4AssetType.ZBarrier: return ZBarrierSize;
                case Bo4AssetType.PlayerSoundsTable: return PlayerSoundsTableSize;
                case Bo4AssetType.PlayerFxTable: return PlayerFxTableSize;
                case Bo4AssetType.XModelAlias: return XModelAliasSize;
                case Bo4AssetType.Character: return CharacterSize;
                case Bo4AssetType.AiType: return AiTypeSize;
                case Bo4AssetType.Vehicle: return VehicleSize;
                case Bo4AssetType.VehicleFxDef: return VehicleFxDefSize;
                case Bo4AssetType.VehicleSoundDef: return VehicleSoundDefSize;
                case Bo4AssetType.Tracer: return TracerSize;
                case Bo4AssetType.Rumble: return RumbleSize;
                case Bo4AssetType.XCam: return XCamSize;
                case Bo4AssetType.FlameTable: return FlameTableSize;
                case Bo4AssetType.Laser: return LaserSize;
                case Bo4AssetType.Collmap: case Bo4AssetType.XModel: return XModelSize;
                case Bo4AssetType.XAnim: return XAnimSize;
                default: return 0x20; // AST, AM, BSM
            }
        }

        // ------------------------------------------------------------------ Footsteps (BO3 GDT output)
        // Retail layouts (measured in Cordycep; the debug ELF has 7 move types and 4-byte sound ids):
        // FootstepTableDef (0x50): name, SurfaceSoundDef*[8] (BO4 added ladder_foot before ladder_hand)
        // SurfaceSoundDef (0x290): name, XHash sound alias[40]
        // SurfaceFXTableDef (0x150): name, FxEffectDef*[40] (FxEffectDef starts with its name XHash)
        const int SurfaceCount = 40;
        const int FootstepTableSize = XHashSize + 8 * 8;
        const int SurfaceSoundDefSize = XHashSize + SurfaceCount * XHashSize;
        const int SurfaceFxTableSize = XHashSize + SurfaceCount * 8;

        // BO4 move type order -> BO3 footsteptable.gdf key (null = no BO3 field)
        static readonly string[] FootstepMoveKeys = { "footstep_prone", "footstep_crouch_walk", "footstep_crouch_run", "footstep_walk", "footstep_run", "footstep_sprint", null, "footstep_ladder_hand" };
        static readonly string[] FootstepMoveNames = { "prone", "crouch_walk", "crouch_run", "walk", "run", "sprint", "ladder_foot", "ladder_hand" };

        // Surface type order (same in BO4 and BO3) -> BO3 surfacesounddef.gdf key
        static readonly string[] SurfaceSoundKeys = {
            "defaultsurface", "bark", "brick", "carpet", "cloth", "concrete", "dirt", "flesh", "foliage", "glass",
            "grass", "gravel", "ice", "metal", "mud", "paper", "plaster", "rock", "sand", "snow",
            "water", "wood", "asphalt", "ceramic", "plastic", "rubber", "cushion", "fruit", "paintedmetal", "player",
            "tallgrass", "riotshield", "metalthin", "metalhollow", "metalcatwalk", "metalcar", "glasscar", "glassbulletproof", "watershallow", "bodyarmor" };

        /// <summary>
        /// A GDT as written to disk: BO3's GDT parser has no comments ("Unknown token" / "Adding KVP to unnamed entity"),
        /// so the // notes the exports carry for the preview are dropped from the file.
        /// </summary>
        public static string GdtForDisk(string gdt)
        {
            if (string.IsNullOrEmpty(gdt)) return gdt;
            var keep = new List<string>();
            foreach (var l in gdt.Replace("\r\n", "\n").Split('\n')) if (!l.TrimStart().StartsWith("//")) keep.Add(l);
            return string.Join("\n", keep);
        }

        string GdtOpen() { return "{\n"; }
        string GdtClose() { return "}\n"; }

        static void GdtEntry(StringBuilder sb, string name, string gdf, List<KeyValuePair<string, string>> fields)
        {
            sb.AppendFormat("\t\"{0}\" ( \"{1}.gdf\" )\n\t{{\n", name, gdf);
            foreach (var f in fields) sb.AppendFormat("\t\t\"{0}\" \"{1}\"\n", f.Key, f.Value);
            sb.Append("\t}\n");
        }

        // Unresolved names get a readable fallback so the GDT is usable (rename them in APE if you like)
        string NameOr(long hash, string fallback)
        {
            string s;
            return dict.TryGet(hash, out s) ? s : fallback;
        }

        string ExportFootstepTable(long header)
        {
            var t = Read(header, FootstepTableSize);
            string tableName = N(t.Hash(0));
            var sb = new StringBuilder(GdtOpen());
            var fields = new List<KeyValuePair<string, string>>();
            var defs = new List<KeyValuePair<string, long>>(); // name -> SurfaceSoundDef header (unique)

            for (int m = 0; m < 8; m++)
            {
                long def = t.Ptr(XHashSize + m * 8);
                string defName = "";
                if (def != 0)
                {
                    defName = N(Read(def, XHashSize).Hash(0)); // as the def's own export names it (Footsteps > Surface sound defs)
                    if (!defs.Exists(d => d.Value == def)) defs.Add(new KeyValuePair<string, long>(defName, def));
                    else defName = defs.Find(d => d.Value == def).Key;
                }
                if (FootstepMoveKeys[m] != null) fields.Add(new KeyValuePair<string, string>(FootstepMoveKeys[m], defName));
            }
            GdtEntry(sb, tableName, "footsteptable", fields);

            // only the table - the surfacesounddefs it names are exported from Footsteps > Surface sound defs

            sb.Append(GdtClose());
            if (t.Ptr(XHashSize + 6 * 8) != 0)
                sb.Insert(0, "// BO4 ladder_foot move type has no BO3 field and was dropped\n");
            return sb.ToString();
        }

        string ExportSurfaceSoundDef(long header)
        {
            var sb = new StringBuilder(GdtOpen());
            AppendSurfaceSoundDef(sb, header, N(Read(header, XHashSize).Hash(0)));
            sb.Append(GdtClose());
            return sb.ToString();
        }

        void AppendSurfaceSoundDef(StringBuilder sb, long header, string name)
        {
            var s = Read(header, SurfaceSoundDefSize);
            var fields = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < SurfaceCount; i++)
            {
                long alias = s.Hash(XHashSize + i * XHashSize);
                fields.Add(new KeyValuePair<string, string>(SurfaceSoundKeys[i], alias == 0 ? "" : Bo3AliasName(N(alias))));
            }
            GdtEntry(sb, name, "surfacesounddef", fields);
        }

        /// <summary>
        /// A surface FX table's name as written for BO3: always &lt;name&gt;_t8 (user, 2026-11-19). BO3's own tables (stock and
        /// ripped: t7_surface_fx_tables.gdt) use the same names for different effects - surface_bounce_grenade,
        /// surface_enter_bullet_xsmall... Hashed and empty names stay as they are. Every reference uses this too.
        /// </summary>
        public static string SurfaceFxTableName(string bo4Name)
        {
            if (string.IsNullOrEmpty(bo4Name) || bo4Name.StartsWith("hash_") || bo4Name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) return bo4Name ?? "";
            return bo4Name + "_t8";
        }

        string ExportSurfaceFxTable(long header)
        {
            var t = Read(header, SurfaceFxTableSize);
            var sb = new StringBuilder(GdtOpen());
            var fields = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < SurfaceCount; i++)
            {
                // BO3 wants the fx path relative to share/raw/fx - the path the effect's own export writes (bo4\hash_... for
                // unnamed ones, _t8 where BO3 has its own of that name), as weapons and entity FX impacts name it
                fields.Add(new KeyValuePair<string, string>("Surface" + i, EntityFxPath(t.Ptr(XHashSize + i * 8))));
            }
            GdtEntry(sb, SurfaceFxTableName(N(t.Hash(0))), "surfacefxtable", fields);
            sb.Append(GdtClose());
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Physics presets (BO3 GDT output)
        // Retail PhysPreset (0x88, measured in Cordycep). The debug ELF's struct is 0x78: retail's name is an XHash (+8) but
        // sndAliasPrefix is gone (-8), so every field from canFloat on is at the debug offset, plus two retail-only fields at the end.
        // +0x00 name, +0x10 flags, +0x14 mass, +0x18 bounce, +0x1C friction, +0x20 damping_linear, +0x24 damping_angular,
        // +0x28 bulletForceScale, +0x2C explosiveForceScale, +0x30 canFloat, +0x34 gravityScale, +0x38 centerOfMassOffset,
        // +0x44 buoyancyBoxMin, +0x50 buoyancyBoxMax, +0x60 trailFX*, +0x68 impactFX table*, +0x70 impactSounds table*
        const int PhysPresetSize = 0x88;
        // The linker stores mass / 1000: BO3's stock GDT values (gib 3, brick 5, weapon 3, weapon_clip_empty 10) are 0.003,
        // 0.005, 0.003 and 0.01 in BO4 memory
        const float PhysPresetMassScale = 1000f;

        static string F(float v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }

        // Name of the asset a pointer leads to (FX / impact tables start with their name XHash), or "" for none
        string PointedName(long ptr)
        {
            return ptr == 0 ? "" : N(Read(ptr, XHashSize).Hash(0));
        }

        string ExportPhysPreset(long header)
        {
            var p = Read(header, PhysPresetSize);
            string trail = PointedName(p.Ptr(0x60));
            if (trail.Length > 0 && !trail.StartsWith("hash_"))
                trail = "fx\\\\" + trail.Replace('/', '\\').Replace("\\", "\\\\") + (trail.EndsWith(".efx") ? "" : ".efx"); // BO3 stock: fx\\dir\\name.efx

            var fields = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("bounce", F(p.Float(0x18))),
                new KeyValuePair<string, string>("bulletForceScale", F(p.Float(0x28))),
                new KeyValuePair<string, string>("buoyancyMaxX", F(p.Float(0x50))),
                new KeyValuePair<string, string>("buoyancyMaxY", F(p.Float(0x54))),
                new KeyValuePair<string, string>("buoyancyMaxZ", F(p.Float(0x58))),
                new KeyValuePair<string, string>("buoyancyMinX", F(p.Float(0x44))),
                new KeyValuePair<string, string>("buoyancyMinY", F(p.Float(0x48))),
                new KeyValuePair<string, string>("buoyancyMinZ", F(p.Float(0x4C))),
                new KeyValuePair<string, string>("canFloat", p.Int(0x30) != 0 ? "1" : "0"),
                new KeyValuePair<string, string>("configstringFileType", "PHYSIC"),
                new KeyValuePair<string, string>("damping_angular", F(p.Float(0x24))),
                new KeyValuePair<string, string>("damping_linear", F(p.Float(0x20))),
                new KeyValuePair<string, string>("explosiveForceScale", F(p.Float(0x2C))),
                new KeyValuePair<string, string>("friction", F(p.Float(0x1C))),
                new KeyValuePair<string, string>("gravityScale", F(p.Float(0x34))),
                new KeyValuePair<string, string>("impactsFxTable", PointedName(p.Ptr(0x68))),
                new KeyValuePair<string, string>("impactsSoundsTable", PointedName(p.Ptr(0x70))),
                new KeyValuePair<string, string>("mass", F(p.Float(0x14) * PhysPresetMassScale)),
                new KeyValuePair<string, string>("massOffsetX", F(p.Float(0x38))),
                new KeyValuePair<string, string>("massOffsetY", F(p.Float(0x3C))),
                new KeyValuePair<string, string>("massOffsetZ", F(p.Float(0x40))),
                new KeyValuePair<string, string>("trailFX", trail),
            };

            var sb = new StringBuilder(GdtOpen());
            GdtEntry(sb, N(p.Hash(0)), "physpreset", fields);
            sb.Append(GdtClose());
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Materials (BO3 GDT output)
        // Retail Material (measured in Cordycep): +0x00 name XHash, +0x30 techset* (starts with its name XHash),
        // +0x38 MaterialTextureDef*, +0x130 texture count (u8)
        // MaterialTextureDef (0x20): +0x00 GfxImage* (null when the image isn't loaded), +0x08 u32 semantic - R_HashString of
        // the shader's sampler name (colorMap = a0ab1041), +0x0C / +0x10 two floats (1 1 unless scaled), +0x1C u32 flags.
        // Entries are sorted by semantic.
        // GfxImage: +0x20 name XHash, +0x68 / +0x6A / +0x6C width / height / depth (u16), +0x75 mip count (u8)
        const int MaterialSize = 0x138, MaterialTextureSize = 0x20, GfxImageSize = 0x80;

        // The image paths the GDT points at - where the texture export will write them
        const string MaterialImageFolder = "texture_assets\\\\black_ops_4\\\\";

        /// <summary>IW's R_HashString (lowercase, x33 xor) - what BO4 stores for a texture's sampler name.</summary>
        static uint RHashString(string s)
        {
            uint h = 0;
            foreach (char c in s) h = (uint)(c | 0x20) ^ (33 * h);
            return h;
        }

        // Sampler names seen on BO4 materials (the rest are written as hash_xxxxxxxx)
        static readonly Dictionary<uint, string> MaterialSemantics = BuildMaterialSemantics(
            "colorMap", "normalMap", "specColorMap", "glossMap", "aoMap", "emissiveMap", "detailMap", "detailNormalMask",
            "tintMask", "thicknessMap", "noiseMap", "normalSampler", "alphaRevealMap", "revealMap", "camoMaskMap",
            "specularMap", "occlusionMap", "alphaMap", "detailNormal1", "detailNormal2", "detailNormal3", "detailNormal4", "thermalHeatmap",
            "flickerLookupMap", "colorMapDetail2", "glossMapDetail2", "specularMapDetail2", "mixMap", "alphaMask", "distortionMap", "detailMap1",
            "detailMap2", "edgeAlphaMask", "edgeColorMap", "edgeEmissiveMap", "colorMapDetail3", "glossMapDetail3", "specularMapDetail3",
            "detailMap3", "breakUpMap",
            // named constants (technique resource records, low byte 0x81) - BO3 GDT key names
            "backlightScatterColor", "treeCanopyScatterColor", "colorTint", "colorTint1", "colorTint2");

        static Dictionary<uint, string> BuildMaterialSemantics(params string[] names)
        {
            var d = new Dictionary<uint, string>();
            // The full list (Saluki's cod_semantics plus its BO4 material exports), when it's next to the exe
            try
            {
                string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo4_material_semantics.txt");
                if (System.IO.File.Exists(path))
                    foreach (var line in System.IO.File.ReadLines(path))
                    {
                        string n = line.Trim();
                        if (n.Length > 0 && !n.StartsWith("//")) d[RHashString(n)] = n;
                    }
            }
            catch (Exception) { } // the built-in names below still work
            foreach (var n in names) d[RHashString(n)] = n;
            return d;
        }

        static string SemanticName(uint hash)
        {
            string s;
            return MaterialSemantics.TryGetValue(hash, out s) ? s : "hash_" + hash.ToString("x8");
        }

        // BO4 sampler -> BO3 material key, image semantic, core semantic, compression (BO3 values from the stock GDTs)
        static readonly Dictionary<string, string[]> Bo3MaterialSlots = new Dictionary<string, string[]>
        {
            { "colorMap",       new[] { "colorMap", "diffuseMap", "sRGB3chAlpha", "compressed high color" } },
            { "normalMap",      new[] { "normalMap", "normalMap", "Normal", "compressed" } },
            { "glossMap",       new[] { "cosinePowerMap", "glossMap", "Linear1ch", "compressed" } },
            // thermal (IR) image - BO3's own are "One Channel" Linear1ch, most materials use $gray_32_one_channel
            { "thermalHeatmap", new[] { "heatmap", "One Channel", "Linear1ch", "compressed" } },
            { "specColorMap",   new[] { "specColorMap", "specularMap", "sRGB3ch", "compressed" } },
            { "aoMap",          new[] { "occMap", "occlusionMap", "Linear1ch", "compressed" } },
            { "detailMap",      new[] { "detailMap", "normalMap", "Normal", "compressed" } },
            { "alphaRevealMap", new[] { "alphaRevealMap", "revealMap", "Linear1ch", "compressed" } },
            { "revealMap",      new[] { "alphaRevealMap", "revealMap", "Linear1ch", "compressed" } }, // BO4's name for it (elixir icons)
            // BO4's thin-film (iridescence) thickness map: no stock BO3 type reads it - ApplyThinFilm moves it (and the
            // thinFilm* values from AddMaterialSettings) to a _t8 thin-film type's colorMap08; the image is BO3's thicknessMap
            { "thinFilmThicknessMap", new[] { "thinFilmThicknessMap", "thicknessMap", "Linear1ch", "compressed" } },
        };

        // BO3's material types, from the mod tools' techsetdefs (dictionaries\bo3_material_types.tsv, generated once from
        // share\raw\techsetdefs_stable): each type's texture inputs are named exactly like BO4's texture semantics
        // (colorMapDetail3, mixMap, emissiveMap, transRevealMap...), with the GDT key and default image they read. Rows:
        // "type, category, tex, input, GDT key, default, image semantic" and "sem, image semantic, core semantic, compression".
        sealed class Bo3TypeInfo
        {
            public string Category;
            public readonly Dictionary<string, string[]> Inputs = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        }

        static Dictionary<string, Bo3TypeInfo> bo3Types;
        static Dictionary<string, string[]> bo3ImageSemantics;

        static Dictionary<string, Bo3TypeInfo> Bo3Types
        {
            get
            {
                if (bo3Types != null) return bo3Types;
                var types = new Dictionary<string, Bo3TypeInfo>();
                var sems = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_material_types.tsv");
                    if (System.IO.File.Exists(path))
                        foreach (var line in System.IO.File.ReadLines(path))
                        {
                            var p = line.Split('\t');
                            if (p.Length >= 4 && p[0] == "sem") { sems[p[1]] = new[] { p[2], p[3] }; continue; }
                            if (p.Length < 7 || p[2] != "tex") continue;
                            Bo3TypeInfo info;
                            if (!types.TryGetValue(p[0], out info)) types[p[0]] = info = new Bo3TypeInfo { Category = p[1] };
                            if (!info.Inputs.ContainsKey(p[3])) info.Inputs[p[3]] = new[] { p[4], p[5], p[6] };
                        }
                }
                catch (Exception) { } // the built-in slot tables still work
                bo3ImageSemantics = sems;
                return bo3Types = types;
            }
        }

        // BO4 texture names BO3's techsetdefs spell differently
        static readonly Dictionary<string, string> Bo3InputAliases = new Dictionary<string, string>
        {
            { "baseColor", "baseColorMap" }, // lit_micro_tiled's big unique colour under the tiled one (macro colour)
            { "emissiveMap1", "emissiveMap" }, // BO4's first scrolling glow layer = BO3 lit_emissive_scroll_3layer's emissiveMap
        };

        /// <summary>
        /// The slot a BO4 texture takes in a BO3 material type, read from BO3's techsetdefs: { GDT key, image semantic,
        /// core semantic, compression } (the layout of Bo3MaterialSlots), or null when the type has no such input.
        /// </summary>
        static string[] Bo3TypeSlot(string type, string semantic)
        {
            Bo3TypeInfo info;
            string[] input, sem;
            if (type == null || !Bo3Types.TryGetValue(type, out info)) return null;
            string alias;
            if (!info.Inputs.TryGetValue(semantic, out input) && !(Bo3InputAliases.TryGetValue(semantic, out alias) && info.Inputs.TryGetValue(alias, out input)))
                return null;
            // an image semantic none of BO3's own images use (eye's "Eye Caustic" is only ever a code image): no known-good
            // image settings, so the type keeps its stock default and the BO4 texture is listed as a comment
            if (input[2].Length == 0 || !bo3ImageSemantics.TryGetValue(input[2], out sem)) return null;
            return new[] { input[0], input[2], sem[0], sem[1], input[1] }; // + the techsetdef's default image
        }

        static bool Bo3TypeHasInput(string type, string semantic) { return Bo3TypeSlot(type, semantic) != null; }

        sealed class MaterialTexture
        {
            public uint SemanticHash;
            public string Semantic;
            public long Image;      // GfxImage*, 0 when not loaded
            public string ImageName;
            public float Scale0, Scale1;
            public uint Flags;
            public int Width, Height, Depth, Mips;

            /// <summary>8x8 or smaller - one of BO4's flat default textures (white, flat normal...) rather than real art.</summary>
            public bool IsPlaceholder { get { return Image != 0 && Width * Height <= 64; } }
        }

        // BO4's default textures ARE BO3's stock "$" images, same names (exact hash matches, 2026-10-21: every "$" name in BO3's
        // source_data / techsetdefs against the loaded image pool - 52 of them, e.g. $black_color, $color, $gloss, $specular,
        // $spec_simple, $gray_32_one_channel). A texture with one of these names is written as that name: BO3 already has it.
        static readonly HashSet<string> Bo3StockImages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "$occlusion_50", "$identitynormalmap", "$black_color", "$white_reveal", "$gray_color", "$white_diffuse", "$normal", "$color", "$wetness_flow",
            "$gray_32_one_channel", "$white_gloss", "$white_ao", "$half_reveal", "$whitetransparent_color", "$occlusion", "$spec_simple", "$white_specular",
            "$black", "$specular_mask", "$black_specular", "$camo_base_detail", "$blacktransparent_color", "$gray", "$reveal", "$white_multimask",
            "$camo_base_mask", "$gray_one_channel", "$specular", "$color_black_40", "$white_thickness", "$black_reveal", "$default", "$black_gloss",
            "$i_c_gen_eye_caustic_l", "$specular_ice", "$gloss", "$wetness_ripples", "$thickness", "$black_multimask", "$white", "$camo_base_gloss",
            "$camo_base_normal", "$white_diffuse_hdr", "$default_channel_r", "$whitetransparent", "$black_thickness", "$height", "$occlusion_black",
            "$thickness_base", "$shadow_only", "$snow", "$black_spec_illegal",
        };

        // BO3 stock = the entries of the mod tools' own GDTs (dictionaries\bo3_stock_gdt_entries.txt: Steam depot manifests of the
        // Mod Tools 455131 + Additional Assets 499270, each GDT SHA-1 checked - 81,317 entries incl. derived ones). What the
        // linker can use. BO4 reuses many BO3 image names (1,728 of the 3,066 named by exact hash in an MP load are stock GDT
        // images: t7 scopes, fxt_ effects, micro detail maps).
        static Dictionary<string, HashSet<string>> bo3StockEntries;

        static Dictionary<string, HashSet<string>> Bo3StockEntries
        {
            get
            {
                if (bo3StockEntries != null) return bo3StockEntries;
                var d = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_stock_gdt_entries.txt");
                if (System.IO.File.Exists(path))
                    foreach (var l in System.IO.File.ReadLines(path))
                    {
                        if (l.StartsWith("//")) continue;
                        int t1 = l.IndexOf('\t'); if (t1 <= 0) continue;
                        int t2 = l.IndexOf('\t', t1 + 1);
                        string gdf = l.Substring(0, t1), name = t2 > t1 ? l.Substring(t1 + 1, t2 - t1 - 1) : l.Substring(t1 + 1);
                        HashSet<string> set;
                        if (!d.TryGetValue(gdf, out set)) d[gdf] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        set.Add(name);
                    }
                return bo3StockEntries = d;
            }
        }

        /// <summary>Whether BO3's mod tools ship a GDT entry of this type (gdf name, e.g. "image", "material", "rumble") and name.</summary>
        public static bool IsBo3StockEntry(string gdf, string name)
        {
            HashSet<string> set;
            return !string.IsNullOrEmpty(name) && Bo3StockEntries.TryGetValue(gdf, out set) && set.Contains(name);
        }

        static Dictionary<string, string> bo3StockEntryFiles;

        /// <summary>The stock GDT (relative to the BO3 folder, e.g. source_data\zbarriers.gdt) holding BO3's entry of this type
        /// and name, or null.</summary>
        public static string Bo3StockEntryFile(string gdf, string name)
        {
            if (bo3StockEntryFiles == null)
            {
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_stock_gdt_entries.txt");
                if (System.IO.File.Exists(path))
                    foreach (var l in System.IO.File.ReadLines(path))
                    {
                        if (l.StartsWith("//")) continue;
                        var c = l.Split('\t');
                        if (c.Length >= 3 && !d.ContainsKey(c[0] + "|" + c[1])) d[c[0] + "|" + c[1]] = c[2];
                    }
                bo3StockEntryFiles = d;
            }
            string f;
            return !string.IsNullOrEmpty(name) && bo3StockEntryFiles.TryGetValue(gdf + "|" + name, out f) ? f : null;
        }

        /// <summary>Whether an image (by its BO4 name) is one of BO3's own stock images - referenced as is, never exported.</summary>
        public static bool IsBo3StockImage(string name)
        {
            return !string.IsNullOrEmpty(name) && !name.StartsWith("hash_") && (Bo3StockImages.Contains(name) || IsBo3StockEntry("image", name));
        }

        // BO3 stock "$" images whose usage is 2d (the linker's own error names $white's usage as '2d')
        static readonly HashSet<string> Bo3Stock2dImages = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "$white" };

        // BO3's stock images for a flat default texture in each material slot (the most used ones in the stock GDTs)
        static readonly Dictionary<string, string> Bo3DefaultImages = new Dictionary<string, string>
        {
            { "colorMap", "$white_diffuse" },
            { "normalMap", "$identitynormalmap" },
            { "cosinePowerMap", "$white_gloss" },
            { "specColorMap", "$black_specular" },
            { "occMap", "$white_ao" },
            { "heatmap", "$gray_32_one_channel" },
            { "detailMap", "$identitynormalmap" },
            { "colorMap01", "$identitynormalmap" },
            { "colorMap02", "$identitynormalmap" },
            { "colorMap03", "$identitynormalmap" },
        };

        /// <summary>
        /// A flat placeholder image's value: its first texel as 0..1 (RGB average, as stored - sRGB formats stay sRGB-encoded),
        /// from the resident pixels (GfxImage +0x18, format +0x64). Null for formats not decoded here (BC5, BC6H, BC7...).
        /// </summary>
        double? PlaceholderLevel(long image)
        {
            try
            {
                var img = Read(image, GfxImageSize);
                long px = img.Ptr(0x18); int fmt = img.Int(0x64);
                if (px == 0) return null;
                var b = mem.Read(px, 16);
                switch (fmt)
                {
                    case 80: case 81: // BC4: two endpoints, 3-bit indices
                    {
                        int r0 = b[0], r1 = b[1], idx = b[2] & 7;
                        double v = idx == 0 ? r0 : idx == 1 ? r1
                            : r0 > r1 ? ((8 - idx) * r0 + (idx - 1) * r1) / 7.0
                            : idx == 6 ? 0 : idx == 7 ? 255 : ((6 - idx) * r0 + (idx - 1) * r1) / 5.0;
                        return v / 255.0;
                    }
                    case 71: case 72: // BC1: two RGB565 endpoints, 2-bit indices
                    {
                        int c0 = b[0] | b[1] << 8, c1 = b[2] | b[3] << 8, idx = b[4] & 3;
                        // RGB average of each endpoint, then the BC1 palette entry the first texel picks
                        Func<int, double> avg = c => (((c >> 11) & 31) * 255 / 31.0 + ((c >> 5) & 63) * 255 / 63.0 + (c & 31) * 255 / 31.0) / 3;
                        double a0 = avg(c0), a1 = avg(c1), v;
                        if (idx == 0) v = a0; else if (idx == 1) v = a1;
                        else if (c0 > c1) v = idx == 2 ? (2 * a0 + a1) / 3 : (a0 + 2 * a1) / 3;
                        else v = idx == 2 ? (a0 + a1) / 2 : 0;
                        return v / 255.0;
                    }
                    case 28: case 29: case 87: case 91: return (b[0] + b[1] + b[2]) / 765.0; // RGBA8 / BGRA8
                    case 61: case 63: return b[0] / 255.0; // R8
                    default: return null;
                }
            }
            catch (Exception) { return null; }
        }

        List<MaterialTexture> ReadMaterialTextures(Block m)
        {
            int count = m.Byte(0x130);
            var t = ReadArray(m.Ptr(0x38), count, MaterialTextureSize);
            var list = new List<MaterialTexture>();
            for (int i = 0; i < count; i++)
            {
                int o = i * MaterialTextureSize;
                var tex = new MaterialTexture
                {
                    SemanticHash = t.UInt(o + 0x08),
                    Image = t.Ptr(o),
                    Scale0 = t.Float(o + 0x0C),
                    Scale1 = t.Float(o + 0x10),
                    Flags = t.UInt(o + 0x1C),
                };
                tex.Semantic = SemanticName(tex.SemanticHash);
                if (tex.Image != 0)
                {
                    var img = Read(tex.Image, GfxImageSize);
                    tex.ImageName = N(img.Hash(0x20));
                    tex.Width = img.UShort(0x68);
                    tex.Height = img.UShort(0x6A);
                    tex.Depth = img.UShort(0x6C);
                    tex.Mips = img.Byte(0x75);
                }
                else tex.ImageName = "";
                list.Add(tex);
            }
            return list;
        }

        /// <summary>A GfxImage's name hash (images aren't in the asset list, but materials export their names).</summary>
        public long ImageNameHash(long image) { return Read(image + 0x20, 8).Hash(0); }

        string TechsetName(Block m)
        {
            long ts = m.Ptr(0x30);
            return ts == 0 ? "" : N(Read(ts, XHashSize).Hash(0));
        }

        // "mc/lit_alphatest#250788c3" -> "lit_alphatest"
        static string TechsetBase(string techset)
        {
            int hash = techset.IndexOf('#');
            if (hash > 0) techset = techset.Substring(0, hash);
            int slash = techset.LastIndexOf('/');
            return slash >= 0 ? techset.Substring(slash + 1) : techset;
        }

        // A BO3 material type close to the BO4 technique set (tweak it in APE if it needs something more specific)
        // BO4 folded BO3's lit types into "lit" (the #variant switches features on), so the BO3 type is picked from the
        // textures the material uses - e.g. Brutus' torso (lit with spec + 4 detail normals + detail mask) is BO3's
        // lit_multidetail_advanced_fullspec_cc. Categories are the ones BO3's own GDTs use for each type.
        // BO4 model types BO3 has under the same name, with the category BO3's own GDTs use for them
        static readonly Dictionary<string, string> Bo3SameNameTypes = new Dictionary<string, string>
        {
            { "lit_weapon_camo", "Geometry" }, { "lit_micro_tiled", "Geometry" }, { "lit_transparent", "Geometry" }, { "hair", "Geometry" },
            { "reticle_dynamic_post_blur", "Weapons" }, { "glass", "Geometry" }, { "skin", "Geometry" }, { "lit_decal_plus", "Decal" },
            { "lit_backlit", "Geometry" }, { "lit_decal_normal_ao", "Decal" }, { "vegetation", "Geometry" }, { "lit_decal_advanced_fullspec", "Decal" },
            { "cloth", "Geometry" }, { "lit_decal_diffuse_reveal", "Decal" }, { "lit_decal_diffuse_normal", "Decal" }, { "lit_flag", "Geometry" },
            { "hud_outline_model", "Specialty" }, { "eye", "Geometry" }, { "lit_detail_decal_advanced", "Decal" }, { "lit_transparent_micro_tile_mix", "Geometry" },
            { "lit_detail_decal_plus", "Decal" }, { "lit_transparent_backlit", "Geometry" }, { "lit_emissive_aberration", "Specialty" },
            { "cloaking", "Specialty" }, { "hair_opaque", "Geometry" }, { "lit_paintshop_forward", "Weapons" }, { "sky_latlong_hdr", "Geometry" },
            { "hacked", "Specialty" }, { "lit_decal_metallic_fullspec", "Decal" }, { "thermal_scope", "Specialty" }, { "shock_field", "Specialty" },
            { "lit_decal_ao", "Decal" }, { "lit_emissive_synapse", "Specialty" }, { "fxanim_decal_plus", "Decal" }, { "lit_backlit_scroll", "Geometry" },
            { "lit_decal_offsets_plus", "Decal" }, { "emissive_add", "Geometry" }, { "emissive_passthrough", "Specialty" }, { "lit_decal_normal", "Decal" },
            { "lit_decal", "Decal" }, { "lit_alphatest", "Geometry" }, { "lit_plus", "Geometry Plus" },
        };

        // BO3 type -> its script-driven variant (BO3's own type list; categories are the same as the base type's)
        static readonly Dictionary<string, string> Bo3ScriptTypes = new Dictionary<string, string>
        {
            { "lit_emissive", "lit_emissive_script" }, { "lit_emissive_plus", "lit_emissive_script_plus" },
            { "lit_emissive_advanced", "lit_emissive_script_advanced" },
            { "lit_emissive_advanced_fullspec", "lit_emissive_script_advanced_fullspec" },
            { "lit_emissive_scroll", "lit_emissive_scroll_script" }, { "lit_emissive_transparent", "lit_emissive_transparent_script" },
            { "lit_transparent_reveal", "lit_transparent_reveal_script" }, { "lit_alphatest_reveal", "lit_alphatest_reveal_script" },
            { "lit_decal_reveal", "lit_decal_reveal_script" }, { "decal_emissive", "decal_emissive_script" },
            { "hair_reveal", "hair_reveal_script" },
        };

        static void Bo3MaterialType(string techset, bool emissive, HashSet<string> features, out string category, out string type)
        {
            string t = TechsetBase(techset).ToLowerInvariant();
            bool spec = features.Contains("specColorMap") && features.Contains("glossMap");
            // Technique set name not known yet: go by its textures - a reveal map means a revealed decal (BO4's elixir
            // icons: reveal written to the G-buffer alpha), anything else is treated as lit
            if (t.StartsWith("hash_"))
            {
                // decals (from the G-buffer shader - ShaderAnalyzer.IsDecal) and revealed ones (elixir icons)
                if (features.Contains("decal") || features.Contains("revealMap") || features.Contains("alphaRevealMap")) { BestDecalType(features, out category, out type); return; }
                t = "lit";
            }
            // UI / 2D technique sets (2d_blend, 2d_add..., uie_*, ui_*) -> BO3's 2D types (category "2d"); BO3's UI draws
            // images through these (its stock UI materials are 2d_blend: colorMap = the image, tileColor "no tile")
            if (t.StartsWith("2d") || t.StartsWith("uie_") || t.StartsWith("ui_"))
            {
                type = Bo3Types.ContainsKey(t) ? t : "2d_blend";
                category = "2d";
                return;
            }
            // stencil writes (BO4's set_stencil_128 - the scope ADS models' lens masks that the reticle is clipped to): BO3 has the
            // same technique under the same name (techsetdefs_stable\Code\set_stencil_128: no colour, depth test, stencil ref 128,
            // game only), and BO3's own scopes use it (mtl_wpn_t7_sniper_svg100_scope_stencil, Code category). Not in
            // bo3_material_types.tsv (Code types aren't listed), so named here; ExportMaterial writes it without textures.
            if (t.StartsWith("set_stencil"))
            {
                category = "Code";
                type = t;
                return;
            }
            // scrolling glow layers (BO4 emissiveMap1-3, its weapon camos' shader) = BO3's lit_emissive_scroll with as many
            // layers as BO4 samples: one (the Ray Gun Mk2 glow parts) = lit_emissive_scroll, two = _2layer, three = _3layer
            // (THREE_LAYER) - a 3-layer type on a 1-layer material left layers 2 / 3 at zero. BestVariant adds _plus /
            // _advanced for gloss, AO, spec
            if (features.Contains("emissiveMap1") || features.Contains("emissiveMap2") || features.Contains("emissiveMap3"))
            {
                int layers = features.Contains("emissiveMap3") ? 3 : features.Contains("emissiveMap2") ? 2 : 1;
                type = BestVariant(layers == 3 ? "lit_emissive_scroll_3layer" : layers == 2 ? "lit_emissive_scroll_2layer" : "lit_emissive_scroll", features);
                category = Bo3Types.ContainsKey(type) ? Bo3Types[type].Category : "Geometry";
                return;
            }
            bool multiDetail = features.Contains("detailNormalMask") || features.Contains("detailNormal1") || features.Contains("detailNormal2");
            bool transition = features.Contains("transColorMap") || features.Contains("transRevealMap");
            string sameCat;
            // BO4 textures that BO3 only takes in a more specific type (inputs from BO3's techsetdefs):
            // a macro colour under lit_micro_tiled's tiled colour -> lit_micro_tiled_macro_color (baseColorMap)
            if (t == "lit_micro_tiled" && features.Contains("baseColor")) { category = "Geometry"; type = "lit_micro_tiled_macro_color"; }
            // a reveal map on lit_transparent -> lit_transparent_reveal (revealMap = alphaRevealMap)
            else if (t == "lit_transparent" && features.Contains("revealMap")) { category = "Geometry"; type = "lit_transparent_reveal"; }
            // clear plastic / glass: BO4's transparent technique with a transmission thickness map (Cordite mag_plastic: a
            // ~10% alpha glass colour, glossy reflections at full strength over it) -> BO3's glass (premultiplied, the
            // reflections don't fade with the alpha - lit_transparent's do, leaving it near invisible). BO3's own clear
            // weapon parts are glass too (mtl_wpn_t7_xr2_mag_glass, mtl_wpn_t7_pistol_mr6_glass).
            else if (t.StartsWith("lit_transparent") && features.Contains("transmission")) { category = "Geometry"; type = "glass"; }
            // transition maps (BO4 keeps them inside lit / skin) -> BO3's Transition types (transColorMap, transNormalMap,
            // transGlossMap, transRevealMap); a colour spec = lit_transition_fullspec (specularMap), a mask = lit_transition_advanced
            else if (t == "skin" && features.Contains("meltRevealMap")) { category = "Transition"; type = "skin_transition_melt"; }
            else if (t == "skin" && transition) { category = "Transition"; type = "skin_transition"; }
            else if (t == "lit" && transition) { category = "Transition"; type = !features.Contains("specColorMap") ? "lit_transition" : features.Contains("specMask") ? "lit_transition_advanced" : "lit_transition_fullspec"; }
            // an alpha-tested lit with a reveal map (BO4's feathers) -> lit_alphatest_reveal
            else if (t == "lit" && features.Contains("alphaTest") && features.Contains("revealMap")) { category = "Geometry"; type = "lit_alphatest_reveal"; }
            else if (Bo3SameNameTypes.TryGetValue(t, out sameCat)) { category = sameCat; type = t; }
            // BO4-only types -> the closest BO3 one (an APE lit_micro_tile_mix compiles as lit_micro_tile_blend). BO3's
            // techsetdefs give the layers: a third layer (colorMapDetail3 / detailMap3) is lit_micro_tile_triple_mix (mix
            // map R = layer 2, G = layer 3, as BO4's shader reads it); a break-up map with no mix map is the grime mix
            else if (t == "lit_micro_tile_mix")
            {
                // (BestVariant below adds _plus / _advanced for gloss, AO and spec maps in any layer)
                category = "Geometry";
                if (features.Contains("layer3")) type = "lit_micro_tile_triple_mix";
                else if (features.Contains("breakUpMap") && !features.Contains("mixMap")) type = "lit_micro_tile_grime_mix";
                else type = "lit_micro_tile_blend";
            }
            else if (t == "hair_cinematic") { category = "Geometry"; type = "hair"; }
            else if (t.Contains("decal")) BestDecalType(features, out category, out type);
            else if (t.Contains("alphatest")) { category = "Geometry"; type = "lit_alphatest"; }
            else if (t.Contains("transparent") || t.Contains("blend")) { category = "Geometry"; type = "lit_transparent"; }
            // a glow map next to a real colour map (Brutus' helmet: lit techset with emissiveMap): BO3's lit doesn't glow,
            // and only lit_emissive_advanced_fullspec keeps both (colour in colorMap, glow in colorMap00)
            // an alpha-blended glow (54 of BO4's lit_emissive technique sets blend SRC_ALPHA / INV_SRC_ALPHA, e.g. the Spectral Shield's
            // rune quad) -> lit_emissive_transparent: its shader adds the glow's brightness to the colour's alpha exactly as BO4's does
            else if ((t.Contains("emissive") || emissive) && features.Contains("blended") && Bo3Types.ContainsKey("lit_emissive_transparent"))
            { category = "Geometry"; type = "lit_emissive_transparent"; }
            else if (t.Contains("emissive") || emissive || (features.Contains("emissiveMap") && features.Contains("colorMap")))
            {
                if (spec || (features.Contains("emissiveMap") && features.Contains("colorMap"))) { category = "Geometry Advanced"; type = "lit_emissive_advanced_fullspec"; }
                else { category = "Geometry"; type = "lit_emissive"; }
            }
            else if (t == "skin" || t == "hair" || t == "glass" || t == "cloth") { category = "Geometry"; type = t; }
            // Alpha-tested lit (its shaders discard pixels) -> BO3's lit_alphatest family
            else if (t == "lit" && features.Contains("alphaTest") && spec) { category = "Geometry Advanced"; type = "lit_alphatest_advanced_fullspec"; }
            else if (t == "lit" && features.Contains("alphaTest") && features.Contains("detailMap")) { category = "Geometry Plus"; type = "lit_alphatest_plus"; }
            else if (t == "lit" && features.Contains("alphaTest")) { category = "Geometry"; type = "lit_alphatest"; }
            else if (t == "lit" && multiDetail) { category = "Character Customization"; type = "lit_multidetail_advanced_fullspec_cc"; }
            else if (t == "lit" && spec) { category = "Geometry Advanced"; type = "lit_advanced_fullspec"; }
            else { category = "Geometry"; type = "lit"; }

            string best = BestVariant(type, features);
            if (best != type) { type = best; category = Bo3Types[best].Category; }

            // A shader that reads a colour spec (RGB - not all do, see ShaderAnalyzer.SpecIsMask) can't use BO3's
            // lit_micro_tiled_advanced, which only takes a spec mask - the image would get two semantics (the shotgun's
            // micro_metal_base_01 + handguard_shroud_base). lit_detail_advanced_fullspec is the same shader (same textures,
            // detail map / scale / height) with the colour spec (USE_COLOR_SPEC); it only lacks the micro tile's world
            // offset (USE_WORLD_TILE_OFFSET). The macro colour variant has no fullspec twin and keeps its mask.
            if (type == "lit_micro_tiled_advanced" && features.Contains("specColorMap") && !features.Contains("specMask") && Bo3Types.ContainsKey("lit_detail_advanced_fullspec"))
            {
                type = "lit_detail_advanced_fullspec";
                category = Bo3Types[type].Category;
            }
            // Same for the 2-layer blend: a BO4 micro-tile shader that reads its layers' spec maps as RGB (no tint - #b2f8026e,
            // #eb1f518d: the Mk2 attachments' and grenade screw's) -> BO3's lit_micro_tile_mix_fullspec, the blend's colour-spec
            // twin (same textures and keys, specularMap instead of specularMask, no spec tints)
            if (type == "lit_micro_tile_blend_advanced" && features.Contains("specRgb") && Bo3Types.ContainsKey("lit_micro_tile_mix_fullspec"))
            {
                type = "lit_micro_tile_mix_fullspec";
                category = Bo3Types[type].Category;
            }
        }

        // BO3 decal types by the textures they take (techsetdefs); a reveal map limits it to the reveal ones
        static readonly string[] Bo3DecalTypes = { "lit_decal_diffuse", "lit_decal_diffuse_normal", "lit_decal", "lit_decal_plus", "lit_decal_advanced", "lit_decal_advanced_fullspec",
            "lit_decal_diffuse_spec_gloss", "lit_decal_diffuse_spec_gloss_advanced", "lit_decal_normal", "lit_decal_normal_ao", "lit_decal_ao" };
        static readonly string[] Bo3RevealDecalTypes = { "lit_decal_reveal", "lit_decal_reveal_plus", "lit_decal_reveal_advanced", "lit_decal_diffuse_reveal",
            "lit_decal_diffuse_spec_gloss_reveal", "lit_decal_diffuse_spec_gloss_reveal_advanced", "lit_decal_normal_reveal" };

        // G-buffer targets each BO3 decal type writes (0 albedo, 1 normal, 2 gloss / spec / AO) - from its techsetdef's
        // purpose (the normal-only types' colorMap only feeds the alpha mask)
        static readonly Dictionary<string, string> Bo3DecalWrites = new Dictionary<string, string>
        {
            { "lit_decal_diffuse", "0" }, { "lit_decal_diffuse_normal", "01" }, { "lit_decal", "012" }, { "lit_decal_plus", "012" },
            { "lit_decal_advanced", "012" }, { "lit_decal_advanced_fullspec", "012" }, { "lit_decal_diffuse_spec_gloss", "02" }, { "lit_decal_diffuse_spec_gloss_advanced", "02" },
            { "lit_decal_normal", "1" }, { "lit_decal_normal_ao", "12" }, { "lit_decal_ao", "2" },
            { "lit_decal_reveal", "012" }, { "lit_decal_reveal_plus", "012" }, { "lit_decal_reveal_advanced", "012" }, { "lit_decal_diffuse_reveal", "0" },
            { "lit_decal_diffuse_spec_gloss_reveal", "02" }, { "lit_decal_diffuse_spec_gloss_reveal_advanced", "02" }, { "lit_decal_normal_reveal", "1" },
        };

        // The decal type that takes the most of the material's real textures (ties: fewer inputs); BO4's colour spec
        // map wants a fullspec type, as in BestVariant
        static void BestDecalType(HashSet<string> features, out string category, out string type)
        {
            bool reveal = features.Contains("revealMap") || features.Contains("alphaRevealMap");
            type = reveal ? "lit_decal_reveal" : "lit_decal";
            int bestScore = int.MinValue;
            foreach (var cand in reveal ? Bo3RevealDecalTypes : Bo3DecalTypes)
            {
                Bo3TypeInfo info;
                if (!Bo3Types.TryGetValue(cand, out info)) continue;
                int covered = 0;
                foreach (var f in features) if (Bo3TypeSlot(cand, f) != null) covered++;
                string[] spec;
                int specMismatch = info.Inputs.TryGetValue("specColorMap", out spec) && (spec[2] == "specularMap") != (features.Contains("specColorMap") && !features.Contains("specMask")) ? 1 : 0;
                // what the BO4 decal writes (G-buffer albedo / normal / gloss-AO) against what the BO3 type writes - decides
                // between types when the material's own textures are flat placeholders (nothing to cover)
                int writes = 0;
                string bo3Writes;
                if (features.Contains("decal") && Bo3DecalWrites.TryGetValue(cand, out bo3Writes))
                    foreach (char c in "012") writes += features.Contains("gbuffer" + c) == (bo3Writes.IndexOf(c) >= 0) ? 1 : -1;
                int score = covered * 1000 + writes * 300 - specMismatch * 100 - info.Inputs.Count * 2;
                if (score > bestScore) { bestScore = score; type = cand; }
            }
            category = Bo3Types.ContainsKey(type) ? Bo3Types[type].Category : "Decal";
        }

        // BO3's variants of a type differ only in the textures they take (its techsetdefs): _detail = detail normal,
        // _plus = gloss + AO, _advanced = + spec mask, _advanced_fullspec = + colour spec (_cc: character customization
        // copies). Among the chosen type's variants, the one that takes the most of the material's real textures; BO4's spec
        // map is a colour (specularMap) - with none, a mask left black is BO4's 0.04 dielectric; ties go to fewer inputs.
        static readonly string[] VariantStems = { "lit", "lit_alphatest", "lit_emissive", "lit_emissive_transparent", "lit_transparent", "lit_micro_tiled", "lit_flag", "lit_backlit", "cloth", "lit_multidetail",
            "lit_micro_tile_blend", "lit_micro_tile_triple_mix", "lit_micro_tile_grime_mix", "lit_micro_tiled_macro_color", "lit_transparent_reveal",
            "lit_emissive_scroll_3layer", "lit_emissive_scroll_2layer", "lit_emissive_scroll" };
        static readonly string[] VariantSuffixes = { "", "_detail", "_plus", "_advanced", "_advanced_fullspec" };
        static readonly string[] VariantSuffixesCc = { "_cc", "_detail_cc", "_plus_cc", "_advanced_cc", "_advanced_fullspec_cc" };

        static string BestVariant(string type, HashSet<string> features)
        {
            var suffixes = type.EndsWith("_cc") ? VariantSuffixesCc : VariantSuffixes;
            string stem = null;
            foreach (var s in VariantStems)
                foreach (var x in suffixes)
                    if (type == s + x && (stem == null || s.Length > stem.Length)) stem = s;
            if (stem == null || !Bo3Types.ContainsKey(type)) return type;
            bool colourSpec = features.Contains("specColorMap") && !features.Contains("specMask");
            string best = type;
            int bestScore = int.MinValue;
            foreach (var x in suffixes)
            {
                Bo3TypeInfo info;
                string cand = stem + x;
                if (!Bo3Types.TryGetValue(cand, out info)) continue;
                int covered = 0;
                foreach (var f in features) if (Bo3TypeSlot(cand, f) != null) covered++;
                string[] spec;
                int specMismatch = info.Inputs.TryGetValue("specColorMap", out spec) && (spec[2] == "specularMap") != colourSpec ? 1 : 0;
                int score = covered * 1000 - specMismatch * 100 - info.Inputs.Count * 2 + (cand == type ? 1 : 0);
                if (score > bestScore) { bestScore = score; best = cand; }
            }
            return best;
        }

        // lit_micro_tile_blend's layer slots (fallback when dictionaries\bo3_material_types.tsv is missing - same as BO3's
        // techsetdef): detail 1 = colorMap + detailMap, detail 2 = colorMap01 + colorMap00, mix map = alphaRevealMap, base
        // normal = normalMap. BO4's layer textures go to the matching layer (its base colour / gloss stay in colorMap /
        // cosinePowerMap).
        static readonly Dictionary<string, string[]> Bo3MicroTileSlots = new Dictionary<string, string[]>
        {
            { "detailMap",       new[] { "detailMap",  "normalMap",    "Normal",       "compressed" } },
            { "detailMap1",      new[] { "detailMap",  "normalMap",    "Normal",       "compressed" } },
            { "detailMap2",      new[] { "colorMap00", "normalMap",    "Normal",       "compressed" } },
            { "colorMapDetail2", new[] { "colorMap01", "diffuseMap",   "sRGB3chAlpha", "compressed high color" } },
            // layer 2 gloss / spec: colorMap02 / colorMap03 (stock mtl_p7_zm_vending_champagne_blast_metal and BO3's
            // lit_micro_tile_triple_mix_advanced materials: _g image in colorMap02, $spec_simple in colorMap03)
            { "glossMapDetail2",    new[] { "colorMap02", "glossMap",    "Linear1ch",   "compressed" } },
            { "specularMapDetail2", new[] { "colorMap03", "specularMap", "sRGB3ch",     "compressed" } },
            // the mix map is alphaRevealMap (BO3's micro_tile_mix_base techsetdef; 2,267 of 2,335 stock blend materials)
            { "mixMap",          new[] { "alphaRevealMap", "revealMap", "Linear1ch",   "compressed" } },
        };

        // lit_multidetail_advanced_fullspec_cc's detail slots (from BO3's own character materials): detail normals 1-4 in
        // detailMap / colorMap01-03, the mask that picks between them in colorMap04
        static readonly Dictionary<string, string[]> Bo3MultiDetailSlots = new Dictionary<string, string[]>
        {
            { "detailNormal1",    new[] { "detailMap",  "normalMap",    "Normal",    "compressed" } },
            { "detailNormal2",    new[] { "colorMap01", "normalMap",    "Normal",    "compressed" } },
            { "detailNormal3",    new[] { "colorMap02", "normalMap",    "Normal",    "compressed" } },
            { "detailNormal4",    new[] { "colorMap03", "normalMap",    "Normal",    "compressed" } },
            { "detailNormalMask", new[] { "colorMap04", "multipleMask", "Linear4ch", "compressed" } },
        };

        // ------------------------------------------------------------------ Texture files (streamed images)
        // GfxImage +0x00 = stream table: parts at +0x20, 0x28 each = key u64 (xpak hash key), +0x20 u32 packed
        // (cumulative raw size << 4 | level), +0x24 / +0x26 width / height. The part whose size matches the image holds
        // the full-size mip (a part with several mips is the whole chain, largest first). +0x64 = DXGI format.

        /// <summary>One texture to pull out of BO4's xpaks (see Tools\bo4images).</summary>
        public sealed class ImageJob
        {
            public string Name, FileName;
            public ulong Key;
            public int RawSize, Format, Width, Height;
            /// <summary>Used as a normal map - BO4 stores only X/Y, so Z is rebuilt for BO3.</summary>
            public bool Normal;
            /// <summary>Top-mip pixels read from memory for images that aren't streamed (most UI / 2D images) - decoded in-app.</summary>
            public byte[] Resident;
        }

        /// <summary>
        /// Whether a BO4 texture slot holds a normal map: normalMap, detailNormal*, the micro-tile detail normals detailMap /
        /// detailMap1-3 (no "normal" in their name - those came out gold, X/Y only, until 2026-10-22), not the *Mask slots.
        /// BO4 keeps only X/Y; the PNG gets Z rebuilt (blue) for BO3.
        /// </summary>
        public static bool IsNormalSemantic(string semantic)
        {
            if (string.IsNullOrEmpty(semantic) || semantic.EndsWith("Mask", StringComparison.OrdinalIgnoreCase)) return false;
            return semantic.IndexOf("normal", StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(semantic, @"^detailMap\d*$");
        }

        /// <summary>The texture files a material uses (flat placeholders left out). Images that aren't streamed are skipped.</summary>
        public List<ImageJob> MaterialImageJobs(Bo4Asset asset, List<string> skipped)
        {
            var jobs = new List<ImageJob>();
            var m = Read(asset.Header, MaterialSize);
            foreach (var t in ReadMaterialTextures(m))
            {
                if (t.Image == 0 || t.IsPlaceholder || IsBo3StockImage(t.ImageName)) continue; // BO3's own stock images aren't exported
                var job = ImageJobFor(t.Image, t.ImageName);
                if (job != null)
                {
                    job.Normal = IsNormalSemantic(t.Semantic);
                    jobs.Add(job);
                }
                else skipped.Add(t.ImageName + " (not streamed)");
            }
            return jobs;
        }

        // GfxImage (retail 0x80): +0x00 stream header (its parts start at +0x20), +0x18 resident pixels, +0x20 name hash,
        // +0x30 the streamed parts themselves (set even when +0x00 is null - most UI icons), +0x60 top mip size, +0x64 DXGI
        // format, +0x68 / +0x6A width / height
        ImageJob ImageJobFor(long image, string name)
        {
            var img = Read(image, GfxImageSize);
            // +0x30 is the parts' own pointer. In a loaded game they also follow the stream header (+0x00 + 0x20), but not in a
            // zone image, where only the pointer says where they are.
            long table = img.Ptr(0x00);
            long parts = img.Ptr(0x30) != 0 ? img.Ptr(0x30) : table != 0 ? table + 0x20 : 0;
            int width = img.UShort(0x68), height = img.UShort(0x6A);
            if (width == 0) return null;
            if (parts == 0) return ResidentJob(img, name, width, height);
            ImageJob best = null;
            long prev = 0;
            for (int i = 0; i < 8; i++)
            {
                Block e;
                try { e = Read(parts + i * 0x28, 0x28); } catch (InvalidOperationException) { break; }
                uint packed = e.UInt(0x20);
                int w = e.UShort(0x24), h = e.UShort(0x26);
                if (packed == 0 || w == 0 || h == 0) break;
                long cum = packed >> 4;
                // an image's parts have growing cumulative sizes; +0x30 can point into a list shared by many images
                // (UI icons: one part each, packed back to back), so a size that doesn't grow is the next image's
                if (cum <= prev) break;
                if (w == width && h == height)
                    best = new ImageJob { Name = name, FileName = GdtImageName(name) + ".png", Key = (ulong)e.Ptr(0), RawSize = (int)(cum - prev), Format = img.Int(0x64), Width = w, Height = h };
                prev = cum;
            }
            return best ?? ResidentJob(img, name, width, height);
        }

        // An image whose pixels sit in memory (not in an xpak): its top mip, read now, for TextureDecoder
        ImageJob ResidentJob(Block img, string name, int width, int height)
        {
            long pixels = img.Ptr(0x18);
            int fmt = img.Int(0x64), size = TextureDecoder.MipSize(fmt, width, height);
            if (pixels == 0 || size <= 0 || size > 64 * 1024 * 1024) return null;
            byte[] data;
            try { data = mem.Read(pixels, size); } catch (Exception) { return null; }
            return new ImageJob { Name = name, FileName = GdtImageName(name) + ".png", Format = fmt, Width = width, Height = height, RawSize = size, Resident = data };
        }

        public static string GdtImageName(string imageName)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) imageName = imageName.Replace(c, '_');
            return imageName;
        }

        // Technique set -> effect kind ("em" / "lit" / "distort"), learnt from named effect materials, so effect materials
        // whose names the dictionaries don't know still get the right BO3 effect type (e.g. 4b771c6dfc88e293 = BO4's
        // emissive sprite shader, used by 587 named _em materials)
        readonly Dictionary<long, string> effectTechsetKind = new Dictionary<long, string>();

        // Technique sets only effect materials use (named materials on it are >= 90% ei/ / gfx): a material on one whose
        // name the dictionaries don't know is an effect material too (zm_escape: ~800 hash-named ones were typed lit)
        readonly HashSet<long> effectTechsets = new HashSet<long>();

        /// <summary>Learns which technique sets BO4's named effect materials (ei/ el/ ec/ ed/) use, per kind.</summary>
        public void LearnEffectTechsets(IEnumerable<KeyValuePair<long, string>> headerAndName)
        {
            var counts = new Dictionary<long, Dictionary<string, int>>();
            var named = new Dictionary<long, int[]>(); // technique set -> [effect, other] named materials
            foreach (var hn in headerAndName)
            {
                string n = hn.Value ?? "";
                if (n.Length > 0 && !n.StartsWith("hash_"))
                {
                    bool fx = Regex.IsMatch(n, "^e[ilcd]/") || Bo4Asset.MaterialBaseName(n).StartsWith("gfx");
                    try
                    {
                        long set = Read(Read(hn.Key, MaterialSize).Ptr(0x30), 8).Hash(0);
                        int[] c2; if (!named.TryGetValue(set, out c2)) named[set] = c2 = new int[2];
                        c2[fx ? 0 : 1]++;
                    }
                    catch (Exception) { }
                }
                if (!Regex.IsMatch(n, "^e[ilcd]/")) continue;
                string kind = n.Contains("distort") ? "distort" : Regex.IsMatch(n, @"_(em|add|i\d+|hdr)(_|$)") ? "em" : Regex.IsMatch(n, @"_lit(_|$)") ? "lit" : null;
                if (kind == null) continue;
                long ts;
                try { ts = Read(Read(hn.Key, MaterialSize).Ptr(0x30), 8).Hash(0); } catch (Exception) { continue; }
                Dictionary<string, int> d; if (!counts.TryGetValue(ts, out d)) counts[ts] = d = new Dictionary<string, int>();
                int c; d.TryGetValue(kind, out c); d[kind] = c + 1;
            }
            foreach (var kv in counts)
            {
                int total = System.Linq.Enumerable.Sum(kv.Value.Values); var top = System.Linq.Enumerable.First(System.Linq.Enumerable.OrderByDescending(kv.Value, x => x.Value));
                if (total >= 3 && top.Value >= total * 0.6) effectTechsetKind[kv.Key] = top.Key;
            }
            foreach (var kv in named)
                if (kv.Value[0] >= 3 && kv.Value[0] >= (kv.Value[0] + kv.Value[1]) * 0.9) effectTechsets.Add(kv.Key);
        }

        // Surface type (bullet impacts, footsteps): BO4 keeps the index in bits 4-9 of the u16 at material +0x2A, in the
        // same order as BO3's surface list (SurfaceSoundKeys); 0 = default -> "<none>". Found by matching the surface
        // words in 1093 material names (68% agree; the rest are artist choices like concrete set as rock).
        static string SurfaceTypeName(Block m)
        {
            int i = (m.UShort(0x2A) >> 4) & 63;
            return i <= 0 || i >= SurfaceSoundKeys.Length ? "<none>" : SurfaceSoundKeys[i];
        }
        /// <summary>A material used by an effect: always exported as a BO3 effect material, even when its name is unknown.</summary>
        public string ExportEffectMaterial(Bo4Asset asset) { return ExportMaterial(asset.Header, true); }

        string ExportMaterial(long header, bool forceEffect = false)
        {
            var m = Read(header, MaterialSize);
            string name = Bo4Asset.MaterialBaseName(N(m.Hash(0)));
            string techset = TechsetName(m);
            var textures = ReadMaterialTextures(m);

            // BO3 has no emissive slot - lit_emissive glows its colorMap, so an emissive map stands in when there's no color map
            bool hasColor = textures.Exists(t => t.Semantic == "colorMap" && t.Image != 0 && !t.IsPlaceholder);
            var emissive = textures.Find(t => t.Semantic == "emissiveMap" && t.Image != 0 && !t.IsPlaceholder);

            // Effect materials (ei/ class, gfx8_ / gfx_ names): their technique set names aren't known, so the BO3 type
            // comes from the name, the way BO3's own FX materials are named (_em = emissive, _lit = lit, _add = additive)
            bool effect = forceEffect || N(m.Hash(0)).StartsWith("ei/") || name.StartsWith("gfx") || (effectDrawnMaterials != null && effectDrawnMaterials.Contains(header))
                || (name.StartsWith("hash_") && m.Ptr(0x30) != 0 && effectTechsets.Contains(Read(m.Ptr(0x30), 8).Hash(0)));
            // effect materials whose names the dictionaries don't know must start with gfx8_ - Radiant / the FX editor only
            // draw effect materials whose name starts with gfx (the .efx writer references them the same way)
            if (effect && name.StartsWith("hash_")) name = "gfx8_" + name;
            // The real textures the material uses (flat placeholders don't count) - they pick the BO3 type
            var features = new HashSet<string>();
            foreach (var t in textures) if (t.Image != 0 && !t.IsPlaceholder) features.Add(t.Semantic);
            // a transmission thickness map (usually the $white_thickness default) marks BO4's glass-like transparents
            if (textures.Exists(t => t.Semantic == "thicknessMap")) features.Add("transmission");
            // a third micro-tile layer counts with flat placeholder textures too (a flat tinted layer is still blended in)
            if (textures.Exists(t => t.Semantic == "colorMapDetail3" || t.Semantic == "detailMap3")) features.Add("layer3");
            bool overlay = false;
            int overlayScale = -1, overlayCb = 0;
            if (!effect)
            {
                if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
                if (shaders.AlphaTested(header)) features.Add("alphaTest");
                // how the shader reads the spec map picks the BO3 family: one channel + tint = a mask type (_advanced), RGB = _fullspec
                if (features.Contains("specColorMap") && shaders.SpecIsMask(header)) features.Add("specMask");
                // any spec map (layer 1-3) read as RGB: a colour spec
                if (shaders.SpecReadsRgb(header)) features.Add("specRgb");
                // the forward pass's blend state, not the technique set's name, says whether it's transparent
                if (shaders.AlphaBlended(header)) features.Add("blended");
                // a glow-only overlay (no colour map, no lighting, script-driven) is BO3's emissive passthrough, not an opaque lit_emissive
                overlay = !features.Contains("colorMap") && features.Contains("emissiveMap") && Bo3Types.ContainsKey(EmissiveOverlayType) && shaders.EmissiveOverlay(header, out overlayScale, out overlayCb);
                // unnamed technique sets: a G-buffer pass that blends (alpha out) or fills only some targets is a decal
                string targets;
                if (techset.StartsWith("hash_") && shaders.IsDecal(header, out targets))
                {
                    features.Add("decal");
                    foreach (char c in targets) features.Add("gbuffer" + c); // which targets it writes - picks the decal type
                }
            }

            string category, type;
            if (effect)
            {
                // glow / cull / distortion from what the technique set's forward pass does; the name only when it can't be
                // read (then unknown names fall back to the kind the named effect materials on the same technique set have)
                if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
                var behavior = m.Ptr(0x30) != 0 ? shaders.Effect(header) : null;
                string hint = name, kind;
                if (behavior == null && !Regex.IsMatch(name.ToLowerInvariant(), @"_(em|add|lit|hdr|i\d+)(_|$)|distort") && effectTechsetKind.TryGetValue(m.Ptr(0x30) != 0 ? Read(m.Ptr(0x30), 8).Hash(0) : 0, out kind))
                    hint = name + (kind == "distort" ? "_distort" : "_" + kind);
                Bo3EffectType(hint, behavior, out category, out type);
            }
            else if (overlay) { type = EmissiveOverlayType; category = Bo3Types[type].Category; }
            else Bo3MaterialType(techset, emissive != null && !hasColor, features, out category, out type);
            // Script-driven materials (BO4 names them *_script, e.g. mtl_p8_zm_red_statue_spartan_eye_emissive_script; BO4
            // has no separate script technique sets) -> BO3's _script variant of the type, same category
            string scriptType;
            if (!effect && Regex.IsMatch(name, @"_script(_|$)", RegexOptions.IgnoreCase) && Bo3ScriptTypes.TryGetValue(type, out scriptType))
                type = scriptType;
            // BO4's tint mask (lerp(1, colorTint, mask.r)) on opaque lit: BO3's plain lit has no slot for it, lit_multitint
            // tints by the mask's R channel the same way (G/B/A tints left white) - only worth it when the tint isn't white
            if (!effect && (type == "lit" || type == "lit_plus") && features.Contains("tintMask") && ColouredTint(header, m))
            {
                type = type == "lit_plus" ? "lit_multitint_plus" : "lit_multitint";
                category = Bo3Types.ContainsKey(type) ? Bo3Types[type].Category : category;
            }
            // a lens with BO4's scope mask (its lit_transparent shader clears the spec near the screen centre - the aim-in "fade" of
            // scope lenses): BO3's lit_transparent_scope is the same mask (USE_SCOPE_MASK: diameters in pixels, spec crush). Only
            // when the mask is on (non-zero outer diameter - the Flechette's lens has 0 0: no mask in BO4 either)
            float[] scopeMask = null;
            if (!effect && (type.StartsWith("lit_transparent") || type == "glass") && Bo3Types.ContainsKey(ScopeLensType))
            {
                scopeMask = ScopeMask(header, m);
                if (scopeMask != null) { type = ScopeLensType; category = Bo3Types[type].Category; }
            }
            bool multiDetail = type == "lit_multidetail_advanced_fullspec_cc";
            // BO4's 3-layer mix map levels that change the mix -> BO3's levels variant (same layers + levels per mix)
            float[][] mixLevels = type == "lit_micro_tile_triple_mix_advanced" ? MixLevels(header, m) : null;
            if (mixLevels != null) type = "lit_micro_tile_triple_mix_levels_advanced";

            var fields = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("materialCategory", category),
                new KeyValuePair<string, string>("materialType", overlay ? EmissiveOverlayTypeT8 : type),
                new KeyValuePair<string, string>("surfaceType", SurfaceTypeName(m)),
                new KeyValuePair<string, string>("template", "material.template"),
                new KeyValuePair<string, string>("usage", "<not in editor>"),
            };
            if (category == "2d") fields.Add(new KeyValuePair<string, string>("tileColor", "no tile")); // UI images clamp, like BO3's
            // a stencil write takes no textures or settings (its techsetdef fixes colorMap to $white): the entry BO3's own have
            if (type.StartsWith("set_stencil"))
            {
                fields.Add(new KeyValuePair<string, string>("textureAtlasColumnCount", "1"));
                fields.Add(new KeyValuePair<string, string>("textureAtlasRowCount", "1"));
                fields.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
                var ssb = new StringBuilder();
                ssb.AppendLine("// BO4 technique set: " + techset);
                ssb.Append(GdtOpen());
                GdtEntry(ssb, name, "material", fields);
                return ssb.Append(GdtClose()).ToString();
            }

            // Texture atlas (flipbooks): material +0x22 rows, +0x23 columns (checked against BO3's GDTs: 8x8 explosion,
            // 4 columns x 2 rows arc...)
            int atlasRows = m.Byte(0x22), atlasCols = m.Byte(0x23);
            if (atlasRows > 0 && atlasCols > 0)
            {
                fields.Add(new KeyValuePair<string, string>("textureAtlasRowCount", atlasRows.ToString()));
                fields.Add(new KeyValuePair<string, string>("textureAtlasColumnCount", atlasCols.ToString()));
            }
            var images = new List<KeyValuePair<string, string[]>>(); // GDT image name -> slot info
            var singleMip = new HashSet<string>(); // images BO4 keeps with one mip level (noMipMaps 1)
            var skipped = new List<string>();
            // the type's own glow input (BO3 lit_emissive*: emissiveMap = colorMap00, colorMap = albedo)
            bool typeEmissive = !effect && Bo3TypeHasInput(type, "emissiveMap");
            // real art first: two BO4 textures can feed one BO3 key (grime mix: mixMap and breakUpMap are both
            // alphaRevealMap) and a flat placeholder mustn't take it
            foreach (var t in System.Linq.Enumerable.OrderBy(textures, x => x.Image == 0 ? 2 : x.IsPlaceholder ? 1 : 0))
            {
                if (overlay && !Bo3TypeHasInput(type, t.Semantic)) // only what this type really samples (no thermal heatmap key)
                {
                    skipped.Add(t.Semantic + " = " + t.ImageName);
                    continue;
                }
                // Effects: BO4's emissiveMap is BO3's Emissive Mask (alphaRevealMap on emissive effect types - 321 of BO3's
                // own; mask images are revealMap / Linear1ch). The colour map keeps its slot.
                if (effect && t.Semantic == "emissiveMap")
                {
                    // a placeholder mask that is one of BO3's own $ images (BO4's 8x8 $white_reveal) is referenced by that name:
                    // without a mask BO3's emissive effect types don't glow (318 of BO3's 319 have one, 215 of them $white_reveal).
                    // Leaving it out made the Mk2-V beam's material draw nothing (2026-11-11)
                    bool stockMask = t.IsPlaceholder && t.ImageName != null && t.ImageName.StartsWith("$");
                    if (t.Image == 0 || (t.IsPlaceholder && !stockMask) || !type.Contains("emissive") || fields.Exists(f => f.Key == "alphaRevealMap")) continue;
                    var maskSlot = Bo3MaterialSlots["alphaRevealMap"];
                    string maskImage = stockMask ? t.ImageName : GdtImageName(t.ImageName);
                    fields.Add(new KeyValuePair<string, string>(maskSlot[0], maskImage));
                    if (!stockMask && !images.Exists(i => i.Key == maskImage)) images.Add(new KeyValuePair<string, string[]>(maskImage, maskSlot));
                    continue;
                }
                if (t.Semantic == "colorMap" && !hasColor && emissive != null && !effect) continue; // the emissive map takes the slot
                // BO3's techsets declare flickerLookupMap (flicker_base) but their compiled shaders don't sample it: any image
                // there fails the link ("technique ... doesn't expose a 'flickerLookupMap' texture" - Cordite sig_02, 2026-10-21)
                if (t.Semantic == "flickerLookupMap")
                {
                    skipped.Add(t.Semantic + " = " + t.ImageName + " (BO3's compiled shaders don't sample it)");
                    continue;
                }
                string semantic = t.Semantic == "emissiveMap" && !hasColor && !typeEmissive ? "colorMap" : t.Semantic;
                string[] slot = null;
                // model materials: the slot BO3's techsetdef gives this input in the chosen type, else the built-in tables
                // 2D (UI) materials: the colour map is a 2D image (BO3's techsetdef gives it no image semantic)
                bool found = t.Image != 0 && ((category == "2d" && semantic == "colorMap" && (slot = Bo3TwoDSlot) != null)
                    || (!effect && (slot = Bo3TypeSlot(type, semantic)) != null)
                    || (multiDetail && Bo3MultiDetailSlots.TryGetValue(semantic, out slot))
                    || (type.StartsWith("lit_micro_tile_blend") && Bo3MicroTileSlots.TryGetValue(semantic, out slot))
                    || Bo3MaterialSlots.TryGetValue(semantic, out slot));
                // lit_emissive_advanced_fullspec keeps its colour map and takes the glow in colorMap00 (as Brutus' helmet)
                if (!found && t.Image != 0 && semantic == "emissiveMap" && type == "lit_emissive_advanced_fullspec")
                {
                    slot = new[] { "colorMap00", "diffuseMap", "sRGB3chAlpha", "compressed high color" };
                    found = true;
                }
                if (!found)
                {
                    skipped.Add(t.Semantic + (t.Image == 0 ? " (image not loaded)" : " = " + t.ImageName));
                    continue;
                }
                // a key the chosen BO3 type doesn't take (the generic slot table's fallback): the linker refuses it ("technique ...
                // doesn't expose a 'colorMap' texture" - the Swordfish's engraved decals: BO4 binds its normal map in the colour slot
                // too, read only by a side pass; BO3's lit_decal_normal_reveal has reveal + normal only, 2026-11-24)
                Bo3TypeInfo keyInfo;
                if (!effect && category != "2d" && Bo3Types.TryGetValue(type, out keyInfo) && !System.Linq.Enumerable.Any(keyInfo.Inputs.Values, v => v[0] == slot[0]))
                {
                    skipped.Add(t.Semantic + " = " + t.ImageName + " (" + type + " has no " + slot[0] + ")");
                    continue;
                }
                if (fields.Exists(f => f.Key == slot[0])) continue;
                // effect colour maps are "effectMap" images in BO3 (its own fxt_ images: effectMap / sRGB3chAlpha) - the
                // linker refuses a diffuseMap there
                if (effect && slot[0] == "colorMap") slot = new[] { "colorMap", "effectMap", "sRGB3chAlpha", "compressed high color" };
                // BO4's default textures are BO3's stock images of the same name: written as is (no image entry, BO3 has it)
                // ...unless BO3's image is a 2D (UI) one in a model slot: the linker refuses it ("Image '$white' (colorMap) has a
                // mismatched usage ( '2d' expected: [diffuseMap] )" - BO4's scope stencils) - the flat-texture path below then
                // picks the stock default of the slot's own usage ($white_diffuse)
                bool stock2dMismatch = t.IsPlaceholder && slot[1] != "2d" && Bo3Stock2dImages.Contains(t.ImageName);
                if (IsBo3StockImage(t.ImageName) && !stock2dMismatch)
                {
                    fields.Add(new KeyValuePair<string, string>(slot[0], t.ImageName.ToLowerInvariant()));
                    continue;
                }
                if (t.IsPlaceholder)
                {
                    // A flat 8x8 texture. BO4's aren't all the same - a spec mask can be white (tint fully on), black, or a
                    // 0.04 grey dielectric spec colour - so its value is read: a BO3 stock default that matches it is used
                    // (no image entry), otherwise the BO4 image itself is referenced (export it from Images like any texture).
                    // (by usage first: colorMap01 is a detail normal on multidetail but layer 2's colour on micro tile)
                    double? level = PlaceholderLevel(t.Image); // first texel, 0..1 (null = format not decoded)
                    bool white = level == null || level >= 0.98, black = level != null && level <= 0.02;
                    string def;
                    if (slot[1] == "normalMap") def = "$identitynormalmap";
                    else if (slot[1] == "specularMap" || slot[1] == "specularMask")
                        def = level == null ? "$black_specular" : white ? "$white_specular" : black ? "$black_specular" : null;
                    else if (slot[1] == "diffuseMap") def = white ? "$white_diffuse" : null;
                    else if (slot[1] == "glossMap") def = white ? "$white_gloss" : null;
                    else if (slot.Length > 4 && slot[4].StartsWith("$")) def = white || black ? slot[4] : null;
                    else if (!Bo3DefaultImages.TryGetValue(slot[0], out def)) def = null;
                    else if (!white && def != "$identitynormalmap") def = null;
                    if (def != null)
                    {
                        fields.Add(new KeyValuePair<string, string>(slot[0], def));
                        continue;
                    }
                    // no matching stock image: falls through to reference the BO4 placeholder image by its own name
                }
                string image = GdtImageName(t.ImageName);
                fields.Add(new KeyValuePair<string, string>(slot[0], image));
                if (!images.Exists(i => i.Key == image)) images.Add(new KeyValuePair<string, string[]>(image, slot));
                if (t.Mips == 1) singleMip.Add(image);
                // no colour map of its own: the glow is the colour too (as Brutus' approved eye material)
                if (typeEmissive && !overlay && semantic == "emissiveMap" && !hasColor && !fields.Exists(f => f.Key == "colorMap"))
                    fields.Add(new KeyValuePair<string, string>("colorMap", image));
            }
            // spec masks BO4 has no texture for (its no-spec layers write the 0.04 dielectric): black, not the techsetdef's
            // white default (BO3's stock advanced micro tile materials use $black_specular the same way)
            Bo3TypeInfo typeInfo;
            if (!effect && Bo3Types.TryGetValue(type, out typeInfo))
                foreach (var input in typeInfo.Inputs)
                    if (input.Value[2] == "specularMask" && !textures.Exists(x => x.Semantic == input.Key) && !fields.Exists(f => f.Key == input.Value[0]))
                        fields.Add(new KeyValuePair<string, string>(input.Value[0], "$black_specular"));
            Block cb;
            int cbSize = ReadConstantBuffer(m, out cb);
            if (cbSize > 0)
            {
                if (effect) AddEffectSettings(fields, header, cb, cbSize, name);
                else if (overlay) AddEmissiveOverlaySettings(fields, cb, overlayCb, overlayScale);
                else AddMaterialSettings(fields, techset, header, cb, cbSize);
                // a real black tint (BO4: albedo * lerp(1, 0, tint mask)): written only where it comes out the same in BO3 - the BO3
                // type takes the tint mask too, or BO4's mask is flat white (tint everywhere). Elsewhere BO3 would tint the whole surface.
                if (fields.RemoveAll(f => f.Key == ZeroTintKey) > 0 && !fields.Exists(f => f.Key == "colorTint"))
                {
                    var mask = textures.Find(t => t.Semantic == "tintMask");
                    bool whiteMask = mask != null && mask.Image != 0 && mask.IsPlaceholder && (PlaceholderLevel(mask.Image) ?? 0) >= 0.98;
                    if (Bo3TypeHasInput(type, "tintMask") || whiteMask) fields.Add(new KeyValuePair<string, string>("colorTint", "0 0 0 1"));
                }
                // the reticle / cloaking cgNN rows only mean something on those types (their shader patterns also turn
                // up in BO4's camo shaders - zm_escape's PaP camo got cloaking keys)
                if (!overlay && type != "cloaking" && type != "reticle_dynamic_post_blur" && !type.Contains("scroll_3layer") && !type.Contains("scroll_2layer"))
                    fields.RemoveAll(f => Regex.IsMatch(f.Key, @"^cg0[2-9]_[xyzw]$") || ((f.Key == "cg00_x" || f.Key == "cg00_w") && !type.Contains("levels")));
                // the one-layer scroll types keep layer 1's scroll / depth in other keys than the 2 / 3-layer ones
                // (techsetdefs: scrollUVs = gUVScroll02_Angle / gUVScroll03_Angle, layerDepth = waterRoughness)
                if (Regex.IsMatch(type, "^lit_emissive_scroll(_plus|_advanced|_advanced_fullspec)?$"))
                {
                    // the layer's own depth (detailScaleHeight) is these types' waterRoughness: it replaces the plain emissive one
                    if (fields.Exists(f => f.Key == "detailScaleHeight")) fields.RemoveAll(f => f.Key == "waterRoughness");
                }
                if (Regex.IsMatch(type, "^lit_emissive_scroll(_plus|_advanced|_advanced_fullspec)?$"))
                    for (int i = 0; i < fields.Count; i++)
                    {
                        string k = fields[i].Key == "flagRipple1ScrollU" ? "gUVScroll02_Angle" : fields[i].Key == "flagRipple1ScrollV" ? "gUVScroll03_Angle"
                            : fields[i].Key == "detailScaleHeight" ? "waterRoughness" : null;
                        if (k != null) fields[i] = new KeyValuePair<string, string>(k, fields[i].Value);
                    }
            }
            if (mixLevels != null) AddMixLevels(fields, mixLevels);
            // BO4 weapon camos on the scrolling glow shader: BO3's _plus / _advanced scroll types have the camo switch
            // (USE_CAMO_MAPS; BO3's own animated camos set useAsCamo)
            if (Regex.IsMatch(type, "^lit_emissive_scroll(_2layer|_3layer)?_(plus|advanced)$") && name.Contains("camo"))
                fields.Add(new KeyValuePair<string, string>("useAsCamo", "1"));
            string filmNote = ApplyThinFilm(fields, images, ref type);
            // BO4's triple mix that reads its layers' spec maps as RGB (#996a796c - the Vanguard / flechette Mk2 parts): BO3 has no
            // colour-spec triple mix, so our _t8 twin (same keys, thin film too; its three spec slots are colour, specularMap)
            // ...and the same with mix levels (BO4 #b8d96a7f / #de5b64ad - the T8 grenades): BO3's levels type is mask-only too, so
            // its _t8 twin lit_micro_tile_triple_mix_levels_fullspec_t8 (BO3's levels keys + colour specs; 2026-11-18)
            if (!effect && features.Contains("specRgb") && (type == "lit_micro_tile_triple_mix_advanced" || type == "lit_micro_tile_triple_mix_advanced_t8" || type == "lit_micro_tile_triple_mix_levels_advanced"))
            {
                type = type == "lit_micro_tile_triple_mix_levels_advanced" ? TripleMixLevelsColourSpecT8 : TripleMixColourSpecT8;
                fields.RemoveAll(f => f.Key == "materialType");
                fields.Add(new KeyValuePair<string, string>("materialType", type));
                var colourSlots = new[] { "specColorMap", "colorMap03", "colorMap07" };
                for (int i = 0; i < images.Count; i++)
                    if (Array.IndexOf(colourSlots, images[i].Value[0]) >= 0)
                        images[i] = new KeyValuePair<string, string[]>(images[i].Key, new[] { images[i].Value[0], "specularMap", "sRGB3ch", "compressed" });
            }
            // a see-through glow that reads its spec map as RGB (BO4 lit_emissive #16bba2b0 - the Vanguard scope lens, whose spec map
            // the Power Semi lens uses as colour too): BO3's lit_emissive_transparent_advanced is mask-only and no stock shader has the
            // combination, so our _t8 twin (BO3's own program with the colour-spec block - bo3_t8_types; same keys, no specColorTint)
            if (!effect && features.Contains("specRgb") && type == "lit_emissive_transparent_advanced")
            {
                type = EmissiveTransparentColourSpecT8;
                fields.RemoveAll(f => f.Key == "materialType" || f.Key == "specColorTint");
                fields.Add(new KeyValuePair<string, string>("materialType", type));
                for (int i = 0; i < images.Count; i++)
                    if (images[i].Value[0] == "specColorMap")
                        images[i] = new KeyValuePair<string, string[]>(images[i].Key, new[] { "specColorMap", "specularMap", "sRGB3ch", "compressed" });
            }
            // the scope mask's values (lit_transparent_scope: cg00_x / cg00_y = inner / outer diameter in pixels, cg00_z = spec crush)
            if (scopeMask != null)
            {
                fields.RemoveAll(f => f.Key == "cg00_x" || f.Key == "cg00_y" || f.Key == "cg00_z");
                fields.Add(new KeyValuePair<string, string>("cg00_x", F(scopeMask[0])));
                fields.Add(new KeyValuePair<string, string>("cg00_y", F(scopeMask[1])));
                fields.Add(new KeyValuePair<string, string>("cg00_z", F(scopeMask[2])));
            }
            // a reticle BO4 maps by the mesh's own UVs (reticle_dynamic_post_blur#c78950f1 - its vertex shader keeps only projected uv *
            // 0.0001): BO3's projects it by Color_Map_Scale, which shrinks a lens-edge ring drawn in the texture (the Mini14) - our _t8
            // twin samples at the mesh UV exactly as BO4 (same keys; bo3_t8_types)
            if (!effect && type == "reticle_dynamic_post_blur" && shaders != null && shaders.ReticleMeshUv(header))
            {
                type = ReticleMeshUvT8;
                fields.RemoveAll(f => f.Key == "materialType");
                fields.Add(new KeyValuePair<string, string>("materialType", type));
            }
            if (!effect) ApplySoftLightTints(header, m, textures, fields, images);
            fields.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

            var sb = new StringBuilder();
            sb.AppendLine("// BO4 technique set: " + techset);
            foreach (var s in skipped) sb.AppendLine("// BO4 texture with no BO3 slot: " + s);
            if (filmNote != null) sb.AppendLine("// " + filmNote);
            if (cbSize > 0) AppendConstantComments(sb, cb, cbSize);
            sb.Append(GdtOpen());
            GdtEntry(sb, name, "material", fields);
            // flipbooks: BO4 keeps the frame grid on the material (+0x22 rows, +0x23 columns - BO3's MaterialInfo order);
            // BO3 wants it on the image, or a particle draws the whole sheet
            foreach (var i in images) AppendImageEntry(sb, i.Key, i.Value, Math.Max(1, (int)m.Byte(0x22)), Math.Max(1, (int)m.Byte(0x23)), effect, singleMip.Contains(i.Key));
            sb.Append(GdtClose());
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Material settings (constant buffer)
        // Retail BO4 keeps a material's settings as an unnamed float buffer (+0x120 size, +0x128 data). Worked out by comparing
        // materials that exist in both games (BO3 GDT values vs the BO4 buffer) and a BO3 test material compiled with known
        // values. Colours are stored linear; the GDT wants sRGB.
        //
        // Common lit block (lit, lit_micro_*, decals, glass, hair, skin...): +0x04 colorTint RGB (the named "colorTint"
        // record), +0x10 normalHeightScale, +0x14 glossRangeMin, +0x18 glossRangeMax, +0x1C alphaRevealSoftEdge,
        // +0x20 alphaRevealRamp. A few technique variants lay it out differently, so values that don't look like these
        // settings are left out. Variants with a spec colour put specColorTint at +0x14 and the gloss range at +0x20 / +0x24.
        // (Order confirmed with BO3 test materials: BO3 lit = [albedo RGB, height][glossMin, glossMax].) lit_transparent fills
        // it in a later copy (+0x200); lit_weapon_camo has no tint, so its height / gloss start at +0x04; lit_decal_normal(_ao)
        // only has Height Scale, at +0x04.
        //
        // Emissive block - only verified for mc/lit_emissive#b77a4253 (Brutus' eyes; other variants move it), from the
        // disassembled shader: +0x120 scaleRGB (HDR), +0x124 emissiveFalloff, +0x130 emissive tint RGB (colorTint1),
        // +0x13C use gameplay intensity (emissiveIncompetence), +0x140 invertFalloff, +0x148 depth (APE: waterRoughness),
        // +0x150/+0x160/+0x170 extra tint stops (BO4 only), +0x180/+0x190 flicker (lookup row, offset, speed / min, max, power).

        // the stock type's inputs and keys pick the settings; the GDT names our _t8 twin (bo3_t8_types): stock's alpha makes dark texels
        // opaque black and its vertex shader warps the mesh, BO4's shader does neither
        const string TripleMixColourSpecT8 = "lit_micro_tile_triple_mix_fullspec_t8";
        const string TripleMixLevelsColourSpecT8 = "lit_micro_tile_triple_mix_levels_fullspec_t8";
        const string EmissiveTransparentColourSpecT8 = "lit_emissive_transparent_advanced_fullspec_t8";
        const string ReticleMeshUvT8 = "reticle_dynamic_post_blur_t8";
        const string ScopeLensType = "lit_transparent_scope";

        /// <summary>BO4's scope-lens mask from the material's constants (ShaderAnalyzer: scopeDiameterInner / Outer / scopeCrush, the first
        /// copy that holds them), or null when the shader has none or its outer diameter is 0 (mask off).</summary>
        float[] ScopeMask(long header, Block m)
        {
            Block cb;
            int size = ReadConstantBuffer(m, out cb);
            if (size <= 0) return null;
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            var cands = shaders.Candidates(header, size);
            if (!cands.ContainsKey("scopeDiameterOuter")) return null;
            float inner = PickValue(cands, "scopeDiameterInner", cb, size, x => InRange(x, 0, 8192));
            float outer = PickValue(cands, "scopeDiameterOuter", cb, size, x => InRange(x, 0, 8192));
            float crush = PickValue(cands, "scopeCrush", cb, size, x => InRange(x, 0, 1));
            if (!(outer > 0)) return null;
            return new[] { float.IsNaN(inner) ? 0 : inner, outer, float.IsNaN(crush) ? 1 : crush };
        }

        /// <summary>A colour map to copy with BO4's soft-light tint baked in (Source / Target = GDT image names, PNGs in
        /// texture_assets\black_ops_4; R/G/B = BO4's linear tint). Filled while materials export, run once the PNGs exist.</summary>
        public sealed class SoftLightBake { public string Source, Target; public float R, G, B; }
        public readonly List<SoftLightBake> SoftLightBakes = new List<SoftLightBake>();

        /// <summary>
        /// BO4's soft-light colour tint (ShaderAnalyzer.SoftLightTints: 19 BO4 materials) - BO3's types multiply the tint in, so
        /// the layer would come out darker / flatter (mtl_p8_fxp_fluid_blood ~2x). The result depends only on the colour map
        /// and the tint, so it's baked: the layer's colour slot names a copy of its map with the tint applied
        /// (&lt;image&gt;_st&lt;hash&gt;, one per image + tint), and the tint the material wrote for it goes white - BO3's multiply then
        /// leaves the baked colour as is. Exact, no shader. 2026-11-18 (user).
        /// </summary>
        void ApplySoftLightTints(long header, Block m, List<MaterialTexture> textures, List<KeyValuePair<string, string>> fields, List<KeyValuePair<string, string[]>> images)
        {
            long ts = m.Ptr(0x30);
            if (ts == 0) return;
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            List<ShaderAnalyzer.SoftLightTint> layers;
            try { layers = shaders.SoftLightTints(ts, 3); } catch (Exception) { return; }
            if (layers.Count == 0) return;
            int view, viewSize;
            if (!shaders.View(header, 3, out view, out viewSize)) return;
            Block cb;
            int size = ReadConstantBuffer(m, out cb);
            if (size <= 0) return;
            foreach (var layer in layers)
            {
                var tex = textures.Find(t => t.Semantic == layer.Semantic && t.Image != 0);
                if (tex == null || tex.IsPlaceholder || IsBo3StockImage(tex.ImageName)) continue;
                var tint = new float[3];
                bool ok = true;
                for (int c = 0; c < 3; c++)
                {
                    int off = view + layer.Register * 16 + "xyzw".IndexOf(layer.Swizzle[c]) * 4;
                    if (off < 0 || off + 4 > size) { ok = false; break; }
                    tint[c] = cb.Float(off);
                }
                foreach (float v in tint) if (float.IsNaN(v) || v < 0 || v > 64) ok = false;
                if (!ok) continue;
                string source = GdtImageName(tex.ImageName);
                int at = images.FindIndex(i => i.Key == source);
                if (at < 0) continue;
                uint h = 2166136261;
                string key = tint[0].ToString("R", CultureInfo.InvariantCulture) + "," + tint[1].ToString("R", CultureInfo.InvariantCulture) + "," + tint[2].ToString("R", CultureInfo.InvariantCulture);
                foreach (char ch in key) { h ^= ch; h *= 16777619; }
                string target = source + "_st" + h.ToString("x8");
                string slotKey = images[at].Value[0];
                for (int i = 0; i < fields.Count; i++)
                    if (fields[i].Key == slotKey && fields[i].Value == source) fields[i] = new KeyValuePair<string, string>(slotKey, target);
                if (!images.Exists(i => i.Key == target)) images.Add(new KeyValuePair<string, string[]>(target, images[at].Value));
                if (!fields.Exists(f => f.Value == source)) images.RemoveAll(i => i.Key == source); // no other slot uses the plain map
                string bo3Tint = Color(tint[0], tint[1], tint[2], 1);
                for (int i = 0; i < fields.Count; i++)
                    if (Regex.IsMatch(fields[i].Key, @"^colorTint\d*$") && fields[i].Value == bo3Tint) fields[i] = new KeyValuePair<string, string>(fields[i].Key, "1 1 1 1");
                lock (SoftLightBakes) if (!SoftLightBakes.Exists(b => b.Target == target)) SoftLightBakes.Add(new SoftLightBake { Source = source, Target = target, R = tint[0], G = tint[1], B = tint[2] });
            }
        }
        const string ZeroTintKey = "__zeroTint"; // AddMaterialSettings -> ExportMaterial note, never written
        const string EmissiveOverlayType = "emissive_passthrough_transparent_scroll";
        const string EmissiveOverlayTypeT8 = "emissive_passthrough_transparent_scroll_t8";

        // BO4's glow overlay -> BO3's emissive passthrough: same constants in the same order (compared with BO3's compiled shader).
        // Registers relative to UV scale (s): s-1 rotate angle / rate, scroll U / V; s scale, offset; s+1 zoom min / max;
        // s+2 zoom rate, depth, clamp U / V; s+3 HDR scale, falloff; s+4 tint, relative HDR; s+5 invert falloff; s+6..8 tints 1-3.
        // BO3 multiplies by a flicker BO4 doesn't have, so its range is held at 1. The in-game level comes from script (per-object constants).
        void AddEmissiveOverlaySettings(List<KeyValuePair<string, string>> fields, Block cb, int cbOffset, int s)
        {
            Func<int, int, float> v = (reg, comp) => cb.Float(cbOffset + reg * 16 + comp * 4);
            Action<string, float> num = (k, x) => fields.Add(new KeyValuePair<string, string>(k, F(x)));
            Action<string, int> col = (k, reg) => fields.Add(new KeyValuePair<string, string>(k, Color(v(reg, 0), v(reg, 1), v(reg, 2), 1)));
            num("uvScrollAngle", v(s - 1, 0)); num("uvRotationRate", v(s - 1, 1));
            num("flagRipple1ScrollU", v(s - 1, 2)); num("flagRipple1ScrollV", v(s - 1, 3));
            num("detailScaleX", v(s, 0)); num("detailScaleY", v(s, 1)); num("uScroll", v(s, 2)); num("vScroll", v(s, 3));
            num("zoomMin", v(s + 1, 0)); num("zoomMax", v(s + 1, 1));
            num("zoomRate", v(s + 2, 0)); num("detailScaleHeight", v(s + 2, 1));
            num("clampU", v(s + 2, 2) != 0 ? 1 : 0); num("clampV", v(s + 2, 3) != 0 ? 1 : 0);
            num("scaleRGB", v(s + 3, 0)); num("emissiveFalloff", v(s + 3, 1));
            col("colorTint1", s + 4); num("emissiveIncompetence", v(s + 4, 3) != 0 ? 1 : 0);
            num("invertFalloff", v(s + 5, 0) != 0 ? 1 : 0);
            col("colorTint2", s + 6); col("colorTint3", s + 7); col("colorTint4", s + 8);
            num("flickerMin", 1); num("flickerMax", 1); num("flickerPower", 1);
            // APE's script preview (tools only: HDR scale, tint state) at the render override's held state: scriptVector2 y = 1, z = 1 (rob_shield_window)
            num("cg00_x", 1); num("cg00_y", 1);
        }

        int ReadConstantBuffer(Block m, out Block cb)
        {
            cb = default(Block);
            int size = m.Int(0x120);
            long data = m.Ptr(0x128);
            if (size <= 0 || size > MaxConstantBuffer || data == 0) return 0;
            cb = Read(data, size);
            return size;
        }

        // Whether the albedo tint (the shader's lerp(1, tint, mask) row) is something other than white / unset
        bool ColouredTint(long header, Block m)
        {
            Block cb;
            int size = ReadConstantBuffer(m, out cb);
            if (size <= 0) return false;
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            List<int> list;
            if (!shaders.Candidates(header, size).TryGetValue("colorTint", out list)) return false;
            foreach (int o in WithCopies(list, size))
            {
                if (o + 12 > size) continue;
                float r = cb.Float(o), g = cb.Float(o + 4), b = cb.Float(o + 8);
                if (r == 0 && g == 0 && b == 0) continue;
                return Math.Abs(r - 1) > 0.002 || Math.Abs(g - 1) > 0.002 || Math.Abs(b - 1) > 0.002;
            }
            return false;
        }

        static readonly HashSet<string> EmissiveVerifiedTechsets = new HashSet<string> { "mc/lit_emissive#b77a4253" };

        ShaderAnalyzer shaders;

        /// <summary>Where this technique set keeps each setting, read from its disassembled main pixel shader.</summary>
        public Dictionary<string, int> ShaderLayout(long material, int cbSize)
        {
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            return shaders.Layout(material, cbSize);
        }

        void AddMaterialSettings(List<KeyValuePair<string, string>> fields, string techset, long material, Block cb, int size)
        {
            Action<string, string> set = (k, v) => { fields.RemoveAll(f => f.Key == k); fields.Add(new KeyValuePair<string, string>(k, v)); };
            // FX (ei/) and other named classes use other layouts. A technique set whose name isn't known yet (hash_...)
            // still gets everything its shaders show - just not the fixed layouts, which are per named type.
            bool unnamed = techset.StartsWith("hash_");
            if (!techset.StartsWith("mc/") && !unnamed) return;
            if (!unnamed) AddFixedSettings(set, techset, cb, size);
            ApplyShaderLayout(set, material, cb, size); // what the shader shows wins over the fixed layouts
            // The fixed layout's spec tint (+0x14) is a guess from the values; when the shaders were read and none of them
            // has a spec tint, that spot is something else (lit_backlit's backlightScatterColor, lit_flag's colorTint1...)
            var cands = shaders.Candidates(material, size);
            if (cands.Count > 0 && !cands.ContainsKey("specColorTint") && !cands.ContainsKey("hairSpecTint") && !cands.ContainsKey("mt1.specTint"))
                fields.RemoveAll(f => f.Key == "specColorTint");
        }

        // Our own BO3 material types (bo3_t8_types, installed by the user): <stock type>_t8 that also draws BO4's thin film
        static readonly HashSet<string> Bo3ThinFilmTypes = new HashSet<string> { "lit_micro_tile_triple_mix_advanced_t8" };

        /// <summary>
        /// BO4 thin film (AddMaterialSettings' thinFilm* values, the thinFilmThicknessMap slot): a material with a film on a
        /// stock type that has a _t8 thin-film twin moves to it, the values into the spare generic keys its techset reads -
        /// gdtDB only keeps keys material.awi defines - cg28 = thickness, IOR, map scale X / Y, cg29 xyz = layer switches
        /// (1 = on), colorMap08 = thickness map. Otherwise the values only go in a comment. Returns that comment, or null.
        /// </summary>
        string ApplyThinFilm(List<KeyValuePair<string, string>> fields, List<KeyValuePair<string, string[]>> images, ref string type)
        {
            Func<string, string> get = k => { var f = fields.Find(x => x.Key == k); return f.Key == null ? null : f.Value; };
            string thickness = get("thinFilmThickness"), ior = get("thinFilmIOR"), map = get("thinFilmThicknessMap");
            if (thickness == null && map == null) return null;
            double t, i;
            bool film = double.TryParse(thickness, NumberStyles.Float, CultureInfo.InvariantCulture, out t) && t > 0
                && double.TryParse(ior, NumberStyles.Float, CultureInfo.InvariantCulture, out i) && i > 0;
            string note = "BO4 thin film: thickness " + (thickness ?? "-") + " nm, IOR " + (ior ?? "-") + ", map " + (map ?? "-") +
                ", scale " + (get("thinFilmScaleX") ?? "1") + " " + (get("thinFilmScaleY") ?? "1") +
                (get("thinFilmLayer1") != null ? ", layers " + get("thinFilmLayer1") + get("thinFilmLayer2") + get("thinFilmLayer3") : "");
            var keys = new[] { "thinFilmThickness", "thinFilmIOR", "thinFilmScaleX", "thinFilmScaleY", "thinFilmLayer1", "thinFilmLayer2", "thinFilmLayer3", "thinFilmThicknessMap" };
            fields.RemoveAll(f => Array.IndexOf(keys, f.Key) >= 0);
            if (film && Bo3ThinFilmTypes.Contains(type + "_t8"))
            {
                type += "_t8";
                fields.RemoveAll(f => f.Key == "materialType");
                fields.Add(new KeyValuePair<string, string>("materialType", type));
                Action<string, string> add = (k, v) => fields.Add(new KeyValuePair<string, string>(k, v));
                add("cg28_x", thickness);
                add("cg28_y", ior);
                add("cg28_z", get("thinFilmScaleX") ?? "1");
                add("cg28_w", get("thinFilmScaleY") ?? "1");
                add("cg29_x", get("thinFilmLayer1") ?? "1"); // no layer switches = the whole material
                add("cg29_y", get("thinFilmLayer2") ?? "1");
                add("cg29_z", get("thinFilmLayer3") ?? "1");
                add("cg29_w", "0");
                // a flat BO4 default there can be a BO3 stock image of another usage ($black_reveal: revealMap) - the slot takes
                // thicknessMap images only (link error on the Cordite's sights_cradle_base_mk2), so BO3's own flat thickness map
                if (map != null && map.StartsWith("$") && map.IndexOf("thickness", StringComparison.OrdinalIgnoreCase) < 0)
                    map = map.IndexOf("black", StringComparison.OrdinalIgnoreCase) >= 0 ? "$black_thickness" : "$white_thickness";
                if (map != null) add("colorMap08", map);
                return note + " -> " + type + " (cg28 / cg29 / colorMap08)";
            }
            // no type here draws it: the thickness map's image entry goes too
            if (map != null) images.RemoveAll(x => x.Key == map && !fields.Exists(f => f.Value == map));
            return note + (film ? " - no BO3 type draws it on " + type : " - off");
        }

        // BO3 type for an effect material, from its name like BO3's own FX materials
        // BO3's effect types (from its own GDTs) - only these combinations exist
        static readonly HashSet<string> Bo3EffectTypes = new HashSet<string>
        {
            "effect_cloud_lit_blend", "effect_cloud_lit_blend_nocull", "effect_cloud_lit_blend_nocull_outdoor", "effect_cloud_lit_emissive_blend",
            "effect_cloud_lit_emissive_blend_nocull", "effect_cloud_lit_emissive_blend_nocull_outdoor", "effect_cloud_lit_emissive_blend_outdoor",
            "effect_cloud_emissive_add", "effect_distortion", "effect_lit_blend", "effect_lit_blend_nocull", "effect_lit_blend_nocull_outdoor",
            "effect_lit_blend_outdoor", "effect_lit_emissive_add", "effect_lit_emissive_blend", "effect_lit_emissive_blend_nocull",
            "effect_lit_emissive_blend_nocull_outdoor", "effect_lit_emissive_blend_outdoor", "effect_lit_scroll_emissive_blend",
            "effect_lit_scroll_emissive_blend_nocull", "effect_lit_scroll_emissive_blend_nocull_outdoor", "effect_lit_scroll_emissive_blend_outdoor",
            "effect_lit_specular_blend", "effect_lit_specular_blend_outdoor",
        };

        // BO3 type for an effect material. Glow, culling and distortion come from what BO4's technique set does (behavior -
        // name-free, so hash-named materials and names without BO3's tokens type right: gfx_desat_tracer was typed lit and
        // the Ray Gun Mk2's beam drew as a dark strip); the rest - and everything when the shaders can't be read - from the
        // name tokens the way BO3's own FX materials are named: _em / _lit / _add, scroll, cloud / pcloud, distort, spec,
        // plus _nocull and _oo / outdoor modifiers
        static void Bo3EffectType(string name, ShaderAnalyzer.EffectBehavior behavior, out string category, out string type)
        {
            category = "Effect";
            string n = name.ToLowerInvariant();
            // _hdr: BO4's HDR effects (BC6H colour map, glowing - fire, sparks) are emissive too
            bool add = Regex.IsMatch(n, @"_add(_|$)"), em = add || Regex.IsMatch(n, @"_em(_|$)") || Regex.IsMatch(n, @"_i\d+(_|$)") || Regex.IsMatch(n, @"_hdr(_|$)");
            if (behavior != null) em = add || behavior.Emissive;
            string baseType;
            if (behavior != null ? behavior.Distortion : n.Contains("distort")) baseType = "effect_distortion";
            else if (n.Contains("cloud")) baseType = add ? "effect_cloud_emissive_add" : em ? "effect_cloud_lit_emissive_blend" : "effect_cloud_lit_blend";
            else if (n.Contains("scroll") && em) baseType = "effect_lit_scroll_emissive_blend";
            else if (Regex.IsMatch(n, @"_spec(_|$)")) baseType = "effect_lit_specular_blend";
            else if (add) baseType = "effect_lit_emissive_add";
            else baseType = em ? "effect_lit_emissive_blend" : "effect_lit_blend";
            bool nocull = behavior != null ? behavior.NoCull : n.Contains("nocull"), outdoor = Regex.IsMatch(n, @"_oo(_|$)") || n.Contains("outdoor");
            foreach (var cand in new[] { baseType + (nocull ? "_nocull" : "") + (outdoor ? "_outdoor" : ""), baseType + (nocull ? "_nocull" : ""), baseType + (outdoor ? "_outdoor" : ""), baseType })
                if (Bo3EffectTypes.Contains(cand)) { type = cand; return; }
            type = baseType;
        }

        // The first place a setting is read (over every pass of the technique set) that holds a real value - effects only
        // fill some passes' copies
        // A setting's offsets: where the shaders read it, then the same spot in the block's other copies (the block repeats
        // every 0x100 - some materials only fill a copy no technique view points at, e.g. Brutus' alpha2 at +0x200)
        static List<int> WithCopies(List<int> list, int size)
        {
            var all = new List<int>(list);
            foreach (int o in list)
                for (int c = o % 0x100; c + 4 <= size; c += 0x100)
                    if (!all.Contains(c)) all.Add(c);
            return all;
        }

        float PickValue(Dictionary<string, List<int>> cands, string key, Block cb, int size, Func<float, bool> ok)
        {
            List<int> list;
            if (!cands.TryGetValue(key, out list)) return float.NaN;
            list = WithCopies(list, size);
            float first = float.NaN;
            foreach (int o in list)
            {
                if (o + 4 > size) continue;
                float v = cb.Float(o);
                if (!ok(v)) continue;
                if (float.IsNaN(first)) first = v;
                if (v != 0) return v;
            }
            return first;
        }

        // Effect brightness (scaleRGB). BO4 stores it as 2^stops (its _iNN names: 65536 = 16 stops) and BO3 uses the number the same
        // way, but BO4's bloom (bloom_downsample_cs) never counts a pixel as more than 100 and BO3's has no limit: BO4's values
        // turned into a giant ball of light wherever the map had bloom. Proven in game 2026-12-09 (research\bo4_tonemap_bloom.md).
        //   RealEffectBrightness on (default), for maps with t8_bloom.dll (BO4's limit in BO3's bloom) and t8_tonemap.dll:
        //   relative (_gp_) materials keep BO4's value; absolute ones (useOldHDRScale 1, _pb_ / HDR) get BO4's value / 256. BO4
        //   scales absolute materials by its scene exposure, which BO3 doesn't: at BO4's raw value Brutus' spawn smoke was a solid
        //   white cloud with the sprites' edges showing. /256 = Treyarch's own conversion of most shared materials (BO4 absolute
        //   65536 -> BO3 256: gfx_fire_flame_base_1/2_anim_em, gfx_exp_alpha/billow_md_anim_em, gfx_fire_flicker_base_1_anim_em).
        //   Confirmed in game 2026-12-09 with both DLLs (user: "happy with that"); the Ray Gun's rings stay bright.
        //   Off: BO4's limit on the value itself, for BO3's own bloom (64 -> 61, 256 -> 90, 65536 -> 100) - confirmed on relative ones;
        //   tracers keep BO4's value (the Scythe's 8192 matched BO4 footage without the DLL, 2026-11-25).
        //   The old absolute rule (2^-12, from footage of Brutus' spawn 2026-10-11) came from before the bloom limit and the mask fix.
        public static bool RealEffectBrightness = true;
        internal const float AbsoluteEffectDivisor = 256;
        internal static double Bo4BloomLimit(double v) { return v <= 50 ? v : 100 * (1 - 25 / v); } // y = v/100: 0.5 + 0.5 (1 - 1/(1 + 2(y - 0.5))) = 1 - 1/(4y)
        // BO4's value of each effect material written with the option off: an HDR texture's white point has to go in before the limit
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, double> effectValue = new System.Collections.Concurrent.ConcurrentDictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// An effect material's raw BO4 brightness value (before the 2^NN conversion) and its HDR switch (1 = absolute /
        /// no gameplay intensity, 0 = relative, -1 = not found) - for calibration tools. Null when it has no constants.
        /// </summary>
        public float[] EffectScaleInfo(long header)
        {
            var m = Read(header, MaterialSize);
            Block cb;
            int size = ReadConstantBuffer(m, out cb);
            if (size <= 0) return null;
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            var cands = shaders.Candidates(header, size);
            float hdr = PickValue(cands, "scaleRGB", cb, size, x => InRange(x, 0, 1e9f));
            List<int> gpOffs;
            float abs = cands.TryGetValue("noGameplayIntensity", out gpOffs) && gpOffs[0] + 4 <= size ? (cb.Float(gpOffs[0]) != 0 ? 1 : 0) : -1;
            return new[] { hdr, abs };
        }

        void AddEffectSettings(List<KeyValuePair<string, string>> fields, long material, Block cb, int size, string name)
        {
            Action<string, string> set = (k, v) => { fields.RemoveAll(f => f.Key == k); fields.Add(new KeyValuePair<string, string>(k, v)); };
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            var cands = shaders.Candidates(material, size);

            // HDR / intensity: in the vertex shader, max(vertex colour, global intensity) * this. The value in the material's
            // constants is what counts, never the name: 12 names disagree with their own value (gfx8_fog_slow_sm_anim_em_pb_i08
            // stores 65536) and 184 exported materials have no _iNN at all (2026-11-14). The rule: see RealEffectBrightness.
            // BO3-named tracer materials are written as _t8 copies (EfxMaterialName), so BO3's own tracers keep their 128.
            // Absolute vs relative HDR: the vertex shader's switch uses the HDR scale alone when set (BO4 _pb_ materials) and
            // hdrScale x max(luminance(particle colour), exposure floor) when not (_gp_). BO3's effect shader has the same
            // switch - its techsetdefs read it from GDT key useOldHDRScale (effect_simple: movc cb0[14].x, hdrScale,
            // relative). Left at BO3's default (relative), saturated colours lost brightness: the blue lightning beams
            // (luminance 0.37) came out ~2.7x too dark.
            List<int> gpOffs;
            bool hasSwitch = cands.TryGetValue("noGameplayIntensity", out gpOffs) && gpOffs[0] + 4 <= size;
            bool absolute = hasSwitch && cb.Float(gpOffs[0]) != 0;

            float hdr = PickValue(cands, "scaleRGB", cb, size, x => InRange(x, 0, 1e9f));
            if (!RealEffectBrightness && !float.IsNaN(hdr) && hdr > 0 && !(tracerMaterials != null && tracerMaterials.Contains(material)))
            {
                effectValue[Bo4Asset.MaterialBaseName(name)] = hdr;
                hdr = (float)Bo4BloomLimit(hdr);
            }
            else if (RealEffectBrightness && absolute && !float.IsNaN(hdr) && hdr > 0)
                hdr /= AbsoluteEffectDivisor;
            if (!float.IsNaN(hdr)) set("scaleRGB", F(hdr));
            if (hasSwitch) set("useOldHDRScale", absolute ? "1" : "0");

            // Trail materials: BO3 draws nothing on a trail element unless the material's angle falloff is on (Treyarch's stock
            // trail materials in texture_assets\gfx.gdt all have it; 7 of the 181 stock gfx materials do). With it off BO3 fades
            // the ribbon by the element's angles (BO4 data 65/85) - seen from behind, edge-on, it vanishes - while BO4 draws it.
            // On with 0/0 = no fade, as BO3's own Ray Gun trail material has it (in-game tests 2026-11-04: off / 65-85 nothing,
            // 0/0 the beam). Beams' materials too: BO3's defaults (35 / 65, falloff off) left the Ray Gun Mk2-V beam invisible
            // from first person - seen along its length it's all grazing angle - and 0/0 white showed it (in game 2026-11-11);
            // all of BO3's own beam materials have 0/0. Tracers' materials too: BO3 draws tracers with the same beam code
            // (Tracer_DrawCurve -> FX_Beam_Add), and Treyarch's stock tracer materials (gfx_green_tracer / gfx_red_tracer /
            // gfx_tracer) all have 0/0; at the 35 / 65 default the Scythe's tracer was invisible from behind (2026-11-26).
            if ((trailMaterials != null && trailMaterials.ContainsKey(material)) || (beamMaterials != null && beamMaterials.Contains(material))
                || (tracerMaterials != null && tracerMaterials.Contains(material)))
            {
                set("falloff", "1");
                set("falloffBeginAngle", "0");
                set("falloffEndAngle", "0");
                // with 0/0 every view angle gets the "transparent" colour - material.awi's default 0.5 0.5 0.5 0.5 drew the
                // beam at half colour x half alpha (Treyarch's 7 stock trail mats use 1 1 1 1 / 1 1 1 0.5). BO4 has no angle
                // fade on trails: both colours white = falloff on, but no change
                set("falloffBeginColor", "1 1 1 1");
                set("falloffEndColor", "1 1 1 1");
                // The emissive mask stays: BO4's trail shader (technique 6 of 7e46247dff0a911f) limits the glow to the mask
                // exactly as BO3's effect_simple emissive PS does - glow = mask x alpha^3 x colour x HDR in BO4, mask x alpha^2
                // in BO3 - plus the same lit base (colour x vertex colour x alpha). Read 2026-11-04; $white_reveal was tried and
                // goes beyond BO4.
            }

            // ShadowTransparency: the shadow pass stores its square root (BO3 test material: 5.5 -> 2.3452)
            float shadow = PickValue(cands, "shadowOpacitySqrt", cb, size, x => InRange(x, 0, 1000));
            if (!float.IsNaN(shadow) && shadow != 0) set("translucentShadowOpacity", F(shadow * shadow));

            float desat = PickValue(cands, "desaturationAmount", cb, size, x => InRange(x, 0, 1));
            if (!float.IsNaN(desat)) set("desaturationAmount", F(desat));

            // Levels: (in min, in max, out min, out max) stored linear 0..1 - BO3's GDT has them as 0..255 sRGB. Use the
            // first pass whose copy isn't all zero.
            List<int> rows;
            if (cands.TryGetValue("levels", out rows))
                foreach (int o in rows)
                {
                    if (o + 16 > size) continue;
                    float a = cb.Float(o), b = cb.Float(o + 4), c = cb.Float(o + 8), d = cb.Float(o + 12);
                    if (a == 0 && b == 0 && c == 0 && d == 0) continue;
                    Func<float, string> lv = x => Math.Round(ToSrgb(Math.Min(1, Math.Max(0, x))) * 255).ToString(CultureInfo.InvariantCulture);
                    set("levelsInputMin", lv(a)); set("levelsInputMax", lv(b)); set("levelsOutputMin", lv(c)); set("levelsOutputMax", lv(d));
                    break;
                }
        }

        // Settings found by disassembling the variant's shader (ShaderAnalyzer); each value is range-checked
        void ApplyShaderLayout(Action<string, string> set, long material, Block cb, int size)
        {
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            var cands = shaders.Candidates(material, size);
            // Several passes can each have a copy of the block, and not every copy is filled in for every material (e.g.
            // Brutus' alpha2 only fills the one at +0x200) - so take the first copy that holds a value
            Func<string, float> v = k => PickValue(cands, k, cb, size, x => !float.IsNaN(x));
            Func<string, int, float> at = (k, add) =>
            {
                List<int> list;
                if (!cands.TryGetValue(k, out list)) return float.NaN;
                foreach (int o in list)
                    if (o + 12 <= size && (cb.Float(o) != 0 || cb.Float(o + 4) != 0 || cb.Float(o + 8) != 0)) return o + add + 4 <= size ? cb.Float(o + add) : float.NaN;
                return list[0] + add + 4 <= size ? cb.Float(list[0] + add) : float.NaN;
            };

            float nh = v("normalHeightScale");
            if (InRange(nh, 0, 8)) set("normalHeightScale", F(nh));
            // Gloss min / max as a pair from the same copy (the first whose max isn't 0)
            List<int> mins, maxs;
            if (cands.TryGetValue("glossRangeMin", out mins) && cands.TryGetValue("glossRangeMax", out maxs))
            {
                mins = WithCopies(mins, size); maxs = WithCopies(maxs, size);
                float g0 = float.NaN, g1 = float.NaN;
                for (int i = 0; i < Math.Min(mins.Count, maxs.Count); i++)
                {
                    if (maxs[i] + 4 > size || mins[i] + 4 > size) continue;
                    float a = cb.Float(mins[i]), b = cb.Float(maxs[i]);
                    if (float.IsNaN(g1)) { g0 = a; g1 = b; }
                    if (b != 0) { g0 = a; g1 = b; break; }
                }
                if (InRange(g0, 0, 20) && InRange(g1, 0, 20) && g1 >= g0) { set("glossRangeMin", F(g0)); set("glossRangeMax", F(g1)); }
            }
            // BO4's named "glossRange" constant (min, max) - resolved from BO3's debug build strings; it's BO4's own value,
            // so it wins over the shader-pattern guess above when it holds a real range (some copies are left at 0 0)
            List<int> gr;
            if (cands.TryGetValue("const.glossRange", out gr))
                foreach (int o in WithCopies(gr, size))
                {
                    if (o + 8 > size) continue;
                    float a = cb.Float(o), b = cb.Float(o + 4);
                    if (InRange(a, 0, 20) && InRange(b, 0, 20) && b > a) { set("glossRangeMin", F(a)); set("glossRangeMax", F(b)); break; }
                }

            // No gloss map: the variant's fixed gloss (saturate(x / 17)) - min = max gives it whatever BO3's default map is
            if (!cands.ContainsKey("glossRangeMax") && !cands.ContainsKey("const.glossRange"))
            {
                float gc = v("glossConst");
                if (InRange(gc, 0, 17)) { set("glossRangeMin", F(gc)); set("glossRangeMax", F(gc)); }
            }

            float hdr = v("scaleRGB");
            if (InRange(hdr, 0, 100000)) set("scaleRGB", F(hdr));
            float fall = v("emissiveFalloff");
            if (InRange(fall, 0, 1000)) set("emissiveFalloff", F(fall));
            float inv = v("invertFalloff");
            if (!float.IsNaN(inv)) set("invertFalloff", inv != 0 ? "1" : "0");
            float gp = v("gameplayIntensity");
            if (!float.IsNaN(gp)) set("emissiveIncompetence", gp != 0 ? "1" : "0");
            // Glow depth (APE "Depth", kept in waterRoughness) = BO4's value as stored: the materials both games ship have the
            // same number (BO3 stock t7_perk_base_backlit 0.05, cigarette_single 0.01, talon_spikes 0.01, jumpsphere light 0.1 =
            // BO4's raw depth). Always written: left out, BO3 uses material.awi's default 0.1 (the Spectral Shield's rune quad
            // is 0 in BO4). Before 2026-11-10 it wasn't written at all.
            float depth = v("depth");
            if (InRange(depth, 0, 100)) set("waterRoughness", F(depth));
            float tr = at("emissiveTint", 0), tg = at("emissiveTint", 4), tb = at("emissiveTint", 8);
            if (InRange(tr, 0, 64) && InRange(tg, 0, 64) && InRange(tb, 0, 64)) set("colorTint1", Color(tr, tg, tb, 1));

            // Named constants (the technique's resource table names them with the BO3 key): colours with their 4th value
            // (vegetation uses treeCanopyScatterColor's alpha; the shader reads it)
            // The exact value at the first place a setting is read (for settings where 0 is a real value)
            Func<string, int, float> exact = (k, add) =>
            {
                List<int> list;
                return cands.TryGetValue(k, out list) && list[0] + add + 4 <= size ? cb.Float(list[0] + add) : float.NaN;
            };
            // A colour from the first place a shader reads it that isn't all zero (vegetation / lit_transparent only fill
            // a later technique's copy). All zero = not filled in for this material (e.g. a pass it doesn't use) - left out.
            Func<string, int, float> colorAt = (k, add) =>
            {
                List<int> list;
                if (!cands.TryGetValue(k, out list)) return float.NaN;
                foreach (int o in list)
                    if (o + 12 <= size && (cb.Float(o) != 0 || cb.Float(o + 4) != 0 || cb.Float(o + 8) != 0)) return o + add + 4 <= size ? cb.Float(o + add) : float.NaN;
                return float.NaN;
            };
            foreach (var name in new[] { "backlightScatterColor", "treeCanopyScatterColor", "colorTint1" })
            {
                float r = colorAt("const." + name, 0), g = colorAt("const." + name, 4), b = colorAt("const." + name, 8), a = colorAt("const." + name, 12);
                if (name == "colorTint1") a = 1; // a tint - its 4th value isn't alpha
                if (InRange(r, 0, 64) && InRange(g, 0, 64) && InRange(b, 0, 64)) set(name, Color(r, g, b, InRange(a, 0, 1) ? a : 1));
            }

            // Thin film (BO4's iridescent sheen, ShaderAnalyzer.DetectThinFilm): film thickness, IOR, thickness map UV scale.
            // No BO3 type draws it - kept as keys for a custom material type. BO4 names none of them: the key names are ours.
            // The block copy the shader really reads: lit_transparent only fills a later technique's copy (Cordite
            // mag_plastic: view @256 empty, film 20 nm / IOR 1.55 at 512), so take the first copy with thickness and IOR set
            // and read every film value from that same copy.
            int filmShift = 0;
            List<int> tfl, til;
            if (cands.TryGetValue("thinFilm.thickness", out tfl) && cands.TryGetValue("thinFilm.ior", out til))
                foreach (int o in WithCopies(tfl, size))
                {
                    int d = o - tfl[0];
                    if (o + 4 > size || til[0] + d < 0 || til[0] + d + 4 > size) continue;
                    if (cb.Float(o) > 0 && cb.Float(til[0] + d) > 0) { filmShift = d; break; }
                }
            Func<string, float> film = k => exact(k, filmShift);
            float tft = film("thinFilm.thickness"), tfi = film("thinFilm.ior");
            if (InRange(tft, 0, 100000) && InRange(tfi, 0, 10))
            {
                set("thinFilmThickness", F(tft));
                set("thinFilmIOR", F(tfi));
                float tsx = film("thinFilm.scaleX"), tsy = film("thinFilm.scaleY");
                if (!float.IsNaN(tsx) && !float.IsNaN(tsy)) { set("thinFilmScaleX", F(tsx)); set("thinFilmScaleY", F(tsy)); }
                // per-layer variant: which micro-tile layers get the film (switches, blended by the mix weights)
                for (int n = 1; n <= 3; n++) { float on = film("thinFilm.layer" + n); if (!float.IsNaN(on)) set("thinFilmLayer" + n, on != 0 ? "1" : "0"); }
            }

            // Albedo tint from the shader's lerp(1, tint, alpha) - the row the shader really reads (the fixed +0x04 can be
            // another technique's copy). Layered materials take theirs per layer below.
            if (!cands.ContainsKey("mt1.scaleX"))
            {
                float ctr = colorAt("colorTint", 0), ctg = colorAt("colorTint", 4), ctb = colorAt("colorTint", 8);
                // every copy the shader reads is zero: a real black tint (the Spectral Shield's rune quad: lerp(1, 0, white mask) = black
                // albedo), not an unfilled copy - those have another copy that's set
                List<int> tintRows;
                // (only when the technique's own resource table names the constant colorTint - not a shader-pattern guess)
                if (float.IsNaN(ctr) && cands.ContainsKey("const.colorTint") && cands.TryGetValue("colorTint", out tintRows) && tintRows.Count > 0
                    && System.Linq.Enumerable.All(tintRows, o => o + 12 > size || (cb.Float(o) == 0 && cb.Float(o + 4) == 0 && cb.Float(o + 8) == 0)))
                    set(ZeroTintKey, "1"); // ExportMaterial decides: only safe where the tint mask goes with it
                else if (InRange(ctr, 0, 16) && InRange(ctg, 0, 16) && InRange(ctb, 0, 16)) set("colorTint", Color(ctr, ctg, ctb, 1));
            }

            // Spec tint from the shader's lerp(0.04, tint, spec map)
            float str = colorAt("specColorTint", 0), stg = colorAt("specColorTint", 4), stb = colorAt("specColorTint", 8);
            if (InRange(str, 0, 1) && InRange(stg, 0, 1) && InRange(stb, 0, 1)) set("specColorTint", Color(str, stg, stb, 1));

            // Hair: alpha feather (switch, depth) + view-angle falloff, grey spec tint (the colour is the rest of the row)
            float zf = v("zFeather");
            if (!float.IsNaN(zf)) set("zFeather", zf != 0 ? "1" : "0");
            float zd = v("zFeatherDepth");
            if (InRange(zd, 0, 100000)) set("zFeatherDepth", F(zd));
            float fb = v("falloffBeginAngle"), fe = v("falloffEndAngle");
            if (InRange(fb, 0, 180) && InRange(fe, 0, 180)) { set("falloffBeginAngle", F(fb)); set("falloffEndAngle", F(fe)); }
            float sr = colorAt("hairSpecTint", 0), sg = colorAt("hairSpecTint", 4), sb = colorAt("hairSpecTint", 8);
            if (InRange(sr, 0, 1) && InRange(sg, 0, 1) && InRange(sb, 0, 1)) set("specColorTint", Color(sr, sg, sb, 1));

            // hair: waterRefractionAmount is the 4th value of the height / gloss row (BO3 test: [height, glossMin, glossMax,
            // waterRefractionAmount]; BO4 hair reads it as 1 - x)
            List<int> gmax;
            if (cands.ContainsKey("zFeatherDepth") && cands.TryGetValue("glossRangeMax", out gmax) && gmax[0] % 16 == 8)
            {
                float wr = exact("glossRangeMax", 4);
                if (InRange(wr, 0, 1)) set("waterRefractionAmount", F(wr));
            }

            // reticle_dynamic_post_blur / cloaking: BO3 keeps these in generic cgNN keys. BO3 test materials (unique value
            // per key, compiled and read back) show where each lands; BO4's rows have the same shape and stock-like values:
            //   reticle rows (from the noise-scroll row - 1): 0 = [colorTint2 rgb, cg06_x], 1 = BO4-only pulse / scroll,
            //     2 = [cg00_x, cg04_x, cg08_x, cg09_x], 3 = [colorTint1 rgb, cg00_w], 4 = [cg02_w]. Reticle colours are
            //     stored as typed (not linear) in BO3, and BO4's are 8-bit values too (126/255) - copied straight.
            //   cloaking rows (from the reveal-speed row - 2): 0 = [-, -, cg03_x, cg03_y], 1 = cg02_x..w,
            //     2 = [cg04_x, cg05_x, cg03_z]
            Func<int, string> raw = o => o + 4 <= size ? F(cb.Float(o)) : null;
            // the first 0x100 copy of the rows that holds anything (the reticle's values can sit in a later copy)
            Func<int, int, int> filled = (start, len) =>
            {
                for (int c = start % 0x100; c + len <= size; c += 0x100)
                    for (int o = c; o < c + len; o += 4) if (cb.Float(o) != 0) return c;
                return -1;
            };
            List<int> rb;
            int r0;
            if (cands.TryGetValue("reticleBase", out rb) && filled(rb[0], 0x50) >= 0)
            {
                // the pixel shader's copy is the one with the colours; cg00_x (row 2.x) is the vertex shader's and can sit
                // alone in another copy (BO3 keeps it in another pass too)
                r0 = -1;
                for (int c = rb[0] % 0x100; c + 0x50 <= size && r0 < 0; c += 0x100)
                    foreach (int o in new[] { 0, 4, 8, 0x30, 0x34, 0x38, 0x24, 0x28, 0x2C, 0x40 })
                        if (cb.Float(c + o) != 0) { r0 = c; break; }
                int vsRow = filled(rb[0] + 0x20, 4);
                if (r0 < 0) r0 = rb[0] % 0x100;
                Func<int, string> rawColor = o => F(cb.Float(o)) + " " + F(cb.Float(o + 4)) + " " + F(cb.Float(o + 8)) + " 1";
                set("colorTint2", rawColor(r0)); set("cg06_x", raw(r0 + 12));
                set("cg00_x", raw(vsRow >= 0 ? vsRow : r0 + 0x20)); set("cg04_x", raw(r0 + 0x24)); set("cg08_x", raw(r0 + 0x28)); set("cg09_x", raw(r0 + 0x2C));
                set("colorTint1", rawColor(r0 + 0x30)); set("cg00_w", raw(r0 + 0x3C));
                set("cg02_w", raw(r0 + 0x40));
            }
            List<int> kb;
            // (the scrolling glow shader's zoom pulse also looks like the cloaking reveal - its cgNN are the layers')
            if (cands.TryGetValue("cloakBase", out kb) && !cands.ContainsKey("sl1.rot") && (r0 = filled(kb[0], 0x30)) >= 0)
            {
                set("cg03_x", raw(r0 + 8)); set("cg03_y", raw(r0 + 12));
                set("cg02_x", raw(r0 + 0x10)); set("cg02_y", raw(r0 + 0x14)); set("cg02_z", raw(r0 + 0x18)); set("cg02_w", raw(r0 + 0x1C));
                set("cg04_x", raw(r0 + 0x20)); set("cg05_x", raw(r0 + 0x24)); set("cg03_z", raw(r0 + 0x28));
            }

            // lit_flag wave (vertex shader): (phase + time) * speed
            float fs = exact("flagSpeed", 0), fp = exact("flagPhase", 0);
            if (InRange(fs, -1000, 1000)) set("flagSpeed", F(fs));
            if (InRange(fp, -100000, 100000)) set("flagPhase", F(fp));

            ApplyDetailSettings(set, cands, cb, size);
            ApplyMicroTileLayers(set, cands, cb, size); // micro-tile layers (and lit_micro_tiled's tiling) win
            ApplyScrollLayers(set, cands, cb, size);
        }

        // Scrolling glow layers (ShaderAnalyzer.DetectScrollLayers "sl<n>.*") -> lit_emissive_scroll_3layer's keys (its
        // techsetdef: layer 1 = the scroll_base keys, layers 2 / 3 = cgNN). Per layer: rotation angle (degrees) / rate,
        // scroll U / V, scale X / Y, offset U / V, zoom min / max, zoom rate, parallax depth, clamp U / V, tint.
        static readonly string[][] ScrollLayerKeys =
        {
            new[] { "uvScrollAngle", "uvRotationRate", "flagRipple1ScrollU", "flagRipple1ScrollV", "detailScaleX", "detailScaleY", "uScroll", "vScroll",
                    "zoomMin", "zoomMax", "zoomRate", "detailScaleHeight", "clampU", "clampV", "colorTint1" },
            new[] { "cg00_w", "cg01_x", "cg00_y", "cg00_z", "cg01_y", "cg01_z", "cg01_w", "cg02_x",
                    "cg06_x", "cg06_y", "cg06_z", "cg00_x", "gCheckBox00", "gCheckBox01", "colorTint2" },
            new[] { "cg03_x", "cg03_y", "cg02_z", "cg02_w", "cg03_z", "cg03_w", "cg04_x", "cg04_y",
                    "cg06_w", "cg07_x", "cg07_y", "cg02_y", "gCheckBox02", "gCheckBox03", "colorTint3" },
        };

        // per layer: flicker seed U (style) / V (time), speed, range min / max, power (harshness); flipbook rows, columns,
        // image time - lit_emissive_scroll_3layer's techsetdef (layer 1 from flicker_base / flipbook_base)
        static readonly string[][] ScrollFlickerKeys =
        {
            new[] { "flickerSeedU", "flickerSeedV", "flickerSpeed", "flickerMin", "flickerMax", "flickerPower", "rowCount", "columnCount", "imageTime", "uvMotionToggle1" },
            new[] { "cg07_z", "cg07_w", "cg08_x", "cg08_y", "cg08_z", "cg08_w", "cg04_z", "cg04_w", "cg05_x", "uvMotionToggle2" },
            new[] { "cg09_x", "cg09_y", "cg09_z", "cg09_w", "cg10_x", "cg10_y", "cg05_y", "cg05_z", "cg05_w", "uvMotionToggle3" },
        };

        void ApplyScrollLayers(Action<string, string> set, Dictionary<string, List<int>> cands, Block cb, int size)
        {
            Func<string, int, float> at = (k, add) =>
            {
                List<int> list;
                return cands.TryGetValue(k, out list) && list[0] + add + 4 <= size ? cb.Float(list[0] + add) : float.NaN;
            };
            Action<string, float> num = (k, v) => { if (InRange(v, -100000, 100000)) set(k, F(v)); };
            for (int n = 0; n < 3; n++)
            {
                string p = "sl" + (n + 1) + "."; var k = ScrollLayerKeys[n];
                if (!cands.ContainsKey(p + "rot") && !cands.ContainsKey(p + "tint")) continue;
                num(k[0], at(p + "rot", 0)); num(k[1], at(p + "rot", 4)); num(k[2], at(p + "rot", 8)); num(k[3], at(p + "rot", 12));
                num(k[4], at(p + "so", 0)); num(k[5], at(p + "so", 4)); num(k[6], at(p + "so", 8)); num(k[7], at(p + "so", 12));
                num(k[8], at(p + "zoom", 0)); num(k[9], at(p + "zoom", 4));
                num(k[10], at(p + "rate", 0)); num(k[11], at(p + "rate", 4));
                float cu = at(p + "rate", 8), cv = at(p + "rate", 12);
                if (!float.IsNaN(cu)) set(k[12], cu != 0 ? "1" : "0");
                if (!float.IsNaN(cv)) set(k[13], cv != 0 ? "1" : "0");
                float r = at(p + "tint", 0), g = at(p + "tint", 4), b = at(p + "tint", 8);
                if (InRange(r, 0, 64) && InRange(g, 0, 64) && InRange(b, 0, 64)) set(k[14], Color(r, g, b, 1));
                // flicker: seed (style, time), speed / range (min, max), harshness (BO4 flicker_base = BO3's)
                var fk = ScrollFlickerKeys[n];
                num(fk[0], at(p + "flk", 0)); num(fk[1], at(p + "flk", 4)); num(fk[2], at(p + "flk", 8));
                num(fk[3], at(p + "flr", 0)); num(fk[4], at(p + "flr", 4)); num(fk[5], at(p + "flr", 8));
                // flipbook: BO4 switches it on with .x = BO3's uvMotionToggle<n> (1 flipbook, 0 scroll / rotate)
                float on = at(p + "fb", 0);
                if (!float.IsNaN(on))
                {
                    bool fb = on > 0.5f;
                    set(fk[9], fb ? "1" : "0");
                    set(fk[6], fb ? F(at(p + "fb", 4)) : "1"); set(fk[7], fb ? F(at(p + "fb", 8)) : "1");
                    num(fk[8], at(p + "fb", 12));
                }
            }
            float hdr = at("sl.hdr", 0);
            if (InRange(hdr, 0, 100000)) set("scaleRGB", F(hdr));
            // relative HDR switch (glow x max(lit luminance, exposure floor)) = BO3 relativeHDR / emissiveIncompetence
            float rel = at("sl.relative", 0);
            if (!float.IsNaN(rel)) set("emissiveIncompetence", rel != 0 ? "1" : "0");
        }

        // Detail normal UV scale / height ("dt.<slot>.*" from ShaderAnalyzer.DetectDetail). BO3 keys from its stock
        // materials: detail 1 (detailMap) = detailScaleX/Y + detailScaleHeight, multidetail 2-4 = detail1-3ScaleX/Y +
        // detailScaleHeight1-3 (skin, cloth, lit_plus, detail decals, lit_multidetail_advanced_fullspec_cc)
        static readonly string[][] DetailKeys =
        {
            new[] { "detailScaleX",  "detailScaleY",  "detailScaleHeight",  "detailMap", "detailMap1", "detailNormal1" },
            new[] { "detail1ScaleX", "detail1ScaleY", "detailScaleHeight1", "detailNormal2" },
            new[] { "detail2ScaleX", "detail2ScaleY", "detailScaleHeight2", "detailNormal3" },
            new[] { "detail3ScaleX", "detail3ScaleY", "detailScaleHeight3", "detailNormal4" },
            new[] { "colorDetailScaleX", "colorDetailScaleY", null, "colorMap00" }, // lit_flag's colour detail
        };

        void ApplyDetailSettings(Action<string, string> set, Dictionary<string, List<int>> cands, Block cb, int size)
        {
            Func<string, float> v = k => PickValue(cands, k, cb, size, x => !float.IsNaN(x));
            foreach (var keys in DetailKeys)
                for (int s = 3; s < keys.Length; s++)
                {
                    string p = "dt." + keys[s] + ".";
                    float sx = v(p + "scaleX"), sy = v(p + "scaleY"), h = v(p + "height");
                    if (InRange(sx, 0.0001f, 100000) && InRange(sy, 0.0001f, 100000)) { set(keys[0], F(sx)); set(keys[1], F(sy)); }
                    if (keys[2] != null && InRange(h, -8, 8)) set(keys[2], F(h));
                }
        }

        // lit_micro_tile_mix layers (ShaderAnalyzer.DetectLayers "mt1.*" / "mt2.*" / "mtmix.*") -> lit_micro_tile_blend's
        // keys, from the BO3 test material and stock mtl_p7_zm_vending_champagne_blast_metal (_advanced): layer 1 =
        // detailScaleX/Y, detailScaleHeight, glossRangeMin/Max, uvRotationRate, useWorldOffsets1, colorTint, specColorTint;
        // layer 2 = detail1ScaleX/Y, detailScaleHeight1, glossRangeMin2/Max2, uvRotationRate1, useWorldOffsets2, colorTint1,
        // specColorTint1; mix map = uScale/vScale. Rotation is radians in the buffer, degrees in the GDT (test: 23 -> 0.4014).
        void ApplyMicroTileLayers(Action<string, string> set, Dictionary<string, List<int>> cands, Block cb, int size)
        {
            Func<string, float> v = k => PickValue(cands, k, cb, size, x => !float.IsNaN(x));
            Func<string, int, float> f = (k, add) =>
            {
                List<int> list;
                return cands.TryGetValue(k, out list) && list[0] + add + 4 <= size ? cb.Float(list[0] + add) : float.NaN;
            };
            var keys = new[]
            {
                new[] { "mt1.", "detailScaleX", "detailScaleY", "detailScaleHeight", "glossRangeMin", "glossRangeMax", "uvRotationRate", "useWorldOffsets1", "colorTint", "specColorTint" },
                new[] { "mt2.", "detail1ScaleX", "detail1ScaleY", "detailScaleHeight1", "glossRangeMin2", "glossRangeMax2", "uvRotationRate1", "useWorldOffsets2", "colorTint1", "specColorTint1" },
                // BO4's 3-layer variants -> lit_micro_tile_triple_mix's layer 3 keys (its techsetdef: layer 3's spec tint
                // reads colorTint3)
                new[] { "mt3.", "detail2ScaleX", "detail2ScaleY", "detailScaleHeight2", "glossRangeMin3", "glossRangeMax3", "uvRotationRate2", "useWorldOffsets3", "colorTint2", "colorTint3" },
            };
            foreach (var k in keys)
            {
                string p = k[0];
                if (!cands.ContainsKey(p + "scaleX") && !cands.ContainsKey(p + "glossMax")) continue;
                float sx = v(p + "scaleX"), sy = v(p + "scaleY");
                if (InRange(sx, 0.0001f, 100000) && InRange(sy, 0.0001f, 100000)) { set(k[1], F(sx)); set(k[2], F(sy)); }
                float h = v(p + "height");
                if (InRange(h, -8, 8)) set(k[3], F(h));
                float g0 = f(p + "glossMin", 0), g1 = f(p + "glossMax", 0);
                if (InRange(g0, 0, 20) && InRange(g1, 0, 20)) { set(k[4], F(g0)); set(k[5], F(g1)); }
                float rot = v(p + "rotation");
                if (InRange(rot, -100, 100)) set(k[6], F((float)Math.Round(rot * 180 / Math.PI, 3)));
                float w = v(p + "world");
                if (!float.IsNaN(w)) set(k[7], w != 0 ? "1" : "0");
                float r = f(p + "tint", 0), g = f(p + "tint", 4), b = f(p + "tint", 8);
                if (InRange(r, 0, 16) && InRange(g, 0, 16) && InRange(b, 0, 16)) set(k[8], Color(r, g, b, 1));
                r = f(p + "specTint", 0); g = f(p + "specTint", 4); b = f(p + "specTint", 8);
                if (InRange(r, 0, 1) && InRange(g, 0, 1) && InRange(b, 0, 1)) set(k[9], Color(r, g, b, 1));
                // BO4 uses this layer's RGB spec map untinted - white, not BO3's (193, 194, 194) default
                else if (!cands.ContainsKey(p + "specTint") && cands.ContainsKey(p + "specRgb")) set(k[9], Color(1, 1, 1, 1));
            }
            float mu = v("mtmix.scaleX"), mv = v("mtmix.scaleY");
            if (InRange(mu, 0.0001f, 100000) && InRange(mv, 0.0001f, 100000)) { set("uScale", F(mu)); set("vScale", F(mv)); }
        }

        // 3-layer mix map levels (ShaderAnalyzer "mt2.levels" / "mt3.levels" = inMin, inMax, outMin, outMax for the mix
        // map's R / G channel). Null when the shader has none or all are the identity (0, 1, 0, 1).
        float[][] MixLevels(long header, Block m)
        {
            Block cb;
            int size = ReadConstantBuffer(m, out cb);
            if (size <= 0) return null;
            if (shaders == null) shaders = new ShaderAnalyzer(mem, SemanticName);
            var cands = shaders.Candidates(header, size);
            var levels = new float[2][];
            bool changes = false;
            for (int n = 0; n < 2; n++)
            {
                levels[n] = new float[] { 0, 1, 0, 1 };
                List<int> list;
                if (!cands.TryGetValue("mt" + (n + 2) + ".levels", out list) || list[0] + 16 > size) continue;
                var v = new float[4];
                for (int c = 0; c < 4; c++) v[c] = cb.Float(list[0] + c * 4);
                if (!Array.TrueForAll(v, x => InRange(x, 0, 1))) continue;
                levels[n] = v;
                if (Math.Abs(v[0]) > 1e-4 || Math.Abs(v[1] - 1) > 1e-4 || Math.Abs(v[2]) > 1e-4 || Math.Abs(v[3] - 1) > 1e-4) changes = true;
            }
            return changes ? levels : null;
        }

        // lit_micro_tile_triple_mix_levels_advanced's keys (its techsetdef): levelsInput/OutputMin/Max = mix 1 (layer 2),
        // ...1 = mix 2 (layer 3), typed 0-1 like BO3's stock ones. Its colour maps tile on their own (Color Tile, cg00 =
        // layer 1 x/y + layer 2 x/y, cg01 = layer 3 x/y); BO4 samples each layer's colour with its detail UVs, so they take
        // the layer's detail scale.
        static void AddMixLevels(List<KeyValuePair<string, string>> fields, float[][] levels)
        {
            Action<string, string> set = (k, v) => { fields.RemoveAll(f => f.Key == k); fields.Add(new KeyValuePair<string, string>(k, v)); };
            Func<string, string> get = k => { var f = fields.Find(x => x.Key == k); return f.Key != null ? f.Value : "1"; };
            for (int n = 0; n < 2; n++)
            {
                string s = n == 0 ? "" : "1";
                set("levelsInputMin" + s, F(levels[n][0])); set("levelsInputMax" + s, F(levels[n][1]));
                set("levelsOutputMin" + s, F(levels[n][2])); set("levelsOutputMax" + s, F(levels[n][3]));
            }
            set("cg00_x", get("detailScaleX")); set("cg00_y", get("detailScaleY"));
            set("cg00_z", get("detail1ScaleX")); set("cg00_w", get("detail1ScaleY"));
            set("cg01_x", get("detail2ScaleX")); set("cg01_y", get("detail2ScaleY"));
        }

        void AddFixedSettings(Action<string, string> set, string techset, Block cb, int size)
        {
            string t = TechsetBase(techset);

            if (t == "lit_decal_normal" || t == "lit_decal_normal_ao")
            {
                // Normal-only decals: BO3 stores just Height Scale (BO3 test material), BO4 the same single value at +0x04
                if (size >= 0x10 && InRange(cb.Float(0x04), 0, 8)) set("normalHeightScale", F(cb.Float(0x04)));
                return;
            }
            if (t == "eye") return; // untested - its first value isn't a colour, so don't guess
            if (t == "sky_latlong_hdr" || t == "cloaking" || t == "reticle_dynamic_post_blur") return; // no lit block (shaders checked)

            if (t == "lit_decal_diffuse_reveal")
            {
                // BO3 test material: [softEdge, ramp, scaleU, scaleV][albedo RGB]. BO4: +0x04 colorTint, then the same four
                // values at +0x28..+0x34
                if (size >= 0x38)
                {
                    float r = cb.Float(0x04), g = cb.Float(0x08), b = cb.Float(0x0C);
                    if (InRange(r, 0, 16) && InRange(g, 0, 16) && InRange(b, 0, 16)) set("colorTint", Color(r, g, b, 1));
                    float soft = cb.Float(0x28), ramp = cb.Float(0x2C), su = cb.Float(0x30), sv = cb.Float(0x34);
                    if (InRange(soft, 0, 1) && InRange(ramp, 0, 1)) { set("alphaRevealSoftEdge", F(soft)); set("alphaRevealRamp", F(ramp)); }
                    if (InRange(su, 0.001f, 1000) && InRange(sv, 0.001f, 1000)) { set("revealScaleX", F(su)); set("revealScaleY", F(sv)); }
                }
                return;
            }

            if (t == "lit_weapon_camo")
            {
                // No albedo tint (same as BO3's lit_weapon_camo): +0x04 normalHeightScale, +0x08 / +0x0C gloss range.
                // Confirmed with a BO3 test material; fits most BO4 camo materials (a few variants differ and are skipped).
                if (size >= 0x10)
                {
                    float nh = cb.Float(0x04), g0 = cb.Float(0x08), g1 = cb.Float(0x0C);
                    if (InRange(nh, 0, 8) && InRange(g0, 0, 20) && InRange(g1, 1, 20) && g1 >= g0)
                    {
                        set("normalHeightScale", F(nh));
                        set("glossRangeMin", F(g0));
                        set("glossRangeMax", F(g1));
                    }
                }
                return;
            }

            if (size >= 0x24)
            {
                float r = cb.Float(0x04), g = cb.Float(0x08), b = cb.Float(0x0C);
                // all zero = a row this variant doesn't fill (hair_cinematic's main shader has no tint - it came out black)
                if (InRange(r, 0, 16) && InRange(g, 0, 16) && InRange(b, 0, 16) && (r != 0 || g != 0 || b != 0))
                    set("colorTint", Color(r, g, b, 1));

                // The block is repeated per pass at 0x100 steps; some types (lit_transparent) only fill it in a later copy
                for (int bs = 0; bs <= 0x200 && bs + 0x28 <= size; bs += 0x100)
                    if (AddLitBlock(set, t, cb, bs)) break;
            }

            if (EmissiveVerifiedTechsets.Contains(techset) && size >= 0x150)
            {
                // Read from the variant's disassembled pixel shader (its CB0 is this buffer from +0x100):
                // HDR scale multiplies the final glow, falloff is pow(N.V or 1-N.V, x) (0 = off), the tint's w switches
                // the global gameplay intensity on, invert picks 1-N.V, depth offsets the glow texture by view direction.
                set("scaleRGB", F(cb.Float(0x120)));
                set("emissiveFalloff", F(cb.Float(0x124)));
                set("colorTint1", Color(cb.Float(0x130), cb.Float(0x134), cb.Float(0x138), 1));
                set("emissiveIncompetence", cb.Float(0x13C) != 0 ? "1" : "0");
                set("invertFalloff", cb.Float(0x140) != 0 ? "1" : "0");
                // depth (+0x148) not carried over - see ApplyShaderLayout
            }
        }

        // Height / gloss (and reveal for decals) from one copy of the lit block at bs; false if it doesn't hold them
        static bool AddLitBlock(Action<string, string> set, string t, Block cb, int bs)
        {
            float nh = cb.Float(bs + 0x10), g0 = cb.Float(bs + 0x14), g1 = cb.Float(bs + 0x18), c = cb.Float(bs + 0x1C);
            if (InRange(nh, 0, 8) && InRange(g0, 0, 20) && InRange(g1, 1, 20) && g1 >= g0)
            {
                set("normalHeightScale", F(nh));
                set("glossRangeMin", F(g0));
                set("glossRangeMax", F(g1));
                if (t.Contains("decal") || t.Contains("reveal"))
                {
                    float ramp = cb.Float(bs + 0x20);
                    if (InRange(c, 0, 1) && InRange(ramp, 0, 1)) { set("alphaRevealSoftEdge", F(c)); set("alphaRevealRamp", F(ramp)); }
                }
                return true;
            }
            float s0 = cb.Float(bs + 0x20), s1 = cb.Float(bs + 0x24);
            if (InRange(nh, 0, 8) && InRange(g0, 0, 1) && InRange(g1, 0, 1) && InRange(c, 0, 1) && InRange(s1, 1, 20) && InRange(s0, 0, s1))
            {
                // Variants with a spec colour (e.g. Brutus' torso, lit#b44e3b82): +0x14 specColorTint RGB, gloss range at
                // +0x20 / +0x24. The torso's tint is BO3's default (0.760757 0.764664 0.764664) once converted back.
                set("normalHeightScale", F(nh));
                set("specColorTint", Color(g0, g1, c, 1));
                set("glossRangeMin", F(s0));
                set("glossRangeMax", F(s1));
                return true;
            }
            return false;
        }

        static bool InRange(float v, float min, float max) { return !float.IsNaN(v) && v >= min && v <= max; }

        // Linear -> sRGB (exact curve, as the BO3 linker uses), written the way APE writes colours
        static float ToSrgb(float v)
        {
            if (v <= 0) return 0;
            if (v >= 1) return v; // HDR colours stay as they are
            return v <= 0.0031308f ? v * 12.92f : (float)(1.055 * Math.Pow(v, 1 / 2.4) - 0.055);
        }

        static string Color(float r, float g, float b, float a)
        {
            Func<float, string> c = v => v.ToString("0.######", CultureInfo.InvariantCulture);
            return c(ToSrgb(r)) + " " + c(ToSrgb(g)) + " " + c(ToSrgb(b)) + " " + c(InRange(a, 0, 1) ? a : 1);
        }

        // The raw rows as comments, so the BO4 numbers are there while tuning the material in APE
        static void AppendConstantComments(StringBuilder sb, Block cb, int size)
        {
            var rows = new List<string>();
            for (int r = 0; r + 16 <= size; r += 16)
            {
                if (cb.Int(r) == 0 && cb.Int(r + 4) == 0 && cb.Int(r + 8) == 0 && cb.Int(r + 12) == 0) continue;
                rows.Add(string.Format("0x{0:x3}=[{1} {2} {3} {4}]", r, F(cb.Float(r)), F(cb.Float(r + 4)), F(cb.Float(r + 8)), F(cb.Float(r + 12))));
            }
            for (int i = 0; i < rows.Count; i += 6)
                sb.AppendLine("// BO4 constants (linear): " + string.Join("  ", rows.GetRange(i, Math.Min(6, rows.Count - i))));
        }

        // An image.gdf entry with the stock defaults, pointing at the file the texture export writes
        // noMips: BO4 keeps the image with one mip level (GfxImage +0x75 = level count: 1 on every non-power-of-two image - BO3's
        // converter refuses mips on those, i_igc_lensflare 960x540 - and on BO4's own *_nomip images)
        static void AppendImageEntry(StringBuilder sb, string image, string[] slot, int atlasRows = 1, int atlasColumns = 1, bool effect = false, bool noMips = false)
        {
            var f = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (k, v) => f.Add(new KeyValuePair<string, string>(k, v));
            add("arabicUnsafe", "0");
            add("baseImage", MaterialImageFolder + image + ".png");
            add("clampU", "0");
            add("clampV", "0");
            add("colorSRGB", "0");
            add("compressionMethod", slot[3]);
            add("coreSemantic", slot[2]);
            add("doNotResize", "0");
            add("forceStreaming", "0");
            add("fromAlpha", "0");
            add("germanUnsafe", "0");
            add("glossVarianceScale", "1");
            add("himipStreaming", "0");
            add("imageType", "Texture");
            add("japaneseUnsafe", "0");
            add("legallyApproved", "0");
            add("matureContent", "0");
            add("mipBase", "1/1");
            add("mipMode", "Average");
            add("mipNorm", "0");
            add("noMipMaps", slot[1] == "2d" || noMips ? "1" : "0"); // BO3's own 2D images have no mips
            add("noPicMip", "0");
            add("premulAlpha", "0");
            add("semantic", slot[1]);
            // BO3's own effect images mostly don't stream (a streamed flipbook can sit on a low mip and look blurry) - their
            // emissive masks neither (all 39 fxt_*mask* images in gfx.gdt: streamable 0)
            add("streamable", slot[1] == "effectMap" || effect ? "0" : "1");
            add("textureAtlasColumnCount", "1");
            add("textureAtlasRowCount", "1");
            add("type", "image");
            GdtEntry(sb, image, "image", f);
        }

        JObj RawMaterial(long header)
        {
            var m = Read(header, MaterialSize);
            var o = new JObj();
            o.Add("name", N(m.Hash(0)));
            o.Add("techset", TechsetName(m));
            var list = new List<object>();
            foreach (var t in ReadMaterialTextures(m))
            {
                var e = new JObj();
                e.Add("semantic", t.Semantic);
                e.Add("semanticHash", t.SemanticHash.ToString("x8"));
                e.Add("image", t.Image == 0 ? null : t.ImageName);
                if (t.Image != 0)
                {
                    e.Add("width", t.Width);
                    e.Add("height", t.Height);
                    e.Add("depth", t.Depth);
                    e.Add("mips", t.Mips);
                }
                e.Add("scale", new List<object> { t.Scale0, t.Scale1 });
                e.Add("flags", "0x" + t.Flags.ToString("x"));
                list.Add(e);
            }
            o.Add("textures", list);

            // The material's constant buffer (+0x120 size, +0x128 data): its settings (tints, scales, falloff...) as float4
            // rows. Retail BO4 keeps no names for them - the layout is set by the technique set - so they're listed by offset.
            int size = m.Int(0x120);
            long data = m.Ptr(0x128);
            if (size > 0 && size <= MaxConstantBuffer && data != 0)
            {
                var cb = Read(data, size);
                var rows = new JObj();
                for (int r = 0; r + 16 <= size; r += 16)
                {
                    if (cb.Int(r) == 0 && cb.Int(r + 4) == 0 && cb.Int(r + 8) == 0 && cb.Int(r + 12) == 0) continue;
                    rows.Add("0x" + r.ToString("x3"), new List<object> { cb.Float(r), cb.Float(r + 4), cb.Float(r + 8), cb.Float(r + 12) });
                }
                o.Add("constantBufferSize", size);
                o.Add("constants", rows);

                // Where the technique set's shader reads each setting (ShaderAnalyzer), with the value found there
                var layout = new JObj();
                foreach (var kv in ShaderLayout(header, size))
                    layout.Add(kv.Key, "0x" + kv.Value.ToString("x3") + (kv.Value + 4 <= size ? " = " + F(cb.Float(kv.Value)) : ""));
                if (layout.Count > 0) o.Add("shaderLayout", layout);
            }
            return o;
        }

        const int MaxConstantBuffer = 0x4000;

        string DescribeMaterial(Block m)
        {
            int count = m.Byte(0x130);
            string techset = TechsetBase(TechsetName(m));
            return count + (count == 1 ? " texture" : " textures") + (techset.Length > 0 ? ", " + techset : "");
        }

        // ------------------------------------------------------------------ Fonts (raw file output)
        // Retail TTFDef (0x60, measured in Cordycep): +0x00 name XHash, +0x10 source file name XHash (e.g. "NotoSans-Bold.ttf"),
        // +0x20 fileLen, +0x28 file*. (The debug ELF's TTFDef has an inline 16384-entry kerning cache; retail doesn't.)
        const int TtfSize = 0x60;
        const int MaxFontSize = 64 * 1024 * 1024;

        Func<long, int, byte[]> FontReader(long file, long length)
        {
            return (offset, count) =>
            {
                if (offset < 0 || offset + count > length) throw new InvalidOperationException("Font read out of range.");
                return mem.Read(file + offset, count);
            };
        }

        // Reads the font's own names and uses them to resolve the source file name, and the asset name if it's still hashed
        void DescribeTtf(Bo4Asset a, Block h)
        {
            int length = h.Int(0x20);
            long file = h.Ptr(0x28);
            if (file == 0 || length <= 0 || length > MaxFontSize) { a.Info = "no font data"; return; }

            var font = FontInfo.Read(FontReader(file, length), length);
            a.FontExtension = font.Extension;
            a.FontName = font.DisplayName;

            long sourceHash = h.Hash(0x10);
            foreach (var candidate in font.NameCandidates(true)) if (dict.TryMatch(sourceHash, candidate)) break;
            foreach (var candidate in font.NameCandidates(false))
            {
                if (dict.TryMatch(a.NameHash, candidate.ToLowerInvariant())) break;
                if (dict.TryMatch(a.NameHash, candidate)) break;
            }

            string source;
            if (dict.TryGet(sourceHash, out source)) a.SourceFile = SourceFileCase(source, font);

            a.Info = string.Format("{0}, {1:N0} KB{2}", font.Format, (length + 1023) / 1024, a.FontName.Length > 0 ? ", " + a.FontName : "");
        }

        // The dictionary stores names lower-cased; give the source file its original case when it matches the font's PostScript name
        static string SourceFileCase(string source, FontInfo font)
        {
            foreach (var candidate in font.NameCandidates(true))
                if (string.Equals(candidate, source, StringComparison.OrdinalIgnoreCase)) return candidate;
            return source;
        }

        /// <summary>The raw bytes of a binary asset (fonts).</summary>
        public byte[] ExportBinary(Bo4Asset asset)
        {
            var h = Read(asset.Header, TtfSize);
            int length = h.Int(0x20);
            long file = h.Ptr(0x28);
            if (file == 0 || length <= 0 || length > MaxFontSize) throw new InvalidOperationException("The font has no data.");

            var bytes = new byte[length];
            const int chunk = 1024 * 1024;
            for (int done = 0; done < length; done += chunk)
            {
                int n = Math.Min(chunk, length - done);
                Buffer.BlockCopy(mem.Read(file + done, n), 0, bytes, done, n);
            }
            return bytes;
        }

        // Text shown in the preview pane for a font (the export itself is the raw file)
        string DescribeFontText(Bo4Asset asset)
        {
            var h = Read(asset.Header, TtfSize);
            var sb = new StringBuilder();
            sb.AppendLine("Font asset: " + N(h.Hash(0)));
            sb.AppendLine("Source file: " + N(h.Hash(0x10)));
            sb.AppendLine("Exports as: share/raw/fonts/" + asset.FileName);
            sb.AppendLine("Size: " + h.Int(0x20).ToString("N0") + " bytes");
            sb.AppendLine("Details: " + asset.Info);
            return sb.ToString();
        }

        public Bo4Asset Describe(Bo4AssetType type, long header)
        {
            var h = Read(header, HeaderSize(type));
            var a = new Bo4Asset { Type = type, Header = header, NameHash = h.Hash(0) };
            switch (type)
            {
                case Bo4AssetType.AnimSelectorTableSet: a.Info = h.Int(0x18) + " tables"; break;
                case Bo4AssetType.AnimMappingTable: a.Info = h.Int(0x18) + " aliases"; break;
                case Bo4AssetType.AnimStateMachine: a.Info = string.Format("{0} states, {1} substates, {2} transitions", h.Int(0x18), h.Int(0x28), h.Int(0x38)); break;
                case Bo4AssetType.BehaviorTree: a.Info = h.Int(0x18) + " nodes"; break;
                case Bo4AssetType.BehaviorStateMachine: a.Info = h.Int(0x18) + " states"; break;
                case Bo4AssetType.ScriptBundle:
                    a.BundleType = N(h.Hash(0x10));
                    a.Info = a.BundleType + ", " + h.Int(0x20) + " values" + ( h.Int(0x30) > 0 ? ", " + h.Int(0x30) + " arrays" : "" );
                    break;
                case Bo4AssetType.FootstepTable:
                {
                    int n = 0; for (int m = 0; m < 8; m++) if (h.Ptr(XHashSize + m * 8) != 0) n++;
                    a.Info = n + " move types"; break;
                }
                case Bo4AssetType.SurfaceSoundDef:
                {
                    int n = 0; for (int i = 0; i < SurfaceCount; i++) if (h.Hash(XHashSize + i * XHashSize) != 0) n++;
                    a.Info = n + " surfaces"; break;
                }
                case Bo4AssetType.SurfaceFxTable:
                {
                    var fx = new HashSet<long>(); for (int i = 0; i < SurfaceCount; i++) { long p = h.Ptr(XHashSize + i * 8); if (p != 0) fx.Add(p); }
                    a.Info = fx.Count + " effects"; break;
                }
                case Bo4AssetType.PhysPreset:
                    a.Info = "mass " + F(h.Float(0x14) * PhysPresetMassScale) + ", bounce " + F(h.Float(0x18)) + ", friction " + F(h.Float(0x1C));
                    break;
                case Bo4AssetType.Material:
                    try { a.Info = DescribeMaterial(h); } catch (Exception ex) { a.Info = "unreadable: " + ex.Message; }
                    break;
                case Bo4AssetType.Fx: a.Info = FxDescribe(h); break;
                case Bo4AssetType.Lighting:
                    try { a.Info = DescribeLighting(h); } catch (Exception ex) { a.Info = "unreadable sun settings: " + ex.Message; }
                    break;
                case Bo4AssetType.Fog:
                    try { a.Info = DescribeFog(h); } catch (Exception ex) { a.Info = "unreadable fog: " + ex.Message; }
                    break;
                case Bo4AssetType.Image:
                    a.NameHash = h.Hash(0x20); // an image's name hash is at +0x20
                    a.Info = DescribeImage(h);
                    break;
                case Bo4AssetType.Destructible:
                    try { a.Info = DescribeDestructible(h); } catch (Exception ex) { a.Info = "unreadable destructible: " + ex.Message; }
                    break;
                case Bo4AssetType.Beam:
                    try { a.Info = DescribeBeam(h); } catch (Exception ex) { a.Info = "unreadable beam: " + ex.Message; }
                    break;
                case Bo4AssetType.LensFlare:
                    try { DescribeKlf(a, h); } catch (Exception ex) { a.Info = "unreadable lens flare: " + ex.Message; }
                    break;
                case Bo4AssetType.Weapon:
                    try { a.Info = DescribeWeapon(header); } catch (Exception ex) { a.Info = "unreadable weapon: " + ex.Message; }
                    break;
                case Bo4AssetType.WeaponCamo:
                    try { a.Info = DescribeCamoTable(header); } catch (Exception ex) { a.Info = "unreadable camo table: " + ex.Message; }
                    break;
                case Bo4AssetType.Attachment:
                    try { a.Info = DescribeAttachment(header); } catch (Exception ex) { a.Info = "unreadable attachment: " + ex.Message; }
                    break;
                case Bo4AssetType.AttachmentUnique:
                    try { a.Info = DescribeAttachmentUnique(header); } catch (Exception ex) { a.Info = "unreadable attachment unique: " + ex.Message; }
                    break;
                case Bo4AssetType.SharedWeaponSounds: case Bo4AssetType.TagFx: case Bo4AssetType.ImpactFxTable: case Bo4AssetType.ImpactSoundsTable: case Bo4AssetType.EntitySoundImpacts:
                case Bo4AssetType.Tracer: case Bo4AssetType.Rumble: case Bo4AssetType.XCam: case Bo4AssetType.FlameTable: case Bo4AssetType.Laser:
                case Bo4AssetType.EntityFxImpacts: case Bo4AssetType.BulletPenetration: case Bo4AssetType.LocDmgTable: case Bo4AssetType.AimTable: case Bo4AssetType.Shellshock: case Bo4AssetType.ZBarrier: case Bo4AssetType.PlayerSoundsTable: case Bo4AssetType.PlayerFxTable: case Bo4AssetType.XModelAlias: case Bo4AssetType.Character: case Bo4AssetType.AiType: case Bo4AssetType.Vehicle: case Bo4AssetType.VehicleFxDef: case Bo4AssetType.VehicleSoundDef:
                    if (type == Bo4AssetType.FlameTable) a.NameHash = h.Hash(0x1b0); // the debug FlameTable unchanged: name after its 108 floats
                    try { a.Info = DescribeWeaponSupport(type, header); } catch (Exception ex) { a.Info = "unreadable: " + ex.Message; }
                    break;
                case Bo4AssetType.Ttf:
                    try { DescribeTtf(a, h); } catch (Exception ex) { a.Info = "unreadable font: " + ex.Message; }
                    break;
                case Bo4AssetType.RawFile: case Bo4AssetType.StringTable: case Bo4AssetType.StructuredTable: case Bo4AssetType.Ddl: case Bo4AssetType.PlayerAnimation: case Bo4AssetType.AnimTree:
                    try { DescribeGameData(a, h); } catch (Exception ex) { a.Info = "unreadable: " + ex.Message; }
                    break;
                case Bo4AssetType.Collmap:
                    try { a.Info = DescribeCollmap(header); } catch (Exception ex) { a.Info = "unreadable collision: " + ex.Message; }
                    break;
                case Bo4AssetType.XModel:
                    try { a.Info = DescribeXModel(header); } catch (Exception ex) { a.Info = "unreadable model: " + ex.Message; }
                    break;
                case Bo4AssetType.XAnim:
                    a.NameHash = h.Hash(0x70); // an anim's name hash is at +0x70
                    a.Info = DescribeXAnim(h);
                    break;
                case Bo4AssetType.Sound:
                {
                    // A sound bank's name is a plain string (zm_escape.all) - put it in the dictionary so the list shows it
                    string name = CString(h.Ptr(0x00));
                    if (name.Length > 0) { dict.Add(name); a.NameHash = HashDictionary.Hash(name); }
                    a.Info = h.Int(0x30) + " aliases, zone " + CString(h.Ptr(0x18)) + ", language " + CString(h.Ptr(0x28));
                    break;
                }
            }
            return a;
        }

        public string Export(Bo4Asset asset)
        {
            switch (asset.Type)
            {
                case Bo4AssetType.AnimSelectorTableSet: return ExportAst(asset.Header);
                case Bo4AssetType.AnimMappingTable: return ExportAm(asset.Header);
                case Bo4AssetType.AnimStateMachine: return ExportAsm(asset.Header);
                case Bo4AssetType.BehaviorStateMachine: return ExportBsm(asset.Header);
                case Bo4AssetType.ScriptBundle: return ExportScriptBundle(asset.Header);
                case Bo4AssetType.FootstepTable: return ExportFootstepTable(asset.Header);
                case Bo4AssetType.SurfaceSoundDef: return ExportSurfaceSoundDef(asset.Header);
                case Bo4AssetType.SurfaceFxTable: return ExportSurfaceFxTable(asset.Header);
                case Bo4AssetType.PhysPreset: return ExportPhysPreset(asset.Header);
                case Bo4AssetType.Ttf: return DescribeFontText(asset); // preview text - the file itself comes from ExportBinary
                case Bo4AssetType.RawFile: case Bo4AssetType.StringTable: case Bo4AssetType.StructuredTable: case Bo4AssetType.Ddl: case Bo4AssetType.PlayerAnimation: case Bo4AssetType.AnimTree: return GameDataPreview(asset); // the file itself comes from GameDataBytes
                case Bo4AssetType.Sound: return ExportSoundBank(asset.Header);
                case Bo4AssetType.Material: return StripImageEntries(ExportMaterial(asset.Header)); // textures: the Images list
                case Bo4AssetType.Fx: return ExportEfx(asset.Header).Text;
                case Bo4AssetType.Lighting: return ExportLighting(asset.Header, asset.Name);
                case Bo4AssetType.Fog: return ExportFog(asset.Header, asset.Name);
                case Bo4AssetType.Image: return ImageEntryGdt(asset, null); // the entry the export writes (material slot, else 2D) - the PNG comes from ImageAssetJob
                case Bo4AssetType.Destructible: return ExportDestructible(asset.Header);
                case Bo4AssetType.Beam: return ExportBeam(asset.Header);
                case Bo4AssetType.LensFlare: return ExportKlf(asset.Header);
                case Bo4AssetType.Weapon: return ExportWeapon(asset.Header);
                case Bo4AssetType.WeaponCamo: return ExportCamoTable(asset.Header);
                case Bo4AssetType.Attachment: return ExportAttachment(asset.Header);
                case Bo4AssetType.AttachmentUnique: return ExportAttachmentUnique(asset.Header);
                case Bo4AssetType.SharedWeaponSounds: case Bo4AssetType.TagFx: case Bo4AssetType.ImpactFxTable: case Bo4AssetType.ImpactSoundsTable: case Bo4AssetType.EntitySoundImpacts:
                case Bo4AssetType.Tracer: case Bo4AssetType.Rumble: case Bo4AssetType.XCam: case Bo4AssetType.FlameTable: case Bo4AssetType.Laser:
                case Bo4AssetType.EntityFxImpacts: case Bo4AssetType.BulletPenetration: case Bo4AssetType.LocDmgTable: case Bo4AssetType.AimTable: case Bo4AssetType.Shellshock: case Bo4AssetType.ZBarrier: case Bo4AssetType.PlayerSoundsTable: case Bo4AssetType.PlayerFxTable: case Bo4AssetType.XModelAlias: case Bo4AssetType.Character: case Bo4AssetType.AiType: case Bo4AssetType.Vehicle: case Bo4AssetType.VehicleFxDef: case Bo4AssetType.VehicleSoundDef:
                    asset.Bo3EntryName = SupportEntryName(asset.Type, asset.Header);
                    return ExportWeaponSupport(asset.Type, asset.Header);
                case Bo4AssetType.Localize: return ExportLocalizeFile(asset.Header);
                case Bo4AssetType.Accuracy: return ExportAccuracyGraph(asset.Header);
                case Bo4AssetType.Collmap: return ExportCollmap(asset.Header, asset.Name);
                case Bo4AssetType.XModel: return ExportXModelPreview(asset.Header, asset.Name); // the files come from ReadModel + XModelBin / XModelCast / XModelSEModel
                default: return ExportBt(asset.Header);
            }
        }

        // ------------------------------------------------------------------ Raw BO4 data (the "raw" export folder)
        // The values as BO4 stores them, with none of the BO3 changes (mass scaling, BO3 fx paths, dropped fields, BO3 alias
        // columns / units). Types that export unchanged already (AI files, plain script bundles) just repeat that export.

        /// <summary>Text of the raw export (JSON for types the normal export changes for BO3). Fonts use ExportBinary.</summary>
        public string ExportRaw(Bo4Asset asset)
        {
            switch (asset.Type)
            {
                case Bo4AssetType.PhysPreset: return RawPhysPreset(asset.Header).ToString();
                case Bo4AssetType.FootstepTable: return RawFootstepTable(asset.Header).ToString();
                case Bo4AssetType.SurfaceSoundDef: return RawSurfaceSoundDef(asset.Header).ToString();
                case Bo4AssetType.SurfaceFxTable: return RawSurfaceFxTable(asset.Header).ToString();
                case Bo4AssetType.Sound: return RawSoundBank(asset.Header).ToString();
                case Bo4AssetType.ScriptBundle: return RawScriptBundle(asset.Header).ToString();
                case Bo4AssetType.Material: return RawMaterial(asset.Header).ToString();
                case Bo4AssetType.Fx: return RawFx(asset.Header).ToString();
                case Bo4AssetType.Lighting: return RawLighting(asset.Header).ToString();
                case Bo4AssetType.Fog: return RawFog(asset.Header).ToString();
                case Bo4AssetType.Beam: return RawBeam(asset.Header).ToString();
                case Bo4AssetType.LensFlare: return RawKlf(asset.Header).ToString();
                case Bo4AssetType.Weapon: return RawWeapon(asset.Header).ToString();
                case Bo4AssetType.WeaponCamo: return RawCamoTable(asset.Header).ToString();
                case Bo4AssetType.Attachment: return RawAttachment(asset.Header).ToString();
                case Bo4AssetType.AttachmentUnique: return RawAttachmentUnique(asset.Header).ToString();
                case Bo4AssetType.SharedWeaponSounds: case Bo4AssetType.TagFx: case Bo4AssetType.ImpactFxTable: case Bo4AssetType.ImpactSoundsTable: case Bo4AssetType.EntitySoundImpacts:
                case Bo4AssetType.Tracer: case Bo4AssetType.Rumble: case Bo4AssetType.XCam: case Bo4AssetType.FlameTable: case Bo4AssetType.Laser:
                case Bo4AssetType.EntityFxImpacts: case Bo4AssetType.BulletPenetration: case Bo4AssetType.LocDmgTable: case Bo4AssetType.AimTable: case Bo4AssetType.Shellshock: case Bo4AssetType.ZBarrier: case Bo4AssetType.PlayerSoundsTable: case Bo4AssetType.PlayerFxTable: case Bo4AssetType.XModelAlias: case Bo4AssetType.Character: case Bo4AssetType.AiType: case Bo4AssetType.Vehicle: case Bo4AssetType.VehicleFxDef: case Bo4AssetType.VehicleSoundDef:
                    return RawWords(asset.Header, HeaderSize(asset.Type), asset.Type == Bo4AssetType.FlameTable ? 0x1b0 : 0).ToString();
                case Bo4AssetType.XModel: return RawWords(asset.Header, XModelSize, 0).ToString();
                default: return Export(asset);
            }
        }

        static JObj Vec3(Block b, int o)
        {
            var v = new JObj(); v.Add("x", b.Float(o)); v.Add("y", b.Float(o + 4)); v.Add("z", b.Float(o + 8)); return v;
        }

        JObj RawPhysPreset(long header)
        {
            var p = Read(header, PhysPresetSize);
            var o = new JObj();
            o.Add("name", N(p.Hash(0)));
            o.Add("flags", "0x" + ((uint)p.Int(0x10)).ToString("x"));
            o.Add("mass", p.Float(0x14)); // as stored (BO3's GDT value is this x 1000)
            o.Add("bounce", p.Float(0x18));
            o.Add("friction", p.Float(0x1C));
            o.Add("damping_linear", p.Float(0x20));
            o.Add("damping_angular", p.Float(0x24));
            o.Add("bulletForceScale", p.Float(0x28));
            o.Add("explosiveForceScale", p.Float(0x2C));
            o.Add("canFloat", p.Int(0x30));
            o.Add("gravityScale", p.Float(0x34));
            o.Add("centerOfMassOffset", Vec3(p, 0x38));
            o.Add("buoyancyBoxMin", Vec3(p, 0x44));
            o.Add("buoyancyBoxMax", Vec3(p, 0x50));
            o.Add("trailFX", PointedName(p.Ptr(0x60)));
            o.Add("impactsFxTable", PointedName(p.Ptr(0x68)));
            o.Add("impactsSoundsTable", PointedName(p.Ptr(0x70)));
            return o;
        }

        JObj RawSurfaceSoundDef(long header)
        {
            var s = Read(header, SurfaceSoundDefSize);
            var o = new JObj();
            o.Add("name", N(s.Hash(0)));
            var surfaces = new JObj();
            for (int i = 0; i < SurfaceCount; i++)
            {
                long alias = s.Hash(XHashSize + i * XHashSize);
                surfaces.Add(SurfaceSoundKeys[i], alias == 0 ? "" : N(alias));
            }
            o.Add("surfaces", surfaces);
            return o;
        }

        JObj RawFootstepTable(long header)
        {
            var t = Read(header, FootstepTableSize);
            var o = new JObj();
            o.Add("name", N(t.Hash(0)));
            var moves = new JObj();
            var defs = new List<long>();
            for (int m = 0; m < 8; m++) // all 8 BO4 move types, ladder_foot included
            {
                long def = t.Ptr(XHashSize + m * 8);
                moves.Add(FootstepMoveNames[m], def == 0 ? "" : N(Read(def, XHashSize).Hash(0)));
                if (def != 0 && !defs.Contains(def)) defs.Add(def);
            }
            o.Add("moveTypes", moves);
            var list = new List<object>();
            foreach (long def in defs) list.Add(RawSurfaceSoundDef(def));
            o.Add("surfaceSoundDefs", list);
            return o;
        }

        JObj RawSurfaceFxTable(long header)
        {
            var t = Read(header, SurfaceFxTableSize);
            var o = new JObj();
            o.Add("name", N(t.Hash(0)));
            var surfaces = new JObj();
            for (int i = 0; i < SurfaceCount; i++)
                surfaces.Add(SurfaceSoundKeys[i], PointedName(t.Ptr(XHashSize + i * 8))); // BO4 fx names, not BO3 paths
            o.Add("surfaces", surfaces);
            return o;
        }

        JObj RawScriptBundle(long header)
        {
            var h = Read(header, 0x40);
            var root = new JObj();
            root.Add("name", N(h.Hash(0)));
            AddIf(root, "bundleType", h.Hash(0x10));
            foreach (var kv in ReadSbArray(header + 0x20, 0)) root.Add(kv.Key, kv.Value);
            return root;
        }

        JObj RawSoundBank(long header)
        {
            var h = Read(header, SndBankSize);
            var bank = new JObj();
            bank.Add("name", CString(h.Ptr(0x00)));
            bank.Add("zone", CString(h.Ptr(0x18)));
            bank.Add("gameLanguage", CString(h.Ptr(0x20)));
            bank.Add("soundLanguage", CString(h.Ptr(0x28)));

            int count = h.Int(0x30);
            var lists = ReadArray(h.Ptr(0x38), count, SndAliasListSize);
            var aliasList = new List<object>();
            for (int i = 0; i < count; i++)
            {
                int lo = i * SndAliasListSize;
                int variants = lists.Int(lo + 0x18);
                var aliases = ReadArray(lists.Ptr(lo + 0x10), variants, SndAliasSize);
                var variantList = new List<object>();
                for (int v = 0; v < variants; v++)
                {
                    int o = v * SndAliasSize;
                    long flags0 = aliases.Ptr(o + 0xA8);
                    var a = new JObj();
                    a.Add("file", NameIfSet(aliases.Hash(o + 0x48))); // the BO4 file name, e.g. zmb\ai\brutus\death.ln100.pc.snd
                    a.Add("subtitle", NameIfSet(aliases.Hash(o + 0x10)));
                    a.Add("secondary", NameIfSet(aliases.Hash(o + 0x20)));
                    a.Add("stopAlias", NameIfSet(aliases.Hash(o + 0x30)));
                    a.Add("flags0", "0x" + flags0.ToString("x"));
                    a.Add("flags1", "0x" + aliases.Ptr(o + 0xB0).ToString("x"));
                    a.Add("looping", (flags0 & 1) != 0);
                    a.Add("is3d", (flags0 & 2) != 0);
                    a.Add("storage", (int)((flags0 >> 13) & 3)); // 1 loaded, 2 streamed, 3 primed
                    for (int c = 0; c < 4; c++)
                    {
                        a.Add("contextType" + (c == 0 ? "" : c.ToString()), NameIfSet(aliases.Hash(o + 0xC8 + c * 0x20)));
                        a.Add("contextValue" + (c == 0 ? "" : c.ToString()), NameIfSet(aliases.Hash(o + 0xD8 + c * 0x20)));
                    }
                    a.Add("startDelay", U16(aliases, o + 0x192));
                    a.Add("reverbSend", aliases.Float(o + 0x178)); // linear gain (BO3's CSV uses its 0-100 scale)
                    a.Add("centerSend", aliases.Float(o + 0x17C));
                    a.Add("volMin", aliases.Float(o + 0x180));
                    a.Add("volMax", aliases.Float(o + 0x184));
                    a.Add("envelopPercent", aliases.Float(o + 0x188));
                    a.Add("pitchMin", U16(aliases, o + 0x194)); // ratio x 32768 (BO3's CSV uses cents)
                    a.Add("pitchMax", U16(aliases, o + 0x196));
                    a.Add("distMin", U16(aliases, o + 0x198)); // plain units
                    a.Add("distMaxDry", U16(aliases, o + 0x19A));
                    a.Add("distMaxWet", U16(aliases, o + 0x19C));
                    a.Add("envelopMin", U16(aliases, o + 0x19E));
                    a.Add("envelopMax", U16(aliases, o + 0x1A0));
                    a.Add("distanceLpfMin", U16(aliases, o + 0x1A2));
                    a.Add("distanceLpfMax", U16(aliases, o + 0x1A4));
                    variantList.Add(a);
                }
                var alias = new JObj();
                alias.Add("name", N(lists.Hash(lo + 0x00)));
                alias.Add("variants", variantList);
                aliasList.Add(alias);
            }
            bank.Add("aliases", aliasList);
            return bank;
        }

        string NameIfSet(long hash) { return hash == 0 ? "" : N(hash); }

        // ------------------------------------------------------------------ Sound banks (BO3 alias CSV output)
        // Retail layouts from ATian's ACTS (bo4_unlinker_sound.cpp), with the alias's 16-bit block re-measured in Cordycep:
        // SndBank (0x130): +0x00 name char*, +0x08 nameHash XHash, +0x18 zone char*, +0x20 gameLanguage char*,
        //                  +0x28 soundLanguage char*, +0x30 aliasCount, +0x38 SndAliasList*
        // SndAliasList (0x28): +0x00 name XHash, +0x10 SndAlias* (the variants), +0x18 count
        // SndAlias (0x1C0): +0x00 name, +0x10 subtitle, +0x20 secondary, +0x30 stopAlias (XHashes), +0x48 assetId (XHash of the
        //   BO4 file name, e.g. zmb\ai\brutus\brutus_helmet.ln100.pc.snd), +0x58 sustain file, +0x68 release file (looping fire:
        //   *_start / *_loop.ll100 / *_stop), +0x78/+0x88/+0x98 the zones holding those files, +0xA8 flags0, +0xB0 flags1,
        //   +0xB8 duck (XHash, e.g. wpn_cmn_shot_plr - not mapped yet),
        //   +0xC8/+0xD8 contextType/contextValue, then 1-3 every +0x20 (XHashes; debug ELF order, verified water over/under),
        //   +0x178 reverbSend, +0x17C centerSend, +0x180 volMin, +0x184 volMax, +0x188 envelopPercent (linear gain floats),
        //   +0x192 startDelay (ms), +0x194 pitchMin, +0x196 pitchMax (ratio x 32768, as BO3), +0x198 distMin, +0x19A distMaxDry, +0x19C distMaxWet,
        //   +0x19E envelopMin, +0x1A0 envelopMax, +0x1A2 distanceLpfMin, +0x1A4 distanceLpfMax (u16, plain units - BO3 halves them)
        // flags0: bit 0 looping, bit 1 3d, bits 13-14 storage (1 loaded, 2 streamed, 3 primed - one bit higher than BO3's);
        //   checked against the storage/looping in ~14,000 file names. The mix columns (limits, priorities, pan, volume / duck
        //   group, fades, flags) come from the alias's tail too (SndTailColumns, 2026-11-22); only Bus and the curves, and any
        //   name BO3's globals lack, still get the per-category defaults below.
        const int SndBankSize = 0x130, SndAliasListSize = 0x28, SndAliasSize = 0x1C0;

        // Defaults for the columns BO4's data can't fill. The BO3 linker rejects an empty VolumeGroup / DuckGroup, and a 3D
        // alias limited by priority whose PriorityMin equals PriorityMax, so every row gets these by kind of sound. Values are
        // from alias rows that link (the Brutus port's zm_ai_brutus.csv: footsteps, exerts, melee), plus BO3's stock group
        // names for music / UI / ambience / weapons / explosions.
        static Dictionary<string, string> SndPairs(string s)
        {
            var d = new Dictionary<string, string>();
            foreach (var kv in s.Split('|')) { int eq = kv.IndexOf('='); d[kv.Substring(0, eq)] = kv.Substring(eq + 1); }
            return d;
        }

        static readonly Dictionary<string, string> SndCommonDefaults = SndPairs(
            "DryMinCurve=allon|DryMaxCurve=default|WetMinCurve=allon|WetMaxCurve=default|AmplitudePriority=no|Pan=default|" +
            "Probability=1|StartDelay=0|IsBig=no|DistanceLpf=yes|FluxTime=0|Doppler=no|Timescale=yes|IsMusic=no|IsCinematic=no|" +
            "FadeIn=0|FadeOut=0|Pauseable=yes|StopOnEntDeath=no|VoiceLimit=no|IgnoreMaxDist=no|NeverPlayTwice=no|ContinuousPan=yes|" +
            "RestartContextLoops=no|SilentInCPZ=no|ContextFailsafe=no|GPAD=no|GPADOnly=no|MuteVoice=no|MuteMusic=no");

        static readonly Dictionary<string, Dictionary<string, string>> SndCategoryDefaults = new Dictionary<string, Dictionary<string, string>>
        {
            { "foley", SndPairs("Bus=BUS_FX|VolumeGroup=grp_foley|DuckGroup=snp_foley|LimitCount=3|LimitType=priority|EntityLimitCount=2|EntityLimitType=oldest|PriorityMin=10|PriorityMax=50|PriorityThresholdMin=0.15|PriorityThresholdMax=1|OcclusionLevel=0.25") },
            { "voice", SndPairs("Bus=BUS_VOICE|VolumeGroup=grp_voice|DuckGroup=snp_voice|Duck=zmb_dialog|LimitCount=1|LimitType=reject|EntityLimitCount=8|EntityLimitType=oldest|PriorityMin=80|PriorityMax=90|PriorityThresholdMin=0|PriorityThresholdMax=1|OcclusionLevel=0.35|StopOnEntDeath=yes|ContinuousPan=no|SilentInCPZ=yes") },
            { "music", SndPairs("Bus=BUS_MUSIC|VolumeGroup=grp_music|DuckGroup=snp_music|LimitCount=1|LimitType=reject|EntityLimitCount=1|EntityLimitType=reject|PriorityMin=90|PriorityMax=100|PriorityThresholdMin=0|PriorityThresholdMax=1|OcclusionLevel=0|DistanceLpf=no|Timescale=no|IsMusic=yes") },
            { "ui", SndPairs("Bus=BUS_UI|VolumeGroup=grp_menu|DuckGroup=snp_menu|LimitCount=4|LimitType=oldest|EntityLimitCount=4|EntityLimitType=oldest|PriorityMin=90|PriorityMax=100|PriorityThresholdMin=0|PriorityThresholdMax=1|OcclusionLevel=0|DistanceLpf=no|Timescale=no") },
            { "ambience", SndPairs("Bus=BUS_FX|VolumeGroup=grp_ambience|DuckGroup=snp_ambience|LimitCount=4|LimitType=priority|EntityLimitCount=8|EntityLimitType=oldest|PriorityMin=20|PriorityMax=60|PriorityThresholdMin=0.25|PriorityThresholdMax=1|OcclusionLevel=0.25") },
            { "weapon", SndPairs("Bus=BUS_FX|VolumeGroup=grp_weapon_3p|DuckGroup=snp_wpn_3p|LimitCount=8|LimitType=priority|EntityLimitCount=4|EntityLimitType=oldest|PriorityMin=50|PriorityMax=90|PriorityThresholdMin=0.25|PriorityThresholdMax=1|OcclusionLevel=0.3") },
            { "explosion", SndPairs("Bus=BUS_FX|VolumeGroup=grp_explosion|DuckGroup=snp_explosion|LimitCount=3|LimitType=priority|EntityLimitCount=8|EntityLimitType=oldest|PriorityMin=60|PriorityMax=95|PriorityThresholdMin=0.25|PriorityThresholdMax=1|OcclusionLevel=0.2|IsBig=yes") },
            { "fx", SndPairs("Bus=BUS_FX|VolumeGroup=grp_hdrfx|DuckGroup=snp_hdrfx|LimitCount=4|LimitType=priority|EntityLimitCount=8|EntityLimitType=oldest|PriorityMin=40|PriorityMax=90|PriorityThresholdMin=0.25|PriorityThresholdMax=1|OcclusionLevel=0.3") },
        };

        // Kind of sound from the alias name, or the BO3 file path it plays
        static string SndCategory(string name, string fileSpec)
        {
            string n = (name ?? "").ToLowerInvariant(), f = (fileSpec ?? "").ToLowerInvariant().Replace('/', '\\');
            if (n.StartsWith("vox_") || n.StartsWith("zmb_vocals_") || f.StartsWith("vox\\") || f.Contains("\\vox\\")) return "voice";
            if (n.StartsWith("mus_") || f.StartsWith("mus\\")) return "music";
            if (n.StartsWith("uin_") || n.StartsWith("ui_") || f.StartsWith("uin\\") || f.StartsWith("ui\\")) return "ui";
            if (n.StartsWith("zmb_step_") || n.StartsWith("fly_") || n.StartsWith("step_") || n.Contains("_step_") || n.Contains("footstep") || f.StartsWith("fly\\")) return "foley";
            if (n.StartsWith("amb_") || f.StartsWith("amb\\")) return "ambience";
            if (n.StartsWith("wpn_") || f.StartsWith("wpn\\")) return "weapon";
            if (n.StartsWith("exp_") || f.StartsWith("exp\\")) return "explosion";
            return "fx";
        }

        // Fills the columns the BO4 data left empty
        static void SndApplyDefaults(Dictionary<string, string> row)
        {
            string name, file, v;
            row.TryGetValue("Name", out name); row.TryGetValue("FileSpec", out file);
            foreach (var defaults in new[] { SndCategoryDefaults[SndCategory(name, file)], SndCommonDefaults })
                foreach (var kv in defaults)
                    if (!row.TryGetValue(kv.Key, out v) || string.IsNullOrEmpty(v)) row[kv.Key] = kv.Value;
        }

        // BO3 alias CSV columns, in the order the mod tools (and HydraX) write them
        static readonly string[] AliasCsvColumns = {
            "Name", "Behavior", "Storage", "FileSpec", "FileSpecSustain", "FileSpecRelease", "Template", "Loadspec", "Secondary",
            "SustainAlias", "ReleaseAlias", "Bus", "VolumeGroup", "DuckGroup", "Duck", "ReverbSend", "CenterSend", "VolMin",
            "VolMax", "DistMin", "DistMaxDry", "DistMaxWet", "DryMinCurve", "DryMaxCurve", "WetMinCurve", "WetMaxCurve",
            "LimitCount", "LimitType", "EntityLimitCount", "EntityLimitType", "PitchMin", "PitchMax", "PriorityMin",
            "PriorityMax", "PriorityThresholdMin", "PriorityThresholdMax", "AmplitudePriority", "PanType", "Pan", "Futz",
            "Looping", "RandomizeType", "Probability", "StartDelay", "EnvelopMin", "EnvelopMax", "EnvelopPercent",
            "OcclusionLevel", "IsBig", "DistanceLpf", "FluxType", "FluxTime", "Subtitle", "Doppler", "ContextType",
            "ContextValue", "ContextType1", "ContextValue1", "ContextType2", "ContextValue2", "ContextType3", "ContextValue3",
            "Timescale", "IsMusic", "IsCinematic", "FadeIn", "FadeOut", "Pauseable", "StopOnEntDeath", "Compression",
            "StopOnPlay", "DopplerScale", "FutzPatch", "VoiceLimit", "IgnoreMaxDist", "NeverPlayTwice", "ContinuousPan",
            "FileSource", "FileSourceSustain", "FileSourceRelease", "FileTarget", "FileTargetSustain", "FileTargetRelease",
            "Platform", "Language", "OutputDevices", "PlatformMask", "WiiUMono", "StopAlias", "DistanceLpfMin",
            "DistanceLpfMax", "FacialAnimationName", "RestartContextLoops", "SilentInCPZ", "ContextFailsafe", "GPAD", "GPADOnly",
            "MuteVoice", "MuteMusic", "RowSourceFileName", "RowSourceShortName", "RowSourceLineNumber" };
        static readonly string[] SndStorageTypes = { "", "loaded", "streamed", "primed" };

        // The sound contexts BO3's mod tools define (share\raw\sound\contexts\*.ctx: CtxType -> CtxValues)
        static readonly Dictionary<string, string[]> Bo3SoundContexts = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "aquifer_cockpit", new[] { "active" } },
            { "battle", new[] { "silent", "slomo" } },
            { "boot", new[] { "wet" } },
            { "foley", new[] { "normal", "igc" } },
            { "healthstate", new[] { "human", "cyber", "infected" } },
            { "igc", new[] { "on" } },
            { "laststand", new[] { "active" } },
            { "mature", new[] { "explicit", "safe" } },
            { "movement", new[] { "normal", "loud", "quiet" } },
            { "perspective", new[] { "player", "npc" } },
            { "plr_body", new[] { "reaper", "prophet", "nomad", "outrider", "seraph", "ruin", "assassin", "pyro", "grenadier" } },
            { "plr_gender", new[] { "male", "female" } },
            { "plr_impact", new[] { "veh", "pwr_armor" } },
            { "plr_stance", new[] { "stand", "crouch", "prone" } },
            { "plr_vehicle", new[] { "driver" } },
            { "ringoff_plr", new[] { "indoor", "outdoor", "underwater" } },
            { "train", new[] { "country", "city", "tunnel" } },
            { "vehicle", new[] { "interior", "exterior" } },
            { "water", new[] { "under", "over" } },
        };

        // A null-terminated string in Cordycep's memory ("" for none)
        string CString(long ptr)
        {
            if (ptr == 0) return "";
            byte[] b;
            try { b = mem.Read(ptr, 256); } catch (InvalidOperationException) { return ""; }
            int end = Array.IndexOf(b, (byte)0);
            return Encoding.ASCII.GetString(b, 0, end < 0 ? b.Length : end);
        }

        // BO3's 0-100 scale for volumes / sends (HydraX Calculate100Value): 20*log10(gain) + 100
        static string Snd100(float gain) { return gain > 0 ? F((float)Math.Round(Math.Log10(gain) / 0.05 + 100.0, 2)) : "0"; }

        // Pitch in cents from BO4's ratio x 32768 (HydraX CalculatePitch)
        static string SndPitch(int raw) { return raw > 0 ? ((int)Math.Ceiling(Math.Log(raw / 32768.0, 2) * 1200)).ToString(CultureInfo.InvariantCulture) : "0"; }

        // BO4 file name (zmb\ai\brutus\brutus_helmet.ln100.pc.snd) -> BO3 FileSpec (zmb\ai\brutus\brutus_helmet.wav)
        string SndFileSpec(long assetId)
        {
            if (assetId == 0) return "";
            string file = N(assetId);
            if (file.StartsWith("hash_")) return file + ".wav";
            int dot = file.IndexOf('.');
            // a path BO3's own audio also uses gets _t8 (Bo3SoundFileSpec) - alias rows and the WAVs both come through here
            return Bo3SoundFileSpec((dot > 0 ? file.Substring(0, dot) : file) + ".wav");
        }

        static string CsvField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.IndexOfAny(new[] { ',', '"', '\n' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>The alias CSV rows (one per variant) of a sound bank, keyed by column name.</summary>
        public List<Dictionary<string, string>> ReadSoundAliases(long header)
        {
            var rows = new List<Dictionary<string, string>>();
            var h = Read(header, SndBankSize);
            int count = h.Int(0x30);
            var lists = ReadArray(h.Ptr(0x38), count, SndAliasListSize);
            for (int i = 0; i < count; i++)
            {
                int lo = i * SndAliasListSize;
                string name = N(lists.Hash(lo + 0x00));
                int variants = lists.Int(lo + 0x18);
                var aliases = ReadArray(lists.Ptr(lo + 0x10), variants, SndAliasSize);
                for (int v = 0; v < variants; v++)
                {
                    int o = v * SndAliasSize;
                    long flags0 = aliases.Ptr(o + 0xA8);
                    long secondary = aliases.Hash(o + 0x20), stopAlias = aliases.Hash(o + 0x30);
                    var row = new Dictionary<string, string>();
                    row["Name"] = name;
                    row["Storage"] = SndStorageTypes[(flags0 >> 13) & 3];
                    row["FileSpec"] = SndFileSpec(aliases.Hash(o + 0x48));
                    // +0x58 sustain / +0x68 release files: BO4's looping fire (start -> wpn_*_loop.ll100 while held -> stop).
                    // BO3 has the same thing in FileSpecSustain / FileSpecRelease (Looping stays nonlooping, as in BO3's rows)
                    row["FileSpecSustain"] = SndFileSpec(aliases.Hash(o + 0x58));
                    row["FileSpecRelease"] = SndFileSpec(aliases.Hash(o + 0x68));
                    row["Secondary"] = secondary == 0 ? "" : N(secondary);
                    row["ReverbSend"] = Snd100(aliases.Float(o + 0x178));
                    row["CenterSend"] = Snd100(aliases.Float(o + 0x17C));
                    row["VolMin"] = Snd100(aliases.Float(o + 0x180));
                    row["VolMax"] = Snd100(aliases.Float(o + 0x184));
                    row["EnvelopPercent"] = Snd100(aliases.Float(o + 0x188));
                    row["PitchMin"] = SndPitch(U16(aliases, o + 0x194));
                    row["PitchMax"] = SndPitch(U16(aliases, o + 0x196));
                    row["DistMin"] = U16(aliases, o + 0x198).ToString(CultureInfo.InvariantCulture);
                    row["DistMaxDry"] = U16(aliases, o + 0x19A).ToString(CultureInfo.InvariantCulture);
                    row["DistMaxWet"] = U16(aliases, o + 0x19C).ToString(CultureInfo.InvariantCulture);
                    row["EnvelopMin"] = U16(aliases, o + 0x19E).ToString(CultureInfo.InvariantCulture);
                    row["EnvelopMax"] = U16(aliases, o + 0x1A0).ToString(CultureInfo.InvariantCulture);
                    // BO3's sound tool only accepts 100..10000 here ("Invalid Range for DistanceLpfMin 100 <= 15000 <= 10000");
                    // BO4's distant-fire (_dist) aliases use 15000 / 25000 - the nearest BO3 can hold is its 10000 limit
                    row["DistanceLpfMin"] = Math.Max(100, Math.Min(10000, (int)U16(aliases, o + 0x1A2))).ToString(CultureInfo.InvariantCulture);
                    row["DistanceLpfMax"] = Math.Max(100, Math.Min(10000, (int)U16(aliases, o + 0x1A4))).ToString(CultureInfo.InvariantCulture);
                    row["StartDelay"] = U16(aliases, o + 0x192).ToString(CultureInfo.InvariantCulture); // ms (gun act layers: 50)
                    // contexts: the variants of one alias are picked by context (water over/under, ringoff_plr int/ext...),
                    // not at random - without these BO3 plays the underwater layers on half the shots
                    for (int c = 0, slot = 0; c < 4; c++)
                    {
                        long type = aliases.Hash(o + 0xC8 + c * 0x20), value = aliases.Hash(o + 0xD8 + c * 0x20);
                        if (type == 0 || value == 0) continue;
                        string t = N(type), val = N(value);
                        string[] allowed;
                        // BO3's sound linker rejects a context its share\raw\sound\contexts doesn't define (BO4's water_global)
                        if (!Bo3SoundContexts.TryGetValue(t, out allowed) || Array.IndexOf(allowed, val) < 0) continue;
                        string suffix = slot == 0 ? "" : slot.ToString(CultureInfo.InvariantCulture);
                        row["ContextType" + suffix] = t;
                        row["ContextValue" + suffix] = val;
                        slot++;
                    }
                    row["PanType"] = (flags0 & 2) != 0 ? "3d" : "2d";
                    row["Looping"] = (flags0 & 1) != 0 ? "looping" : "nonlooping";
                    SndTailColumns(row, aliases, o, flags0);
                    row["StopAlias"] = stopAlias == 0 ? "" : N(stopAlias);
                    row["__FileHash"] = aliases.Hash(o + 0x48).ToString(CultureInfo.InvariantCulture); // the .sab key (gun sound WAVs) - not a CSV column
                    row["__FileHashSustain"] = aliases.Hash(o + 0x58).ToString(CultureInfo.InvariantCulture);
                    row["__FileHashRelease"] = aliases.Hash(o + 0x68).ToString(CultureInfo.InvariantCulture);
                    SndApplyDefaults(row);
                    rows.Add(row);
                }
            }
            return rows;
        }

        static int U16(Block b, int o) { return (int)(ushort)b.Int(o); }

        // ---- the alias's mix columns, from BO4's own data (2026-11-22). Retail tail = the debug ELF SndAlias order (+0xE4 from
        // fadeIn on), checked against the BO3 stock rows of the 8,706 alias names both games have: fadeIn / fadeOut / fluxTime /
        // probability 99+%, volume group 93%, entity limit 90%, limit types 91 / 94%, pan 79% (the rest = BO4 retunes, e.g. the
        // AR Accurate's fire layers read limit 8 / entity 1 / priority 90 / fade out 120 = BO3's own ICR rows exactly).
        //   +0x190 fluxTime, +0x1AA fadeIn, +0x1AC fadeOut (ms), +0x1B0 / 1B1 priority threshold min / max, +0x1B2 probability,
        //   +0x1B3 occlusion (each / 255), +0x1B4 / 1B5 priority min / max, +0x1B7 pan (global pan table index), +0x1B8 limit count,
        //   +0x1B9 entity limit count, +0x1BA duck group, +0x1BC volume group (global table indices)
        //   flags0 bits 20-21 / 22-23 limit / entity limit type (0 none, 1 oldest, 2 reject, 3 priority), bit 2 SilentInCPZ,
        //   6 Doppler, 7 Pauseable, 9 StopOnEntDeath, 10 Timescale, 27 GPAD, 60 IsBig (each >= 99.7% vs BO3)
        // BO4's global tables: pans = BO3's 36 + music_front, volume groups = BO3's 30 in the same order, duck groups duk_<x> =
        // BO3's snp_<x>. A name BO3's globals don't define (its linker would reject it) keeps the category default.
        static readonly string[] SndLimitTypes = { null, "oldest", "reject", "priority" };
        static readonly HashSet<string> Bo3Pans = new HashSet<string>(("default music wpn_all wpn_fnt wpn_rear wpn_left wpn_right music_all fly_foot_all front back " +
            "front_mostly back_mostly all center center_mostly front_and_center lfe quad front_mostly_some_center front_halfback halffront_back test brass_right " +
            "brass_left veh_back tst_left tst_center tst_right tst_surround_left tst_surround_right tst_lfe tst_back_left tst_back_right pip movie_vo").Split(' '));
        static readonly HashSet<string> Bo3VolumeGroups = new HashSet<string>(("grp_air grp_alerts grp_ambience grp_announcer grp_bink grp_destructible grp_explosion " +
            "grp_foley grp_hdrfx grp_igc grp_impacts grp_lfe grp_master grp_menu grp_mp_game grp_music grp_physics grp_player_foley grp_player_impacts grp_reference " +
            "grp_scripted_moment grp_set_piece grp_vehicle grp_voice grp_weapon grp_weapon_3p grp_weapon_decay_3p grp_whizby grp_wpn_lfe").Split(' '));
        static readonly HashSet<string> Bo3DuckGroups = new HashSet<string>(("snp_alerts_gameplay snp_ambience snp_claw snp_destructible snp_dying snp_dying_ice snp_evt_2d " +
            "snp_explosion snp_foley snp_grenade snp_hdrfx snp_igc snp_impacts snp_menu snp_movie snp_music snp_never_duck snp_player_dead snp_player_impacts " +
            "snp_scripted_moment snp_set_piece snp_special snp_vehicle snp_vehicle_interior snp_voice snp_voice_announcer snp_weapon_decay_1p snp_whizby snp_wpn_1p " +
            "snp_wpn_1p_act snp_wpn_1p_ads snp_wpn_1p_shot snp_wpn_3p snp_wpn_3p_decay snp_wpn_turret snp_x2 snp_x3 snp_distant_explosions").Split(' '));

        readonly Dictionary<int, List<string>> sndGlobalTables = new Dictionary<int, List<string>>();

        /// <summary>For tools that skip the asset list: the sound globals asset (pool 32) the alias pan / group names come from.</summary>
        public void SetSoundGlobalsHeader(long header) { lock (sndGlobalTables) { soundGlobalsHeader = header; sndGlobalTables.Clear(); } }

        /// <summary>Entry <paramref name="index"/> of one of the sound globals' named tables (SgPans...), or null.</summary>
        string SndGlobalName(int table, int index)
        {
            List<string> names;
            lock (sndGlobalTables)
            {
                if (!sndGlobalTables.TryGetValue(table, out names))
                {
                    names = new List<string>();
                    long g = soundGlobalsHeader; // set when the asset list loads (InnerFileAssets)
                    if (g != 0)
                        try
                        {
                            byte[] gb = mem.Read(g, SndGlobalsSize);
                            int n = BitConverter.ToInt32(gb, 0x10 + table * 0x10);
                            byte[] arr = SndArray(BitConverter.ToInt64(gb, 0x18 + table * 0x10), n, SndGlobalSizes[table]);
                            for (int i = 0; i < n; i++) names.Add(SndName(arr, i * SndGlobalSizes[table]));
                        }
                        catch (Exception) { }
                    sndGlobalTables[table] = names;
                }
            }
            return index >= 0 && index < names.Count ? names[index] : null;
        }

        static string SndByte01(int b) { return F((float)Math.Round(b / 255.0, 2)); }

        void SndTailColumns(Dictionary<string, string> row, Block a, int o, long flags0)
        {
            Func<int, int> u8 = x => (int)(byte)a.Int(x);
            row["FluxTime"] = U16(a, o + 0x190).ToString(CultureInfo.InvariantCulture);
            row["FadeIn"] = ((short)a.Int(o + 0x1AA)).ToString(CultureInfo.InvariantCulture);
            row["FadeOut"] = ((short)a.Int(o + 0x1AC)).ToString(CultureInfo.InvariantCulture);
            row["PriorityThresholdMin"] = SndByte01(u8(o + 0x1B0));
            row["PriorityThresholdMax"] = SndByte01(u8(o + 0x1B1));
            row["Probability"] = SndByte01(u8(o + 0x1B2));
            row["OcclusionLevel"] = SndByte01(u8(o + 0x1B3));
            int pMin = u8(o + 0x1B4), pMax = u8(o + 0x1B5);
            string limitType = SndLimitTypes[(int)((flags0 >> 20) & 3)], entityLimitType = SndLimitTypes[(int)((flags0 >> 22) & 3)];
            // BO3's linker refuses a 3D alias limited by priority whose min and max priority are equal (none of its 178,000 stock
            // rows has one): the smallest change that links is a one-step range
            if ((flags0 & 2) != 0 && limitType == "priority" && pMin == pMax) { if (pMin > 0) pMin--; else pMax++; }
            row["PriorityMin"] = pMin.ToString(CultureInfo.InvariantCulture);
            row["PriorityMax"] = pMax.ToString(CultureInfo.InvariantCulture);
            if (u8(o + 0x1B8) > 0) row["LimitCount"] = u8(o + 0x1B8).ToString(CultureInfo.InvariantCulture);
            if (u8(o + 0x1B9) > 0) row["EntityLimitCount"] = u8(o + 0x1B9).ToString(CultureInfo.InvariantCulture);
            if (limitType != null) row["LimitType"] = limitType;
            if (entityLimitType != null) row["EntityLimitType"] = entityLimitType;
            string pan = SndGlobalName(SgPans, u8(o + 0x1B7));
            if (pan != null && Bo3Pans.Contains(pan)) row["Pan"] = pan;
            string group = SndGlobalName(SgGroups, u8(o + 0x1BC));
            if (group != null && Bo3VolumeGroups.Contains(group)) row["VolumeGroup"] = group;
            string duck = SndGlobalName(SgDuckGroups, u8(o + 0x1BA));
            if (duck != null && duck.StartsWith("duk_") && Bo3DuckGroups.Contains("snp_" + duck.Substring(4))) row["DuckGroup"] = "snp_" + duck.Substring(4);
            Func<int, string> yn = bit => ((flags0 >> bit) & 1) != 0 ? "yes" : "no";
            row["SilentInCPZ"] = yn(2);
            row["Doppler"] = yn(6);
            row["Pauseable"] = yn(7);
            row["StopOnEntDeath"] = yn(9);
            row["Timescale"] = yn(10);
            row["GPAD"] = yn(27);
            row["IsBig"] = yn(60);
        }

        /// <summary>A header line plus one line per row, in BO3's alias CSV column order.</summary>
        public static string AliasCsv(IEnumerable<Dictionary<string, string>> rows)
        {
            var sb = new StringBuilder(string.Join(",", AliasCsvColumns) + ",\n");
            foreach (var row in rows)
            {
                foreach (var col in AliasCsvColumns)
                {
                    string v;
                    sb.Append(CsvField(row.TryGetValue(col, out v) ? v : "")).Append(',');
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        string ExportSoundBank(long header)
        {
            // names BO3 also uses go out as <name>_t8 (Bo4GunSounds.cs), as everywhere else the exporter writes them
            return AliasCsv(ReadSoundAliases(header).ConvertAll(Bo3AliasRow));
        }

        /// <summary>The audio files a sound bank's aliases play: (file hash - the key of its entry in BO4's .sab banks, FileSpec
        /// the alias CSV names, relative to sound_assets). One per file.</summary>
        public List<KeyValuePair<long, string>> SoundFileJobs(long header)
        {
            var jobs = new Dictionary<long, string>();
            var h = Read(header, SndBankSize);
            int count = h.Int(0x30);
            var lists = ReadArray(h.Ptr(0x38), count, SndAliasListSize);
            for (int i = 0; i < count; i++)
            {
                int lo = i * SndAliasListSize, variants = lists.Int(lo + 0x18);
                var aliases = ReadArray(lists.Ptr(lo + 0x10), variants, SndAliasSize);
                for (int v = 0; v < variants; v++)
                {
                    foreach (int at in new[] { 0x48, 0x58, 0x68 }) // start / sustain / release files
                    {
                        long file = aliases.Hash(v * SndAliasSize + at);
                        if (file != 0 && !jobs.ContainsKey(file)) jobs[file] = SndFileSpec(file);
                    }
                }
            }
            return new List<KeyValuePair<long, string>>(jobs);
        }

        // ------------------------------------------------------------------ AI_AST

        enum AstType { Enum = 0, Float = 1, Int = 2, MinFloat = 3, MaxFloat = 4, Range = 5, String = 6, ParametricGrid = 7 }

        string ExportAst(long header)
        {
            var set = Read(header, 0x20);
            int numTables = set.Int(0x18);
            var tables = ReadArray(set.Ptr(0x10), numTables, AstTableSize);
            var sb = new StringBuilder();

            // Table names are "<substate>@<state>" (idle@brutus, stun_in@brutus, ...) - the ASM substate names are in the
            // dictionary, so try every known word with "@" + each part of the table set's name (zm_brutus -> @brutus, @zm_brutus)
            var tableHashes = new List<long>();
            for (int t = 0; t < numTables; t++) tableHashes.Add(tables.Hash(t * AstTableSize));
            dict.ResolveWithSuffixes(tableHashes, StateSuffixes(N(set.Hash(0))));

            for (int t = 0; t < numTables; t++)
            {
                int to = t * AstTableSize;
                int numColumns = tables.Int(to + 0x18), numRows = tables.Int(to + 0x28);
                var columns = ReadArray(tables.Ptr(to + 0x10), numColumns, AstColumnSize);
                var rows = ReadArray(tables.Ptr(to + 0x20), numRows, AstRowSize);

                var colTypes = new AstType[numColumns];
                var colOutput = new bool[numColumns];

                sb.Append(N(tables.Hash(to))).Append('\n');
                for (int c = 0; c < numColumns; c++)
                {
                    int co = c * AstColumnSize;
                    colOutput[c] = columns.Bool(co + 0x21);
                    colTypes[c] = (AstType)columns.Int(co + 0x24);
                    sb.Append(N(columns.Hash(co))).Append(',');
                }
                sb.Append('\n');

                for (int r = 0; r < numRows; r++)
                {
                    int numEntries = rows.Int(r * AstRowSize + 8);
                    var entries = ReadArray(rows.Ptr(r * AstRowSize), numEntries, AstEntrySize);
                    for (int e = 0; e < numEntries; e++)
                    {
                        int eo = e * AstEntrySize;
                        var type = e < numColumns ? colTypes[e] : AstType.String;
                        sb.Append(AstValue(entries, eo, type, e < numColumns && colOutput[e])).Append(',');
                    }
                    sb.Append('\n');
                }
                sb.Append(",\n");
            }
            return sb.ToString();
        }

        // "@brutus", "@zm_brutus", ... from an asset name like "zm_brutus" (hashed names give nothing to go on)
        static string[] StateSuffixes(string assetName)
        {
            var suffixes = new List<string>();
            if (string.IsNullOrEmpty(assetName) || assetName.StartsWith("hash_")) return suffixes.ToArray();
            var tokens = assetName.Split('_');
            for (int start = 0; start < tokens.Length; start++)
            {
                string tail = string.Join("_", tokens, start, tokens.Length - start);
                if (tail.Length > 0 && !suffixes.Contains("@" + tail)) suffixes.Add("@" + tail);
            }
            return suffixes.ToArray();
        }

        /// <summary>
        /// Resolves the AM alias names up front (see GuessAlias), so an AST exported on its own - or before its AM -
        /// still gets them. Call once after the asset list is loaded.
        /// </summary>
        public void PrimeAnimAliases(IEnumerable<Bo4Asset> assets)
        {
            foreach (var asset in assets)
            {
                if (asset.Type != Bo4AssetType.AnimMappingTable) continue;
                try
                {
                    var am = Read(asset.Header, 0x20);
                    int count = am.Int(0x18);
                    var entries = ReadArray(am.Ptr(0x10), count, AmEntrySize);
                    for (int i = 0; i < count; i++)
                    {
                        int o = i * AmEntrySize;
                        string alias;
                        if (dict.TryGet(entries.Hash(o), out alias)) continue;
                        int numAnims = entries.Int(o + 0x18);
                        var anims = ReadArray(entries.Ptr(o + 0x10), numAnims, XHashSize);
                        var animNames = new List<string>();
                        for (int a = 0; a < numAnims; a++) animNames.Add(N(anims.Hash(a * XHashSize)));
                        GuessAlias(entries.Hash(o), animNames);
                    }
                }
                catch (Exception) { } // one unreadable AM shouldn't stop the others
            }
        }

        string AstValue(Block entries, int eo, AstType type, bool output)
        {
            switch (type)
            {
                case AstType.Float:
                case AstType.MinFloat:
                case AstType.MaxFloat:
                case AstType.Range:
                    return entries.Float(eo + 0x10).ToString("0.######", CultureInfo.InvariantCulture);
                case AstType.Int:
                    return entries.Int(eo + 0x10).ToString(CultureInfo.InvariantCulture);
                default:
                    long h = entries.Hash(eo);
                    if (h == 0) return output ? "" : "*";
                    return N(h);
            }
        }

        // ------------------------------------------------------------------ AI_AM

        string ExportAm(long header)
        {
            var am = Read(header, 0x20);
            int count = am.Int(0x18);
            var entries = ReadArray(am.Ptr(0x10), count, AmEntrySize);
            var sb = new StringBuilder("#\n");
            for (int i = 0; i < count; i++)
            {
                int o = i * AmEntrySize;
                int numAnims = entries.Int(o + 0x18);
                var anims = ReadArray(entries.Ptr(o + 0x10), numAnims, XHashSize);
                var animNames = new List<string>();
                for (int a = 0; a < numAnims; a++) animNames.Add(N(anims.Hash(a * XHashSize)));

                long aliasHash = entries.Hash(o);
                string alias;
                if (!dict.TryGet(aliasHash, out alias)) GuessAlias(aliasHash, animNames);

                sb.Append(N(aliasHash));
                foreach (var name in animNames) sb.Append(',').Append(name);
                sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Alias names aren't assets, so no name list has them. BO4 builds them from the xanim name,
        /// e.g. ai_t8_zm_mob_brutus_run_exit_1 -> anim_brutus_run_exit_1, ai_t8_zm_mob_brutus_idle_a -> anim_brutus_idle.
        /// Try "anim_" + every tail of each anim name (with and without a trailing _a/_01 variant suffix).
        /// A match is added to the dictionary, so AST rows using the alias resolve too.
        /// </summary>
        void GuessAlias(long aliasHash, List<string> animNames)
        {
            foreach (var anim in animNames)
            {
                if (anim.StartsWith("hash_")) continue;
                var tokens = anim.Split('_');
                for (int start = 0; start < tokens.Length; start++)
                {
                    string tail = string.Join("_", tokens, start, tokens.Length - start);
                    string trimmed = System.Text.RegularExpressions.Regex.Replace(tail, "_([a-d]|0?[0-9])$", "");
                    foreach (var candidate in new[] { "anim_" + tail, "anim_" + trimmed, tail, trimmed })
                    {
                        if ((HashDictionary.Hash(candidate) & 0x7FFFFFFFFFFFFFFFL) == (aliasHash & 0x7FFFFFFFFFFFFFFFL))
                        {
                            dict.Add(candidate);
                            return;
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ AI_ASM

        // AnimSubState.subStateFlags bits (from the BG_ASM_* accessors in the debug ELF).
        static readonly KeyValuePair<int, string>[] SubStateFlags =
        {
            new KeyValuePair<int, string>(0x001, "terminal"),
            new KeyValuePair<int, string>(0x002, "loopsync"),
            new KeyValuePair<int, string>(0x004, "multipledelta"),
            new KeyValuePair<int, string>(0x008, "parametric2d"),
            new KeyValuePair<int, string>(0x010, "coderate"),
            new KeyValuePair<int, string>(0x020, "allow_transdec_aim"),
            new KeyValuePair<int, string>(0x040, "force_fire"),
            new KeyValuePair<int, string>(0x080, "cleanloop"),
            new KeyValuePair<int, string>(0x100, "animdrivenlocomotion"),
        };

        void AddIf(JObj o, string key, long hash)
        {
            if ((hash & 0x7FFFFFFFFFFFFFFFL) != 0) o.Add(key, N(hash));
        }

        string ExportAsm(long header)
        {
            var asm = Read(header, 0x40);
            int numStates = asm.Int(0x18), numSubStates = asm.Int(0x28), numTransitions = asm.Int(0x38);
            var states = ReadArray(asm.Ptr(0x10), numStates, AsmStateSize);
            var subs = ReadArray(asm.Ptr(0x20), numSubStates, AsmSubStateSize);
            var trans = ReadArray(asm.Ptr(0x30), numTransitions, AsmTransitionSize);

            var statesObj = new JObj();
            for (int s = 0; s < numStates; s++)
            {
                int so = s * AsmStateSize;
                int count = states.Int(so + 0x20);
                var indices = ReadArray(states.Ptr(so + 0x18), count, 4);

                var subsObj = new JObj();
                for (int i = 0; i < count; i++)
                {
                    int idx = indices.Int(i * 4);
                    if (idx < 0 || idx >= numSubStates) continue;
                    int o = idx * AsmSubStateSize;

                    // +0x00 name, +0x10 fullname, +0x20 validationFlags, +0x24 subStateFlags, +0x28 ownerStateIndex
                    // +0x30 deltaSelector, +0x40 aimSelector, +0x50 shootSelector, +0x60 transitionSelector
                    // +0x70/+0x80 unknown hashes, +0x90 deltaSelectorEvaluator, +0xA0 transitionSelectorEvaluator
                    // +0xB0 unknown, +0xC0 substateTransitionIndices, +0xC8 numSubStateTransitions
                    // The substate's AST table is "<substate>@<state>" - resolve one from the other when only one is known
                    long subHash = subs.Hash(o), selHash = subs.Hash(o + 0x30);
                    string stateName = N(states.Hash(so)), subName;
                    if (dict.TryGet(subHash, out subName)) dict.TryMatch(selHash, subName + "@" + stateName);
                    string selName;
                    if (!dict.TryGet(subHash, out subName) && dict.TryGet(selHash, out selName) && selName.EndsWith("@" + stateName))
                        dict.TryMatch(subHash, selName.Substring(0, selName.Length - stateName.Length - 1));

                    var sub = new JObj();
                    AddIf(sub, "animation_selector", subs.Hash(o + 0x30));
                    AddIf(sub, "aim_selector", subs.Hash(o + 0x40));
                    AddIf(sub, "shoot_selector", subs.Hash(o + 0x50));
                    AddIf(sub, "transition_decorator", subs.Hash(o + 0x60));
                    AddIf(sub, "delta_layer_function", subs.Hash(o + 0x90));
                    AddIf(sub, "transdec_layer_function", subs.Hash(o + 0xA0));

                    int flags = subs.Int(o + 0x24);
                    foreach (var f in SubStateFlags)
                        if ((flags & f.Key) != 0) { sub.Add(f.Value, true); flags &= ~f.Key; }
                    for (int bit = 0; bit < 32; bit++)
                        if ((flags & (1 << bit)) != 0) sub.Add(string.Format("unknown_flag_0x{0:x}", 1 << bit), true);

                    int numT = subs.Int(o + 0xC8);
                    if (numT > 0)
                    {
                        var tIdx = ReadArray(subs.Ptr(o + 0xC0), numT, 4);
                        var tObj = new JObj();
                        for (int t = 0; t < numT; t++)
                        {
                            int ti = tIdx.Int(t * 4);
                            if (ti < 0 || ti >= numTransitions) continue;
                            int to = ti * AsmTransitionSize;

                            // +0x00 name, +0x10 fullname, +0x20 validationFlags, +0x24 targetStateIndex
                            // +0x28 targetSubStateIndex, +0x30 targetStateName, +0x40 targetSubStateName
                            // +0x50 deltaSelector, +0x60 aimSelector, +0x70 shootSelector, +0x90 deltaSelectorEvaluator
                            string target = N(trans.Hash(to + 0x30));
                            if (trans.Int(to + 0x28) >= 0 && trans.Hash(to + 0x40) != 0)
                                target = N(trans.Hash(to + 0x40)) + "@" + target;

                            var tr = new JObj();
                            AddIf(tr, "animation_selector", trans.Hash(to + 0x50));
                            AddIf(tr, "aim_selector", trans.Hash(to + 0x60));
                            AddIf(tr, "shoot_selector", trans.Hash(to + 0x70));
                            AddIf(tr, "delta_layer_function", trans.Hash(to + 0x90));
                            tObj.Add(target, tr);
                        }
                        sub.Add("transitions", tObj);
                    }

                    subsObj.Add(N(subs.Hash(o)), sub);
                }

                var stateObj = new JObj();
                stateObj.Add("substates", subsObj);
                statesObj.Add(N(states.Hash(so)), stateObj);
            }

            var root = new JObj();
            root.Add("states", statesObj);
            return root.ToString();
        }

        // ------------------------------------------------------------------ AI_BT

        static readonly string[] BtTypes =
        {
            "action",                   // BT_NODE_ACTION
            "condition_blackboard",     // BT_NODE_BB_CONDITION
            "condition_script",         // BT_NODE_SCRIPT_CONDITION
            "condition_script_negate",  // BT_NODE_SCRIPT_CONDITION_NEGATION
            "condition_service_script", // BT_NODE_SCRIPT_SERVICE
            "decorator_random",         // BT_NODE_RANDOM_DECORATOR
            "decorator_script",         // BT_NODE_SCRIPT_DECORATOR
            "decorator_timer",          // BT_NODE_TIMER_DECORATOR
            "parallel",                 // BT_NODE_PARALLEL
            "sequence",                 // BT_NODE_SEQUENCE
            "selector",                 // BT_NODE_SELECTOR
            "probability_selector",     // BT_NODE_PROBABILITY_SELECTOR
            "behavior_state_machine",   // BT_NODE_BEHAVIORSTATEMACHINE
        };

        string ExportBt(long header)
        {
            var bt = Read(header, 0x30);
            int numNodes = bt.Int(0x18);
            var nodes = ReadArray(bt.Ptr(0x10), numNodes, BtNodeSize);
            if (numNodes == 0) return "{\n}\n";

            int root = 0;
            for (int i = 0; i < numNodes; i++) if (nodes.Int(i * BtNodeSize + 0x18) < 0) { root = i; break; }

            var visited = new HashSet<int>();
            return BtNode(nodes, numNodes, root, visited).ToString();
        }

        JObj BtNode(Block nodes, int numNodes, int index, HashSet<int> visited)
        {
            // +0x00 name, +0x10 type, +0x14 index, +0x18 parentNodeIndex, +0x20 childNodeIndexes, +0x28 numChildren
            // +0x30 behaviorStateMachine*, +0x38 asmName, +0x48 actionName, +0x58 actionNotify (script string id)
            // +0x60 unknown hash, +0x70 scriptFunction|startFunction, +0x80 interruptName|updateFunction
            // +0x90 terminateFunction, +0xA0 percentChance|coolDownTimeMin|loopingAction|forceEvaluate
            // +0xA4 coolDownTimeMax, +0xA8 coolDownDistNear, +0xAC coolDownDistFar
            int o = index * BtNodeSize;
            int type = nodes.Int(o + 0x10);
            var n = new JObj();
            n.Add("id", N(nodes.Hash(o)));
            n.Add("type", type >= 0 && type < BtTypes.Length ? BtTypes[type] : "unknown_" + type);

            if (!visited.Add(index)) return n;

            switch (type)
            {
                case 0: // action
                    AddIf(n, "ActionName", nodes.Hash(o + 0x48));
                    AddIf(n, "ASMStateName", nodes.Hash(o + 0x38));
                    AddIf(n, "actionNotify", nodes.Hash(o + 0x60));
                    AddIf(n, "StartFunction", nodes.Hash(o + 0x70));
                    AddIf(n, "UpdateFunction", nodes.Hash(o + 0x80));
                    AddIf(n, "TerminateFunction", nodes.Hash(o + 0x90));
                    n.Add("loopingAction", nodes.Bool(o + 0xA0) ? 1 : 0);
                    n.Add("actionTimeMax", nodes.Int(o + 0xA4));
                    break;
                case 1: // blackboard condition
                case 2: // script condition
                case 3: // negated script condition
                case 4: // service
                case 6: // script decorator
                    AddIf(n, "scriptFunction", nodes.Hash(o + 0x70));
                    AddIf(n, "interruptName", nodes.Hash(o + 0x80));
                    if (nodes.Int(o + 0xA0) != 0 || nodes.Int(o + 0xA4) != 0)
                    {
                        n.Add("cooldownMin", nodes.Int(o + 0xA0));
                        n.Add("cooldownMax", nodes.Int(o + 0xA4));
                    }
                    break;
                case 5: // random decorator
                    n.Add("percentChance", nodes.Float(o + 0xA0));
                    break;
                case 7: // timer decorator
                    AddIf(n, "scriptFunction", nodes.Hash(o + 0x70));
                    n.Add("cooldownMin", nodes.Int(o + 0xA0));
                    n.Add("cooldownMax", nodes.Int(o + 0xA4));
                    break;
            }

            int numChildren = nodes.Int(o + 0x28);
            if (numChildren > 0 && numChildren <= numNodes)
            {
                var childIdx = ReadArray(nodes.Ptr(o + 0x20), numChildren, 4);
                var children = new List<object>();
                for (int c = 0; c < numChildren; c++)
                {
                    int ci = childIdx.Int(c * 4);
                    if (ci >= 0 && ci < numNodes) children.Add(BtNode(nodes, numNodes, ci, visited));
                }
                n.Add("children", children);
            }
            return n;
        }

        // ------------------------------------------------------------------ AI_BSM

        // BehaviorState.stateFlags bits (retail), matched against a ripped BO3 soldier_locomotion.ai_bsm.
        static readonly KeyValuePair<int, string>[] BsmStateFlags =
        {
            new KeyValuePair<int, string>(0x04, "evaluateStateForASM"),
            new KeyValuePair<int, string>(0x08, "terminalState"),
            new KeyValuePair<int, string>(0x10, "entryState"),
        };

        // BehaviorConnection.connectionFlags bits (retail). 0x1 is inferred from BO4 fall-back links.
        static readonly KeyValuePair<int, string>[] BsmConnectionFlags =
        {
            new KeyValuePair<int, string>(0x01, "evaluateOnStateFailure"),
            new KeyValuePair<int, string>(0x08, "evaluateDuringTransition"),
        };

        // actionNotify is a script string id, not a hash; only ids confirmed against BO3 data are resolved.
        static readonly Dictionary<long, string> KnownScriptStrings = new Dictionary<long, string>
        {
            { 0x5B377, "pain" },
        };

        static void AddFlags(JObj o, int flags, KeyValuePair<int, string>[] names)
        {
            foreach (var f in names)
                if ((flags & f.Key) != 0) { o.Add(f.Value, true); flags &= ~f.Key; }
            for (int bit = 0; bit < 32; bit++)
                if ((flags & (1 << bit)) != 0) o.Add(string.Format("unknown_flag_0x{0:x}", 1 << bit), true);
        }

        string ExportBsm(long header)
        {
            var bsm = Read(header, 0x20);
            int numStates = bsm.Int(0x18);
            var states = ReadArray(bsm.Ptr(0x10), numStates, BsmStateSize);

            var list = new List<object>();
            for (int s = 0; s < numStates; s++)
            {
                // +0x00 name, +0x10 asmName, +0x20 entryPointCondition, +0x30 startFunction|plannerFunction
                // +0x40 updateFunction, +0x50 terminateFunction, +0x60 actionNotify (script string id)
                // +0x68 behaviorConnections, +0x70 numBehaviorConnections, +0x74 stateFlags
                int o = s * BsmStateSize;
                var st = new JObj();
                st.Add("name", N(states.Hash(o)));
                AddIf(st, "asmStateName", states.Hash(o + 0x10));
                AddIf(st, "entryPointCondition", states.Hash(o + 0x20));
                AddIf(st, "startFunction", states.Hash(o + 0x30));
                AddIf(st, "updateFunction", states.Hash(o + 0x40));
                AddIf(st, "terminateFunction", states.Hash(o + 0x50));

                string notify;
                if (KnownScriptStrings.TryGetValue(states.Ptr(o + 0x60), out notify)) st.Add("actionNotify", notify);

                AddFlags(st, states.Int(o + 0x74), BsmStateFlags);

                int numConnections = states.Int(o + 0x70);
                if (numConnections > 0)
                {
                    var conns = ReadArray(states.Ptr(o + 0x68), numConnections, BsmConnectionSize);
                    var connList = new List<object>();
                    for (int c = 0; c < numConnections; c++)
                    {
                        // +0x00 toStateIndex, +0x08 conditionFunction, +0x18 connectionFlags, +0x1C minRunningStateTime
                        int co = c * BsmConnectionSize;
                        int to = conns.Int(co);
                        var conn = new JObj();
                        conn.Add("toState", to >= 0 && to < numStates ? N(states.Hash(to * BsmStateSize)) : "invalid_" + to);
                        AddIf(conn, "conditionFunction", conns.Hash(co + 0x08));
                        AddFlags(conn, conns.Int(co + 0x18), BsmConnectionFlags);
                        int minTime = conns.Int(co + 0x1C);
                        if (minTime != 0) conn.Add("minRunningStateTime", minTime);
                        connList.Add(conn);
                    }
                    st.Add("connections", connList);
                }

                list.Add(st);
            }

            var root = new JObj();
            root.Add("states", list);
            return root.ToString();
        }

        // ------------------------------------------------------------------ Script bundles (settings)

        // ScriptBundle (0x40): name XHash, bundleType XHash, then an SB_ObjectsArray at +0x20
        // SB_ObjectsArray (0x20): objectCount u64, objects ptr, subCount u64, subs ptr
        // SB_Object (0x30, same as ACTS): +0x00 key name (XHash - resolvable, e.g. surfacefxtable_footstep), +0x10 value hash,
        //                                 +0x20 key (32-bit script hash, shown as var_xxxx in decompiled scripts),
        //                                 +0x24 script string ref, +0x28 type, +0x2C value (int|float)
        // SB_Sub (0x18): key (script string ref), count u64, items ptr (each item is an SB_ObjectsArray)
        const int SbArraySize = 0x20, SbObjectSize = 0x30, SbSubSize = 0x18;

        string ExportScriptBundle(long header)
        {
            var h = Read(header, 0x40);
            if (N(h.Hash(0x10)) == "aifxtable") return ExportAiFxTable(header);
            if (N(h.Hash(0x10)) == "destructiblecharacterdef") return ExportDestructibleCharacterDef(header);

            var root = new JObj();
            AddIf(root, "bundleType", h.Hash(0x10));
            var values = ReadSbArray(header + 0x20, 0);
            foreach (var kv in values) root.Add(kv.Key, kv.Value);
            return root.ToString();
        }

        // BO4 aifxtable script bundle (an aitype's aiFxBundle, e.g. fxb8_zm_char_brutus) -> BO3 aifxtable GDT entry.
        // Same fields as BO3's aifxtable.gdf; values are the surface FX table names (BO4 writes "surface_fx_table#name").
        static readonly string[] AiFxTableKeys = { "fx_splashLarge", "fx_splashMassive", "fx_splashMedium", "fx_splashSmall",
            "surfacefxtable_footstep", "surfacefxtable_jumping", "surfacefxtable_landing", "surfacefxtable_vtollanding" };

        string ExportAiFxTable(long header)
        {
            var h = Read(header, 0x40);
            var arr = Read(header + 0x20, SbArraySize);
            int numObjects = (int)arr.Ptr(0x00);
            var objs = ReadArray(arr.Ptr(0x08), numObjects, SbObjectSize);

            // key name (lower case) -> value asset name
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var unknown = new List<string>();
            for (int i = 0; i < numObjects; i++)
            {
                int o = i * SbObjectSize;
                long valueHash = objs.Hash(o + 0x10);
                string key;
                if (!dict.TryGet(objs.Hash(o + 0x00), out key))
                {
                    if (valueHash != 0) unknown.Add(string.Format("var_{0:x} = {1}", (uint)objs.Int(o + 0x20), N(valueHash)));
                    continue;
                }
                if (valueHash != 0) values[key] = key.StartsWith("surfacefxtable_", StringComparison.OrdinalIgnoreCase) ? SurfaceFxTableName(N(valueHash)) : N(valueHash);
            }

            var fields = new List<KeyValuePair<string, string>>();
            fields.Add(new KeyValuePair<string, string>("configstringFileType", "SCRIPTBUNDLE"));
            foreach (var k in AiFxTableKeys)
            {
                string v;
                fields.Add(new KeyValuePair<string, string>(k, values.TryGetValue(k, out v) ? v : ""));
            }
            fields.Add(new KeyValuePair<string, string>("type", "Aifxtable"));
            fields.Add(new KeyValuePair<string, string>("vmType", "Client"));

            var sb = new StringBuilder();
            foreach (var u in unknown) sb.Append("// BO4 key with no known name (not exported): " + u + "\n");
            sb.Append(GdtOpen());
            GdtEntry(sb, N(h.Hash(0)), "aifxtable", fields);
            sb.Append(GdtClose());
            return sb.ToString();
        }

        // BO4 destructiblecharacterdef script bundle (a character's destructibleDef, e.g. c_t8_zmb_mob_brutus_dst_def) -> BO3
        // destructiblecharacterdef GDT entry (deffiles\destructiblecharacterdef.awi). Keys are piece<N>_<key>, matched by hashing
        // every possible key so they don't need to be in the dictionary. BO4-only keys (hit tags, detach tag, gib direction)
        // have no BO3 field and are written as comments above the entry.
        static readonly string[] DestructPieceKeys = { "hitlocation", "hidetag", "detachmodel", "gibmodel", "gibtag", "gibeffecttag", "gibfx", "gibdynentfx", "gibsound" };
        static readonly string[] DestructBo4OnlyKeys = { "detachtag", "gibdirX", "gibdirY", "gibdirZ", "gibdirscale" };
        const int DestructMaxPieces = 20;

        string ExportDestructibleCharacterDef(long header)
        {
            var h = Read(header, 0x40);

            var keyNames = new Dictionary<long, string>();
            foreach (var k in new[] { "pieceCount", "configstringFileType", "type", "vmType", "name" }) keyNames[HashDictionary.Hash(k)] = k;
            for (int p = 1; p <= DestructMaxPieces; p++)
            {
                foreach (var k in DestructPieceKeys) keyNames[HashDictionary.Hash("piece" + p + "_" + k)] = "piece" + p + "_" + k;
                foreach (var k in DestructBo4OnlyKeys) keyNames[HashDictionary.Hash("piece" + p + "_" + k)] = "piece" + p + "_" + k;
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var notes = new List<string>();

            var arr = Read(header + 0x20, SbArraySize);
            int numObjects = (int)arr.Ptr(0x00), numSubs = (int)arr.Ptr(0x10);
            var objs = ReadArray(arr.Ptr(0x08), numObjects, SbObjectSize);
            for (int i = 0; i < numObjects; i++)
            {
                int o = i * SbObjectSize;
                string value = SbValue(objs, o);
                string key;
                if (keyNames.TryGetValue(objs.Hash(o + 0x00), out key)) values[key] = value;
                else notes.Add(string.Format("unknown key {0} = {1}", dict.TryGet(objs.Hash(o + 0x00), out key) ? key : "hash_" + objs.Hash(o + 0x00).ToString("x"), value));
            }

            // Arrays - only piece<N>_hittags (bones that destroy the piece when hit)
            var subs = ReadArray(arr.Ptr(0x18), numSubs, SbSubSize);
            for (int s = 0; s < numSubs; s++)
            {
                int so = s * SbSubSize;
                var tags = new List<string>();
                int count = (int)subs.Ptr(so + 0x08);
                for (int i = 0; i < count && i < MaxCount; i++)
                {
                    var item = Read(subs.Ptr(so + 0x10) + (long)i * SbArraySize, SbArraySize);
                    int n = (int)item.Ptr(0x00);
                    var itemObjs = ReadArray(item.Ptr(0x08), n, SbObjectSize);
                    for (int j = 0; j < n; j++) tags.Add(SbValue(itemObjs, j * SbObjectSize));
                }
                notes.Add(ScrStringOr(subs, so) + " = " + string.Join(", ", tags));
            }

            int pieceCount;
            string pc;
            if (!values.TryGetValue("pieceCount", out pc) || !int.TryParse(pc, out pieceCount)) pieceCount = 0;
            pieceCount = Math.Max(0, Math.Min(pieceCount, DestructMaxPieces));

            var fields = new List<KeyValuePair<string, string>>();
            fields.Add(new KeyValuePair<string, string>("configstringFileType", "SCRIPTBUNDLE"));
            fields.Add(new KeyValuePair<string, string>("ignore_model", "")); // APE's preview model only - BO4 doesn't store it
            fields.Add(new KeyValuePair<string, string>("pieceCount", pieceCount.ToString(CultureInfo.InvariantCulture)));
            for (int p = 1; p <= pieceCount; p++)
            {
                foreach (var k in DestructPieceKeys)
                {
                    string v;
                    fields.Add(new KeyValuePair<string, string>("piece" + p + "_" + k, values.TryGetValue("piece" + p + "_" + k, out v) ? v : ""));
                }
                foreach (var k in DestructBo4OnlyKeys)
                {
                    string v;
                    if (values.TryGetValue("piece" + p + "_" + k, out v) && v.Length > 0) notes.Add("piece" + p + "_" + k + " = " + v);
                }
            }
            fields.Add(new KeyValuePair<string, string>("type", "destructiblecharacterdef"));
            fields.Add(new KeyValuePair<string, string>("vmType", "Both"));

            var sb = new StringBuilder();
            foreach (var n in notes) sb.Append("// BO4 only (no BO3 field): " + n + "\n");
            sb.Append(GdtOpen());
            GdtEntry(sb, N(h.Hash(0)), "destructiblecharacterdef", fields);
            sb.Append(GdtClose());
            return sb.ToString();
        }

        // A script bundle value as text: ints/floats as numbers, asset references by name (no "model#" prefix), strings as is
        string SbValue(Block objs, int o)
        {
            int type = objs.Int(o + 0x28);
            if (type == 2 || type == 22 || type == 25) return objs.Int(o + 0x2C).ToString(CultureInfo.InvariantCulture);
            if (type == 3) return F(objs.Float(o + 0x2C));
            long hash = objs.Hash(o + 0x10);
            if (hash != 0) return N(hash);
            int stringRef = objs.Int(o + 0x24);
            return stringRef != 0 ? ScrStringOr(objs, o + 0x24) : "";
        }

        JObj ReadSbArray(long address, int depth)
        {
            var result = new JObj();
            if (depth > 8) return result;

            var arr = Read(address, SbArraySize);
            int numObjects = (int)arr.Ptr(0x00), numSubs = (int)arr.Ptr(0x10);

            // Arrays of nested bundles
            var subs = ReadArray(arr.Ptr(0x18), numSubs, SbSubSize);
            for (int s = 0; s < numSubs; s++)
            {
                int so = s * SbSubSize;
                int count = (int)subs.Ptr(so + 0x08);
                long items = subs.Ptr(so + 0x10);
                var list = new List<object>();
                for (int i = 0; i < count && i < MaxCount; i++)
                    list.Add(ReadSbArray(items + (long)i * SbArraySize, depth + 1));
                result.Add(ScrStringOr(subs, so), list);
            }

            // Key/value pairs
            var objs = ReadArray(arr.Ptr(0x08), numObjects, SbObjectSize);
            for (int i = 0; i < numObjects; i++)
            {
                int o = i * SbObjectSize;
                // Real key name when the dictionary knows it (dictionaries\bo4_scriptbundle_keys.txt), else the script hash
                string key;
                if (!dict.TryGet(objs.Hash(o + 0x00), out key))
                    key = string.Format("var_{0:x}", (uint)objs.Int(o + 0x20));
                int type = objs.Int(o + 0x28);
                long hash = objs.Hash(o + 0x10);
                int stringRef = objs.Int(o + 0x24);

                switch (type)
                {
                    case 2:
                    case 22:
                    case 25:
                        result.Add(key, objs.Int(o + 0x2C));
                        break;
                    case 3:
                        result.Add(key, objs.Float(o + 0x2C));
                        break;
                    case 20:
                        result.Add(key, "weapon#" + N(hash));
                        break;
                    default:
                        if (hash != 0) result.Add(key, "#" + N(hash));
                        else if (stringRef != 0) result.Add(key, ScrStringOr(objs, o + 0x24));
                        else result.Add(key, "");
                        break;
                }
            }
            return result;
        }
    }
}
