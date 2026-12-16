class_name 指令系统
extends RefCounted

## 指令职责：右键目标判定与各类指令下发（攻击/移动/采集/驱赶/贸易/驻军/运输/集结点/施工）、
## 待命动作（攻击移动/巡逻/守卫/修理/治疗/招降/圣物/攻击地面）、阵型应用与删除。

var 控制器
var _pending_action := 战斗判定.ACTION_NONE
var _阵型 := 阵型.线列
var _loaded_by_ship: Dictionary = {}
var _restore_selection: Array = []
var _delete_dialog: ConfirmationDialog
var _pending_delete_units: Array = []
var _pending_delete_buildings: Array = []


func 初始化(控制节点) -> void:
	控制器 = 控制节点


func 待命动作() -> int:
	return _pending_action


func 有待命动作() -> bool:
	return _pending_action != 战斗判定.ACTION_NONE


func _地图宽() -> int:
	return 控制器.bridge.TerrainWidth if 控制器.bridge.TerrainWidth > 0 else 控制器.bridge.GridWidth


func _地图高() -> int:
	return 控制器.bridge.TerrainHeight if 控制器.bridge.TerrainHeight > 0 else 控制器.bridge.GridHeight


## 按住 Shift 时把当前指令排到单位指令队列末尾（多段路点/边打边补）；不按则覆盖当前指令。
func _排队() -> bool:
	return Input.is_key_pressed(KEY_SHIFT)


## 世界视图右键：把点击格与拾取目标交给统一指令入口。
func 下达右键指令(position: Vector2) -> void:
	_下达指令(控制器.光标.格坐标(position), 控制器.光标.拾取(position, false))


## 小地图右键：把点击格当作世界指令目标，语义与世界视图右键一致。
## 放置/待定动作时与主视图右键一样先取消，不误下指令。
func 小地图下达指令(world_position: Vector2) -> void:
	if _pending_action != 战斗判定.ACTION_NONE:
		取消待命动作()
		return
	if 控制器.建造.正在放置():
		控制器.建造.取消放置()
		return
	var cell := Vector2i(
		clampi(floori(world_position.x), 0, maxi(0, _地图宽() - 1)),
		clampi(floori(world_position.y), 0, maxi(0, _地图高() - 1)))
	_下达指令(cell, 控制器.光标.拾取格目标(cell))


func _下达指令(cell: Vector2i, target: Dictionary) -> void:
	if 控制器.selection.ids.is_empty():
		return
	var selected_building = 控制器.单选建筑()
	if not selected_building.is_empty():
		_set_rally(selected_building, cell, target)
		return
	var unit_ids = 控制器.选中可指挥单位编号()
	if unit_ids.is_empty():
		return
	if not target.is_empty() and _is_foundation_target(target):
		_下达建造(
			unit_ids, int(target["id"]), Vector2i(int(target["x"]), int(target["y"])), _排队())
		return
	if not target.is_empty():
		var kind: int = target["kind"]
		if kind == 控制器.资源种类:
			var villagers: Array = []
			for id in unit_ids:
				if 控制器.编号种类(id) == 控制器.村民种类:
					villagers.append(id)
			if not villagers.is_empty():
				控制器.bridge.采集单位(villagers, int(target["id"]), _排队())
				控制器.闪烁标记(cell, Color(1.0, 0.85, 0.3))
				控制器.hud.set_notice(控制器.tr("村民前往采集"))
			_移动单位(_without_ids(unit_ids, villagers), cell, _排队())
			return
		if kind == 控制器.猎动物种类:
			var drivers: Array = []
			for id in unit_ids:
				if 控制器.编号种类(id) == 控制器.村民种类:
					drivers.append(id)
			if not drivers.is_empty():
				# 目的地留空交由模拟层选最近城镇中心：羊鹿被赶回并自动采集，野猪被激怒后追来。
				控制器.bridge.DriveUnits(drivers, int(target["id"]), -1, -1)
				控制器.闪烁标记(cell, Color(0.95, 0.8, 0.45))
				控制器.hud.set_notice(控制器.tr("村民前往驱赶动物"))
				return
		if _is_trade_stop(target) and _all_trade_units(unit_ids):
			for id in unit_ids:
				控制器.bridge.TradeRouteToTarget(int(id), int(target["id"]))
			控制器.闪烁标记(cell, Color(1.0, 0.9, 0.4))
			控制器.hud.set_notice(控制器.tr("已下达贸易路线，商队将在本队码头/市场与目标之间往返产金"))
			return
		if int(target["team"]) != 控制器.本方队伍:
			控制器.bridge.攻击单位(unit_ids, int(target["id"]), _排队())
			控制器.闪烁标记(cell, Color(1.0, 0.35, 0.3))
			控制器.hud.set_notice(控制器.tr("已下达攻击指令"))
			return
		# 可驻军建筑与可搭载步兵的冲车都带驻军容量：冲车在快照里仍是单位种类。
		if (kind == 控制器.建筑种类 or kind == 控制器.单位种类) and int(target.get("garrison_capacity", 0)) > 0:
			if _garrison_into_building(unit_ids, int(target["id"]), cell):
				return
		if kind == 控制器.运输船种类 and _load_onto_transport(unit_ids, int(target["id"]), cell):
			return
	_移动单位(unit_ids, cell, _排队())


