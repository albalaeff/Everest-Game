using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Everest.Interface;
using Godot;
using static Everest.Swayambhu.Temple;

namespace Everest.Swayambhu;

/// <summary>All that is written over the temple: where one is, what the hands can do, the camera's finder, the notebook and the pause.</summary>
public partial class TempleHud : Node2D
{
    internal Temple Game = null!;
    private static readonly Color Dark = new("0e1b23ed"), Orange = new("ffae51"), Ice = new("b5d8e6"), White = new("f5f4ec"), Paper = new("ece2cc"), Ink = new("38291d"), Faded = new("7d6a55"), Red = new("a63d26");
    private readonly Font _font = GD.Load<Font>("res://fonts/Inter.ttf"), _display = GD.Load<Font>("res://fonts/Jost.ttf");
    private readonly Dictionary<string, Texture2D?> _pictures = [];
    private float _scale, _width, _rowY, _rowHigh, _rowX, _rowWide;

    /// <summary>How long the keys are still shown.</summary>
    internal float Hints { get; set; } = 14;

    public override void _Process(double delta) => Hints -= (float)delta;

    public override void _Input(InputEvent input)
    {
        if (Game is null || HudVisibility.Handle(this, input)) return;
        Game.Handle(input);
        if (Game.Panel == Page.Play || input is not InputEventMouse mouse || _scale <= 0) return;
        var p = mouse.Position / _scale;
        int row = Mathf.FloorToInt((p.Y - _rowY) / _rowHigh);
        if (row < 0 || row >= Game.Rows || p.X < _rowX || p.X > _rowX + _rowWide) return;
        if (Game.Selection != row) { Game.Selection = row; QueueRedraw(); }
        if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        GetViewport().SetInputAsHandled();
        // A click on a row with a value goes on to the next one, or back on its left half.
        bool valued = Game.Panel == Page.Troop && row < 7 || Game.Panel == Page.Pause && row == 2 && p.X > _rowX + _rowWide * .45f;
        if (valued) Game.Alter(p.X < _rowX + _rowWide * .72f && Game.Panel == Page.Troop && p.X > _rowX + _rowWide * .45f ? -1 : 1);
        else Game.Choose();
        QueueRedraw();
    }

    /// <summary>A picture was taken again: the old one is not to be shown any more.</summary>
    internal void Forget(string id) => _pictures.Remove(id);

    private void Text(string text, float x, float y, int size, Color color, bool title = false, HorizontalAlignment lie = HorizontalAlignment.Left, float wide = -1) =>
        DrawString(title ? _display : _font, new(x, y), text, lie, wide, size, color);
    private float Wide(string text, int size, bool title = false) => (title ? _display : _font).GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    private void Rect(float x, float y, float w, float h, Color c) => DrawRect(new(x, y, w, h), c);
    private void Centred(string text, float y, int size, Color color, bool title = false) => Text(text, _width / 2 - Wide(text, size, title) / 2, y, size, color, title);

