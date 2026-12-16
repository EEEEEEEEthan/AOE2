extends TestBase

const 胜利进度脚本 = preload("res://presentation/hud胜利进度.gd")
const MAIN_SCENE := preload("res://presentation/main.tscn")
const REPLAY_SCENE := preload("res://presentation/replay.tscn")


class 模拟桥接:
	extends RefCounted
	var HasTutorial := false
	var 已结束 := false
	var 规则: Dictionary = {}
	var 玩家: Array = []

	func MatchRules() -> Dictionary:
		return 规则

	func PlayerStates() -> Array:
		return 玩家

	func MatchEnded() -> bool:
		return 已结束


func run() -> void:
	_奇观倒计时随守住值变化与中断隐藏()
	_圣物与多条目并存()
	_分数胜利剩余时间与结束隐藏()
	_教程与空数据隐藏()
	_主界面与回放均挂载常驻面板()


func _创建面板() -> Array:
	var 宿主 := Node.new()
	add_child(宿主)
	var 面板 = 胜利进度脚本.new(宿主)
	return [宿主, 面板]


func _奇观倒计时随守住值变化与中断隐藏() -> void:
	var 对 = _创建面板()
	var 宿主: Node = 对[0]
	var 面板 = 对[1]
	var 桥接 = 模拟桥接.new()
	桥接.规则 = {"rule_mask": 4, "wonder_hold_ticks": 900, "relic_hold_ticks": 0, "score_tick_limit": 0, "tick": 100, "winner_team": -1}
	桥接.玩家 = [{"team": 0, "wonder_hold": 450}, {"team": 1, "wonder_hold": 0}]
	面板.更新(桥接)
	check_true(面板.可见(), "守住奇观时面板出现")
	var 节点: PanelContainer = 面板.面板节点()
	check_true(节点.visible, "面板节点可见")
	var 文本 := _面板内所有文本(节点)
	check_true("奇观" in 文本, "显示奇观标题")
	check_true("蓝方" in 文本, "显示势力名称")
	check_true("已坚持 0:15" in 文本, "显示已坚持时间")
	check_true("50%" in 文本, "显示进度百分比")
	check_true("剩余 0:15" in 文本, "显示剩余时间")
	var 进度条 := _首个进度条(节点)
	check_true(进度条 != null and is_equal_approx(进度条.value, 50.0), "进度条随守住值更新")
	桥接.玩家 = [{"team": 0, "wonder_hold": 600}, {"team": 1, "wonder_hold": 0}]
	面板.更新(桥接)
	check_true("已坚持 0:20" in _面板内所有文本(节点), "随 tick 刷新已坚持时间")
	var 增长后进度 := _首个进度条(节点).value
	check_true(absf(增长后进度 - 66.6667) < 0.01, "进度条随守住值增长 (got %.3f)" % 增长后进度)
	桥接.玩家 = [{"team": 0, "wonder_hold": 0}, {"team": 1, "wonder_hold": 0}]
	面板.更新(桥接)
	check_true(not 面板.可见(), "奇观被摧毁或中断后面板立即隐藏")
	宿主.queue_free()


func _圣物与多条目并存() -> void:
	var 对 = _创建面板()
	var 宿主: Node = 对[0]
	var 面板 = 对[1]
	var 桥接 = 模拟桥接.new()
	桥接.规则 = {"rule_mask": 12, "wonder_hold_ticks": 900, "relic_hold_ticks": 600, "score_tick_limit": 0, "tick": 50, "winner_team": -1}
	桥接.玩家 = [
		{"team": 0, "wonder_hold": 900, "relic_hold": 0},
		{"team": 1, "wonder_hold": 0, "relic_hold": 300},
	]
	面板.更新(桥接)
	check_true(面板.可见(), "奇观与圣物条目并存时面板可见")
	var 文本 := _面板内所有文本(面板.面板节点())
	check_true("奇观" in 文本 and "圣物" in 文本, "同时展示奇观与圣物条目")
	check_true("蓝方" in 文本 and "红方" in 文本, "展示不同势力名称")
	check_true("剩余 0:00" in 文本, "奇观即将完成时剩余归零")
	check_true("剩余 0:10" in 文本, "圣物按阈值减去守住值计算剩余")
	check_eq(面板.面板节点().find_children("*", "ProgressBar", true, false).size(), 2, "每个条目各有一条进度条")
	宿主.queue_free()


