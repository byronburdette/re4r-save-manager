# Architecture

See [research findings](Research.md) and [packaging](Updates.md). Open RE4RSaveManager.slnx. The solution contains one Windows application and one xUnit project. Keep the installation directory separate from both so a clean build cannot affect the live database.

## Application map

Paths below are relative to [src/RE4RSaveManager](../src/RE4RSaveManager).

| Area | Responsibility |
| --- | --- |
| `Program.cs`, `App.xaml` | Initialize SQLite, enforce a single instance, recover pending restores and load WPF UI resources. |
| `Views` | WPF markup, input, dialogs, window lifetime, focus and gallery virtualization. Related control events share the same window through partial classes. |
| `ViewModels` | CommunityToolkit.Mvvm provides change notifications and the save command. `SaveFilter` evaluates search, campaign scope, filters and sort order independently of controls. |
| `Models` | `Entry` describes a save version. `Paths` holds machine-specific folder locations. |
| `Data` | `Bootstrap` initializes a library from `schema.sql`. Each `ArchiveStore` owns a SQLite connection and tracks its current slots. `DatabaseMigrator` identifies and upgrades compatible libraries. |
| `Services` | Save monitoring, verified writes, restores, backups, recycling, campaigns, thumbnail decoding and tray resources. |
| `Integration/REFramework` | The Lua observer and C# report validation, event matching, recovery and thumbnail mapping. |

## Runtime boundaries

The desktop and capture worker open separate SQLite connections. `SaveMonitor` uses file notifications plus periodic scans and passes snapshots of current slot hashes to the UI. File capture must continue during modal dialogs and while the window is hidden.

A slot and content hash identify a version. SQLite holds the bytes and metadata. The game sees just the active version. The restore and recycle services check the live files again before acting. A visible list position or an old UI badge cannot authorize a write.

## SQLite compatibility

The first managed schema uses SQLite application ID `0x52453452` and user version 1. The embedded `schema.sql` is the baseline for new libraries and compatible, unversioned libraries. Existing files must have the expected core tables, keys and column layouts before upgrade. Newer versions and foreign identities are rejected. Keep version 1 stable when adding future migration steps.

A legacy upgrade first creates a standalone recovery copy in the configured library backup directory. It checks SQLite integrity, foreign key relationships and the hashes of all saves and pictures. The migration takes a write transaction, checks that no other connection committed a change since the backup started, then applies the schema and identity together. Interrupted transactions can be retried. The backup is retained. An ordinary launch of an already versioned library skips the backup and schema writes.

## Tests

[DesktopTests](../tests/RE4RSaveManager.Tests/DesktopTests.cs) launches one process per scenario because WPF allows one application instance per application domain. The test host uses the production window against generated files. The archive scenario includes the gallery, annotations, restoration, recycling, export, monitoring and corruption checks. Other scenarios cover startup metadata, tray interaction and shutdown during writes. Focused tests cover lineage, edit state and slot protection.

Use the [build commands](../README.md#build-and-test-on-windows). Game loading and Steam synchronization require separate integration checks.
