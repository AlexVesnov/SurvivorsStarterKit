extends SceneTree

# Зонд высоты пола арены: рейкаст вниз в нескольких точках + где стоит игрок.

func _initialize() -> void:
    call_deferred("run")

func run() -> void:
    var scene = load("res://Scenes/main_scene.tscn").instantiate()
    root.add_child(scene)
    current_scene = scene
    for i in 60:
        await physics_frame
    var space = root.world_3d.direct_space_state
    for p in [Vector3(0, 50, 0), Vector3(10, 50, 5), Vector3(-20, 50, -20)]:
        var q := PhysicsRayQueryParameters3D.create(p, Vector3(p.x, -50, p.z))
        var hit = space.intersect_ray(q)
        print("RAY ", p, " -> ", hit.get("position", Vector3.ZERO), " collider=", hit.get("collider", null))
    var gm = root.get_node_or_null("GameManager")
    var player = gm.get("Player")
    print("PLAYER_Y ", player.global_position.y)
    var gridmap: GridMap = scene.get_node_or_null("GridMap")
    print("GRIDMAP_Y ", gridmap.transform.origin.y, " cells=", gridmap.get_used_cells().size())
    quit()
