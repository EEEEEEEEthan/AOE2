class_name BattleController
extends Node

## 战斗控制器只负责生命周期编排、信号连接与共享查询：
## 选择、指令、建造放置、生产经济、小地图社交、拾取光标各自拆到独立协作脚本。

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

const DRAG_THRESHOLD := 6.0
const DOUBLE_CLICK_MS := 350

const ACTION_NONE := 战斗判定.ACTION_NONE
const ACTION_ATTACK_MOVE := 战斗判定.ACTION_ATTACK_MOVE
const ACTION_PATROL := 战斗判定.ACTION_PATROL
const ACTION_GUARD := 战斗判定.ACTION_GUARD
const ACTION_REPAIR := 战斗判定.ACTION_REPAIR
const ACTION_ATTACK_GROUND := 战斗判定.ACTION_ATTACK_GROUND
const ACTION_HEAL := 战斗判定.ACTION_HEAL
const ACTION_CONVERT := 战斗判定.ACTION_CONVERT
const ACTION_PICKUP_RELIC := 战斗判定.ACTION_PICKUP_RELIC
const ACTION_DEPOSIT_RELIC := 战斗判定.ACTION_DEPOSIT_RELIC
const 修饰_无 := 战斗判定.修饰_无
const 修饰_追加 := 战斗判定.修饰_追加
const 修饰_剔除 := 战斗判定.修饰_剔除
const 光标_默认 := 战斗判定.光标_默认
const 光标_手型 := 战斗判定.光标_手型
const 光标_十字 := 战斗判定.光标_十字
const 光标_攻击 := 战斗判定.光标_攻击
const 光标_采集 := 战斗判定.光标_采集
const 光标_修理 := 战斗判定.光标_修理
const 光标_治疗 := 战斗判定.光标_治疗
const 光标_守卫 := 战斗判定.光标_守卫
const 光标_建造 := 战斗判定.光标_建造
const 光标_招降 := 战斗判定.光标_招降
const 光标_圣物 := 战斗判定.光标_圣物
const 光标_贸易 := 战斗判定.光标_贸易

var bridge: GameBridge
var world_view: WorldView
var camera: IsoCamera
var hud: GameHud
var minimap: Minimap
var overlay: UnitOverlay
var selection := SelectionModel.new()
var _settings: SettingsStore

var 实体 := 实体列.new()
var _player: Dictionary = {}
var _my_team := 0
var _国王存活: Dictionary = {}

# —— 对外公开只读查询：协作脚本只依赖以下接口，不直接访问私有成员 ——
var 本方队伍: int:
	get:
		return _my_team
var 单位种类: int:
	get:
		return _kind_unit
var 村民种类: int:
	get:
		return _kind_villager
var 资源种类: int:
	get:
		return _kind_resource_node
var 僧侣种类: int:
	get:
		return _kind_monk
var 圣物种类: int:
	get:
		return _kind_relic
var 圣物槽种类: int:
	get:
		return _kind_relic_slot
var 建筑种类: int:
	get:
		return _kind_building
var 贸易车种类: int:
	get:
		return _kind_trade_cart
var 猎动物种类: int:
	get:
		return _kind_hunting_animal
var 运输船种类: int:
	get:
		return _kind_transport_ship
var 贸易船种类: int:
	get:
		return _kind_trade_ship
var 市场建筑: int:
	get:
		return _building_market
var 码头建筑: int:
	get:
		return _building_dock
var 修道院建筑: int:
	get:
		return _building_monastery
var 地基状态: int:
	get:
		return _state_foundation
var 完工状态: int:
	get:
		return _state_complete
var 投石车兵种: int:
	get:
		return _unit_mangonel
var 投石机兵种: int:
	get:
		return _unit_trebuchet
var 可选种类: Array:
	get:
		return _selectable_kinds
var 可目标种类: Array:
	get:
		return _targetable_kinds

