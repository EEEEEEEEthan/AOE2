class_name MatchSetupDialog
extends Control
## 对局设置：地图类型/尺寸、难度、种子、胜利条件、起始资源与时代，以及玩家人数、
## 每位玩家的文明与队伍，确认后写入 MatchSetup.config 再交给加载场景开局。
## 文明列表直接读 GameBridge 暴露的 CivilizationCatalog。

signal confirmed
signal cancelled

const PLAYER_CHOICES := [2, 3, 4, 5, 6, 7, 8]
const MAP_TYPES := [
	MatchSetup.ARABIA_MAP_TYPE,
	MatchSetup.ISLANDS_MAP_TYPE,
	MatchSetup.BLACK_FOREST_MAP_TYPE,
	MatchSetup.ARENA_MAP_TYPE,
]
const MAP_TYPE_NAMES := [
	MatchSetup.ARABIA_MAP_NAME,
	MatchSetup.ISLANDS_MAP_NAME,
	MatchSetup.BLACK_FOREST_MAP_NAME,
	MatchSetup.ARENA_MAP_NAME,
]
const DIFFICULTY_NAMES := SettingsStore.DIFFICULTY_LABELS
## 胜利条件选项：首项「标准（全部）」取后端 MatchConfig.Standard 掩码，
## 其余各项来自后端可达集合（见 MatchSetup.可达胜利条件），与多人大厅保持同一份定义。
## 地图尺寸/起始资源/起始时代的档位直接复用 MatchSetup 常量，避免两处漂移。

var _civ_ids: PackedInt32Array = PackedInt32Array()
var _civ_names: PackedStringArray = PackedStringArray()
var _victory_rules: Array[int] = []
var _selections: PackedInt32Array = PackedInt32Array([-1, -1, -1, -1, -1, -1, -1, -1])
var _team_selections: PackedInt32Array = PackedInt32Array([0, 1, 2, 3, 4, 5, 6, 7])
## 每位玩家所选颜色，存 PlayerColors.DEFAULT_TEAMS 的下标，默认按座位取同序默认色。
var _玩家颜色选择: PackedInt32Array = PackedInt32Array([0, 1, 2, 3, 4, 5, 6, 7])
var _player_count: OptionButton
var _game_mode: OptionButton
var _map_type: OptionButton
var _map_size: OptionButton
var _difficulty: OptionButton
var _seed: LineEdit
var _victory: OptionButton
var _starting_resources: OptionButton
var _starting_age: OptionButton
var _visibility: OptionButton
var _population_cap: OptionButton
var _游戏速度: OptionButton
var _civ_rows: VBoxContainer


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_civ_names = _load_civ_names()
	_victory_rules.assign([MatchSetup.standard_victory_rules()] + MatchSetup.可达胜利条件())
	_load_selections()
	_build_ui()
	_rebuild_civ_rows()


func _store() -> SettingsStore:
	return get_node("/root/Settings") as SettingsStore


func _load_civ_names() -> PackedStringArray:
	_civ_ids = PackedInt32Array()
	var names := PackedStringArray()
	var probe := GameBridge.new()
	for 条目: Dictionary in probe.SelectableCivilizations():
		_civ_ids.append(int(条目["id"]))
		names.append(str(条目["name"]))
	probe.free()
	return names


func _load_selections() -> void:
	var civs: PackedInt32Array = MatchSetup.config.get("civ_ids", PackedInt32Array())
	for index in mini(civs.size(), _selections.size()):
		_selections[index] = civs[index]
	var teams: PackedInt32Array = MatchSetup.config.get("player_teams", PackedInt32Array())
	for index in mini(teams.size(), _team_selections.size()):
		_team_selections[index] = teams[index]
	var colors: PackedInt32Array = MatchSetup.config.get("玩家颜色", PackedInt32Array())
	for index in mini(colors.size(), _玩家颜色选择.size()):
		_玩家颜色选择[index] = clampi(colors[index], 0, PlayerColors.MAX_PLAYERS - 1)


