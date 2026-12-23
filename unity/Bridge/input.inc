#include "offscreen.h"
static AC1Channel *ac_io;
static bool ac_active=true;
static bool ac_relative_aim=false;
static bool ac_combat_active=false;
static int ac_aim_buttons=0;
static Uint64 ac_aim_click_until[3]={};
static int ac_aim_x=0, ac_aim_y=0;
static Uint64 ac_aim_time=0;

// These SDL driver hooks belong to the statically linked SDL3 pinned in
// deps.manifest. Feed its own state cache as well as its event queue.
extern "C" {
bool SDL_SetKeyboardFocus(SDL_Window*);
bool SDL_SendKeyboardKey(Uint64,SDL_KeyboardID,int,SDL_Scancode,bool);
void SDL_SendMouseMotion(Uint64,SDL_Window*,SDL_MouseID,bool,float,float);
void SDL_SendMouseButton(Uint64,SDL_Window*,SDL_MouseID,Uint8,bool);
void SDL_SendMouseWheel(Uint64,SDL_Window*,SDL_MouseID,float,float,SDL_MouseWheelDirection);
}

static void ac_clear_aim_buttons() {
    ac_aim_buttons=0;
    for (auto& until:ac_aim_click_until) until=0;
}
static void ac_set_combat(bool active) {
    if (!ac_io) return;
    if (active!=ac_combat_active) {
        ac_combat_active=active;
        __atomic_store_n(&ac_io->combat,active?1:0,__ATOMIC_RELEASE);
    }
    if (!active) {
        ac_clear_aim_buttons();
        ac_aim_x=ac_aim_y=0;
    }
}
static void ac_attach() {
    const char *id=getenv("AC1_FRAME_ID");
    if (!id || !getenv("AC1_UNITY_RENDER_CHILD")) return;
    void *address=ac_map_channel(id);
    if (!address) return;
    ac_io=static_cast<AC1Channel*>(address);
    SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS,"1");
    __atomic_store_n(&ac_io->frames.state,AC1_IDLE,__ATOMIC_RELEASE);
}
static void ac_input() {
    if (!ac_io || !sdl_window) return;
    static const SDL_Scancode keys[]={
#define AC_KEY(k) SDL_SCANCODE_##k
        AC_KEY(UP),AC_KEY(DOWN),AC_KEY(LEFT),AC_KEY(RIGHT),
        AC_KEY(A),AC_KEY(S),AC_KEY(X),AC_KEY(Z),AC_KEY(Q),AC_KEY(E),AC_KEY(W),AC_KEY(R),
        AC_KEY(T),AC_KEY(Y),AC_KEY(RETURN),AC_KEY(RSHIFT),AC_KEY(F10),AC_KEY(BACKSPACE),
        AC_KEY(SPACE),AC_KEY(TAB),AC_KEY(LSHIFT),AC_KEY(LCTRL),AC_KEY(LALT),AC_KEY(RCTRL),
        AC_KEY(F1),AC_KEY(F2),AC_KEY(F3),AC_KEY(F4),AC_KEY(F5),AC_KEY(F6),
        AC_KEY(F7),AC_KEY(F8),AC_KEY(F9),AC_KEY(F10),AC_KEY(F11),AC_KEY(F12),
        AC_KEY(B),AC_KEY(C),AC_KEY(D),AC_KEY(F),AC_KEY(G),AC_KEY(H),AC_KEY(I),AC_KEY(J),
        AC_KEY(K),AC_KEY(L),AC_KEY(M),AC_KEY(N),AC_KEY(O),AC_KEY(P),AC_KEY(U),AC_KEY(V),
        AC_KEY(0),AC_KEY(1),AC_KEY(2),AC_KEY(3),AC_KEY(4),AC_KEY(5),AC_KEY(6),AC_KEY(7),
        AC_KEY(8),AC_KEY(9),AC_KEY(MINUS),AC_KEY(EQUALS)
#undef AC_KEY
    };
    static_assert(sizeof(keys)/sizeof(keys[0])==64);
    static Uint64 old=0;
    static int buttons=0;
    int motion_x=0, motion_y=0;
    bool moved=false;
    unsigned tail=__atomic_load_n(&ac_io->tail,__ATOMIC_RELAXED);
    const unsigned end=__atomic_load_n(&ac_io->head,__ATOMIC_ACQUIRE);
    while (tail!=end) {
        const auto *p=ac_io->input[tail%AC1_QUEUE_SIZE];
        Uint64 mask;
        memcpy(&mask,p,8);
        ac_active=!(p[12]&64);
        if (!ac_active) mask=0;
        if (ac_active && SDL_GetKeyboardFocus()!=sdl_window) SDL_SetKeyboardFocus(sdl_window);
        for (int i=0;i<64;i++) if ((old^mask)&(1ULL<<i))
            SDL_SendKeyboardKey(0,0,0,keys[i],!!(mask&(1ULL<<i)));
        old=mask;
        const int next=ac_active ? p[12]&35 : 0;
        ac_relative_aim=ac_active && ac_relative_pointer(p);
        if (ac_relative_aim) {
            if (ac_combat_active) {
                ac_aim_buttons=next;
                const int rising=next & ~buttons;
                const int bits[]={1,2,32};
                // SIO may sample after several host input polls. Hold a short
                // click across those polls so a fast press cannot vanish.
                for (int i=0;i<3;++i)
                    if (rising&bits[i]) ac_aim_click_until[i]=SDL_GetTicks()+100;
            } else ac_clear_aim_buttons();
            int x=p[8]+256*(p[9]&0x7f), y=p[10]+256*p[11];
            if (x&0x4000) x-=0x8000;
            if (y&0x8000) y-=0x10000;
            if (x || y) {
                motion_x=std::clamp(motion_x+x,-127,127);
                motion_y=std::clamp(motion_y+y,-127,127);
                moved=true;
                SDL_SendMouseMotion(0,sdl_window,0,true,x,y);
            }
        } else {
            ac_clear_aim_buttons();
            ac_aim_x=ac_aim_y=motion_x=motion_y=0;
            moved=false;
            if (ac_active) SDL_SendMouseMotion(0,sdl_window,0,false,p[8]+256*p[9],p[10]+256*p[11]);
        }
        for(int b=1;b<=3;b++) {
            int bit=b==1?1:b==2?32:2;
            if ((next^buttons)&bit) SDL_SendMouseButton(0,sdl_window,0,b,!!(next&bit));
        }
        buttons=next;
        if (ac_active && p[13]) SDL_SendMouseWheel(0,sdl_window,0,0,p[13]==1?1:-1,SDL_MOUSEWHEEL_NORMAL);
        if (!ac_active && SDL_GetKeyboardFocus()==sdl_window) SDL_SetKeyboardFocus(nullptr);
        __atomic_store_n(&ac_io->tail,++tail,__ATOMIC_RELEASE);
    }
    if (moved && ac_relative_aim) {
        ac_aim_x=motion_x;
        ac_aim_y=motion_y;
        ac_aim_time=SDL_GetTicks();
    }
}
static bool ac_poll(SDL_Event *ev) {
    ac_input();
    return SDL_PollEvent(ev);
}
extern "C" unsigned char *ac_begin_frame() {
    if (!ac_io) return nullptr;
    auto &f=ac_io->frames;
    int s=__atomic_load_n(&f.state,__ATOMIC_ACQUIRE);
    if (s!=AC1_WRITE0 && s!=AC1_WRITE1 && s!=AC1_MESH0 && s!=AC1_MESH1) return nullptr;
    int bank = s==AC1_WRITE1 || s==AC1_MESH1;
    f.scene[bank].count=0;
    return f.pixels[bank];
}
extern "C" void ac_gl_movie_frame(unsigned char *out, const AC1Movie *movie) {
    auto &frames=ac_io->frames;
    ac_copy_movie(&frames, out==frames.pixels[1], movie);
}
extern "C" void ac_end_frame() {
    __atomic_store_n(&ac_io->frames.state,AC1_READY,__ATOMIC_RELEASE);
}
static void ac_software(SDL_Renderer *renderer) {
    unsigned char *out=ac_begin_frame();
    if (!out) return;
    SDL_Surface *s=SDL_RenderReadPixels(renderer,nullptr);
    if (!s) return;
    SDL_Surface *target=SDL_CreateSurfaceFrom(AC1_WIDTH,AC1_HEIGHT,SDL_PIXELFORMAT_BGRA32,out,AC1_WIDTH*4);
    if (target && SDL_BlitSurfaceScaled(s,nullptr,target,nullptr,SDL_SCALEMODE_LINEAR)) ac_end_frame();
    SDL_DestroySurface(target);
    SDL_DestroySurface(s);
}
