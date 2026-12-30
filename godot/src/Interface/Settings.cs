using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// What the player chose in the settings (#406), kept between games in `user://settings.cfg`: the
/// language, FPS counter, window mode and picture settings.
/// Until the player chooses, nothing is kept, and the game speaks the computer's language, fills
/// the screen and draws the picture at its best (<see cref="GraphicsChoices"/>' High).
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

    public bool ShowFps
    {
        get => _file.GetValue("interface", "show_fps", false).AsBool();
        set => Keep("interface", "show_fps", value);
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

    /// <summary>The picture's settings the player chose, row by row; High for any row they haven't.</summary>
    public Graphics Graphics
    {
        get
        {
            var kept = new System.Collections.Generic.Dictionary<string, string>();
            if (_file.HasSection("graphics"))
            {
                foreach (var key in _file.GetSectionKeys("graphics"))
                {
                    kept[key] = _file.GetValue("graphics", key).AsString();
                }
            }
            return GraphicsChoices.Kept(kept);
        }
        set
        {
            foreach (var (row, choice) in GraphicsChoices.Keep(value))
            {
                _file.SetValue("graphics", row, choice);
            }
            Save();
        }
    }

    private void Keep(string section, string key, Variant value)
    {
        _file.SetValue(section, key, value);
        Save();
    }

    private void Save()
    {
        var error = _file.Save(File);
        if (error != Error.Ok)
        {
            GD.PushWarning($"Everest: the settings weren't kept ({error})");
        }
    }
}