func _garrison_into_building(unit_ids: Array, building_id: int, cell: Vector2i) -> bool:
	var garrisoners: Array = []
	for id in unit_ids:
		if 控制器.编号种类(id) == 控制器.运输船种类:
			continue
		if 控制器.bridge.CanGarrisonUnit(int(id), building_id):
			garrisoners.append(id)
	if garrisoners.is_empty():
		控制器.hud.set_notice(控制器.tr("无法驻军：建筑已满或单位不可驻军"))
		return true
	控制器.bridge.GarrisonUnits(PackedInt64Array(garrisoners), building_id)
	控制器.闪烁标记(cell, Color(0.85, 0.75, 0.35))
	控制器.hud.set_notice(控制器.tr("已下达驻军指令"))
	return true


func 释放驻军(building_id: int) -> void:
	控制器.bridge.UngarrisonBuilding(building_id)
	控制器.hud.set_notice(控制器.tr("已下达放出驻军指令"))


## 城门三态走已有 IssueToggleGate 链路：0 关 / 1 开 / 2 锁，按钮高亮由下次快照刷新。
func 设置城门状态(gate_id: int, state: int) -> void:
	var 名称 := ["关闭", "开启", "上锁"]
	if state < 0 or state >= 名称.size():
		return
	控制器.bridge.SetGateState(PackedInt64Array([gate_id]), state)
	控制器.hud.set_notice(控制器.tr("已下达城门%s指令") % 控制器.tr(str(名称[state])))


func _load_onto_transport(unit_ids: Array, ship_id: int, cell: Vector2i) -> bool:
	var loaders: Array = []
	for id in unit_ids:
		if 控制器.编号种类(id) == 控制器.运输船种类:
			continue
		if 控制器.bridge.CanTransportLoad(int(id), ship_id):
			loaders.append(id)
	if loaders.is_empty():
		控制器.hud.set_notice(控制器.tr("无法登船：需靠岸或临码头，且船上有空位"))
		return true
	控制器.bridge.LoadTransport(PackedInt64Array(loaders), ship_id)
	var tracked: Array = _loaded_by_ship.get(ship_id, [])
	for id in loaders:
		if not tracked.has(id):
			tracked.append(id)
	_loaded_by_ship[ship_id] = tracked
	控制器.闪烁标记(cell, Color(0.45, 0.85, 1.0))
	控制器.hud.set_notice(控制器.tr("已下达登船指令"))
	return true


