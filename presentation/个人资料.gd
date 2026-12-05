class_name 个人资料
extends CanvasLayer
## 个人资料页：展示玩家名、总场次/胜场/胜率、分文明统计与最近对局，
## 玩家名可编辑并持久化；数据全部来自自动加载的「玩家档案」。
## 界面按选项页的做法在代码里搭建，场景文件只挂本脚本。

signal 已关闭

var _档案: 玩家档案
var _名称输入: LineEdit
var _状态: Label
var _总览: Label
var _文明列表: VBoxContainer
var _最近列表: VBoxContainer


func _ready() -> void:
	hide()
	构建()


func 打开() -> void:
	_档案 = get_node_or_null("/root/Profile") as 玩家档案
	if _档案 == null:
		_档案 = 玩家档案.new()
		_档案.加载()
	刷新()
	show()


func 构建() -> void:
	var 遮罩 := ColorRect.new()
	遮罩.color = Color(0, 0, 0, 0.72)
	遮罩.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(遮罩)

	var 外框 := PanelContainer.new()
	外框.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	外框.offset_left = 80
	外框.offset_top = 50
	外框.offset_right = -80
	外框.offset_bottom = -50
	var 外框样式 := StyleBoxFlat.new()
	外框样式.bg_color = Color(0.1, 0.12, 0.16, 0.98)
	外框样式.border_color = Color(0.35, 0.4, 0.48, 0.9)
	外框样式.set_border_width_all(2)
	外框样式.set_corner_radius_all(10)
	外框.add_theme_stylebox_override("panel", 外框样式)
	add_child(外框)

	var 边距 := MarginContainer.new()
	边距.add_theme_constant_override("margin_left", 24)
	边距.add_theme_constant_override("margin_right", 24)
	边距.add_theme_constant_override("margin_top", 20)
	边距.add_theme_constant_override("margin_bottom", 20)
	外框.add_child(边距)

	var 内容 := VBoxContainer.new()
	内容.add_theme_constant_override("separation", 12)
	边距.add_child(内容)

	var 顶栏 := HBoxContainer.new()
	内容.add_child(顶栏)
	var 标题 := Label.new()
	标题.text = "个人资料"
	标题.add_theme_font_size_override("font_size", 26)
	标题.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	顶栏.add_child(标题)
	var 关闭按钮 := Button.new()
	关闭按钮.text = "返回主菜单"
	关闭按钮.custom_minimum_size = Vector2(120, 36)
	关闭按钮.pressed.connect(_关闭)
	顶栏.add_child(关闭按钮)

	var 名称行 := HBoxContainer.new()
	名称行.add_theme_constant_override("separation", 10)
	内容.add_child(名称行)
	var 名称标签 := Label.new()
	名称标签.text = "玩家名"
	名称标签.custom_minimum_size = Vector2(70, 0)
	名称行.add_child(名称标签)
	_名称输入 = LineEdit.new()
	_名称输入.custom_minimum_size = Vector2(240, 34)
	名称行.add_child(_名称输入)
	var 保存按钮 := Button.new()
	保存按钮.text = "保存名称"
	保存按钮.custom_minimum_size = Vector2(110, 34)
	保存按钮.pressed.connect(_on_保存名称)
	名称行.add_child(保存按钮)
	_状态 = Label.new()
	_状态.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_状态.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	名称行.add_child(_状态)

	_总览 = Label.new()
	_总览.add_theme_font_size_override("font_size", 18)
	内容.add_child(_总览)

	var 滚动 := ScrollContainer.new()
	滚动.size_flags_vertical = Control.SIZE_EXPAND_FILL
	滚动.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	内容.add_child(滚动)

	var 滚动列 := VBoxContainer.new()
	滚动列.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	滚动列.add_theme_constant_override("separation", 10)
	滚动.add_child(滚动列)

	滚动列.add_child(_小节标题("分文明统计"))
	_文明列表 = VBoxContainer.new()
	_文明列表.add_theme_constant_override("separation", 4)
	滚动列.add_child(_文明列表)

	滚动列.add_child(_小节标题("最近对局"))
	_最近列表 = VBoxContainer.new()
	_最近列表.add_theme_constant_override("separation", 4)
	滚动列.add_child(_最近列表)


func _小节标题(文字: String) -> Label:
	var 标签 := Label.new()
	标签.text = 文字
	标签.add_theme_font_size_override("font_size", 16)
	标签.add_theme_color_override("font_color", Color(0.85, 0.75, 0.45))
	return 标签


func 刷新() -> void:
	if _档案 == null:
		return
	_名称输入.text = _档案.玩家名()
	_状态.text = ""
	_总览.text = "总场次 %d　胜场 %d　负场 %d　胜率 %d%%" % [
		_档案.总场次(), _档案.总胜场(), _档案.总场次() - _档案.总胜场(),
		roundi(_档案.胜率() * 100.0),
	]
	填充文明统计()
	填充最近对局()


func 填充文明统计() -> void:
	for 子节点 in _文明列表.get_children():
		_文明列表.remove_child(子节点)
		子节点.queue_free()
	var 统计 := _档案.文明统计()
	if 统计.is_empty():
		_文明列表.add_child(_行文本("还没有对局记录，先打一局吧。", true))
		return
	for 条目: Dictionary in 统计:
		_文明列表.add_child(_行文本("%s　场次 %d　胜场 %d　胜率 %d%%" % [
			str(条目["文明"]), int(条目["场次"]), int(条目["胜场"]),
			roundi(float(条目["胜率"]) * 100.0),
		], false))


func 填充最近对局() -> void:
	for 子节点 in _最近列表.get_children():
		_最近列表.remove_child(子节点)
		子节点.queue_free()
	var 记录 := _档案.最近对局()
	if 记录.is_empty():
		_最近列表.add_child(_行文本("暂无最近对局。", true))
		return
	for 下标 in range(记录.size() - 1, -1, -1):
		var 条目: Dictionary = 记录[下标]
		var 结果 := "胜利" if bool(条目.get("胜利", false)) else "失败"
		var 难度 := str(条目.get("难度", "无"))
		_最近列表.add_child(_行文本("%s　%s　时长 %s　对手难度 %s" % [
			str(条目.get("文明", "通用")), 结果,
			_时长文本(int(条目.get("时长秒", 0))), 难度,
		], false))


func _行文本(文字: String, 次要: bool) -> Label:
	var 标签 := Label.new()
	标签.text = 文字
	if 次要:
		标签.add_theme_color_override("font_color", Color(0.6, 0.64, 0.7))
	return 标签


func _时长文本(秒: int) -> String:
	var 规范 := maxi(0, 秒)
	return "%d:%02d" % [规范 / 60, 规范 % 60]


func _on_保存名称() -> void:
	if _档案 == null:
		return
	_档案.设置玩家名(_名称输入.text)
	_状态.text = "名称已保存"
	刷新()
	_状态.text = "名称已保存"


func _关闭() -> void:
	hide()
	已关闭.emit()
