extends TestBase

const KIND_BUILDING := 8
const BUILDING_STATE_COMPLETE := 1
const TOWN_CENTER := 1
const VILLAGER_UNIT := -1


func run() -> void:
	var bridge := SimulationBridge.new()
	var failures := bridge.ProductionSelfTest()
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, "c# production self test")
	bridge.free()
	_bridge_queue_shows_progress_and_cancels()


## 桥接层：训练后队列可见、队首带进度，取消后退款语义由模拟层保证，队列同步清空。
func _bridge_queue_shows_progress_and_cancels() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartGeneratedMatch(20261201, 2, 0, -1)
	var building := _first_completed_town_center(bridge)
	check_true(building >= 0, "找到己方完工城镇中心")
	if building >= 0:
		bridge.Train(building, VILLAGER_UNIT)
		bridge.FastForward(12)
		var items: Array = bridge.ProductionQueue(building)
		check_true(items.size() >= 1, "训练后队列出现项")
		if items.size() >= 1:
			check_eq(int(items[0]["unit_type"]), VILLAGER_UNIT, "队首单位是村民")
			check_true(int(items[0]["ticks_total"]) > 0, "队首带总进度")
			check_true(int(items[0]["ticks_left"]) <= int(items[0]["ticks_total"]), "剩余不超过总进度")
		bridge.CancelTraining(building, 0)
		bridge.FastForward(12)
		check_eq(bridge.ProductionQueue(building).size(), 0, "取消后队列清空")
	bridge.queue_free()


func _first_completed_town_center(bridge: GameBridge) -> int:
	var batch: Dictionary = bridge.SnapshotBatch()
	if batch.is_empty():
		return -1
	var ids: PackedInt64Array = batch["ids"]
	var kinds: PackedInt32Array = batch["kind"]
	var teams: PackedInt32Array = batch["team"]
	var building_types: PackedInt32Array = batch["building_type"]
	var building_states: PackedInt32Array = batch["building_state"]
	for index in int(batch["count"]):
		if kinds[index] != KIND_BUILDING or teams[index] != bridge.MyTeam:
			continue
		if building_types[index] == TOWN_CENTER and building_states[index] == BUILDING_STATE_COMPLETE:
			return int(ids[index])
	return -1
