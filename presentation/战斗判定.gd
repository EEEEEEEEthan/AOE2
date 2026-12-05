class_name 战斗判定
extends RefCounted

## 纯判定：不读场景、不碰节点，只按传入数据计算，供 BattleController 与各协作脚本复用。
## 行为与热键相关的数值（动作编号、修饰键、光标样式）以此处为唯一来源。

const ACTION_NONE := 0
const ACTION_ATTACK_MOVE := 1
const ACTION_PATROL := 2
const ACTION_GUARD := 3
const ACTION_REPAIR := 4
const ACTION_ATTACK_GROUND := 5
const ACTION_HEAL := 6
const ACTION_CONVERT := 7
const ACTION_PICKUP_RELIC := 8
const ACTION_DEPOSIT_RELIC := 9

const 修饰_无 := 0
const 修饰_追加 := 1
const 修饰_剔除 := 2

const 光标_默认 := 0
const 光标_手型 := 1
const 光标_十字 := 2
const 光标_攻击 := 3
const 光标_采集 := 4
const 光标_修理 := 5
const 光标_治疗 := 6
const 光标_守卫 := 7
const 光标_建造 := 8
const 光标_招降 := 9
const 光标_圣物 := 10
const 光标_贸易 := 11


## 点选合并：Shift 追加、Ctrl 剔除，普通点击替换为单选。
static func 点击后选择(当前选择: Array, 命中: int, 修饰: int) -> Array:
	var 结果: Array = 当前选择.duplicate()
	if 修饰 == 修饰_剔除:
		结果.erase(命中)
	elif 修饰 == 修饰_追加:
		if not 结果.has(命中):
			结果.append(命中)
	else:
		结果 = [命中]
	return 结果


## 框选合并：Shift 并入去重、Ctrl 剔除框内项，普通框选直接替换。
static func 框选后选择(当前选择: Array, 框内: Array, 修饰: int) -> Array:
	var 结果: Array = []
	if 修饰 == 修饰_剔除:
		结果 = 当前选择.duplicate()
		for id in 框内:
			结果.erase(int(id))
		return 结果
	结果 = 当前选择.duplicate() if 修饰 == 修饰_追加 else []
	for id in 框内:
		id = int(id)
		if not 结果.has(id):
			结果.append(id)
	return 结果


## 阵型只对「多个本方军事单位」生效；单兵、村民与混合选择按点击格逐个移动。
static func 应套用阵型(单位信息列表: Array, 本方队伍: int, 单位种类: int) -> bool:
	if 单位信息列表.size() < 2:
		return false
	for 单位信息: Dictionary in 单位信息列表:
		if int(单位信息.get("kind", -1)) != 单位种类:
			return false
		if int(单位信息.get("team", -1)) != 本方队伍:
			return false
	return true


## 指挥路径（右键、停止、返回工作、阵型等）只作用于非建筑的本方实体。
## 敌方/中立实体进入选择集仅用于只读查看，绝不接收己方指令。
static func 可指挥单位编号(选择条目: Array, 本方队伍: int, 建筑种类: int) -> Array:
	var ids: Array = []
	for 条目: Dictionary in 选择条目:
		if int(条目.get("kind", -1)) == 建筑种类:
			continue
		if int(条目.get("team", -1)) != 本方队伍:
			continue
		ids.append(int(条目.get("id", -1)))
	return ids


## 批量训练裁剪：请求数量不超过生产队列剩余空位，避免一次点击超排；满队列返回 0。
static func 训练批量(请求数量: int, 已在队: int, 队列上限: int) -> int:
	var 剩余 := maxi(队列上限 - 已在队, 0)
	return clampi(请求数量, 0, 剩余)


