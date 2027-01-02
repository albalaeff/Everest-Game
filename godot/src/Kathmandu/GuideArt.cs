using Godot;
using System;
using System.Collections.Generic;
using System.Text;

namespace Everest.Kathmandu;

/// <summary>Original guide artwork. Street symbols, nearby rows and the map
/// share a bold silhouette. Only the large destination card needs fine detail.</summary>
internal sealed class GuideArt
{
    private readonly Dictionary<(int Site, bool Compact), Texture2D> _prints = [];
    internal Texture2D Symbol(int site) => Texture(site, true);
    internal Texture2D Portrait(int site) => Texture(site, false);
    internal Texture2D Skyline => Texture(-1, false);

    private Texture2D Texture(int number, bool compact)
    {
        var key = (number, compact);
        if (_prints.TryGetValue(key, out var print)) return print;
        using var image = new Image();
        var status = image.LoadSvgFromString(Svg(number, compact), compact ? 2 : 3);
        if (status != Error.Ok) throw new InvalidOperationException($"Guide print {number}: {status}");
        image.FixAlphaEdges();
        image.GenerateMipmaps();
        return _prints[key] = ImageTexture.CreateFromImage(image);
    }

    internal static string Svg(int number, bool compact)
    {
        int w = number == -1 ? 550 : 120;
        string drawing = number == -1 ? Ridge : compact ? SmallCut(number) : Cut(number);
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="100" viewBox="0 0 {w} 100">
            <g stroke="#{Ink}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" fill="#{Paper}">
            {drawing}
            </g></svg>
            """;
    }

    // Colour separations. Keep broad, dark contours at the smallest scale.
    private const string Ink = "183b40", Clay = "d16038", Brick = "9c3928", Paper = "fff6db",
        Snow = "fffef2", Ocean = "17566b",
        Blue = "39778a", Shadow = "a4c4bc", Gold = "ffbd42", Green = "397b5d", Light = "95bb57";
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

    // The cream edge separates each silhouette from streets and roofs without
    // a circular badge. At 24 px, five units on this grid are one screen pixel.
    private static string Shape(string d, string color) =>
        $"<path d='{d}' fill='#{Paper}' stroke='#{Paper}' stroke-width='11'/>" + Path(d, color, 4);

    // One continuous outline mirrored about x = 60. Rotate the whole aircraft,
    // including its cockpit, so the rounded nose always follows the fuselage.
    private static string Airliner =>
        Shape("M60 6C65 6 68 14 68 21V29L104 44V51L68 44L65 79L73 87V94L60 90L47 94V87L55 79L52 44L16 51V44L52 29V21C52 14 55 6 60 6Z", Ocean) +
        Path("M60 9Q65 12 65 24V43L62 77H58L55 43V24Q55 12 60 9Z", Snow, 0) +
        Path("M55 21Q60 17 65 21V25Q60 22 55 25Z", Ink, 0) +
        Path("M18 45L26 42V51L18 49ZM102 45L94 42V51L102 49ZM57 79H63L60 89Z", Gold, 0);

    private static string Terminal =>
        Path("M15 88L19 42H30L34 88Z", Paper, 3) +
        Path("M13 42L9 29H40L36 42Z", Blue, 3) +
        Path("M8 30L15 24H34L41 30Z", Clay) +
        Line("M24 23V14M16 45H33", Ink, 3) + Line("M20 32V39M29 32V39", Paper) +
        Path("M10 91V63H110V91Z", Brick, 3) +
        Path("M14 88V68H106V88Z", Blue) +
        Row(20,69,9,10,Line("M0 0V18",Paper,3)) +
        Path("M6 65L15 56H105L114 65Z", Paper, 3) +
        Path("M43 90V74H77V90Z", Ink) + Line("M60 77V89", Paper) +
        Path("M37 75L43 69H77L83 75Z", Gold) + Line("M7 92H113", Ink, 4) +
        Group("translate(72 28) rotate(49) scale(.61) translate(-60 -50)", Airliner);

    private static string Storefront(int i)
    {
        string stripe = i switch { 0 => "b83c2b", 1 => "22628b", _ => "137261" };
        string sign = i switch
        {
            0 => Shape("M17 47L42 15L54 28L71 7L103 47Z", Ocean) +
                 Path("M34 29L42 18L50 30L42 27ZM55 31L71 10L86 30L73 24L68 29L64 25Z", Snow, 0),
            1 => Shape("M42 47V29Q42 20 53 17V9H67V17Q78 20 78 29V47Z", stripe) +
                 Line("M51 10H69M67 16Q91 12 88 36", Ink, 5) + Line("M45 31H75", Snow, 6),
            _ => Shape("M29 22H42Q43 7 56 13Q70 1 76 19L91 20L83 46H37Z", Gold) +
                 Line("M33 24H88M42 34H78", Brick, 5)
        };
        return sign + Shape("M23 43H97L107 62L99 69V91H21V69L13 62Z", stripe) +
            Path("M24 69H96V89H24Z", Ink, 0) + Path("M28 73H45V84H28ZM75 73H92V84H75Z", Gold, 0) +
            Path("M37 45H50L47 63Q39 70 31 63ZM70 45H83L89 63Q81 70 73 63Z", Snow, 0) +
            Line("M18 65Q26 70 32 65Q40 72 48 65Q60 72 72 65Q80 72 88 65Q94 70 102 65", Ink, 3) +
            Line("M54 88V73H66V88", Paper, 3);
    }

    private static string Temple(bool gilt)
    {
        string tile = gilt ? Gold : Clay;
        return Shape("M60 7L67 19Q75 31 99 32L91 40H79V45Q89 54 111 53L103 63H92V81H101L105 89H15L19 81H28V63H17L9 53Q31 54 41 45V40H29L21 32Q45 31 53 19Z", Ink) +
            Path("M60 12Q72 32 93 33Q60 40 27 33Q48 32 60 12ZM44 44H76Q86 55 104 56Q60 64 16 56Q34 55 44 44Z", tile, 0) +
            Line("M55 23L46 31M49 49L38 56", Paper, 3) +
            Line("M33 65V81M47 66V81M73 66V81M87 65V81", gilt ? Clay : Gold, 6) +
            Line("M23 85H97", gilt ? Shadow : "df9560", 5) +
            (gilt ? Line("M16 93Q29 88 45 93T75 93T105 93", Blue, 5) : "");
    }

    private static string StupaSymbol =>
        Shape("M60 6L76 36V47Q93 52 97 72H104V82H111V91H9V82H16V72H23Q27 52 44 47V36Z", Snow) +
        Path("M60 47Q82 52 83 72H95Q89 49 60 47ZM19 76H101V82H19Z", Shadow, 0) +
        Path("M59 8H61L75 35V48H45V35Z", Gold, 4) +
        Line("M49 32H71M55 22H65M49 41L54 40M66 40L71 41", Ink, 4) +
        Line("M21 74H99M14 83H106", Ink, 4) + Path("M51 74H69L75 90H45Z", Paper, 3) +
        Line("M10 60Q35 51 50 25M70 25Q85 51 110 60", Brick, 4);

    private static string SmallCut(int i) => i switch
    {
        0 or 1 or 2 => Storefront(i),
        3 => Temple(false),
        4 => StupaSymbol,
        // A single broad canopy reads clearly in the narrow gap next to Ason.
        5 => Shape("M48 77Q11 77 15 49Q16 32 32 29C38 0 83 0 88 30Q109 37 105 58Q102 75 70 77L72 89H48Z", "43835b") +
            Path("M23 51Q25 35 39 35Q46 7 71 17Q63 32 52 34Q48 50 23 51Z", "b2cf68", 0) +
            Line("M60 88V36M60 60L39 46M60 68L82 48M32 90H88", Ink, 7),
        // The road arrives from the west. Leave space inside the print for
        // the pickup locator without moving the site, hit box or route.
        6 => Group("translate(77 49) rotate(35) scale(.9) translate(-60 -50)", Airliner),
        // Brocade panels hanging beneath the cloth market canopy.
        7 => Shape("M24 18H96L110 42L101 49V87L84 81L73 88L60 80L47 88L36 81L19 87V49L10 42Z", Brick) +
            Path("M21 44H48V84L35 77L21 84Z", Clay, 3) + Path("M72 44H99V84L85 77L72 84Z", Ocean, 3) +
            Path("M47 43H73V85L60 78L47 85Z", Gold, 4) +
            Path("M12 42L25 19H95L108 42Z", "e39734", 4) +
            Line("M36 23L29 39M60 23V39M84 23L91 39M27 56H40M80 56H93", Snow, 5),
        8 => Shape("M13 88V18H58V31H99V49H108V88Z", Clay) +
            Line("M26 30V39M44 30V39M73 40H89", Ink, 7) +
            Path("M12 53H106V86H12Z", Paper, 4) +
            Row(19,62,3,29,Path("M0 24V9A11 11 0 0 1 22 9V24Z", Ink)) +
            Line("M10 50H110", Brick, 7),
        9 => Shape("M60 7L79 22V34H71L75 78H85V90H35V78H45L49 34H41V22Z", Snow) +
            Path("M42 23L60 8L78 23Z", Gold, 3) + Line("M43 32H77M48 80H72", Ink, 6) +
            Line("M59 44V48M59 61V65", Ocean, 7),
        10 => Shape("M11 89V79H17V44H10V34H32L60 11L88 34H110V44H103V79H109V89Z", Paper) +
            Path("M23 43L60 13L97 43Z", Snow, 4) + Path("M46 36L60 24L74 36Z", Gold, 3) +
            Path("M18 47H102V78H18Z", Ocean, 3) + Row(26,50,5,17,Line("M0 0V26", Snow, 8)) +
            Line("M14 81H106", Ink, 5),
        11 => Shape("M11 88V37L22 18H39L49 36H71L81 18H98L109 37V88Z", Paper) +
            Path("M12 37L23 18H38L49 37ZM71 37L82 18H97L108 37Z", Brick, 4) +
            Path("M44 42H76V86H44Z", Ocean, 3) + Line("M30 49V60M90 49V60", Ink, 8) +
            Line("M55 55V78M65 55V78", Paper, 5) +
            Path("M10 88Q5 62 23 65Q37 68 38 88ZM82 88Q84 63 100 65Q114 65 110 88Z", Green, 4),
        12 => Shape("M13 89V46H45V16H93V89Z", Snow) +
            Path("M13 47H59V88H13Z", Paper, 4) + Line("M11 45H62M43 15H95M47 42H91", Ocean, 7) +
            Line("M25 60V68M43 60V68M60 27V33M79 27V33M75 54V68", Ink, 8) +
            Path("M86 89Q72 69 87 56Q106 41 109 66Q115 83 99 89Z", Light, 4),
        13 => Shape("M7 89L24 53L45 40L60 7L75 40L96 53L113 89Z", Green) +
            Path("M25 60Q27 37 60 35Q93 37 95 60Z", Snow, 4) +
            Path("M46 39L60 8L74 39Z", Gold, 4) +
            Path("M34 90L52 59H68L86 90Z", Paper, 4) + Line("M48 79H72M53 69H67", Brick, 4) +
            Path("M18 67L26 34L35 67ZM85 67L94 34L102 67Z", Gold, 4),
        14 => Temple(true),
        15 => Shape("M11 89V79H16V52L30 22L42 47L60 7L78 47L90 22L104 52V79H109V89Z", "dfad71") +
            Line("M15 54H105M15 81H105M50 37H70M55 24H65", Brick, 5) +
            Row(23,62,3,28,Path("M0 17V7Q9-7 18 7V17Z", Ink, 3)) +
            Line("M60 36V47", Paper, 4),
        16 => Shape("M11 89V46H43V23L79 8L105 27V89Z", Blue) +
            Path("M43 89V23L79 8V89Z", "83ced2", 4) + Line("M60 23V85M26 56V77", Snow, 5) +
            Line("M44 43L79 31L103 45M44 63L79 53L103 65", Ink, 4),
        17 => Shape("M13 89V51L31 34H54V22H96V89Z", Clay) +
            Path("M54 23H96V88H54Z", "df9862", 4) +
            Line("M50 21H101M67 34V42M84 34V42M67 55V64M84 55V64", Ink, 6) +
            Path("M10 54L26 34H49L65 54Z", Brick, 4) +
            Path("M26 86V67H45V86Z", Ink) + Tree(96,92,66),
        18 => Shape("M11 89V47L20 35H40V27H30L60 8L90 27H80V35H100L109 47V89Z", Clay) +
            Path("M26 26Q48 23 60 9Q72 23 94 26ZM10 48L19 35H101L110 48Z", Gold, 4) +
            Path("M44 88V52H76V88Z", Brick, 4) + Path("M52 88V66H68V88Z", Ocean, 3) +
            Line("M22 59V68M34 59V68M86 59V68M98 59V68", Ink, 6) +
            Line("M50 56H70M15 85H38M82 85H105", Gold, 4),
        _ => throw new ArgumentOutOfRangeException(nameof(i))
    };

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
        Path("M24 70C28 52 43 44 60 44C77 44 92 52 96 70Z",Snow,3) +
        Path("M61 46Q80 51 79 69H94Q89 49 61 46Z",Shadow,0) +
        Path("M25 68H95V74H25Z",Gold) +
        Path("M47 47V32H73V47Z",Gold) + Line("M50 38Q54 35 58 39M62 39Q66 35 70 38M60 40L59 43",Ink,2) +
        Path("M47 30L60 7L73 30Z",Gold) + Line("M53 22H67M56 17H64M50 27H70",Brick,1) +
        Path("M50 10Q60 1 70 10L60 13Z",Gold) + Line("M60 3V8") + Flags +
        Line("M8 92H112M46 91L52 76H68L74 91",Ink,2) + Line("M52 81H68M50 86H70",Ink,1);

    private static string Roof(string color) =>
        Path("M-46 0Q-24-2-12-18H12Q24-2 46 0L50-3L45 5Q0 10-45 5L-50-3Z",color,3) +
        Path("M-42 0Q0 6 42 0L39 4Q0 9-39 4Z", Ink,0) +
        Line("M-42 1Q0 6 42 1",Gold,2) + Line("M-15-15L-31-3M15-15L31-3M-5-14L-12-3M5-14L12-3",Ink,1);

    private static string Pagoda(bool gilt) =>
        Path("M8 93L14 83H27V53H39V31H81V53H93V83H106L112 93Z",gilt ? Brick : Clay) +
        Row(32,60,5,12,Path("M0 0H7V23H0Z",Ink,1)+Line("M0 5H7",Gold,1)) +
        Row(42,33,3,15,Path("M0 0H6V12H0Z",Ink,1)) +
        Group("translate(60 51)",Roof(gilt ? "edaa3b" : "a9442a")) +
        Group("translate(60 26) scale(.72)",Roof(gilt ? "ffcb57" : "ba5333")) +
        Path("M54 13L60 2L66 13Z",Gold) + Path("M19 84H101V89H108V94H12V89H19Z",gilt ? Shadow : "da9462") +
        Line("M23 89H97M53 83L48 93M67 83L72 93");

    private static string Windows => Path("M0 0H7V11H0Z",Ink,1) + Path("M1 1H6V5H1Z",Blue,0) + Line("M-1 12H8",Paper,1);
    private static string Arches => Path("M0 18V5Q5-4 10 5V18Z",Ink,1) + Line("M1 6H9",Gold,2) + Line("M2 9V16","456366",1);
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
            Path("M23 50H32L26 65Q21 71 15 65ZM40 50H49L47 65Q42 71 36 65ZM55 50H65V65Q60 71 55 65Z" +
                "M71 50H80L84 65Q78 71 73 65ZM88 50H97L105 65Q99 71 94 65Z", stripe, 1) +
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
            6 => Terminal,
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
                Path("M11 53L24 40H53L64 53Z",Brick,3) + Line("M15 55H62",Gold,2) + Tree(90,92,56) +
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
        return "<ellipse cx='60' cy='92' rx='54' ry='6' fill='#906335' stroke='none' opacity='.24'/>" + drawing;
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
