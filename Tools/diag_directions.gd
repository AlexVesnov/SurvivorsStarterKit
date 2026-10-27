extends SceneTree

# Тест логики выбора направления контроллера: крутим врага тем же
# look_at(..., UP, true), что делает Enemy.cs, двигаем к «игроку»/
# от него/по касательной и смотрим, какой клип выбирает контроллер.

func _initialize():
    var ps = load("res://Prefabs/Enemies/enemy_gunner.tscn")
    var inst = ps.instantiate()
    root.add_child(inst)
    await process_frame
    await process_frame

    var player_pos := Vector3(0, 0, -50)   # «игрок» на севере
    inst.global_position = Vector3(0, 0, 0)

    # --- фаза 1: приближение (движение К игроку, -Z мира)
    inst.look_at(player_pos, Vector3.UP, true)
    for i in 40:
        inst.global_position += (player_pos - inst.global_position).normalized() * 0.1
        await process_frame
    _sample("approach (to player)", inst)

    # --- фаза 2: отход (движение ОТ игрока)
    for i in 40:
        inst.global_position += (inst.global_position - player_pos).normalized() * 0.1
        await process_frame
    _sample("retreat (from player)", inst)

    # --- фаза 3: стрейф (по касательной к окружности вокруг игрока)
    var to_p: Vector3 = (player_pos - inst.global_position).normalized()
    var tangent: Vector3 = to_p.cross(Vector3.UP).normalized()
    for i in 40:
        inst.global_position += tangent * 0.1
        inst.look_at(player_pos, Vector3.UP, true)
        await process_frame
    _sample("strafe (tangent)", inst)

    # --- отладка: локальная скорость в системе врага при приближении
    var before = inst.global_position
    inst.global_position += (player_pos - inst.global_position).normalized() * 0.6
    await process_frame
    var vel = (inst.global_position - before) * 60.0
    var local = inst.global_transform.basis.inverse() * vel
    print("  DEBUG local vel at approach: %s (z>0 means +Z faces player)" % local)
    inst.free()
    quit()

func _sample(tag: String, inst: Node3D):
    var ap = _find_anim(inst)
    print("[%s] cur='%s' pos=%.2f" % [tag, ap.current_animation, ap.current_animation_position])

func _find_anim(n: Node) -> AnimationPlayer:
    if n is AnimationPlayer:
        return n
    for c in n.get_children():
        var r = _find_anim(c)
        if r != null:
            return r
    return null
