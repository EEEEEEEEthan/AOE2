extends Control
## 多人大厅：建房/按地址加入、房间槽位与准备状态、房主开始对局。

const MENU_SCENE := "res://presentation/main_menu.tscn"
const MATCH_SCENE := "res://presentation/main.tscn"
const MAP_IDS := [
	MatchSetup.ARABIA_MAP_TYPE,
	MatchSetup.ISLANDS_MAP_TYPE,
	MatchSetup.BLACK_FOREST_MAP_TYPE,
	MatchSetup.ARENA_MAP_TYPE,
]
const MAP_NAMES := [
	MatchSetup.ARABIA_MAP_NAME,
	MatchSetup.ISLANDS_MAP_NAME,
	MatchSetup.BLACK_FOREST_MAP_NAME,
	MatchSetup.ARENA_MAP_NAME,
]
const SEAT_OPEN := 0
const SEAT_COMPUTER := 1
const SEAT_CLOSED := 2
const SEAT_KIND_NAMES := ["开放", "电脑", "关闭座位"]
const AI_DIFFICULTY_NAMES := SettingsStore.DIFFICULTY_LABELS

var _network: MultiplayerSession
var _room_version := -1
var _handing_off := false
var _civ_ids := PackedInt32Array()
var _civ_names := PackedStringArray()
var _game_mode_option: OptionButton
var _map_option: OptionButton
var _size_option: OptionButton
var _visibility_option: OptionButton
var _population_cap_option: OptionButton
var _speed_option: OptionButton
var _lock_teams_check: CheckButton
var _resource_option: OptionButton
var _age_option: OptionButton
var _seed_edit: LineEdit
var _rule_ids: Array = []
var _rule_checks: Array = []
var _slot_teams: Dictionary = {}
var _slot_civs: Dictionary = {}
var _slot_kinds: Dictionary = {}
var _slot_difficulties: Dictionary = {}
var _槽位延迟标签: Dictionary = {}
var _密码对话框: ConfirmationDialog
var _密码输入框: LineEdit
var _待加入地址 := ""
var _待加入端口 := 0
var _正在提示密码 := false


func _ready() -> void:
	_network = MultiplayerSession.new()
	add_child(_network)
	%RoomPanel.hide()
	%RoomError.hide()
	%StartButton.hide()
	_localize_static_ui()
	var 颜色名称: Array = []
	for entry: Dictionary in PlayerColors.DEFAULT_TEAMS:
		颜色名称.append(entry["name"])
	for index in 颜色名称.size():
		%ColorOption.add_item(tr(str(颜色名称[index])), index)
	_bind_option_items(%ColorOption, 颜色名称)
	_civ_names = _load_civ_names()
	_build_host_settings()
	_构建密码对话框()
	_set_status(tr("输入名称后创建房间，或填写房主地址加入。"))
	%NameEdit.text = tr("玩家")


## 加入加密房间时弹出的密码输入框；确认后用新密码重试连接。
func _构建密码对话框() -> void:
	_密码对话框 = ConfirmationDialog.new()
	_密码对话框.dialog_hide_on_ok = true
	_密码输入框 = LineEdit.new()
	_密码输入框.secret = true
	_密码输入框.custom_minimum_size = Vector2(240, 0)
	_密码输入框.placeholder_text = tr("房间密码")
	_密码对话框.add_child(_密码输入框)
	_密码对话框.confirmed.connect(_确认密码)
	add_child(_密码对话框)


