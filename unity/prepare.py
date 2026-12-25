"""Apply the Unity changes to a clean, staged SDK before user compilation."""
from pathlib import Path
import shutil
import sys

project=Path(__file__).resolve().parent

def patch(source,src,windows=False):
    out=src.parent
    code = src.read_text()
    def change(old, new):
        nonlocal code
        if old not in code: raise ValueError(f"Check {src}: missing {old}")
        code = code.replace(old, new)
    if src.name == 'debug_server.c':
        # Omit the passive write ring and fingerprint during offline
        # play without a debugger, tracing ranges, or a recorder.
        change('static void history_record_live_write(', '''static int unity_quiet_writes;
int ac1_unity_history_mode(int offline) {
    if (s_debug_write_interest_dirty) debug_server_write_interest_rebuild();
    unity_quiet_writes = offline && s_listen == SOCK_INVALID && !getenv("PSX_WTRACE_BOOT_RANGES") &&
                         s_rec_frame < 0;
    return unity_quiet_writes;
}
static void history_record_live_write(''')
        change('    fp_record_write(phys, new_val, g_debug_last_store_pc);',
               """    if (unity_quiet_writes && !s_debug_write_interest_dirty && s_rec_frame < 0) {
        psx_fp_note_quiet(&s_fp);
    } else {
    fp_record_write(phys, new_val, g_debug_last_store_pc);""")
        change("    wtrace_all_record(phys, new_val, width);",
               "    wtrace_all_record(phys, new_val, width);\n    }")
    if src.name == 'mod_runtime.cpp':
        # Use the main runtime's existing offline dependency decision for
        # synchronous commits too. Preserve required disc policy, netplay,
        # disc-targeted mods and any resource that needs media preparation.
        change('    const bool need_hash = !save_selection || disc_path != s.disc_path;',
               """    inputs.disc_independent = save_selection && !psx_mod_netplay_is_active() &&
        session_plan_fp().empty() && offline_disc_independent(s);
    const bool need_hash = !inputs.disc_independent &&
        (!save_selection || disc_path != s.disc_path || s.disc_sha256.empty());
    if (inputs.disc_independent)
        fprintf(stdout,"AC1Unity: offline mods independent of disc content\\n");""")
    if src.name == 'main.cpp':
        change('#include "fast_forward.h"', '''#include "fast_forward.h"
extern "C" int ac1_unity_history_mode(int);
extern "C" { int ac1_mission_wait = 0; }''')
        change('    if (g_turbo_wait_sites)\n        psx_idle_turbo_wait(manual_turbo_requested &&', '''    static const bool full_history = std::getenv("AC1_FULL_TRACE") != nullptr;
    const bool quiet = ac1_unity_history_mode(!sio1_link_active && !full_history &&
        !psx_netplay_active() && !psx_selfcheck_resim_active());
    ac1_mission_wait = quiet && g_turbo_wait_sites && !manual_turbo_requested;
    if (g_turbo_wait_sites)
        // Reuse AC1's audited read-only movie queue poll at normal speed.
        // The detector advances whole iterations before the device deadline.
        // Leave the wall pacer, disc timing and audio sink at normal speed.
        psx_idle_turbo_wait((manual_turbo_requested ||
                            (quiet && gpu_display_is_depth24() && mdec_recently_active(8))) &&''')
        # Keep the native Select+L3 shortcut. Also respect the hub's Menu binding.
        change('static int runtime_menu_chord_down(void) {', '''static int runtime_menu_chord_down(void) {
    static const int binding = []() {
        const char* value = std::getenv("AC1_UNITY_MENU_PAD");
        return value ? normalize_hotkey_pad_binding(std::atoi(value), 0) : 0;
    }();
    if (binding && p1_host_present() && psx_hotkey_pad_down(binding, 0,
        SDL_CONTROLLER_BUTTON_BACK, p1_host_button_down, p1_host_axis_value, nullptr))
        return 1;''')
    if src.name == 'gpu_vk_renderer.c':
        # Give Vulkan room for several accelerated guest frames before
        # recycling descriptors and vertex storage on the single queue.
        change('#define BLIT_DESC_RING 64','#define BLIT_DESC_RING 256')
        change('#define VK_VBUF_VERTS 65536','#define VK_VBUF_VERTS 131072')
        change('#define VK_TBUF_VERTS 98304','#define VK_TBUF_VERTS 393216')
        change('s_work_submissions >= 8','s_work_submissions >= 32')
        change('#define STAGING_CACHE_MAX 48','#define STAGING_CACHE_MAX 96')
        # Unity reads both staging and vertex buffers on the CPU. Prefer
        # cached coherent memory over the first (often write-combined) heap.
        change("mi.memoryTypeIndex = find_mem_type(req.memoryTypeBits,\n        VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT | VK_MEMORY_PROPERTY_HOST_COHERENT_BIT);",
               """VkMemoryPropertyFlags host_flags = VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT | VK_MEMORY_PROPERTY_HOST_COHERENT_BIT;
    mi.memoryTypeIndex = find_mem_type(req.memoryTypeBits,host_flags | VK_MEMORY_PROPERTY_HOST_CACHED_BIT);
    if (mi.memoryTypeIndex==UINT32_MAX)
        mi.memoryTypeIndex = find_mem_type(req.memoryTypeBits,host_flags);""")
        change('    /* Only BGRA swapchains match ARGB8888 LE packing used by host_osd. */',
               '    mesh_visible=0; /* include native OSD when active */\n    /* Only BGRA swapchains match ARGB8888 LE packing used by host_osd. */')
        change('static int create_swapchain(void) {', '#include "offscreen.inc"\nstatic int create_swapchain(void) {')
        change('s_sc_format = chosen.format;', 's_sc_format = chosen.format;\n    if (unity_create()) return 1;')
        change('    osd_staging_free();       /* host toast', '    if (unity) { destroy_swapchain(); unity_release(); }\n    osd_staging_free();       /* host toast')
        change('VkResult r = p_vkAcquireNextImageKHR', 'if (unity) img_idx = fr; else {\n    VkResult r = p_vkAcquireNextImageKHR')
        change('    p_vkResetFences(s_dev, 1, &s_fence[fr]);', '    }\n    if (unity && __atomic_load_n(&transfer_slot,__ATOMIC_ACQUIRE)==(int)fr+1) transfer_drain(fr);\n    p_vkResetFences(s_dev, 1, &s_fence[fr]);')
        change('    s_perf_cur.geo_flushes++;','    mesh_push(s_vbase,s_vcount,0,s_geo_semi);\n    s_perf_cur.geo_flushes++;')
        change('    s_perf_cur.tex_flushes++;','    mesh_push(s_tbase,s_tcount,1,s_tb_semi);\n    s_perf_cur.tex_flushes++;')
        change('    mesh_visible=0; /* include native OSD when active */',
               '    ac_vk_movie.pixels=NULL; /* use the composited frame for native overlays */\n    mesh_visible=0;')
        change('    if (!present_pixels(pixels, src_w, src_h, linear, force_4_3, 0))',
               """    if (unity && !psx_host_ui_capture_active() && !psx_host_pause_depth())
        ac_vk_movie=(AC1Movie){pixels,src_w,src_h,ac_unity_movie_filter()};
    if (!present_pixels(pixels, src_w, src_h, linear, force_4_3, 0))""")
        change('        vk_renderer_present_blank();\n}\n\nint vk_renderer_present_movie',
               '        vk_renderer_present_blank();\n    ac_vk_movie.pixels=NULL;\n}\n\nint vk_renderer_present_movie')
        change('    vk_osd_blit(cb, sc);','    mesh_finish(held.x,held.y,held.w,held.h,held.mode==1 && !held.force && !psx_host_ui_capture_active() && !psx_host_pause_depth());\n    vk_osd_blit(cb, sc);')
        change('    menu_draw(cb, img_idx);','    menu_draw(cb, img_idx);\n    if (unity) { unity_submit(cb,sc,fr); return; }')
    if src.name == 'psx_menu_provider.cpp':
        change('#include <cstdio>', '#include <cstdio>\n#include <cstdlib>\n#include <string>')
        change('Choose how OpenGL scales original movies.',
               'Choose how Unity scales original movies with Smooth scaling enabled.')
        change('int cb_set(void *,', (project/'Bridge/menu-display.inc').read_text()+'int cb_set(void *,')
        change('if (!rc && netplay())', 'if (rc) unity_display_change(item,v);\n        if (!rc && netplay())')
        change('g_host->request_exit(PSX_MENU_EXIT_TO_FRONTEND);', """
        // The visible hub belongs on Unity's display, outside Xvfb.
        const char* signal = std::getenv("AC1_RETURN_FILE");
        if (signal && !netplay()) {
            if (auto* f = std::fopen(signal,"w")) {
                std::fclose(f);
                g_host->request_exit(PSX_MENU_EXIT_QUIT);
            } else status("Could not request launcher.");
        } else g_host->request_exit(PSX_MENU_EXIT_TO_FRONTEND);""")
    if src.name == 'runtime_ui_imgui.cpp':
        # Fit every section and the ten cheat controls at 960x540.
        change('const float margin = touch_friendly', """
    if (!touch_friendly) {
        theme.row_height=33.f;
        theme.spacing_sm=3.f;
        theme.spacing_lg=12.f;
    }
    const float margin = touch_friendly""")
        change('780.0f;', '896.0f;')
        change('if (pad_overlay) {', 'if (pad_overlay || ui->status_frames) {')
        start=code.index('        if (!pad_overlay && ui->status_frames) {')
        code=code[:start]+code[code.index('        const char *close_label',start):]
        change('const char *close_label', 'ImGui::SameLine();\n        const char *close_label')
        change('D-pad / Stick  Navigate    Cross  Select    Circle  Back','Arrows, WASD or Stick   Move     Enter or Cross   Open / Select     Backspace   Back     Esc   Resume')
        change('ui->status);', 'std::strcmp(ui->status,"Saved")==0 ? "Applied" : ui->status);')
    if src.name == 'psx_menu_provider_imgui.cpp':
        change('int sdl_event(const void *p) {', (project/'Bridge/menu.inc').read_text()+'\nint sdl_event(const void *p) {')
        change('if (!open) nav = {};', 'if (!open) { nav = {}; unity_pointer = {}; } else unity_pointer.event(e);')
        change('io.AddMousePosEvent(-FLT_MAX, -FLT_MAX);','unity_pointer.frame(io);')
    # Applied to private sources with the same compiler options as the main build.
    if src.name=='savestate.c':
        # Keep AC's exact offline v11 checks. Include the local enhanced build
        # and the main release as known source profiles, never arbitrary cookies.
        header=(source/'psxrecomp/runtime/include/ac_state_compat.h').read_text()
        # 0.3.1 changes the timed wait sites in psx_cycles.c and interrupts.c.
        # The execution manifest changes, but neither the v11 wire format
        # nor the shared machine contract changes. Only admit reviewed pairs.
        assert header.count('execution != 0xbb2d7effu') == 1
        assert header.count('h[8] == 0xb5399905u') == 1
        # Newest last. The mission poll adds a dispatch site in interrupts.c
        # (4c697d72), with the same machine contract and offline slot layout.
        # The local audio build changes only SPU timing internals (1bb0b69c).
        # Project Phantasma and Master of Arena use the same runtime changes
        # with their existing native call profile (21b8b3ec).
        profiles=('0xbb2d7effu','0x03007f1du','0x593bacc2u','0x4c697d72u','0x1bb0b69cu','0x21b8b3ecu')
        # GPU submission changed for edge HUD anchors and world texture tags.
        # The shared machine contract and slot layout are identical. These
        # are sibling destinations, not predecessors of each other.
        prior=profiles
        profiles+=('0x0853d203u','0xd0cb6da5u')
        # Directional radar glyphs change GPU submission only.
        contact_prior=profiles
        profiles+=('0x53e540a1u','0x20e1e9b5u')
        destinations=' && '.join('execution != '+p for p in profiles)
        pairs=['h[8] == 0xb5399905u']
        for i,current in enumerate(profiles[1:],1):
            older=' || '.join('h[8] == '+p for p in (prior if i < len(contact_prior) else contact_prior)[:i])
            pairs.append(f'(execution == {current} && ({older}))')
        header=header.replace('execution != 0xbb2d7effu','('+destinations+')')
        header=header.replace('h[8] == 0xb5399905u','('+' || '.join(pairs)+')')
        (out/'unity_compat.h').write_text(header)
        change('#include "ac_state_compat.h"','#include "unity_compat.h"')
    if src.name=='main.cpp':
        live=(src.parent/'ac_live_menu.inc').read_text()
        live='''extern "C" int ac1_vk_ceiling(void);
extern "C" void ac1_vk_resolution(int,int);
static void unity_resolution() {
    ac1_vk_resolution(dynres_requested(),psx_dynres_floor_scale(dynres_min_value(),
        effective_internal_resolution(),g_video_ref_lines,match_display_px_h(nullptr),ac1_vk_ceiling()));
}
'''+live.replace('    if (g_gl_active) {','''    if (g_vk_active && ac1_vk_ceiling()>=2) {
        unity_resolution();
        if (g_video_dynres_env<0) {
            live_setting(Dynamic).value=dynres_requested();
            if (g_video_dynres_min_env==PSX_IR_UNSET)
                for (int i=0;i<=maximum(Floor);i++)
                    if (dynres_min_value()==floor_lines[i]) live_setting(Floor).value=i;
        }
    }
    if (g_gl_active) {''',1).replace('case Dynamic:', '''case Dynamic:
            if (g_vk_active && live_enabled(id)) {
                if (id==Floor) ac_floor_override=floor_lines[v];
                g_video_dynres=live_setting(Dynamic).value;
                unity_resolution();
                break;
            }''')
        live=live.replace('        live_setting(MovieFilter).value = g_video_fmv_filter;', '')
        live=live.replace('    if (g_gl_active || g_vk_active) {',
                          '    if (g_gl_active || (g_vk_active && ac_io)) live_setting(MovieFilter).value = g_video_fmv_filter;\n    if (g_gl_active || g_vk_active) {',1)
        live=live.replace('            gl_renderer_set_fmv_filter(v);',
                          '            if (g_gl_active) gl_renderer_set_fmv_filter(v);')
        change('static int           g_video_fmv_filter = PSXRecompV4::VIDEO_FMV_FILTER_DEFAULT;',
               """static int           g_video_fmv_filter = PSXRecompV4::VIDEO_FMV_FILTER_DEFAULT;
extern "C" int ac_unity_movie_filter() { return g_video_aa ? g_video_fmv_filter : 0; }""")
        (out/'unity_live.inc').write_text(live)
        change('#include "ac_live_menu.inc"','#include "unity_live.inc"')
    if src.name=='gpu_vk_renderer.c':
        change('static int        s_scale = 1;', '''static int s_scale=1, unity_ceiling, unity_forced;
static double unity_wait_ms;
static unsigned unity_wait_peak_us;
unsigned ac1_take_fence_peak_us(void) {
    return __atomic_exchange_n(&unity_wait_peak_us,0,__ATOMIC_RELAXED);
}
static void unity_scale_frame(void);''')
        change('            s_scale = scale;', '''            s_scale=unity_ceiling=scale;
            unity_forced=getenv("PSX_DYNRES_FORCE")?atoi(getenv("PSX_DYNRES_FORCE")):0;''')
        change('    uint32_t fr = s_frame_idx % VK_FRAMES;', '''    uint64_t started=SDL_GetPerformanceCounter();
    uint32_t fr = s_frame_idx % VK_FRAMES;''')
        change('    uint32_t img_idx = 0;', '''    unity_wait_ms=(SDL_GetPerformanceCounter()-started)*1000.0/SDL_GetPerformanceFrequency();
    const unsigned us=(unsigned)(unity_wait_ms*1000.0);
    if (us>__atomic_load_n(&unity_wait_peak_us,__ATOMIC_RELAXED))
        __atomic_store_n(&unity_wait_peak_us,us,__ATOMIC_RELAXED);
    uint32_t img_idx = 0;''')
        pos=code.index('    VkImage sc;',code.index('const int generated = vk_geometry_source'))
        code=code[:pos]+'    if (!generated && !force_4_3) unity_scale_frame();\n'+code[pos:]
        change('crop[0] / (float)VRAM_W, crop[1] / (float)VRAM_H,','crop[0]*S / (float)(VRAM_W*unity_ceiling), crop[1]*S / (float)(VRAM_H*unity_ceiling),')
        change('(crop[0] + w) / (float)VRAM_W, (crop[1] + h) / (float)VRAM_H','(crop[0]+w)*S / (float)(VRAM_W*unity_ceiling), (crop[1]+h)*S / (float)(VRAM_H*unity_ceiling)')
        change('static void vkb_init(uint16_t *vram)', '#include "vk-scale.inc"\nstatic void vkb_init(uint16_t *vram)')
    if src.name=='gpu_vk_renderer.c':
        change('static int create_render_targets(void) {','#include "hd.h"\n#include "vk-hd.inc"\nstatic int create_render_targets(void) {')
        change('spv_geo_tex_frag, spv_geo_tex_frag_size','unity_spv, sizeof unity_spv')
        change('} TexPush;', '    int region[4], mode;\n} TexPush;')
        change('BLIT_DESC_RING + 2','BLIT_DESC_RING + 3 + UNITY_HD_MAX')
        change('li.setLayoutCount = 1; li.pSetLayouts = &s_dsl_tex;', '''VkDescriptorSetLayout textures[]={s_dsl_tex,s_dsl_blit};
        li.setLayoutCount=2; li.pSetLayouts=textures;''')
        change('pr.size = sizeof(BlitPush);', 'li.setLayoutCount=1; pr.size = sizeof(BlitPush);')
        change('    gpu_sync();   /* complete the init clears', '''    if (!hd_descriptor(0,s_up_view)) return vk_die("HD descriptor");
    gpu_sync();   /* complete the init clears''')
        change('    if (s_dpool)    p_vkDestroyDescriptorPool','    hd_clear(); memset(hd,0,sizeof hd);\n    if (s_dpool)    p_vkDestroyDescriptorPool')
        pos=code.index('    vram_to(cb,',code.index('    mesh_push(s_tbase'))
        code=code[:pos]+'''    if (!hd_batch) img_to(cb,s_up_img,&s_up_layout,VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL);
'''+code[pos:]
        change('    TexPush tp = {0};','''    p_vkCmdBindDescriptorSets(cb,VK_PIPELINE_BIND_POINT_GRAPHICS,s_pl_tex,1,1,&hd[hd_batch].set,0,NULL);
    TexPush tp = {0};
    tp.mode=hd_mode; memcpy(tp.region,hd_rect,sizeof hd_rect);''')
        change('    int isolate = (semi >= 0);','''    if (hd_batch || gpu_hd_textures_replacements_enabled())
        hd_select(texpage,clut_x,clut_y,lim,semi);
    if (hd_batch) {
        lod = hd[hd_batch].levels>1 && hd_mode!=5 && !twx && !twy &&
              lim==lim_buf && gpu_ac_world_packet();
    }
    int isolate = (semi >= 0);''')
        change('const int lod = lim ? 0 : s_lod_taps;', 'int lod = lim ? 0 : s_lod_taps;')
        change('tp.filter = s_tb_filter;', 'tp.filter = hd_batch ? 0 : s_tb_filter;')
    if src.name=='main.cpp':
        change('    session_host_look();','''    session_host_look();
    if (std::getenv("AC1_UNITY_HQ")) g_audio_spu_hq=true;
    const char* history=std::getenv("AC1_UNITY_REWIND");
    if (history && !g_rewind_enabled && !psx_netplay_active() && !sio1_link_active) {
        int depth=0,interval=0;
        if (std::sscanf(history,"%d:%d",&depth,&interval)==2 && depth>=50 && depth<=200 &&
            depth%50==0 && (interval==1 || interval==4 || interval==8 || interval==12 || interval==15)) {
            g_rewind_enabled=1;
            g_rewind_depth=depth;
            g_rewind_interval=interval;
        }
    }''')
        change('        cdrom_set_game_speed(divisor);','''        cdrom_set_game_speed(divisor);
        ac_unity_disc_speed=divisor;''')
        change('extern "C" int ac1_unity_history_mode(int);','''extern "C" int ac1_unity_history_mode(int);
extern "C" { int ac_unity_disc_speed=1; }''')
    if src.name=='savestate.c':
        change('    if (legacy && ok)', '''    if (ok) {
        // Disk slots restore the old CD counters. Keep pending sector timing
        // and apply the player's current data-read setting to future reads.
        extern int ac_unity_disc_speed;
        cdrom_set_game_speed(ac_unity_disc_speed);
        cdrom_set_speed(ac_unity_disc_speed);
    }
    if (legacy && ok)''')
    if src.name=='mod_runtime.cpp':
        # Artwork and texture lookup have no disc preparation. Still honour the
        # package, network, required digest, overlay and patch checks above/below.
        change('if (active(resource.feature_id) && s.manager.feature_resource_active(',
               '''if (!(id=="psx.presentation.bezel" && resource.id=="artwork") &&
                !(id=="psx.enhancement.hd-textures" && resource.id=="pack") &&
                active(resource.feature_id) && s.manager.feature_resource_active(''')
    
    if src.name=='main.cpp':
        marker='#include "../../../launcher/ra/runtime.inc"'
        change(marker,marker+'\n'+(project/'Bridge/ra-status.inc').read_text())
        change('            if (!key_repeat && host_hotkey_input_focused() &&\n                host_keymap_match_event(HOST_KEYMAP_ANALOG_MODE', '''#ifdef AC1_RETROACHIEVEMENTS
            if (!key_repeat && scancode==SDL_SCANCODE_F4 && host_hotkey_input_focused())
                Achievements::unity_status();
#endif
            if (!key_repeat && host_hotkey_input_focused() &&
                host_keymap_match_event(HOST_KEYMAP_ANALOG_MODE''')
        change('        host_osd_push("Cheats enabled. Achievements paused for this session.", 5000);',
               '''        host_osd_push(ac_hard_lock_setting.load()==1 ?
            "Target Assist on. RetroAchievements paused." :
            "Cheats on. RetroAchievements paused.", 6000);''')
        change('if (!g_headless && !ac_cheats.flags && ac_hard_lock_setting.load() != 1) Achievements::start(resolved_disc.string());','''if (!g_headless) {
        if (sio1_link_active || net_cfg.enabled) Achievements::unity_reason="Offline for multiplayer.";
        else if (ac_cheats.flags || ac_hard_lock_setting.load()==1)
            Achievements::unity_reason="Paused for this session. Restart without cheats or Target Assist.";
        else {
            Achievements::start(resolved_disc.string());
            if (Achievements::game) {
                Achievements::unity_reason="Paused for this session. Restart without cheats or Target Assist.";
                host_osd_push("RetroAchievements   |   Connecting...   F4 for status",3500);
            } else if (Achievements::account().token.empty())
                host_osd_push("RetroAchievements offline. Sign in from the launcher.",4500);
            else Achievements::unity_reason="Unable to start. Check disc and connection.";
        }
    }''')
    
    if src.name=='psx_menu_provider_imgui.cpp':
        change('#include <fstream>','#include <fstream>\n#include <vector>\n#include <cstdio>')
        change('int sdl_event(const void *p) {',(project/'Bridge/menu-stream.inc').read_text()+'\nint sdl_event(const void *p) {')
        change('    if (open && AcVs::page', '    UnityUiEvent close_after_event{ui};\n    if (open && AcVs::page')
        change('if (!ui || !recomp_runtime_ui_is_open(ui) || w <= 0 || h <= 0) return;', '''if (!ui || !recomp_runtime_ui_is_open(ui) || w <= 0 || h <= 0) { unity_ui_close(); return; }
    UnityUiEvent close_after_draw{ui};''')
        change('    ImGui::Render();','''    ImGui::Render();
    if (unity_ui_publish(io)) {
#ifdef PSX_HAVE_VULKAN
        if (vk) psx_vk_menu_end();
#endif
        ImGui::SetCurrentContext(prev);
        return;
    }''')
        for key,alt in zip(('UP','DOWN','LEFT','RIGHT'),('W','S','A','D')):
            change('case SDLK_'+key+': return RECOMP_RUNTIME_UI_INPUT_', 'case SDLK_'+alt+': case SDLK_'+key+': return RECOMP_RUNTIME_UI_INPUT_')
        change('case SDLK_RETURN: case SDLK_SPACE:', 'case SDLK_E: case SDLK_RETURN: case SDLK_SPACE:')
        change('case SDLK_ESCAPE: case SDLK_BACKSPACE:', 'case SDLK_Q: case SDLK_ESCAPE: case SDLK_BACKSPACE:')
        change('32.0f))','48.0f))')
        change('font->Scale = 0.5f;', 'font->Scale = 1.f/3.f;')
        change('), 0.85f, 4.0f);', '), 0.90f, 4.0f);')
    
    if src.name=='main.cpp':
        # Snapshot the callback's counters under the same device lock as rab_push.
        change('        rab_get_stats(&s_drc, &st);', '''        psx_sdl_audio_lock(sdl_audio_device);
        rab_get_stats(&s_drc, &st);
        psx_sdl_audio_unlock(sdl_audio_device);''')
        change('    rab_get_stats(&s_drc, &st);\n    *fill_ms = st.last_fill_ms;',
               '''    psx_sdl_audio_lock(sdl_audio_device);
    rab_get_stats(&s_drc, &st);
    *fill_ms = rab_fill_ms(&s_drc);
    psx_sdl_audio_unlock(sdl_audio_device);''')
        change('static void runtime_perf_diag_tick() {',
               (project/'Bridge/performance.inc').read_text()+'\nstatic void runtime_perf_diag_tick() {')
        change('    runtime_perf_diag_tick();', '''    runtime_perf_diag_tick();
    unity_cache_status_sample();
    if (g_runtime_perf.enabled && fps_telemetry_enabled())
        unity_perf_sample();''')
        change('                char osd[96];','                char osd[384];')
        change('static void fps_telemetry_toggle(void) {','''static void unity_counter(const char* text) {
    const char* dir=std::getenv("AC1_UI_DIR");
    if (!dir) { host_osd_set_status(text); return; }
    const auto path=std::string(dir)+"/fps";
    if (!text) { std::remove(path.c_str()); host_osd_set_status(nullptr); return; }
    const auto tmp=path+".new";
    if (auto* file=std::fopen(tmp.c_str(),"w")) {
        std::fputs(text,file);
        if (!std::fclose(file) && !std::rename(tmp.c_str(),path.c_str())) return;
    }
    host_osd_set_status(text);
}
static void fps_telemetry_toggle(void) {''')
        change('        host_osd_set_status(NULL);','        unity_counter(nullptr);')
        change('                host_osd_set_status(osd);','''                GpuDisplayInfo screen{};
                gpu_get_display_info(&screen);
                const int scale=std::max(1,gr_scale());
                const int w=screen.width ? screen.width : 320;
                const int h=screen.height ? screen.height : 240;
                const size_t used=std::strlen(osd);
                std::snprintf(osd+used,sizeof(osd)-used,"  |  %dx%d (%dx)",w*scale,h*scale,scale);
                if (g_runtime_perf.enabled && std::getenv("AC1_UI_DIR"))
                    unity_perf_report(osd,sizeof(osd));
                unity_counter(osd);''')
    if src.name=='psx_cycles.c':
        # Compiled and overlay interrupt checks can report the same poll twice
        # in one guest cycle. A duplicate must not erase the measured period.
        header=source/'games/armored-core/mission_wait.h'
        wait=header.read_text()
        anchor='    const int stable = load_poll.pc == pc && load_poll.sp == sp &&'
        assert wait.count(anchor)==1
        wait=wait.replace(anchor,'''    if (!delta && !writes && load_poll.pc == pc && load_poll.sp == sp &&
        load_poll.io == g_mmio_access_count) return;
'''+anchor)
        # OpenBIOS mcWaitForStatus scans four status words, then loops.
        # Only recognize the end of a complete unsuccessful scan. Reuse the
        # game's measured-period and next-device-deadline checks below.
        def wait_change(a,b):
            nonlocal wait
            assert wait.count(a)==1
            wait=wait.replace(a,b)
        # Run only the validated SCUS-94182 timer poll at normal speed.
        # Keep the generic idle detector and all turbo pacing disabled.
        wait_change('    if (vsync) {\n        if (sp', """    if (pc == TITLE_WAIT_PC) {
        extern int ac1_mission_wait;
        if (!ac1_mission_wait || g_idle_skip_enabled || g_idle_note_suppress ||
            g_psx_guest_time_frozen || g_psx_savestate_pending || g_psx_call_bail ||
            g_precise_mode || g_ls_mode || g_ls_replay_active || psx_in_device_service ||
            s_psx_gcs_live != 1 || psx_selfcheck_resim_active()) return;
        const uint32_t skip = title_wait_skip(cpu, psx_cycle_count, g_guest_store_count,
            g_mmio_access_count, psx_cycle_count - s_devices_synced_cycle);
        if (skip) {
            ++g_idle_skip_count;
            g_idle_skip_cycles += skip;
            g_idle_skip_last_pc = pc;
            g_idle_skip_last_quantum = title_wait_period();
            psx_advance_cycles(skip);
        }
        return;
    }
    const int bios_card = pc == 0xBFC07694u;
    if (bios_card) {
        extern uint32_t memory_get_bios_checksum(void);
        if (memory_get_bios_checksum()!=0xC4DAEB88u ||
            cpu->gpr[2]!=0xAEACu || cpu->gpr[3]!=0 || cpu->gpr[4]!=0x10000u ||
            cpu->gpr[5]!=4 || cpu->gpr[6]!=0 || cpu->gpr[16]!=4 ||
            (ra!=0xBFC02B5Cu && ra!=0xBFC02800u)) return;
    } else if (vsync) {
        if (sp""")
        wait_change('    if (vsync) {\n        /* PsyQ', """    if (bios_card) {
        if (writes || load_word(ram,0x4C00) || load_word(ram,0xAE9C) ||
            load_word(ram,0xAEA0) || load_word(ram,0xAEA4) || load_word(ram,0xAEA8)) return;
    } else if (vsync) {
        /* PsyQ""")
        (out/'unity_wait.h').write_text(wait)
        change('#include PSX_TURBO_WAIT_HEADER','#include "unity_wait.h"')
    if src.name=='autocompile.c' and not windows:
        # The bridge retains the worker CPU mask when it pins the game thread.
        # Restore that mask for overlay builds before the compiler spawns jobs.
        code='#ifndef _GNU_SOURCE\n#define _GNU_SOURCE\n#endif\n#include <sched.h>\n'+code
        change('    pid_t pid = fork();','''    cpu_set_t workers;
    const int restore_workers = getenv("AC1_SIM_CORE") && getppid()>1 &&
        sched_getaffinity(getppid(),sizeof(workers),&workers)==0;
    pid_t pid = fork();''')
        change('        (void)nice(10);','''        if (restore_workers) (void)sched_setaffinity(0,sizeof(workers),&workers);
        (void)nice(10);''')
    
    if src.name=='interrupts.c':
        change('wait_pc == 0x80029B40u))', 'wait_pc == 0x80029B40u || wait_pc == 0xBFC07694u || wait_pc == 0x8005721Cu))')
    if src.name=='memcard.c' and not windows:
        # AC1 rewrites whole blocks even for an unchanged save. Check the
        # mounted raw file too, since states can replace the in-memory data.
        change('int memcard_write_sector(int card, int sector, const uint8_t* buf) {', """
static int unity_card_matches_disk(const MemCard *c) {
    if (c->dirty || c->flush_result || !c->filepath[0] || extension_save ||
        c->extension_size || c->extension_read_failed || c->extension_codec_failed)
        return 0;
    int fd = open(c->filepath, O_RDWR | O_NOFOLLOW | O_NONBLOCK | O_CLOEXEC);
    if (fd < 0) return 0;
    struct stat st;
    int same = fstat(fd,&st)==0 && S_ISREG(st.st_mode) && st.st_size==MEMCARD_SIZE;
    uint8_t chunk[8192];
    for (size_t pos=0; same && pos<MEMCARD_SIZE; pos+=sizeof chunk)
        same = read(fd,chunk,sizeof chunk)==(ssize_t)sizeof chunk &&
               !memcmp(chunk,c->data+pos,sizeof chunk);
    return close(fd)==0 && same;
}

int memcard_write_sector(int card, int sector, const uint8_t* buf) {""")
        change('    memcpy(cards[card].data + sector * MEMCARD_SECTOR_SIZE, buf, MEMCARD_SECTOR_SIZE);',
               """    uint8_t *dst=cards[card].data + sector * MEMCARD_SECTOR_SIZE;
    if (!memcmp(dst,buf,MEMCARD_SECTOR_SIZE) && unity_card_matches_disk(&cards[card]))
        return 0;
    memcpy(dst,buf,MEMCARD_SECTOR_SIZE);""")

    if src.name=='pgxp_session.cpp':
        change('    const PSXPgxpSessionArm arm = psx_pgxp_session_resolve(&in);',
               """    // The Unity launcher exposes one canonical PGXP feature. Old
    // settings files may still hold explicit false values from the old hub.
    if (in.mod_enabled && std::getenv("AC1_UNITY_RENDER_CHILD")) {
        in.player_geometry_set=0;
        in.player_texture_set=0;
    }
    const PSXPgxpSessionArm arm = psx_pgxp_session_resolve(&in);""")
    if src.name=='main.cpp':
        change('SDL_Window* sdl_window = nullptr;', 'SDL_Window* sdl_window = nullptr;\n#include "input.inc"')
        # Keep the player's Unity presentation preference when the generic
        # runtime settings dialog saves. The legacy native blender stays off.
        change('static int           g_frame_interpolation = 0; /* retired legacy presentation */',
               'static int           g_frame_interpolation = 0; /* retired legacy presentation */\nstatic bool unity_interpolation_preference=false;')
        change('            g_frame_interpolation_fps = gc.runtime.video_frame_interpolation_fps;',
               '            unity_interpolation_preference=gc.runtime.video_frame_interpolation;\n            g_frame_interpolation_fps = gc.runtime.video_frame_interpolation_fps;')
        change('        if (us.has_frame_interpolation)\n            g_frame_interpolation = 0; /* retired legacy presentation */',
               '        if (us.has_frame_interpolation) unity_interpolation_preference=us.frame_interpolation;')
        change('seed.frame_interpolation = (g_frame_interpolation != 0);',
               'seed.frame_interpolation = unity_interpolation_preference;')
        change('                g_frame_interpolation_fps = seed.frame_interpolation_fps;',
               '                unity_interpolation_preference=seed.frame_interpolation;\n                g_frame_interpolation_fps = seed.frame_interpolation_fps;')
        change('ls.frame_interp = g_mod_owned_baseline.captured ? g_mod_owned_baseline.values.frame_interpolation : g_frame_interpolation;',
               'ls.frame_interp = unity_interpolation_preference;')
        change('            g_frame_interpolation_fps = ls.frame_interp_fps;',
               '            unity_interpolation_preference=ls.frame_interp!=0;\n            g_frame_interpolation_fps = ls.frame_interp_fps;')
        change('SDL_PollEvent(&ev)', 'ac_poll(&ev)')
        change('        if (host_pad_layer(&host_word, host_st, &host_lt, &host_rt))\n            return capture_host_layer_pad(out, host_word, host_st, guarded,\n                                          host_view);',
               """        if (host_pad_layer(&host_word, host_st, &host_lt, &host_rt)) {
            if (!host_view) ac_set_combat(false);
            return capture_host_layer_pad(out, host_word, host_st, guarded,host_view);
        }""")
        change('    if ((p.kind == 0 && !dev_here) || p.kind == 3 || p.kind == 4) return 0;',
               """    if ((p.kind == 0 && !dev_here) || p.kind == 3 || p.kind == 4) {
        if (!s && !host_view) ac_set_combat(false);
        return 0;
    }""")
        change('    if (guarded) {\n        out->buttons = 0xFFFFu;\n        out->lx = out->ly = out->rx = out->ry = 0x80u;\n        if(frame_type==SIO_PAD_NEGCON)',
               """    // Report actual local combat control to Unity. The cursor stays
    // free in title screens, replays, paused menus and Link VS.
    const AcHardLock::Layout* mouse_layout=nullptr;
    if (!s && !host_view && ac_io) {
        if (!guarded && !eff_analog && !p.steering_wheel && ac_hard_lock.profile &&
            g_psx_ram && !sio1_link_active && !psx_netplay_active()) {
            for (int i=0;i<ac_hard_lock.profile->count;++i) {
                const auto& l=*ac_hard_lock.profile->layouts[i];
                if (AcHardLock::Session::overlay_valid(l,g_psx_ram) &&
                    AcHardLock::Session::is_p1_active(l,g_psx_ram) &&
                    (!l.replay_flag || !g_psx_ram[l.replay_flag]) &&
                    AcHardLock::Session::u16(g_psx_ram,l.actor_base+l.off.actor_ap)) {
                    mouse_layout=&l;
                    break;
                }
            }
        }
        ac_set_combat(mouse_layout!=nullptr);
    }
    if (guarded) {
        out->buttons = 0xFFFFu;
        out->lx = out->ly = out->rx = out->ry = 0x80u;
        if(frame_type==SIO_PAD_NEGCON)""")
        change('        btn &= dev_all_controllers_buttons(suppress_stick);', """        btn &= dev_all_controllers_buttons(suppress_stick);
    if (mouse_layout && ac_relative_aim) {
        // The game stores active-high button masks in the reverse byte order
        // of the SIO pad word. Use its own control assignments.
        const auto binding=[&](int action) -> uint16_t {
            if (action<1 || action>12) return 0;
            uint16_t value=AcHardLock::Session::u16(g_psx_ram,
                mouse_layout->state+mouse_layout->off.bindings+2*(action-1));
            return uint16_t((value>>8)|(value<<8));
        };
        const int actions[]={g_player_mouse_left_action,g_player_mouse_right_action,
                             g_player_mouse_middle_action};
        const int bits[]={1,2,32};
        for (int i=0;i<3;++i) {
            // Weapon switching is a press, while firing and other actions
            // may be held. Preserve clicks that cross two input polls.
            const bool clicked=SDL_GetTicks()<ac_aim_click_until[i];
            const bool pressed=clicked || (actions[i]!=5 && (ac_aim_buttons&bits[i]));
            if (pressed) btn &= ~binding(actions[i]);
        }
        if (!ac_hard_lock.is_locked() && SDL_GetTicks()-ac_aim_time<=40) {
            const uint16_t yaw=binding(3)|binding(4), pitch=binding(10)|binding(12);
            if (ac_aim_x && (btn&yaw)==yaw) {
                btn &= ~binding(ac_aim_x<0 ? 3 : 4);
                if (ac_native_analog) ac_axes.yaw=AcAnalog::Sticks::response(std::min(127,std::abs(ac_aim_x)*8));
            }
            if (ac_aim_y && (btn&pitch)==pitch) {
                btn &= ~binding(ac_aim_y<0 ? 10 : 12);
                if (ac_native_analog) ac_axes.pitch=AcAnalog::Sticks::response(std::min(127,std::abs(ac_aim_y)*8));
            }
        }
    }""")
        change('if (ev.button.button == SDL_BUTTON_MIDDLE &&',
               """if (((ac_relative_aim && ac_combat_active) ?
                     ((ev.button.button==SDL_BUTTON_LEFT && g_player_mouse_left_action==13) ||
                      (ev.button.button==SDL_BUTTON_RIGHT && g_player_mouse_right_action==13) ||
                      (ev.button.button==SDL_BUTTON_MIDDLE && g_player_mouse_middle_action==13)) :
                     ev.button.button==SDL_BUTTON_MIDDLE) &&""")
        change('static bool host_hotkey_input_focused(void) {','static bool host_hotkey_input_focused(void) {\n    if(ac_io) return ac_active;')
        change('    sdl_window = SDL_CreateWindow(', '''    ac_attach();
    if (ac_io) {
        win_flags=SDL_WINDOW_HIDDEN | (win_flags & (SDL_WINDOW_OPENGL | SDL_WINDOW_VULKAN));
        game_w=AC1_WIDTH; game_h=AC1_HEIGHT;
        g_fullscreen=0;
    }
    sdl_window = SDL_CreateWindow(''')
        change('    psx_video_telemetry_present(SDL_RenderPresent(renderer)', '    ac_software(renderer);\n    psx_video_telemetry_present(SDL_RenderPresent(renderer)')
        entry='int main(int argc, char** argv) {'
        change(entry, (project/'entry.inc').read_text())
    if src.name=='gpu_gl_renderer.c':
        import json
        shared=(project/'Bridge/world-mip.inc').read_text()
        marker='    "vec4 hd_texel_filtered('
        change(marker,'    '+json.dumps(shared)+'\n'+marker)
        # Preserve explicit GL filtering, which already uses textureGrad.
        # Point-filtered HD worlds use the same bounded levels as Vulkan.
        change('    "    rgb=hd.rgb;\\n"', '''    "    rgb=hd.rgb;\\n"
    "    if ((v_filter & 32)!=0 && fmode==0 && hd.a==1.0)\\n"
    "      rgb=worldMip(u_hd_texture,(uv-v_hd_source.xy)/v_hd_source.zw,dx,dy,v_hd_source,v_limits,rgb);\\n"''')
        change('void gl_renderer_present(const uint32_t *pixels,',
               '#include "offscreen.h"\nstatic AC1Movie ac_gl_movie;\nvoid gl_renderer_present(const uint32_t *pixels,')
        change('    } else { ac_movie_stop(); gpu_fmv_hd_reset_tracking(); }',
               """        if (!host_osd_needs_present() && !psx_host_ui_capture_active())
            ac_gl_movie=(AC1Movie){pixels,src_w,src_h,linear ? s_fmv_filter_cfg : 0};
    } else { ac_movie_stop(); gpu_fmv_hd_reset_tracking(); }""")
        change('    gl_present_swap();', '    gl_present_swap();\n    ac_gl_movie.pixels=NULL;')
        change('static void gl_window_swap(void) {', '#include "gl-direct.inc"\nstatic void gl_window_swap(int slot) {\n    ac_gl_capture(slot);')
        change('    gl_window_swap();', '    gl_window_swap(slot);')
        change('if (!s_pt_on) { gl_window_swap(); return; }',
               'if (!s_pt_on) { gl_window_swap(-1); return; }\n    ac_queue_movie(pt_current());')
    if windows:
        # The Windows CRT rename fails when the previous frame is still present.
        for old in ['std::rename(tmp.c_str(),path.c_str())','std::rename(temp.c_str(),path.c_str())',
                    'std::rename((base+"next").c_str(),(base+"draw").c_str())']:
            if old in code:
                code = '#ifndef WIN32_LEAN_AND_MEAN\n#define WIN32_LEAN_AND_MEAN\n#endif\n#include <windows.h>\n' + code.replace(old,'(!MoveFileExA('+old[12:-1]+',MOVEFILE_REPLACE_EXISTING))')
    src.write_text(code)

