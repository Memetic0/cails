#ifndef CAILS_MACOS_H
#define CAILS_MACOS_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

int32_t cails_native_abi_version(void);
int32_t cails_native_ping(int32_t value);

typedef void (*cails_mac_dispatch_cb)(void* user_data);
typedef void (*cails_mac_scheme_cb)(void* task_id, const char* method, const char* uri, void* user_data);
typedef void (*cails_mac_scheme_stop_cb)(void* task_id, void* user_data);
typedef void (*cails_mac_js_msg_cb)(void* user_data, const char* origin, const char* json);
typedef int32_t (*cails_mac_nav_cb)(void* user_data, const char* uri, int32_t is_main_frame);
typedef int32_t (*cails_mac_closing_cb)(void* user_data);
typedef void (*cails_mac_closed_cb)(void* user_data);

int32_t cails_mac_app_init(void);
void cails_mac_app_run(void);
void cails_mac_app_stop(void);
void cails_mac_dispatch_async(cails_mac_dispatch_cb cb, void* user_data);
int32_t cails_mac_is_dark_theme(void);
int32_t cails_mac_get_primary_screen(int32_t* x, int32_t* y, int32_t* w, int32_t* h, double* scale);

void* cails_mac_window_create(
    const char* title,
    int32_t width,
    int32_t height,
    int32_t resizable,
    int32_t frameless,
    int32_t always_on_top,
    int32_t backdrop_kind,
    int32_t enable_devtools,
    cails_mac_scheme_cb scheme_cb,
    cails_mac_scheme_stop_cb scheme_stop_cb,
    cails_mac_js_msg_cb js_msg_cb,
    cails_mac_nav_cb nav_cb,
    cails_mac_closing_cb closing_cb,
    cails_mac_closed_cb closed_cb,
    void* user_data);

void cails_mac_window_show(void* handle);
void cails_mac_window_hide(void* handle);
void cails_mac_window_focus(void* handle);
void cails_mac_window_center(void* handle);
void cails_mac_window_set_title(void* handle, const char* title);
void cails_mac_window_set_bounds(void* handle, int32_t x, int32_t y, int32_t w, int32_t h);
void cails_mac_window_set_state(void* handle, int32_t state);
void cails_mac_window_set_always_on_top(void* handle, int32_t on_top);
void cails_mac_window_start_drag(void* handle);
void cails_mac_window_close(void* handle);
void* cails_mac_window_get_nswindow(void* handle);

void cails_mac_webview_navigate(void* handle, const char* uri);
void cails_mac_webview_reload(void* handle);
void cails_mac_webview_add_document_start_script(void* handle, const char* script);
void cails_mac_webview_eval_js(void* handle, const char* script);

void cails_mac_scheme_finish(
    void* task_ptr,
    int32_t status_code,
    const char* content_type,
    const uint8_t* data,
    int32_t length,
    const char* header_names_csv,
    const char* header_values_nl);

#ifdef __cplusplus
}
#endif

#endif /* CAILS_MACOS_H */