    public override void _Draw()
    {
        if (Game is null) return;
        var size = GetViewportRect().Size;
        _scale = Math.Min(size.Y / 720, size.X / 1100);
        _width = size.X / _scale;
        float high = size.Y / _scale;
        DrawSetTransform(Vector2.Zero, 0, Vector2.One * _scale);
        switch (Game.Panel)
        {
            case Page.Notebook: Notebook(high); return;
            case Page.Pause: Rect(0, 0, _width, high, new(0, 0, 0, .35f)); Pause(high); return;
            case Page.Troop: Rect(0, 0, _width, high, new(0, 0, 0, .35f)); Troop(high); return;
        }
        if (!HudVisibility.Shown) return;
        if (Game.Aiming > .4f) Finder(high);
        else
        {
            Place();
            Bag(high);
            if (Hints > 0) Keys(high, Mathf.Clamp(Hints, 0, 1));
        }
        if (Game.Blink > 0) Rect(0, 0, _width, high, new(0, 0, 0, Game.Blink));
        if (Game.Prompt != "")
        {
            float w = Wide(Game.Prompt, 19) + 44;
            Rect(_width / 2 - w / 2, high - 118, w, 42, Dark);
            Rect(_width / 2 - w / 2, high - 118, 3, 42, Orange);
            Centred(Game.Prompt, high - 90, 19, White);
        }
        if (Game.Toast > 0)
        {
            float fade = Mathf.Clamp(Game.Toast * 2, 0, 1), w = Wide(Game.Notice, 18) + 52;
            Rect(_width / 2 - w / 2, 118, w, 42, Dark with { A = Dark.A * fade });
            Centred(Game.Notice, 146, 18, White with { A = fade });
        }
        if (Game.Aiming <= .4f && Game.Prompt == "") DrawCircle(new(_width / 2, high / 2), 1.6f, new(1, 1, 1, .55f), true, -1, true);
    }

    private static readonly (string Name, Vector2 At)[] Corners =
    [
        ("The great vajra", new(26, 4)), ("The east side", new(30, -24)), ("Harati’s court", new(-26, -31)), ("The north court", new(0, -62)), ("The west side", new(-24, 0)), ("The south terrace", new(4, 22)),
        ("The great stupa", new(-1, 14)), ("The great stupa", new(-1, -20)), ("The great stupa", new(-18, -3)), ("The great stupa", new(17, -3))
    ];

    private (string Name, string More) Where()
    {
        var at = Game.Feet;
        var plan = new System.Numerics.Vector2(at.X, at.Z);
        if (HillPlan.Outside(HillPlan.Platform, plan) < .5f && at.Y > -2)
            return (Corners.MinBy(c => c.At.DistanceSquaredTo(new(at.X, at.Z))).Name, "1,400 metres above the sea");
        float along = HillPlan.Beside(plan).Along;
        int step = HillPlan.Climbed(along);
        return step < 7 ? ("The foot of the hill", $"{HillPlan.Steps} steps to the stupa") : ("The eastern stair", $"Step {Math.Min(step, HillPlan.Steps)} of {HillPlan.Steps}");
    }

    private void Place()
    {
        var (name, more) = Where();
        int minute = Game.Day.Minute;
        Rect(26, 24, 292, 76, Dark);
        Rect(26, 24, 4, 76, Orange);
        Text(name.ToUpperInvariant(), 46, 52, 17, White, true);
        Text(more, 46, 77, 14, Ice);
        Text($"{minute / 60:00}:{minute % 60:00}", 26, 52, 17, Orange, true, HorizontalAlignment.Right, 276);
        if (Game.Digging) Text("The monkeys are still up in the trees…", 46, 124, 14, White);
    }

    private static string Of(ThingKind kind) => kind switch { ThingKind.Banana => "Bananas", ThingKind.Apple => "Apples", ThingKind.Biscuit => "Biscuits", ThingKind.Corn => "Maize", _ => kind.ToString() };

