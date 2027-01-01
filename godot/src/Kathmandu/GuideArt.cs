using Godot;
using System;
using System.Collections.Generic;
using System.Text;

namespace Everest.Kathmandu;

/// <summary>Original two-dimensional woodcuts for the guide. The same print
/// serves as a street symbol and an enlarged illustration in the margin.</summary>
internal sealed class GuideArt
{
    private readonly Dictionary<int, Texture2D> _prints = [];
    internal Texture2D this[int number]
    {
        get
        {
            if (_prints.TryGetValue(number, out var print)) return print;
            using var image = new Image();
            var status = image.LoadSvgFromString(Svg(number, false), 3);
            if (status != Error.Ok) throw new InvalidOperationException($"Guide print {number}: {status}");
            image.GenerateMipmaps();
            return _prints[number] = ImageTexture.CreateFromImage(image);
        }
    }

    internal static string Svg(int number, bool compact)
    {
        int w = number == -1 ? 550 : 120;
        string drawing = number == -1 ? Ridge : Cut(number);
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="100" viewBox="0 0 {w} 100">
            <g stroke="#303f3d" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" fill="#fff4d4">
            {drawing}
            </g></svg>
            """;
    }

    // Colour separations. Keep broad, dark contours at the smallest scale.
    private const string Ink = "303f3d", Clay = "c55b37", Brick = "943f2d", Paper = "fff4d4",
        Blue = "497b89", Shadow = "afc5ba", Gold = "f4b847", Green = "528064", Light = "99b863";
    private static string Path(string d, string color, int weight = 2) =>
        $"<path d='{d}' fill='#{color}' stroke-width='{weight}'/>";
    private static string Line(string d, string color = Ink, int weight = 2) =>
        $"<path d='{d}' fill='none' stroke='#{color}' stroke-width='{weight}'/>";
    private static string Group(string transform, string content) => $"<g transform='{transform}'>{content}</g>";
    private static string Row(int x, int y, int count, int spacing, string motif)
    {
        var s = new StringBuilder();
        for (int i = 0; i < count; ++i) s.Append(Group($"translate({x + spacing * i} {y})", motif));
        return s.ToString();
    }

    private static string Tree(int x, int y, int scale, string color = Green) =>
        Group($"translate({x} {y}) scale(0.{scale})",
            Path("M-2 0L-4-21H4L2 0Z", "916046") +
            Path("M-5-13Q-23-14-18-29Q-21-42-11-46Q-4-62 6-54Q15-52 15-38Q27-22 14-16Q9-9-5-13Z",color) +
            Path("M-15-28Q-19-40-9-44Q-7-54 3-52L7-45Q-3-47-6-35Z", "c7cf79",0) +
            Line("M0-5V-36M0-18L-10-28M0-23L9-33"));

    private static string Flags => Line("M5 66Q43 53 60 12Q74 51 115 62",Ink,1) +
        Path("M14 62L22 58L25 67L18 70ZM82 42L89 48L83 55L77 49Z",Blue,1) +
        Path("M24 57L32 51L36 60L29 64ZM91 49L99 54L94 62L87 57Z",Clay,1) +
        Path("M34 49L41 42L46 49L40 56ZM101 55L109 59L106 68L97 63Z",Gold,1) +
        Path("M42 40L48 32L54 37L48 46ZM73 31L80 40L74 46L67 37Z",Green,1);

    private static string Dome =>
        Path("M10 91L12 82H22V75H30V70H90V75H98V82H108L110 91Z",Paper) +
        Path("M12 86H108V91H10ZM22 77H98V81H22Z",Shadow,0) +
        Path("M24 70Q31 45 58 44Q87 42 96 70Z", "ffffed",3) +
        Path("M61 46Q80 51 79 69H94Q89 49 61 46Z",Shadow,0) +
        Path("M25 68H95V74H25Z",Gold) +
        Path("M47 47V32H73V47Z",Gold) + Line("M50 38Q54 35 58 39M62 39Q66 35 70 38M60 40L59 43",Ink,2) +
        Path("M47 30L59 7L73 30Z",Gold) + Line("M53 22H67M56 17H64M50 27H70",Brick,1) +
        Path("M50 10Q60 1 70 10L60 13Z",Gold) + Line("M60 3V8") + Flags +
        Line("M8 92H112M46 91L52 76H68L74 91",Ink,2) + Line("M52 81H68M50 86H70",Ink,1);

    private static string Roof(string color) =>
        Path("M-46 0Q-24-2-12-18H12Q24-2 46 0L50-3L45 5Q0 10-45 5L-50-3Z",color,3) +
        Line("M-42 1Q0 6 42 1",Gold,2) + Line("M-15-15L-31-3M15-15L31-3M-5-14L-12-3M5-14L12-3",Ink,1);

    private static string Pagoda(bool gilt) =>
        Path("M8 93L14 83H27V53H39V31H81V53H93V83H106L112 93Z",gilt ? Brick : Clay) +
        Row(32,60,5,12,Path("M0 0H7V23H0Z",Ink,1)+Line("M0 5H7",Gold,1)) +
        Row(42,33,3,15,Path("M0 0H6V12H0Z",Ink,1)) +
        Group("translate(60 51)",Roof(gilt ? "edaa3b" : "a9442a")) +
        Group("translate(60 26) scale(.72)",Roof(gilt ? "ffcb57" : "ba5333")) +
        Path("M54 13L60 2L66 13Z",Gold) + Path("M19 84H101V89H108V94H12V89H19Z",gilt ? Shadow : "da9462") +
        Line("M23 89H97M53 83L48 93M67 83L72 93");

    private static string Windows => Path("M0 0H7V11H0Z",Ink,1)+Line("M1 1H6V6",Blue,2);
    private static string Arches => Path("M0 18V5Q5-4 10 5V18Z",Ink,1) + Line("M1 6H9",Gold,1);
    private static string House(int x, int bottom, int floors, string wall, string trim)
    {
        int h = 17 * floors + 6;
        var facade = Path($"M0 0V{h}H39V0Z",wall) + Path($"M39 0L50 5V{h}H39Z",trim) +
            Path("M-3 1V-4H41L53 1V5H39V1Z",Paper);
        for (int i = 0; i < floors; i++)
            facade += Row(4,5+i*17,3,12,Windows) + Line($"M1 {i*17+18}H38",trim,2);
        return Group($"translate({x} {bottom-h})",facade);
    }

    private static string Shop(int i)
    {
        string stripe = i == 0 ? Brick : i == 1 ? "286392" : "167366";
        string symbol = i switch
        {
            0 => Path("M31 50L48 23L57 35L68 17L90 50Z",Blue) +
                Path("M40 37L48 23L54 32L48 30ZM56 36L68 17L80 35L69 30L65 35L63 30Z",Paper,1),
            1 => Path("M45 45V25Q45 19 52 17V11H61V17Q68 19 68 25V45Z",stripe) +
                Path("M50 11V7H63V11ZM45 28H68V35H45Z",Paper) + Line("M62 14Q86 10 80 39",Ink,3),
            _ => Path("M38 31Q48 26 46 17L55 19L62 15L70 19Q64 25 77 31Z",Gold) +
                Path("M36 29H81L74 48H44Z","d18837")+Line("M41 35H77M44 41H75M49 31L53 47M68 31L64 47",Brick)
        };
        return (i == 0 ? House(12,90,4,"ce7650",Brick) : i == 1 ? House(58,90,4,Paper,Blue) : House(9,90,3,"dec58e",Clay)) +
            Path("M25 40H95V91H25Z",i == 2 ? "eac882" : Clay) +
            Row(29,66,4,17,Arches) + Path("M20 41H100V51H20Z",stripe) + symbol +
            Path("M23 50H97L105 65H15Z",Paper) +
            Row(20,50,5,16,Path("M1 0H9V15Q5 21 0 15Z",stripe,1)) +
            Path("M45 89V71H71V89Z",Ink) + Line("M58 72V88M15 92H104",Gold,2) +
            Path("M25 81H41V90H25ZM76 81H94V90H76Z",Gold) + Line("M17 93H104",Ink,3);
    }

    private static string Palace(bool garden)
    {
        var pavilion = Path("M0 0V-36H22V0Z",Paper) + Row(3,-27,2,10,Windows) +
            Path("M-3-35L4-45H18L25-35Z",garden ? Brick : Blue) + Row(6,-18,1,1,Arches);
        return Path("M9 89V46H111V89Z",Paper) + Row(13,52,8,12,Windows) +
            Row(13,68,8,12,Arches) + Line("M9 66H111M8 89H112",Brick,3) +
            Path("M6 46V41H114V46Z",Shadow) +
            (garden ? Group("translate(11 89) scale(1.28)",pavilion) + Group("translate(81 89) scale(1.28)",pavilion)
                : Path("M34 48L60 25L86 48Z",Paper,3) + Path("M49 43L60 34L71 43Z",Gold) +
                  Row(37,51,5,11,Path("M-2 0H6L4 4V33L6 36H-2L0 33V4Z",Paper,1)) +
                  Line("M32 89H88M29 93H91",Ink,3));
    }

    private static string Spire => Path("M-10 0L-9-16L-2-36H2L9-16L10 0Z","d6ae79") +
        Line("M-6-22H6M-9-14H9M-10-5H10M0-28V0",Brick) + Path("M-4-35L0-43L4-35Z",Gold);
    private static string Cut(int i)
    {
        string drawing = i switch
        {
            0 or 1 or 2 => Shop(i),
            3 => House(63,90,3,Clay,Brick) + Tree(103,93,66) + Group("translate(-1 3) scale(.96)",Pagoda(false)),
            4 => Dome,
            5 => Path("M4 85Q54 54 116 84L102 93H16Z", Light) +
                Tree(64,74,99) + Tree(29,88,91,Light) + Tree(90,89,86) +
                Path("M37 95L62 79L51 74L62 69L65 74L75 80L57 95Z",Paper,1) +
                Line("M74 82H95M76 78H94M78 81V86M91 81V86",Brick,3),
            6 => Path("M8 89V48H105V89Z",Clay) + Path("M13 58H99V86H13Z",Blue) +
                Row(18,59,9,9,Line("M0 0V28",Paper,3)) +
                Path("M3 61H99L115 69H11ZM18 47H94L91 40H21Z",Paper) + Line("M9 90H110",Ink,4) +
                Path("M11 28L37 28L24 14L33 13L58 23L89 15L80 10L85 7L103 15L98 23L62 31L42 43L35 42L42 32L18 34Z",Paper),
            7 => House(14,86,3,Clay,Brick) + House(63,87,3,"db9460",Brick) + Flags +
                Path("M7 64L16 50H51L58 64ZM64 62L69 53H106L113 62Z",Gold) +
                Row(10,67,4,10,Path("M0 0H9V22L5 19L0 23Z",Clay,1)+Line("M1 5H8",Gold)) +
                Row(68,65,4,10,Path("M0 0H9V23L5 20L0 24Z",Blue,1)+Line("M1 5H8",Paper)),
            8 => House(12,90,4,"d98c60",Brick) + House(58,90,3,"d6b88a",Clay) +
                Path("M9 63H100V90H9Z",Paper) + Row(14,68,6,14,Arches) +
                Path("M6 59H103L110 65H6Z",Brick) + Line("M6 91H107",Ink,3),
            9 => Tree(30,92,54) + Tree(86,92,63,Light) +
                Path("M39 93L42 86H48L52 28H68L72 86H78L81 93Z",Paper,3) +
                Path("M62 30H67L71 86H63Z",Shadow,0) + Row(0,0,1,1,Line("M51 43H69M50 58H70M49 73H71M44 86H76",Ink,1)) +
                Line("M58 35V38M58 48V52M58 63V67M57 78V83",Ink,3) +
                Path("M49 25V17Q61 6 71 17V25Z",Blue) + Path("M44 24H76L71 30H49ZM46 16L60 6L74 16Z",Paper) +
                Line("M60 2V8",Brick,3)+Line("M54 18V23M60 18V23M66 18V23",Gold),
            10 => Palace(false),
            11 => Palace(true) + Tree(15,93,63) + Tree(107,92,74,Light),
            12 => House(44,81,4,Paper,Blue) + House(14,91,2,Paper,Blue) +
                Line("M44 23H84M44 43H84M13 54H54",Blue,4) + Tree(94,92,74),
            13 => Path("M3 93Q15 84 27 64L61 42L92 70L117 93Z",Green) +
                Tree(19,91,60,Light) + Tree(98,91,72) +
                Group("translate(22 0) scale(.64)",Dome) + Row(29,64,2,62,Spire) +
                Path("M37 95L56 60H66L81 95Z",Paper) + Line("M45 89H75M49 82H71M52 75H69M55 68H66",Brick),
            14 => Tree(98,86,73) + Group("translate(6 -1) scale(.86)",Pagoda(true)) +
                Line("M6 89Q23 82 53 89T112 89M19 95Q39 89 53 95T103 95",Blue,4),
            15 => Group("translate(60 58) scale(1.2)",Spire) + Row(26,65,2,68,Spire) +
                Row(42,58,2,36,Group("scale(.72)",Spire)) + Path("M15 90V60H105V90Z","d7b47e") +
                Row(21,66,6,14,Arches) + Path("M10 60H110L106 65H14ZM9 85H111V91H9Z",Paper) +
                Line("M3 94H117",Ink,3),
            16 => House(10,90,3,"9fc5c7",Blue) +
                Path("M48 90V18L83 6L103 21V90Z",Blue) + Path("M48 90V18L83 6V90Z","8cc5c3") +
                Row(53,20,4,8,Line("M0 0V66",Paper)) +
                Line("M48 30L83 20L103 31M48 44L83 35L103 44M48 58L83 50L103 57M48 73L83 66L103 72",Ink) +
                Tree(98,93,55,Light),
            17 => House(56,84,3,"d6a57f",Clay) + House(16,90,2,"eec391",Brick) +
                Path("M11 53L24 40H53L64 53Z",Clay) + Tree(90,92,56) +
                Line("M60 27V18M75 27V18M92 27V18M57 21H95",Ink,2),
            18 => Path("M11 88V43H109V88Z",Clay) + Row(17,51,7,13,Windows) +
                Row(15,68,7,13,Arches) + Path("M5 44L12 35H108L115 44Z",Gold) +
                Path("M38 36V22H82V36Z",Paper) + Row(44,26,3,13,Path("M0 0H6V9H0Z",Blue,1)) +
                Group("translate(60 21) scale(.63)",Roof(Gold)) + Path("M56 10L60 2L64 10Z",Gold) +
                Path("M39 88V48H81V88Z",Brick) + Row(43,55,3,14,Windows) +
                Path("M50 88V70H70V88Z",Blue) + Line("M7 90H113M39 49H81",Gold,4) +
                Line("M42 66V89M48 66V89M72 66V89M78 66V89",Clay,3) +
                Path("M42 93L46 88H74L78 93Z",Shadow),
            _ => throw new ArgumentOutOfRangeException(nameof(i))
        };
        return "<ellipse cx='60' cy='91' rx='53' ry='6' fill='#8d6c42' stroke='none' opacity='.26'/>" + drawing;
    }

    // A decorative Himalayan skyline outside the navigable street plan.
    private const string Ridge = """
        <g stroke="none">
        <circle cx="182" cy="47" r="38" fill="#ecad59"/>
        <path fill="#aec7b6" d="M0 82L45 53L58 59L103 26L122 48L142 42L187 65L286 28L324 49L389 29L411 49L433 42L495 71L531 81Z"/>
        <path fill="#548388" d="M4 88L70 67L104 49L125 55L148 33L165 37L211 6L235 37L245 32L276 55L325 18L382 66L422 61L485 87Z"/>
        <path fill="#fff8dc" d="M125 55L148 33L165 37L211 6L235 37L245 32L276 55L245 44L242 48L232 42L222 52L221 35L210 17L204 43L191 38L174 59L178 41L165 50L149 40L142 53L135 50ZM283 51L325 18L364 51L338 41L335 46L325 29L310 51L309 42Z"/>
        <path fill="#305b64" d="M90 79L148 51L171 65L198 45L204 55L211 30L224 63L241 49L275 69L320 40L307 62L321 56L329 43L341 61L359 57L410 83Z"/>
        <path fill="#87a882" d="M0 95Q61 60 115 72T218 72T341 73Q404 56 468 76L544 90Z"/>
        <path fill="#d2d3a4" d="M2 98Q64 79 145 87T278 85T403 84T550 93L522 98Z"/>
        </g>
        <path d="M63 29h53M40 35h52M366 29h80M418 24h52M173 67h61M200 72h61" stroke="#fff7dd" stroke-width="3"/>
        <path d="M251 18q6-3 10 3q3-7 10-7M274 28q4-2 7 2q4-6 9-5M118 13q6-2 8 2q3-5 9-5" fill="none"/>
        """;
}
