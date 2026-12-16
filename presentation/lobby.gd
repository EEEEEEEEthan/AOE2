extends Control
## 多人大厅：建房/按地址加入、房间槽位与准备状态、房主开始对局。

const 主菜单场景路径 := "res://presentation/main_menu.tscn"
const 对局场景路径 := "res://presentation/main.tscn"
const 地图编号表 := [
	MatchSetup.ARABIA_MAP_TYPE,
	MatchSetup.ISLANDS_MAP_TYPE,
	MatchSetup.BLACK_FOREST_MAP_TYPE,
	MatchSetup.ARENA_MAP_TYPE,
]
const 地图名称表 := [
	MatchSetup.ARABIA_MAP_NAME,
	MatchSetup.ISLANDS_MAP_NAME,
	MatchSetup.BLACK_FOREST_MAP_NAME,
	MatchSetup.ARENA_MAP_NAME,
]
const 座位开放 := 0
const 座位电脑 := 1
const 座位关闭 := 2
const 座位类型名称表 := ["开放", "电脑", "关闭座位"]
const 电脑难度名称表 := SettingsStore.DIFFICULTY_LABELS

var _联机会话: MultiplayerSession
var _房间版本 := -1
var _正在交接 := false
var _可选文明编号 := PackedInt32Array()
var _可选文明名称 := PackedStringArray()
var _游戏模式选项: OptionButton
var _地图选项: OptionButton
var _尺寸选项: OptionButton
var _可见性选项: OptionButton
var _人口上限选项: OptionButton
var _速度选项: OptionButton
var _锁定队伍勾选: CheckButton
var _全科技勾选: CheckButton
var _起始资源选项: OptionButton
var _起始时代选项: OptionButton
var _种子输入: LineEdit
var _规则编号表: Array = []
var _规则勾选: Array = []
var _槽位队伍: Dictionary = {}
var _槽位文明: Dictionary = {}
var _槽位类型: Dictionary = {}
var _槽位难度: Dictionary = {}
var _槽位延迟标签: Dictionary = {}
var _密码对话框: ConfirmationDialog
var _密码输入框: LineEdit
var _待加入地址 := ""
var _待加入端口 := 0
var _待加入为观战 := false
var _正在提示密码 := false
var _观战按钮: Button
var _观战列表: VBoxContainer
var _发现版本 := -1


func _ready() -> void:
	_联机会话 = MultiplayerSession.new()
	add_child(_联机会话)
	%RoomPanel.hide()
	%RoomError.hide()
	%StartButton.hide()
	_本地化静态界面()
	var 颜色名称: Array = []
	for entry: Dictionary in PlayerColors.DEFAULT_TEAMS:
		颜色名称.append(entry["name"])
	for index in 颜色名称.size():
		%ColorOption.add_item(tr(str(颜色名称[index])), index)
	_绑定选项文本(%ColorOption, 颜色名称)
	_可选文明名称 = _读取可选文明()
	_构建房主设置()
	_构建观战界面()
	_构建密码对话框()
	_设置状态(tr("输入名称后创建房间，或填写房主地址加入。"))
	%NameEdit.text = tr("玩家")
	%空房间提示.show()
	_当刷新房间按下()


## 观战入口与观战者列表：观战者不占玩家位，满员后仍可加入。
func _构建观战界面() -> void:
	var 动作行 := %JoinButton.get_parent() as HBoxContainer
	_观战按钮 = Button.new()
	_观战按钮.name = "以观战者加入按钮"
	_观战按钮.custom_minimum_size = Vector2(160, 40)
	_绑定文本(_观战按钮, "以观战者加入")
	_观战按钮.pressed.connect(_当观战加入按下)
	动作行.add_child(_观战按钮)
	动作行.move_child(_观战按钮, %JoinButton.get_index() + 1)
	_观战列表 = VBoxContainer.new()
	_观战列表.name = "观战者列表"
	_观战列表.add_theme_constant_override("separation", 4)
	var 内容 := %SlotsList.get_parent()
	内容.add_child(_观战列表)
	内容.move_child(_观战列表, %SlotsList.get_index() + 1)


