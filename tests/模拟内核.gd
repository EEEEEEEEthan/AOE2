extends TestBase

## 纯 C# 自测合并入口：同一进程内顺序跑多项，复用已加载的引擎、autoload 与 C# 程序集，
## 只去掉逐项重启 Godot 的重复加载。合并自 ai / kernel / economy / population / orders / hunting。


func run() -> void:
	_计算机玩家()
	_内核语义()
	_投影()
	_经济()
	_人口()
	_指令集()
	_狩猎()


func _计算机玩家() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.ComputerPlayerSelfTest(), "c# computer player self test")
	bridge.free()


func _内核语义() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.KernelSelfTest(), "c# kernel semantic self test")
	bridge.free()


func _投影() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.ProjectionSelfTest(), "c# snapshot projection self test")
	bridge.free()


func _经济() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.EconomySelfTest(), "c# economy self test")
	bridge.free()


func _人口() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.PopulationSelfTest(), "c# population self test")
	bridge.free()


func _指令集() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.OrderSelfTest(), "c# order state machine self test")
	bridge.free()


func _狩猎() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.HuntingSelfTest(), "c# hunting self test")
	bridge.free()


func _断言无失败(failures, 描述: String) -> void:
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, 描述)
