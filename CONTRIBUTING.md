# Contributing to DuoWall

Use Windows x64, Windows PowerShell 5.1 and .NET Framework 4.8. For Visual Studio, install the .NET desktop development workload and the 4.8 targeting pack. Open `DuoWall.sln`, select x64 and use `DuoWall` as the startup project.

## Check a change

```powershell
.\scripts\build.ps1
.\scripts\test.ps1
```

Tests use a separate directory under `artifacts\tests` and simulated display layouts. They exercise WPF, screen assignments, duplicate detection, timing, layout changes and recovery scenarios. Run them in a Windows desktop session. The standalone app uses your real Windows profile.

- Keep UI text available in English and Russian. Check light and dark themes.
- Keep the runtime local. Avoid network calls, background polling and unbounded image decoding.
- When adding a source file, update the project files and `scripts\build.ps1` together.
- To regenerate the documentation illustrations, run `.\scripts\test.ps1 -CollectScreens`. Review the resulting images before sharing them. Never commit the full test directory, personal photos or exported settings.

## Prepare a release candidate

1. Once a release commit has been pushed, increment the patch version for the next release commit, even if the previous build failed. Align the application version, installer, release script, workflow and guides. Keep the MSI UpgradeCode stable and assign a new ProductCode for a major upgrade.
2. Run the checks above, then `.\scripts\release.ps1`. For a second build, pass `-Destination .\artifacts\release\candidate-2` with a fresh directory.
3. Check both hashes in `SHA256SUMS.txt`. Compare the MSI files with the portable folder. Expect the executable, two icons, license and quick start guide.
4. In a disposable Windows session, test installation, launch from Start, first-run preview, both languages, playback, display changes, tray exit and uninstall. Check installation over a previous MSI when one is available. Enable startup in the disposable session and verify its entry disappears on uninstall while the profile survives. Repeat with a startup entry pointing at another copy and verify that entry survives. Check that a missing or older Framework blocks a new install. The release script tests AppSearch and MSI conditions in memory. It never installs the app or runs the cleanup helper.
5. Review the exact release files. The single workflow in .github/workflows/build.yml builds and tests branch pushes and pull requests. A release push runs the tests once, then release.ps1 builds the application and packages it. Manual runs and matching version tags create packages for seven days without publishing. The 6.4.3 release runs on a push by gkhabada to master in gkhabada/DuoWall with the exact head commit message **Release DuoWall 6.4.3**. Only the publish job can write repository contents. It checks the current branch tip, existing tags and releases, and SHA-256 sums before uploading. If interrupted, inspect any draft, tag and uploaded files before retrying.

For user-facing changes, include a concise description, the tests run and a screenshot with sample artwork. See [SECURITY.md](SECURITY.md) for private reports.
