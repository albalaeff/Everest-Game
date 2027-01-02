using System;
using System.Collections.Generic;
using Godot;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    internal readonly List<Node3D> Stores = [];
    private readonly GDScript _roomScript = GD.Load<GDScript>("res://src/Kathmandu/ShopRoom.gd");
    private static readonly string[] Trades = ["trek", "oxygen", "kirana"];
    private static readonly string[] LocalTrades = ["textile", "tea", "momo", "craft", "books", "mithai",
        "tailor", "produce", "barber", "pharmacy", "mobile", "cafe", "butcher"];

    // Fill the old sequence first so a new trade never displaces an existing address or keeper.
    private static readonly string[] ValleyTrades = ["pottery", "lokta", "khaja", "leaf", "utensils"];

    private void Room(Vector3 door, float yaw, float width, int index, string trade, int layout)
    {
        var node = _roomScript.New().As<Node3D>();
        node.Name = $"ShopRoom{index}";
        node.Position = door;
        node.Rotation = Vector3.Up * yaw;
        node.Call("build", trade, layout, width, index < Shops.Length);
        _root.AddChild(node);
        Stores.Add(node);
    }

    // Only open an existing signed shop where a low sill can bridge the street grade.
    // Use the original foundation. Reject sloping lots, crossings and the bespoke Thamel block.
    private bool OpenStore(Vector3 p, float w, float depth, float angle,
        Func<float, float, float, Vector3> at)
    {
        int id = Stores.Count;
        int extra = id - 3 * LocalTrades.Length;
        // The three staffed suppliers already use layouts 0, 1 and 2 respectively.
        // Add only the two missing examples of each trade, after all existing addresses.
        int showroom = extra - 3 * ValleyTrades.Length;
        if (showroom >= 2 * Trades.Length || depth != 8 || w < 5.4f ||
            (Math.Abs(p.X + 469) < 20 && p.Z is > -370 and < -244)) return false;
        // At multi-way junctions the neighbouring row can cut across the back
        // of a shop. Reserve the corner for a closed shell, not a walk-in aisle.
        var flat = p with { Y = 0 };
        int nearby = 0;
        foreach (var road in Roads)
            if (road.Distance(flat) < road.Width*.5f + 14 && ++nearby > 1) return false;
        float top = p.Y;
        foreach (float x in new[] { -.46f * w, 0, .46f * w })
            for (int j = 0; j <= 8; j++)
                top = Math.Max(top, Grade.Height(at(x, 0, -j)));
        foreach (float x in new[] { -.96f, 0, .96f })
            if (top - Grade.Height(at(x, 0, .52f)) > .055f) return false;
        foreach (var other in Stores)
            if (other.Position.DistanceSquaredTo(at(0, 0, 0)) < 9.5f * 9.5f) return false;

        var trades = extra < 0 ? LocalTrades : showroom < 0 ? ValleyTrades : Trades;
        int slot = extra < 0 ? id : showroom < 0 ? extra : showroom;
        int family = slot % trades.Length;
        int layout = slot / trades.Length;
        if (showroom >= 0) layout = (family + 1 + layout) % 3;
        var door = at(0, 0, 0) with { Y = top + .009f };
        Room(door, angle, w, Shops.Length + id, trades[family], layout);
        // Keep the side and rear contacts in the bounds of the old solid house.
        for (int side = -1; side <= 1; side += 2)
            _m.Box(at(side * (w * .5f - .058f), 1.53f, -4), new(.116f, 3.06f, 8), Red, angle, Finish.Brick, 0, true);
        _m.Box(at(0, 1.53f, -7.94f), new(w, 3.06f, .12f), Red, angle, Finish.Brick, 0, true);
        _m.Box(at(0, 2.98f, 0), new(w - .06f, .34f, .16f), Wood, angle);
        return true;
    }

    private (int Minute, bool Night, bool Wet, bool Outage)? _previous;

    internal void TradeHours(CityDay day, Vector3 player, float dt)
    {
        var conditions = (day.Minute, Night: day.Daylight < .45f, Wet: day.Rain > .18f, day.Outage);
        bool changed = _previous != conditions;
        _previous = conditions;
        if (changed) LightFronts(conditions.Night, conditions.Wet, day.Outage);
        foreach (var room in Stores)
        {
            if (changed)
            {
                room.Call("set_conditions", conditions.Night, conditions.Wet, !day.Outage);
                room.Call("schedule", day.Minute);
            }
            if (changed || room.Position.DistanceSquaredTo(player) < 44 * 44)
                room.Call("shutter", room.ToLocal(player), dt);
        }
    }

    internal Node3D? DisplayTray(Vector3 player)
    {
        foreach (var room in Stores)
        {
            if (room.Position.DistanceSquaredTo(player) > 40) continue;
            if (room.Call("can_inspect", room.ToLocal(player)).AsBool()) return room;
        }
        return null;
    }

    internal bool VisitStores(Vector3 eye, float dt)
    {
        bool indoors = false;
        foreach (var room in Stores)
        {
            if (room.Position.DistanceSquaredTo(eye) > 110 * 110 && !room.Visible) continue;
            var here = room.ToLocal(eye);
            room.Visible = here.LengthSquared() < 105 * 105;
            room.Call("visit", here, dt);
            if (here.Z is < -.1f and > -7.86f && here.Y is > 0 and < 2.9f &&
                Math.Abs(here.X) < room.Call("half_width").AsSingle()) indoors = true;
        }
        return indoors;
    }
}
