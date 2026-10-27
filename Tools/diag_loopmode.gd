extends SceneTree

# Проверка loop_mode у клипов GLB + тест сигнала AnimationFinished.

var _finished := []

func _initialize():
    var paths = [
        "res://Objects/Models/Enemies/Bandits/bandit_gunner.glb",
        "res://Objects/Models/Enemies/Bandits/bandit_rifleman.glb",
        "res://Objects/Models/Enemies/Bandits/enemy_thug_mixamo.glb",
    ]
    for p in paths:
        print("=== ", p)
        var inst = load(p).instantiate()
        root.add_child(inst)
        await process_frame
        var ap = _find_anim(inst)
        for n in ap.get_animation_list():
            var a = ap.get_animation(n)
            print("  %-28s len=%.2f loop_mode=%d" % [n, a.length, a.loop_mode])
        # тест: играем первый попавшийся НЕ-циклический клип и ждём finished
        _finished.clear()
        ap.animation_finished.connect(func(nm): _finished.append(String(nm)))
        var test_clip := ""
        for n in ap.get_animation_list():
            if String(n).contains("hit"):
                test_clip = n
                break
        if test_clip != "":
            ap.play(test_clip)
            var waited := 0
            while _finished.is_empty() and waited < 600:
                await process_frame
                waited += 1
            print("  FINISH-TEST clip=%s finished=%s frames_waited=%d pos=%.2f playing=%s"
                % [test_clip, not _finished.is_empty(), waited,
                   ap.current_animation_position, ap.is_playing()])
        else:
            print("  FINISH-TEST skipped (no hit clip)")
        inst.free()
    quit()

func _find_anim(n: Node) -> AnimationPlayer:
    if n is AnimationPlayer:
        return n
    for c in n.get_children():
        var r = _find_anim(c)
        if r != null:
            return r
    return null
