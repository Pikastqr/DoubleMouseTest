#include <CoreFoundation/CoreFoundation.h>
#include <CoreGraphics/CoreGraphics.h>
#include <IOKit/IOKitLib.h>
#include <IOKit/hid/IOHIDLib.h>
#include <IOKit/hid/IOHIDManager.h>
#include <IOKit/hidsystem/IOHIDLib.h>
#include <dlfcn.h>
#include <pthread.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#define MAX_MICE 16
#define MAX_NAME_LEN 128

typedef struct {
    int deviceId;
    int connected;
    IOHIDDeviceRef deviceRef;
    char name[MAX_NAME_LEN];
    double deltaX;
    double deltaY;
    int buttonMask;
    int leftClicks;
    int rightClicks;
} MouseSlot;

/* MultitouchSupport.framework private API structures (64-bit macOS) */
typedef struct {
    float x;
    float y;
} MTPoint;

typedef struct {
    MTPoint pos;
    MTPoint vel;
} MTReadout;

typedef struct {
    int frame;
    double timestamp;
    int identifier;
    int state;
    int foo3;
    int foo4;
    MTReadout normalized;
    float size;
    int zero1;
    float angle;
    float majorAxis;
    float minorAxis;
    MTReadout absolute;
    int zero2[2];
    float unk2;
} MTFinger;

_Static_assert(sizeof(MTFinger) == 96, "MTFinger size must be 96 bytes on 64-bit macOS");

typedef void (*MTContactCallbackFn)(void* device, MTFinger* data, int nFingers, double timestamp, int frame);
typedef CFArrayRef (*MTDeviceCreateListFn)(void);
typedef void (*MTRegisterContactFrameCallbackFn)(void* device, MTContactCallbackFn callback);
typedef void (*MTUnregisterContactFrameCallbackFn)(void* device, MTContactCallbackFn callback);
typedef void (*MTDeviceStartFn)(void* device, int unknown);
typedef void (*MTDeviceStopFn)(void* device);

static pthread_mutex_t g_mutex = PTHREAD_MUTEX_INITIALIZER;
static pthread_cond_t g_cond = PTHREAD_COND_INITIALIZER;

static MouseSlot g_mice[MAX_MICE];
static int g_mouseCount = 0;
static int g_nextDeviceId = 1;

static pthread_t g_thread;
static int g_threadRunning = 0;
static int g_startupDone = 0;
static int g_openStatus = (int)kIOReturnNotOpen;
static CFRunLoopRef g_runLoop = NULL;
static IOHIDManagerRef g_manager = NULL;

/* Multitouch state (protected by g_mutex except handle/array managed during init/shutdown) */
static void* g_mtLib = NULL;
static CFArrayRef g_mtDevices = NULL;
static MTRegisterContactFrameCallbackFn g_mtRegister = NULL;
static MTUnregisterContactFrameCallbackFn g_mtUnregister = NULL;
static MTDeviceStartFn g_mtDeviceStart = NULL;
static MTDeviceStopFn g_mtDeviceStop = NULL;

static int g_mtActiveFingerId = -1;
static double g_mtPrevX = 0.0;
static double g_mtPrevY = 0.0;
static double g_mtStartX = 0.0;
static double g_mtStartY = 0.0;
static double g_mtDownTime = 0.0;
static double g_mtMaxTravelSq = 0.0;
static double g_lastHidTrackpadLeftTime = -100.0;
static double g_lastHidTrackpadRightTime = -100.0;

/* CoreGraphics listen-only tap state for Trackpad clicks & holds */
static CFMachPortRef g_eventTap = NULL;
static CFRunLoopSourceRef g_eventTapSource = NULL;
static int g_eventTapActive = 0;
static int g_extLeftBudget = 0;
static double g_lastExtLeftTime = -100.0;
static int g_extRightBudget = 0;
static double g_lastExtRightTime = -100.0;

static int is_trackpad_name(const char* name) {
    return (name && strstr(name, "Trackpad") != NULL) ? 1 : 0;
}

