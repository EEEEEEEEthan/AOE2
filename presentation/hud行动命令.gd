extends RefCounted
## 行动命令：攻击/巡逻/守卫等行动与阵型、快捷区，以及城门/运输船/驻军等上下文命令。
## 放置与命令提示也在这里维护，因为它们与命令页切换和取消放置按钮绑定。

var _hud
var _辅助
var _网格
var _热键
const STANCE_NAMES := ["进攻", "防御", "坚守", "不还击"]
var 阵型按钮: Array[Button] = []
var 行动按钮: Array[Button] = []
var 快捷按钮: Array[Button] = []
var _selected_transport_id = -1
var _selected_garrison_building_id = -1
var _selected_gate_id = -1
var _selected_farm_id = -1


func _init(hud, 辅助, 网格, 热键) -> void:
	_hud = hud
	_辅助 = 辅助
	_网格 = 网格
	_热键 = 热键


func 收集按钮() -> void:
	阵型按钮.clear()
	for 子节点 in _hud.get_node("%FormationRow").get_children():
		var 按钮 = 子节点 as Button
		if 按钮 != null:
			阵型按钮.append(按钮)
	行动按钮 = [
		_hud.get_node("%AttackMoveButton"), _hud.get_node("%PatrolButton"), _hud.get_node("%GuardButton"), _hud.get_node("%StanceButton"),
		_hud.get_node("%RepairButton"),
		_hud.get_node("%AttackGroundButton"), _hud.get_node("%HealButton"), _hud.get_node("%ConvertButton"), _hud.get_node("%PickupRelicButton"),
		_hud.get_node("%DepositRelicButton"), _hud.get_node("%StopButton"), _hud.get_node("%ReturnWorkButton"), _hud.get_node("%DeleteButton"),
		_hud.get_node("%GateOpenButton"), _hud.get_node("%GateCloseButton"), _hud.get_node("%GateLockButton"),
		_hud.get_node("%ReseedFarmButton"),
		_hud.get_node("%UnloadButton"), _hud.get_node("%GarrisonReleaseButton"), _hud.get_node("%CancelPlacementButton"),
	]
	快捷按钮 = [_hud.get_node("%TownBellButton"), _hud.get_node("%AutoReseedButton")]
	for 按钮 in 全部按钮():
		按钮.custom_minimum_size = _辅助.命令按钮最小尺寸
		按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL


func 全部按钮() -> Array[Button]:
	var 列表: Array[Button] = []
	列表.append_array(阵型按钮)
	列表.append_array(行动按钮)
	列表.append_array(快捷按钮)
	return 列表


func 生成页() -> Array:
	return [
		_建命令页("命令", 行动按钮.slice(0, _辅助.命令页每页)),
		_建命令页("命令 II", 行动按钮.slice(_辅助.命令页每页)),
		_建命令页("阵型", 阵型按钮),
		_建命令页("快捷", 快捷按钮),
	]


func _建命令页(名称: String, 按钮: Array) -> Dictionary:
	return {"名称": 名称, "按钮": 按钮}


## 快捷区随归属出现：城镇警钟与自动重播归己方城镇中心。
func 更新快捷区(context: Dictionary) -> void:
	var town_center: Dictionary = context["own_town_center"]
	var show_bell = not town_center.is_empty()
	(_hud.get_node("%TownBellButton") as Button).visible = show_bell
	(_hud.get_node("%AutoReseedButton") as Button).visible = show_bell
	if show_bell:
		var auto_enabled = _hud._bridge != null and _hud._bridge.AutoReseedEnabled()
		var reseed = _hud.get_node("%AutoReseedButton") as Button
		reseed.set_pressed_no_signal(auto_enabled)
		reseed.text = tr("自动重播：开") if auto_enabled else tr("自动重播：关")
	(_hud.get_node("%UtilityTitle") as Control).visible = show_bell
	(_hud.get_node("%UtilityRow") as Control).visible = show_bell


