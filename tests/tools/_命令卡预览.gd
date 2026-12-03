extends Node
## 抓取固定 3×5 命令卡截图：村民建造页、建造第二页、城镇中心生产/科技页与军事命令/阵型页。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 12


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
	var hud: Variant = scene.get_node("Hud")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	# 暂停对局，避免控制器用真实选择覆盖预览用的合成选择。
	get_tree().paused = true
	var 玩家 := _我的玩家(bridge)
	var 队伍: int = bridge.MyTeam

	var 村民 := {"name": "村民", "hp": 10, "max_hp": 10, "kind": bridge.KindVillager, "team": 队伍}
	hud.call("refresh", 玩家, [村民], 队伍)
	await _等待稳定()
	await _截图面板(scene, "命令卡-村民建造页.png")

	hud.call("_翻到下一页")
	await _等待稳定()
	await _截图面板(scene, "命令卡-村民建造页二.png")

	var 城镇中心 := {
		"id": 7, "name": "城镇中心", "hp": 1000, "max_hp": 1000,
		"kind": bridge.KindBuilding, "team": 队伍,
		"building_type": bridge.BuildingTypeTownCenter, "building_state": bridge.BuildingStateComplete,
		"building_progress": 1, "building_max_progress": 1,
	}
	hud.call("refresh", 玩家, [城镇中心], 队伍)
	await _等待稳定()
	await _截图面板(scene, "命令卡-城镇中心生产页.png")

	hud.call("_翻到下一页")
	await _等待稳定()
	await _截图面板(scene, "命令卡-城镇中心科技页.png")

	var 士兵 := {
		"id": 99, "name": "剑士", "hp": 100, "max_hp": 100,
		"kind": bridge.KindUnit, "team": 队伍, "unit_type": 0,
	}
	hud.call("refresh", 玩家, [士兵], 队伍)
	await _等待稳定()
	await _截图面板(scene, "命令卡-军事命令页.png")

	hud.call("_翻到下一页")
	await _等待稳定()
	await _截图面板(scene, "命令卡-军事阵型页.png")
	get_tree().paused = false
	get_tree().quit(0)


func _我的玩家(bridge: Variant) -> Dictionary:
	for 条目: Dictionary in bridge.PlayerStates():
		if int(条目["team"]) == int(bridge.MyTeam):
			return 条目
	return {"wood": 1000, "food": 1000, "gold": 1000, "stone": 1000,
		"population_used": 0, "population_cap": 0, "age": 3, "research": 0}


func _等待稳定() -> void:
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame


func _截图面板(scene: Node, 文件名: String) -> void:
	await RenderingServer.frame_post_draw
	var 面板: Control = scene.get_node("Hud/CommandPanel")
	var 矩形 := Rect2i(面板.get_global_rect())
	var 图像 := get_viewport().get_texture().get_image()
	var 区域 := 图像.get_region(矩形)
	var 路径 := _运行目录().path_join(文件名)
	区域.save_png(路径)
	print("SCREENSHOT %s %dx%d" % [路径, 区域.get_width(), 区域.get_height()])


func _运行目录() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--run-directory="):
			return argument.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
