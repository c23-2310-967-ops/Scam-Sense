# Lighting pass (2026-12-16)

These are items 1.1, 1.2, 1.5 and 1.6 of `Visual_Assessment_2026-12-16.md`. The target is a dark, modern cybersecurity look that stays readable, with cyan accents and glowing screens and ceiling panels. Level 1 stays a warm home, and Room 5 stays a bright daytime computer lab.

## What changed

### 1. Post-processing (new package: Unity **Post Processing 3.5.4**, from the Unity registry)
- **`RoomPostFX`** (`Assets/Scripts/Game/RoomPostFX.cs`) adds the effect by itself when a room loads, so the scenes needed no new objects.
  - It covers the player camera, cutscene cameras and the menu background camera.
  - Each room has its own look, stored in `Assets/Resources/PostFX/<scene>.asset`.
- **Effects:**
  - ACES tone mapping with a colour grade per room. Level 1 is warm. Rooms 2–4 are cool, with slightly lower saturation. Room 5 is neutral.
  - Bloom, so ceiling panels, screens and LEDs glow.
  - A soft vignette.
  - Ambient occlusion: soft shading in corners and under furniture.
- **By quality setting.** The effect follows the Settings menu while the game is running, and the quality settings themselves were not changed.

  | Quality | Effect |
  |---|---|
  | Very Low / Low | Off |
  | Medium (Android default) | Grade, vignette, cheaper bloom, FXAA edge smoothing (because MSAA is off on Medium) |
  | High | Adds ambient occlusion (PC only) |
  | Very High / Ultra | Full-quality bloom |

- **Unchanged:** `AtmosphereDirector`'s tension vignette and dimming still work on top. On-screen UI (HUD, menus, pop-ups) is not affected.

### 2. Lights, ambient light and surface colours
All of this is done by **Tools › Scam Sense › Environment › Cinematic Lighting** (`Assets/Editor/CinematicLighting.cs`).

| Room | Change |
|---|---|
| **Level 1 Home** | Floor, walls and ceiling now separate: darker oak floor (`Beige`), lighter grey-taupe walls (`Warm Taupe`), light warm ceiling (`L1_Ceiling`). Ambient light is a little lower for contrast. The upstairs investigation desk's cyan monitor glow is stronger (`MonitorBiasLight`, `Bedroom_DeskGlow`). |
| **Room 2 Office** | Lower, cooler ambient light; slightly dimmer, cooler ceiling lights. Monitor and comms-screen glows are stronger and reach further. Floor darker than the walls. |
| **Room 3 Operations** | Ambient light about 10% lower. All five screen and rack glows are 25–40% stronger. |
| **Room 4 Forensics Lab** | It was washed out. Now: ambient light about 25% lower, fill lights dimmer, walls, ceiling and floor one or two steps darker, the evidence-wall spot stronger, and the cyan glows stronger. |
| **Room 5 Mac Lab** | Still bright. Lower ambient light, a dimmer fill light, stronger window light, a slightly darker floor and ceiling. |

### 3. Reflection probes fixed (all 5 rooms)
The probes were set to *Baked*, but the project has no lighting bake. Rooms 3–5 had no probe texture at all, so metal and glass reflected the default outdoor sky. Each probe is now baked to an `.exr` next to its scene and set to use that file (*Custom* mode). The probes now hold their texture in builds and after a rebuild. The files are in `Assets/Scenes/Game_Probes/`, `Room2_Probes/`, `Room3_DigitalTrap_Probes/`, `Room4_DigitalForensicsLab_Probes/` and `Room5_MacLab_Probes/`.

### 4. Other
- **`RoomPolish`** (**Tools › Scam Sense › Environment › Polish Light, Colours and Sound**) now runs the lighting pass at the end, so it doesn't undo it.
- **Level preview pictures** were re-captured. They show the new lighting, but not the post-processing.

