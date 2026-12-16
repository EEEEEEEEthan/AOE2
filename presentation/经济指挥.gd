class_name 经济指挥
extends RefCounted

## 生产与经济职责：训练、取消训练、研究、升时代、市场买卖、进贡、外交与自动重播。

var 控制器


func 初始化(控制节点) -> void:
	控制器 = 控制节点


func 训练单位(unit_type: int, 数量: int = 1) -> void:
	var building = 控制器.单选建筑()
	if building.is_empty():
		return
	var building_id := int(building["id"])
	var 已在队 = 控制器.bridge.ProductionQueue(building_id).size()
	var 排入 := 战斗判定.训练批量(数量, 已在队, int(控制器.bridge.ProductionQueueCapacity))
	if 排入 <= 0:
		控制器.hud.set_notice(控制器.tr("训练队列已满"))
		return
	if not 控制器.bridge.CanTrainBuilding(building_id, unit_type):
		控制器.hud.set_notice(控制器.tr("资源不足或该单位不可训练"))
		return
	for _序号 in 排入:
		控制器.bridge.Train(building_id, unit_type)
	if 数量 > 1:
		控制器.hud.set_notice(控制器.tr("已批量排入 %d 个单位") % 排入)
	else:
		控制器.hud.set_notice(控制器.tr("已下达训练指令"))


func 取消训练(building_id: int, slot: int) -> void:
	控制器.bridge.CancelTraining(building_id, slot)
	控制器.hud.set_notice(控制器.tr("已取消训练，资源已退还"))
	控制器.刷新界面()


func 研究科技(tech_id: int) -> void:
	控制器.bridge.ResearchTech(tech_id)
	控制器.hud.set_notice(控制器.tr("已下达研究指令"))


func 提升时代(target_age: int) -> void:
	控制器.bridge.AgeUp(target_age)
	控制器.hud.set_notice(控制器.tr("已下达升级时代指令"))


func 市场购买(resource: int, amount: int) -> void:
	控制器.bridge.MarketBuy(resource, amount)
	控制器.hud.set_notice(控制器.tr("已下达买入指令"))


func 市场出售(resource: int, amount: int) -> void:
	控制器.bridge.MarketSell(resource, amount)
	控制器.hud.set_notice(控制器.tr("已下达卖出指令"))


func 进贡(target: int, resource: int, amount: int) -> void:
	控制器.bridge.Tribute(target, resource, amount)
	控制器.hud.set_notice(控制器.tr("已下达进贡指令"))
	控制器.hud.推送事件通知(控制器.tr("已向玩家 %d 进贡 %d") % [target + 1, amount], 事件日志.分类.经济)


func 设置外交关系(target: int, relation: int) -> void:
	控制器.bridge.SetDiplomacyRelation(target, relation)
	控制器.hud.set_notice(控制器.tr("已更新与玩家 %d 的外交关系") % (target + 1))
	控制器.hud.推送事件通知(控制器.tr("与玩家 %d 的关系变更") % (target + 1), 事件日志.分类.外交)


## 自动重播开关：开启后己方空田在木材足够时自动续种，关闭后恢复手动。
func 设置自动补种(enabled: bool) -> void:
	控制器.bridge.SetAutoReseed(enabled)
	控制器.hud.set_notice(控制器.tr("自动重播：%s") % 控制器.tr("已开启，空田将自动续种" if enabled else "已关闭，恢复手动重播"))


## 手动重播单个已耗尽的农田：扣木材并重置食物节点，归属与资源由模拟层校验。
func 手动重播(building_id: int) -> void:
	控制器.bridge.ReseedFarm(building_id)
	控制器.hud.set_notice(控制器.tr("已下达重播农田指令"))
	控制器.刷新界面()
