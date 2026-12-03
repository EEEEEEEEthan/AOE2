extends Node
## 抓取「显示地图」效果对比：同一地图在普通战争迷雾与全部可见下的开局画面。

const MATCH_SCENE := "res://presentation/main.tscn"
const WARMUP_FRAMES := 45
const SETTLE_FRAMES := 20


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	get_window().size = Vector2i(1440, 900)
	await get_tree().process_frame
	await _start(0, "visibility_normal.png")
	await _start(2, "visibility_full.png")
	get_tree().quit(0)


func _start(visibility: int, file_name: String) -> void:
	MatchSetup.config["visibility"] = visibility
	get_tree().change_scene_to_file(MATCH_SCENE)
	for frame in 6:
		await get_tree().process_frame
	var scene := get_tree().current_scene
	var bridge: Variant = scene.get("bridge")
	var guard := 0
	while (bridge == null or not bridge.HasSession) and guard < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge")
		guard += 1
	var camera: Variant = scene.find_child("Camera3D", true, false)
	if camera != null:
		camera.set("focus", Vector3(32.0, 0.0, 32.0))
		camera.set("ortho_size", 70.0)
		camera.call("refresh_view")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save(file_name)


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
