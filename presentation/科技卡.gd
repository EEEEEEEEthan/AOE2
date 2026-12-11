class_name 科技卡
extends PanelContainer

const 可用颜色 := Color(1.0, 1.0, 1.0, 1.0)
const 禁用颜色 := Color(0.55, 0.55, 0.55, 1.0)


func 构建(条目: Dictionary) -> void:
	var 可用: bool = 条目["available"]
	var 文明独特: bool = 条目.get("civ_unique", false)
	var 需求文明名: String = str(条目.get("required_civ_name", ""))
	var 状态文本 := tr("可研究") if 可用 else tr("本文明禁用")
	if 文明独特:
		状态文本 = tr("独特科技（%s）") % 需求文明名 if 可用 else tr("%s独特科技") % 需求文明名
	var 前置文本 := tr("前置：%s（%s）") % [条目["required_building_name"], 条目["required_age_name"]]
	var 研发文本 := tr("研发：%d tick") % 条目["research_ticks"]
	%名称.text = str(条目["name"])
	%造价.text = tr("食物 %d　黄金 %d") % [条目["food"], 条目["gold"]]
	%前置.text = 前置文本
	%研发.text = 研发文本
	%状态.text = 状态文本
	modulate = 可用颜色 if 可用 else 禁用颜色
	tooltip_text = "\n".join([
		str(条目["name"]),
		状态文本,
		tr("造价：食物 %d　黄金 %d") % [条目["food"], 条目["gold"]],
		前置文本,
		研发文本,
		str(条目["description"]),
	])
