class_name Minimap
extends Control

signal jump_requested(world_position: Vector2)
## 右键派发：携带点击处的世界格坐标，由控制器解析为移动或攻击。
signal order_requested(world_position: Vector2)
## 受袭事件记录（新建或合并更新）后派发，供通知流生成可点击定位条目。
signal 受袭事件(world_x: float, world_y: float, event_time: int, entity_id: int)

enum 地图模式 { 地形, 外交, 经济, 军事 }

const NEUTRAL_COLOR := Color(0.65, 0.58, 0.42)
const RESOURCE_COLOR := Color(0.46, 0.36, 0.22)
const UNEXPLORED_COLOR := Color(0.02, 0.02, 0.03)
const EXPLORED_FOG_COLOR := Color(0.05, 0.07, 0.1, 0.62)
const CAMERA_COLOR := Color(0.95, 0.95, 0.9, 0.9)
const BACKGROUND_COLOR := Color(0.05, 0.06, 0.08)

const TERRAIN_GRASS_COLOR := Color(0.34, 0.5, 0.24)
const TERRAIN_DIRT_COLOR := Color(0.46, 0.35, 0.2)
const TERRAIN_WATER_COLOR := Color(0.16, 0.36, 0.62)
const TERRAIN_CLIFF_COLOR := Color(0.45, 0.45, 0.48)

const ALERT_COLOR := Color(1.0, 0.22, 0.18)
const ALERT_DURATION_MS := 4000
const SIGNAL_DURATION_MS := 6000

const 己方外交色 := Color(0.32, 0.86, 0.42)
const 敌方外交色 := Color(0.93, 0.24, 0.2)
const 中立外交色 := Color(0.8, 0.77, 0.5)
const 经济地形底色 := Color(0.07, 0.09, 0.07)
const 经济资源色 := Color(0.96, 0.82, 0.24)
const 经济建筑色 := Color(0.36, 0.92, 0.56)
const 经济淡化色 := Color(0.42, 0.46, 0.42, 0.32)
const 军事地形底色 := Color(0.03, 0.035, 0.045)
const 己方军事色 := Color(0.34, 0.95, 0.5)
const 敌方军事色 := Color(1.0, 0.3, 0.24)
const 中立军事色 := Color(0.92, 0.84, 0.46)
const 军事淡化色 := Color(0.42, 0.45, 0.44, 0.2)
const 受袭历史上限 := 32

# 实体种类由 GameBridge 在 setup() 时注入，表现层不保留数值副本。
var _kind_unit := 0
var _kind_villager := 0
var _kind_resource_node := 0
var _kind_building := 0
var _kind_trade_cart := 0
var _kind_hunting_animal := 0
var _kind_transport_ship := 0
var _kind_trade_ship := 0

var _camera: IsoCamera
var _bridge: GameBridge
var _ids: PackedInt64Array = PackedInt64Array()
var _positions_x: PackedFloat32Array = PackedFloat32Array()
var _positions_y: PackedFloat32Array = PackedFloat32Array()
var _teams: PackedInt32Array = PackedInt32Array()
var _kinds: PackedInt32Array = PackedInt32Array()
var _count := 0
var _building_types: PackedInt32Array = PackedInt32Array()
var _fog: PackedByteArray = PackedByteArray()
var _terrain: PackedInt32Array = PackedInt32Array()
var _width := 0
var _height := 0
var _my_team := 0
var _last_hp: Dictionary = {}
var _alerts: Dictionary = {}
var _受袭历史: Array = []
var _signals: Array = []
var _地图模式: int = 地图模式.地形
# 左键按住拖动标记：按住时依据鼠标位置持续发出跳转，实现镜头跟随小地图平移。
var _左键按住 := false

# 地形与迷雾烘焙成一张每格一像素的纹理，仅在地形/迷雾/地图模式变化时重建。
var _地形纹理: ImageTexture
var _地形纹理脏 := true
# 实体按当前控件像素尺寸烘焙成透明底纹理，快照或地图模式变化时重建。
var _实体图像: Image
var _实体图像尺寸 := Vector2i.ZERO
var _实体纹理: ImageTexture
var _实体纹理脏 := true


func _ready() -> void:
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST


func _notification(what: int) -> void:
	if what == NOTIFICATION_RESIZED:
		_实体纹理脏 = true


