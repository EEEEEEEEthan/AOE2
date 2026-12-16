class_name GameHud
extends CanvasLayer

signal build_requested(building_type: int)
signal train_requested(unit_type: int, count: int)
signal production_cancel_requested(building_id: int, slot: int)
signal research_requested(tech_id: int)
signal age_up_requested(target_age: int)
signal stop_requested
signal attack_move_requested
signal patrol_requested
signal guard_requested
signal stance_requested
signal repair_requested
signal attack_ground_requested
signal heal_requested
signal convert_requested
signal pickup_relic_requested
signal deposit_relic_requested
signal delete_requested
signal return_to_work_requested
signal placement_cancelled
signal town_bell_toggled(enabled: bool)
signal auto_reseed_toggled(enabled: bool)
signal formation_requested(formation: int)
signal market_buy_requested(resource: int, amount: int)
signal market_sell_requested(resource: int, amount: int)
signal tribute_requested(target: int, resource: int, amount: int)
signal diplomacy_relation_requested(target: int, relation: int)
signal transport_unload_requested(ship_id: int)
signal garrison_release_requested(building_id: int)
signal gate_state_requested(gate_id: int, state: int)
signal reseed_farm_requested(building_id: int)
signal chat_submitted(channel: int, text: String)
signal map_signal_requested
signal notice_jump_requested(world_position: Vector2)

const FORMATION_NAMES := ["线列", "楔形", "方阵", "散开", "侧翼"]
const GAME_SPEEDS := [0.5, 1.0, 1.5, 2.0]
const 批量训练数量 := 5

const 顶栏脚本 = preload("res://presentation/hud顶栏.gd")
const 选择面板脚本 = preload("res://presentation/hud选择面板.gd")
const 命令卡脚本 = preload("res://presentation/hud命令卡.gd")
const 生产队列脚本 = preload("res://presentation/hud生产队列.gd")
const 市场外交脚本 = preload("res://presentation/hud市场外交.gd")
const 对话框脚本 = preload("res://presentation/hud对话框.gd")
const 通知脚本 = preload("res://presentation/hud通知.gd")
const 胜利进度脚本 = preload("res://presentation/hud胜利进度.gd")

# 实体种类、建筑状态与建筑/单位编号由 GameBridge 在 setup() 时注入，表现层不保留数值副本。
var _kind_unit := 0
var _kind_villager := 0
var _kind_monk := 0
var _kind_building := 0
var _kind_transport_ship := 0
var _state_foundation := 0
var _state_complete := 0
var _building_market := 0
var _building_town_center := 0
var _building_monastery := 0
var _building_fish_trap := 0
var _building_farm := 0
var _farm_reseed_cost := 0
var _unit_mangonel := 0
var _unit_trebuchet := 0
var _unit_fishing_ship := 0
var _gate_state_closed := 0
var _gate_state_open := 0
var _gate_state_locked := 0

var _building_costs: Dictionary = {}
var _building_ages: Dictionary = {}
var _建筑所需科技: Dictionary = {}
var _unit_costs: Dictionary = {}
var _town_bell_enabled := false
var _bridge: GameBridge
var _settings: SettingsStore

var _顶栏
var _选择面板
var _命令卡
var _生产队列
var _市场外交
var _对话框
var _通知
var _胜利进度

# 面板内部状态以只读属性暴露，保持既有自测与预览工具的访问路径。
var _建造按钮:
	get:
		return _命令卡.建造按钮 if _命令卡 != null else []
var _训练按钮:
	get:
		return _命令卡.训练按钮 if _命令卡 != null else []
var _科技按钮:
	get:
		return _命令卡.科技按钮 if _命令卡 != null else []
var _命令网格: GridContainer:
	get:
		return _命令卡.命令网格 if _命令卡 != null else null
var _当前页名称: String:
	get:
		return _命令卡.当前页名称 if _命令卡 != null else ""
var _玩家列表对话框: AcceptDialog:
	get:
		return _对话框.玩家列表对话框 if _对话框 != null else null
var _玩家列表单元格:
	get:
		return _对话框.玩家列表单元格 if _对话框 != null else []


