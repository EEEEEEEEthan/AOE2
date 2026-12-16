class_name MatchSetupDialog
extends Control
## 对局设置：地图类型/尺寸、难度、种子、胜利条件、起始资源与时代，以及玩家人数、
## 每位玩家的文明与队伍，确认后写入 MatchSetup.config 再交给加载场景开局。
## 文明列表直接读 GameBridge 暴露的 CivilizationCatalog。

signal confirmed
signal cancelled

const 玩家人数候选 := [2, 3, 4, 5, 6, 7, 8]
const 地图类型编号表 := [
	MatchSetup.ARABIA_MAP_TYPE,
	MatchSetup.ISLANDS_MAP_TYPE,
	MatchSetup.BLACK_FOREST_MAP_TYPE,
	MatchSetup.ARENA_MAP_TYPE,
]
const 地图类型名称表 := [
	MatchSetup.ARABIA_MAP_NAME,
	MatchSetup.ISLANDS_MAP_NAME,
	MatchSetup.BLACK_FOREST_MAP_NAME,
	MatchSetup.ARENA_MAP_NAME,
]
const 难度名称表 := SettingsStore.DIFFICULTY_LABELS
## 胜利条件选项：首项「标准（全部）」取后端 MatchConfig.Standard 掩码，
## 其余各项来自后端可达集合（见 MatchSetup.可达胜利条件），与多人大厅保持同一份定义。
## 地图尺寸/起始资源/起始时代的档位直接复用 MatchSetup 常量，避免两处漂移。

var _可选文明编号: PackedInt32Array = PackedInt32Array()
var _可选文明名称: PackedStringArray = PackedStringArray()
var _胜利规则表: Array[int] = []
var _文明选择: PackedInt32Array = PackedInt32Array([-1, -1, -1, -1, -1, -1, -1, -1])
var _队伍选择: PackedInt32Array = PackedInt32Array([0, 1, 2, 3, 4, 5, 6, 7])
## 每位玩家所选颜色，存 PlayerColors.DEFAULT_TEAMS 的下标，默认按座位取同序默认色。
var _玩家颜色选择: PackedInt32Array = PackedInt32Array([0, 1, 2, 3, 4, 5, 6, 7])
var _玩家人数选项: OptionButton
var _游戏模式选项: OptionButton
var _地图类型选项: OptionButton
var _地图尺寸选项: OptionButton
var _难度选项: OptionButton
var _种子输入: LineEdit
var _胜利条件选项: OptionButton
var _起始资源选项: OptionButton
var _起始时代选项: OptionButton
var _可见性选项: OptionButton
var _人口上限选项: OptionButton
var _游戏速度: OptionButton
var _全科技勾选: CheckButton
var _文明行容器: VBoxContainer


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_可选文明名称 = _读取可选文明()
	_胜利规则表.assign([MatchSetup.standard_victory_rules()] + MatchSetup.可达胜利条件())
	_读取默认选择()
	_构建界面()
	_重建文明行()


func _设置存储() -> SettingsStore:
	return get_node("/root/Settings") as SettingsStore


func _读取可选文明() -> PackedStringArray:
	_可选文明编号 = PackedInt32Array()
	var names := PackedStringArray()
	var probe := GameBridge.new()
	for 条目: Dictionary in probe.可选文明列表():
		_可选文明编号.append(int(条目["id"]))
		names.append(str(条目["name"]))
	probe.free()
	return names


func _读取默认选择() -> void:
	var civs: PackedInt32Array = MatchSetup.config.get("civ_ids", PackedInt32Array())
	for index in mini(civs.size(), _文明选择.size()):
		_文明选择[index] = civs[index]
	var teams: PackedInt32Array = MatchSetup.config.get("player_teams", PackedInt32Array())
	for index in mini(teams.size(), _队伍选择.size()):
		_队伍选择[index] = teams[index]
	var colors: PackedInt32Array = MatchSetup.config.get("玩家颜色", PackedInt32Array())
	for index in mini(colors.size(), _玩家颜色选择.size()):
		_玩家颜色选择[index] = clampi(colors[index], 0, PlayerColors.MAX_PLAYERS - 1)