## 把场景内静态控件绑定到翻译键，语言变化时由 Settings 统一刷新。
func _localize_static_ui() -> void:
	var bindings := {
		"Margin/Content/Title": "多人联机",
		"Margin/Content/Subtitle": "创建房间作为房主，或填入房主地址加入同一房间。",
		"Margin/Content/ConnectionRow/NameCaption": "名称",
		"Margin/Content/ConnectionRow/AddressCaption": "地址",
		"Margin/Content/ConnectionRow/PortCaption": "端口",
		"Margin/Content/ConnectionRow/密码标签": "密码",
		"Margin/Content/ActionRow/HostButton": "创建房间",
		"Margin/Content/ActionRow/JoinButton": "加入房间",
		"Margin/Content/ActionRow/BackButton": "返回主菜单",
		"Margin/Content/RoomPanel/RoomMargin/RoomContent/RoomTitle": "房间",
		"Margin/Content/RoomPanel/RoomMargin/RoomContent/RoomControls/ColorCaption": "颜色",
		"Margin/Content/RoomPanel/RoomMargin/RoomContent/RoomControls/ReadyCheck": "准备",
		"Margin/Content/RoomPanel/RoomMargin/RoomContent/RoomControls/StartButton": "开始对局",
		"Margin/Content/RoomPanel/RoomMargin/RoomContent/RoomControls/LeaveButton": "离开房间",
		"Margin/Content/RoomPanel/RoomMargin/RoomContent/聊天区/聊天边距/聊天内容/聊天标题": "聊天",
		"Margin/Content/RoomPanel/RoomMargin/RoomContent/聊天区/聊天边距/聊天内容/聊天输入行/聊天发送": "发送",
	}
	for path: String in bindings:
		var control = get_node_or_null(path)
		if control != null:
			_bind(control, bindings[path])
	%RoomInfo.text = tr("地图：阿拉伯")
	%聊天记录.text = tr("[系统] 进入房间，可在此交流。")
	%聊天输入.placeholder_text = tr("输入消息…")


func _bind(control: Control, key: String) -> void:
	var settings = get_node_or_null("/root/Settings")
	if settings != null:
		settings.bind_text(control, key)
	else:
		control.text = tr(key)


func _bind_option_items(option: OptionButton, keys: Array) -> void:
	var settings = get_node_or_null("/root/Settings")
	if settings != null:
		settings.bind_option_items(option, keys)


func _load_civ_names() -> PackedStringArray:
	_civ_ids = PackedInt32Array()
	var names := PackedStringArray()
	var probe := GameBridge.new()
	for 条目: Dictionary in probe.SelectableCivilizations():
		_civ_ids.append(int(条目["id"]))
		names.append(str(条目["name"]))
	probe.free()
	return names


