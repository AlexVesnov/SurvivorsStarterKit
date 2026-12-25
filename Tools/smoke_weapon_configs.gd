extends SceneTree
## Этап 0: загрузка 24 конфигов ОМА без боевой сцены и симуляции баланса.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var smoke = load("res://Scripts/Diagnostics/WeaponConfigSmoke.cs").new()
	root.add_child(smoke)
