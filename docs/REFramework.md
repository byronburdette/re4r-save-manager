# REFramework integration

[Observer.lua](../src/RE4RSaveManager/Integration/REFramework/Observer.lua) is embedded in the executable. The manager installs it as RE4RSaveManager.lua under REFramework’s autorun folder. See [setup and limitations](../README.md#connect-the-game).

- The watcher can archive files independently. The observer supplies game metadata, campaign identity and restored menu corrections.
- MetadataService correlates the journal, menu reports and loaded-save events. MenuFields validates native fields. StartupRecovery processes missing metadata for current slots using session and request identifiers.
- ThumbnailMap uses chapter and story progression. The times-saved counter does not select artwork. ThumbnailService decodes native images from SQLite.
- Campaign IDs distinguish independent runs. Playthrough numbers can repeat. CampaignService checks ancestry and removes a completed campaign’s own trailing ID from its ancestor list when the game includes it.

Use the game’s slot identity to match menu data. Keep the schema and observer at their expected output names when changing the build.

## Matching and recovery

A menu timestamp has only second-level precision. The manager compares the save-time and report-time UTC offsets and skips a row when another archived version of the same slot can explain that timestamp. The one-second early menu allowance still requires corroboration. The journal uses its finer-grained event timing. Load and recovery responses also require matching slot and content identifiers.

Restore plans retain the original local timestamp and include a second value calculated with the offset at restore time. The updated observer accepts either exact second only with matching native slot and description. An older observer only understands the original timestamp. If the offset changes between restore and launch, a new correction may be needed. The manager never accepts an arbitrary one-hour difference.

A malformed or locked report can leave individual fields pending. Other report sources continue processing independently. Avoid overwriting a customized observer when upgrading.