## 房主设置区：地图类型/尺寸、起始资源、起始时代、种子与胜利条件。
## 放在槽位列表下方，非房主只读显示。选项档位复用 MatchSetup 常量，与单人设置保持一致。
func _build_host_settings() -> void:
	var room_content := %SlotsList.get_parent()
	var title := Label.new()
	_bind(title, "房主设置")
	room_content.add_child(title)
	room_content.move_child(title, %SlotsList.get_index() + 1)

	var type_row := HBoxContainer.new()
	type_row.add_theme_constant_override("separation", 12)
	room_content.add_child(type_row)
	room_content.move_child(type_row, title.get_index() + 1)
	var mode_caption := Label.new()
	_bind(mode_caption, "游戏模式")
	type_row.add_child(mode_caption)
	_game_mode_option = OptionButton.new()
	for index in MatchSetup.GAME_MODE_NAMES.size():
		_game_mode_option.add_item(tr(str(MatchSetup.GAME_MODE_NAMES[index])), index)
	type_row.add_child(_game_mode_option)
	var map_caption := Label.new()
	_bind(map_caption, "地图")
	type_row.add_child(map_caption)
	_map_option = OptionButton.new()
	for index in MAP_IDS.size():
		_map_option.add_item(tr(MAP_NAMES[index]), MAP_IDS[index])
	type_row.add_child(_map_option)
	var size_caption := Label.new()
	_bind(size_caption, "尺寸")
	type_row.add_child(size_caption)
	_size_option = OptionButton.new()
	for index in MatchSetup.MAP_SIZE_NAMES.size():
		_size_option.add_item(tr(str(MatchSetup.MAP_SIZE_NAMES[index])), index)
	_size_option.select(1)
	type_row.add_child(_size_option)
	var visibility_caption := Label.new()
	_bind(visibility_caption, "显示地图")
	type_row.add_child(visibility_caption)
	_visibility_option = OptionButton.new()
	for index in MatchSetup.VISIBILITY_NAMES.size():
		_visibility_option.add_item(tr(str(MatchSetup.VISIBILITY_NAMES[index])), index)
	type_row.add_child(_visibility_option)
	var population_caption := Label.new()
	_bind(population_caption, "人口上限")
	type_row.add_child(population_caption)
	_population_cap_option = OptionButton.new()
	for index in MatchSetup.人口上限档位.size():
		_population_cap_option.add_item(str(MatchSetup.人口上限档位[index]), index)
	_population_cap_option.select(MatchSetup.人口上限档位.find(MatchSetup.默认人口上限))
	type_row.add_child(_population_cap_option)

	var economy_row := HBoxContainer.new()
	economy_row.add_theme_constant_override("separation", 12)
	room_content.add_child(economy_row)
	room_content.move_child(economy_row, type_row.get_index() + 1)
	var resource_caption := Label.new()
	_bind(resource_caption, "起始资源")
	economy_row.add_child(resource_caption)
	_resource_option = OptionButton.new()
	for index in MatchSetup.STARTING_RESOURCE_NAMES.size():
		_resource_option.add_item(tr(str(MatchSetup.STARTING_RESOURCE_NAMES[index])), index)
	economy_row.add_child(_resource_option)
	var age_caption := Label.new()
	_bind(age_caption, "起始时代")
	economy_row.add_child(age_caption)
	_age_option = OptionButton.new()
	for index in MatchSetup.STARTING_AGE_NAMES.size():
		_age_option.add_item(tr(str(MatchSetup.STARTING_AGE_NAMES[index])), index)
	economy_row.add_child(_age_option)
	var seed_caption := Label.new()
	_bind(seed_caption, "种子")
	economy_row.add_child(seed_caption)
	_seed_edit = LineEdit.new()
	_seed_edit.text = str(MatchSetup.DEFAULT_SEED)
	_seed_edit.custom_minimum_size = Vector2(140, 0)
	economy_row.add_child(_seed_edit)
	var seed_button := Button.new()
	_bind(seed_button, "随机")
	seed_button.pressed.connect(_on_random_seed_pressed)
	economy_row.add_child(seed_button)

	var pace_row := HBoxContainer.new()
	pace_row.add_theme_constant_override("separation", 12)
	room_content.add_child(pace_row)
	room_content.move_child(pace_row, economy_row.get_index() + 1)
	var speed_caption := Label.new()
	_bind(speed_caption, "游戏速度")
	pace_row.add_child(speed_caption)
	_speed_option = OptionButton.new()
	for index in SettingsStore.GAME_SPEED_LABELS.size():
		_speed_option.add_item(str(SettingsStore.GAME_SPEED_LABELS[index]), index)
	_speed_option.select(1)
	pace_row.add_child(_speed_option)
	_lock_teams_check = CheckButton.new()
	_bind(_lock_teams_check, "锁定队伍")
	_lock_teams_check.set_pressed_no_signal(false)
	pace_row.add_child(_lock_teams_check)

	var rule_row := HBoxContainer.new()
	rule_row.add_theme_constant_override("separation", 12)
	room_content.add_child(rule_row)
	room_content.move_child(rule_row, economy_row.get_index() + 1)
	var rule_caption := Label.new()
	_bind(rule_caption, "胜利条件")
	rule_row.add_child(rule_caption)
	_rule_ids = MatchSetup.可达胜利条件()
	var rule_names: Array = MatchSetup.可达胜利条件名称()
	for index in _rule_ids.size():
		var check := CheckButton.new()
		_bind(check, str(rule_names[index]))
		check.set_pressed_no_signal(true)
		rule_row.add_child(check)
		_rule_checks.append(check)

	_game_mode_option.item_selected.connect(_on_game_mode_selected)
	_map_option.item_selected.connect(_on_settings_changed)
	_size_option.item_selected.connect(_on_settings_changed)
	_visibility_option.item_selected.connect(_on_settings_changed)
	_population_cap_option.item_selected.connect(_on_settings_changed)
	_speed_option.item_selected.connect(_on_settings_changed)
	_lock_teams_check.toggled.connect(_on_settings_changed)
	_resource_option.item_selected.connect(_on_settings_changed)
	_age_option.item_selected.connect(_on_settings_changed)
	_seed_edit.text_submitted.connect(_on_seed_submitted)
	_seed_edit.focus_exited.connect(_on_settings_changed)
	for check: CheckButton in _rule_checks:
		check.toggled.connect(_on_settings_changed)


