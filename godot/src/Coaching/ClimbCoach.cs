using System.Collections.Generic;
using System.IO;
using System.Linq;
using Everest.Climbing;
using Everest.Core.Coach;
using Everest.Interface;
using Godot;

namespace Everest.Coaching;

/// <summary>
/// The coach on the climb (#192, docs/design/godot-interface.md → The climb's screen): the tip that
/// matters most where the player is (<see cref="Coach"/>, today's, read from the C# core by
/// <see cref="CoachedClimb"/>) on the card at the top right, on the warning's red for a warning, its
/// steps ticked off as they're done, and the things it's about marked in the world, a ring round each
/// and its name, with the key to press there (<see cref="CoachCard"/>). While the body climbs for the
/// player it says nothing of what the body does, and the ice tools' coach has the faces of ice (#456),
/// its card over this one's while it's up. What's been learnt is kept in the saves' folder
/// (<c>coach.json</c>), so the next climb doesn't teach it again. A new climb, begun or started over,
/// starts the coach afresh with it, what's learnt kept.
/// </summary>
internal sealed class ClimbCoach(ClimbHud hud, string? saves)
{
    /// <summary>How far in from the screen's sides, its top and its foot, as shares of it, the things
    /// the coach marks stand: clear of the instruments, the card, the keys and the subtitles.</summary>
    private const float EdgeAside = 0.2f;
    private const float EdgeTop = 0.18f;
    private const float EdgeBottom = 0.22f;

    private Climb? _climb;
    private Coach? _coach;
    private CoachedClimb? _world;
    private string? _card;
    private IReadOnlyList<MarkView> _marked = [];

    /// <summary>The tip the coach shows now, or none: Pemba's voice hears its warnings too (#212).</summary>
    public CoachTip? Tip => _coach?.Shown;

    /// <summary>Lets <paramref name="seconds"/> of <paramref name="climb"/> go by, and shows the coach's
    /// card and marks as the climb stands, seen through <paramref name="camera"/>.</summary>
    public void Update(Climb climb, double seconds, Camera3D? camera)
    {
        if (!ReferenceEquals(climb, _climb))
        {
            if (_climb is not null)
            {
                _climb.Began -= Forget;
            }
            _climb = climb;
            climb.Began += Forget;
            Forget();
        }
        if (_coach is null || _world is null)
        {
            _coach = new Coach(saves is null ? null : new CoachFile(saves));
            _world = new CoachedClimb(
                climb.Physics,
                climb.Rules.Hazards,
                climb.Rules.Lamps,
                climb.Player,
                climb.Rules.Jolts,
                climb.Mountain.Route.Base?.To ?? 0,
                () => climb.Assisted && !climb.OwnIce,
                climb.Sherpa is null ? null : (climb.Rules.Sherpa, climb.Mountain.Route));
        }
        _coach.Tip(_world, seconds);
        Card(_coach, _world);
        Mark(climb, _coach, _world, camera);
    }

    /// <summary>The card and the marks said again in the screen's language, once it changes.</summary>
    public void Speak()
    {
        _card = null;
        if (_coach is not null && _world is not null)
        {
            Card(_coach, _world);
        }
    }

    /// <summary>The coach gone from the screen: no climb is under way.</summary>
    public void Hush()
    {
        if (_card is not null)
        {
            _card = null;
            hud.Tip(null);
        }
        if (_marked.Count > 0)
        {
            _marked = [];
            hud.Mark(_marked);
        }
    }

    /// <summary>A new expedition: the coach starts afresh with it, what's been learnt kept.</summary>
    private void Forget()
    {
        _coach = null;
        _world = null;
        Hush();
    }

    /// <summary>The card, built again only when what it says changes.</summary>
    private void Card(Coach coach, CoachedClimb world)
    {
        var words = hud.Words;
        var card = CoachCard.Of(coach, world, words.Coach, words.Hud);
        var said = card is null
            ? ""
            : $"{card.Tip}|{card.Words}|{string.Join("|", card.Steps.Select(step => $"{step.Words}{step.Done}"))}";
        if (said == _card)
        {
            return;
        }
        _card = said;
        hud.Tip(card is null
            ? null
            : new CoachView(card.Topic, card.Words, [.. card.Steps.Select(step => new CoachStep(step.Words, step.Done))], card.Glyph, card.Warning));
    }

    /// <summary>The things the coach is about, where they are on the screen this frame: ringed where the
    /// eyes see them, and at the screen's edge with an arrow to them where they don't, as a rope at the
    /// feet is when the eyes look ahead.</summary>
    private void Mark(Climb climb, Coach coach, CoachedClimb world, Camera3D? camera)
    {
        var marks = new List<MarkView>();
        if (camera is not null)
        {
            var screen = camera.GetViewport().GetVisibleRect();
            // Clear of the instruments, the card and the keys at the corners, and over the subtitles.
            var inside = new Rect2(
                screen.Position + new Vector2(screen.Size.X * EdgeAside, screen.Size.Y * EdgeTop),
                screen.Size * new Vector2(1 - 2 * EdgeAside, 1 - EdgeTop - EdgeBottom));
            foreach (var mark in CoachCard.Marks(coach, world, hud.Words.Coach))
            {
                var spot = climb.Trail.Place(mark.At, mark.Side);
                var at = new Vector3((float)spot.X, (float)spot.Y, (float)spot.Z);
                var on = camera.UnprojectPosition(at);
                if (!camera.IsPositionBehind(at) && inside.HasPoint(on))
                {
                    marks.Add(new MarkView(on, mark.Words, mark.Key));
                    continue;
                }
                // The way to it on the screen, from the eyes: right and up as the eyes are turned.
                var seen = camera.GlobalTransform.AffineInverse() * at;
                var toward = new Vector2(seen.X, -seen.Y);
                toward = toward.LengthSquared() < 1e-6f ? Vector2.Down : toward.Normalized();
                marks.Add(new MarkView(Edge(inside, toward), mark.Words, mark.Key, toward));
            }
        }
        if (marks.Count == 0 && _marked.Count == 0)
        {
            return;
        }
        _marked = marks;
        hud.Mark(marks);
    }

    /// <summary>Where on the screen a thing off it is marked: from the middle of <paramref name="inside"/>
    /// out <paramref name="toward"/> it, to the edge.</summary>
    private static Vector2 Edge(Rect2 inside, Vector2 toward)
    {
        var centre = inside.GetCenter();
        var half = inside.Size / 2;
        var reach = Mathf.Min(
            Mathf.Abs(toward.X) < 1e-6f ? float.MaxValue : half.X / Mathf.Abs(toward.X),
            Mathf.Abs(toward.Y) < 1e-6f ? float.MaxValue : half.Y / Mathf.Abs(toward.Y));
        return centre + toward * reach;
    }

    /// <summary>What's been learnt, kept in the saves' folder.</summary>
    private sealed class CoachFile(string folder) : ICoachStorage
    {
        private string File => Path.Combine(folder, "coach.json");

        public string? Load() => System.IO.File.Exists(File) ? System.IO.File.ReadAllText(File) : null;

        public void Store(string kept)
        {
            Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(File, kept);
        }
    }
}
