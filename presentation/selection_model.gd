class_name SelectionModel
extends RefCounted

var ids: Array[int] = []
var 版本 := 0

var _groups: Dictionary = {}


func clear() -> void:
	ids.clear()
	版本 += 1


func set_ids(values: Array) -> void:
	ids.clear()
	for value in values:
		add_id(int(value))
	版本 += 1


func add_id(value: int) -> void:
	if not ids.has(value):
		ids.append(value)
		版本 += 1


func has_id(value: int) -> bool:
	return ids.has(value)


func prune(alive: Dictionary) -> void:
	var kept: Array[int] = []
	for id in ids:
		if alive.has(id):
			kept.append(id)
	ids = kept
	版本 += 1


## 用谓词判断存活，避免为全部实体构造 id 字典。
func 剔除不存在的(存在: Callable) -> void:
	var kept: Array[int] = []
	for id in ids:
		if 存在.call(id):
			kept.append(id)
	ids = kept
	版本 += 1


func assign_group(number: int, group_ids: Array) -> void:
	_groups[number] = group_ids.duplicate()


func group_ids(number: int) -> Array[int]:
	var result: Array[int] = []
	if _groups.has(number):
		result.assign(_groups[number])
	return result


func group_assignments() -> Dictionary:
	var result: Dictionary = {}
	for number in _groups:
		for entity_id in _groups[number]:
			result[int(entity_id)] = int(number)
	return result
