#include "cails_linux_desktop.h"
#include "cails_linux_webview.h"

#include <gdk-pixbuf/gdk-pixbuf.h>
#include <gio/gio.h>
#include <gtk/gtk.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* ---------------- Menus ---------------- */

typedef struct {
    cails_menu_cb cb;
    void* user_data;
} CailsMenuCbBox;

static void on_menu_item_activate(GtkMenuItem* item, gpointer data) {
    (void)item;
    CailsMenuCbBox* box = (CailsMenuCbBox*)data;
    if (box != NULL && box->cb != NULL) {
        box->cb(box->user_data);
    }
}

static void on_cb_box_destroy(gpointer data, GClosure* closure) {
    (void)closure;
    free(data);
}

void* cails_gtk_menu_new_bar(void) {
    return gtk_menu_bar_new();
}

void* cails_gtk_menu_new_popup(void) {
    return gtk_menu_new();
}

void* cails_gtk_menu_append_item(
    void* menu_shell,
    void* accel_group,
    const char* label,
    int32_t kind,
    const char* gtk_accel,
    int32_t enabled,
    int32_t checked,
    cails_menu_cb on_click,
    void* user_data) {
    if (menu_shell == NULL) {
        return NULL;
    }

    GtkWidget* item = NULL;
    if (kind == 4) {
        item = gtk_separator_menu_item_new();
    } else if (kind == 2 || kind == 3) {
        item = gtk_check_menu_item_new_with_label(label != NULL ? label : "");
        gtk_check_menu_item_set_active(GTK_CHECK_MENU_ITEM(item), checked != 0);
        if (kind == 3) {
            gtk_check_menu_item_set_draw_as_radio(GTK_CHECK_MENU_ITEM(item), TRUE);
        }
    } else {
        item = gtk_menu_item_new_with_label(label != NULL ? label : "");
    }

    gtk_widget_set_sensitive(item, enabled != 0);

    if (gtk_accel != NULL && gtk_accel[0] != '\0' && accel_group != NULL) {
        guint key = 0;
        GdkModifierType mods = 0;
        gtk_accelerator_parse(gtk_accel, &key, &mods);
        if (key != 0) {
            gtk_widget_add_accelerator(item, "activate", GTK_ACCEL_GROUP(accel_group), key, mods, GTK_ACCEL_VISIBLE);
        }
    }

    if (on_click != NULL && kind != 4) {
        CailsMenuCbBox* box = (CailsMenuCbBox*)malloc(sizeof(CailsMenuCbBox));
        if (box != NULL) {
            box->cb = on_click;
            box->user_data = user_data;
            g_signal_connect_data(item, "activate", G_CALLBACK(on_menu_item_activate), box, on_cb_box_destroy, 0);
        }
    }

    gtk_menu_shell_append(GTK_MENU_SHELL(menu_shell), item);
    gtk_widget_show(item);
    return item;
}

void* cails_gtk_menu_append_submenu(void* menu_shell, const char* label, void* child_menu) {
    if (menu_shell == NULL || child_menu == NULL) {
        return NULL;
    }
    GtkWidget* item = gtk_menu_item_new_with_label(label != NULL ? label : "");
    gtk_menu_item_set_submenu(GTK_MENU_ITEM(item), GTK_WIDGET(child_menu));
    gtk_menu_shell_append(GTK_MENU_SHELL(menu_shell), item);
    gtk_widget_show_all(item);
    return item;
}

void cails_gtk_menu_item_set_enabled(void* item_handle, int32_t enabled) {
    if (item_handle != NULL) {
        gtk_widget_set_sensitive(GTK_WIDGET(item_handle), enabled != 0);
    }
}

void cails_gtk_menu_item_set_checked(void* item_handle, int32_t checked) {
    if (item_handle != NULL && GTK_IS_CHECK_MENU_ITEM(item_handle)) {
        gtk_check_menu_item_set_active(GTK_CHECK_MENU_ITEM(item_handle), checked != 0);
    }
}

int32_t cails_gtk_menu_item_activate(void* item_handle) {
    if (item_handle == NULL || !GTK_IS_MENU_ITEM(item_handle)) {
        return 0;
    }
    if (!gtk_widget_get_sensitive(GTK_WIDGET(item_handle))) {
        return 0;
    }
    gtk_menu_item_activate(GTK_MENU_ITEM(item_handle));
    return 1;
}

