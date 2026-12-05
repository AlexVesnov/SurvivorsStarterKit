extends SceneTree

var cars = [
    "env_car_sedan1_blue", "env_car_sedan2_blue", "env_car_sedan3_black",
    "env_car_minivan1", "env_car_minivan2",
    "env_car_pickup1_green", "env_car_pickup2_red", "env_bus",
]

func _initialize():
    var root = Node3D.new()
    get_root().add_child(root)
    for c in cars:
        var ps = load("res://Objects/Models/Environment/City_Block1/%s.glb" % c)
        if ps == null:
            print("ORIENT ", c, " LOAD-FAIL")
            continue
        var inst = ps.instantiate()
        root.add_child(inst)
        await process_frame
        var mi := _find_mesh(inst)
        if mi == null:
            print("ORIENT ", c, " NO-MESH")
            continue
        var gt := mi.get_global_transform()
        var aabb: AABB = mi.get_aabb()
        var corners := []
        for i in range(8):
            corners.append(gt * Vector3(
                aabb.position.x if i & 1 == 0 else aabb.end.x,
                aabb.position.y if i & 2 == 0 else aabb.end.y,
                aabb.position.z if i & 4 == 0 else aabb.end.z))
        var mn: Vector3 = corners[0]
        var mx: Vector3 = corners[0]
        for p in corners:
            mn = mn.min(p)
            mx = mx.max(p)
        var s: Vector3 = mx - mn
        print("ORIENT ", c, " world_size=", Vector3(round(s.x * 100) / 100, round(s.y * 100) / 100, round(s.z * 100) / 100))
        inst.queue_free()
    quit(0)

func _find_mesh(node: Node) -> MeshInstance3D:
    if node is MeshInstance3D:
        return node
    for ch in node.get_children():
        var r = _find_mesh(ch)
        if r != null:
            return r
    return null
