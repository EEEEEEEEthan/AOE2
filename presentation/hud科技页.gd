extends RefCounted
## 科技页：按所选建筑向桥接层取可研究科技动态重建，处理升时代按钮与研究进度条。

const TECH_HOTKEY_SLOTS := 3
const RESEARCH_KIND_NONE := 0
const RESEARCH_KIND_AGE := 1
const RESEARCH_KIND_TECH := 2

var _hud
var _辅助
var _网格
var _热键
var 升时代按钮: Array[Button] = []
var 科技按钮: Array[Button] = []
var _tech_signature = ""
var _tech_costs: Dictionary = {}


func _init(hud, 辅助, 网格, 热键) -> void:
	_hud = hud
	_辅助 = 辅助
	_网格 = 网格
	_热键 = 热键


func 收集按钮() -> void:
	升时代按钮.clear()
	for 子节点 in _hud.get_node("%AgeRow").get_children():
		var 按钮 = 子节点 as Button
		if 按钮 != null:
			按钮.custom_minimum_size = _辅助.命令按钮最小尺寸
			按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			升时代按钮.append(按钮)


func 生成页() -> Array:
	var 页面: Array = []
	var 科技序号 = 0
	while 科技序号 < 科技按钮.size():
		var 页码 = 科技序号 / _辅助.命令页每页 + 1
		var 名称 = "科技" if 页码 == 1 else tr("科技 %d") % 页码
		页面.append(_建命令页(名称, 科技按钮.slice(科技序号, 科技序号 + _辅助.命令页每页)))
		科技序号 += _辅助.命令页每页
	页面.append(_建命令页("升时代", 升时代按钮))
	return 页面


func _建命令页(名称: String, 按钮: Array) -> Dictionary:
	return {"名称": 名称, "按钮": 按钮}


## 研究栏按所选建筑动态重建：选中己方完工建筑时向桥接层要该建筑可研究的科技，
## 升时代按钮只在选中城镇中心时出现；按钮按已研发/时代/造价三条件置灰，并给出造价与前置提示。
func 更新(player: Dictionary, selection: Array, my_team: int) -> void:
	var age: int = int(player["age"])
	var research: int = int(player["research"])
	var research_high: int = int(player.get("research_high", 0))
	var building_type = -1
	var building_ready = false
	var 研究类别 = 0
	var 研究目标 = -1
	var 研究进度 = 0
	var 研究总进度 = 0
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry["kind"]) == _hud._kind_building and int(entry["team"]) == my_team:
			building_type = int(entry["building_type"])
			building_ready = int(entry["building_state"]) == _hud._state_complete
			if building_ready:
				研究类别 = int(entry.get("research_kind", 0))
				研究目标 = int(entry.get("research_target", -1))
				研究进度 = int(entry.get("research_progress", 0))
				研究总进度 = int(entry.get("research_max_progress", 0))
	var is_town_center = building_ready and building_type == _hud._building_town_center
	# 升时代承载建筑被占用时会回落到玩家进度实体；此时用玩家级字段在城镇中心命令区兜底显示。
	if 研究类别 == RESEARCH_KIND_NONE and is_town_center and int(player.get("research_kind", 0)) == RESEARCH_KIND_AGE:
		研究类别 = RESEARCH_KIND_AGE
		研究目标 = int(player.get("research_target", -1))
		研究进度 = int(player.get("research_progress", 0))
		研究总进度 = int(player.get("research_max_progress", 0))
	_更新研究进度(研究类别, 研究目标, 研究进度, 研究总进度)
	for button in 升时代按钮:
		button.visible = is_town_center
		if is_town_center:
			var 目标时代 = int(button.get_meta("target_age", -1))
			var 时代就绪 = 目标时代 == age + 1
			var 需要建筑 = 2 if 目标时代 >= 1 else 0
			var 已有建筑 = _上一时代建筑数(player, 目标时代 - 1)
			var 建筑就绪 = 需要建筑 == 0 or 已有建筑 >= 需要建筑
			button.disabled = not 时代就绪 or not 建筑就绪
			if 时代就绪 and not 建筑就绪:
				button.tooltip_text = tr("需 %d 座上一时代建筑（已完工 %d）") % [需要建筑, 已有建筑]
			else:
				button.tooltip_text = ""
	var signature = str(building_type) if building_ready else "-1"
	if signature != _tech_signature:
		_tech_signature = signature
		_rebuild_tech_buttons(building_type if building_ready else -1)
	# 市场有自己的交易面板会盖住命令区，科技按钮改挂到市场面板内，保证两项贸易科技可见可点。
	var market_tech = building_ready and building_type == _hud._building_market
	for button in 科技按钮:
		button.visible = building_ready and not market_tech
		_更新科技按钮状态(button, player, age, research, research_high)
	var market_row = _hud.get_node("%MarketTechRow") as Control
	var has_market_techs = market_tech and market_row.get_child_count() > 0
	(_hud.get_node("%MarketTechTitle") as Control).visible = has_market_techs
	market_row.visible = has_market_techs
	for child in market_row.get_children():
		_更新科技按钮状态(child as Button, player, age, research, research_high)


