extends Control

const DEDICATED_FEATURE := "dedicated_server"
const SERVER_ARGUMENT := "--server"
const LOADING_SCENE := "res://presentation/loading.tscn"
const DEFAULT_PORT := 27015
const SCORE_TABLE_HEADERS := ["玩家", "文明", "总分", "军事", "经济", "科技", "击杀", "损失", "采集", "存活", "状态"]
const REASON_NAMES := {
	-1: "无",
	0: "征服",
	1: "弑君",
	2: "奇观",
	3: "圣物",
	4: "分数",
	5: "投降",
	6: "平局",
	7: "教程完成",
	8: "战役",
}

var bridge: GameBridge
var _last_tick := -1
var _result_built_tick := -1
var _result_hidden := false
var _profile_recorded := false
var _分数分类按钮组 := ButtonGroup.new()
var _观战面板: PanelContainer
var _观战视角选项: OptionButton
var _观战迷雾开关: CheckButton


func _ready() -> void:
	var 设置 := get_node_or_null("/root/Settings") as SettingsStore
	if 设置 != null:
		设置.绑定静态文案(self)
	bridge = GameBridge.new()
	add_child(bridge)
	%PauseMenu.restart_requested.connect(_on_restart_requested)
	%ResultPanel.hide()
	%ReopenButton.hide()
	if _is_dedicated():
		%TechTreeButton.hide()
		bridge.StartDedicatedServer(_server_port())
		return
	if MatchSetup.has_network():
		_adopt_network_match()
		return
	if MatchSetup.has_prepared():
		_adopt_prepared_match()
		return
	if MatchSetup.has_pending_save():
		_加载待读存档()
		%WorldView.build_terrain(bridge)
		_完成设置()
		return
	_start_session()
	%WorldView.build_terrain(bridge)
	_完成设置()


## 主菜单「读取存档」：桥接恢复对局后直接进入，不推进模拟。
func _加载待读存档() -> void:
	var path := MatchSetup.take_pending_save()
	# 读档不经过对局设置对话框，速度回退到选项里的全局默认，保持既有行为。
	MatchSetup.config["game_speed"] = MatchSetup.全局默认游戏速度下标()
	if bridge.LoadMatch(path):
		# 存档若已是结束局，原局早该记过一次，读档不再重复累加。
		_profile_recorded = bridge.MatchEnded()
		return
	%UnavailableDialog.dialog_text = tr("读取存档失败：%s") % bridge.LastMatchError
	%UnavailableDialog.popup_centered()
	_start_session()


## 大厅已连上服务器，本机只消费快照渲染与转发指令。
func _adopt_network_match() -> void:
	bridge.AdoptMultiplayer(MatchSetup.take_network())
	if bridge.TerrainWidth > 0:
		%WorldView.build_terrain(bridge)
	_完成设置()


## 加载场景已生成对局与地形，这里直接接管，避免再次同步建图黑屏。
func _adopt_prepared_match() -> void:
	var prepared_bridge := MatchSetup.take_bridge() as GameBridge
	var prepared_world := MatchSetup.take_world() as WorldView
	if prepared_bridge == null or prepared_world == null:
		_start_session()
		%WorldView.build_terrain(bridge)
		_完成设置()
		return
	bridge.queue_free()
	bridge = prepared_bridge
	add_child(bridge)
	%WorldView.adopt(prepared_world)
	_完成设置()


func _完成设置() -> void:
	# 不论单人还是联机都先清上一局自定义配色，避免单人选色残留到多人对局。
	PlayerColors.重置自定义()
	if not bridge.IsMultiplayer:
		_应用玩家颜色()
	_apply_player_profiles()
	_应用默认游戏速度()
	%WorldView.刷新(bridge)
	%BattleController.setup(bridge)
	%PauseMenu.setup(bridge)
	_last_tick = bridge.ClientTick()
	if bridge.是否观战者:
		_构建观战视角面板()
	if bridge.HasTutorial or bridge.是否战役:
		(get_node("Hud") as GameHud).open_objectives()


