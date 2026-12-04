class_name BattleController
extends Node

# 实体种类、建筑状态与建筑编号由 GameBridge 在 setup() 时注入，表现层不保留数值副本。
var _kind_unit := 0
var _kind_villager := 0
var _kind_resource_node := 0
var _kind_monk := 0
var _kind_relic := 0
var _kind_relic_slot := 0
var _kind_building := 0
var _kind_trade_cart := 0
var _kind_hunting_animal := 0
var _kind_transport_ship := 0
var _kind_trade_ship := 0
var _building_market := 0
var _building_dock := 0
var _building_monastery := 0
var _state_foundation := 0
var _state_complete := 0
var _unit_mangonel := 0
var _unit_trebuchet := 0
var _selectable_kinds: Array = []
var _targetable_kinds: Array = []
const CLICK_RADIUS := 28.0
const DRAG_THRESHOLD := 6.0
const DOUBLE_CLICK_MS := 350
const ACTION_NONE := 0
const ACTION_ATTACK_MOVE := 1
const ACTION_PATROL := 2
const ACTION_GUARD := 3
const ACTION_REPAIR := 4
const ACTION_ATTACK_GROUND := 5
const ACTION_HEAL := 6
const ACTION_CONVERT := 7
const ACTION_PICKUP_RELIC := 8
const ACTION_DEPOSIT_RELIC := 9
const 修饰_无 := 0
const 修饰_追加 := 1
const 修饰_剔除 := 2
const 光标_默认 := 0
const 光标_手型 := 1
const 光标_十字 := 2
const 光标_攻击 := 3
const 光标_采集 := 4
const 光标_修理 := 5
const 光标_治疗 := 6
const 光标_守卫 := 7
const 光标_建造 := 8
const 光标_招降 := 9
const 光标_圣物 := 10
const 光标_贸易 := 11
const 光标贴图路径 := {
	光标_攻击: "res://presentation/光标/攻击.svg",
	光标_采集: "res://presentation/光标/采集.svg",
	光标_修理: "res://presentation/光标/修理.svg",
	光标_治疗: "res://presentation/光标/治疗.svg",
	光标_守卫: "res://presentation/光标/守卫.svg",
	光标_建造: "res://presentation/光标/建造.svg",
	光标_招降: "res://presentation/光标/招降.svg",
	光标_圣物: "res://presentation/光标/圣物.svg",
	光标_贸易: "res://presentation/光标/贸易.svg",
}

var bridge: GameBridge
var world_view: WorldView
var camera: IsoCamera
var hud: GameHud
var minimap: Minimap
var overlay: UnitOverlay
var selection := SelectionModel.new()
var _settings: SettingsStore

var _实体 := 实体列.new()
var _player: Dictionary = {}
var _my_team := 0
var _dragging := false
var _drag_origin := Vector2.ZERO
var _last_click_id := -1
var _last_click_msec := 0
var _placing_type := -1
var _hover_cell := Vector2i(-1, -1)
var _group_last_press: Dictionary = {}
var _loaded_by_ship: Dictionary = {}
var _restore_selection: Array = []
var _idle_cursor := 0
var _idle_military_cursor := 0
var _定位游标: Dictionary = {}
var _pending_action := ACTION_NONE
var _pending_constructions: Array = []
var _delete_dialog: ConfirmationDialog
var _pending_delete_units: Array = []
var _pending_delete_buildings: Array = []
var _阵型 := 阵型.线列
var _当前光标 := 光标_默认
var _自定义光标已设置 := false
var _光标贴图缓存: Dictionary = {}
var _拾取索引 := 拾取索引.new()
var _拾取索引脏 := true
var _拾取版本 := 0
var _悬停缓存 := 悬停缓存.new()


func setup(value: GameBridge) -> void:
	bridge = value
	_kind_unit = bridge.KindUnit
	_kind_villager = bridge.KindVillager
	_kind_resource_node = bridge.KindResourceNode
	_kind_monk = bridge.KindMonk
	_kind_relic = bridge.KindRelic
	_kind_relic_slot = bridge.KindRelicSlot
	_kind_building = bridge.KindBuilding
	_kind_trade_cart = bridge.KindTradeCart
	_kind_hunting_animal = bridge.KindHuntingAnimal
	_kind_transport_ship = bridge.KindTransportShip
	_kind_trade_ship = bridge.KindTradeShip
	_building_market = bridge.BuildingTypeMarket
	_building_dock = bridge.BuildingTypeDock
	_building_monastery = bridge.BuildingTypeMonastery
	_state_foundation = bridge.BuildingStateFoundation
	_state_complete = bridge.BuildingStateComplete
	_unit_mangonel = bridge.UnitTypeMangonel
	_unit_trebuchet = bridge.UnitTypeTrebuchet
	_selectable_kinds = [
		_kind_unit, _kind_villager, _kind_monk, _kind_building,
		_kind_trade_cart, _kind_trade_ship, _kind_transport_ship]
	_targetable_kinds = [
		_kind_unit, _kind_villager, _kind_resource_node, _kind_monk, _kind_building,
		_kind_trade_cart, _kind_trade_ship, _kind_hunting_animal, _kind_transport_ship,
		_kind_relic, _kind_relic_slot]
	_settings = get_node_or_null("/root/Settings") as SettingsStore
	world_view = %WorldView
	camera = %Camera3D
	hud = %Hud
	minimap = %Minimap
	overlay = %UnitOverlay
	overlay.configure(camera, world_view, bridge)
	_my_team = bridge.MyTeam
	_实体.设置桥接(bridge)
	hud.setup(bridge)
	hud.build_requested.connect(_start_placement)
	hud.train_requested.connect(_train_unit)
	hud.production_cancel_requested.connect(_cancel_training)
	hud.research_requested.connect(_research_tech)
	hud.age_up_requested.connect(_age_up)
	hud.stop_requested.connect(_stop_units)
	hud.attack_move_requested.connect(_begin_attack_move)
	hud.patrol_requested.connect(_begin_patrol)
	hud.guard_requested.connect(_begin_guard)
	hud.repair_requested.connect(_begin_repair)
	hud.attack_ground_requested.connect(_begin_attack_ground)
	hud.heal_requested.connect(_begin_heal)
	hud.convert_requested.connect(_begin_convert)
	hud.pickup_relic_requested.connect(_begin_pickup_relic)
	hud.deposit_relic_requested.connect(_begin_deposit_relic)
	hud.delete_requested.connect(_delete_selection)
	hud.return_to_work_requested.connect(_return_to_work)
	hud.placement_cancelled.connect(_cancel_placement)
	hud.market_buy_requested.connect(_market_buy)
	hud.market_sell_requested.connect(_market_sell)
	hud.tribute_requested.connect(_tribute)
	hud.diplomacy_relation_requested.connect(_set_diplomacy_relation)
	hud.transport_unload_requested.connect(_unload_transport)
	hud.idle_villager_requested.connect(_select_next_idle_villager)
	hud.town_bell_toggled.connect(_toggle_town_bell)
	hud.auto_reseed_toggled.connect(_set_auto_reseed)
	hud.garrison_release_requested.connect(_release_garrison)
	hud.gate_state_requested.connect(_set_gate_state)
	hud.formation_requested.connect(_应用阵型)
	hud.chat_submitted.connect(_发送聊天)
	hud.map_signal_requested.connect(_发送地图信号)
	minimap.setup(camera, bridge)
	var map_width: int = bridge.TerrainWidth
	var map_height: int = bridge.TerrainHeight
	if map_width <= 0 or map_height <= 0:
		map_width = bridge.GridWidth
		map_height = bridge.GridHeight
	minimap.set_map_size(map_width, map_height)
	minimap.set_terrain(bridge.TerrainTypes())
	minimap.jump_requested.connect(_jump_to)
	minimap.order_requested.connect(_小地图下达指令)
	_绑定小地图按钮()
	refresh()
	_focus_on_start()


func refresh() -> void:
	var batch: Dictionary = bridge.SnapshotBatch()
	if batch.is_empty():
		return
	_实体.设置批次(batch)
	_拾取索引脏 = true
	_拾取版本 += 1
	selection.剔除不存在的(_实体.有编号)
	_restore_pending_selection()
	world_view.set_selection(selection.ids)
	_player = _find_player()
	hud.refresh(_player, _selected_entries(), _my_team)
	minimap.update_snapshot(batch, bridge.VisionStates(), _my_team)
	overlay.update(_实体, selection.ids, selection.group_assignments(), _my_team)
	_resolve_pending_constructions()


