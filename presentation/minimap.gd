class_name Minimap
extends Control

signal jump_requested(world_position: Vector2)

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
var _ids: PackedInt64Array = PackedInt64Array()
var _positions_x: PackedFloat32Array = PackedFloat32Array()
var _positions_y: PackedFloat32Array = PackedFloat32Array()
var _teams: PackedInt32Array = PackedInt32Array()
var _kinds: PackedInt32Array = PackedInt32Array()
var _fog: PackedByteArray = PackedByteArray()
var _terrain: PackedInt32Array = PackedInt32Array()
var _width := 0
var _height := 0
var _my_team := 0
var _last_hp: Dictionary = {}
var _alerts: Dictionary = {}
var _signals: Array = []


func setup(camera: IsoCamera, bridge: GameBridge) -> void:
	_camera = camera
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
	_fog = fog
	_my_team = my_team
	_detect_damage(batch)
	queue_redraw()


## 只保留己方实体上一帧 hp：本帧 hp 下降即判定受袭，记录位置与剩余闪烁时长。
func _detect_damage(batch: Dictionary) -> void:
	var hp: PackedInt32Array = batch.get("hp", PackedInt32Array())
	var widths: PackedInt32Array = batch.get("width", PackedInt32Array())
	var heights: PackedInt32Array = batch.get("height", PackedInt32Array())
	var now := Time.get_ticks_msec()
	for index in _ids.size():
		if index >= hp.size():
			continue
		var id := int(_ids[index])
		var current := hp[index]
		var previous := int(_last_hp.get(id, current))
		if int(_teams[index]) == _my_team and previous > current and current > 0:
			_alerts[id] = {
				"x": _alert_center_x(index, widths),
				"y": _alert_center_y(index, heights),
				"until": now + ALERT_DURATION_MS,
			}
		_last_hp[id] = current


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
	queue_redraw()


func set_terrain(types) -> void:
	_terrain = PackedInt32Array(types)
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
	var cells := _width * _height
	var has_terrain := _terrain.size() >= cells
	var has_fog := _fog.size() >= cells
	for tile_y in _height:
		for tile_x in _width:
			var index := tile_y * _width + tile_x
			var tile_rect := Rect2(
				origin + Vector2(tile_x, tile_y) * cell_size, Vector2(cell_size, cell_size))
			var base := TERRAIN_GRASS_COLOR
			if has_terrain:
				base = terrain_color(_terrain[index])
			draw_rect(tile_rect, base)
			if has_fog:
				var overlay := fog_overlay(_fog[index])
				if overlay.a > 0.0:
					draw_rect(tile_rect, overlay)
	for index in _ids.size():
		var kind: int = _kinds[index]
		if kind != _kind_unit and kind != _kind_villager and kind != _kind_building and kind != _kind_trade_cart and kind != _kind_trade_ship and kind != _kind_hunting_animal and kind != _kind_transport_ship:
			if kind == _kind_resource_node:
				draw_rect(Rect2(origin + Vector2(_positions_x[index], _positions_y[index]) * cell_size, Vector2.ONE * maxf(1.0, cell_size * 0.5)), RESOURCE_COLOR)
			continue
		var team: int = _teams[index]
		var color := NEUTRAL_COLOR
		if team >= 0:
			color = PlayerColors.color_of(team)
		if team == _my_team:
			color = color.lightened(0.2)
		var point := origin + Vector2(_positions_x[index], _positions_y[index]) * cell_size
		var extent := 2.0 if kind == _kind_unit or kind == _kind_villager or kind == _kind_transport_ship or kind == _kind_trade_ship else 3.5
		draw_rect(Rect2(point - Vector2.ONE * extent * 0.5, Vector2.ONE * extent), color)
	draw_rect(Rect2(origin, Vector2(_width, _height) * cell_size), Color(0.35, 0.4, 0.46, 0.8), false, 1.0)
	_draw_camera(origin, cell_size)
	_draw_alerts(origin, cell_size)
	_draw_signals(origin, cell_size)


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


func _gui_input(event: InputEvent) -> void:
	if not event is InputEventMouseButton:
		return
	var mouse_button := event as InputEventMouseButton
	if not mouse_button.pressed or mouse_button.button_index != MOUSE_BUTTON_LEFT:
		return
	var layout := _layout()
	var cell_size: float = layout["cell_size"]
	var origin: Vector2 = layout["origin"]
	var world := (mouse_button.position - origin) / maxf(0.001, cell_size)
	jump_requested.emit(world)
	accept_event()

