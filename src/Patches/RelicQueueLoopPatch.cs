using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using RelicPoolReset.Core;

namespace RelicPoolReset.Patches;

/// <summary>
/// Refills a relic bag when a pull cannot be satisfied, instead of handing out a Circlet.
/// <para>
/// The patch is a postfix on the two filtered pull overloads. Personal bags and the shared chest bag both come
/// through here. Vanilla runs untouched and the mod acts on exactly one signal: the pull came back null.
/// </para>
/// <para>
/// Relic Reward Choice builds one chest or reward by pulling several relics before the player picks. Ids already
/// served in that burst are held aside. A front refill skips them, so the same relic cannot occupy two slots.
/// Shop refills do not consult the hold: the merchant blacklist keeps one shelf unique, and discarded unbought
/// relics must be allowed back on the next loop. A quiet gap, or the next chest opening, starts a new selection.
/// An Event or Ancient pull that cannot offer a new relic of that rarity steps down Rare, Uncommon, Common, then
/// Shop, instead of returning empty. An empty answer is what another mod turns into a copy of a relic already
/// on screen.
/// </para>
/// <para>
/// A null result is the only reliable test. Trying to classify *why* it was null before acting does not work:
/// a queue can be non-empty and still unofferable (vanilla never removes relics that only this pull's filter
/// rejects, such as <c>IsAllowedInShops == false</c>), so any "the queue still looks usable, leave it alone"
/// check misses real cases and hands out Circlets while relics are still available.
/// </para>
/// <para>
/// When the requested rarity has no new relic left, the pull is filled from another rarity that does.
/// Event and Ancient step down the ladder; personal rarities keep their canonical tail. The pull stays empty
/// only once every rarity that tail allows is exhausted.
/// </para>
/// </summary>
[HarmonyPatch(typeof(RelicGrabBag))]
internal static class RelicQueueLoopPatch
{
    private const string LogPrefix = "[RelicPoolReset]";

    /// <summary>
    /// Guards the retry, which calls the patched method again. Without it a queue that cannot satisfy the filter
    /// would refill and retry forever instead of falling through to vanilla.
    /// </summary>
    [ThreadStatic]
    private static bool _retrying;

