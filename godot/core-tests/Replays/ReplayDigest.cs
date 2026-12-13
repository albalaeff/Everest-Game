using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Everest.Replays;

/// <summary>
/// A digest of plain data, the same as today's game takes of a rule's state after a step
/// (<c>src/content/testing/replay-digest.ts</c>, #399), so that the two games' states can be held
/// to each other in eight hex digits: FNV-1a, 32 bits, over the data as JSON has it, an object's
/// keys in order, a number by its 64 bits, little end first. Nought is nought, whatever its sign.
/// </summary>
public static class ReplayDigest
{
    private const uint Offset = 0x811c9dc5;
    private const uint Prime = 0x01000193;

    /// <summary>Ends a string or a key: no byte of UTF-8 is 0xff.</summary>
    private const byte EndOfText = 0xff;

    /// <summary>The digest of <paramref name="value"/>, in eight hex digits.</summary>
    public static string Of(JsonElement value)
    {
        var digest = new Digest();
        digest.Value(value);
        return digest.Hash.ToString("x8", CultureInfo.InvariantCulture);
    }

    /// <summary>What each kind of value starts with, so that no two kinds read alike.</summary>
    private enum Tag : byte
    {
        Null = 0,
        False = 1,
        True = 2,
        Number = 3,
        String = 4,
        Array = 5,
        Object = 6,
        End = 7,
        NaN = 8,
    }

    private sealed class Digest
    {
        public uint Hash { get; private set; } = Offset;

        public void Value(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.Null:
                    Byte((byte)Tag.Null);
                    break;
                case JsonValueKind.False:
                    Byte((byte)Tag.False);
                    break;
                case JsonValueKind.True:
                    Byte((byte)Tag.True);
                    break;
                case JsonValueKind.Number:
                    Number(value.GetDouble());
                    break;
                case JsonValueKind.String:
                    Byte((byte)Tag.String);
                    Text(value.GetString()!);
                    break;
                case JsonValueKind.Array:
                    Byte((byte)Tag.Array);
                    foreach (var item in value.EnumerateArray())
                    {
                        Value(item);
                    }
                    Byte((byte)Tag.End);
                    break;
                case JsonValueKind.Object:
                    Byte((byte)Tag.Object);
                    foreach (var property in value.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
                    {
                        Text(property.Name);
                        Value(property.Value);
                    }
                    Byte((byte)Tag.End);
                    break;
                default:
                    throw new ArgumentException($"Plain data holds no {value.ValueKind}");
            }
        }

        private void Number(double value)
        {
            if (double.IsNaN(value))
            {
                Byte((byte)Tag.NaN);
                return;
            }
            Byte((byte)Tag.Number);
            Span<byte> bits = stackalloc byte[8];
            BinaryPrimitives.WriteDoubleLittleEndian(bits, value == 0 ? 0 : value);
            foreach (var bit in bits)
            {
                Byte(bit);
            }
        }

        private void Text(string text)
        {
            foreach (var bit in Encoding.UTF8.GetBytes(text))
            {
                Byte(bit);
            }
            Byte(EndOfText);
        }

        private void Byte(byte bit) => Hash = unchecked((Hash ^ bit) * Prime);
    }
}
