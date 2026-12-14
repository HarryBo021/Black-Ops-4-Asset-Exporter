using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CordycepBO4AssetExporter
{
    /// <summary>
    /// The asset type tick boxes, in their own window: main types on the left (ticked = all of it shown, a dash = only some
    /// of its sub types), the selected type's sub types and settings on the right. Changes apply to the list straight away.
    /// </summary>
    public partial class FileTypesWindow : Window
    {
        readonly FileTypeFilter filter;
        readonly Func<IDictionary<string, int>> bundleCounts; // bundle type -> how many are loaded
        readonly Func<string, bool> getInclude;                // "also export what it uses" rules (IncludeRules keys)
        readonly Action<string, bool> setInclude;
        readonly List<Group> groups = new List<Group>();
        static string selectedGroup = "AI files";             // remembered while the app runs

        // one tick box on the right: a filter flag (Get / Set)
        sealed class Sub
        {
            public string Label, Tip;
            public Func<bool> Get; public Action<bool> Set;
        }

        // one main type on the left
        sealed class Group
        {
            public string Label, Description;
            public Func<List<Sub>> Subs;          // built when shown (script bundles change after a load)
            public CheckBox Box; public Border Row;
        }

        public FileTypesWindow(FileTypeFilter filter, Func<IDictionary<string, int>> bundleCounts, Func<string, bool> getInclude, Action<string, bool> setInclude)
        {
            InitializeComponent();
            this.filter = filter;
            this.bundleCounts = bundleCounts;
            this.getInclude = getInclude;
            this.setInclude = setInclude;
            BuildGroups();
            BuildLeft();
            Select(groups.FirstOrDefault(g => g.Label == selectedGroup) ?? groups[0]);
        }

        /// <summary>Re-lists the bundle types (after Black Ops 4 has been loaded).</summary>
        public void RefreshBundleTypes()
        {
            RefreshLeft();
            Select(groups.FirstOrDefault(g => g.Label == selectedGroup) ?? groups[0]);
        }

        static Sub S(string label, string tip, Func<bool> get, Action<bool> set) { return new Sub { Label = label, Tip = tip, Get = get, Set = set }; }

        void BuildGroups()
        {
            var f = filter;
            groups.Add(new Group
            {
                Label = "Raw files",
                Description = "Everything that exports to share/raw rather than an asset GDT in source_data.",
                Subs = () => new List<Sub>
                {
                    S("AI - anim selector tables (AST)", "Anim selector table sets - share/raw/animtables (.ast).", () => f.Ast, v => f.Ast = v),
                    S("AI - anim mappings (AM)", "Anim mapping tables - share/raw/animtables (.am).", () => f.Am, v => f.Am = v),
                    S("AI - anim state machines (ASM)", "Anim state machines - share/raw/animstatemachines (.asm).", () => f.Asm, v => f.Asm = v),
                    S("AI - behavior trees (BT)", "Behavior trees - share/raw/behavior (.json).", () => f.Bt, v => f.Bt = v),
                    S("AI - behavior state machines (BSM)", "Behavior state machines - share/raw/behavior (.json).", () => f.Bsm, v => f.Bsm = v),
                    S("Effects", "Effects (fx) - exported as BO3 .efx files in share/raw/fx. Thousands of them, so off by default - use search.", () => f.Fx, v => f.Fx = v),
                    S("Lens flares", "Lens flares (klf) - exported as BO3 .klf files in share/raw/lensflares. Effects reference them by uuid.", () => f.LensFlare, v => f.LensFlare = v),
                    S("Collision maps", "A model's collision brushes / physics shapes - exported as BO3 collmap .map files in share/raw/collmaps (the model's CollisionMap key names <model>.map; open one in Radiant to see it). Brushes keep BO4's planes, physics cylinders become physics_cylinder, boxes 6-sided brushes. Clip materials come from BO4's clip flags; ones that need a surface (metal_clip...) take the model's own materials' surface - the .map notes those.",
                        () => f.Collmap, v => f.Collmap = v),
                    S("Sound aliases", "Sound banks (e.g. zm_escape.all), exported as BO3 alias .csv files in share/raw/sound/aliases. Columns BO4 can't be mapped to BO3 (bus, groups, limits, priority) are left blank. The audio itself has to be exported separately.", () => f.Sound, v => f.Sound = v),
                    S("Sound globals, ducks, reverbs", "share/raw/sound beyond the aliases: the sound globals (sound/globals volume_group, curve, pan, duck_group, master, futz .csv, and sound/contexts/*.ctx - one list entry) and each sound bank's ducks (sound/ducks/*.duk), reverbs (sound/reverb/<bank>.csv) and ambients (sound/ambients/<bank>.csv). Gains are stored linear and written on BO3's 0-100 scale. A file already there that differs gets t8_<name> beside it. BO4 has no futz enable flag (written FALSE) and a third per-group duck array BO3 has no key for (left out); ducks' DefaultAllOn and ambients' Loadspec aren't in BO4.",
                        () => f.SoundGlobals, v => f.SoundGlobals = v),
                    S("Animtrees (.atr)", "share/raw/animtrees - BO4 keeps the .atr source itself (packed), comments and all, so it's written exactly as Treyarch wrote it. Only the ones a fast file carries: generic and all_player in core_common. A different file already there gets t8_<name> beside it.", () => f.AnimTree, v => f.AnimTree = v),
                    S("Bitfields","share/raw/bitfields - the network field layouts per entity type, one .json per set (BO4's _default and _zm sets), laid out like BO3's.", () => f.Bitfields, v => f.Bitfields = v),
                    S("Fonts (TTF)", "Fonts, exported as the original .ttf / .otf / .ttc file in share/raw/fonts.", () => f.Ttf, v => f.Ttf = v),
                    S("Localized strings", "BO4's localized text (weapon names, hints, menus, subtitles...), decrypted, one entry per BO3 .str file in share/raw/localizedstrings (t8_weapon, t8_zmweapon... and t8_hash for keys no hash list names). Exporting merges into the file on disk, so strings from other loads stay. A map's zone needs localize,<file> for each one it uses.",
                        () => f.Localize, v => f.Localize = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Game data",
                Description = "BO4's gamedata files (what BO3 keeps in share/raw/gamedata) and other plain files, each written at its own path under share/raw. Type gamedata in the search box to list only those. A file already at that path is never replaced: byte for byte BO3's own = nothing written, anything different = t8_<name> next to it. Each fast file has its own: MP's baselines and tables only appear with mp_common and an MP map loaded.",
                Subs = () => new List<Sub>
                {
                    S("Raw files", "Configs, baselines, vision files, graphs, playeranimtypes.txt... - the file's own bytes (.cfg, .baseline, .vision, .graph, .txt). No name in the hash lists: share/raw/gamedata/hash_<hash>.txt.", () => f.RawFile, v => f.RawFile = v),
                    S("String tables", "Stats, loot, weapon, emblem, audio and other tables - rebuilt as .csv. Names kept as hashes come out as the name when a hash list knows it, else hash_<hash>; localized strings as their T8_ reference (export Localized strings for the .str files). Comment rows in Treyarch's source aren't in the fast file.", () => f.StringTable, v => f.StringTable = v),
                    S("Structured tables", "Rebuilt as .json, laid out like BO3's gamedata/tables/*.json.", () => f.StructuredTable, v => f.StructuredTable = v),
                    S("DDLs", "gamedata/ddl - the layouts of stats, loadouts, match records and logged events. BO4 keeps them compiled: rebuilt as .ddl text, every version the asset holds, with each member's bit offset and limits in a comment. Names no hash list knows stay hash_<hash>. For reading: BO3's mod tools have no .ddl compiler of their own to check them against.", () => f.Ddl, v => f.Ddl = v),
                    S("Player anim scripts", "gamedata/playeranim - which anims the player model plays for each move and event. BO4 compiles BO3's 13 .script files into one asset: rebuilt as playeranim_main, _loco_states and _events.script, with the conditions and anims it holds and BO4's body part in a comment in each block. The source's comments, defines, #gametype blocks and blend settings aren't in the asset.", () => f.PlayerAnim, v => f.PlayerAnim = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Script bundles",
                Description = "Settings bundles, one tick box per bundle type like APE's script bundle categories. Bundle types appear once Black Ops 4 has been loaded.",
                Subs = BundleSubs
            });
            groups.Add(new Group
            {
                Label = "Rumbles & cameras",
                Description = "Controller rumbles and camera animations - weapons name them, but so do scripts, vehicles and menus. (Weapons, their attachments, camo tables and what only weapons use have their own Weapons tab.)",
                Subs = () => new List<Sub>
                {
                    S("Rumbles", "Controller rumbles + camera shake - BO3 rumble GDT entries and their .rmb graphs in share/raw/rumble (a BO3 graph of the same name is never overwritten: a different BO4 one becomes t8_<name>).",
                        () => f.Rumble, v => f.Rumble = v),
                    S("Rumble graphs (.rmb)", "Every graph the loaded rumbles use, on its own: share/raw/rumble/<name>.rmb (RUMBLEGRAPHFILE text, as the rumble export writes them). A graph already there with the same knots isn't written again; a different one becomes t8_<name>.",
                        () => f.RumbleGraph, v => f.RumbleGraph = v),
                    S("XCams", "Camera animations (CAC / weapon icon / menu cameras) - BO3 xcam GDT entries with their .xcam_export files in xanim_export/t8_xcams.",
                        () => f.XCam, v => f.XCam = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Gameplay tables",
                Description = "Damage, shellshock and AI aim tables, and zombie barriers. Named against BO3 like the weapon-support types: the same as BO3's = nothing written, different = <name>_t8 (BO3 ships zm_lochit_dmgtable and soldier_aim too), none in BO3 = the BO4 name. (Bullet penetration is on the Weapons tab.)",
                Subs = () => new List<Sub>
                {
                    S("Loc damage tables", "Hit location damage tables (zm_lochit_dmgtable...) - BO3 locdmgtable GDT entries: the damage multiplier per hit location.",
                        () => f.LocDmg, v => f.LocDmg = v),
                    S("Shellshocks", "Shellshocks (explosion_zm, pain_zm, flashbang...) - BO3 shellshock GDT entries: screen blur / flash, view kick, sounds, look control, vision set and movement. BO4 has no loop silent / end abort sounds, snapshot, dry / wet level or loop delays (BO3's defaults are kept).",
                        () => f.Shellshock, v => f.Shellshock = v),
                    S("Aim tables", "AI aim limit tables (soldier_aim, robot_aim) - BO3 aimtable GDT entries: right / left / up / down limits per cover or locomotion entry.",
                        () => f.AimTable, v => f.AimTable = v),
                    S("Zbarriers", "Zombie barriers (magic box, pack-a-punch, debris) - BO3 zbarrier GDT entries: each piece's models and opening / closing anims, pause timings, attack slots and earthquake settings. Models and anims are referenced by name. BO4's extra piece anim (debris idle) has no BO3 key.",
                        () => f.ZBarrier, v => f.ZBarrier = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Characters & player",
                Description = "Model aliases and the player's sound / effect tables. Named against BO3 like the weapon-support types (BO3 ships mp_ / zm_ / cp_ player tables, so BO4's get _t8).",
                Subs = () => new List<Sub>
                {
                    S("Vehicles", "vehicle - a vehicle / turret / drone spawner: type, movement (speeds back in mph), camera, killcam, turret + gunner weapons, models, FX, sounds, nitrous physics, bundles - BO3 vehicle GDT entries.",
                        () => f.Vehicles, v => f.Vehicles = v),
                    S("Vehicle FX defs", "vehiclefxdef - a vehicle's tread / peel / skid effect per surface - BO3 vehiclefxdef GDT entries (effects by path).",
                        () => f.VehicleFx, v => f.VehicleFx = v),
                    S("Vehicle sound defs", "vehiclesounddef - a vehicle's engine (on / off load sounds, gears, idle / move), drive-by, aircraft preset / sound and surface sounds - BO3 vehiclesounddef GDT entries.",
                        () => f.VehicleSound, v => f.VehicleSound = v),
                    S("AI types", "aitype (spawner_zm_zombie...) - an AI spawner: health / accuracy, weapons, fire mode, ranges and delays, cover offsets, steering, flanking, characters, behavior tree / ASM / AST / anim mapping tables, aim table and bundles - BO3 aitype GDT entries. Everything is referenced by name; BO4's sub-archetype and traversal extents have no BO3 key.",
                        () => f.AiType, v => f.AiType = v),
                    S("Characters","character (c_t8_zmb_ofc_zombie_male1...) - an AI's body / head / hat / gear models and aliases, torso and leg damage models, attached models, gib / FX / destructible defs and impact types - BO3 character GDT entries. Everything is referenced by name.",
                        () => f.Character, v => f.Character = v),
                    S("Model aliases", "xmodelalias - a list of interchangeable models (e.g. a zombie's head set) a character picks from - BO3 xmodelalias GDT entries. Models are referenced by name.",
                        () => f.ModelAlias, v => f.ModelAlias = v),
                    S("Player sound tables", "playersoundstable (zm_playersounds...) - the player's fall / traverse / water impacts, traversal, movement, swim and stance sounds, first and third person. BO4 keeps slow / fast impact speeds only (BO3's Med / Rapid stay none); BO4 has no jetpack / wallrun sounds.",
                        () => f.PlayerSounds, v => f.PlayerSounds = v),
                    S("Player FX tables", "playerfxtable (zm_playerfx...) - footstep / land / jump / slide surface FX tables and the underwater / splash effects. BO4 has no wallrun / jetpack effects.",
                        () => f.PlayerFx, v => f.PlayerFx = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Materials",
                Description = "Materials, exported as BO3 material entries into source_data\\t8_materials.gdt (exporting one again replaces it there) - only the material: its textures are exported from Images. Tens of thousands of them, so off by default - use search.",
                Subs = () => new List<Sub>
                {
                    S("Model materials", "Model materials (mc/, mcs/, clt/ class) - into source_data\\t8_materials.gdt.", () => f.MatModel, v => f.MatModel = v),
                    S("World materials", "World materials (wc/, splm/ class) - into source_data\\t8_materials.gdt.", () => f.MatWorld, v => f.MatWorld = v),
                    S("Effect materials", "Effect materials (ei/ class, gfx names, unnamed ones on effect-only technique sets) - merged into source_data\\t8_gfx.gdt, named as the .efx files reference them. HDR glow strength and emissive masks are worked out from their textures, read into a scratch folder (not exported).", () => f.MatEffect, v => f.MatEffect = v),
                    S("UI / post-fx / code materials", "Named materials with no class folder (UI, post effects, code materials).", () => f.MatOther, v => f.MatOther = v),
                    S("Unnamed materials", "Materials no hash list names (hash_...) that aren't effect materials.", () => f.MatUnnamed, v => f.MatUnnamed = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Images",
                Description = "Every image, exported as a PNG in texture_assets\\black_ops_4 plus its own image entry in source_data\\t8_images.gdt, set up the way what uses it needs (a material's texture slot, a lens flare's effect map, 2D for icons / UI) - never the materials themselves. Tens of thousands, so off by default - use search.",
                Subs = () => new List<Sub>
                {
                    S("Material textures", "Textures of model / world / UI materials - the entry takes the material's texture slot (colour, normal, gloss...).", () => f.ImgMaterial, v => f.ImgMaterial = v),
                    S("Effect textures", "Textures of effect materials. An HDR glow colour gets its emissive mask merged in (BO3's emissive blend wants colour / mask with the mask in alpha).", () => f.ImgEffect, v => f.ImgEffect = v),
                    S("Weapon icons", "Weapon HUD / kill / gadget / dpad icons - 2D images (BO3's weapon icon keys name images directly).", () => f.ImgWeaponIcon, v => f.ImgWeaponIcon = v),
                    S("Lens flare textures", "Lens flare element / grime textures BO3 doesn't ship - set up like BO3's lens flare images (effect map, clamped, no mips).", () => f.ImgLensFlare, v => f.ImgLensFlare = v),
                    S("UI / 2D images", "Images no material uses (UI, menus, loot icons, reflection probes...) - 2D image entries.", () => f.Img2D, v => f.Img2D = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Beams",
                Description = "Beams (e.g. beam8_brutus_orbs_link_orange) - exported as BO3 beam entries into source_data\\t8_beams.gdt. BO4-only beam data is written as comments. (Effects and lens flares are under Raw files.)",
                Subs = () => new List<Sub> { S("Beams", null, () => f.Beam, v => f.Beam = v) }
            });
            groups.Add(new Group
            {
                Label = "Destructibles",
                Description = "Prop / vehicle destructibles (e.g. veh_t7_mil_gunship_destdef_mp, wpn_t8_smartcover_destructible) - exported as a BO3 destructibledef entry plus a destructiblepiece entry per piece into source_data\\t8_destructibles.gdt. (AI characters' destructibles are script bundles - under Script bundles.)",
                Subs = () => new List<Sub> { S("Destructibles", null, () => f.Destructibles, v => f.Destructibles = v) }
            });
            groups.Add(new Group
            {
                Label = "Lighting",
                Description = "A map's lighting data (BO4 lighting, e.g. maps/zm/zm_escape.d3dbsp).",
                Subs = () => new List<Sub>
                {
                    S("Sun settings (SSI)", "The map's sun / lighting settings - exported as BO3 SSI entries into source_data\\t8_ssi.gdt.", () => f.Ssi, v => f.Ssi = v),
                    S("Fog", "The map's fog banks (baked into its BO4 lighting data) - exported as BO3 fog entries into source_data\\t8_fog.gdt. Lit fog only for now.", () => f.Fog, v => f.Fog = v),
                }
            });
            groups.Add(new Group
            {
                Label = "Footstep tables",
                Description = "Footstep tables (aitype footstepTable), exported as BO3 footsteptable entries into source_data\\t8_footstep_tables.gdt. A table names the surface sound defs it plays - export those from Surface sound defs.",
                Subs = () => new List<Sub> { S("Footstep tables", null, () => f.FootTable, v => f.FootTable = v) }
            });
            groups.Add(new Group
            {
                Label = "Surface sound defs",
                Description = "Surface sound defs - a sound per surface type, used by footstep tables and anything else that plays surface sounds - exported as BO3 surfacesounddef entries into source_data\\t8_surface_sound_defs.gdt.",
                Subs = () => new List<Sub> { S("Surface sound defs", null, () => f.FootSoundDef, v => f.FootSoundDef = v) }
            });
            groups.Add(new Group
            {
                Label = "Surface FX tables",
                Description = "Surface FX tables - an effect per surface type (e.g. an aitype's footstepFXTable, and other assets' surface effects) - exported as BO3 surfacefxtable entries into source_data\\t8_surface_fx_tables.gdt.",
                Subs = () => new List<Sub> { S("Surface FX tables", null, () => f.FootFx, v => f.FootFx = v) }
            });
            groups.Add(new Group
            {
                Label = "Physics presets",
                Description = "Physics presets (physpreset), exported as BO3 entries into source_data\\t8_physpresets.gdt.",
                Subs = () => new List<Sub> { S("Physics presets", null, () => f.PhysPreset, v => f.PhysPreset = v) }
            });
        }

        // AI FX and destructible defs first (they export as GDTs), then one per bundle type with how many are loaded
        List<Sub> BundleSubs()
        {
            var f = filter;
            var counts = bundleCounts() ?? new Dictionary<string, int>();
            Func<string, string> n = t => { int c; return counts.TryGetValue(t, out c) && c > 0 ? "  (" + c.ToString("N0") + ")" : ""; };
            var list = new List<Sub>
            {
                S("AI FX (aifxtable)" + n(FileTypeFilter.AiFxBundleType), "AI FX bundles (aifxtable, e.g. fxb8_zm_char_brutus) - exported as BO3 entries into source_data\\t8_aifxtables.gdt.", () => f.AiFx, v => f.AiFx = v),
                S("Destructible defs (destructiblecharacterdef)" + n(FileTypeFilter.DestructibleBundleType), "Destructible character defs (e.g. c_t8_zmb_mob_brutus_dst_def) - exported as BO3 entries into source_data\\t8_destructibledefs.gdt. BO4-only keys are written as comments.", () => f.Destructible, v => f.Destructible = v),
            };
            foreach (var type in filter.BundleTypes.ToList())
            {
                string t = type;
                list.Add(S(t + n(t), null, () => f.BundleShown(t), v => f.SetBundle(t, v)));
            }
            return list;
        }

        // a CheckBox / label text that keeps its underscores (plain string content would make them access keys)
        static TextBlock Label(string text) { return new TextBlock { Text = text }; }

        void BuildLeft()
        {
            GroupPanel.Children.Clear();
            foreach (var g in groups)
            {
                var group = g;
                var box = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                box.Click += (s, e) => { SetGroup(group, !AllOn(group)); };
                var text = new TextBlock { Text = g.Label, VerticalAlignment = VerticalAlignment.Center };
                var dock = new DockPanel();
                dock.Children.Add(box);
                dock.Children.Add(text);
                var row = new Border { Child = dock, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 1, 0, 1), Cursor = Cursors.Hand,
                    Background = Brushes.Transparent, CornerRadius = new CornerRadius(3), ToolTip = g.Description };
                row.MouseLeftButtonDown += (s, e) => { if (!box.IsMouseOver) Select(group); };
                g.Box = box; g.Row = row;
                GroupPanel.Children.Add(row);
            }
            RefreshLeft();
        }

        bool AllOn(Group g) { var subs = g.Subs(); return subs.Count > 0 && subs.All(s => s.Get()); }

        // left tick: all of the type's sub types on / off
        void SetGroup(Group g, bool value)
        {
            foreach (var s in g.Subs()) s.Set(value);
            Changed();
            if (g.Label == selectedGroup) BuildRight(g);
        }

        void RefreshLeft()
        {
            foreach (var g in groups)
            {
                var subs = g.Subs();
                int on = subs.Count(s => s.Get());
                g.Box.IsChecked = subs.Count > 0 && on == subs.Count ? true : on == 0 ? (bool?)false : null; // null = only some (dash)
                g.Row.Background = g.Label == selectedGroup ? (Brush)FindResource("Panel") : Brushes.Transparent;
            }
        }

        void Select(Group g)
        {
            selectedGroup = g.Label;
            RefreshLeft();
            BuildRight(g);
        }

        void BuildRight(Group g)
        {
            GroupTitle.Text = g.Label;
            GroupDescription.Text = g.Description;
            SubPanel.Children.Clear();
            var subs = g.Subs();
            foreach (var s in subs)
            {
                var sub = s;
                var box = new CheckBox { Content = Label(s.Label), IsChecked = s.Get(), Margin = new Thickness(0, 3, 0, 3), ToolTip = s.Tip };
                box.Click += (o, e) => { sub.Set(box.IsChecked == true); Changed(); };
                SubPanel.Children.Add(box);
            }
            if (g.Label == "Script bundles" && subs.Count <= 2)
                SubPanel.Children.Add(new TextBlock { Text = "Load Black Ops 4 to list its bundle types.", Foreground = (Brush)FindResource("FgDim"), Margin = new Thickness(0, 6, 0, 0) });
            IncludeSettings(g, SubPanel);
            SubButtons.Visibility = subs.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        }

        // the type's "also export what it uses" toggles (Bo4AssetExporter.IncludeRules): ticked, an exported asset also
        // exports the loaded assets it names, and those follow their own type's toggles
        void IncludeSettings(Group g, StackPanel panel)
        {
            var rules = Core.Bo4AssetExporter.IncludeRules.Where(r => r.Group == g.Label).ToList();
            if (rules.Count == 0) return;
            panel.Children.Add(new TextBlock { Text = "Also export what it uses", Foreground = (Brush)FindResource("FgDim"), Margin = new Thickness(0, 14, 0, 6) });
            foreach (var r in rules)
            {
                var rule = r;
                var box = new CheckBox { Content = Label(r.Label), IsChecked = getInclude(r.Key), Margin = new Thickness(0, 3, 0, 3), ToolTip = r.Tip };
                box.Click += (s, e) => setInclude(rule.Key, box.IsChecked == true);
                panel.Children.Add(box);
            }
            panel.Children.Add(new TextBlock { Text = "Only what's loaded is added - and each added asset follows its own type's toggles here.", Foreground = (Brush)FindResource("FgDim"),
                Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        }

        void Changed()
        {
            filter.RaiseChanged();
            RefreshLeft();
        }

        Group Current { get { return groups.First(g => g.Label == selectedGroup); } }

        void All_Click(object sender, RoutedEventArgs e) { filter.SetAll(true); Changed(); BuildRight(Current); }
        void None_Click(object sender, RoutedEventArgs e) { filter.SetAll(false); Changed(); BuildRight(Current); }
        void SubAll_Click(object sender, RoutedEventArgs e) { SetGroup(Current, true); }
        void SubNone_Click(object sender, RoutedEventArgs e) { SetGroup(Current, false); }
        void Close_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
