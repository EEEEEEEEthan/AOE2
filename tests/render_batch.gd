extends TestBase

const WORLD_VIEW := preload("res://presentation/world_view.gd")

const KIND_UNIT := 0
const KIND_RESOURCE_NODE := 2
const KIND_BUILDING := 8

const TERRAIN_GRASS := 0
const TERRAIN_WATER := 2


func run() -> void:
	_batch_columns_match_snapshot()
	_连续快照复用缓冲()
	_快照不分配托管数组()
	_快照只转换变化列()
	_world_batches_units_and_caches_fog()
	_units_interpolate_between_snapshots()
	_interpolation_scales_to_many_units()
	_minimap_terrain_and_fog()
	_minimap_damage_raises_alerts()
	_minimap_ignores_columns_past_count()


func _batch_columns_match_snapshot() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var batch := bridge.SnapshotBatch()
	var snapshot := bridge.Snapshot()
	check_eq(int(batch["count"]), snapshot.size(), "batch count matches snapshot")
	var ids: PackedInt64Array = batch["ids"]
	var positions_x: PackedFloat32Array = batch["x"]
	var kinds: PackedInt32Array = batch["kind"]
	var columns_match := true
	for index in snapshot.size():
		var entity: Dictionary = snapshot[index]
		if int(ids[index]) != int(entity["id"]):
			columns_match = false
			break
		if not is_equal_approx(positions_x[index], entity["x"]):
			columns_match = false
			break
		if kinds[index] != int(entity["kind"]):
			columns_match = false
			break
	check_true(columns_match, "batch columns align with snapshot rows")
	var reused := bridge.SnapshotBatch()
	check_eq(int(reused["tick"]), int(batch["tick"]), "same tick reuses the cached batch")
	bridge.queue_free()


## 连续多帧快照不再按实体数重复分配列缓冲：容量够用时只改写列值。
func _连续快照复用缓冲() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	bridge.SnapshotBatch()
	var allocations := int(bridge.快照缓冲分配次数)
	var distinct_ticks := {}
	for step in 4:
		bridge.FastForward(6)
		var batch := bridge.SnapshotBatch()
		check_eq(int(batch["count"]), bridge.Snapshot().size(), "batch count tracks each frame")
		distinct_ticks[int(batch["tick"])] = true
	check_true(distinct_ticks.size() >= 2, "ticks advanced between snapshots")
	check_eq(int(bridge.快照缓冲分配次数), allocations, "consecutive snapshots reuse the allocated columns")
	bridge.queue_free()


## 单次快照不再为全部实体分配托管列数组：每次快照的托管堆分配低于一整批列数组。
func _快照不分配托管数组() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var max_count := int(bridge.SnapshotBatch()["count"])
	var snapshot_bytes := 0
	for step in 20:
		bridge.FastForward(2)
		var before := int(bridge.托管累计分配字节)
		var batch := bridge.SnapshotBatch()
		snapshot_bytes += int(bridge.托管累计分配字节) - before
		max_count = maxi(max_count, int(batch["count"]))
	var per_call := snapshot_bytes / 20
	var old_batch_bytes := max_count * 176
	print("SNAPSHOT_ALLOC per_call=%d old_batch_bytes=%d entities=%d" % [per_call, old_batch_bytes, max_count])
	check_true(old_batch_bytes > 0, "a batch has entities to measure against")
	check_true(per_call < old_batch_bytes, "each snapshot skips per-entity managed arrays")
	bridge.queue_free()


## 稳定态快照只为值变化的列生成新的 Packed 数组：统计每 tick 实际转换列数并打印耗时。
func _快照只转换变化列() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	bridge.SnapshotBatch()
	var rounds := 400
	var total_usec := 0
	var count := 0
	var 起始列 := int(bridge.快照列转换次数)
	var 起始帧 := int(bridge.快照帧数)
	for step in rounds:
		bridge.FastForward(1)
		var 开始计时 := Time.get_ticks_usec()
		var batch := bridge.SnapshotBatch()
		total_usec += Time.get_ticks_usec() - 开始计时
		count = int(batch["count"])
	var 帧数 := maxi(1, int(bridge.快照帧数) - 起始帧)
	var 列数 := float(int(bridge.快照列转换次数) - 起始列) / float(帧数)
	var per_tick_usec := float(total_usec) / float(rounds)
	var 每列字节 := float(count) * 176.0 / 38.0
	print("SNAPSHOT_BENCH entities=%d us_per_tick=%.2f columns_per_tick=%.2f before_columns_per_tick=38 before_native_bytes_per_tick=%d after_native_bytes_per_tick=%.0f"
		% [count, per_tick_usec, 列数, count * 176, 列数 * 每列字节])
	check_true(count > 0, "demo has entities to benchmark")
	check_true(列数 < 38.0, "steady-state snapshots convert fewer than all columns")
	bridge.queue_free()


