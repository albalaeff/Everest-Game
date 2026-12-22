# Run after import on the hosted runner, directly or from check-kathmandu-grade.gd.
extends SceneTree

func _initialize():
    quit(check_bank())

static func check_bank() -> int:
    # Read the game's own cut list so a misplaced offset is exercised at the mixer's rate.
    var table := FileAccess.get_file_as_string("res://src/Core/Sound/Takes.cs")
    var sets := RegEx.create_from_string(r"Set\(Sprite\.(\w+),([^\[]+)")
    var pair := RegEx.create_from_string(r"\(([\d.]+),\s*([\d.]+)\)")
    var loops := RegEx.create_from_string(r"new\(Sprite\.(\w+),\s*([\d.]+),\s*([\d.]+)\)")
    var rate := AudioServer.get_mix_rate()
    var steps := 0
    var count := 0
    for bank in ["steps", "air", "gear", "breath", "glacier", "camp"]:
        var cuts: Array[Vector2] = []
        for group in sets.search_all(table):
            if group.get_string(1).to_lower() == bank:
                for take in pair.search_all(group.get_string(2)):
                    cuts.append(Vector2(float(take.get_string(1)), float(take.get_string(2))))
        for cycle in loops.search_all(table):
            if cycle.get_string(1).to_lower() == bank:
                cuts.append(Vector2(float(cycle.get_string(2)), float(cycle.get_string(3))))
        # Both sets and loop stretches store start and duration in seconds.
        cuts.sort_custom(func(a: Vector2, b: Vector2): return a.x < b.x)
        var stream := load("res://sounds/%s.mp3" % bank) as AudioStreamMP3
        if not stream or stream.loop or cuts.is_empty():
            push_error("Missing cuts, missing file or unexpected loop in " + bank)
            return 1
        var playback := stream.instantiate_playback()
        var samples := PackedVector2Array()
        playback.start()
        while samples.size() < stream.get_length() * rate + 16384:
            var chunk := playback.mix_audio(1.0, 16384)
            samples.append_array(chunk)
            if chunk.size() < 16384:
                break
        playback.stop()
        var previous := 0
        for cut in cuts:
            var start := roundi(cut.x * rate)
            var end := roundi((cut.x + cut.y) * rate)
            if start < previous or end <= start or end > samples.size() or peak(samples, start, end) < 0.001:
                push_error("Missing or silent %s recording at %s" % [bank, cut])
                return 1
            if bank == "steps":
                # Check the lead-in before the first step, then the gaps between boots.
                var middle := (start + previous) >> 1
                var margin := roundi(0.01 * rate)
                if middle - margin < previous or middle + margin > start:
                    push_error("Missing silence before step at %s" % cut.x)
                    return 1
                var noise := peak(samples, middle - margin, middle + margin)
                if noise < 0 or noise > 0.003:
                    push_error("Noise between steps before %s" % cut.x)
                    return 1
                steps += 1
            previous = end
        count += cuts.size()
        print("Mountain audio ", bank, " cuts=", cuts.size(), " frames=", samples.size())
    if steps != 114 or count != 201:
        push_error("Incomplete mountain sound bank, steps=%d cuts=%d" % [steps, count])
        return 1
    print("MOUNTAIN AUDIO COMPLETE steps=", steps, " cuts=", count, " Hz=", rate)
    return 0

static func peak(samples: PackedVector2Array, first: int, last: int) -> float:
    var loudest := 0.0
    for i in range(first, last):
        var sample := absf(samples[i].x)
        if not is_finite(sample):
            return -1
        loudest = maxf(loudest, sample)
    return loudest