void cails_gtk_window_attach_menubar(void* window_peer, void* menubar) {
    if (window_peer == NULL || menubar == NULL) {
        return;
    }
    GtkWidget* vbox = GTK_WIDGET(cails_gtk_window_get_vbox(window_peer));
    if (vbox == NULL) {
        return;
    }
    GList* children = gtk_container_get_children(GTK_CONTAINER(vbox));
    for (GList* it = children; it != NULL; it = it->next) {
        if (GTK_IS_MENU_BAR(it->data)) {
            gtk_widget_destroy(GTK_WIDGET(it->data));
        }
    }
    g_list_free(children);

    gtk_box_pack_start(GTK_BOX(vbox), GTK_WIDGET(menubar), FALSE, FALSE, 0);
    gtk_box_reorder_child(GTK_BOX(vbox), GTK_WIDGET(menubar), 0);
    gtk_widget_show_all(GTK_WIDGET(menubar));
}

void cails_gtk_menu_popup(void* popup_menu) {
    if (popup_menu != NULL && GTK_IS_MENU(popup_menu)) {
        GdkEvent* ev = gtk_get_current_event();
        if (ev != NULL) {
            gtk_menu_popup_at_pointer(GTK_MENU(popup_menu), ev);
            gdk_event_free(ev);
        } else {
            gtk_widget_show_all(GTK_WIDGET(popup_menu));
        }
    }
}

/* ---------------- Dialogs ---------------- */

void* cails_gtk_file_chooser_create(
    void* owner_window_peer,
    const char* title,
    int32_t action,
    int32_t select_multiple,
    const char* default_dir,
    const char* default_name,
    const char* filter_names_nl,
    const char* filter_patterns_nl) {
    GtkWindow* parent = owner_window_peer != NULL ? GTK_WINDOW(cails_gtk_window_get_widget(owner_window_peer)) : NULL;
    GtkFileChooserAction gtk_action = GTK_FILE_CHOOSER_ACTION_OPEN;
    if (action == 1) { gtk_action = GTK_FILE_CHOOSER_ACTION_SELECT_FOLDER; }
    else if (action == 2) { gtk_action = GTK_FILE_CHOOSER_ACTION_SAVE; }

    GtkFileChooserNative* native = gtk_file_chooser_native_new(
        title != NULL ? title : "Select File",
        parent,
        gtk_action,
        NULL,
        NULL);
    if (native == NULL) {
        return NULL;
    }

    GtkFileChooser* chooser = GTK_FILE_CHOOSER(native);
    gtk_file_chooser_set_select_multiple(chooser, select_multiple != 0);
    if (default_dir != NULL && default_dir[0] != '\0') {
        gtk_file_chooser_set_current_folder(chooser, default_dir);
    }
    if (action == 2 && default_name != NULL && default_name[0] != '\0') {
        gtk_file_chooser_set_current_name(chooser, default_name);
    }

    if (filter_names_nl != NULL && filter_patterns_nl != NULL && filter_names_nl[0] != '\0') {
        gchar** names = g_strsplit(filter_names_nl, "\n", -1);
        gchar** pats = g_strsplit(filter_patterns_nl, "\n", -1);
        for (int i = 0; names[i] != NULL && pats[i] != NULL; i++) {
            if (names[i][0] == '\0') { continue; }
            GtkFileFilter* filter = gtk_file_filter_new();
            gtk_file_filter_set_name(filter, names[i]);
            gchar** globs = g_strsplit(pats[i], ";", -1);
            for (int j = 0; globs[j] != NULL; j++) {
                if (globs[j][0] != '\0') {
                    gtk_file_filter_add_pattern(filter, globs[j]);
                }
            }
            g_strfreev(globs);
            gtk_file_chooser_add_filter(chooser, filter);
        }
        g_strfreev(names);
        g_strfreev(pats);
    }

    return native;
}

int32_t cails_gtk_file_chooser_get_filter_count(void* chooser_handle) {
    if (chooser_handle == NULL) { return 0; }
    GSList* filters = gtk_file_chooser_list_filters(GTK_FILE_CHOOSER(chooser_handle));
    int32_t count = (int32_t)g_slist_length(filters);
    g_slist_free(filters);
    return count;
}

