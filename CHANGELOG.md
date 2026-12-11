# Changelog

## 1.5.6
- Town shadows (new, on; `town_shadows` in `settings.ini` and on the Mods page). In a town the frame waits on the draw
  calls, and most of them are shadows: at the trader in the log of 11.12, 4341 draw calls a frame, 2891 of them shadow
  casters, 25 FPS, while the GPU waited 0.1 ms (the CPU is what sends it the draw calls). At the shadow distance Medium
  (80 m, 4 cascades) every house within 80 m is drawn once more into the sun's shadow map. In a town (5 or more
  buildings of 100 m² or more within 70 m) where the FPS stays under 50 for 3 s, the sun's shadows now end at 45 m. The
  three near cascades keep their size in metres (4.8, 12 and 28 m at Medium), so the shadows around the player look the
  same; only the far ones are gone. They come back on leaving the town (2 or fewer buildings), after about 30 s at
  58 FPS or more there (a second with a hitch takes 5 s off, one under 50 FPS starts over; if the FPS then falls under
  50 within 90 s, they stay off for the rest of that town, so they do not flip back and forth), when the game applies
  its options, or with the setting off. Only for the shadow distance
  Medium and higher. The log says each switch and, once a minute, how long the shadows were short.
  In the test (Gravestowne at noon, 38 zombies, the same spot and view): 50 FPS, 1 % low 35 – 36, with it; 47 – 48 FPS,
  1 % low 34 – 36, without; draw calls 1262 – 1285 against 1394 – 1404. Out to a forest the 80 m came back at once.
  At a trader outside the town (5 buildings within 70 m) the short shadows stayed at 60 FPS; that is what the rule of
  30 s at 58+ FPS is for. With it the far shadows came back there 31 s after the teleport (83 s while a second with a
  hitch still started the 30 s over), stayed short in Gravestowne at ~50 FPS, and back in Gravestowne within 90 s, at
  46 FPS, went short "until you leave it".
- Recipe list (1.5.5) also on opening a crafting window again, a category, a search or a quest: the list is put on
  screen at once from each recipe's last check, then checked in slices as on a change of the items. In the log of 11.12
  the workbench took 131 – 390 ms at once there. The first opening of a window in a game, and a search that finds
  recipes of other workstations, still build it at once. In the test (all 9 categories, a search, the window closed and
  opened again): 4 lists shown at once from the last check, the checks after them 5 frames of up to 1.5 ms.
- Profiler (`Ctrl+Shift+P`, console `perffix prof`) also times the game's own scripts that are in the scene and on (their
  Update, LateUpdate, FixedUpdate, OnGUI, OnRenderObject and so on) and the `OnOpen` of every kind of window part, the
  game's and the mods'. At the trader in the log of 11.12 the mods' code was 2.2 of 29 ms a frame and the rest was not
  named. Its memory per call now says when it is heap growth (this runtime): that counts other threads too, so one short
  call can show far more than it makes. DotCrosshair's prefix showed 0.2 to 64 KB a frame across runs of the same code;
  the "179 MB a minute" for it was that, not DotCrosshair.
