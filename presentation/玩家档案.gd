class_name 玩家档案
extends Node
## 玩家档案的唯一真源：显示名、总场次与胜场、分文明统计、最近对局记录，
## 以 ConfigFile 持久化到 user://profile.cfg，跨启动保留。

const 存档路径 := "user://profile.cfg"
const 档案段 := "profile"
const 文明段 := "civs"
const 战役段 := "campaign"
const 默认玩家名 := "玩家"
const 最近对局上限 := 20

var _档案路径 := 存档路径
var _玩家名 := 默认玩家名
var _总场次 := 0
var _总胜场 := 0
## 文明名 -> {"场次": int, "胜场": int}
var _文明统计: Dictionary = {}
## 最近对局：{"文明": String, "胜利": bool, "时长秒": int, "难度": String}
var _最近对局: Array = []
## 战役进度：已完成的战役任务 id -> true，跨启动保留。
var _战役已完成: Dictionary = {}


func _init(路径: String = 存档路径) -> void:
	_档案路径 = 路径


func _ready() -> void:
	加载()


func 加载() -> void:
	_玩家名 = 默认玩家名
	_总场次 = 0
	_总胜场 = 0
	_文明统计 = {}
	_最近对局 = []
	_战役已完成 = {}
	var config := ConfigFile.new()
	if config.load(_档案路径) != OK:
		return
	_玩家名 = _规整名称(str(config.get_value(档案段, "name", 默认玩家名)))
	_总场次 = maxi(0, int(config.get_value(档案段, "matches", 0)))
	_总胜场 = maxi(0, int(config.get_value(档案段, "wins", 0)))
	_总胜场 = mini(_总胜场, _总场次)
	var 文明键 := config.get_section_keys(文明段) if config.has_section(文明段) else PackedStringArray()
	for 文明 in 文明键:
		var 条目: Variant = config.get_value(文明段, 文明, {})
		if not 条目 is Dictionary:
			continue
		var 场次 := maxi(0, int((条目 as Dictionary).get("场次", 0)))
		var 胜场 := clampi(int((条目 as Dictionary).get("胜场", 0)), 0, 场次)
		if 场次 > 0:
			_文明统计[文明] = {"场次": 场次, "胜场": 胜场}
	var 记录: Variant = config.get_value(档案段, "recent", [])
	if 记录 is Array:
		for 项 in 记录:
			if 项 is Dictionary:
				_最近对局.append((项 as Dictionary).duplicate(true))
	while _最近对局.size() > 最近对局上限:
		_最近对局.pop_front()
	if config.has_section(战役段):
		for 任务 in config.get_section_keys(战役段):
			if bool(config.get_value(战役段, 任务, false)):
				_战役已完成[任务] = true


func 保存() -> void:
	var config := ConfigFile.new()
	config.set_value(档案段, "name", _玩家名)
	config.set_value(档案段, "matches", _总场次)
	config.set_value(档案段, "wins", _总胜场)
	config.set_value(档案段, "recent", _最近对局)
	for 文明: String in _文明统计:
		config.set_value(文明段, 文明, _文明统计[文明])
	for 任务: String in _战役已完成:
		config.set_value(战役段, 任务, true)
	config.save(_档案路径)


func 玩家名() -> String:
	return _玩家名


func 设置玩家名(名称: String) -> void:
	_玩家名 = _规整名称(名称)
	保存()


func 总场次() -> int:
	return _总场次


func 总胜场() -> int:
	return _总胜场


func 胜率() -> float:
	return 0.0 if _总场次 <= 0 else float(_总胜场) / float(_总场次)


## 分文明统计，按场次从多到少、再按名称排序，供资料页逐行展示。
func 文明统计() -> Array:
	var 列表: Array = []
	for 文明: String in _文明统计:
		var 条目: Dictionary = _文明统计[文明]
		var 场次 := int(条目.get("场次", 0))
		var 胜场 := int(条目.get("胜场", 0))
		列表.append({
			"文明": 文明,
			"场次": 场次,
			"胜场": 胜场,
			"胜率": 0.0 if 场次 <= 0 else float(胜场) / float(场次),
		})
	列表.sort_custom(func(甲: Dictionary, 乙: Dictionary) -> bool:
		if int(甲["场次"]) != int(乙["场次"]):
			return int(甲["场次"]) > int(乙["场次"])
		return str(甲["文明"]) < str(乙["文明"]))
	return 列表


## 追加一条对局结果并立即落盘；只记录本地/自身玩家一方。
func 记录对局(文明名: String, 胜利: bool, 时长秒: int, 难度: String) -> void:
	var 文明 := 文明名.strip_edges()
	if 文明.is_empty():
		文明 = "通用"
	_总场次 += 1
	if 胜利:
		_总胜场 += 1
	var 条目: Dictionary = _文明统计.get(文明, {"场次": 0, "胜场": 0})
	条目["场次"] = int(条目.get("场次", 0)) + 1
	if 胜利:
		条目["胜场"] = int(条目.get("胜场", 0)) + 1
	_文明统计[文明] = 条目
	_最近对局.append({
		"文明": 文明,
		"胜利": 胜利,
		"时长秒": maxi(0, 时长秒),
		"难度": 难度,
	})
	while _最近对局.size() > 最近对局上限:
		_最近对局.pop_front()
	保存()


func 最近对局() -> Array:
	return _最近对局.duplicate(true)


## 某战役任务是否已完成。
func 战役已完成(任务id: String) -> bool:
	return _战役已完成.has(任务id)


## 记录一个战役任务完成并立即落盘；重复记录不再写盘。
func 记录战役完成(任务id: String) -> void:
	if 任务id.is_empty() or _战役已完成.has(任务id):
		return
	_战役已完成[任务id] = true
	保存()


## 已完成的战役任务 id 表，供界面判定解锁与回显。
func 战役进度() -> Dictionary:
	return _战役已完成.duplicate()


func 清空() -> void:
	_玩家名 = 默认玩家名
	_总场次 = 0
	_总胜场 = 0
	_文明统计 = {}
	_最近对局 = []
	_战役已完成 = {}
	保存()


func _规整名称(名称: String) -> String:
	var 修剪 := 名称.strip_edges()
	return 默认玩家名 if 修剪.is_empty() else 修剪
