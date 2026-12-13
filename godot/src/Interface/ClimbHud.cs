using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The climb's own screen (#406, docs/design/godot-interface.md → The climb's screen): the mountain
/// fills it, and what a climber would glance at sits at its edges, over a soft dark that has no
/// edge. Top left, the instruments, as a watch shows them: the mountain's clock, the altitude, the
/// oxygen's flow once the mask is on, and a line under them for the sun on the Icefall's ice. Bottom
/// left, the keys: the one to press now on the rope's orange, the others in a quiet row. At the
/// bottom, what Pemba says, as a film's subtitles. Top right, a coach's card, its steps ticked off
/// as they're done. A thing in the world can be marked with a ring and its name. Sheets (the pack,
/// the self-check) open over the right of it, and the climb goes on behind them.
/// </summary>
public sealed partial class ClimbHud : Control
{
    private Words _words = Words.In(Language.English);
    private HudReadings? _readings;
    private IReadOnlyList<KeyPrompt> _now = [];
    private IReadOnlyList<KeyPrompt> _standing = [];
    private (string Who, string Said)? _said;
    private CoachView? _coach;
    private MarkView? _mark;

    private readonly EdgeShade _topShade = new(new Vector2(0, 0), new Color(0.016f, 0.027f, 0.055f, 0.55f));
    private readonly EdgeShade _keysShade = new(new Vector2(0, 1), new Color(0.016f, 0.027f, 0.055f, 0.5f));
    private readonly EdgeShade _saidShade = new(new Vector2(0.5f, 1), new Color(0.016f, 0.027f, 0.055f, 0.5f));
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
    private (bool Oxygen, bool Sun)? _built;

    /// <summary>The sheet open over the climb, if any.</summary>
    public Sheet? Open { get; private set; }

    public Words Words => _words;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        foreach (var child in new Control[] { _topShade, _keysShade, _saidShade, _marks, _instruments, _keys, _subtitle, _cardHolder, _sheets })
        {
            AddChild(child);
        }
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
            _status.AddThemeColorOverride("font_color", (sun.On ? Palette.Danger : Palette.Mist).Paint());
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

    /// <summary>A coach's card, or none.</summary>
    public void Coach(CoachView? coach)
    {
        _coach = coach;
        BuildCard();
    }

    /// <summary>A thing marked in the world, or none.</summary>
    public void Mark(MarkView? mark)
    {
        _mark = mark;
        _marks.Show(mark);
    }

    /// <summary>Opens <paramref name="sheet"/> over the right of the climb, closing the one open.</summary>
    public void Show(Sheet sheet)
    {
        Close();
        Open = sheet;
        _sheets.AddChild(sheet);
        sheet.Rebuild(this);
        sheet.Enter();
    }

    /// <summary>Closes the sheet open, if any.</summary>
    public void Close()
    {
        if (Open is null)
        {
            return;
        }
        var sheet = Open;
        Open = null;
        sheet.Leave(() => sheet.QueueFree());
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

        var width = Constant("said_width");
        _subtitle.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        _subtitle.GrowHorizontal = GrowDirection.Both;
        _subtitle.GrowVertical = GrowDirection.Begin;
        _subtitle.OffsetLeft = -width / 2f;
        _subtitle.OffsetRight = width / 2f;
        _subtitle.OffsetTop = -Constant("said_bottom");
        _subtitle.OffsetBottom = -Constant("said_bottom");

        var card = Constant("card_width");
        _cardHolder.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _cardHolder.GrowHorizontal = GrowDirection.Begin;
        _cardHolder.OffsetRight = -Constant("right");
        _cardHolder.OffsetLeft = -Constant("right") - card;
        _cardHolder.OffsetTop = top;
        _cardHolder.OffsetBottom = top;

        var shadeWidth = Constant("shade_width");
        var shadeHeight = Constant("shade_height");
        _topShade.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        _topShade.Size = new Vector2(shadeWidth, shadeHeight);
        _keysShade.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _keysShade.OffsetTop = -shadeHeight * 0.8f;
        _keysShade.OffsetRight = shadeWidth * 1.35f;
        _saidShade.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        _saidShade.OffsetLeft = -width * 0.75f;
        _saidShade.OffsetRight = width * 0.75f;
        _saidShade.OffsetTop = -shadeHeight * 1.3f;
        _saidShade.OffsetBottom = 0;
        _saidShade.Visible = _said is not null;
    }

