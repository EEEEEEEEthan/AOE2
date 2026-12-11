class_name 科技树画布
extends Control

## 科技树图形画布：按「时代列 → 建筑分组」摆放科技卡，并在科技前置之间画箭头连线。
## 卡片为普通 Control，位置在未缩放坐标中计算；整体缩放通过 Control.scale 与
## custom_minimum_size 同步，ScrollContainer 据此得到正确的滚动范围。

const 卡片宽 := 240.0
const 卡片高 := 210.0
const 卡片间距 := 10.0
const 列间距 := 96.0
const 组间距 := 20.0
const 标题高 := 28.0
const 边距 := 24.0
const 连线宽 := 2.0

const 连线颜色 := Color(0.85, 0.7, 0.32, 0.95)
const 禁用连线颜色 := Color(0.5, 0.5, 0.5, 0.75)

var _缩放 := 1.0
var _内容尺寸 := Vector2.ZERO
var _箭头列表: Array = []


func 构建(条目列表: Array, 卡片场景: PackedScene) -> void:
	for 子节点 in get_children():
		remove_child(子节点)
		子节点.queue_free()
	_箭头列表.clear()
	_缩放 = 1.0
	scale = Vector2.ONE

	var 时代列表: Array = []
	for 条目: Dictionary in 条目列表:
		var 时代号 := int(条目["required_age"])
		var 建筑号 := int(条目["required_building"])
		if 时代列表.is_empty() or int(时代列表[-1]["号"]) != 时代号:
			时代列表.append({
				"号": 时代号,
				"名称": str(条目["required_age_name"]),
				"建筑组": [],
			})
		var 建筑组列表: Array = 时代列表[-1]["建筑组"]
		if 建筑组列表.is_empty() or int(建筑组列表[-1]["号"]) != 建筑号:
			建筑组列表.append({
				"号": 建筑号,
				"名称": str(条目["required_building_name"]),
				"条目": [],
			})
		建筑组列表[-1]["条目"].append(条目)

	var 卡片表: Dictionary = {}
	var 可用表: Dictionary = {}
	var 内容高 := 边距
	for 列号 in range(时代列表.size()):
		var 时代组: Dictionary = 时代列表[列号]
		var 横坐标 := 边距 + 列号 * (卡片宽 + 列间距)
		var 纵坐标 := 边距
		_添加标题(str(时代组["名称"]), 横坐标, 纵坐标, 卡片宽, 20, Color(0.95, 0.85, 0.55))
		纵坐标 += 标题高 + 8
		for 建筑组: Dictionary in 时代组["建筑组"]:
			_添加标题(tr("建筑：%s") % 建筑组["名称"], 横坐标, 纵坐标, 卡片宽, 15, Color(0.68, 0.78, 0.92))
			纵坐标 += 标题高 + 4
			for 条目: Dictionary in 建筑组["条目"]:
				var 卡 := 卡片场景.instantiate() as 科技卡
				卡.构建(条目)
				卡.custom_minimum_size = Vector2(卡片宽, 卡片高)
				卡.size = Vector2(卡片宽, 卡片高)
				卡.position = Vector2(横坐标, 纵坐标)
				add_child(卡)
				var 科技号 := int(条目["id"])
				卡片表[科技号] = 卡
				可用表[科技号] = bool(条目["available"])
				纵坐标 += 卡片高 + 卡片间距
			纵坐标 += 组间距
		内容高 = maxf(内容高, 纵坐标)

	_内容尺寸 = Vector2(
		边距 * 2.0 + 时代列表.size() * (卡片宽 + 列间距) - 列间距,
		内容高 + 边距)

	for 条目: Dictionary in 条目列表:
		var 科技号 := int(条目["id"])
		var 前置号 := int(条目.get("prerequisite_tech", -1))
		if 前置号 < 0 or not 卡片表.has(前置号) or not 卡片表.has(科技号):
			continue
		_添加连线(
			卡片表[前置号] as Control,
			卡片表[科技号] as Control,
			bool(可用表.get(科技号, true)))

	_应用尺寸()
	queue_redraw()


