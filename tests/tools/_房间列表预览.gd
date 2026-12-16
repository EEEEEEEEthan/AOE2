extends Node
## 截取多人联机大厅：另一会话先创建加密房间，再刷新大厅房间列表并演示点击加入的密码提示。

var _主会话: MultiplayerSession


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	get_tree().change_scene_to_file("res://presentation/lobby.tscn")
	for frame in 20:
		await get_tree().process_frame
	var lobby := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	_主会话 = MultiplayerSession.new()
	add_child(_主会话)
	_主会话.HostRoom(27015, "房主小明", "roompass")
	for frame in 60:
		await get_tree().process_frame
	lobby.get_node("%NameEdit").text = "客人"
	lobby.get_node("%刷新房间按钮").pressed.emit()
	for frame in 110:
		await get_tree().process_frame
	await _save("lobby_room_list.png")
	var container: VBoxContainer = lobby.get_node("%房间列表容器")
	if container.get_child_count() > 0:
		var room_button := container.get_child(0) as Button
		room_button.pressed.emit()
		for frame in 10:
			await get_tree().process_frame
		await _save("lobby_room_list_password.png")
	_主会话.Leave()
	_主会话.queue_free()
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
