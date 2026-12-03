#import <AppKit/AppKit.h>
#import <AVFoundation/AVFoundation.h>
#import <fcntl.h>
#import <signal.h>
#import <sys/file.h>
#import <unistd.h>

@interface CameraSession : NSObject
@property NSString *folder;
@property NSDictionary *config;
@property NSArray *devices;
@property NSTask *bridge;
@end

@implementation CameraSession
- (NSString *)path:(NSString *)name
{
    return [self.folder stringByAppendingPathComponent:name];
}

- (void)publish:(NSString *)state detail:(NSString *)detail
{
    NSDictionary *status = @{@"state": state, @"detail": detail, @"devices": self.devices ?: @[]};
    NSData *data = [NSJSONSerialization dataWithJSONObject:status options:0 error:nil];
    [data writeToFile:[self path:@"status.json"] atomically:YES];
}

- (BOOL)stopping
{
    pid_t owner = [self.config[@"ownerPid"] intValue];
    return [[NSFileManager defaultManager] fileExistsAtPath:[self path:@"stop"]]
        || (owner > 0 && kill(owner, 0) != 0 && errno == ESRCH);
}

- (void)waitBriefly
{
    [[NSRunLoop currentRunLoop] runUntilDate:[NSDate dateWithTimeIntervalSinceNow:.1]];
}

- (NSArray<AVCaptureDevice *> *)videoDevices
{
    // Match OpenCV 4.14 CAP_AVFOUNDATION's video + muxed list and unique-ID ordering.
    NSArray *video = [AVCaptureDevice devicesWithMediaType:AVMediaTypeVideo];
    NSArray *muxed = [AVCaptureDevice devicesWithMediaType:AVMediaTypeMuxed];
    return [[video arrayByAddingObjectsFromArray:muxed] sortedArrayUsingComparator:
        ^NSComparisonResult(AVCaptureDevice *first, AVCaptureDevice *second) {
            return [first.uniqueID compare:second.uniqueID];
        }];
}

