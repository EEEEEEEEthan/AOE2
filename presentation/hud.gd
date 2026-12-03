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
signal repair_requested
signal attack_ground_requested
signal heal_requested
signal convert_requested
signal pickup_relic_requested
signal deposit_relic_requested
signal delete_requested
signal return_to_work_requested
signal placement_cancelled
signal idle_villager_requested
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
signal chat_submitted(channel: int, text: String)
signal map_signal_requested

const AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]
const FORMATION_NAMES := ["线列", "楔形", "方阵", "散开", "侧翼"]
const GAME_SPEEDS := [0.5, 1.0, 1.5, 2.0]
const NOTICE_LIMIT := 5
const TOOLTIP_OFFSET := Vector2(16.0, 16.0)
const TOOLTIP_MARGIN := 8.0
# 实体种类、建筑状态与建筑/单位编号由 GameBridge 在 setup() 时注入，表现层不保留数值副本。
var _kind_unit := 0
var _kind_villager := 0
var _kind_monk := 0
var _kind_building := 0
var _kind_transport_ship := 0
var _state_foundation := 0
var _state_complete := 0
var _building_market := 0
var _building_gate := 0
var _building_town_center := 0
var _building_monastery := 0
var _building_fish_trap := 0
var _unit_mangonel := 0
var _unit_trebuchet := 0
var _unit_fishing_ship := 0
var _gate_state_closed := 0
var _gate_state_open := 0
var _gate_state_locked := 0
const TREBUCHET_STATE_UNPACKING := 1
const TREBUCHET_STATE_UNPACKED := 2
const TREBUCHET_STATE_PACKING := 3
const RESOURCE_WOOD := 0
const RESOURCE_FOOD := 1
const RESOURCE_GOLD := 2
const RESOURCE_STONE := 3
const RESOURCE_NAMES := {0: "木材", 1: "食物", 2: "金币", 3: "石料"}
const TRIBUTE_RESOURCES := [RESOURCE_WOOD, RESOURCE_FOOD, RESOURCE_GOLD, RESOURCE_STONE]
const DIPLOMACY_ALLY := 0
const DIPLOMACY_NEUTRAL := 1
const DIPLOMACY_ENEMY := 2
const DIPLOMACY_RELATION_VALUES := [DIPLOMACY_ALLY, DIPLOMACY_NEUTRAL, DIPLOMACY_ENEMY]
const DIPLOMACY_RELATION_NAMES := {0: "结盟", 1: "中立", 2: "敌对"}
const MAX_TRADE_AMOUNT := 10000
const SHIFT_BATCH := 100
const TICKS_PER_SECOND := 30.0
const RESEARCH_KIND_NONE := 0
const RESEARCH_KIND_AGE := 1
const RESEARCH_KIND_TECH := 2
const VISION_TILES := 4.0
const PROD_NONE := -1000000
const TRAIN_SLOT_COUNT := 8
## 按住 Shift 点击训练按钮时一次排入的单位数；最终仍受生产队列上限与资源约束。
const 批量训练数量 := 5
const TECH_HOTKEY_SLOTS := 3
const WAR_CRIES := ["为了帝国！", "冲啊！", "集合队伍！", "看我的！", "敌人来了！"]
## 多选面板最多平铺的小图标数，超出的折叠为「+N」，避免超大队列逐 tick 铺满节点。
const SELECTION_ICON_LIMIT := 48
const SELECTION_ICON_SIZE := 28.0
const SELECTION_PANEL_HEIGHT_SINGLE := -140.0
const SELECTION_PANEL_HEIGHT_MULTI := -180.0
## 人口距上限小于等于该值时进入黄色预警。
const 人口接近上限差值 := 5
const 人口颜色接近 := Color("f2c14e")
const 人口颜色已满 := Color("e74c3c")
const 人口状态正常 := 0
const 人口状态接近 := 1
const 人口状态已满 := 2

var _building_costs: Dictionary = {}
var _building_ages: Dictionary = {}
var _unit_costs: Dictionary = {}
var _notice_serial := 0
var _war_cry_index := 0
var _town_bell_enabled := false
var _bridge: GameBridge
var _market_targets_signature := ""
var _diplomacy_open := false
var _diplomacy_relations_signature := ""
var _diplomacy_targets_signature := ""
var _selected_transport_id := -1
var _selected_garrison_building_id := -1
var _selected_gate_id := -1
var _production_signature := ""
var _production_building_id := -1
var _train_signature := ""
var _tech_signature := ""
var _tech_costs: Dictionary = {}
var _objectives_dialog: AcceptDialog
var _objectives_text: RichTextLabel
var _玩家列表对话框: AcceptDialog
var _玩家列表表格: GridContainer
var _玩家列表单元格: Array[Label] = []
var _玩家列表行数 := -1
var _settings: SettingsStore
var _hotkey_buttons: Dictionary = {}
var _selection_icons_signature := ""
var _人口警示状态 := 人口状态正常
## 命令卡固定 5 列 × 3 行，共 15 个槽位；翻页时只替换网格内容，槽位与按钮位置保持稳定。
const 命令页每页 := 15
const 命令按钮最小尺寸 := Vector2(0.0, 38.0)
var _命令模型: Control
var _信息区: VBoxContainer
var _命令网格: GridContainer
var _页码栏: HBoxContainer
var _页码标签: Label
var _上一页按钮: Button
var _下一页按钮: Button
var _建造按钮: Array[Button] = []
var _阵型按钮: Array[Button] = []
var _升时代按钮: Array[Button] = []
var _行动按钮: Array[Button] = []
var _快捷按钮: Array[Button] = []
var _训练按钮: Array[Button] = []
var _科技按钮: Array[Button] = []
var _可见命令页: Array = []
var _当前页名称 := ""
## 当前已渲染命令网格的签名（页名 + 页码 + 槽位按钮序列）；签名不变时跳过重建，避免每 tick 节点 churn。
var _命令页签名 := ""


func _ready() -> void:
	%SelectionBox.hide()
	%PlacementHint.hide()
	%NoticeLabel.text = ""
	%TooltipPanel.hide()
	%MarketPanel.hide()
	%DiplomacyPanel.hide()
	for resource: int in TRIBUTE_RESOURCES:
		%MarketResourceOption.add_item(RESOURCE_NAMES[resource], resource)
		%DiplomacyResourceOption.add_item(RESOURCE_NAMES[resource], resource)
	%DiplomacyTributeButton.pressed.connect(_on_diplomacy_tribute_pressed)
	%DiplomacyTargetOption.item_selected.connect(
		func(_index: int) -> void: _update_diplomacy_tribute_button())
	%DiplomacyResourceOption.item_selected.connect(
		func(_index: int) -> void: _update_diplomacy_tribute_button())
	%DiplomacyTributeAmount.value_changed.connect(
		func(_value: float) -> void: _update_diplomacy_tribute_button())
	for row in %TradeRows.get_children():
		var resource := int(row.get_meta("market_resource", -1))
		row.get_child(3).pressed.connect(_on_market_buy_pressed.bind(resource))
		row.get_child(5).pressed.connect(_on_market_sell_pressed.bind(resource))
	%MarketTributeButton.pressed.connect(_on_tribute_pressed)
	%ProductionCancelButton.pressed.connect(_on_production_cancel_pressed)
	_translate_market_resources()
	%ChatInput.placeholder_text = tr("输入消息…")
	%WarCryButton.pressed.connect(_on_war_cry_pressed)
	%SignalButton.pressed.connect(_on_signal_pressed)
	_settings = get_node_or_null("/root/Settings") as SettingsStore
	if _settings != null:
		_settings.locale_changed.connect(_on_locale_changed)
		_settings.bindings_changed.connect(_refresh_hotkey_labels)
	_准备命令卡()
	_装饰命令卡()
	_map_hotkey_buttons()
	_收集命令按钮()
	_refresh_hotkey_labels()
	_更新命令页()


func _on_locale_changed(_locale_code: String) -> void:
	%ChatInput.placeholder_text = tr("输入消息…")


## 建立固定命令卡骨架：信息区在上、5×3 命令网格居中、底部翻页条；
## 旧的分组容器只作为按钮的数据来源保留在场景里，不再参与显示。
func _准备命令卡() -> void:
	_命令模型 = Control.new()
	_命令模型.name = "命令模型"
	_命令模型.visible = false
	_命令模型.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_命令模型)
	var 内容 := get_node("CommandPanel/Margin/Scroll/Content") as VBoxContainer
	_信息区 = VBoxContainer.new()
	_信息区.name = "信息区"
	_信息区.add_theme_constant_override("separation", 2)
	内容.add_child(_信息区)
	内容.move_child(_信息区, 0)
	for 名称 in ["ProductionTitle", "ProductionCurrentRow", "ProductionQueueRow", "ResearchProgressRow"]:
		var 节点 := 内容.get_node_or_null(NodePath(名称))
		if 节点 != null:
			节点.reparent(_信息区)
	_命令网格 = GridContainer.new()
	_命令网格.name = "命令网格"
	_命令网格.columns = 5
	_命令网格.custom_minimum_size = Vector2(0.0, 命令按钮最小尺寸.y * 3.0 + 12.0)
	_命令网格.add_theme_constant_override("h_separation", 6)
	_命令网格.add_theme_constant_override("v_separation", 6)
	_命令网格.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	内容.add_child(_命令网格)
	_页码栏 = HBoxContainer.new()
	_页码栏.name = "页码栏"
	_页码栏.alignment = BoxContainer.ALIGNMENT_CENTER
	_页码栏.add_theme_constant_override("separation", 12)
	_页码栏.visible = false
	_上一页按钮 = Button.new()
	_上一页按钮.name = "上一页"
	_上一页按钮.text = tr("上一页")
	_上一页按钮.pressed.connect(_翻到上一页)
	_页码标签 = Label.new()
	_页码标签.name = "页码"
	_页码标签.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_页码标签.custom_minimum_size = Vector2(180.0, 0.0)
	_下一页按钮 = Button.new()
	_下一页按钮.name = "下一页"
	_下一页按钮.text = tr("下一页")
	_下一页按钮.pressed.connect(_翻到下一页)
	_页码栏.add_child(_上一页按钮)
	_页码栏.add_child(_页码标签)
	_页码栏.add_child(_下一页按钮)
	内容.add_child(_页码栏)


## 场景里的命令按钮一次性登记为固定数组：之后显示/翻页只移动节点，不再依赖容器顺序。
func _收集命令按钮() -> void:
	_建造按钮.clear()
	for 子节点 in %BuildGrid.get_children():
		var 按钮 := 子节点 as Button
		if 按钮 != null:
			_建造按钮.append(按钮)
	_阵型按钮.clear()
	for 子节点 in %FormationRow.get_children():
		var 按钮 := 子节点 as Button
		if 按钮 != null:
			_阵型按钮.append(按钮)
	_升时代按钮.clear()
	for 子节点 in %AgeRow.get_children():
		var 按钮 := 子节点 as Button
		if 按钮 != null:
			_升时代按钮.append(按钮)
	_行动按钮 = [
		%AttackMoveButton, %PatrolButton, %GuardButton, %RepairButton,
		%AttackGroundButton, %HealButton, %ConvertButton, %PickupRelicButton,
		%DepositRelicButton, %StopButton, %ReturnWorkButton, %DeleteButton,
		%GateOpenButton, %GateCloseButton, %GateLockButton,
		%UnloadButton, %GarrisonReleaseButton, %CancelPlacementButton,
	]
	_快捷按钮 = [%IdleVillagerButton, %TownBellButton, %AutoReseedButton]
	for 按钮 in _全部命令按钮():
		按钮.custom_minimum_size = 命令按钮最小尺寸
		按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL


