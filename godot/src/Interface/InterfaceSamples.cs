using Everest.Walking;
using Godot;

namespace Everest.Interface;

/// <summary>
/// What the climb's screen and its sheets show in their pictures (#406, `EVEREST_SCREENS`
/// open=hud, hud-rope, pack or body) until the game's own climb runs in Godot and fills them:
/// today's words from content/, with a climb's numbers made up to show every part.
/// </summary>
internal static class InterfaceSamples
{
    public static void Stage(string open, WalkHud walk, Words words)
    {
        var hud = walk.Hud;
        walk.Staged = true;
        switch (open)
        {
            case "hud":
                walk.Sun = new SunOnIce(2.17, false);
                walk.Oxygen = new OxygenReading(2, 0.7);
                hud.Say(words.Sherpa.Say("name"), words.Sherpa.Say("set-off.2", ("time", "06:24")));
                break;
            case "hud-rope":
                walk.Sun = new SunOnIce(0.66, true);
                walk.ShowKeys(false);
                walk.Now = [new KeyPrompt("E", Strip(words.Coach.Say("step.jumar-on.pc")), true)];
                hud.Coach(new CoachView(
                    words.Hud.Say("coach.fixed-rope"),
                    words.Coach.Say("clip.pc"),
                    [new CoachStep(words.Coach.Say("step.carabiner-on.pc"), true), new CoachStep(words.Coach.Say("step.jumar-on.pc"), false)]));
                var size = hud.GetViewportRect().Size;
                hud.Mark(new MarkView(new Vector2(size.X * 0.56f, size.Y * 0.47f), words.Coach.Say("mark.anchor")));
                break;
            case "pack":
                walk.ShowKeys(false);
                hud.Show(new PackSheet(Pack(words)));
                break;
            case "body":
                walk.ShowKeys(false);
                walk.Sun = new SunOnIce(2.17, false);
                hud.Show(new BodySheet(new BodyView("tired", ["out-of-breath", "thirsty", "numb-fingers"], 84, "steady")));
                break;
        }
    }

    public static PackView Pack(Words words) => new(
        words.Pack.Say("where.route"),
        [
            new PackRow("jumar", 1, false),
            new PackRow("ice-tool", 1, false),
            new PackRow("water", 1.5, true),
            new PackRow("food", 2, true),
            new PackRow("oxygen", 0, false),
            new PackRow("first-aid", 1, false),
            new PackRow("rescue-kit", 0, false),
        ],
        ["ice-axe", "crampons", "harness", "helmet", "headlamp"],
        4.9,
        12.6);

    /// <summary>A coach's step without its key, for the key's own cap beside it.</summary>
    private static string Strip(string step) => System.Text.RegularExpressions.Regex.Replace(step, @"^\{[^}]+\}\s*", "");
}