## 纯判定：根据当前选择、悬停目标与放置/待命上下文计算光标样式。
## 判定优先级对齐右键指令与待命动作，保证「指针预判的动作」就是点击后真正执行的动作。
static func 计算光标(选择条目: Array, 悬停条目: Dictionary, 上下文: Dictionary) -> int:
	if bool(上下文.get("放置中", false)):
		return 光标_十字
	var 待命动作 := int(上下文.get("待命动作", ACTION_NONE))
	if 待命动作 != ACTION_NONE:
		return _待命光标(悬停条目, 待命动作, 上下文)
	if 悬停条目.is_empty():
		return 光标_默认
	var 本方队伍 := int(上下文.get("本方队伍", -1))
	var 村民种类 := int(上下文.get("村民种类", -999))
	var 僧侣种类 := int(上下文.get("僧侣种类", -999))
	var 士兵种类 := int(上下文.get("士兵种类", -999))
	var 建筑种类 := int(上下文.get("建筑种类", -999))
	var 资源种类 := int(上下文.get("资源种类", -999))
	var 猎动物种类 := int(上下文.get("猎动物种类", -999))
	var 运输船种类 := int(上下文.get("运输船种类", -999))
	var 贸易种类: Array = 上下文.get("贸易种类", [])
	var 地基状态 := int(上下文.get("地基状态", -999))
	var 完工状态 := int(上下文.get("完工状态", -998))
	var 有村民 := false
	var 有僧侣 := false
	var 有军事 := false
	var 指挥数 := 0
	var 贸易数 := 0
	for 条目: Dictionary in 选择条目:
		if int(条目.get("team", -1)) != 本方队伍:
			continue
		var 类别 := int(条目.get("kind", -1))
		if 类别 != 建筑种类:
			指挥数 += 1
		else:
			continue
		if 贸易种类.has(类别):
			贸易数 += 1
		if 类别 == 村民种类:
			有村民 = true
		elif 类别 == 僧侣种类:
			有僧侣 = true
		elif 类别 == 士兵种类:
			有军事 = true
	var 有指挥 := 指挥数 > 0
	var 全贸易 := 指挥数 > 0 and 贸易数 == 指挥数
	var 悬停类别 := int(悬停条目.get("kind", -1))
	var 同队 := int(悬停条目.get("team", -1)) == 本方队伍
	if 同队 and 悬停类别 == 建筑种类 and int(悬停条目.get("building_state", -1)) == 地基状态 and 有村民:
		return 光标_建造
	if 悬停类别 == 资源种类 and 有村民:
		return 光标_采集
	if 悬停类别 == 猎动物种类 and 有村民:
		return 光标_采集
	if 全贸易 and _是贸易点(悬停条目, 建筑种类, 完工状态, 上下文.get("贸易建筑", [])):
		return 光标_贸易
	if not 同队 and 有指挥:
		return 光标_攻击
	if 同队 and (悬停类别 == 建筑种类 or 悬停类别 == 士兵种类) and int(悬停条目.get("garrison_capacity", 0)) > 0 and 有指挥:
		return 光标_手型
	if 同队 and 悬停类别 == 运输船种类 and 有指挥:
		return 光标_手型
	if 同队 and 有村民 and bool(上下文.get("可修理", false)):
		return 光标_修理
	if 同队 and 有僧侣 and bool(上下文.get("可治疗", false)):
		return 光标_治疗
	if 同队 and 有军事:
		return 光标_守卫
	if 同队:
		return 光标_手型
	return 光标_默认


static func _待命光标(悬停条目: Dictionary, 待命动作: int, 上下文: Dictionary) -> int:
	if 悬停条目.is_empty():
		return 光标_十字
	match 待命动作:
		ACTION_GUARD:
			return 光标_守卫
		ACTION_REPAIR:
			return 光标_修理 if bool(上下文.get("可修理", false)) else 光标_十字
		ACTION_HEAL:
			return 光标_治疗 if bool(上下文.get("可治疗", false)) else 光标_十字
		ACTION_CONVERT:
			return 光标_招降 if bool(上下文.get("可招降", false)) else 光标_十字
		ACTION_PICKUP_RELIC:
			var 圣物种类 := int(上下文.get("圣物种类", -999))
			return 光标_圣物 if int(悬停条目.get("kind", -1)) == 圣物种类 else 光标_十字
		ACTION_DEPOSIT_RELIC:
			return 光标_圣物 if bool(上下文.get("可存放圣物", false)) else 光标_十字
	return 光标_十字


static func _是贸易点(悬停条目: Dictionary, 建筑种类: int, 完工状态: int, 贸易建筑: Array) -> bool:
	if int(悬停条目.get("kind", -1)) != 建筑种类:
		return false
	if int(悬停条目.get("building_state", -1)) != 完工状态:
		return false
	return 贸易建筑.has(int(悬停条目.get("building_type", -1)))
