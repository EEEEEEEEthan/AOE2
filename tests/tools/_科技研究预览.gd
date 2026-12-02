extends Node
## 抓对局内科技研究面板截图：选中城镇中心显示升时代与经济科技，选中铁匠铺显示攻防科技。
## 直接以合成玩家/选择喂给 HUD，避免依赖演示局里的实际建筑进度。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 12
const BUILDING_TOWN_CENTER := 1
const BUILDING_BLACKSMITH := 17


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
	var controller: Variant = scene.get_node("BattleController")
	var hud: Variant = scene.get_node("Hud")
	var scroll: ScrollContainer = scene.get_node("Hud/CommandPanel/Margin/Scroll")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	scene.set_process(false)
	controller.set_process(false)
	var player := _合成玩家(bridge)
	var my_team := int(bridge.MyTeam)
	_刷新建筑(hud, player, my_team, BUILDING_TOWN_CENTER, "城镇中心")
	await get_tree().process_frame
	scroll.scroll_vertical = 100000
	await get_tree().process_frame
	scroll.scroll_vertical = 100000
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("tech_town_center.png")
	_刷新建筑(hud, player, my_team, BUILDING_BLACKSMITH, "铁匠铺")
	await get_tree().process_frame
	scroll.scroll_vertical = 100000
	await get_tree().process_frame
	scroll.scroll_vertical = 100000
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("tech_blacksmith.png")
	get_tree().quit(0)


func _合成玩家(bridge: Variant) -> Dictionary:
	var player: Dictionary = {}
	for state: Dictionary in bridge.PlayerStates():
		if int(state["team"]) == int(bridge.MyTeam):
			player = state.duplicate(true)
			break
	player["age"] = 3
	player["wood"] = 99999
	player["food"] = 99999
	player["gold"] = 99999
	player["stone"] = 99999
	player["research"] = 0
	return player


func _刷新建筑(
		hud: Variant, player: Dictionary, my_team: int, building_type: int, building_name: String) -> void:
	var entry := {
		"id": -1,
		"kind": int(hud.get("_kind_building")),
		"team": my_team,
		"building_type": building_type,
		"building_state": int(hud.get("_state_complete")),
		"name": building_name,
		"hp": 100,
		"max_hp": 100,
	}
	hud.call("refresh", player, [entry], my_team)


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
