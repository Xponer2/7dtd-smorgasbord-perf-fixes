// Smorgasbord Perf Fixes (client side, no XML, no network packages: safe to have on some PCs only).
//
// 1. SCore remote crafting ("craft from nearby containers") searches all containers around the player
//    again for every single item count: when the recipe list refreshes, when an item is picked up,
//    every frame while crafting. Here the container list is reused for 0.5 s; contents are still read live,
//    and containers that were removed in the meantime are skipped.
// 2. Every 20 minutes the game frees unused assets ("Unloading ... unused Assets"); with this many mods it
//    freezes the game for ~1-1.7 s and fires when a window opens (inventory, chest). Here it is held until
//    the ESC menu or the map is open (where the pause does not matter); 1.5.5: or the game window is in the background
//    (alt-tab) for a second. 1.4.2: after waiting a while (1.5.5: 10 minutes, was 1), a calm moment will do too
//    (standing still or in a window for 3 s, nothing hostile within 30 m, no blood moon, with a tooltip first).
//    Only after 30 more minutes without any of these does the game's own way (next window) take over.
// 3. Perf monitor (cheap): every minute one log line with FPS, frame times, freezes, GC, memory, entities,
//    place; every freeze over 150 ms with its cause; time spent in known heavy UI/crafting code;
//    windows that take over 50 ms to open. All lines start with [PerfFixes].
// 4. (1.4.x) Scene census 3 minutes into the world and again if FPS drops hard: cameras, animators, skinned
//    meshes, particles, lights, sounds. Mod profiler on Ctrl+Shift+P (or console perffix prof [seconds]):
//    times on the main thread the code mods add (Harmony prefixes/postfixes, own scripts, per-frame handlers)
//    and writes the cost per mod. 1.4.1: no longer rebuilds patched game methods (that froze 1.4.0), hard limits.
//    1.4.2: also the slowest single calls, to find the mod behind one-off lags such as a window opening.
//    1.4.3: the timing's own cost per call is measured and taken off (it made CATUI look like 3 ms/frame).
// 5. (1.4.3) Packwisely's scrap button is updated 4 times a second instead of every frame while no window is open.
// 6. (1.4.4) Craft from containers also takes boxes in the land claims of allies, not only in the player's own.
// 7. (1.4.5) Where the frame goes, engine side: a time stamp before every step of Unity's frame (physics, scripts,
//    animation, rendering, waiting for the GPU...), once a minute the heaviest steps, the UI windows that cost the most,
//    the renderer's counters, and for every sharp FPS drop (frame over 50 ms) the step that took the time.
// 8. (1.4.5) Packwisely's scrap button: 10 times a second while a window is open too (at once when a window opens).
// 9. (1.4.6) Fixes for other mods' costs found in the logs:
//    - Close Quarters (MeleeProto) arms: after a teleport or a change of the player model some bones it holds are gone
//      and it threw an error every frame (thousands of console lines). The error is caught, the arms are bound anew.
//    - FNS bait AI (host only): every zombie looked for bait by reading ~14 000 blocks around it several times a second
//      (2-7.6 ms a frame on the host). When it found nothing, it is not asked again for 4 s unless it moved 4 m or bait
//      the mod tracks (placed bait) is in range.
//    - CATUI checked on every one of the ~14 000 UI parts updated a frame whether it was the compass (~0.3 ms a frame);
//      the same check now runs on the compass only.
//    - Dismember Randomizer's kill journal (bestiary) was written to disk on the main thread every 2 s after any change,
//      and in MO2's virtual folder the write always failed and was redone every 2 s (20-25 ms each). Now it falls back to
//      copying the file and saves at most every 30 s (and when leaving the world). Its "drbestiaryreceive" console lines
//      (one per journal entry the server sends) are no longer printed.
//    - Windows that take over 50 ms to open: one summary a minute instead of a line each time.
//    - UI time per window inside each window group (the HUD is one group, "toolbelt", with many mods' windows in it).
// 10. (1.4.7) Memory and game freezes:
//    - Mods keep data per zombie / item / block in "weak" tables that should forget an entry once its object is gone.
//      On this game's Mono (Boehm GC) they never forget: every dead zombie and dropped item stays in memory for good
//      (the heap grew by 1.5 GB in one evening, the 20-minute asset cleanup got slower and slower). Every 30 s the
//      entries of objects that were removed from the world are taken out of those tables.
//    - The game's update is timed step by step (entities, chunks, spawning, water, sounds...); a freeze line names
//      the steps that took 15 ms or more, and once a minute the heaviest steps are logged.
// 11. (1.4.8) From the host's log:
//    - Playable Guitar (host side) asked every animal, trader and vehicle near the players twice a second for a field it does
//      not have, and Harmony wrote a warning each time (10 500 lines in 2 hours). The lookups are remembered per type, quietly.
//    - Inventory clicks: SCore's "Resharpen" item button stayed subscribed to inventory changes for the whole game (a new one
//      each time a sharpenable item was selected, each counting the whole inventory twice per change); it is let go now.
//      The recipe list is rebuilt once after items are moved, not on every click (at most 1 s later). Every inventory
//      change is timed per listener, the slowest are logged once a minute. Items and their sync are not touched.
// 12. (1.4.9) From the player's own log:
//    - The GC ran about once a minute and each run froze the game for 110-160 ms. How often it runs depends on how much
//      the code allocates. Allocations are counted now: in the minute line, per step of Unity's frame, per step of the
//      game's update, per UI window, and per mod method in the Ctrl+Shift+P profiler.
//    - Packwisely's toolbelt loadout preview (2622 UI parts, ~0.6 ms a frame) was updated every frame even while it is not
//      on screen (no extra loadout bars, or faded out). While nothing of it is shown, its parts are not updated; the
//      preview's own checks still run every frame, so it shows up as before.
//    - Freezes of 130-220 ms inside the engine's script steps (LateUpdate, FixedUpdate) said nothing about whose script it was.
//      A minute into the world the mods' per-frame scripts and the game's LateUpdate/FixedUpdate scripts are timed for good;
//      a call of 20 ms or more is named in the freeze line and in a line once a minute.
// 13. (1.5.0) From the 1.4.9 measurements (memory per mod, two profiler runs):
//    - Torch's light renderer made 29 KB of new arrays every frame (60-70 MB a minute, the largest single source of the garbage that
//      makes the GC freeze the game for 110-230 ms about once a minute). The same arrays are used every frame now.
//    - Our own scene census froze the game for 125-136 ms each time it ran (counting ~40 000 game objects at once). It now does one
//      kind of object a frame and leaves out that count (the console command "perffix census" still gives it).
//    - The profiler wraps what fits in 15 s; the next Ctrl+Shift+P starts with the methods the last runs did not reach.
//    - Slow script timing also covered the game's Update scripts, the mods' render scripts and the mods' patches on UI windows
//      (taken back in 1.5.1); very frequently called methods are left out one by one.
// 14. (1.5.1) Crafting with the crafting window open lagged (78 frames of ~50 ms in a minute, up to 217 ms) and stopped once the
//     window was closed: every crafted item changed the backpack, the backpack set all its slots again and each slot was
//     redrawn in full, changed or not. On an inventory change only the slots whose item changed are redrawn now. The item
//     info window and the crafting output grid are no longer looked up by walking the whole interface on every change
//     (~3 ms each time; the crafting queue did it every frame while the inventory was full). DotCrosshair no longer makes
//     ~6 KB of garbage a frame. A weak table that cannot be read is skipped for that round instead of stopping the cleanup.
//     CATUI's compass values (weather, storm, blood moon) and HUD bar values (stages, kills, ping, armor, speed) are worked out
//     4 times a second instead of on every redraw (13-19 and 20 MB of garbage a minute). Sound (30-68 MB a minute near zombies):
//     the game's occlusion loop keeps each sound object's cut name instead of making two new strings per looping sound per
//     frame, and AudioOptionsPlus's per-frame volume categories are kept per sound for 1 s instead of ~25 keyword checks with a
//     new array each, per playing sound per frame. Slow script timing is back to what 1.4.9 timed (1.5.0's wider set came with
//     lower FPS).
// 15. (1.5.1) What the mod measures by itself while playing can be turned off, to see whether the measuring costs frame time:
//     settings.ini next to the DLL, Ctrl+Shift+O in game, or the console command "perffix measure on|off" (see Measure).
// 16. (1.5.2) The character window's 3D preview was rebuilt at once on every equipment refresh (twice per click, and
//     VanityVault adds ~40 ms to each build): 56-298 MB of garbage a minute and UI freezes of 150-843 ms with the window
//     open. Now it is rebuilt once, in the window's own update, at most every 0.3 s (see CharacterPreview).
// 17. (1.5.2) Packwisely's hidden pouch panels (only the front one of a stack shows) no longer update their parts every
//     frame (~2 950 UI parts, ~1.3 ms a frame with the backpack open; see PackwiselyPouches).
// 18. (1.5.3) The game's own item slots redrew all their bindings on every frame (a quest lock check marked them dirty again
//     each time): toolbelt ~1 ms a frame with no window open, backpack 1.8 ms. Now about 4 times a second (SlotRedrawLoop).
// 19. (1.5.3) SCore's feature switches are read from memory instead of walking its config block on every call, and its zombie
//     animator prefix no longer builds two debug strings per zombie per frame (SCoreFixes).
// 20. (1.5.3) Dismember Randomizer: the "fully frozen?" check (3 times per zombie per frame) answers "no" at once when the zombie
//     is not near frozen; the burnt zombie script runs every 4th frame while the zombie is not burning (DismemberFixes).
// 21. (1.5.3) Zombies appearing near a client froze it 0.1-2.9 s: network packages about a zombie still loading in the
//     background made the game load it again on the spot. They now wait in the game's own queue for that entity (EntityWait).
// 22. (1.5.3) Parkour Overhaul works out the player's Mobility 4 times a second instead of on every physics step (ParkourFixes).
// 23. (1.5.3) Elisk's Zombie Pack: the first Charger, Mole, Riot Cop and Hush of a game froze it 0.24-1.7 s each (their body
//     and clips were loaded synchronously when the first one appeared). They are loaded on the loading screen (ZombiePackPreload).
// 24. (1.5.3) The game's map/compass marker pool kept removed zombies and players in memory until a marker was reused; pooled
//     markers let go of them every 30 s (DeadEntityRefs). Also: 1.4.7 wrongly blamed mods' weak tables for that (see 10).
// 25. (1.5.3) On-screen tips (FPS-per-mod measuring, memory cleanup, measuring on/off) follow the game's language: Russian
//     when the game is in Russian, English otherwise (they were Russian only).
// 26. (1.5.3) Finding what keeps removed zombies in memory: every 5 minutes, when 40+ of them are still there, one log line
//     names the static fields of the game and mods that lead to them (DeadEntityCensus, console "perffix deadrefs").
// 27. (1.5.3) Timid animals' run-away check (the game's own code) filled one shared list of nearby entities and never emptied
//     it: on the host and in single player it grew all game, was walked whole on every check and kept zombies and players
//     in memory. It is emptied before and after each check now (RunawayListFix).
// 28. (1.5.4) The weak-table cleanup (10) read each table's key list, and on this game's Mono that list breaks as soon as one
//     entry is gone (it converts the "removed entry" marker before checking for it): after the first entries were let go,
//     a table could no longer be read. The cleanup reads the table's own enumerator now, which checks first.
// 29. (1.5.4) Removed zombies in memory, told apart: every removed entity is followed with a weak reference; one still there
//     after a full garbage collection is really held. The game's collector frees an object that lived through one collection
//     only on its next full pass (about every 20th): until then a removed zombie stays in memory although nothing holds it.
//     The first count ("after two collections") took those for held, 24-69 in the tests; after two forced full collections
//     1-4 were left. A small test object tells when a full pass has run. The minute line names them
//     by class, and the 5-minute walk (26) runs when 10+ are held, looks for exactly those, stops once all are found, reads
//     the mods' fields before the game's huge item/block data, at most 40 000 objects per field, and says whether the held
//     entities were destroyed or are still alive in the scene. The world and the live entities' own fields are walked too
//     (targets, the last hit, the killer, AI tasks), 8 steps deep, an object met again higher up is looked into again, and
//     the chunks' entity lists are checked directly; "perffix deadrefs" also walks every live script (the game's numerous
//     ones two steps deep).
// 30. (1.5.4) Map/compass markers: every frame the game asked every marker which of its classes applies (tracking perk, cvars,
//     treasure radius, through EffectManager.GetValue and every mod patched into it): 24-43 MB of garbage a minute in the 1.5.3
//     test, more than all entity updates. A marker is asked every 6th frame now; a new or reused one at once (NavClassThrottle).
// 31. (1.5.4) The game's shared effect actions and requirements (one per triggered effect / requirement of an entity class,
//     item, buff or perk) kept the last entities they acted on or checked until they were used again. Every 30 s they let
//     go of entities already destroyed, and entities' effect contexts of a destroyed other/instigator (EffectTargets).
// 32. (1.5.4) The game's own transform check (TransformDebug, console "tdbg"), a developer tool that is on in every game: it
//     walks every object of the scene, 256 a frame, all game long, and keeps a weak table entry for each (560 689 slots after
//     30 minutes) to put back positions that turn NaN (never once in our logs): 0.26 ms a frame, and a full garbage
//     collection 15% slower (870 vs 743 ms). Taken out as the console makes it (TransformCheckOff; settings.ini
//     game_transform_check = on keeps it; console "perffix tdbg" measures it).
// 33. (1.5.4) An entity's revenge target (the last one that hit it) was let go by the game only while it was alive: the
//     player kept the last zombie that hit them after it was removed. Let go once destroyed, every 30 s (DeadEntityRefs).
//     Dismember Randomizer's corpse rage search list is emptied after each search (DismemberFixes, 20).
// 34. (1.5.5) Packwisely's settings copy to the Gears menu (every 2 s, by reflection, up to 13 ms) runs every 30 s while the
//     ESC menu is closed (PackwiselySettingsSync). Item 2: the asset cleanup also when the game is in the background.
//     MapPlus notes the POI the player stands in every 5 s instead of every frame (OtherMods).
// 35. (1.5.5) The recipe list of a crafting window or workstation checks every recipe against the items on each change
//     (perks, crafting tiers, pouches, nearby containers): 115-145 ms at once in the workbench and the deconstructor.
//     When only the items changed (the same recipes) it is now checked over several frames, 3 ms each, and shown when
//     done (RecipeListSlices). Opening the window, a category or a search still rebuild it at once, as before.
// 36. (1.5.5) The mod's settings are also on a page in the game's Mods menu (Gears), kept in settings.ini
//     (SmorgasbordPerfFixes.Gears.dll, ModSettings.xml); new settings: hotkeys, cleanup_calm (item 2's calm moment).
// 37. (1.5.5) Item 21 also finds the entity lookups of other mods' patches on a package: Dismember Randomizer's hazmat tank
//     prefix on NetPackageParticleEffect looked up the zombie of every particle package, so a zombie still loading was
//     loaded on the spot (36 times in the log of 09.12, a ~100 ms frame each); that package now waits for it too.
// 38. (1.5.5) The compass asked the player's effects whether to show the time 3 times a frame (23 MB of garbage a minute):
//     kept for 0.25 s (CompassTimeValues). The CATUI compass and HUD bar values of 1.5.1 were never worked out again while
//     on screen (the postfix stamped the kept value anew): fixed (OtherMods).
// 39. (1.5.6) Item 35 also on opening a crafting window again, a category, a search: the list is put on screen at once
//     from each recipe's last check, then checked in slices (the workbench took 131-390 ms at once in the log of 11.12).
// 40. (1.5.6) The profiler (Ctrl+Shift+P) also times the game's own scripts that are in the scene and the OnOpen of every
//     window part: at the trader in the log of 11.12 the mods' code was 2.2 of 29 ms a frame, the rest was not named. Its
//     memory per call says when it is heap growth (this runtime): that counts other threads too, so one short call can show
//     much more than it makes (DotCrosshair's prefix: 0.2 to 64 KB a frame across runs of the same code).
// 41. (1.5.6) In a town under 50 FPS the sun's shadows end at 45 m, the near ones unchanged (TownShadows); back after
//     30 s at 58+ FPS there too, unless the FPS then falls again.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Threading;
using HarmonyLib;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;

public class PerfFixesMod : IModApi
{
    public const string Tag = "[PerfFixes] ";
    public const string Version = "1.5.6";
    public const string HarmonyId = "smorgasbord.perffixes";
    public static Harmony H;

    // 1.5.3: on-screen tips follow the game's language: Russian when the game is in Russian, English otherwise
    public static string Say(string english, string russian)
    {
        try
        {
            string lang = Localization.ActiveLanguage;
            if (lang != null && lang.Equals("russian", StringComparison.OrdinalIgnoreCase)) return russian;
        }
        catch (Exception) { }
        return english;
    }

    // our patches: the fixes, the measuring (Measure's three) and the profiler's
    public static bool Ours(string owner) { return owner != null && owner.StartsWith(HarmonyId, StringComparison.Ordinal); }

    public void InitMod(Mod _modInstance)
    {
        Log.Out(Tag + "loaded, version " + Version);
        CraftCache.MainThreadId = Thread.CurrentThread.ManagedThreadId;
        Alloc.Init();
        Measure.Load(_modInstance);
        var harmony = new Harmony(HarmonyId);
        H = harmony;
        // 1.5.5: fixes = off in settings.ini: only the measuring, the same as with the fixes, to compare the two
        bool fx = Measure.FixesOn;
        if (!fx) Log.Out(Tag + "fixes = off in settings.ini: NO FIX is put in, only the measuring runs (to compare with the fixes on)");
        if (fx) try
        {
            Type utils = AccessTools.TypeByName("SCore.Features.RemoteCrafting.Scripts.RemoteCraftingUtils");
            MethodInfo target = utils == null ? null : AccessTools.Method(utils, "GetTileEntities",
                new Type[] { typeof(EntityAlive), typeof(float), typeof(bool) });
            if (target == null)
                Log.Out(Tag + "SCore remote crafting not found, container cache off");
            else
            {
                harmony.Patch(target,
                    new HarmonyMethod(AccessTools.Method(typeof(CraftCache), "Prefix")),
                    new HarmonyMethod(AccessTools.Method(typeof(CraftCache), "Postfix")));
                Log.Out(Tag + "SCore remote crafting container cache on");
            }
        }
        catch (Exception e) { Log.Warning(Tag + "container cache not installed: " + e.Message); }
        if (fx) AllyLandClaims.Install(harmony);
        Probes.Install(harmony);
        FrameParts.Install(harmony);
        if (fx)
        {
            OtherMods.Install(harmony);
            InventoryFixes.Install(harmony);
            CharacterPreview.Install(harmony);
            SlotRedrawLoop.Install(harmony);
            CompassTimeValues.Install(harmony);
            SCoreFixes.Install(harmony);
            EntityWait.Install(harmony);
            ZombiePackPreload.Install();
            RunawayListFix.Install(harmony);
            NavClassThrottle.Install(harmony);
            EffectTargets.Install(harmony);
            TransformCheckOff.Install(harmony);
            TownShadows.Install(harmony);
            ModEvents.GameUpdate.RegisterHandler(TownShadows.OnGameUpdate);
            ModEvents.GameUpdate.RegisterHandler(DeadEntityRefs.OnGameUpdate);
            ModEvents.GameUpdate.RegisterHandler(TransformCheckOff.OnGameUpdate);
            ModEvents.GameUpdate.RegisterHandler(EffectTargets.OnGameUpdate);
        }
        ModEvents.GameUpdate.RegisterHandler(DeadEntityCensus.OnGameUpdate);
        if (fx)
        {
            ModEvents.GameUpdate.RegisterHandler(SCoreFixes.OnGameUpdate); // SCore zombie animator + Dismember fixes, first update
            ModEvents.GameUpdate.RegisterHandler(UnloadScheduler.OnGameUpdate);
        }
        ModEvents.GameUpdate.RegisterHandler(PerfMonitor.OnGameUpdate);
        ModEvents.GameUpdate.RegisterHandler(ModProfiler.OnGameUpdate);
        if (fx)
        {
            ModEvents.GameUpdate.RegisterHandler(PackwiselyThrottle.OnGameUpdate);
            ModEvents.GameUpdate.RegisterHandler(WeakTables.OnGameUpdate);
        }
        ModEvents.GameUpdate.RegisterHandler(SlowScripts.OnGameUpdate);
        if (fx) ModEvents.GameUpdate.RegisterHandler(InventoryFixes.OnGameUpdate);
        ModEvents.GameUpdate.RegisterHandler(Measure.OnGameUpdate);
    }
}

// 12. (1.4.9) Allocation counter for the measurements. On a runtime that counts the bytes each thread allocates
//     (GC.GetAllocatedBytesForCurrentThread) that count is used, exact and only this thread's. Otherwise the heap in use:
//     it grows when the GC hands out new memory and drops at a collection, so only its growth is counted (a lower
//     bound: garbage reused within already used blocks does not show). Every place that counts says which one it is.
public static class Alloc
{
    static Func<long> perThread;
    public static bool Exact { get { return perThread != null; } }
    public static string Kind { get { return perThread != null ? "allocated" : "heap growth"; } }
    static readonly object[] probe = new object[1];

    public static void Init()
    {
        try
        {
            MethodInfo m = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (m != null)
            {
                var f = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), m);
                long a = f();
                probe[0] = new byte[64 * 1024];
                long b = f();
                if (b - a >= 60 * 1024 && b - a < (1L << 30)) perThread = f;
            }
        }
        catch (Exception) { perThread = null; }
        probe[0] = null;
        string gc = "";
        try
        {
            gc = UnityEngine.Scripting.GarbageCollector.isIncremental
                ? "incremental, " + (UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds / 1000000.0).ToString("0.#") + " ms a frame"
                : "not incremental";
        }
        catch (Exception) { gc = "mode unknown"; }
        Log.Out(PerfFixesMod.Tag + "memory: GC " + gc + "; allocations counted "
            + (perThread != null ? "exactly per thread" : "as heap growth (this runtime does not count them per thread)"));
    }

    public static long Now() { return perThread != null ? perThread() : GC.GetTotalMemory(false); }

    public static long Since(long before) { long d = Now() - before; return d > 0 ? d : 0; }

    public static string Mb(double bytes) { return (bytes / (1024.0 * 1024.0)).ToString(bytes >= 10 * 1024 * 1024 ? "0" : "0.0"); }
}

// 15. (1.5.1) What the mod measures by itself while playing can be turned off, to see whether the measuring costs frame time:
//     the engine's frame steps, the UI windows, the game's update steps with the heavy UI/crafting code and the inventory
//     listeners, the slow script timing and the scene census. In settings.ini next to the DLL (read at start, and again as
//     soon as the file is saved, also while playing), with Ctrl+Shift+O in game (all of it at once, until the game is closed),
//     or with the console command "perffix measure on|off". What is turned off is taken out of the game: its patches are
//     removed (at the start of a frame, when no game code is running, at most 4 ms of that work a frame), not just muted. Only
//     the engine's step markers stay in Unity's frame, doing nothing (a few microseconds a frame), so that timing can come back
//     without changing Unity's frame while it runs. The minute line with FPS stays: it costs next to nothing and says what was
//     measured in that minute, so minutes with and without can be compared. The fixes do not depend on any of it.
public static class Measure
{
    const string Tag = PerfFixesMod.Tag;
    public const string ProbesId = PerfFixesMod.HarmonyId + ".probes";
    public const string UiId = PerfFixesMod.HarmonyId + ".ui";
    public const string ScriptsId = PerfFixesMod.HarmonyId + ".scripts";
    public static Harmony HProbes, HUi, HScripts;

    static bool all = true, engine = true, ui = true, probes = true, scripts = true, census = true;
    // 1.5.1: Torch's light list fix (the only change of 1.5.0 on the rendering side), so it can be tried with and without
    static bool torchFix = true;
    public static bool TorchFixOn { get { return torchFix; } }
    // 1.5.4: the game's TransformDebug kept (on) or taken out at start (off, the default); read at start only
    static bool gameTransformCheck;
    public static bool KeepGameTransformCheck { get { return gameTransformCheck; } }
    // 1.5.5: the asset cleanup's fallback to a calm moment in the world (UnloadScheduler), and the hotkeys Ctrl+Shift+O / P
    static bool calmCleanup = true, hotkeys = true, recipeSlices = true;
    public static bool CalmCleanupOn { get { return calmCleanup; } }
    public static bool HotkeysOn { get { return hotkeys; } }
    public static bool RecipeSlicesOn { get { return recipeSlices; } }
    // 1.5.6: the sun's shadows end at 45 m in a town while it costs frames (TownShadows)
    static bool townShadows = true;
    public static bool TownShadowsOn { get { return townShadows; } }
    // 1.5.5: fixes = off installs no fix at all, only the measuring, to compare the same measuring with and without them;
    // read at start only (the fixes are put in at start)
    static bool fixes = true, fixesAtStart = true;
    public static bool FixesOn { get { return fixesAtStart; } }
    // 1.5.5: the page in the in-game Mods menu (Gears, SmorgasbordPerfFixes.Gears.dll) shows these values and changes them
    // through SetFromMenu, which writes settings.ini: the file stays the one place they are kept. MenuRefresh is set by
    // that page; it is called when the file or a hotkey / console command changed something, to show it there too.
    public static Action MenuRefresh;
    public static bool EngineOn { get { return all && engine; } }
    public static bool UiOn { get { return all && ui; } }
    public static bool ProbesOn { get { return all && probes; } }
    public static bool ScriptsOn { get { return all && scripts; } }
    public static bool CensusOn { get { return all && census; } }
    static bool AnyOn { get { return all && (engine || ui || probes || scripts || census); } }
    static bool AllOn { get { return all && engine && ui && probes && scripts && census; } }

    static string file;
    static DateTime fileTime = DateTime.MinValue;
    static float nextCheck;
    static bool switchedThisMinute;
    static readonly char[] Comment = { ';', '#' };

    public static void Load(Mod mod)
    {
        HProbes = new Harmony(ProbesId);
        HUi = new Harmony(UiId);
        HScripts = new Harmony(ScriptsId);
        try { file = mod != null && !string.IsNullOrEmpty(mod.Path) ? System.IO.Path.Combine(mod.Path, "settings.ini") : null; }
        catch (Exception) { file = null; }
        bool read = file != null && System.IO.File.Exists(file) && ReadFile();
        fixesAtStart = fixes;
        if (read) Log.Out(Tag + "settings.ini: " + Describe());
        else Log.Out(Tag + "settings.ini not found next to the DLL: all measuring on");
        SlowScripts.SetOn(ScriptsOn);
    }

    // true when the file was read; the settings change only then
    static bool ReadFile()
    {
        bool a = true, e = true, u = true, p = true, s = true, c = true, tf = true, gtc = false, cc = true, hk = true, rs = true, fx = true, ts = true;
        DateTime t;
        try
        {
            t = System.IO.File.GetLastWriteTimeUtc(file);
            foreach (string raw in System.IO.File.ReadAllLines(file))
            {
                string line = raw;
                int cut = line.IndexOfAny(Comment);
                if (cut >= 0) line = line.Substring(0, cut);
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                string v = line.Substring(eq + 1).Trim().ToLowerInvariant();
                bool on;
                if (v == "on" || v == "true" || v == "1" || v == "yes") on = true;
                else if (v == "off" || v == "false" || v == "0" || v == "no") on = false;
                else { Log.Warning(Tag + "settings.ini: '" + raw.Trim() + "': the value must be on or off"); continue; }
                switch (k)
                {
                    case "measure": a = on; break;
                    case "engine_timing": e = on; break;
                    case "ui_timing": u = on; break;
                    case "game_steps": p = on; break;
                    case "slow_scripts": s = on; break;
                    case "census": c = on; break;
                    case "torch_fix": tf = on; break;
                    case "game_transform_check": gtc = on; break;
                    case "cleanup_calm": cc = on; break;
                    case "hotkeys": hk = on; break;
                    case "recipe_slices": rs = on; break;
                    case "town_shadows": ts = on; break;
                    case "fixes": fx = on; break;
                    default: Log.Warning(Tag + "settings.ini: unknown setting '" + k + "'"); break;
                }
            }
        }
        catch (Exception ex) { Log.Warning(Tag + "settings.ini could not be read (" + ex.Message + ")"); return false; }
        fileTime = t;
        all = a; engine = e; ui = u; probes = p; scripts = s; census = c; torchFix = tf; gameTransformCheck = gtc;
        calmCleanup = cc; hotkeys = hk; recipeSlices = rs; fixes = fx; townShadows = ts;
        return true;
    }

    public static string Describe()
    {
        return DescribeMeasuring() + (torchFix ? "" : "; Torch light list fix off") + (gameTransformCheck ? "; the game's transform check kept" : "")
            + (calmCleanup ? "" : "; asset cleanup only in the menu, on the map or in the background") + (hotkeys ? "" : "; hotkeys off") + (recipeSlices ? "" : "; recipe list rebuilt at once") + (townShadows ? "" : "; town shadows off")
            + (fixesAtStart ? (fixes ? "" : "; fixes = off takes effect at the next start") : "; NO FIXES (fixes = off): only the measuring runs, to compare" + (fixes ? "; on again at the next start" : ""));
    }

    // --- 1.5.5: the Mods menu page (Gears) --------------------------------------------------------------------------------
    public static bool Get(string key)
    {
        switch (key)
        {
            case "measure": return all;
            case "engine_timing": return engine;
            case "ui_timing": return ui;
            case "game_steps": return probes;
            case "slow_scripts": return scripts;
            case "census": return census;
            case "torch_fix": return torchFix;
            case "game_transform_check": return gameTransformCheck;
            case "cleanup_calm": return calmCleanup;
            case "hotkeys": return hotkeys;
            case "recipe_slices": return recipeSlices;
            case "town_shadows": return townShadows;
        }
        return false;
    }

    static bool SetValue(string key, bool on)
    {
        switch (key)
        {
            case "measure": all = on; return true;
            case "engine_timing": engine = on; return true;
            case "ui_timing": ui = on; return true;
            case "game_steps": probes = on; return true;
            case "slow_scripts": scripts = on; return true;
            case "census": census = on; return true;
            case "torch_fix": torchFix = on; return true;
            case "game_transform_check": gameTransformCheck = on; return true;
            case "cleanup_calm": calmCleanup = on; return true;
            case "hotkeys": hotkeys = on; return true;
            case "recipe_slices": recipeSlices = on; return true;
            case "town_shadows": townShadows = on; return true;
        }
        return false;
    }

    // a change made in the Mods menu: into settings.ini (its comments kept), then in effect at once, as a saved file is
    public static void SetFromMenu(string key, bool on)
    {
        try
        {
            if (Get(key) == on || !SetValue(key, on)) return;
            bool written = file != null && WriteKey(key, on);
            if (written) ReadFile();   // the file as written, and its time, so the watcher does not read it again
            Apply();
            Log.Out(Tag + "Mods menu: " + key + " = " + (on ? "on" : "off")
                + (written ? "" : " (settings.ini could not be written: until the game is closed)") + "; " + Describe());
        }
        catch (Exception e) { Log.Warning(Tag + "Mods menu setting " + key + ": " + e.Message); }
    }

    // the value of "key = ..." in settings.ini replaced in place, or the line added at the end
    static bool WriteKey(string key, bool on)
    {
        try
        {
            string text = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file, Encoding.UTF8) : "";
            string[] lines = text.Split('\n');
            string value = on ? "on" : "off";
            bool found = false;
            for (int i = 0; i < lines.Length && !found; i++)
            {
                string line = lines[i];
                int cut = line.IndexOfAny(Comment);
                string body = cut >= 0 ? line.Substring(0, cut) : line;
                int eq = body.IndexOf('=');
                if (eq <= 0 || body.Substring(0, eq).Trim().ToLowerInvariant() != key) continue;
                int start = eq + 1;
                while (start < body.Length && (body[start] == ' ' || body[start] == '\t')) start++;
                int end = start;
                while (end < body.Length && body[end] != ' ' && body[end] != '\t' && body[end] != '\r') end++;
                lines[i] = line.Substring(0, start) + value + line.Substring(end);
                found = true;
            }
            string result = string.Join("\n", lines);
            if (!found)
            {
                string nl = text.Contains("\r\n") ? "\r\n" : "\n";
                if (result.Length > 0 && !result.EndsWith("\n")) result += nl;
                result += key + " = " + value + nl;
            }
            System.IO.File.WriteAllText(file, result, new UTF8Encoding(false));
            return true;
        }
        catch (Exception e) { Log.Warning(Tag + "settings.ini could not be written (" + e.Message + ")"); return false; }
    }

    public static void MenuAttached(int count)
    {
        Log.Out(Tag + "settings page in the Mods menu (Gears): " + count + " settings, kept in settings.ini");
    }

    static void RefreshMenu()
    {
        Action a = MenuRefresh;
        if (a == null) return;
        try { a(); } catch (Exception e) { Log.Warning(Tag + "Mods menu page: " + e.Message); }
    }

    static string DescribeMeasuring()
    {
        if (!AnyOn) return "measuring off (the FPS line once a minute stays)";
        if (AllOn) return "measuring on (all of it)";
        var on = new List<string>();
        var off = new List<string>();
        (engine ? on : off).Add("engine steps");
        (ui ? on : off).Add("UI windows");
        (probes ? on : off).Add("game steps and UI code");
        (scripts ? on : off).Add("slow scripts");
        (census ? on : off).Add("census");
        return "measuring on: " + string.Join(", ", on.ToArray()) + "; off: " + string.Join(", ", off.ToArray());
    }

    // for the minute line: nothing while all of it is on and was not switched
    public static string MinuteText()
    {
        string s = "";
        if (!AnyOn) s = " | measuring off";
        else if (!AllOn)
        {
            var on = new List<string>();
            if (engine) on.Add("engine");
            if (ui) on.Add("ui");
            if (probes) on.Add("steps");
            if (scripts) on.Add("scripts");
            if (census) on.Add("census");
            s = " | measuring only " + string.Join(",", on.ToArray());
        }
        if (switchedThisMinute) s += (s.Length > 0 ? "" : " | measuring on") + " (switched this minute)";
        if (!torchFix) s += " | torch fix off";
        switchedThisMinute = false;
        return s;
    }

    static string TipText()
    {
        if (!AnyOn) return PerfFixesMod.Say("PerfFixes: measuring off (the FPS line in the log stays)",
            "PerfFixes: замеры выключены (строка FPS в логе остаётся)");
        if (AllOn) return PerfFixesMod.Say("PerfFixes: measuring on", "PerfFixes: замеры включены");
        return PerfFixesMod.Say("PerfFixes: measuring partly on (settings.ini)", "PerfFixes: замеры включены частично (settings.ini)");
    }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (GameManager.IsDedicatedServer) return;
        try
        {
            float now = Time.realtimeSinceStartup;
            if (file != null && now >= nextCheck)
            {
                nextCheck = now + 2f;
                DateTime t = System.IO.File.Exists(file) ? System.IO.File.GetLastWriteTimeUtc(file) : DateTime.MinValue;
                if (t != DateTime.MinValue && t != fileTime && ReadFile())
                {
                    Apply();
                    Log.Out(Tag + "settings.ini saved: " + Describe());
                    ModProfiler.Tip(TipText());
                    RefreshMenu();
                }
            }
            if (hotkeys && Input.GetKeyDown(KeyCode.O)
                && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
                Set(!AnyOn, "Ctrl+Shift+O");
        }
        catch (Exception e) { Log.Warning(Tag + "settings: " + e.Message); }
    }

    // the in-game switch: all of it on or off; with "on", the parts the file turned off one by one stay off
    public static string Set(bool on, string how)
    {
        all = on;
        if (on && !AnyOn) engine = ui = probes = scripts = census = true;
        Apply();
        string d = Describe();
        Log.Out(Tag + "measuring switched " + (on ? "on" : "off") + " with " + how + ": " + d);
        ModProfiler.Tip(TipText());
        RefreshMenu();
        return d;
    }

    static void Apply()
    {
        switchedThisMinute = true;
        FrameParts.SetTiming(EngineOn);
        SlowScripts.SetOn(ScriptsOn);
        Kick();
    }

    // --- the probe and UI timing patches, put in and taken out ---------------------------------------------------------------
    class Entry { public MethodBase M; public Harmony H; public HarmonyMethod Pre, Post, Trans; public int Group; public bool On; }
    const int GroupProbes = 0, GroupUi = 1, GroupTorch = 2;
    static readonly List<Entry> entries = new List<Entry>();
    static int cursor = -1, changes, errors;
    static float started;
    static string firstError;

    static bool Want(Entry e) { return e.Group == GroupUi ? UiOn : e.Group == GroupTorch ? torchFix : ProbesOn; }

    // by the installers while the game loads: patched at once if its part is on (an error goes to the caller, as before)
    public static void Add(MethodBase m, bool uiPart, HarmonyMethod pre, HarmonyMethod post, HarmonyMethod trans)
    {
        var e = new Entry { M = m, H = uiPart ? HUi : HProbes, Pre = pre, Post = post, Trans = trans, Group = uiPart ? GroupUi : GroupProbes };
        if (Want(e)) { e.H.Patch(m, pre, post, trans); e.On = true; }
        entries.Add(e);
    }

    // the Torch fix: patched (and checked) by its installer; it is the only patch of the fixes' own id on its method
    public static void AddTorch(MethodBase m, HarmonyMethod trans, bool patched)
    {
        entries.Add(new Entry { M = m, H = PerfFixesMod.H, Trans = trans, Group = GroupTorch, On = patched });
    }

    static void Kick()
    {
        if (entries.Count == 0) return;
        if (!FrameParts.LoopInstalled)
        {
            Log.Out(Tag + "measuring: the game step and UI timing follow the settings after a restart (no frame-start hook)");
            return;
        }
        if (cursor < 0) { changes = errors = 0; firstError = null; started = Time.realtimeSinceStartup; }
        cursor = 0;
    }

    // At the start of a frame (FrameParts' first step marker): no game code is running then, so no method is rebuilt in the
    // middle of a call of it (the game update probe would be, from a GameUpdate handler). At most 4 ms of this a frame.
    public static void Step()
    {
        if (cursor < 0) return;
        long start = Stopwatch.GetTimestamp();
        while (cursor < entries.Count && (Stopwatch.GetTimestamp() - start) * Probes.TickMs < 4.0)
        {
            Entry e = entries[cursor++];
            bool want = Want(e);
            if (want == e.On) continue;
            try
            {
                if (want) e.H.Patch(e.M, e.Pre, e.Post, e.Trans);
                else e.H.Unpatch(e.M, HarmonyPatchType.All, e.H.Id);
                e.On = want;
                changes++;
            }
            catch (Exception ex)
            {
                errors++;
                if (firstError == null) firstError = e.M.Name + ": " + ex.Message;
                if (want) e.On = false;
            }
        }
        if (cursor < entries.Count) return;
        cursor = -1;
        if (changes > 0 || errors > 0)
            Log.Out(Tag + "measuring: " + changes + " patched methods " + (ProbesOn || UiOn ? "changed" : "taken out") + " in "
                + (Time.realtimeSinceStartup - started).ToString("0.0") + " s" + (errors > 0 ? ", " + errors + " failed (" + firstError + ")" : ""));
    }
}

// 6. (1.4.4) SCore "craft from containers" with LandClaimContainersOnly on (the pack's setting) takes only boxes inside
//    "my" land claim, and asks the game's WorldBase.IsMyLandProtectedBlock, which counts the player's OWN claims only
//    (World.IsMyLandClaimInChunk is called with allies off). In a shared base only the one who placed the claim could
//    craft from its boxes, friends in the player list could not. Here that call, in SCore's two container searches,
//    also accepts a claim of an ally (WorldBase.GetLandClaimOwner == Ally).
public static class AllyLandClaims
{
    static MethodInfo target, replacement;
    static int replaced;

    public static void Install(Harmony harmony)
    {
        try
        {
            target = AccessTools.Method(typeof(WorldBase), "IsMyLandProtectedBlock", new Type[] { typeof(Vector3i), typeof(PersistentPlayerData) });
            replacement = AccessTools.Method(typeof(AllyLandClaims), "MineOrAlly");
            Type utils = AccessTools.TypeByName("SCore.Features.RemoteCrafting.Scripts.RemoteCraftingUtils");
            if (utils == null || target == null) { Log.Out(PerfFixesMod.Tag + "SCore remote crafting not found, ally land claims off"); return; }
            var tr = new HarmonyMethod(AccessTools.Method(typeof(AllyLandClaims), "Transpiler"));
            var methods = new MethodInfo[] {
                AccessTools.Method(utils, "GetTileEntities", new Type[] { typeof(EntityAlive), typeof(float), typeof(bool) }),
                AccessTools.Method(utils, "GetTileEntitiesNearBox") };
            foreach (MethodInfo m in methods)
                if (m != null) harmony.Patch(m, transpiler: tr);
            Log.Out(PerfFixesMod.Tag + "SCore craft from containers: allies' land claims count too (" + replaced + " checks)");
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "ally land claims not installed: " + e.Message); }
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        foreach (CodeInstruction ci in instructions)
        {
            if ((ci.opcode == System.Reflection.Emit.OpCodes.Callvirt || ci.opcode == System.Reflection.Emit.OpCodes.Call) && ci.Calls(target))
            {
                ci.opcode = System.Reflection.Emit.OpCodes.Call;
                ci.operand = replacement;
                replaced++;
            }
            yield return ci;
        }
    }

    public static bool MineOrAlly(WorldBase world, Vector3i pos, PersistentPlayerData ppd)
    {
        if (world.IsMyLandProtectedBlock(pos, ppd)) return true;
        if (ppd == null) return false;
        try { return world.GetLandClaimOwner(pos, ppd) == EnumLandClaimOwner.Ally; }
        catch (Exception) { return false; }
    }
}

// 5. (1.4.3) Packwisely: its scrap button postfix on XUiC_CraftingQueue.Update looks the button up in the UI tree
//    (several GetChildById searches), measures where to put it and checks the backpack for marked items, every frame,
//    even with no window open (0.5 ms/frame in the profiler). The button sits in the crafting/workbench window, so with
//    no window open nothing of it is on screen: there it runs 4 times a second. 1.4.5: with a window open 10 times a
//    second (0.3 ms/frame in the profiler while the backpack was open), and at once in the frame a window opens or closes.
//    It only places the button (once, the position stays) and greys it out when nothing is marked: 0.1 s is not visible.
public static class PackwiselyThrottle
{
    const float Interval = 0.25f;
    const float IntervalWindow = 0.1f;
    static bool tried, lastModal;
    static float nextRun;

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (tried) return;
        tried = true;   // first game frame: every mod is loaded by now
        if (PerfFixesMod.H != null)
        {
            PackwiselyPreview.Install(PerfFixesMod.H);
            PackwiselyPouches.Install(PerfFixesMod.H);
            PackwiselySettingsSync.Install(PerfFixesMod.H);
        }
        try
        {
            Type t = AccessTools.TypeByName("Packwisely.Harmony.AutoScrapCraftingQueueUpdatePatch");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "Postfix");
            if (m == null || PerfFixesMod.H == null) { Log.Out(PerfFixesMod.Tag + "Packwisely scrap button patch not found, throttle off"); return; }
            PerfFixesMod.H.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(PackwiselyThrottle), "Prefix")));
            Log.Out(PerfFixesMod.Tag + "Packwisely scrap button: updated 4 times a second with no window open, 10 with one");
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "Packwisely throttle not installed: " + e.Message); }
    }

    public static bool Prefix()
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null) return true;
            bool modal = gm.isAnyModalWindowOpen();
            float now = Time.realtimeSinceStartup;
            if (modal != lastModal)
            {
                lastModal = modal;
                nextRun = now + (modal ? IntervalWindow : Interval);
                return true;
            }
            if (now < nextRun) return false;
            nextRun = now + (modal ? IntervalWindow : Interval);
        }
        catch (Exception) { }
        return true;
    }
}

// 34. (1.5.5) Packwisely's Gears bridge (PackwiselyGearsBridge.OnGameUpdate) copies all of Packwisely's settings and status
//     lines into the Gears settings menu every 2 s, all game long, through reflection (each value and status looked up by
//     name each time): up to 13 ms at once and ~6 MB of garbage a minute in the log of 09.12 (the mod profiler). The menu
//     shows them only with ESC open, and opening it copies them at once (the bridge resets its own timer then, every 0.25 s
//     while open). Here, while the ESC menu stays closed, the copy runs every 30 s instead; with the menu open, and in the
//     frame it closes, the bridge runs as before.
public static class PackwiselySettingsSync
{
    const float ClosedEvery = 30f;
    static bool menuWas;
    static float nextClosed;
    static int ran;

    public static void Install(Harmony h)
    {
        try
        {
            Type t = AccessTools.TypeByName("Packwisely.GearsIntegration.PackwiselyGearsBridge");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "OnGameUpdate");
            if (m == null) { Log.Out(PerfFixesMod.Tag + "Packwisely settings bridge not found, its fix is off"); return; }
            h.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(PackwiselySettingsSync), "Prefix")));
            Log.Out(PerfFixesMod.Tag + "Packwisely settings copy to the Gears menu: every 30 s while the ESC menu is closed (was 2 s)");
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "Packwisely settings fix not installed: " + e.Message); }
    }

    public static bool Prefix()
    {
        try
        {
            bool open = XUi.InGameMenuOpen;
            if (open || menuWas) { menuWas = open; return true; }   // menu open, or the frame it closed: as before
            float now = Time.realtimeSinceStartup;
            if (now < nextClosed && nextClosed - now <= ClosedEvery) return false;
            nextClosed = now + ClosedEvery;
            ran++;
        }
        catch (Exception) { }
        return true;
    }

    public static string MinuteText()
    {
        if (ran == 0) return "";
        string s = "Packwisely settings copies with the menu closed " + ran + " (every 30 s, was 2 s)";
        ran = 0;
        return s;
    }
}

// 18. (1.5.3) Item slots redrawn on every frame (the game's own loop): XUiC_ItemStack.Update, when the slot is dirty, clears the
//     flag, calls updateLockTypeIcon and redraws all bindings. updateLockTypeIcon sets QuestLock for every slot holding an
//     item, and the QuestLock setter marks the slot dirty again whatever the value. So every slot with an item redrew all its
//     bindings (~36 with CATUI's slot template) on every frame: the toolbelt with no window open (~1 ms a frame, 5-8 MB of
//     garbage a minute), the backpack (1.8 ms), containers. Found by the helper session from the 1.4.9 log.
//     Here, when updateLockTypeIcon leaves the lock type as it was, the repeat redraw on the next frame is dropped, except
//     about 4 times a second per slot (spread over frames): tool wear and ammo do not tell the toolbelt, the repeat is what
//     showed them, so they still show within 0.25 s. A real change (item, lock, hover, window open) redraws at once as before.
public static class SlotRedrawLoop
{
    const string Tag = PerfFixesMod.Tag;
    const int Every = 15; // frames between the repeats that are kept (~4 a second at 60 FPS)
    static int skipped, kept;

    public static void Install(Harmony h)
    {
        try
        {
            MethodInfo m = AccessTools.Method(typeof(XUiC_ItemStack), "updateLockTypeIcon", Type.EmptyTypes);
            if (m == null || AccessTools.Field(typeof(XUiC_ItemStack), "stackLockType") == null)
            {
                Log.Out(Tag + "item slot lock icon check not found, its fix is off");
                return;
            }
            MethodInfo upd = AccessTools.Method(typeof(XUiC_ItemStack), "Update", new Type[] { typeof(float) });
            if (upd == null) { Log.Out(Tag + "item slot update not found, slot redraw loop fix is off"); return; }
            h.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(SlotRedrawLoop), "Prefix")),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(SlotRedrawLoop), "Postfix")));
            h.Patch(upd, prefix: new HarmonyMethod(AccessTools.Method(typeof(SlotRedrawLoop), "UpdatePrefix")));
            Log.Out(Tag + "item slots: a slot with an item is no longer redrawn on every frame (quest lock check), about 4 times a second");
        }
        catch (Exception e) { Log.Warning(Tag + "item slot redraw fix not installed: " + e.Message); }
    }

    // ~4 times a second per slot (spread by slot number): a slot with an item is redrawn as the loop used to do
    public static void UpdatePrefix(XUiC_ItemStack __instance)
    {
        if (__instance.IsDirty || (Time.frameCount + __instance.SlotNumber) % Every != 0) return;
        if (__instance.itemStack == null || __instance.itemStack.IsEmpty()) return;
        __instance.IsDirty = true;
        kept++;
    }

    public static void Prefix(XUiC_ItemStack __instance, out int __state)
    {
        __state = (__instance.IsDirty ? 0x100 : 0) | ((int)__instance.stackLockType & 0xFF);
    }

    public static void Postfix(XUiC_ItemStack __instance, int __state)
    {
        if ((__state & 0x100) != 0 || !__instance.IsDirty) return;
        if (((int)__instance.stackLockType & 0xFF) != (__state & 0xFF)) return; // a real lock change: redraw again
        __instance.IsDirty = false;
        skipped++;
    }

    public static string MinuteText()
    {
        if (skipped + kept == 0) return "";
        string s = "item slots with an item redrawn " + kept + "x on the 4-a-second timer instead of every frame (loop stopped " + skipped + "x)";
        skipped = kept = 0;
        return s;
    }
}

// 38. (1.5.5) The compass's "show the time" values (showtime, showtimecompass, showtimenocompass) ask the player's effects
//     for NoTimeDisplay (EffectManager.GetValue over all buffs, items, perks and challenges) each time: the compass refreshes
//     its values on every frame, and CATUI's day and time boxes use showtimecompass twice. In the 1.5.5 test that alone made
//     23 of the compass's 26 MB of garbage a minute (the new compass line's breakdown). That one effect value is kept for
//     0.25 s per player now; the sandbox's day time option and the compass switch are read every time, as before. Done in
//     the game's method itself (its call to GetValue is swapped), so every mod's patch on the compass values still runs.
public static class CompassTimeValues
{
    const string Tag = PerfFixesMod.Tag;
    const float Keep = 0.25f;
    static EntityAlive keptFor;
    static float keptAt = -1f, keptBase, kept;
    static int replaced, hits, worked;

    public static void Install(Harmony h)
    {
        try
        {
            MethodInfo m = AccessTools.Method(typeof(XUiC_CompassWindow), "GetBindingValueInternal");
            if (m == null || Original() == null) { Log.Out(Tag + "compass time values not found, that fix is off"); return; }
            h.Patch(m, transpiler: new HarmonyMethod(AccessTools.Method(typeof(CompassTimeValues), "Transpiler")));
            if (replaced == 0) Log.Out(Tag + "compass time values: the effect lookup is not in the method any more, that fix is off");
            else Log.Out(Tag + "compass: whether the time is shown (the player's effects) worked out 4 times a second, not "
                + replaced + " times a frame");
        }
        catch (Exception e) { Log.Warning(Tag + "compass time fix not installed: " + e.Message); }
    }

    static MethodInfo Original()
    {
        return AccessTools.Method(typeof(EffectManager), "GetValue", new Type[] { typeof(PassiveEffects), typeof(ItemValue),
            typeof(float), typeof(EntityAlive), typeof(Recipe), typeof(FastTags<TagGroup.Global>), typeof(bool), typeof(bool),
            typeof(bool), typeof(bool), typeof(bool), typeof(int), typeof(bool), typeof(bool) });
    }

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
    {
        MethodInfo from = Original(), to = AccessTools.Method(typeof(CompassTimeValues), "GetValue");
        int n = 0;
        foreach (CodeInstruction ci in code)
        {
            if (from != null && to != null && ci.Calls(from)) { ci.opcode = OpCodes.Call; ci.operand = to; n++; }
            yield return ci;
        }
        replaced = n;
    }

    // the same parameters as EffectManager.GetValue: only the NoTimeDisplay lookup on a player, with nothing else given, is kept
    public static float GetValue(PassiveEffects _passiveEffect, ItemValue _originalItemValue, float _originalValue, EntityAlive _entity,
        Recipe _recipe, FastTags<TagGroup.Global> tags, bool calcEquipment, bool calcHoldingItem, bool calcProgression, bool calcBuffs,
        bool calcChallenges, int craftingTier, bool useMods, bool _useDurability)
    {
        bool keepable = _passiveEffect == PassiveEffects.NoTimeDisplay && _entity != null && _originalItemValue == null
            && _recipe == null && calcEquipment && calcHoldingItem && calcProgression && calcBuffs && calcChallenges
            && craftingTier == 1 && useMods && !_useDurability;
        float now = Time.unscaledTime;
        if (keepable && ReferenceEquals(_entity, keptFor) && _originalValue == keptBase && now >= keptAt && now - keptAt < Keep)
        {
            hits++;
            return kept;
        }
        float v = EffectManager.GetValue(_passiveEffect, _originalItemValue, _originalValue, _entity, _recipe, tags, calcEquipment,
            calcHoldingItem, calcProgression, calcBuffs, calcChallenges, craftingTier, useMods, _useDurability);
        if (keepable)
        {
            keptFor = _entity;
            keptBase = _originalValue;
            keptAt = now;
            kept = v;
            worked++;
        }
        return v;
    }

    public static string MinuteText()
    {
        if (hits + worked == 0) return "";
        string s = "compass time shown: the player's effects asked " + worked + "x, kept " + hits + "x";
        hits = worked = 0;
        return s;
    }
}

// 19. (1.5.3) SCore's feature switches. SCore asks Configuration.CheckFeatureStatus / GetPropertyValue whether a feature is on
//     from many per-frame patches (zombie animators, player movement, camera, AI). Each call looks up the config block by name
//     and walks all the properties of its class with a culture-aware, case-blind string compare. The answers come from the
//     XML and do not change while a world is loaded, so they are kept: worked out once, then read from memory (main thread
//     only; dropped when the game reloads its blocks, e.g. joining another server). The variant that checks a player cvar
//     first is left alone.
//     Also SCore's prefix on AvatarZombieController.LateUpdate built two debug log strings per zombie per frame (boxing the
//     speeds) before asking whether that log is on (it is off): the same strafe fix runs here without the strings, and
//     SCore's own prefix still runs while its "EntitySpeedCheck" log is on.
public static class SCoreFixes
{
    const string Tag = PerfFixesMod.Tag;
    static Block[] blocks;
    static bool ready;
    static readonly Dictionary<string, Dictionary<string, bool>> status = new Dictionary<string, Dictionary<string, bool>>(StringComparer.Ordinal);
    static readonly Dictionary<string, bool> status1 = new Dictionary<string, bool>(StringComparer.Ordinal);
    static readonly Dictionary<string, Dictionary<string, string>> props = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
    static int hits, worked;

    static Func<string, string, bool, bool> checkFeature;
    static Func<AvatarZombieController, EntityAlive, bool> scoreZombiePrefix;
    static readonly int strafeHash = Animator.StringToHash("Strafe");
    static bool zombieLog;
    static int nextLogCheck, zombieCalls;
    static bool zombieTried;

    static Assembly SCore()
    {
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            if (a.GetName().Name == "SCore") return a;
        return null;
    }

    public static void Install(Harmony h)
    {
        try
        {
            Assembly asm = SCore();
            Type cfg = asm == null ? null : asm.GetType("Configuration");
            if (cfg == null) { Log.Out(Tag + "SCore settings not found, their cache is off"); return; }
            MethodInfo c2 = AccessTools.Method(cfg, "CheckFeatureStatus", new Type[] { typeof(string), typeof(string), typeof(bool) });
            MethodInfo c1 = AccessTools.Method(cfg, "CheckFeatureStatus", new Type[] { typeof(string) });
            MethodInfo gp = AccessTools.Method(cfg, "GetPropertyValue", new Type[] { typeof(string), typeof(string) });
            if (c2 == null || c1 == null || gp == null || c2.ReturnType != typeof(bool) || gp.ReturnType != typeof(string))
            {
                Log.Out(Tag + "SCore settings lookups have changed, their cache is off");
                return;
            }
            h.Patch(c2, prefix: new HarmonyMethod(AccessTools.Method(typeof(SCoreFixes), "Status2Prefix")),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(SCoreFixes), "Status2Postfix")));
            h.Patch(c1, prefix: new HarmonyMethod(AccessTools.Method(typeof(SCoreFixes), "Status1Prefix")),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(SCoreFixes), "Status1Postfix")));
            h.Patch(gp, prefix: new HarmonyMethod(AccessTools.Method(typeof(SCoreFixes), "PropPrefix")),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(SCoreFixes), "PropPostfix")));
            checkFeature = (Func<string, string, bool, bool>)Delegate.CreateDelegate(typeof(Func<string, string, bool, bool>), c2);
            Log.Out(Tag + "SCore settings: feature switches are worked out once per world, then read from memory");
        }
        catch (Exception e) { Log.Warning(Tag + "SCore settings cache not installed: " + e.Message); }
    }

    // once, on the first game update (SCore's own patches are in by then)
    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (zombieTried) return;
        zombieTried = true;
        Harmony h = PerfFixesMod.H;
        if (h == null) return;
        DismemberFixes.Install(h);
        ParkourFixes.Install(h);
        try
        {
            Assembly asm = SCore();
            Type t = asm == null ? null : asm.GetType("Harmony.Animation.Harmony_Animation+AvatarControllerLateUpdate");
            MethodInfo theirs = t == null ? null : AccessTools.Method(t, "Prefix");
            MethodInfo late = AccessTools.Method(typeof(AvatarZombieController), "LateUpdate", Type.EmptyTypes);
            if (theirs == null || late == null || theirs.ReturnType != typeof(bool)) { Log.Out(Tag + "SCore zombie animator prefix not found, left as it is"); return; }
            ParameterInfo[] ps = theirs.GetParameters();
            if (ps.Length != 2 || ps[0].ParameterType != typeof(AvatarZombieController) || ps[1].ParameterType != typeof(EntityAlive))
            {
                Log.Out(Tag + "SCore zombie animator prefix has changed, left as it is");
                return;
            }
            HarmonyLib.Patches info = Harmony.GetPatchInfo(late);
            bool found = false;
            if (info != null)
                foreach (HarmonyLib.Patch p in info.Prefixes)
                    if (p.PatchMethod == theirs) found = true;
            if (!found) { Log.Out(Tag + "SCore zombie animator prefix is not applied, left as it is"); return; }
            scoreZombiePrefix = (Func<AvatarZombieController, EntityAlive, bool>)Delegate.CreateDelegate(typeof(Func<AvatarZombieController, EntityAlive, bool>), theirs);
            h.Unpatch(late, theirs);
            h.Patch(late, prefix: new HarmonyMethod(AccessTools.Method(typeof(SCoreFixes), "ZombieLatePrefix")));
            Log.Out(Tag + "SCore zombie animator: strafe fix without the per-frame debug strings (its log is off)");
        }
        catch (Exception e) { Log.Warning(Tag + "SCore zombie animator fix not installed: " + e.Message); }
    }

    public static bool ZombieLatePrefix(AvatarZombieController __instance)
    {
        EntityAlive e = __instance.entity;
        if (e == null) return true;
        int f = Time.frameCount;
        if (f >= nextLogCheck)
        {
            nextLogCheck = f + 120;
            try { zombieLog = checkFeature != null && checkFeature("AdvancedTroubleshootingFeatures", "EntitySpeedCheck", false); }
            catch (Exception) { zombieLog = false; }
        }
        if (zombieLog && scoreZombiePrefix != null) return scoreZombiePrefix(__instance, e);
        zombieCalls++;
        float strafe = e.speedStrafe;
        if (e.IsFlyMode.Value || strafe >= 1234f) strafe = 0f;
        __instance.UpdateFloat(strafeHash, strafe, true);
        return true;
    }

    static bool Usable()
    {
        if (Thread.CurrentThread.ManagedThreadId != CraftCache.MainThreadId) return false;
        Block[] cur = Block.list;
        if (cur == null) { if (blocks != null) Drop(); return false; }
        if (!ReferenceEquals(cur, blocks)) { Drop(); blocks = cur; }
        if (!ready)
        {
            GameManager gm = GameManager.Instance;
            ready = gm != null && gm.World != null && Block.nameToBlock != null && Block.nameToBlock.ContainsKey("ConfigFeatureBlock");
        }
        return ready;
    }

    static void Drop()
    {
        status.Clear(); status1.Clear(); props.Clear();
        blocks = null;
        ready = false;
    }

    public static bool Status2Prefix(string strClass, string strFeature, bool checkCVarFirst, ref bool __result, out bool __state)
    {
        __state = false;
        if (checkCVarFirst || strClass == null || strFeature == null || !Usable()) return true;
        Dictionary<string, bool> d;
        bool v;
        if (status.TryGetValue(strClass, out d) && d.TryGetValue(strFeature, out v)) { __result = v; hits++; return false; }
        __state = true;
        return true;
    }

    public static void Status2Postfix(string strClass, string strFeature, bool __result, bool __state)
    {
        if (!__state) return;
        Dictionary<string, bool> d;
        if (!status.TryGetValue(strClass, out d)) { d = new Dictionary<string, bool>(StringComparer.Ordinal); status[strClass] = d; }
        d[strFeature] = __result;
        worked++;
    }

    public static bool Status1Prefix(string strFeature, ref bool __result, out bool __state)
    {
        __state = false;
        if (strFeature == null || !Usable()) return true;
        bool v;
        if (status1.TryGetValue(strFeature, out v)) { __result = v; hits++; return false; }
        __state = true;
        return true;
    }

    public static void Status1Postfix(string strFeature, bool __result, bool __state)
    {
        if (!__state) return;
        status1[strFeature] = __result;
        worked++;
    }

    public static bool PropPrefix(string strClass, string strFeature, ref string __result, out bool __state)
    {
        __state = false;
        if (strClass == null || strFeature == null || !Usable()) return true;
        Dictionary<string, string> d;
        string v;
        if (props.TryGetValue(strClass, out d) && d.TryGetValue(strFeature, out v)) { __result = v; hits++; return false; }
        __state = true;
        return true;
    }

    public static void PropPostfix(string strClass, string strFeature, string __result, bool __state)
    {
        if (!__state) return;
        Dictionary<string, string> d;
        if (!props.TryGetValue(strClass, out d)) { d = new Dictionary<string, string>(StringComparer.Ordinal); props[strClass] = d; }
        d[strFeature] = __result;
        worked++;
    }

    public static string MinuteText()
    {
        if (hits + worked + zombieCalls == 0) return "";
        string s = "SCore settings " + hits + " read from memory, " + worked + " worked out; zombie animator strafe fix "
            + zombieCalls + " calls without debug strings";
        hits = worked = zombieCalls = 0;
        return s;
    }
}

// 20. (1.5.3) Dismember Randomizer's per-zombie scripts (0.84-0.87 ms a frame with 15-19 zombies near, profiler of 1.4.9):
//     - ZombieEnvironmentalState.IsFullyFrozen is asked 3 times per zombie per frame (its own Update, and its patches on
//       EntityAlive.NotifyRootMotion and EntityHuman.MoveEntityHeaded). Before its last check it runs the expensive ones: a
//       buff search by name and 4-6 case-blind substring searches in the zombie's class name (radiated? bear?). Every branch
//       of it can only answer "yes" if the zombie is marked fully frozen or its freeze progress is at least 0.995. When neither
//       holds, "no" is answered here at once; otherwise the mod's own check runs as before.
//     - BurntZombieState.Update looks for 8 fire buffs by name every frame on every zombie. While a zombie is not burning and
//       shows nothing burnt, its update runs every 4th frame (spread over zombies); its state already moves only every
//       0.25 s, so a fire is noticed at most 3 frames later. As soon as anything burns it runs every frame again.
//     - (1.5.4) SpawnDismemberZombieCorpseRageV4.TryFindNearestDeadZombieEntity fills a static list with every entity near
//       the zombie and empties it only on the next search, so the entities of the last search stayed in memory after they
//       were removed (2 of 37 held zombies in a test). The list is emptied after each search too.
public static class DismemberFixes
{
    const string Tag = PerfFixesMod.Tag;
    static List<Entity> rageTmp;
    static Func<object, bool> fullyFrozen;
    static Func<object, float> freezeProgress;
    static Func<object, float> burnProgress, visualAmount, lastApplied, fireUntil;
    static int frozenFast, frozenFull, burntSkipped, burntRun;

    static Func<object, T> FieldGetter<T>(Type t, string name)
    {
        FieldInfo f = AccessTools.Field(t, name);
        if (f == null || f.FieldType != typeof(T) || f.IsStatic) return null;
        var dm = new DynamicMethod("pf_get_" + t.Name + "_" + name, typeof(T), new Type[] { typeof(object) }, typeof(DismemberFixes), true);
        ILGenerator il = dm.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Castclass, t);
        il.Emit(OpCodes.Ldfld, f);
        il.Emit(OpCodes.Ret);
        return (Func<object, T>)dm.CreateDelegate(typeof(Func<object, T>));
    }

    static Func<object, T> CallGetter<T>(Type t, MethodInfo m)
    {
        if (m == null || m.ReturnType != typeof(T) || m.IsStatic || m.GetParameters().Length != 0) return null;
        var dm = new DynamicMethod("pf_call_" + t.Name + "_" + m.Name, typeof(T), new Type[] { typeof(object) }, typeof(DismemberFixes), true);
        ILGenerator il = dm.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Castclass, t);
        il.Emit(OpCodes.Call, m);
        il.Emit(OpCodes.Ret);
        return (Func<object, T>)dm.CreateDelegate(typeof(Func<object, T>));
    }

    public static void Install(Harmony h)
    {
        Assembly asm = null;
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            if (a.GetName().Name == "DismemberArmsRandomizer") { asm = a; break; }
        if (asm == null) { Log.Out(Tag + "Dismember Randomizer not found, its zombie script fixes are off"); return; }
        try
        {
            Type env = asm.GetType("ZombieEnvironmentalState");
            MethodInfo frozenGet = env == null ? null : AccessTools.PropertyGetter(env, "IsFullyFrozen");
            fullyFrozen = env == null ? null : FieldGetter<bool>(env, "fullyFrozen");
            freezeProgress = env == null ? null : CallGetter<float>(env, AccessTools.Method(env, "GetVisualProgress", Type.EmptyTypes));
            if (frozenGet == null || fullyFrozen == null || freezeProgress == null)
                Log.Out(Tag + "Dismember freeze check has changed, its fix is off");
            else
            {
                h.Patch(frozenGet, prefix: new HarmonyMethod(AccessTools.Method(typeof(DismemberFixes), "FrozenPrefix")));
                Log.Out(Tag + "Dismember freeze check: \"not frozen\" answered at once when the zombie is not near frozen");
            }
        }
        catch (Exception e) { Log.Warning(Tag + "Dismember freeze check fix not installed: " + e.Message); }
        try
        {
            Type burnt = asm.GetType("BurntZombieState");
            MethodInfo upd = burnt == null ? null : AccessTools.Method(burnt, "Update", Type.EmptyTypes);
            if (burnt != null)
            {
                burnProgress = FieldGetter<float>(burnt, "burnProgress");
                visualAmount = FieldGetter<float>(burnt, "visualAmount");
                lastApplied = FieldGetter<float>(burnt, "lastAppliedVisual");
                fireUntil = FieldGetter<float>(burnt, "fireContactUntil");
            }
            if (upd == null || burnProgress == null || visualAmount == null || lastApplied == null || fireUntil == null)
                Log.Out(Tag + "Dismember burnt zombie script has changed, its fix is off");
            else
            {
                h.Patch(upd, prefix: new HarmonyMethod(AccessTools.Method(typeof(DismemberFixes), "BurntPrefix")));
                Log.Out(Tag + "Dismember burnt zombie script: every 4th frame while the zombie is not burning");
            }
        }
        catch (Exception e) { Log.Warning(Tag + "Dismember burnt zombie fix not installed: " + e.Message); }
        try
        {
            Type rage = asm.GetType("SpawnDismemberZombieCorpseRageV4");
            FieldInfo tmp = rage == null ? null : AccessTools.Field(rage, "_tmpEntities");
            MethodInfo find = rage == null ? null : AccessTools.Method(rage, "TryFindNearestDeadZombieEntity");
            rageTmp = tmp != null && tmp.IsStatic ? tmp.GetValue(null) as List<Entity> : null;
            if (rageTmp == null || find == null) Log.Out(Tag + "Dismember corpse rage search has changed, its fix is off");
            else
            {
                h.Patch(find, postfix: new HarmonyMethod(AccessTools.Method(typeof(DismemberFixes), "RageFindPostfix")));
                Log.Out(Tag + "Dismember corpse rage search: its entity list is emptied after each search (it kept removed zombies in memory)");
            }
        }
        catch (Exception e) { Log.Warning(Tag + "Dismember corpse rage search fix not installed: " + e.Message); }
    }

    public static void RageFindPostfix()
    {
        rageTmp.Clear();
    }

    public static bool FrozenPrefix(object __instance, ref bool __result)
    {
        try
        {
            if (fullyFrozen(__instance) || freezeProgress(__instance) >= 0.995f) { frozenFull++; return true; }
        }
        catch (Exception) { return true; }
        __result = false;
        frozenFast++;
        return false;
    }

    public static bool BurntPrefix(object __instance)
    {
        try
        {
            if (burnProgress(__instance) > 0f || visualAmount(__instance) > 0f || lastApplied(__instance) > 0f
                || fireUntil(__instance) > Time.time) { burntRun++; return true; }
            int id = ((UnityEngine.Object)__instance).GetInstanceID();
            if (((Time.frameCount + id) & 3) == 0) { burntRun++; return true; }
        }
        catch (Exception) { return true; }
        burntSkipped++;
        return false;
    }

    public static string MinuteText()
    {
        if (frozenFast + frozenFull + burntSkipped + burntRun == 0) return "";
        string s = "Dismember freeze checks " + frozenFast + " answered at once, " + frozenFull + " by the mod; burnt zombie updates "
            + burntRun + " run, " + burntSkipped + " skipped";
        frozenFast = frozenFull = burntSkipped = burntRun = 0;
        return s;
    }
}

// 21. (1.5.3) Zombies (and dropped backpacks) appearing near the player froze the game 0.1-2.9 s in ConnectionManager.Update.
//     A client creates an entity the server sent in the background (EntityAsyncManager), but network packages that come
//     right after it (buffs, cvars, held item, sleeper pose, damage, min events, ragdoll ...) look the entity up with
//     World.GetEntity, and looking up an entity that is still loading finishes it on the spot: "[EntityAsync] force
//     spawning pending entity" and "async WaitForComplete is not supported ... will be loaded again sync", so the prefab and
//     the zombie's asset bundle are loaded again synchronously. The game holds back only packages of the
//     NetPackageEntityTargeted kind until their entity is ready (and only by their main entity id). Now any package whose
//     ProcessPackage looks up an entity by one of its int fields (found once per package kind in its code) waits the same
//     way when that entity is still loading or already has packages waiting: it goes to the game's own per-entity queue
//     and is processed, in order, as soon as the entity is ready. Nothing changes when no entity is loading.
public static class EntityWait
{
    const string Tag = PerfFixesMod.Tag;
    static readonly Dictionary<Type, Func<NetPackage, int>[]> idsByType = new Dictionary<Type, Func<NetPackage, int>[]>();
    static readonly Func<NetPackage, int>[] none = new Func<NetPackage, int>[0];
    static readonly Dictionary<string, int> heldKinds = new Dictionary<string, int>();
    static readonly Dictionary<string, int> forcedBy = new Dictionary<string, int>();
    static Thread mainThread;
    static NetPackage heldPkg;
    static int heldId, held, forced;

    public static void Install(Harmony h)
    {
        try
        {
            Type[] args = new Type[] { typeof(World), typeof(GameManager) };
            MethodInfo sp = AccessTools.Method(typeof(NetPackage), "ShouldProcess", args);
            MethodInfo hs = AccessTools.Method(typeof(NetPackage), "HandleSkipped", args);
            MethodInfo tsp = AccessTools.Method(typeof(NetPackageEntityTargeted), "ShouldProcess", args);
            MethodInfo ths = AccessTools.Method(typeof(NetPackageEntityTargeted), "HandleSkipped", args);
            // diagnostics on the forced load itself (rare), not on EnsureEntity: every World.GetEntity calls that one
            MethodInfo ee = AccessTools.Method(typeof(EntityAsyncManager.EntityCreateHandle), "WaitForComplete", Type.EmptyTypes);
            FieldInfo map = AccessTools.Field(typeof(EntityAsyncManager), "requestIdMap");
            FieldInfo queues = AccessTools.Field(typeof(NetEntityPackageQueue), "entityPackageQueues");
            if (sp == null || hs == null || tsp == null || ths == null || ee == null || map == null || queues == null
                || tsp.DeclaringType != typeof(NetPackageEntityTargeted) || ths.DeclaringType != typeof(NetPackageEntityTargeted))
            {
                Log.Out(Tag + "network packages waiting for a loading entity not found, its fix is off");
                return;
            }
            mainThread = Thread.CurrentThread;
            var post = new HarmonyMethod(AccessTools.Method(typeof(EntityWait), "ShouldProcessPostfix"));
            var pre = new HarmonyMethod(AccessTools.Method(typeof(EntityWait), "HandleSkippedPrefix"));
            h.Patch(sp, postfix: post);
            h.Patch(tsp, postfix: post);
            h.Patch(hs, prefix: pre);
            h.Patch(ths, prefix: pre);
            h.Patch(ee, prefix: new HarmonyMethod(AccessTools.Method(typeof(EntityWait), "EnsurePrefix")));
            Log.Out(Tag + "network packages: a package about an entity that is still loading waits for it instead of loading it on the spot on");
        }
        catch (Exception e) { Log.Warning(Tag + "entity wait fix not installed: " + e.Message); }
    }

    // vanilla said "process now": hold it back if one of the entities it looks up is still loading or has packages waiting
    public static void ShouldProcessPostfix(NetPackage __instance, World _world, ref bool __result)
    {
        if (!__result || _world == null) return;
        EntityAsyncManager am = _world.entityAsyncManager;
        NetEntityPackageQueue q = _world.netEntityPackageQueue;
        if (am == null || q == null || (am.requestIdMap.Count == 0 && q.entityPackageQueues.Count == 0)) return;
        if (Thread.CurrentThread != mainThread) return;
        Func<NetPackage, int>[] ids = IdsOf(__instance.GetType());
        for (int i = 0; i < ids.Length; i++)
        {
            int id = ids[i](__instance);
            if (!am.IsEntityPending(id) && !q.HasPackagesForEntity(id)) continue;
            __result = false;
            heldPkg = __instance;
            heldId = id;
            held++;
            Count(heldKinds, __instance.ToString());
            return;
        }
    }

    // a package held back above goes to the queue of the entity it waits for (processed and freed there when it is ready)
    public static bool HandleSkippedPrefix(NetPackage __instance, World _world)
    {
        if (!ReferenceEquals(__instance, heldPkg)) return true;
        heldPkg = null;
        if (_world == null || _world.netEntityPackageQueue == null) return true;
        _world.netEntityPackageQueue.EnqueueNetPackageForEntity(heldId, __instance);
        return false;
    }

    // what is left: an entity still finished on the spot, and who asked for it (once per forced load, which costs 100+ ms anyway)
    public static void EnsurePrefix(EntityAsyncManager.EntityCreateHandle __instance)
    {
        if (__instance.IsCompleted || Thread.CurrentThread != mainThread) return;
        string by = Caller();
        if (by == null) return; // the game finishing all loads at once (leaving the world)
        forced++;
        Count(forcedBy, by);
    }

    static readonly List<string> viaMod = new List<string>();

    // console "perffix waits": every kind of network package is read now (in a game only when one comes while an entity
    // is loading, so a single player game never does); each one that waits is written to the log as it would be
    public static string ListAll()
    {
        int kinds = 0, waiting = 0;
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (a.IsDynamic) continue;
            Type[] ts;
            try { ts = a.GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types; } catch (Exception) { continue; }
            if (ts == null) continue;
            foreach (Type t in ts)
            {
                if (t == null || t.IsAbstract || t.IsGenericTypeDefinition || !typeof(NetPackage).IsAssignableFrom(t)) continue;
                kinds++;
                if (IdsOf(t).Length > 0) waiting++;
            }
        }
        return waiting + " of " + kinds + " kinds of network package wait for an entity that is still loading"
            + (viaMod.Count > 0 ? "; found in a mod's patch: " + string.Join(", ", viaMod.ToArray()) : "; none through a mod's patch")
            + " (the fields of each are in the log)";
    }

    static Func<NetPackage, int>[] IdsOf(Type t)
    {
        Func<NetPackage, int>[] r;
        if (idsByType.TryGetValue(t, out r)) return r;
        r = none;
        try
        {
            // a package kind with its own HandleSkipped would not reach our prefix and could be dropped: left alone
            MethodInfo hsk = AccessTools.Method(t, "HandleSkipped", new Type[] { typeof(World), typeof(GameManager) });
            if (hsk == null || (hsk.DeclaringType != typeof(NetPackage) && hsk.DeclaringType != typeof(NetPackageEntityTargeted)))
            {
                idsByType[t] = none;
                return none;
            }
            var fields = new List<FieldInfo>();
            MethodInfo pp = AccessTools.Method(t, "ProcessPackage", new Type[] { typeof(World), typeof(GameManager) });
            Scan(pp, t, fields, 0, false);
            // (1.5.5) other mods' prefixes and postfixes on it look entities up too, also through their own helpers that get
            // the package: Dismember Randomizer's hazmat tank prefix on NetPackageParticleEffect looks up the zombie of every
            // particle package, and a zombie still loading was loaded on the spot (36 times in the log of 09.12, ~100 ms each)
            int own = fields.Count;
            string by = null;
            Patches pi = pp != null ? Harmony.GetPatchInfo(pp) : null;
            if (pi != null)
            {
                var patches = new List<Patch>(pi.Prefixes);
                patches.AddRange(pi.Postfixes);
                foreach (Patch p in patches)
                {
                    if (PerfFixesMod.Ours(p.owner) || p.PatchMethod == null) continue;
                    int before = fields.Count;
                    Scan(p.PatchMethod, t, fields, 1, true);
                    if (fields.Count > before && by == null) by = p.PatchMethod.DeclaringType != null ? p.PatchMethod.DeclaringType.Name : p.owner;
                }
            }
            if (fields.Count > 0)
            {
                r = new Func<NetPackage, int>[fields.Count];
                var names = new StringBuilder();
                for (int i = 0; i < fields.Count; i++) { r[i] = Getter(fields[i]); names.Append(i > 0 ? ", " : "").Append(fields[i].Name); }
                Log.Out(Tag + "entity wait: " + t.Name + " waits while " + names + " is loading"
                    + (fields.Count > own ? " (looked up in " + by + ", a mod's patch on it)" : ""));
                if (fields.Count > own) viaMod.Add(t.Name + " (" + by + ")");
            }
        }
        catch (Exception e) { Log.Warning(Tag + "entity wait: could not read " + t.Name + ", it is processed as before: " + e.Message); r = none; }
        idsByType[t] = r;
        return r;
    }

    // int fields of the package passed to World.GetEntity, directly or through a local; base ProcessPackage calls are followed,
    // and in a mod's patch (helpers) also the mod's own methods that get the package
    static void Scan(MethodInfo m, Type t, List<FieldInfo> fields, int depth, bool helpers)
    {
        if (m == null || m.IsAbstract || depth > 3 || m.GetMethodBody() == null) return;
        List<CodeInstruction> code = PatchProcessor.GetOriginalInstructions(m);
        var inLocal = new Dictionary<int, FieldInfo>();
        for (int i = 0; i + 1 < code.Count; i++)
        {
            CodeInstruction c = code[i], n = code[i + 1];
            MethodInfo bm = c.opcode == OpCodes.Call ? c.operand as MethodInfo : null;
            if (bm != null && bm != m && bm.Name == "ProcessPackage" && bm.DeclaringType != null && bm.DeclaringType.IsAssignableFrom(t))
            {
                Scan(bm, t, fields, depth + 1, helpers);
                continue;
            }
            if (helpers && bm != null && bm != m && TakesPackage(bm, t))
            {
                Scan(bm, t, fields, depth + 1, true);
                continue;
            }
            FieldInfo f = c.opcode == OpCodes.Ldfld ? c.operand as FieldInfo : null;
            if (f != null && f.FieldType == typeof(int) && !f.IsStatic && f.DeclaringType.IsAssignableFrom(t))
            {
                if (IsLookup(n)) { if (!fields.Contains(f)) fields.Add(f); }
                else { int s = LocalIndex(n, true); if (s >= 0) inLocal[s] = f; }
            }
            else if (IsLookup(n))
            {
                FieldInfo lf;
                int l = LocalIndex(c, false);
                if (l >= 0 && inLocal.TryGetValue(l, out lf) && !fields.Contains(lf)) fields.Add(lf);
            }
        }
    }

    // a mod's own method that gets the package as a parameter (the game's methods are left as before)
    static bool TakesPackage(MethodInfo mi, Type t)
    {
        if (mi.DeclaringType == null || mi.DeclaringType.Assembly == typeof(NetPackage).Assembly) return false;
        foreach (ParameterInfo p in mi.GetParameters())
        {
            Type pt = p.ParameterType;
            if (pt != typeof(object) && typeof(NetPackage).IsAssignableFrom(pt) && pt.IsAssignableFrom(t)) return true;
        }
        return false;
    }

    static bool IsLookup(CodeInstruction c)
    {
        if (c.opcode != OpCodes.Call && c.opcode != OpCodes.Callvirt) return false;
        MethodInfo mi = c.operand as MethodInfo;
        if (mi == null || mi.Name != "GetEntity" || mi.DeclaringType == null || !typeof(WorldBase).IsAssignableFrom(mi.DeclaringType)) return false;
        ParameterInfo[] p = mi.GetParameters();
        return p.Length == 1 && p[0].ParameterType == typeof(int);
    }

    static int LocalIndex(CodeInstruction c, bool store)
    {
        OpCode o = c.opcode;
        if (store)
        {
            if (o == OpCodes.Stloc_0) return 0;
            if (o == OpCodes.Stloc_1) return 1;
            if (o == OpCodes.Stloc_2) return 2;
            if (o == OpCodes.Stloc_3) return 3;
            if (o != OpCodes.Stloc_S && o != OpCodes.Stloc) return -1;
        }
        else
        {
            if (o == OpCodes.Ldloc_0) return 0;
            if (o == OpCodes.Ldloc_1) return 1;
            if (o == OpCodes.Ldloc_2) return 2;
            if (o == OpCodes.Ldloc_3) return 3;
            if (o != OpCodes.Ldloc_S && o != OpCodes.Ldloc) return -1;
        }
        LocalVariableInfo lb = c.operand as LocalVariableInfo;   // LocalBuilder too
        if (lb != null) return lb.LocalIndex;
        if (c.operand is byte) return (byte)c.operand;
        if (c.operand is short) return (short)c.operand;
        if (c.operand is int) return (int)c.operand;
        return -1;
    }

    static Func<NetPackage, int> Getter(FieldInfo f)
    {
        var dm = new DynamicMethod("PerfFixes_id_" + f.Name, typeof(int), new Type[] { typeof(NetPackage) }, f.DeclaringType, true);
        ILGenerator il = dm.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Castclass, f.DeclaringType);
        il.Emit(OpCodes.Ldfld, f);
        il.Emit(OpCodes.Ret);
        return (Func<NetPackage, int>)dm.CreateDelegate(typeof(Func<NetPackage, int>));
    }

    // the first frame above the entity lookup (patched methods show as DMD<Type::Method>)
    static string Caller()
    {
        try
        {
            var st = new StackTrace(1, false);
            for (int i = 0; i < st.FrameCount && i < 16; i++)
            {
                MethodBase mb = st.GetFrame(i).GetMethod();
                if (mb == null) continue;
                Type dt = mb.DeclaringType;
                string n = mb.Name;
                if (n.Contains("CompletePendingCreateTasks")) return null;
                if (dt == typeof(EntityWait) || dt == typeof(EntityAsyncManager) || dt == typeof(EntityAsyncManager.EntityCreateHandle)
                    || dt == typeof(World) || n.Contains("EnsureEntity") || n.Contains("GetEntity") || n.Contains("WaitForComplete")) continue;
                return dt != null ? dt.Name + "." + n : n;
            }
        }
        catch { }
        return "?";
    }

    static void Count(Dictionary<string, int> d, string key)
    {
        int v;
        d.TryGetValue(key, out v);
        d[key] = v + 1;
    }

    static string Top(Dictionary<string, int> d, int n)
    {
        if (d.Count == 0) return "";
        var sb = new StringBuilder(" (");
        var used = new HashSet<string>();
        for (int k = 0; k < n && k < d.Count; k++)
        {
            string best = null;
            int bv = -1;
            foreach (KeyValuePair<string, int> kv in d)
                if (kv.Value > bv && !used.Contains(kv.Key)) { best = kv.Key; bv = kv.Value; }
            used.Add(best);
            if (k > 0) sb.Append(", ");
            sb.Append(best).Append(' ').Append(bv);
        }
        if (d.Count > n) sb.Append(", ...");
        return sb.Append(')').ToString();
    }

    public static string MinuteText()
    {
        if (held == 0 && forced == 0) return "";
        string s = "entity spawns: " + held + " network packages waited for their entity" + Top(heldKinds, 3);
        if (forced > 0) s += "; entities still loaded on the spot " + forced + "x, asked by" + Top(forcedBy, 3);
        held = forced = 0;
        heldKinds.Clear();
        forcedBy.Clear();
        return s;
    }
}

// 22. (1.5.3) Parkour Overhaul works out the player's Mobility (EffectManager.GetValue: every buff, worn item, perk and mod
//     of the player) on every physics step, before it even looks at what the player is doing (~80 us a step, 0.1-0.15 ms a
//     frame in the profiler). Mobility changes with armor weight and buffs; here it is worked out at most 4 times a second
//     and the last value is used in between (wall run speed, vault speed, slide length follow within 0.25 s).
public static class ParkourFixes
{
    const string Tag = PerfFixesMod.Tag;
    const float Every = 0.25f;
    static EntityAlive lastEntity;
    static float lastValue, nextTime;
    static int replaced, worked, kept;

    public static void Install(Harmony h)
    {
        try
        {
            Type t = AccessTools.TypeByName("ParkourOverhaul.ParkourController");
            MethodInfo tick = t == null ? null : AccessTools.Method(t, "FixedTick");
            if (tick == null) { Log.Out(Tag + "Parkour Overhaul not found, its mobility fix is off"); return; }
            replaced = 0;
            h.Patch(tick, transpiler: new HarmonyMethod(AccessTools.Method(typeof(ParkourFixes), "Transpiler")));
            if (replaced != 1)
            {
                h.Unpatch(tick, HarmonyPatchType.Transpiler, PerfFixesMod.HarmonyId);
                Log.Out(Tag + "Parkour Overhaul's tick has changed (" + replaced + " mobility lookups), its fix is off");
                return;
            }
            Log.Out(Tag + "Parkour Overhaul: the player's mobility is worked out 4 times a second, not on every physics step");
        }
        catch (Exception e) { Log.Warning(Tag + "Parkour mobility fix not installed: " + e.Message); }
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        Type[] sig = new Type[] { typeof(PassiveEffects), typeof(ItemValue), typeof(float), typeof(EntityAlive), typeof(Recipe),
            typeof(FastTags<TagGroup.Global>), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(int), typeof(bool), typeof(bool) };
        MethodInfo gv = AccessTools.Method(typeof(EffectManager), "GetValue", sig);
        MethodInfo ours = AccessTools.Method(typeof(ParkourFixes), "Mobility", sig);
        var list = new List<CodeInstruction>(instructions);
        int n = 0;
        foreach (CodeInstruction c in list)
            if ((c.opcode == OpCodes.Call || c.opcode == OpCodes.Callvirt) && Equals(c.operand, gv)) n++;
        replaced = n;
        if (n != 1 || gv == null || ours == null) return list;
        foreach (CodeInstruction c in list)
            if ((c.opcode == OpCodes.Call || c.opcode == OpCodes.Callvirt) && Equals(c.operand, gv)) { c.opcode = OpCodes.Call; c.operand = ours; }
        return list;
    }

    // same parameters as EffectManager.GetValue; only the Mobility lookup of one entity is kept, anything else goes through
    public static float Mobility(PassiveEffects _passiveEffect, ItemValue _originalItemValue, float _originalValue, EntityAlive _entity,
        Recipe _recipe, FastTags<TagGroup.Global> tags, bool calcEquipment, bool calcHoldingItem, bool calcProgression, bool calcBuffs,
        bool calcChallenges, int craftingTier, bool useMods, bool _useDurability)
    {
        float now = Time.time;
        if (_passiveEffect == PassiveEffects.Mobility && _originalItemValue == null && _recipe == null
            && ReferenceEquals(_entity, lastEntity) && _entity != null && now < nextTime && now >= nextTime - Every - 1f)
        {
            kept++;
            return lastValue;
        }
        float v = EffectManager.GetValue(_passiveEffect, _originalItemValue, _originalValue, _entity, _recipe, tags, calcEquipment,
            calcHoldingItem, calcProgression, calcBuffs, calcChallenges, craftingTier, useMods, _useDurability);
        if (_passiveEffect == PassiveEffects.Mobility && _originalItemValue == null && _recipe == null)
        {
            lastEntity = _entity;
            lastValue = v;
            nextTime = now + Every;
            worked++;
        }
        return v;
    }

    public static string MinuteText()
    {
        if (worked + kept == 0) return "";
        string s = "Parkour mobility " + worked + " worked out, " + kept + " kept";
        worked = kept = 0;
        return s;
    }
}

// 23. (1.5.3) Elisk's Zombie Pack: the first Charger, Mole, Riot Cop and Hush of a game froze it for 0.24-1.7 s each. The pack
//     loads a special zombie's body (meshes, 4 textures, material from a 6-28 MB bundle) and clips synchronously in the
//     model swap of the first one that appears (EModelBase.SwitchModelAndView postfix), and the Charger also hooks
//     Dismember Randomizer and looks for ZombieAIOverhaul then (a miss in AccessTools.TypeByName goes through every type
//     of every loaded assembly). Logs of 08.12: host 17:36:01 Hush 244 ms, 17:37:55 Mole 1033 ms, 17:44:07 Riot 903 ms,
//     17:56:14 Charger 1060 ms; player 19:16:10 Charger 1636 ms, 19:53:39 Charger 1729 ms, 19:59:57 Riot 1404 ms.
//     The pack's own one-time loaders are called here at the end of StartGame (still the loading screen), for each
//     special zombie the pack itself started and whose spawning is on. They are the same calls the first zombie makes, and
//     each runs once (its own "tried" flag), so the first zombie finds everything ready. Nothing is loaded that its first
//     appearance would not load anyway; the pack keeps these assets for the whole game once loaded either way.
public static class ZombiePackPreload
{
    const string Tag = PerfFixesMod.Tag;
    static bool done;

    public static void Install()
    {
        try
        {
            ModEvents.GameStartDone.RegisterHandler(OnGameStartDone);
            Log.Out(Tag + "Elisk's Zombie Pack: special zombies' bodies and clips are loaded on the loading screen, not when the first one appears on");
        }
        catch (Exception e) { Log.Warning(Tag + "zombie pack preload not installed: " + e.Message); }
    }

    public static void OnGameStartDone(ref ModEvents.SGameStartDoneData _data)
    {
        if (done || GameManager.IsDedicatedServer) return;
        done = true;
        try
        {
            Assembly a = null;
            foreach (Assembly x in AppDomain.CurrentDomain.GetAssemblies())
                if (x.GetName().Name == "ElisksZombiePack") { a = x; break; }
            if (a == null) { Log.Out(Tag + "Elisk's Zombie Pack not found, its preload is off"); return; }
            string pack = StaticString(a, "ElisksZombiePack.Pack", "ModName");
            MethodInfo spawnOn = AccessTools.Method(a.GetType("ElisksZombiePack.PackSettings"), "Switch", new Type[] { typeof(string), typeof(bool) });
            var sb = new StringBuilder();
            long t0 = Stopwatch.GetTimestamp();
            Run(a, pack, spawnOn, "charger", "ChargerZombie.ChargerZombieModApi", sb,
                "ChargerZombie.ChargerZaio", "Ensure", "ChargerZombie.ChargerDismemberRandomizer", "Ensure",
                "ChargerZombie.ChargerAssets", "EnsureLoaded", "ChargerZombie.ChargerAnims", "EnsureLoaded");
            Run(a, pack, spawnOn, "mole", "MoleZombie.MoleZombieModApi", sb,
                "MoleZombie.MoleAssets", "EnsureLoaded", "MoleZombie.MoleAnims", "EnsureLoaded");
            Run(a, pack, spawnOn, "riot", "RiotZombie.RiotZombieModApi", sb, "RiotZombie.RiotAssets", "EnsureLoaded");
            Run(a, pack, spawnOn, "hush", "TheHush.TheHushModApi", sb, "TheHush.HushAssets", "EnsureLoaded");
            Log.Out(Tag + "Elisk's Zombie Pack: loaded ahead in " + Math.Round((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency)
                + " ms on the loading screen (" + (sb.Length > 0 ? sb.ToString() : "nothing to load") + ")");
        }
        catch (Exception e) { Log.Warning(Tag + "zombie pack preload failed, the first special zombies load as before: " + e.Message); }
    }

    // one special zombie: only if the pack started it (not an old separate mod) and its spawning is on; its loaders in order
    static void Run(Assembly a, string pack, MethodInfo spawnOn, string zombie, string modApi, StringBuilder sb, params string[] typeAndMethod)
    {
        if (sb.Length > 0) sb.Append(", ");
        sb.Append(zombie).Append(' ');
        try
        {
            if (pack == null || StaticString(a, modApi, "ModName") != pack) { sb.Append("not started by the pack"); return; }
            if (spawnOn != null && !(bool)spawnOn.Invoke(null, new object[] { zombie + "Spawn", true })) { sb.Append("spawning off"); return; }
            long t0 = Stopwatch.GetTimestamp();
            int calls = 0;
            for (int i = 0; i + 1 < typeAndMethod.Length; i += 2)
            {
                Type t = a.GetType(typeAndMethod[i]);
                MethodInfo m = t != null ? AccessTools.Method(t, typeAndMethod[i + 1], Type.EmptyTypes) : null;
                if (m == null || !m.IsStatic) continue;
                m.Invoke(null, null);
                calls++;
            }
            sb.Append(Math.Round((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency)).Append(" ms");
            if (calls * 2 < typeAndMethod.Length) sb.Append(" (").Append(calls).Append(" of ").Append(typeAndMethod.Length / 2).Append(" loaders found)");
        }
        catch (Exception e) { sb.Append("failed: ").Append((e.InnerException ?? e).Message); }
    }

    static string StaticString(Assembly a, string type, string field)
    {
        Type t = a.GetType(type);
        FieldInfo f = t != null ? AccessTools.Field(t, field) : null;
        return f != null && f.IsStatic ? f.GetValue(null) as string : null;
    }
}

// 27. (1.5.3) The game's own run-away check of timid animals (stags, rabbits, chickens, pigs: EAIRunawayFromEntity.FindEnemy)
//     adds every non-timid entity within ~30 m (players, zombies, other animals) to one list shared by all of them, and
//     never empties it: World.GetEntitiesAround only adds. Where the AI runs (the host, single player) that list grew all
//     game long, each check walked all of it (a little longer every time), and it kept every zombie and player that was
//     ever near a timid animal in memory. The list is used only inside that check; it is emptied before and after it now.
public static class RunawayListFix
{
    const string Tag = PerfFixesMod.Tag;
    static long dropped;
    static int checks;

    public static void Install(Harmony h)
    {
        try
        {
            MethodInfo m = AccessTools.Method(typeof(EAIRunawayFromEntity), "FindEnemy");
            if (m == null) { Log.Out(Tag + "timid animals' run-away check not found, its fix is off"); return; }
            h.Patch(m, prefix: new HarmonyMethod(typeof(RunawayListFix), "Prefix"), postfix: new HarmonyMethod(typeof(RunawayListFix), "Postfix"));
            Log.Out(Tag + "timid animals: their run-away check empties its shared list of nearby entities (the game never did, it grew all game)");
        }
        catch (Exception e) { Log.Warning(Tag + "timid animals' run-away fix not installed: " + e.Message); }
    }

    public static void Prefix()
    {
        List<Entity> l = EAIRunawayFromEntity.entityList;
        if (l != null && l.Count > 0) { dropped += l.Count; l.Clear(); }
    }

    public static void Postfix()
    {
        List<Entity> l = EAIRunawayFromEntity.entityList;
        if (l == null) return;
        checks++;
        dropped += l.Count;
        l.Clear();
    }

    public static string MinuteText()
    {
        if (checks == 0) return "";
        string s = "timid animals' run-away checks " + checks + ", " + dropped + " entries let go (the game kept them all)";
        checks = 0;
        dropped = 0;
        return s;
    }
}

// 26. (1.5.3) Where removed zombies stay in memory. The game counts its entity objects until each one is finalized
//     (Entity.InstanceCount): in the 1.4.9 log that count grew to 562 with ~9 in the world. Every 5 minutes, when 40 or more
//     removed entities are still in memory (and the scene census is on), the static fields of the game and of every mod
//     are followed a few steps down, at most ~1 ms a frame, and one log line tells which of them lead to destroyed entities.
//     It only reads. Live game objects are looked into only when a static field holds them directly (singletons). Mod
//     types with their own static constructor are left out, so reading a field never runs a mod's start-up code early.
//     The console command "perffix deadrefs" starts a walk at once.
//     1.5.4: that count also holds entities that are only waiting for the garbage collector (the 1.5.3 test: 18 "in memory",
//     the walk found none). Every removed entity is now followed with a weak reference (World.EntityUnloadedDelegates, no
//     patch); one that is still reachable after two collections is really held. The minute line names them by class; the
//     walk runs when 10+ are held, looks for exactly those and stops once all are found. One static field is read for at
//     most 40 000 objects (the 1.5.3 walk hit the 300 000 object limit with half the fields left), the biggest are named.
public static class DeadEntityCensus
{
    const string Tag = PerfFixesMod.Tag;
    const float Every = 300f;
    const int MinHeld = 10;
    const double BudgetMs = 1.0;
    const int MaxDepth = 8;
    const int MaxItems = 4096;
    const int MaxVisited = 600000;
    const int MaxVisitedByHand = 1500000;   // console runs: the live scripts too
    const int MaxPerRoot = 40000;
    const int MaxGone = 4096;
    const float PruneEvery = 30f;
    const int SegElem = 0, SegKey = 1, SegValue = 2, SegWeakValue = 3;

    struct Work { public object Obj; public int Node; public int Depth; }

    // removed entities, followed without holding them
    struct Gone { public WeakReference Ref; public float At; public string Name; }
    static readonly List<Gone> gone = new List<Gone>();
    static World hooked;
    static float nextPrune;

    sealed class RefEq : IEqualityComparer<object>
    {
        public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
        public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
    }

    // roots: every static field worth reading, found once per game, a few types a frame. 1.5.4: the mods' fields are walked
    // first, then (console runs only) the live scripts in the scene, then the game's fields (its item/block/shape/event data
    // is huge: the 1.5.4 test hit the object limit there and never reached the mods)
    static readonly List<FieldInfo> roots = new List<FieldInfo>();
    static readonly List<int> rootSeg = new List<int>();
    static readonly List<bool> rootIsGame = new List<bool>();
    static readonly List<int> order = new List<int>();
    static int modRoots;
    static readonly List<object> liveRoots = new List<object>();
    static readonly List<int> liveSeg = new List<int>();
    static readonly List<int> liveDepth = new List<int>();   // where a live root starts: 0, or near the depth limit (shallow)
    static readonly Dictionary<Assembly, bool> asmIsMod = new Dictionary<Assembly, bool>();
    static readonly Dictionary<Type, int> liveTypeSeg = new Dictionary<Type, int>();
    static readonly Dictionary<Assembly, string> asmMod = new Dictionary<Assembly, string>();
    static List<Assembly> asms;
    static int asmCursor = -1, typeCursor;
    static Type[] curTypes;
    static string curMod;
    static bool rootsReady, curIsGame;

    // path segments and path nodes (parent + segment), shared by everything reached the same way
    static readonly List<string> segText = new List<string> { "[]", "{key}", "[value]", "[weak value of a live key]" };
    static readonly Dictionary<FieldInfo, int> fieldSeg = new Dictionary<FieldInfo, int>();
    static readonly Dictionary<MethodInfo, int> methodSeg = new Dictionary<MethodInfo, int>();
    static readonly Dictionary<long, int> nodeOf = new Dictionary<long, int>();
    static readonly List<int> nodeParent = new List<int>();
    static readonly List<int> nodeSegs = new List<int>();

    static readonly Dictionary<Type, FieldInfo[]> fieldCache = new Dictionary<Type, FieldInfo[]>();
    static readonly Dictionary<Type, bool> boringCache = new Dictionary<Type, bool>();
    static readonly Dictionary<Type, int> collCache = new Dictionary<Type, int>();
    // game data that cannot lead to a removed entity; 1.5.4: matched on the base classes too (ItemClassBlock, BlockLoot...)
    static readonly HashSet<string> skipNames = new HashSet<string> {
        "Chunk", "ChunkCluster", "ChunkCacheNeighborChunks", "Block", "ItemClass", "ItemValue", "Recipe", "EntityClass",
        "BiomeDefinition", "Prefab", "PrefabInstance", "Localization", "DynamicMeshItem", "DynamicMeshRegion",
        "BlockShape", "MeshData", "TileEntityCompositeData", "GameEventActionSequence" };
    static readonly Dictionary<Type, bool> skipCache = new Dictionary<Type, bool>();

    // one walk
    static readonly Stack<Work> stack = new Stack<Work>();
    // object -> the shallowest depth it was looked into at: reached again higher up, it is looked into again (1.5.4: a plain
    // "seen" set let an object first met at the depth limit hide everything below it from every later, shorter path)
    static Dictionary<object, int> visited;
    static readonly Dictionary<int, int> deadAt = new Dictionary<int, int>();
    static readonly Dictionary<int, int> deadCompAt = new Dictionary<int, int>();
    static readonly Dictionary<int, int> heldAt = new Dictionary<int, int>();
    static HashSet<object> targets, found;
    static readonly List<KeyValuePair<int, int>> bigRoots = new List<KeyValuePair<int, int>>();   // root segment, objects
    static bool running, forced, curCut, liveWalk;
    static int rootCursor, deadTotal, deadComps, frames, objects, startLeft, startLive, startHeld, curRoot, curRootObjects, cutRoots;
    static int targetsDestroyed, liveEntities, liveScripts, shallowScripts, inChunks, inChunksDestroyed, flagChunk, flagMarked;
    static string targetsLiveText = "";
    static long ticks;
    static float next = -1f;

    public static void Force() { forced = true; }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        try
        {
            GameManager gm = GameManager.Instance;
            World world = gm == null ? null : gm.World;
            if (world == null || world.Entities == null) { if (running) Abort(); next = -1f; return; }
            if (!ReferenceEquals(hooked, world)) Hook(world);
            float now = Time.realtimeSinceStartup;
            if (now >= nextPrune) { nextPrune = now + PruneEvery; Prune(); CheckSentinel(); }
            if (next < 0f) next = now + Every;
            if (!running)
            {
                if (!forced && now < next) return;
                next = now + Every;
                int live = world.Entities.Count;
                int left = Entity.InstanceCount - live;
                if (!forced && (!Measure.CensusOn || HeldCount() < MinHeld)) return;
                bool byHand = forced;
                forced = false;
                Begin(left, live, byHand);
            }
            Step();
        }
        catch (Exception e)
        {
            Abort();
            next = Time.realtimeSinceStartup + Every;
            Log.Warning(Tag + "dead entity walk: " + e.Message);
        }
    }

    static void Hook(World w)
    {
        hooked = w;
        gone.Clear();
        w.EntityUnloadedDelegates += OnUnloaded;
    }

    static void OnUnloaded(Entity e, EnumRemoveEntityReason reason)
    {
        try
        {
            if (ReferenceEquals(e, null)) return;
            if (gone.Count >= MaxGone) gone.RemoveRange(0, MaxGone / 4);
            EntityClass ec;
            string name = EntityClass.list.TryGetValue(e.entityClass, out ec) && ec != null && ec.entityClassName != null
                ? ec.entityClassName : e.GetType().Name;
            gone.Add(new Gone { Ref = new WeakReference(e), At = Time.realtimeSinceStartup, Name = name });
        }
        catch (Exception) { }
    }

    // drop the ones the collector took
    static void Prune()
    {
        int w = 0;
        for (int i = 0; i < gone.Count; i++)
        {
            Gone g = gone[i];
            if (g.Ref == null || !g.Ref.IsAlive) continue;
            gone[w++] = g;
        }
        if (w < gone.Count) gone.RemoveRange(w, gone.Count - w);
    }

    // 1.5.4 (second test): the game's collector (Boehm, incremental) is generational. Most of its collections free only
    // objects that never lived through one; an object that did (a zombie that walked around for minutes) is freed by the next
    // full collection only, which comes every ~20 collections or with the game's asset cleanup. Until then a removed zombie
    // stays in memory although nothing holds it: "still there after two collections" counted those too (24 - 69 in the
    // tests; two forced full collections left 1 - 4). A sentinel tells when a full collection has run: an object kept until a
    // collection has seen it, then let go. Its weak reference reads null only after a full collection, so an entity removed
    // before the sentinel was let go and still there after that is really held.
    static object sentinel;
    static int sentinelGc;
    static WeakReference sentinelWeak;
    static float sentinelDropAt, fullGcAfter = -1f, fullGcSeenAt = -1f;
    static int fullGcs;

    static void CheckSentinel()
    {
        int gc = GC.CollectionCount(0);
        if (sentinelWeak != null)
        {
            if (sentinelWeak.IsAlive) return;
            FullCollectionRan(sentinelDropAt);
            sentinelWeak = null;
        }
        if (sentinel == null) { sentinel = new object(); sentinelGc = gc; return; }
        if (gc - sentinelGc < 2) return;
        sentinelWeak = new WeakReference(sentinel);
        sentinel = null;
        sentinelDropAt = Time.realtimeSinceStartup;
    }

    public static void FullCollectionRan(float after)
    {
        if (after > fullGcAfter) fullGcAfter = after;
        fullGcSeenAt = Time.realtimeSinceStartup;
        fullGcs++;
    }

    // for the console commands: two full collections now (a freeze of a second or more on a big heap), so every removed
    // entity still in memory afterwards is really held
    public static void FullCollect()
    {
        float now = Time.realtimeSinceStartup;
        GC.Collect();
        GC.Collect();
        FullCollectionRan(now);
    }

    // removed at least 5 s before a full collection began (the game may still use it for a moment after removing it)
    static bool Held(Gone g) { return g.At + 5f < fullGcAfter && g.Ref != null && g.Ref.IsAlive; }

    static int HeldCount()
    {
        int n = 0;
        for (int i = 0; i < gone.Count; i++) if (Held(gone[i])) n++;
        return n;
    }

    public static string MinuteText()
    {
        int n = 0, waiting = 0;
        float now = Time.realtimeSinceStartup, oldest = 0f;
        Dictionary<string, int> by = null;
        for (int i = 0; i < gone.Count; i++)
        {
            Gone g = gone[i];
            if (g.Ref == null || !g.Ref.IsAlive) continue;
            if (!Held(g)) { if (now - g.At > 60f) waiting++; continue; }
            if (by == null) by = new Dictionary<string, int>();
            n++;
            int c;
            by.TryGetValue(g.Name, out c);
            by[g.Name] = c + 1;
            if (now - g.At > oldest) oldest = now - g.At;
        }
        if (n == 0 && waiting == 0) return "";
        var sb = new StringBuilder("removed entities ");
        if (n > 0)
        {
            var top = new List<KeyValuePair<string, int>>(by);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            sb.Append("held (still there after a full garbage collection): ").Append(n).Append(" (");
            for (int i = 0; i < top.Count && i < 4; i++) sb.Append(i == 0 ? "" : ", ").Append(top[i].Key).Append(' ').Append(top[i].Value);
            if (top.Count > 4) sb.Append(", ...");
            sb.Append("; oldest removed ").Append((oldest / 60f).ToString("0.0")).Append(" min ago)");
            if (waiting > 0) sb.Append(", ");
        }
        if (waiting > 0) sb.Append(waiting).Append(" waiting for the collector's next full pass");
        sb.Append(" (full passes seen: ").Append(fullGcs);
        if (fullGcSeenAt >= 0f) sb.Append(", the last ").Append(((now - fullGcSeenAt) / 60f).ToString("0")).Append(" min ago");
        return sb.Append(')').ToString();
    }

    static void Begin(int left, int live, bool byHand)
    {
        running = true;
        startLeft = left;
        startLive = live;
        visited = new Dictionary<object, int>(new RefEq());
        stack.Clear();
        nodeOf.Clear(); nodeParent.Clear(); nodeSegs.Clear();
        deadAt.Clear(); deadCompAt.Clear(); heldAt.Clear(); bigRoots.Clear();
        rootCursor = deadTotal = deadComps = frames = objects = curRootObjects = cutRoots = 0;
        curRoot = -1;
        curCut = false;
        ticks = 0;
        // the entities to look for: still reachable after a full collection (held strongly only while the walk runs)
        targets = new HashSet<object>(new RefEq());
        found = new HashSet<object>(new RefEq());
        for (int i = 0; i < gone.Count; i++)
        {
            if (!Held(gone[i])) continue;
            object o = gone[i].Ref.Target;
            if (o != null) targets.Add(o);
        }
        startHeld = targets.Count;
        // destroyed (only managed code can hold it) or still alive in the scene (its game object was kept: then the
        // scene holds it, and the names say where)
        targetsDestroyed = 0;
        targetsLiveText = "";
        Dictionary<string, int> where = null;
        foreach (object o in targets)
        {
            UnityEngine.Object uo = o as UnityEngine.Object;
            if (uo == null) { targetsDestroyed++; continue; }
            string n = "?";
            try
            {
                Component c = (Component)uo;
                Transform root = c.transform.root;
                n = (root != null ? root.name : c.gameObject.name) + (c.gameObject.activeInHierarchy ? "" : " (inactive)");
            }
            catch (Exception) { }
            if (where == null) where = new Dictionary<string, int>();
            int k;
            where.TryGetValue(n, out k);
            where[n] = k + 1;
        }
        if (where != null)
        {
            var top = new List<KeyValuePair<string, int>>(where);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new StringBuilder();
            for (int i = 0; i < top.Count && i < 3; i++) sb.Append(i == 0 ? "" : ", ").Append(top[i].Key).Append(' ').Append(top[i].Value);
            targetsLiveText = sb.ToString();
        }
        // the chunks' entity lists (the walk skips chunks, they are huge): a removed entity left in one is held by the map
        inChunks = inChunksDestroyed = flagChunk = flagMarked = 0;
        World w = null;
        try { w = GameManager.Instance.World; } catch (Exception) { }
        foreach (object o in targets)
        {
            Entity e = o as Entity;
            if (ReferenceEquals(e, null)) continue;
            if (e.addedToChunk) flagChunk++;
            if (e.IsMarkedForUnload()) flagMarked++;
        }
        try
        {
            List<Chunk> chunks = w != null && w.ChunkCache != null ? w.ChunkCache.GetChunkArrayCopySync() : null;
            if (chunks != null && targets.Count > 0)
                for (int i = 0; i < chunks.Count; i++)
                {
                    Chunk ch = chunks[i];
                    if (ch == null || ch.entityLists == null) continue;
                    for (int y = 0; y < ch.entityLists.Length; y++)
                    {
                        List<Entity> el = ch.entityLists[y];
                        if (el == null) continue;
                        for (int j = 0; j < el.Count; j++)
                        {
                            Entity e = el[j];
                            if (ReferenceEquals(e, null)) continue;
                            if (targets.Contains(e)) { inChunks++; found.Add(e); }
                            else if (e == null) inChunksDestroyed++;
                        }
                    }
                }
        }
        catch (Exception) { }
        // live entities are roots too: their own fields (attack and revenge targets, the last hit, the killer, AI tasks...)
        // can hold removed ones, and a live object is otherwise only looked into right under a static field. The world
        // itself is a root as well (AI director, spawners, trackers: too deep from the game manager's static field)
        liveRoots.Clear();
        liveSeg.Clear();
        liveDepth.Clear();
        liveEntities = 0;
        try
        {
            if (w != null) { liveRoots.Add(w); liveSeg.Add(AddSeg("game World")); liveDepth.Add(0); }
            List<Entity> list = w != null && w.Entities != null ? w.Entities.list : null;
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                {
                    Entity e = list[i];
                    if (e == null) continue;
                    liveRoots.Add(e);
                    liveSeg.Add(EntitySeg(e));
                    liveDepth.Add(0);
                    liveEntities++;
                }
        }
        catch (Exception) { }
        // console runs also walk every live script (one FindObjectsOfType call, a short hitch, so not on the timer). Mod
        // scripts and the game's scripts of which there are 50 or fewer are walked in full; the game's numerous ones (the
        // 1.5.4 test had 334 909 live scripts, mostly UI parts) only two steps into their own fields
        liveWalk = byHand;
        liveScripts = shallowScripts = 0;
        if (byHand)
        {
            try
            {
                MonoBehaviour[] all = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(true);
                Assembly self = typeof(DeadEntityCensus).Assembly;
                var perType = new Dictionary<Type, int>();
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb is Entity) continue;
                    Type t = mb.GetType();
                    int c;
                    perType.TryGetValue(t, out c);
                    perType[t] = c + 1;
                }
                var taken = new Dictionary<Type, int>();
                var shallow = new List<MonoBehaviour>();
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb is Entity) continue;
                    Type t = mb.GetType();
                    Assembly a = t.Assembly;
                    if (a == self) continue;
                    bool full = IsModAssembly(a) || perType[t] <= 50;
                    if (full)
                    {
                        int k;
                        taken.TryGetValue(t, out k);
                        if (k >= 500) full = false;
                        else taken[t] = k + 1;
                    }
                    if (!full) { shallow.Add(mb); continue; }
                    liveRoots.Add(mb);
                    liveSeg.Add(LiveSeg(t));
                    liveDepth.Add(0);
                    liveScripts++;
                }
                for (int i = 0; i < shallow.Count; i++)   // after the full ones (see RootAt)
                {
                    liveRoots.Add(shallow[i]);
                    liveSeg.Add(LiveSeg(shallow[i].GetType()));
                    liveDepth.Add(MaxDepth - 2);
                    shallowScripts++;
                }
            }
            catch (Exception) { }
        }
    }

    // a mod's own code (not the game's, not Unity's); asked once per assembly (GetName allocates)
    static bool IsModAssembly(Assembly a)
    {
        bool m;
        if (asmIsMod.TryGetValue(a, out m)) return m;
        string n = a.GetName().Name;
        m = a != typeof(Entity).Assembly && !n.StartsWith("Unity") && !n.StartsWith("Assembly-CSharp") && n != "mscorlib"
            && !n.StartsWith("System") && !n.StartsWith("Mono");
        asmIsMod[a] = m;
        return m;
    }

    static readonly Dictionary<string, int> entitySeg = new Dictionary<string, int>();

    static int EntitySeg(Entity e)
    {
        string n = e.GetType().Name;
        try { EntityClass ec; if (EntityClass.list.TryGetValue(e.entityClass, out ec) && ec != null && ec.entityClassName != null) n = ec.entityClassName; }
        catch (Exception) { }
        int s;
        if (!entitySeg.TryGetValue(n, out s)) { s = AddSeg("live entity " + n); entitySeg[n] = s; }
        return s;
    }

    static int LiveSeg(Type t)
    {
        int s;
        if (liveTypeSeg.TryGetValue(t, out s)) return s;
        string mod;
        Assembly a = t.Assembly;
        if (!asmMod.TryGetValue(a, out mod))
        {
            mod = a == typeof(Entity).Assembly ? "game" : a.GetName().Name;
            try { Mod m = ModManager.GetModForAssembly(a); if (m != null) mod = m.Name; } catch (Exception) { }
            asmMod[a] = mod;
        }
        s = AddSeg("scene " + mod + " " + t.Name);
        liveTypeSeg[t] = s;
        return s;
    }

    static void Abort()
    {
        running = false;
        visited = null;
        targets = null;
        found = null;
        stack.Clear();
        liveRoots.Clear();
        liveSeg.Clear();
        liveDepth.Clear();
        nodeOf.Clear(); nodeParent.Clear(); nodeSegs.Clear();
        deadAt.Clear(); deadCompAt.Clear(); heldAt.Clear(); bigRoots.Clear();
    }

    // the walk is done with one root: remember the biggest five (by root segment)
    static void EndRoot()
    {
        if (curRoot < 0) return;
        int v = curCut ? -curRootObjects : curRootObjects;   // negative: cut at the per-root limit
        if (curRootObjects > 0)
        {
            int at = bigRoots.Count;
            while (at > 0 && Math.Abs(bigRoots[at - 1].Value) < curRootObjects) at--;
            if (at < 5) { bigRoots.Insert(at, new KeyValuePair<int, int>(curRoot, v)); if (bigRoots.Count > 5) bigRoots.RemoveAt(5); }
        }
        curRoot = -1;
        curRootObjects = 0;
        curCut = false;
    }

    // root c of this walk: the mods' static fields, then the live scripts (console runs), then the game's static fields
    // order: the mods' static fields, the live roots walked in full, the game's static fields, then the game's numerous
    // live scripts two steps deep (they are last: hundreds of thousands, they must not use up the object limit first)
    static bool RootAt(int c, out object value, out int seg, out int depth)
    {
        value = null;
        seg = SegElem;
        depth = 0;
        int idx, fullLive = liveRoots.Count - shallowScripts, gameRoots = order.Count - modRoots;
        if (c < modRoots) idx = order[c];
        else if (c < modRoots + fullLive)
        {
            value = liveRoots[c - modRoots];
            seg = liveSeg[c - modRoots];
            depth = liveDepth[c - modRoots];
            return true;
        }
        else if (c < modRoots + fullLive + gameRoots) idx = order[c - fullLive];
        else if (c < modRoots + fullLive + gameRoots + shallowScripts)
        {
            int i = c - modRoots - gameRoots;
            value = liveRoots[i];
            seg = liveSeg[i];
            depth = liveDepth[i];
            return true;
        }
        else return false;
        seg = rootSeg[idx];
        try { value = roots[idx].GetValue(null); } catch (Exception) { value = null; }
        return true;
    }

    static void Step()
    {
        long start = Stopwatch.GetTimestamp();
        long budget = (long)(BudgetMs / Probes.TickMs);
        frames++;
        if (!rootsReady)
        {
            CollectRoots(start, budget);
            ticks += Stopwatch.GetTimestamp() - start;
            return;
        }
        while (Stopwatch.GetTimestamp() - start < budget)
        {
            if (visited.Count >= (liveWalk ? MaxVisitedByHand : MaxVisited)) { EndRoot(); ticks += Stopwatch.GetTimestamp() - start; Finish(true); return; }
            if (startHeld > 0 && found.Count >= startHeld) { EndRoot(); ticks += Stopwatch.GetTimestamp() - start; Finish(false); return; }
            if (stack.Count > 0 && curRootObjects >= MaxPerRoot) { stack.Clear(); curCut = true; cutRoots++; }
            if (stack.Count == 0)
            {
                EndRoot();
                object v;
                int seg, d0;
                if (!RootAt(rootCursor, out v, out seg, out d0)) { ticks += Stopwatch.GetTimestamp() - start; Finish(false); return; }
                rootCursor++;
                curRoot = seg;
                if (v != null) Visit(v, Node(-1, seg), d0, true);
                continue;
            }
            Work w = stack.Pop();
            Visit(w.Obj, w.Node, w.Depth, false);
        }
        ticks += Stopwatch.GetTimestamp() - start;
    }

    static void CollectRoots(long start, long budget)
    {
        if (asmCursor < 0)
        {
            asms = new List<Assembly> { typeof(Entity).Assembly };
            try
            {
                List<Assembly> mods = ModManager.GetLoadedAssemblies();
                if (mods != null) foreach (Assembly a in mods) if (a != null && !asms.Contains(a)) asms.Add(a);
            }
            catch (Exception) { }
            asmCursor = 0;
            curTypes = null;
        }
        Assembly self = typeof(DeadEntityCensus).Assembly;
        while (Stopwatch.GetTimestamp() - start < budget)
        {
            if (curTypes == null)
            {
                if (asmCursor >= asms.Count)
                {
                    order.Clear();
                    for (int r = 0; r < roots.Count; r++) if (!rootIsGame[r]) order.Add(r);
                    modRoots = order.Count;
                    for (int r = 0; r < roots.Count; r++) if (rootIsGame[r]) order.Add(r);
                    rootsReady = true;
                    asms = null;
                    return;
                }
                Assembly a = asms[asmCursor++];
                if (a == self || a.IsDynamic) continue;
                string an = a.GetName().Name;
                if (an == "0Harmony" || an.StartsWith("Mono.") || an.StartsWith("MonoMod")) continue;
                curIsGame = a == typeof(Entity).Assembly;
                curMod = curIsGame ? "game" : an;
                try { Mod m = ModManager.GetModForAssembly(a); if (m != null) curMod = m.Name; } catch (Exception) { }
                try { curTypes = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { curTypes = e.Types; }
                catch (Exception) { curTypes = null; continue; }
                typeCursor = 0;
                if (curTypes == null) continue;
            }
            if (typeCursor >= curTypes.Length) { curTypes = null; continue; }
            AddRoots(curTypes[typeCursor++]);
        }
    }

    static void AddRoots(Type t)
    {
        try
        {
            if (t == null || t.ContainsGenericParameters) return;
            // a mod's explicit static constructor may do real work: reading a field must not run it early
            if (!curIsGame && t.TypeInitializer != null && (t.Attributes & TypeAttributes.BeforeFieldInit) == 0) return;
            FieldInfo[] fs = t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            string typeName = null;
            foreach (FieldInfo f in fs)
            {
                if (f.IsLiteral || f.FieldType.ContainsGenericParameters || Boring(f.FieldType)) continue;
                if (typeName == null) typeName = t.DeclaringType != null ? t.DeclaringType.Name + "+" + t.Name : t.Name;
                roots.Add(f);
                rootSeg.Add(AddSeg(curMod + " " + typeName + "." + f.Name));
                rootIsGame.Add(curIsGame);
            }
        }
        catch (Exception) { }
    }

    static int AddSeg(string s) { segText.Add(s); return segText.Count - 1; }

    static int Node(int parent, int seg)
    {
        long k = ((long)(parent + 1) << 32) | (uint)seg;
        int n;
        if (nodeOf.TryGetValue(k, out n)) return n;
        n = nodeParent.Count;
        nodeParent.Add(parent);
        nodeSegs.Add(seg);
        nodeOf[k] = n;
        return n;
    }

    static void Push(object o, int node, int depth)
    {
        if (o == null) return;
        Type t = o.GetType();
        if (Boring(t) || SkipType(t)) return;
        stack.Push(new Work { Obj = o, Node = node, Depth = depth });
    }

    static void Count(Dictionary<int, int> d, int node)
    {
        int c;
        d.TryGetValue(node, out c);
        d[node] = c + 1;
    }

    static void Visit(object o, int node, int depth, bool root)
    {
        if (o == null) return;
        Type t = o.GetType();
        bool first = true;
        if (!t.IsValueType)
        {
            int seen;
            if (visited.TryGetValue(o, out seen))
            {
                if (seen <= depth) return;
                first = false;   // reached higher up than before: looked into again from here
            }
            visited[o] = depth;
        }
        if (first) objects++;
        curRootObjects++;
        UnityEngine.Object uo = o as UnityEngine.Object;
        if (!ReferenceEquals(uo, null))
        {
            bool isEntity = uo is Entity;
            if (isEntity && targets != null && targets.Contains(uo) && found.Add(uo)) Count(heldAt, node);
            if (uo == null)   // destroyed: the game is done with it, so whatever leads here holds it
            {
                if (isEntity) { if (first) { deadTotal++; Count(deadAt, node); } return; }
                if (first) { deadComps++; Count(deadCompAt, node); }
                if (depth < MaxDepth + 2) PushFields(o, t, node, depth);   // its own fields may hold its entity
                return;
            }
            // live: looked into as a root (statics' singletons, live entities, live scripts) or when a mod's own script
            if (root || (depth < MaxDepth && uo is MonoBehaviour && IsModAssembly(t.Assembly))) PushFields(o, t, node, depth);
            return;
        }
        if (depth >= MaxDepth) return;
        try
        {
            // a weak table does not hold its keys, but the collector keeps a value as long as its key lives (1.5.4: before,
            // tables were skipped whole, and Unity's own liveness walk does not look into them either)
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(System.Runtime.CompilerServices.ConditionalWeakTable<,>))
            {
                PushWeakValues(o, t, node, depth);
                return;
            }
            Delegate d = o as Delegate;
            if (d != null)
            {
                Delegate[] list = d.GetInvocationList();
                for (int i = 0; i < list.Length; i++)
                {
                    object target = list[i].Target;
                    if (target == null) continue;
                    Push(target, Node(node, MethodSeg(list[i].Method)), depth + 1);
                }
                return;
            }
            if (SkipType(t)) return;
            string ns = t.Namespace;
            if (ns != null && (ns.StartsWith("System.Reflection") || ns.StartsWith("System.Threading") || ns.StartsWith("System.IO")
                || ns.StartsWith("HarmonyLib") || ns.StartsWith("Mono"))) return;
            Array arr = o as Array;
            if (arr != null)
            {
                if (arr.Rank != 1 || Boring(t.GetElementType())) return;
                int n = Math.Min(arr.Length, MaxItems);
                int en = Node(node, SegElem);
                for (int i = 0; i < n; i++) Push(arr.GetValue(i), en, depth + 1);
                return;
            }
            int kind = CollKind(t);
            if ((kind & 1) != 0)
            {
                IDictionary dict = (IDictionary)o;
                bool keys = (kind & 2) == 0, values = (kind & 4) == 0;
                int kn = Node(node, SegKey), vn = Node(node, SegValue), count = 0;
                IDictionaryEnumerator e = dict.GetEnumerator();
                while (count++ < MaxItems && e.MoveNext())
                {
                    if (keys) Push(e.Key, kn, depth + 1);
                    if (values) Push(e.Value, vn, depth + 1);
                }
                return;
            }
            if ((kind & 8) != 0)
            {
                if ((kind & 16) != 0) return;
                int en = Node(node, SegElem), count = 0;
                foreach (object x in (IEnumerable)o)
                {
                    if (count++ >= MaxItems) break;
                    Push(x, en, depth + 1);
                }
                return;
            }
            PushFields(o, t, node, depth);
        }
        catch (Exception) { }   // changed while read, or not readable: left out of this walk
    }

    static readonly Dictionary<Type, PropertyInfo[]> pairProps = new Dictionary<Type, PropertyInfo[]>();

    // the values of a weak table whose keys are still in use (a key the game is done with holds its value only as long
    // as something else holds the key, so those entries are left to the rest of the walk)
    static void PushWeakValues(object o, Type t, int node, int depth)
    {
        IEnumerable pairs = o as IEnumerable;
        if (pairs == null) return;
        PropertyInfo[] kv;
        if (!pairProps.TryGetValue(t, out kv))
        {
            Type pt = typeof(KeyValuePair<,>).MakeGenericType(t.GetGenericArguments());
            kv = new PropertyInfo[] { pt.GetProperty("Key"), pt.GetProperty("Value") };
            pairProps[t] = kv;
        }
        if (kv[0] == null || kv[1] == null) return;
        int vn = Node(node, SegWeakValue), count = 0;
        foreach (object p in pairs)
        {
            if (count++ >= MaxItems) break;
            object k = kv[0].GetValue(p, null);
            if (k == null || KeyGone(k)) continue;
            Push(kv[1].GetValue(p, null), vn, depth + 1);
        }
    }

    static bool KeyGone(object k)
    {
        UnityEngine.Object uk = k as UnityEngine.Object;
        if (!ReferenceEquals(uk, null)) return uk == null || (targets != null && targets.Contains(uk));
        ItemInventoryData inv = k as ItemInventoryData;
        if (inv != null) return !ReferenceEquals(inv.holdingEntity, null) && inv.holdingEntity == null;
        ItemActionData ad = k as ItemActionData;
        if (ad != null) return ad.invData != null && !ReferenceEquals(ad.invData.holdingEntity, null) && ad.invData.holdingEntity == null;
        return false;
    }

    static void PushFields(object o, Type t, int node, int depth)
    {
        FieldInfo[] fs = Fields(t);
        for (int i = 0; i < fs.Length; i++)
        {
            object v;
            try { v = fs[i].GetValue(o); } catch (Exception) { continue; }
            if (v == null) continue;
            Push(v, Node(node, FieldSeg(fs[i])), depth + 1);
        }
    }

    static int FieldSeg(FieldInfo f)
    {
        int s;
        if (!fieldSeg.TryGetValue(f, out s)) { s = AddSeg("." + f.Name); fieldSeg[f] = s; }
        return s;
    }

    static int MethodSeg(MethodInfo m)
    {
        int s;
        if (m == null) return SegElem;
        if (!methodSeg.TryGetValue(m, out s))
        {
            s = AddSeg("(handler " + (m.DeclaringType != null ? m.DeclaringType.Name + "." : "") + m.Name + ")");
            methodSeg[m] = s;
        }
        return s;
    }

    // instance fields that can lead to an object, base classes included, Unity's own base classes left out
    static FieldInfo[] Fields(Type t)
    {
        FieldInfo[] fs;
        if (fieldCache.TryGetValue(t, out fs)) return fs;
        var list = new List<FieldInfo>();
        for (Type b = t; b != null && b != typeof(object) && b != typeof(UnityEngine.Object) && b != typeof(Component)
            && b != typeof(Behaviour) && b != typeof(MonoBehaviour) && b != typeof(ScriptableObject) && b != typeof(ValueType); b = b.BaseType)
        {
            FieldInfo[] own;
            try { own = b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); }
            catch (Exception) { continue; }
            foreach (FieldInfo f in own) if (!Boring(f.FieldType)) list.Add(f);
        }
        fs = list.ToArray();
        fieldCache[t] = fs;
        return fs;
    }

    static bool SkipType(Type t)
    {
        bool s;
        if (skipCache.TryGetValue(t, out s)) return s;
        s = false;
        for (Type b = t; b != null && b != typeof(object); b = b.BaseType)
            if (skipNames.Contains(b.Name)) { s = true; break; }
        skipCache[t] = s;
        return s;
    }

    // a type that cannot lead to an object: numbers, text, enums, structs without references, reflection
    static bool Boring(Type t)
    {
        bool b;
        if (boringCache.TryGetValue(t, out b)) return b;
        boringCache[t] = true;   // guards against a struct that contains itself
        if (t.IsPrimitive || t.IsEnum || t.IsPointer || t == typeof(string) || t == typeof(decimal) || t == typeof(IntPtr)
            || typeof(Type).IsAssignableFrom(t) || typeof(MemberInfo).IsAssignableFrom(t) || typeof(Assembly).IsAssignableFrom(t))
            b = true;
        else if (t.IsValueType)
        {
            b = true;
            try
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (!Boring(f.FieldType)) { b = false; break; }
            }
            catch (Exception) { b = true; }
        }
        else b = false;
        boringCache[t] = b;
        return b;
    }

    // 1 dictionary (2 its keys and 4 its values cannot lead anywhere), 8 other collection (16 its items cannot)
    static int CollKind(Type t)
    {
        int k;
        if (collCache.TryGetValue(t, out k)) return k;
        k = 0;
        try
        {
            Type[] args = t.IsGenericType ? t.GetGenericArguments() : Type.EmptyTypes;
            if (typeof(IDictionary).IsAssignableFrom(t))
            {
                k = 1;
                if (args.Length == 2) { if (Boring(args[0])) k |= 2; if (Boring(args[1])) k |= 4; }
            }
            else if (typeof(ICollection).IsAssignableFrom(t) || ImplementsGeneric(t, typeof(ICollection<>)))
            {
                k = 8;
                if (args.Length == 1 && Boring(args[0])) k |= 16;
            }
        }
        catch (Exception) { k = 0; }
        collCache[t] = k;
        return k;
    }

    static bool ImplementsGeneric(Type t, Type def)
    {
        foreach (Type i in t.GetInterfaces()) if (i.IsGenericType && i.GetGenericTypeDefinition() == def) return true;
        return false;
    }

    static string PathText(int node)
    {
        var segs = new List<int>();
        for (int n = node; n >= 0; n = nodeParent[n]) segs.Add(nodeSegs[n]);
        var sb = new StringBuilder();
        for (int i = segs.Count - 1; i >= 0; i--) sb.Append(segText[segs[i]]);
        return sb.ToString();
    }

    static void AppendTop(StringBuilder sb, Dictionary<int, int> at, int max)
    {
        var byText = new Dictionary<string, int>();
        foreach (KeyValuePair<int, int> kv in at)
        {
            string p = PathText(kv.Key);
            int c;
            byText.TryGetValue(p, out c);
            byText[p] = c + kv.Value;
        }
        var top = new List<KeyValuePair<string, int>>(byText);
        top.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < top.Count && i < max; i++) sb.Append(i == 0 ? ": " : ", ").Append(top[i].Key).Append(' ').Append(top[i].Value);
    }

    static void Finish(bool truncated)
    {
        running = false;
        bool allFound = startHeld > 0 && found.Count >= startHeld;
        int totalRoots = roots.Count + liveRoots.Count;
        var sb = new StringBuilder(Tag).Append("dead entities held: ").Append(found.Count).Append(" of ").Append(startHeld)
            .Append(" held after a full garbage collection found (").Append(targetsDestroyed).Append(" of them destroyed");
        if (targetsLiveText.Length > 0) sb.Append(", alive in the scene: ").Append(targetsLiveText);
        sb.Append("; ").Append(inChunks).Append(" still in a chunk's entity list, ").Append(flagChunk).Append(" still marked as added to a chunk, ")
            .Append(flagMarked).Append(" marked for unload");
        if (inChunksDestroyed > 0) sb.Append("; other destroyed entities in chunk lists: ").Append(inChunksDestroyed);
        sb.Append("; ").Append(startLeft).Append(" removed entities still in memory, ").Append(startLive).Append(" in the world); walk ")
            .Append((ticks * Probes.TickMs).ToString("0")).Append(" ms over ").Append(frames).Append(" frames, ")
            .Append(objects).Append(" objects from ").Append(rootCursor).Append(" of ").Append(totalRoots).Append(" roots (")
            .Append(modRoots).Append(" mod fields first, then the world and ").Append(liveEntities).Append(" live entities");
        if (liveWalk) sb.Append(", then ").Append(liveScripts).Append(" live scripts in full and ").Append(shallowScripts).Append(" two steps deep");
        sb.Append(", then ").Append(roots.Count - modRoots).Append(" game fields)")
            .Append(allFound ? " (stopped: all found)" : truncated ? " (stopped at the object limit)" : "");
        if (cutRoots > 0) sb.Append(", ").Append(cutRoots).Append(" roots cut at ").Append(MaxPerRoot).Append(" objects");
        if (found.Count > 0) { sb.Append("; held by"); AppendTop(sb, heldAt, 10); }
        if (deadTotal > 0) { sb.Append("; destroyed entities reached: ").Append(deadTotal); AppendTop(sb, deadAt, 5); }
        if (deadComps > 0) { sb.Append("; destroyed components held: ").Append(deadComps); AppendTop(sb, deadCompAt, 5); }
        if (bigRoots.Count > 0)
        {
            sb.Append("; biggest roots: ");
            for (int i = 0; i < bigRoots.Count; i++)
            {
                int v = bigRoots[i].Value;
                sb.Append(i == 0 ? "" : ", ").Append(segText[bigRoots[i].Key]).Append(' ').Append(Math.Abs(v));
                if (v < 0) sb.Append(" (cut)");
            }
        }
        Log.Out(sb.ToString());
        Abort();
    }

    public static string Status()
    {
        GameManager gm = GameManager.Instance;
        World w = gm == null ? null : gm.World;
        int live = w != null && w.Entities != null ? w.Entities.Count : 0;
        return (running ? "a walk is already running" : "walk started") + ", " + (Entity.InstanceCount - live) + " removed entities in memory ("
            + HeldCount() + " of them still there after a full garbage collection), " + live + " in the world; the result goes to the game log";
    }

    // ---- console "perffix deadrefs native": the game's own Mono answers which root holds them (developer tool) ----
    // Needs PerfFixesProbe.native next to the mod's DLL (native\PerfFixesProbe.c; not in the release). Every root is walked to
    // the end by Mono's liveness walk (the one Unity uses to unload unused assets), so nothing is missed for depth or size:
    // the census's static fields first, then every other static field Mono knows, then every strong GC handle (live
    // scripts, coroutines, native callbacks). For a few holders it then follows the references one step at a time down to
    // the entity. The game stops for the walks (other threads suspended, up to seconds each).
    public static string NativeStart()
    {
        if (running) return "native: a walk is running, wait for its 'dead entities held' line first";
        if (!rootsReady) return "native: the static fields are not listed yet: run 'perffix deadrefs' once, wait for its line, then this";
        if (!PerfFixesNativeProbe.Ready()) return "native: " + PerfFixesNativeProbe.Error;
        return NativeRunSafe();   // the internal calls are only touched by methods compiled after PFP_Init registered them
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static string NativeRunSafe()
    {
        try { return NativeRun(); }
        catch (Exception e) { try { PerfFixesNativeProbe.Finish(); } catch (Exception) { } return "native: failed: " + e; }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static string NativeRun()
    {
        var tl = new List<Entity>();
        var tn = new List<string>();
        var gi = new List<int>();
        // two full collections first: what is left afterwards is really held, and the second one sweeps (and clears) what
        // the first found dead, so old garbage that still points at the entities is not mistaken for a holder by the scan
        FullCollect();
        for (int i = 0; i < gone.Count && tl.Count < 4096; i++)
        {
            if (!Held(gone[i])) continue;
            Entity e = gone[i].Ref.Target as Entity;
            if (ReferenceEquals(e, null)) continue;
            tl.Add(e);
            tn.Add(gone[i].Name);
            gi.Add(i);
        }
        if (tl.Count == 0) return "native: no removed entity is still there after two full garbage collections";
        long t0 = Stopwatch.GetTimestamp();
        var labels = new List<int>();   // root index -> census root
        PerfFixesNativeProbe.Reset();
        PerfFixesNativeProbe.SetFilter(typeof(Entity));
        for (int r = 0; r < roots.Count; r++)
        {
            object v;
            try { v = roots[r].GetValue(null); } catch (Exception) { continue; }
            if (v != null && PerfFixesNativeProbe.AddRoot(v) >= 0) labels.Add(r);
        }
        for (int t = 0; t < tl.Count; t++) PerfFixesNativeProbe.AddTarget(tl[t]);
        int found = PerfFixesNativeProbe.Run(3);
        int given = PerfFixesNativeProbe.GivenCount(), all = PerfFixesNativeProbe.RootCount();
        long reported = PerfFixesNativeProbe.Reported();
        var at = new int[tl.Count];
        var handleObj = new Dictionary<int, object>();
        for (int t = 0; t < tl.Count; t++)
        {
            at[t] = PerfFixesNativeProbe.TargetRoot(t);
            if (at[t] >= given && !handleObj.ContainsKey(at[t])) handleObj[at[t]] = PerfFixesNativeProbe.RootAt(at[t]);
        }
        PerfFixesNativeProbe.Finish();
        double ms = (Stopwatch.GetTimestamp() - t0) * Probes.TickMs;
        if (found < 0) return "native: the walk failed (" + found + ")";
        // group the targets by the root that reached them
        var groups = new Dictionary<int, List<int>>();
        for (int t = 0; t < tl.Count; t++)
        {
            List<int> g;
            if (!groups.TryGetValue(at[t], out g)) { g = new List<int>(); groups[at[t]] = g; }
            g.Add(t);
        }
        var order = new List<KeyValuePair<int, List<int>>>(groups);
        order.Sort((a, b) => b.Value.Count.CompareTo(a.Value.Count));
        var sb = new StringBuilder(Tag).Append("native holders: ").Append(found).Append(" of ").Append(tl.Count)
            .Append(" removed entities still there after two full collections reached (walk ").Append(ms.ToString("0")).Append(" ms, ")
            .Append(given).Append(" census roots, all other static fields, ").Append(all - given).Append(" strong GC handles; ")
            .Append(reported).Append(" entity objects passed)");
        var paths = new List<string>();
        for (int i = 0; i < order.Count; i++)
        {
            int r = order[i].Key;
            List<int> g = order[i].Value;
            sb.Append(i == 0 ? ": " : "; ").Append(g.Count).Append(" by ");
            object start = null;
            if (r == -1) sb.Append("no root the walk follows (a weak table's value, a thread's stack or memory scanned without types)");
            else if (r == -2) sb.Append("another static field (Unity, .NET, a generic singleton, or a mod type with its own static constructor)");
            else if (r < given)
            {
                int cr = labels[r];
                sb.Append("static ").Append(segText[rootSeg[cr]]);
                try { start = roots[cr].GetValue(null); } catch (Exception) { }
            }
            else
            {
                object h;
                handleObj.TryGetValue(r, out h);
                sb.Append("GC handle to ").Append(Describe(h));
                start = h;
            }
            var names = new Dictionary<string, int>();
            foreach (int t in g) { int c; names.TryGetValue(tn[t], out c); names[tn[t]] = c + 1; }
            sb.Append(" (");
            int k = 0;
            foreach (var kv in names) { if (k++ > 0) sb.Append(", "); if (k > 4) { sb.Append("..."); break; } sb.Append(kv.Key).Append(' ').Append(kv.Value); }
            sb.Append(')');
            if (start != null && paths.Count < 4 && Stopwatch.GetTimestamp() - t0 < 60.0 / Probes.TickMs * 1000.0)
                paths.Add("path to " + tn[g[0]] + ": " + NativePath(start, tl[g[0]], 48, t0));
        }
        Log.Out(sb.ToString());
        foreach (string p in paths) Log.Out(Tag + "native " + p);
        int count = tl.Count;
        // the ones no root reaches: what holds them, from every word the collector may scan without knowing its type
        List<int> noRoot;
        if (groups.TryGetValue(-1, out noRoot) && noRoot.Count > 0)
        {
            var idx = new int[noRoot.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = gi[noRoot[i]];
            tl.Clear();   // this list must not be what the scan finds holding them
            string scan;
            try { scan = ScanHeld(idx); }
            catch (Exception e) { scan = "scan: failed (" + e.GetType().Name + ": " + e.Message + "; is PerfFixesProbe.native the current build?)"; }
            Log.Out(Tag + "native " + scan);
        }
        return "native: " + found + " of " + count + " reached, " + groups.Count + " holder(s); the lines are in the game log";
    }

    // gives the entities to the scan straight from the weak references, so no list of them is left on this thread
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static string ScanHeld(int[] goneIdx)
    {
        PerfFixesNativeProbe.Reset();
        int n = 0;
        for (int i = 0; i < goneIdx.Length; i++)
        {
            WeakReference r = gone[goneIdx[i]].Ref;
            object e = r == null ? null : r.Target;
            if (e != null && PerfFixesNativeProbe.AddTarget(e) >= 0) n++;
            e = null;
        }
        if (n == 0) return "scan: none of them is in memory any more";
        string s = PerfFixesNativeProbe.Scan(8);
        try { string t = NameTables(); if (t != null) s += " || " + t; }
        catch (Exception e) { s += " || weak tables: not named (" + e.GetType().Name + ": " + e.Message + ")"; }
        return s;
    }

    // the weak tables the scan found, named by the static fields that hold them (every loaded assembly)
    static string NameTables()
    {
        int n = PerfFixesNativeProbe.TableCount();
        if (n <= 0) return null;
        var want = new Dictionary<long, List<int>>();
        for (int i = 0; i < n; i++)
        {
            long a = PerfFixesNativeProbe.TableAt(i);
            if (a == 0) continue;
            List<int> l;
            if (!want.TryGetValue(a, out l)) { l = new List<int>(); want[a] = l; }
            l.Add(i);
        }
        if (want.Count == 0) return "weak tables by static field: none of the tables was found";
        Type cwtDef = typeof(System.Runtime.CompilerServices.ConditionalWeakTable<,>);
        var sb = new StringBuilder("weak tables by static field:");
        int named = 0;
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (a.IsDynamic) continue;
            Type[] types;
            try { types = a.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types; }
            catch (Exception) { continue; }
            if (types == null) continue;
            foreach (Type t in types)
            {
                if (t == null || t.ContainsGenericParameters) continue;
                FieldInfo[] fs;
                try { fs = t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); }
                catch (Exception) { continue; }
                foreach (FieldInfo f in fs)
                {
                    Type ft = f.FieldType;
                    if (!ft.IsGenericType || ft.GetGenericTypeDefinition() != cwtDef || f.IsLiteral) continue;
                    object v;
                    try { v = f.GetValue(null); } catch (Exception) { continue; }
                    if (v == null) continue;
                    List<int> idx;
                    if (!want.TryGetValue(PerfFixesNativeProbe.AddrOf(v), out idx)) continue;
                    sb.Append(named++ == 0 ? " " : "; ");
                    for (int i = 0; i < idx.Count; i++) sb.Append(i == 0 ? "[" : ",").Append(idx[i]);
                    sb.Append("] = ").Append(a.GetName().Name).Append(' ').Append(t.FullName).Append('.').Append(f.Name);
                }
            }
        }
        if (named == 0) sb.Append(" none (the tables sit in objects' fields: see what holds them above)");
        return sb.ToString();
    }

    static string Describe(object o)
    {
        if (o == null) return "null";
        string s = o.GetType().FullName;
        UnityEngine.Object uo = o as UnityEngine.Object;
        if (!ReferenceEquals(uo, null))
        {
            if (uo == null) return s + " (destroyed)";
            try
            {
                Component c = uo as Component;
                s += " '" + (c != null ? c.gameObject.name : uo.name) + "'";
                if (c != null && c.transform.root != c.transform) s += " under '" + c.transform.root.name + "'";
            }
            catch (Exception) { }
        }
        else if (o is Delegate)
        {
            Delegate d = (Delegate)o;
            s += " " + (d.Method != null ? d.Method.DeclaringType + "." + d.Method.Name : "?");
        }
        return s;
    }

    // one step at a time: of the references of the current object, the first whose walk reaches the entity. The objects
    // already on the path are kept out of the walks (blocked), so a reference that only leads back up the path (a delegate
    // to the object it came from) is not taken.
    static string NativePath(object cur, Entity target, int maxSteps, long t0)
    {
        var sb = new StringBuilder(Describe(cur));
        var kids = new List<object>();
        var names = new List<string>();
        var map = new List<int>();
        var path = new List<object>();
        var onPath = new HashSet<object>(new RefEq());
        path.Add(cur);
        onPath.Add(cur);
        for (int step = 0; step < maxSteps; step++)
        {
            if (ReferenceEquals(cur, target)) return sb.ToString();
            if (Stopwatch.GetTimestamp() - t0 > 90.0 / Probes.TickMs * 1000.0) return sb.Append(" -> ... (out of time)").ToString();
            kids.Clear(); names.Clear(); map.Clear();
            Children(cur, kids, names);
            int direct = -1;
            for (int i = 0; i < kids.Count; i++) if (ReferenceEquals(kids[i], target)) { direct = i; break; }
            if (direct >= 0) return sb.Append(' ').Append(names[direct]).Append(" = the entity").ToString();
            if (kids.Count == 0) return sb.Append(" -> ? (no references read)").ToString();
            PerfFixesNativeProbe.Reset();
            PerfFixesNativeProbe.SetFilter(typeof(Entity));
            for (int i = 0; i < path.Count; i++) PerfFixesNativeProbe.Block(path[i]);
            for (int i = 0; i < kids.Count; i++) if (!onPath.Contains(kids[i]) && PerfFixesNativeProbe.AddRoot(kids[i]) >= 0) map.Add(i);
            PerfFixesNativeProbe.AddTarget(target);
            int f = PerfFixesNativeProbe.Run(0);
            int r = PerfFixesNativeProbe.TargetRoot(0);
            PerfFixesNativeProbe.Finish();
            if (f < 0) return sb.Append(" -> ? (walk failed ").Append(f).Append(')').ToString();
            if (r < 0 || r >= map.Count) return sb.Append(" -> ? (none of its ").Append(kids.Count).Append(" references reaches it)").ToString();
            int k = map[r];
            sb.Append(' ').Append(names[k]).Append(" (").Append(kids[k].GetType().Name).Append(')');
            cur = kids[k];
            path.Add(cur);
            onPath.Add(cur);
        }
        return sb.Append(" -> ... (longer than ").Append(maxSteps).Append(" steps)").ToString();
    }

    static void Children(object o, List<object> kids, List<string> names)
    {
        Type t = o.GetType();
        Array arr = o as Array;
        if (arr != null)
        {
            Type et = t.GetElementType();
            if (et.IsPrimitive || et.IsPointer || et.IsEnum) return;
            if (arr.Rank != 1) { int j = 0; foreach (object x in arr) { if (x != null) { kids.Add(x); names.Add("[#" + j + "]"); } j++; } return; }
            for (int i = 0; i < arr.Length; i++) { object x = arr.GetValue(i); if (x != null) { kids.Add(x); names.Add("[" + i + "]"); } }
            return;
        }
        for (Type c = t; c != null; c = c.BaseType)
        {
            FieldInfo[] fs = c.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            for (int i = 0; i < fs.Length; i++)
            {
                Type ft = fs[i].FieldType;
                if (ft.IsPrimitive || ft.IsPointer || ft.IsEnum || ft == typeof(string)) continue;
                object v;
                try { v = fs[i].GetValue(o); } catch (Exception) { continue; }
                if (v == null) continue;
                kids.Add(v);
                names.Add("." + fs[i].Name);
            }
        }
    }
}

// the internal calls of PerfFixesProbe.native (a developer tool, see DeadEntityCensus.NativeStart); registered by PFP_Init
public static class PerfFixesNativeProbe
{
    // the file is PerfFixesProbe.native, not .dll: the game loads every .dll in a mod's folder as a .NET assembly and drops
    // the whole mod when one fails, so it is loaded by hand and its one export called through a function pointer
    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryW(string path);
    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Ansi, SetLastError = true)]
    static extern IntPtr GetProcAddress(IntPtr module, string name);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.Cdecl)]
    delegate int InitFn();
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern void Reset();
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern void SetFilter(Type t);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int AddRoot(object o);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int AddTarget(object o);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int Block(object o);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int Run(int flags);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int TargetRoot(int t);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int GivenCount();
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int RootCount();
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern object RootAt(int i);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern long Reported();
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern void Finish();
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern string Scan(int levels);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern int TableCount();
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern long TableAt(int i);
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)] public static extern long AddrOf(object o);

    static int state;   // 0 not tried, 1 ready, -1 failed
    public static string Error = "";

    public static bool Ready()
    {
        if (state != 0) return state > 0;
        state = -1;
        try
        {
            string dir = null;
            try { dir = System.IO.Path.GetDirectoryName(typeof(PerfFixesNativeProbe).Assembly.Location); } catch (Exception) { }
            if (string.IsNullOrEmpty(dir))
            {
                Mod m = ModManager.GetModForAssembly(typeof(PerfFixesNativeProbe).Assembly);
                if (m != null) dir = m.Path;
            }
            string p = dir == null ? null : System.IO.Path.Combine(dir, "PerfFixesProbe.native");
            if (p == null || !System.IO.File.Exists(p)) { Error = "PerfFixesProbe.native is not next to the mod's DLL (a developer tool, not in the release)"; return false; }
            IntPtr lib = LoadLibraryW(p);
            if (lib == IntPtr.Zero) { Error = "could not load " + p + " (error " + System.Runtime.InteropServices.Marshal.GetLastWin32Error() + ")"; return false; }
            IntPtr fn = GetProcAddress(lib, "PFP_Init");
            if (fn == IntPtr.Zero) { Error = "PFP_Init not found in " + p; return false; }
            var init = (InitFn)System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer(fn, typeof(InitFn));
            int r = init();
            if (r != 0) { Error = "PFP_Init returned " + r; return false; }
            state = 1;
            return true;
        }
        catch (Exception e) { Error = e.GetType().Name + ": " + e.Message; return false; }
    }
}

// 24. (1.5.3) The game's map/compass markers are pooled: a marker that was taken off (NavObjectManager.UnRegister...) goes to
//     removedNavObjectPool and keeps its last entity, owner and transform until it is reused (Reset clears them then). So a
//     removed zombie or player stayed in memory with everything it references for as long as its old marker sat in the
//     pool (found by Singularity's author while testing weak tables). Every 30 s the pooled markers let go of entities and
//     transforms that are already destroyed. Only pooled markers that are not in use are touched, and only references that
//     already read as null to the game, so nothing that checks them sees a difference.
//     1.5.4: an entity's revenge target (the last one that hit it, EntityAlive.revengeEntity) is let go by the game only
//     when that one dies or after 500 ticks, and its check ("revengeEntity != null") reads a removed entity as null and so
//     skips it: the player kept the last zombie that hit them, removed or not, until another one hit them (found with
//     "perffix deadrefs native": BlockToolSelection.Instance ... EntityPlayerLocal.revengeEntity). Every 30 s each entity in
//     the world lets go of a revenge target that is already destroyed, as the game's own SetRevengeTarget(null) would.
public static class DeadEntityRefs
{
    const string Tag = PerfFixesMod.Tag;
    const float Every = 30f;
    static float next;
    static int freedMinute, pooledSeen, revengeMinute;
    static bool told;

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        float now = Time.realtimeSinceStartup;
        if (now < next) return;
        next = now + Every;
        try
        {
            GameManager gm = GameManager.Instance;
            World w = gm == null ? null : gm.World;
            List<Entity> list = w != null && w.Entities != null ? w.Entities.list : null;
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                {
                    EntityAlive ea = list[i] as EntityAlive;
                    if (ReferenceEquals(ea, null)) continue;
                    EntityAlive r = ea.revengeEntity;
                    if (ReferenceEquals(r, null) || r != null) continue;
                    ea.revengeEntity = null;
                    ea.revengeTimer = 0;
                    revengeMinute++;
                }
        }
        catch (Exception e)
        {
            next = now + 300f;
            Log.Warning(Tag + "revenge targets: " + e.Message);
            return;
        }
        try
        {
            if (!NavObjectManager.HasInstance) return;
            NavObjectManager m = NavObjectManager.instance;
            List<NavObject> pool = m.removedNavObjectPool;
            List<NavObject> live = m.NavObjectList;
            if (pool == null) return;
            if (!told) { told = true; Log.Out(Tag + "map markers: pooled markers let go of removed entities every " + Every + " s"); }
            pooledSeen = pool.Count;
            for (int i = 0; i < pool.Count; i++)
            {
                NavObject n = pool[i];
                if (n == null || (live != null && live.Contains(n))) continue;
                bool any = false;
                if (!ReferenceEquals(n.trackedEntity, null) && n.trackedEntity == null) { n.trackedEntity = null; any = true; }
                if (!ReferenceEquals(n.OwnerEntity, null) && n.OwnerEntity == null) { n.OwnerEntity = null; any = true; }
                if (!ReferenceEquals(n.trackedTransform, null) && n.trackedTransform == null) { n.trackedTransform = null; any = true; }
                if (any) freedMinute++;
            }
        }
        catch (Exception e)
        {
            next = now + 300f;
            Log.Warning(Tag + "map markers: " + e.Message);
        }
    }

    public static string MinuteText()
    {
        string s = "";
        if (freedMinute > 0) s = "map marker pool let go of " + freedMinute + " removed entities (" + pooledSeen + " markers pooled)";
        if (revengeMinute > 0) s += (s.Length > 0 ? "; " : "") + "revenge targets let go of " + revengeMinute + " removed entities";
        freedMinute = 0;
        revengeMinute = 0;
        return s;
    }
}

// 32. (1.5.4) The game's own transform check, a developer tool left on: the console command "tdbg" (ConsoleCmdTransformDebug)
//     turns it on in its constructor, so it starts with the console in every game ("Creating TransformDebug GameObject" in
//     every log, ours and the friends'). TransformDebug.Update then walks every object of the active scene, 256 a frame, over
//     and over, all game long: it remembers each one's local position, rotation and scale in a weak table and puts back a value
//     that turned NaN or infinite (logged as "[TransformDebug] Invalid local ..." - not once in any of our logs). The walk
//     reads 3 values twice and asks the table for every object, makes a script object for every transform of the world that
//     no script touches otherwise, and keeps an entry for each of them: 560 689 slots in the 1.5.4 test, which the garbage
//     collector looks through again on every pass (a weak table's values are kept only while their keys live). The 1.5.4
//     test, 20 minutes in: 179 991 entries made (27 269 transforms in the scene), 0.26 ms a frame, and a full garbage
//     collection took 870 ms with it, 743 ms without. Its game object is destroyed as soon as the console makes it (main
//     menu, before a world loads); "tdbg" in the console makes a new one, and settings.ini game_transform_check = on keeps
//     it. Console "perffix tdbg" measures it (its frame, the table, a full collection with and without it), then takes it out.
public static class TransformCheckOff
{
    const string Tag = PerfFixesMod.Tag;
    static bool done;
    static float nextLook, worldSince = -1f;

    // taken out as soon as the console makes it (main menu, before a world loads: the game sends no update until then, and
    // the check would walk the whole world while it loads); the update below is a fallback
    public static void Install(Harmony h)
    {
        try
        {
            ConstructorInfo c = AccessTools.Constructor(typeof(ConsoleCmdTransformDebug), Type.EmptyTypes);
            if (c == null) { Log.Out(Tag + "the game's transform check: its console command has changed, it is looked for in the world instead"); return; }
            h.Patch(c, postfix: new HarmonyMethod(AccessTools.Method(typeof(TransformCheckOff), "MadePostfix")));
        }
        catch (Exception e) { Log.Warning(Tag + "the game's transform check: " + e.Message); }
    }

    public static void MadePostfix(ConsoleCmdTransformDebug __instance)
    {
        if (done) return;
        try
        {
            if (Measure.KeepGameTransformCheck) return;   // the update says so once
            GameObject go = __instance.m_empty;
            if (go == null) return;
            done = true;
            UnityEngine.Object.Destroy(go);
            Log.Out(Tag + "the game's transform check (TransformDebug, a developer tool that walks every object of the scene, 256 a frame, all game) taken out as it was made; 'tdbg' in the console turns it on again, settings.ini game_transform_check = on keeps it");
        }
        catch (Exception e) { Log.Warning(Tag + "the game's transform check could not be taken out: " + e.Message); }
    }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (done) return;
        float now = Time.realtimeSinceStartup;
        if (now < nextLook) return;
        nextLook = now + 1f;
        try
        {
            if (Measure.KeepGameTransformCheck) { done = true; Log.Out(Tag + "the game's transform check (TransformDebug) kept: settings.ini game_transform_check = on"); return; }
            TransformDebug[] all = UnityEngine.Object.FindObjectsByType<TransformDebug>(FindObjectsSortMode.None);
            if (all.Length == 0)
            {
                // not made (another game version): stop looking a minute into the first world
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.World != null) { if (worldSince < 0f) worldSince = now; else if (now - worldSince > 60f) done = true; }
                return;
            }
            done = true;
            int slots = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                int n, s;
                Table(all[i], out n, out s);
                slots += s;
                UnityEngine.Object.Destroy(all[i].gameObject);
            }
            Log.Out(Tag + "the game's transform check (TransformDebug, a developer tool that walks every object of the scene, 256 a frame, all game) taken out"
                + (slots > 0 ? " (its table had " + slots + " slots)" : "") + "; 'tdbg' in the console turns it on again, settings.ini game_transform_check = on keeps it");
        }
        catch (Exception e)
        {
            done = true;
            Log.Warning(Tag + "the game's transform check could not be taken out: " + e.Message);
        }
    }

    // entries in use and slots of its weak table (Mono's ConditionalWeakTable: data[] and size)
    static void Table(TransformDebug td, out int used, out int slots)
    {
        used = -1;
        slots = -1;
        object t = td.m_states;
        if (t == null) return;
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo fd = t.GetType().GetField("data", F), fs = t.GetType().GetField("size", F);
        Array a = fd == null ? null : fd.GetValue(t) as Array;
        if (a != null) slots = a.Length;
        if (fs != null && fs.FieldType == typeof(int)) used = (int)fs.GetValue(t);
    }

    // full collections, the fastest of 3 (the first one also frees what piled up)
    static string TimeGc()
    {
        double best = double.MaxValue, sum = 0;
        for (int i = 0; i < 3; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            GC.Collect();
            double ms = (Stopwatch.GetTimestamp() - t0) * Probes.TickMs;
            sum += ms;
            if (ms < best) best = ms;
        }
        DeadEntityCensus.FullCollectionRan(Time.realtimeSinceStartup);
        return "a full garbage collection " + best.ToString("0") + " ms (3 in a row: " + sum.ToString("0") + " ms), heap " + (GC.GetTotalMemory(false) >> 20) + " MB";
    }

    // console "perffix tdbg": what it costs, then out (stops the game for a few seconds)
    public static string Test()
    {
        var sb = new StringBuilder("the game's transform check: ");
        bool was = MeasureAndRemove(sb);
        if (was)
        {
            // its table is garbage now (the references to it were in the method above, off the stack): free it, then time again
            GC.Collect();
            GC.Collect();
            sb.Append("; taken out, then ").Append(TimeGc());
        }
        Log.Out(Tag + sb.ToString());
        return sb.ToString();
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static bool MeasureAndRemove(StringBuilder sb)
    {
        TransformDebug[] all = UnityEngine.Object.FindObjectsByType<TransformDebug>(FindObjectsSortMode.None);
        TransformDebug td = all.Length > 0 ? all[0] : null;
        int transforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
        if (td == null) sb.Append("not running");
        else
        {
            int used, slots;
            Table(td, out used, out slots);
            sb.Append("table ").Append(used).Append(" entries made, ").Append(slots).Append(" slots");
            const int Frames = 60;
            long t0 = Stopwatch.GetTimestamp();
            for (int i = 0; i < Frames; i++) td.Update();
            double ms = (Stopwatch.GetTimestamp() - t0) * Probes.TickMs / Frames;
            sb.Append("; one frame of it ").Append(ms.ToString("0.000")).Append(" ms (").Append(Frames).Append(" frames run here)");
        }
        sb.Append("; ").Append(transforms).Append(" transforms in the scene; ").Append(TimeGc());
        if (td == null) return false;
        for (int i = 0; i < all.Length; i++) if (all[i] != null) UnityEngine.Object.DestroyImmediate(all[i].gameObject);
        done = true;
        return true;
    }
}

// 31. (1.5.4) The game's effect actions and requirements are shared: one object per <triggered_effect> / <requirement> of an
//     entity class, item, buff or perk, used for every entity of that class. An action (MinEventActionTargetedBase: add a
//     buff, set a cvar...) fills its list of targets when it fires and empties it only when it fires the next time; a
//     requirement (TargetedCompareRequirementBase: has buff, perk level, cvar...) keeps the entity it last checked. So the
//     last zombies they dealt with stayed in memory, with all they hold, until the same action or requirement was used
//     for another one, for some classes all game. In the 1.5.4 test that held most of the removed zombies (found with the
//     game's own Mono walk, "perffix deadrefs native"). Every 30 s they let go of entities already destroyed, and every
//     entity's effect context lets go of the last other/instigator it remembers when that one is destroyed. Only references
//     that already read as null to the game are cleared, so nothing that checks them sees a difference. Which objects to
//     look at is noted where the game fills them (a direct-mapped cache, so a repeat costs one compare).
public static class EffectTargets
{
    const string Tag = PerfFixesMod.Tag;
    const float Every = 30f;
    const int CacheSize = 4096;
    static readonly object sync = new object();
    static readonly HashSet<object> noted = new HashSet<object>(new Same());
    static readonly List<object> work = new List<object>();
    static readonly List<object> keep = new List<object>();
    static readonly MinEventActionTargetedBase[] actionCache = new MinEventActionTargetedBase[CacheSize];
    static readonly TargetedCompareRequirementBase[] reqCache = new TargetedCompareRequirementBase[CacheSize];
    static float next;
    static int actionFreed, reqFreed, contextFreed, actionChecks, reqChecks, actionsHeld, reqsHeld;
    static bool installed, told;

    sealed class Same : IEqualityComparer<object>
    {
        public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
        public int GetHashCode(object a) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a); }
    }

    public static void Install(Harmony h)
    {
        int ok = 0;
        try
        {
            MethodInfo m = AccessTools.Method(typeof(MinEventActionTargetedBase), "CanExecute");
            if (m != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(EffectTargets), "ActionPostfix")); ok++; }
            else Log.Out(Tag + "effect targets: MinEventActionTargetedBase.CanExecute not found, actions left as they are");
        }
        catch (Exception e) { Log.Warning(Tag + "effect targets: actions left as they are (" + e.Message + ")"); }
        try
        {
            MethodInfo m = AccessTools.Method(typeof(TargetedCompareRequirementBase), "IsValid");
            if (m != null) { h.Patch(m, postfix: new HarmonyMethod(typeof(EffectTargets), "RequirementPostfix")); ok++; }
            else Log.Out(Tag + "effect targets: TargetedCompareRequirementBase.IsValid not found, requirements left as they are");
        }
        catch (Exception e) { Log.Warning(Tag + "effect targets: requirements left as they are (" + e.Message + ")"); }
        installed = ok > 0;
    }

    // the base check fills the list (subclasses call it first); an action holding targets is noted for the next round
    public static void ActionPostfix(MinEventActionTargetedBase __instance)
    {
        actionChecks++;
        List<EntityAlive> t = __instance.targets;
        if (t == null || t.Count == 0) return;
        int i = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(__instance) & (CacheSize - 1);
        if (ReferenceEquals(actionCache[i], __instance)) return;
        actionCache[i] = __instance;
        lock (sync) noted.Add(__instance);
    }

    // the base check sets target (subclasses call it first, then use it): only noted here, never changed during a check
    public static void RequirementPostfix(TargetedCompareRequirementBase __instance)
    {
        reqChecks++;
        if (ReferenceEquals(__instance.target, null)) return;
        int i = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(__instance) & (CacheSize - 1);
        if (ReferenceEquals(reqCache[i], __instance)) return;
        reqCache[i] = __instance;
        lock (sync) noted.Add(__instance);
    }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (!installed) return;
        float now = Time.realtimeSinceStartup;
        if (now < next) return;
        next = now + Every;
        try
        {
            if (!told) { told = true; Log.Out(Tag + "effect targets: shared effect actions and requirements let go of destroyed entities every " + Every + " s"); }
            work.Clear();
            keep.Clear();
            lock (sync) { foreach (object o in noted) work.Add(o); noted.Clear(); }
            Array.Clear(actionCache, 0, CacheSize);   // what stays noted is added back below; the rest is noted again when used
            Array.Clear(reqCache, 0, CacheSize);
            int aHeld = 0, rHeld = 0;
            for (int i = 0; i < work.Count; i++)
            {
                MinEventActionTargetedBase a = work[i] as MinEventActionTargetedBase;
                if (a != null)
                {
                    List<EntityAlive> t = a.targets;
                    if (t == null) continue;
                    for (int j = t.Count - 1; j >= 0; j--)
                    {
                        EntityAlive e = t[j];
                        if (!ReferenceEquals(e, null) && e == null) { t.RemoveAt(j); actionFreed++; }
                    }
                    if (t.Count > 0) { aHeld++; keep.Add(a); }   // live targets: looked at again next round
                    continue;
                }
                TargetedCompareRequirementBase r = work[i] as TargetedCompareRequirementBase;
                if (r == null) continue;
                EntityAlive te = r.target;
                if (ReferenceEquals(te, null)) continue;
                if (te == null) { r.target = null; reqFreed++; }
                else { rHeld++; keep.Add(r); }
            }
            if (keep.Count > 0) lock (sync) { for (int i = 0; i < keep.Count; i++) noted.Add(keep[i]); }
            work.Clear();
            keep.Clear();
            actionsHeld = aHeld;
            reqsHeld = rHeld;
            GameManager gm = GameManager.Instance;
            World w = gm == null ? null : gm.World;
            List<Entity> list = w != null && w.Entities != null ? w.Entities.list : null;
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                {
                    EntityAlive ea = list[i] as EntityAlive;
                    if (!ReferenceEquals(ea, null)) Context(ea.MinEventContext);
                }
            Context(MinEventParams.CachedEventParam);
        }
        catch (Exception e)
        {
            work.Clear();
            keep.Clear();
            next = now + 300f;
            Log.Warning(Tag + "effect targets: " + e.Message);
        }
    }

    static void Context(MinEventParams p)
    {
        if (p == null) return;
        if (!ReferenceEquals(p.Other, null) && p.Other == null) { p.Other = null; contextFreed++; }
        if (!ReferenceEquals(p.Instigator, null) && p.Instigator == null) { p.Instigator = null; contextFreed++; }
        if (!ReferenceEquals(p.Self, null) && p.Self == null) { p.Self = null; contextFreed++; }
    }

    public static string MinuteText()
    {
        string s = "";
        if (actionFreed + reqFreed + contextFreed > 0)
            s = "effect actions let go of " + actionFreed + " removed entities, requirements of " + reqFreed + ", effect contexts of "
                + contextFreed + " (" + actionsHeld + " actions and " + reqsHeld + " requirements holding live ones; "
                + actionChecks + " action and " + reqChecks + " requirement checks)";
        actionFreed = reqFreed = contextFreed = actionChecks = reqChecks = 0;
        return s;
    }
}

// 30. (1.5.4) Every frame NavObjectManager.Update asked every map/compass marker which of its classes applies
//     (NavObject.HandleActiveNavClass -> IsValidPlayer/IsValidEntity: tracking perk and treasure radius through
//     EffectManager.GetValue with every mod patched into it, cvars, party, quests). In the 1.5.3 test that step made 24-43 MB
//     of garbage a minute, even with no zombie near, more than all entity updates together. Inside that update a marker is
//     asked every 6th frame now (spread over the frames by the marker's key), so a marker icon changes up to ~0.1-0.2 s later
//     (a tracked zombie's icon goes away that much after it dies). A new or reused marker is still asked at once (that call
//     comes from RegisterNavObject, outside the update), and the check whether a marker's entity is gone still runs every frame.
public static class NavClassThrottle
{
    const string Tag = PerfFixesMod.Tag;
    const int Every = 6;
    static bool inUpdate;
    static int run, skipped;

    public static void Install(Harmony h)
    {
        try
        {
            MethodInfo update = AccessTools.Method(typeof(NavObjectManager), "Update");
            MethodInfo check = AccessTools.Method(typeof(NavObject), "HandleActiveNavClass");
            if (update == null || check == null) { Log.Out(Tag + "map markers: class check not found, left as it is"); return; }
            h.Patch(update, prefix: new HarmonyMethod(typeof(NavClassThrottle), "UpdatePrefix"),
                finalizer: new HarmonyMethod(typeof(NavClassThrottle), "UpdateFinalizer"));
            h.Patch(check, prefix: new HarmonyMethod(typeof(NavClassThrottle), "Prefix"));
            Log.Out(Tag + "map markers: which class applies is asked every " + Every + "th frame per marker, not every frame (new markers at once)");
        }
        catch (Exception e)
        {
            inUpdate = false;
            Log.Warning(Tag + "map markers: class check left as it is (" + e.Message + ")");
        }
    }

    public static void UpdatePrefix() { inUpdate = true; }

    public static Exception UpdateFinalizer(Exception __exception)
    {
        inUpdate = false;
        return __exception;
    }

    public static bool Prefix(NavObject __instance)
    {
        if (!inUpdate || __instance == null) return true;
        if (((Time.frameCount + __instance.Key) & 0x7fffffff) % Every != 0) { skipped++; return false; }
        run++;
        return true;
    }

    public static string MinuteText()
    {
        if (run + skipped == 0) return "";
        string s = "map marker class checks " + run + " run, " + skipped + " skipped (each marker every " + Every + "th frame)";
        run = skipped = 0;
        return s;
    }
}

// 16. (1.5.2) The character window (C) shows a 3D copy of the player, built by SDCSUtils.CreateVizUI (the whole character
//     mesh). Every equipment refresh rebuilt it at once, inside the click: one click on an equipment slot refreshes twice,
//     and items moved into the backpack refresh too. With the window open that was 56-298 MB of garbage a minute and UI
//     freezes of 150-843 ms. Here a refresh only marks the preview as changed; the window rebuilds it in its own update, at
//     most once every 0.3 s (the last change always shows). The same for the cosmetics window. The player's own model,
//     the equipment and its events are not touched.
public static class CharacterPreview
{
    const float MinGap = 0.3f;
    static float lastBuild = -10f;
    static readonly HashSet<XUiController> pending = new HashSet<XUiController>();
    static int requests, builds;
    static long buildTicks, maxTicks;

    public static void Install(Harmony h)
    {
        int ok = 0;
        try
        {
            ok += Hook(h, typeof(XUiC_CharacterFrameWindow), "XUiM_PlayerEquipment_HandleRefreshEquipment", "FrameRefresh", "FrameUpdate");
            ok += Hook(h, typeof(XUiC_CharacterCosmeticWindow), "XUiM_PlayerEquipment_HandleRefreshEquipment1", "CosmeticRefresh", "CosmeticUpdate");
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "character preview fix not installed: " + e.Message); return; }
        Log.Out(PerfFixesMod.Tag + (ok > 0 ? "character preview: rebuilt once after equipment changes, at most every " + MinGap + " s (" + ok + " windows)"
            : "character preview not found, its fix is off"));
    }

    static int Hook(Harmony h, Type t, string refresh, string refreshPrefix, string updatePrefix)
    {
        MethodInfo r = AccessTools.Method(t, refresh, new Type[] { typeof(XUiM_PlayerEquipment) });
        MethodInfo u = AccessTools.Method(t, "Update", new Type[] { typeof(float) });
        MethodInfo mk = AccessTools.Method(t, "MakePreview", Type.EmptyTypes);
        if (r == null || u == null || mk == null || u.DeclaringType != t || mk.DeclaringType != t) return 0;
        h.Patch(mk, prefix: new HarmonyMethod(AccessTools.Method(typeof(CharacterPreview), "BuildPrefix")),
            finalizer: new HarmonyMethod(AccessTools.Method(typeof(CharacterPreview), "BuildFinalizer")));
        h.Patch(u, prefix: new HarmonyMethod(AccessTools.Method(typeof(CharacterPreview), updatePrefix)));
        h.Patch(r, prefix: new HarmonyMethod(AccessTools.Method(typeof(CharacterPreview), refreshPrefix)));
        return 1;
    }

    // the refresh handlers: mark the preview instead of building it here (the windows' Update builds it when marked)
    public static bool FrameRefresh(XUiC_CharacterFrameWindow __instance)
    {
        if (__instance.IsOpen) { __instance.isPreviewDirty = true; requests++; }
        return false;
    }

    public static bool CosmeticRefresh(XUiC_CharacterCosmeticWindow __instance)
    {
        if (__instance.IsOpen) { __instance.isPreviewDirty = true; requests++; }
        return false;
    }

    public static void FrameUpdate(XUiC_CharacterFrameWindow __instance) { Gate(__instance, ref __instance.isPreviewDirty, __instance.previewSDCSObj); }

    public static void CosmeticUpdate(XUiC_CharacterCosmeticWindow __instance) { Gate(__instance, ref __instance.isPreviewDirty, __instance.previewSDCSObj); }

    // a preview that exists and was built less than MinGap ago waits; the first build after opening never waits
    static void Gate(XUiController w, ref bool dirty, GameObject built)
    {
        float now = Time.unscaledTime;
        if (dirty)
        {
            if (built != null && now - lastBuild < MinGap) { dirty = false; pending.Add(w); }
            return;
        }
        if (pending.Count > 0 && now - lastBuild >= MinGap && pending.Remove(w)) dirty = true;
    }

    public static void BuildPrefix(XUiController __instance, out long __state)
    {
        __state = Stopwatch.GetTimestamp();
        pending.Remove(__instance);
    }

    public static void BuildFinalizer(long __state)
    {
        long d = Stopwatch.GetTimestamp() - __state;
        builds++;
        buildTicks += d;
        if (d > maxTicks) maxTicks = d;
        lastBuild = Time.unscaledTime;
    }

    public static string MinuteText()
    {
        if (builds == 0 && requests == 0) return "";
        string s = "character preview built " + builds + "x" + (builds > 0 ? " (avg " + Math.Round(buildTicks * Probes.TickMs / builds)
            + " ms, max " + Math.Round(maxTicks * Probes.TickMs) + " ms)" : "") + " for " + requests + " equipment refreshes";
        builds = requests = 0;
        buildTicks = maxTicks = 0;
        return s;
    }
}

// 12. (1.4.9) Packwisely's toolbelt loadout preview sits in the HUD with 2622 UI parts (3 bars of item slots). The game
//     updates every part of an open window every frame whether it is visible or not, and the preview keeps its root
//     open, so all of them were updated every frame (~0.6 ms) also with no extra loadout bars or faded out. The preview's
//     own Update still runs every frame (it decides when to show itself); only the update of its parts (the call to the
//     base XUiController.Update inside it) is left out while nothing of it is shown: not visible, or its fade root hidden,
//     for 3 frames in a row, and not in Packwisely's HUD layout editing.
public static class PackwiselyPreview
{
    const int HiddenFramesBeforeSkip = 3;
    static Func<XUiController, bool> getVisible, getFadeHidden;
    static Func<bool> getEditing;
    static MethodInfo ctrlUpdate, shouldSkip;
    static int inserted;
    static readonly Dictionary<XUiController, int> hiddenFor = new Dictionary<XUiController, int>();
    public static long Skipped, Ran;

    public static void Install(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("Packwisely.Toolbelt.ToolbeltModulePreviewController");
            Type place = AccessTools.TypeByName("Packwisely.Toolbelt.ToolbeltModuleHudPlacementService");
            MethodInfo upd = t == null ? null : AccessTools.Method(t, "Update", new Type[] { typeof(float) });
            PropertyInfo active = place == null ? null : AccessTools.Property(place, "IsActive");
            MethodInfo activeGet = active == null ? null : active.GetGetMethod(true);
            FieldInfo fv = t == null ? null : AccessTools.Field(t, "visible");
            FieldInfo fh = t == null ? null : AccessTools.Field(t, "fadeRootHidden");
            ctrlUpdate = AccessTools.Method(typeof(XUiController), "Update", new Type[] { typeof(float) });
            shouldSkip = AccessTools.Method(typeof(PackwiselyPreview), "ShouldSkip");
            if (upd == null || upd.DeclaringType != t || !typeof(XUiController).IsAssignableFrom(t) || activeGet == null || !activeGet.IsStatic
                || activeGet.ReturnType != typeof(bool) || fv == null || fh == null || fv.FieldType != typeof(bool) || fh.FieldType != typeof(bool)
                || ctrlUpdate == null)
            {
                Log.Out(PerfFixesMod.Tag + "Packwisely toolbelt preview not found, its fix is off");
                return;
            }
            getVisible = Getter(fv);
            getFadeHidden = Getter(fh);
            getEditing = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), activeGet);
            harmony.Patch(upd, transpiler: new HarmonyMethod(AccessTools.Method(typeof(PackwiselyPreview), "Transpiler")));
            if (inserted == 1)
                Log.Out(PerfFixesMod.Tag + "Packwisely toolbelt preview: its parts are not updated while it is not shown");
            else
            {
                harmony.Unpatch(upd, HarmonyPatchType.Transpiler, PerfFixesMod.HarmonyId);
                Log.Out(PerfFixesMod.Tag + "Packwisely toolbelt preview: its update has changed (" + inserted + " places), its fix is off");
            }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "Packwisely toolbelt preview fix not installed: " + e.Message); }
    }

    static Func<XUiController, bool> Getter(FieldInfo f)
    {
        var dm = new DynamicMethod("PerfFixes_get_" + f.Name, typeof(bool), new Type[] { typeof(XUiController) }, f.DeclaringType, true);
        ILGenerator il = dm.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Castclass, f.DeclaringType);
        il.Emit(OpCodes.Ldfld, f);
        il.Emit(OpCodes.Ret);
        return (Func<XUiController, bool>)dm.CreateDelegate(typeof(Func<XUiController, bool>));
    }

    // base.Update(_dt)  ->  if (!PackwiselyPreview.ShouldSkip(this)) base.Update(_dt)
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator gen)
    {
        var codes = new List<CodeInstruction>(instructions);
        inserted = 0;
        for (int i = 2; i < codes.Count - 1; i++)
        {
            CodeInstruction ci = codes[i];
            if (ci.opcode != OpCodes.Call || !ci.Calls(ctrlUpdate)) continue;
            if (codes[i - 2].opcode != OpCodes.Ldarg_0 || codes[i - 1].opcode != OpCodes.Ldarg_1) continue;
            Label after = gen.DefineLabel();
            codes[i + 1].labels.Add(after);
            var first = new CodeInstruction(OpCodes.Ldarg_0);
            first.labels.AddRange(codes[i - 2].labels);
            codes[i - 2].labels.Clear();
            codes.InsertRange(i - 2, new CodeInstruction[] {
                first,
                new CodeInstruction(OpCodes.Call, shouldSkip),
                new CodeInstruction(OpCodes.Brtrue, after) });
            inserted++;
            i += 3;
        }
        return codes;
    }

    public static bool ShouldSkip(XUiController c)
    {
        try
        {
            bool hidden = !getEditing() && (!getVisible(c) || getFadeHidden(c));
            int n;
            hiddenFor.TryGetValue(c, out n);
            n = hidden ? Math.Min(n + 1, 1000) : 0;
            hiddenFor[c] = n;
            if (n > HiddenFramesBeforeSkip) { Skipped++; return true; }
        }
        catch (Exception) { }
        Ran++;
        return false;
    }

    public static string MinuteText()
    {
        long all = Skipped + Ran;
        string s = all == 0 ? "" : "Packwisely toolbelt preview hidden " + Math.Round(100.0 * Skipped / all) + "% of frames (its parts not updated then)";
        Skipped = Ran = 0;
        string p = PackwiselyPouches.MinuteText();
        if (p.Length > 0) s = s.Length > 0 ? s + "; " + p : p;
        string g = PackwiselySettingsSync.MinuteText();
        if (g.Length > 0) s = s.Length > 0 ? s + "; " + g : g;
        return s;
    }
}

// 17. (1.5.2) Packwisely's pouch panels sit in the backpack window (four of them here, ~2 950 UI parts, ~1.3 ms a frame
//     with the backpack open). Only the front one of a stack is shown, yet every panel updated all its parts every frame.
//     As with the toolbelt preview: the panel's own Update still runs every frame (it decides when to show itself, its
//     layout, drag and resize); only the update of its parts is left out while the panel has been hidden 3 frames in a row.
public static class PackwiselyPouches
{
    const int HiddenFramesBeforeSkip = 3;
    static Func<XUiController, bool> getVisible;
    static MethodInfo ctrlUpdate, shouldSkip;
    static int inserted;
    static readonly Dictionary<XUiController, int> hiddenFor = new Dictionary<XUiController, int>();
    static long skipped, ran;

    public static void Install(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("Packwisely.Pouches.PouchPanelWindowController");
            MethodInfo upd = t == null ? null : AccessTools.Method(t, "Update", new Type[] { typeof(float) });
            FieldInfo fv = t == null ? null : AccessTools.Field(t, "visible");
            ctrlUpdate = AccessTools.Method(typeof(XUiController), "Update", new Type[] { typeof(float) });
            shouldSkip = AccessTools.Method(typeof(PackwiselyPouches), "ShouldSkip");
            if (upd == null || upd.DeclaringType != t || !typeof(XUiController).IsAssignableFrom(t) || fv == null || fv.FieldType != typeof(bool) || ctrlUpdate == null)
            {
                Log.Out(PerfFixesMod.Tag + "Packwisely pouch panels not found, their fix is off");
                return;
            }
            var dm = new DynamicMethod("pf_pouchVisible", typeof(bool), new Type[] { typeof(XUiController) }, typeof(PackwiselyPouches), true);
            ILGenerator il = dm.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Castclass, t);
            il.Emit(OpCodes.Ldfld, fv);
            il.Emit(OpCodes.Ret);
            getVisible = (Func<XUiController, bool>)dm.CreateDelegate(typeof(Func<XUiController, bool>));
            harmony.Patch(upd, transpiler: new HarmonyMethod(AccessTools.Method(typeof(PackwiselyPouches), "Transpiler")));
            if (inserted == 1)
                Log.Out(PerfFixesMod.Tag + "Packwisely pouch panels: the parts of a hidden panel are not updated");
            else
            {
                harmony.Unpatch(upd, HarmonyPatchType.Transpiler, PerfFixesMod.HarmonyId);
                Log.Out(PerfFixesMod.Tag + "Packwisely pouch panels: their update has changed (" + inserted + " places), their fix is off");
            }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "Packwisely pouch panel fix not installed: " + e.Message); }
    }

    // base.Update(_dt)  ->  if (!PackwiselyPouches.ShouldSkip(this)) base.Update(_dt)
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator gen)
    {
        var codes = new List<CodeInstruction>(instructions);
        inserted = 0;
        for (int i = 2; i < codes.Count - 1; i++)
        {
            CodeInstruction ci = codes[i];
            if (ci.opcode != OpCodes.Call || !ci.Calls(ctrlUpdate)) continue;
            if (codes[i - 2].opcode != OpCodes.Ldarg_0 || codes[i - 1].opcode != OpCodes.Ldarg_1) continue;
            Label after = gen.DefineLabel();
            codes[i + 1].labels.Add(after);
            var first = new CodeInstruction(OpCodes.Ldarg_0);
            first.labels.AddRange(codes[i - 2].labels);
            codes[i - 2].labels.Clear();
            first.blocks.AddRange(codes[i - 2].blocks);
            codes[i - 2].blocks.Clear();
            codes.InsertRange(i - 2, new CodeInstruction[] {
                first,
                new CodeInstruction(OpCodes.Call, shouldSkip),
                new CodeInstruction(OpCodes.Brtrue, after) });
            inserted++;
            i += 3;
        }
        return codes;
    }

    public static bool ShouldSkip(XUiController c)
    {
        try
        {
            int n;
            hiddenFor.TryGetValue(c, out n);
            n = getVisible(c) ? 0 : Math.Min(n + 1, 1000);
            hiddenFor[c] = n;
            if (n > HiddenFramesBeforeSkip) { skipped++; return true; }
        }
        catch (Exception) { }
        ran++;
        return false;
    }

    public static string MinuteText()
    {
        long all = skipped + ran;
        if (all == 0) return "";
        string s = "Packwisely pouch panels hidden " + Math.Round(100.0 * skipped / all) + "% of panel frames (their parts not updated then)";
        skipped = ran = 0;
        return s;
    }
}

// 7. (1.4.5) Where the frame goes, engine side. Unity runs a fixed list of steps every frame (time and input, physics,
//    the scripts' Update and LateUpdate, animation, rendering, waiting for the last frame to be shown...). Here a time
//    stamp goes in before each step (about 150 a frame, a few hundredths of a millisecond in all). Once a minute the log
//    gets the steps that took the most time per frame, the UI windows that took the most, the renderer's counters (draw
//    calls, triangles, shadow casters) and, where the driver reports it, the GPU's own time. For every frame over 50 ms
//    (a sharp FPS drop) the step that took most of it is counted, and a freeze line names it. Nothing in the game changes.
// 1.5.5: what inside the compass makes its garbage (40 - 100 MB a minute in the multiplayer log of 09.12, 0 - 7 MB in a
// single player world): its markers, the map objects, its own values (bindings) and its parts' updates, once a minute when
// it made 1 MB or took 0.1 ms a frame. Part of the UI measuring (off with it).
public static class CompassParts
{
    static long t0, m0, ts, ms, allT, allM, navT, navM, mapT, mapM, bindT, bindM, navSeen, mapSeen, vm;
    static bool inBind;
    static readonly Dictionary<string, long> byValue = new Dictionary<string, long>();
    static int calls, depth;

    public static void Install()
    {
        try
        {
            Type cw = typeof(XUiC_CompassWindow);
            MethodInfo upd = AccessTools.Method(cw, "Update", new Type[] { typeof(float) });
            MethodInfo nav = AccessTools.Method(cw, "updateNavObjects");
            MethodInfo map = AccessTools.Method(cw, "updateMarkers");
            MethodInfo rb = AccessTools.Method(typeof(XUiController), "RefreshBindings", Type.EmptyTypes);
            if (upd == null || upd.DeclaringType != cw || nav == null || map == null || rb == null)
            {
                Log.Out(PerfFixesMod.Tag + "compass inside: its methods not found, not measured");
                return;
            }
            Measure.Add(upd, true, Hm("UpdatePre"), Hm("UpdatePost"), null);
            Measure.Add(nav, true, Hm("StepPre"), Hm("NavPost"), null);
            Measure.Add(map, true, Hm("StepPre"), Hm("MapPost"), null);
            Measure.Add(rb, true, Hm("BindPre"), Hm("BindPost"), null);
            MethodInfo rv = AccessTools.Method(typeof(BindingInfo), "RefreshValue", Type.EmptyTypes);
            if (rv != null) Measure.Add(rv, true, Hm("ValuePre"), Hm("ValuePost"), null);
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "compass inside not measured: " + e.Message); }
    }

    static HarmonyMethod Hm(string n) { return new HarmonyMethod(AccessTools.Method(typeof(CompassParts), n)); }

    public static void UpdatePre()
    {
        if (++depth != 1) return;
        t0 = Stopwatch.GetTimestamp();
        m0 = Alloc.Now();
    }

    public static void UpdatePost()
    {
        if (depth == 1)
        {
            allT += Stopwatch.GetTimestamp() - t0;
            long d = Alloc.Since(m0);
            if (d > 0) allM += d;
            calls++;
        }
        if (depth > 0) depth--;
    }

    public static void StepPre()
    {
        if (depth != 1) return;
        ts = Stopwatch.GetTimestamp();
        ms = Alloc.Now();
    }

    public static void NavPost()
    {
        if (depth != 1) return;
        navT += Stopwatch.GetTimestamp() - ts;
        long d = Alloc.Since(ms);
        if (d > 0) navM += d;
        if (NavObjectManager.HasInstance) navSeen += NavObjectManager.instance.NavObjectList.Count;
    }

    public static void MapPost(List<MapObject> _mapObjectList)
    {
        if (depth != 1) return;
        mapT += Stopwatch.GetTimestamp() - ts;
        long d = Alloc.Since(ms);
        if (d > 0) mapM += d;
        if (_mapObjectList != null) mapSeen += _mapObjectList.Count;
    }

    public static void BindPre(XUiController __instance)
    {
        if (depth != 1 || !(__instance is XUiC_CompassWindow)) return;
        ts = Stopwatch.GetTimestamp();
        ms = Alloc.Now();
        inBind = true;
    }

    // each of the compass's own values (bindings) while it refreshes them: which one makes the garbage
    public static void ValuePre()
    {
        if (inBind) vm = Alloc.Now();
    }

    public static void ValuePost(BindingInfo __instance)
    {
        if (!inBind || __instance == null) return;
        long d = Alloc.Since(vm);
        if (d <= 0) return;
        string key = (__instance.sourceText ?? "?") + " -> " + (__instance.attributeName ?? "?");
        long v;
        byValue.TryGetValue(key, out v);
        byValue[key] = v + d;
    }

    public static void BindPost(XUiController __instance)
    {
        if (depth != 1 || !(__instance is XUiC_CompassWindow)) return;
        inBind = false;
        bindT += Stopwatch.GetTimestamp() - ts;
        long d = Alloc.Since(ms);
        if (d > 0) bindM += d;
    }

    public static void Write(double tick, int frames)
    {
        try
        {
            if (calls == 0 || frames <= 0 || (allM < 1024 * 1024 && allT * tick / frames < 0.1)) return;
            var sb = new StringBuilder(PerfFixesMod.Tag);
            sb.Append("compass inside, MB this minute (ms/frame): all ").Append(Alloc.Mb(allM)).Append(" (").Append(Ms(allT, tick, frames))
              .Append("); markers ").Append(Alloc.Mb(navM)).Append(" (").Append(Ms(navT, tick, frames)).Append(", ").Append(navSeen / calls).Append(" in the list)")
              .Append("; map objects ").Append(Alloc.Mb(mapM)).Append(" (").Append(Ms(mapT, tick, frames)).Append(", ").Append(mapSeen / calls).Append(" a frame)")
              .Append("; its values ").Append(Alloc.Mb(bindM)).Append(" (").Append(Ms(bindT, tick, frames))
              .Append("); its parts ").Append(Alloc.Mb(Math.Max(0, allM - navM - mapM - bindM))).Append(" (").Append(Ms(Math.Max(0, allT - navT - mapT - bindT), tick, frames)).Append(')');
            if (byValue.Count > 0)
            {
                var vl = new List<KeyValuePair<string, long>>(byValue);
                vl.Sort((a, b) => b.Value.CompareTo(a.Value));
                sb.Append(" | values making most of it:");
                for (int i = 0; i < vl.Count && i < 6; i++) sb.Append(i == 0 ? " " : "; ").Append(vl[i].Key).Append(' ').Append(Alloc.Mb(vl[i].Value));
            }
            Log.Out(sb.ToString());
        }
        finally
        {
            byValue.Clear();
            allT = allM = navT = navM = mapT = mapM = bindT = bindM = navSeen = mapSeen = 0;
            calls = 0;
        }
    }

    static string Ms(long ticks, double tick, int frames) { return (ticks * tick / frames).ToString("0.00"); }
}

public static class FrameParts
{
    public class Stamp { }

    const double DropMs = 50.0;
    static string[] names;
    static long[] cur, sum;
    static long[] curMem, sumMem;   // 1.4.9: bytes allocated in each step (see Alloc)
    static int prev = -1;
    static long prevStamp, frameStart, prevMem;
    static int frames, drops;
    static bool installed;
    static readonly Dictionary<int, double[]> dropBy = new Dictionary<int, double[]>();   // step -> {frames, ms}
    static int lastTop = -1, lastSecond = -1;
    static double lastTopMs, lastSecondMs;

    static readonly Dictionary<string, long> uiBy = new Dictionary<string, long>();
    static MethodInfo ctrlUpdate;
    static int uiReplaced;

    static readonly string[] counterNames = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count" };
    static readonly string[] counterShort = { "draw calls", "batches", "setpass", "triangles", "shadow casters" };
    static ProfilerRecorder[] counters;
    static double[] counterSum;
    static int counterFrames;
    static ProfilerRecorder waitGpu, waitMain;
    static double waitGpuSum, waitMainSum;
    static readonly FrameTiming[] ft = new FrameTiming[1];
    static bool timingOn = true;
    static int timingTries;
    static double gpuSum, cpuMainSum, cpuRenderSum;
    static int timingFrames;

    public static void Install(Harmony harmony)
    {
        try
        {
            PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();
            if (root.subSystemList == null || root.subSystemList.Length == 0) { Log.Out(PerfFixesMod.Tag + "engine timing: no player loop"); return; }
            var nm = new List<string>();
            PlayerLoopSystem[] phases = (PlayerLoopSystem[])root.subSystemList.Clone();
            for (int p = 0; p < phases.Length; p++)
            {
                PlayerLoopSystem[] subs = phases[p].subSystemList;
                if (subs == null || subs.Length == 0) continue;
                string pn = phases[p].type != null ? phases[p].type.Name : "?";
                var list = new List<PlayerLoopSystem>(subs.Length * 2 + 1);
                for (int i = 0; i < subs.Length; i++)
                {
                    list.Add(Marker(nm.Count));
                    nm.Add(pn + "." + (subs[i].type != null ? subs[i].type.Name : "?"));
                    list.Add(subs[i]);
                }
                list.Add(Marker(nm.Count));
                nm.Add(pn + " end");
                phases[p].subSystemList = list.ToArray();
            }
            if (nm.Count < 2) return;
            nm[nm.Count - 1] = "between frames";
            names = nm.ToArray();
            cur = new long[names.Length];
            sum = new long[names.Length];
            curMem = new long[names.Length];
            sumMem = new long[names.Length];
            root.subSystemList = phases;
            PlayerLoop.SetPlayerLoop(root);
            installed = true;
            counters = new ProfilerRecorder[counterNames.Length];
            counterSum = new double[counterNames.Length];
            timing = Measure.EngineOn;
            if (timing) StartRecorders();
            Log.Out(PerfFixesMod.Tag + (timing ? "engine timing on (" + names.Length + " steps per frame)"
                : "engine timing off in settings.ini (its " + names.Length + " step markers are in place, idle)"));
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "engine timing not installed: " + e.Message); }
        try
        {
            ctrlUpdate = AccessTools.Method(typeof(XUiController), "Update", new Type[] { typeof(float) });
            MethodInfo m = AccessTools.Method(typeof(XUi), "OnUpdateDeltaTime");
            if (ctrlUpdate != null && m != null)
            {
                Measure.Add(m, true, null, null, new HarmonyMethod(AccessTools.Method(typeof(FrameParts), "UiTranspiler")));
                Log.Out(PerfFixesMod.Tag + (Measure.UiOn ? "UI time per window on (" + uiReplaced + ")" : "UI time per window off in settings.ini"));
            }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "UI time per window not installed: " + e.Message); }
        try
        {
            // 1.4.6: inside a window group, the time of each window (the group controller's direct children)
            if (ctrlUpdate != null)
            {
                Measure.Add(ctrlUpdate, true, null, null, new HarmonyMethod(AccessTools.Method(typeof(FrameParts), "ChildTranspiler")));
                if (Measure.UiOn) Log.Out(PerfFixesMod.Tag + "UI time per window inside groups on (" + childReplaced + ")");
            }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "UI time inside groups not installed: " + e.Message); }
        CompassParts.Install();
    }

    static PlayerLoopSystem Marker(int k)
    {
        return new PlayerLoopSystem { type = typeof(Stamp), updateDelegate = delegate { OnStamp(k); } };
    }

    // 1.5.1: with the engine timing off the markers only start the measuring switch's work at the start of a frame
    static void OnStamp(int k)
    {
        if (!timing) { if (k == 0) Measure.Step(); return; }
        long now = Stopwatch.GetTimestamp();
        long mem = Alloc.Now();
        if (prev >= 0)
        {
            cur[prev] += now - prevStamp;
            long dm = mem - prevMem;
            if (dm > 0) curMem[prev] += dm;
        }
        prev = k;
        prevStamp = now;
        prevMem = mem;
        if (k == 0) { EndFrame(now); SlowScripts.TakeFrame(); Measure.Step(); }
    }

    static bool timing = true, switchedOn;
    public static bool LoopInstalled { get { return installed; } }
    public static bool Timing { get { return installed && timing; } }

    static void StartRecorders()
    {
        for (int i = 0; i < counterNames.Length; i++)
            try { counters[i] = ProfilerRecorder.StartNew(ProfilerCategory.Render, counterNames[i]); } catch (Exception) { }
        try { waitGpu = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread"); } catch (Exception) { }
        try { waitMain = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Gfx.WaitForGfxCommandsFromMainThread"); } catch (Exception) { }
    }

    static void StopRecorders()
    {
        for (int i = 0; i < counters.Length; i++)
        {
            try { if (counters[i].Valid) counters[i].Dispose(); } catch (Exception) { }
            counters[i] = default(ProfilerRecorder);
        }
        try { if (waitGpu.Valid) waitGpu.Dispose(); } catch (Exception) { }
        try { if (waitMain.Valid) waitMain.Dispose(); } catch (Exception) { }
        waitGpu = default(ProfilerRecorder);
        waitMain = default(ProfilerRecorder);
    }

    // the measuring switch: on again starts with a fresh frame
    public static void SetTiming(bool on)
    {
        if (!installed || on == timing) return;
        timing = on;
        prev = -1;
        frameStart = 0;
        lastTop = lastSecond = -1;
        Array.Clear(cur, 0, cur.Length);
        Array.Clear(curMem, 0, curMem.Length);
        Clear();
        switchedOn = on;
        if (on) StartRecorders(); else StopRecorders();
    }

    static void EndFrame(long now)
    {
        try
        {
            if (frameStart == 0) { frameStart = now; Array.Clear(cur, 0, cur.Length); Array.Clear(curMem, 0, curMem.Length); return; }
            double frameMs = (now - frameStart) * Probes.TickMs;
            frameStart = now;
            for (int i = 0; i < curMem.Length; i++) sumMem[i] += curMem[i];
            Array.Clear(curMem, 0, curMem.Length);
            int top = -1, second = -1;
            for (int i = 0; i < cur.Length; i++)
            {
                long v = cur[i];
                if (v == 0) continue;
                sum[i] += v;
                if (top < 0 || v > cur[top]) { second = top; top = i; }
                else if (second < 0 || v > cur[second]) second = i;
            }
            frames++;
            lastTop = top; lastSecond = second;
            lastTopMs = top >= 0 ? cur[top] * Probes.TickMs : 0;
            lastSecondMs = second >= 0 ? cur[second] * Probes.TickMs : 0;
            if (frameMs >= DropMs && top >= 0)
            {
                drops++;
                double[] d;
                if (!dropBy.TryGetValue(top, out d)) { d = new double[2]; dropBy[top] = d; }
                d[0] += 1; d[1] += lastTopMs;
            }
            Array.Clear(cur, 0, cur.Length);
            if (counters != null)
            {
                for (int i = 0; i < counters.Length; i++) if (counters[i].Valid) counterSum[i] += counters[i].LastValue;
                counterFrames++;
            }
            if (waitGpu.Valid) waitGpuSum += waitGpu.LastValue;
            if (waitMain.Valid) waitMainSum += waitMain.LastValue;
            if (timingOn)
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0.0)
                {
                    gpuSum += ft[0].gpuFrameTime;
                    cpuMainSum += ft[0].cpuMainThreadFrameTime;
                    cpuRenderSum += ft[0].cpuRenderThreadFrameTime;
                    timingFrames++;
                }
                else if (++timingTries > 600 && timingFrames == 0) timingOn = false;   // the driver doesn't report it
            }
        }
        catch (Exception) { }
    }

    // the two steps that took most of the last frame, for a freeze line
    public static string LastFrameText()
    {
        if (!Timing || lastTop < 0) return "";
        string s = names[lastTop] + " " + Math.Round(lastTopMs) + " ms";
        if (lastSecond >= 0 && lastSecondMs >= 5.0) s += ", " + names[lastSecond] + " " + Math.Round(lastSecondMs) + " ms";
        return s;
    }

    static IEnumerable<CodeInstruction> UiTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo repl = AccessTools.Method(typeof(FrameParts), "UiGroup");
        foreach (CodeInstruction ci in instructions)
        {
            if (ci.opcode == OpCodes.Callvirt && ci.Calls(ctrlUpdate)) { ci.opcode = OpCodes.Call; ci.operand = repl; uiReplaced++; }
            yield return ci;
        }
    }

    static IEnumerable<CodeInstruction> ChildTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo repl = AccessTools.Method(typeof(FrameParts), "UiChild");
        foreach (CodeInstruction ci in instructions)
        {
            if (ci.opcode == OpCodes.Callvirt && ci.Calls(ctrlUpdate)) { ci.opcode = OpCodes.Call; ci.operand = repl; childReplaced++; }
            yield return ci;
        }
    }

    static XUiController uiRoot;   // the window group controller being updated
    static readonly Dictionary<XUiController, long> winBy = new Dictionary<XUiController, long>();
    static int childReplaced;

    // XUiController.Update updates its children through here: a child of the group controller is a window, timed;
    // everything deeper (~14 000 parts a frame) only pays a compare
    public static void UiChild(XUiController c, float dt)
    {
        if (uiRoot == null || c.parent != uiRoot) { c.Update(dt); return; }
        long t0 = Stopwatch.GetTimestamp();
        long m0 = Alloc.Now();
        c.Update(dt);
        long d = Stopwatch.GetTimestamp() - t0;
        long dm = Alloc.Since(m0);
        long v;
        winBy.TryGetValue(c, out v);
        winBy[c] = v + d;
        if (dm > 0) { winMemBy.TryGetValue(c, out v); winMemBy[c] = v + dm; }
    }

    static readonly Dictionary<XUiController, long> winMemBy = new Dictionary<XUiController, long>();
    static readonly Dictionary<string, long> uiMemBy = new Dictionary<string, long>();

    static int CountParts(XUiController c, int depth)
    {
        if (c == null || depth > 64) return 0;
        int n = 1;
        List<XUiController> ch = c.children;
        if (ch != null) for (int i = 0; i < ch.Count; i++) n += CountParts(ch[i], depth + 1);
        return n;
    }

    // XUi updates every open window group's controller tree once a frame: timed here per window group
    public static void UiGroup(XUiController c, float dt)
    {
        XUiController outer = uiRoot;
        uiRoot = c;
        long t0 = Stopwatch.GetTimestamp();
        long m0 = Alloc.Now();
        try { c.Update(dt); }
        finally { uiRoot = outer; }
        long d = Stopwatch.GetTimestamp() - t0;
        long dm = Alloc.Since(m0);
        try
        {
            XUiWindowGroup g = c.WindowGroup;
            string id = g != null && g.Id != null ? g.Id : "?";
            long v;
            uiBy.TryGetValue(id, out v);
            uiBy[id] = v + d;
            if (dm > 0) { uiMemBy.TryGetValue(id, out v); uiMemBy[id] = v + dm; }
        }
        catch (Exception) { }
    }

    // the windows inside the costliest window groups (0.3 ms/frame or more), with the number of UI parts each holds
    static void WriteInside(List<KeyValuePair<string, long>> groups, double tick, int frames)
    {
        if (winBy.Count == 0 || frames == 0) return;
        var byGroup = new Dictionary<string, List<KeyValuePair<XUiController, long>>>();
        foreach (KeyValuePair<XUiController, long> kv in winBy)
        {
            XUiWindowGroup g = kv.Key.windowGroup;
            string gid = g != null && g.Id != null ? g.Id : "?";
            List<KeyValuePair<XUiController, long>> l;
            if (!byGroup.TryGetValue(gid, out l)) { l = new List<KeyValuePair<XUiController, long>>(); byGroup[gid] = l; }
            l.Add(kv);
        }
        for (int gi = 0; gi < groups.Count && gi < 3; gi++)
        {
            if (groups[gi].Value * tick / frames < 0.3) break;
            List<KeyValuePair<XUiController, long>> l;
            if (!byGroup.TryGetValue(groups[gi].Key, out l) || l.Count < 2) continue;
            l.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new StringBuilder(PerfFixesMod.Tag);
            sb.Append("UI inside '").Append(groups[gi].Key).Append("' ms/frame: ");
            int shown = 0;
            for (int j = 0; j < l.Count && shown < 10; j++)
            {
                double ms = l[j].Value * tick / frames;
                if (ms < 0.03) break;
                XUiController c = l[j].Key;
                string name = c.viewComponent != null && !string.IsNullOrEmpty(c.viewComponent.ID) ? c.viewComponent.ID : "?";
                Type ct = c.GetType();
                if (ct != typeof(XUiController)) name += "/" + ct.Name;
                if (shown > 0) sb.Append("; ");
                sb.Append(name).Append(' ').Append(ms.ToString("0.00")).Append(" (").Append(CountParts(c, 0)).Append(" parts");
                long wm;
                if (winMemBy.TryGetValue(c, out wm) && wm >= 100 * 1024) sb.Append(", ").Append(Alloc.Mb(wm)).Append(" MB");
                sb.Append(')');
                shown++;
            }
            if (shown > 0) Log.Out(sb.ToString());
        }
    }

    public static void Clear()
    {
        if (sum != null) Array.Clear(sum, 0, sum.Length);
        if (sumMem != null) Array.Clear(sumMem, 0, sumMem.Length);
        frames = drops = 0;
        dropBy.Clear();
        uiBy.Clear();
        winBy.Clear();
        uiMemBy.Clear();
        winMemBy.Clear();
        if (counterSum != null) Array.Clear(counterSum, 0, counterSum.Length);
        counterFrames = 0;
        waitGpuSum = waitMainSum = 0;
        gpuSum = cpuMainSum = cpuRenderSum = 0;
        timingFrames = 0;
    }

    // 1.4.9: where this minute's allocations happened: by step of Unity's frame, and by UI window group
    static void WriteMemory()
    {
        if (sumMem == null) return;
        long total = 0;
        for (int i = 0; i < sumMem.Length; i++) total += sumMem[i];
        if (total <= 0) return;
        var idx = new List<int>();
        for (int i = 0; i < sumMem.Length; i++) if (sumMem[i] >= 512 * 1024) idx.Add(i);
        idx.Sort((a, b) => sumMem[b].CompareTo(sumMem[a]));
        var sb = new StringBuilder(PerfFixesMod.Tag);
        sb.Append("memory ").Append(Alloc.Kind).Append(" this minute, MB: frame steps ").Append(Alloc.Mb(total));
        for (int j = 0; j < idx.Count && j < 10; j++)
            sb.Append(j == 0 ? " (" : "; ").Append(names[idx[j]]).Append(' ').Append(Alloc.Mb(sumMem[idx[j]]));
        if (idx.Count > 0) sb.Append(')');
        if (uiMemBy.Count > 0)
        {
            var ml = new List<KeyValuePair<string, long>>(uiMemBy);
            ml.Sort((a, b) => b.Value.CompareTo(a.Value));
            int shown = 0;
            for (int j = 0; j < ml.Count && shown < 8; j++)
            {
                if (ml[j].Value < 200 * 1024) break;
                sb.Append(shown == 0 ? " | UI window groups: " : "; ").Append(ml[j].Key).Append(' ').Append(Alloc.Mb(ml[j].Value));
                shown++;
            }
        }
        Log.Out(sb.ToString());
    }

    // monitorFrames: the perf monitor's count, for the UI windows while the engine timing is off
    public static void WriteMinute(int monitorFrames)
    {
        double tick = Probes.TickMs;
        if (Timing && frames > 0) WriteEngine(tick);
        else if (Timing && !switchedOn) Log.Out(PerfFixesMod.Tag + "engine: no frames timed (the player loop was replaced by something else)");
        switchedOn = false;
        int f = Timing && frames > 0 ? frames : monitorFrames;
        if (uiBy.Count > 0 && f > 0)
        {
            var ul = new List<KeyValuePair<string, long>>(uiBy);
            ul.Sort((a, b) => b.Value.CompareTo(a.Value));
            var ub = new StringBuilder();
            for (int j = 0; j < ul.Count && j < 10; j++)
            {
                double ms = ul[j].Value * tick / f;
                if (ms < 0.05) break;
                if (ub.Length > 0) ub.Append("; ");
                ub.Append(ul[j].Key).Append(' ').Append(ms.ToString("0.00"));
            }
            if (ub.Length > 0) Log.Out(PerfFixesMod.Tag + "UI windows ms/frame: " + ub);
            try { WriteInside(ul, tick, f); } catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "UI inside groups: " + e.Message); }
        }
        try { CompassParts.Write(tick, f); } catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "compass inside: " + e.Message); }
        Clear();
    }

    static void WriteEngine(double tick)
    {
        var sb = new StringBuilder(PerfFixesMod.Tag);
        sb.Append("engine ms/frame: ");
        var idx = new List<int>();
        for (int i = 0; i < sum.Length; i++) if (sum[i] * tick / frames >= 0.3) idx.Add(i);
        idx.Sort((a, b) => sum[b].CompareTo(sum[a]));
        for (int j = 0; j < idx.Count && j < 10; j++)
        {
            if (j > 0) sb.Append("; ");
            sb.Append(names[idx[j]]).Append(' ').Append((sum[idx[j]] * tick / frames).ToString("0.0"));
        }
        if (drops > 0)
        {
            sb.Append(" | drops over 50 ms ").Append(drops).Append(": ");
            var dl = new List<KeyValuePair<int, double[]>>(dropBy);
            dl.Sort((a, b) => b.Value[0].CompareTo(a.Value[0]));
            for (int j = 0; j < dl.Count && j < 4; j++)
            {
                if (j > 0) sb.Append("; ");
                sb.Append(names[dl[j].Key]).Append(' ').Append((int)dl[j].Value[0]).Append("x avg ")
                  .Append(Math.Round(dl[j].Value[1] / dl[j].Value[0])).Append(" ms");
            }
        }
        if (counterFrames > 0)
            for (int i = 0; i < counters.Length; i++)
            {
                if (!counters[i].Valid || counterSum[i] <= 0) continue;
                double avg = counterSum[i] / counterFrames;
                sb.Append(" | ").Append(counterShort[i]).Append(' ');
                sb.Append(avg >= 1e6 ? (avg / 1e6).ToString("0.0") + "M" : Math.Round(avg).ToString());
            }
        if (counterFrames > 0 && waitGpuSum > 0) sb.Append(" | waiting for GPU ").Append((waitGpuSum / counterFrames / 1e6).ToString("0.0")).Append(" ms");
        if (counterFrames > 0 && waitMainSum > 0) sb.Append(" | render thread idle ").Append((waitMainSum / counterFrames / 1e6).ToString("0.0")).Append(" ms");
        if (timingFrames > 0)
            sb.Append(" | driver: GPU ").Append((gpuSum / timingFrames).ToString("0.0")).Append(" ms, CPU main ")
              .Append((cpuMainSum / timingFrames).ToString("0.0")).Append(", render thread ").Append((cpuRenderSum / timingFrames).ToString("0.0"));
        Log.Out(sb.ToString());
        try { WriteMemory(); } catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "memory by step: " + e.Message); }
    }
}

// 9. (1.4.6) Other mods' costs found in the friends' logs. Each fix looks its mod up by name and stays off (one log line)
//    if the mod is not there or has changed.
public static class OtherMods
{
    const string Tag = PerfFixesMod.Tag;

    public static void Install(Harmony harmony)
    {
        InstallArms(harmony);
        InstallBait(harmony);
        InstallMapPlusVisits(harmony);
        InstallBestiary(harmony);
        InstallQuietCommands(harmony);
        InstallGuitar(harmony);
        InstallTorchArrays(harmony);
        InstallDotCrosshair(harmony);
        InstallAudioNames(harmony);
        InstallAudioOptionsPlus(harmony);
        compassValuesLate = !InstallCompassValues(harmony, false);
        hudValuesLate = !InstallHudValues(harmony, false);
        MoveCompassCheck(harmony, false);
        ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
    }

    // --- CATUI compass values (XUiC_CompassWindowPatch.GetBindingValueInternalPrefix) ---------------------------------------
    // The game refreshes all the compass's bindings every frame (its rotation changes all the time). CATUI adds ~14 of its own
    // (weather, storm, blood moon, world time...): for each one, every frame, it first looks up the weather of the biome the
    // player stands in, then turns a number or an enum into a new string. The compass window made 13-19 MB of garbage a minute
    // in the 1.4.9 log. Those values now are worked out 4 times a second and kept in between; the enemy alert icon
    // (CATUI_playerAlert) is still worked out every frame.
    class Kept { public string Value; public float At; }
    static readonly Dictionary<string, Kept> compassKept = new Dictionary<string, Kept>();
    const float CompassKeep = 0.25f;
    static int compassHits, compassWorked;

    // CATUI may load after this mod: then they are looked for again once in a world (late)
    static bool compassValuesLate, hudValuesLate, valuesTriedLate;

    // false only when CATUI's class is not there (yet)
    static bool InstallCompassValues(Harmony harmony, bool late)
    {
        try
        {
            Type t = AccessTools.TypeByName("XUiC_CompassWindowPatch");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "GetBindingValueInternalPrefix");
            if (m == null) { if (late) Log.Out(Tag + "CATUI compass values not found, that fix is off"); return false; }
            ParameterInfo[] ps = m.GetParameters();
            if (m.ReturnType != typeof(bool) || ps.Length != 4 || ps[0].ParameterType != typeof(string).MakeByRefType()
                || ps[1].ParameterType != typeof(string) || ps[2].ParameterType != typeof(bool).MakeByRefType())
            {
                Log.Out(Tag + "CATUI compass values: the method has changed, that fix is off");
                return true;
            }
            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "CompassPrefix")),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "CompassPostfix")));
            Log.Out(Tag + "CATUI compass: weather, storm and blood moon values worked out 4 times a second, not every frame");
        }
        catch (Exception e) { Log.Warning(Tag + "CATUI compass fix not installed: " + e.Message); }
        return true;
    }

    static bool Keepable(string binding)
    {
        return binding != null && binding.StartsWith("CATUI_", StringComparison.Ordinal) && binding != "CATUI_playerAlert";
    }

    // __0 = the binding's value, __1 = its name, __2 = the binding's result (CATUI's own "__result"); __result = what CATUI's
    // prefix returns (false: it answered, the game's method is skipped)
    // 1.5.5: a postfix runs also when the prefix skipped the method: a value given from here (__state) is not kept again.
    // Before, every such call set its time anew, so a value asked for every frame was never worked out again (the CATUI
    // compass kept the weather, storm, blood moon and world time of the moment it was first asked).
    public static bool CompassPrefix(ref string __0, string __1, ref bool __2, ref bool __result, out bool __state)
    {
        __state = false;
        if (!Keepable(__1)) return true;
        Kept k;
        if (!compassKept.TryGetValue(__1, out k) || Time.unscaledTime - k.At >= CompassKeep) return true;
        __0 = k.Value;
        __2 = true;
        __result = false;
        __state = true;
        compassHits++;
        return false;
    }

    public static void CompassPostfix(ref string __0, string __1, ref bool __2, bool __result, bool __state)
    {
        if (__state || __result || !__2 || !Keepable(__1)) return;
        Kept k;
        if (!compassKept.TryGetValue(__1, out k)) { k = new Kept(); compassKept[__1] = k; }
        k.Value = __0;
        k.At = Time.unscaledTime;
        compassWorked++;
    }

    // --- CATUI HUD bar values (XUiC_HUDStatBarPatch.GetBindingValueInternalPrefix) -------------------------------------------
    // In the 1.4.9 profiler run during a blood moon: 86 calls a frame, 0.30 ms a frame and 20 MB of garbage a minute, the second
    // largest source after Torch. CATUI redraws each HUD bar at least every 10 frames (vehicle bars every frame) and works out
    // every one of its values on it again: game/loot/trader stage, kills, ping, armor and move speed (the game's effect sums),
    // "is the player mounted" by looking up properties by name, numbers turned into new strings. Those values are kept for 0.25 s
    // per bar now. Still worked out every time: the vehicle values (speed, turbo, brake, light), the ammo count, the item in hand
    // and the health number.
    static readonly Dictionary<XUiController, Dictionary<string, Kept>> hudKept = new Dictionary<XUiController, Dictionary<string, Kept>>();
    const float HudKeep = 0.25f;
    static int hudHits, hudWorked;

    static bool InstallHudValues(Harmony harmony, bool late)
    {
        try
        {
            Type t = AccessTools.TypeByName("XUiC_HUDStatBarPatch");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "GetBindingValueInternalPrefix");
            if (m == null) { if (late) Log.Out(Tag + "CATUI HUD bar values not found, that fix is off"); return false; }
            ParameterInfo[] ps = m.GetParameters();
            if (m.ReturnType != typeof(bool) || ps.Length != 4 || ps[0].ParameterType != typeof(string)
                || ps[1].ParameterType != typeof(string).MakeByRefType() || ps[2].ParameterType != typeof(bool).MakeByRefType()
                || !typeof(XUiController).IsAssignableFrom(ps[3].ParameterType))
            {
                Log.Out(Tag + "CATUI HUD bar values: the method has changed, that fix is off");
                return true;
            }
            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "HudPrefix")),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "HudPostfix")));
            Log.Out(Tag + "CATUI HUD bars: stages, kills, ping, armor, speed... worked out 4 times a second, not on every redraw");
        }
        catch (Exception e) { Log.Warning(Tag + "CATUI HUD bar fix not installed: " + e.Message); }
        return true;
    }

    static bool HudKeepable(string b)
    {
        return b != null && b.StartsWith("CATUI_", StringComparison.Ordinal)
            && !b.StartsWith("CATUI_Vehicle", StringComparison.Ordinal) && !b.StartsWith("CATUI_playerActiveItem", StringComparison.Ordinal)
            && b != "CATUI_AmmoMax" && b != "CATUI_playerCurrentLife";
    }

    // __0 = the binding's name, __1 = its value, __2 = the binding's result (CATUI's own "__result"), __3 = the bar;
    // __result = what CATUI's prefix returns (false: it answered, the game's method is skipped)
    // 1.5.5: as on the compass above (__state): before, a bar's stages, kills, ping, armor and speed were not worked out again
    public static bool HudPrefix(string __0, ref string __1, ref bool __2, XUiController __3, ref bool __result, out bool __state)
    {
        __state = false;
        if (__3 == null || !HudKeepable(__0)) return true;
        Dictionary<string, Kept> d;
        Kept k;
        if (!hudKept.TryGetValue(__3, out d) || !d.TryGetValue(__0, out k) || Time.unscaledTime - k.At >= HudKeep) return true;
        __1 = k.Value;
        __2 = true;
        __result = false;
        __state = true;
        hudHits++;
        return false;
    }

    public static void HudPostfix(string __0, ref string __1, ref bool __2, XUiController __3, bool __result, bool __state)
    {
        if (__state || __result || !__2 || __3 == null || !HudKeepable(__0)) return;
        Dictionary<string, Kept> d;
        if (!hudKept.TryGetValue(__3, out d)) { d = new Dictionary<string, Kept>(); hudKept[__3] = d; }
        Kept k;
        if (!d.TryGetValue(__0, out k)) { k = new Kept(); d[__0] = k; }
        k.Value = __1;
        k.At = Time.unscaledTime;
        hudWorked++;
    }

    // --- Sound (Audio.Manager.FrameUpdate and AudioOptionsPlus's postfix on it) ---------------------------------------------
    // In the 1.4.9 log the game's audio step made 30-68 MB of garbage a minute whenever zombies were around (blood moon) and
    // took 1.1 ms a frame. Two things in it run every frame for every sound:
    // - The game (with sound occlusion on): for each looping sound on a zombie or a block it asks Unity for the sound object's
    //   name (a new string each time) and cuts "(Clone)" out of it (another one) to look up the sound's settings. Sound objects
    //   are made and destroyed, never renamed or reused, so the cut name is kept per object.
    // - AudioOptionsPlus: for each playing sound it reads the clip's and the object's names and runs them through ~25 keyword
    //   checks, each of which makes a new array of up to 35 words, to find the sound's volume category. The answer depends only
    //   on the sound object, its clip and the mod's settings, so it is kept per sound object for 1 s (worked out every time
    //   while the mod has a repair/upgrade or sound group context open, as those change the answer). It sets the same volumes.
    static readonly Dictionary<int, string> audioNames = new Dictionary<int, string>();
    static int audioNameSites, audioNameHits, audioNameWorked;
    static bool audioNameChanged;

    static void InstallAudioNames(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("Audio.Manager");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "FrameUpdate", Type.EmptyTypes);
            if (m == null) { Log.Out(Tag + "sound occlusion loop not found, its fix is off"); return; }
            harmony.Patch(m, transpiler: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "AudioNameTranspiler")));
            if (audioNameChanged)
            {
                harmony.Unpatch(m, HarmonyPatchType.Transpiler, PerfFixesMod.HarmonyId);
                Log.Out(Tag + "sound occlusion loop: its code has changed (" + audioNameSites + " name lookups), its fix is off");
                return;
            }
            Log.Out(Tag + "sound occlusion loop: sound object names worked out once per object, not every frame (" + audioNameSites + " places)");
        }
        catch (Exception e) { Log.Warning(Tag + "sound occlusion fix not installed: " + e.Message); }
    }

    // obj.name.Replace("(Clone)", "") -> AudioDataName(obj), in the 4 places of the occlusion loop; anything else: left as it is
    static IEnumerable<CodeInstruction> AudioNameTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var list = new List<CodeInstruction>(instructions);
        MethodInfo getName = AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name");
        MethodInfo replace = AccessTools.Method(typeof(string), "Replace", new Type[] { typeof(string), typeof(string) });
        var sites = new List<int>();
        for (int i = 0; i + 3 < list.Count; i++)
        {
            if ((list[i].opcode == OpCodes.Callvirt || list[i].opcode == OpCodes.Call) && Equals(list[i].operand, getName)
                && list[i + 1].opcode == OpCodes.Ldstr && (list[i + 1].operand as string) == "(Clone)"
                && list[i + 2].opcode == OpCodes.Ldstr && (list[i + 2].operand as string) == ""
                && (list[i + 3].opcode == OpCodes.Callvirt || list[i + 3].opcode == OpCodes.Call) && Equals(list[i + 3].operand, replace))
                sites.Add(i);
        }
        audioNameSites = sites.Count;
        audioNameChanged = sites.Count != 4;
        if (audioNameChanged) return list;
        MethodInfo kept = AccessTools.Method(typeof(OtherMods), "AudioDataName");
        foreach (int i in sites)
        {
            list[i].opcode = OpCodes.Call;
            list[i].operand = kept;
            for (int k = 1; k <= 3; k++) { list[i + k].opcode = OpCodes.Nop; list[i + k].operand = null; }
        }
        return list;
    }

    public static string AudioDataName(UnityEngine.Object o)
    {
        int id = o.GetInstanceID();
        string s;
        if (audioNames.TryGetValue(id, out s)) { audioNameHits++; return s; }
        s = o.name.Replace("(Clone)", "");
        if (audioNames.Count >= 4096) audioNames.Clear();
        audioNames[id] = s;
        audioNameWorked++;
        return s;
    }

    delegate bool AopResolve(string clip, string source, string group, Entity contextEntity, out float absoluteVolume, AudioSource sourceObject);
    class AopKept { public AudioClip Clip; public bool Hit; public float Volume, At; }
    static readonly Dictionary<int, AopKept> aopKept = new Dictionary<int, AopKept>();
    static AopResolve aopResolve;
    static Func<bool> aopEnabled;
    static Dictionary<int, float> aopOriginal, aopForced;
    static FieldInfo aopRepairField, aopBasisField, aopGroupField;
    static ICollection aopRepair, aopBasis, aopGroup;
    static float aopLook;
    static bool aopBroken;
    static int aopHits, aopWorked;

    static void InstallAudioOptionsPlus(Harmony harmony)
    {
        try
        {
            Type rt = AccessTools.TypeByName("AudioOptionsPlus.AudioOptionsPlusRuntime");
            Type ct = AccessTools.TypeByName("AudioOptionsPlus.AudioOptionsPlusConfig");
            MethodInfo m = rt == null ? null : AccessTools.Method(rt, "EnforceAugerOverridePerFrame", Type.EmptyTypes);
            if (m == null || ct == null) { Log.Out(Tag + "AudioOptionsPlus not found, its fix is off"); return; }
            MethodInfo resolve = AccessTools.Method(rt, "TryResolveCategoryOverride");
            MethodInfo enabled = AccessTools.PropertyGetter(ct, "Enabled");
            FieldInfo orig = AccessTools.Field(rt, "OriginalVolumesBySourceId"), forced = AccessTools.Field(rt, "ForcedSourceVolumesById");
            aopRepairField = AccessTools.Field(rt, "_repairActionContext");
            aopBasisField = AccessTools.Field(rt, "_soundBasisContext");
            aopGroupField = AccessTools.Field(rt, "_soundGroupContext");
            if (resolve == null || enabled == null || orig == null || forced == null || aopRepairField == null || aopBasisField == null)
            {
                Log.Out(Tag + "AudioOptionsPlus: its code has changed, its fix is off");
                return;
            }
            aopResolve = (AopResolve)Delegate.CreateDelegate(typeof(AopResolve), resolve);
            aopEnabled = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), enabled);
            aopOriginal = orig.GetValue(null) as Dictionary<int, float>;
            aopForced = forced.GetValue(null) as Dictionary<int, float>;
            if (aopOriginal == null || aopForced == null) { Log.Out(Tag + "AudioOptionsPlus: its code has changed, its fix is off"); return; }
            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "AopPrefix")));
            Log.Out(Tag + "AudioOptionsPlus: each sound's volume category worked out once a second, not every frame");
        }
        catch (Exception e) { Log.Warning(Tag + "AudioOptionsPlus fix not installed: " + e.Message); }
    }

    // the same as AudioOptionsPlusRuntime.EnforceAugerOverridePerFrame, with the category answer kept per sound object for 1 s
    public static bool AopPrefix()
    {
        if (aopBroken) return true;
        try
        {
            if (!aopEnabled()) return false;
            List<AudioSource> list = global::Audio.Manager.playingAudioSources;
            if (list == null || list.Count == 0) return false;
            float now = Time.unscaledTime;
            if ((aopRepair == null || aopBasis == null || (aopGroup == null && aopGroupField != null)) && now >= aopLook)
            {
                aopLook = now + 1f;   // the mod makes these when first needed and only clears them after that
                aopRepair = aopRepairField.GetValue(null) as ICollection;
                aopBasis = aopBasisField.GetValue(null) as ICollection;
                if (aopGroupField != null) aopGroup = aopGroupField.GetValue(null) as ICollection;
            }
            bool live = (aopRepair != null && aopRepair.Count > 0) || (aopBasis != null && aopBasis.Count > 0)
                || (aopGroup != null && aopGroup.Count > 0);
            for (int i = 0; i < list.Count; i++)
            {
                AudioSource src = list[i];
                if (src == null) continue;
                int id = src.GetInstanceID();
                AudioClip clip = src.clip;
                AopKept k = null;
                bool hit;
                float vol;
                if (!live && aopKept.TryGetValue(id, out k) && ReferenceEquals(k.Clip, clip) && now - k.At < 1f)
                {
                    hit = k.Hit;
                    vol = k.Volume;
                    aopHits++;
                }
                else
                {
                    string clipName = clip != null ? (clip.name ?? string.Empty) : string.Empty;
                    string sourceName = src.name ?? string.Empty;
                    hit = aopResolve(clipName, sourceName, string.Empty, null, out vol, src);
                    aopWorked++;
                    if (!live)
                    {
                        if (k == null)
                        {
                            if (aopKept.Count >= 2048) aopKept.Clear();
                            k = new AopKept();
                            aopKept[id] = k;
                        }
                        k.Clip = clip;
                        k.Hit = hit;
                        k.Volume = vol;
                        k.At = now;
                    }
                }
                float original;
                if (hit)
                {
                    if (!aopOriginal.TryGetValue(id, out original)) { original = src.volume; aopOriginal[id] = original; }
                    float v = Mathf.Clamp01(original * vol);
                    src.volume = v;
                    aopForced[id] = v;
                }
                else
                {
                    aopForced.Remove(id);
                    if (aopOriginal.TryGetValue(id, out original)) { src.volume = original; aopOriginal.Remove(id); }
                }
            }
            return false;
        }
        catch (Exception e)
        {
            aopBroken = true;
            Log.Warning(Tag + "AudioOptionsPlus fix: " + e.Message + "; the mod's own code runs again");
            return true;
        }
    }

    // --- DotCrosshair (DotCrosshair.Harmony.Patch.HoldingRangedWeapon) ----------------------------------------------------
    // Before drawing its dot (every frame) it asks whether the held item is a ranged weapon: for each action of the item it
    // splits the item's tag string, builds lambdas and debug strings nobody reads. ~6 KB of garbage a frame, 14 MB a minute
    // in the 1.4.9 profiler run, the second largest source after Torch. The answer depends only on the item's type, so it is
    // worked out once each time another type of item is taken in hand.
    static ItemClass dotClass;
    static bool dotRanged;

    static void InstallDotCrosshair(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("DotCrosshair.Harmony.Patch");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "HoldingRangedWeapon", new Type[] { typeof(EntityPlayerLocal) });
            if (m == null || m.ReturnType != typeof(bool)) { Log.Out(Tag + "DotCrosshair not found, its fix is off"); return; }
            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "DotPrefix")),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "DotPostfix")));
            Log.Out(Tag + "DotCrosshair: 'is it a ranged weapon' is worked out once per held item type, not every frame");
        }
        catch (Exception e) { Log.Warning(Tag + "DotCrosshair fix not installed: " + e.Message); }
    }

    public static bool DotPrefix(EntityPlayerLocal __0, ref bool __result, out ItemClass __state)
    {
        __state = null;
        ItemClass ic = null;
        try
        {
            Inventory inv = __0 == null ? null : __0.inventory;
            ItemValue iv = inv == null ? null : inv.holdingItemItemValue;
            ic = iv == null ? null : iv.ItemClass;
        }
        catch (Exception) { }
        if (ic == null) return true;
        if (ReferenceEquals(ic, dotClass)) { __result = dotRanged; return false; }
        __state = ic;
        return true;
    }

    public static void DotPostfix(bool __result, ItemClass __state)
    {
        if (__state == null) return;
        dotRanged = __result;
        dotClass = __state;
    }

    // --- Torch light renderer (Torch.Lights.ShadowCaching.TorchLightRenderer.OnPreRender) -----------------------------------
    // Every frame, before the main camera renders, it makes a new array for 256 lights (108 bytes each) and one for the light
    // shadows: 29 KB of garbage a frame, ~60-70 MB a minute, the biggest single source in the 1.4.9 measurements (and the GC
    // that runs once a minute freezes the game for 110-230 ms). It fills every element of both arrays each frame (the lights
    // it uses, then zeros up to the end) and hands them to the GPU at once, so the same arrays can serve every frame. Here
    // those two "new" (and a 1-element one) take an array kept from the last frame instead.
    static int torchReplaced;
    static bool torchChanged;
    static readonly object[] reuseSlots = new object[4];

    static void InstallTorchArrays(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("Torch.Lights.ShadowCaching.TorchLightRenderer");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "OnPreRender", Type.EmptyTypes);
            if (m == null) { Log.Out(Tag + "Torch light renderer not found, its fix is off"); return; }
            var tr = new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "TorchTranspiler"));
            harmony.Patch(m, transpiler: tr);
            if (torchChanged || torchReplaced < 2)
            {
                harmony.Unpatch(m, HarmonyPatchType.Transpiler, PerfFixesMod.HarmonyId);
                Log.Out(Tag + "Torch light renderer: its code has changed, its fix is off");
                return;
            }
            // 1.5.1: settings.ini can turn it off (and on again while playing)
            bool on = Measure.TorchFixOn;
            if (!on) harmony.Unpatch(m, HarmonyPatchType.Transpiler, PerfFixesMod.HarmonyId);
            Measure.AddTorch(m, tr, on);
            Log.Out(Tag + (on ? "Torch light renderer: light and shadow lists reused every frame, not made anew (" + torchReplaced + " arrays)"
                : "Torch light renderer fix off in settings.ini"));
        }
        catch (Exception e) { Log.Warning(Tag + "Torch fix not installed: " + e.Message); }
    }

    static IEnumerable<CodeInstruction> TorchTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var list = new List<CodeInstruction>(instructions);
        torchReplaced = 0;
        torchChanged = false;
        int light = -1, shadow = -1, one = -1;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].opcode != OpCodes.Newarr) continue;
            Type et = list[i].operand as Type;
            if (et == null) continue;
            if (et.Name == "TorchLightData") { if (light >= 0) torchChanged = true; light = i; }
            else if (et.Name == "TorchShadowData") { if (shadow >= 0) torchChanged = true; shadow = i; }
            else if (et == typeof(uint)) { if (one >= 0) torchChanged = true; one = i; }
        }
        if (light < 0 || shadow < 0) torchChanged = true;
        if (torchChanged) return list;   // left as it is; the installer takes the patch off again
        MethodInfo reuse = AccessTools.Method(typeof(OtherMods), "Reuse");
        MethodInfo reuseCleared = AccessTools.Method(typeof(OtherMods), "ReuseCleared");
        // from the end, so the indexes found stay right while instructions are inserted
        var sites = new List<int> { light, shadow };
        if (one >= 0) sites.Add(one);
        sites.Sort();
        for (int s = sites.Count - 1; s >= 0; s--)
        {
            int i = sites[s];
            Type et = (Type)list[i].operand;
            int slot = i == light ? 0 : i == shadow ? 1 : 2;
            MethodInfo call = (i == one ? reuseCleared : reuse).MakeGenericMethod(et);
            // newarr T (count on the stack) -> ldc.i4 slot; call Reuse<T>(count, slot)
            var ld = new CodeInstruction(OpCodes.Ldc_I4, slot);
            ld.labels.AddRange(list[i].labels);
            list[i].labels.Clear();
            ld.blocks.AddRange(list[i].blocks);
            list[i].blocks.Clear();
            list[i].opcode = OpCodes.Call;
            list[i].operand = call;
            list.Insert(i, ld);
            torchReplaced++;
        }
        return list;
    }

    // the array kept for this call site if it has the length asked for, else a new one that is kept from then on
    public static T[] Reuse<T>(int n, int slot)
    {
        T[] a = reuseSlots[slot] as T[];
        if (a == null || a.Length != n) { a = new T[n]; reuseSlots[slot] = a; }
        return a;
    }

    // the same, all zeros like a new array (for the small one whose contents the code may not write)
    public static T[] ReuseCleared<T>(int n, int slot)
    {
        T[] a = Reuse<T>(n, slot);
        Array.Clear(a, 0, a.Length);
        return a;
    }

    // --- Playable Guitar NPC check (GuitarFPV.NpcGuitar.HasGuitar), host side -------------------------------------------
    // Every 0.5 s it asks every animal, trader, NPC and vehicle near the players whether it holds a guitar, looking up a field
    // "lootContainer" by name on the entity's type. Most types have none; Harmony then writes a warning every time (10 500
    // lines in 2 hours in the host's log). The field and property lookups in that check are remembered per type, quietly.
    static int guitarReplaced;
    static readonly Dictionary<string, FieldInfo> guitarFields = new Dictionary<string, FieldInfo>();
    static readonly Dictionary<string, PropertyInfo> guitarProps = new Dictionary<string, PropertyInfo>();
    const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    static void InstallGuitar(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("GuitarFPV.NpcGuitar");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "HasGuitar", new Type[] { typeof(EntityAlive) });
            if (m == null) { Log.Out(Tag + "Playable Guitar NPC check not found, its fix is off"); return; }
            harmony.Patch(m, transpiler: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "GuitarTranspiler")));
            Log.Out(Tag + "Playable Guitar: NPC guitar check looks fields up once per type, no more 'lootContainer' warnings ("
                + guitarReplaced + " lookups)");
        }
        catch (Exception e) { Log.Warning(Tag + "Playable Guitar fix not installed: " + e.Message); }
    }

    static IEnumerable<CodeInstruction> GuitarTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo field = AccessTools.Method(typeof(AccessTools), "Field", new Type[] { typeof(Type), typeof(string) });
        MethodInfo prop = AccessTools.Method(typeof(AccessTools), "Property", new Type[] { typeof(Type), typeof(string) });
        MethodInfo myField = AccessTools.Method(typeof(OtherMods), "QuietField");
        MethodInfo myProp = AccessTools.Method(typeof(OtherMods), "QuietProperty");
        foreach (CodeInstruction ci in instructions)
        {
            if (field != null && ci.Calls(field)) { ci.opcode = OpCodes.Call; ci.operand = myField; guitarReplaced++; }
            else if (prop != null && ci.Calls(prop)) { ci.opcode = OpCodes.Call; ci.operand = myProp; guitarReplaced++; }
            yield return ci;
        }
    }

    // the same search as AccessTools.Field / Property (the type, then its base types), remembered, without the warning
    public static FieldInfo QuietField(Type type, string name)
    {
        if (type == null || name == null) return null;
        string key = type.AssemblyQualifiedName + "|" + name;
        lock (guitarFields)
        {
            FieldInfo f;
            if (guitarFields.TryGetValue(key, out f)) return f;
            for (Type t = type; t != null && f == null; t = t.BaseType) f = t.GetField(name, AllMembers);
            guitarFields[key] = f;
            return f;
        }
    }

    public static PropertyInfo QuietProperty(Type type, string name)
    {
        if (type == null || name == null) return null;
        string key = type.AssemblyQualifiedName + "|" + name;
        lock (guitarProps)
        {
            PropertyInfo p;
            if (guitarProps.TryGetValue(key, out p)) return p;
            for (Type t = type; t != null && p == null; t = t.BaseType)
            {
                try { p = t.GetProperty(name, AllMembers); }
                catch (AmbiguousMatchException) { p = null; break; }
            }
            guitarProps[key] = p;
            return p;
        }
    }

    public static string MinuteText()
    {
        var sb = new StringBuilder();
        if (armErrors > 0)
            sb.Append("Close Quarters arms ").Append(armErrors).Append(" errors caught, arms bound anew ").Append(armRebinds).Append("x");
        if (baitScans + baitSkipped > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("FNS bait AI ").Append(baitScans).Append(" food scans, ").Append(baitSkipped)
              .Append(" skipped (found nothing there a moment ago)");
        }
        if (mapPlusSkipped > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("MapPlus POI checks skipped ").Append(mapPlusSkipped);
            mapPlusSkipped = 0;
        }
        if (bestiarySaves > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("Dismember bestiary saved ").Append(bestiarySaves).Append("x");
            if (bestiaryCopied > 0) sb.Append(" (").Append(bestiaryCopied).Append(" by copying)");
        }
        if (compassHits > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("CATUI compass values ").Append(compassWorked).Append(" worked out, ").Append(compassHits).Append(" kept");
        }
        if (hudHits > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("CATUI HUD bar values ").Append(hudWorked).Append(" worked out, ").Append(hudHits).Append(" kept");
        }
        if (audioNameHits > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("sound names ").Append(audioNameWorked).Append(" worked out, ").Append(audioNameHits).Append(" kept");
        }
        if (aopHits > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("AudioOptionsPlus sound categories ").Append(aopWorked).Append(" worked out, ").Append(aopHits).Append(" kept");
        }
        armErrors = armRebinds = baitScans = baitSkipped = 0;
        bestiarySaves = bestiaryCopied = 0;
        compassHits = compassWorked = hudHits = hudWorked = 0;
        audioNameHits = audioNameWorked = aopHits = aopWorked = 0;
        string weak = WeakTables.MinuteText();
        if (weak.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(weak); }
        string inv = InventoryFixes.MinuteText();
        if (inv.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(inv); }
        string pw = PackwiselyPreview.MinuteText();
        if (pw.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(pw); }
        string cp = CharacterPreview.MinuteText();
        if (cp.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(cp); }
        string sr = SlotRedrawLoop.MinuteText();
        if (sr.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(sr); }
        string ct = CompassTimeValues.MinuteText();
        if (ct.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(ct); }
        string sc = SCoreFixes.MinuteText();
        if (sc.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(sc); }
        string dr = DismemberFixes.MinuteText();
        if (dr.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(dr); }
        string ew = EntityWait.MinuteText();
        if (ew.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(ew); }
        string mk = DeadEntityRefs.MinuteText();
        if (mk.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(mk); }
        string et = EffectTargets.MinuteText();
        if (et.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(et); }
        string ra = RunawayListFix.MinuteText();
        if (ra.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(ra); }
        string nc = NavClassThrottle.MinuteText();
        if (nc.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(nc); }
        string hd = DeadEntityCensus.MinuteText();
        if (hd.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(hd); }
        string pk = ParkourFixes.MinuteText();
        if (pk.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(pk); }
        return sb.ToString();
    }

    // --- Dismember Randomizer bestiary (DRBestiary.Flush) -----------------------------------------------------------------
    // Every 2 s, if the kill journal changed (every kill, every entry the server sends), it rebuilt the whole journal as XML
    // and wrote it on the main thread (6-25 ms). It saves to a .tmp file and swaps it in with File.Replace; in MO2's virtual
    // folder File.Replace fails, the journal stays "changed" and the 12 KB write failed again every 2 s for the whole game.
    // Here: if File.Replace fails, the file is copied over instead; a save runs at most every 30 s (always when leaving).
    const float BestiaryEvery = 30f;
    static float bestiaryNext;
    static bool bestiaryLeaving, bestiaryTold;
    static int bestiarySaves, bestiaryCopied;

    static void InstallBestiary(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("DRBestiary");
            MethodInfo flush = t == null ? null : AccessTools.Method(t, "Flush", Type.EmptyTypes);
            if (flush == null) { Log.Out(Tag + "Dismember bestiary not found, its save fix is off"); return; }
            MethodInfo shutdown = AccessTools.Method(t, "Shutdown");
            if (shutdown != null)
                harmony.Patch(shutdown, new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "BestiaryLeavingPrefix")),
                    finalizer: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "BestiaryLeavingFinalizer")));
            harmony.Patch(flush, new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "BestiaryFlushPrefix")),
                transpiler: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "BestiaryTranspiler")));
            Log.Out(Tag + "Dismember bestiary: save every " + BestiaryEvery + " s at most" + (shutdown != null ? " and when leaving" : "")
                + ", file swap fix " + (bestiaryReplaced > 0 ? "on" : "not found"));
        }
        catch (Exception e) { Log.Warning(Tag + "Dismember bestiary fix not installed: " + e.Message); }
    }

    static int bestiaryReplaced;

    static IEnumerable<CodeInstruction> BestiaryTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo replace = AccessTools.Method(typeof(System.IO.File), "Replace", new Type[] { typeof(string), typeof(string), typeof(string) });
        MethodInfo safe = AccessTools.Method(typeof(OtherMods), "SafeReplace");
        foreach (CodeInstruction ci in instructions)
        {
            if (replace != null && ci.Calls(replace)) { ci.opcode = OpCodes.Call; ci.operand = safe; bestiaryReplaced++; }
            yield return ci;
        }
    }

    public static void BestiaryLeavingPrefix() { bestiaryLeaving = true; }
    public static void BestiaryLeavingFinalizer() { bestiaryLeaving = false; }

    public static bool BestiaryFlushPrefix()
    {
        if (bestiaryLeaving) return true;
        float now = Time.realtimeSinceStartup;
        if (now < bestiaryNext && bestiaryNext - now <= BestiaryEvery) return false;
        bestiaryNext = now + BestiaryEvery;
        return true;
    }

    public static void SafeReplace(string src, string dst, string bak)
    {
        try { System.IO.File.Replace(src, dst, bak); bestiarySaves++; return; }
        catch (Exception e)
        {
            try
            {
                if (System.IO.File.Exists(dst)) System.IO.File.Copy(dst, bak, true);
                System.IO.File.Copy(src, dst, true);
                System.IO.File.Delete(src);
            }
            catch (Exception) { throw e; }
            bestiarySaves++;
            bestiaryCopied++;
            if (!bestiaryTold)
            {
                bestiaryTold = true;
                Log.Out(Tag + "Dismember bestiary: its journal could not be swapped in (" + e.GetType().Name + "), saved by copying instead");
            }
        }
    }

    // --- console lines for the bestiary entries the server sends ---------------------------------------------------------
    // The server sends every journal entry as a console command ("drbestiaryreceive <long base64>"), and the game prints
    // "Executing command ..." for each: hundreds of long lines on joining and after kills. Only these are not printed.
    static void InstallQuietCommands(Harmony harmony)
    {
        try
        {
            MethodInfo m = AccessTools.Method(typeof(SdtdConsole), "executeCommand", new Type[] { typeof(string), typeof(CommandSenderInfo) });
            if (m == null || AccessTools.Field(typeof(SdtdConsole), "hideCommandExecutionLog") == null)
            { Log.Out(Tag + "console: quiet bestiary lines not installed (method not found)"); return; }
            harmony.Patch(m, new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "QuietPrefix")),
                finalizer: new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "QuietFinalizer")));
        }
        catch (Exception e) { Log.Warning(Tag + "console: quiet bestiary lines not installed: " + e.Message); }
    }

    public static void QuietPrefix(SdtdConsole __instance, string _command, out int __state)
    {
        __state = int.MinValue;
        if (__instance == null || _command == null || !_command.StartsWith("drbestiaryreceive", StringComparison.OrdinalIgnoreCase)) return;
        __state = __instance.hideCommandExecutionLog;
        __instance.hideCommandExecutionLog = 3;
    }

    public static void QuietFinalizer(SdtdConsole __instance, int __state)
    {
        if (__state != int.MinValue && __instance != null) __instance.hideCommandExecutionLog = __state;
    }

    // --- Close Quarters - Melee Overhaul (MeleeProto.PackArms) ---------------------------------------------------------
    // It keeps the arm bones it poses and checks only the first and the last one; when the player model is rebuilt
    // (teleport, respawn, some armor) a bone in between is gone and its LateUpdate threw every frame from then on.
    static MethodInfo armsRebind;
    static int armErrors, armRebinds;
    static float armRebindAt = -10f;
    static bool armTold;

    static void InstallArms(Harmony harmony)
    {
        try
        {
            Type pa = AccessTools.TypeByName("MeleeProto.PackArms");
            if (pa == null) { Log.Out(Tag + "Close Quarters arms not found, its guard is off"); return; }
            armsRebind = AccessTools.Method(pa, "Rebind", Type.EmptyTypes);
            var fin = new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "ArmsFinalizer"));
            int n = 0;
            foreach (string name in new string[] { "Tick", "Finish" })
            {
                MethodInfo m = AccessTools.Method(pa, name, Type.EmptyTypes);
                if (m == null) continue;
                harmony.Patch(m, finalizer: fin);
                n++;
            }
            Log.Out(Tag + "Close Quarters arms guard on (" + n + " of 2" + (armsRebind == null ? ", no rebind" : "") + ")");
        }
        catch (Exception e) { Log.Warning(Tag + "Close Quarters arms guard not installed: " + e.Message); }
    }

    public static Exception ArmsFinalizer(Exception __exception)
    {
        if (__exception == null) return null;
        if (!(__exception is NullReferenceException) && !(__exception is MissingReferenceException)) return __exception;
        armErrors++;
        float now = Time.time;
        if (now - armRebindAt >= 1f || now < armRebindAt)
        {
            armRebindAt = now;
            try { if (armsRebind != null) { armsRebind.Invoke(null, null); armRebinds++; } } catch (Exception) { }
        }
        if (!armTold)
        {
            armTold = true;
            Log.Out(Tag + "Close Quarters arms: a bone it held is gone (the player model changed), arms bound anew; "
                + "such errors are no longer printed, they are counted once a minute");
        }
        return null;
    }

    // --- FNS Bait Bags and Baited Mines (EatBlockStickyPatches.TryFindNearestFood), host / server only ---------------
    // Every zombie's "eat block" AI task asks several times a second for the nearest bait: first the bait the mod tracks
    // (placed bait, a handful of positions), then every block in a 30 m circle, 5 blocks high (~14 000 blocks, ~1 ms).
    // When that found nothing, the same zombie is not scanned again for 4 s unless it moved 4 m or tracked bait is near.
    struct BaitMiss { public float T; public Vector3 Pos; }
    static readonly Dictionary<int, BaitMiss> baitMiss = new Dictionary<int, BaitMiss>();
    static readonly List<int> baitOld = new List<int>();
    static Dictionary<Vector3i, float> baitTracked;
    static float baitPruneAt;
    static int baitScans, baitSkipped;
    const float BaitMissSeconds = 4f, BaitMoveSqr = 16f;

    static void InstallBait(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("EatBlockStickyPatches");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "TryFindNearestFood");
            if (m == null) { Log.Out(Tag + "FNS bait AI not found, its scan cache is off"); return; }
            Type tr = AccessTools.TypeByName("BaitLureTracker");
            FieldInfo f = tr == null ? null : AccessTools.Field(tr, "Tracked");
            baitTracked = f == null ? null : f.GetValue(null) as Dictionary<Vector3i, float>;
            if (baitTracked == null) { Log.Out(Tag + "FNS bait AI: its bait list not found, scan cache is off"); return; }
            harmony.Patch(m, new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "BaitPrefix")),
                new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "BaitPostfix")));
            Log.Out(Tag + "FNS bait AI: food scan cache on");
        }
        catch (Exception e) { Log.Warning(Tag + "FNS bait scan cache not installed: " + e.Message); }
    }

    public static bool BaitPrefix(EntityAlive entity, float radius, ref Vector3i best, ref bool __result, out bool __state)
    {
        __state = true;
        try
        {
            if (entity == null || Thread.CurrentThread.ManagedThreadId != CraftCache.MainThreadId) { __state = false; return true; }
            BaitMiss b;
            if (!baitMiss.TryGetValue(entity.entityId, out b)) return true;
            float now = Time.time;
            Vector3 pos = entity.position;
            if (now - b.T > BaitMissSeconds || now < b.T || (pos - b.Pos).sqrMagnitude > BaitMoveSqr) return true;
            float r = radius + 1f, r2 = r * r;
            foreach (Vector3i p in baitTracked.Keys)
            {
                float dx = p.x + 0.5f - pos.x, dy = p.y + 0.5f - pos.y, dz = p.z + 0.5f - pos.z;
                if (dx * dx + dy * dy + dz * dz <= r2) return true;   // placed bait in range: the mod's own search runs
            }
            __state = false;
            baitSkipped++;
            best = default(Vector3i);
            __result = false;
            return false;
        }
        catch (Exception) { __state = false; return true; }
    }

    public static void BaitPostfix(EntityAlive entity, bool __result, bool __state)
    {
        if (!__state || entity == null) return;
        try
        {
            baitScans++;
            float now = Time.time;
            if (__result) baitMiss.Remove(entity.entityId);
            else baitMiss[entity.entityId] = new BaitMiss { T = now, Pos = entity.position };
            if (now >= baitPruneAt || baitPruneAt - now > 60f)
            {
                baitPruneAt = now + 30f;
                baitOld.Clear();
                foreach (KeyValuePair<int, BaitMiss> kv in baitMiss)
                    if (now - kv.Value.T > 10f || now < kv.Value.T) baitOld.Add(kv.Key);
                for (int i = 0; i < baitOld.Count; i++) baitMiss.Remove(baitOld[i]);
            }
        }
        catch (Exception) { }
    }

    // --- AGF MapPlus (Patch_XUiC_Location_Update.Postfix -> MapPlusVisits.RecordIfEntered), 1.5.5 -------------------------
    // Every frame while the player stands in a POI, MapPlus builds the POI's key and the player's id (new strings) to add the
    // visit to its list, which holds it after the first frame: ~1 KB of garbage and 0.1 ms a frame while looting a city
    // (the mod profiler, 09.12). The same POI is let through again only after 5 s; a visit held back because the player's
    // id was not known yet is retried then, a new POI at once.
    static PrefabInstance mapPlusLast;
    static float mapPlusAt;
    static int mapPlusSkipped;

    static void InstallMapPlusVisits(Harmony harmony)
    {
        try
        {
            Type t = AccessTools.TypeByName("MapPlus.MapPlusVisits");
            MethodInfo m = t == null ? null : AccessTools.Method(t, "RecordIfEntered", new Type[] { typeof(PrefabInstance) });
            if (m == null) { Log.Out(Tag + "MapPlus visit check not found, its fix is off"); return; }
            harmony.Patch(m, new HarmonyMethod(AccessTools.Method(typeof(OtherMods), "MapPlusVisitPrefix")));
            Log.Out(Tag + "MapPlus: the POI you stand in is noted every 5 s instead of every frame");
        }
        catch (Exception e) { Log.Warning(Tag + "MapPlus visit fix not installed: " + e.Message); }
    }

    public static bool MapPlusVisitPrefix(PrefabInstance prefabInstance)
    {
        float now = Time.realtimeSinceStartup;
        if (prefabInstance != null && ReferenceEquals(prefabInstance, mapPlusLast) && now >= mapPlusAt && now - mapPlusAt < 5f)
        {
            mapPlusSkipped++;
            return false;
        }
        mapPlusLast = prefabInstance;
        mapPlusAt = now;
        return true;
    }

    // --- CATUI (XUiC_CompassWindowPatch.UpdatePostfix) ------------------------------------------------------------------
    // A postfix on XUiController.Update, the update of every UI part (~14 000 a frame), that only acts when the part is
    // the compass (marks it for a refresh during a blood moon). The same method is put on the compass's own Update and
    // taken off the base one: same effect, one call a frame instead of thousands.
    static bool compassDone, compassTriedLate;

    static void MoveCompassCheck(Harmony harmony, bool late)
    {
        try
        {
            MethodInfo baseUpdate = AccessTools.Method(typeof(XUiController), "Update", new Type[] { typeof(float) });
            MethodInfo compassUpdate = AccessTools.Method(typeof(XUiC_CompassWindow), "Update", new Type[] { typeof(float) });
            if (baseUpdate == null || compassUpdate == null || compassUpdate.DeclaringType != typeof(XUiC_CompassWindow))
            {
                compassDone = true;
                Log.Out(Tag + "CATUI compass check: the compass has no update of its own, left as it is");
                return;
            }
            Patches info = Harmony.GetPatchInfo(baseUpdate);
            MethodInfo found = null;
            if (info != null)
                foreach (Patch p in info.Postfixes)
                {
                    MethodInfo pm = p.PatchMethod;
                    if (pm != null && pm.Name == "UpdatePostfix" && pm.DeclaringType != null && pm.DeclaringType.Name == "XUiC_CompassWindowPatch")
                    { found = pm; break; }
                }
            if (found == null)
            {
                if (late) Log.Out(Tag + "CATUI compass check not found on the UI update, nothing to move");
                return;
            }
            compassDone = true;
            ParameterInfo[] ps = found.GetParameters();
            if (ps.Length != 1 || ps[0].ParameterType != typeof(XUiController))
            {
                Log.Out(Tag + "CATUI compass check has changed, left as it is");
                return;
            }
            harmony.Patch(compassUpdate, postfix: new HarmonyMethod(found));
            harmony.Unpatch(baseUpdate, found);
            Log.Out(Tag + "CATUI compass check moved from every UI part to the compass");
        }
        catch (Exception e) { compassDone = true; Log.Warning(Tag + "CATUI compass check not moved: " + e.Message); }
    }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        GameManager gm = GameManager.Instance;
        bool inWorld = gm != null && gm.World != null;
        if (!inWorld && (hudKept.Count > 0 || compassKept.Count > 0)) { hudKept.Clear(); compassKept.Clear(); }   // the UI is made anew
        if (!inWorld && (audioNames.Count > 0 || aopKept.Count > 0)) { audioNames.Clear(); aopKept.Clear(); }
        if (!inWorld) return;
        if (!valuesTriedLate)
        {
            valuesTriedLate = true;
            if (compassValuesLate) InstallCompassValues(PerfFixesMod.H, true);
            if (hudValuesLate) InstallHudValues(PerfFixesMod.H, true);
        }
        if (compassDone || compassTriedLate) return;
        compassTriedLate = true;
        MoveCompassCheck(PerfFixesMod.H, true);
    }
}

// 11. (1.4.8) Inventory clicks (42 ms per picked-up item on the host). Nothing here touches items or their sync with the
//     server: the moves run exactly as before; only who listens to "the inventory changed" and when the recipe list redraws.
//     - SCore's "Resharpen" item button subscribes to every inventory change and never unsubscribes. Its buttons are made
//       anew each time a sharpenable item is selected; the old ones stay subscribed for the rest of the game, and each one
//       counts the whole inventory (and nearby containers) twice on every change. When the game throws a button away
//       (a new item is selected), the inventory handlers that belong to that button are removed.
//     - The recipe list was rebuilt (~19 ms on the host) after every click, also while an item hangs on the cursor. While an
//       item is on the cursor or within 0.15 s of the last change it waits (never more than 1 s), so a pick-up and a put-down
//       or a row of quick moves cost one rebuild.
//     - Every inventory change is timed per listener; once a minute the slowest listeners are logged.
public static class InventoryFixes
{
    const string Tag = PerfFixesMod.Tag;
    public class Listener { public string Name; public long Ticks; public int Copies; }

    static AccessTools.FieldRef<XUiM_PlayerInventory, XUiEvent_BackpackItemsChanged> backpackEvent;
    static AccessTools.FieldRef<XUiM_PlayerInventory, XUiEvent_ToolbeltItemsChanged> toolbeltEvent;
    static long lastChange;
    static readonly long HoldTicks = Stopwatch.Frequency * 15 / 100;
    static readonly long HoldMaxTicks = Stopwatch.Frequency;

    public static void Install(Harmony harmony)
    {
        try
        {
            backpackEvent = AccessTools.FieldRefAccess<XUiM_PlayerInventory, XUiEvent_BackpackItemsChanged>("OnBackpackItemsChanged");
            toolbeltEvent = AccessTools.FieldRefAccess<XUiM_PlayerInventory, XUiEvent_ToolbeltItemsChanged>("OnToolbeltItemsChanged");
        }
        catch (Exception e)
        {
            backpackEvent = null;
            toolbeltEvent = null;
            Log.Warning(Tag + "inventory change events not found (" + e.Message + "), item button and listener fixes are off");
        }
        InstallLeakFix(harmony);
        InstallDispatch(harmony);
        InstallRecipeHold(harmony);
        RecipeListSlices.Install(harmony);
        InstallQuietSlots(harmony);
        InstallInfoWindowCache(harmony);
    }

    // --- 1.5.1: slots redrawn for nothing, and two lookups through the whole interface -----------------------------------
    // Seen in the 1.5.0 log while crafting with the crafting window open: 78 frames in one minute took ~50 ms in the UI step
    // (up to 217 ms), the item slots were set 14 561 times instead of ~2 000. Each crafted item changes the backpack; the
    // backpack then sets all its slots again (a few hundred in this list) and every slot, changed or not, is marked to be
    // redrawn in full (its icon, count, durability, the mods' extra fields). And each such change looked for the item info
    // window by walking the whole interface (~3 ms; the toolbelt does it on every toolbelt change, ~200 times a minute).
    // - While an inventory change is handed out, a slot whose item is the same as before is not marked for a redraw (a slot
    //   whose item changed is redrawn as before; opening a window still redraws all of them).
    // - The item info window that walk finds is remembered for 10 s.
    // - The crafting queue looks for a workstation output grid in its window every time an item is done and, while the
    //   inventory is full, every frame (the player's own crafting window has none, so the walk goes through all of it). What
    //   it finds (or that there is none) is remembered for 10 s.
    static bool dispatchTimed, slotSetPatched;
    static int quietSkipped, infoCached, gridCached, infoPatched, gridPatched;
    static XUiC_ItemStack quietSlot;

    static void InstallQuietSlots(Harmony harmony)
    {
        if (!dispatchTimed) { Log.Out(Tag + "slot redraw: inventory change dispatch not ours, fix is off"); return; }
        try
        {
            MethodInfo set = AccessTools.PropertySetter(typeof(XUiC_ItemStack), "ItemStack");
            MethodInfo lockSet = AccessTools.PropertySetter(typeof(XUiC_ItemStack), "AttributeLock");
            if (set == null || lockSet == null) { Log.Out(Tag + "item slot setters not found, slot redraw fix is off"); return; }
            harmony.Patch(set, prefix: new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "SlotSetPrefix")),
                transpiler: new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "SlotSetTranspiler")));
            if (!slotSetPatched)
            {
                harmony.Unpatch(set, HarmonyPatchType.All, PerfFixesMod.HarmonyId);
                Log.Out(Tag + "slot redraw: the item slot code has changed, fix is off");
                return;
            }
            harmony.Patch(lockSet, prefix: new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "AttributeLockPrefix")));
            Log.Out(Tag + "slot redraw: on an inventory change only the slots whose item changed are redrawn");
        }
        catch (Exception e) { Log.Warning(Tag + "slot redraw fix not installed: " + e.Message); }
    }

    // the setter marks the slot dirty twice: when the item changed, and once more at the end whatever happened. The second
    // one goes through SlotDirty.
    static IEnumerable<CodeInstruction> SlotSetTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var list = new List<CodeInstruction>(instructions);
        slotSetPatched = false;
        FieldInfo dirty = AccessTools.Field(typeof(XUiController), "IsDirty");
        int last = -1, count = 0;
        for (int i = 0; i < list.Count; i++)
            if (list[i].opcode == OpCodes.Stfld && Equals(list[i].operand, dirty)) { last = i; count++; }
        if (count != 2 || last < 1) return list;
        CodeInstruction one = list[last - 1];
        if (!(one.opcode == OpCodes.Ldc_I4_1 || (one.opcode == OpCodes.Ldc_I4 && Equals(one.operand, 1)))) return list;
        list[last].opcode = OpCodes.Call;
        list[last].operand = AccessTools.Method(typeof(InventoryFixes), "SlotDirty");
        slotSetPatched = true;
        return list;
    }

    // inside an inventory change, and the item is the same as the one shown: remember the slot for SlotDirty
    public static void SlotSetPrefix(XUiC_ItemStack __instance, ItemStack value)
    {
        quietSlot = null;
        if (depth <= 0 || value == null) return;
        try
        {
            ItemStack cur = __instance.itemStack;
            if (cur != null && cur.Equals(value)) quietSlot = __instance;
        }
        catch (Exception) { }
    }

    public static void SlotDirty(XUiController c, bool v)
    {
        if (ReferenceEquals(quietSlot, c))
        {
            quietSlot = null;
            quietSkipped++;
            return;
        }
        c.IsDirty = v;
    }

    // the backpack sets every slot's "over the carry limit" flag again on every change; the same value needs no redraw
    public static bool AttributeLockPrefix(XUiC_ItemStack __instance, bool value)
    {
        return depth <= 0 || __instance.attributeLock != value;
    }

    static void InstallInfoWindowCache(Harmony harmony)
    {
        try
        {
            var tr = new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "InfoWindowTranspiler"));
            Type[] types;
            try { types = typeof(XUiC_ItemStackGrid).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types; }
            foreach (Type t in types)
            {
                if (t == null || t.ContainsGenericParameters || !typeof(XUiC_ItemStackGrid).IsAssignableFrom(t)) continue;
                // SetStacks: backpack, toolbelt; SetSlots: loot containers, dew collectors (on every change of their contents)
                foreach (MethodInfo m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if ((m.Name != "SetStacks" && m.Name != "SetSlots") || m.IsAbstract) continue;
                    if (!CallsFind(m, typeof(XUi), typeof(XUiC_ItemInfoWindow))) continue;
                    harmony.Patch(m, transpiler: tr);
                    infoPatched++;
                }
            }
            MethodInfo upd = AccessTools.Method(typeof(XUiC_RecipeStack), "Update", new Type[] { typeof(float) });
            MethodInfo outp = AccessTools.Method(typeof(XUiC_RecipeStack), "outputStack", Type.EmptyTypes);
            var gtr = new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "OutputGridTranspiler"));
            foreach (MethodInfo m in new[] { upd, outp })
            {
                if (m == null || !CallsFind(m, typeof(XUiController), typeof(XUiC_WorkstationOutputGrid))) continue;
                harmony.Patch(m, transpiler: gtr);
                gridPatched++;
            }
            Log.Out(Tag + "interface lookups remembered: item info window (" + infoPatched + " slot grids), crafting output grid ("
                + gridPatched + " crafting queue methods)");
        }
        catch (Exception e) { Log.Warning(Tag + "interface lookup cache not installed: " + e.Message); }
    }

    static bool IsFind(object operand, Type owner, Type what)
    {
        MethodInfo mi = operand as MethodInfo;
        return mi != null && mi.Name == "GetChildByType" && mi.DeclaringType == owner && mi.IsGenericMethod
            && mi.GetGenericArguments()[0] == what;
    }

    static bool CallsFind(MethodInfo m, Type owner, Type what)
    {
        foreach (CodeInstruction ci in PatchProcessor.GetOriginalInstructions(m))
            if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) && IsFind(ci.operand, owner, what)) return true;
        return false;
    }

    static IEnumerable<CodeInstruction> InfoWindowTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo cached = AccessTools.Method(typeof(InventoryFixes), "InfoWindowOf");
        foreach (CodeInstruction ci in instructions)
        {
            if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) && IsFind(ci.operand, typeof(XUi), typeof(XUiC_ItemInfoWindow)))
            {
                ci.opcode = OpCodes.Call;
                ci.operand = cached;
            }
            yield return ci;
        }
    }

    static IEnumerable<CodeInstruction> OutputGridTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo cached = AccessTools.Method(typeof(InventoryFixes), "OutputGridOf");
        foreach (CodeInstruction ci in instructions)
        {
            if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) && IsFind(ci.operand, typeof(XUiController), typeof(XUiC_WorkstationOutputGrid)))
            {
                ci.opcode = OpCodes.Call;
                ci.operand = cached;
            }
            yield return ci;
        }
    }

    static readonly long CacheTicks = Stopwatch.Frequency * 10;
    static XUi infoXui;
    static XUiC_ItemInfoWindow infoWin;
    static long infoUntil;

    // what xui.GetChildByType<XUiC_ItemInfoWindow>() gives, found again at most every 10 s (a miss is never remembered)
    public static XUiC_ItemInfoWindow InfoWindowOf(XUi xui)
    {
        long now = Stopwatch.GetTimestamp();
        if (infoWin != null && ReferenceEquals(xui, infoXui) && now < infoUntil) { infoCached++; return infoWin; }
        XUiC_ItemInfoWindow w = xui.GetChildByType<XUiC_ItemInfoWindow>();
        infoXui = w == null ? null : xui;
        infoWin = w;
        infoUntil = now + CacheTicks;
        return w;
    }

    static readonly XUiController[] gridRoots = new XUiController[4];
    static readonly XUiC_WorkstationOutputGrid[] grids = new XUiC_WorkstationOutputGrid[4];
    static readonly long[] gridUntil = new long[4];
    static int gridNext;

    // what root.GetChildByType<XUiC_WorkstationOutputGrid>() gives (a window has one or never has one)
    public static XUiC_WorkstationOutputGrid OutputGridOf(XUiController root)
    {
        long now = Stopwatch.GetTimestamp();
        for (int i = 0; i < gridRoots.Length; i++)
            if (root != null && ReferenceEquals(gridRoots[i], root) && now < gridUntil[i]) { gridCached++; return grids[i]; }
        XUiC_WorkstationOutputGrid g = root.GetChildByType<XUiC_WorkstationOutputGrid>();
        int k = -1;
        for (int i = 0; i < gridRoots.Length; i++) if (ReferenceEquals(gridRoots[i], root)) k = i;
        if (k < 0) { k = gridNext; gridNext = (gridNext + 1) % gridRoots.Length; }
        gridRoots[k] = root;
        grids[k] = g;
        gridUntil[k] = now + CacheTicks;
        return g;
    }

    // out of a world: let go of the old interface
    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (infoXui == null && gridRoots[0] == null && gridRoots[1] == null && gridRoots[2] == null && gridRoots[3] == null) return;
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.World != null) return;
        infoXui = null; infoWin = null;
        for (int i = 0; i < gridRoots.Length; i++) { gridRoots[i] = null; grids[i] = null; }
        quietSlot = null;
    }

    // --- item buttons that stay subscribed (SCore ItemActionEntryResharpenSDX) ------------------------------------------
    static int leaksRemoved;
    static bool leakErrorTold;

    // XUiC_ItemActionList.SetCraftingActionList throws the old buttons away and makes new ones (every time an item is
    // selected; SCore adds its Resharpen button in a postfix of it). The buttons in the list before the call that are no longer
    // in it after the call are gone: their inventory handlers are removed. Vanilla Repair removes its own in DisableEvents,
    // so nothing is left of it to remove. Buttons still in the list are never touched.
    static void InstallLeakFix(Harmony harmony)
    {
        if (backpackEvent == null || toolbeltEvent == null) return;
        try
        {
            MethodInfo m = AccessTools.Method(typeof(XUiC_ItemActionList), "SetCraftingActionList");
            if (m == null) { Log.Out(Tag + "item button list not found, its fix is off"); return; }
            var pre = new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "ActionListPrefix")) { priority = Priority.First };
            var post = new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "ActionListPostfix")) { priority = Priority.Last };
            harmony.Patch(m, pre, post);
            Log.Out(Tag + "item buttons: inventory handlers are let go when a button is thrown away (SCore 'Resharpen' kept them for good)");
        }
        catch (Exception e) { Log.Warning(Tag + "item button fix not installed: " + e.Message); }
    }

    public static void ActionListPrefix(XUiC_ItemActionList __instance, out BaseItemActionEntry[] __state)
    {
        List<BaseItemActionEntry> l = __instance.itemActionEntries;
        __state = l == null || l.Count == 0 ? null : l.ToArray();
    }

    public static void ActionListPostfix(XUiC_ItemActionList __instance, BaseItemActionEntry[] __state)
    {
        if (__state == null) return;
        try
        {
            XUi xui = __instance.xui;
            XUiM_PlayerInventory inv = (object)xui == null ? null : xui.PlayerInventory;
            if (inv == null) return;
            List<BaseItemActionEntry> now = __instance.itemActionEntries;
            XUiEvent_BackpackItemsChanged b = backpackEvent(inv);
            if (b != null)
            {
                Delegate[] list = b.GetInvocationList();
                for (int i = 0; i < list.Length; i++)
                    if (Dropped(list[i].Target, __state, now))
                    {
                        inv.OnBackpackItemsChanged -= (XUiEvent_BackpackItemsChanged)list[i];
                        leaksRemoved++;
                    }
            }
            XUiEvent_ToolbeltItemsChanged t = toolbeltEvent(inv);
            if (t != null)
            {
                Delegate[] list = t.GetInvocationList();
                for (int i = 0; i < list.Length; i++)
                    if (Dropped(list[i].Target, __state, now))
                    {
                        inv.OnToolbeltItemsChanged -= (XUiEvent_ToolbeltItemsChanged)list[i];
                        leaksRemoved++;
                    }
            }
        }
        catch (Exception e)
        {
            if (!leakErrorTold) { leakErrorTold = true; Log.Warning(Tag + "item button fix: " + e.Message); }
        }
    }

    static bool Dropped(object target, BaseItemActionEntry[] before, List<BaseItemActionEntry> now)
    {
        BaseItemActionEntry e = target as BaseItemActionEntry;
        if (e == null || Array.IndexOf(before, e) < 0) return false;
        if (now != null)
            for (int i = 0; i < now.Count; i++)
                if (ReferenceEquals(now[i], e)) return false;
        return true;
    }

    // --- "the inventory changed": who listens and what it costs ---------------------------------------------------------
    // The game's dispatchBackpackItemsChanged / dispatchToolbeltItemsChanged are: call the event, then RefreshCurrency.
    // The timed version calls the same handlers in the same order (an exception stops it just the same), then RefreshCurrency.
    // It is used only if the game's method is still exactly that; otherwise the time of the change is noted and the game's runs.
    static readonly Dictionary<MethodInfo, Listener> listeners = new Dictionary<MethodInfo, Listener>();
    static XUiEvent_BackpackItemsChanged bpCached;
    static Delegate[] bpList;
    static Listener[] bpStats;
    static XUiEvent_ToolbeltItemsChanged tbCached;
    static Delegate[] tbList;
    static Listener[] tbStats;
    static int backpackChanges, toolbeltChanges, depth;
    static long changeTicks, currencyTicks;

    static void InstallDispatch(Harmony harmony)
    {
        try
        {
            MethodInfo b = AccessTools.Method(typeof(XUiM_PlayerInventory), "dispatchBackpackItemsChanged", Type.EmptyTypes);
            MethodInfo t = AccessTools.Method(typeof(XUiM_PlayerInventory), "dispatchToolbeltItemsChanged", Type.EmptyTypes);
            if (b == null || t == null) { Log.Out(Tag + "inventory change dispatch not found, listener timing is off"); return; }
            bool timed = backpackEvent != null && toolbeltEvent != null
                && SameAsGame(b, "OnBackpackItemsChanged") && SameAsGame(t, "OnToolbeltItemsChanged");
            dispatchTimed = timed;
            harmony.Patch(b, new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), timed ? "BackpackPrefix" : "MarkPrefix")));
            harmony.Patch(t, new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), timed ? "ToolbeltPrefix" : "MarkPrefix")));
            Log.Out(Tag + (timed ? "inventory changes: each listener is timed (one line a minute)"
                                 : "inventory change dispatch is not the expected one, listener timing is off"));
        }
        catch (Exception e) { Log.Warning(Tag + "inventory listener timing not installed: " + e.Message); }
    }

    // the method reads the event field, invokes it, calls RefreshCurrency and nothing else
    static bool SameAsGame(MethodInfo m, string eventName)
    {
        bool field = false;
        var calls = new List<string>();
        foreach (CodeInstruction ci in PatchProcessor.GetOriginalInstructions(m))
        {
            FieldInfo f = ci.operand as FieldInfo;
            MethodBase mb = ci.operand as MethodBase;
            if (f != null) { if (f.Name == eventName) field = true; else return false; }
            else if (mb != null) calls.Add(mb.Name);
        }
        return field && calls.Count == 2 && calls[0] == "Invoke" && calls[1] == "RefreshCurrency";
    }

    public static void MarkPrefix()
    {
        if (Thread.CurrentThread.ManagedThreadId == CraftCache.MainThreadId) lastChange = Stopwatch.GetTimestamp();
    }

    public static bool BackpackPrefix(XUiM_PlayerInventory __instance)
    {
        if (Thread.CurrentThread.ManagedThreadId != CraftCache.MainThreadId) return true;
        long start = Stopwatch.GetTimestamp();
        lastChange = start;
        backpackChanges++;
        depth++;
        try
        {
            XUiEvent_BackpackItemsChanged ev = backpackEvent(__instance);
            if (ev != null)
            {
                if (!ReferenceEquals(ev, bpCached))
                {
                    Delegate[] l = ev.GetInvocationList();
                    bpStats = StatsFor(l);
                    bpList = l;
                    bpCached = ev;
                }
                Delegate[] list = bpList;
                Listener[] stats = bpStats;
                bool timeIt = Measure.ProbesOn;
                for (int i = 0; i < list.Length; i++)
                {
                    if (!timeIt) { ((XUiEvent_BackpackItemsChanged)list[i])(); continue; }
                    long t0 = Stopwatch.GetTimestamp();
                    ((XUiEvent_BackpackItemsChanged)list[i])();
                    stats[i].Ticks += Stopwatch.GetTimestamp() - t0;
                }
            }
            long c0 = Stopwatch.GetTimestamp();
            __instance.RefreshCurrency();
            long end = Stopwatch.GetTimestamp();
            currencyTicks += end - c0;
            if (depth == 1) changeTicks += end - start;
        }
        finally { depth--; }
        return false;
    }

    public static bool ToolbeltPrefix(XUiM_PlayerInventory __instance)
    {
        if (Thread.CurrentThread.ManagedThreadId != CraftCache.MainThreadId) return true;
        long start = Stopwatch.GetTimestamp();
        lastChange = start;
        toolbeltChanges++;
        depth++;
        try
        {
            XUiEvent_ToolbeltItemsChanged ev = toolbeltEvent(__instance);
            if (ev != null)
            {
                if (!ReferenceEquals(ev, tbCached))
                {
                    Delegate[] l = ev.GetInvocationList();
                    tbStats = StatsFor(l);
                    tbList = l;
                    tbCached = ev;
                }
                Delegate[] list = tbList;
                Listener[] stats = tbStats;
                bool timeIt = Measure.ProbesOn;
                for (int i = 0; i < list.Length; i++)
                {
                    if (!timeIt) { ((XUiEvent_ToolbeltItemsChanged)list[i])(); continue; }
                    long t0 = Stopwatch.GetTimestamp();
                    ((XUiEvent_ToolbeltItemsChanged)list[i])();
                    stats[i].Ticks += Stopwatch.GetTimestamp() - t0;
                }
            }
            long c0 = Stopwatch.GetTimestamp();
            __instance.RefreshCurrency();
            long end = Stopwatch.GetTimestamp();
            currencyTicks += end - c0;
            if (depth == 1) changeTicks += end - start;
        }
        finally { depth--; }
        return false;
    }

    static Listener[] StatsFor(Delegate[] list)
    {
        var r = new Listener[list.Length];
        var copies = new Dictionary<Listener, int>();
        for (int i = 0; i < list.Length; i++)
        {
            MethodInfo m = list[i].Method;
            Listener l;
            if (!listeners.TryGetValue(m, out l)) { l = new Listener { Name = NameOf(m) }; listeners[m] = l; }
            r[i] = l;
            int n;
            copies.TryGetValue(l, out n);
            copies[l] = n + 1;
        }
        foreach (KeyValuePair<Listener, int> kv in copies) kv.Key.Copies = kv.Value;
        return r;
    }

    static string NameOf(MethodInfo m)
    {
        Type t = m.DeclaringType;
        while (t != null && t.IsNested && t.Name.StartsWith("<")) t = t.DeclaringType;
        string asm = m.DeclaringType == null ? "?" : m.DeclaringType.Assembly.GetName().Name;
        string n = (t == null ? "?" : t.Name) + "." + m.Name;
        return asm == "Assembly-CSharp" ? n : n + " [" + asm + "]";
    }

    // --- recipe list rebuild held while items are being moved -----------------------------------------------------------
    static readonly Dictionary<XUiC_RecipeList, long> holdSince = new Dictionary<XUiC_RecipeList, long>();
    static int holds;
    static bool holdErrorTold;

    static void InstallRecipeHold(Harmony harmony)
    {
        try
        {
            MethodInfo m = AccessTools.Method(typeof(XUiC_RecipeList), "Update", new Type[] { typeof(float) });
            if (m == null || m.DeclaringType != typeof(XUiC_RecipeList)) { Log.Out(Tag + "recipe list update not found, its hold is off"); return; }
            harmony.Patch(m, new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "RecipePrefix")),
                new HarmonyMethod(AccessTools.Method(typeof(InventoryFixes), "RecipePostfix")));
            Log.Out(Tag + "recipe list: rebuilt once items are put down, not on every click (at most 1 s later)");
        }
        catch (Exception e) { Log.Warning(Tag + "recipe list hold not installed: " + e.Message); }
    }

    // the list only redraws (resortRecipes) when IsDirty is set; holding it = clearing IsDirty for this frame and setting it back
    public static void RecipePrefix(XUiC_RecipeList __instance, out bool __state)
    {
        __state = false;
        if (!__instance.IsDirty || !__instance.resortRecipes) return;
        long now = Stopwatch.GetTimestamp();
        bool busy = now - lastChange < HoldTicks;
        if (!busy)
        {
            try
            {
                XUi xui = __instance.xui;
                XUiC_DragAndDropWindow dd = (object)xui == null ? null : xui.DragAndDropWindow;
                busy = dd != null && !dd.CurrentStack.IsEmpty();
            }
            catch (Exception e)
            {
                if (!holdErrorTold) { holdErrorTold = true; Log.Warning(Tag + "recipe list hold: " + e.Message); }
            }
        }
        long since;
        if (!busy) { if (holdSince.Count > 0) holdSince.Remove(__instance); return; }
        if (!holdSince.TryGetValue(__instance, out since)) { since = now; holdSince[__instance] = now; holds++; }
        if (now - since >= HoldMaxTicks) { holdSince.Remove(__instance); return; }
        __instance.IsDirty = false;
        __state = true;
    }

    public static void RecipePostfix(XUiC_RecipeList __instance, bool __state)
    {
        if (__state) __instance.IsDirty = true;
    }

    public static string MinuteText()
    {
        var sb = new StringBuilder();
        int changes = backpackChanges + toolbeltChanges;
        if (changes > 0)
        {
            sb.Append("inventory changes ").Append(backpackChanges).Append(" backpack + ").Append(toolbeltChanges)
              .Append(" toolbelt, ").Append((changeTicks * Probes.TickMs / changes).ToString("0.0")).Append(" ms each (")
              .Append(bpList == null ? 0 : bpList.Length).Append(" + ").Append(tbList == null ? 0 : tbList.Length).Append(" listeners)");
            var byName = new Dictionary<string, double>();
            var copies = new Dictionary<string, int>();
            foreach (Listener l in listeners.Values)
            {
                if (l.Ticks <= 0) continue;
                double v;
                byName.TryGetValue(l.Name, out v);
                byName[l.Name] = v + l.Ticks * Probes.TickMs;
                int c;
                copies.TryGetValue(l.Name, out c);
                copies[l.Name] = Math.Max(c, l.Copies);
                l.Ticks = 0;
            }
            var top = new List<KeyValuePair<string, double>>(byName);
            top.Sort((x, y) => y.Value.CompareTo(x.Value));
            int shown = 0;
            for (int i = 0; i < top.Count && shown < 5; i++)
            {
                if (top[i].Value < 1) break;
                sb.Append(shown == 0 ? ", slowest listeners: " : ", ").Append(top[i].Key).Append(' ')
                  .Append(top[i].Value.ToString("0")).Append(" ms");
                int c = copies[top[i].Key];
                if (c > 1) sb.Append(" (").Append(c).Append(" copies)");
                shown++;
            }
            double cur = currencyTicks * Probes.TickMs;
            if (cur >= 1) sb.Append(", money count ").Append(cur.ToString("0")).Append(" ms");
        }
        if (leaksRemoved > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("item buttons: ").Append(leaksRemoved).Append(" leftover inventory handlers let go");
        }
        if (holds > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("recipe list rebuild held ").Append(holds).Append("x while items were moved");
        }
        if (quietSkipped > 0 || infoCached > 0 || gridCached > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("unchanged slots not redrawn ").Append(quietSkipped).Append(", interface walks saved ").Append(infoCached + gridCached);
        }
        backpackChanges = toolbeltChanges = leaksRemoved = holds = 0;
        quietSkipped = infoCached = gridCached = 0;
        changeTicks = currencyTicks = 0;
        string slices = RecipeListSlices.MinuteText();
        if (slices.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(slices); }
        return sb.ToString();
    }
}

// 35. (1.5.5) The recipe list (crafting window, workbench, deconstructor, ...) checks every recipe against the items each time
//     they change: unlocked? craftable at any crafting tier (perks, books, pouches, fluids, SCore's nearby containers)? In the
//     log of 09.12 that took 115-145 ms at once in the workbench and the deconstructor, on every change of the backpack.
//     When only the items changed (the list has the same recipes as at its last rebuild) the check now runs over several
//     frames, 3 ms each, through the game's own BuildRecipeInfosList (so every mod's patch on it still applies), and the
//     list is sorted and shown once all are checked, a few tenths of a second later. Changes in between start one more pass
//     when this one is done. A list whose whole rebuild would take under 8 ms is still rebuilt at once.
//     1.5.6 (log of 11.12: opening the workbench or clicking a category 131-390 ms at once): also opening the window again
//     (its last list stays on screen), a category, a search or a quest: the new list is put on screen at once from what
//     each recipe was at its last check in this list, then checked again in slices. Only a recipe never checked in this
//     list (the first opening in a game, a search reaching other workstations' recipes) makes it rebuild at once.
public static class RecipeListSlices
{
    const string Tag = PerfFixesMod.Tag;
    const double BudgetMs = 3.0, SliceFromMs = 8.0;
    static readonly double TickMs = 1000.0 / Stopwatch.Frequency;
    static bool on = true;
    static XUiC_RecipeList owner;                 // the list being checked in slices
    static readonly List<Recipe> todo = new List<Recipe>(), chunk = new List<Recipe>();
    static readonly List<ItemStack> items = new List<ItemStack>(), pass = new List<ItemStack>();
    static readonly List<XUiC_RecipeList.RecipeInfo> done = new List<XUiC_RecipeList.RecipeInfo>(),
        shown = new List<XUiC_RecipeList.RecipeInfo>();
    static int next, per = 16;
    static bool again;
    static long passStart;
    // per list (crafting, workbench, forge, ...): what each recipe was found to be at its last check, and what one recipe
    // costs to check (from the last whole rebuild of 20 or more)
    class Built
    {
        public readonly Dictionary<Recipe, XUiC_RecipeList.RecipeInfo> Infos = new Dictionary<Recipe, XUiC_RecipeList.RecipeInfo>();
        public double MsPerRecipe;
    }
    static readonly Dictionary<XUiC_RecipeList, Built> builtBy = new Dictionary<XUiC_RecipeList, Built>();
    static readonly List<XUiC_RecipeList.RecipeInfo> fromCache = new List<XUiC_RecipeList.RecipeInfo>();
    static double builtMs;                        // the last whole rebuild of any list, for the minute line
    static int passes, frames, shownAtOnce;
    static double passMsMax, stepMsMax;

    public static void Install(Harmony h)
    {
        try
        {
            MethodInfo upd = AccessTools.Method(typeof(XUiC_RecipeList), "Update", new Type[] { typeof(float) });
            MethodInfo open = AccessTools.Method(typeof(XUiC_RecipeList), "OnOpen");
            MethodInfo close = AccessTools.Method(typeof(XUiC_RecipeList), "OnClose");
            if (upd == null || open == null || close == null || upd.DeclaringType != typeof(XUiC_RecipeList)
                || AccessTools.Method(typeof(XUiC_RecipeList), "BuildRecipeInfosList") == null)
            {
                Log.Out(Tag + "recipe list methods not found, its slices are off");
                return;
            }
            // after the other mods' prefixes (REMS takes its trap recipes out of the list there), timed closest to the game
            var pre = new HarmonyMethod(AccessTools.Method(typeof(RecipeListSlices), "Prefix")) { priority = Priority.Last };
            var post = new HarmonyMethod(AccessTools.Method(typeof(RecipeListSlices), "Postfix")) { priority = Priority.First };
            h.Patch(upd, pre, post);
            h.Patch(open, null, new HarmonyMethod(AccessTools.Method(typeof(RecipeListSlices), "Opened")));
            h.Patch(close, null, new HarmonyMethod(AccessTools.Method(typeof(RecipeListSlices), "Closed")));
            Log.Out(Tag + "recipe list: checked over several frames (3 ms each), not at once; a new category or search shown at once from the last check");
        }
        catch (Exception e) { Log.Warning(Tag + "recipe list slices not installed: " + e.Message); }
    }

    public static void Opened(XUiC_RecipeList __instance)
    {
        if (ReferenceEquals(owner, __instance)) Drop();
        // lists of an earlier UI (left the world, came back) are let go, so the old UI is not kept in memory
        bool old = false;
        foreach (XUiC_RecipeList k in builtBy.Keys) if (!ReferenceEquals(k.xui, __instance.xui)) { old = true; break; }
        if (old) builtBy.Clear();
    }

    public static void Closed(XUiC_RecipeList __instance)
    {
        if (ReferenceEquals(owner, __instance)) Drop();
    }

    public static void Prefix(XUiC_RecipeList __instance, out long __state)
    {
        __state = 0;
        if (!on) return;
        if (!Measure.RecipeSlicesOn) { if (ReferenceEquals(owner, __instance)) { Drop(); __instance.resortRecipes = true; __instance.IsDirty = true; } }
        try
        {
            if (__instance.IsDirty && __instance.resortRecipes && __instance.xui.PlayerInventory != null)
            {
                // 1.5.6: not only a change of the items: opening the window again, a category, a search, a quest. The list
                // on screen stays (the same recipes), or is put together at once from what each recipe was at its last
                // check (another category of the same workbench), and is then checked again in slices. In the log of 11.12
                // opening the workbench or clicking a category took 131-390 ms at once.
                Built b = null;
                List<Recipe> want = __instance.recipes;
                bool slice = Measure.RecipeSlicesOn && want != null && builtBy.TryGetValue(__instance, out b)
                    && b.MsPerRecipe * want.Count >= SliceFromMs && (owner == null || ReferenceEquals(owner, __instance));
                bool same = slice && ShowsList(__instance);
                if (slice && !same)
                {
                    slice = ShowFromCache(__instance, b);
                    if (slice) shownAtOnce++;
                }
                if (!slice)
                {
                    // the game's own rebuild, at once; timed, and what it found kept for the next change
                    if (ReferenceEquals(owner, __instance)) Drop();
                    __state = Stopwatch.GetTimestamp();
                    return;
                }
                __instance.resortRecipes = false;   // the game's update now only redraws the page, with the list as it is
                if (owner != null && !same) Drop();   // other recipes than the pass going on: start over
                if (owner == null) Start(__instance);
                else again = true;
            }
            if (ReferenceEquals(owner, __instance)) Step(__instance);
        }
        catch (Exception e)
        {
            on = false;
            Log.Warning(Tag + "recipe list slices off: " + e.Message);
            Drop();
            __instance.resortRecipes = true;
            __instance.IsDirty = true;
        }
    }

    public static void Postfix(XUiC_RecipeList __instance, long __state)
    {
        if (__state == 0 || __instance.resortRecipes) return;
        double ms = (Stopwatch.GetTimestamp() - __state) * TickMs;
        builtMs = ms;
        Built b = Get(__instance);
        int n = __instance.recipeInfos.Count;
        if (n >= 20) b.MsPerRecipe = ms / n;
        Keep(b, __instance.recipeInfos);
    }

    static Built Get(XUiC_RecipeList l)
    {
        Built b;
        if (builtBy.TryGetValue(l, out b)) return b;
        if (builtBy.Count >= 32) builtBy.Clear();   // the lists live as long as the UI; a new UI makes new ones
        b = new Built();
        builtBy[l] = b;
        return b;
    }

    static void Keep(Built b, List<XUiC_RecipeList.RecipeInfo> infos)
    {
        for (int i = 0; i < infos.Count; i++)
            if (infos[i].recipe != null) b.Infos[infos[i].recipe] = infos[i];
    }

    // the list on screen has the list's recipes in its order: after a rebuild or a pass, until the recipes change
    static bool ShowsList(XUiC_RecipeList l)
    {
        List<Recipe> r = l.recipes;
        List<XUiC_RecipeList.RecipeInfo> on = l.recipeInfos;
        if (r == null || on == null || on.Count != r.Count || r.Count == 0) return false;
        for (int i = 0; i < r.Count; i++) if (!ReferenceEquals(on[i].recipe, r[i])) return false;
        return true;
    }

    // the list's (new) recipes put on screen at once, each as it was at its last check, sorted as the game sorts them;
    // false when one of them was never checked in this list (it is then rebuilt at once, as before)
    static bool ShowFromCache(XUiC_RecipeList l, Built b)
    {
        fromCache.Clear();
        List<Recipe> r = l.recipes;
        for (int i = 0; i < r.Count; i++)
        {
            XUiC_RecipeList.RecipeInfo info;
            if (r[i] == null || !b.Infos.TryGetValue(r[i], out info)) { fromCache.Clear(); return false; }
            fromCache.Add(info);
        }
        l.recipeInfos.Clear();
        l.recipeInfos.AddRange(fromCache);
        fromCache.Clear();
        l.recipeInfos.Sort(l.CompareRecipeInfos);
        l.UpdateRecipes();
        l.pageChanged = true;
        return true;
    }

    // the items as the game's update takes them: backpack and toolbelt, or a workstation's input slots
    static void Start(XUiC_RecipeList l)
    {
        owner = l;
        again = false;
        next = 0;
        done.Clear();
        passStart = Stopwatch.GetTimestamp();
        passes++;
        l.FindShowingWindow();
        items.Clear();
        items.AddRange(l.xui.PlayerInventory.GetBackpackItemStacks());
        items.AddRange(l.xui.PlayerInventory.GetToolbeltItemStacks());
        XUiC_WorkstationInputGrid grid = l.windowGroup.Controller.GetChildByType<XUiC_WorkstationInputGrid>();
        if (grid != null && (!XUiM_Recipes.DisableSmelter || !(grid is XUiC_WorkstationMaterialInputGrid)))
        {
            items.Clear();
            items.AddRange(grid.GetSlots());
        }
        todo.Clear();
        todo.AddRange(l.recipes);
    }

    static void Step(XUiC_RecipeList l)
    {
        long t0 = Stopwatch.GetTimestamp();
        long budget = (long)(BudgetMs / TickMs);
        List<Recipe> keep = l.recipes;
        shown.Clear();
        shown.AddRange(l.recipeInfos);
        try
        {
            while (next < todo.Count)
            {
                int n = Math.Min(per, todo.Count - next);
                chunk.Clear();
                for (int i = 0; i < n; i++) chunk.Add(todo[next + i]);
                pass.Clear();
                pass.AddRange(items);   // a fresh copy each time: SCore adds the nearby containers' items to it
                long c0 = Stopwatch.GetTimestamp();
                l.recipes = chunk;
                l.BuildRecipeInfosList(pass);
                l.recipes = keep;
                long c = Stopwatch.GetTimestamp() - c0;
                done.AddRange(l.recipeInfos);
                next += n;
                double each = c * TickMs / n;
                per = Math.Max(4, Math.Min(512, (int)(BudgetMs * 0.4 / Math.Max(each, 0.001))));
                // no next slice that would end past the budget (one slice is about 0.4 of it)
                if (Stopwatch.GetTimestamp() - t0 + (long)(per * each / TickMs) > budget) break;
            }
        }
        finally
        {
            l.recipes = keep;
            l.recipeInfos.Clear();
            l.recipeInfos.AddRange(shown);
            shown.Clear();
            pass.Clear();
        }
        frames++;
        double ms = (Stopwatch.GetTimestamp() - t0) * TickMs;
        if (ms > stepMsMax) stepMsMax = ms;
        if (next < todo.Count) return;
        // all checked: sorted and shown as the game's own rebuild does it
        l.recipeInfos.Clear();
        l.recipeInfos.AddRange(done);
        l.recipeInfos.Sort(l.CompareRecipeInfos);
        l.UpdateRecipes();
        l.pageChanged = true;
        l.IsDirty = true;
        Keep(Get(l), done);
        double passMs = (Stopwatch.GetTimestamp() - passStart) * TickMs;
        if (passMs > passMsMax) passMsMax = passMs;
        bool more = again;
        Drop();
        if (more) Start(l);
    }

    static void Drop()
    {
        owner = null;
        again = false;
        next = 0;
        todo.Clear();
        chunk.Clear();
        items.Clear();
        pass.Clear();
        done.Clear();
    }

    public static string MinuteText()
    {
        if (passes == 0) return "";
        string s = "recipe list checked in slices " + passes + "x (" + frames + " frames, up to " + stepMsMax.ToString("0.0")
            + " ms a frame, " + Math.Round(passMsMax) + " ms until shown; whole rebuild " + Math.Round(builtMs) + " ms)"
            + (shownAtOnce > 0 ? ", " + shownAtOnce + "x a new category or search put on screen at once from the last check" : "");
        passes = frames = shownAtOnce = 0;
        passMsMax = stepMsMax = 0;
        return s;
    }
}

// 41. (1.5.6) In a town the frame waits on drawing, and most of the draw calls are shadows: at the trader in the log of 11.12
//     4341 draw calls a frame, 2891 of them shadow casters, 25 FPS, while the GPU waited 0.1 ms (the CPU is what sends it
//     the draw calls). At the shadow distance Medium (80 m, 4 cascades) every house within 80 m is drawn once more into the
//     sun's shadow map. In a town (5 or more buildings within 70 m; left at 2 or fewer) where the FPS is under 50, the sun's
//     shadows now end at 45 m. The three near cascades keep their size in metres (4.8, 12 and 28 m at Medium), so the
//     shadows around the player look the same; only the far ones are gone, and they come back on leaving the town or when
//     the game applies its options. Only for Medium and higher; town_shadows = off keeps the game's distance everywhere.
//     The in-game test of 11.12 (Gravestowne, the same spot and view): 50 FPS with the town shadows, 47-48 without them.
//     It also showed the far shadows staying off at a trader with 60 FPS (a teleport from the town kept the 5 buildings
//     there above the "left" mark): now 30 s at 58 FPS or more in a town brings them back too (a second with a hitch takes
//     5 s off, one under 50 FPS starts over). If the FPS falls under 50 again within 90 s, they go for the rest of that
//     town, so the shadows do not flip back and forth. Test: back after 83 s at a trader with 60 FPS while a hitch still
//     started the 30 s over; then back in the town at 46 FPS they went short "until you leave it".
public static class TownShadows
{
    const string Tag = PerfFixesMod.Tag;
    const float TownDistance = 45f, Radius = 70f, MinFootprint = 100f, UnderFps = 50f, MinSecondsBetween = 10f;
    const float HighFps = 58f, HighForSeconds = 30f, StickyWithin = 90f;
    const int EnterAt = 5, LeaveAt = 2;
    static MethodInfo apply;
    static bool inTown, lowered, broken, sticky;
    static float nextCheck, lastSwitch = -100f, gameDistance, fps1, fps2, fps3, highFor, fpsLeftAt = -1000f;
    static int frames, lastCount, switches;
    static float since;
    static double secondsLowered;

    public static void Install(Harmony h)
    {
        try
        {
            apply = AccessTools.Method(typeof(GameOptionsManager), "ApplyShadowQuality");
            if (apply == null || apply.GetParameters().Length != 0) { apply = null; Log.Out(Tag + "the game's shadow options not found, town shadows off"); return; }
            h.Patch(apply, postfix: new HarmonyMethod(AccessTools.Method(typeof(TownShadows), "Applied")));
            Log.Out(Tag + "town shadows: in a town, while under 50 FPS, the sun's shadows end at 45 m (the near ones unchanged); back on leaving it or after ~30 s at 58+ FPS");
        }
        catch (Exception e) { apply = null; Log.Warning(Tag + "town shadows not installed: " + e.Message); }
    }

    // the game has just set its shadows (options changed, a world started): ours on top again while in a town
    public static void Applied()
    {
        lowered = false;
        if (inTown && !broken && Measure.TownShadowsOn) { try { Lower(); } catch (Exception) { } }
    }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (apply == null || broken) return;
        float dt = Time.unscaledDeltaTime;
        if (lowered) secondsLowered += dt;
        frames++;
        since += dt;
        float now = Time.unscaledTime;
        if (now < nextCheck) return;
        nextCheck = now + 1f;
        fps3 = fps2; fps2 = fps1; fps1 = since > 0f ? frames / since : 0f;
        frames = 0; since = 0f;
        try
        {
            GameManager gm = GameManager.Instance;
            EntityPlayerLocal p = gm != null && gm.World != null ? gm.World.GetPrimaryPlayer() : null;
            bool want = false, byFps = false;
            if (p != null && Measure.TownShadowsOn && GamePrefs.GetInt(EnumGamePrefs.OptionsGfxShadowDistance) >= 1)
            {
                lastCount = Buildings(gm, p.position);
                if (!inTown && lastCount <= LeaveAt) fpsLeftAt = -1000f;   // that town is behind: the next one starts clean
                // into a town only while it costs frames (3 s under 50 FPS); out of it when the buildings are behind,
                // or after 30 s at 58+ FPS (nothing to gain here) unless that was tried in this town already
                // a second with a hitch (a GC pause, a chunk) takes 5 s off, one under 50 FPS starts it over: at V-sync 60
                // a few such seconds a minute are normal, and in the test they kept the shadows short for 83 s
                highFor = !inTown || fps1 < UnderFps ? 0f : fps1 >= HighFps ? highFor + 1f : Math.Max(0f, highFor - 5f);
                byFps = inTown && !sticky && highFor >= HighForSeconds && lastCount > LeaveAt;
                want = inTown ? lastCount > LeaveAt && !byFps
                    : lastCount >= EnterAt && fps1 > 0f && fps2 > 0f && fps3 > 0f && (fps1 + fps2 + fps3) / 3f < UnderFps;
            }
            if (want != inTown && (p == null || !Measure.TownShadowsOn || now - lastSwitch >= MinSecondsBetween))
            {
                inTown = want;
                lastSwitch = now;
                switches++;
                highFor = 0f;
                if (want)
                {
                    // the FPS fell again soon after the far shadows came back: they stay off for the rest of this town
                    sticky = now - fpsLeftAt < StickyWithin;
                    Lower();
                    Log.Out(Tag + "town shadows: in a town (" + lastCount + " buildings within 70 m, " + Math.Round((fps1 + fps2 + fps3) / 3f)
                        + " FPS): the sun's shadows end at " + TownDistance + " m instead of " + Math.Round(gameDistance) + " m"
                        + (sticky ? " until you leave it (the far shadows cost the FPS here)" : ""));
                }
                else
                {
                    bool was = lowered;
                    if (byFps) fpsLeftAt = now; else sticky = false;
                    Restore();
                    if (was) Log.Out(Tag + "town shadows: " + (p == null ? "left the world" : !Measure.TownShadowsOn ? "turned off"
                            : byFps ? HighForSeconds + " s at " + HighFps + "+ FPS in this town (" + lastCount + " buildings within 70 m)"
                            : "out of the town (" + lastCount + " buildings within 70 m)")
                        + ", the game's shadow distance " + Math.Round(QualitySettings.shadowDistance) + " m again");
                }
            }
            else if (inTown && !lowered) Lower();
            else if (!inTown && lowered) Restore();
        }
        catch (Exception e)
        {
            broken = true;
            Log.Warning(Tag + "town shadows off: " + e.Message);
            try { Restore(); } catch (Exception) { }
        }
    }

    // buildings (a footprint of 100 m² or more) whose footprint is within 70 m of the player
    static int Buildings(GameManager gm, Vector3 pos)
    {
        DynamicPrefabDecorator d = gm.GetDynamicPrefabDecorator();
        List<PrefabInstance> all = d != null ? d.allPrefabs : null;
        if (all == null) return 0;
        int n = 0;
        float r2 = Radius * Radius;
        for (int i = 0; i < all.Count; i++)
        {
            PrefabInstance pi = all[i];
            if (pi == null) continue;
            Vector3i s = pi.boundingBoxSize;
            if ((float)s.x * s.z < MinFootprint) continue;
            Vector3i b = pi.boundingBoxPosition;
            float dx = Math.Max(Math.Max(b.x - pos.x, 0f), pos.x - (b.x + s.x));
            float dz = Math.Max(Math.Max(b.z - pos.z, 0f), pos.z - (b.z + s.z));
            if (dx * dx + dz * dz <= r2) n++;
        }
        return n;
    }

    static void Lower()
    {
        float d = QualitySettings.shadowDistance;
        gameDistance = d;
        lowered = true;
        if (d <= TownDistance + 1f) return;   // already short (Low): nothing to take away
        float k = d / TownDistance;
        if (QualitySettings.shadowCascades == 4)
        {
            Vector3 s = QualitySettings.shadowCascade4Split;
            float a = Mathf.Min(s.x * k, 0.9f);
            float b = Mathf.Max(Mathf.Min(s.y * k, 0.94f), a + 0.02f);
            float c = Mathf.Max(Mathf.Min(s.z * k, 0.97f), b + 0.02f);
            QualitySettings.shadowCascade4Split = new Vector3(a, b, c);
        }
        else if (QualitySettings.shadowCascades == 2)
            QualitySettings.shadowCascade2Split = Mathf.Min(QualitySettings.shadowCascade2Split * k, 0.9f);
        QualitySettings.shadowDistance = TownDistance;
    }

    // the game's own values back, as it sets them from its options
    static void Restore()
    {
        if (!lowered) return;
        lowered = false;
        apply.Invoke(null, null);
    }

    public static string MinuteText()
    {
        if (secondsLowered <= 0 && switches == 0) return "";
        string s = "town shadows: at 45 m for " + Math.Round(secondsLowered) + " s since the last minute line (" + lastCount + " buildings within 70 m now"
            + (switches > 0 ? ", " + switches + "x in or out of a town" : "") + ")";
        secondsLowered = 0;
        switches = 0;
        return s;
    }
}

// 10. (1.4.7) Leftovers of removed zombies. Several mods keep a little state per zombie (or per held item, container, damage
//     number) in a ConditionalWeakTable. In a 4-hour game 606 entity objects were still in memory with ~14 in the world
//     (host: 477 after 2 hours); the heap grew 3.3 -> 4.8 GB, and every GC pause and the asset cleanup (1.5 -> 2.2 s) grew
//     with it. 1.4.7 blamed the tables (the old upstream Mono/Boehm issue). That was wrong: Unity's Mono fixed it in 2021,
//     and a test by Singularity's author (200 keys, none left after a full GC) confirms the tables let go. The 1.4.9 log
//     agrees: the leftovers still grew to 562 while this cleanup freed only 2, so something else holds them (the game's
//     map-marker pool is one, see DeadEntityRefs). The cleanup stays: every 30 s the entries whose key is gone from the
//     game (a destroyed object, an item whose holder was destroyed, a container no longer in the world) are removed, which
//     only drops their values early.
public static class WeakTables
{
    const string Tag = PerfFixesMod.Tag;
    const float Every = 30f;
    const double ScanBudgetMs = 3.0;

    enum Kind { UnityObject, InvData, ActionData, TileEntityKey }

    class Table
    {
        public FieldInfo Field;
        public Kind Kind;
        public string Name;
        public PropertyInfo PairKey;
        public MethodInfo Remove;
        public int FreedMinute, Held, Errors;
    }

    static readonly List<Table> tables = new List<Table>();
    static List<Assembly> asms;
    static int asmCursor = -1;
    static bool scanned;
    static float next;
    static readonly List<object> dead = new List<object>();
    static readonly object[] arg = new object[1];

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.World == null) return;
            if (!scanned) { Scan(); return; }
            float now = Time.realtimeSinceStartup;
            if (now < next) return;
            next = now + Every;
            Clean(gm.World);
        }
        catch (Exception e)
        {
            next = Time.realtimeSinceStartup + 300f;
            Log.Warning(Tag + "weak tables: " + e.Message);
        }
    }

    // First frames in a world (every mod is loaded by then): find the tables, a few assemblies per frame.
    static void Scan()
    {
        if (asmCursor < 0)
        {
            asms = null;
            try { asms = ModManager.GetLoadedAssemblies(); } catch (Exception) { }
            if (asms == null) { scanned = true; Log.Out(Tag + "weak tables: mod list not available, leftover cleanup off"); return; }
            asmCursor = 0;
        }
        long start = Stopwatch.GetTimestamp();
        Assembly self = typeof(WeakTables).Assembly;
        while (asmCursor < asms.Count && (Stopwatch.GetTimestamp() - start) * Probes.TickMs < ScanBudgetMs)
        {
            Assembly a = asms[asmCursor++];
            if (a == null || a == self || a.IsDynamic) continue;
            ScanAssembly(a);
        }
        if (asmCursor < asms.Count) return;
        scanned = true;
        asms = null;
        next = Time.realtimeSinceStartup + Every;
        if (tables.Count == 0) { Log.Out(Tag + "weak tables: none in the mods, leftover cleanup off"); return; }
        var sb = new StringBuilder();
        foreach (Table t in tables) { if (sb.Length > 0) sb.Append(", "); sb.Append(t.Name); }
        Log.Out(Tag + "weak tables: " + tables.Count + " in mods; entries whose key is gone from the game are cleared every "
            + Every + " s (" + sb + ")");
    }

    static void ScanAssembly(Assembly a)
    {
        Type[] types;
        try { types = a.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = e.Types; }
        catch (Exception) { return; }
        if (types == null) return;
        string mod = a.GetName().Name;
        try { Mod m = ModManager.GetModForAssembly(a); if (m != null) mod = m.Name; } catch (Exception) { }
        Type cwtDef = typeof(System.Runtime.CompilerServices.ConditionalWeakTable<,>);
        foreach (Type t in types)
        {
            if (t == null) continue;
            FieldInfo[] fields;
            try
            {
                if (t.ContainsGenericParameters) continue;
                fields = t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            }
            catch (Exception) { continue; }
            foreach (FieldInfo f in fields)
            {
                try
                {
                    Type ft = f.FieldType;
                    if (!ft.IsGenericType || ft.GetGenericTypeDefinition() != cwtDef) continue;
                    Type[] ga = ft.GetGenericArguments();
                    Type key = ga[0];
                    Kind kind;
                    if (typeof(UnityEngine.Object).IsAssignableFrom(key)) kind = Kind.UnityObject;
                    else if (typeof(ItemInventoryData).IsAssignableFrom(key)) kind = Kind.InvData;
                    else if (typeof(ItemActionData).IsAssignableFrom(key)) kind = Kind.ActionData;
                    else if (typeof(TileEntity).IsAssignableFrom(key)) kind = Kind.TileEntityKey;
                    else continue;
                    // 1.5.4: read through the table's own enumerator (pairs); its internal Keys list throws InvalidCastException
                    // on this Mono as soon as one entry was removed (it casts the removed-entry marker to the key type first)
                    PropertyInfo pairKey = typeof(KeyValuePair<,>).MakeGenericType(ga).GetProperty("Key");
                    MethodInfo remove = ft.GetMethod("Remove", new Type[] { key });
                    if (pairKey == null || remove == null || !typeof(IEnumerable).IsAssignableFrom(ft)) continue;
                    tables.Add(new Table { Field = f, Kind = kind, Name = mod + " " + t.Name + "." + f.Name, PairKey = pairKey, Remove = remove });
                }
                catch (Exception) { }
            }
        }
    }

    static void Clean(World world)
    {
        foreach (Table t in tables)
        {
            object cwt;
            try { cwt = t.Field.GetValue(null); } catch (Exception) { continue; }
            if (cwt == null) continue;
            // 1.5.1: reading a table's keys failed twice in 1.5 hours ("Exception has been thrown by the target of an
            // invocation", from inside the table): that table is skipped this round, the others are still cleaned.
            // 1.5.4: that was Mono's internal Keys list (InvalidCastException once an entry was removed); the table's own
            // enumerator is read now, which skips removed entries before it converts anything
            IEnumerable pairs = cwt as IEnumerable;
            if (pairs == null) continue;
            int held = 0;
            dead.Clear();
            try
            {
                foreach (object kv in pairs)
                {
                    held++;
                    object k = t.PairKey.GetValue(kv, null);
                    if (k != null && IsGone(k, t.Kind, world)) dead.Add(k);
                }
            }
            catch (Exception e)
            {
                dead.Clear();
                if (t.Errors++ == 0)
                {
                    Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                    Log.Out(Tag + "weak tables: " + t.Name + " could not be read this time (" + inner.GetType().Name + ": "
                        + inner.Message + "), skipped until the next round; told once");
                }
                continue;
            }
            int freed = 0;
            for (int i = 0; i < dead.Count; i++)
            {
                arg[0] = dead[i];
                try { if ((bool)t.Remove.Invoke(cwt, arg)) freed++; } catch (Exception) { }
            }
            arg[0] = null;
            dead.Clear();
            t.FreedMinute += freed;
            t.Held = held - freed;
        }
    }

    static bool IsGone(object k, Kind kind, World world)
    {
        try
        {
            switch (kind)
            {
                case Kind.UnityObject:
                    return (UnityEngine.Object)k == null;
                case Kind.InvData:
                    return Destroyed(((ItemInventoryData)k).holdingEntity);
                case Kind.ActionData:
                    {
                        ItemInventoryData d = ((ItemActionData)k).invData;
                        return d != null && Destroyed(d.holdingEntity);
                    }
                case Kind.TileEntityKey:
                    {
                        TileEntity te = (TileEntity)k;
                        if (te.IsRemoving) return true;
                        return !ReferenceEquals(world.GetTileEntity(te.ToWorldPos()), te);
                    }
            }
        }
        catch (Exception) { }
        return false;
    }

    // a holder that was set and has been destroyed since (a plain null holder is left alone)
    static bool Destroyed(EntityAlive e) { return !ReferenceEquals(e, null) && e == null; }

    public static string MinuteText()
    {
        int sum = 0;
        foreach (Table t in tables) sum += t.FreedMinute;
        if (sum == 0) return "";
        var sb = new StringBuilder("let go of ").Append(sum).Append(" removed objects held by weak tables (");
        bool first = true;
        foreach (Table t in tables)
        {
            if (t.FreedMinute == 0) continue;
            if (!first) sb.Append(", ");
            first = false;
            sb.Append(t.Name).Append(' ').Append(t.FreedMinute).Append(", ").Append(t.Held).Append(" live left");
            t.FreedMinute = 0;
        }
        return sb.Append(')').ToString();
    }
}

public static class CraftCache
{
    public const float Ttl = 0.5f;
    public static int MainThreadId = -1;

    static List<TileEntity> cached;
    static int cachedEntity = -1;
    static float cachedDistance;
    static bool cachedRepairs;
    static float cachedAt = -100f;
    static bool served;
    public static long Hits, Misses;

    // __0 = EntityAlive player, __1 = float distance, __2 = bool forRepairs
    public static bool Prefix(EntityAlive __0, float __1, bool __2, ref List<TileEntity> __result)
    {
        served = false;
        if (__0 == null || cached == null || Thread.CurrentThread.ManagedThreadId != MainThreadId) return true;
        float now = Time.realtimeSinceStartup;
        if (__0.entityId != cachedEntity || __1 != cachedDistance || __2 != cachedRepairs) return true;
        if (now - cachedAt > Ttl || now < cachedAt) return true;
        GameManager gm = GameManager.Instance;
        World world = gm == null ? null : gm.World;
        if (world == null) return true;
        var list = new List<TileEntity>(cached.Count);
        for (int i = 0; i < cached.Count; i++)
        {
            TileEntity te = cached[i];
            if (te == null || te.IsRemoving) continue;
            if (world.GetTileEntity(te.ToWorldPos()) != te) continue;
            list.Add(te);
        }
        __result = list;
        served = true;
        Hits++;
        return false;
    }

    public static void Postfix(EntityAlive __0, float __1, bool __2, List<TileEntity> __result)
    {
        if (served) { served = false; return; }
        if (__0 == null || __result == null || Thread.CurrentThread.ManagedThreadId != MainThreadId) return;
        cached = new List<TileEntity>(__result);
        cachedEntity = __0.entityId;
        cachedDistance = __1;
        cachedRepairs = __2;
        cachedAt = Time.realtimeSinceStartup;
        Misses++;
    }
}

public static class UnloadScheduler
{
    // The game (GameManager.gmUpdate): after 20 min it waits for a modal window to open (inventory, chest, the
    // "searching" timer of a loot container) and frees the assets right then, or at once past 60 min.
    const float Threshold = 1200f;   // the game's own interval (20 min)
    const float Hold = 1190f;
    const float Force = 3601f;       // past 60 min the game frees them at once, window or not
    // 1.5.5: 10 minutes (was 1) of waiting for the menu, the map or the game in the background before a calm moment will
    // do: in the log of 09.12 both cleanups (1.9 and 2.1 s) froze the player standing in the world, 21 min apart
    const float CalmAfter = 600f;
    const float CalmSeconds = 3f;    // standing still (or in a window) this long with nothing hostile near
    const float EnemyRange = 30f;
    const float MaxHold = 1800f;     // after 30 more minutes the game's own way again (next window that opens)
    const float BackgroundSeconds = 1f;   // 1.5.5: the game window out of focus (alt-tab) this long: nobody sees the freeze
    static float heldSince = -1f, lastCheck, calmFor, fireAt = -1f, unfocusedSince = -1f;
    static Vector3 lastPos;

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || GameManager.IsDedicatedServer || gm.World == null) return;
            if (gm.unloadAssetsDuration < Hold) { heldSince = -1f; fireAt = -1f; return; }
            EntityPlayerLocal player = gm.World.GetPrimaryPlayer();
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            if (player == null || ui == null || ui.windowManager == null) return;
            GUIWindowManager wm = ui.windowManager;
            bool safe = (wm.IsWindowOpen("ingameMenu") || wm.IsWindowOpen("map")) && gm.isAnyModalWindowOpen();
            if (safe)
            {
                if (gm.unloadAssetsDuration <= Threshold)
                {
                    gm.unloadAssetsDuration = Threshold + 1f;
                    gm.isUnloadAssetsReady = true;
                    Log.Out(PerfFixesMod.Tag + "freeing unused assets now (menu/map is open)");
                }
                heldSince = -1f;
                fireAt = -1f;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (Application.isFocused) unfocusedSince = -1f;
            else if (unfocusedSince < 0f) unfocusedSince = now;
            if (unfocusedSince >= 0f && now - unfocusedSince >= BackgroundSeconds)
            {
                fireAt = -1f;
                heldSince = -1f;
                unfocusedSince = -1f;
                gm.unloadAssetsDuration = Force;
                gm.isUnloadAssetsReady = true;
                Log.Out(PerfFixesMod.Tag + "freeing unused assets now (game window in the background)");
                return;
            }
            if (heldSince < 0f) { heldSince = now; lastCheck = now; calmFor = 0f; lastPos = player.position; }
            if (fireAt > 0f && now >= fireAt)
            {
                // the tooltip has been on screen for a few frames; now the freeze
                fireAt = -1f;
                heldSince = -1f;
                gm.unloadAssetsDuration = Force;
                gm.isUnloadAssetsReady = true;
                Log.Out(PerfFixesMod.Tag + "freeing unused assets now (calm moment, nothing hostile within " + Mathf.RoundToInt(EnemyRange) + " m)");
                return;
            }
            if (now - heldSince >= MaxHold) return;   // the game's own way: at the next window that opens
            gm.unloadAssetsDuration = Hold;
            gm.isUnloadAssetsReady = false;
            if (fireAt > 0f || now - lastCheck < 0.5f) return;
            float step = now - lastCheck;
            lastCheck = now;
            Vector3 pos = player.position;
            bool still = (pos - lastPos).sqrMagnitude < 0.25f * 0.25f;
            lastPos = pos;
            bool calm = still && !gm.World.isEventBloodMoon && !EnemyNear(gm.World, player, pos);
            calmFor = calm ? calmFor + step : 0f;
            if (Measure.CalmCleanupOn && now - heldSince >= CalmAfter && calmFor >= CalmSeconds)
            {
                fireAt = now + 0.3f;
                ModProfiler.Tip(PerfFixesMod.Say("PerfFixes: cleaning up memory, the game will freeze for 1-2 seconds.",
            "PerfFixes: очистка памяти, игра замрёт на 1-2 секунды."));
            }
        }
        catch (Exception e)
        {
            Log.Warning(PerfFixesMod.Tag + "unload scheduler: " + e.Message);
            heldSince = -1f;
            fireAt = -1f;
        }
    }

    static bool EnemyNear(World w, EntityPlayerLocal player, Vector3 pos)
    {
        if (w.Entities == null) return false;
        float r2 = EnemyRange * EnemyRange;
        List<Entity> list = w.Entities.list;
        for (int i = 0; i < list.Count; i++)
        {
            EntityAlive e = list[i] as EntityAlive;
            if (e == null || e == player || e is EntityPlayer || e.IsDead()) continue;
            if ((e.position - pos).sqrMagnitude > r2) continue;
            if (e is EntityEnemy || e is EntityEnemyAnimal || e.GetAttackTarget() != null) return true;
        }
        return false;
    }
}

// Timing probes on code that is known to be heavy in big modpacks. Each call costs a few hundred
// nanoseconds; results are summed and written once a minute by PerfMonitor.
public static class Probes
{
    public class Stat { public string Name; public long Ticks; public long Calls; public bool PerFrame; public bool Quiet; public long Mem; }
    public static readonly Dictionary<MethodBase, Stat> Stats = new Dictionary<MethodBase, Stat>();
    public static readonly List<Stat> Order = new List<Stat>();
    public static readonly double TickMs = 1000.0 / Stopwatch.Frequency;
    static int mainThread;

    public static void Install(Harmony harmony)
    {
        mainThread = Thread.CurrentThread.ManagedThreadId;
        Add(harmony, "GameManager", "gmUpdate", null, "Game", true, false, false, true);
        Add(harmony, "XUi", "OnUpdateDeltaTime", null, "UI", true, false, false, true);
        Add(harmony, "XUiC_SkillWindowGroup", "Update", null, "SkillsWindow", true);
        Add(harmony, "XUiC_SkillEntry", "Update", null, "SkillEntries", true);
        Add(harmony, "XUiC_SkillCraftingInfoWindow", "Update", null, "SkillCraftInfo", true);
        Add(harmony, "XUiC_SkillPerkInfoWindow", "Update", null, "SkillPerkInfo", true);
        Add(harmony, "XUiC_ItemStack", "Update", null, "ItemSlots", true, false, false, true);
        Add(harmony, "XUiC_RecipeList", "Update", null, "RecipeListUpd", true);
        Add(harmony, "XUiC_RecipeList", "BuildRecipeInfosList", null, "RecipeListBuild", false);
        Add(harmony, "XUiC_CraftingQueue", "Update", null, "CraftQueue", true);
        Add(harmony, "XUiM_PlayerInventory", "GetItemCount", new Type[] { typeof(ItemValue) }, "ItemCount", false);
        Add(harmony, "XUiM_PlayerInventory", "HasItems", null, "HasItems", false);
        Add(harmony, "XUiM_PlayerInventory", "GetAllItemStacks", null, "AllItemStacks", false);
        Add(harmony, "XUiC_ItemStack", "SwapItem", null, "PickUpItem", false);
        Add(harmony, "XUiC_ItemStack", "HandleSlotChangeEvent", null, "SlotChange", false);
        Add(harmony, "XUiC_LootWindow", "Update", null, "LootWindow", true);
        Add(harmony, "SCore.Features.RemoteCrafting.Scripts.RemoteCraftingUtils", "GetTileEntities",
            new Type[] { typeof(EntityAlive), typeof(float), typeof(bool) }, "ContainerSearch", false);
        // 1.4.5: what makes the backpack take 60-100 ms to open and item slots 1.5-5 ms a frame. These time the method
        // with every mod's prefixes and postfixes on it (ours run first and last).
        Add(harmony, "XUiC_ItemStack", "GetBindingValueInternal", null, "SlotBindings", true, true);
        Add(harmony, "XUiC_ItemStack", "set_ItemStack", null, "SlotSet", false, true);
        Add(harmony, "XUiC_ItemStackGrid", "Update", null, "SlotGrids", true, true);
        Add(harmony, "XUiC_BackpackWindow", "OnOpen", null, "BackpackOpen", false, true);
        Add(harmony, "XUiC_CraftingWindowGroup", "OnOpen", null, "CraftingOpen", false, true);
        try
        {
            MethodInfo open = AccessTools.Method(typeof(XUiWindowGroup), "OnOpen");
            Measure.Add(open, false, new HarmonyMethod(AccessTools.Method(typeof(Probes), "OpenPrefix")),
                new HarmonyMethod(AccessTools.Method(typeof(Probes), "OpenPostfix")), null);
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "window open probe: " + e.Message); }
        InstallGameSteps(harmony);
        if (!Measure.ProbesOn) Log.Out(PerfFixesMod.Tag + "game step and UI code timing off in settings.ini (" + Order.Count + " probes ready)");
    }

    // 1.4.7: freezes of 130-380 ms inside the game's own update ("cpu: game ... ms") with no GC, no window and no mod's
    // handler over 25 ms behind them. These time the steps of GameManager's update (each once a frame, well under a
    // microsecond of overhead); a freeze line names the steps that took 15 ms or more in that frame.
    static void InstallGameSteps(Harmony harmony)
    {
        int ok = 0;
        var missing = new List<string>();
        string[,] steps = {
            { "World", "TickEntities", "TickEntities" },
            { "World", "TickEntitiesSlice", "TickEntitiesSlice" },
            { "World", "TickEntitiesFlush", "TickEntitiesFlush" },
            { "World", "OnUpdateTick", "WorldTick" },
            { "World", "LetBlocksFall", "BlocksFall" },
            { "World", "SetEntitiesVisibleNearToLocalPlayer", "EntitiesVisible" },
            { "EntityAsyncManager", "Update", "EntitySpawn" },
            { "ThreadManager", "UpdateMainThreadTasks", "MainThreadTasks" },
            { "ChunkManager", "DetermineChunksToLoad", "ChunksToLoad" },
            { "ChunkManager", "CopyChunksToUnity", "ChunksToUnity" },
            { "ChunkManager", "GroundAlignFrameUpdate", "GroundAlign" },
            { "GameManager", "ExplodeGroupFrameUpdate", "Explosions" },
            { "GameManager", "handleGlobalActions", "GlobalActions" },
            { "GameManager", "updateTimeOfDay", "TimeOfDay" },
            { "GameManager", "updateBlockParticles", "BlockParticles" },
            { "Audio.Manager", "FrameUpdate", "Audio" },
            { "PrefabLODManager", "FrameUpdate", "PrefabLOD" },
            { "GameObjectPool", "FrameUpdate", "ObjectPool" },
            { "NavObjectManager", "Update", "NavObjects" },
            { "DismembermentManager", "Update", "Dismemberment" },
            { "WaterSimulationNative", "Update", "Water" },
            { "LockManager", "Update", "Locks" },
            { "QuestEventManager", "Update", "QuestEvents" },
            { "GameEventManager", "Update", "GameEvents" },
            { "PowerManager", "Update", "Power" },
            { "VehicleManager", "Update", "Vehicles" },
            { "TriggerManager", "Update", "Triggers" },
            { "SpeedTreeWindHistoryBufferManager", "Update", "TreeWind" },
            { "SignTextureManager", "MainThreadUpdate", "SignTextures" },
            { "WaterEvaporationManager", "UpdateEvaporation", "Evaporation" },
            { "LoadManager", "Update", "LoadManager" },
        };
        for (int i = 0; i < steps.GetLength(0); i++)
        {
            Type[] args = steps[i, 1] == "TickEntitiesSlice" ? Type.EmptyTypes : null;
            if (Add(harmony, steps[i, 0], steps[i, 1], args, steps[i, 2], true, false, true, true)) ok++;
            else missing.Add(steps[i, 2]);
        }
        Log.Out(PerfFixesMod.Tag + "freeze probes on " + ok + " game update steps" + (missing.Count > 0 ? " (not found: " + string.Join(", ", missing.ToArray()) + ")" : ""));
    }

    static bool Add(Harmony harmony, string typeName, string method, Type[] args, string name, bool perFrame, bool outer = false, bool quiet = false, bool mem = false)
    {
        try
        {
            Type t = AccessTools.TypeByName(typeName);
            MethodInfo m = null;
            if (t != null)
            {
                try { m = AccessTools.Method(t, method, args); }
                catch (AmbiguousMatchException) { m = null; }
            }
            if (m == null || m.IsAbstract || m.DeclaringType != t || m.GetMethodBody() == null)
            {
                if (!quiet) Log.Out(PerfFixesMod.Tag + "probe " + name + " not found");
                return false;
            }
            var s = new Stat { Name = name, PerFrame = perFrame, Quiet = quiet };
            Stats[m] = s;
            Order.Add(s);
            if (name == "UI") UiStat = s;
            else if (name == "Game") GameStat = s;
            var pre = new HarmonyMethod(AccessTools.Method(typeof(Probes), mem ? "PrefixMem" : "Prefix"));
            var post = new HarmonyMethod(AccessTools.Method(typeof(Probes), mem ? "PostfixMem" : "Postfix"));
            if (outer) { pre.priority = Priority.First; post.priority = Priority.Last; }
            Measure.Add(m, false, pre, post, null);
            return true;
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "probe " + name + ": " + e.Message); return false; }
    }

    public static void Prefix(out long __state) { __state = Stopwatch.GetTimestamp(); }

    public static void Postfix(long __state, MethodBase __originalMethod)
    {
        if (Thread.CurrentThread.ManagedThreadId != mainThread) return;
        Record(__originalMethod, Stopwatch.GetTimestamp() - __state, 0);
    }

    // 1.4.9: the game update, the UI and the game's steps also count what they allocate
    public struct MemState { public long T, M; }

    public static void PrefixMem(out MemState __state) { __state.T = Stopwatch.GetTimestamp(); __state.M = Alloc.Now(); }

    public static void PostfixMem(MemState __state, MethodBase __originalMethod)
    {
        if (Thread.CurrentThread.ManagedThreadId != mainThread) return;
        long d = Stopwatch.GetTimestamp() - __state.T;
        Record(__originalMethod, d, Alloc.Since(__state.M));
    }

    static void Record(MethodBase method, long d, long dm)
    {
        Stat s;
        if (method != null && Stats.TryGetValue(method, out s))
        {
            s.Ticks += d;
            s.Calls++;
            s.Mem += dm;
            if (ReferenceEquals(s, UiStat)) UiFrame += d;
            else if (ReferenceEquals(s, GameStat))
            {
                GameFrame += d;
                // the game's update is over: its slow steps belong to this frame
                for (int i = 0; i < stepN; i++) { doneNames[i] = stepNames[i]; doneTicks[i] = stepTicks[i]; }
                doneN = stepN;
                stepN = 0;
            }
            else if (s.Quiet) { if (d >= SlowStepTicks) AddSlowStep(s.Name, d); }
            else if (d > TopFrame) { TopFrame = d; TopName = s.Name; }
        }
    }

    // Per frame (since the last GameUpdate): time in the game update, in the UI, and the slowest single probed call.
    // Tells whether a freeze is game logic, UI, or neither (rendering / GPU / loading).
    static Stat UiStat, GameStat;
    public static long UiFrame, GameFrame, TopFrame;
    public static string TopName;

    static long lastUi, lastGame, lastTop;
    static string lastTopName;

    // 1.4.7: game update steps of 15 ms or more. They run inside the game's update, before the mods' GameUpdate handlers
    // (where TakeFrame runs), so they are handed over when the game's update ends and taken with the next frame's data.
    const int SlowMax = 4;
    static readonly long SlowStepTicks = Stopwatch.Frequency * 15 / 1000;
    static readonly string[] stepNames = new string[SlowMax], doneNames = new string[SlowMax], lastNames = new string[SlowMax];
    static readonly long[] stepTicks = new long[SlowMax], doneTicks = new long[SlowMax], lastTicks = new long[SlowMax];
    static int stepN, doneN, lastN;

    static void AddSlowStep(string name, long d)
    {
        if (stepN < SlowMax) { stepNames[stepN] = name; stepTicks[stepN] = d; stepN++; return; }
        int min = 0;
        for (int i = 1; i < SlowMax; i++) if (stepTicks[i] < stepTicks[min]) min = i;
        if (d > stepTicks[min]) { stepNames[min] = name; stepTicks[min] = d; }
    }

    public static void TakeFrame()   // every frame, no allocation
    {
        lastUi = UiFrame; lastGame = GameFrame; lastTop = TopFrame; lastTopName = TopName;
        UiFrame = GameFrame = TopFrame = 0;
        TopName = null;
        for (int i = 0; i < doneN; i++) { lastNames[i] = doneNames[i]; lastTicks[i] = doneTicks[i]; }
        lastN = doneN;
        doneN = 0;
    }

    public static string FrameText()   // only for a freeze
    {
        var sb = new StringBuilder("game ").Append(Math.Round(lastGame * TickMs)).Append(" ms");
        if (lastN > 0)
        {
            sb.Append(" (");
            var used = new bool[lastN];
            for (int k = 0; k < lastN; k++)
            {
                int best = -1;
                for (int i = 0; i < lastN; i++) if (!used[i] && (best < 0 || lastTicks[i] > lastTicks[best])) best = i;
                used[best] = true;
                if (k > 0) sb.Append(", ");
                sb.Append(lastNames[best]).Append(' ').Append(Math.Round(lastTicks[best] * TickMs)).Append(" ms");
            }
            sb.Append(')');
        }
        sb.Append(", UI ").Append(Math.Round(lastUi * TickMs)).Append(" ms");
        if (lastTop * TickMs >= 20.0) sb.Append(", ").Append(lastTopName).Append(' ').Append(Math.Round(lastTop * TickMs)).Append(" ms");
        return sb.ToString();
    }

    // once a minute: the heaviest game update steps
    public static string StepsText(int frames)
    {
        var l = new List<KeyValuePair<string, double>>();
        foreach (Stat s in Order)
        {
            if (!s.Quiet) continue;
            if (s.Calls > 0 && frames > 0)
            {
                double ms = s.Ticks * TickMs / frames;
                if (ms >= 0.1) l.Add(new KeyValuePair<string, double>(s.Name, ms));
            }
            s.Calls = 0;
            s.Ticks = 0;
        }
        if (l.Count == 0) return "";
        l.Sort((a, b) => b.Value.CompareTo(a.Value));
        var sb = new StringBuilder();
        for (int i = 0; i < l.Count && i < 8; i++)
        {
            if (i > 0) sb.Append("; ");
            sb.Append(l[i].Key).Append(' ').Append(l[i].Value.ToString("0.00"));
        }
        return sb.ToString();
    }

    // 1.4.9: once a minute, what the game update (and its heaviest steps), the UI and the item slots allocated
    public static string MemText()
    {
        long game = 0, ui = 0, slots = 0;
        var l = new List<KeyValuePair<string, long>>();
        foreach (Stat s in Order)
        {
            if (ReferenceEquals(s, GameStat)) game = s.Mem;
            else if (ReferenceEquals(s, UiStat)) ui = s.Mem;
            else if (s.Name == "ItemSlots") slots = s.Mem;
            else if (s.Quiet && s.Mem >= 256 * 1024) l.Add(new KeyValuePair<string, long>(s.Name, s.Mem));
            s.Mem = 0;
        }
        if (game + ui + slots <= 0) return "";
        l.Sort((a, b) => b.Value.CompareTo(a.Value));
        var sb = new StringBuilder();
        sb.Append("game update ").Append(Alloc.Mb(game));
        for (int i = 0; i < l.Count && i < 8; i++) sb.Append(i == 0 ? " (" : "; ").Append(l[i].Key).Append(' ').Append(Alloc.Mb(l[i].Value));
        if (l.Count > 0) sb.Append(')');
        sb.Append("; UI ").Append(Alloc.Mb(ui)).Append(" (item slots ").Append(Alloc.Mb(slots)).Append(')');
        return sb.ToString();
    }

    // 1.4.6: slow window opens are summed per window and written once a minute (a line for each open spammed the console)
    static readonly Dictionary<string, double[]> slowOpens = new Dictionary<string, double[]>();   // id -> {count, sum ms, max ms}

    public static void OpenPrefix(out long __state) { __state = Stopwatch.GetTimestamp(); }

    public static void OpenPostfix(long __state, XUiWindowGroup __instance)
    {
        double ms = (Stopwatch.GetTimestamp() - __state) * TickMs;
        if (ms < 50.0 || __instance == null) return;
        try
        {
            string id = __instance.Id ?? "?";
            double[] a;
            if (!slowOpens.TryGetValue(id, out a)) { a = new double[3]; slowOpens[id] = a; }
            a[0] += 1; a[1] += ms;
            if (ms > a[2]) a[2] = ms;
        }
        catch (Exception) { }
    }

    public static string SlowOpensText()
    {
        if (slowOpens.Count == 0) return "";
        var l = new List<KeyValuePair<string, double[]>>(slowOpens);
        l.Sort((a, b) => b.Value[1].CompareTo(a.Value[1]));
        var sb = new StringBuilder();
        for (int j = 0; j < l.Count && j < 8; j++)
        {
            if (j > 0) sb.Append("; ");
            double[] a = l[j].Value;
            sb.Append(l[j].Key).Append(' ').Append((int)a[0]).Append("x avg ").Append(Math.Round(a[1] / a[0]))
              .Append(" max ").Append(Math.Round(a[2])).Append(" ms");
        }
        slowOpens.Clear();
        return sb.ToString();
    }

    public static void ClearSlowOpens() { slowOpens.Clear(); }

    public static string Report(int frames)
    {
        var sb = new StringBuilder();
        foreach (Stat s in Order)
        {
            if (s.Calls == 0 || s.Quiet) continue;
            double ms = s.Ticks * TickMs;
            if (ms >= 1.0)
            {
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(s.Name).Append(' ');
                if (s.PerFrame && frames > 0) sb.Append((ms / frames).ToString("0.00")).Append(" ms/frame");
                else sb.Append(s.Calls).Append("x ").Append(Math.Round(ms)).Append(" ms");
            }
            s.Calls = 0;
            s.Ticks = 0;
        }
        return sb.ToString();
    }
}

// 12. (1.4.9) Freezes of 130-220 ms in the engine's "ScriptRunBehaviourLateUpdate" / "FixedUpdate" steps while the game's update
//     and the UI were quick: those steps run every script's LateUpdate / FixedUpdate, and nothing said whose. A minute into a
//     world, the mods' own per-frame scripts (Update, LateUpdate, FixedUpdate of their MonoBehaviours) and the game's own
//     LateUpdate / FixedUpdate scripts are timed for good, only those nobody else patches: two time stamps a call. A call of
//     20 ms or more is named in the freeze line ("scripts: ...") and counted in a line once a minute. The wrapping is spread
//     over frames (a few ms each). If they turn out to be called so often that the timing would cost frame time, it is taken
//     off again. Nothing they do changes.
//     1.5.0 also timed the game's Update scripts, the mods' render scripts and the mods' patches on UI windows: 682 methods,
//     726 timed calls a frame, and the only game on it ran at 22-26 FPS (with a profiler run on top). 1.5.1 is back to the
//     1.4.9 set; what stays is that after 10 s, methods called over 400 times a frame are left out one by one.
public static class SlowScripts
{
    const double SlowMs = 20.0;
    const double ScanBudgetMs = 3.0, PatchBudgetMs = 4.0;
    const int CheckFrames = 600, MaxCallsPerFrame = 3000, HotPerFrame = 400;
    static readonly long SlowTicks = (long)(Stopwatch.Frequency * SlowMs / 1000.0);
    static int mainThread = -1;
    static float inWorld;
    enum Stage { Waiting, Scanning, Wrapping, Checking, Done, Off }
    static Stage stage = Stage.Waiting;
    static List<Assembly> asms;
    static int asmCursor, patchCursor, wrapped, failed, checkFrames;
    static long calls;
    static MethodInfo preM, finM;
    static readonly List<MethodInfo> todo = new List<MethodInfo>();
    static readonly List<MethodInfo> done = new List<MethodInfo>();
    static readonly Dictionary<MethodBase, string> label = new Dictionary<MethodBase, string>();
    static readonly Dictionary<MethodBase, long[]> minute = new Dictionary<MethodBase, long[]>();   // {calls, max ticks}
    // 1.5.0: calls per method while checking, to leave out the very frequent ones one by one
    static bool counting;
    static readonly Dictionary<MethodBase, int> perMethod = new Dictionary<MethodBase, int>();
    static int hotDropped;
    const int Keep = 3;
    static readonly MethodBase[] curM = new MethodBase[Keep], lastM = new MethodBase[Keep];
    static readonly long[] curT = new long[Keep], lastT = new long[Keep];
    static int curN, lastN;

    // 1.5.1: the measuring switch. Off: the wrappers are taken off (4 ms of that a frame) and nothing more is done. On again:
    // once they are all off, it starts over, without the minute of waiting when already in a world.
    static bool off;
    static readonly List<MethodInfo> unwrapQueue = new List<MethodInfo>();
    static float unwrapStart;

    public static void SetOn(bool on)
    {
        if (on == !off) return;
        off = !on;
        if (!off) return;
        counting = false;
        todo.Clear();
        if (unwrapQueue.Count == 0) unwrapStart = Time.realtimeSinceStartup;
        unwrapQueue.AddRange(done);
        done.Clear();
        minute.Clear();
        curN = lastN = 0;
        types = null;
        asms = null;
        stage = Stage.Off;
    }

    static void StepUnwrap()
    {
        Harmony h = Measure.HScripts;
        long start = Stopwatch.GetTimestamp();
        int n = 0;
        while (n < unwrapQueue.Count && (Stopwatch.GetTimestamp() - start) * Probes.TickMs < PatchBudgetMs)
        {
            try { h.Unpatch(unwrapQueue[n], HarmonyPatchType.All, Measure.ScriptsId); } catch (Exception) { }
            n++;
        }
        int left = unwrapQueue.Count - n;
        unwrapQueue.RemoveRange(0, n);
        if (left == 0) Log.Out(PerfFixesMod.Tag + "slow script timing off, wrappers taken off in " + (Time.realtimeSinceStartup - unwrapStart).ToString("0.0") + " s");
    }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (unwrapQueue.Count > 0) { StepUnwrap(); return; }
        if (stage == Stage.Off)
        {
            if (off) return;
            label.Clear();
            wrapped = failed = hotDropped = 0;
            inWorld = 60f;
            stage = Stage.Waiting;
        }
        if (stage == Stage.Done) return;
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || GameManager.IsDedicatedServer || gm.World == null || gm.World.GetPrimaryPlayer() == null) { inWorld = 0f; return; }
            if (mainThread < 0) mainThread = Thread.CurrentThread.ManagedThreadId;
            switch (stage)
            {
                case Stage.Waiting:
                    inWorld += Time.unscaledDeltaTime;
                    if (inWorld < 60f) return;
                    stage = Stage.Scanning;
                    asmCursor = 0;
                    asms = null;
                    try { asms = ModManager.GetLoadedAssemblies(); } catch (Exception) { }
                    if (asms == null) { stage = Stage.Done; Log.Out(PerfFixesMod.Tag + "slow script timing: mod list not available, off"); }
                    return;
                case Stage.Scanning: Scan(); return;
                case Stage.Wrapping: Wrap(); return;
                case Stage.Checking:
                    if (++checkFrames < CheckFrames) return;
                    counting = false;
                    long perFrame = calls / CheckFrames;
                    // methods called hundreds of times a frame (a script on every entity, a patch on every slot): the timing
                    // would cost more than it tells, and one of their calls is never the 20 ms one
                    var hot = new List<MethodInfo>();
                    foreach (MethodInfo m in done)
                    {
                        int c;
                        if (perMethod.TryGetValue(m, out c) && c / CheckFrames > HotPerFrame) { hot.Add(m); perFrame -= c / CheckFrames; }
                    }
                    foreach (MethodInfo m in hot) Unwrap(m);
                    hotDropped = hot.Count;
                    perMethod.Clear();
                    if (perFrame > MaxCallsPerFrame)
                    {
                        UnwrapAll();
                        Log.Out(PerfFixesMod.Tag + "slow script timing off again: " + perFrame + " calls a frame, the timing itself would cost frame time");
                    }
                    else Log.Out(PerfFixesMod.Tag + "slow script timing: " + Math.Max(0, perFrame) + " timed calls a frame"
                        + (hotDropped > 0 ? " (" + hotDropped + " methods called over " + HotPerFrame + " times a frame left out)" : ""));
                    stage = Stage.Done;
                    return;
            }
        }
        catch (Exception e) { stage = Stage.Done; Log.Warning(PerfFixesMod.Tag + "slow script timing: " + e.Message); }
    }

    // the mods' assemblies, then the game's own (LateUpdate / FixedUpdate only), a few hundred types a frame
    static Type[] types;
    static int typeCursor;
    static string asmMod;
    static bool asmIsGame;

    static void Scan()
    {
        long start = Stopwatch.GetTimestamp();
        Assembly self = typeof(SlowScripts).Assembly;
        Assembly game = typeof(GameManager).Assembly;
        while ((Stopwatch.GetTimestamp() - start) * Probes.TickMs < ScanBudgetMs)
        {
            if (types == null || typeCursor >= types.Length)
            {
                types = null;
                if (asmCursor > asms.Count) break;
                Assembly a = asmCursor < asms.Count ? asms[asmCursor] : game;
                asmCursor++;
                if (a == null || a == self || a.IsDynamic || (a == game && asmCursor <= asms.Count)) continue;
                asmIsGame = a == game;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch (Exception) { types = null; }
                typeCursor = 0;
                asmMod = asmIsGame ? "game" : a.GetName().Name;
                if (!asmIsGame) try { Mod m = ModManager.GetModForAssembly(a); if (m != null) asmMod = m.Name; } catch (Exception) { }
                continue;
            }
            int end = Math.Min(types.Length, typeCursor + 200);
            for (; typeCursor < end; typeCursor++)
            {
                Type t = types[typeCursor];
                try
                {
                    if (t == null || t.ContainsGenericParameters || !typeof(MonoBehaviour).IsAssignableFrom(t)) continue;
                    foreach (MethodInfo mi in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        string n = mi.Name;
                        if (n != "LateUpdate" && n != "FixedUpdate" && (asmIsGame || n != "Update")) continue;
                        if (mi.GetParameters().Length != 0 || label.ContainsKey(mi)) continue;
                        if (asmIsGame ? !GameMethodOk(mi) : !ModProfiler.Patchable(mi, self)) continue;
                        label[mi] = asmMod + " " + t.Name + "." + n;
                        todo.Add(mi);
                    }
                }
                catch (Exception) { }
            }
        }
        if (types != null || asmCursor <= asms.Count) return;
        asms = null;
        patchCursor = 0;
        stage = Stage.Wrapping;
    }

    // a game script method: plain, and not patched by another mod (rebuilding those costs, and the mod's own code would
    // be counted as the game's)
    static bool GameMethodOk(MethodInfo m)
    {
        if (m.IsAbstract || m.ContainsGenericParameters || m.DeclaringType == null || m.DeclaringType.ContainsGenericParameters) return false;
        if ((m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Native)) != 0) return false;
        try
        {
            Patches info = Harmony.GetPatchInfo(m);
            if (info != null)
                foreach (string o in info.Owners)
                    if (!PerfFixesMod.Ours(o)) return false;
        }
        catch (Exception) { return false; }
        return true;
    }

    static void Wrap()
    {
        Harmony h = Measure.HScripts;
        if (h == null) { stage = Stage.Done; return; }
        if (preM == null)
        {
            preM = AccessTools.Method(typeof(SlowScripts), "Prefix");
            finM = AccessTools.Method(typeof(SlowScripts), "Finalizer");
        }
        var pre = new HarmonyMethod(preM);
        var fin = new HarmonyMethod(finM);
        long start = Stopwatch.GetTimestamp();
        while (patchCursor < todo.Count && (Stopwatch.GetTimestamp() - start) * Probes.TickMs < PatchBudgetMs)
        {
            MethodInfo m = todo[patchCursor++];
            try { h.Patch(m, prefix: pre, finalizer: fin); wrapped++; done.Add(m); }
            catch (Exception) { failed++; label.Remove(m); }
        }
        if (patchCursor < todo.Count) return;
        todo.Clear();
        calls = 0;
        checkFrames = 0;
        perMethod.Clear();
        counting = true;
        stage = Stage.Checking;
        Log.Out(PerfFixesMod.Tag + "slow script timing on: " + wrapped + " per-frame script methods (mods' Update/LateUpdate/FixedUpdate, the game's LateUpdate/FixedUpdate)"
            + (failed > 0 ? ", " + failed + " could not be wrapped" : "") + "; calls of " + SlowMs + " ms or more are named in freeze lines");
    }

    static void Unwrap(MethodInfo m)
    {
        try { Measure.HScripts.Unpatch(m, HarmonyPatchType.All, Measure.ScriptsId); } catch (Exception) { }
        done.Remove(m);
    }

    static void UnwrapAll()
    {
        counting = false;
        foreach (MethodInfo m in done)
            try { Measure.HScripts.Unpatch(m, HarmonyPatchType.All, Measure.ScriptsId); } catch (Exception) { }
        done.Clear();
        minute.Clear();
        curN = lastN = 0;
    }

    public static void Prefix(out long __state) { calls++; __state = Stopwatch.GetTimestamp(); }

    public static void Finalizer(long __state, MethodBase __originalMethod)
    {
        long d = Stopwatch.GetTimestamp() - __state;
        if (counting && __originalMethod != null && Thread.CurrentThread.ManagedThreadId == mainThread)
        {
            int c;
            perMethod.TryGetValue(__originalMethod, out c);
            perMethod[__originalMethod] = c + 1;
        }
        if (d < SlowTicks || __originalMethod == null || Thread.CurrentThread.ManagedThreadId != mainThread) return;
        long[] s;
        if (!minute.TryGetValue(__originalMethod, out s)) { s = new long[2]; minute[__originalMethod] = s; }
        s[0]++;
        if (d > s[1]) s[1] = d;
        if (curN < Keep) { curM[curN] = __originalMethod; curT[curN] = d; curN++; return; }
        int min = 0;
        for (int i = 1; i < Keep; i++) if (curT[i] < curT[min]) min = i;
        if (d > curT[min]) { curM[min] = __originalMethod; curT[min] = d; }
    }

    // At the start of every engine frame (with FrameParts' frame), so a freeze line gets the same frame as its engine steps.
    public static void TakeFrame()
    {
        for (int i = 0; i < curN; i++) { lastM[i] = curM[i]; lastT[i] = curT[i]; curM[i] = null; }
        lastN = curN;
        curN = 0;
    }

    static string Label(MethodBase m)
    {
        string s;
        if (m != null && label.TryGetValue(m, out s)) return s;
        return m == null ? "?" : m.Name;
    }

    public static string FrameText()   // only for a freeze
    {
        if (lastN == 0) return "";
        var sb = new StringBuilder("scripts: ");
        for (int i = 0; i < lastN; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(Label(lastM[i])).Append(' ').Append(Math.Round(lastT[i] * Probes.TickMs)).Append(" ms");
        }
        return sb.ToString();
    }

    public static string MinuteText()
    {
        if (minute.Count == 0) return "";
        var l = new List<KeyValuePair<MethodBase, long[]>>(minute);
        l.Sort((a, b) => b.Value[1].CompareTo(a.Value[1]));
        var sb = new StringBuilder();
        for (int i = 0; i < l.Count && i < 6; i++)
        {
            if (i > 0) sb.Append("; ");
            sb.Append(Label(l[i].Key)).Append(' ').Append(l[i].Value[0]).Append("x, max ").Append(Math.Round(l[i].Value[1] * Probes.TickMs)).Append(" ms");
        }
        minute.Clear();
        return sb.ToString();
    }

    public static void ClearMinute() { minute.Clear(); }
}

public static class PerfMonitor
{
    const float HitchSeconds = 0.15f;
    const float Interval = 60f;
    static float playingFor;
    static int lastGc = -1;
    static float lastUnloadTimer;
    static float lastHitchLine;
    static int suppressed;
    static string lastModal = "";
    static readonly List<float> frameMs = new List<float>(8192);
    static int over50, over150, gcCount, gcHitches;
    static float windowStart = -1f;
    static string worstWhat = "";
    static float worstMs;

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || GameManager.IsDedicatedServer || gm.World == null) { Reset(); return; }
            EntityPlayerLocal player = gm.World.GetPrimaryPlayer();
            if (player == null) { Reset(); return; }
            float dt = Time.unscaledDeltaTime;
            Probes.TakeFrame();
            if (!FrameParts.Timing) SlowScripts.TakeFrame();
            int gc = GC.CollectionCount(0);
            bool gcRan = lastGc >= 0 && gc != lastGc;
            lastGc = gc;
            // Incremental GC: the collection count may tick a frame or two after the pause, so a big heap drop counts too.
            long heap = GC.GetTotalMemory(false);
            bool heapDrop = lastHeap > 0 && heap < lastHeap - HeapDropBytes;
            lastHeap = heap;
            // 1.4.9: allocations this frame (exact: the main thread's; else the heap's growth, frames with a GC left out)
            long am = Alloc.Exact ? Alloc.Now() : heap;
            if (lastAlloc > 0 && am > lastAlloc && (Alloc.Exact || !(gcRan || heapDrop))) allocWindow += am - lastAlloc;
            lastAlloc = am;
            float msNow = dt * 1000f;
            if (gcRan || heapDrop)
            {
                float p = Math.Max(msNow, Math.Max(prev1, Math.Max(prev2, prev3)));
                if (p > gcPauseMs) gcPauseMs = p;
            }
            prev3 = prev2; prev2 = prev1; prev1 = msNow;
            if (pendingFrames > 0)
            {
                if (gcRan || heapDrop) pendingGc = true;
                if (--pendingFrames == 0) LogPendingHitch();
            }
            bool unloaded = gm.unloadAssetsDuration + 1f < lastUnloadTimer;
            lastUnloadTimer = gm.unloadAssetsDuration;
            string modal = ModalWindows();
            bool opened = modal != lastModal && modal.Length > lastModal.Length;
            string modalBefore = lastModal;
            lastModal = modal;
            playingFor += dt;
            float now = Time.realtimeSinceStartup;
            if (playingFor < 60f) { windowStart = now; ClearWindow(); return; }

            float ms = dt * 1000f;
            if (frameMs.Count < 20000) frameMs.Add(ms);
            if (gcRan) gcCount++;
            if (ms > 50f) over50++;
            if (dt > HitchSeconds)
            {
                over150++;
                if (pendingFrames > 0) LogPendingHitch();
                pendingMs = ms;
                pendingAt = now;
                pendingGc = gcRan || heapDrop;
                pendingWhat = (unloaded ? "asset cleanup, " : "")
                    + (opened ? "opened " + Diff(modalBefore, modal) + ", " : "")
                    + "windows: " + (modal.Length > 0 ? modal : "none")
                    + (player.AttachedToEntity != null ? ", in vehicle" : "")
                    + (Measure.ProbesOn ? "; cpu: " + Probes.FrameText() : "");
                string eng = FrameParts.LastFrameText();
                if (eng.Length > 0) pendingWhat += "; engine: " + eng;
                string scripts = SlowScripts.FrameText();
                if (scripts.Length > 0) pendingWhat += "; " + scripts;
                pendingFrames = 3;   // the next frames may still show the GC that caused it
            }
            if (now - windowStart >= Interval) { Flush(gm, player); windowStart = now; }
        }
        catch (Exception) { }
    }

    const long HeapDropBytes = 32L * 1024 * 1024;
    static long lastHeap, lastAlloc, allocWindow;
    static float prev1, prev2, prev3, gcPauseMs;
    static int pendingFrames;
    static bool pendingGc;
    static float pendingMs, pendingAt;
    static string pendingWhat = "";

    static void LogPendingHitch()
    {
        pendingFrames = 0;
        string what = (pendingGc ? "GC, " : "") + pendingWhat;
        if (pendingGc) gcHitches++;
        if (pendingMs > worstMs) { worstMs = pendingMs; worstWhat = what; }
        if (pendingAt - lastHitchLine >= 1f)
        {
            Log.Out(PerfFixesMod.Tag + "freeze " + Mathf.RoundToInt(pendingMs) + " ms (" + what + ")"
                + (suppressed > 0 ? " +" + suppressed + " more" : ""));
            lastHitchLine = pendingAt;
            suppressed = 0;
        }
        else suppressed++;
    }

    static void Reset()
    {
        playingFor = 0f;
        lastGc = -1;
        lastHeap = 0;
        lastAlloc = 0;
        pendingFrames = 0;
        ClearWindow();
    }

    static void ClearWindow()
    {
        frameMs.Clear();
        allocWindow = 0;
        over50 = over150 = gcCount = gcHitches = 0;
        gcPauseMs = 0f;
        worstMs = 0f;
        worstWhat = "";
        Probes.Report(0);
        Probes.StepsText(0);
        Probes.MemText();
        Probes.ClearSlowOpens();
        SlowScripts.ClearMinute();
        FrameParts.Clear();
        CraftCache.Hits = CraftCache.Misses = 0;
    }

    static void Flush(GameManager gm, EntityPlayerLocal player)
    {
        int n = frameMs.Count;
        if (n == 0) return;
        float total = 0f;
        for (int i = 0; i < n; i++) total += frameMs[i];
        frameMs.Sort();
        float p50 = frameMs[n / 2];
        float p99 = frameMs[Math.Min(n - 1, (int)(n * 0.99f))];
        float max = frameMs[n - 1];
        float fps = total > 0f ? n * 1000f / total : 0f;
        float low1 = p99 > 0f ? 1000f / p99 : 0f;

        World w = gm.World;
        int ents = w.Entities != null ? w.Entities.Count : 0;
        int zombies = 0;
        if (w.Entities != null)
            for (int i = 0; i < w.Entities.list.Count; i++)
                if (w.Entities.list[i] is EntityEnemy) zombies++;
        int players = w.Players != null ? w.Players.Count : 0;
        Vector3 pos = player.GetPosition();
        string biome = player.biomeStandingOn != null ? player.biomeStandingOn.m_sBiomeName : "?";
        long heapMb = GC.GetTotalMemory(false) / (1024 * 1024);
        long unityMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);

        var sb = new StringBuilder(PerfFixesMod.Tag);
        sb.Append(Measure.FixesOn ? "min: FPS " : "min (NO FIXES): FPS ").Append(Mathf.RoundToInt(fps)).Append(" (1% low ").Append(Mathf.RoundToInt(low1)).Append(")");
        sb.Append(" | frame ms p50 ").Append(p50.ToString("0.0")).Append(" p99 ").Append(p99.ToString("0.0"))
          .Append(" max ").Append(Mathf.RoundToInt(max));
        sb.Append(" | >50ms ").Append(over50).Append(" >150ms ").Append(over150);
        sb.Append(" | GC ").Append(gcCount);
        if (gcPauseMs > 0f) sb.Append(" (slowest frame near GC ").Append(Mathf.RoundToInt(gcPauseMs)).Append(" ms)");
        if (gcHitches > 0) sb.Append(" GC freezes ").Append(gcHitches);
        sb.Append(" heap ").Append(heapMb).Append("MB unity ").Append(unityMb).Append("MB ")
          .Append(Alloc.Kind).Append(' ').Append(Alloc.Mb(allocWindow)).Append("MB");
        sb.Append(" | ents ").Append(ents).Append(" zombies ").Append(zombies).Append(" players ").Append(players)
          .Append(" (entity objects in memory ").Append(Entity.InstanceCount).Append(')');
        sb.Append(" | ").Append(biome).Append(' ').Append(Mathf.RoundToInt(pos.x)).Append(',').Append(Mathf.RoundToInt(pos.z));
        if (player.AttachedToEntity != null) sb.Append(" vehicle");
        if (w.isEventBloodMoon) sb.Append(" BLOODMOON");
        sb.Append(w.IsDaytime() ? " day" : " night");
        sb.Append(Measure.MinuteText());
        if (worstMs > 150f) sb.Append(" | worst ").Append(Mathf.RoundToInt(worstMs)).Append(" ms: ").Append(worstWhat);
        Log.Out(sb.ToString());

        try { ModProfiler.OnMinute(fps, w.isEventBloodMoon); } catch (Exception) { }
        string cpu = Probes.Report(n);
        if (CraftCache.Hits + CraftCache.Misses > 0)
            cpu += (cpu.Length > 0 ? "; " : "") + "container cache " + CraftCache.Misses + " searched/" + CraftCache.Hits + " reused";
        if (cpu.Length > 0) Log.Out(PerfFixesMod.Tag + "cpu: " + cpu);
        string steps = Probes.StepsText(n);
        if (steps.Length > 0) Log.Out(PerfFixesMod.Tag + "game steps ms/frame: " + steps);
        string mem = Probes.MemText();
        if (mem.Length > 0) Log.Out(PerfFixesMod.Tag + "memory " + Alloc.Kind + " this minute, MB: " + mem);
        try { FrameParts.WriteMinute(n); } catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "engine: " + e.Message); }
        try
        {
            string opens = Probes.SlowOpensText();
            if (opens.Length > 0) Log.Out(PerfFixesMod.Tag + "windows slow to open (over 50 ms): " + opens);
            string other = OtherMods.MinuteText();
            if (other.Length > 0) Log.Out(PerfFixesMod.Tag + "other mods: " + other);
            string town = TownShadows.MinuteText();
            if (town.Length > 0) Log.Out(PerfFixesMod.Tag + town);
            string slow = SlowScripts.MinuteText();
            if (slow.Length > 0) Log.Out(PerfFixesMod.Tag + "slow script calls (20 ms or more): " + slow);
        }
        catch (Exception) { }

        frameMs.Clear();
        allocWindow = 0;
        over50 = over150 = gcCount = gcHitches = 0;
        gcPauseMs = 0f;
        worstMs = 0f;
        worstWhat = "";
        CraftCache.Hits = CraftCache.Misses = 0;
    }

    // 1.4.9: built only when the open modal windows change (it was a new string every frame)
    static int modalSig = int.MinValue;
    static string modalText = "";

    static string ModalWindows()
    {
        LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
        if (ui == null || ui.windowManager == null || ui.windowManager.openWindows == null) return "";
        List<GUIWindow> open = ui.windowManager.openWindows;
        int sig = 17;
        for (int i = 0; i < open.Count; i++)
        {
            GUIWindow w = open[i];
            if (w == null || !w.isModal) continue;
            sig = unchecked(sig * 31 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(w));
        }
        if (sig == modalSig) return modalText;
        var sb = new StringBuilder();
        for (int i = 0; i < open.Count; i++)
        {
            GUIWindow w = open[i];
            if (w == null || !w.isModal) continue;
            if (sb.Length > 0) sb.Append(',');
            sb.Append(w.Id);
        }
        modalSig = sig;
        modalText = sb.ToString();
        return modalText;
    }

    static string Diff(string before, string now)
    {
        var had = new HashSet<string>(before.Split(','));
        var sb = new StringBuilder();
        foreach (string s in now.Split(','))
            if (s.Length > 0 && !had.Contains(s)) { if (sb.Length > 0) sb.Append(','); sb.Append(s); }
        return sb.ToString();
    }
}

// Census of things that cost frame time outside of C# code (extra cameras, animators, particles...),
// and an on-demand profiler of mod code on the main thread.
//
// The profiler times the mods' own code, not the game's: the prefix/postfix/finalizer methods every mod
// added with Harmony, mods' own Update/LateUpdate/FixedUpdate scripts and their per-frame ModEvents handlers.
// These are small methods nobody else patches, so wrapping them is quick. (1.4.0 wrapped the patched game
// methods themselves: each one had to be rebuilt with every mod's patches, ~1400 of them, and that froze the game.)
// Hard limits: at most 15 s of patching (whatever is not wrapped by then is left out and the report says so),
// at most 10 ms of patching work per frame, Ctrl+Shift+P again stops a run at once.
public static class ModProfiler
{
    const string HarmonyId = "smorgasbord.perffixes.prof";
    const double BudgetMs = 10.0;          // patching / unpatching work per frame
    const float PatchLimitSeconds = 15f;   // stop wrapping more methods after this
    enum Phase { Idle, Patching, Measuring, Unpatching }

    class Target
    {
        public MethodBase M;
        public string Label, Mod;
        public int Rank;                   // 0 scripts and per-frame handlers, 1 patches on per-frame game methods, 2 the rest
        public long Self, Incl, Calls;
        public long MaxSelf;               // slowest single call (own time): window opening and other one-off lags
        public long MemSelf;               // 1.4.9: bytes allocated by its own code (see Alloc)
        public bool Patched;
        public int Frames;                 // frames it was measured for, when taken off early for being called too often
    }

    const int HotCallsPerFrame = 3000;     // wrappers on code called more often than this cost more than they tell

    static Phase phase = Phase.Idle;
    static Harmony harmony;
    static List<Target> targets = new List<Target>();
    static readonly Dictionary<MethodBase, Target> map = new Dictionary<MethodBase, Target>();
    static int cursor, patchedCount, failedCount;
    static readonly HashSet<MethodBase> measuredBefore = new HashSet<MethodBase>();
    static float measureSeconds = 30f, phaseStart, inWorld, patchSeconds;
    static double slowestPatchMs;
    static string slowestPatch = "";
    static int frames;
    static double frameMsSum;
    static bool censusDone;
    static int mainThread = -1;
    // census again when FPS falls well below this session's best minute (once per session)
    static float bestFps;
    static int lowMinutes;
    static bool dropCensusDone;

    // timing state, main thread only
    static bool active;
    static int depth;
    static readonly long[] child = new long[256];
    static readonly long[] childMem = new long[256];
    static long memMeasured;   // allocated inside all measured mod methods (outermost calls)

    public struct PState { public long T, M; }

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || GameManager.IsDedicatedServer || gm.World == null || gm.World.GetPrimaryPlayer() == null)
            {
                inWorld = 0f; censusDone = false; bestFps = 0f; lowMinutes = 0; dropCensusDone = false; censusStep = -1;
                if (phase == Phase.Measuring || phase == Phase.Patching) StartUnpatch("left the world");
                if (phase == Phase.Unpatching) StepUnpatch();
                return;
            }
            if (mainThread < 0) mainThread = Thread.CurrentThread.ManagedThreadId;
            inWorld += Time.unscaledDeltaTime;
            if (!censusDone && inWorld > 180f) { censusDone = true; if (Measure.CensusOn) BeginCensus("census: "); }
            StepCensus();
            // Ctrl+Shift+P starts a run, or stops one that is going. A console command typed on a client goes to the
            // host first and fails there unless the host has this version too, so the hotkey is the main way in.
            if (Measure.HotkeysOn && Input.GetKeyDown(KeyCode.P)
                && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                if (phase == Phase.Idle) { Log.Out(PerfFixesMod.Tag + "profiler started with Ctrl+Shift+P"); Start(30f); }
                else if (phase == Phase.Patching || phase == Phase.Measuring)
                {
                    StartUnpatch("stopped with Ctrl+Shift+P");
                    Tip(PerfFixesMod.Say("PerfFixes: measuring stopped.", "PerfFixes: замер остановлен."));
                }
            }
            switch (phase)
            {
                case Phase.Patching: StepPatch(); break;
                case Phase.Measuring:
                    frames++;
                    frameMsSum += Time.unscaledDeltaTime * 1000.0;
                    if (frames == 20) DropHot();
                    if (Time.realtimeSinceStartup - phaseStart >= measureSeconds) { active = false; WriteReport(); StartUnpatch(null); }
                    break;
                case Phase.Unpatching: StepUnpatch(); break;
            }
        }
        catch (Exception e)
        {
            Log.Warning(PerfFixesMod.Tag + "profiler: " + e.Message);
            active = false;
            if (phase == Phase.Patching || phase == Phase.Measuring) StartUnpatch("error");
        }
    }

    // Called by PerfMonitor once a minute with that minute's FPS: a census when FPS has dropped hard, to compare
    // with the one from the start of the session. Cheap (one short pause), unlike the profiler.
    public static void OnMinute(float fps, bool bloodMoon)
    {
        if (bloodMoon) { lowMinutes = 0; return; }
        if (fps > bestFps) bestFps = fps;
        if (inWorld < 300f) { lowMinutes = 0; return; }
        if (bestFps >= 30f && fps < bestFps * 0.6f) lowMinutes++; else lowMinutes = 0;
        if (lowMinutes >= 2 && !dropCensusDone && Measure.CensusOn)
        {
            dropCensusDone = true;
            BeginCensus("FPS fell from " + Mathf.RoundToInt(bestFps) + " to " + Mathf.RoundToInt(fps) + " and stayed there. census now: ");
        }
    }

    public static void Tip(string text)
    {
        try
        {
            EntityPlayerLocal p = GameManager.Instance != null && GameManager.Instance.World != null ? GameManager.Instance.World.GetPrimaryPlayer() : null;
            if (p != null) GameManager.ShowTooltip(p, text, false, false, 0f);
        }
        catch (Exception) { }
    }

    public static string Start(float seconds)
    {
        if (phase != Phase.Idle) return "profiler is busy (" + phase + ")";
        if (mainThread < 0) mainThread = Thread.CurrentThread.ManagedThreadId;
        measureSeconds = Mathf.Clamp(seconds, 5f, 120f);
        if (harmony == null) harmony = new Harmony(HarmonyId);
        targets = Collect();
        // 1.5.0: a run measures what fits in 15 s of wrapping (917 and 1230 of 2162 methods in the 1.4.9 runs). The next run
        // in the same game starts with the methods the runs before it did not reach; once all were measured, from the top again.
        int fresh = 0;
        if (measuredBefore.Count > 0)
        {
            var first = new List<Target>();
            var later = new List<Target>();
            foreach (Target t in targets) (measuredBefore.Contains(t.M) ? later : first).Add(t);
            if (first.Count == 0) measuredBefore.Clear();
            else { fresh = first.Count; first.AddRange(later); targets = first; }
        }
        map.Clear();
        foreach (Target t in targets) map[t.M] = t;
        cursor = patchedCount = failedCount = 0;
        slowestPatchMs = 0; slowestPatch = "";
        phase = Phase.Patching;
        phaseStart = Time.realtimeSinceStartup;
        string msg = "profiler: wrapping up to " + targets.Count + " methods of the mods and the game (at most " + Mathf.RoundToInt(PatchLimitSeconds)
            + " s, light stutter)" + (fresh > 0 ? ", first the " + fresh + " the last runs did not reach" : "")
            + ", then measuring " + Mathf.RoundToInt(measureSeconds) + " s. Ctrl+Shift+P again stops it.";
        Log.Out(PerfFixesMod.Tag + msg);
        int tipSeconds = Mathf.RoundToInt(measureSeconds + 2 * PatchLimitSeconds);
        Tip(PerfFixesMod.Say("PerfFixes: measuring FPS per mod, about " + tipSeconds + " s, may stutter a little. "
            + "To find window lag, open the backpack, a workbench and chests while it runs. Ctrl+Shift+P again stops it.",
            "PerfFixes: замер FPS по модам, около " + tipSeconds + " с, может подлагивать. "
            + "Чтобы найти лаг окон, во время замера открывайте рюкзак, верстак и сундуки. Ctrl+Shift+P ещё раз - остановить."));
        return msg;
    }

    static void StepPatch()
    {
        HarmonyMethod pre = new HarmonyMethod(AccessTools.Method(typeof(ModProfiler), "Prefix")) { priority = Priority.First };
        HarmonyMethod fin = new HarmonyMethod(AccessTools.Method(typeof(ModProfiler), "Finalizer")) { priority = Priority.Last };
        long start = Stopwatch.GetTimestamp();
        bool outOfTime = Time.realtimeSinceStartup - phaseStart >= PatchLimitSeconds;
        while (!outOfTime && cursor < targets.Count && (Stopwatch.GetTimestamp() - start) * Probes.TickMs < BudgetMs)
        {
            Target t = targets[cursor++];
            long t0 = Stopwatch.GetTimestamp();
            try { harmony.Patch(t.M, prefix: pre, finalizer: fin); t.Patched = true; patchedCount++; }
            catch (Exception) { failedCount++; }
            double ms = (Stopwatch.GetTimestamp() - t0) * Probes.TickMs;
            if (ms > slowestPatchMs) { slowestPatchMs = ms; slowestPatch = t.Label; }
        }
        if (!outOfTime && cursor < targets.Count) return;
        patchSeconds = Time.realtimeSinceStartup - phaseStart;
        foreach (Target t in targets) if (t.Patched) measuredBefore.Add(t.M);
        Log.Out(PerfFixesMod.Tag + "profiler: wrapped " + patchedCount + " of " + targets.Count + " methods (" + failedCount
            + " could not be) in " + patchSeconds.ToString("0.0") + " s, slowest " + Math.Round(slowestPatchMs) + " ms (" + slowestPatch + "), measuring now"
            + (cursor < targets.Count ? "; time limit hit, the rest is not measured (Ctrl+Shift+P again later measures them first)" : ""));
        Calibrate(pre, fin);
        foreach (Target t in targets) { t.Self = t.Incl = t.Calls = t.MaxSelf = t.MemSelf = 0; t.Frames = 0; }
        depth = 0; child[0] = 0; childMem[0] = 0; memMeasured = 0;
        frames = 0; frameMsSum = 0;
        phase = Phase.Measuring;
        phaseStart = Time.realtimeSinceStartup;
        memAtStart = Alloc.Now();
        active = true;
    }

    static long memAtStart;

    static double MemPerMin(Target t, int n)
    {
        double scale = t.Frames > 0 ? (double)n / t.Frames : 1.0;
        return t.MemSelf * scale * 60.0 / Math.Max(1.0, measureSeconds);
    }

    // 1.4.9: what the mods' own code allocated while measured, per mod and the heaviest methods
    static void WriteMemoryReport(int n)
    {
        double perMin = 60.0 / Math.Max(1.0, measureSeconds);
        var perMod = new Dictionary<string, double>();
        foreach (Target t in targets)
        {
            if (t.MemSelf <= 0) continue;
            double v;
            perMod.TryGetValue(t.Mod, out v);
            perMod[t.Mod] = v + MemPerMin(t, n);
        }
        var sb = new StringBuilder(PerfFixesMod.Tag);
        sb.Append("prof memory ").Append(Alloc.Kind).Append(" by mod code, MB/min: ").Append(Alloc.Mb(memMeasured * perMin)).Append(" in all");
        if (Alloc.Exact) sb.Append(" of ").Append(Alloc.Mb(Alloc.Since(memAtStart) * perMin)).Append(" on the main thread");
        else sb.Append(" (heap growth while a call ran: other threads count too, so a short call can show more than it makes;"
            + " compare runs before trusting one number)");
        var mods = new List<KeyValuePair<string, double>>(perMod);
        mods.Sort((a, b) => b.Value.CompareTo(a.Value));
        int shown = 0;
        foreach (var kv in mods)
        {
            if (kv.Value < 0.1 * 1024 * 1024 || shown >= 20) break;
            sb.Append(shown == 0 ? ": " : "; ").Append(kv.Key).Append(' ').Append(Alloc.Mb(kv.Value));
            shown++;
        }
        Log.Out(sb.ToString());
        var sorted = new List<Target>(targets);
        sorted.Sort((a, b) => MemPerMin(b, n).CompareTo(MemPerMin(a, n)));
        int lines = 0;
        foreach (Target t in sorted)
        {
            double mb = MemPerMin(t, n);
            if (lines >= 15 || mb < 0.2 * 1024 * 1024) break;
            lines++;
            double perCall = t.Calls > 0 ? t.MemSelf / (double)t.Calls : 0;
            Log.Out(PerfFixesMod.Tag + "prof memory " + Alloc.Mb(mb) + " MB/min (" + Math.Round(perCall / 1024.0, 1) + " KB a call, "
                + (t.Calls / (double)(t.Frames > 0 ? t.Frames : n)).ToString("0.#") + " calls/frame): " + t.Mod + ": " + t.Label);
        }
    }

    // The timing itself adds a little to every measured call (two timestamps, Harmony's finalizer frame). Nothing for a
    // method called once a frame, but 1.4.2 put CATUI's postfix on XUiController.Update (12 000 calls a frame, a type
    // check each) at 2.7 ms/frame, nearly all of it this overhead. An empty method is timed here the same way, and its
    // time per call is taken off every method's own time in the report.
    static double overheadTicks;
    static int calibrationSink;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static int CalibrationTarget(int x) { return x + 1; }

    static void Calibrate(HarmonyMethod pre, HarmonyMethod fin)
    {
        overheadTicks = 0;
        MethodInfo m = AccessTools.Method(typeof(ModProfiler), "CalibrationTarget");
        try
        {
            harmony.Patch(m, prefix: pre, finalizer: fin);
            var t = new Target { M = m, Label = "calibration", Mod = "", Patched = true };
            map[m] = t;
            // 8 batches of 500 calls; the fastest batch is the honest figure (the first one includes compiling the
            // wrapper, and any batch can catch a thread switch)
            int acc = 0;
            double best = double.MaxValue;
            for (int b = 0; b < 8; b++)
            {
                t.Self = t.Calls = 0;
                depth = 0; child[0] = 0;
                active = true;
                for (int i = 0; i < 500; i++) acc = CalibrationTarget(acc);
                active = false;
                if (t.Calls > 0) best = Math.Min(best, (double)t.Self / t.Calls);
            }
            calibrationSink = acc;
            overheadTicks = best < double.MaxValue ? best : 0;
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "profiler calibration failed: " + e.Message); }
        finally
        {
            active = false;
            depth = 0; child[0] = 0;
            map.Remove(m);
            try { harmony.Unpatch(m, HarmonyPatchType.All, HarmonyId); } catch (Exception) { }
        }
    }

    // own time with the timing overhead taken off
    static double OwnTicks(Target t) { return Math.Max(0.0, t.Self - t.Calls * overheadTicks); }

    // After 20 frames: unwrap methods called thousands of times per frame (the timing itself would slow the game);
    // what they cost in those 20 frames stays in the report.
    static void DropHot()
    {
        int dropped = 0;
        foreach (Target t in targets)
        {
            if (!t.Patched || t.Calls / 20 < HotCallsPerFrame) continue;
            t.Frames = 20;
            try { harmony.Unpatch(t.M, HarmonyPatchType.All, HarmonyId); } catch (Exception) { }
            t.Patched = false;
            t.Label += " [hot, measured 20 frames]";
            dropped++;
        }
        if (dropped > 0) Log.Out(PerfFixesMod.Tag + "profiler: " + dropped + " very frequently called methods measured for 20 frames only");
    }

    static void StartUnpatch(string why)
    {
        active = false;
        if (why != null) Log.Out(PerfFixesMod.Tag + "profiler stopped: " + why);
        cursor = 0;
        phase = Phase.Unpatching;
        phaseStart = Time.realtimeSinceStartup;
    }

    static void StepUnpatch()
    {
        long start = Stopwatch.GetTimestamp();
        while (cursor < targets.Count && (Stopwatch.GetTimestamp() - start) * Probes.TickMs < BudgetMs)
        {
            Target t = targets[cursor++];
            if (!t.Patched) continue;
            try { harmony.Unpatch(t.M, HarmonyPatchType.All, HarmonyId); } catch (Exception) { }
            t.Patched = false;
        }
        if (cursor < targets.Count) return;
        phase = Phase.Idle;
        Log.Out(PerfFixesMod.Tag + "profiler: done, wrappers removed in " + (Time.realtimeSinceStartup - phaseStart).ToString("0.0") + " s");
        Tip(PerfFixesMod.Say("PerfFixes: measuring done, the result is in the game log.", "PerfFixes: замер закончен, результат в логе игры."));
    }

    public static void Prefix(out PState __state)
    {
        if (!active || depth >= 254 || Thread.CurrentThread.ManagedThreadId != mainThread) { __state = default(PState); return; }
        depth++;
        child[depth] = 0;
        childMem[depth] = 0;
        __state.M = Alloc.Now();
        __state.T = Stopwatch.GetTimestamp();
    }

    public static void Finalizer(PState __state, MethodBase __originalMethod)
    {
        if (__state.T == 0) return;
        long d = Stopwatch.GetTimestamp() - __state.T;
        long dm = Alloc.Since(__state.M);
        long c = child[depth];
        long cm = childMem[depth];
        if (depth > 0) depth--;
        child[depth] += d;
        childMem[depth] += dm;
        if (depth == 0) memMeasured += dm;
        Target t;
        if (__originalMethod != null && map.TryGetValue(__originalMethod, out t))
        {
            long own = d - c;
            t.Incl += d;
            t.Self += own;
            if (own > t.MaxSelf) t.MaxSelf = own;
            if (dm > cm) t.MemSelf += dm - cm;
            t.Calls++;
        }
    }

    static readonly string[] Messages = { "Update", "LateUpdate", "FixedUpdate", "OnGUI", "OnPreCull", "OnPreRender",
        "OnPostRender", "OnRenderImage", "OnRenderObject", "OnWillRenderObject", "OnAnimatorIK", "OnAnimatorMove" };

    // Game methods that run every frame (or every physics tick) for the player or for every entity.
    static bool PerFrameName(string n)
    {
        return n == "Update" || n == "LateUpdate" || n == "FixedUpdate" || n.StartsWith("OnUpdate", StringComparison.Ordinal)
            || n.StartsWith("Tick", StringComparison.Ordinal) || n == "MoveByInput" || n == "FixedMove" || n == "gmUpdate"
            || n == "UpdateTasks" || n == "updateTasks" || n == "OnUpdateLive" || n == "OnEntityUpdate" || n.StartsWith("Update", StringComparison.Ordinal);
    }

    internal static string ModOf(MethodBase m, string fallback)
    {
        try
        {
            Mod mod = ModManager.GetModForAssembly(m.DeclaringType.Assembly);
            if (mod != null) return mod.Name;
        }
        catch (Exception) { }
        return fallback;
    }

    static List<Target> Collect()
    {
        var list = new List<Target>();
        var seen = new HashSet<MethodBase>();
        Assembly self = typeof(ModProfiler).Assembly;
        // 1. mods' own scripts: per-frame Unity messages
        List<Assembly> asms = null;
        try { asms = ModManager.GetLoadedAssemblies(); } catch (Exception) { }
        if (asms != null)
            foreach (Assembly a in asms)
            {
                if (a == null || a == self || a.IsDynamic) continue;
                string modName = a.GetName().Name;
                try { Mod mod = ModManager.GetModForAssembly(a); if (mod != null) modName = mod.Name; } catch (Exception) { }
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch (Exception) { continue; }
                foreach (Type t in types)
                {
                    try
                    {
                        if (t == null || t.ContainsGenericParameters || !typeof(MonoBehaviour).IsAssignableFrom(t)) continue;
                        foreach (MethodInfo mi in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            if (Array.IndexOf(Messages, mi.Name) < 0 || !seen.Add(mi) || !Patchable(mi, self)) continue;
                            list.Add(new Target { M = mi, Label = "script " + Name(mi), Mod = modName, Rank = 0 });
                        }
                    }
                    catch (Exception) { }
                }
            }
        // 1b. (1.5.6) the game's own scripts that are in the scene and on right now: their per-frame Unity messages, so a
        //     run in a town shows what the game's ~8 ms of scripts there are (only the mods' were timed before). Finding
        //     them stops the game once, for a few tenths of a second.
        try
        {
            var types = new HashSet<Type>();
            foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb != null && mb.isActiveAndEnabled) types.Add(mb.GetType());
            foreach (Type top in types)
                for (Type t = top; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                {
                    if (!IsGameAssembly(t.Assembly)) continue;
                    foreach (MethodInfo mi in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (Array.IndexOf(Messages, mi.Name) < 0 || !seen.Add(mi) || !Patchable(mi, self, true)) continue;
                        list.Add(new Target { M = mi, Label = "script " + Name(mi), Mod = "game", Rank = 0 });
                    }
                }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "profiler: game scripts not listed: " + e.Message); }
        // 1c. (1.5.6) the OnOpen of every kind of window part, the game's and the mods', so the slowest single calls say what
        //     makes opening the backpack, a workbench, the trader take 60-150 ms
        try
        {
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            XUi xui = ui == null ? null : ui.xui;
            if (xui != null && xui.WindowGroups != null)
            {
                var ctrlTypes = new HashSet<Type>();
                var stack = new Stack<XUiController>();
                foreach (XUiWindowGroup g in xui.WindowGroups) if (g != null && g.Controller != null) stack.Push(g.Controller);
                while (stack.Count > 0)
                {
                    XUiController c = stack.Pop();
                    ctrlTypes.Add(c.GetType());
                    List<XUiController> kids = c.Children;
                    if (kids != null) for (int i = 0; i < kids.Count; i++) if (kids[i] != null) stack.Push(kids[i]);
                }
                foreach (Type top in ctrlTypes)
                    for (Type t = top; t != null && t != typeof(object); t = t.BaseType)
                    {
                        MethodInfo mi = t.GetMethod("OnOpen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                        if (mi == null || !seen.Add(mi)) continue;
                        bool game = IsGameAssembly(t.Assembly);
                        if (!Patchable(mi, self, game)) continue;
                        list.Add(new Target { M = mi, Label = "window open " + Name(mi), Mod = game ? "game" : ModOf(mi, t.Assembly.GetName().Name), Rank = 1 });
                    }
            }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "profiler: window parts not listed: " + e.Message); }
        // 2. per-frame ModEvents handlers of other mods
        try
        {
            FieldInfo evField = typeof(ModEvents).GetField("GameUpdate", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            object ev = evField == null ? null : evField.GetValue(null);
            FieldInfo recField = ev == null ? null : AccessTools.Field(ev.GetType(), "receivers");
            IEnumerable receivers = recField == null ? null : recField.GetValue(ev) as IEnumerable;
            if (receivers != null)
                foreach (object r in receivers)
                {
                    if (r == null) continue;
                    foreach (FieldInfo f in r.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        Delegate d = f.GetValue(r) as Delegate;
                        if (d == null) continue;
                        foreach (Delegate one in d.GetInvocationList())
                        {
                            MethodInfo mi = one.Method;
                            if (mi == null || !seen.Add(mi) || !Patchable(mi, self)) continue;
                            list.Add(new Target { M = mi, Label = "GameUpdate " + Name(mi), Mod = ModOf(mi, mi.DeclaringType.Assembly.GetName().Name), Rank = 0 });
                        }
                    }
                }
        }
        catch (Exception) { }
        // 3. the prefix/postfix/finalizer methods mods added to game methods (transpilers can't be timed this way)
        foreach (MethodBase orig in Harmony.GetAllPatchedMethods())
        {
            try
            {
                if (orig == null) continue;
                Patches info = Harmony.GetPatchInfo(orig);
                if (info == null) continue;
                int rank = PerFrameName(orig.Name) ? 1 : 2;
                string on = Name(orig);
                AddPatches(list, seen, self, info.Prefixes, "prefix", on, rank);
                AddPatches(list, seen, self, info.Postfixes, "postfix", on, rank);
                AddPatches(list, seen, self, info.Finalizers, "finalizer", on, rank);
            }
            catch (Exception) { }
        }
        list.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        return list;
    }

    static void AddPatches(List<Target> list, HashSet<MethodBase> seen, Assembly self, IEnumerable<Patch> patches, string kind, string on, int rank)
    {
        if (patches == null) return;
        foreach (Patch p in patches)
        {
            if (p == null || p.owner == null || p.owner.StartsWith("smorgasbord.perffixes", StringComparison.Ordinal)) continue;
            MethodInfo pm = p.PatchMethod;
            if (pm == null || !seen.Add(pm) || !Patchable(pm, self)) continue;
            list.Add(new Target { M = pm, Label = kind + " on " + on + " (" + Name(pm) + ")", Mod = ModOf(pm, p.owner), Rank = rank });
        }
    }

    // the game's own code (not Unity's, not a mod's)
    static bool IsGameAssembly(Assembly a)
    {
        string n = a.GetName().Name;
        return n == "Assembly-CSharp" || n == "Assembly-CSharp-firstpass";
    }

    internal static bool Patchable(MethodBase m, Assembly self) { return Patchable(m, self, false); }

    // game: the game's own methods may be wrapped too (its live scripts and window parts, 1.5.6)
    internal static bool Patchable(MethodBase m, Assembly self, bool game)
    {
        if (m is ConstructorInfo || m.IsAbstract || m.ContainsGenericParameters) return false;
        Type dt = m.DeclaringType;
        if (dt == null || dt.ContainsGenericParameters || dt.Assembly == self) return false;
        if ((m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Native)) != 0) return false;
        if ((m.Attributes & MethodAttributes.PinvokeImpl) != 0) return false;
        string asm = dt.Assembly.GetName().Name;
        if (asm == "0Harmony" || asm == "mscorlib" || (!game && IsGameAssembly(dt.Assembly)) || asm.StartsWith("UnityEngine", StringComparison.Ordinal)
            || asm.StartsWith("System", StringComparison.Ordinal)) return false;
        // already patched by someone else: rebuilding it is what made 1.4.0 slow
        // (our own small patches, such as the Packwisely throttle, are fine: one prefix is quick to rebuild)
        try
        {
            Patches info = Harmony.GetPatchInfo(m);
            if (info != null)
                foreach (string o in info.Owners)
                    if (!PerfFixesMod.Ours(o)) return false;
        }
        catch (Exception) { }
        return true;
    }

    static string Name(MethodBase m)
    {
        Type t = m.DeclaringType;
        return (t == null ? "?" : t.Name) + "." + m.Name;
    }

    static double PerFrame(Target t, double ticks, int n) { return ticks * Probes.TickMs / (t.Frames > 0 ? t.Frames : n); }

    static void WriteReport()
    {
        int n = Math.Max(1, frames);
        double frameMs = frameMsSum / n;
        long totalCalls = 0;
        foreach (Target t in targets) totalCalls += t.Calls;
        double measured = Math.Max(0.0, child[0] - totalCalls * overheadTicks) * Probes.TickMs / n;
        // 1.5.6: the game's own live scripts and window parts are measured too; their own time is told apart
        double gameMs = 0;
        int gameCount = 0;
        foreach (Target t in targets)
        {
            if (t.Mod != "game") continue;
            gameCount++;
            if (t.Patched || t.Frames > 0) gameMs += PerFrame(t, OwnTicks(t), n);
        }
        Log.Out(PerfFixesMod.Tag + "prof: " + Mathf.RoundToInt(measureSeconds) + " s, " + frames + " frames, frame "
            + frameMs.ToString("0.0") + " ms (" + (frameMs > 0 ? Math.Round(1000.0 / frameMs) : 0) + " FPS), measured code on the main thread "
            + measured.ToString("0.0") + " ms/frame: mods " + Math.Max(0.0, measured - gameMs).ToString("0.0") + ", the game's own scripts "
            + gameMs.ToString("0.0") + " (" + patchedCount + " of " + targets.Count + " methods measured, " + gameCount
            + " of them the game's); the rest is the game's other code, rendering and waiting for the GPU. Timing overhead "
            + Math.Round(overheadTicks * Probes.TickMs * 1e6) + " ns per call, taken off all figures");
        // per mod
        var perMod = new Dictionary<string, double>();
        foreach (Target t in targets)
        {
            if (!t.Patched && t.Frames == 0) continue;
            double v;
            perMod.TryGetValue(t.Mod, out v);
            perMod[t.Mod] = v + PerFrame(t, OwnTicks(t), n);
        }
        var mods = new List<KeyValuePair<string, double>>(perMod);
        mods.Sort((a, b) => b.Value.CompareTo(a.Value));
        var sb = new StringBuilder();
        int shownMods = 0;
        foreach (var kv in mods)
        {
            if (kv.Value < 0.05 || shownMods >= 25) break;
            shownMods++;
            if (sb.Length > 0) sb.Append("; ");
            sb.Append(kv.Key).Append(' ').Append(kv.Value.ToString("0.00"));
        }
        Log.Out(PerfFixesMod.Tag + "prof per mod, ms/frame: " + (sb.Length > 0 ? sb.ToString() : "all under 0.05"));
        // top methods
        var sorted = new List<Target>(targets);
        sorted.Sort((a, b) => PerFrame(b, OwnTicks(b), n).CompareTo(PerFrame(a, OwnTicks(a), n)));
        int shown = 0;
        foreach (Target t in sorted)
        {
            if (shown >= 25) break;
            double selfMs = PerFrame(t, OwnTicks(t), n);
            if (selfMs < 0.05) break;
            shown++;
            Log.Out(PerfFixesMod.Tag + "prof " + selfMs.ToString("0.00") + " ms/frame, " + (t.Calls / (double)(t.Frames > 0 ? t.Frames : n)).ToString("0.#")
                + " calls/frame: " + t.Mod + ": " + t.Label);
        }
        // one-off lags (a window opening, a chest, a spawn): the slowest single calls, whatever their average
        var spikes = new List<Target>(targets);
        spikes.Sort((a, b) => b.MaxSelf.CompareTo(a.MaxSelf));
        int shownSpikes = 0;
        foreach (Target t in spikes)
        {
            double maxMs = t.MaxSelf * Probes.TickMs;
            if (shownSpikes >= 15 || maxMs < 3.0) break;
            shownSpikes++;
            Log.Out(PerfFixesMod.Tag + "prof slowest single call " + maxMs.ToString("0.0") + " ms: " + t.Mod + ": " + t.Label);
        }
        if (shownSpikes == 0) Log.Out(PerfFixesMod.Tag + "prof slowest single call: none over 3 ms");
        try { WriteMemoryReport(n); } catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "prof memory: " + e.Message); }
        BeginCensus("census: ");
    }

    // All at once, with the count of every game object (the console command "perffix census").
    public static string Census()
    {
        var sb = new StringBuilder();
        for (int part = 0; part < CensusParts; part++)
        {
            try { CensusPart(part, sb, true); }
            catch (Exception e) { sb.Append(" (census error: ").Append(e.Message).Append(')'); }
        }
        return sb.ToString();
    }

    // 1.5.0: the census done by itself (3 minutes into a world, after an FPS drop, after a profiler run) froze the game for
    // 125-136 ms each time, mostly to count the ~40 000 game objects. It now does one kind of object a frame, without that count,
    // and without sorting what it finds.
    const int CensusParts = 8;
    static int censusStep = -1;
    static StringBuilder censusSb;
    static string censusHead;

    static void BeginCensus(string head)
    {
        if (censusStep >= 0) return;
        censusHead = head;
        censusSb = new StringBuilder();
        censusStep = 0;
    }

    static void StepCensus()
    {
        if (censusStep < 0) return;
        try { CensusPart(censusStep, censusSb, false); }
        catch (Exception e) { censusSb.Append(" (census error: ").Append(e.Message).Append(')'); }
        if (++censusStep < CensusParts) return;
        censusStep = -1;
        Log.Out(PerfFixesMod.Tag + censusHead + censusSb.ToString());
        censusSb = null;
    }

    static void CensusPart(int part, StringBuilder sb, bool full)
    {
        switch (part)
        {
            case 0:
                Camera[] cams = Camera.allCameras;
                sb.Append("cameras on ").Append(cams.Length).Append(" (");
                for (int i = 0; i < cams.Length; i++)
                {
                    Camera c = cams[i];
                    if (i > 0) sb.Append(", ");
                    sb.Append(c.name);
                    if (c.transform.root != c.transform) sb.Append(" in ").Append(c.transform.root.name);
                    if (c.targetTexture != null) sb.Append(" to texture ").Append(c.targetTexture.width).Append('x').Append(c.targetTexture.height);
                }
                sb.Append(")");
                break;
            case 1:
                int an = 0, anOn = 0;
                foreach (Animator a in UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)) { an++; if (a.isActiveAndEnabled) anOn++; }
                sb.Append(" | animators ").Append(anOn).Append('/').Append(an);
                break;
            case 2:
                int sk = 0, skVis = 0;
                foreach (SkinnedMeshRenderer s in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) { sk++; if (s.isVisible) skVis++; }
                sb.Append(" | skinned meshes visible ").Append(skVis).Append('/').Append(sk);
                break;
            case 3:
                int ps = 0, psOn = 0;
                foreach (ParticleSystem p in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) { ps++; if (p.isPlaying) psOn++; }
                sb.Append(" | particles playing ").Append(psOn).Append('/').Append(ps);
                break;
            case 4:
                int li = 0, liOn = 0, liSh = 0;
                foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) { li++; if (l.isActiveAndEnabled) { liOn++; if (l.shadows != LightShadows.None) liSh++; } }
                sb.Append(" | lights on ").Append(liOn).Append('/').Append(li).Append(" with shadows ").Append(liSh);
                break;
            case 5:
                int au = 0, auOn = 0;
                foreach (AudioSource s in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) { au++; if (s.isPlaying) auOn++; }
                sb.Append(" | sounds playing ").Append(auOn).Append('/').Append(au);
                break;
            case 6:
                sb.Append(" | line renderers ").Append(UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Length);
                break;
            case 7:
                if (full) sb.Append(" | game objects ").Append(UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length);
                break;
        }
    }
}

public class ConsoleCmdPerfFixes : ConsoleCmdAbstract
{
    public override string[] getCommands() { return new string[] { "perffix", "pfx" }; }

    public override string getDescription() { return "PerfFixes: 'prof [seconds]' finds which mod code eats frame time (or Ctrl+Shift+P), 'census' counts cameras/animators/particles, 'deadrefs' finds what keeps removed zombies in memory, 'measure on|off' (or Ctrl+Shift+O)"; }

    public override string getHelp()
    {
        return "Usage (on a client this works only if the host has PerfFixes 1.4.1+ too; Ctrl+Shift+P always works):\n  perffix prof [seconds]  - time mod code on the main thread (default 30 s), result in the log\n  perffix census          - cameras, animators, skinned meshes, particles, lights, sounds right now\n  perffix deadrefs        - which static fields of the game and mods keep removed zombies in memory (result in the log)\n  perffix tdbg            - what the game's transform check (TransformDebug) costs, then take it out (stops the game a few seconds)\n  perffix waits           - which network packages wait for an entity that is still loading (also through mods' patches)\n  perffix measure on|off  - the mod's own measuring on or off until the game is closed (Ctrl+Shift+O; settings.ini sets it at start)";
    }

    public override bool IsExecuteOnClient { get { return true; } }

    public override int DefaultPermissionLevel { get { return 1000; } }

    public override bool AllowedInMainMenu { get { return false; } }

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        SdtdConsole con = SingletonMonoBehaviour<SdtdConsole>.Instance;
        string sub = _params.Count > 0 ? _params[0].ToLowerInvariant() : "";
        if (GameManager.IsDedicatedServer) { con.Output("PerfFixes: only in a game client"); return; }
        if (sub == "prof")
        {
            float sec = 30f;
            if (_params.Count > 1) float.TryParse(_params[1], out sec);
            con.Output("PerfFixes " + PerfFixesMod.Version + ": " + ModProfiler.Start(sec));
        }
        else if (sub == "census") con.Output("PerfFixes census: " + ModProfiler.Census());
        else if (sub == "deadrefs" && _params.Count > 1 && _params[1].ToLowerInvariant() == "native") con.Output("PerfFixes dead entities " + DeadEntityCensus.NativeStart());
        else if (sub == "deadrefs") { con.Output("PerfFixes dead entities: " + DeadEntityCensus.Status()); DeadEntityCensus.Force(); }
        else if (sub == "tdbg") con.Output("PerfFixes: " + TransformCheckOff.Test());
        else if (sub == "waits") con.Output("PerfFixes: " + EntityWait.ListAll());
        else if (sub == "measure")
        {
            string v = _params.Count > 1 ? _params[1].ToLowerInvariant() : "";
            if (v == "on" || v == "off") con.Output("PerfFixes: " + Measure.Set(v == "on", "the console"));
            else con.Output("PerfFixes: " + Measure.Describe() + ". 'perffix measure on|off', Ctrl+Shift+O, or settings.ini next to the DLL");
        }
        else con.Output(getHelp());
    }
}
