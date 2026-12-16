extends TestBase

const SELECTION_MODEL := preload("res://presentation/selection_model.gd")
const WORLD_VIEW := preload("res://presentation/world_view.gd")
const MINIMAP := preload("res://presentation/minimap.gd")
const EVENT_LOG := preload("res://presentation/事件日志.gd")
const MAIN_SCENE := preload("res://presentation/main.tscn")
const KIND_BUILDING := 8


func run() -> void:
	_selection_deduplicates_and_prunes()
	_groups_keep_their_own_copy()
	_world_view_draws_selection_rings()
	_hud_periphery_frameworks()
	_通知流可点击定位与分类筛选()
	_hud_band_keeps_panels_inside()
	_顶栏资源条贴左菜单栏贴右()
	_diplomacy_panel_lists_relations_and_tributes()
	_minimap_exposes_mode_and_locate_controls()
	_minimap_idle_military_button_tracks_count()
	_检查建造菜单覆盖全部类型()
	_hud_top_bar_shows_resources_clock_score()
	_hud_player_list_shows_all_players()
	_hud_player_list_highlight_follows_rank()
	_hud_train_menu_follows_building()
	_hud_train_shift_batches()
	_hud_tech_menu_follows_building()
	_hud_multi_selection_shows_icon_array()
	_hud_villager_shows_task_and_carry()
	_hud_selection_shows_counter_bonus()
	_聊天快捷键与屏上消息()


func _selection_deduplicates_and_prunes() -> void:
	var model = SELECTION_MODEL.new()
	model.set_ids([3, 5, 3])
	check_eq(model.ids.size(), 2, "selection keeps unique ids")
	model.prune({3: true})
	check_true(model.has_id(3) and not model.has_id(5), "selection drops dead entities")
	model.clear()
	check_eq(model.ids.size(), 0, "selection clears")


func _groups_keep_their_own_copy() -> void:
	var model = SELECTION_MODEL.new()
	var source := [7, 9]
	model.assign_group(1, source)
	source.append(11)
	check_eq(model.group_ids(1).size(), 2, "control group snapshots its ids")
	check_true(model.group_ids(2).is_empty(), "unassigned control group is empty")


func _world_view_draws_selection_rings() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var world := WORLD_VIEW.new()
	add_child(world)
	world.build_terrain(bridge)
	world.刷新(bridge)
	var selected_ids: Array = []
	for index in int(bridge.SnapshotBatch()["count"]):
		var batch: Dictionary = bridge.SnapshotBatch()
		var kinds: PackedInt32Array = batch["kind"]
		if kinds[index] != KIND_BUILDING:
			var ids: PackedInt64Array = batch["ids"]
			selected_ids.append(int(ids[index]))
			break
	world.set_selection(selected_ids)
	var rings: MultiMeshInstance3D = world.get("_selection_mesh")
	check_eq(rings.multimesh.instance_count, selected_ids.size(), "selection rings follow the selection")
	world.set_selection([])
	check_eq(rings.multimesh.instance_count, 0, "selection rings clear with the selection")
	bridge.queue_free()
	world.queue_free()


func _hud_periphery_frameworks() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var feed: VBoxContainer = scene.get_node("%NoticeFeed")
	var notifications_before := _通知条目数(feed)
	hud.push_notification("测试通知")
	check_eq(_通知条目数(feed), notifications_before + 1, "notification feed appends events")
	var chat_log: RichTextLabel = scene.get_node("%ChatLog")
	var chat_before := chat_log.get_parsed_text().length()
	hud.push_chat_line("测试聊天")
	check_true(chat_log.get_parsed_text().length() > chat_before, "chat log accepts messages")
	hud.show_unit_tooltip({"name": "村民", "hp": 10, "max_hp": 20, "kind": 0}, Vector2(400, 300))
	var tooltip: Control = scene.get_node("%TooltipPanel")
	check_true(tooltip.visible, "tooltip shows for a hovered entity")
	hud.hide_unit_tooltip()
	check_true(not tooltip.visible, "tooltip hides when hover ends")
	hud.open_pause_menu()
	check_true(get_tree().paused, "pause menu pauses the tree")
	check_true((scene.get_node("%PauseMenu") as Control).visible, "pause menu becomes visible")
	hud.close_pause_menu()
	check_true(not get_tree().paused, "pause menu resumes the tree")
	var pause_menu: PauseMenu = scene.get_node("%PauseMenu")
	var surrender_confirm: ConfirmationDialog = scene.get_node("%PauseSurrenderConfirm")
	var surrender_events: Array = []
	pause_menu.surrender_requested.connect(func() -> void: surrender_events.append(true))
	hud.open_pause_menu()
	var surrender_button: Button = scene.get_node("%SurrenderButton")
	surrender_button.pressed.emit()
	check_true(surrender_confirm.visible, "surrender asks for confirmation")
	check_true(get_tree().paused, "confirmation keeps the game paused")
	check_eq(surrender_events.size(), 0, "surrender is not emitted before confirmation")
	surrender_confirm.canceled.emit()
	surrender_confirm.hide()
	check_true(pause_menu.visible, "canceling surrender returns to the pause menu")
	check_true(get_tree().paused, "canceling surrender keeps the game paused")
	check_eq(surrender_events.size(), 0, "canceling surrender does not end the match")
	surrender_button.pressed.emit()
	surrender_confirm.confirmed.emit()
	check_eq(surrender_events.size(), 1, "confirming surrender ends the match")
	check_true(not get_tree().paused, "confirming surrender resumes the tree")
	check_true(not pause_menu.visible, "confirming surrender closes the pause menu")
	var controller: BattleController = scene.get_node("BattleController")
	controller.selection.assign_group(2, [11, 12])
	var assignments: Dictionary = controller.selection.group_assignments()
	check_eq(assignments.size(), 2, "group assignments map every member")
	check_eq(int(assignments[11]), 2, "group assignments keep the control group number")
	scene.queue_free()


