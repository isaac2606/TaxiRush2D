# Development Log — *Taxi Rush 2D*

> **Instructions:** Every member must log their completed tasks with the date and verifiable proof (Git commit hash, Unity script/scene name, or screenshot). This table goes directly into **Report Appendix (a)**.

| Date | Member | Task | Status | Evidence (Commit / File / Screenshot) |
| :--- | :--- | :--- | :---: | :--- |
| 2026-12-06 | Mohamed Ishak Sakkej | Created Unity 2D starter repo, organized folders, 4 scenes in Build Settings, UI/SceneFlow starter scripts, and team docs | Done | Initial commit (`Assets/Scripts/UI/`, `Assets/Scenes/`, `README.md`) |
| 2026-12-06 | Mohamed Ishak Sakkej | Implemented `SaveManager.cs`, `MinimapController.cs`, `MainMenuController.cs`, generated `MainMenu.unity`, `HUDCanvas.prefab`, `MinimapCamera.prefab`, and created Report & Contribution templates | Done | Branch `feature/mohamed-ui-flow` (`Assets/Scenes/MainMenu.unity`, `Assets/Prefabs/HUDCanvas.prefab`, `Assets/Prefabs/MinimapCamera.prefab`) |
| 2026-12-08 | Mohamed Ishak Sakkej | Merged `feature/sellami-audio-visuals` into `main` after Unity 6000.6.12f1 compile check; imported TextMeshPro Essentials | Done | Commits `e33ca39`, `d503924` (`Assets/TextMesh Pro/`) |
| 2026-12-09 | Mohamed Ishak Sakkej | Added low-time red warning highlight (`<= 15s`) to HUD timer | Done | Commit `52066a9` (`Assets/Scripts/UI/UIManager.cs`) |
| 2026-12-10 | Mohamed Ishak Sakkej | Fixed `UIManager` event unbinding/initial sync, wired MainMenu BGM & button SFX, and ran cross-branch integration audit (`T06–T09`) | Done | Commit `906288b` (`UIManager.cs`, `MainMenuController.cs`, `Docs/TestingTable.md`) |
| 2026-12-10 | Mohamed Ishak Sakkej | Wired `SaveManager` level unlocks & 1–3 star summary on Win screen; added custom `MainMenuBackground.jpg` | Done | Commits `e1dce4b`, `148fa6f` (`UIManager.cs`, `Assets/Art/UI/MainMenuBackground.jpg`) |
| 2026-12-11 | Mohamed Ishak Sakkej | Added automatic per-scene BGM switching (Menu / Daytime / Night) and button click SFX to `SceneFlowManager.cs` | Done | Commit `2fb4682` (`Assets/Scripts/UI/SceneFlowManager.cs`) |
| 2026-12-11 | Mohamed Ishak Sakkej | Added north-up rotation lock, zoom config, and Player tag fallback to `MinimapController.cs` | Done | Commit `4b549c9` (`Assets/Scripts/UI/MinimapController.cs`) |
| 2026-12-12 | Mohamed Ishak Sakkej | Added dynamic green/amber/red color feedback to HUD Car HP bar in `UIManager.cs` | Done | Commit `e7034bc` (`Assets/Scripts/UI/UIManager.cs`) |
| 2026-12-13 | Mohamed Ishak Sakkej | Added How-to-Play controls panel toggle and Reset Save feedback to `MainMenuController.cs` | Done | Commit `6484ceb` (`Assets/Scripts/UI/MainMenuController.cs`) |
| 2026-12-13 | Mohamed Ishak Sakkej | Merged 4 branches (`mohamed`, `sellami`, `yasmine`, `ahmed`) into `main`, verified Unity 6000.6.12f1 compilation, wired `MainMenuBackground` & HUD/Minimap into Levels 1 & 3 | Done | Commits `91afff0`, `a95694b`, `857282c` |
| 2026-12-13 | Mohamed Ishak Sakkej | Upgraded all 4 top-down vehicle sprites (4x HD transparent PNGs), added live radar markers to `MinimapController.cs`, finalized `SaveManager`/`UIManager`/`MainMenuController` polish, and drafted Individual Contribution Record | Done | Commits `07944f4`, `6739209`, `97edf13`, `7d44157`, `Docs/Individual_Contribution_Record_SWE2409143.md` |
| 2026-12-09 | Yasmine Ben Daoud | Initialized player taxi input handling and implemented taxi driving, steering, nitro, and car health mechanics | Done | Commits `87c8207`, `f084535` (`Assets/Scripts/Player/TaxiController.cs`, `CarHealth.cs`) |
| 2026-12-10 | Yasmine Ben Daoud | Created the Level 1 suburbs layout and PlayerTaxi prefab; implemented smooth camera follow | Done | Commits `e535382`, `cfbba12` (`Assets/Scenes/Level1_Suburbs.unity`, `Assets/Prefabs/PlayerTaxi.prefab`, `CameraFollow.cs`) |
| 2026-12-12 | Yasmine Ben Daoud | Expanded Level 1 road layout and added three traffic cars with waypoint routes | Done | Commits `816a9ac`, `7ef795b`, `5335e76` (`Assets/Scenes/Level1_Suburbs.unity`, `TrafficRoute_01`, `TrafficRoute_02`, `TrafficRoute_03`) |
| 2026-12-13 | Yasmine Ben Daoud | Added three passenger pickup points and three drop-off points to Level 1 | Done | Commit `5c31a8d` (`Assets/Scenes/Level1_Suburbs.unity`, `PassengerPoints/`) |
| 2026-12-16 | Yasmine Ben Daoud | Merged the latest changes from `main` into the player Level 1 feature branch | Done | Commit `83805d5` |
| 2026-12-16 | Yasmine Ben Daoud | Fixed minimap radar marker visibility using the `MinimapOnly` layer and main camera culling mask | Done | Commit `03aebce` (`MinimapController.cs`, `ProjectSettings/TagManager.asset`, `Level1_Suburbs.unity`) |
| | Fares Maalej | | | |
| 2026-12-07 | Ahmed Romdhane | Cloned repo, created `feature/ahmed-traffic-l3` branch, and implemented initial `TrafficCarAI.cs` & `PatrolCarAI.cs` | Done | `Assets/Scripts/Traffic/TrafficCarAI.cs`, `Assets/Scripts/Traffic/PatrolCarAI.cs` |
| 2026-12-12 | Ahmed Romdhane | Wired `AudioManager.Instance.PlaySiren()` in `PatrolCarAI.cs`, created `TrafficCar`, `TrafficTruck`, and `PatrolCar` prefabs, and built `Level3_Night.unity` night district | Done | `Assets/Prefabs/TrafficCar.prefab`, `TrafficTruck.prefab`, `PatrolCar.prefab`, `Assets/Scenes/Level3_Night.unity` |
| 2026-12-08 | Fares Sellami | Implemented persistent menu/daytime/night-rush BGM, balanced SFX helpers, and generated BGM/SFX clips | Done | `Assets/Scripts/AudioVisual/AudioManager.cs`; `Assets/Audio/Resources/` |
| 2026-12-08 | Fares Sellami | Created original CC0-style car, road, building, pickup, and UI artwork; implemented pickup/hazard behavior and reusable prefabs | Done | `Assets/Art/`; `Assets/Scripts/AudioVisual/PickupHazard.cs`; `Assets/Prefabs/` |
| 2026-12-08 | Fares Sellami | Imported assets and verified project C# compilation; updated credits and QA log | Done | Unity 6000.6.12f1 batch import; `Docs/AssetCredits.md`; `Docs/TestingTable.md` T01 |
| 2026-12-08 | Fares Sellami | Full interactive Menu-to-Level-3 playthrough QA | Pending | `Docs/TestingTable.md` T02–T05; awaiting integrated team scenes/gameplay |
| 2026-12-10 | Fares Sellami | Clarified that road tiles and BGM/SFX are self-made procedural/synthesized project assets, with no external packs, recordings, or AI-generated media | Done | `Docs/AssetCredits.md` |
| 2026-12-15 | Fares Sellami | Replaced procedural car, road, building, pickup/hazard, and UI panel sprites with Kenney Racing Pack, Kenney UI Pack, and Kenney Game Icons (CC0 1.0) preserving GUIDs and world-unit scales | Done | `Assets/Art/`; `Docs/AssetCredits.md` |