func setup(camera: IsoCamera, bridge: GameBridge) -> void:
	_camera = camera
	_bridge = bridge
	_kind_unit = bridge.KindUnit
	_kind_villager = bridge.KindVillager
	_kind_resource_node = bridge.KindResourceNode
	_kind_building = bridge.KindBuilding
	_kind_trade_cart = bridge.KindTradeCart
	_kind_hunting_animal = bridge.KindHuntingAnimal
	_kind_transport_ship = bridge.KindTransportShip
	_kind_trade_ship = bridge.KindTradeShip


func update_snapshot(batch: Dictionary, fog: PackedByteArray, my_team: int) -> void:
	if batch.is_empty():
		return
	_ids = batch["ids"]
	_positions_x = batch["x"]
	_positions_y = batch["y"]
	_teams = batch["team"]
	_kinds = batch["kind"]
	_count = int(batch["count"])
	_building_types = batch.get("building_type", PackedInt32Array())
	if fog != _fog:
		_fog = fog
		_地形纹理脏 = true
	_my_team = my_team
	_detect_damage(batch)
	_实体纹理脏 = true
	queue_redraw()


func 设置地图模式(模式: int) -> void:
	_地图模式 = clampi(模式, 地图模式.地形, 地图模式.军事)
	_地形纹理脏 = true
	_实体纹理脏 = true
	queue_redraw()


func 获取地图模式() -> int:
	return _地图模式


## 受袭事件按时间升序返回，供上层「上一个 / 下一个事件」循环定位。
func 受袭记录() -> Array:
	var 记录: Array = []
	for 事件 in _受袭历史:
		记录.append(事件.duplicate())
	记录.sort_custom(func(a, b):
		if int(a["time"]) == int(b["time"]):
			return int(a["id"]) < int(b["id"])
		return int(a["time"]) < int(b["time"]))
	return 记录


## 只保留己方实体上一帧 hp：本帧 hp 下降即判定受袭，记录位置与剩余闪烁时长。
func _detect_damage(batch: Dictionary) -> void:
	var hp: PackedInt32Array = batch.get("hp", PackedInt32Array())
	var widths: PackedInt32Array = batch.get("width", PackedInt32Array())
	var heights: PackedInt32Array = batch.get("height", PackedInt32Array())
	var now := Time.get_ticks_msec()
	for index in _count:
		if index >= hp.size():
			continue
		var id := int(_ids[index])
		var current := hp[index]
		var previous := int(_last_hp.get(id, current))
		if int(_teams[index]) == _my_team and previous > current and current > 0:
			var 受袭位置: Vector2 = Vector2(
				_alert_center_x(index, widths), _alert_center_y(index, heights))
			_alerts[id] = {
				"x": 受袭位置.x,
				"y": 受袭位置.y,
				"time": now,
				"until": now + ALERT_DURATION_MS,
			}
			_记录受袭(id, 受袭位置, now)
		_last_hp[id] = current


func _记录受袭(id: int, 位置: Vector2, now: int) -> void:
	if not _受袭历史.is_empty():
		var 末条: Dictionary = _受袭历史[_受袭历史.size() - 1]
		if int(末条["id"]) == id and now - int(末条["time"]) < 1500:
			末条["x"] = 位置.x
			末条["y"] = 位置.y
			末条["time"] = now
			受袭事件.emit(位置.x, 位置.y, now, id)
			return
	_受袭历史.append({"id": id, "x": 位置.x, "y": 位置.y, "time": now})
	while _受袭历史.size() > 受袭历史上限:
		_受袭历史.pop_front()
	受袭事件.emit(位置.x, 位置.y, now, id)


func _alert_center_x(index: int, widths: PackedInt32Array) -> float:
	var x := _positions_x[index]
	if _kinds[index] == _kind_building and index < widths.size():
		x += float(maxi(1, widths[index])) * 0.5
	return x


func _alert_center_y(index: int, heights: PackedInt32Array) -> float:
	var y := _positions_y[index]
	if _kinds[index] == _kind_building and index < heights.size():
		y += float(maxi(1, heights[index])) * 0.5
	return y


func _prune_alerts(now: int) -> void:
	for id in _alerts.keys():
		if int(_alerts[id]["until"]) <= now:
			_alerts.erase(id)