func 设置缩放(缩放值: float) -> void:
	_缩放 = clampf(缩放值, 0.5, 1.8)
	_应用尺寸()
	queue_redraw()


func 当前缩放() -> float:
	return _缩放


func _应用尺寸() -> void:
	scale = Vector2(_缩放, _缩放)
	custom_minimum_size = _内容尺寸 * _缩放


func _添加标题(文本: String, 横坐标: float, 纵坐标: float, 宽度: float, 字号: int, 颜色: Color) -> void:
	var 标签 := Label.new()
	标签.text = 文本
	标签.position = Vector2(横坐标, 纵坐标)
	标签.size = Vector2(宽度, 标题高)
	标签.add_theme_font_size_override("font_size", 字号)
	标签.add_theme_color_override("font_color", 颜色)
	add_child(标签)


func _添加连线(源: Control, 目标: Control, 目标可用: bool) -> void:
	var 源矩形 := Rect2(源.position, Vector2(卡片宽, 卡片高))
	var 目标矩形 := Rect2(目标.position, Vector2(卡片宽, 卡片高))
	var 起点: Vector2
	var 终点: Vector2
	var 点列: PackedVector2Array
	if 目标矩形.position.x > 源矩形.position.x:
		起点 = 源矩形.position + Vector2(源矩形.size.x, 源矩形.size.y * 0.5)
		终点 = 目标矩形.position + Vector2(0, 目标矩形.size.y * 0.5)
		点列 = _采样三次贝塞尔(起点, 起点 + Vector2(70, 0), 终点 - Vector2(70, 0), 终点)
	elif 目标矩形.position.x < 源矩形.position.x:
		起点 = 源矩形.position + Vector2(0, 源矩形.size.y * 0.5)
		终点 = 目标矩形.position + Vector2(目标矩形.size.x, 目标矩形.size.y * 0.5)
		点列 = _采样三次贝塞尔(起点, 起点 - Vector2(70, 0), 终点 + Vector2(70, 0), 终点)
	else:
		起点 = 源矩形.position + Vector2(源矩形.size.x * 0.5, 源矩形.size.y)
		终点 = 目标矩形.position + Vector2(目标矩形.size.x * 0.5, 0)
		点列 = _采样三次贝塞尔(起点, 起点 + Vector2(0, 44), 终点 - Vector2(0, 44), 终点)
	_箭头列表.append({
		"点列": 点列,
		"终点": 终点,
		"颜色": 连线颜色 if 目标可用 else 禁用连线颜色,
	})


func _采样三次贝塞尔(起点: Vector2, 控制一: Vector2, 控制二: Vector2, 终点: Vector2) -> PackedVector2Array:
	const 段数 := 18
	var 点列 := PackedVector2Array()
	for 步 in range(段数 + 1):
		var t := float(步) / float(段数)
		var 反 := 1.0 - t
		var 点 := 反 * 反 * 反 * 起点 \
			+ 3.0 * 反 * 反 * t * 控制一 \
			+ 3.0 * 反 * t * t * 控制二 \
			+ t * t * t * 终点
		点列.append(点)
	return 点列


func _draw() -> void:
	for 箭头: Dictionary in _箭头列表:
		var 点列: PackedVector2Array = 箭头["点列"]
		var 颜色: Color = 箭头["颜色"]
		draw_polyline(点列, 颜色, 连线宽, true)
		if 点列.size() < 2:
			continue
		var 终点 := 点列[点列.size() - 1]
		var 方向 := (终点 - 点列[点列.size() - 2]).normalized()
		var 垂直 := Vector2(-方向.y, 方向.x)
		var 箭头点 := PackedVector2Array([
			终点,
			终点 - 方向 * 12.0 + 垂直 * 6.0,
			终点 - 方向 * 12.0 - 垂直 * 6.0,
		])
		draw_colored_polygon(箭头点, 颜色)
