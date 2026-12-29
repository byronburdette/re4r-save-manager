# Production readiness checklist

Work in phase order. The numbers in parentheses refer to the original audit areas. Update this file with each step, including verification and any reason to defer or drop a recommendation. A checked item means the listed scope has been verified. A proposed refactor still needs evidence that it helps.

## Phase 1. Testing and reproducibility (6, 7, 9)

- [x] Give each test a disposable workspace under `.local`. Let the parent clean up after desktop child failure or timeout. Exercise exception cleanup and sibling isolation.
- [x] Remove the private fixture entry point and output logs. Keep synthetic desktop scenarios in isolated STA processes and include failing expressions and source lines in archive checks.
- [x] Add focused tests for content-only and timestamp-only changes during confirmation, delayed and ambiguous journal events, and cleanup on failure. Continue extracting focused cases as each feature is touched.
- [x] Select the .NET SDK in global.json. Lock application, test and single-file publish dependencies. Verify locked restore, Release build, tests and Windows x64 single-file publish.

Verification on Windows with SDK 11.0.101 included 16 passing .NET tests and a single executable from the local publish check. No installation or release. Lua checks are separate, see [Research](Research.md).

## Phase 2. Data integrity (2)

- [x] Test same-second menu collisions, late and reordered reports, rapid overwrites and conflicting evidence. Share matching rules, prefer verified identifiers and reject ambiguous assignments without delaying gameplay.
- [x] Centralize native timestamp conversion. Test both daylight saving transitions and different save and launch offsets in capture, startup recovery and restored menus.
- [x] Isolate malformed, missing and locked reports so other metadata sources and file capture continue independently.
- [x] Recognize existing libraries before writes. Reject unrelated or newer schemas. Consolidate schema definitions into transactional, versioned SQLite migrations using user_version. Verify recovery copies before consequential upgrades and test interruption, rollback and repeat startup.
- [x] Explicitly enforce foreign keys and verify them in exports alongside integrity and payload checks. Test migration and export against synthetic legacy libraries.

Verification included a locked restore, clean Release build, 39 passing .NET tests and 2,750 simulated Lua draws. Tests used synthetic libraries, including a legacy WAL database, failed migration transaction, conflicting journal events, same-second menu collisions, both seasonal clock transitions and blocked reports. Compared the legacy table definitions with a pre-upgrade backup read-only. No live migration, installed observer update or in-game verification. Check both menus during Phase 3.

## Phase 3. Game integration (2, 4)

- [x] Distinguish absent, installed, connected, outdated, modified and failed observers. Version the protocol and coordinate safe upgrades with the game closed. Preserve unknown scripts and pending corrections.
- [x] Move detailed hook traces, type discovery, layout inspection and substitution statistics behind a developer option. Preserve metadata capture, startup recovery, draw corrections and native thumbnail verification.
- [x] Retire prototype identifiers and the obsolete single-event reader. Use a single RE4R protocol for observer reports.
- [x] Measure native object retention and memory over prolonged save and load menu sessions. Verify both screens and actual loads separately. Require evidence before changing reference management.

- [x] 3B. Version the script and define a session health contract. The Lua harness checks both modes and token echo.

- [x] 3C. Verify upgrade ownership, pending game state, backup conflicts, rollback hold and replacement races using synthetic observers.

