// The announcer and referee speak with the iPhone's own voices (see Scripts/Game/Voice.cs).
#import <AVFoundation/AVFoundation.h>

static AVSpeechSynthesizer *synth;

extern "C" void pugnora_say(const char *line, float rate, float pitch, float volume, int interrupt) {
    if (!synth) synth = [[AVSpeechSynthesizer alloc] init];
    if (interrupt && synth.isSpeaking) [synth stopSpeakingAtBoundary:AVSpeechBoundaryImmediate];
    AVSpeechUtterance *u = [AVSpeechUtterance speechUtteranceWithString:[NSString stringWithUTF8String:line]];
    u.voice = [AVSpeechSynthesisVoice voiceWithLanguage:@"en-GB"];   // nil, so the default voice, where there is none
    u.rate = AVSpeechUtteranceDefaultSpeechRate * rate;
    u.pitchMultiplier = pitch;
    u.volume = volume;
    [synth speakUtterance:u];
    NSLog(@"VOICE said: %@", u.speechString);
}

extern "C" void pugnora_hush() { [synth stopSpeakingAtBoundary:AVSpeechBoundaryImmediate]; }
