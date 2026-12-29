# User guide

[Download and setup](../README.md#installation-and-storage) · [Find a save](#find-a-reference) · [Campaigns](#campaigns-and-lineage) · [Restore](#restore) · [Backups](#re4r-backups) · [Export Database](#portable-library)

## Background capture

Run RE4RSaveManager.exe on Windows with .NET 11 Desktop Runtime. Leave it running during play. Minimize keeps the window on the taskbar. By default the X hides the window in the system tray and capture continues. Click the tray icon or launch the app again to reopen it. Right-click the icon for status, Open Archive, Settings and Exit. A red icon indicates a capture issue.

Settings lets you turn off Close to system tray. Start with Windows and Start minimized to tray are independent and both default to off. The first registers the current executable for your Windows account. Disable it before moving the app and enable it again at its new location. Storage paths, window preferences and browser settings live in Data/Settings.json.

Exit stops capture after a short grace period and one last scan. The manager waits at least 750 ms and extends the grace period to three seconds for ongoing writes or capture issues, then waits for its worker to finish. A forced termination, a prolonged file lock or an overwrite before the next launch can still leave a version uncaptured.

A background thread listens for file changes independently of the window, checks the configured save folder roughly every 100 ms during play (once per second when idle with RE4R closed) and periodically rechecks file contents. It reads changed files twice and validates the header and observed PC block size. A failed slot is retried independently. The status line reports capture issues. This does not prove a file will load. It cannot recover a save overwritten before capture or while closed. No waiting or confirmation is required when you save in RE4R. The watcher records distinct file contents per slot.

## Installation and storage

Extract the portable ZIP into a writable App directory and launch RE4RSaveManager.exe there. Keep the launcher, Update.exe, current directory and Velopack metadata together. This build requires the Windows x64 .NET 11 Desktop Runtime. Give the app a dedicated parent directory.

First launch checks Steam for RE4R and its saves. Confirm the suggested paths before continuing. The game and Steam user data can be on different drives.

- **Game missing** — In Steam, right-click Resident Evil 4 → **Manage → Browse local files**. In setup, browse to that folder (containing `re4.exe`) or its `reframework` subfolder.
- **REFramework missing** — Close the game. Use **Download REFramework** to open [Nexus Mods](https://www.nexusmods.com/residentevil42023/mods/12). Extract `dinput8.dll` beside `re4.exe`. Check any existing loader before replacing it. Start the game once, close it, then choose **Check again**. Setup checks for the `autorun` and `data` folders. Only a live connection confirms that the script runs.
- **Saves missing or multiple accounts** — Choose `Steam\userdata\<account>\2050650\remote\win64_save` for the account you play on. Create a save in the game first if necessary.

New installations default to `Data/RE4RSaveManager.sqlite`. Choose **Create new database** to pick a different filename, or **Open existing database** to use an export directly. The manager fills in any missing Main Story thumbnails.

Open **Settings → Storage locations** to change the active file later. Close RE4R before choosing **Apply and restart**.

- **Open existing database** uses the selected file in place. It checks compatibility, database integrity and the checksums of saves and thumbnails. Future changes go into that file. Your previous collection stays separate. The manager scans the current in-game slots when it starts.
- **Move current database** copies the current collection to a new file, verifies it and switches to it. The original stays in place for recovery. Pick a filename with no existing database or SQLite recovery files.
- **RE4R Save Backups** defaults to `Backups/Game`. **Database Backups and Exports** defaults to `Backups/Library`. Changing a folder affects future backups only.

When upgrading from 1.1.7 or earlier, the manager makes a verified copy of the configured `Library.sqlite` as `RE4RSaveManager.sqlite` in the same folder. The previous file remains as a recovery copy. If the new name or its SQLite recovery files already exist, the manager continues using the old file. Check the active path in Settings before removing any copies.

On first opening a compatible unversioned library, the manager saves a verified pre-upgrade copy in your library backup folder. Allow space for a full copy. It leaves the original library unchanged if backup verification fails. See [SQLite compatibility](Architecture.md#sqlite-compatibility).

If migrating from an older release, read the [migration notes](Updates.md#upgrading-a-legacy-installation) before first launch. Keep a separate verified backup. Read the [Steam Cloud precautions](SteamCloud.md) before restoring.

## Updates

The manager checks once when the process starts. Use **Settings → Check for updates** to check again. Available updates download in the background. **Restart to update** appears in the window and Settings when ready. Close the game before restarting. Closing to tray, exiting normally and starting again leave a pending update unapplied.

## Find a reference

Use Grid for native thumbnails and List for a compact timeline. The size slider changes how many thumbnails fit per row. The app remembers the view, size and sort order in Settings.json on this computer.

Press Ctrl+F to search by location, goal, date, label, tag, notes or hash. Each space-separated term must match. Open Filters for chapter, location, difficulty, playthrough, slot and tag. Collapse the panel to see removable chips for active selections. Turn on **Current** to see only the versions in the game right now. Sort by **Slot number** to see the autosave first, followed by occupied manual slots in game order. Current works alongside Favorites, search and the other filters. Clear filters resets the search and all selections while preserving the view and sort order. Campaign order groups saves by chapter, then the native progression index, playthrough and save count. This is an approximation when saves span different runs.

Autosave is separate from the numbered manual slots. A completed campaign appears as **Completed** in the chapter filter and **New Playthrough** on the card unless you give it a personal label. RE4R records Chapter 16 in the description and selects the village thumbnail for this entry. The manager uses the campaign completion flag to distinguish it from a playable Chapter 16 save.

Labels, comma-separated tags, favorites and multiline notes belong to the selected archived version. Save changes becomes available when an edit differs from the stored value. Click it below the fields or press Ctrl+S. Switching versions or closing normally also saves edits. Export Database includes the annotations in the portable database. Current marks the version whose bytes match the active slot.

![List view with the older Merchant Hideout save selected](images/list.png)

## Recycle Bin

Select an older version and click Delete or press Delete while the gallery has keyboard focus. This moves it into the Recycle Bin immediately. Search, campaign counts and favorites in the archive exclude recycled versions. The bin is part of the SQLite library and travels with library exports. Nothing expires automatically.

Open Recycle Bin and select Recover to return a version to the archive with its notes, tags, favorite and campaign link. Recover leaves the game untouched. Use the separate Restore action from the archive to put a version back in its original game slot.

Delete forever and Empty bin require confirmation. Empty bin includes every version in the bin even when filters are active. These operations only remove database records. Existing backup copies remain intact. SQLite can reuse the freed space without shrinking the file.

The app checks the corresponding on-disk slot again before recycling or permanent deletion, including autosaves. A matching live version is protected. If the slot is missing, unreadable or changing, deletion can be blocked until it can be checked. If a recycled version becomes current again, the watcher returns it to the archive. You can clean up older versions while playing.

## Campaigns and lineage

Keep the archive running during play with the updated RE4RSaveManager.lua installed. New Main Story save events can supply the native campaign GUID and ordered New Game Plus history. A campaign includes all branches of the same run. A lineage includes every identified run sharing the earliest campaign GUID. Playthrough is a number within that history and can repeat in other campaigns.

Select a save and edit Campaign name for one run or Origin name for its entire lineage. Press Ctrl+S. The names are independent even on the first playthrough. Clearing either name restores its ID in the corresponding filter. Both names are searchable and included in library exports. Choosing an Origin limits Campaign to its family. Choosing a Campaign selects its Origin automatically. Select All campaigns to see the whole family or All origins to browse every run. Hover over the Origin name field for the full chain. Hover over the preview for thumbnail details and the file fingerprint.

![Save inspector with independent origin and campaign names, a personal label, tags and notes](images/details.png)

Unclassified saves lack a verified identity. With the manager running, select a current save through Main Story → Load Game and let gameplay start. The observer reads its campaign and lineage without requiring another save. The manager checks the selected and successfully loaded slots, the file fingerprint, the campaign ID at gameplay start and any captured save fields. It keeps existing campaign assignments intact. Continue and completed saves that lead to New Game Plus may lack this confirmation. Archived versions must be restored to their original slot before the game can load them. Save capture continues independently when identity data is unavailable.

## Connect the game

The first launch with a version 1 library makes a verified copy in the configured library backup directory before adding the native label dictionary. Keep this copy if you might switch back to an older manager. The older manager cannot open an upgraded library.

With RE4R closed, select **Enable integration** during setup or in Settings. This writes the embedded Observer.lua to reframework\autorun\RE4RSaveManager.lua. Launch the game and open Main Story → Load Game. Scroll normally. The bridge reads native menu metadata and writes RE4RRows and RE4RMeta JSON reports under reframework\data. The browser requests English locations and objectives directly from RE4R, regardless of the selected game language. Visiting Load Game can fill in names for older versions with the same IDs. File validation depends on the layout of the description. Optional image verification also depends on the displayed date format. Other languages and date formats may leave metadata incomplete. The archive uses chapter and story progress to look up a texture ID, then maps it to the native image index. The verified Main Story build defines 31 regular combinations across 16 chapters. A missing progress entry within a known chapter defaults to image 0. Campaign completion uses image 16. Menu readings validate known mappings and supply images for unknown chapters. Conflicts are recorded in thumbnail_conflicts for diagnosis. These mappings are specific to this build. Native menu images use the extracted main campaign UV atlas.

If the configured REFramework folders disappear, use **Settings → Locate** to change paths or **Check again** to repeat detection. Confirm a path change with **Apply and restart**. If a script fails to connect, use **Troubleshoot** to review setup. The manager leaves custom scripts alone.

Settings shows **Integration installed** while the game is closed and **Connected** after the active game session replies. Allow up to 90 seconds for game startup. A stale or missing reply triggers a warning. The save watcher runs independently. Previously recognized observer scripts upgrade automatically with RE4R closed. Modified or unknown scripts require review. See [observer upgrades and rollback](REFramework.md#script-upgrades-and-rollback).

To disable the integration close RE4R and remove only RE4RSaveManager.lua from autorun. The desktop watcher can still archive files. Previously restored slots can show stale menu labels without the bridge.

![Settings showing the installed observer and tray options](images/settings.png)

## Save-time metadata

Keep the archive app running during play. The observer rotates through 32 event files so consecutive saves to one slot can be matched separately. Save contents stay in SQLite. Event records include the game fields and, when observed and matched, the original menu description. For incomplete descriptions the app shows location, objective, chapter and difficulty where the fields map to a unique known value. It keeps the original description empty until captured. Full menu correction on restore still requires the original description. Detailed tracing requires [diagnostic mode](REFramework.md#diagnostic-mode-for-developers).

## Restore

**Restore always uses the original manual slot.** You can archive many versions of a save, but only one version can occupy that slot at a time. Restoring an older version replaces the current one in the same slot.

See [Steam Cloud](SteamCloud.md) for the tested workflow. Close RE4R before restoring. Choose a manual version and click Restore. The original numbered slot must exist. The prompt checks the current file against the archive. A new version is archived and verified before replacement. An existing version is verified and reused. If the file changes during confirmation, the restore stops. A single-slot restore changes only that manual slot and leaves global progress alone. For a complete rollback, including the autosave and system data, use [RE4R Backups](#re4r-backups).

For records with native fields and file descriptions, the app writes an RE4RRestoreN.json plan if the bridge is installed. It applies only when slot, timestamp and game description match. The bridge temporarily substitutes the menu row while drawing and restores it afterward. This does not change the global menu cache. Use Load Game and check the slot. If anything looks unexpected, close without saving and keep the backups. Slots restored without a menu correction may still show details from a previous save.

### Why the destination is fixed

We tested whether changing the filename could move a save to another slot on the PC version of RE4R. We checked both the Load Game menu and the slot information RE4R reported through REFramework.

| Files present during the test | What RE4R reported |
| --- | --- |
| We gave a copy of the save the destination slot's filename and kept the original file. | The destination slot appeared empty. |
| We removed the original file and left the renamed copy in place. | RE4R still associated the save with its original slot. The destination slot appeared empty. |

The second test ruled out the original file taking precedence over the copy. The filename alone cannot reliably assign a destination slot. The manager preserves the archived bytes and uses the original slot for both file replacement and menu correction. Changing a menu label cannot redirect which save the game loads.

## RE4R Backups

Use **RE4R Backups** to protect the files RE4R reads directly. Use **Export Database** separately for your Save Manager collection, including archived versions and notes.

1. Close RE4R and let Steam finish syncing. Open **RE4R Backups** to see the newest copies first, with their dates, sizes and file counts.
2. Choose **Create Backup** to copy the entire `win64_save` folder. **Open Backup Folder** opens the location configured under **Settings → Storage locations**. Keep each new backup’s matching `.sha256` file alongside the folder.
3. To roll back, select the desired backup and choose **Restore Backup**. Check the date before confirming. This replaces every current slot, the autosave and system data including global unlocks. A slot missing from the backup will disappear from the game. Steam Cloud may sync those changes or offer a conflicting version. Review [Steam Cloud guidance](SteamCloud.md) before choosing.
4. To undo a restore, select the **Before restore** backup made just before that operation. Earlier backups remain available. Each restore needs room for the safety backup and a temporary copy beside the active saves.

To remove one backup, select it and choose **Delete Backup**. Review the date and folder before confirming. This removes the selected folder and its matching checksum file, including any snapshot metadata in older PreCloud folders. Windows uses its Recycle Bin where available. Deletion may be permanent on other storage. The manager checks the backup again before deletion. If it reports unexpected contents, use **Open Backup Folder** to inspect them.

**Legacy** backups lack the original checksum. The manager checks the save format and verifies the restored files against the selected folder. It cannot establish whether files have changed since the original backup. Use only backups you trust from the same Steam account.

If interrupted, keep RE4R closed and reopen Save Manager before launching the game. See [full-folder recovery](SaveRestoration.md#full-folder-recovery). A full restore leaves your database, Steam cache and REFramework scripts in place. The manager rescans active slots afterward.

## Interrupted restore

The app records a pending restore in Data before replacing a slot. It checks the file hash and timestamp before publishing a matching menu correction. If the process stops during replacement, reopen the manager with RE4R closed before launching the game. It will check the pending record against the live file and archive. A natural overwrite expires the temporary menu correction for that slot.

## Portable library

Use Export Database to move the archive. The running database uses SQLite write-ahead logging. Leave the associated -wal and -shm files in place and never copy just the open database. The verified export is self-contained.

Export Database writes a new verified SQLite copy, including save bytes, metadata, labels, favorites and main campaign pictures. Keep a separate backup. On another PC use the same Steam account and a compatible game build. Download the export to a local folder. Choose **Open existing database** during setup or in **Settings → Storage locations**. You can keep the timestamped filename. If you want the export to remain a snapshot, open a copy of it. Configure the game and REFramework paths for that computer. Install REFramework and enable integration separately. Cross-PC loading has not been tested. Machine paths, raw rollback folders and active bridge plans are separate from the library.


## Automatic metadata recovery

Keep the manager running while playing. With the matching REFramework script installed, the manager captures metadata at save time. For a completed save, RE4R can include the campaign itself at the end of the clear history. The manager records that ID once and preserves the game's displayed playthrough number.

At the initial title screen, the script sends the system menu snapshot and available file descriptions to the manager. The manager skips conflicting rows and active restoration overrides. It fills missing fields only when the file description and previously verified menu data support the match. The script asks RE4R to read current slots with missing campaign IDs one at a time. It never applies the loaded data, starts gameplay, or writes save files. The manager checks the slot, file hash, ticket and campaign values before linking a save.

Continue playing normally. Leaving the title screen can defer recovery until another launch. Recovery cannot read older versions that are no longer in a game slot. Capture still depends on the manager running and on the game providing usable metadata.
