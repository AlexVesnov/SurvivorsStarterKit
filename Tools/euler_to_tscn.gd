extends SceneTree

# Конвертация ручной калибровки хвата (инспектор Godot) в tscn-Transform3D.
# Владелец выставил Position/Rotation при @tool-фолловере (Т-поза скелета).

func _initialize():
    var pos := Vector3(-3.489, 5.295, 2.147)
    var eul: Vector3 = Vector3(deg_to_rad(79.1), deg_to_rad(150.7), deg_to_rad(57.0))
    var b := Basis.from_euler(eul)  # дефолт Godot 4 = YXZ — тот, что у владельца в инспекторе
    # round-trip проверка: из basis обратно в euler должны дать те же числа
    var back: Vector3 = Vector3(rad_to_deg(b.get_euler().x),
        rad_to_deg(b.get_euler().y), rad_to_deg(b.get_euler().z))
    print("ROUNDTRIP euler=%s" % back)
    print("TSCN Transform3D(%.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f)" % [
        b.x.x * 100, b.x.y * 100, b.x.z * 100,
        b.y.x * 100, b.y.y * 100, b.y.z * 100,
        b.z.x * 100, b.z.y * 100, b.z.z * 100,
        pos.x, pos.y, pos.z,
    ])
    quit()