    private void Bag(float high)
    {
        float x = 26, y = high - 64;
        for (int i = 0; i < Satchel.Foods.Count; i++)
        {
            var kind = Satchel.Foods[i];
            int n = Game.Bag.Of(kind);
            bool chosen = Game.Bag.Chosen == i, held = Game.Hand?.Kind == kind;
            if (held) n++;
            var color = n == 0 ? new Color(White, .32f) : chosen ? White : new Color(White, .72f);
            Rect(x, y, 82, 40, chosen && n > 0 ? new Color("27485aee") : Dark);
            if (chosen && n > 0) Rect(x, y + 37, 82, 3, Orange);
            Text($"{i + 1}", x + 7, y + 15, 10, new Color(Ice, n == 0 ? .4f : .9f));
            Text(Of(kind), x + 7, y + 31, 13, color);
            Text($"{n}", x, y + 16, 13, color, false, HorizontalAlignment.Right, 75);
            x += 86;
        }
        var gifts = Game.Bag.Gifts;
        if (gifts.Count > 0)
        {
            string carried = "To offer:  " + string.Join(",  ", gifts.Select(Called));
            Rect(26, y - 36, Wide(carried, 14) + 26, 30, Dark);
            Text(carried, 39, y - 16, 14, Orange);
        }
        int lost = Game.Bag.Own.Count(t => !t.Worn);
        if (lost > 0)
        {
            string gone = "Gone:  " + string.Join(",  ", Game.Bag.Own.Where(t => !t.Worn).Select(t => Called(t.Kind)));
            float w = Wide(gone, 14) + 26;
            Rect(_width - 26 - w, y + 5, w, 30, Dark);
            Text(gone, _width - 13 - w, y + 25, 14, Orange);
        }
    }

    private void Keys(float high, float fade)
    {
        (string Key, string Does)[] all =
        [
            ("WASD", "walk"), ("Shift", "run"), ("Ctrl", "crouch"), ("F", "hold out food"), ("Left mouse", "throw it"), ("1–5", "choose food"), ("Right mouse", "camera, wheel zooms"), ("Q", "clap"), ("E", "take, offer, turn"), ("J", "notebook"), ("Esc", "pause")
        ];
        float x = _width - 296, y = 24;
        Rect(x, y, 270, 22 + all.Length * 24, Dark with { A = Dark.A * fade });
        for (int i = 0; i < all.Length; i++)
        {
            Text(all[i].Key, x + 16, y + 29 + i * 24, 14, Orange with { A = fade });
            Text(all[i].Does, x + 106, y + 29 + i * 24, 14, White with { A = fade });
        }
        _ = high;
    }

    private void Finder(float high)
    {
        float m = 54, arm = 34;
        var line = new Color(1, 1, 1, .85f);
        foreach (var (x, sx) in new[] { (m * 1.6f, 1), (_width - m * 1.6f, -1) })
            foreach (var (y, sy) in new[] { (m, 1), (high - m, -1) })
            {
                DrawLine(new(x, y), new(x + arm * sx, y), line, 2);
                DrawLine(new(x, y), new(x, y + arm * sy), line, 2);
            }
        // The bracket in the middle turns warm over something worth keeping.
        var ring = Game.Sees is null ? new Color(1, 1, 1, .6f) : Orange;
        var c = new Vector2(_width / 2, high / 2);
        foreach (int sx in new[] { -1, 1 })
        {
            DrawLine(c + new Vector2(sx * 38, -20), c + new Vector2(sx * 38, 20), ring, 2);
            foreach (int sy in new[] { -1, 1 }) DrawLine(c + new Vector2(sx * 38, sy * 20), c + new Vector2(sx * 28, sy * 20), ring, 2);
        }
        Text($"{Game.Zoom:0.0}×", m * 1.6f + 8, high - m - 12, 16, White);
        Text("Left mouse: take it", _width - m * 1.6f - 158, high - m - 12, 15, new Color(White, .8f));
        if (Game.Sees is not { } sees) return;
        string name = Album.Subjects.First(s => s.Id == sees.Id).Name;
        bool better = Game.Album.Better(sees.Id, sees.Stars);
        Centred(name, high / 2 + 58, 18, White, true);
        Stars(c.X - 27, high / 2 + 76, sees.Stars, better ? Orange : new Color(White, .6f), 7);
        if (!better) Centred("in the notebook already", high / 2 + 104, 13, new Color(White, .7f));
    }

    private void Stars(float x, float y, int n, Color color, float r)
    {
        for (int i = 0; i < 3; i++)
        {
            var p = new Vector2[10];
            for (int k = 0; k < 10; k++) p[k] = new Vector2(x + r + i * r * 2.9f, y) + Vector2.FromAngle(k * Mathf.Pi / 5 - Mathf.Pi / 2) * (k % 2 == 0 ? r : r * .45f);
            if (i < n) DrawColoredPolygon(p, color);
            else DrawPolyline([.. p, p[0]], color with { A = color.A * .55f }, 1.2f, true);
        }
    }