## Files
| File | Change |
|---|---|
| `Packages/manifest.json` | Added `com.unity.postprocessing` 3.5.4. |
| `Assets/Scripts/Game/RoomPostFX.cs`, `RoomPostFXConfig.cs` | **New.** Runtime post-processing with quality levels. |
| `Assets/Editor/CinematicLighting.cs` | **New.** Lighting pass tool: lights, ambient, colours, profiles, probe bake. |
| `Assets/Resources/PostFX/*.asset` | **New.** One profile per room plus the menu background, and the package resource link. |
| `Assets/Editor/RoomPolish.cs` | One line: calls the lighting pass at the end. |
| `Assets/Scenes/Game, Room2–Room5 .unity` | Ambient colours, named light values, probe mode and texture. |
| `Assets/Scenes/*_Probes/*.exr` | Baked probe textures (3 new folders; Level 1 and Room 2 re-baked). |
| 9 materials | `L1_Ceiling`, `Room1/Warm Taupe`, `Room1/Beige`, `R2_Floor`, `R4_Ceiling`, `R4_Floor`, `R4_Wall`, `R5_FloorTile`, `R5_CeilingTile` (colour only). |
| `Assets/Art/LevelPreviews/*.png` | Re-captured. |

Gameplay, scripts' behaviour, level order, questions and online data are unchanged. No files were renamed or deleted, apart from one empty probe folder this pass created by mistake. Backups of all scenes, materials, the Player prefab and the package and quality settings are in `Backups/2026-12-16_before_lighting/`.

**To undo only the post-processing,** delete `Assets/Resources/PostFX/`. `RoomPostFX` then does nothing.

## Tested
- **Renders:** all five rooms were rendered before and after, with and without post-processing. The first grade was too dark and too blue in Rooms 2–4, so it was brightened and desaturated. Final renders are in `Docs/Visual_Assessment_2026-12-16/lit_*.png`.
- **Room 3 in Play mode:** `RoomPostFX` attached to the player camera, with no console errors. The frame shows the panel bloom, the grade and ambient occlusion (`lit_L3_playmode.png`).
- **Quality switching:** checked while playing. Low turns the effect off. Medium gives grade, bloom and FXAA without ambient occlusion. The editor's quality setting was put back to Ultra afterwards, and `QualitySettings.asset` is unchanged.
- **Main menu in Play mode:** the 3D background camera got the effect, with no errors (`lit_menu_backdrop.png`).
- **Tests:** EditMode tests: **373 / 373 pass**.

## Not done / not tested
- **Frame rate:** not measured. Post-processing adds full-screen passes, and ambient occlusion is the most expensive (High and above, PC only). Measure with **Tools › Scam Sense › Performance › Build Benchmark Player** on the project laptop. If it is too slow, the first thing to drop is ambient occlusion on High.
- **Android:** no build was made. Medium runs grade, cheaper bloom and FXAA.
- **Menu background lights:** the menu background (`MenuBackdrop_Room1`) is a copy of the rooms. Its lights and probes were not retuned, only graded. Rebuild it with **Tools › Scam Sense › Menu › Build Menu Backdrop** if it should match exactly.
- **After a room rebuild:** a room builder (`Room3Builder`, `Room4Builder`, `Room5Builder`) resets its lights and probes. Run **Cinematic Lighting** again afterwards.
- **Still open from the assessment:**
  - ~~1.3 and 1.4~~: done on 2026-12-17 (see "Light fixtures and screens" below).
  - 1.7: lightmap baking.
  - ~~2.3 Room 2 rug and chairs~~: done on 2026-12-17 (see "Room 2 rug and chairs" below).

---

# Light fixtures and screens (2026-12-17)

These are items 1.3 and 1.4 of the assessment. The tool is **Tools › Scam Sense › Environment › Light Fixtures and Screens** (`Assets/Editor/FixturesAndScreens.cs`). **Cinematic Lighting** also runs it, before it redoes the reflections, so the reflections include the new panels and screens.

## What changed
- **Room 2 ceiling lamps:** the two hanging grey cubes (`CeilingLamp_1`, `CeilingLamp_2`) are replaced by flat, recessed square LED panels: a dark frame with a glowing diffuser, sitting on the ceiling.
  - The old lamp objects are still in the scene, with only their renderers turned off, so nothing that refers to them breaks.
  - The room's actual lights are unchanged.
- **Blank monitors now show something:**
  - **Level 1 downstairs desk:** the two monitors show a lock screen and a dashboard.
  - **Level 1 upstairs laptop:** shows a log feed.
  - **Room 2 side monitor:** shows a lock screen.
  - The pictures are generated, fictional, contain no readable text, and glow softly.
