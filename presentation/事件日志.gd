class_name 事件日志
extends RefCounted
## 统一的定位事件记录：通知流与「上一个 / 下一个事件」共用同一事件源，
## 每条包含文本、分类、世界格坐标与时间，同类事件在时间窗口内合并计数。

enum 分类 { 军事, 经济, 外交, 聊天 }

const 默认上限 := 64
const 同类合并窗口 := 1500

var _记录: Array = []
var _上限: int
var _序号 := 0


func _init(上限: int = 默认上限) -> void:
	_上限 = maxi(1, 上限)


## 追加一条事件。位置为负表示该事件没有可定位地点，仅供通知流回看。
func 追加(文本: String, 分类编号: int, 位置: Vector2 = Vector2(-1.0, -1.0), 同类键: String = "") -> Dictionary:
	var 现在 := Time.get_ticks_msec()
	var 有位置 := 位置.x >= 0.0 and 位置.y >= 0.0
	if not 同类键.is_empty() and not _记录.is_empty():
		var 末条: Dictionary = _记录[_记录.size() - 1]
		if str(末条["同类键"]) == 同类键 and 现在 - int(末条["time"]) < 同类合并窗口:
			末条["x"] = 位置.x
			末条["y"] = 位置.y
			末条["有位置"] = 有位置
			末条["time"] = 现在
			末条["合并数"] = int(末条["合并数"]) + 1
			return 末条
	_序号 += 1
	var 事件 := {
		"id": _序号,
		"文本": 文本,
		"分类": clampi(分类编号, 0, 分类.size() - 1),
		"x": 位置.x,
		"y": 位置.y,
		"有位置": 有位置,
		"time": 现在,
		"同类键": 同类键,
		"合并数": 1,
	}
	_记录.append(事件)
	while _记录.size() > _上限:
		_记录.pop_front()
	return 事件


## 全部分类按时间升序返回副本，供通知流与定位循环共用。
func 记录() -> Array:
	var 结果: Array = []
	for 事件 in _记录:
		结果.append(事件.duplicate())
	return 结果


## 按分类筛选，分类编号为负时返回全部。
func 筛选(分类编号: int = -1) -> Array:
	var 结果: Array = []
	for 事件 in _记录:
		if 分类编号 < 0 or int(事件["分类"]) == 分类编号:
			结果.append(事件.duplicate())
	return 结果


## 只保留带世界坐标的事件，供「上一个 / 下一个事件」定位。
func 定位事件() -> Array:
	var 结果: Array = []
	for 事件 in _记录:
		if bool(事件["有位置"]):
			结果.append(事件.duplicate())
	return 结果


func 清空() -> void:
	_记录.clear()
