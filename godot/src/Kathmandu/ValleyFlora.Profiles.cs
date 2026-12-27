using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class ValleyFlora
{
    // Two orthogonal projections of each skeleton share a mipmapped atlas.
    // One MultiMesh still covers a whole distant stand, including mixed woods.
    private sealed class Profiles
    {
        private const int Tile = 128, Width = Tile * 8, Height = Tile * 4;
        private readonly byte[] _pixels = new byte[Width * Height * 4];
        private readonly Random _random = new(2026);

        private static Vector2 Project(Vector3 p, int plane) =>
            new(Tile * (.5f + (plane == 0 ? p.X : p.Z) / 2.28f), Tile * (p.Y + .04f) / 1.19f);

        private void Dot(int tile, int x, int y, Color c)
        {
            if (x < 2 || y < 1 || x >= Tile - 2 || y >= Tile - 2) return;
            int index = 4 * ((y + tile / 8 * Tile) * Width + x + tile % 8 * Tile);
            _pixels[index] = (byte)c.R8;
            _pixels[index + 1] = (byte)c.G8;
            _pixels[index + 2] = (byte)c.B8;
            _pixels[index + 3] = 255;
        }

        internal void Wood(int model, Vector3 a, Vector3 b, float thick, float thin, Color wood)
        {
            for (int j = 0; j < 2; j++)
            {
                var p = Project(a,j);
                var q = Project(b,j);
                int steps = 1 + (int)(p.DistanceTo(q) * 1.5f);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    var point = p.Lerp(q,t);
                    int r = (int)(float.Lerp(thick,thin,t) * Tile / 2.28f);
                    for (int y = -r; y <= r; y++)
                        for (int x = -r; x <= r; x++)
                            Dot(model * 2 + j, (int)point.X + x, (int)point.Y + y, wood * .77f);
                }
            }
        }

        internal void Spray(int model, Vector3 a, Vector3 b, Vector3 span, Color green)
        {
            // Project tufts along the actual shoot, breaking the outline into leaflets.
            for (int i = 0; i < 64; i++)
            {
                float t = _random.NextSingle();
                var p = a.Lerp(b,t) + span * ((2 * _random.NextSingle() - 1) * Sin(.24f + 2.76f * t));
                var pigment = green * (.52f + .27f * t + _random.NextSingle() * .41f);
                for (int j = 0; j < 2; j++)
                {
                    var q = Project(p,j);
                    int x = (int)q.X, y = (int)q.Y;
                    Dot(model * 2 + j,x,y,pigment);
                    Dot(model * 2 + j,x+1,y,pigment);
                    Dot(model * 2 + j,x,y+1,pigment);
                }
            }
        }

        internal ImageTexture Texture()
        {
            using var image = Image.CreateFromData(Width, Height, false, Image.Format.Rgba8, _pixels);
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        }
    }
}
