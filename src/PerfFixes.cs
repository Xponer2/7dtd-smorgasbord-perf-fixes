// Smorgasbord Perf Fixes (client side, no XML, no network packages: safe to have on some PCs only).
//
// 1. SCore remote crafting ("craft from nearby containers") searches all containers around the player
//    again for every single item count: when the recipe list refreshes, when an item is picked up,
//    every frame while crafting. Here the container list is reused for 0.5 s; contents are still read live,
//    and containers that were removed in the meantime are skipped.
// 2. Every 20 minutes the game frees unused assets ("Unloading ... unused Assets"); with this many mods it
//    freezes the game for ~1-1.7 s and fires when a window opens (inventory, chest). Here it is held until
//    the ESC menu or the map is open (where the pause does not matter); 1.4.2: after a minute of waiting, a calm
//    moment will do too (standing still or in a window for 3 s, nothing hostile within 30 m, no blood moon, with a
//    tooltip first). Only after 30 more minutes without either does the game's own way (next window) take over.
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
    public const string Version = "1.4.9";
    public const string HarmonyId = "smorgasbord.perffixes";
    public static Harmony H;

    public void InitMod(Mod _modInstance)
    {
        Log.Out(Tag + "loaded, version " + Version);
        CraftCache.MainThreadId = Thread.CurrentThread.ManagedThreadId;
        Alloc.Init();
        var harmony = new Harmony(HarmonyId);
        H = harmony;
        try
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
        AllyLandClaims.Install(harmony);
        Probes.Install(harmony);
        FrameParts.Install(harmony);
        OtherMods.Install(harmony);
        InventoryFixes.Install(harmony);
        ModEvents.GameUpdate.RegisterHandler(UnloadScheduler.OnGameUpdate);
        ModEvents.GameUpdate.RegisterHandler(PerfMonitor.OnGameUpdate);
        ModEvents.GameUpdate.RegisterHandler(ModProfiler.OnGameUpdate);
        ModEvents.GameUpdate.RegisterHandler(PackwiselyThrottle.OnGameUpdate);
        ModEvents.GameUpdate.RegisterHandler(WeakTables.OnGameUpdate);
        ModEvents.GameUpdate.RegisterHandler(SlowScripts.OnGameUpdate);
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
        if (PerfFixesMod.H != null) PackwiselyPreview.Install(PerfFixesMod.H);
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
        if (all == 0) return "";
        string s = "Packwisely toolbelt preview hidden " + Math.Round(100.0 * Skipped / all) + "% of frames (its parts not updated then)";
        Skipped = Ran = 0;
        return s;
    }
}

