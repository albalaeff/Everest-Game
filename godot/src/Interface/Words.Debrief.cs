using System;
using Everest.Content;
using Everest.Core;

namespace Everest.Interface;

/// <summary>The debrief's words and the places' (#488): today's content/debrief.json, the camps'
/// names and the climb's hours in content/camps.json, and the route's parts as the devices name them
/// in content/devices.json, so both games say the same.</summary>
public sealed partial class Words
{
    private static readonly Lazy<(TextFile Debrief, TextFile Camps, TextFile Devices)> DebriefFiles = new(() => (
        TextFile.Parse(ContentFiles.Text("debrief.json")),
        TextFile.Parse(ContentFiles.Text("camps.json")),
        TextFile.Parse(ContentFiles.Text("devices.json"))));

    /// <summary>The debrief's lines, verdicts and the death's words (`content/debrief.json`).</summary>
    public Texts Debrief => DebriefFiles.Value.Debrief.In(Language);

    /// <summary>The camps' names, the arrival's words and the hours climbers take (`content/camps.json`).</summary>
    public Texts Camps => DebriefFiles.Value.Camps.In(Language);

    /// <summary>The devices' words, the route's parts among them (`content/devices.json`).</summary>
    public Texts Devices => DebriefFiles.Value.Devices.In(Language);
}
