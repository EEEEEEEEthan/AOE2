extends Node
## 抓战役选择界面截图，用于 AOE-135 验收。


func _ready() -> void:
	_capture.call_deferred()


func _capture() -> void:
	await get_tree().process_frame
	get_tree().change_scene_to_file("res://presentation/战役.tscn")
	for frame in 40:
		await get_tree().process_frame
	get_window().size = Vector2i(1440, 900)
	for frame in 10:
		await get_tree().process_frame
	await _save("campaign_menu.png")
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
