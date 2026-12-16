class_name 成就存储
extends Node
## 成就唯一来源：数据驱动的成就定义表 + 已解锁状态与最佳进度，
## 用 ConfigFile 持久化到 user://achievements.cfg，供主菜单成就界面与对局结算共用。

signal 成就解锁(成就名称: String)

const 存档路径 := "user://achievements.cfg"
const 分类顺序 := ["通用", "文明", "战役"]

## 每项成就的目标值：对局结算时按「条件值」累计最佳进度，达到目标即解锁。
## 「计数」为「文明数量」的成就按使用过的不同文明数推进，其余按单局数值推进。
const 成就定义 := [
	{"id": "first_win", "分类": "通用", "名称": "achievement.first_win.name", "描述": "achievement.first_win.desc", "目标": 1},
	{"id": "conquest_win", "分类": "通用", "名称": "achievement.conquest_win.name", "描述": "achievement.conquest_win.desc", "目标": 1},
	{"id": "score_win", "分类": "通用", "名称": "achievement.score_win.name", "描述": "achievement.score_win.desc", "目标": 1},
	{"id": "kills_50", "分类": "通用", "名称": "achievement.kills_50.name", "描述": "achievement.kills_50.desc", "目标": 50},
	{"id": "gathered_5000", "分类": "通用", "名称": "achievement.gathered_5000.name", "描述": "achievement.gathered_5000.desc", "目标": 5000},
	{"id": "score_8000", "分类": "通用", "名称": "achievement.score_8000.name", "描述": "achievement.score_8000.desc", "目标": 8000},
	{"id": "civ_3", "分类": "文明", "名称": "achievement.civ_3.name", "描述": "achievement.civ_3.desc", "目标": 3, "计数": "文明数量"},
	{"id": "civ_5", "分类": "文明", "名称": "achievement.civ_5.name", "描述": "achievement.civ_5.desc", "目标": 5, "计数": "文明数量"},
	{"id": "tutorial_clear", "分类": "战役", "名称": "achievement.tutorial_clear.name", "描述": "achievement.tutorial_clear.desc", "目标": 1},
	{"id": "relic_win", "分类": "战役", "名称": "achievement.relic_win.name", "描述": "achievement.relic_win.desc", "目标": 1},
	{"id": "wonder_win", "分类": "战役", "名称": "achievement.wonder_win.name", "描述": "achievement.wonder_win.desc", "目标": 1},
]

var _已解锁: Dictionary = {}
var _进度: Dictionary = {}
var _文明集合: Dictionary = {}


func _ready() -> void:
	载入()


func 载入() -> void:
	_已解锁 = {}
	_进度 = {}
	_文明集合 = {}
	var config := ConfigFile.new()
	if config.load(存档路径) != OK:
		return
	var 已解锁列表: Variant = config.get_value("已解锁", "编号列表", [])
	if 已解锁列表 is Array:
		for id: Variant in 已解锁列表:
			_已解锁[str(id)] = true
	var 进度表: Variant = config.get_value("进度", "数值表", {})
	if 进度表 is Dictionary:
		for id: Variant in (进度表 as Dictionary):
			_进度[str(id)] = int((进度表 as Dictionary)[id])
	var 文明列表: Variant = config.get_value("文明", "列表", [])
	if 文明列表 is Array:
		for 文明: Variant in 文明列表:
			if int(文明) >= 0:
				_文明集合[int(文明)] = true


func 保存() -> void:
	var config := ConfigFile.new()
	var 已解锁列表: Array = _已解锁.keys()
	已解锁列表.sort()
	config.set_value("已解锁", "编号列表", 已解锁列表)
	config.set_value("进度", "数值表", _进度)
	var 文明列表: Array = _文明集合.keys()
	文明列表.sort()
	config.set_value("文明", "列表", 文明列表)
	config.save(存档路径)


func 重置() -> void:
	_已解锁 = {}
	_进度 = {}
	_文明集合 = {}


func 全部成就() -> Array:
	var result: Array = []
	for 定义: Dictionary in 成就定义:
		result.append(成就状态(定义))
	return result


## 某分类下的全部成就，保持定义表顺序。
func 分类成就(分类: String) -> Array:
	var result: Array = []
	for 定义: Dictionary in 成就定义:
		if str(定义["分类"]) == 分类:
			result.append(成就状态(定义))
	return result


func 成就状态(定义: Dictionary) -> Dictionary:
	var id: String = str(定义["id"])
	var 目标 := maxi(1, int(定义.get("目标", 1)))
	var 已完成 := _已解锁.has(id)
	var 进度 := 目标 if 已完成 else int(_进度.get(id, 0))
	return {
		"id": id,
		"分类": str(定义["分类"]),
		"名称": str(定义["名称"]),
		"描述": str(定义["描述"]),
		"目标": 目标,
		"进度": clampi(进度, 0, 目标),
		"已完成": 已完成,
		"解锁时间": float(_已解锁.get(id, 0.0)),
	}


func 是否已解锁(id: String) -> bool:
	return _已解锁.has(id)


func 已完成数量() -> int:
	return _已解锁.size()


func 总数量() -> int:
	return 成就定义.size()


## 0~100 的总完成度百分比。
func 完成度百分比() -> int:
	if 成就定义.is_empty():
		return 0
	return int(round(100.0 * 已完成数量() / 成就定义.size()))


## 对局结算入口：仅在允许解锁（本地单人 / 教程对局）时记录最佳进度并返回本次新解锁成就。
func 评估对局(结果: Dictionary) -> Array:
	var 新解锁: Array = []
	if not bool(结果.get("允许解锁", false)):
		return 新解锁
	var 文明 := int(结果.get("文明", -1))
	if 文明 >= 0:
		_文明集合[文明] = true
	var 胜利 := bool(结果.get("胜利", false))
	var 原因 := int(结果.get("原因", -1))
	var 教程 := bool(结果.get("教程", false))
	for 定义: Dictionary in 成就定义:
		var id: String = str(定义["id"])
		var 值 := _对局值(id, 胜利, 原因, 教程, 结果)
		if 值 > int(_进度.get(id, 0)):
			_进度[id] = 值
		if not _已解锁.has(id) and int(_进度.get(id, 0)) >= maxi(1, int(定义["目标"])):
			_已解锁[id] = Time.get_unix_time_from_system()
			新解锁.append(成就状态(定义))
			成就解锁.emit(str(定义["名称"]))
	保存()
	return 新解锁


func _对局值(id: String, 胜利: bool, 原因: int, 教程: bool, 结果: Dictionary) -> int:
	match id:
		"first_win":
			return 1 if 胜利 else 0
		"conquest_win":
			return 1 if 胜利 and 原因 == 0 else 0
		"score_win":
			return 1 if 胜利 and 原因 == 4 else 0
		"relic_win":
			return 1 if 胜利 and 原因 == 3 else 0
		"wonder_win":
			return 1 if 胜利 and 原因 == 2 else 0
		"tutorial_clear":
			return 1 if 教程 and 胜利 else 0
		"kills_50":
			return int(结果.get("击杀", 0))
		"gathered_5000":
			return int(结果.get("采集", 0))
		"score_8000":
			return int(结果.get("总分", 0))
		"civ_3", "civ_5":
			return _文明集合.size()
	return 0
