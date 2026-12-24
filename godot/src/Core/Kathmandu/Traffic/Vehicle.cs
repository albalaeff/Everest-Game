using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>What a driver waits for, for the watchdog and the overlay.</summary>
internal enum Cause { None, Queue, Line, Officer, Zones, Turn, Exit, Passer, Thing, Kerb, Squeeze }

/// <summary>One vehicle and its driver: where it is, where it's going and what it does next. The front axle keeps to a
/// street's offset or a junction's track. The rear one is towed.</summary>
internal sealed partial class Vehicle(int index, Machine machine, Driver driver)
{
    internal readonly int Index = index;
    internal readonly Machine Machine = machine;
    internal readonly Driver Driver = driver;
    internal bool Active;

    /// <summary>The street it is on, or comes from while it crosses a junction.</summary>
    internal Way Way = null!;
    internal List<Way> Route = [];
    internal int Leg;
    /// <summary>The station on the last street of the route where it pulls over.</summary>
    internal float Goal;
    internal Way? Next => Leg + 1 < Route.Count ? Route[Leg + 1] : null;
    internal Pass? Pass;
    /// <summary>On its track through a junction. <see cref="S"/> is then measured along that.</summary>
    internal bool Crossing;

    /// <summary>The front axle's station and offset, the offset it is steering to, and how fast it moves over.</summary>
    internal float S, Left, Line, Drift;
    internal float Speed, Push;
    /// <summary>What is left of the offset it entered the junction with, beside its track's.</summary>
    private float _ease;
    internal Vector2 Front, Rear, Velocity;
    internal Footprint Box;

    /// <summary>Seconds still to stand at the kerb, letting people out or waiting for a fare.</summary>
    internal float Dwell;
    /// <summary>Seconds stood still for something, metres left to back, and seconds to let others go first.</summary>
    internal float Waited, Backing, Yield;
    /// <summary>Seconds a driver who has backed for somebody leaves them the room.</summary>
    internal float Stay;
    internal Cause Cause;
    internal Vehicle? Blocker;
    /// <summary>How often it was held back at the last moment, so as not to touch something.</summary>
    internal int Checked;
    internal float Seen, HornAfter;

    internal Vector2 Heading => Box.Along;
    internal float Nose => Machine.Nose;

    internal void Put(Way way, float s, float left, float speed)
    {
        (Way, S, Left, Line, Drift, Speed, Push) = (way, s, left, left, 0, speed, 0);
        (Crossing, Pass, Dwell, Waited, Backing, Yield, Stay, Cause, Blocker, _ease) = (false, null, 0, 0, 0, 0, 0, Cause.None, null, 0);
        (Shy, _backed) = (0, -100);
        Front = way.At(s, left);
        Rear = way.At(s - Machine.Wheelbase, left);
        Box = Footprint.Of(Machine, Front, Rear);
        Velocity = way.Along * speed;
        Active = true;
    }

    /// <summary>One tick further, unless something would be touched.</summary>
    internal void Move(CityTraffic city, float dt)
    {
        if (Backing > 0)
        {
            Reverse(city, dt);
            return;
        }
        Speed = Math.Max(0, Speed + Push * dt);
        if (Speed < .02f && Push <= 0)
        {
            Speed = Drift = 0;
            Velocity = default;
            return;
        }
        float gone = Speed * dt;
        if (Crossing)
        {
            _ease *= MathF.Exp(-gone / 2.2f);
            if (!Try(city, gone, 0)) Hold();
            else if (S >= Pass!.Track.Length) Leave();
        }
        else
        {
            Drift = Slew(Left, Drift, Speed, dt);
            if (!Try(city, gone, Drift * dt) && !Try(city, gone, 0)) Hold();
            else if (S >= Way.End && Pass != null) Enter();
        }
    }

    // How fast it moves over to its line, no faster than the wheels can be turned for.
    private float Slew(float left, float drift, float speed, float dt)
    {
        float most = Math.Min(Machine.Bike ? 1.7f : 1.15f, speed * Sharp);
        // At a crawl the wheel is turned sooner and further.
        float wish = Math.Clamp((Line - left) * (1.7f + 1.8f * Math.Clamp((4 - speed) / 2.5f, 0, 1)), -most, most);
        return Math.Clamp(drift + Math.Clamp(wish - drift, -3.4f * dt, 3.4f * dt), -most, most);
    }

    /// <summary>How far it can move over for each metre forward.</summary>
    internal float Sharp => Turning(Speed);
    private float Turning(float speed)
    {
        float fast = Math.Clamp((speed - 2.5f) / 2, 0, 1);
        return Machine.Bike ? .62f - .22f * fast : Machine.Rank == Rank.Heavy ? .34f - .14f * fast : .5f - .23f * fast;
    }

