using System;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

/// <summary>Local origin at pavement level on the front plane. +Z is out into the lane.
/// A change of width never moves the jamb of an enterable room.</summary>
internal sealed partial class HouseKit(StreetMesh mesh, CityArchitecture plan, Vector3 origin,
    float width, float depth, float yaw)
{
    private readonly Color _frame = new(plan.Frame), _wall = new(plan.Wall);
    private readonly Basis _axes = new(Vector3.Up, yaw);
    private readonly bool _wood = plan.Style == Facade.Lattice;
    private readonly bool _glass = plan.Style == Facade.Curtain;
    private readonly bool _brick = plan.Style is Facade.Lattice or Facade.Frame
        || plan.Style == Facade.Shutters && plan.Detail % 3 != 0;
    private readonly float _height = 3.18f + (plan.Storeys - 1) * plan.Course;
    private readonly Color _cement = new("aaa399"), _iron = new("3e4343");
    internal float Height => _height;
    internal bool Balcony => plan.Balcony;
    internal Vector3 At(float x, float y, float z) => origin + _axes * new Vector3(x, y, z);
    private void Box(float x, float y, float z, float w, float h, float d, Color c, int lod = 2,
        Finish f = Finish.Paint, bool solid = false) => mesh.Box(At(x, y, z), new(w, h, d), c, yaw, f, lod, solid);
    private void Band(float x, float y, float z, float w, float h, float d, Color c, int strip, int lod = 2) =>
        mesh.Trim(At(x, y, z), new(w, h, d), yaw, c, strip, lod);

    internal void Build(bool store, bool street, bool carved = false)
    {
        float start = store ? 2.98f : 0;
        float setback = plan.Recess;
        float step = _height - plan.Course;
        var finish = _brick ? Finish.Brick : Finish.Stucco;
        void Volume(float bottom, float top, float cut)
        {
            var centre = At(0, (bottom + top) * .5f, -(depth + cut) * .5f);
            var extent = new Vector3(width, top - bottom, depth - cut);
            mesh.Shell(centre, extent, _wall, yaw, finish, plan.Course, plan.Bays, street);
            mesh.Occlude(centre, extent, yaw);
        }
        if (setback == 0) Volume(start, _height, 0);
        else
        {
            Volume(start, step, 0);
            Volume(step, _height, setback);
        }
        if (!street) Door();
        // Keep the first slab at the original sign brackets. Side elevation glazing is
        // inset into its own frame, never hung in the gap between two party walls.
        var slab = _wood ? _frame : plan.Style == Facade.Frame ? _cement : White.Darkened(.12f);
        float lip = Balcony ? 1.04f : .63f;
        Box(0,3.12f,lip*.5f-.06f,width-.04f,.18f,lip+.12f,slab,1);
        for (int j = 1; j < plan.Storeys; ++j)
        {
            float y = 3.18f + (j-1)*plan.Course;
            float z = j == plan.Storeys-1 ? -setback : 0;
            bool gallery = Balcony && (j == 1 || plan.Rail == 1 || (j+plan.Detail)%2 == 0);
            if (j > 1)
            {
                float projection = gallery ? 1.02f : _wood ? .14f : .24f;
                Box(0,y-.045f,(projection+z)*.5f-.05f,width-.04f,.14f,projection-z+.1f,slab,1);
            }
            if (carved && j == 1) TailorBay(y);
            else if (_wood && j == plan.Storeys - 1) ProjectedBay(y);
            else WindowRow(j, y, z);
            if (gallery || z < -.6f) Rail(y, gallery ? .96f : .08f);
            if (street && j > 1 && j == plan.Storeys-1 && plan.Detail%5 == 0 && !_wood && !_glass)
                Band(-width*.31f,y+.39f,z+.235f,.82f,.42f,.44f,White,3);
            if (street && gallery && (plan.Area == District.Residential ? j == 1 && plan.Detail%3 != 0 :
                j == 2 && plan.Detail%4 == 1)) Washing(y);
        }
        if (street) StreetDetails(store);
        Cap(street);
    }

    private void TailorBay(float baseY)
    {
        float mid = baseY + 1.33f;
        Box(0,mid,.05f,4.52f,1.97f,.11f,Ink.Darkened(.62f),1);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 1.44f;
            for (int j = -1; j <= 1; j++)
            for (int k = -1; k <= 1; k++)
            {
                float u = x + j*.42f, v = mid + k*.5f;
                foreach (int side in new[]{-1,1})
                {
                    var peak = At(u,v+side*.25f,.19f);
                    mesh.Beam(peak,At(u-.21f,v,.19f),.048f,Wood,2);
                    mesh.Beam(peak,At(u+.21f,v,.19f),.048f,Wood,2);
                }
            }
        }
        foreach (int i in new[]{-3,-1,1,3})
        {
            Box(i*.72f,mid,.24f,.2f,1.89f,.46f,_frame,1);
            for (int j = -2; j <= 2; j++) Box(i*.72f,mid+j*.31f,.47f,.14f,.15f,.08f,Wood);
        }
        foreach (int side in new[]{-1,1})
        {
            Box(0,mid+.84f*side,.27f,4.73f,.2f,.56f,Wood,1);
            Box(0,mid+1.01f*side,.32f,5.04f,.14f,.67f,_frame,1);
            Box(0,mid+1.09f*side,.38f,5.25f,.052f,.76f,Wood,1);
        }
    }

    private void Door()
    {
        float door = width * .24f;
        Box(door,1.22f,.054f,1.38f,2.44f,.14f,_frame,1);
        Box(door,1.13f,.136f,1.13f,2.26f,.04f,Wood,1);
        Box(door+.38f,1.02f,.173f,.065f,.24f,.08f,Gold);
        Box(-door,1.35f,.04f,width*.35f,1.44f,.11f,_frame,1);
        Box(-door,1.35f,.102f,width*.32f,1.26f,.05f,Glass,1,Finish.Window);
        if (plan.Style == Facade.Villa)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                mesh.Drum(At(i*(width*.5f-.34f),1.5f,.28f),.31f,3,White,1);
                Box(i*(width*.5f-.34f),2.85f,.28f,.47f,.28f,.48f,White,1);
            }
        }
    }

    private void WindowRow(int j, float y, float z)
    {
        int count = plan.Bays;
        float span = width / count;
        bool shutter = plan.Style == Facade.Shutters;
        bool arcade = plan.Style == Facade.Arcade;
        float h = _glass ? plan.Course-.32f : _wood ? 1.29f : arcade ? 2.04f : 1.64f;
        float cy = y + plan.Course*.54f;
        Color glazing = _glass ? new("34617a") : plan.Detail%2 == 0 ? new("495458") : new("3c4651");
        if (_glass)
        {
            Box(0,cy,z+.025f,width-.44f,h,.13f,glazing,1,Finish.Window);
            Box(0,cy+.42f,z+.131f,width-.43f,.062f,.08f,_frame);
        }
        for (int i = 0; i < count; ++i)
        {
            float x = (i+.5f)*span-width*.5f;
            float w = span*(_wood || shutter ? .54f : arcade ? .64f : .71f);
            if (!_glass)
            {
                Box(x,cy,z+.043f,w+.16f,h+.17f,.144f,_frame,1);
                if (_wood) Band(x,cy,z+.13f,w,h,.067f,White,0,1);
                else Box(x,cy,z+.13f,w,h,.065f,glazing,1,Finish.Window);
                Box(x,cy-h*.5f-.087f,z+.14f,w+.34f,.106f,.31f,arcade ? White : _frame);
                if (!_wood)
                {
                    Box(x,cy,z+.18f,.067f,h,.045f,_frame);
                    if (plan.Detail%3 != 0 || arcade)
                        Box(x,cy+.29f*h,z+.183f,w,.064f,.052f,_frame);
                }
                if (shutter)
                {
                    float leaf = Math.Min(.39f,span*.17f);
                    for (int s = -1; s <= 1; s += 2)
                        Band(x+s*(w*.5f+.09f+leaf*.5f),cy,z+.091f,leaf,h,.085f,_frame,1);
                }
                if (arcade)
                {
                    Box(x,cy+h*.5f+.12f,z+.11f,w+.46f,.14f,.38f,White,1);
                    Box(x,cy+h*.5f+.23f,z+.07f,w+.27f,.10f,.29f,White);
                }
            }
            if (_glass || plan.Style == Facade.Frame || arcade || plan.Style == Facade.Villa)
            {
                var pier = _glass ? _frame : arcade || plan.Style == Facade.Villa ? White : _cement;
                float size = _glass ? .083f : .235f;
                if (i > 0) Box(x-span*.5f, y+plan.Course*.5f,z+.082f,size,plan.Course-.12f,.25f,pier,1);
                if (i == 0 || i == count-1)
                    Box((i == 0 ? -1 : 1)*(width*.5f-.138f),y+plan.Course*.5f,z+.092f,.27f,plan.Course,.30f,
                        _glass ? _wall : pier,1);
            }
        }
    }

    private void ProjectedBay(float y)
    {
        float w = width * (plan.Area == District.Patan ? .89f : .74f);
        int n = w > 6 ? 5 : 3;
        float cy = y + 1.32f;
        Box(0,cy,.21f,w,1.68f,.51f,_frame,1);
        for (int i = 0; i < n; ++i)
        {
            float x = (i+.5f)*w/n-w*.5f;
            Band(x,cy,.484f,w/n-.145f,1.35f,.052f,White,0,1);
            Box(x,cy+.34f,.53f,w/n-.06f,.065f,.071f,_frame);
            mesh.Beam(At(x,y+.04f,.02f),At(x,y+.47f,.49f),.13f,_frame,2);
        }
        foreach (int side in new[] {-1,1})
        {
            Band(0,cy+side*.82f,.52f,w+.18f,.16f,.12f,White,2);
            Box(0,cy+side*.93f,.24f,w+.39f,.095f,.71f,_frame,1);
        }
    }

    private void Rail(float y, float z)
    {
        float w = width-.3f;
        bool solid = plan.Rail == 2 || plan.Style == Facade.Villa;
        var trim = solid ? White : _iron;
        if (solid) Box(0,y+.34f,z,w,.62f,.13f,_wall,1,Finish.Stucco);
        else Box(0,y+.46f,z,w,.046f,.06f,trim);
        Box(0,y+.94f,z,w+.05f,.072f,.09f,trim,1);
        int n = (int)Math.Ceiling(w/(plan.Rail == 3 ? .49f : 1.22f));
        for (int i = 0; i <= n; ++i)
            Box(w*(i/(float)n-.5f),y+.48f,z,.05f,.93f,.05f,trim);
        for (int s = -1; s <= 1; s += 2)
            Box(s*w*.5f,y+.94f,z*.5f,.056f,.062f,z,_iron);
    }

    private void Washing(float y)
    {
        for (int s = -1; s <= 1; s += 2) Box(s*width*.32f,y+1.31f,.68f,.045f,2.58f,.045f,_iron);
        Box(0,y+2.56f,.68f,width*.64f,.026f,.026f,_iron);
        Color[] cloth = [new("8b2943"),new("d78c47"),new("80b7bb"),White,new("375582")];
        for (int i = 0; i < 4; ++i)
        {
            float x = (i-1.5f)*width*.15f;
            float h = .68f+.13f*((plan.Detail+i)%4);
            Box(x,y+2.56f-h*.5f,.68f,.61f,h,.04f,cloth[(plan.Detail+i)%5],2,Finish.Fabric);
        }
    }

    private void Planters(float y)
    {
        for (int i = -1; i <= 1; i++)
        {
            float x = -width*.24f+i*.52f;
            mesh.Drum(At(x,y+.195f,.62f),.34f,.39f,Red,2);
            mesh.Ball(At(x,y+.637f,.62f),new(.46f,.66f,.49f),new("527046"),2,Finish.Leaves);
            mesh.Ball(At(x+.09f,y+.94f,.7f),new(.119f,.129f,.124f),new("e68d37"),3);
        }
    }

    private void StreetDetails(bool store)
    {
        if (plan.Area == District.Residential && !store && plan.Detail%3 == 0)
        {
            // Place pots inside the first balcony instead of occupying a shop's entrance.
            if (Balcony) Planters(3.21f);
        }
        // Pipe is wall mounted and stops above the shop beam.
        float top = plan.Recess > 0 ? _height-plan.Course : _height;
        if (plan.Detail%3 != 0 && top > 3.26f)
        {
            float x = -width*.5f+.105f;
            mesh.Drum(At(x,(top+3.26f)*.5f,.159f),.094f,top-3.26f,_iron,2);
            for (float y = 3.5f; y < top; y += 2.42f)
                Box(x,y,.10f,.17f,.084f,.25f,_cement,3);
        }
        if (plan.Area == District.Thamel && plan.Detail%3 == 0)
        {
            float x = -width*.38f;
            Box(x,6.35f,.34f,.09f,.09f,.73f,Ink);
            Box(x,8.35f,.34f,.09f,.09f,.73f,Ink);
            Box(x,7.35f,.72f,.55f,2.1f,.14f,new("6d2036"),1);
            for (int j = 0; j < 4; ++j)
                Box(x,6.67f+j*.45f,.805f,.35f,.065f,.035f,new("ff6845"),1,Finish.Lamp);
        }
        if (!store && plan.Area is District.Asan or District.Indra && plan.Detail%6 == 0)
        {
            // Diagonal timber shoes on the solid frontage, kept inside the display depth.
            float x = width*.5f-.29f;
            mesh.Beam(At(x,.1f,.66f),At(x,3.08f,.23f),.13f,Wood,1);
            Box(x,.08f,.57f,.36f,.16f,.39f,Wood,1,Finish.Paint,true);
            Box(x,3.03f,.20f,.34f,.24f,.28f,Wood,1);
        }
    }
}
