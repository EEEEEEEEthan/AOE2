extends RefCounted
## 通知与聊天面板：临时通知、通知流、聊天记录、单位悬停提示、暂停菜单与聊天操作。

const NOTICE_LIMIT := 5
const TOOLTIP_OFFSET := Vector2(16.0, 16.0)
const TOOLTIP_MARGIN := 8.0
const WAR_CRIES := ["为了帝国！", "冲啊！", "集合队伍！", "看我的！", "敌人来了！"]

var _hud
var _notice_serial = 0
var _war_cry_index = 0


func _init(hud) -> void:
	_hud = hud


func 初始化() -> void:
	(_hud.get_node("%WarCryButton") as Button).pressed.connect(_on_war_cry_pressed)
	(_hud.get_node("%SignalButton") as Button).pressed.connect(_on_signal_pressed)
	本地化改变("")


func 本地化改变(_locale_code: String) -> void:
	(_hud.get_node("%ChatInput") as LineEdit).placeholder_text = tr("输入消息…")


func 设置通知(text: String) -> void:
	(_hud.get_node("%NoticeLabel") as Label).text = text
	_notice_serial += 1
	var serial = _notice_serial
	await _hud.get_tree().create_timer(2.5).timeout
	if serial == _notice_serial:
		(_hud.get_node("%NoticeLabel") as Label).text = ""


func 推送通知(text: String) -> void:
	var label = Label.new()
	label.text = text
	var feed = _hud.get_node("%NoticeFeed") as Control
	feed.add_child(label)
	while feed.get_child_count() > NOTICE_LIMIT:
		var oldest = feed.get_child(0)
		feed.remove_child(oldest)
		oldest.queue_free()


func 推送聊天(text: String) -> void:
	var log = _hud.get_node("%ChatLog") as RichTextLabel
	log.add_text("%s\n" % text)
	log.scroll_to_line(maxi(0, log.get_line_count() - 1))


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
		return
	var channel = _hud.get_node("%ChatChannelOption") as OptionButton
	_hud.chat_submitted.emit(channel.get_selected_id(), trimmed)
	(_hud.get_node("%ChatInput") as LineEdit).text = ""


func 发送聊天() -> void:
	聊天提交((_hud.get_node("%ChatInput") as LineEdit).text)
	(_hud.get_node("%ChatInput") as LineEdit).grab_focus()


func 切换聊天面板() -> void:
	var chat: PanelContainer = _hud.get_node("%ChatPanel")
	var open = not chat.visible
	chat.visible = open
	(_hud.get_node("%SelectionPanel") as PanelContainer).visible = not open
	if open:
		(_hud.get_node("%ChatInput") as LineEdit).grab_focus()


func _on_war_cry_pressed() -> void:
	var cry: String = WAR_CRIES[_war_cry_index % WAR_CRIES.size()]
	_war_cry_index += 1
	_hud.chat_submitted.emit((_hud.get_node("%ChatChannelOption") as OptionButton).get_selected_id(), cry)


func _on_signal_pressed() -> void:
	_hud.map_signal_requested.emit()
