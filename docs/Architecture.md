# Architecture

See [research findings](Research.md) and [packaging](Updates.md). Open RE4RSaveManager.slnx. The solution contains one Windows application and one xUnit project. Keep the installation directory separate from both so a clean build cannot affect the live database.

## Application map

Paths below are relative to [src/RE4RSaveManager](../src/RE4RSaveManager).

| Area | Responsibility |
| --- | --- |
| `Program.cs`, `App.xaml` | Initialize SQLite, enforce a single instance, recover pending restores and load WPF UI resources. |
| `Views` | WPF markup, input, dialogs, window lifetime, focus and gallery virtualization. Related control events share the same window through partial classes. |
| `ViewModels` | `BrowserViewModel` owns the draft and save command. `FilterViewModel` owns the active and suspended archive filters, scope choices, chip removal and reset. `SaveFilter` evaluates search and sort. `SettingsViewModel` applies preferences through CommunityToolkit.Mvvm commands. |
| `Models` | `Entry` describes a save version. `Paths` holds machine-specific folder locations. |
| `Data` | `Bootstrap` initializes a library from `schema.sql`. Each `ArchiveStore` owns a SQLite connection and tracks its current slots. `DatabaseMigrator` opens and upgrades compatible libraries. `SettingsStore` publishes new preferences only after the settings file is written. |
| `Services` | `SaveMonitor` owns the notification loop. `SaveCapture` validates stable slot reads and delegates persistence to `ArchiveStore`. Other services handle restores, backups, recycling, campaigns, thumbnail decoding, Windows startup and tray resources. |
| `Integration/REFramework` | `ObserverInstaller` manages script ownership and installation. `ObserverSession` monitors health. `MenuRow` validates the native fields and `MenuProjection` derives display data. Startup recovery and thumbnail mapping share `StoryChapters`. |

## Runtime boundaries

The desktop and capture worker open separate SQLite connections. `SaveMonitor` uses file notifications plus periodic scans and passes snapshots of current slot hashes to the UI. File capture must continue during modal dialogs and while the window is hidden.

A slot and content hash identify a version. SQLite holds the bytes and metadata. The game sees just the active version. The restore and recycle services check the live files again before acting. A visible list position or an old UI badge cannot authorize a write.

### Background copies and polling

