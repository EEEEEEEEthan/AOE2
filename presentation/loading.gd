extends Control
## 对局加载场景：先渲染界面，再分帧生成地图与地形并刷新进度；
## 完成后把准备好的桥接与地形交给对局场景，失败时显示明确错误而非黑屏。

const MATCH_SCENE := "res://presentation/main.tscn"
const MAIN_MENU_SCENE := "res://presentation/main_menu.tscn"
const WORLD_VIEW := preload("res://presentation/world_view.gd")

const TIPS := [
	"提示：村民伐木、采果、打猎、采金、采石各有对应的资源点。",
	"提示：在资源点旁建造伐木场、磨坊或采矿营可以缩短采集往返。",
	"提示：黑暗时代即可建造兵营，升入封建时代后解锁石墙、箭塔、捕鱼陷阱、马厩与弓场。",
	"提示：市场可以买卖资源，也能向盟友进贡。",
	"提示：把城门上锁可阻挡敌军，解锁后己方部队可通过。",
	"提示：科技能长期提升部队与经济的效率，别忘记研发。",
]

var _bridge: GameBridge
var _world: WorldView


func _ready() -> void:
	_populate_info()
	_run_loading.call_deferred()


## 加载页提示受选项“提示与教程”控制；当前无独立教程系统，本开关只覆盖这里。
func _tips_enabled() -> bool:
	var store := get_node_or_null("/root/Settings") as SettingsStore
	return store == null or bool(store.value("game", "tips"))


func _populate_info() -> void:
	var config: Dictionary = MatchSetup.config
	var game_mode := int(config.get("game_mode", MatchSetup.GAME_MODE_STANDARD))
	%MapNameLabel.text = "%s　%s：%s" % [
		tr("地图：%s") % tr(str(config.get("map_name", "阿拉伯"))),
		tr("游戏模式"),
		tr(MatchSetup.game_mode_name(game_mode)),
	]
	_补充规则摘要(config)
	%TipLabel.text = tr(TIPS[randi() % TIPS.size()]) if _tips_enabled() else ""
	%ErrorLabel.hide()
	%BackButton.hide()
	for child in %PlayersList.get_children():
		child.queue_free()
	var civ_names := _civilization_names()
	var civ_ids: PackedInt32Array = config.get("civ_ids", PackedInt32Array())
	for team in int(config.get("player_count", 2)):
		var row := HBoxContainer.new()
		var swatch := ColorRect.new()
		swatch.custom_minimum_size = Vector2(18, 18)
		swatch.color = PlayerColors.color_of(team)
		var label := Label.new()
		var civ := int(civ_ids[team]) if team < civ_ids.size() else 0
		var civ_name := civ_names[civ] if civ >= 0 and civ < civ_names.size() else tr("通用")
		label.text = tr("%s　文明：%s") % [PlayerColors.name_of(team), civ_name]
		row.add_child(swatch)
		row.add_child(label)
		%PlayersList.add_child(row)


func _civilization_names() -> PackedStringArray:
	var names := PackedStringArray()
	var probe := GameBridge.new()
	for civ in probe.CivilizationCount:
		names.append(probe.CivilizationName(civ))
	probe.free()
	return names


## 对局规则摘要：全部取自 MatchSetup/config 的现成档位常量，与设置界面同一份定义。
func _补充规则摘要(config: Dictionary) -> void:
	var list := %规则列表 as VBoxContainer
	for child in list.get_children():
		child.queue_free()
	_添加规则行(list, tr("地图尺寸"), _尺寸名称(
		int(config.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
		int(config.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT))))
	_添加规则行(list, tr("起始资源"), _起始资源名称(config))
	_添加规则行(list, tr("起始时代"), _起始时代名称(
		int(config.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))))
	_添加规则行(list, tr("显示地图"), _显示地图名称(
		int(config.get("visibility", MatchSetup.VISIBILITY_NORMAL))))
	_添加规则行(list, tr("胜利条件"), _胜利条件名称(
		int(config.get("victory_rules", MatchSetup.standard_victory_rules()))))


