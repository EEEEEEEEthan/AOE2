extends Node
## 抓取点击敌方单位/建筑后的只读选择截图，用于 AOE-234 验收。

const WARMUP_FRAMES := 60
const SETTLE_FRAMES := 14


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	if get_tree().current_scene == null:
		print("PREVIEW 无当前场景，跳过截图")
		get_tree().quit(0)
		return
	if get_tree().current_scene.get("bridge") == null:
		get_tree().call_deferred("change_scene_to_file", "res://presentation/main.tscn")
		await get_tree().process_frame
		await get_tree().process_frame
		await get_tree().process_frame
	var scene := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	var bridge: Variant = scene.get("bridge")
	while bridge == null and waited < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge")
		waited += 1
	if bridge == null:
		print("PREVIEW 未取得 bridge，跳过截图")
		get_tree().quit(0)
		return
	var controller: Variant = scene.get_node("BattleController")
	var camera: Variant = scene.get_node("Camera3D")
	camera.set("grid_width", float(bridge.TerrainWidth))
	camera.set("grid_height", float(bridge.TerrainHeight))
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	# 截图专用：揭示整张地图视野，让敌方单位/建筑出现在快照里。
	bridge.call("RevealAllVision")
	controller.call("refresh")

	var 敌方单位 := {}
	var 敌方建筑 := {}
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) == int(bridge.MyTeam):
			continue
		if 敌方建筑.is_empty() and int(entity["kind"]) == 8:
			敌方建筑 = entity
		elif 敌方单位.is_empty() and int(entity["kind"]) in [0, 1, 5, 9, 12, 13]:
			敌方单位 = entity

	if not 敌方单位.is_empty():
		_聚焦(controller, camera, 敌方单位)
		controller.get("selection").set_ids([int(敌方单位["id"])])
		controller.call("refresh")
		for frame in SETTLE_FRAMES:
			await get_tree().process_frame
		await _save("enemy_unit_selection.png")

	if not 敌方建筑.is_empty():
		_聚焦(controller, camera, 敌方建筑)
		controller.get("selection").set_ids([int(敌方建筑["id"])])
		controller.call("refresh")
		for frame in SETTLE_FRAMES:
			await get_tree().process_frame
		await _save("enemy_building_selection.png")

	get_tree().quit(0)


func _聚焦(controller: Variant, camera: Variant, entity: Dictionary) -> void:
	var 中心 := Vector2(float(entity["x"]) + 0.5, float(entity["y"]) + 0.5)
	var 实体列: Variant = controller.get("_实体")
	if 实体列 != null:
		var 下标: int = 实体列.call("编号下标", int(entity["id"]))
		if 下标 >= 0:
			if int(实体列.call("类别", 下标)) == 8:
				中心 = controller.call("_建筑中心", 下标)
			else:
				中心 = Vector2(
						float(实体列.call("横坐标", 下标)),
						float(实体列.call("纵坐标", 下标)))
	camera.set("ortho_size", 12.0)
	camera.set("focus", Vector3(中心.x, 0.0, 中心.y))
	camera.call("refresh_view")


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