func _构建界面() -> void:
	var dim := ColorRect.new()
	dim.name = "Dim"
	dim.color = Color(0, 0, 0, 0.72)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(dim)

	var center := CenterContainer.new()
	center.name = "Center"
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(center)

	var panel := PanelContainer.new()
	panel.name = "Panel"
	panel.custom_minimum_size = Vector2(520, 0)
	var panel_style := StyleBoxFlat.new()
	panel_style.bg_color = Color(0.1, 0.12, 0.16, 1.0)
	panel_style.set_corner_radius_all(8)
	panel.add_theme_stylebox_override("panel", panel_style)
	center.add_child(panel)

	var margin := MarginContainer.new()
	margin.name = "Margin"
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 20)
	panel.add_child(margin)

	var content := VBoxContainer.new()
	content.name = "Content"
	content.add_theme_constant_override("separation", 10)
	margin.add_child(content)

	var title := Label.new()
	_设置存储().bind_text(title, "对局设置")
	title.add_theme_font_size_override("font_size", 24)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	content.add_child(title)

	_游戏模式选项 = _选项行(content, "游戏模式", "GameModeRow", "GameModeOption", MatchSetup.GAME_MODE_NAMES)
	_游戏模式选项.select(_匹配下标(MatchSetup.GAME_MODES, int(MatchSetup.config.get("game_mode", MatchSetup.GAME_MODE_STANDARD))))
	_游戏模式选项.item_selected.connect(_当游戏模式选择)
	_地图类型选项 = _选项行(content, "地图类型", "MapTypeRow", "MapTypeOption", 地图类型名称表)
	_地图类型选项.select(_匹配下标(地图类型编号表, int(MatchSetup.config.get("map_type", MatchSetup.ARABIA_MAP_TYPE))))
	_地图尺寸选项 = _选项行(content, "地图尺寸", "MapSizeRow", "MapSizeOption", MatchSetup.MAP_SIZE_NAMES)
	_地图尺寸选项.select(_尺寸下标())
	_难度选项 = _选项行(content, "AI 难度", "DifficultyRow", "DifficultyOption", 难度名称表)
	_难度选项.select(clampi(int(MatchSetup.config.get("ai_difficulty", 2)), 0, 难度名称表.size() - 1))
	_种子输入 = _种子行(content)
	_胜利条件选项 = _选项行(content, "胜利条件", "VictoryRow", "VictoryOption",
			["标准（全部）"] + MatchSetup.可达胜利条件名称())
	_胜利条件选项.select(_匹配下标(_胜利规则表, int(MatchSetup.config.get("victory_rules", MatchSetup.standard_victory_rules()))))
	_起始资源选项 = _选项行(content, "起始资源", "ResourcesRow", "ResourcesOption", MatchSetup.STARTING_RESOURCE_NAMES)
	_起始资源选项.select(_资源下标())
	_起始时代选项 = _选项行(content, "起始时代", "AgeRow", "AgeOption", MatchSetup.STARTING_AGE_NAMES)
	_起始时代选项.select(maxi(MatchSetup.起始时代下标(int(MatchSetup.config.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))), 0))
	_可见性选项 = _选项行(content, "显示地图", "VisibilityRow", "VisibilityOption", MatchSetup.VISIBILITY_NAMES)
	_可见性选项.select(maxi(MatchSetup.显示地图下标(int(MatchSetup.config.get("visibility", MatchSetup.VISIBILITY_NORMAL))), 0))
	_人口上限选项 = _选项行(content, "人口上限", "PopulationCapRow", "PopulationCapOption", MatchSetup.人口上限档位)
	_人口上限选项.select(_匹配下标(MatchSetup.人口上限档位, int(MatchSetup.config.get("population_cap", MatchSetup.默认人口上限))))
	_游戏速度 = _选项行(content, "游戏速度", "游戏速度行", "游戏速度选项", SettingsStore.GAME_SPEED_LABELS)
	_游戏速度.select(MatchSetup.游戏速度下标())
	var 全科技行 := HBoxContainer.new()
	全科技行.name = "全科技行"
	全科技行.add_theme_constant_override("separation", 8)
	content.add_child(全科技行)
	_全科技勾选 = CheckButton.new()
	_全科技勾选.name = "全科技勾选"
	_设置存储().bind_text(_全科技勾选, "全科技")
	_全科技勾选.set_pressed_no_signal(bool(MatchSetup.config.get("all_techs", false)))
	全科技行.add_child(_全科技勾选)

	var count_row := HBoxContainer.new()
	count_row.name = "PlayerCountRow"
	count_row.add_theme_constant_override("separation", 8)
	content.add_child(count_row)
	var count_label := Label.new()
	_设置存储().bind_text(count_label, "玩家人数")
	count_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	count_row.add_child(count_label)
	_玩家人数选项 = OptionButton.new()
	_玩家人数选项.name = "PlayerCountOption"
	for count: int in 玩家人数候选:
		_玩家人数选项.add_item(tr("%d 人") % count)
	_玩家人数选项.select(clampi(int(MatchSetup.config.get("player_count", 2)) - 玩家人数候选[0], 0, 玩家人数候选.size() - 1))
	_玩家人数选项.item_selected.connect(_当玩家人数选择)
	count_row.add_child(_玩家人数选项)

	var civ_title := Label.new()
	_设置存储().bind_text(civ_title, "文明与队伍")
	content.add_child(civ_title)

	_文明行容器 = VBoxContainer.new()
	_文明行容器.name = "CivRows"
	_文明行容器.add_theme_constant_override("separation", 8)
	content.add_child(_文明行容器)

	var button_row := HBoxContainer.new()
	button_row.name = "ButtonRow"
	button_row.alignment = BoxContainer.ALIGNMENT_END
	button_row.add_theme_constant_override("separation", 8)
	content.add_child(button_row)
	var cancel := Button.new()
	cancel.name = "CancelButton"
	_设置存储().bind_text(cancel, "取消")
	cancel.pressed.connect(_当取消按下)
	button_row.add_child(cancel)
	var start := Button.new()
	start.name = "StartButton"
	_设置存储().bind_text(start, "开始对局")
	start.pressed.connect(_当确认按下)
	button_row.add_child(start)


