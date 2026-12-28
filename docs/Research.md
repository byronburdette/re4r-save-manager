# Evidence behind the implementation

These notes summarize the private experiments without including saves, account identifiers, extracted artwork or machine-specific paths.

## Native previews

The game chooses a UV pattern from chapter settings and story progress. An area name alone is insufficient. In a controlled test the preview and objective changed while the area remained stale until the save point context field LastSaveGimmickCotextID was included. Keep the original row and description together. The save counter is independent of this mapping. See [the integration](REFramework.md) and [the mapping](../src/RE4RSaveManager/Integration/REFramework/ThumbnailMap.cs).

## Restoration

A file swap loaded the intended inventory and chapter while the menu kept the previous chapter, counter and image. Reopening the menu after loading did not fix the stale row. Substituting by list position failed when the save screen and load screen used different list layouts. Match the actual slot and verify the timestamp and description. Keep the temporary row alive for the draw and restore the original reference afterward. Exercise both menus and verify the loaded state separately.

The [cross-slot experiment](../README.md#why-the-destination-is-fixed) also tested a renamed copy with its original removed. The game still identified the old slot. Preserve this restriction. A menu-only session can change the system file, so a global rollback would risk unrelated progress.

## Capture and portability

The early watcher missed intermediate versions in a tight burst of synthetic writes. The current design uses an independent worker, stable reads, file notifications and rescans. No watcher can reconstruct a version overwritten before it reads the bytes. Keep the archive and shutdown stress scenarios in the test suite.

A SQLite backup made while the source used WAL passed integrity and payload checks when reopened independently. This supports verified exports as the unit of transfer. It does not prove compatibility across accounts or game builds. Include all pictures and the annotations in compatibility tests. See [Steam Cloud verification](SteamCloud.md).

## Campaign identity

Separate fresh starts can have the same displayed playthrough count. A load followed by a save into a different slot retained the campaign association. Use the game identifier and validate clear history. Treat the completion self-reference separately. Preserve distinct origin and campaign names even when they currently refer to the same identifier.

## Reproducing the menu and thumbnail checks

Run both checks from the repository root. Neither requires game files, private saves or extracted artwork.

- Run `dotnet test -c Release` on Windows. The thumbnail test compares the resolver with the recorded chapter and progress pairs for all 16 chapters. It checks all 31 regular image IDs, the completion image and fallback behavior. Progress here is the game's story progress index. Saving repeatedly does not advance that index.
- Run `lua tests/ObserverLayouts.lua` with Lua 5.4. The harness runs the shipping observer against simulated menu objects for 2,750 draws. It covers five layouts, including reordered rows and different file and detail counts, plus six invalid input cases. It checks that the observer restores the original references after each draw.

These checks cover the recorded mappings and observer logic. After a game update, verify the actual save and load screens in game as well.

## Live menu check

On Steam build 22377325, the original test run showed stale global metadata when the game reported a restored file one second early. Observer 1.1.1 and the manager verified the same file through [startup recovery](REFramework.md#matching-and-recovery). Load Game showed the expected chapter, objective, location, counts and thumbnail. The loaded chapter matched. The typewriter showed the same entry, including after switching tabs and reopening the list.

The diagnostic Load Game trace recorded two swaps and two restores per corrected entry across two entries, zero errors and a reported reference count of one each. The five-minute diagnostic request expired before the typewriter check. The visual result there also confirms the correction works with tracing disabled.

One-second process samples during a roughly one-minute normal Load Game interval ranged from 12,209 to 12,251 MiB private and 3,415 to 3,438 MiB working set. At the typewriter, private memory varied from about 11.5 to 15.2 thousand MiB across gameplay and menu transitions. Scene changes and a short trace prevent attributing that variation to native references. Leave reference ownership unchanged. Repeat with diagnostics covering both menus and many equivalent open/close cycles before drawing conclusions about long-term retention.
