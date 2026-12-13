using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Core.God;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The route drawn as its profile, from Base Camp to Camp 1 (#485, the god mode's sheet): the ground's
/// line at its real altitude, the crevasses its dips, a camp's tent at either end; the player where
/// they are, a white dot under their glyph, and their Sherpa in the ice's blue; the places of one kind
/// as dots on the line, and the chosen one in the rope's orange ring. Chosen as a square of a sheet is
/// (its edge turns orange); then left and right step from place to place, and Enter goes there. The
/// mouse over it chooses the place nearest, or a spot between them, and a click goes there.
/// </summary>
public sealed partial class RouteProfile : Control
{
    /// <summary>How near a place the mouse has to be to choose it, in pixels.</summary>
    private const float Snap = 12;

    private readonly GodRoute _route;
    private readonly StyleBoxFlat _glass = new() { AntiAliasing = true };
    private IReadOnlyList<GodPlace> _places = [];
    private int _chosen = -1;
    private double? _spot;
    private GodWhere _where;
    private float _lit;
    private Tween? _tween;
    private Vector2[] _line = [];
    private Vector2[] _fill = [];
    private Color[] _fillColours = [];
    private int[] _fillIndices = [];
    private Vector2 _drawnFor;

    public RouteProfile(GodRoute route)
    {
        _route = route;
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    /// <summary>The place chosen, if any, or the spot along the ground the mouse is over, if it's over none.</summary>
    public event Action<GodPlace?, double?>? Chosen;

    /// <summary>Said to go to the place chosen, or to a spot along the ground.</summary>
    public event Action<GodPlace?, double?>? Pressed;

    /// <summary>The place chosen, if any.</summary>
    public GodPlace? Place => _chosen >= 0 && _chosen < _places.Count ? _places[_chosen] : null;

    /// <summary>Shows <paramref name="places"/>, the one ahead of the player chosen.</summary>
    public void Show(IReadOnlyList<GodPlace> places)
    {
        _places = places;
        _spot = null;
        _chosen = GodRoute.Ahead(places, _where.Along);
        QueueRedraw();
        if (HasFocus())
        {
            Chosen?.Invoke(Place, null);
        }
    }

    /// <summary>Where the player and their Sherpa are now.</summary>
    public void Follow(GodWhere where)
    {
        if (Math.Abs(where.Along - _where.Along) < 0.05 && Math.Abs((where.Sherpa ?? -1) - (_where.Sherpa ?? -1)) < 0.05)
        {
            return;
        }
        _where = where;
        QueueRedraw();
    }

    public override Vector2 _GetMinimumSize() => new(0, GetThemeConstant("profile", GameTheme.Sheet));

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationFocusEnter:
                Light(1);
                Chosen?.Invoke(Place, null);
                break;
            case NotificationFocusExit:
                Light(0);
                _spot = null;
                QueueRedraw();
                break;
            case NotificationMouseEnter:
                if (!HasFocus())
                {
                    GrabFocus();
                }
                break;
            case NotificationMouseExit:
                if (_spot is not null)
                {
                    _spot = null;
                    QueueRedraw();
                    Chosen?.Invoke(Place, null);
                }
                break;
            case NotificationThemeChanged:
                _drawnFor = Vector2.Zero;
                UpdateMinimumSize();
                QueueRedraw();
                break;
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        var step = input.IsActionPressed("ui_left", allowEcho: true) ? -1 : input.IsActionPressed("ui_right", allowEcho: true) ? 1 : 0;
        if (step != 0)
        {
            AcceptEvent();
            if (_places.Count > 0)
            {
                _chosen = Math.Clamp(_chosen + step, 0, _places.Count - 1);
                _spot = null;
                QueueRedraw();
                Chosen?.Invoke(Place, null);
            }
            return;
        }
        switch (input)
        {
            case InputEventMouseMotion motion:
                Hover(motion.Position.X);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                AcceptEvent();
                Hover(click.Position.X);
                Pressed?.Invoke(_spot is null ? Place : null, _spot);
                break;
            default:
                if (input.IsActionPressed("ui_accept") && !input.IsEcho() && Place is { } place)
                {
                    AcceptEvent();
                    Pressed?.Invoke(place, null);
                }
                break;
        }
    }

    public override void _Draw()
    {
        var size = Size;
        var line = Math.Max(1, GetThemeConstant("line", GameTheme.Hud));
        var corner = GetThemeConstant("tile_corner", GameTheme.Sheet);
        _glass.SetCornerRadiusAll(corner);
        _glass.BgColor = new Color(1, 1, 1, Mathf.Lerp(0.04f, 0.07f, _lit));
        _glass.BorderColor = new Color(1, 1, 1, 0.1f).Lerp(Palette.Rope.Paint(), _lit);
        _glass.SetBorderWidthAll((int)Math.Round(Mathf.Lerp(1, line, _lit)));
        DrawStyleBox(_glass, new Rect2(Vector2.Zero, size));
        if (_drawnFor != size)
        {
            Trace(size);
        }
        // The ground: a soft fill of the ice's blue under its line, fading to nothing at the foot.
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), _fillIndices, _fill, _fillColours);
        DrawPolyline(_line, Palette.Ice.Paint(), Math.Max(1.5f, line * 1.1f), true);

        var icon = GetThemeConstant("key_icon", GameTheme.Hud);
        var halo = Palette.Night.WithAlpha(0.75).Paint();
        // The camps at either end, their tents over the line.
        foreach (var along in new[] { 0.0, _route.Length })
        {
            var at = At(along);
            var x = Math.Clamp(at.X, icon * 0.5f + line, size.X - icon * 0.5f - line);
            DrawTextureRect(Icons.Glyph("camp"), new Rect2(x - icon / 2f, at.Y - icon - line * 3, icon, icon), false, Palette.Mist.Paint());
        }

        // The places of the kind shown, as dots on the line.
        var dot = line * 1.6f;
        foreach (var place in _places)
        {
            var at = At(place.Along);
            DrawCircle(at, dot + line, halo);
            DrawCircle(at, dot, Palette.Snow.WithAlpha(0.8).Paint());
        }

        // Pemba, and the player over him, each on the line where they stand, the player's glyph over them.
        if (_where.Sherpa is { } sherpa)
        {
            var at = At(sherpa);
            DrawCircle(at, dot * 1.7f + line, halo);
            DrawCircle(at, dot * 1.7f, Palette.Ice.Paint());
        }
        var you = At(_where.Along);
        var top = line * 2f;
        var glyph = icon * 0.9f;
        DrawDashedLine(new Vector2(you.X, top + glyph), you - new Vector2(0, dot * 2.4f), Palette.Snow.WithAlpha(0.5).Paint(), Math.Max(1, line / 2f), line * 2f, true, true);
        DrawTextureRect(Icons.Glyph("person"), new Rect2(you.X - glyph / 2, top, glyph, glyph), false, Palette.Snow.Paint());
        DrawCircle(you, dot * 2 + line, halo);
        DrawCircle(you, dot * 2, Palette.Snow.Paint());

        // The choice: a spot between places, by the mouse, or a place, ringed in the rope's orange.
        var rope = Palette.Rope.Paint();
        if (_spot is { } spot)
        {
            var at = At(spot);
            DrawLine(new Vector2(at.X, line * 2), new Vector2(at.X, size.Y - line * 2), rope with { A = 0.6f }, Math.Max(1, line / 2f), true);
            DrawCircle(at, dot * 1.5f, rope);
        }
        else if (Place is { } place && (_lit > 0.01f || HasFocus()))
        {
            Ring(At(place.Along), line, rope, halo);
        }
        else if (Place is { } shown)
        {
            Ring(At(shown.Along), line, rope with { A = 0.55f }, halo);
        }
    }

    private void Ring(Vector2 at, int line, Color rope, Color halo)
    {
        var radius = GetThemeConstant("ring", GameTheme.Hud) * 0.42f;
        DrawArc(at, radius, 0, Mathf.Tau, 48, halo, line * 3, true);
        DrawArc(at, radius, 0, Mathf.Tau, 48, rope, line, true);
    }

    /// <summary>The mouse over <paramref name="x"/>: the place nearest, if it's near one, or the spot.</summary>
    private void Hover(float x)
    {
        var along = AlongAt(x);
        var reach = Snap * _route.Length / Math.Max(1, Inner().Size.X);
        var near = GodRoute.Nearest(_places, along, reach);
        if (near >= 0)
        {
            if (near == _chosen && _spot is null)
            {
                return;
            }
            _chosen = near;
            _spot = null;
        }
        else
        {
            _spot = Math.Round(along * 2) / 2;
        }
        QueueRedraw();
        Chosen?.Invoke(_spot is null ? Place : null, _spot);
    }

    /// <summary>Where the profile is drawn inside the box: room above the line for the glyphs.</summary>
    private Rect2 Inner()
    {
        var icon = GetThemeConstant("key_icon", GameTheme.Hud);
        var line = Math.Max(1, GetThemeConstant("line", GameTheme.Hud));
        var across = icon * 0.6f + line * 2;
        var top = icon * 1.5f + line * 4;
        return new Rect2(across, top, Math.Max(1, Size.X - across * 2), Math.Max(1, Size.Y - top - line * 7));
    }

    private Vector2 At(double along)
    {
        var inner = Inner();
        var (low, high) = _route.Altitudes;
        var x = inner.Position.X + (float)(along / _route.Length) * inner.Size.X;
        var y = inner.Position.Y + (float)((high - _route.AltitudeAt(along)) / Math.Max(1, high - low)) * inner.Size.Y;
        return new Vector2(x, y);
    }

    private double AlongAt(float x)
    {
        var inner = Inner();
        return Math.Clamp((x - inner.Position.X) / inner.Size.X, 0, 1) * _route.Length;
    }

    /// <summary>The ground's line and its fill, for the box's size.</summary>
    private void Trace(Vector2 size)
    {
        _drawnFor = size;
        var foot = size.Y - 1;
        _line = [.. _route.Profile.Select(point => At(point.Along))];
        var top = Palette.Ice.WithAlpha(0.2).Paint();
        var bottom = Palette.Ice.WithAlpha(0.02).Paint();
        var fill = new List<Vector2>();
        var colours = new List<Color>();
        var indices = new List<int>();
        foreach (var point in _line)
        {
            fill.Add(point);
            colours.Add(top);
            fill.Add(new Vector2(point.X, foot));
            colours.Add(bottom);
        }
        for (var i = 0; i + 1 < _line.Length; i++)
        {
            var (a, b, c, d) = (i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3);
            indices.AddRange([a, c, b, b, c, d]);
        }
        _fill = [.. fill];
        _fillColours = [.. colours];
        _fillIndices = [.. indices];
    }

    private void Light(float to)
    {
        _tween?.Kill();
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        _tween.TweenMethod(Callable.From<float>(lit =>
        {
            _lit = lit;
            QueueRedraw();
        }), _lit, to, 0.14).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }
}
