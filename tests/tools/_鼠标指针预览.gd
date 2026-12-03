extends Node
## 抓鼠标指针图例截图：悬停敌方/资源/受损友军等目标时切换的动作光标。

const 光标条目 := [
	["攻击.svg", "攻击", "悬停敌方单位或建筑"],
	["采集.svg", "采集", "村民悬停树木、矿藏、猎物"],
	["建造.svg", "建造", "村民悬停己方地基"],
	["修理.svg", "修理", "村民悬停受损友方目标"],
	["治疗.svg", "治疗", "僧侣悬停受损友军"],
	["守卫.svg", "守卫", "军事单位悬停友军"],
	["招降.svg", "招降", "僧侣招降待命选点"],
	["圣物.svg", "圣物", "拾取/存放圣物待命选点"],
	["贸易.svg", "贸易", "商队悬停市场或码头"],
]
const 背景色 := Color(0.07, 0.09, 0.13, 1.0)


func _ready() -> void:
	call_deferred("_capture")


func _capture() -> void:
	var boot := get_tree().current_scene
	if boot != null and boot != self:
		boot.queue_free()
		await get_tree().process_frame
	get_window().size = Vector2i(1280, 720)
	var root := Control.new()
	root.name = "MouseCursorPreview"
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	get_tree().root.add_child(root)
	get_tree().current_scene = root
	var theme_resource := load("res://presentation/ui_theme.tres") as Theme
	if theme_resource != null:
		root.theme = theme_resource

	var background := ColorRect.new()
	background.color = 背景色
	background.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.add_child(background)

	var title := Label.new()
	title.text = "鼠标指针随交互上下文切换"
	title.add_theme_font_size_override("font_size", 34)
	title.add_theme_color_override("font_color", Color(0.95, 0.97, 1.0))
	title.position = Vector2(64, 48)
	root.add_child(title)

	var subtitle := Label.new()
	subtitle.text = "光标由当前选择与悬停目标共同决定，与右键指令、待命动作判定一致"
	subtitle.add_theme_font_size_override("font_size", 18)
	subtitle.add_theme_color_override("font_color", Color(0.62, 0.7, 0.82))
	subtitle.position = Vector2(66, 96)
	root.add_child(subtitle)

	var grid := GridContainer.new()
	grid.columns = 3
	grid.position = Vector2(64, 150)
	grid.add_theme_constant_override("h_separation", 36)
	grid.add_theme_constant_override("v_separation", 28)
	root.add_child(grid)
	for 条目: Array in 光标条目:
		grid.add_child(_搭建卡片(条目))

	for frame in 20:
		await get_tree().process_frame
	await _save("鼠标指针上下文.png")
	get_tree().quit(0)


func _搭建卡片(条目: Array) -> Control:
	var card := PanelContainer.new()
	card.custom_minimum_size = Vector2(360, 150)
	var 图标 := TextureRect.new()
	图标.texture = load("res://presentation/光标/%s" % 条目[0]) as Texture2D
	图标.custom_minimum_size = Vector2(72, 72)
	图标.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	图标.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	图标.size_flags_vertical = Control.SIZE_SHRINK_CENTER

	var 文本 := VBoxContainer.new()
	文本.add_theme_constant_override("separation", 6)
	var 名称 := Label.new()
	名称.text = str(条目[1])
	名称.add_theme_font_size_override("font_size", 24)
	名称.add_theme_color_override("font_color", Color(0.98, 0.9, 0.62))
	var 说明 := Label.new()
	说明.text = str(条目[2])
	说明.add_theme_font_size_override("font_size", 16)
	说明.add_theme_color_override("font_color", Color(0.72, 0.78, 0.88))
	说明.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	说明.custom_minimum_size = Vector2(240, 0)
	文本.add_child(名称)
	文本.add_child(说明)

	var 行 := HBoxContainer.new()
	行.add_theme_constant_override("separation", 18)
	行.add_child(图标)
	行.add_child(文本)
	card.add_child(行)
	return card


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