Phase 3A verification covered 2,750 draws in each mode, production row output and both diagnostic report gates. See [diagnostic mode](REFramework.md#diagnostic-mode-for-developers).

3D verification included a locked restore and Release build with 47 passing tests, including stale tokens, older and modified scripts, startup errors, incompatible replies, game restarts and upgrade conflicts. 3E reproduced a stale restored label, fixed the one-second mismatch and verified both menus and gameplay. Release tests passed (49 .NET tests and 5,500 simulated draws). See [live measurements](Research.md#live-menu-check). The [extended retention test](Research.md#extended-menu-retention-test) verified 6,626 balanced substitutions across both menus. Keep reference management unchanged. Obtain permission for further live testing. See the [live test checklist](REFramework.md#live-test-checklist).

## Phase 4. Responsibilities and UI (3, 9)

- [x] Separate database access, capture, settings, migration, observer installation and metadata interpretation where they change independently. Keep straightforward constructor injection.
- [x] Move editor, filter and settings state and commands into testable view models using CommunityToolkit.Mvvm. Preserve layout, keyboard navigation, drafts, focus and tray behavior. Keep visual behavior in WPF.
- [x] Clarify startup, single instance, storage changes, update restart and shutdown ownership. Remove redundant disposal. Verify worker drain and pending restore recovery.
- [x] Centralize repeated chapter definitions, typed metadata parsing and duplicated preferences. Review undocumented --init and other unused entry points.

Phase 4 verification used a locked restore, clean Release build and 55 passing tests. Five isolated WPF scenarios cover the gallery, load metadata, tray, hidden startup and restart. The restart test checks pending recovery, cancellation, failed storage changes, resumed capture, saved drafts and the deferred callback. The existing archive and tray scenarios exercise interrupted restores and shutdown during writes. No installation, registry changes or real update execution. See [desktop lifetime](Architecture.md#desktop-lifetime) and [browser state](Architecture.md#browser-state). Packaged relaunch remains in Phase 6.

## Phase 5. Performance (5)

- [x] Benchmark synthetic libraries of 100, 1,000, 5,000 and 10,000 saves. Record startup, refresh, filtering, scroll latency and memory. Evaluate incremental refresh, caching or SQL filtering only where measurements justify it.
- [x] Move long backups and exports off the dispatcher with safe connection ownership, progress and conflict protection. Test capture during export, errors and shutdown.
- [x] Measure game-closed and synthetic active monitoring. Evaluate adaptive polling while retaining notifications, rescans and rapid overwrite coverage.
- [x] Measure CPU and file activity during real gameplay. Sampled two launches independently using a verified library copy. Restored the installed manager, original observer and report state.

See [performance measurements](Performance.md). Locked restore and Release build succeeded with 57 tests passing including a sixth WPF scenario for concurrent capture, snapshot isolation, copy conflicts, failure recovery and deferred exit. The live check also exposed the difference between the raw final chapter description and the completed menu entry. Added a display and filter regression test for that distinction.

## Phase 6. Release quality and documentation (6–12)

- [x] Add bounded, rotating, privacy-conscious diagnostics for capture, restores, metadata, migrations, integration and updates. Review broad catches and silent failures.
- [x] Apply EditorConfig, .NET analyzers and formatting checks. Remove unused imports, clarify names, format SQL and remove machine-specific assumptions from generic comments.
- [x] Review runtime support, SQLite provider compatibility, dependencies and vulnerability reports. Add dependency update monitoring. Revisit central package management only if duplication grows.
- [x] Add Windows CI for locked restore, build, suitable tests, Lua checks, formatting and package verification. Keep publication manual.
- [x] Document repeatable releases, artifact retention, installer and observer upgrades, rollback and signing decisions. Validate disposable packages with pending updates, normal exit, relaunch and explicit restart.
- [x] Simplify README navigation and link detailed setup, development, troubleshooting and research notes.
- [x] Review Git allowlist, build outputs and temporary data. Keep private data outside Git. Confirm docs match behavior and record outstanding manual verification.

Local verification passed with 53 non-desktop tests, six desktop scenarios, 5,500 simulated draws, formatting checks, a warning-free build and verified packages. See [release rehearsal](Updates.md#disposable-rehearsal) and [diagnostics](Troubleshooting.md). Retained broad exception handling at application, UI and worker boundaries so failures can be reported without abandoning capture. Short-lived partial reads still retry.

- [x] Verified [push checks](https://github.com/byronburdette/re4r-save-manager/actions/runs/52218522945) and [manual desktop checks](https://github.com/byronburdette/re4r-save-manager/actions/runs/52218738031) on GitHub-hosted Windows.
- [x] Verified the [live GitHub update](Updates.md#live-update-verification) from 1.1.0 to 1.1.1. Startup discovery, background download and user-initiated restart succeeded. The installed executable matched the release and the library and settings were preserved.
- [x] Prepare the MIT license, third-party notices and public documentation with native thumbnails in sample-library views. Verified the local portable ZIP and update package include matching notices. The sample data is fictional. Keep the original private preview out of Git.
- [x] Published the owner-approved screenshots, description, eight topics and custom social preview. GitHub detected MIT and [Windows checks passed](https://github.com/byronburdette/re4r-save-manager/actions/runs/52337415549).
- [x] Migrated to xUnit v3 while preserving the [desktop scenario host](Architecture.md#test-execution). Local Release runs before and after the migration passed the same 61 named cases, including six desktop scenarios. The 100-save benchmark also ran through the existing command.

## 1.1.4 native save metadata

- [x] Resolve locations and objectives from RE4R's native IDs and labels. Validate save metadata without relying on English headings. Verify that a menu timestamp one second early can supply labels only when the other evidence agrees.
- [x] Verify the library upgrade and both restored menu entries. Checked 21 live Load Game entries and replayed the reports against the timestamp fix. All 36 ordinary versions had matching labels. The completed save retained its New Playthrough display.
- [x] Load an existing campaign and overwrite another campaign's slot four times in quick succession. The manager preserved the earlier save byte for byte and captured all four new versions with the source campaign, lineage, location, objective and thumbnail. The latest version matched the file on disk.

All 93 local .NET tests passed. After the live overwrite test, SQLite integrity, foreign keys and payload hashes passed for 41 saves and 32 thumbnails. There were no thumbnail conflicts. Live testing used English game text.

## Decisions to retain (7, 8, 11, 12)

Keep one WPF application and one xUnit project, WPF UI, CommunityToolkit.Mvvm, Microsoft.Data.Sqlite with Windows SQLite, Velopack, REFramework/Lua and PowerShell packaging. Keep the current repository layout, strict Git allowlist, standard bin/obj outputs and private dependency cache. Preserve original-slot restores, live-save protection, campaign lineage, independent capture and explicit update restart.

Avoid speculative layers, additional projects, generic repositories, ORM or DI frameworks, event buses, CQRS, microservices, containers, frontend rewrites and custom replacements for existing controls. Reconsider only for a concrete need. Retain the design rationale in the linked research and architecture notes.