func _resolve_pending_constructions() -> void:
	if _pending_constructions.is_empty():
		return
	var now := Time.get_ticks_msec()
	var remaining: Array = []
	var claimed: Dictionary = {}
	for pending in _pending_constructions:
		if now > int(pending["deadline"]):
			continue
		var entry := _find_pending_foundation(pending)
		if entry.is_empty():
			remaining.append(pending)
			continue
		var villagers: Array = []
		for id in pending["villagers"]:
			if not claimed.has(id):
				villagers.append(id)
		if villagers.is_empty():
			var cell: Vector2i = pending["cell"]
			var nearest := bridge.NearestAvailableVillager(cell.x, cell.y)
			if nearest >= 0 and not claimed.has(nearest):
				villagers.append(nearest)
		if villagers.is_empty():
			remaining.append(pending)
			continue
		for id in villagers:
			claimed[id] = true
		bridge.ConstructUnits(PackedInt64Array(villagers), int(entry["id"]))
		hud.set_notice("村民前往施工")
	_pending_constructions = remaining


func _find_pending_foundation(pending: Dictionary) -> Dictionary:
	var cell: Vector2i = pending["cell"]
	var building_type: int = pending["building_type"]
	for 下标 in _实体.数量():
		if _实体.类别(下标) != _kind_building or _实体.阵营(下标) != _my_team:
			continue
		if _实体.建筑类型(下标) != building_type:
			continue
		if _实体.建筑状态(下标) != _state_foundation:
			continue
		if int(_实体.横坐标(下标)) != cell.x or int(_实体.纵坐标(下标)) != cell.y:
			continue
		return _实体.条目(下标)
	return {}


func _focus_on_start() -> void:
	var total := Vector3.ZERO
	var count := 0
	for 下标 in _实体.数量():
		if not (_实体.类别(下标) in _selectable_kinds) or _实体.阵营(下标) != _my_team:
			continue
		total += Vector3(_实体.横坐标(下标), 0.0, _实体.纵坐标(下标))
		count += 1
	if count == 0:
		return
	var center := total / float(count)
	camera.focus = Vector3(center.x, 0.0, center.z)
	camera.refresh_view()


func _find_player() -> Dictionary:
	for player: Dictionary in bridge.PlayerStates():
		if int(player["team"]) == _my_team:
			return player
	return {}


func _selected_entries() -> Array:
	var result: Array = []
	for id in selection.ids:
		var 下标 := _实体.编号下标(id)
		if 下标 >= 0:
			result.append(_实体.条目(下标))
	return result


func _类别(实体编号: int) -> int:
	var 下标 := _实体.编号下标(实体编号)
	return _实体.类别(下标) if 下标 >= 0 else -1


func _阵营(实体编号: int) -> int:
	var 下标 := _实体.编号下标(实体编号)
	return _实体.阵营(下标) if 下标 >= 0 else -1


func _兵种(实体编号: int) -> int:
	var 下标 := _实体.编号下标(实体编号)
	return _实体.兵种(下标) if 下标 >= 0 else -1


func _建筑类型(实体编号: int) -> int:
	var 下标 := _实体.编号下标(实体编号)
	return _实体.建筑类型(下标) if 下标 >= 0 else -1


func _坐标(实体编号: int) -> Vector2:
	var 下标 := _实体.编号下标(实体编号)
	if 下标 < 0:
		return Vector2.ZERO
	return Vector2(_实体.横坐标(下标), _实体.纵坐标(下标))


func _process(_delta: float) -> void:
	if bridge == null:
		return
	_同步社交消息()
	var mouse_position := get_viewport().get_mouse_position()
	if _placing_type >= 0:
		_悬停缓存.失效()
		hud.hide_unit_tooltip()
		_hover_cell = _cell_at(mouse_position)
		world_view.show_placement(
			_placing_type, _hover_cell.x, _hover_cell.y,
			bridge.CanPlaceBuilding(_placing_type, _hover_cell.x, _hover_cell.y))
		_应用光标(光标_十字)
		return
	if get_viewport().gui_get_hovered_control() != null:
		_悬停缓存.失效()
		hud.hide_unit_tooltip()
		_应用光标(光标_默认)
		return
	if _悬停缓存.命中(mouse_position, camera.global_transform, camera.size,
			selection.版本, _pending_action, _拾取版本):
		return
	_悬停缓存.记录(mouse_position, camera.global_transform, camera.size,
		selection.版本, _pending_action, _拾取版本)
	var hovered := _pick(mouse_position, false)
	if _pending_action != ACTION_NONE:
		hud.hide_unit_tooltip()
	else:
		if hovered.is_empty() or not _is_selectable(hovered):
			hud.hide_unit_tooltip()
		else:
			hud.show_unit_tooltip(hovered, mouse_position)
	_应用光标(计算光标(_selected_entries(), hovered, _光标上下文(hovered)))


## 纯判定：根据当前选择、悬停目标与放置/待命上下文计算光标样式。
## 判定优先级对齐右键指令与待命动作，保证「指针预判的动作」就是点击后真正执行的动作。
static func 计算光标(选择条目: Array, 悬停条目: Dictionary, 上下文: Dictionary) -> int:
	if bool(上下文.get("放置中", false)):
		return 光标_十字
	var 待命动作 := int(上下文.get("待命动作", ACTION_NONE))
	if 待命动作 != ACTION_NONE:
		return _待命光标(悬停条目, 待命动作, 上下文)
	if 悬停条目.is_empty():
		return 光标_默认
	var 本方队伍 := int(上下文.get("本方队伍", -1))
	var 村民种类 := int(上下文.get("村民种类", -999))
	var 僧侣种类 := int(上下文.get("僧侣种类", -999))
	var 士兵种类 := int(上下文.get("士兵种类", -999))
	var 建筑种类 := int(上下文.get("建筑种类", -999))
	var 资源种类 := int(上下文.get("资源种类", -999))
	var 猎动物种类 := int(上下文.get("猎动物种类", -999))
	var 运输船种类 := int(上下文.get("运输船种类", -999))
	var 贸易种类: Array = 上下文.get("贸易种类", [])
	var 地基状态 := int(上下文.get("地基状态", -999))
	var 完工状态 := int(上下文.get("完工状态", -998))
	var 有村民 := false
	var 有僧侣 := false
	var 有军事 := false
	var 指挥数 := 0
	var 贸易数 := 0
	for 条目: Dictionary in 选择条目:
		if int(条目.get("team", -1)) != 本方队伍:
			continue
		var 类别 := int(条目.get("kind", -1))
		if 类别 != 建筑种类:
			指挥数 += 1
		else:
			continue
		if 贸易种类.has(类别):
			贸易数 += 1
		if 类别 == 村民种类:
			有村民 = true
		elif 类别 == 僧侣种类:
			有僧侣 = true
		elif 类别 == 士兵种类:
			有军事 = true
	var 有指挥 := 指挥数 > 0
	var 全贸易 := 指挥数 > 0 and 贸易数 == 指挥数
	var 悬停类别 := int(悬停条目.get("kind", -1))
	var 同队 := int(悬停条目.get("team", -1)) == 本方队伍
	if 同队 and 悬停类别 == 建筑种类 and int(悬停条目.get("building_state", -1)) == 地基状态 and 有村民:
		return 光标_建造
	if 悬停类别 == 资源种类 and 有村民:
		return 光标_采集
	if 悬停类别 == 猎动物种类 and 有村民:
		return 光标_采集
	if 全贸易 and _是贸易点(悬停条目, 建筑种类, 完工状态, 上下文.get("贸易建筑", [])):
		return 光标_贸易
	if not 同队 and 有指挥:
		return 光标_攻击
	if 同队 and 悬停类别 == 建筑种类 and int(悬停条目.get("garrison_capacity", 0)) > 0 and 有指挥:
		return 光标_手型
	if 同队 and 悬停类别 == 运输船种类 and 有指挥:
		return 光标_手型
	if 同队 and 有村民 and bool(上下文.get("可修理", false)):
		return 光标_修理
	if 同队 and 有僧侣 and bool(上下文.get("可治疗", false)):
		return 光标_治疗
	if 同队 and 有军事:
		return 光标_守卫
	if 同队:
		return 光标_手型
	return 光标_默认


