class_name WorldView
extends Node3D

const VOXEL_MESHER := preload("res://presentation/voxel_mesher.gd")
const VOX_MODEL := preload("res://presentation/vox_model.gd")

const VOXELS_PER_CELL := 16
# 纯单位口径：地形横向按格（四顶点高度场）生成，不切 16×16 子体素；
# TERRAIN_LAYER 只负责把高度层换算成 1/16 单位，模型与高度层共用这一密度。
const TERRAIN_LAYER := 1.0 / float(VOXELS_PER_CELL)

const RESOURCE_NODE_COLORS := [
	Color(0.36, 0.24, 0.12),
	Color(0.25, 0.6, 0.25),
	Color(0.86, 0.73, 0.16),
	Color(0.52, 0.52, 0.55),
]
const DROP_SITE_COLOR := Color(0.25, 0.75, 0.8)

# 实体种类、建筑状态、城门状态与建筑编号一律向 GameBridge 读取，
# 表现层不再保留任何数值枚举副本；模型路径同样由 GameBridge 给出。
const BUILDING_RUIN_COLOR := Color(0.24, 0.22, 0.2)
const BUILDING_FOUNDATION_TINT := Color(0.72, 0.66, 0.55)

const TERRAIN_GRASS_TOP := Color(0.34, 0.5, 0.24)
const TERRAIN_GRASS_SIDE := Color(0.38, 0.29, 0.18)
const TERRAIN_DIRT_TOP := Color(0.46, 0.35, 0.2)
const TERRAIN_DIRT_SIDE := Color(0.36, 0.27, 0.16)
const TERRAIN_CLIFF_TOP := Color(0.45, 0.45, 0.48)
const TERRAIN_CLIFF_SIDE := Color(0.37, 0.37, 0.4)
const TERRAIN_WATER := Color(0.16, 0.36, 0.62)

# 快照降频到 10~15Hz 后，单位按相邻快照间隔插值移动；间隔夹在 30Hz~4Hz 之间，
# 避免首帧或卡顿时出现瞬移/永远追不上。
const MIN_INTERP_SECONDS := 1.0 / 30.0
const MAX_INTERP_SECONDS := 0.25

const FOG_UNEXPLORED_COLOR := Color(0.0, 0.0, 0.0, 1.0)
const FOG_EXPLORED_COLOR := Color(0.32, 0.34, 0.38, 0.55)
const FOG_VISIBLE_COLOR := Color(0.0, 0.0, 0.0, 0.0)
const FOG_OFFSET := 0.04

class 单位批次:
	var 多重网格: MultiMesh
	var 偏移: Vector3
	var 单位编号 := PackedInt64Array()
	var 起点 := PackedVector3Array()
	var 终点 := PackedVector3Array()
	var 已用时长 := PackedFloat32Array()
	var 总时长 := PackedFloat32Array()
	var 活动槽位 := PackedInt32Array()
	# 上一帧「单位 -> 槽位」映射与上一帧实例总数：用于仅为本帧新增/换槽的单位写初始变换，
	# 静止单位只要槽位没变就沿用 MultiMesh 里已有的变换，不再每快照重传。
	var 上次槽位: Dictionary = {}
	var 当前槽位: Dictionary = {}
	var 需初始化槽位 := PackedInt32Array()
	var 上次实例数 := 0

	func 清空状态() -> void:
		单位编号.clear()
		起点.clear()
		终点.clear()
		已用时长.clear()
		总时长.clear()
		活动槽位.clear()
		当前槽位.clear()
		需初始化槽位.clear()

	func 追加(单位: int, 起点位置: Vector3, 终点位置: Vector3, 时长: float, 是否移动: bool) -> void:
		var 槽位 := 单位编号.size()
		单位编号.append(单位)
		起点.append(起点位置)
		终点.append(终点位置)
		已用时长.append(0.0)
		总时长.append(时长)
		if 是否移动:
			活动槽位.append(槽位)
		当前槽位[单位] = 槽位
		if int(上次槽位.get(单位, -1)) != 槽位:
			需初始化槽位.append(槽位)

	func 提交后记录槽位() -> void:
		上次槽位 = 当前槽位
		当前槽位 = {}

