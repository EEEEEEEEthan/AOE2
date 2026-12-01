extends Node
## 抓聊天面板（全体/队伍频道、战吼、地图信号按钮）与地图信号标记的截图。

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
	var controller: Variant = scene.get_node("BattleController")
	var hud: Variant = scene.get_node("Hud")
	var camera: Camera3D = scene.get_node("Camera3D")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	var panel: PanelContainer = hud.get_node("%ChatPanel")
	panel.visible = true
	hud.get_node("%ChatChannelOption").select(1)
	var log: RichTextLabel = hud.get_node("%ChatLog")
	log.text = ""
	hud.push_chat_line("[蓝方][队伍] 我去侦查北面。")
	hud.push_chat_line("[你][队伍] 收到，跟我走。")
	hud.push_notification("已发送地图信号")
	controller.call("_显示地图信号", camera.focus.x + 4.0, camera.focus.z + 2.0, PlayerColors.color_of(bridge.MyTeam))
	controller.call("_显示地图信号", camera.focus.x - 5.0, camera.focus.z - 3.0, Color(0.95, 0.35, 0.25))
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("chat_signal.png")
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
