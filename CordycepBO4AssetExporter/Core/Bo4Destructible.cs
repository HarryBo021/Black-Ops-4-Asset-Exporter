using System;
using System.Collections.Generic;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ Destructible defs (BO4 "destructibledef", pool 2)
    // Prop / vehicle destructibles -> BO3 destructibledef.gdf (the def + per piece its health / damage) + one destructiblepiece.gdf
    // entry per piece (its 7 stages). Characters' destructibles are script bundles (destructiblecharacterdef, Bo4Asset
    // IsDestructibleDef) - not these.
    // BO3's DestructibleDef / DestructiblePiece / DestructibleStage (debug ELF) with names as XHashes; placed on the 11 defs
    // zm_escape + common load, checked against BO3's stock defaultdestructible / defaultpiece (model_export\code.gdt: piece
    // health 500, scales 1, damageEntity 1 %, parentPiece -1, showBone tag_origin, maxTime -1 in every stage) and the stage
    // names BO3's stock city car uses (veh_t7_civ_city_car.gdt: loopSoundD1 dst_car_rad_steam):
    //   def: +0x00 XHash name, +0x10 model, +0x18 pristine (Radiant) model, +0x20 BO4-only, +0x28 piece count, +0x30 pieces,
    //        +0x38 clientOnly, +0x3C syncBaseHealthWithEntity
    //   piece (0x2D0): 7 stages (0x50) then +0x230 parentPiece (byte, 0xFF none), +0x234 parentDamage (fraction),
    //        +0x238 / +0x23C / +0x240 / +0x244 bullet / explosive / melee / impact damage scale, +0x248 entityDamageTransfer
    //        (fraction - BO3's damageEntity is a percent), +0x268 health, +0x270 a name hash (unresolved), +0x280 burnEffect,
    //        +0x29C.. hide-bone bits (no BO3 GDT key)
    //   stage (0x50): +0x00 loopSound (hash), +0x18 a spawn-model block (not an asset - not placed), +0x20 breakEffect,
    //        +0x28 showBone, +0x2C cosmeticShowBone0-3 (script strings), +0x40 breakHealth (fraction - BO3 GDT percent),
    //        +0x44 maxTime, +0x48 / +0x4C flag words (not mapped to BO3's tick boxes yet)
    // Not placed (left to BO3's defaults): breakSound, breakNotify, baseEffect + tags, breakAnim, physPreset, spawnModel1/2,
    // the stage tick boxes (parentDamage, explosiveDamageOnly, meleeDamage, physicsParent, includeChildren,
    // breakOnEntityDeath), burnSound, physConstraint, pieceLabel
    public sealed partial class Bo4AssetExporter
    {
        const int DestructibleSize = 0x40, DestructiblePieceSize = 0x2D0, DestructibleStageSize = 0x50;

        string DescribeDestructible(Block b)
        {
            return b.Int(0x28) + " piece" + (b.Int(0x28) == 1 ? "" : "s") + (Plausible(b.Ptr(0x10)) ? ", " + PointedName(b.Ptr(0x10)) : "");
        }

        string ExportDestructible(long header)
        {
            var b = Read(header, DestructibleSize);
            string name = N(b.Hash(0));
            int count = Math.Max(0, Math.Min(64, b.Int(0x28)));
            Func<long, string> model = p => Plausible(p) ? PointedName(p) : "";
            Func<Block, int, string> scr = (blk, o) => { return blk.Int(o) == 0 ? "" : ScrString(blk, o) ?? ""; };
            Func<float, string> pct = v => ((int)Math.Round(v * 100)).ToString();

            var def = new List<KeyValuePair<string, string>>();
            Action<string, string> d = (k, v) => def.Add(new KeyValuePair<string, string>(k, v));
            d("configstringFileType", "DESTRUCTIBLEDEF");
            d("model", model(b.Ptr(0x10)));
            d("radiantModel", Plausible(b.Ptr(0x18)) ? model(b.Ptr(0x18)) : model(b.Ptr(0x10)));
            d("clientOnly", b.Int(0x38) != 0 ? "1" : "0");
            d("syncBaseHealthWithEntity", b.Int(0x3C) != 0 ? "1" : "0");

            var pieces = new List<Tuple<string, List<KeyValuePair<string, string>>>>();
            // +0x270: a name hash per piece, near-sequential across a def's pieces (names ending in a digit) - not BO3's damageSound
            // (BO4's defaultdestructible has one where BO3's stock entry has no sound) and not the piece's name; unresolved
            var labels = new List<string>();
            if (!Plausible(b.Ptr(0x30))) count = 0;
            var pb = count > 0 ? Read(b.Ptr(0x30), count * DestructiblePieceSize) : default(Block);
            for (int i = 0; i < count; i++)
            {
                var p = new Block(pb.Bytes(i * DestructiblePieceSize, DestructiblePieceSize), pb.Address);
                string pieceName = name + "_piece" + i;
                int parent = p.Byte(0x230);
                d("piece" + i, pieceName);
                d("piece" + i + "Health", p.Int(0x268).ToString());
                d("parentPiece" + i, parent == 0xFF ? "-1" : parent.ToString());
                d("parentDamage" + i, pct(p.Float(0x234)));
                d("bulletDamageScale" + i, F(p.Float(0x238)));
                d("explosiveDamageScale" + i, F(p.Float(0x23C)));
                d("meleeDamageScale" + i, F(p.Float(0x240)));
                d("impactDamageScale" + i, F(p.Float(0x244)));
                d("damageEntity" + i, pct(p.Float(0x248)));
                d("burnEffect" + i, EntityFxPath(p.Ptr(0x280)));
                if (p.Hash(0x270) != 0) labels.Add("piece" + i + " " + N(p.Hash(0x270)));

                var f = new List<KeyValuePair<string, string>>();
                Action<string, string> s = (k, v) => f.Add(new KeyValuePair<string, string>(k, v));
                s("configstringFileType", "DESTRUCTIBLEPIECE");
                for (int st = 0; st < 7; st++)
                {
                    var g = new Block(p.Bytes(st * DestructibleStageSize, DestructibleStageSize), p.Address);
                    string sfx = st == 0 ? "" : "D" + st;
                    s("showBone" + sfx, scr(g, 0x28));
                    for (int c = 0; c < 4; c++) s("cosmeticShowBone" + c + sfx, scr(g, 0x2C + c * 4));
                    s("breakHealth" + sfx, pct(g.Float(0x40)));
                    s("maxTime" + sfx, F(g.Float(0x44)));
                    s("breakEffect" + sfx, EntityFxPath(g.Ptr(0x20)));
                    s("loopSound" + sfx, g.Hash(0x00) != 0 ? N(g.Hash(0x00)) : "");
                }
                pieces.Add(Tuple.Create(pieceName, f));
            }

            var sb = new StringBuilder();
            sb.AppendLine("// BO4 destructible def " + name + " -> BO3 destructibledef.gdf + " + pieces.Count + " destructiblepiece.gdf entries.");
            sb.AppendLine("// Not placed in BO4's pieces yet (BO3 defaults): break sound / notify, base effect + tags, break anim, phys preset,");
            sb.AppendLine("// spawn models, the stage tick boxes, damage / burn sound, phys constraint, piece label. Effects are referenced by path - export them separately.");
            if (labels.Count > 0) sb.AppendLine("// BO4 per-piece name hash (+0x270, no BO3 key): " + string.Join(", ", labels));
            sb.Append(GdtOpen());
            GdtEntry(sb, name, "destructibledef", def);
            foreach (var pc in pieces) GdtEntry(sb, pc.Item1, "destructiblepiece", pc.Item2);
            sb.Append(GdtClose());
            return sb.ToString();
        }
    }
}
