extends RefCounted
## 顶栏与定位按钮面板：资源/人口/时钟/分数/时代，以及小地图闲置村民、闲置军事定位按钮。
## 只负责读取快照数据写回固定节点，不持有游戏状态。

const AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]
## 人口距上限小于等于该值时进入黄色预警。
const 人口接近上限差值 := 5
const 人口颜色接近 := Color("f2c14e")
const 人口颜色已满 := Color("e74c3c")
const 人口状态正常 := 0
const 人口状态接近 := 1
const 人口状态已满 := 2

var _hud
var _人口警示状态 := 人口状态正常


func _init(hud) -> void:
	_hud = hud


## 顶栏：资源图标 + 数值、人口已用/上限、游戏时钟、分数与时代，随对局每 tick 刷新。
func 更新顶栏(player: Dictionary, tick: int) -> void:
	var 木材 = _hud.get_node("%木材数值") as Label
	木材.text = str(int(player.get("wood", 0)))
	木材.tooltip_text = 资源悬停提示(tr("木材"), int(player.get("wood_gatherers", 0)), int(player.get("wood_gather_rate", 0)))
	var 食物 = _hud.get_node("%食物数值") as Label
	食物.text = str(int(player.get("food", 0)))
	食物.tooltip_text = 资源悬停提示(tr("食物"), int(player.get("food_gatherers", 0)), int(player.get("food_gather_rate", 0)))
	var 金币 = _hud.get_node("%金币数值") as Label
	金币.text = str(int(player.get("gold", 0)))
	金币.tooltip_text = 资源悬停提示(tr("金币"), int(player.get("gold_gatherers", 0)), int(player.get("gold_gather_rate", 0)))
	var 石料 = _hud.get_node("%石料数值") as Label
	石料.text = str(int(player.get("stone", 0)))
	石料.tooltip_text = 资源悬停提示(tr("石料"), int(player.get("stone_gatherers", 0)), int(player.get("stone_gather_rate", 0)))
	_更新人口显示(int(player.get("population_used", 0)), int(player.get("population_cap", 0)),
			int(player.get("population_cap_max", 0)))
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


## 资源悬停提示：显示该资源投入的村民数与每秒采集速率（速率按 0.1 精度换算）。
func 资源悬停提示(资源名: String, 村民数: int, 每秒十分之一: int) -> String:
	return tr("%s\n采集村民 %d 人\n采集速率 %.1f / 秒") % [资源名, 村民数, float(每秒十分之一) / 10.0]


## 人口显示：按已用/上限三档配色，并在初次达到上限时弹一次「需要住房」提示，回落自动复位以免刷屏。
func _更新人口显示(已用: int, 上限: int, 档位上限: int) -> void:
	var 人口 = _hud.get_node("%人口数值") as Label
	人口.text = "%d / %d" % [已用, 上限]
	var 档位提示 := "" if 档位上限 <= 0 else tr("（本局上限 %d）") % 档位上限
	var 状态 := 人口状态正常
	if 上限 > 0:
		if 已用 >= 上限:
			状态 = 人口状态已满
		elif 上限 - 已用 <= 人口接近上限差值:
			状态 = 人口状态接近
	match 状态:
		人口状态已满:
			人口.add_theme_color_override("font_color", 人口颜色已满)
			人口.tooltip_text = tr("人口已达上限，需要建造住房") + 档位提示
		人口状态接近:
			人口.add_theme_color_override("font_color", 人口颜色接近)
			人口.tooltip_text = tr("人口接近上限，尽快建造住房") + 档位提示
		_:
			人口.remove_theme_color_override("font_color")
			人口.tooltip_text = tr("已用人口 / 人口上限") + 档位提示
	if 状态 == 人口状态已满 and _人口警示状态 != 人口状态已满:
		_hud.push_notification(tr("人口已达上限，需要建造住房"))
	_人口警示状态 = 状态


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
