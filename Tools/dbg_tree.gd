extends SceneTree

func _initialize():
    for path in [
        "res://Objects/Models/Environment/City_Block1/env_tree1.fbx",
        "res://Objects/Models/Environment/City_Block1/env_bush.glb",
        "res://Objects/Models/Environment/City_Block1/env_green_grass.glb",
        "res://Objects/Models/Environment/City_Block1/env_green_grass1.glb",
    ]:
        print("=== ", path)
        var ps = load(path)
        if ps == null:
            print("  LOAD FAILED")
            continue
        var inst = ps.instantiate()
        _walk(inst, "  ")
        inst.free()
    quit()

func _walk(n: Node, ind: String) -> void:
    if n is MeshInstance3D and n.mesh:
        var verts := 0
        var prims := 0
        var arr: Array = n.mesh.get_surface_count() if false else []
        for i in n.mesh.get_surface_count():
            prims += 1
        var arrays = n.mesh.surface_get_arrays(0) if n.mesh.get_surface_count() > 0 else []
        verts = (arrays[Mesh.ARRAY_VERTEX] as PackedVector3Array).size() if arrays.size() > 0 else -1
        print(ind, n.name, " mesh=", n.mesh.resource_name, " surfaces=", n.mesh.get_surface_count(), " verts0=", verts)
        for i in n.mesh.get_surface_count():
            var m = n.get_active_material(i)
            if m:
                var tex = m.albedo_texture if m is BaseMaterial3D else null
                print(ind, "  surf", i, " mat=", m.resource_name, " albedo=", m.albedo_color if m is BaseMaterial3D else "?", " tex=", tex)
            else:
                print(ind, "  surf", i, " mat=null")
    for c in n.get_children():
        _walk(c, ind + "  ")
