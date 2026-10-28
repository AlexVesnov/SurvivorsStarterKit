extends SceneTree

# Калибровка щита Тарана на кость груди (28.10, решение владельца):
# щит фиксируется перед персонажем НЕЗАВИСИМО от анимации —BoneFollower3D
# переносится с левой кисти (машет в исходных клипах) на Spine2, а локальный
# трансформ предмета пересчитывается так, чтобы МИРОВАЯ поза щита в idle
# осталась ровно той, что владелец откалибровал вручную (его transform
# под кистью, см. git diff enemy_ram.tscn).
# Запуск: Godot_console.exe --headless --path . -s Tools/diag_ram_shield.gd

func _init() -> void:
    call_deferred("run")

func run() -> void:
    # Трансформ RamShield, откалиброванный владельцем под левую кисть
    # (последняя правка в enemy_ram.tscn; порядок аргументов = tscn).
    var owner_hand_local := Transform3D(
        Basis(Vector3(4.2258835, 24.999231, -70.584656),
              Vector3(-22.56943, -66.98404, -25.075254),
              Vector3(-71.398636, 22.653553, 3.7486792)),
        Vector3(-41.191193, 12.500916, 1.0965805))

    var glb = load("res://Objects/Models/Enemies/Bandits/enemy_ram.glb").instantiate()
    root.add_child(glb)
    var skel: Skeleton3D = null
    var ap: AnimationPlayer = null
    var stack: Array = [glb]
    while not stack.is_empty():
        var n: Node = stack.pop_back()
        if n is Skeleton3D and skel == null:
            skel = n
        if n is AnimationPlayer and ap == null:
            ap = n
        for c in n.get_children():
            stack.append(c)
    if skel == null or ap == null:
        print("NO SKEL/AP"); quit(); return

    ap.play("ram_idle")
    ap.seek(0, true)
    for i in 3:
        await process_frame

    var hand_idx := skel.find_bone("mixamorig_LeftHand")
    var spine_name := ""
    for cand in ["mixamorig_Spine2", "mixamorig_Spine1", "mixamorig_Spine"]:
        if skel.find_bone(cand) != -1:
            spine_name = cand
            break
    if hand_idx == -1 or spine_name == "":
        print("BONES NOT FOUND hand=", hand_idx, " spine=", spine_name)
        quit(); return
    var spine_idx := skel.find_bone(spine_name)

    var skel_w := skel.global_transform
    var hand_w := skel_w * skel.get_bone_global_pose(hand_idx)
    var spine_w := skel_w * skel.get_bone_global_pose(spine_idx)
    var shield_w := hand_w * owner_hand_local
    var shield_local_spine := spine_w.affine_inverse() * shield_w

    print("spine bone: ", spine_name)
    print("shield world (owner calib, idle): ", shield_w)
    print("shield local under ", spine_name, ": ", shield_local_spine)
    print("BASIS SCALE check: x=", shield_local_spine.basis.x.length(),
          " y=", shield_local_spine.basis.y.length(),
          " z=", shield_local_spine.basis.z.length())
    print("DIAG DONE")
    quit()
