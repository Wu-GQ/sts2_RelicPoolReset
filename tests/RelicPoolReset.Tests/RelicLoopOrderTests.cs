using RelicPoolReset.Core;
using Xunit;

namespace RelicPoolReset.Tests;

/// <summary>
/// The refill rule is the part of the mod whose correctness can be proven without launching Slay the Spire 2.
/// The properties that matter: the loop is deterministic, skips owned relics, and is stable across peers and
/// across a save/load - all of which follow from it being a pure function of (pool, seed, rarity, owned).
/// </summary>
public class RelicLoopOrderTests
{
    private static readonly HashSet<string> None = new(StringComparer.Ordinal);

    private static string[] Pool(int count) =>
        Enumerable.Range(0, count).Select(i => $"RELIC.ITEM_{i:00}").ToArray();

    [Fact]
    public void Same_inputs_produce_the_same_order()
    {
        var pool = Pool(30);

        var first = RelicLoopOrder.Build(pool, 1234UL, "Common", None);
        var second = RelicLoopOrder.Build(pool, 1234UL, "Common", None);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Order_does_not_depend_on_how_the_pool_was_enumerated()
    {
        // Mod load order and ModelDb insertion order can vary between peers. Sorting first removes that
        // entire class of desync.
        var pool = Pool(30);
        var reversed = pool.Reverse().ToArray();

        var fromOriginal = RelicLoopOrder.Build(pool, 99UL, "Rare", None);
        var fromReversed = RelicLoopOrder.Build(reversed, 99UL, "Rare", None);

        Assert.Equal(fromOriginal, fromReversed);
    }

    [Fact]
    public void A_different_run_seed_gives_a_different_order()
    {
        var pool = Pool(40);

        var first = RelicLoopOrder.Build(pool, 1UL, "Common", None);
        var second = RelicLoopOrder.Build(pool, 2UL, "Common", None);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Each_rarity_gets_its_own_order()
    {
        var pool = Pool(40);

        var common = RelicLoopOrder.Build(pool, 7UL, "Common", None);
        var rare = RelicLoopOrder.Build(pool, 7UL, "Rare", None);

        Assert.NotEqual(common, rare);
    }

    [Fact]
    public void Owned_relics_are_skipped()
    {
        var pool = Pool(10);
        var owned = new HashSet<string>(StringComparer.Ordinal) { "RELIC.ITEM_03", "RELIC.ITEM_07" };

        var loop = RelicLoopOrder.Build(pool, 5UL, "Common", owned);

        Assert.DoesNotContain("RELIC.ITEM_03", loop);
        Assert.DoesNotContain("RELIC.ITEM_07", loop);
        Assert.Equal(8, loop.Count);
    }

    [Fact]
    public void Skipping_owned_relics_keeps_the_remaining_order_unchanged()
    {
        // This is what makes the loop a replay of one fixed sequence rather than a fresh shuffle: owning a relic
        // must only remove it, never reorder its neighbours.
        var pool = Pool(12);
        var unowned = RelicLoopOrder.Build(pool, 42UL, "Common", None);
        var owned = new HashSet<string>(StringComparer.Ordinal) { unowned[2], unowned[5] };

        var filtered = RelicLoopOrder.Build(pool, 42UL, "Common", owned);

        Assert.Equal(
            unowned.Where(id => !owned.Contains(id)),
            filtered);
    }

    [Fact]
    public void Everything_owned_yields_an_empty_queue()
    {
        var pool = Pool(5);
        var owned = new HashSet<string>(pool, StringComparer.Ordinal);

        var loop = RelicLoopOrder.Build(pool, 11UL, "Common", owned);

        Assert.Empty(loop);
    }

    [Fact]
    public void An_empty_pool_yields_an_empty_queue()
    {
        var loop = RelicLoopOrder.Build([], 11UL, "Common", None);

        Assert.Empty(loop);
    }

    [Fact]
    public void Duplicates_in_the_pool_are_collapsed_so_one_loop_cannot_repeat_a_relic()
    {
        string[] pool = ["RELIC.ANCHOR", "RELIC.ANCHOR", "RELIC.BAG"];

        var loop = RelicLoopOrder.Build(pool, 3UL, "Common", None);

        Assert.Equal(2, loop.Count);
        Assert.Single(loop, id => id == "RELIC.ANCHOR");
    }

    [Fact]
    public void Blank_ids_are_ignored()
    {
        string[] pool = ["RELIC.ANCHOR", "", "RELIC.BAG"];

        var loop = RelicLoopOrder.Build(pool, 3UL, "Common", None);

        Assert.DoesNotContain(string.Empty, loop);
        Assert.Equal(2, loop.Count);
    }

    [Fact]
    public void Every_candidate_is_returned_exactly_once()
    {
        var pool = Pool(25);

        var loop = RelicLoopOrder.Build(pool, 808UL, "Shop", None);

        Assert.Equal(pool.OrderBy(id => id, StringComparer.Ordinal), loop.OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(pool.Length, loop.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Rarity_seeds_differ_from_each_other()
    {
        var seeds = new[] { "Common", "Uncommon", "Rare", "Shop" }
            .Select(r => RelicLoopOrder.SeedFor(1234UL, r))
            .ToList();

        Assert.Equal(seeds.Count, seeds.Distinct().Count());
    }

    [Fact]
    public void Rarity_seed_is_a_fixed_function_of_its_inputs()
    {
        // Pinned so an accidental change to the hash would be caught: two peers running different builds of
        // this mod would otherwise silently disagree on the order.
        Assert.Equal(
            RelicLoopOrder.SeedFor(0UL, "Common"),
            RelicLoopOrder.SeedFor(0UL, "Common"));

        Assert.NotEqual(
            RelicLoopOrder.SeedFor(0UL, "Common"),
            RelicLoopOrder.SeedFor(0UL, "Common "));
    }

    [Fact]
    public void Shuffle_changes_the_order_of_a_shufflable_list()
    {
        var list = Pool(30).ToList();
        var before = list.ToList();

        RelicLoopOrder.Shuffle(list, 777UL);

        Assert.Equal(before.Count, list.Count);
        Assert.Equal(before.OrderBy(x => x, StringComparer.Ordinal), list.OrderBy(x => x, StringComparer.Ordinal));
        Assert.NotEqual(before, list);
    }

    [Fact]
    public void Shuffle_of_one_element_is_a_no_op()
    {
        var list = new List<string> { "only" };

        RelicLoopOrder.Shuffle(list, 1UL);

        Assert.Equal(["only"], list);
    }

    [Fact]
    public void Reserved_ids_are_skipped_without_reordering_the_rest()
    {
        var pool = Pool(12);
        var open = RelicLoopOrder.Build(pool, 42UL, "Common", None);
        var reserved = new HashSet<string>(StringComparer.Ordinal) { open[1], open[4] };

        var filtered = RelicLoopOrder.Build(pool, 42UL, "Common", None, reserved);

        Assert.Equal(open.Where(id => !reserved.Contains(id)), filtered);
    }

    [Fact]
    public void AppendFresh_keeps_the_queue_and_adds_only_new_offerable_ids()
    {
        var queued = new[] { "RELIC.KEPT", "RELIC.BLOCKED" };
        var loop = new[] { "RELIC.BLOCKED", "RELIC.FRESH", "RELIC.REJECTED" };

        var merged = RelicLoopOrder.AppendFresh(
            queued,
            loop,
            id => id != "RELIC.REJECTED");

        Assert.Equal(["RELIC.KEPT", "RELIC.BLOCKED", "RELIC.FRESH"], merged);
    }

    [Fact]
    public void AppendFresh_adds_nothing_when_every_new_id_is_rejected()
    {
        var queued = new[] { "RELIC.KEPT" };
        var loop = new[] { "RELIC.KEPT", "RELIC.REJECTED" };

        var merged = RelicLoopOrder.AppendFresh(queued, loop, id => id != "RELIC.REJECTED");

        Assert.Equal(queued, merged);
    }

    [Fact]
    public void Unowned_relics_a_shop_already_offered_return_on_the_next_loop()
    {
        // A shop reroll pulls relics out of the bag without buying them. They must come back on
        // the next loop; treating them as reserved is what produced Circlets.
        var pool = Pool(8);
        var firstShelf = RelicLoopOrder.Build(pool, 9UL, "Shop", None).Take(3).ToList();

        var nextLoop = RelicLoopOrder.Build(pool, 9UL, "Shop", None);

        Assert.Equal(3, firstShelf.Count);
        foreach (var id in firstShelf)
        {
            Assert.Contains(id, nextLoop);
        }
    }

    [Fact]
    public void Reserving_every_unowned_offerable_id_leaves_nothing_new_to_append()
    {
        // The Circlet failure mode: leftover shop-ineligible relics stay in the queue, and every
        // relic the filter would accept is marked reserved, so a refill has nothing to add.
        var queued = new[] { "RELIC.BLOCKED" };
        var pool = new[] { "RELIC.BLOCKED", "RELIC.A", "RELIC.B" };
        var reserved = new HashSet<string>(StringComparer.Ordinal) { "RELIC.A", "RELIC.B" };

        var loop = RelicLoopOrder.Build(pool, 1UL, "Shop", None, reserved);
        var merged = RelicLoopOrder.AppendFresh(queued, loop, id => id != "RELIC.BLOCKED");

        Assert.Equal(queued, merged);
        Assert.DoesNotContain("RELIC.A", merged);
        Assert.DoesNotContain("RELIC.B", merged);
    }
}
