# Save restoration

The [original-slot experiments](../README.md#why-the-destination-is-fixed) explain why the restore dialog has no destination picker. Renaming a save did not change the slot RE4R reported.

1. RestoreService checks for a closed game, an existing manual slot and a verified archive entry. It records the current hash and timestamp for confirmation.
2. After confirmation, the service checks the destination again. It preserves the outgoing version in SQLite, reusing an existing verified copy when possible. It leaves unrelated slots and global progress alone.
3. With the bridge installed, it records a pending menu correction. SaveFiles stages and verifies the replacement, then rechecks the destination before each replacement attempt.
4. The service rereads the slot and verifies its timestamp and hash. Recovery publishes a correction only if the live file matches the intended version. The bridge checks the game description before drawing the corrected row.

If a write was interrupted, reopen the manager before launching RE4R. Keep the game closed during recovery. Menu correction can fail even after a successful file replacement.

The game can display stale chapter data while loading the right save. Replacing the entire global system file to correct a label could roll back unrelated progress. The bridge temporarily corrects the matching row during drawing.