func _添加规则行(list: VBoxContainer, title: String, value: String) -> void:
	var label := Label.new()
	label.text = "%s：%s" % [title, value]
	list.add_child(label)


func _尺寸名称(width: int, height: int) -> String:
	for index in MatchSetup.MAP_SIZES.size():
		var size: Vector2i = MatchSetup.MAP_SIZES[index]
		if size.x == width and size.y == height:
			return tr(MatchSetup.MAP_SIZE_NAMES[index])
	return "%d×%d" % [width, height]


func _起始资源名称(config: Dictionary) -> String:
	var wood := int(config.get("starting_wood", MatchSetup.DEFAULT_STARTING_WOOD))
	var food := int(config.get("starting_food", MatchSetup.DEFAULT_STARTING_FOOD))
	var gold := int(config.get("starting_gold", MatchSetup.DEFAULT_STARTING_GOLD))
	var stone := int(config.get("starting_stone", MatchSetup.DEFAULT_STARTING_STONE))
	for index in MatchSetup.STARTING_RESOURCE_PRESETS.size():
		var preset: Array = MatchSetup.STARTING_RESOURCE_PRESETS[index]
		if int(preset[0]) == wood and int(preset[1]) == food \
				and int(preset[2]) == gold and int(preset[3]) == stone:
			return tr(MatchSetup.STARTING_RESOURCE_NAMES[index])
	return tr("自定义（木%d 食%d 金%d 石%d）") % [wood, food, gold, stone]


func _起始时代名称(age: int) -> String:
	for index in MatchSetup.STARTING_AGES.size():
		if int(MatchSetup.STARTING_AGES[index]) == age:
			return tr(MatchSetup.STARTING_AGE_NAMES[index])
	return tr(MatchSetup.STARTING_AGE_NAMES[0])


func _显示地图名称(visibility: int) -> String:
	for index in MatchSetup.VISIBILITIES.size():
		if int(MatchSetup.VISIBILITIES[index]) == visibility:
			return tr(MatchSetup.VISIBILITY_NAMES[index])
	return tr(MatchSetup.VISIBILITY_NAMES[0])


func _胜利条件名称(value: int) -> String:
	if value == MatchSetup.standard_victory_rules():
		return tr("标准（全部）")
	var 名称: Array = []
	for 项: Dictionary in MatchSetup.胜利条件顺序:
		if (value & int(项["值"])) != 0:
			名称.append(tr(str(项["名称"])))
	return "、".join(名称) if not 名称.is_empty() else tr("标准（全部）")


