extends Camera3D
## Debug-режим осмотра (22.10) — калибровка оружия/анимаций врагов.
## F6 — отцепить камеру от игрока и летать свободно (WASD — горизонтально
## относительно взгляда, QE — вверх/вниз мира, колесо мыши — скорость).
## F6 повторно — вернуть камеру игроку в исходную позицию.
## F7 — пауза дерева сцен (враги и анимации замирают в кадре),
## F7 повторно — продолжить. ProcessMode Always — работает во время паузы.

var _detached := false
var _parent: Node3D
var _local_rest: Transform3D
var _speed := 8.0


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_parent = get_parent() as Node3D
	_local_rest = transform


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_F6:
			_toggle_detach()
		elif event.keycode == KEY_F7:
			get_tree().paused = not get_tree().paused
	elif _detached and event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP:
			_speed = minf(_speed * 1.25, 80.0)
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_speed = maxf(_speed / 1.25, 0.4)


func _toggle_detach() -> void:
	if _detached:
		var gt := global_transform
		_parent.add_child(self)
		transform = _local_rest
		_detached = false
	else:
		var gt := global_transform
		get_tree().current_scene.add_child(self)
		global_transform = gt
		_detached = true


func _process(delta: float) -> void:
	if not _detached:
		return
	var dir := Vector3.ZERO
	if Input.is_key_pressed(KEY_W):
		dir -= basis.z
	if Input.is_key_pressed(KEY_S):
		dir += basis.z
	if Input.is_key_pressed(KEY_A):
		dir -= basis.x
	if Input.is_key_pressed(KEY_D):
		dir += basis.x
	if Input.is_key_pressed(KEY_Q):
		dir.y -= 1.0
	if Input.is_key_pressed(KEY_E):
		dir.y += 1.0
	if dir != Vector3.ZERO:
		global_position += dir.normalized() * _speed * delta
