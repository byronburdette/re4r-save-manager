# RE4R Save Archive · Main Story preview

Run RE4Archive.exe on Windows with .NET 11 Desktop Runtime. Leave it running during play. Minimize keeps the window on the taskbar. By default the X hides the window in the system tray and capture continues. Click the tray icon or launch the app again to reopen it. Right-click the icon for status, Open Archive, Settings and Exit. A red icon indicates a capture issue.

Settings lets you turn off Close to system tray. Start with Windows and Start minimized to tray are independent and both default to off. The first registers the current executable for your Windows account. Disable it before moving the app and enable it again at its new location. Window preferences live in Desktop.json beside the executable.

Exit stops capture after a short grace period and one last scan. The manager waits at least 750 ms and extends the grace period to three seconds for ongoing writes or capture issues, then waits for its worker to finish. A forced termination, a prolonged file lock or an overwrite before the next launch can still leave a version uncaptured.

A background thread listens for file changes independently of the window, checks the configured save folder roughly every 100 ms and periodically rechecks file contents. It reads changed files twice and validates the header and observed PC block size. A failed slot is retried independently. The status line reports capture issues. This does not prove a file will load. It cannot recover a save overwritten before capture or while closed. No waiting or confirmation is required when you save in RE4R. The watcher records distinct file contents per slot.

## Build and test on Windows

The desktop interface uses WPF UI for its dark theme, controls and Fluent icons. NuGet restores the library during build. Keep Wpf.Ui.dll and Wpf.Ui.Abstractions.dll with the other build output when updating the app.

Use the .NET 11 SDK with Windows Desktop support. Close RE4R for the restore checks. From the repository root in PowerShell, run

~~~powershell
dotnet build -c Release
Set-Location .\bin\Release\net11.0-windows
$test = Start-Process .\RE4Archive.exe -ArgumentList '--self-test' -Wait -PassThru
Get-Content .\test.log
if ($test.ExitCode) { throw 'Self-test failed' }
~~~

The self-test uses synthetic buffers in a new Tests subdirectory. It exercises the browser, monitoring, duplicate handling, interrupted restores, and export verification. Never put test files in a game folder. The separate developer option --test requires a specific private regression fixture.

## First launch from source

Use a separate writable installation folder for the build output. Your library, machine configuration, game files and native artwork are excluded from this repository. If you already have a verified export, use the portable library instructions below. For a new library, optionally place your own native atlas images in Pictures, named 00.png through 31.png by pattern number. Missing artwork leaves blank previews. Run the following once from the installation folder.

~~~powershell
$init = Start-Process .\RE4Archive.exe -ArgumentList '--init' -Wait -PassThru
if ($init.ExitCode) { Get-Content .\test.log; throw 'Initialization failed' }
~~~

Initialization refuses to overwrite Archive.sqlite. Create Paths.json beside the executable using your actual local directories. The Saves directory should contain the numbered main story files. Framework points to the reframework directory containing autorun and data.

~~~json
{
  "Saves": "D:/Steam/userdata/YOUR_ACCOUNT/2050650/remote/win64_save",
  "Framework": "D:/SteamLibrary/steamapps/common/YOUR_GAME_DIRECTORY/reframework"
}
~~~

Start RE4Archive.exe normally. Keep a separate verified backup before first use. Steam Cloud should stay disabled for restores. This is an unofficial utility for a specific PC game build.

## Find a reference

Use Grid for native thumbnails and List for a compact timeline. The size slider changes how many thumbnails fit per row. The app remembers the view, size and sort order in Browse.json on this computer.

Press Ctrl+F to search by location, goal, date, label, tag, notes or hash. Each space-separated term must match. Open Filters for chapter, location, difficulty, playthrough, slot and tag. Collapse the panel to see removable chips for active selections. Favorites works alongside these filters. Clear filters resets the search and all selections while preserving the view and sort order. Campaign order groups saves by chapter, then the native progression index, playthrough and save count. This is an approximation when saves span different runs.

