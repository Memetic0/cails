#import "cails_macos.h"

int32_t cails_native_abi_version(void) {
    return 100;
}

int32_t cails_native_ping(int32_t value) {
    return value ^ 0xCA115;
}

#ifdef __APPLE__
#import <AppKit/AppKit.h>
#import <WebKit/WebKit.h>
#import <dispatch/dispatch.h>
#include <stdatomic.h>

typedef struct CailsDispatchBox {
    cails_mac_dispatch_cb cb;
    void* user_data;
} CailsDispatchBox;

static NSMutableDictionary<NSNumber*, id<WKURLSchemeTask>>* g_active_scheme_tasks = nil;
static NSMapTable<id<WKURLSchemeTask>, NSNumber*>* g_task_to_id = nil;
static NSLock* g_scheme_task_lock = nil;
static _Atomic uint64_t g_next_scheme_task_id = 1;

static void cails_ensure_task_registry(void) {
    static dispatch_once_t onceToken;
    dispatch_once(&onceToken, ^{
        g_active_scheme_tasks = [[NSMutableDictionary alloc] init];
        g_task_to_id = [NSMapTable strongToStrongObjectsMapTable];
        g_scheme_task_lock = [[NSLock alloc] init];
    });
}

@interface CailsMacWindowHolder : NSObject <WKURLSchemeHandler, WKScriptMessageHandler, WKNavigationDelegate, NSWindowDelegate> {
    atomic_flag _retainReleased;
}
@property (nonatomic, strong) NSWindow* window;
@property (nonatomic, strong) WKWebView* webView;
@property (nonatomic, assign) cails_mac_scheme_cb schemeCb;
@property (nonatomic, assign) cails_mac_scheme_stop_cb schemeStopCb;
@property (nonatomic, assign) cails_mac_js_msg_cb jsMsgCb;
@property (nonatomic, assign) cails_mac_nav_cb navCb;
@property (nonatomic, assign) cails_mac_closing_cb closingCb;
@property (nonatomic, assign) cails_mac_closed_cb closedCb;
@property (nonatomic, assign) void* userData;
@property (nonatomic, assign) BOOL tornDown;
- (void)teardownAndReleaseSelf;
@end

@implementation CailsMacWindowHolder

- (instancetype)init {
    self = [super init];
    if (self != nil) {
        atomic_flag_clear(&_retainReleased);
    }
    return self;
}

- (void)teardownAndReleaseSelf {
    if (!self.tornDown) {
        self.tornDown = YES;
        if (self.webView != nil) {
            [self.webView.configuration.userContentController removeScriptMessageHandlerForName:@"cails"];
            self.webView.navigationDelegate = nil;
            self.webView = nil;
        }
        if (self.window != nil) {
            self.window.delegate = nil;
            self.window = nil;
        }
    }

    if (!atomic_flag_test_and_set(&_retainReleased)) {
        CFRelease((__bridge CFTypeRef)self);
    }
}

- (void)webView:(WKWebView*)webView startURLSchemeTask:(id<WKURLSchemeTask>)urlSchemeTask {
    (void)webView;
    cails_ensure_task_registry();
    uint64_t rawId = atomic_fetch_add(&g_next_scheme_task_id, 1);
    NSNumber* key = @(rawId);
    [g_scheme_task_lock lock];
    g_active_scheme_tasks[key] = urlSchemeTask;
    [g_task_to_id setObject:key forKey:urlSchemeTask];
    [g_scheme_task_lock unlock];

    if (self.schemeCb != NULL) {
        const char* method = urlSchemeTask.request.HTTPMethod ? urlSchemeTask.request.HTTPMethod.UTF8String : "GET";
        const char* uri = urlSchemeTask.request.URL.absoluteString ? urlSchemeTask.request.URL.absoluteString.UTF8String : "cails://app/";
        self.schemeCb((void*)(uintptr_t)rawId, method, uri, self.userData);
    }
}

- (void)webView:(WKWebView*)webView stopURLSchemeTask:(id<WKURLSchemeTask>)urlSchemeTask {
    (void)webView;
    cails_ensure_task_registry();
    NSNumber* key = nil;
    [g_scheme_task_lock lock];
    key = [g_task_to_id objectForKey:urlSchemeTask];
    if (key != nil) {
        [g_active_scheme_tasks removeObjectForKey:key];
        [g_task_to_id removeObjectForKey:urlSchemeTask];
    }
    [g_scheme_task_lock unlock];

    if (key != nil && self.schemeStopCb != NULL) {
        self.schemeStopCb((void*)(uintptr_t)key.unsignedLongLongValue, self.userData);
    }
}

