extends SceneTree

## Быстрая проверка: файлы артов/иконок реально лежат и читаются как PNG
## (Image.load_from_file — без ресурсного импорта, который в headless
## недоступен для новых файлов без .import).

func _init() -> void:
	var errors: Array[String] = []
	for folder in ["res://UI/WeaponArt", "res://UI/Icons"]:
		var dir := DirAccess.open(folder)
		if dir == null:
			errors.append("НЕТ ПАПКИ: " + folder)
			continue
		var n := 0
		for f in dir.get_files():
			if not f.ends_with(".png"):
				continue
			n += 1
			var img := Image.load_from_file(folder + "/" + f)
			if img == null or img.is_empty():
				errors.append("PNG НЕ ЧИТАЕТСЯ: " + folder + "/" + f)
		print(folder, ": ", n, " png")
	if errors.is_empty():
		print("ALL FILES OK")
	else:
		for e in errors:
			printerr("ERROR: ", e)
	quit(0 if errors.is_empty() else 1)
