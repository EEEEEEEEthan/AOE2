extends Node
## 抓哨站与破坏者截图：三座哨站联网、城堡前待命破坏者，另含放置预览与城堡训练栏。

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
	bridge.call("StartOutpostPetardShowcase")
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
	camera.set("focus", Vector3(14.0, 0.0, 9.0))
	camera.set("ortho_size", 20.0)
	camera.call("refresh_view")
	controller.call("refresh")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save("outpost_petard_overview.png")

	var villager_id := _find_unit(bridge, -1)
	if villager_id >= 0:
		controller.get("selection").set_ids([villager_id])
		world.call("set_selection", [villager_id])
		controller.call("refresh")
		for frame in 3:
			await get_tree().process_frame
		# 走真实 HUD 入口：按下哨站按钮触发 build_requested，再摆到便于取景的格子上。
		var hud: Variant = demo.get_node("Hud")
		var outpost_button := _find_build_button(hud, int(bridge.BuildingTypeOutpost))
		outpost_button.pressed.emit()
		world.call("show_placement", int(bridge.BuildingTypeOutpost), 16, 6, true)
		controller.call("refresh")
		for frame in SETTLE_FRAMES:
			await get_tree().process_frame
		await _save("outpost_placement.png")
		world.call("hide_placement")

	var castle_id := _find_building(bridge, int(bridge.BuildingTypeCastle))
	if castle_id >= 0:
		controller.get("selection").set_ids([castle_id])
		world.call("set_selection", [castle_id])
		controller.call("refresh")
		camera.set("focus", Vector3(7.5, 0.0, 10.5))
		camera.set("ortho_size", 10.0)
		camera.call("refresh_view")
		for frame in SETTLE_FRAMES:
			await get_tree().process_frame
		await _save("petard_castle_train.png")
	get_tree().quit(0)


func _find_build_button(hud: Variant, building_type: int) -> Button:
	var grid: GridContainer = hud.get_node("%BuildGrid")
	for child in grid.get_children():
		if int(child.get_meta("building_type", -1)) == building_type:
			return child as Button
	return null


func _find_unit(bridge: Variant, unit_type: int) -> int:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam:
			continue
		if int(entity["kind"]) == int(bridge.KindVillager) \
			and int(entity["unit_type"]) == unit_type:
			return int(entity["id"])
	return -1


func _find_building(bridge: Variant, building_type: int) -> int:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam:
			continue
		if int(entity["kind"]) == int(bridge.KindBuilding) \
			and int(entity.get("building_type", -1)) == building_type:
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