The backup buttons commit the current draft and pass immutable storage paths to a worker. Export Database opens its own read-only connection, uses SQLite backup, verifies the private staged copy and publishes it without overwriting an existing file. The RE4R Backups dialog delegates inventory and verified copies to GameBackups. GameRestore binds confirmation to the selected and live file hashes. Full restores drain the watcher, replace the game folder, then recreate the watcher and refresh current slots. [Full-folder recovery](SaveRestoration.md#full-folder-recovery) runs before opening the archive. The UI samples progress on its existing timer. Normal exit defers closing until completion. Exceptional shutdown joins only the background task, which never waits for WPF. Storage migration still runs exclusively during restart with capture stopped.

The existing process check in ObserverSession supplies the game state. Start in fast mode and stay fast on errors, during play or for two seconds after file activity. Idle polling checks slots and reports once per second. File notifications wake the worker immediately. A transition back to fast mode forces both checks, and full content checks still run every 30 seconds and at exit.

### Desktop lifetime

`Program.RunDesktop` scopes the activation event, named mutex and UI connection. A second launch signals the existing instance. First-run setup uses the storage dialog. The old undocumented `--init` switch had no repository callers and bypassed setup, so it was removed. Synthetic tests call `Bootstrap.Create` directly. Pending restore recovery precedes the initial scan.

Closing to the tray keeps the window and workers alive. Actual exit uses `MainWindow.StopDesktop` for both WPF closure and startup failures. It stops dispatcher callbacks, cancels updates, unregisters tray activation and drains the observer and capture worker. Repeated calls are safe. The worker uses an immutable settings snapshot and its own connection.

`RequestRestart` blocks both restart actions during gameplay or unresolved restore recovery. It commits edits and saves browser preferences. A storage switch waits for close handlers to accept exit, stops capture, verifies the selected database or the staged copy and saves the new settings. Settings store the full Storage.DatabaseFile path. Only older folder-based settings trigger the one-time verified copy to RE4RSaveManager.sqlite. An explicit file choice keeps its filename. Failed switches resume capture on the original library. Only a closed window can schedule a restart. The caller invokes it after a successful dispatcher exit and disposal of the old instance handles and database. Keep Velopack restarts explicit.

### Browser state

The five editor text fields use two-way bindings. Preserve a draft by save ID when background capture refreshes the gallery. If campaign data arrives during editing, refresh the names for the new identity and retain the note, label and tags. Persist before changing selection. Failed writes must leave the draft dirty.

The Recycle Bin suspends a typed filter snapshot, including campaign and origin IDs, independently of labels and counts. Restore the archive sort when saving settings from the bin. WPF handles focus, popup placement, selection events, scrolling and virtualization. Keep control references out of view models.

Refresh still reads the complete metadata query. For a matching ID, slot and raw JSON, reuse the typed menu row. Recompute inferred labels across the new result before comparing entire entries and live flags to reuse unchanged cards. The previous gallery bounds the cache. See the [performance measurements](Performance.md).

Keep native JSON for exact comparison and restore. Typed display values, including inferred labels and loaded facts, never constitute a restorable native row.

## SQLite compatibility

SQLite application ID `0x52453452` identifies the library. Schema version 2 adds a native_labels dictionary keyed by label kind and numeric ID. It contains English display text shared by current and archived saves. Version 1 libraries go through the same verified backup and transactional upgrade as unversioned libraries. The embedded `schema.sql` is the baseline for new libraries and compatible, unversioned libraries. Existing files must have the expected core tables, keys and column layouts before upgrade. Newer versions and foreign identities are rejected. A version 1 app cannot open a version 2 library. Preserve the pre-upgrade copy for rollback.

A legacy upgrade first creates a standalone recovery copy in the configured library backup directory. It checks SQLite integrity, foreign key relationships and the hashes of all saves and pictures. The migration takes a write transaction, checks that no other connection committed a change since the backup started, then applies the schema and identity together. Interrupted transactions can be retried. The backup is retained. An ordinary launch of a current-version library skips the backup and schema writes.

The executable embeds 32 Main Story PNGs by native pattern index. Bootstrap inserts them into new libraries before publishing the database. After restore recovery, startup checks the existing indices and fills gaps in one transaction. Complete sets require no writes. Existing images retain their stored hashes and normal verification.

## Tests

[DesktopTests](../tests/RE4RSaveManager.Tests/DesktopTests.cs) launches one process per scenario because WPF allows one application instance per application domain. The test host uses the production window against generated files. The archive scenario includes the gallery, annotations, restoration, recycling, export, monitoring and corruption checks. Other scenarios cover startup metadata, tray interaction, shutdown during writes and storage restart. The restart scenario simulates pending recovery, cancelled closure, a conflicting destination, resumed capture and a verified copy with a pending draft. It uses a callback in place of launching another executable. Focused tests cover lineage, edit state and slot protection.

Use the [build commands](../README.md#build-and-test-on-windows). Game loading and Steam synchronization require separate integration checks.

## Test execution

The test project uses xUnit v3 with the Visual Studio adapter for VSTest. The `xunit.v3.mtp-off` package keeps the existing `dotnet test` commands and GitHub filters without adding a second test platform.

[ScenarioHost](../tests/RE4RSaveManager.Tests/ScenarioHost.cs) is the test executable’s entry point. It delegates ordinary test discovery and execution to xUnit’s in-process runner. The parent test starts each WPF scenario in a separate process with a single-threaded apartment and a disposable workspace. The reserved `--scenario` switch keeps those child processes from launching the suite again. The [benchmark command](Performance.md) uses the same entry point.

Run the complete suite locally with the [build and test commands](../README.md#build-and-test-on-windows). On GitHub, pushes run the non-desktop tests. To include the seven desktop scenarios, run **Windows checks** manually with the desktop option enabled.