## 加入加密房间时弹出的密码输入框；确认后用新密码重试连接。
func _构建密码对话框() -> void:
	_密码对话框 = ConfirmationDialog.new()
	_密码对话框.dialog_hide_on_ok = true
	_密码对话框.title = tr("输入房间密码")
	_密码输入框 = LineEdit.new()
	_密码输入框.secret = true
	_密码输入框.custom_minimum_size = Vector2(240, 0)
	_密码输入框.placeholder_text = tr("房间密码")
	_密码对话框.add_child(_密码输入框)
	_密码对话框.confirmed.connect(_确认密码)
	add_child(_密码对话框)


## 轮询会话层的异步发现结果，版本变化时重建房间列表；搜索中显示进度提示。
func _刷新房间发现界面() -> void:
	var 版本 := int(_联机会话.发现版本)
	if 版本 != _发现版本:
		_发现版本 = 版本
		_重建房间列表(_联机会话.房间列表())
	if _联机会话.正在发现:
		%发现状态标签.text = tr("正在搜索房间…")
	elif %房间列表容器.get_child_count() > 0:
		%发现状态标签.text = tr("发现 %d 个房间") % %房间列表容器.get_child_count()
	else:
		%发现状态标签.text = ""


## 刷新按钮：让会话层重新广播查询，结束后由 _process 轮询结果更新列表。
func _当刷新房间按下() -> void:
	if _联机会话 == null:
		return
	if _联机会话.刷新房间列表():
		%发现状态标签.text = tr("正在搜索房间…")


## 每个房间一行按钮，展示房主、地图、人数与密码标记；点击即尝试加入。
func _重建房间列表(房间表: Array) -> void:
	for child in %房间列表容器.get_children():
		%房间列表容器.remove_child(child)
		child.queue_free()
	%空房间提示.visible = 房间表.is_empty()
	for 项: Dictionary in 房间表:
		var 按钮 := Button.new()
		按钮.alignment = HORIZONTAL_ALIGNMENT_LEFT
		按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		按钮.custom_minimum_size = Vector2(0, 42)
		var 密码标记 := tr("已加密") if bool(项.get("has_password", false)) else tr("公开")
		按钮.text = tr("房主：%s　地图：%s　人数：%d/%d　%s") % [
			str(项.get("host_name", "")),
			tr(str(项.get("map_name", "阿拉伯"))),
			int(项.get("player_count", 0)),
			int(项.get("max_players", 0)),
			密码标记,
		]
		按钮.pressed.connect(_当房间项按下.bind(项))
		%房间列表容器.add_child(按钮)


## 点击发现的房间项：复用地址/端口直连流程，加密房间先弹密码对话框再重试。
func _当房间项按下(房间: Dictionary) -> void:
	_待加入地址 = str(房间.get("address", ""))
	_待加入端口 = int(房间.get("port", 0))
	if _待加入地址.is_empty() or _待加入端口 <= 0:
		_显示房间错误(tr("房间信息无效，请刷新后重试。"))
		return
	%AddressEdit.text = _待加入地址
	%PortSpin.value = _待加入端口
	if bool(房间.get("has_password", false)) and %房间密码输入.text.strip_edges().is_empty():
		_正在提示密码 = false
		_弹出密码对话框()
		return
	_加入房间()


## 把场景内静态控件绑定到翻译键，语言变化时由 Settings 统一刷新。
func _本地化静态界面() -> void:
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
		"Margin/Content/房间列表区/房间列表边距/房间列表内容/房间列表标题行/房间列表标题": "房间列表",
		"Margin/Content/房间列表区/房间列表边距/房间列表内容/房间列表标题行/刷新房间按钮": "刷新",
		"Margin/Content/房间列表区/房间列表边距/房间列表内容/空房间提示": "暂未发现房间，点击刷新重试。",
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
			_绑定文本(control, bindings[path])
	var settings = get_node_or_null("/root/Settings")
	if settings != null:
		settings.绑定静态文案(self)
	%RoomInfo.text = tr("地图：阿拉伯")
	%聊天记录.text = tr("[系统] 进入房间，可在此交流。")
	%聊天输入.placeholder_text = tr("输入消息…")


