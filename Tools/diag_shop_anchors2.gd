extends SceneTree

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
    for i in 90:
        await process_frame
    var gm = root.get_node_or_null("GameManager")
    if gm == null:
        print("NO GM"); quit(); return
    paused = false
    close_start_weapon_view(root)
    await process_frame
    var hud = scene.get_node_or_null("HUD")
    gm.call("OpenShop")
    await process_frame
    await process_frame
    var shop = null
    for ch in hud.get_children():
        var s = ch.get_script()
        if s != null and String(s.resource_path).ends_with("ShopView.cs"):
            shop = ch
    print("shop anchors L/R/T/B=", shop.anchor_left, " ", shop.anchor_right, " ", shop.anchor_top, " ", shop.anchor_bottom,
        " offsets L/R/T/B=", shop.offset_left, " ", shop.offset_right, " ", shop.offset_top, " ", shop.offset_bottom,
        " size=", shop.size, " parent=", shop.get_parent_control())
    quit()
