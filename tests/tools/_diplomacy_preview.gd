extends Node
## 抓外交界面截图：打开外交面板，展示己方/盟友/敌人关系与进贡入口。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 20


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
	var bridge: GameBridge = scene.get("bridge") as GameBridge
	while bridge == null and waited < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge") as GameBridge
		waited += 1
	var world: Variant = scene.get_node("WorldView")
	var camera: Variant = scene.get_node("Camera3D")
	_setup_teams(scene)
	_reset_world(world, bridge)
	camera.set("grid_width", 64.0)
	camera.set("grid_height", 64.0)
	camera.set("focus", Vector3(32.0, 0.0, 32.0))
	camera.set("ortho_size", 20.0)
	camera.call("refresh_view")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	scene.get_node("Hud/MenuBar/Margin/Row/DiplomacyButton").pressed.emit()
	var panel: Control = scene.get_node("%DiplomacyPanel")
	panel.offset_top = -430.0
	# 演示关系可改：把原本敌对的一名玩家改为结盟，截图里同时出现盟友与敌人。
	bridge.SetDiplomacyRelation(2, 0)
	bridge.FastForward(12)
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("diplomacy_panel.png")
	get_tree().quit(0)


## 四名玩家分两队，面板上同时出现己方、盟友与敌人。
func _setup_teams(scene: Node) -> void:
	var setup: Node = get_node("/root/MatchSetup")
	setup.set("config", {
		"seed": 20261203,
		"player_count": 4,
		"map_type": 0,
		"map_name": "阿拉伯",
		"map_path": "",
		"map_width": 64,
		"map_height": 64,
		"tutorial_id": "",
		"ai_difficulty": -1,
		"civ_ids": PackedInt32Array([0, 0, 0, 0]),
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


func _reset_world(world: Node3D, bridge: GameBridge) -> void:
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