func _全部命令按钮() -> Array[Button]:
	var 列表: Array[Button] = []
	列表.append_array(_建造按钮)
	列表.append_array(_阵型按钮)
	列表.append_array(_升时代按钮)
	列表.append_array(_行动按钮)
	列表.append_array(_快捷按钮)
	列表.append_array(_训练按钮)
	列表.append_array(_科技按钮)
	return 列表


## 每帧末尾重算页集合：只保留存在可见按钮的页，上下文切换时自动回到第一页。
## 生成页集合后先比对本帧签名，页名、页码与槽位按钮序列都不变时直接返回，
## 不触碰网格，避免每 tick 反复 reparent 与新建占位控件。
func _更新命令页() -> void:
	if _命令网格 == null:
		return
	var 页面 := _生成命令页()
	_可见命令页 = []
	for 页 in 页面:
		if _页有可见按钮(页):
			_可见命令页.append(页)
	_隐藏模型命令区()
	if _可见命令页.is_empty():
		if not _命令页签名.is_empty():
			_清空命令网格()
			_命令页签名 = ""
		_页码栏.visible = false
		_当前页名称 = ""
		return
	var 序号 := _页序号(_可见命令页, _当前页名称)
	if 序号 < 0:
		序号 = 0
		_当前页名称 = str(_可见命令页[0]["名称"])
	var 签名 := _命令页签名值(_可见命令页[序号], 序号)
	if 签名 == _命令页签名:
		return
	_命令页签名 = 签名
	_刷新命令网格(_可见命令页[序号])
	_页码栏.visible = true
	_页码标签.text = "%s（%d/%d）" % [_当前页名称, 序号 + 1, _可见命令页.size()]
	_上一页按钮.disabled = _可见命令页.size() <= 1
	_下一页按钮.disabled = _可见命令页.size() <= 1


## 签名同时覆盖页名、页码与每个槽位的实际内容：可见按钮用实例 id，占位槽记 0，
## 因此切页、上下文变化、按钮显隐变化都会改变签名触发重建。
func _命令页签名值(页: Dictionary, 序号: int) -> String:
	var 槽位标识 := PackedStringArray()
	var 按钮列表: Array = 页["按钮"]
	for 槽位 in 命令页每页:
		var 标识 := "0"
		if 槽位 < 按钮列表.size():
			var 按钮 = 按钮列表[槽位]
			if 按钮 is Button and is_instance_valid(按钮) and 按钮.visible:
				标识 = str(按钮.get_instance_id())
		槽位标识.append(标识)
	return "%s#%d/%d#%s" % [_当前页名称, 序号, _可见命令页.size(), ",".join(槽位标识)]


func _生成命令页() -> Array:
	var 页面: Array = []
	页面.append(_建命令页("建造", _建造按钮.slice(0, 命令页每页)))
	页面.append(_建命令页("建造 II", _建造按钮.slice(命令页每页)))
	if not _训练按钮.is_empty():
		页面.append(_建命令页("生产", _训练按钮.duplicate()))
	var 科技序号 := 0
	while 科技序号 < _科技按钮.size():
		var 页码 := 科技序号 / 命令页每页 + 1
		var 名称 := "科技" if 页码 == 1 else "科技 %d" % 页码
		页面.append(_建命令页(名称, _科技按钮.slice(科技序号, 科技序号 + 命令页每页)))
		科技序号 += 命令页每页
	页面.append(_建命令页("升时代", _升时代按钮))
	页面.append(_建命令页("命令", _行动按钮.slice(0, 命令页每页)))
	页面.append(_建命令页("命令 II", _行动按钮.slice(命令页每页)))
	页面.append(_建命令页("阵型", _阵型按钮))
	页面.append(_建命令页("快捷", _快捷按钮))
	return 页面


func _建命令页(名称: String, 按钮: Array) -> Dictionary:
	return {"名称": 名称, "按钮": 按钮}


func _页有可见按钮(页: Dictionary) -> bool:
	for 按钮: Button in 页["按钮"]:
		if is_instance_valid(按钮) and 按钮.visible:
			return true
	return false


func _页序号(页面: Array, 名称: String) -> int:
	for 序号 in 页面.size():
		if str(页面[序号]["名称"]) == 名称:
			return 序号
	return -1


## 供界面自测使用：当前选择上下文是否让某一页出现在翻页序列里。
func 命令页可用(名称: String) -> bool:
	return _页序号(_可见命令页, 名称) >= 0


func _翻到上一页() -> void:
	_翻页(-1)


func _翻到下一页() -> void:
	_翻页(1)


func _翻页(方向: int) -> void:
	if _可见命令页.size() <= 1:
		return
	var 序号 := _页序号(_可见命令页, _当前页名称)
	if 序号 < 0:
		序号 = 0
	序号 = posmod(序号 + 方向, _可见命令页.size())
	_当前页名称 = str(_可见命令页[序号]["名称"])
	_更新命令页()


## 清空后按固定顺序重排 15 个槽位：可见命令放按钮，空槽与不可用命令放占位控件，
## 因此翻页或命令增减都不会让其他按钮在网格中回流。
func _刷新命令网格(页: Dictionary) -> void:
	_清空命令网格()
	var 按钮列表: Array = 页["按钮"]
	for 槽位 in 命令页每页:
		if 槽位 < 按钮列表.size():
			var 按钮: Button = 按钮列表[槽位]
			if is_instance_valid(按钮) and 按钮.visible:
				按钮.reparent(_命令网格)
				continue
		var 占位 := Control.new()
		占位.custom_minimum_size = 命令按钮最小尺寸
		占位.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		占位.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_命令网格.add_child(占位)


func _清空命令网格() -> void:
	for 子节点 in _命令网格.get_children():
		if 子节点 is Button:
			子节点.reparent(_命令模型)
		else:
			_命令网格.remove_child(子节点)
			子节点.free()


## 旧分组容器只保留数据，不允许它们自己重新显示；实显由网格统一接管。
func _隐藏模型命令区() -> void:
	for 节点 in [%BuildTitle, %BuildGrid, %FormationRow, %TrainTitle, %TrainRow,
			%TechTitle, %TechRow, %AgeRow, %ActionRow, %UtilityTitle, %UtilityRow]:
		if 节点 is CanvasItem:
			节点.visible = false


func _translate_market_resources() -> void:
	var names: Array = []
	for resource: int in TRIBUTE_RESOURCES:
		names.append(RESOURCE_NAMES[resource])
	var settings := get_node_or_null("/root/Settings") as SettingsStore
	if settings != null:
		settings.bind_option_items(%MarketResourceOption, names)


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
	_building_gate = bridge.BuildingTypeGate
	_building_town_center = bridge.BuildingTypeTownCenter
	_building_monastery = bridge.BuildingTypeMonastery
	_building_fish_trap = bridge.BuildingTypeFishTrap
	_unit_mangonel = bridge.UnitTypeMangonel
	_unit_trebuchet = bridge.UnitTypeTrebuchet
	_unit_fishing_ship = bridge.UnitTypeFishingShip
	_gate_state_closed = bridge.GateStateClosed
	_gate_state_open = bridge.GateStateOpen
	_gate_state_locked = bridge.GateStateLocked
	_building_costs.clear()
	_building_ages.clear()
	for option: Dictionary in bridge.BuildingOptions():
		var type := int(option["id"])
		_building_costs[type] = option
		_building_ages[type] = int(option.get("age", 0))
	_unit_costs.clear()
	for option: Dictionary in bridge.UnitOptions():
		_unit_costs[int(option["id"])] = option
	_apply_build_tooltips()
	_apply_unit_tooltips()
	_refresh_hotkey_labels()


## 命令按钮与 SettingsStore 的动作一一对应；按钮角标与设置页重绑定共用同一绑定表。
func _map_hotkey_buttons() -> void:
	for child in %BuildGrid.get_children():
		var button := child as Button
		if button != null:
			_bind_hotkey(button, "build_%d" % int(button.get_meta("building_type", -1)))
	for child in %AgeRow.get_children():
		var button := child as Button
		if button != null:
			_bind_hotkey(button, "age_up_%d" % int(button.get_meta("target_age", -1)))
	var formation_index := 0
	for child in %FormationRow.get_children():
		var button := child as Button
		if button == null:
			continue
		_bind_hotkey(button, "formation_%d" % formation_index)
		formation_index += 1
	_bind_hotkey(%AttackMoveButton, "command_attack_move")
	_bind_hotkey(%PatrolButton, "command_patrol")
	_bind_hotkey(%GuardButton, "command_guard")
	_bind_hotkey(%RepairButton, "command_repair")
	_bind_hotkey(%AttackGroundButton, "command_attack_ground")
	_bind_hotkey(%StopButton, "command_stop")
	_bind_hotkey(%ReturnWorkButton, "command_return_work")
	_bind_hotkey(%DeleteButton, "command_delete")
	_bind_hotkey(%UnloadButton, "command_unload")
	_bind_hotkey(%GarrisonReleaseButton, "command_garrison_release")
	_bind_hotkey(%GateOpenButton, "command_gate_open")
	_bind_hotkey(%GateCloseButton, "command_gate_close")
	_bind_hotkey(%GateLockButton, "command_gate_lock")
	_bind_hotkey(%CancelPlacementButton, "command_cancel_placement")
	_bind_hotkey(%TownBellButton, "command_town_bell")
	var idle_button := find_child("IdleVillagerButton", true, false) as Button
	if idle_button != null:
		_bind_hotkey(idle_button, "command_idle_villager")
	var 定位闲置军事 := get_node_or_null("%定位闲置军事") as Button
	if 定位闲置军事 != null:
		_bind_hotkey(定位闲置军事, "command_idle_military")


func _bind_hotkey(button: Button, action: String) -> void:
	button.set_meta("hotkey_action", action)
	if not button.has_meta("hotkey_base"):
		button.set_meta("hotkey_base", button.text)
	_hotkey_buttons[action] = button


## 命令卡装饰：建造/训练用纯图标方格，其余命令按钮保留文字并在左侧加图标；
## 每个按钮统一挂一个右上角热键角标，键位文字在重绑定时刷新。
func _装饰命令卡() -> void:
	for child in %BuildGrid.get_children():
		var button := child as Button
		if button == null:
			continue
		button.set_meta("hotkey_base", button.text)
		button.set_meta("icon_only", true)
		_添加图标(button, 实体图标.图标种类.建筑, int(button.get_meta("building_type", -1)), true)
		_附加热键角标(button)
	for child in %AgeRow.get_children():
		var button := child as Button
		if button == null:
			continue
		var 编号: int = 实体图标.指令.升封建 + maxi(0, int(button.get_meta("target_age", 1)) - 1)
		_装饰带文字按钮(button, 实体图标.图标种类.指令, 编号)
	var 阵型图标 := [实体图标.指令.线列, 实体图标.指令.楔形, 实体图标.指令.方阵,
		实体图标.指令.散开, 实体图标.指令.侧翼]
	var 阵型序 := 0
	for child in %FormationRow.get_children():
		var button := child as Button
		if button == null:
			continue
		_装饰带文字按钮(button, 实体图标.图标种类.指令, 阵型图标[阵型序 % 阵型图标.size()])
		阵型序 += 1
	_装饰带文字按钮(%AttackMoveButton, 实体图标.图标种类.指令, 实体图标.指令.攻击移动)
	_装饰带文字按钮(%PatrolButton, 实体图标.图标种类.指令, 实体图标.指令.巡逻)
	_装饰带文字按钮(%GuardButton, 实体图标.图标种类.指令, 实体图标.指令.守卫)
	_装饰带文字按钮(%RepairButton, 实体图标.图标种类.指令, 实体图标.指令.修理)
	_装饰带文字按钮(%AttackGroundButton, 实体图标.图标种类.指令, 实体图标.指令.攻击地面)
	_装饰带文字按钮(%StopButton, 实体图标.图标种类.指令, 实体图标.指令.停止)
	_装饰带文字按钮(%ReturnWorkButton, 实体图标.图标种类.指令, 实体图标.指令.返回工作)
	_装饰带文字按钮(%DeleteButton, 实体图标.图标种类.指令, 实体图标.指令.删除)
	_装饰带文字按钮(%GateOpenButton, 实体图标.图标种类.指令, 实体图标.指令.开启城门)
	_装饰带文字按钮(%GateCloseButton, 实体图标.图标种类.指令, 实体图标.指令.关闭城门)
	_装饰带文字按钮(%GateLockButton, 实体图标.图标种类.指令, 实体图标.指令.上锁)
	_装饰带文字按钮(%CancelPlacementButton, 实体图标.图标种类.指令, 实体图标.指令.取消放置)
	var idle := find_child("IdleVillagerButton", true, false) as Button
	if idle != null:
		_装饰带文字按钮(idle, 实体图标.图标种类.指令, 实体图标.指令.闲置村民)


