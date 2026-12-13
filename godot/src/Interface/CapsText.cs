using System.Text.RegularExpressions;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A sentence with keys in it (#406), as content/'s coach writes them: "{R} Clip the carabiner to the
/// next rope", each {key} drawn on its cap among the words, the words wrapping as a paragraph does.
/// </summary>
public sealed partial class CapsText : HFlowContainer
{
    private static readonly Regex Keys = new(@"\{([^}]+)\}");

    public CapsText(string words, string look, bool now = false)
    {
        ThemeTypeVariation = GameTheme.Flow;
        MouseFilter = MouseFilterEnum.Ignore;
        var at = 0;
        foreach (Match key in Keys.Matches(words))
        {
            Words(words[at..key.Index], look);
            AddChild(KeyCaps.Cap(key.Groups[1].Value, now: now));
            at = key.Index + key.Length;
        }
        Words(words[at..], look);
    }

    private void Words(string words, string look)
    {
        foreach (var word in words.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
        {
            AddChild(new Label { Text = word, ThemeTypeVariation = look, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter });
        }
    }
}
