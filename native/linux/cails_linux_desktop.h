#ifndef CAILS_LINUX_DESKTOP_H
#define CAILS_LINUX_DESKTOP_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

typedef void (*cails_menu_cb)(void* user_data);
typedef void (*cails_theme_cb)(int32_t is_dark, void* user_data);
typedef void (*cails_file_drop_cb)(const char* uri_list, double x, double y, void* user_data);
typedef void (*cails_tray_click_cb)(void* user_data);

typedef struct CailsMonitorRect {
    int32_t x;
    int32_t y;
    int32_t w;
    int32_t h;
    int32_t work_x;
    int32_t work_y;
    int32_t work_w;
    int32_t work_h;
    double scale;
    int32_t is_primary;
} CailsMonitorRect;

/* Internal window accessors exposed by cails_linux_webview.c */
void* cails_gtk_window_get_widget(void* peer_handle);
void* cails_gtk_window_get_vbox(void* peer_handle);
void* cails_gtk_window_get_accel_group(void* peer_handle);

/* Menus (GtkMenuBar / GtkMenu / GtkAccelGroup) */
void* cails_gtk_menu_new_bar(void);
void* cails_gtk_menu_new_popup(void);
void* cails_gtk_menu_append_item(
    void* menu_shell,
    void* accel_group,
    const char* label,
    int32_t kind,
    const char* gtk_accel,
    int32_t enabled,
    int32_t checked,
    cails_menu_cb on_click,
    void* user_data);
void* cails_gtk_menu_append_submenu(void* menu_shell, const char* label, void* child_menu);
void cails_gtk_menu_item_set_enabled(void* item_handle, int32_t enabled);
void cails_gtk_menu_item_set_checked(void* item_handle, int32_t checked);
int32_t cails_gtk_menu_item_activate(void* item_handle);
void cails_gtk_window_attach_menubar(void* window_peer, void* menubar);
void cails_gtk_menu_popup(void* popup_menu);

/* Dialogs (GtkFileChooserNative / GtkMessageDialog) */
void* cails_gtk_file_chooser_create(
    void* owner_window_peer,
    const char* title,
    int32_t action,
    int32_t select_multiple,
    const char* default_dir,
    const char* default_name,
    const char* filter_names_nl,
    const char* filter_patterns_nl);
int32_t cails_gtk_file_chooser_get_filter_count(void* chooser_handle);
int32_t cails_gtk_file_chooser_run(void* chooser_handle, char* out_buf, int32_t out_buf_len);
int32_t cails_gtk_file_chooser_run_alloc(void* chooser_handle, char** out_ptr);
void cails_linux_free(void* ptr);
void cails_gtk_file_chooser_destroy(void* chooser_handle);

void* cails_gtk_message_dialog_create(
    void* owner_window_peer,
    const char* title,
    const char* message,
    int32_t kind,
    int32_t buttons);
int32_t cails_gtk_message_dialog_run(void* dialog_handle);
int32_t cails_gtk_message_dialog_dismiss_for_test(void* dialog_handle, int32_t response_id);

/* Clipboard (GtkClipboard) */
void cails_gtk_clipboard_set_text(const char* utf8_text);
int32_t cails_gtk_clipboard_get_text(char* out_buf, int32_t out_buf_len);
void cails_gtk_clipboard_clear(void);

/* Multi-Monitor & Theme Watcher */
int32_t cails_gtk_get_monitors(CailsMonitorRect* out_monitors, int32_t max_count);
void cails_gtk_watch_theme(cails_theme_cb cb, void* user_data);
void cails_gtk_set_prefer_dark_theme_for_test(int32_t prefer_dark);

/* File Drag-and-Drop */
void cails_gtk_enable_file_drop(void* window_peer, cails_file_drop_cb cb, void* user_data);
void cails_gtk_simulate_uri_drop(void* window_peer, const char* uri_list, double x, double y);

/* System Tray (StatusNotifierItem via GIO D-Bus) */
void* cails_linux_sni_create(
    const char* id,
    const char* title,
    const char* tooltip,
    cails_tray_click_cb click_cb,
    void* user_data,
    int32_t* out_registered);
void cails_linux_sni_set_tooltip(void* sni_handle, const char* tooltip);
void cails_linux_sni_set_icon(void* sni_handle, const uint8_t* png_bytes, int32_t png_len);
void cails_linux_sni_set_menu(void* sni_handle, void* popup_menu);
int32_t cails_linux_sni_is_registered(void* sni_handle);
void cails_linux_sni_destroy(void* sni_handle);

#ifdef __cplusplus
}
#endif

#endif /* CAILS_LINUX_DESKTOP_H */
