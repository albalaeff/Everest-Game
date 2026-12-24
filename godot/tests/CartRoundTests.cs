using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class CartRoundTests
{
    private static List<CartStep> Stop(CartRound round, int side, int standing, bool empties)
    {
        var steps = new List<CartStep>();
        if (!round.Arrive(side, standing, empties)) return steps;
        for (steps.Add(round.Step); round.Step != CartStep.Pull && steps.Count < 200;) steps.Add(round.Next());
        return steps;
    }

    [Fact]
    public void AStopIsParkedUnloadedAndLeftInOrder()
    {
        var round = new CartRound();
        round.Begin(2);
        Assert.Equal(
        [
            CartStep.Park, CartStep.StepOut,
            CartStep.ToLoad, CartStep.Lift, CartStep.Carry, CartStep.SetDown,
            CartStep.ToLoad, CartStep.Lift, CartStep.Carry, CartStep.SetDown,
            CartStep.ToLoad, CartStep.Lift, CartStep.Carry, CartStep.SetDown,
            CartStep.Rest, CartStep.ToEmpties, CartStep.PickUp, CartStep.CarryBack, CartStep.Stow,
            CartStep.ToShafts, CartStep.BackIn, CartStep.TakeUp, CartStep.Pull
        ], Stop(round, 0, 0, true));
        Assert.Equal((5, 1), (round.Load.Count(Crate.Full), round.Load.Count(Crate.Empty)));
    }

    [Fact]
    public void AStallTakesOnlyWhatItHasRoomFor()
    {
        var round = new CartRound();
        round.Begin(2);
        Assert.Equal(2, Stop(round, 1, 1, false).Count(s => s == CartStep.SetDown));
        Assert.Empty(Stop(round, 1, CartRound.Stack, false));
        Assert.Equal(CartStep.Pull, round.Step);
    }

    [Fact]
    public void AStallThatWantsNothingStillGivesItsEmpties()
    {
        var round = new CartRound();
        round.Begin(5);
        // Every berth on both sides is taken but one: he goes round to it.
        Stop(round, 1, CartRound.Stack - 1, false);
        Assert.Equal(
        [
            CartStep.Park, CartStep.StepOut, CartStep.ToEmpties, CartStep.PickUp, CartStep.CarryBack, CartStep.Stow,
            CartStep.ToShafts, CartStep.BackIn, CartStep.TakeUp, CartStep.Pull
        ], Stop(round, 1, CartRound.Stack, true));
        Assert.Equal(1, round.Load.Count(Crate.Empty));
    }

    // Sold out, he goes from stall to stall for the empties until the deck is full of them, and no further.
    [Fact]
    public void SoldOutHeGathersEmptiesUntilTheDeckIsFull()
    {
        var round = new CartRound();
        round.Begin(0);
        while (round.Load.Count(Crate.Full) > 0) Assert.NotEmpty(Stop(round, 0, 0, false));
        Assert.Empty(Stop(round, 0, 0, false));
        for (int n = 1; n <= CartLoad.Berths; n++)
        {
            Assert.NotEmpty(Stop(round, n % 2, 0, true));
            Assert.Equal(n, round.Load.Count(Crate.Empty));
        }
        Assert.Empty(Stop(round, 0, 0, true));
    }

    [Fact]
    public void HeGoesRoundToTheFarSideWhenTheNearOneIsBare()
    {
        var round = new CartRound();
        round.Begin(0);
        Stop(round, 0, 0, false);
        Assert.Equal(0, round.Load.Ready(0));
        Assert.True(round.Arrive(0, 0, false));
        Assert.Equal(1, round.Side);
    }

    // Whatever stalls he meets, crates are neither made nor lost, and none hangs in the air.
    [Fact]
    public void EveryCrateIsAccountedFor()
    {
        var random = new Random(7);
        for (int run = 0; run < 400; run++)
        {
            var round = new CartRound();
            int top = random.Next(7), delivered = 0, collected = 0;
            round.Begin(top);
            for (int stop = 0; stop < 6; stop++)
            {
                bool empties = random.Next(2) == 0;
                int before = round.Load.Count(Crate.Empty);
                delivered += Stop(round, random.Next(2), random.Next(3), empties).Count(s => s == CartStep.SetDown);
                collected += round.Load.Count(Crate.Empty) - before;
                Assert.Equal(6 + top, delivered + round.Load.Count(Crate.Full));
                Assert.Equal(collected, round.Load.Count(Crate.Empty));
                Assert.Equal(Crate.None, round.Hands);
                for (int i = 0; i < CartLoad.Berths; i++)
                    if (CartLoad.At(i) is { Layer: 1 } b && round.Load[b] != Crate.None) Assert.NotEqual(Crate.None, round.Load[b with { Layer = 0 }]);
            }
        }
    }

    [Fact]
    public void NothingComesOutFromUnderACrate()
    {
        var load = new CartLoad();
        load.Fill(1);
        Assert.Throws<InvalidOperationException>(() => load.Take(new(0, 0, 0)));
        Assert.Equal(new Berth(0, 0, 1), load.Next(0));
        load.Take(new(0, 0, 1));
        load.Take(new(0, 0, 0));
        Assert.Throws<InvalidOperationException>(() => load.Put(new(0, 0, 1), Crate.Empty));
    }

    private static readonly Vector2 Low = new(-.5f, -.9f), High = new(.5f, 2);

    [Fact]
    public void NothingInTheWayIsWalkedStraight() => Assert.Empty(Rounding.Legs(new(1, -2), new(1, 3), Low, High, .45f, .2f));

    [Fact]
    public void FromTheShaftsToTheSideIsOneCorner()
    {
        var legs = Rounding.Legs(new(0, 2.5f), new(.8f, .3f), Low, High, .45f, .2f);
        Assert.InRange(Vector2.Distance(new(.95f, 2.45f), Assert.Single(legs)), 0, .001f);
    }

    [Fact]
    public void AcrossTheCartIsRoundItsNearerEnd()
    {
        var legs = Rounding.Legs(new(-1.2f, -.4f), new(1.2f, -.4f), Low, High, .45f, .2f);
        Assert.Equal([(-.95, -1.35), (.95, -1.35)], legs.Select(l => (Math.Round(l.X, 3), Math.Round(l.Y, 3))));
    }
}