func _选项行(content: VBoxContainer, label_text: String, row_name: String, option_name: String,
		items: Array) -> OptionButton:
	var row := HBoxContainer.new()
	row.name = row_name
	row.add_theme_constant_override("separation", 8)
	content.add_child(row)
	var label := Label.new()
	_设置存储().bind_text(label, label_text)
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(label)
	var option := OptionButton.new()
	option.name = option_name
	for item in items:
		option.add_item(tr(str(item)))
	row.add_child(option)
	return option


func _种子行(content: VBoxContainer) -> LineEdit:
	var row := HBoxContainer.new()
	row.name = "SeedRow"
	row.add_theme_constant_override("separation", 8)
	content.add_child(row)
	var label := Label.new()
	_设置存储().bind_text(label, "种子")
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(label)
	var edit := LineEdit.new()
	edit.name = "SeedEdit"
	edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	edit.text = str(int(MatchSetup.config.get("seed", MatchSetup.DEFAULT_SEED)))
	row.add_child(edit)
	var randomize_button := Button.new()
	randomize_button.name = "RandomSeedButton"
	_设置存储().bind_text(randomize_button, "随机")
	randomize_button.pressed.connect(_当随机种子按下)
	row.add_child(randomize_button)
	return edit


func _重建文明行() -> void:
	for child in _文明行容器.get_children():
		_文明行容器.remove_child(child)
		child.queue_free()
	var player_count: int = 玩家人数候选[_玩家人数选项.selected]
	for player in player_count:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		var label := Label.new()
		label.name = "玩家标签"
		label.text = _颜色名称(player)
		label.custom_minimum_size = Vector2(72, 0)
		row.add_child(label)
		var 颜色按钮 := OptionButton.new()
		颜色按钮.name = "颜色选项"
		颜色按钮.custom_minimum_size = Vector2(72, 0)
		for 颜色下标 in PlayerColors.DEFAULT_TEAMS.size():
			颜色按钮.add_item(tr(str(PlayerColors.DEFAULT_TEAMS[颜色下标]["name"])), 颜色下标)
		颜色按钮.select(clampi(_玩家颜色选择[player], 0, PlayerColors.DEFAULT_TEAMS.size() - 1))
		颜色按钮.item_selected.connect(_当颜色选择.bind(player))
		row.add_child(颜色按钮)
		var civ := OptionButton.new()
		civ.name = "CivOption"
		civ.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		civ.add_item(tr("随机"), MatchSetup.随机文明)
		for 文明下标 in _可选文明名称.size():
			civ.add_item(_可选文明名称[文明下标], _可选文明编号[文明下标])
		civ.select(_文明下标(civ, _文明选择[player]))
		civ.item_selected.connect(_当文明选择.bind(player, civ))
		row.add_child(civ)
		var team := OptionButton.new()
		team.name = "TeamOption"
		team.custom_minimum_size = Vector2(96, 0)
		for team_index in player_count:
			team.add_item(tr("队伍 %d") % (team_index + 1))
		team.select(clampi(_队伍选择[player], 0, player_count - 1))
		team.item_selected.connect(_当队伍选择.bind(player))
		row.add_child(team)
		_文明行容器.add_child(row)


func _当游戏模式选择(index: int) -> void:
	var preset: Dictionary = MatchSetup.game_mode_preset(MatchSetup.GAME_MODES[index])
	_起始资源选项.select(int(preset["资源档位"]))
	_起始时代选项.select(maxi(MatchSetup.起始时代下标(int(preset["起始时代"])), 0))
	var victory_value := int(preset["胜利条件"])
	_胜利条件选项.select(0 if victory_value < 0 else _匹配下标(_胜利规则表, victory_value))


