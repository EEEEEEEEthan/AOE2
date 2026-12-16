class_name 实体列
extends RefCounted

## 快照列视图：只持有后端 ProjectBatch 的 Packed 列引用，按下标读取字段。
## 不再为每个实体构造 30 字段 Dictionary；只有调用「条目」时才为个别实体组字典，
## 且名称惰性缓存，普通快照不触发任何逐实体命名。

var _桥接: GameBridge
var _数量 := 0

var _编号列 := PackedInt64Array()
var _横坐标列 := PackedFloat32Array()
var _纵坐标列 := PackedFloat32Array()
var _阵营列 := PackedInt32Array()
var _类别列 := PackedInt32Array()
var _生命值列 := PackedInt32Array()
var _生命上限列 := PackedInt32Array()
var _兵种列 := PackedInt32Array()
var _建筑类型列 := PackedInt32Array()
var _占地宽列 := PackedInt32Array()
var _占地高列 := PackedInt32Array()
var _建筑状态列 := PackedInt32Array()
var _塔等级列 := PackedInt32Array()
var _采集状态列 := PackedInt32Array()
var _携带类型列 := PackedInt32Array()
var _携带量列 := PackedInt32Array()
var _携带上限列 := PackedInt32Array()
var _资源剩余列 := PackedInt32Array()
var _移动列 := PackedInt32Array()
var _施工列 := PackedInt32Array()
var _建造进度列 := PackedFloat32Array()
var _建造总进度列 := PackedFloat32Array()
var _运输数量列 := PackedInt32Array()
var _运输容量列 := PackedInt32Array()
var _投石机状态列 := PackedInt32Array()
var _城门状态列 := PackedInt32Array()
var _驻军数量列 := PackedInt32Array()
var _驻军容量列 := PackedInt32Array()
var _生产兵种列 := PackedInt64Array()
var _生产剩余列 := PackedInt64Array()
var _生产总列 := PackedInt64Array()
var _生产队列列 := PackedInt64Array()
var _生产循环列 := PackedInt64Array()
var _攻击列 := PackedInt32Array()
var _近战护甲列 := PackedInt32Array()
var _穿刺护甲列 := PackedInt32Array()
var _攻城护甲列 := PackedInt32Array()
var _最小射程列 := PackedInt32Array()
var _最大射程列 := PackedInt32Array()
var _冷却列 := PackedInt32Array()
var _移速列 := PackedFloat32Array()
var _视距列 := PackedFloat32Array()
var _研究类别列 := PackedInt64Array()
var _研究目标列 := PackedInt64Array()
var _研究进度列 := PackedInt64Array()
var _研究总进度列 := PackedInt64Array()
var _集结X列 := PackedInt64Array()
var _集结Y列 := PackedInt64Array()
var _集结目标列 := PackedInt64Array()
var _姿态列 := PackedInt32Array()
var _国王列 := PackedInt32Array()

var _上次编号列 := PackedInt64Array()
var _编号到下标: Dictionary = {}
var _名称缓存: Dictionary = {}
var _条目创建次数 := 0

var _类别建筑 := 0
var _类别村民 := 0
var _类别僧侣 := 0
var _类别贸易车 := 0
var _类别贸易船 := 0
var _类别运输船 := 0
var _类别猎动物 := 0


func 设置桥接(桥接: GameBridge) -> void:
	_桥接 = 桥接
	_类别建筑 = 桥接.KindBuilding
	_类别村民 = 桥接.KindVillager
	_类别僧侣 = 桥接.KindMonk
	_类别贸易车 = 桥接.KindTradeCart
	_类别贸易船 = 桥接.KindTradeShip
	_类别运输船 = 桥接.KindTransportShip
	_类别猎动物 = 桥接.KindHuntingAnimal


