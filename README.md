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

Choose a file under **Assets** in [DuoWall 5.1.0](https://github.com/gkhabada/DuoWall/releases/tag/v5.1.0) or [build from source](#build-from-source).

| Package | What to do |
| --- | --- |
| `DuoWall-5.1.0-win-x64.msi` | Install for your account and open DuoWall from Start. |
| `DuoWall-5.1.0-win-x64-portable.zip` | Extract the whole folder and open `DuoWall.exe`. No setup required. |

**DuoWall 5.1.0 is unsigned.** Compare the output of `Get-FileHash .\DuoWall-5.1.0-win-x64.msi -Algorithm SHA256` with the corresponding entry in `SHA256SUMS.txt`. For the portable build, use the ZIP filename. A checksum alone cannot verify the publisher.

[Code signing policy](CODE_SIGNING.md) · [Privacy policy](PRIVACY.md)

1. Click **Choose folder** on the [welcome screen](docs/screenshots/welcome.png). Choose a local folder with JPEG, PNG or BMP files. Put them directly in that folder.
2. Check the preview. In **Settings → Photo folders**, choose folders by orientation or override the choice for an individual display. Use Windows **Extend** mode for independent backgrounds.
3. Pick an interval and click **Start**. Closing the window keeps the slideshow running. Choose **Exit** in the tray to quit and restore the previous background when available.

## Make it yours

| Goal | How it works |
| --- | --- |
| Keep one screen still for longer | Alternate screens. With a 10-minute interval and two displays, the first changes after 10 minutes and the second after 20. |
| Share a collection | Each display has its own queue. DuoWall checks for identical files, even under different names. Provide at least one distinct photo per display and extras for rotation. |
| Match the light | Optional local analysis uses the pixels to estimate brightness and color. The time-of-day filter follows the PC clock. |
| Stay focused | Pause for full-screen video, games or battery use. Choose a transition or switch effects off. Smooth transitions depend on Windows desktop support. |
| Change your setup | Rotate, add or disconnect a display. Automatic folders follow orientation. An override stays with its monitor. |

### In development · 5.2.0

- Turn on **Match colors and brightness** to consider the other displays together. DuoWall compares dominant colors, brightness, saturation and warmth. For near-grey photos, brightness matters most. The option starts off on new profiles. Existing preferences are preserved.
- In shuffle mode, individual changes and group changes draw from the same queue for each display. A photo in use on another display may have to wait. If no unused choice is free, DuoWall can reuse a photo and prioritize the postponed ones when they become available.
- Try **Drift** for a subtle moving crossfade or **Bloom** for a soft reveal from the center. **Random** rotates among five effects without consecutive repeats. **Off** leaves the transition to Windows.

## Moving to another PC

Export settings, copy your photos separately, then import the settings on the new PC. Review the folder paths before applying. DuoWall asks for replacements if a folder is missing. Reassign monitor-specific folders on the new machine. Startup remains a local choice.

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

Run `artifacts\app\DuoWall.exe` for the standalone build. Packages and checksums go to `artifacts\release\5.2.0`. For Visual Studio, open `DuoWall.sln` with the .NET Framework 4.8 targeting pack installed.

[Contributing and release checks](CONTRIBUTING.md) · [Security](SECURITY.md) · [MIT License](LICENSE) © 2026 DuoWall contributors
