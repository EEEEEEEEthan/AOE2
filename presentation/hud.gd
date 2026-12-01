class_name GameHud
extends CanvasLayer

signal build_requested(building_type: int)
signal train_requested(unit_type: int)
signal production_cancel_requested(building_id: int, slot: int)
signal research_requested(tech_id: int)
signal age_up_requested(target_age: int)
signal stop_requested
signal attack_move_requested
signal patrol_requested
signal guard_requested
signal repair_requested
signal delete_requested
signal return_to_work_requested
signal placement_cancelled
signal idle_villager_requested
signal town_bell_toggled(enabled: bool)
signal formation_requested(formation: int)
signal market_buy_requested(resource: int, amount: int)
signal market_sell_requested(resource: int, amount: int)
signal tribute_requested(target: int, resource: int, amount: int)
signal transport_unload_requested(ship_id: int)

const AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]
const FORMATION_NAMES := ["线列", "楔形", "方阵", "散开", "侧翼"]
const GAME_SPEEDS := [0.5, 1.0, 1.5, 2.0]
const NOTICE_LIMIT := 5
const TOOLTIP_OFFSET := Vector2(16.0, 16.0)
const TOOLTIP_MARGIN := 8.0
const KIND_UNIT := 0
const KIND_VILLAGER := 1
const KIND_BUILDING := 8
const BUILDING_STATE_FOUNDATION := 0
const BUILDING_STATE_COMPLETE := 1
const VILLAGER_UNIT := -1
const TRANSPORT_SHIP_UNIT := -2
const SWORDSMAN_UNIT := 0
const SPEARMAN_UNIT := 1
const ARCHER_UNIT := 2
const KNIGHT_UNIT := 3
const BATTERING_RAM_UNIT := 20
const MANGONEL_UNIT := 21
const TOWN_CENTER := 1
const BARRACKS := 3
const MARKET := 6
const DOCK := 8
const KIND_TRANSPORT_SHIP := 11
const ARCHERY_RANGE := 15
const STABLE := 16
const SIEGE_WORKSHOP := 21
const RESOURCE_WOOD := 0
const RESOURCE_FOOD := 1
const RESOURCE_GOLD := 2
const RESOURCE_STONE := 3
const RESOURCE_NAMES := {0: "木材", 1: "食物", 2: "金币", 3: "石料"}
const TRIBUTE_RESOURCES := [RESOURCE_WOOD, RESOURCE_FOOD, RESOURCE_GOLD, RESOURCE_STONE]
const MAX_TRADE_AMOUNT := 10000
const SHIFT_BATCH := 100
const PROD_NONE := -1000000

var _building_costs: Dictionary = {}
var _building_ages: Dictionary = {}
var _unit_costs: Dictionary = {}
var _notice_serial := 0
var _town_bell_enabled := false
var _bridge: GameBridge
var _market_targets_signature := ""
var _selected_transport_id := -1
var _production_signature := ""
var _production_building_id := -1


func _ready() -> void:
	%SelectionBox.hide()
	%PlacementHint.hide()
	%NoticeLabel.text = ""
	%TooltipPanel.hide()
	%MarketPanel.hide()
	for resource: int in TRIBUTE_RESOURCES:
		%MarketResourceOption.add_item(RESOURCE_NAMES[resource], resource)
	for row in %TradeRows.get_children():
		var resource := int(row.get_meta("market_resource", -1))
		row.get_child(3).pressed.connect(_on_market_buy_pressed.bind(resource))
		row.get_child(5).pressed.connect(_on_market_sell_pressed.bind(resource))
	%MarketTributeButton.pressed.connect(_on_tribute_pressed)
	%ProductionCancelButton.pressed.connect(_on_production_cancel_pressed)
	_translate_market_resources()
	%ChatInput.placeholder_text = tr("输入消息…")
	var settings := get_node_or_null("/root/Settings") as SettingsStore
	if settings != null:
		settings.locale_changed.connect(_on_locale_changed)


func _on_locale_changed(_locale_code: String) -> void:
	%ChatInput.placeholder_text = tr("输入消息…")


