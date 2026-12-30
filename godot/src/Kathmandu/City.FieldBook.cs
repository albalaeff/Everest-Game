using Godot;
using System;
using System.IO;
using static Everest.Kathmandu.Streets;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    internal static readonly Vector3 Dispatch = Durbar + P(-5,-31);
    internal Node3D Parcel { get; private set; } = null!;

    private void ParcelDesk()
    {
        var p = Dispatch;
        _m.Box(p + Y(.43f),new(1.34f,.86f,.76f),Wood,solid:true);
        _m.Box(p + Y(.90f),new(1.48f,.09f,.84f),new("a86542"));
        for (int i = 0; i < 7; i++)
            _m.Box(p + new Vector3((i-3)*.178f,.44f,.38f),new(.156f,.69f,.026f),new("854029"));
        _m.Box(p + new Vector3(0,1.43f,-.34f),new(.085f,1.12f,.09f),Wood);
        var sign = p + new Vector3(0,1.85f,-.34f);
        _m.Box(sign,new(1.78f,.43f,.095f),new("20463e"));
        _m.Sign(sign + P(0,.053f),0,"PARCELS",.21f,White);
        _m.Sign(sign - P(0,.053f),Mathf.Pi,"PARCELS",.21f,White);
        Parcel = new Node3D { Position = p + Y(_m.Offset + 1.074f) };
        _root.AddChild(Parcel);
        void Wrap(Vector3 size, Color tint) => Parcel.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = tint },
            VisibilityRangeEnd = 55
        });
        Wrap(new(.52f,.25f,.37f),new("d69f66"));
        Wrap(new(.047f,.254f,.376f),new("953d2b"));
        Wrap(new(.526f,.257f,.044f),new("953d2b"));
    }
}

public partial class City
{
    internal readonly record struct Entry(Vector3 Point, string Title, string Place, string[] Lines);
    internal static readonly Entry[] Notes =
    [
        new(Durbar + P(8.3f,-17), "Palace gateway", "Hanuman Dhoka",
            ["The thick brick wing shades the entry.", "Walk under the lintel and the narrow", "opening widens into a courtyard."]),
        new(Durbar + P(-21,10.9f), "Timber bay", "Kasthamandap",
            ["Two posts and the beam across them", "form a bay. Repeating the bay supports", "a wide roof without closing the sides."]),
        new(Durbar + P(-12.5f,17.8f), "Roof strut", "Kasthamandap",
            ["Look under the lowest eave. A diagonal", "brace carries the roof edge back to the", "frame, leaving the space below open."]),
        new(Durbar + P(22,11.1f), "Carved window", "Kumari Ghar",
            ["Daylight passes through the small gaps", "in the timber lattice. The deep surround", "shades the opening from above."]),
        new(StreetLife.CourtResident, "A sheltered sill", "Courtyard near Asan",
            ["“We sit here when it rains. See where", "the tiles end? The water falls clear of", "the sill, so the timber stays dry.”"])
    ];
    internal int Drawings { get; private set; }
    internal int Delivery { get; private set; }
    internal bool Recorded(int index) => (Drawings & (1 << index)) != 0;
    private bool _walkingTour;
    internal bool OnWalk => !Driving && Player.X < -460 && Player.Z is > -120 and < 120 &&
        (_walkingTour || Delivery == 1);
    internal bool CanVisitSquare => Trip.Stowed && !Driving && !Loading && !AtDoor;
    private string Notebook => Path.Combine(SaveFolder,"old-town.txt");

    private void ReadNotes()
    {
        try
        {
            if (File.Exists(Notebook) && int.TryParse(File.ReadAllText(Notebook),out int value)
                && value is >= 0 and < 96)
            {
                Drawings = value & 31;
                Delivery = value >> 5;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Say("Field journal unavailable."); }
        _valley.Parcel.Visible = Delivery == 0;
    }

    private void WriteNotes()
    {
        try
        {
            Directory.CreateDirectory(SaveFolder);
            File.WriteAllText(Notebook+".tmp", (Drawings + (Delivery << 5)).ToString());
            File.Move(Notebook+".tmp", Notebook,true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Say("Journal changes are available for this visit only."); }
    }

    private void VisitSquare()
    {
        var space = GetWorld3D().DirectSpaceState;
        using var shape = new CapsuleShape3D { Radius = .4f, Height = 1.8f };
        using var query = new PhysicsShapeQueryParameters3D { Shape = shape, CollisionMask = 1 | 4 | 8 | 16 };
        Vector3? spot = null;
        foreach (var offset in new[] { Vector3.Zero, P(-5,0), P(5,0), P(0,-7), P(-5,-7) })
        {
            var p = Durbar + offset + Vector3.Up * (_valley.Grade.Height(Durbar) + .05f);
            query.Transform = new(Basis.Identity,p + Vector3.Up * .9f);
            if (space.IntersectShape(query,1).Count != 0) continue;
            spot = p;
            break;
        }
        if (spot == null) { Say("The square is busy. Try again in a moment."); return; }
        ResetRudiGreeting();
        _rudiTracks.Clear();
        _feet.Position = spot.Value;
        _feet.Velocity = Vector3.Zero;
        _feet.ResetPhysicsInterpolation();
        ResetFlight();
        ResetOnFootCamera();
        _traveller.ResetStance();
        _yaw = -.32f;
        _pitch = .14f;
        _nav = 0;
        _walkingTour = true;
        Say(Delivery == 0 ? "J   Field journal     •     Find the parcel desk beside the north exit." : "J   Field journal");
    }

    private string OldTownAction(bool use)
    {
        var here = Player with { Y = 0 };
        if (here.X > -465 || Driving || Loading) return "";
        bool See(Vector3 at, float radius, float cone = .51f)
        {
            var d = at - here;
            return d.LengthSquared() <= radius * radius &&
                (d.LengthSquared() < .36f || d.Normalized().Dot(Vector3.Forward.Rotated(Vector3.Up,_yaw)) > cone);
        }
        if (Delivery == 0 && See(Valley.Dispatch,2.4f))
        {
            if (use)
            {
                Delivery = 1;
                _valley.Parcel.Visible = false;
                Say("Follow the palace north. Turn right, then pass the cloth stalls.   J   Directions");
                WriteNotes();
            }
            return "E   Take the tailor’s parcel";
        }
        if (Delivery == 1 && See(Valley.Market(28.7f,-5.95f),2.65f))
        {
            if (use)
            {
                Delivery = 2;
                Say("“The thread! Thank you. Our courtyard is across the street, just past this door.”");
                WriteNotes();
            }
            return "E   Deliver the parcel";
        }
        for (int i = 0; i < Notes.Length; ++i)
        {
            bool resident = i == 4;
            if (!See(Notes[i].Point,resident ? 2.64f : 5.85f,resident ? .73f : .52f)) continue;
            if (resident && StreetDetail.Inset(StreetDetail.Yard(here)) < .12f) continue;
            if (i == 3 && here.Z > Durbar.Z + 10.1f) continue;
            if (i == 2 && here.X < Durbar.X - 12.5f) continue;
            if (use)
            {
                if (resident && !_life.GreetResident(Player,_yaw)) { Say("Step closer and face the resident."); return ""; }
                Drawings |= 1 << i;
                Toast = 0;
                WriteNotes();
                Open(Page.Journal);
                Selection = i;
            }
            return resident ? "E   Talk to the resident" : $"E   {(Recorded(i) ? "Read" : "Sketch")}   /   {Notes[i].Title}";
        }
        return "";
    }
}
