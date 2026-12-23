# Changelog

## 5.2.0 · Unreleased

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
