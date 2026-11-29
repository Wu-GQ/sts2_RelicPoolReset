namespace RelicPoolReset.Core;

/// <summary>
/// Relic ids already removed from a grab bag for the selection that is still being built.
/// <para>
/// Relic Reward Choice pulls several relics before the player picks one. A refill that runs in the middle of
/// that burst must not put those ids back, or the next slot draws a relic that is already on screen.
/// Pulls that follow each other immediately share one hold set. A quiet gap starts a new selection.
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
