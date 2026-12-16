extends RefCounted
## 对话框面板：本局目标与教程目标的懒创建面板，以及玩家列表表格。
## 两个对话框都只在可见时刷新，避免常驻开销。

const AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]
const 玩家列表列名 := ["玩家", "文明", "总分", "军事", "经济", "科技", "时代", "击杀", "损失", "采集", "延迟", "状态"]

var _hud
var _objectives_dialog: AcceptDialog
var _objectives_text: RichTextLabel
var 玩家列表对话框: AcceptDialog
var 玩家列表表格: GridContainer
var 玩家列表单元格: Array[Label] = []
var 玩家列表行数 = -1


func _init(hud) -> void:
	_hud = hud


## 30 tick = 1 秒，显示 m:ss。
static func 格式化时间(tick: int) -> String:
	var seconds = int(tick / 30)
	return "%d:%02d" % [seconds / 60, seconds % 60]


func 目标可见() -> bool:
	return _objectives_dialog != null and _objectives_dialog.visible


func 玩家列表可见() -> bool:
	return 玩家列表对话框 != null and 玩家列表对话框.visible


func 打开目标() -> void:
	_ensure_objectives_dialog()
	刷新目标()
	_objectives_dialog.popup_centered(Vector2i(560, 500))


## 目标面板：懒创建一次，之后每帧仅在可见时刷新，避免常驻开销。
func _ensure_objectives_dialog() -> void:
	if _objectives_dialog != null:
		return
	_objectives_dialog = AcceptDialog.new()
	_objectives_dialog.title = tr("目标")
	_objectives_dialog.min_size = Vector2i(560, 500)
	_objectives_text = RichTextLabel.new()
	_objectives_text.bbcode_enabled = true
	_objectives_text.scroll_active = true
	_objectives_text.fit_content = false
	_objectives_text.custom_minimum_size = Vector2(520, 440)
	_objectives_dialog.add_child(_objectives_text)
	_hud.add_child(_objectives_dialog)


func 刷新目标() -> void:
	if _objectives_text != null:
		_objectives_text.text = _objectives_body()


func 打开玩家列表() -> void:
	确保玩家列表对话框()
	刷新玩家列表()
	玩家列表对话框.popup_centered(Vector2i(980, 420))


## 玩家列表：懒创建一次，仅在可见时按 tick 刷新，复用 GameBridge.PlayerStates() 的实时数据。
func 确保玩家列表对话框() -> void:
	if 玩家列表对话框 != null:
		return
	玩家列表对话框 = AcceptDialog.new()
	玩家列表对话框.title = tr("玩家列表")
	玩家列表对话框.min_size = Vector2i(980, 420)
	var 外边距 = MarginContainer.new()
	外边距.add_theme_constant_override("margin_left", 16)
	外边距.add_theme_constant_override("margin_top", 12)
	外边距.add_theme_constant_override("margin_right", 16)
	外边距.add_theme_constant_override("margin_bottom", 12)
	玩家列表表格 = GridContainer.new()
	玩家列表表格.columns = 玩家列表列名.size()
	玩家列表表格.add_theme_constant_override("h_separation", 22)
	玩家列表表格.add_theme_constant_override("v_separation", 8)
	外边距.add_child(玩家列表表格)
	玩家列表对话框.add_child(外边距)
	_hud.add_child(玩家列表对话框)


func 刷新玩家列表() -> void:
	if 玩家列表表格 == null:
		return
	var 列表 = 排序后的玩家列表()
	if 列表.size() != 玩家列表行数:
		重建玩家列表表格()
	填充玩家列表表格(列表)


