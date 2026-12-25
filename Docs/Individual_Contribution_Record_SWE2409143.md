# Individual Contribution Record — SWE 305 Group Assignment 2

## Student Information
- **Full Name:** Mohamed Ishak Sakkej
- **Student ID:** SWE2409143
- **Course:** SWE 305 — Game Design and Development
- **Game Title:** Taxi Rush 2D
- **Assigned Role:** Group Leader — Game UI, Scene Flow, Save System, Minimap & Build/Integration Lead
- **Git Branch:** `feature/mohamed-ui-flow` (integrated into `main`)

---

## 1. Assigned Responsibilities
- Set up and manage the shared Unity `2022.3.62f1` LTS project repository (migrated from Unity 6 via `UnityCompat.cs` for lab compatibility), folder structure (`Scenes`, `Scripts`, `Prefabs`, `Art`, `Audio`, `Resources`), `.gitignore`, Build Settings, and branch workflow.
- Design and implement all game menus, scene navigation, and pause state management (`MainMenu`, Level Select, Pause, Win, Game Over, Restart).
- Implement the event-driven In-Game HUD (`Timer`, `Fare/Quota`, `Combo`, `Car HP` bar, `Nitro` bar, `Level Title`).
- Implement persistent level unlocks, Best Fare storage, and 1–3 Star ratings (`SaveManager.cs` using `PlayerPrefs`).
- Implement the live top-down 2D City Radar Minimap (`MinimapController.cs` + `MinimapCamera.prefab` + `RenderTexture`).
- Coordinate branch merges, cross-branch bug reviews, standalone Windows `.exe` build export, and final report/Moodle packaging.

---

## 2. Tasks Completed & Unity Files / Objects Worked On

| Task Completed | Unity Files / Scenes / Prefabs / Objects | Status | Evidence (Commit Hash / File / Screenshot) |
| :--- | :--- | :---: | :--- |
| Starter Unity 2D project, Build Settings (4 scenes), `.gitignore`, and C# event contracts | `ProjectSettings/EditorBuildSettings.asset`, `Assets/Scenes/*.unity`, `README.md`, `Docs/` | Done | Commits `f17421a`, `87b7954`, `7b5ff5b` |
| Main Menu & Level Select UI with lock/star display and custom twilight artwork | `Assets/Scenes/MainMenu.unity`, `Assets/Scripts/UI/MainMenuController.cs`, `Assets/Art/UI/MainMenuBackground.jpg` | Done | Commits `7750bd7`, `148fa6f`, `cd0465a`, `6484ceb`, `97edf13` |
| Reusable In-Game HUD, low-time warning, dynamic HP bar colors, objective status, off-screen arrow, `KM/H` speedometer, and Pause/Win/Game Over panels | `Assets/Prefabs/HUDCanvas.prefab`, `Assets/Scripts/UI/UIManager.cs` | Done | Commits `52066a9`, `906288b`, `e1dce4b`, `e7034bc`, `7d44157`, `14fdc39` |
| Scene navigation, `Esc` pause/resume, cursor visibility management, automatic per-scene BGM & UI click SFX | `Assets/Scripts/UI/SceneFlowManager.cs` | Done | Commits `2fb4682`, `6739209`, `8af34cd` |
| Persistent level unlock, 2-click Reset Save confirmation & 1–3 Star rating system (`PlayerPrefs`) | `Assets/Scripts/UI/SaveManager.cs`, `Assets/Scripts/UI/MainMenuController.cs` | Done | Commits `87b7954`, `e1dce4b`, `6739209`, `8af34cd` |
| Live 2D Minimap camera with north-up lock & yellow/green/cyan radar markers | `Assets/Prefabs/MinimapCamera.prefab`, `Assets/Scripts/UI/MinimapController.cs`, `Assets/Art/UI/MinimapRenderTexture.renderTexture` | Done | Commits `7750bd7`, `4b549c9`, `07944f4` |
| Upgraded 4x HD transparent top-down vehicle sprites, widened camera framing (`10.5` ortho), & integrated teammate branches into `main` | `Assets/Art/Sprites/Cars/*.png`, `CameraFollow.cs`, `Level1_Suburbs.unity`, `Level2_Downtown.unity`, `Level3_Night.unity` | Done | Commits `e33ca39`, `91afff0`, `857282c`, `07944f4`, `24add00` |
| Unity `2022.3.62f1` LTS migration, 4 Passenger Personalities, 3 simultaneous waiting fares, anti-farm stunt & Near-Miss streak economy, 15s `2×` Rush Event, Horn Scare, and `NE_GasStation` Pit Stop | `UnityCompat.cs`, `GameManager.cs`, `PassengerManager.cs`, `ObjectiveArrow.cs`, `TaxiController.cs`, `AmbientCityPopulator.cs` | Done | Commits `3737a86`, `99e8e44`, `6f291e6`, `76facfb`, `c589c97`, `3317a7a` |
| Visual & UX overhaul: cohesive procedural tilemaps & landmark repaints, `LevelAtmosphere.cs`, `DropShadow.cs`, `WorldPopup.cs`, 9-sliced Arcade Taxi Meter, Comms Card, cream-newsprint City Gazette with animated stars, anti-pinning police & anti-stall traffic AI, and verified standalone Win64 `.exe`/`.zip` builds | `Assets/Art/Tilemaps/*.png`, `Assets/Resources/VFX/*.png`, `ProceduralUiSprites.cs`, `UIManager.cs`, `LevelAtmosphere.cs`, `PatrolCarAI.cs`, `TrafficCarAI.cs`, `Builds/TaxiRush2D_Win64.zip` | Done | Commits `cee72a1`, `f7a56e4`, `c589c97`, `3317a7a`, `7060c8f` |
| Final QA integration & Pixel-Art UI/Loading Screen: fixed standalone `MainMenu → Level` runtime boot (`BeforeSceneLoad` + `sceneLoaded`), live Nitro HUD sync, `TrafficCar_6` 3D-rotation bug, centered L1 fountain, eased traffic & raised taxi HP to `150`, and implemented Pixel-Art Main Menu + Animated Loading Screen | `AmbientCityPopulator.cs`, `LevelAtmosphere.cs`, `MainMenuController.cs`, `SceneFlowManager.cs`, `TrafficCarAI.cs`, `CarHealth.cs`, `Assets/Resources/UI/*`, `Builds/TaxiRush2D_Win64.zip` | Done | Commits `4339908`, `d6f1a22`, `6f84042`, `3baa499` |

