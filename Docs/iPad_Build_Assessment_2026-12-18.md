# Scam Sense on iPad: what the trial needs

**Date:** 18 December 2026
**Status:** inspection only. Nothing in the project was changed.

## 1. What already works for iPad

The Android conversion (December 2026) already made the game touch-ready, and that code is not Android-specific. Touch mode switches on through Unity's `Application.isMobilePlatform`, which is also true on iPad.

- **Controls:** virtual joystick, drag to look around, USE / JUMP / HINT / NOTEBOOK / MENU buttons, and touch on the phone, computer screens, keypads and the Case Report.
- **Screens:** canvases are resized for touch, there is a pause when the app goes to the background, and quality and frame-rate limits are lowered for mobile (`MobileRuntime`).
- **Online:** Supabase uses `https`, which Apple requires, and email accounts sync between devices like the phone build.
- **Windows-only code is already switched off for other platforms:** the profile-picture file picker (its button hides) and the old-name save import.
- **No native plugins** need porting. The only plugin folder is `Plugins/Android` (a manifest that iOS ignores).
- **Video:** the menu video is an `.mp4`, which plays on iOS.

**4:3 check.** iPads are 4:3, not 16:9. The touch test program played the whole of Level 1 in a 1280×960 window with 0 errors. The HUD, the joystick and buttons, the keypad, the Case Report and the results screen all fit.

## 2. What needs changing in the game

| # | Change | Why | Size |
|---|---|---|---|
| 1 | Fit computer screens to the width as well as the height | At 4:3 the camera fills the monitor vertically, so the inbox's left edge and the "Exit computer" button are cut off | Small; also helps PCs with 4:3 or 16:10 monitors |
| 2 | An iOS build script (`Tools/Scam Sense/iOS/Build Xcode Project`), like the Android one | Sets the bundle ID, version, landscape only, iPad target, icon and minimum iOS, then exports the Xcode project. Only iOS fields change in the settings, so the PC and Android builds are not affected | Small |
| 3 | iPad-sized checks of every level and menu with the touch test program at 4:3 | Level 1 is checked; Levels 2–5 and the menus aren't yet | Medium (mostly waiting) |
| 4 | Profile picture on iPad | It needs a photo-picker plugin. Until then the button stays hidden, as on Android | Optional |

No major architectural change is needed.

## 3. What can't be done on this PC (Apple requirements)

1. **The iOS Build Support module isn't installed** in Unity 6000.0.38f1 (only Windows and Android are). It's a large download from Unity Hub. Without it, Unity can't even export the Xcode project.
2. **An IPA can only be built on a Mac with Xcode.** Windows can export the Xcode project but can't compile or sign it. Options:
   - a Mac you can borrow (school lab, team member);
   - a rented cloud Mac;
   - Unity Build Automation (paid, but it builds iOS from the repository).
3. **Signing needs an Apple account:**
   - **Free Apple ID:** Xcode can install the game on your own iPad over USB. The app stops opening after 7 days until you reinstall it.
   - **Apple Developer Program (US$99/year):** needed for TestFlight, which installs on any iPad through a link, for a year-long certificate, and for the App Store.
4. **Testing on a real iPad** needs that Mac and iPad. Here I can only test the iPad screen shape with the PC touch test program.

## 4. Keeping the PC version safe

- **Don't build from this folder.** Switching this project to the iOS platform would reimport every asset and change the editor's active platform.
- **Recommended:** a separate copy, `Desktop/ScamSense_iPad`, without `Library`, `Builds`, `Logs` and `Temp` (about 0.4 GB before Unity rebuilds its cache). The iOS switch and export happen only there.
- **A git branch isn't enough:** most of the current work isn't committed yet, so a new branch wouldn't contain it, and I won't switch branches in this folder.
- **Shared fixes:** fix #1 also benefits the PC version. It can be made here and copied over, or made only in the copy.

## 5. Proposed order

1. You install **iOS Build Support** in Unity Hub (Installs → 6000.0.38f1 → Add modules → iOS Build Support), or allow me to.
2. I make the `ScamSense_iPad` copy.
3. In the copy, I add fix #1, the iOS build script and the iPad-sized test runs.
4. I export the Xcode project from the copy.
5. On a Mac, you (or I, given access) open it in Xcode, sign with your Apple ID, and install it on the iPad. Step-by-step instructions will come with the export.