func _当玩家人数选择(_index: int) -> void:
	_重建文明行()


func _当文明选择(index: int, player: int, option: OptionButton) -> void:
	_文明选择[player] = option.get_item_id(index)


func _当队伍选择(index: int, player: int) -> void:
	_队伍选择[player] = index


func _当颜色选择(index: int, player: int) -> void:
	_玩家颜色选择[player] = clampi(index, 0, PlayerColors.DEFAULT_TEAMS.size() - 1)
	var row := _文明行容器.get_child(player) as HBoxContainer
	if row == null:
		return
	var label := row.get_node_or_null("玩家标签") as Label
	if label != null:
		label.text = _颜色名称(player)


## 玩家行标题与色块下拉都用所选颜色的名称，未设置时回退该座位默认色。
func _颜色名称(player: int) -> String:
	var 颜色下标 := clampi(_玩家颜色选择[player], 0, PlayerColors.DEFAULT_TEAMS.size() - 1)
	return tr(str(PlayerColors.DEFAULT_TEAMS[颜色下标]["name"]))


func _当随机种子按下() -> void:
	_种子输入.text = str(randi_range(1, 2147483646))


func _当确认按下() -> void:
	var player_count: int = 玩家人数候选[_玩家人数选项.selected]
	MatchSetup.config["player_count"] = player_count
	var civs := PackedInt32Array()
	var teams := PackedInt32Array()
	var 颜色列表 := PackedInt32Array()
	for player in player_count:
		civs.append(_文明选择[player])
		teams.append(clampi(_队伍选择[player], 0, player_count - 1))
		颜色列表.append(clampi(_玩家颜色选择[player], 0, PlayerColors.DEFAULT_TEAMS.size() - 1))
	MatchSetup.config["civ_ids"] = civs
	MatchSetup.config["player_teams"] = teams
	MatchSetup.config["玩家颜色"] = 颜色列表
	MatchSetup.config["seed"] = _读取种子值()
	MatchSetup.config["ai_difficulty"] = _难度选项.selected
	MatchSetup.config["victory_rules"] = _胜利规则表[_胜利条件选项.selected]
	var size: Vector2i = MatchSetup.MAP_SIZES[_地图尺寸选项.selected]
	MatchSetup.config["map_width"] = size.x
	MatchSetup.config["map_height"] = size.y
	var resources: Array = MatchSetup.STARTING_RESOURCE_PRESETS[_起始资源选项.selected]
	MatchSetup.config["starting_wood"] = resources[0]
	MatchSetup.config["starting_food"] = resources[1]
	MatchSetup.config["starting_gold"] = resources[2]
	MatchSetup.config["starting_stone"] = resources[3]
	MatchSetup.config["starting_age"] = MatchSetup.STARTING_AGES[_起始时代选项.selected]
	MatchSetup.config["visibility"] = MatchSetup.VISIBILITIES[_可见性选项.selected]
	MatchSetup.config["population_cap"] = MatchSetup.人口上限档位[_人口上限选项.selected]
	MatchSetup.config["game_speed"] = _游戏速度.selected
	MatchSetup.config["game_mode"] = MatchSetup.GAME_MODES[_游戏模式选项.selected]
	MatchSetup.config["all_techs"] = _全科技勾选.button_pressed
	if String(MatchSetup.config.get("map_path", "")).is_empty():
		MatchSetup.config["map_type"] = 地图类型编号表[_地图类型选项.selected]
		MatchSetup.config["map_name"] = 地图类型名称表[_地图类型选项.selected]
	confirmed.emit()
	queue_free()


func _当取消按下() -> void:
	cancelled.emit()
	queue_free()


func _读取种子值() -> int:
	var text := _种子输入.text.strip_edges()
	if text.is_valid_int():
		return text.to_int()
	return MatchSetup.DEFAULT_SEED


## 地图尺寸回显下标，未知档位回退「中」档（与既有行为一致）。
func _尺寸下标() -> int:
	var index := MatchSetup.尺寸下标(
		int(MatchSetup.config.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
		int(MatchSetup.config.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT)))
	return index if index >= 0 else 1


## 起始资源回显下标，未知档位回退首项（自定义不单独成项，与既有行为一致）。
func _资源下标() -> int:
	return maxi(MatchSetup.起始资源下标(MatchSetup.config), 0)


func _匹配下标(values: Array, target: int) -> int:
	for index in values.size():
		if int(values[index]) == target:
			return index
	return 0


## 按文明 id 反查下拉项下标，未知回退首项「随机」。
func _文明下标(option: OptionButton, 文明编号: int) -> int:
	for index in option.item_count:
		if option.get_item_id(index) == 文明编号:
			return index
	return 0
