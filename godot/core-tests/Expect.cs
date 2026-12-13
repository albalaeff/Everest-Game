using System.Text.Json;
using Everest.Simulation;
using Xunit;
using Xunit.Sdk;

namespace Everest;

/// <summary>
/// What vitest's <c>expect</c> does that xunit's <see cref="Assert"/> doesn't by itself, so the
/// ported tests say what today's do: <c>toBeCloseTo</c>, and <c>toEqual</c> of plain data.
/// </summary>
public static class Expect
{
    /// <summary>vitest's <c>toBeCloseTo(expected, digits)</c>: within half of 10^−digits.</summary>
    public static void Close(double expected, double actual, int digits = 2)
    {
        if (double.IsInfinity(expected) && expected == actual)
        {
            return;
        }
        var within = Math.Pow(10, -digits) / 2;
        if (!(Math.Abs(expected - actual) < within))
        {
            throw new XunitException($"Expected {actual:R} to be within {within:R} of {expected:R}");
        }
    }

    /// <summary>vitest's <c>toEqual</c> of plain data: the same JSON, whatever the order of an
    /// object's keys.</summary>
    public static void SameJson<T>(T expected, T actual)
    {
        var (want, got) = (JsonState.From(expected), JsonState.From(actual));
        if (!JsonElement.DeepEquals(want, got))
        {
            throw new XunitException($"Expected {got.GetRawText()}\nto be the same as {want.GetRawText()}");
        }
    }

    /// <summary>vitest's <c>toThrow(text)</c>: it throws, and its message says <paramref name="text"/>.</summary>
    public static void Throws<TException>(Action act, string? text = null) where TException : Exception
    {
        var thrown = Assert.ThrowsAny<TException>(act);
        if (text is not null)
        {
            Assert.Contains(text, thrown.Message, StringComparison.Ordinal);
        }
    }
}
