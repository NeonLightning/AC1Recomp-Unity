extern unsigned char *ac_begin_frame(void);
extern void ac_end_frame(void);
static void ac_gl_capture(void) {
    unsigned char *out=ac_begin_frame();
    if (!out) return;
    int w=0,h=0;
    SDL_GetWindowSizeInPixels(s_win,&w,&h);
    if (w!=960 || h!=540) return;
    static unsigned char pixels[540][960*4];
    glReadPixels(0,0,w,h,GL_BGRA,GL_UNSIGNED_BYTE,pixels);
    for (int i=0;i<h;i++) memcpy(out+i*w*4,pixels[h-i-1],w*4);
    ac_end_frame();
}
