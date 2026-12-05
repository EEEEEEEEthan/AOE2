class_name IsoCamera
extends Camera3D

const PAN_SPEED := 14.0
const ZOOM_STEP := 2.0
const MIN_ORTHO_SIZE := 8.0
const MAX_ORTHO_SIZE := 24.0
const EDGE_SCROLL_SPEED := 14.0
const EDGE_SCROLL_MARGIN := 24.0
const DEFAULT_SPEED_PERCENT := 100.0
const SCROLL_SPEED_KEY := "scroll_speed"
const ZOOM_SPEED_KEY := "zoom_speed"
const ACTION_PAN_FORWARD := "camera_pan_forward"
const ACTION_PAN_BACK := "camera_pan_back"
const ACTION_PAN_LEFT := "camera_pan_left"
const ACTION_PAN_RIGHT := "camera_pan_right"
const ACTION_ZOOM_IN := "camera_zoom_in"
const ACTION_ZOOM_OUT := "camera_zoom_out"
const ACTION_DRAG_PAN := "camera_drag_pan"

@export var focus := Vector3(16.0, 0.0, 16.0)
@export var distance := 40.0
@export var ortho_size := 14.0
@export var grid_width := 32.0
@export var grid_height := 32.0
@export var edge_scroll_enabled := true
@export var edge_scroll_margin := EDGE_SCROLL_MARGIN

var _dragging := false

func _ready() -> void:
	projection = Camera3D.PROJECTION_ORTHOGONAL
	refresh_view()

func _process(delta: float) -> void:
	if _键盘输入被占用():
		return
	var velocity := _keyboard_velocity() + _edge_scroll_velocity()
	if velocity == Vector3.ZERO:
		return
	focus += velocity * delta
	refresh_view()


## 聊天输入框获得焦点或聊天面板打开时，键盘/边缘平移都应让位给打字，避免 WASD 拼音输入带动镜头。
func _键盘输入被占用() -> bool:
	var viewport := get_viewport()
	if viewport != null and viewport.gui_get_focus_owner() is LineEdit:
		return true
	var parent := get_parent()
	var ui := parent.get_node_or_null("Hud") if parent != null else null
	return ui != null and ui.has_method("聊天面板打开") and bool(ui.聊天面板打开())

func _unhandled_input(event: InputEvent) -> void:
	if InputMap.has_action(ACTION_DRAG_PAN):
		if event.is_action_pressed(ACTION_DRAG_PAN):
			_dragging = true
			get_viewport().set_input_as_handled()
			return
		if event.is_action_released(ACTION_DRAG_PAN):
			_dragging = false
			return
	if _dragging and event is InputEventMouseMotion:
		_drag_by((event as InputEventMouseMotion).relative)
		get_viewport().set_input_as_handled()
		return
	if InputMap.has_action(ACTION_ZOOM_IN) and event.is_action_pressed(ACTION_ZOOM_IN):
		_zoom_by(-ZOOM_STEP * _speed_multiplier(ZOOM_SPEED_KEY))
	elif InputMap.has_action(ACTION_ZOOM_OUT) and event.is_action_pressed(ACTION_ZOOM_OUT):
		_zoom_by(ZOOM_STEP * _speed_multiplier(ZOOM_SPEED_KEY))

func _keyboard_velocity() -> Vector3:
	var pan := Vector3.ZERO
	var forward := _forward()
	var right := _right()
	if _action_pressed(ACTION_PAN_FORWARD):
		pan += forward
	if _action_pressed(ACTION_PAN_BACK):
		pan -= forward
	if _action_pressed(ACTION_PAN_LEFT):
		pan -= right
	if _action_pressed(ACTION_PAN_RIGHT):
		pan += right
	if pan == Vector3.ZERO:
		return Vector3.ZERO
	return pan.normalized() * PAN_SPEED * _speed_multiplier(SCROLL_SPEED_KEY)

func _edge_scroll_velocity() -> Vector3:
	if not _edge_scroll_allowed() or _dragging:
		return Vector3.ZERO
	var viewport := get_viewport()
	if viewport == null or get_tree().paused:
		return Vector3.ZERO
	if viewport.gui_get_hovered_control() != null:
		return Vector3.ZERO
	var rect := viewport.get_visible_rect()
	var mouse := viewport.get_mouse_position()
	if not rect.has_point(mouse):
		return Vector3.ZERO
	var horizontal := _edge_amount(mouse.x - rect.position.x, rect.size.x)
	var vertical := _edge_amount(mouse.y - rect.position.y, rect.size.y)
	return _edge_velocity(horizontal, vertical)

func _edge_velocity(horizontal: float, vertical: float) -> Vector3:
	if horizontal == 0.0 and vertical == 0.0:
		return Vector3.ZERO
	return (_right() * horizontal - _forward() * vertical) * EDGE_SCROLL_SPEED * _speed_multiplier(SCROLL_SPEED_KEY)

func _edge_amount(position: float, length: float) -> float:
	if edge_scroll_margin <= 0.0 or length <= 0.0:
		return 0.0
	if position < edge_scroll_margin:
		return -clampf((edge_scroll_margin - position) / edge_scroll_margin, 0.0, 1.0)
	if position > length - edge_scroll_margin:
		return clampf((position - (length - edge_scroll_margin)) / edge_scroll_margin, 0.0, 1.0)
	return 0.0

func _edge_scroll_allowed() -> bool:
	if not edge_scroll_enabled:
		return false
	var store := get_node_or_null("/root/Settings")
	if store == null:
		return true
	return bool(store.value("game", "edge_scroll"))

func _speed_multiplier(key: String) -> float:
	var store := get_node_or_null("/root/Settings")
	if store == null:
		return 1.0
	var percent: Variant = store.value("game", key)
	if percent == null:
		return 1.0
	return maxf(float(percent) / DEFAULT_SPEED_PERCENT, 0.0)


func _drag_by(relative: Vector2) -> void:
	var viewport := get_viewport()
	if viewport == null:
		return
	var height := viewport.get_visible_rect().size.y
	if height <= 0.0:
		return
	var scale := ortho_size / height
	focus += (-_right() * relative.x + _forward() * relative.y) * scale
	refresh_view()

func _action_pressed(action: String) -> bool:
	return InputMap.has_action(action) and Input.is_action_pressed(action)

func _forward() -> Vector3:
	var forward := -global_transform.basis.z
	forward.y = 0.0
	return forward.normalized()

func _right() -> Vector3:
	var right := global_transform.basis.x
	right.y = 0.0
	return right.normalized()

func _zoom_by(amount: float) -> void:
	ortho_size = clampf(ortho_size + amount, MIN_ORTHO_SIZE, MAX_ORTHO_SIZE)
	refresh_view()

func refresh_view() -> void:
	focus.x = clampf(focus.x, 0.0, grid_width)
	focus.y = 0.0
	focus.z = clampf(focus.z, 0.0, grid_height)
	size = ortho_size
	position = focus + Vector3(1.0, 1.0, 1.0).normalized() * distance
	look_at(focus, Vector3.UP)