    private void Row(int i, string name, string value, float wide)
    {
        float y = _rowY + i * _rowHigh;
        bool on = Game.Selection == i;
        if (on)
        {
            Rect(_rowX, y, wide, _rowHigh - 4, new("27485a"));
            Rect(_rowX, y, 3, _rowHigh - 4, Orange);
        }
        Text(name, _rowX + 18, y + _rowHigh * .62f, 18, on ? White : new Color(White, .82f));
        if (value != "") Text(on ? $"‹  {value}  ›" : value, _rowX, y + _rowHigh * .62f, 17, on ? Orange : Ice, false, HorizontalAlignment.Right, wide - 18);
    }

    private void Sheet(string title, string under, float high, int rows)
    {
        (_rowHigh, _rowWide) = (44, 520);
        _rowX = _width / 2 - _rowWide / 2;
        float tall = 128 + rows * _rowHigh + 46, top = high / 2 - tall / 2;
        _rowY = top + 108;
        Rect(_rowX - 28, top, _rowWide + 56, tall, Dark with { A = .97f });
        Rect(_rowX - 28, top, _rowWide + 56, 3, Orange);
        Text(title, _rowX, top + 50, 28, White, true);
        Text(under, _rowX, top + 80, 15, Ice);
        Text("↑ ↓  choose      ← →  change      Enter  do it      Esc  back", _rowX, top + tall - 20, 13, new Color(White, .6f));
    }

    private void Pause(float high)
    {
        Sheet("Swayambhu", "The temple is open day and night. Nobody hurries here.", high, Pauses.Length);
        Text("F4   Show or hide the HUD during play", _rowX, _rowY + Pauses.Length * _rowHigh + 22, 14, Ice);
        for (int i = 0; i < Pauses.Length; i++) Row(i, Pauses[i], i == 2 ? Hours[Game.Wait].Name : "", _rowWide);
    }

    private void Troop(float high)
    {
        Sheet("The troop", "50 % is their nature here. A changed troop gathers anew.", high, Traits.Length);
        var t = Game.Tuning;
        string Tenth(float v) => $"{MathF.Round(v * 100)} %";
        string YesNo(bool v) => v ? "Yes" : "No";
        string[] values = [$"{t.Count}", Tenth(t.Aggression), Tenth(t.Boldness), Tenth(t.Greed), Tenth(t.Playfulness), YesNo(t.Thefts), YesNo(t.Barter), ""];
        for (int i = 0; i < Traits.Length; i++) Row(i, Traits[i], values[i], _rowWide);
    }

    private Texture2D? Picture(string id)
    {
        if (_pictures.TryGetValue(id, out var known)) return known;
        var file = Path.Combine(Game.Folder, id + ".jpg");
        Texture2D? made = null;
        if (File.Exists(file))
        {
            using var image = new Image();
            if (image.LoadJpgFromBuffer(File.ReadAllBytes(file)) == Error.Ok) made = ImageTexture.CreateFromImage(image);
        }
        return _pictures[id] = made;
    }