func _ready() -> void:
	%SelectionBox.hide()
	%PlacementHint.hide()
	%NoticeLabel.text = ""
	%TooltipPanel.hide()
	%MarketPanel.hide()
	%DiplomacyPanel.hide()
	_settings = get_node_or_null("/root/Settings") as SettingsStore
	_顶栏 = 顶栏脚本.new(self)
	_选择面板 = 选择面板脚本.new(self)
	_命令卡 = 命令卡脚本.new(self)
	_生产队列 = 生产队列脚本.new(self)
	_市场外交 = 市场外交脚本.new(self)
	_对话框 = 对话框脚本.new(self)
	_通知 = 通知脚本.new(self)
	_胜利进度 = 胜利进度脚本.new(self)
	if _settings != null:
		_settings.locale_changed.connect(_on_locale_changed)
		_settings.bindings_changed.connect(_refresh_hotkey_labels)
	_紧凑化菜单栏()
	_命令卡.初始化()
	_市场外交.初始化()
	_通知.初始化()
	if _settings != null:
		_绑定小地图静态按钮()


## 菜单栏按钮收紧内边距，使其与资源顶栏同行且等高，并在 1280 宽度英文下不与资源条重叠。
func _紧凑化菜单栏() -> void:
	var 按钮行 := get_node_or_null("菜单栏/Margin/Row")
	if 按钮行 == null:
		return
	for 按钮 in 按钮行.get_children():
		for 状态名 in ["normal", "hover", "pressed", "disabled", "focus"]:
			var 样式 := 按钮.get_theme_stylebox(状态名, "Button").duplicate() as StyleBoxFlat
			if 样式 == null:
				continue
			样式.content_margin_left = 8.0
			样式.content_margin_top = 4.0
			样式.content_margin_right = 8.0
			样式.content_margin_bottom = 4.0
			按钮.add_theme_stylebox_override(状态名, 样式)


## 小地图视图与定位按钮的静态文字：绑定翻译键，语言切换时由 SettingsStore 统一刷新。
func _绑定小地图静态按钮() -> void:
	var 键表 := {
		"MapModeTerrainButton": "地形",
		"MapModeMilitaryButton": "军事",
		"MapModeEconomyButton": "经济",
		"LocateTownCenterButton": "城镇中心",
		"LocateMilitaryButton": "军事建筑",
		"LocatePrevEventButton": "上一事件",
		"LocateNextEventButton": "下一事件",
	}
	for 节点名 in 键表:
		var 按钮 := get_node_or_null("%" + 节点名) as Control
		if 按钮 != null:
			_settings.bind_text(按钮, 键表[节点名])


func _on_locale_changed(locale_code: String) -> void:
	_命令卡.刷新热键标签()
	_通知.本地化改变(locale_code)


func setup(bridge: GameBridge) -> void:
	_bridge = bridge
	_kind_unit = bridge.KindUnit
	_kind_villager = bridge.KindVillager
	_kind_monk = bridge.KindMonk
	_kind_building = bridge.KindBuilding
	_kind_transport_ship = bridge.KindTransportShip
	_state_foundation = bridge.BuildingStateFoundation
	_state_complete = bridge.BuildingStateComplete
	_building_market = bridge.BuildingTypeMarket
	_building_town_center = bridge.BuildingTypeTownCenter
	_building_monastery = bridge.BuildingTypeMonastery
	_building_fish_trap = bridge.BuildingTypeFishTrap
	_building_farm = bridge.BuildingTypeFarm
	_farm_reseed_cost = int(bridge.FarmReseedCost)
	_unit_mangonel = bridge.UnitTypeMangonel
	_unit_trebuchet = bridge.UnitTypeTrebuchet
	_unit_fishing_ship = bridge.UnitTypeFishingShip
	_gate_state_closed = bridge.GateStateClosed
	_gate_state_open = bridge.GateStateOpen
	_gate_state_locked = bridge.GateStateLocked
	_building_costs.clear()
	_building_ages.clear()
	_建筑所需科技.clear()
	for option: Dictionary in bridge.BuildingOptions():
		var type := int(option["id"])
		_building_costs[type] = option
		_building_ages[type] = int(option.get("age", 0))
		_建筑所需科技[type] = int(option.get("requires_tech", -1))
	_unit_costs.clear()
	for option: Dictionary in bridge.UnitOptions():
		_unit_costs[int(option["id"])] = option
	_命令卡.应用建造提示()
	_命令卡.应用单位提示()
	_命令卡.刷新热键标签()


