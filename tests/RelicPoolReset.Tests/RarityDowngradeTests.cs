using RelicPoolReset.Core;
using Xunit;

namespace RelicPoolReset.Tests;

/// <summary>
/// Event and Ancient pulls that cannot offer a new relic must step down the ladder. An empty result is what
/// lets another mod copy a relic that is already on screen. Personal requests keep the order they already had.
/// </summary>
public class RarityDowngradeTests
{
    private static readonly string[] Personal = ["Common", "Uncommon", "Rare", "Shop"];

    /// <summary>High to low. Shop is last: it is a separate pool, used only after the combat rarities are out.</summary>
    private static readonly string[] HighToLow = ["Ancient", "Event", "Rare", "Uncommon", "Common", "Shop"];

    [Fact]
    public void An_event_request_steps_down_instead_of_stopping()
    {
        Assert.Equal(
            ["Event", "Rare", "Uncommon", "Common", "Shop"],
            RarityFallbackOrder.ForPull("Event", Personal, HighToLow));
    }

    [Fact]
    public void An_ancient_request_steps_down_through_event_then_the_combat_rarities()
    {
        Assert.Equal(
            ["Ancient", "Event", "Rare", "Uncommon", "Common", "Shop"],
            RarityFallbackOrder.ForPull("Ancient", Personal, HighToLow));
    }

    [Fact]
    public void A_personal_request_keeps_the_existing_fallback_order()
    {
        Assert.Equal(
            RarityFallbackOrder.For("Rare", Personal),
            RarityFallbackOrder.ForPull("Rare", Personal, HighToLow));
    }

    [Fact]
    public void Starter_and_none_are_not_refilled()
    {
        Assert.Empty(RarityFallbackOrder.ForPull("None", Personal, HighToLow));
        Assert.Empty(RarityFallbackOrder.ForPull("Starter", Personal, HighToLow));
    }

    [Fact]
    public void A_queued_relic_already_on_screen_or_rejected_by_the_caller_is_not_usable()
    {
        var queued = new[] { "RELIC.FRESNEL_LENS", "RELIC.STONE_CALENDAR" };
        var onScreen = new HashSet<string>(StringComparer.Ordinal) { "RELIC.FRESNEL_LENS" };

        Assert.False(RelicLoopOrder.AnyAcceptable(queued, onScreen, id => id != "RELIC.STONE_CALENDAR"));
        Assert.True(RelicLoopOrder.AnyAcceptable(queued, onScreen, mayOffer: null));
    }
}
