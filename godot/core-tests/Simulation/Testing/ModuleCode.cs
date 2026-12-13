using System.Text.RegularExpressions;

namespace Everest.Simulation.Testing;

/// <summary>
/// A module's own code, every file of its folder under <c>godot/core/</c>, without its comments:
/// what the purity tests hold to the rules for the code that runs inside the simulation's step
/// (docs/conventions/simulation-core.md → The same result everywhere), as today's
/// <c>module-code.ts</c> does. It isn't game code: only tests use it.
/// </summary>
public sealed partial class ModuleCode
{
    /// <summary>What the language and its library offer, and the code of the step may not use.
    /// The library itself has no Godot in it, so the compiler keeps the engine out.</summary>
    public static readonly IReadOnlyList<(string What, Regex Pattern)> Forbidden =
    [
        ("chance from the language", new(@"\bnew\s+Random\b|\bRandom\.Shared\b|\bRandomNumberGenerator\b|\bGuid\.NewGuid\b")),
        ("the wall clock", new(@"\bDateTime\b|\bDateTimeOffset\b|\bStopwatch\b|\bEnvironment\.TickCount|\bTimeProvider\b|\bDateOnly\b|\bTimeOnly\b")),
        ("maths whose last digits differ between machines",
            new(@"\b(?:Math|MathF|double|float)\.(?:Pow|Exp|Exp2|Exp10|ExpM1|Log|Log2|Log10|LogP1|Sin|Cos|Tan|SinCos|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|Asinh|Acosh|Atanh|Cbrt|Hypot|RootN|ScaleB|ILogB|FusedMultiplyAdd|ReciprocalEstimate|ReciprocalSqrtEstimate|SinPi|CosPi|TanPi)\b")),
        ("C#'s own rounding, where JavaScript's Math.round and Math.sign are meant (JsMath)", new(@"\bMath\.Round\b|\bMath\.Sign\b|\bMidpointRounding\b")),
        ("single-precision numbers, which round otherwise", new(@"\bfloat\b|\bMathF\b|\bHalf\b")),
        ("text handling that differs by machine", new(@"\bCurrentCulture\b|\bCurrentUICulture\b|\bstring\.Compare\(|\.ToLower\(\)|\.ToUpper\(\)")),
        ("sorts that aren't stable, as JavaScript's is (OrderBy)", new(@"\.Sort\(|\bArray\.Sort\b")),
        ("work in parallel, whose order isn't the rules'", new(@"\bParallel\.|\.AsParallel\(|\bTask\.Run\b|\bThreadPool\b")),
    ];

    private readonly string _folder;

    /// <summary>The code of <paramref name="module"/>, a folder of <c>godot/core/</c>.</summary>
    public ModuleCode(string module)
    {
        _folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../core", module));
        Files = [.. Directory.EnumerateFiles(_folder, "*.cs", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(_folder, file).Replace('\\', '/'), WithoutComments(File.ReadAllText(file))))];
    }

    /// <summary>Each file, by its path in the module, with its code stripped of comments.</summary>
    public IReadOnlyList<(string File, string Code)> Files { get; }

    /// <summary>The files whose code <paramref name="pattern"/> finds something in.</summary>
    public IReadOnlyList<string> Using(Regex pattern) => [.. Files.Where(file => pattern.IsMatch(file.Code)).Select(file => file.File)];

    /// <summary>Each use of one of <paramref name="modules"/>, the game's own namespaces above
    /// this one, or of the engine.</summary>
    public IReadOnlyList<string> Reaching(params string[] modules)
    {
        var above = new Regex($@"\b(?:{string.Join("|", modules.Select(Regex.Escape))}|Godot)\b");
        return [.. Files.SelectMany(file => above.Matches(file.Code).Select(found => $"{file.File}: {found.Value}"))];
    }

    private static string WithoutComments(string code) => LineComment().Replace(BlockComment().Replace(code, ""), "");

    [GeneratedRegex(@"/\*[\s\S]*?\*/")]
    private static partial Regex BlockComment();

    [GeneratedRegex(@"//.*$", RegexOptions.Multiline)]
    private static partial Regex LineComment();
}