    private void BuildInstruments()
    {
        Clear(_instruments);
        var oxygen = _readings?.Oxygen is not null;
        var sun = _readings?.Sun is not null;
        _built = (oxygen, sun);
        _instruments.AddThemeConstantOverride("separation", Constant("small_gap"));
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Constant("gap") + Constant("small_gap"));
        _instruments.AddChild(row);
        _clock = Instrument(row, null, _words.Hud.Say("clock"));
        _altitude = Instrument(row, _words.Hud.Say("metres"), _words.Hud.Say("altitude"));
        if (oxygen)
        {
            _flow = Instrument(row, _words.Hud.Say("flow"), _words.Hud.Say("oxygen"));
            _bottle = new Gauge { CustomMinimumSize = new Vector2(0, Math.Max(2, Constant("line"))) };
            ((VBoxContainer)_flow.GetParent().GetParent()).AddChild(_bottle);
        }
        _status = new Label { ThemeTypeVariation = GameTheme.Status, MouseFilter = MouseFilterEnum.Ignore, Visible = sun };
        _instruments.AddChild(_status);
    }

    /// <summary>An instrument: its number, its unit beside it, its name under it.</summary>
    private Label Instrument(HBoxContainer row, string? unit, string name)
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        var number = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        number.AddThemeConstantOverride("separation", Constant("small_gap") / 2);
        var reading = new Label { ThemeTypeVariation = GameTheme.Readout, MouseFilter = MouseFilterEnum.Ignore };
        number.AddChild(reading);
        if (unit is not null)
        {
            number.AddChild(Baseline.Unit(this, unit, GameTheme.Readout, GameTheme.ReadoutUnit));
        }
        column.AddChild(number);
        column.AddChild(new Label { Text = name, ThemeTypeVariation = GameTheme.ReadoutName, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
        row.AddChild(column);
        return reading;
    }

    private void BuildKeys()
    {
        Clear(_keys);
        _keys.AddThemeConstantOverride("separation", Constant("small_gap") + Constant("small_gap") / 2);
        foreach (var prompt in _now)
        {
            _keys.AddChild(KeyCaps.Pair(prompt.Key, prompt.Words, GameTheme.Prompt, now: true));
        }
        if (_standing.Count > 0)
        {
            if (_now.Count > 0)
            {
                _keys.AddChild(new Control { CustomMinimumSize = new Vector2(0, Constant("small_gap")), MouseFilter = MouseFilterEnum.Ignore });
            }
            var row = new HBoxContainer { ThemeTypeVariation = GameTheme.HintBar, MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", Constant("gap") + Constant("small_gap"));
            foreach (var prompt in _standing)
            {
                row.AddChild(KeyCaps.Pair(prompt.Key, prompt.Words, GameTheme.Hint));
            }
            _keys.AddChild(row);
        }
    }

    private void BuildSubtitle()
    {
        Clear(_subtitle);
        _saidShade.Visible = _said is not null;
        if (_said is not { } said)
        {
            return;
        }
        _subtitle.AddThemeConstantOverride("separation", Constant("small_gap") / 2);
        _subtitle.AddChild(new Label { Text = said.Who, ThemeTypeVariation = GameTheme.Who, Uppercase = true, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
        _subtitle.AddChild(new Label
        {
            Text = said.Said,
            ThemeTypeVariation = GameTheme.Said,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        });
    }

    private void BuildCard()
    {
        Clear(_cardHolder);
        if (_coach is not { } coach)
        {
            return;
        }
        var card = new PanelContainer { ThemeTypeVariation = GameTheme.Card, MouseFilter = MouseFilterEnum.Ignore };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", Constant("small_gap") + 2);
        column.AddChild(new Label { Text = coach.Topic, ThemeTypeVariation = GameTheme.CardTopic, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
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

    /// <summary>The marks on things in the world: a thin ring of the rope's orange round the thing,
    /// its name beside it on a dark pill.</summary>
    private sealed partial class Marks : Control
    {
        private MarkView? _mark;

        public Marks()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public void Show(MarkView? mark)
        {
            _mark = mark;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_mark is not { } mark)
            {
                return;
            }
            var ring = GetThemeConstant("ring", GameTheme.Hud);
            var line = GetThemeConstant("line", GameTheme.Hud);
            var rope = Palette.Rope.Paint();
            DrawArc(mark.At, ring, 0, Mathf.Tau, 64, rope, line, true);
            DrawCircle(mark.At, line * 1.4f, rope);
            var font = GetThemeFont("font", GameTheme.Mark);
            var fontSize = GetThemeFontSize("font_size", GameTheme.Mark);
            var text = mark.Name.ToUpperInvariant();
            var textSize = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
            var padX = fontSize * 0.8f;
            var padY = fontSize * 0.5f;
            var from = mark.At + new Vector2(ring + line * 2, 0);
            var leader = ring * 0.7f;
            DrawLine(from, from + new Vector2(leader, 0), rope with { A = 0.85f }, Math.Max(1, line / 2f), true);
            var box = new Rect2(from + new Vector2(leader, -textSize.Y / 2 - padY), new Vector2(textSize.X + padX * 2, textSize.Y + padY * 2));
            DrawStyleBox(Pill(box.Size.Y / 2), box);
            DrawString(font, new Vector2(box.Position.X + padX, mark.At.Y + fontSize * 0.36f), text, HorizontalAlignment.Left, -1, fontSize, Palette.Snow.Paint());
        }

        private static StyleBoxFlat Pill(float radius)
        {
            var pill = new StyleBoxFlat { BgColor = Palette.Glass.Paint(), BorderColor = Palette.Hairline.Paint(), AntiAliasing = true };
            pill.SetBorderWidthAll(1);
            pill.SetCornerRadiusAll((int)radius);
            return pill;
        }
    }
}
