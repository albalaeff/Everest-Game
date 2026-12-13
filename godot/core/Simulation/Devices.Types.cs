namespace Everest.Simulation;

// The devices' types that other parts of the game meet them by, ported ahead of the rule (#399):
// the ground they're carried on. The piece that ports `devices.ts` adds the rest here (their
// numbers, calls and views), and the rule in Devices.cs.

/// <summary>A climber as the devices need to know them: dead, hanging on their rope in a crevasse
/// or under a lip, and how high they are, in metres.</summary>
public sealed record DeviceGroundClimber(bool Dead, bool Hanging, double Altitude);

/// <summary>Where the devices are: a climber who hangs on their rope in a crevasse or under a lip
/// has ice between their radio and Base Camp, and no sky over their tracker. The slope
/// physics.</summary>
public interface IDeviceGround
{
    DeviceGroundClimber Climber(string id);
}

/// <summary>The devices' numbers, from the knowledge base, in the mountain's seconds.</summary>
/// <param name="Interval">How long a tracker that's tracking waits between two points.</param>
/// <param name="Life">How long its full battery lasts tracking.</param>
/// <param name="Delivery">How long a message takes to leave once the tracker sees the sky.</param>
/// <param name="Answer">How long a weather forecast takes to come back to a tracker once its
/// request has left (#272).</param>
public sealed record DeviceNumbers(double Interval, double Life, double Delivery, double Answer);

/// <summary>Who carries the devices as a scenario starts: every climber, each tracker charged and off.</summary>
public sealed record DeviceStart(IReadOnlyList<string> Climbers);

/// <summary>A call on the radio: the step it was made on, the mountain's time of day in seconds, who
/// called on which channel with which ready phrase, and whether it got out.</summary>
public sealed record RadioCall(int Step, double At, string Climber, RadioChannel Channel, string Phrase, bool Heard);

/// <summary>A climber's radio as the page shows it: whether a call would get out from where they are.</summary>
public sealed record RadioView(bool Contact);

/// <summary>A tracker's SOS: none raised, on its way out, or sent.</summary>
public enum SosState
{
    None,
    Sending,
    Sent,
}

/// <summary>The last weather forecast that came back to a tracker (#272): the mountain's seconds
/// since the first day's midnight it was issued at, for the altitude the tracker was at then, and
/// the time of day it came back at.</summary>
public sealed record ArrivedForecast(double Issued, double Altitude, double At);

/// <summary>A tracker's weather forecast (#272): whether a request is leaving it, whether one has
/// left and its forecast is on its way back, and the last forecast that came, if any.</summary>
public sealed record TrackerWeather(bool Asking, bool Coming, ArrivedForecast? Arrived);

/// <summary>A climber's tracker as the page shows it: whether it's tracking, its charge as a share,
/// the points it has sent and the time of day of the last, the check-ins sent and the messages
/// still leaving, its SOS, whether it sees the sky, and its weather forecast (#272).</summary>
public sealed record TrackerView(
    bool Tracking,
    double Charge,
    int Points,
    double? Last,
    int CheckIns,
    int Sending,
    SosState Sos,
    bool Sky,
    TrackerWeather Weather);

/// <summary>A climber's hand as the picture shows it (#271): the device in it, if any; the one that
/// was in it before, which is on its way back while this one comes out, or the hand comes down; the
/// seconds of play since it was taken out or put away; and the seconds since they last spoke on the
/// radio, if they have. A device is never <see cref="HandDevice.None"/> here: none is null.</summary>
public sealed record HandView(HandDevice? Device, HandDevice? Was, double Seconds, double? Spoke);
