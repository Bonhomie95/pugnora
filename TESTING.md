# Pugnora: how to test it

## Run it
- **Android:** install `game/Builds/Pugnora.apk` (drag it onto an emulator, or `adb install -r game/Builds/Pugnora.apk` with a phone in USB debugging).
- **iPhone** — Open the new export at `game/Builds/iOS-Club/Unity-iPhone.xcodeproj`, pick your team under Signing, choose your phone and press Run. A fresh export through the Unity menu uses `game/Builds/iOS` by default. The updated build still needs physical device testing.
- **Editor:** Unity Hub > Add > `pugnora/game` (6000.4.11f1), press Play.
- **Rebuild:** menu `Pugnora > Build Android APK` or `Build iOS Xcode project`.
- **Store builds:** `tools/release/build.sh ios <build number>` uploads to TestFlight, `tools/release/build.sh android <build number>` makes the Play bundle. See the top of that file.

## New since the last round of testing

- **Home screen.** Rebuilt. The game's badge and name are top left, your coins and the settings gear top right, the Boxing Club bottom left and Rewards bottom right. The seven ways to play stand round a lazy Susan in the middle, with your two boxers looking on from either side.
  - *Turn it:* drag the table left or right and let go; it carries on with the speed you gave it and always stops with one tile in front. A short pull moves it one place. The arrows at its ends move it one place too, and tapping any tile brings that tile round to the front.
  - *Go in:* the big gold button names what the front tile does (CONTINUE CAREER, FIGHT NOW, PICK THE BOXERS and so on); tapping the front tile does the same. The headline above the table describes the way to play that is in front.
  - Each tile carries a live line: your career rank or amateur record, the coins a quick fight pays, cups won, whether today's challenge bonus is still there. The Career tile shows your boxer's face once you have a career.
  - The table is found where you left it. It clicks as each place passes the front (and taps the hand, with Vibration on). With **Menu motion: Reduced** (Settings → Display) it moves without the glide.
  - Check: nothing covers the two faces, the table follows your finger without lag, and every tile is readable when it is in front or beside the front.
- **Menus.** Every page now wears the home screen's top bar: a back arrow top left (where the home has its badge), the page's sign and name beside it, and your coins top right on the pages that deal in coins. The arrow leads one step back, and the back button on Android does exactly the same on every page.
  - *Settings* has three sections down the left. **Fight**: controls, opponent, vibration, punch warnings, coach stoppage, the tutorial. **Display**: camera, fight HUD, captions, graphics, menu motion. **Sound**: the six volumes, commentary on or muted, announcements, and a test line. Each row is a name, a line about it and its control. Deleting the career is at the foot of the left column and still takes two taps.
  - *Tournaments* shows the Knockout Cup's draw (two semifinals and the cup) and the two corners of a Rivalry Cup. *1 v 1* shows the two corners either side of the room card; the other corner stays blank until the two phones have met. In career, the *Fight* tab is three cards (with how many amateur wins are left before you can turn professional), the *Shop* is a shelf of tiles, each with the sign of what it is, what it adds, its price and the level that unlocks it (two pages on a squarer screen), and the *Life* tab is two panels.
  - Check: no page still has a BACK or MENU button at the bottom left, nothing in a top bar overlaps, and each Settings section fits without scrolling.
- **Welcome.** After the engine's logo comes the game's own picture with the name under the boxers. Tap anywhere to start.
- **After the bell.** A knockout or stoppage is shown again in slow motion before anything else. Tap to skip it. The result page then puts the winner on the left with VICTORY, DEFEAT or DRAW and how it ended, the referee at their side holding their arm up (he walks over from wherever the fight ended; after a replay he is already there), and on the right the fight's numbers, the judges' cards, the key moments, the purse and today's missions. **Watch highlights** plays up to three moments in the order they happened: knockdowns are always kept, then the biggest punches and any showboating. Tap one line under Key moments to see that one alone. A quick fight or a spar offers **Fight again**.
  - Check: the replay is never filmed from behind the referee, the winner is never hidden behind the loser or the referee, and the numbers match the fight you had.
  - After a loss the corner gives one line of advice. After a win there is a line of praise if it was earned.