func _world_batches_units_and_caches_fog() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var world := WORLD_VIEW.new()
	add_child(world)
	world.build_terrain(bridge)
	world.refresh(bridge)

	var batch := bridge.SnapshotBatch()
	var kinds: PackedInt32Array = batch["kind"]
	var node_remainings: PackedInt32Array = batch["node_remaining"]
	var expected_units := 0
	var expected_buildings := 0
	for index in int(batch["count"]):
		if kinds[index] == KIND_BUILDING:
			expected_buildings += 1
		elif kinds[index] != KIND_RESOURCE_NODE or node_remainings[index] > 0:
			expected_units += 1

	var instance_total := 0
	var bucket_count := 0
	for 批次 in world.get("_单位批次表").values():
		var multimesh: MultiMesh = 批次.多重网格
		instance_total += multimesh.instance_count
		bucket_count += 1
	check_eq(instance_total, expected_units, "every visible unit lives in a MultiMesh batch")
	check_true(bucket_count > 0, "units are grouped into MultiMesh buckets")
	check_eq(world.get("_units").size(), expected_buildings, "buildings stay individual nodes")

	var fog_states: PackedByteArray = world.get("_fog_states")
	check_eq(fog_states.size(), bridge.VisionStates().size(), "fog caches one state per cell")
	world.refresh(bridge)
	check_eq(int(world.get("_fog_states").size()), fog_states.size(), "fog refresh keeps its cache")
	bridge.queue_free()
	world.queue_free()


## 快照降频后表现层不能跳格：相邻快照之间按帧时间插值，最终收敛到权威位置且不改模拟。
func _units_interpolate_between_snapshots() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	var world := WORLD_VIEW.new()
	add_child(world)
	world.build_terrain(bridge)
	world.refresh(bridge)
	var unit := _first_villager(bridge)
	check_true(not unit.is_empty(), "a movable unit exists for interpolation")
	if unit.is_empty():
		bridge.queue_free()
		world.queue_free()
		return
	var id := int(unit["id"])
	bridge.MoveUnits(PackedInt64Array([id]), int(unit["x"]) + 6, int(unit["y"]))
	bridge.FastForward(30)
	world.refresh(bridge)
	var positions: Dictionary = world.get("_render_positions")
	var before: Vector3 = positions.get(id, Vector3.ZERO)
	bridge.FastForward(12)
	world.refresh(bridge)
	var latest := _entity_by_id(bridge, id)
	var target := Vector3(
		latest["x"], world.ground_level_at(latest["x"], latest["y"]), latest["y"])
	var checksum := bridge.ServerChecksum()
	world.推进插值(0.01)
	var after: Vector3 = (world.get("_render_positions") as Dictionary).get(id, before)
	check_true(before.distance_to(target) > 0.001, "authoritative snapshot moved the unit")
	check_true(after.distance_to(before) > 0.0001, "rendered position advances between snapshots")
	check_eq(bridge.ServerChecksum(), checksum, "interpolation never touches the simulation")
	world.推进插值(1.0)
	var settled: Vector3 = (world.get("_render_positions") as Dictionary).get(id, target)
	check_true(settled.is_equal_approx(target), "interpolation converges to the authoritative position")
	bridge.queue_free()
	world.queue_free()


