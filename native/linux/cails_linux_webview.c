#include "cails_linux_webview.h"

#include <fcntl.h>
#include <gtk/gtk.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/random.h>
#include <unistd.h>
#include <webkit2/webkit2.h>

typedef struct {
    cails_idle_cb cb;
    cails_idle_cb destroy_cb;
    void* user_data;
} CailsIdlePayload;

typedef struct {
    cails_scheme_cb cb;
    void* user_data;
} CailsSchemeCtx;

typedef struct {
    GtkWidget* window;
    GtkWidget* vbox;
    GtkAccelGroup* accel_group;
    WebKitWebView* webview;
    WebKitUserContentManager* ucm;
    cails_js_msg_cb msg_cb;
    cails_nav_cb nav_cb;
    cails_closing_cb closing_cb;
    cails_closed_cb closed_cb;
    cails_win_event_cb event_cb;
    void* user_data;
    int32_t closed;
    char bridge_token[33];
} CailsWindowPeer;

static void generate_bridge_token(char out_hex[33]) {
    static const char hex[] = "0123456789abcdef";
    uint8_t raw[16] = {0};
    ssize_t got = 0;
    while (got < (ssize_t)sizeof(raw)) {
        ssize_t n = getrandom(raw + got, sizeof(raw) - (size_t)got, 0);
        if (n > 0) {
            got += n;
            continue;
        }
        int fd = open("/dev/urandom", O_RDONLY);
        if (fd >= 0) {
            while (got < (ssize_t)sizeof(raw)) {
                ssize_t r = read(fd, raw + got, sizeof(raw) - (size_t)got);
                if (r <= 0) {
                    break;
                }
                got += r;
            }
            close(fd);
        }
        break;
    }
    for (int i = 0; i < 16; i++) {
        out_hex[i * 2] = hex[(raw[i] >> 4) & 0x0F];
        out_hex[i * 2 + 1] = hex[raw[i] & 0x0F];
    }
    out_hex[32] = '\0';
}

static int32_t constant_time_prefix_match(const char* str, const char token[33]) {
    size_t len = strlen(str);
    if (len < 33 || str[32] != ':') {
        return 0;
    }
    unsigned char diff = 0;
    for (size_t i = 0; i < 32; i++) {
        diff |= (unsigned char)(str[i] ^ token[i]);
    }
    return diff == 0 ? 1 : 0;
}

static gboolean on_idle_trampoline(gpointer data) {
    CailsIdlePayload* p = (CailsIdlePayload*)data;
    if (p != NULL && p->cb != NULL) {
        void* user_data = p->user_data;
        p->user_data = NULL;
        p->cb(user_data);
    }
    return G_SOURCE_REMOVE;
}

static void on_idle_destroy(gpointer data) {
    CailsIdlePayload* p = (CailsIdlePayload*)data;
    if (p != NULL) {
        if (p->user_data != NULL && p->destroy_cb != NULL) {
            void* user_data = p->user_data;
            p->user_data = NULL;
            p->destroy_cb(user_data);
        }
        free(p);
    }
}

static gboolean on_quit_idle(gpointer data) {
    (void)data;
    if (gtk_main_level() > 0) {
        gtk_main_quit();
    }
    return G_SOURCE_REMOVE;
}

int32_t cails_gtk_try_init(void) {
    return gtk_init_check(NULL, NULL) ? 1 : 0;
}

void cails_gtk_run_loop(void) {
    gtk_main();
}

void cails_gtk_quit_loop(void) {
    g_idle_add_full(G_PRIORITY_HIGH_IDLE, on_quit_idle, NULL, NULL);
}

void cails_gtk_post_idle(cails_idle_cb cb, cails_idle_cb destroy_cb, void* user_data) {
    CailsIdlePayload* p = (CailsIdlePayload*)malloc(sizeof(CailsIdlePayload));
    if (p == NULL) {
        if (destroy_cb != NULL) {
            destroy_cb(user_data);
        }
        return;
    }
    p->cb = cb;
    p->destroy_cb = destroy_cb;
    p->user_data = user_data;
    g_idle_add_full(G_PRIORITY_HIGH_IDLE, on_idle_trampoline, p, on_idle_destroy);
}

