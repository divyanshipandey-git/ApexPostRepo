using ApexPost.Branch.Models;

namespace ApexPost.Branch.Tests;

public class DispatchBagTests
{
    [Fact]
    public void A_new_bag_is_empty_and_not_full()
    {
        var bag = new DispatchBag(3);

        Assert.Equal(0, bag.Count);
        Assert.False(bag.IsFull);
        Assert.Null(bag.ClosedAtUtc);
    }

    [Fact]
    public void The_bag_is_full_when_the_limit_is_reached()
    {
        var bag = new DispatchBag(2);
        bag.Accept("APX-90000001");
        Assert.False(bag.IsFull);

        bag.Accept("APX-90000002");

        Assert.True(bag.IsFull);
        Assert.Equal(2, bag.Count);
    }

    [Fact]
    public void Contains_ignores_letter_case()
    {
        var bag = new DispatchBag(5);
        bag.Accept("APX-90000001");

        Assert.True(bag.Contains("apx-90000001"));
        Assert.False(bag.Contains("APX-90000002"));
    }

    [Fact]
    public void Rejected_scans_are_kept_apart_and_counted_by_reason()
    {
        var bag = new DispatchBag(5);
        bag.Accept("APX-90000001");
        bag.Reject("APX-90000001", BagEntryState.Duplicate, "Already in the bag");
        bag.Reject("APX-90000001", BagEntryState.Duplicate, "Already in the bag");
        bag.Reject("APX-99999999", BagEntryState.Unknown, "Not found");

        Assert.Equal(1, bag.Count);
        Assert.Equal(3, bag.Rejected.Count);
        Assert.Equal(2, bag.DuplicateCount);
        Assert.Equal(1, bag.UnknownCount);
    }

    [Fact]
    public void Closing_the_bag_stops_the_clock()
    {
        var bag = new DispatchBag(5);

        bag.Close();
        var first = bag.Duration;
        Thread.Sleep(30);

        Assert.NotNull(bag.ClosedAtUtc);
        Assert.Equal(first, bag.Duration);
    }
}
