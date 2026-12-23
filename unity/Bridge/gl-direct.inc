extern unsigned char *ac_begin_frame(void);
extern void ac_end_frame(void);
extern void ac_gl_movie_frame(unsigned char *out, const AC1Movie *movie);

// The optional present thread owns each submitted slot until the swap ends.
// Copy the scanout before the emulator reuses its decode buffer.
static AC1Movie ac_queued_movies[PT_MAX_SLOTS];
static unsigned char ac_movie_pixels[PT_MAX_SLOTS][AC1_BYTES];
static void ac_queue_movie(int slot) {
    if (slot < 0) return;
    AC1Movie *queued = &ac_queued_movies[slot];
    *queued = ac_gl_movie;
    if (ac_movie_valid(queued)) {
        memcpy(ac_movie_pixels[slot], queued->pixels, queued->width * queued->height * 4);
        queued->pixels = ac_movie_pixels[slot];
    }
}
static void ac_gl_capture(int slot) {
    unsigned char *out=ac_begin_frame();
    if (!out) return;
    const AC1Movie *movie = slot < 0 ? &ac_gl_movie : &ac_queued_movies[slot];
    if (ac_movie_valid(movie)) {
        ac_gl_movie_frame(out, movie);
        ac_end_frame();
        return;
    }
    int w=0,h=0;
    SDL_GetWindowSizeInPixels(s_win,&w,&h);
    if (w!=960 || h!=540) return;
    static unsigned char pixels[540][960*4];
    glReadPixels(0,0,w,h,GL_BGRA,GL_UNSIGNED_BYTE,pixels);
    for (int i=0;i<h;i++) memcpy(out+i*w*4,pixels[h-i-1],w*4);
    ac_end_frame();
}
