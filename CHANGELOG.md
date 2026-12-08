# Changelog

## 1.4.9
- Packwisely: the toolbelt loadout preview (~2 600 UI parts, ~0.6 ms a frame) is not updated while nothing of it is on
  screen (no extra loadout bars, or faded out). Its own checks still run every frame, so it appears as before.
- Memory: the GC ran about once a minute and froze the game for 110 – 160 ms each time. Allocations are counted now: in
  the minute line, per engine step, per game update step, per UI window, and per mod method in the Ctrl+Shift+P profiler.
- Freezes inside the engine's script steps (LateUpdate, FixedUpdate) said nothing about whose script it was. A minute
  into the world, the mods' per-frame scripts and the game's LateUpdate / FixedUpdate scripts are timed (only those no
  other mod patches); a call of 20 ms or more is named in the freeze line and in a summary once a minute. If they are
  called so often that the timing would cost frame time, it is taken off again.
- The open-windows check of the perf monitor no longer builds a new string every frame.

## 1.4.8
- Playable Guitar (host): it asked every animal, trader and vehicle near the players twice a second for a field they do
  not have, and Harmony logged a warning each time (10 500 lines in 2 hours). The lookups are remembered per type.
- Inventory clicks: SCore's Resharpen item button stayed subscribed to inventory changes for the whole game (a new one
  each time a sharpenable item was selected); it is let go now. The recipe list is rebuilt once after items are moved,
  not on every click. Inventory change listeners are timed, the slowest logged once a minute.

## 1.4.7
- Memory: mods' `ConditionalWeakTable`s never let go of their keys on the game's Mono (Boehm GC), so every zombie, held
  item or container such a mod touched stayed in memory. Every 30 s the entries of objects that are gone from the game
  are removed (20 such tables found in the Smörgåsbord list, Singularity's the biggest).
- The minute log line shows how many entity objects are in memory, and how many leftovers were let go.
- The game's own update is timed step by step (entities, chunks, spawning, water, sound, falling blocks...): a freeze
  line names the steps that took 15 ms or more; once a minute the heaviest steps are logged.

## 1.4.6
- FNS Bait Bags and Baited Mines (host): a zombie that found no bait is not asked again for 4 s unless it moved 4 m
  (it read ~14 000 blocks per check, several times a second: 2 – 7.6 ms per frame on the host).
- Close Quarters: the per-frame arm error after a teleport / model change is caught and the arms are bound anew.
- CATUI: the compass check runs on the compass only instead of on every UI element (~0.3 ms per frame).
- Dismember Randomizer bestiary: falls back to copying when the file swap fails (always under MO2), saves at most
  every 30 s and on leaving; `drbestiaryreceive` console lines are not printed.
- Windows slow to open: one summary a minute instead of a line each time.
- UI time per window inside window groups (the HUD is one group with many mods' windows in it).

## 1.4.5
- Where the frame goes: once a minute the Unity frame steps, heaviest UI windows, draw calls, triangles; for every frame
  over 50 ms the step that took the time.
- Packwisely's scrap button: 10 times a second with a window open too.

## 1.4.4
- SCore craft from containers: allies' land claims count too (with "land claim containers only").

## 1.4.3
- Packwisely's scrap button updated 4 times a second with no window open instead of every frame.
- The mod profiler takes its own timing cost off the figures.

## 1.4.2
- Asset cleanup: after a minute of waiting for the menu or map, a calm moment will do (with a tooltip first).
- Mod profiler shows the slowest single calls.

## 1.4.1
- Mod profiler (Ctrl+Shift+P) no longer rebuilds patched game methods; hard time limits.

## 1.3.0 and earlier
- SCore craft from nearby containers: the container list is reused for 0.5 s.
- The 20-minute asset cleanup is held until the ESC menu or the map is open.
- Perf monitor lines in the game log.
