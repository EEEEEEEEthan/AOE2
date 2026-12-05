extends Node
## 人口顶栏预览：分别抓取「接近上限黄色」与「达到上限红色 + 需要住房提示」两帧。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 12


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	for frame in 10:
		await get_tree().process_frame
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
	var 接近上限 := player.duplicate()
	接近上限["population_used"] = 70
	接近上限["population_cap"] = 75
	接近上限["population_cap_max"] = 75
	hud.call("_更新顶栏", 接近上限, 3750)
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("population_cap_near.png")
	var 已满 := player.duplicate()
	已满["population_used"] = 75
	已满["population_cap"] = 75
	已满["population_cap_max"] = 75
	hud.call("_更新顶栏", 已满, 3750)
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("population_cap_full.png")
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
