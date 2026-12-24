using System;
using System.Linq;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>How much road a driver claims by size alone: everyone gives way to what is bigger.</summary>
internal enum Rank { Bicycle, Bike, Car, Van, Heavy }

/// <summary>A kind of vehicle as the traffic needs to know it: the size of its model with the mirrors, where its
/// axles stand, and how briskly it moves. Metres and seconds.</summary>
/// <param name="Nose">From the front axle to the front bumper.</param>
/// <param name="Pace">The share of a street's usual speed it is driven at.</param>
/// <param name="Pull">How hard it accelerates, m/s².</param>
/// <param name="Share">How many of every thousand vehicles are of this kind.</param>
internal sealed record Machine(string Name, Rank Rank, float Length, float Width, float Wheelbase, float Nose, float Pace, float Pull, int Share)
{
    internal float Half => Width / 2;
    internal float Tail => Length - Wheelbase - Nose;
    /// <summary>The tightest curve its front axle can follow, at the lock its wheels are drawn with.</summary>
    internal float Radius => Wheelbase * 1.9f;
    internal bool Bike => Rank <= Rank.Bike && Width < 1;
    /// <summary>Carries the public, and stops at the kerb for them.</summary>
    internal bool Service => Name is "Bus" or "Local" or "Tempo";
    /// <summary>Room for it in the city's lanes, where nothing wider than a rickshaw goes.</summary>
    internal bool Slight => Rank <= Rank.Bike;
    /// <summary>The narrowest street it is taken down.</summary>
    internal float Needs => Rank == Rank.Heavy ? 9.5f : Rank == Rank.Van ? 7.5f : 0;

    /// <summary>Two in three have two wheels, then private cars, taxis, microbuses and tempos, buses, lorries.</summary>
    internal static readonly Machine[] All =
    [
        new("Moto", Rank.Bike, 1.983f, .74f, 1.352f, .276f, 1.12f, 2.5f, 340),
        new("Scooter", Rank.Bike, 1.839f, .72f, 1.254f, .247f, 1.02f, 2.1f, 245),
        new("Bicycle", Rank.Bicycle, 1.785f, .66f, 1.074f, .346f, .46f, .7f, 40),
        new("Rickshaw", Rank.Bicycle, 2.777f, 1.59f, 1.712f, .364f, .32f, .5f, 14),
        new("Kite", Rank.Car, 3.402f, 1.83f, 2.36f, .609f, 1, 1.8f, 62),
        new("Crest", Rank.Car, 4.299f, 2.18f, 2.61f, .857f, 1.03f, 1.9f, 42),
        new("Ridge", Rank.Car, 4.566f, 2.23f, 2.68f, .844f, 1.04f, 1.9f, 38),
        new("Volt", Rank.Car, 4.45f, 2.26f, 2.72f, .856f, 1.05f, 2.2f, 26),
        new("Rank", Rank.Car, 3.268f, 1.76f, 2.175f, .565f, 1.02f, 1.7f, 84),
        new("Local", Rank.Van, 4.704f, 2.09f, 2.57f, 1.049f, .95f, 1.4f, 44),
        new("Tempo", Rank.Van, 3.492f, 1.63f, 2.16f, .432f, .68f, .9f, 18),
        new("Bus", Rank.Heavy, 8.913f, 2.86f, 4.54f, 1.944f, .82f, .95f, 26),
        new("Freight", Rank.Heavy, 7.178f, 2.81f, 4.24f, 1.081f, .74f, .85f, 21)
    ];

    internal static Machine Of(string name) => All.First(m => m.Name == name);
}
