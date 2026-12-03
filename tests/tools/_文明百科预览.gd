extends Node
## 抓历史 / 文明百科界面截图：学习页入口与各文明条目。

const WARMUP_FRAMES := 40
const SETTLE_FRAMES := 10


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	var menu := get_tree().current_scene
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	menu.call("_on_learn_pressed")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("learn_menu_entry.png")
	menu.call("_on_civilopedia_pressed")
	var civilopedia: Variant = menu.get_node("Civilopedia")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save("civilopedia_generic.png")
	var select: OptionButton = civilopedia.get_node("Frame/Margin/Content/TopBar/CivSelect")
	select.select(select.item_count - 1)
	select.item_selected.emit(select.item_count - 1)
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("civilopedia_longbow.png")
	for civ in range(2, select.item_count):
		select.select(civ)
		select.item_selected.emit(civ)
		for frame in SETTLE_FRAMES:
			await get_tree().process_frame
		await _save("civilopedia_civ%d.png" % civ)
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