## 联机观战者的视角切换面板：全图或指定玩家视角，配合迷雾开关向服务器请求裁剪快照。
func _构建观战视角面板() -> void:
	if _观战面板 != null:
		return
	_观战面板 = PanelContainer.new()
	_观战面板.name = "观战视角面板"
	_观战面板.position = Vector2(16, 92)
	var 行 := HBoxContainer.new()
	行.add_theme_constant_override("separation", 10)
	_观战面板.add_child(行)
	var 标题 := Label.new()
	标题.text = tr("观战视角")
	行.add_child(标题)
	_观战视角选项 = OptionButton.new()
	_观战视角选项.add_item(tr("观战全图"))
	for 序号 in range(maxi(1, bridge.观战玩家数)):
		_观战视角选项.add_item(tr("玩家 %d") % (序号 + 1))
	_观战视角选项.select(0)
	行.add_child(_观战视角选项)
	_观战迷雾开关 = CheckButton.new()
	_观战迷雾开关.text = tr("显示战争迷雾")
	_观战迷雾开关.set_pressed_no_signal(false)
	行.add_child(_观战迷雾开关)
	get_node("Hud").add_child(_观战面板)
	_观战视角选项.item_selected.connect(_当观战视角选择)
	_观战迷雾开关.toggled.connect(_当观战迷雾切换)


func _当观战视角选择(_视角序号: int) -> void:
	_应用观战视角()


func _当观战迷雾切换(_开启: bool) -> void:
	_应用观战视角()


func _应用观战视角() -> void:
	if not bridge.是否观战者 or _观战视角选项 == null:
		return
	var 玩家 := int(_观战视角选项.selected) - 1
	bridge.设置观战视角(玩家, _观战迷雾开关.button_pressed)


## 单人对局按设置里的「玩家颜色」写入每位玩家的配色；玩家编号即座位下标，
## 单位/建筑、小地图、玩家列表与胜利横幅都从 PlayerColors 取色，因此一处写入即可全局生效。
## 同时把颜色下标记进桥接，供暂停菜单「重新开始」按原设置恢复。
func _应用玩家颜色() -> void:
	var 玩家颜色 := _转整数数组(MatchSetup.config.get("玩家颜色", []))
	for player in 玩家颜色.size():
		var 颜色下标 := clampi(int(玩家颜色[player]), 0, PlayerColors.MAX_PLAYERS - 1)
		PlayerColors.set_color(player, PlayerColors.DEFAULT_TEAMS[颜色下标]["color"])
	bridge.设置玩家颜色(玩家颜色)


## 桥接返回的数值数组在 GDScript 侧可能是 PackedInt64Array，统一收敛成 PackedInt32Array，
## 让重开后的配置与设置界面写入的类型一致，避免强类型赋值报错。
func _转整数数组(值: Variant) -> PackedInt32Array:
	var 结果 := PackedInt32Array()
	if 值 == null:
		return 结果
	for item in 值:
		结果.append(int(item))
	return 结果


## 把本局玩家名同步到全局配色表，让依赖 PlayerColors.name_of 的各地（目标面板、
## 胜利横幅等）与玩家列表共用同一套名称；颜色由 _应用玩家颜色 单独写入。
func _apply_player_profiles() -> void:
	for player: Dictionary in bridge.PlayerStates():
		var team := int(player.get("team", -1))
		var player_name := str(player.get("name", ""))
		if team >= 0 and not player_name.is_empty():
			PlayerColors.设置名称(team, player_name)


## 本地对局采用本局设置里的「游戏速度」，缺失时回退选项里的“默认游戏速度”；
## 联机对局速度由房主决定并落在权威服务器，客户端不再套用本地 time_scale，避免与服务端推进叠加成双倍速。
func _应用默认游戏速度() -> void:
	if bridge.IsMultiplayer:
		return
	(get_node("Hud") as GameHud).apply_default_speed(MatchSetup.游戏速度下标())


func _exit_tree() -> void:
	Engine.time_scale = 1.0