Labels, comma-separated tags, favorites and multiline notes belong to the selected archived version. Save changes becomes available when an edit differs from the stored value. Click it below the fields or press Ctrl+S. Switching versions or closing normally also saves edits. Export library includes the annotations in the portable database. Current marks the version whose bytes match the active slot.

## Recycle Bin

Select an older version and click Delete or press Delete while the gallery has keyboard focus. This moves it into the Recycle Bin immediately. Search, campaign counts and favorites in the archive exclude recycled versions. The bin is part of the SQLite library and travels with library exports. Nothing expires automatically.

Open Recycle Bin and select Recover to return a version to the archive with its notes, tags, favorite and campaign link. Recover leaves the game untouched. Use the separate Restore action from the archive to put a version back in its original game slot.

Delete forever and Empty bin require confirmation. Empty bin includes every version in the bin even when filters are active. These operations only remove database records. Existing backup copies remain intact. SQLite can reuse the freed space without shrinking the file.

The app checks the corresponding on-disk slot again before recycling or permanent deletion, including autosaves. A matching live version is protected. If the slot is missing, unreadable or changing, deletion can be blocked until it can be checked. If a recycled version becomes current again, the watcher returns it to the archive. You can clean up older versions while playing.

## Campaigns and lineage

Keep the archive running during play with the updated ONArchive.lua installed. New Main Story save events can supply the native campaign GUID and ordered New Game Plus history. A campaign includes all branches of the same run. A lineage includes every identified run sharing the earliest campaign GUID. Playthrough is a number within that history and can repeat in other campaigns.

Select a save and edit Campaign name for one run or Origin name for its entire lineage. Press Ctrl+S. The names are independent even on the first playthrough. Clearing either name restores its ID in the corresponding filter. Both names are searchable and included in library exports. Choosing an Origin limits Campaign to its family. Choosing a Campaign selects its Origin automatically. Select All campaigns to see the whole family or All origins to browse every run. Hover over the Origin name field for the full chain. Hover over the preview for thumbnail details and the file fingerprint.

Unclassified saves lack a verified identity. With the manager running, select a current save through Main Story → Load Game and let gameplay start. The observer reads its campaign and lineage without requiring another save. The manager checks the selected and successfully loaded slots, the file fingerprint, the campaign ID at gameplay start and any captured save fields. It keeps existing campaign assignments intact. Continue and completed saves that lead to New Game Plus may lack this confirmation. Archived versions must be restored to their original slot before the game can load them. Save capture continues independently when identity data is unavailable.

## Connect the game

With RE4R closed, open the settings gear and click Enable REFramework. This copies Observer.lua to reframework\autorun\ONArchive.lua. Launch the game and open Main Story → Load Game. Scroll normally. The bridge reads native menu metadata and writes ONRows and ONMeta JSON reports under reframework\data. The date and count parser currently expects the English menu and US date format. The archive uses chapter and story progress to look up a texture ID, then maps it to the native image index. The verified Main Story build defines 31 regular combinations across 16 chapters. A missing progress entry within a known chapter defaults to image 0. Campaign completion uses image 16. Menu readings validate known mappings and supply images for unknown chapters. Conflicts are recorded in thumbnail_conflicts for diagnosis. These mappings are specific to this build. Native menu images use the extracted main campaign UV atlas.

To disable the integration close RE4R and remove only ONArchive.lua from autorun. The desktop watcher can still archive files. Previously restored slots can show stale menu labels without the bridge.

## Save-time metadata trial

Keep the archive app running during play. The observer rotates through 32 event files so consecutive saves to one slot can be matched separately. Save contents stay in SQLite. Event records include the game fields and, when observed and matched, the original menu description. For incomplete descriptions the app shows location, objective, chapter and difficulty where the fields map to a unique known value. It keeps the original description empty until captured. Full menu correction on restore still requires the original description. The observer also records a bounded diagnostic report in ONMetaReport.json during testing.