func _分数胜利剩余时间与结束隐藏() -> void:
	var 对 = _创建面板()
	var 宿主: Node = 对[0]
	var 面板 = 对[1]
	var 桥接 = 模拟桥接.new()
	桥接.规则 = {"rule_mask": 16, "wonder_hold_ticks": 0, "relic_hold_ticks": 0, "score_tick_limit": 900, "tick": 300, "winner_team": -1}
	桥接.玩家 = [{"team": 0, "wonder_hold": 0, "relic_hold": 0}]
	面板.更新(桥接)
	check_true(面板.可见(), "启用分数规则且未结束时显示")
	var 文本 := _面板内所有文本(面板.面板节点())
	check_true("分数" in 文本, "显示分数标题")
	check_true("剩余 0:20" in 文本, "显示分数胜利剩余时间")
	check_true("总时长 0:30" in 文本, "显示分数胜利总时长")
	check_true(absf(_首个进度条(面板.面板节点()).value - 33.3333) < 0.01, "分数进度按已进行时间推进")
	桥接.已结束 = true
	面板.更新(桥接)
	check_true(not 面板.可见(), "对局结束后面板隐藏")
	桥接.已结束 = false
	桥接.规则 = {"rule_mask": 16, "wonder_hold_ticks": 0, "relic_hold_ticks": 0, "score_tick_limit": 900, "tick": 900, "winner_team": 0}
	面板.更新(桥接)
	check_true(not 面板.可见(), "已产生获胜队伍时面板隐藏")
	宿主.queue_free()


func _教程与空数据隐藏() -> void:
	var 对 = _创建面板()
	var 宿主: Node = 对[0]
	var 面板 = 对[1]
	var 桥接 = 模拟桥接.new()
	桥接.HasTutorial = true
	桥接.规则 = {"rule_mask": 16, "score_tick_limit": 900, "tick": 100, "winner_team": -1}
	桥接.玩家 = [{"team": 0}]
	面板.更新(桥接)
	check_true(not 面板.可见(), "教程局不显示胜利进度面板")
	桥接.HasTutorial = false
	桥接.规则 = {}
	桥接.玩家 = []
	面板.更新(桥接)
	check_true(not 面板.可见(), "无对局数据时面板隐藏")
	面板.更新(null)
	check_true(not 面板.可见(), "桥接为空时面板隐藏")
	宿主.queue_free()


func _主界面与回放均挂载常驻面板() -> void:
	var 主场景 := MAIN_SCENE.instantiate()
	add_child(主场景)
	var 主桥接 := GameBridge.new()
	add_child(主桥接)
	var 主面板 = 主场景.get_node("Hud").get("_胜利进度")
	check_true(主面板 != null, "主界面 HUD 挂载胜利进度面板")
	if 主面板 != null:
		check_true(主场景.get_node("Hud").find_child("胜利进度面板", true, false) != null, "主界面存在常驻面板节点")
		主场景.get_node("Hud").call("setup", 主桥接)
		check_true(not 主面板.可见(), "默认无进行中条目时主界面面板隐藏")
	主场景.queue_free()
	主桥接.queue_free()
	var 回放场景 := REPLAY_SCENE.instantiate()
	add_child(回放场景)
	var 回放界面节点 = 回放场景.get_node("Hud/回放界面")
	check_true(回放界面节点 != null and 回放界面节点.get("_胜利进度") != null, "回放界面共用胜利进度面板")
	check_true(回放场景.get_node("Hud").find_child("胜利进度面板", true, false) != null, "回放界面存在常驻面板节点")
	回放场景.queue_free()


func _面板内所有文本(节点: Node) -> String:
	var 片段: Array = []
	for 子节点 in 节点.find_children("*", "RichTextLabel", true, false):
		片段.append((子节点 as RichTextLabel).text)
	return "\n".join(片段)


func _首个进度条(节点: Node) -> ProgressBar:
	var 进度条列表 := 节点.find_children("*", "ProgressBar", true, false)
	if 进度条列表.is_empty():
		return null
	return 进度条列表[0] as ProgressBar
