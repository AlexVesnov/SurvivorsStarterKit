extends SceneTree

# Проверка фикса дубликата оружия (баг: второй «Гром» терялся на переходе
# уровня). Эмулирует ИСПРАВЛЕННЫЙ алгоритм: покупка с force_readable_name,
# захват со санацией «@Node3D@N», восстановление без поиска служебных имён.
# Сценарий B — «наследство»: захват со служебным именем (до фикса).

func _initialize() -> void:
    call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
    var s = n.get_script()
    if s != null and String(s.resource_path).ends_with("StartWeaponView.cs"):
        n.queue_free(); return
    for c in n.get_children():
        close_start_weapon_view(c)

func clear_weapons(player: Node) -> void:
    for c in player.get_children():
        if c.get("Config") != null and c.get("Level") != null:
            player.remove_child(c)
            c.free()

func weapon_children(player: Node) -> Array:
    var out := []
    for c in player.get_children():
        if c.get("Config") != null and c.get("Level") != null:
            out.append(String(c.name))
    return out

func unique_name(player: Node, base: String) -> String:
    var taken := {}
    for c in player.get_children():
        taken[String(c.name)] = true
    if not taken.has(base): return base
    for i in range(2, 100):
        var cand := "%s%d" % [base, i]
        if not taken.has(cand): return cand
    return base

func capture(player: Node) -> Array:
    # Как CaptureRunState: служебное «@…» имя заменяем на читаемое.
    var builds := []
    for c in player.get_children():
        if c.get("Config") != null and c.get("Level") != null:
            var n := String(c.name)
            if n.begins_with("@"):
                n = unique_name(player, "Grom")
                c.name = n
            builds.append([n, c.get("Config").resource_path])
    return builds

func restore(player: Node, builds: Array, ps: PackedScene, cfg: Resource) -> void:
    # Как ApplyRunState (после фикса).
    var restored := []
    for b in builds:
        var service := String(b[0]) == "" or String(b[0]).begins_with("@")
        var weapon: Node = null
        if not service:
            weapon = player.get_node_or_null(NodePath(b[0]))
        if weapon == null:
            for c in player.get_children():
                if c.get("Config") != null and not (c in restored) \
                        and c.get("Config").resource_path == b[1]:
                    weapon = c
                    print("RESTORE found by config: name='", c.name, "' class='", c.get_class(), \
                        "' script='", c.get_script().resource_path if c.get_script() else "none", \
                        "' in_restored=", c in restored)
                    break
        if weapon == null:
            var inst = ps.instantiate()
            inst.set("Config", cfg)
            if not service:
                inst.name = b[0]
            player.add_child(inst, true) # force_readable_name
            weapon = inst
            print("RESTORE created '", b[0], "' -> actual '", inst.name, \
                "' valid=", is_instance_valid(inst), " parent=", inst.get_parent())
        # Помечаем ПОСЛЕ создания — как в исправленном ApplyRunState.
        restored.append(weapon)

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

    var cfg = null
    for c in gm.get("Shop").get("Catalog"):
        if c != null and String(c.get("WeaponId")) == "grom":
            cfg = c; break
    var ps: PackedScene = load(cfg.get("WeaponScenePath"))

    # ── Сценарий A: новая покупка (force_readable_name, как ShopView.Buy) ──
    clear_weapons(player)
    var w1 = ps.instantiate(); w1.set("Config", cfg)
    var w2 = ps.instantiate(); w2.set("Config", cfg)
    player.add_child(w1, true)
    player.add_child(w2, true) # дубликат → «Grom2», а не «@Node3D@N»
    await process_frame
    print("A BOUGHT ", weapon_children(player))
    var builds_a := capture(player)
    print("A CAPTURED ", builds_a)
    clear_weapons(player)
    restore(player, builds_a, ps, cfg)
    var out_a := weapon_children(player)
    print("A RESTORED ", out_a, " count=", out_a.size())

    # ── Сценарий B: захват «до фикса» со служебным именем ──
    clear_weapons(player)
    builds_a = [["Grom", cfg.resource_path], ["@Node3D@77", cfg.resource_path]]
    restore(player, builds_a, ps, cfg)
    var out_b := weapon_children(player)
    print("B RESTORED ", out_b, " count=", out_b.size())

    var ok: bool = out_a.size() == 2 and out_b.size() == 2 \
        and not out_a[0].begins_with("@") and not out_a[1].begins_with("@") \
        and not out_b[0].begins_with("@") and not out_b[1].begins_with("@")
    print("DIAG RESULT ", "PASS" if ok else "FAIL")
    quit()
