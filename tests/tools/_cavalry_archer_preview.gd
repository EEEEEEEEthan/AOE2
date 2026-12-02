extends Node
## 抓骑射手截图：靶场旁陈列骑射手/重装骑射手，对阵步兵与散兵。

const CAPTURE_FRAMES := 30
const TICK_SECONDS := 1.0 / 30.0
const CAVALRY_ARCHER_TYPES := [28, 29]


func _ready() -> void:
	_capture()


func _capture() -> void:
	get_window().size = Vector2i(1440, 900)
	var previous := get_tree().current_scene
	if previous != null:
		previous.queue_free()
		await get_tree().process_frame
	var root := Node3D.new()
	root.name = "CavalryArcherPreview"
	get_tree().root.add_child(root)
	get_tree().current_scene = root

	var world_environment := WorldEnvironment.new()
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0.09, 0.11, 0.15, 1.0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.62, 0.66, 0.74, 1.0)
	environment.ambient_light_energy = 0.7
	world_environment.environment = environment
	root.add_child(world_environment)

	var light := DirectionalLight3D.new()
	light.rotation_degrees = Vector3(-60.0, 0.0, 0.0)
	light.light_energy = 1.1
	root.add_child(light)

	var camera_script := load("res://presentation/iso_camera.gd") as GDScript
	var camera := camera_script.new() as Camera3D
	camera.set("focus", Vector3(16.0, 0.0, 11.0))
	camera.set("ortho_size", 22.0)
	root.add_child(camera)

	var bridge := GameBridge.new()
	root.add_child(bridge)
	bridge.StartCavalryArcherShowcase()
	bridge.RevealAllVision()

	var view_script := load("res://presentation/world_view.gd") as GDScript
	var view := view_script.new() as Node3D
	root.add_child(view)
	view.call("build_terrain", bridge)
	view.call("refresh", bridge)
	_add_unit_labels(root, bridge)

	for frame in CAPTURE_FRAMES:
		bridge.Step(TICK_SECONDS)
		view.call("refresh", bridge)
		await get_tree().process_frame
	await _save("cavalry_archer_units.png")
	_add_icon_overlay(root, bridge)
	for frame in 10:
		await get_tree().process_frame
	await _save("cavalry_archer_icons.png")
	get_tree().quit(0)


func _add_icon_overlay(root: Node3D, bridge: GameBridge) -> void:
	var layer := CanvasLayer.new()
	root.add_child(layer)
	var panel := PanelContainer.new()
	panel.position = Vector2(40, 40)
	layer.add_child(panel)
	var margin := MarginContainer.new()
	for side in ["left", "right", "top", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 18)
	panel.add_child(margin)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 12)
	margin.add_child(box)
	var title := Label.new()
	title.text = "骑射手线（靶场机动远程）"
	title.add_theme_font_size_override("font_size", 28)
	box.add_child(title)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 24)
	box.add_child(row)
	for unit_type in CAVALRY_ARCHER_TYPES:
		var item := VBoxContainer.new()
		item.add_theme_constant_override("separation", 6)
		row.add_child(item)
		var icon := (load("res://presentation/实体图标.gd") as GDScript).new() as Control
		icon.custom_minimum_size = Vector2(96, 96)
		icon.set("种类", 1)
		icon.set("编号", unit_type)
		item.add_child(icon)
		var name_label := Label.new()
		name_label.text = bridge.UnitName(unit_type)
		name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		name_label.add_theme_font_size_override("font_size", 22)
		item.add_child(name_label)


func _add_unit_labels(root: Node3D, bridge: GameBridge) -> void:
	for entity: Dictionary in bridge.Snapshot():
		var unit_type := int(entity.get("unit_type", -1))
		var label := Label3D.new()
		if int(entity["team"]) == bridge.MyTeam and unit_type in CAVALRY_ARCHER_TYPES:
			label.text = bridge.UnitName(unit_type)
			label.modulate = Color(1.0, 0.95, 0.75)
		elif int(entity["team"]) != bridge.MyTeam and unit_type >= 0:
			label.text = bridge.UnitName(unit_type)
			label.modulate = Color(0.95, 0.6, 0.55)
		else:
			continue
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.no_depth_test = true
		label.font_size = 56
		label.outline_size = 10
		label.position = Vector3(float(entity["x"]), 2.0, float(entity["y"]))
		root.add_child(label)


func _save(file_name: String) -> void:
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	var path := _run_directory().path_join(file_name)
	image.save_png(path)
	print("SCREENSHOT %s %dx%d" % [path, image.get_width(), image.get_height()])


func _run_directory() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--run-directory="):
			return argument.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
