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
    private Vector3 _qa609Dwell;
    private bool _qa609DwellSeen;
    internal bool Qa609FullCycle=>_qa609Phases.SequenceEqual(new[]{0,1,2,3,4})&&_qa609Identity&&
        _qa609NoContact&&_qa609MovingGap>0&&_qa609Path>10&&_qa609Wait>=3.199&&
        _rankTaxi!=null&&_rankTaxi.GlobalPosition.DistanceTo(new Vector3(638.5f,0,140))<.02f;
    internal int Qa609Phase=>_rankTaxi==null?-1:_rankTaxi.Get("_phase").AsInt32();
    internal bool Qa609Visible {get;private set;}
    internal ulong Qa609Id=>_rankTaxi?.GetInstanceId()??0;

    internal bool Qa609CaptureView(Camera3D camera,Rid feet,int phase,bool report)
    {
        if(_rankTaxi is not {} taxi||Qa609Phase!=phase||phase!=3||!_qa609DwellSeen||taxi.Get("_at").AsDouble()<20||taxi.Get("_at").AsDouble()>23||taxi.GlobalPosition.DistanceTo(_qa609Dwell)<3.5f)return false;
        var label=taxi.GetChildren().OfType<Label3D>().SingleOrDefault(l=>l.Text=="TAXI");
        if(label==null)return false;
        var c=label.GlobalPosition;
        // Exact shipped Gold roof-box geometry; the label is one-sided, so its
        // front cannot be required from the back during the naturally turned dwell.
        var meshes=taxi.GetChildren().OfType<MeshInstance3D>().Where(m=>{
            var a=m.GetAabb();return (a.GetCenter()-new Vector3(0,1.72f,0)).Length()<.015f&&
                (a.Size-new Vector3(.53f,.18f,.22f)).Length()<.015f;
        }).ToArray();
        if(meshes.Length!=1)return false;
        var roof=meshes[0];var aabb=roof.GetAabb();
        var boxCentre=roof.ToGlobal(aabb.GetCenter());
        var corners=new System.Collections.Generic.List<Vector3>{boxCentre};
        foreach(float x in new[]{aabb.Position.X,aabb.End.X})foreach(float y in new[]{aabb.Position.Y,aabb.End.Y})
            foreach(float z in new[]{aabb.Position.Z,aabb.End.Z})corners.Add(roof.ToGlobal(new(x,y,z)));
        var signs=corners.ToArray();
        float labelFacing=label.GlobalBasis.Z.Normalized().Dot((camera.GlobalPosition-c).Normalized());
        var b0=taxi.ToGlobal(new Vector3(-.72f,.82f,-1.55f));
        var b1=taxi.ToGlobal(new Vector3(.72f,.82f,-1.55f));
        var b2=taxi.ToGlobal(new Vector3(-.72f,.82f,1.55f));
        var b3=taxi.ToGlobal(new Vector3(.72f,.82f,1.55f));
        Vector3[] body=[b0,b1,b2,b3];
        var screen=camera.GetViewport().GetVisibleRect().Size;
        bool In(Vector3 x){if(!camera.IsPositionInFrustum(x))return false;
            var p=camera.UnprojectPosition(x);return p.X>=16&&p.Y>=16&&p.X<=screen.X-16&&p.Y<=screen.Y-16;}
        if(!signs.All(In)||body.Count(In)<3)return false;
        var sp=signs.Select(camera.UnprojectPosition).ToArray();
        var bp=body.Where(In).Select(camera.UnprojectPosition).ToArray();
        float sw=sp.Max(p=>p.X)-sp.Min(p=>p.X),sh=sp.Max(p=>p.Y)-sp.Min(p=>p.Y);
        float bw=bp.Max(p=>p.X)-bp.Min(p=>p.X);
        if(sw<12||sh<4||bw<45)return false;
        var labelSpan=taxi.GlobalBasis.X*.265f;
        float labelWidth=camera.UnprojectPosition(c+labelSpan).DistanceTo(camera.UnprojectPosition(c-labelSpan));
        if(phase==1&&(labelFacing<.2f||labelWidth<12))return false;
        bool Clear(Vector3 point){
            using var q=PhysicsRayQueryParameters3D.Create(camera.GlobalPosition,point,1|2|4|8|16|32);
            q.Exclude=new Godot.Collections.Array<Rid>{taxi.GetRid(),feet};
            return taxi.GetWorld3D().DirectSpaceState.IntersectRay(q).Count==0;
        }
        int signClear=signs.Count(Clear),bodyClear=body.Where(In).Count(Clear);
        bool visible=Clear(boxCentre)&&signClear>=6&&bodyClear>=3&&(phase!=1||Clear(c));
        if(visible&&report)GD.Print("KTM609 VIEW "+System.Text.Json.JsonSerializer.Serialize(new{phase,id=taxi.GetInstanceId(),tick=Engine.GetPhysicsFrames(),frame=Engine.GetProcessFrames(),path=taxi.Get("_at").AsDouble(),displacement=taxi.GlobalPosition.DistanceTo(_qa609Dwell),cam=new[]{camera.GlobalPosition.X,camera.GlobalPosition.Y,camera.GlobalPosition.Z},yaw=camera.GlobalRotation.Y,screen=new[]{sp[0].X,sp[0].Y},roofBoxWidth=sw,roofBoxHeight=sh,bodyWidth=bw,signClear,bodyClear,labelFacing,labelWidth,frontLabelVisible=labelFacing>=.2f&&Clear(c)}));
        return visible;
    }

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
        if(phase==2){_qa609Dwell=taxi.GlobalPosition;_qa609DwellSeen=true;}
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
        var tree=GetTree();ulong id=0;var capture=new System.Collections.Generic.HashSet<int>();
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
        async Task<bool> View(int phase)
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Need(Focus()&&!Driving&&Panel==Page.Play&&Input.MouseMode==Input.MouseModeEnum.Captured,"visual focus lost");
            if(!_life.Qa609CaptureView(_camera,_feet.GetRid(),phase,true))return false;
            string file=phase switch{1=>"taxi-approach",2=>"taxi-dwell",_=>"taxi-depart"};
            using var png=GetViewport().GetTexture().GetImage();
            Need(png.GetWidth()==960&&png.GetHeight()==540&&png.SavePng(Path.Combine(OS.GetEnvironment("EVEREST_FORECOURT_OUTPUT"),file+".png"))==Error.Ok,"view write failed");
            return true;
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
                    new Vector2(_feet.Position.X-683,_feet.Position.Z-151.22f).Length()<.15f,"not ordinary fresh arrival");
                await Walk(Key.A,p=>p.Z>=150.80f,90);
                await Walk(Key.W,p=>p.X<=678.30f);
                Need(Prompt.Contains("Passport",StringComparison.OrdinalIgnoreCase),"passport prompt absent");
                await Tap(Key.E);
                Need(Panel==Page.Passport&&IsInstanceValid(_valley.GateDoor),"normal passport panel absent");
                await Tap(Key.E);
                for(int i=0;i<30&&IsInstanceValid(_valley.GateDoor);i++)await Tick();
                Need(Trip.Cleared&&Panel==Page.Play&&!IsInstanceValid(_valley.GateDoor),"real clearance/save failed");
                GD.Print("KTM609 COMPLETE fresh");exit=0;return; // prepare only the genuine saved clearance for the separate reload departure proof
            }else{
                Need(Trip.Cleared&&!IsInstanceValid(_valley.GateDoor)&&
                    new Vector2(_feet.Position.X-671.5f,_feet.Position.Z-150).Length()<.15f,"not genuine saved cleared reload");
                await Walk(Key.W,p=>p.X<=654.45f);
            }
            // The previous run proved actual pickup and stationary E/E. This distinct visual case
            // stops at the previously accepted grounded waypoint before the gold car can obscure the taxi.
            Ground();Need(new Vector2(_feet.Position.X-654.3f,_feet.Position.Z-(visit=="fresh"?150.95f:150f)).Length()<.65f,"unexpected safe sightline");
            float dyaw=Mathf.Wrap(.60f-_yaw,-Mathf.Pi,Mathf.Pi);
            using(var motion=new InputEventMouseMotion{Relative=new Vector2(-dyaw/.0026f,(_pitch-.02f)/.0023f)}){
                Input.ParseInputEvent(motion);Input.FlushBufferedEvents();
            }
            await Tick();Ground();Need(Mathf.Abs(Mathf.Wrap(_yaw-.60f,-Mathf.Pi,Mathf.Pi))<.025f,"ordinary visual look missing");
            var standing=_feet.Position;
            int done=0;
            for(int i=0;i<2700;i++){
                await Tick();Ground();Need(_life.Qa609Id==id,"taxi actor changed");
                Need(new Vector2(_feet.Position.X-standing.X,_feet.Position.Z-standing.Z).Length()<.20f,"viewer moved");
                int phase=_life.Qa609Phase;
                if(phase is >=1 and <=3&&!capture.Contains(phase)&&_life.Qa609CaptureView(_camera,_feet.GetRid(),phase,false)){
                    if(await View(phase))capture.Add(phase);
                }
                if(_life.Qa609Phase==4){if(++done>=60)break;}
            }
            GD.Print($"KTM609 RESULT {visit} phase={_life.Qa609Phase} captured={string.Join(",",capture.OrderBy(x=>x))} id={id}");
            Need(_life.Qa609FullCycle,"full ordered taxi cycle / dwell / home / identity / moving clearance unverified");
            Need(capture.Contains(3),"natural visible signed taxi roof/body frame(s) missing: retain actual trace without forcing phase");
            GD.Print($"KTM609 COMPLETE {visit}");exit=0;
        }catch(Exception e){GD.PushError($"KTM609 FAILED {e}");}
        finally{
            foreach(var k in keys)KeyEvent(k,false);
            Input.MouseMode=Input.MouseModeEnum.Visible;tree.Quit(exit);
        }
    }
}
#endif
