class_name 建造放置
extends RefCounted

## 建造与放置职责：放置预览、确认/取消、地基与施工村民关联。

var 控制器
var _placing_type := -1
var _hover_cell := Vector2i(-1, -1)
var _pending_constructions: Array = []


func 初始化(控制节点) -> void:
	控制器 = 控制节点


func 正在放置() -> bool:
	return _placing_type >= 0


## 放置预览：跟随鼠标显示占地与可否建造，固定十字光标。返回是否处于放置态。
func 处理放置预览(mouse_position: Vector2) -> bool:
	if _placing_type < 0:
		return false
	控制器.光标.失效悬停()
	控制器.hud.hide_unit_tooltip()
	_hover_cell = 控制器.光标.格坐标(mouse_position)
	控制器.world_view.show_placement(
		_placing_type, _hover_cell.x, _hover_cell.y,
		控制器.bridge.CanPlaceBuilding(_placing_type, _hover_cell.x, _hover_cell.y))
	控制器.光标.应用光标(战斗判定.光标_十字)
	return true


func _start_placement(building_type: int) -> void:
	_placing_type = building_type
	控制器.hud.set_placement_hint(控制器.bridge.BuildingName(building_type))
	Input.set_default_cursor_shape(Input.CURSOR_CROSS)
	var mouse = 控制器.get_viewport().get_mouse_position()
	_hover_cell = 控制器.光标.格坐标(mouse)
	控制器.world_view.show_placement(building_type, _hover_cell.x, _hover_cell.y, false)


func _confirm_placement() -> void:
	var cell = 控制器.光标.格坐标(控制器.get_viewport().get_mouse_position())
	if 控制器.bridge.CanPlaceBuilding(_placing_type, cell.x, cell.y):
		var villagers = 控制器._selected_villager_ids()
		if villagers.is_empty():
			var nearest = 控制器.bridge.NearestAvailableVillager(cell.x, cell.y)
			if nearest >= 0:
				villagers.append(nearest)
		控制器.bridge.PlaceBuilding(_placing_type, cell.x, cell.y)
		_pending_constructions.append({
			"cell": cell,
			"building_type": _placing_type,
			"villagers": villagers,
			"deadline": Time.get_ticks_msec() + 5000,
		})
		控制器.hud.set_notice("已下达建造指令")
		控制器._flash(cell, Color(0.5, 0.8, 1.0))
	else:
		控制器.hud.set_notice("该位置无法建造")
	_cancel_placement()


func _cancel_placement() -> void:
	_placing_type = -1
	控制器.world_view.hide_placement()
	控制器.hud.clear_placement_hint()
	Input.set_default_cursor_shape(Input.CURSOR_ARROW)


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
			var nearest = 控制器.bridge.NearestAvailableVillager(cell.x, cell.y)
			if nearest >= 0 and not claimed.has(nearest):
				villagers.append(nearest)
		if villagers.is_empty():
			remaining.append(pending)
			continue
		for id in villagers:
			claimed[id] = true
		控制器.bridge.ConstructUnits(PackedInt64Array(villagers), int(entry["id"]))
		控制器.hud.set_notice("村民前往施工")
	_pending_constructions = remaining


func _find_pending_foundation(pending: Dictionary) -> Dictionary:
	var cell: Vector2i = pending["cell"]
	var building_type: int = pending["building_type"]
	for 下标 in 控制器._实体.数量():
		if 控制器._实体.类别(下标) != 控制器._kind_building or 控制器._实体.阵营(下标) != 控制器._my_team:
			continue
		if 控制器._实体.建筑类型(下标) != building_type:
			continue
		if 控制器._实体.建筑状态(下标) != 控制器._state_foundation:
			continue
		if int(控制器._实体.横坐标(下标)) != cell.x or int(控制器._实体.纵坐标(下标)) != cell.y:
			continue
		return 控制器._实体.条目(下标)
	return {}
