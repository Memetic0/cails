#ifndef CAILS_LINUX_WEBVIEW_H
#define CAILS_LINUX_WEBVIEW_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

typedef void (*cails_idle_cb)(void* user_data);
typedef void (*cails_scheme_cb)(void* scheme_req, void* webview, const char* method, const char* uri, void* user_data);
typedef void (*cails_js_msg_cb)(void* user_data, const char* origin, const char* json);
typedef int32_t (*cails_nav_cb)(void* user_data, const char* uri, int32_t is_main_frame);
typedef int32_t (*cails_closing_cb)(void* user_data);
typedef void (*cails_closed_cb)(void* user_data);
typedef void (*cails_win_event_cb)(void* user_data, int32_t kind, int32_t a, int32_t b, int32_t c, int32_t d);

int32_t cails_gtk_try_init(void);
void cails_gtk_run_loop(void);
void cails_gtk_quit_loop(void);
void cails_gtk_post_idle(cails_idle_cb cb, cails_idle_cb destroy_cb, void* user_data);
int32_t cails_gtk_is_dark_theme(void);
int32_t cails_gtk_get_primary_screen(int32_t* x, int32_t* y, int32_t* w, int32_t* h, double* scale);

void* cails_wk_context_create(int32_t enable_sandbox, cails_scheme_cb scheme_cb, void* user_data);
void cails_wk_context_destroy(void* ctx);
void cails_wk_scheme_finish(
    void* scheme_req,
    int32_t status_code,
    const char* content_type,
    const uint8_t* body_ptr,
    int32_t body_len,
    const char* csp_header,
    const char* etag_header);

void* cails_gtk_window_create(
    void* wk_ctx,
    const char* title,
    int32_t width,
    int32_t height,
    int32_t min_w,
    int32_t min_h,
    int32_t max_w,
    int32_t max_h,
    int32_t resizable,
    int32_t frameless,
    int32_t always_on_top,
    int32_t enable_devtools,
    cails_js_msg_cb msg_cb,
    cails_nav_cb nav_cb,
    cails_closing_cb closing_cb,
    cails_closed_cb closed_cb,
    void* user_data);

void cails_gtk_window_show(void* handle);
void cails_gtk_window_hide(void* handle);
void cails_gtk_window_focus(void* handle);
void cails_gtk_window_center(void* handle);
void cails_gtk_window_set_title(void* handle, const char* title);
void cails_gtk_window_set_bounds(void* handle, int32_t x, int32_t y, int32_t w, int32_t h);
void cails_gtk_window_get_bounds(void* handle, int32_t* x, int32_t* y, int32_t* w, int32_t* h);
void cails_gtk_window_set_state(void* handle, int32_t state);
void cails_gtk_window_set_keep_above(void* handle, int32_t keep_above);
void cails_gtk_window_begin_move_drag(void* handle);
void cails_gtk_window_close(void* handle);
void cails_gtk_window_set_event_callback(void* handle, cails_win_event_cb event_cb);
void* cails_gtk_window_get_webview(void* handle);

void cails_wk_webview_add_start_script(void* handle, const char* script);
void cails_wk_webview_navigate(void* handle, const char* uri);
void cails_wk_webview_reload(void* handle);
void cails_wk_webview_eval_js(void* handle, const char* script);
void cails_wk_webview_open_devtools(void* handle);

#ifdef __cplusplus
}
#endif

#endif /* CAILS_LINUX_WEBVIEW_H */
