class_name 经济指挥
extends RefCounted

## 生产与经济职责：训练、取消训练、研究、升时代、市场买卖、进贡、外交与自动重播。

var 控制器


func 初始化(控制节点) -> void:
	控制器 = 控制节点


func _train_unit(unit_type: int, 数量: int = 1) -> void:
	var building = 控制器._single_selected_building()
	if building.is_empty():
		return
	var building_id := int(building["id"])
	var 已在队 = 控制器.bridge.ProductionQueue(building_id).size()
	var 排入 := 战斗判定.训练批量(数量, 已在队, int(控制器.bridge.ProductionQueueCapacity))
	if 排入 <= 0:
		控制器.hud.set_notice("训练队列已满")
		return
	if not 控制器.bridge.CanTrainBuilding(building_id, unit_type):
		控制器.hud.set_notice("资源不足或该单位不可训练")
		return
	for _序号 in 排入:
		控制器.bridge.Train(building_id, unit_type)
	if 数量 > 1:
		控制器.hud.set_notice("已批量排入 %d 个单位" % 排入)
	else:
		控制器.hud.set_notice("已下达训练指令")


func _cancel_training(building_id: int, slot: int) -> void:
	控制器.bridge.CancelTraining(building_id, slot)
	控制器.hud.set_notice("已取消训练，资源已退还")
	控制器._push_hud()


func _research_tech(tech_id: int) -> void:
	控制器.bridge.ResearchTech(tech_id)
	控制器.hud.set_notice("已下达研究指令")


func _age_up(target_age: int) -> void:
	控制器.bridge.AgeUp(target_age)
	控制器.hud.set_notice("已下达升级时代指令")


func _market_buy(resource: int, amount: int) -> void:
	控制器.bridge.MarketBuy(resource, amount)
	控制器.hud.set_notice("已下达买入指令")


func _market_sell(resource: int, amount: int) -> void:
	控制器.bridge.MarketSell(resource, amount)
	控制器.hud.set_notice("已下达卖出指令")


func _tribute(target: int, resource: int, amount: int) -> void:
	控制器.bridge.Tribute(target, resource, amount)
	控制器.hud.set_notice("已下达进贡指令")


func _set_diplomacy_relation(target: int, relation: int) -> void:
	控制器.bridge.SetDiplomacyRelation(target, relation)
	控制器.hud.set_notice("已更新与玩家 %d 的外交关系" % (target + 1))


## 自动重播开关：开启后己方空田在木材足够时自动续种，关闭后恢复手动。
func _set_auto_reseed(enabled: bool) -> void:
	控制器.bridge.SetAutoReseed(enabled)
	控制器.hud.set_notice("自动重播：%s" % ("已开启，空田将自动续种" if enabled else "已关闭，恢复手动重播"))
