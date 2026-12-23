# Code signing policy

**DuoWall 6.2.0 is unsigned.** This includes the Windows installer and the programs inside the MSI and portable ZIP. DuoWall has no active signing arrangement with SignPath Foundation.

## Check a download

1. Open the [official release](https://github.com/gkhabada/DuoWall/releases/tag/v6.2.0) and download the package and `SHA256SUMS.txt` from the same release.
2. Run `Get-FileHash .\DuoWall-6.2.0-win-x64.msi -Algorithm SHA256` in PowerShell. For the portable edition, use the ZIP filename.
3. Compare the entire hash with the entry for that filename. If it differs, do not run the file. Follow the [security reporting instructions](SECURITY.md#reporting-a-problem).

A matching checksum helps detect a damaged or different download. Someone who can replace both files could also change the checksum. It cannot prove who published the build.

## Proposed signing responsibilities

The proposed team is a single maintainer. The roles below describe the intended review process. They do not imply independent review or an existing SignPath account.

| Role | Proposed member | Responsibility |
| --- | --- | --- |
| Author / committer | [@gkhabada](https://github.com/gkhabada) | Maintain source code, build scripts and workflows. |
| Reviewer | [@gkhabada](https://github.com/gkhabada) | Review every change from a non-committer before merging, including changes to packaging and CI. |
| Approver | [@gkhabada](https://github.com/gkhabada) | Check the release tag, commit, build run, tests and artifact contents. Manually approve each signing request. |

All team members must use multi-factor authentication on GitHub and SignPath before taking part in signing. Any change to the team or process must be reflected here.

## Scope of a future signed release

- Only DuoWall code built from a reviewed release revision in the [official repository](https://github.com/gkhabada/DuoWall) is eligible. Require verifiable build origin on GitHub-hosted runners. Exclude local uploads, pull request builds, third-party executables and test tools.
- Restrict signing to the application, the installer's own cleanup helper and the final MSI. Enforce the DuoWall product name and matching release version. Verify each executable before packaging. Use the same signed application in both editions.
- Verify the final MSI and extracted programs, including publisher, signature validity and timestamp. The portable ZIP carries the signed application. Generate SHA-256 checksums only after packaging and signing are complete.
- Identify signed files and the expected publisher in the release notes. Stop distribution of a suspect build pending investigation and cooperate with the Foundation on any reported misuse.

The following credit is reserved for releases actually signed through the program, subject to acceptance and verification.

> Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/)

See the [Privacy policy](PRIVACY.md) for what DuoWall reads and stores on your PC. Signing would take place during release preparation. It would require no connection to SignPath from the application.
