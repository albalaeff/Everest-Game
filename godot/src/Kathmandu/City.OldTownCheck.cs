using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City
{
    // Called only inside the architecture review with an isolated save folder.
    // Aim the stock on-foot controller at each corner and hold physical W.
    private async Task CheckOldTown(bool recordCourt = false)
    {
        if (Engine.PhysicsTicksPerSecond != 60 || Engine.TimeScale != 1 || Input.IsPhysicalKeyPressed(Key.Shift))
            throw new InvalidOperationException("Old city walk requires normal pace");
        Delivery = Drawings = 0;
        _valley.Parcel.Visible = true;
        _outsideView = false;
        Open(Page.Pause);
        Selection = 3;
        Select();
        _hud.Visible = !recordCourt;
        _camera.MakeCurrent();
        var viewport = GetViewport();
        viewport.Disable3D = true;
        var space = GetWorld3D().DirectSpaceState;
        using var lens = new PhysicsShapeQueryParameters3D { Shape = _closeLens, CollisionMask = 1 };
        var bed = GetNode<AudioStreamPlayer3D>("MarketAmbience");
        var bell = GetNode<AudioStreamPlayer3D>("AsanBell");
        int ticks = 0;
        int samples = 0;
        ulong last = 0;
        float metres = 0;
        Vector3 Plan() => Player with { Y = 0 };
        async Task Tick() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        void Forward(bool down)
        {
            using var e = new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = down };
            Input.ParseInputEvent(e);
            Input.FlushBufferedEvents();
        }
        void Look(Vector3 to)
        {
            var d = to - Plan();
            _yaw = Mathf.Atan2(-d.X,-d.Z);
        }
        // In the square a carrier or handcart can cross the route. Try the
        // smallest clear turn, checking both physics shapes and crowd shoulders.
        float[] turns = [0, .35f, -.35f, .7f, -.7f, 1.05f, -1.05f];
        void Steer(Vector3 to)
        {
            var at = _feet.GlobalTransform.Translated(Vector3.Up * .1f);
            var ahead = (to - Plan()).LimitLength(.9f);
            foreach (float turn in turns)
            {
                var step = ahead.Rotated(Vector3.Up, turn);
                if (_feet.TestMove(at, step)) continue;
                var next = _passage.You with { At = Crowds.Passage.Plan(Plan() + step) };
                if (_passage.People.Any(q => next.From(q.Body).Gap < .05f)) continue;
                _yaw = Mathf.RotateToward(_yaw, Mathf.Atan2(-step.X,-step.Z), 4f/60);
                return;
            }
            Look(to);
        }
        async Task Walk(Vector3 to, bool passage = false, bool square = false)
        {
            int budget = (int)(Plan().DistanceTo(to)*29)+145;
            int sequence = 0;
            Look(to);
            Forward(true);
            while (Plan().DistanceTo(to) > .16f && --budget > 0)
            {
                if (square && Plan().DistanceTo(to) > .75f) Steer(to);
                else Look(to);
                Vector3 before = Plan();
                await Tick();
                metres += before.DistanceTo(Plan());
                ticks++;
                if (Engine.GetProcessFrames() == last) continue;
                last = Engine.GetProcessFrames();
                lens.Transform = new(Basis.Identity, _camera.GlobalPosition);
                if (!_camera.Current || !_traveller.Visible || _outsideView || _showShoulder || _viewTravel != 0 ||
                    space.IntersectShape(lens, 1).Count != 0)
                    throw new InvalidOperationException($"Old city first-person obstruction at {_camera.Position}");
                samples++;
                if (passage && !recordCourt && Plan().DistanceTo(to) < 9.1f && sequence < 10)
                {
                    // Save each successive draw through the lintel, without
                    // skipping any physics samples to wait for the render.
                    if (sequence++ == 0) viewport.Disable3D = false;
                    else Save($"lintel-{sequence-1:D2}");
                    if (sequence == 10) viewport.Disable3D = true;
                }
            }
            if (budget == 0)
            {
                GD.Print($"KTM ARCH stalled={Player} target={to} passing={_passage.Press.Passing}");
                foreach (var q in _passage.Beside)
                    GD.Print($"KTM ARCH nearby={q.Here} busy={q.Busy} gap={_passage.You.From(q.Body).Gap:F3}");
                for (int i = 0; i < _feet.GetSlideCollisionCount(); ++i)
                    GD.Print($"KTM ARCH contact={Called(_feet.GetSlideCollision(i).GetCollider())}");
            }
            Forward(false);
            for (int i = 0; i < 10; ++i) await Tick();
            if (Plan().DistanceTo(to) > .32f || !_feet.IsOnFloor())
                throw new InvalidOperationException($"Old town blocked from {Player} to {to} floor={_feet.IsOnFloor()}");
            GD.Print($"KTM ARCH walked={Player} metres={metres:F1} ticks={ticks}");
        }
        void Save(string name)
        {
            using var frame = viewport.GetTexture().GetImage();
            if (frame.SavePng(Path.Combine(_probe, name+".png")) != Error.Ok) throw new IOException(name);
            GD.Print($"KTM ARCH eye={name} camera={_camera.Position} market={bed.VolumeDb:F1} bell={bell.VolumeDb:F1} dB");
        }
        async Task Frame(string name, int count = 1)
        {
            viewport.Disable3D = false;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            for (int i = 0; i < count; ++i)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                Save(count == 1 ? name : $"{name}-{i:D2}");
            }
            viewport.Disable3D = true;
        }
        async Task Face(string name, Vector3 point, float pitch = .12f, int count = 1)
        {
            Look(point);
            _pitch = pitch;
            for (int i = 0; i < 9; ++i) await Tick();
            await Frame(name, count);
            _pitch = .06f;
        }
        async Task Use(Vector3 point, int note = -1)
        {
            Look(point);
            for (int i = 0; i < 8; ++i) await Tick();
            GD.Print($"KTM ARCH interaction={Prompt} at={Player}");
            Handle(new InputEventKey { Keycode = Key.E, Pressed = true });
            if (note < 0) return;
            if (Panel != Page.Journal || Selection != note || !Recorded(note))
                throw new InvalidOperationException($"Missing study {note} at {Player}: {Prompt}");
            if (note == 3 || note == 4) await Frame("journal"+note);
            Open(Page.Play);
        }
        // Check the full public approach, including stalls and posts outside
        // the shop. The shutters follow the ordinary daytime schedule.
        void CheckDoors()
        {
            using var capsule = new PhysicsShapeQueryParameters3D
            {
                Shape = _feet.GetChild<CollisionShape3D>(0).Shape, CollisionMask = 1
            };
            int doors = 0;
            foreach (var room in _valley.Stores)
            {
                var relative = room.Position - Ason;
                float station = relative.Dot(StreetDetail.Axis), offset = relative.Dot(StreetDetail.Across);
                if (station is < 10 or > 62 || Math.Abs(Math.Abs(offset) - 5.6f) > .1f) continue;
                // Stay inside the aisle between the two freestanding displays.
                foreach (float side in new[] { -.36f, 0, .36f })
                {
                    capsule.Transform = new(Basis.Identity, room.ToGlobal(new(side,CentreHeight+.08f,3)));
                    capsule.Motion = -room.Basis.Z * 4.1f;
                    if (space.IntersectShape(capsule,1).Count != 0 || space.CastMotion(capsule)[0] < .999f)
                        throw new InvalidOperationException($"Blocked {room.Name} approach at {station:F2} side={side}");
                }
                GD.Print($"KTM ARCH clear={room.Name} station={station:F2} offset={offset:F2}");
                doors++;
            }
            if (doors < 4) throw new InvalidOperationException($"Only {doors} market rooms");
        }
        async Task Court()
        {
            float open = bed.VolumeDb, ring = bell.VolumeDb;
            if (!recordCourt) await Face("walk-passage",Valley.Market(21.34f,8));
            await Walk(Valley.Market(21.34f,13.4f), true);
            await Walk(Valley.Market(22.36f,16.9f));
            if (!recordCourt) await Face("walk-votive", GetNode<OmniLight3D>("CourtVotive").Position, -.13f, 5);
            await Walk(Valley.Market(25,17.8f));
            if (!recordCourt) await Face("walk-court",StreetLife.CourtResident);
            await Walk(Valley.Market(30.2f,18));
            float closed = bed.VolumeDb, sheltered = bell.VolumeDb;
            if (!recordCourt) await Use(StreetLife.CourtResident,4);
            else for (int i = 0; i < 120; ++i) await Tick();
            await Walk(Valley.Market(25,17.8f));
            await Walk(Valley.Market(22.36f,16.9f));
            await Walk(Valley.Market(21.34f,13.4f));
            await Walk(Valley.Market(21.34f,0));
            GD.Print($"KTM ARCH court dB market={open:F1}/{closed:F1}/{bed.VolumeDb:F1} bell={ring:F1}/{sheltered:F1}/{bell.VolumeDb:F1}");
            if (open < -45 || closed > open-10 || bed.VolumeDb < open-2 || sheltered > ring-10 || bell.VolumeDb < ring-1)
                throw new InvalidOperationException("The market must recede in the yard and return at the mouth");
        }
        try
        {
            if (recordCourt)
            {
                // A separate movie-writer run records only the walk in and out.
                var start = Valley.Market(21.34f,1);
                _feet.Position = start + Vector3.Up * (_valley.Grade.Height(start)+.05f);
                _feet.ResetPhysicsInterpolation();
                Look(Valley.Market(21.34f,8));
                for (int i = 0; i < 120; ++i) await Tick();
                CheckDoors();
                await Court();
                GD.Print("KTM ARCH SOUND COMPLETE");
                return;
            }
            // Suppress intermediate 3D draws on the software renderer. Keep
            // collision, movement, camera, pedestrians and sound processing live.
            await Frame("start-walk");
            await Face("durbar-west", P(-703,-154));
            await Face("durbar-east", Stupa);
            await Walk(Durbar + P(-21,1));
            await Face("walk-timber",Notes[1].Point,.32f);
            await Walk(Durbar + P(-21,7));
            await Use(Notes[1].Point,1);
            await Walk(Durbar + P(-8,6));
            await Walk(Durbar + P(-8,17.8f));
            await Use(Notes[2].Point,2);
            await Walk(Durbar + P(-8,1));
            await Walk(Durbar + P(22,1));
            await Face("walk-kumari",Notes[3].Point,.29f);
            await Walk(Durbar + P(22,7));
            await Use(Notes[3].Point,3);
            await Walk(Durbar + P(22,17));
            await Walk(Durbar + P(22,1));
            await Walk(Durbar);
            await Walk(Durbar + P(0,-17));
            await Face("walk-gateway",Notes[0].Point,.26f);
            await Walk(Durbar + P(4,-17));
            await Use(Notes[0].Point,0);
            await Walk(Durbar + P(17,-17));
            await Walk(Durbar + P(0,-17));
            await Walk(Valley.Dispatch + P(0,1.8f));
            await Use(Valley.Dispatch);
            if (Delivery != 1 || _valley.Parcel.Visible) throw new InvalidOperationException("No parcel");
            await Walk(Durbar + P(0,-32));
            await Walk(Makhan);
            await Face("walk-makhan",Indra);
            await Walk(Indra);
            CheckDoors();
            await Face("walk-indra", Valley.Market(56.64f,5.6f));
            await Walk(Valley.Market(42,0));
            await Frame("walking-cloth");
            await Face("walk-loom",Valley.Market(43,-5.6f),.19f);
            await Walk(Valley.Market(39.69f,0));
            await Face("walk-shop-tailor",Valley.Market(39.69f,5.6f));
            await Walk(Valley.Market(35.65f,0));
            await Face("walk-barber",Valley.Market(35.65f,-5.6f));
            await Walk(Valley.Market(28.7f,0));
            await Face("walk-parcel",Valley.Market(28.7f,-5.6f),.19f);
            await Walk(Valley.Market(28.7f,-3.95f));
            await Use(Valley.Market(28.7f,-6));
            if (Delivery != 2) throw new InvalidOperationException("Parcel not delivered");
            await Walk(Valley.Market(25.612f,0));
            await Face("walk-sweets",Valley.Market(25.612f,5.6f));
            await Walk(Valley.Market(21.34f,1));
            await Face("walk-produce",Valley.Market(21.3f,-5.6f));
            await Court();
            await Walk(Valley.Market(7,0));
            await Frame("walk-asan");
            // Pass west and north of the fish shrine instead of crossing the
            // customers at the offerings stall. Keep the same temple viewpoint.
            await Walk(Ason + P(-4.45f,-.75f), square: true);
            await Walk(Ason + P(1.6f,-.75f), square: true);
            await Walk(Ason + P(1.6f,1.2f), square: true);
            await Face("walk-annapurna",Ason + Asan.Plan.Annapurna,.16f,4);
            await Face("asan-west", P(-703,-154));
            await Face("asan-east", Stupa);
            GD.Print($"KTM ARCH first person clear samples={samples} pace={60*metres/ticks:F2} m/s");
            if (Drawings != 31 || File.ReadAllText(Notebook) != "95") throw new InvalidOperationException("Journal save");
            GD.Print($"KTM ARCH old-town complete metres={metres:F1} ticks={ticks} notes=5 parcel=delivered");
        }
        finally
        {
            Forward(false);
            viewport.Disable3D = false;
            _hud.Visible = false;
        }
    }

    private async Task ClaySquare(Func<string,Vector3,float,float,float,Task> shot)
    {
        var clay = new StandardMaterial3D { AlbedoColor = new("a69177"), Roughness = 1 };
        // The lens moves from the market to the square. Crowd and weather
        // batches can be freed during the cut. Only recolour permanent buildings.
        var surfaces = FindChildren("*","MultiMeshInstance3D",true,false).OfType<MultiMeshInstance3D>()
            .Where(m => m.MaterialOverride is ShaderMaterial s &&
                s.Shader?.ResourcePath is "res://shaders/kathmandu.gdshader" or "res://shaders/durbar_shrine.gdshader")
            .Select(m => (Part:m, Saved:m.MaterialOverride)).ToArray();
        try
        {
            foreach (var s in surfaces) s.Part.MaterialOverride = clay;
            await shot("massing",Durbar + P(-4,53),-.065f,-.64f,37);
        }
        finally
        {
            foreach (var s in surfaces)
                if (GodotObject.IsInstanceValid(s.Part)) s.Part.MaterialOverride = s.Saved;
        }
    }
}
