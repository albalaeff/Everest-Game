#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    private readonly string _observe609=System.Environment.GetEnvironmentVariable("EVEREST_FORECOURT_OBSERVE")??"";
    private bool _missing609;
    private readonly System.Collections.Generic.List<int> _qa609Phases=[];
    private ulong _qa609Actor;
    private double _qa609Path,_qa609Wait;
    private bool _qa609Identity=true,_qa609NoContact=true;
    private float _qa609MovingGap=float.PositiveInfinity;
    internal bool Qa609FullCycle=>_qa609Phases.SequenceEqual(new[]{0,1,2,3,4})&&_qa609Identity&&
        _qa609NoContact&&_qa609MovingGap>0&&_qa609Path>10&&_qa609Wait>=3.199&&
        _rankTaxi!=null&&_rankTaxi.GlobalPosition.DistanceTo(new Vector3(638.5f,0,140))<.02f;
    internal int Qa609Phase=>_rankTaxi==null?-1:_rankTaxi.Get("_phase").AsInt32();
    internal bool Qa609Visible {get;private set;}
    internal ulong Qa609Id=>_rankTaxi?.GetInstanceId()??0;

    private void ObserveForecourt(Vector3 viewer,Vector3 car)
    {
        if(_observe609 is not ("fresh" or "reload"))return;
        if(_rankTaxi is not {} taxi||_curbWalker is not {} w){
            if(!_missing609)GD.Print("KTM609 MISSING BINDING");
            _missing609=true;return;
        }
        static float[] V(Vector3 p)=>[p.X,p.Y,p.Z];
        bool Signed(Node n)=>n.GetChildren().OfType<Label3D>().Any(l=>l.Text=="TAXI");
        float Gap(Vector3 world){
            var local=taxi.ToLocal(world);
            return new Vector2(Mathf.Max(Mathf.Abs(local.X)-1f,0f),Mathf.Max(Mathf.Abs(local.Z)-2.26f,0f)).Length()-.24f;
        }
        var walkerGap=Gap(w.Body.GlobalPosition);
        var visiblePeople=_people.Where(p=>p.Body.Visible).ToArray();
        float minimumGap=visiblePeople.Length==0?999f:visiblePeople.Min(p=>Gap(p.Body.GlobalPosition));
        int contactCount=0;
        foreach(var p in visiblePeople)
            for(int i=0;i<p.Body.GetSlideCollisionCount();i++)
                if(p.Body.GetSlideCollision(i).GetCollider()==taxi)contactCount++;
        var cam=taxi.GetViewport().GetCamera3D();
        var target=taxi.GlobalPosition+Vector3.Up*1.72f;
        bool inView=cam is not null&&cam.IsPositionInFrustum(target);
        bool solidBlocked=inView&&taxi.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(cam!.GlobalPosition,target,1)).Count!=0;
        Qa609Visible=inView&&!solidBlocked;
        if(_qa609Actor==0)_qa609Actor=taxi.GetInstanceId();
        int signs=taxi.GetParent().GetChildren().OfType<PhysicsBody3D>().Count(Signed);
        int wheels=taxi.GetChildren().OfType<MeshInstance3D>().Count(m=>Mathf.IsEqualApprox(Mathf.Abs(m.Position.X),.9f)&&Mathf.IsEqualApprox(Mathf.Abs(m.Position.Z),1.39f));
        _qa609Identity &= taxi.GetInstanceId()==_qa609Actor&&Signed(taxi)&&signs==5&&wheels==4;
        _qa609NoContact &= contactCount==0;
        int phase=Qa609Phase;
        if(_qa609Phases.Count==0||_qa609Phases[^1]!=phase)_qa609Phases.Add(phase);
        _qa609Path=Math.Max(_qa609Path,taxi.Get("_at").AsDouble());
        _qa609Wait=Math.Max(_qa609Wait,taxi.Get("_wait").AsDouble());
        if(phase is 1 or 3)_qa609MovingGap=Mathf.Min(_qa609MovingGap,minimumGap);
        GD.Print("KTM609 "+System.Text.Json.JsonSerializer.Serialize(new{
            visit=_observe609,tick=Engine.GetPhysicsFrames(), id=taxi.GetInstanceId(),phase=Qa609Phase,
            path=taxi.Get("_at").AsDouble(),wait=taxi.Get("_wait").AsDouble(),look=taxi.Get("_look").AsDouble(),
            taxi=V(taxi.GlobalPosition),yaw=taxi.GlobalRotation.Y,signed=Signed(taxi),
            signedCount=taxi.GetParent().GetChildren().OfType<PhysicsBody3D>().Count(Signed),
            walker=V(w.Body.GlobalPosition),walkerYaw=w.Body.GlobalRotation.Y,walkerVisible=w.Body.Visible,northbound=w.Back,
            walkerGap,minimumGap,contactCount,viewer=V(viewer),hero=V(car),inView,solidBlocked,
            wheels=taxi.GetChildren().OfType<MeshInstance3D>().Where(m=>Mathf.IsEqualApprox(Mathf.Abs(m.Position.X),.9f)&&Mathf.IsEqualApprox(Mathf.Abs(m.Position.Z),1.39f))
                .Select(m=>new{p=V(m.Position),axis=V(m.Basis.X),up=V(m.Basis.Y)}).ToArray()
        }));
    }
}