- (void)userContentController:(WKUserContentController*)userContentController didReceiveScriptMessage:(WKScriptMessage*)message {
    (void)userContentController;
    if (self.jsMsgCb != NULL && [message.body isKindOfClass:[NSString class]]) {
        NSString* body = (NSString*)message.body;
        NSString* origin = @"about:blank";
        if (!message.frameInfo.isMainFrame) {
            origin = @"about:subframe";
        } else {
            WKSecurityOrigin* sec = message.frameInfo.securityOrigin;
            if (sec != nil && sec.protocol.length > 0 && sec.host.length > 0) {
                origin = sec.port > 0
                    ? [NSString stringWithFormat:@"%@://%@:%ld/", sec.protocol, sec.host, (long)sec.port]
                    : [NSString stringWithFormat:@"%@://%@/", sec.protocol, sec.host];
            } else if (message.frameInfo.request.URL.absoluteString.length > 0) {
                origin = message.frameInfo.request.URL.absoluteString;
            }
        }
        self.jsMsgCb(self.userData, origin.UTF8String, body.UTF8String);
    }
}

- (void)webView:(WKWebView*)webView decidePolicyForNavigationAction:(WKNavigationAction*)navigationAction decisionHandler:(void (^)(WKNavigationActionPolicy))decisionHandler {
    BOOL isNewWin = (navigationAction.targetFrame == nil);
    if (self.navCb != NULL) {
        const char* uri = navigationAction.request.URL.absoluteString.UTF8String ?: "";
        int32_t isMain = isNewWin
            ? (navigationAction.sourceFrame.isMainFrame ? 1 : 0)
            : (navigationAction.targetFrame.isMainFrame ? 1 : 0);
        if (self.navCb(self.userData, uri, isMain) == 0) {
            decisionHandler(WKNavigationActionPolicyCancel);
            return;
        }
    }
    if (isNewWin) {
        [webView loadRequest:navigationAction.request];
        decisionHandler(WKNavigationActionPolicyCancel);
        return;
    }
    decisionHandler(WKNavigationActionPolicyAllow);
}

- (BOOL)windowShouldClose:(NSWindow*)sender {
    (void)sender;
    if (self.closingCb != NULL && self.closingCb(self.userData) != 0) {
        return NO;
    }
    return YES;
}

- (void)windowWillClose:(NSNotification*)notification {
    (void)notification;
    cails_mac_closed_cb cb = self.closedCb;
    void* ud = self.userData;
    self.closedCb = NULL;
    self.userData = NULL;
    if (cb != NULL) {
        cb(ud);
    }
    [self teardownAndReleaseSelf];
}

@end

static void cails_dispatch_trampoline(void* ctx) {
    CailsDispatchBox* box = (CailsDispatchBox*)ctx;
    if (box != NULL) {
        cails_mac_dispatch_cb cb = box->cb;
        void* ud = box->user_data;
        free(box);
        if (cb != NULL) {
            cb(ud);
        }
    }
}

int32_t cails_mac_app_init(void) {
    @autoreleasepool {
        [NSApplication sharedApplication];
        [NSApp setActivationPolicy:NSApplicationActivationPolicyRegular];
        cails_ensure_task_registry();
        return 1;
    }
}

void cails_mac_app_run(void) {
    @autoreleasepool {
        [NSApp activateIgnoringOtherApps:YES];
        [NSApp run];
    }
}

void cails_mac_app_stop(void) {
    @autoreleasepool {
        [NSApp stop:nil];
        NSEvent* wake = [NSEvent otherEventWithType:NSEventTypeApplicationDefined
                                           location:NSZeroPoint
                                      modifierFlags:0
                                          timestamp:0
                                       windowNumber:0
                                            context:nil
                                            subtype:0
                                              data1:0
                                              data2:0];
        [NSApp postEvent:wake atStart:YES];
    }
}

void cails_mac_dispatch_async(cails_mac_dispatch_cb cb, void* user_data) {
    CailsDispatchBox* box = (CailsDispatchBox*)malloc(sizeof(CailsDispatchBox));
    if (box == NULL) {
        return;
    }
    box->cb = cb;
    box->user_data = user_data;
    dispatch_async_f(dispatch_get_main_queue(), box, cails_dispatch_trampoline);
}

