using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // What the sounds round the stupa are written apart as. All others go with "Rest".
    private static readonly string[] Layers = ["Wheel", "Palm", "Great", "Bell", "Flags", "Cloth", "Talk", "Steps", "Murmur", "Puja", "Coo", "Rest"];

    // For ShootBazaar: "name:=Hear:x,h,z:x,h,z:seconds[:push]" walks the ears from one place to another with nothing drawn, and
    // writes what is heard as name.wav, and each layer of it as name-Layer.wav. With push the nearest prayer wheel is set
    // going first. Run it with --write-movie x.avi --fixed-fps 60, so that the sound keeps step with the city.
    private async Task Hear(Camera3D view, string name, float[] from, float[] to, float seconds, bool push, int settle)
    {
        GetViewport().Disable3D = true;
        view.MakeCurrent();
        Vector3 Spot(float[] p)
        {
            var at = Streets.Ason + Streets.P(p[0], p[2]);
            return at with { Y = _valley.Grade.Height(at) + p[1] };
        }
        Vector3 begin = Spot(from), end = Spot(to);
        async Task Stand(Vector3 at)
        {
            view.Position = at;
            view.LookAt(Streets.Stupa + Vector3.Up * 14);
            var stand = at + view.Basis.Z with { Y = 0 } * .9f;
            _feet.Position = Streets.P(stand.X, stand.Z) + Vector3.Up * _valley.Grade.Height(stand);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        for (int i = 0; i < settle; i++) await Stand(begin);

        var takes = new Dictionary<string, AudioEffectRecord> { ["Master"] = Recorder("Master") };
        foreach (string layer in Layers) takes[layer] = Recorder(layer);
        foreach (var voice in FindChildren("*", nameof(AudioStreamPlayer3D), true, false).Cast<AudioStreamPlayer3D>())
            voice.Bus = Layers.FirstOrDefault(l => voice.Name.ToString().StartsWith("Boudha" + l, StringComparison.Ordinal)) ?? "Rest";
        foreach (var take in takes.Values) take.SetRecordingActive(true);
        if (push)
        {
            var place = _valley.Boudhanath;
            var palm = place.Feel(begin, 0);
            place.Row(palm.Side).Push(place.Row(palm.Side).Nearest(palm.Along).Wheel, 1.2f);
        }
        for (int i = 0; i < seconds * 60; i++)
        {
            await Stand(begin.Lerp(end, i / (seconds * 60)));
            if (i % 60 == 0) GD.Print($"HEAR {name} {i / 60} s {_bells.Playing()}");
        }
        foreach (var (layer, take) in takes)
        {
            take.SetRecordingActive(false);
            using var heard = take.GetRecording();
            heard?.SaveToWav(name + (layer == "Master" ? ".wav" : $"-{layer}.wav"));
        }
    }

    // What records a bus. One that isn't there yet is added.
    private static AudioEffectRecord Recorder(string name)
    {
        int bus = AudioServer.GetBusIndex(name);
        if (bus < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(bus = AudioServer.BusCount - 1, name);
        }
        for (int i = 0; i < AudioServer.GetBusEffectCount(bus); i++)
            if (AudioServer.GetBusEffect(bus, i) is AudioEffectRecord there) return there;
        var effect = new AudioEffectRecord();
        AudioServer.AddBusEffect(bus, effect);
        return effect;
    }
}
