using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using Skua.Core.Interfaces;
using Skua.Core.Models.Quests;

namespace GrimCodex.Skua;

// Each runner hosts one script. Only mutations are serialized, never inventory or map reads.
public static class QuestFlow
{
    private static readonly object actions = new();
    private static int running;
    private static long nextDrop, nextQuest;
    private static int cursor;
    private static readonly ConcurrentDictionary<int, long> loaded = new();

    public static void Wake() => Volatile.Write(ref nextQuest, 0);

    public static void Load(IScriptInterface bot, int[] ids)
    {
        long now = Environment.TickCount64;
        foreach (var chunk in ids.Where(id => id > 0).Distinct()
            .Where(id => !loaded.TryGetValue(id, out var last) || now - last >= 1500).Chunk(30))
        {
            if (bot.ShouldExit) return;
            bot.Flash.Call("loadQuests", string.Join(",", chunk));
            if (bot.Quests is CodexSkuaRunner.Bridge.ScriptQuestImpl impl) impl.InvalidateTreeCache();
            foreach (int id in chunk) loaded[id] = now;
            if (chunk.Length == 30) bot.Sleep(Math.Clamp(bot.Options.ActionDelay, 100, 1000));
        }
    }

    public static Quest? EnsureLoad(IScriptInterface bot, int id)
    {
        if (id <= 0) return null;
        if (bot.Quests.TryGetQuest(id, out var found)) return found;
        var until = Environment.TickCount64 + 5000;
        while (!bot.ShouldExit && Environment.TickCount64 < until)
        {
            Load(bot, new[] { id });
            bot.Sleep(75);
            if (bot.Quests is CodexSkuaRunner.Bridge.ScriptQuestImpl impl) impl.InvalidateTreeCache();
            if (bot.Quests.TryGetQuest(id, out found)) return found;
        }
        if (!bot.ShouldExit) throw new InvalidOperationException($"Quest #{id} did not load.");
        return null;
    }

    private static int Number(IScriptInterface bot, string method, params object[] args)
    {
        string? raw = bot.Flash.CallGameFunction(method, args);
        if (int.TryParse(raw, out var value)) return value;
        throw new InvalidOperationException("Cannot read " + method);
    }

    public static bool HasBeenCompleted(IScriptInterface bot, int id) =>
        HasBeenCompleted(bot, EnsureLoad(bot, id));
    public static bool HasBeenCompleted(IScriptInterface bot, Quest? q) =>
        q != null && (q.Slot < 0 || Number(bot, "world.getQuestValue", q.Slot) >= q.Value);
    public static bool IsUnlocked(IScriptInterface bot, int id) => IsUnlocked(bot, EnsureLoad(bot, id));
    public static bool IsUnlocked(IScriptInterface bot, Quest? q) =>
        q != null && (q.Slot < 0 || Number(bot, "world.getQuestValue", q.Slot) >= q.Value - 1);
    public static bool IsDailyComplete(IScriptInterface bot, int id) => IsDailyComplete(bot, EnsureLoad(bot, id));
    public static bool IsDailyComplete(IScriptInterface bot, Quest? q) =>
        q != null && !string.IsNullOrWhiteSpace(q.Field) && Number(bot, "world.getAchievement", q.Field, q.Index) > 0;
    public static bool IsAvailable(IScriptInterface bot, int id)
    {
        var q = EnsureLoad(bot, id);
        if (q == null || IsDailyComplete(bot, q) || !IsUnlocked(bot, q) ||
            (q.Upgrade && !bot.Player.IsMember) || bot.Player.Level < q.Level) return false;
        if (q.RequiredClassID > 0 && Number(bot, "world.myAvatar.getCPByID", q.RequiredClassID) < q.RequiredClassPoints) return false;
        if (q.RequiredFactionId > 1 && Number(bot, "world.myAvatar.getRep", q.RequiredFactionId) < q.RequiredFactionRep) return false;
        return q.AcceptRequirements.All(x => x.ID > 0 ? bot.Inventory.Contains(x.ID, x.Quantity) : bot.Inventory.Contains(x.Name, x.Quantity));
    }

