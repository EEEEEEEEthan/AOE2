extends Control
## 对局加载场景：先渲染界面，再分帧生成地图与地形并刷新进度；
## 完成后把准备好的桥接与地形交给对局场景，失败时显示明确错误而非黑屏。

const 对局场景路径 := "res://presentation/main.tscn"
const 主菜单场景路径 := "res://presentation/main_menu.tscn"
const 世界视图场景 := preload("res://presentation/world_view.gd")

const 提示列表 := [
	"提示：村民伐木、采果、打猎、采金、采石各有对应的资源点。",
	"提示：在资源点旁建造伐木场、磨坊或采矿营可以缩短采集往返。",
	"提示：黑暗时代即可建造兵营，升入封建时代后解锁石墙、箭塔、捕鱼陷阱、马厩与弓场。",
	"提示：市场可以买卖资源，向其他玩家进贡请使用外交面板。",
	"提示：把城门上锁可阻挡敌军，解锁后己方部队可通过。",
	"提示：科技能长期提升部队与经济的效率，别忘记研发。",
]

var _桥接: GameBridge
var _世界视图: WorldView
## 玩家列表里的文明标签，开局后按模拟层实际文明刷新；「随机文明」选择不再显示为随机。
var _文明标签: Array[Label] = []


func _ready() -> void:
	var 设置 := get_node_or_null("/root/Settings") as SettingsStore
	if 设置 != null:
		设置.绑定静态文案(self)
	_填充信息()
	_执行加载.call_deferred()


## 加载页提示受选项“提示与教程”控制；当前无独立教程系统，本开关只覆盖这里。
func _提示已启用() -> bool:
	var 设置存储 := get_node_or_null("/root/Settings") as SettingsStore
	return 设置存储 == null or bool(设置存储.value("game", "tips"))


func _填充信息() -> void:
	var 对局配置: Dictionary = MatchSetup.config
	var 游戏模式编号 := int(对局配置.get("game_mode", MatchSetup.GAME_MODE_STANDARD))
	%MapNameLabel.text = tr("%s　%s：%s") % [
		tr("地图：%s") % tr(str(对局配置.get("map_name", "阿拉伯"))),
		tr("游戏模式"),
		tr(MatchSetup.game_mode_name(游戏模式编号)),
	]
	_补充规则摘要(对局配置)
	_填充战役简介(对局配置)
	%TipLabel.text = tr(提示列表[randi() % 提示列表.size()]) if _提示已启用() else ""
	%ErrorLabel.hide()
	%BackButton.hide()
	for 子节点 in %PlayersList.get_children():
		子节点.queue_free()
	var 文明名称表 := _读取可选文明名称()
	var 文明编号数组: PackedInt32Array = 对局配置.get("civ_ids", PackedInt32Array())
	var 玩家颜色: PackedInt32Array = 对局配置.get("玩家颜色", PackedInt32Array())
	_文明标签.clear()
	for 玩家编号 in int(对局配置.get("player_count", 2)):
		var 颜色下标 := int(玩家颜色[玩家编号]) if 玩家编号 < 玩家颜色.size() else 玩家编号
		颜色下标 = clampi(颜色下标, 0, PlayerColors.MAX_PLAYERS - 1)
		var 行 := HBoxContainer.new()
		var 色块 := ColorRect.new()
		色块.custom_minimum_size = Vector2(18, 18)
		色块.color = PlayerColors.DEFAULT_TEAMS[颜色下标]["color"]
		var 标签 := Label.new()
		var 文明编号 := int(文明编号数组[玩家编号]) if 玩家编号 < 文明编号数组.size() else MatchSetup.随机文明
		var 文明名称 := tr("随机")
		if 文明编号 != MatchSetup.随机文明:
			文明名称 = tr(str(文明名称表.get(文明编号, tr("通用"))))
		标签.text = tr("%s　文明：%s") % [
			tr(str(PlayerColors.DEFAULT_TEAMS[颜色下标]["name"])), 文明名称]
		行.add_child(色块)
		行.add_child(标签)
		%PlayersList.add_child(行)
		_文明标签.append(标签)


## 开局后按模拟层已经解析好的实际文明刷新玩家列表，保证「随机文明」显示为真实分配结果。
func _刷新文明标签() -> void:
	var 玩家颜色: PackedInt32Array = MatchSetup.config.get("玩家颜色", PackedInt32Array())
	for 玩家编号 in _文明标签.size():
		var 颜色下标 := int(玩家颜色[玩家编号]) if 玩家编号 < 玩家颜色.size() else 玩家编号
		颜色下标 = clampi(颜色下标, 0, PlayerColors.MAX_PLAYERS - 1)
		var 文明编号 := int(_桥接.PlayerCivilization(玩家编号))
		var 文明名称 := tr(_桥接.CivilizationName(文明编号)) if 文明编号 >= 0 else tr("随机")
		_文明标签[玩家编号].text = tr("%s　文明：%s") % [
			tr(str(PlayerColors.DEFAULT_TEAMS[颜色下标]["name"])), 文明名称]


