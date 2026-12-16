extends RefCounted
## 通知与聊天面板：临时通知、可点击的事件通知流、聊天记录、单位悬停提示、暂停菜单与聊天操作。

const TOOLTIP_OFFSET := Vector2(16.0, 16.0)
const TOOLTIP_MARGIN := 8.0
const WAR_CRIES := ["为了帝国！", "冲啊！", "集合队伍！", "看我的！", "敌人来了！"]
const 显示上限 := 8
const 分类名称 := ["军事", "经济", "外交", "聊天"]
const 聊天常驻秒数 := 6.0
const 聊天常驻上限 := 8
## 屏上临时聊天按频道着色：0 全体、1 队伍，其余（系统/未知）用灰色。
const 聊天频道颜色 := {
	0: Color("f5f5f5"),
	1: Color("5dade2"),
}

var _hud
var _notice_serial = 0
var _war_cry_index = 0
var _日志: 事件日志
var _筛选分类 := -1
var _筛选按钮: Array = []


func _init(hud) -> void:
	_hud = hud


func 初始化() -> void:
	(_hud.get_node("%WarCryButton") as Button).pressed.connect(_on_war_cry_pressed)
	(_hud.get_node("%SignalButton") as Button).pressed.connect(_on_signal_pressed)
	_日志 = 事件日志.new()
	_创建筛选栏()
	本地化改变("")


func 本地化改变(_locale_code: String) -> void:
	(_hud.get_node("%ChatInput") as LineEdit).placeholder_text = tr("输入消息…")
	for 条目 in _筛选按钮:
		条目["button"].text = tr(str(条目["键"]))


func 设置通知(text: String) -> void:
	(_hud.get_node("%NoticeLabel") as Label).text = text
	_notice_serial += 1
	var serial = _notice_serial
	await _hud.get_tree().create_timer(2.5).timeout
	if serial == _notice_serial:
		(_hud.get_node("%NoticeLabel") as Label).text = ""


## 兼容旧入口：默认归类为经济通知。
func 推送通知(text: String) -> void:
	推送事件(text, 事件日志.分类.经济)


## 追加一条事件进通知流。带世界坐标的条目可点击跳转；同类键相同且间隔够近会合并。
func 推送事件(text: String, 分类编号: int = 事件日志.分类.经济, 位置: Vector2 = Vector2(-1.0, -1.0), 同类键: String = "") -> void:
	_日志.追加(text, 分类编号, 位置, 同类键)
	_重绘通知流()


func 推送聊天(text: String, 频道: int = -1) -> void:
	var log = _hud.get_node("%ChatLog") as RichTextLabel
	log.add_text("%s\n" % text)
	log.scroll_to_line(maxi(0, log.get_line_count() - 1))
	推送事件(text, 事件日志.分类.聊天)
	_追加常驻聊天(text, 频道)


## 屏上常驻带：新聊天以半透明文字显示在画面左下角，数秒后自动消失，不强制弹面板。
func _追加常驻聊天(text: String, 频道: int) -> void:
	var 容器 = _hud.get_node_or_null("%ChatMessages") as Control
	if 容器 == null:
		return
	var 标签 := Label.new()
	标签.text = text
	标签.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	标签.add_theme_font_size_override("font_size", 14)
	标签.add_theme_color_override("font_color", 聊天频道颜色.get(频道, Color("bdc3c7")))
	标签.add_theme_color_override("font_outline_color", Color(0.0, 0.0, 0.0, 0.9))
	标签.add_theme_constant_override("outline_size", 4)
	容器.add_child(标签)
	while 容器.get_child_count() > 聊天常驻上限:
		var 最旧 = 容器.get_child(0)
		容器.remove_child(最旧)
		最旧.queue_free()
	_定时清除常驻聊天(容器, 标签)


func _定时清除常驻聊天(容器: Control, 标签: Label) -> void:
	await _hud.get_tree().create_timer(聊天常驻秒数).timeout
	if is_instance_valid(标签) and 标签.get_parent() == 容器:
		标签.queue_free()


## 切换通知流分类筛选，-1 表示全部。
func 筛选(分类编号: int) -> void:
	_切换筛选(分类编号)


func 记录() -> Array:
	return _日志.记录()


func 定位事件() -> Array:
	return _日志.定位事件()


func _创建筛选栏() -> void:
	var 栏 := HBoxContainer.new()
	栏.name = "NoticeFilter"
	栏.anchor_left = 1.0
	栏.anchor_right = 1.0
	栏.offset_left = -360.0
	栏.offset_right = -16.0
	栏.offset_top = 84.0
	栏.offset_bottom = 116.0
	栏.alignment = BoxContainer.ALIGNMENT_END
	栏.add_theme_constant_override("separation", 4)
	_hud.add_child(栏)
	_添加筛选按钮(栏, "全部", -1)
	for 序号 in 分类名称.size():
		_添加筛选按钮(栏, 分类名称[序号], 序号)


func _添加筛选按钮(栏: HBoxContainer, 文本: String, 分类编号: int) -> void:
	var 按钮 := Button.new()
	按钮.text = tr(文本)
	按钮.toggle_mode = true
	按钮.button_pressed = 分类编号 == _筛选分类
	按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	按钮.add_theme_font_size_override("font_size", 11)
	按钮.pressed.connect(_切换筛选.bind(分类编号))
	栏.add_child(按钮)
	_筛选按钮.append({"button": 按钮, "分类": 分类编号, "键": 文本})