func 卸下运输船(ship_id: int) -> void:
	控制器.bridge.UnloadTransport(ship_id)
	for id in _loaded_by_ship.get(ship_id, []):
		if not _restore_selection.has(id):
			_restore_selection.append(id)
	控制器.hud.set_notice(控制器.tr("已下达卸载指令"))


func 恢复待恢复选择() -> void:
	if _restore_selection.is_empty():
		return
	var remaining: Array = []
	for id in _restore_selection:
		if 控制器.实体.有编号(int(id)):
			控制器.selection.add_id(int(id))
		else:
			remaining.append(id)
	_restore_selection = remaining


func _set_rally(building: Dictionary, cell: Vector2i, target: Dictionary) -> void:
	var target_id := int(target["id"]) if not target.is_empty() else -1
	控制器.bridge.SetRally(int(building["id"]), cell.x, cell.y, target_id)
	控制器.闪烁标记(cell, Color(0.4, 1.0, 0.5))
	控制器.hud.set_notice(控制器.tr("已设置集结点"))


func _移动单位(编号列表: Array, 格坐标: Vector2i, 排队: bool) -> void:
	if 编号列表.is_empty():
		return
	var 全军事 := 编号列表.size() >= 2
	if 全军事:
		for 编号 in 编号列表:
			if 控制器.编号种类(编号) != 控制器.单位种类 or 控制器.编号队伍(编号) != 控制器.本方队伍:
				全军事 = false
				break
	# 编队移动复用 Queue 字段承载阵型序号，暂不接 Shift 排队；非编队逐单位下发的移动才透传排队标记。
	if 全军事:
		阵型.下达移动(控制器.bridge, _阵型, 编号列表, 格坐标, 控制器.bridge.TerrainWidth, 控制器.bridge.TerrainHeight)
	else:
		for 编号 in 编号列表:
			控制器.bridge.移动单位(PackedInt64Array([编号]), 格坐标.x, 格坐标.y, 排队)
	控制器.闪烁标记(格坐标, Color(0.4, 1.0, 0.5))
	控制器.hud.set_notice(控制器.tr("已排队移动指令") if 排队 else 控制器.tr("已下达移动指令"))


func _without_ids(ids: Array, removed: Array) -> Array:
	var result: Array = []
	for id in ids:
		if not removed.has(id):
			result.append(id)
	return result


func _is_trade_kind(kind: int) -> bool:
	return kind == 控制器.贸易车种类 or kind == 控制器.贸易船种类


func _all_trade_units(unit_ids: Array) -> bool:
	if unit_ids.is_empty():
		return false
	for id in unit_ids:
		if not _is_trade_kind(控制器.编号种类(id)):
			return false
	return true


## 可作贸易终点的完工市场或码头；起点与域由模拟层按商队类型自动判定。
func _is_trade_stop(entry: Dictionary) -> bool:
	if int(entry["kind"]) != 控制器.建筑种类:
		return false
	if int(entry["building_state"]) != 控制器.完工状态:
		return false
	var building_type := int(entry["building_type"])
	return building_type == 控制器.市场建筑 or building_type == 控制器.码头建筑


func _is_foundation_target(entry: Dictionary) -> bool:
	if int(entry["kind"]) != 控制器.建筑种类:
		return false
	if int(entry["team"]) != 控制器.本方队伍:
		return false
	return int(entry["building_state"]) == 控制器.地基状态


func _下达建造(编号列表: Array, 地基: int, 格坐标: Vector2i, 排队: bool) -> void:
	var villagers: Array = []
	for 编号 in 编号列表:
		if 控制器.编号种类(编号) == 控制器.村民种类:
			villagers.append(编号)
	if villagers.is_empty():
		var nearest = 控制器.bridge.NearestAvailableVillager(格坐标.x, 格坐标.y)
		if nearest >= 0:
			villagers.append(nearest)
	if villagers.is_empty():
		控制器.hud.set_notice(控制器.tr("缺少可用村民施工"))
		return
	控制器.bridge.建造单位(PackedInt64Array(villagers), 地基, 排队)
	控制器.hud.set_notice(控制器.tr("村民前往施工"))


