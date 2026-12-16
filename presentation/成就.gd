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
	_构建界面()
	var 设置 := _设置存储()
	if 设置 != null:
		设置.locale_changed.connect(_当语言变更)


func _成就存储() -> 成就存储:
	return get_node_or_null("/root/Achievements") as 成就存储


func _设置存储() -> SettingsStore:
	return get_node_or_null("/root/Settings") as SettingsStore


func _绑定文本(控件: Control, 键: String) -> void:
	var 设置 := _设置存储()
	if 设置 != null:
		设置.bind_text(控件, 键)


func _构建界面() -> void:
	var 遮罩 := ColorRect.new()
	遮罩.name = "遮罩"
	遮罩.color = Color(0, 0, 0, 0.72)
	遮罩.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(遮罩)

	var 居中 := CenterContainer.new()
	居中.name = "居中"
	居中.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(居中)

	var 面板 := PanelContainer.new()
	面板.name = "面板"
	面板.custom_minimum_size = Vector2(880, 620)
	var 面板样式 := StyleBoxFlat.new()
	面板样式.bg_color = Color(0.1, 0.12, 0.16, 1.0)
	面板样式.set_corner_radius_all(8)
	面板.add_theme_stylebox_override("panel", 面板样式)
	居中.add_child(面板)

	var 边距 := MarginContainer.new()
	边距.name = "边距"
	for side in ["left", "top", "right", "bottom"]:
		边距.add_theme_constant_override("margin_" + side, 20)
	面板.add_child(边距)

	var 内容 := VBoxContainer.new()
	内容.name = "内容"
	内容.add_theme_constant_override("separation", 12)
	边距.add_child(内容)

	var 标题 := Label.new()
	标题.name = "标题"
	标题.add_theme_font_size_override("font_size", 24)
	标题.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	内容.add_child(标题)
	_绑定文本(标题, "成就")

	_完成度标签 = Label.new()
	_完成度标签.name = "完成度标签"
	_完成度标签.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_完成度标签.add_theme_color_override("font_color", Color(0.85, 0.82, 0.6))
	内容.add_child(_完成度标签)

	_页签 = TabContainer.new()
	_页签.name = "页签"
	_页签.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_页签.custom_minimum_size = Vector2(0, 460)
	内容.add_child(_页签)
	for 分类: String in 成就存储.分类顺序:
		_页签.add_child(_构建分类页(分类))
		_页签.set_tab_title(_页签.get_tab_count() - 1, 分类)
	var 设置 := _设置存储()
	if 设置 != null:
		设置.bind_tab_titles(_页签, 成就存储.分类顺序)

	var 按钮行 := HBoxContainer.new()
	按钮行.name = "按钮行"
	按钮行.alignment = BoxContainer.ALIGNMENT_END
	内容.add_child(按钮行)
	var 返回按钮 := Button.new()
	返回按钮.name = "返回按钮"
	返回按钮.custom_minimum_size = Vector2(120, 36)
	返回按钮.pressed.connect(_关闭)
	按钮行.add_child(返回按钮)
	_绑定文本(返回按钮, "返回")

	_刷新()


func _构建分类页(分类: String) -> Control:
	var 页体 := MarginContainer.new()
	页体.name = "%s页" % 分类
	for side in ["left", "top", "right", "bottom"]:
		页体.add_theme_constant_override("margin_" + side, 12)
	var 滚动 := ScrollContainer.new()
	滚动.name = "滚动"
	滚动.size_flags_vertical = Control.SIZE_EXPAND_FILL
	滚动.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	页体.add_child(滚动)
	var 列 := VBoxContainer.new()
	列.name = "列"
	列.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	列.add_theme_constant_override("separation", 8)
	滚动.add_child(列)
	var 成就数据 := _成就存储()
	if 成就数据 == null:
		return 页体
	for 成就: Dictionary in 成就数据.分类成就(分类):
		列.add_child(_构建成就卡(成就))
	return 页体


func _构建成就卡(成就: Dictionary) -> Control:
	var 卡片 := PanelContainer.new()
	卡片.name = "成就卡_%s" % str(成就["id"])
	卡片.custom_minimum_size = Vector2(0, 72)
	var 已完成 := bool(成就["已完成"])
	var 卡片样式 := StyleBoxFlat.new()
	卡片样式.bg_color = Color(0.14, 0.2, 0.16, 1.0) if 已完成 else Color(0.14, 0.15, 0.19, 1.0)
	卡片样式.border_color = Color(0.4, 0.75, 0.45, 0.9) if 已完成 else Color(0.3, 0.33, 0.4, 0.9)
	卡片样式.set_border_width_all(2)
	卡片样式.set_corner_radius_all(6)
	卡片.add_theme_stylebox_override("panel", 卡片样式)

	var 边距 := MarginContainer.new()
	边距.name = "边距"
	for side in ["left", "top", "right", "bottom"]:
		边距.add_theme_constant_override("margin_" + side, 10)
	卡片.add_child(边距)

	var 行 := HBoxContainer.new()
	行.name = "行"
	行.add_theme_constant_override("separation", 12)
	边距.add_child(行)

	var 信息 := VBoxContainer.new()
	信息.name = "信息"
	信息.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	行.add_child(信息)

	var 名称 := Label.new()
	名称.name = "名称标签"
	名称.text = _卡片名称文本(str(成就["名称"]), 已完成)
	名称.add_theme_font_size_override("font_size", 18)
	名称.add_theme_color_override("font_color", Color(0.6, 0.95, 0.65) if 已完成 else Color(0.9, 0.9, 0.92))
	信息.add_child(名称)
	_卡片名称列表.append({"标签": 名称, "名称": str(成就["名称"]), "已完成": 已完成})

	var 描述 := Label.new()
	描述.name = "描述标签"
	描述.text = tr(str(成就["描述"]))
	描述.add_theme_color_override("font_color", Color(0.72, 0.75, 0.8))
	信息.add_child(描述)

	var 进度条 := ProgressBar.new()
	进度条.name = "进度条"
	进度条.custom_minimum_size = Vector2(240, 20)
	进度条.min_value = 0
	进度条.max_value = int(成就["目标"])
	进度条.value = int(成就["进度"])
	进度条.show_percentage = false
	进度条.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	行.add_child(进度条)

	var 进度值 := Label.new()
	进度值.name = "进度值"
	进度值.custom_minimum_size = Vector2(96, 0)
	进度值.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	进度值.text = "%d / %d" % [int(成就["进度"]), int(成就["目标"])]
	行.add_child(进度值)
	return 卡片


func _卡片名称文本(名称键: String, 已完成: bool) -> String:
	return tr(名称键) + (tr("成就已完成后缀") if 已完成 else "")


func _刷新() -> void:
	var 成就数据 := _成就存储()
	if 成就数据 == null:
		_完成度标签.text = tr("成就数据不可用")
		return
	_完成度标签.text = tr("总完成度：%d%%（%d / %d）") % [
		成就数据.完成度百分比(), 成就数据.已完成数量(), 成就数据.总数量(),
	]


func _当语言变更(_语言代码: String) -> void:
	for 条目: Dictionary in _卡片名称列表:
		(条目["标签"] as Label).text = _卡片名称文本(str(条目["名称"]), bool(条目["已完成"]))
	_刷新()


func _关闭() -> void:
	closed.emit()
	queue_free()
