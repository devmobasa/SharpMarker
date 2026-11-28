/* Owned input-method client for live text-input-v3 acceptance. No host socket is inherited. */
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <poll.h>
#include <unistd.h>
#include <wayland-client.h>
#include "ime.h"

static struct wl_seat *seat;
static struct zwp_input_method_manager_v2 *manager;
static struct zwp_input_method_v2 *method;
static struct wl_display *display;
static uint32_t serial;
static bool active, failed;

static void activate(void *data, struct zwp_input_method_v2 *input) {
    (void)data; (void)input; active = true;
}
static void deactivate(void *data, struct zwp_input_method_v2 *input) {
    (void)data; (void)input; active = false;
}
static void surrounding(void *data, struct zwp_input_method_v2 *input, const char *text, uint32_t cursor, uint32_t anchor) {
    (void)data; (void)input; (void)cursor; (void)anchor;
    if (strlen(text) > 4000) { fprintf(stderr, "surrounding text exceeds 4000 bytes\n"); failed = true; }
}
static void cause(void *data, struct zwp_input_method_v2 *input, uint32_t value) {
    (void)data; (void)input; (void)value;
}
static void content(void *data, struct zwp_input_method_v2 *input, uint32_t hint, uint32_t purpose) {
    (void)data; (void)input; (void)hint; (void)purpose;
}
static void done(void *data, struct zwp_input_method_v2 *input) {
    (void)data; (void)input; serial++;
    printf("state %u %s\n", serial, active ? "active" : "inactive"); fflush(stdout);
}
static void unavailable(void *data, struct zwp_input_method_v2 *input) {
    (void)data; (void)input; failed = true; fprintf(stderr, "input method unavailable\n");
}
static const struct zwp_input_method_v2_listener listener = {activate, deactivate, surrounding, cause, content, done, unavailable};

static void global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version) {
    (void)data; (void)version;
    if (!strcmp(interface, wl_seat_interface.name)) seat = wl_registry_bind(registry, name, &wl_seat_interface, 1);
    if (!strcmp(interface, zwp_input_method_manager_v2_interface.name))
        manager = wl_registry_bind(registry, name, &zwp_input_method_manager_v2_interface, 1);
}
static void removed(void *data, struct wl_registry *registry, uint32_t name) {
    (void)data; (void)registry; (void)name;
}
static const struct wl_registry_listener registry_listener = {global, removed};

int main(void) {
    if (!getenv("WAYSCRIBER_OWNED_PROBE")) { fprintf(stderr, "owned probe only\n"); return 2; }
    display = wl_display_connect(NULL);
    if (!display) return 1;
    struct wl_registry *registry = wl_display_get_registry(display);
    wl_registry_add_listener(registry, &registry_listener, NULL);
    if (wl_display_roundtrip(display) < 0 || !seat || !manager) return 1;
    method = zwp_input_method_manager_v2_get_input_method(manager, seat);
    zwp_input_method_v2_add_listener(method, &listener, NULL);
    if (wl_display_roundtrip(display) < 0 || failed) return 1;
    puts("ready"); fflush(stdout);
    for (;;) {
        if (wl_display_dispatch_pending(display) < 0 || wl_display_flush(display) < 0 || failed) return 1;
        struct pollfd descriptors[] = {{wl_display_get_fd(display), POLLIN, 0}, {STDIN_FILENO, POLLIN, 0}};
        if (poll(descriptors, 2, 10000) <= 0) return 1;
        if (descriptors[0].revents & (POLLERR | POLLHUP)) return 1;
        if (descriptors[0].revents & POLLIN) {
            if (wl_display_dispatch(display) < 0) return 1;
        }
        if (descriptors[1].revents & (POLLIN | POLLHUP)) {
            char line[4096];
            if (!fgets(line, sizeof line, stdin) || !strcmp(line, "quit\n")) break;
            line[strcspn(line, "\n")] = '\0';
            if (!active || !serial || strlen(line) > 4000) return 1;
            const char *preedit_prefix = "preedit ";
            if (!strncmp(line, preedit_prefix, strlen(preedit_prefix))) {
                const char *text = line + strlen(preedit_prefix);
                zwp_input_method_v2_set_preedit_string(method, text, (int32_t)strlen(text), (int32_t)strlen(text));
            } else {
                zwp_input_method_v2_set_preedit_string(method, "", 0, 0);
                zwp_input_method_v2_commit_string(method, line);
            }
            zwp_input_method_v2_commit(method, serial);
            if (wl_display_roundtrip(display) < 0) return 1;
            puts("committed"); fflush(stdout);
        }
    }
    zwp_input_method_v2_destroy(method);
    zwp_input_method_manager_v2_destroy(manager);
    wl_seat_destroy(seat);
    wl_registry_destroy(registry);
    wl_display_disconnect(display);
    return failed ? 1 : 0;
}
