extends Node
## 验收中国（东亚）各时代城镇中心：同 iso 方位出图。

const CAPTURE_FRAMES := 20
const SCALE := 1.0 / 16.0
const VOX_MODEL := preload("res://presentation/vox_model.gd")
const 时代表 := [
	{"名": "黑暗时代", "路径": "res://assets/vox/城镇中心_黑暗时代.vox"},
	{"名": "封建时代", "路径": "res://assets/vox/城镇中心_封建时代.vox"},
	{"名": "城堡时代", "路径": "res://assets/vox/城镇中心_城堡时代.vox"},
	{"名": "帝王时代", "路径": "res://assets/vox/城镇中心_帝王时代.vox"},
]


func _ready() -> void:
	_capture()


func _capture() -> void:
	get_window().size = Vector2i(1440, 900)
	var previous := get_tree().current_scene
	if previous != null:
		previous.queue_free()
		await get_tree().process_frame
	var root := Node3D.new()
	root.name = "中国城镇中心预览"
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

	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 8.0
	camera.near = 0.05
	camera.far = 80.0
	root.add_child(camera)
	camera.current = true

	var hud := CanvasLayer.new()
	root.add_child(hud)
	var label := Label.new()
	label.position = Vector2(16, 12)
	label.add_theme_color_override("font_color", Color(1, 1, 0.75, 1))
	label.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.85))
	label.add_theme_constant_override("shadow_offset_x", 1)
	label.add_theme_constant_override("shadow_offset_y", 1)
	hud.add_child(label)

	var team := Color(0.22, 0.55, 0.28, 1.0)
	var instance: MeshInstance3D = null
	for 条目 in 时代表:
		var 路径: String = 条目["路径"]
		var 名: String = 条目["名"]
		var abs_path := ProjectSettings.globalize_path(路径)
		var vox_md5 := FileAccess.get_md5(abs_path)
		print("VOX_LOADED age=%s path=%s md5=%s" % [名, abs_path, vox_md5])
		var model: Dictionary = VOX_MODEL.load_model(路径, team, SCALE)
		if instance != null:
			instance.queue_free()
			await get_tree().process_frame
		instance = MeshInstance3D.new()
		instance.name = "城镇中心"
		instance.mesh = model.get("mesh")
		instance.position = model.get("offset", Vector3.ZERO)
		var mat := StandardMaterial3D.new()
		mat.vertex_color_use_as_albedo = true
		mat.roughness = 0.9
		mat.cull_mode = BaseMaterial3D.CULL_DISABLED
		instance.material_override = mat
		root.add_child(instance)
		label.text = "中国城镇中心 %s md5=%s" % [名, vox_md5.substr(0, 12)]
		_摆相机(camera, 7.8, Vector3(1.05, 1.0, 0.95), 28.0, Vector3(-0.1, 0.9, 0.05))
		for frame in CAPTURE_FRAMES:
			await get_tree().process_frame
		await _save("中国城镇中心-v10-%s-近景.png" % 名)
		_摆相机(camera, 5.0, Vector3(0.95, 1.15, 1.05), 21.0, Vector3(-0.3, 1.35, -0.1))
		for frame in 14:
			await get_tree().process_frame
		await _save("中国城镇中心-v10-%s-高台.png" % 名)
	get_tree().quit(0)


func _摆相机(camera: Camera3D, ortho: float, 方向: Vector3, 距离: float, 焦点: Vector3) -> void:
	camera.size = ortho
	camera.position = 方向.normalized() * 距离
	camera.look_at(焦点, Vector3.UP)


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
