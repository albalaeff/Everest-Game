using System;
using static System.MathF;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>One person's face, in seconds of game time. The voice has priority even in the silent
/// gaps of a recording. Only a line without a soundtrack uses the subtitle clock.</summary>
internal sealed class Expression
{
    internal float Open, Round, Wide, Seal, Brow, Cheek, Blink, Squint, Nod, Across, Down;
    internal int Nods;
    private float _age, _nextBlink, _sinceBlink, _nextLook, _nextNod, _sinceNod, _lastVoice;
    private float _reading, _duration, _replyRate, _turn, _x, _y, _tone;
    private float _emphasis, _replyMood;
    private int _blinks;
    private uint _random;
    private bool _talking, _listening, _second;
    private string? _line;

    private float Draw()
    {
        _random = unchecked(_random * 1664525u + 1013904223u);
        return (_random >> 8) / 16777216f;
    }

    internal void Reset(float seed)
    {
        _random = (uint)(seed * 12582911);
        _age = _turn = _reading = _lastVoice = 0;
        _sinceBlink = _sinceNod = 1;
        _nextBlink = .4f + 3.5f * Draw();
        _nextLook = .2f + Draw();
        _nextNod = 1;
        _line = null;
        _talking = _listening = _second = false;
        _blinks = Nods = 0;
        _x = _y = _tone = _emphasis = _replyMood = 0;
        Open = Round = Wide = Seal = Brow = Cheek = Blink = Squint = Nod = Across = Down = 0;
    }

    internal void Step(float dt, bool speaking, bool listening, string? line, Meant voice, Viseme lips, VendorManner? seller = null)
    {
        _age += dt;
        if (speaking != _talking || listening != _listening || line != _line)
        {
            (_talking, _listening, _line) = (speaking, listening, line);
            _turn = _reading = 0;
            _nextNod = listening ? .5f + 1.2f * Draw() : .35f + .8f * Draw();
            if (seller is not null)
            {
                _replyMood = Draw();
                _emphasis = .28f + .43f * Draw();
                _nextNod *= (1.18f - .35f * seller.Focus) / seller.Pace;
            }
            _duration = line is null ? 0 : Viseme.Duration(line);
            _replyRate = line is null ? 1 : Math.Clamp(_duration / 4.2f, .9f, 1.55f);
            _tone = line?.Contains('?') == true ? .52f : line?.Contains('!') == true ? .38f : .15f;
        }
        _turn += dt;
        bool audible = voice != Meant.None;
        if (audible)
        {
            _lastVoice = _age + .12f;
            if (_reading == 0 && line is not null)
                _replyRate = Math.Clamp(_duration / Max(2.8f, Kora.Word - .64f - _turn), .91f, 1.8f);
        }
        else if (speaking && _age >= _lastVoice)
        {
            _reading += dt * _replyRate;
            // Unscripted exchanges have no audio or words. Give them a quiet, intermittent
            // articulation with a breath between phrases, never a repeating jaw oscillator.
            lips = line is not null ? Viseme.Read(line, _reading) : Murmur(_reading);
        }
        else lips = default;
        float consonant = 1 - Exp(-dt * 43);
        Open += (lips.Open * (1 - lips.Seal) - Open) * consonant;
        Round += (lips.Round - Round) * consonant;
        Wide += (lips.Wide - Wide) * consonant;
        Seal += (lips.Seal - Seal) * consonant;

        bool cross = (voice & (Meant.Pressed | Meant.Shoved | Meant.Cross)) != 0;
        bool friendly = (voice & (Meant.Hello | Meant.Come)) != 0;
        float accent = Max(Open, Round) * .45f;
        float interest = cross ? -.62f : friendly ? .4f : speaking ? _tone : listening ? .13f : 0;
        float warm = friendly ? .62f : speaking && _tone == .38f ? .48f : listening ? .15f : 0;
        float narrow = 0;
        if (seller is not null && !cross && (speaking || listening || friendly))
        {
            // Eyes lead a reply. A listening smile builds more slowly, then
            // falls away. Leave lips, including the silences, to the recording.
            float t = _turn * seller.Pace;
            float pull = Math.Clamp(1 - Abs(t - _emphasis) / .54f, 0, 1);
            float smile = Math.Clamp(1 - Abs(t - _emphasis - .26f) / .86f, 0, 1);
            float weight = .3f + .7f * pull * pull;
            float welcome = friendly ? .9f : listening ? .55f : .32f + .45f * _replyMood;
            interest = interest * (.56f + .44f * seller.Focus) +
                seller.Brow * (.18f + .48f * weight) + .24f * weight * (_replyMood - .5f);
            warm = Math.Clamp(.42f * warm + seller.Warmth * welcome * (.32f + .68f * smile)
                - .09f * seller.Focus * weight, -.12f, .94f);
            narrow = seller.Focus * (.05f + .15f * weight) * (1 - .55f * seller.Warmth);
        }
        float relax = 1 - Exp(-dt * 8);
        Brow += (interest * (.78f + accent) + (cross ? -.15f : .3f) * accent - Brow) * relax;
        Cheek += (warm + .14f * Wide - Cheek) * relax;
        Squint += ((cross ? .28f : Max(0, .16f * Cheek + narrow)) - Squint) * relax;

        _sinceNod += dt;
        if ((listening || speaking) && _turn >= _nextNod)
        {
            Nods++;
            _nextNod = _turn + 2.3f + 2.2f * Draw();
            _sinceNod = 0;
        }
        float beat = Clamp01(_sinceNod / .52f);
        Nod = .066f * Sin(PI * beat) * Sin(PI * beat) * (Nods % 3 == 1 ? -.55f : 1);
        if (seller is not null)
            Nod *= .56f + .66f * seller.Focus + .3f * _replyMood;
        Eyes(dt);
    }

    private static float Clamp01(float x) => Math.Clamp(x, 0, 1);

    private static Viseme Murmur(float t)
    {
        if (t < .18f || t > 3.2f) return default;
        float local = t - .18f;
        // A few syllables, a pause to think, then a softer answer.
        if (local is > 1.09f and < 1.52f) return default;
        float v = local < 1.52f ? local : local - 1.52f;
        float pulse = 1 - Clamp01(Abs(v - .16f) / .13f);
        float reply = 1 - Clamp01(Abs(v - .49f) / .2f);
        float end = 1 - Clamp01(Abs(v - .86f) / .22f);
        return new(.32f * pulse + .48f * reply + .21f * end, .48f * reply, .4f * end, 0);
    }

    private void Eyes(float dt)
    {
        _sinceBlink += dt;
        if (_age >= _nextBlink)
        {
            _sinceBlink = 0;
            _second = !_second && ++_blinks % 7 == 0;
            _nextBlink = _age + (_second ? .31f + .08f * Draw() : 2.45f + 2.95f * Draw());
        }
        float closed = Min(Clamp01(_sinceBlink / .071f), Clamp01((.246f - _sinceBlink) / .148f));
        Blink = closed * closed * (3 - 2 * closed);
        if (_age >= _nextLook)
        {
            _x = (Draw() - .5f) * .07f;
            _y = _listening && Draw() < .28f ? .1f : (Draw() - .5f) * .043f;
            _nextLook = _age + .32f + 1.12f * Draw();
        }
        float quick = 1 - Exp(-dt * 35);
        Across += (_x - Across) * quick;
        Down += (_y - Down) * quick;
    }
}
