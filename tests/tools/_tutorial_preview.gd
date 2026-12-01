extends Node
## 抓教程局目标面板截图，用于 AOE-135 验收。


func _ready() -> void:
	_capture()


func _capture() -> void:
	MatchSetup.reset_config()
	MatchSetup.config["tutorial_id"] = "tutorial_valley"
	MatchSetup.config["map_name"] = "新手教程"
	MatchSetup.config["ai_difficulty"] = -1
	get_tree().change_scene_to_file("res://presentation/loading.tscn")
	var waited := 0
	var scene: Node = get_tree().current_scene
	while waited < 600:
		await get_tree().process_frame
		waited += 1
		scene = get_tree().current_scene
		if scene != null and scene.get("bridge") != null and scene.get("bridge").HasTutorial:
			break
	get_window().size = Vector2i(1440, 900)
	for frame in 60:
		await get_tree().process_frame
	var hud: Variant = scene.get_node("Hud")
	hud.call("open_objectives")
	for frame in 20:
		await get_tree().process_frame
	await _save("tutorial_objectives.png")
	get_tree().quit(0)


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
