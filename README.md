# RE4R Save Manager

[![Latest release](https://img.shields.io/github/v/release/byronburdette/re4r-save-manager?label=release)](https://github.com/byronburdette/re4r-save-manager/releases/latest)
[![MIT license](https://img.shields.io/badge/license-MIT-397c66)](LICENSE)

Return to an earlier fight, puzzle or cutscene in **Resident Evil 4 Remake**. Save as usual at the typewriter. While the manager runs, it keeps a history of each slot on your PC so you can reuse slots without adding entries to the in-game menu.

**[Download for Windows x64 · Portable ZIP](https://github.com/byronburdette/re4r-save-manager/releases/latest/download/RE4RSaveManager-win-Portable.zip)** · [Setup](#installation-and-storage) · [User guide](docs/Guide.md) · [Troubleshooting](docs/Troubleshooting.md)

Steam Main Story · Requires the .NET 11 Desktop Runtime · REFramework installed separately

![Grid of six Main Story saves with native thumbnails and the selected Gorge save’s notes](docs/images/gallery.png)

*The screenshots show fictional saves with the game's native menu thumbnails.*

## What you can do

- **Keep playing.** Close the window to the system tray and capture continues. Each distinct version of a slot is stored once.
- **Find a scene.** Search by objective, location, label, tag or note. Star favorite saves or switch to a compact timeline.
- **Follow a run.** Name a campaign or group related New Game Plus runs by their common origin.
- **Go back.** Restore an earlier version to its original manual slot. The manager verifies the outgoing save before replacing it.
- **RE4R Backups** creates and restores complete copies of game saves and global progress. Each restore first backs up your current game files. **Export Database** creates a portable copy of your archived saves, thumbnails, campaigns and notes. [Open an export on another computer](docs/Guide.md#portable-library).

## Installation and storage

1. Install the Windows x64 **Desktop Runtime** from [Microsoft’s .NET 11 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/11.0).
2. Extract the portable ZIP into a writable `App` folder inside a dedicated directory of your choice. Keep its contents together. The current Windows build is unsigned.
3. Run the top-level `RE4RSaveManager.exe`. Check the folders detected from Steam. If RE4R is missing, right-click the game in Steam → **Manage → Browse local files** and select that folder in setup. The manager links to [REFramework on Nexus Mods](https://www.nexusmods.com/residentevil42023/mods/12) and walks you through installing it separately. [Storage and migration details](docs/Guide.md#installation-and-storage)
4. [Connect the game](#connect-the-game), then leave the manager running while you play. Look for **Watching saves**.

## Connect the game

With RE4R closed, select **Enable integration** during setup or in Settings. The manager installs its Lua observer in REFramework’s autorun folder. Start the game and open **Main Story → Load Game**. Settings should change from **Integration installed** to **Connected** within 90 seconds. The manager requests English location and objective names from the game. File checks support the verified save-description layouts. Other languages may leave some metadata incomplete.

[View Settings](docs/images/settings.png) · [How the observer works](docs/Guide.md#connect-the-game) · [Troubleshoot a connection](docs/Troubleshooting.md)

## Find a save

Choose a **Campaign** to see one run. Open **Filters** to narrow the results further. Here the `lighting` tag picks out six scenes from the *Village study* campaign.

![Campaign and lighting tag filters applied to the Village study run](docs/images/campaign.png)

| View | When to use it |
| --- | --- |
| [List view](docs/images/list.png) | Compare timestamps and save counts across versions of a slot. |
| [Save details](docs/images/details.png) | Name the selected version, add tags and record what to revisit. |
| [Campaigns and origins](docs/Guide.md#campaigns-and-lineage) | Separate unrelated runs that share a playthrough number. |

## Restore

1. Close RE4R and wait for Steam to finish syncing.
2. Select an older manual save and click **Restore to Slot**. Review the slot number and the status of the outgoing version.
3. Confirm, wait for verification, then launch through Steam and choose **Load Game**. Check the location before saving again.

![Restore confirmation for an earlier version when the outgoing save is already archived](docs/images/restore.png)

Only the selected slot is replaced. The original slot must exist. **Autosaves are archive only.** If the game shows the wrong details, close it without saving and see [restore troubleshooting](docs/Troubleshooting.md).

## FAQ

**Does this increase the number of slots in the game?**

The in-game list stays the same size. Your history lives in a separate local library. In testing, moving a save to another slot by renaming it left the destination empty. [Why the original slot matters](docs/Guide.md#why-the-destination-is-fixed)

**Can I leave Steam Cloud enabled?**

Yes, in the [tested single-PC workflow](docs/SteamCloud.md). Let Steam finish syncing before restoring and after exiting the game. Export the manager library separately.

**Do I need REFramework?**

Setup requires a `reframework` folder containing `autorun` and `data`. After setup, file capture works even when the Lua observer is disabled. The observer supplies menu details, campaign identity and matching corrections for restored saves. It identifies thumbnail indices. The manager includes all 32 native Main Story thumbnails and automatically fills missing pictures in older libraries.

**Can I recover a save I already overwrote?**

Only if a copy exists. Keep the manager running during play. It cannot reconstruct a version overwritten before capture. [Recovery and backups](docs/Guide.md#re4r-backups)

**What happens if I delete a version?**

Older versions move to the [Recycle Bin](docs/Guide.md#recycle-bin). Current saves are protected. Recover returns a version to the library without changing your game.

## Documentation

[User guide](docs/Guide.md) · [Steam Cloud](docs/SteamCloud.md) · [Save restoration](docs/SaveRestoration.md) · [REFramework](docs/REFramework.md) · [Updates](docs/Updates.md) · [Troubleshooting](docs/Troubleshooting.md)

## Build and test on Windows

Use the .NET 11 SDK with Windows Desktop support. Run these commands from the repository root on an interactive Windows desktop with RE4R closed.

~~~powershell
dotnet restore RE4RSaveManager.slnx --locked-mode
dotnet build RE4RSaveManager.slnx -c Release --no-restore
dotnet test RE4RSaveManager.slnx -c Release --no-build
.\tools\Package.ps1 -Version 1.0.0
~~~

See [architecture](docs/Architecture.md), the [audit roadmap](docs/Roadmap.md) and [Lua checks](docs/Research.md#reproducing-the-menu-and-thumbnail-checks). The tests use isolated synthetic files under `.local` and remove their workspaces on exit. WPF scenarios may briefly show a window or tray icon. The packaging script creates local artifacts only. See [packaging and updates](docs/Updates.md).

Run tools/Test-Lua.ps1 with PowerShell 7 and the Visual C++ x64 build tools. It builds a cached interpreter from the [official Lua archive](https://www.lua.org/ftp/) after checking the SHA-256 digest. See [performance checks](docs/Performance.md) and [release verification](docs/Updates.md#release-checklist).

## License and acknowledgments

Original code and documentation are available under the [MIT License](LICENSE). See [third-party notices](THIRD-PARTY-NOTICES.txt) for dependencies and their terms.

This unofficial utility is independent of Capcom. Resident Evil and its artwork belong to their respective rights holders. The MIT license does not cover the character artwork in the icons or the game thumbnails bundled with the app and shown in the screenshots.

Thanks to the [REFramework](https://github.com/praydog/REFramework) project for the Lua integration, [WPF UI](https://github.com/lepoco/wpfui) for the desktop controls and [Velopack](https://github.com/velopack/velopack) for portable updates.
