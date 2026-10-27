extends SceneTree

# Диагностика новых префабов орды (28.10): грузим, проверяем клипы,
# кости хвата и экспорт-поля. C#-DLL может быть устаревшим — свойства
# новых экспортов (HpPerPlayerLevel и т.п.) тогда вернут null: это НЕ
# ошибка префаба, проверяется компиляцией владельцем (F5).

func _initialize():
    var paths = [
        "res://Prefabs/Enemies/enemy_warrior.tscn",
        "res://Prefabs/Enemies/enemy_leaper.tscn",
        "res://Prefabs/Enemies/enemy_bulwark.tscn",
        "res://Prefabs/Enemies/enemy_ram.tscn",
        "res://Prefabs/Enemies/enemy_demolition.tscn",
        "res://Prefabs/Enemies/enemy_sniper.tscn",
        "res://Prefabs/Enemies/enemy_juggernaut.tscn",
        "res://Prefabs/Enemies/enemy_warden.tscn",
        "res://Prefabs/Enemies/enemy_zapper.tscn",
        "res://Prefabs/Enemies/enemy_enforcer.tscn",
        "res://Prefabs/Enemies/enemy_jetpack.tscn",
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

    print("  Lifepoints=%s HpPerPlayerLevel=%s Damages=%s Speed=%s" % [
        inst.get("Lifepoints"), inst.get("HpPerPlayerLevel"),
        inst.get("Damages"), inst.get("MovementSpeed")])
    print("  GoldCoins=%s ChestChance=%s" % [inst.get("GoldCoins"), inst.get("ChestChance")])

    var visual = inst.get_node_or_null("Visual")
    if visual == null:
        print("  NO Visual")
        inst.free()
        return
    print("  VisualScale=%s" % visual.scale)
    print("  RunFwd=%s Idle=%s" % [visual.get("RunForwardClip"), visual.get("IdleClip")])

    var aps = []
    _collect_anim(visual, aps)
    for ap in aps:
        print("    AP anims=%s" % ap.get_animation_list())

    # хват: кость найдётся?
    var fol = visual.get_node_or_null("BoneFollower3D")
    if fol:
        var skel = _find_skel(visual)
        var bone = fol.get("bone_name")
        var found = skel != null and skel.find_bone(bone) != -1
        print("  follower bone='%s' found=%s prop=%s" % [bone, found, fol.get("prop_path")])
        var prop = fol.get_node_or_null(fol.get("prop_path"))
        print("  prop node=%s" % (prop != null))

    # тикаем анимацию стоя и в движении
    await process_frame
    _sample("idle", aps)
    for i in 30:
        inst.global_position += Vector3(0, 0, -0.1)
        await process_frame
    _sample("move -Z", aps)
    inst.free()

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