- **Deliberately left alone:**
  - **Interactive computers** (`ComputerTerminal`, `CaseFilesTerminal`, `FinalCaseTerminal`, `InvestigationStation`) draw their own screens while playing.
  - **Monitors that already have a screen in front**, such as Level 1's upstairs second monitor with its blue `SecondScreen`.
  - **Rooms 3–5** had no blank decor monitors.
- **One container per scene:** everything new sits under a `Fixtures_Screens` object. Running the tool again replaces it.

## Files
| File | Change |
|---|---|
| `Assets/Editor/FixturesAndScreens.cs` | **New.** The tool. |
| `Assets/Editor/CinematicLighting.cs` | One line: runs the tool before the reflection bake. |
| `Assets/Textures/Screens/Screen_Lock/Dashboard/Logs.png` | **New.** Generated screen pictures (512 × 320). |
| `Assets/Materials/Screens/*.mat` | **New.** 3 screen materials, plus `Fixture_Frame` and `Fixture_Panel`. |
| `Assets/Scenes/Game.unity`, `Room2_InvestigationOffice.unity` | `Fixtures_Screens` added; Room 2 lamp renderers off. |
| `Assets/Scenes/Room3–5 .unity`, `*_Probes/*.exr` | Re-saved and re-baked by Cinematic Lighting (no fixture changes). |
| `Assets/Art/LevelPreviews/*.png` | Re-captured. |

A backup of all five scenes from before this pass is in `Backups/2026-12-16_before_fixtures/Scenes/`.

## Tested
- **Close-up renders** of every new screen and panel, with post-processing. Screenshots are in `Docs/Visual_Assessment_2026-12-16/fix_*.png`.
  - The first try had a dark triangle of the monitor model showing through two screens, because the angle was slightly off and a second monitor model overlapped one of them. Fixed.
  - The first try also covered Level 1's upstairs `SecondScreen`. Now skipped.
- **Room 2 in Play mode:** no console errors; the panels show; the main computer still draws its own LOCKED screen (`fix_L2_playmode.png`).
- **Tests:** EditMode tests: **373 / 373 pass**.

## Not done
- **Frame rate:** not measured. The pass adds 9 small objects in total, with no shadows and no new lights, so the cost should be negligible.
- **Menu background:** it is a separate copy of the rooms and doesn't get these changes.
- **Rooms 3 and 4 ceiling panels:** they were already flat panels and were not changed.

---

# Room 2 rug, chairs and books (2026-12-17)

This is part of item 2.3 of the assessment. Room 2's rug, desk chair, lounge chair and book spines used the shared pastel colours of the furniture models (pink `carpet` #EC9B96, dusty-rose `carpetDarker` #C28D8A). Those clashed with the dark navy office.

Room 2 now has its own fabric materials. They use the existing fabric and carpet surface textures, so no download was needed:

| Object | New material | Colour |
|---|---|---|
| Rug field | `R2_RugField` | warm grey #6E665D (still stands out from the navy floor) |
| Rug border | `R2_RugBorder` | dark warm grey #3F3934 |
| Desk chair seat | `R2_ChairFabric` | charcoal #363B44 |
| Lounge chair cushion | `R2_LoungeFabric` | slate #4B5262 |
| Book spines (shelf and desk files), was dusty rose | `R2_BookSpineBrown` | leather brown #9A6A4C |
| Book spines, was bright mint | `R2_BookSpineSlate` | muted slate blue #5A7A9C (cyan stays reserved for tech and interactive things) |

- **Level 1 unchanged:** Level 1's home shares the same models and keeps its warm pink rug and chairs. The shared model materials were not changed.
- **Re-applying:** this is part of **Light Fixtures and Screens** (`Room2Fabrics()` in `FixturesAndScreens.cs`), so re-running that tool or Cinematic Lighting keeps it.
- **Backup:** the Room 2 scene from before this change is at `Backups/2026-12-16_before_fixtures/Scenes/Room2_InvestigationOffice_before_fabrics.unity`.
- **Screenshots:** `fix_L2_fabrics.png` and `fix_L2_lounge_chair.png`.
- **Books:** recoloured on request. The first brown (#6F4E3D) looked almost black in the dim corner, so it was lightened. Screenshot: `fix_L2_books.png`.
- **Not tested:** the EditMode tests were not re-run for these changes, because they only change materials.
