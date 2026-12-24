# PUGNORA — Design to Beat the Competition

Name: coined from Latin *pugna* (fight) / *pugnus* (fist). Say it "pug-NOR-ah". pugnora.com and pugnora.app showed no DNS records on 2026-12-09 and web search found no app or game with the name. Bundle ID: `dev.bonhomieinc.pugnora`. Rating target: 17+ (career starts at 16).

## Where Real Boxing 2 / Boxing Star are weak → what we do

| Their weakness | Our answer |
|---|---|
| Too many ads | No forced ads, ever. Opt-in rewarded ads only (coins, a retry, a boost), disclosed before each one |
| No story in career | Full life career: gym kid → amateur → pro → legend → retire → heir/coach |
| Stat and boost-item dependence | Level-gated shop (you must reach a rank to buy), plus **ranked PvP normalizes bought gear** so skill decides |
| Shallow fights | Defence is a skill: slip, block, parry, counter, clinch, footwork, stamina; ref, judges, cuts, knockdown counts |
| One-handed / awkward controls | Three control schemes, switchable any time (below) |
| Static world | Simulated world: AI fighters fight each other, rankings move, titles get vacated, rivalries form |

## Controls (all three built on one intent layer, switch in Settings)

The input layer emits intents (jab, cross, hook, uppercut, slip L/R, block, step, clinch). Each scheme only maps touches to intents, so adding schemes is cheap.

Every scheme: the left thumb is a move stick (screen directions); bottom right are GUARD (hold), DODGE left/right and DUCK.

1. **Swipe (default):** tap the opponent where you want to punch (above the chest line = head, below = body; left of the head = jab, right = cross); swipe sideways = hook, up = uppercut, down = duck.
2. **Buttons:** jab, cross, hooks and uppercut buttons (drag a button down to go to the body).
3. **Tactical:** tap and the best punch for the range is chosen; the guard stays up between punches. For relaxed play.

## Economy rules

- Gear, cars, houses, gym upgrades: fixed price, **unlocked by career rank/level** (skill-gated). No random paid boxes.
- Premium currency buys time-savers (faster training, recovery), cosmetics, a Pro Pass, and equippable stat gear capped by your rank.
- Ranked PvP: gear stats normalized. Career/PvE: gear matters.
- Rewarded ads: always opt-in, say the reward before showing it, skippable on dismiss. No other kind of advert, ever.
- Packs (kit and legends for the album) are earned by playing, by coins won in the ring, or by an advert the player asks for. They are never sold for money, and the coins that buy them are never sold either. The odds are shown in the game.
- Wallet and inventory live on the server (Render) with store-receipt validation; the client is never trusted.

## Career systems (v1 scope)

- Create fighter (16+ start), gender, weight class (all divisions, men and women equal depth), style.
- Men only fight men and women only fight women. No mixed bouts unless players ask for them.
- Training camps: skill, stamina, power, chin, speed. Skip training and skills decay.
- Weight cutting, injuries, age curve, accumulated damage, forced retirement.
- Promoters, managers (a bad one skims purses), trainers, sponsors.
- Own sanctioning bodies and belts (fictional names), rankings, mandatory challengers, unification, vacated titles.
- Exhibition **Dream Fight** mode: one-off title shot with no career effect.
- Wealth: cars, houses, kits, gyms, charity (reputation + fan perks).
- Retirement: leave wealth and a trait-inheriting heir, or become a coach; Hall of Fame.
- Offline-first with cloud save. No localization (English only) until players ask.

## Build order (everything in parallel tracks, test and rebuild each)

1. **Fight core:** two fighters, stamina, hits, judges, three control schemes, 1st/3rd camera.
2. **Career loop:** train → fight → earn → age, 3 divisions.
3. **World sim:** AI-vs-AI fights, rankings, belts.
4. **Economy + server:** shop, wallet, receipts, rewarded ads.
5. **Legacy, charity, gyms, all divisions, women's circuit.**
6. **Art/animation:** Blender fighters, mocap from video, Cascadeur cleanup.

## Open items

- Verify store policy text on official pages before submission (see RESEARCH.md).
- Lawyer review of fighter and belt names before launch.
- Pick final art style (stylized realistic recommended for mobile performance).

## Status (2026-12-24)

The active build includes exhibition and career fights, a training club, and a championship arena. Physical device frame rate and thermal behaviour still need measurement.

- `Sim`: deterministic fight engine (windups, guard/parry, slips, head/body, stamina and wind, daze, knockdowns with a get-up count, clinching, corner, cuts, 3 judges), punch and foot speed from the Speed stat, tiredness and daze, skill-driven AI, adaptive difficulty.
- `Controls` + `Game/PlayerInput`: Swipe (default), Buttons, Tactical, keyboard.
- `Career`: `CareerGame` holds all rules (amateur, tournament, pro, title, defence, sparring, training, injuries, aging, purses, managers, sponsors, level-gated shop, gems, weight moves, retirement to heir/coach), `World` (18 divisions, 3 fictional bodies), full-world save.
- `Game`: skinned human boxers and a referee, planted footwork and posed punches, falls and get-ups, two cameras, soft ring shadows, IMGUI theme, procedural audio. The PA, official, coach and commentator use local speech clips with optional device speech for names. Corner props include a stool, water, ice and swab. The game tracks damage and sweat on the fighters; vibration; graphics levels with automatic step-down. The scene is built from code, so engine-code stripping must stay off and materials come from `Resources/` (`Base`, `Fade`, `Cutout`); a shader feature no material asset uses is stripped from builds.

