/* Shim minimal libSDL3.so.0 pentru Terraria pe sisteme doar cu SDL2. */
#include <stdio.h>
#include <stdbool.h>
#include <dlfcn.h>

static void *sdl2(void) {
    static void *h = NULL;
    if (!h) h = dlopen("libSDL2-2.0.so.0", RTLD_LAZY | RTLD_NOLOAD);
    if (!h) h = dlopen("libSDL2-2.0.so.0", RTLD_LAZY);
    return h;
}
static const char *fwd_str(const char *name) {
    void *h = sdl2();
    const char *(*f)(void) = h ? (const char *(*)(void))dlsym(h, name) : NULL;
    return f ? f() : NULL;
}

int SDL_GetVersion(void) { return 3002000; }
const char *SDL_GetRevision(void) { return "sdl3shim-over-SDL2"; }
const char *SDL_GetCurrentVideoDriver(void) { return fwd_str("SDL_GetCurrentVideoDriver"); }
const char *SDL_GetCurrentAudioDriver(void) { return fwd_str("SDL_GetCurrentAudioDriver"); }
const char *SDL_GetError(void) { const char *e = fwd_str("SDL_GetError"); return e ? e : ""; }

typedef struct { unsigned int flags; int buttonID; const char *text; } BtnData;
typedef struct {
    unsigned int flags; void *window; const char *title; const char *message;
    int numbuttons; const BtnData *buttons; const void *colorScheme;
} MsgBoxData;

bool SDL_ShowMessageBox(const MsgBoxData *d, int *buttonid) {
    fprintf(stderr, "[sdl3shim] MessageBox: %s: %s\n",
            d && d->title ? d->title : "", d && d->message ? d->message : "");
    if (buttonid) *buttonid = -1;
    return false;
}

void *SDL_IOFromFile(const char *file, const char *mode) { return NULL; }
void *SDL_CreateSurfaceFrom(int w, int h, unsigned int fmt, void *px, int pitch) { return NULL; }
bool SDL_SavePNG_IO(void *surface, void *io, bool closeio) { return false; }
void SDL_DestroySurface(void *surface) { }
