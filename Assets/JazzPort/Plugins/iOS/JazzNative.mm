// Controllers (GameController), vibration (Core Haptics on the phone itself) and sound with the silent switch on.
#import <AVFoundation/AVFoundation.h>
#import <CoreHaptics/CoreHaptics.h>
#import <Foundation/Foundation.h>
#import <GameController/GameController.h>

static GCController *slots[4];

static void Attach(GCController *c) {
    if (!c.extendedGamepad) return;
    for (int i = 0; i < 4; i++) if (slots[i] == c) return;
    for (int i = 0; i < 4; i++) if (!slots[i]) {
        slots[i] = c;
        c.playerIndex = (GCControllerPlayerIndex)i;
        // keep the Menu, Options and Home presses for the game
        GCExtendedGamepad *g = c.extendedGamepad;
        if (@available(iOS 14.0, *)) {
            g.buttonMenu.preferredSystemGestureState = GCSystemGestureStateDisabled;
            g.buttonOptions.preferredSystemGestureState = GCSystemGestureStateDisabled;
        }
        NSLog(@"[JazzPort] controller %d: %@", i + 1, c.vendorName);
        return;
    }
}

extern "C" void JazzPad_Start(void) {
    static bool done = false;
    if (done) return;
    done = true;
    NSNotificationCenter *n = NSNotificationCenter.defaultCenter;
    [n addObserverForName:GCControllerDidConnectNotification object:nil queue:NSOperationQueue.mainQueue usingBlock:^(NSNotification *x) { Attach(x.object); }];
    [n addObserverForName:GCControllerDidDisconnectNotification object:nil queue:NSOperationQueue.mainQueue usingBlock:^(NSNotification *x) {
        for (int i = 0; i < 4; i++) if (slots[i] == x.object) slots[i] = nil;
    }];
    for (GCController *c in GCController.controllers) Attach(c);
}

// Buttons as bits in Windows Xbox order, d-pad from bit 10. -1 when the slot is empty.
extern "C" int JazzPad_Read(int slot, float *f) {
    GCController *c = slot >= 0 && slot < 4 ? slots[slot] : nil;
    GCExtendedGamepad *g = c.extendedGamepad;
    if (!g) return -1;
    f[0] = g.leftThumbstick.xAxis.value; f[1] = g.leftThumbstick.yAxis.value;
    f[2] = g.rightThumbstick.xAxis.value; f[3] = g.rightThumbstick.yAxis.value;
    f[4] = g.leftTrigger.value; f[5] = g.rightTrigger.value;
    int b = 0;
    GCControllerButtonInput *order[] = { g.buttonA, g.buttonB, g.buttonX, g.buttonY, g.leftShoulder, g.rightShoulder, g.buttonOptions, g.buttonMenu,
        g.leftThumbstickButton, g.rightThumbstickButton, g.dpad.up, g.dpad.down, g.dpad.left, g.dpad.right };
    for (int i = 0; i < 14; i++) if (order[i] && order[i].pressed) b |= 1 << i;
    return b;
}

static CHHapticEngine *engine;
static id<CHHapticAdvancedPatternPlayer> player;
static bool playing, running;

static bool Prepare(void) {
    if (!CHHapticEngine.capabilitiesForHardware.supportsHaptics) return false;
    NSError *e = nil;
    if (!engine) {
        engine = [[CHHapticEngine alloc] initAndReturnError:&e];
        if (!engine) { NSLog(@"[JazzPort] haptics: %@", e); return false; }
        engine.playsHapticsOnly = YES; // leaves the game's sound alone
        engine.autoShutdownEnabled = YES;
        engine.stoppedHandler = ^(CHHapticEngineStoppedReason r) { dispatch_async(dispatch_get_main_queue(), ^{ running = playing = false; }); };
        engine.resetHandler = ^{ dispatch_async(dispatch_get_main_queue(), ^{ player = nil; running = playing = false; }); };
    }
    if (!running) {
        if (![engine startAndReturnError:&e]) { NSLog(@"[JazzPort] haptics start: %@", e); return false; }
        running = true;
    }
    if (!player) {
        CHHapticEventParameter *i = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:1];
        CHHapticEventParameter *s = [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:0.5];
        CHHapticEvent *ev = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous parameters:@[ i, s ] relativeTime:0 duration:30];
        CHHapticPattern *p = [[CHHapticPattern alloc] initWithEvents:@[ ev ] parameters:@[] error:&e];
        player = p ? [engine createAdvancedPlayerWithPattern:p error:&e] : nil;
        if (!player) { NSLog(@"[JazzPort] haptics player: %@", e); return false; }
        player.loopEnabled = YES;
    }
    return true;
}

// large = the slow heavy motor, small = the fast light one, both 0..1
extern "C" void JazzHaptic_Set(float large, float small) {
    NSError *e = nil;
    float level = fminf(1, fmaxf(large, small * 0.7f));
    if (level < 0.02f) {
        if (playing) [player stopAtTime:CHHapticTimeImmediate error:&e];
        playing = false;
        return;
    }
    if (!Prepare()) return;
    float sharp = small / (large + small); // 0 dull .. 1 buzzy; the control is an offset around the pattern's 0.5
    CHHapticDynamicParameter *i = [[CHHapticDynamicParameter alloc] initWithParameterID:CHHapticDynamicParameterIDHapticIntensityControl value:level relativeTime:0];
    CHHapticDynamicParameter *s = [[CHHapticDynamicParameter alloc] initWithParameterID:CHHapticDynamicParameterIDHapticSharpnessControl value:sharp - 0.5f relativeTime:0];
    if (!playing) playing = [player startAtTime:CHHapticTimeImmediate error:&e];
    [player sendParameters:@[ i, s ] atTime:CHHapticTimeImmediate error:&e];
    if (e) NSLog(@"[JazzPort] haptics set: %@", e);
}

extern "C" void JazzAudio_Playback(void) {
    AVAudioSession *a = AVAudioSession.sharedInstance;
    if ([a.category isEqualToString:AVAudioSessionCategoryPlayback]) return;
    NSError *e = nil;
    if (![a setCategory:AVAudioSessionCategoryPlayback error:&e] || ![a setActive:YES error:&e]) NSLog(@"[JazzPort] audio session: %@", e);
}
