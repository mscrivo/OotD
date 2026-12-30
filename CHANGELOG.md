# Changelog

All notable changes to Outlook on the Desktop are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
For releases prior to 5.1.1, see the [GitHub releases page](https://github.com/mscrivo/OotD/releases).

## [Unreleased]

### Changed

- The installer now verifies the .NET Desktop Runtime it downloads before running it, and skips the download when an up-to-date runtime is already installed
- The installer and uninstaller now follow the Windows light or dark mode setting

### Fixed

- The installer now stops with an error if the .NET Desktop Runtime can't be downloaded or installed, instead of finishing with an app that won't start

## [5.8.1] - 2026-12-28

### Changed

- Updated to the latest .NET runtime (11.0.1), which includes security fixes

### Fixed

- Calendars showing a custom Outlook view now keep the view's filter and column layout across restarts instead of reverting to the built-in month view ([#172](https://github.com/mscrivo/OotD/issues/172))
- Instances saved on a monitor that's no longer connected no longer open stacked on top of each other, and they return to their saved positions when OotD starts with the monitor connected again

## [5.8.0] - 2026-11-12

### Changed

- Upgraded to .NET 11 (11.0.0). The installer downloads and installs the .NET 11 Desktop Runtime if it isn't already present

### Fixed

- Turning off "Start with Windows" no longer crashes with "Access is denied" when the startup task was created by the installer. OotD now asks for administrator permission to remove it, and new startup tasks can be changed without it

## [5.7.2] - 2026-11-05

### Changed

- Updated to the latest .NET runtime (10.0.14), which includes security fixes

### Fixed

- OotD no longer fails with "There was an unknown error trying to run OotD" when started from a folder other than its install folder (for example, from a startup shortcut or another program) ([#175](https://github.com/mscrivo/OotD/issues/175))

## [5.7.1] - 2026-10-03

### Added

- Korean translation

### Changed

- Internal cleanup: removed unused code and one third-party library, making the app a little smaller

### Fixed

- Startup error messages (shown when Outlook can't be found) now appear in Japanese, Korean, Brazilian Portuguese and Simplified Chinese

## [5.7.0] - 2026-10-01

### Added

- Adding an instance now lets you choose which folder it shows (Calendar, Contacts, Inbox, Notes, Tasks, To-Do List, or any other folder), and explains that the name is how the instance appears in the tray menu

### Changed

- A newly added instance now opens flush against the edge of an existing pane, keeping the group compact, instead of in the first free spot on the screen
- At startup, all instances now appear together once they have loaded, instead of one at a time

### Fixed

- Adding or renaming an instance no longer accepts the name of another instance, which made the two share settings
- Renaming an instance without changing its name, or changing only its capitalization, no longer erases its settings
- Adding an instance after renaming another no longer opens a second copy of the renamed instance
- When classic Outlook closes because Outlook was switched to the new Outlook for Windows, OotD now says so instead of suggesting Outlook crashed

## [5.6.1] - 2026-09-30

### Fixed

- OotD now restarts after installing an update from "Install and relaunch"; previously it closed and stayed closed

## [5.6.0] - 2026-09-30

### Fixed

- Calendar views now use the time scale set in Outlook (for example, 15 minute increments) instead of always showing 30 minute slots

### Security

- The updater now checks that a downloaded update is signed by OotD's publisher and refuses to install it if it isn't

## [5.5.1] - 2026-09-28

### Fixed

- Outlook no longer pops up a window when OotD starts with some add-ins installed (for example, CalDAV Synchronizer), and closing that window no longer makes OotD report that Outlook isn't running
- Updating OotD no longer overwrites a customised "Outlook on the Desktop" startup task
- Windows now stay behind other applications as intended; the desktop pinning helper was never actually being created
- A window no longer stays on top of other applications after closing an Outlook right-click menu

## [5.5.0] - 2026-09-25

### Added

- Dark mode: OotD now follows the Windows light/dark app setting for its tray menu, header bar, instance manager and dialogs ([#187](https://github.com/mscrivo/OotD/issues/187))
  - Note: the Outlook calendar and mail content is drawn by Outlook itself and stays light

### Changed

- Redesigned the New Email button icon so it's clearly visible on both light and dark header bars
- Slimmed the window border
- The top edge and top corners of a window are now easier to grab for resizing
- Startup errors now explain what went wrong and how to fix it, instead of showing a raw error:
  - If only the new Outlook for Windows is installed, OotD now says that classic Outlook is required ([#255](https://github.com/mscrivo/OotD/issues/255), [#239](https://github.com/mscrivo/OotD/issues/239))
  - If Outlook can't be started (for example, because Outlook or OotD is running as administrator), OotD explains how to resolve it ([#299](https://github.com/mscrivo/OotD/issues/299), [#211](https://github.com/mscrivo/OotD/issues/211), [#179](https://github.com/mscrivo/OotD/issues/179))
  - If Outlook's components are damaged or not registered, OotD explains how to repair Office ([#224](https://github.com/mscrivo/OotD/issues/224), [#166](https://github.com/mscrivo/OotD/issues/166), [#173](https://github.com/mscrivo/OotD/issues/173))
  - If Outlook is switched to the new Outlook, startup errors say to turn off the "New Outlook" toggle
  - These messages are translated into German, French, Italian, Spanish, Japanese, Portuguese (Brazil) and Chinese (Simplified)

### Fixed

- A window whose saved folder no longer exists (for example, after removing an account) now falls back to the default calendar instead of failing to load ([#151](https://github.com/mscrivo/OotD/issues/151))
- The transparency slider in the header bar is no longer cut off at 100% display scaling
- Reviewed all translations and filled in text that was still showing in English

## [5.3.0] - 2026-08-15

### Changed

- Windows are now properly pinned to the desktop so they stay behind other applications always
  - Note: Win-D (Show Desktop) will still hide the windows, but they will reappear when you restore the desktop
- Re-added code signing thanks to signpath.io!
- Updated to latest dotnet SDK & Runtimes

## [5.2.0] - 2026-07-12

### Fixed

- Startup could hang in a busy loop if Outlook's RPC server returned an unexpected COM error; every failure now counts against the ~1 minute retry window.
- Restarting the app (e.g. after changing virtual desktop assignment) could show a false "program is already running" message because the new process raced the old one's shutdown.
- The "Outlook is not running" check now shows its error dialog on the UI thread instead of a timer thread, and no longer misfires during normal shutdown.
- Window opacity is now stored culture-invariantly; on locales that use a comma decimal separator (e.g. German), the saved opacity could be lost when the system locale changed. Legacy values still load.
- The tray icon was rebuilt every second without disposing the old icon, slowly leaking GDI handles; it is now only rebuilt when the day changes and old icons are disposed.
- Opening an instance's context menu could crash in the background "flash" effect if the instance had just been renamed or removed.
- Exiting from an instance's context menu now saves the current view settings, matching the tray menu exit path.
