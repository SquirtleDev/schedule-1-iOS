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
static unsigned generation;
extern "C" void DevicePulse(float amplitude,int triggers,int haptic) {
    if (haptic) {
        UIImpactFeedbackGenerator *tap=[[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
        [tap impactOccurredWithIntensity:amplitude];
#if !__has_feature(objc_arc)
        [tap release];
#endif
    }
    if (!triggers) return;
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
}
