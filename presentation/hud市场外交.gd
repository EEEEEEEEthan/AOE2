extends RefCounted
## 市场与外交面板：市场买卖、进贡、外交关系表与进贡入口。
## 面板只在打开或选中市场时工作，数据全部由 GameBridge 提供。

const RESOURCE_WOOD := 0
const RESOURCE_FOOD := 1
const RESOURCE_GOLD := 2
const RESOURCE_STONE := 3
const RESOURCE_NAMES := {0: "木材", 1: "食物", 2: "金币", 3: "石料"}
const TRIBUTE_RESOURCES := [RESOURCE_WOOD, RESOURCE_FOOD, RESOURCE_GOLD, RESOURCE_STONE]
const MAX_TRADE_AMOUNT := 10000
const SHIFT_BATCH := 100
const DIPLOMACY_ALLY := 0
const DIPLOMACY_NEUTRAL := 1
const DIPLOMACY_ENEMY := 2
const DIPLOMACY_RELATION_VALUES := [DIPLOMACY_ALLY, DIPLOMACY_NEUTRAL, DIPLOMACY_ENEMY]
const DIPLOMACY_RELATION_NAMES := {0: "结盟", 1: "中立", 2: "敌对"}

var _hud
var _diplomacy_open = false
var _market_targets_signature = ""
var _diplomacy_relations_signature = ""
var _diplomacy_targets_signature = ""


func _init(hud) -> void:
	_hud = hud


func 初始化() -> void:
	for resource: int in TRIBUTE_RESOURCES:
		(_hud.get_node("%MarketResourceOption") as OptionButton).add_item(RESOURCE_NAMES[resource], resource)
		(_hud.get_node("%DiplomacyResourceOption") as OptionButton).add_item(RESOURCE_NAMES[resource], resource)
	(_hud.get_node("%DiplomacyTributeButton") as Button).pressed.connect(_on_diplomacy_tribute_pressed)
	(_hud.get_node("%DiplomacyTargetOption") as OptionButton).item_selected.connect(
		func(_index: int) -> void: _update_diplomacy_tribute_button())
	(_hud.get_node("%DiplomacyResourceOption") as OptionButton).item_selected.connect(
		func(_index: int) -> void: _update_diplomacy_tribute_button())
	(_hud.get_node("%DiplomacyTributeAmount") as SpinBox).value_changed.connect(
		func(_value: float) -> void: _update_diplomacy_tribute_button())
	for row in (_hud.get_node("%TradeRows") as Control).get_children():
		var resource = int(row.get_meta("market_resource", -1))
		row.get_child(3).pressed.connect(_on_market_buy_pressed.bind(resource))
		row.get_child(5).pressed.connect(_on_market_sell_pressed.bind(resource))
	(_hud.get_node("%MarketTributeButton") as Button).pressed.connect(_on_tribute_pressed)
	_translate_market_resources()


func _translate_market_resources() -> void:
	var names: Array = []
	for resource: int in TRIBUTE_RESOURCES:
		names.append(RESOURCE_NAMES[resource])
	if _hud._settings != null:
		_hud._settings.bind_option_items(_hud.get_node("%MarketResourceOption"), names)


func 更新市场(player: Dictionary, selection: Array, my_team: int) -> void:
	var market = _selected_market(selection, my_team)
	(_hud.get_node("%MarketPanel") as Control).visible = not _diplomacy_open and not market.is_empty()
	if _diplomacy_open or market.is_empty() or _hud._bridge == null:
		return
	_ensure_market_targets(my_team)
	for row in (_hud.get_node("%TradeRows") as Control).get_children():
		var resource = int(row.get_meta("market_resource", -1))
		var amount = int(row.get_child(2).value)
		row.get_child(1).text = tr("买价 %d 金/100") % _hud._bridge.MarketBuyRate(resource)
		row.get_child(4).text = tr("卖价 %d 金/100") % _hud._bridge.MarketSellRate(resource)
		var buy_button: Button = row.get_child(3)
		var sell_button: Button = row.get_child(5)
		buy_button.disabled = not _hud._bridge.CanMarketBuy(resource, amount)
		sell_button.disabled = not _hud._bridge.CanMarketSell(resource, amount)
		buy_button.tooltip_text = _market_trade_hint(resource, amount, true)
		sell_button.tooltip_text = _market_trade_hint(resource, amount, false)
	_update_tribute_button()


