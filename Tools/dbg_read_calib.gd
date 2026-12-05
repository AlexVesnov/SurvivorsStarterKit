extends SceneTree
## Полный съём калибровки всех модулей ОМА из сцены.

func _dump(sc: Node, path: String) -> void:
	var m: Node3D = sc.get_node(path)
	var b: Basis = m.transform.basis
	var s := b.get_scale()
	var e: Vector3 = b.orthonormalized().get_euler() * 180.0 / PI
	print(path, " pos=", m.transform.origin, " rot=", e, " scale=", s)

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	await process_frame
	await process_frame
	# руки
	_dump(sc, "Sockets/HandL/grom_L")
	_dump(sc, "Sockets/HandR/grom_R")
	_dump(sc, "Sockets/HandL/myasorubka_L")
	_dump(sc, "Sockets/HandR/myasorubka_R")
	_dump(sc, "Sockets/HandL/titan_blades_L")
	_dump(sc, "Sockets/HandR/titan_blades_R")
	_dump(sc, "Sockets/HandL/electro_sabres_L")
	_dump(sc, "Sockets/HandR/electro_sabres_R")
	_dump(sc, "Sockets/HandL/repulsory_L")
	_dump(sc, "Sockets/HandR/repulsory_R")
	_dump(sc, "Sockets/HandL/plazma_igly_L")
	_dump(sc, "Sockets/HandR/plazma_igly_R")
	# плечи
	_dump(sc, "Sockets/ShoulderL/dalnoboy_L")
	_dump(sc, "Sockets/ShoulderR/dalnoboy_R")
	_dump(sc, "Sockets/ShoulderL/krio_blaster_L")
	_dump(sc, "Sockets/ShoulderR/krio_blaster_R")
	_dump(sc, "Sockets/ShoulderL/kuvarda_L")
	_dump(sc, "Sockets/ShoulderR/kuvarda_R")
	_dump(sc, "Sockets/ShoulderL/relsotron_L")
	_dump(sc, "Sockets/ShoulderR/relsotron_R")
	_dump(sc, "Sockets/ShoulderL/chain_blades_L")
	_dump(sc, "Sockets/ShoulderR/chain_blades_R")
	_dump(sc, "Sockets/ShoulderL/plasmatron_L")
	_dump(sc, "Sockets/ShoulderR/plasmatron_R")
	# диски (локально относительно chain_blades)
	_dump(sc, "Sockets/ShoulderL/chain_blades_L/chain_blades_disc_L")
	_dump(sc, "Sockets/ShoulderR/chain_blades_R/chain_blades_disc_R")
	# спина
	_dump(sc, "Sockets/Back/zalp_B")
	_dump(sc, "Sockets/Back/tolchok_B")
	_dump(sc, "Sockets/Back/emi_morta_B")
	# спинное крепление + оружие на нём
	_dump(sc, "Sockets/Mount/wpn_back_mount")
	_dump(sc, "Sockets/Mount/wpn_back_mount/cyclon_B")
	_dump(sc, "Sockets/Mount/wpn_back_mount/plazmagan_B")
	quit(0)