var _voxel_material: StandardMaterial3D
var _models: Dictionary = {}
# 由 GameBridge 给出的模型路径按种类/类型缓存，避免每帧重复跨语言取值；不是硬编码副本。
var _模型路径缓存: Dictionary = {}
var _建筑模型路径缓存: Dictionary = {}
var _单位批次表: Dictionary = {}
var _units: Dictionary = {}
var _fog: MultiMeshInstance3D
var _fog_states: PackedByteArray = PackedByteArray()
var _fog_version := -2
var _fog_synced := false
var _fog_width := 0
var _fog_height := 0
var _terrain_width := 0
var _terrain_height := 0
var _terrain_levels: PackedInt32Array = PackedInt32Array()
var _pending_vertex_heights: PackedInt32Array = PackedInt32Array()
var _pending_cell_colors: PackedColorArray = PackedColorArray()
var _pending_cell_side_colors: PackedColorArray = PackedColorArray()
var _pending_cell_drops: PackedInt32Array = PackedInt32Array()
var _bridge: GameBridge
var _selected_ids: Array = []
var _render_positions: Dictionary = {}
var _last_snapshot_ms := 0
# _提交单位批次 实际调用 set_instance_transform 的累计次数，供表现层自测断言静止单位不再被重传。
var _初始变换写入次数 := 0
var _selection_mesh: MultiMeshInstance3D
var _placement_mesh: MeshInstance3D
var _placement_material: StandardMaterial3D


func build_terrain(bridge: GameBridge) -> void:
	if not _prepare_terrain(bridge):
		return
	_build_terrain_mesh()


## 分帧构建地形：先准备格子数据并让出一帧让加载界面刷新，再生成整张网格。
## on_progress 收到 0..1 的进度，供加载场景驱动进度条。
func build_terrain_staged(bridge: GameBridge, on_progress: Callable = Callable()) -> void:
	if not _prepare_terrain(bridge):
		return
	_report_progress(on_progress, 0.5)
	await get_tree().process_frame
	_build_terrain_mesh()
	_report_progress(on_progress, 1.0)
	await get_tree().process_frame


func is_terrain_ready() -> bool:
	return _terrain_width > 0 and _terrain_height > 0 and _terrain_levels.size() > 0


func _prepare_terrain(bridge: GameBridge) -> bool:
	_bridge = bridge
	_terrain_width = bridge.TerrainWidth
	_terrain_height = bridge.TerrainHeight
	if _terrain_width == 0 or _terrain_height == 0:
		return false
	var types := bridge.TerrainTypes()
	var vertex_heights := PackedInt32Array(bridge.TerrainVertexHeights())
	if vertex_heights.size() != (_terrain_width + 1) * (_terrain_height + 1):
		return false
	var stride := _terrain_width + 1
	var cells := _terrain_width * _terrain_height
	var cell_colors := PackedColorArray()
	var cell_side_colors := PackedColorArray()
	var cell_drops := PackedInt32Array()
	cell_colors.resize(cells)
	cell_side_colors.resize(cells)
	cell_drops.resize(cells)
	_terrain_levels.resize(cells)
	for tile_y in _terrain_height:
		for tile_x in _terrain_width:
			var index := tile_y * _terrain_width + tile_x
			var base := tile_y * stride + tile_x
			var level := maxi(
				maxi(vertex_heights[base], vertex_heights[base + 1]),
				maxi(vertex_heights[base + stride], vertex_heights[base + stride + 1]))
			var is_water: bool = types[index] == 2
			var drop := 1 if is_water else 0
			_terrain_levels[index] = level - drop
			cell_colors[index] = _terrain_color(types[index], true)
			cell_side_colors[index] = _terrain_color(types[index], false)
			cell_drops[index] = drop
	_pending_vertex_heights = vertex_heights
	_pending_cell_colors = cell_colors
	_pending_cell_side_colors = cell_side_colors
	_pending_cell_drops = cell_drops
	return true


func _build_terrain_mesh() -> void:
	var mesh: ArrayMesh = VOXEL_MESHER.heightfield_mesh(
		_pending_vertex_heights, _terrain_width, _terrain_height, TERRAIN_LAYER,
		_pending_cell_colors, _pending_cell_side_colors, _pending_cell_drops)
	_pending_vertex_heights = PackedInt32Array()
	_pending_cell_colors = PackedColorArray()
	_pending_cell_side_colors = PackedColorArray()
	_pending_cell_drops = PackedInt32Array()
	var terrain := MeshInstance3D.new()
	terrain.name = "VoxelTerrain"
	terrain.mesh = mesh
	terrain.material_override = _get_voxel_material()
	terrain.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	add_child(terrain)
	_build_fog(_terrain_width, _terrain_height)


