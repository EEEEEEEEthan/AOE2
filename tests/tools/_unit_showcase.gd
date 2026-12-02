extends Node
## 抓取全部兵种外观截图：陆上步兵/弓弩/骑兵/攻城，以及水面舰船与特殊单位。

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

	bridge.call("StartUnitShowcase")
	bridge.call("RevealAllVision")
	_reset_world(scene, bridge)
	camera.set("grid_width", 32.0)
	camera.set("grid_height", 20.0)
	camera.set("focus", Vector3(8.0, 0.0, 9.0))
	camera.set("ortho_size", 22.0)
	camera.call("refresh_view")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save("unit_showcase_land.png")

	camera.set("focus", Vector3(23.0, 0.0, 9.0))
	camera.set("ortho_size", 16.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("unit_showcase_ships.png")

	camera.set("focus", Vector3(6.0, 0.0, 16.5))
	camera.set("ortho_size", 10.0)
	camera.call("refresh_view")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("unit_showcase_special.png")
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