func _装饰带文字按钮(button: Button, 种类: int, 编号: int) -> void:
	button.set_meta("hotkey_base", "     " + button.text)
	button.text = str(button.get_meta("hotkey_base"))
	_添加图标(button, 种类, 编号, false)
	_附加热键角标(button)


func _装饰训练按钮(button: Button, unit_type: int) -> void:
	button.set_meta("hotkey_base", button.text)
	button.set_meta("icon_only", true)
	button.text = ""
	_添加图标(button, 实体图标.图标种类.单位, unit_type, true)
	_附加热键角标(button)


func _添加图标(button: Button, 种类: int, 编号: int, 居中: bool) -> void:
	var 图标 := 实体图标.new()
	图标.name = "图标"
	图标.种类 = 种类
	图标.编号 = 编号
	button.add_child(图标)
	if 居中:
		图标.set_anchors_preset(Control.PRESET_FULL_RECT)
		图标.offset_left = 3.0
		图标.offset_top = 3.0
		图标.offset_right = -3.0
		图标.offset_bottom = -3.0
	else:
		图标.anchor_left = 0.0
		图标.anchor_right = 0.0
		图标.anchor_top = 0.5
		图标.anchor_bottom = 0.5
		图标.offset_left = 4.0
		图标.offset_right = 22.0
		图标.offset_top = -9.0
		图标.offset_bottom = 9.0


func _附加热键角标(button: Button) -> void:
	if button.has_node("热键角标"):
		return
	var 角标 := Label.new()
	角标.name = "热键角标"
	角标.mouse_filter = Control.MOUSE_FILTER_IGNORE
	角标.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	角标.vertical_alignment = VERTICAL_ALIGNMENT_TOP
	角标.add_theme_font_size_override("font_size", 11)
	角标.add_theme_color_override("font_color", Color("f2c14e"))
	角标.add_theme_color_override("font_outline_color", Color(0.0, 0.0, 0.0, 0.8))
	角标.add_theme_constant_override("outline_size", 3)
	button.add_child(角标)
	角标.anchor_left = 1.0
	角标.anchor_right = 1.0
	角标.anchor_top = 0.0
	角标.anchor_bottom = 0.0
	角标.offset_left = -24.0
	角标.offset_right = -4.0
	角标.offset_top = 1.0
	角标.offset_bottom = 15.0


## 热键角标显示当前绑定键位；无角标的旧按钮继续用文字后缀，保持既有行为。
func _refresh_hotkey_labels() -> void:
	for action: String in _hotkey_buttons.keys():
		var button: Button = _hotkey_buttons[action]
		if not is_instance_valid(button):
			_hotkey_buttons.erase(action)
			continue
		var base := str(button.get_meta("hotkey_base", button.text))
		var key_label := _settings.primary_binding_label(action) if _settings != null else ""
		var badge := button.get_node_or_null("热键角标") as Label
		if badge != null:
			badge.text = key_label
			badge.visible = not key_label.is_empty()
			button.text = "" if bool(button.get_meta("icon_only", false)) else base
		else:
			button.text = base if key_label.is_empty() else "%s  [%s]" % [base, key_label]


## 键盘热键入口：与鼠标点击走同一按钮信号，因此自动遵守 disabled / 可见性校验。
func activate_hotkey(action: String) -> bool:
	var button: Button = _hotkey_buttons.get(action)
	if button == null or not is_instance_valid(button):
		return false
	if not button.visible or button.disabled:
		return false
	button.pressed.emit()
	return true


func refresh(player: Dictionary, selection: Array, my_team: int) -> void:
	_更新顶栏(player, _当前tick())
	_更新闲置村民定位按钮()
	_更新闲置军事定位按钮()
	_update_build_buttons(player, selection, my_team)
	_update_train_buttons(player, selection, my_team)
	_update_research_buttons(player, selection, my_team)
	_update_market(player, selection, my_team)
	_update_diplomacy(my_team)
	_update_transport_unload(selection, my_team)
	_update_garrison_release(selection, my_team)
	_update_gate_buttons(selection, my_team)
	_update_action_buttons(selection, my_team)
	_update_production_queue(selection, my_team)
	show_selection(selection)
	_更新命令页()
	if _objectives_dialog != null and _objectives_dialog.visible:
		_refresh_objectives()
	if _玩家列表对话框 != null and _玩家列表对话框.visible:
		_刷新玩家列表()


## 顶栏：资源图标 + 数值、人口已用/上限、游戏时钟、分数与时代，随对局每 tick 刷新。
func _更新顶栏(player: Dictionary, tick: int) -> void:
	%木材数值.text = str(int(player.get("wood", 0)))
	%食物数值.text = str(int(player.get("food", 0)))
	%金币数值.text = str(int(player.get("gold", 0)))
	%石料数值.text = str(int(player.get("stone", 0)))
	_更新人口显示(int(player.get("population_used", 0)), int(player.get("population_cap", 0)))
	%时钟数值.text = _格式化时间(tick)
	%时钟数值.tooltip_text = tr("游戏时间")
	%分数数值.text = str(int(player.get("score", 0)))
	%分数数值.tooltip_text = tr("军事 %d　经济 %d　科技 %d") % [
		int(player.get("score_military", 0)), int(player.get("score_economy", 0)), int(player.get("score_tech", 0)),
	]
	var age := int(player.get("age", 0))
	%时代标签.text = tr(AGE_NAMES[age]) if age >= 0 and age < AGE_NAMES.size() else tr("未知时代")


## 人口显示：按已用/上限三档配色，并在初次达到上限时弹一次「需要住房」提示，回落自动复位以免刷屏。
func _更新人口显示(已用: int, 上限: int) -> void:
	%人口数值.text = "%d / %d" % [已用, 上限]
	var 状态 := 人口状态正常
	if 上限 > 0:
		if 已用 >= 上限:
			状态 = 人口状态已满
		elif 上限 - 已用 <= 人口接近上限差值:
			状态 = 人口状态接近
	match 状态:
		人口状态已满:
			%人口数值.add_theme_color_override("font_color", 人口颜色已满)
			%人口数值.tooltip_text = tr("人口已达上限，需要建造住房")
		人口状态接近:
			%人口数值.add_theme_color_override("font_color", 人口颜色接近)
			%人口数值.tooltip_text = tr("人口接近上限，尽快建造住房")
		_:
			%人口数值.remove_theme_color_override("font_color")
			%人口数值.tooltip_text = tr("已用人口 / 人口上限")
	if 状态 == 人口状态已满 and _人口警示状态 != 人口状态已满:
		push_notification(tr("人口已达上限，需要建造住房"))
	_人口警示状态 = 状态


func _当前tick() -> int:
	return int(_bridge.ClientTick()) if _bridge != null else 0


## 小地图闲置村民定位按钮常驻显示本队闲置数量：随刷新实时归零，闲置为 0 时置灰。
func _更新闲置村民定位按钮() -> void:
	var 数量 := _bridge.IdleVillagerIds().size() if _bridge != null else 0
	%LocateIdleVillagerButton.text = "%s (%d)" % [tr("闲置村民"), 数量]
	%LocateIdleVillagerButton.disabled = 数量 == 0


## 小地图闲置军事定位按钮：显示本队闲置军事数量，闲置为 0 时置灰。
func _更新闲置军事定位按钮() -> void:
	var 数量 := _bridge.IdleMilitaryIds().size() if _bridge != null else 0
	%定位闲置军事.text = "%s (%d)" % [tr("闲置军事"), 数量]
	%定位闲置军事.disabled = 数量 == 0


## 与 load_game 的 _format_time 一致：30 tick = 1 秒，显示 m:ss。
func _格式化时间(tick: int) -> String:
	var seconds := int(tick / 30)
	return "%d:%02d" % [seconds / 60, seconds % 60]


func show_selection(selection: Array) -> void:
	_更新选择头像(selection)
	if selection.is_empty():
		%SelectionTitle.text = tr("未选择单位")
		%SelectionDetail.text = tr("左键点选或拖拽框选己方单位") + "\n" + tr("右键下达移动、攻击或采集指令")
		return
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		%SelectionTitle.text = str(entry["name"])
		var lines: PackedStringArray = [tr("生命 %d / %d") % [entry["hp"], entry["max_hp"]]]
		if int(entry["kind"]) == _kind_building:
			lines.append(_building_state_text(entry))
			var training := _building_training_text(entry)
			if not training.is_empty():
				lines.append(training)
		elif int(entry["kind"]) == _kind_transport_ship:
			lines.append(_transport_crew_text(entry))
		lines.append_array(_attribute_lines(entry))
		%SelectionDetail.text = "\n".join(lines)
		return
	var counts: Dictionary = {}
	for entry: Dictionary in selection:
		var name: String = str(entry["name"])
		counts[name] = int(counts.get(name, 0)) + 1
	var parts: PackedStringArray = []
	for name: String in counts:
		parts.append("%s × %d" % [name, counts[name]])
	%SelectionTitle.text = tr("已选择 %d 个") % selection.size()
	%SelectionDetail.text = "　".join(parts)


## 选择面板头像：单选时显示大头像，多选时改为逐个图标阵列，空选全部隐藏。
func _更新选择头像(selection: Array) -> void:
	var panel: PanelContainer = %SelectionPanel
	var avatar: 实体图标 = %SelectionAvatar
	var icons: ScrollContainer = %SelectionIcons
	if selection.is_empty():
		avatar.visible = false
		icons.visible = false
		_selection_icons_signature = ""
		panel.offset_top = SELECTION_PANEL_HEIGHT_SINGLE
		return
	if selection.size() == 1:
		avatar.visible = true
		icons.visible = false
		_selection_icons_signature = ""
		panel.offset_top = SELECTION_PANEL_HEIGHT_SINGLE
		_配置实体图标(avatar, selection[0])
		return
	avatar.visible = false
	icons.visible = true
	panel.offset_top = SELECTION_PANEL_HEIGHT_MULTI
	var signature := _选择图标签名(selection)
	if signature != _selection_icons_signature:
		_selection_icons_signature = signature
		_重建选择图标(selection)


## 把单项选择映射为图标的种类与编号，供单选头像与多选阵列共用同一套映射。
func _配置实体图标(icon: 实体图标, entry: Dictionary) -> void:
	var kind := int(entry.get("kind", _kind_unit))
	if kind == _kind_building:
		icon.种类 = 实体图标.图标种类.建筑
		icon.编号 = int(entry.get("building_type", -1))
	elif kind == _kind_transport_ship:
		icon.种类 = 实体图标.图标种类.运输船
		icon.编号 = 0
	elif kind == _kind_villager:
		icon.种类 = 实体图标.图标种类.村民
		icon.编号 = 0
	else:
		icon.种类 = 实体图标.图标种类.单位
		icon.编号 = int(entry.get("unit_type", 0))


