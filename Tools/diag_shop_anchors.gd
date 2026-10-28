extends SceneTree

func _init() -> void:
    call_deferred("run")

func run() -> void:
    var hud := Control.new()
    hud.set_anchors_preset(Control.PRESET_FULL_RECT)
    root.add_child(hud)
    var shop := Control.new()
    shop.set_anchors_preset(Control.PRESET_FULL_RECT)
    hud.add_child(shop)
    await process_frame
    await process_frame
    print("hud size=", hud.size, " shop size=", shop.size,
        " anchors L/R/T/B=", shop.anchor_left, " ", shop.anchor_right, " ", shop.anchor_top, " ", shop.anchor_bottom,
        " offsets=", shop.offset_left, " ", shop.offset_right, " ", shop.offset_top, " ", shop.offset_bottom)
    print("root size=", root.size)
    quit()
