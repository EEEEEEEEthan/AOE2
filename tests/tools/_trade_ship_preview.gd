extends Node
## 抓海上贸易截图：海峡两岸各一座码头，两艘贸易船在往返路线上，选中一艘展示名称与路线。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 20
const KIND_TRADE_SHIP := 12


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	var scene := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	var bridge: Variant = scene.get("bridge")
	while bridge == null and waited < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge")
		waited += 1
	var controller: Variant = scene.get_node("BattleController")
	var world: Variant = scene.get_node("WorldView")
	var camera: Variant = scene.get_node("Camera3D")
	bridge.call("StartTradeShowcase")
	bridge.call("RevealAllVision")
	for child in world.get_children():
		child.free()
	world.set("_units", {})
	world.set("_unit_meshes", {})
	world.call("build_terrain", bridge)
	world.call("refresh", bridge)
	var fog: Variant = world.get("_fog")
	if fog != null:
		fog.visible = false
	camera.set("grid_width", 44.0)
	camera.set("grid_height", 20.0)
	camera.set("focus", Vector3(20.0, 0.0, 9.0))
	camera.set("ortho_size", 24.0)
	camera.call("refresh_view")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	var ship := _find_trade_ship(bridge)
	if not ship.is_empty():
		controller.get("selection").set_ids([int(ship["id"])])
		world.call("set_selection", [int(ship["id"])])
		controller.call("refresh")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("trade_ship.png")
	get_tree().quit(0)


func _find_trade_ship(bridge: Variant) -> Dictionary:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) == bridge.MyTeam and int(entity["kind"]) == KIND_TRADE_SHIP:
			return entity
	return {}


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
