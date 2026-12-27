# Record only Godot's master output from the isolated, real-time grade check.
# No audio input, desktop capture or private saves. Only PR artifacts carry WAVs.
extends RefCounted

var tap := AudioEffectRecord.new()
var slot: int
var boots: Array[AudioStreamPlayer] = []
var previous := {}
var takes := {}
var last: AudioStream
var steps := 0

func start(city: Node):
    slot = AudioServer.get_bus_effect_count(0)
    AudioServer.add_bus_effect(0, tap)
    for i in 3:
        var shoe := city.get_node("Footstep%d" % i) as AudioStreamPlayer
        boots.append(shoe)
    for name in ["Car_cab0", "Car_motor3", "Car_rolling", "Car_wetRoad", "StreetAmbience", "RiverAmbience",
            "MarketAmbience", "InteriorAmbience", "PickupAmbience", "RainAmbience"]:
        var loop := city.get_node(name).get("stream") as AudioStreamOggVorbis
        if not loop or not loop.loop or loop.get_length() < 1:
            push_error("Missing or short recorded loop " + name)

func sample_steps():
    for voice in boots:
        if not voice.stream or previous.get(voice) == voice.stream:
            continue
        previous[voice] = voice.stream
        if last == voice.stream:
            push_error("Same recording twice in succession")
        last = voice.stream
        takes[last.resource_path] = true
        steps += 1

func begin():
    # The grade check includes other walks between the recorded sections.
    # Ignore their clips when we check for stray footsteps in the car.
    for voice in boots:
        previous[voice] = voice.stream
    last = null
    tap.set_recording_active(true)

func finish(label: String):
    tap.set_recording_active(false)
    var wav := tap.get_recording()
    if not wav or wav.get_length() < 1:
        push_error("No game mix captured for " + label)
        return
    var pcm := wav.data
    if wav.format != AudioStreamWAV.FORMAT_16_BITS or not wav.stereo or pcm.is_empty() or pcm.size() % 4 != 0:
        push_error("Expected complete stereo 16-bit game audio in " + label)
        return
    var left_peak := 0
    var right_peak := 0
    var left_power := 0.0
    var right_power := 0.0
    for i in range(0, pcm.size(), 4):
        var left := pcm.decode_s16(i)
        var right := pcm.decode_s16(i + 2)
        left_peak = maxi(left_peak, absi(left))
        right_peak = maxi(right_peak, absi(right))
        left_power += float(left) * left
        right_power += float(right) * right
    var rms := sqrt((left_power + right_power) * 2 / pcm.size()) / 32768
    var left_rms := sqrt(left_power * 4 / pcm.size()) / 32768
    var right_rms := sqrt(right_power * 4 / pcm.size()) / 32768
    print("KTM audio ", label, " seconds=", wav.get_length(), " peak=", maxi(left_peak, right_peak) / 32768.0,
        " rms_db=", linear_to_db(rms), " steps=", steps, " unique=", takes.size())
    print("KTM stereo ", label, " left_peak=", left_peak / 32768.0, " right_peak=", right_peak / 32768.0,
        " left_rms_db=", linear_to_db(left_rms), " right_rms_db=", linear_to_db(right_rms))
    if maxi(left_peak, right_peak) >= 32767 or minf(left_rms, right_rms) < .0005:
        push_error("Clipping or a silent game audio channel in " + label)
    if label == "walk" and (steps < 6 or steps > 12 or takes.size() < 4):
        push_error("Footsteps did not follow the eight-metre walk")
    if OS.get_environment("GITHUB_EVENT_NAME") == "pull_request":
        var folder := ProjectSettings.globalize_path("res://build/windows/Review")
        if DirAccess.make_dir_recursive_absolute(folder) != OK or wav.save_to_wav(folder + "/" + label + ".wav") != OK:
            push_error("Cannot save the PR listening sample")

func stop():
    AudioServer.remove_bus_effect(0, slot)