func _绑定文本(control: Control, key: String) -> void:
	var settings = get_node_or_null("/root/Settings")
	if settings != null:
		settings.bind_text(control, key)
	else:
		control.text = tr(key)


func _绑定选项文本(option: OptionButton, keys: Array) -> void:
	var settings = get_node_or_null("/root/Settings")
	if settings != null:
		settings.bind_option_items(option, keys)


func _读取可选文明() -> PackedStringArray:
	_可选文明编号 = PackedInt32Array()
	var names := PackedStringArray()
	var probe := GameBridge.new()
	for 条目: Dictionary in probe.可选文明列表():
		_可选文明编号.append(int(条目["id"]))
		names.append(str(条目["name"]))
	probe.free()
	return names


## 房主设置区：地图类型/尺寸、起始资源、起始时代、种子与胜利条件。
## 放在槽位列表下方，非房主只读显示。选项档位复用 MatchSetup 常量，与单人设置保持一致。
func _构建房主设置() -> void:
	var room_content := %SlotsList.get_parent()
	var title := Label.new()
	_绑定文本(title, "房主设置")
	room_content.add_child(title)
	room_content.move_child(title, %SlotsList.get_index() + 1)

	var type_row := HBoxContainer.new()
	type_row.add_theme_constant_override("separation", 12)
	room_content.add_child(type_row)
	room_content.move_child(type_row, title.get_index() + 1)
	var mode_caption := Label.new()
	_绑定文本(mode_caption, "游戏模式")
	type_row.add_child(mode_caption)
	_游戏模式选项 = OptionButton.new()
	for index in MatchSetup.GAME_MODE_NAMES.size():
		_游戏模式选项.add_item(tr(str(MatchSetup.GAME_MODE_NAMES[index])), index)
	type_row.add_child(_游戏模式选项)
	var map_caption := Label.new()
	_绑定文本(map_caption, "地图")
	type_row.add_child(map_caption)
	_地图选项 = OptionButton.new()
	for index in 地图编号表.size():
		_地图选项.add_item(tr(地图名称表[index]), 地图编号表[index])
	type_row.add_child(_地图选项)
	var size_caption := Label.new()
	_绑定文本(size_caption, "尺寸")
	type_row.add_child(size_caption)
	_尺寸选项 = OptionButton.new()
	for index in MatchSetup.MAP_SIZE_NAMES.size():
		_尺寸选项.add_item(tr(str(MatchSetup.MAP_SIZE_NAMES[index])), index)
	_尺寸选项.select(1)
	type_row.add_child(_尺寸选项)
	var visibility_caption := Label.new()
	_绑定文本(visibility_caption, "显示地图")
	type_row.add_child(visibility_caption)
	_可见性选项 = OptionButton.new()
	for index in MatchSetup.VISIBILITY_NAMES.size():
		_可见性选项.add_item(tr(str(MatchSetup.VISIBILITY_NAMES[index])), index)
	type_row.add_child(_可见性选项)
	var population_caption := Label.new()
	_绑定文本(population_caption, "人口上限")
	type_row.add_child(population_caption)
	_人口上限选项 = OptionButton.new()
	for index in MatchSetup.人口上限档位.size():
		_人口上限选项.add_item(str(MatchSetup.人口上限档位[index]), index)
	_人口上限选项.select(MatchSetup.人口上限档位.find(MatchSetup.默认人口上限))
	type_row.add_child(_人口上限选项)

	var economy_row := HBoxContainer.new()
	economy_row.add_theme_constant_override("separation", 12)
	room_content.add_child(economy_row)
	room_content.move_child(economy_row, type_row.get_index() + 1)
	var resource_caption := Label.new()
	_绑定文本(resource_caption, "起始资源")
	economy_row.add_child(resource_caption)
	_起始资源选项 = OptionButton.new()
	for index in MatchSetup.STARTING_RESOURCE_NAMES.size():
		_起始资源选项.add_item(tr(str(MatchSetup.STARTING_RESOURCE_NAMES[index])), index)
	economy_row.add_child(_起始资源选项)
	var age_caption := Label.new()
	_绑定文本(age_caption, "起始时代")
	economy_row.add_child(age_caption)
	_起始时代选项 = OptionButton.new()
	for index in MatchSetup.STARTING_AGE_NAMES.size():
		_起始时代选项.add_item(tr(str(MatchSetup.STARTING_AGE_NAMES[index])), index)
	economy_row.add_child(_起始时代选项)
	var seed_caption := Label.new()
	_绑定文本(seed_caption, "种子")
	economy_row.add_child(seed_caption)
	_种子输入 = LineEdit.new()
	_种子输入.text = str(MatchSetup.DEFAULT_SEED)
	_种子输入.custom_minimum_size = Vector2(140, 0)
	economy_row.add_child(_种子输入)
	var seed_button := Button.new()
	_绑定文本(seed_button, "随机")
	seed_button.pressed.connect(_当随机种子按下)
	economy_row.add_child(seed_button)

	var pace_row := HBoxContainer.new()
	pace_row.add_theme_constant_override("separation", 12)
	room_content.add_child(pace_row)
	room_content.move_child(pace_row, economy_row.get_index() + 1)
	var speed_caption := Label.new()
	_绑定文本(speed_caption, "游戏速度")
	pace_row.add_child(speed_caption)
	_速度选项 = OptionButton.new()
	for index in SettingsStore.GAME_SPEED_LABELS.size():
		_速度选项.add_item(str(SettingsStore.GAME_SPEED_LABELS[index]), index)
	_速度选项.select(1)
	pace_row.add_child(_速度选项)
	_锁定队伍勾选 = CheckButton.new()
	_绑定文本(_锁定队伍勾选, "锁定队伍")
	_锁定队伍勾选.set_pressed_no_signal(false)
	pace_row.add_child(_锁定队伍勾选)
	_全科技勾选 = CheckButton.new()
	_绑定文本(_全科技勾选, "全科技")
	_全科技勾选.set_pressed_no_signal(false)
	pace_row.add_child(_全科技勾选)

	var rule_row := HBoxContainer.new()
	rule_row.add_theme_constant_override("separation", 12)
	room_content.add_child(rule_row)
	room_content.move_child(rule_row, economy_row.get_index() + 1)
	var rule_caption := Label.new()
	_绑定文本(rule_caption, "胜利条件")
	rule_row.add_child(rule_caption)
	_规则编号表 = MatchSetup.可达胜利条件()
	var rule_names: Array = MatchSetup.可达胜利条件名称()
	var 默认规则 := MatchSetup.standard_victory_rules()
	for index in _规则编号表.size():
		var check := CheckButton.new()
		_绑定文本(check, str(rule_names[index]))
		check.set_pressed_no_signal((默认规则 & int(_规则编号表[index])) != 0)
		rule_row.add_child(check)
		_规则勾选.append(check)

	_游戏模式选项.item_selected.connect(_当游戏模式选择)
	_地图选项.item_selected.connect(_当设置变更)
	_尺寸选项.item_selected.connect(_当设置变更)
	_可见性选项.item_selected.connect(_当设置变更)
	_人口上限选项.item_selected.connect(_当设置变更)
	_速度选项.item_selected.connect(_当设置变更)
	_锁定队伍勾选.toggled.connect(_当设置变更)
	_全科技勾选.toggled.connect(_当设置变更)
	_起始资源选项.item_selected.connect(_当设置变更)
	_起始时代选项.item_selected.connect(_当设置变更)
	_种子输入.text_submitted.connect(_当种子提交)
	_种子输入.focus_exited.connect(_当设置变更)
	for check: CheckButton in _规则勾选:
		check.toggled.connect(_当设置变更)


