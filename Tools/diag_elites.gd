extends SceneTree

# Диагностика префабов элит и мини-боссов (28.10): грузим, проверяем
# статы, клипы, кости хвата, рост модели. Запуск:
# Godot_console.exe --headless --path . -s Tools/diag_elites.gd

func _initialize():
    var paths = [
        "res://Prefabs/Enemies/elite_executioner.tscn",
        "res://Prefabs/Enemies/elite_heavy.tscn",
        "res://Prefabs/Enemies/elite_crusher.tscn",
        "res://Prefabs/Enemies/elite_sergeant.tscn",
        "res://Prefabs/Enemies/elite_drone.tscn",
        "res://Prefabs/Enemies/mini_bastion.tscn",
        "res://Prefabs/Enemies/mini_boss_lord.tscn",
        "res://Prefabs/Enemies/mini_siege.tscn",
        "res://Prefabs/Enemies/mini_twin_strike.tscn",
        "res://Prefabs/Enemies/mini_twin_blaze.tscn",
    ]
    var fails := 0
    for p in paths:
        if not await _diag_one(p):
            fails += 1
    print("DIAG ELITES DONE fails=", fails)
    quit(1 if fails > 0 else 0)

func _diag_one(p: String) -> bool:
    print("=== ", p)
    var ps = load(p)
    if ps == null:
        print("  LOAD FAILED")
        return false
    var inst = ps.instantiate()
    root.add_child(inst)
    await process_frame
    await process_frame
    var ok := true

    print("  Class=%s LP=%s LP/lvl=%s Dmg=%s Speed=%s XP=%s Gold=%s Chest=%s" % [
        inst.get("Class"), inst.get("Lifepoints"), inst.get("HpPerPlayerLevel"),
        inst.get("Damages"), inst.get("MovementSpeed"),
        inst.get("Experience"), inst.get("GoldCoins"), inst.get("ChestChance")])
    if inst.get("Lifepoints") == null:
        print("  WARN: экспорты null — устаревшая DLL (сборка владельца F5)")
    if inst.get("Class") == null or int(inst.get("Class")) < 20:
        print("  FAIL: Class не задан или < 20")
        ok = false

    var visual = inst.get_node_or_null("Visual")
    if visual == null:
        print("  NO Visual")
        inst.free()
        return false

    # Рост модели: мир Y головной кости (AABB скиннутого меша врёт).
    var h := _head_height(visual)
    print("  headY~%.2f m (visual scale %s)" % [h, visual.scale])

    var aps = []
    _collect_anim(visual, aps)
    if aps.is_empty():
        print("  no AnimationPlayer (процедурный: дрон — ок)")
    for ap in aps:
        var names: Array = ap.get_animation_list()
        print("    AP anims=%s" % [names])
        # Explicit-клипы контроллера должны существовать в GLB.
        for prop in ["RunForwardClip", "RunBackwardClip", "StrafeLeftClip",
                     "StrafeRightClip", "IdleClip", "HitStayClip", "HitMoveClip"]:
            var want = visual.get(prop)
            if want != null and String(want) != "" and not ap.has_animation(want):
                print("  FAIL: клип %s='%s' нет в GLB" % [prop, want])
                ok = false

    var fol = visual.get_node_or_null("BoneFollower3D")
    if fol:
        var skel = _find_skel(visual)
        var bone = fol.get("bone_name")
        var found = skel != null and skel.find_bone(bone) != -1
        var prop = fol.get_node_or_null(fol.get("prop_path"))
        print("  follower bone='%s' found=%s prop=%s" % [bone, found, prop != null])
        if not found or prop == null:
            ok = false

    await process_frame
    _sample("idle", aps)
    for i in 30:
        inst.global_position += Vector3(0, 0, -0.1)
        await process_frame
    _sample("move -Z", aps)
    inst.free()
    return ok

func _head_height(n: Node) -> float:
    var skel: Skeleton3D = _find_skel(n)
    if skel == null:
        return 0.0
    var idx: int = skel.find_bone("mixamorig_Head")
    if idx == -1:
        idx = skel.find_bone("mixamorig:Head")
    if idx == -1:
        return 0.0
    return (skel.global_transform * skel.get_bone_global_pose(idx)).origin.y

func _find_skel(n: Node):
    if n is Skeleton3D:
        return n
    for c in n.get_children():
        var r = _find_skel(c)
        if r:
            return r
    return null

func _collect_anim(n: Node, out: Array):
    if n is AnimationPlayer:
        out.append(n)
    for c in n.get_children():
        _collect_anim(c, out)

func _sample(tag: String, aps: Array):
    for ap in aps:
        print("    [%s] cur='%s' playing=%s" % [tag, ap.current_animation, ap.is_playing()])
