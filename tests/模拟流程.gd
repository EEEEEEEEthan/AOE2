extends TestBase

## 纯 C# 自测合并入口：同一进程内顺序跑多项，复用已加载的引擎、autoload 与 C# 程序集，
## 只去掉逐项重启 Godot 的重复加载。合并自 determinism / match / protocol / replay / server。

# 黄金校验和：由 C# 内核在固定场景下的 world.checksum() 固化而来。
const SCENARIO_GOLDENS := [
	3036347503,
	2908066242,
	486254093,
	2525760753,
	2442731208,
	2757517719,
	481714129,
	1786674395,
	3045300628,
	1200060566,
	3003944632,
	3262945857,
	2831088780,
	1913418087,
	2975258512,
]
const RNG_DIGEST_12345 := 1825340387
const RNG_DIGEST_999 := 813643442
const DEMO_300 := 2115543205


func run() -> void:
	_确定性()
	_对局与教学()
	_协议()
	_回放()
	_服务器()


func _确定性() -> void:
	var bridge := SimulationBridge.new()
	for index in SCENARIO_GOLDENS.size():
		var checksum := bridge.ChecksumScenario(index)
		check_eq(checksum, SCENARIO_GOLDENS[index], "scenario %d golden checksum" % index)
		check_eq(bridge.ChecksumScenario(index), checksum, "scenario %d reproducible" % index)
	check_eq(bridge.RngDigest(12345, 64), RNG_DIGEST_12345, "rng digest seed 12345 golden")
	check_eq(bridge.RngDigest(999, 200), RNG_DIGEST_999, "rng digest seed 999 golden")
	check_eq(bridge.DemoChecksum(300), DEMO_300, "demo scenario golden checksum")
	bridge.free()


func _对局与教学() -> void:
	var bridge := SimulationBridge.new()
	var failures := bridge.MatchSelfTest()
	var tutorial_failures := bridge.TutorialSelfTest()
	failures.append_array(tutorial_failures)
	var campaign_failures := bridge.CampaignSelfTest()
	failures.append_array(campaign_failures)
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, "c# match flow and tutorial self test")
	bridge.free()


func _协议() -> void:
	var bridge := SimulationBridge.new()
	check_true(bridge.ProtocolSelfCheck(), "snapshot and command frames round-trip losslessly")
	bridge.free()


func _回放() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.ReplaySelfTest(), "c# replay record/replay self test")
	bridge.free()


func _服务器() -> void:
	var bridge := SimulationBridge.new()
	check_true(bridge.ServerClientSelfCheck(), "local server drives client via decoded snapshots")
	_断言无失败(bridge.ServerTeamsSelfTest(), "dedicated server assigns per-connection observer teams")
	bridge.free()


func _断言无失败(failures, 描述: String) -> void:
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, 描述)
