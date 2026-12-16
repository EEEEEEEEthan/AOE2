extends RefCounted
## 建造页：收集场景里的建造按钮，按村民/渔船选择与时代、资源刷新显隐、置灰与造价提示。

var _hud
var _辅助
var 建造按钮: Array[Button] = []


func _init(hud, 辅助) -> void:
	_hud = hud
	_辅助 = 辅助


func 收集按钮() -> void:
	建造按钮.clear()
	for 子节点 in _hud.get_node("%BuildGrid").get_children():
		var 按钮 = 子节点 as Button
		if 按钮 != null:
			按钮.custom_minimum_size = _辅助.命令按钮最小尺寸
			按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			建造按钮.append(按钮)


func 生成页() -> Array:
	return [
		_建命令页("建造", 建造按钮.slice(0, _辅助.命令页每页)),
		_建命令页("建造 II", 建造按钮.slice(_辅助.命令页每页)),
	]


func _建命令页(名称: String, 按钮: Array) -> Dictionary:
	return {"名称": 名称, "按钮": 按钮}


func 更新(player: Dictionary, selection: Array, my_team: int) -> void:
	var has_own_villager = bool(_辅助.选择上下文(selection, my_team)["has_own_villager"])
	var age: int = int(player["age"])
	var research: int = int(player.get("research", 0))
	var research_high: int = int(player.get("research_high", 0))
	var has_fishing_ship = false
	for entry: Dictionary in selection:
		if int(entry.get("kind", -1)) == _hud._kind_villager \
			and int(entry.get("team", -1)) == my_team \
			and int(entry.get("unit_type", 0)) == _hud._unit_fishing_ship:
			has_fishing_ship = true
			break
	for button in 建造按钮:
		var building_type: int = button.get_meta("building_type", -1)
		# 捕鱼陷阱只能由渔船建造，只在选中渔船时露出按钮。
		button.visible = has_own_villager and (building_type != _hud._building_fish_trap or has_fishing_ship)
		var age_ready = age >= int(_hud._building_ages.get(building_type, 0))
		var required_tech = int(_hud._building_techs.get(building_type, -1))
		var tech_ready = required_tech < 0 or _辅助.科技已研发(research, research_high, required_tech)
		button.disabled = not age_ready or not tech_ready \
			or not _辅助.可负担(_hud._building_costs.get(building_type, {}), player)
		button.tooltip_text = _辅助.建造提示(building_type)


func 应用提示() -> void:
	for button in 建造按钮:
		button.tooltip_text = _辅助.建造提示(int(button.get_meta("building_type", -1)))
