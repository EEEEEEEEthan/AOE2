extends Node
## 截取多人大厅：房主建房后，第二个客户端加入并准备，展示槽位、队伍与准备状态。


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	for frame in 30:
		await get_tree().process_frame
	var menu := get_tree().current_scene
	menu.get_node("%MultiplayerButton").pressed.emit()
	for frame in 20:
		await get_tree().process_frame
	var lobby := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	lobby.get_node("%PasswordEdit").text = "roompass"
	await _save("multiplayer_lobby_password.png")
	lobby.get_node("%HostButton").pressed.emit()
	for frame in 40:
		await get_tree().process_frame
	var guest := MultiplayerSession.new()
	add_child(guest)
	guest.JoinRoom("127.0.0.1", int(lobby.get_node("%PortSpin").value), "客人", "roompass")
	for frame in 20:
		await get_tree().process_frame
	guest.SetProfile("客人", 3)
	guest.SetReady(true)
	# 演示新增的队伍/文明编辑与房主地图设置：客人并入队伍 1、选不列颠，房主改用岛屿地图。
	guest.SetSeat(1, 0, 1)
	# 演示本次新增的座位类型：空位 3 设为困难电脑，空位 4 关闭。
	lobby._network.SetSeatType(2, 1, 2)
	lobby._network.SetSeatType(3, 2, 0)
	lobby._map_option.select(1)
	lobby._map_option.item_selected.emit(1)
	# 演示本次新增的房主设置：大地图、高资源、封建时代与固定种子。
	lobby._size_option.select(2)
	lobby._size_option.item_selected.emit(2)
	lobby._resource_option.select(2)
	lobby._resource_option.item_selected.emit(2)
	lobby._age_option.select(1)
	lobby._age_option.item_selected.emit(1)
	lobby._visibility_option.select(2)
	lobby._visibility_option.item_selected.emit(2)
	var population_cap_index: int = MatchSetup.人口上限档位.find(125)
	lobby._population_cap_option.select(population_cap_index)
	lobby._population_cap_option.item_selected.emit(population_cap_index)
	# 演示房主游戏速度与锁定队伍：2× 速度、锁定后非房主不能改队伍。
	lobby._speed_option.select(3)
	lobby._speed_option.item_selected.emit(3)
	lobby._lock_teams_check.set_pressed_no_signal(true)
	lobby._seed_edit.text = "20261203"
	lobby._push_rules()
	for frame in 40:
		await get_tree().process_frame
	guest.SendChat(0, "大家好，我准备好了。")
	for frame in 20:
		await get_tree().process_frame
	var chat_input: LineEdit = lobby.get_node("%聊天输入")
	chat_input.text = "收到，马上开始。"
	lobby.get_node("%聊天发送").pressed.emit()
	for frame in 20:
		await get_tree().process_frame
	await _save("multiplayer_lobby.png")
	guest.Leave()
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
