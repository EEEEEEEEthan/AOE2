extends TestBase
## 成就系统自测：覆盖定义表、解锁判定、来源过滤、文明计数、持久化与界面入口。

const ACHIEVEMENTS_SCENE := "res://presentation/成就.tscn"
const MENU_SCENE := "res://presentation/main_menu.tscn"


func run() -> void:
	var store := get_node_or_null("/root/Achievements") as 成就存储
	check_true(store != null, "成就 autoload exists")
	if store == null:
		return
	store.重置()
	_check_definitions(store)
	_check_unlock_and_persistence(store)
	_check_blocked_sources(store)
	_check_civ_progress(store)
	_check_scene(store)
	_check_menu_entry()
	store.重置()
	store.保存()


func _check_definitions(store: 成就存储) -> void:
	var all: Array = store.全部成就()
	check_true(all.size() >= 10, "achievement catalog has entries")
	var categories := {}
	for 成就: Dictionary in all:
		for key in ["id", "分类", "名称", "描述", "目标", "进度", "已完成"]:
			check_true(成就.has(key), "achievement %s exposes %s" % [成就.get("id", "?"), key])
		categories[str(成就["分类"])] = true
	for 分类: String in 成就存储.分类顺序:
		check_true(categories.has(分类), "catalog covers category %s" % 分类)
	check_eq(store.总数量(), all.size(), "total count matches catalog")
	check_eq(store.完成度百分比(), 0, "fresh catalog starts at zero percent")


func _check_unlock_and_persistence(store: 成就存储) -> void:
	store.重置()
	var 新解锁: Array = store.评估对局({
		"允许解锁": true, "胜利": true, "原因": 0, "教程": false,
		"击杀": 60, "采集": 6000, "总分": 9000, "文明": 0,
	})
	check_true(store.是否已解锁("first_win"), "a win unlocks first_win")
	check_true(store.是否已解锁("conquest_win"), "conquest victory unlocks conquest_win")
	check_true(store.是否已解锁("kills_50"), "60 kills unlock kills_50")
	check_true(store.是否已解锁("gathered_5000"), "6000 gathered unlocks gathered_5000")
	check_true(store.是否已解锁("score_8000"), "9000 score unlocks score_8000")
	check_true(新解锁.size() >= 5, "evaluating reports newly unlocked achievements")
	store.保存()
	store.重置()
	check_true(not store.是否已解锁("first_win"), "reset clears in-memory unlocks")
	store.载入()
	check_true(store.是否已解锁("first_win"), "unlocks persist across reload")
	check_true(store.是否已解锁("kills_50"), "progress and unlocks persist across reload")


func _check_blocked_sources(store: 成就存储) -> void:
	store.重置()
	var blocked: Array = store.评估对局({
		"允许解锁": false, "胜利": true, "原因": 0, "击杀": 99, "采集": 9999, "总分": 9999,
	})
	check_eq(blocked.size(), 0, "replay/multiplayer matches never unlock achievements")
	check_true(not store.是否已解锁("first_win"), "blocked source leaves state untouched")
	var losing: Array = store.评估对局({
		"允许解锁": true, "胜利": false, "原因": 6, "击杀": 0, "采集": 0, "总分": 0, "文明": 0,
	})
	check_eq(losing.size(), 0, "a loss does not unlock win achievements")
	check_true(not store.是否已解锁("first_win"), "loss leaves first_win locked")


func _check_civ_progress(store: 成就存储) -> void:
	store.重置()
	store.评估对局({"允许解锁": true, "胜利": false, "文明": 0})
	store.评估对局({"允许解锁": true, "胜利": false, "文明": 1})
	check_true(not store.是否已解锁("civ_3"), "two civilizations are not enough for civ_3")
	store.评估对局({"允许解锁": true, "胜利": false, "文明": 2})
	check_true(store.是否已解锁("civ_3"), "three distinct civilizations unlock civ_3")
	check_true(not store.是否已解锁("civ_5"), "civ_5 stays locked until five civilizations")
	for 文明 in [3, 4]:
		store.评估对局({"允许解锁": true, "胜利": false, "文明": 文明})
	check_true(store.是否已解锁("civ_5"), "five distinct civilizations unlock civ_5")


func _check_scene(store: 成就存储) -> void:
	var scene := load(ACHIEVEMENTS_SCENE) as PackedScene
	check_true(scene != null, "achievement scene loads")
	if scene == null:
		return
	var ui := scene.instantiate() as 成就界面
	check_true(ui != null, "achievement scene root uses the 成就界面 script")
	add_child(ui)
	var tabs := ui.get_node_or_null("Center/Panel/Margin/Content/TabContainer") as TabContainer
	check_true(tabs != null, "achievement scene exposes category tabs")
	if tabs != null:
		check_eq(tabs.get_tab_count(), 成就存储.分类顺序.size(), "one tab per category")
		for index in tabs.get_tab_count():
			check(tabs.get_tab_title(index) == 成就存储.分类顺序[index],
					"tab %d is titled %s" % [index, 成就存储.分类顺序[index]])
		var 通用列 := tabs.get_child(0).get_node_or_null("Scroll/Column")
		check_true(通用列 != null, "category tab lists achievement cards")
		if 通用列 != null:
			check_eq(通用列.get_child_count(), store.分类成就("通用").size(),
					"general tab shows every general achievement")
	var summary := ui.get_node_or_null("Center/Panel/Margin/Content/SummaryLabel") as Label
	check_true(summary != null and "总完成度" in summary.text, "scene shows overall completion")
	ui.get_node("Center/Panel/Margin/Content/ButtonRow/BackButton").pressed.emit()
	check_true(ui.is_queued_for_deletion(), "back button closes the achievement panel")


func _check_menu_entry() -> void:
	var menu_scene := load(MENU_SCENE) as PackedScene
	check_true(menu_scene != null, "main menu scene loads")
	if menu_scene == null:
		return
	var menu := menu_scene.instantiate()
	add_child(menu)
	check_true(menu.get_node("%AchievementsButton") is Button, "main menu offers an achievements entry")
	menu.get_node("%AchievementsButton").pressed.emit()
	var 界面: Variant = menu.get_node_or_null("成就")
	check_true(界面 is 成就界面, "achievements entry opens the achievement scene")
	menu.queue_free()
