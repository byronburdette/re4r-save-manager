# Packages and updates

The release target is Windows x64 with the .NET 11 Desktop Runtime. The managed app and its resources are one executable. The portable Velopack directory also contains a launcher, update helper, version marker and package cache. Launch RE4RSaveManager.exe at the top of App. Keep data and backup directories outside App because the updater replaces application files.

## Building a release

Use the pinned vpk tool from dotnet-tools.json. Run tools/Package.ps1 with a new three-part version. It writes the app under artifacts/publish and the feed under artifacts/releases, each with a version subdirectory. Use an empty output directory. The script builds locally and never publishes.

To distribute an approved release, publish the portable ZIP, releases.win.json and corresponding full .nupkg together as assets of a stable GitHub release on byronburdette/re4r-save-manager. A commit or tag alone supplies no update. Keep package ID RE4RSaveManager and the win channel stable. Review release artifacts and signing before distribution. The current local build is unsigned. Do not embed GitHub tokens.

## Dependency changes

Use the SDK selected by global.json. Single-file publishing adds runtime and linker dependencies, so the app has a separate packages.publish.lock.json. For an intentional dependency or SDK change, refresh and review the lock files with these commands before running the locked build and tests.

~~~powershell
dotnet restore src/RE4RSaveManager -r win-x64 -p:PublishSingleFile=true -p:SelfContained=false --force-evaluate
dotnet restore RE4RSaveManager.slnx --force-evaluate
~~~

## Runtime

Program disables Velopack’s default automatic application on startup. The first instance starts capture and requests a stable release check. Existing downloaded updates take priority. Reopening from the tray only activates the window. Check for updates runs on demand, with no timer. An unavailable feed must leave capture working.

Only Restart to update requests application. Both entry points use the same handler. It requires the game to be closed, commits edits and checks for unfinished restore recovery. The shutdown path drains the watcher and disposes the store before handing off to Velopack. Test an upgrade using disposable packages against a local feed, including a normal exit and relaunch with a pending update. Verify the new version, settings and library afterward.

## Upgrading a legacy installation

1. Export the library and exit the old manager through the tray. Preserve the old installation and any pending restore state. Resolve pending restores before migration.
2. Extract the portable package into an empty App directory. Keep a verified copy of the exported database in Data as Library.sqlite. Leave the original intact. The old filename was Archive.sqlite.
3. Select the correct folders during setup. The legacy Paths.json, Browse.json and Desktop.json correspond to the storage, gallery and tray preferences in Settings.json. Recheck startup registration and shortcuts after moving.
4. With RE4R closed, ensure only one copy of the observer runs. Rename a verified matching ONArchive.lua to RE4RSaveManager.lua. Preserve unrelated or customized scripts. The ON-prefixed JSON messages and legacy single-instance names are retained for compatibility.
5. Check the library count and monitoring status before resuming play. If rolling back, exit the new process first and preserve any newly captured versions.