## Restore

**Restore always uses the original manual slot.** If you archive ten versions of slot 13, you can restore any one of them to slot 13. You cannot put two of those versions in slots 13 and 14 to load them side by side. The archive gives you more versions per slot while RE4R keeps its usual slot limit.

Keep Steam Cloud off for this workflow. Close RE4R before restoring. Choose a manual version and click Restore. The original numbered slot must exist. The prompt checks the current file against the archive. A new version is archived and verified before replacement. An existing version is verified and reused. If the file changes during confirmation, the restore stops. Restoring does not create a full backup. Only the selected manual slot is replaced. Global progression files are never restored automatically. Autosaves are archive only.

For records with native fields and file descriptions, the app writes an ONArchiveN.json plan if the bridge is installed. It applies only when slot, timestamp and game description match. The bridge temporarily substitutes the menu row while drawing and restores it afterward. This does not change the global menu cache. Use Load Game and check the slot. If anything looks unexpected, close without saving and keep the backups. Earlier experimental slots 12 and 13 may still show stale game labels.

### Why the destination is fixed

We tested whether changing the filename could move a save to another slot on the PC version of RE4R. We checked both the Load Game menu and the slot information RE4R reported through REFramework.

| Files present during the test | What RE4R reported |
| --- | --- |
| The original `data013Slot.bin` and an identical copy named `data014Slot.bin` | Slot 14 was empty. |
| The same copy in `data014Slot.bin`, with `data013Slot.bin` removed | RE4R still identified the save as slot 13. Slot 14 was empty. |

The second test ruled out the original file taking precedence over the copy. The filename alone cannot reliably assign a destination slot. The manager preserves the archived bytes and uses the original slot for both file replacement and menu correction. Changing a menu label cannot redirect which save the game loads.

## Create Full Backup

Close RE4R and click Create Full Backup to copy the entire live win64_save directory, including global progress, autosaves and manual slots. The app verifies file contents and timestamps and offers to open the new timestamped folder under App\Backups. Previous backups are kept. Use Export library separately to preserve your SQLite history and labels.

## Interrupted restore

The app records a pending restore on D before replacing a slot. It checks the file hash and timestamp before publishing a matching menu correction. If the process stops during replacement, reopen the manager with RE4R closed before launching the game. It will check the pending record against the live file and archive. A natural overwrite expires the temporary menu correction for that slot.

## Portable library

Use Export library to move the archive. The running database uses SQLite write-ahead logging. Leave the associated -wal and -shm files in place and never copy just the open database. The verified export is self-contained.

Export library writes a new verified SQLite copy, including save bytes, metadata, labels, favorites and main campaign pictures. Keep a separate backup. On another PC use the same Steam account and a compatible game build. Close the app, preserve any existing library, put the exported copy beside RE4Archive.exe as Archive.sqlite and update Paths.json for that computer. Install REFramework and enable integration separately. Cross-PC loading has not been tested. Machine paths, raw rollback folders and active bridge plans are separate from the library.


## Automatic metadata recovery

Keep the manager running while playing. With the matching REFramework script installed, the manager captures metadata at save time. For a completed save, RE4R can include the campaign itself at the end of the clear history. The manager records that ID once and preserves the game's displayed playthrough number.

At the initial title screen, the script sends the system menu snapshot and available file descriptions to the manager. The manager skips conflicting rows and active restoration overrides. It fills missing fields only when the file description and previously verified menu data support the match. The script asks RE4R to read current slots with missing campaign IDs one at a time. It never applies the loaded data, starts gameplay, or writes save files. The manager checks the slot, file hash, ticket and campaign values before linking a save.

Continue playing normally. Leaving the title screen can defer recovery until another launch. Recovery cannot read older versions that are no longer in a game slot. Capture still depends on the manager running and on the game providing usable metadata.
