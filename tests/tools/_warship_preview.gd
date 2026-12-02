extends Node
## 抓海战多舰种截图：码头训练栏与水面舰队（战舰 / 喷火船 / 爆破船）。
## 自行载入 demo 场景，再切换到海战演示局，避免依赖当前主场景是哪一张。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 30
const KIND_UNIT := 0
const KIND_BUILDING := 8
const UNIT_FIRE_SHIP := -8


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
	bridge.call("StartFleetShowcase")
	# 冻结演示局，避免截图前舰队交火导致红方被歼灭而弹出结算面板。
	demo.set_process(false)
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
	camera.set("focus", Vector3(19.0, 0.0, 12.0))
	camera.set("ortho_size", 24.0)
	camera.call("refresh_view")
	controller.call("refresh")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame

	_add_ship_labels(world, bridge)
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("fleet_overview.png")

	camera.set("focus", Vector3(12.5, 0.0, 12.0))
	camera.set("ortho_size", 10.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("fleet_three_kinds.png")
	get_tree().quit(0)


func _add_ship_labels(world: Variant, bridge: Variant) -> void:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam:
			continue
		if int(entity["kind"]) != KIND_UNIT:
			continue
		var label := Label3D.new()
		label.text = str(bridge.UnitName(int(entity["unit_type"])))
		label.font_size = 64
		label.pixel_size = 0.006
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.no_depth_test = true
		label.outline_size = 16
		label.outline_modulate = Color(0.05, 0.05, 0.08, 1.0)
		label.modulate = Color(1.0, 0.92, 0.55, 1.0)
		label.position = Vector3(float(entity["x"]), 1.6, float(entity["y"]))
		world.add_child(label)


func _select(controller: Variant, world: Variant, id: int) -> void:
	controller.get("selection").set_ids([id])
	world.call("set_selection", [id])
	controller.call("refresh")


func _find_kind(bridge: Variant, kind: int) -> Dictionary:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) == bridge.MyTeam and int(entity["kind"]) == kind:
			return entity
	return {}


func _find_unit(bridge: Variant, unit_type: int) -> Dictionary:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam:
			continue
		if int(entity["kind"]) == KIND_UNIT and int(entity["unit_type"]) == unit_type:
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
