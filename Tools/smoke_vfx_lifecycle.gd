extends SceneTree
## Точка запуска изолированного VFX lifecycle smoke без боя.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var smoke = load("res://Scripts/Diagnostics/VfxLifecycleSmoke.cs").new()
	root.add_child(smoke)
