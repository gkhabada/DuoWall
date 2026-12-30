# Changelog

## 6.5.5

- Keep playback working when Windows still reports the path to a deleted previous picture, including during recovery.
- Restore a solid desktop color on exit or Restore. Keep available per-display originals if another screen lost its picture.

## 6.5.4

- Compare the current, automatic and theme layouts in one Arrange preview. Only Apply saves an arrangement.
- Simplify the widget editor by removing the position grid and color picker. Double-click a widget in the preview or press Ctrl+Enter on its name to zoom in.
- Set background opacity from 0% to 100% per widget and display. Keep text, hands and active markers clear while fading panels and artwork.
- Preview changes while dragging, reset either opacity slider independently or undo the last change. Existing background switches map to 0% and 100%.

## 6.5.3

- Adjust opacity independently for each clock, calendar, sun and prayer widget on each display. The slider covers 20% to 100% in 1% steps, with live preview, reset and undo.
- Keep existing profiles at 100% by default. The editor keeps guides and selection outlines visible even at low opacity.

## 6.5.2

- Fix a false failure in the widget guide tests on narrow build desktops. Check both inline and footer measurements and the exact caption width threshold. Editor behavior is unchanged. Check widget color fades at a fixed point on the animation timeline.

## 6.5.1

- Show temporary alignment guides and equal gaps in the widget editor. Enable soft snapping or use Ctrl while dragging. Esc cancels the move.
- Back up local settings before an MSI upgrade and check them on first launch. Portable builds take the snapshot on first launch with an existing profile.
- Read each display independently and recover missing widget records from a valid local copy. Keep valid edits and disabled widgets.
- Remember display models and reuse widget settings after a Windows display ID change only for unique matches.
- Toggle the calendar, sun and prayer backgrounds independently, just like the clock.

## 6.5.0

- Refresh all 15 existing widget themes and add Mountain sunset and Surf. Ice now uses the Aurora design.
- Match the width of all four widgets at the same scale. Apply a complete layout or change a single style without resetting its position.
- Toggle the clock background per display for digital and analog clocks. Previous profiles keep their style numbers.

## 6.4.4

- Align prayer names to the left and times to the right across all 15 list styles, including the highlighted row.

## 6.4.3

- Detect JPEG, PNG and BMP data independently of the supported file extension, without modifying original images.
- Explain skipped files in Settings → Folders. Keep the inline count with an ⓘ icon. Show up to five reasons on hover and the full list in a separate window on click, with a shortcut to File Explorer.

## 6.4.2

- Use a single workflow for branch pushes. Release builds run the same tests once and package the application in the same run.
- Keep publication separate from compilation and testing. Only the release job can write to the repository.

## 6.4.1

- Check all five wallpaper transitions at fixed points in the animation, even when the test machine skips frames.
- Verify three, four and five gallery columns on small and large displays.

## 6.4.0

- Navigate six settings sections in a sidebar. Remember the last section until exit and respect the Windows animation preference.
- Keep the city selector arrow aligned to the right, show the prayer schedule source below the city and move desktop menu help to the info button.
- Choose from the same 15 styles for each widget. Set color and size independently on each display, or apply one style to all four widgets. Sizes range from 25% to 150% in 5% steps.
- Keep earlier settings files intact. Existing sizes above 150% migrate to 150%.
- Show only enabled widgets in **Current**. Match the editor's docked sunrise and sunset placement to the monitor.
- Preview 14 redesigned themes in portrait or landscape before applying a layout. Keep Solar Path unchanged.
- Keep saved positions and scales when switching widget styles. Highlight overlaps and let the user choose when to rearrange widgets.
- Animate changing digital clock digits with Lift, Roll or Fade, or turn the effect off per display. Ease transitions in and out and respect reduced motion.
- Preserve the clock position when toggling it, including when it overlaps another widget.
- Match card corners, inset spacing and prayer highlights within themes. Improve light glass contrast and keep the Golden Hour glow inside the widget.
- Give Glint and Ice month views rounded corners and mark today with a ring in Rings.
- Keep desktop icons visible during wallpaper changes by using Windows transitions when a separate background layer is unavailable. Reuse stationary widget surfaces.

## 6.3.0

- Search locations by name or region in English or Russian. Sun and Prayers remember separate choices and up to five recent places per display. Existing widget layouts carry over.
- Add 1,155 solar locations with local UTC offsets and polar day/night handling. The system clock and calendar stay on PC time.
- Expand offline prayer schedules to 110 places. Display source, coverage and missing dates. Handle night prayers after midnight. See [source details and limits](docs/Locations.md).
- Keep the new frame visible while Windows finishes switching wallpapers to prevent the previous photo from flashing back.

## 6.2.0

- Preview collision-free widget arrangements, inspect details, undo placement and keep custom geometry when changing styles.
- Add settings navigation, clearer playback and tray actions, fit and transition previews, and more legible calendar, daylight and prayer labels.
- Place transitions and widgets behind the icon list on compatible raised desktops. Keep the existing desktop fallback.

### 6.1.0 · Included in 6.2.0

- Add local prayer schedules for 27 Dagestan locations and separate sunrise and sunset estimates, including linked and standalone layouts for all 15 styles.
- Add experimental skyline clipping that hides the clock when there is no suitable edge.
- Add an optional per-user desktop menu command to advance one screen using the existing rotation. Preserve the 6.0 widget file on migration.

### 6.0.0 · Included in 6.2.0

- Add 15 offline widget presets with independent clock and calendar controls per display, preview dragging, regional contrast and optional fade-in.
- Use small, non-interactive windows behind desktop icons on compatible Explorer layouts. Keep preview support on other desktops.
- Compare styles on the selected display, position widgets with nine anchors or arrow keys and try transitions in Settings without advancing the slideshow.
- Keep widgets on connected displays during a paused layout change and protect unreadable widget settings from accidental overwrite.
- Finish the current transition before processing the last repeated wallpaper shortcut.

### 5.2.0 · Included in 6.2.0

- Match hue, saturation, warmth and brightness across displays using the existing local color cache. Matching is optional and disabled on first use.
- Share shuffle progress across timer and button changes on each display. Prioritize skipped images when shared folders become less constrained.
- Add Drift and Bloom to the transition picker. Keep existing effect numbers, including Off, and avoid adjacent repeats in Random.
- Isolate UI tests from the Windows wallpaper service. Verify the installer upgrade path and the embedded startup helper's version metadata.

## 5.1.0

### Using DuoWall

- Start with a local folder and check the preview before applying wallpapers. No machine-specific photo library or prebuilt preview cache is required.
- Choose English, Russian or the Windows language in Settings.
- Import a previous settings export on another PC and pick replacement folders for missing paths. Existing local profiles remain compatible.

- Recover from unreadable display assignments using orientation defaults and a warning. Keep valid rows when other entries are malformed.

### Distribution

- Check .NET Framework 4.8 locally during MSI setup. Clean up the installed copy's startup entry on full removal when possible.

- Added a per-user Windows x64 MSI, a portable ZIP and SHA-256 checksums.
- Added a Visual Studio solution, offline PowerShell builds, isolated tests and illustrated guides in English and Russian.
- Added GitHub workflows for tests and packaging. Publication remains manual.
