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

1. **Swipe (default):** right thumb swipes = punches (direction picks type, length picks power); left thumb hold = guard, drag = footwork. Works one-handed in 1st-person.
2. **Buttons:** left stick + four punch buttons + guard. Familiar to console players.
3. **Tactical:** tap the opening the AI highlights; slower, strategy-first. Good for accessibility and relaxed play.

Recommendation: ship Swipe as the default because it's the most natural on a phone and the cleanest in 1st-person view.

## Economy rules

- Gear, cars, houses, gym upgrades: fixed price, **unlocked by career rank/level** (skill-gated). No random paid boxes.
- Premium currency buys time-savers (faster training, recovery), cosmetics, a Pro Pass, and equippable stat gear capped by your rank.
- Ranked PvP: gear stats normalized. Career/PvE: gear matters.
- Rewarded ads: always opt-in, say the reward before showing it, skippable on dismiss.
- Wallet and inventory live on the server (Render) with store-receipt validation; the client is never trusted.

## Career systems (v1 scope)

- Create fighter (16+ start), gender, weight class (all divisions, men and women equal depth), style.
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

## Status (2026-12-09)

Built and tested headless in Unity 6000.4.11f1 (26 EditMode + 3 PlayMode tests pass):
- `Assets/Scripts/Sim`: deterministic fight engine (range, windup/telegraphs, guard, slip, counter windows, stamina, daze, knockdowns, 10-count, cuts, 3-judge scoring, decisions), AI by style and skill. Balance on equal fighters over 6 rounds: ~1.3 knockdowns per fight, ~50% finish rate; stronger fighter wins >70%.
- `Assets/Scripts/Controls` + `Game/PlayerInput`: Swipe, Buttons and Tactical schemes, plus keyboard (J K H L I punch, Space guard, A D slip, W S step, C clinch, V camera).
- `Assets/Scripts/Career`: training with diminishing returns and a level ceiling, idle decay, aging, injuries, purses, level-gated shop (gear capped by level, ignored in ranked), rewarded-ads interface (stub), legacy/heir, world sim (18 divisions, 3 fictional sanctioning bodies, rankings, belts), JSON save/load.
- `Assets/Scripts/Game`: Blender-made boxers (male and female) driven by 18 hand-keyed clips (idle, guard, jab, cross, hooks, uppercut, slips, step, hit reactions, dazed, knockdown, down, get-up, win, clinch), 1st/3rd person camera, hit-stop, slow-mo knockdowns, procedural audio, crowd, OnGUI menu, fight HUD, tutorial hints, career hub (create, train, fight, title shot, shop, rankings, retire to heir, autosave).
- Project settings: Bonhomie LLC, `dev.bonhomieinc.pugnora`, landscape, scene in build, Android/iOS build menu in `Assets/Editor/BuildScript.cs`.

## Art pipeline (how the boxers are made)

`tools/blender/boxer_model.py` builds the low-poly rig (empties as joints, rigid meshes). `tools/blender/boxer_anim.py` defines poses and clips and bakes them to `game/Assets/Resources/BoxerClips.json`; the static FBX models go to `game/Assets/Resources/Boxers/`. Re-run both from Blender (File > Scripting or the Blender MCP) after editing poses. `Game/BoxerRig.cs` plays the baked clips; FBX keeps Blender-space local transforms under a root that carries the axis conversion, so clip values are used raw.

Next: motion-captured or refined punches, better body meshes and faces, URP + mobile perf pass, server wallet and receipt validation, AdMob rewarded ads, amateur tournaments, sparring, sponsors, managers, sound assets, tutorial polish.