    [HarmonyPostfix]
    [HarmonyPatch(nameof(RelicGrabBag.PullFromFront), [typeof(RelicRarity), typeof(Func<RelicModel, bool>), typeof(IRunState)])]
    private static void AfterPullFromFront(
        RelicGrabBag __instance,
        RelicRarity rarity,
        Func<RelicModel, bool> filter,
        IRunState runState,
        ref RelicModel? __result)
    {
        FinishPull(
            __instance,
            rarity,
            filter,
            runState,
            ref __result,
            RelicPullKind.Front,
            (bag, pulledRarity) => bag.PullFromFront(pulledRarity, filter, runState));
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(RelicGrabBag.PullFromBack), [typeof(RelicRarity), typeof(Func<RelicModel, bool>), typeof(IRunState)])]
    private static void AfterPullFromBack(
        RelicGrabBag __instance,
        RelicRarity rarity,
        Func<RelicModel, bool> filter,
        IRunState runState,
        ref RelicModel? __result)
    {
        FinishPull(
            __instance,
            rarity,
            filter,
            runState,
            ref __result,
            RelicPullKind.Back,
            (bag, pulledRarity) => bag.PullFromBack(pulledRarity, filter, runState));
    }

    /// <summary>
    /// Opening a chest starts a new multi-choice. Relics held from the previous room must be allowed back.
    /// </summary>
    [HarmonyPatch(typeof(TreasureRoomRelicSynchronizer), nameof(TreasureRoomRelicSynchronizer.BeginRelicPicking))]
    private static class ClearHoldWhenChestOpens
    {
        [HarmonyPrefix]
        private static void BeforeChestOpens() => SelectionHold.Clear();
    }

    private static void FinishPull(
        RelicGrabBag bag,
        RelicRarity rarity,
        Func<RelicModel, bool> filter,
        IRunState runState,
        ref RelicModel? result,
        RelicPullKind kind,
        Func<RelicGrabBag, RelicRarity, RelicModel?> pull)
    {
        var now = Environment.TickCount64;
        SelectionHold.BeginPull(now);

        try
        {
            if (result != null)
            {
                SelectionHold.Hold(result.Id.ToString());
            }

            if (_retrying || result != null)
            {
                return;
            }

            result = Loop(bag, rarity, filter, runState, kind, pull);
            if (result != null)
            {
                SelectionHold.Hold(result.Id.ToString());
            }
        }
        finally
        {
            SelectionHold.EndPull(Environment.TickCount64);
        }
    }

    private static RelicModel? Loop(
        RelicGrabBag bag,
        RelicRarity rarity,
        Func<RelicModel, bool>? filter,
        IRunState? runState,
        RelicPullKind kind,
        Func<RelicGrabBag, RelicRarity, RelicModel?> pull)
    {
        if (_retrying || bag == null || runState == null)
        {
            return null;
        }

        var rarities = RelicQueueRefill.RaritiesToTry(rarity);
        if (rarities.Count == 0 || !BagAccess.HasDequeState(bag))
        {
            return null;
        }

        var shared = RelicQueueRefill.IsSharedBag(runState, bag);
        var player = shared ? null : FindOwner(runState, bag);
        if (!shared && player == null)
        {
            return null;
        }

        var owned = shared ? RelicQueueRefill.OwnedByAnyone(runState) : RelicQueueRefill.OwnedIds(player!);
        var seed = RelicQueueRefill.SeedFor(runState);
        var who = shared ? "shared chest" : player!.NetId.ToString();

        // Exact prior state for every rarity this call touches, so a failed attempt is byte-for-byte undone.
        var backups = new List<(RelicRarity Rarity, bool HadDeque, List<RelicModel> Previous)>();

        foreach (var candidate in rarities)
        {
            if (candidate != rarity && QueueCanAlreadySatisfy(bag, candidate, filter, kind))
            {
                try
                {
                    var served = TryPull(bag, candidate, pull);
                    if (served != null)
                    {
                        LogServed(who, rarity, candidate, served);
                        return served;
                    }
                }
                catch (Exception ex)
                {
                    Log.Warn($"{LogPrefix} Pulling the {candidate} queue failed; falling back to vanilla: {ex}");
                    return null;
                }
            }

            var pool = shared
                ? RelicQueueRefill.SharedCandidatePool(runState, candidate)
                : RelicQueueRefill.CandidatePool(player!, candidate);
            var refilled = BuildOffer(bag, candidate, seed, pool, owned, SelectionHold.ReservedFor(kind), filter);
            if (refilled.Count == 0)
            {
                continue;
            }

            backups.Add(Backup(bag, candidate));
            try
            {
                BagAccess.SetDeque(bag, candidate, refilled);

                _retrying = true;
                RelicModel? pulled;
                try
                {
                    pulled = pull(bag, candidate);
                }
                finally
                {
                    _retrying = false;
                }

                if (pulled != null)
                {
                    LogServed(who, rarity, candidate, pulled);
                    return pulled;
                }
            }
            catch (Exception ex)
            {
                Rollback(bag, backups);
                Log.Warn($"{LogPrefix} Looping the {candidate} queue failed; falling back to vanilla: {ex}");
                return null;
            }

            // This rarity could not satisfy the pull either; undo it and try the next one.
            RollbackRarity(bag, backups[^1]);
            backups.RemoveAt(backups.Count - 1);
        }

        Rollback(bag, backups);
        Log.Info($"{LogPrefix} {who}: no rarity has a new relic for this choice; leaving the pull empty.");
        return null;
    }

    /// <summary>
    /// A lower rarity whose queue already contains something this pull may show. Pulling it avoids a refill, and
    /// avoids returning empty while that relic is sitting there. The requested rarity is excluded: this method
    /// only runs after that pull already came back empty.
    /// </summary>
    private static bool QueueCanAlreadySatisfy(
        RelicGrabBag bag,
        RelicRarity rarity,
        Func<RelicModel, bool>? filter,
        RelicPullKind kind)
    {
        var existing = BagAccess.GetDequeOrNull(bag, rarity);
        if (existing == null || existing.Count == 0)
        {
            return false;
        }

        var ids = new List<string>(existing.Count);
        foreach (var model in existing)
        {
            ids.Add(model.Id.ToString());
        }

        return RelicLoopOrder.AnyAcceptable(ids, SelectionHold.ReservedFor(kind), id => Passes(id, filter));
    }

    private static RelicModel? TryPull(
        RelicGrabBag bag,
        RelicRarity rarity,
        Func<RelicGrabBag, RelicRarity, RelicModel?> pull)
    {
        _retrying = true;
        try
        {
            return pull(bag, rarity);
        }
        finally
        {
            _retrying = false;
        }
    }

    private static void LogServed(string who, RelicRarity requested, RelicRarity servedFrom, RelicModel pulled)
    {
        if (servedFrom == requested)
        {
            Log.Info($"{LogPrefix} {who}: looped the {servedFrom} queue and served {pulled.Id}.");
            return;
        }

        Log.Info(
            $"{LogPrefix} {who}: {requested} had nothing new, served {pulled.Id} "
            + $"from the {servedFrom} queue instead.");
    }

    private static (RelicRarity Rarity, bool HadDeque, List<RelicModel> Previous) Backup(
        RelicGrabBag bag,
        RelicRarity rarity)
    {
        var deque = BagAccess.GetDequeOrNull(bag, rarity);
        return (rarity, deque != null, deque is null ? [] : new List<RelicModel>(deque));
    }

    private static void Rollback(
        RelicGrabBag bag,
        List<(RelicRarity Rarity, bool HadDeque, List<RelicModel> Previous)> backups)
    {
        for (var i = backups.Count - 1; i >= 0; i--)
        {
            RollbackRarity(bag, backups[i]);
        }

        backups.Clear();
    }

    private static void RollbackRarity(
        RelicGrabBag bag,
        (RelicRarity Rarity, bool HadDeque, List<RelicModel> Previous) backup)
    {
        try
        {
            if (backup.HadDeque)
            {
                BagAccess.SetDeque(bag, backup.Rarity, backup.Previous);
            }
            else
            {
                BagAccess.RemoveDeque(bag, backup.Rarity);
            }
        }
        catch
        {
            // Already logging the original failure; a second one here would only add noise.
        }
    }

    /// <summary>
    /// The queue to install for one rarity: whatever is already sitting there, plus loop relics that this pull
    /// can actually offer. Reward pulls also skip ids already on the current choice screen; shop pulls skip only
    /// what the filter (the merchant blacklist) rejects. Empty when nothing new can be added, so the caller
    /// leaves the bag alone and tries the next rarity.
    /// </summary>
    private static List<RelicModel> BuildOffer(
        RelicGrabBag bag,
        RelicRarity rarity,
        ulong seed,
        IEnumerable<string> pool,
        HashSet<string> owned,
        IReadOnlySet<string>? reserved,
        Func<RelicModel, bool>? filter)
    {
        var existing = BagAccess.GetDequeOrNull(bag, rarity);
        var existingIds = new List<string>();
        var byId = new Dictionary<string, RelicModel>(StringComparer.Ordinal);
        if (existing != null)
        {
            foreach (var model in existing)
            {
                var id = model.Id.ToString();
                if (string.IsNullOrEmpty(id) || !byId.TryAdd(id, model))
                {
                    continue;
                }

                existingIds.Add(id);
            }
        }

        var order = RelicLoopOrder.Build(pool, seed, rarity.ToString(), owned, reserved);
        var mergedIds = RelicLoopOrder.AppendFresh(existingIds, order, id => Passes(id, filter));
        var alreadyThere = new HashSet<string>(existingIds, StringComparer.Ordinal);
        if (!mergedIds.Exists(id => !alreadyThere.Contains(id)))
        {
            return [];
        }

        var models = new List<RelicModel>(mergedIds.Count);
        foreach (var id in mergedIds)
        {
            if (!byId.TryGetValue(id, out var model))
            {
                model = BagAccess.ResolveRelic(id);
            }

            if (model != null)
            {
                models.Add(model);
            }
        }

        return models;
    }

    private static bool Passes(string id, Func<RelicModel, bool>? filter)
    {
        var model = BagAccess.ResolveRelic(id);
        if (model == null)
        {
            return false;
        }

        return filter == null || filter(model);
    }

    /// <summary>
    /// The player whose personal bag this is. Reference equality is right because a player owns exactly one
    /// personal bag for the whole run, and it also rules out the run-wide shared chest bag.
    /// </summary>
    private static Player? FindOwner(IRunState runState, RelicGrabBag bag)
    {
        foreach (var player in runState.Players)
        {
            if (ReferenceEquals(player.RelicGrabBag, bag))
            {
                return player;
            }
        }

        return null;
    }
}