func refresh(player: Dictionary, selection: Array, my_team: int) -> void:
	_顶栏.更新顶栏(player, _当前tick())
	_顶栏.更新闲置村民定位按钮()
	_顶栏.更新闲置军事定位按钮()
	_命令卡.更新建造按钮(player, selection, my_team)
	_命令卡.更新训练按钮(player, selection, my_team)
	_命令卡.更新研究按钮(player, selection, my_team)
	_市场外交.更新市场(player, selection, my_team)
	_市场外交.更新外交(my_team)
	_命令卡.更新运输卸载(selection, my_team)
	_命令卡.更新驻军放出(selection, my_team)
	_命令卡.更新城门按钮(selection, my_team)
	_命令卡.更新农田按钮(player, selection, my_team)
	_命令卡.更新行动按钮(selection, my_team)
	_生产队列.更新(selection, my_team)
	_选择面板.显示选择(selection)
	_命令卡.更新命令页()
	_胜利进度.更新(_bridge)
	if _对话框.目标可见():
		_对话框.刷新目标()
	if _对话框.玩家列表可见():
		_对话框.刷新玩家列表()


func _当前tick() -> int:
	return int(_bridge.ClientTick()) if _bridge != null else 0


func show_selection(selection: Array) -> void:
	_选择面板.显示选择(selection)


func set_placement_hint(building_name: String) -> void:
	_命令卡.设置放置提示(building_name)


func set_command_hint(text: String) -> void:
	_命令卡.设置命令提示(text)


func clear_placement_hint() -> void:
	_命令卡.清除放置提示()


func set_notice(text: String) -> void:
	_通知.设置通知(text)


func push_notification(text: String) -> void:
	_通知.推送通知(text)


## 追加带分类与可选世界坐标的事件通知，供通知流点击定位与「上/下一事件」共用。
func 推送事件通知(text: String, 分类: int, 世界坐标: Vector2 = Vector2(-1.0, -1.0), 同类键: String = "") -> void:
	_通知.推送事件(text, 分类, 世界坐标, 同类键)


func 筛选通知(分类: int) -> void:
	_通知.筛选(分类)


## 带世界坐标的事件记录，供「上一个 / 下一个事件」循环定位。
func 定位事件记录() -> Array:
	return _通知.定位事件()


func 通知事件() -> Array:
	return _通知.记录()


func push_chat_line(text: String, 频道: int = -1) -> void:
	_通知.推送聊天(text, 频道)


func 打开聊天() -> void:
	_通知.打开聊天()


func 关闭聊天() -> void:
	_通知.关闭聊天()


func 聊天面板打开() -> bool:
	return _通知.聊天面板打开()


func show_unit_tooltip(entry: Dictionary, screen_position: Vector2) -> void:
	_通知.显示单位提示(entry, screen_position)


func hide_unit_tooltip() -> void:
	_通知.隐藏单位提示()


func open_pause_menu() -> void:
	_通知.打开暂停菜单()


func close_pause_menu() -> void:
	_通知.关闭暂停菜单()


## 选项里的“默认游戏速度”决定新对局起始速度，速度只在开局前确定，对局顶栏不再提供实时调速。
func apply_default_speed(index: int) -> void:
	var clamped := clampi(index, 0, GAME_SPEEDS.size() - 1)
	Engine.time_scale = GAME_SPEEDS[clamped]


func activate_hotkey(action: String) -> bool:
	return _命令卡.激活热键(action)


## 训练数量由 Shift 修饰键决定：按住 Shift 排入一批，否则排 1 个。热键路径与鼠标点击共用此入口。
func 训练数量(shift按下: bool) -> int:
	return 批量训练数量 if shift按下 else 1


func 命令页可用(名称: String) -> bool:
	return _命令卡.命令页可用(名称)


## 供界面自测与预览工具沿用既有入口。
func _refresh_hotkey_labels() -> void:
	_命令卡.刷新热键标签()


func _更新顶栏(player: Dictionary, tick: int) -> void:
	_顶栏.更新顶栏(player, tick)


func _更新闲置军事定位按钮() -> void:
	_顶栏.更新闲置军事定位按钮()


func _update_build_buttons(player: Dictionary, selection: Array, my_team: int) -> void:
	_命令卡.更新建造按钮(player, selection, my_team)


func _update_train_buttons(player: Dictionary, selection: Array, my_team: int) -> void:
	_命令卡.更新训练按钮(player, selection, my_team)