## 多单位基准：2000 个移动单位逐帧插值的耗时；上限只当灾难性退化的警报。
func _interpolation_scales_to_many_units() -> void:
	var world := WORLD_VIEW.new()
	add_child(world)
	var bridge := GameBridge.new()
	world.set("_bridge", bridge)
	var 数量 := 2000
	var ids := PackedInt64Array()
	var xs := PackedFloat32Array()
	var ys := PackedFloat32Array()
	var teams := PackedInt32Array()
	var kinds := PackedInt32Array()
	for index in 数量:
		ids.append(index + 1)
		xs.append(float(index % 50))
		ys.append(float(index / 50))
		teams.append(0)
		kinds.append(KIND_UNIT)
	var 零整数 := PackedInt32Array()
	var 零浮点 := PackedFloat32Array()
	var 零长整 := PackedInt64Array()
	零整数.resize(数量)
	零浮点.resize(数量)
	零长整.resize(数量)
	world._refresh_entities({
		"count": 数量,
		"ids": ids,
		"x": xs,
		"y": ys,
		"team": teams,
		"kind": kinds,
		"unit_type": 零整数,
		"node_type": 零整数,
		"node_remaining": 零整数,
		"building_type": 零整数,
		"width": 零整数,
		"height": 零整数,
		"building_state": 零整数,
		"building_progress": 零浮点,
		"building_max_progress": 零浮点,
		"gate_state": 零整数,
		"prod_unit": 零长整,
		"prod_ticks_left": 零长整,
		"prod_ticks_total": 零长整,
		"prod_queue": 零长整,
		"prod_repeat": 零长整,
	})
	var 激活数 := 0
	for 批次 in world.get("_单位批次表").values():
		var 起点: PackedVector3Array = 批次.起点
		var 终点: PackedVector3Array = 批次.终点
		var 活动 := PackedInt32Array()
		for 槽位 in 批次.单位编号.size():
			活动.append(槽位)
			终点[槽位] = 起点[槽位] + Vector3(10.0, 0.0, 0.0)
		批次.总时长.fill(1000.0)
		批次.已用时长.fill(0.0)
		批次.终点 = 终点
		批次.活动槽位 = 活动
		激活数 += 活动.size()
	check_eq(激活数, 数量, "every unit joins the interpolation benchmark")
	var 起始 := Time.get_ticks_usec()
	for 帧 in 60:
		world.推进插值(1.0 / 60.0)
	var 耗时毫秒 := float(Time.get_ticks_usec() - 起始) / 1000.0
	print("INTERP_BENCH 2000units/60frames = %.1f ms" % 耗时毫秒)
	check_true(
		耗时毫秒 < 2000.0 * _并发倍率(),
		"interpolating 2000 units for 60 frames stays under the disaster limit")
	world.queue_free()
	bridge.free()


func _并发倍率() -> float:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--concurrent="):
			return maxf(1.0, float(argument.trim_prefix("--concurrent=")))
	return 1.0


## 小地图地形着色：每格类型映射成地形调色板，迷雾在其上叠加。
func _minimap_terrain_and_fog() -> void:
	var minimap := Minimap.new()
	add_child(minimap)
	minimap.set_map_size(4, 3)
	minimap.set_terrain(PackedInt32Array([
		TERRAIN_GRASS, TERRAIN_GRASS, 1, TERRAIN_WATER,
		TERRAIN_WATER, 3, TERRAIN_GRASS, TERRAIN_GRASS,
		TERRAIN_GRASS, TERRAIN_GRASS, TERRAIN_GRASS, TERRAIN_GRASS,
	]))
	check_eq(minimap.get("_terrain").size(), 12, "minimap caches one terrain type per cell")
	check_true(
		minimap.terrain_color(TERRAIN_WATER).b > minimap.terrain_color(TERRAIN_WATER).r,
		"minimap paints water blue")
	check_true(
		minimap.terrain_color(TERRAIN_GRASS) != minimap.terrain_color(TERRAIN_WATER),
		"minimap paints grass and water differently")
	check_true(is_equal_approx(minimap.fog_overlay(0).a, 1.0), "unexplored fog stays opaque")
	check_true(
		minimap.fog_overlay(1).a > 0.0 and minimap.fog_overlay(1).a < 1.0,
		"explored fog dims but keeps the terrain outline")
	check_true(is_equal_approx(minimap.fog_overlay(2).a, 0.0), "visible cells show terrain directly")
	minimap.queue_free()


