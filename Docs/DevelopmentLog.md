# Development Log — *Taxi Rush 2D*

> **Instructions:** Every member must log their completed tasks with the date and verifiable proof (Git commit hash, Unity script/scene name, or screenshot). This table goes directly into **Report Appendix (a)**.

| Date | Member | Task | Status | Evidence (Commit / File / Screenshot) |
| :--- | :--- | :--- | :---: | :--- |
| 2026-12-06 | Mohamed Ishak Sakkej | Created Unity 2D starter repo, organized folders, 4 scenes in Build Settings, UI/SceneFlow starter scripts, and team docs | Done | Initial commit (`Assets/Scripts/UI/`, `Assets/Scenes/`, `README.md`) |
| | Yasmine Ben Daoud | | | |
| | Fares Maalej | | | |
| 2026-12-07 | Ahmed Romdhane | Cloned repo, created `feature/ahmed-traffic-l3` branch, and implemented initial `TrafficCarAI.cs` & `PatrolCarAI.cs` | Done | `Assets/Scripts/Traffic/TrafficCarAI.cs`, `Assets/Scripts/Traffic/PatrolCarAI.cs` |
| 2026-12-12 | Ahmed Romdhane | Wired `AudioManager.Instance.PlaySiren()` in `PatrolCarAI.cs`, created `TrafficCar`, `TrafficTruck`, and `PatrolCar` prefabs, and built `Level3_Night.unity` night district | Done | `Assets/Prefabs/TrafficCar.prefab`, `TrafficTruck.prefab`, `PatrolCar.prefab`, `Assets/Scenes/Level3_Night.unity` |
| 2026-12-08 | Fares Sellami | Implemented persistent menu/daytime/night-rush BGM, balanced SFX helpers, and generated BGM/SFX clips | Done | `Assets/Scripts/AudioVisual/AudioManager.cs`; `Assets/Audio/Resources/` |
| 2026-12-08 | Fares Sellami | Created original CC0-style car, road, building, pickup, and UI artwork; implemented pickup/hazard behavior and reusable prefabs | Done | `Assets/Art/`; `Assets/Scripts/AudioVisual/PickupHazard.cs`; `Assets/Prefabs/` |
| 2026-12-08 | Fares Sellami | Imported assets and verified project C# compilation; updated credits and QA log | Done | Unity 6000.6.12f1 batch import; `Docs/AssetCredits.md`; `Docs/TestingTable.md` T01 |
| 2026-12-08 | Fares Sellami | Full interactive Menu-to-Level-3 playthrough QA | Pending | `Docs/TestingTable.md` T02–T05; awaiting integrated team scenes/gameplay |