int32_t cails_gtk_file_chooser_run(void* chooser_handle, char* out_buf, int32_t out_buf_len) {
    if (chooser_handle == NULL) { return 0; }
    gint res = gtk_native_dialog_run(GTK_NATIVE_DIALOG(chooser_handle));
    if (res != GTK_RESPONSE_ACCEPT) {
        return 0;
    }

    GSList* files = gtk_file_chooser_get_filenames(GTK_FILE_CHOOSER(chooser_handle));
    GString* joined = g_string_new(NULL);
    for (GSList* it = files; it != NULL; it = it->next) {
        if (joined->len > 0) { g_string_append_c(joined, '\n'); }
        g_string_append(joined, (const char*)it->data);
        g_free(it->data);
    }
    g_slist_free(files);

    int32_t len = (int32_t)joined->len;
    if (out_buf != NULL && out_buf_len > 0) {
        int32_t to_copy = len < (out_buf_len - 1) ? len : (out_buf_len - 1);
        if (to_copy > 0) { memcpy(out_buf, joined->str, (size_t)to_copy); }
        out_buf[to_copy] = '\0';
    }
    g_string_free(joined, TRUE);
    return len;
}

int32_t cails_gtk_file_chooser_run_alloc(void* chooser_handle, char** out_ptr) {
    if (out_ptr != NULL) { *out_ptr = NULL; }
    if (chooser_handle == NULL || out_ptr == NULL) { return 0; }
    gint res = gtk_native_dialog_run(GTK_NATIVE_DIALOG(chooser_handle));
    if (res != GTK_RESPONSE_ACCEPT) { return 0; }

    GSList* files = gtk_file_chooser_get_filenames(GTK_FILE_CHOOSER(chooser_handle));
    GString* joined = g_string_new(NULL);
    for (GSList* it = files; it != NULL; it = it->next) {
        const char* path = (const char*)it->data;
        if (path != NULL && path[0] != '\0') {
            if (joined->len > 0) { g_string_append_c(joined, '\0'); }
            g_string_append(joined, path);
        }
        g_free(it->data);
    }
    g_slist_free(files);

    int32_t len = (int32_t)joined->len;
    if (len == 0) {
        g_string_free(joined, TRUE);
        return 0;
    }
    *out_ptr = g_string_free(joined, FALSE);
    return len;
}

void cails_linux_free(void* ptr) {
    g_free(ptr);
}

void cails_gtk_file_chooser_destroy(void* chooser_handle) {
    if (chooser_handle != NULL) {
        g_object_unref(G_OBJECT(chooser_handle));
    }
}

void* cails_gtk_message_dialog_create(
    void* owner_window_peer,
    const char* title,
    const char* message,
    int32_t kind,
    int32_t buttons) {
    GtkWindow* parent = owner_window_peer != NULL ? GTK_WINDOW(cails_gtk_window_get_widget(owner_window_peer)) : NULL;
    GtkMessageType mtype = GTK_MESSAGE_INFO;
    if (kind == 1) { mtype = GTK_MESSAGE_WARNING; }
    else if (kind == 2) { mtype = GTK_MESSAGE_ERROR; }
    else if (kind == 3) { mtype = GTK_MESSAGE_QUESTION; }

    GtkButtonsType btype = GTK_BUTTONS_OK;
    if (buttons == 1) { btype = GTK_BUTTONS_OK_CANCEL; }
    else if (buttons == 2) { btype = GTK_BUTTONS_YES_NO; }

    GtkWidget* dlg = gtk_message_dialog_new(parent, GTK_DIALOG_MODAL, mtype, btype, "%s", message != NULL ? message : "");
    if (title != NULL && title[0] != '\0') {
        gtk_window_set_title(GTK_WINDOW(dlg), title);
    }
    return dlg;
}

int32_t cails_gtk_message_dialog_run(void* dialog_handle) {
    if (dialog_handle == NULL) { return 0; }
    gint res = gtk_dialog_run(GTK_DIALOG(dialog_handle));
    gtk_widget_destroy(GTK_WIDGET(dialog_handle));
    return (res == GTK_RESPONSE_OK || res == GTK_RESPONSE_YES) ? 1 : 0;
}

int32_t cails_gtk_message_dialog_dismiss_for_test(void* dialog_handle, int32_t response_id) {
    if (dialog_handle == NULL) { return 0; }
    gtk_dialog_response(GTK_DIALOG(dialog_handle), response_id);
    gtk_widget_destroy(GTK_WIDGET(dialog_handle));
    return (response_id == GTK_RESPONSE_OK || response_id == GTK_RESPONSE_YES) ? 1 : 0;
}

/* ---------------- Clipboard ---------------- */