func _process(_delta: float) -> void:
	if _联机会话 == null or _正在交接:
		return
	_排空聊天()
	_刷新房间发现界面()
	var room: Dictionary = _联机会话.Snapshot()
	if int(room.get("version", -1)) != _房间版本:
		_房间版本 = int(room.get("version", -1))
		_刷新房间(room)
	_刷新延迟标签()
	var error: String = str(room.get("error", ""))
	if not error.is_empty():
		_设置状态("")
		_显示房间错误(error)
		if not _联机会话.IsHost and not _正在提示密码 and error.contains("密码"):
			_弹出密码对话框()
	if bool(room.get("started", false)) and _联机会话.MatchStarted:
		_进入对局()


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
	var 已连接 := false
	if _待加入为观战:
		已连接 = _联机会话.以观战者加入房间(_待加入地址, _待加入端口, _玩家名称(), %房间密码输入.text.strip_edges())
	else:
		已连接 = _联机会话.加入房间(_待加入地址, _待加入端口, _玩家名称(), %房间密码输入.text.strip_edges())
	if 已连接:
		_显示房间()
	else:
		_显示房间错误(tr("连接失败：%s") % _联机会话.LastError)


func _进入对局() -> void:
	_正在交接 = true
	_设置状态(tr("对局开始，正在载入…"))
	_联机会话.PrepareHandoff()
	MatchSetup.set_network(_联机会话)
	remove_child(_联机会话)
	_联机会话 = null
	get_tree().change_scene_to_file(对局场景路径)


