extends SceneTree
## Изолированный smoke многофазного общего взрыва без боя.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var smoke = load("res://Scripts/Diagnostics/ExplosionVfxSmoke.cs").new()
	root.add_child(smoke)
