class_name 拾取光标
extends RefCounted

## 拾取与光标职责：世界/屏幕坐标换算、近邻候选拾取、悬停缓存、光标上下文与贴图。
## 光标样式判定本身是 战斗判定 的纯函数，这里只负责采集上下文并应用结果。

const CLICK_RADIUS := 28.0
const 光标贴图路径 := {
	战斗判定.光标_攻击: "res://presentation/光标/攻击.svg",
	战斗判定.光标_采集: "res://presentation/光标/采集.svg",
	战斗判定.光标_修理: "res://presentation/光标/修理.svg",
	战斗判定.光标_治疗: "res://presentation/光标/治疗.svg",
	战斗判定.光标_守卫: "res://presentation/光标/守卫.svg",
	战斗判定.光标_建造: "res://presentation/光标/建造.svg",
	战斗判定.光标_招降: "res://presentation/光标/招降.svg",
	战斗判定.光标_圣物: "res://presentation/光标/圣物.svg",
	战斗判定.光标_贸易: "res://presentation/光标/贸易.svg",
}

var 控制器
var _当前光标 := 战斗判定.光标_默认
var _自定义光标已设置 := false
var _光标贴图缓存: Dictionary = {}
var _拾取索引 := 拾取索引.new()
var _拾取索引脏 := true
var _拾取版本 := 0
var _悬停缓存 := 悬停缓存.new()


func 初始化(控制节点) -> void:
	控制器 = 控制节点


func 版本() -> int:
	return _拾取版本


func 标记脏() -> void:
	_拾取索引脏 = true
	_拾取版本 += 1


func 失效悬停() -> void:
	_悬停缓存.失效()


## 每帧悬停：放置预览之外，按光标位置刷新提示、悬停目标与光标样式。命中缓存则跳过。
func 处理悬停(mouse_position: Vector2) -> void:
	if 控制器.get_viewport().gui_get_hovered_control() != null:
		_悬停缓存.失效()
		控制器.hud.hide_unit_tooltip()
		应用光标(战斗判定.光标_默认)
		return
	if _悬停缓存.命中(mouse_position, 控制器.camera.global_transform, 控制器.camera.size,
			控制器.selection.版本, 控制器.指令.待命动作(), _拾取版本):
		return
	_悬停缓存.记录(mouse_position, 控制器.camera.global_transform, 控制器.camera.size,
		控制器.selection.版本, 控制器.指令.待命动作(), _拾取版本)
	var hovered := 拾取(mouse_position, false)
	if 控制器.指令.待命动作() != 战斗判定.ACTION_NONE:
		控制器.hud.hide_unit_tooltip()
	else:
		if hovered.is_empty() or not 可选中(hovered):
			控制器.hud.hide_unit_tooltip()
		else:
			控制器.hud.show_unit_tooltip(hovered, mouse_position)
	应用光标(战斗判定.计算光标(控制器._selected_entries(), hovered, _光标上下文(hovered)))


func 可选中(entry: Dictionary) -> bool:
	return int(entry["kind"]) in 控制器._selectable_kinds


func 拾取(screen_position: Vector2, own_only: bool) -> Dictionary:
	var world := _鼠标世界坐标(screen_position)
	var 最佳 := -1
	var best_distance := CLICK_RADIUS
	for 下标 in _候选下标(world.x, world.z, _世界拾取半径()):
		if own_only and 控制器._实体.阵营(下标) != 控制器._my_team:
			continue
		var distance := screen_position.distance_to(实体屏幕位置(下标))
		if distance <= best_distance:
			best_distance = distance
			最佳 = 下标
	if 最佳 < 0:
		return {}
	return 控制器._实体.条目(最佳)


## 世界格拾取：建筑按占地范围判定，其余按中心距离，取离点击格最近的目标。
func 拾取格目标(cell: Vector2i) -> Dictionary:
	var 中心 := Vector2(cell.x + 0.5, cell.y + 0.5)
	var 最佳 := -1
	var 最佳距离 := 1.5
	for 下标 in _候选下标(中心.x, 中心.y, 1.5):
		var 距离 := _到格距离(下标, 中心)
		if 距离 <= 最佳距离:
			最佳距离 = 距离
			最佳 = 下标
	if 最佳 < 0:
		return {}
	return 控制器._实体.条目(最佳)


func 格坐标(screen_position: Vector2) -> Vector2i:
	var origin = 控制器.camera.project_ray_origin(screen_position)
	var normal = 控制器.camera.project_ray_normal(screen_position)
	var hit = Plane(Vector3.UP, 0.0).intersects_ray(origin, normal)
	if hit == null:
		return Vector2i(-1, -1)
	return Vector2i(floori(hit.x), floori(hit.z))


func 实体屏幕位置(下标: int) -> Vector2:
	var center_x = 控制器._实体.横坐标(下标)
	var center_y = 控制器._实体.纵坐标(下标)
	if 控制器._实体.类别(下标) == 控制器._kind_building:
		center_x = center_x - 0.5 + float(控制器._实体.占地宽(下标)) * 0.5
		center_y = center_y - 0.5 + float(控制器._实体.占地高(下标)) * 0.5
	var ground = 控制器.world_view.ground_level_at(center_x, center_y)
	return 控制器.camera.unproject_position(Vector3(center_x, ground + 0.4, center_y))


