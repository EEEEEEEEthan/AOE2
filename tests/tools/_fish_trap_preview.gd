extends Node
## 抓捕鱼陷阱截图：水面上两张已完工渔网与正在采集的渔船，码头作为食物投放点。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 30


func _ready() -> void:
	_capture()


func _capture() -> void:
	var old_scene := get_tree().current_scene
	if old_scene != null:
		old_scene.queue_free()
		await get_tree().process_frame
	var demo := (load("res://presentation/demo.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(demo)
	get_tree().current_scene = demo
	for frame in 5:
		await get_tree().process_frame
	get_window().size = Vector2i(1440, 900)

	var bridge: Variant = demo.get("bridge")
	var controller: Variant = demo.get_node("BattleController")
	var world: Variant = demo.get_node("WorldView")
	var camera: Variant = demo.get_node("Camera3D")
	bridge.call("StartFishTrapShowcase")
	bridge.call("RevealAllVision")
	for child in world.get_children():
		child.free()
	world.set("_units", {})
	world.set("_单位批次表", {})
	world.call("build_terrain", bridge)
	world.call("refresh", bridge)
	var fog: Variant = world.get("_fog")
	if fog != null:
		fog.visible = false
	camera.set("grid_width", 40.0)
	camera.set("grid_height", 24.0)
	camera.set("focus", Vector3(13.0, 0.0, 11.5))
	camera.set("ortho_size", 18.0)
	camera.call("refresh_view")
	controller.call("refresh")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save("fish_trap_overview.png")

	var ship_id := _find_fishing_ship(bridge)
	if ship_id >= 0:
		controller.get("selection").set_ids([ship_id])
		world.call("set_selection", [ship_id])
		world.call("show_placement", int(bridge.BuildingTypeFishTrap), 17, 10, true)
		controller.call("refresh")
		for frame in SETTLE_FRAMES:
			await get_tree().process_frame
		await _save("fish_trap_placement.png")
		world.call("hide_placement")

	camera.set("focus", Vector3(12.5, 0.0, 11.5))
	camera.set("ortho_size", 9.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("fish_trap_closeup.png")
	get_tree().quit(0)


func _find_fishing_ship(bridge: Variant) -> int:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam:
			continue
		if int(entity["kind"]) == int(bridge.KindVillager) \
			and int(entity["unit_type"]) == int(bridge.UnitTypeFishingShip):
			return int(entity["id"])
	return -1


func _save(file_name: String) -> void:
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	var path := _run_directory().path_join(file_name)
	image.save_png(path)
	print("SCREENSHOT %s %dx%d" % [path, image.get_width(), image.get_height()])


func _run_directory() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--run-directory="):
			return argument.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
