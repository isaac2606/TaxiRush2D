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
| 2026-12-11 | Mohamed Ishak Sakkej | Added automatic per-scene BGM switching (Menu / Daytime / Night) and button click SFX to `SceneFlowManager.cs` | Done | `Assets/Scripts/UI/SceneFlowManager.cs` |
| | Yasmine Ben Daoud | | | |
| | Fares Maalej | | | |
| | Ahmed Romdhane | | | |
| 2026-12-08 | Fares Sellami | Implemented persistent menu/daytime/night-rush BGM, balanced SFX helpers, and generated BGM/SFX clips | Done | `Assets/Scripts/AudioVisual/AudioManager.cs`; `Assets/Audio/Resources/` |
| 2026-12-08 | Fares Sellami | Created original CC0-style car, road, building, pickup, and UI artwork; implemented pickup/hazard behavior and reusable prefabs | Done | `Assets/Art/`; `Assets/Scripts/AudioVisual/PickupHazard.cs`; `Assets/Prefabs/` |
| 2026-12-08 | Fares Sellami | Imported assets and verified project C# compilation; updated credits and QA log | Done | Unity 6000.6.12f1 batch import; `Docs/AssetCredits.md`; `Docs/TestingTable.md` T01 |
| 2026-12-08 | Fares Sellami | Full interactive Menu-to-Level-3 playthrough QA | Pending | `Docs/TestingTable.md` T02–T05; awaiting integrated team scenes/gameplay |
