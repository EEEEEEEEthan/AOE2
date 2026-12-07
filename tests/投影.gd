extends TestBase

## 表现层快照投影自测。投影依赖 Godot 集合类型、随表现层程序集编译，只能在本引擎档验证；
## 其余内核 / 经济 / 人口 / 指令 / 狩猎 / 计算机玩家等纯内核自测由 kernel_tests 覆盖，不在此重复跑，
## 避免同一批内核用例在 CI 里被引擎档再跑一遍。

func run() -> void:
	_投影()


func _投影() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.ProjectionSelfTest(), "c# snapshot projection self test")
	bridge.free()


func _断言无失败(failures, 描述: String) -> void:
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, 描述)