func _读取可选文明名称() -> Dictionary:
	var 名称表 := {}
	var 探测桥接 := GameBridge.new()
	for 条目: Dictionary in 探测桥接.可选文明列表():
		名称表[int(条目["id"])] = str(条目["name"])
	探测桥接.free()
	return 名称表


## 对局规则摘要：全部取自 MatchSetup/config 的现成档位常量，与设置界面同一份定义。
func _补充规则摘要(对局配置: Dictionary) -> void:
	var 规则列表 := %规则列表 as VBoxContainer
	for 子节点 in 规则列表.get_children():
		子节点.queue_free()
	_添加规则行(规则列表, tr("地图尺寸"), MatchSetup.尺寸名称(
		int(对局配置.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
		int(对局配置.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT))))
	_添加规则行(规则列表, tr("起始资源"), MatchSetup.起始资源名称(对局配置))
	_添加规则行(规则列表, tr("起始时代"), MatchSetup.起始时代名称(
		int(对局配置.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))))
	_添加规则行(规则列表, tr("显示地图"), MatchSetup.显示地图名称(
		int(对局配置.get("visibility", MatchSetup.VISIBILITY_NORMAL))))
	_添加规则行(规则列表, tr("全科技"), tr("开启") if bool(对局配置.get("all_techs", false)) else tr("关闭"))
	_添加规则行(规则列表, tr("胜利条件"), _胜利条件名称(
		int(对局配置.get("victory_rules", MatchSetup.standard_victory_rules()))))


## 战役关卡在加载页显示任务名、关卡简介与目标提示；普通对局隐藏该标签。
func _填充战役简介(对局配置: Dictionary) -> void:
	var 标签 := %战役简介标签 as Label
	if 标签 == null:
		return
	var 任务编号 := String(对局配置.get("campaign_mission", ""))
	if 任务编号.is_empty():
		标签.hide()
		return
	var 数据 := 战役数据.new()
	for 任务: Dictionary in 数据.任务定义():
		if str(任务.get("id", "")) != 任务编号:
			continue
		var 行: Array[String] = [
			tr("任务：%s") % tr(str(任务.get("名称", ""))),
			tr(str(任务.get("简介", ""))),
			"%s：%s" % [tr("目标"), "、".join(任务.get("目标", []))],
			"%s：%s" % [tr("提示"), str(任务.get("提示", ""))],
		]
		标签.text = "\n".join(行)
		标签.show()
		return
	标签.hide()


func _添加规则行(规则列表: VBoxContainer, 标题: String, 内容: String) -> void:
	var 标签 := Label.new()
	标签.text = "%s：%s" % [标题, 内容]
	规则列表.add_child(标签)


func _胜利条件名称(规则值: int) -> String:
	if 规则值 == MatchSetup.standard_victory_rules():
		return tr("标准（全部）")
	var 名称: Array = []
	for 项: Dictionary in MatchSetup.胜利条件顺序:
		if (规则值 & int(项["值"])) != 0:
			名称.append(tr(str(项["名称"])))
	return "、".join(名称) if not 名称.is_empty() else tr("标准（全部）")