void cails_gtk_clipboard_set_text(const char* utf8_text) {
    GtkClipboard* cb = gtk_clipboard_get(GDK_SELECTION_CLIPBOARD);
    if (cb != NULL && utf8_text != NULL) {
        gtk_clipboard_set_text(cb, utf8_text, -1);
        gtk_clipboard_store(cb);
    }
}

int32_t cails_gtk_clipboard_get_text(char* out_buf, int32_t out_buf_len) {
    GtkClipboard* cb = gtk_clipboard_get(GDK_SELECTION_CLIPBOARD);
    if (cb == NULL) { return -1; }
    gchar* text = gtk_clipboard_wait_for_text(cb);
    if (text == NULL) { return -1; }
    int32_t len = (int32_t)strlen(text);
    if (out_buf != NULL && out_buf_len > 0) {
        int32_t to_copy = len < (out_buf_len - 1) ? len : (out_buf_len - 1);
        if (to_copy > 0) { memcpy(out_buf, text, (size_t)to_copy); }
        out_buf[to_copy] = '\0';
    }
    g_free(text);
    return len;
}

void cails_gtk_clipboard_clear(void) {
    GtkClipboard* cb = gtk_clipboard_get(GDK_SELECTION_CLIPBOARD);
    if (cb != NULL) {
        gtk_clipboard_clear(cb);
    }
}

/* ---------------- Monitors & Theme Watcher ---------------- */

int32_t cails_gtk_get_monitors(CailsMonitorRect* out_monitors, int32_t max_count) {
    GdkDisplay* display = gdk_display_get_default();
    if (display == NULL || out_monitors == NULL || max_count <= 0) {
        return 0;
    }
    int n = gdk_display_get_n_monitors(display);
    int written = 0;
    for (int i = 0; i < n && written < max_count; i++) {
        GdkMonitor* mon = gdk_display_get_monitor(display, i);
        if (mon == NULL) { continue; }
        GdkRectangle geom, work;
        gdk_monitor_get_geometry(mon, &geom);
        gdk_monitor_get_workarea(mon, &work);
        out_monitors[written].x = geom.x;
        out_monitors[written].y = geom.y;
        out_monitors[written].w = geom.width;
        out_monitors[written].h = geom.height;
        out_monitors[written].work_x = work.x;
        out_monitors[written].work_y = work.y;
        out_monitors[written].work_w = work.width;
        out_monitors[written].work_h = work.height;
        out_monitors[written].scale = (double)gdk_monitor_get_scale_factor(mon);
        out_monitors[written].is_primary = gdk_monitor_is_primary(mon) ? 1 : (i == 0 ? 1 : 0);
        written++;
    }
    return written;
}

typedef struct {
    cails_theme_cb cb;
    void* user_data;
} CailsThemeWatchBox;

static void on_gtk_theme_notify(GObject* settings, GParamSpec* pspec, gpointer data) {
    (void)settings;
    (void)pspec;
    CailsThemeWatchBox* box = (CailsThemeWatchBox*)data;
    if (box != NULL && box->cb != NULL) {
        box->cb(cails_gtk_is_dark_theme(), box->user_data);
    }
}

static gulong s_theme_handler_dark = 0;
static gulong s_theme_handler_name = 0;
static CailsThemeWatchBox* s_theme_box = NULL;

void cails_gtk_watch_theme(cails_theme_cb cb, void* user_data) {
    GtkSettings* settings = gtk_settings_get_default();
    if (settings != NULL) {
        if (s_theme_handler_dark != 0) {
            g_signal_handler_disconnect(settings, s_theme_handler_dark);
            s_theme_handler_dark = 0;
        }
        if (s_theme_handler_name != 0) {
            g_signal_handler_disconnect(settings, s_theme_handler_name);
            s_theme_handler_name = 0;
        }
    }
    if (s_theme_box != NULL) {
        free(s_theme_box);
        s_theme_box = NULL;
    }
    if (settings == NULL || cb == NULL) { return; }

    s_theme_box = (CailsThemeWatchBox*)malloc(sizeof(CailsThemeWatchBox));
    if (s_theme_box == NULL) { return; }
    s_theme_box->cb = cb;
    s_theme_box->user_data = user_data;
    s_theme_handler_dark = g_signal_connect(settings, "notify::gtk-application-prefer-dark-theme", G_CALLBACK(on_gtk_theme_notify), s_theme_box);
    s_theme_handler_name = g_signal_connect(settings, "notify::gtk-theme-name", G_CALLBACK(on_gtk_theme_notify), s_theme_box);
}