func 更新行动(selection: Array, my_team: int) -> void:
	更新快捷区(_辅助.选择上下文(selection, my_team))
	var has_combat = false
	var has_villager = false
	var has_unit = false
	var has_deletable = false
	var has_monk = false
	var monk_carrying = false
	var has_siege = false
	for entry: Dictionary in selection:
		if int(entry["team"]) != my_team:
			continue
		if int(entry["kind"]) == _hud._kind_building:
			has_deletable = true
			continue
		has_unit = true
		has_deletable = true
		if int(entry["kind"]) == _hud._kind_villager:
			has_villager = true
		elif int(entry["kind"]) == _hud._kind_monk:
			has_monk = true
			if _hud._bridge != null and _hud._bridge.MonkCarriesRelic(int(entry.get("id", -1))):
				monk_carrying = true
		elif int(entry["kind"]) == _hud._kind_unit:
			has_combat = true
			var unit_type = int(entry.get("unit_type", -1))
			if unit_type == _hud._unit_mangonel or unit_type == _hud._unit_trebuchet:
				has_siege = true
	(_hud.get_node("%AttackMoveButton") as Button).visible = has_combat
	(_hud.get_node("%PatrolButton") as Button).visible = has_combat
	(_hud.get_node("%GuardButton") as Button).visible = has_combat
	var 姿态按钮 := _hud.get_node("%StanceButton") as Button
	姿态按钮.visible = has_combat
	if has_combat:
		姿态按钮.tooltip_text = tr("战斗姿态：%s（点击循环切换）") % _当前姿态名(selection, my_team)
	(_hud.get_node("%RepairButton") as Button).visible = has_villager
	(_hud.get_node("%AttackGroundButton") as Button).visible = has_siege
	(_hud.get_node("%HealButton") as Button).visible = has_monk
	(_hud.get_node("%ConvertButton") as Button).visible = has_monk
	(_hud.get_node("%PickupRelicButton") as Button).visible = has_monk
	(_hud.get_node("%DepositRelicButton") as Button).visible = has_monk
	(_hud.get_node("%DepositRelicButton") as Button).disabled = not monk_carrying
	(_hud.get_node("%HealButton") as Button).tooltip_text = tr("治疗：左键选择受损友军或建筑")
	(_hud.get_node("%ConvertButton") as Button).tooltip_text = tr("招降：左键选择敌方单位；研究赎罪后可招降敌方僧侣，研究救赎后可招降已完工建筑")
	(_hud.get_node("%PickupRelicButton") as Button).tooltip_text = tr("拾取圣物：左键选择地面圣物")
	(_hud.get_node("%DepositRelicButton") as Button).tooltip_text = tr("存放圣物：需携带圣物，左键选择己方修道院")
	(_hud.get_node("%DeleteButton") as Button).visible = has_deletable
	(_hud.get_node("%ReturnWorkButton") as Button).visible = has_unit
	(_hud.get_node("%StopButton") as Button).visible = has_unit
	for button in 阵型按钮:
		button.visible = has_combat


## 取首个己方军事单位的当前姿态作为循环起点；无军事单位时按进攻显示。
func _当前姿态名(selection: Array, my_team: int) -> String:
	for entry: Dictionary in selection:
		if int(entry.get("kind", -1)) != _hud._kind_unit or int(entry.get("team", -1)) != my_team:
			continue
		var 姿态 := clampi(int(entry.get("stance", 0)), 0, STANCE_NAMES.size() - 1)
		return tr(STANCE_NAMES[姿态])
	return tr(STANCE_NAMES[0])


func 更新运输卸载(selection: Array, my_team: int) -> void:
	var button: Button = _hud.get_node("%UnloadButton")
	_selected_transport_id = -1
	button.visible = false
	if selection.size() != 1:
		return
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _hud._kind_transport_ship or int(entry["team"]) != my_team:
		return
	_selected_transport_id = int(entry["id"])
	button.visible = true
	button.text = tr("卸载 %d/%d") % [entry["transport_count"], entry["transport_capacity"]]
	button.disabled = not _hud._bridge.CanTransportUnload(_selected_transport_id)


