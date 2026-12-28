# RE4R Save Manager

## Start here

This checkout is the development root. Open RE4RSaveManager.slnx. Read README.md and docs/Architecture.md, then the relevant notes in docs before changing capture, restores, deployment or the bridge. Keep these notes current. Check git status and respect existing edits. Commit completed changes locally. Push, create tags or publish a release only when the owner explicitly asks. A request to build is not a release request.

The owner's working installation lives outside this checkout. Work on D, including build caches, test fixtures, packages and staging. Never use OneDrive or create a repository in a chat's default working directory. On this machine the sibling App directory is managed by Velopack, Data holds Settings.json and the default Library.sqlite, and Backups holds game, library and historical recovery files. Resolve configured paths before assuming any location. Steam may store live saves on another drive. Access them only as required for authorized work.

Treat all database files, raw saves, Steam identifiers, machine paths, logs, extracted game artwork and research snapshots as private. Keep the Git allowlist restrictive. Inspect the staged file list and diff before committing. Never add a private fixture to make a test pass. The owner permits native thumbnails inside documentation screenshots of the actual UI using fictional data. Review visible details and filenames before staging. The owner also approved bundling the 32 indexed Main Story PNGs in Assets/Thumbnails. Keep other standalone game images private and obtain owner review before publishing new screenshots. Do not discard experimental results until the decision is documented and a verified private copy exists.

Track the audit in [docs/Roadmap.md](docs/Roadmap.md). Check the next open step before starting audit work and update its status and verification in the same commit.

## How to work

Explain consequential steps before acting. Answer questions as questions. If a decision is needed, reach a safe stopping point, ask once and wait for the answer. Avoid stacking prompts. Describe game-closed work literally. Use “offline” only for network connectivity. Correct obvious spelling mistakes in user-facing copy. Do not infer permission to publish, change Steam settings, load gameplay or replace live saves from earlier experiments.

Keep the reusable dependency cache in `.local/cache`. Put temporary test environments, verification copies, audit files and trial releases in separate task folders under `.local`. Before finishing each task, remove the temporary files you created and verify cleanup. Preserve unrelated work and the cache. If anything must remain, report its path and why.

## Repository and pull request maintenance

Keep the app reliable throughout a long reference playthrough and easy to use and obtain from GitHub. Preserve rigorous save verification, recovery, upgrade safety and regression tests. Keep routine maintenance low by batching nonurgent updates and avoiding infrastructure without a concrete benefit.

Codex handles repository maintenance and pull request review when the owner asks. This is an on-demand role. There is no unattended approval or merge service. Check open pull requests, Dependabot alerts and failing checks. Explain each proposal in plain language, what it changes, risks to saves or costs, and recommend merge, revision or closure.

Review the exact diff and head commit, including workflow, script and dependency changes, before running outside code. Keep approval required for all external fork contributors. Approving a workflow permits a test run only. Use isolated fixtures, preserve locked restores and verify relevant tests on the combined changes. For app package changes review all three lock files per docs/Updates.md. Never merge a failed proposal as-is.

Keep decisions with the owner. Only approve runs, post reviews, request changes, close or merge a pull request when authorized for that action or batch. Verify the resulting main branch checks and report outcomes. Merging does not authorize a release or local installation.

## Cost policy

Keep development, automation and distribution free of recurring fees and usage-based charges. Check current pricing before introducing a service or changing repository visibility, runners, storage or retention. Use standard GitHub-hosted runners only while the repository is public. Avoid paid runners, remote artifact uploads and billable caches. If a change could incur charges, stop and obtain explicit owner approval before enabling it.

## Design constraints

- This is a Windows WPF application for finding reference saves from a long playthrough. Use WPF UI controls and CommunityToolkit.Mvvm where appropriate. Keep the existing layout and familiar shortcuts. Avoid hand-building standard controls.
- The watcher must keep up without asking the player to wait. No in-game prompts. Keep UI and watcher connections separate. Close-to-tray continues capture. Actual exit drains pending writes. A forced kill risks losing changes.
- A version belongs to its original manual slot and SHA-256 hash. Preserve timestamps. Autosaves are capture only. Revalidate before writes, deduplicate, preserve the outgoing version, and verify restored bytes. Never replace global progress automatically. See docs/SaveRestoration.md and docs/SteamCloud.md.
- Protect any live version from recycling or deletion. Verify the matching file on disk. A gallery index or stale badge is insufficient.
- Use the game's slot identity in both menus. Draw-time substitutions must be temporary. Use exact native thumbnails from game data. No screenshots or guessed replacements. Story progress and times saved differ. Campaign IDs and ancestry identify runs. Playthrough counts repeat. Campaign and origin names are independent.
- Keep the Lua observer and C# report contract compatible. Match events to verified data. Missing evidence is preferable to incorrect metadata. Keep tests for rapid overwrites and stale events.
- Preserve settings and SQLite data during updates. Use SQLite backup plus integrity and payload verification for live copies. Do not copy an open database without its WAL. Never silently overwrite or adopt a different library.
- Check stable releases once per process startup and on manual request only. Download in the background. Never apply a staged update without Restart to update. Never interrupt gameplay for an update. Preserve single-instance, tray and clean shutdown behavior.
- Use short internal names. Use RE4RSaveManager for the executable, installed observer and files exported into other applications' folders. Retain compatibility identifiers where changing them would break prior installs.

For observer troubleshooting, follow the time-limited diagnostic procedure and compatibility inventory in docs/REFramework.md. Keep diagnostics off during ordinary gameplay.

## Verification

Use the .NET 11 Windows Desktop SDK. Set TEMP, TMP, DOTNET_CLI_HOME, NUGET_PACKAGES and NUGET_HTTP_CACHE_PATH under the ignored .local directory. Run dotnet restore --locked-mode, dotnet build -c Release --no-restore and dotnet test -c Release --no-build on Windows with the game closed. Keep synthetic files separate from live directories. Test packaged upgrades with disposable releases, never by publishing a test release. Report which tests ran, what remains unverified, and whether the installed app or only source was updated.
