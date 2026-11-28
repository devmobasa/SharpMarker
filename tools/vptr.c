/* Scripted virtual pointer for an isolated compositor.
 * usage: vptr WIDTH HEIGHT [OUTPUT]  (commands on stdin, one per line)
 *   move X Y | down [BTN] | up [BTN] | click X Y [BTN] | rclick X Y | mclick X Y
 *   drag X1 Y1 X2 Y2 [STEPS] | path X,Y X,Y ... | scroll DY | sleep MS
 * BTN: left|right|middle (default left) */
#include <stdint.h>
#include <signal.h>
#include <fcntl.h>
#include <xkbcommon/xkbcommon.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <unistd.h>
#include <wayland-client.h>
#include "vp.h"
#include "vk.h"

static struct zwlr_virtual_pointer_manager_v1 *manager;
static struct wl_display *display;
static struct zwlr_virtual_pointer_v1 *ptr;
static int W, H, cx, cy;
static struct zwp_virtual_keyboard_manager_v1 *keyboard_manager;
static struct zwp_virtual_keyboard_v1 *keyboard;
static struct wl_seat *seat;
static uint32_t control_mask, alt_mask;
static volatile sig_atomic_t stopping;
static void interrupted(int signal) { (void)signal; stopping = 1; }
static const char *output_name;
static struct wl_output *selected_output;
static struct wl_output *outputs[32];
static unsigned output_count;

static void geometry(void *d, struct wl_output *o, int32_t x, int32_t y,
                     int32_t w, int32_t h, int32_t subpixel,
                     const char *make, const char *model, int32_t transform) {
    (void)d; (void)o; (void)x; (void)y; (void)w; (void)h;
    (void)subpixel; (void)make; (void)model; (void)transform;
}
static void mode(void *d, struct wl_output *o, uint32_t flags, int32_t w, int32_t h, int32_t refresh) {
    (void)d; (void)o; (void)flags; (void)w; (void)h; (void)refresh;
}
static void done(void *d, struct wl_output *o) { (void)d; (void)o; }
static void scale(void *d, struct wl_output *o, int32_t factor) { (void)d; (void)o; (void)factor; }
static void name(void *d, struct wl_output *o, const char *value) {
    (void)d;
    if (output_name && strcmp(output_name, value) == 0) selected_output = o;
}
static void description(void *d, struct wl_output *o, const char *value) { (void)d; (void)o; (void)value; }
static const struct wl_output_listener ol = {geometry, mode, done, scale, name, description};

static void global(void *d, struct wl_registry *r, uint32_t n, const char *i, uint32_t v) {
    (void)d;
    if (strcmp(i, zwlr_virtual_pointer_manager_v1_interface.name) == 0)
        manager = wl_registry_bind(r, n, &zwlr_virtual_pointer_manager_v1_interface, v < 2 ? v : 2);
    if (strcmp(i, zwp_virtual_keyboard_manager_v1_interface.name) == 0)
        keyboard_manager = wl_registry_bind(r, n, &zwp_virtual_keyboard_manager_v1_interface, 1);
    if (!seat && strcmp(i, wl_seat_interface.name) == 0)
        seat = wl_registry_bind(r, n, &wl_seat_interface, 1);
    if (output_name && strcmp(i, wl_output_interface.name) == 0 && v >= 4 && output_count < 32) {
        struct wl_output *output = wl_registry_bind(r, n, &wl_output_interface, 4);
        outputs[output_count++] = output;
        wl_output_add_listener(output, &ol, NULL);
    }
}
static void global_remove(void *d, struct wl_registry *r, uint32_t n) { (void)d; (void)r; (void)n; }
static const struct wl_registry_listener rl = {global, global_remove};

