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
