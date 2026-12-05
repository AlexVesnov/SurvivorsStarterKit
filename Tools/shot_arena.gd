extends SceneTree
# Ракурсы арены: топ 390 м, парковка, парк, пруды (мир = −локаль арены).
var _frames := 0
var _cam: Camera3D

func _initialize():
	var ps = load("res://Prefabs/Arena/arena_block1.tscn")
	var wrapper := Node3D.new()
	get_root().add_child(wrapper)
	wrapper.add_child(ps.instantiate())
	_setup_cam(Vector3(0, 420, 0), -90.0, 1200.0)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sun.light_energy = 1.2
	get_root().add_child(sun)
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_SKY
	e.sky = Sky.new()
	e.sky.sky_material = ProceduralSkyMaterial.new()
	e.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	e.ambient_light_energy = 0.6
	env.environment = e
	get_root().add_child(env)

func _setup_cam(pos: Vector3, pitch: float, far: float) -> void:
	_cam = Camera3D.new()
	_cam.position = pos
	_cam.rotation_degrees = Vector3(pitch, 0, 0)
	_cam.far = far
	get_root().add_child(_cam)
	_cam.current = true

func _process(_dt: float) -> bool:
	_frames += 1
	if _frames == 12:
		get_root().get_texture().get_image().save_png("C:/Temp/v4_top.png")
		_setup_cam(Vector3(-38, 55, 38), -90.0, 400.0)
	if _frames == 24:
		get_root().get_texture().get_image().save_png("C:/Temp/v4_parking.png")
		_setup_cam(Vector3(10, 22, 18), -90.0, 400.0)
	if _frames == 36:
		get_root().get_texture().get_image().save_png("C:/Temp/v4_park.png")
		_setup_cam(Vector3(75.7, 70, 37.9), -90.0, 400.0)
	if _frames == 48:
		get_root().get_texture().get_image().save_png("C:/Temp/v4_pond1.png")
		_setup_cam(Vector3(41.4, 70, 77.9), -90.0, 400.0)
	if _frames == 60:
		get_root().get_texture().get_image().save_png("C:/Temp/v4_pond2.png")
		quit()
	return false
