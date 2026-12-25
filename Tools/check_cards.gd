extends SceneTree

## Валидация после интеграции карточек: конфиги оружия/предметов,
## арты (UI/WeaponArt), иконки (UI/Icons), префаб карточки апгрейда.

func _init() -> void:
	var errors: Array[String] = []

	# 1. Все конфиги оружия грузятся.
	var wdir := DirAccess.open("res://Resources/Weapons")
	if wdir == null:
		errors.append("НЕТ ПАПКИ Resources/Weapons")
	else:
		var n := 0
		for f in wdir.get_files():
			if f.ends_with(".tres"):
				var r := load("res://Resources/Weapons/" + f)
				if r == null:
					errors.append("WEAPON LOAD FAIL: " + f)
				else:
					n += 1
		print("WEAPON CONFIGS OK: ", n)

	# 2. Арты оружия на месте + грузятся.
	var adir := DirAccess.open("res://UI/WeaponArt")
	var arts := 0
	if adir == null:
		errors.append("НЕТ ПАПКИ UI/WeaponArt")
	else:
		for f in adir.get_files():
			if f.ends_with(".png"):
				arts += 1
				var t := load("res://UI/WeaponArt/" + f)
				if t == null:
					errors.append("ART LOAD FAIL: " + f)
	print("WEAPON ARTS: ", arts)

	# 3. Иконки предметов на месте + грузятся.
	var idir := DirAccess.open("res://UI/Icons")
	var icons := 0
	if idir == null:
		errors.append("НЕТ ПАПКИ UI/Icons")
	else:
		for f in idir.get_files():
			if f.ends_with(".png"):
				icons += 1
				var t := load("res://UI/Icons/" + f)
				if t == null:
					errors.append("ICON LOAD FAIL: " + f)
	print("ITEM ICONS: ", icons)

	# 4. Каталог предметов + у каждого есть иконка.
	var shop := load("res://Resources/Economy/shop_data.tres")
	if shop == null:
		errors.append("shop_data.tres НЕ ЗАГРУЖАЕТСЯ")
	else:
		var catalog = shop.get("ItemCatalog")
		var noid := 0
		for it in catalog:
			if it == null:
				continue
			var iid: String = it.get("ItemId")
			if not ResourceLoader.exists("res://UI/Icons/" + iid + ".png"):
				noid += 1
				errors.append("НЕТ ИКОНКИ: " + iid)
		print("ITEMS WITHOUT ICON: ", noid)

	# 5. Префаб карточки выбора.
	if load("res://Prefabs/UI/powerup_block.tscn") == null:
		errors.append("powerup_block.tscn НЕ ЗАГРУЖАЕТСЯ")

	if errors.is_empty():
		print("ALL CHECKS PASSED")
	else:
		for e in errors:
			printerr("ERROR: ", e)
	quit(0 if errors.is_empty() else 1)
