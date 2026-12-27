using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class ValleyFlora
{
    // Close crowns are shared by every instance of a model. Build indexed
    // buffers directly so generating tens of thousands of leaves stays cheap.
    private sealed class Leaves(int model, TreeSpecies kind, float aspect)
    {
        private readonly Random _rng = new(51407 + model);
        private readonly List<Vector3> _points = [], _normals = [];
        private readonly List<Vector2> _uv = [], _bend = [];
        private readonly List<Color> _colours = [];
        private readonly List<int> _indices = [];
        private readonly Vector3 _scale = new(1,1 / aspect,1);
        private int _shoot;
        private float _threshold;
        private float R(float a, float b) => float.Lerp(a,b,_rng.NextSingle());

        private void Quad(Vector3 start, Vector3 end, Vector3 half, Vector3 tip, Vector3 normal,
            Color colour, int surface, float baseBend, float tipBend)
        {
            int i = _points.Count;
            _points.Add(start - half);
            _points.Add(start + half);
            _points.Add(end - tip);
            _points.Add(end + tip);
            _uv.Add(Vector2.Zero);
            _uv.Add(Vector2.Right);
            _uv.Add(Vector2.Down);
            _uv.Add(Vector2.One);
            for (int j = 0; j < 4; j++)
            {
                _normals.Add(normal);
                _colours.Add(colour);
                _bend.Add(new(surface + _threshold, j < 2 ? baseBend : tipBend));
            }
            _indices.Add(i); _indices.Add(i+2); _indices.Add(i+1);
            _indices.Add(i+1); _indices.Add(i+2); _indices.Add(i+3);
        }

        private void Stem(Vector3 a, Vector3 b, Vector3 across, float radius, float from, float to)
        {
            var w = across * _scale * radius;
            Quad(a,b,w,w * .47f,Up,new Color("59452d"),3,from,to);
        }

        internal float Shoot(Vector3 basePoint, Vector3 axis, Vector3 width, float length,
            Color pigment, Vector3 normal)
        {
            // One exactly representable fraction for the spray and every part
            // it replaces. Stagger adjacent shoots without consuming the RNG.
            _threshold = ((++_shoot * 157 + model * 43) & 255) / 1024f;
            // Twelve lateral twigs spiral to either side of a flexible shoot.
            // A separate seed keeps the parent boughs identical at both distances.
            bool pine = kind == TreeSpecies.Chir;
            var ray = axis * length * _scale;
            Stem(basePoint,basePoint+ray,width,.0032f,0,.64f);
            Stem(basePoint,basePoint+ray,axis.Cross(width),.0032f,0,.64f);
            for (int j = 0; j < 12; j++)
            {
                float t = (j + R(1.6f,2.3f)) / 13.3f;
                float turn = (j % 2) * PI + R(-1.14f,1.14f);
                var side = width.Rotated(axis,turn);
                var dir = (side + axis * R(.21f,.78f) - Up * R(-.24f,.32f)).Normalized();
                float reach = length * (.16f + .32f * Sin(t * PI)) * R(.73f,1.09f);
                var joint = basePoint + ray * t;
                var lateral = dir * reach * _scale;
                var cross = axis.Cross(dir).Normalized();
                Stem(joint,joint+lateral,cross,.00195f,t*.64f,t*.64f+.24f);
                int count = pine ? 5 : 9;
                for (int i = 0; i < count; i++)
                {
                    float f = pine ? R(.65f,1) : (i + 1f) / count;
                    var start = joint + lateral * f;
                    float phi = i * 2.55f + R(-.38f,.38f);
                    var facing = cross.Rotated(dir,phi);
                    float droop = kind == TreeSpecies.Pipal ? R(.38f,1.24f) :
                        pine ? R(.12f,.95f) : R(-.36f,.58f);
                    var along = (dir * R(.39f,1.17f) + facing - Up * droop).Normalized();
                    float size = length * (pine ? R(.14f,.23f) : R(.078f,.142f));
                    var plane = along.Cross(Abs(along.Y) > .93f ? Vector3.Right : Up).Normalized();
                    plane = plane.Rotated(along,R(-1.29f,1.29f));
                    var half = plane * (size * R(.48f,.62f)) * _scale;
                    var n = (normal + facing * .34f + side * .24f).Normalized();
                    var tone = pigment.Lerp(new Color("afbb68"),R(0,.18f)) * (R(.76f,1.15f) + f*.09f);
                    float flex = t * .64f + f * .24f;
                    Quad(start,start + along * size * _scale,half,half,n,tone,2,flex,flex+.12f);
                }
            }
            return _threshold;
        }

        internal void AddTo(ArrayMesh mesh)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = _bend.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        }
    }
}