    // Stopped short of a touch, and of whom.
    private bool _squeezed;
    private Vehicle? _touched;

    private void Hold()
    {
        Speed = Drift = Push = 0;
        Velocity = default;
        _squeezed = true;
        Checked++;
    }

    // The front axle at a station of the street, or of the track, and off to the left there.
    private Vector2 Axle(float s, float left)
    {
        if (!Crossing)
        {
            if (Pass == null || s <= Way.End) return Way.At(s, left);
            (s, left) = (s - Way.End, left - Pass.In);
        }
        var (track, to) = (Pass!.Track, Pass.Turn.To);
        var along = s < track.Length ? track.Way(s) : to.Along;
        return (s < track.Length ? track.At(s) : to.At(to.Start + s - track.Length, Pass.Out)) + new Vector2(along.Y, -along.X) * left;
    }

    private bool Try(CityTraffic city, float gone, float across)
    {
        float s = S + gone, left = Left + across;
        var front = Axle(s, Crossing ? _ease : left);
        var rear = front + Vector2.Normalize(Rear - front) * Machine.Wheelbase;
        var box = Footprint.Of(Machine, front, rear);
        if (city.Touching(this, box) is { } other)
        {
            _touched = other.Vehicle;
            return false;
        }
        Velocity = (front - Front) / CityTraffic.Tick;
        (S, Left, Front, Rear, Box) = (s, left, front, rear, box);
        return true;
    }

    private float _patience;

    /// <summary>Step back this far, as soon as there is room.</summary>
    internal void Reverse(float metres)
    {
        // It had the room and got caught all the same, or it has been back here before: wider this time.
        if (Cause == Cause.Thing && (Short < .2f || MathF.Abs(S - _backed) < 3)) Shy = Math.Min(1.4f, Shy + .35f);
        (Backing, _patience, Stay, _backed) = (metres, 4, 5, S);
    }

    // Where it last had to step back.
    private float _backed = -100;

    private void Reverse(CityTraffic city, float dt)
    {
        Speed = 0;
        float gone = Math.Min(Backing, .9f * dt);
        var back = -Box.Along * gone;
        var box = Box with { Middle = Box.Middle + back };
        var (_, left) = Way.Local(Front + back);
        bool astray = left < Way.Low(Machine) - .5f && left < Left || left > Way.High(Machine) + .1f && left > Left;
        if (Crossing || astray || S - Machine.Wheelbase - Machine.Tail < Way.Start)
        {
            Backing = 0;
            return;
        }
        if (city.Touching(this, box) != null)
        {
            // Whoever is behind may be backing as well.
            if ((_patience -= dt) < 0) Backing = 0;
            return;
        }
        Backing -= gone;
        Front += back;
        Rear += back;
        Box = box;
        (S, Left) = Way.Local(Front);
        Velocity = back / dt;
    }

    private void Enter()
    {
        Crossing = true;
        _ease = Left - Pass!.In;
        S -= Way.End;
        Drift = 0;
    }

    private void Leave()
    {
        var pass = Pass!;
        Way.Riders.Remove(this);
        S = pass.Turn.To.Start + S - pass.Track.Length;
        Way = pass.Turn.To;
        Way.Riders.Add(this);
        Leg++;
        Left = pass.Out + _ease;
        Line = pass.Out;
        Crossing = false;
        _served = _backed = -100;
        // The pass stays with the junction until the tail is out of it.
        Pass = null;
        _leaving = pass;
    }

    private Pass? _leaving;
    /// <summary>On the next street, its tail still in the junction.</summary>
    internal bool Leaving => _leaving != null;

    /// <summary>Let go of the squares behind the tail.</summary>
    internal void Free()
    {
        if (Crossing) Pass!.Zones.Free((int)((S + Nose) / Track.Step) - 1);
        else if (_leaving is { } pass)
        {
            float s = pass.Track.Length + S - Way.Start;
            pass.Zones.Free((int)((s + Nose) / Track.Step) - 1);
            if (pass.Zones.Empty) _leaving = null;
        }
    }

    /// <summary>Give up everything it holds, before it is taken off the streets.</summary>
    internal void Drop()
    {
        Pass?.Zones.Free(int.MaxValue);
        _leaving?.Zones.Free(int.MaxValue);
        Pass = _leaving = null;
        Crossing = false;
    }

    /// <summary>Hand back a pass it hasn't used yet, and let the others go first.</summary>
    internal bool Waive(float seconds)
    {
        Yield = Math.Max(Yield, seconds);
        if (Pass == null || Crossing) return false;
        Pass.Zones.Free(int.MaxValue);
        Pass = null;
        return true;
    }
}
