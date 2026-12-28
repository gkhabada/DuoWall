# Privacy policy

**DuoWall 6.5.3 · Windows MSI and portable ZIP**

DuoWall runs offline. It does not send your photos, filenames, settings or usage data to the developer, GitHub, SignPath or an analytics service. It has no sign-in, telemetry, automatic crash uploader, remote wallpaper feed or update check.

## What happens on your PC

| Feature | Local activity |
| --- | --- |
| Choose a wallpaper folder | DuoWall lists supported JPEG, PNG and BMP files directly inside the folder, watches for changes and reads images for previews and display. The skipped file list and reasons stay in memory and are not written to a log. |
| Choose different images for each display | It reads display identifiers and layout, checks image content for duplicates and tracks the slideshow queue. Color and brightness matching uses local image analysis. Time-based selection uses the system clock. |
| Add photos or drop files | DuoWall copies accepted files into the selected collection. Copies can retain embedded metadata such as location. Removing the app leaves these copies in place. |
| Pause and shortcuts | Depending on settings, DuoWall checks power and session state and the foreground window's class and bounds to detect full-screen activity. It registers configured hotkeys with Windows. |
| Change and restore wallpapers | Starting the show changes Windows desktop settings. DuoWall saves recovery information and tries to restore the previous background on exit. Windows may cache wallpaper images. Closing the window keeps the app in the tray. |
| Desktop widgets | Optional clocks and calendars use the system time. Automatic contrast samples a small copy of your chosen wallpaper in memory. DuoWall checks the Explorer window hierarchy to place widgets behind icons. It does not capture the desktop. |
| Desktop menu | Opting in registers a command and the executable path under the current user's DesktopBackground shell key. Turn it off before moving the portable copy. |
| Export settings | The text file can contain local paths, preferences and hotkeys. It contains no photos. Keep it private. |

## Storage and retention

Both editions use `%LOCALAPPDATA%\DuoWall`. When no profile settings are present there, DuoWall may reuse a compatible `%LOCALAPPDATA%\DvaVida` profile. The portable edition can share state with an installed copy.

- `settings-before-6.5.3.bin` contains an unencrypted snapshot of the local preferences, monitor assignments, language, widget files and their recovery data. It can contain local paths. The MSI takes this snapshot before upgrading an existing installation. The app can also take it on first launch with an existing profile. `settings-checked-6.5.3.txt` records the first check. These files stay in the profile.
- `widgets-good-v1.txt` holds a fallback widget configuration. `widgets-rejected-v64.txt` preserves a damaged original before an edit. `widget-displays-v1.txt` pairs hashed display IDs with hashed model codes for reconnects. Do not share these files publicly.
- `widgets-v64.txt` stores hashed display identifiers, individual widget styles, colors and positions, separate Sun and Prayers location IDs, up to five recent location IDs per display and the other widget settings. Until the first change, DuoWall can read `widgets-v63.txt`, `widgets-v61.txt` or `widgets-v6.txt`. The earlier files are kept. Search text stays in memory while the picker is open. It does not query location services. The prayer tables ship with the application. Horizon detection uses a reduced image in memory. The settings export excludes these device-specific preferences.
- `preferences-v4.txt`, `language.txt` and `monitors-v5.txt` store preferences, language, folder paths and display assignments.
- `queue-v4-*.txt`, `queue-v5-*.txt` and `colors-v2.txt` can contain queue history, identifiers and cached image analysis.
- `desktop-v4.txt` can contain paths, display identifiers and Windows background settings needed for restoration. It can remain if restoration is incomplete.

Treat profile files as private. They can identify people or folders on your computer. There is no automatic expiration period for the profile.

## Changes to Windows and removal

The MSI installs for the current user under `%LOCALAPPDATA%\Programs\DuoWall`, adds a Start menu shortcut and records installation information under `HKCU\Software\DuoWall\Installer`. DuoWall may update the icon of an existing compatible desktop shortcut when the theme changes. Optional startup uses the `DuoWall` value in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

1. Turn off startup if enabled. Choose **Exit** from the tray and check that Windows has restored the background you want.
2. For the MSI, uninstall DuoWall in **Windows Settings → Apps**. [Startup cleanup](SECURITY.md#local-data) targets only a matching entry for this installation. For portable use, remove the extracted application folder after checking it contains no personal files.
3. The profile, wallpaper folders and exported settings remain. To clear local state, first check whether another copy uses the same profile and whether you still need recovery information. Review the files before removing only the data you intend to discard.

## Other services

Windows, backup tools and sync clients can process files under their own settings. For example, a locally accessible folder may be synced by another program. See the [Microsoft Privacy Statement](https://privacy.microsoft.com/privacystatement) and the policies of any tools you use.

Visiting the repository, downloading a release or opening a report on GitHub is subject to the [GitHub General Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement). The [proposed signing process](CODE_SIGNING.md) concerns release files only. It gives the signing service no access to your DuoWall profile.

For concerns, follow the [private reporting guidance](SECURITY.md#reporting-a-problem). Remove personal paths, photos, display identifiers and other private details from examples.
