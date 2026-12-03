extends Node
## Shift 批量训练截图：起一局、选中己方城镇中心，一次性排入 5 个村民并展示队列与提示。

const MAIN_SCENE := preload("res://presentation/main.tscn")
const TOWN_CENTER := 1


func _ready() -> void:
	_capture()


func _capture() -> void:
	var previous := get_tree().current_scene
	if previous != null:
		previous.queue_free()
		await get_tree().process_frame
	var root := Node.new()
	root.name = "ShiftTrainPreview"
	get_tree().root.add_child(root)
	get_tree().current_scene = root

	var scene := MAIN_SCENE.instantiate()
	root.add_child(scene)
	var bridge: GameBridge = scene.bridge
	for _帧 in 180:
		await get_tree().process_frame
		if bridge != null and bridge.HasSession:
			break

	var 城镇中心 := _找到完工城镇中心(bridge)
	if 城镇中心 < 0:
		print("SCREENSHOT 未找到完工城镇中心")
		get_tree().quit(1)
		return

	var controller: BattleController = scene.get_node("BattleController")
	var hud: GameHud = scene.get_node("Hud")
	controller.selection.set_ids([城镇中心])
	await get_tree().process_frame
	controller.refresh()
	var 单位类型 := -1
	if not hud._训练按钮.is_empty():
		单位类型 = int(hud._训练按钮[0].get_meta("unit_type", -1))

	controller._train_unit(单位类型, 5)
	bridge.FastForward(3)
	controller.refresh()
	for _帧 in 8:
		await get_tree().process_frame

	await _save("shift_train_batch.png")
	get_tree().quit(0)


func _找到完工城镇中心(bridge: GameBridge) -> int:
	for 条目: Dictionary in bridge.Snapshot():
		if int(条目.get("kind", -1)) != bridge.KindBuilding:
			continue
		if int(条目.get("team", -1)) != bridge.MyTeam:
			continue
		if int(条目.get("building_type", -1)) != TOWN_CENTER:
			continue
		if int(条目.get("building_state", -1)) != bridge.BuildingStateComplete:
			continue
		return int(条目["id"])
	return -1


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
