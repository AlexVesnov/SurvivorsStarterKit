extends SceneTree
## Диагностика импортированных FBX героя Ricochet.
## Запуск: godot --headless -s Tools/diag_ricochet_anims.gd
## Печатает для каждого FBX: клипы AnimationPlayer, пути треков первого
## клипа (чтобы понять префикс узлов) и имена костей скелета.

const DIR := "res://Objects/Models/Heroes/Ricochet"
const FILES := [
	"ricochet_Idle.fbx",
	"Ricochet_Pistol _Run_Forward.fbx",
	"Ricochet_Pistol _Run_Backward.fbx",
	"Ricochet_Pistol_Strafe_Left.fbx",
	"Ricochet_Pistol_Strafe_Right.fbx",
	"ricochet_Run_Forward_rifle.fbx",
	"ricochet_Run_Backward_rifle.fbx",
	"ricochet_Run_Left_rifle.fbx",
	"ricochet_Run_Right_rifle.fbx",
	"Ricochet_dagger_knife_left v.2.fbx",
	"Ricochet_dagger_knife_right v.2.fbx",
	"Ricochet_Sword_Slash_left.fbx",
	"Ricochet_Sword_Slash_right.fbx",
	"Ricochet_Death.fbx",
]

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	for f in FILES:
		var path: String = DIR + "/" + f
		var ps: PackedScene = load(path)
		if ps == null:
			print("FAIL ", f)
			continue
		var inst := ps.instantiate()
		root.add_child(inst)
		var ap := _find_anim(inst)
		var sk := _find_skel(inst)
		print("=== ", f)
		if ap:
			for a in ap.get_animation_list():
				print("  clip: ", a)
			var list := ap.get_animation_list()
			if list.size() > 0:
				var anim: Animation = ap.get_animation(list[0])
				print("  tracks(", anim.get_track_count(), ") first paths:")
				for i in range(mini(4, anim.get_track_count())):
					print("    ", anim.track_get_path(i))
		else:
			print("  AnimationPlayer: НЕТ")
		if sk:
			var names := []
			for i in range(sk.get_bone_count()):
				names.append(sk.get_bone_name(i))
			print("  bones(", names.size(), "): ", ", ".join(names.slice(0, 6)), " ...")
			print("  LeftHand idx=", sk.find_bone("mixamorig:LeftHand"), "/", sk.find_bone("mixamorig_LeftHand"))
		else:
			print("  Skeleton3D: НЕТ")
		inst.queue_free()
	quit(0)

func _find_anim(n: Node) -> AnimationPlayer:
	if n is AnimationPlayer:
		return n
	for c in n.get_children():
		var s := _find_anim(c)
		if s:
			return s
	return null

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null
