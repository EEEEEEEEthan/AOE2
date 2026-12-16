extends TestBase

## 表现层基础自测合并入口：加载页、相机、体素网格与地图编辑器在同一个 Godot 进程内顺序运行，
## 复用已加载的引擎与场景资源，减少重复启动。合并自 loading / camera / voxel / map_editor。

const LOADING_SCENE := "res://presentation/loading.tscn"
const WORLD_VIEW := preload("res://presentation/world_view.gd")
const MESHER := preload("res://presentation/voxel_mesher.gd")
const 体素模型 := preload("res://presentation/vox_model.gd")
const 地图编辑器模型 := preload("res://tools/map_editor_model.gd")
const 地图编辑器存档路径 := "user://map_editor_test.json"

const MODEL_PATHS := [
	"res://assets/vox/村民.vox",
	"res://assets/vox/士兵.vox",
	"res://assets/vox/树.vox",
	"res://assets/vox/城镇中心投放.vox",
	"res://assets/vox/城镇中心.vox",
	"res://assets/vox/房屋.vox",
	"res://assets/vox/兵营.vox",
	"res://assets/vox/石墙.vox",
	"res://assets/vox/箭塔.vox",
	"res://assets/vox/市场.vox",
]

# BuildingTypes TownCenter..Market 各自一个模型文件。
const BUILDING_MODEL_PATHS := [
	"res://assets/vox/城镇中心.vox",
	"res://assets/vox/房屋.vox",
	"res://assets/vox/兵营.vox",
	"res://assets/vox/石墙.vox",
	"res://assets/vox/箭塔.vox",
	"res://assets/vox/市场.vox",
]

func run() -> void:
	_加载页()
	_相机()
	_体素()
	_资产引用()
	_地图编辑器()


func _加载页() -> void:
	check(get_node_or_null("/root/MatchSetup") != null, "match setup autoload is registered")

	var loading_scene := load(LOADING_SCENE) as PackedScene
	check(loading_scene != null, "loading scene loads")
	if loading_scene == null:
		return
	var loading := loading_scene.instantiate()
	check(loading is Control, "loading root is a control")
	check(loading.get_node("%MapNameLabel") is Label, "loading shows the map name")
	check(loading.get_node("%PlayersList") is VBoxContainer, "loading lists players")
	check(loading.get_node("%ProgressBar") is ProgressBar, "loading has a progress bar")
	check(loading.get_node("%ProgressLabel") is Label, "loading shows progress text")
	check(loading.get_node("%TipLabel") is Label, "loading shows a random tip")
	check(loading.get_node("%ErrorLabel") is Label, "loading has an error slot")
	loading.free()

	var world := WORLD_VIEW.new()
	check(world.has_method("build_terrain_staged"), "world view can build terrain across frames")
	check(world.has_method("adopt"), "world view can adopt prebuilt terrain")
	world.free()


func _相机() -> void:
	_check_edge_amount()
	_check_edge_speed()
	_check_drag_clamp()
	_check_edge_scroll_setting()


func _check_edge_amount() -> void:
	var camera := IsoCamera.new()
	camera.edge_scroll_margin = 24.0
	add_child(camera)
	check_eq(int(round(camera._edge_amount(0.0, 100.0) * 100.0)), -100,
			"left edge scrolls fully")
	check_eq(int(round(camera._edge_amount(12.0, 100.0) * 100.0)), -50,
			"half margin scrolls at half rate")
	check_eq(int(round(camera._edge_amount(50.0, 100.0) * 100.0)), 0,
			"center does not edge scroll")
	check_eq(int(round(camera._edge_amount(100.0, 100.0) * 100.0)), 100,
			"right edge scrolls fully")
	camera.queue_free()


func _check_edge_speed() -> void:
	var camera := IsoCamera.new()
	add_child(camera)
	check(is_equal_approx(camera._edge_velocity(1.0, 0.0).length(), IsoCamera.EDGE_SCROLL_SPEED),
			"full edge scroll reaches the configured speed")
	check(is_equal_approx(camera._edge_velocity(0.0, -1.0).length(), IsoCamera.EDGE_SCROLL_SPEED),
			"vertical edge scroll reaches the configured speed")
	check(camera._edge_velocity(0.0, 0.0) == Vector3.ZERO,
			"center produces no edge velocity")
	camera.queue_free()


