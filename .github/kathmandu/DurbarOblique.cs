#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private async void CheckDurbarOblique()
    {
        var tree = GetTree();
        Key[] keys = [Key.W, Key.A, Key.S, Key.D, Key.Escape, Key.Down, Key.Enter];
        var a = new Vector2(-595, 65);
        var b = new Vector2(-591, 65);
        var c = new Vector2(-591, 68);
        var screen = new Vector2(-595.066f, 73.55f);
        bool returning = false;

        static void Need(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
        static float HeadingTo(Vector2 d) => Mathf.Atan2(-d.X, -d.Y);
        Vector2 At() => Flat(_feet.GlobalPosition);
        Vector2 Velocity() => Flat(_feet.GetRealVelocity());

        void Send(InputEvent input)
        {
            Input.ParseInputEvent(input);
            Input.FlushBufferedEvents();
        }
        void SetKey(Key key, bool pressed)
        {
            using var ev = new InputEventKey
                { Keycode = key, PhysicalKeycode = key, Pressed = pressed, Echo = false };
            Send(ev);
        }
        async Task Tap(Key key)
        {
            async Task Edge(bool pressed)
            {
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                bool done=false;
                Callable.From(()=>{SetKey(key,pressed);done=true;}).CallDeferred();
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                Need(done,"deferred input not dispatched");
            }
            await Edge(true); await Edge(false);
        }
        async Task Tick() => await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        bool Focused() => GetWindow().HasFocus() && Input.MouseMode == Input.MouseModeEnum.Captured;
        void Guard()
        {
            var p=At();
            Need(Focused() && Panel==Page.Play && !tree.Paused && !Driving && Engine.TimeScale==1
                && !Input.IsPhysicalKeyPressed(Key.Shift),"Normal on-foot input ownership lost");
            Need(p.X is >= -595.55f and <= -589.5f && p.Y is >=64.5f and <=68.25f,
                $"Outside plaza test envelope: {p}");
            Need(_feet.IsOnFloor()&&_feet.GetFloorNormal().Y>=.80f,$"Lost valid floor support: {p}");
            for(int i=0;i<_feet.GetSlideCollisionCount();i++){
                var hit=_feet.GetSlideCollision(i);
                if(hit.GetNormal().Y<.72f){
                    var layer=hit.GetCollider() is CollisionObject3D obj?obj.CollisionLayer:0u;
                    GD.Print($"DURBAR CONTACT layer={layer} normal={hit.GetNormal()} point={hit.GetPosition()} at={p}");
                    throw new InvalidOperationException("Unexpected side contact");
                }
            }
        }
        async Task Look(float yaw,float pitch)
        {
            Guard();
            float dyaw=Mathf.Wrap(yaw-_yaw,-Mathf.Pi,Mathf.Pi);
            using var ev=new InputEventMouseMotion{Relative=new(-dyaw/.0026f,(_pitch-pitch)/.0023f)};
            Send(ev);await Tick();Guard();
            Need(Mathf.Abs(Mathf.Wrap(_yaw-yaw,-Mathf.Pi,Mathf.Pi))<.015f&&Mathf.Abs(_pitch-pitch)<.015f,
                "Gameplay look input not applied");
        }
        async Task Capture(string name,bool moving)
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Guard();float speed=Velocity().Length();
            Need(moving?speed>.45f&&speed<=2.7f:speed<=.06f,$"Wrong capture motion: {name},{speed}");
            var direction=Flat(-_camera.GlobalBasis.Z).Normalized();
            var towardScreen=(screen-Flat(_camera.GlobalPosition)).Normalized();
            Need(direction.Dot(towardScreen)>=.96f,"Screen not in true eye view");
            using var image=GetViewport().GetTexture().GetImage();
            Need(image.GetWidth()==960&&image.GetHeight()==540&&image.SavePng(Path.Combine(_probe,name+".png"))==Error.Ok,
                $"Could not save exact viewport: {name}");
            GD.Print($"DURBAR OBLIQUE {name} tick={Engine.GetPhysicsFrames()} feet={_feet.GlobalPosition} eye={_camera.GlobalPosition} yaw={_yaw} speed={speed}");
        }
        async Task Leg(Key key,Vector2 target,bool movingCapture=false)
        {
            Guard();var start=At();var axis=(target-start).Normalized();
            bool reached=false,captured=false;
            SetKey(key,true);
            try{
                for(int i=0;i<180;i++){
                    await Tick();Guard();Need(Input.IsPhysicalKeyPressed(key),$"Physical key not accepted: {key}");
                    var delta=At()-start;float progress=delta.Dot(axis),remaining=(target-At()).Dot(axis);
                    float v=Mathf.Max(0,Velocity().Dot(axis));
                    Need((delta-axis*progress).Length()<=.24f,"Unexpected lateral displacement");
                    if(movingCapture&&!captured&&progress>=.30f&&remaining>.38f&&v>.45f){
                        await Capture("durbarObliqueMoving",true);captured=true;
                        remaining=(target-At()).Dot(axis);v=Mathf.Max(0,Velocity().Dot(axis));
                    }
                    if(remaining<=v*v/44f+.043f){reached=true;break;}
                }
            }finally{SetKey(key,false);}
            Need(reached&&(!movingCapture||captured),"Leg or moving frame incomplete");
            for(int i=0;i<30;i++){
                await Tick();Guard();
                if(Velocity().Length()<=.05f){
                    Need(At().DistanceTo(target)<=.22f,$"Stopped off target: {At()} vs {target}");
                    GD.Print($"DURBAR LEG {key} {start} -> {At()} tick={Engine.GetPhysicsFrames()}");
                    return;
                }
            }
            throw new InvalidOperationException("Did not come to a measured stop");
        }
        try{
            Need(_checking&&OS.IsDebugBuild()&&DisplayServer.GetName()!="headless"&&Engine.PhysicsTicksPerSecond==60
                && !Array.Exists(OS.GetCmdlineArgs(), arg=>arg.StartsWith("--fixed-fps",StringComparison.Ordinal))
                && OS.GetEnvironment("EVEREST_KTM_DURBAR_OBLIQUE")=="1"&&OS.GetEnvironment("EVEREST_KTM_MENU")=="1"
                && Path.IsPathFullyQualified(_probe)&&Directory.Exists(_probe)&&!Directory.EnumerateFileSystemEntries(_probe).Any(),
                "Expected fresh isolated Durbar visual probe");
            for(int i=0;i<90&&!Focused();i++)await Tick();
            Need(Focused()&&!Driving,"No focused on-foot start");
            foreach(Key key in keys)Need(!Input.IsPhysicalKeyPressed(key),$"Dirty starting key: {key}");
            var start=Streets.P(a.X,a.Y);start.Y=_valley.Grade.Height(start)+.08f;
            using(var capsule=new CapsuleShape3D{Radius=.296f,Height=1.76f})
            using(var query=new PhysicsShapeQueryParameters3D{
                Shape=capsule,Transform=new(Basis.Identity,start+Vector3.Up*.885f),CollisionMask=1|4|8|16,
                Exclude=new Godot.Collections.Array<Rid>{_feet.GetRid()}})
            {
                await Tick();
                Need(GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count==0,"Staged pose occupied");
            }
            // One disclosed initial scene-local stage. Do not write poses after it.
            _feet.GlobalPosition=start;_feet.Velocity=Vector3.Zero;_feet.ResetPhysicsInterpolation();
            GD.Print($"DURBAR STAGED {start} arrival=false");
            for(int i=0;i<12;i++)await Tick();
            const float pitch=.025f;
            await Look(Mathf.Pi,pitch);await Leg(Key.A,b);
            await Look(HeadingTo(c-At()),pitch);await Leg(Key.W,c);
            await Look(HeadingTo(screen-At()),pitch);await Capture("durbarObliqueStill",false);
            var retreat=At()-(screen-At()).Normalized()*1.275f;
            await Leg(Key.S,retreat,movingCapture:true);
            await Look(HeadingTo(a-At()),pitch);await Leg(Key.W,a);
            await Look(Mathf.Pi,pitch);Guard();
            await Tap(Key.Escape);
            Need(Panel==Page.Pause&&tree.Paused&&Input.MouseMode==Input.MouseModeEnum.Visible,"Pause did not release mouse");
            await Tap(Key.Down);Need(Selection==1,"Return to Everest not selected");
            GD.Print("DURBAR OBLIQUE WALK COMPLETE");
            // Perform the scene-changing action outside any physics or render callback.
            returning=true;
            Callable.From(()=>{
                try{
                    SetKey(Key.Enter,true);SetKey(Key.Enter,false);
                    if(!_changing){GD.PushError("DURBAR OBLIQUE normal return did not start");tree.Quit(1);}
                }catch(Exception e){GD.PushError($"DURBAR OBLIQUE return failed: {e}");tree.Quit(1);}
            }).CallDeferred();
        }catch(Exception e){GD.PushError($"DURBAR OBLIQUE FAILED: {e}");}
        finally{
            if(!returning){
                foreach(Key key in keys)if(Input.IsPhysicalKeyPressed(key))SetKey(key,false);
                Input.MouseMode=Input.MouseModeEnum.Visible;
                tree.Quit(1);
            }
        }
    }
}
#endif
