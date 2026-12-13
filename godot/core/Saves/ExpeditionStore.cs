using Everest.Simulation;

namespace Everest.Saves;

/// <summary>Where the game keeps the solo expedition between sessions (docs/conventions.md →
/// Modules: Saves): files in a folder the game hands it, or a test's memory.</summary>
public interface IExpeditionStore
{
    /// <summary>The expedition saved last, or null for none.</summary>
    ExpeditionSave? Load();

    /// <summary>Keeps <paramref name="save"/> in place of the one before: a climb started over
    /// overwrites the old.</summary>
    void Store(ExpeditionSave save);
}
