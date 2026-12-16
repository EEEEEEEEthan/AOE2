extends Node
## 抓市场交易界面截图：选中已完工市场，展示买卖价与市场科技。

const 预热帧数 := 60
const 稳定帧数 := 20
const 建筑类别 := 8
const 市场建筑类型 := 6


func _ready() -> void:
	_截图()


func _截图() -> void:
	var 等待帧数 := 0
	while get_tree().current_scene == null and 等待帧数 < 240:
		await get_tree().process_frame
		等待帧数 += 1
	var 场景 := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	var 桥接: Variant = 场景.get("bridge")
	while 桥接 == null and 等待帧数 < 240:
		await get_tree().process_frame
		桥接 = 场景.get("bridge")
		等待帧数 += 1
	var 控制器: Variant = 场景.get_node("BattleController")
	var 世界视图: Variant = 场景.get_node("WorldView")
	var 相机: Variant = 场景.get_node("Camera3D")
	桥接.call("StartBuildingShowcase")
	桥接.call("RevealAllVision")
	_重置世界(世界视图, 桥接)
	相机.set("grid_width", 28.0)
	相机.set("grid_height", 12.0)
	相机.set("focus", Vector3(17.0, 0.0, 3.5))
	相机.set("ortho_size", 12.0)
	相机.call("refresh_view")
	for 帧 in 预热帧数:
		await get_tree().process_frame
	var 市场 := _查找市场(桥接)
	if not 市场.is_empty():
		控制器.get("selection").set_ids([int(市场["id"])])
		世界视图.call("set_selection", [int(市场["id"])])
		控制器.call("刷新")
	for 帧 in 稳定帧数:
		await get_tree().process_frame
	await _保存截图("market_panel.png")
	get_tree().quit(0)


func _查找市场(桥接: Variant) -> Dictionary:
	for 实体: Dictionary in 桥接.Snapshot():
		if int(实体["team"]) != 桥接.MyTeam:
			continue
		if int(实体["kind"]) != 建筑类别:
			continue
		if int(实体["building_type"]) == 市场建筑类型 and int(实体["building_state"]) == 1:
			return 实体
	return {}


func _重置世界(世界视图: Node3D, 桥接: Variant) -> void:
	for 子节点 in 世界视图.get_children():
		子节点.free()
	世界视图.set("_units", {})
	世界视图.set("_单位批次表", {})
	世界视图.build_terrain(桥接)
	世界视图.刷新(桥接)
	var 迷雾: Variant = 世界视图.get("_迷雾")
	if 迷雾 != null:
		迷雾.visible = false


func _保存截图(文件名: String) -> void:
	await RenderingServer.frame_post_draw
	var 图像 := get_viewport().get_texture().get_image()
	var 路径 := _运行目录().path_join(文件名)
	图像.save_png(路径)
	print("SCREENSHOT %s %dx%d" % [路径, 图像.get_width(), 图像.get_height()])


func _运行目录() -> String:
	for 参数 in OS.get_cmdline_user_args():
		if 参数.begins_with("--run-directory="):
			return 参数.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