## 通知流：带坐标的条目可点击定位，按分类筛选只显示对应类别，同类事件合并计数。
func _通知流可点击定位与分类筛选() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var feed: VBoxContainer = scene.get_node("%NoticeFeed")
	hud.推送事件通知("基地受袭", EVENT_LOG.分类.军事, Vector2(12.0, 8.0), "受袭_1")
	hud.推送事件通知("基地受袭", EVENT_LOG.分类.军事, Vector2(13.0, 9.0), "受袭_1")
	hud.推送事件通知("进贡 100", EVENT_LOG.分类.经济)
	hud.推送事件通知("盟友来信", EVENT_LOG.分类.外交, Vector2(3.0, 4.0), "信号")
	check_eq(_通知条目数(feed), 3, "同类军事事件合并后共三条事件")
	var 跳转: Array = []
	hud.notice_jump_requested.connect(func(位置: Vector2) -> void: 跳转.append(位置))
	var 受袭按钮 := _找到通知按钮(feed, "基地受袭")
	check_true(受袭按钮 != null, "军事事件生成可点击条目")
	if 受袭按钮 != null:
		check_true(受袭按钮.text.contains("×2"), "同类受袭合并计数")
		check_true(受袭按钮.tooltip_text.contains("定位"), "可定位条目提示点击定位")
		受袭按钮.pressed.emit()
	check_eq(跳转.size(), 1, "点击条目发出一次跳转")
	if 跳转.size() == 1:
		check_true(跳转[0] == Vector2(13.0, 9.0), "跳转目标为最近一次事件世界坐标")
	var 进贡按钮 := _找到通知按钮(feed, "进贡 100")
	check_true(进贡按钮 != null, "经济事件进入通知流")
	if 进贡按钮 != null:
		check_true(not 进贡按钮.has_meta("位置"), "无坐标条目不绑定定位目标")
	hud.筛选通知(EVENT_LOG.分类.军事)
	check_eq(_通知条目数(feed), 1, "军事筛选只留军事事件")
	check_true(_找到通知按钮(feed, "基地受袭") != null, "筛选后仍显示军事事件")
	hud.筛选通知(EVENT_LOG.分类.经济)
	check_eq(_通知条目数(feed), 1, "经济筛选只留经济事件")
	hud.筛选通知(-1)
	check_eq(_通知条目数(feed), 3, "切回全部恢复三条事件")
	var 定位事件: Array = hud.定位事件记录()
	check_eq(定位事件.size(), 2, "只有带坐标的事件参与定位循环")
	scene.queue_free()


func _找到通知按钮(feed: Node, 文本: String) -> Button:
	for child in feed.get_children():
		if child is Button and str(child.text).contains(文本):
			return child
	return null