func set_map_size(width: int, height: int) -> void:
	_width = width
	_height = height
	_地形纹理脏 = true
	_实体纹理脏 = true
	queue_redraw()


func set_terrain(types) -> void:
	_terrain = PackedInt32Array(types)
	_地形纹理脏 = true
	queue_redraw()


func terrain_color(type: int) -> Color:
	match type:
		1:
			return TERRAIN_DIRT_COLOR
		2:
			return TERRAIN_WATER_COLOR
		3:
			return TERRAIN_CLIFF_COLOR
		_:
			return TERRAIN_GRASS_COLOR


## 迷雾叠加：未探索全黑、已探索半透明压暗、当前可见不遮（直接透出地形）。
func fog_overlay(state: int) -> Color:
	if state == 0:
		return UNEXPLORED_COLOR
	if state == 1:
		return EXPLORED_FOG_COLOR
	return Color(0.0, 0.0, 0.0, 0.0)


func _process(_delta: float) -> void:
	if _alerts.is_empty() and _signals.is_empty():
		return
	var now := Time.get_ticks_msec()
	_prune_alerts(now)
	_prune_signals(now)
	queue_redraw()


func show_signal(world_x: float, world_y: float, color: Color) -> void:
	_signals.append({
		"x": world_x,
		"y": world_y,
		"color": color,
		"until": Time.get_ticks_msec() + SIGNAL_DURATION_MS,
	})
	queue_redraw()


func _prune_signals(now: int) -> void:
	if _signals.is_empty():
		return
	var alive: Array = []
	for 标记 in _signals:
		if int(标记["until"]) > now:
			alive.append(标记)
	_signals = alive


func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), BACKGROUND_COLOR)
	if _width <= 0:
		return
	var layout := _layout()
	var cell_size: float = layout["cell_size"]
	var origin: Vector2 = layout["origin"]
	if _地形纹理脏:
		_重建地形纹理()
	if _地形纹理 != null:
		draw_texture_rect(_地形纹理, Rect2(origin, Vector2(_width, _height) * cell_size), false)
	if _实体纹理脏:
		_重建实体纹理()
	if _实体纹理 != null:
		draw_texture_rect(_实体纹理, Rect2(Vector2.ZERO, Vector2(_实体图像尺寸)), false)
	draw_rect(Rect2(origin, Vector2(_width, _height) * cell_size), Color(0.35, 0.4, 0.46, 0.8), false, 1.0)
	_draw_camera(origin, cell_size)
	_draw_alerts(origin, cell_size)
	_draw_signals(origin, cell_size)


## 地形底色与迷雾逐格合成为一张每格一像素的纹理，绘制时只需一次贴图。
func _重建地形纹理() -> void:
	_地形纹理脏 = false
	if _width <= 0 or _height <= 0:
		return
	var cells := _width * _height
	var has_terrain := _terrain.size() >= cells
	var has_fog := _fog.size() >= cells
	var image := Image.create(_width, _height, false, Image.FORMAT_RGBA8)
	for tile_y in _height:
		for tile_x in _width:
			var index := tile_y * _width + tile_x
			var base := TERRAIN_GRASS_COLOR
			if has_terrain:
				base = terrain_color(_terrain[index])
			base = _地图底色(base)
			if has_fog:
				var overlay := fog_overlay(_fog[index])
				if overlay.a > 0.0:
					var 余量 := 1.0 - overlay.a
					base = Color(
						base.r * 余量 + overlay.r * overlay.a,
						base.g * 余量 + overlay.g * overlay.a,
						base.b * 余量 + overlay.b * overlay.a,
						1.0)
			image.set_pixel(tile_x, tile_y, base)
	if _地形纹理 == null or _地形纹理.get_width() != _width or _地形纹理.get_height() != _height:
		_地形纹理 = ImageTexture.create_from_image(image)
	else:
		_地形纹理.update(image)