// 7. (1.4.5) Where the frame goes, engine side. Unity runs a fixed list of steps every frame (time and input, physics,
//    the scripts' Update and LateUpdate, animation, rendering, waiting for the last frame to be shown...). Here a time
//    stamp goes in before each step (about 150 a frame, a few hundredths of a millisecond in all). Once a minute the log
//    gets the steps that took the most time per frame, the UI windows that took the most, the renderer's counters (draw
//    calls, triangles, shadow casters) and, where the driver reports it, the GPU's own time. For every frame over 50 ms
//    (a sharp FPS drop) the step that took most of it is counted, and a freeze line names it. Nothing in the game changes.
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
            for (int i = 0; i < counterNames.Length; i++)
                try { counters[i] = ProfilerRecorder.StartNew(ProfilerCategory.Render, counterNames[i]); } catch (Exception) { }
            try { waitGpu = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread"); } catch (Exception) { }
            try { waitMain = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Gfx.WaitForGfxCommandsFromMainThread"); } catch (Exception) { }
            Log.Out(PerfFixesMod.Tag + "engine timing on (" + names.Length + " steps per frame)");
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "engine timing not installed: " + e.Message); }
        try
        {
            ctrlUpdate = AccessTools.Method(typeof(XUiController), "Update", new Type[] { typeof(float) });
            MethodInfo m = AccessTools.Method(typeof(XUi), "OnUpdateDeltaTime");
            if (ctrlUpdate != null && m != null)
            {
                harmony.Patch(m, transpiler: new HarmonyMethod(AccessTools.Method(typeof(FrameParts), "UiTranspiler")));
                Log.Out(PerfFixesMod.Tag + "UI time per window on (" + uiReplaced + ")");
            }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "UI time per window not installed: " + e.Message); }
        try
        {
            // 1.4.6: inside a window group, the time of each window (the group controller's direct children)
            if (ctrlUpdate != null)
            {
                harmony.Patch(ctrlUpdate, transpiler: new HarmonyMethod(AccessTools.Method(typeof(FrameParts), "ChildTranspiler")));
                Log.Out(PerfFixesMod.Tag + "UI time per window inside groups on (" + childReplaced + ")");
            }
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "UI time inside groups not installed: " + e.Message); }
    }

    static PlayerLoopSystem Marker(int k)
    {
        return new PlayerLoopSystem { type = typeof(Stamp), updateDelegate = delegate { OnStamp(k); } };
    }

    static void OnStamp(int k)
    {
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
        if (k == 0) { EndFrame(now); SlowScripts.TakeFrame(); }
    }

    public static bool Installed { get { return installed; } }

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
        if (!installed || lastTop < 0) return "";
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
    static void WriteInside(List<KeyValuePair<string, long>> groups, double tick)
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

    public static void WriteMinute()
    {
        if (!installed) return;
        if (frames == 0) { Log.Out(PerfFixesMod.Tag + "engine: no frames timed (the player loop was replaced by something else)"); return; }
        double tick = Probes.TickMs;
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
        if (uiBy.Count > 0)
        {
            var ul = new List<KeyValuePair<string, long>>(uiBy);
            ul.Sort((a, b) => b.Value.CompareTo(a.Value));
            var ub = new StringBuilder();
            for (int j = 0; j < ul.Count && j < 10; j++)
            {
                double ms = ul[j].Value * tick / frames;
                if (ms < 0.05) break;
                if (ub.Length > 0) ub.Append("; ");
                ub.Append(ul[j].Key).Append(' ').Append(ms.ToString("0.00"));
            }
            if (ub.Length > 0) Log.Out(PerfFixesMod.Tag + "UI windows ms/frame: " + ub);
            try { WriteInside(ul, tick); } catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "UI inside groups: " + e.Message); }
        }
        Clear();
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
        InstallBestiary(harmony);
        InstallQuietCommands(harmony);
        InstallGuitar(harmony);
        MoveCompassCheck(harmony, false);
        ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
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
        if (bestiarySaves > 0)
        {
            if (sb.Length > 0) sb.Append("; ");
            sb.Append("Dismember bestiary saved ").Append(bestiarySaves).Append("x");
            if (bestiaryCopied > 0) sb.Append(" (").Append(bestiaryCopied).Append(" by copying)");
        }
        armErrors = armRebinds = baitScans = baitSkipped = 0;
        bestiarySaves = bestiaryCopied = 0;
        string weak = WeakTables.MinuteText();
        if (weak.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(weak); }
        string inv = InventoryFixes.MinuteText();
        if (inv.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(inv); }
        string pw = PackwiselyPreview.MinuteText();
        if (pw.Length > 0) { if (sb.Length > 0) sb.Append("; "); sb.Append(pw); }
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
        if (compassDone || compassTriedLate) return;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.World == null) return;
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
                for (int i = 0; i < list.Length; i++)
                {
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
                for (int i = 0; i < list.Length; i++)
                {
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
        backpackChanges = toolbeltChanges = leaksRemoved = holds = 0;
        changeTicks = currencyTicks = 0;
        return sb.ToString();
    }
}

