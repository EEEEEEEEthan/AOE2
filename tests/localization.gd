extends TestBase

const CSV_PATH := "res://presentation/localization.csv"
const ZH_PATH := "res://presentation/localization.zh.translation"
const EN_PATH := "res://presentation/localization.en.translation"
const 成就场景 := "res://presentation/成就.tscn"
const 个人资料场景 := "res://presentation/个人资料.tscn"
const 文明百科场景 := "res://presentation/文明百科.tscn"
const 科技树场景 := "res://presentation/科技树.tscn"


func run() -> void:
	var zh := load(ZH_PATH)
	var en := load(EN_PATH)
	check_true(zh is Translation, "zh translation resource loads")
	check_true(en is Translation, "en translation resource loads")
	check_csv_in_sync(zh, en)
	check_out_of_match_screens_localized()


func check_out_of_match_screens_localized() -> void:
	var 设置 := get_node_or_null("/root/Settings") as SettingsStore
	check_true(设置 != null, "Settings autoload exists")
	if 设置 == null:
		return
	var 原语言 := 设置.locale()
	设置.set_locale("en")
	_check_achievement_screen()
	_check_profile_screen()
	_check_civilopedia_screen()
	_check_tech_tree_screen()
	设置.set_locale(原语言)


func _check_achievement_screen() -> void:
	var 场景 := load(成就场景) as PackedScene
	check_true(场景 != null, "achievement scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	var 标题 := 界面.get_node_or_null("Center/Panel/Margin/Content/Title") as Label
	_check_no_cjk(标题, "achievement title")
	var 完成度 := 界面.get_node_or_null("Center/Panel/Margin/Content/SummaryLabel") as Label
	_check_no_cjk(完成度, "achievement summary")
	var 返回 := 界面.get_node_or_null("Center/Panel/Margin/Content/ButtonRow/BackButton") as Button
	_check_no_cjk(返回, "achievement back button")
	var 页签 := 界面.get_node_or_null("Center/Panel/Margin/Content/TabContainer") as TabContainer
	if 页签 != null:
		for 序号 in 页签.get_tab_count():
			check_true(not _contains_cjk(页签.get_tab_title(序号)),
					"achievement tab %d localized: [%s]" % [序号, 页签.get_tab_title(序号)])
	界面.queue_free()


func _check_profile_screen() -> void:
	var 场景 := load(个人资料场景) as PackedScene
	check_true(场景 != null, "profile scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	界面.call("打开")
	for 节点名 in ["标题", "关闭按钮", "玩家名标签", "保存名称按钮", "总览标签", "文明统计标题", "最近对局标题"]:
		var 控件 := 界面.find_child(节点名, true, false) as Control
		_check_no_cjk(控件, "profile %s" % 节点名)
	界面.queue_free()


func _check_civilopedia_screen() -> void:
	var 场景 := load(文明百科场景) as PackedScene
	check_true(场景 != null, "civilopedia scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	_check_no_cjk(界面.get_node_or_null("Frame/Margin/Content/TopBar/Title") as Control, "civilopedia title")
	_check_no_cjk(界面.get_node_or_null("Frame/Margin/Content/TopBar/CivLabel") as Control, "civilopedia civ label")
	_check_no_cjk(界面.get_node_or_null("Frame/Margin/Content/TopBar/CloseButton") as Control, "civilopedia close button")
	界面.queue_free()


func _check_tech_tree_screen() -> void:
	var 场景 := load(科技树场景) as PackedScene
	check_true(场景 != null, "tech tree scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	var 顶栏 := "外框/边距/内容/顶栏/"
	for 节点名 in ["标题", "缩小按钮", "复位按钮", "放大按钮", "文明标签", "关闭按钮"]:
		_check_no_cjk(界面.get_node_or_null(顶栏 + 节点名) as Control, "tech tree %s" % 节点名)
	界面.queue_free()


func _check_no_cjk(控件: Control, 说明: String) -> void:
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