func _build_ui() -> void:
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
	_store().bind_text(title, "对局设置")
	title.add_theme_font_size_override("font_size", 24)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	content.add_child(title)

	_game_mode = _option_row(content, "游戏模式", "GameModeRow", "GameModeOption", MatchSetup.GAME_MODE_NAMES)
	_game_mode.select(_matching_index(MatchSetup.GAME_MODES, int(MatchSetup.config.get("game_mode", MatchSetup.GAME_MODE_STANDARD))))
	_game_mode.item_selected.connect(_on_game_mode_selected)
	_map_type = _option_row(content, "地图类型", "MapTypeRow", "MapTypeOption", MAP_TYPE_NAMES)
	_map_type.select(_matching_index(MAP_TYPES, int(MatchSetup.config.get("map_type", MatchSetup.ARABIA_MAP_TYPE))))
	_map_size = _option_row(content, "地图尺寸", "MapSizeRow", "MapSizeOption", MatchSetup.MAP_SIZE_NAMES)
	_map_size.select(_size_index())
	_difficulty = _option_row(content, "AI 难度", "DifficultyRow", "DifficultyOption", DIFFICULTY_NAMES)
	_difficulty.select(clampi(int(MatchSetup.config.get("ai_difficulty", 2)), 0, DIFFICULTY_NAMES.size() - 1))
	_seed = _seed_row(content)
	_victory = _option_row(content, "胜利条件", "VictoryRow", "VictoryOption",
			["标准（全部）"] + MatchSetup.可达胜利条件名称())
	_victory.select(_matching_index(_victory_rules, int(MatchSetup.config.get("victory_rules", MatchSetup.standard_victory_rules()))))
	_starting_resources = _option_row(content, "起始资源", "ResourcesRow", "ResourcesOption", MatchSetup.STARTING_RESOURCE_NAMES)
	_starting_resources.select(_resource_index())
	_starting_age = _option_row(content, "起始时代", "AgeRow", "AgeOption", MatchSetup.STARTING_AGE_NAMES)
	_starting_age.select(maxi(MatchSetup.起始时代下标(int(MatchSetup.config.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))), 0))
	_visibility = _option_row(content, "显示地图", "VisibilityRow", "VisibilityOption", MatchSetup.VISIBILITY_NAMES)
	_visibility.select(maxi(MatchSetup.显示地图下标(int(MatchSetup.config.get("visibility", MatchSetup.VISIBILITY_NORMAL))), 0))
	_population_cap = _option_row(content, "人口上限", "PopulationCapRow", "PopulationCapOption", MatchSetup.人口上限档位)
	_population_cap.select(_matching_index(MatchSetup.人口上限档位, int(MatchSetup.config.get("population_cap", MatchSetup.默认人口上限))))
	_游戏速度 = _option_row(content, "游戏速度", "游戏速度行", "游戏速度选项", SettingsStore.GAME_SPEED_LABELS)
	_游戏速度.select(MatchSetup.游戏速度下标())

	var count_row := HBoxContainer.new()
	count_row.name = "PlayerCountRow"
	count_row.add_theme_constant_override("separation", 8)
	content.add_child(count_row)
	var count_label := Label.new()
	_store().bind_text(count_label, "玩家人数")
	count_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	count_row.add_child(count_label)
	_player_count = OptionButton.new()
	_player_count.name = "PlayerCountOption"
	for count: int in PLAYER_CHOICES:
		_player_count.add_item(tr("%d 人") % count)
	_player_count.select(clampi(int(MatchSetup.config.get("player_count", 2)) - PLAYER_CHOICES[0], 0, PLAYER_CHOICES.size() - 1))
	_player_count.item_selected.connect(_on_player_count_selected)
	count_row.add_child(_player_count)

	var civ_title := Label.new()
	_store().bind_text(civ_title, "文明与队伍")
	content.add_child(civ_title)

	_civ_rows = VBoxContainer.new()
	_civ_rows.name = "CivRows"
	_civ_rows.add_theme_constant_override("separation", 8)
	content.add_child(_civ_rows)

	var button_row := HBoxContainer.new()
	button_row.name = "ButtonRow"
	button_row.alignment = BoxContainer.ALIGNMENT_END
	button_row.add_theme_constant_override("separation", 8)
	content.add_child(button_row)
	var cancel := Button.new()
	cancel.name = "CancelButton"
	_store().bind_text(cancel, "取消")
	cancel.pressed.connect(_on_cancel_pressed)
	button_row.add_child(cancel)
	var start := Button.new()
	start.name = "StartButton"
	_store().bind_text(start, "开始对局")
	start.pressed.connect(_on_confirm_pressed)
	button_row.add_child(start)