var 选择: 选择操作
var 指令: 指令系统
var 经济: 经济指挥
var 建造: 建造放置
var 社交: 小地图社交
var 光标: 拾取光标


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
	_国王存活.clear()
	实体.设置桥接(bridge)
	hud.setup(bridge)
	_创建协作脚本()
	_连接界面信号()
	minimap.setup(camera, bridge)
	var map_width: int = bridge.TerrainWidth
	var map_height: int = bridge.TerrainHeight
	if map_width <= 0 or map_height <= 0:
		map_width = bridge.GridWidth
		map_height = bridge.GridHeight
	minimap.set_map_size(map_width, map_height)
	minimap.set_terrain(bridge.TerrainTypes())
	minimap.jump_requested.connect(跳转镜头)
	minimap.order_requested.connect(指令.小地图下达指令)
	minimap.受袭事件.connect(_记录受袭通知)
	社交.绑定小地图按钮()
	refresh()
	_focus_on_start()


func _创建协作脚本() -> void:
	选择 = 选择操作.new()
	选择.初始化(self)
	指令 = 指令系统.new()
	指令.初始化(self)
	经济 = 经济指挥.new()
	经济.初始化(self)
	建造 = 建造放置.new()
	建造.初始化(self)
	社交 = 小地图社交.new()
	社交.初始化(self)
	光标 = 拾取光标.new()
	光标.初始化(self)


func _连接界面信号() -> void:
	hud.build_requested.connect(建造.开始放置)
	hud.train_requested.connect(经济.训练单位)
	hud.production_cancel_requested.connect(经济.取消训练)
	hud.research_requested.connect(经济.研究科技)
	hud.age_up_requested.connect(经济.提升时代)
	hud.stop_requested.connect(指令.停止单位)
	hud.attack_move_requested.connect(指令.开始待命动作.bind(ACTION_ATTACK_MOVE))
	hud.patrol_requested.connect(指令.开始待命动作.bind(ACTION_PATROL))
	hud.guard_requested.connect(指令.开始待命动作.bind(ACTION_GUARD))
	hud.stance_requested.connect(指令.切换战斗姿态)
	hud.repair_requested.connect(指令.开始待命动作.bind(ACTION_REPAIR))
	hud.attack_ground_requested.connect(指令.开始待命动作.bind(ACTION_ATTACK_GROUND))
	hud.heal_requested.connect(指令.开始待命动作.bind(ACTION_HEAL))
	hud.convert_requested.connect(指令.开始待命动作.bind(ACTION_CONVERT))
	hud.pickup_relic_requested.connect(指令.开始待命动作.bind(ACTION_PICKUP_RELIC))
	hud.deposit_relic_requested.connect(指令.开始待命动作.bind(ACTION_DEPOSIT_RELIC))
	hud.delete_requested.connect(指令.删除选择)
	hud.return_to_work_requested.connect(指令.返回工作)
	hud.placement_cancelled.connect(建造.取消放置)
	hud.market_buy_requested.connect(经济.市场购买)
	hud.market_sell_requested.connect(经济.市场出售)
	hud.tribute_requested.connect(经济.进贡)
	hud.diplomacy_relation_requested.connect(经济.设置外交关系)
	hud.transport_unload_requested.connect(指令.卸下运输船)
	hud.town_bell_toggled.connect(社交.切换城镇钟)
	hud.auto_reseed_toggled.connect(经济.设置自动补种)
	hud.garrison_release_requested.connect(指令.释放驻军)
	hud.gate_state_requested.connect(指令.设置城门状态)
	hud.reseed_farm_requested.connect(经济.手动重播)
	hud.formation_requested.connect(指令.应用阵型)
	hud.chat_submitted.connect(社交.发送聊天)
	hud.map_signal_requested.connect(社交.发送地图信号)
	hud.notice_jump_requested.connect(跳转镜头)


func refresh() -> void:
	var batch: Dictionary = bridge.SnapshotBatch()
	if batch.is_empty():
		return
	实体.设置批次(batch)
	光标.标记脏()
	selection.剔除不存在的(实体.有编号)
	指令.恢复待恢复选择()
	world_view.set_selection(selection.ids)
	_player = _find_player()
	_同步国王阵亡通知()
	hud.refresh(_player, 选中条目(), _my_team)
	var vision_version: int = int(bridge.VisionVersion)
	var fog: PackedByteArray = world_view.同步视野(bridge)
	minimap.update_snapshot(batch, fog, _my_team, vision_version)
	overlay.update(实体, selection.ids, selection.group_assignments(), _my_team)
	建造.结算待建造()