func _start_session() -> void:
	var config: Dictionary = MatchSetup.config
	bridge.StartGeneratedMatchWithVision(
		int(config.get("seed", MatchSetup.DEFAULT_SEED)),
		int(config.get("player_count", MatchSetup.DEFAULT_PLAYER_COUNT)),
		int(config.get("map_type", MatchSetup.ARABIA_MAP_TYPE)),
		int(config.get("ai_difficulty", 2)),
		config.get("civ_ids", PackedInt32Array()),
		int(config.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
		int(config.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT)),
		config.get("player_teams", PackedInt32Array()),
		int(config.get("victory_rules", MatchSetup.standard_victory_rules())),
		int(config.get("starting_wood", MatchSetup.DEFAULT_STARTING_WOOD)),
		int(config.get("starting_food", MatchSetup.DEFAULT_STARTING_FOOD)),
		int(config.get("starting_gold", MatchSetup.DEFAULT_STARTING_GOLD)),
		int(config.get("starting_stone", MatchSetup.DEFAULT_STARTING_STONE)),
		int(config.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE)),
		int(config.get("visibility", MatchSetup.VISIBILITY_NORMAL)),
		int(config.get("population_cap", MatchSetup.默认人口上限)),
		int(config.get("game_mode", MatchSetup.GAME_MODE_STANDARD)),
		bool(config.get("all_techs", false)),
		String(config.get("campaign_mission", "")))


func _process(delta: float) -> void:
	if bridge == null or not bridge.HasSession:
		return
	bridge.Step(delta)
	if bridge.IsRemote and bridge.TerrainWidth > 0 and not %WorldView.is_terrain_ready():
		%WorldView.build_terrain(bridge)
	var tick := bridge.ClientTick()
	if tick != _last_tick:
		_last_tick = tick
		%WorldView.刷新(bridge)
		%BattleController.刷新()
	_refresh_result()


func _refresh_result() -> void:
	if not bridge.MatchEnded():
		%ResultPanel.hide()
		%ReopenButton.hide()
		_result_built_tick = -1
		_result_hidden = false
		_设置对局界面可见(true)
		return
	%SaveReplayButton.visible = bridge.CanSaveReplay
	if not bridge.IsReplay and bridge.CanSaveReplay:
		var saved: String = str(bridge.SaveReplayIfNeeded())
		if not saved.is_empty() and %SaveReplayButton.text != tr("本局录像已保存"):
			%SaveReplayButton.text = tr("本局录像已保存")
	if _result_built_tick != bridge.MatchEndTick():
		_result_built_tick = bridge.MatchEndTick()
		_result_hidden = false
		_build_result()
	%ResultPanel.visible = not _result_hidden
	%ReopenButton.visible = _result_hidden


## 结算期间隐藏会误操作的建造/生产 HUD；对局仍在进行时恢复。
func _设置对局界面可见(可见状态: bool) -> void:
	get_node("Hud/CommandPanel").visible = 可见状态 and not bridge.是否观战者 and not %MarketPanel.visible and not %DiplomacyPanel.visible
	get_node("Hud/MenuBar").visible = 可见状态
	if not 可见状态:
		%MarketPanel.hide()
		%DiplomacyPanel.hide()


func _build_result() -> void:
	_记录对局结果()
	%ResultBannerLabel.text = _result_title()
	var winner := bridge.MatchWinnerTeam()
	var banner_color := Color(0.3, 0.34, 0.42, 0.95) if winner < 0 else _team_color(winner)
	var style := StyleBoxFlat.new()
	style.bg_color = banner_color
	style.corner_radius_top_left = 6
	style.corner_radius_top_right = 6
	style.corner_radius_bottom_left = 6
	style.corner_radius_bottom_right = 6
	%ResultBanner.add_theme_stylebox_override("panel", style)
	var panel_style := StyleBoxFlat.new()
	panel_style.bg_color = Color(0.08, 0.1, 0.14, 0.97)
	panel_style.border_color = Color(0.35, 0.4, 0.48, 0.9)
	panel_style.set_border_width_all(2)
	panel_style.set_corner_radius_all(8)
	%ResultPanel.add_theme_stylebox_override("panel", panel_style)
	%ResultDetail.text = tr("胜利条件：%s　结束于第 %d tick") % [
		tr(str(REASON_NAMES.get(bridge.MatchReason(), "未知"))),
		bridge.MatchEndTick(),
	]
	_build_score_table()
	_build_score_chart()
	_report_achievements()
	get_node("Hud/CommandPanel").hide()
	get_node("Hud/MenuBar").hide()
	%MarketPanel.hide()
	%DiplomacyPanel.hide()