func 更新驻军放出(selection: Array, my_team: int) -> void:
	var button: Button = _hud.get_node("%GarrisonReleaseButton")
	_selected_garrison_building_id = -1
	button.visible = false
	if selection.size() != 1:
		return
	var entry: Dictionary = selection[0]
	if int(entry["team"]) != my_team:
		return
	# 可驻军建筑与冲车都带驻军容量；冲车在快照里仍是单位种类。
	if int(entry.get("garrison_capacity", 0)) <= 0:
		return
	_selected_garrison_building_id = int(entry["id"])
	button.visible = true
	button.text = tr("放出全部 %d/%d") % [entry.get("garrison_count", 0), entry["garrison_capacity"]]
	button.disabled = int(entry.get("garrison_count", 0)) <= 0


## 城门三态按钮：仅选中单个己方已完工城门时出现，pressed 高亮按快照 gate_state 刷新。
func 更新城门按钮(selection: Array, my_team: int) -> void:
	var gate = _selected_gate(selection, my_team)
	_selected_gate_id = int(gate.get("id", -1))
	var visible = not gate.is_empty()
	(_hud.get_node("%GateOpenButton") as Button).visible = visible
	(_hud.get_node("%GateCloseButton") as Button).visible = visible
	(_hud.get_node("%GateLockButton") as Button).visible = visible
	if not visible:
		return
	var state = int(gate.get("gate_state", _hud._gate_state_closed))
	(_hud.get_node("%GateOpenButton") as Button).set_pressed_no_signal(state == _hud._gate_state_open)
	(_hud.get_node("%GateCloseButton") as Button).set_pressed_no_signal(state == _hud._gate_state_closed)
	(_hud.get_node("%GateLockButton") as Button).set_pressed_no_signal(state == _hud._gate_state_locked)


func _selected_gate(selection: Array, my_team: int) -> Dictionary:
	if selection.size() != 1:
		return {}
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _hud._kind_building or int(entry["team"]) != my_team:
		return {}
	if _hud._bridge == null or not _hud._bridge.BuildingTypeIsGate(int(entry.get("building_type", -1))):
		return {}
	if int(entry.get("building_state", -1)) != _hud._state_complete:
		return {}
	return entry


## 重播按钮：仅选中单个己方已完工且已耗尽的农田时出现，木材不足时置灰。
func 更新农田按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	var farm = _selected_farm(selection, my_team)
	_selected_farm_id = int(farm.get("id", -1))
	var button := _hud.get_node("%ReseedFarmButton") as Button
	button.visible = not farm.is_empty()
	if farm.is_empty():
		return
	button.text = tr("重播（%d 木材）") % _hud._farm_reseed_cost
	button.disabled = int(player.get("wood", 0)) < _hud._farm_reseed_cost


func _selected_farm(selection: Array, my_team: int) -> Dictionary:
	if selection.size() != 1:
		return {}
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _hud._kind_building or int(entry["team"]) != my_team:
		return {}
	if int(entry.get("building_type", -1)) != _hud._building_farm:
		return {}
	if int(entry.get("building_state", -1)) != _hud._state_complete:
		return {}
	if int(entry.get("node_remaining", 0)) > 0:
		return {}
	return entry


func 设置放置提示(building_name: String) -> void:
	(_hud.get_node("%PlacementHint") as Label).text = tr("放置 %s：左键确认，右键或 Esc 取消") % building_name
	(_hud.get_node("%PlacementHint") as Control).show()
	(_hud.get_node("%CancelPlacementButton") as Control).show()
	_网格.设置当前页("命令 II")
	_网格.更新命令页()


func 设置命令提示(text: String) -> void:
	(_hud.get_node("%PlacementHint") as Label).text = text
	(_hud.get_node("%PlacementHint") as Control).show()


func 清除放置提示() -> void:
	(_hud.get_node("%PlacementHint") as Control).hide()
	(_hud.get_node("%CancelPlacementButton") as Control).hide()
	_网格.更新命令页()


func 请求卸载() -> void:
	if _selected_transport_id >= 0:
		_hud.transport_unload_requested.emit(_selected_transport_id)


func 请求放出驻军() -> void:
	if _selected_garrison_building_id >= 0:
		_hud.garrison_release_requested.emit(_selected_garrison_building_id)


func 请求城门(state: int) -> void:
	if _selected_gate_id >= 0:
		_hud.gate_state_requested.emit(_selected_gate_id, state)


func 请求重播() -> void:
	if _selected_farm_id >= 0:
		_hud.reseed_farm_requested.emit(_selected_farm_id)
