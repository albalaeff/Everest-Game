using System;
using System.Linq;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>What whoever keeps a small shop says about it to somebody who greets them over the counter. Trades go by their
/// numbers in <see cref="Trading"/>, and those behind a glass front (<see cref="Trading.Glazed"/>) have nothing to say to the street.
/// The bazaar of Asan has letters for its own (<see cref="Stall"/>).</summary>
internal sealed class Patter
{
    // Asan's letters come after all the numbers.
    private const int Asan = 1000;

    /// <summary>Old people with a glass of tea on a bench or on the temple's steps there, who sell nothing.</summary>
    internal const int Bench = Asan;

    /// <summary>The trade of a stall or a shop's room in Asan by its letter (Asan/Stalls.cs). What the small shops sell as well
    /// goes by their number.</summary>
    internal static int Stall(char letter) => letter switch
    {
        'm' => 1, 'l' => 4, 't' => 9, 'w' => 10, 'c' => 13, 'v' => 20, 'i' => 21, 'a' => 31, 'q' => 113, _ => Asan + letter
    };

    internal static readonly (int[] Trades, Tales.When When, string Text)[] Lines =
    [
        // Anybody's.
        ([], Tales.When.Early, "You’re the first today. That brings luck."),
        ([], Tales.When.Any, "Have a look round. Looking costs nothing."),
        ([], Tales.When.Rain, "The rain keeps people away. I don’t mind the quiet."),
        ([], Tales.When.Late | Tales.When.Night, "I’m closing soon. That’s when I’m in my best mood."),

        // Thangkas, bowls, masks, paper, pots.
        ([25], Tales.When.Any, "That one took four months. The face is painted last."),
        ([25], Tales.When.Any, "Look from close by, then step back. It changes."),
        ([25], Tales.When.Any, "It’s painted on cotton. Roll it for the journey, never fold it."),
        ([145], Tales.When.Any, "Go round the rim slowly. It finds its note by itself."),
        ([145], Tales.When.Any, "Each one has a voice of its own. I’ve stopped choosing for people."),
        ([145], Tales.When.Any, "Close your eyes and listen to two of them. Then you’ll know."),
        ([11, 139], Tales.When.Any, "The masks come from Bhaktapur. The man who carves them learnt it from his father."),
        ([11, 139], Tales.When.Any, "The paper lamps fold flat. That’s what everybody asks."),
        ([139], Tales.When.Any, "Everything here is made by hand. Some of it by mine."),
        ([23], Tales.When.Any, "It’s made of bark, up in the hills. Insects leave it alone."),
        ([23], Tales.When.Any, "This paper outlives most of what people write on it."),
        ([0], Tales.When.Any, "From Bhaktapur, dried in the sun before they’re fired."),
        ([0], Tales.When.Any, "A clay jar keeps the water cool. You don’t need a plug for it."),

        // Cloth, wool, clothes, shoes, jewels.
        ([10], Tales.When.Any, "Feel it first. Then ask me the price."),
        ([10], Tales.When.Any, "Some are pashmina and some are half silk. I’ll tell you which is which."),
        ([3], Tales.When.Any, "It scratches for a day, and then you won’t take it off again."),
        ([3], Tales.When.Any, "My sister knits the caps. She’s faster than I can sell them."),
        ([9, 14, 135], Tales.When.Any, "That’s dhaka cloth, from Palpa. No two lengths are quite alike."),
        ([9, 14, 135], Tales.When.Any, "Tell me what it’s for, and I’ll tell you how many metres."),
        ([105], Tales.When.Any, "For a wedding? Then it has to be red."),
        ([105], Tales.When.Any, "Five and a half metres, and every bit of it shows."),
        ([119, 137], Tales.When.Any, "They run small. Take one size up."),
        ([119, 137], Tales.When.Any, "New things come on Fridays. By Sunday the good ones are gone."),
        ([18, 128], Tales.When.Any, "I measure today and it’s ready tomorrow. If the power stays on."),
        ([18, 128], Tales.When.Any, "I can take that in while you have your tea."),
        ([31, 122], Tales.When.Any, "Try both of them on. People forget the other foot."),
        ([31, 122], Tales.When.Any, "Those are good until the rains. These don’t mind them."),
        ([144], Tales.When.Any, "Two days. Three, if it rains."),
        ([144], Tales.When.Any, "Turmeric comes out, if you bring it the same day."),

        // For the mountains and the road.
        ([24], Tales.When.Any, "Buy your boots here, by all means. But walk them in before you go up."),
        ([24], Tales.When.Any, "Don’t save on socks. That’s all I tell people."),
        ([146], Tales.When.Any, "Chairs, tents and pots for two hundred. It’s a good month for weddings."),
        ([146], Tales.When.Any, "Two hundred chairs went out this morning. I counted them twice."),

        // To eat and drink.
        ([1, 12, 131], Tales.When.Any, "Ten to a plate, and the sauce is my mother’s."),
        ([1, 12, 131], Tales.When.Any, "The next steamer is nearly ready. Two minutes."),
        ([143], Tales.When.Any, "Everything goes through the one wok. That’s the secret."),
        ([143], Tales.When.Any, "Hot or very hot? I always ask."),
        ([6], Tales.When.Any, "Dal bhat. I fill your plate until you say stop."),
        ([6], Tales.When.Any, "The buckwheat is from Mustang. So am I."),
        ([26, 107, 133], Tales.When.Any, "Beaten rice, potatoes, a bit of everything. That’s khaja."),
        ([26, 107, 133], Tales.When.Any, "The offices come at one. Until then I have time to talk."),
        ([13], Tales.When.Any, "Milk tea, with ginger when it’s cold."),
        ([13], Tales.When.Any, "I’ve had these glasses for ten years. They always come back."),
        ([8], Tales.When.Any, "The beans are from Palpa. People don’t believe it until they’ve tasted it."),
        ([8], Tales.When.Early, "The bread came out an hour ago."),
        ([8], Tales.When.Any, "Sit down for a moment. The street will still be there."),
        ([21], Tales.When.Any, "The jeri is still warm."),
        ([21], Tales.When.Any, "Eat one here and take the box home. That’s how most people do it."),
        ([4], Tales.When.Any, "From Ilam, all of it. Smell this one first."),
        ([4], Tales.When.Any, "First flush, if you like it light. Second flush, if you’ve slept badly."),
        ([20], Tales.When.Any, "These came in from Bhaktapur at five this morning."),
        ([20], Tales.When.Any, "The cauliflower is good today. Yesterday I’d have kept quiet."),
        ([20], Tales.When.Any, "Take half a kilo. You’ll be back for the other half."),
        ([20], Tales.When.Any, "Everybody squeezes the tomatoes. I’ve stopped asking them not to."),
        ([118], Tales.When.Any, "Taste one first. Then we’ll talk."),
        ([118], Tales.When.Any, "I press it while you wait. No water in it, no sugar."),
        ([19, 124], Tales.When.Any, "Fresh this morning. The cat knows it, too."),
        ([19, 124], Tales.When.Any, "Come early. By noon the best of it is gone."),
        ([27, 100], Tales.When.Any, "Water, biscuits, batteries. What are you short of?"),
        ([27, 100], Tales.When.Any, "I open at six. The milk is up before me."),

        // Paper, medicine, machines.
        ([112], Tales.When.Any, "Children come in for a pencil and leave with half the shop."),
        ([112], Tales.When.Any, "It’s always somebody’s birthday."),
        ([113], Tales.When.Any, "When school starts, I can’t find my own counter."),
        ([113], Tales.When.Any, "They all want the blue pen. I’ve ordered twice as many."),
        ([111], Tales.When.Any, "Everybody forgets the copy of their passport."),
        ([111], Tales.When.Any, "The machine needs a minute to warm up. So do I."),
        ([132], Tales.When.Any, "The evening class starts at five. There’s one seat left."),
        ([132], Tales.When.Any, "They learn faster than I can teach them."),

        // To build and to mend.
        ([106, 129, 136, 138, 140], Tales.When.Any, "Tell me what broke, and I’ll find you the piece."),
        ([106, 129, 136, 140], Tales.When.Any, "Everybody builds before the rains."),
        ([129, 140], Tales.When.Any, "If it leaks, I have something for it."),
        ([138], Tales.When.Any, "I bring the full one and take the empty one with me."),
        ([115, 125, 147], Tales.When.Any, "These roads keep me in business."),
        ([115, 125, 147], Tales.When.Any, "Leave it here and come back at four."),
        ([142, Asan + 'e'], Tales.When.Any, "Nobody asks about batteries until the lights go out."),
        ([142], Tales.When.Any, "With one of those on the roof, a power cut is somebody else’s trouble."),
        ([121], Tales.When.Any, "Sit down on it. That’s what it’s for."),
        ([121], Tales.When.Any, "It comes apart. It has to, with these stairs."),

        // In Asan: spices, groceries, pulses, herbs, dried fish.
        ([Asan + 's'], Tales.When.Any, "Cumin, turmeric, timur. Timur is the one that makes your tongue buzz."),
        ([Asan + 's'], Tales.When.Any, "I grind it while you wait. Yesterday’s powder is for yesterday."),
        ([Asan + 'g'], Tales.When.Any, "Rice, oil, salt, soap. If I don’t have it, my neighbour does."),
        ([Asan + 'g'], Tales.When.Any, "My grandfather sat on this same stool. The scales are new."),
        ([Asan + 'r'], Tales.When.Any, "Nine kinds of beans. For kwati you need all of them."),
        ([Asan + 'r'], Tales.When.Any, "The red rice is from Jumla. Hardly any grows higher up."),
        ([Asan + 'j'], Tales.When.Any, "That root is for the stomach. This one is for patience."),
        ([Asan + 'j'], Tales.When.Any, "My father knew them all with his eyes shut. I still look at the labels."),
        ([Asan + 'd'], Tales.When.Any, "You smell it before you see it. That saves me a signboard."),
        ([Asan + 'd'], Tales.When.Any, "A little goes a long way. Your neighbours will tell you."),

        // Brass, pots, tools, wire, plastic.
        ([Asan + 'b'], Tales.When.Any, "I polish it in the morning, and by evening it has forgotten."),
        ([Asan + 'b'], Tales.When.Any, "That one is bronze, not brass. Knock on it and you’ll hear."),
        ([Asan + 'k'], Tales.When.Any, "That pot feeds twelve. There’s one for two behind it."),
        ([Asan + 'k'], Tales.When.Any, "Steel for every day. Aluminium, if you have to carry it."),
        ([Asan + 'z'], Tales.When.Any, "The khukuris are from Bhojpur. The two small knives come with them."),
        ([Asan + 'z'], Tales.When.Any, "Nails go by the kilo. Nobody has ever counted them."),
        ([Asan + 'e'], Tales.When.Any, "Bulbs, wire, switches. Half the street hangs on what I sell."),
        ([Asan + 'x'], Tales.When.Any, "They stack. That’s all I ask of a bucket."),
        ([Asan + 'x'], Tales.When.Any, "Buckets, mats, lunch boxes. Half of Asan carries its rice in one of mine."),

        // To wear, and for the gods.
        ([Asan + 'o'], Tales.When.Any, "Bring me the old button, and I’ll find you its brother."),
        ([Asan + 'o'], Tales.When.Any, "Wool by weight, buttons by the dozen."),
        ([Asan + 'h'], Tales.When.Any, "Tilt it a little. Now you look as if you live here."),
        ([Asan + 'h'], Tales.When.Any, "A Dhaka topi is never quite straight on anyone. It isn’t meant to be."),
        ([Asan + 'p'], Tales.When.Any, "Red ones for a wedding. In the rainy month they all want green."),
        ([Asan + 'p'], Tales.When.Any, "Glass, all of it. Listen to them."),
        ([Asan + 'u'], Tales.When.Early, "Take a wick and a little oil over to Annapurna. That’s how a day starts here."),
        ([Asan + 'u'], Tales.When.Any, "This incense burns for an hour. The cheap one, for ten minutes."),
        ([Asan + 'u'], Tales.When.Any, "The red powder comes off your hands. It takes a day or two."),
        ([Asan + 'F'], Tales.When.Any, "A hundred flowers to a garland. I stopped counting long ago."),
        ([Asan + 'F'], Tales.When.Any, "They were picked before it got light. Tonight they belong to the gods."),

        // Fruit and snacks, and whoever only drinks tea.
        ([Asan + 'f'], Tales.When.Any, "Small ones are the sweet ones. People never believe me."),
        ([Asan + 'f'], Tales.When.Any, "The bananas go first. They always do."),
        ([Asan + 'n'], Tales.When.Any, "Chatamari. Visitors call it pizza, and I let them."),
        ([Asan + 'n'], Tales.When.Any, "Eat it standing up, while it’s hot. That’s the proper way."),
        ([Bench], Tales.When.Any, "Six streets meet here. Sooner or later everybody comes by."),
        ([Bench], Tales.When.Any, "I sit here until the tea is cold. Some days I let it get cold twice."),
        ([Bench], Tales.When.Any, "I carried loads through here for thirty years. Now I watch the others do it."),
        ([Bench], Tales.When.Rain, "A little rain in the tea does no harm.")
    ];

    // When each was last said.
    private readonly int[] _said = new int[Lines.Length];
    private int _times;

    /// <summary>What somebody of a trade says just now. Two of the same trade begin with something else. What fits any shop
    /// fits everybody but those on the benches.</summary>
    internal string Say(int trade, int seed, float hour, float rain)
    {
        int best = -1, least = int.MaxValue;
        for (int i = 0; i < Lines.Length; i++)
        {
            int k = (i + seed % Lines.Length) % Lines.Length;
            var (trades, when, _) = Lines[k];
            if ((trades.Length > 0 ? !trades.Contains(trade) : trade == Bench) || !Tales.Now(when, hour, rain)) continue;
            // Their own goods first. What anybody could say comes in between now and then.
            int worth = _said[k] * 4 + (trades.Length > 0 ? 0 : 2);
            if (worth < least) (least, best) = (worth, k);
        }
        _said[best] = ++_times;
        return Lines[best].Text;
    }
}