func _run_loading() -> void:
	await get_tree().process_frame
	_set_progress(0.08, tr("生成地图…"))
	await get_tree().process_frame

	var config: Dictionary = MatchSetup.config
	_bridge = GameBridge.new()
	add_child(_bridge)
	var map_path := String(config.get("map_path", ""))
	var tutorial_id := String(config.get("tutorial_id", ""))
	var civ_ids: PackedInt32Array = config.get("civ_ids", PackedInt32Array())
	var player_teams: PackedInt32Array = config.get("player_teams", PackedInt32Array())
	var starting_age := int(config.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))
	var starting_wood := int(config.get("starting_wood", MatchSetup.DEFAULT_STARTING_WOOD))
	var starting_food := int(config.get("starting_food", MatchSetup.DEFAULT_STARTING_FOOD))
	var starting_gold := int(config.get("starting_gold", MatchSetup.DEFAULT_STARTING_GOLD))
	var starting_stone := int(config.get("starting_stone", MatchSetup.DEFAULT_STARTING_STONE))
	var victory_rules := int(config.get("victory_rules", MatchSetup.standard_victory_rules()))
	var visibility := int(config.get("visibility", MatchSetup.VISIBILITY_NORMAL))
	var population_cap := int(config.get("population_cap", MatchSetup.默认人口上限))
	var game_mode := int(config.get("game_mode", MatchSetup.GAME_MODE_STANDARD))
	if not tutorial_id.is_empty():
		_bridge.StartTutorial(tutorial_id)
	elif map_path.is_empty():
		_bridge.StartGeneratedMatchWithVision(
			int(config.get("seed", MatchSetup.DEFAULT_SEED)),
			int(config.get("player_count", MatchSetup.DEFAULT_PLAYER_COUNT)),
			int(config.get("map_type", MatchSetup.ARABIA_MAP_TYPE)),
			int(config.get("ai_difficulty", 1)),
			civ_ids,
			int(config.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
			int(config.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT)),
			player_teams,
			victory_rules,
			starting_wood,
			starting_food,
			starting_gold,
			starting_stone,
			starting_age,
			visibility,
			population_cap,
			game_mode)
	else:
		_bridge.StartFromMapWithVision(
			map_path,
			int(config.get("ai_difficulty", 1)),
			civ_ids,
			player_teams,
			victory_rules,
			starting_wood,
			starting_food,
			starting_gold,
			starting_stone,
			starting_age,
			visibility,
			population_cap,
			game_mode)

	if not _bridge.HasSession or _bridge.TerrainWidth <= 0 or _bridge.TerrainHeight <= 0:
		_fail(tr("生成地图失败：%s") % _map_error_text())
		return

	_刷新地图缩略图()
	_set_progress(0.45, tr("生成地形…"))
	await get_tree().process_frame

	_world = WORLD_VIEW.new() as WorldView
	add_child(_world)
	await _world.build_terrain_staged(_bridge, _on_terrain_progress)

	if not _world.is_terrain_ready():
		_fail(tr("生成地形失败：地形数据不完整。"))
		return

	_set_progress(0.94, tr("准备战场…"))
	await get_tree().process_frame

	remove_child(_bridge)
	remove_child(_world)
	MatchSetup.set_prepared(_bridge, _world)
	get_tree().root.add_child(_bridge)
	get_tree().root.add_child(_world)
	get_tree().change_scene_to_file(MATCH_SCENE)


func _on_terrain_progress(value: float) -> void:
	_set_progress(lerpf(0.45, 0.9, clampf(value, 0.0, 1.0)), tr("生成地形…"))


## 地图生成后把地形类型交给小地图控件烘焙缩略图，复用小地图同一套上色逻辑。
func _刷新地图缩略图() -> void:
	var minimap := %缩略图 as Minimap
	if minimap == null:
		return
	var width: int = _bridge.TerrainWidth
	var height: int = _bridge.TerrainHeight
	if width <= 0 or height <= 0:
		width = _bridge.GridWidth
		height = _bridge.GridHeight
	if width <= 0 or height <= 0:
		return
	minimap.set_map_size(width, height)
	minimap.set_terrain(_bridge.TerrainTypes())
	minimap.queue_redraw()
	var placeholder := %缩略图占位 as Label
	if placeholder != null:
		placeholder.hide()


func _map_error_text() -> String:
	var error := String(_bridge.LastMapError)
	return error if not error.is_empty() else tr("未能建立对局会话。")


func _set_progress(value: float, text: String) -> void:
	%ProgressBar.value = value * 100.0
	%ProgressLabel.text = "%s　%d%%" % [text, int(round(value * 100.0))]


func _fail(message: String) -> void:
	%ProgressLabel.text = tr("加载失败")
	%ErrorLabel.text = message
	%ErrorLabel.show()
	%BackButton.show()
	var placeholder := %缩略图占位 as Label
	if placeholder != null:
		placeholder.text = tr("缩略图不可用")
	MatchSetup.clear()


func _on_back_pressed() -> void:
	get_tree().change_scene_to_file(MAIN_MENU_SCENE)
