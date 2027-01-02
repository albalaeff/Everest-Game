using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Everest.Core.Kathmandu.Traffic;
using Everest.Interface;
using Godot;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

/// <summary>What the drivers know, drawn over the street (F9): lanes and which way they run, where each vehicle is
/// going, the squares of a junction and who has them, who waits and for what.</summary>
internal sealed partial class TrafficOverlay : Control
{
    private const float Reach = 130;
    private const int Labels = 26;
    private readonly CityTraffic _city;
    private readonly RoadGrade _grade;
    private readonly ImmediateMesh _mesh = new();
    private readonly MeshInstance3D _drawn;
    private readonly List<(Vector3 A, Vector3 B, Color Colour)> _lines = [];
    private readonly List<(Vector3 A, Vector3 B, Vector3 C, Color Colour)> _faces = [];
    private readonly List<(Vector3 At, string Text, Color Colour)> _notes = [];
    private Vector3 _eye;
    private float _cost;
    private bool _enabled;

    private static readonly Color Rolls = new(.35f, 1, .45f), Follows = new(1, .9f, .25f), Waits = new(1, .55f, .1f), Crosses = new(.25f, .85f, 1),
        Rests = new(.55f, .6f, 1), Stuck = new(1, .15f, .15f), People = new(1, .45f, .9f);