func _check_drag_clamp() -> void:
	var camera := IsoCamera.new()
	add_child(camera)
	camera.focus = Vector3(16.0, 0.0, 16.0)
	var before := camera.focus
	camera._drag_by(Vector2.ZERO)
	check(camera.focus.is_equal_approx(before), "zero drag leaves focus unchanged")
	camera._drag_by(Vector2(100000.0, 100000.0))
	check(camera.focus.x >= 0.0 and camera.focus.x <= camera.grid_width,
			"drag keeps focus inside the grid on x")
	check(camera.focus.z >= 0.0 and camera.focus.z <= camera.grid_height,
			"drag keeps focus inside the grid on z")
	camera.queue_free()


func _check_edge_scroll_setting() -> void:
	var store := get_node("/root/Settings") as SettingsStore
	if store == null:
		return
	var camera := IsoCamera.new()
	add_child(camera)
	var original := bool(store.value(SettingsStore.SECTION_GAME, "edge_scroll"))
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", false)
	check(not camera._edge_scroll_allowed(), "edge scroll follows the settings toggle")
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", true)
	check(camera._edge_scroll_allowed(), "edge scroll is enabled by default setting")
	camera.edge_scroll_enabled = false
	check(not camera._edge_scroll_allowed(), "local flag can force edge scroll off")
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", original)
	var original_speed := int(store.value(SettingsStore.SECTION_GAME, "scroll_speed"))
	var base_speed := camera._edge_velocity(1.0, 0.0).length()
	store.set_value(SettingsStore.SECTION_GAME, "scroll_speed", original_speed * 2)
	check(is_equal_approx(camera._edge_velocity(1.0, 0.0).length(), base_speed * 2.0),
			"edge scroll speed follows the scroll speed setting")
	store.set_value(SettingsStore.SECTION_GAME, "scroll_speed", original_speed)
	camera.queue_free()


