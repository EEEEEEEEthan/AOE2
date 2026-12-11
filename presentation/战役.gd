extends Control
## 战役选择界面：单一章节 + 任务列表，任务按顺序解锁；点已解锁任务套用预设进入对局。

const MAIN_MENU_SCENE := "res://presentation/main_menu.tscn"
const LOADING_SCENE := "res://presentation/loading.tscn"

var _档案: 玩家档案
var _数据 := 战役数据.new()


func _ready() -> void:
	_档案 = get_node_or_null("/root/Profile") as 玩家档案
	if _档案 == null:
		_档案 = 玩家档案.new()
		_档案.加载()
	_绑定静态文本()
	_刷新章节文本()
	_填充任务()
	var 设置 := get_node_or_null("/root/Settings") as SettingsStore
	if 设置 != null:
		设置.locale_changed.connect(_当语言变更)


## 标题与返回按钮为 tscn 静态控件，交给 Settings 统一重取，切语言即时生效。
func _绑定静态文本() -> void:
	var 设置 := get_node_or_null("/root/Settings") as SettingsStore
	if 设置 == null:
		return
	设置.bind_text($Margin/Content/Title, "战役")
	设置.bind_text($Margin/Content/BackButton, "返回主菜单")


func _刷新章节文本() -> void:
	$Margin/Content/ChapterTitle.text = tr(战役数据.章节名称)
	$Margin/Content/ChapterIntro.text = tr(战役数据.章节简介)


## 章节、任务行均为 tr() 取值，切语言时整体刷新一次即可。
func _当语言变更(_语言代码: String) -> void:
	_刷新章节文本()
	_填充任务()


## 按「上一关是否已完成」决定本关是否解锁：首关默认解锁。
func _填充任务() -> void:
	for 子节点 in $Margin/Content/Scroll/任务列表.get_children():
		$Margin/Content/Scroll/任务列表.remove_child(子节点)
		子节点.queue_free()
	var 定义 := _数据.任务定义()
	for 索引 in 定义.size():
		var 任务: Dictionary = 定义[索引]
		var 已完成 := _档案.战役已完成(str(任务["id"]))
		var 已解锁 := 索引 == 0 or _档案.战役已完成(str(定义[索引 - 1]["id"]))
		$Margin/Content/Scroll/任务列表.add_child(_构建任务行(任务, 已解锁, 已完成))


func _构建任务行(任务: Dictionary, 已解锁: bool, 已完成: bool) -> Control:
	var 行 := PanelContainer.new()
	var 样式 := StyleBoxFlat.new()
	样式.bg_color = Color(0.12, 0.15, 0.2, 0.95)
	样式.border_color = Color(0.35, 0.4, 0.48, 0.9 if 已解锁 else 0.4)
	样式.set_border_width_all(1)
	样式.set_corner_radius_all(8)
	样式.content_margin_left = 18
	样式.content_margin_right = 18
	样式.content_margin_top = 12
	样式.content_margin_bottom = 12
	行.add_theme_stylebox_override("panel", 样式)

	var 横排 := HBoxContainer.new()
	横排.add_theme_constant_override("separation", 16)
	行.add_child(横排)

	var 文本列 := VBoxContainer.new()
	文本列.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	文本列.add_theme_constant_override("separation", 4)
	横排.add_child(文本列)

	var 名称 := Label.new()
	名称.text = tr(str(任务["名称"]))
	名称.add_theme_font_size_override("font_size", 20)
	文本列.add_child(名称)

	var 简介 := Label.new()
	简介.text = tr(str(任务["简介"]))
	简介.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	文本列.add_child(简介)
	if 已解锁:
		简介.add_theme_color_override("font_color", Color(0.68, 0.72, 0.78))
	else:
		名称.add_theme_color_override("font_color", Color(0.5, 0.52, 0.56))
		简介.add_theme_color_override("font_color", Color(0.42, 0.45, 0.5))

	var 状态 := Label.new()
	状态.custom_minimum_size = Vector2(96, 0)
	状态.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	状态.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	if 已完成:
		状态.text = tr("已完成")
		状态.add_theme_color_override("font_color", Color(0.55, 0.85, 0.55))
	elif 已解锁:
		状态.text = tr("可挑战")
		状态.add_theme_color_override("font_color", Color(0.9, 0.8, 0.45))
	else:
		状态.text = tr("已锁定")
		状态.add_theme_color_override("font_color", Color(0.5, 0.52, 0.56))
	横排.add_child(状态)

	var 按钮 := Button.new()
	按钮.custom_minimum_size = Vector2(120, 44)
	按钮.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	按钮.text = tr("再次挑战") if 已完成 else tr("开始")
	按钮.disabled = not 已解锁
	if 已解锁:
		按钮.pressed.connect(_进入任务.bind(任务))
	横排.add_child(按钮)
	return 行


## 套用任务预设后进入加载场景；任务 id 写入对局配置，供结算时回写战役进度。
func _进入任务(任务: Dictionary) -> void:
	MatchSetup.reset_config()
	var 配置: Dictionary = 任务.get("配置", {})
	for 键 in 配置:
		MatchSetup.config[键] = 配置[键]
	MatchSetup.config["civ_ids"] = _转整数数组(配置.get("civ_ids", []))
	MatchSetup.config["player_teams"] = _转整数数组(配置.get("player_teams", []))
	MatchSetup.config["campaign_mission"] = str(任务["id"])
	get_tree().change_scene_to_file(LOADING_SCENE)


func _转整数数组(值: Variant) -> PackedInt32Array:
	var 结果 := PackedInt32Array()
	if 值 is Array or 值 is PackedInt32Array:
		for 项 in 值:
			结果.append(int(项))
	return 结果


func _on_back_pressed() -> void:
	get_tree().change_scene_to_file(MAIN_MENU_SCENE)
