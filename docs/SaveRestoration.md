# Save restoration

The [original-slot experiments](Guide.md#why-the-destination-is-fixed) explain why the restore dialog has no destination picker. Renaming a save did not change the slot RE4R reported.

1. RestoreService checks for a closed game, an existing manual slot and a verified archive entry. It records the current hash and timestamp for confirmation.
2. After confirmation, the service checks the destination again. It preserves the outgoing version in SQLite, reusing an existing verified copy when possible. It leaves unrelated slots and global progress alone.
3. With the bridge installed, it records a pending menu correction. SaveFiles stages and verifies the replacement, then rechecks the destination before each replacement attempt.
4. The service rereads the slot and verifies its timestamp and hash. Recovery publishes a correction only if the live file matches the intended version. The bridge checks the game description before drawing the corrected row.

If a write was interrupted, reopen the manager before launching RE4R. Keep the game closed during recovery. Menu correction can fail even after a successful file replacement.

The game can display stale chapter data while loading the right save. Replacing the entire global system file to correct a label could roll back unrelated progress. The bridge temporarily corrects the matching row during drawing.

## Full-folder recovery

Only the separate RE4R Backups dialog requests a complete rollback. GameBackups lists timestamped folders, including older PreCloud snapshots where only the nested `win64_save` is eligible. It skips incomplete staging directories and rejects links. New backups record a SHA-256 digest of relative names, file contents and write times alongside the folder. Older backups have no creation-time digest.

After explicit confirmation, the worker verifies the staged files, creates a verified safety copy, checks the game is closed and rechecks both versions against the confirmation. A pending single-slot restore prevents the operation. The worker journals the swap in `Data/game-restore-pending.json` before moving the active directory aside. The verified staging folder and previous folder are siblings of the live path, so publication uses same-volume renames even with backups on a different drive.

At startup with RE4R closed, an absent live folder is recovered from the previous directory. A fully published replacement matching the journal can finish cleanup. If unexpected content prevents reconciliation, keep the live, previous and incoming folders, the safety backup and the journal for inspection. Do not let Steam sync until you know which version to keep. The manager never restores Steam’s `remotecache.vdf` from the surrounding PreCloud snapshot.
