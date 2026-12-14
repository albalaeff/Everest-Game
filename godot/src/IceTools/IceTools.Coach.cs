using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Climbing;
using Everest.Core.IceTools;
using Everest.Interface;
using Everest.Physics;
using Everest.Simulation;
using Everest.Walking;
using Godot;

namespace Everest.IceTools;

/// <summary>
/// The ice tools' coach on the climb (#456, <see cref="IceCoach"/>): at the foot of each face of ice
/// the body would climb for the player, its sheet asks whether they climb it themselves
/// (<see cref="IceCoachSheet"/>), the body waiting there; climbing it themselves, the face is theirs
/// (the climb's <c>OwnIce</c>), its card ticks the steps, the keys to press now stand along the bottom,
/// and a ring on the ice shows where the next click's pick goes and how it would bite. B hands the
/// face back to the body.
/// </summary>
public sealed partial class IceTools
{
    /// <summary>How big the ring on the ice is across, and how far out of the ice it's drawn, metres.</summary>
    private const float RingSize = 0.13f;
    private const float RingOut = 0.012f;

    private static readonly Dictionary<IceCoachSay, string> Says = new()
    {
        [IceCoachSay.Wall] = "ice.say.wall",
        [IceCoachSay.OnIce] = "ice.say.on-ice",
        [IceCoachSay.Poor] = "ice.say.poor",
        [IceCoachSay.Topped] = "ice.say.topped",
    };

    private static readonly Dictionary<IceCoachStep, string> Steps = new()
    {
        [IceCoachStep.FirstPick] = "ice.step.first",
        [IceCoachStep.SecondPick] = "ice.step.second",
        [IceCoachStep.FeetUp] = "ice.step.feet",
        [IceCoachStep.OverLip] = "ice.step.lip",
    };