func _process(_delta: float) -> void:
	if _network == null or _handing_off:
		return
	_排空聊天()
	var room: Dictionary = _network.Snapshot()
	if int(room.get("version", -1)) != _room_version:
		_room_version = int(room.get("version", -1))
		_refresh_room(room)
	_刷新延迟标签()
	var error: String = str(room.get("error", ""))
	if not error.is_empty():
		_set_status("")
		_show_room_error(error)
		if not _network.IsHost and not _正在提示密码 and error.contains("密码"):
			_弹出密码对话框()
	if bool(room.get("started", false)) and _network.MatchStarted:
		_enter_match()


## 服务端拒绝「需要密码/密码错误」时弹出输入框，用户填对后自动重试加入。
func _弹出密码对话框() -> void:
	_正在提示密码 = true
	_密码输入框.text = %房间密码输入.text.strip_edges()
	_密码对话框.popup_centered()
	_密码输入框.grab_focus()


func _确认密码() -> void:
	_正在提示密码 = false
	%房间密码输入.text = _密码输入框.text.strip_edges()
	if _待加入地址.is_empty():
		return
	if _network.JoinRoom(_待加入地址, _待加入端口, _player_name(), %房间密码输入.text.strip_edges()):
		_show_room()
	else:
		_show_room_error(tr("连接失败：%s") % _network.LastError)


func _enter_match() -> void:
	_handing_off = true
	_set_status(tr("对局开始，正在载入…"))
	_network.PrepareHandoff()
	MatchSetup.set_network(_network)
	remove_child(_network)
	_network = null
	get_tree().change_scene_to_file(MATCH_SCENE)


func _refresh_room(room: Dictionary) -> void:
	var slots: Array = room.get("slots", [])
	if slots.is_empty():
		return
	%RoomError.hide()
	_show_room()
	var host_seat: int = int(room.get("host_seat", 0))
	var host_name := ""
	for slot: Dictionary in slots:
		if int(slot["seat"]) == host_seat:
			host_name = str(slot["name"])
	%RoomInfo.text = tr("模式：%s　　地图：%s（%d×%d）　　房主：%s　　玩家：%d 人") % [
		tr(MatchSetup.game_mode_name(int(room.get("game_mode", MatchSetup.GAME_MODE_STANDARD)))),
		tr(str(room.get("map_name", "阿拉伯"))),
		int(room.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
		int(room.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT)),
		host_name, int(room.get("player_count", slots.size()))]
	_slot_teams.clear()
	_slot_civs.clear()
	_slot_kinds.clear()
	_slot_difficulties.clear()
	for slot: Dictionary in slots:
		_slot_teams[int(slot["seat"])] = int(slot["team"])
		_slot_civs[int(slot["seat"])] = int(slot["civ"])
		_slot_kinds[int(slot["seat"])] = int(slot.get("kind", SEAT_OPEN))
		_slot_difficulties[int(slot["seat"])] = int(slot.get("difficulty", 2))
	_refresh_host_settings(room)
	var locked_teams := int(room.get("lock_teams", 0)) != 0
	_槽位延迟标签.clear()
	for child in %SlotsList.get_children():
		child.queue_free()
	var all_ready := true
	for slot: Dictionary in slots:
		%SlotsList.add_child(_生成槽位行(slot, slots.size(), locked_teams))
		if int(slot.get("kind", SEAT_OPEN)) == SEAT_OPEN \
				and bool(slot.get("occupied", false)) \
				and int(slot["seat"]) != host_seat and not bool(slot["ready"]):
			all_ready = false
	%StartButton.visible = _network.IsHost
	%StartButton.disabled = not all_ready
	_update_own_controls(slots, int(room.get("my_seat", -1)))
	_set_status(tr("已连接到房间，等待房主开始。") if not _network.IsHost else tr("房间已创建，等待其他玩家准备。"))


