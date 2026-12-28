using System;
using System.Linq;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>What those at the stupa who have time for a word are called, and what they say of their own day. The hour, the
/// weather and what they came for have a say in it.</summary>
internal sealed class Tales
{
    [Flags]
    internal enum When { Any = 0, Early = 1, Day = 2, Late = 4, Night = 8, Rain = 16 }

    internal static readonly (Caller Who, Reason? At, When When, string Text)[] Lines =
    [
        (Caller.Elder, Reason.Bench, When.Any, "My rounds are done. Now it’s my knees’ turn."),
        (Caller.Elder, Reason.Bench, When.Early, "I come every morning. The pigeons know my pockets by now."),
        (Caller.Elder, Reason.Bench, When.Day, "Sit down a while. The stupa isn’t going anywhere."),
        (Caller.Elder, Reason.Bench, When.Late, "Stay until the lamps are lit. That’s the best hour."),
        (Caller.Elder, Reason.Lamps, When.Any, "I light one for those who can’t come any more."),
        (Caller.Elder, null, When.Rain, "I’ll go on once the rain lets up. I have time."),
        (Caller.Elder, null, When.Any, "Walk slowly. Nobody gets there first."),
        (Caller.Elder, null, When.Any, "My granddaughter counts her steps. I count my beads."),
        (Caller.Elder, null, When.Any, "I’ve walked round it since I was a child. It still does me good."),
        (Caller.Elder, null, When.Night, "All the lamps are lit now. This is the best hour."),

        (Caller.Devout, Reason.Lamps, When.Any, "One lamp for my mother, and one for whoever needs it."),
        (Caller.Devout, Reason.Lamps, When.Any, "My brother works abroad. I light one so that he comes home well."),
        (Caller.Devout, Reason.Shrine, When.Any, "I stop here for a moment, and then the day goes better."),
        (Caller.Devout, Reason.Figurines, When.Any, "I’m looking for a small one for our shelf at home."),
        (Caller.Devout, null, When.Early, "Three rounds before breakfast, and then I open the shop."),
        (Caller.Devout, null, When.Late, "After a long day this is where my head goes quiet."),
        (Caller.Devout, null, When.Any, "Keep the stupa on your right and go along with everyone else."),
        (Caller.Devout, null, When.Any, "You can ask for something here. Or you can just say thank you."),
        (Caller.Devout, null, When.Any, "I count a hundred and eight, and then I start again."),
        (Caller.Devout, null, When.Rain, "Rain or not, I finish my rounds."),
        (Caller.Devout, null, When.Day, "I’ve slipped out of the shop. That’s two rounds, if I don’t talk too much."),

        (Caller.Monk, Reason.Window, When.Any, "Just looking. I don’t need much."),
        (Caller.Monk, Reason.Lamps, When.Any, "Hold the taper low and wait. The wick takes its time."),
        (Caller.Monk, null, When.Early, "We’ve been up since before five. This is our break."),
        (Caller.Monk, null, When.Day, "Prayers begin at half past three. You’ll hear the horns from here."),
        (Caller.Monk, null, When.Late | When.Night, "One more round before they shut our gate."),
        (Caller.Monk, null, When.Any, "I’m learning a text by heart. It goes better on my feet."),
        (Caller.Monk, null, When.Any, "People ask me what it means. I tell them to walk round it first."),
        (Caller.Monk, null, When.Any, "My teacher sent me for ink and tea. The tea I’ve already found."),
        (Caller.Monk, null, When.Rain, "My robe is heavy when it’s wet. I’ll wait a little."),

        (Caller.Local, Reason.Shop, When.Any, "I need a white scarf. My sister is getting married."),
        (Caller.Local, Reason.Figurines, When.Any, "Look at the hands first. That’s how you tell careful work."),
        (Caller.Local, Reason.Shop, When.Any, "My aunt wants something for her new house. She’s very particular about the blue."),
        (Caller.Local, Reason.Window, When.Any, "I’m only looking. That’s what I said last week, too."),
        (Caller.Local, Reason.Bench, When.Any, "I came for five minutes. That was an hour ago."),
        (Caller.Local, Reason.Photo, When.Any, "My cousin wants a picture of it to show her friends."),
        (Caller.Local, null, When.Late, "We meet here after work. It’s easier than agreeing on a café."),
        (Caller.Local, null, When.Early, "I walk round once before work, and then the bus can be as full as it likes."),
        (Caller.Local, null, When.Day, "I’m on an errand. It’s a slow one."),
        (Caller.Local, Reason.Shop, When.Night, "They’re closing, and I still can’t decide."),
        (Caller.Local, null, When.Any, "I grew up two lanes from here. It was all fields then, my father says."),
        (Caller.Local, null, When.Any, "My friend is always late. The stupa is a good place to wait."),
        (Caller.Local, null, When.Any, "My phone says ten thousand steps. The stupa did most of them."),
        (Caller.Local, null, When.Rain, "I left my umbrella on the bus, so I’m taking my time."),

        (Caller.Tourist, Reason.Photo, When.Any, "I’ve taken forty pictures, and it’s bigger than all of them."),
        (Caller.Tourist, Reason.Photo, When.Any, "The eyes seem to follow me, whichever side I’m on."),
        (Caller.Tourist, Reason.Figurines, When.Any, "They say this one took three months to make. I believe it."),
        (Caller.Tourist, Reason.Shop, When.Any, "I have room for one more thing in my bag. I’ve said that three times today."),
        (Caller.Tourist, Reason.Window, When.Any, "Is it rude to ask the price if I’m only looking?"),
        (Caller.Tourist, Reason.Lamps, When.Any, "Somebody showed me how to light one. I’m glad I asked."),
        (Caller.Tourist, Reason.Bench, When.Any, "One round, one rest. I’m still getting used to the air."),
        (Caller.Tourist, null, When.Any, "I’m flying to Lukla in the morning, if the weather lets us."),
        (Caller.Tourist, null, When.Any, "I walked round the wrong way at first. Nobody said a word, they just smiled."),
        (Caller.Tourist, null, When.Any, "I only came for an hour. I’ve stopped looking at my watch."),
        (Caller.Tourist, null, When.Rain, "I packed for snow. Nobody told me about the rain."),

        (Caller.Pupil, null, When.Any, "We’ve got time for one more window."),
        (Caller.Pupil, null, When.Early | When.Day, "The bell goes soon. I’m not late yet."),
        (Caller.Pupil, null, When.Late, "Homework first, they said. So I’m not telling them.")
    ];

