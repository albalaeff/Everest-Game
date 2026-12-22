#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

// Native isolated empty fixture. The real shipped ExpeditionCar, chassis, road rays,
// wheels, V4 skin, and controls are used; wall/floor/camera are test-only.
public partial class Impact605Probe : Node3D
{
    private ExpeditionCar _car = null!;
    private Camera3D _camera = null!;
    private StaticBody3D _wall = null!;
    private const float Face=657.62f;
    private static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
    private static void KeyEvent(Key k,bool press){
        using var e=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=press,Echo=false};
        Input.ParseInputEvent(e);Input.FlushBufferedEvents();
    }
    private StaticBody3D Solid(Vector3 center,Vector3 size,uint layer,Color color){
        var b=new StaticBody3D{Position=center,CollisionLayer=layer,CollisionMask=0};
        b.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=size}});
        b.AddChild(new MeshInstance3D{Mesh=new BoxMesh{Size=size,Material=new StandardMaterial3D{AlbedoColor=color,Roughness=.8f}}});
        AddChild(b);return b;
    }
    private float Gap(){
        var x=_car.GlobalBasis.X;var z=_car.GlobalBasis.Z;
        return Face-(_car.GlobalPosition.X+Mathf.Abs(x.X)*.985f+Mathf.Abs(z.X)*2.215f);
    }
    private bool NearWall(float margin,bool report=false){
        foreach(var collider in _car.GetChildren().OfType<CollisionShape3D>()){
            using var q=new PhysicsShapeQueryParameters3D{Shape=collider.Shape,Transform=collider.GlobalTransform,
                CollisionMask=1,Margin=margin,Exclude=new Godot.Collections.Array<Rid>{_car.GetRid()}};
            foreach(var hit in GetWorld3D().DirectSpaceState.IntersectShape(q,8)){
                var obj=hit["collider"].AsGodotObject() as CollisionObject3D;
                if(obj is null||obj!=_wall||obj.GetRid()!=_wall.GetRid()||obj.CollisionLayer!=1)throw new InvalidOperationException("unexpected solid in isolated empty fixture");
                if(report)GD.Print($"IMPACT605 WALL exact RID={obj.GetRid()} shape={hit["shape"]} margin={margin:R}");
                return true;
            }
        }
        return false;
    }
    private bool Wheels(){
        foreach(float x in new[]{-.907f,.907f})foreach(float z in new[]{-1.39f,1.39f}){
            var a=_car.ToGlobal(new Vector3(x,0,z));
            using var q=PhysicsRayQueryParameters3D.Create(a,a-_car.GlobalBasis.Y*.88f,2);
            if(GetWorld3D().DirectSpaceState.IntersectRay(q).Count==0)return false;
        }
        return true;
    }
    private MeshInstance3D[] MarkMeshes()=>_car.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>()
        .Where(m=>m.MaterialOverlay is ShaderMaterial).ToArray();
    private (int count,string signature,string[] entries) Marks(){
        int n=0;var signature=new System.Collections.Generic.List<string>();
        foreach(var m in MarkMeshes()){
            var a=((ShaderMaterial)m.MaterialOverlay).GetShaderParameter("marks").AsVector4Array();
            foreach(var v in a)if(v.W>=.5f){n++;signature.Add($"{m.Name}:{v}");}
        }
        signature.Sort(StringComparer.Ordinal);return(n,string.Join(";",signature),signature.ToArray());
    }
    private async Task Run(){
        int exit=1;bool candidate=OS.GetEnvironment("EVEREST_IMPACT605_VERSION")=="candidate";
        var tree=GetTree();var keys=new[]{Key.W,Key.S,Key.Space};
        string outDir=OS.GetEnvironment("EVEREST_IMPACT605_OUTPUT");
        async Task Tick()=>await ToSignal(tree,SceneTree.SignalName.PhysicsFrame);
        float laneZ=153;
        void Guard(){
            Need(GetWindow().HasFocus()&&Engine.TimeScale==1&&Engine.PhysicsTicksPerSecond==60&&_car.Driving&&Input.MouseMode==Input.MouseModeEnum.Captured,"lost normal fixture input");
            Need(_car.GlobalPosition.X>=646.5f&&_car.GlobalPosition.X<=656.0f&&Mathf.Abs(_car.GlobalPosition.Z-laneZ)<.4f&&_car.GlobalBasis.Y.Y>.97f&&_car.GlobalBasis.Z.Dot(Vector3.Right)>.99f&&Mathf.Abs(_car.Speed)<3.7f&&Wheels(),"outside straight supported empty-fixture guard");
        }
        void Log(string phase,int tick){
            var m=Marks();
            GD.Print("IMPACT605 "+System.Text.Json.JsonSerializer.Serialize(new{phase,tick,globalTick=Engine.GetPhysicsFrames(),p=_car.GlobalPosition.ToString(),v=_car.LinearVelocity.ToString(),angular=_car.AngularVelocity.ToString(),basis=_car.GlobalBasis.ToString(),speed=_car.Speed,gap=Gap(),marks=m.count,signature=m.signature,gear=_car.Gear,rpm=_car.Rpm,keys=keys.Select(Input.IsPhysicalKeyPressed).ToArray()}));
        }
        async Task Shot(string name,bool cabin=false){
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Guard();
            using var im=GetViewport().GetTexture().GetImage();
            Need(im.GetWidth()==960&&im.GetHeight()==540&&im.SavePng(Path.Combine(outDir,name+".png"))==Error.Ok,"view failed");
        }
        try{
            Need(OS.IsDebugBuild()&&DisplayServer.GetName()!="headless"&&Engine.PhysicsTicksPerSecond==60&&GetWindow().HasFocus(),"not native focused debug fixture");
            Need(Path.IsPathFullyQualified(outDir)&&Directory.Exists(outDir)&&!Directory.EnumerateFileSystemEntries(outDir).Any(),"not fresh isolated output");
            foreach(string arg in OS.GetCmdlineArgs())Need(!arg.StartsWith("--fixed-fps"),"no fixed fps override");
            Solid(new(648,-.1f,153),new(60,.2f,60),2,new Color(.24f,.24f,.25f));
            _wall=Solid(new(Face+.25f,1.5f,153),new(.5f,3,10),1,new Color(.55f,.49f,.43f));
            AddChild(new DirectionalLight3D{RotationDegrees=new(-45,-30,0),LightEnergy=1.5f,ShadowEnabled=true});
            var env=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(.21f,.31f,.42f),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new(.8f,.8f,.8f),AmbientLightEnergy=.6f};
            AddChild(new WorldEnvironment{Environment=env});
            var data=Godot.FileAccess.GetFileAsBytes("res://terrain/kathmandu.bin");Need(data.Length>0,"missing exact shipped terrain");
            _car=new ExpeditionCar{Name="ImpactFixtureCar"};AddChild(_car);_car.Build(Model.Wheel(),new RoadGrade(data));_car.ShowCabin(false);_car.Qa605Bind();
            _car.GlobalPosition=new(648,.71f,153);_car.GlobalRotation=new(0,Mathf.Pi/2,0);_car.ResetPhysicsInterpolation();
            _camera=new Camera3D{Current=true,Fov=71,Near=.045f,Far=200};AddChild(_camera);
            _camera.GlobalPosition=new(651,2.4f,157.5f);_camera.LookAt(new(648,.9f,153));
            Input.MouseMode=Input.MouseModeEnum.Captured;
            for(int i=0;i<120;i++)await Tick();
            _car.Driving=true;Guard();Need(_car.LinearVelocity.Length()<.1f&&Gap()>5&&Marks().count==0,"not clean parked start");
            // Camera follows while keeping the rear and side visible during the isolated contacts.
            void ViewRear(){_camera.GlobalPosition=_car.GlobalPosition+new Vector3(3.2f,1.9f,4.2f);_camera.LookAt(_car.GlobalPosition+Vector3.Up*.2f);}
            async Task Hit(string phase,float target=3.12f){
                bool touched=false;float prior=Gap();float beforeSpeed=_car.Speed;
                for(int i=0;i<600;i++){
                    await Tick();Guard();float gap=Gap();
                    // A margin-only hit can be one tick before the body reaches the wall.
                    if(gap<=0&&prior>0&&NearWall(.012f,true))touched=true;
                    if(i%6==0||touched)Log(phase,i);
                    Need(gap>-.045f,$"{phase} crossed too deeply at {gap:R} m");
                    if(touched)break;
                    Need(_car.Speed<=.08f,"unexpected contact or reverse direction");
                    KeyEvent(Key.S,-_car.Speed<target);
                    prior=gap;beforeSpeed=_car.Speed;
                }
                KeyEvent(Key.S,false);
                Need(touched&&-beforeSpeed>=2.5f&&-beforeSpeed<3.7f,"no qualifying prior-tick approach speed");
                GD.Print($"IMPACT605 approach speed {-beforeSpeed:R}");
                for(int i=0;i<18;i++){
                    await Tick();Guard();float gap=Gap();
                    Need(gap<=.018f&&gap>-.045f&&NearWall(.018f),$"{phase} contact lost at tick {i}, gap {gap:R} m");
                    KeyEvent(Key.S,Mathf.Abs(_car.Speed)<.4f);
                }
                KeyEvent(Key.S,false);
                ViewRear();Log(phase+"-hit",0);
            }
            await Hit("first");
            Need(Marks().count==(candidate?1:0),"first mark count mismatch");
            var firstMarks=Marks();var first=firstMarks.signature;
            Need(!candidate||_car.Qa605Events.Count==1,"native marked signal missing");
            // Hold the real accepted brake/low pedal, never drive past wall.
            for(int i=0;i<180;i++){
                await Tick();Guard();
                Need(Gap()<=.018f&&Gap()>-.045f&&NearWall(.018f)&&Mathf.Abs(_car.Speed)<.8f,"sustained episode physically separated or moving too fast");
                KeyEvent(Key.S,Mathf.Abs(_car.Speed)<.40f);
                if(i%15==0)Log("sustain",i);
            }
            KeyEvent(Key.S,false);Need(Marks().signature==first,"duplicate or changed mark during press");
            async Task Retreat(string phase,float distance=3.2f){
            int clear=0;bool retreated=false;bool settled=false;
            for(int i=0;i<360;i++){
                await Tick();Guard();if(i%6==0)Log(phase,i);
                if(Gap()>=distance){retreated=true;break;}
                KeyEvent(Key.W,_car.Speed<2f);
            }
            KeyEvent(Key.W,false);KeyEvent(Key.Space,true);
            for(int i=0;i<180;i++){
                await Tick();Guard();
                Need(Gap()>.75f&&!NearWall(.018f),"retreat gap absent");
                clear=_car.LinearVelocity.Length()<.1f&&_car.AngularVelocity.Length()<.1f?clear+1:0;
                if(clear>=60){settled=true;break;}
            }
            KeyEvent(Key.Space,false);Need(retreated&&settled&&clear>=60,"no true separation");
            }
            await Retreat("retreat-first");Need(Marks().signature==first,"first mark changed after true separation");ViewRear();await Shot("first");
            await Hit("second");
            Need(Marks().count==(candidate?2:0),"second mark count mismatch");
            Need(!candidate||_car.Qa605Events.Count==2,"two native marked signals missing");
            var secondMarks=Marks();var second=secondMarks.signature;Need(!candidate||firstMarks.entries.All(e=>secondMarks.entries.Contains(e,StringComparer.Ordinal)),"first persistent mark missing");
            foreach(var e in _car.Qa605Events)Need(e.layer==1&&e.speed>=2.5f&&e.speed<5.5f&&!e.heavy,"unexpected actual contact classification");
            await Retreat("retreat-second",4.7f);Need(Marks().signature==second,"second mark changed after retreat");ViewRear();await Shot("second");
            _car.ShowCabin(true);_camera.GlobalPosition=_car.ToGlobal(new(.48f,1.05f,.18f));_camera.LookAt(_car.ToGlobal(new(.48f,1.03f,-7f)));
            await Shot("cabin");Need(Marks().signature==second,"cabin changed overlays");
            _car.ShowCabin(false);ViewRear();await Shot("exterior-return");Need(Marks().signature==second,"exterior restore changed overlays");
            // The airport lane is at z=150, three metres from the parked test lane.
            // Use City._Process's settled zero-pitch, zero-orbit chase pose at a
            // confirmed unobstructed stop. The real City and its actors stay out.
            async Task Chase(string name){
                await Tick();Guard();
                var focus=_car.GlobalPosition+Vector3.Up*1.13f;
                var back=Vector3.Back.Rotated(Vector3.Up,_car.Rotation.Y);
                var offset=Vector3.Up*1.71f+back*(6.41f+Math.Min(1.45f,Math.Abs(_car.Speed)*.065f));
                using var ray=PhysicsRayQueryParameters3D.Create(focus,focus+offset,1);
                Need(GetWorld3D().DirectSpaceState.IntersectRay(ray).Count==0&&focus.X+offset.X<Face,"chase obstructed");
                _camera.Far=5800;
                _camera.GlobalPosition=focus+offset;_camera.LookAt(focus-back*2);
                Log(name,0);
                await Shot(name);
            }
            await Chase("chase-before");
            await Tick();Guard();
            var parked=_car.GlobalPosition;
            Need(Gap()>4.6f&&Marks().signature==second&&!keys.Any(Input.IsPhysicalKeyPressed),"not clear for recovery");
            _car.Recover();
            laneZ=150;
            Need(_car.GlobalPosition.DistanceTo(new Vector3(parked.X,.83f,laneZ))<.01f
                &&_car.LinearVelocity.IsZeroApprox()&&_car.AngularVelocity.IsZeroApprox(),"wrong airport recovery pose or velocity");
            Log("recover",0);
            for(int i=1;i<=120;i++){
                await Tick();Guard();
                Need(Gap()>4.6f&&!NearWall(.018f)&&Marks().signature==second
                    &&_car.Qa605Events.Count==(candidate?2:0),"recovery contact or overlay change");
                if(i%20==0)Log("settling",i);
            }
            Need(Mathf.Abs(_car.GlobalPosition.Y-.67f)<.02f&&_car.LinearVelocity.Length()<.1f
                &&_car.AngularVelocity.Length()<.1f,"vehicle did not settle on four tyres");
            await Chase("chase-recovered");
            // Leave one 60 Hz step below the 45 mm penetration guard after
            // recovery, including pedal overshoot. Still require a light hit.
            await Hit("third",2.60f);
            var third=Marks();
            Need(third.count==(candidate?3:0)&&_car.Qa605Events.Count==third.count
                &&secondMarks.entries.All(e=>third.entries.Contains(e,StringComparer.Ordinal)),"wrong marks after recontact");
            if(candidate){
                var hit=_car.Qa605Events[2];
                Need(hit.layer==1&&hit.speed>=2.5f&&hit.speed<5.5f&&!hit.heavy&&hit.point.IsFinite()
                    &&hit.point.Z>2.2f,"wrong post-recovery impact");
            }
            await Retreat("retreat-third",4.7f);
            await Chase("chase-recontact");
            Need(Marks().signature==third.signature&&_car.Qa605Events.Count==third.count,"marks changed after recontact");
            GD.Print("IMPACT605 RECOVERY PASS");
            GD.Print("IMPACT605 COMPLETE "+(candidate?"candidate":"stock"));exit=0;
        }catch(Exception e){GD.PushError("IMPACT605 FAILED "+e);}
        finally{
            foreach(var k in keys)KeyEvent(k,false);if(_car!=null)_car.Driving=false;
            Input.MouseMode=Input.MouseModeEnum.Visible;tree.Quit(exit);
        }
    }
    public override void _Ready()=>CallDeferred(nameof(Begin));
    private async void Begin()=>await Run();
}
#endif