func _refresh_host_settings(room: Dictionary) -> void:
	var host: bool = _network.IsHost
	var game_mode := int(room.get("game_mode", MatchSetup.GAME_MODE_STANDARD))
	var game_mode_index := MatchSetup.GAME_MODES.find(game_mode)
	_game_mode_option.select(game_mode_index if game_mode_index >= 0 else 0)
	_game_mode_option.disabled = not host
	var map_type := int(room.get("map_type", 0))
	var map_index := MAP_IDS.find(map_type)
	_map_option.select(map_index if map_index >= 0 else 0)
	_map_option.disabled = not host
	var width := int(room.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH))
	var height := int(room.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT))
	var size_index := MatchSetup.尺寸下标(width, height)
	_size_option.select(size_index if size_index >= 0 else 1)
	_size_option.disabled = not host
	var visibility := int(room.get("visibility", MatchSetup.VISIBILITY_NORMAL))
	var visibility_index := MatchSetup.显示地图下标(visibility)
	_visibility_option.select(visibility_index if visibility_index >= 0 else 0)
	_visibility_option.disabled = not host
	var population_cap := int(room.get("population_cap_max", MatchSetup.默认人口上限))
	var population_cap_index := MatchSetup.人口上限档位.find(population_cap)
	_population_cap_option.select(population_cap_index if population_cap_index >= 0 else 0)
	_population_cap_option.disabled = not host
	var speed := int(room.get("game_speed", 1))
	_speed_option.select(clampi(speed, 0, SettingsStore.GAME_SPEED_LABELS.size() - 1))
	_speed_option.disabled = not host
	_lock_teams_check.set_pressed_no_signal(int(room.get("lock_teams", 0)) != 0)
	_lock_teams_check.disabled = not host
	_resource_option.select(maxi(MatchSetup.起始资源下标值(
		int(room.get("starting_wood", -1)), int(room.get("starting_food", -1)),
		int(room.get("starting_gold", -1)), int(room.get("starting_stone", -1))), 0))
	_resource_option.disabled = not host
	var age := int(room.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))
	var age_index := MatchSetup.起始时代下标(age)
	_age_option.select(age_index if age_index >= 0 else 0)
	_age_option.disabled = not host
	var seed := int(room.get("seed", MatchSetup.DEFAULT_SEED))
	if not _seed_edit.has_focus():
		_seed_edit.text = str(seed)
	_seed_edit.editable = host
	var rule_mask := int(room.get("rule_mask", 0))
	for index in _rule_checks.size():
		var check: CheckButton = _rule_checks[index]
		check.set_pressed_no_signal((rule_mask & int(_rule_ids[index])) != 0)
		check.disabled = not host