void cails_gtk_set_prefer_dark_theme_for_test(int32_t prefer_dark) {
    GtkSettings* settings = gtk_settings_get_default();
    if (settings != NULL) {
        g_object_set(settings, "gtk-application-prefer-dark-theme", prefer_dark != 0, NULL);
    }
}

/* ---------------- File Drag-and-Drop ---------------- */

typedef struct {
    cails_file_drop_cb cb;
    void* user_data;
} CailsFileDropBox;

static void on_drag_data_received(
    GtkWidget* widget,
    GdkDragContext* context,
    gint x,
    gint y,
    GtkSelectionData* sel_data,
    guint info,
    guint time,
    gpointer user_data) {
    (void)widget;
    (void)info;
    CailsFileDropBox* box = (CailsFileDropBox*)user_data;
    gboolean success = FALSE;
    if (box != NULL && box->cb != NULL && sel_data != NULL) {
        gchar** uris = gtk_selection_data_get_uris(sel_data);
        if (uris != NULL) {
            GString* joined = g_string_new(NULL);
            for (gsize i = 0; uris[i] != NULL; i++) {
                if (i > 0) { g_string_append(joined, "\r\n"); }
                g_string_append(joined, uris[i]);
            }
            if (joined->len > 0) {
                box->cb(joined->str, (double)x, (double)y, box->user_data);
                success = TRUE;
            }
            g_string_free(joined, TRUE);
            g_strfreev(uris);
        } else {
            guchar* text = gtk_selection_data_get_text(sel_data);
            if (text != NULL) {
                box->cb((const char*)text, (double)x, (double)y, box->user_data);
                g_free(text);
                success = TRUE;
            }
        }
    }
    gtk_drag_finish(context, success, FALSE, time);
}

void cails_gtk_enable_file_drop(void* window_peer, cails_file_drop_cb cb, void* user_data) {
    if (window_peer == NULL || cb == NULL) { return; }
    GtkWidget* win = GTK_WIDGET(cails_gtk_window_get_widget(window_peer));
    if (win == NULL) { return; }

    static GtkTargetEntry targets[] = { { (gchar*)"text/uri-list", 0, 0 } };
    gtk_drag_dest_set(win, GTK_DEST_DEFAULT_ALL, targets, 1, GDK_ACTION_COPY);

    CailsFileDropBox* box = (CailsFileDropBox*)malloc(sizeof(CailsFileDropBox));
    if (box == NULL) { return; }
    box->cb = cb;
    box->user_data = user_data;
    g_object_set_data_full(G_OBJECT(win), "cails-drop-box", box, free);
    g_signal_connect(win, "drag-data-received", G_CALLBACK(on_drag_data_received), box);
}

void cails_gtk_simulate_uri_drop(void* window_peer, const char* uri_list, double x, double y) {
    if (window_peer == NULL || uri_list == NULL) { return; }
    GtkWidget* win = GTK_WIDGET(cails_gtk_window_get_widget(window_peer));
    if (win == NULL) { return; }
    CailsFileDropBox* box = (CailsFileDropBox*)g_object_get_data(G_OBJECT(win), "cails-drop-box");
    if (box != NULL && box->cb != NULL) {
        box->cb(uri_list, x, y, box->user_data);
    }
}

/* ---------------- StatusNotifierItem (GIO D-Bus) ---------------- */

static const gchar* CAILS_SNI_XML =
    "<node>"
    "  <interface name='org.kde.StatusNotifierItem'>"
    "    <method name='Activate'><arg type='i' name='x' direction='in'/><arg type='i' name='y' direction='in'/></method>"
    "    <method name='SecondaryActivate'><arg type='i' name='x' direction='in'/><arg type='i' name='y' direction='in'/></method>"
    "    <method name='ContextMenu'><arg type='i' name='x' direction='in'/><arg type='i' name='y' direction='in'/></method>"
    "    <property name='Category' type='s' access='read'/>"
    "    <property name='Id' type='s' access='read'/>"
    "    <property name='Title' type='s' access='read'/>"
    "    <property name='Status' type='s' access='read'/>"
    "    <property name='IconName' type='s' access='read'/>"
    "    <property name='IconPixmap' type='a(iiay)' access='read'/>"
    "    <signal name='NewIcon'/>"
    "    <signal name='NewTitle'/>"
    "    <signal name='NewToolTip'/>"
    "  </interface>"
    "</node>";

static gint s_sni_seq = 0;

