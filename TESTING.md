# Pugnora: how to test it

## Run it
- **Android:** install `game/Builds/Pugnora.apk` (drag it onto an emulator, or `adb install -r game/Builds/Pugnora.apk` with a phone in USB debugging).
- **iPhone:** open `game/Builds/iOS/Unity-iPhone.xcodeproj`, pick your team under Signing, choose your phone, press Run. (Checked: compiles for device and runs in the iOS Simulator; not yet tried on a physical iPhone.)
- **Editor:** Unity Hub > Add > `pugnora/game` (6000.4.11f1), press Play.
- **Rebuild:** menu `Pugnora > Build Android APK` or `Build iOS Xcode project`.

## Desktop keys
J jab, K cross, H left hook, L right hook, I uppercut, Space guard (hold), A/D slip, W/S step in/out, C clinch, V camera. Mouse also works with the on-screen schemes.

## What to check (tell me what feels wrong)
- **Controls** (Settings): Swipe (default), Buttons, Tactical. Which feels best?
- **Fight feel:** can you defend by timing? Try a late guard (parry), slips, BODY aim, the corner between rounds, mashing to get up. Too easy, too hard?
- **Adaptive opponent:** lose a few and win a few in Exhibition; does the level follow you?
- **Cameras:** 3rd and 1st person, including when you are knocked down.
- **Career:** create a fighter (men and women), camp, amateur bouts, turn pro, climb to a title shot, shop (level locks), rankings, manager, move weight class, retire (from 28) to an heir or coach. Close and reopen: it autosaves.
- **Performance:** frame rate, heat, sound on a real phone (only checked on an emulator so far).

## Not in this build yet
Real-money gem packs and rewarded ads (need store products, an AdMob account and a receipt-checking server); online play; recorded sound and motion-captured animation.

## Automated checks (run headless)
```
U=/Applications/Unity/Hub/Editor/6000.4.11f1/Unity.app/Contents/MacOS/Unity
$U -batchmode -nographics -projectPath game -runTests -testPlatform EditMode -testResults /tmp/e.xml
$U -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults /tmp/p.xml
```
Screenshots: set `PUGNORA_SHOTS=/some/dir` and run the PlayMode tests without `-nographics`.