func _option_row(content: VBoxContainer, label_text: String, row_name: String, option_name: String,
		items: Array) -> OptionButton:
	var row := HBoxContainer.new()
	row.name = row_name
	row.add_theme_constant_override("separation", 8)
	content.add_child(row)
	var label := Label.new()
	_store().bind_text(label, label_text)
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(label)
	var option := OptionButton.new()
	option.name = option_name
	for item in items:
		option.add_item(tr(str(item)))
	row.add_child(option)
	return option


func _seed_row(content: VBoxContainer) -> LineEdit:
	var row := HBoxContainer.new()
	row.name = "SeedRow"
	row.add_theme_constant_override("separation", 8)
	content.add_child(row)
	var label := Label.new()
	_store().bind_text(label, "种子")
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(label)
	var edit := LineEdit.new()
	edit.name = "SeedEdit"
	edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	edit.text = str(int(MatchSetup.config.get("seed", MatchSetup.DEFAULT_SEED)))
	row.add_child(edit)
	var randomize_button := Button.new()
	randomize_button.name = "RandomSeedButton"
	_store().bind_text(randomize_button, "随机")
	randomize_button.pressed.connect(_on_random_seed_pressed)
	row.add_child(randomize_button)
	return edit


func _rebuild_civ_rows() -> void:
	for child in _civ_rows.get_children():
		_civ_rows.remove_child(child)
		child.queue_free()
	var player_count: int = PLAYER_CHOICES[_player_count.selected]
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
		for 文明下标 in _civ_names.size():
			civ.add_item(_civ_names[文明下标], _civ_ids[文明下标])
		civ.select(_文明下标(civ, _selections[player]))
		civ.item_selected.connect(_当文明选择.bind(player, civ))
		row.add_child(civ)
		var team := OptionButton.new()
		team.name = "TeamOption"
		team.custom_minimum_size = Vector2(96, 0)
		for team_index in player_count:
			team.add_item(tr("队伍 %d") % (team_index + 1))
		team.select(clampi(_team_selections[player], 0, player_count - 1))
		team.item_selected.connect(_on_team_selected.bind(player))
		row.add_child(team)
		_civ_rows.add_child(row)


func _on_game_mode_selected(index: int) -> void:
	var preset: Dictionary = MatchSetup.game_mode_preset(MatchSetup.GAME_MODES[index])
	_starting_resources.select(int(preset["资源档位"]))
	_starting_age.select(maxi(MatchSetup.起始时代下标(int(preset["起始时代"])), 0))
	var victory_value := int(preset["胜利条件"])
	_victory.select(0 if victory_value < 0 else _matching_index(_victory_rules, victory_value))


func _on_player_count_selected(_index: int) -> void:
	_rebuild_civ_rows()


func _当文明选择(index: int, player: int, option: OptionButton) -> void:
	_selections[player] = option.get_item_id(index)


func _on_team_selected(index: int, player: int) -> void:
	_team_selections[player] = index