func 设置批次(批次: Dictionary) -> void:
	if 批次.is_empty():
		_数量 = 0
		_编号列 = PackedInt64Array()
		_编号到下标.clear()
		return
	_数量 = int(批次["count"])
	_编号列 = 批次.get("ids", PackedInt64Array())
	_横坐标列 = 批次.get("x", PackedFloat32Array())
	_纵坐标列 = 批次.get("y", PackedFloat32Array())
	_阵营列 = 批次.get("team", PackedInt32Array())
	_类别列 = 批次.get("kind", PackedInt32Array())
	_生命值列 = 批次.get("hp", PackedInt32Array())
	_生命上限列 = 批次.get("max_hp", PackedInt32Array())
	_兵种列 = 批次.get("unit_type", PackedInt32Array())
	_建筑类型列 = 批次.get("building_type", PackedInt32Array())
	_占地宽列 = 批次.get("width", PackedInt32Array())
	_占地高列 = 批次.get("height", PackedInt32Array())
	_建筑状态列 = 批次.get("building_state", PackedInt32Array())
	_塔等级列 = 批次.get("tower_level", PackedInt32Array())
	_采集状态列 = 批次.get("gather_state", PackedInt32Array())
	_携带类型列 = 批次.get("carry_type", PackedInt32Array())
	_携带量列 = 批次.get("carry_amount", PackedInt32Array())
	_携带上限列 = 批次.get("carry_capacity", PackedInt32Array())
	_资源剩余列 = 批次.get("node_remaining", PackedInt32Array())
	_移动列 = 批次.get("moving", PackedInt32Array())
	_施工列 = 批次.get("constructing", PackedInt32Array())
	_建造进度列 = 批次.get("building_progress", PackedFloat32Array())
	_建造总进度列 = 批次.get("building_max_progress", PackedFloat32Array())
	_运输数量列 = 批次.get("transport_count", PackedInt32Array())
	_运输容量列 = 批次.get("transport_capacity", PackedInt32Array())
	_投石机状态列 = 批次.get("trebuchet_state", PackedInt32Array())
	_城门状态列 = 批次.get("gate_state", PackedInt32Array())
	_驻军数量列 = 批次.get("garrison_count", PackedInt32Array())
	_驻军容量列 = 批次.get("garrison_capacity", PackedInt32Array())
	_生产兵种列 = 批次.get("prod_unit", PackedInt64Array())
	_生产剩余列 = 批次.get("prod_ticks_left", PackedInt64Array())
	_生产总列 = 批次.get("prod_ticks_total", PackedInt64Array())
	_生产队列列 = 批次.get("prod_queue", PackedInt64Array())
	_生产循环列 = 批次.get("prod_repeat", PackedInt64Array())
	_攻击列 = 批次.get("damage", PackedInt32Array())
	_近战护甲列 = 批次.get("armor_melee", PackedInt32Array())
	_穿刺护甲列 = 批次.get("armor_pierce", PackedInt32Array())
	_攻城护甲列 = 批次.get("armor_siege", PackedInt32Array())
	_最小射程列 = 批次.get("range_min", PackedInt32Array())
	_最大射程列 = 批次.get("range_max", PackedInt32Array())
	_冷却列 = 批次.get("cooldown", PackedInt32Array())
	_移速列 = 批次.get("speed", PackedFloat32Array())
	_视距列 = 批次.get("sight", PackedFloat32Array())
	_研究类别列 = 批次.get("research_kind", PackedInt64Array())
	_研究目标列 = 批次.get("research_target", PackedInt64Array())
	_研究进度列 = 批次.get("research_progress", PackedInt64Array())
	_研究总进度列 = 批次.get("research_max_progress", PackedInt64Array())
	_集结X列 = 批次.get("rally_x", PackedInt64Array())
	_集结Y列 = 批次.get("rally_y", PackedInt64Array())
	_集结目标列 = 批次.get("rally_target", PackedInt64Array())
	_姿态列 = 批次.get("stance", PackedInt32Array())
	_国王列 = 批次.get("is_king", PackedInt32Array())
	if _编号列 != _上次编号列 or _编号到下标.size() != _数量:
		_上次编号列 = _编号列.duplicate()
		_重建编号索引()


func _重建编号索引() -> void:
	_编号到下标.clear()
	for 下标 in _数量:
		_编号到下标[int(_编号列[下标])] = 下标


func 数量() -> int:
	return _数量


func 编号下标(实体编号: int) -> int:
	return int(_编号到下标.get(实体编号, -1))


func 有编号(实体编号: int) -> bool:
	return _编号到下标.has(实体编号)


func 编号(下标: int) -> int:
	return int(_编号列[下标])


func 横坐标(下标: int) -> float:
	return _横坐标列[下标]


func 纵坐标(下标: int) -> float:
	return _纵坐标列[下标]


func 阵营(下标: int) -> int:
	return _阵营列[下标]


func 类别(下标: int) -> int:
	return _类别列[下标]


func 生命值(下标: int) -> int:
	return _生命值列[下标]


func 生命上限(下标: int) -> int:
	return _生命上限列[下标]


