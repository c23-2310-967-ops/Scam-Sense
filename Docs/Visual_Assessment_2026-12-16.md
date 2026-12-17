# Visual Improvement Assessment (2026-12-16)

**Status: proposal only. Nothing in the project has been changed.** Implementation waits for your approval of the plan and the four decisions at the end.

## How this was inspected
- All five level scenes were opened in the running editor and rendered (1280×720, MSAA 4×) from the player's start camera and from four directions around each room. They were never saved: the editor was returned to `Menu.unity`, which was clean beforehand. The start-camera shots are in `Docs/Visual_Assessment_2026-12-16/`.
- Per-scene data was read from the scenes and assets: lights, ambient light, reflection probes, renderers, mesh sources, materials and textures.
- Code read: `AtmosphereDirector`, `InteractHighlighter`, `Door`, `Openable`, `ScreenFlicker`, `SoftRealismMaterials`, `RoomPolish`, `EnvironmentDressing`, `SceneLoader`, `UISoftDepth`, `UIKit`.
- Earlier docs read: `VisualUpgrade.md`, `Performance.md`, `UI_UX_Audit_2026-11-30.md`, `ASSET_INVENTORY.md` and `MenuBackdropAndPreviews.md`.
- **Not done:** UI screens were not re-captured in Play mode in this pass. There are no touch-tour screenshots on disk. The UI notes below come from the code and the 2026-11-30 audit.

## Current state in numbers

| Level | Renderers | Unity primitives | FBX (Kenney) | Other meshes | Triangles | Materials | With a texture | Lights (soft shadows) | Ambient (sky) |
|---|---|---|---|---|---|---|---|---|---|
| 1 Home (`Game`) | 392 | 245 | 146 | 1 | ~18.7k | 186 | 2 | 17 (7) | warm `#7D7264` |
| 2 Investigation Office | 316 | 279 | 35 | 2 | ~10k | 105 | 2 | 6 (4) | `#586479` |
| 3 Digital Trap | 523 | **502** | 17 | 4 | ~9k | 90 | 2 | 11 (5) | `#66769A` |
| 4 Forensics Lab | 468 | **449** | 14 | 5 | ~7.6k | 93 | 2 | 10 (3) | `#808DAA` (bright) |
| 5 Mac Lab | 636 | 383 | 37 | 216 (R5 OBJ) | ~13k | 55 | 1 | 10 (3) | `#C4CCD8` (very bright) |
| Menu backdrop | 1,496 | | | | | | | 45 (19) | |

Rendering: Built-in pipeline, **Forward**, Linear colour, HDR on, every light realtime, **no baked lightmaps**, no fog, default procedural skybox as the reflection source, no post-processing package. Android's default quality is Medium (4 pixel lights, hard shadows, no MSAA). Standalone's default is Ultra.

## The weakest visual elements (worst first)

1. **No textures anywhere.** About 244 project materials, plus the Kenney materials inside the FBX files, are flat colours on the Standard shader. Only the contact shadows and two board images use a texture. Wood, metal, plastic, carpet and painted walls all read as the same smooth plastic. This does most to make the rooms look "primitive".
2. **Rooms 3 and 4 are about 96% Unity cubes and cylinders** (502 of 523 and 449 of 468 renderers). The low-poly style is fine, but every edge is razor-sharp and every box is identical. Desks, cabinets and monitors read as blocks (see `L3_start.png`, `L4_start.png`).
3. **Lighting is flat or over-exposed in Rooms 4 and 5, and monochrome in Level 1.**
   - **Room 4:** the high ambient light plus a light grey floor and ceiling wash out the contrast. It does not read as a dark forensics lab (`L4_start.png`).
   - **Room 5:** very bright and almost shadowless, with ambient close to white, so it reads as an empty render (`L5_start.png`).
   - **Level 1:** the walls, floor and ceiling are all the same tan-brown, so nothing separates them (`L1_bedroom_start.png`).
   - **Emissive ceiling panels** in Rooms 3, 4 and 5 clip to pure white rectangles. With no bloom they look like holes rather than lights.
