using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Everest.Core.Swayambhu.Monkeys;

namespace Everest.Core.Swayambhu;

/// <summary>Something worth a photograph, and how to come by it.</summary>
public sealed record Subject(string Id, string Name, string Hint);

/// <summary>What the camera sees: from where, which way, and how wide.</summary>
public readonly record struct Lens(Vector3 Eye, Vector3 Look, Vector3 Up, float Tall, float Aspect)
{
    /// <summary>Tall is the tangent of half the angle of view, up and down. The place comes out in -1..1 across the picture.</summary>
    public bool Frame(Vector3 p, out Vector2 at, out float far)
    {
        var d = p - Eye;
        far = Vector3.Dot(d, Look);
        at = default;
        if (far < .1f) return false;
        var right = Vector3.Normalize(Vector3.Cross(Look, Up));
        at = new(Vector3.Dot(d, right) / (far * Tall * Aspect), Vector3.Dot(d, Vector3.Cross(right, Look)) / (far * Tall));
        return MathF.Abs(at.X) < 1 && MathF.Abs(at.Y) < 1;
    }
}

/// <summary>The visitor's notebook: the best picture of each subject, and what was done on the hill.</summary>
public sealed class Album
{
    public static readonly IReadOnlyList<Subject> Subjects =
    [
        new("mother", "A mother and her baby", "Babies hang under the belly, and ride on the back when they are bigger."),
        new("groom", "One grooming another", "They comb each other's fur when all is calm. Sit down and wait."),
        new("play", "Young ones wrestling", "The small ones play in the cool of the morning and before dusk."),
        new("slide", "Down the handrail", "The stair's rails are a slide for whoever is young enough."),
        new("hang", "Hanging from the prayer flags", "Look up where a string of flags hangs low."),
        new("leap", "A leap, in mid-air", "Between roofs, shrines and trees. Be quick."),
        new("chief", "The head of the troop", "The biggest male, red in the face. The others make way for him."),
        new("thief", "A thief with something shiny", "Somebody will sooner or later want your sunglasses."),
        new("perch", "One on the stupa itself", "The great dome and its shrines are theirs to sit on."),
        new("eyes", "The Buddha's eyes", "They look out over the valley from all four sides of the stupa."),
        new("vajra", "The great vajra", "It lies on its drum at the head of the eastern stair."),
        new("harati", "Harati's temple", "The gilt pagoda north-west of the stupa, where children are blessed."),
        new("stair", "The eastern stair", "Three hundred and sixty-five steps, from the top or from the bottom."),
        new("dusk", "The stupa in the last or first light", "Be on the platform when the sun is low.")
    ];

    public sealed record Print(int Stars, string File, int Day, int Minute);

    public Dictionary<string, Print> Prints { get; init; } = [];
    public int Wheels { get; set; }
    public int Laid { get; set; }
    public int Fed { get; set; }
    public int Stolen { get; set; }
    public int Returned { get; set; }
    public int Rounds { get; set; }

    /// <summary>What a picture shows, best first, with one to three stars each. Clear says whether nothing stands between.</summary>
    public static List<(string Id, int Stars)> Judge(Lens lens, Troop? troop, IReadOnlyList<(string Id, Vector3 At, float Size)> sights, Func<Vector3, Vector3, bool> clear, float sunHigh)
    {
        var found = new Dictionary<string, int>();
        void Found(string id, int stars) { if (stars > 0 && stars > found.GetValueOrDefault(id)) found[id] = stars; }
        int Stars(Vector2 at, float tall, float small, float good, float fine)
        {
            // Larger is better, until it no longer fits; so is nearer to the middle.
            int n = tall < small ? 0 : tall < good ? 1 : tall < fine ? 2 : 3;
            if (MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Y)) > .62f || tall > 1.7f) n = Math.Min(n, 1);
            return n;
        }
        foreach (var m in troop?.Monkeys ?? [])
        {
            var head = m.Body.Rig.At[(int)Joint.Head];
            var middle = (head + m.Body.Rig.At[(int)Joint.Pelvis]) / 2;
            if (!lens.Frame(middle, out var at, out float far) || far > 60) continue;
            int stars = Stars(at, .52f * m.Body.Size / (far * lens.Tall * 2), .055f, .15f, .27f);
            if (stars == 0 || !clear(lens.Eye, head)) continue;
            if (m.Role is Role.Infant && m.Mother is { } mother && Vector3.Distance(mother.At, m.At) < .9f) Found("mother", stars);
            if (m.Role is Role.Alpha) Found("chief", stars);
            if (m.Body.Act is Act.Groom or Act.Enjoy) Found("groom", stars);
            if (m.Body.Act is Act.Over or Act.Under) Found("play", stars);
            if (m.Way.Going is Going.Sliding) Found("slide", stars);
            if (m.Way.Going is Going.Hanging) Found("hang", stars);
            if (m.Way.Going is Going.Flying) Found("leap", stars);
            if (m.Holds is { Stolen: true }) Found("thief", stars);
            if (new Vector2(m.At.X, m.At.Z) is var p && Vector2.Distance(p, HillPlan.Stupa) < HillPlan.DomeRadius + 2.2f && m.At.Y > .9f) Found("perch", stars);
        }
        foreach (var (id, place, size) in sights)
        {
            if (!lens.Frame(place, out var at, out float far)) continue;
            int stars = Stars(at, size / (far * lens.Tall * 2), .10f, .24f, .42f);
            if (stars == 0 || !clear(lens.Eye, place)) continue;
            if (id == "stupa") { if (sunHigh is > -7 and < 9) Found("dusk", stars); }
            else Found(id, stars);
        }
        return [.. found.Select(f => (f.Key, f.Value)).OrderByDescending(f => f.Value)];
    }

    /// <summary>Whether a picture is better than the one in the book.</summary>
    public bool Better(string id, int stars) => !Prints.TryGetValue(id, out var old) || stars > old.Stars;

    public void Save(string file) => File.WriteAllText(file, JsonSerializer.Serialize(this));

    public static Album Load(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<Album>(File.ReadAllText(file)) ?? new() : new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return new(); }
    }
}
