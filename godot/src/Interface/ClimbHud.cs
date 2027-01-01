using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The climb's own screen (#406, docs/design/godot-interface.md → The climb's screen): the mountain
/// fills it, and what a climber would glance at sits at its edges, each part on its own dark plate
/// (<see cref="Plate"/>), since the mountain behind is mostly white. Pictures in place of
/// words wherever a picture says it: top left, the instruments, each by its glyph, as a watch shows
/// them: the mountain's clock, the altitude, the oxygen's flow once the mask is on; under them the
/// sun on the Icefall's ice, red once it's there. Bottom left, the keys: the one to press now on the
/// rope's orange with what it does, the others each beside the glyph of its job. At the bottom, what
/// Pemba says, as a film's subtitles. Top right, a coach's card, its steps ticked off as they're
/// done. A thing in the world can be marked with a ring and its name. Sheets (the pack, the
/// self-check) open over the right of it, and the climb goes on behind them.
/// </summary>
public sealed partial class ClimbHud : Control
{
    private Words _words = Words.In(Language.English);
    private HudReadings? _readings;
    private IReadOnlyList<KeyPrompt> _now = [];
    private IReadOnlyList<KeyPrompt> _standing = [];
    private (string Who, string Said)? _said;
    private CoachView? _coach;
    private CoachView? _tip;
    private IReadOnlyList<MarkView> _mark = [];

    private readonly VBoxContainer _instruments = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly VBoxContainer _keys = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly VBoxContainer _subtitle = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly MarginContainer _cardHolder = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Marks _marks = new();
    private readonly Control _sheets = new() { MouseFilter = MouseFilterEnum.Ignore };
    private Label? _clock;
    private Label? _altitude;
    private Label? _flow;
    private Gauge? _bottle;
    private Label? _status;
    private Plate? _sunPlate;
    private TextureRect? _sunGlyph;
    private TextureRect? _hurry;
    private (bool Oxygen, bool Sun)? _built;

    /// <summary>Whether the mouse turned the look before a sheet opened, and takes it again once the
    /// sheet closes.</summary>
    private bool _mouseWasCaptured;

    /// <summary>The sheet open over the climb, if any.</summary>
    public Sheet? Open { get; private set; }

