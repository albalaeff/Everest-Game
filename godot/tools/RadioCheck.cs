using System.Linq;
using Everest.Simulation;

namespace Everest.Devices;

// Opt-in, read-only observations for check-radio.gd. DeviceCaptions draws this talk without Labels.
public sealed partial class HeldDevices
{
    private RadioFace RadioForCheck => (RadioFace)_faces[HandDevice.Radio];

    public string PickedPhrase => RadioForCheck.Talk!.Phrase;

    public string RadioStatus => RadioForCheck.Talk!.Air.ToString();

    public string[] RadioLines => RadioForCheck.Talk!.Lines.Select(line => $"{line.Who}: {line.Words}").ToArray();

    public bool HeardRadioChecks(int count)
    {
        var calls = _readings!.Calls;
        return calls.Count == count && calls.All(call => call is { Channel: RadioChannel.BaseCamp, Phrase: "radio-check", Heard: true });
    }

    public bool InsideBaseCamp => _climb is { } climb && climb.Mountain.Route.Camps.Any(camp =>
        camp.Id == "base-camp" && climb.Along >= camp.From && climb.Along <= camp.To);
}
