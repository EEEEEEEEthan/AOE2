extends Node
## 验收城镇中心：与游戏相同 iso 方位（相机在 +X+Y+Z），对照暗黑时代布局出图。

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
	environment.background_color = Color(0.42, 0.56, 0.36, 1.0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.72, 0.74, 0.68, 1.0)
	environment.ambient_light_energy = 0.85
	world_environment.environment = environment
	root.add_child(world_environment)

	var light := DirectionalLight3D.new()
	light.rotation_degrees = Vector3(-50.0, 40.0, 0.0)
	light.light_energy = 1.15
	light.shadow_enabled = false
	root.add_child(light)

	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(16.0, 16.0)
	ground.mesh = plane
	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.34, 0.48, 0.28, 1.0)
	ground.material_override = ground_mat
	ground.position = Vector3(0.0, -0.01, 0.0)
	root.add_child(ground)

	# 4×4 足迹示意格线（可选视觉锚点）
	_add_footprint_hint(root)

	var team := Color(0.22, 0.42, 0.82, 1.0)
	var model: Dictionary = VOX_MODEL.load_model(VOX_PATH, team, SCALE)
	var instance := MeshInstance3D.new()
	instance.name = "城镇中心"
	instance.mesh = model.get("mesh")
	instance.position = model.get("offset", Vector3.ZERO)
	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.roughness = 0.9
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	instance.material_override = mat
	root.add_child(instance)

	# 与 iso_camera 相同：从 +X+Y+Z 看向原点
	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 8.0
	camera.near = 0.05
	camera.far = 80.0
	root.add_child(camera)
	camera.current = true
	_摆相机(camera, 8.0, Vector3(1.0, 1.0, 1.0), 28.0, Vector3(0.0, 0.7, 0.0))

	for frame in CAPTURE_FRAMES:
		await get_tree().process_frame
	await _save("城镇中心-近景.png")

	_摆相机(camera, 5.5, Vector3(1.0, 1.05, 1.0), 22.0, Vector3(0.0, 1.1, 0.2))
	for frame in 12:
		await get_tree().process_frame
	await _save("城镇中心-高台特写.png")

	_摆相机(camera, 8.5, Vector3(1.15, 0.95, 0.85), 30.0, Vector3(0.0, 0.6, 0.0))
	for frame in 12:
		await get_tree().process_frame
	await _save("城镇中心-院落.png")

	# 左棚（格 0,2-3）棚柱特写：应能数清 6 根
	_摆相机(camera, 3.2, Vector3(1.0, 0.85, 1.2), 14.0, Vector3(-1.35, 0.55, 0.85))
	for frame in 12:
		await get_tree().process_frame
	await _save("城镇中心-棚柱特写.png")
	get_tree().quit(0)


func _摆相机(camera: Camera3D, ortho: float, 方向: Vector3, 距离: float, 焦点: Vector3) -> void:
	camera.size = ortho
	camera.position = 方向.normalized() * 距离
	camera.look_at(焦点, Vector3.UP)


func _add_footprint_hint(root: Node3D) -> void:
	var mesh := ImmediateMesh.new()
	var mi := MeshInstance3D.new()
	mi.name = "足迹示意"
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = Color(0.15, 0.2, 0.12, 0.55)
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mi.material_override = mat
	# 半透明底板标出 4×4
	var box_mesh := BoxMesh.new()
	box_mesh.size = Vector3(4.0, 0.02, 4.0)
	mi.mesh = box_mesh
	mi.position = Vector3(0.0, -0.02, 0.0)
	root.add_child(mi)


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
