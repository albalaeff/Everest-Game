using Godot;

namespace Everest.Kathmandu.Shechen;

/// <summary>Three original paintings in the last three bays of the peach wall.
/// The pilasters interrupt the plaster, so each bay has its own UV rectangle.</summary>
internal static class EcoWall
{
    internal static void Paint(Node3D parent, StreetMesh mesh, Transform3D alley, float start, float length)
    {
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shechen_eco.gdshader") };
        paint.SetShaderParameter("artwork", GD.Load<Texture2D>("res://textures/shechen/eco_wall.svg"));
        paint.SetShaderParameter("plaster", GD.Load<Texture2D>("res://textures/kt_plaster.jpg"));
        paint.SetShaderParameter("grain", mesh.Grain);
        using var panels = new SurfaceTool();
        panels.Begin(Mesh.PrimitiveType.Triangles);
        float pitch = (length-.48f)/4;
        for (int bay=0;bay<3;bay++)
        {
            float x = start+.24f+(1.5f+bay)*pitch;
            void Vertex(int u, int v)
            {
                panels.SetNormal(Vector3.Back);
                panels.SetUV(new((bay+.001f+.998f*u)/3, .001f+.998f*v));
                panels.AddVertex(new(x+3.4f*(u-.5f),1.46f+1.7f*(.5f-v),-1.989f));
            }
            Vertex(0,0); Vertex(1,0); Vertex(1,1);
            Vertex(0,0); Vertex(1,1); Vertex(0,1);
        }
        parent.AddChild(new MeshInstance3D
        {
            Name = "EnvironmentPaintings", Transform = alley, Mesh = panels.Commit(),
            MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = 65
        });
    }
}
