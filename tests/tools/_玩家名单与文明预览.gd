extends Node
## 抓对局内玩家名与文明展示截图：玩家列表新增「文明」列，外交面板同样显示玩家名与文明。

const 玩家名 := ["阿尔弗雷德", "贝奥武夫", "查理曼", "成吉思汗"]
const 文明 := [1, 2, 3, 4]
const WARMUP_FRAMES := 40
const SETTLE_FRAMES := 15


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	if get_tree().current_scene.get("bridge") == null:
		await get_tree().process_frame
		get_tree().change_scene_to_file("res://presentation/main.tscn")
		await get_tree().process_frame
		await get_tree().process_frame
	var scene := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	var bridge: Variant = scene.get("bridge")
	while bridge == null and waited < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge")
		waited += 1
	_setup_match(scene)
	bridge.call("设置玩家资料", PackedStringArray(玩家名), PackedInt64Array(文明))
	bridge.call("FastForward", 60)
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	var hud: Variant = scene.get_node("Hud")
	hud.call("_on_player_list_pressed")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("player_list_names_civs.png")
	var dialog: AcceptDialog = hud.get("_玩家列表对话框")
	if dialog != null:
		dialog.hide()
	scene.get_node("Hud/MenuBar/Margin/Row/DiplomacyButton").pressed.emit()
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("diplomacy_names_civs.png")
	get_tree().quit(0)


## 四名玩家分两队，各自不同文明，便于在列表与外交面板中看到名称与文明同时展示。
func _setup_match(scene: Node) -> void:
	var setup: Node = get_node("/root/MatchSetup")
	setup.set("config", {
		"seed": 20261205,
		"player_count": 4,
		"map_type": 0,
		"map_name": "阿拉伯",
		"map_path": "",
		"map_width": 64,
		"map_height": 64,
		"tutorial_id": "",
		"ai_difficulty": -1,
		"civ_ids": PackedInt32Array(文明),
		"player_teams": PackedInt32Array([0, 0, 1, 1]),
		"victory_rules": int(setup.call("standard_victory_rules")),
		"starting_wood": 800,
		"starting_food": 800,
		"starting_gold": 200,
		"starting_stone": 200,
		"starting_age": 0,
	})
	scene.call("_start_session")
	var bridge: GameBridge = scene.get("bridge") as GameBridge
	bridge.RevealAllVision()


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
