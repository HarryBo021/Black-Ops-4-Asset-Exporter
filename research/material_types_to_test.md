# BO4 material types to test

For each type: make a BO3 material named `mtl_test_<type>` with that **Material Type**, give every setting a unique value (see below), put it on any model in zm_brutus, compile, then tell me which ones are done.

**Unique values** - no 0, 1 or defaults, and never the same number twice:
- colours: each channel different, e.g. 64 128 191 / 200 150 100 / 30 90 160 / 220 40 120
- numbers: e.g. 3.5, 7, 0.123, 2.25, 0.37, 11, 5.5, 0.81 ...
- tick boxes: tick some, leave others off (note which)

Ordered by how many BO4 materials use the type. `Variants` = how many different layouts BO4 has for it.

## Model materials (mc/) - available in BO3

| Done | Material Type | BO4 materials | Variants | Status |
|---|---|---:|---:|---|
| [ ] | `lit` | 11547 | 228 | common block decoded (colour tint, normal height, gloss range); spec tint variants still unknown |
| [x] | `lit_emissive` | 1987 | 122 | test done - only the Brutus eyes variant decoded so far |
| [ ] | `lit_weapon_camo` | 581 | 20 |  |
| [ ] | `lit_micro_tiled` | 571 | 25 |  |
| [ ] | `lit_transparent` | 465 | 61 |  |
| [ ] | `hair` | 304 | 7 |  |
| [ ] | `reticle_dynamic_post_blur` | 286 | 2 |  |
| [ ] | `glass` | 278 | 32 |  |
| [ ] | `skin` | 273 | 11 |  |
| [ ] | `lit_decal_plus` | 238 | 2 |  |
| [ ] | `lit_backlit` | 158 | 17 |  |
| [ ] | `lit_decal_normal_ao` | 126 | 1 |  |
| [ ] | `vegetation` | 102 | 8 |  |
| [ ] | `lit_decal_advanced_fullspec` | 85 | 4 |  |
| [ ] | `cloth` | 74 | 12 |  |
| [ ] | `lit_decal_diffuse_reveal` | 71 | 2 |  |
| [ ] | `lit_decal_diffuse_normal` | 66 | 1 |  |
| [ ] | `lit_flag` | 66 | 7 |  |
| [ ] | `hud_outline_model` | 43 | 13 |  |
| [ ] | `eye` | 31 | 2 |  |
| [ ] | `lit_detail_decal_advanced` | 27 | 2 |  |
| [ ] | `lit_transparent_micro_tile_mix` | 17 | 6 |  |
| [ ] | `lit_detail_decal_plus` | 10 | 1 |  |
| [ ] | `ui_3d_viewmodel` | 9 | 1 |  |
| [ ] | `lit_transparent_backlit` | 6 | 2 |  |
| [ ] | `lit_emissive_aberration` | 6 | 1 |  |
| [ ] | `cloaking` | 5 | 1 |  |
| [ ] | `hair_opaque` | 5 | 2 |  |
| [ ] | `lit_paintshop_forward` | 3 | 1 |  |
| [ ] | `sky_latlong_hdr` | 3 | 2 |  |
| [ ] | `hacked` | 3 | 1 |  |
| [ ] | `lit_decal_metallic_fullspec` | 2 | 1 |  |
| [ ] | `thermal_scope` | 2 | 2 |  |
| [ ] | `set_stencil_128` | 2 | 1 |  |
| [ ] | `shock_field` | 1 | 1 |  |
| [ ] | `lit_water_sim_flow_normal_only_sun_expensive` | 1 | 1 |  |
| [ ] | `lit_decal_ao` | 1 | 1 |  |
| [ ] | `lit_emissive_synapse` | 1 | 1 |  |
| [ ] | `fxanim_decal_plus` | 1 | 1 |  |
| [ ] | `ui_3d` | 1 | 1 |  |
| [ ] | `lit_backlit_scroll` | 1 | 1 |  |
| [ ] | `lit_decal_offsets_plus` | 1 | 1 |  |
| [ ] | `emissive_add` | 1 | 1 |  |
| [ ] | `emissive_passthrough` | 1 | 1 |  |

## Other classes - available in BO3 (UI / post-FX / misc)

