class_name 体素模型加载器
extends RefCounted
## 轻量 MagicaVoxel .vox 二进制读取：按 RIFF 块头逐段流式解析 MAIN -> SIZE / XYZI / RGBA，
## 直接把体素坐标与调色板索引写进字典，不再整文件 get_buffer 缓冲、不再中转大数组。
## 调色板索引 1 是阵营色占位，网格化前替换成阵营色。

const 体素网格器 := preload("res://presentation/voxel_mesher.gd")
const 阵营索引 := 1
const 块头字节数 := 12


static func 加载模型(路径: String, 阵营色: Color, 缩放: float) -> Dictionary:
	var 解析结果 := _解析(路径)
	var 调色板: Array = 解析结果["调色板"]
	var 体素表: Dictionary = 解析结果["体素表"]
	for 坐标 in 体素表:
		var 颜色索引: int = 体素表[坐标]
		体素表[坐标] = 阵营色 if 颜色索引 == 阵营索引 else _调色板颜色(调色板, 颜色索引)
	if 体素表.is_empty():
		return {"网格": null, "偏移": Vector3.ZERO}
	var 边界: Array = 解析结果["边界"]
	var 网格: ArrayMesh = 体素网格器.greedy_mesh(体素表, Vector3(缩放, 缩放, 缩放), false)
	var 偏移 := Vector3(
		-(边界[3] + 边界[0] + 1) * 0.5 * 缩放,
		-边界[1] * 缩放,
		-(边界[5] + 边界[2] + 1) * 0.5 * 缩放)
	return {"网格": 网格, "偏移": 偏移}


static func _调色板颜色(调色板: Array, 颜色索引: int) -> Color:
	var 调色板下标 := 颜色索引 - 1
	if 调色板下标 >= 0 and 调色板下标 < 调色板.size():
		return 调色板[调色板下标]
	return Color(1.0, 0.0, 1.0)


## 打开二进制文件，逐块读取；坐标先以调色板索引暂存，RGBA 到齐后由 加载模型 就地换成颜色。
static func _解析(路径: String) -> Dictionary:
	var 结果 := {"体素表": {}, "调色板": [], "边界": _空边界()}
	var 文件 := FileAccess.open(路径, FileAccess.READ)
	if 文件 == null:
		return 结果
	var 长度 := 文件.get_length()
	if 长度 < 8 or 文件.get_buffer(4).get_string_from_ascii() != "VOX ":
		return 结果
	文件.get_32()
	_解析块(文件, 8, 长度, 结果)
	return 结果


static func _解析块(文件: FileAccess, 起点: int, 终点: int, 结果: Dictionary) -> void:
	var 偏移 := 起点
	while 偏移 + 块头字节数 <= 终点:
		文件.seek(偏移)
		var 块标识 := 文件.get_buffer(4).get_string_from_ascii()
		var 内容长度 := 文件.get_32()
		var 子块长度 := 文件.get_32()
		var 内容起点 := 偏移 + 块头字节数
		var 下一块偏移 := 内容起点 + 内容长度 + 子块长度
		match 块标识:
			"MAIN":
				_解析块(文件, 内容起点 + 内容长度, 下一块偏移, 结果)
			"SIZE":
				结果["尺寸"] = Vector3i(文件.get_32(), 文件.get_32(), 文件.get_32())
			"XYZI":
				_读体素表(文件, 结果)
			"RGBA":
				_读调色板(文件, 结果)
		偏移 = 下一块偏移


static func _读体素表(文件: FileAccess, 结果: Dictionary) -> void:
	var 数量 := 文件.get_32()
	var 体素表: Dictionary = 结果["体素表"]
	var 边界: Array = 结果["边界"]
	for 序号 in 数量:
		var 体素x := 文件.get_8()
		var 体素y := 文件.get_8()
		var 体素z := 文件.get_8()
		var 颜色索引 := 文件.get_8()
		# MagicaVoxel 的 z 轴朝上，本项目世界 y 轴朝上。
		var 坐标 := Vector3i(体素x, 体素z, 体素y)
		体素表[坐标] = 颜色索引
		边界 = _扩展边界(边界, 坐标)
	结果["边界"] = 边界


static func _读调色板(文件: FileAccess, 结果: Dictionary) -> void:
	var 调色板: Array = []
	for 序号 in 256:
		调色板.append(Color(
			文件.get_8() / 255.0,
			文件.get_8() / 255.0,
			文件.get_8() / 255.0,
			文件.get_8() / 255.0))
	结果["调色板"] = 调色板


static func _空边界() -> Array:
	return [1000, 1000, 1000, -1000, -1000, -1000]


static func _扩展边界(边界: Array, 坐标: Vector3i) -> Array:
	边界[0] = mini(边界[0], 坐标.x)
	边界[1] = mini(边界[1], 坐标.y)
	边界[2] = mini(边界[2], 坐标.z)
	边界[3] = maxi(边界[3], 坐标.x)
	边界[4] = maxi(边界[4], 坐标.y)
	边界[5] = maxi(边界[5], 坐标.z)
	return 边界
