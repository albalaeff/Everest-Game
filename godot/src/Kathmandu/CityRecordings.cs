using Godot;

namespace Everest.Kathmandu;

internal static class CityRecordings
{
    // Use Godot resources so all clips work identically in an exported PCK.
    // The .import file owns the loop flag. Never mutate a shared stream at play time.
    internal static AudioStream Load(string name) =>
        GD.Load<AudioStreamOggVorbis>($"res://sounds/city/{name}.ogg")
        ?? throw new System.InvalidOperationException($"Missing city recording: {name}");
}
