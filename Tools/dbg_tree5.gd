extends SceneTree
# Проверка фикса дерева через ВЛОЖЕННЫЙ инстанс (имитация main_scene):
# wrapper Node3D -> arena_block1. Если оверрайд материала выживает — баг обойдён.
var _frames := 0
var _report := ""
var _cam: Camera3D

func _initialize():
	var ps = load("res://Prefabs/Arena/arena_block1.tscn")
	var wrapper := Node3D.new()
	get_root().add_child(wrapper)
	var arena = ps.instantiate()
	wrapper.add_child(arena)

	var mi: MeshInstance3D = arena.get_node("EnvironmentBlock1/env_tree1_1/Model")
	_report += "class=%s " % mi.get_class()
	_report += "mesh=%s " % ("yes" if mi.mesh != null else "NO")
	var m: Material = mi.get_surface_override_material(0)
	if m == null:
		m = mi.material_override
	_report += "override=%s " % ("yes" if m != null else "NO")
	if m is StandardMaterial3D:
		_report += "tex=%s " % ("yes" if m.albedo_texture != null else "NO")

	_cam_setup()
	_light_setup()

func _cam_setup() -> void:
	_cam = Camera3D.new()
	_cam.position = Vector3(0, 420, 0)
	_cam.rotation_degrees = Vector3(-90, 0, 0)
	_cam.far = 1200
	get_root().add_child(_cam)
	_cam.current = true

func _light_setup() -> void:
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

func _cam2() -> void:
	_cam.position = Vector3(-38, 55, 38)
	_cam.rotation_degrees = Vector3(-90, 0, 0)

func _process(_dt: float) -> bool:
	_frames += 1
	if _frames == 2:
		print("TREECHECK ", _report)
	if _frames == 12:
		get_root().get_texture().get_image().save_png("C:/Temp/ground_top.png")
	if _frames == 24:
		_cam2()
	if _frames == 36:
		get_root().get_texture().get_image().save_png("C:/Temp/ground_park.png")
		quit()
	return false
