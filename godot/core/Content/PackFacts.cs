using Everest.Simulation;

namespace Everest.Content;

/// <summary>
/// The packs' numbers, from the knowledge base (content/facts/gear.json): what a jumar, a second
/// ice tool, a litre of water, a bar of food and a bottle of oxygen weigh, the most of each a
/// climber carries, how much a drink takes and the energy in a bar; and what the kits a rescue
/// takes weigh (#241), a first-aid kit and a rescue kit. A climber carries one jumar, one second
/// tool, the first being the ice axe everyone has, and one kit of each kind.
/// </summary>
public sealed class PackFacts
{
    public PackFacts(KnowledgeBase knowledge)
    {
        double Number(string name) => knowledge.Number($"gear.{name}");
        Numbers = new PackNumbers(
            Weights: new Dictionary<PackItem, double>
            {
                [PackItem.Jumar] = Number("jumar-weight"),
                [PackItem.IceTool] = Number("ice-tool-weight"),
                [PackItem.Water] = Number("water-weight"),
                [PackItem.Food] = Number("food-bar-weight"),
                [PackItem.Oxygen] = knowledge.Number("oxygen.bottle-weight"),
                [PackItem.FirstAid] = Number("first-aid-kit-weight"),
                [PackItem.RescueKit] = Number("rescue-kit-weight"),
            },
            Most: new Dictionary<PackItem, double>
            {
                [PackItem.Jumar] = 1,
                [PackItem.IceTool] = 1,
                [PackItem.Water] = Number("most-water"),
                [PackItem.Food] = Number("most-food"),
                [PackItem.Oxygen] = Number("most-oxygen"),
                [PackItem.FirstAid] = 1,
                [PackItem.RescueKit] = 1,
            },
            Sip: Number("drink"),
            Bar: Number("food-bar-energy"));
    }

    public PackNumbers Numbers { get; }
}