func _上一时代建筑数(player: Dictionary, age: int) -> int:
	if age < 0:
		return 0
	var 分时代: Array = player.get("计入升时代建筑数", [])
	if age >= 分时代.size():
		return 0
	return int(分时代[age])


func _更新科技按钮状态(button: Button, player: Dictionary, age: int, research: int, research_high: int) -> void:
	if button == null:
		return
	var tech_id: int = int(button.get_meta("tech_id", -1))
	var option: Dictionary = _tech_costs.get(tech_id, {})
	var researched = _辅助.科技已研发(research, research_high, tech_id)
	var age_ready = age >= int(option.get("required_age", 0))
	var affordable = _辅助.可负担(option, player)
	var prerequisite = int(option.get("prerequisite_tech", -1))
	var prereq_ready = prerequisite < 0 or _辅助.科技已研发(research, research_high, prerequisite)
	button.disabled = researched or not age_ready or not affordable or not prereq_ready
	button.tooltip_text = _辅助.科技提示(option, researched, age_ready, affordable, prereq_ready)


## 进行中研究/升时代：名称 + 进度条 + 剩余秒数；空闲或已完成时隐藏，按钮改回已研发/置灰状态。
func _更新研究进度(研究类别: int, 研究目标: int, 研究进度: int, 研究总进度: int) -> void:
	var 进行中 = 研究类别 != RESEARCH_KIND_NONE and 研究总进度 > 0
	(_hud.get_node("%ResearchProgressRow") as Control).visible = 进行中
	if not 进行中:
		return
	var 名称 = tr("研究中")
	if 研究类别 == RESEARCH_KIND_AGE:
		var 时代名: String = _辅助.AGE_NAMES[研究目标] if 研究目标 > 0 and 研究目标 < _辅助.AGE_NAMES.size() else tr("时代")
		名称 = tr("升级%s") % tr(时代名)
	elif 研究类别 == RESEARCH_KIND_TECH:
		var 科技名 = _hud._bridge.TechName(研究目标)
		名称 = tr("研究%s") % (tr(科技名) if not 科技名.is_empty() else tr("科技"))
	var 剩余 = ceili(maxi(0, 研究总进度 - 研究进度) / 30.0)
	var bar = _hud.get_node("%ResearchProgressBar") as ProgressBar
	bar.max_value = maxi(1, 研究总进度)
	bar.value = clampi(研究进度, 0, 研究总进度)
	(_hud.get_node("%ResearchProgressLabel") as Label).text = tr("%s · 剩余 %d 秒") % [名称, 剩余]


func _rebuild_tech_buttons(building_type: int) -> void:
	for slot in TECH_HOTKEY_SLOTS:
		_热键.解除热键("research_%d" % slot)
	var market_row = _hud.get_node("%MarketTechRow") as Control
	for child in market_row.get_children():
		market_row.remove_child(child)
		child.queue_free()
	for button in 科技按钮:
		if not is_instance_valid(button):
			continue
		_网格.解挂按钮(button)
		button.queue_free()
	科技按钮.clear()
	if building_type < 0 or _hud._bridge == null:
		_热键.刷新标签()
		return
	var 市场 = building_type == _hud._building_market
	var slot = 0
	for option: Dictionary in _hud._bridge.ResearchableTechs(building_type):
		var tech_id = int(option["id"])
		_tech_costs[tech_id] = option
		var button = Button.new()
		button.text = str(option["name"])
		button.custom_minimum_size = _辅助.命令按钮最小尺寸
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.set_meta("tech_id", tech_id)
		button.pressed.connect(_on_tech按钮.bind(tech_id))
		_热键.装饰科技按钮(button, tech_id, building_type)
		if 市场:
			market_row.add_child(button)
		else:
			_网格.停放按钮(button)
			科技按钮.append(button)
		if slot < TECH_HOTKEY_SLOTS:
			_热键.绑定热键(button, "research_%d" % slot)
		slot += 1
	_热键.刷新标签()


func _on_tech按钮(tech_id: int) -> void:
	_hud.research_requested.emit(tech_id)