func _刷新房间(room: Dictionary) -> void:
	var slots: Array = room.get("slots", [])
	if slots.is_empty():
		return
	%RoomError.hide()
	_显示房间()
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
	_槽位队伍.clear()
	_槽位文明.clear()
	_槽位类型.clear()
	_槽位难度.clear()
	for slot: Dictionary in slots:
		_槽位队伍[int(slot["seat"])] = int(slot["team"])
		_槽位文明[int(slot["seat"])] = int(slot["civ"])
		_槽位类型[int(slot["seat"])] = int(slot.get("kind", 座位开放))
		_槽位难度[int(slot["seat"])] = int(slot.get("difficulty", 2))
	_刷新房主设置(room)
	var locked_teams := int(room.get("lock_teams", 0)) != 0
	_槽位延迟标签.clear()
	for 子节点 in %SlotsList.get_children():
		子节点.queue_free()
	var all_ready := true
	for slot: Dictionary in slots:
		%SlotsList.add_child(_生成槽位行(slot, slots.size(), locked_teams))
		if int(slot.get("kind", 座位开放)) == 座位开放 \
				and bool(slot.get("occupied", false)) \
				and int(slot["seat"]) != host_seat and not bool(slot["ready"]):
			all_ready = false
	%StartButton.visible = _联机会话.IsHost
	%StartButton.disabled = not all_ready
	_刷新己方控件(slots, int(room.get("my_seat", -1)))
	_刷新观战者列表(room)
	if _联机会话.是否观战者:
		%ReadyCheck.hide()
		%ColorOption.hide()
		_设置状态(tr("已以观战者身份加入，等待房主开始或直接观看对局。"))
	elif _联机会话.IsHost:
		_设置状态(tr("房间已创建，等待其他玩家准备。"))
	else:
		_设置状态(tr("已连接到房间，等待房主开始。"))


## 重建观战者名单与人数上限；房主可在此踢出指定观战者。
func _刷新观战者列表(room: Dictionary) -> void:
	for 子节点 in _观战列表.get_children():
		子节点.queue_free()
	var 名单: Array = room.get("spectators", [])
	_观战列表.add_child(_生成观战标签(
		tr("观战者（%d/%d）") % [名单.size(), int(room.get("spectator_max", 0))]))
	for 项: Dictionary in 名单:
		var 行 := HBoxContainer.new()
		行.add_theme_constant_override("separation", 8)
		var 名字标签 := Label.new()
		名字标签.text = str(项.get("name", tr("观战者")))
		名字标签.custom_minimum_size = Vector2(160, 0)
		行.add_child(名字标签)
		if _联机会话.IsHost:
			var 按钮 := Button.new()
			按钮.text = tr("踢出")
			按钮.custom_minimum_size = Vector2(70, 0)
			按钮.pressed.connect(_联机会话.踢出观战者.bind(int(项.get("index", 0))))
			行.add_child(按钮)
		_观战列表.add_child(行)


func _生成观战标签(文本: String) -> Label:
	var 标签 := Label.new()
	标签.text = 文本
	return 标签