4. **Reflection probes are broken in Rooms 3 and 4.** Their probes are set to *Baked* but were never baked: no probe textures exist except for Level 1 and Room 2. Metal surfaces, made metallic by `SoftRealismMaterials`, therefore reflect the default outdoor sky inside a closed room. Room 5's probe is *Realtime*, which renders six faces at load.
5. **Colour clashes with the cyber direction.** Room 2's Kenney pink rug, salmon desk chair and pink lounge chair, the beige oversized bookcase, and Level 1's red sofa and chair are pastel "home kit" colours (`L2_start.png`).
6. **Screens and light fixtures look unfinished.**
   - **Room 2:** its ceiling "lights" are bare cubes.
   - **Monitors:** several are blank grey or white when idle. These are Room 2's main monitor, the Level 1 bedroom pair and some Room 3 side screens. The glow lights exist, but the screens themselves have nothing on them.
7. **Bare walls and ceilings in the cyber rooms:** no skirting, trims, cable trays, acoustic panels, glass or windows. Room 3 is the strongest room, but its walls are a single flat navy.
8. **Few ambient animations.** Doors (Level 1 only, 3) and `Openable` drawers and cabinets (2 to 7 per room) already ease smoothly. Nothing else moves: no screen idle loops, LEDs, clocks or fans, apart from in the menu backdrop. Rooms 2 to 5 have no door that opens.

### Already good (keep)
- Room 3's colour direction: dark navy, cool ceiling spots, a warm case-wall spot and cyan screen glows. Use it as the reference room.
- Contact shadows, soft shadows on the main lights, and the box-projected probes in Level 1 and Room 2.
- `AtmosphereDirector` (tension dim and vignette), `InteractHighlighter` (cyan rim plus breathing pulse) and the eased door and drawer motion.
- The UI system: one `UIKit` palette, angled HUD buttons, `UISoftDepth`, `PopupAnimator`, the results count-up, a loading screen with room previews, and a cinematic menu backdrop.

## Prioritized improvements

Order follows your priorities. Effort: S is under half a day, M is about a day, L is several days. "Builder" means the change goes into the editor tool that generates the room, because changes made by hand in a scene are lost when that tool runs again (see risks).

### Priority 1: Lighting
| # | Change | Where | Effort |
|---|---|---|---|
| 1.1 | **Bake the reflection probes** in Rooms 3 and 4, and switch Room 5's probe to Baked. This fixes the sky reflections on metal and removes Room 5's load-time render. | scenes + `RoomPolish` | S |
| 1.2 | **Per-room lighting pass** toward "dark, readable, cyan accents". Lower the ambient light in Rooms 4 and 5. Darken floors and ceilings one or two steps so the walls separate from them. Pools of light under the ceiling spots. One warm key light per room on the case or evidence wall. Cyan glow only around tech and interactive objects. | `RoomPolish` | M |
| 1.3 | **Light fixtures that look like lights:** a recessed panel with a frame and a lower, non-clipping emission instead of a white rectangle. Replace the Room 2 cubes with panel or pendant fixtures. | builders | S–M |
| 1.4 | **Screens on:** every visible monitor shows emissive content (lock screen, dashboard, log feed or wallpaper). Key stations keep their existing shadowless glow light. No new shadow-casting lights. | builders / `EnvironmentDressing` | S |
| 1.5 | **Level 1:** stays a warm home (that is the story), with a separate ceiling, wall and floor value plus skirting. The upstairs Investigation Station becomes the one cool-lit, cyan-monitor area. It marks the step into the investigation world. | `RoomPolish` + Game scene | S–M |
| 1.6 | **Post-processing** (see decision B): ACES tonemapping, a mild colour grade per room, bloom so screens and fixtures glow, and vignette. Ambient occlusion only on High and above. Effects are scaled by quality tier, off on Low and Very Low, and on Android only up to Medium. `AtmosphereDirector`'s own vignette is kept and toned to match. | camera + small script | M |
| 1.7 | *(Optional, phase 2)* **Bake lightmaps** with Mixed lights in Baked Indirect mode: soft bounce light and real ambient occlusion in corners. It also cuts Level 1's GPU load, as `Performance.md` already recommends. `AtmosphereDirector` still dims the direct light. See decision C. | all rooms | L |

