extends RefCounted
## 生产队列面板：选中单座己方建筑时展示队首进度与排队项，并允许取消退款。

const PROD_NONE := -1000000

var _hud
var _production_signature = ""
var _production_building_id = -1


func _init(hud) -> void:
	_hud = hud


## 生产队列区：只在选中单座己方建筑时出现，展示队首进度与排队项，并允许取消退款。
func 更新(selection: Array, my_team: int) -> void:
	var building_id = -1
	var entry: Dictionary = {}
	if selection.size() == 1:
		entry = selection[0]
		if int(entry["kind"]) == _hud._kind_building and int(entry["team"]) == my_team:
			building_id = int(entry["id"])
	var items: Array = _队列项(entry, building_id)
	var show_queue = not items.is_empty()
	(_hud.get_node("%ProductionTitle") as Control).visible = show_queue
	(_hud.get_node("%ProductionCurrentRow") as Control).visible = show_queue
	(_hud.get_node("%ProductionQueueRow") as Control).visible = show_queue and items.size() > 1
	_production_building_id = building_id if show_queue else -1
	var signature = "%d:%s" % [building_id if show_queue else -1, _队列槽签名(items)]
	if signature != _production_signature:
		_production_signature = signature
		_重建队列按钮(items)
	if not show_queue:
		return
	var current: Dictionary = items[0]
	var total = int(current["ticks_total"])
	var left = int(current["ticks_left"])
	var 进度 = _hud.get_node("%ProductionProgress") as ProgressBar
	进度.max_value = maxi(1, total)
	进度.value = clampi(total - left, 0, total)
	(_hud.get_node("%ProductionCurrentLabel") as Label).text = tr("%s · 剩余 %d 秒") % [
		_队列项名称(int(current["unit_type"])), ceili(left / 30.0),
	]


## 本地对局读权威世界拿完整队列；联机只剩快照，退回队首进度 + 通用排队槽位。
func _队列项(entry: Dictionary, building_id: int) -> Array:
	var items: Array = _hud._bridge.ProductionQueue(building_id) if building_id >= 0 else []
	if not items.is_empty():
		return items
	return _快照队列项(entry)


func _快照队列项(entry: Dictionary) -> Array:
	if entry.is_empty():
		return []
	var items: Array = []
	var current = int(entry.get("prod_unit", PROD_NONE))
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


func _队列项名称(unit_type: int) -> String:
	return tr("排队中") if unit_type == PROD_NONE else _hud._bridge.UnitName(unit_type)


func _队列槽签名(items: Array) -> String:
	var parts: PackedStringArray = []
	for item: Dictionary in items:
		parts.append("%d=%d" % [int(item["slot"]), int(item["unit_type"])])
	return ",".join(parts)


func _重建队列按钮(items: Array) -> void:
	var 行 = _hud.get_node("%ProductionQueueRow") as Control
	for child in 行.get_children():
		行.remove_child(child)
		child.queue_free()
	for index in range(1, items.size()):
		var item: Dictionary = items[index]
		var button = Button.new()
		button.text = tr("%s（排队）") % _队列项名称(int(item["unit_type"]))
		button.tooltip_text = tr("点击取消并退还资源")
		button.pressed.connect(_on_队列槽按下.bind(int(item["slot"])))
		行.add_child(button)


func 取消队首() -> void:
	if _production_building_id >= 0:
		_hud.production_cancel_requested.emit(_production_building_id, 0)


func _on_队列槽按下(slot: int) -> void:
	if _production_building_id >= 0:
		_hud.production_cancel_requested.emit(_production_building_id, slot)
