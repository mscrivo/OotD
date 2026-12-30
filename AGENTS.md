# Agent Notes

## Cutting a release

A release spans this repo and the website repo (`../outlookonthedesktop.com`), which hosts the appcast the installed app polls for updates.

1. **Pick the version** (`X.Y.Z`): patch for fixes/dependency/runtime bumps, minor for new features.
2. **Bump in this repo**, on `main`:
   - `Setup Script.iss`: if a newer .NET Desktop Runtime patch is out, update `DotNetVersion` and both `DotNetSha256*` defines. The installer refuses to run a runtime whose hash doesn't match, so a stale hash breaks every fresh install. Get the hashes with the command below; the `sha512sum` lines must match the ones Microsoft publishes for that version in [releases.json](https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json) (`windowsdesktop` files). Renovate only bumps the SDK in `global.json`, not these. Commit separately as `chore(deps): update .NET desktop runtime to <version>`.

     ```sh
     v=11.0.1
     for a in x64 x86; do
       curl -fsSLo <tmp-dir>/$a.exe https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/$v/windowsdesktop-runtime-$v-win-$a.exe
     done
     sha256sum <tmp-dir>/x??.exe; sha512sum <tmp-dir>/x??.exe
     ```

   - `version.txt` → `X.Y.Z` (no trailing newline; CI reads it as the app version).
   - `CHANGELOG.md`: rename `## [Unreleased]` to `## [X.Y.Z] - YYYY-MM-DD` and add a fresh empty `## [Unreleased]` above it. Entries are user-facing (Keep a Changelog: Added / Changed / Fixed). Mention a .NET runtime bump (with security fixes) under Changed; skip dev-only dependency bumps.
   - Commit `chore: bump version to X.Y.Z` and push to `main`.
3. **Wait for the `build` workflow** on that commit (`gh run watch`). It signs the app and installer via SignPath and uploads the signed `ootd-X.Y.Z.exe` as a run artifact.
4. **Create the GitHub release** with tag `X.Y.Z` on `main`, title `X.Y.Z`, attaching the signed installer:

   ```sh
   # The installer artifact is uploaded with archive: false, so `gh run download` fails ("not a valid zip"); fetch it raw:
   aid=$(gh api repos/mscrivo/OotD/actions/runs/<run-id>/artifacts --jq '.artifacts[]|select(.name=="ootd-X.Y.Z.exe")|.id')
   gh api repos/mscrivo/OotD/actions/artifacts/$aid/zip > <tmp-dir>/ootd-X.Y.Z.exe
   # Sanity check: Get-AuthenticodeSignature should be Valid, signed by SignPath Foundation
   gh release create X.Y.Z <tmp-dir>/ootd-X.Y.Z.exe --target main --title X.Y.Z --notes-file <notes.md>
   ```

   Release notes body format (copy the previous release, `gh release view`):

   ```md
   > [!IMPORTANT]
   > OotD only works with Outlook Classic, not the "new" Outlook that Microsoft is pushing on everyone. If you have the "new" Outlook, you will need to switch back to the classic version to use OotD.

   ### New ###
   ### Changes ###
   ### Fixes ###

   **Full Changelog**: https://github.com/mscrivo/OotD/compare/<prev>...X.Y.Z
   ```

   Omit empty sections. Publishing the release triggers `.github/workflows/winget.yml`, which opens the winget-pkgs PR for the new version.
5. **Update the website** (`../outlookonthedesktop.com`), one commit `chore: release X.Y.Z`, push to `main` (CI deploys):
   - `public/ootdAppcast.xml`: `<title>Version X.Y.Z</title>`, `<pubDate>` = the release's `publishedAt` in RFC 822 (`Sat, 03 Oct 2026 15:31:32 +0000`), enclosure `url`, `sparkle:version`, and `length` = installer size in bytes (`gh release view X.Y.Z --json publishedAt,assets`).
   - `public/ootdReleaseNotes.md`: prepend a `## X.Y.Z` section (same Important note, then `New:` / `Changes:` / `Fixes:` lists).
   - `src/data/site.ts`: `latestVersion`, `releaseDate` (`YYYY-MM-DD`), `downloadUrl`.

## View and window-position state

### `OutlookFolderView` and `ViewXml`: the last thing the user picked wins

- Exit always saves the current view name (`SaveCurrentViewSettings`), so a saved name does **not** mean the user picked that view.
- For the default calendar, an empty `ViewXml` means a view picked in Outlook is showing. Picking a view (`ViewItem_Click`) clears it, and the Day/Week/Month buttons set it. Exit must leave it empty rather than save a copy of the picked view.
- Assigning `ViewXML` replaces the view's definition, including its filter. When a picked view is showing, Prev/Next must re-apply that view's own XML, not the built-in Day/Week/Month XML.
- When changing startup precedence (`GetStartupViewXml`), check both orders across a restart: pick a view then click Week, and click Week then pick a view.

### Saved window positions belong to the user

- At load, only move instances that fell back to the default position because their saved position is off-screen (`SpreadFallbackWindows`). Leave the rest alone even if they overlap: it may be deliberate, or they may be on different virtual desktops.
- Don't save those moved positions. The saved ones must survive so windows return when the monitor is reconnected.

## Code comments

Don't put issue or PR numbers in code comments; explain the reason instead. Numbers belong in commits, PRs and the changelog.