## 实体烘焙到控件像素尺寸的透明底纹理，颜色/尺寸与原逐实体绘制保持一致。
func _重建实体纹理() -> void:
	_实体纹理脏 = false
	var 画布尺寸 := Vector2i(ceili(size.x), ceili(size.y))
	if 画布尺寸.x <= 0 or 画布尺寸.y <= 0:
		return
	if _实体图像 == null or _实体图像尺寸 != 画布尺寸:
		_实体图像 = Image.create(画布尺寸.x, 画布尺寸.y, false, Image.FORMAT_RGBA8)
		_实体图像尺寸 = 画布尺寸
	else:
		_实体图像.fill(Color(0.0, 0.0, 0.0, 0.0))
	var layout := _layout()
	var cell_size: float = layout["cell_size"]
	var origin: Vector2 = layout["origin"]
	for index in _count:
		_绘制实体到图像(index, origin, cell_size)
	if _实体纹理 == null or _实体纹理.get_width() != 画布尺寸.x or _实体纹理.get_height() != 画布尺寸.y:
		_实体纹理 = ImageTexture.create_from_image(_实体图像)
	else:
		_实体纹理.update(_实体图像)


func _绘制实体到图像(index: int, origin: Vector2, cell_size: float) -> void:
	var kind: int = _kinds[index]
	var point := origin + Vector2(_positions_x[index], _positions_y[index]) * cell_size
	if kind == _kind_resource_node:
		if _地图模式 == 地图模式.经济:
			var 经济边长 := maxf(1.5, cell_size * 0.8)
			_填充实体方块(point + Vector2.ONE * 经济边长 * 0.5, 经济边长, 经济资源色)
		elif _地图模式 == 地图模式.军事:
			var 军事资源边长 := maxf(1.0, cell_size * 0.4)
			_填充实体方块(point + Vector2.ONE * 军事资源边长 * 0.5, 军事资源边长, 军事淡化色)
		else:
			var 资源边长 := maxf(1.0, cell_size * 0.5)
			_填充实体方块(point + Vector2.ONE * 资源边长 * 0.5, 资源边长, RESOURCE_COLOR)
		return
	if kind != _kind_unit and kind != _kind_villager and kind != _kind_building and kind != _kind_trade_cart and kind != _kind_trade_ship and kind != _kind_hunting_animal and kind != _kind_transport_ship:
		return
	var team: int = _teams[index]
	var extent := 2.0 if kind == _kind_unit or kind == _kind_villager or kind == _kind_transport_ship or kind == _kind_trade_ship else 3.5
	if _地图模式 == 地图模式.军事:
		if _是军事实体(index, kind):
			extent = maxf(extent, cell_size * (0.9 if kind == _kind_building else 0.6))
		else:
			extent = minf(extent, 2.0)
	var color := _实体颜色(index, kind, team)
	if color.a <= 0.0:
		return
	_填充实体方块(point, extent, color)


func _填充实体方块(center: Vector2, extent: float, color: Color) -> void:
	var 边长 := maxi(1, roundi(extent))
	var 起点 := Vector2i(floori(center.x - extent * 0.5), floori(center.y - extent * 0.5))
	var 区域 := Rect2i(起点, Vector2i(边长, 边长)).intersection(
		Rect2i(Vector2i.ZERO, _实体图像尺寸))
	if 区域.size.x > 0 and 区域.size.y > 0:
		_实体图像.fill_rect(区域, color)


## 外交视图压暗地形、经济视图换成暗底，军事视图进一步压暗地形让军队更醒目。
func _地图底色(base: Color) -> Color:
	if _地图模式 == 地图模式.外交:
		return base.darkened(0.38)
	if _地图模式 == 地图模式.经济:
		return 经济地形底色
	if _地图模式 == 地图模式.军事:
		return 军事地形底色
	return base


func _实体颜色(index: int, kind: int, team: int) -> Color:
	if _地图模式 == 地图模式.外交:
		if team < 0:
			return 中立外交色
		return 己方外交色 if team == _my_team else 敌方外交色
	if _地图模式 == 地图模式.经济:
		if kind == _kind_building and _是经济建筑(index):
			return 经济建筑色
		if team == _my_team:
			return 经济淡化色
		return Color(0.0, 0.0, 0.0, 0.0)
	if _地图模式 == 地图模式.军事:
		if not _是军事实体(index, kind):
			return 军事淡化色
		if team < 0:
			return 中立军事色
		return 己方军事色 if team == _my_team else 敌方军事色
	var color := NEUTRAL_COLOR
	if team >= 0:
		color = PlayerColors.color_of(team)
	if team == _my_team:
		color = color.lightened(0.2)
	return color