static func _待命光标(悬停条目: Dictionary, 待命动作: int, 上下文: Dictionary) -> int:
	if 悬停条目.is_empty():
		return 光标_十字
	match 待命动作:
		ACTION_GUARD:
			return 光标_守卫
		ACTION_REPAIR:
			return 光标_修理 if bool(上下文.get("可修理", false)) else 光标_十字
		ACTION_HEAL:
			return 光标_治疗 if bool(上下文.get("可治疗", false)) else 光标_十字
		ACTION_CONVERT:
			return 光标_招降 if bool(上下文.get("可招降", false)) else 光标_十字
		ACTION_PICKUP_RELIC:
			var 圣物种类 := int(上下文.get("圣物种类", -999))
			return 光标_圣物 if int(悬停条目.get("kind", -1)) == 圣物种类 else 光标_十字
		ACTION_DEPOSIT_RELIC:
			return 光标_圣物 if bool(上下文.get("可存放圣物", false)) else 光标_十字
	return 光标_十字


static func _是贸易点(悬停条目: Dictionary, 建筑种类: int, 完工状态: int, 贸易建筑: Array) -> bool:
	if int(悬停条目.get("kind", -1)) != 建筑种类:
		return false
	if int(悬停条目.get("building_state", -1)) != 完工状态:
		return false
	return 贸易建筑.has(int(悬停条目.get("building_type", -1)))


func _光标上下文(悬停条目: Dictionary) -> Dictionary:
	return {
		"本方队伍": _my_team,
		"村民种类": _kind_villager,
		"僧侣种类": _kind_monk,
		"士兵种类": _kind_unit,
		"建筑种类": _kind_building,
		"资源种类": _kind_resource_node,
		"猎动物种类": _kind_hunting_animal,
		"运输船种类": _kind_transport_ship,
		"贸易种类": [_kind_trade_cart, _kind_trade_ship],
		"圣物种类": _kind_relic,
		"地基状态": _state_foundation,
		"完工状态": _state_complete,
		"贸易建筑": [_building_market, _building_dock],
		"待命动作": _pending_action,
		"放置中": _placing_type >= 0,
		"可修理": _can_repair_target(悬停条目),
		"可治疗": _can_heal_target(悬停条目),
		"可招降": _can_convert_target(悬停条目),
		"可存放圣物": _is_deposit_target(悬停条目),
	}


## 只切换光标样式，相同光标不重复调用底层接口；无自定义贴图时回退内置十字。
func _应用光标(光标: int) -> void:
	if 光标 == _当前光标:
		return
	_当前光标 = 光标
	if 光标 == 光标_默认:
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_ARROW)
		return
	if 光标 == 光标_手型:
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_POINTING_HAND)
		return
	if 光标 == 光标_十字:
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_CROSS)
		return
	var 贴图 := _光标贴图(光标)
	if 贴图 == null or DisplayServer.get_name() == "headless":
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_CROSS)
		return
	Input.set_custom_mouse_cursor(贴图, Input.CURSOR_ARROW, Vector2(16, 16))
	Input.set_default_cursor_shape(Input.CURSOR_ARROW)
	_自定义光标已设置 = true


func _清除自定义光标() -> void:
	if not _自定义光标已设置:
		return
	if DisplayServer.get_name() != "headless":
		Input.set_custom_mouse_cursor(null, Input.CURSOR_ARROW, Vector2.ZERO)
	_自定义光标已设置 = false


func _光标贴图(光标: int) -> Texture2D:
	if _光标贴图缓存.has(光标):
		return _光标贴图缓存[光标] as Texture2D
	var 路径: String = str(光标贴图路径.get(光标, ""))
	var 贴图: Texture2D = null
	if not 路径.is_empty() and ResourceLoader.exists(路径):
		贴图 = load(路径) as Texture2D
	_光标贴图缓存[光标] = 贴图
	return 贴图


func _unhandled_input(event: InputEvent) -> void:
	if bridge == null:
		return
	if event is InputEventMouseMotion:
		_on_mouse_motion(event as InputEventMouseMotion)
	elif event is InputEventMouseButton:
		_on_mouse_button(event as InputEventMouseButton)
	elif event is InputEventKey:
		_on_key(event as InputEventKey)


func _on_mouse_motion(event: InputEventMouseMotion) -> void:
	if not _dragging:
		return
	var rect := _drag_rect(event.position)
	if rect.size.length() >= DRAG_THRESHOLD:
		hud.set_selection_box(rect)


func _on_mouse_button(event: InputEventMouseButton) -> void:
	if not event.pressed:
		if event.button_index == MOUSE_BUTTON_LEFT and _dragging:
			_finish_drag(event.position, event.shift_pressed, event.ctrl_pressed)
		return
	if event.button_index == MOUSE_BUTTON_LEFT:
		if _pending_action != ACTION_NONE:
			_confirm_pending_action(event.position)
			get_viewport().set_input_as_handled()
			return
		if _placing_type >= 0:
			_confirm_placement()
			get_viewport().set_input_as_handled()
			return
		_dragging = true
		_drag_origin = event.position
	elif event.button_index == MOUSE_BUTTON_RIGHT:
		if _pending_action != ACTION_NONE:
			_cancel_pending_action()
			get_viewport().set_input_as_handled()
			return
		if _placing_type >= 0:
			_cancel_placement()
			get_viewport().set_input_as_handled()
			return
		_issue_order(event.position)


func _on_key(event: InputEventKey) -> void:
	if not event.pressed or event.echo:
		return
	if _handle_command_hotkey(event):
		return
	var key := event.keycode
	if key == KEY_ESCAPE:
		if _pending_action != ACTION_NONE:
			_cancel_pending_action()
		elif _placing_type >= 0:
			_cancel_placement()
		else:
			hud.open_pause_menu()
		get_viewport().set_input_as_handled()
		return
	# 物理 Delete 键与「删除」按钮走同一入口：建筑同样弹二次确认。
	if key == KEY_DELETE:
		_delete_selection()
		get_viewport().set_input_as_handled()
		return
	if key < KEY_0 or key > KEY_9:
		return
	var number := key - KEY_0
	if event.ctrl_pressed:
		selection.assign_group(number, selection.ids)
		hud.set_notice("编队 %d 已设置（%d 个单位）" % [number, selection.ids.size()])
	else:
		_recall_group(number)
	get_viewport().set_input_as_handled()


## 命令热键直接激活对应按钮：与鼠标点击共用信号与 disabled / 可见性校验，不绕过上下文。
func _handle_command_hotkey(event: InputEventKey) -> bool:
	if _settings == null or hud == null:
		return false
	for definition: Dictionary in _settings.command_action_definitions():
		var action: String = definition["action"]
		if not InputMap.has_action(action):
			continue
		if not event.is_action_pressed(action, false, true):
			continue
		if hud.activate_hotkey(action):
			get_viewport().set_input_as_handled()
			return true
	return false


func _recall_group(number: int) -> void:
	var group := selection.group_ids(number)
	if group.is_empty():
		return
	selection.set_ids(group)
	world_view.set_selection(selection.ids)
	_push_hud()
	var now := Time.get_ticks_msec()
	var center := _selection_center()
	if int(_group_last_press.get(number, 0)) + DOUBLE_CLICK_MS > now:
		_jump_to(Vector2(center.x, center.y))
	_group_last_press[number] = now


func _selection_center() -> Vector3:
	var total := Vector3.ZERO
	var count := 0
	for id in selection.ids:
		var 下标 := _实体.编号下标(id)
		if 下标 < 0:
			continue
		total += Vector3(_实体.横坐标(下标), 0.0, _实体.纵坐标(下标))
		count += 1
	if count == 0:
		return Vector3(camera.focus.x, 0.0, camera.focus.z)
	return total / float(count)


func _finish_drag(end_position: Vector2, shift: bool, ctrl: bool) -> void:
	_dragging = false
	hud.hide_selection_box()
	var rect := _drag_rect(end_position)
	if rect.size.length() < DRAG_THRESHOLD:
		_click_select(end_position, shift, ctrl)
	else:
		_box_select(rect, shift, ctrl)


