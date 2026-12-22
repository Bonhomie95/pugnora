// Taps of the Taptic Engine for punches and knockdowns (see Scripts/Game/Haptic.cs).
#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator *taps[3];

extern "C" void pugnora_tap(int strength) {
    if (strength < 0 || strength > 2) return;
    if (!taps[strength]) taps[strength] = [[UIImpactFeedbackGenerator alloc] initWithStyle:
        strength == 0 ? UIImpactFeedbackStyleLight : strength == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy];
    [taps[strength] impactOccurred];
}
