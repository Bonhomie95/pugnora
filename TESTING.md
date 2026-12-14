# Pugnora: how to test it

## Run it
1. Unity Hub > Add > `pugnora/game` > open with 6000.4.11f1. Press Play (any scene; the game builds itself at startup).
2. Or build to a phone: menu `Pugnora > Build Android APK` (output `game/Builds/Pugnora.apk`) or `Pugnora > Build iOS Xcode project`.

## Desktop keys
J jab, K cross, H left hook, L right hook, I uppercut, Space guard (hold), A/D slip, W/S step in/out, C clinch, V camera. Mouse also works with the on-screen schemes.

## What to check (tell me what feels wrong)
- Controls: Swipe (right = punches, left = guard/slip/step), Buttons, Tactical. Is any scheme hard to use one-handed?
- Fight feel: do punches telegraph fairly? Can you defend by timing? Are knockdowns too frequent or too rare? Is the AI too passive or too brutal at low/high opponent level?
- Cameras: 3rd and 1st person (V key or the button), including during knockdowns.
- Career: create fighter (men/women, look), train 3x, rest, fight, win/lose, buy shop items (try an item above your level), title shot at rank 3, retire (age 33+), close and reopen the game (autosave).
- Performance: frame rate on your phone, heat, audio crackle.

## Automated checks (run headless)
```
U=/Applications/Unity/Hub/Editor/6000.4.11f1/Unity.app/Contents/MacOS/Unity
$U -batchmode -nographics -projectPath game -runTests -testPlatform EditMode -testResults /tmp/e.xml
$U -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults /tmp/p.xml
```
Screenshots: set `PUGNORA_SHOTS=/some/dir` and run the PlayMode tests without `-nographics`.
