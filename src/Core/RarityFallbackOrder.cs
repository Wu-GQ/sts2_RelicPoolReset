namespace RelicPoolReset.Core;

/// <summary>
/// Pure rule for which rarities a failed pull may be filled from, in which order.
/// <para>
/// Free of game types so the order can be unit tested. It has to be a stable order rather than "whatever is
/// available": the choice decides which relic a slot shows, so an unstable order would let two peers - or the same
/// player after a reload - disagree about what a shop slot contains.
/// </para>
/// </summary>
public static class RarityFallbackOrder
{
    /// <summary>
    /// The requested rarity first, then the remaining rarities in their canonical relative order.
    /// </summary>
    /// <param name="requested">The rarity vanilla asked for. Kept first so a normal refill never changes it.</param>
    /// <param name="personalRarities">Every rarity that can live in a personal bag, in canonical order.</param>
    /// <remarks>
    /// The result is a function of the requested rarity alone, and the survivors keep the canonical relative
    /// order. That is what makes the choice reproducible: for one request, every peer and every reload produces
    /// the same sequence.
    /// </remarks>
    public static IReadOnlyList<T> For<T>(T requested, IReadOnlyList<T> personalRarities)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(personalRarities);

        var order = new List<T>(personalRarities.Count + 1) { requested };
        foreach (var rarity in personalRarities)
        {
            if (!EqualityComparer<T>.Default.Equals(rarity, requested))
            {
                order.Add(rarity);
            }
        }

        return order;
    }

    /// <summary>
    /// Rarities a pull may actually be filled from.
    /// <para>
    /// A personal rarity keeps <see cref="For"/>: requested first, then the canonical tail. Event and Ancient are
    /// not in that set; leaving them unanswered is what lets another mod copy a relic already on screen, so they
    /// step down <paramref name="downgradeHighToLow"/> after the request itself. Anything else (starter, none)
    /// is left to vanilla.
    /// </para>
    /// </summary>
    public static IReadOnlyList<T> ForPull<T>(
        T requested,
        IReadOnlyList<T> personalRarities,
        IReadOnlyList<T> downgradeHighToLow)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(personalRarities);
        ArgumentNullException.ThrowIfNull(downgradeHighToLow);

        if (personalRarities.Contains(requested))
        {
            return For(requested, personalRarities);
        }

        var index = -1;
        for (var i = 0; i < downgradeHighToLow.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(downgradeHighToLow[i], requested))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return Array.Empty<T>();
        }

        var below = new List<T>(downgradeHighToLow.Count - index - 1);
        for (var i = index + 1; i < downgradeHighToLow.Count; i++)
        {
            below.Add(downgradeHighToLow[i]);
        }

        return For(requested, below);
    }
}
