using System;
using Godot;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    /// <summary>A narrow two-wheel produce cart. The axle follows both wheel
    /// supports, while the bar stays in reach when the delivery bay slopes.</summary>
    private sealed class Barrow
    {
        private const float Radius = .242f;
        private static readonly Vector3 Grip = new(0, 1.095f, .59f);
        private readonly CharacterBody3D _frame = new()
        {
            Name = "ProduceCart", Visible = false, CollisionLayer = 0,
            CollisionMask = 1 | 4 | 8 | 16 | 32, MotionMode = CharacterBody3D.MotionModeEnum.Floating
        };
        private readonly AudioStreamPlayer3D _knock = new()
        {
            Position = new(0, .39f, 0), UnitSize = 2.4f, MaxDistance = 13, MaxDb = -15,
            Stream = Rattle()
        };
        private readonly RoadGrade _grade;
        private readonly MeshInstance3D _wheels, _oranges;
        private float _rotation, _distance;
        private int _beat;

        public Barrow(Node3D root, RoadGrade grade, CharacterBody3D porter)
        {
            _grade = grade;
            root.AddChild(_frame);
            _frame.AddCollisionExceptionWith(porter);
            porter.AddCollisionExceptionWith(_frame);
            _frame.AddChild(_knock);
            _frame.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new(.69f, .87f, .99f) }, Position = new(0, .52f, .09f)
            });

            var wood = new Color("b47440");
            var enamel = new Color("357263");
            var steel = new Color("514739");
            var deck = new Model();
            deck.Box(0, Radius, 0, .71f, .04f, .04f, steel);
            deck.Box(0, .479f, 0, .55f, .053f, .83f, enamel);
            deck.Box(0, Grip.Y, Grip.Z, .56f, .042f, .042f, steel);
            foreach (int side in new[] { -1, 1 })
            {
                deck.Box(.21f * side, .357f, 0, .048f, .22f, .04f, steel);
                deck.Box(.235f * side, .795f, .482f, .035f, .638f, .035f, enamel, pitch: .354f);
                deck.Box(.186f * side, Grip.Y, Grip.Z, .148f, .046f, .046f, StreetMesh.Ink);
            }
            // Two slatted crates, corner uprights and a reinforced rim.
            foreach (float z in new[] { -.2f, .2f })
            {
                deck.Box(0, .535f, z, .506f, .061f, .379f, wood.Darkened(.22f));
                foreach (int s in new[] { -1, 1 })
                {
                    for (int j = 0; j < 3; j++)
                    {
                        var slat = j == 2 ? wood.Lightened(.19f) : wood;
                        deck.Box(0, .6f + .079f * j, z + s * .179f, .508f, .061f, .02f, slat);
                        deck.Box(s * .245f, .6f + .079f * j, z, .018f, .061f, .338f, slat);
                    }
                    foreach (int t in new[] { -1, 1 })
                        deck.Box(s * .22f, .687f, z + .153f * t, .033f, .252f, .03f, enamel);
                }
            }
            Model.Part(_frame, deck.Done(), Vector3.Zero);
            var pair = new Model();
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * .309f;
                for (int i = 0; i < 24; i++)
                {
                    float angle = i * Mathf.Tau / 24;
                    pair.Box(x, .225f * Mathf.Cos(angle), .225f * Mathf.Sin(angle),
                        .049f, .034f, .061f, StreetMesh.Ink, pitch: angle);
                    if (i < 12) pair.Box(x, 0, 0, .012f, .439f, .011f, steel.Lightened(.32f), pitch: angle);
                }
                pair.Box(x, 0, 0, .058f, .068f, .068f, enamel);
            }
            _wheels = Model.Part(_frame, pair.Done(), Vector3.Up * Radius);
            var load = new Model();
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4; i++)
                {
                    float x = (i - 1.5f) * .112f;
                    load.Box(x, .69f, -.3f + .105f * row, .106f, .25f, .097f,
                        new Color("7c9949").Lightened(.06f * ((i + row) % 4)), pitch: .09f * (i - 1));
                }
            Model.Part(_frame, load.Done(), Vector3.Zero);
            var oranges = new Model();
            for (int j = 0; j < 3; j++)
                oranges.Box(0, .663f, .1f + j * .1f, .435f, .195f, .105f, new Color("9b491e"));
            _oranges = Model.Part(_frame, oranges.Done(), Vector3.Zero);
            var fruit = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                Mesh = new SphereMesh { Radius = .049f, Height = .096f, RadialSegments = 10, Rings = 6,
                    Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true } },
                InstanceCount = 12
            };
            for (int i = 0; i < 12; i++)
            {
                fruit.SetInstanceTransform(i, new(Basis.Identity, new((i % 4 - 1.5f) * .101f, .809f, .097f + .101f * (i / 4))));
                fruit.SetInstanceColor(i, new Color("df781f").Lightened(.065f * (i % 3)));
            }
            _oranges.AddChild(new MultiMeshInstance3D { Multimesh = fruit });
            _frame.Transform = OnRoad(porter);
        }

        private Transform3D OnRoad(CharacterBody3D porter)
        {
            var centre = porter.Position - porter.Basis.Z * .918f;
            var side = porter.Basis.X * .309f;
            float left = _grade.Height(centre - side), right = _grade.Height(centre + side);
            centre.Y = (left + right) * .5f;
            side.Y = (right - left) * .5f;
            return new(Basis.LookingAt(-porter.Basis.Z, porter.Basis.Z.Cross(side).Normalized()), centre);
        }

        public void Enable(bool active)
        {
            _frame.Visible = active;
            _frame.CollisionLayer = active ? 16u : 0;
            if (!active) _knock.Stop();
        }

        public bool Blocked(Vector3 heading) => _frame.TestMove(_frame.Transform, heading * .17f);

        public Vector3 Handle(CharacterBody3D porter) => porter.ToLocal(_frame.ToGlobal(Grip));

        public void Follow(CharacterBody3D porter, bool loaded, Vector3 viewer)
        {
            var next = OnRoad(porter);
            float step = (next.Origin - _frame.Position).Dot(-porter.Basis.Z);
            _frame.Transform = next;
            _oranges.Visible = loaded;
            _rotation -= step / Radius;
            _wheels.Rotation = Vector3.Right * _rotation;
            _distance += Mathf.Abs(step);
            if (_distance < .193f + .032f * (_beat % 4)) return;
            _distance = 0;
            _beat++;
            if (viewer.DistanceSquaredTo(_frame.Position) >= 13 * 13) return;
            _knock.PitchScale = (loaded ? .86f : 1.09f) + .038f * (_beat * 5 % 7);
            _knock.VolumeDb = -21 + _beat % 5;
            _knock.Play();
        }

        // Three short, decaying knocks from an axle and two loose slats.
        // Generated once, pitched on distance travelled. No idle sound loop.
        private static AudioStreamWav Rattle()
        {
            const int rate = 22050;
            var bytes = new byte[rate / 4];
            var random = new Random(56);
            for (int i = 0; i < bytes.Length / 2; i++)
            {
                float t = (float)i / rate;
                float Knock(float delay, float frequency)
                {
                    float age = t - delay;
                    if (age < 0) return 0;
                    return Mathf.Exp(-age * 76) * (Mathf.Sin(Mathf.Tau * frequency * age) +
                        .33f * Mathf.Sin(Mathf.Tau * frequency * 2.47f * age) + .62f * (random.NextSingle() - .5f));
                }
                short pcm = (short)(11200 * (Knock(0, 256) + .61f * Knock(.019f, 674) + .48f * Knock(.048f, 389)));
                bytes[i * 2] = (byte)pcm;
                bytes[i * 2 + 1] = (byte)(pcm >> 8);
            }
            return new AudioStreamWav { MixRate = rate, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = bytes };
        }
    }
}
