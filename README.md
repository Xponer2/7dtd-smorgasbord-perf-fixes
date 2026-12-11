# Smorgasbord Perf Fixes (7 Days to Die V3.4)

Unofficial performance fixes for the **Smörgåsbord** modlist, found by reading real game logs of a 3-player group
(host + 2 clients). Not affiliated with the modlist's author or the authors of the mods it patches.

- **Client side only.** No XML, no items, no network packages, nothing in the world or saves changes.
  It can be on some PCs and not on others; players with and without it play together.
- **Every fix looks its target mod up by name** and stays off (one log line) if that mod is missing or has changed.
- **Open source, reproducible build.** The release DLL is built from `src/PerfFixes.cs` exactly as it is here
  (see *Build* below to check the hash yourself).

Русское описание: [README_RU.md](README_RU.md)

## What it fixes

| Fix | Measured in our logs |
|---|---|
| **Removed zombies left in memory** (mostly not held: they wait for the collector's full pass). 1.4.7 blamed mods' `ConditionalWeakTable`s (Singularity and others), taking the old Mono/Boehm issue where such a table never lets go. **That was wrong:** Unity's Mono fixed it in 2021, and a test by Singularity's author (200 keys, none left after a full GC) shows the tables let go, so Singularity does not leak. The table cleanup stays (every 30 s entries of objects gone from the game are removed): harmless, it only drops their values earlier. Two real holders are fixed in 1.5.3: the game's pool of removed map / compass markers kept each marker's last entity until reuse, and the timid animals' run-away list (next row). To find the rest, every 5 minutes a census follows the static fields of the game and mods (at most ~1 ms a frame, read only) and names in the log what leads to removed entities (`perffix deadrefs` in the console runs it at once). 1.5.4 tells holding from waiting. The game's collector is generational: a zombie that lived through one pass is freed only by the next full pass (about every 20th, up to a quarter of an hour), so most of the count only waits. A removed entity still there after a full pass is really held; the census looks for exactly those, mods' fields first, and the weak table cleanup no longer stops after its first removal (it read Mono's internal key list, which breaks then). A walk of the game's own Mono (`perffix deadrefs native`, a developer tool) found three real paths, all let go now: the game's effect actions and requirements (shared per entity class, item, buff and perk, each kept the last entities it acted on or checked until it was used again), the player's revenge target (the last zombie that hit them, kept after it was removed), and Dismember Randomizer's corpse rage search list. | 611 entity objects in memory with 9 alive, heap 3.2 → 5.1 GB in a 4-hour session, the 20-minute asset cleanup 1.5 → 2.2 s. In 1.4.9 the count still grew 10 → 562 with ~9 alive while the table cleanup let go of 2 entries in the whole game. In a 1.5.4 test 17 of 27 removed zombies were held through the effect actions. The "held after two collections" count of 24 – 69 fell to 1 – 4 after two forced full collections, and to none in the last test. |
| **The game's own transform check** (1.5.4): a developer tool (`TransformDebug`, console `tdbg`) that is on in every game. It walks every object of the scene, 256 a frame, all game long, keeps a weak table entry for each (the collector looks through the whole table on every pass) and puts back positions that turn NaN, which never happened in our logs. Taken out as the console makes it (main menu); `game_transform_check = on` in `settings.ini` keeps it. | 20 minutes in: 179 991 table entries, 0.26 ms a frame; a full garbage collection 870 ms with it, 743 ms without. 560 689 table slots after 30 minutes. |
| **Map / compass markers** (1.5.4): every frame the game asked every marker which icon applies (tracking perk, treasure radius, cvars, party, quests, through `EffectManager.GetValue` and the mods patched into it). Each marker is asked every 6th frame now; new markers at once. | That step made 24 – 43 MB of garbage a minute in a single-player test (more than all entity updates), 8.8 – 13 MB after. |
| **Timid animals** (stags, rabbits, chickens, pigs; host and single player, where the AI runs): the game's own run-away check added every player, zombie and animal within ~30 m to one shared list and never emptied it, so the list grew all game, every check walked all of it, and it kept everyone who was ever near such an animal in memory. It is emptied before and after each check. | (bug fix in the game's code) |
| **FNS Bait Bags and Baited Mines** (host): every zombie read ~14 000 blocks around it several times a second looking for bait. A zombie that found nothing is not asked again for 4 s unless it moved 4 m; placed bait still works at once. | 2 – 7.6 ms of every frame on the host in a town; 11.2 ms of every frame with 88 zombies around in single player (1.5.6 test without the fixes). |
| **20-minute asset cleanup** ("Unloading N unused Assets", a 1 – 2 s freeze that fires when you open a window). Held until the ESC menu or the map is open or the game window is in the background (alt-tab), or after 10 minutes a calm moment (still for 3 s, nothing hostile within 30 m, no blood moon, a tooltip first). | 1 – 2.2 s freeze moved out of fights and box opening; 1.5.5: in the log of 09.12 the calm moment still froze the player twice in the world, so it waits 10 minutes now and alt-tab counts. |
| **SCore craft from nearby containers** searched all containers again for every single item count. The container list is reused for 0.5 s (contents are still read live). | 782 of 825 container searches reused in one minute of crafting. |
| **Dismember Randomizer bestiary** rewrote the whole kill journal on the main thread every 2 s; under MO2's virtual folder the file swap always failed, so it never saved and retried all game. Falls back to copying, saves at most every 30 s and on leaving; its `drbestiaryreceive` console lines are no longer printed. | 6 – 25 ms every 2 s; 700 console lines in 4 hours → 0. |
| **Close Quarters** (melee): after a teleport or a player model change it threw an error every frame. Caught, arms bound anew. | Thousands of console lines. |
| **CATUI** checked on every one of ~14 000 UI elements per frame whether it was the compass. The check now runs on the compass only. | ~0.3 ms/frame → CATUI as a whole 0.08 ms/frame. |
| **Packwisely** looked up and recounted its "scrap marked" button every frame. 4×/s with no window open, 10×/s with one. Its copy of all settings to the Gears menu (every 2 s, by reflection) runs every 30 s while the ESC menu is closed (1.5.5). | 0.5 ms/frame → Packwisely as a whole 0.2 ms/frame; the settings copy took up to 13 ms. |
| **Torch** (lights) made new light and shadow lists for its compute shader every frame. The same lists are filled and sent every frame now. | 29 KB of garbage every frame, 57 – 69 MB a minute: the largest single source of the garbage behind the 110 – 230 ms GC pause about once a minute. |
| **Crafting with the crafting window open**: every crafted item changed the backpack, the backpack set all its slots again and every slot was redrawn in full; the item info window and the crafting output grid were looked up by walking the whole UI on each change. Only slots whose item changed are redrawn now, and the two windows are remembered. | 78 frames of ~50 ms in a minute (up to 217 ms) while crafting; it stopped when the window was closed. |
| **Recipe list** (1.5.5; crafting window, workbench, Deconstructor and other workstations): on every change of the items the game checked every recipe at once (unlocked? craftable at any tier, with perks, books, pouches, fluids, nearby containers?). When only the items changed, the check now runs over several frames, 3 ms each, through the game's own method (other mods' patches still apply), and the list is shown sorted when done, a few tenths of a second later. Since 1.5.6 opening the window again, a category, the search or a quest put the list on screen at once from each recipe's last check and then check it in slices too; only the first opening in a game, and a search that finds other workstations' recipes, still build it at once. | 115 – 145 ms freezes, 3 – 4 a minute while moving items in the workbench and the Deconstructor; 131 – 390 ms on opening the workbench, a category or the search (log of 11.12). |
| **Town shadows** (1.5.6, `town_shadows`): in a town the frame waits on the draw calls, and most of them are shadows; at the shadow distance Medium every house within 80 m is drawn once more into the sun's shadow map. In a town (5 or more buildings within 70 m) while under 50 FPS, the sun's shadows end at 45 m; the near ones keep their size, so the shadows around the player look the same. Back on leaving the town, or after 30 s at 58+ FPS there. Only for the shadow distance Medium and higher. | At the trader in the log of 11.12: 4341 draw calls a frame, 2891 of them shadows, 25 FPS. Test, Gravestowne at noon: 50 FPS (1 % low 35 – 36) with it, 47 – 48 (34 – 36) without; draw calls 1262 – 1285 against 1394 – 1404. |
| **MapPlus** noted the POI the player stands in on every frame (a string key and a lookup); the same POI is noted again after 5 s (1.5.5). | Every frame → every 5 s. |
| **Dismember Randomizer's hazmat tank** (1.5.5, client in multiplayer): for every particle effect from the server its patch looked up the zombie that caused it, and a zombie still loading in was then loaded on the spot, all at once. Such a package now waits until that zombie has loaded, like the game's own packages for a loading zombie (1.5.3). | 36 loads of ~100 ms each in the log of one evening (09.12). The log at start names it, and Dismember's `NetPackageDamageEntity` patch too; the wait itself needs a server and was not seen yet. |
| **CATUI compass and HUD bars** worked out every one of their values (weather, storm, blood moon, stages, kills, ping, armor, speed) on every redraw. Kept for 0.25 s now; enemy alert, vehicle values, ammo, held item and health are still live. Until 1.5.5 a kept value was not worked out again while on screen (fixed). | 13 – 19 MB (compass) and 20 MB (HUD bars, 86 calls a frame) of garbage a minute. |
| **Compass time** (1.5.5): whether to show the day and time was asked of the player's effects (all buffs, items, perks) 3 times a frame. Kept for 0.25 s now. | 14 – 23 MB of garbage a minute, most of the compass's. |
| **DotCrosshair** made new objects every frame to check the weapon in hand. | ~6 KB of garbage a frame. |
| **SCore craft from containers in a shared base**: with "land claim containers only" only the player's own claim counted. Allies' claims count too. | (bug fix) |