func _report_progress(on_progress: Callable, value: float) -> void:
	if on_progress.is_valid():
		on_progress.call(value)


## 接管加载场景预先建好的地形节点与状态，避免对局场景重新计算整张网格。
func adopt(source: WorldView) -> void:
	_bridge = source._bridge
	_terrain_width = source._terrain_width
	_terrain_height = source._terrain_height
	_terrain_levels = source._terrain_levels
	_fog_width = source._fog_width
	_fog_height = source._fog_height
	_fog_states = source._fog_states
	_fog_version = source._fog_version
	_fog_synced = source._fog_synced
	_voxel_material = source._voxel_material
	_render_positions = source._render_positions
	_单位批次表 = source._单位批次表
	_last_snapshot_ms = source._last_snapshot_ms
	for child in source.get_children():
		source.remove_child(child)
		add_child(child)
	_fog = null
	for child in get_children():
		if child.name == "Fog":
			_fog = child as MultiMeshInstance3D
	source.queue_free()


func refresh(bridge: GameBridge) -> void:
	var batch: Dictionary = bridge.SnapshotBatch()
	if not batch.is_empty():
		_refresh_entities(batch)
	_refresh_fog(bridge)


func _refresh_entities(batch: Dictionary) -> void:
	var ids: PackedInt64Array = batch["ids"]
	var positions_x: PackedFloat32Array = batch["x"]
	var positions_y: PackedFloat32Array = batch["y"]
	var teams: PackedInt32Array = batch["team"]
	var kinds: PackedInt32Array = batch["kind"]
	var unit_types: PackedInt32Array = batch["unit_type"]
	var node_types: PackedInt32Array = batch["node_type"]
	var node_subtypes: PackedInt32Array = batch["node_subtype"]
	var node_remainings: PackedInt32Array = batch["node_remaining"]
	var building_types: PackedInt32Array = batch["building_type"]
	var widths: PackedInt32Array = batch["width"]
	var heights: PackedInt32Array = batch["height"]
	var building_states: PackedInt32Array = batch["building_state"]
	var building_progresses: PackedFloat32Array = batch["building_progress"]
	var building_max_progresses: PackedFloat32Array = batch["building_max_progress"]
	var gate_states: PackedInt32Array = batch["gate_state"]
	var now := Time.get_ticks_msec()
	var interval := MIN_INTERP_SECONDS
	if _last_snapshot_ms > 0:
		interval = clampf(float(now - _last_snapshot_ms) / 1000.0, MIN_INTERP_SECONDS, MAX_INTERP_SECONDS)
	_last_snapshot_ms = now
	var prod_units: PackedInt64Array = batch["prod_unit"]
	var prod_ticks_lefts: PackedInt64Array = batch["prod_ticks_left"]
	var prod_ticks_totals: PackedInt64Array = batch["prod_ticks_total"]
	var prod_queues: PackedInt64Array = batch["prod_queue"]
	var prod_repeats: PackedInt64Array = batch["prod_repeat"]
	var alive: Dictionary = {}
	var 种类建筑: int = _bridge.KindBuilding
	var 种类资源点: int = _bridge.KindResourceNode
	for 批次: 单位批次 in _单位批次表.values():
		批次.清空状态()
	for index in int(batch["count"]):
		var kind: int = kinds[index]
		if kind == 种类建筑:
			var id: int = ids[index]
			alive[id] = true
			var building: Node3D = _units.get(id)
			if building == null:
				building = _create_building()
				_units[id] = building
			_update_building(building, {
				"id": id,
				"x": positions_x[index],
				"y": positions_y[index],
				"team": teams[index],
				"kind": kind,
				"node_type": node_types[index],
				"node_remaining": node_remainings[index],
				"building_type": building_types[index],
				"width": widths[index],
				"height": heights[index],
				"building_state": building_states[index],
				"building_progress": building_progresses[index],
				"building_max_progress": building_max_progresses[index],
				"gate_state": gate_states[index],
				"prod_unit": prod_units[index],
				"prod_ticks_left": prod_ticks_lefts[index],
				"prod_ticks_total": prod_ticks_totals[index],
				"prod_queue": prod_queues[index],
				"prod_repeat": prod_repeats[index],
			})
			var size_w: int = maxi(1, widths[index])
			var size_h: int = maxi(1, heights[index])
			var building_position := Vector3(
				positions_x[index] - 0.5 + size_w * 0.5,
				_ground_level_rect(positions_x[index], positions_y[index], size_w, size_h),
				positions_y[index] - 0.5 + size_h * 0.5)
			_render_positions[id] = building_position
		elif _is_visible_unit(kind, node_remainings[index], 种类资源点):
			var id: int = ids[index]
			alive[id] = true
			_登记单位(
				id, kind, teams[index], unit_types[index], node_types[index], node_subtypes[index],
				positions_x[index], positions_y[index], interval)
	for id in _units.keys():
		if not alive.has(id):
			var dead: Node3D = _units[id]
			dead.queue_free()
			_units.erase(id)
	for id in _render_positions.keys():
		if not alive.has(id):
			_render_positions.erase(id)
	_提交单位批次()
	_refresh_selection_rings()


