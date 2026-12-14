#using scripts\codescripts\struct;
#using scripts\shared\callbacks_shared;
#using scripts\shared\system_shared;
#using scripts\shared\util_shared;

#insert scripts\shared\shared.gsh;
#insert scripts\shared\version.gsh;

#namespace t8_zm_raygun_mk2_beam;

// Draws BO4's Ray Gun Mk2 beam from a gun to where its shot lands, entirely on this client - no server script, nothing extra
// over the network: the end point is traced here and marked with a client-only model.
// - this client's own player: its clip is watched every frame, so the beam appears with the shot (camera aim, like the bullet)
// - other players: their client entity's weapon_fired notify, traced from their gun's tag_flash (BO3's own csc only listens
//   for it on vehicles - if the engine doesn't send it for players, other players' beams just don't show)
// BO4 fades the beam over 750 ms; BO3's BeamKill removes it at once

#define MK2_BEAM_BASE_NAME  "hash_796e95c9bacf6b39"
#define MK2_BEAM_X_NAME     "hash_14008bc9255fc567"
#define MK2_BEAM_TIME       0.75
#define MK2_BEAM_RANGE      20000

// Where this client's own beam starts, in camera space (forward, right, up): BO3's script can't read the viewmodel's
// tag_flash (the player's own tag_flash is the hidden third-person gun - "nowhere near"), so the first-person muzzle is
// placed at a fixed offset from the camera. Right is mirrored for the left gun. Tune these if the start sits off the barrel
#define MK2_MUZZLE_HIP      ( 30, 7, -6 )
#define MK2_MUZZLE_ADS      ( 30, 0, -3 )

REGISTER_SYSTEM( "t8_zm_raygun_mk2_beam", &__init__, undefined )

function __init__()
{
    callback::on_localplayer_spawned( &watch_own_shots );
    callback::on_spawned( &watch_other_shots );
}

// ---- other players (this client's own player comes from watch_own_shots)

function watch_other_shots( localclientnum )
{
    if ( self IsLocalPlayer() )
        return;
    self notify( "t8_mk2_beam_other" );
    self endon( "t8_mk2_beam_other" );
    self endon( "entityshutdown" );

    while ( true )
    {
        self waittill( "weapon_fired", w_weapon );
        if ( !isdefined( w_weapon ) )
            w_weapon = self.weapon;
        if ( !isdefined( w_weapon ) || !IsSubStr( w_weapon.name, "ray_gun_mk2" ) )
            continue;
        str_beam = MK2_BEAM_BASE_NAME;
        if ( IsSubStr( w_weapon.name, "ray_gun_mk2x" ) )
            str_beam = MK2_BEAM_X_NAME;
        str_tag = "tag_flash";
        if ( IsSubStr( w_weapon.name, "_lh" ) )
            str_tag = "tag_flash_le";
        self other_shot( localclientnum, str_tag, str_beam );
    }
}

function other_shot( localclientnum, str_tag, str_beam )
{
    v_start = self GetTagOrigin( str_tag );
    if ( !isdefined( v_start ) )
        return;
    v_end = v_start + VectorScale( AnglesToForward( self GetTagAngles( str_tag ) ), MK2_BEAM_RANGE );
    level thread draw_beam( localclientnum, v_start, BulletTrace( v_start, v_end, false, self )[ "position" ], str_beam );
}

// ---- this client's own player: a shot = the clip going down

function watch_own_shots( localclientnum )
{
    self notify( "t8_mk2_beam_own" );
    self endon( "t8_mk2_beam_own" );
    self endon( "entityshutdown" );

    w_last = undefined;
    n_last = 0;
    n_last_lh = 0;
    while ( true )
    {
        w_weapon = GetCurrentWeapon( localclientnum );
        if ( isdefined( w_weapon ) && IsSubStr( w_weapon.name, "ray_gun_mk2" ) )
        {
            str_beam = MK2_BEAM_BASE_NAME;
            if ( IsSubStr( w_weapon.name, "ray_gun_mk2x" ) )
                str_beam = MK2_BEAM_X_NAME;
            w_lh = undefined;
            if ( isdefined( w_weapon.dualWieldWeapon ) && w_weapon.dualWieldWeapon.name != "none" )
                w_lh = w_weapon.dualWieldWeapon;

            n_clip = GetWeaponAmmoClip( localclientnum, w_weapon );
            n_clip_lh = 0;
            if ( isdefined( w_lh ) )
                n_clip_lh = GetWeaponAmmoClip( localclientnum, w_lh );

            if ( isdefined( w_last ) && w_last == w_weapon )
            {
                for ( i = n_clip; i < n_last; i++ )
                    self own_shot( localclientnum, "tag_flash", str_beam );
                for ( i = n_clip_lh; i < n_last_lh; i++ )
                    self own_shot( localclientnum, "tag_flash_le", str_beam );
            }
            w_last = w_weapon;
            n_last = n_clip;
            n_last_lh = n_clip_lh;
        }
        else
            w_last = undefined;
        WAIT_CLIENT_FRAME;
    }
}

function own_shot( localclientnum, str_tag, str_beam )
{
    v_cam = GetCamPosByLocalClientNum( localclientnum );
    v_angles = GetCamAnglesByLocalClientNum( localclientnum );
    v_forward = AnglesToForward( v_angles );
    v_end = v_cam + VectorScale( v_forward, MK2_BEAM_RANGE );

    v_offset = MK2_MUZZLE_HIP;
    if ( IsADS( localclientnum ) )
        v_offset = MK2_MUZZLE_ADS;
    n_right = v_offset[ 1 ];
    if ( str_tag == "tag_flash_le" )
        n_right = 0 - n_right;
    v_start = v_cam + VectorScale( v_forward, v_offset[ 0 ] ) + VectorScale( AnglesToRight( v_angles ), n_right ) + VectorScale( AnglesToUp( v_angles ), v_offset[ 2 ] );

    level thread draw_beam( localclientnum, v_start, BulletTrace( v_cam, v_end, false, self )[ "position" ], str_beam );
}

// ---- the beam: where the gun was when it fired -> where the shot landed. Both ends are client-only markers left in the
// world (BO4's beam stays where it was fired - launched from the gun's tag it followed the player for its 0.75 s)

function draw_beam( localclientnum, v_start, v_end, str_beam )
{
    mdl_start = util::spawn_model( localclientnum, "tag_origin", v_start );
    mdl_end = util::spawn_model( localclientnum, "tag_origin", v_end );
    if ( isdefined( mdl_start ) && isdefined( mdl_end ) )
    {
        n_beam = BeamLaunch( localclientnum, mdl_start, "tag_origin", mdl_end, "tag_origin", str_beam );
        wait MK2_BEAM_TIME;
        BeamKill( localclientnum, n_beam );
    }
    if ( isdefined( mdl_start ) )
        mdl_start Delete();
    if ( isdefined( mdl_end ) )
        mdl_end Delete();
}
