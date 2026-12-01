class_name 资源图标
extends Control

## 顶栏程序化小图标：不依赖任何位图素材，用几何图形按类型绘制。

enum 图标 { 木材, 食物, 金币, 石料, 人口, 时钟, 分数 }

const 木色 := Color("7a4a24")
const 木亮色 := Color("c89355")
const 肉色 := Color("b8412f")
const 骨色 := Color("efe6d2")
const 金色 := Color("e2b53c")
const 金暗色 := Color("a97e18")
const 石色 := Color("8c929b")
const 石亮色 := Color("c6ccd4")
const 人色 := Color("6fb1e0")
const 钟面 := Color("e8eef5")
const 针色 := Color("2b3440")
const 星色 := Color("f2c14e")

@export var icon_type: 图标 = 图标.木材:
	set(value):
		icon_type = value
		queue_redraw()


func _ready() -> void:
	custom_minimum_size = Vector2(18, 18)
	size_flags_vertical = Control.SIZE_SHRINK_CENTER
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	resized.connect(queue_redraw)
	queue_redraw()


func _draw() -> void:
	var 区域 := Rect2(Vector2.ZERO, size)
	match icon_type:
		图标.木材:
			_绘制木材(区域)
		图标.食物:
			_绘制食物(区域)
		图标.金币:
			_绘制金币(区域)
		图标.石料:
			_绘制石料(区域)
		图标.人口:
			_绘制人口(区域)
		图标.时钟:
			_绘制时钟(区域)
		图标.分数:
			_绘制分数(区域)


func _绘制木材(区域: Rect2) -> void:
	var 高度 := 区域.size.y * 0.42
	var 顶 := (区域.size.y - 高度) * 0.5
	draw_rect(Rect2(区域.position.x + 区域.size.x * 0.08, 顶, 区域.size.x * 0.74, 高度), 木色)
	draw_circle(Vector2(区域.position.x + 区域.size.x * 0.82, 顶 + 高度 * 0.5), 高度 * 0.5, 木亮色)
	draw_circle(Vector2(区域.position.x + 区域.size.x * 0.82, 顶 + 高度 * 0.5), 高度 * 0.24, 木色)


func _绘制食物(区域: Rect2) -> void:
	var 中心 := 区域.position + 区域.size * 0.5
	draw_circle(中心 + Vector2(-区域.size.x * 0.06, 0.0), 区域.size.x * 0.28, 肉色)
	draw_circle(中心 + Vector2(区域.size.x * 0.16, -区域.size.y * 0.14), 区域.size.x * 0.14, 肉色)
	draw_line(中心 + Vector2(区域.size.x * 0.08, 区域.size.y * 0.24),
		中心 + Vector2(区域.size.x * 0.36, 区域.size.y * 0.4), 骨色, 2.0)
	draw_circle(中心 + Vector2(区域.size.x * 0.38, 区域.size.y * 0.42), 2.0, 骨色)


func _绘制金币(区域: Rect2) -> void:
	var 中心 := 区域.position + 区域.size * 0.5
	var 半径 := minf(区域.size.x, 区域.size.y) * 0.44
	draw_circle(中心, 半径, 金色)
	draw_arc(中心, 半径 * 0.72, 0.0, TAU, 24, 金暗色, 1.5)
	draw_line(中心 + Vector2(0.0, -半径 * 0.4), 中心 + Vector2(0.0, 半径 * 0.4), 金暗色, 1.5)


func _绘制石料(区域: Rect2) -> void:
	var 底 := 区域.position.y + 区域.size.y * 0.86
	var 左 := 区域.position.x + 区域.size.x * 0.12
	var 右 := 区域.position.x + 区域.size.x * 0.88
	var 多边形 := PackedVector2Array([
		Vector2(左, 底),
		Vector2(左 + 区域.size.x * 0.16, 区域.position.y + 区域.size.y * 0.34),
		Vector2(区域.position.x + 区域.size.x * 0.5, 区域.position.y + 区域.size.y * 0.16),
		Vector2(右 - 区域.size.x * 0.1, 区域.position.y + 区域.size.y * 0.44),
		Vector2(右, 底),
	])
	draw_colored_polygon(多边形, 石色)
	draw_polyline(PackedVector2Array([
		多边形[1], 多边形[2], 多边形[3],
	]), 石亮色, 1.5)


func _绘制人口(区域: Rect2) -> void:
	var 中心 := 区域.position + 区域.size * 0.5
	draw_circle(Vector2(中心.x, 区域.position.y + 区域.size.y * 0.3), 区域.size.y * 0.16, 人色)
	draw_rect(Rect2(中心.x - 区域.size.x * 0.2, 区域.position.y + 区域.size.y * 0.52,
		区域.size.x * 0.4, 区域.size.y * 0.36), 人色)


func _绘制时钟(区域: Rect2) -> void:
	var 中心 := 区域.position + 区域.size * 0.5
	var 半径 := minf(区域.size.x, 区域.size.y) * 0.44
	draw_circle(中心, 半径, 钟面)
	draw_arc(中心, 半径, 0.0, TAU, 28, 针色, 1.5)
	draw_line(中心, 中心 + Vector2(0.0, -半径 * 0.55), 针色, 1.6)
	draw_line(中心, 中心 + Vector2(半径 * 0.45, 0.0), 针色, 1.6)


func _绘制分数(区域: Rect2) -> void:
	var 中心 := 区域.position + 区域.size * 0.5
	var 外径 := minf(区域.size.x, 区域.size.y) * 0.46
	var 内径 := 外径 * 0.45
	var 点集 := PackedVector2Array()
	for 序号 in 10:
		var 角度 := -PI * 0.5 + PI * 序号 / 5.0
		var 半径 := 外径 if 序号 % 2 == 0 else 内径
		点集.append(中心 + Vector2(cos(角度), sin(角度)) * 半径)
	draw_colored_polygon(点集, 星色)
