extends SceneTree

# Headless-диагностика префабов врагов: инстанцируем, двигаем вручную
# (Player нет — Enemy._PhysicsProcess early-return'ится), смотрим, какой
# клип реально играет AnimationPlayer и крутится ли позиция воспроизведения.

func _initialize():
    var paths = [
        "res://Prefabs/Enemies/enemy_gunner.tscn",
        "res://Prefabs/Enemies/enemy_rifleman.tscn",
        "res://Prefabs/Enemies/enemy_minion.tscn",
    ]
    for p in paths:
        await _diag_one(p)
    quit()

func _diag_one(p: String):
    print("=== ", p)
    var ps = load(p)
    if ps == null:
        print("  LOAD FAILED")
        return
    var inst = ps.instantiate()
    root.add_child(inst)
    await process_frame
    await process_frame

    var visual = inst.get_node_or_null("Visual")
    if visual == null:
        print("  NO Visual")
        inst.free()
        return

    # export-поля контроллера (через get — приватные недоступны)
    print("  RunForwardClip=%s" % visual.get("RunForwardClip"))
    print("  RunBackwardClip=%s" % visual.get("RunBackwardClip"))
    print("  StrafeLeftClip=%s" % visual.get("StrafeLeftClip"))
    print("  StrafeRightClip=%s" % visual.get("StrafeRightClip"))
    print("  HitStayClip=%s" % visual.get("HitStayClip"))
    print("  HitMoveClip=%s" % visual.get("HitMoveClip"))
    print("  HasAnimations=%s" % visual.get("HasAnimations"))

    var aps = []
    _collect_anim(visual, aps)
    print("  AnimationPlayers under Visual: %d" % aps.size())
    for ap in aps:
        print("    AP=%s anims=%s" % [ap.name, ap.get_animation_list()])

    # --- стоя: пару кадров, смотрим, что играет
    await process_frame
    _sample("idle", aps)

    # --- движение вперёд (−Z в локальной системе)
    for i in 40:
        inst.global_position += Vector3(0, 0, -0.1)
        await process_frame
    _sample("forward -Z", aps)

    # --- движение вбок (+X = стрейф вправо)
    for i in 40:
        inst.global_position += Vector3(0.1, 0, 0)
        await process_frame
    _sample("strafe +X", aps)

    # --- PlayHit (one-shot)
    if visual.get("HasAnimations"):
        visual.call("PlayHit")
        await process_frame
        await process_frame
        _sample("after PlayHit", aps)
        # дать one-shot доиграть/сброситься
        for i in 120:
            await process_frame
        _sample("after hit settle", aps)

    inst.free()

func _collect_anim(n: Node, out: Array):
    if n is AnimationPlayer:
        out.append(n)
    for c in n.get_children():
        _collect_anim(c, out)

func _sample(tag: String, aps: Array):
    for ap in aps:
        print("    [%s] AP=%s cur='%s' assigned='%s' playing=%s pos=%.2f" % [
            tag, ap.name, ap.current_animation, ap.assigned_animation,
            ap.is_playing(), ap.current_animation_position,
        ])
