# Security and privacy

DuoWall uses local files and Windows desktop APIs. The application has no account, analytics service, online wallpaper feed or automatic update client. Check for releases manually.

See the [Privacy policy](PRIVACY.md) for what stays on your PC, what an import or export copies and how to remove local data.

## Local data

- The app stores preferences, display assignments, queues, image analysis and recovery information in `%LOCALAPPDATA%\DuoWall`. A compatible legacy profile under `%LOCALAPPDATA%\DvaVida` may be reused. The portable build also uses this profile.
- These files, exported settings and diagnostic output can reveal paths, names and display identifiers. Keep them out of public reports. Settings exports do not contain the photos.
- Widgets use built-in drawing code and bounded preferences. They do not load scripts, external themes or web content. The desktop host creates disabled, non-activating child windows only when it can identify a separate icon layer. If that check fails, the preview remains available.
- Choose ordinary local folders with trusted images. Network paths and reparse points are excluded. The image reader checks formats, dimensions and file size (up to 64 MiB and 80 million pixels). Windows decodes the images.
- The MSI installs in `%LOCALAPPDATA%\Programs\DuoWall` and adds a Start menu shortcut. Startup is optional. For the portable version, disable startup and the desktop menu command before moving or removing the folder. During a full MSI uninstall, a small embedded helper runs as the current user. It removes the plain string value named DuoWall in the user's Run key if the quoted installation path and /auto argument match. It also removes the optional DuoWall.Next desktop verb only if the expected icon, label, key layout and quoted command match the installation. It never executes the stored command. Upgrades skip this cleanup. Before removing the previous version, the same helper backs up a fixed list of local settings files under the current user's profile. It does not accept a path on the command line. The snapshot can contain private folder names. If registry access is blocked or .NET is missing, check Windows startup apps after uninstalling. Uninstalling leaves the profile and photo folders in place.

## Distributions

The 6.4.4 builds are unsigned. Compare a downloaded package with its SHA-256 entry before running it. A checksum distributed alongside a file can detect a mismatch, but cannot independently establish publisher identity.

The [Code signing policy](CODE_SIGNING.md) explains how to check the current files and which controls are proposed for future releases. If a hash differs or a claimed signature is missing or invalid, stop before running the file and report the release URL and filename privately.

## Reporting a problem

Use **Security → Report a vulnerability** on GitHub if private reporting is enabled. Otherwise ask the maintainer for a private channel without disclosing the issue publicly. Include the affected version, Windows version, impact and a minimal reproduction with synthetic files. Never send account data, private images or a full profile.
