extends SceneTree
## Запуск изолированного VFX-04 smoke для «Грома», без боевой сцены.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var smoke = load("res://Scripts/Diagnostics/GromVfxSmoke.cs").new()
	root.add_child(smoke)