func _drag_rect(end_position: Vector2) -> Rect2:
	return Rect2(_drag_origin, end_position - _drag_origin).abs()


static func 点击后选择(当前选择: Array, 命中: int, 修饰: int) -> Array:
	var 结果: Array = 当前选择.duplicate()
	if 修饰 == 修饰_剔除:
		结果.erase(命中)
	elif 修饰 == 修饰_追加:
		if not 结果.has(命中):
			结果.append(命中)
	else:
		结果 = [命中]
	return 结果


static func 框选后选择(当前选择: Array, 框内: Array, 修饰: int) -> Array:
	var 结果: Array = []
	if 修饰 == 修饰_剔除:
		结果 = 当前选择.duplicate()
		for id in 框内:
			结果.erase(int(id))
		return 结果
	结果 = 当前选择.duplicate() if 修饰 == 修饰_追加 else []
	for id in 框内:
		id = int(id)
		if not 结果.has(id):
			结果.append(id)
	return 结果


func _click_select(position: Vector2, shift: bool, ctrl: bool) -> void:
	var 修饰 := 修饰_剔除 if ctrl else (修饰_追加 if shift else 修饰_无)
	# 敌方/中立实体也允许进入「只读」选择集；框选与双击同类仍只对本方生效。
	var hit := _pick(position, false)
	if hit.is_empty() or not _is_selectable(hit):
		if 修饰 != 修饰_无:
			return
		selection.clear()
		world_view.set_selection(selection.ids)
		_push_hud()
		return
	var id: int = hit["id"]
	var now := Time.get_ticks_msec()
	# 双击同类只在本方实体间生效，避免双击敌方时错选我方同类型单位。
	var 双击 := int(hit["team"]) == _my_team and id == _last_click_id \
			and now - _last_click_msec <= DOUBLE_CLICK_MS
	_last_click_id = id
	_last_click_msec = now
	if 双击 and 修饰 == 修饰_追加:
		_select_same_type(hit, true)
	elif 双击 and 修饰 == 修饰_无:
		_select_same_type(hit, false)
	else:
		selection.set_ids(点击后选择(selection.ids, id, 修饰))
	world_view.set_selection(selection.ids)
	_push_hud()


func _box_select(rect: Rect2, shift: bool, ctrl: bool) -> void:
	var ids: Array = []
	for 下标 in _实体.数量():
		if not (_实体.类别(下标) in _selectable_kinds) or _实体.阵营(下标) != _my_team:
			continue
		if rect.has_point(_实体屏幕位置(下标)):
			ids.append(_实体.编号(下标))
	var 修饰 := 修饰_剔除 if ctrl else (修饰_追加 if shift else 修饰_无)
	selection.set_ids(框选后选择(selection.ids, ids, 修饰))
	world_view.set_selection(selection.ids)
	_push_hud()


func _select_same_type(entry: Dictionary, 追加: bool) -> void:
	var ids: Array = []
	var viewport_rect := get_viewport().get_visible_rect()
	var 点击类别 := int(entry["kind"])
	for 下标 in _实体.数量():
		if not (_实体.类别(下标) in _selectable_kinds) or _实体.阵营(下标) != _my_team:
			continue
		if _实体.类别(下标) != 点击类别:
			continue
		if 点击类别 != _kind_building and _实体.兵种(下标) != int(entry["unit_type"]):
			continue
		if 点击类别 == _kind_building and _实体.建筑类型(下标) != int(entry["building_type"]):
			continue
		if viewport_rect.has_point(_实体屏幕位置(下标)):
			ids.append(_实体.编号(下标))
	if 追加:
		selection.set_ids(框选后选择(selection.ids, ids, 修饰_追加))
	else:
		selection.set_ids(ids)
	world_view.set_selection(selection.ids)
	_push_hud()


func _issue_order(position: Vector2) -> void:
	_下达指令(_cell_at(position), _pick(position, false))


## 小地图右键：把点击格当作世界指令目标，语义与世界视图右键一致。
## 放置/待定动作时与主视图右键一样先取消，不误下指令。
func _小地图下达指令(world_position: Vector2) -> void:
	if _pending_action != ACTION_NONE:
		_cancel_pending_action()
		return
	if _placing_type >= 0:
		_cancel_placement()
		return
	var cell := Vector2i(
		clampi(floori(world_position.x), 0, maxi(0, _地图宽() - 1)),
		clampi(floori(world_position.y), 0, maxi(0, _地图高() - 1)))
	_下达指令(cell, _拾取格目标(cell))


func _地图宽() -> int:
	return bridge.TerrainWidth if bridge.TerrainWidth > 0 else bridge.GridWidth


func _地图高() -> int:
	return bridge.TerrainHeight if bridge.TerrainHeight > 0 else bridge.GridHeight


## 世界格拾取：建筑按占地范围判定，其余按中心距离，取离点击格最近的目标。
func _拾取格目标(cell: Vector2i) -> Dictionary:
	var 中心 := Vector2(cell.x + 0.5, cell.y + 0.5)
	var 最佳 := -1
	var 最佳距离 := 1.5
	for 下标 in _候选下标(中心.x, 中心.y, 1.5):
		var 距离 := _到格距离(下标, 中心)
		if 距离 <= 最佳距离:
			最佳距离 = 距离
			最佳 = 下标
	if 最佳 < 0:
		return {}
	return _实体.条目(最佳)


func _到格距离(下标: int, 中心: Vector2) -> float:
	if _实体.类别(下标) == _kind_building:
		var 最小 := Vector2(_实体.横坐标(下标) - 0.5, _实体.纵坐标(下标) - 0.5)
		var 最大 := 最小 + Vector2(
			float(maxi(1, _实体.占地宽(下标))), float(maxi(1, _实体.占地高(下标))))
		var 最近 := Vector2(
			clampf(中心.x, 最小.x, 最大.x), clampf(中心.y, 最小.y, 最大.y))
		return 中心.distance_to(最近)
	return 中心.distance_to(Vector2(_实体.横坐标(下标), _实体.纵坐标(下标)))


func _下达指令(cell: Vector2i, target: Dictionary) -> void:
	if selection.ids.is_empty():
		return
	var selected_building := _single_selected_building()
	if not selected_building.is_empty():
		_set_rally(selected_building, cell, target)
		return
	var unit_ids := _selected_unit_ids()
	if unit_ids.is_empty():
		return
	if not target.is_empty() and _is_foundation_target(target):
		_issue_construct(
			unit_ids, int(target["id"]), Vector2i(int(target["x"]), int(target["y"])))
		return
	if not target.is_empty():
		var kind: int = target["kind"]
		if kind == _kind_resource_node:
			var villagers: Array = []
			for id in unit_ids:
				if _类别(id) == _kind_villager:
					villagers.append(id)
			if not villagers.is_empty():
				bridge.GatherUnits(villagers, int(target["id"]))
				_flash(cell, Color(1.0, 0.85, 0.3))
				hud.set_notice("村民前往采集")
			_move_ids(_without_ids(unit_ids, villagers), cell)
			return
		if kind == _kind_hunting_animal:
			var drivers: Array = []
			for id in unit_ids:
				if _类别(id) == _kind_villager:
					drivers.append(id)
			if not drivers.is_empty():
				# 目的地留空交由模拟层选最近城镇中心：羊鹿被赶回并自动采集，野猪被激怒后追来。
				bridge.DriveUnits(drivers, int(target["id"]), -1, -1)
				_flash(cell, Color(0.95, 0.8, 0.45))
				hud.set_notice("村民前往驱赶动物")
				return
		if _is_trade_stop(target) and _all_trade_units(unit_ids):
			for id in unit_ids:
				bridge.TradeRouteToTarget(int(id), int(target["id"]))
			_flash(cell, Color(1.0, 0.9, 0.4))
			hud.set_notice("已下达贸易路线，商队将在本队码头/市场与目标之间往返产金")
			return
		if int(target["team"]) != _my_team:
			bridge.AttackUnits(unit_ids, int(target["id"]))
			_flash(cell, Color(1.0, 0.35, 0.3))
			hud.set_notice("已下达攻击指令")
			return
		if kind == _kind_building and int(target["garrison_capacity"]) > 0:
			if _garrison_into_building(unit_ids, int(target["id"]), cell):
				return
		if kind == _kind_transport_ship and _load_onto_transport(unit_ids, int(target["id"]), cell):
			return
	_move_ids(unit_ids, cell)