    private IceCoach? _coach;
    private SlopePhysics? _coached;
    private bool _began;
    private WalkHud? _hud;
    private IceCoachSheet? _sheet;
    private (IceCoachCard Card, Words Words)? _card;
    private bool _prompting;
    private MeshInstance3D? _ring;
    private ShaderMaterial? _ringLook;
    private double _ringTime;

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.B }
            && _climb is { Running: true, Assisted: true } && _coach?.Own is not null)
        {
            // The face handed back to the body, partway up it.
            _coach.HandBack();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>The coach's frame: the sheet opened where it asks, the face given to the player's hands
    /// or the body's, its card, the keys to press and the ring.</summary>
    private void Coach(double seconds)
    {
        _hud ??= GetNodeOrNull<WalkHud>("../Hud");
        if (_climb is not { Running: true, Underway: true } climb)
        {
            Uncoach();
            return;
        }
        if (!_began)
        {
            _began = true;
            // A new expedition: the coach starts afresh with it.
            climb.Began += () => _coach = null;
        }
        if (_coach is null || !ReferenceEquals(_coached, climb.Physics))
        {
            Uncoach();
            _coach = new IceCoach(climb.Physics, climb.Player);
            _coached = climb.Physics;
        }
        var coaching = _coach.Frame(seconds, climb.Assisted);
        if (coaching.Ask)
        {
            Ask(climb);
        }
        if (climb.Assisted && climb.OwnIce != coaching.Hold)
        {
            climb.OwnIce = coaching.Hold;
            if (coaching.Ask)
            {
                // The body stops where it is, short of the foot, till the player says who climbs.
                climb.Send(new Walk(climb.Player, Direction.Stop));
            }
        }
        Card(coaching.Card);
        Prompt(climb, coaching.Card is not null && _sheet is null);
        Ring(climb, seconds, coaching.Card is { Say: not IceCoachSay.Topped } && _sheet is null);
    }

    /// <summary>The sheet that asks who climbs the face ahead; with no screen to ask on, the body climbs.</summary>
    private void Ask(Climb climb)
    {
        if (_hud is null)
        {
            _coach!.Answer(false);
            return;
        }
        var sheet = new IceCoachSheet();
        sheet.Answered += myself => Answered(sheet, myself);
        _sheet = sheet;
        _hud.Hud.Show(sheet);
    }

    private void Answered(IceCoachSheet sheet, bool myself)
    {
        if (_sheet != sheet)
        {
            return;
        }
        _sheet = null;
        _coach?.Answer(myself);
        if (_hud?.Hud.Open == sheet)
        {
            // Closed, the mouse given back to the look: the clicks swing the tools.
            _hud.Hud.Close();
        }
    }

    /// <summary>The coach's card on the climb's screen, built again only when it changes.</summary>
    private void Card(IceCoachCard? card)
    {
        if (_hud is null)
        {
            return;
        }
        var words = _hud.Hud.Words;
        if (card is null)
        {
            if (_card is not null)
            {
                _card = null;
                _hud.Hud.Coach(null);
            }
            return;
        }
        if (_card is { } shown && shown.Card.Equals(card) && ReferenceEquals(shown.Words, words))
        {
            return;
        }
        _card = (card, words);
        _hud.Hud.Coach(new CoachView(
            words.Hud.Say("coach.ice"),
            words.Hud.Say(Says[card.Say]),
            [.. card.Steps.Select(tick => new CoachStep(words.Hud.Say(Steps[tick.Step]), tick.Done))],
            "ice-wall"));
    }

    /// <summary>The keys to press now, while a face is climbed by hand: a click swings, and B gives it to
    /// the body where the body would have climbed it.</summary>
    private void Prompt(Climb climb, bool shown)
    {
        if (_hud is null || shown == _prompting)
        {
            return;
        }
        _prompting = shown;
        var hud = _hud.Hud.Words.Hud;
        _hud.Now = !shown
            ? []
            : climb.Assisted
                ? [new KeyPrompt(KeyCaps.Mouse, hud.Say("key.swing"), true), new KeyPrompt("B", hud.Say("key.hand-back"), true)]
                : [new KeyPrompt(KeyCaps.Mouse, hud.Say("key.swing"), true)];
    }

    /// <summary>The ring on the ice where the next click's pick goes, in the colour of how it would bite:
    /// the hand that's free to swing next, as high as the look.</summary>
    private void Ring(Climb climb, double seconds, bool shown)
    {
        if (_ring is null)
        {
            _ringLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ice-ring.gdshader") };
            _ring = new MeshInstance3D
            {
                Name = "Ring",
                Mesh = new QuadMesh { Size = new Vector2(RingSize, RingSize) },
                MaterialOverride = _ringLook,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(_ring);
        }
        _ring.Visible = false;
        if (!shown || AimFrom(climb) is not { } from || _ice is null)
        {
            return;
        }
        var physics = climb.Physics;
        var view = physics.Climber(climb.Player);
        var next = view.PickHands.Count == 1 ? (view.PickHands[0] == Hand.Right ? Hand.Left : Hand.Right) : LowerHand(view);
        if (from.Aiming.PickAt(next, from.Eyes, climb.Look.Yaw, climb.Look.Pitch, from.Way) is not { } pick || pick.Swing.Which != ToolKind.IceAxe)
        {
            return;
        }
        var bite = physics.PickBite(climb.Player, new Swing(ToolKind.IceAxe, pick.Swing.X, pick.Swing.Y, next));
        var toward = pick.World - from.Eyes;
        var reach = Math.Sqrt(toward.LengthSquared);
        var (at, normal) = reach > 1e-6 && _ice.Cast(from.Eyes, toward * (1 / reach), reach + 0.5) is { } hit ? hit : (pick.World, pick.Out);
        var z = new Vector3((float)normal.X, (float)normal.Y, (float)normal.Z).Normalized();
        var side = Math.Abs(z.Y) > 0.95f ? Vector3.Forward : Vector3.Up;
        var x = side.Cross(z).Normalized();
        _ring.GlobalTransform = new Transform3D(new Basis(x, z.Cross(x), z), Vector(at) + z * RingOut);
        _ringTime += seconds;
        _ringLook!.SetShaderParameter("colour", bite switch
        {
            Bite.Sound => IceCoachSheet.Sound,
            Bite.Poor => IceCoachSheet.Poor,
            _ => IceCoachSheet.Out,
        });
        _ringLook.SetShaderParameter("now", (float)_ringTime);
        _ring.Visible = true;
    }

    /// <summary>The hand whose pick is lower, the one to move up next with both in; the right with none.</summary>
    private static Hand LowerHand(ClimberView view) =>
        view.Picks.Count == 2 && view.PickHands.Count == 2
            ? view.PickHands[view.Picks[0].Y <= view.Picks[1].Y ? 0 : 1]
            : Hand.Right;

    /// <summary>The coach gone from the screen: its sheet closed, its card, keys and ring taken away.</summary>
    private void Uncoach()
    {
        if (_sheet is { } sheet)
        {
            _sheet = null;
            if (_hud?.Hud.Open == sheet)
            {
                _hud.Hud.Close();
            }
        }
        Card(null);
        if (_hud is not null && _prompting)
        {
            _prompting = false;
            _hud.Now = [];
        }
        if (_ring is not null)
        {
            _ring.Visible = false;
        }
    }
}
