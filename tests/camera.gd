extends TestBase

func run() -> void:
	_check_edge_amount()
	_check_edge_speed()
	_check_drag_clamp()
	_check_edge_scroll_setting()

func _check_edge_amount() -> void:
	var camera := IsoCamera.new()
	camera.edge_scroll_margin = 24.0
	add_child(camera)
	check_eq(int(round(camera._edge_amount(0.0, 100.0) * 100.0)), -100,
			"left edge scrolls fully")
	check_eq(int(round(camera._edge_amount(12.0, 100.0) * 100.0)), -50,
			"half margin scrolls at half rate")
	check_eq(int(round(camera._edge_amount(50.0, 100.0) * 100.0)), 0,
			"center does not edge scroll")
	check_eq(int(round(camera._edge_amount(100.0, 100.0) * 100.0)), 100,
			"right edge scrolls fully")
	camera.queue_free()

func _check_edge_speed() -> void:
	var camera := IsoCamera.new()
	add_child(camera)
	check(is_equal_approx(camera._edge_velocity(1.0, 0.0).length(), IsoCamera.EDGE_SCROLL_SPEED),
			"full edge scroll reaches the configured speed")
	check(is_equal_approx(camera._edge_velocity(0.0, -1.0).length(), IsoCamera.EDGE_SCROLL_SPEED),
			"vertical edge scroll reaches the configured speed")
	check(camera._edge_velocity(0.0, 0.0) == Vector3.ZERO,
			"center produces no edge velocity")
	camera.queue_free()

func _check_drag_clamp() -> void:
	var camera := IsoCamera.new()
	add_child(camera)
	camera.focus = Vector3(16.0, 0.0, 16.0)
	var before := camera.focus
	camera._drag_by(Vector2.ZERO)
	check(camera.focus.is_equal_approx(before), "zero drag leaves focus unchanged")
	camera._drag_by(Vector2(100000.0, 100000.0))
	check(camera.focus.x >= 0.0 and camera.focus.x <= camera.grid_width,
			"drag keeps focus inside the grid on x")
	check(camera.focus.z >= 0.0 and camera.focus.z <= camera.grid_height,
			"drag keeps focus inside the grid on z")
	camera.queue_free()

func _check_edge_scroll_setting() -> void:
	var store := get_node("/root/Settings") as SettingsStore
	if store == null:
		return
	var camera := IsoCamera.new()
	add_child(camera)
	var original := bool(store.value(SettingsStore.SECTION_GAME, "edge_scroll"))
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", false)
	check(not camera._edge_scroll_allowed(), "edge scroll follows the settings toggle")
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", true)
	check(camera._edge_scroll_allowed(), "edge scroll is enabled by default setting")
	camera.edge_scroll_enabled = false
	check(not camera._edge_scroll_allowed(), "local flag can force edge scroll off")
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", original)
	camera.queue_free()
