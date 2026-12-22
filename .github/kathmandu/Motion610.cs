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
        if(OS.GetEnvironment("EVEREST_610_CASE")=="owner"){await Check610Owner();return;}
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
        int images=0, supported=0;
        float peak=0;
        bool captureFailed=false;
        void Draw()
        {
            draws++;
            if(tick>=18 && (phase is "move" or "stop")){
                var eye=_camera.Position;
                peak=Mathf.Max(peak,Mathf.Abs(eye.Y-_valley.Grade.Height(eye)-1.63f));
                supported++;
                if(mode!="ratio" && images<24){
                    using var image=GetViewport().GetTexture().GetImage();
                    string path=Path.Combine(OS.GetEnvironment("EVEREST_610_OUTPUT"),$"{mode}-{images:D2}.png");
                    captureFailed|=image.GetWidth()!=960||image.GetHeight()!=540||image.SavePng(path)!=Error.Ok;
                    images++;
                }
            }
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
            Need(Mathf.Abs(point.Y-_valley.Grade.Height(p))<.001f,"road height disagrees with physical support");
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
            Need(mode is "forward" or "strafe" or "turn" or "pause" or "grade" or "ratio","unknown case");
            var args=OS.GetCmdlineArgs();
            // Godot consumes --fixed-fps before exposing OS.GetCmdlineArgs().
            // The runner validates the launch and both measured render phases per moving tick.
            foreach(var arg in args)
                Need(arg!="--write-movie" && (mode=="ratio" || !arg.StartsWith("--fixed-fps")),
                    "unsupported timing or movie override");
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
            for(int i=0;i<(mode=="ratio"?20:54);i++)await Tick(i>=12);
            var start=_feet.Position;float yaw0=_yaw;
            phase="move";var move=mode=="strafe"?Key.A:Key.W;
            int duration=mode switch{"strafe"=>24,"turn"=>45,"pause"=>18,"ratio"=>24,_=>81};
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
            phase="stop";for(int i=0;i<(mode=="ratio"?24:33);i++)await Tick(true);
            Need(HeldMask()==0&&new Vector2(_feet.Velocity.X,_feet.Velocity.Z).Length()<.01f,"movement did not settle");
            if(mode=="pause"){
                phase="pause";await IdleTap(Key.Escape);
                for(int i=0;i<6;i++)await Tick(false);
                Need(Panel==Page.Pause&&GetTree().Paused&&Input.MouseMode==Input.MouseModeEnum.Visible,"ordinary pause failed");
                phase="resume";await IdleTap(Key.Escape);
                for(int i=0;i<12;i++)await Tick(i>=2);
                Need(Panel==Page.Play&&!GetTree().Paused&&Input.MouseMode==Input.MouseModeEnum.Captured,"ordinary resume failed");
            }
            Need(draws>=12&&supported>=3,"insufficient native rendered samples");
            GD.Print($"{prefix},support,{mode},{supported},{Num(peak)},{images}");
            Need(!captureFailed&&(mode=="ratio"||images>=3),"missing rendered walk sequence");
            if(OS.GetEnvironment("EVEREST_610_VERSION")=="candidate")
                Need(float.IsFinite(peak)&&peak<=.0065f,"rendered eye outside supported gait envelope");
            GD.Print($"{prefix} COMPLETE {mode} ticks={tick} draws={draws}");exitCode=0;
        }
        catch(Exception ex){GD.PushError($"{prefix} FAILED {mode}: {ex}");}
        finally{
            if(connected)rendering.Disconnect(RenderingServer.SignalName.FramePostDraw,drawCallback);
            foreach(var key in keys)Send(key,false);
            Input.MouseMode=Input.MouseModeEnum.Visible;GetTree().Quit(exitCode);
        }
    }
    private async Task Check610Owner()
    {
        const string prefix="KTM610";
        var tree=GetTree();Key[] keys=[Key.W,Key.A,Key.E,Key.C];int exit=1;bool connected=false;
        string phase="arrival";ulong epoch=Time.GetTicksUsec();
        static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
        static void Send(Key k,bool press){
            using var e=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=press,Echo=false};
            Input.ParseInputEvent(e);Input.FlushBufferedEvents();
        }
        static string Num(double n)=>n.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
        static string Vec(Vector3 v)=>$"{Num(v.X)},{Num(v.Y)},{Num(v.Z)}";
        bool Focus()=>GetWindow().HasFocus()&&Engine.TimeScale==1;
        async Task Tick()=>await ToSignal(tree,SceneTree.SignalName.PhysicsFrame);
        async Task Tap(Key k){
            async Task Edge(bool pressed){
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);bool done=false;
                Callable.From(()=>{Send(k,pressed);done=true;}).CallDeferred();
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                Need(done,"deferred edge missing");
            }
            await Edge(true);await Edge(false);
        }
        void Ground(){
            Need(Focus()&&!Driving&&Panel==Page.Play&&Input.MouseMode==Input.MouseModeEnum.Captured&&_feet.IsOnFloor(),"normal foot play lost");
            for(int i=0;i<_feet.GetSlideCollisionCount();i++)
                Need(_feet.GetSlideCollision(i).GetNormal().Y>.8f,"unexpected side contact");
        }
        void Log(string kind){
            GD.Print($"{prefix},owner,{kind},{phase},{Engine.GetPhysicsFrames()},{Time.GetTicksUsec()-epoch},{Driving},{_driverView},{_feet.CollisionLayer},{_feet.CollisionMask},{(int)Panel},{(int)Input.MouseMode},{Vec(_feet.Position)},{Vec(_feet.Velocity)},{Vec(Vehicle.Position)},{Vec(Vehicle.LinearVelocity)},{Vec(_camera.Position)},{Vec(_camera.Rotation)},{Num(Engine.GetPhysicsInterpolationFraction())},{Trip.Cleared}");
        }
        async Task Walk(Key k,Func<Vector3,bool> reached,int limit=650){
            Ground();Send(k,true);
            try{
                for(int i=0;i<limit&&!reached(_feet.Position);i++){
                    await Tick();Ground();Need(Input.IsPhysicalKeyPressed(k),"actual movement key not accepted");
                }
                Need(reached(_feet.Position),"ordinary route waypoint not reached");
            }finally{Send(k,false);}
            for(int i=0;i<8;i++){await Tick();Ground();}
            Log("waypoint");
        }
        bool ClearExit(){
            foreach(var side in new[]{1.65f,-1.65f,2.2f,-2.2f}){
                var p=Vehicle.GlobalPosition+Vehicle.GlobalBasis.X*side;p.Y=_valley.Grade.Height(p)+.08f;
                using var shape=new CapsuleShape3D{Radius=.34f,Height=1.8f};
                using var q=new PhysicsShapeQueryParameters3D{Shape=shape,Transform=new(Basis.Identity,p+Vector3.Up*.91f),CollisionMask=1|4|8|16};
                if(GetWorld3D().DirectSpaceState.IntersectShape(q,1).Count!=0)continue;
                using var ray=PhysicsRayQueryParameters3D.Create(Vehicle.GlobalPosition,p+Vector3.Up,1|8);
                if(GetWorld3D().DirectSpaceState.IntersectRay(ray).Count!=0)continue;
                GD.Print($"{prefix},owner,exit-clear,{Num(side)},{Vec(p)}");return true;
            }return false;
        }
        var rendering=RenderingServer.Singleton;var draw=Callable.From(()=>Log("draw"));
        async Task View(string name){
            await ToSignal(rendering,RenderingServer.SignalName.FramePostDraw);
            Need(Focus()&&Panel==Page.Play&&Input.MouseMode==Input.MouseModeEnum.Captured,"lost real rendered ownership");
            using var image=GetViewport().GetTexture().GetImage();
            Need(image.GetWidth()==960&&image.GetHeight()==540&&image.SavePng(Path.Combine(OS.GetEnvironment("EVEREST_610_OUTPUT"),name+".png"))==Error.Ok,"view write failed");
            Log("view");
        }
        try{
            Need(!_checking&&OS.IsDebugBuild()&&Engine.PhysicsTicksPerSecond==60&&DisplayServer.GetName()!="headless"&&!Trip.Cleared&&!Driving,"not ordinary fresh city");
            string expected=OS.GetEnvironment("EVEREST_610_PROFILE_NAME");
            string actual=Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(ProjectSettings.GlobalizePath("user://"))));
            Need(System.Text.RegularExpressions.Regex.IsMatch(expected,"^ktm-610-[0-9a-f]{12,32}$")&&string.Equals(actual,expected,StringComparison.OrdinalIgnoreCase)&&!Directory.Exists(Main.Saves),"not fresh disposable profile");
            string dir=OS.GetEnvironment("EVEREST_610_OUTPUT");
            Need(Path.IsPathFullyQualified(dir)&&Directory.Exists(dir)&&!System.Linq.Enumerable.Any(Directory.EnumerateFileSystemEntries(dir)),"output not fresh");
            foreach(var arg in OS.GetCmdlineArgs())Need(!arg.StartsWith("--fixed-fps")&&arg!="--write-movie","unsupported timing override");
            for(int i=0;i<36;i++)await Tick();Ground();
            Need(IsInstanceValid(_valley.GateDoor)&&new Vector2(_feet.Position.X-683,_feet.Position.Z-150.65f).Length()<.15f,"not ordinary fresh arrival");
            await Walk(Key.A,p=>p.Z>=150.80f,90);
            await Walk(Key.W,p=>p.X<=678.30f);
            Need(Prompt.Contains("Passport",StringComparison.OrdinalIgnoreCase),"passport prompt absent");
            await Tap(Key.E);Need(Panel==Page.Passport&&IsInstanceValid(_valley.GateDoor),"normal passport panel absent");
            await Tap(Key.E);for(int i=0;i<30&&IsInstanceValid(_valley.GateDoor);i++)await Tick();
            Need(Trip.Cleared&&Panel==Page.Play&&!IsInstanceValid(_valley.GateDoor),"actual clearance/save failed");
            string receiptPath=Path.Combine(SaveFolder,"kathmandu.txt");
            Need(File.Exists(receiptPath),"actual clearance receipt missing");
            string receipt=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(receiptPath)));
            GD.Print($"{prefix},owner,clearance-save,{receipt}");
            await Walk(Key.W,p=>p.X<=654.45f);await Walk(Key.W,p=>p.X<=649.55f);
            Need(Prompt.Contains("Drive",StringComparison.OrdinalIgnoreCase)&&Vehicle.LinearVelocity.Length()<.1f,"parked approach blocked");
            Need(rendering.Connect(RenderingServer.SignalName.FramePostDraw,draw)==Error.Ok,"draw observer failed");connected=true;
            phase="before-enter";Log("pose");var parked=Vehicle.GlobalPosition;
            phase="enter";await Tap(Key.E);Need(Driving&&_driverView&&_feet.CollisionLayer==0&&_feet.CollisionMask==0,"normal car ownership failed");
            Log("pose");await View("cockpit");
            phase="chase";await Tap(Key.C);Need(Driving&&!_driverView,"normal chase failed");await View("chase");
            phase="cockpit-return";await Tap(Key.C);Need(Driving&&_driverView,"normal cockpit return failed");Log("pose");
            Need(Vehicle.LinearVelocity.Length()<.1f&&Vehicle.GlobalPosition.DistanceTo(parked)<.04f,"car moved during parked case");
            for(int i=0;i<60&&!ClearExit();i++)await Tick();
            Need(ClearExit(),"all stock exits blocked; no forced exit");
            phase="exit";await Tap(Key.E);Need(!Driving&&_feet.CollisionLayer==32&&_feet.CollisionMask==(1|2|4|8|16),"normal exit ownership failed");
            Log("pose");await View("after-exit");
            phase="settled";for(int i=0;i<18;i++)await Tick();Ground();Log("pose");
            Need(Vehicle.GlobalPosition.DistanceTo(parked)<.04f,"car shifted through exit");
            Need(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(receiptPath)))==receipt,"parked interaction altered actual clearance save");
            GD.Print($"{prefix},owner,exit-save,{receipt}");
            GD.Print($"{prefix} COMPLETE owner");exit=0;
        }catch(Exception e){GD.PushError($"{prefix} FAILED owner: {e}");}
        finally{
            if(connected)rendering.Disconnect(RenderingServer.SignalName.FramePostDraw,draw);
            foreach(var k in keys)Send(k,false);Input.MouseMode=Input.MouseModeEnum.Visible;tree.Quit(exit);
        }
    }
}
#endif
