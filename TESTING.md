# Pugnora: how to test it

## Run it
- **Android:** install `game/Builds/Pugnora.apk` (drag it onto an emulator, or `adb install -r game/Builds/Pugnora.apk` with a phone in USB debugging).
- **iPhone:** open `game/Builds/iOS/Unity-iPhone.xcodeproj`, pick your team under Signing, choose your phone, press Run. (Checked: compiles for device and runs in the iOS Simulator; not yet tried on a physical iPhone.)
- **Editor:** Unity Hub > Add > `pugnora/game` (6000.4.11f1), press Play.
- **Rebuild:** menu `Pugnora > Build Android APK` or `Build iOS Xcode project`.

## How to fight
- **Move:** drag your left thumb anywhere on the left side.
- **Punch:** tap the opponent where you want to hit (head or body). Swipe sideways = hook, up = uppercut, down = duck.
- **Defend:** hold GUARD, or tap DODGE / DUCK. A ring closing on the red glove means a punch is coming and says what to do.
- **Clinch:** chest to chest, a CLINCH button appears. Holding on clears your head until the referee pulls you apart. You can do it again after 10 seconds.
- **Knockdowns:** tap fast to get up. The referee counts; in third person the camera stays on whoever is down until they stand, and in first person you watch your own count from the canvas, with your eyes on the referee.
- Pause and camera buttons are top right. Settings has two other control schemes and punch warnings on/off. Tactical holds your guard up for you, so it is much easier than Swipe.

## Desktop keys
WASD move, J jab, K cross, H left hook, L right hook, I uppercut (hold Shift for body), Space guard (hold), Q/E dodge, C duck, F clinch, V camera.

## What to check (tell me what feels wrong)
- **Movement:** can you get in, out and around? Does the opponent move enough? Do walking, punching, falling and getting up look human?
- **Referee and clinch:** does he stay out of your way? Do the hold and the break look right, in both camera views?
- **Speed:** pick a fast and a slow fighter in Exhibition. Can you feel the difference, and tire and see the hands slow?
- **Punching:** do punches land where you tapped? Any that should have landed say OUT OF RANGE?
- **Defence:** can you block and dodge by reading the ring? Too easy, too hard?
- **Screens:** fighter select (faces, ratings, stats), bars, buttons.
- **Adaptive opponent:** lose a few and win a few in Exhibition; does the level follow you?
- **Career:** create a fighter (men and women), camp, amateur bouts, turn pro, climb to a title shot, shop (level locks), rankings, manager, move weight class, retire (from 28) to an heir or coach. Close and reopen: it autosaves.
- **Performance:** frame rate, heat and sound on a real phone (not yet tried on any physical phone).

## Not in this build yet
Real-money gem packs and rewarded ads (need store products, an AdMob account and a receipt-checking server); online play; recorded sound and motion-captured animation.

## Automated checks (run headless)
```
U=/Applications/Unity/Hub/Editor/6000.4.11f1/Unity.app/Contents/MacOS/Unity
$U -batchmode -nographics -projectPath game -runTests -testPlatform EditMode -testResults /tmp/e.xml
$U -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults /tmp/p.xml
```
Screenshots: set `PUGNORA_SHOTS=/some/dir` and run the PlayMode tests without `-nographics`.
