extends SceneTree
## Снимок главной сцены в PNG. Требует ОКОННЫЙ запуск (headless не рендерит):
##   godot -s Tools/shot_scene.gd -- --out C:/tmp/shot.png [--wait N] [--play]
## --wait N — кадров ожидания после старта (по умолчанию 40).
## По умолчанию стартовый экран и HUD убираются (чистая арена). С --play
## «Гром» нажимается — реальный старт забега (бой; при большом --wait
## уровень пройдёт и откроется магазин).
## Создано 16.11, проверено на арене-квартале.

var _out := "C:\\tmp\\arena_shot.png"
var _wait_frames := 40
var _play := false
var _no_env := false

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		match args[i]:
			"--out":
				_out = args[i + 1]
				i += 2
			"--wait":
				_wait_frames = int(args[i + 1])
				i += 2
			"--play":
				_play = true
				i += 1
			"--no-env":
				_no_env = true
				i += 1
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

	# GameManager (автолоад) лениво зовёт ResolveHud из _PhysicsProcess и
	# добавляет StartWeaponView в узел HUD; экран в _Ready ставит дерево
	# на паузу. Поэтому: (1) паузу снимаем КАЖДЫЙ кадр — иначе process_frame
	# перестаёт идти и скрипт виснет; (2) не ищем экран по имени — надёжнее
	# скрыть весь слой HUD (экран — его потомок) либо нажать «Гром» среди
	# его кнопок.
	if _no_env:
		var env: Node = scene.get_node_or_null("ArenaBlock1")
		if env != null:
			env.visible = false
	var hud: Node = scene.get_node_or_null("HUD")
	var handled := false
	for i in range(_wait_frames + 120):
		paused = false
		if not handled and hud != null:
			if _play:
				for b in hud.find_children("*", "Button", true, false):
					if b is Button and b.text.contains("Гром"):
						b.emit_signal("pressed")
						handled = true
						break
			else:
				# Чистый вид арены: весь 2D-интерфейс разом (HUD + экран,
				# который появится позже — он потомок HUD и тоже скроется).
				hud.set("visible", false)
				handled = true
		await process_frame
	await process_frame

	var img := root.get_texture().get_image()
	var err := img.save_png(_out)
	print("SHOT saved=%s err=%s size=%dx%d" % [_out, err, img.get_width(), img.get_height()])
	quit(0 if err == OK else 1)
