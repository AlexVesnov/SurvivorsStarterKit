@tool
extends Node3D
## Превью калибровочных сцен врагов (Tools/enemy_calib/*.tscn).
## Модель играет клип ходьбы/бега (авто-выбор: run → walk → первый),
## freeze — пауза для спокойной подгонки оружия гизмо.
## Сокет BoneFollower3D следит за костью, как в игре: локальный трансформ
## оружия переносится в префаб без пересчёта.

## Пауза анимации.
@export var freeze := false

## Имя клипа (пусто — авто: run/walk/первый).
@export var clip := "":
	set(v):
		clip = v
		_apply_play()

var _anim: AnimationPlayer
var _resolved := ""


func _ready() -> void:
	_anim = _find_anim(get_node_or_null("Visual"))
	_resolve_clip()
	_apply_play()


func _process(_delta: float) -> void:
	if not is_inside_tree():
		return
	if freeze:
		if _anim and _anim.is_playing():
			_anim.pause()
		return
	if _anim != null and not _anim.is_playing() and _resolved != "":
		_anim.play(_resolved)


func _resolve_clip() -> void:
	_resolved = clip
	if _resolved != "" or _anim == null:
		return
	var run := ""
	var walk := ""
	var first := ""
	for a in _anim.get_animation_list():
		var n := String(a).to_lower()
		if first == "":
			first = a
		var is_hit := n.contains("hit") or n.contains("death") or n.contains("dying")
		if n.contains("run") and not is_hit and run == "":
			run = a
		if n.contains("walk") and not is_hit and walk == "":
			walk = a
	_resolved = run if run != "" else (walk if walk != "" else first)


func _apply_play() -> void:
	if not is_inside_tree() or _anim == null:
		return
	if _resolved != "" and _anim.has_animation(_resolved):
		_anim.play(_resolved)


func _find_anim(n: Node) -> AnimationPlayer:
	if n == null:
		return null
	if n is AnimationPlayer:
		return n
	for c in n.get_children():
		var s := _find_anim(c)
		if s:
			return s
	return null