func _translate_market_resources() -> void:
	var names: Array = []
	for resource: int in TRIBUTE_RESOURCES:
		names.append(RESOURCE_NAMES[resource])
	var settings := get_node_or_null("/root/Settings") as SettingsStore
	if settings != null:
		settings.bind_option_items(%MarketResourceOption, names)


func setup(bridge: GameBridge) -> void:
	_bridge = bridge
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


func refresh(player: Dictionary, selection: Array, my_team: int) -> void:
	_更新顶栏(player, _当前tick())
	_update_build_buttons(player)
	_update_train_buttons(player, selection, my_team)
	_update_research_buttons(player)
	_update_market(player, selection, my_team)
	_update_transport_unload(selection, my_team)
	_update_action_buttons(selection, my_team)
	_update_production_queue(selection, my_team)
	show_selection(selection)


## 顶栏：资源图标 + 数值、人口已用/上限、游戏时钟、分数与时代，随对局每 tick 刷新。
func _更新顶栏(player: Dictionary, tick: int) -> void:
	%木材数值.text = str(int(player.get("wood", 0)))
	%食物数值.text = str(int(player.get("food", 0)))
	%金币数值.text = str(int(player.get("gold", 0)))
	%石料数值.text = str(int(player.get("stone", 0)))
	%人口数值.text = "%d / %d" % [int(player.get("population_used", 0)), int(player.get("population_cap", 0))]
	%人口数值.tooltip_text = tr("已用人口 / 人口上限")
	%时钟数值.text = _格式化时间(tick)
	%时钟数值.tooltip_text = tr("游戏时间")
	%分数数值.text = str(int(player.get("score", 0)))
	%分数数值.tooltip_text = tr("军事 %d　经济 %d　科技 %d") % [
		int(player.get("score_military", 0)), int(player.get("score_economy", 0)), int(player.get("score_tech", 0)),
	]
	var age := int(player.get("age", 0))
	%时代标签.text = tr(AGE_NAMES[age]) if age >= 0 and age < AGE_NAMES.size() else tr("未知时代")


func _当前tick() -> int:
	return int(_bridge.ClientTick()) if _bridge != null else 0


## 与 load_game 的 _format_time 一致：30 tick = 1 秒，显示 m:ss。
func _格式化时间(tick: int) -> String:
	var seconds := int(tick / 30)
	return "%d:%02d" % [seconds / 60, seconds % 60]


func show_selection(selection: Array) -> void:
	if selection.is_empty():
		%SelectionTitle.text = tr("未选择单位")
		%SelectionDetail.text = tr("左键点选或拖拽框选己方单位") + "\n" + tr("右键下达移动、攻击或采集指令")
		return
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		%SelectionTitle.text = str(entry["name"])
		var lines: PackedStringArray = [tr("生命 %d / %d") % [entry["hp"], entry["max_hp"]]]
		if int(entry["kind"]) == KIND_BUILDING:
			lines.append(_building_state_text(entry))
		elif int(entry["kind"]) == KIND_TRANSPORT_SHIP:
			lines.append(_transport_crew_text(entry))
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


func _building_state_text(entry: Dictionary) -> String:
	var state: int = entry["building_state"]
	if state == BUILDING_STATE_FOUNDATION:
		return tr("建造进度 %d / %d") % [entry["building_progress"], maxi(1, int(entry["building_max_progress"]))]
	return tr("已完工")


func _update_build_buttons(player: Dictionary) -> void:
	var age: int = int(player["age"])
	for child in %BuildGrid.get_children():
		var button := child as Button
		var building_type: int = button.get_meta("building_type", -1)
		var age_ready := age >= int(_building_ages.get(building_type, 0))
		button.disabled = not age_ready or not _can_afford(_building_costs.get(building_type, {}), player)
		button.tooltip_text = _build_tooltip(building_type)