    // Two pages of an open notebook: what there is to find on the left, the best picture of it on the right.
    private void Notebook(float high)
    {
        Rect(0, 0, _width, high, new("1a1512f2"));
        float w = Math.Min(_width - 60, 1180), h = Math.Min(high - 44, 664), x = (_width - w) / 2, y = (high - h) / 2, half = w / 2;
        Rect(x + 6, y + 8, w, h, new(0, 0, 0, .35f));
        Rect(x, y, w, h, Paper);
        for (int i = 0; i < 26; i++)
        {
            // The pages curve into the fold.
            float a = .20f * MathF.Pow(1 - i / 26f, 2.2f);
            Rect(x + half - i - 1, y, 1, h, new(.25f, .16f, .08f, a));
            Rect(x + half + i, y, 1, h, new(.25f, .16f, .08f, a * .8f));
        }
        var album = Game.Album;
        int stars = album.Prints.Values.Sum(p => p.Stars);
        Text("Swayambhu notebook", x + 38, y + 50, 28, Ink, true);
        Text($"{stars} of {Album.Subjects.Count * 3} stars", x, y + 48, 15, Faded, false, HorizontalAlignment.Right, half - 36);
        (_rowX, _rowY, _rowHigh, _rowWide) = (x + 26, y + 72, (h - 72 - 70) / Album.Subjects.Count, half - 52);
        for (int i = 0; i < Album.Subjects.Count; i++)
        {
            var s = Album.Subjects[i];
            float ry = _rowY + i * _rowHigh;
            int got = album.Prints.TryGetValue(s.Id, out var print) ? print.Stars : 0;
            if (Game.Selection == i) Rect(_rowX, ry, _rowWide, _rowHigh - 2, new(.65f, .42f, .16f, .20f));
            Text(s.Name, _rowX + 12, ry + _rowHigh * .66f, 17, got > 0 ? Ink : Faded);
            Stars(_rowX + _rowWide - 62, ry + _rowHigh * .48f, got, got > 0 ? Red : Faded, 7);
        }
        string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";
        Text(string.Join("   ·   ", Count(album.Rounds, "round", "rounds"), Count(album.Laid, "offering", "offerings"), Count(album.Fed, "fed by hand", "fed by hand"), $"{album.Stolen} stolen, {album.Returned} back"), x + 38, y + h - 24, 14, Faded);
        var chosen = Album.Subjects[Game.Selection];
        float px = x + half + 40, pw = half - 80, ph = pw * 9 / 16, py = y + 84;
        Text(chosen.Name, px, y + 54, 24, Ink, true);
        if (Picture(chosen.Id) is { } picture && album.Prints.TryGetValue(chosen.Id, out var kept))
        {
            Rect(px - 9 + 4, py - 9 + 5, pw + 18, ph + 18, new(.2f, .12f, .05f, .22f));
            Rect(px - 9, py - 9, pw + 18, ph + 18, new("fbf8f0"));
            // Cut to the frame, whatever shape the screen had.
            var full = picture.GetSize();
            float ratio = full.X / full.Y, want = pw / ph;
            var cut = ratio > want ? new Vector2(full.Y * want, full.Y) : new Vector2(full.X, full.X / want);
            DrawTextureRectRegion(picture, new(px, py, pw, ph), new((full - cut) / 2, cut));
            Text($"Day {kept.Day}, {kept.Minute / 60:00}:{kept.Minute % 60:00}", px, py + ph + 36, 15, Faded);
            Stars(px + pw - 60, py + ph + 31, kept.Stars, Red, 8);
        }
        else
        {
            var line = new Color(Faded, .55f);
            for (float t = 0; t < 1; t += .025f)
                foreach (var (a, b) in new[] { (new Vector2(px, py), new Vector2(px + pw, py)), (new(px, py + ph), new(px + pw, py + ph)), (new(px, py), new(px, py + ph)), (new(px + pw, py), new(px + pw, py + ph)) })
                    DrawLine(a.Lerp(b, t), a.Lerp(b, t + .013f), line, 1.5f);
            Text("no picture yet", px, py + ph / 2 + 5, 17, Faded, false, HorizontalAlignment.Center, pw);
        }
        DrawMultilineString(_font, new(px, py + ph + 76), chosen.Hint, HorizontalAlignment.Left, pw, 17, -1, Ink);
        Text("↑ ↓  leaf      Esc  close", px, y + h - 24, 13, Faded, false, HorizontalAlignment.Right, pw);
    }
}
