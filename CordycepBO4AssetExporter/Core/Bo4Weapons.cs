using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ Weapons (BO4 "weapon", pool 20) -> BO3 weapon GDTs
    // Retail layout, measured in Cordycep against the BO4 debug ELF's WeaponDef. Within each kind of field the debug order
    // mostly holds, but strings / sound aliases became 0x10 XHashes at the front, pointers follow, and most numbers moved
    // into a separate "weapontunables" asset (pool 22) whose order has nothing to do with the debug ELF.
    //   weapon (0x1560): +0x00 name, +0x10 mode-independent name, +0x20 display name (localized hash), +0x30 alt weapon,
    //     +0x90.. sound aliases (WeaponSounds), +0x740 dual wield weapon, +0x8b8 xanim table (340 viewmodel slots, then the
    //     third-person ones - the retail slot order is NOT the debug weapAnimFiles_t; slots read off the anim names of 479
    //     weapons, WeaponAnimKeys), +0x968 gesture table (slide, mantle, swim, prone transitions), +0xa28 camo,
    //     +0xa40/+0xa48 attachments / attachment uniques, +0xa58 tunables, +0xa70 viewmodels (base model, then loot
    //     variants), +0xcc8 world models, +0xbc8/+0xbd0 view / world flash, +0xc80..+0xc98 shell ejects, +0xdc0 fire
    //     rumble, +0xec8 projectile model, +0xed8 projectile explosion, +0xf00 projectile trail, +0xfb8 impact effects table.
    //   tunables (0x1228): +0x580 weapClass, +0x588 fireType, +0x58c inventoryType, +0x5c0 weapType (the debug enums),
    //     +0xcc0 clip size, +0xd10 fire time, +0xd20 first raise, +0xca0 ADS in, +0xdb4 rechamber, +0xdb8 / +0xdc0 reload /
    //     empty reload add time, +0xdc8 empty reload, +0xe20 reload (all ms; reload / first raise match the anim lengths).
    // Everything BO3 needs that isn't decoded yet (damage, spread, kick, ammo...) comes from the closest stock BO3 zombies
    // weapon of the same GDF and class (dictionaries\bo3_weapon_templates.gdt, from BO3's own fast files).
    public sealed partial class Bo4AssetExporter
    {
        const int WeaponSize = 0x1560;
        const int WeaponTunablesSize = 0x1228;        const int WeaponViewAnimSlots = 337;   // viewmodel anims; third-person anims follow in the same table, starting with the
                                               // body finger poses (337 fingers_l, 338 fingers_r - pt_/pb_ in all 479 tables)
        const int WeaponAnimSlots = 465;

        // retail BO4 adds 9 = script (Wolff's bo4 profile; the debug ELF's enum stops at riotshield): the engine fires nothing, the
        // weapon's script does it all - the Ray Gun Mk2-V's beam. BO3 has no such type (bulletweapon takes bullet | binoculars |
        // riotshield | melee), so it's written as bullet and named in the entry's header line
        static readonly string[] WeapTypes = { "bullet", "grenade", "projectile", "binoculars", "gas", "bomb", "mine", "melee", "riotshield", "script" };
        static readonly string[] WeapClasses = { "rifle", "mg", "smg", "spread", "pistol", "grenade", "rocketlauncher", "turret", "non-player", "gas", "item", "melee", "Killstreak Alt Stored Weapon", "pistol spread", "ball" };
        static readonly string[] WeapFireTypes = { "Full Auto", "Single Shot", "Burst", "Auto Burst", "Stacked Fire", "All Locked", "Minigun", "Charge Shot", "Charge Shot Burst", "Charge Shot Auto Burst", "Jetgun", "Melee", "Single Shot" };
        static readonly string[] WeapInventoryTypes = { "primary", "offhand", "item", "altmode", "melee", "dwlefthand", "hero", "hero" };

        // the options each BO3 weapon GDF accepts (deffiles\*.awi)
        static readonly Dictionary<string, string[]> Bo3WeaponClasses = new Dictionary<string, string[]>
        {
            { "bulletweapon", new[] { "rifle", "mg", "smg", "pistol", "item", "spread", "Killstreak Alt Stored Weapon", "melee", "pistol spread", "ball" } },
            { "dualwieldweapon", new[] { "rifle", "mg", "smg", "pistol", "item", "spread" } },
            { "grenadeweapon", new[] { "grenade", "Killstreak Alt Stored Weapon", "ball" } },
            { "projectileweapon", new[] { "rocketlauncher", "grenade", "pistol", "rifle", "Killstreak Alt Stored Weapon" } },
            { "dualwieldprojectileweapon", new[] { "rocketlauncher", "grenade", "pistol", "rifle", "Killstreak Alt Stored Weapon" } },
            { "meleeweapon", new[] { "melee" } },
            { "gasweapon", new[] { "gas" } },
        };
        static readonly Dictionary<string, string[]> Bo3WeaponFireTypes = new Dictionary<string, string[]>
        {
            { "bulletweapon", new[] { "Full Auto", "Single Shot", "Burst", "Auto Burst", "Minigun", "Charge Shot", "Charge Shot Burst", "Charge Shot Auto Burst", "Jetgun", "Melee" } },
            { "dualwieldweapon", new[] { "Full Auto", "Single Shot", "Burst", "Auto Burst", "Charge Shot", "Charge Shot Burst", "Charge Shot Auto Burst" } },
            { "projectileweapon", new[] { "Full Auto", "Single Shot", "Burst", "Auto Burst", "Charge Shot", "Charge Shot Burst", "Charge Shot Auto Burst", "Stacked Fire", "All Locked" } },
            { "dualwieldprojectileweapon", new[] { "Full Auto", "Single Shot", "Burst", "Auto Burst", "Stacked Fire" } },
        };
        static readonly Dictionary<string, string[]> Bo3WeaponInventoryTypes = new Dictionary<string, string[]>
        {
            { "bulletweapon", new[] { "primary", "offhand", "item", "altmode", "gadget", "hero" } },
            { "grenadeweapon", new[] { "primary", "offhand", "item", "altmode", "gadget", "hero" } },
            { "projectileweapon", new[] { "primary", "offhand", "item", "altmode", "gadget", "hero" } },
            { "gasweapon", new[] { "primary", "offhand", "item", "altmode", "gadget", "hero" } },
            { "meleeweapon", new[] { "melee" } },
            { "dualwieldweapon", new[] { "primary", "offhand", "item", "altmode", "melee", "dwlefthand" } },
            { "dualwieldprojectileweapon", new[] { "primary", "offhand", "item", "altmode", "dwlefthand" } },
        };

        // Retail viewmodel anim slot -> BO3 GDT key (BO3's keys from its own field table: HydraX dumps of BO3's weapons;
        // APE's bulletweapon.awi hides the slide / swim / cast / grapple ones). Slots not listed (inspect, overheat, ADS idle,
        // _2.._4 variants, turret mount, finger poses, sprint raise / drop...) have no BO3 key and stay in the raw export.
        static readonly Dictionary<int, string> WeaponAnimKeys = new Dictionary<int, string>
        {
            { 37, "jumpAnim" }, { 39, "jumpLandAnim" }, { 43, "fallAnim" }, { 47, "walkAnim" },
            { 128, "idleAnim" }, { 132, "emptyIdleAnim" }, { 134, "fireIntroAnim" }, { 135, "fireAnim" }, { 139, "fireDelayAnim" },
            { 141, "quickTossAnim" }, { 142, "holdFireAnim" }, { 146, "holdFireLoopAnim" }, { 150, "holdFireCancelAnim" },
            { 152, "lastShotAnim" }, { 153, "rechamberAnim" },
            { 154, "meleeAnim" }, { 158, "meleeMissAnim" }, { 159, "meleeAnimEmpty" }, { 160, "meleePowerAnim" },
            { 164, "meleePowerInAnim" }, { 165, "meleePowerLoopAnim" }, { 166, "meleePowerOutAnim" }, { 167, "meleePowerAnimLeft" },
            { 171, "meleeChargeAnim" }, { 172, "meleeChargeAnimFatal" }, { 173, "meleeChargeAnimFatalClose" }, { 174, "meleeChargeAnimHit" },
            { 175, "meleeChargeAnimMiss" }, { 176, "meleeChargeAnimAbove" },
            { 177, "meleeCharge2AnimIn" }, { 178, "meleeCharge2AnimFatal" }, { 179, "meleeCharge2AnimFatalClose" }, { 180, "meleeCharge2AnimLeft" }, { 181, "meleeCharge2AnimMiss" },
            { 182, "meleeCharge3AnimIn" }, { 183, "meleeCharge3AnimFatal" }, { 184, "meleeCharge3AnimFatalClose" }, { 185, "meleeCharge3AnimMiss" },
            { 186, "meleeLeftAnim" }, { 187, "meleeLeftChargeAnim" }, { 188, "meleeLeftChargeAnimFatal" }, { 189, "meleeLeftChargeAnimHit" }, { 190, "meleeLeftChargeAnimMiss" },
            { 191, "reloadAnim" }, { 192, "reloadEmptyAnim" }, { 195, "reloadStartAnim" }, { 196, "reloadEndAnim" }, { 197, "reloadQuickAnim" },
            { 198, "reloadQuickEmptyAnim" }, { 199, "reloadSpecialComboAnim" }, { 200, "reloadSpecialComboEmptyAnim" },
            { 201, "reloadSpecialComboQuickAnim" }, { 202, "reloadSpecialComboQuickEmptyAnim" },
            { 203, "raiseAnim" }, { 207, "firstRaiseAnim" }, { 208, "dropAnim" }, { 212, "altRaiseAnim" }, { 213, "altDropAnim" },
            { 214, "adsAltRaiseAnim" }, { 215, "adsAltDropAnim" }, { 216, "quickRaiseAnim" }, { 217, "quickDropAnim" },
            { 220, "emptyRaiseAnim" }, { 221, "emptyDropAnim" },
            { 222, "chargeSprintInAnim" }, { 223, "chargeSprintLoopAnim" }, { 224, "chargeSprintOutAnim" },
            { 225, "sprintInAnim" }, { 226, "sprintLoopAnim" }, { 228, "sprintOutAnim" },
            { 229, "sprintInEmptyAnim" }, { 230, "sprintLoopEmptyAnim" }, { 231, "sprintOutEmptyAnim" },
            { 235, "lowReadyInAnim" }, { 236, "lowReadyLoopAnim" }, { 237, "lowReadyOutAnim" },
            { 238, "contFireInAnim" }, { 239, "contFireLoopAnim" }, { 240, "contFireOutAnim" },
            { 241, "crawlInAnim" }, { 242, "crawlForwardAnim" }, { 243, "crawlBackAnim" }, { 244, "crawlRightAnim" }, { 245, "crawlLeftAnim" }, { 246, "crawlOutAnim" },
            { 247, "crawlEmptyInAnim" }, { 248, "crawlEmptyForwardAnim" }, { 249, "crawlEmptyBackAnim" }, { 250, "crawlEmptyRightAnim" }, { 251, "crawlEmptyLeftAnim" }, { 252, "crawlEmptyOutAnim" },
            { 254, "adsFireAnim" }, { 258, "adsFireDelayAnim" }, { 259, "adsLastShotAnim" }, { 260, "adsFireIntroAnim" }, { 264, "adsRechamberAnim" },
            { 273, "swimTransitionFromLand" }, { 274, "swimIdleLoop" }, { 275, "swimCombatIdleIn" }, { 276, "swimCombatIdle" }, { 277, "swimCombatOut" },
            { 278, "swimCombatFire" }, { 282, "swimCombatAdsFire" },
            { 286, "swimMovingIn" }, { 287, "swimMovingForward" }, { 288, "swimMovingBackward" }, { 289, "swimMovingLeft" }, { 290, "swimMovingRight" }, { 291, "swimMovingOut" },
            { 292, "swimSprintIn" }, { 293, "swimSprintLoop" }, { 294, "swimSprintSurfaceLoop" }, { 295, "swimSprintOut" }, { 296, "swimTransitionToLand" },
            { 297, "swimRaise" }, { 298, "swimQuickRaise" }, { 299, "swimDrop" },
            { 309, "fireAnimLeft" }, { 316, "lastShotAnimLeft" }, { 317, "idleAnimLeft" }, { 318, "swimIdleLoopLeft" }, { 319, "emptyIdleAnimLeft" },
            { 320, "reloadEmptyAnimLeft" }, { 321, "reloadAnimLeft" },
            { 328, "adsUpAnim" }, { 329, "adsDownAnim" }, { 330, "adsUpOtherScopeAnim" },
        };

        // Weapon XHash slot -> BO3 GDT key (debug order, offsets checked against the alias names of 880 weapons)
        static readonly KeyValuePair<int, string>[] WeaponSounds =
        {
            P(0x90, "projectileSound"), P(0xa0, "projectileFireSound"), P(0xb0, "pullbackSound"), P(0xc0, "pullbackSoundPlayer"),
            P(0xe0, "fireSound"), P(0xf0, "fireSoundPlayer"), P(0x100, "fireBurstSound"), P(0x110, "fireBurstSoundPlayer"),
            P(0x120, "suppressedRapidFireBurstSound"), P(0x130, "suppressedRapidFireBurstSoundPlayer"),
            P(0x140, "loopFireSound"), P(0x150, "loopFireSoundPlayer"), P(0x160, "loopFireSoundLeft"), P(0x170, "loopFireSoundPlayerLeft"), P(0x180, "loopFireEndSound"), P(0x190, "loopFireEndSoundPlayer"),
            P(0x1a0, "suppressedRapidLoopFireSound"), P(0x1b0, "suppressedRapidLoopFireSoundPlayer"),
            P(0x1c0, "startFireSound"), P(0x1d0, "killcamStartFireSound"), P(0x1f0, "startFireSoundPlayer"), P(0x200, "killcamStartFireSoundPlayer"),
            P(0x220, "lastShotSound"), P(0x230, "lastShotSoundPlayer"), P(0x240, "emptyFireSound"), P(0x250, "emptyFireSoundPlayer"),
            P(0x260, "crackSound"), P(0x270, "whizbySound"), P(0x280, "holdFireSound"), P(0x290, "holdFireSoundPlayer"),
            P(0x2a0, "chargeShotMaxSound"), P(0x2b0, "chargeShotMaxSoundPlayer"),
            P(0x320, "gadgetLoopSound"), P(0x330, "gadgetAltLoopSound"), P(0x340, "gadgetOnSound"), P(0x350, "gadgetOffSound"),
            P(0x360, "gadgetPrimedLoopSound"), P(0x370, "gadgetPrimedOnSound"), P(0x380, "gadgetPrimedOffSound"), P(0x390, "gadgetReadySound"),
            P(0x3a0, "gadgetFlickerSound"), P(0x3b0, "gadgetLoopSoundPlayer"), P(0x3c0, "gadgetAltLoopSoundPlayer"), P(0x3d0, "gadgetOnSoundPlayer"),
            P(0x3e0, "gadgetOffSoundPlayer"), P(0x3f0, "gadgetPrimedLoopSoundPlayer"), P(0x400, "gadgetPrimedOnSoundPlayer"),
            P(0x410, "gadgetPrimedOffSoundPlayer"), P(0x420, "gadgetReadySoundPlayer"), P(0x430, "gadgetFlickerSoundPlayer"),
            P(0x440, "gadgetTakeSoundPlayer"), P(0x450, "gadgetGiveSoundPlayer"), P(0x460, "gadgetPingSoundPlayer"), // ping / enemy ping: vision pulse;
            P(0x470, "gadgetEnemyPingSoundPlayer"), P(0x480, "gadgetMissSoundPlayer"),                             // miss: vision pulse, grapple
            // debug order up to rotateLoopSound (+0x560), exact fit after one BO4 slot (+0x490): fire delay start (lightning gun
            // charge, as BO3), rechamber, reload (ray gun = BO3's gr_raygun_reload slot), reload empty / start (ac130) / end
            P(0x4a0, "fireDelayStartSound"), P(0x4b0, "fireDelayStartSoundPlayer"), P(0x4c0, "rechamberSound"), P(0x4d0, "rechamberSoundPlayer"),
            P(0x4e0, "reloadSound"), P(0x4f0, "reloadSoundPlayer"), P(0x500, "reloadEmptySound"), P(0x510, "reloadEmptySoundPlayer"),
            P(0x520, "reloadStartSound"), P(0x530, "reloadStartSoundPlayer"), P(0x540, "reloadEndSound"), P(0x550, "reloadEndSoundPlayer"),
            P(0x560, "rotateLoopSound"), P(0x570, "rotateLoopSoundPlayer"), P(0x580, "rotateStopSound"), P(0x590, "rotateStopSoundPlayer"),
            P(0x5a0, "detonateSound"), P(0x5b0, "detonateSoundPlayer"), P(0x5c0, "overheatSound"), P(0x5d0, "overheatSoundPlayer"),
            P(0x5e0, "adsZoomSound"), P(0x5f0, "adsZoomOutSound"),
            P(0x620, "lockOnStartSound"), P(0x630, "lockOnFinishSound"), P(0x640, "lockOnLostSound"), P(0x650, "lockOnNeededFireSound"),
            P(0x660, "weaponSwitchCancelSound"),
            P(0x670, "spinLoopSound"), P(0x680, "spinLoopSoundPlayer"), P(0x690, "startSpinSound"), P(0x6a0, "startSpinSoundPlayer"),
            P(0x6b0, "stopSpinSound"), P(0x6c0, "stopSpinSoundPlayer"),
            P(0x6d0, "lockonSeekerSearchSound"), P(0x6e0, "lockonSeekerLockedSound"), P(0x6f0, "lockonTargetLockedSound"),
            P(0x700, "lockonTargetFiredOnSound"), P(0x710, "stackSound"),
            P(0x780, "projExplosionSound"), P(0x790, "projExplosionSoundPlayer"), P(0x7a0, "projSmokeStartSound"),
            P(0x7b0, "projSmokeLoopSound"), P(0x7c0, "projSmokeEndSound"), P(0x7d0, "projDudSound"),
            P(0x7e0, "projIgnitionSound"), P(0x7f0, "projtileRepulsedSound"), // launcher wpn_quadtank_rocket_repulse = BO3's (BO3's key is misspelt)
        };

        // Weapon XHash slots with no BO3 key (raw export / comments only)
        static readonly KeyValuePair<int, string>[] WeaponBo4OnlyHashes =
        {
            P(0x20, "displayName (localized)"), P(0x70, "baseWeapon"), P(0xd0, "fireSoundDistant"), P(0x600, "shellCasing"), P(0x610, "shellCasingPlayer"),
            P(0x720, "spawnedGrenadeWeapon"),
        };

        // Weapon effect pointers -> BO3 GDT key
        static readonly KeyValuePair<int, string>[] WeaponEffects =
        {
            P(0xbc8, "viewFlashEffect"), P(0xbd0, "worldFlashEffect"), P(0xc80, "viewShellEjectEffect"), P(0xc88, "worldShellEjectEffect"),
            P(0xc90, "viewLastShotEjectEffect"), P(0xc98, "worldLastShotEjectEffect"), P(0xed8, "projExplosionEffect"), P(0xf00, "projTrailEffect"),
            // the rest in debug FxEffectDefHandle order: barrel cooldown (minigun), view / world persistent (bow accelerator,
            // lightning gun glow 1p = BO3's viewPersistentEffect1), fire delay start (lightning gun charge 1p / 3p = BO3's),
            // explosion player (gravity spike ground hit 1p = BO3's), ignition, tagFx / tagFlash preparation, underwater surface
            // x3 (BO3's fxFieldCount 3: water / shallow / deep), melee swipe / power / power left / juke view / juke world / impact
            // (knife flesh hit) / impact no blood, movement direction final impact
            P(0xbd8, "barrelCooldownEffect"), P(0xbe0, "viewPersistentEffect1"), P(0xbe8, "worldPersistentEffect1"),
            P(0xca0, "viewFireDelayStartEffect"), P(0xca8, "worldFireDelayStartEffect"), P(0xee0, "projExplosionEffectPlayer"),
            P(0xf08, "projIgnitionEffect"), P(0xf10, "tagFx_preparationEffect"), P(0xf18, "tagFlash_preparationEffect"),
            P(0xf20, "underwaterExplosionSurfaceFX0"), P(0xf28, "underwaterExplosionSurfaceFX1"), P(0xf30, "underwaterExplosionSurfaceFX2"),
            P(0xf38, "meleeSwipeEffect"), P(0xf40, "meleePowerEffect"), P(0xf48, "meleePowerEffectLeft"), P(0xf50, "meleeJukeViewEffect"),
            P(0xf58, "meleeJukeWorldEffect"), P(0xf60, "meleeImpactEffect"), P(0xf68, "meleeImpactNoBloodEffect"), P(0xf70, "movementDirectionFinalImpactEffect"),
        };

        // Weapon tagfx set pointers (pool 34, name hash at +0) -> BO3 GDT key. Persistent sets / enemy death: gravity spikes
        // 1p_persist, lightning gun death (= BO3's). Gadget sets FP W+0xc20 / TP W+0xc40 [4], right before the gadget icons as in
        // the debug struct; slot order On, OnAlt, Loop, Off from the retail gadget code (activation plays [2] with a kept
        // handle = loop, then [0], [1]; deactivation plays only [3], where BO4 keeps gadget_armor_3p_off = BO3's TP Off)
        static readonly KeyValuePair<int, string>[] WeaponTagFx =
        {
            P(0xbf0, "viewPersistentEffectSet"), P(0xbf8, "worldPersistentEffectSet"), P(0xc00, "enemyDeathFxSet"),
            P(0xc20, "tagFXFirstPersonOn"), P(0xc28, "tagFXFirstPersonOnAlt"), P(0xc30, "tagFXFirstPersonLoop"), P(0xc38, "tagFXFirstPersonOff"),
            P(0xc40, "tagFXThirdPersonOn"), P(0xc48, "tagFXThirdPersonOnAlt"), P(0xc50, "tagFXThirdPersonLoop"), P(0xc58, "tagFXThirdPersonOff"),
        };

        // Weapon image pointers (GfxImage, name at +0x20) -> BO3 GDT key, in debug order (gadgetIcon*, reticles, hudIcon,
        // ammoCounterIcon, killIcon, indicatorIcon, dpadIcon); checked against Artorias' exports by hash
        static readonly KeyValuePair<int, string>[] WeaponImages =
        {
            P(0xc60, "gadgetIconAvailable"), P(0xc68, "gadgetIconUnavailable"), P(0xcb0, "reticleCenter"), P(0xcb8, "reticleSide"),
            P(0xd40, "hudIcon"), P(0xd48, "ammoCounterIcon"), P(0xe90, "killIcon"), P(0xeb0, "indicatorIcon"), P(0x1048, "dpadIcon"),
            // debug order: lock-on reticles (bow), pivot reticles + grapple reticle (the grapple's six), impact kill icon (obit icons)
            P(0xd50, "reticleSeekingLockOn"), P(0xd58, "reticleLockOn"), P(0xd90, "reticlePivotLocked"), P(0xd98, "reticlePivotInvalid"),
            P(0xda0, "reticlePivotTarget"), P(0xda8, "reticlePivotSides"), P(0xdb0, "reticlePivotLine"), P(0xdb8, "reticleGrapple"), P(0xe98, "impactKillIcon"),
        };

        // BO4's ImpactType enum (debug ELF) - the names match BO3's impactType options
        static readonly string[] Bo4ImpactTypes = { "none", "bullet_small", "bullet_large", "bullet_ap", "bullet_xtreme", "shotgun", "grenade_bounce", "grenade_explode",
            "rifle_grenade", "rocket_explode", "rocket_explode_xtreme", "projectile_dud", "mortar_shell", "tank_shell", "bolt", "blade" };

        // BO4's gamedata/playeranim/playeranimtypes.txt (the rawfile its weapons' playerAnimType indexes)
        static readonly string[] Bo4PlayerAnimTypes = { "none", "default", "other", "sniper", "club", "hold", "radio", "dualwield", "minigun", "beltfed", "rearclip",
            "handleclip", "rearclipsniper", "singleknife", "nopump", "brawler", "riotshield", "tablet", "turned", "sword", "groundslam", "armblade", "armminigun",
            "spikelauncher", "bow", "onehanded", "grenade", "pistol", "briefcase", "staff", "hammer", "swordpistol", "tactknife", "swordandpistol", "spawnbeacon",
            "scepter", "parachute", "radiation_device", "force_crawl", "zombie", "spikes", "katana", "tripwire", "hold_alt", "zm_spikes", "bipod", "shield_spear",
            "ninja_blade", "reaper_lmg" };

        // "gdf.key" -> the options BO3's deffiles\<gdf>.awi offers (a value outside them keeps the template's)
        static readonly Dictionary<string, string[]> WeaponEnumOptions = new Dictionary<string, string[]>
        {
            { "bulletweapon.impactType", new[] { "bullet_small", "none", "bullet_large", "bullet_ap", "bullet_xtreme", "shotgun", "grenade_bounce", "grenade_explode", "rocket_explode", "projectile_dud", "mortar_shell", "tank_shell", "blade" } },
            { "dualwieldweapon.impactType", new[] { "bullet_small", "none", "bullet_large", "bullet_ap", "shotgun", "grenade_bounce", "grenade_explode", "rocket_explode", "projectile_dud", "mortar_shell", "tank_shell" } },
            { "projectileweapon.impactType", new[] { "rocket_explode", "rocket_explode_xtreme", "none", "bullet_small", "bullet_large", "bullet_ap", "bullet_xtreme", "shotgun", "grenade_bounce", "grenade_explode", "rifle_grenade", "projectile_dud", "mortar_shell", "tank_shell", "bolt", "blade" } },
            { "dualwieldprojectileweapon.impactType", new[] { "rocket_explode", "none", "bullet_small", "bullet_large", "bullet_ap", "bullet_xtreme", "shotgun", "grenade_bounce", "grenade_explode", "rifle_grenade", "projectile_dud", "mortar_shell", "tank_shell", "bolt", "blade" } },
            { "grenadeweapon.impactType", new[] { "grenade_explode", "none", "blade" } },
            { "grenadeweapon.projExplosionType", new[] { "grenade", "rocket", "flashbang", "smoke", "heavy explosive", "fire", "napalmblob", "napalmbloblight", "shrapnel span", "none" } },
            { "projectileweapon.projExplosionType", new[] { "grenade", "rocket", "flashbang", "smoke", "heavy explosive", "fire", "napalmblob", "napalmbloblight", "bolt", "none" } },
            { "dualwieldprojectileweapon.projExplosionType", new[] { "grenade", "rocket", "flashbang", "smoke", "heavy explosive", "fire", "napalmblob", "napalmbloblight", "bolt", "none" } },
            { "bulletweapon.playerAnimType", new[] { "default", "none", "other", "sniper", "rocketlauncher", "radio", "dualwield", "minigun", "armminigun", "rearclip", "handleclip", "rearclipsniper", "beltfed", "g11", "nopump", "brawler", "riotshield", "singleknife", "turned", "screecher", "sword", "armblade", "onehanded", "spikelauncher", "hold", "club" } },
            { "dualwieldweapon.playerAnimType", new[] { "default", "none", "other", "sniper", "radio", "dualwield", "riotshield", "beltfed", "g11", "rearclip", "turned" } },
            { "projectileweapon.playerAnimType", new[] { "default", "m203", "radio", "crossbow", "ballisticknife", "dualwield", "none", "beltfed", "grimreaper", "tablet", "onehanded", "rearclip", "spikelauncher", "bow", "brawler", "turned", "grapple", "armminigun" } },
            { "dualwieldprojectileweapon.playerAnimType", new[] { "default", "m203", "radio", "crossbow", "ballisticknife", "dualwield", "none" } },
            { "grenadeweapon.playerAnimType", new[] { "default", "none", "other", "hold", "briefcase", "reviver", "radio", "remotecontrol", "hatchet", "tablet", "groundslam", "onehanded", "turned" } },
            { "meleeweapon.playerAnimType", new[] { "default", "none", "other", "dualwield", "turned", "sword" } },
            { "gasweapon.playerAnimType", new[] { "default", "onehanded", "armminigun", "riotshield", "none" } },
        };

        // BO3 reticles that BO4 names may match (HydraX dump of BO3's weapons) - a BO4 name outside the list keeps the
        // template's value, as BO3 has no such image to link
        static readonly HashSet<string> Bo3Reticles = new HashSet<string> { "c4_reticle", "emp_reticle", "flashbang_reticle", "hatchet_reticle", "hud_flamethrower_reticle", "knife_ballistic_reticle", "reticle_bouncingbetty_cross", "reticle_center_cross", "reticle_crossbow", "reticle_flechette", "reticle_incendiary_cross", "reticle_minigun", "reticle_pda_hack", "reticle_pineapplegun", "reticle_semtex", "reticle_spike_launcher", "shockcharge_reticle", "smokescreen_reticle", "tactical_gren_reticle", "trophysystem_reticle", "reticle_side_round", "reticle_side_small",
            "t7_hud_cp_hud_target_locked_indicator", "t7_hud_cp_hud_target_identified_indicator" };
        // BO3's stock objectives (source_data) - other names keep the template's
        static readonly HashSet<string> Bo3Objectives = new HashSet<string> { "inworld_shockcharge", "revive", "waypoint_test", "waypoint_whoswho", "testobject" };

        // Tunables floats -> BO3 GDT key. The tunables are the debug ELF's WeaponDef fields sorted by type, then name (BO4
        // added / dropped a few, so offsets drift); each block checked against BO3's stock weapons of the same class
        // (e.g. hip gun / view kick of the ICR-7 = BO3 ar_standard_zm exactly).
        static readonly KeyValuePair<int, string>[] WeaponTunableFloats =
        {
            P(0x88c, "projectileTakeParentVel"), // code co-occurrence; 1 on every weapon but the AC-130 guns (0)
            P(0x5ec, "adsSwayLerpSpeed"), P(0x5f0, "adsSwayMaxAngle"), P(0x5f4, "adsSwayPitchScale"), P(0x5f8, "adsSwayTransitionLerpSpeed"), P(0x5fc, "adsSwayYawScale"),
            P(0x6e8, "adsBobFactor"), P(0x6ec, "adsCrosshairInFrac"), P(0x6f0, "adsCrosshairOutFrac"), P(0x6f4, "adsFiringFlinchScalar"), P(0x6f8, "adsFlinchScalar"), P(0x740, "adsTurnRateScalar"),
            P(0x6fc, "adsGunKickAccel"), P(0x700, "adsGunKickPitchMax"), P(0x704, "adsGunKickPitchMin"), P(0x708, "adsGunKickSpeedDecay"),
            P(0x70c, "adsGunKickSpeedMax"), P(0x710, "adsGunKickStaticDecay"), P(0x714, "adsGunKickYawMax"), P(0x718, "adsGunKickYawMin"),
            P(0x71c, "adsIdleAmount"), P(0x734, "adsSpread"), P(0x738, "adsSwayHorizScale"), P(0x73c, "adsSwayVertScale"), P(0x744, "adsViewBobMult"),
            P(0x748, "adsViewKickCenterDuckedScale"), P(0x74c, "adsViewKickCenterProneScale"), P(0x750, "adsViewKickCenterSpeed"), P(0x754, "adsViewKickMinMagnitude"),
            P(0x758, "adsViewKickPitchMax"), P(0x75c, "adsViewKickPitchMin"), P(0x760, "adsViewKickYawMax"), P(0x764, "adsViewKickYawMin"),
            P(0x780, "adsZoomInFrac"), P(0x784, "adsZoomOutFrac"),
            P(0x7bc, "hipGunKickAccel"), P(0x7c0, "hipGunKickPitchMax"), P(0x7c4, "hipGunKickPitchMin"), P(0x7c8, "hipGunKickSpeedDecay"),
            P(0x7cc, "hipGunKickSpeedMax"), P(0x7d0, "hipGunKickStaticDecay"), P(0x7d4, "hipGunKickYawMax"), P(0x7d8, "hipGunKickYawMin"),
            P(0x7dc, "hipIdleAmount"),
            P(0x7e0, "hipSpreadDecayRate"), P(0x7e4, "hipSpreadDuckedDecay"), P(0x7e8, "hipSpreadDuckedMin"), P(0x7ec, "hipSpreadFireAdd"), P(0x7f4, "hipSpreadMoveAdd"),
            P(0x7fc, "hipSpreadProneDecay"), P(0x800, "hipSpreadProneMin"), P(0x924, "hipSpreadMax"), P(0x80c, "hipSpreadSlideMin"), P(0x810, "hipSpreadSprintAdd"), P(0x814, "hipSpreadStandMin"), P(0x818, "hipSpreadTurnAdd"),
            P(0x908, "hipSpreadDuckedMax"), P(0x918, "hipSpreadProneMax"), P(0x920, "hipSpreadSlideMax"),
            P(0x81c, "hipViewKickCenterSpeed"), P(0x820, "hipViewKickMinMagnitude"), P(0x824, "hipViewKickPitchMax"), P(0x828, "hipViewKickPitchMin"),
            P(0x82c, "hipViewKickYawMax"), P(0x830, "hipViewKickYawMin"),
            P(0x984, "moveSpeedScale"), P(0x934, "jumpMoveSpeedScale"), P(0x940, "lowAmmoWarningThreshold"),
            P(0x5cc, "adsDofEnd"), P(0x5d0, "adsDofStart"), P(0x5e0, "adsIdleSpeed"), P(0x5e4, "adsMoveSpeedScale"), P(0x608, "aimAssistRange"),
            P(0x6c8, "enemyCrosshairRange"), P(0x6d8, "adsAdditiveFallScalar"), P(0x6e0, "adsAdditiveJumpLandScalar"), P(0x6dc, "adsAdditiveJumpScalar"), P(0x6e4, "adsAimPitch"),
            P(0x768, "adsZoom1_focalLength"), P(0x76c, "adsZoom1_fStop"), P(0x770, "adsZoom2_focalLength"), P(0x774, "adsZoom2_fStop"), P(0x778, "adsZoom3_focalLength"),
            P(0x788, "aimAssistRangeAds"), P(0x7b4, "gunMaxPitch"), P(0x7b8, "gunMaxYaw"), P(0x834, "idleCrouchFactor"), P(0x838, "idleProneFactor"),
            P(0x84c, "meleeAssassinationStateFOV"), P(0x87c, "posMoveRate"), P(0x880, "posProneMoveRate"), P(0x884, "posProneRotRate"), P(0x888, "posRotRate"),
            P(0x904, "hipIdleSpeed"), P(0x964, "meleeChargeMinRange"), P(0x968, "meleeChargeRange"), P(0x970, "meleeJukeSpeed"), P(0xa7c, "spinRate"),
            P(0xa8c, "sprintDurationScale"), P(0xacc, "targetLostHorzAng"), P(0xad0, "targetLostVertAng"), P(0xad4, "targetTetherHorzAng"), P(0xad8, "targetTetherVertAng"),
            P(0x63c, "autoAimRange"), P(0x66c, "cooldownRate"), P(0x678, "damageConeAngle"), P(0x6cc, "explosionCameraShakeScale"), P(0x8f0, "grappleReelInSpeed"),
            P(0x92c, "impaleImpactDecel"), P(0x930, "impaleImpactDecelTime"),
            P(0x5dc, "adsGunKickReducedKickPercent"), P(0x77c, "adsZoom3_fStop"), P(0x624, "aiSpread"), P(0x844, "kickAlignedInputScalar"), P(0x848, "kickOpposedInputScalar"),
            P(0x950, "maxGibDistance"), P(0x9b8, "overheatEndVal"), P(0x9bc, "overheatRate"), P(0x898, "sprintScale"), P(0xa90, "sprintFiringSpeedScale"), P(0xaf4, "waterSwellForceScale"),
            P(0x340, "power_replenish_factor"), P(0x360, "power_usage_rate"),
            P(0xab0, "swayHorizScale"), P(0xab4, "swayLerpSpeed"), P(0xab8, "swayMaxAngle"), P(0xabc, "swayPitchScale"), P(0xac0, "swayShellShockScale"),
            P(0xac4, "swayVertScale"), P(0xac8, "swayYawScale"),
            // gap-free windows between mapped fields (2026-10-14): ADS view error / recoil reduction / scope blur (sniper 0.85),
            // firing speed, view jitter, missile steering, split angle
            P(0x600, "adsViewErrorMax"), P(0x604, "adsViewErrorMin"), P(0x720, "adsRecoilReductionLimit"), P(0x724, "adsRecoilReductionRate"), P(0x728, "adsRecoilReturnRate"),
            P(0x72c, "adsScopeBlurAmount"), P(0x730, "adsScopeBlurStart"), P(0x840, "firingSpeedScale"), P(0x928, "horizViewJitter"), P(0x954, "maxSteeringAccel"),
            P(0x958, "maxTurnDegreesPerSecond"), P(0xa80, "splitProjectileAngle"),
            P(0x9f8, "projectileLifetime"), // ray gun 10 = BO3's, launcher 12, crossbow 30 (seconds)
            P(0x300, "power_gain_score_factor"), // script-verified: ability_power reads it right after ignore_when_active (+0x3f7)
            // gadget block (power - hero weapons / BO4 lethals): BO3's default non-gadget power settings (flicker 0.11 / 1000 / 40,
            // recharge delay 1000, recharge 10, usage 10) are the AR's exactly; hammer drains 6.666/s (15 s), scepter 5
            P(0x2f0, "power_flicker_chance"), P(0x33c, "power_recharge_rate"), P(0x340, "power_replenish_factor"), P(0x360, "power_usage_rate"),
            // script-verified (ability_power power_loss_event_took_damage: on-loss read before the flicker pair, off-loss after;
            // ismovingpowerloss) - all 0 on every BO4 weapon, as in BO3. BO4 stores the move speed as a float, BO3's key is an int.
            P(0x320, "power_on_damage_factor"), P(0x2ec, "power_damage_factor"), P(0x31c, "power_move_loss_speed"),
            // rest of the gadget block: debug gadgetProperties_t order with bools / enums moved out and BO4 inserts / drops
            // (no multi-rocket, escort drone, active camo, shield reflect, flashback, wallrun). Lens first (BO3 defaults 1 /
            // 14.64; the grapple's 9 / 3 / 12), then movementMultipliers - 13 floats, BO4 dropped GADGET_SPEEDMULT_WALLRUN
            // (with speed_wallrun_out_scale; the spectral shield's 0.5 lands on the non-sprint bob), shock field (script table
            // floats), blur (blurOutScale default 300), speed burst (10 / 200 / 1 = BO3 defaults)
            P(0x25c, "lensScaleInitial"), P(0x260, "lensScaleFinal"), P(0x264, "lensMinFocalLength"), P(0x268, "lensMaxFocalLength"),
            P(0x274, "movementMultiplierStrafe"), P(0x278, "movementMultiplierWalk"), P(0x27c, "movementMultiplierRun"), P(0x280, "movementMultiplierSprint"),
            P(0x284, "movementMultiplierProne"), P(0x288, "movementMultiplierCrouch"), P(0x28c, "movementMultiplierSlide"), P(0x290, "movementMultiplierDoubleJump"),
            P(0x294, "movementMultiplierJump"), P(0x298, "movementMultiplierLeap"), P(0x29c, "movementMultiplierSprintBob"), P(0x2a0, "movementMultiplierNonSprintBob"),
            P(0x2a4, "movementMultiplierSwim"),
            P(0x2ac, "shock_field_radius"), P(0x2b0, "shock_field_damage"),
            P(0x2c8, "blurAmount"), P(0x2cc, "blurRadiusInner"), P(0x2d0, "blurRadiusOuter"), P(0x2d4, "blurOutScale"),
            P(0x3a8, "speed_max_power_usage_rate"), P(0x3ac, "speed_max_power_speed_threshold"), P(0x3b0, "speed_sprint_out_scale"),
            // stack fire (sorted floats after sprintFiringSpeedScale): spread default 15 = BO3's, 0 on the bow launchers as BO3
            P(0xa9c, "stackFireAccuracyDecay"), P(0xaa0, "stackFireSpread"),
            // 2026-10-14 drifting sorted windows, matched by value (BO4's common value = BO3's .awi default) and, where noted, by the
            // retail script field table (its records follow the debug ELF's script-field name list, so neighbours name each other)
            P(0x5d4, "adsFiringSpeedScale"), P(0x60c, "aimAssistRangeMin"), P(0x610, "aimAssistRangeMinAds"),
            P(0x620, "aimPadding"), // after BO4's AI melee fields (dog / zombie melee); turrets 10 / 5 / 1 (BO3 turret 5)
            P(0x628, "altScopeADSTransInTime"), P(0x62c, "altScopeADSTransOutTime"),
            P(0x648, "auxiliaryTraceRadius"), // default 5 = BO3's, bouncing betty 4 = BO3's
            P(0x664, "cameraShakeScale"), P(0x668, "chainMeleeRange"),
            P(0x698, "damageToOwnerScalar"), // script table (after damageAlwaysKillsPlayer); pineapple grenade 0.25 = BO3's
            P(0x6d0, "explosionNormalOffset"), // bow launcher 20 / gravity spikes 35 = BO3's
            P(0x78c, "antiQuickScopeScale"), P(0x790, "antiQuickScopeSpreadMax"), P(0x794, "antiQuickScopeSpreadMultiplier"),
            P(0x798, "antiQuickScopeSwayFactor"), P(0x79c, "antiQuickScopeTime"), // 8 / 25 / 1 / 20 / 0.15 = BO3's defaults
            P(0x7a0, "duckedMoveMinSpeed"), P(0x7a4, "duckedRotMinSpeed"), P(0x890, "proneMoveMinSpeed"), P(0x894, "proneRotMinSpeed"),
            P(0x89c, "standMoveMinSpeed"), P(0x8a0, "standRotMinSpeed"), // 60 / 110 = BO3's defaults
            P(0x900, "hipGunKickReducedKickPercent"), // 20 = BO3's default
            P(0x974, "meleeLungeRange"), // zm riot shield 240 = BO3's
            P(0xa54, "slamJumpForwardSpeed"), P(0xa58, "slamJumpHeight"), // 400 / 60 = BO3's defaults (gravity spikes differ)
            P(0xa94, "sprintRestoreDelay"),
            P(0xae8, "vehicleProjectileDamageScalar"), P(0xaec, "vehicleProjectileSplashDamageScalar"), // script table (first two records)
            // by BO3 .awi default = BO4's common value, in sorted order: water swell max depth 200 / radius 50, weapon switch
            // cancel 0.5, hip spread slide decay 1.375, gib chance 0.3 (+ multiple), turret rotate rate 60 (before the vehicle
            // scalars), vertical view jitter (after them, before waterSwellForceScale)
            P(0xaf8, "waterSwellMaxDepth"), P(0xafc, "waterSwellRadius"), P(0xb00, "weaponSwitchCancelTransitionTime"), P(0x808, "hipSpreadSlideDecay"),
            P(0x8c4, "gibChance"), P(0x8c8, "gibChanceMultiple"), P(0xae0, "turretRotateRate"), P(0xaf0, "vertViewJitter"),
        };
        // Tunables int times (ms) -> BO3 GDT key (seconds), checked against the Ray Gun BO3 and BO4 share
        static readonly KeyValuePair<int, string>[] WeaponTunableTimes =
        {
            P(0xbcc, "crawlBackTime"), P(0xbd0, "crawlForwardTime"), P(0xbd4, "crawlInTime"), P(0xbd8, "crawlLeftTime"), P(0xbdc, "crawlOutFireTime"),
            P(0xbe0, "crawlOutTime"), P(0xbe4, "crawlRightTime"), P(0xd00, "emptyDropTime"),
            P(0x1024, "swimIdleLoopTime"), P(0x1028, "swimMovingBackwardTime"), P(0x102c, "swimMovingForwardTime"), P(0x1030, "swimMovingInTime"),
            P(0x1034, "swimMovingLeftTime"), P(0x1038, "swimMovingOutTime"), P(0x103c, "swimMovingRightTime"),
            P(0x1040, "swimSprintInTime"), P(0x1044, "swimSprintLoopTime"), P(0x1048, "swimSprintOutTime"), P(0x104c, "swimSprintSurfaceLoopTime"),
            P(0x1010, "swimCombatCooldownTime"), P(0x1014, "swimCombatInTime"), P(0x1018, "swimCombatOutTime"), P(0x101c, "swimDropTime"), P(0x1020, "swimFromLandTime"), P(0x1050, "swimToLandTime"),
            P(0xba8, "chargeSprintInTime"), P(0xbac, "chargeSprintLoopTime"), P(0xbb0, "chargeSprintOutTime"), P(0xbb4, "contFireInTime"), P(0xbb8, "contFireLoopTime"), P(0xbbc, "contFireOutTime"),
            P(0xc24, "doubleJumpCancelTime"), P(0xc28, "doubleJumpInTime"), P(0xc2c, "doubleJumpLoopTime"), P(0xc30, "doubleJumpOutTime"), P(0xc94, "adsAltDropTime"), P(0xc98, "adsAltRaiseTime"),
            P(0xd2c, "holdFireTime"), P(0xd44, "jamFireTime"), P(0xd5c, "meleeDelay"), P(0xe38, "spinDownTime"), P(0xe3c, "spinUpTime"),
            P(0xe80, "lowReadyInTime"), P(0xe84, "lowReadyLoopTime"), P(0xe88, "lowReadyOutTime"), P(0xfd8, "slideInTime"), P(0xfdc, "slideLoopTime"), P(0xfe0, "slideOutTime"),
            P(0xfe8, "sprintCombatCooldownTime"), P(0xfec, "sprintCombatTime"),
            P(0xd7c, "adsReloadTransTime"), P(0xca4, "altDropTime"), P(0xca8, "altRaiseTime"), P(0xcb0, "burstFireDelay"), P(0xd40, "introFireTime"), P(0xe34, "slamTime"),
            P(0xf18, "meleePowerTime"), P(0xf28, "meleePowerTimeLeft"), P(0xc3c, "fuseTime"), P(0xb64, "aiFuseTime"),
            P(0xdd4, "reloadEndTime"), P(0xddc, "reloadQuickAddTime"), P(0xde0, "reloadQuickEmptyAddTime"), P(0xde8, "reloadQuickEmptyTime"), P(0xdf0, "reloadQuickTime"),
            P(0xdf4, "reloadSpecialComboAddTime"), P(0xdf8, "reloadSpecialComboEmptyAddTime"), P(0xdfc, "reloadSpecialComboEmptyTime"), P(0xe00, "reloadSpecialComboQuickAddTime"),
            P(0xe04, "reloadSpecialComboQuickEmptyAddTime"), P(0xe08, "reloadSpecialComboQuickEmptyTime"), P(0xe0c, "reloadSpecialComboQuickTime"), P(0xe10, "reloadSpecialComboTime"),
            P(0xea0, "meleeCharge2FatalCloseTime"), P(0xea4, "meleeCharge2FatalTime"), P(0xea8, "meleeCharge2MissTime"), P(0xeac, "meleeCharge2Time"),
            P(0xeb0, "meleeCharge3FatalCloseTime"), P(0xeb4, "meleeCharge3FatalTime"), P(0xeb8, "meleeCharge3MissTime"), P(0xebc, "meleeCharge3Time"),
            P(0xec0, "meleeChargeDelay"), P(0xec4, "meleeChargeDelayAbove"), P(0xec8, "meleeChargeFatalCloseTime"), P(0xecc, "meleeChargeFatalTime"),
            P(0xed0, "meleeChargeMissTime"), P(0xed4, "meleeChargeTime"), P(0xed8, "meleeChargeTimeAbove"), P(0xf38, "meleeQueueMeleeEarlyTime"),
            // last fire; power melee (hero melee weapons - hammer in 166 / loop 966 / out 633 = power time 1260 at +0xf18)
            P(0xd48, "lastFireTime"), P(0xf00, "meleePowerDelay"), P(0xf04, "meleePowerDelayLeft"), P(0xf08, "meleePowerInTime"), P(0xf0c, "meleePowerLoopDelay"),
            P(0xf10, "meleePowerLoopTime"), P(0xf14, "meleePowerOutTime"),
            // quick toss (frag 400 / sticky 280, BO3 0.28-0.4 s), bolt rechamber (sniper 600 = BO3's 0.6 s)
            P(0xd9c, "quickTossTime"), P(0xdb0, "rechamberBoltTime"),
            // matched on BO3's MP / CP weapons with the same names: grenade cook-off (sticky 2-2.5 s), left-hand melee (bare hands),
            // charge shot times (bow launchers; staffs / Der Eisendrache bows use the same keys in seconds)
            P(0xb7c, "cookOffHoldTime"), P(0xeec, "meleeLeftChargeFatalTime"), P(0xef0, "meleeLeftChargeTime"), P(0xef4, "meleeLeftTime"),
            P(0x108c, "chargeShotMaxTime"), P(0x1090, "chargeShotMinTime"),
            // burn (script table: burnDuration, burnDamageInterval, burnDamage; molotov 400 / 300 ms = BO3's incendiary 0.4 / 0.3 s),
            // detonate delay / time (100 / 200 = BO3's defaults; seeker mine 230 / 830 = BO3's dog bite 0.23 / 0.83), death cam
            // (script table, after ismeleeweapon), tank life time (100 = BO3's 0.1), melee assassination transitions (350 = 0.35)
            P(0xb88, "burnDamageInterval"), P(0xb8c, "burnDuration"), P(0xcd0, "detonateDelay"), P(0xcd4, "detonateTime"), P(0xccc, "deathCamTime"),
            P(0xe44, "tankLifeTime"), P(0xe98, "meleeAssassinationStateTimeTransInTime"), P(0xe9c, "meleeAssassinationStateTimeTransOutTime"),
        };

        // Tunables ints written as-is (counts / ranges / BO3 keys that are already ms)
        static readonly KeyValuePair<int, string>[] WeaponTunableInts =
        {
            P(0xb90, "burstCount"), P(0xe58, "lockOnMaxRange"), P(0x2bc, "flicker_on_power_low"), P(0xce0, "dropAmmoMax"), P(0xce4, "dropAmmoMin"), P(0xe54, "lockOnLostSightPivotTimeout"), P(0xe64, "lockOnRadius"),
            P(0xe6c, "lockOnScreenRadius"), P(0xe70, "lockOnSpeed"), P(0xee0, "meleeJukeDecelTime"), P(0xee8, "meleeJukeTime"), P(0xfc8, "shotCount"),
            P(0xb44, "auxiliaryTraceCount"), P(0xc34, "explosionCameraShakeDuration"), P(0xc38, "explosionCameraShakeRadius"), P(0xce8, "dropClipAmmoMax"), P(0xf90, "playerDamage"),
            P(0xd84, "projectileActivateDist"), P(0xd8c, "projectileSpeedForward"), P(0xd90, "projectileSpeedRelativeUp"), P(0xd94, "projectileSpeedUp"),
            // gap-free windows (2026-10-14): camera shake, chain events, clip drop min, melee from behind / power damage, lock-on
            P(0xb94, "cameraShakeDuration"), P(0xb98, "cameraShakeRadius"), P(0xb9c, "chainEventMax"), P(0xba0, "chainEventRadius"), P(0xba4, "chainEventTime"),
            P(0xcec, "dropClipAmmoMin"), P(0xd60, "meleeFromBehindDamage"), P(0xd64, "meleePowerDamage"), P(0xd68, "meleePowerDamageLeft"),
            P(0xe5c, "lockOnMaxRangeNoLineOfSight"), P(0xe60, "lockOnMinRange"), P(0xe68, "lockOnRequiredMsgSuppressAfterFireTime"), P(0xedc, "meleeJukeAccelTime"),
            P(0xe30, "shotsBeforeRechamber"), // 1 on the bolt sniper / pump shotgun, as BO3
            P(0x1084, "chargeShotMaxLevel"), // bow launchers 4 (BO3 MP / CP), as BO3's staffs 3 / elemental bows 4
            // 2026-10-14 (see the floats): box trace (bows 10, pineapple 10 / 11, trophy 4 = BO3's), burn damage (script table),
            // reduced kick bullets (4 = BO3's default), shared ammo cap (syrette 4 = BO3's), max instances (betty 2, hatchet 4),
            // multi detonation + fragment speed (script table: f54, f5c; cluster semtex 5 / 300), power level (BGB use 2 / grab 1 = BO3's), projectile kickback (64 = BO3's default), lock-on loss radius (bow 30 = BO3's),
            // additional traces offset (shock rifle 7, BO3's value), ammo count equipment
            P(0xb80, "boxTraceSize"), P(0xb84, "burnDamage"), P(0xc88, "hipGunKickReducedKickBullets"), P(0xe28, "sharedAmmoCap"),
            P(0xe94, "maxInstancesAllowed"), P(0xef8, "meleeMaxChainKills"), P(0xf54, "multiDetonation"), P(0xf5c, "multiDetonationFragmentSpeed"),
            P(0xf94, "powerLevel"), P(0xf98, "projectileKickback"), P(0xfa8, "proximityDetonation"), P(0xfd4, "slamViewAngle"),
            P(0xfe4, "splitProjectileCount"), P(0xe50, "lockOnLossRadius"), P(0xb40, "additionalTracesOffset"), P(0xb6c, "ammoCountEquipment"),
            // gadget block ints (gadgetProperties_t fields sorted by name, int and float together; frag power_init_amount 100)
            P(0x2c4, "gadget_max_hitpoints"), P(0x2f4, "power_flicker_frequency"), P(0x2f8, "power_flicker_threshold"), P(0x308, "power_init_amount"),
            P(0x324, "power_power_bonus"), P(0x334, "power_recharge_delay"), P(0x338, "power_recharge_delay_max"), P(0x35c, "power_usable_threshold"), P(0x3a0, "pulse_share_radius"),
            P(0x34c, "power_shut_off_on_death_penalty"), // code-verified: retail ShutdownOnDeath reads it before the +0x3fd flag
            P(0x344, "power_round_end_active_penalty"), // script-verified (ability_player)
            P(0x2b4, "flicker_on_damage"), P(0x2b8, "flicker_on_power_loss"), // table order = debug order (then flicker_on_power_low +0x2bc); ability_power reads 2b4 / 2b8
            // script-verified (ability_power power_consume_timer_think): sprint loss is script-table hash 0x53579acd at +0x348
            P(0x348, "power_sprint_loss"), P(0x318, "power_move_loss"),
            // rest of the gadget block (see the floats): lens times 500 (grapple 200); primed delay - code-verified, the gadget
            // state goes primed only when +0x2a8 > 0 (health regen 500, vision pulse 800); attack loss - code-verified, drained
            // on attack while active (BO4 equipment 100); shut off / turn off penalties (vision pulse 100 = BO3's)
            P(0x26c, "lensTransTimeIn"), P(0x270, "lensTransTimeOut"), P(0x2a8, "activate_with_primed_delay"), P(0x2c0, "flicker_on_whizby"),
            P(0x2d8, "blurInTime"), P(0x2dc, "blurOutTime"), P(0x2e4, "power_attack_loss"),
            P(0x30c, "power_juke_loss"), P(0x310, "power_jump_loss"), P(0x314, "power_melee_loss"),
            P(0x350, "power_shut_off_penalty"), P(0x354, "power_turn_off_penalty"),
            // pulse: duration +0x37c / max range +0x3a4 script-verified (gadget_vision_pulse gadget_pulse_duration /
            // gadget_pulse_max_range); margin 1200 = BO3's vision pulse, reveal times follow in debug order
            P(0x37c, "pulse_duration"), P(0x380, "pulse_margin"), P(0x384, "pulse_reveal_time"), P(0x388, "pulse_reveal_camo_time"),
            P(0x38c, "pulse_reveal_time_viewModel"), P(0x3a4, "pulse_max_range"),
            P(0x10ac, "stackFire"), // uint block after chargeShot*: 1 on the bow launchers / crossbows = BO3's hero_bowlauncher
        };

        // Tunables vec3s -> BO3 GDT key stem (+F/R/U, or P/Y/R for rotations): the viewmodel's position per stance. BO4 dropped
        // the debug ELF's low-ready and mantle offsets, so everything after ducked sprint sits 0x30 earlier; ducked, prone and
        // stand values checked against the Ray Gun.
        static readonly KeyValuePair<int, string>[] WeaponTunableVectors =
        {
            P(0xcc, "duckedMove"), P(0xd8, "duckedOfs"), P(0xe4, "duckedRot"), P(0xf0, "lowReadyOfs"), P(0xfc, "lowReadyRot"),
            P(0x108, "proneMove"), P(0x114, "proneOfs"), P(0x120, "proneRot"), P(0x12c, "rideOfs"), P(0x138, "rideRot"),
            P(0x144, "slideOfs"), P(0x150, "slideRot"), P(0x15c, "sprintOfs"), P(0x168, "sprintRot"), P(0x174, "standMove"), P(0x180, "standRot"), P(0x18c, "strafeMove"), P(0x198, "strafeRot"),
        };
        // Hit location damage multipliers: the tunables' first pointer -> float[21] in hit location order (BO4's Ray Gun's
        // match BO3's stock Ray Gun exactly). The 21st entry (after gun) has no BO3 key.
        static readonly string[] WeaponHitLocations =
        {
            "locNone", "locHelmet", "locHead", "locNeck", "locTorsoUpper", "locTorsoMid", "locTorsoLower",
            "locRightArmUpper", "locLeftArmUpper", "locRightArmLower", "locLeftArmLower", "locRightHand", "locLeftHand",
            "locRightLegUpper", "locLeftLegUpper", "locRightLegLower", "locLeftLegLower", "locRightFoot", "locLeftFoot", "locGun",
        };
        // Tunables flags (bytes) -> BO3 GDT key. Sorted by name like the rest, but BO4 added many flags so the drift grows
        // through the block: each placed by contrasting weapons that must / mustn't have it (snipers, grenades, launchers...),
        // or lying between two such anchors with no inserted fields.
        static readonly KeyValuePair<int, string>[] WeaponTunableFlags =
        {
            // (ammoCountClipRelative, +0x10bf, is written with the ammo counts - this loop runs after and overwrote the left-hand fix)
            P(0x10b8, "aimDownSight"), P(0x10db, "boltAction"), P(0x10e3, "clipOnly"),
            P(0x10e4, "continuousFire"), P(0x10e5, "cookOffHold"), P(0x1118, "isSniperWeapon"), P(0x1118, "holdBreathToSteady"),
            // noPartialReload: 0x1130, set on exactly the flamethrowers (BO3's only stock one is hero_flamethrower_cp) - 0x1131
            // after it is a BO4-only flag (launchers, bows, crossbows, ballistic knives, turrets, the zombies ray guns)
            P(0x1130, "noPartialReload"), P(0x113b, "projImpactExplode"), P(0x1142, "rifleBullet"), P(0x1143, "segmentedReload"),
            P(0x1149, "silenced"), P(0x114d, "specialPain"), P(0x114e, "throwBack"), P(0x116a, "crosshairColorChange"), P(0x118c, "flipKillIcon"), P(0x11f5, "timedDetonation"), P(0x11f6, "unlimitedAmmo"), P(0x1117, "isScavengable"), P(0x1183, "doGibbing"), P(0x114a, "skipBattlechatterKill"), P(0x114b, "skipBattlechatterReload"), P(0x114c, "skipLowAmmoVox"), P(0x401, "power_consume_on_ammo_use"),
            // hero weapons (inventory 6) only, between isSniperWeapon and noPartialReload in sort order (Artorias agrees)
            P(0x111f, "blocksProne"), P(0x112f, "nonStowedWeapon"),
            // launcher only, before doBlowback / doGibbing; gadget block: Artorias' slot, on for ~all non-heroes as in BO3
            P(0x117f, "doAnnihilate"),
            // matched on BO3's MP / CP / ZM weapons with the same names (flourish: syrette / bgb / perk bottles; perk bottles;
            // not droppable: bare hands / knives / zombie fists; rolling: concussion / trophy / smoke...) - gap-free in sort order
            P(0x1112, "isFlourishWeapon"), P(0x1113, "isGameplayWeapon"), P(0x1114, "isHackToolWeapon"), P(0x1115, "isHybridWeapon"), P(0x1116, "isPerkBottle"),
            P(0x11a7, "isNotDroppable"), P(0x11a8, "isReviveWeapon"), P(0x11a9, "isRollingGrenade"),
            // gadget flags, CODE-VERIFIED in the retail executable (Cordycep's BlackOps4_dump.exe, dumpbin) against the BO4 debug
            // ELF's functions: BG_PlayerGadget_UpdateGadgetState (turn off when EMP jammed +0x3e8 / held killstreak +0x3eb /
            // attack +0x3e7; with wield hold mode: stay on when EMP jammed +0x3dd / held killstreak +0x3de / offhand throw
            // +0x3e1), CanActivateGadget (can activate when EMP jammed +0x3ed, can use in vehicle +0x10e1, underwater +0x10e2),
            // InitGadgetState (+0x3f9 zero power = init empty), ShutdownOnDeath (+0x3fd reset on death if active, after the
            // +0x34c death penalty). power_gain_score_ignore_self = the other byte BO3's MP heroes pin with +0x3dd. heroVersion_2_0
            // (+0x3f5) is only read by the UI (Lua isHeroVersion_2_0) - mapped from data: on for every BO4 specialist hero.
            P(0x3e8, "turnoff_onEmpJammed"), P(0x3eb, "turnoff_onHeldKillstreak"), P(0x3e7, "turnoff_onAttack"),
            P(0x3dd, "wielded_stayOn_onEmpJammed"), P(0x3de, "wielded_stayOn_onHeldKillstreak"), P(0x3e1, "wielded_stayOn_onOffhandThrow"),
            P(0x3ed, "can_activate_whenEmpJammed"), P(0x3f9, "power_init_empty"), P(0x3fd, "power_reset_on_death_if_active"),
            // SCRIPT-VERIFIED (BO4's compiled ability scripts in Cordycep vs ate47/bo4-source's decompiled ones: the retail
            // gadget field table's hashes, in bytecode order = the source's field order): ability_power reads ignore_self +0x3f5,
            // ignore_when_active +0x3f7; ability_util's gadget_reset reads reset on class change +0x3fc, round switch +0x400,
            // team change +0x3ff; ability_player reads reset on spawn +0x3fe, round end penalty +0x344. heroVersion_2_0 = +0x3f0:
            // the last script-visible gadget flag, in its debug-registration position in the table (after the power use type).
            P(0x3f5, "power_gain_score_ignore_self"), P(0x3f0, "heroVersion_2_0"),
            P(0x3fc, "power_reset_on_class_change"), P(0x400, "power_reset_on_round_switch"), P(0x3ff, "power_reset_on_team_change"), P(0x3fe, "power_reset_on_spawn"),
            // retail script field table (54 gadget fields {hash32, kind, offset, size}): +0x3f7 is the only script-visible slot set on
            // both of BO3's ignore-when-active gadgets (combat efficiency, vision pulse)
            P(0x3f7, "power_gain_score_ignore_when_active"),
            P(0x10e1, "canUseInVehicle"), P(0x10e2, "canUseUnderWater"),
            P(0x3ef, "changeLens"), // set only on the grapple - the one weapon with non-default lens values
            // retail script field table, named by their neighbours in the debug ELF's field-name list (isPerkBottle, skipLowAmmoVox,
            // isFlourish / isHybrid / isSniper / isHackTool, unlimitedAmmo, isNotDroppable, specialPain all line up with the mapped
            // slots): ballistic knife (ballistic knives only), deploy, armor, grapple (grapples only), shown-to-enemy, killstreak, decoy
            P(0x110e, "isBallisticKnife"), P(0x10ed, "disableDeploy"), P(0x1122, "meleeIgnoresLightArmor"), P(0x1108, "ignoresLightArmor"),
            // ignoresPowerArmor is BO4's own (+0x1109, set on no weapon). +0x115D (BO4's specialist melee layout) has no BO3 key: it
            // puts the weapon in the t8_melee DLL's list instead (UpdateT8WeaponList; until 2026-11-10 it was carried in this key)
            P(0x1109, "ignoresPowerArmor"), P(0x1198, "grappleWeapon"), P(0x116f, "damageAlwaysKillsPlayer"),
            P(0x1146, "bShownEnemyEquip"), P(0x1147, "bShownEnemyExplo"), P(0x1148, "bShownRetrievable"), P(0x110f, "isCarriedKillstreakWeapon"),
            P(0x112d, "noHitMarker"), P(0x10e9, "decoy"), P(0x10d1, "altoffhand"),
            // 2026-10-14 contrast-scored on the 69 BO3 / BO4 weapons sharing names (scratchpad flagmatch.cs): each byte reproduces
            // BO3's flag on the shared weapons with at most one stray; flags whose best byte is shared with another flag are left out
            P(0x10ea, "destroyableByTrophySystem"), P(0x1160, "waterMovement"), P(0x11c8, "offhandHoldIsCancelable"), P(0x11e7, "rotate"),
            P(0x1158, "useAsMelee"), P(0x1119, "isStun"), P(0x1111, "isFlash"), P(0x1107, "ignoresFlakJacket"), P(0x10f9, "doHackedStats"),
            P(0x10fb, "dropGrenadeOnDeath"), P(0x11ae, "isValuable"), P(0x111c, "keepRolling"), P(0x11f2, "spinMinigunOnADS"),
            P(0x1167, "chargeShotFireWhenQueueReachesMax"), P(0x11d5, "perpendicularBounceUpOnly"), P(0x1120, "magicMissileTrail"),
            P(0x10f3, "bDisallowAtMatchStart"), P(0x113e, "sentientImpactExplode"), P(0x1157, "useAntiLagRewind"), P(0x1100, "explodeOnGround"),
            P(0x11d2, "anyPlayerCanRetrieve"), P(0x11bd, "meleeWithLeftHand") /* not 0x116b (only bare_hands_mp; retail's 3-hit melee combo): retail PM_WeaponGetFireButton puts the left hand on ADS for 0x11bd, as debug's does for meleeWithLeftHand; set on BO4's specialists incl. gravity spikes = BO3's hero_gravityspikes_melee_zm 1 (2026-11-08) */, P(0x119e, "hideBallisticPrediction"),
            // ties between same-pattern bytes broken by the sorted window between mapped neighbours (scratchpad flagwin.cs; pairs
            // also matched across _t8 names, 149 weapons): ADS (10b5 adsFire.. before aimDownSight 10b8), alt weapon (dual optics),
            // bow launcher flags each in their own window, shared ammo after rotate
            // (applySpinPitch was +0x10c0: BO3's own entries of the 7 weapons both games have - pistol_standard_mp, bare_hands_mp,
            // knife_loadout_mp... in source_data\*weapon_assets.gdt - all have 1, that byte is 0 on all 7; 13 bytes fit, so it's
            // left to the template until one is pinned, 2026-11-03)
            P(0x10b6, "adsProneMove"), P(0x10b7, "adsSwayViewInsteadOfGun"),
            P(0x10d4, "altWeaponAdsOnly"), P(0x10d5, "altWeaponDisableSwitching"), P(0x11e8, "sharedAmmo"),
            P(0x10eb, "dieOnRespawn"), P(0x10f4, "disallowMeleeChargeInAir"), P(0x10f6, "doDamageFeedback"), P(0x10fa, "doStun"),
            P(0x1102, "forceBounce"), P(0x110b, "bImpactDamageOnlyActorsAndPlayers"), P(0x111b, "keepCrosshairWhenADS"),
            P(0x1125, "meleeServerResponse"), P(0x112a, "noCrumpleMissile"), P(0x1132, "noQuickDropWhenEmpty"), P(0x114f, "throwLeftHanded"),
            P(0x1159, "useAsMeleeLunge"), P(0x1164, "cancelAutoHolsterWhenEmpty"), P(0x118b, "firingCancelsSlide"), P(0x1195, "fuseStartsOnImpact"),
            P(0x11f3, "stopTrailWhenStationary"), P(0x11f4, "suppressAmmoReserveDisplay"),
            // by meaning (no BO3 positive among the shared weapons): the byte's weapons are exactly what the name says, inside its
            // sorted window (scratchpad boolsets.cs) - EMP grenades, supply drop / AI tank / IR strobe markers, planted equipment
            // (claymore, turrets), impaling bolts (impaler crossbow, blade, acid blundergat), fire grenades' explosion normal up,
            // the katana's juke, non-bouncing projectiles (grapple, shock rifle, blade), no raise / drop (parachute, downed),
            // killstreak flags (scavenger / syrette = BO3's notKillstreak; ac130 / remote missile / strafe run), gravity slam
            // blowback, melee gibbing (demo hammer, blade), rechamber while ADS (most guns, as BO3's default)
            P(0x1110, "isEmp"), P(0x111a, "isSupplyDropWeapon"), P(0x11d6, "plantable"), P(0x11da, "projImpales"),
            P(0x11d9, "projExplosionEffectForceNormalUp"), P(0x1124, "meleeJuke"), P(0x1128, "noBounce"), P(0x112b, "noDropsOrRaises"),
            P(0x1133, "noThirdPersonDropsOrRaises"), P(0x1134, "notKillstreak"), P(0x113f, "rechamberWhileAds"), P(0x1182, "doBlowback"),
            P(0x1184, "doGibbingOnMelee"), P(0x110a, "ignoreTeamKills"), P(0x110d, "isAIKillstreakDamage"),
            // 2026-10-14 CODE CO-OCCURRENCE (scratchpad codematch.cs: debug ELF functions vs retail .pdata functions, fields
            // profiled by the known fields they're read with, inside their sorted-order window; ~95% on held-out known
            // offsets) + values: slam = gravity spikes / slam / hammer, as power melee = hammer + katana (right), left =
            // spikes; box trace = trophy / jammer / bows; armor piercing = killstreak turrets; cool while firing = AMWS;
            // ADS-only fire (BO3 key adsFire = debug adsFireOnly) = launcher; hold to throw / no hold delay = held gadgets;
            // melee charge off on power melee = spikes / chakram / scepter; keep empty clip-only = bare hands / knives.
            // Zero on every BO4 weapon (unverifiable by value): disableCamoOnFire, noADSAutoReload, isTacticalInsertion,
            // isHoldUseGrenade, isLaserSensor, bNoCollidePlayer.
            P(0x10b0, "activatesSlam"), P(0x10b3, "activatesSlamAsPowerMelee"), P(0x10b2, "activatesSlamAsPowerMeleeLeft"),
            P(0x10dc, "bBoxTrace"), P(0x10dd, "bBoxTraceAgainstPlayersAI"), P(0x10c4, "armorPiercing"), P(0x1169, "coolWhileFiring"),
            P(0x10b5, "adsFire"), P(0x11a2, "holdButtonToThrow"), P(0x112e, "noholddelayallowed"), P(0x10f5, "disallowMeleeChargeOnPowerMelee"),
            P(0x1187, "dontTakeClipOnlyWeaponIfEmpty"), P(0x10bd, "allowWhileTraversing"), P(0x11c5, "noAdsWhenMagEmpty"),
            P(0x10ec, "disableCamoOnFire"), P(0x1126, "noADSAutoReload"), P(0x11ab, "isTacticalInsertion"), P(0x11a5, "isHoldUseGrenade"),
            P(0x11a6, "isLaserSensor"), P(0x1129, "bNoCollidePlayer"),
            // 2026-11-04: bUseAsMeleePowerLoop follows bUseAsMelee / bUseAsMeleeLunge in the debug struct and the sorted
            // tunables (0x1158 / 0x1159); 0x115a is set on exactly the six hero_scepter weapons of 656 loaded. Unset, BO3 plays
            // the scepter's fire as a plain melee swing; BO3's own glaive (hold fire = power-melee slashes) has it 1
            P(0x115a, "useAsMeleePowerLoop"),
        };
        // Floats in the weapon asset itself (not the tunables), in debug order: viewmodel left hand IK, stow, weapon rest,
        // ADS overlay. ICR-7's IK / rest values equal BO3's ar_standard_zm exactly.
        static readonly KeyValuePair<int, string>[] WeaponAssetFloats =
        {
            P(0x1058, "stowedModelOffsetsF"), P(0x105c, "stowedModelOffsetsR"), P(0x1060, "stowedModelOffsetsU"),
            P(0x1064, "stowedModelOffsetsPitch"), P(0x1068, "stowedModelOffsetsYaw"), P(0x106c, "stowedModelOffsetsRoll"),
            P(0x10c4, "ikLeftHandOffsetF"), P(0x10c8, "ikLeftHandOffsetR"), P(0x10cc, "ikLeftHandOffsetU"),
            P(0x10d0, "ikLeftHandRotationP"), P(0x10d4, "ikLeftHandRotationY"), P(0x10d8, "ikLeftHandRotationR"),
            P(0x10dc, "ikLeftHandProneOffsetF"), P(0x10e0, "ikLeftHandProneOffsetR"), P(0x10e4, "ikLeftHandProneOffsetU"),
            P(0x10e8, "ikLeftHandProneRotationP"), P(0x10ec, "ikLeftHandProneRotationY"), P(0x10f0, "ikLeftHandProneRotationR"),
            P(0x12f8, "adsOverlayWidth"), P(0x12fc, "adsOverlayHeight"), P(0x1300, "adsOverlayAlphaScale"),
            P(0x130c, "weaponRestPitch"), P(0x1310, "weaponRestYaw"), P(0x1314, "weaponRestRoll"),
            P(0x1324, "weaponRestLookingUpPitch"), P(0x1328, "weaponRestLookingUpYaw"), P(0x132c, "weaponRestLookingUpRoll"),
            P(0x1330, "weaponRestLookingDownPitch"), P(0x1334, "weaponRestLookingDownYaw"), P(0x1338, "weaponRestLookingDownRoll"),
            // left hand IK idle pos (before the offset) / UI viewer offset + rotation (after the prone rotation), debug order; head
            // objective height (script table, default 20 = BO3's)
            P(0x10b8, "ikLeftHandIdlePosF"), P(0x10bc, "ikLeftHandIdlePosR"), P(0x10c0, "ikLeftHandIdlePosU"),
            P(0x10f4, "ikLeftHandUiViewerOffsetF"), P(0x10f8, "ikLeftHandUiViewerOffsetR"), P(0x10fc, "ikLeftHandUiViewerOffsetU"),
            P(0x1100, "ikLeftHandUiViewerRotationP"), P(0x1104, "ikLeftHandUiViewerRotationY"), P(0x1108, "ikLeftHandUiViewerRotationR"),
            P(0x1304, "weaponHeadObjectiveHeight"),
        };
        static KeyValuePair<int, string> P(int o, string k) { return new KeyValuePair<int, string>(o, k); }

        sealed class WeaponTemplate { public string Name, Gdf; public List<KeyValuePair<string, string>> Fields; }

        static List<WeaponTemplate> weaponTemplates;

        static List<WeaponTemplate> WeaponTemplates
        {
            get
            {
                if (weaponTemplates != null) return weaponTemplates;
                var list = new List<WeaponTemplate>();
                try
                {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries", "bo3_weapon_templates.gdt");
                    string text = File.ReadAllText(path);
                    foreach (Match m in Regex.Matches(text, "\"(\\w+)\" \\( \"(\\w+)\\.gdf\" \\)\\s*\\{(.*?)\\n\\s*\\}", RegexOptions.Singleline))
                    {
                        var t = new WeaponTemplate { Name = m.Groups[1].Value, Gdf = m.Groups[2].Value, Fields = new List<KeyValuePair<string, string>>() };
                        foreach (Match f in Regex.Matches(m.Groups[3].Value, "\"(\\w+)\" \"([^\"]*)\""))
                            t.Fields.Add(new KeyValuePair<string, string>(f.Groups[1].Value, f.Groups[2].Value));
                        list.Add(t);
                    }
                }
                catch (Exception) { }
                weaponTemplates = list;
                return list;
            }
        }

        HashSet<long> modelHeaders, xanimHeaders, weaponHeaders, attachmentUniqueHeaders;

        // ---- joints a gun view model is exported with, beyond its own: a weapon's view mag slot (+0xb08) with no tag whose
        // mag shares no joint with the gun - BO4 rides the mag on its own root joint (tag_clip), which the reload anims move
        // (the AR Accurate: tag_clip rests on the gun's root, drops 26" away mid-reload). BO3 pins an attached model's root
        // to its attach point, so the gun gets that joint (at its root, as the anims start) and the mag slot is tagged with it
        // (2026-11-03: the AR's mag stayed in the gun on reloads; the Cordite's gun has its own tag_clip)
        // Where it sits: BO4's view mag slot offset / rotation (+0xb18 / +0xb20, base entry). BO4 rests the mag's root there and
        // the reloads' tag_clip keys are offsets from that rest, turning the mag about it. Added at the gun's root with the
        // offset left on the slot, every turn swung the mag about the gun's root: the MP40's (11.8" out, turned ~120°) left
        // the hand mid-reload (user, 2026-11-23). Fitted from the anims - the pivot that keeps tag_clip still in the left hand
        // while held - it is the slot offset: MP40 11.79 / 0 / 0.18 (slot 11.8 / 0 / 0.185), AR Accurate 5.38 / 0.11 / 3.49
        // (slot 5.506 / 0 / 3.536)
        sealed class ExtraJoint { public string Name; public double[] Offset, Rotation; }
        Dictionary<long, List<ExtraJoint>> gunExtraJoints;
        readonly object gunExtraLock = new object();

        /// <summary>A weapon's view mag slot (+0xb08) offset and rotation (base entry; zero when unset).</summary>
        public void ViewMagPlacement(long weapon, out double[] offset, out double[] rotation)
        {
            offset = new double[3]; rotation = new double[3];
            var b = Read(weapon, WeaponSize);
            for (int k = 0; k < 2; k++)
            {
                long p = b.Ptr(0xb08 + 0x10 + k * 8);
                if (!Plausible(p)) continue;
                var v = Read(p, 12);
                for (int c = 0; c < 3; c++) { float x = v.Float(c * 4); (k == 0 ? offset : rotation)[c] = float.IsNaN(x) || Math.Abs(x) > 1000 ? 0 : x; }
            }
        }

        /// <summary>Where a GunExtraJoints joint sits relative to the gun's root (BO4's mag slot placement).</summary>
        public bool GunExtraJointPlacement(long gunModel, string joint, out double[] offset, out double[] rotation)
        {
            GunExtraJoints(gunModel);
            List<ExtraJoint> l; offset = new double[3]; rotation = new double[3];
            lock (gunExtraLock)
            {
                if (!gunExtraJoints.TryGetValue(gunModel, out l)) return false;
                var e = l.FirstOrDefault(j => string.Equals(j.Name, joint, StringComparison.OrdinalIgnoreCase));
                if (e == null) return false;
                offset = (double[])e.Offset.Clone(); rotation = (double[])e.Rotation.Clone();
                return true;
            }
        }

        public List<string> GunExtraJoints(long gunModel)
        {
            lock (gunExtraLock)
            {
                if (gunExtraJoints == null)
                {
                    gunExtraJoints = new Dictionary<long, List<ExtraJoint>>();
                    Func<long, List<string>> names = h => { try { return ReadModelBones(h).Select(b => b.Name).ToList(); } catch (Exception) { return new List<string>(); } };
                    foreach (long w in WeaponHeaders)
                        try
                        {
                            var b = Read(w, WeaponSize);
                            long gun = FirstModel(b, 0xa70), mag = FirstModel(b, 0xb08);
                            if (!IsModel(gun) || !IsModel(mag) || mag == gun || AuTag(b.Ptr(0xb08 + 8)).Length > 0) continue;
                            if (Read(gun, XModelSize).UShort(0x144) > 0) continue; // cosmetic bones: AddGunExtraJoints can't add one
                            var gj = names(gun); var mj = names(mag);
                            // the mag's ROOT on the gun = nothing to add. Sharing only a child joint isn't enough: the MP40's mag is
                            // tag_clip > tag_bullet_animate and its gun has tag_bullet_animate but no tag_clip (2026-11-22)
                            if (mj.Count == 0 || gj.Contains(mj[0])) continue;
                            List<ExtraJoint> l;
                            if (!gunExtraJoints.TryGetValue(gun, out l)) gunExtraJoints[gun] = l = new List<ExtraJoint>();
                            if (l.Any(j => j.Name == mj[0])) continue; // weapons sharing the gun: the first one's place (the rest keep the difference on their slot)
                            double[] off, rot; ViewMagPlacement(w, out off, out rot);
                            l.Add(new ExtraJoint { Name = mj[0], Offset = off, Rotation = rot });
                        }
                        catch (Exception) { }
                }
                List<ExtraJoint> r;
                return gunExtraJoints.TryGetValue(gunModel, out r) ? r.Select(j => j.Name).ToList() : new List<string>();
            }
        }

        /// <summary>Adds the GunExtraJoints to a model about to be written (each at BO4's mag slot placement from the root bone,
        /// parented to it). Only models with no cosmetic bones - those come last, and a joint before them would move their
        /// weight indices.</summary>
        public void AddGunExtraJoints(ModelData md, long header)
        {
            if (md == null || md.Bones.Count == 0 || md.CosmeticCount > 0) return;
            foreach (string j in GunExtraJoints(header))
            {
                if (md.Bones.Any(b => string.Equals(b.Name, j, StringComparison.OrdinalIgnoreCase))) continue;
                var root = md.Bones[0];
                double[] off, rot; GunExtraJointPlacement(header, j, out off, out rot);
                md.Bones.Add(new ModelBone { Name = j, Parent = 0, Pos = Add3(root.Pos, QRotate(root.Rot, off)), Rot = QMul(root.Rot, AnglesQuat(rot)) });
                md.Notes.Add(j + " added for the weapon's view mag to ride on (BO4 moves the mag's own root), at its slot offset " + string.Join(" / ", off.Select(v => F((float)v))));
            }
        }

        static double[] Add3(double[] a, double[] b) { return new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] }; }

        /// <summary>The loaded XModel (pool 4) and XAnim (pool 3) headers - weapons check their model / anim pointers against them.
        /// The weapon (20) and attachment unique (28) headers let a camo table find whose models its materials are on.</summary>
        public void SetWeaponAssetHeaders(IEnumerable<long> models, IEnumerable<long> anims, IEnumerable<long> weapons = null, IEnumerable<long> attachmentUniques = null)
        {
            modelHeaders = new HashSet<long>(models);
            xanimHeaders = new HashSet<long>(anims);
            weaponHeaders = weapons != null ? new HashSet<long>(weapons) : null;
            attachmentUniqueHeaders = attachmentUniques != null ? new HashSet<long>(attachmentUniques) : null;
            lock (weaponIndexLock) { weaponIndex = null; familyFolders = null; } // what weapons borrow from each other: rebuilt for this load
            modelPairsBuilt = false; ModelPairFolder.Clear();
        }

        // ---- weapon icons: the HUD / kill / gadget / d-pad icons a weapon GDT names are BO4 images, and BO3's weapon icon
        // keys are image assets too (deffiles\*weapon.awi: AssetCombo "image") - so each gets a 2D image entry
        // (source_data\t8_weapon_icons.gdt, shared by every weapon) and its PNG (texture_assets\black_ops_4)
        public const string WeaponIconGdtName = "t8_weapon_icons.gdt";

        // icon image name -> GfxImage, for the image keys the weapon GDT fills (reticles are only used when BO3 has them)
        Dictionary<string, long> WeaponIconImages(long header)
        {
            var w = Read(header, WeaponSize);
            var d = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var im in WeaponImages)
            {
                if (im.Value.StartsWith("reticle")) continue;
                long p = w.Ptr(im.Key);
                if (!Plausible(p)) continue;
                string n = N(Read(p, 0x28).Hash(0x20));
                if (!n.StartsWith("hash_") && !d.ContainsKey(n)) d[n] = p;
            }
            return d;
        }

        /// <summary>The weapon's icon PNGs.</summary>
        public List<ImageJob> WeaponIconJobs(long header, List<string> skipped)
        {
            var jobs = new List<ImageJob>();
            foreach (var img in WeaponIconImages(header))
            {
                var job = ImageJobFor(img.Value, img.Key);
                if (job != null) { job.Normal = false; jobs.Add(job); } else skipped.Add(img.Key + " (weapon icon not loaded)");
            }
            return jobs;
        }

        /// <summary>BO3 2D image entries for the weapon's icons (named as the weapon GDT references them).</summary>
        public string WeaponIconGdt(long header)
        {
            var sb = new StringBuilder(GdtOpen());
            foreach (var img in WeaponIconImages(header))
            {
                string image = GdtImageName(img.Key);
                GdtEntry(sb, image, "image", TwoDImageFields(image));
            }
            sb.Append(GdtClose());
            return sb.ToString();
        }

        bool IsModel(long p) { return p != 0 && (modelHeaders == null ? Plausible(p) : modelHeaders.Contains(p)); }
        bool IsXAnim(long p) { return p != 0 && (xanimHeaders == null ? Plausible(p) : xanimHeaders.Contains(p)); }
        static bool Plausible(long p) { return p > 0x10000000000L && p < 0x7FF000000000L; }

        /// <summary>A weapon and the facts the BO3 export is built from.</summary>
        sealed class WeaponInfo
        {
            public Block W, T; public bool HasT;
            public string Name, Stem, Gdf, WeaponType, WeaponClass, FireType, InventoryType;
            public bool Script; // BO4 weapType 9: no engine bullet (see WeapTypes)
            public bool Bo4MeleeLayout; // BO4 +0x115D: specialist melee layout (LT+RT = plain melee, melee button = left power melee)
            public string FireVariantOpts = ""; // BO4 fire anim variants the t8_melee DLL alternates ("fire ads swim swimads"; see FireVariants)
            public bool AltOnAds; // BO4 bAltWeaponOnADS (tunables +0x10D6): holding ADS swaps to the alt weapon (Spectral Shield, Reaper Scythe)
            public Dictionary<string, string> FireVariantAnims = new Dictionary<string, string>(); // BO3 left-hand key -> BO4 variant anim
            public int Type, Class, Fire, Inventory;
            public string ViewModel, WorldModel, ViewMag, WorldMag;
            public List<string> Models = new List<string>();
        }

        string HashName(Block b, int o) { long h = b.Hash(o); return h == 0 ? "" : N(h); }

        // BO3 zombies weapon entries end in _zm (the game adds the session suffix to the names scripts and other weapons use)
        // a weapon entry keeps its BO4 name, suffix and all (smg_capacity_t8_zm, smg_capacity_t8_upgraded_zm, _mp stays _mp -
        // the user's call); only folders / the animated model drop it (WeaponFolderName)
        public static string Bo3WeaponName(string bo4)
        {
            string mode = Regex.Match(bo4 ?? "", "_(mp|wz|cp|zm)$").Value;
            return mode.Length == 0 ? Bo3WeaponRef(bo4) : Bo3WeaponRef(bo4) + mode;
        }
        // BO4 weapons named like one of BO3's own get _t8 after the shared part (user, 2026-11-03): ray_gun_zm -> ray_gun_t8_zm,
        // ray_gun_upgraded_zm -> ray_gun_t8_upgraded_zm, and every reference to them (parent, ammo / clip, derived-from)
        static readonly Dictionary<string, string> Bo3NameClashes = new Dictionary<string, string> { { "ray_gun", "ray_gun_t8" } };
        static string Bo3WeaponRef(string bo4)
        {
            string s = Regex.Replace(bo4 ?? "", "_(mp|wz|cp|zm)$", "");
            foreach (var c in Bo3NameClashes)
                if (s == c.Key || s == c.Key + "_upgraded") return c.Value + s.Substring(c.Key.Length);
            return s;
        }
        /// <summary>A weapon's export folder (models, anims, animated model): its name without the mode suffix - smg_capacity_t8_zm -> smg_capacity_t8.</summary>
        public static string WeaponFolderName(string bo4) { return Bo3WeaponRef(bo4); }

        // names the hash lists don't have, the way Greyhound / HydraX exports name them (ximage_, xmaterial_...)
        // ...was xmodel_ / xanim_ / ximage_; now the exporter's own name for them (its model / anim / image exports write hash_<hash>),
        // so a weapon finds the assets this exporter wrote (Ray Gun Mk2y's two unnamed anims: link errors, 2026-11-10)
        static string Bo3Unnamed(string name, string kind) { return name; }

        /// <summary>
        /// The BO3 name an anim is exported and referenced under. The Ray Gun Mk2's own anims (vm_zom_raygun_mk2_*) clash with BO3's
        /// Mk2 anims of the same names, so they get _t8; its prototype ones (vm_zom_raygun_prototype_*) don't clash and keep theirs
        /// (user, 2026-11-10 - for this weapon only).
        /// </summary>
        public static string Bo3AnimName(string name)
        {
            if (name != null && name.StartsWith("vm_zom_raygun_mk2", StringComparison.OrdinalIgnoreCase)
                && name.IndexOf("prototype", StringComparison.OrdinalIgnoreCase) < 0 && !name.EndsWith("_t8", StringComparison.OrdinalIgnoreCase)) return name + "_t8";
            return name; // a weapon's reference: the GDT pass makes it _t8 when that anim is exported as _t8 (Bo3ClashRenamed)
        }

        /// <summary>The name an anim is exported under: Bo3AnimName, and _t8 when BO3's fast files have an anim of that name (2026-11-19).</summary>
        public static string Bo3AnimEntryName(string name)
        {
            string n = Bo3AnimName(name);
            return n == name ? Bo3ClashName("xanim", name) : n;
        }

        static string WeaponStem(string name)
        {
            string s = Regex.Replace(name, "(_upgraded)?(_zm|_mp|_wz|_cp)?$", "");
            return s.Replace("_t8", "");
        }

        // BO4 weapon models aren't in the public hash lists; their names follow wpn_t8_[loot_]<weapon>[_part]_view / _world
        string WeaponModelName(long ptr, string stem)
        {
            long hash = Read(ptr, 8).Hash(0);
            string known;
            if (dict.TryGet(hash, out known)) return known;
            var stems = new List<string> { stem };
            foreach (var cut in new[] { "_dw", "_lh", "_rh" }) if (stem.EndsWith(cut)) stems.Add(stem.Substring(0, stem.Length - cut.Length));
            foreach (var pre in new[] { "wpn_t8_loot_", "wpn_t8_", "wpn_t8_zm_", "wpn_t8_eqp_", "wpn_t8_zmb_", "wpn_t7_loot_", "wpn_t7_", "wpn_t7_zmb_" })
                foreach (var st in stems)
                    foreach (var part in new[] { "", "_mag", "_mk2", "_mk2_mag", "_dw", "_lh", "_projectile", "_clip" })
                        foreach (var suf in new[] { "_view", "_world", "" })
                            if (dict.TryMatch(hash, pre + st + part + suf)) return pre + st + part + suf;
            return N(hash);
        }

        // a weapon model array's models: its loot variants (the Cordite's 4: base, base, sig_02, mk2), up to the first slot
        // that isn't a loaded model. The arrays are short and many fields point into shared zero padding, so reading a fixed
        // count runs on into the next weapon's arrays (the Cordite's reached the tac rifle mid-burst's mags and scopes).
        List<long> ModelRun(long array)
        {
            var list = new List<long>();
            if (!Plausible(array)) return list;
            var arr = Read(array, 16 * 8);
            for (int k = 0; k < 16; k++) { long q = arr.Ptr(k * 8); if (!IsModel(q)) break; list.Add(q); }
            return list;
        }
        // first model of a model array (the base model; later entries are loot variants)
        long FirstModel(Block w, int field)
        {
            long p = w.Ptr(field);
            if (!Plausible(p)) return 0;
            long q = Read(p, 8).Ptr(0);
            return IsModel(q) ? q : 0;
        }

        // ------------------------------------------------------------------ the t8_melee DLL's weapon list
        // BO4 behaviours BO3's GDT has no key for are done by the t8_melee DLL, for the weapons this list names (by BO3 weapon
        // name, one section per behaviour). It sits next to the DLL in the map's zone folder: the export writes it to
        // <export root>\t8_melee\zone\t8_weapons.txt. Each export updates its own weapons' lines and keeps everyone else's
        // (user's call 2026-11-10: a name list, not a GDT key - the scepter's ignoresPowerArmor switch moved here).
        public const string T8WeaponListFile = "t8_weapons.txt";
        static readonly string[] T8WeaponSections = { "bo4_melee_layout", "script_weapon", "fire_variants", "alt_on_ads" };
        const int FireVariantSection = 2; // its lines are "<weapon> <what alternates>", not a bare name

        /// <summary>Updates the t8_melee DLL's weapon list for these weapons; returns a summary for the status line ("" when the
        /// list doesn't need to exist).</summary>
        public string UpdateT8WeaponList(string root, IEnumerable<long> weaponHeaders)
        {
            var flags = new Dictionary<string, bool[]>(StringComparer.OrdinalIgnoreCase);
            var variants = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (long h in weaponHeaders)
            {
                WeaponInfo i;
                try { i = ReadWeapon(h); } catch (Exception) { continue; }
                string bo3 = Bo3WeaponName(i.Name);
                flags[bo3] = new[] { i.Bo4MeleeLayout, i.Script, i.FireVariantOpts.Length > 0, i.AltOnAds };
                variants[bo3] = i.FireVariantOpts;
            }
            string path = Path.Combine(root, "t8_melee", "zone", T8WeaponListFile);
            if (flags.Count == 0 || (!File.Exists(path) && !flags.Values.Any(f => f.Any(b => b)))) return "";
            var sets = T8WeaponSections.ToDictionary(s => s, s => new SortedSet<string>(StringComparer.OrdinalIgnoreCase));
            if (File.Exists(path))
            {
                string section = null;
                foreach (var raw in File.ReadAllLines(path))
                {
                    string l = raw.Trim();
                    if (l.Length == 0 || l.StartsWith("#")) continue;
                    if (l.StartsWith("[") && l.EndsWith("]")) { section = l.Substring(1, l.Length - 2).Trim(); if (!sets.ContainsKey(section)) sets[section] = new SortedSet<string>(StringComparer.OrdinalIgnoreCase); continue; }
                    if (section != null) sets[section].Add(l);
                }
            }
            foreach (var kv in flags)
                for (int k = 0; k < T8WeaponSections.Length; k++)
                {
                    var set = sets[T8WeaponSections[k]];
                    if (k == FireVariantSection)
                    {
                        // a weapon's line starts with its name: drop the old one, write the current one
                        set.RemoveWhere(l => l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)[0].Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                        if (kv.Value[k]) set.Add(kv.Key + " " + variants[kv.Key]);
                    }
                    else if (kv.Value[k]) set.Add(kv.Key); else set.Remove(kv.Key);
                }
            var sb = new StringBuilder();
            sb.AppendLine("# t8_melee DLL weapon list - written by Black Ops 4 Asset Exporter (each export updates its own weapons).");
            sb.AppendLine("# Copy it next to t8_melee.dll (usermaps\\<map>\\zone). One BO3 weapon name per line, under the BO4 behaviour it gets:");
            sb.AppendLine("#   [bo4_melee_layout] BO4's specialist melee layout: both triggers = plain melee, the melee button = left power melee (BO4 +0x115D)");
            sb.AppendLine("#   [script_weapon]    BO4 script weapon (weapType 9): the engine fires no bullet, the weapon's script does it all");
            sb.AppendLine("#   [fire_variants]    BO4 fire anim variants: every other shot plays the second anim, which the DLL puts in the left-hand");
            sb.AppendLine("#                      fire / swim fire slot. After the name: fire:<xanim> swim:<xanim>, plus ads / swimads when ADS fire");
            sb.AppendLine("#                      alternates too. Each xanim needs a zone line (xanim,<name>).");
            sb.AppendLine("#   [alt_on_ads]       BO4's \"alt weapon on ADS\" (+0x10D6): holding ADS swaps to the weapon's alt (Spectral Shield, Reaper Scythe)");
            foreach (var kv in sets)
            {
                sb.AppendLine();
                sb.AppendLine("[" + kv.Key + "]");
                foreach (var n in kv.Value) sb.AppendLine(n);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));
            return ", t8_melee\\zone\\" + T8WeaponListFile + ": " + string.Join(", ", T8WeaponSections.Select(s => sets[s].Count + " " + s));
        }

        WeaponInfo ReadWeapon(long header)
        {
            var i = new WeaponInfo();
            i.W = Read(header, WeaponSize);
            i.Name = N(i.W.Hash(0));
            long tun = i.W.Ptr(0xa58);
            i.HasT = Plausible(tun); if (i.HasT) i.T = Read(tun, WeaponTunablesSize);
            string mi = HashName(i.W, 0x10);
            i.Stem = WeaponStem(mi.Length > 0 && !mi.StartsWith("hash_") ? mi : i.Name);
            i.Type = i.HasT ? i.T.Int(0x5c0) : 0; i.Class = i.HasT ? i.T.Int(0x580) : 0;
            i.Fire = i.HasT ? i.T.Int(0x588) : 0; i.Inventory = i.HasT ? i.T.Int(0x58c) : 0;
            // BO3 dual wield: the right-hand weapon is a normal bullet / projectile weapon naming its partner in DualWieldWeapon;
            // only the left-hand one (BO4 inventory DWLEFTHAND) is a dualwield* GDF
            bool dual = i.Inventory == 5;

            // BO3 GDF from BO4's weapon type
            switch (i.Type)
            {
                case 1: case 6: i.Gdf = "grenadeweapon"; break;                                   // grenade, mine
                case 2: case 5: i.Gdf = dual ? "dualwieldprojectileweapon" : "projectileweapon"; break; // projectile, bomb
                case 4: i.Gdf = "gasweapon"; break;
                case 7: // melee: the knife slot is BO3's meleeweapon; primary / specialist melee weapons are bulletweapons like BO3's swords
                    i.Gdf = i.Inventory == 4 || Regex.IsMatch(i.Name, "^(knife|melee_|bowie)") ? "meleeweapon" : "bulletweapon"; break;
                default: i.Gdf = dual ? "dualwieldweapon" : "bulletweapon"; break;               // bullet, binoculars, riotshield
            }
            i.WeaponType = i.Type >= 0 && i.Type < WeapTypes.Length ? WeapTypes[i.Type] : "bullet";
            i.Script = i.WeaponType == "script";
            i.Bo4MeleeLayout = i.HasT && i.T.Byte(0x115d) != 0; // research\bo4_melee_inputs.md
            // bAltWeaponOnADS (research\bo4_melee_inputs.md "Spectral Shield controls"); the alt-mode weapon itself (inventory 3) has
            // it too, but the swap is driven from the weapon the player holds - only that one is listed
            i.AltOnAds = i.HasT && i.T.Byte(0x10d6) != 0 && i.Inventory != 3;
            if (i.Script) i.WeaponType = "bullet"; // BO3's nearest - see WeapTypes
            if (i.Gdf == "projectileweapon" || i.Gdf == "dualwieldprojectileweapon") i.WeaponType = i.Type == 5 ? "bomb" : "projectile";
            if (i.Gdf == "grenadeweapon") i.WeaponType = "grenade";
            i.WeaponClass = Allowed(Bo3WeaponClasses, i.Gdf, i.Class >= 0 && i.Class < WeapClasses.Length ? WeapClasses[i.Class] : "rifle");
            i.FireType = Allowed(Bo3WeaponFireTypes, i.Gdf, i.Fire >= 0 && i.Fire < WeapFireTypes.Length ? WeapFireTypes[i.Fire] : "Full Auto");
            string inv = i.Inventory >= 0 && i.Inventory < WeapInventoryTypes.Length ? WeapInventoryTypes[i.Inventory] : "primary";
            if (i.Inventory == 6 && i.Name.StartsWith("gadget_")) inv = "gadget";
            i.InventoryType = Allowed(Bo3WeaponInventoryTypes, i.Gdf, inv);
            FireVariants(i);

            long v = FirstModel(i.W, 0xa70), wm = FirstModel(i.W, 0xcc8);
            if (v != 0) i.ViewModel = WeaponModelName(v, i.Stem);
            if (wm != 0) i.WorldModel = WeaponModelName(wm, i.Stem);
            // every model the weapon's model tables reach (mags, loot variants, attachments)
            var seen = new HashSet<long>();
            foreach (var range in new[] { new[] { 0xa70, 0xbc8 }, new[] { 0xcc0, 0xd20 } })
                for (int f = range[0]; f < range[1]; f += 8)
                {
                    long p = i.W.Ptr(f);
                    if (!Plausible(p)) continue;
                    foreach (long q in ModelRun(p)) if (seen.Add(q)) i.Models.Add(WeaponModelName(q, i.Stem));
                }
            long proj = i.W.Ptr(0xec8);
            if (IsModel(proj) && seen.Add(proj)) i.Models.Add(WeaponModelName(proj, i.Stem));
            foreach (int f in new[] { 0xed0, 0x1428, 0x1430, 0x1470, 0x1478, 0x14b8, 0x14c0 }) // enemy projectile, shield damage states
            {
                long q = i.W.Ptr(f);
                if (IsModel(q) && seen.Add(q)) i.Models.Add(WeaponModelName(q, i.Stem));
            }
            if (i.ViewModel != null && i.ViewModel.EndsWith("_view"))
            {
                string mag = i.ViewModel.Substring(0, i.ViewModel.Length - 5) + "_mag";
                if (i.Models.Contains(mag + "_view")) i.ViewMag = mag + "_view";
                if (i.Models.Contains(mag + "_world")) i.WorldMag = mag + "_world";
            }
            return i;
        }

        // BO4 anim variants (retail only - the debug build predates them; research\bo4_fire_variants.md). Weapon +0x1370 = variant
        // count, +0x1374 = which anims use them. Retail BO4 (BlackOps4_dump 0x4224020) adds playerState +0x101C % count to the slot
        // BG_MapWeaponAnimStateToAnimIndex returns: fire / ADS fire / swim fire / swim ADS fire (slots 135, 254, 278, 282) when the
        // mode is 2, 3 or 4; idle / hold fire / melee / raise / drop when it's 1, 2 or 4. +0x101C goes up by one each shot, wrapping
        // at the count (capped at 4) - the Reaper Scythe (count 2, mode 3) fires R, L, R, L.
        // BO3 has one slot per anim and no variants. For count 2 the second fire variant goes in the left-hand slot of the same anim
        // (fireAnimLeft / swimCombatFireLeft - empty and never played on a weapon that isn't dual wield) and the t8_melee DLL swaps
        // every other shot's slot to it. BO3's linker drops left-hand anims from a weapon that isn't dual wield (2026-11-25 in-game
        // check), so the GDT keys stay empty: t8_weapons.txt [fire_variants] carries the xanim names ("fire:<xanim> swim:<xanim>")
        // and the DLL writes them into the weapon's anim list at runtime; the anim needs a zone line (xanim,<name>). ADS fire /
        // swim ADS fire share that slot only when BO4's ADS variant is the same anim (BO3 has no ADS left-hand slot). Other counts /
        // modes have no BO3 slot to use.
        void FireVariants(WeaponInfo i)
        {
            int count = i.W.Int(0x1370), mode = i.W.Int(0x1374);
            if (count != 2 || (mode != 2 && mode != 3 && mode != 4)) return;
            if (i.Inventory == 5 || i.HasT && i.T.Byte(0x10fd) != 0) return; // dual wield: its left-hand keys are the left gun's
            long table = i.W.Ptr(0x8b8);
            if (!Plausible(table)) return;
            var tb = Read(table, WeaponViewAnimSlots * 8);
            string fire = AnimName(tb.Ptr(136 * 8)), ads = AnimName(tb.Ptr(255 * 8)), swim = AnimName(tb.Ptr(279 * 8)), swimAds = AnimName(tb.Ptr(283 * 8));
            var opts = new List<string>();
            if (fire.Length > 0) { i.FireVariantAnims["fireAnimLeft"] = fire = Bo3AnimEntryName(Bo3Unnamed(fire, "anim")); opts.Add("fire:" + fire); if (ads.Length > 0 && Bo3AnimEntryName(Bo3Unnamed(ads, "anim")) == fire) opts.Add("ads"); }
            if (swim.Length > 0) { i.FireVariantAnims["swimCombatFireLeft"] = swim = Bo3AnimEntryName(Bo3Unnamed(swim, "anim")); opts.Add("swim:" + swim); if (swimAds.Length > 0 && Bo3AnimEntryName(Bo3Unnamed(swimAds, "anim")) == swim) opts.Add("swimads"); }
            i.FireVariantOpts = string.Join(" ", opts);
        }

        static string Allowed(Dictionary<string, string[]> table, string gdf, string value)
        {
            string[] options;
            if (!table.TryGetValue(gdf, out options)) return value;
            return options.Contains(value) ? value : options[0];
        }

        string DescribeWeapon(long header)
        {
            var i = ReadWeapon(header);
            var s = new StringBuilder(i.Gdf + (i.Script ? " (BO4 script weapon)" : "") + ", " + i.WeaponClass + (Bo3WeaponFireTypes.ContainsKey(i.Gdf) ? ", " + i.FireType.ToLowerInvariant() : ""));
            if (i.HasT && i.T.Int(0xcc0) > 0) s.Append(", clip " + i.T.Int(0xcc0));
            if (i.HasT && i.T.Int(0xd10) > 0) s.Append(", " + (60000 / i.T.Int(0xd10)) + " rpm");
            if (i.ViewModel != null) s.Append(", " + i.ViewModel);
            return s.ToString();
        }

        // the stock BO3 weapon whose keys fill everything the BO4 weapon doesn't supply
        WeaponTemplate TemplateFor(WeaponInfo i)
        {
            string want;
            switch (i.Gdf)
            {
                case "grenadeweapon": want = "sticky_grenade_zm"; break;
                case "projectileweapon": want = "ray_gun_zm"; break;
                case "dualwieldprojectileweapon": want = "special_crossbowlh_zm"; break;
                case "dualwieldweapon": want = "pistol_standard_lh_mp"; break;
                case "meleeweapon": want = "knife_mp"; break;
                case "gasweapon": want = "hero_flamethrower_cp"; break;
                default:
                    if (i.WeaponType == "riotshield") want = "riotshield_zm";
                    else if (i.WeaponType == "melee") want = "zombie_fists_zm";
                    else if (i.WeaponClass == "mg") want = "lmg_light_zm";
                    else if (i.WeaponClass == "smg") want = "smg_standard_zm";
                    else if (i.WeaponClass == "spread") want = "shotgun_pump_zm";
                    else if (i.WeaponClass == "pistol" || i.WeaponClass == "pistol spread") want = i.FireType.Contains("Burst") ? "pistol_burst_zm" : "pistol_standard_zm";
                    else if (i.Stem.StartsWith("sniper_")) want = "sniper_powerbolt_zm";
                    else want = i.FireType.Contains("Burst") ? "ar_longburst_zm" : "ar_standard_zm";
                    break;
            }
            var all = WeaponTemplates;
            return all.FirstOrDefault(t => t.Name == want) ?? all.FirstOrDefault(t => t.Gdf == i.Gdf) ?? all.FirstOrDefault();
        }

        string WeaponFx(long ptr)
        {
            string n = FxVisualName(ptr);
            if (string.IsNullOrEmpty(n)) return "";
            if (FxEmpty(ptr)) { lock (BlankedFx) BlankedFx.Add(n); return ""; } // nothing readable to write: left empty
            return "fx\\\\" + EfxPathFor(n).Replace("/", "\\\\") + ".efx";
        }

        string AnimName(long p) { return IsXAnim(p) ? N(Read(p + 0x70, 8).Hash(0)) : ""; }

        // ---- a left-hand gun's joints that clash with its right-hand partner's gun (user, 2026-11-03): the Saug's left gun
        // names every joint _le except tag_camo_darkmatter / tag_camo_diamond, which the right gun has too. Both guns sit in
        // one BO3 viewmodel, where a hide tag finds the right gun's joint, so the left gun's dark matter crystals never hid.
        // The left gun model is written with those joints renamed <name>_le, and the hide lists name them so.
        Dictionary<long, HashSet<string>> leftGunRenames;   // left gun model -> its joints written with _le added
        readonly object leftGunLock = new object();

        public HashSet<string> LeftGunRenames(long gunModel)
        {
            lock (leftGunLock)
            {
                if (leftGunRenames == null)
                {
                    leftGunRenames = new Dictionary<long, HashSet<string>>();
                    Func<long, List<string>> names = h => { try { return ReadModelBones(h).Select(b => b.Name).ToList(); } catch (Exception) { return new List<string>(); } };
                    var byRef = new Dictionary<string, long>();
                    foreach (long w in WeaponHeaders)
                        try { string n = Bo3WeaponRef(N(Read(w, 0x10).Hash(0))); if (!byRef.ContainsKey(n)) byRef[n] = w; } catch (Exception) { }
                    foreach (long w in WeaponHeaders)
                        try
                        {
                            var b = Read(w, WeaponSize);
                            string pn = Bo3WeaponRef(HashName(b, 0x740)); long pw;
                            if (pn.Length == 0 || !byRef.TryGetValue(pn, out pw)) continue;
                            long other = FirstModel(Read(pw, WeaponSize), 0xa70);
                            if (!IsModel(other)) continue;
                            var oj = new HashSet<string>(names(other), StringComparer.OrdinalIgnoreCase);
                            if (oj.Count(j => j.EndsWith("_le")) * 2 > oj.Count) continue; // the partner is the left one
                            // every view gun of this weapon (base, mk2, sig variants) that's a left gun: its joints are the _le set
                            foreach (long gun in ModelRun(b.Ptr(0xa70)))
                            {
                                if (gun == other || leftGunRenames.ContainsKey(gun)) continue;
                                var gj = names(gun);
                                if (gj.Count(j => j.EndsWith("_le")) * 2 <= gj.Count) continue;
                                var clash = new HashSet<string>(gj.Where(j => !j.EndsWith("_le") && oj.Contains(j)), StringComparer.OrdinalIgnoreCase);
                                if (clash.Count > 0) leftGunRenames[gun] = clash;
                            }
                        }
                        catch (Exception) { }
                }
                HashSet<string> r;
                return leftGunRenames.TryGetValue(gunModel, out r) ? r : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        /// <summary>Renames a left gun model's clashing joints (LeftGunRenames) before it's written.</summary>
        public void RenameLeftGunJoints(ModelData md, long header)
        {
            var r = LeftGunRenames(header);
            if (md == null || r.Count == 0) return;
            foreach (var b in md.Bones)
                if (r.Contains(b.Name)) { md.Notes.Add(b.Name + " written as " + b.Name + "_le (the right-hand gun has a " + b.Name + " too)"); b.Name += "_le"; }
        }

        /// <summary>The weapon's base weapon (W+0x70: ray_gun_upgraded_zm -> ray_gun) without the mode suffix, or "" (none, hashed,
        /// weapon_null, itself).</summary>
        public string WeaponBaseRef(long weapon)
        {
            try
            {
                var w = Read(weapon, WeaponSize);
                string b = HashName(w, 0x70);
                if (b.Length == 0 || b.StartsWith("hash_") || b == "weapon_null") return "";
                b = Bo3WeaponRef(b);
                return b == Bo3WeaponRef(N(w.Hash(0))) ? "" : b;
            }
            catch (Exception) { return ""; }
        }

        /// <summary>The weapon's family key: its base weapon's hash (W+0x70), or 0 (none, weapon_null, itself). Weapons with the
        /// same key are variants of one weapon - the specialist levels (hero_scepter_lv1..3 all name hero_scepter_lv1), dual-wield
        /// halves, ray_gun / ray_gun_upgraded. Checked over every loaded weapon (2026-11-04): only such variants share one.</summary>
        public long WeaponFamilyKey(long weapon)
        {
            try
            {
                var w = Read(weapon, WeaponSize);
                long b = w.Hash(0x70) & 0x7FFFFFFFFFFFFFFFL, own = w.Hash(0) & 0x7FFFFFFFFFFFFFFFL;
                if (b == 0 || b == own || b == (HashDictionary.Hash("weapon_null") & 0x7FFFFFFFFFFFFFFFL)) return 0;
                return b;
            }
            catch (Exception) { return 0; }
        }

        Dictionary<long, string> familyFolders;

        // the family's folder: what its gun names have in common, whole _ segments (wpn_t8_zm_melee_staff_ra_lvl1..3 ->
        // wpn_t8_zm_melee_staff_ra, user 2026-11-04). Less than 4 segments in common (wpn_t7_grenade_incendiary +
        // wpn_t8_eqp_molotov: "wpn") names nothing - the first gun's then.
        static string FamilyStem(List<string> names)
        {
            if (names.Count == 1) return names[0];
            var parts = names.Select(n => n.Split('_')).ToList();
            int k = 0;
            while (parts.All(p => p.Length > k && p[k] == parts[0][k])) k++;
            return k >= 4 ? string.Join("_", parts[0].Take(k)) : names[0];
        }

        /// <summary>The folder (and GDT name) a weapon family shares: what its named gun models' folders have in common (else
        /// the first), over every loaded member - so any scepter level exported alone goes to wpn_t8_zm_melee_staff_ra (user:
        /// "all 3 levels should combine to one gdt", 2026-11-04). Null: no family, or no member gun has a name.</summary>
        public string WeaponFamilyFolder(long weapon)
        {
            long key = WeaponFamilyKey(weapon);
            if (key == 0) return null;
            lock (weaponIndexLock)
            {
                if (familyFolders == null)
                {
                    var guns = new Dictionary<long, List<string>>();
                    foreach (long w in WeaponHeaders)
                    {
                        long k = WeaponFamilyKey(w);
                        if (k == 0) continue;
                        string gn = null;
                        try { var ps = WeaponParts(w); if (ps.Count > 0) gn = ps[0].Model; } catch (Exception) { }
                        if (string.IsNullOrEmpty(gn) || gn.StartsWith("hash_")) continue;
                        List<string> l; if (!guns.TryGetValue(k, out l)) guns[k] = l = new List<string>();
                        l.Add(Regex.Replace(ViewWorldStem(gn) ?? gn, "_(dw|lh)$", ""));
                    }
                    familyFolders = guns.ToDictionary(kv => kv.Key, kv => FamilyStem(kv.Value.Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList()));
                }
                string f; return familyFolders.TryGetValue(key, out f) ? f : null;
            }
        }

        /// <summary>A dual-wield left hand: BO4 inventory DWLEFTHAND (tunables +0x58c = 5) - BO3's dualwield* GDFs.</summary>
        public bool IsLeftHandWeapon(long weapon)
        {
            try { return ReadWeapon(weapon).Inventory == 5; } catch (Exception) { return false; }
        }

        /// <summary>True when a fire-delay anim ends on the fire anim's first pose and the fire anim ends on the delay anim's first pose, those
        /// two poses differing: BO4's "hold while firing". Compared on the right arm and gun; times = each anim's length.</summary>
        bool FireDelayHoldsPose(long delayAnim, long fireAnim, out float delaySeconds, out float fireSeconds)
        {
            delaySeconds = fireSeconds = 0;
            if (!IsXAnim(delayAnim) || !IsXAnim(fireAnim)) return false;
            try
            {
                var d = ReadAnim(delayAnim, "delay"); var f = ReadAnim(fireAnim, "fire");
                if (d.FrameCount < 2 || f.FrameCount < 2 || d.Fps <= 0 || f.Fps <= 0) return false;
                Func<AnimData, int, AnimData, int, double> worst = (a, fa, b, fb) =>
                {
                    double w = 1; int used = 0;
                    foreach (var j in new[] { "j_wrist_ri", "j_elbow_ri", "tag_weapon_right" })
                    {
                        AnimTrack ta, tb;
                        if (!a.Rot.TryGetValue(j, out ta) || !b.Rot.TryGetValue(j, out tb)) continue;
                        double[] p = SampleRot(ta, fa), q = SampleRot(tb, fb);
                        w = Math.Min(w, Math.Abs(p[0] * q[0] + p[1] * q[1] + p[2] * q[2] + p[3] * q[3])); used++;
                    }
                    return used == 0 ? -1 : w;
                };
                if (worst(d, d.FrameCount - 1, f, 0) <= 0.9995 || worst(f, f.FrameCount - 1, d, 0) <= 0.9995 || worst(d, 0, f, 0) >= 0.99) return false;
                delaySeconds = (float)((d.FrameCount - 1) / d.Fps); fireSeconds = (float)((f.FrameCount - 1) / f.Fps);
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>A dual-wield weapon's other half (W+0x740: smg_handling_t8_dw_zm &lt;-&gt; smg_handling_t8_lh_zm), the one with the
        /// same mode suffix when there are several, or 0.</summary>
        public long DualWieldPartner(long weapon)
        {
            try
            {
                var w = Read(weapon, WeaponSize);
                string partner = Bo3WeaponRef(HashName(w, 0x740));
                if (partner.Length == 0 || partner.StartsWith("hash_")) return 0;
                string own = Regex.Match(N(w.Hash(0)), "_(mp|wz|cp|zm)$").Value;
                long best = 0;
                foreach (long h in WeaponHeaders)
                {
                    string n = N(Read(h, 0x10).Hash(0));
                    if (Bo3WeaponRef(n) != partner || h == weapon) continue;
                    if (best == 0 || (own.Length > 0 && n.EndsWith(own))) best = h;
                }
                return best;
            }
            catch (Exception) { return 0; }
        }

        static string Sec(int ms) { return (ms / 1000.0).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        sealed class WeaponBuild { public WeaponInfo Info; public List<KeyValuePair<string, string>> Fields; public string Comment; }

        // ---- derived entries: a variant (BO4's base weapon field +0x70 differs: upgraded, dual optic...) is written as
        // "child" [ "parent" ] with only the keys that differ from its parent - as BO3's own GDTs do (dualoptic_smg_standard_mp
        // [ "smg_standard_mp" ]). Only when the parent is in the same export, so it always exists for APE / the linker - decided
        // from the whole selection up front, so a variant derives whichever of the two is written first. Nothing on disk is
        // read (a parent exported in an earlier run doesn't count).
        Dictionary<string, long> weaponByName; HashSet<string> weaponBatch;
        readonly Dictionary<long, WeaponBuild> weaponBuildCache = new Dictionary<long, WeaponBuild>();

        /// <summary>Every loaded weapon (BO4 name -> header) and the weapons being exported now (empty = no derived entries).</summary>
        public void SetWeaponDerivation(IEnumerable<KeyValuePair<string, long>> all, IEnumerable<string> batch)
        {
            weaponByName = new Dictionary<string, long>();
            foreach (var w in all) if (!weaponByName.ContainsKey(w.Key)) weaponByName[w.Key] = w.Value;
            weaponBatch = new HashSet<string>(batch);
            weaponBuildCache.Clear();
        }

        /// <summary>The BO4 weapon this one derives from, or null (no base, base is itself, not exported, other GDF).</summary>
        string DerivedParent(WeaponBuild b)
        {
            if (weaponByName == null) return null;
            var i = b.Info;
            string baseW = HashName(i.W, 0x70);
            if (baseW.Length == 0 || baseW.StartsWith("hash_") || baseW == "weapon_null") return null;
            // the parent is whichever selected weapon becomes the base's BO3 entry (ar_standard_t8_mp / _zm -> ar_standard_t8_zm),
            // preferring the one with the variant's own suffix
            string target = Bo3WeaponRef(baseW), own = Regex.Match(i.Name, "_(mp|wz|cp|zm)$").Value;
            if (target == Bo3WeaponRef(i.Name)) return null;
            // an upgraded variant derives from its own plain variant when that's exported too (ray_gun_mk2v_upgraded_zm from
            // ray_gun_mk2v_zm, not from BO4's base ray_gun_mk2_zm - the user's tree, 2026-11-10)
            string sibling = i.Name.Replace("_upgraded", "");
            if (sibling != i.Name && weaponBatch.Contains(sibling) && weaponByName.ContainsKey(sibling) && BuildWeaponCached(weaponByName[sibling]).Info.Gdf == i.Gdf)
                return sibling;
            string cand = weaponBatch.Where(n => Bo3WeaponRef(n) == target && weaponByName.ContainsKey(n)).OrderBy(n => n.EndsWith(own) ? 0 : 1).FirstOrDefault();
            if (cand != null && BuildWeaponCached(weaponByName[cand]).Info.Gdf == i.Gdf) return cand;
            // the base is another GDF: an upgraded left-hand gun (smg_handling_t8_upgraded_lh_zm, dualwieldweapon) names the
            // plain Saug (bulletweapon) - its parent is the plain left-hand one, the same name without _upgraded (2026-11-03)
            string plain = i.Name.Replace("_upgraded", "");
            if (plain != i.Name && weaponBatch.Contains(plain) && weaponByName.ContainsKey(plain) && BuildWeaponCached(weaponByName[plain]).Info.Gdf == i.Gdf) return plain;
            return null;
        }

        WeaponBuild BuildWeaponCached(long header)
        {
            WeaponBuild b;
            if (weaponByName == null) return BuildWeapon(header); // no export run set up: nothing to reuse
            if (!weaponBuildCache.TryGetValue(header, out b)) weaponBuildCache[header] = b = BuildWeapon(header);
            return b;
        }

        string ExportWeapon(long header)
        {
            var b = BuildWeaponCached(header);
            var sb = new StringBuilder(b.Comment);
            string parent = DerivedParent(b);
            sb.Append(GdtOpen());
            if (parent == null) GdtEntry(sb, Bo3WeaponName(b.Info.Name), b.Info.Gdf, b.Fields);
            else
            {
                var pv = new Dictionary<string, string>();
                foreach (var f in BuildWeaponCached(weaponByName[parent]).Fields) pv[f.Key] = f.Value;
                var diff = b.Fields.Where(f => { string v; return !pv.TryGetValue(f.Key, out v) || v != f.Value; }).ToList();
                sb.Insert(0, "// Derived from " + Bo3WeaponName(parent) + " (BO4 base weapon " + parent + "): only the " + diff.Count + " keys that differ are listed.\n");
                sb.AppendFormat("\t\"{0}\" [ \"{1}\" ]\n\t{{\n", Bo3WeaponName(b.Info.Name), Bo3WeaponName(parent));
                foreach (var f in diff) sb.AppendFormat("\t\t\"{0}\" \"{1}\"\n", f.Key, f.Value);
                sb.Append("\t}\n");
            }
            sb.Append(GdtClose());
            return sb.ToString();
        }

        WeaponBuild BuildWeapon(long header)
        {
            var i = ReadWeapon(header);
            var tpl = TemplateFor(i);
            if (tpl == null) throw new InvalidOperationException("dictionaries\\bo3_weapon_templates.gdt is missing - it holds the BO3 keys a weapon GDT needs.");
            var set = new Dictionary<string, string>();            // BO4 values
            var notes = new List<string>();
            var keys = new HashSet<string>(tpl.Fields.Select(f => f.Key));

            // type
            set["weaponType"] = i.WeaponType; set["weaponClass"] = i.WeaponClass; set["inventoryType"] = i.InventoryType;
            if (Bo3WeaponFireTypes.ContainsKey(i.Gdf)) set["fireType"] = i.FireType;

            // names
            set["altWeapon"] = Bo3WeaponRef(HashName(i.W, 0x30));
            // localized strings: display name (+0x20), use / drop hints (+0x830 / +0x840, debug order szUseHintString,
            // dropHintString) -> BO3 references into t8_*.str (written with the export, text decrypted from BO4's entries)
            foreach (var l in new[] { P(0x20, "displayName"), P(0x830, "useHintString"), P(0x840, "dropHintString") })
                if (keys.Contains(l.Value)) set[l.Value] = Bo3LocalizeRef(i.W.Hash(l.Key));
            // camo table (W+0xa28, pool 29): the BO4 table's name, or its _t7 twin (BO3 stock camos), per Settings > Weapon
            // camo table. Only the reference - the tables are exported from the camo list (Bo4Camo.cs)
            if (keys.Contains("camo")) set["camo"] = Bo3WeaponCamoKey(i.W);
            // APE's bulletweapon.awi blanks acv_none and acv_gmod0-7 whenever it opens a weapon (hidden, unused slots); the
            // templates come from compiled stock weapons, which hold defaultattachmentcosmeticvariant there - written as APE
            // keeps them, or every exported weapon opens as changed
            foreach (var acv in new[] { "acv_none" }.Concat(Enumerable.Range(0, 8).Select(n => "acv_gmod" + n)))
                if (keys.Contains(acv)) set[acv] = "";
            // split weapon: W+0x880 (pineapple gun -> hero_pineapple_grenade; BO3 projectileweapon key)
            if (keys.Contains("splitWeapon")) set["splitWeapon"] = Bo3WeaponRef(HashName(i.W, 0x880));
            // AI accuracy graphs (Bo4Accuracy.cs): BO4 names, .accu files written with the export
            if (keys.Contains("aiVsAiAccuracyGraph")) set["aiVsAiAccuracyGraph"] = Bo3AccuracyGraph(i.W, 0);
            if (keys.Contains("aiVsPlayerAccuracyGraph")) set["aiVsPlayerAccuracyGraph"] = Bo3AccuracyGraph(i.W, 1);
            string dw = Bo3WeaponRef(HashName(i.W, 0x740));
            set["DualWieldWeapon"] = dw;
            // dual wield flag: tunables +0x10fd, set on both halves of each pair (_dw and _lh) as BO3 sets it on pistol_standard_dw /
            // _lh - the same 68 weapons that name a partner. BO3 links it when both weapons (and the left-hand models) exist.
            bool dualWield = i.HasT ? i.T.Byte(0x10fd) != 0 : dw.Length > 0;
            if (keys.Contains("dualWield")) set["dualWield"] = dualWield ? "1" : "0";
            if (dualWield && i.Inventory != 5 && keys.Contains("playerAnimType")) set["playerAnimType"] = "dualwield";

            // anims: every BO3 anim key of the template is cleared, then the BO4 anims with a BO3 key go in
            int first = tpl.Fields.FindIndex(f => f.Key == "idleAnim"), last = tpl.Fields.FindIndex(f => f.Key == "grappleYankEnd");
            var animKeys = first >= 0 && last > first ? tpl.Fields.Skip(first).Take(last - first + 1).Select(f => f.Key).ToList() : tpl.Fields.Where(f => f.Key.Contains("Anim") && !f.Key.EndsWith("Time")).Select(f => f.Key).ToList();
            foreach (var k in animKeys) set[k] = "";
            foreach (var k in new[] { "jumpAnim", "jumpLandAnim", "fallAnim", "walkAnim", "jukeLeftAnim", "jukeRightAnim", "jukeForwardAnim", "jukeBackwardAnim", "jukeLeftADSAnim", "jukeRightADSAnim", "jukeForwardADSAnim", "jukeBackwardADSAnim" })
                if (keys.Contains(k)) set[k] = "";
            int bo4Only = 0;
            long table = i.W.Ptr(0x8b8);
            if (Plausible(table))
            {
                var tb = Read(table, WeaponViewAnimSlots * 8);
                for (int s = 0; s < WeaponViewAnimSlots; s++)
                {
                    string a = AnimName(tb.Ptr(s * 8));
                    if (a.Length == 0) continue;
                    string k;
                    if (WeaponAnimKeys.TryGetValue(s, out k) && keys.Contains(k)) set[k] = Bo3AnimName(Bo3Unnamed(a, "anim")); else bo4Only++;
                }
            }

            // empty / alt / melee variant slots BO4 leaves unset play the base anim (as BO3's own weapons set them)
            foreach (var fb in new[] { new[] { "emptyIdleAnim", "idleAnim" }, new[] { "emptyRaiseAnim", "raiseAnim" }, new[] { "emptyDropAnim", "dropAnim" }, new[] { "altRaiseAnim", "raiseAnim" }, new[] { "altDropAnim", "dropAnim" },
                new[] { "meleeMissAnim", "meleeAnim" }, new[] { "meleeAnimEmpty", "meleeAnim" }, new[] { "meleeChargeAnim", "meleeAnim" }, new[] { "meleeChargeAnimAbove", "meleeAnim" }, new[] { "meleeChargeAnimFatal", "meleeAnim" },
                new[] { "meleeChargeAnimHit", "meleeAnim" }, new[] { "meleeChargeAnimMiss", "meleeAnim" }, new[] { "swimCombatIdle", "idleAnim" }, new[] { "swimCombatFire", "fireAnim" } })
            {
                string v, b;
                // ...except the alt slots of an alt-mode weapon (inventory 3): BO3's stock ones have none (81 of 82; the other has its
                // own anim), and BO4 leaves the Spectral Shield turret's empty too - filled in, the raise played a second anim after
                // the key's deploy (user's in-game test, 2026-11-09)
                if ((fb[0] == "altRaiseAnim" || fb[0] == "altDropAnim") && i.Inventory == 3) continue;
                if (keys.Contains(fb[0]) && (!set.TryGetValue(fb[0], out v) || v.Length == 0) && set.TryGetValue(fb[1], out b) && b.Length > 0) set[fb[0]] = b;
            }

            // sounds: all of the template's cleared, BO4's in
            foreach (var f in tpl.Fields) if (Regex.IsMatch(f.Key, "(Sound|SoundPlayer)$")) set[f.Key] = "";
            foreach (var s in WeaponSounds) if (keys.Contains(s.Value)) set[s.Value] = Bo3AliasName(HashName(i.W, s.Key)); // _t8 when BO3 has the alias name
            foreach (var s in WeaponBo4OnlyHashes) { string v = HashName(i.W, s.Key); if (v.Length > 0 && s.Key != 0x20 && s.Key != 0x70) notes.Add(s.Value + " " + v + " (no BO3 key)"); }

            // effects
            foreach (var e in WeaponEffects) if (keys.Contains(e.Value)) set[e.Value] = WeaponFx(i.W.Ptr(e.Key));
            // flame beams (debug order FP, TP, FP / TP under water; the beam export writes them), lasers (view / world, after a
            // BO4 one; BO3 stock names only), head / crate objectives (trophy inworld_trophysystem = BO3's; BO3 stock only)
            foreach (var b in new[] { P(0xe58, "flameBeamFirstPerson"), P(0xe60, "flameBeamThirdPerson"), P(0xe68, "flameBeamFirstPersonUnderWater"), P(0xe70, "flameBeamThirdPersonUnderWater") })
                if (keys.Contains(b.Value)) { long p = i.W.Ptr(b.Key); set[b.Value] = Plausible(p) ? PointedName(p) : ""; }
            foreach (var b in new[] { P(0xe38, "laserType"), P(0xe40, "laserTypeWorld") })
                if (keys.Contains(b.Value)) set[b.Value] = SupportRef(Bo4AssetType.Laser, i.W.Ptr(b.Key));
            // flame tables: between the lasers and the flame beams as in the debug struct (its floats in between went to the tunables)
            foreach (var b in new[] { P(0xe48, "flameTableFirstPerson"), P(0xe50, "flameTableThirdPerson") })
                if (keys.Contains(b.Value)) set[b.Value] = SupportRef(Bo4AssetType.FlameTable, i.W.Ptr(b.Key));
            foreach (var b in new[] { P(0xeb8, "weaponHeadObjective"), P(0xec0, "crateObjective") })
                if (keys.Contains(b.Value)) { long p = i.W.Ptr(b.Key); string n = Plausible(p) ? PointedName(p) : ""; if (n.Length == 0 || Bo3Objectives.Contains(n)) set[b.Value] = n; }

            // models
            foreach (var k in new[] { "gunModel", "worldModel", "worldClipModel", "stowedModel", "frontendModel", "worldGlowingModel", "projectileModel", "projectileModelEnemy", "rocketModel", "mountedModel" })
                if (keys.Contains(k)) set[k] = "";
            for (int n = 1; n <= 5; n++) { set["attachViewModel" + n] = ""; set["attachWorldModel" + n] = ""; }
            set["gunModel"] = Bo3Unnamed(i.ViewModel ?? "", "model");
            set["worldModel"] = Bo3Unnamed(i.WorldModel ?? "", "model");
            // direct model pointers: enemy projectile model (+0xed0, after projectileModel) and the shield damage states - three
            // 0x48-byte entries from +0x1420 {int hit points (BO3 weaponDamageNHitPoints), view model, world model, fx}
            Func<int, string> dm = f => { long q = i.W.Ptr(f); return IsModel(q) ? Bo3Unnamed(WeaponModelName(q, i.Stem), "model") : ""; };
            if (keys.Contains("projectileModelEnemy")) set["projectileModelEnemy"] = dm(0xed0);
            for (int k = 0; k < 3; k++)
            {
                int e = 0x1420 + k * 0x48;
                if (keys.Contains("viewDamagedModel" + (k + 1))) set["viewDamagedModel" + (k + 1)] = dm(e + 8);
                if (keys.Contains("worldDamagedModel" + (k + 1))) set["worldDamagedModel" + (k + 1)] = dm(e + 0x10);
                if (keys.Contains("weaponDamage" + (k + 1) + "HitPoints")) set["weaponDamage" + (k + 1) + "HitPoints"] = i.W.Int(e).ToString();
            }
            // attach slots: BO4 has BO3's 5 view + 5 world slots with the same jobs (1 scope, 2 ADS scope, 5 mag...). Each
            // slot is 0x20 bytes - view slots from +0xa88, world slots from +0xb28 - of per-loot-variant arrays (entry 0 =
            // base): +0x00 models, +0x08 tags (script strings; the Cordite's view mag sits on tag_clip, most slots have none and
            // use the offset), +0x10 offset vec3 (X forward, Z up - the same space as BO3's: the AR mag sits at 5.4 / -1.4,
            // BO3's at 7.5 / -1.5; the launcher rocket's height 5.835 = BO3's XM-53), +0x18 rotation vec3 (degrees)
            Func<int, string> slot = f => { long m = FirstModel(i.W, f); return m == 0 ? "" : Bo3Unnamed(WeaponModelName(m, i.Stem), "model"); };
            Func<int, float[]> vec = f =>
            {
                var r = new float[3];
                long p = i.W.Ptr(f);
                if (!Plausible(p)) return r;
                var b = Read(p, 12);
                for (int c = 0; c < 3; c++) { float x = b.Float(c * 4); r[c] = float.IsNaN(x) || Math.Abs(x) > 1000 ? 0 : x; }
                return r;
            };
            var am = new string[10]; var atag = new string[10]; var ao = new float[10][]; var ar = new float[10][];
            for (int s = 0; s < 10; s++) { int g = 0xa88 + s * 0x20; am[s] = slot(g); atag[s] = am[s].Length > 0 ? AuTag(i.W.Ptr(g + 8)) : ""; ao[s] = vec(g + 0x10); ar[s] = vec(g + 0x18); }
            // a slot with no tag whose model shares a joint with the gun is joined on that joint in BO4 (WeaponParts merges the
            // view mag the same way: its root is the gun's tag_clip) - BO3 has no such join, it puts a tagless model at the
            // offset on the gun's root, so the AR Accurate's mag stayed put on reloads while the Cordite's (tagged tag_clip)
            // came out (2026-11-03): the shared joint becomes the tag, at no offset
            Func<long, HashSet<string>> boneSet = h => { try { return new HashSet<string>(ReadModelBones(h).Select(b => b.Name), StringComparer.OrdinalIgnoreCase); } catch (Exception) { return new HashSet<string>(); } };
            HashSet<string> viewGunJoints = null, worldGunJoints = null;
            for (int s = 0; s < 10; s++)
            {
                if (am[s].Length == 0 || atag[s].Length > 0) continue;
                long gun = s < 5 ? FirstModel(i.W, 0xa70) : FirstModel(i.W, 0xcc8), m = FirstModel(i.W, 0xa88 + s * 0x20);
                if (!IsModel(gun) || !IsModel(m) || m == gun) continue;
                var gj = s < 5 ? (viewGunJoints ?? (viewGunJoints = boneSet(gun))) : (worldGunJoints ?? (worldGunJoints = boneSet(gun)));
                // only the model's ROOT joint counts: BO3 pins an attached model's root to its tag, so tagging a child joint the
                // gun happens to have puts the whole model there - the MP40's mag (tag_clip > tag_bullet_animate) went on the
                // gun's tag_bullet_animate, sat too high and never moved, as the reloads move tag_clip (user, 2026-11-22)
                string shared;
                try { var root = ReadModelBones(m).Select(b => b.Name).FirstOrDefault(); shared = root != null && gj.Contains(root) ? root : null; } catch (Exception) { shared = null; }
                if (!string.IsNullOrEmpty(shared)) { atag[s] = shared; ao[s] = new float[3]; ar[s] = new float[3]; continue; }
                // the view mag sharing no joint: its own root (tag_clip) is what the reload anims move, and BO3 pins an attached
                // model's root to its attach point - the gun view model is exported with that joint added (GunExtraJoints) and
                // the mag rides on it at BO4's offset. World slots aren't touched: BO3 already moves the AR's world mag
                if (s == 4)
                {
                    var extra = GunExtraJoints(gun);
                    double[] jo, jr;
                    if (extra.Count > 0 && GunExtraJointPlacement(gun, extra[0], out jo, out jr))
                    {
                        // the joint sits at BO4's slot placement (the reloads turn the mag about it), so the slot keeps only
                        // what differs from it - nothing, unless another weapon on the same gun placed the joint
                        atag[s] = extra[0];
                        bool sameTurn = Enumerable.Range(0, 3).All(c => Math.Abs(ar[s][c] - jr[c]) < 1e-3);
                        var inJoint = QRotate(QConj(AnglesQuat(jr)), new double[] { ao[s][0] - jo[0], ao[s][1] - jo[1], ao[s][2] - jo[2] });
                        for (int c = 0; c < 3; c++) { ao[s][c] = (float)inJoint[c]; if (sameTurn) ar[s][c] = 0; }
                    }
                }
            }
            // BO3's launchers keep the loaded rocket in the mag slot (launcher_shadow_margwa_zm: attachViewModel5 = the XM-53
            // projectile; launcher_lockonly: attachWorldModel5) - a projectile BO4 puts in slots 1-4 moves there when it's free
            foreach (int b in new[] { 0, 5 })
                for (int s = b; s < b + 4 && am[b + 4].Length == 0; s++)
                    if (am[s].Contains("projectile")) { am[b + 4] = am[s]; atag[b + 4] = atag[s]; ao[b + 4] = ao[s]; ar[b + 4] = ar[s]; am[s] = ""; atag[s] = ""; ao[s] = new float[3]; ar[s] = new float[3]; }
            string[] attAxes = { "X", "Y", "Z" }, attRots = { "Pitch", "Yaw", "Roll" };
            for (int s = 0; s < 10; s++)
            {
                string kind = s < 5 ? "View" : "World"; int n = s % 5 + 1;
                set["attach" + kind + "Model" + n] = am[s];
                if (keys.Contains("attach" + kind + "ModelTag" + n)) set["attach" + kind + "ModelTag" + n] = atag[s];
                for (int c = 0; c < 3; c++)
                {
                    if (keys.Contains("attach" + kind + "ModelOffset" + attAxes[c] + n)) set["attach" + kind + "ModelOffset" + attAxes[c] + n] = F(ao[s][c]);
                    if (keys.Contains("attach" + kind + "ModelOffset" + attRots[c] + n)) set["attach" + kind + "ModelOffset" + attRots[c] + n] = F(ar[s][c]);
                }
            }
            // stowed / dropped clip / rocket models: per-variant arrays at +0xcd8 / +0xce0 / +0xce8 (debug order after worldModel)
            string clip = slot(0xce0);
            set["worldClipModel"] = clip.Length > 0 ? clip : set["attachWorldModel5"];
            if (keys.Contains("stowedModel")) set["stowedModel"] = slot(0xcd8);
            if (keys.Contains("rocketModel")) set["rocketModel"] = slot(0xce8);
            long proj = i.W.Ptr(0xec8);
            if (IsModel(proj) && keys.Contains("projectileModel")) set["projectileModel"] = Bo3Unnamed(WeaponModelName(proj, i.Stem), "model");

            // images (HUD / kill / gadget icons, reticles): BO4's image names; reticles only when BO3 has the same one
            foreach (var im in WeaponImages)
            {
                if (!keys.Contains(im.Value)) continue;
                long p = i.W.Ptr(im.Key);
                if (!Plausible(p)) { set[im.Value] = ""; continue; }
                var img = Read(p, 0x70);
                string n = N(img.Hash(0x20));
                if (n.StartsWith("hash_")) continue;
                if (im.Value.StartsWith("reticle") && !Bo3Reticles.Contains(n)) continue;
                set[im.Value] = n;
                // aspect ratio from the image itself (BO3's options 1:1, 2:1, 4:1; the ammo counter has no 2:1)
                string rk = im.Value + "Ratio";
                int iw = img.UShort(0x68), ih = img.UShort(0x6A);
                if (keys.Contains(rk) && iw > 0 && ih > 0)
                {
                    double r = (double)iw / ih;
                    string ratio = r >= 3 ? "4:1" : r >= 1.5 ? "2:1" : "1:1";
                    if (!(rk == "ammoCounterIconRatio" && ratio == "2:1")) set[rk] = ratio;
                }
            }
            // tagfx sets (persistent / enemy death / gadget on-off-loop), shared weapon sounds, tracers (pointer to a tracer list:
            // tracerType, enemyTracerType, underwaterTracerType in debug order; 66 BO4 weapons have the third) - each by the
            // entry name its own export gives it (BO3's when the same, else the BO4 name / name_t8)
            foreach (var tf in WeaponTagFx)
                if (keys.Contains(tf.Value)) set[tf.Value] = SupportRef(Bo4AssetType.TagFx, i.W.Ptr(tf.Key));
            if (keys.Contains("sharedWeaponSounds")) set["sharedWeaponSounds"] = SupportRef(Bo4AssetType.SharedWeaponSounds, i.W.Ptr(0xc10));
            long tl = i.W.Ptr(0xa20);
            var tracers = Plausible(tl) ? Read(tl, 24) : default(Block);
            string[] tracerKeys = { "tracerType", "enemyTracerType", "underwaterTracerType" };
            for (int t = 0; t < 3; t++)
                if (keys.Contains(tracerKeys[t])) set[tracerKeys[t]] = Plausible(tl) ? SupportRef(Bo4AssetType.Tracer, tracers.Ptr(t * 8)) : ""; // none in BO4 = none

            // xcams (CAC weapon / CAC attachments / weapon icon, debug order), impact FX / sound tables (normal, exit, bounce,
            // dud in debug order; a fifth BO4-only slot each follows), killcam bundle + turret anims (script bundles: debug
            // aiTurretAnims, playerTurretAnims, killcamSettings - BO4 keeps one turret anims slot, set on the AI-run reaper turrets)
            foreach (var x in new[] { P(0x8e8, "cacWeaponXCam"), P(0x8f0, "cacAttachmentsXCam"), P(0x8f8, "weaponIconXCam") })
                if (keys.Contains(x.Value)) set[x.Value] = SupportRef(Bo4AssetType.XCam, i.W.Ptr(x.Key));
            // BO3 allows 64 surface FX tables per map; every _t8 impact table brings its own, and a few ported guns hit the cap
            // ("Exceeded limit of 64 'surfacefxtable' assets", user 2026-11-22). So the weapon points at BO3's stock impact table
            // of the same name (bullet_small_enter, shotgun_exit, grenade_dud... in impactsfxtables.gdt) whenever there is one;
            // the _t8 tables are still exported as they are, just not referenced from here.
            foreach (var x in new[] { P(0xfb8, "normalImpactsFxTable"), P(0xfc0, "exitImpactsFxTable"), P(0xfc8, "bounceImpactsFXTable"), P(0xfd0, "dudImpactsFXTable") })
                if (keys.Contains(x.Value)) set[x.Value] = Bo3StockImpactFxTable(SupportRef(Bo4AssetType.ImpactFxTable, i.W.Ptr(x.Key)));
            foreach (var x in new[] { P(0xfe0, "normalImpactsSoundsTable"), P(0xfe8, "exitImpactsSoundsTable"), P(0xff0, "bounceImpactsSoundsTable"), P(0xff8, "dudImpactsSoundsTable") })
                if (keys.Contains(x.Value)) set[x.Value] = SupportRef(Bo4AssetType.ImpactSoundsTable, i.W.Ptr(x.Key));
            foreach (var x in new[] { P(0x1010, "aiTurretAnims"), P(0x1018, "killcambundle") })
                if (keys.Contains(x.Value)) { long p = i.W.Ptr(x.Key); set[x.Value] = Plausible(p) ? PointedName(p) : ""; }

            // impact type, rumble
            string impact = PointedName(i.W.Ptr(0xfb8));
            string it = impact.StartsWith("bullet_xlarge") ? "bullet_xtreme" : impact.StartsWith("bullet_small") ? "bullet_small" : impact.StartsWith("bullet_large") ? "bullet_large" :
                impact.StartsWith("bullet_ap") ? "bullet_ap" : impact.StartsWith("shotgun") ? "shotgun" : impact.StartsWith("knife") ? "blade" :
                impact.StartsWith("grenade_bounce") ? "grenade_bounce" : impact.StartsWith("grenade_explode") ? "grenade_explode" : impact.StartsWith("rocket") ? "rocket_explode" : null;
            if (it != null && keys.Contains("impactType")) set["impactType"] = it;

            // enums (debug ELF enum order -> BO3's option strings, only where the GDF's .awi offers the value; otherwise the
            // template's stays). Tunables: +0x4b0 impact, +0x4b4 offhand class, +0x4b8 offhand slot, +0x4bc penetration
            // (sorted ImpactType, OffhandClass, OffhandSlot, PenetrateType), +0x584 clip type, +0x5ac projectile explosion,
            // +0x5b0 rotate type, +0x5b8 stickiness, +0x5bc stick orientation (between weapClass +0x580 and weapType +0x5c0).
            // Checked: AR bullet_large / medium, sniper xtreme / large, shotgun shotgun / small, launcher rocket, frag + sticky
            // frag grenade class / grenade explosion, sticky stick to all, LMG bullet_ap / large.
            if (i.HasT)
            {
                Action<string, string> pick = (k, v) =>
                {
                    if (v == null || !keys.Contains(k)) return;
                    string[] allowed;
                    if (WeaponEnumOptions.TryGetValue(i.Gdf + "." + k, out allowed) && !allowed.Contains(v)) return;
                    set[k] = v;
                };
                Func<string[], int, string> at = (names, o) => { int v = i.T.Int(o); return v >= 0 && v < names.Length ? names[v] : null; };
                pick("impactType", at(Bo4ImpactTypes, 0x4b0));
                pick("penetrateType", at(new[] { "none", "small", "medium", "large" }, 0x4bc));
                pick("clipType", at(new[] { "bottom", "top", "left", "dp28", "ptrs", "lmg" }, 0x584));
                // stance (turrets): the only free slot between rotateType +0x5b0 and stickiness +0x5b8 in the enum sort
                // (case-insensitive type names: WeapRotateType, weapStance_t, WeapStickinessType); weapStance_t order = BO3's
                pick("stance", at(new[] { "stand", "duck", "prone" }, 0x5b4));
                pick("projExplosionType", at(new[] { "none", "grenade", "rocket", "flashbang", null, "smoke", "heavy explosive", "fire", "napalmblob", "bolt", "shrapnel span" }, 0x5ac));
                pick("rotateType", at(new[] { "Rotate both axis, grenade style", "Rotate one axis, blade style", "Rotate like a cylinder", "Rotate using animations" }, 0x5b0));
                pick("stickiness", at(new[] { "Don't stick", "Stick to all", "Stick to all, except ai and clients", null, "Stick to ground", "Stick to ground, maintain yaw", "Stick to flesh", null }, 0x5b8));
                pick("stickorientation", at(new[] { "No Change", "Flat", "Flat Maintain Direction" }, 0x5bc));
                // 2026-10-14: barrel type (+0x1f8: double LMG 1 dual, reaper turret 2, helicopter rocket pod 3), missile guidance
                // and lock-on type (script table: guidedmissiletype +0x410, lockontype +0x594; bows Ballistic = BO3's), damage
                // type (+0x220, the debug DamageType enum one lower from the annihilator on: annihilator 12, bows 14 / 15; BO4's
                // own types - radiation, shock rifle, molotov - have no BO3 option and stay normal)
                pick("barrelType", at(new[] { "Single", "Dual Barrel", "Dual Barrel Alternate", "Quad Barrel", "Quad Barrel Alternate", "Quad Barrel Double Alternate", "Offset Dual Barrel", "Offset Dual Barrel Alternate" }, 0x1f8));
                pick("guidedMissileType", at(new[] { "None", "Sidewinder", "Hellfire", "Javelin", "Ballistic", "WireGuided", "TVGuided", "Drone", "HeatSeeking", "Robotech", "DynamicImpactPoint" }, 0x410));
                pick("LockonType", at(new[] { "None", "Legacy Single", "AP Single", "AP Multi" }, 0x594));
                int dmgType = i.T.Int(0x220);
                pick("damageType", dmgType == 12 ? "annihilator" : dmgType == 13 ? "fireflies" : dmgType == 14 ? "bow_partial_charge" : dmgType == 15 ? "bow_full_charge" : "normal");
                string oClass = at(new[] { "None", "Frag Grenade", "Smoke Grenade", "Flash Grenade", "Gear", "Supply Drop Marker", "Gadget" }, 0x4b4);
                string oSlot = at(new[] { "None", "Lethal grenade", "Tactical grenade", "Equipment", "Specific use", "Gadget", "Special" }, 0x4b8);
                // BO4 zombies lethals / tacticals live in its gadget slot; BO3's zombies weapons use the grenade slots
                if (oSlot == "Gadget" && oClass == "Frag Grenade") oSlot = "Lethal grenade";
                if (oSlot == "Gadget" && (oClass == "Smoke Grenade" || oClass == "Flash Grenade")) oSlot = "Tactical grenade";
                pick("offhandClass", oClass); pick("offhandSlot", oSlot);
                // gadget enums (after the gadget block's scalars; BO3's options are in BO4's enum order): +0x3b4 activate mode
                // (heroes single_stay_on, frag prime_on_hold...), +0x3c4 hold mode, +0x3c8 power use (heroes powerbar), +0x3cc..+0x3d4 pulse
                // share types. +0x3b8..+0x3c0 don't fit BO4's gadget type enum - gadget_type stays the template's
                pick("activate_mode", at(new[] { "hold", "toggle", "single", "toggle_attack", "toggle_hold", "single_stay_on", "auto", "prime_on_hold_activate_on_release", "prime_on_hold_activate_on_release_stay_on" }, 0x3b4));
                pick("weapon_hold_mode", at(new[] { "wield", "offhand", "throw", "hands_free", null }, 0x3c4));
                pick("power_use_type", at(new[] { "ammo", "cooldown", "powerbar" }, 0x3c8));
                // +0x3c0 gadget type (code: retail checks == 11 before power_consume_on_ammo_use; heroes 11, equipment 6,
                // vision pulse 4, combat efficiency 12 = BO3's own types for those). Retail = the debug enum minus 3 from grenade
                // to combat efficiency; BO4-only types above 12 (grapple, health regen, spawn beacon...) have no BO3 name -> other
                int gt = i.T.Int(0x3c0);
                string[] gadgetTypes = { "none", "other", null, null, "pulse_vision", null, "grenade", "juke", "hacker", "infrared", "speed_burst", "hero_weapon", "combat_efficiency" };
                pick("gadget_type", gt >= 0 && gt < gadgetTypes.Length ? gadgetTypes[gt] : gt > 0 ? "other" : null);
                string[] pulse = { "default", "none", "minimap", "viewport", "both" };
                pick("pulse_enemy_share_type", at(pulse, 0x3cc)); pick("pulse_share_type", at(pulse, 0x3d0)); pick("pulse_type", at(pulse, 0x3d4));
            }
            // tags (script strings): +0x1184 viewmodel, +0x1188 (left hand, no BO3 key), +0x118c / +0x1190 persistent view /
            // world effect tag, +0x1194 stowed, +0x11a0 / +0x11a4 world right / left (debug order; hammer: tag_flash)
            Func<int, string> tag = o => { string s = i.W.Int(o) > 0 ? ScrString(i.W, o) : null; return s != null && (s.StartsWith("tag_") || s.StartsWith("j_")) ? s : null; };
            foreach (var t in new[] { P(0x1184, "viewmodelTag"), P(0x1194, "stowedModelTag"), P(0x11a0, "worldModelTagRight"), P(0x11a4, "worldModelTagLeft") })
            { string s = tag(t.Key); if (s != null && keys.Contains(t.Value)) set[t.Value] = s; }
            foreach (var t in new[] { P(0x118c, "persistentViewModelTag1"), P(0x1190, "persistentWorldModelTag1") })
                if (keys.Contains(t.Value)) set[t.Value] = tag(t.Key) ?? "";
            // after the world tags (debug: explosionTag, grappleStartTag come after worldModelTagLeft): the grapple's tag_grapple
            // (rope start) and tag_fx (BO3's explosionTag values are tag_explosive / tag_fx); set on no other weapon
            foreach (var t in new[] { P(0x11a8, "grappleStartTag"), P(0x11ac, "explosionTag") })
                if (keys.Contains(t.Value)) set[t.Value] = tag(t.Key) ?? "";
            // parent weapon: BO4's base weapon hash (+0x70, e.g. gadget_vision_pulse_mp -> gadget_vision_pulse), only when it isn't
            // the weapon itself (BO3 sets parentWeaponName on variants: lmg_light, pistol_standard...)
            string baseW = HashName(i.W, 0x70);
            if (keys.Contains("parentWeaponName"))
                // BO3 sets it to the base even when that's the weapon's own stem (pistol_standard_mp -> pistol_standard,
                // bare_hands_mp -> bare_hands in BO3's own entries, 2026-11-03)
                set["parentWeaponName"] = baseW.Length > 0 && !baseW.StartsWith("hash_") && baseW != "weapon_null" ? Bo3WeaponRef(baseW) : "";
            // tags hidden on the gun (camo / clan tag plates, scope mounts...): +0x8c8 -> script string list, 0-ended; BO3
            // stores 32 slots, each followed by a literal \r\n
            if (keys.Contains("hideTags"))
            {
                var hide = new List<string>();
                long hp = i.W.Ptr(0x8c8);
                if (Plausible(hp))
                {
                    var hb = Read(hp, 32 * 4);
                    for (int k = 0; k < 32; k++) { if (hb.Int(k * 4) == 0) break; string s = ScrString(hb, k * 4); if (s == null || !(s.StartsWith("tag_") || s.StartsWith("j_"))) break; hide.Add(s); }
                }
                // checked against the gun model's joints: a left-hand gun's are _le (tag_rail_optic_le), while BO4 lists the
                // plain name (smg_handling_t8_lh_zm: tag_rail_optic, tag_sights_off - and leaves out tag_clan_tag, which that
                // gun hasn't got) and resolves it; BO3 needs the joint itself (2026-11-03)
                try
                {
                    long gun = FirstModel(i.W, 0xa70);
                    if (IsModel(gun))
                    {
                        var gj = new HashSet<string>(ReadModelBones(gun).Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
                        var renamed = LeftGunRenames(gun); // this left gun's joints written with _le added
                        for (int k = 0; k < hide.Count; k++)
                            if (renamed.Contains(hide[k]) || (!gj.Contains(hide[k]) && gj.Contains(hide[k] + "_le"))) hide[k] += "_le";
                        // a right-hand gun hides its left partner's renamed joints too (which weapon's list BO3 applies to the
                        // left gun isn't known - a name that isn't there is ignored)
                        string pn = Bo3WeaponRef(HashName(i.W, 0x740));
                        if (pn.Length > 0)
                            foreach (long pw in WeaponHeaders)
                            {
                                if (Bo3WeaponRef(N(Read(pw, 0x10).Hash(0))) != pn) continue;
                                long pg = FirstModel(Read(pw, WeaponSize), 0xa70);
                                if (IsModel(pg) && pg != gun)
                                    foreach (string j in LeftGunRenames(pg))
                                        if (hide.Contains(j) && !hide.Contains(j + "_le") && hide.Count < 32) hide.Add(j + "_le");
                                break;
                            }
                    }
                }
                catch (Exception) { }
                var hs = new StringBuilder();
                for (int k = 0; k < 32; k++) hs.Append(k < hide.Count ? hide[k] : "").Append("\\r\\n");
                set["hideTags"] = hs.ToString();
            }

            // third-person anim set: weapon +0x1354 indexes BO4's gamedata/playeranim/playeranimtypes.txt; BO3 has its own list,
            // so it goes by name (0 = none: BO4's default for the class - the template's stays, as for names BO3 lacks)
            // Offhands keep the template's: BO4 gives its grenades "onehanded", BO3's own zombies grenades are all "default"
            // (its onehanded is the Marshal / hacking tablet). BO4-only sets take the nearest BO3 one.
            int pat = i.W.Int(0x1354);
            if (pat > 0 && pat < Bo4PlayerAnimTypes.Length && keys.Contains("playerAnimType") && !set.ContainsKey("playerAnimType") && i.Gdf != "grenadeweapon")
            {
                string[] allowed;
                string pa = Bo4PlayerAnimTypes[pat];
                switch (pa) { case "hammer": pa = "club"; break; case "katana": case "ninja_blade": pa = "sword"; break; case "tactknife": pa = "singleknife"; break; case "pistol": pa = "default"; break; }
                if (WeaponEnumOptions.TryGetValue(i.Gdf + ".playerAnimType", out allowed) && allowed.Contains(pa)) set["playerAnimType"] = pa;
            }
            // rumbles: fire, then the rest in debug order, BO4 adding an ADS fire rumble (+0xdc8, no BO3 key) - the explosion one
            // checked (launcher barrel_explosion, frag grenade_rumble)
            foreach (var r in new[] { P(0xdc0, "fireRumble"), P(0xdd0, "fireDelayRumble"), P(0xdd8, "meleeImpactRumble"), P(0xde0, "reloadRumble"), P(0xde8, "explosionRumble"), P(0xdf0, "holdFireRumble"), P(0xdf8, "chargeShotMaxLoopRumble") })
                if (keys.Contains(r.Value)) set[r.Value] = SupportRef(Bo4AssetType.Rumble, i.W.Ptr(r.Key));
            string adsRumble = PointedName(i.W.Ptr(0xdc8));
            if (adsRumble.Length > 0) notes.Add("ADS fire rumble " + adsRumble + " (no BO3 key)");

            // numbers from the tunables (ms -> s)
            var numbers = new List<string>();
            if (i.HasT)
            {
                Action<string, int> ms = (k, o) => { int v = i.T.Int(o); if (v >= 0 && keys.Contains(k)) { set[k] = Sec(v); numbers.Add(k); } };
                Action<string, int> num = (k, o) => { int v = i.T.Int(o); if (keys.Contains(k)) { set[k] = v.ToString(); numbers.Add(k); } };
                Action<string, int> fl = (k, o) => { float v = i.T.Float(o); if (!float.IsNaN(v) && keys.Contains(k)) { set[k] = F(v); numbers.Add(k); } };
                num("clipSize", 0xcc0);
                ms("fireTime", 0xd10);
                ms("firstRaiseTime", 0xd20);
                ms("raiseTime", 0xda0); ms("dropTime", 0xcf0); ms("emptyRaiseTime", 0xd04); ms("fireDelay", 0xd08);
                ms("quickRaiseTime", 0xfb0); ms("quickDropTime", 0xfac);
                ms("sprintInTime", 0xff4); ms("sprintLoopTime", 0xffc); ms("sprintOutTime", 0x1000);
                ms("adsTransInTime", 0xc9c); ms("adsTransOutTime", 0xca0);
                if (true) // every reload time as BO4 has it (tube-fed weapons use the start / end ones too)
                {
                    ms("reloadTime", 0xe20); ms("reloadEmptyTime", 0xdc8); ms("reloadAddTime", 0xdb8); ms("reloadEmptyAddTime", 0xdc0);
                }
                if (true)
                {
                    ms("reloadTime", 0xe20); ms("reloadStartTime", 0xe1c); ms("reloadStartAddTime", 0xe18); ms("reloadEndTime", 0xdd4);
                }
                ms("rechamberTime", 0xdb4);
                // ammo in clips (BO3's ammoCountClipRelative), melee
                // ammo: rounds, or clips when the clip-relative flag (bool at +0x10bf) is set - BO3's ammoCountClipRelative
                if (true)
                {
                    bool clipRel = i.T.Byte(0x10bf) != 0;
                    // a left-hand gun starting on less than one clip: BO4's numbers are clips there, flag or not - the Saug's
                    // left hand has start 3 / max 6, flag 0, clip 36, and BO4 starts it on a full 36 (user, in game; the Mk2's
                    // left hand has the flag set). BO3 read them as rounds and started it on 1 (2026-11-03)
                    int startAmmo = i.T.Int(0xe40), clipAmmo = i.T.Int(0xcc0);
                    if (!clipRel && i.InventoryType == "dwlefthand" && startAmmo > 0 && startAmmo < clipAmmo) clipRel = true;
                    if (keys.Contains("ammoCountClipRelative")) set["ammoCountClipRelative"] = clipRel ? "1" : "0";
                    num("maxAmmo", 0xd4c); num("startAmmo", 0xe40);
                }
                // tube reloads: rounds per cycle, rounds on reload start (segmentedReload is with the flags)
                num("reloadAmmoAdd", 0xdbc); num("reloadStartAdd", 0xe14);
                num("meleeDamage", 0xd50); ms("meleeTime", 0xd6c);
                // explosives / projectiles (BO4 ExplosionDamage structs + projectile speed)
                if (i.Gdf != "bulletweapon" && i.Gdf != "dualwieldweapon" && i.Gdf != "meleeweapon")
                {
                    num("explosionInnerDamage", 0x230); num("explosionRadius", 0x240); num("explosionOuterDamage", 0x248);
            // the rest of the four ExplosionDamage {radius, height, damage} structs (BO3 has the same ones), sorted by name from
            // +0x228: inner, inner no-collision, outer, outer no-collision (recon car / SWAT grenade / EMP use no-collision)
            num("explosionRadiusMin", 0x228); num("explosionInnerHeight", 0x22c); num("explosionOuterHeight", 0x244);
            num("explosionNoCollisionInnerRadius", 0x234); num("explosionNoCollisionInnerHeight", 0x238); num("explosionNoCollisionInnerDamage", 0x23c);
            num("explosionNoCollisionOuterRadius", 0x24c); num("explosionNoCollisionOuterHeight", 0x250); num("explosionNoCollisionOuterDamage", 0x254); num("projectileSpeed", 0xd88);
                }

                // damage falloff: points (range, damage) - int[6] at +0xbec (the last is the minimum), ranges float[6] at +0x680
                if (keys.Contains("damage"))
                {
                    string[] dk = { "damage", "damage2", "damage3", "damage4", "damage5", "minDamage" }, rk = { "maxDamageRange", "damageRange2", "damageRange3", "damageRange4", "damageRange5", "minDamageRange" };
                    for (int d = 0; d < 6; d++) { if (keys.Contains(dk[d])) set[dk[d]] = i.T.Int(0xbec + d * 4).ToString(); if (keys.Contains(rk[d])) set[rk[d]] = F(i.T.Float(0x680 + d * 4)); }
                    numbers.Add("damage falloff");
                }

                // spread, kick, sway, ADS (tunables floats - sorted by name like the debug ELF's fields, checked against BO3's stock values)
                foreach (var f in WeaponTunableFloats) fl(f.Value, f.Key);
                foreach (var f in WeaponTunableTimes) ms(f.Value, f.Key);
                foreach (var f in WeaponTunableInts) num(f.Value, f.Key);
                foreach (var f in WeaponAssetFloats) if (keys.Contains(f.Value)) { float v = i.W.Float(f.Key); if (!float.IsNaN(v)) { set[f.Value] = F(v); numbers.Add(f.Value); } }
                // reticle sizes: ints in the weapon asset
                foreach (var f in new[] { P(0x1360, "reticleCenterSize"), P(0x1364, "reticleSideSize") }) if (keys.Contains(f.Value) && i.W.Int(f.Key) > 0) { set[f.Value] = i.W.Int(f.Key).ToString(); numbers.Add(f.Value); }
                // more weapon asset ints: reticle min offset (4 / 10 / 17 = BO3's), start hit points (script table; zm riot shield 1000
                // = BO3's), sound rattle range (script table; gravity slam 300 / 700 = BO3's gravity spikes), indicator radius (buildable
                // piece 120, pineapple gun 300 = BO3's); lock-on sound loop flags (script table, each after its sound)
                foreach (var f in new[] { P(0x1368, "reticleMinOfs"), P(0x136c, "weaponStartHitPoints"), P(0x1378, "soundRattleRangeMin"), P(0x137c, "soundRattleRangeMax"), P(0x1380, "indicatorRadius") })
                    if (keys.Contains(f.Value)) { set[f.Value] = i.W.Int(f.Key).ToString(); numbers.Add(f.Value); }
                foreach (var f in new[] { P(0x13dc, "lockonSeekerSearchSoundLoops"), P(0x13dd, "lockonSeekerLockedSoundLoops"), P(0x13de, "lockonTargetLockedSoundLoops"), P(0x13df, "lockonTargetFiredOnSoundLoops"),
                    P(0x13ed, "usingLeftHandProneIK"), P(0x13e5, "showIndicator"), P(0x13eb, "destroysEquipment"), // contrast-scored (see the tunables flags)
                    P(0x13e6, "antiQuickScope") }) // set on exactly the snipers / tactical rifles
                    if (keys.Contains(f.Value)) { set[f.Value] = i.W.Byte(f.Key) != 0 ? "1" : "0"; numbers.Add(f.Value); }
                // shotgun pellets: per-pellet damage int[6] / ranges float[6] (same falloff layout as the main damage)
                for (int d = 0; d < 6; d++)
                {
                    string dk = "multishotBaseDamage" + (d + 1), rk = "multishotBaseDamageRange" + (d + 1);
                    if (keys.Contains(dk)) set[dk] = i.T.Int(0xf60 + d * 4).ToString();
                    if (keys.Contains(rk)) set[rk] = F(i.T.Float(0x99c + d * 4));
                }
                foreach (var f in WeaponTunableFlags) if (keys.Contains(f.Value)) { set[f.Value] = i.T.Byte(f.Key) != 0 ? "1" : "0"; numbers.Add(f.Value); }
                // canUseInVehicle (+0x10e1) is read only by BO4's gadget code (CanActivateGadget and its neighbour - the exe's two
                // reads of the byte) and is set on nearly every weapon; in BO3 it stops a projectile weapon firing on foot (ray gun:
                // one shot after a sprint, user's in-game bisect 2026-11-03). Written only for gadgets; others keep BO3's 0.
                if (keys.Contains("canUseInVehicle") && i.T.Int(0x3c0) == 0) set["canUseInVehicle"] = "0";
                // A power-melee-loop weapon (BO4: the Scepter of Ra's held beam) is written with BO4's own melee values - no BO3
                // input workarounds (meleeWithLeftHand, swapping the plain / left melee anims, slam-left, slamViewAngle 0 were
                // removed 2026-11-08, user: "this should just be how the exporter works natively"). BO4's inputs (RT = power
                // loop, LT+RT = plain melee, melee button = left power melee) come from the engine DLL. History of the old
                // workarounds: research\weapon_export_decisions.md.
                string pl;
                // a hero (specialist) weapon must never become the player's offhand melee weapon: with disallowUseAsOffhandMelee
                // 0 BO3 makes it ps->meleeWeapon, so every gun's melee became the scepter's (user, 2026-11-05). BO3's own hero
                // weapons (glaives, gravity spikes) all have it 1; BO4's field isn't located yet (0x10f7 was ruled out)
                if (set.TryGetValue("inventoryType", out pl) && pl == "hero" && keys.Contains("disallowUseAsOffhandMelee")) set["disallowUseAsOffhandMelee"] = "1";
                // meleePowerLoopTime is BO4's own value (removed 2026-11-11, user: it was written as the loop anim's length, 0.2 on the
                // scepter, to stop the loop lingering after release in BO3). Both engines' debug code treat it the same:
                // PM_Weapon_MeleePowerLoop sets weaponTime = loop time, and only when it runs out does PM_Weapon check the fire
                // button (loop again / out). The difference is outside the engine - research\weapon_export_decisions.md
                // BO4's "pull out, hold while firing, return on release" (Spectral Shield key, sig_buckler): the fire-delay anim ends exactly
                // where the fire anim starts, and the fire anim ends where the delay anim starts - 3 of the 12 weapons with a delay anim.
                // BO3 would run the delay once, then restart the fire anim every shot, snapping back to idle. Its continuous-fire
                // slots have this in / hold / out shape: delay anim = in; fire anim = out, and = loop too, with the longest loop APE allows, so
                // it stays on the fire anim's first frame, which is the held pose (an empty loop slot drops to idle). No new anims.
                // In-game verified on the shield 2026-11-09 (key holds, door moves with the arm)
                if (keys.Contains("continuousFire") && keys.Contains("contFireLoopAnim") && Plausible(i.W.Ptr(0x8b8)))
                {
                    var animSlots = Read(i.W.Ptr(0x8b8), WeaponViewAnimSlots * 8);
                    long delayAnim = animSlots.Ptr(139 * 8), fireAnim = animSlots.Ptr(135 * 8);
                    float inTime, outTime;
                    if (FireDelayHoldsPose(delayAnim, fireAnim, out inTime, out outTime))
                    {
                        string delayName, fireName;
                        if (set.TryGetValue("fireDelayAnim", out delayName) && set.TryGetValue("fireAnim", out fireName) && delayName.Length > 0 && fireName.Length > 0)
                        {
                            set["continuousFire"] = "1";
                            set["contFireInAnim"] = delayName; set["contFireInTime"] = F(inTime);
                            set["contFireLoopAnim"] = fireName; set["contFireLoopTime"] = "10";
                            set["contFireOutAnim"] = fireName; set["contFireOutTime"] = F(outTime);
                            set["fireDelayAnim"] = ""; set["fireDelay"] = "0";
                        }
                    }
                }
                // BO3's linker rejects additional traces together with penetration
                string addTr, pen;
                if (set.TryGetValue("additionalTracesOffset", out addTr) && addTr != "0" && (set.TryGetValue("penetrateType", out pen) ? pen : tpl.Fields.Where(x => x.Key == "penetrateType").Select(x => x.Value).FirstOrDefault() ?? "none") != "none")
                    set["additionalTracesOffset"] = "0";
                // grenade bounce: tunables +0x08 / +0x10 -> float[40] parallel / perpendicular bounce per surface (surface type order,
                // BO4's semtex = BO3's semtex on every surface); BO3 keys parallel<Surface>Bounce / perpendicular<Surface>Bounce
                var lowerKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var k in keys) lowerKeys[k] = k;
                foreach (var bt in new[] { P(0x08, "parallel"), P(0x10, "perpendicular") })
                {
                    long bp = i.T.Ptr(bt.Key);
                    if (!Plausible(bp)) continue;
                    var bb = Read(bp, SurfaceSoundKeys.Length * 4);
                    for (int k = 0; k < SurfaceSoundKeys.Length; k++) { string real; if (lowerKeys.TryGetValue(bt.Value + SurfaceSoundKeys[k] + "Bounce", out real)) set[real] = F(bb.Float(k * 4)); }
                    numbers.Add(bt.Value + " bounce");
                }
                long locs = i.T.Ptr(0x00);
                if (Plausible(locs))
                {
                    var lb = Read(locs, WeaponHitLocations.Length * 4);
                    for (int k = 0; k < WeaponHitLocations.Length; k++) if (keys.Contains(WeaponHitLocations[k])) { set[WeaponHitLocations[k]] = F(lb.Float(k * 4)); numbers.Add(WeaponHitLocations[k]); }
                }
                foreach (var v in WeaponTunableVectors)
                {
                    string[] axes = v.Value.EndsWith("Rot") ? new[] { "P", "Y", "R" } : new[] { "F", "R", "U" };
                    for (int k = 0; k < 3; k++) fl(v.Value + axes[k], v.Key + k * 4);
                }
            }

            // BO3 shares ammo between weapons with the same ammo / clip name - give the weapon its own
            string own = Bo3WeaponRef(i.Name);
            // ...except a left-hand gun, which draws on its right-hand partner's (W+0x740) stock - one stock for both guns, as
            // BO4 plays it (user, 2026-11-03) and BO3's special_crossbowlh_zm does (ammoName special_crossbow); clips stay apart
            string stockOf = own;
            if (i.InventoryType == "dwlefthand")
            {
                string partner = Bo3WeaponRef(HashName(i.W, 0x740));
                if (partner.Length > 0 && !partner.StartsWith("hash_")) stockOf = partner;
            }
            if (keys.Contains("ammoName")) set["ammoName"] = stockOf;
            if (keys.Contains("clipName")) set["clipName"] = own;

            // camo: BO4's camo table isn't exported yet - the template's stays so the weapon links
            string camo = PointedName(i.W.Ptr(0xa28));
            if (camo.Length > 0) notes.Add("BO4 camo table " + camo + " (camo tables aren't exported yet - camo is left as the template's)");

            var fields = new List<KeyValuePair<string, string>>();
            var done = new HashSet<string>();
            foreach (var f in tpl.Fields)
            {
                string v;
                fields.Add(new KeyValuePair<string, string>(f.Key, set.TryGetValue(f.Key, out v) ? v : f.Value));
                done.Add(f.Key);
            }
            foreach (var k in new[] { "weaponType", "weaponClass", "inventoryType", "fireType" })
                if (!done.Contains(k) && set.ContainsKey(k)) fields.Add(new KeyValuePair<string, string>(k, set[k]));

            var sb = new StringBuilder();
            sb.AppendLine("// BO4 weapon " + i.Name + " -> BO3 " + i.Gdf + " " + Bo3WeaponName(i.Name) + " (" + i.WeaponType + ", " + i.WeaponClass + ", " + i.FireType + ", " + i.InventoryType + ")");
            if (i.Script) sb.AppendLine("// BO4 SCRIPT weapon (weapType 9): its engine fires no bullet - its script does the damage / effects. BO3 has no script type, so it's written as bullet (listed in t8_weapons.txt for the t8_melee DLL).");
            if (i.Bo4MeleeLayout) sb.AppendLine("// BO4 specialist melee layout (+0x115D): both triggers = plain melee, melee button = left power melee - BO3 has no key for it (listed in t8_weapons.txt for the t8_melee DLL).");
            if (i.FireVariantOpts.Length > 0) sb.AppendLine("// BO4 fire anim variants (+0x1370 count 2, +0x1374 mode): every other shot plays the second one (" + string.Join(", ", i.FireVariantAnims.Values.Distinct()) + "). BO3 has no variant slots and its linker drops left-hand anims on this weapon, so the t8_melee DLL puts it in the left-hand slot(s) " + string.Join(" / ", i.FireVariantAnims.Keys) + " at runtime and alternates (t8_weapons.txt [fire_variants]). Add xanim," + string.Join(" / xanim,", i.FireVariantAnims.Values.Distinct()) + " to the zone.");
            sb.AppendLine("// From BO4: type / class / fire / inventory, models, anims (BO3 keys only - " + bo4Only + " BO4-only anims are in the raw export), sounds,");
            sb.AppendLine("// effects, impact type, fire rumble and " + numbers.Count + " numbers from its tunables (clip, ammo, damage falloff, fire / reload / raise / drop / ADS / sprint / crawl / swim times,");
            sb.AppendLine("// gun / view kick, hip / ADS spread, sway, viewmodel stance offsets, hit location multipliers, explosions, main flags, IK / stow / weapon rest).");
            sb.AppendLine("// Keys not listed above keep BO3's " + tpl.Name + " values (BO4 has no equivalent, or it isn't decoded yet).");
            if (i.ViewModel != null && i.ViewModel.StartsWith("hash_") || i.WorldModel != null && i.WorldModel.StartsWith("hash_"))
                sb.AppendLine("// Models / anims the hash lists don't have are named hash_<hash>, as this exporter's model / anim exports write them.");
            foreach (var n in notes) sb.AppendLine("// " + n);
            return new WeaponBuild { Info = i, Fields = fields, Comment = sb.ToString() };
        }

        JObj RawWeapon(long header)
        {
            var i = ReadWeapon(header);
            var o = new JObj();
            o.Add("name", i.Name);
            o.Add("weapType", i.Type); o.Add("weapClass", i.Class); o.Add("fireType", i.Fire); o.Add("inventoryType", i.Inventory);
            o.Add("bo3Gdf", i.Gdf);
            o.Add("viewModel", i.ViewModel ?? ""); o.Add("worldModel", i.WorldModel ?? "");
            o.Add("models", i.Models.Cast<object>().ToList());

            // every XHash slot (names, sounds), with the field name where known
            var named = WeaponSounds.Concat(WeaponBo4OnlyHashes).ToDictionary(p => p.Key, p => p.Value);
            named[0x00] = "name"; named[0x10] = "modeIndependentName"; named[0x30] = "altWeapon"; named[0x50] = "nextChargeLevelWeapon";
            named[0x60] = "attachmentUnique"; named[0x740] = "dualWieldWeapon";
            var hashes = new List<object>();
            for (int off = 0; off < 0x8b0; off += 0x10)
            {
                long h = i.W.Hash(off);
                if (h == 0) continue;
                var e = new JObj(); string k;
                e.Add("offset", "0x" + off.ToString("x")); e.Add("field", named.TryGetValue(off, out k) ? k : ""); e.Add("value", N(h));
                hashes.Add(e);
            }
            o.Add("hashes", hashes);

            // every anim slot, with its BO3 key or "bo4 only"
            var anims = new List<object>();
            long table = i.W.Ptr(0x8b8);
            if (Plausible(table))
            {
                var tb = Read(table, WeaponAnimSlots * 8);
                for (int s = 0; s < WeaponAnimSlots; s++)
                {
                    string a = AnimName(tb.Ptr(s * 8));
                    if (a.Length == 0) continue;
                    var e = new JObj(); string k;
                    e.Add("slot", s);
                    e.Add("bo3Key", s >= WeaponViewAnimSlots ? "third person (bo4 only)" : WeaponAnimKeys.TryGetValue(s, out k) ? k : "bo4 only");
                    e.Add("anim", a);
                    anims.Add(e);
                }
            }
            o.Add("anims", anims);

            // gestures (BO4 blends these over the weapon's anims: slide, mantle, swim, prone transitions)
            var gestures = new List<object>();
            long gt = i.W.Ptr(0x968);
            if (Plausible(gt))
            {
                var g = Read(gt, 8 * 8);
                for (int s = 0; s < 8; s++)
                {
                    long p = g.Ptr(s * 8);
                    if (!Plausible(p)) continue;
                    var gb = Read(p, 0x110);
                    var e = new JObj();
                    e.Add("slot", s); e.Add("gesture", N(gb.Hash(0)));
                    var ga = new List<object>();
                    for (int a = 0x20; a < 0x108; a += 8) { string n = AnimName(gb.Ptr(a)); if (n.Length > 0) ga.Add("+0x" + a.ToString("x") + " " + n); }
                    e.Add("anims", ga);
                    gestures.Add(e);
                }
            }
            o.Add("gestures", gestures);

            // pointers: effects / other named assets
            var ptrs = new List<object>();
            for (int off = 0x8b0; off < WeaponSize; off += 8)
            {
                long p = i.W.Ptr(off);
                if (!Plausible(p)) continue;
                string n;
                try { n = PointedName(p); } catch (Exception) { continue; }
                if (n.Length == 0) continue;
                var e = new JObj(); e.Add("offset", "0x" + off.ToString("x")); e.Add("name", n); ptrs.Add(e);
            }
            o.Add("pointers", ptrs);

            // tunables: every non-zero word, as int and float
            if (i.HasT)
            {
                o.Add("tunables", HashName(i.T, 0x40));
                var words = new List<object>();
                for (int off = 0x60; off < WeaponTunablesSize; off += 4)
                {
                    if (i.T.UInt(off) == 0) continue;
                    var w = new JObj(); w.Add("offset", "0x" + off.ToString("x")); w.Add("int", i.T.Int(off)); w.Add("float", i.T.Float(off)); words.Add(w);
                }
                o.Add("tunableWords", words);
            }
            return o;
        }
    }
}
