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
| **Memory leak in mods' "weak" tables** (Singularity and others keep data per zombie in a `ConditionalWeakTable`; on the game's Mono with the Boehm GC such a table never lets go, so every zombie a mod touched stays in memory). Entries of zombies, items and containers that are gone are cleared every 30 s. | Before: 611 entity objects in memory with 9 alive, heap 3.2 → 5.1 GB in a 4-hour session, the 20-minute asset cleanup 1.5 → 2.2 s. After, at the same point (15 min into the world): 28 objects with 10 alive instead of 102 with 11. |
| **FNS Bait Bags and Baited Mines** (host): every zombie read ~14 000 blocks around it several times a second looking for bait. A zombie that found nothing is not asked again for 4 s unless it moved 4 m; placed bait still works at once. | 2 – 7.6 ms of every frame on the host in a town. |
| **20-minute asset cleanup** ("Unloading N unused Assets", a 1 – 2 s freeze that fires when you open a window). Held until the ESC menu or the map is open, or a calm moment (still for 3 s, nothing hostile within 30 m, no blood moon, a tooltip first). | 1 – 2.2 s freeze moved out of fights and box opening. |
| **SCore craft from nearby containers** searched all containers again for every single item count. The container list is reused for 0.5 s (contents are still read live). | 782 of 825 container searches reused in one minute of crafting. |
| **Dismember Randomizer bestiary** rewrote the whole kill journal on the main thread every 2 s; under MO2's virtual folder the file swap always failed, so it never saved and retried all game. Falls back to copying, saves at most every 30 s and on leaving; its `drbestiaryreceive` console lines are no longer printed. | 6 – 25 ms every 2 s; 700 console lines in 4 hours → 0. |
| **Close Quarters** (melee): after a teleport or a player model change it threw an error every frame. Caught, arms bound anew. | Thousands of console lines. |
| **CATUI** checked on every one of ~14 000 UI elements per frame whether it was the compass. The check now runs on the compass only. | ~0.3 ms/frame → CATUI as a whole 0.08 ms/frame. |
| **Packwisely** looked up and recounted its "scrap marked" button every frame. 4×/s with no window open, 10×/s with one. | 0.5 ms/frame → Packwisely as a whole 0.2 ms/frame. |
| **SCore craft from containers in a shared base**: with "land claim containers only" only the player's own claim counted. Allies' claims count too. | (bug fix) |

## Measuring tools

- One `[PerfFixes]` line a minute in the game log: FPS, 1 % low, frame times, every freeze over 150 ms with its cause
  (GC, asset cleanup, window opened, game logic / UI / rendering, the game step that took the time), memory, entities.
- `Ctrl+Shift+P` (or console `perffix prof`): what each mod's code costs per frame, and its slowest single calls.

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

The DLL lands in `build\`. The build is deterministic: with the same compiler (Roslyn 4.11 from .NET SDK 8.0.4xx)
against the V3.4 game files it comes out byte for byte the same as the release; the SHA-256 is in each release's notes.

## License

MIT, see [LICENSE](LICENSE). The mods this patches belong to their authors; no code from them is included here.