func _is_visible_unit(kind: int, node_remaining: int, 种类资源点: int) -> bool:
	if kind == 种类资源点:
		return node_remaining > 0
	return true


func _登记单位(
	id: int, kind: int, team: int, unit_type: int, node_type: int, node_subtype: int,
	tile_x: float, tile_y: float, interval: float) -> void:
	var path: String = _单位模型路径(kind, unit_type, node_subtype)
	var 批次 := _取单位批次(path, _color_for(kind, team, node_type))
	var 目标 := Vector3(tile_x, _ground_level(tile_x, tile_y), tile_y)
	var 当前: Vector3 = _render_positions.get(id, 目标)
	批次.追加(id, 当前, 目标, interval, not 当前.is_equal_approx(目标))
	_render_positions[id] = 当前


func _取单位批次(path: String, color: Color) -> 单位批次:
	var key := "%s|%d" % [path, color.to_rgba32()]
	var cached: 单位批次 = _单位批次表.get(key)
	if cached != null:
		return cached
	var model := _model_for(path, color)
	var multimesh := MultiMesh.new()
	multimesh.transform_format = MultiMesh.TRANSFORM_3D
	multimesh.mesh = model["网格"]
	multimesh.instance_count = 0
	var instance := MultiMeshInstance3D.new()
	instance.multimesh = multimesh
	instance.material_override = _get_voxel_material()
	instance.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	add_child(instance)
	var 批次 := 单位批次.new()
	批次.多重网格 = multimesh
	批次.偏移 = model["偏移"]
	_单位批次表[key] = 批次
	return 批次


func _提交单位批次() -> void:
	for 批次: 单位批次 in _单位批次表.values():
		var 多重网格 := 批次.多重网格
		var 数量 := 批次.单位编号.size()
		var 偏移 := 批次.偏移
		if 数量 != 批次.上次实例数:
			# instance_count 变化会重置实例缓冲，此时必须全量重写。
			多重网格.instance_count = 数量
			批次.上次实例数 = 数量
			for 槽位 in 数量:
				多重网格.set_instance_transform(槽位, Transform3D(Basis(), 批次.起点[槽位] + 偏移))
				_初始变换写入次数 += 1
		else:
			# 数量未变：只初始化本帧新增或换槽的单位，静止单位沿用已有变换。
			for 槽位 in 批次.需初始化槽位:
				多重网格.set_instance_transform(槽位, Transform3D(Basis(), 批次.起点[槽位] + 偏移))
				_初始变换写入次数 += 1
		批次.提交后记录槽位()


func _process(delta: float) -> void:
	推进插值(delta)


## 按真实帧时间推进单位位置：相邻两次快照之间线性插值，快照降频也不会跳格。
## 只遍历仍在移动的槽位，读取按槽位索引的 Packed 数组；到位后移出活动表，静止单位零开销。
func 推进插值(经过秒: float) -> void:
	if 经过秒 <= 0.0:
		return
	var 有选中移动 := false
	for 批次: 单位批次 in _单位批次表.values():
		var 槽位序号 := 0
		var 活动 := 批次.活动槽位
		var 起点 := 批次.起点
		var 终点 := 批次.终点
		var 已用 := 批次.已用时长
		var 总时长 := 批次.总时长
		var 编号 := 批次.单位编号
		var 多重网格 := 批次.多重网格
		var 偏移 := 批次.偏移
		while 槽位序号 < 活动.size():
			var 槽位: int = 活动[槽位序号]
			var 时长: float = 总时长[槽位]
			var 累计: float = 已用[槽位] + 经过秒
			已用[槽位] = 累计
			var 进度 := 1.0
			if 时长 > 0.0:
				进度 = clampf(累计 / 时长, 0.0, 1.0)
			var 位置 := 起点[槽位].lerp(终点[槽位], 进度)
			多重网格.set_instance_transform(槽位, Transform3D(Basis(), 位置 + 偏移))
			var 单位: int = 编号[槽位]
			if 位置 != _render_positions.get(单位, 位置) and 单位 in _selected_ids:
				有选中移动 = true
			_render_positions[单位] = 位置
			if 时长 <= 0.0 or 累计 >= 时长:
				var 末尾 := 活动.size() - 1
				活动[槽位序号] = 活动[末尾]
				活动.resize(末尾)
			else:
				槽位序号 += 1
	if 有选中移动:
		_refresh_selection_rings()


