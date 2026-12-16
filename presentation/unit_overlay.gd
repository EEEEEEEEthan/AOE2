class_name UnitOverlay
extends Control

# 建筑种类由 GameBridge 在 configure() 时注入，表现层不保留数值副本。
var _kind_building := 0
const HEALTH_BAR_WIDTH := 30.0
const HEALTH_BAR_HEIGHT := 4.0
const HEALTH_BAR_RAISE := 0.9
const GROUP_BADGE_RADIUS := 8.0
const GROUP_BADGE_RAISE := 12.0
const FLAG_SECONDS := 1.2
const PING_SECONDS := 5.0
const FLAG_POLE_HEIGHT := 18.0
const FLAG_WIDTH := 11.0
const FLAG_HEIGHT := 7.0

var _实体列: 实体列
var _my_team := -1
var _selected: Dictionary = {}
var _groups: Dictionary = {}
var _flags: Array = []
var _pings: Array = []
var _camera: Camera3D
var _world_view: WorldView
var _设置: SettingsStore
# 血条显示档位：0＝始终显示；1＝仅在受伤或选中时；2＝关闭。
# 缓存避免逐实体查字典，设置页“应用”后由 _process 检测变化并重绘。
var _血条档位 := 1
# 记录上一帧的相机变换/正交尺寸与画布尺寸，只在它们变化时才重绘，
# 避免每帧为全部实体做世界→屏幕投影。
var _上次相机变换 := Transform3D()
var _上次相机尺寸 := -1.0
var _上次画布尺寸 := Vector2(-1.0, -1.0)


func configure(camera: Camera3D, world_view: WorldView, bridge: GameBridge) -> void:
	_camera = camera
	_world_view = world_view
	_kind_building = bridge.KindBuilding
	_设置 = get_node_or_null("/root/Settings") as SettingsStore
	_血条档位 = _读取血条档位()
	_上次相机尺寸 = -1.0
	_上次画布尺寸 = Vector2(-1.0, -1.0)


func update(列: 实体列, selected_ids: Array, groups: Dictionary, my_team := -1) -> void:
	_实体列 = 列
	_my_team = my_team
	_selected.clear()
	for entity_id in selected_ids:
		_selected[int(entity_id)] = true
	_groups = groups
	queue_redraw()


func show_flag(world_x: float, world_y: float, color: Color) -> void:
	_flags.append({
		"x": world_x,
		"y": world_y,
		"color": color,
		"until": Time.get_ticks_msec() + int(FLAG_SECONDS * 1000.0),
	})
	queue_redraw()


func 显示地图信号(world_x: float, world_y: float, color: Color) -> void:
	_pings.append({
		"x": world_x,
		"y": world_y,
		"color": color,
		"until": Time.get_ticks_msec() + int(PING_SECONDS * 1000.0),
	})
	queue_redraw()


func _读取血条档位() -> int:
	if _设置 == null:
		return 1
	var 档位: Variant = _设置.value(SettingsStore.SECTION_GAME, "血条")
	if 档位 == null:
		return 1
	return clampi(int(档位), 0, 2)


func _process(_delta: float) -> void:
	# 快照数据变化由 update() 触发重绘；这里只处理随时间变化的动态内容：
	# 旗标/地图信号的过期、地图信号的脉冲动画，以及相机/画布变化。
	# 画面静止且无动态图标时不再重绘，省下每帧的逐实体屏幕投影。
	var 需要重绘 := false
	var 档位 := _读取血条档位()
	if 档位 != _血条档位:
		_血条档位 = 档位
		需要重绘 = true # 血条显示档位切换后立即按新档位重绘
	var 旗标数 := _flags.size()
	var 信号数 := _pings.size()
	_expire_flags()
	_expire_pings()
	if _flags.size() != 旗标数 or _pings.size() != 信号数:
		需要重绘 = true # 图标过期，需要重绘把它擦掉
	if not _pings.is_empty():
		需要重绘 = true # 地图信号有脉冲动画，需要连续帧
	if _camera != null:
		var 变换 := _camera.global_transform
		var 尺寸 := _camera.size
		if 变换 != _上次相机变换 or 尺寸 != _上次相机尺寸:
			_上次相机变换 = 变换
			_上次相机尺寸 = 尺寸
			需要重绘 = true
	if size != _上次画布尺寸:
		_上次画布尺寸 = size
		需要重绘 = true
	if 需要重绘:
		queue_redraw()


func _expire_pings() -> void:
	if _pings.is_empty():
		return
	var now := Time.get_ticks_msec()
	var alive: Array = []
	for ping in _pings:
		if int(ping["until"]) > now:
			alive.append(ping)
	_pings = alive


func _expire_flags() -> void:
	if _flags.is_empty():
		return
	var now := Time.get_ticks_msec()
	var alive: Array = []
	for flag in _flags:
		if int(flag["until"]) > now:
			alive.append(flag)
	_flags = alive


