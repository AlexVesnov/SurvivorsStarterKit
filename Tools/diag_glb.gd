extends SceneTree

# Headless-диагностика GLB: список анимаций, треки, скин.
func _initialize():
    var paths = [
        "res://Objects/Models/Enemies/Bandits/bandit_gunner.glb",
        "res://Objects/Models/Enemies/Bandits/bandit_rifleman.glb",
        "res://Objects/Models/Enemies/Bandits/enemy_thug_mixamo.glb",
    ]
    for p in paths:
        print("=== ", p)
        var ps = load(p)
        if ps == null:
            print("  LOAD FAILED")
            continue
        var inst = ps.instantiate()
        var ap = _find_anim(inst)
        if ap == null:
            print("  NO AnimationPlayer")
        else:
            var names = ap.get_animation_list()
            print("  anims(%d): %s" % [names.size(), names])
            for n in names:
                var a = ap.get_animation(n)
                var t0 = a.track_get_path(0) if a.get_track_count() > 0 else "<no tracks>"
                print("  %-28s tracks=%d t0=%s len=%.2f" % [n, a.get_track_count(), t0, a.length])
        var mi = _find_mesh(inst)
        if mi == null:
            print("  NO MeshInstance3D")
        else:
            print("  mesh=%s skin=%s" % [mi.name, "YES" if mi.skin != null else "NO"])
        inst.free()
    quit()

func _find_anim(n: Node) -> AnimationPlayer:
    if n is AnimationPlayer:
        return n
    for c in n.get_children():
        var r = _find_anim(c)
        if r != null:
            return r
    return null

func _find_mesh(n: Node) -> MeshInstance3D:
    if n is MeshInstance3D and n.mesh != null and n.name != "Icosphere":
        return n
    for c in n.get_children():
        var r = _find_mesh(c)
        if r != null:
            return r
    return null