int32_t cails_gtk_is_dark_theme(void) {
    GtkSettings* settings = gtk_settings_get_default();
    if (settings == NULL) {
        return 0;
    }
    gboolean prefer_dark = FALSE;
    gchar* theme_name = NULL;
    g_object_get(settings, "gtk-application-prefer-dark-theme", &prefer_dark, "gtk-theme-name", &theme_name, NULL);
    int32_t is_dark = prefer_dark ? 1 : 0;
    if (!is_dark && theme_name != NULL && (strstr(theme_name, "dark") != NULL || strstr(theme_name, "Dark") != NULL)) {
        is_dark = 1;
    }
    g_free(theme_name);
    return is_dark;
}

int32_t cails_gtk_get_primary_screen(int32_t* x, int32_t* y, int32_t* w, int32_t* h, double* scale) {
    GdkDisplay* display = gdk_display_get_default();
    if (display == NULL) {
        return 0;
    }
    GdkMonitor* mon = gdk_display_get_primary_monitor(display);
    if (mon == NULL && gdk_display_get_n_monitors(display) > 0) {
        mon = gdk_display_get_monitor(display, 0);
    }
    if (mon == NULL) {
        return 0;
    }
    GdkRectangle rect;
    gdk_monitor_get_geometry(mon, &rect);
    if (x) *x = rect.x;
    if (y) *y = rect.y;
    if (w) *w = rect.width;
    if (h) *h = rect.height;
    if (scale) *scale = (double)gdk_monitor_get_scale_factor(mon);
    return 1;
}

static void on_uri_scheme_request(WebKitURISchemeRequest* request, gpointer user_data) {
    CailsSchemeCtx* ctx = (CailsSchemeCtx*)user_data;
    if (ctx == NULL || ctx->cb == NULL) {
        return;
    }
    g_object_ref(request);
    WebKitWebView* webview = webkit_uri_scheme_request_get_web_view(request);
    const char* method = webkit_uri_scheme_request_get_http_method(request);
    const char* uri = webkit_uri_scheme_request_get_uri(request);
    ctx->cb(request, (void*)webview, method != NULL ? method : "GET", uri != NULL ? uri : "cails://app/", ctx->user_data);
}

static void on_scheme_ctx_destroy(gpointer user_data) {
    free(user_data);
}

void* cails_wk_context_create(int32_t enable_sandbox, cails_scheme_cb scheme_cb, void* user_data) {
    WebKitWebContext* ctx = webkit_web_context_new();
    webkit_web_context_set_sandbox_enabled(ctx, enable_sandbox != 0);

    WebKitSecurityManager* sec = webkit_web_context_get_security_manager(ctx);
    webkit_security_manager_register_uri_scheme_as_secure(sec, "cails");
    webkit_security_manager_register_uri_scheme_as_cors_enabled(sec, "cails");

    CailsSchemeCtx* sctx = (CailsSchemeCtx*)malloc(sizeof(CailsSchemeCtx));
    if (sctx != NULL) {
        sctx->cb = scheme_cb;
        sctx->user_data = user_data;
        webkit_web_context_register_uri_scheme(ctx, "cails", on_uri_scheme_request, sctx, on_scheme_ctx_destroy);
    }
    return ctx;
}

void cails_wk_context_destroy(void* ctx) {
    if (ctx != NULL) {
        g_object_unref(G_OBJECT(ctx));
    }
}

void cails_wk_scheme_finish(
    void* scheme_req,
    int32_t status_code,
    const char* content_type,
    const uint8_t* body_ptr,
    int32_t body_len,
    const char* csp_header,
    const char* etag_header) {
    if (scheme_req == NULL) {
        return;
    }
    WebKitURISchemeRequest* req = WEBKIT_URI_SCHEME_REQUEST(scheme_req);
    GInputStream* stream = NULL;
    if (body_len > 0 && body_ptr != NULL) {
        gpointer copy = g_memdup2(body_ptr, (gsize)body_len);
        stream = g_memory_input_stream_new_from_data(copy, (gssize)body_len, g_free);
    } else {
        stream = g_memory_input_stream_new();
    }

    WebKitURISchemeResponse* resp = webkit_uri_scheme_response_new(stream, (gint64)(body_len > 0 ? body_len : 0));
    webkit_uri_scheme_response_set_status(resp, (guint)status_code, NULL);
    webkit_uri_scheme_response_set_content_type(resp, content_type != NULL ? content_type : "application/octet-stream");

    SoupMessageHeaders* headers = soup_message_headers_new(SOUP_MESSAGE_HEADERS_RESPONSE);
    soup_message_headers_append(headers, "Access-Control-Allow-Origin", "cails://app");
    soup_message_headers_append(headers, "Accept-Ranges", "bytes");
    if (csp_header != NULL && csp_header[0] != '\0') {
        soup_message_headers_append(headers, "Content-Security-Policy", csp_header);
    }
    if (etag_header != NULL && etag_header[0] != '\0') {
        soup_message_headers_append(headers, "ETag", etag_header);
    }
    webkit_uri_scheme_response_set_http_headers(resp, headers);

    webkit_uri_scheme_request_finish_with_response(req, resp);
    g_object_unref(resp);
    g_object_unref(stream);
    g_object_unref(req);
}

