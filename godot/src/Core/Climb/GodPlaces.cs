using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Physics;

namespace Everest.Core.Climb;

/// <summary>The kinds of place the god mode goes to (#245), in the order its list shows them.</summary>
public enum GodPlaceKind { Camp, Part, Ladder, Face, Hazard, Training }

/// <summary>A place on the route the god mode goes to: <c>kind:name</c>, and where a climber stands
/// there, in metres along the ground. Its name is its id in the route's file: a camp's, a part's, a
/// ladder's, a hazard's stretch's; a step of ice's part; the ladder a training break is staged on.</summary>
public sealed record GodPlace(string Id, GodPlaceKind Kind, string Name, double Along);

/// <summary>
/// The places of the route the god mode goes to (#245), from its file and the training the climb's
/// seed staged on it (today's `GodPlaces`): each camp, in its middle; each part of the route, where
/// it begins; each ladder and each step of ice with no ladder, a step short of it, so the next step is
/// the player's; each hazard's stretch, where it begins; and the training events (#209), a step short
/// of where the collapse cracks or the ladder that breaks. A step of ice goes by the part it's in.
/// </summary>
public sealed class GodPlaces
{
    /// <summary>How far short of a ladder, a step of ice or a collapse's crack a place is, in metres.</summary>
    private const double Short = 1;

    public GodPlaces(Section route, IReadOnlyList<FaceEnds> faces, double seed)
    {
        var staged = route.Staged(seed);
        var breaking = route.Layout.Ladders.FirstOrDefault(ladder => ladder.Id == staged.Ladder?.Id);
        var all = new List<GodPlace>();
        all.AddRange(route.Camps.Select(camp => Place(GodPlaceKind.Camp, camp.Id, (camp.From + camp.To) / 2)));
        all.AddRange(route.Parts.Select(part => Place(GodPlaceKind.Part, part.Id, part.From)));
        all.AddRange(route.Layout.Ladders.Select(ladder => Place(GodPlaceKind.Ladder, ladder.Id, ladder.From - Short)));
        all.AddRange(FaceNames(route, faces).Select(face => Place(GodPlaceKind.Face, face.Name, face.Foot - Short)));
        all.AddRange(route.Hazards.Zones.Select(zone => Place(GodPlaceKind.Hazard, zone.Id, zone.From)));
        if (staged.Collapse is { } collapse)
        {
            all.Add(Place(GodPlaceKind.Training, collapse.Id, collapse.From - collapse.Lead - Short));
        }
        if (breaking is not null)
        {
            all.Add(Place(GodPlaceKind.Training, breaking.Id, breaking.From - Short));
        }
        All = all;
    }

    public IReadOnlyList<GodPlace> All { get; }

    /// <summary>Where a climber stands at the place <paramref name="id"/>, in metres along the ground.</summary>
    public double Along(string id) =>
        All.FirstOrDefault(place => place.Id == id)?.Along
        ?? throw new ArgumentOutOfRangeException(nameof(id), $"The god mode knows no place {id}");

    /// <summary>A kind's word in a place's id, as today's game writes it.</summary>
    public static string Word(GodPlaceKind kind) => kind switch
    {
        GodPlaceKind.Camp => "camp",
        GodPlaceKind.Part => "part",
        GodPlaceKind.Ladder => "ladder",
        GodPlaceKind.Face => "face",
        GodPlaceKind.Hazard => "hazard",
        _ => "training",
    };

    private static GodPlace Place(GodPlaceKind kind, string name, double along) =>
        new($"{Word(kind)}:{name}", kind, name, Math.Max(0, along));

    /// <summary>Each step of ice named after the part of the route its foot is in, a second in one
    /// part after it with <c>-2</c>.</summary>
    private static IEnumerable<(string Name, double Foot)> FaceNames(Section route, IReadOnlyList<FaceEnds> faces)
    {
        var counted = new Dictionary<string, int>();
        foreach (var face in faces)
        {
            var part = route.Parts.FirstOrDefault(part => face.Foot >= part.From && face.Foot < part.To)?.Id ?? route.Id;
            var count = counted.GetValueOrDefault(part) + 1;
            counted[part] = count;
            yield return (count == 1 ? part : $"{part}-{count}", face.Foot);
        }
    }
}