static int find_slot_by_ref_locked(IOHIDDeviceRef ref) {
    if (!ref) return -1;
    for (int i = 0; i < g_mouseCount; i++) {
        if (g_mice[i].deviceRef == ref) {
            return i;
        }
    }
    return -1;
}

static int find_slot_by_id_locked(int deviceId) {
    for (int i = 0; i < g_mouseCount; i++) {
        if (g_mice[i].deviceId == deviceId) {
            return i;
        }
    }
    return -1;
}

static int find_fallback_trackpad_slot_locked(void) {
    for (int i = 0; i < g_mouseCount; i++) {
        if (g_mice[i].deviceRef == NULL && is_trackpad_name(g_mice[i].name)) {
            return i;
        }
    }
    return -1;
}

static int find_or_create_trackpad_slot_locked(void) {
    for (int i = 0; i < g_mouseCount; i++) {
        if (is_trackpad_name(g_mice[i].name)) {
            g_mice[i].connected = 1;
            return i;
        }
    }
    if (g_mouseCount < MAX_MICE) {
        int idx = g_mouseCount++;
        MouseSlot* slot = &g_mice[idx];
        memset(slot, 0, sizeof(MouseSlot));
        slot->deviceId = g_nextDeviceId++;
        slot->connected = 1;
        slot->deviceRef = NULL;
        snprintf(slot->name, MAX_NAME_LEN, "MacBook Trackpad");
        return idx;
    }
    return -1;
}

static void extract_device_name(IOHIDDeviceRef device, int deviceId, char* outBuf, int bufSize) {
    if (bufSize <= 0) return;
    outBuf[0] = '\0';

    CFTypeRef prop = IOHIDDeviceGetProperty(device, CFSTR(kIOHIDProductKey));
    if (prop && CFGetTypeID(prop) == CFStringGetTypeID()) {
        if (CFStringGetCString((CFStringRef)prop, outBuf, bufSize, kCFStringEncodingUTF8) && outBuf[0] != '\0') {
            return;
        }
    }
    snprintf(outBuf, (size_t)bufSize, "Mouse #%d", deviceId);
}

static void device_matching_callback(void* context, IOReturn result, void* sender, IOHIDDeviceRef device) {
    (void)context;
    (void)result;
    (void)sender;
    if (!device) return;

    char tempName[MAX_NAME_LEN];
    extract_device_name(device, g_nextDeviceId, tempName, MAX_NAME_LEN);

    pthread_mutex_lock(&g_mutex);
    int idx = find_slot_by_ref_locked(device);
    if (idx >= 0) {
        g_mice[idx].connected = 1;
        g_mice[idx].deltaX = 0.0;
        g_mice[idx].deltaY = 0.0;
        g_mice[idx].buttonMask = 0;
        g_mice[idx].leftClicks = 0;
        g_mice[idx].rightClicks = 0;
    } else if (is_trackpad_name(tempName)) {
        int fbIdx = find_fallback_trackpad_slot_locked();
        if (fbIdx >= 0) {
            g_mice[fbIdx].deviceRef = device;
            g_mice[fbIdx].connected = 1;
            snprintf(g_mice[fbIdx].name, MAX_NAME_LEN, "%s", tempName);
        } else if (g_mouseCount < MAX_MICE) {
            MouseSlot* slot = &g_mice[g_mouseCount++];
            memset(slot, 0, sizeof(MouseSlot));
            slot->deviceId = g_nextDeviceId++;
            slot->connected = 1;
            slot->deviceRef = device;
            extract_device_name(device, slot->deviceId, slot->name, MAX_NAME_LEN);
        }
    } else if (g_mouseCount < MAX_MICE) {
        MouseSlot* slot = &g_mice[g_mouseCount++];
        memset(slot, 0, sizeof(MouseSlot));
        slot->deviceId = g_nextDeviceId++;
        slot->connected = 1;
        slot->deviceRef = device;
        extract_device_name(device, slot->deviceId, slot->name, MAX_NAME_LEN);
    }
    pthread_mutex_unlock(&g_mutex);
}

