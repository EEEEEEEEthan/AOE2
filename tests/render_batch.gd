extends TestBase

const WORLD_VIEW := preload("res://presentation/world_view.gd")

const KIND_UNIT := 0
const KIND_RESOURCE_NODE := 2
const KIND_BUILDING := 8

const TERRAIN_GRASS := 0
const TERRAIN_WATER := 2


func run() -> void:
	_batch_columns_match_snapshot()
	_world_batches_units_and_caches_fog()
	_units_interpolate_between_snapshots()
	_minimap_terrain_and_fog()
	_minimap_damage_raises_alerts()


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
	for bucket: Dictionary in world.get("_unit_meshes").values():
		var multimesh: MultiMesh = bucket["multimesh"]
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
	var target: Vector3 = (world.get("_move_targets") as Dictionary).get(id, Vector3.ZERO)
	var checksum := bridge.ServerChecksum()
	world.advance_interpolation(0.01)
	var after: Vector3 = (world.get("_render_positions") as Dictionary).get(id, before)
	check_true(before.distance_to(target) > 0.001, "authoritative snapshot moved the unit")
	check_true(after.distance_to(before) > 0.0001, "rendered position advances between snapshots")
	check_eq(bridge.ServerChecksum(), checksum, "interpolation never touches the simulation")
	world.advance_interpolation(1.0)
	var settled: Vector3 = (world.get("_render_positions") as Dictionary).get(id, target)
	check_true(settled.is_equal_approx(target), "interpolation converges to the authoritative position")
	bridge.queue_free()
	world.queue_free()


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
		fog: PackedByteArray) -> void:
	var batch := {
		"count": ids.size(),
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
