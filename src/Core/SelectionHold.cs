namespace RelicPoolReset.Core;

/// <summary>
/// Relic ids already removed from a grab bag for the selection that is still being built.
/// <para>
/// Relic Reward Choice pulls several relics from the front before the player picks one. A refill that runs
/// in the middle of that burst must not put those ids back, or the next slot draws a relic that is already
/// on screen. Pulls that follow each other immediately share one hold set. A quiet gap starts a new selection.
/// </para>
/// <para>
/// Shop pulls from the back are not part of this. Same-shelf uniqueness is the merchant's own blacklist
/// filter. Holding shop draws would keep discarded, unbought relics out of the next loop, which is how a
/// shop reroll produced Circlets while the player still owned almost nothing.
/// </para>
/// </summary>
internal static class SelectionHold
{
    /// <summary>
    /// Gap after which the next pull belongs to a new reward or chest. Wide enough that a slow multi-pull
    /// (filters, logging) stays one selection, and narrow enough that walking to the next room starts fresh.
    /// </summary>
    internal const long GapMs = 2000;

    private static readonly HashSet<string> Empty = new(StringComparer.Ordinal);

    [ThreadStatic]
    private static int _depth;

    [ThreadStatic]
    private static long _idleAt;

    [ThreadStatic]
    private static HashSet<string>? _held;

    internal static IReadOnlySet<string> Held => _held ?? Empty;

    /// <summary>
    /// True only for reward and chest pulls. Shop pulls rely on the caller's filter for uniqueness.
    /// </summary>
    internal static bool Tracks(RelicPullKind kind) => kind == RelicPullKind.Front;

    /// <summary>
    /// Ids a refill of this kind must not put back. Null means "do not skip any extra ids", so a shop
    /// loop can replay relics that were offered, not bought, and then discarded by a reroll.
    /// </summary>
    internal static IReadOnlySet<string>? ReservedFor(RelicPullKind kind) => Tracks(kind) ? Held : null;

    internal static void BeginPull(long nowMs)
    {
        if (_depth == 0 && nowMs - _idleAt > GapMs)
        {
            _held?.Clear();
        }

        _depth++;
    }

    internal static void EndPull(long nowMs)
    {
        if (_depth > 0)
        {
            _depth--;
        }

        if (_depth == 0)
        {
            _idleAt = nowMs;
        }
    }

    internal static void Hold(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return;
        }

        _held ??= new HashSet<string>(StringComparer.Ordinal);
        _held.Add(id);
    }

    internal static void Clear()
    {
        _held?.Clear();
        _depth = 0;
        _idleAt = 0;
    }
}
