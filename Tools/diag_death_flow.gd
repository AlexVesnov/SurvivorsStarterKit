extends SceneTree

# Репро-чек смерти врага после правок 28.10 (без утопления, щит падает):
# 1) враг умирает -> коллизии в ноль, НО Visual НЕ опускается в пол;
# 2) после клипа смерти нода врага освобождается;
# 3) щит (RamShield) оторвался от тела, упал на арену и позже исчез.
# Запуск: Godot_console.exe --headless --path . -s Tools/diag_death_flow.gd

func _init() -> void:
    call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
    var s = n.get_script()
    if s != null and String(s.resource_path).ends_with("StartWeaponView.cs"):
        n.queue_free()
        return
    for c in n.get_children():
        close_start_weapon_view(c)

func run() -> void:
    var scene = load("res://Scenes/main_scene.tscn").instantiate()
    root.add_child(scene)
    current_scene = scene
    for i in 90:
        await process_frame
    var gm = root.get_node_or_null("GameManager")
    if gm == null:
        print("NO GM"); quit(); return
    paused = false
    close_start_weapon_view(root)
    await process_frame
    paused = false
    var player = gm.get("Player")
    if player == null:
        quit(); return

    # Оружие с реальным уроном, чтобы доказать смерть быстро.
    var shop = gm.get("Shop")
    var given := false
    for cfg in shop.get("Catalog"):
        if cfg != null and String(cfg.get("WeaponId")) == "grom":
            var weapon = load(cfg.get("WeaponScenePath")).instantiate()
            weapon.set("Config", cfg)
            player.add_child(weapon)
            given = true
            break
    print("WEAPON GIVEN: ", given)

    var ps = load("res://Prefabs/Enemies/enemy_ram.tscn")
    var e = ps.instantiate()
    scene.add_child(e)
    e.global_position = player.global_position + Vector3(2.0, 0.0, 0.0)
    e.set("Lifepoints", 1)
    await process_frame
    var follower = e.find_child("BoneFollower3D", true, false)
    var shield = e.find_child("RamShield", true, false)
    print("SETUP follower_bone=", follower.get("bone_name"),
          " shield_parented_under_enemy=", shield != null and e.is_ancestor_of(shield))

    # Ждём смерти (коллизии станут 0), фиксируем y Visual.
    # Щит следим СРАЗУ после смерти: падение ~2.8 с, headless кадры
    # бегут быстрее реального времени — отдельный пост-цикл опоздает.
    var visual: Node3D = e.get_node_or_null("Visual")
    var died := false
    var y_samples: Array = []
    var saw_shield_on_scene := false
    var shield_y_low := false
    var shield_freed_printed := false
    for i in 1000:
        await process_frame
        if paused:
            paused = false
        if not is_instance_valid(e):
            print("FREED at frame %d (нода врага исчезла)" % i)
            break
        if i % 60 == 0:
            print("  t%d: hp=%s layer=%s paused=%s pos=%.1f,%.1f" % [
                i, e.get("Lifepoints"), e.collision_layer, paused,
                e.global_position.x, e.global_position.z])
        if not died:
            if e.collision_layer == 0 and e.collision_mask == 0:
                died = true
                print("DIED at frame %d, visual_y=%.3f" % [i, visual.global_position.y])
        else:
            # Щит следим СРАЗУ после смерти: падение ~2.8 с, headless кадры
            # бегут быстрее реального времени — отдельный пост-цикл опоздает.
            var s = current_scene.find_child("RamShield", true, false)
            if s != null:
                saw_shield_on_scene = true
                if s.global_position.y < 0.4:
                    shield_y_low = true
            elif saw_shield_on_scene and not shield_freed_printed:
                shield_freed_printed = true
                print("SHIELD FREED at frame %d" % i)
            if i % 10 == 0:
                y_samples.append(visual.global_position.y)
            if e.is_queued_for_deletion():
                print("FREED at frame %d (после клипа смерти)" % i)
                break
    if not died:
        print("FAIL: враг не умер")
        quit(); return
    var ymin: float = y_samples[0] if y_samples else 0.0
    var ymax: float = ymin
    for y in y_samples:
        ymin = min(ymin, y)
        ymax = max(ymax, y)
    print("VISUAL Y после смерти: samples=%d min=%.3f max=%.3f (падение >0.1 = утопление вернулось)"
          % [y_samples.size(), ymin, ymax])

    print("CHECKS died=%s freed=%s no_sink=%s shield_dropped=%s shield_landed=%s" % [
        died,
        not is_instance_valid(e) or e.is_queued_for_deletion(),
        ymax - ymin < 0.1,
        saw_shield_on_scene,
        shield_y_low])
    print("DIAG DONE")
    quit()
