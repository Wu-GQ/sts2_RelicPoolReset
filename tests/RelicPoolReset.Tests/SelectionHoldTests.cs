using RelicPoolReset.Core;
using Xunit;

namespace RelicPoolReset.Tests;

public class SelectionHoldTests
{
    public SelectionHoldTests() => SelectionHold.Clear();

    [Fact]
    public void Pulls_inside_one_selection_accumulate()
    {
        SelectionHold.BeginPull(10_000);
        SelectionHold.Hold("RELIC.ANCHOR");
        SelectionHold.EndPull(10_010);

        SelectionHold.BeginPull(10_020);
        SelectionHold.Hold("RELIC.BAG");
        SelectionHold.EndPull(10_030);

        Assert.Contains("RELIC.ANCHOR", SelectionHold.Held);
        Assert.Contains("RELIC.BAG", SelectionHold.Held);
    }

    [Fact]
    public void A_nested_retry_does_not_start_a_new_selection()
    {
        SelectionHold.BeginPull(5_000);
        SelectionHold.Hold("RELIC.ANCHOR");

        SelectionHold.BeginPull(5_010);
        SelectionHold.Hold("RELIC.BAG");
        SelectionHold.EndPull(5_020);

        Assert.Contains("RELIC.ANCHOR", SelectionHold.Held);
        Assert.Contains("RELIC.BAG", SelectionHold.Held);

        SelectionHold.EndPull(5_030);
        SelectionHold.BeginPull(5_030 + SelectionHold.GapMs);
        Assert.Contains("RELIC.ANCHOR", SelectionHold.Held);
        SelectionHold.EndPull(5_030 + SelectionHold.GapMs);
    }

    [Fact]
    public void A_quiet_gap_starts_a_new_selection()
    {
        SelectionHold.BeginPull(10_000);
        SelectionHold.Hold("RELIC.ANCHOR");
        SelectionHold.EndPull(10_000);

        SelectionHold.BeginPull(10_000 + SelectionHold.GapMs + 1);

        Assert.Empty(SelectionHold.Held);
        SelectionHold.EndPull(10_000 + SelectionHold.GapMs + 1);
    }

    [Fact]
    public void Clear_drops_relics_held_for_the_previous_chest()
    {
        SelectionHold.BeginPull(10_000);
        SelectionHold.Hold("RELIC.ANCHOR");
        SelectionHold.EndPull(10_000);

        SelectionHold.Clear();

        Assert.Empty(SelectionHold.Held);
    }

    [Fact]
    public void Reward_pulls_reserve_ids_shop_pulls_do_not()
    {
        Assert.True(SelectionHold.Tracks(RelicPullKind.Front));
        Assert.False(SelectionHold.Tracks(RelicPullKind.Back));
    }

    [Fact]
    public void A_shop_refill_does_not_skip_ids_held_from_a_previous_shop_offer()
    {
        SelectionHold.BeginPull(10_000);
        SelectionHold.Hold("RELIC.ANCHOR");
        SelectionHold.Hold("RELIC.BAG");
        SelectionHold.EndPull(10_010);

        Assert.Contains("RELIC.ANCHOR", SelectionHold.ReservedFor(RelicPullKind.Front)!);
        Assert.Null(SelectionHold.ReservedFor(RelicPullKind.Back));
    }
}