func _selected_market(selection: Array, my_team: int) -> Dictionary:
	if selection.size() != 1:
		return {}
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _hud._kind_building or int(entry["team"]) != my_team:
		return {}
	if int(entry.get("building_type", -1)) != _hud._building_market:
		return {}
	if int(entry.get("building_state", -1)) != _hud._state_complete:
		return {}
	return entry


func _ensure_market_targets(my_team: int) -> void:
	var teams: Array = []
	var names: Dictionary = {}
	for player: Dictionary in _hud._bridge.PlayerStates():
		var team = int(player["team"])
		if team != my_team:
			teams.append(team)
			names[team] = str(player.get("name", PlayerColors.name_of(team)))
	var signature = str(teams)
	if signature == _market_targets_signature:
		return
	_market_targets_signature = signature
	var target = _hud.get_node("%MarketTargetOption") as OptionButton
	target.clear()
	for team: int in teams:
		target.add_item(str(names.get(team, PlayerColors.name_of(team))), team)
	if target.item_count > 0:
		target.select(0)


func _update_tribute_button() -> void:
	var button: Button = _hud.get_node("%MarketTributeButton")
	var hint: Label = _hud.get_node("%MarketTributeHint")
	var target_option = _hud.get_node("%MarketTargetOption") as OptionButton
	if target_option.item_count == 0:
		button.disabled = true
		button.tooltip_text = tr("没有可进贡的玩家")
		hint.text = ""
		return
	var target_index: int = target_option.selected
	if target_index < 0:
		button.disabled = true
		button.tooltip_text = tr("请选择进贡目标")
		hint.text = ""
		return
	var target = int(target_option.get_item_id(target_index))
	var resource_option = _hud.get_node("%MarketResourceOption") as OptionButton
	var resource_index: int = resource_option.selected
	var resource = int(resource_option.get_item_id(resource_index))
	var amount = _trade_amount(_hud.get_node("%MarketTributeAmount"))
	var fee = int(_hud._bridge.TributeFeePercent())
	var received = amount * (100 - fee) / 100
	var target_name: String = target_option.get_item_text(target_index)
	hint.text = tr("%s：手续费 %d%%，实收 %d") % [tr(RESOURCE_NAMES[resource]), fee, received]
	button.disabled = not _hud._bridge.CanTribute(target, resource, amount)
	button.tooltip_text = tr("资源不足或目标无效") if button.disabled \
		else tr("向 %s 进贡 %d %s（手续费 %d%%，实收 %d）") % [
			target_name, amount, tr(RESOURCE_NAMES[resource]), fee, received,
		]


## 外交面板每帧仅在打开时刷新；关系行按签名变化重建，避免逐 tick 重排节点。
func 更新外交(_my_team: int) -> void:
	if not _diplomacy_open or _hud._bridge == null:
		return
	_refresh_diplomacy()


func 切换外交() -> void:
	_diplomacy_open = not _diplomacy_open
	(_hud.get_node("%DiplomacyPanel") as Control).visible = _diplomacy_open
	if _diplomacy_open:
		(_hud.get_node("%MarketPanel") as Control).hide()
		_diplomacy_relations_signature = ""
		_refresh_diplomacy()


func _refresh_diplomacy() -> void:
	if _hud._bridge == null:
		return
	var my_team = int(_hud._bridge.MyTeam)
	var players: Array = _hud._bridge.PlayerStates()
	var player_teams: Array = _hud._bridge.PlayerTeams()
	var player_relations: Array = _hud._bridge.PlayerRelations()
	var signature = _diplomacy_signature(players, player_teams, player_relations)
	if signature != _diplomacy_relations_signature:
		_diplomacy_relations_signature = signature
		_rebuild_diplomacy_relations(players, player_teams, my_team)
	_ensure_diplomacy_targets(players, my_team)
	_update_diplomacy_tribute_button()


func _diplomacy_signature(players: Array, player_teams: Array, player_relations: Array) -> String:
	var parts: PackedStringArray = []
	for player: Dictionary in players:
		parts.append("%d:%d:%d:%d:%s:%d" % [
			int(player.get("team", -1)),
			int(player.get("defeated", 0)),
			int(player.get("winner", 0)),
			int(player.get("age", 0)),
			str(player.get("name", "")),
			int(player.get("civ", -1)),
		])
	return "%s|%s|%s" % [str(player_teams), str(player_relations), ",".join(parts)]


