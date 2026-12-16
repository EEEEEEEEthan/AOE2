extends TestBase

const CSV_PATH := "res://presentation/localization.csv"
const ZH_PATH := "res://presentation/localization.zh.translation"
const EN_PATH := "res://presentation/localization.en.translation"
const 成就场景 := "res://presentation/成就.tscn"
const 个人资料场景 := "res://presentation/个人资料.tscn"
const 文明百科场景 := "res://presentation/文明百科.tscn"
const 科技树场景 := "res://presentation/科技树.tscn"
const 战役场景 := "res://presentation/战役.tscn"
const 主菜单场景 := "res://presentation/main_menu.tscn"
const 选项场景 := "res://presentation/options.tscn"
const 主场景 := "res://presentation/main.tscn"
const 分数图脚本 := "res://presentation/score_chart.gd"
const KIND_UNIT := 0
const KIND_VILLAGER := 1
const KIND_BUILDING := 8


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
	_检查主菜单界面()
	_检查选项界面()
	_检查成就界面()
	_检查个人资料界面()
	_检查文明百科界面()
	_检查科技树界面()
	_检查战役界面()
	_检查对局界面()
	_检查分数图()
	设置.set_locale(原语言)


func _检查主菜单界面() -> void:
	var 场景 := load(主菜单场景) as PackedScene
	check_true(场景 != null, "main menu scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	_检查控件树无中文(界面, "main menu")
	界面.queue_free()


func _检查选项界面() -> void:
	var 场景 := load(选项场景) as PackedScene
	check_true(场景 != null, "options scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	_检查控件树无中文(界面, "options")
	var 页签 := 界面.find_child("TabContainer", true, false) as TabContainer
	check_true(页签 != null and 页签.get_tab_count() == 4, "options has four tabs")
	if 页签 != null:
		页签.current_tab = 3
		var 键盘页 := 页签.get_child(3)
		_检查控件树无中文(键盘页, "hotkey settings")
		for 页面 in 页签.get_children():
			var 说明 := "options tab"
			if 页面 is Control:
				_检查控件树无中文(页面, 说明)
	界面.queue_free()


func _检查对局界面() -> void:
	var 场景 := load(主场景) as PackedScene
	check_true(场景 != null, "main scene loads for locale check")
	if 场景 == null:
		return
	var 界面 := 场景.instantiate()
	add_child(界面)
	var 顶栏 := 界面.get_node_or_null("Hud")
	check_true(顶栏 != null, "main HUD exists for locale check")
	if 顶栏 != null:
		_检查控件树无中文(顶栏, "main HUD")
	var 暂停 := 界面.get_node_or_null("%PauseMenu") as Control
	check_true(暂停 != null, "pause menu exists for locale check")
	if 暂停 != null:
		_检查控件树无中文(暂停, "pause menu")
		for 节点名 in ["RestartButton", "读取存档按钮"]:
			var 按钮 := 暂停.find_child(节点名, true, false) as Button
			if 按钮 != null:
				check_true(not _contains_cjk(按钮.tooltip_text),
						"pause %s tooltip localized: [%s]" % [节点名, 按钮.tooltip_text])
	var 脚本: Script = 界面.get_script()
	if 脚本 != null:
		var 常量 := 脚本.get_script_constant_map()
		if 常量.has("SCORE_TABLE_HEADERS"):
			for 表头 in 常量["SCORE_TABLE_HEADERS"]:
				var 译文 := TranslationServer.translate(str(表头))
				check_true(not _contains_cjk(译文),
						"score table header localized: [%s]" % 译文)
	界面.call("_build_score_table")
	界面.call("_build_score_chart")
	var 分数表 := 界面.get_node_or_null("%ScoreTable") as Control
	if 分数表 != null:
		_检查控件树无中文(分数表, "score table")
	var 分类行 := 界面.get_node_or_null("%ScoreCategoryRow") as Control
	if 分类行 != null:
		_检查控件树无中文(分类行, "score category row")
	_检查动态命令页签(界面)
	界面.queue_free()


func _检查动态命令页签(界面: Node) -> void:
	for 键 in ["建造", "建造 II", "科技", "升时代", "生产", "命令", "命令 II", "阵型", "快捷"]:
		var 译文 := TranslationServer.translate(键)
		check_true(not _contains_cjk(译文), "command page key localized: [%s]" % 译文)
	var 科技页码译文 := TranslationServer.translate("科技 %d") % 2
	check_true(not _contains_cjk(科技页码译文), "tech page numbered title localized: [%s]" % 科技页码译文)
	var hud := 界面.get_node_or_null("Hud") as GameHud
	check_true(hud != null, "main HUD for command page locale check")
	if hud == null:
		return
	var 页码标签 := hud.find_child("页码", true, false) as Label
	check_true(页码标签 != null, "command page label exists")
	if 页码标签 == null:
		return
	var 玩家 := {
		"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	var 村民 := {"name": "村民", "hp": 10, "max_hp": 10, "kind": KIND_VILLAGER, "team": 0}
	var 士兵 := {"name": "剑士", "hp": 10, "max_hp": 10, "kind": KIND_UNIT, "team": 0}
	var 城镇中心 := {
		"id": 7, "name": "城镇中心", "hp": 10, "max_hp": 10, "kind": KIND_BUILDING, "team": 0,
		"building_type": 1, "building_state": 1,
		"building_progress": 1, "building_max_progress": 1,
	}
	for 选择 in [村民, 士兵, 城镇中心]:
		hud.refresh(玩家, [选择], 0)
		for 次数 in 6:
			check_true(not _contains_cjk(页码标签.text),
					"command page label localized: [%s]" % 页码标签.text)
			hud._翻到下一页()


func _检查分数图() -> void:
	var 脚本 := load(分数图脚本) as Script
	check_true(脚本 != null, "score chart script loads for locale check")
	if 脚本 == null:
		return
	var 常量 := 脚本.get_script_constant_map()
	check_true(常量.has("分类字段") and 常量.has("分类翻译键"),
			"score chart exposes stable category keys")
	if 常量.has("分类字段"):
		for 内部键 in (常量["分类字段"] as Dictionary):
			check_true(not _contains_cjk(str(内部键)),
					"score chart category key is stable: %s" % str(内部键))
	if 常量.has("分类翻译键"):
		for 内部键 in (常量["分类翻译键"] as Dictionary):
			var 译文 := TranslationServer.translate(str(常量["分类翻译键"][内部键]))
			check_true(not _contains_cjk(译文),
					"score chart category localized: [%s]" % 译文)
	var 空文本 := TranslationServer.translate("暂无分数样本")
	check_true(not _contains_cjk(空文本), "score chart empty text localized: [%s]" % 空文本)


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
	_检查控件树无中文(界面, "achievement panel")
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
	if 节点 is Control:
		var 控件 := 节点 as Control
		if 控件.tooltip_text.strip_edges() != "":
			check_true(not _contains_cjk(控件.tooltip_text),
					"%s tooltip localized: [%s]" % [说明, 控件.tooltip_text])
	if 节点 is LineEdit:
		var 输入 := 节点 as LineEdit
		check_true(not _contains_cjk(输入.placeholder_text),
				"%s placeholder localized: [%s]" % [说明, 输入.placeholder_text])
		check_true(not _contains_cjk(输入.text),
				"%s input text localized: [%s]" % [说明, 输入.text])
	if 节点 is RichTextLabel:
		var 富文本 := 节点 as RichTextLabel
		check_true(not _contains_cjk(富文本.text),
				"%s rich text localized: [%s]" % [说明, 富文本.text])
	if 节点 is OptionButton:
		var 选项 := 节点 as OptionButton
		for 序号 in 选项.item_count:
			var 项文本 := 选项.get_item_text(序号)
			check_true(not _contains_cjk(项文本),
					"%s option %d localized: [%s]" % [说明, 序号, 项文本])
	if 节点 is TabContainer:
		var 页签 := 节点 as TabContainer
		for 序号 in 页签.get_tab_count():
			var 标题 := 页签.get_tab_title(序号)
			check_true(not _contains_cjk(标题),
					"%s tab %d localized: [%s]" % [说明, 序号, 标题])
	if 节点 is Window:
		var 窗口 := 节点 as Window
		check_true(not _contains_cjk(窗口.title), "%s window title localized: [%s]" % [说明, 窗口.title])
	if 节点 is AcceptDialog:
		var 确认框 := 节点 as AcceptDialog
		check_true(not _contains_cjk(确认框.dialog_text),
				"%s dialog text localized: [%s]" % [说明, 确认框.dialog_text])
		check_true(not _contains_cjk(确认框.ok_button_text),
				"%s dialog ok localized: [%s]" % [说明, 确认框.ok_button_text])
	if 节点 is ConfirmationDialog:
		var 确认框 := 节点 as ConfirmationDialog
		check_true(not _contains_cjk(确认框.cancel_button_text),
				"%s dialog cancel localized: [%s]" % [说明, 确认框.cancel_button_text])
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
