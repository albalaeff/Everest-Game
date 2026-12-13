using System;
using System.IO;
using Everest.Climbing;
using Everest.Content;
using Everest.Core.BaseCamp;
using Everest.Simulation;

namespace Everest.Interface;

/// <summary>
/// What Base Camp's screens show in their pictures (#489, `EVEREST_SCREENS` open=climber, base-pack or
/// gear-check): the real questions, guide, pack and checks from the core, with answers changed from
/// the typical client's to show every part (an older climber who trains less, has had altitude
/// sickness and has asthma), a fuller pack, and the headlamp checked. Nothing is kept.
/// </summary>
internal static class BaseCampSamples
{
    public static void Stage(string open, Screens screens, Climb? climb)
    {
        if (climb is null)
        {
            throw new InvalidOperationException("Base Camp's screens need the climb's mountain");
        }
        var nowhere = Path.Combine(Path.GetTempPath(), $"everest-sample-{Guid.NewGuid():N}.json");
        var flow = new BaseCampFlow(climb.Mountain, new KnowledgeBase(KnowledgeFiles.All), nowhere);
        flow.Climber.Step(NumberQuestion.Age, 12);
        flow.Climber.Step(NumberQuestion.Weight, 7);
        flow.Climber.Step(OneQuestion.Training, -2);
        flow.Climber.Toggle(SomeQuestion.Illness, "ams");
        flow.Climber.Toggle(SomeQuestion.Conditions, "asthma");
        screens.Push(new ClimberScreen(flow));
        if (open == "climber")
        {
            return;
        }
        flow.Pack.Set(PackItem.Water, 3);
        flow.Pack.Set(PackItem.Food, 4);
        flow.Pack.Set(PackItem.IceTool, 1);
        screens.Push(new BaseCampPackScreen(flow));
        if (open == "base-pack")
        {
            return;
        }
        flow.Check("lamp");
        screens.Push(new GearCheckScreen(flow));
    }
}
