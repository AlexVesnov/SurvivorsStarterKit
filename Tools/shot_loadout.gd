extends SceneTree
## Рендер экипировки героя для калибровки WeaponVisuals (ОКОННЫЙ запуск):
##   godot -s Tools/shot_loadout.gd -- --ids grom,myasorubka --out C:/tmp/loadout.png
## Собирает минимальную сцену: Visual (oma_hero + HeroAnimationController)
## + ноды оружия по конфигам. Подвес — СВОИМИ сокетами (SocketNode):
## только позиция берётся из кости каждый физ-тик, поворот модели — фикс-
## ный в мировых осях (Y-вертикаль, Z-вперёд героя). Так калибровка не
## зависит от неизвестных осей костей Mixamo. Зеркало WeaponVisuals.cs —
## числа калибровки потом переносим туда (мировые метры/градусы).

var _out := "C:\\tmp\\loadout.png"
var _ids := "grom,myasorubka"
var _dist := 7.0

# Калибровка: id -> [pos(м, мировые оси), rot(градусы, Y-вертикаль Z-вперёд),
# scale(мировой)]. Мировой scale: локальные метры модели напрямую.
const CALIB := {
	"grom": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.5],
	"myasorubka": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.5],
	"titan_blades": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.5],
	"electro_sabres": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.5],
	"repulsory": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.5],
	"plazma_igly": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.5],
	"plasmatron": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.75],
	"tolchok": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.75],
	"emi_morta": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 1.0],
	"dalnoboy": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.75],
	"krio_blaster": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.75],
	"kuvarda": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.75],
	"relsotron": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.75],
	"chain_blades": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.75],
	"cyclon": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 1.0],
	"plazmagan": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 1.0],
	"zalp": [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 1.0],
}

const MOUNT_IDS := ["cyclon", "plazmagan"]
const MOUNT_MODEL := "res://Objects/Models/Heroes/OneManArmy/weapon/wpn_back_mount.glb"
const BONES := {
	"hand": ["mixamorig_LeftHand", "mixamorig_RightHand"],
	"shoulder": ["mixamorig_LeftShoulder", "mixamorig_RightShoulder"],
	"back": ["mixamorig_Spine2", "mixamorig_Spine2"],
}

## Сокет: каждый физ-тик переносит себя в глобальную позицию кости,
## поворот НЕ наследует — модель держит мировую ориентацию.
class SocketNode:
	extends Node3D
	var skeleton: Skeleton3D
	var bone_idx: int

	func _physics_process(_delta: float) -> void:
		if bone_idx < 0:
			return
		var gp: Transform3D = skeleton.global_transform * skeleton.get_bone_global_pose(bone_idx)
		global_transform = Transform3D(global_transform.basis, gp.origin)

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		match args[i]:
			"--out": _out = args[i + 1]; i += 2
			"--ids": _ids = args[i + 1]; i += 2
			"--dist": _dist = float(args[i + 1]); i += 2
			_: i += 1
	call_deferred("_run")

func _run() -> void:
	var stage := Node3D.new()
	stage.name = "Stage"
	root.add_child(stage)

	var hero: PackedScene = load("res://Objects/Models/Heroes/OneManArmy/oma_hero.glb")
	var visual := hero.instantiate()
	visual.name = "Visual"
	visual.scale = Vector3(3, 3, 3)
	visual.set_script(load("res://Scripts/Players/HeroAnimationController.cs"))
	stage.add_child(visual)

	var skeleton := _find_skeleton(visual)
	if skeleton == null:
		print("ERROR: Skeleton3D не найден")
		quit(1)
		return

	var slot_counts := {"hand": 0, "shoulder": 0, "back": 0}
	var slot_name := {0: "hand", 1: "shoulder", 2: "back"}
	var mount: Node3D = null

	for wid in _ids.split(","):
		var cfg = load("res://Resources/Weapons/%s.tres" % wid)
		if cfg == null:
			print("WARN: нет конфига ", wid)
			continue

		var calib: Array = CALIB.get(wid, [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], 0.5])
		var slot: String = slot_name[cfg.Slot]

		var parent: Node3D
		if wid in MOUNT_IDS:
			if mount == null:
				mount = _socket(stage, skeleton, BONES["back"][0])
				var mm: PackedScene = load(MOUNT_MODEL)
				if mm != null:
					var mmod := mm.instantiate()
					mmod.position = Vector3(0.0, 0.1, -0.4)
					mount.add_child(mmod)
			parent = mount
		else:
			var idx: int = mini(slot_counts[slot], 1)
			parent = _socket(stage, skeleton, BONES[slot][idx])
			slot_counts[slot] += 1

		var model_path := "res://Objects/Models/Heroes/OneManArmy/weapon/wpn_%s.glb" % wid
		var scene: PackedScene = load(model_path)
		if scene == null:
			print("WARN: не загрузилась ", model_path)
			continue
		var model := scene.instantiate()
		var basis := Basis.from_euler(Vector3(
			deg_to_rad(calib[1][0]), deg_to_rad(calib[1][1]), deg_to_rad(calib[1][2])))
		basis = basis.scaled(Vector3(calib[2], calib[2], calib[2]))
		model.transform = Transform3D(basis, Vector3(calib[0][0], calib[0][1], calib[0][2]))
		parent.add_child(model)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sun.light_energy = 1.6
	stage.add_child(sun)
	var fill := DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(-20, 140, 0)
	fill.light_energy = 0.7
	stage.add_child(fill)
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color(0.35, 0.37, 0.4)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.55, 0.57, 0.6)
	e.ambient_light_energy = 1.0
	env.environment = e
	stage.add_child(env)

	for k in 90:
		await process_frame

	await _shot(stage, Vector3(0, 0, 1), "front")
	await _shot(stage, Vector3(1, 0, 0), "side")
	await _shot(stage, Vector3(0, 0, -1), "back")
	print("LOADOUT done")
	quit(0)

func _find_skeleton(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skeleton(c)
		if s != null:
			return s
	return null

func _socket(stage: Node3D, skeleton: Skeleton3D, bone: String) -> SocketNode:
	var socket := SocketNode.new()
	socket.skeleton = skeleton
	socket.bone_idx = skeleton.find_bone(bone)
	socket.name = "Socket_%s" % bone
	stage.add_child(socket)
	return socket

func _shot(stage: Node3D, dir: Vector3, tag: String) -> void:
	var cam := Camera3D.new()
	stage.add_child(cam)
	var target := Vector3(0, 2.6, 0)
	cam.position = target + dir * _dist + Vector3(0, 1.2, 0)
	cam.look_at(target, Vector3.UP)
	cam.fov = 55.0
	cam.current = true
	for k in 10:
		await process_frame
	var img := root.get_texture().get_image()
	var path := _out.replace(".png", "_%s.png" % tag)
	var err := img.save_png(path)
	print("SHOT ", tag, " saved=", path, " err=", err)
	cam.queue_free()
