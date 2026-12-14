# Noodle Night: Google Play store listing

Copy each section into **Play Console > Grow users > Store presence > Main store listing**.

## App name (max 30 characters)

Noodle Night

## Short description (max 80 characters)

Swipe, eat and grow! A glowing snake game with 12 maze levels and power-ups.

## Full description (max 4000 characters)

The classic snake game, rebuilt for touch screens. Swipe to turn, eat to grow, and don't bite your own tail!

Noodle Night glides smoothly across a glowing night board. Every bite makes your noodle longer and a little faster. How long can you last?

THREE WAYS TO PLAY
• Classic: the walls are deadly. Plan every turn.
• No Walls: slip out of one edge and back in the other.
• Levels: 12 hand-made mazes. Eat enough to clear each one, and earn up to 3 stars for speed.
Classic and No Walls each keep their own best score.

POWER-UPS
• Ghost: slide straight through your own body.
• Slow-Mo: take a breath when things get hectic.
• Magnet: pull nearby food straight into your mouth.
• Double: every bite is worth twice the points.

Grab a Golden Apple when it appears for bonus points, before it vanishes!

UNLOCK SKINS AND BOARDS
Earn coins every round and spend them on 9 snake skins, from Ocean and Sunset to Phantom, Lava and Neon, and 6 board themes, from Forest to Arcade. Come back each day for a daily reward that grows over a 7-day streak.

15 ACHIEVEMENTS
Grow the longest noodle, chase high scores, master every maze and collect every star. Each achievement pays out coins.

MADE FOR PHONES
• Swipe anywhere to turn, or switch to an on-screen D-pad
• Adjustable swipe sensitivity
• Satisfying vibration and sound on every bite (both can be turned off)
• Pauses by itself if you take a call or switch apps

PLAY ANYWHERE
• Works offline
• Optional Google Play Games sign-in saves your progress to your account, so it follows you to a new phone

Fill the whole board to win. Can you clear it?

---

## Other fields

| Field | Value |
|---|---|
| App or game | Game |
| Category | Arcade (or Casual) |
| Free or paid | Free |
| Contains ads | Yes (Google AdMob) |
| Tags (pick up to 5 in Console) | e.g. Arcade, Casual, Snake, Offline, Single player |
| Contact email | Required: your support email |
| Website | Optional |
| Privacy policy URL | `https://omkumar151.github.io/Snake3310/privacy-policy.html` (once GitHub Pages is on, see below) |

## Graphics in this folder

Made by `Tools/generate_assets.py` (`store_graphics()`).

| Play Console field | File | Requirement |
|---|---|---|
| App icon | `icon-512.png` | 512 × 512 PNG |
| Feature graphic | `feature-graphic-1024x500.png` | 1024 × 500 PNG/JPG |
| Phone screenshots | Take them yourself from the test APK (see below) | 2–8 images, portrait, at least 1080 px wide |

### Screenshots to take (portrait)

1. Main menu with the logo and mode picker
2. A long snake in the middle of a round
3. A maze level (e.g. Four Rooms or Labyrinth)
4. The level-clear screen with 3 stars
5. A power-up being collected (Ghost or Magnet)
6. The skin shop or the board themes
7. The achievements list

## Data safety form answers

The game has no servers of its own, but data sent by Google's SDKs must be declared: **AdMob** (ads) and **Play Games Services** (sign-in and cloud save).

- Does your app collect or share any of the required user data types? **Yes**
- Is all user data encrypted in transit? **Yes**
- Can users create an account in the app? **No**; they can sign in with an existing Google Play Games account
- Can users request that their data is deleted? **Yes**: Play Games data through their Play Games profile or Google Account
- Advertising ID declaration: **Yes**, for **Advertising or marketing**, **Analytics** and **Fraud prevention**

"Ads purposes" below means Advertising or marketing, Analytics, and Fraud prevention, security and compliance. Nothing is processed ephemerally.

| Data type | Collected / shared | Required or optional | Purpose |
|---|---|---|---|
| Location: **Approximate location** | Both | Required | Ads purposes |
| Personal info: **Name** | Collected | Optional | App functionality, Account management |
| Personal info: **User IDs** | Collected | Optional | App functionality, Account management |
| App activity: **App interactions** | Both | Required | Ads purposes |
| App activity: **Other actions** (cloud save) | Collected | Optional | App functionality |
| App info and performance: **Crash logs** | Both | Required | Ads purposes |
| App info and performance: **Diagnostics** | Both | Required | Ads purposes |
| **Device or other IDs** | Both | Required | Ads purposes |

Sources, recheck when an SDK is updated:
- https://developers.google.com/admob/android/privacy/play-data-disclosure
- https://developer.android.com/games/pgs/data-collection

## Content rating questionnaire (IARC)

Category: **Game**. Answer **No** to violence, blood, sexual content, crude language, controlled substances, gambling, user interaction / chat, sharing location and digital purchases. Expected result: **Everyone / PEGI 3**.

## Hosting the privacy policy (GitHub Pages)

The policy is `docs/privacy-policy.html`. On GitHub: **Snake3310 repo > Settings > Pages > Build and deployment > Deploy from a branch > `master` / `/docs` > Save**. After a minute it is live at the URL above. Fill in `[YOUR CONTACT EMAIL]` first.

## Before uploading

- [ ] Fill in the contact email in `docs/privacy-policy.html`
- [ ] Play Console app created with package `com.odamtechnologies.noodlenight`
- [ ] Google Play Games set up (Play Console > Play Games Services), then **Window > Google Play Games > Setup > Android** in Unity
- [ ] Build: **Snake3310 > Android: Build Release AAB (Google Play)**