func _体素() -> void:
	var block := {}
	for x in 2:
		for z in 2:
			block[Vector3i(x, 0, z)] = Color.RED
	var full: ArrayMesh = MESHER.greedy_mesh(block, Vector3.ONE, false)
	check_eq(full.get_surface_count(), 1, "voxel block surface count")
	var full_vertices: PackedVector3Array = full.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	check_eq(full_vertices.size(), 36, "2x2 block greedy merges into 6 quads")
	var trimmed: ArrayMesh = MESHER.greedy_mesh(block, Vector3.ONE, true)
	var trimmed_vertices: PackedVector3Array = trimmed.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	check_eq(trimmed_vertices.size(), 30, "terrain drop bottom face leaves 5 quads")

	var flat_heights := PackedInt32Array([0, 0, 0, 0])
	var flat_colors := PackedColorArray([Color.GREEN])
	var side_colors := PackedColorArray([Color.DARK_GREEN])
	var no_drop := PackedInt32Array([0])
	var flat_mesh: ArrayMesh = MESHER.heightfield_mesh(
		flat_heights, 1, 1, 0.125, flat_colors, side_colors, no_drop)
	check(_min_y(flat_mesh) < 0.0, "heightfield extends boundary wall below top")

	var steep_heights := PackedInt32Array([8, 0, 0, 0])
	var steep_mesh: ArrayMesh = MESHER.heightfield_mesh(
		steep_heights, 1, 1, 0.125, flat_colors, side_colors, no_drop)
	check(_max_y(steep_mesh) - _min_y(steep_mesh) > _max_y(flat_mesh) - _min_y(flat_mesh),
		"steep cell raises taller side walls than flat ground")

	var sunk_mesh: ArrayMesh = MESHER.heightfield_mesh(
		flat_heights, 1, 1, 0.125, flat_colors, side_colors, PackedInt32Array([1]))
	check(is_equal_approx(_max_y(flat_mesh) - _max_y(sunk_mesh), 0.125),
		"sunken cell sits one layer below its neighbours")

	# 缓坡：两格共享顶点从 0 抬到 2 层（<= MaxWalkableSlope），顶面应连续过渡、无台阶侧壁。
	var ramp_heights := PackedInt32Array([0, 0, 0, 2, 2, 2])
	var ramp_colors := PackedColorArray([Color.GREEN, Color.GREEN])
	var ramp_sides := PackedColorArray([Color.DARK_GREEN, Color.DARK_GREEN])
	var ramp_drops := PackedInt32Array([0, 0])
	var ramp_mesh: ArrayMesh = MESHER.heightfield_mesh(
		ramp_heights, 2, 1, 0.125, ramp_colors, ramp_sides, ramp_drops)
	var ramp_up := _up_vertices(ramp_mesh)
	var low_edge := _vertices_near(ramp_up, 2, 0.0)
	var high_edge := _vertices_near(ramp_up, 2, 1.0)
	check(low_edge.size() > 0 and _all_near(low_edge, 0.0),
		"gentle ramp keeps shared low edge at 0 instead of flattening to max")
	check(high_edge.size() > 0 and _all_near(high_edge, 0.25),
		"gentle ramp keeps shared high edge at two layers")
	check(_no_side_faces_at(ramp_mesh, 0, 1.0),
		"gentle ramp has no vertical wall on the shared interior edge")

	for path: String in MODEL_PATHS:
		var model: Dictionary = 体素模型.加载模型(path, Color(0.82, 0.22, 0.2), 0.125)
		var mesh: Variant = model["网格"]
		check(mesh != null, "%s loaded" % path)
		if mesh != null:
			check_eq((mesh as ArrayMesh).get_surface_count(), 1, "%s one surface" % path)
			check((mesh as ArrayMesh).get_aabb().size.length() > 0.0, "%s has volume" % path)

	check_eq(BUILDING_MODEL_PATHS.size(), 6, "six building types have a model")
	for path: String in BUILDING_MODEL_PATHS:
		var model: Dictionary = 体素模型.加载模型(path, Color(0.82, 0.22, 0.2), 0.125)
		var mesh: Variant = model["网格"]
		check(mesh != null, "building model %s loads" % path)
		if mesh != null:
			check((mesh as ArrayMesh).get_aabb().size.length() > 0.0, "building model %s has volume" % path)

	var 桥接 := GameBridge.new()
	add_child(桥接)
	for 城门类型 in [桥接.BuildingTypeGate, 桥接.BuildingTypePalisadeGate]:
		var 开启路径: String = 桥接.GateOpenModelPath(城门类型)
		check(not 开启路径.is_empty(), "gate type %d has an open model" % 城门类型)
		if not 开启路径.is_empty():
			var 开启模型: Dictionary = 体素模型.加载模型(开启路径, Color(0.82, 0.22, 0.2), 0.125)
			var 开启网格: Variant = 开启模型["网格"]
			check(开启网格 != null, "gate open model %s loads" % 开启路径)
			if 开启网格 != null:
				check((开启网格 as ArrayMesh).get_aabb().size.length() > 0.0,
					"gate open model %s has volume" % 开启路径)
	桥接.queue_free()


func _资产引用() -> void:
	# 资产自检：assets/vox 只放 PresentationCatalog 运行时引用的模型（生成器零件已移到
	# .voxels/parts 构建期目录，不在运行时目录）；目录内不得存在内容逐字节重复的文件。
	# 防止死资源与重复文件再次堆积。
	var bridge := GameBridge.new()
	add_child(bridge)
	var referenced := {}
	for kind in [bridge.KindUnit, bridge.KindVillager, bridge.KindResourceNode,
			bridge.KindDropSite, bridge.KindMonk, bridge.KindTradeCart,
			bridge.KindHuntingAnimal, bridge.KindTransportShip, bridge.KindTradeShip]:
		referenced[bridge.KindModelPath(kind)] = true
	for type in range(int(bridge.UnitTypeCount)):
		referenced[bridge.UnitModelPath(type)] = true
	for type in [-1, -2, -3, -4, -5, -6, -7, -8, -9]:
		referenced[bridge.UnitModelPath(type)] = true
	for type in range(1, int(bridge.BuildingTypeMaxKnown) + 1):
		var building_path: String = bridge.BuildingModelPath(type)
		if not building_path.is_empty():
			referenced[building_path] = true
		var gate_open_path: String = bridge.GateOpenModelPath(type)
		if not gate_open_path.is_empty():
			referenced[gate_open_path] = true
	for species in range(1, int(bridge.AnimalSpeciesMaxKnown) + 1):
		referenced[bridge.AnimalModelPath(species)] = true

	var directory := DirAccess.open("res://assets/vox")
	check(directory != null, "assets/vox 目录可打开")
	if directory != null:
		var hash_to_name := {}
		for file_name in directory.get_files():
			if not file_name.ends_with(".vox"):
				continue
			var path := "res://assets/vox/" + file_name
			var bytes := FileAccess.get_file_as_bytes(path)
			check(not bytes.is_empty(), "%s 可读且非空" % file_name)
			var digest := _sha256(bytes)
			if hash_to_name.has(digest):
				check(false, "%s 与 %s 内容逐字节重复" % [file_name, hash_to_name[digest]])
			else:
				hash_to_name[digest] = file_name
			check_true(referenced.has(path), "%s 被 PresentationCatalog 引用" % file_name)
			_检查无内部体素(path, file_name)
			_检查网格规模不增(path, file_name)
	bridge.queue_free()


