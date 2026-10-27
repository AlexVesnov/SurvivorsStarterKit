extends SceneTree

# Минимальная проверка: варьируются ли значения треков у клипов бега.

func _initialize():
    var checks = [
        ["res://Objects/Models/Enemies/Bandits/bandit_gunner.glb",
            ["pistol_run_6m", "pistol_run_backward_6m"]],
        ["res://Objects/Models/Enemies/Bandits/bandit_rifleman.glb",
            ["rifle_run_5m", "rifle_run_backward_6m"]],
    ]
    for c in checks:
        var p: String = c[0]
        print("=== ", p)
        var inst = load(p).instantiate()
        root.add_child(inst)
        await process_frame
        var ap = _find_anim(inst)
        for clip in c[1]:
            if not ap.has_animation(clip):
                print("  %-26s MISSING" % clip)
                continue
            var a = ap.get_animation(clip)
            var varied := 0
            for t in range(a.get_track_count()):
                var v0 = a.track_interpolate(t, 0.0)
                var v1 = a.track_interpolate(t, a.length)
                if v0 != v1:
                    varied += 1
            print("  %-26s len=%.2f tracks=%d varied=%d"
                % [clip, a.length, a.get_track_count(), varied])
        inst.free()
    quit()

func _find_anim(n: Node) -> AnimationPlayer:
    if n is AnimationPlayer:
        return n
    for ch in n.get_children():
        var r = _find_anim(ch)
        if r != null:
            return r
    return null
