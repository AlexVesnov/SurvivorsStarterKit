extends SceneTree
# FX-2 (06.12): превью боевых эффектов. Стартуем забег, выдаём герою
# огнестрел (Гром), гранатомёт (Кувалда) и цепную молнию, делаем скриншоты
# боя. Скриншотим ТОЛЬКО когда в кадре есть пуля или FxBurst (взрыв/
# вспышка/дульный огонь) — трассер живёт доли секунды, случайные кадры
# его не ловят.
# Оконный запуск (headless не рендерит):
#   Godot -s Tools/fx_preview.gd
# Скриншоты: C:/Temp/fx_prev_NN.png (полное разрешение).
var _scene: Node
var _frames := 0
var _started := false
var _armed := false
var _last_next_press := -100
var _last_shot := -10
var _shots := 0
var _dumped := false
var _max_bullets := 0
var _start_frame := 0
var _arm_frame := 0

func _initialize() -> void:
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)

func _process(_dt: float) -> bool:
	_frames += 1
	paused = false # экраны ставят паузу — снимаем каждый кадр
	# Сцена открывается на магазине между уровнями, магазин уровня
	# встаёт поверх боя. Кнопки ищем от корня (магазин может быть
	# вне _scene), «ДАЛЕЕ» — и на старте, и в магазине.
	var root := get_root()
	for b in root.find_children("*", "Button", true, false):
		if b is Button and b.text.strip_edges().begins_with("ДАЛЕЕ") and b.visible:
			if _frames - _last_next_press >= 40:
				print("FXPREV: pressed ДАЛЕЕ at f", _frames)
				b.emit_signal("pressed")
				_last_next_press = _frames
				if not _started:
					_started = true
					_start_frame = _frames
			break
	if _started and not _armed and _frames > _start_frame + 180:
		_arm()
	if _armed:
		if not _dumped and _frames > _arm_frame + 90:
			_dumped = true
			var player = _scene.find_child("Player", true, false)
			if player:
				var names := []
				for c in player.get_children():
					names.append(c.name)
				print("FXPREV: player children: ", names)
			else:
				print("FXPREV: PLAYER NOT FOUND")
		var nb := _count("Bullet", "RigidBody3D")
		var nf := _count("FxBurst", "Node3D")
		_max_bullets = max(_max_bullets, nb)
		if _frames % 60 == 0:
			print("FXPREV: f", _frames, " maxBullets30=", _max_bullets, " fxNow=", nf)
			_max_bullets = 0
		if (nb > 0 or nf > 0) and _frames - _last_shot >= 2:
			_last_shot = _frames
			_shots += 1
			get_root().get_texture().get_image().save_png(
				"C:/Temp/fx_prev_%02d.png" % _shots)
			if _shots >= 60 or _frames > _arm_frame + 3600:
				print("FXPREV: done, ", _shots, " shots")
				quit()
	return false

func _count(prefix: String, type_: String) -> int:
	var c := 0
	for n in get_root().find_children("*", type_, true, false):
		if n.name.begins_with(prefix):
			c += 1
	return c

func _arm() -> void:
	var player = _scene.find_child("Player", true, false)
	if player == null:
		return # игрок ещё не заспавнился — подождём следующего кадра
	for p in ["res://Prefabs/Powerups/grom.tscn",
			"res://Prefabs/Powerups/kuvarda.tscn",
			"res://Prefabs/Powerups/chain_lightning.tscn"]:
		var sc := load(p)
		if sc != null:
			player.add_child(sc.instantiate())
	_armed = true
	_arm_frame = _frames
	print("FXPREV: armed at frame ", _frames)