static void device_removal_callback(void* context, IOReturn result, void* sender, IOHIDDeviceRef device) {
    (void)context;
    (void)result;
    (void)sender;
    if (!device) return;

    pthread_mutex_lock(&g_mutex);
    int idx = find_slot_by_ref_locked(device);
    if (idx >= 0) {
        g_mice[idx].connected = 0;
        g_mice[idx].buttonMask = 0;
    }
    pthread_mutex_unlock(&g_mutex);
}

static void input_value_callback(void* context, IOReturn result, void* sender, IOHIDValueRef value) {
    (void)context;
    (void)result;
    (void)sender;
    if (!value) return;

    IOHIDElementRef elem = IOHIDValueGetElement(value);
    if (!elem) return;

    IOHIDDeviceRef device = IOHIDElementGetDevice(elem);
    if (!device) return;

    uint32_t usagePage = IOHIDElementGetUsagePage(elem);
    uint32_t usage = IOHIDElementGetUsage(elem);
    CFIndex intVal = IOHIDValueGetIntegerValue(value);

    pthread_mutex_lock(&g_mutex);
    int idx = find_slot_by_ref_locked(device);
    if (idx >= 0 && g_mice[idx].connected) {
        MouseSlot* slot = &g_mice[idx];
        if (usagePage == kHIDPage_GenericDesktop) {
            if (IOHIDElementIsRelative(elem)) {
                if (usage == kHIDUsage_GD_X) {
                    slot->deltaX += (double)intVal;
                } else if (usage == kHIDUsage_GD_Y) {
                    slot->deltaY += (double)intVal;
                }
            }
        } else if (usagePage == kHIDPage_Button) {
            if (usage >= 1 && usage <= 8) {
                int bit = 1 << (usage - 1);
                int prevDown = (slot->buttonMask & bit) != 0;
                int nowDown = (intVal != 0);
                if (nowDown) {
                    slot->buttonMask |= bit;
                } else {
                    slot->buttonMask &= ~bit;
                }
                if ((usage == 1 || usage == 2) && !prevDown && nowDown) {
                    double now = CFAbsoluteTimeGetCurrent();
                    if (usage == 1) {
                        slot->leftClicks += 1;
                        if (is_trackpad_name(slot->name)) {
                            g_lastHidTrackpadLeftTime = now;
                        } else {
                            if ((now - g_lastExtLeftTime) > 0.15) {
                                g_extLeftBudget = 0;
                            }
                            g_extLeftBudget += 1;
                            g_lastExtLeftTime = now;
                        }
                    } else {
                        slot->rightClicks += 1;
                        if (is_trackpad_name(slot->name)) {
                            g_lastHidTrackpadRightTime = now;
                        } else {
                            if ((now - g_lastExtRightTime) > 0.15) {
                                g_extRightBudget = 0;
                            }
                            g_extRightBudget += 1;
                            g_lastExtRightTime = now;
                        }
                    }
                }
            }
        }
    }
    pthread_mutex_unlock(&g_mutex);
}

