namespace RelicPoolReset.Core;

/// <summary>
/// Pure rule for "what order does an exhausted relic queue come back in".
/// <para>
/// Deliberately free of game types so the ordering rule can be unit tested without sts2.dll.
/// </para>
/// <para>
/// The order has to be identical on every peer and after a save/load, without touching the run's RNG streams
/// (advancing <c>Rng.UpFront</c> here would desync multiplayer checksums). So it is derived from nothing but the
/// run seed, the rarity name and the candidate pool itself - all of which every peer already agrees on.
/// </para>
/// </summary>
public static class RelicLoopOrder
{
    /// <summary>
    /// Build the order an exhausted queue is refilled in.
    /// </summary>
    /// <param name="poolIds">Every relic id of this rarity the player is allowed to see, in any order.</param>
    /// <param name="runSeed">Stable per-run seed, identical on every peer and after a reload.</param>
    /// <param name="rarityKey">Rarity name, so each rarity shuffles to its own order.</param>
    /// <param name="ownedIds">Relic ids the player already holds. Skipped.</param>
    /// <param name="reservedIds">
    /// Relic ids already handed out for the selection currently being built. Skipped, so one chest or reward
    /// cannot offer the same relic twice. Omitted ids keep the same relative order as a normal loop.
    /// </param>
    /// <returns>The refilled queue; empty when every candidate is owned or reserved.</returns>
    public static List<string> Build(
        IEnumerable<string> poolIds,
        ulong runSeed,
        string rarityKey,
        IReadOnlySet<string> ownedIds,
        IReadOnlySet<string>? reservedIds = null)
    {
        ArgumentNullException.ThrowIfNull(poolIds);
        ArgumentNullException.ThrowIfNull(rarityKey);
        ArgumentNullException.ThrowIfNull(ownedIds);

        // Sort before shuffling. The shuffle is order-dependent, so sorting first makes the result independent
        // of how the caller enumerated the pool (mod load order, ModelDb insertion order, ...).
        var pool = poolIds
            .Where(id => !string.IsNullOrEmpty(id))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        Shuffle(pool, SeedFor(runSeed, rarityKey));

        // Skipping owned and reserved ids *after* shuffling keeps the surviving relics in a stable relative
        // order, so the loop really does replay one fixed sequence minus what is already taken or on screen.
        var loop = new List<string>(pool.Count);
        foreach (var id in pool)
        {
            if (!ownedIds.Contains(id) && (reservedIds == null || !reservedIds.Contains(id)))
            {
                loop.Add(id);
            }
        }

        return loop;
    }

    /// <summary>
    /// Keep <paramref name="alreadyQueued"/> in place and append loop ids that are not already there and that
    /// <paramref name="mayOffer"/> accepts. Ids already sitting in the queue stay even when the predicate
    /// rejects them: a shop filter must not delete a relic that a later non-shop pull can still use.
    /// </summary>
    public static List<string> AppendFresh(
        IReadOnlyList<string> alreadyQueued,
        IReadOnlyList<string> loopOrder,
        Func<string, bool>? mayOffer)
    {
        ArgumentNullException.ThrowIfNull(alreadyQueued);
        ArgumentNullException.ThrowIfNull(loopOrder);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var merged = new List<string>(alreadyQueued.Count + loopOrder.Count);
        foreach (var id in alreadyQueued)
        {
            if (!string.IsNullOrEmpty(id) && seen.Add(id))
            {
                merged.Add(id);
            }
        }

        foreach (var id in loopOrder)
        {
            if (string.IsNullOrEmpty(id) || !seen.Add(id))
            {
                continue;
            }

            if (mayOffer != null && !mayOffer(id))
            {
                seen.Remove(id);
                continue;
            }

            merged.Add(id);
        }

        return merged;
    }

    /// <summary>
    /// True when <paramref name="ids"/> still contains something this pull may hand out.
    /// Reserved ids are already on the current choice screen. <paramref name="mayOffer"/> is the caller's own
    /// filter, such as a chest blacklist.
    /// </summary>
    public static bool AnyAcceptable(
        IEnumerable<string> ids,
        IReadOnlySet<string>? reserved,
        Func<string, bool>? mayOffer)
    {
        ArgumentNullException.ThrowIfNull(ids);

        foreach (var id in ids)
        {
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            if (reserved != null && reserved.Contains(id))
            {
                continue;
            }

            if (mayOffer != null && !mayOffer(id))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>Seed for one rarity's order. Independent of when the queue happens to run dry.</summary>
    internal static ulong SeedFor(ulong runSeed, string rarityKey)
    {
        // string.GetHashCode is randomised per process in .NET, so it must not be used here: two peers would
        // compute different orders. FNV-1a is stable forever.
        ulong hash = 14695981039346656037UL;
        foreach (var c in rarityKey)
        {
            hash ^= c;
            hash *= 1099511628211UL;
        }

        return runSeed ^ hash;
    }

    /// <summary>Deterministic Fisher-Yates over splitmix64. Same input and seed always give the same order.</summary>
    internal static void Shuffle<T>(List<T> list, ulong seed)
    {
        var state = seed;
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = (int)(NextSplitMix64(ref state) % (ulong)(i + 1));
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static ulong NextSplitMix64(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        var z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
