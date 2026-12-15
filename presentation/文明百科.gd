class_name 文明百科
extends CanvasLayer

signal 已关闭

var _桥接: GameBridge
var _当前文明 := 0


func _ready() -> void:
	hide()
	_绑定静态文案()
	var 设置 := _设置存储()
	if 设置 != null:
		设置.locale_changed.connect(_当语言变更)


func _设置存储() -> SettingsStore:
	return get_node_or_null("/root/Settings") as SettingsStore


func _绑定静态文案() -> void:
	var 设置 := _设置存储()
	if 设置 == null:
		return
	设置.bind_text(get_node("Frame/Margin/Content/TopBar/标题") as Control, "历史 / 文明百科")
	设置.bind_text(get_node("Frame/Margin/Content/TopBar/文明标签") as Control, "文明：")
	设置.bind_text(%关闭按钮, "关闭按钮")


func 打开(桥接: GameBridge) -> void:
	_桥接 = 桥接
	_填充文明()
	_重建()
	show()


func _填充文明() -> void:
	%CivSelect.clear()
	for 条目: Dictionary in _桥接.Civilizations():
		%CivSelect.add_item(str(条目["name"]), int(条目["id"]))
	if %CivSelect.item_count > 0:
		%CivSelect.select(0)
		_当前文明 = %CivSelect.get_item_id(0)


func _选择文明(序号: int) -> void:
	_当前文明 = %CivSelect.get_item_id(序号)
	_重建()


func _关闭() -> void:
	hide()
	已关闭.emit()


func _当语言变更(_语言代码: String) -> void:
	_重建()


func _重建() -> void:
	for 子节点 in %Body.get_children():
		%Body.remove_child(子节点)
		子节点.queue_free()
	if _桥接 == null:
		return
	var 条目表 := _桥接.Civilizations()
	var 文明: Dictionary = {}
	for 条目: Dictionary in 条目表:
		if int(条目["id"]) == _当前文明:
			文明 = 条目
			break
	if 文明.is_empty():
		return
	_加标题(str(文明["name"]))
	_加小节("独特单位", str(文明["unique_unit_name"]) if 文明["has_unique_unit"] else tr("无"))
	_加小节("文明加成", _加成文本(文明["bonuses"]))
	_加小节("队伍加成", _队伍加成文本(文明["team_bonus"], bool(文明.get("team_bonus_implemented", false))))
	_加小节("独特科技", _列表文本(文明["unique_techs"]))
	_加小节("禁用科技", _列表文本(文明["disabled_techs"]))
	_加小节("历史背景", _历史文本(文明))


func _加标题(文本: String) -> void:
	var 标签 := Label.new()
	标签.text = 文本
	标签.add_theme_font_size_override("font_size", 28)
	%Body.add_child(标签)


func _加小节(标题键: String, 内容: String) -> void:
	var 标签 := Label.new()
	标签.text = tr("【%s】%s") % [tr(标题键), 内容]
	标签.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	标签.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	%Body.add_child(标签)
	%Body.add_child(HSeparator.new())


func _加成文本(加成表: Array) -> String:
	if 加成表.is_empty():
		return tr("无")
	var 片段: Array[String] = []
	for 加成: Dictionary in 加成表:
		var 名称 := str(加成["name"])
		var 目标 := str(加成.get("target_name", ""))
		var 数值 := "%+d" % 加成["amount"]
		if 名称.ends_with("(%)"):
			名称 = 名称.trim_suffix("(%)")
			数值 += "%"
		if 目标.is_empty() or 目标 == "全体":
			片段.append("%s%s" % [名称, 数值])
		else:
			片段.append(tr("%s（%s）%s") % [名称, 目标, 数值])
	return tr("百科列表分隔符").join(片段)


func _列表文本(列表: Array) -> String:
	if 列表.is_empty():
		return tr("无")
	var 片段: Array[String] = []
	for 名称 in 列表:
		片段.append(str(名称))
	return tr("百科列表分隔符").join(片段)


func _历史文本(文明: Dictionary) -> String:
	if 文明["has_history"]:
		return str(文明["history"])
	return tr("暂无历史资料")

func _队伍加成文本(队伍加成: String, 已实现: bool) -> String:
	if 队伍加成.is_empty():
		return tr("无")
	if 已实现:
		return 队伍加成
	return tr("%s（暂未实现）") % 队伍加成