# —— 待命动作 ——

func 开始待命动作(action: int) -> void:
	match action:
		战斗判定.ACTION_ATTACK_MOVE:
			_begin_pending_action(action, "攻击移动：左键选择目标点，右键或 Esc 取消")
		战斗判定.ACTION_PATROL:
			_begin_pending_action(action, "巡逻：左键选择目标点，右键或 Esc 取消")
		战斗判定.ACTION_GUARD:
			_begin_pending_action(action, "守卫：左键选择守卫目标，右键或 Esc 取消")
		战斗判定.ACTION_REPAIR:
			_begin_pending_action(action, "修理：左键选择受损友方建筑或可修理单位，右键或 Esc 取消")
		战斗判定.ACTION_HEAL:
			_begin_pending_action(action, "治疗：左键选择受损友军或建筑，右键或 Esc 取消")
		战斗判定.ACTION_CONVERT:
			var 提示 := "招降：左键选择敌方单位，右键或 Esc 取消"
			if 控制器.bridge.可招降僧侣() and 控制器.bridge.CanConvertBuildings():
				提示 = "招降：左键选择敌方单位、敌方僧侣或已完工建筑，右键或 Esc 取消"
			elif 控制器.bridge.可招降僧侣():
				提示 = "招降：左键选择敌方单位或敌方僧侣，右键或 Esc 取消"
			elif 控制器.bridge.CanConvertBuildings():
				提示 = "招降：左键选择敌方单位或已完工建筑，右键或 Esc 取消"
			_begin_pending_action(action, 提示)
		战斗判定.ACTION_PICKUP_RELIC:
			_begin_pending_action(action, "拾取圣物：左键选择地面圣物，右键或 Esc 取消")
		战斗判定.ACTION_DEPOSIT_RELIC:
			_begin_pending_action(action, "存放圣物：左键选择己方修道院，右键或 Esc 取消")
		战斗判定.ACTION_ATTACK_GROUND:
			if _selected_siege_ids().is_empty():
				控制器.hud.set_notice(控制器.tr("攻击地面只能由投石车或投石机执行"))
				return
			_begin_pending_action(action, "攻击地面：左键选择落点，右键或 Esc 取消")


func _selected_siege_ids() -> Array:
	var result: Array = []
	for id in 控制器.选中可指挥单位编号():
		var 兵种类 = 控制器.编号兵种(id)
		if 兵种类 == 控制器.投石车兵种 or 兵种类 == 控制器.投石机兵种:
			result.append(id)
	return result


func _selected_monk_ids() -> Array:
	var result: Array = []
	for id in 控制器.选中可指挥单位编号():
		if 控制器.编号种类(id) == 控制器.僧侣种类:
			result.append(id)
	return result


func _selected_relic_carrier_ids() -> Array:
	var result: Array = []
	for id in _selected_monk_ids():
		if 控制器.bridge.MonkCarriesRelic(int(id)):
			result.append(id)
	return result


func 可治疗(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry.get("team", -1)) != 控制器.本方队伍:
		return false
	var max_hp := int(entry.get("max_hp", 0))
	if max_hp <= 0:
		return false
	return int(entry.get("hp", 0)) < max_hp


func 可招降(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry.get("team", -1)) == 控制器.本方队伍:
		return false
	if int(entry.get("max_hp", 0)) <= 0:
		return false
	if int(entry.get("kind", -1)) == 控制器.建筑种类:
		if not 控制器.bridge.CanConvertBuildings():
			return false
		return int(entry.get("building_state", -1)) == 控制器.完工状态
	if int(entry.get("kind", -1)) == 控制器.僧侣种类:
		return 控制器.bridge.可招降僧侣()
	return true