- **Showboating.** The TAUNT button is top left (T on a keyboard), in both camera views. It drops your hands for a moment. Carry it off and you get your breath back, the next punch within six seconds hits harder, the crowd and the judges notice, and your opponent comes after you. Get hit while doing it and the punch counts half as much again. It needs ten seconds between tries and cannot be used on a boxer who is down.
- **Quick steps.** Flick the left thumb, down and off again, to hop a step that way: in, out, or round them. Holding the thumb down walks as before. Steps follow the boxer's style: boxers step further and more often, punchers plant their feet, swarmers close in.
- **Frames.** Every boxer has a height, reach and weight, shown on the fighter cards. A longer reach lands from further out, and loses its snap when crowded. The taller boxer's straight punches to the head land harder; the shorter one hits harder to the body and with the uppercut; a thick-set boxer is a little harder to daze. Pick two very different ones in Exhibition and look at them side by side.
- **Crowd and commentary.** The crowd has voices and reacts to knockdowns, big punches and showboating. **Settings → Sound** has **Commentary: Muted / On**; the referee, the announcer and your coach still speak when it is muted.
- **Rewards** (bottom right of the home screen; it glows and shows a red count when something is waiting).
  - *Fight Week:* one step a day for seven days, coins and packs, with a streak count. A missed day uses one of two freezes instead of ending the streak.
  - *Today's missions:* three a day. Collect each for coins; collect all three for a pack.
  - *Packs:* one free a day and up to three a day for 300 coins. A pack for watching an advert, every four hours, appears once adverts are in the build. **Odds** shows the chances. **Album** shows what you have of the 24 kit pieces and legends. Legends you own appear in the Exhibition roster.
  - Packs cannot be bought with money, and the coins that buy them cannot be bought either.
- **First fights.** With the level on Adaptive, a new player's first two opponents are slower and hit less hard.
- **Career gym.** Between drills your boxer turns from the bag to face you, so the face you chose is in view; press TRAIN and they square up to the bag again.
- **Names.** A division no longer fills up with one family: no surname appears more than twice among its boxers, and the best keep the names they had. This applies to a new career; one already saved keeps its old table.
- **The bell.** At the end of a round only the corner's title shows; END OF ROUND no longer sits under it.
- **On the ropes.** With the boxers near the ropes the camera backs out of the ring. The ropes on its side now step aside, so nothing crosses the boxers or the controls, and they come back when the fight returns to mid-ring. A corner post goes only while it stands between the camera and a boxer.

## Club build

- [Home screen](game/Builds/Preview/Club/menu.png) · [Voice sample](game/Builds/Preview/Commentary.mp3) · [Corner conversation](game/Builds/Preview/Club/corner.png) · [Get-up sequence](game/Builds/Preview/Club/down_close.png) · [Towel sequence](game/Builds/Preview/Club/Towel.png)
- **Play a friend.** Connect two devices to the same trusted Wi-Fi with local network access enabled. Choose **1 v 1 → Create room**. On the second device choose **1 v 1 → Join room**, enter the displayed IPv4 address and four-digit code, then select **Ready** on both devices. The host runs the match over TCP port 38572. A guest network with client isolation can block the connection. The room is temporary and stops when a player leaves.
- **Compete for a cup.** In **Tournaments**, create or join a Rivalry Cup and play to two wins. Draws require another bout. Both players select **Next bout** and **Ready** again. The solo Knockout Cup has a semifinal and final against the computer. The other semifinal runs through the fight engine.
- **Check both views.** Each screen tracks its local boxer on the left in blue. Compare [host](game/Builds/Preview/Club/results-blue.png) and [guest](game/Builds/Preview/Club/results-red.png) results. The live menu leaves the match clock running. A disconnect before a result ends the room without awarding coins.
- **Check the club.** A win earns 50 coins, a draw earns 25 and a completed loss earns 15. A cup title adds 100. A daily win adds 75 once per UTC day. Sparring and abandoned fights earn nothing. The record, coins, division choice and upgrades persist on this device separately from the career save. Each upgrade adds three points, up to five purchases per stat. Try a purchase, quit and reopen.
- **Check the mix.** Open **Settings → Sound** and press **Test commentary**. Test the voice, effect, audience and master sliders. Studio mode includes English voices for the PA, referee, coach and commentary. Captions supply generated names and exact scores. Device names uses phone speech for personalized announcements when available.
- **Corner stoppages.** At 30 health or less, two knockdowns suffered or two cuts, open the fight menu or wait for an interval. Tap **Throw in towel** and confirm. The opponent wins by TKO. The optional automatic setting (**Settings → Fight → Coach stoppage**) stops the fight at the break with 20 health or less after initial recovery. Test both a live stoppage and an interval stoppage.

## Earlier footage

Open [the 56-second preview](game/Builds/Preview/Pugnora.mp4) to see the changes in motion. The first 40 seconds show the Android emulator running the game. The last 16 seconds show a scripted bout rendered by Unity with the touch interface hidden. The preview is silent.

- [Career and training](game/Builds/Preview/Career.mp4) covers creating a fighter, rotating the full kit and completing a power drill.
- [Exhibition](game/Builds/Preview/Exhibition.mp4) covers the roster, walk-in announcement and both fight cameras.
- [Ringside](game/Builds/Preview/Ringside.mp4) covers a punch exchange, the corner water break, a knockdown and the count.

These local build outputs and the Unity test reports in `game/Builds/Preview/Checks` are excluded from Git.