func _rebuild_diplomacy_relations(players: Array, player_teams: Array, my_team: int) -> void:
	var grid: GridContainer = _hud.get_node("%DiplomacyRelations")
	for child in grid.get_children():
		child.free()
	for text: String in ["玩家", "文明", "队伍", "关系", "状态"]:
		grid.add_child(_diplomacy_cell(tr(text), HORIZONTAL_ALIGNMENT_CENTER, Color(0.85, 0.88, 0.95)))
	for player: Dictionary in players:
		var player_id = int(player.get("team", -1))
		var alliance = _alliance_of(player_teams, player_id)
		var 名称 = str(player.get("name", PlayerColors.name_of(player_id))) + (tr("（你）") if player_id == my_team else "")
		grid.add_child(_diplomacy_cell(名称, HORIZONTAL_ALIGNMENT_LEFT, PlayerColors.color_of(player_id)))
		grid.add_child(_diplomacy_cell(tr(str(player.get("civ_name", "通用"))), HORIZONTAL_ALIGNMENT_LEFT, Color(0.8, 0.83, 0.9)))
		var 队伍文本 = tr("中立") if alliance < 0 else tr("队伍 %d") % (alliance + 1)
		grid.add_child(_diplomacy_cell(队伍文本, HORIZONTAL_ALIGNMENT_RIGHT, Color(0.8, 0.83, 0.9)))
		if player_id == my_team:
			var relation = _diplomacy_relation(player_id, my_team)
			grid.add_child(_diplomacy_cell(str(relation["text"]), HORIZONTAL_ALIGNMENT_CENTER, relation["color"]))
		else:
			grid.add_child(_diplomacy_relation_option(player_id, my_team))
		grid.add_child(_diplomacy_cell(_玩家状态文本(player), HORIZONTAL_ALIGNMENT_RIGHT, Color(0.8, 0.83, 0.9)))


## 每名其他玩家一行关系下拉；改动即下发锁步指令，收到新快照后由签名变化重建。
func _diplomacy_relation_option(player_id: int, my_team: int) -> OptionButton:
	var option := OptionButton.new()
	option.custom_minimum_size = Vector2(96, 0)
	option.set_meta("player_id", player_id)
	for value: int in DIPLOMACY_RELATION_VALUES:
		option.add_item(tr(DIPLOMACY_RELATION_NAMES[value]), value)
	var current := int(_hud._bridge.PlayerRelation(my_team, player_id))
	for index in option.item_count:
		if int(option.get_item_id(index)) == current:
			option.select(index)
			break
	option.item_selected.connect(_on_diplomacy_relation_selected.bind(player_id, option))
	return option


func _on_diplomacy_relation_selected(index: int, player_id: int, option: OptionButton) -> void:
	_hud.diplomacy_relation_requested.emit(player_id, int(option.get_item_id(index)))


func _diplomacy_cell(text: String, alignment: int, color: Color) -> Label:
	var cell = Label.new()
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
		return {"text": tr("己方"), "value": -1, "color": Color(0.35, 0.86, 0.42)}
	var relation := int(_hud._bridge.PlayerRelation(my_team, player_id))
	match relation:
		DIPLOMACY_ALLY:
			return {"text": tr("盟友"), "value": relation, "color": Color(0.35, 0.72, 0.92)}
		DIPLOMACY_NEUTRAL:
			return {"text": tr("中立"), "value": relation, "color": Color(0.86, 0.8, 0.45)}
		DIPLOMACY_ENEMY:
			return {"text": tr("敌人"), "value": relation, "color": Color(0.93, 0.32, 0.26)}
	return {"text": tr("未知"), "value": relation, "color": Color(0.8, 0.83, 0.9)}


func _ensure_diplomacy_targets(players: Array, my_team: int) -> void:
	var teams: Array = []
	var names: Dictionary = {}
	for player: Dictionary in players:
		var team = int(player["team"])
		if team != my_team:
			teams.append(team)
			names[team] = str(player.get("name", PlayerColors.name_of(team)))
	var signature = str(teams)
	if signature == _diplomacy_targets_signature:
		return
	_diplomacy_targets_signature = signature
	var target = _hud.get_node("%DiplomacyTargetOption") as OptionButton
	target.clear()
	for team: int in teams:
		target.add_item(str(names.get(team, PlayerColors.name_of(team))), team)
	if target.item_count > 0:
		target.select(0)


