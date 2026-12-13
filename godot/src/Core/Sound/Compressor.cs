using System;

namespace Everest.Core.Sound;

/// <summary>
/// The limiter on everything the game sounds (#352, #404): Web Audio's <c>DynamicsCompressorNode</c>
/// as Chromium makes it (its <c>DynamicsCompressorKernel</c>), with today's settings, so a serac
/// coming down near the player never clips and the quiet sounds come out as loud as they do in the
/// browser, its makeup gain and all. It looks 6 ms ahead, follows the louder of the two channels,
/// attacks by how far over it is and lets go faster the harder it was holding down, worked in floats
/// in 32-sample steps as Chromium does, so it sounds the same.
/// </summary>
public sealed class Compressor
{
    /// <summary>How many samples each step of the envelope is worked over.</summary>
    public const int Step = 32;

    private const int MaxPreDelay = 1024;
    private const int PreDelayMask = MaxPreDelay - 1;
    private const int DefaultPreDelay = 256;
    private const float PreDelaySeconds = 0.006f;
    private const float ReleaseZone1 = 0.09f;
    private const float ReleaseZone2 = 0.16f;
    private const float ReleaseZone3 = 0.42f;
    private const float ReleaseZone4 = 0.98f;
    private const float SatReleaseSeconds = 0.0025f;
    private const float SpacingDb = 5;
    private const float HalfPi = MathF.PI / 2;

    private readonly float _rate;
    private readonly float _attack;
    private readonly float _release;
    private readonly float[] _left = new float[MaxPreDelay];
    private readonly float[] _right = new float[MaxPreDelay];
    private int _read;
    private int _write = DefaultPreDelay;
    private float _detectorAverage;
    private float _compressorGain = 1;
    private float _maxAttackCompressionDiffDb = -1;

    // The curve: linear up to the threshold, an exponential knee, then the ratio's slope.
    private readonly float _linearThreshold;
    private readonly float _slope;
    private readonly float _kneeThresholdDb;
    private readonly float _kneeThreshold;
    private readonly float _yKneeThresholdDb;
    private readonly float _k;
    private readonly float _dbThreshold;
    private readonly float _dbKnee;

    /// <summary>A compressor at <paramref name="rate"/> samples a second: from
    /// <paramref name="threshold"/> dB it holds a sound down, over a knee of <paramref name="knee"/>
    /// dB, by <paramref name="ratio"/> to 1, taking hold in about <paramref name="attack"/> seconds
    /// and letting go in about <paramref name="release"/>.</summary>
    public Compressor(int rate, float threshold, float knee, float ratio, float attack, float release)
    {
        _rate = rate;
        _attack = Math.Max(0.001f, attack);
        _release = release;
        _dbThreshold = threshold;
        _dbKnee = knee;
        _linearThreshold = DecibelsToLinear(threshold);
        _slope = 1 / ratio;
        _k = KAtSlope(1 / ratio);
        _kneeThresholdDb = threshold + knee;
        _kneeThreshold = DecibelsToLinear(_kneeThresholdDb);
        _yKneeThresholdDb = LinearToDecibels(KneeCurve(_kneeThreshold, _k));
        var fullRangeGain = Saturate(1, _k);
        // Empirical/perceptual tuning, as Chromium has it.
        MakeupGain = MathF.Pow(1 / fullRangeGain, 0.6f);
        var preDelay = (int)(PreDelaySeconds * rate);
        if (preDelay > MaxPreDelay - 1)
        {
            preDelay = MaxPreDelay - 1;
        }
        // Chromium sets the look-ahead before its first block, which starts it afresh.
        _read = 0;
        _write = preDelay;
    }

    /// <summary>How much louder it makes a quiet sound: Chromium's makeup gain.</summary>
    public float MakeupGain { get; }

    /// <summary>What a sound <paramref name="level"/> loud comes out as once held down, before the
    /// makeup gain: the static curve.</summary>
    public float Curve(float level) => Saturate(level, _k);

