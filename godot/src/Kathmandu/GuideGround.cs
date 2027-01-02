using System;
using System.Collections.Generic;
using System.Text;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>A single north-up plate shared by the page and the moving crop.
/// One texel per game metre. Only the route, door marks and traveller move.</summary>
internal sealed class GuideGround
{
    internal static readonly Vector2 Origin = new(944, 912);
    internal readonly Texture2D Plate;
    internal readonly (Vector3 Wall, Vector3 Normal)[] Doors;

    internal GuideGround(IEnumerable<Lot> lots, IEnumerable<Vector3> trees, (Vector3, Vector3)[] doors)
    {
        Doors = doors;
        var svg = new StringBuilder("""
            <svg xmlns="http://www.w3.org/2000/svg" width="1888" height="1824" viewBox="-944 -912 1888 1824">
            <g stroke-linecap="round" stroke-linejoin="round">
            """);
        void Print(FormattableString shape) => svg.Append(FormattableString.Invariant(shape));
        // A fine gap between roofs keeps the actual alleys legible at street scale.
        string[] fills = ["#e8cfaa","#efd9b3","#e8c8a1","#e4c29c","#ecd6ae","#eed7b5"];
        foreach (var lot in lots)
        {
            var color = fills[Math.Abs((int)(lot.X + 3 * lot.Z)) % fills.Length];
            var w = lot.HalfWidth - .35f;
            var d = lot.HalfDepth - .35f;
            Print($"<rect x='{-w:F1}' y='{-d:F1}' width='{2*w:F1}' height='{2*d:F1}' fill='{color}' transform='translate({lot.X:F1} {lot.Z:F1}) rotate({-Mathf.RadToDeg(lot.Yaw):F1})'/>");
        }
        Print($"<rect x='{Park.X-31}' y='{Park.Z-38}' width='62' height='76' rx='4' fill='#a2bd83'/>");
        Print($"<rect x='{Durbar.X-38}' y='{Durbar.Z-35}' width='76' height='70' fill='#dda581'/>");
        Print($"<circle cx='{Stupa.X}' cy='{Stupa.Z}' r='{BoudhaPlan.Fronts}' fill='#ebc297'/>");
        Print($"<circle cx='{Stupa.X}' cy='{Stupa.Z}' r='{BoudhaPlan.Wall}' fill='#fffbee' stroke='#ba8c51' stroke-width='2'/>");
        // Only this portion of the Bagmati is open within the playable city.
        svg.Append("""
            <rect x="666" y="108" width="22" height="84" fill="#d7966e"/>
            <path d="M666 108V148M666 152V192" stroke="#6a8c8c" stroke-width="3"/>
            <path d="M477-145V305" stroke="#77b5b2" stroke-width="19" stroke-linecap="butt"/>
            <path d="M473-141V300M480-141V300" stroke="#b6ddc9" stroke-width="1.5" stroke-dasharray="11 8"/>
            """);
        foreach (var tree in trees)
            Print($"<circle cx='{tree.X:F1}' cy='{tree.Z:F1}' r='4.5' fill='#8da773' stroke='#bfd09a' stroke-width='1.4'/>");
        foreach (bool edge in new[] { true, false })
            foreach (var road in Roads)
            {
                float wide = Math.Max(road.Width, 6) + (edge ? 3.7f : 0);
                string ink = edge ? "#b89572" : road.Width >= 10 ? "#fffff3" : "#fff7dc";
                Print($"<path d='M{road.A.X:F1} {road.A.Z:F1}L{road.B.X:F1} {road.B.Z:F1}' stroke='{ink}' stroke-width='{wide:F1}'/>");
            }

        // Same local origin and yaw as Precinct. Leave the 5 m passage
        // through the south wing and the side opening in the garden wall.
        var hall = Shechen.Site.Point(0,0);
        Print($"<g transform='translate({hall.X:F1} {hall.Z:F1}) rotate({-Mathf.RadToDeg(Shechen.Site.Yaw):F2})'>");
        svg.Append("""
            <rect x="-20" y="-23" width="40" height="65.5" fill="#f5dcad"/>
            <path fill="#d49c72" d="M-26-28.5H-20V42.5H-26ZM20-28.5H26V42.5H20ZM-20-30H20V-23H-20Z"/>
            <path fill="#bf7951" d="M-20 35.5H-2.5V42.5H-20ZM2.5 35.5H20V42.5H2.5ZM-13.55-22H13.55V0H-13.55Z"/>
            <path fill="none" stroke="#a27a51" stroke-width="1.4" d="M6.8 44.4V65.2M6.8 70.3V73H-7V44.4"/>
            <path stroke="#8cab76" stroke-width="3.6" d="M-4 50V62M4 50V62"/>
            <path stroke="#c69267" d="M-5.75 45H5.75M-5.75 47H5.75M-5.75 49H5.75M-7.5 6H7.5M-7.5 8H7.5"/>
            </g>
            """);
        void Walk(Vector3 a, Vector3 b, float wide)
        {
            Print($"<path d='M{a.X:F1} {a.Z:F1}L{b.X:F1} {b.Z:F1}' stroke='#fffdf0' stroke-width='{wide:F1}'/>");
        }
        // Follow the actual route graph through both halves of the kora,
        // the north and south openings and the lane as far as the garden gate.
        foreach (var path in Footpaths) Walk(path.A, path.B, path.Width);
        // Two additional cuts open onto the square, east and west.
        foreach (int side in new[] { -1, 1 })
            Walk(Stupa + P(side * BoudhaPlan.Kora, 0), Stupa + P(side * BoudhaPlan.LaneEnd, 0), 2 * BoudhaPlan.Lane);
        var lane = ShechenPlan.Approach;
        // Dotted ink follows the paved walking lanes rather than a chord to the gate.
        void Dots(Vector3 a, Vector3 b)
        {
            Print($"<path d='M{a.X:F1} {a.Z:F1}L{b.X:F1} {b.Z:F1}' stroke='#966a45' stroke-width='2.8' stroke-dasharray='1.2 7'/>");
        }
        bool garden = false;
        for (int i = 1; i < lane.Length; i++)
        {
            var a = Shechen.Site.World(lane[i-1]);
            var b = Shechen.Site.World(lane[i]);
            garden |= a == ShechenGate;
            if (garden) Walk(a, b, 2 * Shechen.Site.HalfWidth(i));
            Dots(a, b);
        }
        foreach (var road in Roads)
            if (road.A == Ason || road.B == Ason || road.A == Indra || road.A == Thamel && road.B == Chittadhar)
                Dots(road.A, road.B);
        svg.Append("</g></svg>");
        using var image = new Image();
        if (image.LoadSvgFromString(svg.ToString()) != Error.Ok)
            throw new InvalidOperationException("Cannot print the Kathmandu street plate");
        image.GenerateMipmaps();
        Plate = ImageTexture.CreateFromImage(image);
    }
}