## 多选图标签名只由实体 id 组成：选中不变时跳过重建，避免逐 tick 重排节点。
func _选择图标签名(selection: Array) -> String:
	var parts: PackedStringArray = []
	for entry: Dictionary in selection:
		parts.append(str(int(entry.get("id", -1))))
	return ",".join(parts)


## 多选图标阵列：逐个实例化小图标，超过容量时折叠为「+N」提示，由外层 ScrollContainer 滚动。
func _重建选择图标(selection: Array) -> void:
	var flow: HFlowContainer = %SelectionIconFlow
	for child in flow.get_children():
		flow.remove_child(child)
		child.queue_free()
	var shown := mini(selection.size(), SELECTION_ICON_LIMIT)
	for index in shown:
		var icon := 实体图标.new()
		icon.custom_minimum_size = Vector2(SELECTION_ICON_SIZE, SELECTION_ICON_SIZE)
		_配置实体图标(icon, selection[index])
		flow.add_child(icon)
	var hidden := selection.size() - shown
	if hidden > 0:
		var more := Label.new()
		more.text = "+%d" % hidden
		more.custom_minimum_size = Vector2(SELECTION_ICON_SIZE, SELECTION_ICON_SIZE)
		more.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		more.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		more.add_theme_color_override("font_color", Color("f2c14e"))
		flow.add_child(more)


func _building_state_text(entry: Dictionary) -> String:
	var state: int = entry["building_state"]
	if state == _state_foundation:
		return tr("建造进度 %d / %d") % [entry["building_progress"], maxi(1, int(entry["building_max_progress"]))]
	var text := tr("已完工")
	if int(entry.get("building_type", -1)) == _building_gate:
		text += "\n" + tr("城门状态：%s") % _gate_state_name(int(entry.get("gate_state", _gate_state_closed)))
	var capacity := int(entry.get("garrison_capacity", 0))
	if capacity > 0:
		text += "\n" + tr("驻军 %d / %d") % [entry.get("garrison_count", 0), capacity]
	return text


func _gate_state_name(state: int) -> String:
	match state:
		_gate_state_open:
			return tr("开启")
		_gate_state_locked:
			return tr("上锁")
		_:
			return tr("关闭")


func _building_training_text(entry: Dictionary) -> String:
	var unit_type := int(entry.get("prod_unit", -1))
	if unit_type < 0:
		return ""
	var unit_name: String = _bridge.UnitName(unit_type) if _bridge != null else str(unit_type)
	var seconds := float(entry.get("prod_ticks_left", 0)) / TICKS_PER_SECOND
	var text := "训练 %s 剩余 %.1f 秒" % [unit_name, seconds]
	var queue := int(entry.get("prod_queue", 0))
	if queue > 0:
		text += "（排队 %d）" % queue
	return text


func _attribute_lines(entry: Dictionary) -> PackedStringArray:
	var lines: PackedStringArray = []
	var attack := int(entry.get("damage", 0))
	if attack > 0:
		lines.append("攻击 %d　近防 %d" % [attack, int(entry.get("armor_melee", 0))])
		lines.append("远防 %d　攻城防 %d" % [int(entry.get("armor_pierce", 0)), int(entry.get("armor_siege", 0))])
		var range_max := int(entry.get("range_max", 0))
		if range_max > 0:
			lines.append("射程 %s 格" % _range_text(int(entry.get("range_min", 0)), range_max))
		var cooldown := float(entry.get("cooldown", 0)) / TICKS_PER_SECOND
		if cooldown > 0.0:
			lines.append("攻击间隔 %.1f 秒" % cooldown)
		lines.append("高地：居高增伤，远程额外增程")
	var speed := float(entry.get("speed", 0.0)) * TICKS_PER_SECOND
	if speed > 0.0:
		lines.append("移速 %.2f 格/秒" % speed)
	if not lines.is_empty():
		lines.append("视野 %.0f 格" % VISION_TILES)
	return lines


func _range_text(range_min: int, range_max: int) -> String:
	if range_min > 1 and range_min < range_max:
		return "%d-%d" % [range_min, range_max]
	return str(range_max)


## 汇总当前选择上下文：己方村民与单座己方完工城镇中心。
## 命令卡各分组的显隐都只依赖这一处判定，避免每个更新函数各推断一套。
func _selection_context(selection: Array, my_team: int) -> Dictionary:
	var context := {
		"has_own_villager": false,
		"own_town_center": {},
	}
	for entry: Dictionary in selection:
		if int(entry.get("team", -1)) == my_team and int(entry.get("kind", -1)) == _kind_villager:
			context["has_own_villager"] = true
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry.get("team", -1)) == my_team and int(entry.get("kind", -1)) == _kind_building \
			and int(entry.get("building_state", -1)) == _state_complete \
			and int(entry.get("building_type", -1)) == _building_town_center:
			context["own_town_center"] = entry
	return context


## 快捷区随归属出现：闲置村民按钮归村民，城镇警钟与自动重播归己方城镇中心。
func _update_utility_row(context: Dictionary) -> void:
	var show_idle := bool(context["has_own_villager"])
	var town_center: Dictionary = context["own_town_center"]
	var show_bell := not town_center.is_empty()
	%IdleVillagerButton.visible = show_idle
	%TownBellButton.visible = show_bell
	%AutoReseedButton.visible = show_bell
	if show_bell:
		var auto_enabled := _bridge != null and _bridge.AutoReseedEnabled()
		%AutoReseedButton.set_pressed_no_signal(auto_enabled)
		%AutoReseedButton.text = tr("自动重播：开") if auto_enabled else tr("自动重播：关")
	var row_visible := show_idle or show_bell
	%UtilityTitle.visible = row_visible
	%UtilityRow.visible = row_visible


func _update_build_buttons(player: Dictionary, selection: Array, my_team: int) -> void:
	var context := _selection_context(selection, my_team)
	var has_own_villager := bool(context["has_own_villager"])
	var age: int = int(player["age"])
	var has_fishing_ship := false
	for entry: Dictionary in selection:
		if int(entry.get("kind", -1)) == _kind_villager \
			and int(entry.get("team", -1)) == my_team \
			and int(entry.get("unit_type", 0)) == _unit_fishing_ship:
			has_fishing_ship = true
			break
	_update_utility_row(context)
	for button in _建造按钮:
		var building_type: int = button.get_meta("building_type", -1)
		# 捕鱼陷阱只能由渔船建造，只在选中渔船时露出按钮。
		button.visible = has_own_villager and (building_type != _building_fish_trap or has_fishing_ship)
		var age_ready := age >= int(_building_ages.get(building_type, 0))
		button.disabled = not age_ready or not _can_afford(_building_costs.get(building_type, {}), player)
		button.tooltip_text = _build_tooltip(building_type)


## 训练栏按所选建筑动态重建：建筑类型变化时向桥接层要可训单位，避免把目录写死在界面里。
func _update_train_buttons(player: Dictionary, selection: Array, my_team: int) -> void:
	var building_type := -1
	var building_ready := false
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry["kind"]) == _kind_building and int(entry["team"]) == my_team:
			building_type = int(entry["building_type"])
			building_ready = int(entry["building_state"]) != _state_foundation
	var signature := str(building_type)
	if signature != _train_signature:
		_train_signature = signature
		_rebuild_train_buttons(building_type)
	for button in _训练按钮:
		var unit_type: int = button.get_meta("unit_type", -999)
		var option: Dictionary = _unit_costs.get(unit_type, {})
		var unlocked: bool = _bridge == null or _bridge.UnitUnlocked(unit_type)
		button.visible = building_ready
		var 详情 := _cost_text(option) if unlocked else tr("需研发化学")
		button.tooltip_text = _带名称提示(str(option.get("name", "")), "%s　%s" % [详情, _批量训练提示()])
		button.disabled = not building_ready or not unlocked or not _can_afford(option, player)


func _rebuild_train_buttons(building_type: int) -> void:
	for index in TRAIN_SLOT_COUNT:
		_hotkey_buttons.erase("train_%d" % (index + 1))
	for button in _训练按钮:
		if not is_instance_valid(button):
			continue
		if button.get_parent() == _命令网格:
			_命令网格.remove_child(button)
		button.queue_free()
	_训练按钮.clear()
	if building_type < 0 or _bridge == null:
		return
	var slot := 0
	for option: Dictionary in _bridge.TrainableUnits(building_type):
		var unit_type := int(option["id"])
		_unit_costs[unit_type] = option
		var button := Button.new()
		button.text = str(option["name"])
		button.custom_minimum_size = 命令按钮最小尺寸
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.set_meta("unit_type", unit_type)
		button.tooltip_text = _带名称提示(str(option["name"]), "%s　%s" % [_cost_text(option), _批量训练提示()])
		button.pressed.connect(_on_train_button_pressed.bind(unit_type))
		_装饰训练按钮(button, unit_type)
		_命令模型.add_child(button)
		_训练按钮.append(button)
		slot += 1
		if slot <= TRAIN_SLOT_COUNT:
			_bind_hotkey(button, "train_%d" % slot)
	_refresh_hotkey_labels()


func _update_transport_unload(selection: Array, my_team: int) -> void:
	var button: Button = %UnloadButton
	_selected_transport_id = -1
	button.visible = false
	if selection.size() != 1:
		return
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _kind_transport_ship or int(entry["team"]) != my_team:
		return
	_selected_transport_id = int(entry["id"])
	button.visible = true
	button.text = tr("卸载 %d/%d") % [entry["transport_count"], entry["transport_capacity"]]
	button.disabled = not _bridge.CanTransportUnload(_selected_transport_id)


func _update_garrison_release(selection: Array, my_team: int) -> void:
	var button: Button = %GarrisonReleaseButton
	_selected_garrison_building_id = -1
	button.visible = false
	if selection.size() != 1:
		return
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _kind_building or int(entry["team"]) != my_team:
		return
	if int(entry.get("garrison_capacity", 0)) <= 0:
		return
	_selected_garrison_building_id = int(entry["id"])
	button.visible = true
	button.text = tr("放出全部 %d/%d") % [entry.get("garrison_count", 0), entry["garrison_capacity"]]
	button.disabled = int(entry.get("garrison_count", 0)) <= 0


## 城门三态按钮：仅选中单个己方已完工城门时出现，pressed 高亮按快照 gate_state 刷新。
func _update_gate_buttons(selection: Array, my_team: int) -> void:
	var gate := _selected_gate(selection, my_team)
	_selected_gate_id = int(gate.get("id", -1))
	var visible := not gate.is_empty()
	%GateOpenButton.visible = visible
	%GateCloseButton.visible = visible
	%GateLockButton.visible = visible
	if not visible:
		return
	var state := int(gate.get("gate_state", _gate_state_closed))
	%GateOpenButton.set_pressed_no_signal(state == _gate_state_open)
	%GateCloseButton.set_pressed_no_signal(state == _gate_state_closed)
	%GateLockButton.set_pressed_no_signal(state == _gate_state_locked)


func _selected_gate(selection: Array, my_team: int) -> Dictionary:
	if selection.size() != 1:
		return {}
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _kind_building or int(entry["team"]) != my_team:
		return {}
	if int(entry.get("building_type", -1)) != _building_gate:
		return {}
	if int(entry.get("building_state", -1)) != _state_complete:
		return {}
	return entry


