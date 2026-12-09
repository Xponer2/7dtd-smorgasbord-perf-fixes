# Changelog

## 1.5.4
- Weak table cleanup could stop working: it read each `ConditionalWeakTable` through its internal `Keys` list, and on the
  game's Mono that list throws `InvalidCastException` as soon as one entry has been removed (it casts the removed-entry
  marker to the key type before checking for it; the table's own enumerator checks first). In the 1.5.3 test the cleanup
  let go of Dismember Randomizer's `corpseProbes` entries twice, then could no longer read that table. It reads the
  table's enumerator now; in the 1.5.4 test it kept letting go of entries every minute.
- Map / compass markers: every frame `NavObjectManager.Update` asked every marker which of its classes applies
  (`NavObject.HandleActiveNavClass` -> `IsValidPlayer` / `IsValidEntity`: tracking perk and treasure radius through
  `EffectManager.GetValue` with every mod patched into it, cvars, party, quests). In the 1.5.3 test that step made
  24 – 43 MB of garbage a minute, even with no zombie near, more than all entity updates together. Inside that update a
  marker is asked every 6th frame now (spread by the marker's key), so an icon changes up to ~0.1 – 0.2 s later. A new or
  reused marker is still asked at once, and the check whether a marker's entity is gone still runs every frame. In the
  1.5.4 test: 8.8 – 13 MB a minute. Once a minute: `map marker class checks N run, M skipped`.
- The game's own transform check, a developer tool left on: the console command `tdbg` (`ConsoleCmdTransformDebug`)
  turns it on in its constructor, so it starts with the console in every game (`Creating TransformDebug GameObject` is in
  every log, ours and the friends'). `TransformDebug.Update` walks every object of the active scene, 256 a frame, over
  and over, all game long: it keeps each one's local position, rotation and scale in a `ConditionalWeakTable` and puts
  back a value that turned NaN or infinite (`[TransformDebug] Invalid local ...`, not once in any of our logs). The walk
  makes a script object for every transform it visits and a table entry for each, and the garbage collector looks
  through the whole table on every pass (a weak table's values are kept only while their keys live). In the 1.5.4 test,
  20 minutes in: 179 991 entries made (27 269 transforms in the scene), 270 371 slots, 0.26 ms a frame; a full garbage
  collection took 870 ms with it and 743 ms after it was taken out (3 in a row: 2.71 s and 2.35 s). After a 30-minute
  session its table had 560 689 slots. Its game object is now destroyed as soon as the console makes it (main menu,
  before a world loads, so it does not walk the world while it loads). `tdbg` in the console makes a new one;
  `game_transform_check = on` in `settings.ini` keeps it. `perffix tdbg` measures it (a frame of it, the table, a full
  collection with and without it) and then takes it out.
- Removed zombies in memory, told apart (a measurement, not a fix): `Entity.InstanceCount` also counts entities that only
  wait for the garbage collector (the 1.5.3 test: 18 "in memory", the walk found none). Every removed entity is now
  followed with a weak reference (`World.EntityUnloadedDelegates`, no patch). The first count took one still reachable
  after two collections for held and showed 18 – 69 of them. That was wrong: the game's collector (Boehm, in Unity's
  incremental mode) is generational. Most of its passes free only objects that never lived through one; an object that
  did, like a zombie that walked around for minutes, is freed by the next full pass only (about every 20th pass; at about
  one pass a minute in the tests that can take a quarter of an hour). Two forced full collections left 1 – 4 of 69, and
  in the last test none. An entity now counts as held only when it is still there after a full pass: a small test object,
  kept until a pass has seen it and then let go, tells when one has run (`GC.Collect` from the console tools counts too).
  Once a minute, when there are any: `removed entities held (still there after a full garbage collection): N (class
  counts; oldest removed X min ago), M waiting for the collector's next full pass (full passes seen: K, the last Y min
  ago)`.
- The 5-minute walk (1.5.3) runs when 10 or more are held, looks for exactly those entities and stops once all are found.
  It reads the mods' static fields first and the game's huge item / block / shape / event data last (the 1.5.3 and first
  1.5.4 walks hit the object limit inside that data and never reached the mods), skips that data by base class too, reads
  at most 40 000 objects per root, names the biggest roots, and says whether the held entities were destroyed or are still
  alive in the scene. The world and every live entity are roots too (their targets, last hit, killer, AI tasks), the walk
  goes 8 steps deep instead of 5, and an object met again on a shorter path is looked into again (before, one first met at
  the depth limit hid everything below it from every later path). Weak tables are not followed (they hold nothing), and the
  chunks' entity lists, which the walk skips, are checked directly. The console command `perffix deadrefs` also walks every
  live script (one `FindObjectsOfType` call, so not on the timer): mods' scripts and the game's few managers in full, the
  game's numerous ones (334 909 in the test, mostly UI parts) two steps deep, after everything else.
- Removed zombies referenced by the game's effect system: effect actions and
  requirements are shared objects, one per `<triggered_effect>` / `<requirement>` of an entity class, item, buff or perk,
  used for every entity of that class. An action (`MinEventActionTargetedBase`: add a buff, set a cvar ...) fills its
  `targets` list when it fires and empties it only when it fires the next time; a requirement
  (`TargetedCompareRequirementBase`: has buff, perk level, cvar ...) keeps the entity it last checked in `target`. So the
  last zombies they dealt with stayed in memory with everything they hold until the same action or requirement was used
  for another entity, for some classes all game. The first native walk (next item) found 17 of 27 removed zombies held
  through `EntityClass.list` -> effect action -> `targets`; with the actions fixed they let go of 25 removed zombies within
  3 minutes, but the next walk found the same zombies still held by requirements (`HasBuff.target`). Every 30 s both now
  let go of entities that are already destroyed, and every entity's effect context (`MinEventContext`) and the shared
  `MinEventParams.CachedEventParam` let go of a remembered other / instigator once it is destroyed. Only references that
  already read as null to the game are cleared, and nothing is changed during a check (requirement subclasses use `target`
  right after the base check). Which objects to look at is noted where the game fills them, through a direct-mapped cache,
  so a repeat costs one compare. Once a minute: `effect actions let go of N removed entities, requirements of M, effect
  contexts of K (...; X action and Y requirement checks)`. In the later 1.5.4 tests actions let go of 4 – 15 removed
  entities a minute and requirements of 10 – 25, and the native walk no longer found a path through effects. The number
  of "held" zombies did not drop (24 – 37) because most of them were not held at all, only waiting for a full pass of the
  collector (see the count above).
- An entity's revenge target (the last one that hit it, `EntityAlive.revengeEntity`) is let go by the game when that one
  dies or after 500 ticks, but its check (`revengeEntity != null`) reads a removed entity as null and skips it, so the
  player kept the last zombie that hit them, with everything it holds, until another one hit them (found by the native
  walk: `BlockToolSelection.Instance` ... `EntityPlayerLocal.revengeEntity`). Every 30 s each entity in the world lets go
  of a revenge target that is already destroyed, as the game's own `SetRevengeTarget(null)` would. Once a minute when it
  did: `revenge targets let go of N removed entities`.
- Dismember Randomizer: `SpawnDismemberZombieCorpseRageV4.TryFindNearestDeadZombieEntity` fills a static list
  (`_tmpEntities`) with every entity near the zombie and empties it only at the next search, so the entities of the last
  search stayed in memory after they were removed (2 in a test). The list is emptied after each search too.
- `perffix deadrefs native` (a developer tool, not in the release): asks the game's own Mono which root still reaches each
  held entity, with the liveness walk Unity uses to unload unused assets (`mono_unity_liveness_*`: precise, no depth or
  size limit): the census's static fields, then every other static field, then every strong GC handle (live scripts,
  coroutines). For a few of them it then follows the references one step at a time down to the entity, keeping the objects
  already on the path out of the walk. Needs `PerfFixesProbe.native` next to the DLL, built from `native/` (MSVC, no
  Windows SDK; not a `.dll`, because the game loads every `.dll` in a mod folder as a .NET assembly). Run `perffix deadrefs`
  once first. The game stops while it walks (the other threads are suspended; ~35 – 65 s in the tests). It runs two full
  collections first, so it looks only for entities that are really held. For one that no root reaches it then scans
  memory for what points into it (objects with headers, thread stacks, weak table slots). Before the full collections
  24 – 68 zombies were "reached from no root": they were not held, only waiting for the collector. In the last test 1 of
  69 was left that a root reaches (the player's revenge target, above) and 1 that none does; the only thing pointing into
  that one was a slot of the game's `TransformDebug` table, which is how that table was found (first item).

## 1.5.3
- Correction: since 1.4.7 these notes said that mods' `ConditionalWeakTable`s never let go of their keys on the game's Mono,
  so every zombie Singularity and other mods touched stayed in memory. That was wrong. Unity's Mono fixed the old
  Mono/Boehm issue in 2021, and a test by Singularity's author (200 keys, none left after a full GC) shows the tables let
  go: Singularity does not leak. Our own 1.4.9 log agrees: the game's count of entity objects in memory
  (`Entity.InstanceCount`, lowered in the finalizer) grew from 10 to 562 with ~9 alive, while the weak table cleanup let go
  of 2 entries in the whole game. The cleanup stays (harmless, it only drops values earlier); the real holders are being
  looked for.
- Dead zombies held by map markers: the game keeps removed map / compass markers in a pool (`NavObjectManager`) for reuse,
  and a marker in the pool still holds the last entity it showed until it is reused. Every 30 s the markers in the pool
  let go of entities and transforms that are already destroyed.
- On-screen tips (the Ctrl+Shift+P profiler, the asset cleanup, measuring on / off) follow the game's language: Russian
  when the game is in Russian, English otherwise (they were Russian only). Log lines stay English.
- Timid animals (stags, rabbits, chickens, pigs): the game's own run-away check (`EAIRunawayFromEntity.FindEnemy`) adds
  every non-timid entity within ~30 m (players, zombies, other animals) to one list shared by all of them and never empties
  it (`World.GetEntitiesAround` only adds). Where the AI runs (the host, single player) the list grew all game long, every
  check walked all of it, a little longer each time, and it kept every zombie and player that was ever near such an animal
  in memory. The list is used only inside that check; it is emptied before and after it now. Once a minute:
  `timid animals' run-away checks N, M entries let go (the game kept them all)`.
- Finding what keeps removed zombies in memory (a measurement, not a fix): every 5 minutes, when 40 or more removed
  entities are still in memory (`Entity.InstanceCount` minus the live ones) and `census` is on in `settings.ini`, the static
  fields of the game and of every mod are followed a few steps down, at most ~1 ms a frame, and one line is logged:
  `dead entities held: N found of M removed entities still in memory ...; held by: <path> N, ...`. It only reads; mod types
  with their own static constructor are left out, so no mod's start-up code runs early. The console command
  `perffix deadrefs` starts a walk at once.
- Item slots: every slot holding an item redrew all its bindings (~36 with CATUI's slot template) on every frame, in the
  toolbelt with no window open (~1 ms a frame, 5 – 8 MB of garbage a minute), the backpack (1.8 ms) and containers. The
  game's slot update calls its lock icon check, which sets `QuestLock`, and that setter marks the slot dirty again whatever
  the value. When the check leaves the lock type as it was, the repeat is dropped now, except about 4 times a second per slot
  (spread over frames): tool wear and ammo do not tell the toolbelt, so they still show within 0.25 s. A real change (item,
  lock, hover, window opening) redraws at once as before.
- Zombies appearing near a client froze it for 0.1 – 2.9 s in `ConnectionManager.Update`. The client creates an entity the
  server sent in the background, but packages about it that come right after (buffs, cvars, held item, sleeper pose, damage,
  min events, ragdoll ...) looked it up with `World.GetEntity`, which finishes a loading entity on the spot and loads its
  prefab and asset bundle again synchronously ("force spawning pending entity", "loaded again sync"; 465 times in one
  evening). The game made only its position / rotation kind of packages wait. Now every package whose `ProcessPackage` looks
  up an entity by one of its fields (found once per package kind in its code) waits in the game's own queue for that entity
  while it is loading, and is processed in order as soon as it is ready. Nothing changes when no entity is loading.
  (In that log: 2 868 ms at 20:09:16 and the 239 – 341 ms freezes. The 1 729 ms at 19:53:39 and 1 404 ms at 19:59:57 were
  mostly the next item, with a forced load on top.)
- Elisk's Zombie Pack: the first Charger, Mole, Riot Cop and Hush of a game froze it for 0.24 – 1.7 s each. The pack loads a
  special zombie's body (meshes, textures, material from a 6 – 28 MB bundle) and its clips synchronously when the first one
  appears, and the Charger also hooks Dismember Randomizer and looks for Zombie AI Overhaul then. Host: Hush 244 ms, Mole
  1 033 ms, Riot Cop 903 ms, Charger 1 060 ms; players: Charger 1 636 and 1 729 ms, Riot Cop 1 404 ms. The pack's own
  one-time loaders are called at the end of the game's start, still on the loading screen (only for zombies the pack started
  itself and whose spawning is on), so the first one finds everything ready. Loading a world can take 1 – 3 s longer.
- SCore: its feature switches (`Configuration.CheckFeatureStatus` / `GetPropertyValue`, asked from many per-frame patches) walked
  the config block's properties with a culture-aware, case-blind compare on every call. The answers come from the XML and do
  not change while a world is loaded, so they are worked out once and then read from memory (dropped when the game reloads
  its blocks). Its prefix on `AvatarZombieController.LateUpdate` built two debug strings per zombie per frame before asking
  whether that log is on; the same strafe fix runs without them (SCore's own prefix still runs while its `EntitySpeedCheck`
  log is on).
- Dismember Randomizer (0.84 – 0.87 ms a frame with 15 – 19 zombies near): the "fully frozen?" check, asked 3 times per zombie
  per frame, answers "no" at once when the zombie is neither marked frozen nor at 0.995 freeze progress, without its buff
  search and class name searches; the burnt zombie script runs every 4th frame while the zombie is not burning and shows
  nothing burnt (its state moves only every 0.25 s anyway), every frame again as soon as anything burns.
- Parkour Overhaul worked out the player's Mobility (every buff, worn item, perk and mod) on every physics step (~80 µs a step,
  0.1 – 0.15 ms a frame). It is worked out at most 4 times a second now; wall run speed, vault speed and slide length follow
  armor and buff changes within 0.25 s.

## 1.5.2
- Character window: the 3D preview of the player (`SDCSUtils.CreateVizUI`) was rebuilt at once on every equipment refresh,
  twice per click on an equipment slot, and VanityVault adds ~40 ms to each build: 56 – 298 MB of garbage a minute and UI
  freezes of 150 – 843 ms with the window open. The refresh now only marks the preview; the window's own update rebuilds it
  once, at most every 0.3 s, and the last change is always shown. The same for the cosmetics window. The player's model in
  the world and the equipment events are not touched. Once a minute: `character preview built Nx (avg, max) for M equipment
  refreshes`.
- Packwisely: the pouch panels in the backpack window (4 panels, ~2 950 UI parts, ~1.3 ms a frame with the backpack open)
  were all updated every frame, though only the front one of a stack shows. A panel hidden for 3 frames in a row no longer
  updates its parts; the panel's own update runs as before, so it shows up at once when brought to the front. Once a
  minute: `Packwisely pouch panels hidden N% of panel frames`.

## 1.5.1
1.5.0 was not released: with its wider slow-script timing the frame rate felt lower. 1.5.1 has its fixes, that timing back
at 1.4.9's scope, and the following.

- Crafting with the crafting window open lagged (78 frames of ~50 ms in a minute, up to 217 ms) and stopped once the window
  was closed. Every crafted item changes the backpack; the backpack set all its slots again and each slot redrew itself in
  full, changed or not. On an inventory change only the slots whose item changed are redrawn now (loot containers and dew
  collectors too). The item info window and the crafting output grid are no longer looked up by walking the whole UI on
  every change (~3 ms each time; the crafting queue did it every frame while the inventory was full).
- CATUI: the compass's values (weather, storm, blood moon, world time) were worked out every frame, the HUD bars' values
  (game / loot / trader stage, kills, ping, armor, move speed, "mounted" by reflection) on every redraw: 13 – 19 MB and
  20 MB of garbage a minute, the HUD bar prefix 86 calls a frame. Both are kept for 0.25 s now (per binding, per bar).
  Still worked out every time: the enemy alert, vehicle values, ammo count, held item and health.
- DotCrosshair: its ranged-weapon check made ~6 KB of garbage a frame; it no longer does.
- Sound: the game's audio step made 30 – 68 MB of garbage a minute with zombies around (blood moon) and took 1.1 ms a frame.
  With sound occlusion on, for every looping sound on a zombie or a block it asked Unity for the sound object's name and cut
  "(Clone)" out of it every frame (two new strings); sound objects are never renamed, so the cut name is kept per object.
  AudioOptionsPlus ran every playing sound's clip and object names through ~25 keyword checks a frame (each making a new
  array) to find its volume category; the category is kept per sound object for 1 s (worked out every time while one of the
  mod's repair/upgrade or sound group contexts is open). The volumes are the same.
- Weak tables: a table that cannot be read is skipped for that round instead of stopping the whole cleanup.
- The measuring can be turned off, to see whether it costs frame time: `settings.ini` next to the DLL (read at start and
  whenever it is saved; `measure`, `engine_timing`, `ui_timing`, `game_steps`, `slow_scripts`, `census`), `Ctrl+Shift+O`
  in game, or the console command `perffix measure on|off`. Turned off, the timing patches are taken out of the game (one
  method a step at the start of a frame, within 4 ms a frame) and the PlayerLoop markers do nothing; the FPS line once a
  minute stays and says when measuring was off or switched.
- `torch_fix = off` in `settings.ini` takes the Torch fix out (and puts it back) while playing, to compare.

From 1.5.0:
- Torch: `TorchLightRenderer.OnPreRender` made a new 256-entry light list and a shadow list every frame (29 KB a frame,
  57 – 69 MB a minute, the largest single source of garbage in the 1.4.9 measurements). Both lists are filled completely
  and sent to the GPU each frame, so the same arrays are reused now (a transpiler; off with one log line if the code
  differs from what it expects).
- The perf monitor's own scene census froze the game for 125 – 136 ms each time it ran by itself (3 minutes into a world,
  after an FPS drop, after a profiler run), mostly to count ~40 000 game objects. It does one kind of object a frame now,
  unsorted, and leaves that count to the console command `perffix census`.
- Profiler: a run wraps what fits in 15 s (917 and 1 230 of 2 162 methods in two runs). The next Ctrl+Shift+P in the same
  game starts with the methods the earlier runs did not reach.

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
- Memory: removed zombies stayed in memory (606 entity objects with ~14 in the world after 4 hours). ~~Mods'
  `ConditionalWeakTable`s never let go of their keys on the game's Mono (Boehm GC).~~ **Corrected in 1.5.3: this was
  wrong.** Unity's Mono fixed that old Mono/Boehm issue in 2021, and a test by Singularity's author (200 keys, none left
  after a full GC) shows the tables do let go; Singularity does not leak. Something else holds the leftovers (see 1.5.3).
  The cleanup added here stays: every 30 s the entries of objects that are gone from the game are removed from those
  tables (20 found in the Smörgåsbord list). It is harmless and only drops their values earlier.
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
