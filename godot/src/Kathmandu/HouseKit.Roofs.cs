using System;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

internal sealed partial class HouseKit
{
    private void Cap(bool street)
    {
        float h = _height;
        float z = -plan.Recess;
        float length = depth + z;
        float mid = z-length*.5f;
        if (plan.Top == Roof.Tile)
        {
            float rise = length * .195f;
            float over = _wood ? .94f : .52f;
            Color tile = new(plan.Detail%2 == 0 ? "a65235" : "8d4935");
            // Closed gable between two tiled planes. Close the verge, then set the
            // bracket knees back into the masonry below the supported lip.
            mesh.Gable(At(0,h,mid), new(width,rise,length), yaw, _wall, _brick);
            for (int s = -1; s <= 1; s += 2)
            {
                float run = length*.5f+over;
                float fall = rise * run / (length*.5f);
                var axis = _axes * new Basis(Vector3.Right, s*Mathf.Atan2(fall,run));
                mesh.Pitch(At(0,h+rise-fall*.5f+.09f,mid+s*run*.5f),
                    new(width+.015f,.18f,Mathf.Sqrt(run*run+fall*fall)+.04f),axis,tile,Finish.Tile);
                Box(0,h+rise-fall-.07f,mid+s*run,width,.16f,.14f,Wood,1);
            }
            Box(0,h+rise+.2f,mid,width,.22f,.33f,tile.Lightened(.11f),0);
            if (!street) return;
            Band(0,h-.19f,z+.08f,width-.04f,.22f,.25f,White,2);
            int pairs = (int)Math.Ceiling(width/1.26f);
            for (int i = 0; i < pairs; ++i)
            {
                float x = ((i+.5f)/pairs-.5f)*width;
                mesh.Beam(At(x,h-.98f,z+.02f),At(x,h-.4f,z+over-.07f),.13f,Wood,2,.17f);
                Box(x,h-.43f,z+over-.10f,.21f,.13f,.24f,new("76503a"));
            }
            return;
        }
        Box(0,h,mid,width,.19f,length+.28f,_cement,0);
        float parapet = .39f + plan.Detail%5*.083f;
        Box(0,h+parapet*.5f,z,width,parapet,.16f,_wall,1);
        Box(0,h+parapet,z,width,.083f,.23f,White,1);
        for (int s = -1; s <= 1; s += 2)
            Box(s*(width*.5f-.085f),h+parapet*.5f,mid,.17f,parapet,length,_wall,1);
        Box(0,h+parapet*.5f,-depth+.085f,width,parapet,.17f,_wall,1);

        int side = plan.Detail%2 == 0 ? -1 : 1;
        float core = width*(.33f+.04f*(plan.Detail%4));
        float stairX = side*(width-core)*.37f;
        float stairZ = mid-length*.18f;
        bool stair = plan.Top is Roof.Tank or Roof.Dish or Roof.Terrace or Roof.Solar;
        if (stair)
        {
            Box(stairX,h+1.23f,stairZ,core,2.4f,2.44f,_wall,0,Finish.Stucco);
            Box(stairX,h+2.49f,stairZ,core+.29f,.19f,2.69f,_cement,0);
            Box(stairX,h+1.14f,stairZ+1.24f,.94f,2.12f,.064f,_frame,1);
        }
        if (plan.Top == Roof.Tank || plan.Top == Roof.Solar || plan.Top == Roof.Garden)
        {
            int count = plan.Top == Roof.Tank && core > 3.28f ? 2 : 1;
            for (int j = 0; j < count; ++j)
            {
                var tank = At(stairX+(j-(count-1)*.5f)*1.48f,h+(stair ? 2.585f : .095f),stairZ);
                mesh.Drum(tank+Vector3.Up*.79f,1.31f,1.58f,Ink,0);
                if (!street) continue;
                mesh.Drum(tank+Vector3.Up*1.63f,.74f,.11f,Ink,1);
                for (int k = 0; k < 4; ++k)
                    mesh.Drum(tank+Vector3.Up*(.18f+k*.39f),1.37f,.066f,_iron,2);
            }
        }
        float x0 = -side*width*.207f;
        if (plan.Top == Roof.Solar)
        {
            float x = x0;
            mesh.Pitch(At(x,h+.72f,z-1.6f),new(1.95f,.094f,1.87f),_axes*new Basis(Vector3.Right,.55f),new("253849"),Finish.Glass);
            mesh.Pipe(At(x,h+1.27f,z-2.4f),1.92f,.39f,_axes*new Basis(Vector3.Back,Mathf.Pi/2),White);
            for (int s = -1; s <= 1; s += 2)
                Box(x+s*.78f,h+.64f,z-2.35f,.08f,1.15f,.08f,_iron);
        }
        else if (plan.Top == Roof.Dish)
        {
            Box(x0,h+.89f,z-1.2f,.074f,1.64f,.074f,Ink,1);
            mesh.Dish(At(x0,h+1.7f,z-1.2f),_axes*new Basis(Vector3.Right,-.58f));
            mesh.Beam(At(x0,h+1.47f,z-1.1f),At(x0,h+1.98f,z-.67f),.038f,White);
        }
        else if (plan.Top == Roof.Garden)
        {
            for (int i = -1; i <= 1; ++i)
            {
                var p = At(i*width*.26f,h+.4f,z-.8f);
                mesh.Drum(p,.61f,.63f,Red,1);
                mesh.Ball(p+Vector3.Up*.56f,new(.97f,1.13f,.89f),new("507045"),1,Finish.Leaves);
            }
        }
        else if (plan.Top == Roof.Sheet || plan.Top == Roof.Terrace)
        {
            float w = width*.43f;
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                {
                    float d = 2.25f-j*.16f;
                    Box(x0+i*(w*.5f-.14f),h+d*.5f,mid+j*1.37f,.081f,d,.081f,_iron,0);
                }
            var tint = new Color(plan.Detail%3 == 0 ? "994737" : "457787");
            mesh.Pitch(At(x0,h+2.25f,mid),new(w,.113f,3.21f),_axes*new Basis(Vector3.Right,.116f),tint,Finish.Shutter);
        }
        else if (plan.Top == Roof.Extension)
        {
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                {
                    float x = i*(width*.5f-.32f), pz = mid+j*(length*.5f-.32f);
                    Box(x,h+.69f,pz,.31f,1.34f,.31f,_cement,0);
                    for (int k = -1; k <= 1; k += 2)
                        Box(x+k*.103f,h+1.84f,pz,.024f,1.12f+.17f*j,.024f,new("684538"),1);
                }
        }
        if (stair && plan.Detail%4 == 2)
        {
            Box(x0,h+1.72f,mid,.044f,3.37f,.044f,Ink,1);
            for (int j = 0; j < 3; j++) Box(x0,h+3.32f-.23f*j,mid,.96f,.03f,.03f,Ink);
        }
    }
}