func _update_action_buttons(selection: Array, my_team: int) -> void:
	var has_combat := false
	var has_villager := false
	var has_unit := false
	var has_deletable := false
	var has_monk := false
	var monk_carrying := false
	var has_siege := false
	for entry: Dictionary in selection:
		if int(entry["team"]) != my_team:
			continue
		if int(entry["kind"]) == _kind_building:
			has_deletable = true
			continue
		has_unit = true
		has_deletable = true
		if int(entry["kind"]) == _kind_villager:
			has_villager = true
		elif int(entry["kind"]) == _kind_monk:
			has_monk = true
			if _bridge != null and _bridge.MonkCarriesRelic(int(entry.get("id", -1))):
				monk_carrying = true
		elif int(entry["kind"]) == _kind_unit:
			has_combat = true
			var unit_type := int(entry.get("unit_type", -1))
			if unit_type == _unit_mangonel or unit_type == _unit_trebuchet:
				has_siege = true
	%AttackMoveButton.visible = has_combat
	%PatrolButton.visible = has_combat
	%GuardButton.visible = has_combat
	%RepairButton.visible = has_villager
	%AttackGroundButton.visible = has_siege
	%HealButton.visible = has_monk
	%ConvertButton.visible = has_monk
	%PickupRelicButton.visible = has_monk
	%DepositRelicButton.visible = has_monk
	%DepositRelicButton.disabled = not monk_carrying
	%HealButton.tooltip_text = tr("治疗：左键选择受损友军或建筑")
	%ConvertButton.tooltip_text = tr("招降：左键选择敌方单位；研究救赎后可招降已完工建筑")
	%PickupRelicButton.tooltip_text = tr("拾取圣物：左键选择地面圣物")
	%DepositRelicButton.tooltip_text = tr("存放圣物：需携带圣物，左键选择己方修道院")
	%DeleteButton.visible = has_deletable
	%ReturnWorkButton.visible = has_unit
	%StopButton.visible = has_unit
	for button in _阵型按钮:
		button.visible = has_combat


## 生产队列区：只在选中单座己方建筑时出现，展示队首进度与排队项，并允许取消退款。
func _update_production_queue(selection: Array, my_team: int) -> void:
	var building_id := -1
	var entry: Dictionary = {}
	if selection.size() == 1:
		entry = selection[0]
		if int(entry["kind"]) == _kind_building and int(entry["team"]) == my_team:
			building_id = int(entry["id"])
	var items: Array = _queue_items(entry, building_id)
	var show_queue := not items.is_empty()
	%ProductionTitle.visible = show_queue
	%ProductionCurrentRow.visible = show_queue
	%ProductionQueueRow.visible = show_queue and items.size() > 1
	_production_building_id = building_id if show_queue else -1
	var signature := "%d:%s" % [building_id if show_queue else -1, _queue_slot_signature(items)]
	if signature != _production_signature:
		_production_signature = signature
		_rebuild_queue_buttons(items)
	if not show_queue:
		return
	var current: Dictionary = items[0]
	var total := int(current["ticks_total"])
	var left := int(current["ticks_left"])
	%ProductionProgress.max_value = maxi(1, total)
	%ProductionProgress.value = clampi(total - left, 0, total)
	%ProductionCurrentLabel.text = tr("%s · 剩余 %d 秒") % [
		_queue_item_name(int(current["unit_type"])), ceili(left / 30.0),
	]


## 本地对局读权威世界拿完整队列；联机只剩快照，退回队首进度 + 通用排队槽位。
func _queue_items(entry: Dictionary, building_id: int) -> Array:
	var items: Array = _bridge.ProductionQueue(building_id) if building_id >= 0 else []
	if not items.is_empty():
		return items
	return _snapshot_queue_items(entry)


func _snapshot_queue_items(entry: Dictionary) -> Array:
	if entry.is_empty():
		return []
	var items: Array = []
	var current := int(entry.get("prod_unit", PROD_NONE))
	if current != PROD_NONE:
		items.append({
			"slot": 0,
			"unit_type": current,
			"ticks_left": int(entry.get("prod_ticks_left", 0)),
			"ticks_total": int(entry.get("prod_ticks_total", 0)),
		})
	for index in int(entry.get("prod_queue", 0)):
		items.append({"slot": index + 1, "unit_type": PROD_NONE, "ticks_left": 0, "ticks_total": 0})
	return items


func _queue_item_name(unit_type: int) -> String:
	return tr("排队中") if unit_type == PROD_NONE else _bridge.UnitName(unit_type)


func _queue_slot_signature(items: Array) -> String:
	var parts: PackedStringArray = []
	for item: Dictionary in items:
		parts.append("%d=%d" % [int(item["slot"]), int(item["unit_type"])])
	return ",".join(parts)


func _rebuild_queue_buttons(items: Array) -> void:
	for child in %ProductionQueueRow.get_children():
		%ProductionQueueRow.remove_child(child)
		child.queue_free()
	for index in range(1, items.size()):
		var item: Dictionary = items[index]
		var button := Button.new()
		button.text = tr("%s（排队）") % _queue_item_name(int(item["unit_type"]))
		button.tooltip_text = tr("点击取消并退还资源")
		button.pressed.connect(_on_production_queue_slot_pressed.bind(int(item["slot"])))
		%ProductionQueueRow.add_child(button)


func _on_production_cancel_pressed() -> void:
	if _production_building_id >= 0:
		production_cancel_requested.emit(_production_building_id, 0)


func _on_production_queue_slot_pressed(slot: int) -> void:
	if _production_building_id >= 0:
		production_cancel_requested.emit(_production_building_id, slot)



## 研究栏按所选建筑动态重建：选中己方完工建筑时向桥接层要该建筑可研究的科技，
## 升时代按钮只在选中城镇中心时出现；按钮按已研发/时代/造价三条件置灰，并给出造价与前置提示。
func _update_research_buttons(player: Dictionary, selection: Array, my_team: int) -> void:
	var age: int = int(player["age"])
	var research: int = int(player["research"])
	var research_high: int = int(player.get("research_high", 0))
	var building_type := -1
	var building_ready := false
	var 研究类别 := 0
	var 研究目标 := -1
	var 研究进度 := 0
	var 研究总进度 := 0
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry["kind"]) == _kind_building and int(entry["team"]) == my_team:
			building_type = int(entry["building_type"])
			building_ready = int(entry["building_state"]) == _state_complete
			if building_ready:
				研究类别 = int(entry.get("research_kind", 0))
				研究目标 = int(entry.get("research_target", -1))
				研究进度 = int(entry.get("research_progress", 0))
				研究总进度 = int(entry.get("research_max_progress", 0))
	var is_town_center := building_ready and building_type == _building_town_center
	# 升时代承载建筑被占用时会回落到玩家进度实体；此时用玩家级字段在城镇中心命令区兜底显示。
	if 研究类别 == RESEARCH_KIND_NONE and is_town_center and int(player.get("research_kind", 0)) == RESEARCH_KIND_AGE:
		研究类别 = RESEARCH_KIND_AGE
		研究目标 = int(player.get("research_target", -1))
		研究进度 = int(player.get("research_progress", 0))
		研究总进度 = int(player.get("research_max_progress", 0))
	_更新研究进度(研究类别, 研究目标, 研究进度, 研究总进度)
	for button in _升时代按钮:
		button.visible = is_town_center
		if is_town_center:
			button.disabled = int(button.get_meta("target_age", -1)) != age + 1
	var signature := str(building_type) if building_ready else "-1"
	if signature != _tech_signature:
		_tech_signature = signature
		_rebuild_tech_buttons(building_type if building_ready else -1)
	# 市场有自己的交易面板会盖住命令区，科技按钮改挂到市场面板内，保证两项贸易科技可见可点。
	var market_tech := building_ready and building_type == _building_market
	for button in _科技按钮:
		button.visible = building_ready and not market_tech
		_更新科技按钮状态(button, player, age, research, research_high)
	var has_market_techs := market_tech and %MarketTechRow.get_child_count() > 0
	%MarketTechTitle.visible = has_market_techs
	%MarketTechRow.visible = has_market_techs
	for child in %MarketTechRow.get_children():
		_更新科技按钮状态(child as Button, player, age, research, research_high)


func _更新科技按钮状态(button: Button, player: Dictionary, age: int, research: int, research_high: int) -> void:
	if button == null:
		return
	var tech_id: int = int(button.get_meta("tech_id", -1))
	var option: Dictionary = _tech_costs.get(tech_id, {})
	var researched := _科技已研发(research, research_high, tech_id)
	var age_ready := age >= int(option.get("required_age", 0))
	var affordable := _can_afford(option, player)
	var prerequisite := int(option.get("prerequisite_tech", -1))
	var prereq_ready := prerequisite < 0 or _科技已研发(research, research_high, prerequisite)
	button.disabled = researched or not age_ready or not affordable or not prereq_ready
	button.tooltip_text = _tech_tooltip(option, researched, age_ready, affordable, prereq_ready)


## 按低段/高段两段研究位图判断科技是否已研发；编号 ≥64 落在高段。
func _科技已研发(低段: int, 高段: int, 科技编号: int) -> bool:
	if 科技编号 < 64:
		return ((低段 >> 科技编号) & 1) == 1
	return ((高段 >> (科技编号 - 64)) & 1) == 1


## 进行中研究/升时代：名称 + 进度条 + 剩余秒数；空闲或已完成时隐藏，按钮改回已研发/置灰状态。
func _更新研究进度(研究类别: int, 研究目标: int, 研究进度: int, 研究总进度: int) -> void:
	var 进行中 := 研究类别 != RESEARCH_KIND_NONE and 研究总进度 > 0
	%ResearchProgressRow.visible = 进行中
	if not 进行中:
		return
	var 名称 := tr("研究中")
	if 研究类别 == RESEARCH_KIND_AGE:
		var 时代名: String = AGE_NAMES[研究目标] if 研究目标 > 0 and 研究目标 < AGE_NAMES.size() else tr("时代")
		名称 = tr("升级%s") % 时代名
	elif 研究类别 == RESEARCH_KIND_TECH:
		var 科技名 := _bridge.TechName(研究目标)
		名称 = tr("研究%s") % (科技名 if not 科技名.is_empty() else tr("科技"))
	var 剩余 := ceili(maxi(0, 研究总进度 - 研究进度) / 30.0)
	%ResearchProgressBar.max_value = maxi(1, 研究总进度)
	%ResearchProgressBar.value = clampi(研究进度, 0, 研究总进度)
	%ResearchProgressLabel.text = tr("%s · 剩余 %d 秒") % [名称, 剩余]


func _rebuild_tech_buttons(building_type: int) -> void:
	for slot in TECH_HOTKEY_SLOTS:
		_hotkey_buttons.erase("research_%d" % slot)
	for child in %MarketTechRow.get_children():
		%MarketTechRow.remove_child(child)
		child.queue_free()
	for button in _科技按钮:
		if not is_instance_valid(button):
			continue
		if button.get_parent() == _命令网格:
			_命令网格.remove_child(button)
		button.queue_free()
	_科技按钮.clear()
	if building_type < 0 or _bridge == null:
		_refresh_hotkey_labels()
		return
	var 市场 := building_type == _building_market
	var slot := 0
	for option: Dictionary in _bridge.ResearchableTechs(building_type):
		var tech_id := int(option["id"])
		_tech_costs[tech_id] = option
		var button := Button.new()
		button.text = str(option["name"])
		button.custom_minimum_size = 命令按钮最小尺寸
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.set_meta("tech_id", tech_id)
		button.pressed.connect(_on_tech_button_pressed.bind(tech_id))
		_装饰科技按钮(button, tech_id, building_type)
		if 市场:
			%MarketTechRow.add_child(button)
		else:
			_命令模型.add_child(button)
			_科技按钮.append(button)
		if slot < TECH_HOTKEY_SLOTS:
			_bind_hotkey(button, "research_%d" % slot)
		slot += 1
	_refresh_hotkey_labels()