static uint32_t now_ms(void) {
    struct timespec t;
    clock_gettime(CLOCK_MONOTONIC, &t);
    return (uint32_t)(t.tv_sec * 1000u + t.tv_nsec / 1000000u);
}
static int start_keyboard(void) {
    if (keyboard) return 1;
    if (!keyboard_manager || !seat) { fprintf(stderr, "virtual keyboard unavailable\n"); return 0; }
    struct xkb_context *context = xkb_context_new(XKB_CONTEXT_NO_FLAGS);
    if (!context) return 0;
    struct xkb_rule_names names = {.layout = "us"};
    struct xkb_keymap *map = xkb_keymap_new_from_names(context, &names, XKB_KEYMAP_COMPILE_NO_FLAGS);
    if (!map) { xkb_context_unref(context); return 0; }
    char *text = xkb_keymap_get_as_string(map, XKB_KEYMAP_FORMAT_TEXT_V1);
    char path[] = "/tmp/sharp-next-owned-keymap-XXXXXX";
    int fd = text ? mkstemp(path) : -1;
    if (fd >= 0) unlink(path);
    size_t size = text ? strlen(text) + 1 : 0;
    int success = fd >= 0 && write(fd, text, size) == (ssize_t)size;
    if (success) {
        control_mask = 1u << xkb_keymap_mod_get_index(map, XKB_MOD_NAME_CTRL);
        alt_mask = 1u << xkb_keymap_mod_get_index(map, XKB_MOD_NAME_ALT);
        keyboard = zwp_virtual_keyboard_manager_v1_create_virtual_keyboard(keyboard_manager, seat);
        zwp_virtual_keyboard_v1_keymap(keyboard, WL_KEYBOARD_KEYMAP_FORMAT_XKB_V1, fd, (uint32_t)size);
        success = wl_display_roundtrip(display) >= 0;
    }
    if (fd >= 0) close(fd);
    free(text);
    xkb_keymap_unref(map);
    xkb_context_unref(context);
    return success;
}
static void modifiers(int held) {
    if (!keyboard) return;
    zwp_virtual_keyboard_v1_modifiers(keyboard, held ? control_mask | alt_mask : 0, 0, 0, 0);
    wl_display_roundtrip(display);
}
static void tap_key(uint32_t code) {
    zwp_virtual_keyboard_v1_key(keyboard, now_ms(), code, WL_KEYBOARD_KEY_STATE_PRESSED);
    zwp_virtual_keyboard_v1_key(keyboard, now_ms(), code, WL_KEYBOARD_KEY_STATE_RELEASED);
    wl_display_roundtrip(display);
}
/* Space held across pointer commands, as a board move with Space+drag needs; released at the end like the buttons. */
static int space_held;
static void hold_space(int held) {
    space_held = held;
    zwp_virtual_keyboard_v1_key(keyboard, now_ms(), 57, held ? WL_KEYBOARD_KEY_STATE_PRESSED : WL_KEYBOARD_KEY_STATE_RELEASED);
    wl_display_roundtrip(display);
}
static void mv(int x, int y) {
    if (x < 0) x = 0; if (y < 0) y = 0; if (x >= W) x = W - 1; if (y >= H) y = H - 1;
    cx = x; cy = y;
    struct timespec event_time; clock_gettime(CLOCK_REALTIME, &event_time);
    printf("motion %lld %d %d\n", (long long)event_time.tv_sec * 1000000 + event_time.tv_nsec / 1000, x, y); fflush(stdout);
    zwlr_virtual_pointer_v1_motion_absolute(ptr, now_ms(), (uint32_t)x, (uint32_t)y, (uint32_t)W, (uint32_t)H);
    zwlr_virtual_pointer_v1_frame(ptr);
    wl_display_roundtrip(display);
}
static uint32_t btn(const char *s) {
    if (!s || !*s || strcmp(s, "left") == 0) return 0x110;
    if (strcmp(s, "right") == 0) return 0x111;
    if (strcmp(s, "middle") == 0) return 0x112;
    return 0x110;
}
static void press(uint32_t b, int down) {
    zwlr_virtual_pointer_v1_button(ptr, now_ms(), b, down ? 1 : 0);
    zwlr_virtual_pointer_v1_frame(ptr);
    wl_display_roundtrip(display);
}
static void glide(int x2, int y2, int steps) {
    int x1 = cx, y1 = cy;
    for (int s = 1; s <= steps && !stopping; s++) {
        usleep(12000);
        mv(x1 + (x2 - x1) * s / steps, y1 + (y2 - y1) * s / steps);
    }
}

