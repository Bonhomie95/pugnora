# Boxing Game — Research Findings (2026-12-09)

Confidence key: [confirmed] = read in a search result; [verify] = single or secondary source, check the official page before relying on it; [my view] = my judgement, not a researched fact.

## 1. Market

- Closest competitors: **Real Boxing 2** (17+ rating on App Store) and **Boxing Star**. Editorial lists rank them as the best mobile boxing options. [confirmed, editorial lists only]
- Real Boxing 2 reviews: users complain about **too many ads** and want a **real career story**; a Japanese review notes it leans on stat parameters and boost items. [confirmed, user/reviewer remarks]
- Boxing Star: controls split left/right, awkward one-handed. [confirmed, one reviewer]
- Gap in the market: deep career sim (training, regression, wealth, legacy) combined with a fair economy. Nothing found that does both. [my view]
- Not found: 2026 download/revenue figures. Pull current store ratings before design is locked.

## 2. Engine

| Engine | Cost | Fit |
|---|---|---|
| **Unity 6** | Personal free under $200K revenue/funding in prior 12 months, must upgrade immediately above it. Per-install Runtime Fee cancelled Sept 2024. Pro +5% from 12 Jan 2026. [confirmed Unity page; one source conflicted, verify] | Default for cross-platform mobile. Huge asset store, Blender import is routine. |
| Unreal | Free to $1M lifetime gross, then 5% royalty. [verify] | Heavy for low-end Android. |
| Godot | MIT, no fees. [confirmed] | Free forever, but 3D mobile maturity not confirmed by my search. |

**Recommendation [my view]: Unity 6.** Free until $200K, mature mobile pipeline, biggest tutorial base for fighting-game systems. Revisit only if $200K is crossed.

## 3. Art / animation pipeline (Blender is on this Mac: version 5.2)

- Free video-to-animation tools: **Rokoko Video** (browser, free, cleanup in free Rokoko Studio), **Plask** (free single-person tier), **Cascadeur** (free indie licence, action/stunt animation), Vmotionize, Krikey. [confirmed listings; free-tier limits such as clip length apply, verify]
- Local Blender add-ons: MoCap AI (Blender 4.2–5.1, paid, price unconfirmed), AI Mocap Studio ($15.99). Open Mocap is open source but only for Blender 4.0 and older. [verify]
- Plan [my view]: build fighters in Blender, record or find boxing reference clips, capture with Rokoko Video or Plask, clean up in Cascadeur or Blender, export FBX/glTF to Unity. Punch animations need hand-tuning for hit timing; capture is a starting point.
- Mixamo boxing clips exist as free starter placeholders. [my view, unverified in this search]

## 4. Blender link status

Blender 5.2 is installed, but the MCP add-on is **outdated** (expects protocol 19) and not connected. Fix needs your action: run `uvx mcp-for-blender install-addon`, then in Blender disable/re-enable "Interface: MCP for Blender" and click Start MCP Server. I have not run it myself because it downloads and installs code into your Blender.

## 5. Store rules

- **Loot boxes / random paid items:** Apple (since Dec 2017) and Google Play both require odds disclosed before purchase. [confirmed, older sources; verify current text]
- UK: ASA enforcement on loot-box disclosure in store listings, monitoring from 26 May 2026. A plain "Offers In-App Purchases" label is not enough. [confirmed]
- **Your rule "need a certain level to buy"** is gating, not randomness. Fixed-price, level-gated items avoid loot-box rules. Keep it deterministic. [my view]
- **Rewarded ads (AdMob):** must be opt-in and clearly disclosed (what the player does, what they get) before each ad; must be dismissible/skippable. Fits your plan exactly. [confirmed]
- Google Play general rule exempts opt-in rewarded ads from the interference policy. [confirmed]
- Families policy: if the app is classed as targeting children, ads need a 5-second close and a self-certified ad SDK. Avoid this by rating the game 16+/17+ with career at 16+, as you decided. [confirmed, interpretation mine]
- **Apple Small Business Program:** 15% commission while under $1M proceeds per year, 30% above. [confirmed]
- Not found: Google Play developer fee and Apple guideline 3.1.1 text. Check both.

## 6. Likeness / legal

- Fighters Inc. sued EA over fighters' names and images in boxing games (outcome not found). [confirmed existence only]
- Look-alike characters have won on First Amendment/transformative-use grounds (Hamilton v. Speight, Noriega v. Activision), and an NBA 2K "stage name" claim was dismissed. Athletes have also won where real-player likenesses were used (NFL fantasy case). Outcomes vary by state. [confirmed]
- Practical read [my view]: fictional names with archetypal styles are safest. Using real names needs a licence, so don't. Not legal advice; a lawyer should review the roster and belt names before launch.

## 7. Decisions needed from you

1. OK to use Unity 6 as the engine?
2. Run the Blender add-on update (command above) so I can build and view assets here.
3. Mobile control scheme: swipe, virtual buttons, or timing-based. This changes the whole fight design.

## Downloads you would need (all free)

Unity Hub + Unity 6 (with iOS and Android modules), Xcode, Android Studio, Cascadeur (free indie), Rokoko Studio (free account). Blender is already installed.
