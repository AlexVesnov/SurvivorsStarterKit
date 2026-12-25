@tool
extends Node3D
## Сцена подгонки рук/гатлинга Crime King (Tools/ck_calib.tscn).
## Модель ходит (клип walk) как в игре; freeze — пауза на середине шага.
## HandR/HandL — СВОБОДНЫЕ сферы-маркеры: поставь их туда, где должны
## оказаться кисти рук. Gatling — свободная модель оружия: размести как
## надо. Сохрани сцену (Ctrl+S) — агент вычитает трансформы из файла,
## пересчитает кватернионы рук в Blender и зашьёт калибровку в префаб.

## Пауза анимации (удобно резать позу). Руки босса запинены — поза
## остаётся как в игре.
@export var freeze := false

var _anim: AnimationPlayer
var _t := 0.0

const FREEZE_PHASE := 0.4


func _ready() -> void:
	_anim = _find_anim(get_node_or_null("Boss"))
	_apply_play()


func _process(delta: float) -> void:
	if not is_inside_tree():
		return
	if freeze:
		if _anim and _anim.is_playing():
			_anim.pause()
		return
	# Импортированные клипы GLB не зациклены — перезапускаем, как в игре.
	_t += delta
	if _anim != null and not _anim.is_playing() and _anim.has_animation("walk"):
		_anim.play("walk")


func _apply_play() -> void:
	if _anim != null and _anim.has_animation("walk"):
		_anim.play("walk")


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
