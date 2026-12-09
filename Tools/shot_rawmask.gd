extends SceneTree
# Децидер: зелень на полу блока 2 — это альбедо из маски или свет SDFGI?
# Грузим splat_mask.png НАПРЯМУЮ (Image.load_from_file, вне импорт-кэша)
# и подменяем параметр шейдера в рантайме.
var _frames := 0
var _setup_done := false
var _scene: Node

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
	if _frames == 120:
		var gm = get_root().get_node_or_null("GameManager")
		if gm:
			gm.call("DebugJumpToLevel", 1)
	if _frames == 300:
		var img := Image.new()
		var err := img.load("Objects/Textures/Ground/Block2/splat_mask.png")
		print("RAW: load err=", err, " size=", img.get_size())
		var tex := ImageTexture.create_from_image(img)
		var surf: MeshInstance3D = get_root().find_child("Surface", true, false)
		# берём именно ВИДИМУЮ поверхность блока 2
		var grounds := get_root().find_children("Surface", "MeshInstance3D", true, false)
		for g in grounds:
			var n: Node3D = g
			var vis := true
			var p := n.get_parent()
			while p:
				if p is Node3D and not (p as Node3D).visible:
					vis = false
				p = p.get_parent()
			print("RAW: Surface vis=", vis, " path=", g.get_path())
			if vis:
				var mat: Material = g.get_surface_override_material(0)
				if mat is ShaderMaterial:
					(mat as ShaderMaterial).set_shader_parameter("splat_mask", tex)
					print("RAW: mask overridden on ", g.get_path())
	if _frames == 380:
		var shop = get_root().find_child("ShopView", true, false)
		if shop:
			shop.visible = false
		get_root().get_texture().get_image().save_png("C:/Temp/rawmask.png")
		print("RAW: saved")
		quit()
	return false
