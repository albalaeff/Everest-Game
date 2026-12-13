using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Core.Climbers;
using Everest.Core.Ropes;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Ropework;

/// <summary>What today's 3D game makes of the rope work (<c>ropework.json</c>, recorded by
/// <c>godot/tools/ropework-fixtures.ts</c>), and the scripted climb it was recorded on, for the port
/// to be checked against.</summary>
internal static class Today
{
    private static readonly Lazy<JsonElement> File = new(() =>
        JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine(Here(), "ropework.json"))).RootElement);

    public static JsonElement Json => File.Value;

    /// <summary>The seconds of each frame: about a 60th, a little more or less each frame.</summary>
    public static double SecondsOf(int frame) => 1.0 / 60 + 0.003 * JsTrig.Sin(frame * 0.7);

    public static V3 V(JsonElement element) => new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble());

    /// <summary>A matrix as the fixtures write it: its three axes and its place.</summary>
    public static Affine M(JsonElement element, int from = 0)
    {
        double At(int index) => element[from + index].GetDouble();
        return new Affine(new V3(At(0), At(1), At(2)), new V3(At(3), At(4), At(5)), new V3(At(6), At(7), At(8)), new V3(At(9), At(10), At(11)));
    }

    /// <summary>How far apart two matrices are, the most any number of them is.</summary>
    public static double Apart(Affine a, Affine b) =>
        new[] { Apart(a.Ax, b.Ax), Apart(a.Ay, b.Ay), Apart(a.Az, b.Az), Apart(a.Origin, b.Origin) }.Max();

    public static double Apart(V3 a, V3 b) => Math.Max(Math.Abs(a.X - b.X), Math.Max(Math.Abs(a.Y - b.Y), Math.Abs(a.Z - b.Z)));

    public static string Lower<T>(T value) where T : struct, Enum => value.ToString().ToLowerInvariant();

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

/// <summary>A moment of a scripted climb.</summary>
internal readonly record struct Scripted(
    bool First,
    bool Second,
    Cowstail? Clipping,
    bool JumarHeld,
    bool HeldBack,
    bool Falling,
    bool Hanging,
    bool Lowering,
    bool Hauling,
    int Way,
    double Speed);

/// <summary>A scripted climb as the fixtures tool writes it: how long it goes on, how far past the
/// line's lower anchor it starts, and the spells of seconds of each thing the climber does.</summary>
internal sealed class Script(JsonElement script)
{
    public double Seconds { get; } = script.GetProperty("seconds").GetDouble();

    public double Past { get; } = script.GetProperty("past").GetDouble();

    /// <summary>What the climber does <paramref name="t"/> seconds in.</summary>
    public Scripted At(double t)
    {
        bool During(string what) => script.GetProperty(what).EnumerateArray()
            .Any(spell => t >= spell[0].GetDouble() && t < spell[1].GetDouble());
        var speed = script.GetProperty("speeds").EnumerateArray()
            .Where(spell => t >= spell[0].GetDouble() && t < spell[1].GetDouble())
            .Select(spell => spell[2].GetDouble())
            .FirstOrDefault();
        return new Scripted(
            First: During("first"),
            Second: During("second"),
            Clipping: During("clippingSecond") ? Cowstail.Second : During("clippingFirst") ? Cowstail.First : null,
            JumarHeld: During("jumarHeld"),
            HeldBack: During("heldBack"),
            Falling: During("falling"),
            Hanging: During("hanging"),
            Lowering: During("lowering"),
            Hauling: During("hauling"),
            Way: During("back") ? -1 : 1,
            Speed: speed);
    }
}

/// <summary>A climber's skeleton as the fixtures tool poses it: placed at a spot facing a heading,
/// the rig posed from a stance, the harness and the hands where the figure has them.</summary>
internal sealed class RigBody : IRopeBody
{
    public ClimberRig Rig { get; } = new();

    public Affine Root { get; private set; } = Affine.Identity;

    public void Place(V3 at, double heading) =>
        Root = Affine.Compose(at, Quat.FromEuler(0, heading, 0, EulerOrder.Yxz), new V3(1, 1, 1));

    public V3 Hand(int side) => Root.Point(Rig.From(side == 0 ? ClimberRig.HandL : ClimberRig.HandR, 0, -0.085, 0));

    public V3 Fist(int side) => side == 0
        ? Rig.From(ClimberRig.HandL, 0.038, -0.104, 0)
        : Rig.From(ClimberRig.HandR, -0.038, -0.104, 0);

    public V3 BelayLoop() => Root.Point(Rig.From(ClimberRig.Pelvis, 0, -0.085, -0.17));

    public V3 GearLoop(int side) => Root.Point(Rig.From(ClimberRig.Pelvis, (side * 2 - 1) * 0.165, -0.095, -0.05));

    public (V3 Elbow, V3 Wrist) Forearm(int side) => side == 0
        ? (Rig.Places[ClimberRig.ForearmL], Rig.Places[ClimberRig.HandL])
        : (Rig.Places[ClimberRig.ForearmR], Rig.Places[ClimberRig.HandR]);

    /// <summary>Where a wrist goes for a hold: all the way, or the share of the way it says from
    /// <paramref name="free"/>, as the climbers' gait has it.</summary>
    public static Hold Held(Hold? hold, Hold free)
    {
        if (hold is not { } held)
        {
            return free;
        }
        var share = held.Share ?? 1;
        if (share >= 1)
        {
            return held;
        }
        return new Hold(
            new V3(
                free.At.X + (held.At.X - free.At.X) * share,
                free.At.Y + (held.At.Y - free.At.Y) * share,
                free.At.Z + (held.At.Z - free.At.Z) * share),
            held.Elbow);
    }
}