    internal static readonly string[] Women = ["Dolma", "Pema", "Yangzom", "Sunita", "Lhamo", "Maya", "Phurbu", "Nirmala"], Men = ["Karma", "Norbu", "Suresh", "Pasang", "Dorje", "Bikash", "Mingma", "Hari"],
        Monks = ["Tenzin", "Lobsang", "Ngawang", "Jamyang", "Sonam"], Guests = ["Anna", "Claire", "Sofia", "Hannah", "Ingrid"], Fellows = ["Tom", "Luca", "Ben", "Mateo", "Erik"];

    // When each was last said. Nobody says what has just been said.
    private readonly int[] _said = new int[Lines.Length];
    private int _times;

    internal static string Name(Soul s, bool woman)
    {
        var names = s.Party.Caller switch { Caller.Monk => Monks, Caller.Tourist => woman ? Guests : Fellows, _ => woman ? Women : Men };
        return names[s.Id * 5 % names.Length];
    }

    internal static bool Now(When when, float hour, float rain) =>
        when == When.Any || (when & (rain > .25f ? When.Rain : hour is < 4.5f or >= 18.5f ? When.Night : hour < 9.5f ? When.Early : hour < 15.5f ? When.Day : When.Late)) != 0;

    /// <summary>What somebody says just now.</summary>
    internal string Tell(Soul s, float hour, float rain)
    {
        int best = -1, least = int.MaxValue;
        for (int i = 0; i < Lines.Length; i++)
        {
            // Everybody begins somewhere else.
            int k = (i + s.Id * 7) % Lines.Length;
            var line = Lines[k];
            if (line.Who != s.Party.Caller || line.At is { } at && at != s.Halt?.Reason || !Now(line.When, hour, rain)) continue;
            // What goes with the place or the weather comes first.
            int worth = _said[k] * 4 - (line.At is null ? 0 : 1) - (line.When == When.Any ? 0 : 1);
            if (worth < least) (least, best) = (worth, k);
        }
        _said[best] = ++_times;
        return Lines[best].Text;
    }
}
