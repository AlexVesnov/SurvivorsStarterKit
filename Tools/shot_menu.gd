extends SceneTree
## Снимок главного меню в PNG. Оконный запуск (headless не рендерит):
##   godot -s Tools/shot_menu.gd -- --out C:/tmp/menu_shot.png [--wait N]

var _out := "C:\\tmp\\menu_shot.png"
var _wait_frames := 30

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
			_:
				i += 1
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Scenes/main_menu.tscn")
	if packed == null:
		print("SHOT ERROR: main_menu.tscn не загрузился")
		quit(1)
		return
	root.add_child(packed.instantiate())
	for n in _wait_frames:
		await process_frame
	await process_frame
	var img := root.get_texture().get_image()
	if img == null:
		print("SHOT ERROR: кадр не получен")
		quit(1)
		return
	img.save_png(_out)
	print("SHOT OK: ", _out)
	quit(0)