func _garrison_into_building(unit_ids: Array, building_id: int, cell: Vector2i) -> bool:
	var garrisoners: Array = []
	for id in unit_ids:
		if _类别(id) == _kind_transport_ship:
			continue
		if bridge.CanGarrisonUnit(int(id), building_id):
			garrisoners.append(id)
	if garrisoners.is_empty():
		hud.set_notice("无法驻军：建筑已满或单位不可驻军")
		return true
	bridge.GarrisonUnits(PackedInt64Array(garrisoners), building_id)
	_flash(cell, Color(0.85, 0.75, 0.35))
	hud.set_notice("已下达驻军指令")
	return true


func _release_garrison(building_id: int) -> void:
	bridge.UngarrisonBuilding(building_id)
	hud.set_notice("已下达放出驻军指令")


## 城门三态走已有 IssueToggleGate 链路：0 关 / 1 开 / 2 锁，按钮高亮由下次快照刷新。
func _set_gate_state(gate_id: int, state: int) -> void:
	var 名称 := ["关闭", "开启", "上锁"]
	if state < 0 or state >= 名称.size():
		return
	bridge.SetGateState(PackedInt64Array([gate_id]), state)
	hud.set_notice("已下达城门%s指令" % 名称[state])


func _load_onto_transport(unit_ids: Array, ship_id: int, cell: Vector2i) -> bool:
	var loaders: Array = []
	for id in unit_ids:
		if _类别(id) == _kind_transport_ship:
			continue
		if bridge.CanTransportLoad(int(id), ship_id):
			loaders.append(id)
	if loaders.is_empty():
		hud.set_notice("无法登船：需靠岸或临码头，且船上有空位")
		return true
	bridge.LoadTransport(PackedInt64Array(loaders), ship_id)
	var tracked: Array = _loaded_by_ship.get(ship_id, [])
	for id in loaders:
		if not tracked.has(id):
			tracked.append(id)
	_loaded_by_ship[ship_id] = tracked
	_flash(cell, Color(0.45, 0.85, 1.0))
	hud.set_notice("已下达登船指令")
	return true


func _unload_transport(ship_id: int) -> void:
	bridge.UnloadTransport(ship_id)
	for id in _loaded_by_ship.get(ship_id, []):
		if not _restore_selection.has(id):
			_restore_selection.append(id)
	hud.set_notice("已下达卸载指令")


func _restore_pending_selection() -> void:
	if _restore_selection.is_empty():
		return
	var remaining: Array = []
	for id in _restore_selection:
		if _实体.有编号(int(id)):
			selection.add_id(int(id))
		else:
			remaining.append(id)
	_restore_selection = remaining


func _set_rally(building: Dictionary, cell: Vector2i, target: Dictionary) -> void:
	var target_id := int(target["id"]) if not target.is_empty() else -1
	bridge.SetRally(int(building["id"]), cell.x, cell.y, target_id)
	_flash(cell, Color(0.4, 1.0, 0.5))
	hud.set_notice("已设置集结点")


## 阵型只对「多个本方军事单位」生效；单兵、村民与混合选择按点击格逐个移动。
static func 应套用阵型(单位信息列表: Array, 本方队伍: int, 单位种类: int) -> bool:
	if 单位信息列表.size() < 2:
		return false
	for 单位信息: Dictionary in 单位信息列表:
		if int(单位信息.get("kind", -1)) != 单位种类:
			return false
		if int(单位信息.get("team", -1)) != 本方队伍:
			return false
	return true


func _move_ids(ids: Array, cell: Vector2i) -> void:
	if ids.is_empty():
		return
	var 全军事 := ids.size() >= 2
	if 全军事:
		for id in ids:
			if _类别(id) != _kind_unit or _阵营(id) != _my_team:
				全军事 = false
				break
	if 全军事:
		阵型.下达移动(bridge, _阵型, ids, cell, bridge.TerrainWidth, bridge.TerrainHeight)
	else:
		for id in ids:
			bridge.MoveUnits(PackedInt64Array([id]), cell.x, cell.y)
	_flash(cell, Color(0.4, 1.0, 0.5))
	hud.set_notice("已下达移动指令")


func _without_ids(ids: Array, removed: Array) -> Array:
	var result: Array = []
	for id in ids:
		if not removed.has(id):
			result.append(id)
	return result


func _single_selected_building() -> Dictionary:
	if selection.ids.size() != 1:
		return {}
	var 下标 := _实体.编号下标(selection.ids[0])
	if 下标 < 0 or _实体.类别(下标) != _kind_building:
		return {}
	if _实体.阵营(下标) != _my_team:
		return {}
	return _实体.条目(下标)


func _selected_unit_ids() -> Array:
	var 条目列表: Array = []
	for id in selection.ids:
		if not _实体.有编号(int(id)):
			continue
		条目列表.append(_实体.条目(_实体.编号下标(int(id))))
	return 可指挥单位编号(条目列表, _my_team, _kind_building)


## 指挥路径（右键、停止、返回工作、阵型等）只作用于非建筑的本方实体。
## 敌方/中立实体进入选择集仅用于只读查看，绝不接收己方指令。
static func 可指挥单位编号(选择条目: Array, 本方队伍: int, 建筑种类: int) -> Array:
	var ids: Array = []
	for 条目: Dictionary in 选择条目:
		if int(条目.get("kind", -1)) == 建筑种类:
			continue
		if int(条目.get("team", -1)) != 本方队伍:
			continue
		ids.append(int(条目.get("id", -1)))
	return ids


func _is_trade_kind(kind: int) -> bool:
	return kind == _kind_trade_cart or kind == _kind_trade_ship


func _all_trade_units(unit_ids: Array) -> bool:
	if unit_ids.is_empty():
		return false
	for id in unit_ids:
		if not _is_trade_kind(_类别(id)):
			return false
	return true


## 可作贸易终点的完工市场或码头；起点与域由模拟层按商队类型自动判定。
func _is_trade_stop(entry: Dictionary) -> bool:
	if int(entry["kind"]) != _kind_building:
		return false
	if int(entry["building_state"]) != _state_complete:
		return false
	var building_type := int(entry["building_type"])
	return building_type == _building_market or building_type == _building_dock


func _is_foundation_target(entry: Dictionary) -> bool:
	if int(entry["kind"]) != _kind_building:
		return false
	if int(entry["team"]) != _my_team:
		return false
	return int(entry["building_state"]) == _state_foundation


func _issue_construct(unit_ids: Array, foundation: int, cell: Vector2i) -> void:
	var villagers: Array = []
	for id in unit_ids:
		if _类别(id) == _kind_villager:
			villagers.append(id)
	if villagers.is_empty():
		var nearest := bridge.NearestAvailableVillager(cell.x, cell.y)
		if nearest >= 0:
			villagers.append(nearest)
	if villagers.is_empty():
		hud.set_notice("缺少可用村民施工")
		return
	bridge.ConstructUnits(PackedInt64Array(villagers), foundation)
	hud.set_notice("村民前往施工")


func _selected_villager_ids() -> Array:
	var ids: Array = []
	for id in selection.ids:
		if _实体.有编号(id) and _类别(id) == _kind_villager:
			ids.append(id)
	return ids


func _start_placement(building_type: int) -> void:
	_placing_type = building_type
	hud.set_placement_hint(bridge.BuildingName(building_type))
	Input.set_default_cursor_shape(Input.CURSOR_CROSS)
	var mouse := get_viewport().get_mouse_position()
	_hover_cell = _cell_at(mouse)
	world_view.show_placement(building_type, _hover_cell.x, _hover_cell.y, false)


func _confirm_placement() -> void:
	var cell := _cell_at(get_viewport().get_mouse_position())
	if bridge.CanPlaceBuilding(_placing_type, cell.x, cell.y):
		var villagers := _selected_villager_ids()
		if villagers.is_empty():
			var nearest := bridge.NearestAvailableVillager(cell.x, cell.y)
			if nearest >= 0:
				villagers.append(nearest)
		bridge.PlaceBuilding(_placing_type, cell.x, cell.y)
		_pending_constructions.append({
			"cell": cell,
			"building_type": _placing_type,
			"villagers": villagers,
			"deadline": Time.get_ticks_msec() + 5000,
		})
		hud.set_notice("已下达建造指令")
		_flash(cell, Color(0.5, 0.8, 1.0))
	else:
		hud.set_notice("该位置无法建造")
	_cancel_placement()


