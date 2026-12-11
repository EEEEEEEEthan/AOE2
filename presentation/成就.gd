class_name 成就界面
extends Control
## 成就界面：按「通用 / 文明 / 战役」分类分页展示全部成就的完成状态与进度，
## 顶部给出总完成度。数据全部来自「成就」单例，本界面只做展示，不写状态。

signal closed

var _完成度标签: Label
var _页签: TabContainer
var _卡片名称列表: Array = []


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_build_ui()
	var 设置 := _设置存储()
	if 设置 != null:
		设置.locale_changed.connect(_on_locale_changed)


func _store() -> 成就存储:
	return get_node_or_null("/root/Achievements") as 成就存储


func _设置存储() -> SettingsStore:
	return get_node_or_null("/root/Settings") as SettingsStore


func _绑定文本(控件: Control, 键: String) -> void:
	var 设置 := _设置存储()
	if 设置 != null:
		设置.bind_text(控件, 键)


func _build_ui() -> void:
	var dim := ColorRect.new()
	dim.name = "Dim"
	dim.color = Color(0, 0, 0, 0.72)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(dim)

	var center := CenterContainer.new()
	center.name = "Center"
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(center)

	var panel := PanelContainer.new()
	panel.name = "Panel"
	panel.custom_minimum_size = Vector2(880, 620)
	var panel_style := StyleBoxFlat.new()
	panel_style.bg_color = Color(0.1, 0.12, 0.16, 1.0)
	panel_style.set_corner_radius_all(8)
	panel.add_theme_stylebox_override("panel", panel_style)
	center.add_child(panel)

	var margin := MarginContainer.new()
	margin.name = "Margin"
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 20)
	panel.add_child(margin)

	var content := VBoxContainer.new()
	content.name = "Content"
	content.add_theme_constant_override("separation", 12)
	margin.add_child(content)

	var title := Label.new()
	title.name = "Title"
	title.add_theme_font_size_override("font_size", 24)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	content.add_child(title)
	_绑定文本(title, "成就")

	_完成度标签 = Label.new()
	_完成度标签.name = "SummaryLabel"
	_完成度标签.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_完成度标签.add_theme_color_override("font_color", Color(0.85, 0.82, 0.6))
	content.add_child(_完成度标签)

	_页签 = TabContainer.new()
	_页签.name = "TabContainer"
	_页签.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_页签.custom_minimum_size = Vector2(0, 460)
	content.add_child(_页签)
	for 分类: String in 成就存储.分类顺序:
		_页签.add_child(_build_category_tab(分类))
		_页签.set_tab_title(_页签.get_tab_count() - 1, 分类)
	var 设置 := _设置存储()
	if 设置 != null:
		设置.bind_tab_titles(_页签, 成就存储.分类顺序)

	var button_row := HBoxContainer.new()
	button_row.name = "ButtonRow"
	button_row.alignment = BoxContainer.ALIGNMENT_END
	content.add_child(button_row)
	var back := Button.new()
	back.name = "BackButton"
	back.custom_minimum_size = Vector2(120, 36)
	back.pressed.connect(_关闭)
	button_row.add_child(back)
	_绑定文本(back, "返回")

	_刷新()


func _build_category_tab(分类: String) -> Control:
	var body := MarginContainer.new()
	body.name = "%sTab" % 分类
	for side in ["left", "top", "right", "bottom"]:
		body.add_theme_constant_override("margin_" + side, 12)
	var scroll := ScrollContainer.new()
	scroll.name = "Scroll"
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	body.add_child(scroll)
	var column := VBoxContainer.new()
	column.name = "Column"
	column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	column.add_theme_constant_override("separation", 8)
	scroll.add_child(column)
	var store := _store()
	if store == null:
		return body
	for 成就: Dictionary in store.分类成就(分类):
		column.add_child(_build_card(成就))
	return body


func _build_card(成就: Dictionary) -> Control:
	var card := PanelContainer.new()
	card.name = "Card_%s" % str(成就["id"])
	card.custom_minimum_size = Vector2(0, 72)
	var 已完成 := bool(成就["已完成"])
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.14, 0.2, 0.16, 1.0) if 已完成 else Color(0.14, 0.15, 0.19, 1.0)
	style.border_color = Color(0.4, 0.75, 0.45, 0.9) if 已完成 else Color(0.3, 0.33, 0.4, 0.9)
	style.set_border_width_all(2)
	style.set_corner_radius_all(6)
	card.add_theme_stylebox_override("panel", style)

	var margin := MarginContainer.new()
	margin.name = "Margin"
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 10)
	card.add_child(margin)

	var row := HBoxContainer.new()
	row.name = "Row"
	row.add_theme_constant_override("separation", 12)
	margin.add_child(row)

	var info := VBoxContainer.new()
	info.name = "Info"
	info.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(info)

	var 名称 := Label.new()
	名称.name = "NameLabel"
	名称.text = _卡片名称文本(str(成就["名称"]), 已完成)
	名称.add_theme_font_size_override("font_size", 18)
	名称.add_theme_color_override("font_color", Color(0.6, 0.95, 0.65) if 已完成 else Color(0.9, 0.9, 0.92))
	info.add_child(名称)
	_卡片名称列表.append({"标签": 名称, "名称": str(成就["名称"]), "已完成": 已完成})

	var 描述 := Label.new()
	描述.name = "DescriptionLabel"
	描述.text = str(成就["描述"])
	描述.add_theme_color_override("font_color", Color(0.72, 0.75, 0.8))
	info.add_child(描述)

	var bar := ProgressBar.new()
	bar.name = "ProgressBar"
	bar.custom_minimum_size = Vector2(240, 20)
	bar.min_value = 0
	bar.max_value = int(成就["目标"])
	bar.value = int(成就["进度"])
	bar.show_percentage = false
	bar.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(bar)

	var 进度 := Label.new()
	进度.name = "ProgressLabel"
	进度.custom_minimum_size = Vector2(96, 0)
	进度.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	进度.text = "%d / %d" % [int(成就["进度"]), int(成就["目标"])]
	row.add_child(进度)
	return card


func _卡片名称文本(名称: String, 已完成: bool) -> String:
	return 名称 + (tr("成就已完成后缀") if 已完成 else "")


func _刷新() -> void:
	var store := _store()
	if store == null:
		_完成度标签.text = tr("成就数据不可用")
		return
	_完成度标签.text = tr("总完成度：%d%%（%d / %d）") % [
		store.完成度百分比(), store.已完成数量(), store.总数量(),
	]


func _on_locale_changed(_locale_code: String) -> void:
	for 条目: Dictionary in _卡片名称列表:
		(条目["标签"] as Label).text = _卡片名称文本(str(条目["名称"]), bool(条目["已完成"]))
	_刷新()


func _关闭() -> void:
	closed.emit()
	queue_free()