## 受袭警报：己方实体 hp 下降才报警，敌人掉血不算，超时后清除。
func _minimap_damage_raises_alerts() -> void:
	var minimap := Minimap.new()
	add_child(minimap)
	var bridge := GameBridge.new()
	minimap.setup(null, bridge)
	minimap.set_map_size(8, 8)
	var fog := PackedByteArray()
	fog.resize(64)
	_push_minimap(minimap, [1], [2.0], [2.0], [0], [KIND_UNIT], [100], [1], [1], fog)
	check_true(not minimap.get("_alerts").has(1), "full health raises no alert")
	_push_minimap(minimap, [1], [2.0], [2.0], [0], [KIND_UNIT], [40], [1], [1], fog)
	check_true(minimap.get("_alerts").has(1), "losing health raises an alert for our unit")
	check_true(
		is_equal_approx(minimap.get("_alerts")[1]["x"], 2.0),
		"alert keeps the damaged position")
	_push_minimap(minimap, [2], [3.0], [3.0], [1], [KIND_UNIT], [100], [1], [1], fog)
	_push_minimap(minimap, [2], [3.0], [3.0], [1], [KIND_UNIT], [10], [1], [1], fog)
	check_true(not minimap.get("_alerts").has(2), "enemy damage never alerts us")
	_push_minimap(minimap, [3], [4.0], [4.0], [0], [KIND_BUILDING], [80], [3], [2], fog)
	_push_minimap(minimap, [3], [4.0], [4.0], [0], [KIND_BUILDING], [50], [3], [2], fog)
	check_true(minimap.get("_alerts").has(3), "damaged buildings raise an alert")
	check_true(
		is_equal_approx(minimap.get("_alerts")[3]["x"], 5.5),
		"building alert is centered on its footprint")
	minimap._prune_alerts(Time.get_ticks_msec() + Minimap.ALERT_DURATION_MS + 1)
	check_true(minimap.get("_alerts").is_empty(), "alert clears once its duration passes")
	minimap.queue_free()
	bridge.free()


## 列数组容量可大于 count：小地图必须以 count 为界，实体数回落时不读残留列、不误报受袭。
func _minimap_ignores_columns_past_count() -> void:
	var minimap := Minimap.new()
	add_child(minimap)
	minimap.set_map_size(8, 8)
	var fog := PackedByteArray()
	fog.resize(64)
	_push_minimap(
		minimap, [1, 2, 3, 4], [2.0, 2.0, 2.0, 2.0], [2.0, 2.0, 2.0, 2.0],
		[0, 0, 0, 0], [KIND_UNIT, KIND_UNIT, KIND_UNIT, KIND_UNIT],
		[100, 100, 100, 100], [1, 1, 1, 1], [1, 1, 1, 1], fog)
	_push_minimap(
		minimap, [1, 2, 3, 4], [2.0, 2.0, 2.0, 2.0], [2.0, 2.0, 2.0, 2.0],
		[0, 0, 0, 0], [KIND_UNIT, KIND_UNIT, KIND_UNIT, KIND_UNIT],
		[100, 100, 10, 10], [1, 1, 1, 1], [1, 1, 1, 1], fog, 2)
	check_true(not minimap.get("_alerts").has(3), "columns past count never raise alerts")
	check_true(not minimap.get("_alerts").has(4), "stale columns are ignored when the count shrinks")
	minimap.queue_free()


func _push_minimap(
		minimap: Minimap,
		ids: Array,
		xs: Array,
		ys: Array,
		teams: Array,
		kinds: Array,
		hp: Array,
		widths: Array,
		heights: Array,
		fog: PackedByteArray,
		count_override: int = -1) -> void:
	var batch := {
		"count": count_override if count_override >= 0 else ids.size(),
		"ids": PackedInt64Array(ids),
		"x": PackedFloat32Array(xs),
		"y": PackedFloat32Array(ys),
		"team": PackedInt32Array(teams),
		"kind": PackedInt32Array(kinds),
		"hp": PackedInt32Array(hp),
		"width": PackedInt32Array(widths),
		"height": PackedInt32Array(heights),
	}
	minimap.update_snapshot(batch, fog, 0)


func _first_villager(bridge: GameBridge) -> Dictionary:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) == bridge.MyTeam and int(entity["kind"]) == 1:
			return entity
	return {}


func _entity_by_id(bridge: GameBridge, id: int) -> Dictionary:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["id"]) == id:
			return entity
	return {}
