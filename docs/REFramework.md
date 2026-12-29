# REFramework integration

[Observer.lua](../src/RE4RSaveManager/Integration/REFramework/Observer.lua) is embedded in the executable. The manager installs it as RE4RSaveManager.lua under REFramework’s autorun folder. See [setup and limitations](Guide.md#connect-the-game).

- The watcher can archive files independently. The observer supplies game metadata, campaign identity and restored menu corrections.
- MetadataService correlates the journal, menu reports and loaded-save events. MenuFields validates native fields. StartupRecovery processes missing metadata for current slots using session and request identifiers.
- ThumbnailMap uses chapter and story progression. The times-saved counter does not select artwork. ThumbnailService decodes native images from SQLite.
- Campaign IDs distinguish independent runs. Playthrough numbers can repeat. CampaignService checks ancestry and removes a completed campaign’s own trailing ID from its ancestor list when the game includes it.

Use the game’s slot identity to match menu data. Keep the schema and observer at their expected output names when changing the build.

## Native fields and language limits

The observer reads RE Engine objects through REFramework. SlotIndex identifies the slot. ChapterID and SaveSlotProgressNo drive thumbnail selection, with JustMainCampaignCleared marking a completed run. Campaign identity comes from _CurrentCampaignUniqueGuid and _ClearedCampaignGuids. These associations do not depend on translated labels.

The browser prefers native chapter, SaveCount and MainCampaignClearCount values when available. The manager maps native difficulty ranks 10, 20, 30 and 40 to Assisted, Standard, Hardcore and Professional. Area and goal prefer native messages, followed by the file's own description and unambiguous matches in the library. Completed saves suppress both fields.

### Native label lookup verified in Main Story Load Game

A temporary read-only probe resolved the following message GUIDs on the tested build.

| Save field | Method |
| --- | --- |
| Difficulty | `chainsaw.SaveLoadMenuGuiBehavior.getDifficultyText` |
| LastSaveGimmickCotextID | `chainsaw.SaveLoadMenuGuiBehavior.getSavePointText` |
| Purpose | `chainsaw.PurposeManager.getPurposeAsGuid` |

Use `via.gui.message.get(System.Guid)` for the active language. The overload with a second `via.Language` parameter returned English and French without changing game settings. Select that overload by inspecting parameter types. Lookup by the compact two-argument signature failed. Difficulty messages include decorative dashes. The save point gives the specific location, not the broader region.

Across 21 rows, 18 ordinary rows matched both English labels directly, including the autosave. Two restored rows had stale IDs before draw correction. Their corrected IDs matched other verified rows with the expected labels. Resolve from the effective row after correction. A completed row returned a rejected placeholder for the location and a leftover final objective. Suppress both for completed saves.

The observer requests English (language 1) to match the manager UI. It keeps only plain strings and method definitions between calls. A save event may lack the menu instance needed to resolve a save point. Visiting the menu provides another opportunity. Each report keeps the optional labels outside the raw row. The manager checks the accompanying point and purpose against that row before caching names in SQLite. Rejected placeholders, missing messages and lookup failures never replace restore data. Live Main Story Load Game testing confirmed the integrated observer returned matching names for all ordinary entries, including corrected rows, and suppressed labels on completed data. Save Game and new writes still need separate verification.

### Independent file checks

A restored slot can have stale native system metadata. Keep the independent file checks. The Lua observer compares the file's save and run counters with the event. FileDetail in C# checks the six-line completed or eight-line ordinary record, including the duration, numeric chapter and counters. It reads positions and delimiters without searching for English field names. Startup recovery still checks other records for ambiguous location and difficulty evidence. Unknown layouts, reordered fields and different numeral systems are outside the verified formats. Never use a translated label as proof of file identity.

Exact file comparisons still use the original description. Save matching uses native timestamps, slot identity and file hashes. The optional image cross-check compares the displayed time to the exact native second. It understands year-first dates, US slash dates, day-first dotted dates and unambiguous day-first slash dates with a 24-hour clock. Conflicting readings are discarded. A missing observation leaves the native chapter and progress mapping available.

## Matching and recovery

A menu timestamp has only second-level precision. The manager compares the save-time and report-time UTC offsets and skips a row when another archived version of the same slot can explain that timestamp. If a menu timestamp is one second early, an existing save event can corroborate the row. Other sources may contribute display names alone when the live hash, archived native fields and original description already match. This exception never changes a save’s restore metadata or thumbnail. The journal uses its finer-grained event timing. Load and recovery responses also require matching slot and content identifiers.

Restore plans retain the original local timestamp and include a second value calculated with the offset at restore time. The updated observer accepts either exact second only with matching native slot and description. An older observer only understands the original timestamp. If the offset changes between restore and launch, a new correction may be needed. The manager never accepts an arbitrary one-hour difference.

Starting with observer 1.1.1, a restored entry can also match exactly one second early. RE4R can record the description before the file finishes writing. Keep the manager running through title startup for this check. The manager requires an unambiguous timestamp, matching archive and disk timestamps, matching slot, native description and menu fields in the restore plan, and a fresh hash of the live file. It sends the observed second and hash in `RE4RMissing.json` under `confirmed.sN` for slot N. The observer checks the startup session, hash against `RE4RCurrentFiles.json`, and one-second difference against the plan. This exception lasts only for that script session. The displayed time remains the game's own.

If the correct save loads under a stale label, compare the startup and recovery sessions, then check the confirmation and current hash before inspecting the two menu layouts. Never widen the time window to force a match.

A malformed or locked report can leave individual fields pending. Other report sources continue processing independently. Avoid overwriting a customized observer when upgrading.

## Diagnostic mode for developers

Normal play needs no configuration. The observer reads `RE4RDiagnostics.json` in the configured REFramework **data** folder once at script startup. This option belongs to the developer troubleshooting workflow. Get permission before starting RE4R or changing installed files. Run from the repository on the owner's D drive with the game closed. Adjust the settings path for other installations.

~~~powershell
$framework = (Get-Content -Raw -LiteralPath '..\Data\Settings.json' | ConvertFrom-Json).Storage.Framework
$reports = Join-Path $framework 'data'
$flag = Join-Path $reports 'RE4RDiagnostics.json'
if (Test-Path -LiteralPath $flag) { throw 'Inspect the existing diagnostic request first.' }
@{expires=[DateTimeOffset]::UtcNow.AddMinutes(15).ToUnixTimeSeconds()} |
    ConvertTo-Json -Compress | Out-File -LiteralPath $flag -Encoding ascii -NoClobber
~~~

Launch RE4R, open the relevant menu, and reproduce the issue. Check file modification times before trusting reports. Requests more than one hour ahead, missing files and expired requests leave tracing off. Tracing stops after expiry at the next 60-frame check. Removing the flag prevents activation on the next launch. Close the game and remove only the flag you created. Keep diagnostic files private. Delete only test outputs you own, preserving pre-existing files.

- `RE4RMenuCheck.json` records menu layouts, matched slots and temporary substitutions. Compare the screen's file and detail indices by slot. Check errors, stopped state and swaps versus restores. A difference during a draw needs another sample after the menu settles.
- `RE4RMetaReport.json` records hook setup, calls, type information, errors and the most recent 64 events. Check whether the expected hook ran and compare the event order with the journal. The trace may contain campaign identifiers and descriptions.
- Normal mode still reads native thumbnail patterns and writes production metadata. Never remove production messages as diagnostic cleanup. Run `lua tests/ObserverLayouts.lua` to check both modes without a game.

## Report files

The script reads `RE4RRestore{slot}` for draw plans, `RE4RCurrentFiles` for hashes and `RE4RMissing` for recovery requests. It writes alternating `RE4RRows`, rotating `RE4RMeta00` through `RE4RMeta31`, `RE4RLoadedSave`, `RE4RStartup` and per-slot `RE4RRecovered` JSON. Observer 2.0.0 and the desktop manager use protocol 2. Update both together with the game closed. Only the current file names are read. Keep a single observer in autorun.

## Version and health contract

The desktop release, observer version and protocol revision evolve independently. Update the Lua header, health payload and ObserverProtocol together. Increment the observer version when shipping script changes. Increment the protocol for incompatible communication changes. The existing journal revision 2 is independent of health protocol 2.

While RE4R is running, a desktop challenge in RE4RRequest.json contains a fresh random token. Every five seconds the observer can echo it in RE4RHealth.json with the session, observer version, protocol, readiness, diagnostics flag and first failed stage. Startup failure, no reply or a stale token cannot establish a connection. The heartbeat contains no save data. A healthy reply establishes script activity, not successful capture of a particular save. Detailed errors stay in the local REFramework log.

## Script upgrades and rollback

The installer only replaces exact approved hashes. Preserve both LF and CRLF digests of each released script in ObserverInstaller.Known before shipping a changed observer. Check the shipped bytes, not just a version comment. Never approve a user installation simply because the filename matches. A missing observer requires explicit enablement. Unknown scripts, links, and newer versions require review. Upgrades recheck the running game and script immediately before atomic replacement. Neither REFramework nor any other mod is updated.

The previous bytes are kept in the manager's Data/ObserverRollback folder as a SHA-256 digest with a .bak extension. A pre-existing backup must match exactly. The backup directory is outside autorun. Verification failure after replacement needs inspection because an external edit may have intervened.

To roll back with the owner's approval, close RE4R and exit the manager from the tray. Create an empty file named HoldUpdates without an extension in Data/ObserverRollback. Verify the chosen backup with Get-FileHash and compare its SHA-256 to the filename. Preserve the outgoing script outside autorun and restore only the verified backup to autorun/RE4RSaveManager.lua. Do not change any save or correction files. The hold prevents the next launch from reinstalling the upgrade. Older scripts can lack health reporting or the second timestamp. Remove HoldUpdates with both processes closed when ready to resume upgrades.

## Checking a live session

The manager checks the installed observer every five seconds on a separate worker, including when minimized. Settings displays the result. The script replies every five seconds while the game is updating frames. A new game process gets a new token. Allow 90 seconds for initialization. After the first valid reply the freshness window is 25 seconds. Long loading screens, suspension or pausing frame execution can cause a temporary warning. The next valid reply clears it. A reported failed stage remains visible for that script session. Check the local REFramework log before restarting.

When troubleshooting, check the startup token, protocol, session, file age, ready flag and failure field in that order. Never edit the reply to simulate success. Freshness and session checks prevent stale status. They do not authenticate untrusted software. If the tray flags integration only, check whether new save bytes continue to arrive separately from metadata.

### Live test checklist

1. Agree on game launch, test library, temporary observer changes and which existing save may be loaded. Obtain separate permission before writing saves, changing slots, starting New Game Plus or changing Steam settings. Use a verified library export and preserve script and report state privately. Never run two copies of the observer.
2. Confirm Installed with RE4R closed, Waiting during startup, Connected with a fresh token and Installed after closing. Check a second process gets a new token. Test a normal session and a short diagnostic session separately.
3. Use the same menu position and settings. Let the scene settle. Record private bytes, working set, CPU time and elapsed time at a fixed interval before, during and after repeated menu cycles. Compare single and multiple matching corrections when available. Check both Load Game and the typewriter Save Game list, without confirming an overwrite. Verify the actual loaded location separately.
4. Compare diagnostic draw, swap, restore and error counts by slot. Check the original object was restored, and watch for sustained growth across repeated comparable cycles. A process memory trend alone cannot prove per-object retention. Inspect the relevant [REFramework object lifetime documentation](https://cursey.github.io/reframework-book/api/types/REManagedObject.html) before any reference changes. Never release a game-owned object speculatively.
5. Record the game build, observer version, time sampled, menu coverage and limits of the results. Restore the agreed installation state and verify hashes. Remove only the test artifacts created for this session.