## 军事视图只高亮战斗单位与军事建筑，村民、贸易等非军事实体淡化。
func _是军事实体(index: int, kind: int) -> bool:
	if kind == _kind_unit:
		return true
	if kind == _kind_building:
		return _是军事建筑(index)
	return false


func _是军事建筑(index: int) -> bool:
	if _bridge == null or index >= _building_types.size():
		return false
	return _bridge.BuildingIsMilitary(int(_building_types[index]))


func _是经济建筑(index: int) -> bool:
	if _bridge == null or index >= _building_types.size():
		return false
	return _bridge.BuildingIsEconomic(int(_building_types[index]))


func _draw_signals(origin: Vector2, cell_size: float) -> void:
	if _signals.is_empty():
		return
	var now := Time.get_ticks_msec()
	var pulse := 0.5 + 0.5 * sin(float(now) * 0.012)
	var radius := maxf(3.0, cell_size * (1.0 + pulse))
	for 标记 in _signals:
		var point := origin + Vector2(标记["x"], 标记["y"]) * cell_size
		var color: Color = 标记["color"]
		color.a = 0.35 + 0.65 * pulse
		draw_circle(point, radius, color, false, 1.5)
		draw_circle(point, maxf(1.5, cell_size * 0.4), color)


## 受袭位置绘制脉冲闪烁红点，持续数秒后由 _prune_alerts 清除。
func _draw_alerts(origin: Vector2, cell_size: float) -> void:
	if _alerts.is_empty():
		return
	var now := Time.get_ticks_msec()
	var pulse := 0.5 + 0.5 * sin(float(now) * 0.012)
	var color := ALERT_COLOR
	color.a = 0.35 + 0.65 * pulse
	var radius := maxf(2.0, cell_size * 0.9)
	for id in _alerts:
		var alert: Dictionary = _alerts[id]
		var point := origin + Vector2(alert["x"], alert["y"]) * cell_size
		draw_circle(point, radius, color)
		draw_circle(point, radius + 1.0, color, false, 1.0)


func _draw_camera(origin: Vector2, cell_size: float) -> void:
	if _camera == null:
		return
	var half := _camera.ortho_size * 0.5
	var viewport_size := get_viewport_rect().size
	var aspect := viewport_size.x / maxf(1.0, viewport_size.y)
	var world_size := Vector2(half * aspect * 2.0, half * 2.0)
	var focus := Vector2(_camera.focus.x, _camera.focus.z)
	var rect := Rect2(origin + (focus - world_size * 0.5) * cell_size, world_size * cell_size)
	draw_rect(rect, CAMERA_COLOR, false, 1.5)


func _layout() -> Dictionary:
	var usable := size
	var map_width := maxf(1.0, float(_width))
	var map_height := maxf(1.0, float(maxi(_height, 1)))
	var cell_size := minf(usable.x / map_width, usable.y / map_height)
	var draw_size := Vector2(map_width, map_height) * cell_size
	return {
		"cell_size": cell_size,
		"origin": (usable - draw_size) * 0.5,
	}


## 局部像素换算成世界格坐标，并夹到地图范围内，供镜头跳转与指令派发共用。
func _局部转格子(局部位置: Vector2) -> Vector2:
	var layout := _layout()
	var cell_size: float = layout["cell_size"]
	var origin: Vector2 = layout["origin"]
	var world := (局部位置 - origin) / maxf(0.001, cell_size)
	return Vector2(
		clampf(world.x, 0.0, float(_width)),
		clampf(world.y, 0.0, float(_height)))


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		if _左键按住:
			jump_requested.emit(_局部转格子((event as InputEventMouseMotion).position))
			accept_event()
		return
	if not event is InputEventMouseButton:
		return
	var mouse_button := event as InputEventMouseButton
	if mouse_button.button_index == MOUSE_BUTTON_LEFT:
		if mouse_button.pressed:
			_左键按住 = true
			jump_requested.emit(_局部转格子(mouse_button.position))
		else:
			_左键按住 = false
		accept_event()
	elif mouse_button.button_index == MOUSE_BUTTON_RIGHT:
		if mouse_button.pressed:
			order_requested.emit(_局部转格子(mouse_button.position))
			accept_event()