int main(int argc, char **argv) {
    if (argc != 3 && argc != 4) { fprintf(stderr, "usage: %s W H [OUTPUT] < script\n", argv[0]); return 2; }
    struct sigaction handler = {.sa_handler = interrupted};
    sigemptyset(&handler.sa_mask);
    sigaction(SIGINT, &handler, NULL);
    sigaction(SIGHUP, &handler, NULL);
    sigaction(SIGTERM, &handler, NULL);
    W = atoi(argv[1]); H = atoi(argv[2]);
    if (W <= 0 || H <= 0) return 2;
    if (argc == 4) output_name = argv[3];
    display = wl_display_connect(NULL);
    if (!display) { perror("connect"); return 1; }
    struct wl_registry *reg = wl_display_get_registry(display);
    wl_registry_add_listener(reg, &rl, NULL);
    wl_display_roundtrip(display);
    if (!manager) { fprintf(stderr, "no virtual pointer manager\n"); return 1; }
    wl_display_roundtrip(display);
    if (output_name) {
        if (!selected_output || wl_proxy_get_version((struct wl_proxy *)manager) < 2) {
            fprintf(stderr, "named output or virtual pointer v2 unavailable\n");
            return 1;
        }
        ptr = zwlr_virtual_pointer_manager_v1_create_virtual_pointer_with_output(manager, NULL, selected_output);
    } else ptr = zwlr_virtual_pointer_manager_v1_create_virtual_pointer(manager, NULL);
    wl_display_roundtrip(display);

    /* Hotplug can deliver a placeholder enter position (-1,-1) without motion.
     * Establish a real motion before any scripted press uses its position. */
    mv(0, 0);
    mv(W > 1 ? 1 : 0, H > 1 ? 1 : 0);

    int rejected = 0;
    char line[8192];
    while (!stopping && fgets(line, sizeof line, stdin)) {
        char cmd[32] = {0}, a[32] = {0};
        int x1, y1, x2, y2, n = 0;
        if (sscanf(line, "%31s", cmd) != 1 || cmd[0] == '#') continue;
        unsigned acknowledgement = 0;
        long long emitted = 0;
        if (!strcmp(cmd, "ack")) {
            int offset = 0;
            if (sscanf(line, "%*s %u %n", &acknowledgement, &offset) != 1 || !acknowledgement ||
                sscanf(line + offset, "%31s", cmd) != 1 || (strcmp(cmd, "warp") && strcmp(cmd, "scroll"))) {
                fprintf(stderr, "invalid acknowledged motion\n"); rejected = 1; break;
            }
            memmove(line, line + offset, strlen(line + offset) + 1);
            struct timespec stamp; clock_gettime(CLOCK_REALTIME, &stamp);
            emitted = (long long)stamp.tv_sec * 1000000 + stamp.tv_nsec / 1000;
        }
        if (!strcmp(cmd, "mods") && sscanf(line, "%*s %31s", a) == 1) {
            if ((strcmp(a, "none") && strcmp(a, "ctrl-alt")) || !start_keyboard()) { rejected = 1; break; }
            modifiers(!strcmp(a, "ctrl-alt"));
        } else if (!strcmp(cmd, "key") && sscanf(line, "%*s %31s", a) == 1) {
            uint32_t code = !strcmp(a, "f") ? 33 : !strcmp(a, "equal") ? 13 : 0;
            if (!code || !start_keyboard()) { rejected = 1; break; }
            tap_key(code);
        } else if ((!strcmp(cmd, "keydown") || !strcmp(cmd, "keyup")) && sscanf(line, "%*s %31s", a) == 1) {
            if (strcmp(a, "space") || !start_keyboard()) { rejected = 1; break; }
            hold_space(!strcmp(cmd, "keydown"));
        } else if (!strcmp(cmd, "move") && sscanf(line, "%*s %d %d", &x1, &y1) == 2) glide(x1, y1, 8);
        else if (!strcmp(cmd, "warp") && sscanf(line, "%*s %d %d", &x1, &y1) == 2) mv(x1, y1);
        else if (!strcmp(cmd, "down")) { sscanf(line, "%*s %31s", a); press(btn(a), 1); }
        else if (!strcmp(cmd, "up")) { sscanf(line, "%*s %31s", a); press(btn(a), 0); }
        else if (!strcmp(cmd, "click") && sscanf(line, "%*s %d %d %31s", &x1, &y1, a) >= 2) {
            glide(x1, y1, 6); usleep(30000); press(btn(a), 1); usleep(40000); press(btn(a), 0);
        } else if (!strcmp(cmd, "dclick") && sscanf(line, "%*s %d %d", &x1, &y1) == 2) {
            glide(x1, y1, 6); press(0x110, 1); press(0x110, 0); usleep(60000); press(0x110, 1); press(0x110, 0);
        } else if (!strcmp(cmd, "drag") && (n = sscanf(line, "%*s %d %d %d %d %d", &x1, &y1, &x2, &y2, &n)) >= 4) {
            int steps = 0;
            if (sscanf(line, "%*s %*d %*d %*d %*d %d", &steps) != 1 || steps <= 0) steps = 20;
            glide(x1, y1, 6); usleep(30000); press(0x110, 1); glide(x2, y2, steps); usleep(30000); press(0x110, 0);
        } else if (!strcmp(cmd, "path")) {
            char *p = line + 4; int first = 1;
            while (*p) {
                while (*p == ' ' || *p == '\t') p++;
                if (sscanf(p, "%d,%d", &x1, &y1) != 2) break;
                if (first) { glide(x1, y1, 6); usleep(30000); press(0x110, 1); first = 0; }
                else glide(x1, y1, 4);
                while (*p && *p != ' ' && *p != '\n') p++;
            }
            usleep(30000); press(0x110, 0);
        } else if (!strcmp(cmd, "scroll") && sscanf(line, "%*s %d", &y1) == 1) {
            zwlr_virtual_pointer_v1_axis_source(ptr, WL_POINTER_AXIS_SOURCE_WHEEL);
            zwlr_virtual_pointer_v1_axis_discrete(ptr, now_ms(), WL_POINTER_AXIS_VERTICAL_SCROLL,
                                                  wl_fixed_from_int(15 * y1), y1);
            zwlr_virtual_pointer_v1_frame(ptr);
            wl_display_roundtrip(display);
        } else if (!strcmp(cmd, "sleep") && sscanf(line, "%*s %d", &x1) == 1) usleep((useconds_t)x1 * 1000);
        else if (!strcmp(cmd, "barrier") && sscanf(line, "%*s %31s", a) == 1) {
            struct timespec t; clock_gettime(CLOCK_REALTIME, &t);
            printf("%s %lld\n", a, (long long)t.tv_sec * 1000000 + t.tv_nsec / 1000); fflush(stdout);
        } else { fprintf(stderr, "bad command: %s", line); rejected = 1; }
        if (acknowledgement && !rejected) {
            struct timespec stamp; clock_gettime(CLOCK_REALTIME, &stamp);
            printf("ack %u %lld %lld\n", acknowledgement, emitted,
                   (long long)stamp.tv_sec * 1000000 + stamp.tv_nsec / 1000); fflush(stdout);
        }
    }
    if (space_held) hold_space(0);
    modifiers(0);
    press(0x110, 0);
    press(0x111, 0);
    press(0x112, 0);
    if (keyboard) zwp_virtual_keyboard_v1_destroy(keyboard);
    if (keyboard_manager) zwp_virtual_keyboard_manager_v1_destroy(keyboard_manager);
    if (seat) wl_seat_destroy(seat);
    zwlr_virtual_pointer_v1_destroy(ptr);
    for (unsigned i = 0; i < output_count; i++) wl_output_release(outputs[i]);
    zwlr_virtual_pointer_manager_v1_destroy(manager);
    wl_registry_destroy(reg);
    wl_display_roundtrip(display);
    wl_display_disconnect(display);
    return rejected ? 2 : 0;
}
