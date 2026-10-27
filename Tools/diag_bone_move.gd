extends SceneTree

# Проверка, что клипы реально двигают скелет: играем клип, замеряем
# глобальную позу костей в два момента времени.

func _initialize():
    var paths = {
        "res://Objects/Models/Enemies/Bandits/bandit_gunner.glb":
            ["pistol_run_6m", "pistol_run_backward_6m", "pistol_strafe_left_6m"],
        "res://Objects/Models/Enemies/Bandits/bandit_rifleman.glb":
            ["rifle_run_5m", "rifle_run_backward_6m"],
    }
    for p in paths:
        print("=== %s" % p.get_file())
        var inst = load(p).instantiate()
        root.add_child(inst)
        await process_frame
        var ap = _find_anim(inst)
        var skel = _find_skel(inst)
        var bone = skel.find_bone("mixamorig_RightUpLeg")
        if bone == -1:
            bone = skel.find_bone("mixamorig:RightUpLeg")
        for clip in paths[p]:
            ap.play(clip)
            ap.seek(0.0, true)
            await process_frame
            var q0 = skel.get_bone_global_pose(bone).basis.get_rotation_quaternion()
            var t0 = skel.get_bone_global_pose(bone).origin
            for i in 20:
                await process_frame
            var q1 = skel.get_bone_global_pose(bone).basis.get_rotation_quaternion()
            var t1 = skel.get_bone_global_pose(bone).origin
            var ang = rad_to_deg(q0.angle_to(q1))
            print("  %-28s bone_moved: angle=%.1f° pos=%.4f" % [clip, ang, (t1 - t0).length()])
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

func _find_skel(n: Node) -> Skeleton3D:
    if n is Skeleton3D:
        return n
    for c in n.get_children():
        var r = _find_skel(c)
        if r != null:
            return r
    return null
