extends RefCounted
## 顶栏与定位按钮面板：资源/人口/时钟/分数/时代，以及小地图闲置村民、闲置军事定位按钮。
## 只负责读取快照数据写回固定节点，不持有游戏状态。

const AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]

var _hud


func _init(hud) -> void:
	_hud = hud


## 顶栏：资源图标 + 数值、人口已用/上限、游戏时钟、分数与时代，随对局每 tick 刷新。
func 更新顶栏(player: Dictionary, tick: int) -> void:
	(_hud.get_node("%木材数值") as Label).text = str(int(player.get("wood", 0)))
	(_hud.get_node("%食物数值") as Label).text = str(int(player.get("food", 0)))
	(_hud.get_node("%金币数值") as Label).text = str(int(player.get("gold", 0)))
	(_hud.get_node("%石料数值") as Label).text = str(int(player.get("stone", 0)))
	var 人口 = _hud.get_node("%人口数值") as Label
	人口.text = "%d / %d" % [int(player.get("population_used", 0)), int(player.get("population_cap", 0))]
	人口.tooltip_text = tr("已用人口 / 人口上限")
	var 时钟 = _hud.get_node("%时钟数值") as Label
	时钟.text = 格式化时间(tick)
	时钟.tooltip_text = tr("游戏时间")
	var 分数 = _hud.get_node("%分数数值") as Label
	分数.text = str(int(player.get("score", 0)))
	分数.tooltip_text = tr("军事 %d　经济 %d　科技 %d") % [
		int(player.get("score_military", 0)), int(player.get("score_economy", 0)), int(player.get("score_tech", 0)),
	]
	var age = int(player.get("age", 0))
	(_hud.get_node("%时代标签") as Label).text = tr(AGE_NAMES[age]) if age >= 0 and age < AGE_NAMES.size() else tr("未知时代")


## 小地图闲置村民定位按钮常驻显示本队闲置数量：随刷新实时归零，闲置为 0 时置灰。
func 更新闲置村民定位按钮() -> void:
	var 数量 = _hud._bridge.IdleVillagerIds().size() if _hud._bridge != null else 0
	var 按钮 = _hud.get_node("%LocateIdleVillagerButton") as Button
	按钮.text = "%s (%d)" % [tr("闲置村民"), 数量]
	按钮.disabled = 数量 == 0


## 小地图闲置军事定位按钮：显示本队闲置军事数量，闲置为 0 时置灰。
func 更新闲置军事定位按钮() -> void:
	var 数量 = _hud._bridge.IdleMilitaryIds().size() if _hud._bridge != null else 0
	var 按钮 = _hud.get_node("%定位闲置军事") as Button
	按钮.text = "%s (%d)" % [tr("闲置军事"), 数量]
	按钮.disabled = 数量 == 0


## 30 tick = 1 秒，显示 m:ss。
static func 格式化时间(tick: int) -> String:
	var seconds = int(tick / 30)
	return "%d:%02d" % [seconds / 60, seconds % 60]
