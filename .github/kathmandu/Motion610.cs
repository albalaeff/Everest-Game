#if DEBUG
using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private async void Check610Motion()
    {
        static void Need(bool condition,string message)
        { if(!condition)throw new InvalidOperationException(message); }
        static string Num(double n)=>n.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
        static string Vec(Vector3 v)=>$"{Num(v.X)},{Num(v.Y)},{Num(v.Z)}";
        static void Send(Key key,bool pressed)
        {
            using var e=new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=pressed,Echo=false};
            Input.ParseInputEvent(e);Input.FlushBufferedEvents();
        }
        const string prefix="KTM610";
        Key[] keys=[Key.W,Key.A,Key.Left,Key.Escape];
        string mode=OS.GetEnvironment("EVEREST_610_CASE");
        string phase="preflight";int tick=0,draws=0;
        ulong epoch=Time.GetTicksUsec();int exitCode=1;bool connected=false;
        bool Held(Key k)=>Input.IsPhysicalKeyPressed(k);
        int HeldMask()=>(Held(Key.W)?1:0)|(Held(Key.A)?2:0)|(Held(Key.Left)?4:0)|(Held(Key.Escape)?8:0);
        void Draw()
        {
            draws++;
            GD.Print($"{prefix},draw,{mode},{phase},{tick},{Time.GetTicksUsec()-epoch},"
                +$"{Num(Engine.GetPhysicsInterpolationFraction())},{Vec(_camera.Position)},"
                +$"{Vec(_camera.Rotation)},{(int)Panel},{(int)Input.MouseMode}");
        }
        var rendering=RenderingServer.Singleton;var drawCallback=Callable.From(Draw);
        async Task Tick(bool inspect)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);tick++;
            Need(tick<450&&Engine.TimeScale==1&&GetWindow().HasFocus(),"tick bound, time scale or focus");
            Need(!Driving&&!Trip.Cleared&&_feet.CollisionLayer==32&&_feet.CollisionMask==(1|2|4|8|16),
                "ownership, passport or collision state changed");
            if(!inspect)return;
            var p=_feet.GlobalPosition;
            using var query=PhysicsRayQueryParameters3D.Create(p+Vector3.Up*.70f,p-Vector3.Up*.60f,2);
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);
            Need(hit.Count!=0,"missing layer-2 support ray");
            var point=hit["position"].AsVector3();var support=hit["collider"].AsGodotObject() as CollisionObject3D;
            Need(support!=null,"unidentified support");
            GD.Print($"{prefix},tick,{mode},{phase},{tick},{Time.GetTicksUsec()-epoch},"
                +$"{HeldMask()},{Vec(p)},{Vec(_feet.Velocity)},{Num(_step)},{Num(_yaw)},{Num(_pitch)},{Num(point.Y)},"
                +$"{_feet.IsOnFloor()},{_feet.GetSlideCollisionCount()},{support!.GetClass()},{support.Name},{support.CollisionLayer}");
            Need(_feet.IsOnFloor(),"lost floor");
            if(mode=="grade")Need(support.Name.ToString()=="GateBridgeFloor","left physical Gate–Bridge support");
            for(int i=0;i<_feet.GetSlideCollisionCount();i++){
                var contact=_feet.GetSlideCollision(i);
                if(contact.GetNormal().Dot(Vector3.Up)<=.8f){
                    var collider=contact.GetCollider() as CollisionObject3D;
                    GD.Print($"{prefix},side,{tick},{collider?.Name},{collider?.CollisionLayer},{Vec(contact.GetNormal())}");
                    throw new InvalidOperationException("side contact");
                }
            }
        }
        async Task IdleTap(Key key)
        {
            // Dispatch the real pause-changing input outside render and physics callbacks.
            async Task Edge(bool pressed){
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                bool done=false;
                Callable.From(()=>{Send(key,pressed);done=true;}).CallDeferred();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                Need(done,"deferred edge not dispatched");
            }
            await Edge(true);await Edge(false);
        }
        try
        {
            Need(!_checking&&DisplayServer.GetName()!="headless"&&Engine.PhysicsTicksPerSecond==60
                &&Panel==Page.Play&&!Trip.Cleared&&!Driving,"not the normal rendered uncleared City");
            Need(mode is "forward" or "strafe" or "turn" or "pause" or "grade","unknown case");
            foreach(var arg in OS.GetCmdlineArgs())Need(arg!="--fixed-fps"&&!arg.StartsWith("--fixed-fps=")
                &&arg!="--write-movie","unsupported timing or movie override");
            string expected=OS.GetEnvironment("EVEREST_610_PROFILE_NAME");
            string actual=Path.TrimEndingDirectorySeparator(Path.GetFullPath(ProjectSettings.GlobalizePath("user://")));
            Need(System.Text.RegularExpressions.Regex.IsMatch(expected,"^ktm-610-[0-9a-f]{12,32}$")
                &&string.Equals(Path.GetFileName(actual),expected,StringComparison.OrdinalIgnoreCase)
                &&!Directory.Exists(Main.Saves),"not uniquely named disposable profile");
            for(int i=0;i<90&&!GetWindow().HasFocus();i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            Need(GetWindow().HasFocus()&&Input.MouseMode==Input.MouseModeEnum.Captured,"normal City did not capture cursor");
            var spawn=_feet.Position;var ordinaryStart=new Vector3(683,0,150.65f);
            Need(new Vector2(spawn.X-ordinaryStart.X,spawn.Z-ordinaryStart.Z).Length()<.05f,"not ordinary airport spawn");
            if(mode=="grade"){
                // Only this separate case is staged; all subsequent movement uses input.
                var along=Streets.Gate.DirectionTo(Streets.Bridge);var across=along.Cross(Vector3.Up);
                var site=Streets.Gate+along*22-across*7.2f;
                var h0=_valley.Grade.Height(site);var h1=_valley.Grade.Height(site+along*3);
                Need(h0>0&&Math.Abs(h1-h0)>.012f,"source grade not measurably sloped");
                site.Y=h0+.08f;
                using var shape=new CapsuleShape3D{Radius=.296f,Height=1.76f};
                using var q=new PhysicsShapeQueryParameters3D{Shape=shape,Transform=new(Basis.Identity,site+Vector3.Up*.885f),CollisionMask=1|4|8|16,
                    Exclude=new Godot.Collections.Array<Rid>{_feet.GetRid()}};
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                Need(GetWorld3D().DirectSpaceState.IntersectShape(q,1).Count==0,"grade stage occupied");
                _feet.Position=site;_feet.Velocity=Vector3.Zero;_yaw=Mathf.Atan2(-along.X,-along.Z);
                GD.Print($"{prefix},staged-grade,{Vec(site)},{Num(h0)},{Num(h1)}");
            }
            var error=rendering.Connect(RenderingServer.SignalName.FramePostDraw,drawCallback);
            Need(error==Error.Ok,"could not observe real rendered frames");connected=true;
            phase="settle";
            for(int i=0;i<54;i++)await Tick(i>=12);
            var start=_feet.Position;float yaw0=_yaw;
            phase="move";var move=mode=="strafe"?Key.A:Key.W;
            int duration=mode switch{"strafe"=>24,"turn"=>45,"pause"=>18,_=>81};
            Send(move,true);
            for(int i=0;i<duration;i++){
                if(mode=="turn"&&i==11)Send(Key.Left,true);
                if(mode=="turn"&&i==26)Send(Key.Left,false);
                await Tick(true);Need(Held(move),"held movement key not accepted");
                if(mode=="turn")Need(Held(Key.Left)==(i>=11&&i<26),"turn key mismatch");
            }
            Send(move,false);var movingEnd=_feet.Position;
            Need(new Vector2(movingEnd.X-start.X,movingEnd.Z-start.Z).Length()>.35f,"no genuine movement");
            if(mode=="turn")Need(Math.Abs(_yaw-yaw0)>.25f,"turn not accepted");
            phase="stop";for(int i=0;i<33;i++)await Tick(true);
            Need(HeldMask()==0&&new Vector2(_feet.Velocity.X,_feet.Velocity.Z).Length()<.01f,"movement did not settle");
            if(mode=="pause"){
                phase="pause";await IdleTap(Key.Escape);
                for(int i=0;i<6;i++)await Tick(false);
                Need(Panel==Page.Pause&&GetTree().Paused&&Input.MouseMode==Input.MouseModeEnum.Visible,"ordinary pause failed");
                phase="resume";await IdleTap(Key.Escape);
                for(int i=0;i<12;i++)await Tick(i>=2);
                Need(Panel==Page.Play&&!GetTree().Paused&&Input.MouseMode==Input.MouseModeEnum.Captured,"ordinary resume failed");
            }
            Need(draws>=12,"insufficient native rendered samples");
            GD.Print($"{prefix} COMPLETE {mode} ticks={tick} draws={draws}");exitCode=0;
        }
        catch(Exception ex){GD.PushError($"{prefix} FAILED {mode}: {ex}");}
        finally{
            if(connected)rendering.Disconnect(RenderingServer.SignalName.FramePostDraw,drawCallback);
            foreach(var key in keys)Send(key,false);
            Input.MouseMode=Input.MouseModeEnum.Visible;GetTree().Quit(exitCode);
        }
    }
}
#endif