int32_t cails_mac_is_dark_theme(void) {
    @autoreleasepool {
        NSAppearance* appearance = [NSApp effectiveAppearance];
        NSAppearanceName match = [appearance bestMatchFromAppearancesWithNames:@[NSAppearanceNameAqua, NSAppearanceNameDarkAqua]];
        return [match isEqualToString:NSAppearanceNameDarkAqua] ? 1 : 0;
    }
}

int32_t cails_mac_get_primary_screen(int32_t* x, int32_t* y, int32_t* w, int32_t* h, double* scale) {
    @autoreleasepool {
        NSScreen* screen = [NSScreen mainScreen];
        if (screen == nil) {
            return 0;
        }
        NSRect frame = screen.frame;
        if (x) *x = (int32_t)frame.origin.x;
        if (y) *y = (int32_t)frame.origin.y;
        if (w) *w = (int32_t)frame.size.width;
        if (h) *h = (int32_t)frame.size.height;
        if (scale) *scale = (double)screen.backingScaleFactor;
        return 1;
    }
}

void* cails_mac_window_create(
    const char* title, int32_t width, int32_t height,
    int32_t resizable, int32_t frameless, int32_t always_on_top,
    int32_t backdrop_kind, int32_t enable_devtools,
    cails_mac_scheme_cb scheme_cb, cails_mac_scheme_stop_cb scheme_stop_cb,
    cails_mac_js_msg_cb js_msg_cb,
    cails_mac_nav_cb nav_cb, cails_mac_closing_cb closing_cb,
    cails_mac_closed_cb closed_cb, void* user_data) {
    @autoreleasepool {
        CailsMacWindowHolder* holder = [[CailsMacWindowHolder alloc] init];
        holder.schemeCb = scheme_cb;
        holder.schemeStopCb = scheme_stop_cb;
        holder.jsMsgCb = js_msg_cb;
        holder.navCb = nav_cb;
        holder.closingCb = closing_cb;
        holder.closedCb = closed_cb;
        holder.userData = user_data;

        NSWindowStyleMask style = NSWindowStyleMaskTitled | NSWindowStyleMaskClosable | NSWindowStyleMaskMiniaturizable;
        if (resizable) { style |= NSWindowStyleMaskResizable; }
        if (frameless) { style |= NSWindowStyleMaskFullSizeContentView; }

        NSRect rect = NSMakeRect(100, 100, width > 0 ? width : 1024, height > 0 ? height : 768);
        NSWindow* win = [[NSWindow alloc] initWithContentRect:rect styleMask:style backing:NSBackingStoreBuffered defer:NO];
        win.releasedWhenClosed = NO;
        win.title = title ? [NSString stringWithUTF8String:title] : @"Cails";
        win.delegate = holder;
        if (frameless) {
            win.titlebarAppearsTransparent = YES;
            win.titleVisibility = NSWindowTitleHidden;
        }
        if (always_on_top) {
            win.level = NSFloatingWindowLevel;
        }

        WKWebViewConfiguration* config = [[WKWebViewConfiguration alloc] init];
        [config setURLSchemeHandler:holder forURLScheme:@"cails"];
        [config.userContentController addScriptMessageHandler:holder name:@"cails"];
        if (enable_devtools) {
            [config.preferences setValue:@YES forKey:@"developerExtrasEnabled"];
        }

        WKWebView* webView = [[WKWebView alloc] initWithFrame:win.contentView.bounds configuration:config];
        webView.autoresizingMask = NSViewWidthSizable | NSViewHeightSizable;
        webView.navigationDelegate = holder;

        if (backdrop_kind != 0) {
            NSVisualEffectView* effect = [[NSVisualEffectView alloc] initWithFrame:win.contentView.bounds];
            effect.autoresizingMask = NSViewWidthSizable | NSViewHeightSizable;
            effect.blendingMode = NSVisualEffectBlendingModeBehindWindow;
            effect.state = NSVisualEffectStateFollowsWindowActiveState;
            [webView setValue:@NO forKey:@"drawsBackground"];
            [effect addSubview:webView];
            win.contentView = effect;
        } else {
            win.contentView = webView;
        }

        holder.window = win;
        holder.webView = webView;
        return (__bridge_retained void*)holder;
    }
}

void cails_mac_window_show(void* handle) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    [h.window makeKeyAndOrderFront:nil];
}

void cails_mac_window_hide(void* handle) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    [h.window orderOut:nil];
}

void cails_mac_window_focus(void* handle) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    [NSApp activateIgnoringOtherApps:YES];
    [h.window makeKeyAndOrderFront:nil];
}

void cails_mac_window_center(void* handle) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    [h.window center];
}