    public static bool IsInProgress(IScriptInterface bot, int id)
    {
        if (id <= 0) return false;
        string? raw = bot.Flash.Call("isQuestInProgress", id);
        if (bool.TryParse(raw, out var active)) return active;
        if (raw is "0" or "1") return raw == "1";
        throw new InvalidOperationException($"No quest state for #{id}.");
    }

    public static bool Accept(IScriptInterface bot, int id) => Change(bot, id, true, -1, false, 1);
    public static bool Complete(IScriptInterface bot, int id, int reward, bool special) => Change(bot, id, false, reward, special, 1);
    public static bool EnsureAccept(IScriptInterface bot, int id) => Change(bot, id, true, -1, false, bot.Options.QuestAcceptAndCompleteTries);
    public static bool EnsureComplete(IScriptInterface bot, int id, int reward, bool special) => Change(bot, id, false, reward, special, bot.Options.QuestAcceptAndCompleteTries);

    private static bool Change(IScriptInterface bot, int id, bool accept, int reward, bool special, int tries)
    {
        if (id <= 0 || bot.ShouldExit) return false;
        lock (actions)
        {
            if (EnsureLoad(bot, id) == null) return false;
            for (int i = 0; i < Math.Clamp(tries, 1, 3) && !bot.ShouldExit; i++)
            {
                if (IsInProgress(bot, id) == accept) return accept || i > 0;
                if (!accept && !bot.Quests.CanComplete(id)) return false;
                var limit = Environment.TickCount64 + 3000;
                while (!bot.ShouldExit && Environment.TickCount64 < limit &&
                    !bot.Flash.Call<bool>("questActionReady", accept)) bot.Sleep(60);
                if (bot.ShouldExit || Environment.TickCount64 >= limit) break;
                if (IsInProgress(bot, id) == accept) return accept || i > 0;
                bot.Flash.Call("questAction", id, accept, reward, special);
                limit = Environment.TickCount64 + 2200;
                while (!bot.ShouldExit && Environment.TickCount64 < limit)
                {
                    bot.Sleep(60);
                    if (IsInProgress(bot, id) == accept) return true;
                }
            }
            if (!bot.ShouldExit) bot.Flash.Call("questPending", id, accept);
            return false;
        }
    }

    // Called by the existing 250 ms handler timer. Never hold up its script handlers.
    public static void Tick(IScriptInterface bot)
    {
        if (bot.ShouldExit || Interlocked.Exchange(ref running, 1) != 0) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                if (bot.ShouldExit) return;
                long now = Environment.TickCount64;
                var drops = bot.Drops;
                if (drops.Enabled && now >= nextDrop)
                {
                    nextDrop = now + Math.Max(350, drops.Interval);
                    var names = drops.ToPickup.ToArray();
                    var ids = drops.ToPickupIDs.ToArray();
                    if (names.Length + ids.Length > 0)
                        bot.Flash.Call("pickupSelected", names, ids);
                }
                if (now < Volatile.Read(ref nextQuest) || bot.ShouldExit) return;
                var q = bot.Quests;
                Volatile.Write(ref nextQuest, now + Math.Max(400, q.RegisterCompleteInterval));
                int[] registered = q.Registered.ToArray();
                if (registered.Length == 0) return;
                int id = registered[(int)((uint)cursor++ % registered.Length)];
                if (!q.Registered.Contains(id) || !Monitor.TryEnter(actions)) return;
                try
                {
                    if (!q.IsInProgress(id))
                    {
                        q.Accept(id);
                        if (registered.Length > 1) Volatile.Write(ref nextQuest, now + 400);
                    }
                    else if (q.CanComplete(id))
                    {
                        q.Complete(id, q.RegisteredRewards.TryGetValue(id, out int reward) ? reward : -1);
                        Volatile.Write(ref nextQuest, now + 400);
                    }
                }
                finally { Monitor.Exit(actions); }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Console.WriteLine("[Quest worker] " + ex.Message); }
            finally { Volatile.Write(ref running, 0); }
        });
    }
}