- With and without the fixes on this build (`fixes = off` / `on`, single player on Navezgane, so the zombies' AI runs
  here as on a host; Gravestowne, the same spot; V-sync at 60 FPS):

  | | without | with |
  |---|---|---|
  | Noon, 38 – 40 zombies: FPS / 1 % low | 36 / 20 – 21 | 47 – 48 / 34 – 36 (town shadows off), 50 / 35 – 36 (on) |
  | Noon: frame time p50 / p99 | 26.1 / 46.9 – 50.4 ms | 19.5 – 20.7 / 27.8 – 29.2 ms |
  | Noon: the game's update | 8.9 ms a frame | 2.9 ms a frame |
  | Noon: garbage | 382 – 391 MB a minute | 186 – 259 MB a minute |
  | Night, 88 zombies around: FPS / 1 % low | 21 / 14 – 15 | 35 – 36 / 22 – 23 |
  | Night: frame time p50 / p99 | 47.2 – 48.7 / 66.7 – 79.0 ms | 27.0 – 27.9 / 42.9 – 46.4 ms |
  | Night: the zombies' update (20 game ticks a second) | 18 – 19 ms a tick | 9.7 – 10 ms a tick |
  | Night: garbage | 363 – 451 MB a minute | 193 – 227 MB a minute |

  The profiler without the fixes, in the crowd: FNS Bait Bags' bait check (`EAIEatBlock.CanExecute` prefix) took 11.2 ms
  of every frame, Dismember Randomizer 2.6 ms, SCore 1.3 ms; and the log got 1102 warnings in 15 minutes from Playable
  Guitar's NPC guitar check (`AccessTools.Field: Could not find field for type EntityAnimalStag and name
  lootContainer`, the trader likewise), none with the fixes. The run without the fixes was a separate start of the same save; the noon minutes had 40
  zombies without and 38 with. Multiplayer and the blood moon are not in this test.
- Found in the test, not from this mod: in single player trader Jen's "show me your inventory" does nothing (the
  dialog stays open, nothing in the log), with the fixes and without them.

## 1.5.5
- Settings page in the game's Mods menu (Gears): every setting of `settings.ini` can be switched there, in English and
  Russian. The values stay in `settings.ini`: a change on the page is written into the file (its comments kept, a missing
  key added at the end) and takes effect at once; a change of the file, `Ctrl+Shift+O` or `perffix measure` shows on the
  page too. The page lives in a small second DLL, `SmorgasbordPerfFixes.Gears.dll`, built against GearsAPI: the game does
  not load a DLL whose references are missing, so the main DLL does not refer to Gears, and without Gears the second DLL
  is not loaded and `settings.ini` works as before. `game_transform_check` asks for a restart there.
  Tested both ways in the main menu and in a world: a switch on the page wrote the file, an edit of the file showed on
  the page.
- New settings: `hotkeys` (Ctrl+Shift+O / Ctrl+Shift+P; off = console only), `cleanup_calm` (the asset cleanup's calm
  moment, below; off = only the menu, the map or the game in the background) and `recipe_slices` (below).
- Recipe list (crafting window, workbench, Deconstructor and the other workstations): every change of the items made the
  game check every recipe of the list at once: unlocked? craftable at any crafting tier, with perks, books, Packwisely's
  pouches, Stallionsden's fluids and SCore's nearby containers? In the log of 09.12 that was 115 – 145 ms each time in the
  workbench and the Deconstructor (`RecipeListUpd`, 3 – 4 freezes a minute while moving items). When only the items
  changed (the list holds the same recipes as at its last rebuild) the check now runs over several frames, 3 ms each,
  through the game's own `BuildRecipeInfosList` in slices (so every mod's patch on it still applies; the item list is
  copied fresh for each slice because SCore adds the containers' items to it), and the list is sorted and shown once all
  recipes are checked, a few tenths of a second later. A change in between starts one more pass when this one is done.
  Opening the window, a category, the search, a quest or a tracked recipe still rebuild it at once, as before, and so
  does a list whose whole rebuild took under 8 ms. Once a minute: `recipe list checked in slices N x (...)`.
  In the 1.5.5 test (a level 1 character, the crafting window and the Deconstructor): the whole rebuild took 41 – 77 ms
  there; in slices it took 8 – 13 frames, the list was shown 0.14 – 0.25 s later, and `RecipeListUpd` stayed under
  0.1 ms a frame on average. A frame's slices reached 3.9 – 4.6 ms, because the last one could start just before the 3 ms
  were up; a slice that would end past them now waits for the next frame.
- Asset cleanup (item 2 of the source): in the log of 09.12 both cleanups (1.9 s and 2.1 s) froze the player standing in
  the world, 21 minutes apart, because after one minute of waiting a calm moment was taken. It now also runs as soon as
  the game window is in the background for a second (alt-tab: nobody sees the freeze), and a calm moment is taken only
  after 10 minutes without the ESC menu, the map or the background.
- Packwisely's Gears bridge (`PackwiselyGearsBridge.OnGameUpdate`) copied all of Packwisely's settings and status to the
  Gears menu every 2 s by reflection, up to 13 ms each time. It now runs every 30 s while the ESC menu is closed, and as
  before while it is open.
- MapPlus noted the POI the player stands in (`MapPlusVisits.RecordIfEntered`, a string key and a lookup) on every frame;
  the same POI is now noted again only after 5 s.
- Entity wait (item 21 of the source, 1.5.3) now also reads other mods' prefixes and postfixes on a package's
  `ProcessPackage`, and the mods' own methods they hand the package to. Dismember Randomizer's hazmat tank prefix on
  `NetPackageParticleEffect` looks up `entityThatCausedIt` for every particle effect a client gets from the server, and a
  zombie still loading in was then loaded on the spot (`[EntityAsync] force spawning pending entity`, `WaitForComplete is
  not supported ... loaded again sync`): 36 times in the log of 09.12, a frame of ~100 ms each. Such a package now waits
  until that zombie has loaded, like the game's own packages for it. At the start the log says
  `entity wait: NetPackageParticleEffect waits while entityThatCausedIt is loading (looked up in
  HazmatTankClientParticlePackagePatch, a mod's patch on it)`. Only a multiplayer client is affected (the prefix does
  nothing in single player or on the host). In the 1.5.5 test the log named two packages through Dismember's patches:
  this one, and `NetPackageDamageEntity` (`entityId, attackerEntityId`, through `ElectroUtilityWorker_NetDamagePatch`).
  The wait itself needs a server and was not seen in that test. New console command `perffix waits`: how many kinds of
  network package wait for an entity, and which of them through a mod's patch.
