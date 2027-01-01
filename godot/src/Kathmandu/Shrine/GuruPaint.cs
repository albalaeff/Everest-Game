using Godot;
using System;

namespace Everest.Kathmandu.Shrine;

// Original repeating colourwork for the patterned wood, sampled in metres.
// The capital, raking boards, frame and cornice under it are solid geometry.
internal static class GuruPaint
{
    internal static void Apply(StandardMaterial3D surface, bool red)
    {
        string source = red ? Wood.Replace("#164955", "#70212a").Replace("#108675", "#9a332f")
            .Replace("#2687a1", "#802128").Replace("#f3cf78", "#d68839").Replace("#f5e7bd", "#de9c53") : Wood;
        using var image = new Image();
        if (image.LoadSvgFromString(source) != Error.Ok) throw new InvalidOperationException("Painted woodwork");
        image.Convert(Image.Format.Rgba8);
        int size = image.GetWidth();
        byte[] data = image.GetData(), pixels = new byte[size * size * 3];
        float Height(int x, int y)
        {
            int k = 4 * (((y + size) % size) * size + (x + size) % size);
            return (data[k] * .5f + data[k + 1] * .36f + data[k + 2] * .14f) / 255;
        }
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = (y * size + x) * 3;
                var normal = new Vector3(Height(x - 2, y) - Height(x + 2, y), Height(x, y - 2) - Height(x, y + 2), 1.2f).Normalized();
                pixels[i] = (byte)(127.5f * (1 + normal.X));
                pixels[i + 1] = (byte)(127.5f * (1 + normal.Y));
                pixels[i + 2] = (byte)(127.5f * (1 + normal.Z));
            }
        using var relief = Image.CreateFromData(size, size, false, Image.Format.Rgb8, pixels);
        relief.GenerateMipmaps(true);
        image.GenerateMipmaps();
        surface.NormalEnabled = true;
        surface.NormalTexture = ImageTexture.CreateFromImage(relief);
        surface.NormalScale = .65f;
        surface.AlbedoTexture = ImageTexture.CreateFromImage(image);
        surface.Uv1Triplanar = surface.Uv1WorldTriplanar = true;
        surface.Uv1Scale = Vector3.One * (red ? 1.85f : 1.11f);
        surface.Roughness = .49f;
        surface.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
    }

    private const string Wood = """
        <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="512" height="512" viewBox="0 0 256 256">
          <defs>
            <g id="lotus" stroke="#521e26" stroke-width="1.6">
              <path fill="#f3cf78" d="M0 4Q-32 -22 0 -44Q32 -22 0 4"/>
              <path fill="#d4432d" d="M0 -1Q-21 -21 0 -39Q21 -21 0 -1"/>
              <path fill="#f28b44" d="M0 -5Q-11 -19 0 -33Q11 -19 0 -5"/>
              <path fill="#f5e7bd" d="M0 -8Q-6 -16 0 -27Q6 -16 0 -8"/>
            </g>
            <g id="bloom">
              <use xlink:href="#lotus"/><use xlink:href="#lotus" transform="rotate(45)"/>
              <use xlink:href="#lotus" transform="rotate(90)"/><use xlink:href="#lotus" transform="rotate(135)"/>
              <use xlink:href="#lotus" transform="rotate(180)"/><use xlink:href="#lotus" transform="rotate(225)"/>
              <use xlink:href="#lotus" transform="rotate(270)"/><use xlink:href="#lotus" transform="rotate(315)"/>
              <circle r="15" fill="#2687a1" stroke="#f3cf78" stroke-width="2"/>
              <circle r="9" fill="#9c2928" stroke="#3b1920" stroke-width="2"/><circle r="5" fill="#f3cf78"/>
            </g>
            <g id="scroll" stroke="#f3cf78" stroke-width="2.4">
              <path d="M9 9Q-23 48 -76 38Q-102 34 -99 11Q-85 24 -65 15Q-35 5 -26 17Q-41 -24 -78 -17Q-99 -13 -100 -40Q-88 -30 -63 -34Q-17 -43 9 9" fill="#108675"/>
              <path d="M-8 13Q-34 42 -77 26M-2 4Q-28 -35 -68 -25" fill="none"/>
              <path d="M-32 25C-87 2 -105 86 -48 90C-13 90 -13 49 -39 51C-55 51 -50 70 -40 66" fill="none" stroke-width="4"/>
              <path d="M-36 78Q-52 103 -80 81Q-95 62 -78 51Q-81 77 -36 78" fill="#2687a1"/>
            </g>
            <g id="field">
              <use xlink:href="#scroll"/><use xlink:href="#scroll" transform="rotate(90)"/>
              <use xlink:href="#scroll" transform="rotate(180)"/><use xlink:href="#scroll" transform="rotate(270)"/>
              <use xlink:href="#bloom"/>
            </g>
          </defs>
          <rect width="256" height="256" fill="#164955"/>
          <use xlink:href="#field" transform="translate(128 128)"/>
          <use xlink:href="#bloom"/><use xlink:href="#bloom" x="256"/><use xlink:href="#bloom" y="256"/><use xlink:href="#bloom" x="256" y="256"/>
          <use xlink:href="#bloom" transform="translate(128 0) scale(.53)"/><use xlink:href="#bloom" transform="translate(128 256) scale(.53)"/>
          <use xlink:href="#bloom" transform="translate(0 128) scale(.53)"/><use xlink:href="#bloom" transform="translate(256 128) scale(.53)"/>
        </svg>
        """;
}
