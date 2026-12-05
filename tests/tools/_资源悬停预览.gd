extends Node
## 顶栏资源悬停预览：给四个资源标签灌入示例经济统计并抓取悬停提示。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 90


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	if get_tree().current_scene.get("bridge") == null:
		await get_tree().change_scene_to_file("res://presentation/main.tscn")
		await get_tree().process_frame
		await get_tree().process_frame
	var scene := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	var bridge: Variant = scene.get("bridge")
	while bridge == null and waited < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge")
		waited += 1
	var controller: Variant = scene.get_node("BattleController")
	var hud: Variant = scene.get_node("Hud")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	scene.set_process(false)
	controller.set_process(false)
	controller.set_physics_process(false)
	var player: Dictionary = {}
	for 条目: Dictionary in bridge.PlayerStates():
		if int(条目["team"]) == bridge.MyTeam:
			player = 条目.duplicate()
	player["wood_gatherers"] = 6
	player["food_gatherers"] = 4
	player["gold_gatherers"] = 3
	player["stone_gatherers"] = 1
	player["wood_gather_rate"] = 60
	player["food_gather_rate"] = 45
	player["gold_gather_rate"] = 30
	player["stone_gather_rate"] = 10
	hud.call("_更新顶栏", player, 3750)
	await _悬停并保存(scene, hud, "%木材数值", "resource_tooltip_wood.png")
	await _悬停并保存(scene, hud, "%食物数值", "resource_tooltip_food.png")
	get_tree().quit(0)


func _悬停并保存(scene: Node, hud: Variant, 节点名: String, 文件名: String) -> void:
	var 标签: Control = scene.get_node(节点名)
	var 中心 := 标签.get_global_rect().get_center()
	Input.warp_mouse(中心)
	var 移动 := InputEventMouseMotion.new()
	移动.position = 中心
	移动.global_position = 中心
	Input.parse_input_event(移动)
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save(文件名)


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