    internal TrafficOverlay(Node3D city, CityTraffic traffic, RoadGrade grade)
    {
        (_city, _grade, Visible, MouseFilter) = (traffic, grade, false, MouseFilterEnum.Ignore);
        SetAnchorsPreset(LayoutPreset.FullRect);
        var layer = new CanvasLayer { Name = "TrafficOverlay", Layer = 4 };
        city.AddChild(layer);
        layer.AddChild(this);
        _drawn = new MeshInstance3D
        {
            Mesh = _mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, CustomAabb = new(-Vector3.One * 5000, Vector3.One * 10000),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, NoDepthTest = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true, RenderPriority = 100
            }
        };
        city.AddChild(_drawn);
        HudVisibility.Follow(this, Display);
    }

    internal void Toggle()
    {
        _enabled = !_enabled;
        Refresh();
    }

    // Keep diagnostics out of the pause menu, even if Settings restores the HUD there.
    internal void Refresh() => Display(HudVisibility.Shown);

    private void Display(bool shown) => Visible = _drawn.Visible = shown && _enabled && !GetTree().Paused;

    private Vector3 On(Flat p, float up = .08f)
    {
        var at = new Vector3(p.X, 0, p.Y);
        return at with { Y = _grade.Height(at) + up };
    }

    private void Line(Vector3 a, Vector3 b, Color colour) => _lines.Add((a, b, colour));

    private void Outline(Footprint box, Color colour, float up)
    {
        Flat l = box.Along * box.Long, w = new Flat(box.Along.Y, -box.Along.X) * box.Wide;
        Vector3 a = On(box.Middle + l + w, up), b = On(box.Middle + l - w, up), c = On(box.Middle - l - w, up), d = On(box.Middle - l + w, up);
        Line(a, b, colour);
        Line(b, c, colour);
        Line(c, d, colour);
        Line(d, a, colour);
        // The end that goes first.
        _faces.Add((a, b, On(box.Middle + l * .55f, up), colour with { A = .55f }));
    }

    internal void Step(Vector3 eye, float cost)
    {
        if (!Visible) return;
        (_eye, _cost) = (eye, cost);
        _lines.Clear();
        _faces.Clear();
        _notes.Clear();
        var me = Streets.Plan(eye);
        bool Close(Flat p, float reach = Reach) => Flat.DistanceSquared(p, me) < reach * reach;
        foreach (var way in _city.Map.Ways) Lanes(way, Close);
        foreach (var node in _city.Map.Crossroads)
            if (Close(node.Middle, Reach + 20)) Junction(node);
        foreach (var v in _city.Vehicles)
            if (v.Active && Close(v.Front)) Show(v, Close(v.Front, 70));
        foreach (var p in _city.Strollers)
            if (Close(p.At)) Outline(new(p.At, p.Heading, .3f, .3f), p.Walking ? Crosses : People, .12f);
        foreach (var a in _city.Strays)
            if (Close(a.At)) Outline(a.Box, People, .12f);
        Draw3D();
        QueueRedraw();
    }

    // Each lane's middle, with an arrow every few metres: main roads white, streets green, lanes for two wheels amber.
    private void Lanes(Way way, Func<Flat, float, bool> close)
    {
        var colour = way.Use switch { RoadUse.Main => new Color(1, 1, 1, .75f), RoadUse.Street => new Color(.4f, 1, .6f, .65f), _ => new Color(1, .75f, .3f, .7f) };
        var car = Machine.Of(way.Use == RoadUse.Lane ? "Moto" : "Rank");
        foreach (float side in way.Double ? new[] { 0f, 1f } : [.5f])
        {
            float left = way.File(car, side);
            for (float s = way.Start; s < way.End - 1; s += 9)
            {
                Flat a = way.At(s, left), b = way.At(Math.Min(s + 9, way.End), left);
                if (!close(a, Reach)) continue;
                Line(On(a), On(b), colour with { A = colour.A * .5f });
                var tip = way.At(s + 5, left);
                Line(On(tip), On(tip - way.Along * .9f + way.Left * .45f), colour);
                Line(On(tip), On(tip - way.Along * .9f - way.Left * .45f), colour);
            }
        }
        if (way.End > way.Start && close(way.At(way.End, 0), Reach))
            Line(On(way.At(way.End, way.Back == null ? -way.Half : 0)), On(way.At(way.End, way.Half)), Officer(way));
    }

    // The line to stop at: red or green where somebody directs the traffic.
    private static Color Officer(Way way) => way.To.Officer is { OnDuty: true } o ? !o.Holding && o.Waved.Contains(way) ? Rolls : Stuck : new Color(1, 1, 1, .5f);

    private void Junction(Crossroad node)
    {
        var floor = node.Floor;
        float half = Floor.Cell * .46f;
        foreach (var pass in node.Passes)
        {
            var colour = pass.Holder is { } v ? Hue(v.Index) : People;
            foreach (int cell in pass.Zones.Held)
            {
                var c = floor.At(cell);
                Vector3 a = On(c + new Flat(-half, -half), .05f), b = On(c + new Flat(half, -half), .05f), d = On(c + new Flat(half, half), .05f), e = On(c + new Flat(-half, half), .05f);
                _faces.Add((a, b, d, colour with { A = .38f }));
                _faces.Add((a, d, e, colour with { A = .38f }));
            }
            if (pass.Holder == null) continue;
            for (float s = 0; s < pass.Track.Length; s += .8f) Line(On(pass.Track.At(s), .1f), On(pass.Track.At(Math.Min(s + .8f, pass.Track.Length)), .1f), colour);
        }
        foreach (var over in node.Crossings)
        {
            var side = Flat.Normalize(over.Right - over.Left);
            var off = new Flat(side.Y, -side.X) * Crossing.Half;
            Line(On(over.Left + off), On(over.Right + off), People with { A = .5f });
            Line(On(over.Left - off), On(over.Right - off), People with { A = .5f });
        }
        string who = node.Officer is { } o ? o.OnDuty ? o.Holding ? "police: all wait" : $"police: {o.Waved.Count} of {node.In.Count} go" : "police off duty" : node.Bend ? "bend" : "by turns";
        _notes.Add((On(node.Middle, node.Officer != null ? 3 : 1.2f), $"junction {node.Index}, {who}, {node.Passes.Count} have squares, {node.Asking.Count} ask", Colors.White));
    }

    private static Color Hue(int index) => Color.FromHsv(index * .618034f % 1, .75f, 1);

    private static Color State(Vehicle v) => v.Waited > 45 ? Stuck : v.Dwell > 0 ? Rests : v.Crossing || v.Pass != null ? Crosses :
        v.Cause is Cause.Officer or Cause.Zones or Cause.Turn or Cause.Line or Cause.Exit ? Waits : v.Cause == Cause.None ? Rolls : Follows;

    private void Show(Vehicle v, bool near)
    {
        var colour = State(v);
        Outline(v.Box, colour, .14f);
        if (v.Blocker is { Active: true } by && v.Cause != Cause.None) Line(On(v.Front, .5f), On(by.Box.Middle, .5f), Stuck with { A = .6f });
        if (!near) return;
        // Where it is off to, street after street.
        var route = Hue(v.Index) with { A = .55f };
        float up = .2f + v.Index % 5 * .04f, left = 0;
        var from = v.Front;
        for (int leg = v.Leg; leg < v.Route.Count; leg++)
        {
            var way = v.Route[leg];
            bool last = leg == v.Route.Count - 1;
            left = leg == v.Leg && !v.Crossing ? v.Line : way.File(v.Machine, .5f);
            float a = leg == v.Leg && !v.Crossing ? v.S : way.Start, b = last ? v.Goal : way.End;
            for (float s = a; ; s = Math.Min(s + 14, b))
            {
                var to = way.At(s, left);
                Line(On(from, up), On(to, up), route);
                from = to;
                if (s >= b || Flat.Distance(from, v.Front) > 260) break;
            }
            if (Flat.Distance(from, v.Front) > 260) break;
        }
        string state = v.Dwell > 0 ? $"stopped at the kerb {v.Dwell:F0} s" : v.Backing > 0 ? "backs off" : v.Yield > 0 ? "lets others go" : v.Crossing ? "crossing" : v.Cause switch
        {
            Cause.None => "free", Cause.Queue => "follows", Cause.Officer => "waits for the police", Cause.Zones => "waits for squares", Cause.Turn => "waits its turn",
            Cause.Exit => "no room beyond", Cause.Passer => "somebody in the road", Cause.Thing => "something in the way", Cause.Kerb => "pulls in", Cause.Squeeze => "squeezes past", _ => "at the line"
        };
        var d = v.Driver;
        _notes.Add((On(v.Box.Middle, v.Machine.Bike ? 2 : 2.7f), string.Create(CultureInfo.InvariantCulture,
            $"{v.Machine.Name} {v.Index}  {v.Speed * 3.6f:F0} km/h  {state}{(v.Waited > 3 ? $" {v.Waited:F0} s" : "")}\npatience {d.Patience:F1} nerve {d.Nerve:F1} haste {d.Haste:F2} headway {d.Headway:F1} s"), colour));
    }

    private void Draw3D()
    {
        _mesh.ClearSurfaces();
        if (_faces.Count > 0)
        {
            _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            foreach (var (a, b, c, colour) in _faces)
                foreach (var p in new[] { a, b, c })
                {
                    _mesh.SurfaceSetColor(colour);
                    _mesh.SurfaceAddVertex(p);
                }
            _mesh.SurfaceEnd();
        }
        if (_lines.Count == 0) return;
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        foreach (var (a, b, colour) in _lines)
        {
            _mesh.SurfaceSetColor(colour);
            _mesh.SurfaceAddVertex(a);
            _mesh.SurfaceSetColor(colour);
            _mesh.SurfaceAddVertex(b);
        }
        _mesh.SurfaceEnd();
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        void Write(Vector2 at, string text, Color colour, int size)
        {
            DrawMultilineStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, -1, 4, Colors.Black with { A = .8f });
            DrawMultilineString(font, at, text, HorizontalAlignment.Left, -1, size, -1, colour);
        }
        if (GetViewport().GetCamera3D() is not { } camera) return;
        // The nearest first, each only where it can be read.
        var taken = new List<Rect2> { new(10, 6, 850, 200) };
        foreach (var (at, text, colour) in _notes.Where(n => !camera.IsPositionBehind(n.At)).OrderBy(n => n.At.DistanceSquaredTo(_eye)))
        {
            var place = camera.UnprojectPosition(at);
            var room = new Rect2(place - new Vector2(0, 14), font.GetMultilineStringSize(text, HorizontalAlignment.Left, -1, 12));
            if (!GetRect().Intersects(room) || taken.Exists(r => r.Intersects(room))) continue;
            taken.Add(room);
            Write(place, text, colour, 12);
            if (taken.Count > Labels) break;
        }
        DrawRect(taken[0], Colors.Black with { A = .45f });
        var out_ = _city.Vehicles.Where(v => v.Active).ToList();
        int Of(Func<Vehicle, bool> which) => out_.Count(which);
        var c = CultureInfo.InvariantCulture;
        float y = 26;
        foreach (var (text, colour) in new (string, Color)[]
        {
            (string.Create(c, $"Traffic (F9)   {out_.Count} of {_city.Wanted} wanted on the road, {(out_.Count > 0 ? out_.Average(v => v.Speed) * 3.6f : 0):F0} km/h on average, {_cost:F2} ms a step"), Colors.White),
            (string.Join(", ", out_.GroupBy(v => v.Machine.Name).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")), Colors.White),
            ($"free {Of(v => State(v) == Rolls)}", Rolls), ($"follow or go round {Of(v => State(v) == Follows)}", Follows), ($"wait at a junction {Of(v => State(v) == Waits)}", Waits),
            ($"have their squares or cross {Of(v => State(v) == Crosses)}", Crosses), ($"stopped at the kerb {Of(v => State(v) == Rests)}", Rests), ($"held up over 45 s {Of(v => State(v) == Stuck)}", Stuck),
            ($"let others go {_city.Yielded}, backed off {_city.Backed}, went another way {_city.Rerouted}, taken off out of sight {_city.Recalled}", Colors.White),
            ("lanes: white main roads, green streets, amber two wheels only; pink people, dogs and cows; squares in their holder's colour", new(.85f, .85f, .85f))
        })
        {
            Write(new(22, y), text, colour, 14);
            y += 19;
        }
    }
}
