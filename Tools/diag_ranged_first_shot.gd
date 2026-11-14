extends SceneTree

# Проверка фикса «первая атака ренджа сразу после спавна/выхода на дистанцию».
# Инстанцируем префаб пистолетчика (кулдаун 2 с) В полосе атаки и меряем
# время до первого снаряда. До фикса — ~2 с (autostart кулдауна), после —
# практически мгновенно.

func _initialize() -> void:
    call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
    var s = n.get_script()
    if s != null and String(s.resource_path).ends_with("StartWeaponView.cs"):
        n.queue_free(); return
    for c in n.get_children():
        close_start_weapon_view(c)

func count_projectiles(n: Node) -> int:
    var count := 0
    if n.get_script() != null and String(n.get_script().resource_path).ends_with("EnemyProjectile.cs"):
        count += 1
    for c in n.get_children():
        count += count_projectiles(c)
    return count

func run() -> void:
    var scene = load("res://Scenes/main_scene.tscn").instantiate()
    root.add_child(scene)
    current_scene = scene
    for i in 90:
        await process_frame
    var gm = root.get_node_or_null("GameManager")
    paused = false
    close_start_weapon_view(root)
    await process_frame
    paused = false

    var player = gm.get("Player")
    var e = load("res://Prefabs/Enemies/enemy_gunner.tscn").instantiate()
    root.add_child(e)
    e.global_position = player.global_position + Vector3(10, 0, 0)

    var first_shot_at := -1.0
    var t := 0.0
    for i in 240: # до ~4 с
        await physics_frame
        t += 1.0 / 60.0
        if count_projectiles(root) > 0:
            first_shot_at = t
            break
    print("FIRST_SHOT_AT_SEC ", first_shot_at)
    print("DIAG RANGED ", "PASS" if first_shot_at >= 0.0 and first_shot_at < 0.5 else "FAIL")
    quit()