## 基础三项沿用专属图标，其余科技回退到承载建筑图标，避免为每项科技手绘图标。
func _装饰科技按钮(button: Button, tech_id: int, building_type: int) -> void:
	match tech_id:
		0:
			_装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.锻造)
		1:
			_装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.鳞甲)
		2:
			_装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.锥形箭)
		_:
			_装饰带文字按钮(button, 实体图标.图标种类.建筑, building_type)


func _tech_tooltip(option: Dictionary, researched: bool, age_ready: bool, affordable: bool, prereq_ready: bool = true) -> String:
	var parts: PackedStringArray = []
	if not str(option.get("name", "")).is_empty():
		parts.append(str(option["name"]))
	if not str(option.get("description", "")).is_empty():
		parts.append(str(option["description"]))
	var cost_text := _cost_text(option)
	if not cost_text.is_empty():
		parts.append(cost_text)
	if not prereq_ready:
		parts.append(tr("需要前置科技%s") % str(option.get("prerequisite_tech_name", "")))
	if not age_ready:
		parts.append(tr("需要%s") % str(option.get("required_age_name", "")))
	if researched:
		parts.append(tr("已研发"))
	elif not prereq_ready:
		parts.append(tr("前置科技不足"))
	elif not age_ready:
		parts.append(tr("时代不足"))
	elif not affordable:
		parts.append(tr("资源不足"))
	return "　".join(parts)


func _update_market(player: Dictionary, selection: Array, my_team: int) -> void:
	var market := _selected_market(selection, my_team)
	%MarketPanel.visible = not _diplomacy_open and not market.is_empty()
	if _diplomacy_open or market.is_empty() or _bridge == null:
		return
	_ensure_market_targets(my_team)
	for row in %TradeRows.get_children():
		var resource := int(row.get_meta("market_resource", -1))
		var amount := int(row.get_child(2).value)
		row.get_child(1).text = tr("买价 %d 金/100") % _bridge.MarketBuyRate(resource)
		row.get_child(4).text = tr("卖价 %d 金/100") % _bridge.MarketSellRate(resource)
		var buy_button: Button = row.get_child(3)
		var sell_button: Button = row.get_child(5)
		buy_button.disabled = not _bridge.CanMarketBuy(resource, amount)
		sell_button.disabled = not _bridge.CanMarketSell(resource, amount)
		buy_button.tooltip_text = _market_trade_hint(resource, amount, true)
		sell_button.tooltip_text = _market_trade_hint(resource, amount, false)
	_update_tribute_button()


func _selected_market(selection: Array, my_team: int) -> Dictionary:
	if selection.size() != 1:
		return {}
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _kind_building or int(entry["team"]) != my_team:
		return {}
	if int(entry.get("building_type", -1)) != _building_market:
		return {}
	if int(entry.get("building_state", -1)) != _state_complete:
		return {}
	return entry


func _ensure_market_targets(my_team: int) -> void:
	var teams: Array = []
	for player: Dictionary in _bridge.PlayerStates():
		var team := int(player["team"])
		if team != my_team:
			teams.append(team)
	var signature := str(teams)
	if signature == _market_targets_signature:
		return
	_market_targets_signature = signature
	%MarketTargetOption.clear()
	for team: int in teams:
		%MarketTargetOption.add_item(PlayerColors.name_of(team), team)
	if %MarketTargetOption.item_count > 0:
		%MarketTargetOption.select(0)


func _update_tribute_button() -> void:
	var button: Button = %MarketTributeButton
	var hint: Label = %MarketTributeHint
	if %MarketTargetOption.item_count == 0:
		button.disabled = true
		button.tooltip_text = tr("没有可进贡的玩家")
		hint.text = ""
		return
	var target_index: int = %MarketTargetOption.selected
	if target_index < 0:
		button.disabled = true
		button.tooltip_text = tr("请选择进贡目标")
		hint.text = ""
		return
	var target := int(%MarketTargetOption.get_item_id(target_index))
	var resource_index: int = %MarketResourceOption.selected
	var resource := int(%MarketResourceOption.get_item_id(resource_index))
	var amount := _trade_amount(%MarketTributeAmount)
	var fee := int(_bridge.TributeFeePercent())
	var received := amount * (100 - fee) / 100
	hint.text = tr("%s：手续费 %d%%，实收 %d") % [tr(RESOURCE_NAMES[resource]), fee, received]
	button.disabled = not _bridge.CanTribute(target, resource, amount)
	button.tooltip_text = tr("资源不足或目标无效") if button.disabled \
		else tr("向玩家 %d 进贡 %d %s（手续费 %d%%，实收 %d）") % [
			target + 1, amount, tr(RESOURCE_NAMES[resource]), fee, received,
		]


## 外交面板每帧仅在打开时刷新；关系行按签名变化重建，避免逐 tick 重排节点。
func _update_diplomacy(_my_team: int) -> void:
	if not _diplomacy_open or _bridge == null:
		return
	_refresh_diplomacy()


func _refresh_diplomacy() -> void:
	if _bridge == null:
		return
	var my_team := int(_bridge.MyTeam)
	var players: Array = _bridge.PlayerStates()
	var player_teams: Array = _bridge.PlayerTeams()
	var player_relations: Array = _bridge.PlayerRelations()
	var signature := _diplomacy_signature(players, player_teams, player_relations)
	if signature != _diplomacy_relations_signature:
		_diplomacy_relations_signature = signature
		_rebuild_diplomacy_relations(players, player_teams, my_team)
	_ensure_diplomacy_targets(players, my_team)
	_update_diplomacy_tribute_button()


func _diplomacy_signature(players: Array, player_teams: Array, player_relations: Array) -> String:
	var parts: PackedStringArray = []
	for player: Dictionary in players:
		parts.append("%d:%d:%d:%d" % [
			int(player.get("team", -1)),
			int(player.get("defeated", 0)),
			int(player.get("winner", 0)),
			int(player.get("age", 0)),
		])
	return "%s|%s|%s" % [str(player_teams), str(player_relations), ",".join(parts)]


func _rebuild_diplomacy_relations(players: Array, player_teams: Array, my_team: int) -> void:
	var grid: GridContainer = %DiplomacyRelations
	for child in grid.get_children():
		child.free()
	for text: String in ["玩家", "队伍", "关系", "状态"]:
		grid.add_child(_diplomacy_cell(text, HORIZONTAL_ALIGNMENT_CENTER, Color(0.85, 0.88, 0.95)))
	for player: Dictionary in players:
		var player_id := int(player.get("team", -1))
		var alliance := _alliance_of(player_teams, player_id)
		var 名称 := PlayerColors.name_of(player_id) + ("（你）" if player_id == my_team else "")
		grid.add_child(_diplomacy_cell(名称, HORIZONTAL_ALIGNMENT_LEFT, PlayerColors.color_of(player_id)))
		var 队伍文本 := "中立" if alliance < 0 else "队伍 %d" % (alliance + 1)
		grid.add_child(_diplomacy_cell(队伍文本, HORIZONTAL_ALIGNMENT_RIGHT, Color(0.8, 0.83, 0.9)))
		if player_id == my_team:
			var relation := _diplomacy_relation(player_id, my_team)
			grid.add_child(_diplomacy_cell(str(relation["text"]), HORIZONTAL_ALIGNMENT_CENTER, relation["color"]))
		else:
			grid.add_child(_diplomacy_relation_option(player_id, my_team))
		grid.add_child(_diplomacy_cell(_玩家状态文本(player), HORIZONTAL_ALIGNMENT_RIGHT, Color(0.8, 0.83, 0.9)))


## 每名其他玩家一行关系下拉；改动即下发锁步指令，收到新快照后由签名变化重建。
func _diplomacy_relation_option(player_id: int, my_team: int) -> OptionButton:
	var option := OptionButton.new()
	option.custom_minimum_size = Vector2(96, 0)
	for value: int in DIPLOMACY_RELATION_VALUES:
		option.add_item(tr(DIPLOMACY_RELATION_NAMES[value]), value)
	var current := int(_bridge.PlayerRelation(my_team, player_id))
	for index in option.item_count:
		if int(option.get_item_id(index)) == current:
			option.select(index)
			break
	option.item_selected.connect(_on_diplomacy_relation_selected.bind(player_id, option))
	return option


func _on_diplomacy_relation_selected(index: int, player_id: int, option: OptionButton) -> void:
	diplomacy_relation_requested.emit(player_id, int(option.get_item_id(index)))


func _diplomacy_cell(text: String, alignment: int, color: Color) -> Label:
	var cell := Label.new()
	cell.text = text
	cell.horizontal_alignment = alignment
	cell.custom_minimum_size = Vector2(0, 24)
	cell.add_theme_color_override("font_color", color)
	return cell


func _alliance_of(player_teams: Array, player_id: int) -> int:
	if player_id < 0 or player_id >= player_teams.size():
		return -1
	return int(player_teams[player_id])


## 己方固定展示；其余玩家按模拟层下发的真实外交关系取值着色。
func _diplomacy_relation(player_id: int, my_team: int) -> Dictionary:
	if player_id == my_team:
		return {"text": "己方", "value": -1, "color": Color(0.35, 0.86, 0.42)}
	var relation := int(_bridge.PlayerRelation(my_team, player_id))
	match relation:
		DIPLOMACY_ALLY:
			return {"text": "盟友", "value": relation, "color": Color(0.35, 0.72, 0.92)}
		DIPLOMACY_NEUTRAL:
			return {"text": "中立", "value": relation, "color": Color(0.86, 0.8, 0.45)}
		DIPLOMACY_ENEMY:
			return {"text": "敌人", "value": relation, "color": Color(0.93, 0.32, 0.26)}
	return {"text": "未知", "value": relation, "color": Color(0.8, 0.83, 0.9)}


func _ensure_diplomacy_targets(players: Array, my_team: int) -> void:
	var teams: Array = []
	for player: Dictionary in players:
		var team := int(player["team"])
		if team != my_team:
			teams.append(team)
	var signature := str(teams)
	if signature == _diplomacy_targets_signature:
		return
	_diplomacy_targets_signature = signature
	%DiplomacyTargetOption.clear()
	for team: int in teams:
		%DiplomacyTargetOption.add_item(PlayerColors.name_of(team), team)
	if %DiplomacyTargetOption.item_count > 0:
		%DiplomacyTargetOption.select(0)


func _update_diplomacy_tribute_button() -> void:
	var button: Button = %DiplomacyTributeButton
	var hint: Label = %DiplomacyTributeHint
	if _bridge == null or %DiplomacyTargetOption.item_count == 0:
		button.disabled = true
		button.tooltip_text = tr("没有可进贡的玩家")
		hint.text = ""
		return
	var target_index: int = %DiplomacyTargetOption.selected
	if target_index < 0:
		button.disabled = true
		button.tooltip_text = tr("请选择进贡目标")
		hint.text = ""
		return
	var target := int(%DiplomacyTargetOption.get_item_id(target_index))
	var resource_index: int = %DiplomacyResourceOption.selected
	var resource := int(%DiplomacyResourceOption.get_item_id(resource_index))
	var amount := _trade_amount(%DiplomacyTributeAmount)
	var fee := int(_bridge.TributeFeePercent())
	var received := amount * (100 - fee) / 100
	hint.text = tr("%s：手续费 %d%%，实收 %d") % [tr(RESOURCE_NAMES[resource]), fee, received]
	button.disabled = not _bridge.CanTribute(target, resource, amount)
	button.tooltip_text = tr("资源不足或目标无效") if button.disabled \
		else tr("向玩家 %d 进贡 %d %s（手续费 %d%%，实收 %d）") % [
			target + 1, amount, tr(RESOURCE_NAMES[resource]), fee, received,
		]


