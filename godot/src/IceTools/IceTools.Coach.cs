using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Climbing;
using Everest.Core.Climbers;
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
    private (IceCoachCard Card, string Say, Words Words)? _card;
    private (IceCue? Cue, bool HandBack, Words Words)? _prompt;
    private MeshInstance3D? _ring;
    private ShaderMaterial? _ringLook;
    private double _ringTime;

    public override void _UnhandledInput(InputEvent input)
    {
        if (_climb is not { Running: true, Assisted: true, OwnIce: true })
        {
            return;
        }
        var cancel = input is InputEventJoypadButton && input.IsActionPressed("ui_cancel");
        if (cancel && _sheet is { } sheet && _hud?.Hud.Open == sheet)
        {
            Answered(sheet, false);
            GetViewport().SetInputAsHandled();
        }
        else if (_hud?.Hud.Open is null && _coach?.Own is not null
            && (cancel || input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.B }))
        {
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
        var card = _hud?.Hud.Open is null ? coaching.Card : null;
        if (_ring is not null)
        {
            _ring.Visible = false;
        }
        IceCue? cue = card is null || _coach.Own is not { } face ? null
            : card.Say == IceCoachSay.Topped ? new("ice.say.topped", "ice.continue", "W")
            : Preview(climb, face, seconds);
        Card(card, cue?.Words);
        Prompt(cue, climb.OwnIce && _sheet is null && _hud?.Hud.Open is null);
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
    private void Card(IceCoachCard? card, string? say = null)
    {
        if (_hud is null)
        {
            return;
        }
        var words = _hud.Hud.Words;
        if (card is null || say is null)
        {
            if (_card is not null)
            {
                _card = null;
                _hud.Hud.Coach(null);
            }
            return;
        }
        if (_card is { } shown && shown.Card.Equals(card) && shown.Say == say && ReferenceEquals(shown.Words, words))
        {
            return;
        }
        _card = (card, say, words);
        _hud.Hud.Coach(new CoachView(
            words.Hud.Say("coach.ice"),
            words.Hud.Say(say),
            [.. card.Steps.Select(tick => new CoachStep(words.Hud.Say(Steps[tick.Step]), tick.Done))],
            "ice-wall"));
    }

    private void Prompt(IceCue? cue, bool handBack)
    {
        if (_hud is null)
        {
            return;
        }
        var words = _hud.Hud.Words;
        if ((_prompt is null && cue is null && !handBack) || _prompt == (cue, handBack, words))
        {
            return;
        }
        _prompt = (cue, handBack, words);
        var hud = words.Hud;
        var keys = new List<KeyPrompt>();
        if (cue is { Action: { } action, Key: var cap })
        {
            var key = cap switch
            {
                null => KeyCaps.Mouse,
                "ice.left" or "ice.right" => hud.Say(cap),
                _ => cap,
            };
            keys.Add(new KeyPrompt(key, hud.Say(action), true));
        }
        if (handBack)
        {
            keys.Add(new KeyPrompt("B", hud.Say("key.hand-back"), true));
        }
        _hud.Now = keys;
    }

    /// <summary>Use the actual click's aim, including the switch to crampons at the boots.
    /// The ring and the prompt share a single reach search and the physics' bite verdict.</summary>
    private IceCue Preview(Climb climb, FaceEnds face, double seconds)
    {
        var physics = climb.Physics;
        var view = physics.Climber(climb.Player);
        var captured = Input.MouseMode == Input.MouseModeEnum.Captured;
        var atFoot = physics.IceWall(climb.Player) == IceWallEnd.Foot;
        IcePick? pick = null;
        Bite? bite = null;
        if (captured && !view.RisingOnPick && (view.OnIce || atFoot) && AimFrom(climb) is { } from)
        {
            var next = IceCue.Next(view);
            from.Aiming.Aim(next, from.Eyes, climb.Look.Yaw, climb.Look.Pitch, from.Way, out pick);
            if (pick is { } target)
            {
                bite = physics.PickBite(climb.Player, new Swing(target.Swing.Which, target.Swing.X, target.Swing.Y, next));
                if (_ice is not null)
                {
                    Ring(target, from.Eyes, bite, seconds);
                }
            }
        }
        return IceCue.At(view, captured, atFoot, climb.Look.Pitch, bite, pick?.Along > face.Top);
    }

    private void Ring(IcePick pick, V3 eyes, Bite? bite, double seconds)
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
        var toward = pick.World - eyes;
        var reach = Math.Sqrt(toward.LengthSquared);
        var (at, normal) = reach > 1e-6 && _ice!.Cast(eyes, toward * (1 / reach), reach + 0.5) is { } hit ? hit : (pick.World, pick.Out);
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
        _ring.Visible = HudVisibility.Shown;
    }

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
        if (_hud is not null && _prompt is not null)
        {
            _prompt = null;
            _hud.Now = [];
        }
        if (_ring is not null)
        {
            _ring.Visible = false;
        }
    }
}