func _update_diplomacy_tribute_button() -> void:
	var button: Button = _hud.get_node("%DiplomacyTributeButton")
	var hint: Label = _hud.get_node("%DiplomacyTributeHint")
	var target_option = _hud.get_node("%DiplomacyTargetOption") as OptionButton
	if _hud._bridge == null or target_option.item_count == 0:
		button.disabled = true
		button.tooltip_text = tr("没有可进贡的玩家")
		hint.text = ""
		return
	var target_index: int = target_option.selected
	if target_index < 0:
		button.disabled = true
		button.tooltip_text = tr("请选择进贡目标")
		hint.text = ""
		return
	var target = int(target_option.get_item_id(target_index))
	var resource_option = _hud.get_node("%DiplomacyResourceOption") as OptionButton
	var resource_index: int = resource_option.selected
	var resource = int(resource_option.get_item_id(resource_index))
	var amount = _trade_amount(_hud.get_node("%DiplomacyTributeAmount"))
	var fee = int(_hud._bridge.TributeFeePercent())
	var received = amount * (100 - fee) / 100
	var target_name: String = target_option.get_item_text(target_index)
	hint.text = tr("%s：手续费 %d%%，实收 %d") % [tr(RESOURCE_NAMES[resource]), fee, received]
	button.disabled = not _hud._bridge.CanTribute(target, resource, amount)
	button.tooltip_text = tr("资源不足或目标无效") if button.disabled \
		else tr("向 %s 进贡 %d %s（手续费 %d%%，实收 %d）") % [
			target_name, amount, tr(RESOURCE_NAMES[resource]), fee, received,
		]


func _on_diplomacy_tribute_pressed() -> void:
	var target_option = _hud.get_node("%DiplomacyTargetOption") as OptionButton
	var resource_option = _hud.get_node("%DiplomacyResourceOption") as OptionButton
	var target_index: int = target_option.selected
	var resource_index: int = resource_option.selected
	if target_index < 0 or resource_index < 0:
		return
	_hud.tribute_requested.emit(
		int(target_option.get_item_id(target_index)),
		int(resource_option.get_item_id(resource_index)),
		_trade_amount(_hud.get_node("%DiplomacyTributeAmount")))


func _market_trade_hint(resource: int, amount: int, buying: bool) -> String:
	var name: String = tr(RESOURCE_NAMES[resource])
	if not _hud._bridge.HasCompletedMarket:
		return tr("需要已完工市场")
	if buying:
		if not _hud._bridge.CanMarketBuy(resource, amount):
			return tr("金币不足")
		return tr("花费 %d 金买入 %d %s") % [
			_hud._bridge.MarketBuyRate(resource) * amount / 100, amount, name,
		]
	if not _hud._bridge.CanMarketSell(resource, amount):
		return tr("%s不足") % name
	return tr("卖出 %d %s 获得 %d 金") % [amount, name, _hud._bridge.MarketSellRate(resource) * amount / 100]


func _trade_amount(spin: SpinBox) -> int:
	var amount = int(spin.value)
	if Input.is_key_pressed(KEY_SHIFT):
		amount = mini(amount * SHIFT_BATCH, MAX_TRADE_AMOUNT)
	return maxi(amount, 1)


func _market_row(resource: int) -> Control:
	for row in (_hud.get_node("%TradeRows") as Control).get_children():
		if int(row.get_meta("market_resource", -1)) == resource:
			return row
	return null


func _on_market_buy_pressed(resource: int) -> void:
	var row = _market_row(resource)
	if row != null:
		_hud.market_buy_requested.emit(resource, _trade_amount(row.get_child(2)))


func _on_market_sell_pressed(resource: int) -> void:
	var row = _market_row(resource)
	if row != null:
		_hud.market_sell_requested.emit(resource, _trade_amount(row.get_child(2)))


func _on_tribute_pressed() -> void:
	var target_option = _hud.get_node("%MarketTargetOption") as OptionButton
	var resource_option = _hud.get_node("%MarketResourceOption") as OptionButton
	var target_index: int = target_option.selected
	var resource_index: int = resource_option.selected
	if target_index < 0 or resource_index < 0:
		return
	_hud.tribute_requested.emit(
		int(target_option.get_item_id(target_index)),
		int(resource_option.get_item_id(resource_index)),
		_trade_amount(_hud.get_node("%MarketTributeAmount")))


func _玩家状态文本(玩家: Dictionary) -> String:
	if int(玩家.get("winner", 0)) != 0:
		return tr("获胜")
	if int(玩家.get("defeated", 0)) != 0:
		return tr("已淘汰")
	return tr("存活")
