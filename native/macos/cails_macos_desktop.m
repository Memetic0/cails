#include "cails_macos_desktop.h"
#include "cails_macos.h"

#ifdef __APPLE__
#import <AppKit/AppKit.h>
#import <Foundation/Foundation.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>
#include <string.h>

@interface CailsMenuTarget : NSObject
@property (nonatomic, assign) cails_macos_menu_cb callback;
@property (nonatomic, assign) void* userData;
- (void)handleInvoke:(id)sender;
@end

@implementation CailsMenuTarget
- (void)handleInvoke:(id)sender {
    (void)sender;
    if (self.callback != NULL) { self.callback(self.userData); }
}
@end

@interface CailsTrayTarget : NSObject
@property (nonatomic, strong) NSStatusItem* statusItem;
@property (nonatomic, assign) cails_macos_tray_cb callback;
@property (nonatomic, assign) void* userData;
- (void)handleClick:(id)sender;
@end

@implementation CailsTrayTarget
- (void)handleClick:(id)sender {
    (void)sender;
    if (self.callback != NULL) { self.callback(self.userData); }
}
@end

static NSString* cails_nsstr(const char* s) {
    return s != NULL ? [NSString stringWithUTF8String:s] : @"";
}

void* cails_macos_menu_create(const char* title) {
    NSMenu* menu = [[NSMenu alloc] initWithTitle:cails_nsstr(title)];
    menu.autoenablesItems = NO;
    return (__bridge_retained void*)menu;
}

void* cails_macos_menu_add_item(
    void* menu_ptr,
    const char* title,
    const char* key_equiv,
    uint32_t modifiers,
    const char* selector_name,
    int32_t kind,
    int32_t enabled,
    int32_t checked,
    cails_macos_menu_cb on_click,
    void* user_data) {
    if (menu_ptr == NULL) { return NULL; }
    NSMenu* menu = (__bridge NSMenu*)menu_ptr;
    if (kind == 4) {
        NSMenuItem* sep = [NSMenuItem separatorItem];
        [menu addItem:sep];
        return (__bridge void*)sep;
    }

    SEL action = (selector_name != NULL && selector_name[0] != '\0')
        ? NSSelectorFromString(cails_nsstr(selector_name))
        : @selector(handleInvoke:);

    NSMenuItem* item = [[NSMenuItem alloc] initWithTitle:cails_nsstr(title)
                                                  action:action
                                           keyEquivalent:cails_nsstr(key_equiv)];
    NSEventModifierFlags mask = 0;
    if (modifiers & 1) { mask |= NSEventModifierFlagControl; }
    if (modifiers & 2) { mask |= NSEventModifierFlagShift; }
    if (modifiers & 4) { mask |= NSEventModifierFlagOption; }
    if (modifiers & 8) { mask |= NSEventModifierFlagCommand; }
    item.keyEquivalentModifierMask = mask;
    item.enabled = enabled != 0;
    if (kind == 2 || kind == 3) {
        item.state = checked != 0 ? NSControlStateValueOn : NSControlStateValueOff;
    }

    if ((selector_name == NULL || selector_name[0] == '\0') && on_click != NULL) {
        CailsMenuTarget* target = [[CailsMenuTarget alloc] init];
        target.callback = on_click;
        target.userData = user_data;
        item.target = target;
        item.representedObject = target;
    }

    [menu addItem:item];
    return (__bridge void*)item;
}

void cails_macos_menu_add_submenu(void* parent_menu, const char* title, void* child_menu) {
    if (parent_menu == NULL || child_menu == NULL) { return; }
    NSMenu* parent = (__bridge NSMenu*)parent_menu;
    NSMenu* child = (__bridge NSMenu*)child_menu;
    NSMenuItem* container = [[NSMenuItem alloc] initWithTitle:cails_nsstr(title) action:nil keyEquivalent:@""];
    [parent addItem:container];
    [parent setSubmenu:child forItem:container];
}

void cails_macos_menu_set_app_menu(void* main_menu) {
    if (main_menu != NULL) {
        [NSApp setMainMenu:(__bridge NSMenu*)main_menu];
    }
}

void cails_macos_menu_popup(void* menu_ptr, void* window_handle, int32_t x, int32_t y) {
    if (menu_ptr == NULL) { return; }
    NSMenu* menu = (__bridge NSMenu*)menu_ptr;
    void* nsWinPtr = cails_mac_window_get_nswindow(window_handle);
    NSView* view = nsWinPtr != NULL ? ((__bridge NSWindow*)nsWinPtr).contentView : nil;
    [menu popUpMenuPositioningItem:nil atLocation:NSMakePoint(x, y) inView:view];
}

void cails_macos_menu_destroy(void* menu_ptr) {
    if (menu_ptr != NULL) {
        NSMenu* released = (__bridge_transfer NSMenu*)menu_ptr;
        (void)released;
    }
}

void cails_macos_menu_item_set_enabled(void* item_ptr, int32_t enabled) {
    if (item_ptr != NULL) { ((__bridge NSMenuItem*)item_ptr).enabled = enabled != 0; }
}

