extends TestBase

const WORLD_VIEW := preload("res://presentation/world_view.gd")

const KIND_UNIT := 0
const KIND_RESOURCE_NODE := 2
const KIND_BUILDING := 8

const TERRAIN_GRASS := 0
const TERRAIN_WATER := 2


func run() -> void:
	_batch_columns_match_snapshot()
	_表现层列视图不为全量实体建字典()
	_连续快照复用缓冲()
	_快照不分配托管数组()
	_快照只转换变化列()
	_world_batches_units_and_caches_fog()
	_units_interpolate_between_snapshots()
	_static_units_skip_transform_upload()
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


## 表现层列视图：刷新只换列引用，不为全量实体组 30 字段 Dictionary；
## 只有显式读取某个实体（选中/悬停）才生成条目，约束每快照的字典分配为常数级。
func _表现层列视图不为全量实体建字典() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	var 列视图 := 实体列.new()
	列视图.设置桥接(bridge)
	var 数量 := 1000
	var ids := PackedInt64Array()
	var 浮点列 := PackedFloat32Array()
	var 整数列 := PackedInt32Array()
	var 长整列 := PackedInt64Array()
	ids.resize(数量)
	浮点列.resize(数量)
	整数列.resize(数量)
	长整列.resize(数量)
	for 下标 in 数量:
		ids[下标] = 下标 + 1
		浮点列[下标] = float(下标)
	var batch := {
		"count": 数量,
		"ids": ids,
		"x": 浮点列,
		"y": 浮点列,
		"team": 整数列,
		"kind": 整数列,
		"hp": 整数列,
		"max_hp": 整数列,
		"unit_type": 整数列,
		"building_type": 整数列,
		"width": 整数列,
		"height": 整数列,
		"building_state": 整数列,
		"tower_level": 整数列,
		"building_progress": 浮点列,
		"building_max_progress": 浮点列,
		"transport_count": 整数列,
		"transport_capacity": 整数列,
		"trebuchet_state": 整数列,
		"gate_state": 整数列,
		"garrison_count": 整数列,
		"garrison_capacity": 整数列,
		"prod_unit": 长整列,
		"prod_ticks_left": 长整列,
		"prod_ticks_total": 长整列,
		"prod_queue": 长整列,
		"prod_repeat": 长整列,
		"damage": 整数列,
		"armor_melee": 整数列,
		"armor_pierce": 整数列,
		"armor_siege": 整数列,
		"range_min": 整数列,
		"range_max": 整数列,
		"cooldown": 整数列,
		"speed": 浮点列,
	}
	列视图.设置批次(batch)
	check_eq(列视图.数量(), 数量, "列视图按 count 暴露实体数")
	check_eq(列视图.编号下标(500), 499, "id 通过哈希映射到下标")
	check_eq(列视图.类别(10), 0, "列视图按下标读字段")
	check_eq(列视图.横坐标(10), 10.0, "列视图按下标读浮点字段")
	check_eq(列视图.条目创建次数(), 0, "一次快照不为任何实体建字典")
	列视图.设置批次(batch)
	check_eq(列视图.条目创建次数(), 0, "连续快照仍不建字典")
	var 条目 := 列视图.条目(42)
	check_eq(int(条目["id"]), 43, "显式读取的实体才生成条目")
	check_eq(列视图.条目创建次数(), 1, "条目创建次数随按需读取递增")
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
	bridge.移动单位(PackedInt64Array([id]), int(unit["x"]) + 6, int(unit["y"]), false)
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


## 静止单位不随快照重传：连续两次相同快照，第二次不再写任何初始变换；
## 数量变化时该批次才全量初始化，移动单位交给推进插值维护，二者都不退化成每帧全量重写。
func _static_units_skip_transform_upload() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var world := WORLD_VIEW.new()
	add_child(world)
	world.build_terrain(bridge)
	world.refresh(bridge)
	var 首帧写入 := int(world.get("_初始变换写入次数"))
	check_true(首帧写入 > 0, "首帧为每个实例写初始变换")
	world.refresh(bridge)
	check_eq(int(world.get("_初始变换写入次数")), 首帧写入, "相同快照不再重写静止单位")

	var 单位 := _first_villager(bridge)
	if not 单位.is_empty():
		bridge.移动单位(PackedInt64Array([int(单位["id"])]), int(单位["x"]) + 6, int(单位["y"]), false)
		bridge.FastForward(30)
		world.refresh(bridge)
		var 移动后写入 := int(world.get("_初始变换写入次数"))
		world.refresh(bridge)
		check_eq(int(world.get("_初始变换写入次数")), 移动后写入, "移动单位不触发全量重写")
	world.queue_free()
	bridge.queue_free()

	# 数量变化：新增一个单位时必须全量初始化该批次，数量稳定后恢复零重写。
	var 合成 := WORLD_VIEW.new()
	add_child(合成)
	var 空桥 := GameBridge.new()
	合成.set("_bridge", 空桥)
	合成._refresh_entities(_构造单位批次(PackedFloat32Array([1.0, 2.0]), PackedFloat32Array([1.0, 1.0])))
	var 两单位写入 := int(合成.get("_初始变换写入次数"))
	check_eq(两单位写入, 2, "两个单位各写一次初始变换")
	合成._refresh_entities(_构造单位批次(
		PackedFloat32Array([1.0, 2.0, 3.0]), PackedFloat32Array([1.0, 1.0, 1.0])))
	check_eq(int(合成.get("_初始变换写入次数")), 两单位写入 + 3, "数量变化时全量重写该批次")
	合成._refresh_entities(_构造单位批次(
		PackedFloat32Array([1.0, 2.0, 3.0]), PackedFloat32Array([1.0, 1.0, 1.0])))
	check_eq(int(合成.get("_初始变换写入次数")), 两单位写入 + 3, "数量稳定后恢复零重写")
	合成.queue_free()
	空桥.free()


func _构造单位批次(xs: PackedFloat32Array, ys: PackedFloat32Array) -> Dictionary:
	var 数量 := xs.size()
	var ids := PackedInt64Array()
	for index in 数量:
		ids.append(index + 1)
	var 零整数 := PackedInt32Array()
	var 零浮点 := PackedFloat32Array()
	var 零长整 := PackedInt64Array()
	零整数.resize(数量)
	零浮点.resize(数量)
	零长整.resize(数量)
	return {
		"count": 数量,
		"ids": ids,
		"x": xs,
		"y": ys,
		"team": 零整数,
		"kind": 零整数,
		"unit_type": 零整数,
		"node_type": 零整数,
		"node_subtype": 零整数,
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
	}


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
		"node_subtype": 零整数,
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