## Reasons to come back, and the end of a fight

- **Fight Week:** a seven-step card, one step a day (coins, packs, a big pack on day seven), with a streak count and two freezes that cover a missed day. A week kept earns a freeze back.
- **Missions:** three a day, drawn from the day's date so everyone gets the same ones. Each pays coins; all three pay a pack.
- **Packs and the album:** 24 things to find, kit to wear and legends to fight as in Exhibition. One free pack a day, up to three a day for coins, one per four hours for an advert. A pity count guarantees the rarer finds.
- **Highlights** (`Game/Highlights.cs`): every joint of both boxers and the referee is kept for the last few seconds of fight time. A knockdown, a big punch or a finished taunt lifts four seconds out to be kept, three at most, the finish always. A stoppage is replayed in slow motion before the result; the reel can be watched again from the result page. The replay camera takes the side of the pair the referee is not on.
- **Result page:** the winner holds the left of the screen under VICTORY, DEFEAT or DRAW; the right carries the numbers, the judges' cards, the key moments, the purse, the day's missions and what to do next. The camera never looks at the winner over the loser's shoulder, and the referee leaves the fallen boxer to stand at the winner's side and hold their arm up, on whichever side of the picture the ropes and the loser leave free.
- **Showboating and quick steps** are part of the rules, not decoration: a taunt carried off is worth breath, a harder next punch and the judges' eye, and one caught costs half as much again; steps are longer and cheaper for boxers, shorter for punchers.
- **Frames:** every boxer has a height, reach and weight. Reach sets where punches land from; height and build change what each punch is worth against the other boxer.

## Club and local play

The home menu opens Career, Quick Fight, Exhibition, 1 v 1, Tournaments, Sparring, Daily Challenge, Club Upgrades and Settings. The club record is saved in local preferences. Club bonuses apply in Quick Fight, solo tournaments and gym sparring. Career keeps its own progression. Friend matches give both boxers equal stats. The daily challenge rotates opponents at UTC midnight with fixed ratings.

The daily format draws on [EA's description of timed solo challenges](https://www.ea.com/games/ufc/ufc-5/news/ufc-5-game-modes). [Undisputed's multiplayer update](https://www.playundisputed.com/news/undisputed-update20patchnotes) describes limiting fighter stats for competitive balance. Pugnora uses a shared starting rating of 73 for both human players.

`ClubLink` accepts a single peer on a trusted LAN. The room code helps pair the two devices. It provides no encryption or account authentication. `RingsideFrame` sends the host's simulation state to the guest with fighter indices, scores and positions rotated for the local view. Guest controls go back to the host for resolution. Knockouts, corner retirements, scorecards and round transitions follow the host clock. Both devices must stay connected. There is no public matchmaking service.

`Broadcast.txt` contains the spoken lines and their asset keys. `tools/speech/render.py` renders them locally with Kokoro-82M. Set `REBUILD=1` to regenerate existing WAVs. Unity ships the clips and script, so the speech model and Python are unnecessary at runtime. The referee interrupts analysis and the coach leaves before each round starts. Fighter questions are text and the coach answers aloud. A corner retirement produces a cloth toss, a TKO and a dedicated announcement.

## Art pipeline (how the people are made)

`tools/blender/human_boxer.py` (run headless: `Blender -b --factory-startup -P tools/blender/human_boxer.py`, needs the MPFB add-on and its CC0 asset pack) builds six boxer bodies (men and women, three ethnicities) and the referee from MakeHuman, skinned to the game's 16 joints, with our own gloves, trunks, boots, referee kit, hair caps and beards, plus MakeHuman's eyebrows, eyelashes and short, long and ponytail hair. It writes `game/Assets/Resources/Humans/`. The corner coaches reuse the referee body in team colours. `ONLY=REF` or `ONLY=MA,FC` rebuilds a few; `-- <dir>` renders previews.

`Game/Gait.cs` handles planted feet and stepping, `Game/Moves.cs` holds key poses, and `Game/FighterView.cs` and `Game/Referee.cs` drive the joints at runtime. `boxer_anim.py`/`BoxerClips.json` are still used for the victory clip only.

The PHM2 export includes per-vertex occlusion, facial landmarks, sparse expression and face shape offsets, and individual finger curls on the official. `expressions.py` matches MPFB targets to the exported topology. `paint.py` builds surface detail. Keep all seven files in sync with the reader in `Humans.cs`. Regenerating the visual assets does not require migrating career saves.

`Venue` changes the room, lights and crowd audio between sessions. `RingsideLens` softens distant objects using depth and bypasses the effect on Low. The main menu and character editor animate the same rigs used in fights. `InterfaceMotion` runs on unscaled time, so the results and pause menus work during slow motion.

`TrainingRoom` runs the bag simulation separately from career progression. Skill drills and Balanced Camp apply the existing training rules once on completion. Quick Finish takes the same path, while cancelling spends no session.

Remaining presentation work includes measuring frame times on real phones, testing audio on physical speakers and headphones, and adding hair detail for close shots.
