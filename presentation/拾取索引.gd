class_name 拾取索引
extends RefCounted

## 世界空间分桶：单位按中心格登记，建筑按占地范围登记。
## 查询只遍历鼠标附近的格子，使悬停候选数与全图实体总数解耦。

const 格尺寸 := 2.0

var _桶: Dictionary = {}
var _登记数量 := 0


func 重建(实体: 实体列, 目标类别: Array, 建筑类别: int) -> void:
	_桶.clear()
	_登记数量 = 0
	for 下标 in 实体.数量():
		var 类别 := 实体.类别(下标)
		if not (类别 in 目标类别):
			continue
		_登记数量 += 1
		if 类别 == 建筑类别:
			var 宽 := float(maxi(1, 实体.占地宽(下标)))
			var 高 := float(maxi(1, 实体.占地高(下标)))
			var 中心横 := 实体.横坐标(下标) - 0.5 + 宽 * 0.5
			var 中心纵 := 实体.纵坐标(下标) - 0.5 + 高 * 0.5
			var 半宽 := 宽 * 0.5 + 1.0
			var 半高 := 高 * 0.5 + 1.0
			_登记范围(下标, 中心横 - 半宽, 中心纵 - 半高, 中心横 + 半宽, 中心纵 + 半高)
		else:
			_登记桶(下标, floori(实体.横坐标(下标) / 格尺寸), floori(实体.纵坐标(下标) / 格尺寸))


func 登记数量() -> int:
	return _登记数量


func 候选(横: float, 纵: float, 半径: float) -> Array:
	var 结果: Array = []
	var 已见 := {}
	for 格纵 in range(floori((纵 - 半径) / 格尺寸), floori((纵 + 半径) / 格尺寸) + 1):
		for 格横 in range(floori((横 - 半径) / 格尺寸), floori((横 + 半径) / 格尺寸) + 1):
			for 下标 in _桶.get(Vector2i(格横, 格纵), []):
				if not 已见.has(下标):
					已见[下标] = true
					结果.append(下标)
	return 结果


func _登记范围(下标: int, 最小横: float, 最小纵: float, 最大横: float, 最大纵: float) -> void:
	for 格纵 in range(floori(最小纵 / 格尺寸), floori(最大纵 / 格尺寸) + 1):
		for 格横 in range(floori(最小横 / 格尺寸), floori(最大横 / 格尺寸) + 1):
			_登记桶(下标, 格横, 格纵)


func _登记桶(下标: int, 格横: int, 格纵: int) -> void:
	var 键 := Vector2i(格横, 格纵)
	var 桶: Array = _桶.get(键, [])
	桶.append(下标)
	_桶[键] = 桶
