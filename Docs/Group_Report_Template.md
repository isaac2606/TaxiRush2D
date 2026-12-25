# SWE 305 — Group Assignment 2: 2D Game Development
## Group Report Template — *Taxi Rush 2D*

> **Formatting Rules (Appendix 2 — 8% Group Mark):**
> - Export final report as **PDF** (`15–25 pages` recommended; **max 30 pages** excluding Cover Page, TOC, References, and Appendices).
> - Screenshots, level maps, and clear explanations are valued more than length.
> - **Do NOT paste long source code.** Use short snippets (~15 lines or fewer) only when explaining a key feature.
> - Attach **Appendices A, B, and C (Marking Rubrics)** at the end.

---

## Cover Page
- **University:** Xiamen University Malaysia
- **Course Code & Name:** SWE 305 — Game Design and Development
- **Lecturer:** Nurul Amera binti Muhamad Nazmi
- **Academic Session:** 202609
- **Assessment Title:** Group Assignment 2: 2D Game Development
- **Group Name:** `[Insert Group Name]`
- **Game Title:** Taxi Rush 2D
- **Submission Date:** 25 December 2026

| No. | Full Name | Student ID | Role |
| :---: | :--- | :--- | :--- |
| 1 | Mohamed Ishak Sakkej | SWE2409143 | Group Leader — UI, Scene Flow, Save/Minimap & Build Lead |
| 2 | Yasmine Ben Daoud | `[ID]` | Player Taxi Mechanics & Level 1 Designer |
| 3 | Fares Maalej | `[ID]` | Passenger Mission Loop, Scoring & Level 2 Designer |
| 4 | Ahmed Romdhane | `[ID]` | Traffic & Patrol AI & Level 3 Designer |
| 5 | Fares Sellami | `[ID]` | Visual Style, Pickups/Hazards, Audio & QA Lead |

---

## 1. Game Overview *(Owner: Mohamed Ishak Sakkej)*
- **1.1 Title & Genre:** Taxi Rush 2D — 2D Top-Down Arcade Driving & Time-Management Game
- **1.2 Target Audience:** Casual and arcade-action players (ages 12+) who enjoy fast-paced top-down driving classics such as *Crazy Taxi* and *GTA 2*.
- **1.3 Game Concept & Visual Identity:** *Taxi Rush 2D* puts players behind the wheel of a city cab across three distinct time-of-day districts — **Morning Suburbs**, **Downtown Rush**, and **Night District**. Beyond basic pickup-and-drop-off, the game builds a strong arcade identity around **3 simultaneous passenger choices**, **4 distinct passenger personalities** (Commuter, Nervous Grandma, Rush VIP, Getaway Suspect), a **15-second `2×` Double Fare Frenzy / Rush Hour event**, an **anti-farm stunt & Near-Miss streak economy**, **Horn Scare**, and a **City Gazette** front-page results screen.
- **1.4 Game Objective:** Pick up passengers from color-coded corner-bracket bays, navigate to named landmark destinations using the orbiting countdown arrow and scrolling road radar minimap, earn Speed Combo Tips and stunt bonuses, hit the district fare quota (with push-your-luck `[ENTER]` Cash Out to chase 2★/3★), and survive with Car HP above 0 before time expires.

---

## 2. Game Design *(Shared)*
- **2.1 Core Gameplay Mechanics & Controls** *(Owner: Yasmine Ben Daoud)*
  - Movement, steering/drift, Nitro Boost, Car HP & collisions, controls summary table.
- **2.2 Game Rules, Scoring & Progression System** *(Owner: Fares Maalej)*
  - Passenger pickup/drop-off loop, countdown timer, Speed Combo Tips, Fare Quota, Win/Lose rules.
- **2.3 UI Design, Minimap & Save/Star System** *(Owner: Mohamed Ishak Sakkej)*
  - Screenshots + descriptions of Main Menu, Level Select (unlocks + 1–3 stars), In-Game HUD + Live Minimap, Pause Menu, Win & Game Over screens.
- **2.4 Audio-Visual Feedback** *(Owner: Fares Sellami)*
  - Visual style consistency, particles/flash/cash popups, BGM & SFX cues.

---

## 3. Level Design *(Shared — 1 Level per Designer)*
- **3.1 Level 1 — Morning Suburbs** *(Owner: Yasmine Ben Daoud)*
  - Screenshots/map (2–5 HUD screenshots), purpose, main challenge, layout justification.
- **3.2 Level 2 — Downtown Rush Hour** *(Owner: Fares Maalej)*
  - Screenshots/map (2–5 HUD screenshots), purpose, new challenges (roadblocks, tighter grid, pickups), difficulty jump from Level 1.
- **3.3 Level 3 — Night District** *(Owner: Ahmed Romdhane)*
  - Screenshots/map (2–5 HUD screenshots), purpose, new challenges (night visibility/headlights, Patrol Chase AI, VIP fares), difficulty jump from Level 2.
- **3.4 Overall Level Progression Summary Table** *(Owner: Ahmed Romdhane)*

---

## 4. Technical Implementation *(Shared — Each Member Documents Their Own Scripts)*
- **4.1 Engine & Project Architecture** *(Owner: Mohamed Ishak Sakkej)*
  - Unity `2022.3.62f1` LTS (2D) via `UnityCompat.cs`, folder structure (`Scenes`, `Scripts`, `Prefabs`, `Art`, `Audio`, `Resources`), decoupled `namespace TaxiRush2D` event architecture, and `"Sprites/Default"` standalone build safety.
