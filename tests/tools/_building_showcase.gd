extends Node
## 抓取建筑按类型表现的关键截图：双方各一排六种建筑，以及生成地图的起始基地。

const SEED := 20261127
const PLAYERS := 2
const WARMUP_FRAMES := 90
const SETTLE_FRAMES := 25


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	var scene := get_tree().current_scene
	var bridge: Variant = scene.get("bridge")
	while bridge == null and waited < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge")
		waited += 1

	var camera: Variant = scene.find_child("Camera3D", true, false)

	bridge.call("StartBuildingShowcase")
	bridge.call("RevealAllVision")
	_reset_world(scene, bridge)
	camera.set("grid_width", 90.0)
	camera.set("grid_height", 18.0)
	camera.set("focus", Vector3(13.0, 0.0, 6.5))
	camera.set("ortho_size", 24.0)
	camera.call("refresh_view")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save("building_showcase.png")

	camera.set("focus", Vector3(13.0, 0.0, 3.8))
	camera.set("ortho_size", 12.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("building_showcase_team_blue.png")

	camera.set("focus", Vector3(13.0, 0.0, 9.5))
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("building_showcase_team_red.png")

	camera.set("focus", Vector3(24.0, 0.0, 2.0))
	camera.set("ortho_size", 8.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("building_showcase_walls_closed.png")

	camera.set("focus", Vector3(24.0, 0.0, 8.0))
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("building_showcase_walls_open.png")

	camera.set("focus", Vector3(66.0, 0.0, 9.0))
	camera.set("ortho_size", 22.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("building_showcase_extra.png")

	camera.set("focus", Vector3(84.0, 0.0, 7.0))
	camera.set("ortho_size", 12.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("building_showcase_dock.png")

	bridge.call("StartGeneratedMatch", SEED, PLAYERS, 0, -1, PackedInt32Array())
	bridge.call("RevealAllVision")
	_reset_world(scene, bridge)
	var width := float(bridge.GridWidth)
	var height := float(bridge.GridHeight)
	camera.set("grid_width", width)
	camera.set("grid_height", height)
	camera.set("focus", Vector3(width * 0.25, 0.0, height * 0.5))
	camera.set("ortho_size", 16.0)
	camera.call("refresh_view")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save("building_generated_base.png")
	get_tree().quit(0)


func _reset_world(scene: Node, bridge: Variant) -> void:
	var world: Node3D = scene.find_child("WorldView", true, false)
	for child in world.get_children():
		child.free()
	world.set("_units", {})
	world.set("_单位批次表", {})
	world.build_terrain(bridge)
	world.refresh(bridge)
	var fog: Variant = world.get("_fog")
	if fog != null:
		fog.visible = false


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
