using System;

namespace Everest.Core;

/// <summary>One startup window. Keep the counter reads just outside the two timed brackets.</summary>
internal sealed class StartupDraws(Action<string> mark, Func<StartupDraws.Counts>? read)
{
    internal readonly record struct Counts(long Canvas, long Mesh, long Surface, long Draw, long Specialization)
    {
        // Signed differences keep a counter decrease visible instead of wrapping.
        internal Counts Since(Counts start) => new(Canvas - start.Canvas, Mesh - start.Mesh,
            Surface - start.Surface, Draw - start.Draw, Specialization - start.Specialization);

        public override string ToString() =>
            FormattableString.Invariant($"{Canvas},{Mesh},{Surface},{Draw},{Specialization}");
    }

    private readonly (Counts Pre, Counts Post)[] _samples = new (Counts, Counts)[2];
    private int _pre;
    private int _post;

    internal bool HasPair => _post > 0;

    internal void PreDraw()
    {
        if (_pre == _samples.Length)
        {
            return;
        }
        if (read is not null)
        {
            _samples[_pre].Pre = read();
        }
        mark($"frame_pre_draw.{++_pre}");
    }

    internal void PostDraw()
    {
        if (_post == _pre)
        {
            return;
        }
        mark($"frame_post_draw.{++_post}");
        if (read is not null)
        {
            _samples[_post - 1].Post = read();
        }
    }

    // Called after the signals are disconnected. The timestamps on these rows are report times.
    internal void Report()
    {
        if (read is null)
        {
            return;
        }
        for (int i = 0; i < _pre; i++)
        {
            var (pre, post) = _samples[i];
            var result = i < _post ? $"post={post} delta={post.Since(pre)}" : "post=unavailable delta=unavailable";
            mark($"pipeline.{i + 1} order=canvas,mesh,surface,draw,specialization pre={pre} {result}");
        }
    }
}
