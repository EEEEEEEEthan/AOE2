class_name 悬停缓存
extends RefCounted

## 只在鼠标、相机、选择、待命与快照全部不变时回用上一帧的悬停结果。

var _有效 := false
var _鼠标 := Vector2.INF
var _相机变换 := Transform3D()
var _相机尺寸 := -1.0
var _选择版本 := -1
var _待命 := -1
var _快照版本 := -1


func 命中(鼠标: Vector2, 相机变换: Transform3D, 相机尺寸: float, 选择版本: int, 待命: int, 快照版本: int) -> bool:
	if not _有效:
		return false
	return 鼠标 == _鼠标 \
			and 相机变换 == _相机变换 \
			and 相机尺寸 == _相机尺寸 \
			and 选择版本 == _选择版本 \
			and 待命 == _待命 \
			and 快照版本 == _快照版本


func 记录(鼠标: Vector2, 相机变换: Transform3D, 相机尺寸: float, 选择版本: int, 待命: int, 快照版本: int) -> void:
	_鼠标 = 鼠标
	_相机变换 = 相机变换
	_相机尺寸 = 相机尺寸
	_选择版本 = 选择版本
	_待命 = 待命
	_快照版本 = 快照版本
	_有效 = true


func 失效() -> void:
	_有效 = false