# 当前模型的 greedy_mesh 实测顶点数基线，即 6 × 合并后四边形数。
# 外壳内部形成的封闭空腔不可见，网格器必须剔除腔体面，顶点数不得超过该基线。
const 网格顶点基线 := {
	"伐木场.vox": 258, "侦察骑兵.vox": 468, "修道院.vox": 486, "僧侣.vox": 282,
	"兵营.vox": 366, "农田.vox": 1230, "冠军剑士.vox": 252, "冲车.vox": 252,
	"攻城塔.vox": 1500,
	"剑士.vox": 252, "加固墙.vox": 288, "双手剑士.vox": 246, "喷火船.vox": 360,
	"圣骑士.vox": 492, "城堡.vox": 1422, "城镇中心.vox": 22554, "城镇中心投放.vox": 168,
	"城门.vox": 264, "城门开启.vox": 168, "士兵.vox": 282, "大学.vox": 390,
	"奇观.vox": 1080, "市场.vox": 444, "弓兵.vox": 306, "弩兵.vox": 258,
	"弩炮.vox": 282, "强弩兵.vox": 258, "战舰.vox": 396, "戟兵.vox": 306,
	"房屋.vox": 294, "投石机.vox": 354, "投石车.vox": 246, "攻城武器工厂.vox": 384,
	"散兵.vox": 264, "木栅栏.vox": 84, "木栅栏城门开启.vox": 168, "村民.vox": 174,
	"树.vox": 180, "武装步兵.vox": 252, "渔船.vox": 348, "火枪手.vox": 258,
	"火炮.vox": 228, "炮船.vox": 348, "爆破船.vox": 372, "狼.vox": 504,
	"石墙.vox": 264, "码头.vox": 834, "磨坊.vox": 480, "箭塔.vox": 444,
	"精锐散兵.vox": 264, "羊.vox": 330, "贸易船.vox": 348, "贸易车.vox": 372,
	"轻骑兵.vox": 498, "运输船.vox": 216, "采矿营.vox": 300, "重装骑射手.vox": 570,
	"野猪.vox": 468, "铁匠铺.vox": 366, "长剑士.vox": 252, "长弓兵.vox": 306,
	"长枪兵.vox": 282, "长矛兵.vox": 276, "靶场.vox": 480, "马厩.vox": 480,
	"骆驼兵.vox": 384, "骑兵.vox": 480, "骑士.vox": 480, "骑射手.vox": 552,
	"鹿.vox": 516,
}


func _检查网格规模不增(path: String, file_name: String) -> void:
	check_true(网格顶点基线.has(file_name), "%s 有网格顶点基线" % file_name)
	if not 网格顶点基线.has(file_name):
		return
	var model: Dictionary = 体素模型.加载模型(path, Color(0.82, 0.22, 0.2), 0.125)
	var mesh := model["网格"] as ArrayMesh
	check(mesh != null, "%s 可网格化" % file_name)
	if mesh == null:
		return
	var 顶点数: int = (mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX] as PackedVector3Array).size()
	check(顶点数 <= int(网格顶点基线[file_name]),
		"%s 顶点数 %d 不超过旧基线 %d" % [file_name, 顶点数, int(网格顶点基线[file_name])])