## 修道院完工时自身挂载圣物槽，因此己方已完工修道院或独立圣物槽都可作为存放点。
func 可存放圣物(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry.get("kind", -1)) == 控制器.圣物槽种类:
		return int(entry.get("team", -1)) == 控制器.本方队伍
	if int(entry.get("kind", -1)) != 控制器.建筑种类:
		return false
	if int(entry.get("team", -1)) != 控制器.本方队伍:
		return false
	if int(entry.get("building_type", -1)) != 控制器.修道院建筑:
		return false
	return int(entry.get("building_state", -1)) == 控制器.完工状态


func 可修理(entry: Dictionary) -> bool:
	if entry.is_empty():
		return false
	if int(entry["team"]) != 控制器.本方队伍:
		return false
	if int(entry["hp"]) >= int(entry["max_hp"]):
		return false
	if int(entry["kind"]) == 控制器.建筑种类:
		return int(entry["building_state"]) == 控制器.完工状态
	return 控制器.bridge.UnitRepairable(int(entry["unit_type"]))


func _begin_pending_action(action: int, hint: String) -> void:
	if 控制器.选中可指挥单位编号().is_empty():
		return
	_pending_action = action
	控制器.hud.set_command_hint(hint)
	Input.set_default_cursor_shape(Input.CURSOR_CROSS)


func 确认待命动作(position: Vector2) -> void:
	var ids = 控制器.选中可指挥单位编号()
	if ids.is_empty():
		取消待命动作()
		return
	var cell = 控制器.光标.格坐标(position)
	var target = 控制器.光标.拾取(position, false)
	match _pending_action:
		战斗判定.ACTION_ATTACK_MOVE:
			if cell.x < 0:
				return
			控制器.bridge.攻击移动单位(PackedInt64Array(ids), cell.x, cell.y, _排队())
			控制器.闪烁标记(cell, Color(1.0, 0.35, 0.3))
			控制器.hud.set_notice(控制器.tr("已下达攻击移动指令"))
		战斗判定.ACTION_PATROL:
			if cell.x < 0:
				return
			var center = 控制器.选择中心()
			控制器.bridge.巡逻单位(
				PackedInt64Array(ids), floori(center.x), floori(center.z), cell.x, cell.y, _排队())
			控制器.闪烁标记(cell, Color(0.45, 0.85, 1.0))
			控制器.hud.set_notice(控制器.tr("已下达巡逻指令"))
		战斗判定.ACTION_GUARD:
			if target.is_empty():
				控制器.hud.set_notice(控制器.tr("请选择要守卫的目标"))
				return
			控制器.bridge.守卫单位(PackedInt64Array(ids), int(target["id"]), _排队())
			控制器.hud.set_notice(控制器.tr("已下达守卫指令"))
		战斗判定.ACTION_REPAIR:
			if not 可修理(target):
				控制器.hud.set_notice(控制器.tr("请选择受损的友方建筑或可修理单位"))
				return
			var villagers: Array = []
			for id in ids:
				if 控制器.编号种类(id) == 控制器.村民种类:
					villagers.append(id)
			if villagers.is_empty():
				控制器.hud.set_notice(控制器.tr("只有村民可以修理"))
				return
			控制器.bridge.修理单位(PackedInt64Array(villagers), int(target["id"]), _排队())
			控制器.hud.set_notice(控制器.tr("已下达修理指令"))
		战斗判定.ACTION_HEAL:
			if not 可治疗(target):
				控制器.hud.set_notice(控制器.tr("请选择受损的友军或友方建筑"))
				return
			var healers := _selected_monk_ids()
			if healers.is_empty():
				控制器.hud.set_notice(控制器.tr("只有僧侣可以治疗"))
				return
			控制器.bridge.HealUnits(PackedInt64Array(healers), int(target["id"]))
			控制器.hud.set_notice(控制器.tr("已下达治疗指令"))
		战斗判定.ACTION_CONVERT:
			if not 可招降(target):
				控制器.hud.set_notice(控制器.tr("请选择可招降的敌方目标"))
				return
			var converters := _selected_monk_ids()
			if converters.is_empty():
				控制器.hud.set_notice(控制器.tr("只有僧侣可以招降"))
				return
			控制器.bridge.ConvertUnits(PackedInt64Array(converters), int(target["id"]))
			控制器.hud.set_notice(控制器.tr("已下达招降指令"))
		战斗判定.ACTION_PICKUP_RELIC:
			if target.is_empty() or int(target["kind"]) != 控制器.圣物种类:
				控制器.hud.set_notice(控制器.tr("请选择地面上的圣物"))
				return
			var pickers := _selected_monk_ids()
			if pickers.is_empty():
				控制器.hud.set_notice(控制器.tr("只有僧侣可以拾取圣物"))
				return
			控制器.bridge.PickupRelicUnits(PackedInt64Array(pickers), int(target["id"]))
			控制器.hud.set_notice(控制器.tr("已下达拾取圣物指令"))
		战斗判定.ACTION_DEPOSIT_RELIC:
			if not 可存放圣物(target):
				控制器.hud.set_notice(控制器.tr("请选择己方已完工的修道院"))
				return
			var depositors := _selected_relic_carrier_ids()
			if depositors.is_empty():
				控制器.hud.set_notice(控制器.tr("所选僧侣未携带圣物"))
				return
			控制器.bridge.DepositRelicUnits(PackedInt64Array(depositors), int(target["id"]))
			控制器.hud.set_notice(控制器.tr("已下达存放圣物指令"))
		战斗判定.ACTION_ATTACK_GROUND:
			if cell.x < 0:
				return
			var siege_ids := _selected_siege_ids()
			if siege_ids.is_empty():
				控制器.hud.set_notice(控制器.tr("攻击地面只能由投石车或投石机执行"))
				return
			控制器.bridge.AttackGroundUnits(PackedInt64Array(siege_ids), cell.x, cell.y)
			控制器.闪烁标记(cell, Color(1.0, 0.55, 0.2))
			控制器.hud.set_notice(控制器.tr("已下达攻击地面指令"))
	取消待命动作()