## How to fight
- **Move:** drag your left thumb anywhere on the left side.
- **Punch:** tap the opponent where you want to hit (head or body). Swipe sideways = hook, up = uppercut, down = duck.
- **Defend:** hold GUARD, or tap DODGE / DUCK. A ring closing on a glove signals an incoming punch. Arcade also shows a defensive hint.
- **Clinch:** chest to chest, a CLINCH button appears. Holding on clears your head until the referee pulls you apart. You can do it again after 10 seconds.
- **Between rounds:** choose Water, Ice or Cutman once per break. Ask your coach a question separately. Solo breaks can be skipped. Coaches and props leave when the boxers stand.
- **Knockdowns:** tap fast to get up. The referee calls a number each game second and shows the count with his fingers. In third person the camera stays on whoever is down until they stand, and in first person you watch your own count from the canvas, with your eyes on the referee.
- Pause and camera buttons are top right. Settings → Fight has two other control schemes, the opponent's level, punch warnings and vibration; volume is under Sound and graphics (Auto, High, Medium, Low) under Display. Tactical holds your guard up for you, so it is much easier than Swipe.

## Presentation and career
- The home screen stages a live face-off. Return after creating a career to see your boxer on the left.
- In Settings → Display, Menu motion controls entrances, moving highlights, ambient camera motion and roster inertia. Reduced leaves fight actions and the drill itself animated. Broadcast keeps hit numbers off the fighters. The pale bar tracks health, gold shows stamina and the short red bar shows daze. Each red dot represents a knockdown. Choose Arcade to see damage values, bursts and defensive hints.
- In Create Your Fighter, drag the preview to turn the boxer, switch between Face and Full Kit, then reset the view. Change hair, eyes or trunks while turned.
- In Exhibition, swipe the roster, change division, pick two fighters and check the stat bars and portraits. Enter a fight and check both camera modes.
- In Career, open Train and choose any skill or Balanced Camp. Follow the move prompts by tapping the button or pressing Space. Check that the bag reacts to punches and keeps swinging between hits. Quick Finish grants the usual session result. Cancel leaves the session unspent.
- Try sparring in the club, then a competitive bout in the arena. The crowd and the announcer should return for the competitive bout. During a break, watch the bottle meet the lips, then try Ice or Cutman on an eligible fighter.

## Desktop keys
WASD move, J jab, K cross, H left hook, L right hook, I uppercut (hold Shift for body), Space guard (hold), Q/E dodge, C duck, F clinch, V camera.

## What to check (tell me what feels wrong)
- **Audio and vibration.** Listen for impact, crowd, count and commentary timing. Check master mute, headphones, interruption by the referee, and haptics on a physical phone.
- **Corner:** do sitting down, the water, ice and cutman, and getting up look right?
- **Movement:** can you get in, out and around? Does the opponent move enough? Do walking, punching, falling and getting up look human? Does each fall match the punch that caused it?
- **Referee and clinch:** does he stay out of your way? Do the hold and the break look right, in both camera views?
- **Speed:** pick a fast and a slow fighter in Exhibition. Can you feel the difference, and tire and see the hands slow?
- **Punching:** do punches land where you tapped? Any that should have landed say OUT OF RANGE?
- **Defence:** can you block and dodge by reading the ring? Too easy, too hard?
- **Screens:** fighter select (faces, ratings, stats), bars, buttons.
- **Adaptive opponent:** lose a few and win a few in Exhibition; does the level follow you?
- **Career:** create a fighter (men and women), camp, amateur bouts, turn pro, climb to a title shot, shop (level locks), rankings, manager, move weight class, retire (from 28) to an heir or coach. Close and reopen: it autosaves.
- **Performance:** check smoothness, heat and battery drain on a real phone. Frame rate on physical hardware remains unverified. Auto graphics steps down if a phone stays under 45 fps.

## Not in this build yet
Public internet matchmaking, persistent online rooms, voice chat, human voice actors, motion capture, real-money purchases and ads remain outside the current build.

## Automated checks (run headless)
```
U=/Applications/Unity/Hub/Editor/6000.4.11f1/Unity.app/Contents/MacOS/Unity
$U -batchmode -nographics -projectPath game -runTests -testPlatform EditMode -testResults /tmp/e.xml
$U -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults /tmp/p.xml
```
For screenshots, create an output directory, set `PUGNORA_SHOTS=/some/dir` and run PlayMode without `-nographics`. This also enables the extended camera and motion checks. These captures come from the 3D cameras, so check menu animation and touch targets separately in the running game.

To see how the menus sit on a squarer screen without owning one, start the game with `PUGNORA_LETTERBOX` set to the shape wanted (1.78 for 16:9, 1.33 for a tablet): everything is laid out in a centred box of that shape. On a simulator: `SIMCTL_CHILD_PUGNORA_LETTERBOX=1.78 xcrun simctl launch booted dev.bonhomieinc.pugnora`.