## With and without the fixes

Measured on the 1.5.5 build with `fixes = off` / `on` (single player, the same spot at noon, V-sync at 60 FPS). Five
minutes standing: 1 % low 40 → 59 FPS, frame time p99 25.1 → 16.8 ms, garbage 339 → 160 MB a minute (half as many
garbage collections, each a frame of ~80 ms). A minute of moving items in the backpack: 1 % low 32 → 51 FPS, p99 31.1 →
19.5 ms. Details and caveats in CHANGELOG.md, 1.5.5. Multiplayer, zombie crowds and the blood moon are not in this test.

On the 1.5.6 build, in a town (single player, so the zombies' AI runs here as on a host; Gravestowne, the same spot):

| | without | with |
|---|---|---|
| Noon, 38 – 40 zombies: FPS / 1 % low | 36 / 20 – 21 | 47 – 48 / 34 – 36; 50 / 35 – 36 with the town shadows |
| Noon: frame time p50 / p99 | 26.1 / 46.9 – 50.4 ms | 19.5 – 20.7 / 27.8 – 29.2 ms |
| Night, 88 zombies around: FPS / 1 % low | 21 / 14 – 15 | 35 – 36 / 22 – 23 |
| Night: frame time p50 / p99 | 47.2 – 48.7 / 66.7 – 79.0 ms | 27.0 – 27.9 / 42.9 – 46.4 ms |
| Night: the zombies' update | 18 – 19 ms a game tick | 9.7 – 10 ms a game tick |
| Garbage | 363 – 451 MB a minute | 186 – 259 MB a minute |

Details in CHANGELOG.md, 1.5.6. Multiplayer and the blood moon are not in this test.

## Measuring tools

- One `[PerfFixes]` line a minute in the game log: FPS, 1 % low, frame times, every freeze over 150 ms with its cause
  (GC, asset cleanup, window opened, game logic / UI / rendering, the game step that took the time), memory, entities.
- `Ctrl+Shift+P` (or console `perffix prof`): what each mod's code costs per frame and how much memory it allocates, and
  its slowest single calls. A second run in the same game starts with the methods the first one did not reach. Since
  1.5.6 it also times the game's own scripts in the scene and the `OnOpen` of every kind of window part, so the time
  that is not the mods' gets a name too.
- Slow calls: a minute into the world, the mods' per-frame scripts and the game's LateUpdate / FixedUpdate scripts are
  timed; a call of 20 ms or more is named in the freeze line.
- **Settings in the game's Mods menu** (1.5.5, needs Gears): every setting below can be switched on the Perf Fixes page,
  in English and Russian. The values stay in `settings.ini`: a change on the page is written into the file, and a change
  of the file shows on the page. The page is a second, small DLL (`SmorgasbordPerfFixes.Gears.dll`); without Gears it is
  not loaded and `settings.ini` works as before. Also in the file / on the page: `hotkeys` (Ctrl+Shift+O / P), `cleanup_calm`,
  `recipe_slices`, `town_shadows` (1.5.6).
- All of this measuring can be turned off, to see whether it costs frame time: `Ctrl+Shift+O` in game, console
  `perffix measure on|off`, or `settings.ini` next to the DLL (read at start and again whenever it is saved; parts can
  be turned off one by one). Turned off, the timing patches are taken out of the game, not just silenced. The FPS line
  once a minute stays and says when measuring was off. `torch_fix = off` in the same file turns the Torch fix off, to
  compare; `game_transform_check = on` keeps the game's own transform check (console `perffix tdbg` measures it).
  `fixes = off` (1.5.5, read at start) puts in no fix at all, only the measuring: the game with and without the fixes, on
  the same build. The minute line then begins `min (NO FIXES):`.
- The compass's garbage, once a minute (1.5.5): its markers, map objects, values and parts, and the values making most of
  it. Console `perffix waits`: which network packages wait for an entity that is still loading, also through mods' patches.
- Removed zombies still in memory: once a minute the log says how many are really held (still there after a full
  garbage collection) and how many only wait for the collector's next full pass; console `perffix deadrefs` names the
  static fields that lead to the held ones. `perffix deadrefs native` is a
  developer tool, not in the release: it needs `PerfFixesProbe.native` built from `native/` (MSVC, `build_native.cmd`)
  next to the DLL, asks the game's own Mono which root holds them, and stops the game while it walks (~1 minute).

## Install

1. Download `SmorgasbordPerfFixes-<version>.zip` from Releases.
2. Put the `SmorgasbordPerfFixes` folder into `%APPDATA%\7DaysToDie\Mods`
   (with MO2: create an empty mod, put the folder inside, enable it low in the list).
3. Check the game log (`%APPDATA%\7DaysToDie\logs\output_log_client_*.txt`) for `[PerfFixes] loaded, version ...`.

Remove: delete the folder. Nothing stays behind.

## Build

Needs the .NET SDK (for its C# compiler) and 7 Days to Die V3.4 installed.

```
build.cmd "D:\SteamLibrary\steamapps\common\7 Days To Die"
```

The DLLs land in `build\`. With Gears installed in the game's `Mods` folder (or its `GearsAPI.dll` given as a second path)
it also builds `SmorgasbordPerfFixes.Gears.dll`, the page in the Mods menu. The build is deterministic: with the same compiler (Roslyn 4.11 from .NET SDK 8.0.4xx)
against the V3.4 game files it comes out byte for byte the same as the release; the SHA-256 is in each release's notes.

## License

MIT, see [LICENSE](LICENSE). The mods this patches belong to their authors; no code from them is included here.