static void mt_contact_callback(void* device, MTFinger* data, int nFingers, double timestamp, int frame) {
    (void)device;
    (void)timestamp;
    (void)frame;

    double now = CFAbsoluteTimeGetCurrent();

    pthread_mutex_lock(&g_mutex);
    int idx = find_or_create_trackpad_slot_locked();
    if (idx < 0) {
        pthread_mutex_unlock(&g_mutex);
        return;
    }
    MouseSlot* slot = &g_mice[idx];

    /* Check if currently tracked finger is still touching (state 3 = start, 4 = moving) */
    if (g_mtActiveFingerId != -1) {
        int found = 0;
        for (int i = 0; i < nFingers; i++) {
            MTFinger* f = &data[i];
            if (f->identifier == g_mtActiveFingerId && (f->state == 3 || f->state == 4)) {
                double x = (double)f->normalized.pos.x;
                double y = (double)f->normalized.pos.y;
                double dx = (x - g_mtPrevX) * 1200.0;
                double dy = -(y - g_mtPrevY) * 900.0;

                slot->deltaX += dx;
                slot->deltaY += dy;

                g_mtPrevX = x;
                g_mtPrevY = y;

                double tx = x - g_mtStartX;
                double ty = y - g_mtStartY;
                double travelSq = tx * tx + ty * ty;
                if (travelSq > g_mtMaxTravelSq) {
                    g_mtMaxTravelSq = travelSq;
                }
                found = 1;
                break;
            }
        }

        if (!found) {
            double duration = now - g_mtDownTime;
            if (!g_eventTapActive && duration < 0.22 && g_mtMaxTravelSq < (0.028 * 0.028) && (now - g_lastHidTrackpadLeftTime) > 0.25) {
                slot->leftClicks += 1;
            }
            g_mtActiveFingerId = -1;
        }
    }

    /* If no finger currently tracked, pick the first active touching finger */
    if (g_mtActiveFingerId == -1 && data && nFingers > 0) {
        for (int i = 0; i < nFingers; i++) {
            MTFinger* f = &data[i];
            if (f->state == 3 || f->state == 4) {
                g_mtActiveFingerId = f->identifier;
                g_mtPrevX = (double)f->normalized.pos.x;
                g_mtPrevY = (double)f->normalized.pos.y;
                g_mtStartX = g_mtPrevX;
                g_mtStartY = g_mtPrevY;
                g_mtDownTime = now;
                g_mtMaxTravelSq = 0.0;
                break;
            }
        }
    }

    pthread_mutex_unlock(&g_mutex);
}

static void mt_stop(void) {
    if (g_mtDevices) {
        CFIndex count = CFArrayGetCount(g_mtDevices);
        for (CFIndex i = 0; i < count; i++) {
            void* dev = (void*)CFArrayGetValueAtIndex(g_mtDevices, i);
            if (dev) {
                if (g_mtUnregister) {
                    g_mtUnregister(dev, mt_contact_callback);
                }
                if (g_mtDeviceStop) {
                    g_mtDeviceStop(dev);
                }
            }
        }
        CFRelease(g_mtDevices);
        g_mtDevices = NULL;
    }

    if (g_mtLib) {
        dlclose(g_mtLib);
        g_mtLib = NULL;
    }

    g_mtRegister = NULL;
    g_mtUnregister = NULL;
    g_mtDeviceStart = NULL;
    g_mtDeviceStop = NULL;

    pthread_mutex_lock(&g_mutex);
    g_mtActiveFingerId = -1;
    g_mtMaxTravelSq = 0.0;
    pthread_mutex_unlock(&g_mutex);
}

static void mt_start(void) {
    mt_stop();

    g_mtLib = dlopen("/System/Library/PrivateFrameworks/MultitouchSupport.framework/MultitouchSupport", RTLD_LAZY);
    if (!g_mtLib) return;

    MTDeviceCreateListFn createList = (MTDeviceCreateListFn)dlsym(g_mtLib, "MTDeviceCreateList");
    g_mtRegister = (MTRegisterContactFrameCallbackFn)dlsym(g_mtLib, "MTRegisterContactFrameCallback");
    g_mtUnregister = (MTUnregisterContactFrameCallbackFn)dlsym(g_mtLib, "MTUnregisterContactFrameCallback");
    g_mtDeviceStart = (MTDeviceStartFn)dlsym(g_mtLib, "MTDeviceStart");
    g_mtDeviceStop = (MTDeviceStopFn)dlsym(g_mtLib, "MTDeviceStop");

    if (!createList || !g_mtRegister || !g_mtDeviceStart) {
        mt_stop();
        return;
    }

    g_mtDevices = createList();
    if (!g_mtDevices) {
        mt_stop();
        return;
    }

    CFIndex count = CFArrayGetCount(g_mtDevices);
    for (CFIndex i = 0; i < count; i++) {
        void* dev = (void*)CFArrayGetValueAtIndex(g_mtDevices, i);
        if (dev) {
            g_mtRegister(dev, mt_contact_callback);
            g_mtDeviceStart(dev, 0);
        }
    }
}