func _update_research_buttons(player: Dictionary, selection: Array, my_team: int) -> void:
	_命令卡.更新研究按钮(player, selection, my_team)


func _翻到上一页() -> void:
	_命令卡.翻到上一页()


func _翻到下一页() -> void:
	_命令卡.翻到下一页()


func _diplomacy_relation(player_id: int, my_team: int) -> Dictionary:
	return _市场外交._diplomacy_relation(player_id, my_team)


func _确保玩家列表对话框() -> void:
	_对话框.确保玩家列表对话框()


func _刷新玩家列表() -> void:
	_对话框.刷新玩家列表()


func _重建玩家列表表格() -> void:
	_对话框.重建玩家列表表格()


func _填充玩家列表表格(列表: Array) -> void:
	_对话框.填充玩家列表表格(列表)


func _排序后的玩家列表() -> Array:
	return _对话框.排序后的玩家列表()


func open_objectives() -> void:
	_on_objectives_pressed()


func open_player_list() -> void:
	_on_player_list_pressed()


func set_selection_box(rect: Rect2) -> void:
	%SelectionBox.position = rect.position
	%SelectionBox.size = rect.size
	%SelectionBox.show()


func hide_selection_box() -> void:
	%SelectionBox.hide()


# —— 菜单与面板入口（场景信号转发） ——

func _on_menu_pressed() -> void:
	_通知.打开暂停菜单()


func _on_diplomacy_pressed() -> void:
	_市场外交.切换外交()


func _on_chat_button_pressed() -> void:
	_通知.切换聊天面板()


func _on_chat_send_pressed() -> void:
	_通知.发送聊天()


func _on_chat_submitted(text: String) -> void:
	_通知.聊天提交(text)


func _on_objectives_pressed() -> void:
	_对话框.打开目标()


func _on_player_list_pressed() -> void:
	_对话框.打开玩家列表()


# —— 命令按钮信号（场景信号转发） ——

func _on_town_bell_pressed() -> void:
	_town_bell_enabled = not _town_bell_enabled
	(%TownBellButton as Button).text = tr("解除警钟") if _town_bell_enabled else tr("城镇警钟")
	town_bell_toggled.emit(_town_bell_enabled)


func _on_auto_reseed_toggled(enabled: bool) -> void:
	(%AutoReseedButton as Button).text = tr("自动重播：开") if enabled else tr("自动重播：关")
	auto_reseed_toggled.emit(enabled)


func _on_formation_pressed(formation: int) -> void:
	formation_requested.emit(formation)


func _on_build_button_pressed(building_type: int) -> void:
	build_requested.emit(building_type)


func _on_age_button_pressed(target_age: int) -> void:
	age_up_requested.emit(target_age)


func _on_stop_pressed() -> void:
	stop_requested.emit()


func _on_attack_move_pressed() -> void:
	attack_move_requested.emit()


func _on_patrol_pressed() -> void:
	patrol_requested.emit()


func _on_guard_pressed() -> void:
	guard_requested.emit()


func _on_stance_pressed() -> void:
	stance_requested.emit()


func _on_repair_pressed() -> void:
	repair_requested.emit()


func _on_attack_ground_pressed() -> void:
	attack_ground_requested.emit()


func _on_heal_pressed() -> void:
	heal_requested.emit()


func _on_convert_pressed() -> void:
	convert_requested.emit()


func _on_pickup_relic_pressed() -> void:
	pickup_relic_requested.emit()


func _on_deposit_relic_pressed() -> void:
	deposit_relic_requested.emit()


func _on_delete_pressed() -> void:
	delete_requested.emit()


func _on_return_work_pressed() -> void:
	return_to_work_requested.emit()


func _on_unload_pressed() -> void:
	_命令卡.请求卸载()


func _on_garrison_release_pressed() -> void:
	_命令卡.请求放出驻军()


func _on_gate_open_pressed() -> void:
	_命令卡.请求城门(_gate_state_open)


func _on_gate_close_pressed() -> void:
	_命令卡.请求城门(_gate_state_closed)


func _on_gate_lock_pressed() -> void:
	_命令卡.请求城门(_gate_state_locked)


func _on_reseed_farm_pressed() -> void:
	_命令卡.请求重播()


func _on_cancel_placement_pressed() -> void:
	placement_cancelled.emit()