func _cancel_placement() -> void:
	_placing_type = -1
	world_view.hide_placement()
	hud.clear_placement_hint()
	Input.set_default_cursor_shape(Input.CURSOR_ARROW)


func _train_unit(unit_type: int, 数量: int = 1) -> void:
	var building := _single_selected_building()
	if building.is_empty():
		return
	var building_id := int(building["id"])
	var 已在队 := bridge.ProductionQueue(building_id).size()
	var 排入 := 训练批量(数量, 已在队, int(bridge.ProductionQueueCapacity))
	if 排入 <= 0:
		hud.set_notice("训练队列已满")
		return
	if not bridge.CanTrainBuilding(building_id, unit_type):
		hud.set_notice("资源不足或该单位不可训练")
		return
	for _序号 in 排入:
		bridge.Train(building_id, unit_type)
	if 数量 > 1:
		hud.set_notice("已批量排入 %d 个单位" % 排入)
	else:
		hud.set_notice("已下达训练指令")


## 批量训练裁剪：请求数量不超过生产队列剩余空位，避免一次点击超排；满队列返回 0。
static func 训练批量(请求数量: int, 已在队: int, 队列上限: int) -> int:
	var 剩余 := maxi(队列上限 - 已在队, 0)
	return clampi(请求数量, 0, 剩余)


func _cancel_training(building_id: int, slot: int) -> void:
	bridge.CancelTraining(building_id, slot)
	hud.set_notice("已取消训练，资源已退还")
	_push_hud()


func _research_tech(tech_id: int) -> void:
	bridge.ResearchTech(tech_id)
	hud.set_notice("已下达研究指令")


func _age_up(target_age: int) -> void:
	bridge.AgeUp(target_age)
	hud.set_notice("已下达升级时代指令")


func _stop_units() -> void:
	var ids := _selected_unit_ids()
	if ids.is_empty():
		return
	bridge.StopUnits(PackedInt64Array(ids))
	hud.set_notice("已下达停止指令")


func _begin_attack_move() -> void:
	_begin_pending_action(ACTION_ATTACK_MOVE, "攻击移动：左键选择目标点，右键或 Esc 取消")


func _begin_patrol() -> void:
	_begin_pending_action(ACTION_PATROL, "巡逻：左键选择目标点，右键或 Esc 取消")


func _begin_guard() -> void:
	_begin_pending_action(ACTION_GUARD, "守卫：左键选择守卫目标，右键或 Esc 取消")


func _begin_repair() -> void:
	_begin_pending_action(ACTION_REPAIR, "修理：左键选择受损友方建筑或可修理单位，右键或 Esc 取消")


func _begin_heal() -> void:
	_begin_pending_action(ACTION_HEAL, "治疗：左键选择受损友军或建筑，右键或 Esc 取消")


func _begin_convert() -> void:
	var 提示 := "招降：左键选择敌方单位，右键或 Esc 取消"
	if bridge.CanConvertBuildings():
		提示 = "招降：左键选择敌方单位或已完工建筑，右键或 Esc 取消"
	_begin_pending_action(ACTION_CONVERT, 提示)


func _begin_pickup_relic() -> void:
	_begin_pending_action(ACTION_PICKUP_RELIC, "拾取圣物：左键选择地面圣物，右键或 Esc 取消")


func _begin_deposit_relic() -> void:
	_begin_pending_action(ACTION_DEPOSIT_RELIC, "存放圣物：左键选择己方修道院，右键或 Esc 取消")


func _begin_attack_ground() -> void:
	if _selected_siege_ids().is_empty():
		hud.set_notice("攻击地面只能由投石车或投石机执行")
		return
	_begin_pending_action(ACTION_ATTACK_GROUND, "攻击地面：左键选择落点，右键或 Esc 取消")


func _selected_siege_ids() -> Array:
	var result: Array = []
	for id in _selected_unit_ids():
		var 兵种类 := _兵种(id)
		if 兵种类 == _unit_mangonel or 兵种类 == _unit_trebuchet:
			result.append(id)
	return result


func _selected_monk_ids() -> Array:
	var result: Array = []
	for id in _selected_unit_ids():
		if _类别(id) == _kind_monk:
			result.append(id)
	return result


func _selected_relic_carrier_ids() -> Array:
	var result: Array = []
	for id in _selected_monk_ids():
		if bridge.MonkCarriesRelic(int(id)):
			result.append(id)
	return result


func _can_heal_target(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry.get("team", -1)) != _my_team:
		return false
	var max_hp := int(entry.get("max_hp", 0))
	if max_hp <= 0:
		return false
	return int(entry.get("hp", 0)) < max_hp


func _can_convert_target(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry.get("team", -1)) == _my_team:
		return false
	if int(entry.get("max_hp", 0)) <= 0:
		return false
	if int(entry.get("kind", -1)) == _kind_building:
		if not bridge.CanConvertBuildings():
			return false
		return int(entry.get("building_state", -1)) == _state_complete
	return true


## 修道院完工时自身挂载圣物槽，因此己方已完工修道院或独立圣物槽都可作为存放点。
func _is_deposit_target(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry.get("kind", -1)) == _kind_relic_slot:
		return int(entry.get("team", -1)) == _my_team
	if int(entry.get("kind", -1)) != _kind_building:
		return false
	if int(entry.get("team", -1)) != _my_team:
		return false
	if int(entry.get("building_type", -1)) != _building_monastery:
		return false
	return int(entry.get("building_state", -1)) == _state_complete


func _begin_pending_action(action: int, hint: String) -> void:
	if _selected_unit_ids().is_empty():
		return
	_pending_action = action
	hud.set_command_hint(hint)
	Input.set_default_cursor_shape(Input.CURSOR_CROSS)


func _confirm_pending_action(position: Vector2) -> void:
	var ids := _selected_unit_ids()
	if ids.is_empty():
		_cancel_pending_action()
		return
	var cell := _cell_at(position)
	var target := _pick(position, false)
	match _pending_action:
		ACTION_ATTACK_MOVE:
			if cell.x < 0:
				return
			bridge.AttackMoveUnits(PackedInt64Array(ids), cell.x, cell.y)
			_flash(cell, Color(1.0, 0.35, 0.3))
			hud.set_notice("已下达攻击移动指令")
		ACTION_PATROL:
			if cell.x < 0:
				return
			var center := _selection_center()
			bridge.PatrolUnits(
				PackedInt64Array(ids), floori(center.x), floori(center.z), cell.x, cell.y)
			_flash(cell, Color(0.45, 0.85, 1.0))
			hud.set_notice("已下达巡逻指令")
		ACTION_GUARD:
			if target.is_empty():
				hud.set_notice("请选择要守卫的目标")
				return
			bridge.GuardUnits(PackedInt64Array(ids), int(target["id"]))
			hud.set_notice("已下达守卫指令")
		ACTION_REPAIR:
			if not _can_repair_target(target):
				hud.set_notice("请选择受损的友方建筑或可修理单位")
				return
			var villagers: Array = []
			for id in ids:
				if _类别(id) == _kind_villager:
					villagers.append(id)
			if villagers.is_empty():
				hud.set_notice("只有村民可以修理")
				return
			bridge.RepairUnits(PackedInt64Array(villagers), int(target["id"]))
			hud.set_notice("已下达修理指令")
		ACTION_HEAL:
			if not _can_heal_target(target):
				hud.set_notice("请选择受损的友军或友方建筑")
				return
			var healers := _selected_monk_ids()
			if healers.is_empty():
				hud.set_notice("只有僧侣可以治疗")
				return
			bridge.HealUnits(PackedInt64Array(healers), int(target["id"]))
			hud.set_notice("已下达治疗指令")
		ACTION_CONVERT:
			if not _can_convert_target(target):
				hud.set_notice("请选择可招降的敌方单位或已完工建筑")
				return
			var converters := _selected_monk_ids()
			if converters.is_empty():
				hud.set_notice("只有僧侣可以招降")
				return
			bridge.ConvertUnits(PackedInt64Array(converters), int(target["id"]))
			hud.set_notice("已下达招降指令")
		ACTION_PICKUP_RELIC:
			if target.is_empty() or int(target["kind"]) != _kind_relic:
				hud.set_notice("请选择地面上的圣物")
				return
			var pickers := _selected_monk_ids()
			if pickers.is_empty():
				hud.set_notice("只有僧侣可以拾取圣物")
				return
			bridge.PickupRelicUnits(PackedInt64Array(pickers), int(target["id"]))
			hud.set_notice("已下达拾取圣物指令")
		ACTION_DEPOSIT_RELIC:
			if not _is_deposit_target(target):
				hud.set_notice("请选择己方已完工的修道院")
				return
			var depositors := _selected_relic_carrier_ids()
			if depositors.is_empty():
				hud.set_notice("所选僧侣未携带圣物")
				return
			bridge.DepositRelicUnits(PackedInt64Array(depositors), int(target["id"]))
			hud.set_notice("已下达存放圣物指令")
		ACTION_ATTACK_GROUND:
			if cell.x < 0:
				return
			var siege_ids := _selected_siege_ids()
			if siege_ids.is_empty():
				hud.set_notice("攻击地面只能由投石车或投石机执行")
				return
			bridge.AttackGroundUnits(PackedInt64Array(siege_ids), cell.x, cell.y)
			_flash(cell, Color(1.0, 0.55, 0.2))
			hud.set_notice("已下达攻击地面指令")
	_cancel_pending_action()


