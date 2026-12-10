extends Node

const WARMUP_FRAMES := 20


func _ready() -> void:
	var scene: Node = (load("res://tools/map_editor.tscn") as PackedScene).instantiate()
	add_child(scene)
	var model: MapEditorModel = scene.get("_model")
	model.set_player_count(2)
	model.begin_stroke()
	for cell_y in range(4, 28):
		model.raise_height(16, cell_y, 0, 2)
		model.paint_type(16, cell_y, 0, MapEditorModel.TYPE_CLIFF)
	model.add_placement(MapEditorModel.KIND_SPAWN, 6, 16, 0, 0, 0)
	model.add_placement(MapEditorModel.KIND_SPAWN, 25, 16, 1, 0, 0)
	model.end_stroke()
	model.set_player_alliance(0, 0)
	model.set_player_alliance(1, 0)
	scene.call("_sync_player_controls")
	scene.call("_mark_dirty")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save_panel(scene, "aoe365_panel_ally.png")
	var player_select := scene.get_node("%PlayerSelect") as OptionButton
	player_select.select(1)
	model.set_player_alliance(1, 1)
	scene.call("_refresh_player_fields")
	for frame in 4:
		await get_tree().process_frame
	await _save_panel(scene, "aoe365_panel_enemy.png")
	await _save_full("aoe365_overview.png")
	get_tree().quit(0)


func _save_panel(scene: Node, file_name: String) -> void:
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	var panel := scene.get_node("%PlayerPanel") as Control
	var rect := panel.get_global_rect()
	var region := Rect2i(Vector2i(rect.position), Vector2i(rect.size))
	region = region.intersection(Rect2i(Vector2i.ZERO, image.get_size()))
	var cropped := image.get_region(region)
	cropped.save_png(_run_directory().path_join(file_name))
	print("SCREENSHOT %s %dx%d" % [file_name, cropped.get_width(), cropped.get_height()])


func _save_full(file_name: String) -> void:
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	image.save_png(_run_directory().path_join(file_name))
	print("SCREENSHOT %s %dx%d" % [file_name, image.get_width(), image.get_height()])


func _run_directory() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--run-directory="):
			return argument.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
