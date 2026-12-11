extends TestBase

const CSV_PATH := "res://presentation/localization.csv"
const ZH_PATH := "res://presentation/localization.zh.translation"
const EN_PATH := "res://presentation/localization.en.translation"
const 成就场景 := "res://presentation/成就.tscn"
const 个人资料场景 := "res://presentation/个人资料.tscn"
const 文明百科场景 := "res://presentation/文明百科.tscn"
const 科技树场景 := "res://presentation/科技树.tscn"
const 战役场景 := "res://presentation/战役.tscn"


func run() -> void:
	var zh := load(ZH_PATH)
	var en := load(EN_PATH)
	check_true(zh is Translation, "zh translation resource loads")
	check_true(en is Translation, "en translation resource loads")
	check_csv_in_sync(zh, en)
	检查场外界面本地化()


func 检查场外界面本地化() -> void:
	var 设置 := get_node_or_null("/root/Settings") as SettingsStore
	check_true(设置 != null, "Settings autoload exists")
	if 设置 == null:
		return
	var 原语言 := 设置.locale()
	设置.set_locale("en")
	_检查成就界面()
	_检查个人资料界面()
	_检查文明百科界面()
	_检查科技树界面()
	_检查战役界面()
	设置.set_locale(原语言)


func _检查成就界面() -> void:
	var 场景 := load(成就场景) as PackedScene
	check_true(场景 != null, "achievement scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	var 标题 := 界面.get_node_or_null("居中/面板/边距/内容/标题") as Label
	_检查文案无中文(标题, "achievement title")
	var 完成度 := 界面.get_node_or_null("居中/面板/边距/内容/完成度标签") as Label
	_检查文案无中文(完成度, "achievement summary")
	var 返回 := 界面.get_node_or_null("居中/面板/边距/内容/按钮行/返回按钮") as Button
	_检查文案无中文(返回, "achievement back button")
	var 页签 := 界面.get_node_or_null("居中/面板/边距/内容/页签") as TabContainer
	if 页签 != null:
		for 序号 in 页签.get_tab_count():
			check_true(not _contains_cjk(页签.get_tab_title(序号)),
					"achievement tab %d localized: [%s]" % [序号, 页签.get_tab_title(序号)])
	界面.queue_free()


func _检查个人资料界面() -> void:
	var 场景 := load(个人资料场景) as PackedScene
	check_true(场景 != null, "profile scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	界面.call("打开")
	for 节点名 in ["标题", "关闭按钮", "玩家名标签", "保存名称按钮", "总览标签", "文明统计标题", "最近对局标题"]:
		var 控件 := 界面.find_child(节点名, true, false) as Control
		_检查文案无中文(控件, "profile %s" % 节点名)
	界面.queue_free()


func _检查文明百科界面() -> void:
	var 场景 := load(文明百科场景) as PackedScene
	check_true(场景 != null, "civilopedia scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	_检查文案无中文(界面.get_node_or_null("Frame/Margin/Content/TopBar/标题") as Control, "civilopedia title")
	_检查文案无中文(界面.get_node_or_null("Frame/Margin/Content/TopBar/文明标签") as Control, "civilopedia civ label")
	_检查文案无中文(界面.get_node_or_null("Frame/Margin/Content/TopBar/关闭按钮") as Control, "civilopedia close button")
	界面.queue_free()


func _检查科技树界面() -> void:
	var 场景 := load(科技树场景) as PackedScene
	check_true(场景 != null, "tech tree scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	var 顶栏 := "外框/边距/内容/顶栏/"
	for 节点名 in ["标题", "缩小按钮", "复位按钮", "放大按钮", "文明标签", "关闭按钮"]:
		_检查文案无中文(界面.get_node_or_null(顶栏 + 节点名) as Control, "tech tree %s" % 节点名)
	界面.queue_free()


func _检查战役界面() -> void:
	var 场景 := load(战役场景) as PackedScene
	check_true(场景 != null, "campaign scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	var 内容 := "Margin/Content/"
	_检查文案无中文(界面.get_node_or_null(内容 + "Title") as Control, "campaign title")
	_检查文案无中文(界面.get_node_or_null(内容 + "ChapterTitle") as Control, "campaign chapter title")
	_检查文案无中文(界面.get_node_or_null(内容 + "ChapterIntro") as Control, "campaign chapter intro")
	_检查文案无中文(界面.get_node_or_null(内容 + "BackButton") as Control, "campaign back button")
	var 任务列表 := 界面.get_node_or_null(内容 + "Scroll/任务列表")
	check_true(任务列表 != null, "campaign mission list exists")
	if 任务列表 != null:
		for 任务行 in 任务列表.get_children():
			_检查控件树无中文(任务行, "campaign mission row")
	界面.queue_free()


func _检查控件树无中文(节点: Node, 说明: String) -> void:
	if 节点 is Label or 节点 is Button:
		_检查文案无中文(节点 as Control, 说明)
	for 子节点 in 节点.get_children():
		_检查控件树无中文(子节点, 说明)


func _检查文案无中文(控件: Control, 说明: String) -> void:
	if 控件 == null:
		check_true(false, "%s exists" % 说明)
		return
	var 文本 := ""
	if 控件 is Label:
		文本 = (控件 as Label).text
	elif 控件 is Button:
		文本 = (控件 as Button).text
	check_true(not _contains_cjk(文本), "%s localized: [%s]" % [说明, 文本])


func check_csv_in_sync(zh: Translation, en: Translation) -> void:
	var file := FileAccess.open(CSV_PATH, FileAccess.READ)
	check_true(file != null, "localization.csv opens")
	if file == null:
		return
	var headers := file.get_csv_line()
	check_true(headers.size() >= 3, "localization.csv has keys/zh/en columns")
	var seen := {}
	var rows := 0
	while not file.eof_reached():
		var columns := file.get_csv_line()
		if columns.size() < 3:
			continue
		var key := columns[0]
		if key.strip_edges().is_empty():
			continue
		rows += 1
		check_true(not seen.has(key), "localization.csv key is unique: %s" % key)
		seen[key] = true
		var zh_value := columns[1]
		var en_value := columns[2]
		check_eq_string(zh.get_message(key), zh_value, "zh translation matches csv: %s" % key)
		check_eq_string(en.get_message(key), en_value, "en translation matches csv: %s" % key)
		if not zh_value.strip_edges().is_empty():
			check_true(not en_value.strip_edges().is_empty(), "en translation is not empty for: %s" % key)
			check_true(not _contains_cjk(en_value), "en translation has no Chinese text for: %s" % key)
	file.close()
	check_true(rows > 0, "localization.csv has data rows")


func _contains_cjk(value: String) -> bool:
	for index in value.length():
		var code := value.unicode_at(index)
		if (code >= 0x4E00 and code <= 0x9FFF) \
				or (code >= 0x3400 and code <= 0x4DBF) \
				or (code >= 0x3000 and code <= 0x303F) \
				or (code >= 0xFF00 and code <= 0xFFEF):
			return true
	return false


func check_eq_string(actual: String, expected: String, message: String) -> void:
	checks += 1
	if actual != expected:
		failures += 1
		print("FAIL: %s (expected [%s], got [%s])" % [message, expected, actual])
