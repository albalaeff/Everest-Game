using System;
using Everest.Climbing;
using Everest.Content;
using Everest.Core.BaseCamp;
using Everest.Simulation;

namespace Everest.Interface;

/// <summary>
/// The climber and pack samples for EVEREST_SCREENS open=climber or base-pack (#489).
/// They show an older climber with a fuller pack, independent of the last climb.
/// </summary>
internal static class BaseCampSamples
{
    public static void Stage(string open, Screens screens, Climb? climb)
    {
        if (climb is null)
        {
            throw new InvalidOperationException("Base Camp's screens need the climb's mountain");
        }
        var flow = new BaseCampFlow(climb.Mountain, new KnowledgeBase(KnowledgeFiles.All));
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
    }
}