func _执行加载() -> void:
	await get_tree().process_frame
	_设置进度(0.08, tr("生成地图…"))
	await get_tree().process_frame

	var 对局配置: Dictionary = MatchSetup.config
	_桥接 = GameBridge.new()
	add_child(_桥接)
	var 地图路径 := String(对局配置.get("map_path", ""))
	var 教学编号 := String(对局配置.get("tutorial_id", ""))
	var 文明编号数组: PackedInt32Array = 对局配置.get("civ_ids", PackedInt32Array())
	var 队伍数组: PackedInt32Array = 对局配置.get("player_teams", PackedInt32Array())
	var 起始时代 := int(对局配置.get("starting_age", MatchSetup.DEFAULT_STARTING_AGE))
	var 起始木材 := int(对局配置.get("starting_wood", MatchSetup.DEFAULT_STARTING_WOOD))
	var 起始食物 := int(对局配置.get("starting_food", MatchSetup.DEFAULT_STARTING_FOOD))
	var 起始黄金 := int(对局配置.get("starting_gold", MatchSetup.DEFAULT_STARTING_GOLD))
	var 起始石料 := int(对局配置.get("starting_stone", MatchSetup.DEFAULT_STARTING_STONE))
	var 胜利规则 := int(对局配置.get("victory_rules", MatchSetup.standard_victory_rules()))
	var 可见性 := int(对局配置.get("visibility", MatchSetup.VISIBILITY_NORMAL))
	var 人口上限 := int(对局配置.get("population_cap", MatchSetup.默认人口上限))
	var 游戏模式 := int(对局配置.get("game_mode", MatchSetup.GAME_MODE_STANDARD))
	var 战役任务 := String(对局配置.get("campaign_mission", ""))
	var 全科技 := bool(对局配置.get("all_techs", false))
	if not 教学编号.is_empty():
		_桥接.StartTutorial(教学编号)
	elif 地图路径.is_empty():
		_桥接.StartGeneratedMatchWithVision(
			int(对局配置.get("seed", MatchSetup.DEFAULT_SEED)),
			int(对局配置.get("player_count", MatchSetup.DEFAULT_PLAYER_COUNT)),
			int(对局配置.get("map_type", MatchSetup.ARABIA_MAP_TYPE)),
			int(对局配置.get("ai_difficulty", 2)),
			文明编号数组,
			int(对局配置.get("map_width", MatchSetup.DEFAULT_MAP_WIDTH)),
			int(对局配置.get("map_height", MatchSetup.DEFAULT_MAP_HEIGHT)),
			队伍数组,
			胜利规则,
			起始木材,
			起始食物,
			起始黄金,
			起始石料,
			起始时代,
			可见性,
			人口上限,
			游戏模式,
			全科技,
			战役任务)
	else:
		_桥接.StartFromMapWithVision(
			地图路径,
			int(对局配置.get("ai_difficulty", 2)),
			文明编号数组,
			队伍数组,
			胜利规则,
			起始木材,
			起始食物,
			起始黄金,
			起始石料,
			起始时代,
			可见性,
			人口上限,
			游戏模式,
			全科技)

	if not _桥接.HasSession or _桥接.TerrainWidth <= 0 or _桥接.TerrainHeight <= 0:
		_失败(tr("生成地图失败：%s") % _地图错误文本())
		return

	_刷新文明标签()
	_刷新地图缩略图()
	_设置进度(0.45, tr("生成地形…"))
	await get_tree().process_frame

	_世界视图 = 世界视图场景.new() as WorldView
	add_child(_世界视图)
	await _世界视图.build_terrain_staged(_桥接, _当地形进度)

	if not _世界视图.is_terrain_ready():
		_失败(tr("生成地形失败：地形数据不完整。"))
		return

	_设置进度(0.94, tr("准备战场…"))
	await get_tree().process_frame

	remove_child(_桥接)
	remove_child(_世界视图)
	MatchSetup.set_prepared(_桥接, _世界视图)
	get_tree().root.add_child(_桥接)
	get_tree().root.add_child(_世界视图)
	get_tree().change_scene_to_file(对局场景路径)


func _当地形进度(进度值: float) -> void:
	_设置进度(lerpf(0.45, 0.9, clampf(进度值, 0.0, 1.0)), tr("生成地形…"))


## 地图生成后把地形类型交给小地图控件烘焙缩略图，复用小地图同一套上色逻辑。
func _刷新地图缩略图() -> void:
	var 小地图 := %缩略图 as Minimap
	if 小地图 == null:
		return
	var 宽度: int = _桥接.TerrainWidth
	var 高度: int = _桥接.TerrainHeight
	if 宽度 <= 0 or 高度 <= 0:
		宽度 = _桥接.GridWidth
		高度 = _桥接.GridHeight
	if 宽度 <= 0 or 高度 <= 0:
		return
	小地图.set_map_size(宽度, 高度)
	小地图.set_terrain(_桥接.TerrainTypes())
	小地图.queue_redraw()
	var 占位标签 := %缩略图占位 as Label
	if 占位标签 != null:
		占位标签.hide()


func _地图错误文本() -> String:
	var 错误文本 := String(_桥接.LastMapError)
	return 错误文本 if not 错误文本.is_empty() else tr("未能建立对局会话。")


func _设置进度(进度值: float, 文本: String) -> void:
	%ProgressBar.value = 进度值 * 100.0
	%ProgressLabel.text = tr("%s　%d%%") % [文本, int(round(进度值 * 100.0))]


func _失败(消息: String) -> void:
	%ProgressLabel.text = tr("加载失败")
	%ErrorLabel.text = 消息
	%ErrorLabel.show()
	%BackButton.show()
	var 占位标签 := %缩略图占位 as Label
	if 占位标签 != null:
		占位标签.text = tr("缩略图不可用")
	MatchSetup.clear()


func _当返回按下() -> void:
	get_tree().change_scene_to_file(主菜单场景路径)