func _can_repair_target(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry["team"]) != _my_team:
		return false
	if int(entry["hp"]) >= int(entry["max_hp"]):
		return false
	if int(entry["kind"]) == _kind_building:
		return int(entry["building_state"]) == _state_complete
	return bridge.UnitRepairable(int(entry["unit_type"]))


func _cancel_pending_action() -> void:
	_pending_action = ACTION_NONE
	hud.clear_placement_hint()
	Input.set_default_cursor_shape(Input.CURSOR_ARROW)


func _delete_selection() -> void:
	if selection.ids.is_empty():
		return
	var unit_ids: Array = []
	var building_ids: Array = []
	for id in selection.ids:
		var 下标 := _实体.编号下标(id)
		if 下标 < 0 or _实体.阵营(下标) != _my_team:
			continue
		if _实体.类别(下标) == _kind_building:
			building_ids.append(id)
		else:
			unit_ids.append(id)
	if unit_ids.is_empty() and building_ids.is_empty():
		return
	_cancel_pending_action()
	# 单位删除无不可逆风险；建筑（含地基）弹二次确认，防止误删。
	if building_ids.is_empty():
		bridge.DeleteEntities(PackedInt64Array(unit_ids))
		hud.set_notice("已下令删除所选单位")
		return
	_confirm_delete(unit_ids, building_ids)


## 建筑删除的二次确认：确认后一次性提交单位与建筑的删除指令。
func _confirm_delete(unit_ids: Array, building_ids: Array) -> void:
	if _delete_dialog == null:
		_delete_dialog = ConfirmationDialog.new()
		_delete_dialog.title = tr("确认删除")
		_delete_dialog.ok_button_text = tr("删除")
		_delete_dialog.cancel_button_text = tr("取消")
		_delete_dialog.confirmed.connect(_on_delete_confirmed)
		add_child(_delete_dialog)
	_pending_delete_units = unit_ids
	_pending_delete_buildings = building_ids
	_delete_dialog.dialog_text = tr("删除后不可撤销：%d 座建筑、%d 个单位。地基将按剩余进度退款。") % [
		building_ids.size(), unit_ids.size(),
	]
	_delete_dialog.popup_centered()


func _on_delete_confirmed() -> void:
	var ids: Array = []
	ids.append_array(_pending_delete_units)
	ids.append_array(_pending_delete_buildings)
	if not ids.is_empty():
		bridge.DeleteEntities(PackedInt64Array(ids))
		hud.set_notice("已下令删除所选目标")
	_pending_delete_units = []
	_pending_delete_buildings = []


func _return_to_work() -> void:
	var ids := _selected_unit_ids()
	if ids.is_empty():
		return
	bridge.StopUnits(PackedInt64Array(ids))
	hud.set_notice("已解除当前任务，返回警戒状态")
	_cancel_pending_action()


func _market_buy(resource: int, amount: int) -> void:
	bridge.MarketBuy(resource, amount)
	hud.set_notice("已下达买入指令")


func _market_sell(resource: int, amount: int) -> void:
	bridge.MarketSell(resource, amount)
	hud.set_notice("已下达卖出指令")


func _tribute(target: int, resource: int, amount: int) -> void:
	bridge.Tribute(target, resource, amount)
	hud.set_notice("已下达进贡指令")


func _set_diplomacy_relation(target: int, relation: int) -> void:
	bridge.SetDiplomacyRelation(target, relation)
	hud.set_notice("已更新与玩家 %d 的外交关系" % (target + 1))


func _select_next_idle_villager() -> void:
	var ids: Array = bridge.IdleVillagerIds()
	if ids.is_empty():
		_idle_cursor = 0
		hud.set_notice("暂无闲置村民")
		return
	if _idle_cursor >= ids.size():
		_idle_cursor = 0
	var id := int(ids[_idle_cursor])
	_idle_cursor += 1
	selection.set_ids([id])
	world_view.set_selection(selection.ids)
	_push_hud()
	if _实体.有编号(id):
		_jump_to(_坐标(id))
	hud.set_notice("已定位闲置村民（%d / %d）" % [_idle_cursor, ids.size()])


func _select_next_idle_military() -> void:
	var ids: Array = bridge.IdleMilitaryIds()
	if ids.is_empty():
		_idle_military_cursor = 0
		hud.set_notice("暂无闲置军事单位")
		return
	if _idle_military_cursor >= ids.size():
		_idle_military_cursor = 0
	var id := int(ids[_idle_military_cursor])
	_idle_military_cursor += 1
	selection.set_ids([id])
	world_view.set_selection(selection.ids)
	_push_hud()
	if _实体.有编号(id):
		_jump_to(_坐标(id))
	hud.set_notice("已定位闲置军事单位（%d / %d）" % [_idle_military_cursor, ids.size()])


func _绑定小地图按钮() -> void:
	_连接按钮("MapModeTerrainButton", _设置小地图模式.bind(Minimap.地图模式.地形))
	_连接按钮("MapModeDiplomacyButton", _设置小地图模式.bind(Minimap.地图模式.外交))
	_连接按钮("MapModeEconomyButton", _设置小地图模式.bind(Minimap.地图模式.经济))
	_连接按钮("LocateTownCenterButton", _定位城镇中心)
	_连接按钮("LocateIdleVillagerButton", _select_next_idle_villager)
	_连接按钮("定位闲置军事", _select_next_idle_military)
	_连接按钮("LocateMilitaryButton", _定位军事建筑)
	_连接按钮("LocatePrevEventButton", _定位受袭事件.bind(-1))
	_连接按钮("LocateNextEventButton", _定位受袭事件.bind(1))


func _连接按钮(节点名: String, 回调: Callable) -> void:
	var button := get_node_or_null("%" + 节点名) as Button
	if button != null:
		button.pressed.connect(回调)


func _设置小地图模式(模式: int) -> void:
	minimap.设置地图模式(模式)
	var 名称 := "地形"
	if 模式 == Minimap.地图模式.外交:
		名称 = "外交"
	elif 模式 == Minimap.地图模式.经济:
		名称 = "经济"
	hud.set_notice("小地图视图：%s" % 名称)


func _定位城镇中心() -> void:
	var 列表: Array = []
	for 下标 in _实体.数量():
		if _实体.类别(下标) != _kind_building or _实体.阵营(下标) != _my_team:
			continue
		if _实体.建筑类型(下标) == int(bridge.BuildingTypeTownCenter):
			列表.append(下标)
	_循环定位建筑(列表, "城镇中心")


func _定位军事建筑() -> void:
	var 列表: Array = []
	for 下标 in _实体.数量():
		if _实体.类别(下标) != _kind_building or _实体.阵营(下标) != _my_team:
			continue
		if bridge.BuildingIsMilitary(_实体.建筑类型(下标)):
			列表.append(下标)
	_循环定位建筑(列表, "军事建筑")


