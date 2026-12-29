# Packages and updates

The release target is Windows x64 with the .NET 11 Desktop Runtime. The managed app and its resources are one executable. The portable Velopack directory also contains a launcher, update helper, version marker and package cache. Launch RE4RSaveManager.exe at the top of App. Keep data and backup directories outside App because the updater replaces application files.

## Building a release

Use the pinned vpk tool from dotnet-tools.json. Run tools/Package.ps1 with a new three-part version. It writes the app under artifacts/publish and the feed under artifacts/releases, each with a version subdirectory. Use an empty output directory. The script builds locally and never publishes.

To distribute an approved release, publish the portable ZIP, releases.win.json and corresponding full .nupkg together as assets of a stable GitHub release on byronburdette/re4r-save-manager. A commit or tag alone supplies no update. Keep package ID RE4RSaveManager and the win channel stable. Review release artifacts and signing before distribution. The current local build is unsigned. Do not embed GitHub tokens.

### Release notes

Lead with changes players will notice and any migration or backup steps. Link the [portable Windows ZIP](https://github.com/byronburdette/re4r-save-manager/releases/latest/download/RE4RSaveManager-win-Portable.zip) for the latest release. Use a tag-specific download link in historical notes. Include its SHA-256 hash, the signing status, the runtime requirement and a link to setup for that version. Identify the full package and JSON index as updater files. The executable includes the 32 Main Story thumbnails. Keep private saves, source atlases and development fixtures out of releases.

## Dependency changes

Use the SDK selected by global.json. Single-file publishing adds runtime and linker dependencies, so the app has a separate packages.publish.lock.json. For an intentional dependency or SDK change, refresh and review the lock files with these commands before running the locked build and tests.

~~~powershell
dotnet restore src/RE4RSaveManager -r win-x64 -p:PublishSingleFile=true -p:SelfContained=false --force-evaluate
dotnet restore RE4RSaveManager.slnx --force-evaluate
~~~

Dependabot groups available SQLite library and provider version updates for review. A proposal can still omit the test or single-file publish lock. If locked restore reports NU1004, inspect the dependency changes, refresh the locks above in an isolated branch and rerun locked restore, the full test suite and package verification. Keep strict checking enabled.

## Runtime

Program disables Velopack’s default automatic application on startup. The first instance starts capture and requests a stable release check. Existing downloaded updates take priority. Reopening from the tray only activates the window. Check for updates runs on demand, with no timer. An unavailable feed must leave capture working.

Only Restart to update requests application. Both entry points use the same handler. It requires the game to be closed, commits edits and checks for unfinished restore recovery. The shutdown path drains the watcher and disposes the store before handing off to Velopack. Test an upgrade using disposable packages against a local feed, including a normal exit and relaunch with a pending update. Verify the new version, settings and library afterward.

## Upgrading a legacy installation

1. Export the library and exit the old manager through the tray. Preserve the old installation and any pending restore state. Resolve pending restores before migration.
2. Extract the portable package into an empty App directory. Keep a verified local copy of the database and select **Open existing database** during setup. Leave the original intact. The old filename was Archive.sqlite.
3. Select the correct folders during setup. The legacy Paths.json, Browse.json and Desktop.json correspond to the storage, gallery and tray preferences in Settings.json. Recheck startup registration and shortcuts after moving.
4. Exit every running manager and close RE4R before changing versions. Protocol 2 uses new report names and a new single-instance identifier. Older menu correction plans are ignored. Confirm only RE4RSaveManager.lua runs as the manager observer. Check any restored slot before playing.
5. Check the library count and monitoring status before resuming play. If rolling back, exit the new process first and preserve any newly captured versions.

## Release checklist

1. Use a clean checkout. Confirm the commit, version, runtime, observer revision and upgrade notes. Run the [locked build and tests](../README.md#build-and-test-on-windows) and review dependencies with `dotnet package list --vulnerable --include-transitive`, then inspect `--deprecated` and `--outdated` separately.
2. Run Windows checks. The default job separates non-desktop tests from the manual WPF job. Verify tray and activation on an interactive desktop. The workflow has read-only repository access and no publication step.
3. Supply a fresh three-part version to tools/Package.ps1. It checks feed identity, filename, size and SHA-256, exact ZIP and package entries and both embedded application hashes. It also verifies LICENSE and THIRD-PARTY-NOTICES.txt against the repository in both distributions. Review notices when dependencies change. Review changes before expanding allowlists.
4. Rehearse an upgrade as below. Verify the [observer upgrade and rollback](REFramework.md#script-upgrades-and-rollback) separately.
5. Retain the approved portable ZIP, full package and index with checksums, version, commit and test results. Keep the previous working release for rollback. Discard test packages. Exclude private files and logs.
6. Current builds are unsigned. Hash checks detect mismatches but do not establish publisher identity. Decide on signing and timestamping before distribution. Sign before final verification and packaging. Keep signing material outside Git. Publication and tags require separate owner approval.

### Disposable rehearsal

In a temporary source copy give the mutex and activation event a unique prefix. Replace GithubSource with SimpleFileSource pointing at the newer release directory. Use synthetic game and framework paths and an isolated Data folder beside the extracted App folder. Never distribute these builds.

Build two versions and extract the lower portable ZIP. Start with a synthetic completed save and a nondefault gallery size. Wait for the update, exit normally and record the closed database hash. Relaunch through the portable launcher. Check that the lower version still offers the pending update. Invoke Restart to update. Verify the new version, pending state, settings, gallery and closed database hash.

Phase 6 tested versions 0.1.0 and 0.2.0 with a disposable dispatcher probe invoking the real button handler. Both old launches retained the pending update. Only explicit restart applied it. All launches displayed Completed and New Playthrough with the same gallery size. The hash matched.

### Live update verification

Version 1.1.0 automatically discovered and downloaded [release 1.1.1](https://github.com/byronburdette/re4r-save-manager/releases/tag/v1.1.1) at startup. No manual check was needed. Selecting **Restart to update** relaunched the manager on 1.1.1. The running version identified commit `3a1f9cf`, and the installed executable matched the published package byte for byte.

SQLite integrity, foreign key and payload checksum checks passed. All database tables matched the pre-update backup, including saves, thumbnails, annotations, campaign data and recycled entries. Settings and the REFramework observer were unchanged. See the [roadmap](Roadmap.md) for GitHub-hosted test results.

### Rollback

Exit through the tray, close the game and preserve a verified export and any recovery records. Keep the current installation intact. Extract the previous portable ZIP to a separate App folder with its own Data folder. Restore a compatible pre-upgrade export there and check storage paths. Keep new saves and edits separately until reconciled. Follow the observer rollback procedure and confirm only one script runs.

## Runtime and dependencies

The pinned .NET 11 SDK and Windows Desktop runtime passed local checks. Microsoft lists .NET 11 support through November 14, 2028. Review the [support table](https://dotnet.microsoft.com/en-us/download/dotnet) and current patches before shipping. The app uses [Microsoft.Data.Sqlite.Core with an explicit provider](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/custom-versions) and [Windows SQLite](https://learn.microsoft.com/en-us/windows/apps/develop/data-access/sqlite-data-access). Keep Windows patched and check migration, WAL backup and integrity on supported systems.

Dependabot checks NuGet and GitHub Actions monthly. Routine minor and patch updates for NuGet are grouped. Major changes outside the SQLite group stay separate. Repository security alerts are enabled separately. Review the SDK and vpk tool manually. Keep project references while duplication is minimal. The Phase 6 scan reported no known vulnerable direct or transitive packages. Keep the xUnit v3 framework and Visual Studio adapter compatible. After test runner updates compare the discovered test names and run the desktop scenarios as well as the default checks. Evaluate SQLite, test SDK and runner major upgrades independently. Align Velopack tool and library versions.

## Automation costs

Windows checks skip pushes to `main` and pull requests when every changed file is `README.md`, `AGENTS.md` or under `docs/`. Any other changed path triggers the usual checks. Manual runs remain available from the Actions tab.

Keep this project free of subscriptions and metered charges. Windows checks run on a standard GitHub-hosted runner only for a public repository. The job skips private repositories. Build products remain on the temporary runner. The workflow uploads no artifacts and requests no shared dependency cache. Review [Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions) before changing visibility, runners, storage or services. Obtain the owner's explicit approval before introducing any potential recurring or usage-based cost.