func _当颜色选择(index: int, player: int) -> void:
	_玩家颜色选择[player] = clampi(index, 0, PlayerColors.DEFAULT_TEAMS.size() - 1)
	var row := _civ_rows.get_child(player) as HBoxContainer
	if row == null:
		return
	var label := row.get_node_or_null("玩家标签") as Label
	if label != null:
		label.text = _颜色名称(player)


## 玩家行标题与色块下拉都用所选颜色的名称，未设置时回退该座位默认色。
func _颜色名称(player: int) -> String:
	var 颜色下标 := clampi(_玩家颜色选择[player], 0, PlayerColors.DEFAULT_TEAMS.size() - 1)
	return tr(str(PlayerColors.DEFAULT_TEAMS[颜色下标]["name"]))


func _on_random_seed_pressed() -> void:
	_seed.text = str(randi_range(1, 2147483646))


func _on_confirm_pressed() -> void:
	var player_count: int = PLAYER_CHOICES[_player_count.selected]
	MatchSetup.config["player_count"] = player_count
	var civs := PackedInt32Array()
	var teams := PackedInt32Array()
	var 颜色列表 := PackedInt32Array()
	for player in player_count:
		civs.append(_selections[player])
		teams.append(clampi(_team_selections[player], 0, player_count - 1))
		颜色列表.append(clampi(_玩家颜色选择[player], 0, PlayerColors.DEFAULT_TEAMS.size() - 1))
	MatchSetup.config["civ_ids"] = civs
	MatchSetup.config["player_teams"] = teams
	MatchSetup.config["玩家颜色"] = 颜色列表
	MatchSetup.config["seed"] = _seed_value()
	MatchSetup.config["ai_difficulty"] = _difficulty.selected
	MatchSetup.config["victory_rules"] = _victory_rules[_victory.selected]
	var size: Vector2i = MatchSetup.MAP_SIZES[_map_size.selected]
	MatchSetup.config["map_width"] = size.x
	MatchSetup.config["map_height"] = size.y
	var resources: Array = MatchSetup.STARTING_RESOURCE_PRESETS[_starting_resources.selected]
	MatchSetup.config["starting_wood"] = resources[0]
	MatchSetup.config["starting_food"] = resources[1]
	MatchSetup.config["starting_gold"] = resources[2]
	MatchSetup.config["starting_stone"] = resources[3]
	MatchSetup.config["starting_age"] = MatchSetup.STARTING_AGES[_starting_age.selected]
	MatchSetup.config["visibility"] = MatchSetup.VISIBILITIES[_visibility.selected]
	MatchSetup.config["population_cap"] = MatchSetup.人口上限档位[_population_cap.selected]
	MatchSetup.config["game_speed"] = _游戏速度.selected
	MatchSetup.config["game_mode"] = MatchSetup.GAME_MODES[_game_mode.selected]
	if String(MatchSetup.config.get("map_path", "")).is_empty():
		MatchSetup.config["map_type"] = MAP_TYPES[_map_type.selected]
		MatchSetup.config["map_name"] = MAP_TYPE_NAMES[_map_type.selected]
	confirmed.emit()
	queue_free()


func _on_cancel_pressed() -> void:
	cancelled.emit()
	queue_free()


func _seed_value() -> int:
	var text := _seed.text.strip_edges()
	if text.is_valid_int():
		return text.to_int()
	return MatchSetup.DEFAULT_SEED


## 地图尺寸回显下标，未知档位回退「中」档（与既有行为一致）。
func _size_index() -> int:
	var index := MatchSetup.尺寸下标(
		int(MatchSetup.config.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
		int(MatchSetup.config.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT)))
	return index if index >= 0 else 1


## 起始资源回显下标，未知档位回退首项（自定义不单独成项，与既有行为一致）。
func _resource_index() -> int:
	return maxi(MatchSetup.起始资源下标(MatchSetup.config), 0)


func _matching_index(values: Array, target: int) -> int:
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
