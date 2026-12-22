using Godot;
using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    // Station increases towards Indra. Positive offset is the courtyard side.
    internal static Vector3 Market(float station, float offset) =>
        Ason + StreetDetail.Axis * station + StreetDetail.Across * offset;

    // Close the public square with lived-in houses. Build after the city
    // lots so the new row neither displaces a shop nor reseeds the district.
    private void SquareEdges()
    {
        int earlier = _plots.Count;
        void Row(Vector3 front, Vector3 face, params float[] widths)
        {
            Vector3 tangent = Vector3.Right.Rotated(Vector3.Up, Mathf.Atan2(face.X,face.Z));
            float yaw = Mathf.Atan2(face.X,face.Z);
            foreach (float width in widths)
            {
                var point = Durbar + front + tangent * (width / 2);
                front += tangent * (width + .11f);
                var centre = point - face * 4;
                if (Roads.Exists(r => r.Distance(centre) < r.Width * .5f + 5.4f)) continue;
                bool occupied = false;
                for (int i = 0; i < earlier; i++)
                    if (_plots[i].DistanceSquaredTo(centre) < 11*11) { occupied = true; break; }
                if (occupied || NearTree(centre)) continue;
                _plots.Add(centre);
                var plan = CityArchitecture.Plan(District.Basantapur,(int)centre.X,(int)centre.Z,width);
                _m.Sill = Grade.Height(point);
                _m.Box(centre + Y(_m.Sill-1),new(width,2,8),new("968479"),yaw,Finish.Stone,0,true);
                new HouseKit(_m,plan,point+Y(_m.Sill),width,8,yaw).Build(false,false);
                _built.Add(plan);
                _m.Sill = 0;
            }
        }
        Row(P(-38,34),Vector3.Right,6.7f,7.2f,6.1f,7.5f,5.9f);
        Row(P(-38,-4),Vector3.Right,6.4f,7.3f,7.8f,6.3f);
        Row(P(-2,35),Vector3.Forward,6.8f,7.5f,6.3f,7.1f,6.6f);
        Row(P(36,35),Vector3.Forward,6.4f,6.1f,6.6f);
        Row(P(-37,-35),Vector3.Back,6.3f,7.4f,6.6f,6.4f);
    }

    // Stall backs run along the outside edge of each footway, with the
    // whole counter clear of the six driving and walking approaches.
    private void CornerMarkets()
    {
        void Counter(float x, float z, float yaw, float width, int seed, string fabric)
        {
            var p = Ason + P(x,z);
            var frame = new Basis(Vector3.Up,yaw);
            _m.Sill = Grade.Height(p + frame.Z * .37f);
            Vector3 At(float u,float y,float v) => p + Y(_m.Sill) + frame * new Vector3(u,y,v);
            MarketCounter(At,yaw,width+.52f,seed,frameRange:0);
            _m.Wall(At(0,.52f,.37f),new(width,1.08f,.72f),yaw);
            foreach (int side in new[] {-1,1})
                _m.Wall(At(width*.48f*side,1.74f,.53f),new(.07f,1.31f,.085f),yaw);
            var canopy = new Color(fabric);
            _m.Pitch(At(0,2.52f,.44f),new(width+.12f,.067f,1.28f),
                frame * new Basis(Vector3.Right,.14f),canopy,Finish.Fabric);
            for (int i = -3; i <= 3; i++)
                _m.Box(At(i*(width+.12f)/7,2.36f,1.06f),new((width+.12f)/7,.17f,.044f),
                    i%2 == 0 ? canopy : new Color("e4c28e"),yaw,Finish.Fabric);
            _m.Sill = 0;
        }
        Counter(6.34f,-8.59f,-Mathf.Pi/2,1.94f,3,"a23826");
        Counter(10.47f,6.19f,Mathf.Pi,2.58f,7,"23716b");
        Counter(-10.85f,.48f,Mathf.Pi/2,2.18f,9,"cb7618");
    }

    private void MarketRow()
    {
        void Plot(Vector3 point, Vector3 normal, float width, int trade = -1)
        {
            var tangent = normal.Cross(Vector3.Up);
            float level = Grade.Height(point);
            for (int i = -1; i <= 1; i += 2)
                level = Math.Max(level, Grade.Height(point + tangent * (width * .5f * i)));
            var centre = point - normal * 4;
            _plots.Add(centre);
            float yaw = Mathf.Atan2(normal.X, normal.Z);
            _m.Sill = level;
            if (trade < 0) House(centre + Y(level), width, 8, yaw, true);
            else MarketShop(point + Y(level), width, yaw, trade);
            _m.Sill = 0;
        }

        // Pin both rows which carry the screens, independent of changes in the
        // seeded city blocks. Leave a covered slot between the two rear walls.
        var lane = Chittadhar.DirectionTo(Ason);
        var side = lane.Cross(Vector3.Up);
        foreach (float x in new[] { -14.350f, -20.624f, -26.862f })
            Plot(Ason + lane * x + side * 5.6f, -side, 6.14f);
        void Bay(float station, float width, int sign, int trade = -1) =>
            Plot(Market(station, sign * 5.6f), -sign * StreetDetail.Across, width, trade);
        Bay(25.612f, 5.56f, 1);
        Bay(32.028f, 7.08f, 1);
        Bay(39.69f, 7.87f, 1);
        Bay(47.84f, 8.19f, 1);
        Bay(56.64f, 9.04f, 1);
        Bay(14, 7.43f, -1, 20);
        Bay(21.3f, 6.91f, -1);
        Bay(28.7f, 7.58f, -1, 18);
        Bay(35.65f, 6.03f, -1);
        Bay(43, 8.28f, -1, 9);
        Bay(51.14f, 7.65f, -1);
        Bay(58.35f, 6.46f, -1);
        for (int i = 0; i < 3; i++)
        {
            var a = Market(31 + i * .24f, -5.6f);
            var b = Market(35 + i * .12f, 5.6f);
            StringLine(a + Y(Grade.Height(a) + 6.7f), b + Y(Grade.Height(b) + 6.2f), .62f + i * .18f, false);
        }
    }

    private void CourtPassage()
    {
        var axis = StreetDetail.Axis;
        float yaw = Mathf.Atan2(-axis.Z, axis.X);
        Vector3 At(float x, float y, float z) => Market(x,z) + Y(y);
        void Part(float x, float y, float z, float w, float h, float d, Color c, Finish f = Finish.Paint, bool solid = false) =>
            _m.Box(At(x,y,z),new(w,h,d),c,yaw,f,1,solid);
        var lime = new Color("ded0ad");
        // Clear opening 2.24 m high. The path widens and turns to the left
        // before descending the ramp already cut into the shared ground.
        Part(21.34f, 2.71f, 9.57f, 2.92f, .66f, 8, Red, Finish.Brick, true);
        Part(21.34f, 2.31f, 5.59f, 2.96f, .14f, .44f, Wood);
        Part(21.34f, 2.65f, 5.43f, 2.87f, .36f, .12f, lime);
        Part(21.34f, 2.93f, 5.35f, 3.08f, .13f, .78f, Wood);
        Part(21.34f, 3.04f, 5.35f, 3.19f, .09f, .88f, Red, Finish.Tile);
        foreach (float x in new[] { 20.05f, 22.62f })
        {
            Part(x, 1.15f, 5.6f, .25f, 2.3f, .35f, Wood, solid:true);
            Part(x, .18f, 5.6f, .33f, .36f, .43f, new("888077"), Finish.Stone);
            Part(x, 2.14f, 5.6f, .41f, .19f, .46f, Wood);
        }
        for (int i = 0; i < 7; i++)
            Part(21.34f, 2.32f, 6.5f + i, 2.93f, .13f, .16f, Wood);
        Part(21.34f, .006f, 9.58f, 2.84f, .01f, 7.2f, new("86776b"), Finish.Stone);
        Part(20.04f, 1.21f, 9.5f, .26f, 2.42f, 7.6f, Red, Finish.Brick, true);
        // The tall, inhabited sides are the rear elevations of the trading
        // houses. Two lower brick boundaries keep private plots off limits.
        Part(28.94f, 1.27f, 22.17f, 11.92f, 2.54f, .34f, Red, Finish.Brick, true);
        Part(28.94f, 2.58f, 22.17f, 12.02f, .13f, .49f, lime);
        Part(34.76f, 1.54f, 17.81f, .3f, 3.08f, 8.42f, Red, Finish.Brick, true);
        Part(34.76f, 3.14f, 17.81f, .56f, .15f, 8.62f, Wood);
        // The small household gate stays bolted. Its sandstone seat is on
        // the raised rim, outside the lower floor and the neighbours' path.
        Part(34.56f,1.1f,19.35f,.13f,2.2f,1.62f,Ink);
        for (int j = -4; j <= 4; j++)
            Part(34.47f,1.06f,19.35f+j*.154f,.09f,2.12f,.143f,Wood);
        foreach (float z in new[] {18.55f,20.15f})
            Part(34.42f,1.15f,z,.29f,2.3f,.21f,Wood,solid:true);
        Part(34.36f,2.31f,19.35f,.52f,.22f,2.15f,Wood);
        Part(34.26f,2.47f,19.35f,.92f,.12f,2.39f,Red,Finish.Tile);
        Part(34.39f,1.12f,19.35f,.09f,.074f,.52f,new("a58954"));
        Part(34.37f,.19f,16.09f,.56f,.38f,2.82f,Red,Finish.Brick,true);
        Part(34.35f,.42f,16.09f,.68f,.12f,2.96f,lime,Finish.Stone,true);
        for (int i = -1; i <= 1; ++i)
        {
            float x = 28.7f + i * 3.45f;
            Part(x, 1.51f, 21.97f, 2.37f, .99f, .17f, Wood);
            Part(x, 1.51f, 21.86f, 2.12f, .74f, .085f, Ink);
            for (int j = -6; j <= 6; j++)
                Part(x + j * .159f, 1.51f, 21.77f, .057f, .75f, .1f, Wood);
            Part(x, 1, 21.77f, 2.52f, .11f, .48f, lime);
        }
    }

    private readonly List<(Node3D Pivot, MeshInstance3D Curtain, int Open, int Close)> _shades = [];

    private void UpdateShades(float dt, Vector3 camera)
    {
        float minute = (float)Day.LocalHour * 60;
        foreach (var (pivot, curtain, start, end) in _shades)
        {
            bool near = camera.DistanceSquaredTo(pivot.Position) < 125 * 125;
            pivot.Visible = curtain.Visible = near;
            float target = Day.Bandh ? 0 :
                Mathf.SmoothStep(start, start + 2, minute) - Mathf.SmoothStep(end, end + 2, minute);
            float open = near ? Mathf.MoveToward(pivot.Scale.Z, target, dt * .34f) : target;
            pivot.Scale = new(1,1,Math.Max(.025f,open));
            float length = .09f + (1 - open) * 2.28f;
            curtain.Scale = new(1,length,1);
            curtain.Position = pivot.Position + Vector3.Down * (length / 2 + .055f);
        }
    }

    private void MarketShop(Vector3 point, float width, float yaw, int slot)
    {
        var normal = Vector3.Back.Rotated(Vector3.Up,yaw);
        var plan = CityArchitecture.Plan(slot == 9 ? District.Indra : District.Asan,(int)point.X,(int)point.Z,width);
        bool tailor = slot == 18;
        if (tailor) plan = plan with { Style = Facade.Lattice, Top = Roof.Tile, Wall = "9d4937",
            Frame = "432219", Recess = 0, Storeys = 3, Course = 2.72f };
        var kit = new HouseKit(_m, plan, point, width, 8, yaw);
        kit.Build(true, true, tailor);
        _built.Add(plan);
        Fronts.Add((point with { Y = 0 },normal,StreetNames[slot],true));
        Vector3 At(float x, float y, float z) => kit.At(x,y,z);
        void B(float x,float y,float z,float w,float h,float d,Color c, Finish f = Finish.Paint, bool solid = false) =>
            _m.Box(At(x,y,z),new(w,h,d),c,yaw,f,1,solid);
        B(0,.82f,-4.59f,width,4.34f,6.82f,new("593324"),Finish.Brick,true);
        B(0,-.55f,-.59f,width,1.1f,1.18f,new("857360"),Finish.Stone,true);
        foreach (int side in new[] { -1, 1 })
        {
            B(side*(width/2-.155f),1.5f,-.59f,.31f,3,1.18f,Red,Finish.Brick,true);
            B(side*(width/2-.25f),1.49f,.04f,.25f,2.98f,.25f,Wood);
            B(side*1.04f,1.38f,-.22f,.19f,2.76f,.86f,Wood,solid:true);
        }
        B(0,2.74f,-.5f,width,.52f,1.23f,Wood);
        _m.Board(At(0,2.78f,.21f),yaw,new(width-.42f,.52f,.18f),Wood,slot);
        var teal = new Color("14655e");
        B(0,1.24f,-1.11f,1.89f,2.48f,.1f,tailor ? teal : Wood);
        for (int i = -3; i <= 3; ++i) B(i*.254f,1.19f,-1.04f,.019f,2.38f,.06f,Ink);
        B(.24f,1.08f,-.98f,.11f,.19f,.1f,Gold);
        if (tailor)
        {
            foreach (int side in new[] { -1, 1 })
            {
                B(side*2.39f,1.2f,-.06f,2.47f,2.4f,.12f,teal,Finish.Shutter,true);
                for (int i = 0; i < 4; ++i)
                    B(side*(1.4f+i*.59f),1.26f,.035f,.055f,2.42f,.1f,Wood);
            }
            return;
        }
        // Keep goods under the cover, clear of the sellers on the pavement.
        B(0,.39f,-.12f,width-.54f,.78f,1.13f,Wood,solid:true);
        B(0,.79f,-.11f,width-.39f,.08f,1.19f,new("bd845c"));
        if (slot == 9)
        {
            for (int i = -5; i <= 5; i++)
            {
                float x = i*.633f, drop = 1.17f + .115f*((i+6)%4);
                B(x,2.36f-drop/2,.055f,.585f,drop,.065f,_cloth[(i+5)%_cloth.Length],Finish.Fabric);
                B(x,2.45f-drop,.106f,.59f,.063f,.041f,Gold);
                for (int j = 0; j < 6; ++j) B(x-.22f+j*.09f,2.32f-drop,.06f,.022f,.089f,.022f,White);
            }
        }
        else
        {
            for (int i = -3; i <= 3; i++)
            {
                float x = i*.89f;
                _m.Drum(At(x,.98f,.02f),.61f,.31f,new("986132"),2);
                for (int j = 0; j < 4; ++j)
                    _m.Drum(At(x,.87f+j*.088f,.02f),.635f,.029f,new("d29e60"),2);
                var flower = new Color(i%3 == 0 ? "f4b51f" : i%2 == 0 ? "dc4720" : "f2d9a1");
                for (int j = 0; j < 15; ++j)
                {
                    float a = j * 2.4f, r = .066f * MathF.Sqrt(j);
                    _m.Ball(At(x+r*MathF.Cos(a),1.22f-r*.36f,.02f+r*MathF.Sin(a)),new(.15f,.155f,.15f),flower,3);
                }
            }
            // Hanging two-pan balance at the far end of the counter.
            B(2.82f,2.21f,.31f,.033f,.5f,.033f,Ink);
            B(2.82f,1.96f,.31f,.82f,.056f,.056f,Gold);
            foreach (float x in new[]{2.46f,3.18f})
            {
                _m.Drum(At(x,1.47f,.31f),.34f,.06f,Gold,2);
                foreach (float dx in new[]{-.15f,.15f}) _m.Beam(At(x+dx,1.47f,.31f),At(x,1.96f,.31f),.017f,Ink);
            }
        }
        // The shutter slides in front of the public counter line. A visible roll
        // remains under the fascia even when the canvas is drawn back.
        var pivot = new Node3D { Position = At(0,2.48f,.54f), Rotation = Vector3.Up*yaw };
        _root.AddChild(pivot);
        MeshInstance3D Sheet(Node3D owner, Vector3 size, Color tint, Vector3 at)
        {
            var piece = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = at,
                MaterialOverride = new StandardMaterial3D { AlbedoColor = tint, Roughness = .86f } };
            owner.AddChild(piece);
            return piece;
        }
        var cloth = slot == 9 ? new Color("a43627") : new Color("18695d");
        var cover = Sheet(pivot,new(width-.1f,.066f,1.95f),cloth,new(0,-.143f,.95f));
        cover.Rotation = new(.15f,0,0);
        Sheet(pivot,new(width-.1f,.148f,.049f),cloth,new(0,-.35f,1.91f));
        var shutter = Sheet(_root,new(width-.43f,1,.077f),new("526b67"),pivot.Position);
        shutter.Rotation = Vector3.Up*yaw;
        _shades.Add((pivot,shutter,slot == 9 ? 451 : 445,slot == 9 ? 1133 : 1086));
        UpdateShades(0,Vector3.Zero);
    }
}