static CFDictionaryRef create_mouse_matching_dict(void) {
    CFMutableDictionaryRef dict = CFDictionaryCreateMutable(
        kCFAllocatorDefault,
        2,
        &kCFTypeDictionaryKeyCallBacks,
        &kCFTypeDictionaryValueCallBacks
    );
    if (!dict) return NULL;

    int page = kHIDPage_GenericDesktop;
    int usage = kHIDUsage_GD_Mouse;
    CFNumberRef pageNum = CFNumberCreate(kCFAllocatorDefault, kCFNumberIntType, &page);
    CFNumberRef usageNum = CFNumberCreate(kCFAllocatorDefault, kCFNumberIntType, &usage);

    if (pageNum) {
        CFDictionarySetValue(dict, CFSTR(kIOHIDDeviceUsagePageKey), pageNum);
        CFRelease(pageNum);
    }
    if (usageNum) {
        CFDictionarySetValue(dict, CFSTR(kIOHIDDeviceUsageKey), usageNum);
        CFRelease(usageNum);
    }
    return dict;
}

static CGEventRef cg_event_callback(CGEventTapProxy proxy, CGEventType type, CGEventRef event, void* userInfo) {
    (void)proxy;
    (void)userInfo;

    if (type == kCGEventTapDisabledByTimeout || type == kCGEventTapDisabledByUserInput) {
        if (g_eventTap) {
            CGEventTapEnable(g_eventTap, true);
        }
        return event;
    }

    if (type == kCGEventLeftMouseDown) {
        double now = CFAbsoluteTimeGetCurrent();
        pthread_mutex_lock(&g_mutex);
        if (g_extLeftBudget > 0 && (now - g_lastExtLeftTime) <= 0.15) {
            g_extLeftBudget -= 1;
        } else {
            g_extLeftBudget = 0;
            int idx = find_or_create_trackpad_slot_locked();
            if (idx >= 0) {
                g_mice[idx].buttonMask |= 1;
                if ((now - g_lastHidTrackpadLeftTime) > 0.15) {
                    g_mice[idx].leftClicks += 1;
                }
            }
        }
        pthread_mutex_unlock(&g_mutex);
    } else if (type == kCGEventLeftMouseUp) {
        pthread_mutex_lock(&g_mutex);
        int idx = find_or_create_trackpad_slot_locked();
        if (idx >= 0) {
            g_mice[idx].buttonMask &= ~1;
        }
        pthread_mutex_unlock(&g_mutex);
    } else if (type == kCGEventRightMouseDown) {
        double now = CFAbsoluteTimeGetCurrent();
        pthread_mutex_lock(&g_mutex);
        if (g_extRightBudget > 0 && (now - g_lastExtRightTime) <= 0.15) {
            g_extRightBudget -= 1;
        } else {
            g_extRightBudget = 0;
            int idx = find_or_create_trackpad_slot_locked();
            if (idx >= 0) {
                g_mice[idx].buttonMask |= 2;
                if ((now - g_lastHidTrackpadRightTime) > 0.15) {
                    g_mice[idx].rightClicks += 1;
                }
            }
        }
        pthread_mutex_unlock(&g_mutex);
    } else if (type == kCGEventRightMouseUp) {
        pthread_mutex_lock(&g_mutex);
        int idx = find_or_create_trackpad_slot_locked();
        if (idx >= 0) {
            g_mice[idx].buttonMask &= ~2;
        }
        pthread_mutex_unlock(&g_mutex);
    }

    return event;
}

