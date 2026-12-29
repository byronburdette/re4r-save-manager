# Steam Cloud

The manager writes the local game slot. Steam handles synchronization. The manager leaves Steam settings and cache management to Steam. Export the SQLite library separately.

## What we verified

On one Windows PC, Steam detected a manager restore on game launch and uploaded the changed slot after exit. We switched to another archived version and then restored the original. After each cycle we downloaded the file from Steam Remote Storage and compared its SHA-256 hash with the expected local version. Both matched, including the return to the older timestamp.

Before those cycles, one Steam cache entry disagreed with the live file and the remote download returned an error. Both problems cleared during testing. The original cause is unknown. A successful sync message alone did not establish that the remote file was retrievable.

## Using Cloud with restores

The tested single-PC workflow worked with Cloud enabled. Wait for Steam to finish any previous sync, close the game, restore the version, then launch through Steam. Let the next sync finish after exit. If Steam presents a conflict, preserve the local files and check which version you want before resolving it.

We did not test simultaneous changes across computers or every global unlock. **RE4R Backups** preserves the live save directory. Full-folder restores have been tested with disposable folders only. The manager leaves Steam Cloud settings and cache files alone. **Export Database** preserves the SQLite archive.