func _生成槽位行(slot: Dictionary, player_count: int, locked_teams: bool) -> HBoxContainer:
	var seat_id := int(slot["seat"])
	var kind := int(slot.get("kind", SEAT_OPEN))
	var occupied := bool(slot.get("occupied", false))
	var is_host: bool = _network.IsHost
	var editable_human: bool = is_host or bool(slot["mine"])
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	var seat := Label.new()
	seat.text = tr("玩家 %d") % (seat_id + 1)
	seat.custom_minimum_size = Vector2(80, 0)
	row.add_child(seat)

	var team_option := OptionButton.new()
	team_option.custom_minimum_size = Vector2(100, 0)
	var civ_option := OptionButton.new()
	civ_option.custom_minimum_size = Vector2(110, 0)
	var swatch := ColorRect.new()
	swatch.custom_minimum_size = Vector2(18, 18)
	var state := Label.new()
	if kind == SEAT_CLOSED:
		var closed_label := Label.new()
		closed_label.text = tr("空位（已关闭，不参战）")
		closed_label.custom_minimum_size = Vector2(260, 0)
		row.add_child(closed_label)
	elif kind == SEAT_COMPUTER and not occupied:
		var computer_label := Label.new()
		computer_label.text = tr("电脑玩家")
		computer_label.custom_minimum_size = Vector2(120, 0)
		row.add_child(computer_label)
	else:
		var name_label := Label.new()
		name_label.text = str(slot["name"]) if occupied else tr("空位")
		name_label.custom_minimum_size = Vector2(130, 0)
		row.add_child(name_label)
		var team_count := maxi(player_count, int(slot["team"]) + 1)
		for team in team_count:
			team_option.add_item(tr("队伍 %d") % (team + 1), team)
		team_option.select(int(slot["team"]))
		team_option.disabled = not editable_human or (locked_teams and not _network.IsHost)
		team_option.item_selected.connect(_on_slot_team_selected.bind(seat_id))
		row.add_child(team_option)
		civ_option.add_item(tr("随机"), MatchSetup.随机文明)
		for 文明下标 in _civ_names.size():
			civ_option.add_item(_civ_names[文明下标], _civ_ids[文明下标])
		civ_option.select(clampi(_文明下标(civ_option, int(slot["civ"])), 0, civ_option.item_count - 1))
		civ_option.disabled = not editable_human
		civ_option.item_selected.connect(_当槽位文明选择.bind(seat_id, civ_option))
		row.add_child(civ_option)
		swatch.color = PlayerColors.DEFAULT_TEAMS[int(slot["color"]) % PlayerColors.MAX_PLAYERS]["color"]
		row.add_child(swatch)
		state.text = tr("已准备") if bool(slot["ready"]) else (tr("未准备") if occupied else tr("空位"))
		row.add_child(state)
		if occupied:
			var 延迟标签 := Label.new()
			延迟标签.custom_minimum_size = Vector2(90, 0)
			row.add_child(延迟标签)
			_槽位延迟标签[seat_id] = 延迟标签

	var kind_option := OptionButton.new()
	kind_option.custom_minimum_size = Vector2(90, 0)
	for index in SEAT_KIND_NAMES.size():
		kind_option.add_item(tr(SEAT_KIND_NAMES[index]), index)
	kind_option.select(clampi(kind, 0, SEAT_KIND_NAMES.size() - 1))
	kind_option.disabled = not is_host or occupied
	kind_option.item_selected.connect(_on_slot_kind_selected.bind(seat_id))
	row.add_child(kind_option)

	if kind == SEAT_COMPUTER and not occupied:
		var difficulty_option := OptionButton.new()
		difficulty_option.custom_minimum_size = Vector2(90, 0)
		for index in AI_DIFFICULTY_NAMES.size():
			difficulty_option.add_item(tr(AI_DIFFICULTY_NAMES[index]), index)
		difficulty_option.select(clampi(
			int(_slot_difficulties.get(seat_id, 2)), 0, AI_DIFFICULTY_NAMES.size() - 1))
		difficulty_option.disabled = not is_host
		difficulty_option.item_selected.connect(_on_slot_difficulty_selected.bind(seat_id))
		row.add_child(difficulty_option)

	if is_host and occupied and not bool(slot["mine"]):
		var 踢出按钮 := Button.new()
		踢出按钮.text = tr("踢出")
		踢出按钮.custom_minimum_size = Vector2(70, 0)
		踢出按钮.pressed.connect(_踢出座位.bind(seat_id))
		row.add_child(踢出按钮)

	var tags: PackedStringArray = []
	if bool(slot["host"]):
		tags.append(tr("房主"))
	if bool(slot["mine"]):
		tags.append(tr("我"))
	var tag_label := Label.new()
	tag_label.text = " ".join(tags)
	row.add_child(tag_label)
	return row


