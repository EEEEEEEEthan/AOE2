extends Node
## 抓取小地图四视图（地形/军事/经济/外交）与迷雾、实体显示，供性能改造后的截图回归。

const 地图边长 := 96
const 窗口尺寸 := Vector2i(680, 680)
const 控件边长 := 520


func _ready() -> void:
	await _capture()


func _capture() -> void:
	get_window().size = 窗口尺寸
	await get_tree().process_frame
	var 画布 := CanvasLayer.new()
	画布.layer = 100
	add_child(画布)
	var 根 := Control.new()
	根.size = Vector2(窗口尺寸)
	画布.add_child(根)
	var 背景 := ColorRect.new()
	背景.size = Vector2(窗口尺寸)
	背景.color = Color(0.07, 0.08, 0.1)
	根.add_child(背景)
	var 小地图 := Minimap.new()
	小地图.size = Vector2(控件边长, 控件边长)
	小地图.position = Vector2((窗口尺寸.x - 控件边长) * 0.5, (窗口尺寸.y - 控件边长) * 0.5)
	根.add_child(小地图)
	_准备数据(小地图)
	for 模式 in [Minimap.地图模式.地形, Minimap.地图模式.军事, Minimap.地图模式.经济, Minimap.地图模式.外交]:
		小地图.设置地图模式(模式)
		for frame in 3:
			await get_tree().process_frame
		await _保存("minimap_mode_%d.png" % 模式)
	if 小地图._bridge != null:
		小地图._bridge.free()
	await get_tree().process_frame
	get_tree().quit(0)


func _准备数据(小地图: Minimap) -> void:
	小地图._bridge = GameBridge.new()
	小地图._kind_unit = 1
	小地图._kind_villager = 2
	小地图._kind_resource_node = 3
	小地图._kind_building = 4
	小地图._kind_trade_cart = 5
	小地图._kind_hunting_animal = 6
	小地图._kind_transport_ship = 7
	小地图._kind_trade_ship = 8
	小地图.set_map_size(地图边长, 地图边长)
	var 格子数 := 地图边长 * 地图边长
	var 地形 := PackedInt32Array()
	地形.resize(格子数)
	var 视野 := PackedByteArray()
	视野.resize(格子数)
	for 格y in 地图边长:
		for 格x in 地图边长:
			var 下标 := 格y * 地图边长 + 格x
			var 类型 := 0
			if 格x < 8:
				类型 = 2
			elif (格x + 格y) % 19 == 0:
				类型 = 3
			elif (格x * 3 + 格y * 7) % 23 == 0:
				类型 = 1
			地形[下标] = 类型
			var 距中心 := Vector2(格x - 44, 格y - 44).length()
			if 距中心 < 13.0:
				视野[下标] = 2
			elif 距中心 < 30.0:
				视野[下标] = 1
			else:
				视野[下标] = 0
	小地图.set_terrain(地形)
	var 编号: Array = []
	var 横坐标: Array = []
	var 纵坐标: Array = []
	var 队伍: Array = []
	var 种类: Array = []
	var 建筑类型: Array = []
	_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型, 34, 34, 0, 小地图._kind_building, 1)
	_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型, 42, 34, 0, 小地图._kind_building, 2)
	_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型, 34, 42, 0, 小地图._kind_building, 3)
	_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型, 42, 42, 0, 小地图._kind_building, 5)
	for 序号 in 12:
		var 夹角 := float(序号) / 12.0 * TAU
		_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型,
			60.0 + cos(夹角) * 8.0, 30.0 + sin(夹角) * 8.0, 0, 小地图._kind_unit, 0)
	for 序号 in 6:
		_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型,
			52.0 + 序号 * 3.0, 62.0 + (序号 % 3) * 3.0, 0, 小地图._kind_villager, 0)
	for 序号 in 10:
		_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型,
			70.0 + 序号 % 5 * 2.0, 70.0 + 序号 / 5 * 3.0, 0, 小地图._kind_resource_node, 0)
	for 序号 in 8:
		_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型,
			70.0 + 序号 % 4 * 2.0, 50.0 + 序号 / 4 * 3.0, 1, 小地图._kind_unit, 0)
	_加入实体(编号, 横坐标, 纵坐标, 队伍, 种类, 建筑类型, 66, 42, 1, 小地图._kind_building, 3)
	var 批次 := {
		"ids": PackedInt64Array(编号),
		"x": PackedFloat32Array(横坐标),
		"y": PackedFloat32Array(纵坐标),
		"team": PackedInt32Array(队伍),
		"kind": PackedInt32Array(种类),
		"building_type": PackedInt32Array(建筑类型),
		"count": 编号.size(),
	}
	小地图.update_snapshot(批次, 视野, 0)


func _加入实体(编号: Array, 横坐标: Array, 纵坐标: Array, 队伍: Array, 种类: Array, 建筑类型: Array,
		格x: float, 格y: float, 阵营: int, 实体种类: int, 类型编号: int) -> void:
	编号.append(编号.size() + 1)
	横坐标.append(格x)
	纵坐标.append(格y)
	队伍.append(阵营)
	种类.append(实体种类)
	建筑类型.append(类型编号)


func _保存(文件名: String) -> void:
	await RenderingServer.frame_post_draw
	var 图像 := get_viewport().get_texture().get_image()
	var 目录 := _运行目录()
	DirAccess.make_dir_recursive_absolute(目录)
	var 路径 := 目录.path_join(文件名)
	图像.save_png(路径)
	print("SCREENSHOT %s %dx%d" % [路径, 图像.get_width(), 图像.get_height()])


func _运行目录() -> String:
	for 参数 in OS.get_cmdline_user_args():
		if 参数.begins_with("--run-directory="):
			return 参数.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
