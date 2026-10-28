extends SceneTree

# Репро «магазин между уровнями съехал и обрезан» (28.10).
# Запуск: Godot_console.exe --headless --path . -s Tools/diag_shop_ui.gd
# Сценарий: главная сцена -> закрыть стартовый экран -> открыть магазин
# через GameManager.OpenShop -> снять rect/UI-метрики.

func _init() -> void:
    call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
    var script = n.get_script()
    if script != null and String(script.resource_path).ends_with("StartWeaponView.cs"):
        n.queue_free()
        return
    for c in n.get_children():
        close_start_weapon_view(c)

func dump_ctrl(tag: String, c: Control, depth: int) -> void:
    var r := c.get_rect()
    var gr := c.get_global_rect()
    print("%s%s '%s' rect=(%.0f %.0f %.0fx%.0f) global=(%.0f %.0f %.0fx%.0f) vis=%s" % [
        "  ".repeat(depth), tag, c.name, r.position.x, r.position.y, r.size.x, r.size.y,
        gr.position.x, gr.position.y, gr.size.x, gr.size.y, c.visible])
    if depth < 2:
        for ch in c.get_children():
            if ch is Control:
                dump_ctrl("", ch, depth + 1)

func run() -> void:
    print("ROOT size=", root.size, " content_scale=", root.content_scale_factor)
    var scene = load("res://Scenes/main_scene.tscn").instantiate()
    root.add_child(scene)
    for i in 90:
        await process_frame
    var gm = root.get_node_or_null("GameManager")
    if gm == null:
        print("NO GM")
        quit()
        return
    paused = false
    close_start_weapon_view(root)
    await process_frame
    await process_frame

    var hud = scene.get_node_or_null("HUD")
    print("HUD=", hud)
    if hud is Control:
        dump_ctrl("HUD", hud, 0)
    print("viewport size=", scene.get_viewport().get_visible_rect().size)

    # Открываем магазин как между уровнями
    gm.call("OpenShop")
    await process_frame
    await process_frame
    await process_frame

    var shop = null
    for ch in hud.get_children():
        var s = ch.get_script()
        if s != null and String(s.resource_path).ends_with("ShopView.cs"):
            shop = ch
    print("SHOP=", shop)
    if shop != null:
        dump_ctrl("SHOP", shop, 0)
        # нижняя панель и кнопка Дальше на экране?
        var next = shop.find_child("NextButton", true, false)
        if next is Control:
            var gr: Rect2 = next.get_global_rect()
            print("NEXT global=(%.0f %.0f %.0fx%.0f) inside viewport=%s" % [
                gr.position.x, gr.position.y, gr.size.x, gr.size.y,
                scene.get_viewport().get_visible_rect().has_point(gr.get_center())])
    print("DIAG DONE")
    quit()