## 建造菜单必须覆盖 1..26 全部建筑，并按时代/科技门控：封建/城堡建筑与火炮塔在未满足条件时禁用且给出提示。
func _检查建造菜单覆盖全部类型() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var seen: Dictionary = {}
	for child in hud._建造按钮:
		seen[int(child.get_meta("building_type", -1))] = true
	check_eq(hud._建造按钮.size(), 26, "建造菜单共 26 个按钮")
	check_eq(seen.size(), 26, "建造按钮 building_type 唯一")
	for expected in range(1, 27):
		check_true(seen.has(expected), "建造菜单包含建筑类型 %d" % expected)
	var bridge := GameBridge.new()
	add_child(bridge)
	hud.setup(bridge)
	var rich := {"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999, "age": 0}
	hud._update_build_buttons(rich, [], 0)
	check_true(_build_button(hud, 15).disabled, "黑暗时代不能建靶场")
	check_true(_build_button(hud, 20).disabled, "黑暗时代不能建城堡")
	check_true(_build_button(hud, 22).disabled, "黑暗时代不能建奇观")
	check_true(not _build_button(hud, 25).disabled, "黑暗时代可建木栅栏城门")
	hud._update_build_buttons({"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999, "age": 2}, [], 0)
	check_true(not _build_button(hud, 15).disabled, "城堡时代可建靶场")
	check_true(not _build_button(hud, 20).disabled, "城堡时代可建城堡")
	check_true(_build_button(hud, 22).disabled, "城堡时代不能建奇观")
	check_true("需要城堡时代" in _build_button(hud, 20).tooltip_text, "城堡提示所需时代")
	check_true("需要帝王时代" in _build_button(hud, 22).tooltip_text, "奇观提示所需时代")
	hud._update_build_buttons({"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999, "age": 3}, [], 0)
	check_true(not _build_button(hud, 22).disabled, "帝王时代可建奇观")
	check_true(_build_button(hud, 26).disabled, "未研究炮塔科技时不能建火炮塔")
	check_true("需要科技炮塔" in _build_button(hud, 26).tooltip_text, "火炮塔提示所需科技")
	hud._update_build_buttons({
		"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999,
		"age": 3, "research": 1 << 43, "research_high": 0,
	}, [], 0)
	check_true(not _build_button(hud, 26).disabled, "研究炮塔科技后可建火炮塔")
	var build_requests: Array = []
	hud.build_requested.connect(func(building_type: int) -> void: build_requests.append(building_type))
	_build_button(hud, 24).pressed.emit()
	check_true(build_requests.has(24), "按下哨站按钮发出 build_requested")
	_build_button(hud, 25).pressed.emit()
	check_true(build_requests.has(25), "按下木栅栏城门按钮发出 build_requested")
	_build_button(hud, 26).pressed.emit()
	check_true(build_requests.has(26), "按下火炮塔按钮发出 build_requested")
	bridge.queue_free()
	scene.queue_free()


## 顶栏：资源图标 + 数值、人口、时钟、分数与时代，随 refresh 实时更新。
func _hud_top_bar_shows_resources_clock_score() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var 图标类型 := {
		"木材图标": 0, "食物图标": 1, "金币图标": 2, "石料图标": 3,
		"人口图标": 4, "时钟图标": 5, "分数图标": 6,
	}
	for 名称: String in 图标类型:
		var 图标: Control = scene.get_node("%" + 名称)
		check_true(图标 != null, "顶栏存在图标 %s" % 名称)
		check_eq(int(图标.get("icon_type")), int(图标类型[名称]), "图标 %s 类型正确" % 名称)
	hud._更新顶栏({
		"wood": 120, "food": 240, "gold": 360, "stone": 480,
		"population_used": 12, "population_cap": 25,
		"age": 1, "score": 1234,
		"score_military": 500, "score_economy": 600, "score_tech": 134,
		"wood_gatherers": 3, "food_gatherers": 4, "gold_gatherers": 2, "stone_gatherers": 1,
		"wood_gather_rate": 30, "food_gather_rate": 45, "gold_gather_rate": 20, "stone_gather_rate": 10,
	}, 3750)
	check_true((scene.get_node("%木材数值") as Label).text == "120", "木材数值随玩家更新")
	check_true((scene.get_node("%食物数值") as Label).text == "240", "食物数值随玩家更新")
	check_true((scene.get_node("%金币数值") as Label).text == "360", "金币数值随玩家更新")
	check_true((scene.get_node("%石料数值") as Label).text == "480", "石料数值随玩家更新")
	var 木材提示 := (scene.get_node("%木材数值") as Label).tooltip_text
	var 食物提示 := (scene.get_node("%食物数值") as Label).tooltip_text
	check_true("采集村民 3 人" in 木材提示, "木材悬停提示村民数量")
	check_true("3.0 / 秒" in 木材提示, "木材悬停提示采集速率")
	check_true("采集村民 4 人" in 食物提示, "食物悬停提示村民数量")
	check_true("4.5 / 秒" in 食物提示, "食物悬停提示采集速率")
	check_true((scene.get_node("%人口数值") as Label).text == "12 / 25", "人口显示已用/上限")
	check_true((scene.get_node("%时钟数值") as Label).text == "2:05", "游戏时间由 tick 换算")
	check_true((scene.get_node("%分数数值") as Label).text == "1234", "分数随玩家更新")
	_验证人口三档警示(scene, hud)
	scene.queue_free()


## 人口三档配色：正常无覆盖、接近上限黄色、达到上限红色；进入满档只弹一次通知，回落可复位。
func _验证人口三档警示(scene: Node, hud: GameHud) -> void:
	var 人口: Label = scene.get_node("%人口数值")
	var 通知栏: Node = scene.get_node("%NoticeFeed")
	var 初始通知数 := _通知条目数(通知栏)
	check_true(not 人口.has_theme_color_override("font_color"), "人口正常档不覆盖颜色")
	check_eq(_通知条目数(通知栏), 初始通知数, "人口正常档无提示")
	hud._更新顶栏({"population_used": 21, "population_cap": 25, "age": 1}, 0)
	check_true(人口.has_theme_color_override("font_color"), "接近上限覆盖黄色")
	check_true(人口.get_theme_color("font_color") == Color("f2c14e"), "接近上限为黄色")
	check_eq(_通知条目数(通知栏), 初始通知数, "接近上限不弹通知")
	hud._更新顶栏({"population_used": 25, "population_cap": 25, "age": 1}, 0)
	check_true(人口.get_theme_color("font_color") == Color("e74c3c"), "达到上限为红色")
	check_eq(_通知条目数(通知栏), 初始通知数 + 1, "达到上限弹出一次通知")
	hud._更新顶栏({"population_used": 25, "population_cap": 25, "age": 1}, 0)
	check_eq(_通知条目数(通知栏), 初始通知数 + 1, "持续满人口不重复刷屏")
	hud._更新顶栏({"population_used": 19, "population_cap": 25, "age": 1}, 0)
	check_true(not 人口.has_theme_color_override("font_color"), "人口回落恢复正常色")
	hud._更新顶栏({"population_used": 26, "population_cap": 25, "age": 1}, 0)
	check_eq(_通知条目数(通知栏), 初始通知数 + 2, "再次达到上限重新提醒")


func _通知条目数(feed: Node) -> int:
	var 数量 := 0
	for child in feed.get_children():
		if child is Button:
			数量 += 1
	return 数量


## 玩家列表：菜单可呼出，覆盖全部玩家、展示分数对比并按总分降序。
func _hud_player_list_shows_all_players() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	hud.setup(bridge)
	check_true(scene.get_node_or_null("%PlayerListButton") != null, "菜单栏提供玩家列表入口")
	hud._确保玩家列表对话框()
	hud._刷新玩家列表()
	var 对话框: AcceptDialog = hud.get("_玩家列表对话框")
	check_true(对话框 != null, "玩家列表对话框可创建")
	var 单元格列表: Array = hud.get("_玩家列表单元格")
	var 单元格文本: Array = []
	for 单元格: Label in 单元格列表:
		单元格文本.append(单元格.text)
	var 文本 := " ".join(单元格文本)
	check_true("总分" in 文本, "玩家列表显示总分列")
	check_true("军事" in 文本 and "科技" in 文本, "玩家列表显示军事与科技分")
	check_true("时代" in 文本 and "存活" in 文本, "玩家列表显示时代与存活状态")
	check_true("文明" in 文本, "玩家列表显示文明列")
	check_true("延迟" in 文本, "玩家列表显示延迟列")
	var 玩家列表: Array = bridge.PlayerStates()
	var 列数 := 12
	check_eq(单元格列表.size(), 玩家列表.size() * 列数 + 列数, "表头与每个玩家各占一行单元格")
	var 排序后: Array = hud._排序后的玩家列表()
	check_eq(排序后.size(), 玩家列表.size(), "玩家列表覆盖全部玩家")
	var 降序 := true
	for 序号 in range(1, 排序后.size()):
		if int(排序后[序号 - 1]["score"]) < int(排序后[序号]["score"]):
			降序 = false
	check_true(降序, "玩家列表按总分降序排列")
	bridge.queue_free()
	scene.queue_free()


## 己方名次变化时，旧行必须恢复默认颜色，确保同一时刻只有当前己方行高亮。
func _hud_player_list_highlight_follows_rank() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	hud.setup(bridge)
	hud._确保玩家列表对话框()
	hud._重建玩家列表表格()
	var 单元格列表: Array = hud.get("_玩家列表单元格")
	var 玩家数: int = bridge.PlayerStates().size()
	var 列数 := int(单元格列表.size() / (玩家数 + 1))
	hud._填充玩家列表表格(_构造玩家分数(0, 玩家数))
	hud._填充玩家列表表格(_构造玩家分数(玩家数 - 1, 玩家数))
	var 高亮行: Array = []
	for 行号 in 玩家数:
		var 有高亮 := false
		for 列号 in range(1, 列数):
			var 标签: Label = 单元格列表[(行号 + 1) * 列数 + 列号]
			if 标签.has_theme_color_override("font_color"):
				有高亮 = true
		if 有高亮:
			高亮行.append(行号)
	check_eq(高亮行.size(), 1, "同一时刻只有己方一行高亮")
	check_eq(int(高亮行[0]), 玩家数 - 1, "高亮跟随己方当前名次，旧行已恢复默认")
	bridge.queue_free()
	scene.queue_free()


func _构造玩家分数(己方名次: int, 玩家数: int) -> Array:
	var 结果: Array = []
	for 序号 in 玩家数:
		var 队伍 := 0 if 序号 == 己方名次 else 序号 + 1
		var 分数 := 1000 - (己方名次 if 序号 == 己方名次 else 序号)
		结果.append({
			"team": 队伍, "score": 分数, "score_military": 0, "score_economy": 0,
			"score_tech": 0, "age": 0, "kills": 0, "losses": 0, "gathered": 0,
		})
	return 结果


## 训练栏随所选生产建筑动态重建：修道院→僧侣、市场→贸易车、码头→渔船/战舰/喷火船/爆破船/运输船/贸易船/炮船。
func _hud_train_menu_follows_building() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var bridge := GameBridge.new()
	add_child(bridge)
	hud.setup(bridge)
	var player := {"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999, "age": 2}
	check_true(_train_ids(hud, player, 18) == [-3], "修道院训练僧侣")
	check_true(_train_ids(hud, player, 6) == [-4], "市场训练贸易车")
	check_true(_train_ids(hud, player, 8) == [-5, -6, -8, -9, -2, -7, 25], "码头训练渔船、战舰、喷火船、爆破船、运输船、贸易船、炮船")
	check_true(_train_ids(hud, player, -1).is_empty(), "未选建筑时训练栏清空")
	bridge.queue_free()
	scene.queue_free()


## Shift 批量训练：按住 Shift 请求 5 个、普通点击 1 个；训练按钮 tooltip 必须提示该快捷操作。
func _hud_train_shift_batches() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var bridge := GameBridge.new()
	add_child(bridge)
	hud.setup(bridge)
	check_eq(hud.训练数量(true), 5, "Shift 训练数量为 5")
	check_eq(hud.训练数量(false), 1, "普通点击训练数量为 1")
	var player := {"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999, "age": 2}
	var selection := [{"kind": KIND_BUILDING, "team": 0, "building_type": 1, "building_state": 1}]
	hud._update_train_buttons(player, selection, 0)
	check_true(not hud._训练按钮.is_empty(), "城镇中心生成训练按钮")
	for button in hud._训练按钮:
		check_true("Shift" in button.tooltip_text, "训练按钮 tooltip 提示 Shift 批量排队")
	bridge.queue_free()
	scene.queue_free()


func _train_ids(hud: GameHud, player: Dictionary, building_type: int) -> Array:
	var selection: Array = []
	if building_type >= 0:
		selection.append({
			"kind": KIND_BUILDING,
			"team": 0,
			"building_type": building_type,
			"building_state": 1,
		})
	hud._update_train_buttons(player, selection, 0)
	var ids: Array = []
	for child in hud._训练按钮:
		ids.append(int(child.get_meta("unit_type", -999)))
	return ids


## 研究栏随所选建筑动态重建：城镇中心→经济科技，铁匠铺→攻防，伐木场→采集，未选清空。
func _hud_tech_menu_follows_building() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var bridge := GameBridge.new()
	add_child(bridge)
	hud.setup(bridge)
	var rich := {"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999, "age": 3, "research": 0}
	check_true(_tech_ids(hud, rich, 1) == [21, 22, 108], "城镇中心显示手推车、大粮车与织布机")
	var blacksmith := _tech_ids(hud, rich, 17)
	check_true(blacksmith.has(0) and blacksmith.has(27) and blacksmith.size() > 3, "铁匠铺显示攻防科技")
	check_true(_tech_ids(hud, rich, 9).has(15), "伐木场显示伐木科技")
	check_true(_tech_ids(hud, rich, -1).is_empty(), "未选建筑时科技栏清空")
	var poor := {"wood": 0, "food": 0, "gold": 0, "stone": 0, "age": 3, "research": 0}
	check_true(_tech_disabled(hud, poor, 17, 0), "资源不足时科技置灰")
	var learned := {"wood": 99999, "food": 99999, "gold": 99999, "stone": 99999, "age": 3, "research": 1}
	check_true(_tech_disabled(hud, learned, 17, 0), "已研发科技置灰")
	check_true(not _tech_disabled(hud, rich, 17, 0), "满足条件的科技可点")
	bridge.queue_free()
	scene.queue_free()


## 多选选择面板：逐单位生成图标阵列，标题保留计数；单选/空选回落单头像或隐藏。
func _hud_multi_selection_shows_icon_array() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var icons: ScrollContainer = scene.get_node("%SelectionIcons")
	var flow: HFlowContainer = scene.get_node("%SelectionIconFlow")
	var avatar: Control = scene.get_node("%SelectionAvatar")
	var selection := [
		{"id": 1, "kind": 0, "unit_type": 0, "name": "剑士", "hp": 10, "max_hp": 10},
		{"id": 2, "kind": 0, "unit_type": 2, "name": "弓手", "hp": 10, "max_hp": 10},
		{"id": 3, "kind": 0, "unit_type": 3, "name": "骑兵", "hp": 10, "max_hp": 10},
	]
	hud.show_selection(selection)
	check_true(icons.visible, "多选显示图标阵列")
	check_true(not avatar.visible, "多选隐藏单头像")
	check_eq(flow.get_child_count(), 3, "多选逐单位生成图标")
	check_true("3" in (scene.get_node("%SelectionTitle") as Label).text, "标题保留选择计数")
	hud.show_selection([selection[0]])
	check_true(not icons.visible, "单选隐藏图标阵列")
	check_true(avatar.visible, "单选显示单头像")
	hud.show_selection([])
	check_true(not avatar.visible and not icons.visible, "空选隐藏全部头像")
	scene.queue_free()


## 选择面板为村民显示任务摘要与携带量：空手/采集中/满载显示各不相同。
func _hud_villager_shows_task_and_carry() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	hud.setup(bridge)
	var detail_label: Label = scene.get_node("%SelectionDetail")
	var villager := {
		"id": -1, "name": "村民", "hp": 10, "max_hp": 10,
		"kind": bridge.KindVillager, "team": 0,
		"gather_state": 0, "carry_type": -1, "carry_amount": 0, "carry_capacity": 20,
		"moving": 0, "constructing": 0,
	}
	hud.show_selection([villager])
	check_true(villager["kind"] == bridge.KindVillager, "村民种类由桥接提供")
	check_true(detail_label.text.contains("闲置"), "空手村民显示闲置任务")
	check_true(detail_label.text.contains("未携带"), "空手村民显示未携带")
	villager["gather_state"] = 1
	villager["carry_type"] = 0
	villager["carry_amount"] = 14
	hud.show_selection([villager])
	check_true(detail_label.text.contains("采集中"), "采集村民显示采集中")
	check_true(detail_label.text.contains("木材 14 / 20"), "部分携带显示资源与数量")
	villager["gather_state"] = 2
	villager["carry_amount"] = 20
	hud.show_selection([villager])
	check_true(detail_label.text.contains("搬运中"), "满载村民显示搬运中")
	check_true(detail_label.text.contains("木材 20 / 20"), "满载显示满额数量")
	scene.queue_free()
	bridge.queue_free()


## 选择面板展示兵种克制附加伤害：长枪兵对骑兵、散兵对弓兵、冲车对建筑都显示「对 X +N」。
func _hud_selection_shows_counter_bonus() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	hud.setup(bridge)
	var detail_label: Label = scene.get_node("%SelectionDetail")
	var cases := [
		{"unit_type": 1, "name": "长枪兵", "expect": "对骑兵 +"},
		{"unit_type": 13, "name": "散兵", "expect": "对弓兵 +"},
		{"unit_type": 20, "name": "冲车", "expect": "对建筑 +"},
	]
	for 案例: Dictionary in cases:
		hud.show_selection([{
			"id": -1, "name": 案例["name"], "hp": 10, "max_hp": 10,
			"kind": bridge.KindUnit, "team": 0, "unit_type": 案例["unit_type"],
			"damage": 10, "armor_melee": 0, "armor_pierce": 0, "armor_siege": 0,
			"range_max": 0, "cooldown": 0, "speed": 0.0, "sight": 0.0,
		}])
		check_true(detail_label.text.contains(案例["expect"]),
			"%s 显示 %s" % [案例["name"], 案例["expect"]])
	scene.queue_free()
	bridge.queue_free()


func _tech_ids(hud: GameHud, player: Dictionary, building_type: int) -> Array:
	var selection: Array = []
	if building_type >= 0:
		selection.append({
			"kind": KIND_BUILDING,
			"team": 0,
			"building_type": building_type,
			"building_state": 1,
		})
	hud._update_research_buttons(player, selection, 0)
	var ids: Array = []
	for child in hud._科技按钮:
		ids.append(int(child.get_meta("tech_id", -999)))
	return ids


func _tech_disabled(hud: GameHud, player: Dictionary, building_type: int, tech_id: int) -> bool:
	var selection: Array = [{
		"kind": KIND_BUILDING,
		"team": 0,
		"building_type": building_type,
		"building_state": 1,
	}]
	hud._update_research_buttons(player, selection, 0)
	for child in hud._科技按钮:
		if int(child.get_meta("tech_id", -999)) == tech_id:
			return child.disabled
	return true


func _build_button(hud: GameHud, building_type: int) -> Button:
	for child in hud._建造按钮:
		if int(child.get_meta("building_type", -1)) == building_type:
			return child
	return null


## 底部 25% 是唯一的常驻 HUD 带：主面板默认/展开态都必须落在带内。
func _hud_band_keeps_panels_inside() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var chat: Control = scene.get_node("Hud/ChatPanel")
	var market: Control = scene.get_node("Hud/MarketPanel")
	var diplomacy: Control = scene.get_node("Hud/DiplomacyPanel")
	check_true(not chat.visible, "chat panel starts collapsed")
	check_true(not market.visible, "market panel starts collapsed")
	check_true(not diplomacy.visible, "diplomacy panel starts collapsed")
	for 已弃用控件: String in ["MarketTargetOption", "MarketResourceOption",
			"MarketTributeAmount", "MarketTributeButton", "MarketTributeHint"]:
		check_true(scene.get_node_or_null("%" + 已弃用控件) == null,
			"market panel has no tribute control: %s" % 已弃用控件)
	check_true(market.find_child("TributeRow", true, false) == null,
		"market panel has no tribute row")
	chat.show()
	market.show()
	diplomacy.show()
	var panel_names := [
		"MinimapPanel", "SelectionPanel", "CommandPanel", "ChatPanel",
		"MarketPanel", "DiplomacyPanel"]
	for resolution: Vector2 in [Vector2(1920, 1080), Vector2(1600, 900), Vector2(1280, 720)]:
		var band_top := resolution.y * 0.75
		for panel_name: String in panel_names:
			var panel: Control = scene.get_node("Hud/%s" % panel_name)
			var top := panel.anchor_top * resolution.y + panel.offset_top
			var bottom := panel.anchor_bottom * resolution.y + panel.offset_bottom
			var left := panel.anchor_left * resolution.x + panel.offset_left
			var right := panel.anchor_right * resolution.x + panel.offset_right
			check_true(top >= band_top - 0.5,
				"%s stays below the band top at %dx%d" % [panel_name, int(resolution.x), int(resolution.y)])
			check_true(bottom <= resolution.y + 0.5,
				"%s stays inside the viewport at %dx%d" % [panel_name, int(resolution.x), int(resolution.y)])
			check_true(bottom > top and right > left,
				"%s keeps a positive rect at %dx%d" % [panel_name, int(resolution.x), int(resolution.y)])
			check_true(left >= 0.0 and right <= resolution.x + 0.5,
				"%s stays inside the viewport width at %dx%d" % [panel_name, int(resolution.x), int(resolution.y)])
	scene.queue_free()


## 顶栏资源条贴左、菜单入口贴右，同一水平行；内容自适应且在最小分辨率下不重叠。
func _顶栏资源条贴左菜单栏贴右() -> void:
	var 场景 := MAIN_SCENE.instantiate()
	add_child(场景)
	var 资源顶栏: Control = 场景.get_node("Hud/资源顶栏")
	var 菜单栏: Control = 场景.get_node("Hud/菜单栏")
	var 通知流: Control = 场景.get_node("Hud/NoticeFeed")
	check_eq(资源顶栏.anchor_left, 0.0, "resource bar anchors to the left edge")
	check_eq(资源顶栏.anchor_right, 0.0, "resource bar grows from the left edge")
	check_eq(菜单栏.anchor_left, 1.0, "menu bar anchors to the right edge")
	check_eq(菜单栏.anchor_right, 1.0, "menu bar stays on the right edge")
	check_eq(菜单栏.grow_horizontal, Control.GROW_DIRECTION_BEGIN, "menu bar grows leftward from the right edge")
	check_eq(菜单栏.offset_left, 菜单栏.offset_right, "menu bar width follows its content")
	check_eq(资源顶栏.offset_top, 菜单栏.offset_top, "resource and menu bars share one horizontal row")
	check_true(菜单栏.offset_top + 菜单栏.get_combined_minimum_size().y <= 通知流.offset_top,
		"notice feed starts below the top bars")
	var 设置 = get_node_or_null("/root/Settings")
	if 设置 != null:
		var 原语言: String = 设置.locale()
		for 语言代码 in ["zh", "en"]:
			设置.set_locale(语言代码)
			var 所需宽度 := 资源顶栏.get_combined_minimum_size().x + 菜单栏.get_combined_minimum_size().x + 48.0
			check_true(所需宽度 <= 1280.0,
				"top bars fit at 1280 width without overlap (%s)" % 语言代码)
		设置.set_locale(原语言)
	场景.queue_free()


## 外交面板：点击顶栏「外交」打开，逐玩家列出队伍与关系，并能向其他玩家进贡。
func _diplomacy_panel_lists_relations_and_tributes() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	bridge.FastForward(3)
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	hud.setup(bridge)
	var panel: Control = scene.get_node("%DiplomacyPanel")
	check_true(not panel.visible, "diplomacy panel starts hidden")
	scene.get_node("Hud/菜单栏/Margin/Row/DiplomacyButton").pressed.emit()
	check_true(panel.visible, "diplomacy button opens the panel")
	check_true(str(hud.外交关系(0, 0)["text"]) == "己方",
		"own player is marked self")
	var initial_relation := int(bridge.PlayerRelation(0, 1))
	var expected_text: String = {0: "盟友", 1: "中立", 2: "敌人"}.get(initial_relation, "未知")
	check_true(str(hud.外交关系(1, 0)["text"]) == expected_text,
		"other player is marked by the simulation relation")
	var 玩家列表: Array = bridge.PlayerStates()
	var 队伍表: Array = bridge.PlayerTeams()
	check_eq(队伍表.size(), 玩家列表.size(), "bridge exposes player-to-team mapping")
	var relations: GridContainer = scene.get_node("%DiplomacyRelations")
	check_eq(relations.get_child_count(), (玩家列表.size() + 1) * 5,
		"diplomacy lists every player with a header")
	var relation_options: Array = []
	for cell in relations.get_children():
		if cell is OptionButton:
			relation_options.append(cell)
	check_eq(relation_options.size(), 玩家列表.size() - 1,
		"every other player has an editable relation option")
	var option: OptionButton = relation_options[0]
	var option_target := int(option.get_meta("player_id", -1))
	check_eq(int(bridge.PlayerRelation(0, option_target)), int(option.get_item_id(option.selected)),
		"relation option starts on the simulation value")
	var requested := [-1, -1]
	hud.diplomacy_relation_requested.connect(func(t: int, r: int) -> void:
		requested[0] = t
		requested[1] = r)
	option.select(0)
	option.item_selected.emit(0)
	check_eq(requested[0], option_target, "relation option emits the selected player")
	check_eq(requested[1], 0, "relation option emits the selected relation")
	var targets: OptionButton = scene.get_node("%DiplomacyTargetOption")
	check_eq(targets.item_count, maxi(玩家列表.size() - 1, 0),
		"tribute targets exclude the local player")
	var amount_spin: SpinBox = scene.get_node("%DiplomacyTributeAmount")
	amount_spin.value = 10.0
	var button: Button = scene.get_node("%DiplomacyTributeButton")
	check_true(not button.disabled, "tribute button enables when resources suffice")
	var target := int(targets.get_item_id(0))
	var before := _player_resource(bridge, target, 0)
	var accepted_before: int = bridge.AcceptedCommands
	var emitted := [-1, -1, -1]
	hud.tribute_requested.connect(func(t: int, r: int, a: int) -> void:
		emitted[0] = t
		emitted[1] = r
		emitted[2] = a)
	hud.tribute_requested.connect(func(t: int, r: int, a: int) -> void: bridge.Tribute(t, r, a))
	button.pressed.emit()
	check_eq(emitted[0], target, "diplomacy tribute emits the selected target")
	check_eq(emitted[2], 10, "diplomacy tribute emits the spin amount")
	bridge.FastForward(3)
	check_true(bridge.AcceptedCommands > accepted_before, "diplomacy tribute reaches the simulation")
	check_eq(_player_resource(bridge, target, 0), before + 7,
		"diplomacy tribute changes the target's snapshot resources after 30% fee")
	# 放在进贡断言之后：结盟可能让两人对局直接判定结束，避免影响前面的资源断言。
	var accepted_before_relation: int = bridge.AcceptedCommands
	bridge.SetDiplomacyRelation(target, 0)
	bridge.FastForward(12)
	check_true(bridge.AcceptedCommands > accepted_before_relation,
		"diplomacy relation change reaches the simulation")
	check_eq(int(bridge.PlayerRelation(0, target)), 0,
		"diplomacy relation change is reflected in the snapshot")
	scene.queue_free()
	bridge.queue_free()


func _player_resource(bridge: GameBridge, team: int, resource: int) -> int:
	var key: String = ["wood", "food", "gold", "stone"][resource]
	for player: Dictionary in bridge.PlayerStates():
		if int(player["team"]) == team:
			return int(player[key])
	return -1


## 小地图必须具备地形 / 军事 / 经济三视图与四种快捷定位按钮。
func _minimap_exposes_mode_and_locate_controls() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var minimap: Control = scene.get_node("%Minimap")
	var 模式按钮: Array[String] = [
		"MapModeTerrainButton", "MapModeMilitaryButton", "MapModeEconomyButton"]
	for 节点名 in 模式按钮:
		var 按钮 := scene.get_node_or_null("%" + 节点名) as Button
		check_true(按钮 != null, "%s exists" % 节点名)
		check_true(按钮 != null and 按钮.toggle_mode, "%s is a toggle" % 节点名)
	var 定位按钮: Array[String] = [
		"LocateTownCenterButton", "LocateIdleVillagerButton", "定位闲置军事", "LocateMilitaryButton",
		"LocatePrevEventButton", "LocateNextEventButton"]
	for 节点名 in 定位按钮:
		check_true(scene.get_node_or_null("%" + 节点名) != null, "%s exists" % 节点名)
	minimap.设置地图模式(MINIMAP.地图模式.经济)
	check_eq(minimap.获取地图模式(), MINIMAP.地图模式.经济, "minimap switches to economy view")
	minimap.设置地图模式(MINIMAP.地图模式.军事)
	check_eq(minimap.获取地图模式(), MINIMAP.地图模式.军事, "minimap switches to military view")
	check_true(minimap.受袭记录() is Array, "minimap exposes attack event history")
	scene.queue_free()


## 闲置军事定位按钮：桥接层筛出本方闲置军事单位，按钮实时显示数量并在无闲置时置灰。
func _minimap_idle_military_button_tracks_count() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	hud.setup(bridge)
	var button := scene.get_node_or_null("%定位闲置军事") as Button
	check_true(button != null, "闲置军事定位按钮存在")
	var 数量: int = bridge.IdleMilitaryIds().size()
	hud._更新闲置军事定位按钮()
	check_true(button.text.contains("(%d)" % 数量), "闲置军事按钮显示实时数量")
	check_eq(button.disabled, 数量 == 0, "闲置军事按钮按数量置灰")
	var empty_bridge := GameBridge.new()
	add_child(empty_bridge)
	hud.setup(empty_bridge)
	hud._更新闲置军事定位按钮()
	check_true(button.disabled, "无闲置军事时按钮置灰")
	bridge.queue_free()
	empty_bridge.queue_free()
	scene.queue_free()


func _聊天快捷键与屏上消息() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var controller = scene.get_node("BattleController")
	var settings = get_node("/root/Settings")
	check_true(InputMap.has_action("chat_open"), "chat hotkey action is registered")
	var 默认键: Array = settings.default_bindings().get("chat_open", [])
	var 绑定回车 := false
	for binding: Dictionary in 默认键:
		if int(binding.get("keycode", 0)) == KEY_ENTER:
			绑定回车 = true
	check_true(绑定回车, "chat hotkey defaults to Enter")
	var panel: Control = scene.get_node("%ChatPanel")
	var input: LineEdit = scene.get_node("%ChatInput")
	check_true(not panel.visible, "chat panel starts collapsed")
	controller._on_key(_按键事件(KEY_ENTER))
	check_true(panel.visible, "Enter opens the chat panel")
	check_true(input.has_focus(), "Enter focuses the chat input")
	var camera := scene.get_node("Camera3D") as IsoCamera
	camera.focus = Vector3(10.0, 0.0, 10.0)
	Input.action_press("camera_pan_left")
	camera._process(0.1)
	Input.action_release("camera_pan_left")
	check_true(camera.focus.is_equal_approx(Vector3(10.0, 0.0, 10.0)),
		"focused chat input blocks camera keyboard pan")
	controller._on_key(_按键事件(KEY_ESCAPE))
	check_true(not panel.visible, "Esc closes the chat panel")
	var 屏上消息: Control = scene.get_node("%ChatMessages")
	var 起始数 := 屏上消息.get_child_count()
	hud.push_chat_line("[你][全体] 集结", 0)
	hud.push_chat_line("[你][队伍] 北面", 1)
	check_eq(屏上消息.get_child_count(), 起始数 + 2, "new chat appears on screen without opening the panel")
	var 队伍消息 := 屏上消息.get_child(屏上消息.get_child_count() - 1) as Label
	check_true(队伍消息 != null and 队伍消息.get_theme_color("font_color") == Color("5dade2"),
		"team chat uses the team color")
	var log: RichTextLabel = scene.get_node("%ChatLog")
	check_true(log.get_parsed_text().contains("北面"), "chat log still records every message")
	scene.queue_free()


func _按键事件(keycode: int) -> InputEventKey:
	var event := InputEventKey.new()
	event.physical_keycode = keycode
	event.keycode = keycode
	event.pressed = true
	return event