public partial class City
{
    private async void CheckForecourt609()
    {
        int exit=1;string visit=OS.GetEnvironment("EVEREST_FORECOURT_OBSERVE");
        Key[] keys=[Key.W,Key.A,Key.E,Key.Escape];
        var tree=GetTree();ulong id=0;bool capture=false;
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static void KeyEvent(Key k,bool press){
            using var e=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=press,Echo=false};
            Input.ParseInputEvent(e);Input.FlushBufferedEvents();
        }
        async Task Tick()=>await ToSignal(tree,SceneTree.SignalName.PhysicsFrame);
        bool Focus()=>GetWindow().HasFocus()&&Engine.TimeScale==1;
        async Task Tap(Key k)
        {
            async Task Edge(bool pressed){
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                bool done=false;
                Callable.From(()=>{KeyEvent(k,pressed);done=true;}).CallDeferred();
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                Need(done,"deferred edge not dispatched");
            }
            await Edge(true);await Edge(false);
        }
        void Ground()
        {
            Need(Focus()&&!Driving&&Panel==Page.Play&&Input.MouseMode==Input.MouseModeEnum.Captured&&_feet.IsOnFloor(),"normal foot play lost");
            for(int i=0;i<_feet.GetSlideCollisionCount();i++){
                var hit=_feet.GetSlideCollision(i);
                if(hit.GetNormal().Y<=.8f){
                    var obj=hit.GetCollider() as CollisionObject3D;
                    GD.Print($"KTM609 CONTACT {obj?.Name} layer={obj?.CollisionLayer} pos={hit.GetPosition()} normal={hit.GetNormal()}");
                    throw new InvalidOperationException("unexpected side contact");
                }
            }
        }
        async Task Walk(Key k,Func<Vector3,bool> reached,int limit=650)
        {
            Ground();KeyEvent(k,true);
            try{
                for(int i=0;i<limit&&!reached(_feet.Position);i++){
                    await Tick();Ground();Need(Input.IsPhysicalKeyPressed(k),"actual movement key not accepted");
                }
                Need(reached(_feet.Position),"ordinary route waypoint not reached");
            }finally{KeyEvent(k,false);}
            for(int i=0;i<8;i++){await Tick();Ground();}
        }
        async Task View(string file)
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Need(Focus(),"view focus lost");
            using var png=GetViewport().GetTexture().GetImage();
            Need(png.GetWidth()==960&&png.GetHeight()==540&&png.SavePng(Path.Combine(OS.GetEnvironment("EVEREST_FORECOURT_OUTPUT"),file+".png"))==Error.Ok,"view write failed");
        }
        try{
            Need(visit is "fresh" or "reload"&&!_checking&&OS.IsDebugBuild()&&Engine.PhysicsTicksPerSecond==60
                &&DisplayServer.GetName()!="headless","not normal City test");
            string expected=OS.GetEnvironment("EVEREST_FORECOURT_PROFILE_NAME");
            string actual=Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(ProjectSettings.GlobalizePath("user://"))));
            Need(System.Text.RegularExpressions.Regex.IsMatch(expected,"^ktm-609-[0-9a-f]{12,32}$")&&
                string.Equals(actual,expected,StringComparison.OrdinalIgnoreCase),"not disposable profile");
            string outDir=OS.GetEnvironment("EVEREST_FORECOURT_OUTPUT");
            Need(Path.IsPathFullyQualified(outDir)&&Directory.Exists(outDir)&&!Directory.EnumerateFileSystemEntries(outDir).Any(),"not fresh QA output");
            for(int i=0;i<36;i++)await Tick();
            Ground();
            id=_life.Qa609Id;
            Need(id!=0,"actual taxi binding absent");
            if(visit=="fresh"){
                Need(!Trip.Cleared&&IsInstanceValid(_valley.GateDoor)&&
                    new Vector2(_feet.Position.X-683,_feet.Position.Z-150.65f).Length()<.15f,"not ordinary fresh arrival");
                await Walk(Key.A,p=>p.Z>=150.80f,90);
                await Walk(Key.W,p=>p.X<=678.30f);
                Need(Prompt.Contains("Passport",StringComparison.OrdinalIgnoreCase),"passport prompt absent");
                await Tap(Key.E);
                Need(Panel==Page.Passport&&IsInstanceValid(_valley.GateDoor),"normal passport panel absent");
                await Tap(Key.E);
                for(int i=0;i<30&&IsInstanceValid(_valley.GateDoor);i++)await Tick();
                Need(Trip.Cleared&&Panel==Page.Play&&!IsInstanceValid(_valley.GateDoor),"real clearance/save failed");
                await Walk(Key.W,p=>p.X<=654.45f);
            }else{
                Need(Trip.Cleared&&!IsInstanceValid(_valley.GateDoor)&&
                    new Vector2(_feet.Position.X-661,_feet.Position.Z-150).Length()<.15f,"not genuine saved cleared reload");
                await Walk(Key.W,p=>p.X<=654.45f);
            }
            await Walk(Key.W,p=>p.X<=649.55f);
            Need(Prompt.Contains("Drive",StringComparison.OrdinalIgnoreCase),"gold vehicle approach blocked");
            await Tap(Key.E);
            Need(Driving,"normal car entry failed");
            for(int i=0;i<12;i++)await Tick();
            await Tap(Key.E);
            Need(!Driving&&_feet.CollisionLayer==32,"normal stationary exit failed");
            // Do not alter taxi phase/path or force a sighting. Remain safely at ordinary exit.
            int done=0;
            for(int i=0;i<2700;i++){
                await Tick();Ground();Need(_life.Qa609Id==id,"taxi actor changed");
                if(!capture&&_life.Qa609Visible&&_life.Qa609Phase is >0 and <4){
                    await View("taxi-visible");capture=true;
                }
                if(_life.Qa609Phase==4){if(++done>=60)break;}
            }
            GD.Print($"KTM609 RESULT {visit} phase={_life.Qa609Phase} captured={capture} id={id}");
            Need(_life.Qa609FullCycle,"full ordered taxi cycle / dwell / home / identity / moving clearance unverified");
            GD.Print($"KTM609 COMPLETE {visit}");exit=0;
        }catch(Exception e){GD.PushError($"KTM609 FAILED {e}");}
        finally{
            foreach(var k in keys)KeyEvent(k,false);
            Input.MouseMode=Input.MouseModeEnum.Visible;tree.Quit(exit);
        }
    }
}
#endif
