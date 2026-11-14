extends SceneTree

# Пробы Timer.Stop(): обнуляет ли time_one_shot-автостарт-таймера.

func _initialize() -> void:
    call_deferred("run")

func run() -> void:
    var n := Node3D.new()
    root.add_child(n)
    var t := Timer.new()
    t.one_shot = true
    t.wait_time = 4.0
    t.autostart = true
    n.add_child(t)
    await process_frame
    await process_frame
    print("after 2 frames time_left=", t.time_left)
    t.stop()
    print("after stop time_left=", t.time_left)
    quit()