func _create_building() -> Node3D:
	var building := Node3D.new()
	var visual := MeshInstance3D.new()
	visual.name = "VoxelBuilding"
	visual.material_override = _get_voxel_material()
	visual.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	building.add_child(visual)
	add_child(building)
	return building


func _update_building(building: Node3D, entity: Dictionary) -> void:
	var state: int = entity["building_state"]
	var type: int = int(entity.get("building_type", 0))
	if state == _bridge.BuildingStateComplete:
		var path: String = _建筑模型路径(type)
		if path.is_empty():
			_show_building_placeholder(building, entity)
			return
		if _bridge.BuildingTypeIsGate(type) and int(entity.get("gate_state", 0)) == _bridge.GateStateOpen:
			var 开启模型: String = _bridge.GateOpenModelPath(type)
			if not 开启模型.is_empty():
				path = 开启模型
		_show_building_model(building, entity, path)
	else:
		_清除类型名标签(building)
		_show_building_block(building, entity, state)


## 已完工但暂无专属 .vox 的建筑：统一用带建筑中文名的占位块，明确不是“无类型灰方块”。
func _show_building_placeholder(building: Node3D, entity: Dictionary) -> void:
	var type: int = int(entity.get("building_type", 0))
	_show_building_block(building, entity, _bridge.BuildingStateComplete)
	var label := building.get_node_or_null("NameLabel") as Label3D
	if label == null:
		label = Label3D.new()
		label.name = "NameLabel"
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.no_depth_test = true
		label.font_size = 48
		label.outline_size = 10
		label.modulate = Color(1.0, 0.95, 0.75)
		building.add_child(label)
	var 建筑名: String = _bridge.BuildingName(type)
	label.text = 建筑名 if not 建筑名.is_empty() else "建筑 %d" % type
	var size_w: int = maxi(1, int(entity["width"]))
	var size_h: int = maxi(1, int(entity["height"]))
	label.position = Vector3(size_w * 0.5, 2.2, size_h * 0.5)


func _清除类型名标签(building: Node3D) -> void:
	var label := building.get_node_or_null("NameLabel")
	if label != null:
		building.remove_child(label)
		label.queue_free()


func _show_building_model(building: Node3D, entity: Dictionary, path: String) -> void:
	_清除类型名标签(building)
	var size_w: int = maxi(1, int(entity["width"]))
	var size_h: int = maxi(1, int(entity["height"]))
	var team_color: Color = PlayerColors.color_of(entity["team"])
	if _bridge.BuildingTypeIsGate(int(entity.get("building_type", 0))) and int(entity.get("gate_state", 0)) == _bridge.GateStateLocked:
		team_color = team_color.darkened(0.45)
	var model := _model_for(path, team_color)
	var visual := building.get_node("VoxelBuilding") as MeshInstance3D
	var key := "model:%s:%d" % [path, team_color.to_rgba32()]
	if visual.get_meta("vox_key", "") != key:
		visual.mesh = model["网格"]
		visual.position = model["偏移"]
		visual.set_meta("vox_key", key)
	# 模型几何中心落在 footprint 中心，底面贴地；多格建筑取占地最高格避免陷入坡面。
	building.position = Vector3(
		entity["x"] - 0.5 + size_w * 0.5,
		_ground_level_rect(entity["x"], entity["y"], size_w, size_h),
		entity["y"] - 0.5 + size_h * 0.5)
	_update_production_label(building, entity, Vector3.ZERO)