## 表头 + 每玩家一行，单元格按列号决定对齐；行数变化时重建，其余每 tick 仅改文字与颜色。
func 重建玩家列表表格() -> void:
	玩家列表行数 = 排序后的玩家列表().size()
	for 单元格: Label in 玩家列表单元格:
		单元格.free()
	玩家列表单元格.clear()
	for 列号 in 玩家列表列名.size():
		var 单元格 = _新建玩家列表单元格(列号, true)
		单元格.text = tr(玩家列表列名[列号])
		玩家列表表格.add_child(单元格)
		玩家列表单元格.append(单元格)
	for _行号 in 玩家列表行数:
		for 列号 in 玩家列表列名.size():
			var 单元格 = _新建玩家列表单元格(列号, false)
			玩家列表表格.add_child(单元格)
			玩家列表单元格.append(单元格)


func _新建玩家列表单元格(列号: int, 是表头: bool) -> Label:
	var 单元格 = Label.new()
	单元格.custom_minimum_size = Vector2(0, 24)
	单元格.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT if 列号 == 0 else HORIZONTAL_ALIGNMENT_RIGHT
	if 是表头:
		单元格.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		单元格.add_theme_font_size_override("font_size", 15)
		单元格.add_theme_color_override("font_color", Color(0.85, 0.88, 0.95))
		return 单元格
	if 列号 == 0 or 列号 == 1 or 列号 == 6 or 列号 == 玩家列表列名.size() - 1:
		单元格.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT
	return 单元格


func 填充玩家列表表格(列表: Array) -> void:
	var 我的队伍 = int(_hud._bridge.MyTeam)
	var 延迟表 := _延迟表()
	for 行号 in 列表.size():
		var 玩家: Dictionary = 列表[行号]
		var 队伍 = int(玩家.get("team", -1))
		var 是己方 = 队伍 == 我的队伍
		var 名称 = str(玩家.get("name", PlayerColors.name_of(队伍))) + (tr("（你）") if 是己方 else "")
		var 文明名称 = tr(str(玩家.get("civ_name", "通用")))
		var 时代编号 = int(玩家.get("age", 0))
		var 时代文本: String = tr(AGE_NAMES[时代编号]) if 时代编号 >= 0 and 时代编号 < AGE_NAMES.size() else tr("未知时代")
		var 单元格文本 = [
			名称,
			文明名称,
			str(int(玩家.get("score", 0))),
			str(int(玩家.get("score_military", 0))),
			str(int(玩家.get("score_economy", 0))),
			str(int(玩家.get("score_tech", 0))),
			时代文本,
			str(int(玩家.get("kills", 0))),
			str(int(玩家.get("losses", 0))),
			str(int(玩家.get("gathered", 0))),
			_延迟文本(玩家, 延迟表),
			_玩家状态文本(玩家),
		]
		for 列号 in 单元格文本.size():
			var 标签 = 玩家列表单元格[(行号 + 1) * 玩家列表列名.size() + 列号]
			标签.text = 单元格文本[列号]
			标签.remove_theme_color_override("font_color")
			if 列号 == 0:
				标签.add_theme_color_override("font_color", PlayerColors.color_of(队伍))
			elif 是己方:
				标签.add_theme_color_override("font_color", Color(1.0, 0.85, 0.4))


## 按总分降序、同分按队伍号升序，保证表格顺序稳定；己方行的名称标注「你」。
func 排序后的玩家列表() -> Array:
	if _hud._bridge == null:
		return []
	var 列表: Array = _hud._bridge.PlayerStates().duplicate()
	列表.sort_custom(func(左: Dictionary, 右: Dictionary) -> bool:
		var 左分 = int(左.get("score", 0))
		var 右分 = int(右.get("score", 0))
		if 左分 == 右分:
			return int(左.get("team", 0)) < int(右.get("team", 0))
		return 左分 > 右分)
	return 列表


## 以队伍号索引的延迟快照；单人局为空。
func _延迟表() -> Dictionary:
	var 表 := {}
	if not _hud._bridge.IsMultiplayer:
		return 表
	for 条目: Dictionary in _hud._bridge.玩家延迟():
		表[int(条目["seat"])] = 条目
	return 表