static void* hid_thread_main(void* arg) {
    (void)arg;

    IOHIDManagerRef mgr = IOHIDManagerCreate(kCFAllocatorDefault, kIOHIDOptionsTypeNone);
    CFRunLoopRef rl = CFRunLoopGetCurrent();

    IOReturn openRes = kIOReturnError;
    if (mgr) {
        CFDictionaryRef matchDict = create_mouse_matching_dict();
        IOHIDManagerSetDeviceMatching(mgr, matchDict);
        if (matchDict) {
            CFRelease(matchDict);
        }

        IOHIDManagerRegisterDeviceMatchingCallback(mgr, device_matching_callback, NULL);
        IOHIDManagerRegisterDeviceRemovalCallback(mgr, device_removal_callback, NULL);
        IOHIDManagerRegisterInputValueCallback(mgr, input_value_callback, NULL);
        IOHIDManagerScheduleWithRunLoop(mgr, rl, kCFRunLoopDefaultMode);

        openRes = IOHIDManagerOpen(mgr, kIOHIDOptionsTypeNone);
    }

    if (mgr && openRes == kIOReturnSuccess) {
        CGEventMask mask = CGEventMaskBit(kCGEventLeftMouseDown)
                         | CGEventMaskBit(kCGEventLeftMouseUp)
                         | CGEventMaskBit(kCGEventRightMouseDown)
                         | CGEventMaskBit(kCGEventRightMouseUp);
        g_eventTap = CGEventTapCreate(
            kCGSessionEventTap,
            kCGHeadInsertEventTap,
            kCGEventTapOptionListenOnly,
            mask,
            cg_event_callback,
            NULL
        );
        if (g_eventTap) {
            g_eventTapSource = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, g_eventTap, 0);
            if (g_eventTapSource) {
                CFRunLoopAddSource(rl, g_eventTapSource, kCFRunLoopDefaultMode);
                CGEventTapEnable(g_eventTap, true);
            } else {
                CFMachPortInvalidate(g_eventTap);
                CFRelease(g_eventTap);
                g_eventTap = NULL;
            }
        }
    }

    pthread_mutex_lock(&g_mutex);
    g_manager = mgr;
    g_runLoop = rl;
    g_openStatus = (int)openRes;
    g_eventTapActive = (g_eventTap != NULL) ? 1 : 0;
    g_startupDone = 1;
    pthread_cond_broadcast(&g_cond);
    pthread_mutex_unlock(&g_mutex);

    if (mgr && openRes == kIOReturnSuccess) {
        CFRunLoopRun();
    }

    pthread_mutex_lock(&g_mutex);
    g_eventTapActive = 0;
    pthread_mutex_unlock(&g_mutex);

    if (g_eventTapSource) {
        CFRunLoopRemoveSource(rl, g_eventTapSource, kCFRunLoopDefaultMode);
        CFRelease(g_eventTapSource);
        g_eventTapSource = NULL;
    }
    if (g_eventTap) {
        CGEventTapEnable(g_eventTap, false);
        CFMachPortInvalidate(g_eventTap);
        CFRelease(g_eventTap);
        g_eventTap = NULL;
    }

    pthread_mutex_lock(&g_mutex);
    if (g_manager) {
        IOHIDManagerUnscheduleFromRunLoop(g_manager, rl, kCFRunLoopDefaultMode);
        IOHIDManagerClose(g_manager, kIOHIDOptionsTypeNone);
        CFRelease(g_manager);
        g_manager = NULL;
    }
    g_runLoop = NULL;
    pthread_mutex_unlock(&g_mutex);

    return NULL;
}

int dm_check_permission(void) {
    IOHIDAccessType access = IOHIDCheckAccess(kIOHIDRequestTypeListenEvent);
    return (access == kIOHIDAccessTypeGranted) ? 1 : 0;
}

int dm_request_permission(void) {
    return IOHIDRequestAccess(kIOHIDRequestTypeListenEvent) ? 1 : 0;
}