func _update_train_buttons(player: Dictionary, selection: Array, my_team: int) -> void:
	var building_type := -1
	var building_ready := false
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry["kind"]) == KIND_BUILDING and int(entry["team"]) == my_team:
			building_type = int(entry["building_type"])
			building_ready = int(entry["building_state"]) != BUILDING_STATE_FOUNDATION
	for child in %TrainRow.get_children():
		var button := child as Button
		var unit_type: int = button.get_meta("unit_type", -999)
		var allowed := building_ready and _train_allowed(building_type, unit_type)
		button.disabled = not allowed or not _can_afford(_unit_costs.get(unit_type, {}), player)


func _train_allowed(building_type: int, unit_type: int) -> bool:
	if unit_type == VILLAGER_UNIT:
		return building_type == TOWN_CENTER
	if unit_type == TRANSPORT_SHIP_UNIT:
		return building_type == DOCK
	match building_type:
		BARRACKS:
			return unit_type == SWORDSMAN_UNIT or unit_type == SPEARMAN_UNIT
		ARCHERY_RANGE:
			return unit_type == ARCHER_UNIT
		STABLE:
			return unit_type == KNIGHT_UNIT
		SIEGE_WORKSHOP:
			return unit_type == BATTERING_RAM_UNIT or unit_type == MANGONEL_UNIT
	return false


func _update_transport_unload(selection: Array, my_team: int) -> void:
	var button: Button = %UnloadButton
	_selected_transport_id = -1
	button.visible = false
	if selection.size() != 1:
		return
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != KIND_TRANSPORT_SHIP or int(entry["team"]) != my_team:
		return
	_selected_transport_id = int(entry["id"])
	button.visible = true
	button.text = tr("卸载 %d/%d") % [entry["transport_count"], entry["transport_capacity"]]
	button.disabled = not _bridge.CanTransportUnload(_selected_transport_id)


func _update_action_buttons(selection: Array, my_team: int) -> void:
	var has_combat := false
	var has_villager := false
	var has_unit := false
	for entry: Dictionary in selection:
		if int(entry["team"]) != my_team or int(entry["kind"]) == KIND_BUILDING:
			continue
		has_unit = true
		if int(entry["kind"]) == KIND_VILLAGER:
			has_villager = true
		elif int(entry["kind"]) == KIND_UNIT:
			has_combat = true
	%AttackMoveButton.visible = has_combat
	%PatrolButton.visible = has_combat
	%GuardButton.visible = has_combat
	%RepairButton.visible = has_villager
	%DeleteButton.visible = has_unit
	%ReturnWorkButton.visible = has_unit


## 生产队列区：只在选中单座己方建筑时出现，展示队首进度与排队项，并允许取消退款。
func _update_production_queue(selection: Array, my_team: int) -> void:
	var building_id := -1
	var entry: Dictionary = {}
	if selection.size() == 1:
		entry = selection[0]
		if int(entry["kind"]) == KIND_BUILDING and int(entry["team"]) == my_team:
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



func _update_research_buttons(player: Dictionary) -> void:
	var age: int = player["age"]
	var research: int = player["research"]
	for child in %AgeRow.get_children():
		var button := child as Button
		button.disabled = int(button.get_meta("target_age", -1)) != age + 1
	for child in %TechRow.get_children():
		var button := child as Button
		var tech_id: int = button.get_meta("tech_id", -1)
		button.disabled = ((research >> tech_id) & 1) == 1


