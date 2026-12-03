extends Node
## 抓科技树界面截图：通用文明、不列颠禁用鳞甲，以及滚动到城堡/帝王时代查看依赖连线。

const WARMUP_FRAMES := 40
const SETTLE_FRAMES := 10


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	var scene := get_tree().current_scene
	var bridge: Variant = scene.get("bridge")
	while bridge == null and waited < 240:
		await get_tree().process_frame
		bridge = scene.get("bridge")
		waited += 1
	var tree: Variant = scene.get_node("科技树")
	scene.call("_on_tech_tree_pressed")
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _save("科技树_通用.png")

	var select: OptionButton = tree.get_node("外框/边距/内容/顶栏/CivSelect")
	select.select(1)
	select.item_selected.emit(1)
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	_滚动到卡片(tree, "鳞甲")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("科技树_不列颠.png")

	select.select(0)
	select.item_selected.emit(0)
	tree.call("_on_zoom_out_pressed")
	tree.call("_on_zoom_out_pressed")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	var scroll: ScrollContainer = tree.get_node("外框/边距/内容/滚动")
	scroll.scroll_vertical = 1150
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("科技树_连线.png")
	get_tree().quit(0)


func _滚动到卡片(tree: Variant, 名称: String) -> void:
	var canvas: Control = tree.get_node("外框/边距/内容/滚动/画布")
	var scroll: ScrollContainer = tree.get_node("外框/边距/内容/滚动")
	for child in canvas.get_children():
		if child is 科技卡:
			var label := child.get_node_or_null("边距/信息/名称") as Label
			if label != null and label.text == 名称:
				scroll.scroll_vertical = int(maxf(0.0, child.position.y * canvas.scale.y - 120.0))
				return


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