func _build_score_table() -> void:
	for child in %ScoreTable.get_children():
		child.free()
	for header in SCORE_TABLE_HEADERS:
		var label := Label.new()
		label.text = tr(header)
		label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		label.add_theme_font_size_override("font_size", 14)
		%ScoreTable.add_child(label)
	for player: Dictionary in bridge.PlayerStates():
		var team: int = player["team"]
		var cells := [
			tr(str(player.get("name", PlayerColors.name_of(team)))),
			tr(str(player.get("civ_name", "通用"))),
			str(player["score"]),
			str(player["score_military"]),
			str(player["score_economy"]),
			str(player["score_tech"]),
			str(player["kills"]),
			str(player["losses"]),
			str(player["gathered"]),
			str(player["participants"]),
			_player_state_text(player),
		]
		for index in cells.size():
			var label := Label.new()
			label.text = str(cells[index])
			label.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT if index == 0 else HORIZONTAL_ALIGNMENT_RIGHT
			if index == 0:
				label.add_theme_color_override("font_color", _team_color(team))
			%ScoreTable.add_child(label)


func _build_score_chart() -> void:
	var samples: Array = []
	for entry in bridge.ScoreTimeline():
		samples.append(entry)
	var end_tick := int(bridge.MatchEndTick())
	var last_tick := int(samples[-1]["tick"]) if not samples.is_empty() else -1
	if last_tick < end_tick:
		var scores: Array = []
		var 军事: Array = []
		var 经济: Array = []
		var 科技: Array = []
		for player: Dictionary in bridge.PlayerStates():
			scores.append(int(player["score"]))
			军事.append(int(player["score_military"]))
			经济.append(int(player["score_economy"]))
			科技.append(int(player["score_tech"]))
		samples.append({
			"tick": end_tick,
			"scores": scores,
			"scores_military": 军事,
			"scores_economy": 经济,
			"scores_tech": 科技,
		})
	var colors: Array = []
	var player_count := bridge.PlayerStates().size()
	for team in player_count:
		colors.append(_team_color(team))
	%ScoreChart.设置序列(samples, player_count, colors, end_tick)
	_构建分数分类按钮()


func _构建分数分类按钮() -> void:
	for child in %ScoreCategoryRow.get_children():
		child.free()
	for 分类 in [["score_total", "总分"], ["score_military", "军事"], ["score_economy", "经济"], ["score_tech", "科技"]]:
		var 按钮 := Button.new()
		按钮.text = tr(str(分类[1]))
		按钮.toggle_mode = true
		按钮.button_group = _分数分类按钮组
		按钮.button_pressed = str(分类[0]) == "score_total"
		按钮.pressed.connect(_选中分数分类.bind(str(分类[0])))
		%ScoreCategoryRow.add_child(按钮)


func _选中分数分类(分类: String) -> void:
	%ScoreChart.设置分类(分类)


func _team_color(team: int) -> Color:
	return PlayerColors.color_of(team)