static void on_script_message(WebKitUserContentManager* ucm, WebKitJavascriptResult* res, gpointer user_data) {
    (void)ucm;
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer == NULL || peer->msg_cb == NULL || res == NULL) {
        return;
    }
    JSCValue* val = webkit_javascript_result_get_js_value(res);
    if (val == NULL) {
        return;
    }
    gchar* str = jsc_value_to_string(val);
    if (str != NULL) {
        if (constant_time_prefix_match(str, peer->bridge_token)) {
            const char* uri = peer->webview != NULL ? webkit_web_view_get_uri(peer->webview) : NULL;
            const char* safe_origin = (uri != NULL && uri[0] != '\0') ? uri : "about:blank";
            peer->msg_cb(peer->user_data, safe_origin, str + 33);
        } else {
            /* Reject messages without the top-frame-only per-WebView token (e.g., forged subframe postMessage). */
            peer->msg_cb(peer->user_data, "about:subframe", str);
        }
        g_free(str);
    }
}

static gboolean on_decide_policy(
    WebKitWebView* webview,
    WebKitPolicyDecision* decision,
    WebKitPolicyDecisionType type,
    gpointer user_data) {
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer == NULL || peer->nav_cb == NULL) {
        return FALSE;
    }
    if (type != WEBKIT_POLICY_DECISION_TYPE_NAVIGATION_ACTION &&
        type != WEBKIT_POLICY_DECISION_TYPE_NEW_WINDOW_ACTION) {
        return FALSE;
    }
    WebKitNavigationPolicyDecision* nav = WEBKIT_NAVIGATION_POLICY_DECISION(decision);
    WebKitNavigationAction* action = webkit_navigation_policy_decision_get_navigation_action(nav);
    WebKitURIRequest* req = action != NULL ? webkit_navigation_action_get_request(action) : NULL;
    const char* uri = req != NULL ? webkit_uri_request_get_uri(req) : NULL;

    if (type == WEBKIT_POLICY_DECISION_TYPE_NEW_WINDOW_ACTION) {
        webkit_policy_decision_ignore(decision);
        if (uri != NULL && uri[0] != '\0') {
            int32_t is_user = (action != NULL && webkit_navigation_action_is_user_gesture(action)) ? 1 : 0;
            if (peer->nav_cb(peer->user_data, uri, is_user) != 0) {
                webkit_web_view_load_uri(webview, uri);
            }
        }
        return TRUE;
    }

    const char* frame_name = action != NULL ? webkit_navigation_action_get_frame_name(action) : NULL;
    int32_t is_top_target = (frame_name == NULL || frame_name[0] == '\0' ||
                             strcmp(frame_name, "_top") == 0 || strcmp(frame_name, "_self") == 0) ? 1 : 0;
    SoupMessageHeaders* hdrs = req != NULL ? webkit_uri_request_get_http_headers(req) : NULL;
    const char* fetch_dest = hdrs != NULL ? soup_message_headers_get_one(hdrs, "Sec-Fetch-Dest") : NULL;
    int32_t is_subframe_dest = (fetch_dest != NULL &&
                                (g_ascii_strcasecmp(fetch_dest, "iframe") == 0 ||
                                 g_ascii_strcasecmp(fetch_dest, "frame") == 0 ||
                                 g_ascii_strcasecmp(fetch_dest, "embed") == 0 ||
                                 g_ascii_strcasecmp(fetch_dest, "object") == 0)) ? 1 : 0;
    const char* current_uri = webview != NULL ? webkit_web_view_get_uri(webview) : NULL;
    int32_t user_or_initial = ((action != NULL && webkit_navigation_action_is_user_gesture(action)) ||
                               current_uri == NULL || current_uri[0] == '\0') ? 1 : 0;
    int32_t is_main = (is_top_target && !is_subframe_dest && user_or_initial) ? 1 : 0;
    if (uri == NULL || uri[0] == '\0' || peer->nav_cb(peer->user_data, uri, is_main) == 0) {
        webkit_policy_decision_ignore(decision);
        return TRUE;
    }
    return FALSE;
}