## 延迟列：单人局显示「本地」，联机局按服务器广播显示 ping、连接中、掉线或电脑。
func _延迟文本(玩家: Dictionary, 延迟表: Dictionary) -> String:
	var 队伍 := int(玩家.get("team", -1))
	if not _hud._bridge.IsMultiplayer:
		return tr("本地")
	if not 延迟表.has(队伍):
		return tr("掉线")
	var 条目: Dictionary = 延迟表[队伍]
	var 往返 := int(条目["rtt_ms"])
	if 往返 == -2:
		return tr("电脑")
	if not bool(条目["online"]):
		return tr("掉线")
	if 往返 < 0:
		return tr("连接中")
	if 队伍 == int(_hud._bridge.MyTeam):
		return tr("本地 %d ms") % 往返
	return "%d ms" % 往返


func _玩家状态文本(玩家: Dictionary) -> String:
	if int(玩家.get("winner", 0)) != 0:
		return tr("获胜")
	if int(玩家.get("defeated", 0)) != 0:
		return tr("已淘汰")
	return tr("存活")


func _objectives_body() -> String:
	if _hud._bridge == null:
		return tr("尚无对局数据。")
	if _hud._bridge.HasTutorial:
		return _tutorial_objectives_body()
	if _hud._bridge.HasCampaign:
		return _campaign_objectives_body()
	var rules: Dictionary = _hud._bridge.MatchRules()
	var players: Array = _hud._bridge.PlayerStates()
	if rules.is_empty() or players.is_empty():
		return tr("对局尚未开始。")
	var mask = int(rules.get("rule_mask", 0))
	var tick = int(rules.get("tick", 0))
	var lines: Array = []
	lines.append("[b][font_size=20]%s[/font_size][/b]" % tr("本局目标"))
	lines.append(tr("游戏时间：%s") % 格式化时间(tick))
	var winner_team = int(rules.get("winner_team", -1))
	if winner_team >= 0:
		lines.append(tr("%s已获胜") % _team_label(winner_team))
	lines.append("")
	if mask == 0:
		lines.append(tr("本局未启用胜利条件。"))
		return "\n".join(lines)
	if (mask & 1) != 0:
		lines.append_array(_conquest_lines(players))
		lines.append("")
	if (mask & 2) != 0:
		lines.append_array(_regicide_lines(players))
		lines.append("")
	if (mask & 4) != 0:
		lines.append_array(_hold_lines(players, tr("奇观"), tr("建成奇观并守住"), int(rules.get("wonder_hold_ticks", 0)), "wonder_hold"))
		lines.append("")
	if (mask & 8) != 0:
		lines.append_array(_hold_lines(players, tr("圣物"), tr("集齐全部圣物并守住"), int(rules.get("relic_hold_ticks", 0)), "relic_hold"))
		lines.append("")
	if (mask & 16) != 0:
		lines.append_array(_score_lines(players, tick, int(rules.get("score_tick_limit", 0))))
	return "\n".join(lines)


## 教程局展示脚本目标清单：已完成的打勾，未完成的标注当前进度。
func _tutorial_objectives_body() -> String:
	var lines: Array = []
	lines.append("[b][font_size=20]%s[/font_size][/b]" % _hud._bridge.TutorialTitle)
	lines.append("")
	for objective: Dictionary in _hud._bridge.TutorialObjectives():
		var done: bool = bool(objective["done"])
		var mark = "[color=#7fd67f][b]✓[/b][/color]" if done else "•"
		var text = str(objective["text"])
		if done:
			lines.append("%s %s" % [mark, text])
		else:
			var shown: int = mini(int(objective["progress"]), int(objective["target"]))
			lines.append(tr("%s %s（%d / %d）") % [mark, text, shown, int(objective["target"])])
	lines.append("")
	lines.append(tr("达成全部目标即获得胜利，城镇中心被摧毁则失败。"))
	return "\n".join(lines)


