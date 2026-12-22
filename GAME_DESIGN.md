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
- Rewarded ads: always opt-in, say the reward before showing it, skippable on dismiss.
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

## Status (2026-12-21)

Playable end to end. Menus, fights, announcements, the corner and decisions were checked on the iOS Simulator and an Android emulator (60 fps there). 55 EditMode and 10 PlayMode tests pass. Audio has not been listened to, and nothing has run on a physical phone.
- `Sim`: deterministic fight engine (windups, guard/parry, slips, head/body, stamina and wind, daze, knockdowns with a get-up count, clinching, corner, cuts, 3 judges), punch and foot speed from the Speed stat, tiredness and daze, skill-driven AI, adaptive difficulty.
- `Controls` + `Game/PlayerInput`: Swipe (default), Buttons, Tactical, keyboard.
- `Career`: `CareerGame` holds all rules (amateur, tournament, pro, title, defence, sparring, training, injuries, aging, purses, managers, sponsors, level-gated shop, gems, weight moves, retirement to heir/coach), `World` (18 divisions, 3 fictional bodies), full-world save.
- `Game`: skinned human boxers and a referee, planted footwork and posed punches, falls and get-ups, two cameras, soft ring shadows, IMGUI theme, procedural audio. Announcer, referee and coach speak with the phone's text-to-speech (captioned); corner coaches with stool, water, ice and swab; damage and sweat on the fighters; vibration; graphics levels with automatic step-down. The scene is built from code, so engine-code stripping must stay off and materials come from `Resources/` (`Base`, `Fade`, `Cutout`); a shader feature no material asset uses is stripped from builds.

Not built: real-money gem packs, AdMob rewarded ads, server wallet/receipt validation, online play, recorded audio, motion capture. Gems and ads need store products, an AdMob account and the receipt server before any code can be tested.

## Art pipeline (how the people are made)

`tools/blender/human_boxer.py` (run headless: `Blender -b --factory-startup -P tools/blender/human_boxer.py`, needs the MPFB add-on and its CC0 asset pack) builds six boxer bodies (men and women, three ethnicities) and the referee from MakeHuman, skinned to the game's 16 joints, with our own gloves, trunks, boots, referee kit, hair caps and beards, plus MakeHuman's eyebrows, eyelashes and short, long and ponytail hair. It writes `game/Assets/Resources/Humans/`. The corner coaches reuse the referee body in team colours. `ONLY=REF` or `ONLY=MA,FC` rebuilds a few; `-- <dir>` renders previews.

Motion is posed at runtime, not played from clips: `Game/Gait.cs` keeps feet planted and steps them, `Game/Moves.cs` holds the key poses, `Game/FighterView.cs` and `Game/Referee.cs` drive the joints. `boxer_anim.py`/`BoxerClips.json` are still used for the victory clip only.

Next: store monetisation (IAP, rewarded ads, receipt server), a performance pass on real phones, recorded sound and voices, textured hair for the remaining styles (buzz, fade, afro, mohawk, braids, bun).