void cails_macos_menu_item_set_checked(void* item_ptr, int32_t checked) {
    if (item_ptr != NULL) {
        ((__bridge NSMenuItem*)item_ptr).state = checked != 0 ? NSControlStateValueOn : NSControlStateValueOff;
    }
}

static int32_t cails_copy_utf8(NSString* str, char* out_buf, int32_t out_buf_len) {
    const char* utf8 = [str UTF8String];
    if (utf8 == NULL) { return 0; }
    int32_t len = (int32_t)strlen(utf8);
    if (out_buf != NULL && out_buf_len > 0) {
        int32_t to_copy = len < (out_buf_len - 1) ? len : (out_buf_len - 1);
        if (to_copy > 0) { memcpy(out_buf, utf8, (size_t)to_copy); }
        out_buf[to_copy] = '\0';
    }
    return len;
}

static void cails_apply_allowed_extensions(NSSavePanel* panel, const char* extensions_csv) {
    if (extensions_csv == NULL || extensions_csv[0] == '\0') { return; }
    NSArray<NSString*>* parts = [cails_nsstr(extensions_csv) componentsSeparatedByString:@","];
    NSMutableArray<UTType*>* types = [NSMutableArray array];
    for (NSString* raw in parts) {
        NSString* ext = [raw stringByTrimmingCharactersInSet:[NSCharacterSet whitespaceAndNewlineCharacterSet]];
        if (ext.length == 0 || [ext isEqualToString:@"*"]) { continue; }
        UTType* ut = [UTType typeWithFilenameExtension:ext];
        if (ut != nil) { [types addObject:ut]; }
    }
    if (types.count > 0) {
        panel.allowedContentTypes = types;
    }
}

int32_t cails_macos_dialog_open(
    void* owner_window,
    const char* title,
    const char* default_dir,
    int32_t allow_multiple,
    int32_t select_directories,
    const char* extensions_csv,
    char* out_buf,
    int32_t out_buf_len) {
    NSOpenPanel* panel = [NSOpenPanel openPanel];
    if (title != NULL && title[0] != '\0') { panel.title = cails_nsstr(title); }
    if (default_dir != NULL && default_dir[0] != '\0') {
        panel.directoryURL = [NSURL fileURLWithPath:cails_nsstr(default_dir)];
    }
    panel.allowsMultipleSelection = allow_multiple != 0;
    panel.canChooseDirectories = select_directories != 0;
    panel.canChooseFiles = select_directories == 0;
    cails_apply_allowed_extensions(panel, extensions_csv);
    void* nsWinPtr = cails_mac_window_get_nswindow(owner_window);
    if (nsWinPtr != NULL) { [(__bridge NSWindow*)nsWinPtr makeKeyAndOrderFront:nil]; }
    if ([panel runModal] != NSModalResponseOK) { return 0; }

    NSMutableArray<NSString*>* paths = [NSMutableArray array];
    for (NSURL* url in panel.URLs) { [paths addObject:url.path]; }
    return cails_copy_utf8([paths componentsJoinedByString:@"\n"], out_buf, out_buf_len);
}

int32_t cails_macos_dialog_save(
    void* owner_window,
    const char* title,
    const char* default_dir,
    const char* default_name,
    const char* extensions_csv,
    char* out_buf,
    int32_t out_buf_len) {
    NSSavePanel* panel = [NSSavePanel savePanel];
    if (title != NULL && title[0] != '\0') { panel.title = cails_nsstr(title); }
    if (default_dir != NULL && default_dir[0] != '\0') {
        panel.directoryURL = [NSURL fileURLWithPath:cails_nsstr(default_dir)];
    }
    if (default_name != NULL && default_name[0] != '\0') { panel.nameFieldStringValue = cails_nsstr(default_name); }
    cails_apply_allowed_extensions(panel, extensions_csv);
    void* nsWinPtr = cails_mac_window_get_nswindow(owner_window);
    if (nsWinPtr != NULL) { [(__bridge NSWindow*)nsWinPtr makeKeyAndOrderFront:nil]; }
    if ([panel runModal] != NSModalResponseOK || panel.URL == nil) { return 0; }
    return cails_copy_utf8(panel.URL.path, out_buf, out_buf_len);
}

int32_t cails_macos_dialog_message(
    void* owner_window,
    const char* title,
    const char* message,
    int32_t kind,
    int32_t buttons) {
    void* nsWinPtr = cails_mac_window_get_nswindow(owner_window);
    if (nsWinPtr != NULL) { [(__bridge NSWindow*)nsWinPtr makeKeyAndOrderFront:nil]; }
    NSAlert* alert = [[NSAlert alloc] init];
    alert.messageText = cails_nsstr(title);
    alert.informativeText = cails_nsstr(message);
    alert.alertStyle = (kind == 2) ? NSAlertStyleCritical : (kind == 1 ? NSAlertStyleWarning : NSAlertStyleInformational);
    if (buttons == 1) { [alert addButtonWithTitle:@"OK"]; [alert addButtonWithTitle:@"Cancel"]; }
    else if (buttons == 2) { [alert addButtonWithTitle:@"Yes"]; [alert addButtonWithTitle:@"No"]; }
    else { [alert addButtonWithTitle:@"OK"]; }
    return [alert runModal] == NSAlertFirstButtonReturn ? 1 : 0;
}