    public Words Words => _words;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        foreach (var child in new Control[] { _marks, _instruments, _keys, _subtitle, _cardHolder })
        {
            AddChild(child);
            HudVisibility.Follow(child, shown => child.Visible = shown);
        }
        // The pack, body check and ice-coach choices still need to take input.
        AddChild(_sheets);
        _marks.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _sheets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _subtitle.Alignment = BoxContainer.AlignmentMode.End;
        _keys.Alignment = BoxContainer.AlignmentMode.End;
        Fit();
        GetViewport().SizeChanged += Fit;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Fit;
    }

    /// <summary>Speaks <paramref name="words"/>' language from now on.</summary>
    public void Speak(Words words)
    {
        _words = words;
        _built = null;
        Build();
        Open?.Rebuild(this);
    }

    /// <summary>The instruments read <paramref name="readings"/>: their numbers change in place.</summary>
    public void Read(HudReadings readings)
    {
        _readings = readings;
        if (_built != (readings.Oxygen is not null, readings.Sun is not null))
        {
            BuildInstruments();
        }
        _clock!.Text = Readouts.Clock(readings.Hour);
        _altitude!.Text = Readouts.Altitude(_words.Language, readings.Altitude);
        if (readings.Oxygen is { } oxygen)
        {
            _flow!.Text = _words.Language.Write(Math.Round(oxygen.Flow, 1));
            _bottle!.Show(oxygen.Bottle);
        }
        if (readings.Sun is { } sun)
        {
            var (hours, minutes) = Readouts.Span(sun.Hours);
            var time = hours > 0
                ? _words.Hud.Say("span.hours", ("hours", hours), ("minutes", minutes))
                : _words.Hud.Say("span.minutes", ("minutes", minutes));
            _status!.Text = _words.Hud.Say(sun.On ? "sun.on" : "sun.before", ("time", time));
            _sunPlate!.Warning = sun.On;
            _sunGlyph!.SelfModulate = (sun.On ? Palette.Snow : Palette.Sun).Paint();
            _hurry!.Visible = sun.On;
        }
    }

    /// <summary>The keys along the bottom left: those to press now, and the others.</summary>
    public void Keys(IReadOnlyList<KeyPrompt> now, IReadOnlyList<KeyPrompt> standing)
    {
        _now = now;
        _standing = standing;
        BuildKeys();
    }

    /// <summary>Someone's words as subtitles, or none.</summary>
    public void Say(string? who, string? said)
    {
        _said = who is null || said is null ? null : (who, said);
        BuildSubtitle();
    }

    /// <summary>A coach's card, or none: the ice tools' on a face of ice (#456), over the route
    /// coach's tip while it's up.</summary>
    public void Coach(CoachView? coach)
    {
        _coach = coach;
        BuildCard();
    }

    /// <summary>The route coach's card (#192), or none: shown while no other coach's card is up.</summary>
    public void Tip(CoachView? tip)
    {
        _tip = tip;
        BuildCard();
    }

    /// <summary>A thing marked in the world, or none.</summary>
    public void Mark(MarkView? mark) => Mark(mark is null ? [] : [mark]);

    /// <summary>The things marked in the world, if any.</summary>
    public void Mark(IReadOnlyList<MarkView> marks)
    {
        _mark = marks;
        _marks.Show(marks);
    }

    /// <summary>Opens <paramref name="sheet"/> over the right of the climb, closing the one open.</summary>
    public void Show(Sheet sheet)
    {
        if (Open is null)
        {
            // The pointer, to choose on the sheet with; the look stays where it was.
            _mouseWasCaptured = Input.MouseMode == Input.MouseModeEnum.Captured;
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        Close(false);
        Open = sheet;
        _sheets.AddChild(sheet);
        sheet.Rebuild(this);
        sheet.Enter();
        Resay();
    }

    /// <summary>Closes the sheet open, if any, and gives the mouse back to the look if it had it.</summary>
    public void Close() => Close(true);

    private void Close(bool mouse)
    {
        if (Open is null)
        {
            return;
        }
        var sheet = Open;
        Open = null;
        if (sheet is PackSheet)
        {
            // The pack stays on screen for the slide out. Its tiles must stop taking input now.
            sheet.FocusBehaviorRecursive = FocusBehaviorRecursiveEnum.Disabled;
            sheet.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled;
        }
        sheet.Leave(() => sheet.QueueFree());
        if (mouse && _mouseWasCaptured)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
        Resay();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged && IsInsideTree())
        {
            Place();
        }
    }

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        Theme = GameTheme.Build(InterfaceScale.Of(size.X, size.Y));
        _built = null;
        Build();
        Place();
    }

    private void Build()
    {
        BuildInstruments();
        if (_readings is { } readings)
        {
            Read(readings);
        }
        BuildKeys();
        BuildSubtitle();
        BuildCard();
        _marks.Show(_mark);
    }

    private int Constant(string name) => GetThemeConstant(name, GameTheme.Hud);

    /// <summary>How wide the subtitles may run: the theme's width, or what a sheet leaves of the
    /// screen beside it, less the edges.</summary>
    private float SaidWidth()
    {
        var width = (float)Constant("said_width");
        if (Open is null)
        {
            return width;
        }
        var left = GetViewportRect().Size.X - GetThemeConstant("width", GameTheme.Sheet);
        return Math.Max(0, Math.Min(width, left - 2 * Constant("left")));
    }

    /// <summary>The subtitles placed again, as a sheet opens or closes beside them.</summary>
    private void Resay()
    {
        Place();
        BuildSubtitle();
    }

    /// <summary>Stands everything where the theme says, at the screen's size.</summary>
    private void Place()
    {
        var left = Constant("left");
        var top = Constant("top");
        _instruments.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        _instruments.Position = new Vector2(left, top);

        _keys.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _keys.GrowVertical = GrowDirection.Begin;
        _keys.OffsetLeft = left;
        _keys.OffsetRight = left;
        _keys.OffsetTop = -Constant("keys_bottom");
        _keys.OffsetBottom = -Constant("keys_bottom");

        // Under the middle of what the sheet leaves of the mountain, while one is open.
        var width = SaidWidth();
        var shift = Open is null ? 0 : -GetThemeConstant("width", GameTheme.Sheet) / 2f;
        _subtitle.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        _subtitle.GrowHorizontal = GrowDirection.Both;
        _subtitle.GrowVertical = GrowDirection.Begin;
        _subtitle.OffsetLeft = shift - width / 2f;
        _subtitle.OffsetRight = shift + width / 2f;
        _subtitle.OffsetTop = -Constant("said_bottom");
        _subtitle.OffsetBottom = -Constant("said_bottom");

        var card = Constant("card_width");
        _cardHolder.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _cardHolder.GrowHorizontal = GrowDirection.Begin;
        _cardHolder.OffsetRight = -Constant("right");
        _cardHolder.OffsetLeft = -Constant("right") - card;
        _cardHolder.OffsetTop = top;
        _cardHolder.OffsetBottom = top;
    }

    private void BuildInstruments()
    {
        Clear(_instruments);
        var oxygen = _readings?.Oxygen is not null;
        var sun = _readings?.Sun is not null;
        _built = (oxygen, sun);
        _instruments.AddThemeConstantOverride("separation", Constant("plate_gap"));
        var plate = new Plate();
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Constant("gap"));
        plate.AddChild(row);
        _instruments.AddChild(plate);
        _clock = Instrument(row, "clock", null);
        row.AddChild(new Divider());
        _altitude = Instrument(row, "altitude", _words.Hud.Say("metres"));
        if (oxygen)
        {
            row.AddChild(new Divider());
            _flow = Instrument(row, "oxygen", _words.Hud.Say("flow"));
            _bottle = new Gauge { CustomMinimumSize = new Vector2(0, Math.Max(2, Constant("line"))) };
            ((VBoxContainer)_flow.GetParent().GetParent()).AddChild(_bottle);
        }
        // The sun on the ice: when it comes, and once it's there, for how long, on the warning's red,
        // with the glyph for "faster" beside it: keep moving.
        _sunPlate = new Plate(GameTheme.PlateSmall) { Visible = sun, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        var sunRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        sunRow.AddThemeConstantOverride("separation", Constant("small_gap") + Constant("small_gap") / 2);
        _sunGlyph = Icons.GlyphPicture("sun", Constant("icon"), Palette.Sun.Paint());
        sunRow.AddChild(_sunGlyph);
        _status = new Label { ThemeTypeVariation = GameTheme.Status, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        sunRow.AddChild(_status);
        _hurry = Icons.GlyphPicture("faster", Constant("key_icon"), Palette.Snow.Paint());
        _hurry.Visible = false;
        sunRow.AddChild(_hurry);
        _sunPlate.AddChild(sunRow);
        _instruments.AddChild(_sunPlate);
    }

    /// <summary>An instrument: its glyph, its number, and its unit beside the number.</summary>
    private Label Instrument(HBoxContainer row, string glyph, string? unit)
    {
        var instrument = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        instrument.AddThemeConstantOverride("separation", Constant("small_gap") + Constant("small_gap") / 2);
        instrument.AddChild(Icons.GlyphPicture(glyph, Constant("icon"), Palette.Ice.Paint()));
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", Constant("small_gap") / 2);
        var number = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        number.AddThemeConstantOverride("separation", Constant("small_gap") / 2);
        var reading = new Label { ThemeTypeVariation = GameTheme.Readout, MouseFilter = MouseFilterEnum.Ignore };
        number.AddChild(reading);
        if (unit is not null)
        {
            number.AddChild(Baseline.Unit(this, unit, GameTheme.Readout, GameTheme.ReadoutUnit));
        }
        column.AddChild(number);
        instrument.AddChild(column);
        row.AddChild(instrument);
        return reading;
    }

    private void BuildKeys()
    {
        Clear(_keys);
        _keys.AddThemeConstantOverride("separation", Constant("plate_gap"));
        foreach (var prompt in _now)
        {
            var plate = new Plate(GameTheme.PlateSmall) { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            plate.AddChild(KeyCaps.Pair(prompt.Key, prompt.Words, GameTheme.Prompt, now: true));
            _keys.AddChild(plate);
        }
        if (_standing.Count > 0)
        {
            var plate = new Plate(GameTheme.PlateSmall) { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", Constant("gap"));
            foreach (var prompt in _standing)
            {
                row.AddChild(prompt.Glyph is { } glyph
                    ? KeyCaps.Glyph(prompt.Key, glyph, Constant("key_icon"))
                    : KeyCaps.Pair(prompt.Key, prompt.Words, GameTheme.Hint));
            }
            plate.AddChild(row);
            _keys.AddChild(plate);
        }
    }

    private void BuildSubtitle()
    {
        Clear(_subtitle);
        if (_said is not { } said)
        {
            return;
        }
        var plate = new Plate { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", Constant("small_gap") / 2);
        column.AddChild(new Label { Text = said.Who, ThemeTypeVariation = GameTheme.Who, Uppercase = true, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
        var words = new Label
        {
            Text = said.Said,
            ThemeTypeVariation = GameTheme.Said,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        // A wrapping line has no width of its own: as wide as its words, up to the subtitles' width.
        var font = GetThemeFont("font", GameTheme.Said);
        var size = GetThemeFontSize("font_size", GameTheme.Said);
        var across = font.GetStringSize(said.Said, HorizontalAlignment.Left, -1, size).X + 2;
        var room = SaidWidth() - 2 * Constant("gap");
        words.CustomMinimumSize = new Vector2(Math.Min(across, room), 0);
        column.AddChild(words);
        plate.AddChild(column);
        _subtitle.AddChild(plate);
    }

    private void BuildCard()
    {
        Clear(_cardHolder);
        if ((_coach ?? _tip) is not { } coach)
        {
            return;
        }
        var card = new Plate { Warning = coach.Warning };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", Constant("small_gap") + 2);
        var topic = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        topic.AddThemeConstantOverride("separation", Constant("small_gap"));
        // On the warning's red, the glyph and what it's about in the snow's white.
        var ink = (coach.Warning ? Palette.Snow : Palette.Ice).Paint();
        topic.AddChild(Icons.GlyphPicture(coach.Glyph, Constant("key_icon"), ink));
        var about = new Label { Text = coach.Topic, ThemeTypeVariation = GameTheme.CardTopic, Uppercase = true, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        if (coach.Warning)
        {
            about.AddThemeColorOverride("font_color", ink);
        }
        topic.AddChild(about);
        column.AddChild(topic);
        column.AddChild(new CapsText(coach.Words, GameTheme.CardWords));
        if (coach.Steps.Count > 0)
        {
            column.AddChild(new Control { CustomMinimumSize = new Vector2(0, Constant("small_gap") / 2), MouseFilter = MouseFilterEnum.Ignore });
            var next = coach.Steps.ToList().FindIndex(step => !step.Done);
            for (var i = 0; i < coach.Steps.Count; i++)
            {
                var step = coach.Steps[i];
                var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                row.AddThemeConstantOverride("separation", Constant("small_gap") + 4);
                row.AddChild(new StepTick(step.Done, i == next, i + 1));
                var words = new CapsText(step.Words, GameTheme.StepWords, now: i == next) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                row.AddChild(words);
                row.Modulate = new Color(1, 1, 1, step.Done ? 0.5f : i == next ? 1f : 0.72f);
                column.AddChild(row);
            }
        }
        card.AddChild(column);
        _cardHolder.AddChild(card);
    }

    private static void Clear(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>A step's tick: a ring with its number, filled and ticked once it's done, the rope's
    /// orange round the one to do now.</summary>
    private sealed partial class StepTick : Control
    {
        private readonly bool _done;
        private readonly bool _now;
        private readonly int _number;

        public StepTick(bool done, bool now, int number)
        {
            _done = done;
            _now = now;
            _number = number;
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsVertical = SizeFlags.ShrinkBegin;
        }

        public override Vector2 _GetMinimumSize()
        {
            var size = GetThemeFontSize("font_size", GameTheme.StepWords) * 1.35f;
            return new Vector2(size, size);
        }

        public override void _Draw()
        {
            var size = Size.X;
            var centre = new Vector2(size / 2, size / 2);
            var radius = size / 2 - 1.5f;
            var width = Math.Max(1.5f, size / 14);
            if (_done)
            {
                DrawCircle(centre, radius, Palette.Ice.Paint());
                var ink = Palette.Night.Paint();
                DrawPolyline([centre + new Vector2(-radius * 0.45f, 0), centre + new Vector2(-radius * 0.1f, radius * 0.38f), centre + new Vector2(radius * 0.5f, -radius * 0.35f)], ink, width * 1.3f, true);
                return;
            }
            DrawArc(centre, radius, 0, Mathf.Tau, 48, (_now ? Palette.Rope : Palette.Hairline.WithAlpha(0.5)).Paint(), width, true);
            var font = GetThemeFont("font", GameTheme.StepWords);
            var fontSize = (int)(GetThemeFontSize("font_size", GameTheme.StepWords) * 0.78f);
            var text = _number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var textSize = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
            DrawString(font, new Vector2(centre.X - textSize.X / 2, centre.Y + fontSize * 0.36f), text, HorizontalAlignment.Left, -1, fontSize, Palette.Snow.Paint());
        }
    }

    /// <summary>A hairline between two instruments on their plate.</summary>
    private sealed partial class Divider : Control
    {
        public Divider()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override Vector2 _GetMinimumSize() => new(Math.Max(1, GetThemeConstant("line", GameTheme.Hud) / 2), GetThemeConstant("icon", GameTheme.Hud));

        public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), Palette.Hairline.Paint());
    }

    /// <summary>The marks on things in the world: a thin ring of the rope's orange round each thing, its
    /// name beside it on a dark pill, after the cap of the key to press there, if any. The pills are
    /// built again only when what they say changes, and moved with the things each frame.</summary>
    private sealed partial class Marks : Control
    {
        private IReadOnlyList<MarkView> _marks = [];
        private readonly List<(string Name, string? Key, PanelContainer Pill)> _pills = [];

        public Marks()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public void Show(IReadOnlyList<MarkView> marks)
        {
            _marks = marks;
            var same = _pills.Count == marks.Count && _pills.Zip(marks).All(pair => pair.First.Name == pair.Second.Name && pair.First.Key == pair.Second.Key);
            if (!same)
            {
                foreach (var (_, _, pill) in _pills)
                {
                    RemoveChild(pill);
                    pill.QueueFree();
                }
                _pills.Clear();
                foreach (var mark in marks)
                {
                    var pill = Pill(mark);
                    AddChild(pill);
                    _pills.Add((mark.Name, mark.Key, pill));
                }
            }
            Place();
            QueueRedraw();
        }

        public override void _Notification(int what)
        {
            if (what == NotificationThemeChanged && IsInsideTree() && _marks.Count > 0)
            {
                // A new scale: the pills built again at its sizes.
                var marks = _marks;
                _marks = [];
                foreach (var (_, _, pill) in _pills)
                {
                    RemoveChild(pill);
                    pill.QueueFree();
                }
                _pills.Clear();
                Show(marks);
            }
        }

        /// <summary>Each pill beside its ring, at the end of its leader, centred on the thing's height: to
        /// its right, or to its left on the right of the screen.</summary>
        private void Place()
        {
            var ring = GetThemeConstant("ring", GameTheme.Hud);
            var line = GetThemeConstant("line", GameTheme.Hud);
            for (var i = 0; i < _pills.Count && i < _marks.Count; i++)
            {
                var pill = _pills[i].Pill;
                var size = pill.GetCombinedMinimumSize();
                pill.Size = size;
                var away = ring + line * 2 + ring * 0.7f;
                pill.Position = _marks[i].At + (Leftward(_marks[i]) ? new Vector2(-away - size.X, -size.Y / 2) : new Vector2(away, -size.Y / 2));
            }
        }

        /// <summary>Whether a mark's name stands to its left: on the right of the screen.</summary>
        private bool Leftward(MarkView mark) => mark.At.X > Size.X * 0.62f;

        public override void _Draw()
        {
            var ring = GetThemeConstant("ring", GameTheme.Hud);
            var line = GetThemeConstant("line", GameTheme.Hud);
            var rope = Palette.Rope.Paint();
            // A dark halo under the ring and the dot, so they stand out on sunlit snow.
            var halo = Palette.Plate.WithAlpha(0.6).Paint();
            foreach (var mark in _marks)
            {
                if (mark.Toward is { } toward)
                {
                    // Off the screen: an arrowhead at its edge, pointing to the thing.
                    var side = new Vector2(-toward.Y, toward.X);
                    var tip = mark.At + toward * ring;
                    Vector2[] head = [tip - toward * ring * 1.3f + side * ring * 0.9f, tip, tip - toward * ring * 1.3f - side * ring * 0.9f];
                    DrawPolyline(head, halo, line * 3, true);
                    DrawPolyline(head, rope, line * 1.5f, true);
                }
                else
                {
                    DrawArc(mark.At, ring, 0, Mathf.Tau, 64, halo, line * 3, true);
                    DrawCircle(mark.At, line * 2.4f, halo);
                    DrawArc(mark.At, ring, 0, Mathf.Tau, 64, rope, line, true);
                    DrawCircle(mark.At, line * 1.4f, rope);
                }
                var way = Leftward(mark) ? -1 : 1;
                var from = mark.At + new Vector2(way * (ring + line * 2), 0);
                var leader = way * ring * 0.7f;
                DrawLine(from, from + new Vector2(leader, 0), halo, Math.Max(1, line / 2f) * 3, true);
                DrawLine(from, from + new Vector2(leader, 0), rope with { A = 0.85f }, Math.Max(1, line / 2f), true);
            }
        }

        /// <summary>A mark's pill: the cap of its key, if any, and its name in small capitals.</summary>
        private PanelContainer Pill(MarkView mark)
        {
            var fontSize = GetThemeFontSize("font_size", GameTheme.Mark);
            var pill = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            var style = new StyleBoxFlat { BgColor = Palette.Plate.Paint(), BorderColor = Palette.Hairline.Paint(), AntiAliasing = true };
            style.SetBorderWidthAll(1);
            style.SetCornerRadiusAll((int)(fontSize * 1.4f));
            style.ContentMarginLeft = style.ContentMarginRight = fontSize * 0.8f;
            style.ContentMarginTop = style.ContentMarginBottom = fontSize * 0.45f;
            if (mark.Key is not null)
            {
                style.ContentMarginLeft = fontSize * 0.45f;
            }
            pill.AddThemeStyleboxOverride("panel", style);
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", (int)(fontSize * 0.6f));
            if (mark.Key is { } key)
            {
                row.AddChild(KeyCaps.Cap(key, now: true));
            }
            row.AddChild(new Label { Text = mark.Name, Uppercase = true, ThemeTypeVariation = GameTheme.Mark, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
            pill.AddChild(row);
            return pill;
        }
    }
}