func _focus_on_start() -> void:
	var total := Vector3.ZERO
	var count := 0
	for 下标 in 实体.数量():
		if not (实体.类别(下标) in _selectable_kinds) or 实体.阵营(下标) != _my_team:
			continue
		total += Vector3(实体.横坐标(下标), 0.0, 实体.纵坐标(下标))
		count += 1
	if count == 0:
		return
	var center := total / float(count)
	camera.focus = Vector3(center.x, 0.0, center.z)
	camera.refresh_view()


func _process(_delta: float) -> void:
	if bridge == null:
		return
	社交.同步社交消息()
	var mouse_position := get_viewport().get_mouse_position()
	if 建造.处理放置预览(mouse_position):
		return
	光标.处理悬停(mouse_position)


func _unhandled_input(event: InputEvent) -> void:
	if bridge == null:
		return
	if event is InputEventMouseMotion:
		选择.处理鼠标移动(event as InputEventMouseMotion)
	elif event is InputEventMouseButton:
		_on_mouse_button(event as InputEventMouseButton)
	elif event is InputEventKey:
		_on_key(event as InputEventKey)


func _on_mouse_button(event: InputEventMouseButton) -> void:
	if not event.pressed:
		if event.button_index == MOUSE_BUTTON_LEFT and 选择.正在拖动():
			选择.处理左键松开(event.position, event.shift_pressed, event.ctrl_pressed)
		return
	if event.button_index == MOUSE_BUTTON_LEFT:
		if 指令.有待命动作():
			指令.确认待命动作(event.position)
			get_viewport().set_input_as_handled()
			return
		if 建造.正在放置():
			建造.确认放置()
			get_viewport().set_input_as_handled()
			return
		选择.处理左键按下(event.position)
	elif event.button_index == MOUSE_BUTTON_RIGHT:
		if 指令.有待命动作():
			指令.取消待命动作()
			get_viewport().set_input_as_handled()
			return
		if 建造.正在放置():
			建造.取消放置()
			get_viewport().set_input_as_handled()
			return
		指令.下达右键指令(event.position)


func _on_key(event: InputEventKey) -> void:
	if not event.pressed or event.echo:
		return
	if _handle_command_hotkey(event):
		return
	if InputMap.has_action("chat_open") and event.is_action_pressed("chat_open", false, true):
		hud.打开聊天()
		get_viewport().set_input_as_handled()
		return
	var key := event.keycode
	if key == KEY_ESCAPE:
		if hud.聊天面板打开():
			hud.关闭聊天()
		elif 指令.有待命动作():
			指令.取消待命动作()
		elif 建造.正在放置():
			建造.取消放置()
		else:
			hud.open_pause_menu()
		get_viewport().set_input_as_handled()
		return
	# 物理 Delete 键与「删除」按钮走同一入口：建筑同样弹二次确认。
	if key == KEY_DELETE:
		指令.删除选择()
		get_viewport().set_input_as_handled()
		return
	if key < KEY_0 or key > KEY_9:
		return
	选择.处理数字键(key - KEY_0, event.ctrl_pressed)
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


func _find_player() -> Dictionary:
	for player: Dictionary in bridge.PlayerStates():
		if int(player["team"]) == _my_team:
			return player
	return {}


func 选中条目() -> Array:
	var result: Array = []
	for id in selection.ids:
		var 下标 := 实体.编号下标(id)
		if 下标 >= 0:
			result.append(实体.条目(下标))
	return result


func 编号种类(实体编号: int) -> int:
	var 下标 := 实体.编号下标(实体编号)
	return 实体.类别(下标) if 下标 >= 0 else -1


func 编号队伍(实体编号: int) -> int:
	var 下标 := 实体.编号下标(实体编号)
	return 实体.阵营(下标) if 下标 >= 0 else -1


func 编号兵种(实体编号: int) -> int:
	var 下标 := 实体.编号下标(实体编号)
	return 实体.兵种(下标) if 下标 >= 0 else -1


func 编号坐标(实体编号: int) -> Vector2:
	var 下标 := 实体.编号下标(实体编号)
	if 下标 < 0:
		return Vector2.ZERO
	return Vector2(实体.横坐标(下标), 实体.纵坐标(下标))


