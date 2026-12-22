#if DEBUG
using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private static void MotionNeed(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    private static void MotionKey(Key key, bool pressed)
    {
        using var e = new InputEventKey
        { Keycode = key, PhysicalKeycode = key, Pressed = pressed, Echo = false };
        Input.ParseInputEvent(e);
        Input.FlushBufferedEvents();
    }

    private async Task MotionTick()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        MotionNeed(Engine.TimeScale == 1 && GetWindow().HasFocus(), "simulation or focus lost");
        if (Panel == Page.Play) MotionNeed(Input.MouseMode == Input.MouseModeEnum.Captured, "play cursor not captured");
    }

    private async Task MotionTap(Key k)
    {
        MotionKey(k, true);
        await MotionTick();
        MotionKey(k, false);
        await MotionTick();
    }

    private async Task MotionShot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        MotionNeed(GetWindow().HasFocus() && Panel==Page.Play && Input.MouseMode==Input.MouseModeEnum.Captured,
            "capture no longer normal focused play");
        using var im = GetViewport().GetTexture().GetImage();
        MotionNeed(im.GetWidth() == 960 && im.GetHeight() == 540, "unexpected viewport");
        MotionNeed(im.SavePng(Path.Combine(_probe, name + ".png")) == Error.Ok, "capture failed");
        GD.Print($"THAMEL QA VIEW {name} player={Player} eye={_camera.GlobalTransform} speed={Vehicle.Speed:F3}");
    }

    private void MotionGround()
    {
        MotionNeed(!Driving && Panel == Page.Play && _feet.IsOnFloor(), "not ordinary grounded foot play");
        MotionNeed(Math.Abs(_feet.Position.Y) < .15f, "unexpected floor elevation");
        for (int i = 0; i < _feet.GetSlideCollisionCount(); i++)
            MotionNeed(_feet.GetSlideCollision(i).GetNormal().Dot(Vector3.Up) > .8f, "side contact during walk");
    }

    private async Task MotionWalk(Key k, Func<Vector3, bool> reached)
    {
        MotionGround();
        var start = _feet.Position;
        MotionNeed(!reached(start), "waypoint already satisfied");
        MotionKey(k, true);
        try {
            for (int i = 0; i < 240; i++) {
                await MotionTick();
                MotionNeed(Input.IsPhysicalKeyPressed(k), "held input not accepted");
                MotionGround();
                if (i % 6 == 0) GD.Print($"THAMEL QA FOOT {k} {i} pos={_feet.Position} floor={_feet.IsOnFloor()}");
                if (reached(_feet.Position)) break;
            }
            MotionNeed(reached(_feet.Position), "walk waypoint not reached");
        } finally { MotionKey(k, false); }
        for (int i = 0; i < 8; i++) { await MotionTick(); MotionGround(); }
        MotionNeed(!Input.IsPhysicalKeyPressed(k) && new Vector2(_feet.Velocity.X,_feet.Velocity.Z).Length() < .02f,
            "foot motion did not settle");
        MotionNeed(start.DistanceTo(_feet.Position) > 1, "no genuine displacement");
        GD.Print($"THAMEL QA WALK {k} from={start} to={_feet.Position}");
    }

    private async Task RunThamelWalk()
    {
        var shop = Streets.Shops[0];
        MotionNeed(shop.Name == "Khumbu Alpine" &&
                   shop.Door.DistanceTo(new Vector3(-475,0,-292)) < .001f,"shop anchor changed");
        // Disclosed location staging only. No subsequent position or view teleport.
        _feet.Position = new Vector3(-473.42f,.08f,-288.60f);
        _feet.Velocity = Vector3.Zero;
        _yaw = Mathf.Pi/2;
        _pitch = -.045f;
        GD.Print("THAMEL QA STAGED near-door walk, not airport arrival");
        for(int i=0;i<12;i++) await MotionTick();
        MotionGround();
        await MotionShot("south");
        await MotionWalk(Key.D,p=>p.Z<=-295.30f);
        await MotionShot("north");
        await MotionWalk(Key.A,p=>p.Z>=-292.13f);
        MotionNeed(Math.Abs(_feet.Position.Z+292)<.17f,"door cross-track error");
        await MotionWalk(Key.W,p=>p.X<=-476.20f);
        MotionNeed(Shop==shop && Prompt.Contains("Browse",StringComparison.Ordinal),"normal browse prompt absent");
        await MotionShot("door");
        await MotionTap(Key.E);
        MotionNeed(Panel==Page.Checkout && Shop==shop,"normal checkout not opened");
        await MotionTap(Key.Escape);
        MotionNeed(Panel==Page.Play,"checkout did not close");
        await MotionWalk(Key.S,p=>p.X>=-473.55f);
        MotionNeed(Math.Abs(_feet.Position.Z+292)<.17f,"doorway return drift");
        GD.Print("THAMEL QA WALK COMPLETE");
    }

    private bool MotionClear(Shape3D shape, Transform3D pose)
    {
        using var q=new PhysicsShapeQueryParameters3D {
            Shape=shape, Transform=pose,CollisionMask=1|8|16,
            Exclude=new Godot.Collections.Array<Rid>{Vehicle.GetRid(),_feet.GetRid()}
        };
        return GetWorld3D().DirectSpaceState.IntersectShape(q,1).Count==0;
    }

    private bool MotionWheels()
    {
        var space=GetWorld3D().DirectSpaceState;
        foreach(float x in new[]{-.907f,.907f})
        foreach(float z in new[]{-1.39f,1.39f}) {
            var a=Vehicle.ToGlobal(new Vector3(x,0,z));
            using var q=PhysicsRayQueryParameters3D.Create(a,a-Vehicle.GlobalBasis.Y*.88f,2);
            if(space.IntersectRay(q).Count==0) return false;
        }
        return true;
    }

    private static void MotionMouseButton(bool pressed)
    {
        using var e=new InputEventMouseButton{ButtonIndex=MouseButton.Right,Pressed=pressed};
        Input.ParseInputEvent(e);
        Input.FlushBufferedEvents();
    }

    private bool MotionDriveGuard(BoxShape3D chassis)
    {
        var here=Vehicle.GlobalPosition;
        float v=Vehicle.Speed, lead=5f+v*v/4f;
        chassis.Size=new Vector3(3.1f,2.45f,5.15f+lead);
        return Driving && Panel==Page.Play && GetWindow().HasFocus()
            && Input.MouseMode==Input.MouseModeEnum.Captured
            && Input.IsMouseButtonPressed(MouseButton.Right) && MotionWheels()
            && Mathf.Abs(_orbit-.96f)<.02f
            && Mathf.Abs(here.X+470.75f)<.20f && Vehicle.GlobalBasis.Z.Dot(Vector3.Back)>.998f
            && v>=-.05f&&v<2.8f&&here.Z<-281.7f&&here.Z>-292.4f
            && MotionClear(chassis,new(Vehicle.GlobalBasis,Vehicle.ToGlobal(new(0,.62f,-lead*.5f))));
    }

    private async Task<bool> MotionStop(BoxShape3D chassis)
    {
        MotionKey(Key.W,false);
        MotionKey(Key.Space,true);
        try {
            bool safe=true;
            for(int i=0;i<180;i++) {
                // Brake even after a failed route guard; never attempt an exit into conflict.
                safe &= MotionDriveGuard(chassis) && Input.IsPhysicalKeyPressed(Key.Space)
                    && !Input.IsPhysicalKeyPressed(Key.W);
                if(i%6==0) GD.Print($"THAMEL QA BRAKE {i} car={Vehicle.GlobalPosition} speed={Vehicle.Speed:F3} guard={safe}");
                if(Vehicle.LinearVelocity.Length()<.10f&&Vehicle.AngularVelocity.Length()<.10f) return safe;
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                safe &= Engine.TimeScale==1;
            }
            return false;
        } finally { MotionKey(Key.Space,false); }
    }

    private async Task RunThamelDrive()
    {
        // Fresh isolated cleared debug state, not an actual arrival.
        Trip.Clear();
        if(IsInstanceValid(_valley.GateDoor)) _valley.GateDoor.QueueFree();
        var p=Streets.P(-470.75f,-282f);
        var f=Streets.P(-468.75f,-282f);
        p.Y=_valley.Grade.Height(p)+.71f;
        f.Y=_valley.Grade.Height(f)+.08f;
        using var chassis=new BoxShape3D{Size=new Vector3(3.1f,2.45f,5.15f)};
        using var person=new CapsuleShape3D{Radius=.34f,Height=1.8f};
        MotionNeed(MotionClear(chassis,new(Basis.Identity,p+Vector3.Up*.62f)) &&
                   MotionClear(person,new(Basis.Identity,f+Vector3.Up*.91f)),"staged start occupied");
        Vehicle.GlobalTransform=new(Basis.Identity,p);
        Vehicle.LinearVelocity=Vehicle.AngularVelocity=Vector3.Zero;
        Vehicle.ResetPhysicsInterpolation();
        _feet.GlobalPosition=f;
        _feet.Velocity=Vector3.Zero;
        _feet.ResetPhysicsInterpolation();
        GD.Print($"THAMEL QA STAGED cleared parked car={p} feet={f} forward=-Z");
        for(int i=0;i<24;i++)await MotionTick();
        MotionNeed(MotionWheels()&&Vehicle.LinearVelocity.Length()<.1f,"parked support missing");
        MotionNeed(Prompt.Contains("Drive",StringComparison.Ordinal),"ordinary E prompt missing");
        await MotionTap(Key.E);
        MotionNeed(Driving&&_driverView,"normal E did not enter cockpit");
        MotionMouseButton(true);
        using(var mouse=new InputEventMouseMotion{Relative=new Vector2(-320,0)}) {
            Input.ParseInputEvent(mouse);
            Input.FlushBufferedEvents();
        }
        MotionNeed(Mathf.Abs(_orbit-.96f)<.02f,"normal mouse orbit not accepted");
        bool captured=false;
        try {
        for(int i=0;i<480;i++){
            var here=Vehicle.GlobalPosition;
            float v=Vehicle.Speed;
            if(!MotionDriveGuard(chassis)){
                throw new InvalidOperationException($"drive route guard at {here} speed={v:F3}");
            }
            MotionKey(Key.W,v<2.05f);
            MotionNeed(Input.IsPhysicalKeyPressed(Key.W)==(v<2.05f),"accelerator event not accepted");
            if(i%6==0) GD.Print($"THAMEL QA DRIVE {i} car={here} v={v:F3} wheels=4");
            if(!captured&&here.Z<=-289f&&v>=.7f){
                await MotionShot("drive");
                if(!MotionDriveGuard(chassis)||Vehicle.Speed<.7f||Mathf.Abs(Vehicle.GlobalPosition.Z+289f)>.22f){
                    throw new InvalidOperationException("moving capture off gate");
                }
                captured=true;
            }
            if(captured&&Vehicle.GlobalPosition.Z<=-290.5f)break;
            await MotionTick();
        }
        MotionNeed(await MotionStop(chassis),"bounded safe stop failed");
        } catch {
            // Apply the original brake on bounded failures, including failed snapshots/input.
            if(Driving) await MotionStop(chassis);
            throw;
        }
        MotionNeed(captured&&Vehicle.GlobalPosition.Z<=-290.5f&&MotionDriveGuard(chassis),"short pass incomplete");
        await MotionShot("parked");
        MotionNeed(MotionDriveGuard(chassis)&&Vehicle.LinearVelocity.Length()<.10f&&Vehicle.AngularVelocity.Length()<.10f,
            "car not settled after parked view");
        MotionMouseButton(false);
        await MotionTap(Key.E);
        MotionNeed(!Driving&&_feet.CollisionLayer==32,"actual stock exit blocked");
        GD.Print($"THAMEL QA DRIVE COMPLETE stopped={Vehicle.GlobalPosition} feet={_feet.GlobalPosition}");
    }

    private async void CheckThamelMotion()
    {
        int exitCode=1;
        try {
            MotionNeed(_checking&&!string.IsNullOrEmpty(_probe)&&Engine.PhysicsTicksPerSecond==60
                &&DisplayServer.GetName()!="headless","wrong runtime");
            foreach(var k in new[]{"EVEREST_KTM_MENU","EVEREST_KTM_CURSOR","EVEREST_KTM_FACES"})
                MotionNeed(string.IsNullOrEmpty(OS.GetEnvironment(k)),"conflicting probe");
            MotionNeed(!Driving&&Panel==Page.Play,"not ordinary play");
            var mode=OS.GetEnvironment("EVEREST_KTM_THAMEL");
            if(mode=="walk")await RunThamelWalk();
            else if(mode=="drive")await RunThamelDrive();
            else throw new InvalidOperationException("unknown Thamel mode");
            exitCode=0;
        }catch(Exception e){GD.PushError($"THAMEL QA FAILED: {e}");}
        finally{
            foreach(var k in new[]{Key.W,Key.A,Key.S,Key.D,Key.E,Key.Escape,Key.Space})
                MotionKey(k,false);
            MotionMouseButton(false);
            Input.MouseMode=Input.MouseModeEnum.Visible;
            GetTree().Quit(exitCode);
        }
    }
}
#endif
