extends Node
## 单独验收城镇中心体素：对照暗黑时代木构高台外观，近景多角度截图。

const CAPTURE_FRAMES := 24
const VOX_PATH := "res://assets/vox/城镇中心.vox"
const VOX_MODEL := preload("res://presentation/vox_model.gd")
const SCALE := 1.0 / 16.0


func _ready() -> void:
	_capture()


func _capture() -> void:
	get_window().size = Vector2i(1440, 900)
	var previous := get_tree().current_scene
	if previous != null:
		previous.queue_free()
		await get_tree().process_frame
	var root := Node3D.new()
	root.name = "城镇中心预览"
	get_tree().root.add_child(root)
	get_tree().current_scene = root

	var world_environment := WorldEnvironment.new()
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0.45, 0.58, 0.38, 1.0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.72, 0.74, 0.68, 1.0)
	environment.ambient_light_energy = 0.85
	world_environment.environment = environment
	root.add_child(world_environment)

	var light := DirectionalLight3D.new()
	light.rotation_degrees = Vector3(-52.0, 35.0, 0.0)
	light.light_energy = 1.15
	light.shadow_enabled = false
	root.add_child(light)

	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(14.0, 14.0)
	ground.mesh = plane
	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.34, 0.48, 0.28, 1.0)
	ground.material_override = ground_mat
	ground.position = Vector3(0.0, -0.01, 0.0)
	root.add_child(ground)

	var team := Color(0.22, 0.42, 0.82, 1.0)
	var model: Dictionary = VOX_MODEL.load_model(VOX_PATH, team, SCALE)
	var mesh: ArrayMesh = model.get("mesh")
	var offset: Vector3 = model.get("offset", Vector3.ZERO)
	var instance := MeshInstance3D.new()
	instance.name = "城镇中心"
	instance.mesh = mesh
	instance.position = offset
	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.roughness = 0.9
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	instance.material_override = mat
	root.add_child(instance)

	var camera_script := load("res://presentation/iso_camera.gd") as GDScript
	var camera := camera_script.new() as Camera3D
	camera.set("focus", Vector3(0.0, 0.6, 0.0))
	camera.set("ortho_size", 7.5)
	root.add_child(camera)

	for frame in CAPTURE_FRAMES:
		await get_tree().process_frame
	await _save("城镇中心-近景.png")

	camera.set("ortho_size", 5.2)
	camera.set("focus", Vector3(0.0, 0.9, 0.4))
	camera.call("refresh_view")
	for frame in 12:
		await get_tree().process_frame
	await _save("城镇中心-高台特写.png")

	camera.rotation_degrees.y += 90.0
	camera.set("ortho_size", 7.5)
	camera.set("focus", Vector3(0.0, 0.6, 0.0))
	camera.call("refresh_view")
	for frame in 12:
		await get_tree().process_frame
	await _save("城镇中心-侧面.png")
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
