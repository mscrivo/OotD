# Agent Notes

## Cutting a release

A release spans this repo and the website repo (`../outlookonthedesktop.com`), which hosts the appcast the installed app polls for updates.

1. **Pick the version** (`X.Y.Z`): patch for fixes/dependency/runtime bumps, minor for new features.
2. **Bump in this repo**, on `main`:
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

Two fixes shipped in 5.8.1 were corrected right after review; both traps are easy to repeat. Read the follow-up commits `65de52f0a` (view state) and `dc4285eba` (window positions) before touching these areas.

### `OutlookFolderView` / `ViewXml` are a last-action-wins pair

- Every exit re-saves the view control's live view name (`SaveCurrentViewSettings`), so a saved view name does **not** mean the user picked a view.
- Empty `ViewXml` means "a view picked in Outlook is showing": picking a view (`ViewItem_Click`) clears `ViewXml`, the Day/Week/Month buttons set it again, and exit must not snapshot a picked view's XML.
- Prev/Next calendar navigation re-applies the picked view's own definition (`SetCurrentViewControlAsActiveIfNecessary`); applying Day/Week/Month XML there would discard its filter.
- When changing which mechanism wins at startup (`InitializeViewsFromPreferences`, `MainFormViewXmlPolicy.GetStartupViewXml`): enumerate every writer and reader of both settings first, then simulate whole sessions per user journey (pick view -> click Week -> exit -> restart, and the reverse). A decision-table test alone missed that letting any saved view name beat `ViewXml` drops Day/Week/Month choices. When flipping which of two overlapping mechanisms wins, check what the loser carried: the old buggy override happened to preserve the mode choice.

### Saved window positions are canonical user intent

- Only spread instances that fell back to the default position because their saved bounds are off-screen (`InstanceManagerPlacementPolicy.SpreadFallbackWindows`); never move windows with valid saved positions, even when they overlap each other (deliberate layouts, other screens, virtual desktops).
- Never persist the spread result: the saved off-screen coordinates must survive so windows return to their monitor when it reconnects. Persisting them turned transient hardware state into permanent layout loss.
- General rule: before a fix writes over persisted user state, trace when the old value is needed again; prefer stateless recomputation over destructive saves.
- Behavior changes beyond the reported bug (moving deliberately placed windows, changing what survives restarts) belong in the PR description as explicit questions for the maintainer, not silent judgment calls.

### Code comments

Do not append issue numbers to code comments (`(#172)`-style tags); references go in commit subjects, PR bodies and CHANGELOG entries. The few legacy `#187` citations explaining dark-mode workarounds are the exception, not the pattern.
