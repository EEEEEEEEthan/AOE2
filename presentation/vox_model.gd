class_name VoxModel
extends RefCounted
## 轻量 MagicaVoxel .vox 二进制读取：按 RIFF 块头逐段流式解析 MAIN -> SIZE / XYZI / RGBA，
## 直接把体素坐标与调色板索引写进字典，不再整文件 get_buffer 缓冲、不再中转大数组。
## 调色板索引 1 是阵营色占位，网格化前替换成阵营色。

const VOXEL_MESHER := preload("res://presentation/voxel_mesher.gd")
const TEAM_INDEX := 1
const CHUNK_HEADER_BYTES := 12


static func load_model(path: String, team_color: Color, scale: float) -> Dictionary:
	var parsed := _parse(path)
	var palette: Array = parsed["palette"]
	var voxels: Dictionary = parsed["voxels"]
	for key in voxels:
		var color_index: int = voxels[key]
		voxels[key] = team_color if color_index == TEAM_INDEX else _palette_color(palette, color_index)
	if voxels.is_empty():
		return {"mesh": null, "offset": Vector3.ZERO}
	var bounds: Array = parsed["bounds"]
	var mesh: ArrayMesh = VOXEL_MESHER.greedy_mesh(voxels, Vector3(scale, scale, scale), false)
	var offset := Vector3(
		-(bounds[3] + bounds[0] + 1) * 0.5 * scale,
		-bounds[1] * scale,
		-(bounds[5] + bounds[2] + 1) * 0.5 * scale)
	return {"mesh": mesh, "offset": offset}


static func _palette_color(palette: Array, color_index: int) -> Color:
	var palette_index := color_index - 1
	if palette_index >= 0 and palette_index < palette.size():
		return palette[palette_index]
	return Color(1.0, 0.0, 1.0)


## 打开二进制文件，逐块读取；坐标先以调色板索引暂存，RGBA 到齐后由 load_model 就地换成颜色。
static func _parse(path: String) -> Dictionary:
	var result := {"voxels": {}, "palette": [], "bounds": _empty_bounds()}
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return result
	var length := file.get_length()
	if length < 8 or file.get_buffer(4).get_string_from_ascii() != "VOX ":
		return result
	file.get_32()
	_parse_chunks(file, 8, length, result)
	return result


static func _parse_chunks(file: FileAccess, start: int, end: int, result: Dictionary) -> void:
	var offset := start
	while offset + CHUNK_HEADER_BYTES <= end:
		file.seek(offset)
		var chunk_id := file.get_buffer(4).get_string_from_ascii()
		var content_size := file.get_32()
		var children_size := file.get_32()
		var content_start := offset + CHUNK_HEADER_BYTES
		var next_offset := content_start + content_size + children_size
		match chunk_id:
			"MAIN":
				_parse_chunks(file, content_start + content_size, next_offset, result)
			"SIZE":
				result["size"] = Vector3i(file.get_32(), file.get_32(), file.get_32())
			"XYZI":
				_read_xyzi(file, result)
			"RGBA":
				_read_palette(file, result)
		offset = next_offset


static func _read_xyzi(file: FileAccess, result: Dictionary) -> void:
	var count := file.get_32()
	var voxels: Dictionary = result["voxels"]
	var bounds: Array = result["bounds"]
	for index in count:
		var vx := file.get_8()
		var vy := file.get_8()
		var vz := file.get_8()
		var color_index := file.get_8()
		# MagicaVoxel 的 z 轴朝上，本项目世界 y 轴朝上。
		var key := Vector3i(vx, vz, vy)
		voxels[key] = color_index
		bounds = _grow_bounds(bounds, key)
	result["bounds"] = bounds


static func _read_palette(file: FileAccess, result: Dictionary) -> void:
	var palette: Array = []
	for index in 256:
		palette.append(Color(
			file.get_8() / 255.0,
			file.get_8() / 255.0,
			file.get_8() / 255.0,
			file.get_8() / 255.0))
	result["palette"] = palette


static func _empty_bounds() -> Array:
	return [1000, 1000, 1000, -1000, -1000, -1000]


static func _grow_bounds(bounds: Array, key: Vector3i) -> Array:
	bounds[0] = mini(bounds[0], key.x)
	bounds[1] = mini(bounds[1], key.y)
	bounds[2] = mini(bounds[2], key.z)
	bounds[3] = maxi(bounds[3], key.x)
	bounds[4] = maxi(bounds[4], key.y)
	bounds[5] = maxi(bounds[5], key.z)
	return bounds
