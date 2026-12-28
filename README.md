# RE4R Save Manager

Archive and restore versions of Resident Evil 4 Remake Main Story saves on Windows. Keep the manager running while you play to archive each distinct version automatically.

[Setup](#installation-and-storage) · [Connect REFramework](#connect-the-game) · [Browse](#find-a-reference) · [Campaigns](#campaigns-and-lineage) · [Restore](#restore) · [Backups](#create-full-backup) · [Troubleshooting](docs/Troubleshooting.md) · [Development](#build-and-test-on-windows)

Run RE4RSaveManager.exe on Windows with .NET 11 Desktop Runtime. Leave it running during play. Minimize keeps the window on the taskbar. By default the X hides the window in the system tray and capture continues. Click the tray icon or launch the app again to reopen it. Right-click the icon for status, Open Archive, Settings and Exit. A red icon indicates a capture issue.

Settings lets you turn off Close to system tray. Start with Windows and Start minimized to tray are independent and both default to off. The first registers the current executable for your Windows account. Disable it before moving the app and enable it again at its new location. Storage paths, window preferences and browser settings live in Data/Settings.json.

Exit stops capture after a short grace period and one last scan. The manager waits at least 750 ms and extends the grace period to three seconds for ongoing writes or capture issues, then waits for its worker to finish. A forced termination, a prolonged file lock or an overwrite before the next launch can still leave a version uncaptured.

A background thread listens for file changes independently of the window, checks the configured save folder roughly every 100 ms during play (once per second when idle with RE4R closed) and periodically rechecks file contents. It reads changed files twice and validates the header and observed PC block size. A failed slot is retried independently. The status line reports capture issues. This does not prove a file will load. It cannot recover a save overwritten before capture or while closed. No waiting or confirmation is required when you save in RE4R. The watcher records distinct file contents per slot.

## Installation and storage

Extract the portable ZIP into a writable App directory and launch RE4RSaveManager.exe there. Keep the launcher, Update.exe, current directory and Velopack metadata together. This build requires the Windows x64 .NET 11 Desktop Runtime. Give the app a dedicated parent directory.

On first launch choose the RE4R win64_save folder and the reframework folder containing autorun and data. Choose the database location carefully. An existing Library.sqlite there will be opened. Otherwise setup creates a library. For a fresh library, place your own native atlas images in Data/Pictures as 00.png through 31.png before initialization. The repository excludes game artwork. A verified library export includes your existing pictures.

The default folders beside App are Data, Backups/Game and Backups/Library. Open **Settings → Storage locations** to change the five paths. Close RE4R and choose **Apply and restart**. A database change requires a destination without an existing library or SQLite recovery files. The manager finishes capture, makes a verified SQLite copy and retains the previous file for recovery. Only the selected database remains active. Changing other paths affects future operations. Existing backups, Steam files and installed scripts stay where they are.

On first opening a compatible unversioned library, the manager saves a verified pre-upgrade copy in your library backup folder. Allow space for a full copy. It leaves the original library unchanged if backup verification fails. See [SQLite compatibility](docs/Architecture.md#sqlite-compatibility).

If migrating from an older release, read the [migration notes](docs/Updates.md#upgrading-a-legacy-installation) before first launch. Keep a separate verified backup. Read the [Steam Cloud precautions](docs/SteamCloud.md) before restoring.

## Updates

The manager checks once when the process starts. Use **Settings → Check for updates** to check again. Available updates download in the background. **Restart to update** appears in the window and Settings when ready. Close the game before restarting. Closing to tray, exiting normally and starting again leave a pending update unapplied.

## Find a reference

Use Grid for native thumbnails and List for a compact timeline. The size slider changes how many thumbnails fit per row. The app remembers the view, size and sort order in Settings.json on this computer.

Press Ctrl+F to search by location, goal, date, label, tag, notes or hash. Each space-separated term must match. Open Filters for chapter, location, difficulty, playthrough, slot and tag. Collapse the panel to see removable chips for active selections. Favorites works alongside these filters. Clear filters resets the search and all selections while preserving the view and sort order. Campaign order groups saves by chapter, then the native progression index, playthrough and save count. This is an approximation when saves span different runs.

Autosave is separate from the numbered manual slots. A completed campaign appears as **Completed** in the chapter filter and **New Playthrough** on the card unless you give it a personal label. RE4R records Chapter 16 in the description and selects the village thumbnail for this entry. The manager uses the campaign completion flag to distinguish it from a playable Chapter 16 save.

Labels, comma-separated tags, favorites and multiline notes belong to the selected archived version. Save changes becomes available when an edit differs from the stored value. Click it below the fields or press Ctrl+S. Switching versions or closing normally also saves edits. Export library includes the annotations in the portable database. Current marks the version whose bytes match the active slot.

## Recycle Bin

Select an older version and click Delete or press Delete while the gallery has keyboard focus. This moves it into the Recycle Bin immediately. Search, campaign counts and favorites in the archive exclude recycled versions. The bin is part of the SQLite library and travels with library exports. Nothing expires automatically.

Open Recycle Bin and select Recover to return a version to the archive with its notes, tags, favorite and campaign link. Recover leaves the game untouched. Use the separate Restore action from the archive to put a version back in its original game slot.

Delete forever and Empty bin require confirmation. Empty bin includes every version in the bin even when filters are active. These operations only remove database records. Existing backup copies remain intact. SQLite can reuse the freed space without shrinking the file.

The app checks the corresponding on-disk slot again before recycling or permanent deletion, including autosaves. A matching live version is protected. If the slot is missing, unreadable or changing, deletion can be blocked until it can be checked. If a recycled version becomes current again, the watcher returns it to the archive. You can clean up older versions while playing.

## Campaigns and lineage

Keep the archive running during play with the updated RE4RSaveManager.lua installed. New Main Story save events can supply the native campaign GUID and ordered New Game Plus history. A campaign includes all branches of the same run. A lineage includes every identified run sharing the earliest campaign GUID. Playthrough is a number within that history and can repeat in other campaigns.

Select a save and edit Campaign name for one run or Origin name for its entire lineage. Press Ctrl+S. The names are independent even on the first playthrough. Clearing either name restores its ID in the corresponding filter. Both names are searchable and included in library exports. Choosing an Origin limits Campaign to its family. Choosing a Campaign selects its Origin automatically. Select All campaigns to see the whole family or All origins to browse every run. Hover over the Origin name field for the full chain. Hover over the preview for thumbnail details and the file fingerprint.

Unclassified saves lack a verified identity. With the manager running, select a current save through Main Story → Load Game and let gameplay start. The observer reads its campaign and lineage without requiring another save. The manager checks the selected and successfully loaded slots, the file fingerprint, the campaign ID at gameplay start and any captured save fields. It keeps existing campaign assignments intact. Continue and completed saves that lead to New Game Plus may lack this confirmation. Archived versions must be restored to their original slot before the game can load them. Save capture continues independently when identity data is unavailable.

## Connect the game

With RE4R closed, open the settings gear and click Enable REFramework. This writes the embedded Observer.lua to reframework\autorun\RE4RSaveManager.lua. Launch the game and open Main Story → Load Game. Scroll normally. The bridge reads native menu metadata and writes ONRows and ONMeta JSON reports under reframework\data. The date and count parser currently expects the English menu and US date format. The archive uses chapter and story progress to look up a texture ID, then maps it to the native image index. The verified Main Story build defines 31 regular combinations across 16 chapters. A missing progress entry within a known chapter defaults to image 0. Campaign completion uses image 16. Menu readings validate known mappings and supply images for unknown chapters. Conflicts are recorded in thumbnail_conflicts for diagnosis. These mappings are specific to this build. Native menu images use the extracted main campaign UV atlas.

Settings shows **Observer installed** while the game is closed and **Connected** after the active game session replies. Allow up to 90 seconds for game startup. A stale or missing reply triggers a warning. The save watcher runs independently. Previously recognized observer scripts upgrade automatically with RE4R closed. Modified or unknown scripts require review. See [observer upgrades and rollback](docs/REFramework.md#script-upgrades-and-rollback).

To disable the integration close RE4R and remove only RE4RSaveManager.lua from autorun. The desktop watcher can still archive files. Previously restored slots can show stale menu labels without the bridge.

## Save-time metadata

Keep the archive app running during play. The observer rotates through 32 event files so consecutive saves to one slot can be matched separately. Save contents stay in SQLite. Event records include the game fields and, when observed and matched, the original menu description. For incomplete descriptions the app shows location, objective, chapter and difficulty where the fields map to a unique known value. It keeps the original description empty until captured. Full menu correction on restore still requires the original description. Detailed tracing requires [diagnostic mode](docs/REFramework.md#diagnostic-mode-for-developers).

## Restore

**Restore always uses the original manual slot.** You can archive many versions of a save, but only one version can occupy that slot at a time. Restoring an older version replaces the current one in the same slot.

See [Steam Cloud](docs/SteamCloud.md) for the tested workflow. Close RE4R before restoring. Choose a manual version and click Restore. The original numbered slot must exist. The prompt checks the current file against the archive. A new version is archived and verified before replacement. An existing version is verified and reused. If the file changes during confirmation, the restore stops. Restoring does not create a full backup. Only the selected manual slot is replaced. Global progression files are never restored automatically. Autosaves are archive only.

For records with native fields and file descriptions, the app writes an ONArchiveN.json plan if the bridge is installed. It applies only when slot, timestamp and game description match. The bridge temporarily substitutes the menu row while drawing and restores it afterward. This does not change the global menu cache. Use Load Game and check the slot. If anything looks unexpected, close without saving and keep the backups. Slots restored without a menu correction may still show details from a previous save.

### Why the destination is fixed

We tested whether changing the filename could move a save to another slot on the PC version of RE4R. We checked both the Load Game menu and the slot information RE4R reported through REFramework.

| Files present during the test | What RE4R reported |
| --- | --- |
| We gave a copy of the save the destination slot's filename and kept the original file. | The destination slot appeared empty. |
| We removed the original file and left the renamed copy in place. | RE4R still associated the save with its original slot. The destination slot appeared empty. |

The second test ruled out the original file taking precedence over the copy. The filename alone cannot reliably assign a destination slot. The manager preserves the archived bytes and uses the original slot for both file replacement and menu correction. Changing a menu label cannot redirect which save the game loads.

## Create Full Backup

Both backup buttons run in the background. The bottom status line shows progress. You can keep browsing and capture continues. An export contains a single SQLite snapshot. Saves or edits made while verification is underway will appear in the next export. Restore, storage changes, another copy and update restarts wait until the operation finishes. Exiting normally lets the copy finish before closing.

Close RE4R and click Create Full Backup to copy the entire live win64_save directory, including global progress, autosaves and manual slots. The app verifies file contents and timestamps and offers to open the new timestamped folder in the configured game backup folder. Previous backups are kept. Use Export library separately to preserve your SQLite history and labels.

## Interrupted restore

The app records a pending restore in Data before replacing a slot. It checks the file hash and timestamp before publishing a matching menu correction. If the process stops during replacement, reopen the manager with RE4R closed before launching the game. It will check the pending record against the live file and archive. A natural overwrite expires the temporary menu correction for that slot.

## Portable library

Use Export library to move the archive. The running database uses SQLite write-ahead logging. Leave the associated -wal and -shm files in place and never copy just the open database. The verified export is self-contained.

Export library writes a new verified SQLite copy, including save bytes, metadata, labels, favorites and main campaign pictures. Keep a separate backup. On another PC use the same Steam account and a compatible game build. Close the app, preserve any existing library, put the exported copy in a fresh database folder as Library.sqlite and select that folder during setup. Configure the game and REFramework paths for that computer. Install REFramework and enable integration separately. Cross-PC loading has not been tested. Machine paths, raw rollback folders and active bridge plans are separate from the library.


## Automatic metadata recovery

Keep the manager running while playing. With the matching REFramework script installed, the manager captures metadata at save time. For a completed save, RE4R can include the campaign itself at the end of the clear history. The manager records that ID once and preserves the game's displayed playthrough number.

At the initial title screen, the script sends the system menu snapshot and available file descriptions to the manager. The manager skips conflicting rows and active restoration overrides. It fills missing fields only when the file description and previously verified menu data support the match. The script asks RE4R to read current slots with missing campaign IDs one at a time. It never applies the loaded data, starts gameplay, or writes save files. The manager checks the slot, file hash, ticket and campaign values before linking a save.

Continue playing normally. Leaving the title screen can defer recovery until another launch. Recovery cannot read older versions that are no longer in a game slot. Capture still depends on the manager running and on the game providing usable metadata.

## Build and test on Windows

Use the .NET 11 SDK with Windows Desktop support. Run these commands from the repository root on an interactive Windows desktop with RE4R closed.

~~~powershell
dotnet restore RE4RSaveManager.slnx --locked-mode
dotnet build RE4RSaveManager.slnx -c Release --no-restore
dotnet test RE4RSaveManager.slnx -c Release --no-build
.\tools\Package.ps1 -Version 1.0.0
~~~

See [architecture](docs/Architecture.md), the [audit roadmap](docs/Roadmap.md) and [Lua checks](docs/Research.md#reproducing-the-menu-and-thumbnail-checks). The tests use isolated synthetic files under `.local` and remove their workspaces on exit. WPF scenarios may briefly show a window or tray icon. The packaging script creates local artifacts only. See [packaging and updates](docs/Updates.md).

Run tools/Test-Lua.ps1 with PowerShell 7 and the Visual C++ x64 build tools. It builds a cached interpreter from the [official Lua archive](https://www.lua.org/ftp/) after checking the SHA-256 digest. See [performance checks](docs/Performance.md) and [release verification](docs/Updates.md#release-checklist).
