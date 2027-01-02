using System;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Interface;
using Godot;
using static Everest.Kathmandu.City;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class CityHud : Node2D
{
    internal City Game = null!;
    private readonly Color _dark = new("0e1b23ed"), _orange = new("ffae51"), _ice = new("b5d8e6"), _white = new("f5f4ec");
    private readonly Font _font = GD.Load<Font>("res://fonts/Inter.ttf"), _display = GD.Load<Font>("res://fonts/Jost.ttf");
    private float _scale, _width, _rowY;
    private const float Row = 45;
    internal int SettingsRow => Game.CanVisitSquare ? 4 : 3;
    public int Count => Game.Panel switch { Page.Pause => SettingsRow + 1, Page.Journal => Notes.Length, Page.Map => Places.Length, Page.Checkout => Game.Shop!.Stock.Length, _ => 1 };

    private void Text(string text, float x, float y, int size, Color color, bool title = false) =>
        DrawString(title ? _display : _font, new(x, y), text, HorizontalAlignment.Left, -1, size, color);

    private void Rect(float x, float y, float w, float h, Color c) => DrawRect(new(x, y, w, h), c);
    public override void _Ready() => TextureFilter = TextureFilterEnum.LinearWithMipmaps;

    public override void _Process(double delta)
    {
        StepPassport(delta);
        if (_accent <= 0) return;
        _accent = Mathf.MoveToward(_accent, 0, (float)delta / .15f);
        QueueRedraw();
    }

    public override void _Input(InputEvent input)
    {
        if (Game == null || HudVisibility.Handle(this, input)) return;
        if (PassportInput(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        var panel = Game.Panel;
        int before = Game.Selection;
        Game.Handle(input);
        if (Game.Panel == Page.Map && panel != Page.Map) _guidePointer = GetViewport().GetMousePosition();
        if (panel == Page.Map && Game.Panel == Page.Map && before != Game.Selection) _accent = 1;
        if (Game.Panel == Page.Play || _scale <= 0) return;
        if (input is InputEventMouse mouse)
        {
            if (Game.Panel == Page.Map) { GuideInput(mouse); return; }
            var p = mouse.Position / _scale;
            int row = (int)MathF.Floor((p.Y - _rowY) / Row);
            if (p.X < 55 || p.X > 495 || row < 0 || row >= Count) return;
            Game.Selection = row;
            QueueRedraw();
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                if (Game.Panel == Page.Journal) return;
                if (Game.Panel != Page.Passport) Game.Select();
                else
                {
                    GetViewport().SetInputAsHandled();
                    StartPassport();
                }
            }
        }
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);
    public override void _Draw()
    {
        if (Game == null || PresentingPassport) return;
        // Bake the static street layer on the first city frame, before leaving arrivals.
        _ground ??= Game.GuideGround();
        Vector2 size = GetViewportRect().Size;
        _scale = Math.Min(size.Y / 720, size.X / 1100);
        _width = size.X / _scale;
        DrawSetTransform(Vector2.Zero, 0, Vector2.One * _scale);
        if (Game.Fade > 0) Rect(0, 0, _width, size.Y / _scale, new(0, 0, 0, Math.Min(1, Game.Fade)));
        if (Game.Panel == Page.Map) { GuidePage(size); return; }
        var trip = Game.Trip;
        if (Game.Panel == Page.Journal)
        {
            Journal();
            return;
        }
        if (Game.Panel == Page.Play)
        {
            if (!HudVisibility.Shown) return;
            var player = Flat(Game.Player);
            var nearby = Places.MinBy(p => Flat(p.Point).DistanceSquaredTo(player));
            string district = Game.InTerminal ? "INTERNATIONAL ARRIVALS" : Flat(nearby.Point).DistanceTo(player) < 112 ?
                nearby.Name.Split("  /")[0].ToUpperInvariant() : "KATHMANDU VALLEY";
            // The rear-view mirror occupies the upper left in the right-hand seat.
            float label = Game.DriverView ? _width - 381 : 26;
            Rect(label, 24, 355, 85, _dark);
            Rect(label, 24, 4, 85, _orange);
            Text(district, label + 20, 50, 14, _ice, true);
            string task = !trip.Cleared ? "Passport control   /   Lane 03" : Game.InTerminal ? "Exit to the vehicle pickup" :
                !trip.Stowed ? "Load the gold 4×4 at the rear" :
                Game.OnWalk ? Game.Delivery switch { 0 => "Find the parcel desk", 1 => "Find the tailor", _ => Game.Recorded(4) ? "Old city walk" : "Find the courtyard" } :
                !Game.Collected ? "Collect your gold 4×4" : Places[Game.Target].Name;
            Text(task, label + 20, 80, 20, _white, true);
            if (trip.Cleared && !Game.InTerminal && !Game.Loading)
            {
                bool arrived = Game.Collected && CityGuide.AtShechen(Game.Target, Game.Player);
                StreetGuide(arrived);
                var dest = Game.Collected ? Places[Game.Target].Point : Car;
                var meters = Game.Collected && Game.Route.Length > 1 ? CityGuide.Length(Game.Route) : player.DistanceTo(Flat(dest));
                Rect(26, 426, 218, 29, _dark);
                Text(Game.OnWalk ? "ON FOOT" : arrived ? "Arrived" : Metres(meters), 38, 446, 15, _white);
                Text("M    MAP", 168, 446, 13, _ice);
                if (Game.Driving)
                {
                    Rect(_width - 198, 565, 171, 103, _dark);
                    Text($"{Math.Abs(Game.Vehicle.Speed) * 3.6f:000}", _width - 181, 623, 47, _white, true);
                    Text("km/h", _width - 86, 622, 15, _ice);
                    Text(Game.Vehicle.Speed < -.3 ? "R" : $"D{Game.Vehicle.Gear}", _width - 177, 650, 16, _orange);
                    Rect(_width - 142, 640, 104, 4, new("546470"));
                    Rect(_width - 142, 640, Math.Min(104, Game.Vehicle.Rpm * .018f), 4, _orange);
                }
            }
            string help = Game.AtDoor ? (Game.WalksUp ? "W A S D   Stay on foot     C   Camera     Esc   Pause" : "C   Camera     Esc   Pause") :
                Game.Driving ? "W / S   Drive & brake     A / D   Steer     C   Camera     Space   Handbrake     H   Horn     R   Recover     Esc   Pause" :
                Game.Loading ? "E   Continue     C   Camera     Backspace   Cancel loading     Esc   Pause" :
                Game.GreetingRudi ? "G   Release     W A S D   Walk away     C   Camera     Esc   Pause" :
                !trip.Stowed ? "W A S D   Walk     Mouse   Look     C   Suitcase view     Shift   Run     G   Reach out to Rudi     I   Supplies     Esc   Pause" :
                "WASD   Move    Ctrl   Walk    Shift   Run    Space   Jump / Vault    C   View    G   Rudi    I   Supplies    J   Journal    Esc   Pause";
            if (Game.Delivery == 1 && !Game.Driving)
            {
                Rect(_width - 348, 25, 322, 58, _dark);
                Text("Tailor’s parcel     /     J   Directions", _width - 332, 61, 17, _orange);
            }
            float w = _font.GetStringSize(help, fontSize: 14).X;
            Rect((_width - w) / 2 - 12, 674, w + 24, 32, _dark);
            Text(help, (_width - w) / 2, 696, 14, _white);
            if (Game.Prompt != "")
            {
                float span = _font.GetStringSize(Game.Prompt, fontSize: 17).X;
                Rect((_width - span) / 2 - 18, 586, span + 36, 44, _dark);
                Text(Game.Prompt, (_width - span) / 2, 614, 17, _orange);
            }
            else if (!Game.Driving && !Game.AtDoor) DrawCircle(new(_width / 2, 360), 2.1f, _white);
        }
        else
        {
            var pause = Game.Panel == Page.Pause
                ? Words.In(Settings.Load().Language ?? Core.Language.OfLocale(OS.GetLocale())).Screens
                : null;
            Rect(0, 0, _width, Math.Max(720, size.Y / _scale), new("08152270"));
            Rect(30, 40, 520, 635, _dark);
            Text("EVEREST     /     NEPAL      +      01", 60, 89, 15, _ice, true);
            var heading = Game.Panel switch
            {
                Page.Pause => pause!.Say("paused"),
                Page.Passport => "Passport control",
                Page.Bag => "Expedition supplies",
                _ => Game.Shop!.Name
            };
            Text(heading, 58, 150, 41, _white, true);
            string[] lines;
            _rowY = 225;
            if (Game.Panel == Page.Passport)
            {
                Text("TRIBHUVAN INTERNATIONAL AIRPORT", 60, 195, 15, _ice);
                Text("Purpose of visit", 60, 267, 16, _ice);
                Text("Mount Everest expedition", 60, 304, 24, _white);
                Text("Your vehicle is waiting outside arrivals.", 60, 360, 17, _white);
                _rowY = 454;
                lines = ["Present passport for inspection"];
            }
            else if (pause is not null)
            {
                Text(pause.Say("city.saved"), 60, 191, 16, _ice);
                Text(pause.Say("city.hud"), 60, 596, 16, _ice);
                lines = [pause.Say("city.resume"), pause.Say("city.mountain"), pause.Say(Game.Driving ? "city.recover" : "city.arrivals")];
                if (Game.CanVisitSquare) lines = [..lines, pause.Say("city.square")];
                lines = [..lines, pause.Say("settings")];
            }
            else
            {
                Text($"Balance    NPR {trip.Cash:N0}", 60, 193, 20, _ice);
                if (Game.Panel == Page.Bag)
                {
                    int y = 256;
                    for (int i = 0; i < Arrival.Stock.Length; i++) if (trip.Has(i))
                    { Text(Arrival.Stock[i].Name, 60, y, 20, _white); y += 38; }
                    if (y == 256) Text("No purchases yet. Press M outside to find shops.", 60, y, 16, _white);
                    _rowY = 500;
                    lines = ["Back"];
                }
                else
                {
                    lines = Game.Shop!.Stock.Select(i => Arrival.Stock[i].Name + "     " + (trip.Has(i) ? "Packed" : $"NPR {Arrival.Stock[i].Price:N0}")).ToArray();
                    Text("Items appear in the pack editor for a new climb.", 60, 405, 16, _ice);
                }
            }
            for (int i = 0; i < lines.Length; i++)
            {
                float y = _rowY + i * Row;
                if (i == Game.Selection) { Rect(56, y, 443, Row - 2, new("30404a")); Rect(56, y, 3, Row - 2, _orange); }
                Text(lines[i], 72, y + 29, 20, i == Game.Selection ? _orange : _white, true);
            }
            Text(pause?.Say("city.keys") ?? "↑ ↓    Choose       Enter    Select       Esc    Back", 60, 637, 16, _ice);
        }
        if (Game.Toast > 0)
        {
            float w = _font.GetStringSize(Game.Notice, fontSize: 16).X;
            bool arrival = Game.Panel == Page.Play && (Game.InTerminal || Game.Loading);
            float x = arrival ? _width - w - 44 : (_width - w) / 2;
            float y = arrival ? 24 : 522;
            Rect(x - 18, y, w + 36, 37, _dark);
            Text(Game.Notice, x, y + 24, 16, _orange);
        }
    }
}