func _on_diplomacy_tribute_pressed() -> void:
	var target_index: int = %DiplomacyTargetOption.selected
	var resource_index: int = %DiplomacyResourceOption.selected
	if target_index < 0 or resource_index < 0:
		return
	tribute_requested.emit(
		int(%DiplomacyTargetOption.get_item_id(target_index)),
		int(%DiplomacyResourceOption.get_item_id(resource_index)),
		_trade_amount(%DiplomacyTributeAmount))


func _market_trade_hint(resource: int, amount: int, buying: bool) -> String:
	var name: String = RESOURCE_NAMES[resource]
	if not _bridge.HasCompletedMarket:
		return tr("需要已完工市场")
	if buying:
		if not _bridge.CanMarketBuy(resource, amount):
			return tr("金币不足")
		return tr("花费 %d 金买入 %d %s") % [
			_bridge.MarketBuyRate(resource) * amount / 100, amount, name,
		]
	if not _bridge.CanMarketSell(resource, amount):
		return tr("%s不足") % name
	return tr("卖出 %d %s 获得 %d 金") % [amount, name, _bridge.MarketSellRate(resource) * amount / 100]


func _trade_amount(spin: SpinBox) -> int:
	var amount := int(spin.value)
	if Input.is_key_pressed(KEY_SHIFT):
		amount = mini(amount * SHIFT_BATCH, MAX_TRADE_AMOUNT)
	return maxi(amount, 1)


func _market_row(resource: int) -> Control:
	for row in %TradeRows.get_children():
		if int(row.get_meta("market_resource", -1)) == resource:
			return row
	return null


func _can_afford(cost: Dictionary, player: Dictionary) -> bool:
	if cost.is_empty():
		return false
	return player["wood"] >= int(cost["wood"]) \
		and player["food"] >= int(cost["food"]) \
		and player["gold"] >= int(cost["gold"]) \
		and player["stone"] >= int(cost["stone"])


func _apply_build_tooltips() -> void:
	for button in _建造按钮:
		var building_type: int = button.get_meta("building_type", -1)
		button.tooltip_text = _build_tooltip(building_type)


## 建造按钮提示：造价 + 该建筑所需时代（黑暗时代不标注）。
func _build_tooltip(building_type: int) -> String:
	var parts: PackedStringArray = []
	var 名称 := str(_building_costs.get(building_type, {}).get("name", ""))
	if not 名称.is_empty():
		parts.append(名称)
	var cost_text := _cost_text(_building_costs.get(building_type, {}))
	if not cost_text.is_empty():
		parts.append(cost_text)
	var required := int(_building_ages.get(building_type, 0))
	if required > 0 and required < AGE_NAMES.size():
		parts.append("需要%s" % AGE_NAMES[required])
	return "　".join(parts)


func _apply_unit_tooltips() -> void:
	for button in _训练按钮:
		var unit_type: int = button.get_meta("unit_type", -999)
		var option: Dictionary = _unit_costs.get(unit_type, {})
		button.tooltip_text = _带名称提示(str(option.get("name", "")), "%s　%s" % [_cost_text(option), _批量训练提示()])


## 训练按钮提示的统一批量快捷说明，避免三处 tooltip 刷新时口径不一。
func _批量训练提示() -> String:
	return tr("按住 Shift 一次排入 %d 个") % 批量训练数量


func _带名称提示(名称: String, 详情: String) -> String:
	if 名称.is_empty():
		return 详情
	if 详情.is_empty():
		return 名称
	return "%s　%s" % [名称, 详情]


func _cost_text(cost: Dictionary) -> String:
	if cost.is_empty():
		return ""
	var parts: PackedStringArray = []
	for key: String in ["wood", "food", "gold", "stone"]:
		if int(cost[key]) > 0:
			parts.append("%s %d" % [tr({"wood": "木", "food": "食", "gold": "金", "stone": "石"}[key]), cost[key]])
	return tr("造价：%s") % "　".join(parts)


func set_placement_hint(building_name: String) -> void:
	%PlacementHint.text = tr("放置 %s：左键确认，右键或 Esc 取消") % building_name
	%PlacementHint.show()
	%CancelPlacementButton.show()
	_当前页名称 = "命令 II"
	_更新命令页()


func set_command_hint(text: String) -> void:
	%PlacementHint.text = text
	%PlacementHint.show()


func clear_placement_hint() -> void:
	%PlacementHint.hide()
	%CancelPlacementButton.hide()
	_更新命令页()


func set_notice(text: String) -> void:
	%NoticeLabel.text = text
	_notice_serial += 1
	var serial := _notice_serial
	await get_tree().create_timer(2.5).timeout
	if serial == _notice_serial:
		%NoticeLabel.text = ""


func push_notification(text: String) -> void:
	var label := Label.new()
	label.text = text
	%NoticeFeed.add_child(label)
	while %NoticeFeed.get_child_count() > NOTICE_LIMIT:
		var oldest := %NoticeFeed.get_child(0)
		%NoticeFeed.remove_child(oldest)
		oldest.queue_free()


func push_chat_line(text: String) -> void:
	%ChatLog.add_text("%s\n" % text)
	%ChatLog.scroll_to_line(maxi(0, %ChatLog.get_line_count() - 1))


func show_unit_tooltip(entry: Dictionary, screen_position: Vector2) -> void:
	%TooltipTitle.text = str(entry["name"])
	%TooltipBody.text = _tooltip_body(entry)
	%TooltipPanel.show()
	var panel_size: Vector2 = %TooltipPanel.get_combined_minimum_size()
	var viewport_size := get_viewport().get_visible_rect().size
	var target := screen_position + TOOLTIP_OFFSET
	target.x = clampf(target.x, 0.0, viewport_size.x - panel_size.x - TOOLTIP_MARGIN)
	target.y = clampf(target.y, 0.0, viewport_size.y - panel_size.y - TOOLTIP_MARGIN)
	%TooltipPanel.position = target


func hide_unit_tooltip() -> void:
	%TooltipPanel.hide()


func open_pause_menu() -> void:
	%PauseMenu.open()


func close_pause_menu() -> void:
	%PauseMenu.close()


func _tooltip_body(entry: Dictionary) -> String:
	var lines: PackedStringArray = [tr("生命 %d / %d") % [entry["hp"], entry["max_hp"]]]
	if int(entry["kind"]) == _kind_building:
		lines.append(_building_state_text(entry))
		var training := _building_training_text(entry)
		if not training.is_empty():
			lines.append(training)
	elif int(entry["kind"]) == _kind_transport_ship:
		lines.append(_transport_crew_text(entry))
	elif int(entry.get("unit_type", -1)) == _unit_trebuchet:
		lines.append(_trebuchet_state_text(entry))
	lines.append_array(_attribute_lines(entry))
	return "\n".join(lines)


func _transport_crew_text(entry: Dictionary) -> String:
	return tr("乘员 %d / %d") % [entry["transport_count"], entry["transport_capacity"]]


func _trebuchet_state_text(entry: Dictionary) -> String:
	match int(entry.get("trebuchet_state", 0)):
		TREBUCHET_STATE_UNPACKING:
			return tr("架设中")
		TREBUCHET_STATE_UNPACKED:
			return tr("已架设")
		TREBUCHET_STATE_PACKING:
			return tr("收起中")
		_:
			return tr("已收起")


func _on_chat_submitted(text: String) -> void:
	var trimmed := text.strip_edges()
	if trimmed.is_empty():
		return
	chat_submitted.emit(%ChatChannelOption.get_selected_id(), trimmed)
	%ChatInput.text = ""


func _on_war_cry_pressed() -> void:
	var cry: String = WAR_CRIES[_war_cry_index % WAR_CRIES.size()]
	_war_cry_index += 1
	chat_submitted.emit(%ChatChannelOption.get_selected_id(), cry)


func _on_signal_pressed() -> void:
	map_signal_requested.emit()


func _on_chat_send_pressed() -> void:
	_on_chat_submitted(%ChatInput.text)
	%ChatInput.grab_focus()


func _on_chat_button_pressed() -> void:
	var chat: PanelContainer = %ChatPanel
	var open := not chat.visible
	chat.visible = open
	(%SelectionPanel as PanelContainer).visible = not open
	if open:
		%ChatInput.grab_focus()


## 选项里的“默认游戏速度”决定新对局起始速度，速度只在开局前确定，对局顶栏不再提供实时调速。
func apply_default_speed(index: int) -> void:
	var clamped := clampi(index, 0, GAME_SPEEDS.size() - 1)
	Engine.time_scale = GAME_SPEEDS[clamped]


func _on_menu_pressed() -> void:
	open_pause_menu()


## 外交面板：按玩家/队伍展示关系，并提供独立的进贡入口；再次点击关闭。
func _on_diplomacy_pressed() -> void:
	_diplomacy_open = not _diplomacy_open
	%DiplomacyPanel.visible = _diplomacy_open
	if _diplomacy_open:
		%MarketPanel.hide()
		_diplomacy_relations_signature = ""
		_refresh_diplomacy()


func _on_objectives_pressed() -> void:
	_ensure_objectives_dialog()
	_refresh_objectives()
	_objectives_dialog.popup_centered(Vector2i(560, 500))


func open_objectives() -> void:
	_on_objectives_pressed()


## 目标面板：懒创建一次，之后每帧仅在可见时刷新，避免常驻开销。
func _ensure_objectives_dialog() -> void:
	if _objectives_dialog != null:
		return
	_objectives_dialog = AcceptDialog.new()
	_objectives_dialog.title = "目标"
	_objectives_dialog.min_size = Vector2i(560, 500)
	_objectives_text = RichTextLabel.new()
	_objectives_text.bbcode_enabled = true
	_objectives_text.scroll_active = true
	_objectives_text.fit_content = false
	_objectives_text.custom_minimum_size = Vector2(520, 440)
	_objectives_dialog.add_child(_objectives_text)
	add_child(_objectives_dialog)


func _refresh_objectives() -> void:
	if _objectives_text != null:
		_objectives_text.text = _objectives_body()


const 玩家列表列名 := ["玩家", "总分", "军事", "经济", "科技", "时代", "击杀", "损失", "采集", "状态"]


func _on_player_list_pressed() -> void:
	_确保玩家列表对话框()
	_刷新玩家列表()
	_玩家列表对话框.popup_centered(Vector2i(820, 420))


func open_player_list() -> void:
	_on_player_list_pressed()


## 玩家列表：懒创建一次，仅在可见时按 tick 刷新，复用 GameBridge.PlayerStates() 的实时数据。
func _确保玩家列表对话框() -> void:
	if _玩家列表对话框 != null:
		return
	_玩家列表对话框 = AcceptDialog.new()
	_玩家列表对话框.title = "玩家列表"
	_玩家列表对话框.min_size = Vector2i(820, 420)
	var 外边距 := MarginContainer.new()
	外边距.add_theme_constant_override("margin_left", 16)
	外边距.add_theme_constant_override("margin_top", 12)
	外边距.add_theme_constant_override("margin_right", 16)
	外边距.add_theme_constant_override("margin_bottom", 12)
	_玩家列表表格 = GridContainer.new()
	_玩家列表表格.columns = 玩家列表列名.size()
	_玩家列表表格.add_theme_constant_override("h_separation", 22)
	_玩家列表表格.add_theme_constant_override("v_separation", 8)
	外边距.add_child(_玩家列表表格)
	_玩家列表对话框.add_child(外边距)
	add_child(_玩家列表对话框)


func _刷新玩家列表() -> void:
	if _玩家列表表格 == null:
		return
	var 玩家列表 := _排序后的玩家列表()
	if 玩家列表.size() != _玩家列表行数:
		_重建玩家列表表格()
	_填充玩家列表表格(玩家列表)