## 只切换光标样式，相同光标不重复调用底层接口；无自定义贴图时回退内置十字。
func 应用光标(光标: int) -> void:
	if 光标 == _当前光标:
		return
	_当前光标 = 光标
	if 光标 == 战斗判定.光标_默认:
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_ARROW)
		return
	if 光标 == 战斗判定.光标_手型:
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_POINTING_HAND)
		return
	if 光标 == 战斗判定.光标_十字:
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_CROSS)
		return
	var 贴图 := _光标贴图(光标)
	if 贴图 == null or DisplayServer.get_name() == "headless":
		_清除自定义光标()
		Input.set_default_cursor_shape(Input.CURSOR_CROSS)
		return
	Input.set_custom_mouse_cursor(贴图, Input.CURSOR_ARROW, Vector2(16, 16))
	Input.set_default_cursor_shape(Input.CURSOR_ARROW)
	_自定义光标已设置 = true


func _清除自定义光标() -> void:
	if not _自定义光标已设置:
		return
	if DisplayServer.get_name() != "headless":
		Input.set_custom_mouse_cursor(null, Input.CURSOR_ARROW, Vector2.ZERO)
	_自定义光标已设置 = false


func _光标贴图(光标: int) -> Texture2D:
	if _光标贴图缓存.has(光标):
		return _光标贴图缓存[光标] as Texture2D
	var 路径: String = str(光标贴图路径.get(光标, ""))
	var 贴图: Texture2D = null
	if not 路径.is_empty() and ResourceLoader.exists(路径):
		贴图 = load(路径) as Texture2D
	_光标贴图缓存[光标] = 贴图
	return 贴图


func _光标上下文(悬停条目: Dictionary) -> Dictionary:
	return {
		"本方队伍": 控制器._my_team,
		"村民种类": 控制器._kind_villager,
		"僧侣种类": 控制器._kind_monk,
		"士兵种类": 控制器._kind_unit,
		"建筑种类": 控制器._kind_building,
		"资源种类": 控制器._kind_resource_node,
		"猎动物种类": 控制器._kind_hunting_animal,
		"运输船种类": 控制器._kind_transport_ship,
		"贸易种类": [控制器._kind_trade_cart, 控制器._kind_trade_ship],
		"圣物种类": 控制器._kind_relic,
		"地基状态": 控制器._state_foundation,
		"完工状态": 控制器._state_complete,
		"贸易建筑": [控制器._building_market, 控制器._building_dock],
		"待命动作": 控制器.指令.待命动作(),
		"放置中": 控制器.建造.正在放置(),
		"可修理": 控制器.指令.可修理(悬停条目),
		"可治疗": 控制器.指令.可治疗(悬停条目),
		"可招降": 控制器.指令.可招降(悬停条目),
		"可存放圣物": 控制器.指令.可存放圣物(悬停条目),
	}


func _候选下标(横: float, 纵: float, 半径: float) -> Array:
	if _拾取索引脏:
		_拾取索引.重建(控制器._实体, 控制器._targetable_kinds, 控制器._kind_building)
		_拾取索引脏 = false
	return _拾取索引.候选(横, 纵, 半径)


func _鼠标世界坐标(screen_position: Vector2) -> Vector3:
	var origin = 控制器.camera.project_ray_origin(screen_position)
	var normal = 控制器.camera.project_ray_normal(screen_position)
	var 平面命中 = Plane(Vector3.UP, 0.0).intersects_ray(origin, normal)
	if 平面命中 == null:
		return Vector3.ZERO
	var 平面点: Vector3 = 平面命中
	var 地面 = 控制器.world_view.ground_level_at(平面点.x, 平面点.z)
	var 地面命中 = Plane(Vector3.UP, 地面).intersects_ray(origin, normal)
	if 地面命中 == null:
		return 平面点
	var 地面点: Vector3 = 地面命中
	return 地面点


func _世界拾取半径() -> float:
	var 视口高 := float(控制器.get_viewport().get_visible_rect().size.y)
	if 视口高 <= 0.0:
		return CLICK_RADIUS
	var 每像素 = 控制器.camera.size / 视口高
	return maxf(CLICK_RADIUS * 每像素 / 0.55, 2.0) + 4.0


func _到格距离(下标: int, 中心: Vector2) -> float:
	if 控制器._实体.类别(下标) == 控制器._kind_building:
		var 最小 := Vector2(控制器._实体.横坐标(下标) - 0.5, 控制器._实体.纵坐标(下标) - 0.5)
		var 最大 := 最小 + Vector2(
			float(maxi(1, 控制器._实体.占地宽(下标))), float(maxi(1, 控制器._实体.占地高(下标))))
		var 最近 := Vector2(
			clampf(中心.x, 最小.x, 最大.x), clampf(中心.y, 最小.y, 最大.y))
		return 中心.distance_to(最近)
	return 中心.distance_to(Vector2(控制器._实体.横坐标(下标), 控制器._实体.纵坐标(下标)))
