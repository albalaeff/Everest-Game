using System;
using System.Collections.Generic;
using Everest.Simulation;

namespace Everest.Core;

/// <summary>Short-lived changes to the existing print atlas. Keep only the pixels touched by
/// the last boots, including the original trench under each one. No second atlas or decals.</summary>
public sealed partial class PrintMap
{
    public const int MaxLive = 128;
    private const int Levels = 10;
    private const double Hold = 60;
    private const double Interval = 4;
    private readonly Mark?[] _marks = new Mark[MaxLive];
    private readonly int[] _generation = new int[Patches];
    private readonly Dictionary<Pixel, (Mark Owner, byte Original)> _owners = [];
    private int _next;
    private int _scan;
    private double _age;

    // Negative pages identify reusable off-trail slots. An evicted page cannot be faded
    // into the slot's new contents, even if the same ground is visited again.
    private readonly record struct Pixel(int Page, int Generation, int Texel);

    private sealed class Mark
    {
        public readonly List<(Pixel Pixel, byte Peak)> Pixels = new(512);
        public double Born;
        public int Faded;
    }

    public int LiveCount { get; private set; }

    public void Stamp(double x, double z, double heading, bool left, double depth)
    {
        var mark = _marks[_next] ??= new Mark();
        Fade(mark, Levels);
        mark.Born = _age;
        mark.Faded = 0;
        Press(x, z, heading, left, depth, 0, mark);
        if (mark.Pixels.Count > 0)
        {
            _next = (_next + 1) % MaxLive;
            LiveCount++;
        }
    }

    private void Remember(Mark mark, int patch, int layer, int texel, byte before, byte peak)
    {
        var page = patch == 0 ? layer : ~_slots[(patch, layer)];
        var pixel = new Pixel(page, page < 0 ? _generation[~page] : 0, texel);
        _owners[pixel] = (mark, _owners.TryGetValue(pixel, out var old) ? old.Original : before);
        mark.Pixels.Add((pixel, peak));
    }

    internal static double Erosion(SkyTurn sky)
    {
        static double Rate(HazardWeather weather) => weather switch
        {
            HazardWeather.Wind => 3,
            HazardWeather.Snow => 4,
            HazardWeather.Storm => 5,
            _ => 1,
        };
        return Lerp(Rate(sky.From), Rate(sky.To), sky.Share);
    }

    /// <summary>Real seconds of active play. Spread the mip uploads over frames, at most
    /// one old boot per frame, even when a whole row of prints is due at once.</summary>
    public void Weather(double seconds, SkyTurn sky)
    {
        if (LiveCount == 0 || seconds <= 0)
        {
            return;
        }
        _age += seconds * Erosion(sky);
        for (var i = 0; i < MaxLive; i++)
        {
            var mark = _marks[_scan];
            _scan = (_scan + 1) % MaxLive;
            if (mark is null || mark.Pixels.Count == 0)
            {
                continue;
            }
            var level = (int)Math.Clamp((_age - mark.Born - Hold) / Interval, 0, Levels);
            if (level > mark.Faded)
            {
                Fade(mark, level);
                break;
            }
        }
    }

    private void Fade(Mark mark, int level)
    {
        if (mark.Pixels.Count == 0)
        {
            return;
        }
        foreach (var (pixel, peak) in mark.Pixels)
        {
            if (!_owners.TryGetValue(pixel, out var owner) || owner.Owner != mark)
            {
                continue;
            }
            if (level == Levels)
            {
                _owners.Remove(pixel);
            }
            var (page, generation, texel) = pixel;
            if (page < 0 && _generation[~page] != generation)
            {
                continue;
            }
            var bytes = page < 0 ? _patches[~page] : _layers[page];
            var value = (byte)(peak - (peak - owner.Original) * level / Levels);
            if (bytes[texel] != value)
            {
                bytes[texel] = value;
                if (page < 0)
                {
                    _patchChanged[~page] = true;
                }
                else
                {
                    _changed[page] = true;
                }
            }
        }
        mark.Faded = level;
        if (level == Levels)
        {
            mark.Pixels.Clear();
            LiveCount--;
        }
    }

    public void ResetTracks()
    {
        foreach (var mark in _marks)
        {
            if (mark is not null)
            {
                Fade(mark, Levels);
            }
        }
        _next = _scan = 0;
        _age = 0;
        for (var slot = 0; slot < Patches; slot++)
        {
            if (_holds[slot] is { } held && !Array.Exists(_patches[slot], value => value != 0))
            {
                _slots.Remove(held);
                _index[held.Layer * IndexWidth + held.Column + Columns] = 0;
                _holds[slot] = null;
                _indexChanged = true;
            }
        }
    }
}