typedef struct {
    GDBusConnection* conn;
    GCancellable* cancellable;
    guint reg_id;
    guint watch_id;
    char* id;
    char* title;
    char* tooltip;
    char* object_path;
    uint8_t* icon_argb;
    int32_t icon_argb_len;
    int32_t icon_w;
    int32_t icon_h;
    GtkWidget* popup_menu;
    int32_t registered;
    cails_tray_click_cb click_cb;
    void* user_data;
} CailsSniPeer;

static void on_sni_method_call(
    GDBusConnection* conn, const gchar* sender, const gchar* object_path,
    const gchar* interface_name, const gchar* method_name, GVariant* parameters,
    GDBusMethodInvocation* invocation, gpointer user_data) {
    (void)conn; (void)sender; (void)object_path; (void)interface_name; (void)parameters;
    CailsSniPeer* peer = (CailsSniPeer*)user_data;
    if (peer != NULL) {
        if (g_strcmp0(method_name, "Activate") == 0 && peer->click_cb != NULL) {
            peer->click_cb(peer->user_data);
        } else if ((g_strcmp0(method_name, "ContextMenu") == 0 || g_strcmp0(method_name, "SecondaryActivate") == 0)
                   && peer->popup_menu != NULL && GTK_IS_MENU(peer->popup_menu)) {
            gtk_menu_popup_at_pointer(GTK_MENU(peer->popup_menu), NULL);
        }
    }
    g_dbus_method_invocation_return_value(invocation, NULL);
}

static GVariant* on_sni_get_property(
    GDBusConnection* conn, const gchar* sender, const gchar* object_path,
    const gchar* interface_name, const gchar* property_name, GError** error, gpointer user_data) {
    (void)conn; (void)sender; (void)object_path; (void)interface_name; (void)error;
    CailsSniPeer* peer = (CailsSniPeer*)user_data;
    if (g_strcmp0(property_name, "Category") == 0) { return g_variant_new_string("ApplicationStatus"); }
    if (g_strcmp0(property_name, "Status") == 0) { return g_variant_new_string("Active"); }
    if (g_strcmp0(property_name, "IconName") == 0) {
        return g_variant_new_string((peer && peer->icon_argb != NULL) ? "" : "application-x-executable");
    }
    if (g_strcmp0(property_name, "IconPixmap") == 0) {
        GVariantBuilder arr;
        g_variant_builder_init(&arr, G_VARIANT_TYPE("a(iiay)"));
        if (peer != NULL && peer->icon_argb != NULL && peer->icon_w > 0 && peer->icon_h > 0) {
            GBytes* bytes = g_bytes_new(peer->icon_argb, (gsize)peer->icon_argb_len);
            GVariant* px = g_variant_new_from_bytes(G_VARIANT_TYPE("ay"), bytes, TRUE);
            g_bytes_unref(bytes);
            g_variant_builder_add(&arr, "(ii@ay)", peer->icon_w, peer->icon_h, px);
        }
        return g_variant_builder_end(&arr);
    }
    if (g_strcmp0(property_name, "Id") == 0) { return g_variant_new_string(peer && peer->id ? peer->id : "cails"); }
    if (g_strcmp0(property_name, "Title") == 0) { return g_variant_new_string(peer && peer->tooltip ? peer->tooltip : "Cails"); }
    return NULL;
}

static const GDBusInterfaceVTable CAILS_SNI_VTABLE = {
    on_sni_method_call,
    on_sni_get_property,
    NULL,
    { 0 }
};

static void on_sni_register_async_done(GObject* source, GAsyncResult* res, gpointer user_data) {
    GError* err = NULL;
    GVariant* val = g_dbus_connection_call_finish(G_DBUS_CONNECTION(source), res, &err);
    if (val != NULL) {
        g_variant_unref(val);
        CailsSniPeer* peer = (CailsSniPeer*)user_data;
        if (peer != NULL) { peer->registered = 1; }
    } else if (err != NULL) {
        g_error_free(err);
    }
}

static void on_sni_watcher_appeared(GDBusConnection* conn, const gchar* name, const gchar* name_owner, gpointer user_data) {
    (void)name; (void)name_owner;
    CailsSniPeer* peer = (CailsSniPeer*)user_data;
    if (peer == NULL || peer->registered != 0 || peer->object_path == NULL) { return; }
    g_dbus_connection_call(
        conn,
        "org.kde.StatusNotifierWatcher",
        "/StatusNotifierWatcher",
        "org.kde.StatusNotifierWatcher",
        "RegisterStatusNotifierItem",
        g_variant_new("(s)", peer->object_path),
        NULL,
        G_DBUS_CALL_FLAGS_NONE,
        250,
        peer->cancellable,
        on_sni_register_async_done,
        peer);
}