### Priority 2: Rooms that feel like real cybersecurity workplaces
| # | Change | Effort |
|---|---|---|
| 2.1 | **Procedural texture set made in the editor** (team's own work, no downloads). Wood grain, brushed metal, fine plastic, carpet, floor tile, painted wall, ceiling tile and glass, each 512 px, mostly as detail and normal maps on the existing Standard materials so the colours and palette stay as they are. Kenney materials get the textures through `SoftRealismMaterials`. | M |
| 2.2 | **Bevelled-box mesh** generator (chamfered edges, 1 or 2 segments) replacing the plain cube mesh on builder-made desks, cabinets, monitors, racks and panels. Same transforms and colliders, much softer silhouettes. Done in the builders, so a rebuild keeps it. | M |
| 2.3 | **Palette clean-up.** Room 2's rug, chairs and bookcase move to charcoal, navy and warm-wood tones. Pastel Kenney colours are toned down. Rule: cyan = tech or interactive, amber = warning or evidence, warm wood = human touch. | S |
| 2.4 | **Props by room.** Everything fictional, `.example.invalid` only. Each prop goes through `EnvironmentDressing`'s existing overlap, room-bounds and walkability checks.<br>**Room 2:** a second wall monitor, a network switch, an ID badge and lanyard, sticky notes, a shredder, a blinds window with a night-city backlight.<br>**Room 3:** wall panelling and acoustic panels, ceiling cable trays, a glass partition, glass-door server racks.<br>**Room 4:** evidence bags, a write-blocker, a drive dock, an anti-static mat, labelled evidence lockers, a tool pegboard.<br>**Room 5:** a projector and screen, posters, cable management; a quieter ceiling grid. | M–L |
| 2.5 | **Architecture:** skirting and trims, door frames with signage, wall trims at desk height (Room 2 already has a cyan line). | S |

### Priority 3: Animation
| # | Change | Effort |
|---|---|---|
| 3.1 | **Monitor wake:** when the player approaches, a station's screen fades from standby to its desktop (emission and UV only). | S |
| 3.2 | **Idle life,** one cheap shared script each: scrolling log screens (UV scroll), blinking server LEDs, a wall-clock second hand, the Level 1 ceiling fan, one gently flickering fixture in Room 3 (reusing `ScreenFlicker`). | S |
| 3.3 | **Furniture feel:** drawer and cabinet open with a small overshoot and settle, plus sound. Door handles turn. The chair swivels when you sit (the existing `Openable` and `Door` timings stay). | S–M |
| 3.4 | **Room entrance doors** in Rooms 2 to 5 open on level complete as a short beat before the results screen. This touches flow, so it only goes in if you want it. | M |
| 3.5 | **Interaction feedback:** a short hover tick sound and a pick-up "fly to inventory" motion. The highlight itself stays as it is. | S |

### UI (lower priority: the system is already consistent)
- After any lighting or prop change, re-render the **level previews** (`LevelPreviewTools`) and rebuild the **menu backdrop** (`MenuBackdropBuilder`). Otherwise the loading screen and menu show the old rooms. Required, small.
- Computer and phone: a subtle glass sheen and light scanline on the world-space screens, plus a boot fade when sitting at a terminal.
- Level complete and ranking: add a light burst behind the rank badge with the existing count-up. Otherwise keep.
- A full screen-by-screen capture of the menu, loading, pause, computer, phone, case review, Q&A, results and ranking will be done during implementation, to check the new post-processing does not wash out UI text. Screen-space overlay UI is not affected by camera effects, but world-space screens are.

## Assets: improve or replace

| Asset | Verdict | Why |
|---|---|---|
| Project materials (`R2_`–`R5_`, `L1_`, `CR_`, `SetDressing/`) | **Improve** | Add the detail and normal textures, tune smoothness. Colours stay. |
| Kenney Furniture Kit models (desks, chairs, shelves, kitchen and so on) | **Improve** | Good low-poly shapes. Recolour and texture through `SoftRealismMaterials`. |
| Room 5 `R5_*` OBJ models | **Improve** | Team-made, fine shapes. Texture and contrast only. |
| Builder-made cube furniture in Rooms 3 and 4 | **Improve** | Swap the cube mesh for the bevelled mesh; keep the layout. |
| Room 2 ceiling cube lamps, emissive ceiling rectangles | **Replace** | They don't read as lights. |
| Kenney `computerScreen` and blank screen faces | **Replace** with a thin-bezel monitor mesh plus screen content | The main tech prop players stare at. |
| Room 2 pink rug, lounge chair and desk chair colours | **Replace** colour | They clash with the direction. |
| `Phone.fbx`, `inkpen.fbx`, `CaseFolder.png`, `papers.png` | **Replace** with team-made versions (recommended) | **Unknown source and licence** (per `ASSET_INVENTORY.md`). A risk for a submitted capstone. |
| UI kit sprites, fonts, `UIKit` | **Keep** | Consistent and licensed. |

## Performance risks
1. **Forward rendering and realtime lights.** Every extra light that touches a big wall or floor redraws it. Level 1 is already GPU-bound on the project laptop (Ryzen 5 4500U, integrated GPU): 12.6 ms average, about 23 ms p95. **Rule for this work:** no new shadow-casting lights, glow lights short-range and shadowless, and add before-and-after benchmarks with the existing `Build Benchmark Player`.
2. **Post-processing on integrated GPUs and Android.** Bloom and AO are full-screen passes. They will be scaled by quality tier: AO High and above only, bloom off on Low and Very Low. They are measured on the laptop before being enabled by default.
3. **Lightmaps (if chosen).**
   - Bake time, about 10–30 minutes per room. Lightmap memory on Android.
   - Kenney FBX need *Generate Lightmap UVs*, which means a reimport.
   - Above all, **every builder re-run (for example `RoomInvestigationBuilder`) makes the lightmaps stale until they are re-baked.**
4. **Draw calls and materials.** Rooms have 316–636 renderers, and the menu backdrop has 1,496 with 45 lights. Textures must stay *shared* across materials, so static batching keeps working (most objects already have the Batching Static flag). Each new prop adds draw calls, so props are grouped and small items stay without colliders.
5. **Texture memory.** About 8 textures plus normal maps at 512 px with compression is roughly 3–5 MB, which is fine. No 2K or 4K textures.
6. **Builders overwrite scene edits.** `RoomPolish` sets fixed light values, `EnvironmentDressing` replaces `SetDressing`, the room builders reset colours, and `RoomInvestigationBuilder` rebuilds the Investigation roots. All changes must go into these tools, not be made by hand, or the next rebuild undoes them.
7. **Menu backdrop.** It is a copy of the rooms (45 lights). It must be rebuilt after the changes, and it needs a separate frame-time check because it runs behind the menu UI.

## Proposed phases
1. **Lighting** (1.1–1.5, plus 1.6 once decision B is made), then the preview and backdrop refresh, benchmark and test run.
2. **Materials and shapes** (2.1–2.3, 2.5).
3. **Props and animation** (2.4, 3.1–3.3, 3.5).
4. **Optional:** lightmap baking (1.7) and entrance doors (3.4).

After each phase: the EditMode tests (354), Play-mode checks of each modified scene, the touch tour for screenshots, a benchmark comparison, and a change report. No mechanics, scripts' behaviour, level progression, question data or Supabase data are touched. No files are renamed or deleted.

## Decisions needed before implementing
- **A. Room 5:** should it stay a bright, daylight campus Mac lab (made more contrasty), or move toward the dark cyber look like the other rooms? *Recommended: stay bright, add contrast.*
- **B. Post-processing:** can I download Unity's **Post Processing** package (`com.unity.postprocessing`, from the Unity registry, about 1 MB)? The alternative is a small in-house camera effect (tonemap, grade, vignette, simple bloom, no AO) with no download. *Recommended: the package. It is mature and gives AO.*
- **C. Lightmap baking (phase 4):** yes or no? It looks best and runs faster, but you must re-bake after any room rebuild.
- **D. Unknown-licence assets** (`Phone.fbx`, `inkpen.fbx`, `CaseFolder.png`, `papers.png`): should I replace them with team-made versions?

Also: the Unity editor is open. Phases 1–3 can be done through the open editor. Only the batch-mode test run needs it closed.

## Progress
- **2026-12-16: 2.1 Surface textures done.** Generated in the project, no downloads needed. See `Docs/SurfaceTextures.md` and the `after_*.png` screenshots in `Docs/Visual_Assessment_2026-12-16/`.
- **2026-12-16: Lighting pass done** (1.1, 1.2, 1.5, 1.6). See `Docs/LightingPass.md` and the `lit_*.png` screenshots.
- **2026-12-17: Light fixtures and screens done** (1.3, 1.4). See the second part of `Docs/LightingPass.md` and the `fix_*.png` screenshots. Item 1.7 (lightmaps) is still open.
- **2026-12-17: Room 2 rug, chairs and books recoloured** (2.3, Room 2). See the last part of `Docs/LightingPass.md`.