func _循环定位建筑(列表: Array, 名称: String) -> void:
	if 列表.is_empty():
		_定位游标.erase(名称)
		hud.set_notice("未找到%s" % 名称)
		return
	列表.sort_custom(func(a, b): return _实体.编号(a) < _实体.编号(b))
	var 游标 := int(_定位游标.get(名称, 0))
	if 游标 >= 列表.size():
		游标 = 0
	var 下标: int = 列表[游标]
	_定位游标[名称] = 游标 + 1
	_jump_to(_建筑中心(下标))
	hud.set_notice("已定位%s（%d / %d）" % [名称, 游标 + 1, 列表.size()])


func _建筑中心(下标: int) -> Vector2:
	return Vector2(
		_实体.横坐标(下标) + float(_实体.占地宽(下标)) * 0.5,
		_实体.纵坐标(下标) + float(_实体.占地高(下标)) * 0.5)


## 事件循环按受袭时间排序：方向 +1 下一个、-1 上一个，越界时环绕。
func _定位受袭事件(方向: int) -> void:
	var 记录: Array = minimap.受袭记录()
	if 记录.is_empty():
		_定位游标.erase("受袭事件")
		hud.set_notice("暂无受袭事件")
		return
	var 游标 := int(_定位游标.get("受袭事件", -1))
	if 方向 > 0:
		游标 = (游标 + 1) % 记录.size()
	else:
		游标 = (游标 - 1) if 游标 > 0 else 记录.size() - 1
	_定位游标["受袭事件"] = 游标
	var 事件: Dictionary = 记录[游标]
	_jump_to(Vector2(float(事件["x"]), float(事件["y"])))
	hud.set_notice("受袭事件（%d / %d）" % [游标 + 1, 记录.size()])


func _toggle_town_bell(enabled: bool) -> void:
	bridge.TownBell(not enabled)
	hud.set_notice("城镇警钟：%s" % ("召集村民进城镇中心" if enabled else "解除并恢复工作"))


## 自动重播开关：开启后己方空田在木材足够时自动续种，关闭后恢复手动。
func _set_auto_reseed(enabled: bool) -> void:
	bridge.SetAutoReseed(enabled)
	hud.set_notice("自动重播：%s" % ("已开启，空田将自动续种" if enabled else "已关闭，恢复手动重播"))


func _应用阵型(formation: int) -> void:
	var names: Array = GameHud.FORMATION_NAMES
	if formation < 0 or formation >= names.size():
		return
	var 军事单位 := _选择军事单位()
	if 军事单位.is_empty():
		hud.set_notice("阵型：%s（仅对军事单位生效）" % names[formation])
		return
	_阵型 = formation
	if 军事单位.size() < 2:
		hud.set_notice("阵型：%s（需多个军事单位才显现）" % names[formation])
		return
	var 中心格 := _单位中心格(军事单位)
	阵型.下达移动(bridge, _阵型, 军事单位, 中心格, bridge.TerrainWidth, bridge.TerrainHeight)
	_flash(中心格, Color(0.4, 0.8, 1.0))
	hud.set_notice("阵型：%s（%d 个单位已重新排列）" % [names[formation], 军事单位.size()])


func _选择军事单位() -> Array:
	var ids: Array = []
	for id in selection.ids:
		if _类别(id) == _kind_unit and _阵营(id) == _my_team:
			ids.append(id)
	return ids


func _单位中心格(ids: Array) -> Vector2i:
	var 累计 := Vector2.ZERO
	for id in ids:
		累计 += _坐标(id)
	var 中心 := 累计 / float(ids.size())
	return Vector2i(roundi(中心.x), roundi(中心.y))


func _发送聊天(channel: int, text: String) -> void:
	bridge.SendChat(channel, text)
	var 频道 := "队伍" if channel == 1 else "全体"
	hud.push_chat_line("[你][%s] %s" % [频道, text])


func _发送地图信号() -> void:
	var cell := _cell_at(get_viewport().get_mouse_position())
	if cell.x < 0:
		cell = Vector2i(floori(camera.focus.x), floori(camera.focus.z))
	bridge.SendMapSignal(cell.x, cell.y)
	_显示地图信号(cell.x + 0.5, cell.y + 0.5, PlayerColors.color_of(_my_team))
	hud.set_notice("已发送地图信号")


func _同步社交消息() -> void:
	for 消息 in bridge.DrainChat():
		var 频道 := "队伍" if int(消息["channel"]) == 1 else "全体"
		hud.push_chat_line("[%s][%s] %s" % [消息["sender_name"], 频道, 消息["text"]])
	for 信号 in bridge.DrainMapSignals():
		_显示地图信号(float(信号["x"]) + 0.5, float(信号["y"]) + 0.5, PlayerColors.color_of(int(信号["sender"])))


func _显示地图信号(world_x: float, world_y: float, color: Color) -> void:
	overlay.显示地图信号(world_x, world_y, color)
	minimap.show_signal(world_x, world_y, color)


func _jump_to(world_position: Vector2) -> void:
	camera.focus = Vector3(world_position.x, 0.0, world_position.y)
	camera.refresh_view()


func _flash(cell: Vector2i, color: Color) -> void:
	overlay.show_flag(cell.x + 0.5, cell.y + 0.5, color)


func _push_hud() -> void:
	_player = _find_player()
	hud.refresh(_player, _selected_entries(), _my_team)
	overlay.update(_实体, selection.ids, selection.group_assignments(), _my_team)


func _is_selectable(entry: Dictionary) -> bool:
	return int(entry["kind"]) in _selectable_kinds


func _pick(screen_position: Vector2, own_only: bool) -> Dictionary:
	var world := _鼠标世界坐标(screen_position)
	var 最佳 := -1
	var best_distance := CLICK_RADIUS
	for 下标 in _候选下标(world.x, world.z, _世界拾取半径()):
		if own_only and _实体.阵营(下标) != _my_team:
			continue
		var distance := screen_position.distance_to(_实体屏幕位置(下标))
		if distance <= best_distance:
			best_distance = distance
			最佳 = 下标
	if 最佳 < 0:
		return {}
	return _实体.条目(最佳)


func _候选下标(横: float, 纵: float, 半径: float) -> Array:
	if _拾取索引脏:
		_拾取索引.重建(_实体, _targetable_kinds, _kind_building)
		_拾取索引脏 = false
	return _拾取索引.候选(横, 纵, 半径)


func _鼠标世界坐标(screen_position: Vector2) -> Vector3:
	var origin := camera.project_ray_origin(screen_position)
	var normal := camera.project_ray_normal(screen_position)
	var 平面命中 = Plane(Vector3.UP, 0.0).intersects_ray(origin, normal)
	if 平面命中 == null:
		return Vector3.ZERO
	var 平面点: Vector3 = 平面命中
	var 地面 := world_view.ground_level_at(平面点.x, 平面点.z)
	var 地面命中 = Plane(Vector3.UP, 地面).intersects_ray(origin, normal)
	if 地面命中 == null:
		return 平面点
	var 地面点: Vector3 = 地面命中
	return 地面点


func _世界拾取半径() -> float:
	var 视口高 := float(get_viewport().get_visible_rect().size.y)
	if 视口高 <= 0.0:
		return CLICK_RADIUS
	var 每像素 := camera.size / 视口高
	return maxf(CLICK_RADIUS * 每像素 / 0.55, 2.0) + 4.0


func _实体屏幕位置(下标: int) -> Vector2:
	var center_x := _实体.横坐标(下标)
	var center_y := _实体.纵坐标(下标)
	if _实体.类别(下标) == _kind_building:
		center_x = center_x - 0.5 + float(_实体.占地宽(下标)) * 0.5
		center_y = center_y - 0.5 + float(_实体.占地高(下标)) * 0.5
	var ground := world_view.ground_level_at(center_x, center_y)
	return camera.unproject_position(Vector3(center_x, ground + 0.4, center_y))


func _cell_at(screen_position: Vector2) -> Vector2i:
	var origin := camera.project_ray_origin(screen_position)
	var normal := camera.project_ray_normal(screen_position)
	var hit = Plane(Vector3.UP, 0.0).intersects_ray(origin, normal)
	if hit == null:
		return Vector2i(-1, -1)
	return Vector2i(floori(hit.x), floori(hit.z))