static gboolean on_configure_event(GtkWidget* widget, GdkEventConfigure* ev, gpointer user_data) {
    (void)widget;
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer != NULL && !peer->closed && peer->event_cb != NULL && ev != NULL) {
        peer->event_cb(peer->user_data, 1, ev->x, ev->y, ev->width, ev->height);
    }
    return FALSE;
}

static gboolean on_focus_in_event(GtkWidget* widget, GdkEventFocus* ev, gpointer user_data) {
    (void)widget; (void)ev;
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer != NULL && !peer->closed && peer->event_cb != NULL) {
        peer->event_cb(peer->user_data, 2, 1, 0, 0, 0);
    }
    return FALSE;
}

static gboolean on_focus_out_event(GtkWidget* widget, GdkEventFocus* ev, gpointer user_data) {
    (void)widget; (void)ev;
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer != NULL && !peer->closed && peer->event_cb != NULL) {
        peer->event_cb(peer->user_data, 2, 0, 0, 0, 0);
    }
    return FALSE;
}

static gboolean on_window_state_event(GtkWidget* widget, GdkEventWindowState* ev, gpointer user_data) {
    (void)widget;
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer != NULL && !peer->closed && peer->event_cb != NULL && ev != NULL) {
        int32_t state = 0;
        if ((ev->new_window_state & GDK_WINDOW_STATE_FULLSCREEN) != 0) { state = 3; }
        else if ((ev->new_window_state & GDK_WINDOW_STATE_ICONIFIED) != 0) { state = 1; }
        else if ((ev->new_window_state & GDK_WINDOW_STATE_MAXIMIZED) != 0) { state = 2; }
        peer->event_cb(peer->user_data, 3, state, 0, 0, 0);
    }
    return FALSE;
}

static gboolean on_delete_event(GtkWidget* widget, GdkEvent* event, gpointer user_data) {
    (void)widget;
    (void)event;
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer != NULL && peer->closing_cb != NULL && peer->closing_cb(peer->user_data) != 0) {
        return TRUE; /* cancel close */
    }
    return FALSE;
}

