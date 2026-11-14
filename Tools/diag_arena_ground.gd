extends SceneTree

# Зонд поверхности арены блока 1: проверяет, что arena_ground_block1
# инстанцируется, шейдер компилируется, декали на месте.

func _initialize() -> void:
    call_deferred("run")

func run() -> void:
    var packed = load("res://Prefabs/Arena/arena_ground_block1.tscn")
    if packed == null:
        print("FAIL: сцена не загрузилась")
        quit(1)
        return
    var arena = packed.instantiate()
    root.add_child(arena)
    for i in 10:
        await physics_frame

    var surface: MeshInstance3D = arena.get_node_or_null("Surface")
    print("SURFACE y=", surface.global_position.y, " mesh=", surface.mesh.get_class())
    var mat: ShaderMaterial = surface.get_surface_override_material(0)
    print("MATERIAL shader=", mat.shader.resource_path)
    var mask = mat.get_shader_parameter("splat_mask")
    print("MASK size=", mask.get_size() if mask else "null")

    var decals := 0
    for child in arena.get_children():
        if child is Decal:
            decals += 1
            if child.texture_albedo == null:
                print("FAIL: у декали ", child.name, " нет текстуры")
                quit(1)
                return
    print("DECALS ", decals)

    # полная сцена main_scene с подключённой ареной
    var scene = load("res://Scenes/main_scene.tscn").instantiate()
    root.add_child(scene)
    for i in 30:
        await physics_frame
    var in_main = scene.get_node_or_null("ArenaGroundBlock1")
    print("IN_MAIN_SCENE ", in_main != null, " y=", in_main.global_position.y if in_main else "-")

    # рендер-кадр, чтобы шейдер скомпилировался (даже в dummy-рендере ловим ERROR)
    await process_frame
    print("OK")
    quit(0)