void dm_shutdown(void) {
    mt_stop();

    pthread_t threadToJoin;
    int shouldJoin = 0;

    pthread_mutex_lock(&g_mutex);
    if (g_threadRunning) {
        if (g_runLoop) {
            CFRunLoopStop(g_runLoop);
        }
        threadToJoin = g_thread;
        shouldJoin = 1;
        g_threadRunning = 0;
    }
    pthread_mutex_unlock(&g_mutex);

    if (shouldJoin) {
        pthread_join(threadToJoin, NULL);
    }

    pthread_mutex_lock(&g_mutex);
    memset(g_mice, 0, sizeof(g_mice));
    g_mouseCount = 0;
    g_nextDeviceId = 1;
    g_startupDone = 0;
    g_lastHidTrackpadLeftTime = -100.0;
    g_lastHidTrackpadRightTime = -100.0;
    g_extLeftBudget = 0;
    g_lastExtLeftTime = -100.0;
    g_extRightBudget = 0;
    g_lastExtRightTime = -100.0;
    g_eventTapActive = 0;
    pthread_mutex_unlock(&g_mutex);
}

int dm_init(void) {
    dm_shutdown();

    pthread_mutex_lock(&g_mutex);
    g_startupDone = 0;
    g_openStatus = (int)kIOReturnNotOpen;
    if (pthread_create(&g_thread, NULL, hid_thread_main, NULL) != 0) {
        pthread_mutex_unlock(&g_mutex);
        return 0;
    }
    g_threadRunning = 1;
    while (!g_startupDone) {
        pthread_cond_wait(&g_cond, &g_mutex);
    }
    int ok = (g_openStatus == (int)kIOReturnSuccess) ? 1 : 0;
    pthread_mutex_unlock(&g_mutex);

    if (!ok) {
        dm_shutdown();
        return 0;
    }

    mt_start();
    return 1;
}

int dm_get_open_status(void) {
    pthread_mutex_lock(&g_mutex);
    int status = g_openStatus;
    pthread_mutex_unlock(&g_mutex);
    return status;
}

int dm_get_device_count(void) {
    pthread_mutex_lock(&g_mutex);
    int count = g_mouseCount;
    pthread_mutex_unlock(&g_mutex);
    return count;
}

int dm_get_device_info(int index, int* outDeviceId, int* outConnected, char* outName, int nameBufSize) {
    pthread_mutex_lock(&g_mutex);
    if (index < 0 || index >= g_mouseCount) {
        pthread_mutex_unlock(&g_mutex);
        return 0;
    }
    MouseSlot* slot = &g_mice[index];
    if (outDeviceId) *outDeviceId = slot->deviceId;
    if (outConnected) *outConnected = slot->connected;
    if (outName && nameBufSize > 0) {
        snprintf(outName, (size_t)nameBufSize, "%s", slot->name);
    }
    pthread_mutex_unlock(&g_mutex);
    return 1;
}

int dm_poll_device_ex(int deviceId, double* outDx, double* outDy, int* outButtonMask, int* outLeftClicks, int* outRightClicks) {
    pthread_mutex_lock(&g_mutex);
    int idx = find_slot_by_id_locked(deviceId);
    if (idx < 0 || !g_mice[idx].connected) {
        if (outDx) *outDx = 0.0;
        if (outDy) *outDy = 0.0;
        if (outButtonMask) *outButtonMask = 0;
        if (outLeftClicks) *outLeftClicks = 0;
        if (outRightClicks) *outRightClicks = 0;
        pthread_mutex_unlock(&g_mutex);
        return 0;
    }

    MouseSlot* slot = &g_mice[idx];
    if (outDx) *outDx = slot->deltaX;
    if (outDy) *outDy = slot->deltaY;
    if (outButtonMask) *outButtonMask = slot->buttonMask;
    if (outLeftClicks) *outLeftClicks = slot->leftClicks;
    if (outRightClicks) *outRightClicks = slot->rightClicks;

    slot->deltaX = 0.0;
    slot->deltaY = 0.0;
    slot->leftClicks = 0;
    slot->rightClicks = 0;

    pthread_mutex_unlock(&g_mutex);
    return 1;
}

int dm_poll_device(int deviceId, double* outDx, double* outDy, int* outButtonMask, int* outLeftClicks) {
    int rightClicks = 0;
    int res = dm_poll_device_ex(deviceId, outDx, outDy, outButtonMask, outLeftClicks, &rightClicks);
    if (outLeftClicks) *outLeftClicks += rightClicks;
    return res;
}
