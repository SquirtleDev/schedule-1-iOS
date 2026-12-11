#import <UIKit/UIKit.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>

extern "C" UIViewController *UnityGetGLViewController(void);
using Completion = void (*)(int, const char *);

@interface ScheduleDocumentPickerDelegate : NSObject <UIDocumentPickerDelegate, UIAdaptivePresentationControllerDelegate>
@property(nonatomic, assign) Completion completion;
- (void)finish:(int)result path:(NSString *)path;
@end

static ScheduleDocumentPickerDelegate *activePicker;

@implementation ScheduleDocumentPickerDelegate

- (void)finish:(int)result path:(NSString *)path
{
    if (activePicker != self)
        return;
    Completion callback = self.completion;
    activePicker = nil;
    callback(result, path.UTF8String);
#if !__has_feature(objc_arc)
    [self release];
#endif
}

- (void)documentPicker:(UIDocumentPickerViewController *)controller didPickDocumentsAtURLs:(NSArray<NSURL *> *)urls
{
    NSURL *url = urls.firstObject;
    [self finish:url.isFileURL ? 1 : -1 path:url.path];
}

- (void)documentPickerWasCancelled:(UIDocumentPickerViewController *)controller
{
    [self finish:0 path:nil];
}

- (void)presentationControllerDidDismiss:(UIPresentationController *)controller
{
    [self finish:0 path:nil];
}

@end

extern "C" int ScheduleDocumentPicker(const char *exportPath, Completion completion)
{
    if (!NSThread.isMainThread || activePicker || !completion)
        return 0;
    UIViewController *presenter = UnityGetGLViewController();
    if (!presenter.viewIfLoaded.window || presenter.presentedViewController)
        return 0;

    UIDocumentPickerViewController *controller;
    if (exportPath)
    {
        NSString *path = [NSString stringWithUTF8String:exportPath];
        if (!path || ![[NSFileManager defaultManager] fileExistsAtPath:path])
            return 0;
        NSURL *archive = [NSURL fileURLWithPath:path isDirectory:NO];
        controller = [[UIDocumentPickerViewController alloc] initForExportingURLs:@[archive] asCopy:YES];
    }
    else
    {
        controller = [[UIDocumentPickerViewController alloc] initForOpeningContentTypes:@[UTTypeZIP] asCopy:YES];
        controller.allowsMultipleSelection = NO;
    }
    activePicker = [ScheduleDocumentPickerDelegate new];
    activePicker.completion = completion;
    controller.delegate = activePicker;
    controller.presentationController.delegate = activePicker;
    [presenter presentViewController:controller animated:YES completion:nil];
#if !__has_feature(objc_arc)
    [controller release];
#endif
    return 1;
}