void* cails_macos_status_item_create(
    const char* tooltip,
    const uint8_t* png_bytes,
    int32_t png_len,
    int32_t is_template,
    cails_macos_tray_cb on_click,
    void* user_data) {
    CailsTrayTarget* target = [[CailsTrayTarget alloc] init];
    target.callback = on_click;
    target.userData = user_data;
    NSStatusItem* item = [[NSStatusBar systemStatusBar] statusItemWithLength:NSVariableStatusItemLength];
    item.button.toolTip = cails_nsstr(tooltip);
    item.button.target = target;
    item.button.action = @selector(handleClick:);
    target.statusItem = item;
    if (png_bytes != NULL && png_len > 0) {
        NSData* data = [NSData dataWithBytes:png_bytes length:(NSUInteger)png_len];
        NSImage* img = [[NSImage alloc] initWithData:data];
        img.template = is_template != 0;
        item.button.image = img;
    }
    return (__bridge_retained void*)target;
}

void cails_macos_status_item_set_tooltip(void* handle, const char* tooltip) {
    if (handle == NULL) { return; }
    CailsTrayTarget* target = (__bridge CailsTrayTarget*)handle;
    target.statusItem.button.toolTip = cails_nsstr(tooltip);
}

void cails_macos_status_item_set_icon(void* handle, const uint8_t* png_bytes, int32_t png_len, int32_t is_template) {
    if (handle == NULL || png_bytes == NULL || png_len <= 0) { return; }
    CailsTrayTarget* target = (__bridge CailsTrayTarget*)handle;
    NSData* data = [NSData dataWithBytes:png_bytes length:(NSUInteger)png_len];
    NSImage* img = [[NSImage alloc] initWithData:data];
    img.template = is_template != 0;
    target.statusItem.button.image = img;
}

void cails_macos_status_item_set_menu(void* handle, void* menu) {
    if (handle == NULL) { return; }
    CailsTrayTarget* target = (__bridge CailsTrayTarget*)handle;
    target.statusItem.menu = menu != NULL ? (__bridge NSMenu*)menu : nil;
}

void cails_macos_status_item_destroy(void* handle) {
    if (handle == NULL) { return; }
    CailsTrayTarget* target = (__bridge_transfer CailsTrayTarget*)handle;
    if (target.statusItem != nil) {
        [[NSStatusBar systemStatusBar] removeStatusItem:target.statusItem];
        target.statusItem = nil;
    }
}

void cails_macos_clipboard_set_text(const char* utf8_text) {
    NSPasteboard* pb = [NSPasteboard generalPasteboard];
    [pb clearContents];
    if (utf8_text != NULL) { [pb setString:cails_nsstr(utf8_text) forType:NSPasteboardTypeString]; }
}

int32_t cails_macos_clipboard_get_text(char* out_buf, int32_t out_buf_len) {
    NSString* str = [[NSPasteboard generalPasteboard] stringForType:NSPasteboardTypeString];
    if (str == nil) { return -1; }
    return cails_copy_utf8(str, out_buf, out_buf_len);
}

void cails_macos_clipboard_clear(void) {
    [[NSPasteboard generalPasteboard] clearContents];
}

int32_t cails_macos_get_screens(CailsMacMonitorRect* out_screens, int32_t max_count) {
    NSArray<NSScreen*>* screens = [NSScreen screens];
    int32_t count = (int32_t)screens.count;
    if (count > max_count) { count = max_count; }
    for (int32_t i = 0; i < count; i++) {
        NSScreen* s = screens[(NSUInteger)i];
        NSRect f = s.frame;
        NSRect v = s.visibleFrame;
        out_screens[i].x = (int32_t)f.origin.x;
        out_screens[i].y = (int32_t)f.origin.y;
        out_screens[i].w = (int32_t)f.size.width;
        out_screens[i].h = (int32_t)f.size.height;
        out_screens[i].work_x = (int32_t)v.origin.x;
        out_screens[i].work_y = (int32_t)v.origin.y;
        out_screens[i].work_w = (int32_t)v.size.width;
        out_screens[i].work_h = (int32_t)v.size.height;
        out_screens[i].scale = s.backingScaleFactor;
        out_screens[i].is_primary = (i == 0) ? 1 : 0;
    }
    return count;
}

void cails_macos_watch_theme(cails_macos_theme_cb cb, void* user_data) {
    if (cb == NULL) { return; }
    [[NSDistributedNotificationCenter defaultCenter]
        addObserverForName:@"AppleInterfaceThemeChangedNotification"
                    object:nil
                     queue:[NSOperationQueue mainQueue]
                usingBlock:^(NSNotification* note) {
                    (void)note;
                    NSString* style = [[NSUserDefaults standardUserDefaults] stringForKey:@"AppleInterfaceStyle"];
                    cb([style isEqualToString:@"Dark"] ? 1 : 0, user_data);
                }];
}
#endif
