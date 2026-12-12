# Testing & Improvements Log — *Taxi Rush 2D*

QA lead: Fares Sellami. Update the status and evidence after each Editor playthrough; do not mark a scene test passed until it has been run in Play Mode.

| Test ID | Date | Tester | Area / Level Tested | Issue Found / Coverage | Fix / Improvement Made | Status |
| :---: | :--- | :--- | :--- | :--- | :--- | :--- |
| T01 | 2026-12-08 | Fares Sellami | Unity asset import and C# compilation | Imported generated art/audio and pickup prefabs; checked for C# compile errors. | Added original assets and reusable pickup/hazard prefabs; Unity 6000.6.12f1 batch import completed with no errors. | Passed |
| T02 | 2026-12-08 | Fares Sellami | Main Menu → Level 1 | Verify menu BGM, level start, daytime BGM, and AudioManager persistence. | Requires an interactive playthrough with the integrated menu and level content. | Not run |
| T03 | 2026-12-08 | Fares Sellami | Level 1 → Level 2 | Verify repair/nitro pickups, roadblock damage, HUD response, and level transition. | Requires the integrated PlayerTaxi, GameManager, and scene prefabs. | Not run |
| T04 | 2026-12-08 | Fares Sellami | Level 2 → Level 3 | Verify fare pickup popup, mission completion, and transition to night/rush BGM. | Requires integrated mission, UI, and level content. | Not run |
| T05 | 2026-12-08 | Fares Sellami | Level 3 → End Screens | Verify low-time music, siren/crash SFX, win/lose end screens, and return to menu. | Requires a full interactive playthrough of the integrated build. | Not run |

The repository scenes were inspected but not altered. End-to-end gameplay checks remain pending until the team scenes and player/mission/UI prefabs are integrated and can be exercised in Play Mode.