// 10. (1.4.7) Leftovers of removed zombies kept alive by other mods. Several mods keep a little state per zombie (or per held
//     item, container, damage number) in a ConditionalWeakTable, which on .NET lets go of an entry once nothing else holds
//     its key. This game's Mono (Boehm GC) has no support for that: such a table holds its keys like a plain list, so every
//     zombie such a mod ever touched stays in memory, with everything it references, after it died and was removed. In a
//     4-hour game 606 entity objects were still in memory with ~14 in the world (host: 477 after 2 hours); the heap grew
//     3.3 -> 4.8 GB, and every GC pause and the asset cleanup (1.5 -> 2.2 s) grew with it. Singularity alone adds every zombie
//     that is hit or dies (on clients) and every zombie with AI (on the host). Every 30 s the entries whose key is gone from
//     the game (a destroyed object, an item whose holder was destroyed, a container no longer in the world) are removed.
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
        public PropertyInfo Keys;
        public MethodInfo Remove;
        public int FreedMinute, Held;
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
        Log.Out(Tag + "weak tables: " + tables.Count + " in mods hold their keys for good on this game's Mono; entries of removed objects are cleared every "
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
                    Type key = ft.GetGenericArguments()[0];
                    Kind kind;
                    if (typeof(UnityEngine.Object).IsAssignableFrom(key)) kind = Kind.UnityObject;
                    else if (typeof(ItemInventoryData).IsAssignableFrom(key)) kind = Kind.InvData;
                    else if (typeof(ItemActionData).IsAssignableFrom(key)) kind = Kind.ActionData;
                    else if (typeof(TileEntity).IsAssignableFrom(key)) kind = Kind.TileEntityKey;
                    else continue;
                    PropertyInfo keys = ft.GetProperty("Keys", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    MethodInfo remove = ft.GetMethod("Remove", new Type[] { key });
                    if (keys == null || remove == null) continue;
                    tables.Add(new Table { Field = f, Kind = kind, Name = mod + " " + t.Name + "." + f.Name, Keys = keys, Remove = remove });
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
            IEnumerable keys = t.Keys.GetValue(cwt, null) as IEnumerable;
            if (keys == null) continue;
            int held = 0;
            dead.Clear();
            foreach (object k in keys)
            {
                held++;
                if (IsGone(k, t.Kind, world)) dead.Add(k);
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
    const float CalmAfter = 60f;     // a minute of waiting for the menu/map, then a calm moment will do too
    const float CalmSeconds = 3f;    // standing still (or in a window) this long with nothing hostile near
    const float EnemyRange = 30f;
    const float MaxHold = 1800f;     // after 30 more minutes the game's own way again (next window that opens)
    static float heldSince = -1f, lastCheck, calmFor, fireAt = -1f;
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
            if (now - heldSince >= CalmAfter && calmFor >= CalmSeconds)
            {
                fireAt = now + 0.3f;
                ModProfiler.Tip("PerfFixes: очистка памяти, игра замрёт на 1-2 секунды.");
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
            harmony.Patch(open, new HarmonyMethod(AccessTools.Method(typeof(Probes), "OpenPrefix")),
                new HarmonyMethod(AccessTools.Method(typeof(Probes), "OpenPostfix")));
        }
        catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "window open probe: " + e.Message); }
        InstallGameSteps(harmony);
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
            harmony.Patch(m, pre, post);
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
public static class SlowScripts
{
    const double SlowMs = 20.0;
    const double ScanBudgetMs = 3.0, PatchBudgetMs = 4.0;
    const int CheckFrames = 600, MaxCallsPerFrame = 3000;
    static readonly long SlowTicks = (long)(Stopwatch.Frequency * SlowMs / 1000.0);
    static int mainThread = -1;
    static float inWorld;
    enum Stage { Waiting, Scanning, Wrapping, Checking, Done }
    static Stage stage = Stage.Waiting;
    static List<Assembly> asms;
    static int asmCursor, patchCursor, wrapped, failed, checkFrames;
    static long calls;
    static MethodInfo preM, finM;
    static readonly List<MethodInfo> todo = new List<MethodInfo>();
    static readonly List<MethodInfo> done = new List<MethodInfo>();
    static readonly Dictionary<MethodBase, string> label = new Dictionary<MethodBase, string>();
    static readonly Dictionary<MethodBase, long[]> minute = new Dictionary<MethodBase, long[]>();   // {calls, max ticks}
    const int Keep = 3;
    static readonly MethodBase[] curM = new MethodBase[Keep], lastM = new MethodBase[Keep];
    static readonly long[] curT = new long[Keep], lastT = new long[Keep];
    static int curN, lastN;

    public static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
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
                    long perFrame = calls / CheckFrames;
                    if (perFrame > MaxCallsPerFrame)
                    {
                        UnwrapAll();
                        Log.Out(PerfFixesMod.Tag + "slow script timing off again: " + perFrame + " calls a frame, the timing itself would cost frame time");
                    }
                    else Log.Out(PerfFixesMod.Tag + "slow script timing: " + perFrame + " timed calls a frame");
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
                    if (o != PerfFixesMod.HarmonyId) return false;
        }
        catch (Exception) { return false; }
        return true;
    }

    static void Wrap()
    {
        Harmony h = PerfFixesMod.H;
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
        stage = Stage.Checking;
        Log.Out(PerfFixesMod.Tag + "slow script timing on: " + wrapped + " per-frame script methods (mods' Update/LateUpdate/FixedUpdate, the game's LateUpdate/FixedUpdate)"
            + (failed > 0 ? ", " + failed + " could not be wrapped" : "") + "; calls of " + SlowMs + " ms or more are named in freeze lines");
    }

    static void UnwrapAll()
    {
        Harmony h = PerfFixesMod.H;
        foreach (MethodInfo m in done)
        {
            try { h.Unpatch(m, preM); } catch (Exception) { }
            try { h.Unpatch(m, finM); } catch (Exception) { }
        }
        done.Clear();
        minute.Clear();
        curN = lastN = 0;
    }

    public static void Prefix(out long __state) { calls++; __state = Stopwatch.GetTimestamp(); }

    public static void Finalizer(long __state, MethodBase __originalMethod)
    {
        long d = Stopwatch.GetTimestamp() - __state;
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
            if (!FrameParts.Installed) SlowScripts.TakeFrame();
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
                    + "; cpu: " + Probes.FrameText();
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
        sb.Append("min: FPS ").Append(Mathf.RoundToInt(fps)).Append(" (1% low ").Append(Mathf.RoundToInt(low1)).Append(")");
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
        try { FrameParts.WriteMinute(); } catch (Exception e) { Log.Warning(PerfFixesMod.Tag + "engine: " + e.Message); }
        try
        {
            string opens = Probes.SlowOpensText();
            if (opens.Length > 0) Log.Out(PerfFixesMod.Tag + "windows slow to open (over 50 ms): " + opens);
            string other = OtherMods.MinuteText();
            if (other.Length > 0) Log.Out(PerfFixesMod.Tag + "other mods: " + other);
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
                inWorld = 0f; censusDone = false; bestFps = 0f; lowMinutes = 0; dropCensusDone = false;
                if (phase == Phase.Measuring || phase == Phase.Patching) StartUnpatch("left the world");
                if (phase == Phase.Unpatching) StepUnpatch();
                return;
            }
            if (mainThread < 0) mainThread = Thread.CurrentThread.ManagedThreadId;
            inWorld += Time.unscaledDeltaTime;
            if (!censusDone && inWorld > 180f) { censusDone = true; Log.Out(PerfFixesMod.Tag + "census: " + Census()); }
            // Ctrl+Shift+P starts a run, or stops one that is going. A console command typed on a client goes to the
            // host first and fails there unless the host has this version too, so the hotkey is the main way in.
            if (Input.GetKeyDown(KeyCode.P)
                && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                if (phase == Phase.Idle) { Log.Out(PerfFixesMod.Tag + "profiler started with Ctrl+Shift+P"); Start(30f); }
                else if (phase == Phase.Patching || phase == Phase.Measuring)
                {
                    StartUnpatch("stopped with Ctrl+Shift+P");
                    Tip("PerfFixes: замер остановлен.");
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
        if (lowMinutes >= 2 && !dropCensusDone)
        {
            dropCensusDone = true;
            Log.Out(PerfFixesMod.Tag + "FPS fell from " + Mathf.RoundToInt(bestFps) + " to " + Mathf.RoundToInt(fps)
                + " and stayed there. census now: " + Census());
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
        map.Clear();
        foreach (Target t in targets) map[t.M] = t;
        cursor = patchedCount = failedCount = 0;
        slowestPatchMs = 0; slowestPatch = "";
        phase = Phase.Patching;
        phaseStart = Time.realtimeSinceStartup;
        string msg = "profiler: wrapping up to " + targets.Count + " mod methods (at most " + Mathf.RoundToInt(PatchLimitSeconds)
            + " s, light stutter), then measuring " + Mathf.RoundToInt(measureSeconds) + " s. Ctrl+Shift+P again stops it.";
        Log.Out(PerfFixesMod.Tag + msg);
        Tip("PerfFixes: замер FPS по модам, около " + Mathf.RoundToInt(measureSeconds + 2 * PatchLimitSeconds) + " с, может подлагивать. "
            + "Чтобы найти лаг окон, во время замера открывайте рюкзак, верстак и сундуки. Ctrl+Shift+P ещё раз - остановить.");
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
        Log.Out(PerfFixesMod.Tag + "profiler: wrapped " + patchedCount + " of " + targets.Count + " mod methods (" + failedCount
            + " could not be) in " + patchSeconds.ToString("0.0") + " s, slowest " + Math.Round(slowestPatchMs) + " ms (" + slowestPatch + "), measuring now"
            + (cursor < targets.Count ? "; time limit hit, the rest is not measured" : ""));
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
        Tip("PerfFixes: замер закончен, результат в логе игры.");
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

    internal static bool Patchable(MethodBase m, Assembly self)
    {
        if (m is ConstructorInfo || m.IsAbstract || m.ContainsGenericParameters) return false;
        Type dt = m.DeclaringType;
        if (dt == null || dt.ContainsGenericParameters || dt.Assembly == self) return false;
        if ((m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Native)) != 0) return false;
        if ((m.Attributes & MethodAttributes.PinvokeImpl) != 0) return false;
        string asm = dt.Assembly.GetName().Name;
        if (asm == "0Harmony" || asm == "mscorlib" || asm == "Assembly-CSharp" || asm.StartsWith("UnityEngine", StringComparison.Ordinal)
            || asm.StartsWith("System", StringComparison.Ordinal)) return false;
        // already patched by someone else: rebuilding it is what made 1.4.0 slow
        // (our own small patches, such as the Packwisely throttle, are fine: one prefix is quick to rebuild)
        try
        {
            Patches info = Harmony.GetPatchInfo(m);
            if (info != null)
                foreach (string o in info.Owners)
                    if (o != PerfFixesMod.HarmonyId) return false;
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
        Log.Out(PerfFixesMod.Tag + "prof: " + Mathf.RoundToInt(measureSeconds) + " s, " + frames + " frames, frame "
            + frameMs.ToString("0.0") + " ms (" + (frameMs > 0 ? Math.Round(1000.0 / frameMs) : 0) + " FPS), mod code on the main thread "
            + measured.ToString("0.0") + " ms/frame (" + patchedCount + " of " + targets.Count
            + " mod methods measured); the rest is the game itself, rendering and waiting for the GPU. Timing overhead "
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
        Log.Out(PerfFixesMod.Tag + "census: " + Census());
    }

    public static string Census()
    {
        var sb = new StringBuilder();
        try
        {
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
            int an = 0, anOn = 0;
            foreach (Animator a in UnityEngine.Object.FindObjectsOfType<Animator>()) { an++; if (a.isActiveAndEnabled) anOn++; }
            sb.Append(" | animators ").Append(anOn).Append('/').Append(an);
            int sk = 0, skVis = 0;
            foreach (SkinnedMeshRenderer s in UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>()) { sk++; if (s.isVisible) skVis++; }
            sb.Append(" | skinned meshes visible ").Append(skVis).Append('/').Append(sk);
            int ps = 0, psOn = 0;
            foreach (ParticleSystem p in UnityEngine.Object.FindObjectsOfType<ParticleSystem>()) { ps++; if (p.isPlaying) psOn++; }
            sb.Append(" | particles playing ").Append(psOn).Append('/').Append(ps);
            int li = 0, liOn = 0, liSh = 0;
            foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>()) { li++; if (l.isActiveAndEnabled) { liOn++; if (l.shadows != LightShadows.None) liSh++; } }
            sb.Append(" | lights on ").Append(liOn).Append('/').Append(li).Append(" with shadows ").Append(liSh);
            int au = 0, auOn = 0;
            foreach (AudioSource s in UnityEngine.Object.FindObjectsOfType<AudioSource>()) { au++; if (s.isPlaying) auOn++; }
            sb.Append(" | sounds playing ").Append(auOn).Append('/').Append(au);
            sb.Append(" | line renderers ").Append(UnityEngine.Object.FindObjectsOfType<LineRenderer>().Length);
            sb.Append(" | game objects ").Append(UnityEngine.Object.FindObjectsOfType<Transform>().Length);
        }
        catch (Exception e) { sb.Append(" (census error: ").Append(e.Message).Append(')'); }
        return sb.ToString();
    }
}

public class ConsoleCmdPerfFixes : ConsoleCmdAbstract
{
    public override string[] getCommands() { return new string[] { "perffix", "pfx" }; }

    public override string getDescription() { return "PerfFixes: 'prof [seconds]' finds which mod code eats frame time (or Ctrl+Shift+P), 'census' counts cameras/animators/particles"; }

    public override string getHelp()
    {
        return "Usage (on a client this works only if the host has PerfFixes 1.4.1+ too; Ctrl+Shift+P always works):\n  perffix prof [seconds]  - time mod code on the main thread (default 30 s), result in the log\n  perffix census          - cameras, animators, skinned meshes, particles, lights, sounds right now";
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
        else con.Output(getHelp());
    }
}
