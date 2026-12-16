class_name 阵型
extends RefCounted

## 阵型只负责「锚点格 + 阵型编号」；槽位展开与共享锚点流场都在模拟层完成，
## 表现层不再逐单位下发不同落点，避免一次编队移动建出多张全图流场。
## 偏移规则以 simulation_cs/FormationLayout.cs 为唯一权威。

const 线列 := 0
const 楔形 := 1
const 方阵 := 2
const 散开 := 3
const 侧翼 := 4


## 只下发一个锚点格与阵型编号，槽位由模拟层展开；整队共享同一张锚点流场。
## 地图宽高参数保留以兼容既有调用，越界钳制改由模拟层按真实地图尺寸完成。
static func 下达移动(
		游戏桥: GameBridge,
		阵型编号: int,
		单位编号列表: Array,
		目标格: Vector2i,
		地图宽: int = 0,
		地图高: int = 0,
		排队: bool = false) -> void:
	if 单位编号列表.is_empty():
		return
	游戏桥.FormationMoveUnits(PackedInt64Array(单位编号列表), 阵型编号, 目标格.x, 目标格.y, 排队)
