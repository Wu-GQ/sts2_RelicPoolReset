using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;

namespace RelicPoolReset.Core;

/// <summary>
/// Rebuilds a personal relic queue once it runs dry.
/// <para>
/// The candidate pool is recomputed from the same expression vanilla uses in <c>RelicGrabBag.Populate</c>, rather
/// than stored in a snapshot. Everything it reads - the player's character, unlock state and the model database -
/// is part of the run save and identical on every peer, so the rebuild is correct after a reload and cannot
/// desync multiplayer. That is what makes the sidecar file and the network sync unnecessary.
/// </para>
/// </summary>
internal static class RelicQueueRefill
{
    /// <summary>Rarities that live in a personal bag. Mirrors <c>RelicGrabBag._rarities</c>.</summary>
    private static readonly RelicRarity[] PersonalRarities =
    [
        RelicRarity.Common,
        RelicRarity.Uncommon,
        RelicRarity.Rare,
        RelicRarity.Shop,
    ];

    /// <summary>
    /// High to low for a pull that asked above the personal set. Shop is last: it is a separate pool, used only
    /// after Rare, Uncommon and Common have nothing new left.
    /// </summary>
    private static readonly RelicRarity[] DowngradeHighToLow =
    [
        RelicRarity.Ancient,
        RelicRarity.Event,
        RelicRarity.Rare,
        RelicRarity.Uncommon,
        RelicRarity.Common,
        RelicRarity.Shop,
    ];

    /// <summary>
    /// The pool vanilla would put in this player's bag for one rarity, minus anything already owned.
    /// Mirrors the three lines at the top of <c>RelicGrabBag.Populate(Player, Rng)</c>.
    /// </summary>
    internal static List<string> CandidatePool(Player player, RelicRarity rarity)
    {
        var relics = ModelDb.RelicPool<SharedRelicPool>()
            .GetUnlockedRelics(player.UnlockState)
            .ToList();
        relics.AddRange(player.Character.RelicPool.GetUnlockedRelics(player.UnlockState));

        var owned = OwnedIds(player);
        var ids = new List<string>(relics.Count);
        foreach (var relic in relics)
        {
            if (relic.Rarity != rarity)
            {
                continue;
            }

            var id = relic.Id.ToString();
            if (!string.IsNullOrEmpty(id) && !owned.Contains(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    /// <summary>
    /// The pool vanilla puts in the shared chest bag for one rarity, minus anything any player already owns.
    /// Mirrors <c>RunManager</c> populating <c>SharedRelicGrabBag</c> from <c>SharedRelicPool</c> only.
    /// </summary>
    internal static List<string> SharedCandidatePool(IRunState runState, RelicRarity rarity)
    {
        var owned = OwnedByAnyone(runState);
        var ids = new List<string>();
        foreach (var relic in ModelDb.RelicPool<SharedRelicPool>().GetUnlockedRelics(runState.UnlockState))
        {
            if (relic.Rarity != rarity)
            {
                continue;
            }

            var id = relic.Id.ToString();
            if (!string.IsNullOrEmpty(id) && !owned.Contains(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    /// <summary>Ids of the relics in the player's relic bar. A shop relic that was not bought is not owned.</summary>
    internal static HashSet<string> OwnedIds(Player player)
    {
        var owned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var relic in player.Relics)
        {
            var id = relic.Id.ToString();
            if (!string.IsNullOrEmpty(id))
            {
                owned.Add(id);
            }
        }

        return owned;
    }

    /// <summary>Union of every player's relic bar. The shared chest has no single owner.</summary>
    internal static HashSet<string> OwnedByAnyone(IRunState runState)
    {
        var owned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var player in runState.Players)
        {
            owned.UnionWith(OwnedIds(player));
        }

        return owned;
    }

    /// <summary>
    /// True for the run-wide shared chest bag.
    /// <para>
    /// No player owns it, which is the reliable test. Singleplayer builds it with <c>refreshAllowed: false</c>
    /// (only multiplayer sets the flag), so a null pull there really does mean the chest queue is exhausted.
    /// </para>
    /// </summary>
    internal static bool IsSharedBag(IRunState? runState, RelicGrabBag bag)
    {
        return runState != null && ReferenceEquals(runState.SharedRelicGrabBag, bag);
    }

    /// <summary>Seed for one run's loop order. <c>StringSeed</c> survives save/load and matches on every peer.</summary>
    internal static ulong SeedFor(IRunState? runState)
    {
        var seed = runState?.Rng?.StringSeed;
        if (string.IsNullOrEmpty(seed))
        {
            return 0UL;
        }

        // StringSeed is the seed the player typed, and the game itself hashes it this way, so the derived order
        // is a pure function of the same string on every peer.
        return StringHelper.GetDeterministicHashCode(seed);
    }

    internal static bool IsPersonalRarity(RelicRarity rarity) => Array.IndexOf(PersonalRarities, rarity) >= 0;

    internal static IReadOnlyList<RelicRarity> PersonalRarityList => PersonalRarities;

    /// <summary>
    /// Rarities to try for a pull of <paramref name="requested"/>, in a fixed order.
    /// A personal rarity stays on the canonical tail. Event and Ancient try themselves first, then step down
    /// Rare, Uncommon, Common, and Shop, so an empty answer cannot be turned into a copy of a relic already
    /// on screen. Starter and None are not refilled.
    /// </summary>
    internal static IReadOnlyList<RelicRarity> RaritiesToTry(RelicRarity requested)
    {
        return RarityFallbackOrder.ForPull(requested, PersonalRarities, DowngradeHighToLow);
    }
}