static void on_sni_watcher_vanished(GDBusConnection* conn, const gchar* name, gpointer user_data) {
    (void)conn; (void)name;
    CailsSniPeer* peer = (CailsSniPeer*)user_data;
    if (peer != NULL) { peer->registered = 0; }
}

static int32_t sni_watcher_has_owner(GDBusConnection* conn) {
    GError* err = NULL;
    GVariant* res = g_dbus_connection_call_sync(
        conn,
        "org.freedesktop.DBus",
        "/org/freedesktop/DBus",
        "org.freedesktop.DBus",
        "NameHasOwner",
        g_variant_new("(s)", "org.kde.StatusNotifierWatcher"),
        G_VARIANT_TYPE("(b)"),
        G_DBUS_CALL_FLAGS_NONE,
        200,
        NULL,
        &err);
    gboolean owned = FALSE;
    if (res != NULL) {
        g_variant_get(res, "(b)", &owned);
        g_variant_unref(res);
    } else if (err != NULL) {
        g_error_free(err);
    }
    return owned ? 1 : 0;
}

void* cails_linux_sni_create(
    const char* id,
    const char* title,
    const char* tooltip,
    cails_tray_click_cb click_cb,
    void* user_data,
    int32_t* out_registered) {
    CailsSniPeer* peer = (CailsSniPeer*)calloc(1, sizeof(CailsSniPeer));
    if (peer == NULL) { return NULL; }
    peer->id = g_strdup(id != NULL ? id : "cails");
    peer->title = g_strdup(title != NULL ? title : "Cails");
    peer->tooltip = g_strdup(tooltip != NULL ? tooltip : "");
    gint seq = g_atomic_int_add(&s_sni_seq, 1) + 1;
    peer->object_path = g_strdup_printf("/StatusNotifierItem/%d", seq);
    peer->click_cb = click_cb;
    peer->user_data = user_data;
    peer->cancellable = g_cancellable_new();
    peer->registered = 0;

    GError* err = NULL;
    peer->conn = g_bus_get_sync(G_BUS_TYPE_SESSION, NULL, &err);
    if (err != NULL) {
        g_error_free(err);
        err = NULL;
    }

    if (peer->conn != NULL) {
        GDBusNodeInfo* intro = g_dbus_node_info_new_for_xml(CAILS_SNI_XML, NULL);
        if (intro != NULL) {
            peer->reg_id = g_dbus_connection_register_object(
                peer->conn, peer->object_path, intro->interfaces[0], &CAILS_SNI_VTABLE, peer, NULL, NULL);
            g_dbus_node_info_unref(intro);
        }

        if (sni_watcher_has_owner(peer->conn)) {
            GVariant* res = g_dbus_connection_call_sync(
                peer->conn,
                "org.kde.StatusNotifierWatcher",
                "/StatusNotifierWatcher",
                "org.kde.StatusNotifierWatcher",
                "RegisterStatusNotifierItem",
                g_variant_new("(s)", peer->object_path),
                NULL,
                G_DBUS_CALL_FLAGS_NONE,
                250,
                NULL,
                &err);
            if (res != NULL) {
                g_variant_unref(res);
                peer->registered = 1;
            } else if (err != NULL) {
                g_error_free(err);
                peer->registered = 0;
            }
        }

        peer->watch_id = g_bus_watch_name_on_connection(
            peer->conn,
            "org.kde.StatusNotifierWatcher",
            G_BUS_NAME_WATCHER_FLAGS_NONE,
            on_sni_watcher_appeared,
            on_sni_watcher_vanished,
            peer,
            NULL);
    }

    if (out_registered != NULL) {
        *out_registered = peer->registered;
    }
    return peer;
}

void cails_linux_sni_set_tooltip(void* sni_handle, const char* tooltip) {
    CailsSniPeer* peer = (CailsSniPeer*)sni_handle;
    if (peer == NULL) { return; }
    g_free(peer->tooltip);
    peer->tooltip = g_strdup(tooltip != NULL ? tooltip : "");
    if (peer->conn != NULL && peer->object_path != NULL) {
        g_dbus_connection_emit_signal(peer->conn, NULL, peer->object_path, "org.kde.StatusNotifierItem", "NewToolTip", NULL, NULL);
        g_dbus_connection_emit_signal(peer->conn, NULL, peer->object_path, "org.kde.StatusNotifierItem", "NewTitle", NULL, NULL);
    }
}

