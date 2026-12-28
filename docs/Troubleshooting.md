# Troubleshooting

| Symptom | First check |
| --- | --- |
| Saves stopped appearing | Confirm the tray process is running and read the status line. Check free space and the configured save directory. Locked or incomplete files are retried. |
| Correct save loads but the game shows old details | Check the [restore rules](SaveRestoration.md), observer status and [Steam Cloud sync](SteamCloud.md). Preserve both versions. |
| Completed appears instead of Chapter 16 | The game marks this version for a new playthrough. The village thumbnail belongs to the completed entry. |
| Missing campaign or menu information | Check [observer health](REFramework.md). Allow time at the title screen for recovery. Older archived files may lack matching evidence. |
| Backup or update failed | Check space and permissions, choose a fresh copy destination and review the [upgrade notes](Updates.md). |
| Interrupted restore | Keep RE4R closed and reopen the manager. Follow [recovery instructions](../README.md#interrupted-restore). |

## Local diagnostics

Look in Logs beside Settings.json. Manager.log and numbered successors rotate at approximately 256 KiB each, retaining three files. Each failure records local time with UTC offset, operation, exception type and numeric HRESULT. Repeated failures are limited to one per operation per 30 seconds. Observer warnings record state transitions. If logging is unavailable, check the status line and error dialogs.

The diagnostic writer excludes messages, stack traces, paths, save contents, notes and account IDs. Logs stay local and outside SQLite exports. Review excerpts before sharing. REFramework tracing has a separate [time-limited procedure](REFramework.md#diagnostic-mode-for-developers).