| Done | Material Type | BO4 materials | Variants | Status |
|---|---|---:|---:|---|
| [ ] | `2d_blend` | 199 | 1 |  |
| [ ] | `2d_add` | 21 | 1 |  |
| [ ] | `reveal_blend` | 17 | 17 |  |
| [ ] | `alpha_blend` | 15 | 12 |  |
| [ ] | `dni_interference` | 6 | 4 |  |
| [ ] | `2d_replace` | 5 | 1 |  |
| [ ] | `feedback_blood` | 4 | 2 |  |
| [ ] | `create_lut2dv` | 4 | 1 |  |
| [ ] | `postfx_keyline_frontend` | 3 | 1 |  |
| [ ] | `postfx_catseye` | 3 | 1 |  |
| [ ] | `uie_scene_blur_pass_2` | 2 | 1 |  |
| [ ] | `uie_tile_scroll` | 2 | 2 |  |
| [ ] | `uie_gradient` | 2 | 2 |  |
| [ ] | `vision_pulse` | 2 | 2 |  |
| [ ] | `lut_alt` | 2 | 1 |  |
| [ ] | `uie_flipbook_animated` | 2 | 2 |  |
| [ ] | `uie_wipe_delta` | 2 | 2 |  |
| [ ] | `ev_interference` | 2 | 1 |  |
| [ ] | `uie_flipbook` | 2 | 2 |  |
| [ ] | `out_of_bounds` | 2 | 2 |  |
| [ ] | `uie_elliptical_ring` | 2 | 2 |  |
| [ ] | `postfx_hitzone` | 2 | 1 |  |
| [ ] | `uie_wipe` | 2 | 2 |  |
| [ ] | `sprite_dirt` | 2 | 2 |  |
| [ ] | `uie_scanlines` | 2 | 2 |  |
| [ ] | `screen_refract_blur` | 2 | 1 |  |
| [ ] | `cinematic_mp4_srgb` | 1 | 1 |  |
| [ ] | `uie_rocket_launcher_lockon` | 1 | 1 |  |
| [ ] | `adsblur_large_y` | 1 | 1 |  |
| [ ] | `ssao_debug` | 1 | 1 |  |
| [ ] | `adsblur_update` | 1 | 1 |  |
| [ ] | `uie_aberration` | 1 | 1 |  |
| [ ] | `feedbackreplacegamma2` | 1 | 1 |  |
| [ ] | `adsblur_large_x` | 1 | 1 |  |
| [ ] | `ssao_gtao_ultra` | 1 | 1 |  |
| [ ] | `filter_symmetric_6` | 1 | 1 |  |
| [ ] | `mblur_low` | 1 | 1 |  |
| [ ] | `adsblur_small` | 1 | 1 |  |
| [ ] | `composite_fx` | 1 | 1 |  |
| [ ] | `postfx_uihud` | 1 | 1 |  |
| [ ] | `bloom_apply_lut_lens_distortion_by` | 1 | 1 |  |
| [ ] | `ssao_gtao_med` | 1 | 1 |  |
| [ ] | `lens_distortion_rc` | 1 | 1 |  |
| [ ] | `dof_far_coc` | 1 | 1 |  |
| [ ] | `dof_final_blend_peaking` | 1 | 1 |  |
| [ ] | `uie_digital_noise` | 1 | 1 |  |
| [ ] | `filter_symmetric_3` | 1 | 1 |  |
| [ ] | `shell_shock_flashed` | 1 | 1 |  |
| [ ] | `resample_video_r709_f` | 1 | 1 |  |
| [ ] | `cinematic_mp4` | 1 | 1 |  |
| [ ] | `filter_symmetric_7` | 1 | 1 |  |
| [ ] | `dof_near_coc_blur_x` | 1 | 1 |  |
| [ ] | `volumetric_light_sun_skip_samples` | 1 | 1 |  |
| [ ] | `mblur_tile_downsample_1` | 1 | 1 |  |
| [ ] | `postfx_radioactive` | 1 | 1 |  |
| [ ] | `uie_fractal` | 1 | 1 |  |
| [ ] | `mblur_medium` | 1 | 1 |  |
| [ ] | `flir` | 1 | 1 |  |
| [ ] | `postfx_keyline_zombies_friendly` | 1 | 1 |  |
| [ ] | `bloom_downsample_lx` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_x_l3` | 1 | 1 |  |
| [ ] | `uie_smoke` | 1 | 1 |  |
| [ ] | `uie_pixel_tear` | 1 | 1 |  |
| [ ] | `passthru_alpha` | 1 | 1 |  |
| [ ] | `postfx_codcaster_keyline` | 1 | 1 |  |
| [ ] | `postfx_circlemask` | 1 | 1 |  |
| [ ] | `postfx_fsblur` | 1 | 1 |  |
| [ ] | `uie_aberration_no_blur` | 1 | 1 |  |
| [ ] | `resample_cubic_final` | 1 | 1 |  |
| [ ] | `scene_blur_upsample` | 1 | 1 |  |
| [ ] | `uie_scene_blur_pass_1` | 1 | 1 |  |
| [ ] | `ssao_denoiser_spatial_temporal_t2x_1` | 1 | 1 |  |
| [ ] | `volumetric_light_sun` | 1 | 1 |  |
| [ ] | `dof_near_coc_upsample_mix` | 1 | 1 |  |
| [ ] | `darken_screen` | 1 | 1 |  |
| [ ] | `uie_aberration_cheap_blur` | 1 | 1 |  |
| [ ] | `dof_downsample_rgb_coc_mip1` | 1 | 1 |  |
| [ ] | `filter_symmetric_8` | 1 | 1 |  |
| [ ] | `passthru_setalpha` | 1 | 1 |  |
| [ ] | `postfx_cleanse` | 1 | 1 |  |
| [ ] | `resample_dfe_color_circle` | 1 | 1 |  |
| [ ] | `filter_symmetric_5` | 1 | 1 |  |
| [ ] | `resample_shift` | 1 | 1 |  |
| [ ] | `underwater_blur_downsample` | 1 | 1 |  |
| [ ] | `bloom_blur_y` | 1 | 1 |  |
| [ ] | `dof_blur_upsample_mip1` | 1 | 1 |  |
| [ ] | `vcolor_update` | 1 | 1 |  |
| [ ] | `uie_expensive_blur` | 1 | 1 |  |
| [ ] | `volumetric_accumulated_light_scatter_apply` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_y_l3` | 1 | 1 |  |
| [ ] | `underwater_blur_upsample` | 1 | 1 |  |
| [ ] | `zombie_blood` | 1 | 1 |  |
| [ ] | `uie_comms_radial_distortion` | 1 | 1 |  |
| [ ] | `mblur_high` | 1 | 1 |  |
| [ ] | `scene_blur_x` | 1 | 1 |  |
| [ ] | `ssao_denoiser_spatial_temporal_t2x_2` | 1 | 1 |  |
| [ ] | `uie_fractal_string_reveal` | 1 | 1 |  |
| [ ] | `resolve_color` | 1 | 1 |  |
| [ ] | `skin_hblur_ps` | 1 | 1 |  |
| [ ] | `dof_downsample_rgb_coc_mip0` | 1 | 1 |  |
| [ ] | `shell_shock` | 1 | 1 |  |
| [ ] | `uie_aar_segment` | 1 | 1 |  |
| [ ] | `postfx_electrified` | 1 | 1 |  |
| [ ] | `bloom_apply_lut_lens_distortion_rc` | 1 | 1 |  |
| [ ] | `scene_blur_downsample` | 1 | 1 |  |
| [ ] | `postfx_keyline_depth` | 1 | 1 |  |
| [ ] | `postfx_wobble` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_y_l5` | 1 | 1 |  |
| [ ] | `postfx_blur_gaussian` | 1 | 1 |  |
| [ ] | `uie_emp` | 1 | 1 |  |
| [ ] | `uie_aberration_blur_only` | 1 | 1 |  |
| [ ] | `volumetric_light_unified` | 1 | 1 |  |
| [ ] | `lens_distortion_debug` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_y_l4` | 1 | 1 |  |
| [ ] | `scene_blur_y` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_x_l4` | 1 | 1 |  |
| [ ] | `bloom_blur_x` | 1 | 1 |  |
| [ ] | `uie_tile_scroll_animated` | 1 | 1 |  |
| [ ] | `bloom_downsample_convolution` | 1 | 1 |  |
| [ ] | `dof_ads_near_coc` | 1 | 1 |  |
| [ ] | `postfx_keyline_zombies` | 1 | 1 |  |
| [ ] | `lensflare_query` | 1 | 1 |  |
| [ ] | `filter_symmetric_2` | 1 | 1 |  |
| [ ] | `bloom_apply_lut` | 1 | 1 |  |
| [ ] | `ssao_denoiser_spatial_temporal_1x_2` | 1 | 1 |  |
| [ ] | `adsblur_downsample` | 1 | 1 |  |
| [ ] | `uie_bow_launcher_reticle` | 1 | 1 |  |
| [ ] | `underwater_blur_x` | 1 | 1 |  |
| [ ] | `postfx_xray` | 1 | 1 |  |
| [ ] | `postfx_radialpulse` | 1 | 1 |  |
| [ ] | `postfx_transported` | 1 | 1 |  |
| [ ] | `postfx_dragonstrike` | 1 | 1 |  |
| [ ] | `dof_blur_smooth` | 1 | 1 |  |
| [ ] | `dof_blur_mip1` | 1 | 1 |  |
| [ ] | `smaa_pass3_work_queue_hq` | 1 | 1 |  |
| [ ] | `2d_multiply` | 1 | 1 |  |
| [ ] | `postfx_thermal` | 1 | 1 |  |
| [ ] | `skin_composite_ps` | 1 | 1 |  |
| [ ] | `resample_dfe_downsample` | 1 | 1 |  |
| [ ] | `emblem` | 1 | 1 |  |
| [ ] | `postfx_heatpulse` | 1 | 1 |  |
| [ ] | `ssao_denoiser_spatial` | 1 | 1 |  |
| [ ] | `uie_blackhat_waveform` | 1 | 1 |  |
| [ ] | `resample_dfe_outline` | 1 | 1 |  |
| [ ] | `speed_burst` | 1 | 1 |  |
| [ ] | `tactical_damage` | 1 | 1 |  |
| [ ] | `uie_mosaic` | 1 | 1 |  |
| [ ] | `dof_ads_near_scope_coc` | 1 | 1 |  |
| [ ] | `skin_vblur_ps` | 1 | 1 |  |
| [ ] | `passthru_vertalpha` | 1 | 1 |  |
| [ ] | `dof_near_coc_blur_y` | 1 | 1 |  |
| [ ] | `resample_linear_clamp` | 1 | 1 |  |
| [ ] | `lensflare_query_debug` | 1 | 1 |  |
| [ ] | `postfx_speedblur` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_x_l5` | 1 | 1 |  |
| [ ] | `postfx_cleansepulse` | 1 | 1 |  |
| [ ] | `underwater_blur_y` | 1 | 1 |  |
| [ ] | `volumetric_light_upsample` | 1 | 1 |  |
| [ ] | `resample_final_fullbright` | 1 | 1 |  |
| [ ] | `postfx_aberration` | 1 | 1 |  |
| [ ] | `adsblur_downsample_scope` | 1 | 1 |  |
| [ ] | `postfx_infrared` | 1 | 1 |  |
| [ ] | `dof_ads_combine_near_far_scope_coc` | 1 | 1 |  |
| [ ] | `resample_video_srgb_cb` | 1 | 1 |  |
| [ ] | `resample_final_bm_null` | 1 | 1 |  |
| [ ] | `uie_mosaic_scene` | 1 | 1 |  |
| [ ] | `filter_symmetric_4` | 1 | 1 |  |
| [ ] | `lensflare` | 1 | 1 |  |
| [ ] | `filter_symmetric_1` | 1 | 1 |  |
| [ ] | `dof_blur_mip0` | 1 | 1 |  |
| [ ] | `uie_scene_blur_pass_1_nineslice` | 1 | 1 |  |
| [ ] | `dof_final_blend_hi` | 1 | 1 |  |
| [ ] | `uie_feather_edges` | 1 | 1 |  |
| [ ] | `dof_ads_combine_near_far_coc` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_x_l1` | 1 | 1 |  |
| [ ] | `resample_final_bm` | 1 | 1 |  |
| [ ] | `postfx_keyline` | 1 | 1 |  |
| [ ] | `postfx_thermal_scanlines` | 1 | 1 |  |
| [ ] | `resample_video_r709_l` | 1 | 1 |  |
| [ ] | `mblur_tile_downsample_0` | 1 | 1 |  |
| [ ] | `ssao_gtao_high` | 1 | 1 |  |
| [ ] | `default` | 1 | 1 |  |
| [ ] | `resolve_depth` | 1 | 1 |  |
| [ ] | `volumetric_light_half_res_apply` | 1 | 1 |  |
| [ ] | `bloom_apply_lut_lens_distortion_debug` | 1 | 1 |  |
| [ ] | `zm_screen_warp` | 1 | 1 |  |
| [ ] | `resample_final` | 1 | 1 |  |
| [ ] | `uie_ekg` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_y_l1` | 1 | 1 |  |
| [ ] | `sprite_blood` | 1 | 1 |  |
| [ ] | `ssao_gtao_low` | 1 | 1 |  |
| [ ] | `postfx_chaser` | 1 | 1 |  |
| [ ] | `postfx_motionpulse` | 1 | 1 |  |
| [ ] | `drowntown` | 1 | 1 |  |
| [ ] | `ssao_denoiser_spatial_temporal_1x_1` | 1 | 1 |  |
| [ ] | `volumetric_light_apply` | 1 | 1 |  |
| [ ] | `screenshot` | 1 | 1 |  |
| [ ] | `postfx_weakpoint` | 1 | 1 |  |
| [ ] | `postfx_eacpath` | 1 | 1 |  |
| [ ] | `dof_final_blend_lo` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_x_l2` | 1 | 1 |  |
| [ ] | `cinematic_mp4_add` | 1 | 1 |  |
| [ ] | `lens_distortion_by` | 1 | 1 |  |
| [ ] | `lensflare_debug` | 1 | 1 |  |
| [ ] | `volumetric_light_skip_samples` | 1 | 1 |  |
| [ ] | `uie_fractal_reveal_grid` | 1 | 1 |  |
| [ ] | `uie_slice` | 1 | 1 |  |
| [ ] | `volumetric_light` | 1 | 1 |  |
| [ ] | `dof_combine_near_far_coc` | 1 | 1 |  |
| [ ] | `postfx_randomfade` | 1 | 1 |  |
| [ ] | `dof_near_coc_downsample` | 1 | 1 |  |
| [ ] | `bloom_blur_mip_y_l2` | 1 | 1 |  |
| [ ] | `mblur_tile_neighbor` | 1 | 1 |  |
| [ ] | `postfx_edge` | 1 | 1 |  |
| [ ] | `dof_near_coc_` | 1 | 1 |  |

## BO4-only types (no BO3 equivalent - can't be tested this way)

- `mc/lit_micro_tile_mix` - 4837 materials
- `mc/hair_cinematic` - 342 materials
- `mc/tools_blend` - 28 materials
- `-/uie_extracam` - 5 materials
- `-/2d_minimap` - 4 materials
- `-/uie_feather` - 3 materials
- `mc/sonar_frontend_breakup` - 3 materials
- `-/uie_clock` - 3 materials
- `-/uie_angled_wipe` - 3 materials
- `mc/water_shore` - 2 materials
- `-/tools_blend` - 2 materials
- `-/shadowoverlay` - 2 materials
- `-/fontcache_blend` - 2 materials
- `-/sprite_rain` - 2 materials
- `-/uie_nineslice` - 2 materials
- `-/2d_minimap_overlay` - 1 materials
- `-/smaa_pass2` - 1 materials
- `-/tools_replace` - 1 materials
- `-/line_nodepth` - 1 materials
- `-/line` - 1 materials
- `-/composite_result` - 1 materials
- `-/floatz_writedepth` - 1 materials
- `-/shadowoverlay_cube` - 1 materials
- `-/permute_debug_counts` - 1 materials
- `mc/tools_replace` - 1 materials
- `mc/power_armor` - 1 materials
- `-/2d_minimap_emp` - 1 materials
- `-/smaa_pass3_work_queue` - 1 materials
- `-/floatz_writedepth_omni` - 1 materials
- `-/depth_clear` - 1 materials
- `-/cinematic` - 1 materials
- `-/smaa_pass4` - 1 materials
- `mc/cloaking_fade` - 1 materials
- `-/color_clear_stenciled` - 1 materials
- `mc/depth_only` - 1 materials
- `-/lensflare_add_nodepth` - 1 materials
- `-/stenciloverlay` - 1 materials
- `-/motion_vector_debug` - 1 materials
- `mc/lit_water_sim_flow_normal_only_sun_and_only_global_probe` - 1 materials
- `mc/shadowcaster` - 1 materials
- `-/smaa_pass1` - 1 materials
- `-/color_clear` - 1 materials
- `-/point` - 1 materials
- `-/set_stencil` - 1 materials
- `-/smaa_pass3` - 1 materials
- `-/lensflare_add` - 1 materials
- `-/uie_saturation` - 1 materials
- `-/uie_fractal_reveal` - 1 materials

Also 8167 materials (mostly FX) use technique sets with no known name (873 of them) - their type can't be identified yet.
