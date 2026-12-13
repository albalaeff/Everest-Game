using System;

namespace Everest.Core.Climbers;

/// <summary>
/// A point or a way in a climber's space, in metres: <c>x</c> to their right, <c>y</c> up and
/// <c>z</c> behind them (#403). In doubles, as today's game works its figures out, so the port
/// makes the same skeleton and the same meshes to the last digits.
/// </summary>
public readonly record struct V3(double X, double Y, double Z)
{
    public static readonly V3 Zero = new(0, 0, 0);
    public static readonly V3 One = new(1, 1, 1);
    public static readonly V3 Up = new(0, 1, 0);

    public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static V3 operator -(V3 a) => new(-a.X, -a.Y, -a.Z);

    public static V3 operator *(V3 a, double scale) => new(a.X * scale, a.Y * scale, a.Z * scale);

    public static V3 operator *(double scale, V3 a) => new(a.X * scale, a.Y * scale, a.Z * scale);

    public static V3 operator /(V3 a, double scale) => new(a.X / scale, a.Y / scale, a.Z / scale);

    /// <summary>Each part times the other's: a scale each way.</summary>
    public V3 Times(V3 other) => new(X * other.X, Y * other.Y, Z * other.Z);

    public double this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        _ => Z,
    };

    /// <summary>This with one part changed: 0 its x, 1 its y, 2 its z.</summary>
    public V3 With(int axis, double value) => axis switch
    {
        0 => this with { X = value },
        1 => this with { Y = value },
        _ => this with { Z = value },
    };

    public double Dot(V3 other) => X * other.X + Y * other.Y + Z * other.Z;

    public V3 Cross(V3 other) => new(Y * other.Z - Z * other.Y, Z * other.X - X * other.Z, X * other.Y - Y * other.X);

    public double LengthSquared => X * X + Y * Y + Z * Z;

    public double Length => Math.Sqrt(LengthSquared);

    /// <summary>A length of one the same way; nought stays nought.</summary>
    public V3 Normalized()
    {
        // As three.js does it: times one over the length.
        var length = Length;
        return length == 0 ? this : this * (1 / length);
    }

    public double DistanceTo(V3 other) => (this - other).Length;

    /// <summary>The angle to another way, in radians.</summary>
    public double AngleTo(V3 other)
    {
        var lengths = Math.Sqrt(LengthSquared * other.LengthSquared);
        if (lengths == 0)
        {
            return Math.PI / 2;
        }
        return Math.Acos(Math.Clamp(Dot(other) / lengths, -1, 1));
    }

    public V3 Lerp(V3 other, double share) => this + (other - this) * share;

    public V3 Min(V3 other) => new(Math.Min(X, other.X), Math.Min(Y, other.Y), Math.Min(Z, other.Z));

    public V3 Max(V3 other) => new(Math.Max(X, other.X), Math.Max(Y, other.Y), Math.Max(Z, other.Z));

    /// <summary>This way turned by a turn of unit length.</summary>
    public V3 Rotated(Quat q)
    {
        var tx = 2 * (q.Y * Z - q.Z * Y);
        var ty = 2 * (q.Z * X - q.X * Z);
        var tz = 2 * (q.X * Y - q.Y * X);
        return new V3(
            X + q.W * tx + q.Y * tz - q.Z * ty,
            Y + q.W * ty + q.Z * tx - q.X * tz,
            Z + q.W * tz + q.X * ty - q.Y * tx);
    }

    /// <summary>This point moved by a matrix.</summary>
    public V3 Transformed(Affine m) => m.Point(this);
}

/// <summary>The order an Euler's three turns are made in: about x, then y, then z (three.js's
/// default), or y first (a head's and a camera's).</summary>
public enum EulerOrder
{
    Xyz,
    Yxz,
}