func _show_building_block(building: Node3D, entity: Dictionary, state: int) -> void:
	var size_w: int = maxi(1, int(entity["width"]))
	var size_h: int = maxi(1, int(entity["height"]))
	var color := _building_color(entity, state)
	var layers := _building_layers(entity, state)
	var key := "%d:%d:%d:%d" % [size_w, size_h, layers, color.to_rgba32()]
	var visual := building.get_node("VoxelBuilding") as MeshInstance3D
	if visual.get_meta("vox_key", "") != key:
		var voxels := {}
		for voxel_y in range(0, layers):
			for voxel_z in range(0, size_h):
				for voxel_x in range(0, size_w):
					voxels[Vector3i(voxel_x, voxel_y, voxel_z)] = color
		visual.mesh = VOXEL_MESHER.greedy_mesh(
			voxels, Vector3(1.0, TERRAIN_LAYER, 1.0), true)
		visual.position = Vector3.ZERO
		visual.set_meta("vox_key", key)
	building.position = Vector3(
		entity["x"] - 0.5,
		_ground_level_rect(entity["x"], entity["y"], size_w, size_h),
		entity["y"] - 0.5)
	_update_production_label(building, entity, Vector3(size_w * 0.5, 0.0, size_h * 0.5))


const PROD_NONE := -1000000


func _update_production_label(
		building: Node3D, entity: Dictionary, center: Vector3) -> void:
	var current: int = entity.get("prod_unit", PROD_NONE)
	var queue: int = entity.get("prod_queue", 0)
	var repeat: int = entity.get("prod_repeat", 0)
	var label := building.get_node_or_null("ProdLabel") as Label3D
	if current <= PROD_NONE and queue <= 0 and repeat == 0:
		if label != null:
			label.queue_free()
		return
	if label == null:
		label = Label3D.new()
		label.name = "ProdLabel"
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.no_depth_test = true
		label.font_size = 64
		label.outline_size = 14
		label.modulate = Color(1.0, 0.95, 0.75)
		building.add_child(label)
	var lines: PackedStringArray = []
	if current > PROD_NONE:
		var ticks_left: int = entity.get("prod_ticks_left", 0)
		var ticks_total: int = maxi(1, int(entity.get("prod_ticks_total", 1)))
		lines.append("训练中 %s %d/%d" % [_bridge.UnitName(current), ticks_left, ticks_total])
	if queue > 0:
		lines.append("队列 %d" % queue)
	if repeat != 0:
		lines.append("连续生产")
	label.text = "\n".join(lines)
	label.position = Vector3(center.x, 1.9, center.z)


func _building_layers(entity: Dictionary, state: int) -> int:
	# 层数翻倍，配合 TERRAIN_LAYER = 1/16 保持地基/废墟块的视觉高度不变。
	if state == _bridge.BuildingStateRuins:
		return 2
	if state == _bridge.BuildingStateComplete:
		return 22
	var progress: float = entity["building_progress"]
	var max_progress: float = max(1.0, entity["building_max_progress"])
	return 4 + int(round(clamp(progress / max_progress, 0.0, 1.0) * 18.0))


func _building_color(entity: Dictionary, state: int) -> Color:
	if state == _bridge.BuildingStateRuins:
		return BUILDING_RUIN_COLOR
	var team_color: Color = PlayerColors.color_of(entity["team"])
	if state == _bridge.BuildingStateComplete:
		return team_color.darkened(0.15)
	return BUILDING_FOUNDATION_TINT.lerp(team_color, 0.35)


func _model_for(path: String, color: Color, scale: float = TERRAIN_LAYER) -> Dictionary:
	var key := "%s|%d|%.4f" % [path, color.to_rgba32(), scale]
	if _models.has(key):
		return _models[key]
	var model := VOX_MODEL.加载模型(path, color, scale)
	_models[key] = model
	return model


func _get_voxel_material() -> StandardMaterial3D:
	if _voxel_material != null:
		return _voxel_material
	_voxel_material = StandardMaterial3D.new()
	_voxel_material.vertex_color_use_as_albedo = true
	_voxel_material.roughness = 0.9
	# 贪心网格已剔除内部面；关闭背面剔除让单位/地形没有绕序瑕疵。
	_voxel_material.cull_mode = BaseMaterial3D.CULL_DISABLED
	return _voxel_material


