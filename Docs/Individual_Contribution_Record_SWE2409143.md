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
- Set up and manage the shared Unity `6000.6.12f1` project repository, folder structure (`Scenes`, `Scripts`, `Prefabs`, `Art`, `Audio`), `.gitignore`, Build Settings, and branch workflow.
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
| Upgraded 4x HD transparent top-down vehicle sprites, widened Level 1–3 camera `orthographicSize` (`11.5`), & integrated branches into `main` | `Assets/Art/Sprites/Cars/*.png`, `Level1_Suburbs.unity`, `Level2_Downtown.unity`, `Level3_Night.unity` | Done | Commits `e33ca39`, `91afff0`, `857282c`, `07944f4`, `24add00` |

*(Attach 2–4 dated Unity Editor / Play Mode screenshots of `MainMenu.unity`, `HUDCanvas.prefab`, and `Level1_Suburbs` Minimap here before exporting to PDF.)*

---

## 3. Contribution to Testing & Group Report
- **Testing & Cross-Branch Code Review:** Verified clean Unity `6000.6.12f1` batch-mode compilation after every major branch merge (`Exit Code 0`). Caught and fixed an event-unbinding and `Start()` execution-order sync bug in `UIManager.cs` (`T06`), and logged three cross-branch integration issues in `Docs/TestingTable.md` (`T07` FareBonus combo reset, `T08` patrol collision double damage, `T09` `PlaySiren()` fallback — later resolved by Ahmed).
- **Report Sections Prepared:** Section 1 (Game Overview), Section 2.3 (UI, Minimap & Save/Star Design), Section 4.1–4.2 (Engine Architecture & UI/Save/Minimap Implementation), Section 7 (Team Contribution Record), and final PDF/ZIP compilation.

---

## 4. Key Technical Design Decision (For Week 12 Demo & Q&A)
- **Decision Made:** Used a **decoupled event-driven C# architecture** (`Action` events on `GameManager`, `CarHealth`, and `TaxiController` consumed by `UIManager`) paired with a **separate-scene-per-member Git workflow**.
- **Why:** Because five teammates were working in parallel in Unity, tight coupling or editing a single scene would have caused constant merge conflicts and broken references. Event contracts let me build and test the HUD, Pause/Win/Game Over flow, `SaveManager`, and `MinimapController` independently, while allowing teammates' prefabs to plug directly into the UI with zero code rewrites.

---

## 5. Personal Reflection (approx. 190 words)
Leading a five-person Unity 2D project taught me that software architecture and coordination matter just as much as individual gameplay code. Early on, our biggest risk was Unity YAML merge conflicts and mismatched scripts between teammates. Setting up a clean starter repository with separate scene files (`MainMenu`, `Level1_Suburbs`, `Level2_Downtown`, `Level3_Night`) and shared `namespace TaxiRush2D` event contracts prevented major merge failures when combining four branches into `main`.

Technically, I ran into two subtle Unity issues that sharpened my debugging skills. First, `UIManager.Start()` could subscribe after `CarHealth.Start()` or `TaxiController.Start()` fired their initial events, leaving HUD sliders out of sync; I resolved this by pulling initial normalized values immediately after binding and properly unsubscribing on `OnDestroy()`. Second, the initial minimap looked blank because its orthographic camera was zoomed too closely onto dark asphalt; increasing orthographic size, adjusting contrast, and adding high-sorting-order player and target radar dots made navigation readable immediately. Overall, coordinating integration, visual upgrades, and playtesting gave me practical experience shipping a cohesive Unity project as a team.