void cails_linux_sni_set_icon(void* sni_handle, const uint8_t* png_bytes, int32_t png_len) {
    CailsSniPeer* peer = (CailsSniPeer*)sni_handle;
    if (peer == NULL) { return; }
    g_free(peer->icon_argb);
    peer->icon_argb = NULL;
    peer->icon_argb_len = 0;
    peer->icon_w = 0;
    peer->icon_h = 0;

    if (png_bytes != NULL && png_len > 0) {
        GInputStream* stream = g_memory_input_stream_new_from_data(png_bytes, (gssize)png_len, NULL);
        GError* err = NULL;
        GdkPixbuf* pb = gdk_pixbuf_new_from_stream(stream, NULL, &err);
        g_object_unref(stream);
        if (err != NULL) { g_error_free(err); }
        if (pb != NULL) {
            int w = gdk_pixbuf_get_width(pb);
            int h = gdk_pixbuf_get_height(pb);
            int rowstride = gdk_pixbuf_get_rowstride(pb);
            int channels = gdk_pixbuf_get_n_channels(pb);
            gboolean has_alpha = gdk_pixbuf_get_has_alpha(pb);
            const guchar* pixels = gdk_pixbuf_read_pixels(pb);
            if (w > 0 && h > 0 && channels >= 3 && pixels != NULL) {
                gsize total = (gsize)w * (gsize)h * 4;
                uint8_t* argb = (uint8_t*)g_malloc(total);
                if (argb != NULL) {
                    for (int y = 0; y < h; y++) {
                        const guchar* row = pixels + (gsize)y * (gsize)rowstride;
                        for (int x = 0; x < w; x++) {
                            const guchar* p = row + (gsize)x * (gsize)channels;
                            uint8_t* dst = argb + (((gsize)y * (gsize)w + (gsize)x) * 4);
                            dst[0] = has_alpha ? p[3] : 255;
                            dst[1] = p[0];
                            dst[2] = p[1];
                            dst[3] = p[2];
                        }
                    }
                    peer->icon_argb = argb;
                    peer->icon_argb_len = (int32_t)total;
                    peer->icon_w = w;
                    peer->icon_h = h;
                }
            }
            g_object_unref(pb);
        }
    }

    if (peer->conn != NULL && peer->object_path != NULL) {
        g_dbus_connection_emit_signal(peer->conn, NULL, peer->object_path, "org.kde.StatusNotifierItem", "NewIcon", NULL, NULL);
    }
}

void cails_linux_sni_set_menu(void* sni_handle, void* popup_menu) {
    CailsSniPeer* peer = (CailsSniPeer*)sni_handle;
    if (peer == NULL) { return; }
    if (peer->popup_menu != NULL) {
        gtk_widget_destroy(peer->popup_menu);
        g_object_unref(peer->popup_menu);
        peer->popup_menu = NULL;
    }
    if (popup_menu != NULL && GTK_IS_MENU(popup_menu)) {
        peer->popup_menu = GTK_WIDGET(g_object_ref_sink(popup_menu));
    }
}

int32_t cails_linux_sni_is_registered(void* sni_handle) {
    CailsSniPeer* peer = (CailsSniPeer*)sni_handle;
    return peer != NULL ? peer->registered : 0;
}

void cails_linux_sni_destroy(void* sni_handle) {
    CailsSniPeer* peer = (CailsSniPeer*)sni_handle;
    if (peer == NULL) { return; }
    if (peer->watch_id != 0) {
        g_bus_unwatch_name(peer->watch_id);
        peer->watch_id = 0;
    }
    if (peer->cancellable != NULL) {
        g_cancellable_cancel(peer->cancellable);
        g_object_unref(peer->cancellable);
        peer->cancellable = NULL;
    }
    if (peer->conn != NULL) {
        if (peer->reg_id != 0) {
            g_dbus_connection_unregister_object(peer->conn, peer->reg_id);
        }
        g_object_unref(peer->conn);
    }
    if (peer->popup_menu != NULL) {
        gtk_widget_destroy(peer->popup_menu);
        g_object_unref(peer->popup_menu);
    }
    g_free(peer->icon_argb);
    g_free(peer->id);
    g_free(peer->title);
    g_free(peer->tooltip);
    g_free(peer->object_path);
    free(peer);
}
