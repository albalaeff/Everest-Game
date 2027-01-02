using System.Buffers.Binary;
using Xunit;

namespace Everest.Tests;

public class InstrumentFontTests
{
    [Fact]
    public void TheInstrumentGlassDoesNotLoadTheMenuFace()
    {
        var renderer = Repository.Text("godot/src/Devices/DeviceFace.cs");
        Assert.DoesNotContain("fonts/Inter.ttf", renderer, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("fonts/RobotoMono.ttf", renderer);
        Assert.Contains("fonts/Roboto.ttf", renderer);
    }

    [Theory]
    [InlineData("RobotoMono", "BASE БАЗА TX RX")]
    [InlineData("Roboto", "МАКС СРЕД км/ч м/ч Батарея Ёё Яя 0123456789:% −15 °C · … — MAX AVG km/h")]
    public void InstrumentGlassHasItsOwnEnglishAndRussianGlyphs(string family, string readings)
    {
        string path = $"godot/fonts/{family}";
        Assert.Contains("SIL OPEN FONT LICENSE", Repository.Text(path + "-OFL.txt"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("allow_system_fallback=false", Repository.Text(path + ".ttf.import"));
        var file = Repository.Bytes(path + ".ttf");
        foreach (char c in readings.Distinct())
            Assert.True(HasGlyph(file, c), $"{family} is missing U+{(int)c:X4}");
    }

    // These two TrueType files map the basic multilingual plane through a format 4 cmap.
    // Check the glyph index itself, as a declared Unicode range can contain holes.
    private static bool HasGlyph(byte[] file, char c)
    {
        int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at));
        int Offset(int at) => BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
        int directory = Enumerable.Range(0, U16(4)).Select(i => 12 + i * 16)
            .Single(at => file.AsSpan(at, 4).SequenceEqual("cmap"u8));
        int cmap = Offset(directory + 8);
        int map = Enumerable.Range(0, U16(cmap + 2)).Select(i => cmap + Offset(cmap + 8 + i * 8))
            .First(at => U16(at) == 4);
        int span = U16(map + 6);
        for (int end = map + 14; end < map + 14 + span; end += 2)
        {
            if (U16(end) < c) continue;
            int start = U16(end + span + 2);
            if (start > c) return false;
            int delta = U16(end + 2 * span + 2);
            int range = end + 3 * span + 2;
            int offset = U16(range);
            int id = offset == 0 ? c : U16(range + offset + 2 * (c - start));
            return id != 0 && ((id + delta) & 0xffff) != 0;
        }
        return false;
    }
}