## 结算时按本局结果评估成就：仅本地单人 / 教程对局可解锁，回放与联机不计入。
## 只在本局结束的那一帧调用一次（由 _build_result 的结束 tick 守卫），避免重复弹窗。
func _report_achievements() -> void:
	var store := get_node_or_null("/root/Achievements") as 成就存储
	if store == null:
		return
	var 本人 := _my_player_state()
	var 新解锁: Array = store.评估对局({
		"允许解锁": not bridge.IsReplay and not bridge.IsMultiplayer,
		"胜利": bridge.MatchWinnerTeam() == bridge.MyTeam,
		"原因": int(bridge.MatchReason()),
		"教程": bridge.HasTutorial,
		"击杀": int(本人.get("kills", 0)),
		"采集": int(本人.get("gathered", 0)),
		"总分": int(本人.get("score", 0)),
		"文明": int(本人.get("civ", -1)),
	})
	if 新解锁.is_empty():
		return
	var 名称列表: Array = []
	for 成就: Dictionary in 新解锁:
		名称列表.append(tr(str(成就["名称"])))
	%AchievementDialog.dialog_text = tr("达成成就：%s") % "、".join(名称列表)
	%AchievementDialog.popup_centered()


func _my_player_state() -> Dictionary:
	for player: Dictionary in bridge.PlayerStates():
		if int(player.get("team", -1)) == bridge.MyTeam:
			return player
	return {}


func _on_continue_spectating_pressed() -> void:
	_hide_result_for_viewing(tr("继续观战中：可自由移动镜头，点击右上角「查看结算」重新打开"))


func _on_view_map_pressed() -> void:
	_hide_result_for_viewing(tr("查看地图中：点击右上角「查看结算」重新打开"))


func _hide_result_for_viewing(message: String) -> void:
	_result_hidden = true
	%ResultPanel.hide()
	%ReopenButton.show()
	%NoticeLabel.text = message


func _on_reopen_result_pressed() -> void:
	_result_hidden = false
	%ReopenButton.hide()
	%ResultPanel.show()


func _on_save_replay_pressed() -> void:
	var saved: String = str(bridge.SaveReplay())
	if saved.is_empty():
		%UnavailableDialog.dialog_text = tr("保存录像失败：%s") % bridge.LastReplayError
		%UnavailableDialog.popup_centered()
		return
	%SaveReplayButton.text = tr("本局录像已保存")
	%NoticeLabel.text = tr("录像已保存，可在主菜单「观看录像」中重放")


func _result_title() -> String:
	var winner := bridge.MatchWinnerTeam()
	if bridge.HasTutorial:
		return tr("教程完成") if winner == bridge.MyTeam else tr("教程失败")
	if bridge.是否战役:
		return tr("胜利") if winner == bridge.MyTeam else tr("失败")
	if winner < 0:
		return tr("平局")
	return tr("%s 胜利") % PlayerColors.name_of(winner)


## 对局结束时把本地/自身玩家一方的结果写进「玩家档案」，每局只记一次。
## 录像不计入统计；读档已结束的局由 _加载待读存档 预先标记跳过，避免重复累加。
func _记录对局结果() -> void:
	if _profile_recorded:
		return
	_profile_recorded = true
	if bridge == null or bridge.IsReplay:
		return
	var 档案 := get_node_or_null("/root/Profile") as 玩家档案
	var 我方: int = bridge.MyTeam
	if 档案 == null or 我方 < 0:
		return
	var 文明名 := "通用"
	for player: Dictionary in bridge.PlayerStates():
		if int(player.get("team", -1)) == 我方:
			文明名 = str(player.get("civ_name", "通用"))
			break
	var 胜利: bool = bridge.MatchWinnerTeam() >= 0 and bridge.MatchWinnerTeam() == 我方
	var 时长秒: int = maxi(0, int(bridge.MatchEndTick())) / 30
	档案.记录对局(文明名, 胜利, 时长秒, _对手难度文本())
	# 仅本地单人战役对局、我方胜利时，把对应战役任务记为已完成，下次进入战役界面回显。
	var 任务id: String = bridge.战役任务编号
	if 胜利 and not 任务id.is_empty() and not bridge.IsMultiplayer:
		档案.记录战役完成(任务id)