    /// <summary>Holds down <paramref name="left"/> and <paramref name="right"/> in their place, a
    /// multiple of <see cref="Step"/> samples long.</summary>
    public void Process(Span<float> left, Span<float> right)
    {
        var releaseFrames = _rate * _release;
        var satReleaseFrames = SatReleaseSeconds * _rate;
        var attackFrames = _attack * _rate;
        var y1 = releaseFrames * ReleaseZone1;
        var y2 = releaseFrames * ReleaseZone2;
        var y3 = releaseFrames * ReleaseZone3;
        var y4 = releaseFrames * ReleaseZone4;
        // The fourth-order polynomial through the four release zones, as Chromium fits it.
        var kA = 0.9999999999999998f * y1 + 1.8432219684323923e-16f * y2 - 1.9373394351676423e-16f * y3 + 8.824516011816245e-18f * y4;
        var kB = -1.5788320352845888f * y1 + 2.3305837032074286f * y2 - 0.9141194204840429f * y3 + 0.1623677525612032f * y4;
        var kC = 0.5334142869106424f * y1 - 1.272736789213631f * y2 + 0.9258856042207512f * y3 - 0.18656310191776226f * y4;
        var kD = 0.08783463138207234f * y1 - 0.1694162967925622f * y2 + 0.08588057951595272f * y3 - 0.00429891410546283f * y4;
        var kE = -0.042416883008123074f * y1 + 0.1115693827987602f * y2 - 0.09764676325265872f * y3 + 0.028494263462021576f * y4;
        var makeup = MakeupGain;
        var frame = 0;
        for (var division = 0; division < left.Length / Step; division++)
        {
            if (float.IsNaN(_detectorAverage) || float.IsInfinity(_detectorAverage))
            {
                _detectorAverage = 1;
            }
            var desiredGain = _detectorAverage;
            // Pre-warped, to come out as the desired gain after the sine below.
            var scaledDesiredGain = MathF.Asin(desiredGain) / HalfPi;
            float envelopeRate;
            var releasing = scaledDesiredGain > _compressorGain;
            var compressionDiffDb = LinearToDecibels(_compressorGain / scaledDesiredGain);
            if (releasing)
            {
                _maxAttackCompressionDiffDb = -1;
                if (float.IsNaN(compressionDiffDb) || float.IsInfinity(compressionDiffDb))
                {
                    compressionDiffDb = -1;
                }
                // Adaptive release: the harder it was holding down, the faster it lets go.
                var x = Math.Clamp(compressionDiffDb, -12f, 0f);
                x = 0.25f * (x + 12);
                var x2 = x * x;
                var x3 = x2 * x;
                var x4 = x2 * x2;
                var frames = kA + kB * x + kC * x2 + kD * x3 + kE * x4;
                envelopeRate = DecibelsToLinear(SpacingDb / frames);
            }
            else
            {
                if (float.IsNaN(compressionDiffDb) || float.IsInfinity(compressionDiffDb))
                {
                    compressionDiffDb = 1;
                }
                if (_maxAttackCompressionDiffDb == -1 || _maxAttackCompressionDiffDb < compressionDiffDb)
                {
                    _maxAttackCompressionDiffDb = compressionDiffDb;
                }
                var effective = Math.Max(0.5f, _maxAttackCompressionDiffDb);
                var x = 0.25f / effective;
                envelopeRate = 1 - MathF.Pow(x, 1 / attackFrames);
            }
            var detectorAverage = _detectorAverage;
            var compressorGain = _compressorGain;
            for (var count = 0; count < Step; count++, frame++)
            {
                // Delay the sound, working out how much to hold it down from what's coming.
                var l = left[frame];
                var r = right[frame];
                _left[_write] = l;
                _right[_write] = r;
                double input = Math.Max(Math.Abs(l), Math.Abs(r));
                var shaped = Saturate((float)input, _k);
                var attenuation = input <= 0.0001f ? 1 : (float)(shaped / input);
                var attenuationDb = Math.Max(2f, -LinearToDecibels(attenuation));
                var dbPerFrame = attenuationDb / satReleaseFrames;
                var satReleaseRate = DecibelsToLinear(dbPerFrame) - 1;
                var rate = attenuation > detectorAverage ? satReleaseRate : 1;
                detectorAverage += (attenuation - detectorAverage) * rate;
                detectorAverage = Math.Min(1f, detectorAverage);
                if (float.IsNaN(detectorAverage) || float.IsInfinity(detectorAverage))
                {
                    detectorAverage = 1;
                }
                if (envelopeRate < 1)
                {
                    compressorGain += (scaledDesiredGain - compressorGain) * envelopeRate;
                }
                else
                {
                    compressorGain *= envelopeRate;
                    compressorGain = Math.Min(1f, compressorGain);
                }
                // Warped, to smooth the exponential's sharp corners.
                var gain = makeup * MathF.Sin(HalfPi * compressorGain);
                left[frame] = _left[_read] * gain;
                right[frame] = _right[_read] * gain;
                _read = (_read + 1) & PreDelayMask;
                _write = (_write + 1) & PreDelayMask;
            }
            _detectorAverage = detectorAverage;
            _compressorGain = compressorGain;
        }
    }

    private static float DecibelsToLinear(float decibels) => MathF.Pow(10, 0.05f * decibels);

    private static float LinearToDecibels(float linear) => 20 * MathF.Log10(linear);

    /// <summary>The knee: matched to the line at the threshold, rising ever slower towards
    /// threshold + 1/k.</summary>
    private float KneeCurve(float x, float k)
    {
        if (x < _linearThreshold)
        {
            return x;
        }
        return _linearThreshold + (1 - MathF.Exp(-k * (x - _linearThreshold))) / k;
    }

    /// <summary>The whole curve: the knee, then the ratio's slope after it.</summary>
    private float Saturate(float x, float k)
    {
        if (x < _kneeThreshold)
        {
            return KneeCurve(x, k);
        }
        var xDb = LinearToDecibels(x);
        var yDb = _yKneeThresholdDb + _slope * (xDb - _kneeThresholdDb);
        return DecibelsToLinear(yDb);
    }

    /// <summary>The curve's slope in dB at <paramref name="x"/>: one over the ratio past the knee.</summary>
    private float SlopeAt(float x, float k)
    {
        if (x < _linearThreshold)
        {
            return 1;
        }
        var x2 = (float)(x * 1.001);
        var xDb = LinearToDecibels(x);
        var x2Db = LinearToDecibels(x2);
        var yDb = LinearToDecibels(KneeCurve(x, k));
        var y2Db = LinearToDecibels(KneeCurve(x2, k));
        return (y2Db - yDb) / (x2Db - xDb);
    }

    /// <summary>The knee's k that makes its slope at the knee's end the ratio's.</summary>
    private float KAtSlope(float desiredSlope)
    {
        var x = DecibelsToLinear(_dbThreshold + _dbKnee);
        var minK = 0.1f;
        var maxK = 10000f;
        var k = 5f;
        for (var i = 0; i < 15; i++)
        {
            var slope = SlopeAt(x, k);
            if (slope < desiredSlope)
            {
                maxK = k;
            }
            else
            {
                minK = k;
            }
            k = MathF.Sqrt(minK * maxK);
        }
        return k;
    }
}
