extends SceneTree
# Проверка гипотезы: SDFGI выключен в пресете, включение ОДИН раз поздно
# (после перезагрузки сцены) -> пол должен быть светлым.
var _frames := 0
var _setup_done := false
var _scene: Node
var _env: Environment

func _initialize() -> void:
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)
	_scene.set("name", "MainScene")
	current_scene = _scene

func _process(_dt: float) -> bool:
	_frames += 1
	if not _setup_done:
		_setup_done = true
		var cam := Camera3D.new()
		get_root().add_child(cam)
		cam.set("global_position", Vector3(0, 28, 16))
		cam.set("rotation_degrees", Vector3(-55, 0, 0))
		cam.set("current", true)
		var we: WorldEnvironment = _scene.find_child("WorldEnvironment", true, false)
		_env = we.environment
		_env.sdfgi_enabled = false  # как будто в пресете off
	if _frames == 120:
		var gm = get_root().get_node_or_null("GameManager")
		if gm:
			gm.call("DebugJumpToLevel", 1)   # перезагрузка сцены на блок 2
	if _frames == 130:
		_env.sdfgi_enabled = false  # после ребейка-гона GameManager вернул on — глушим снова
	if _frames == 280:
		_env.sdfgi_enabled = true   # позднее первое включение
		print("LATE: sdfgi on at 280")
	if _frames == 450:
		var shop = get_root().find_child("ShopView", true, false)
		if shop:
			shop.visible = false
		get_root().get_texture().get_image().save_png("C:/Temp/late_on.png")
		print("LATE: saved")
		quit()
	return false
