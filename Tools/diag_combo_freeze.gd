extends SceneTree

# Репро «ЛКМ-способность подвешивает игру» (28.10, итерация 3).
# Запуск: Godot_console.exe --headless --path . -s Tools/diag_combo_freeze.gd
# Ключевое отличие прошлых прогонов: тут НЕТ левел-апа (урон оружия = 0,
# у врагов 100k HP) — значит витрина не перебивает сценарий, и каст
# отрабатывает весь путь: ComboStrike -> DealDamage -> TakeDamages ->
# ComboRow -> ComboFinisher/ComboEffects. Каждый тип врага прогоняется
# отдельно (13 префабов), кулдаун способности сбит до 0.05 с, чтобы
# закрывались связки (финишеры + эффекты коротких связок).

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

    # Одно оружие ближнего боя с нулевым уроном и быстрой способностью.
    var shop = gm.get("Shop")
    var weapon_cfg = null
    for cfg in shop.get("Catalog"):
        if cfg == null or String(cfg.get("WeaponScenePath")) == "":
            continue
        if String(cfg.get("WeaponId")) == "myasorubka":
            weapon_cfg = cfg
            break
    if weapon_cfg == null:
        for cfg in shop.get("Catalog"):
            if cfg != null and String(cfg.get("WeaponScenePath")) != "" \
               and int(cfg.get("Slot")) == 0:
                weapon_cfg = cfg
                break
    if weapon_cfg == null:
        print("NO WEAPON FOUND"); quit(); return

    for lvl in weapon_cfg.get("Levels"):
        lvl.set("Damage", 0.0)
    var acfg = load(weapon_cfg.get("AbilityConfigPath"))
    if acfg:
        acfg.set("CooldownSec", 0.05)
    print("WEAPON: ", weapon_cfg.get("DisplayName"),
          " ability=", weapon_cfg.get("AbilityConfigPath"),
          " cd=", acfg.get("CooldownSec") if acfg else "?")
    var weapon = load(weapon_cfg.get("WeaponScenePath")).instantiate()
    weapon.set("Config", weapon_cfg)
    player.add_child(weapon)

    var types = [
        ["minion", "res://Prefabs/Enemies/enemy_minion.tscn"],
        ["gunner", "res://Prefabs/Enemies/enemy_gunner.tscn"],
        ["brute", "res://Prefabs/Enemies/enemy_warrior.tscn"],
        ["leaper", "res://Prefabs/Enemies/enemy_leaper.tscn"],
        ["bulwark", "res://Prefabs/Enemies/enemy_bulwark.tscn"],
        ["ram", "res://Prefabs/Enemies/enemy_ram.tscn"],
        ["demolition", "res://Prefabs/Enemies/enemy_demolition.tscn"],
        ["sniper", "res://Prefabs/Enemies/enemy_sniper.tscn"],
        ["juggernaut", "res://Prefabs/Enemies/enemy_juggernaut.tscn"],
        ["warden", "res://Prefabs/Enemies/enemy_warden.tscn"],
        ["zapper", "res://Prefabs/Enemies/enemy_zapper.tscn"],
        ["enforcer", "res://Prefabs/Enemies/enemy_enforcer.tscn"],
        ["jetpack", "res://Prefabs/Enemies/enemy_jetpack.tscn"],
    ]

    var ppos: Vector3 = player.global_position
    var prev_t := float(gm.get("GameTime"))
    for t in types:
        var ps = load(t[1])
        if ps == null:
            print(t[0], ": PREFAB MISSING")
            continue
        var e = ps.instantiate()
        scene.add_child(e)
        e.global_position = ppos + Vector3(2.2, 0.0, 0.0)
        e.set("Lifepoints", 100000)
        await process_frame
        # 6 нажатий: закрываются связки (5 ударов) -> финишеры + эффекты.
        for k in 6:
            Input.action_press("ability_hand1")
            await physics_frame
            Input.action_release("ability_hand1")
            await physics_frame
            print("   cast %d: t=%.3f ts=%.3f paused=%s" % [
                k + 1, float(gm.get("GameTime")), Engine.time_scale, paused])
        var now := float(gm.get("GameTime"))
        var ok := now > prev_t + 0.005
        print("TYPE %-11s t=%.2f (+%.3f) %s" % [
            t[0], now, now - prev_t, "OK" if ok else "STALLED"])
        prev_t = now
        e.queue_free()
        await process_frame
        if paused:
            print("TREE PAUSED at ", t[0], " — не левел-ап (урон 0).")
            break

    var t1 = gm.get("GameTime")
    for i in 40:
        await physics_frame
    print("FINAL: t1=%.2f t2=%.2f paused=%s lvlup=%s timescale=%.2f" % [
        t1, gm.get("GameTime"), paused, gm.get("IsLevelUpActive"),
        Engine.time_scale])
    print("DIAG DONE")
    quit()