func _terrain_color(type: int, is_top: bool) -> Color:
	match type:
		1:
			return TERRAIN_DIRT_TOP if is_top else TERRAIN_DIRT_SIDE
		2:
			return TERRAIN_WATER
		3:
			return TERRAIN_CLIFF_TOP if is_top else TERRAIN_CLIFF_SIDE
		_:
			return TERRAIN_GRASS_TOP if is_top else TERRAIN_GRASS_SIDE


func _ground_level(tile_x: float, tile_y: float) -> float:
	var x := int(floor(tile_x))
	var y := int(floor(tile_y))
	if x < 0 or y < 0 or x >= _terrain_width or y >= _terrain_height:
		return 0.0
	var index := y * _terrain_width + x
	if index >= _terrain_levels.size():
		return 0.0
	return _terrain_levels[index] * TERRAIN_LAYER


func _ground_level_rect(tile_x: float, tile_y: float, size_w: int, size_h: int) -> float:
	var x := int(floor(tile_x))
	var y := int(floor(tile_y))
	var level := 0
	for cell_y in size_h:
		for cell_x in size_w:
			level = maxi(level, _height_at(x + cell_x, y + cell_y))
	return level * TERRAIN_LAYER


func _种类模型路径(kind: int) -> String:
	if not _模型路径缓存.has(kind):
		_模型路径缓存[kind] = _bridge.KindModelPath(kind)
	return _模型路径缓存[kind]


## 普通战斗单位按兵种取专属模型；野生动物按物种取；村民、僧侣、船只等特殊实体仍按种类取。
func _单位模型路径(kind: int, unit_type: int, node_subtype: int) -> String:
	if kind == _bridge.KindHuntingAnimal:
		return _动物模型路径(node_subtype)
	var 按兵种: bool = kind == _bridge.KindUnit \
		or (kind == _bridge.KindVillager and unit_type == _bridge.UnitTypeFishingShip)
	if 按兵种:
		var 键 := "unit:%d" % unit_type
		if not _模型路径缓存.has(键):
			_模型路径缓存[键] = _bridge.UnitModelPath(unit_type)
		return _模型路径缓存[键]
	return _种类模型路径(kind)


func _动物模型路径(species: int) -> String:
	var 键 := "animal:%d" % species
	if not _模型路径缓存.has(键):
		_模型路径缓存[键] = _bridge.AnimalModelPath(species)
	return _模型路径缓存[键]


func _建筑模型路径(building_type: int) -> String:
	if not _建筑模型路径缓存.has(building_type):
		_建筑模型路径缓存[building_type] = _bridge.BuildingModelPath(building_type)
	return _建筑模型路径缓存[building_type]


func _color_for(kind: int, team: int, node_type: int) -> Color:
	if kind == _bridge.KindResourceNode:
		return RESOURCE_NODE_COLORS[node_type]
	if kind == _bridge.KindDropSite:
		return DROP_SITE_COLOR
	return PlayerColors.color_of(team)


func _build_fog(width: int, height: int) -> void:
	_fog_width = width
	_fog_height = height
	_fog_states = PackedByteArray()
	_fog_version = -2
	_fog_synced = false
	var quad := QuadMesh.new()
	quad.size = Vector2(1.0, 1.0)
	var mesh := MultiMesh.new()
	mesh.transform_format = MultiMesh.TRANSFORM_3D
	mesh.use_colors = true
	mesh.mesh = quad
	mesh.instance_count = width * height
	var basis := Basis(Vector3.RIGHT, -PI / 2.0)
	for y in height:
		for x in width:
			var origin := Vector3(x + 0.5, _height_at(x, y) * TERRAIN_LAYER + FOG_OFFSET, y + 0.5)
			mesh.set_instance_transform(y * width + x, Transform3D(basis, origin))
	var material := StandardMaterial3D.new()
	material.albedo_color = Color(1.0, 1.0, 1.0, 1.0)
	material.vertex_color_use_as_albedo = true
	material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.cull_mode = BaseMaterial3D.CULL_DISABLED
	_fog = MultiMeshInstance3D.new()
	_fog.name = "Fog"
	_fog.multimesh = mesh
	_fog.material_override = material
	add_child(_fog)


func _height_at(tile_x: int, tile_y: int) -> int:
	var index := tile_y * _terrain_width + tile_x
	if index < 0 or index >= _terrain_levels.size():
		return 0
	return _terrain_levels[index]