- (void)run
{
    AVAuthorizationStatus access = [AVCaptureDevice authorizationStatusForMediaType:AVMediaTypeVideo];
    if ([self.config[@"probeOnly"] boolValue]) {
        self.bridge = [NSTask new];
        self.bridge.executableURL = [NSURL fileURLWithPath:self.config[@"python"]];
        self.bridge.currentDirectoryURL = [NSURL fileURLWithPath:self.config[@"tracking"]];
        self.bridge.arguments = @[@"-u", @"bridge.py", @"--authorization-status"];
        NSPipe *result = [NSPipe pipe];
        self.bridge.standardOutput = result;
        if ([self.bridge launchAndReturnError:nil]) {
            NSData *data = [result.fileHandleForReading readDataToEndOfFile];
            [self.bridge waitUntilExit];
            NSString *child = [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
            [self publish:@"probe" detail:[NSString stringWithFormat:@"helper=%ld python=%@",
                (long)access, [child stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet]]];
        } else [self publish:@"failed" detail:@"Could not launch the Python authorization probe."];
        return;
    }
    if (access == AVAuthorizationStatusNotDetermined) {
        [self publish:@"permission" detail:@"Choose Allow in the macOS prompt for DigiPhant Camera."];
        dispatch_semaphore_t reply = dispatch_semaphore_create(0);
        __block BOOL granted = NO;
        [AVCaptureDevice requestAccessForMediaType:AVMediaTypeVideo completionHandler:^(BOOL allowed) {
            granted = allowed;
            dispatch_semaphore_signal(reply);
        }];
        while (dispatch_semaphore_wait(reply, DISPATCH_TIME_NOW) != 0 && ![self stopping]) [self waitBriefly];
        if ([self stopping]) return;
        access = granted ? AVAuthorizationStatusAuthorized
            : [AVCaptureDevice authorizationStatusForMediaType:AVMediaTypeVideo];
    }
    if (access != AVAuthorizationStatusAuthorized) {
        NSString *detail = access == AVAuthorizationStatusRestricted
            ? @"Camera access is restricted by Screen Time or device management."
            : @"Allow DigiPhant Camera in Privacy & Security → Camera, then click Retry. If the app is absent, close Unity and retry from the editor.";
        [self publish:@"denied" detail:detail];
        return;
    }

    NSArray<AVCaptureDevice *> *devices = [self videoDevices];
    NSMutableArray *choices = [NSMutableArray array];
    NSInteger fallback = NSNotFound, builtIn = NSNotFound, requested = NSNotFound;
    NSString *selection = self.config[@"device"] ?: @"";
    for (NSUInteger i = 0; i < devices.count; i++) {
        AVCaptureDevice *device = devices[i];
        if (!device.connected) continue;
        [choices addObject:@{@"id": device.uniqueID, @"name": device.localizedName}];
        if (fallback == NSNotFound) fallback = i;
        if (builtIn == NSNotFound && ([device.deviceType isEqual:AVCaptureDeviceTypeBuiltInWideAngleCamera]
            || [device.localizedName localizedCaseInsensitiveContainsString:@"FaceTime"])) builtIn = i;
        if ([device.uniqueID isEqualToString:selection]) requested = i;
    }
    self.devices = choices;
    if (fallback == NSNotFound) {
        [self publish:@"failed" detail:@"No camera was found. Connect a camera and click Retry."];
        return;
    }
    if (selection.length && requested == NSNotFound) {
        [self publish:@"failed" detail:@"The selected camera was disconnected. Choose another camera and reconnect."];
        return;
    }
    if ([self stopping]) return;

    NSInteger index = requested != NSNotFound ? requested : builtIn != NSNotFound ? builtIn : fallback;
    [self publish:@"connecting" detail:[NSString stringWithFormat:@"Waiting for frames from %@…", devices[index].localizedName]];
    NSString *outputPath = [self path:@"bridge.log"];
    [[NSFileManager defaultManager] createFileAtPath:outputPath contents:nil attributes:nil];
    NSFileHandle *output = [NSFileHandle fileHandleForWritingAtPath:outputPath];
    self.bridge = [NSTask new];
    self.bridge.executableURL = [NSURL fileURLWithPath:self.config[@"python"]];
    self.bridge.currentDirectoryURL = [NSURL fileURLWithPath:self.config[@"tracking"]];
    self.bridge.standardOutput = output;
    self.bridge.standardError = output;
    self.bridge.arguments = @[@"-u", @"bridge.py", @"--no-window", @"--people",
        [self.config[@"people"] stringValue], @"--camera", [@(index) stringValue],
        @"--port", [self.config[@"port"] stringValue], @"--session", self.folder.lastPathComponent];
    NSError *error = nil;
    if (![self.bridge launchAndReturnError:&error]) {
        [self publish:@"failed" detail:[@"Could not launch tracking: " stringByAppendingString:error.localizedDescription]];
        return;
    }

    while (self.bridge.running && ![self stopping]) [self waitBriefly];
    if ([self stopping]) {
        if (self.bridge.running) [self.bridge terminate];
        for (int i = 0; i < 20 && self.bridge.running; i++) [self waitBriefly];
        if (self.bridge.running) kill(self.bridge.processIdentifier, SIGKILL);
        [self.bridge waitUntilExit];
        return;
    }
    NSString *log = [NSString stringWithContentsOfFile:outputPath encoding:NSUTF8StringEncoding error:nil] ?: @"";
    NSString *detail = @"The camera bridge stopped. Close other camera apps or choose another device, then Retry.";
    if ([log containsString:@"Another camera bridge"])
        detail = @"Another tracking bridge owns the UDP port. Stop it, then Retry.";
    else if ([log containsString:@"not authorized"] || [log containsString:@"access has been denied"])
        detail = @"Python capture was refused by macOS after authorization. See the session log and Camera settings.";
    [self publish:@"failed" detail:detail];
}
@end

int main(int argc, const char *argv[])
{
    @autoreleasepool {
        if (argc != 2) return 2;
        [NSApplication sharedApplication];
        CameraSession *session = [CameraSession new];
        session.folder = [NSString stringWithUTF8String:argv[1]];
        NSData *data = [NSData dataWithContentsOfFile:[session path:@"config.json"]];
        session.config = data ? [NSJSONSerialization JSONObjectWithData:data options:0 error:nil] : nil;
        if (![session.config isKindOfClass:NSDictionary.class]) return 2;

        NSString *lockPath = [[session.folder stringByDeletingLastPathComponent] stringByAppendingPathComponent:@"capture.lock"];
        int lock = open(lockPath.fileSystemRepresentation, O_CREAT | O_RDWR | O_CLOEXEC, 0600);
        BOOL acquired = NO;
        for (int i = 0; lock >= 0 && i < 40 && ![session stopping]; i++) {
            if (flock(lock, LOCK_EX | LOCK_NB) == 0) { acquired = YES; break; }
            [session waitBriefly];
        }
        if (acquired && ![session stopping]) [session run];
        else if (![session stopping]) [session publish:@"failed" detail:@"Another DigiPhant Camera session is still running. Wait briefly and Retry."];
        if (lock >= 0) close(lock);
        [@"" writeToFile:[session path:@"done"] atomically:YES encoding:NSUTF8StringEncoding error:nil];
    }
    return 0;
}