## 对手难度取自开局参数快照；联机/录像没有本地难度，回落为「无」。
func _对手难度文本() -> String:
	var 难度 := -1
	var 参数: Dictionary = bridge.RestartConfig
	if not 参数.is_empty():
		难度 = int(参数.get("ai_difficulty", -1))
	else:
		难度 = int(MatchSetup.config.get("ai_difficulty", -1))
	match 难度:
		0:
			return "最易"
		1:
			return "简单"
		2:
			return "普通"
		3:
			return "困难"
		4:
			return "最难"
	return "无"


func _player_state_text(player: Dictionary) -> String:
	if player["winner"] != 0:
		return tr("获胜")
	if player["defeated"] != 0:
		return tr("已淘汰")
	return tr("未获胜")


func _on_tech_tree_pressed() -> void:
	%TechTreeButton.hide()
	%科技树.打开(bridge)


func _on_tech_tree_closed() -> void:
	%TechTreeButton.show()


func _on_surrender_pressed() -> void:
	bridge.Surrender()


func _on_return_to_menu_pressed() -> void:
	get_tree().change_scene_to_file("res://presentation/main_menu.tscn")


## 暂停菜单「重新开始」：按当前对局实际参数重写 MatchSetup.config，
## 再走加载场景同一条生成链路，保证新对局与当前设置一致。
func _on_restart_requested() -> void:
	_写入重开配置()
	MatchSetup.clear()
	MatchSetup.clear_network()
	MatchSetup.take_pending_save()
	get_tree().paused = false
	Engine.time_scale = 1.0
	get_tree().change_scene_to_file(LOADING_SCENE)


func _写入重开配置() -> void:
	var restart: Dictionary = bridge.RestartConfig if bridge != null else {}
	if restart.is_empty():
		return
	var map_path := String(restart.get("map_path", ""))
	var map_name := String(MatchSetup.config.get("map_name", "阿拉伯"))
	if not map_path.is_empty():
		map_name = map_path.get_file().get_basename()
	MatchSetup.config = {
		"seed": int(restart.get("seed", MatchSetup.DEFAULT_SEED)),
		"player_count": int(restart.get("player_count", MatchSetup.DEFAULT_PLAYER_COUNT)),
		"map_type": int(restart.get("map_type", MatchSetup.ARABIA_MAP_TYPE)),
		"map_name": map_name,
		"map_path": map_path,
		"tutorial_id": String(restart.get("tutorial_id", "")),
		"campaign_mission": String(restart.get("campaign_mission", "")),
		"ai_difficulty": int(restart.get("ai_difficulty", 2)),
		"civ_ids": _转整数数组(restart.get("civ_ids", [])),
		"玩家颜色": _转整数数组(restart.get("玩家颜色", [])),
		"map_width": int(restart.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
		"map_height": int(restart.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT)),
		"player_teams": _转整数数组(restart.get("player_teams", [])),
		"victory_rules": int(restart.get("victory_rules", MatchSetup.standard_victory_rules())),
		"starting_wood": int(restart.get("starting_wood", MatchSetup.DEFAULT_STARTING_WOOD)),
		"starting_food": int(restart.get("starting_food", MatchSetup.DEFAULT_STARTING_FOOD)),
		"starting_gold": int(restart.get("starting_gold", MatchSetup.DEFAULT_STARTING_GOLD)),
		"starting_stone": int(restart.get("starting_stone", MatchSetup.DEFAULT_STARTING_STONE)),
		"starting_age": int(restart.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE)),
		"visibility": int(restart.get("visibility", MatchSetup.VISIBILITY_NORMAL)),
		"population_cap": int(restart.get("population_cap", MatchSetup.默认人口上限)),
		"game_mode": int(restart.get("game_mode", MatchSetup.GAME_MODE_STANDARD)),
		"game_speed": MatchSetup.游戏速度下标(),
		"all_techs": bool(restart.get("all_techs", false)),
	}


func _is_dedicated() -> bool:
	return OS.has_feature(DEDICATED_FEATURE) or (SERVER_ARGUMENT in OS.get_cmdline_user_args())


func _server_port() -> int:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--port="):
			return int(argument.trim_prefix("--port="))
	return DEFAULT_PORT
