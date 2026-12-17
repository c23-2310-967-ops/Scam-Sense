# Surface textures (2026-12-16)

Item 2.1 of `Visual_Assessment_2026-12-16.md`. Before this change, every room material was a flat colour. Wood, metal, fabric, walls and floors now have a texture, and their colours stay the same.

## What changed
- **11 surface textures, made by the project itself.** There are no downloads and no licence questions. All are 512 px and seamless, each with a matching normal map, in `Assets/Textures/Surfaces/` (6 MB of PNG source, compressed on import).
  - The surfaces are wood, metal, fabric, carpet, leather, wall, ceiling tile, floor, plastic, paper and cork.
  - Each one is a grey detail map: 0.5 grey means no change, and its average is exactly 0.5, so every material keeps its average colour.
- **New shader `ScamSense/Surface`** (`Assets/Resources/Shaders/ScamSenseSurface.shader`).
  - It uses the same lighting as Standard, plus the texture projected from three sides.
  - The texture follows each object's real size, so it doesn't stretch on scaled cubes. It moves with doors and drawers, and it needs no UVs.
  - It uses the same property names as Standard (`_Color`, `_Glossiness`, `_Metallic`, `_EmissionColor`), so the room builders, `RoomPolish`, `PocketPhone` and `AtmosphereDirector` work unchanged.
- **143 project materials** were switched to the new shader. Their colour, smoothness, metallic and emission values were kept.
- **Kept on Standard: 102 materials.** These are screens, LEDs, light panels, glass, pictures, the player character, clocks, strings and pins, floor seams, ceiling grids and plants.
- **Kenney models:** `SoftRealismMaterials.cs` (importer version 2 → 3) now gives their materials the same textures.
  - Wood, metal, fabric and walls get their own texture.
  - Some models use an unexpected material, so they get a different texture: cardboard boxes get paper, plant pots and monitors get plastic, and white appliances get plastic.
- **Level preview images** were re-captured, so the menu and loading screen show the textured rooms.

## Tool
**Tools › Scam Sense › Visual Style › Apply Surface Textures** regenerates the textures, converts the materials and reimports the Kenney models. It is safe to run again. The room builders only create materials that are missing, so rebuilding a room keeps the textures.

To fine-tune one material, select it and change the four *Surface texture* sliders:
- **Tiles per metre** sets the size of the pattern.
- **Colour variation** sets how much the texture lightens and darkens the colour.
- **Bump strength** sets how strong the surface relief is.
- **Smoothness variation** sets how much the shine varies across the surface.

To change a whole surface type, edit `Look` in `Assets/Editor/SurfaceTextures.cs` and run the tool again.

## Files
| File | Change |
|---|---|
| `Assets/Editor/SurfaceTextures.cs` | **New.** Texture generator, material classification, menu items. |
| `Assets/Resources/Shaders/ScamSenseSurface.shader` | **New.** The surface shader. |
| `Assets/Textures/Surfaces/*.png` | **New.** 22 textures. |
| `Assets/Editor/SoftRealismMaterials.cs` | Kenney materials get the surface texture; importer version bumped. |
| `Assets/Materials/**.mat` (143) | Shader switched; texture and slider values added. |
| `Assets/Art/LevelPreviews/*.png` | Re-captured. |

No scenes, scripts that run in the game, levels, questions or online data were changed, and no files were renamed or deleted. Backups of every material, the importer script and the old previews are in `Backups/2026-12-16_before_textures/`.

## Tested
- **Shader:** it compiles with no errors and is supported on this PC.
- **Visual check:** all five rooms were rendered before and after, from the player's start and in close-up. The textures sit on the right surfaces. Two problems were found and fixed: cardboard boxes, plant pots and Room 2's monitor were wrongly showing wood grain or brushed metal, and white walls looked blotchy.
- **Tests:** EditMode tests: **373 / 373 pass** (run in the open editor).
- **Play mode:** Room 3 entered Play mode with no console errors; 278 material slots use the new shader at runtime.

## Not tested / known limits
- **Frame rate:** not measured. The shader takes 6 texture reads per pixel instead of Standard's 1, which is usually cheap on a PC. Check it with **Tools › Scam Sense › Performance › Build Benchmark Player**, especially on integrated graphics and Android (Medium quality).
- **Android:** an Android build was not made.
- **Play-mode screenshot:** this check only captured a cutscene or sky camera, not the room. The room look was checked with editor renders instead.
- **Wood grain on doors** runs horizontally; real doors usually have vertical grain. Small and cosmetic.
- **Menu backdrop:** uses the same materials, so it picks up the textures automatically. It was not rebuilt or viewed.
- **Lighting:** lighting items 1.1–1.6 from the assessment (bake the reflection probes, room light retune, post-processing) are not done yet. Textures show best once those are in.