def prepare(source,windows=False):
    if not __debug__:
        raise RuntimeError('Source transform checks must be enabled')
    for game in ('project-phantasma','master-of-arena'):
        config=source/'games'/game/'game.toml'
        video=config.read_text()
        if 'offer_vulkan' not in video:
            if video.count('[video]')!=1:
                raise ValueError(config)
            config.write_text(video.replace('[video]', '[video]\noffer_vulkan = true'))
    # The SDL driver hooks are internal to the pinned static library.
    # Use the packaged archive when a static toolchain is unavailable.
    build=source/'psxrecomp/runtime/runtime.cmake'
    config=build.read_text()
    marker='    find_package(SDL3 3.4 CONFIG QUIET COMPONENTS SDL3'
    if config.count(marker)!=1: raise ValueError(build)
    config=config.replace(marker, """    if(NOT SDL3_DIR OR NOT EXISTS "${SDL3_DIR}/SDL3staticTargets.cmake")
        set(CMAKE_DISABLE_FIND_PACKAGE_SDL3 TRUE)
    endif()
    find_package(SDL3 3.4 CONFIG QUIET COMPONENTS SDL3-static""")
    config=config.replace('    unset(_PSX_SDL3_HINTS)', """    unset(CMAKE_DISABLE_FIND_PACKAGE_SDL3)
    unset(_PSX_SDL3_HINTS)""")
    build.write_text(config)
    runtime=source/'psxrecomp/runtime/src'
    ui=source/'recomp-ui/src'
    for name in ('debug_server.c','mod_runtime.cpp','main.cpp','gpu_vk_renderer.c','gpu_gl_renderer.c','savestate.c',
                 'autocompile.c','psx_cycles.c','interrupts.c','memcard.c','pgxp_session.cpp'):
        patch(source,runtime/name,windows)
    for name in ('psx_menu_provider.cpp','psx_menu_provider_imgui.cpp'):
        patch(source,ui/'consoles/psx'/name,windows)
    patch(source,ui/'common/backends/imgui/runtime_ui_imgui.cpp',windows)
    for name in ('input.inc','gl-direct.inc','offscreen.h','offscreen.inc','readback.inc','triangles.inc','vk-scale.inc','vk-hd.inc'):
        shutil.copyfile(project/'Bridge'/name,runtime/name)
    shutil.copyfile(project/'hd.h',runtime/'hd.h')

if __name__=='__main__':
    prepare(Path(sys.argv[1]).resolve())
