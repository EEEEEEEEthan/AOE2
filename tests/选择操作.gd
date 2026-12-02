extends TestBase

## Shift 追加、Ctrl 剔除的纯逻辑自测：直接验证 BattleController 的选择合并函数，
## 无需实例化完整对局场景。

const 战斗控制器 := preload("res://presentation/battle_controller.gd")


func run() -> void:
	_点击追加()
	_点击剔除()
	_框选追加()
	_框选剔除()


func _点击追加() -> void:
	var 结果: Array = 战斗控制器.点击后选择([1, 2], 3, 战斗控制器.修饰_追加)
	check_eq(结果.size(), 3, "Shift 点击把新单位并入选择")
	check(结果.has(3), "Shift 点击后包含命中的单位")

	var 重复: Array = 战斗控制器.点击后选择([1, 2], 2, 战斗控制器.修饰_追加)
	check_eq(重复.size(), 2, "Shift 点击已选单位不重复追加")


func _点击剔除() -> void:
	var 结果: Array = 战斗控制器.点击后选择([1, 2, 3], 2, 战斗控制器.修饰_剔除)
	check_eq(结果.size(), 2, "Ctrl 点击从选择中移除单位")
	check(not 结果.has(2), "Ctrl 点击后被移除的单位不在选择中")


func _框选追加() -> void:
	var 结果: Array = 战斗控制器.框选后选择([1], [2, 3, 1], 战斗控制器.修饰_追加)
	check_eq(结果.size(), 3, "Shift 框选与当前选择合并去重")
	check(结果.has(1) and 结果.has(2) and 结果.has(3), "Shift 框选结果包含原有与框内单位")


func _框选剔除() -> void:
	var 结果: Array = 战斗控制器.框选后选择([1, 2, 3], [2, 3], 战斗控制器.修饰_剔除)
	check_eq(结果.size(), 1, "Ctrl 框选移除框内的已选单位")
	check(结果.has(1), "Ctrl 框选保留框外已选单位")
