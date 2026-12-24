using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private async void SurveyStreets()
    {
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var space = GetWorld3D().DirectSpaceState;
        var text = new StringBuilder();
        using var shape = new BoxShape3D { Size = new(.24f, 2.2f, .9f) };
        foreach (var (r, n) in Streets.Roads.Select((r, n) => (r, n)))
        {
            var side = Vector3.Up.Cross(r.Dir);
            float yaw = Mathf.Atan2(r.Dir.X, r.Dir.Z);
            text.Append(CultureInfo.InvariantCulture, $"# {n} {r.A.X:F0},{r.A.Z:F0} {r.B.X:F0},{r.B.Z:F0} {r.Width}\n");
            for (float s = 0; s <= r.Length; s += 1)
            {
                text.Append(CultureInfo.InvariantCulture, $"{s,4:F0} ");
                for (float d = -r.Width / 2 - 2.5f; d <= r.Width / 2 + 2.5f; d += .25f)
                {
                    var p = r.A + r.Dir * s + side * d;
                    p.Y = _valley.Grade.Height(p) + 1.35f;
                    using var query = new PhysicsShapeQueryParameters3D { Shape = shape, CollisionMask = 1 | 4 | 8, Transform = new(new Basis(Vector3.Up, yaw), p) };
                    var hits = space.IntersectShape(query, 4);
                    char c = '.';
                    foreach (var hit in hits)
                    {
                        var body = hit["collider"].As<CollisionObject3D>();
                        if (body is AnimatableBody3D) continue;
                        c = (body.CollisionLayer & 8) != 0 ? 'v' : (body.CollisionLayer & 4) != 0 ? 'o' : '#';
                    }
                    text.Append(c);
                }
                text.Append('\n');
            }
        }
        System.IO.File.WriteAllText(OS.GetEnvironment("EVEREST_KTM_SURVEY"), text.ToString());
        GD.Print("SURVEY done");
        GetTree().Quit();
    }
}
