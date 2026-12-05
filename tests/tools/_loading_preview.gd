extends Node
## 抓取加载界面截图：确认地图缩略图与规则摘要都随所选对局正确显示。

const WINDOW_SIZE := Vector2i(1280, 800)


func _ready() -> void:
	await _capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	get_window().size = WINDOW_SIZE
	_配置对局()
	await get_tree().process_frame
	get_tree().change_scene_to_file("res://presentation/loading.tscn")
	while get_tree().current_scene == null or get_tree().current_scene.name != "Loading":
		await get_tree().process_frame
	var 加载页 := get_tree().current_scene
	var 进度条 := 加载页.get_node("%ProgressBar") as ProgressBar
	var 轮次 := 0
	while 进度条.value < 40.0 and 轮次 < 600:
		await get_tree().process_frame
		轮次 += 1
	await RenderingServer.frame_post_draw
	await _保存("loading.png")
	get_tree().quit(0)


func _配置对局() -> void:
	MatchSetup.config["map_width"] = 96
	MatchSetup.config["map_height"] = 96
	MatchSetup.config["map_type"] = MatchSetup.ISLANDS_MAP_TYPE
	MatchSetup.config["map_name"] = MatchSetup.ISLANDS_MAP_NAME
	MatchSetup.config["player_count"] = 2
	MatchSetup.config["starting_wood"] = 1000
	MatchSetup.config["starting_food"] = 500
	MatchSetup.config["starting_gold"] = 300
	MatchSetup.config["starting_stone"] = 400
	MatchSetup.config["starting_age"] = 1
	MatchSetup.config["visibility"] = MatchSetup.VISIBILITY_EXPLORED
	MatchSetup.config["victory_rules"] = MatchSetup.standard_victory_rules()
	MatchSetup.config["game_mode"] = MatchSetup.GAME_MODE_STANDARD


func _保存(file_name: String) -> void:
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	var path := _运行目录().path_join(file_name)
	image.save_png(path)
	print("SCREENSHOT %s %dx%d" % [path, image.get_width(), image.get_height()])


func _运行目录() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--run-directory="):
			return argument.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
