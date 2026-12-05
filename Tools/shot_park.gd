extends SceneTree
var _frames := 0
var _cam: Camera3D
func _initialize():
    var ps = load("res://Prefabs/Arena/arena_block1.tscn")
    var r = ps.instantiate()
    get_root().add_child(r)
    _cam = Camera3D.new()
    _cam.position = Vector3(-15, 7, 3)
    _cam.rotation_degrees = Vector3(-25, 0, 0)
    _cam.far = 300
    get_root().add_child(_cam)
    _cam.current = true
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
        get_root().get_texture().get_image().save_png("C:/Temp/block1_gate.png")
        quit()
    return false
