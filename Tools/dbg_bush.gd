extends SceneTree
# Рендер куста/травы напрямую из GLB для проверки UV после декимации.
var _frames := 0
var _path := "res://Objects/Models/Environment/City_Block1/env_green_grass1.glb"

func _initialize():
	var ps = load(_path)
	var inst = ps.instantiate()
	get_root().add_child(inst)
	var cam := Camera3D.new()
	cam.position = Vector3(1.2, 1.0, 1.2)
	cam.rotation_degrees = Vector3(-30, 45, 0)
	cam.far = 100
	get_root().add_child(cam)
	cam.current = true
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

func _process(_dt: float) -> bool:
	_frames += 1
	if _frames == 12:
		get_root().get_texture().get_image().save_png("C:/Temp/bush_check.png")
		quit()
	return false
