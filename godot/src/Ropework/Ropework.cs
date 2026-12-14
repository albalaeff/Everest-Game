using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Everest.Climbers;
using Everest.Climbing;
using Everest.Core.Climbers;
using Everest.Core.Ropework;
using Everest.Core.Sound;
using Everest.Sound;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest.Ropework;

/// <summary>
/// The climbers' rope work on the climb (#455, today's <c>ClimberRopes</c> as <c>Climbers</c> drives
/// it): Pemba's and the player's cowstails, carabiners and jumars, clipped on, slid up the rope,
/// unclipped, lowered on and hauled with, their hands at the work and the clinks heard; and, off
/// their feet, their own bodies falling, caught by the cowstails, against the ladders' bars and on the
/// ground, and getting up again (<see cref="ClimberFall"/>, #375), the player's eyes in the falling
/// head. A figure hook (<see cref="IFigureHook"/>, order 0, before the ice tools): before each figure is posed it
/// turns the body towards a rope a hand goes for and puts the hands where the work has them; once
/// posed, the devices go in those hands. The kit steps the cowstails with its fixed lines, tying
/// them to the devices between the lines' steps and their own (<see cref="Kit.Kit.Between"/>); this
/// node draws them after (priority 30, after the kit's 20). <c>EVEREST_LOOK="ropework=0"</c> leaves
/// it out, to see what it costs.
/// </summary>
public sealed partial class Ropework : Node3D, IFigureHook
{
    /// <summary>Where a device clinks, at its hand's side of the harness, in a climber's own frame.</summary>
    private const double HarnessAside = 0.18;
    private const double HarnessUp = 0.95;
    /// <summary>How far round from the way the body faces the player may look before their own body
    /// is left undrawn, its eyes inside it (the climbers' own).</summary>
    private const double Behind = 1.45;
    /// <summary>How near the player's eyes come to the line up Pemba's middle before he's left
    /// undrawn, and how far off they go before he's drawn again (the climbers' own).</summary>
    private const float Inside = 0.5f;
    private const float Clear = 0.65f;

    private readonly Dictionary<FigureOf, RopeGear> _gear = [];
    private Task<RopeGloves>? _gloving;
    private Climb? _climb;
    private Kit.Kit? _kit;
    private ClimbSound? _sound;
    private Walker? _walker;
    private bool _pembaSeen = true;
    private FallTerrain? _ground;

    public int Order => 0;

    public override void _Ready()
    {
        ProcessPriority = 30;
        if (Daylight.Look("ropework", 1f) <= 0)
        {
            SetProcess(false);
            return;
        }
        AddToGroup(IFigureHook.Group);
        var bytes = FileAccess.GetFileAsBytes("res://climbers/hands/hand.glb");
        _gloving = Task.Run(() => new RopeGloves(HandScan.Read(bytes)));
    }

    public void Posing(FigureFrame frame)
    {
        if (Gear(frame.Who) is { } gear && _climb is { } climb)
        {
            gear.Posing(frame, climb, climb.Running, Ground(climb));
        }
    }

    /// <summary>What a falling body comes down on (<see cref="FallTerrain"/>): the physics' line, the
    /// glacier's ground as the level draws it off the trail, the route's bare ice and the stones; once
    /// the level is laid.</summary>
    private FallTerrain? Ground(Climb climb)
    {
        if (_ground is null && GetNodeOrNull<Level>("../Level") is { Icefall: { } icefall })
        {
            var physics = climb.Physics;
            var drawn = icefall.Ground.Drawn;
            _ground = new FallTerrain(physics.Terrain, climb.Trail, drawn.HeightAt, physics.Ice, icefall.Shape.Rubble);
        }
        return _ground;
    }

    public void Posed(FigureFrame frame)
    {
        if (_gear.TryGetValue(frame.Who, out var gear))
        {
            gear.Posed(frame);
        }
    }

    public override void _Process(double delta)
    {
        if (_walker is null)
        {
            return;
        }
        var camera = _walker.Camera;
        foreach (var gear in _gear.Values)
        {
            gear.Draw(Seen(gear, camera));
            Clinks(gear);
        }
    }