## 表头 + 每玩家一行，单元格按列号决定对齐；行数变化时重建，其余每 tick 仅改文字与颜色。
func _重建玩家列表表格() -> void:
	_玩家列表行数 = _排序后的玩家列表().size()
	for 单元格: Label in _玩家列表单元格:
		单元格.free()
	_玩家列表单元格.clear()
	for 列号 in 玩家列表列名.size():
		var 单元格 := _新建玩家列表单元格(列号, true)
		单元格.text = 玩家列表列名[列号]
		_玩家列表表格.add_child(单元格)
		_玩家列表单元格.append(单元格)
	for _行号 in _玩家列表行数:
		for 列号 in 玩家列表列名.size():
			var 单元格 := _新建玩家列表单元格(列号, false)
			_玩家列表表格.add_child(单元格)
			_玩家列表单元格.append(单元格)


func _新建玩家列表单元格(列号: int, 是表头: bool) -> Label:
	var 单元格 := Label.new()
	单元格.custom_minimum_size = Vector2(0, 24)
	单元格.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT if 列号 == 0 else HORIZONTAL_ALIGNMENT_RIGHT
	if 是表头:
		单元格.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		单元格.add_theme_font_size_override("font_size", 15)
		单元格.add_theme_color_override("font_color", Color(0.85, 0.88, 0.95))
		return 单元格
	if 列号 == 0 or 列号 == 5 or 列号 == 玩家列表列名.size() - 1:
		单元格.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT
	return 单元格


func _填充玩家列表表格(玩家列表: Array) -> void:
	var 我的队伍 := int(_bridge.MyTeam)
	for 行号 in 玩家列表.size():
		var 玩家: Dictionary = 玩家列表[行号]
		var 队伍 := int(玩家.get("team", -1))
		var 是己方 := 队伍 == 我的队伍
		var 名称 := PlayerColors.name_of(队伍) + ("（你）" if 是己方 else "")
		var 时代编号 := int(玩家.get("age", 0))
		var 时代文本: String = AGE_NAMES[时代编号] if 时代编号 >= 0 and 时代编号 < AGE_NAMES.size() else "未知时代"
		var 单元格文本 := [
			名称,
			str(int(玩家.get("score", 0))),
			str(int(玩家.get("score_military", 0))),
			str(int(玩家.get("score_economy", 0))),
			str(int(玩家.get("score_tech", 0))),
			时代文本,
			str(int(玩家.get("kills", 0))),
			str(int(玩家.get("losses", 0))),
			str(int(玩家.get("gathered", 0))),
			_玩家状态文本(玩家),
		]
		for 列号 in 单元格文本.size():
			var 标签 := _玩家列表单元格[(行号 + 1) * 玩家列表列名.size() + 列号]
			标签.text = 单元格文本[列号]
			标签.remove_theme_color_override("font_color")
			if 列号 == 0:
				标签.add_theme_color_override("font_color", PlayerColors.color_of(队伍))
			elif 是己方:
				标签.add_theme_color_override("font_color", Color(1.0, 0.85, 0.4))


## 按总分降序、同分按队伍号升序，保证表格顺序稳定；己方行的名称标注「你」。
func _排序后的玩家列表() -> Array:
	if _bridge == null:
		return []
	var 玩家列表: Array = _bridge.PlayerStates().duplicate()
	玩家列表.sort_custom(func(左: Dictionary, 右: Dictionary) -> bool:
		var 左分 := int(左.get("score", 0))
		var 右分 := int(右.get("score", 0))
		if 左分 == 右分:
			return int(左.get("team", 0)) < int(右.get("team", 0))
		return 左分 > 右分)
	return 玩家列表


func _玩家状态文本(玩家: Dictionary) -> String:
	if int(玩家.get("winner", 0)) != 0:
		return "获胜"
	if int(玩家.get("defeated", 0)) != 0:
		return "已淘汰"
	return "存活"


func _objectives_body() -> String:
	if _bridge == null:
		return "尚无对局数据。"
	if _bridge.HasTutorial:
		return _tutorial_objectives_body()
	var rules: Dictionary = _bridge.MatchRules()
	var players: Array = _bridge.PlayerStates()
	if rules.is_empty() or players.is_empty():
		return "对局尚未开始。"
	var mask := int(rules.get("rule_mask", 0))
	var tick := int(rules.get("tick", 0))
	var lines: Array = []
	lines.append("[b][font_size=20]本局目标[/font_size][/b]")
	lines.append("游戏时间：%s" % _格式化时间(tick))
	var winner_team := int(rules.get("winner_team", -1))
	if winner_team >= 0:
		lines.append("%s已获胜" % _team_label(winner_team))
	lines.append("")
	if mask == 0:
		lines.append("本局未启用胜利条件。")
		return "\n".join(lines)
	if (mask & 1) != 0:
		lines.append_array(_conquest_lines(players))
		lines.append("")
	if (mask & 2) != 0:
		lines.append_array(_regicide_lines(players))
		lines.append("")
	if (mask & 4) != 0:
		lines.append_array(_hold_lines(players, "奇观", "建成奇观并守住", int(rules.get("wonder_hold_ticks", 0)), "wonder_hold"))
		lines.append("")
	if (mask & 8) != 0:
		lines.append_array(_hold_lines(players, "圣物", "集齐全部圣物并守住", int(rules.get("relic_hold_ticks", 0)), "relic_hold"))
		lines.append("")
	if (mask & 16) != 0:
		lines.append_array(_score_lines(players, tick, int(rules.get("score_tick_limit", 0))))
	return "\n".join(lines)


## 教程局展示脚本目标清单：已完成的打勾，未完成的标注当前进度。
func _tutorial_objectives_body() -> String:
	var lines: Array = []
	lines.append("[b][font_size=20]%s[/font_size][/b]" % _bridge.TutorialTitle)
	lines.append("")
	for objective: Dictionary in _bridge.TutorialObjectives():
		var done: bool = bool(objective["done"])
		var mark := "[color=#7fd67f][b]✓[/b][/color]" if done else "•"
		var text := str(objective["text"])
		if done:
			lines.append("%s %s" % [mark, text])
		else:
			var shown: int = mini(int(objective["progress"]), int(objective["target"]))
			lines.append("%s %s（%d / %d）" % [mark, text, shown, int(objective["target"])])
	lines.append("")
	lines.append("达成全部目标即获得胜利，城镇中心被摧毁则失败。")
	return "\n".join(lines)


func _team_label(team: int) -> String:
	var color: String = PlayerColors.color_of(team).to_html(false)
	return "[color=#%s][b]%s[/b][/color]" % [color, PlayerColors.name_of(team)]


func _conquest_lines(players: Array) -> Array:
	var alive: Array = []
	for player in players:
		if int(player.get("defeated", 0)) == 0:
			alive.append(_team_label(int(player["team"])))
	var lines: Array = ["[b]征服[/b]：消灭所有敌方单位与建筑"]
	lines.append("存活 %d / %d：%s" % [
		alive.size(), players.size(), "、".join(alive) if not alive.is_empty() else "无",
	])
	return lines


func _regicide_lines(players: Array) -> Array:
	var lines: Array = ["[b]弑君[/b]：消灭敌方国王"]
	for player in players:
		var status := "无国王"
		if int(player.get("defeated", 0)) != 0:
			status = "已出局"
		elif int(player.get("king_alive", 0)) != 0:
			status = "国王存活"
		elif int(player.get("had_king", 0)) != 0:
			status = "国王阵亡"
		lines.append("%s：%s" % [_team_label(int(player["team"])), status])
	return lines


func _hold_lines(players: Array, title: String, rule: String, threshold: int, key: String) -> Array:
	var lines: Array = ["[b]%s[/b]：%s %s" % [title, rule, _格式化时间(threshold)]]
	var any := false
	for player in players:
		var hold := int(player.get(key, 0))
		if hold <= 0:
			continue
		any = true
		var percent := int(100.0 * float(hold) / float(max(threshold, 1)))
		lines.append("%s：已坚持 %s（%d%%）" % [_team_label(int(player["team"])), _格式化时间(hold), percent])
	if not any:
		lines.append("暂无队伍达成条件")
	return lines


func _score_lines(players: Array, tick: int, limit: int) -> Array:
	var lines: Array = ["[b]分数[/b]：限时结束时最高分获胜"]
	var remaining: int = max(limit - tick, 0)
	lines.append("剩余 %s（总时长 %s）" % [_格式化时间(remaining), _格式化时间(limit)])
	for player in players:
		lines.append("%s：%d 分" % [_team_label(int(player["team"])), int(player.get("score", 0))])
	return lines


func _on_idle_villager_pressed() -> void:
	idle_villager_requested.emit()


func _on_town_bell_pressed() -> void:
	_town_bell_enabled = not _town_bell_enabled
	%TownBellButton.text = tr("解除警钟") if _town_bell_enabled else tr("城镇警钟")
	town_bell_toggled.emit(_town_bell_enabled)


func _on_auto_reseed_toggled(enabled: bool) -> void:
	%AutoReseedButton.text = tr("自动重播：开") if enabled else tr("自动重播：关")
	auto_reseed_toggled.emit(enabled)


func _on_formation_pressed(formation: int) -> void:
	formation_requested.emit(formation)


func _show_unavailable(message: String) -> void:
	%UnavailableDialog.dialog_text = message
	%UnavailableDialog.popup_centered()


func set_selection_box(rect: Rect2) -> void:
	%SelectionBox.position = rect.position
	%SelectionBox.size = rect.size
	%SelectionBox.show()


func hide_selection_box() -> void:
	%SelectionBox.hide()


func _on_build_button_pressed(building_type: int) -> void:
	build_requested.emit(building_type)


func _on_train_button_pressed(unit_type: int) -> void:
	train_requested.emit(unit_type, 训练数量(Input.is_key_pressed(KEY_SHIFT)))


## 训练数量由 Shift 修饰键决定：按住 Shift 排入一批，否则排 1 个。热键路径与鼠标点击共用此入口。
func 训练数量(shift按下: bool) -> int:
	return 批量训练数量 if shift按下 else 1


func _on_tech_button_pressed(tech_id: int) -> void:
	research_requested.emit(tech_id)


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
	if _selected_transport_id >= 0:
		transport_unload_requested.emit(_selected_transport_id)


func _on_garrison_release_pressed() -> void:
	if _selected_garrison_building_id >= 0:
		garrison_release_requested.emit(_selected_garrison_building_id)


func _on_gate_open_pressed() -> void:
	if _selected_gate_id >= 0:
		gate_state_requested.emit(_selected_gate_id, _gate_state_open)


func _on_gate_close_pressed() -> void:
	if _selected_gate_id >= 0:
		gate_state_requested.emit(_selected_gate_id, _gate_state_closed)


func _on_gate_lock_pressed() -> void:
	if _selected_gate_id >= 0:
		gate_state_requested.emit(_selected_gate_id, _gate_state_locked)


func _on_cancel_placement_pressed() -> void:
	placement_cancelled.emit()


func _on_market_buy_pressed(resource: int) -> void:
	var row := _market_row(resource)
	if row != null:
		market_buy_requested.emit(resource, _trade_amount(row.get_child(2)))


func _on_market_sell_pressed(resource: int) -> void:
	var row := _market_row(resource)
	if row != null:
		market_sell_requested.emit(resource, _trade_amount(row.get_child(2)))


func _on_tribute_pressed() -> void:
	var target_index: int = %MarketTargetOption.selected
	var resource_index: int = %MarketResourceOption.selected
	if target_index < 0 or resource_index < 0:
		return
	tribute_requested.emit(
		int(%MarketTargetOption.get_item_id(target_index)),
		int(%MarketResourceOption.get_item_id(resource_index)),
		_trade_amount(%MarketTributeAmount))
