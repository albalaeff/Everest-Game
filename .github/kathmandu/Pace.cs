using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Everest.Core.Kathmandu;

namespace Everest.Kathmandu;

public partial class City
{
    // How long a frame takes at a few places, and what of it the people are. Swapped in for City.Check.cs by pace.yml.
    private async void CheckCity()
    {
        if (!_checking) return;
        void Stand(Vector3 p, float yaw)
        {
            _feet.Velocity = Vector3.Zero;
            _feet.Position = p + Vector3.Up * (_valley.Grade.Height(p) + .08f);
            _feet.ResetPhysicsInterpolation();
            _yaw = yaw;
            _pitch = -.045f;
        }
        async Task Drawn(int n) { for (int i = 0; i < n; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
        string Memory()
        {
            var m = OS.GetMemoryInfo();
            return $"memory {(long)m["physical"] >> 20} MB, available {(long)m["available"] >> 20}, free {(long)m["free"] >> 20}, engine {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576:F0}, video {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:F0}, textures {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576:F0}, managed {GC.GetTotalMemory(false) >> 20}, process {System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 >> 20}, working set {System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 >> 20}";
        }
        Shader Cut(bool vertex)
        {
            var code = GD.Load<Shader>("res://shaders/crowd.gdshader").Code;
            int v = code.IndexOf("void vertex()", StringComparison.Ordinal), f = code.IndexOf("void fragment()", StringComparison.Ordinal);
            if (vertex)
            {
                int end = code.IndexOf("\nfloat hash(", v, StringComparison.Ordinal);
                code = code[..v] + "void vertex() { v_kind = vec3(3., 0., INSTANCE_CUSTOM.w); v_dye = vec3(.5); v_skin = vec3(1.); v_tint = vec4(1.); v_rest = VERTEX; v_sky = 1.; }\n" + code[end..];
            }
            else code = code[..f] + "void fragment() { ALBEDO = v_dye * .5 + v_skin * .1; ROUGHNESS = .8; }\n";
            return new Shader { Code = code };
        }
        try
        {
            GD.Print("PACE " + RenderingServer.GetVideoAdapterName() + ", " + OS.GetProcessorName() + " x" + OS.GetProcessorCount() + ", " + Memory());
            int n = 5;
            Shader? flat = null, still = null;
            foreach (var place in OS.GetEnvironment("EVEREST_PACE").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = place.Split(',');
                float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
                Stand(Streets.P(F(1), F(2)), F(3));
                await Drawn(5);
                var people = FindChildren("People*", "MultiMeshInstance3D", true, false).OfType<MultiMeshInstance3D>().ToArray();
                var skinned = FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Skin is not null).ToArray();
                GD.Print($"PACE {p[0]} at {_camera.GlobalPosition}, {people.Count(q => q.Visible)} batches of {people.Where(q => q.Visible).Sum(q => q.Multimesh.VisibleInstanceCount)} people, {skinned.Count(q => q.IsVisibleInTree())} of {skinned.Length} skinned, {Memory()}");
                var troupe = GetType().GetField("_troupe", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(this);
                var staged = troupe?.GetType().GetProperty("Staged", BindingFlags.NonPublic | BindingFlags.Instance);
                int Bucket(MultiMeshInstance3D q) => q.Name.ToString()[^1] - '0';
                foreach (string without in new[] { "all", "people", "skinned", "traveller", "casters", "level0", "level1", "level2", "contacts", "fragment", "vertex", "hands", "all" })
                {
                    if (people.Length == 0 && without is not ("all" or "skinned" or "traveller")) continue;
                    var off = new List<VisualInstance3D>();
                    var own = new Dictionary<MultiMeshInstance3D, Material>();
                    if (without == "people") off.AddRange(people);
                    if (without == "skinned") off.AddRange(skinned.Where(m => !m.GetPath().ToString().Contains("Traveller")));
                    if (without == "traveller") off.AddRange(skinned.Where(m => m.GetPath().ToString().Contains("Traveller")));
                    if (without == "casters") off.AddRange(people.Where(q => q.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly));
                    if (without.StartsWith("level", StringComparison.Ordinal)) off.AddRange(people.Where(q => q.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly && Bucket(q) == without[^1] - '0'));
                    if (without == "contacts") off.AddRange(people.Where(q => q.Name.ToString().Contains("Contact")));
                    if (without is "fragment" or "vertex")
                    {
                        var shader = without == "vertex" ? still ??= Cut(true) : flat ??= Cut(false);
                        foreach (var q in people.Where(q => q.Visible && q.MaterialOverride is ShaderMaterial))
                        {
                            own[q] = q.MaterialOverride;
                            var copy = (ShaderMaterial)q.MaterialOverride.Duplicate();
                            copy.Shader = shader;
                            q.MaterialOverride = copy;
                        }
                    }
                    if (without == "hands") staged?.SetValue(troupe, true);
                    foreach (var node in off) node.Layers = 0;
                    await Drawn(without is "fragment" or "vertex" ? 3 : 2);
                    double physics = 0; ulong t = Time.GetTicksUsec();
                    for (int i = 0; i < n; i++)
                    {
                        await Drawn(1);
                        physics += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess);
                    }
                    double ms = (Time.GetTicksUsec() - t) / 1000d / n;
                    foreach (var node in off) node.Layers = 1;
                    foreach (var (q, material) in own) q.MaterialOverride = material;
                    if (without == "hands") staged?.SetValue(troupe, false);
                    GD.Print($"PACE {p[0]} {(without == "all" ? "all" : "without " + without)}: {ms:F0} ms, physics {physics / n * 1000:F1} | {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} calls, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} triangles");
                }
            }
            GD.Print("PACE done, " + Memory());
        }
        catch (Exception e) { GD.PrintErr("PACE " + e); }
        GetTree().Quit();
    }
}
