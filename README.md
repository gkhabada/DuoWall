![DuoWall — independent wallpapers for Windows](docs/assets/banner.png)

**English** · [Русский](docs/README.ru.md)　 | 　[Releases](https://github.com/gkhabada/DuoWall/releases) · [What's new](CHANGELOG.md) · [Build from source](#build-from-source)

# DuoWall

Give each monitor its own slideshow. Choose one folder for the whole desktop or give your portrait display a collection of its own. DuoWall follows the display layout in Windows and previews your choices before the first change.

**Windows 10 / 11 x64** · **.NET Framework 4.8** · **Offline** · **English / Русский** · [MIT](LICENSE)

![DuoWall preview with two landscape monitors and a portrait monitor](docs/screenshots/three.png)

[One display](docs/screenshots/single.png)　·　[Landscape + portrait](docs/screenshots/actual.png)　·　[Two landscape](docs/screenshots/wide.png)　·　[Two portrait](docs/screenshots/portrait.png)　·　[Stacked displays in dark mode](docs/screenshots/stacked.png)

<details>
<summary>Watch an example of alternating displays</summary>

![Simulated transitions between DuoWall previews](docs/assets/switch.gif)

The demo uses illustrations and simulated display layouts. Wallpaper collections are not included.

</details>

## Get started

Choose a file under **Assets** in [DuoWall 6.5.5](https://github.com/gkhabada/DuoWall/releases/tag/v6.5.5) or [build from source](#build-from-source).

| Package | What to do |
| --- | --- |
| `DuoWall-6.5.5-win-x64.msi` | Install for your account and open DuoWall from Start. |
| `DuoWall-6.5.5-win-x64-portable.zip` | Extract the whole folder and open `DuoWall.exe`. No setup required. |

**DuoWall 6.5.5 is unsigned.** Compare the output of `Get-FileHash .\DuoWall-6.5.5-win-x64.msi -Algorithm SHA256` with the corresponding entry in `SHA256SUMS.txt`. For the portable build, use the ZIP filename. A checksum alone cannot verify the publisher.

[Code signing policy](CODE_SIGNING.md) · [Privacy policy](PRIVACY.md)

1. Click **Choose folder** on the [welcome screen](docs/screenshots/welcome.png). Choose a local folder with JPEG, PNG or BMP files. Put them directly in that folder.
2. Check the preview. In **Settings → Folders**, choose folders by orientation or override the choice for an individual display. Use Windows **Extend** mode for independent backgrounds.
3. Pick an interval and click **Start**. Closing the window keeps the slideshow running. The tray exit command restores the previous background when available.

### Skipped photos

DuoWall checks the contents of `.jpg`, `.jpeg`, `.png` and `.bmp` files. A PNG named `photo.jpg` works without renaming it. Other extensions are ignored. The limits remain 64 MB, 80 megapixels, 16,384 pixels per side and an aspect ratio of up to 8 to 1.

In **Settings → Folders**, hover over **Skipped** or the ⓘ next to the count to see up to five file names and reasons. Click to open the full list in a separate window and choose **Show in File Explorer**. A folder shared by several monitors is counted once. The list is kept in memory and disappears when no files are skipped.

## Make it yours

| Goal | How it works |
| --- | --- |
| Keep one screen still for longer | Alternate screens. With a 10-minute interval and two displays, the first changes after 10 minutes and the second after 20. |
| Share a collection | Each display has its own queue. DuoWall checks for identical files, even under different names. Provide at least one distinct photo per display and extras for rotation. |
| Match the light | Optional local analysis uses the pixels to estimate brightness and color. The time-of-day filter follows the PC clock. |
| Stay focused | Pause for full-screen video, games or battery use. Choose a transition or switch effects off. Smooth transitions depend on Windows desktop support. |
| Change your setup | Rotate, add or disconnect a display. Automatic folders follow orientation. An override stays with its monitor. |

### Settings and widget styles

The [settings sidebar](docs/screenshots/widgets-settings.png) keeps all six sections in view. Use ↑ and ↓ when the sidebar has focus. Changes apply automatically. Close settings with **×** or **Esc**. DuoWall remembers the last section until you exit.

Each widget has its own style, size and opacity. Choose from [17 styles](docs/WidgetThemes.md), or use **Style all** for a matching set on one display. Use **Background opacity** (0–100%) to fade just the panel behind the clock, calendar, sun or prayer times. At 0% it disappears. At 100% it has the original appearance of the style. **Current** shows only enabled widgets. **Preview** lets you try a style before turning a widget on.

![Independent widget styles on a sample display](docs/screenshots/mixed-editor.png)

In **Widgets → Clock → Digital**, choose **Lift**, **Roll**, **Fade** or **Off**. Only changing digits animate, easing in and out over 340–460 ms. Turning the clock off and on keeps its saved position even if another widget shares that space. Each display remembers its own choice. The effects respect Windows animation settings and are disabled in high contrast and remote sessions.

With transitions enabled, widgets in **Auto** mode blend between light and dark colours as the background changes. Manual colours stay fixed. If a full-screen effect could cover icons or widgets, Windows handles the wallpaper transition. In that case colour timing is approximate and the selected DuoWall effect runs in the app preview.

### Locations and schedules

In **Widgets**, select a display, choose **Sun** or **Prayers** and click the city. Search in English or Russian by name or region. Each display remembers two independent locations and five recent choices.

Sunrise and sunset cover **1,155 locations**. Prayer schedules cover **110**. Moscow and 17 more cities have 2026 tables. Tatarstan and Bashkortostan also have 2027 tables. Dagestan tables are undated. [Data sources and limitations](docs/Locations.md).

### Preview and alignment

- While paused, new photos stay in preview until you resume.
- Widget names open the controls. Use the switches to enable widgets. Double-click a widget in the preview or press Ctrl+Enter on its name to zoom in without changing its size on the desktop.
- **Guides** is the default for all displays. While dragging, dashed lines show nearby edges or centers. Solid lines indicate alignment. The attached sun moves with the clock.
- Gold marks compare the two gaps between three widgets in a row or column. They turn solid when the gaps match to the nearest screen pixel. The measurements appear beside the marks or below the preview when space is tight.
- Hold **Ctrl** to snap in **Guides**, or to move freely in **Snap**. **Off** disables both guides and snapping. **Esc** cancels a drag. Only dropping the widget saves its new position.
- **Arrange** previews a layout for the selected display. It may reduce sizes to avoid collisions. **Apply** saves it, **Undo** reverts the last widget edit in the current session. Manual overlaps remain possible and are highlighted.

- **Prayers** shows the next prayer, a row or a list. Check the source and date coverage. A plus sign marks a prayer after midnight.
- **Sun** can follow the clock or use an independent progress line or arc. Estimates ignore terrain. Times follow the selected city. The regular clock uses your PC's local time.
- **Behind the horizon** is experimental. DuoWall looks for a continuous skyline and hides the clock on unsuitable photos. Move the outline in the preview or disable the effect to keep the clock visible.
- **Settings → System** can add a per-user desktop menu command. In Windows 11 choose **Show more options**. During playback it advances one eligible display at a time using the timer's rotation. When stopped, it opens DuoWall. Disable the command before moving the portable folder.

[Prayer times](docs/screenshots/prayer-61.png) · [Sunrise and sunset](docs/screenshots/solar-61.png) · [Style gallery](docs/screenshots/widgets-en.png) · [Clock editor](docs/screenshots/widgets-clock.png) · [Calendar editor](docs/screenshots/widgets-date.png) · [Compare styles](docs/screenshots/widgets-compare.png) · [Transitions](docs/screenshots/widgets-settings.png)

### Set up widgets

1. Open **Widgets**, select a display and enable the clock, calendar, sun or prayer times. The editor enlarges the selected display.
2. Drag a widget in the preview. Tab to the selected widget button and use the arrow keys to fine-tune its position. Previously saved colors and positions are preserved. Sizes range from 25% to 150% in 5% steps. Click the percentage to reset to 100%. Set **Opacity** from 20% to 100% for each widget on each display. Lower values fade both text and background. Click either opacity percentage to reset that slider to 100%. Existing background settings are preserved. See [profile compatibility](docs/WidgetThemes.md) before downgrading.
3. Click the style name below the opacity sliders. Compare **Current** and **Preview**, then select **Use style**. Press Esc to go back without saving. The arrows beside the style name apply adjacent styles immediately. Changing styles preserves saved positions and scales. If widgets overlap, the preview highlights them. Drag a widget or choose **Arrange** to adjust the layout.
4. **Style all** copies the selected style to the other three widgets on this display, including disabled ones. Colors and visibility stay independent. **Undo** reverts the last edit.
5. Select a widget, then choose **Arrange** under the preview. **Current** shows your saved layout. **Auto** keeps each style and may shrink widgets to fit. **Theme layout** uses the selected widget’s style and changes the format, size and position of all four widgets on this display, including disabled ones. Colors, opacity, cities and visibility stay as set. Choose **Apply** to save or press Esc to cancel.

[Example styles in landscape](docs/screenshots/themes-wide.png) · [Portrait](docs/screenshots/themes-tall.png)

The first edit writes a separate `widgets-v64.txt` profile. Earlier files stay intact. All four widgets inherit the previous display style and color. The previous 175% size becomes 150%.

In Settings, select **Preview wallpaper transition** to try an effect in a thumbnail without changing the wallpaper or queue.

Start the slideshow to put widgets behind desktop icons. They stay on the desktop during a manual pause. Restoring the Windows background or exiting removes them. If Explorer lacks separate wallpaper and icon layers, only the preview is available. Widgets start disabled and never appear over app windows.

**Transition** controls DuoWall effects across displays. The native fade depends on Windows settings. Widgets no longer fade out and back in on wallpaper changes. Automatic contrast and horizon alignment still respond to each image.

- Turn on **Match colors and brightness** to consider the other displays together. DuoWall compares dominant colors, brightness, saturation and warmth. For near-grey photos, brightness matters most. The option starts off on new profiles. Existing preferences are preserved.
- In shuffle mode, individual changes and group changes draw from the same queue for each display. A photo in use on another display may have to wait. If no unused choice is free, DuoWall can reuse a photo and prioritize the postponed ones when they become available.
- Try **Drift** for a subtle moving crossfade or **Bloom** for a soft reveal from the center. **Random** rotates among five effects without consecutive repeats. **Off** leaves the transition to Windows.

## Moving to another PC

Export settings, copy your photos separately, then import the settings on the new PC. Review the folder paths before applying. DuoWall asks for replacements if a folder is missing. Configure display-specific folders and widgets on the new machine. Startup remains a local choice.

### Restoring the Windows background

DuoWall restores a solid Windows background when you choose Restore or exit. Pausing keeps the current pictures.

A deleted previous Windows picture no longer blocks playback. Restore brings back the available pictures. If only one of two original pictures is missing, that screen keeps its last DuoWall picture. If all original pictures are missing and every connected display was captured, Windows shows its solid background color.

### Settings recovery in 6.5.5

The MSI saves an upgrade snapshot before removing the previous version. The portable app takes it on first use with an existing profile. DuoWall compares settings on first launch and leaves valid edits in place. Keep `settings-before-6.5.5.bin` private because it may contain local paths. The snapshot is local and unencrypted.

DuoWall reads each display independently. Missing widget records can be recovered from `widgets-good-v1.txt` or the snapshot. Check the layout before editing. A damaged source is preserved as `widgets-rejected-v64.txt` before replacement. Inaccessible or newer formats remain protected. Display model hashes in `widget-displays-v1.txt` help reconnect a previously seen monitor when its Windows ID changes. Matching requires a unique model on both sides. Folder assignments still require exact IDs.

Both packages use `%LOCALAPPDATA%\DuoWall` for local state, or an existing `DvaVida` profile for compatibility. Exported settings contain local paths. Keep them private. See [Security and privacy](SECURITY.md).

Choose **Exit** in the tray before updating, moving or removing DuoWall. For the portable version, disable startup before moving or deleting the folder. For the MSI version, uninstall through Windows Settings. Setup checks for .NET Framework 4.8 or later locally. On uninstall it tries to remove only its own startup entry. Your profile and photos stay on disk.

If a display assignment cannot be read, DuoWall shows a warning and uses the folder for that display’s orientation. Check the assignments in Settings.

## Build from source

Use 64-bit Windows PowerShell from the repository root with .NET Framework 4.8 installed. The scripts use the local compiler, Windows Installer and MakeCab. No package restore is required.

```powershell
.\scripts\build.ps1
.\scripts\test.ps1
.\scripts\release.ps1
```

Run `artifacts\app\DuoWall.exe` for the standalone build. Packages and checksums go to `artifacts\release\6.5.5`. For Visual Studio, open `DuoWall.sln` with the .NET Framework 4.8 targeting pack installed.

[Contributing and release checks](CONTRIBUTING.md) · [Security](SECURITY.md) · [MIT License](LICENSE) © 2026 DuoWall contributors

The MIT license covers DuoWall code. See [data credits and terms](docs/Locations.md).