static void on_destroy_event(GtkWidget* widget, gpointer user_data) {
    (void)widget;
    CailsWindowPeer* peer = (CailsWindowPeer*)user_data;
    if (peer != NULL && !peer->closed) {
        peer->closed = 1;
        if (peer->closed_cb != NULL) {
            peer->closed_cb(peer->user_data);
        }
        free(peer);
    }
}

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
    void* user_data) {
    CailsWindowPeer* peer = (CailsWindowPeer*)calloc(1, sizeof(CailsWindowPeer));
    if (peer == NULL) {
        return NULL;
    }
    peer->msg_cb = msg_cb;
    peer->nav_cb = nav_cb;
    peer->closing_cb = closing_cb;
    peer->closed_cb = closed_cb;
    peer->user_data = user_data;

    peer->window = gtk_window_new(GTK_WINDOW_TOPLEVEL);
    gtk_window_set_title(GTK_WINDOW(peer->window), title != NULL ? title : "Cails");
    gtk_window_set_default_size(GTK_WINDOW(peer->window), width, height);
    gtk_window_set_resizable(GTK_WINDOW(peer->window), resizable != 0);
    gtk_window_set_decorated(GTK_WINDOW(peer->window), frameless == 0);
    gtk_window_set_keep_above(GTK_WINDOW(peer->window), always_on_top != 0);

    GdkGeometry geom;
    memset(&geom, 0, sizeof(geom));
    GdkWindowHints hints = 0;
    if (min_w > 0 || min_h > 0) {
        geom.min_width = min_w > 0 ? min_w : 1;
        geom.min_height = min_h > 0 ? min_h : 1;
        hints |= GDK_HINT_MIN_SIZE;
    }
    if (max_w > 0 || max_h > 0) {
        geom.max_width = max_w > 0 ? max_w : G_MAXINT;
        geom.max_height = max_h > 0 ? max_h : G_MAXINT;
        hints |= GDK_HINT_MAX_SIZE;
    }
    if (hints != 0) {
        gtk_window_set_geometry_hints(GTK_WINDOW(peer->window), NULL, &geom, hints);
    }

    generate_bridge_token(peer->bridge_token);
    peer->ucm = webkit_user_content_manager_new();
    g_signal_connect(peer->ucm, "script-message-received::cails", G_CALLBACK(on_script_message), peer);
    webkit_user_content_manager_register_script_message_handler(peer->ucm, "cails");

    /* Install a top-frame-only, trusted-origin transport wrapper sealing the per-WebView token inside a closure. */
    char transport_script[1280];
    int n = snprintf(
        transport_script,
        sizeof(transport_script),
        "(function(){"
        "var mh=window.webkit&&window.webkit.messageHandlers&&window.webkit.messageHandlers.cails;"
        "if(!mh||typeof mh.postMessage!=='function'||window!==window.top)return;"
        "var p=window.location&&window.location.protocol,h=window.location&&window.location.hostname;"
        "var ok=p==='cails:'||(p==='http:'&&(h==='127.0.0.1'||h==='localhost'||h==='[::1]'||h==='::1'));"
        "if(!ok)return;"
        "var orig=mh.postMessage.bind(mh);"
        "var tok='%s:';"
        "var ls=new Set();"
        "window.__cails_receive=function(m){ls.forEach(function(fn){fn(m);});};"
        "Object.defineProperty(window,'__cails_transport',{"
        "value:Object.freeze({"
        "name:'webkit',"
        "postMessage:function(m){orig(tok+String(m));},"
        "onMessage:function(fn){ls.add(fn);return function(){ls.delete(fn);};}"
        "}),configurable:false,writable:false});"
        "})();",
        peer->bridge_token);
    if (n > 0 && (size_t)n < sizeof(transport_script)) {
        WebKitUserScript* token_script = webkit_user_script_new(
            transport_script,
            WEBKIT_USER_CONTENT_INJECT_TOP_FRAME,
            WEBKIT_USER_SCRIPT_INJECT_AT_DOCUMENT_START,
            NULL,
            NULL);
        webkit_user_content_manager_add_script(peer->ucm, token_script);
        webkit_user_script_unref(token_script);
    }

    peer->webview = WEBKIT_WEB_VIEW(g_object_new(
        WEBKIT_TYPE_WEB_VIEW,
        "web-context", WEBKIT_WEB_CONTEXT(wk_ctx),
        "user-content-manager", peer->ucm,
        NULL));

    WebKitSettings* settings = webkit_web_view_get_settings(peer->webview);
    webkit_settings_set_enable_developer_extras(settings, enable_devtools != 0);
    webkit_settings_set_javascript_can_access_clipboard(settings, TRUE);

    g_signal_connect(peer->webview, "decide-policy", G_CALLBACK(on_decide_policy), peer);
    g_signal_connect(peer->window, "configure-event", G_CALLBACK(on_configure_event), peer);
    g_signal_connect(peer->window, "focus-in-event", G_CALLBACK(on_focus_in_event), peer);
    g_signal_connect(peer->window, "focus-out-event", G_CALLBACK(on_focus_out_event), peer);
    g_signal_connect(peer->window, "window-state-event", G_CALLBACK(on_window_state_event), peer);
    g_signal_connect(peer->window, "delete-event", G_CALLBACK(on_delete_event), peer);
    g_signal_connect(peer->window, "destroy", G_CALLBACK(on_destroy_event), peer);

    peer->vbox = gtk_box_new(GTK_ORIENTATION_VERTICAL, 0);
    peer->accel_group = gtk_accel_group_new();
    gtk_window_add_accel_group(GTK_WINDOW(peer->window), peer->accel_group);
    gtk_container_add(GTK_CONTAINER(peer->window), peer->vbox);
    gtk_box_pack_start(GTK_BOX(peer->vbox), GTK_WIDGET(peer->webview), TRUE, TRUE, 0);
    g_object_unref(peer->ucm);
    return peer;
}

void* cails_gtk_window_get_widget(void* peer_handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)peer_handle;
    return (peer != NULL && !peer->closed) ? peer->window : NULL;
}

void* cails_gtk_window_get_vbox(void* peer_handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)peer_handle;
    return (peer != NULL && !peer->closed) ? peer->vbox : NULL;
}

void* cails_gtk_window_get_accel_group(void* peer_handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)peer_handle;
    return (peer != NULL && !peer->closed) ? peer->accel_group : NULL;
}

void* cails_gtk_window_get_webview(void* peer_handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)peer_handle;
    return (peer != NULL && !peer->closed) ? (void*)peer->webview : NULL;
}

