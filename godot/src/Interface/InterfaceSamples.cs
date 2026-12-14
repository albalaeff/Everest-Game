using System.Collections.Generic;
using System.Linq;
using Everest.Climbing;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Simulation;
using Everest.Walking;
using Godot;

namespace Everest.Interface;

/// <summary>
/// What the climb's screen and its sheets show in their pictures (#406, `EVEREST_SCREENS`
/// open=hud, hud-rope, pack, body or god) until the game's own climb runs in Godot and fills them:
/// today's words from content/, with a climb's numbers made up to show every part; and the tent's
/// sheet (#487) in each of its states, from the core's own views made up: open=tent (Base Camp, in
/// the evening), tent-cooking (Camp 1, a meal on the stove), tent-lacking (Camp 1, the gas and the
/// meals gone, frostnip) or tent-asleep.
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
                // Pemba's words beside a sheet: under the middle of what it leaves of the mountain.
                hud.Say(words.Sherpa.Say("name"), words.Sherpa.Say("safe.2"));
                break;
            case "tent":
            case "tent-cooking":
            case "tent-lacking":
            case "tent-asleep":
                walk.ShowKeys(false);
                var facts = new TentFacts(new KnowledgeBase(KnowledgeFiles.All));
                hud.Show(new TentSheet(facts, Tent(open, facts)));
                break;
            case "god":
                walk.ShowKeys(false);
                if (walk.GetNodeOrNull<Climb>("../Climb") is { } climb)
                {
                    // The real route, its places, and where the climb has the player and Pemba (#485).
                    var route = new GodPowers(climb, walk.GetNode<Walker>("../Walker"), walk.GetNode<World.Daylight>("../Daylight")).Route;
                    hud.Show(new GodSheet(new SampleGodPowers(route, climb.God.Where), GodPlaceKind.Ladder));
                }
                break;
        }
    }

    /// <summary>The tent as the core would have it, in each of the states its sheet shows.</summary>
    public static TentState Tent(string open, TentFacts facts)
    {
        var able = Tents.Chores.ToDictionary(chore => chore, _ => (Lack?)null);
        var hour = 3600.0;
        return open switch
        {
            "tent-cooking" => new TentState(
                new TentView("camp-1", 0, Chore.Cook, 0.35, facts.Numbers.Meal.Seconds, facts.Canister * 1.4, 4, false, new Dictionary<Chore, Lack?>(able) { [Chore.Guitar] = Lack.Guitar }, null),
                new Simulation.BodyView(Tiredness.Tired, [Symptom.Hungry, Symptom.OutOfBreath], 86, Gait.Steady),
                18 * hour + 10 * 60, 1.2, 2, 2, 1),
            "tent-lacking" => new TentState(
                new TentView("camp-1", 0, null, 0, 0, 0, 0, false, new Dictionary<Chore, Lack?>(able) { [Chore.Melt] = Lack.Gas, [Chore.Cook] = Lack.Gas, [Chore.Guitar] = Lack.Guitar }, null),
                new Simulation.BodyView(Tiredness.ProfoundlyTired, [Symptom.Thirsty, Symptom.Cold, Symptom.Frostnip], 79, Gait.Steady),
                20 * hour + 45 * 60, 0.2, 2, 0, 0),
            "tent-asleep" => new TentState(
                new TentView("camp-1", 0, Chore.Sleep, 0, 0, facts.Canister * 0.6, 3, false, new Dictionary<Chore, Lack?>(able) { [Chore.Guitar] = Lack.Guitar }, null),
                new Simulation.BodyView(Tiredness.Tired, [Symptom.Sleepy], 88, Gait.Steady),
                23 * hour + 30 * 60, 2, 2, 3, 1),
            _ => new TentState(
                new TentView("base-camp", 0, null, 0, 0, null, null, true, able, new SleepTime(0, 7 * hour + 20 * 60)),
                new Simulation.BodyView(Tiredness.Tired, [Symptom.Thirsty], 92, Gait.Steady),
                19 * hour + 40 * 60, 1.5, 2, 3, 0),
        };
    }

    /// <summary>The pack at Base Camp, its store beside it, to show every part.</summary>
    public static PackView Pack(Words words)
    {
        var plenty = words.Pack.Say("store-endless");
        return new(
            words.Pack.Say("where.camp", ("camp", words.Pack.Say("camp.base-camp"))),
            [
                new PackRow("jumar", 1, false, plenty, true, false),
                new PackRow("ice-tool", 1, false, plenty, true, false),
                new PackRow("water", 1.5, true, plenty, true, true),
                new PackRow("food", 2, true, plenty, true, true),
                new PackRow("oxygen", 0, false, plenty, false, true),
                new PackRow("first-aid", 1, false, plenty, true, false),
                new PackRow("rescue-kit", 0, false, plenty, false, true),
            ],
            ClimbViews.Worn,
            4.9,
            12.6);
    }

    /// <summary>A coach's step without its key, for the key's own cap beside it.</summary>
    private static string Strip(string step) => System.Text.RegularExpressions.Regex.Replace(step, @"^\{[^}]+\}\s*", "");
}