## 战役关卡展示剧本目标与实时进度：计时类目标按 m:ss 显示，其余按计数显示；下方显示最新触发提示。
func _campaign_objectives_body() -> String:
	var lines: Array = []
	lines.append("[b][font_size=20]%s[/font_size][/b]" % _hud._bridge.CampaignTitle)
	lines.append("")
	for objective: Dictionary in _hud._bridge.CampaignObjectives():
		var done: bool = bool(objective["done"])
		var mark = "[color=#7fd67f][b]✓[/b][/color]" if done else "•"
		var text = str(objective["text"])
		if done:
			lines.append("%s %s" % [mark, text])
			continue
		var kind := int(objective["kind"])
		var progress := mini(int(objective["progress"]), int(objective["target"]))
		var target := int(objective["target"])
		if kind == 4 or kind == 5:
			lines.append("%s %s（%s / %s）" % [
				mark, text, 格式化时间(progress), 格式化时间(target)])
		else:
			lines.append("%s %s（%d / %d）" % [mark, text, progress, target])
	var hint: String = _hud._bridge.CampaignHint
	if not hint.is_empty():
		lines.append("")
		lines.append("[color=#f0d27f]%s：%s[/color]" % [tr("提示"), hint])
	lines.append("")
	lines.append(tr("达成全部目标即获得胜利，城镇中心被摧毁则失败。"))
	return "\n".join(lines)


func _team_label(team: int) -> String:
	var color: String = PlayerColors.color_of(team).to_html(false)
	return "[color=#%s][b]%s[/b][/color]" % [color, PlayerColors.name_of(team)]


func _conquest_lines(players: Array) -> Array:
	var alive: Array = []
	for player in players:
		if int(player.get("defeated", 0)) == 0:
			alive.append(_team_label(int(player["team"])))
	var lines: Array = ["[b]%s[/b]%s%s" % [tr("征服"), tr("："), tr("消灭所有敌方单位与建筑")]]
	lines.append(tr("存活 %d / %d：%s") % [
		alive.size(), players.size(), tr("、").join(alive) if not alive.is_empty() else tr("无"),
	])
	return lines


func _regicide_lines(players: Array) -> Array:
	var lines: Array = ["[b]%s[/b]%s%s" % [tr("弑君"), tr("："), tr("消灭敌方国王")]]
	for player in players:
		var status = tr("无国王")
		if int(player.get("defeated", 0)) != 0:
			status = tr("已出局")
		elif int(player.get("king_alive", 0)) != 0:
			status = tr("国王存活")
		elif int(player.get("had_king", 0)) != 0:
			status = tr("国王阵亡")
		lines.append("%s：%s" % [_team_label(int(player["team"])), status])
	return lines


func _hold_lines(players: Array, title: String, rule: String, threshold: int, key: String) -> Array:
	var lines: Array = ["[b]%s[/b]：%s %s" % [title, rule, 格式化时间(threshold)]]
	var any = false
	for player in players:
		var hold = int(player.get(key, 0))
		if hold <= 0:
			continue
		any = true
		var percent = int(100.0 * float(hold) / float(max(threshold, 1)))
		lines.append(tr("%s：已坚持 %s（%d%%）") % [_team_label(int(player["team"])), 格式化时间(hold), percent])
	if not any:
		lines.append(tr("暂无队伍达成条件"))
	return lines


func _score_lines(players: Array, tick: int, limit: int) -> Array:
	var lines: Array = ["[b]%s[/b]：%s" % [tr("分数"), tr("限时结束时最高分获胜")]]
	var remaining: int = max(limit - tick, 0)
	lines.append(tr("剩余 %s（总时长 %s）") % [格式化时间(remaining), 格式化时间(limit)])
	for player in players:
		lines.append(tr("%s：%d 分") % [_team_label(int(player["team"])), int(player.get("score", 0))])
	return lines