func _检查无内部体素(path: String, file_name: String) -> void:
	# 防回归：.vox 不得保留六邻格全被占用的不透明体素（它们不产生可见面，只会增加体积与解析耗时）。
	var 解析: Dictionary = 体素模型._解析(path)
	var 体素表: Dictionary = 解析["体素表"]
	var 调色板: Array = 解析["调色板"]
	var 内部数量 := 0
	for 坐标: Vector3i in 体素表:
		var 颜色索引: int = 体素表[坐标]
		var 下标 := 颜色索引 - 1
		if 下标 >= 0 and 下标 < 调色板.size() and (调色板[下标] as Color).a < 1.0:
			continue
		var 被包裹 := true
		for 偏移: Vector3i in [
				Vector3i(1, 0, 0), Vector3i(-1, 0, 0),
				Vector3i(0, 1, 0), Vector3i(0, -1, 0),
				Vector3i(0, 0, 1), Vector3i(0, 0, -1)]:
			var 邻居 := 坐标 + 偏移
			if not 体素表.has(邻居):
				被包裹 = false
				break
			var 邻居下标: int = 体素表[邻居] - 1
			if 邻居下标 >= 0 and 邻居下标 < 调色板.size() and (调色板[邻居下标] as Color).a < 1.0:
				被包裹 = false
				break
		if 被包裹:
			内部数量 += 1
	check_eq(内部数量, 0, "%s 不含内部不可见体素" % file_name)


func _sha256(bytes: PackedByteArray) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	context.update(bytes)
	return context.finish().hex_encode()


func _地图编辑器() -> void:
	var model: 地图编辑器模型 = 地图编辑器模型.new()
	model.new_map(8, 8)
	check_eq(model.width, 8, "new map width")
	check_eq(model.type_at(0, 0), 地图编辑器模型.TYPE_GRASS, "new map default grass")

	model.begin_stroke()
	model.raise_height(4, 4, 1, 2)
	var raised := model.height_at(4, 4)
	model.end_stroke()
	check(raised > 0, "raise height changes cell")
	model.undo()
	check_eq(model.height_at(4, 4), 0, "undo restores height")
	model.redo()
	check_eq(model.height_at(4, 4), raised, "redo reapplies height")

	model.begin_stroke()
	model.paint_type(2, 2, 0, 地图编辑器模型.TYPE_WATER)
	model.end_stroke()
	check_eq(model.type_at(2, 2), 地图编辑器模型.TYPE_WATER, "paint type water")
	model.undo()
	check_eq(model.type_at(2, 2), 地图编辑器模型.TYPE_GRASS, "undo restores type")
	model.redo()
	check_eq(model.type_at(2, 2), 地图编辑器模型.TYPE_WATER, "redo restores type")

	model.begin_stroke()
	model.add_placement(地图编辑器模型.KIND_SPAWN, 1, 1, 0, 0, 0)
	model.add_placement(地图编辑器模型.KIND_RESOURCE, 6, 6, 0, 0, 300)
	model.add_placement(地图编辑器模型.KIND_BUILDING, 4, 1, 0, 0, 0, 0, 2)
	model.add_placement(地图编辑器模型.KIND_UNIT, 2, 6, 0, 0, 0, 0, 0, 0)
	model.end_stroke()
	check_eq(model.placements.size(), 4, "placements added")
	model.undo()
	check_eq(model.placements.size(), 0, "undo removes placements")
	model.redo()
	check_eq(model.placements.size(), 4, "redo restores placements")

	model.set_player_civ(0, 1)
	model.set_player_resource(0, "wood", 640)
	model.set_player_resource(0, "food", 280)

	var bridge := MapEditorBridge.new()
	add_child(bridge)
	var save_result := model.save_map(bridge, 地图编辑器存档路径)
	check(save_result.get("ok", false), "save map to json")
	var loaded: 地图编辑器模型 = 地图编辑器模型.new()
	var load_result := loaded.load_map(bridge, 地图编辑器存档路径)
	check(load_result["ok"], "load map from json")
	check_eq(loaded.width, 8, "loaded width")
	check_eq(loaded.height_at(4, 4), raised, "roundtrip keeps height")
	check_eq(loaded.type_at(2, 2), 地图编辑器模型.TYPE_WATER, "roundtrip keeps type")
	check_eq(loaded.placements.size(), 4, "roundtrip keeps placements")
	check_eq(int(loaded.player_at(0)["civ"]), 1, "roundtrip keeps player civ")
	check_eq(int(loaded.player_at(0)["wood"]), 640, "roundtrip keeps player starting wood")

	var map_data := bridge.LoadMap(地图编辑器存档路径)
	check_eq(map_data["starts"].size(), 1, "saved map derives player starts")
	check_eq(int(map_data["resources"]), 1, "saved map derives resource points")

	var game := GameBridge.new()
	add_child(game)
	check(game.StartFromMap(地图编辑器存档路径, -1, PackedInt32Array()), "start a match from the saved map")
	check_true(game.HasSession, "saved map starts a playable session")
	check_eq(game.TerrainWidth, 8, "saved map keeps its width in a match")
	var states := game.PlayerStates()
	check_eq(int(states[0]["wood"]), 640, "starting wood from map applies in match")
	check_eq(int(states[0]["food"]), 280, "starting food from map applies in match")
	check_eq(game.PlayerCivilization(0), 1, "starting civ from map applies in match")
	game.queue_free()

	var walled: 地图编辑器模型 = 地图编辑器模型.new()
	walled.new_map(8, 8)
	walled.begin_stroke()
	walled.add_placement(地图编辑器模型.KIND_SPAWN, 1, 3, 0, 0, 0)
	walled.add_placement(地图编辑器模型.KIND_SPAWN, 6, 3, 1, 0, 0)
	walled.add_placement(地图编辑器模型.KIND_RESOURCE, 6, 1, 0, 0, 300)
	for cell_y in 8:
		walled.paint_type(3, cell_y, 0, 地图编辑器模型.TYPE_CLIFF)
	walled.end_stroke()
	var split_result := walled.validate(bridge)
	check(not split_result["spawn_connected"], "cliff wall disconnects spawns")
	check(not split_result["resources_reachable"], "cliff wall hides resources")
	walled.begin_stroke()
	walled.paint_type(3, 3, 0, 地图编辑器模型.TYPE_GRASS)
	walled.end_stroke()
	var open_result := walled.validate(bridge)
	check(open_result["spawn_connected"], "opening wall reconnects spawns")
	check(open_result["resources_reachable"], "opening wall makes resources reachable")

	var scene := load("res://tools/map_editor.tscn") as PackedScene
	check(scene != null, "editor scene loads")
	var editor: Node3D = scene.instantiate()
	add_child(editor)
	editor._process(0.0)
	check(editor.get_child_count() > 0, "editor scene builds preview")
	editor.queue_free()

	bridge.queue_free()