    /// <summary>A figure's rope work, made the first time the climbers pose it once the kit is laid
    /// (and, for the player's, their gloves on the devices are made); none until then.</summary>
    private RopeGear? Gear(FigureOf who)
    {
        if (_gear.TryGetValue(who, out var made))
        {
            return made;
        }
        _climb ??= GetNodeOrNull<Climb>("../Climb");
        _kit ??= GetNodeOrNull<Kit.Kit>("../Kit");
        _walker ??= GetNodeOrNull<Walker>("../Walker");
        _sound ??= GetNodeOrNull<ClimbSound>("../Sound");
        if (_climb is null || _walker is null || _kit is not { Route: { } route, Metal: { } metal, RopeLook: { } rope } kit)
        {
            return null;
        }
        RopeGloves? gloves = null;
        GloveLook? look = null;
        if (who == FigureOf.Own)
        {
            if (_gloving is not { IsCompleted: true } gloving)
            {
                return null;
            }
            if (gloving.IsFaulted)
            {
                GD.PushError($"The gloves on the rope work's devices weren't made: {gloving.Exception?.GetBaseException().Message}");
                _gloving = Task.FromResult<RopeGloves>(null!);
                return null;
            }
            gloves = gloving.Result;
            look = GetNodeOrNull("../Climbers")?.FindChild("Gloves", recursive: true, owned: false) is OwnGloves own ? new GloveLook(own.GloveLook, own.CuffLook) : null;
            if (gloves is null || look is null)
            {
                return null;
            }
        }
        var ropes = new ClimberRopes(kit.Ropes, route.Lines, who == FigureOf.Own ? ClimberRopes.PlayerColour : ClimberRopes.SherpaColour, gloves);
        var gear = new RopeGear { Name = who.ToString() };
        AddChild(gear);
        gear.Build(who, ropes, route, metal, rope, gloves, look);
        kit.Between += ropes.Tie;
        _gear[who] = gear;
        return gear;
    }

    /// <summary>Whether a climber's rope work is seen: not where the eyes are inside the body it's
    /// on, as the climbers leave the body itself undrawn.</summary>
    private bool Seen(RopeGear gear, Camera3D camera)
    {
        if (gear.Root is not { } root)
        {
            return false;
        }
        if (gear.Who == FigureOf.Own && gear.Down)
        {
            // Down, the eyes are in the head, and the cowstails at the harness below them.
            return true;
        }
        if (gear.Who == FigureOf.Own)
        {
            var ahead = -camera.GlobalBasis.Z;
            var look = Math.Atan2(-ahead.X, -ahead.Z);
            var faces = RopeFrames.Heading(root) - gear.Ropes.Turn;
            return Math.Abs(Mathf.Wrap(look - faces, -Math.PI, Math.PI)) < Behind;
        }
        var at = new Vector3((float)root.Origin.X, (float)root.Origin.Y, (float)root.Origin.Z);
        var up = new Vector3((float)root.Ay.X, (float)root.Ay.Y, (float)root.Ay.Z);
        var eyes = camera.GlobalPosition;
        var boots = at + up * 0.15f;
        var middle = boots + up * Math.Clamp((eyes - boots).Dot(up), 0, 1.55f);
        _pembaSeen = eyes.DistanceTo(middle) > (_pembaSeen ? Inside : Clear);
        return _pembaSeen;
    }

    /// <summary>The steel heard this frame, at its hand's side of the harness.</summary>
    private void Clinks(RopeGear gear)
    {
        if (!gear.Reached)
        {
            return;
        }
        gear.Reached = false;
        if (_sound is null || gear.Root is not { } root)
        {
            return;
        }
        foreach (var sound in gear.Ropes.Sounds)
        {
            var at = root.Point(new V3(sound.Hand == 0 ? -HarnessAside : HarnessAside, HarnessUp, 0));
            _sound.Roped(Kind(sound.Kind), gear.Who == FigureOf.Own, new Vector3((float)at.X, (float)at.Y, (float)at.Z));
        }
    }

    private static RopeKind Kind(RopeSoundKind kind) => kind switch
    {
        RopeSoundKind.Unrack => RopeKind.Unrack,
        RopeSoundKind.Gate => RopeKind.Gate,
        RopeSoundKind.Clip => RopeKind.Clip,
        RopeSoundKind.Unclip => RopeKind.Unclip,
        RopeSoundKind.Rack => RopeKind.Rack,
        _ => RopeKind.Jumar,
    };
}