- Compass time: the compass's `showtime` / `showtimecompass` / `showtimenocompass` values asked the player's effects for
  `NoTimeDisplay` (`EffectManager.GetValue` over all buffs, items, perks and challenges) on every frame, 3 times a frame
  with CATUI's day and time boxes: 14 – 23 of the compass's 16 – 26 MB of garbage a minute in the 1.5.5 test. That
  effect value is kept for 0.25 s now. The game's own method still runs (its call to `GetValue` is swapped), so every
  mod's patch on the compass values still applies; the sandbox's day time option and the compass switch are read every
  time, as before.
- CATUI compass and HUD bar values (1.5.1): Harmony runs a postfix also when the prefix skipped the method, so every
  value given from the store stamped its time again, and a value asked for more often than every 0.25 s was not worked out
  again while on screen. The minute line said so: `CATUI compass values 185559 worked out, 185524 kept`, 35 real ones a
  minute. The compass's weather, storm and blood moon values and the HUD bars' stages, kills, ping, armor and speed could
  stay as they were when first shown, until a window hid them. Fixed: in the 1.5.5 test after the fix, 2758 worked out and
  188015 kept a minute on the compass, 4981 and 13032 on the HUD bars (4 times a second, as described in 1.5.1).
- Measuring: the compass's garbage is broken down once a minute (`compass inside, MB this minute (ms/frame): all ...;
  markers ...; map objects ...; its values ...; its parts ... | values making most of it: ...`), part of the UI timing.
  It found the compass time values above.
- `fixes = off` in `settings.ini` (read at start, not on the Gears page): no fix is put in, only the measuring runs, the
  same as with the fixes. The minute line then begins `min (NO FIXES):`. To compare the game with and without the fixes
  on the same build.
- With and without the fixes (1.5.5 build, `fixes = on` / `off`, same world, same spot, `settime 3 12 0`, V-sync at
  60 FPS, single player). Five minutes standing, then a minute moving an item in the backpack about 20 times:

  | Standing, 5 min | without | with |
  |---|---|---|
  | FPS / 1 % low | 58.8 / 40 | 60 / 59 |
  | frame time p99 | 25.1 ms | 16.8 ms |
  | frames over 50 ms / garbage collections | 9 / 4 | 3 / 2 |
  | garbage (heap growth) | 339 MB a minute | 160 MB a minute |
  | main thread busy (frame minus the wait for the screen) | 13.6 ms | 11.1 ms |
  | UI | 2.7 ms a frame | 1.45 ms a frame |

  | Moving items, 1 min | without | with |
  |---|---|---|
  | FPS / 1 % low | 55 / 32 | 60 / 51 |
  | frame time p99 | 31.1 ms | 19.5 ms |
  | frames over 50 ms | 5 | 2 |
  | garbage | 268 MB | 75 MB |
  | main thread busy / UI | 17.6 / 5.1 ms | 13.5 / 3.06 ms |

  Without the fixes 3 – 5 zombies wandered in from the third minute (1 with them); in the second minute, with the same
  single zombie, it was already 1 % low 46, p99 21.7 ms and 343 MB of garbage. The largest differences in the garbage:
  map / compass markers (`NavObjects`, 48 → 8 MB a minute), rendering (`FinishFrameRendering`, 185 → 89 MB), the UI
  (67 → 30 MB), the compass (16 → 3 MB). Loading the world took the same time (293 s without, 298 s with). The fixes for
  multiplayer, zombie crowds and the blood moon are not in this test.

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