## 按文明 id 反查下拉项下标，未知回退首项「随机」。
func _文明下标(option: OptionButton, 文明编号: int) -> int:
	for index in option.item_count:
		if option.get_item_id(index) == 文明编号:
			return index
	return 0


## 每帧按服务器广播的延迟快照刷新槽位 ping 文本；房间未重建时也会更新。
func _刷新延迟标签() -> void:
	if _槽位延迟标签.is_empty():
		return
	var 延迟表 := {}
	for 项: Dictionary in _network.逐座位延迟():
		延迟表[int(项["seat"])] = 项
	var 我的座位 := int(_network.MySeat)
	for 座位: int in _槽位延迟标签:
		var 标签: Label = _槽位延迟标签[座位]
		标签.text = _延迟文本(延迟表.get(座位), 座位, 我的座位)


func _延迟文本(项: Variant, 座位: int, 我的座位: int) -> String:
	if 项 == null:
		return tr("连接中")
	if not bool(项["online"]):
		return tr("掉线")
	var 往返 := int(项["rtt_ms"])
	if 往返 < 0:
		return tr("连接中")
	if 座位 == 我的座位:
		return tr("本地 %d ms") % 往返
	return "%d ms" % 往返


func _update_own_controls(slots: Array, my_seat: int) -> void:
	for slot: Dictionary in slots:
		if int(slot["seat"]) != my_seat:
			continue
		%ColorOption.select(int(slot["color"]) % PlayerColors.MAX_PLAYERS)
		%ReadyCheck.set_pressed_no_signal(bool(slot["ready"]))
		return


func _show_room() -> void:
	%RoomPanel.show()
	%HostButton.disabled = true
	%JoinButton.disabled = true


func _创建房间() -> void:
	if _network.HostRoom(int(%PortSpin.value), _player_name(), %房间密码输入.text.strip_edges()):
		_set_status(tr("房间已创建，等待其他玩家加入。"))
		_show_room()
	else:
		_show_room_error(tr("无法创建房间：%s") % _network.LastError)


func _加入房间() -> void:
	_待加入地址 = %AddressEdit.text.strip_edges()
	_待加入端口 = int(%PortSpin.value)
	_正在提示密码 = false
	if _network.JoinRoom(_待加入地址, _待加入端口, _player_name(), %房间密码输入.text.strip_edges()):
		_set_status(tr("连接成功，等待房主开始。"))
		_show_room()
	else:
		_show_room_error(tr("连接失败：%s") % _network.LastError)


func _on_color_selected(index: int) -> void:
	_network.SetProfile(_player_name(), int(%ColorOption.get_item_id(index)))


func _on_slot_team_selected(index: int, seat: int) -> void:
	_slot_teams[seat] = index
	_network.SetSeat(seat, index, int(_slot_civs.get(seat, 0)))


func _当槽位文明选择(index: int, seat: int, option: OptionButton) -> void:
	var 文明编号 := option.get_item_id(index)
		_slot_civs[seat] = 文明编号
		_network.SetSeat(seat, int(_slot_teams.get(seat, seat)), 文明编号)


func _on_slot_kind_selected(index: int, seat: int) -> void:
	_slot_kinds[seat] = index
	_network.SetSeatType(seat, index, int(_slot_difficulties.get(seat, 2)))


func _on_slot_difficulty_selected(index: int, seat: int) -> void:
	_slot_difficulties[seat] = index
	_network.SetSeatType(seat, SEAT_COMPUTER, index)


func _踢出座位(seat: int) -> void:
	_network.踢出座位(seat)