func _update_market(player: Dictionary, selection: Array, my_team: int) -> void:
	var market := _selected_market(selection, my_team)
	%MarketPanel.visible = not market.is_empty()
	if market.is_empty() or _bridge == null:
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
	if int(entry["kind"]) != KIND_BUILDING or int(entry["team"]) != my_team:
		return {}
	if int(entry.get("building_type", -1)) != MARKET:
		return {}
	if int(entry.get("building_state", -1)) != BUILDING_STATE_COMPLETE:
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
	if %MarketTargetOption.item_count == 0:
		button.disabled = true
		button.tooltip_text = tr("没有可进贡的玩家")
		return
	var target_index: int = %MarketTargetOption.selected
	if target_index < 0:
		button.disabled = true
		button.tooltip_text = tr("请选择进贡目标")
		return
	var target := int(%MarketTargetOption.get_item_id(target_index))
	var resource_index: int = %MarketResourceOption.selected
	var resource := int(%MarketResourceOption.get_item_id(resource_index))
	var amount := _trade_amount(%MarketTributeAmount)
	button.disabled = not _bridge.CanTribute(target, resource, amount)
	button.tooltip_text = tr("资源不足或目标无效") if button.disabled \
		else tr("向玩家 %d 进贡 %d %s") % [target + 1, amount, tr(RESOURCE_NAMES[resource])]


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
	for child in %BuildGrid.get_children():
		var button := child as Button
		var building_type: int = button.get_meta("building_type", -1)
		button.tooltip_text = _build_tooltip(building_type)


## 建造按钮提示：造价 + 该建筑所需时代（黑暗时代不标注）。
func _build_tooltip(building_type: int) -> String:
	var parts: PackedStringArray = []
	var cost_text := _cost_text(_building_costs.get(building_type, {}))
	if not cost_text.is_empty():
		parts.append(cost_text)
	var required := int(_building_ages.get(building_type, 0))
	if required > 0 and required < AGE_NAMES.size():
		parts.append("需要%s" % AGE_NAMES[required])
	return "　".join(parts)


func _apply_unit_tooltips() -> void:
	for child in %TrainRow.get_children():
		var button := child as Button
		var unit_type: int = button.get_meta("unit_type", -999)
		button.tooltip_text = _cost_text(_unit_costs.get(unit_type, {}))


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


func set_command_hint(text: String) -> void:
	%PlacementHint.text = text
	%PlacementHint.show()


func clear_placement_hint() -> void:
	%PlacementHint.hide()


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
	if int(entry["kind"]) == KIND_BUILDING:
		lines.append(_building_state_text(entry))
	elif int(entry["kind"]) == KIND_TRANSPORT_SHIP:
		lines.append(_transport_crew_text(entry))
	return "\n".join(lines)


func _transport_crew_text(entry: Dictionary) -> String:
	return tr("乘员 %d / %d") % [entry["transport_count"], entry["transport_capacity"]]


func _on_chat_submitted(text: String) -> void:
	var trimmed := text.strip_edges()
	if trimmed.is_empty():
		return
	push_chat_line(tr("[你] %s") % trimmed)
	%ChatInput.text = ""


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


## 选项里的“默认游戏速度”决定新对局起始速度：同步下拉项与 time_scale。
## HUD 内手动切换仍即时生效，不回写设置，避免每局耦合。
func apply_default_speed(index: int) -> void:
	var clamped := clampi(index, 0, GAME_SPEEDS.size() - 1)
	%SpeedOption.select(clamped)
	Engine.time_scale = GAME_SPEEDS[clamped]


func _on_speed_selected(index: int) -> void:
	Engine.time_scale = GAME_SPEEDS[index]
	push_notification(tr("游戏速度：%s") % %SpeedOption.get_item_text(index))


func _on_menu_pressed() -> void:
	open_pause_menu()


func _on_diplomacy_pressed() -> void:
	_show_unavailable("外交功能开发中，敬请期待。")


func _on_objectives_pressed() -> void:
	_show_unavailable("目标与剧情功能开发中，敬请期待。")


func _on_idle_villager_pressed() -> void:
	idle_villager_requested.emit()


func _on_town_bell_pressed() -> void:
	_town_bell_enabled = not _town_bell_enabled
	%TownBellButton.text = tr("解除警钟") if _town_bell_enabled else tr("城镇警钟")
	town_bell_toggled.emit(_town_bell_enabled)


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
	train_requested.emit(unit_type)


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


func _on_delete_pressed() -> void:
	delete_requested.emit()


func _on_return_work_pressed() -> void:
	return_to_work_requested.emit()


func _on_unload_pressed() -> void:
	if _selected_transport_id >= 0:
		transport_unload_requested.emit(_selected_transport_id)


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
