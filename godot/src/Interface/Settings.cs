using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// What the player chose in the settings (#406), kept between games in `user://settings.cfg`: the
/// language, and whether the game fills the screen or runs in a window. Until the player chooses,
/// nothing is kept, and the game speaks the computer's language and fills the screen.
/// </summary>
public sealed class Settings
{
    private const string File = "user://settings.cfg";
    private readonly ConfigFile _file = new();

    private Settings()
    {
    }

    public static Settings Load()
    {
        var settings = new Settings();
        // No file yet is no choices yet.
        settings._file.Load(File);
        return settings;
    }

    /// <summary>The language the player chose, or null while they haven't.</summary>
    public Language? Language
    {
        get => Core.Language.Of(_file.GetValue("interface", "language", "").AsString());
        set => Keep("interface", "language", value?.Code ?? "");
    }

    /// <summary>Whether the player chose to fill the screen, or null while they haven't.</summary>
    public bool? Fullscreen
    {
        get => _file.HasSectionKey("screen", "fullscreen") ? _file.GetValue("screen", "fullscreen").AsBool() : null;
        set
        {
            if (value is bool fullscreen)
            {
                Keep("screen", "fullscreen", fullscreen);
            }
        }
    }

    private void Keep(string section, string key, Variant value)
    {
        _file.SetValue(section, key, value);
        var error = _file.Save(File);
        if (error != Error.Ok)
        {
            GD.PushWarning($"Everest: the settings weren't kept ({error})");
        }
    }
}