func _刷新房主设置(room: Dictionary) -> void:
	var host: bool = _联机会话.IsHost
	var game_mode := int(room.get("game_mode", MatchSetup.GAME_MODE_STANDARD))
	var game_mode_index := MatchSetup.GAME_MODES.find(game_mode)
	_游戏模式选项.select(game_mode_index if game_mode_index >= 0 else 0)
	_游戏模式选项.disabled = not host
	var map_type := int(room.get("map_type", 0))
	var map_index := 地图编号表.find(map_type)
	_地图选项.select(map_index if map_index >= 0 else 0)
	_地图选项.disabled = not host
	var width := int(room.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH))
	var height := int(room.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT))
	var size_index := MatchSetup.尺寸下标(width, height)
	_尺寸选项.select(size_index if size_index >= 0 else 1)
	_尺寸选项.disabled = not host
	var visibility := int(room.get("visibility", MatchSetup.VISIBILITY_NORMAL))
	var visibility_index := MatchSetup.显示地图下标(visibility)
	_可见性选项.select(visibility_index if visibility_index >= 0 else 0)
	_可见性选项.disabled = not host
	var population_cap := int(room.get("population_cap_max", MatchSetup.默认人口上限))
	var population_cap_index := MatchSetup.人口上限档位.find(population_cap)
	_人口上限选项.select(population_cap_index if population_cap_index >= 0 else 0)
	_人口上限选项.disabled = not host
	var speed := int(room.get("game_speed", 1))
	_速度选项.select(clampi(speed, 0, SettingsStore.GAME_SPEED_LABELS.size() - 1))
	_速度选项.disabled = not host
	_锁定队伍勾选.set_pressed_no_signal(int(room.get("lock_teams", 0)) != 0)
	_锁定队伍勾选.disabled = not host
	_全科技勾选.set_pressed_no_signal(int(room.get("all_techs", 0)) != 0)
	_全科技勾选.disabled = not host
	_起始资源选项.select(maxi(MatchSetup.起始资源下标值(
		int(room.get("starting_wood", -1)), int(room.get("starting_food", -1)),
		int(room.get("starting_gold", -1)), int(room.get("starting_stone", -1))), 0))
	_起始资源选项.disabled = not host
	var age := int(room.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))
	var age_index := MatchSetup.起始时代下标(age)
	_起始时代选项.select(age_index if age_index >= 0 else 0)
	_起始时代选项.disabled = not host
	var seed := int(room.get("seed", MatchSetup.DEFAULT_SEED))
	if not _种子输入.has_focus():
		_种子输入.text = str(seed)
	_种子输入.editable = host
	var rule_mask := int(room.get("rule_mask", 0))
	for index in _规则勾选.size():
		var check: CheckButton = _规则勾选[index]
		check.set_pressed_no_signal((rule_mask & int(_规则编号表[index])) != 0)
		check.disabled = not host


func _生成槽位行(slot: Dictionary, player_count: int, locked_teams: bool) -> HBoxContainer:
	var seat_id := int(slot["seat"])
	var kind := int(slot.get("kind", 座位开放))
	var occupied := bool(slot.get("occupied", false))
	var is_host: bool = _联机会话.IsHost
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
	if kind == 座位关闭:
		var closed_label := Label.new()
		closed_label.text = tr("空位（已关闭，不参战）")
		closed_label.custom_minimum_size = Vector2(260, 0)
		row.add_child(closed_label)
	elif kind == 座位电脑 and not occupied:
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
		team_option.disabled = not editable_human or (locked_teams and not _联机会话.IsHost)
		team_option.item_selected.connect(_当槽位队伍选择.bind(seat_id))
		row.add_child(team_option)
		civ_option.add_item(tr("随机"), MatchSetup.随机文明)
		for 文明下标 in _可选文明名称.size():
			civ_option.add_item(_可选文明名称[文明下标], _可选文明编号[文明下标])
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
	for index in 座位类型名称表.size():
		kind_option.add_item(tr(座位类型名称表[index]), index)
	kind_option.select(clampi(kind, 0, 座位类型名称表.size() - 1))
	kind_option.disabled = not is_host or occupied
	kind_option.item_selected.connect(_当槽位类型选择.bind(seat_id))
	row.add_child(kind_option)

	if kind == 座位电脑 and not occupied:
		var difficulty_option := OptionButton.new()
		difficulty_option.custom_minimum_size = Vector2(90, 0)
		for index in 电脑难度名称表.size():
			difficulty_option.add_item(tr(电脑难度名称表[index]), index)
		difficulty_option.select(clampi(
			int(_槽位难度.get(seat_id, 2)), 0, 电脑难度名称表.size() - 1))
		difficulty_option.disabled = not is_host
		difficulty_option.item_selected.connect(_当槽位难度选择.bind(seat_id))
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
	for 项: Dictionary in _联机会话.逐座位延迟():
		延迟表[int(项["seat"])] = 项
	var 我的座位 := int(_联机会话.MySeat)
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


