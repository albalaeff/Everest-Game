#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;
public partial class City
{
    private async void CourtProbe()
    {
        if (!_checking || OS.GetEnvironment("EVEREST_COURT_PROBE") != "1") return;
        int result=1,total=0;
        bool held=false,imageSaved=false,returning=false;
        float lowest=float.PositiveInfinity,highest=float.NegativeInfinity;
        var tree=GetTree();var window=tree.Root;
        var starts=Time.GetTicksMsec();
        Vector3[] path=[P(-489.257f,-52.914f),P(-493.598f,-56.565f),P(-496.171f,-58.704f),
            P(-496.95f,-59.484f),P(-500.516f,-58.916f),P(-505.356f,-56.719f)];
        using var envelope=new CapsuleShape3D{Radius=.396f,Height=1.76f};
        using var query=new PhysicsShapeQueryParameters3D{
            Shape=envelope,CollisionMask=1,CollideWithBodies=true,CollideWithAreas=false,Exclude=new Godot.Collections.Array<Rid>{_feet.GetRid()}};
        using var ray=new PhysicsRayQueryParameters3D{
            CollisionMask=2,CollideWithBodies=true,CollideWithAreas=false,Exclude=new Godot.Collections.Array<Rid>{_feet.GetRid()}};
        var world=GetWorld3D().DirectSpaceState;
        void Need(bool ok,string error){if(!ok)throw new InvalidOperationException(error);}
        void W(bool enabled)
        {
            using var e=new InputEventKey{Keycode=Key.W,PhysicalKeycode=Key.W,Pressed=enabled,Echo=false};
            Input.ParseInputEvent(e);Input.FlushBufferedEvents();held=enabled;
        }
        void Face(Vector3 horizontal,float pitch=.02f)
        {
            if(horizontal.LengthSquared()<.00001f)return;
            float target=Mathf.Atan2(-horizontal.X,-horizontal.Z);
            using var e=new InputEventMouseMotion{Relative=new(Mathf.Wrap(_yaw-target,-Mathf.Pi,Mathf.Pi)/.0026f,(_pitch-pitch)/.0023f)};
            Input.ParseInputEvent(e);Input.FlushBufferedEvents();
            Need(Mathf.Abs(Mathf.Wrap(_yaw-target,-Mathf.Pi,Mathf.Pi))<.015f&&Mathf.Abs(_pitch-pitch)<.02f,"stock mouse event not accepted");
        }
        async Task Tick()=>await ToSignal(tree,SceneTree.SignalName.PhysicsFrame);
        void Guard()
        {
            Need(window.HasFocus()&&Panel==Page.Play&&!tree.Paused&&!Driving&&Input.MouseMode==Input.MouseModeEnum.Captured
                &&Engine.TimeScale==1d&&!Input.IsPhysicalKeyPressed(Key.Shift),"trial lost focus/normal foot ownership/clock");
            Need(Time.GetTicksMsec()-starts<900000,"trial wall limit");
        }
        void Sweep(Vector3 a,Vector3 b)
        {
            Vector3 center=Vector3.Up*.885f;
            query.Motion=Vector3.Zero;query.Transform=new(Basis.Identity,a+center);
            Need(world.IntersectShape(query,1).Count==0,$"clearance envelope initial overlap {a}");
            query.Transform=new(Basis.Identity,b+center);
            Need(world.IntersectShape(query,1).Count==0,$"clearance envelope terminal overlap {b}");
            if(a.DistanceSquaredTo(b)<.0000001f)return;
            query.Transform=new(Basis.Identity,a+center);query.Motion=b-a;
            var fractions=world.CastMotion(query);
            Need(fractions.Length==2&&fractions[0]>=.9999f,$"clearance envelope sweep {a} -> {b}");
        }
        void Sample(Vector3 prev,Vector3 here,Vector3 side,int leg)
        {
            Need(_feet.IsOnFloor(),$"support lost leg={leg} p={here}");
            for(int i=0;i<_feet.GetSlideCollisionCount();i++){
                var hit=_feet.GetSlideCollision(i);
                if(hit.GetCollider() is CollisionObject3D c&&(c.CollisionLayer&(1u|4u|8u|16u))!=0)
                    throw new InvalidOperationException($"nonfloor leg={leg} layer={c.CollisionLayer} type={c.GetClass()} shape={hit.GetColliderShape()} p={hit.GetPosition()} normal={hit.GetNormal()} travel={hit.GetTravel()}");
                Need(hit.GetNormal().Y>.8f,$"side contact normal={hit.GetNormal()} p={here}");
            }
            Sweep(prev,here);
            foreach(float e in new[]{-.30f,0f,.30f}){
                var q=here+side*e;ray.From=q+Vector3.Up*.55f;ray.To=q-Vector3.Up*.60f;
                var hit=world.IntersectRay(ray);Need(hit.Count>0,$"physical support ray missed p={q}");
                var pos=hit["position"].AsVector3();var norm=hit["normal"].AsVector3();
                lowest=Math.Min(lowest,pos.Y);highest=Math.Max(highest,pos.Y);
                Need(highest-lowest<=.01f&&norm.Y>=.999f,$"physical seam height or normal p={q} y={pos.Y} n={norm}");
                if(total%6==0)GD.Print($"COURT RAY leg={leg} off={e} y={pos.Y:R} normal={norm} layer=2 shape={hit["shape"]}");
            }
            total++;
            if(total%6==0)GD.Print($"COURT POS leg={leg} phys={Engine.GetPhysicsFrames()} ms={Time.GetTicksMsec()-starts} here={here} travel={here-prev} W={held} floor={_feet.IsOnFloor()}");
        }
        async Task Walk(Vector3 begin,Vector3 end,int leg)
        {
            var axis=(end-begin).Normalized();var side=axis.Cross(Vector3.Up);
            Vector3 prev=_feet.GlobalPosition;
            Sweep(begin with{Y=prev.Y},end with{Y=prev.Y});
            bool reached=false;
            for(int t=0;t<270;t++){
                Guard();var now=_feet.GlobalPosition;var remain=end-now;remain.Y=0;
                if(remain.Length()<=.12f){reached=true;break;}
                var witness=P(-499.58f,-59.06f);
                bool nearSeam=leg==3&&!imageSaved&&P(now.X,now.Z).DistanceTo(witness)<2.6f;
                Face(remain,nearSeam?-.54f:.02f);if(!held)W(true);
                Need(Input.IsPhysicalKeyPressed(Key.W),"stock forward action not accepted");
                await Tick();now=_feet.GlobalPosition;
                Sample(prev,now,side,leg);prev=now;
                Need(Mathf.Abs((now-begin).Dot(side))<=.18f,$"course drift leg={leg} {now}");
                if(!imageSaved&&leg==3&&nearSeam&&P(now.X,now.Z).DistanceTo(witness) is >=1.05f and <=2.1f&&_feet.GetRealVelocity().Length()>.5f){
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    Guard();
                    var seamPoint=witness;seamPoint.Y=_valley.Grade.Height(witness)+.008f;
                    var screen=_camera.UnprojectPosition(seamPoint);
                    Need(_camera.IsPositionInFrustum(seamPoint)&&screen.X>80&&screen.X<880&&screen.Y>55&&screen.Y<485,
                        $"actual junction outside visible margin {screen}");
                    using var png=GetViewport().GetTexture().GetImage();
                    Need(_feet.GetRealVelocity().Length()>.5f&&png.GetWidth()==960&&png.GetHeight()==540&&png.SavePng(Path.Combine(_probe,"court-seam-moving.png"))==Error.Ok,"moving viewport write");
                    imageSaved=true;
                    GD.Print($"COURT FRAME eye={_camera.GlobalPosition} feet={_feet.GlobalPosition} phys={Engine.GetPhysicsFrames()} seam={seamPoint} screen={screen}");
                }
            }
            W(false);
            for(int i=0;i<8;i++){await Tick();Guard();var now=_feet.GlobalPosition;Sample(prev,now,side,leg);prev=now;}
            Need(reached&&new Vector2(_feet.Velocity.X,_feet.Velocity.Z).Length()<.02f&&P(prev.X,prev.Z).DistanceTo(end)<=.25f,$"target not reached leg={leg} actual={prev} target={end}");
        }
        try{
            Need(!Trip.Cleared&&!Driving&&Path.IsPathFullyQualified(_probe)&&Directory.Exists(_probe)
                &&!Directory.EnumerateFileSystemEntries(_probe).Any()&&Engine.PhysicsTicksPerSecond==60
                &&DisplayServer.GetName()!="headless"&&OS.GetEnvironment("EVEREST_KTM_MENU")=="1"
                && !Array.Exists(OS.GetCmdlineArgs(),arg=>arg.StartsWith("--fixed-fps",StringComparison.Ordinal)),"not fresh isolated trial");
            // Disclosed single staged position; precheck actual capsule clearance first.
            await Tick();
            Sweep(path[0]+Vector3.Up*.1f,path[0]+Vector3.Up*.1f);
            _feet.GlobalPosition=path[0]+Vector3.Up*.1f;_feet.Velocity=Vector3.Zero;_feet.ResetPhysicsInterpolation();
            for(int i=0;i<18;i++)await Tick();
            Guard();GD.Print($"COURT STAGED ({_feet.GlobalPosition}); no further pose writes");
            for(int l=0;l<path.Length-1;l++)await Walk(path[l],path[l+1],l);
            for(int l=path.Length-1;l>0;l--)await Walk(path[l],path[l-1],10-l);
            Need(imageSaved&&total>=400&&P(_feet.Position.X,_feet.Position.Z).DistanceTo(path[0])<=.25f,"incomplete return/capture");
            GD.Print($"COURT PASS samples={total} floor={lowest:R}..{highest:R} final={_feet.Position}");result=0;
            async Task Tap(Key key){
                async Task Edge(bool pressed){
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);bool done=false;
                    Callable.From(()=>{using var e=new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=pressed,Echo=false};Input.ParseInputEvent(e);Input.FlushBufferedEvents();done=true;}).CallDeferred();
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);Need(done,"deferred edge missing");
                }
                await Edge(true);await Edge(false);
            }
            await Tap(Key.Escape);Need(Panel==Page.Pause&&tree.Paused&&Input.MouseMode==Input.MouseModeEnum.Visible,"normal pause failed");
            await Tap(Key.Down);Need(Selection==1,"return not selected");
            returning=true;
            Callable.From(()=>{
                try{
                    using(var press=new InputEventKey{Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=true}){Input.ParseInputEvent(press);Input.FlushBufferedEvents();}
                    using(var release=new InputEventKey{Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=false}){Input.ParseInputEvent(release);Input.FlushBufferedEvents();}
                    if(!_changing){GD.PushError("COURT normal menu return did not start");tree.Quit(1);}
                }catch(Exception e){GD.PushError($"COURT return failed {e}");tree.Quit(1);}
            }).CallDeferred();
        }catch(Exception ex){GD.PushError($"COURT FAIL {ex}");result=1;}
        finally{if(!returning){Callable.From(()=>{W(false);Input.MouseMode=Input.MouseModeEnum.Visible;tree.Quit(result);}).CallDeferred();}}
    }
}
#endif
