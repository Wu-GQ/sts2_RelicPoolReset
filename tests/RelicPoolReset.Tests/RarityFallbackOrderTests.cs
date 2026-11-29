using RelicPoolReset.Core;
using Xunit;

namespace RelicPoolReset.Tests;

/// <summary>
/// Covers the fallback order used when a slot's own rarity is fully owned: the requested rarity must stay first
/// (so ordinary play is unchanged), the tail must be stable, and every personal rarity must appear exactly once.
/// </summary>
public class RarityFallbackOrderTests
{
    private static readonly string[] Rarities = ["Common", "Uncommon", "Rare", "Shop"];

    [Fact]
    public void The_requested_rarity_comes_first()
    {
        foreach (var requested in Rarities)
        {
            Assert.Equal(requested, RarityFallbackOrder.For(requested, Rarities)[0]);
        }
    }

    [Fact]
    public void Every_rarity_appears_exactly_once()
    {
        var order = RarityFallbackOrder.For("Rare", Rarities);

        Assert.Equal(Rarities.Length, order.Count);
        Assert.Equal(
            Rarities.OrderBy(r => r, StringComparer.Ordinal),
            order.OrderBy(r => r, StringComparer.Ordinal));
    }

    [Fact]
    public void The_tail_keeps_the_canonical_relative_order()
    {
        // For one request the sequence must be reproducible on every peer and after a reload. Removing the
        // requested rarity from a canonical list must not reorder the survivors.
        foreach (var requested in Rarities)
        {
            var expected = Rarities.Where(r => r != requested);

            Assert.Equal(expected, RarityFallbackOrder.For(requested, Rarities).Skip(1));
        }
    }

    [Fact]
    public void The_order_is_the_same_every_time()
    {
        Assert.Equal(
            RarityFallbackOrder.For("Uncommon", Rarities),
            RarityFallbackOrder.For("Uncommon", Rarities));
    }

    [Fact]
    public void A_rarity_outside_the_personal_set_is_still_tried_first_but_not_duplicated()
    {
        // Vanilla can ask for a rarity that never enters a personal bag (Ancient, Event). It must not be added a
        // second time from the tail.
        var order = RarityFallbackOrder.For("Ancient", Rarities);

        Assert.Equal("Ancient", order[0]);
        Assert.Equal(Rarities.Length + 1, order.Count);
        Assert.Single(order, r => r == "Ancient");
    }

    [Fact]
    public void An_empty_personal_set_yields_just_the_requested_rarity()
    {
        var order = RarityFallbackOrder.For("Rare", Array.Empty<string>());

        Assert.Equal(["Rare"], order);
    }
}
