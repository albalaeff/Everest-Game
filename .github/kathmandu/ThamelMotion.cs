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
        // Menu-changing inputs must not be dispatched inside a physics/render signal.
        async Task Edge(bool pressed)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            bool done=false;
            Callable.From(()=>{
                GD.Print($"THAMEL QA INPUT {k} pressed={pressed} panel={Panel} cursor={Input.MouseMode} frame={Engine.GetProcessFrames()}");
                MotionKey(k,pressed);
                done=true;
            }).CallDeferred();
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            MotionNeed(done,"deferred input not dispatched");
            GD.Print($"THAMEL QA INPUT RESULT {k} panel={Panel} cursor={Input.MouseMode} frame={Engine.GetProcessFrames()}");
        }
        await Edge(true);
        await Edge(false);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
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
        for (int i = 0; i < _feet.GetSlideCollisionCount(); i++) {
            var hit=_feet.GetSlideCollision(i);
            if(hit.GetNormal().Dot(Vector3.Up) <= .8f){
                var collider=hit.GetCollider();
                var layer=collider is CollisionObject3D obj ? obj.CollisionLayer : 0u;
                var name=collider is Node n ? n.Name.ToString() : collider?.GetClass() ?? "unknown";
                GD.Print($"THAMEL QA CONTACT layer={layer} collider={name} point={hit.GetPosition()} normal={hit.GetNormal()} feet={_feet.Position} tick={Engine.GetPhysicsFrames()}");
                throw new InvalidOperationException("side contact during walk");
            }
        }
    }

    // Pre-sweep uses the exact player capsule, without road/ground (layer 2).
    // No character or world collision is disabled by this observer.
    private bool MotionFootClear(CapsuleShape3D shape, Vector3 motion, uint mask)
    {
        using var q=new PhysicsShapeQueryParameters3D {
            Shape=shape, Transform=new(Basis.Identity,_feet.GlobalPosition+Vector3.Up*.885f),
            CollisionMask=mask, Exclude=new Godot.Collections.Array<Rid>{_feet.GetRid()}
        };
        var space=GetWorld3D().DirectSpaceState;
        if(space.IntersectShape(q,1).Count!=0)return false;
        q.Motion=motion;
        var safe=space.CastMotion(q);
        return safe.Length==2&&safe[0]>=.9999f;
    }

    private async Task MotionWalk(Key k, Func<Vector3, bool> reached, int limit=240)
    {
        MotionGround();
        using var capsule=new CapsuleShape3D{Radius=.296f,Height=1.76f};
        var start=_feet.Position;
        MotionNeed(!reached(start),"waypoint already satisfied");
        var local=k switch { Key.D=>Vector3.Right,Key.A=>Vector3.Left,
            Key.W=>Vector3.Forward,Key.S=>Vector3.Back,_=>throw new InvalidOperationException("bad walk key") };
        var dir=local.Rotated(Vector3.Up,_yaw);
        bool waited=false;
        try {
            for(int i=0;i<limit;i++){
                var v=new Vector2(_feet.Velocity.X,_feet.Velocity.Z).Length();
                var probe=dir*(.043f+Mathf.Max(v*v/44f,.13f)+.05f);
                MotionNeed(MotionFootClear(capsule,probe,1|4|8),"static/vehicle walk sweep blocked");
                if(!MotionFootClear(capsule,probe,16)){
                    MotionNeed(!waited,"repeated pedestrian obstruction");
                    waited=true;
                    MotionKey(k,false);
                    GD.Print($"THAMEL QA WAIT pedestrian pre-sweep feet={_feet.Position} tick={Engine.GetPhysicsFrames()}");
                    int clear=0;
                    for(int j=0;j<240;j++){
                        await MotionTick();MotionGround();
                        MotionNeed(MotionFootClear(capsule,probe,1|4|8),"static obstacle during pedestrian wait");
                        bool settled=new Vector2(_feet.Velocity.X,_feet.Velocity.Z).Length()<.02f;
                        clear=settled&&MotionFootClear(capsule,probe,16)?clear+1:0;
                        if(clear>=8)break;
                    }
                    MotionNeed(clear>=8,"pedestrian did not clear bounded wait");
                }
                MotionKey(k,true);
                await MotionTick();
                MotionNeed(Input.IsPhysicalKeyPressed(k),"held input not accepted");
                MotionGround();
                if(i%6==0)GD.Print($"THAMEL QA FOOT {k} {i} pos={_feet.Position} floor={_feet.IsOnFloor()}");
                if(reached(_feet.Position))break;
            }
            MotionNeed(reached(_feet.Position),"walk waypoint not reached");
        } finally { MotionKey(k,false); }
        for(int i=0;i<8;i++){await MotionTick();MotionGround();}
        MotionNeed(!Input.IsPhysicalKeyPressed(k)&&new Vector2(_feet.Velocity.X,_feet.Velocity.Z).Length()<.02f,
            "foot motion did not settle");
        MotionNeed(start.DistanceTo(_feet.Position)>1,"no genuine displacement");
        GD.Print($"THAMEL QA WALK {k} from={start} to={_feet.Position}");
    }

    private async Task RunThamelWalk()
    {
        var shop = Streets.Shops[0];
        MotionNeed(shop.Name == "Khumbu Alpine" &&
                   shop.Door.DistanceTo(new Vector3(-475,0,-292)) < .001f,"shop anchor changed");
        // Stage a cleared visit in the disposable test profile, as for the drive.
        // Walk from beyond both the south downpipe and the outer awning edge.
        Trip.Clear();
        if(IsInstanceValid(_valley.GateDoor)) _valley.GateDoor.QueueFree();
        _feet.Position = new Vector3(-474f,.08f,-286.50f);
        _feet.Velocity = Vector3.Zero;
        _yaw = Mathf.Pi/2;
        _pitch = -.045f;
        GD.Print("THAMEL QA STAGED cleared walk across both lane returns, not airport arrival");
        for(int i=0;i<12;i++) await MotionTick();
        MotionGround();

        async Task LookAtReturn(string name, int direction)
        {
            void Look(float dx, float dy)
            {
                using var mouse=new InputEventMouseMotion{Relative=new Vector2(dx,dy)};
                Input.ParseInputEvent(mouse);
                Input.FlushBufferedEvents();
            }
            float yaw=_yaw, pitch=_pitch;
            Look(direction*420,-210);
            await MotionTick();
            MotionGround();
            MotionNeed(Mathf.Abs(_yaw-yaw+direction*1.092f)<.01f &&
                Mathf.Abs(_pitch-pitch-.483f)<.01f,"oblique look input not accepted");
            await MotionShot(name);
            Look(-direction*420,210);
            await MotionTick();
            MotionGround();
            MotionNeed(Mathf.Abs(_yaw-yaw)<.001f&&Mathf.Abs(_pitch-pitch)<.001f,"look did not return");
        }

        MotionNeed(_feet.Position.Z-shop.Door.Z>5.3f,"short south approach");
        await LookAtReturn("south",1);
        await MotionWalk(Key.D,p=>p.Z<=-297.35f,300);
        MotionNeed(shop.Door.Z-_feet.Position.Z>5.3f,"short north approach");
        await LookAtReturn("north",-1);
        await MotionWalk(Key.A,p=>p.Z>=-292.13f);
        MotionNeed(Math.Abs(_feet.Position.Z+292)<.17f,"door cross-track error");
        await MotionWalk(Key.W,p=>p.X<=-476.20f);
        MotionNeed(Shop==shop && Prompt.Contains("Browse",StringComparison.Ordinal),"normal browse prompt absent");
        await MotionShot("door");
        await MotionTap(Key.E);
        MotionNeed(Panel==Page.Checkout && Shop==shop,"normal checkout not opened");
        await MotionTap(Key.Escape);
        MotionNeed(Panel==Page.Play,"checkout did not close");
        await MotionWalk(Key.S,p=>p.X>=-474.05f);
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
            var hit=space.IntersectRay(q);
            if(hit.Count==0){
                GD.Print($"THAMEL QA WHEEL MISS local=({x},0,{z}) ray={a} to={a-Vehicle.GlobalBasis.Y*.88f}");
                return false;
            }
        }
        return true;
    }

    private static void MotionMouseButton(bool pressed)
    {
        using var e=new InputEventMouseButton{ButtonIndex=MouseButton.Right,Pressed=pressed};
        Input.ParseInputEvent(e);
        Input.FlushBufferedEvents();
    }

    // The parked wait can be inside the conservative padded envelope but
    // must never overlap either actual chassis shape, including pedestrians.
    private bool MotionActualChassisClear(Transform3D? stagedPose=null)
    {
        int count=0;
        foreach(var node in Vehicle.GetChildren())
        {
            if(node is not CollisionShape3D shape)continue;
            if(shape.Disabled||shape.Shape is not BoxShape3D box)return false;
            bool lower=box.Size.IsEqualApprox(new Vector3(1.97f,.78f,4.43f))&&shape.Position.IsEqualApprox(new Vector3(0,.015f,0));
            bool upper=box.Size.IsEqualApprox(new Vector3(1.79f,.86f,2.99f))&&shape.Position.IsEqualApprox(new Vector3(0,.84f,.57f));
            if(!lower&&!upper)return false;
            count++;
            var t=stagedPose.HasValue?stagedPose.Value*shape.Transform:shape.GlobalTransform;
            var half=box.Size*.5f;
            float dx=Mathf.Abs(t.Basis.X.X)*half.X+Mathf.Abs(t.Basis.Y.X)*half.Y+Mathf.Abs(t.Basis.Z.X)*half.Z;
            if(t.Origin.X-dx < -469f || t.Origin.X+dx > -465.5f)return false;
            using var q=new PhysicsShapeQueryParameters3D{
                Shape=box,Transform=t,CollisionMask=1|8|16,
                Exclude=new Godot.Collections.Array<Rid>{Vehicle.GetRid(),_feet.GetRid()}
            };
            var hits=GetWorld3D().DirectSpaceState.IntersectShape(q,1);
            if(hits.Count!=0){
                var obj=hits[0]["collider"].AsGodotObject() as CollisionObject3D;
                GD.Print($"THAMEL QA ACTUAL CHASSIS occupied layer={obj?.CollisionLayer} name={obj?.Name}");
                return false;
            }
        }
        return count==2;
    }

    // Stay inside the southbound half of the road. At the earlier staging
    // position the padded sweep crossed the sidewalk walker's capsule.
    private const float SouthboundX = -467.98f;

    private bool MotionDrivePoseOk()
    {
        var here=Vehicle.GlobalPosition;float v=Vehicle.Speed;
        bool play=Driving&&Panel==Page.Play, focus=GetWindow().HasFocus(),
            capture=Input.MouseMode==Input.MouseModeEnum.Captured, mouse=Input.IsMouseButtonPressed(MouseButton.Right),
            wheel=MotionWheels(), orbit=Mathf.Abs(_orbit+.96f)<.02f,
            lane=Mathf.Abs(here.X-SouthboundX)<.20f && here.X - (.985f*Mathf.Abs(Vehicle.GlobalBasis.X.X)
                + 2.215f*Mathf.Abs(Vehicle.GlobalBasis.Z.X) + .405f*Mathf.Abs(Vehicle.GlobalBasis.Y.X)) > -469f, heading=Vehicle.GlobalBasis.Z.Dot(Vector3.Forward)>.998f,
            speed=v>=-.05f&&v<2.8f, position=here.Z>-302.35f&&here.Z<-285.35f;
        bool hull=MotionActualChassisClear();
        bool ok=play&&focus&&capture&&mouse&&wheel&&orbit&&lane&&heading&&speed&&position&&hull;
        if(!ok)GD.Print($"THAMEL QA DRIVE GUARD play={play} focus={focus} capture={capture} rmb={mouse} wheels={wheel} orbit={_orbit:F4}/{orbit} lane={lane} heading={Vehicle.GlobalBasis.Z.Dot(Vector3.Forward):F5}/{heading} speed={v:F4}/{speed} pos={here}/{position} actualHull={hull}");
        return ok;
    }

    private (bool clear,bool transient, System.Collections.Generic.Dictionary<ulong,Vector3> actors) MotionLookahead(BoxShape3D chassis,bool immediate=false)
    {
        float v=Vehicle.Speed,lead=immediate?0:5f+v*v/4f;
        chassis.Size=new Vector3(3.1f,2.45f,5.15f+lead);
        using var q=new PhysicsShapeQueryParameters3D {
            Shape=chassis, Transform=new(Vehicle.GlobalBasis,Vehicle.ToGlobal(new(0,.62f,-lead*.5f))),
            CollisionMask=1|8|16,
            Exclude=new Godot.Collections.Array<Rid>{Vehicle.GetRid(),_feet.GetRid()}
        };
        var hits=GetWorld3D().DirectSpaceState.IntersectShape(q,32);
        var actors=new System.Collections.Generic.Dictionary<ulong,Vector3>();
        bool dynamicOnly=hits.Count>0;
        foreach(var hit in hits){
            var obj=hit["collider"].AsGodotObject() as CollisionObject3D;
            bool isDynamic=obj is AnimatableBody3D&&obj.CollisionLayer==8 ||
                obj is CharacterBody3D&&obj.CollisionLayer==16;
            if(isDynamic&&obj!=null)actors[obj.GetInstanceId()]=obj.GlobalPosition;
            dynamicOnly &= isDynamic;
            GD.Print($"THAMEL QA SWEEP immediate={immediate} layer={obj?.CollisionLayer} type={obj?.GetClass()} name={obj?.Name} shape={hit["shape"]} position={obj?.GlobalPosition} transient={isDynamic}");
        }
        return(hits.Count==0,dynamicOnly&&hits.Count<32,actors);
    }

    private bool MotionDriveGuard(BoxShape3D chassis)
    {
        bool pose=MotionDrivePoseOk();
        bool clear=MotionLookahead(chassis).clear;
        return pose&&clear;
    }

    private async Task MotionInitialDriveClear(BoxShape3D chassis)
    {
        MotionNeed(MotionDrivePoseOk(),"initial non-clear drive guard failed");
        var first=MotionLookahead(chassis);
        if(first.clear)return;
        MotionNeed(first.transient&&MotionActualChassisClear(),"initial sweep blocked by static/unknown obstacle or actual chassis occupied");
        MotionKey(Key.W,false);MotionKey(Key.Space,true);
        bool sawMotion=false;int clearTicks=0;
        try{
            for(int i=0;i<480;i++){
                await MotionTick();
                MotionNeed(MotionDrivePoseOk()&&Input.IsPhysicalKeyPressed(Key.Space)&&
                    Vehicle.LinearVelocity.Length()<.10f&&Vehicle.AngularVelocity.Length()<.10f&&
                    MotionActualChassisClear(),"not a quiet unobstructed wait");
                var current=MotionLookahead(chassis);
                MotionNeed(current.clear||current.transient,"static/unknown lookahead obstruction");
                foreach(var (id,pos) in current.actors)
                    if(first.actors.TryGetValue(id,out var old)&&old.DistanceTo(pos)>.08f)sawMotion=true;
                clearTicks=current.clear?clearTicks+1:0;
                if(clearTicks>=8&&sawMotion)break;
            }
            MotionNeed(clearTicks>=8&&sawMotion,"no verified transient clearance in bounded wait");
        }finally{MotionKey(Key.Space,false);}
        MotionNeed(MotionDriveGuard(chassis),"initial drive guard still failed after wait");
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
        var p=Streets.P(SouthboundX,-302f);
        var f=Streets.P(SouthboundX + 2f,-302f);
        p.Y=_valley.Grade.Height(p)+.71f;
        f.Y=_valley.Grade.Height(f)+.08f;
        using var chassis=new BoxShape3D{Size=new Vector3(3.1f,2.45f,5.15f)};
        using var person=new CapsuleShape3D{Radius=.34f,Height=1.8f};
        MotionNeed(MotionActualChassisClear(new Transform3D(new Basis(Vector3.Up,Mathf.Pi),p)) &&
                   MotionClear(person,new(Basis.Identity,f+Vector3.Up*.91f)),"actual staged start occupied");
        Vehicle.GlobalTransform=new(new Basis(Vector3.Up,Mathf.Pi),p);
        Vehicle.LinearVelocity=Vehicle.AngularVelocity=Vector3.Zero;
        Vehicle.ResetPhysicsInterpolation();
        _feet.GlobalPosition=f;
        _feet.Velocity=Vector3.Zero;
        _feet.ResetPhysicsInterpolation();
        GD.Print($"THAMEL QA STAGED cleared parked car={p} feet={f} forward=+Z, opposite southbound lane");
        for(int i=0;i<24;i++)await MotionTick();
        MotionNeed(MotionWheels()&&Vehicle.LinearVelocity.Length()<.1f,"parked support missing");
        MotionNeed(Prompt.Contains("Drive",StringComparison.Ordinal),"ordinary E prompt missing");
        await MotionTap(Key.E);
        MotionNeed(Driving&&_driverView,"normal E did not enter cockpit");
        MotionMouseButton(true);
        using(var mouse=new InputEventMouseMotion{Relative=new Vector2(320,0)}) {
            Input.ParseInputEvent(mouse);
            Input.FlushBufferedEvents();
        }
        MotionNeed(Mathf.Abs(_orbit+.96f)<.02f,"normal mouse orbit not accepted");
        await MotionInitialDriveClear(chassis);
        bool captured=false;
        try {
        for(int i=0;i<620;i++){
            var here=Vehicle.GlobalPosition;
            float v=Vehicle.Speed;
            if(!MotionDriveGuard(chassis)){
                throw new InvalidOperationException($"drive route guard at {here} speed={v:F3}");
            }
            MotionKey(Key.W,v<2.05f);
            MotionNeed(Input.IsPhysicalKeyPressed(Key.W)==(v<2.05f),"accelerator event not accepted");
            if(i%6==0) GD.Print($"THAMEL QA DRIVE {i} car={here} v={v:F3} wheels=4");
            if(!captured&&here.Z>=-293.5f&&v>=.7f){
                await MotionShot("drive");
                if(!MotionDriveGuard(chassis)||Vehicle.Speed<.7f||Vehicle.GlobalPosition.Z < -294f || Vehicle.GlobalPosition.Z > -292.5f){
                    throw new InvalidOperationException("moving capture off gate");
                }
                captured=true;
            }
            if(captured&&Vehicle.GlobalPosition.Z>=-286.5f)break;
            await MotionTick();
        }
        MotionNeed(await MotionStop(chassis),"bounded safe stop failed");
        } catch {
            // Apply the original brake on bounded failures, including failed snapshots/input.
            if(Driving) await MotionStop(chassis);
            throw;
        }
        MotionNeed(captured&&Vehicle.GlobalPosition.Z>=-286.5f&&MotionDriveGuard(chassis),"short pass incomplete");
        await MotionShot("parked");
        MotionNeed(MotionDriveGuard(chassis)&&Vehicle.LinearVelocity.Length()<.10f&&Vehicle.AngularVelocity.Length()<.10f,
            "car not settled after parked view");
        MotionMouseButton(false);
        await MotionTap(Key.E);
        MotionNeed(!Driving&&_feet.CollisionLayer==32,"actual stock exit blocked");
        GD.Print($"THAMEL QA DRIVE COMPLETE stopped (temporary stationary observation, not a parking bay)={Vehicle.GlobalPosition} feet={_feet.GlobalPosition}");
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