func 兵种(下标: int) -> int:
	return _兵种列[下标]


func 建筑类型(下标: int) -> int:
	return _建筑类型列[下标]


func 占地宽(下标: int) -> int:
	return _占地宽列[下标]


func 占地高(下标: int) -> int:
	return _占地高列[下标]


func 建筑状态(下标: int) -> int:
	return _建筑状态列[下标]


func 塔等级(下标: int) -> int:
	return _塔等级列[下标] if 下标 < _塔等级列.size() else 0


func 建造进度(下标: int) -> float:
	return _建造进度列[下标]


func 建造总进度(下标: int) -> float:
	return _建造总进度列[下标]


func 采集状态(下标: int) -> int:
	return _采集状态列[下标] if 下标 < _采集状态列.size() else 0


func 携带类型(下标: int) -> int:
	return _携带类型列[下标] if 下标 < _携带类型列.size() else -1


func 携带量(下标: int) -> int:
	return _携带量列[下标] if 下标 < _携带量列.size() else 0


func 携带上限(下标: int) -> int:
	return _携带上限列[下标] if 下标 < _携带上限列.size() else 0


func 移动中(下标: int) -> int:
	return _移动列[下标] if 下标 < _移动列.size() else 0


func 施工中(下标: int) -> int:
	return _施工列[下标] if 下标 < _施工列.size() else 0


func 运输数量(下标: int) -> int:
	return _运输数量列[下标]


func 运输容量(下标: int) -> int:
	return _运输容量列[下标]


func 投石机状态(下标: int) -> int:
	return _投石机状态列[下标] if 下标 < _投石机状态列.size() else 0


func 城门状态(下标: int) -> int:
	return _城门状态列[下标] if 下标 < _城门状态列.size() else 0


func 驻军数量(下标: int) -> int:
	return _驻军数量列[下标]


func 驻军容量(下标: int) -> int:
	return _驻军容量列[下标]


func 生产兵种(下标: int) -> int:
	return int(_生产兵种列[下标])


func 生产剩余(下标: int) -> int:
	return int(_生产剩余列[下标])


func 生产总(下标: int) -> int:
	return int(_生产总列[下标])


func 生产队列(下标: int) -> int:
	return int(_生产队列列[下标])


func 生产循环(下标: int) -> int:
	return int(_生产循环列[下标])


func 攻击(下标: int) -> int:
	return _攻击列[下标]


func 近战护甲(下标: int) -> int:
	return _近战护甲列[下标]


func 穿刺护甲(下标: int) -> int:
	return _穿刺护甲列[下标]


func 攻城护甲(下标: int) -> int:
	return _攻城护甲列[下标]


func 最小射程(下标: int) -> int:
	return _最小射程列[下标]


func 最大射程(下标: int) -> int:
	return _最大射程列[下标]


func 冷却(下标: int) -> int:
	return _冷却列[下标]


func 移速(下标: int) -> float:
	return _移速列[下标]


func 视距(下标: int) -> float:
	return _视距列[下标] if 下标 < _视距列.size() else 0.0


func 研究类别(下标: int) -> int:
	return int(_研究类别列[下标]) if 下标 < _研究类别列.size() else 0


func 研究目标(下标: int) -> int:
	return int(_研究目标列[下标]) if 下标 < _研究目标列.size() else -1


func 研究进度(下标: int) -> int:
	return int(_研究进度列[下标]) if 下标 < _研究进度列.size() else 0


func 研究总进度(下标: int) -> int:
	return int(_研究总进度列[下标]) if 下标 < _研究总进度列.size() else 0


func 集结X(下标: int) -> int:
	return int(_集结X列[下标]) if 下标 < _集结X列.size() else -1


func 集结Y(下标: int) -> int:
	return int(_集结Y列[下标]) if 下标 < _集结Y列.size() else -1


func 集结目标(下标: int) -> int:
	return int(_集结目标列[下标]) if 下标 < _集结目标列.size() else -1


func 战斗姿态(下标: int) -> int:
	return _姿态列[下标] if 下标 < _姿态列.size() else 0


func 是国王(下标: int) -> bool:
	return 下标 >= 0 and 下标 < _国王列.size() and _国王列[下标] != 0


func 条目创建次数() -> int:
	return _条目创建次数