void cails_mac_window_set_title(void* handle, const char* title) {
    if (!handle || !title) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    h.window.title = [NSString stringWithUTF8String:title];
}

void cails_mac_window_set_bounds(void* handle, int32_t x, int32_t y, int32_t w, int32_t h_px) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    [h.window setFrame:NSMakeRect(x, y, w, h_px) display:YES];
}

void cails_mac_window_set_state(void* handle, int32_t state) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    if (state == 1) { [h.window miniaturize:nil]; }
    else if (state == 2) { [h.window zoom:nil]; }
    else if (state == 3) { [h.window toggleFullScreen:nil]; }
    else { [h.window deminiaturize:nil]; }
}

void cails_mac_window_set_always_on_top(void* handle, int32_t on_top) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    h.window.level = on_top ? NSFloatingWindowLevel : NSNormalWindowLevel;
}

void cails_mac_window_start_drag(void* handle) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    NSEvent* current = [NSApp currentEvent];
    if (current != nil) {
        [h.window performWindowDragWithEvent:current];
    }
}

void cails_mac_window_close(void* handle) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    NSWindow* win = h.window;
    if (win != nil) {
        [win close];
    }
    [h teardownAndReleaseSelf];
}

void* cails_mac_window_get_nswindow(void* handle) {
    if (!handle) return NULL;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    return h.window != nil ? (__bridge void*)h.window : NULL;
}

void cails_mac_webview_navigate(void* handle, const char* uri) {
    if (!handle || !uri) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    NSURL* url = [NSURL URLWithString:[NSString stringWithUTF8String:uri]];
    if (url != nil) {
        [h.webView loadRequest:[NSURLRequest requestWithURL:url]];
    }
}

void cails_mac_webview_reload(void* handle) {
    if (!handle) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    [h.webView reload];
}

void cails_mac_webview_add_document_start_script(void* handle, const char* script) {
    if (!handle || !script) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    WKUserScript* userScript = [[WKUserScript alloc] initWithSource:[NSString stringWithUTF8String:script]
                                                      injectionTime:WKUserScriptInjectionTimeAtDocumentStart
                                                   forMainFrameOnly:YES];
    [h.webView.configuration.userContentController addUserScript:userScript];
}

void cails_mac_webview_eval_js(void* handle, const char* script) {
    if (!handle || !script) return;
    CailsMacWindowHolder* h = (__bridge CailsMacWindowHolder*)handle;
    [h.webView evaluateJavaScript:[NSString stringWithUTF8String:script] completionHandler:nil];
}

void cails_mac_scheme_finish(
    void* task_ptr, int32_t status_code, const char* content_type,
    const uint8_t* data, int32_t length,
    const char* header_names_csv, const char* header_values_nl) {
    if (!task_ptr) return;
    cails_ensure_task_registry();
    NSNumber* key = @((uint64_t)(uintptr_t)task_ptr);
    id<WKURLSchemeTask> task = nil;
    [g_scheme_task_lock lock];
    task = g_active_scheme_tasks[key];
    if (task != nil) {
        [g_active_scheme_tasks removeObjectForKey:key];
        [g_task_to_id removeObjectForKey:task];
    }
    [g_scheme_task_lock unlock];
    if (task == nil) {
        return;
    }

    @autoreleasepool {
        NSMutableDictionary<NSString*, NSString*>* headers = [NSMutableDictionary dictionary];
        headers[@"Content-Type"] = content_type ? [NSString stringWithUTF8String:content_type] : @"application/octet-stream";
        headers[@"Content-Length"] = [NSString stringWithFormat:@"%d", length > 0 ? length : 0];
        if (header_names_csv && header_values_nl) {
            NSArray<NSString*>* names = [[NSString stringWithUTF8String:header_names_csv] componentsSeparatedByString:@"\n"];
            NSArray<NSString*>* vals = [[NSString stringWithUTF8String:header_values_nl] componentsSeparatedByString:@"\n"];
            NSUInteger count = MIN(names.count, vals.count);
            for (NSUInteger i = 0; i < count; i++) {
                if (names[i].length > 0) {
                    headers[names[i]] = vals[i];
                }
            }
        }
        NSHTTPURLResponse* resp = [[NSHTTPURLResponse alloc] initWithURL:task.request.URL
                                                              statusCode:status_code
                                                             HTTPVersion:@"HTTP/1.1"
                                                            headerFields:headers];
        [task didReceiveResponse:resp];
        if (data != NULL && length > 0) {
            [task didReceiveData:[NSData dataWithBytes:data length:(NSUInteger)length]];
        }
        [task didFinish];
    }
}
#endif
