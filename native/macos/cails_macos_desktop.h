#ifndef CAILS_MACOS_DESKTOP_H
#define CAILS_MACOS_DESKTOP_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

typedef void (*cails_macos_menu_cb)(void* user_data);
typedef void (*cails_macos_tray_cb)(void* user_data);
typedef void (*cails_macos_theme_cb)(int32_t is_dark, void* user_data);

typedef struct CailsMacMonitorRect {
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
} CailsMacMonitorRect;

void* cails_macos_menu_create(const char* title);
void* cails_macos_menu_add_item(
    void* menu,
    const char* title,
    const char* key_equiv,
    uint32_t modifiers,
    const char* selector_name,
    int32_t kind,
    int32_t enabled,
    int32_t checked,
    cails_macos_menu_cb on_click,
    void* user_data);
void cails_macos_menu_add_submenu(void* parent_menu, const char* title, void* child_menu);
void cails_macos_menu_set_app_menu(void* main_menu);
void cails_macos_menu_popup(void* menu, void* window_handle, int32_t x, int32_t y);
void cails_macos_menu_destroy(void* menu);
void cails_macos_menu_item_set_enabled(void* item, int32_t enabled);
void cails_macos_menu_item_set_checked(void* item, int32_t checked);

int32_t cails_macos_dialog_open(
    void* owner_window,
    const char* title,
    const char* default_dir,
    int32_t allow_multiple,
    int32_t select_directories,
    const char* extensions_csv,
    char* out_buf,
    int32_t out_buf_len);
int32_t cails_macos_dialog_save(
    void* owner_window,
    const char* title,
    const char* default_dir,
    const char* default_name,
    const char* extensions_csv,
    char* out_buf,
    int32_t out_buf_len);
int32_t cails_macos_dialog_message(
    void* owner_window,
    const char* title,
    const char* message,
    int32_t kind,
    int32_t buttons);

void* cails_macos_status_item_create(
    const char* tooltip,
    const uint8_t* png_bytes,
    int32_t png_len,
    int32_t is_template,
    cails_macos_tray_cb on_click,
    void* user_data);
void cails_macos_status_item_set_tooltip(void* handle, const char* tooltip);
void cails_macos_status_item_set_icon(void* handle, const uint8_t* png_bytes, int32_t png_len, int32_t is_template);
void cails_macos_status_item_set_menu(void* handle, void* menu);
void cails_macos_status_item_destroy(void* handle);

void cails_macos_clipboard_set_text(const char* utf8_text);
int32_t cails_macos_clipboard_get_text(char* out_buf, int32_t out_buf_len);
void cails_macos_clipboard_clear(void);

int32_t cails_macos_get_screens(CailsMacMonitorRect* out_screens, int32_t max_count);
void cails_macos_watch_theme(cails_macos_theme_cb cb, void* user_data);

#ifdef __cplusplus
}
#endif

#endif /* CAILS_MACOS_DESKTOP_H */