func _refresh_fog(bridge: GameBridge) -> void:
	if _fog == null:
		return
	var version: int = int(bridge.VisionVersion)
	if _fog_synced and version == _fog_version:
		return
	_fog_version = version
	_fog_synced = true
	var states: PackedByteArray = bridge.VisionStates()
	if states.size() < _fog_width * _fog_height:
		# 没有视野数据（例如回放的观战视角）：直接隐藏迷雾，展示完整地图。
		_fog.visible = false
		_fog_states = PackedByteArray()
		return
	_fog.visible = true
	if _fog_states.size() != states.size():
		_fog_states.resize(states.size())
		_fog_states.fill(255)
	var mesh := _fog.multimesh
	for index in states.size():
		var state: int = states[index]
		if state == _fog_states[index]:
			continue
		_fog_states[index] = state
		match state:
			2:
				mesh.set_instance_color(index, FOG_VISIBLE_COLOR)
			1:
				mesh.set_instance_color(index, FOG_EXPLORED_COLOR)
			_:
				mesh.set_instance_color(index, FOG_UNEXPLORED_COLOR)


## 同步视野并按版本复用：未变化时不取位图；返回当前缓存位图供小地图复用，避免同帧重复跨语言拷贝。
func 同步视野(bridge: GameBridge) -> PackedByteArray:
	_refresh_fog(bridge)
	return _fog_states

func set_selection(ids: Array) -> void:
	_selected_ids = ids.duplicate()
	_refresh_selection_rings()


func ground_level_at(tile_x: float, tile_y: float) -> float:
	return _ground_level(tile_x, tile_y)


func _ensure_selection_mesh() -> void:
	if _selection_mesh != null:
		return
	var torus := TorusMesh.new()
	torus.inner_radius = 0.26
	torus.outer_radius = 0.4
	torus.rings = 20
	torus.ring_segments = 8
	var mesh := MultiMesh.new()
	mesh.transform_format = MultiMesh.TRANSFORM_3D
	mesh.mesh = torus
	_selection_mesh = MultiMeshInstance3D.new()
	_selection_mesh.name = "SelectionRings"
	_selection_mesh.multimesh = mesh
	_selection_mesh.material_override = _flat_material(Color(0.35, 1.0, 0.4, 0.85))
	_selection_mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_selection_mesh)


func _refresh_selection_rings() -> void:
	_ensure_selection_mesh()
	var transforms: Array[Transform3D] = []
	for id in _selected_ids:
		if not _render_positions.has(id):
			continue
		var position: Vector3 = _render_positions[id]
		transforms.append(Transform3D(Basis(), Vector3(position.x, position.y + 0.03, position.z)))
	var mesh := _selection_mesh.multimesh
	mesh.instance_count = transforms.size()
	_selection_mesh.set_visible(not transforms.is_empty())
	for index in transforms.size():
		mesh.set_instance_transform(index, transforms[index])


func show_placement(building_type: int, cell_x: int, cell_y: int, is_valid: bool) -> void:
	if cell_x < 0 or cell_y < 0:
		hide_placement()
		return
	_ensure_placement_mesh()
	var size_width := maxi(1, _bridge.BuildingWidth(building_type))
	var size_height := maxi(1, _bridge.BuildingHeight(building_type))
	var ground := _ground_level_rect(float(cell_x), float(cell_y), size_width, size_height)
	_placement_mesh.position = Vector3(
		cell_x + size_width * 0.5, ground + 0.5, cell_y + size_height * 0.5)
	_placement_mesh.scale = Vector3(size_width, 1.0, size_height)
	_placement_material.albedo_color = Color(0.35, 1.0, 0.4, 0.35) if is_valid else Color(1.0, 0.3, 0.25, 0.35)
	_placement_mesh.show()


func hide_placement() -> void:
	if _placement_mesh != null:
		_placement_mesh.hide()


func _ensure_placement_mesh() -> void:
	if _placement_mesh != null:
		return
	var box := BoxMesh.new()
	box.size = Vector3.ONE
	_placement_material = _flat_material(Color(0.35, 1.0, 0.4, 0.35))
	_placement_mesh = MeshInstance3D.new()
	_placement_mesh.name = "PlacementPreview"
	_placement_mesh.mesh = box
	_placement_mesh.material_override = _placement_material
	_placement_mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_placement_mesh)


func _flat_material(color: Color) -> StandardMaterial3D:
	var material := StandardMaterial3D.new()
	material.albedo_color = color
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	material.cull_mode = BaseMaterial3D.CULL_DISABLED
	return material
