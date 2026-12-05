# Диагностика: какие текстуры реально привязаны к слотам шейдера пола.
extends SceneTree

func _initialize() -> void:
	var packed: PackedScene = load("res://Prefabs/Arena/arena_ground_block2.tscn")
	var scene: Node = packed.instantiate()
	var mi: MeshInstance3D = scene.get_node("Surface") as MeshInstance3D
	var mat: ShaderMaterial = mi.get_surface_override_material(0) as ShaderMaterial
	if mat == null:
		mat = mi.mesh.surface_get_material(0) as ShaderMaterial
	for p in ["splat_mask", "marking", "asphalt_albedo", "pavement_albedo", "grass_albedo"]:
		var t: Resource = mat.get_shader_parameter(p)
		print(p, " -> ", t.resource_path if t != null else "NULL")
	var img: Image = (mat.get_shader_parameter("asphalt_albedo") as Texture2D).get_image()
	var px: Color = img.get_pixel(512, 512)
	print("asphalt_albedo pixel(512,512) = ", px)
	scene.queue_free()
	quit(0)