func _min_y(mesh: ArrayMesh) -> float:
	var vertices: PackedVector3Array = mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	var lowest := INF
	for vertex in vertices:
		lowest = minf(lowest, vertex.y)
	return lowest


func _max_y(mesh: ArrayMesh) -> float:
	var vertices: PackedVector3Array = mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	var highest := -INF
	for vertex in vertices:
		highest = maxf(highest, vertex.y)
	return highest


func _up_vertices(mesh: ArrayMesh) -> PackedVector3Array:
	var arrays: Array = mesh.surface_get_arrays(0)
	var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var normals: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
	var result := PackedVector3Array()
	for index in vertices.size():
		if normals[index].y > 0.9:
			result.append(vertices[index])
	return result


func _vertices_near(vertices: PackedVector3Array, axis: int, value: float) -> PackedVector3Array:
	var result := PackedVector3Array()
	for vertex in vertices:
		if is_equal_approx(_axis_value(vertex, axis), value):
			result.append(vertex)
	return result


func _all_near(vertices: PackedVector3Array, y: float) -> bool:
	for vertex in vertices:
		if not is_equal_approx(vertex.y, y):
			return false
	return true


func _no_side_faces_at(mesh: ArrayMesh, axis: int, value: float) -> bool:
	var arrays: Array = mesh.surface_get_arrays(0)
	var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var normals: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
	for index in range(0, vertices.size(), 3):
		var on_plane := true
		var face_normal := Vector3.ZERO
		for offset in 3:
			var vertex := vertices[index + offset]
			if not is_equal_approx(_axis_value(vertex, axis), value):
				on_plane = false
				break
			face_normal = normals[index + offset]
		if on_plane and absf(face_normal.y) <= 0.9:
			return false
	return true


func _axis_value(vector: Vector3, axis: int) -> float:
	match axis:
		0:
			return vector.x
		1:
			return vector.y
		_:
			return vector.z