func 取消待命动作() -> void:
	_pending_action = 战斗判定.ACTION_NONE
	控制器.hud.clear_placement_hint()
	Input.set_default_cursor_shape(Input.CURSOR_ARROW)


func 停止单位() -> void:
	var ids = 控制器.选中可指挥单位编号()
	if ids.is_empty():
		return
	控制器.bridge.StopUnits(PackedInt64Array(ids))
	控制器.hud.set_notice(控制器.tr("已下达停止指令"))


func 返回工作() -> void:
	var ids = 控制器.选中可指挥单位编号()
	if ids.is_empty():
		return
	控制器.bridge.StopUnits(PackedInt64Array(ids))
	控制器.hud.set_notice(控制器.tr("已解除当前任务，返回警戒状态"))
	取消待命动作()


# —— 阵型 ——

const STANCE_NAMES := ["进攻", "防御", "坚守", "不还击"]


## 姿态循环：取首个选中军事单位的当前姿态，整队切到下一档，四档依次循环。
func 切换战斗姿态() -> void:
	var 军事单位 := _选择军事单位()
	if 军事单位.is_empty():
		return
	var 首单位下标: int = 控制器.实体.编号下标(军事单位[0])
	var 当前姿态 := clampi(
		int(控制器.实体.条目(首单位下标).get("stance", 0)), 0, STANCE_NAMES.size() - 1)
	var 下一姿态 := (当前姿态 + 1) % STANCE_NAMES.size()
	控制器.bridge.SetStance(PackedInt64Array(军事单位), 下一姿态)
	控制器.hud.set_notice(控制器.tr("战斗姿态：%s") % 控制器.tr(str(STANCE_NAMES[下一姿态])))


