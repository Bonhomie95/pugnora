# Store listing

Text for both stores. Lengths are checked against each store's limit.

## Both stores
**Name / title** (23 of 30)

    Pugnora: 3D Boxing Game

**Category:** Games, Sports. Second category on the App Store: Simulation.

## App Store
**Subtitle** (28 of 30)

    Career, titles and knockouts

**Promotional text** (133 of 170)

    Step into the ring. Take a boxer from the amateurs to a world title, read every punch, and watch your knockouts again in slow motion.

**Keywords** (98 of 100; words already in the name and subtitle are left out because Apple counts those anyway)

    fight,fighting,punch,boxer,ko,champion,ring,gym,sparring,belt,heavyweight,offline,sports,real,duel

**Support URL:** https://github.com/Bonhomie95/pugnora

**Privacy policy URL:** https://github.com/Bonhomie95/pugnora/blob/main/PRIVACY.md

## Google Play
**Short description** (78 of 80)

    From the amateurs to a world title. Read the punch, land yours, watch it back.

## Description (both stores, 1989 of 4000)

```
Step through the ropes.

Pugnora is boxing you play with your head as well as your thumbs. Every punch is aimed where you touch. Every punch coming at you can be read, slipped, blocked or countered. Get it right and the hall is on its feet. Get it wrong and you are listening to the count.

A FIGHT THAT FEELS LIKE A FIGHT
• Tap to jab and cross, swipe to hook and uppercut, go to the head or the body
• Slip, duck, block, clinch and step off the line: defence is a skill here
• Stamina, damage, cuts, knockdowns and a referee who counts and breaks you up
• Between rounds your corner works on you: water, ice, the cutman, a word from the coach
• Three ways to play: Swipe, Buttons or Tactical. Change in Settings at any time
• See it from behind your boxer or through their eyes

YOUR CAREER
• Create a boxer: men's and women's divisions, every weight class
• Train in the gym, fight as an amateur, turn professional
• Climb the rankings to a title shot, defend the belt, move up in weight
• A world that carries on around you: other boxers win, lose and change places

EVERY BOXER MOVES THEIR OWN WAY
• Height, reach and weight differ and it shows in the ring
• Swarmers, punchers, boxers and counter-punchers carry themselves differently
• Showboat when you are on top, if you dare: get caught and you pay for it

THE BIG NIGHT
• A ring announcer, a referee and commentary with voices. Mute them if you prefer
• A crowd that reacts to what you do
• Knockdowns and your best punches replayed in slow motion after the bell

SOMETHING NEW EVERY DAY
• Fight Week: a reward each day you play, growing through the week
• Three missions a day
• Packs of kit and legendary boxers for your album. Packs are earned by playing and are never sold for money. The odds are shown in the game
• A daily challenge, cups, and bouts against a friend on the same Wi-Fi

FAIR
• Plays offline. No account needed
• No adverts pushed between fights
• All boxers, belts and organisations are fictional

Lace up.
```

## Pictures
- Icon: `store/icon_512.png` (Play). The App Store takes its icon from the build.
- Play feature graphic: `store/feature_1024x500.png`.
- Screenshots: `store/screens/appstore/` (2622 x 1206, the medium iPhone size App Store Connect requires; it scales them for the other iPhones) and `store/screens/play/` (1920 x 1080: Play wants the long side no more than twice the short one, and takes eight, so the first eight), each a capture from the game under a headline. Made by `python3 tools/release/shots.py <folder of raw captures>`. No cuts or blood in any of them.

## Where the consoles stand (24 December 2026)

### App Store Connect, version 1.0
Filled in: name, subtitle, promotional text, description, keywords, support URL, privacy policy URL, copyright, both categories, the nine
screenshots, the notes for App Review (sign-in not required), manual release, price Free, availability in 174 countries and regions
(every one but China mainland, where a game needs a licence number; new regions are included as Apple adds them), and the build:
build 3, the one with the new home screen. After a later upload, remove it under Build and add the newer one.

Left for the account holder, because each is a declaration or a personal detail. Suggested answers:

| Where | Answer |
|---|---|
| App Review, Contact Information | Your own first name, last name, phone and email. |
| Content Rights | Yes, it contains third-party content, and yes, you have the rights: the Inter typeface (SIL Open Font Licence), the MakeHuman/MPFB bodies and hair (CC0), and voices rendered offline with Kokoro-82M (Apache 2.0). All three licences allow commercial use. |
| Age Rating | "Realistic Violence": Infrequent or Mild (boxing between human characters, a small cut at most). Everything else None or No, including Advertising (this build has none), Loot Boxes (Apple means boxes *for purchase*; packs here are only ever earned) and Contests. |
| App Privacy | "Data Not Collected". The build has no adverts, no analytics and no account. This answer changes on the day adverts are added. |

### TestFlight
- Test Information: the description for testers and the privacy policy URL are saved.
- Builds 1, 2 and 3 are uploaded and processed ("Ready to Submit"). Build 3 has the new home screen.
- Internal group "Team": builds reach it at once with no review. Add yourself under Users and Access first if you want that.
- External group "Testers": the three testers are added. They are invited once a build has passed Beta App Review, and a build can only
  be sent to that review after Feedback Email and the Beta App Review contact (first name, last name, phone, email) are filled in on
  Test Information. Review notes to paste there:

      Single-player boxing game. No sign-in and no account. All boxers, belts and organisations are fictional. This build has no
      adverts and sells nothing. Packs of kit are earned only by playing, and their odds are shown under Rewards > Odds.
      "1 v 1 / Wi-Fi" connects two phones on the same local network, so iOS asks for local network access the first time.

### Play Console
Filled in: eight phone screenshots, saved as a draft. The console has since signed itself out, so the rest of the listing (short and
full description, icon, feature graphic) is to be checked against this file after signing in again.

Left for the account holder:

| Where | Answer |
|---|---|
| Store listing, AI asset declaration | Your call. The pictures are captures and renders of the game itself, framed by `tools/release/shots.py`. |
| App content, Ads | No (until rewarded adverts are added). |
| App content, App access | All functionality is available without special access. |
| App content, Content rating | Category: Game. Violence between realistic human characters in a sporting contest, no blood beyond a small cut, no gore. No sexual content, bad language, drugs or gambling. Players do not talk to each other or share anything. Nothing is sold. |
| App content, Target audience | 13 and over. |
| App content, Data safety | No data collected, none shared. |
| Store settings | App category Game, Sports. A contact email of your choice. |
| Upload key | Run `sh tools/release/make_keystore.sh` yourself (it asks you for a password that nobody else should see), then `sh tools/release/build.sh android <build number>` makes the bundle for internal testing. |
