extends TestBase

const LOBBY_SCENE := "res://presentation/lobby.tscn"


func run() -> void:
	var lobby_scene := load(LOBBY_SCENE) as PackedScene
	check(lobby_scene != null, "lobby scene loads")
	var lobby := lobby_scene.instantiate()
	add_child(lobby)
	check(lobby.get_node("%HostButton") is Button, "lobby offers hosting")
	check(lobby.get_node("%JoinButton") is Button, "lobby offers joining")
	check(lobby.find_child("以观战者加入按钮", true, false) is Button, "lobby offers joining as spectator")
	check(lobby.find_child("观战者列表", true, false) is VBoxContainer, "lobby shows the spectator list")
	check(lobby.get_node("%AddressEdit") is LineEdit, "lobby takes a host address")
	check(lobby.get_node("%PortSpin") is SpinBox, "lobby takes a port")
	check(lobby.get_node("%房间密码输入") is LineEdit, "lobby takes an optional room password")
	check(lobby.get_node("%SlotsList") != null, "lobby shows player slots")
	check(lobby.get_node("%ReadyCheck") is CheckButton, "lobby has a ready toggle")
	check(lobby.get_node("%StartButton") is Button, "lobby has a host start button")
	check(lobby.get_node("%聊天记录") is RichTextLabel, "lobby shows a chat log")
	check(lobby.get_node("%聊天输入") is LineEdit, "lobby has a chat input")
	check(lobby.get_node("%聊天发送") is Button, "lobby has a chat send button")
	check(lobby.get_node("%房间列表区") != null, "lobby shows a room browser panel")
	check(lobby.get_node("%刷新房间按钮") is Button, "lobby has a refresh button")
	check(lobby.get_node("%房间列表容器") is VBoxContainer, "lobby lists discovered rooms")
	check(lobby.get_node("%空房间提示") is Label, "lobby shows an empty room hint")
	check(lobby.get_node("%发现状态标签") is Label, "lobby shows discovery status")
	lobby.call("_重建房间列表", [{
		"address": "127.0.0.1",
		"port": 27015,
		"host_name": "房主甲",
		"map_name": "阿拉伯",
		"map_type": 0,
		"game_mode": 0,
		"player_count": 2,
		"max_players": 8,
		"has_password": true,
	}])
	var 房间列表容器: VBoxContainer = lobby.get_node("%房间列表容器")
	check_eq(房间列表容器.get_child_count(), 1, "room browser renders one row per discovered room")
	check(not lobby.get_node("%空房间提示").visible, "empty hint hides when rooms are found")
	var 房间按钮 := 房间列表容器.get_child(0) as Button
	check(房间按钮.text.contains("房主甲") and 房间按钮.text.contains("阿拉伯")
		and 房间按钮.text.contains("2/8"), "room row shows host, map and player count")
	房间按钮.pressed.emit()
	check(lobby.get_node("%AddressEdit").text == "127.0.0.1", "clicking a room fills the direct address")
	check(lobby._密码对话框.visible, "clicking a password-protected room prompts for the password")
	check_eq(int(lobby._待加入端口), 27015, "clicking a room remembers its game port")
	lobby.call("_重建房间列表", [])
	check(lobby.get_node("%空房间提示").visible, "empty hint returns when no room is found")
	lobby.queue_free()

	var bridge := SimulationBridge.new()
	var failures := bridge.LobbySelfTest()
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, "lobby host/join/ready/start flow")
	bridge.free()
