using System.Numerics;
using System.Text.Json;
using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Pigeons;
using Everest.Core.Kathmandu.Traffic;
using Xunit;

namespace Everest.Tests.Traffic;

/// <summary>The dogs and cows of the street: their feet stay where they are put, and their bones stay whole.</summary>
public class AnimalTests
{
    private const float Tick = 1 / 60f;

    private static readonly Build Cow = Read(true), Dog = Read(false);

    // The joints, from the model the game draws.
    private static Build Read(bool cow)
    {
        byte[] data = Repository.Bytes(cow ? "godot/animals/Cow.glb" : "godot/animals/Dog.glb");
        using var document = JsonDocument.Parse(data.AsMemory(20, BitConverter.ToInt32(data, 12)));
        var nodes = document.RootElement.GetProperty("nodes");
        var joints = new Dictionary<string, Vector3>();
        void Walk(JsonElement node, Vector3 from)
        {
            if (node.TryGetProperty("translation", out var t)) from += new Vector3(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle());
            joints[node.GetProperty("name").GetString()!] = from;
            if (!node.TryGetProperty("children", out var children)) return;
            foreach (var child in children.EnumerateArray()) Walk(nodes[child.GetInt32()], from);
        }
        foreach (var root in document.RootElement.GetProperty("scenes")[0].GetProperty("nodes").EnumerateArray()) Walk(nodes[root.GetInt32()], default);
        return new Build(cow, joints);
    }

    private static Build Of(bool cow) => cow ? Cow : Dog;

    // The tip of a foot on the plan of the city, and how high it is.
    private static (Vector2 At, float Up) Toe(Beast beast, Build build, int leg)
    {
        int foot = Build.Leg + leg * 4 + 3;
        var (bone, tip) = (beast.Bones[foot], build.Toe(leg) - build.At[foot]);
        var p = bone.Point(tip);
        return (beast.At + new Vector2(-beast.Heading.Y, beast.Heading.X) * p.X - beast.Heading * p.Z, p.Y);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FeetStayWhereTheyArePut(bool cow)
    {
        var build = Of(cow);
        var beast = new Beast(build, 3);
        var (at, yaw, speed) = (Vector2.Zero, 0f, 0f);
        var was = new (Vector2 At, bool Down)[4];
        int steps = 0;
        for (int t = 0; t < 60 * 20; t++)
        {
            // Off, along, round a bend, and to a stop.
            float wanted = t > 60 * 16 ? 0 : cow ? .62f : 1.75f;
            speed += Math.Clamp(wanted - speed, -3 * Tick, 1.2f * Tick);
            if (t is > 60 * 8 and < 60 * 11) yaw += (cow ? .3f : .6f) * Tick;
            var heading = new Vector2(MathF.Sin(yaw), -MathF.Cos(yaw));
            at += heading * speed * Tick;
            beast.Step(Tick, at, heading, speed, speed > 0 ? Gait.Walk : Gait.Stand, null, _ => 0);
            for (int leg = 0; leg < 4; leg++)
            {
                var (print, down) = beast.Print(leg);
                var (toe, up) = Toe(beast, build, leg);
                if (down && was[leg].Down)
                {
                    Assert.True(Vector2.Distance(print, was[leg].At) < 1e-4f, $"foot {leg} slides at {t / 60f:F2} s");
                    Assert.True(Vector2.Distance(toe, print) < .02f && MathF.Abs(up) < .02f, $"foot {leg} is drawn {Vector2.Distance(toe, print):F3} m off and {up:F3} m up at {t / 60f:F2} s");
                }
                if (down && !was[leg].Down) steps++;
                was[leg] = (print, down);
            }
        }
        Assert.InRange(steps, 30, 400);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItsBonesKeepTheirLengthsWhateverItDoes(bool cow)
    {
        var build = Of(cow);
        // However seldom it is looked at.
        foreach (float dt in new[] { Tick, .1f, .25f })
        {
            var beast = new Beast(build, 8);
            var chance = new Random(5);
            var (at, yaw, speed, gait) = (Vector2.Zero, 0f, 0f, Gait.Stand);
            for (float t = 0; t < 60; t += dt)
            {
                if (chance.NextSingle() < dt / 6) gait = (Gait)chance.Next(3);
                speed = gait == Gait.Walk && beast.Down < .05f ? cow ? .6f : 1.7f : 0;
                yaw += speed > 0 ? .3f * dt : 0;
                var heading = new Vector2(MathF.Sin(yaw), -MathF.Cos(yaw));
                at += heading * speed * dt;
                beast.Step(dt, at, heading, speed, gait, at + new Vector2(3, 1), _ => 0);
                for (int i = 0; i < beast.Bones.Length; i++)
                {
                    var bone = beast.Bones[i];
                    string which = $"{Build.Names[i]} at {t:F2} s, {gait}, step {dt:F3}: {bone}";
                    Assert.True(float.IsFinite(bone.At.LengthSquared()), which);
                    // All stiff but the belly, which breathes.
                    Assert.True(MathF.Abs(bone.X.Length() - 1) < (i == Build.Belly ? .03f : .001f) && MathF.Abs(Vector3.Dot(Vector3.Cross(bone.X, bone.Y), bone.Z) - 1) < .06f, which);
                    Assert.True(bone.At.Y > -.02f, which);
                }
                for (int leg = 0; leg < 4; leg++)
                    for (int i = Build.Leg + leg * 4; i < Build.Leg + leg * 4 + 3; i++)
                        Assert.True(MathF.Abs(Vector3.Distance(beast.Bones[i].At, beast.Bones[i + 1].At) - build.Length(i, i + 1)) < .012f,
                            $"{Build.Names[i]} is {Vector3.Distance(beast.Bones[i].At, beast.Bones[i + 1].At):F3} m and not {build.Length(i, i + 1):F3} at {t:F2} s, {gait}, step {dt:F3}");
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LiesDownAndGetsUpWithoutAJerk(bool cow)
    {
        var build = Of(cow);
        var beast = new Beast(build, 2);
        float height = 0, most = 0;
        for (int t = 0; t < 60 * 24; t++)
        {
            beast.Step(Tick, default, -Vector2.UnitY, 0, t is > 60 and < 60 * 12 ? Gait.Lie : Gait.Stand, null, _ => 0);
            float now = beast.Bones[Build.Chest].At.Y;
            if (t > 0) most = Math.Max(most, MathF.Abs(now - height) * 60);
            height = now;
            if (t == 60 * 11)
            {
                Assert.True(beast.Down > .99f);
                Assert.True(now < build.At[Build.Chest].Y - build.DropFore * .9f, "not down on the road");
            }
        }
        Assert.Equal(0, beast.Down, 2);
        // Up again, or bent over something on the road.
        Assert.InRange(height, build.At[Build.Chest].Y - .17f, build.At[Build.Chest].Y + .02f);
        Assert.InRange(most, .1f, cow ? .9f : 1.2f);
    }
}