## 为一个实体临时组装 Dictionary：只用于选中、悬停、点选命中等少量实体。
func 条目(下标: int) -> Dictionary:
	if 下标 < 0 or 下标 >= _数量:
		return {}
	_条目创建次数 += 1
	var 类别 := _类别列[下标]
	return {
		"id": int(_编号列[下标]),
		"name": _名称(下标),
		"x": _横坐标列[下标],
		"y": _纵坐标列[下标],
		"team": _阵营列[下标],
		"kind": 类别,
		"hp": _生命值列[下标],
		"max_hp": _生命上限列[下标],
		"unit_type": _兵种列[下标],
		"building_type": _建筑类型列[下标],
		"width": _占地宽列[下标],
		"height": _占地高列[下标],
		"building_state": _建筑状态列[下标],
		"node_remaining": _资源剩余列[下标] if 下标 < _资源剩余列.size() else 0,
		"tower_level": 塔等级(下标),
		"gather_state": 采集状态(下标),
		"carry_type": 携带类型(下标),
		"carry_amount": 携带量(下标),
		"carry_capacity": 携带上限(下标),
		"moving": 移动中(下标),
		"constructing": 施工中(下标),
		"building_progress": _建造进度列[下标],
		"building_max_progress": _建造总进度列[下标],
		"transport_count": _运输数量列[下标],
		"transport_capacity": _运输容量列[下标],
		"trebuchet_state": 投石机状态(下标),
		"gate_state": 城门状态(下标),
		"garrison_count": _驻军数量列[下标],
		"garrison_capacity": _驻军容量列[下标],
		"prod_unit": int(_生产兵种列[下标]),
		"prod_ticks_left": int(_生产剩余列[下标]),
		"prod_ticks_total": int(_生产总列[下标]),
		"prod_queue": int(_生产队列列[下标]),
		"prod_repeat": int(_生产循环列[下标]),
		"damage": _攻击列[下标],
		"armor_melee": _近战护甲列[下标],
		"armor_pierce": _穿刺护甲列[下标],
		"armor_siege": _攻城护甲列[下标],
		"range_min": _最小射程列[下标],
		"range_max": _最大射程列[下标],
		"cooldown": _冷却列[下标],
		"speed": _移速列[下标],
		"sight": 视距(下标),
		"research_kind": 研究类别(下标),
		"research_target": 研究目标(下标),
		"research_progress": 研究进度(下标),
		"research_max_progress": 研究总进度(下标),
		"rally_x": 集结X(下标),
		"rally_y": 集结Y(下标),
		"rally_target": 集结目标(下标),
		"stance": 战斗姿态(下标),
		"is_king": 1 if 是国王(下标) else 0,
	}


func _名称(下标: int) -> String:
	var 类别 := _类别列[下标]
	var 兵种类 := _兵种列[下标]
	var 建筑种 := _建筑类型列[下标]
	var 塔级 := 塔等级(下标)
	var 键 := ""
	if 是国王(下标):
		键 = "king"
	elif 类别 == _类别建筑:
		键 = "b%d" % 建筑种
		if 建筑种 == _桥接.BuildingTowerType:
			键 += "_t%d" % 塔级
	elif 类别 == _类别村民:
		键 = "villager:%d" % 兵种类
	elif 类别 == _类别僧侣:
		键 = "monk"
	elif 类别 == _类别贸易车:
		键 = "trade_cart"
	elif 类别 == _类别贸易船:
		键 = "trade_ship"
	elif 类别 == _类别运输船:
		键 = "transport_ship"
	else:
		键 = "u%d" % 兵种类
	if _名称缓存.has(键):
		return _名称缓存[键]
	var 名称 := "单位"
	if 是国王(下标):
		名称 = "国王"
	elif 类别 == _类别建筑:
		if 建筑种 == _桥接.BuildingTowerType:
			名称 = _桥接.TowerName(塔级)
		else:
			名称 = _桥接.BuildingName(建筑种)
	elif 类别 == _类别村民:
		名称 = _桥接.UnitName(兵种类) if 兵种类 == _桥接.UnitTypeFishingShip else "村民"
	elif 类别 == _类别僧侣:
		名称 = "僧侣"
	elif 类别 == _类别贸易车:
		名称 = "贸易车"
	elif 类别 == _类别贸易船:
		名称 = "贸易船"
	elif 类别 == _类别运输船:
		名称 = "运输船"
	elif 兵种类 >= 0:
		名称 = _桥接.UnitName(兵种类)
	elif 类别 == _类别猎动物:
		名称 = "野生动物"
	_名称缓存[键] = 名称
	return 名称
