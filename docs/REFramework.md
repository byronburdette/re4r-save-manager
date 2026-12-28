# REFramework integration

[Observer.lua](../src/RE4RSaveManager/Integration/REFramework/Observer.lua) is embedded in the executable. The manager installs it as RE4RSaveManager.lua under REFramework’s autorun folder. See [setup and limitations](../README.md#connect-the-game).

- The watcher can archive files independently. The observer supplies game metadata, campaign identity and restored menu corrections.
- MetadataService correlates the journal, menu reports and loaded-save events. MenuFields validates native fields. StartupRecovery processes missing metadata for current slots using session and request identifiers.
- ThumbnailMap uses chapter and story progression. The times-saved counter does not select artwork. ThumbnailService decodes native images from SQLite.
- Campaign IDs distinguish independent runs. Playthrough numbers can repeat. CampaignService checks ancestry and removes a completed campaign’s own trailing ID from its ancestor list when the game includes it.

Use the game’s slot identity to match menu data. Keep the schema and observer at their expected output names when changing the build.
