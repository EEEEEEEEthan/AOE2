extends RefCounted
## 命令卡共享口径：分页常量、选择上下文判定，以及造价/可负担/提示文本等纯计算。
## 各命令页只消费这里的窄接口，不互相依赖。

const 命令页每页 := 15
const 命令网格列数 := 3
const 命令按钮最小尺寸 := Vector2(0.0, 38.0)
const 批量训练数量 := 5
const AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]

var _hud


func _init(hud) -> void:
	_hud = hud


## 汇总当前选择上下文：己方村民与单座己方完工城镇中心。
## 命令卡各分组的显隐都只依赖这一处判定，避免每个更新函数各推断一套。
func 选择上下文(selection: Array, my_team: int) -> Dictionary:
	var context = {
		"has_own_villager": false,
		"own_town_center": {},
	}
	for entry: Dictionary in selection:
		if int(entry.get("team", -1)) == my_team and int(entry.get("kind", -1)) == _hud._kind_villager:
			context["has_own_villager"] = true
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry.get("team", -1)) == my_team and int(entry.get("kind", -1)) == _hud._kind_building \
			and int(entry.get("building_state", -1)) == _hud._state_complete \
			and int(entry.get("building_type", -1)) == _hud._building_town_center:
			context["own_town_center"] = entry
	return context


func 可负担(cost: Dictionary, player: Dictionary) -> bool:
	if cost.is_empty():
		return false
	return player["wood"] >= int(cost["wood"]) \
		and player["food"] >= int(cost["food"]) \
		and player["gold"] >= int(cost["gold"]) \
		and player["stone"] >= int(cost["stone"])


func 分隔符() -> String:
	return "　" if TranslationServer.get_locale().begins_with("zh") else " · "


func 造价文本(cost: Dictionary) -> String:
	if cost.is_empty():
		return ""
	var parts: PackedStringArray = []
	for key: String in ["wood", "food", "gold", "stone"]:
		if int(cost[key]) > 0:
			parts.append("%s %d" % [tr({"wood": "木", "food": "食", "gold": "金", "stone": "石"}[key]), cost[key]])
	return tr("造价：%s") % 分隔符().join(parts)


func 带名称提示(名称: String, 详情: String) -> String:
	var 译名 := tr(名称)
	if 译名.is_empty():
		return 详情
	if 详情.is_empty():
		return 译名
	return 译名 + 分隔符() + 详情


func 批量训练提示() -> String:
	return tr("按住 Shift 一次排入 %d 个") % 批量训练数量


## 建造按钮提示：造价 + 该建筑所需时代（黑暗时代不标注）。
func 建造提示(building_type: int) -> String:
	var parts: PackedStringArray = []
	var 名称 = str(_hud._building_costs.get(building_type, {}).get("name", ""))
	if not 名称.is_empty():
		parts.append(tr(名称))
	var cost_text = 造价文本(_hud._building_costs.get(building_type, {}))
	if not cost_text.is_empty():
		parts.append(cost_text)
	var required = int(_hud._building_ages.get(building_type, 0))
	if required > 0 and required < AGE_NAMES.size():
		parts.append(tr("需要%s") % tr(AGE_NAMES[required]))
	var 科技名 = str(_hud._building_costs.get(building_type, {}).get("requires_tech_name", ""))
	if not 科技名.is_empty():
		parts.append(tr("需要科技%s") % tr(科技名))
	return 分隔符().join(parts)


## 按低段/高段两段研究位图判断科技是否已研发；编号 ≥64 落在高段。
func 科技已研发(低段: int, 高段: int, 科技编号: int) -> bool:
	if 科技编号 < 64:
		return ((低段 >> 科技编号) & 1) == 1
	return ((高段 >> (科技编号 - 64)) & 1) == 1


func 科技提示(option: Dictionary, researched: bool, age_ready: bool, affordable: bool, prereq_ready: bool = true) -> String:
	var parts: PackedStringArray = []
	if not str(option.get("name", "")).is_empty():
		parts.append(tr(str(option["name"])))
	if not str(option.get("description", "")).is_empty():
		parts.append(tr(str(option["description"])))
	var cost_text = 造价文本(option)
	if not cost_text.is_empty():
		parts.append(cost_text)
	if not prereq_ready:
		parts.append(tr("需要前置科技%s") % tr(str(option.get("prerequisite_tech_name", ""))))
	if not age_ready:
		parts.append(tr("需要%s") % tr(str(option.get("required_age_name", ""))))
	if researched:
		parts.append(tr("已研发"))
	elif not prereq_ready:
		parts.append(tr("前置科技不足"))
	elif not age_ready:
		parts.append(tr("时代不足"))
	elif not affordable:
		parts.append(tr("资源不足"))
	return 分隔符().join(parts)
