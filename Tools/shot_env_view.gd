extends SceneTree
## Снимок окружения с произвольной точки: герой телепортируется в заданную
## мировую точку, игровая камера (C#-контроллер) сама доезжает до него,
## SDFGI-зонды обновляются, кадр сохраняется.
##   godot -s Tools/shot_env_view.gd -- --out C:/tmp/pond.png [--x -52] [--z 45]
##     [--wait 40] [--noenv] [--noshadow] [--nosdfgi]
## Создано 24.11 для проверки пруда парка и перекрытия дорог.
## Важно: камеру напрямую двигать бесполезно — контроллер каждый кадр
## возвращает её к герою (выяснено 24.11 при съёмке пруда).

var _out := "C:\\tmp\\env_view.png"
var _cx := -52.0
var _cz := 45.0
var _wait_frames := 40
var _noshadow := false
var _noenv := false
var _nosdfgi := false
var _block := 0


func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		match args[i]:
			"--out":
				_out = args[i + 1]
				i += 2
			"--x":
				_cx = float(args[i + 1])
				i += 2
			"--z":
				_cz = float(args[i + 1])
				i += 2
			"--wait":
				_wait_frames = int(args[i + 1])
				i += 2
			"--noshadow":
				_noshadow = true
				i += 1
			"--noenv":
				_noenv = true
				i += 1
			"--nosdfgi":
				_nosdfgi = true
				i += 1
			"--block":
				_block = int(args[i + 1])
				i += 2
			_:
				i += 1
	call_deferred("_run")


func _run() -> void:
	var packed: PackedScene = load("res://Scenes/main_scene.tscn")
	if packed == null:
		print("SHOT ERROR: Scenes/main_scene.tscn не загрузился")
		quit(1)
		return
	var scene := packed.instantiate()
	root.add_child(scene)

	var hud: Node = scene.get_node_or_null("HUD")
	if hud != null:
		hud.visible = false
	if _noenv:
		var env: Node = scene.get_node_or_null("ArenaBlock1")
		if env != null:
			env.visible = false
	if _noshadow:
		for l in scene.find_children("*", "DirectionalLight3D", true, false):
			(l as DirectionalLight3D).shadow_enabled = false
	if _nosdfgi:
		var we := scene.get_node_or_null("WorldEnvironment") as WorldEnvironment
		if we != null:
			var e := we.environment
			e.sdfgi_enabled = false
			e.ssao_enabled = false
			e.ssil_enabled = false
	# --block применяется перед снимком (см. _apply_block ниже)

	var player: Node3D = scene.get_node_or_null("Player") as Node3D
	if player == null:
		print("SHOT ERROR: Player не найден")
		quit(1)
		return
	player.global_position = Vector3(_cx, 0, _cz)

	# прогоняем кадры: камера догоняет героя, SDFGI-каскады едут следом
	# (~2 с на обновление зондов — иначе зона чёрная)
	for i in range(_wait_frames + 120):
		paused = false
		await process_frame

	# переключение блока — ПОСЛЕ прогона кадров: GameManager-автолоад
	# применяет ArenaBlock из level_chain в _Ready/первых кадрах и иначе
	# перетирает наш выбор (выяснено 24.11 при съёмке фиксов порта).
	if _block > 0:
		_apply_block(scene)
		# видимость применяется рендер-сервером на следующем кадре —
		# без ожидания в кадр попадает прежняя геометрия
		paused = false
		await process_frame

	var img := root.get_viewport().get_texture().get_image()
	img.save_png(_out)
	print("SHOT saved=", _out, " player=", player.global_position)
	quit(0)


func _apply_block(scene: Node) -> void:
	var b1 := _block <= 1
	for n in ["ArenaBlock1"]:
		var nd: Node3D = scene.get_node_or_null(n) as Node3D
		if nd != null:
			nd.visible = b1
	for n in ["ArenaBlock2"]:
		var nd2: Node3D = scene.get_node_or_null(n) as Node3D
		if nd2 != null:
			nd2.visible = not b1
