using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace RelicPoolReset.Core;

/// <summary>
/// The only code that touches <see cref="RelicGrabBag"/>'s private state.
/// <para>
/// Everything goes through Harmony's <see cref="Traverse"/>, and every failure degrades into "do nothing", which
/// means "behave like vanilla" rather than a crash. <c>scripts/tools/verify_relic_apis.ps1</c> exists to catch a
/// field rename before it reaches a player.
/// </para>
/// </summary>
internal static class BagAccess
{
    private const string DequesField = "_deques";

    private static Dictionary<RelicRarity, List<RelicModel>>? GetDequesOrNull(RelicGrabBag bag)
    {
        return Traverse.Create(bag).Field(DequesField).GetValue<Dictionary<RelicRarity, List<RelicModel>>>();
    }

    /// <summary>
    /// False when the private field could not be read at all, which means the game changed shape and the mod must
    /// stay out of the way entirely.
    /// </summary>
    public static bool HasDequeState(RelicGrabBag bag)
    {
        return GetDequesOrNull(bag) != null;
    }

    /// <summary>
    /// The live queue for one rarity, or null when the bag does not track that rarity.
    /// <para>
    /// Note that a non-empty queue does not mean "offerable": vanilla keeps relics the current filter rejects
    /// (a shop-ineligible relic, for example) sitting in the queue indefinitely. Callers must therefore test the
    /// contents against the filter rather than trusting the count.
    /// </para>
    /// </summary>
    public static List<RelicModel>? GetDequeOrNull(RelicGrabBag bag, RelicRarity rarity)
    {
        var deques = GetDequesOrNull(bag);
        return deques != null && deques.TryGetValue(rarity, out var list) ? list : null;
    }

    public static void SetDeque(RelicGrabBag bag, RelicRarity rarity, List<RelicModel> relics)
    {
        var deques = GetDequesOrNull(bag);
        if (deques == null)
        {
            return;
        }

        deques[rarity] = relics;
    }

    public static void RemoveDeque(RelicGrabBag bag, RelicRarity rarity)
    {
        var deques = GetDequesOrNull(bag);
        deques?.Remove(rarity);
    }

    /// <summary>
    /// Canonical relic for a model id string. Null when the id is unknown to this install, for example after a
    /// game update removed or renamed a relic; the caller then simply skips that entry.
    /// </summary>
    public static RelicModel? ResolveRelic(string idText)
    {
        if (string.IsNullOrWhiteSpace(idText))
        {
            return null;
        }

        try
        {
            return ModelDb.GetByIdOrNull<RelicModel>(ModelId.Deserialize(idText));
        }
        catch (Exception)
        {
            // A malformed or unknown id must not break the pull that is in flight.
            return null;
        }
    }
}