*(Attach 2–4 dated Unity Editor / Play Mode screenshots of `MainMenu.unity`, `HUDCanvas.prefab`, and `Level1_Suburbs` Minimap here before exporting to PDF.)*

---

## 3. Contribution to Testing & Group Report
- **Testing & Cross-Branch Code Review:** Verified clean Unity `2022.3.62f1` LTS batch-mode compilation and standalone Win64 `.exe` builds (`0` errors, `0` warnings, `0` shader issues) after every major merge up to final submission (`3baa499`). Caught and fixed `UIManager.cs` event-unbinding (`T06`), logged cross-branch integration issues (`T07–T09`), implemented/verified `T10–T18`, resolved Yasmine & Maalej's standalone `.exe` QA findings (`T21`), and verified the final Pixel-Art Main Menu & Loading Screen build (`T22`).
- **Report Sections Prepared:** Section 1 (Game Overview), Section 2.3 (UI, Minimap & Save/Star Design), Section 4.1–4.2 (Engine Architecture & UI/Save/Minimap Implementation), Section 7 (Team Contribution Record), and final PDF/ZIP compilation.

---

## 4. Key Technical Design Decision (For Week 12 Demo & Q&A)
- **Decision Made:** Used a **decoupled event-driven C# architecture** (`Action` events on `GameManager`, `CarHealth`, and `TaxiController` consumed by `UIManager`) paired with a **separate-scene-per-member Git workflow**.
- **Why:** Because five teammates were working in parallel in Unity, tight coupling or editing a single scene would have caused constant merge conflicts and broken references. Event contracts let me build and test the HUD, Pause/Win/Game Over flow, `SaveManager`, and `MinimapController` independently, while allowing teammates' prefabs to plug directly into the UI with zero code rewrites.

---

## 5. Personal Reflection (approx. 190 words)
Leading a five-person Unity 2D project taught me that software architecture and coordination matter just as much as individual gameplay code. Early on, our biggest risk was Unity YAML merge conflicts and mismatched scripts between teammates. Setting up a clean starter repository with separate scene files (`MainMenu`, `Level1_Suburbs`, `Level2_Downtown`, `Level3_Night`) and shared `namespace TaxiRush2D` event contracts prevented major merge failures when combining four branches into `main`.

Technically, I ran into two subtle Unity issues that sharpened my debugging skills. First, `UIManager.Start()` could subscribe after `CarHealth.Start()` or `TaxiController.Start()` fired their initial events, leaving HUD sliders out of sync; I resolved this by pulling initial normalized values immediately after binding and properly unsubscribing on `OnDestroy()`. Second, the initial minimap looked blank because its orthographic camera was zoomed too closely onto dark asphalt; increasing orthographic size, adjusting contrast, and adding high-sorting-order player and target radar dots made navigation readable immediately. Overall, coordinating integration, visual upgrades, and playtesting gave me practical experience shipping a cohesive Unity project as a team.