func _刷新己方控件(slots: Array, my_seat: int) -> void:
	for slot: Dictionary in slots:
		if int(slot["seat"]) != my_seat:
			continue
		%ColorOption.select(int(slot["color"]) % PlayerColors.MAX_PLAYERS)
		%ReadyCheck.set_pressed_no_signal(bool(slot["ready"]))
		return


func _显示房间() -> void:
	%房间列表区.hide()
	%RoomPanel.show()
	%HostButton.disabled = true
	%JoinButton.disabled = true
	if _观战按钮 != null:
		_观战按钮.disabled = true


func _创建房间() -> void:
	if _联机会话.HostRoom(int(%PortSpin.value), _玩家名称(), %房间密码输入.text.strip_edges()):
		_设置状态(tr("房间已创建，等待其他玩家加入。"))
		_显示房间()
	else:
		_显示房间错误(tr("无法创建房间：%s") % _联机会话.LastError)


func _加入房间() -> void:
	_待加入地址 = %AddressEdit.text.strip_edges()
	_待加入端口 = int(%PortSpin.value)
	_待加入为观战 = false
	_正在提示密码 = false
	if _联机会话.加入房间(_待加入地址, _待加入端口, _玩家名称(), %房间密码输入.text.strip_edges()):
		_设置状态(tr("连接成功，等待房主开始。"))
		_显示房间()
	else:
		_显示房间错误(tr("连接失败：%s") % _联机会话.LastError)


## 以观战者身份加入同一房间：不占玩家位，满员时同样允许。
func _当观战加入按下() -> void:
	_待加入地址 = %AddressEdit.text.strip_edges()
	_待加入端口 = int(%PortSpin.value)
	_待加入为观战 = true
	_正在提示密码 = false
	if _联机会话.以观战者加入房间(_待加入地址, _待加入端口, _玩家名称(), %房间密码输入.text.strip_edges()):
		_设置状态(tr("正在以观战者身份连接房间。"))
		_显示房间()
	else:
		_显示房间错误(tr("连接失败：%s") % _联机会话.LastError)


func _当颜色选择(index: int) -> void:
	_联机会话.SetProfile(_玩家名称(), int(%ColorOption.get_item_id(index)))


func _当槽位队伍选择(index: int, seat: int) -> void:
	_槽位队伍[seat] = index
	_联机会话.SetSeat(seat, index, int(_槽位文明.get(seat, MatchSetup.随机文明)))


func _当槽位文明选择(index: int, seat: int, option: OptionButton) -> void:
	var 文明编号 := option.get_item_id(index)
	_槽位文明[seat] = 文明编号
	_联机会话.SetSeat(seat, int(_槽位队伍.get(seat, seat)), 文明编号)


func _当槽位类型选择(index: int, seat: int) -> void:
	_槽位类型[seat] = index
	_联机会话.SetSeatType(seat, index, int(_槽位难度.get(seat, 2)))


func _当槽位难度选择(index: int, seat: int) -> void:
	_槽位难度[seat] = index
	_联机会话.SetSeatType(seat, 座位电脑, index)


func _踢出座位(seat: int) -> void:
	_联机会话.踢出座位(seat)