func 应用阵型(formation: int) -> void:
	var names: Array = GameHud.FORMATION_NAMES
	if formation < 0 or formation >= names.size():
		return
	var 军事单位 := _选择军事单位()
	if 军事单位.is_empty():
		控制器.hud.set_notice(控制器.tr("阵型：%s（仅对军事单位生效）") % 控制器.tr(str(names[formation])))
		return
	_阵型 = formation
	if 军事单位.size() < 2:
		控制器.hud.set_notice(控制器.tr("阵型：%s（需多个军事单位才显现）") % 控制器.tr(str(names[formation])))
		return
	var 中心格 := _单位中心格(军事单位)
	阵型.下达移动(控制器.bridge, _阵型, 军事单位, 中心格, 控制器.bridge.TerrainWidth, 控制器.bridge.TerrainHeight)
	控制器.闪烁标记(中心格, Color(0.4, 0.8, 1.0))
	控制器.hud.set_notice(控制器.tr("阵型：%s（%d 个单位已重新排列）") % [控制器.tr(str(names[formation])), 军事单位.size()])


func _选择军事单位() -> Array:
	var ids: Array = []
	for id in 控制器.selection.ids:
		if 控制器.编号种类(id) == 控制器.单位种类 and 控制器.编号队伍(id) == 控制器.本方队伍:
			ids.append(id)
	return ids


func _单位中心格(ids: Array) -> Vector2i:
	var 累计 := Vector2.ZERO
	for id in ids:
		累计 += 控制器.编号坐标(id)
	var 中心 := 累计 / float(ids.size())
	return Vector2i(roundi(中心.x), roundi(中心.y))


# —— 删除 ——

func 删除选择() -> void:
	if 控制器.selection.ids.is_empty():
		return
	var unit_ids: Array = []
	var building_ids: Array = []
	for id in 控制器.selection.ids:
		var 下标 = 控制器.实体.编号下标(id)
		if 下标 < 0 or 控制器.实体.阵营(下标) != 控制器.本方队伍:
			continue
		if 控制器.实体.类别(下标) == 控制器.建筑种类:
			building_ids.append(id)
		else:
			unit_ids.append(id)
	if unit_ids.is_empty() and building_ids.is_empty():
		return
	取消待命动作()
	# 单位删除无不可逆风险；建筑（含地基）弹二次确认，防止误删。
	if building_ids.is_empty():
		控制器.bridge.DeleteEntities(PackedInt64Array(unit_ids))
		控制器.hud.set_notice(控制器.tr("已下令删除所选单位"))
		return
	_confirm_delete(unit_ids, building_ids)


## 建筑删除的二次确认：确认后一次性提交单位与建筑的删除指令。
func _confirm_delete(unit_ids: Array, building_ids: Array) -> void:
	if _delete_dialog == null:
		_delete_dialog = ConfirmationDialog.new()
		_delete_dialog.title = 控制器.tr("确认删除")
		_delete_dialog.ok_button_text = 控制器.tr("删除")
		_delete_dialog.cancel_button_text = 控制器.tr("取消")
		_delete_dialog.confirmed.connect(_on_delete_confirmed)
		控制器.add_child(_delete_dialog)
	_pending_delete_units = unit_ids
	_pending_delete_buildings = building_ids
	_delete_dialog.dialog_text = 控制器.tr("删除后不可撤销：%d 座建筑、%d 个单位。地基将按剩余进度退款。") % [
		building_ids.size(), unit_ids.size(),
	]
	_delete_dialog.popup_centered()


func _on_delete_confirmed() -> void:
	var ids: Array = []
	ids.append_array(_pending_delete_units)
	ids.append_array(_pending_delete_buildings)
	if not ids.is_empty():
		控制器.bridge.DeleteEntities(PackedInt64Array(ids))
		控制器.hud.set_notice(控制器.tr("已下令删除所选目标"))
	_pending_delete_units = []
	_pending_delete_buildings = []
