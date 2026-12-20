#import <GameController/GameController.h>

// Called on Unity's main thread. Controllers without a light need no changes.
extern "C" void DeviceControllerLight(int phase)
{
    for (GCController *controller in GCController.controllers) {
        GCDeviceLight *light = controller.light;
        if (!light) continue;
        GCColor *color = [[GCColor alloc] initWithRed:phase == 1 ? 1.f : 0.f
                                                green:phase == 0 ? 1.f : 0.f
                                                 blue:phase == 2 ? 1.f : 0.f];
        light.color = color;
#if !__has_feature(objc_arc)
        [color release];
#endif
    }
}

#import <UIKit/UIKit.h>
extern "C" int DeviceThermal() { return (int)NSProcessInfo.processInfo.thermalState; }
extern "C" int DevicePixels(int horizontal) {
    CGSize size=UIScreen.mainScreen.nativeBounds.size;
    return horizontal ? MAX(size.width,size.height) : MIN(size.width,size.height);
}
extern "C" long long DeviceSpace() {
    NSDictionary *attrs=[[NSFileManager defaultManager] attributesOfFileSystemForPath:NSHomeDirectory() error:nil];
    return attrs ? [attrs[NSFileSystemFreeSize] longLongValue] : -1;
}
extern "C" float DeviceBattery(int pad) {
    if (pad) {
        GCDeviceBattery *battery=(GCController.current ?: GCController.controllers.firstObject).battery;
        return battery ? battery.batteryLevel : -1;
    }
    UIDevice.currentDevice.batteryMonitoringEnabled=YES;
    return UIDevice.currentDevice.batteryLevel;
}
#import <CoreHaptics/CoreHaptics.h>
#import <objc/runtime.h>

// Tie the engine lifetime to its controller, including reconnects.
static char engineKey;
static bool ControllerTap(GCController *pad, float strength) {
    if (!pad.haptics) return false;
    CHHapticEngine *engine=objc_getAssociatedObject(pad,&engineKey);
    if (!engine) {
        engine=[pad.haptics createEngineWithLocality:GCHapticsLocalityDefault];
        if (!engine) return false;
        engine.autoShutdownEnabled=YES;
        objc_setAssociatedObject(pad,&engineKey,engine,OBJC_ASSOCIATION_RETAIN_NONATOMIC);
    }
    if (![engine startAndReturnError:nullptr]) return false;
    CHHapticEventParameter *power=[[CHHapticEventParameter alloc]
        initWithParameterID:CHHapticEventParameterIDHapticIntensity value:strength];
    CHHapticEventParameter *edge=[[CHHapticEventParameter alloc]
        initWithParameterID:CHHapticEventParameterIDHapticSharpness value:strength>.35f?.72f:.23f];
    CHHapticEvent *event=[[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticTransient
        parameters:@[power,edge] relativeTime:0];
    CHHapticPattern *pattern=[[CHHapticPattern alloc] initWithEvents:@[event] parameters:@[] error:nullptr];
    id<CHHapticPatternPlayer> player=pattern?[engine createPlayerWithPattern:pattern error:nullptr]:nil;
    bool started=[player startAtTime:CHHapticTimeImmediate error:nullptr];
#if !__has_feature(objc_arc)
    [pattern release]; [event release]; [edge release]; [power release];
#endif
    return started;
}
static unsigned generation;
extern "C" int DevicePulse(float amplitude,int triggers,int haptic) {
    bool played=false;
    if (haptic) {
        static UIImpactFeedbackGenerator *soft=[[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleSoft];
        static UIImpactFeedbackGenerator *firm=[[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
        static UIImpactFeedbackGenerator *heavy=[[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
        UIImpactFeedbackGenerator *tap=amplitude>=.999f?heavy:(amplitude<.35f?soft:firm);
        [tap impactOccurredWithIntensity:amplitude];
        for (GCController *pad in GCController.controllers)
            if (ControllerTap(pad,amplitude)) played=true;
    }
    if (!triggers) return played;
    unsigned token=++generation;
    for (GCController *pad in GCController.controllers) {
        if (![pad.extendedGamepad isKindOfClass:GCDualSenseGamepad.class]) continue;
        GCDualSenseGamepad *dual=(GCDualSenseGamepad *)pad.extendedGamepad;
        [dual.rightTrigger setModeVibrationWithStartPosition:0.03f amplitude:amplitude frequency:0.48f];
        if (triggers==2) [dual.leftTrigger setModeVibrationWithStartPosition:0.03f amplitude:amplitude frequency:0.65f];
        else [dual.leftTrigger setModeOff];
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW,160*NSEC_PER_MSEC),dispatch_get_main_queue(),^{
            if (generation!=token) return;
            [dual.leftTrigger setModeOff];
            [dual.rightTrigger setModeOff];
        });
    }
    return played;
}

#import <mach/mach.h>
extern "C" int64_t DeviceFootprint() {
    task_vm_info_data_t vm = {};
    mach_msg_type_number_t count = TASK_VM_INFO_COUNT;
    if (task_info(mach_task_self(), TASK_VM_INFO, (task_info_t)&vm, &count) != KERN_SUCCESS ||
        count < TASK_VM_INFO_REV1_COUNT) return -1;
    return (int64_t)vm.phys_footprint;
}