func _切换筛选(分类编号: int) -> void:
	_筛选分类 = 分类编号
	for 条目 in _筛选按钮:
		条目["button"].button_pressed = int(条目["分类"]) == 分类编号
	_重绘通知流()


func _重绘通知流() -> void:
	var feed = _hud.get_node("%NoticeFeed") as Control
	for child in feed.get_children():
		feed.remove_child(child)
		child.queue_free()
	var 列表: Array = _日志.筛选(_筛选分类)
	var 起点 := maxi(0, 列表.size() - 显示上限)
	for 序号 in range(起点, 列表.size()):
		_添加条目(feed, 列表[序号])
	if feed.get_child_count() == 0:
		var 空 := Label.new()
		空.text = tr("暂无通知")
		空.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		feed.add_child(空)


func _添加条目(feed: Control, 事件: Dictionary) -> void:
	var 按钮 := Button.new()
	按钮.flat = true
	按钮.alignment = HORIZONTAL_ALIGNMENT_RIGHT
	按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	按钮.add_theme_font_size_override("font_size", 13)
	按钮.add_theme_color_override("font_color", _分类颜色(int(事件["分类"])))
	var 文本 := str(事件["文本"])
	var 合并数 := int(事件["合并数"])
	if 合并数 > 1:
		文本 = "%s（×%d）" % [文本, 合并数]
	按钮.text = 文本
	按钮.set_meta("分类", int(事件["分类"]))
	按钮.set_meta("事件id", int(事件["id"]))
	按钮.set_meta("有位置", bool(事件["有位置"]))
	if bool(事件["有位置"]):
		var 位置 := Vector2(float(事件["x"]), float(事件["y"]))
		按钮.set_meta("位置", 位置)
		按钮.tooltip_text = tr("点击定位到事件地点")
		按钮.pressed.connect(func() -> void: _hud.notice_jump_requested.emit(位置))
	feed.add_child(按钮)


func _分类颜色(分类编号: int) -> Color:
	match 分类编号:
		事件日志.分类.军事:
			return Color("e74c3c")
		事件日志.分类.经济:
			return Color("f2c14e")
		事件日志.分类.外交:
			return Color("5dade2")
		事件日志.分类.聊天:
			return Color("bdc3c7")
	return Color.WHITE


func 显示单位提示(entry: Dictionary, screen_position: Vector2) -> void:
	(_hud.get_node("%TooltipTitle") as Label).text = str(entry["name"])
	(_hud.get_node("%TooltipBody") as Label).text = _hud._选择面板.构建提示(entry)
	var panel = _hud.get_node("%TooltipPanel") as Control
	panel.show()
	var panel_size: Vector2 = panel.get_combined_minimum_size()
	var viewport_size = _hud.get_viewport().get_visible_rect().size
	var target = screen_position + TOOLTIP_OFFSET
	target.x = clampf(target.x, 0.0, viewport_size.x - panel_size.x - TOOLTIP_MARGIN)
	target.y = clampf(target.y, 0.0, viewport_size.y - panel_size.y - TOOLTIP_MARGIN)
	panel.position = target


func 隐藏单位提示() -> void:
	(_hud.get_node("%TooltipPanel") as Control).hide()


func 打开暂停菜单() -> void:
	(_hud.get_node("%PauseMenu") as Control).open()


func 关闭暂停菜单() -> void:
	(_hud.get_node("%PauseMenu") as Control).close()


func 聊天提交(text: String) -> void:
	var trimmed = text.strip_edges()
	if trimmed.is_empty():
		关闭聊天()
		return
	var channel = _hud.get_node("%ChatChannelOption") as OptionButton
	_hud.chat_submitted.emit(channel.get_selected_id(), trimmed)
	(_hud.get_node("%ChatInput") as LineEdit).text = ""
	关闭聊天()


func 发送聊天() -> void:
	聊天提交((_hud.get_node("%ChatInput") as LineEdit).text)


func 聊天面板打开() -> bool:
	return (_hud.get_node("%ChatPanel") as Control).visible


## 打开聊天：显示面板、让出选择面板并聚焦输入框，键盘可直接开始打字。
func 打开聊天() -> void:
	var chat: PanelContainer = _hud.get_node("%ChatPanel")
	chat.visible = true
	(_hud.get_node("%SelectionPanel") as PanelContainer).visible = false
	(_hud.get_node("%ChatInput") as LineEdit).grab_focus()


## 关闭聊天：收起面板、恢复选择面板并交还键盘焦点给游戏。
func 关闭聊天() -> void:
	var chat: PanelContainer = _hud.get_node("%ChatPanel")
	chat.visible = false
	(_hud.get_node("%SelectionPanel") as PanelContainer).visible = true
	(_hud.get_node("%ChatInput") as LineEdit).release_focus()


func 切换聊天面板() -> void:
	if 聊天面板打开():
		关闭聊天()
	else:
		打开聊天()


func _on_war_cry_pressed() -> void:
	var cry: String = tr(WAR_CRIES[_war_cry_index % WAR_CRIES.size()])
	_war_cry_index += 1
	_hud.chat_submitted.emit((_hud.get_node("%ChatChannelOption") as OptionButton).get_selected_id(), cry)


func _on_signal_pressed() -> void:
	_hud.map_signal_requested.emit()