- **4.2 UI, Scene Flow, Save, Minimap & Visual Systems** *(Owner: Mohamed)* — `SceneFlowManager.cs`, `UIManager.cs`, `SaveManager.cs`, `MinimapController.cs`, `MainMenuController.cs`, `ProceduralUiSprites.cs`, `WorldPopup.cs`, `LevelAtmosphere.cs`, `DropShadow.cs`.
- **4.3 Player Driving & Health Systems** *(Owner: Yasmine)* — `TaxiController.cs`, `CarHealth.cs`.
- **4.4 Passenger Mission & Game Rules Systems** *(Owner: Fares Maalej)* — `GameManager.cs`, `PassengerManager.cs`, `ObjectiveArrow.cs`.
- **4.5 Traffic & Patrol AI Systems** *(Owner: Ahmed)* — `TrafficCarAI.cs`, `PatrolCarAI.cs`.
- **4.6 Audio & Pickup/Hazard Systems** *(Owner: Fares Sellami)* — `AudioManager.cs`, `PickupHazard.cs`.

---

## 5. Testing & Improvements *(Lead: Fares Sellami + All Members)*
- **5.1 Testing Method:** Who tested, devices/lab PCs used, full Menu-to-Level-3 walkthrough checklist.
- **5.2 Test & Bug-Fix Table:** Copy completed table from `Docs/TestingTable.md` with before/after evidence.

---

## 6. Asset Credits *(Owner: Fares Sellami)*
- Copy completed table from `Docs/AssetCredits.md` (all external sprites, tiles, UI, BGM, SFX, fonts with creator, source URL, and licence).

---

## 7. Team Contribution Record *(Compulsory — Compiled by Mohamed)*

| Member | Student ID | Assigned Responsibilities | Actual Contribution | Evidence / Reference |
| :--- | :--- | :--- | :--- | :--- |
| Mohamed Ishak Sakkej | SWE2409143 | Group Leader, UI/HUD, Scene Flow, Save/Stars, Minimap, Build & Report Compilation | Unity 2022.3.62f1 LTS migration (`UnityCompat.cs`), Pixel-Art Arcade Main Menu & Animated Loading Screen, 9-sliced Arcade HUD (2-row Taxi Meter, Comms Card, City Gazette), scrolling road minimap, 3 simultaneous fares, 4 passenger traits, stunt economy, 15s Rush Event, visual tile/prop/atmosphere overhaul, standalone boot fix (`T21`), balance/rotation polish (`T22`), and verified Win64 `.exe`/`.zip` builds | Commits `906288b`, `3737a86`, `cee72a1`, `c589c97`, `3317a7a`, `4339908`, `d6f1a22`, `6f84042`, `3baa499` |
| Yasmine Ben Daoud | `[ID]` | Player Taxi Controller, Car Health, Level 1 (Suburbs) | Arcade taxi physics, drift/Nitro, `CarHealth`, Level 1 Morning Suburbs layout & traffic expansion, Level 1 standalone QA (`T02–T03`) + gameplay clip & screenshot evidence | `TaxiController.cs`, `CarHealth.cs`, `Level1_Suburbs.unity`, `Docs/Evidence/Level1_Gameplay_Clip.mp4` |
| Fares Maalej | `[ID]` | Passenger Mission Loop, Objective Arrow, Game Rules, Level 2 (Downtown) | `GameManager.cs` combo/T07 fix, `PassengerManager.cs` (world-space boarding ring + `0.75s` walk-to-car animation), `ObjectiveArrow.cs`, Level 2 Downtown Rush scene & Level 2 QA (`T04`, `T07`, `T10`, `T13`, `T17`) | Commits `5f6745c`, `43b6544`, `68f6d49` |
| Ahmed Romdhane | `[ID]` | Traffic AI, Patrol Chase AI, Level 3 (Night District) | Waypoint `TrafficCarAI.cs` (whisker avoidance, nose-to-nose deadlock recovery), `PatrolCarAI.cs` (chase/siren AI, `T11` arrest & wall-snag fix, stall latch & obstacle routing), Level 3 Night District scene | Commits `d4c7541`, `346c224`, `3b90448`, `Level3_Night.unity` |
| Fares Sellami | `[ID]` | Consistent 2D Art, Pickups/Hazards, AudioManager, QA Lead & Asset Credits | Kenney CC0 sprites, `AudioManager.cs`, `PickupHazard.cs`, CC0 OpenGameArt BGM tracks, Main Menu alignment, L2 building fix, `SaveManager.cs` 2nd-visit fix (`T20`), UI/Audio/Resolution QA (`T15–T20`), `AssetCredits.md` & `TestingTable.md` | Commits `e200a22`, `7060c8f`, `55de37e`, `Docs/QA_Screenshots/` |

---

## Appendices
- **Appendix A:** Complete Development Log (from `Docs/DevelopmentLog.md`)
- **Appendix B:** Individual Contribution Records (all 5 members, 1–2 pages each)
- **Appendix C:** Assignment 2 Marking Rubrics (Appendices 1–4 + Final Mark Summary with all names & Student IDs filled in)
