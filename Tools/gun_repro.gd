extends SceneTree
# Траектории пуль (Bullet*) покадрово: run,tick,id,x,y,z,|v|,vis,tree
# + позиция игрока каждые 30 тиков. C:/Temp/gun_traj.csv
var _tick := 0
var _setup_done := false
var _scene: Node
var _jump := 0
var _run := 0
var _jumped_once := false
var _jumped_twice := false
var _known := {}                 # id -> true (все когда-либо виденные)
var _csv: FileAccess
var _player: Node
const RUN_LEN := 600
const JUMP_AT := 120

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--jump="):
			_jump = int(a.trim_prefix("--jump="))
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)
	_scene.set("name", "MainScene")
	current_scene = _scene
	_csv = FileAccess.open("C:/Temp/gun_traj.csv", FileAccess.WRITE)
	_csv.store_string("run,tick,id,x,y,z,vel,vis,tree\n")
	print("GUNREPRO: main loaded, jump=", _jump)

func _process(_dt: float) -> bool:
	if not _setup_done:
		_setup_done = true
		var cam := Camera3D.new()
		get_root().add_child(cam)
		cam.set("global_position", Vector3(0, 28, 16))
		cam.set("rotation_degrees", Vector3(-55, 0, 0))
		cam.set("current", true)
	return false

func _physics_process(_dt: float) -> bool:
	_tick += 1
	if _tick == JUMP_AT and not _jumped_once:
		_jumped_once = true
		_start_run(1)
	if _jumped_once and not _jumped_twice and _tick >= JUMP_AT + RUN_LEN:
		_jumped_twice = true
		_start_run(2)
	if _jumped_twice and _tick >= JUMP_AT + 2 * RUN_LEN:
		_report()
		quit()
		return false
	if _run > 0:
		_track()
	return false

func _start_run(n: int) -> void:
	var gm = get_root().get_node_or_null("GameManager")
	if gm == null:
		print("GUNREPRO: GameManager not found!")
		quit()
		return
	_player = gm.get("Player")
	print("GUNREPRO: === run ", n, " at tick ", _tick, " player=", _player)
	gm.call("DebugJumpToLevel", _jump)
	_run = n

func _track() -> void:
	var cs := current_scene
	if cs == null:
		return
	for child in cs.get_children():
		if not (child is RigidBody3D):
			continue
		if not child.name.begins_with("Bullet"):
			continue
		var id := child.get_instance_id()
		_known[id] = true
		_csv.store_string("%d,%d,%d,%.3f,%.3f,%.3f,%.2f,%d,%d\n" % [
			_run, _tick, id,
			child.global_position.x, child.global_position.y, child.global_position.z,
			child.linear_velocity.length(),
			1 if child.visible else 0,
			1 if child.is_inside_tree() else 0])
	if _player != null and _tick % 30 == 0:
		var pp: Vector3 = _player.global_position
		_csv.store_string("%d,%d,PLAYER,%.3f,%.3f,%.3f,,,\n" % [_run, _tick, pp.x, pp.y, pp.z])

func _report() -> void:
	var lines := 0
	# подсчёт уникальных пуль и мгновенных смертей по csv не делаем — анализ внешний
	print("GUNREPRO: done, ticks=", _tick)
