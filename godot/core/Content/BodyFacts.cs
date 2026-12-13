using Everest.Simulation;

namespace Everest.Content;

/// <summary>
/// The body's numbers, from the knowledge base (docs/conventions/body.md → Numbers): the SpO2
/// measured at each place of the route, at the route's altitude for it; what a litre of oxygen
/// buys; the capacity the altitude leaves; the paces; and what fatigue, rest, water, food and sleep
/// do.
/// </summary>
public sealed class BodyFacts
{
    /// <summary>The places of the route SpO2 was measured at, from the foot up, after sea level.</summary>
    private static readonly IReadOnlyList<string> Places = ["base-camp", "camp-2", "south-col", "balcony"];

    /// <summary>The pace the others are measured against.</summary>
    private static readonly PaceNumbers Steady = new(Speed: 1, Effort: 1, Footing: 1);

    private readonly KnowledgeBase _knowledge;

    public BodyFacts(KnowledgeBase knowledge)
    {
        _knowledge = knowledge;
        double Number(string id) => knowledge.Number(id);
        var places = Places.Select(place => new CurvePoint(Number($"route.{place}-altitude"), Number($"body.saturation-{place}")));
        Numbers = new BodyNumbers(
            Saturation: [new CurvePoint(0, Number("body.saturation-sea-level")), .. places],
            OxygenGain: new OxygenGain(
                Moving: Number("body.oxygen-gain-climbing"),
                Resting: Number("body.oxygen-gain-resting")),
            Capacity: new CapacityDecline(
                Onset: Number("body.vo2max-decline-onset"),
                Decline: Number("body.capacity-decline")),
            Paces: new Dictionary<Gait, PaceNumbers>
            {
                [Gait.RestStep] = new(
                    Speed: Number("body.rest-step-speed"),
                    Effort: Number("body.rest-step-effort"),
                    Footing: Number("body.rest-step-footing")),
                [Gait.Steady] = Steady,
                [Gait.Faster] = new(
                    Speed: Number("body.faster-speed"),
                    Effort: Number("body.faster-effort"),
                    Footing: Number("body.faster-footing")),
            },
            Endurance: Number("body.steady-endurance"),
            Recovery: Number("body.recovery-hours"),
            DeathZone: Number("medicine.death-zone"),
            Tired: Number("body.tired"),
            ProfoundlyTired: Number("body.profoundly-tired"),
            Footing: new TiredFooting(
                Tired: Number("body.tired-footing"),
                ProfoundlyTired: Number("body.profoundly-tired-footing")),
            Water: new WaterNumbers(
                Loss: Number("body.water-loss"),
                Threshold: Number("body.dehydration-threshold"),
                Cost: Number("body.dehydration-cost")),
            Food: new FoodNumbers(
                Expenditure: Number("body.energy-expenditure"),
                HungryAfter: Number("body.hungry-after"),
                Cost: Number("body.hunger-cost")),
            Sleep: new SleepNumbers(
                SleepyAfter: Number("body.sleepy-after"),
                Cost: Number("body.sleep-loss-cost"),
                Restores: Number("body.sleep-restores")));
    }

    public BodyNumbers Numbers { get; }

    /// <summary>The oxygen's numbers: a bottle's litres and pressure, the fewest bottles a climb
    /// takes, and the regulator's highest flow.</summary>
    public OxygenNumbers OxygenNumbers() =>
        new(
            BottleLitres: _knowledge.Number("oxygen.bottle-litres"),
            BottlePressure: _knowledge.Number("oxygen.bottle-pressure"),
            Bottles: _knowledge.Range("oxygen.bottles-per-climb").Min,
            MaximumFlow: _knowledge.Number("oxygen.regulator-maximum"));
}
