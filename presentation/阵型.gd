class_name 阵型
extends RefCounted

## 阵型只负责「锚点格 + 阵型编号」；槽位展开与共享锚点流场都在模拟层完成，
## 表现层不再逐单位下发不同落点，避免一次编队移动建出多张全图流场。

const 线列 := 0
const 楔形 := 1
const 方阵 := 2
const 散开 := 3
const 侧翼 := 4


## 返回与单位顺序一一对应的整数格偏移，锚点在阵型中心。
@warning_ignore("integer_division")
static func 计算偏移(阵型编号: int, 单位数量: int) -> Array[Vector2i]:
	var 偏移列表: Array[Vector2i] = []
	if 单位数量 <= 1:
		if 单位数量 == 1:
			偏移列表.append(Vector2i.ZERO)
		return 偏移列表
	match 阵型编号:
		线列:
			for 序号 in 单位数量:
				偏移列表.append(Vector2i(序号 - (单位数量 - 1) / 2, 0))
		散开:
			for 序号 in 单位数量:
				偏移列表.append(Vector2i((序号 - (单位数量 - 1) / 2) * 2, 0))
		方阵:
			var 列数 := ceili(sqrt(float(单位数量)))
			var 行数 := ceili(float(单位数量) / float(列数))
			for 序号 in 单位数量:
				var 列 := 序号 % 列数 - (列数 - 1) / 2
				var 行 := 序号 / 列数 - (行数 - 1) / 2
				偏移列表.append(Vector2i(列, 行))
		楔形:
			for 序号 in 单位数量:
				if 序号 == 0:
					偏移列表.append(Vector2i.ZERO)
					continue
				var 层 := (序号 + 1) / 2
				var 左右 := -1 if 序号 % 2 == 1 else 1
				偏移列表.append(Vector2i(左右 * 层, 层))
		侧翼:
			var 左列数量 := ceili(float(单位数量) / 2.0)
			var 右列数量 := 单位数量 - 左列数量
			for 序号 in 单位数量:
				if 序号 < 左列数量:
					偏移列表.append(Vector2i(-2, 序号 - (左列数量 - 1) / 2))
				else:
					偏移列表.append(Vector2i(2, 序号 - 左列数量 - (右列数量 - 1) / 2))
		_:
			for 序号 in 单位数量:
				偏移列表.append(Vector2i.ZERO)
	return 偏移列表


## 逐单位落点：偏移后越出地图边界的格退回点击格，避免阵型把目标推到地图外。
static func 落点格(阵型编号: int, 单位数量: int, 目标格: Vector2i, 地图宽: int, 地图高: int) -> Array[Vector2i]:
	var 偏移列表 := 计算偏移(阵型编号, 单位数量)
	var 落点列表: Array[Vector2i] = []
	for 偏移: Vector2i in 偏移列表:
		var 落点 := 目标格 + 偏移
		if 地图宽 > 0 and 地图高 > 0 \
				and (落点.x < 0 or 落点.y < 0 or 落点.x >= 地图宽 or 落点.y >= 地图高):
			落点 = 目标格
		落点列表.append(落点)
	return 落点列表


## 只下发一个锚点格与阵型编号，槽位由模拟层展开；整队共享同一张锚点流场。
## 地图宽高参数保留以兼容既有调用，越界钳制改由模拟层按真实地图尺寸完成。
static func 下达移动(
		游戏桥: GameBridge,
		阵型编号: int,
		单位编号列表: Array,
		目标格: Vector2i,
		地图宽: int = 0,
		地图高: int = 0) -> void:
	if 单位编号列表.is_empty():
		return
	游戏桥.FormationMoveUnits(PackedInt64Array(单位编号列表), 阵型编号, 目标格.x, 目标格.y)