func _draw() -> void:
	if _camera == null:
		return
	var bounds := Rect2(Vector2.ZERO, size)
	var font := get_theme_default_font()
	var font_size := get_theme_default_font_size()
	if _实体列 == null:
		return
	for 下标 in _实体列.数量():
		# 先用廉价的列读取判断是否需要绘制，只给需要绘制的实体做屏幕投影；
		# 绝大多数健康、未选中、无编队的单位在这里直接跳过，省掉 unproject_position。
		var entity_id := _实体列.编号(下标)
		var 被选中 := _selected.has(entity_id)
		var 有编队 := _groups.has(entity_id)
		var 已受伤 := _实体列.生命值(下标) < _实体列.生命上限(下标)
		var 是国王 := _实体列.是国王(下标)
		var 需画集结 := (
			被选中
			and _实体列.类别(下标) == _kind_building
			and _实体列.阵营(下标) == _my_team)
		var 显示血条 := false
		match _血条档位:
			0:
				显示血条 = true
			1:
				显示血条 = 被选中 or 已受伤
			_:
				显示血条 = false
		if not (显示血条 or 有编队 or 需画集结 or 是国王):
			continue
		var screen := _entity_screen_position(下标)
		if not bounds.has_point(screen):
			continue
		if 是国王:
			_draw_king_marker(screen)
		if 显示血条:
			_draw_health_bar(screen, 下标)
		if 有编队:
			_draw_group_badge(screen, int(_groups[entity_id]), font, font_size)
		if 需画集结:
			_draw_selected_rally(下标)
	for flag in _flags:
		_draw_flag(flag)
	for ping in _pings:
		_draw_ping(ping)


func _draw_ping(ping: Dictionary) -> void:
	var world_x := float(ping["x"])
	var world_y := float(ping["y"])
	var ground := _world_view.ground_level_at(world_x, world_y)
	var base := _camera.unproject_position(Vector3(world_x, ground, world_y))
	var color: Color = ping["color"]
	var pulse := 0.5 + 0.5 * sin(float(Time.get_ticks_msec()) * 0.012)
	color.a = 0.4 + 0.6 * pulse
	var radius := 10.0 + 6.0 * pulse
	draw_arc(base, radius, 0.0, TAU, 28, color, 2.0)
	draw_circle(base, 3.0, color)
	draw_line(base - Vector2(0.0, 26.0), base, color, 2.0)


func _entity_screen_position(下标: int) -> Vector2:
	var center_x := _实体列.横坐标(下标)
	var center_y := _实体列.纵坐标(下标)
	if _实体列.类别(下标) == _kind_building:
		center_x = center_x - 0.5 + float(_实体列.占地宽(下标)) * 0.5
		center_y = center_y - 0.5 + float(_实体列.占地高(下标)) * 0.5
	var ground := _world_view.ground_level_at(center_x, center_y)
	return _camera.unproject_position(Vector3(center_x, ground + HEALTH_BAR_RAISE, center_y))


## 国王标记：头顶金色皇冠菱形，便于在战场上快速识别。
func _draw_king_marker(screen: Vector2) -> void:
	var center := screen + Vector2(0.0, -24.0)
	var points := PackedVector2Array([
		center + Vector2(0.0, -8.0),
		center + Vector2(7.0, 0.0),
		center + Vector2(0.0, 8.0),
		center + Vector2(-7.0, 0.0),
	])
	draw_colored_polygon(points, Color(1.0, 0.82, 0.2, 0.95))
	draw_polyline(PackedVector2Array([points[0], points[1], points[2], points[3], points[0]]),
		Color(0.45, 0.3, 0.0, 0.95), 1.5)


func _draw_health_bar(screen: Vector2, 下标: int) -> void:
	var ratio := clampf(
		float(_实体列.生命值(下标)) / float(maxi(1, _实体列.生命上限(下标))), 0.0, 1.0)
	var origin := screen + Vector2(-HEALTH_BAR_WIDTH * 0.5, 0.0)
	draw_rect(Rect2(origin, Vector2(HEALTH_BAR_WIDTH, HEALTH_BAR_HEIGHT)), Color(0.02, 0.02, 0.02, 0.8))
	var fill_color := Color(0.35, 0.85, 0.3)
	if ratio <= 0.25:
		fill_color = Color(0.9, 0.28, 0.22)
	elif ratio <= 0.5:
		fill_color = Color(0.92, 0.76, 0.22)
	draw_rect(Rect2(origin, Vector2(HEALTH_BAR_WIDTH * ratio, HEALTH_BAR_HEIGHT)), fill_color)


func _draw_group_badge(screen: Vector2, group: int, font: Font, font_size: int) -> void:
	var center := screen + Vector2(0.0, -GROUP_BADGE_RAISE)
	draw_circle(center, GROUP_BADGE_RADIUS, Color(0.05, 0.09, 0.18, 0.85))
	draw_arc(center, GROUP_BADGE_RADIUS, 0.0, TAU, 24, Color(0.88, 0.9, 0.95), 1.0)
	var text := str(group)
	var text_size := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size)
	var baseline := center + Vector2(-text_size.x * 0.5, text_size.y * 0.35)
	draw_string(font, baseline, text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, Color.WHITE)


func _draw_selected_rally(下标: int) -> void:
	# 只画己方建筑的集结点，避免联机时看到敌方旗帜；未设集结点或坐标无效则跳过。
	if _实体列.阵营(下标) != _my_team:
		return
	var cell_x := _实体列.集结X(下标)
	var cell_y := _实体列.集结Y(下标)
	if cell_x < 0 or cell_y < 0:
		return
	_draw_flag_at(float(cell_x) + 0.5, float(cell_y) + 0.5, PlayerColors.color_of(_my_team))


func _draw_flag(flag: Dictionary) -> void:
	_draw_flag_at(float(flag["x"]), float(flag["y"]), flag["color"])


func _draw_flag_at(world_x: float, world_y: float, color: Color) -> void:
	var ground := _world_view.ground_level_at(world_x, world_y)
	var base := _camera.unproject_position(Vector3(world_x, ground, world_y))
	var top := base - Vector2(0.0, FLAG_POLE_HEIGHT)
	draw_line(base, top, Color(0.94, 0.94, 0.9), 2.0)
	draw_colored_polygon(
		PackedVector2Array([
			top,
			top + Vector2(FLAG_WIDTH, FLAG_HEIGHT * 0.5),
			top + Vector2(0.0, FLAG_HEIGHT),
		]),
		color)