void cails_gtk_window_set_event_callback(void* handle, cails_win_event_cb event_cb) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        peer->event_cb = event_cb;
    }
}

void cails_gtk_window_show(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_widget_show_all(peer->window);
    }
}

void cails_gtk_window_hide(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_widget_hide(peer->window);
    }
}

void cails_gtk_window_focus(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_window_present(GTK_WINDOW(peer->window));
    }
}

void cails_gtk_window_center(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_window_set_position(GTK_WINDOW(peer->window), GTK_WIN_POS_CENTER);
    }
}

void cails_gtk_window_set_title(void* handle, const char* title) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_window_set_title(GTK_WINDOW(peer->window), title != NULL ? title : "");
    }
}

void cails_gtk_window_set_bounds(void* handle, int32_t x, int32_t y, int32_t w, int32_t h) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_window_move(GTK_WINDOW(peer->window), x, y);
        gtk_window_resize(GTK_WINDOW(peer->window), w, h);
    }
}

void cails_gtk_window_get_bounds(void* handle, int32_t* x, int32_t* y, int32_t* w, int32_t* h) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gint gx = 0, gy = 0, gw = 0, gh = 0;
        gtk_window_get_position(GTK_WINDOW(peer->window), &gx, &gy);
        gtk_window_get_size(GTK_WINDOW(peer->window), &gw, &gh);
        if (x) *x = gx;
        if (y) *y = gy;
        if (w) *w = gw;
        if (h) *h = gh;
    }
}

void cails_gtk_window_set_state(void* handle, int32_t state) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer == NULL || peer->closed) {
        return;
    }
    GtkWindow* win = GTK_WINDOW(peer->window);
    switch (state) {
        case 0: /* Normal */
            gtk_window_unfullscreen(win);
            gtk_window_unmaximize(win);
            gtk_window_deiconify(win);
            break;
        case 1: /* Minimized */
            gtk_window_iconify(win);
            break;
        case 2: /* Maximized */
            gtk_window_maximize(win);
            break;
        case 3: /* Fullscreen */
            gtk_window_fullscreen(win);
            break;
    }
}

void cails_gtk_window_set_keep_above(void* handle, int32_t keep_above) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_window_set_keep_above(GTK_WINDOW(peer->window), keep_above != 0);
    }
}

void cails_gtk_window_begin_move_drag(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gint rx = 0, ry = 0;
        GdkDisplay* dpy = gtk_widget_get_display(peer->window);
        GdkSeat* seat = dpy != NULL ? gdk_display_get_default_seat(dpy) : NULL;
        GdkDevice* pointer = seat != NULL ? gdk_seat_get_pointer(seat) : NULL;
        if (pointer != NULL) {
            gdk_device_get_position(pointer, NULL, &rx, &ry);
        }
        guint32 ts = gtk_get_current_event_time();
        gtk_window_begin_move_drag(GTK_WINDOW(peer->window), 1, rx, ry, ts);
    }
}

void cails_gtk_window_close(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        gtk_widget_destroy(peer->window);
    }
}

void cails_wk_webview_add_start_script(void* handle, const char* script) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer == NULL || peer->closed || script == NULL) {
        return;
    }
    WebKitUserScript* us = webkit_user_script_new(
        script,
        WEBKIT_USER_CONTENT_INJECT_TOP_FRAME,
        WEBKIT_USER_SCRIPT_INJECT_AT_DOCUMENT_START,
        NULL,
        NULL);
    webkit_user_content_manager_add_script(peer->ucm, us);
    webkit_user_script_unref(us);
}

void cails_wk_webview_navigate(void* handle, const char* uri) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed && uri != NULL) {
        webkit_web_view_load_uri(peer->webview, uri);
    }
}

void cails_wk_webview_reload(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        webkit_web_view_reload(peer->webview);
    }
}

void cails_wk_webview_eval_js(void* handle, const char* script) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed && script != NULL) {
        webkit_web_view_evaluate_javascript(peer->webview, script, -1, NULL, NULL, NULL, NULL, NULL);
    }
}

void cails_wk_webview_open_devtools(void* handle) {
    CailsWindowPeer* peer = (CailsWindowPeer*)handle;
    if (peer != NULL && !peer->closed) {
        WebKitWebInspector* inspector = webkit_web_view_get_inspector(peer->webview);
        if (inspector != NULL) {
            webkit_web_inspector_show(inspector);
        }
    }
}