## 选中模式时把预设套到资源/时代/胜利条件控件，再随其他设置一起推给服务器；之后仍可逐项微调。
func _on_game_mode_selected(index: int) -> void:
	var preset: Dictionary = MatchSetup.game_mode_preset(MatchSetup.GAME_MODES[index])
	_resource_option.select(int(preset["资源档位"]))
	_age_option.select(maxi(0, MatchSetup.STARTING_AGES.find(int(preset["起始时代"]))))
	var victory_value := int(preset["胜利条件"])
	for check_index in _rule_checks.size():
		var check: CheckButton = _rule_checks[check_index]
		check.set_pressed_no_signal(victory_value < 0 or (victory_value & int(_rule_ids[check_index])) != 0)
	_push_rules()


func _on_settings_changed(_unused: Variant = null) -> void:
	_push_rules()


func _on_seed_submitted(_text: String) -> void:
	_push_rules()


func _on_random_seed_pressed() -> void:
	_seed_edit.text = str(randi_range(1, 2147483646))
	_push_rules()


func _seed_value() -> int:
	var text := _seed_edit.text.strip_edges()
	if text.is_valid_int():
		return maxi(1, int(text))
	return MatchSetup.DEFAULT_SEED


func _push_rules() -> void:
	if _network == null or not _network.IsHost:
		return
	var map_type := int(_map_option.get_item_id(_map_option.selected))
	var mask := 0
	for index in _rule_checks.size():
		var check: CheckButton = _rule_checks[index]
		if check.button_pressed:
			mask |= int(_rule_ids[index])
	var size: Vector2i = MatchSetup.MAP_SIZES[_size_option.selected]
	var preset: Array = MatchSetup.STARTING_RESOURCE_PRESETS[_resource_option.selected]
	var age: int = MatchSetup.STARTING_AGES[_age_option.selected]
	var visibility: int = MatchSetup.VISIBILITIES[_visibility_option.selected]
	var population_cap: int = MatchSetup.人口上限档位[_population_cap_option.selected]
	var game_speed := _speed_option.selected
	var lock_teams := 1 if _lock_teams_check.button_pressed else 0
	var game_mode: int = MatchSetup.GAME_MODES[_game_mode_option.selected]
	_network.SetRules(
		map_type, mask, size.x, size.y, _seed_value(),
		int(preset[0]), int(preset[1]), int(preset[2]), int(preset[3]), age, visibility,
		population_cap, game_speed, lock_teams, game_mode)


func _on_ready_toggled(pressed: bool) -> void:
	_network.SetReady(pressed)


func _on_name_submitted(_text: String) -> void:
	_network.SetProfile(_player_name(), int(%ColorOption.get_selected_id()))


func _on_start_pressed() -> void:
	_push_rules()
	_network.RequestStart()


func _on_leave_pressed() -> void:
	_network.Leave()
	get_tree().change_scene_to_file(MENU_SCENE)


func _on_back_pressed() -> void:
	_network.Leave()
	get_tree().change_scene_to_file(MENU_SCENE)


func _排空聊天() -> void:
	for 消息: Dictionary in _network.DrainChat():
		var 频道 := tr("队伍") if int(消息["channel"]) == 1 else tr("全体")
		_追加聊天行("[%s][%s] %s" % [str(消息["sender_name"]), 频道, str(消息["text"])])


func _追加聊天行(文本: String) -> void:
	%聊天记录.add_text("%s\n" % 文本)
	%聊天记录.scroll_to_line(maxi(0, %聊天记录.get_line_count() - 1))


func _发送聊天(文本: String) -> void:
	var 内容 := 文本.strip_edges()
	if 内容.is_empty():
		return
	_network.SendChat(0, 内容)
	_追加聊天行(tr("[你][全体] %s") % 内容)
	%聊天输入.clear()


func _按下发送() -> void:
	_发送聊天(%聊天输入.text)
	%聊天输入.grab_focus()


func _player_name() -> String:
	var player_name: String = %NameEdit.text.strip_edges()
	return player_name if not player_name.is_empty() else tr("玩家")


func _set_status(text: String) -> void:
	%StatusLabel.text = text


func _show_room_error(text: String) -> void:
	%RoomError.text = text
	%RoomError.show()
