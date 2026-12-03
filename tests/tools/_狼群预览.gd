extends Node
## 抓狼群截图：城镇中心旁的村民正在采集，狼群主动扑向村民并发起攻击。

const CAPTURE_FRAMES := 8
const TICK_SECONDS := 1.0 / 30.0


func _ready() -> void:
	_capture()


func _capture() -> void:
	var previous := get_tree().current_scene
	if previous != null:
		previous.queue_free()
		await get_tree().process_frame
	var root := Node3D.new()
	root.name = "WolfPackPreview"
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
	camera.set("focus", Vector3(15.0, 0.0, 10.0))
	camera.set("ortho_size", 12.0)
	root.add_child(camera)

	var bridge := GameBridge.new()
	root.add_child(bridge)
	bridge.StartWolfPackShowcase()
	bridge.call("RevealAllVision")

	var view_script := load("res://presentation/world_view.gd") as GDScript
	var view := view_script.new() as Node3D
	root.add_child(view)
	view.call("build_terrain", bridge)
	view.call("refresh", bridge)

	for frame in CAPTURE_FRAMES:
		bridge.Step(TICK_SECONDS)
		bridge.call("RevealAllVision")
		view.call("refresh", bridge)
		await get_tree().process_frame
	await _save("wolf_pack_showcase.png")
	get_tree().quit(0)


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