## 选中模式时把预设套到资源/时代/胜利条件控件，再随其他设置一起推给服务器；之后仍可逐项微调。
func _当游戏模式选择(index: int) -> void:
	var preset: Dictionary = MatchSetup.game_mode_preset(MatchSetup.GAME_MODES[index])
	_起始资源选项.select(int(preset["资源档位"]))
	_起始时代选项.select(maxi(0, MatchSetup.STARTING_AGES.find(int(preset["起始时代"]))))
	var victory_value := int(preset["胜利条件"])
	var 目标规则 := MatchSetup.standard_victory_rules() if victory_value < 0 else victory_value
	for check_index in _规则勾选.size():
		var check: CheckButton = _规则勾选[check_index]
		check.set_pressed_no_signal((目标规则 & int(_规则编号表[check_index])) != 0)
	_推送规则()


func _当设置变更(_unused: Variant = null) -> void:
	_推送规则()


func _当种子提交(_text: String) -> void:
	_推送规则()


func _当随机种子按下() -> void:
	_种子输入.text = str(randi_range(1, 2147483646))
	_推送规则()


func _读取种子值() -> int:
	var text := _种子输入.text.strip_edges()
	if text.is_valid_int():
		return maxi(1, int(text))
	return MatchSetup.DEFAULT_SEED


func _推送规则() -> void:
	if _联机会话 == null or not _联机会话.IsHost:
		return
	var map_type := int(_地图选项.get_item_id(_地图选项.selected))
	var mask := 0
	for index in _规则勾选.size():
		var check: CheckButton = _规则勾选[index]
		if check.button_pressed:
			mask |= int(_规则编号表[index])
	var size: Vector2i = MatchSetup.MAP_SIZES[_尺寸选项.selected]
	var preset: Array = MatchSetup.STARTING_RESOURCE_PRESETS[_起始资源选项.selected]
	var age: int = MatchSetup.STARTING_AGES[_起始时代选项.selected]
	var visibility: int = MatchSetup.VISIBILITIES[_可见性选项.selected]
	var population_cap: int = MatchSetup.人口上限档位[_人口上限选项.selected]
	var game_speed := _速度选项.selected
	var lock_teams := 1 if _锁定队伍勾选.button_pressed else 0
	var game_mode: int = MatchSetup.GAME_MODES[_游戏模式选项.selected]
	var 全科技 := 1 if _全科技勾选.button_pressed else 0
	_联机会话.SetRules(
		map_type, mask, size.x, size.y, _读取种子值(),
		int(preset[0]), int(preset[1]), int(preset[2]), int(preset[3]), age, visibility,
		population_cap, game_speed, lock_teams, game_mode, 全科技)


func _当准备切换(pressed: bool) -> void:
	_联机会话.SetReady(pressed)


func _当名称提交(_text: String) -> void:
	_联机会话.SetProfile(_玩家名称(), int(%ColorOption.get_selected_id()))


func _当开始按下() -> void:
	_推送规则()
	_联机会话.RequestStart()


func _当离开按下() -> void:
	_联机会话.Leave()
	get_tree().change_scene_to_file(主菜单场景路径)


func _当返回按下() -> void:
	_联机会话.Leave()
	get_tree().change_scene_to_file(主菜单场景路径)


func _排空聊天() -> void:
	for 消息: Dictionary in _联机会话.DrainChat():
		var 频道 := tr("队伍") if int(消息["channel"]) == 1 else tr("全体")
		_追加聊天行("[%s][%s] %s" % [str(消息["sender_name"]), 频道, str(消息["text"])])


func _追加聊天行(文本: String) -> void:
	%聊天记录.add_text("%s\n" % 文本)
	%聊天记录.scroll_to_line(maxi(0, %聊天记录.get_line_count() - 1))


func _发送聊天(文本: String) -> void:
	var 内容 := 文本.strip_edges()
	if 内容.is_empty():
		return
	_联机会话.SendChat(0, 内容)
	_追加聊天行(tr("[你][全体] %s") % 内容)
	%聊天输入.clear()


func _按下发送() -> void:
	_发送聊天(%聊天输入.text)
	%聊天输入.grab_focus()


func _玩家名称() -> String:
	var player_name: String = %NameEdit.text.strip_edges()
	return player_name if not player_name.is_empty() else tr("玩家")


func _设置状态(text: String) -> void:
	%StatusLabel.text = text


func _显示房间错误(text: String) -> void:
	%RoomError.text = text
	%RoomError.show()
