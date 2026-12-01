extends TestBase


func run() -> void:
	var bridge := SimulationBridge.new()
	var failures := bridge.MatchSelfTest()
	var tutorial_failures := bridge.TutorialSelfTest()
	failures.append_array(tutorial_failures)
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, "c# match flow and tutorial self test")
	bridge.free()
