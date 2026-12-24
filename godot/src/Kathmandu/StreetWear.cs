using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>Two sliding texture levels of road-space stains. Each level holds a
/// bounded window of the world at a fixed texel density. Moving a quarter window
/// streams the next footprint without moving a mark relative to the pavement.</summary>
internal sealed class StreetWear
{
    private readonly record struct Mark(Vector2 Centre, Vector2 Axis, float Width, float Length, int Channel);
    private readonly List<Mark> _marks = [];
    private readonly Layer _near = new(32, "near_wear", "near_origin");
    private readonly Layer _far = new(128, "far_wear", "far_origin");

    internal StreetWear()
    {
        var random = new Random(531);
        float Pick(float lo, float hi) => float.Lerp(lo, hi, random.NextSingle());
        foreach (var r in RoadSurface.Strips)
        {
            for (float s = Pick(14,32); s < r.Length - 14; s += Pick(9,24))
            {
                float side = random.Next(2) == 1 ? 1 : -1;
                // R: spills from shopfronts. G: motor oil. B: paired braking marks.
                int channel = random.Next(5) switch { 0 => 2, 1 or 2 => 1, _ => 0 };
                if (r.Kind is not GroundKind.Asphalt) channel = 0;
                float offset = channel == 0 ? r.Edge - .21f : Pick(.36f,.61f)*r.Edge;
                var point = r.Road.A + r.Along * s + r.Side * (side * offset);
                if (RoadSurface.Protected(point) || RoadSurface.Precinct(point) ||
                    point.DistanceTo(Streets.Durbar) < 60 || point.DistanceTo(Streets.Stupa) < 82) continue;
                float angle = Pick(-.07f,.07f);
                var axis = new Vector2(r.Along.X,r.Along.Z).Rotated(angle);
                var centre = new Vector2(point.X,point.Z);
                if (channel == 2)
                {
                    float half = Pick(1.7f,4.4f);
                    var track = axis.Orthogonal() * .81f;
                    _marks.Add(new(centre-track,axis,.14f,half,2));
                    _marks.Add(new(centre+track,axis,.14f,half,2));
                }
                else
                {
                    float width = channel == 0 ? Pick(.39f,1.05f) : Pick(.16f,.46f);
                    _marks.Add(new(centre,axis,width,width*Pick(1.3f,3.8f),channel));
                }
            }
        }
    }

    internal void Stream(Vector3 eye, ShaderMaterial shader)
    {
        var position = new Vector2(eye.X,eye.Z);
        _near.Refresh(position,shader,_marks);
        _far.Refresh(position,shader,_marks);
    }

    private sealed class Layer(float size, string sampler, string origin)
    {
        private const int Resolution = 256;
        private readonly byte[] _pixels = new byte[Resolution*Resolution*3];
        private ImageTexture? _texture;
        private Vector2 _centre;

        internal void Refresh(Vector2 p, ShaderMaterial shader, List<Mark> marks)
        {
            var step = Vector2.One * (size * .25f);
            var centre = p.Snapped(step);
            if (_texture != null && centre == _centre) return;
            _centre = centre;
            var corner = centre - Vector2.One * (size * .5f);
            float scale = Resolution / size;
            Array.Clear(_pixels);
            foreach (var mark in marks)
            {
                var pixel = (mark.Centre - corner) * scale - Vector2.One * .5f;
                float radius = mark.Length * scale + 1;
                if (pixel.X < -radius || pixel.Y < -radius || pixel.X >= Resolution+radius || pixel.Y >= Resolution+radius) continue;
                int x0 = Math.Max(0,(int)(pixel.X-radius)), x1 = Math.Min(Resolution-1,(int)(pixel.X+radius));
                int y0 = Math.Max(0,(int)(pixel.Y-radius)), y1 = Math.Min(Resolution-1,(int)(pixel.Y+radius));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var d = (new Vector2(x,y)-pixel)/scale;
                        float u = d.Dot(mark.Axis)/mark.Length;
                        float v = d.Cross(mark.Axis)/Max(.68f/scale,mark.Width);
                        float weight = 1 - Mathf.SmoothStep(.15f,1,u*u+v*v);
                        int idx = (x+y*Resolution)*3 + mark.Channel;
                        _pixels[idx] = Math.Max(_pixels[idx], (byte)(weight*255));
                    }
            }
            using var image = Image.CreateFromData(Resolution,Resolution,false,Image.Format.Rgb8,_pixels);
            if (_texture == null)
            {
                _texture = ImageTexture.CreateFromImage(image);
                shader.SetShaderParameter(sampler,_texture);
            }
            else _texture.Update(image);
            shader.SetShaderParameter(origin,corner);
        }
    }
}