func 选择中心() -> Vector3:
	var total := Vector3.ZERO
	var count := 0
	for id in selection.ids:
		var 下标 := 实体.编号下标(id)
		if 下标 < 0:
			continue
		total += Vector3(实体.横坐标(下标), 0.0, 实体.纵坐标(下标))
		count += 1
	if count == 0:
		return Vector3(camera.focus.x, 0.0, camera.focus.z)
	return total / float(count)


func 单选建筑() -> Dictionary:
	if selection.ids.size() != 1:
		return {}
	var 下标 := 实体.编号下标(selection.ids[0])
	if 下标 < 0 or 实体.类别(下标) != _kind_building:
		return {}
	if 实体.阵营(下标) != _my_team:
		return {}
	return 实体.条目(下标)


func 选中可指挥单位编号() -> Array:
	var 条目列表: Array = []
	for id in selection.ids:
		if not 实体.有编号(int(id)):
			continue
		条目列表.append(实体.条目(实体.编号下标(int(id))))
	return 战斗判定.可指挥单位编号(条目列表, _my_team, _kind_building)


func 选中村民编号() -> Array:
	var ids: Array = []
	for id in selection.ids:
		if 实体.有编号(id) and 编号种类(id) == _kind_villager:
			ids.append(id)
	return ids


func 刷新界面() -> void:
	_player = _find_player()
	_同步国王阵亡通知()
	hud.refresh(_player, 选中条目(), _my_team)
	overlay.update(实体, selection.ids, selection.group_assignments(), _my_team)


## 国王由存活转为阵亡时推送事件通知；首帧只记录基线，不补推历史阵亡。
func _同步国王阵亡通知() -> void:
	if bridge == null:
		return
	for 玩家状态: Dictionary in bridge.PlayerStates():
		var 队伍 := int(玩家状态.get("team", -1))
		if 队伍 < 0:
			continue
		var 存活 := int(玩家状态.get("king_alive", 0)) != 0
		if not _国王存活.has(队伍):
			_国王存活[队伍] = 存活
			continue
		var 之前存活: bool = _国王存活[队伍]
		_国王存活[队伍] = 存活
		if 之前存活 and not 存活 and int(玩家状态.get("had_king", 0)) != 0:
			hud.推送事件通知(
				tr("%s的国王阵亡") % PlayerColors.name_of(队伍),
				事件日志.分类.军事, Vector2(-1.0, -1.0), "国王阵亡_%d" % 队伍)


func 闪烁标记(cell: Vector2i, color: Color) -> void:
	overlay.show_flag(cell.x + 0.5, cell.y + 0.5, color)


func 跳转镜头(world_position: Vector2) -> void:
	camera.focus = Vector3(world_position.x, 0.0, world_position.y)
	camera.refresh_view()


## 受袭历史更新时把可定位条目送进通知流；同类单位按 id 合并，避免刷屏。
func _记录受袭通知(world_x: float, world_y: float, _event_time: int, entity_id: int) -> void:
	hud.推送事件通知("我方单位受到攻击", 事件日志.分类.军事, Vector2(world_x, world_y), "受袭_%d" % entity_id)


# —— 纯判定静态入口（供测试与外部复用，实现见 战斗判定.gd） ——

static func 计算光标(选择条目: Array, 悬停条目: Dictionary, 上下文: Dictionary) -> int:
	return 战斗判定.计算光标(选择条目, 悬停条目, 上下文)


static func 点击后选择(当前选择: Array, 命中: int, 修饰: int) -> Array:
	return 战斗判定.点击后选择(当前选择, 命中, 修饰)


static func 框选后选择(当前选择: Array, 框内: Array, 修饰: int) -> Array:
	return 战斗判定.框选后选择(当前选择, 框内, 修饰)


static func 应套用阵型(单位信息列表: Array, 本方队伍编号: int, 单位种类编号: int) -> bool:
	return 战斗判定.应套用阵型(单位信息列表, 本方队伍编号, 单位种类编号)


static func 可指挥单位编号(选择条目: Array, 本方队伍编号: int, 建筑种类编号: int) -> Array:
	return 战斗判定.可指挥单位编号(选择条目, 本方队伍编号, 建筑种类编号)


static func 训练批量(请求数量: int, 已在队: int, 队列上限: int) -> int:
	return 战斗判定.训练批量(请求数量, 已在队, 队列上限)
