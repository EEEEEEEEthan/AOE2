extends Node
## 验收城镇中心：与游戏相同 iso 方位（相机在 +X+Y+Z），对照暗黑时代布局出图。

const CAPTURE_FRAMES := 24
const VOX_PATH := "res://assets/vox/城镇中心.vox"
const VOX_MODEL := preload("res://presentation/vox_model.gd")
const 格缝着色器 := preload("res://tests/tools/格缝网格.gdshader")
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
	environment.background_color = Color(0.40, 0.54, 0.34, 1.0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.72, 0.74, 0.68, 1.0)
	environment.ambient_light_energy = 0.85
	world_environment.environment = environment
	root.add_child(world_environment)

	var light := DirectionalLight3D.new()
	light.rotation_degrees = Vector3(-48.0, 38.0, 0.0)
	light.light_energy = 1.15
	light.shadow_enabled = false
	root.add_child(light)

	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(16.0, 16.0)
	ground.mesh = plane
	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.33, 0.47, 0.27, 1.0)
	ground.material_override = ground_mat
	ground.position = Vector3(0.0, -0.01, 0.0)
	root.add_child(ground)

	_add_footprint_hint(root)
	_add_grid_seams(root)

	var abs_path := ProjectSettings.globalize_path(VOX_PATH)
	var vox_md5 := FileAccess.get_md5(abs_path)
	var vox_bytes := 0
	var file := FileAccess.open(abs_path, FileAccess.READ)
	if file != null:
		vox_bytes = file.get_length()
		file.close()
	if vox_md5.is_empty():
		vox_md5 = "missing"
	print("VOX_LOADED path=%s bytes=%d md5=%s" % [abs_path, vox_bytes, vox_md5])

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

	var hud := CanvasLayer.new()
	root.add_child(hud)
	var label := Label.new()
	label.text = "v13 grid-xyz md5=%s" % vox_md5.substr(0, 12)
	label.position = Vector2(16, 12)
	label.add_theme_color_override("font_color", Color(1, 1, 0.75, 1))
	label.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.85))
	label.add_theme_constant_override("shadow_offset_x", 1)
	label.add_theme_constant_override("shadow_offset_y", 1)
	hud.add_child(label)

	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 8.0
	camera.near = 0.05
	camera.far = 80.0
	root.add_child(camera)
	camera.current = true

	# 近景：略偏右，露出 +X 梯与两侧棚柱
	_摆相机(camera, 7.6, Vector3(1.05, 1.0, 0.95), 27.0, Vector3(-0.15, 0.75, 0.05))
	for frame in CAPTURE_FRAMES:
		await get_tree().process_frame
	await _save("城镇中心-近景.png")

	# 高台：贴主楼，核对顶棚相对位与朝向
	_摆相机(camera, 4.8, Vector3(0.95, 1.15, 1.05), 20.0, Vector3(-0.35, 1.25, -0.15))
	for frame in 16:
		await get_tree().process_frame
	await _save("城镇中心-高台特写.png")

	_摆相机(camera, 8.5, Vector3(1.15, 0.95, 0.85), 30.0, Vector3(0.0, 0.6, 0.0))
	for frame in 12:
		await get_tree().process_frame
	await _save("城镇中心-院落.png")

	# 贴近左棚近端，核对三角兽皮内倾与木柱外露
	_摆相机(camera, 2.5, Vector3(0.65, 0.75, 1.35), 11.5, Vector3(-1.55, 0.75, 0.35))
	for frame in 12:
		await get_tree().process_frame
	await _save("城镇中心-棚柱特写.png")
	get_tree().quit(0)


func _摆相机(camera: Camera3D, ortho: float, 方向: Vector3, 距离: float, 焦点: Vector3) -> void:
	camera.size = ortho
	camera.position = 方向.normalized() * 距离
	camera.look_at(焦点, Vector3.UP)


func _add_footprint_hint(root: Node3D) -> void:
	var mi := MeshInstance3D.new()
	mi.name = "足迹示意"
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = Color(0.15, 0.2, 0.12, 0.55)
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mi.material_override = mat
	var box_mesh := BoxMesh.new()
	box_mesh.size = Vector3(4.0, 0.02, 4.0)
	mi.mesh = box_mesh
	mi.position = Vector3(0.0, -0.02, 0.0)
	root.add_child(mi)


func _add_grid_seams(root: Node3D) -> void:
	# 仅预览参考；正式游戏路径不引用。盒面略离整数平面，避免整面落在接缝上被涂黑。
	var mat := ShaderMaterial.new()
	mat.shader = 格缝着色器
	mat.set_shader_parameter("line_color", Color(0.0, 0.0, 0.0, 0.92))
	mat.set_shader_parameter("cell_size", 1.0)
	mat.set_shader_parameter("line_width", 0.03)

	var 笼 := MeshInstance3D.new()
	笼.name = "格缝网格"
	var box_mesh := BoxMesh.new()
	box_mesh.size = Vector3(4.04, 3.04, 4.04)
	笼.mesh = box_mesh
	笼.position = Vector3(0.0, 1.53, 0.0)
	笼.material_override = mat
	root.add_child(笼)

	# 贴地一层，方便审 XZ 足迹格
	var 地面格 := MeshInstance3D.new()
	地面格.name = "格缝地面"
	var plane := PlaneMesh.new()
	plane.size = Vector2(4.04, 4.04)
	地面格.mesh = plane
	地面格.position = Vector3(0.0, 0.02, 0.0)
	地面格.material_override = mat
	root.add_child(地面格)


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