/// <summary>A turn, as a quaternion of unit length, made and combined as three.js makes and
/// combines them, so a pose works out here as it does in today's game.</summary>
public readonly record struct Quat(double X, double Y, double Z, double W)
{
    public static readonly Quat Identity = new(0, 0, 0, 1);

    /// <summary>The turn of an Euler's angles, in its order.</summary>
    public static Quat FromEuler(double x, double y, double z, EulerOrder order = EulerOrder.Xyz)
    {
        var (c1, c2, c3) = (Math.Cos(x / 2), Math.Cos(y / 2), Math.Cos(z / 2));
        var (s1, s2, s3) = (Math.Sin(x / 2), Math.Sin(y / 2), Math.Sin(z / 2));
        return order == EulerOrder.Xyz
            ? new Quat(
                s1 * c2 * c3 + c1 * s2 * s3,
                c1 * s2 * c3 - s1 * c2 * s3,
                c1 * c2 * s3 + s1 * s2 * c3,
                c1 * c2 * c3 - s1 * s2 * s3)
            : new Quat(
                s1 * c2 * c3 + c1 * s2 * s3,
                c1 * s2 * c3 - s1 * c2 * s3,
                c1 * c2 * s3 - s1 * s2 * c3,
                c1 * c2 * c3 + s1 * s2 * s3);
    }

    public static Quat FromAxisAngle(V3 axis, double angle)
    {
        var s = Math.Sin(angle / 2);
        return new Quat(axis.X * s, axis.Y * s, axis.Z * s, Math.Cos(angle / 2));
    }

    /// <summary>The turn that takes one way of unit length to another.</summary>
    public static Quat FromUnitVectors(V3 from, V3 to)
    {
        var r = from.Dot(to) + 1;
        if (r < 1e-8)
        {
            return Math.Abs(from.X) > Math.Abs(from.Z)
                ? new Quat(-from.Y, from.X, 0, 0).Normalized()
                : new Quat(0, -from.Z, from.Y, 0).Normalized();
        }
        return new Quat(from.Y * to.Z - from.Z * to.Y, from.Z * to.X - from.X * to.Z, from.X * to.Y - from.Y * to.X, r).Normalized();
    }

    /// <summary>The turn of a matrix's rotation, its columns the turned axes.</summary>
    public static Quat FromRotation(Affine m)
    {
        var (m11, m12, m13) = (m.Ax.X, m.Ay.X, m.Az.X);
        var (m21, m22, m23) = (m.Ax.Y, m.Ay.Y, m.Az.Y);
        var (m31, m32, m33) = (m.Ax.Z, m.Ay.Z, m.Az.Z);
        var trace = m11 + m22 + m33;
        if (trace > 0)
        {
            var s = 0.5 / Math.Sqrt(trace + 1.0);
            return new Quat((m32 - m23) * s, (m13 - m31) * s, (m21 - m12) * s, 0.25 / s);
        }
        if (m11 > m22 && m11 > m33)
        {
            var s = 2.0 * Math.Sqrt(1.0 + m11 - m22 - m33);
            return new Quat(0.25 * s, (m12 + m21) / s, (m13 + m31) / s, (m32 - m23) / s);
        }
        if (m22 > m33)
        {
            var s = 2.0 * Math.Sqrt(1.0 + m22 - m11 - m33);
            return new Quat((m12 + m21) / s, 0.25 * s, (m23 + m32) / s, (m13 - m31) / s);
        }
        var t = 2.0 * Math.Sqrt(1.0 + m33 - m11 - m22);
        return new Quat((m13 + m31) / t, (m23 + m32) / t, 0.25 * t, (m21 - m12) / t);
    }

    /// <summary>One turn after another: <paramref name="a"/> then, in its frame, <paramref name="b"/>.</summary>
    public static Quat operator *(Quat a, Quat b) => new(
        a.X * b.W + a.W * b.X + a.Y * b.Z - a.Z * b.Y,
        a.Y * b.W + a.W * b.Y + a.Z * b.X - a.X * b.Z,
        a.Z * b.W + a.W * b.Z + a.X * b.Y - a.Y * b.X,
        a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

    /// <summary>The turn back, of a turn of unit length.</summary>
    public Quat Inverse() => new(-X, -Y, -Z, W);

    public double Dot(Quat other) => X * other.X + Y * other.Y + Z * other.Z + W * other.W;

    public Quat Normalized()
    {
        var length = Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
        if (length == 0)
        {
            return Identity;
        }
        var inverse = 1 / length;
        return new Quat(X * inverse, Y * inverse, Z * inverse, W * inverse);
    }

    /// <summary>How far apart two turns are, in radians.</summary>
    public double AngleTo(Quat other) => 2 * Math.Acos(Math.Abs(Math.Clamp(Dot(other), -1, 1)));

    /// <summary>The share <paramref name="t"/> of the way from this turn to another, the short way
    /// round, as three.js goes.</summary>
    public Quat Slerp(Quat other, double t)
    {
        var (x, y, z, w) = (other.X, other.Y, other.Z, other.W);
        var dot = Dot(other);
        if (dot < 0)
        {
            (x, y, z, w) = (-x, -y, -z, -w);
            dot = -dot;
        }
        var s = 1 - t;
        if (dot < 0.9995)
        {
            var theta = Math.Acos(dot);
            var sin = Math.Sin(theta);
            s = Math.Sin(s * theta) / sin;
            var u = Math.Sin(t * theta) / sin;
            return new Quat(X * s + x * u, Y * s + y * u, Z * s + z * u, W * s + w * u);
        }
        return new Quat(X * s + x * t, Y * s + y * t, Z * s + z * t, W * s + w * t).Normalized();
    }
}

/// <summary>
/// A matrix that turns, scales and moves points, as three.js's <c>Matrix4</c> does for every
/// matrix a figure is made with: its three columns, where the axes go, and where the origin goes.
/// </summary>
public readonly record struct Affine(V3 Ax, V3 Ay, V3 Az, V3 Origin)
{
    public static readonly Affine Identity = new(new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1), V3.Zero);

    /// <summary>A place, a turn and a scale each way: scaled, then turned, then moved.</summary>
    public static Affine Compose(V3 place, Quat turn, V3 scale)
    {
        var (x, y, z, w) = (turn.X, turn.Y, turn.Z, turn.W);
        var (x2, y2, z2) = (x + x, y + y, z + z);
        var (xx, xy, xz) = (x * x2, x * y2, x * z2);
        var (yy, yz, zz) = (y * y2, y * z2, z * z2);
        var (wx, wy, wz) = (w * x2, w * y2, w * z2);
        return new Affine(
            new V3(1 - (yy + zz), xy + wz, xz - wy) * scale.X,
            new V3(xy - wz, 1 - (xx + zz), yz + wx) * scale.Y,
            new V3(xz + wy, yz - wx, 1 - (xx + yy)) * scale.Z,
            place);
    }

    public static Affine Rotation(Quat turn) => Compose(V3.Zero, turn, V3.One);

    public static Affine Translation(double x, double y, double z) => Identity with { Origin = new V3(x, y, z) };

    public static Affine Scale(double x, double y, double z) => new(new V3(x, 0, 0), new V3(0, y, 0), new V3(0, 0, z), V3.Zero);

    public static Affine RotationX(double angle)
    {
        var (c, s) = (Math.Cos(angle), Math.Sin(angle));
        return new Affine(new V3(1, 0, 0), new V3(0, c, s), new V3(0, -s, c), V3.Zero);
    }

    public static Affine RotationY(double angle)
    {
        var (c, s) = (Math.Cos(angle), Math.Sin(angle));
        return new Affine(new V3(c, 0, -s), new V3(0, 1, 0), new V3(s, 0, c), V3.Zero);
    }

    /// <summary>A turn whose columns are the three ways given.</summary>
    public static Affine Basis(V3 x, V3 y, V3 z) => new(x, y, z, V3.Zero);

    /// <summary>This after <paramref name="other"/>: a point goes through the other first.</summary>
    public static Affine operator *(Affine m, Affine other) => new(
        m.Direction(other.Ax),
        m.Direction(other.Ay),
        m.Direction(other.Az),
        m.Point(other.Origin));

    /// <summary>A point moved by the matrix.</summary>
    public V3 Point(V3 p) => Ax * p.X + Ay * p.Y + Az * p.Z + Origin;

    /// <summary>A way turned and scaled by the matrix, not moved.</summary>
    public V3 Direction(V3 v) => Ax * v.X + Ay * v.Y + Az * v.Z;

    /// <summary>A way turned by the matrix and made a length of one again.</summary>
    public V3 TurnedWay(V3 v) => Direction(v).Normalized();

    /// <summary>The matrix that undoes this one.</summary>
    public Affine Inverse()
    {
        var determinant = Ax.Dot(Ay.Cross(Az));
        if (determinant == 0)
        {
            return new Affine(V3.Zero, V3.Zero, V3.Zero, V3.Zero);
        }
        // The rows of the inverse of the 3 × 3 part are the columns' cross products.
        var r0 = Ay.Cross(Az) / determinant;
        var r1 = Az.Cross(Ax) / determinant;
        var r2 = Ax.Cross(Ay) / determinant;
        var ax = new V3(r0.X, r1.X, r2.X);
        var ay = new V3(r0.Y, r1.Y, r2.Y);
        var az = new V3(r0.Z, r1.Z, r2.Z);
        var inverse = new Affine(ax, ay, az, V3.Zero);
        return inverse with { Origin = -inverse.Direction(Origin) };
    }

    /// <summary>The 3 × 3 part's rows as its columns, the place left at nought: a turn's undoing.</summary>
    public Affine Transposed() => new(new V3(Ax.X, Ay.X, Az.X), new V3(Ax.Y, Ay.Y, Az.Y), new V3(Ax.Z, Ay.Z, Az.Z), V3.Zero);

    /// <summary>Whether the matrix turns a shape inside out, as a mirror does.</summary>
    public bool Mirrors => Ax.Dot(Ay.Cross(Az)) < 0;
}
